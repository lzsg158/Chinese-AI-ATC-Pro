using System.Globalization;
using System.Net.Http;
using System.Xml;
using System.Xml.Linq;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>User-initiated latest OFP retrieval using the documented public
/// SimBrief endpoint. A valid local operator authorization and per-request
/// consent are both required before any network request; no passwords, polling
/// or account-ownership claim. Public username retrieval is not OAuth.
/// https://developers.navigraph.com/docs/simbrief/fetching-ofp-data</summary>
public sealed class SimBriefLatestPlanProvider
{
    private static readonly HttpClient Shared = new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(20) };
    private readonly HttpClient _client;
    public SimBriefLatestPlanProvider(HttpClient? client = null) => _client = client ?? Shared;

    public async Task<SimBriefPlanResult> FetchAsync(string? username, bool userConsent,
        SimBriefAuthorization? authorization, CancellationToken cancellationToken = default)
    {
        if (!userConsent || string.IsNullOrWhiteSpace(username) || username.Length > 128
            || username.Any(char.IsControl))
            return Failure("SIMBRIEF_CONSENT_REQUIRED", "请主动授权并填写自己的 SimBrief 用户名。");
        if (SimBriefPlanParser.ValidateAuthorization(authorization, DateTimeOffset.UtcNow) is { } issue)
            return Failure(issue.Code, issue.Message);
        var expectedReference = SimBriefAuthorizationReference.TryBuild(username);
        if (expectedReference is null
            || !string.Equals(authorization!.CredentialReferenceId, expectedReference, StringComparison.Ordinal))
            return Failure("SIMBRIEF_AUTHORIZATION_ACCOUNT_MISMATCH",
                "本机 SimBrief 授权与当前用户名不匹配，已拒绝读取计划。");
        try
        {
            var uri = new Uri("https://www.simbrief.com/api/xml.fetcher.php?username="
                + Uri.EscapeDataString(username.Trim()));
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(TimeSpan.FromSeconds(20));
            using var response = await _client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!response.IsSuccessStatusCode)
                return Failure("SIMBRIEF_HTTP_ERROR", "SimBrief 未返回有效计划，请检查账号或稍后重试。");
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                Async = true, DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null,
                MaxCharactersInDocument = 8_000_000
            });
            var doc = await XDocument.LoadAsync(reader, LoadOptions.None, deadline.Token);
            var result = ParseDocument(doc, authorization);
            // Injected transport is a test/adapter boundary, not proof of a live request.
            var live = result.IsAccepted && ReferenceEquals(_client, Shared);
            return result with { ActuallyFetchedFromSimBrief = live,
                Message = !result.IsAccepted ? result.Message : live
                    ? "已从 SimBrief 获取最新 OFP；仅预览，未激活航路。"
                    : "已解析注入传输响应；不视为真实 SimBrief 网络验证。" };
        }
        catch (Exception e) when (e is HttpRequestException or IOException or XmlException
            or OperationCanceledException or InvalidOperationException)
        {
            return Failure("SIMBRIEF_FETCH_FAILED", "SimBrief 请求取消、超时或响应无效；原计划不变。");
        }
    }

    /// <summary>Operator-selected local XML preview marker, not a network credential
    /// and not proof of SimBrief account ownership.</summary>
    private static SimBriefAuthorization LocalPreviewAuthorization() => new()
    {
        State = SimBriefAuthorizationState.Authorized,
        CredentialReferenceId = "local-ofp-preview"
    };

    /// <summary>Parse an operator-selected local OFP XML file. No network acquisition
    /// is claimed; callers must enforce the explicit file-ownership confirmation.</summary>
    public static SimBriefPlanResult ParseDocument(XDocument doc) =>
        ParseDocument(doc, LocalPreviewAuthorization());

    /// <summary>Parse OFP XML with an explicit authorization. The network path
    /// passes the locally granted authorization here; no network acquisition is
    /// claimed by this method. Route tokens are structured by syntax only;
    /// navigation identity remains unvalidated.</summary>
    public static SimBriefPlanResult ParseDocument(XDocument doc, SimBriefAuthorization? authorization)
    {
        var root = doc.Root;
        string? Read(string section, string field) => root?.Element(section)?.Element(field)?.Value.Trim();
        if (root?.Name.LocalName != "OFP"
            || !string.Equals(Read("fetch", "status"), "Success", StringComparison.OrdinalIgnoreCase))
            return Failure("SIMBRIEF_OFP_INVALID", "SimBrief OFP 状态无效。");
        var route = Read("general", "route");
        var altitude = double.TryParse(Read("general", "initial_altitude"), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var feet) ? (double?)feet : null;
        var payload = new SimBriefPlanPayload
        {
            Source = SimBriefPlanSource.OperatorProvided,
            Callsign = Read("atc", "callsign"),
            AircraftType = Read("aircraft", "icaocode") ?? Read("aircraft", "icao_code"),
            OriginIcao = Read("origin", "icao_code"), DestinationIcao = Read("destination", "icao_code"),
            AlternateIcao = Read("alternate", "icao_code"), CruiseAltitudeFeet = altitude,
            RouteTokens = route?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries),
            Sid = Read("general", "sid_ident"), Star = Read("general", "star_ident"),
            AiracCycle = Read("params", "airac")
        };
        var parsed = new SimBriefPlanParser().Parse(authorization, payload, DateTimeOffset.UtcNow);
        if (!parsed.IsAccepted) return parsed;
        var navlog = SimBriefNavlogParser.Parse(root?.Element("navlog"));
        if (navlog.Issues.Count == 0) return parsed with { Navlog = navlog.Fixes };
        var issues = parsed.Issues.Concat(navlog.Issues).ToList();
        return parsed with
        {
            Status = parsed.Status == SimBriefPlanStatus.Parsed
                ? SimBriefPlanStatus.ParsedWithWarnings
                : parsed.Status,
            Navlog = navlog.Fixes,
            Issues = issues
        };
    }

    private static SimBriefPlanResult Failure(string code, string message) => new()
    { Status = SimBriefPlanStatus.Rejected, Issues = [new(code, message)], Message = message };
}
