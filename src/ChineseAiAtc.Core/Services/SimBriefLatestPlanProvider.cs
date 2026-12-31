using System.Globalization;
using System.Net.Http;
using System.Xml;
using System.Xml.Linq;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>User-initiated latest OFP retrieval using the documented public
/// SimBrief endpoint. Username-only reads require explicit per-request consent;
/// the legacy grant-based overload remains available. No passwords, polling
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
        return await FetchCoreAsync(username, authorization, strictUsernameRead: false, cancellationToken);
    }

    /// <summary>Public latest-OFP username read. No standing local grant or password
    /// is required; consent is specific to this one request.</summary>
    public Task<SimBriefPlanResult> FetchLatestAsync(string? username, bool userConsent,
        CancellationToken cancellationToken = default)
    {
        if (!userConsent || string.IsNullOrWhiteSpace(username) || username.Length > 128
            || username.Any(char.IsControl))
            return Task.FromResult(Failure("SIMBRIEF_CONSENT_REQUIRED",
                "请填写 1–128 字符的 SimBrief 用户名，并确认本次读取自己的最新飞行计划。"));
        return FetchCoreAsync(username, null, strictUsernameRead: true, cancellationToken);
    }

    private async Task<SimBriefPlanResult> FetchCoreAsync(string username,
        SimBriefAuthorization? authorization, bool strictUsernameRead, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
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
            var result = strictUsernameRead
                ? ParseUsernameReadDocument(doc)
                : ParseDocument(doc, authorization);
            if (deadline.IsCancellationRequested)
                return CancelOrTimeout(cancellationToken);
            // Injected transport is a test/adapter boundary, not proof of a live request.
            var live = result.IsAccepted && ReferenceEquals(_client, Shared);
            return result with { ActuallyFetchedFromSimBrief = live,
                Source = strictUsernameRead && result.IsAccepted && !live
                    ? SimBriefPlanSource.SyntheticFixture : result.Source,
                Message = !result.IsAccepted ? result.Message : live
                    ? "已从 SimBrief 获取最新 OFP；仅预览，未激活航路。"
                    : "已解析注入传输响应；不视为真实 SimBrief 网络验证。" };
        }
        catch (OperationCanceledException)
        {
            return CancelOrTimeout(cancellationToken);
        }
        catch (HttpRequestException)
        {
            return Failure("SIMBRIEF_NETWORK_FAILED", "无法连接 SimBrief，请检查网络后重试；原计划不变。");
        }
        catch (XmlException)
        {
            return Failure("SIMBRIEF_XML_INVALID", "SimBrief OFP XML 格式无效或超过大小限制；原计划不变。");
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or UriFormatException)
        {
            return Failure("SIMBRIEF_FETCH_FAILED", "SimBrief 请求或响应读取失败；原计划不变。");
        }
    }

    private static SimBriefPlanResult CancelOrTimeout(CancellationToken cancellationToken) =>
        cancellationToken.IsCancellationRequested
            ? Failure("SIMBRIEF_CANCELLED", "SimBrief 读取已取消；原计划不变。")
            : Failure("SIMBRIEF_TIMEOUT", "SimBrief 读取超时，请稍后重试；原计划不变。");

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
    public static SimBriefPlanResult ParseDocument(XDocument doc, SimBriefAuthorization? authorization) =>
        ParseDocumentCore(doc, payload => new SimBriefPlanParser().Parse(
            authorization, payload, DateTimeOffset.UtcNow));

    // Only called by the per-request consent fetch path. Reject ambiguous known
    // fields instead of taking the first of duplicated sections/keys.
    private static SimBriefPlanResult ParseUsernameReadDocument(XDocument doc)
    {
        if (doc.Root is not { } root)
            return Failure("SIMBRIEF_OFP_INVALID", "SimBrief 未返回成功的 OFP，请检查用户名及是否已生成计划。");
        var known = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["fetch"] = ["status"], ["params"] = ["airac"],
            ["general"] = ["route", "initial_altitude", "sid_ident", "star_ident"],
            ["atc"] = ["callsign"], ["aircraft"] = ["icaocode", "icao_code"],
            ["origin"] = ["icao_code", "plan_rwy"], ["destination"] = ["icao_code", "plan_rwy"],
            ["alternate"] = ["icao_code"], ["navlog"] = []
        };
        foreach (var (section, fields) in known)
        {
            var entries = root.Elements(section).Take(2).ToArray();
            if (entries.Length > 1 || (entries.Length == 1
                && fields.Any(field => entries[0].Elements(field).Take(2).Count() > 1)))
                return Failure("SIMBRIEF_OFP_DUPLICATE", "OFP 包含重复计划字段，未采用不明确的计划。");
        }
        var aircraft = root.Element("aircraft");
        if (aircraft?.Element("icaocode") is { } firstCode
            && aircraft.Element("icao_code") is { } secondCode
            && !string.Equals(firstCode.Value.Trim(), secondCode.Value.Trim(), StringComparison.Ordinal))
            return Failure("SIMBRIEF_OFP_DUPLICATE", "OFP 机型字段存在冲突，未采用不明确的计划。");
        foreach (var fix in root.Element("navlog")?.Elements("fix") ?? [])
            if (new[] { "ident", "name", "type", "pos_lat", "pos_long", "via_airway", "altitude_feet", "time_total", "stage", "is_sid_star" }
                .Any(field => fix.Elements(field).Take(2).Count() > 1))
                return Failure("SIMBRIEF_OFP_DUPLICATE", "OFP 航路点包含重复字段，未采用不明确的计划。");
        var plan = ParseDocumentCore(doc, SimBriefPlanParser.ParsePayload);
        return UnifiedFlightPlanValidation.ValidateSimBrief(plan);
    }

    private static SimBriefPlanResult ParseDocumentCore(XDocument doc,
        Func<SimBriefPlanPayload, SimBriefPlanResult> parse)
    {
        var root = doc.Root;
        string? Read(string section, string field) => root?.Element(section)?.Element(field)?.Value.Trim();
        if (root?.Name.LocalName != "OFP"
            || !string.Equals(Read("fetch", "status"), "Success", StringComparison.OrdinalIgnoreCase))
            return Failure("SIMBRIEF_OFP_INVALID", "SimBrief 未返回成功的 OFP，请检查用户名及是否已生成计划。");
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
        var parsed = parse(payload);
        if (!parsed.IsAccepted) return parsed;
        var navlog = SimBriefNavlogParser.Parse(root?.Element("navlog"));
        parsed = parsed with
        {
            PlannedDepartureRunway = NormalizeRunway(Read("origin", "plan_rwy")),
            PlannedArrivalRunway = NormalizeRunway(Read("destination", "plan_rwy"))
        };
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

    public static string? NormalizeRunway(string? value)
    {
        var raw = value?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(raw)) return null;
        var suffix = raw[^1] is 'L' or 'C' or 'R' ? raw[^1].ToString() : "";
        var digits = raw[..(raw.Length - suffix.Length)];
        if (digits.Length is < 1 or > 2 || digits.Any(c => c is < '0' or > '9')
            || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number is < 1 or > 36) return null;
        return number.ToString("00", CultureInfo.InvariantCulture) + suffix;
    }

    private static SimBriefPlanResult Failure(string code, string message) => new()
    { Status = SimBriefPlanStatus.Rejected, Issues = [new(code, message)], Message = message };
}
