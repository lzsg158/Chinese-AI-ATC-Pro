using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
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

        // Relaxed escaping keeps Chinese phraseology as UTF-8 instead of
        // \uXXXX sequences; this body goes to an API, never into HTML.
        var requestBody = JsonSerializer.Serialize(new
        {
            model = _settings.Model.Trim(),
            temperature = 0,
            messages = new[]
            {
                new { role = "system", content = BuildSystemPrompt() },
                new { role = "user", content = BuildUserContent(context, message) }
            }
        }, new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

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

    private static string BuildSystemPrompt()
    {
        // Unknown is deliberately not offered: the parser rejects it, so the
        // model must either name a real intent or the reply is discarded.
        var intents = string.Join(", ",
            Enum.GetNames<AtcIntent>().Where(name => name != nameof(AtcIntent.Unknown)));
        return
            "You are an aviation phraseology intent classifier for Chinese and English pilot "
            + "transmissions. 你是中文/英文飞行员通话意图分类器，飞行员可能用中文口语表达意图"
            + "（例如“把飞机挪一下”表示申请滑行 RequestTaxi），请按中文语义理解，不要只看英文关键词。"
            + "Return ONLY one strict JSON object, no markdown fences, no explanation. "
            + "只返回一个严格 JSON 对象，不要 Markdown 代码围栏，不要解释。"
            + " Fields: intent (required), confidence (required, number 0..1), and optionally "
            + "altitudeFeet, speedKnots, headingDegrees, runway, route. "
            + "intent must be exactly one of these enum names: " + intents + ". "
            + "intent 必须是上述枚举名之一，不得返回 Unknown 或数字。"
            + " Do NOT include a callsign field; omit the callsign entirely. 不要返回呼号字段，省略呼号。"
            + " Include a numeric field only when the pilot explicitly stated that value; "
            + "数值字段仅在飞行员明说时才填写，绝不推测或编造高度、速度、航向、跑道或航路。"
            + " Never invent a clearance. If no listed intent fits, still return the closest "
            + "listed intent with low confidence.";
    }

    private static string BuildUserContent(AiIntentCandidateContext context, string message)
    {
        // Language/station/phase help disambiguate colloquial Chinese; the
        // callsign is intentionally never sent to the endpoint.
        var language = context.Language == AtcPhraseologyLanguage.English ? "English" : "中文";
        return $"语言/language: {language}\n"
            + $"席位/station: {context.ActiveStation}\n"
            + $"阶段/phase: {context.CurrentFlightPhase}\n"
            + $"飞行员通话/pilot message: {message}";
    }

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

            // Strict typing (PC-20): a field present with the wrong JSON type
            // rejects the whole candidate instead of being silently dropped,
            // intent must be an enum name (never a number or numeric string),
            // and confidence is required.
            if (!root.TryGetProperty("intent", out var intentProp) ||
                intentProp.ValueKind != JsonValueKind.String)
                return null;
            var intentText = intentProp.GetString();
            if (string.IsNullOrWhiteSpace(intentText) ||
                !Enum.GetNames<AtcIntent>().Contains(intentText, StringComparer.OrdinalIgnoreCase) ||
                !Enum.TryParse<AtcIntent>(intentText, true, out var intent) ||
                intent == AtcIntent.Unknown)
                return null;

            if (!TryGetStrictDouble(root, "confidence", required: true, out var confidence) ||
                confidence is null || double.IsNaN(confidence.Value) ||
                confidence.Value < 0 || confidence.Value > 1)
                return null;
            if (!TryGetStrictInt(root, "altitudeFeet", out var altitude) ||
                !TryGetStrictInt(root, "speedKnots", out var speed) ||
                !TryGetStrictInt(root, "headingDegrees", out var heading))
                return null;
            if (altitude is < -2000 or > 70000 || speed is < 0 or > 1000 || heading is < 0 or > 360)
                return null;
            if (!TryGetStrictString(root, "callsign", out var callsign) ||
                !TryGetStrictString(root, "runway", out var runway) ||
                !TryGetStrictString(root, "route", out var route))
                return null;
            if (runway is { Length: > 6 } || route is { Length: > 128 } ||
                callsign is { Length: > 32 })
                return null;
            return new AiIntentCandidate
            {
                Callsign = callsign,
                Intent = intent,
                AltitudeFeet = altitude,
                SpeedKnots = speed,
                HeadingDegrees = heading,
                Runway = runway,
                Route = route,
                Confidence = confidence.Value
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Absent or JSON null means "not stated"; any other non-string
    /// type rejects the whole candidate.</summary>
    private static bool TryGetStrictString(JsonElement root, string name, out string? value)
    {
        value = null;
        if (!root.TryGetProperty(name, out var prop) || prop.ValueKind == JsonValueKind.Null)
            return true;
        if (prop.ValueKind != JsonValueKind.String) return false;
        value = prop.GetString();
        return true;
    }

    private static bool TryGetStrictInt(JsonElement root, string name, out int? value)
    {
        value = null;
        if (!root.TryGetProperty(name, out var prop) || prop.ValueKind == JsonValueKind.Null)
            return true;
        if (prop.ValueKind != JsonValueKind.Number || !prop.TryGetInt32(out var parsed))
            return false;
        value = parsed;
        return true;
    }

    private static bool TryGetStrictDouble(
        JsonElement root, string name, bool required, out double? value)
    {
        value = null;
        if (!root.TryGetProperty(name, out var prop) || prop.ValueKind == JsonValueKind.Null)
            return !required;
        if (prop.ValueKind != JsonValueKind.Number || !prop.TryGetDouble(out var parsed))
            return false;
        value = parsed;
        return true;
    }
}
