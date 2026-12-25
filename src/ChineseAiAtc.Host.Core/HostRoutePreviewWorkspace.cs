using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Read-only Host projection of one formal-plan route resolution. The operator
/// supplies the route JSON and the responsible ACC position for every enroute
/// leg; this workspace never guesses a seat, imports a flight plan or tunes a radio.
/// </summary>
public sealed record HostRoutePreviewResult(
    bool IsReady,
    string PlanId,
    string PlanVersion,
    string RouteKey,
    string? OriginAirportId,
    string? DestinationAirportId,
    IReadOnlyList<ResolvedFormalRouteSegment> Segments,
    IReadOnlyList<FormalRouteHandoff> Handoffs,
    IReadOnlyList<FormalRouteIssue> Issues);

/// <summary>
/// Loads the Host-local formal frequency plan and joins an operator-supplied
/// route plus per-leg ACC claims to the Core resolver. Both input files are
/// size-bounded, strict JSON with duplicate/unknown members rejected.
/// </summary>
public sealed class HostRoutePreviewWorkspace
{
    public const string FrequencyPlanFileName = "frequency-plan.json";
    public const int MaxInputBytes = 2 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16
    };

    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public HostRoutePreviewWorkspace(string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
            throw new ArgumentException("航线预览数据目录不能为空。", nameof(dataDirectory));

        DataDirectory = Path.GetFullPath(dataDirectory);
    }

    public string DataDirectory { get; }

    public FrequencyPlan? Plan { get; private set; }

    public string LoadStatus { get; private set; } = "尚未读取正式频率计划。";

    public bool HadLoadWarning { get; private set; }

    public static string DefaultDataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    /// <summary>
    /// Reads data/frequency-plan.json independently. A missing or malformed plan
    /// clears the previous document and is described in LoadStatus; it does not
    /// prevent the window from reporting a structured PLAN_REQUIRED result later.
    /// </summary>
    public void Load()
    {
        Plan = null;
        HadLoadWarning = false;
        var path = Path.Combine(DataDirectory, FrequencyPlanFileName);
        try
        {
            if (!File.Exists(path))
            {
                HadLoadWarning = true;
                LoadStatus = $"未找到正式频率计划文件：{path}。";
                return;
            }

            var plan = FrequencyPlanJson.Deserialize(File.ReadAllText(path));
            Plan = plan;
            LoadStatus =
                $"正式频率计划 {plan.PlanId} / {plan.PlanVersion} 已加载（schemaVersion={plan.SchemaVersion}）；" +
                "仅用于离线路线预览，不连接 MSFS 或 COM。";
        }
        catch (Exception error) when (IsDataError(error))
        {
            HadLoadWarning = true;
            LoadStatus = $"读取正式频率计划失败：{error.Message}";
        }
    }

    /// <summary>
    /// Reads route and claim files and runs the formal-plan resolver. File and
    /// JSON failures are returned as stable issue codes, never as partial results.
    /// </summary>
    public HostRoutePreviewResult PreviewFiles(string? routePath, string? claimsPath)
    {
        if (string.IsNullOrWhiteSpace(routePath))
            return Rejected("ROUTE_FILE_REQUIRED", "请选择路线 JSON 文件。");
        if (string.IsNullOrWhiteSpace(claimsPath))
            return Rejected("CLAIMS_FILE_REQUIRED", "请选择逐段责任席 JSON 文件。");

        string routeJson;
        try
        {
            routeJson = ReadBoundedText(routePath, "路线");
        }
        catch (Exception error) when (IsInputError(error))
        {
            return Rejected("ROUTE_FILE_READ", $"读取路线文件失败：{error.Message}");
        }

        string claimsJson;
        try
        {
            claimsJson = ReadBoundedText(claimsPath, "责任席");
        }
        catch (Exception error) when (IsInputError(error))
        {
            return Rejected("CLAIMS_FILE_READ", $"读取逐段责任席文件失败：{error.Message}");
        }

        return Preview(routeJson, claimsJson);
    }

    /// <summary>
    /// Parses one route and one claims document, then joins them to the resolver.
    /// Claims use {"claims":[{"legIndex":0,"positionId":"ACC-..."}, ...]}.
    /// Input errors are reported before the resolver; a missing/duplicate/unknown
    /// seat is left to the resolver so its stable per-leg issue codes are retained.
    /// </summary>
    public HostRoutePreviewResult Preview(string? routeJson, string? claimsJson)
    {
        var route = ParseStrict<RoutePlan>(routeJson, "路线", out var routeError);
        if (route is null)
            return Rejected("ROUTE_JSON_INVALID", routeError ?? "路线 JSON 无效。");

        var routeKey = RouteCoverageValidator.GetRouteKey(route);
        var claimsDocument = ParseStrict<ClaimsDocument>(claimsJson, "逐段责任席", out var claimsError);
        if (claimsDocument is null)
            return Rejected("CLAIMS_JSON_INVALID", claimsError ?? "逐段责任席 JSON 无效。", route, routeKey);

        var resolution = FormalFrequencyRouteResolver.Resolve(Plan, route, claimsDocument.Claims);
        return new HostRoutePreviewResult(
            resolution.IsReady,
            resolution.PlanId,
            resolution.PlanVersion,
            resolution.RouteKey,
            route.OriginAirportId,
            route.DestinationAirportId,
            resolution.Segments,
            resolution.Handoffs,
            resolution.Issues);
    }

    private HostRoutePreviewResult Rejected(
        string code, string reason, RoutePlan? route = null, string? routeKey = null)
    {
        var issues = new[] { new FormalRouteIssue(code, null, null, reason) };
        return new HostRoutePreviewResult(
            false,
            Plan?.PlanId ?? string.Empty,
            Plan?.PlanVersion ?? string.Empty,
            routeKey ?? (route is null ? string.Empty : RouteCoverageValidator.GetRouteKey(route)),
            route?.OriginAirportId,
            route?.DestinationAirportId,
            Array.Empty<ResolvedFormalRouteSegment>(),
            Array.Empty<FormalRouteHandoff>(),
            issues);
    }

    internal static T? ParseStrict<T>(string? json, string label, out string? error) where T : class
    {
        error = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            error = $"{label} JSON 为空。";
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            RejectDuplicateProperties(document.RootElement);
            return document.RootElement.Deserialize<T>(JsonOptions)
                ?? throw new JsonException("根对象为空。");
        }
        catch (Exception failure) when (failure is JsonException or InvalidOperationException
            or NotSupportedException)
        {
            error = $"{label} JSON 无效：{failure.Message}";
            return null;
        }
    }

    private static void RejectDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var member in element.EnumerateObject())
            {
                if (!names.Add(member.Name))
                    throw new JsonException($"属性重复：{member.Name}");
                RejectDuplicateProperties(member.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
                RejectDuplicateProperties(child);
        }
    }

    internal static string ReadBoundedText(string path, string label)
    {
        var bytes = ReadBoundedBytes(path, label);
        var text = StrictUtf8.GetString(bytes);
        return text.Length > 0 && text[0] == '\uFEFF' ? text[1..] : text;
    }

    internal static byte[] ReadBoundedBytes(string path, string label)
    {
        using var stream = File.OpenRead(path);
        var buffer = new byte[MaxInputBytes + 1];
        var count = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        if (count > MaxInputBytes)
            throw new InvalidDataException($"{label}文件超过 2 MiB 限制。");

        return buffer[..count];
    }

    private static bool IsDataError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException
            or InvalidDataException or NotSupportedException or ArgumentException
            or SecurityException;

    private static bool IsInputError(Exception error) =>
        error is IOException or UnauthorizedAccessException or ArgumentException
            or InvalidDataException or NotSupportedException or SecurityException
            or DecoderFallbackException;

    private sealed record ClaimsDocument(List<FormalRouteSegmentClaim?>? Claims);
}
