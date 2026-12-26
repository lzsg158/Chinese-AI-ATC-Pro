using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Vendor-neutral OpenAI-compatible chat-completions adapter. It returns only an
/// advisory candidate; malformed, oversized, failed or timed-out responses become
/// null. The deterministic Core gate still validates every field before any use.
/// </summary>
public sealed class HttpAiIntentCandidateProvider : IAiIntentCandidateProvider
{
    public const int MaximumPilotMessageLength = 2000;
    public const int MaximumResponseBytes = 256 * 1024;

    private readonly HttpClient _http;
    private readonly AiProviderSettings _settings;
    private readonly Func<string, string?> _readEnvironment;

    public HttpAiIntentCandidateProvider(
        AiProviderSettings settings,
        HttpClient? http = null,
        Func<string, string?>? readEnvironment = null,
        string? providerId = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var issues = AiProviderSettingsValidator.Validate(settings);
        if (issues.Count > 0)
            throw new ArgumentException(string.Join(" ", issues), nameof(settings));
        _settings = settings;
        _http = http ?? new HttpClient();
        _readEnvironment = readEnvironment ?? Environment.GetEnvironmentVariable;
        ProviderId = string.IsNullOrWhiteSpace(providerId)
            ? $"http-chat:{settings.Model.Trim()}"
            : providerId.Trim();
    }

    public string ProviderId { get; }

    public async Task<AiIntentCandidate?> TryGetCandidateAsync(
        AiIntentCandidateContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        var message = context.PilotMessage?.Trim() ?? string.Empty;
        if (message.Length == 0 || message.Length > MaximumPilotMessageLength)
            return null;

        var apiKey = _readEnvironment(_settings.ApiKeyEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(apiKey))
            return null;

        var requestBody = JsonSerializer.Serialize(new
        {
            model = _settings.Model.Trim(),
            temperature = 0,
            messages = new[]
            {
                new { role = "system", content = BuildSystemPrompt() },
                new { role = "user", content = message }
            }
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, _settings.Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = new StringContent(requestBody, Encoding.UTF8, "application/json");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_settings.TimeoutSeconds));
        try
        {
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
                timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token)
                .ConfigureAwait(false);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            while (true)
            {
                var read = await stream.ReadAsync(chunk, timeout.Token).ConfigureAwait(false);
                if (read == 0) break;
                if (buffer.Length + read > MaximumResponseBytes) return null;
                buffer.Write(chunk, 0, read);
            }
            buffer.Position = 0;
            using var document = await JsonDocument.ParseAsync(buffer, cancellationToken: timeout.Token)
                .ConfigureAwait(false);
            if (!TryGetContent(document.RootElement, out var content) ||
                string.IsNullOrWhiteSpace(content))
                return null;
            return ParseCandidate(content);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string BuildSystemPrompt() =>
        "You are an aviation phraseology intent classifier. Return ONLY a JSON object with fields: "
        + "callsign, intent, altitudeFeet, speedKnots, headingDegrees, runway, route, confidence. "
        + "intent must be one of: " + string.Join(", ", Enum.GetNames<AtcIntent>())
        + ". Omit fields not stated by the pilot. Never invent a clearance. "
        + "Confidence must be 0..1.";

    private static bool TryGetContent(JsonElement root, out string? content)
    {
        content = null;
        if (!root.TryGetProperty("choices", out var choices) ||
            choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
            return false;
        var first = choices[0];
        if (!first.TryGetProperty("message", out var msg)) return false;
        if (!msg.TryGetProperty("content", out var value) || value.ValueKind != JsonValueKind.String)
            return false;
        content = value.GetString();
        return true;
    }

    private static AiIntentCandidate? ParseCandidate(string content)
    {
        var text = content.Trim();
        if (text.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewline = text.IndexOf('\n');
            if (firstNewline < 0) return null;
            text = text[(firstNewline + 1)..].Trim();
            if (text.EndsWith("```", StringComparison.Ordinal))
                text = text[..^3].Trim();
        }

        try
        {
            using var document = JsonDocument.Parse(text, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 8
            });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            if (!TryGetString(root, "intent", out var intentText) ||
                !Enum.TryParse<AtcIntent>(intentText, true, out var intent) ||
                !Enum.IsDefined(intent) || intent == AtcIntent.Unknown)
                return null;

            var confidence = TryGetDouble(root, "confidence") ?? 0;
            if (double.IsNaN(confidence) || confidence < 0 || confidence > 1) return null;
            var altitude = TryGetInt(root, "altitudeFeet");
            var speed = TryGetInt(root, "speedKnots");
            var heading = TryGetInt(root, "headingDegrees");
            if (altitude is < -2000 or > 70000 || speed is < 0 or > 1000 || heading is < 0 or > 360)
                return null;
            var runway = TryGetString(root, "runway", out var r) ? r : null;
            var route = TryGetString(root, "route", out var rt) ? rt : null;
            if (runway is { Length: > 6 } || route is { Length: > 128 }) return null;
            return new AiIntentCandidate
            {
                Callsign = TryGetString(root, "callsign", out var c) ? c : null,
                Intent = intent,
                AltitudeFeet = altitude,
                SpeedKnots = speed,
                HeadingDegrees = heading,
                Runway = runway,
                Route = route,
                Confidence = confidence
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryGetString(JsonElement root, string name, out string? value)
    {
        value = null;
        if (!root.TryGetProperty(name, out var prop) || prop.ValueKind == JsonValueKind.Null)
            return false;
        if (prop.ValueKind != JsonValueKind.String) return false;
        value = prop.GetString();
        return true;
    }

    private static int? TryGetInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var prop) || prop.ValueKind == JsonValueKind.Null)
            return null;
        return prop.TryGetInt32(out var value) ? value : null;
    }

    private static double? TryGetDouble(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var prop) || prop.ValueKind == JsonValueKind.Null)
            return null;
        return prop.TryGetDouble(out var value) ? value : null;
    }
}
