using System.Xml;
using System.Xml.Linq;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public enum HostFlightPlanStatus { Rejected, Accepted }

public sealed record HostFlightPlanResult
{
    public HostFlightPlanStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public SimBriefPlanResult? Plan { get; init; }
    public SimBriefAirportMatches? AirportMatches { get; init; }
    public string? SessionId { get; init; }
    /// <summary>Monotonic per-coordinator preview version; 0 means no accepted preview.
    /// Only the latest accepted preview for a session may be used for AIRAC checks.</summary>
    public long PreviewVersion { get; init; }
    public AiracCompatibilityResult? Airac { get; init; }
    public AircraftCompatibilityResult? Aircraft { get; init; }
    public string Message { get; init; } = string.Empty;
    public bool IsAccepted => Status == HostFlightPlanStatus.Accepted;
}

public sealed record HostFlightPlanAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    /// <summary>Audit text never contains credential material, only references.</summary>
    public string Message { get; init; } = string.Empty;
}

/// <summary>
/// MOD-12/14/15 host entry bound to a live session: SimBrief offline plan
/// parsing, AIRAC compatibility and aircraft capability degradation.
/// No SimBrief network, no licence bypass; audit carries no secrets.
/// </summary>
public sealed class HostFlightPlanCoordinator
{
    private const int MaxAuditEvents = 512;
    private readonly HostSessionWorkspace _workspace;
    private readonly HostLivePlanAirportIdentity? _liveAirportIdentity;
    private readonly SimBriefPlanParser _parser = new();
    private readonly AiracCompatibilityEvaluator _airac = new();
    private readonly AircraftCompatibilityEvaluator _aircraft = new();
    private readonly Func<DateTimeOffset> _clock;
    private readonly List<HostFlightPlanAuditEvent> _audit = [];

    public HostFlightPlanCoordinator(HostSessionWorkspace workspace,
        Func<DateTimeOffset>? clock = null, HostLivePlanAirportIdentity? liveAirportIdentity = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
        _liveAirportIdentity = liveAirportIdentity;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    private readonly object _auditGate = new();
    private readonly object _previewGate = new();
    private sealed record PreviewState(string SessionId, long Version, HostFlightPlanResult Result);
    private readonly Dictionary<string, PreviewState> _latestPreviews
        = new(StringComparer.Ordinal);
    private long _previewSequence;
    public IReadOnlyList<HostFlightPlanAuditEvent> AuditEvents
    { get { lock (_auditGate) return _audit.ToArray(); } }

    /// <summary>Fetch for the selected session, rejecting stale session results.
    /// Requires a locally granted, unrevoked authorization bound to the username;
    /// consent alone is not enough. Accepted means preview only, not active plan,
    /// clearance or COM change.</summary>
    public async Task<HostFlightPlanResult> FetchSimBriefPlanAsync(string? aircraftKey,
        string? username, bool consent, SimBriefAuthorization? authorization,
        CancellationToken cancellationToken = default, string? dataDirectory = null)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var session = _workspace.GetSummary(key)!;
        var plan = await new SimBriefLatestPlanProvider().FetchAsync(
            username, consent, authorization, cancellationToken);
        if (_workspace.GetSummary(key)?.SessionId != session.SessionId || cancellationToken.IsCancellationRequested)
            return new() { Status = HostFlightPlanStatus.Rejected, AircraftKey = key,
                Message = "航空器会话已改变或请求取消，未应用计划。" };
        return ReviewPreview(key, session.SessionId, plan, dataDirectory);
    }

    /// <summary>Compatibility SimBrief window: one explicit username read,
    /// without the former local standing grant. Session identity is checked
    /// before/after the request and the result is only a preview.</summary>
    public async Task<HostFlightPlanResult> FetchLatestSimBriefPlanAsync(string? aircraftKey,
        string? username, bool consent, CancellationToken cancellationToken = default)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var session = _workspace.GetSummary(key)!;
        var plan = await new SimBriefLatestPlanProvider().FetchLatestAsync(username, consent, cancellationToken);
        if (cancellationToken.IsCancellationRequested || _workspace.GetSummary(key)?.SessionId != session.SessionId)
            return new() { AircraftKey = key, Message = "航空器会话已改变或请求取消，未应用计划。" };
        return ReviewPreview(key, session.SessionId, plan);
    }

    // Only the unified workspace calls this with its accepted in-memory draft.
    // No new activation authority: ReviewPreview then ActivatePreview are the
    // same existing session/callsign/version checks used by other entry points.
    internal HostFlightPlanResult ReviewUnifiedPreview(string aircraftKey, string sessionId,
        SimBriefPlanResult plan, string dataDirectory) =>
        ReviewPreview(aircraftKey, sessionId, plan, dataDirectory);

    /// <summary>Explicit user action: parse a locally saved SimBrief OFP XML file.
    /// This never performs a network request and never claims SimBrief acquisition;
    /// the user must confirm the file is their own. Parsing does not validate
    /// navigation identity or activate a flight plan.</summary>
    public HostFlightPlanResult ImportOfflineOfpFile(string? aircraftKey,
        string? filePath, bool userConfirmed)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        HostFlightPlanResult Reject(string message)
        {
            Audit(key, "SimBriefOfflineFileRejected", message);
            return new() { AircraftKey = key, Message = message };
        }
        if (!userConfirmed)
            return Reject("请确认该本机 OFP 文件属于本人并主动授权解析。");
        if (string.IsNullOrWhiteSpace(filePath))
            return Reject("未选择本机 OFP 文件。");
        var session = _workspace.GetSummary(key);
        if (session is null)
            return Reject("航空器会话已失效，未读取本机 OFP 文件。");
        try
        {
            var info = new FileInfo(filePath);
            if (!info.Exists)
                return Reject("本机 OFP 文件不存在。");
            if (info.Length > 8_000_000)
                return Reject("本机 OFP 文件超过大小限制，未解析。");
            using var stream = File.OpenRead(filePath);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 8_000_000
            });
            var document = XDocument.Load(reader, LoadOptions.None);
            var plan = SimBriefLatestPlanProvider.ParseDocument(document);
            if (!plan.IsAccepted)
            {
                Audit(key, "SimBriefOfflineFileRejected", plan.Message);
                return new() { AircraftKey = key, SessionId = session.SessionId,
                    Plan = plan, Message = plan.Message };
            }
            return ReviewPreview(key, session.SessionId, plan);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or XmlException or ArgumentException or NotSupportedException
            or System.Security.SecurityException or InvalidOperationException)
        {
            return Reject("本机 OFP 文件读取失败或格式无效；原计划不变。");
        }
    }

    /// <summary>Explicit user action: parse OFP XML text (for example from the
    /// clipboard) with the ported StormATC-compatible reader, preserving navlog
    /// fixes and their issues. Preview only; never activates or writes COM.</summary>
    public HostFlightPlanResult ImportOfflineOfpXml(string? aircraftKey,
        string? xml, bool userConfirmed)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        HostFlightPlanResult Reject(string message)
        {
            Audit(key, "SimBriefOfflineFileRejected", message);
            return new() { AircraftKey = key, Message = message };
        }
        if (!userConfirmed)
            return Reject("请确认该 OFP 文本属于本人并主动授权解析。");
        if (string.IsNullOrWhiteSpace(xml))
            return Reject("未提供 OFP XML 内容。");
        if (xml.Length > 8_000_000)
            return Reject("OFP XML 超过大小限制，未解析。");
        var session = _workspace.GetSummary(key);
        if (session is null)
            return Reject("航空器会话已失效，未读取 OFP XML。");
        var plan = new SimBriefOfpXmlReader().ReadXml(xml);
        if (!plan.IsAccepted)
        {
            Audit(key, "SimBriefOfflineFileRejected", plan.Message);
            return new() { AircraftKey = key, SessionId = session.SessionId,
                Plan = plan, Message = plan.Message };
        }
        return ReviewPreview(key, session.SessionId, plan);
    }

    public HostFlightPlanResult ImportSimBriefPlan(string? aircraftKey,
        SimBriefAuthorization? authorization, SimBriefPlanPayload? payload)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var session = _workspace.GetSummary(key)!;
        var plan = _parser.Parse(authorization, payload, _clock());
        return ReviewPreview(key, session.SessionId, plan);
    }

    /// <summary>Preview only: verify exact session and callsign, then use the same
    /// airport catalogue and reviewed mapping ledger as other Host features.
    /// Never activate an unverified plan, mutate ATC state, or write COM.</summary>
    private HostFlightPlanResult ReviewPreview(string key, string sessionId,
        SimBriefPlanResult plan, string? dataDirectory = null)
    {
        var session = _workspace.GetSummary(key);
        if (session is null || session.SessionId != sessionId)
            return new() { AircraftKey = key, Message = "航空器会话已失效。" };
        static string Normalize(string? callsign) =>
            AirlineCallsignCatalog.TryNormalizeCallsign(callsign, out var canonical) ? canonical
            : string.Concat((callsign ?? string.Empty).Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        if (!plan.IsAccepted)
        {
            Audit(key, "SimBriefPlanRejected", plan.Message);
            return new() { AircraftKey = key, SessionId = sessionId, Plan = plan, Message = plan.Message };
        }
        if (string.IsNullOrWhiteSpace(session.Callsign) || session.Callsign == "未知呼号"
            || Normalize(session.Callsign) != Normalize(plan.Callsign))
        {
            const string message = "飞行计划呼号与当前航空器不一致，未导入当前会话。";
            Audit(key, "SimBriefCallsignMismatch", message);
            return new() { AircraftKey = key, SessionId = sessionId, Message = message };
        }

        SimBriefAirportMatches matches;
        if (_liveAirportIdentity is not null)
        {
            // A draft is never treated as a current simulator plan. Preview
            // shows unverified identity until the pilot activates it and the
            // live whole-pair query completes.
            SimBriefAirportMatch Pending(string? icao) => new(icao, null,
                "待激活后由当前模拟器设施核实；不读取历史映射。");
            matches = new(Pending(plan.OriginIcao), Pending(plan.DestinationIcao), Pending(plan.AlternateIcao));
        }
        else
        {
            AirportCatalog? catalog = null;
            MsfsAirportMappingLedger? ledger = null;
            try
            {
                var path = dataDirectory ?? HostManualRouteWorkspace.DefaultDataDirectory;
                catalog = AirportCatalogJson.Deserialize(File.ReadAllText(Path.Combine(path, "airport-catalog.json")));
                ledger = MsfsAirportMappingLedgerJson.Deserialize(File.ReadAllText(Path.Combine(path, "msfs-airport-mapping.json")));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
                or ArgumentException or NotSupportedException or System.Security.SecurityException)
            {
                catalog = null; ledger = null;
            }

            matches = SimBriefAirportMatcher.Match(plan, catalog, ledger);
        }
        var routeText = plan.RouteAnalysis is { } route
            ? route.IsSyntaxValid
                ? $" 航路语法解析为 {route.Legs.Count} 段；导航身份未验证。"
                : $" 航路存在 {route.Issues.Count} 项语法问题；原文已保留。"
            : " 航路结构未解析。";
        var matchText = plan.Source == SimBriefPlanSource.ManualInput
            ? " 起降机场使用目录项目编号；模拟器 ICAO 映射未验证。"
            : matches.HasRequiredMatches
                ? " 起降机场身份已匹配。"
                : _liveAirportIdentity is not null ? " 起降机场将在激活并连接游戏后实时核实。"
                    : " 起降机场尚未全部匹配。";
        var previewVersion = NextPreviewSequence(key);
        var messageText = plan.Message + routeText + matchText
            + $" 预览版本 #{previewVersion}，仅保留预览，计划未激活。";
        Audit(key, plan.Source == SimBriefPlanSource.ManualInput ? "ManualPreviewReviewed" : "SimBriefPreviewReviewed", messageText);
        var result = new HostFlightPlanResult
        {
            Status = HostFlightPlanStatus.Accepted, AircraftKey = key,
            SessionId = sessionId, Plan = plan, AirportMatches = matches,
            PreviewVersion = previewVersion, Message = messageText
        };
        StorePreview(key, sessionId, result);
        return result;
    }

    /// <summary>Checks evidence against a specific OFP preview, without activating it.
    /// The caller must still obtain independent navigation evidence from real adapters.</summary>
    public HostFlightPlanResult CheckPreviewAirac(string? aircraftKey,
        HostFlightPlanResult? preview, AiracCompatibilityRequest? request)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var session = _workspace.GetSummary(key);
        HostFlightPlanResult Reject(string message)
        {
            Audit(key, "AiracPreviewRejected", message);
            return new() { AircraftKey = key, SessionId = session?.SessionId, Message = message };
        }
        if (session is null || preview is not { IsAccepted: true, Plan: { } plan }
            || preview.AircraftKey != key || preview.SessionId != session.SessionId)
            return Reject("飞行计划预览与当前航空器会话不一致。");
        if (!IsCurrentPreview(key, session.SessionId, preview.PreviewVersion))
            return Reject("飞行计划预览版本已失效，请重新读取 OFP 预览。");
        void MarkFailed(string message) => UpdatePreview(key, session.SessionId,
            preview with
            {
                Airac = new AiracCompatibilityResult
                {
                    Status = AiracCompatibilityStatus.Rejected, Message = message
                }
            });
        if (plan.RouteAnalysis?.IsSyntaxValid != true || plan.Navlog.Count == 0
            || plan.Issues.Any(i => i.Code.StartsWith("SIMBRIEF_NAVLOG_", StringComparison.Ordinal)))
        {
            MarkFailed("缺少完整航路语法或导航日志，未进行兼容判定。");
            return Reject("缺少完整航路语法或导航日志，未进行兼容判定。");
        }
        if (request?.RequestedWaypoints is not { } requested
            || !requested.SequenceEqual(plan.Navlog.Select(f => f.Identifier), StringComparer.Ordinal))
        {
            MarkFailed("导航证据的航点顺序与 OFP 导航日志不一致。");
            return Reject("导航证据的航点顺序与 OFP 导航日志不一致。");
        }
        if (!AiracCompatibilityEvaluator.IsValidCycle(plan.AiracCycle)
            || request.Cycles?.Count(c => c?.SourceName == "SimBrief" && c.Cycle == plan.AiracCycle) != 1)
        {
            MarkFailed("SimBrief 周期证据与 OFP 不一致。");
            return Reject("SimBrief 周期证据与 OFP 不一致。");
        }
        var result = _airac.Evaluate(request);
        if (_workspace.GetSummary(key)?.SessionId != session.SessionId)
            return Reject("航空器会话已改变，兼容结果未应用。");
        var updated = preview with
        {
            Status = result.IsAccepted ? HostFlightPlanStatus.Accepted : HostFlightPlanStatus.Rejected,
            Airac = result, Message = result.Message + " 仅兼容预览，计划未激活。"
        };
        UpdatePreview(key, session.SessionId, updated);
        Audit(key, result.IsAccepted ? "AiracPreviewCompatible" : "AiracPreviewConflict", result.Message);
        return updated;
    }

    /// <summary>Explicit pilot confirmation of the current preview. Activation is
    /// permitted in a live session only for the latest accepted preview version;
    /// it binds plan context to the session and never claims navigation identity,
    /// changes COM frequencies, or bypasses AIRAC/aircraft conflicts.</summary>
    public HostFlightPlanResult ActivatePreview(string? aircraftKey,
        long previewVersion, bool pilotConfirmed)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var session = _workspace.GetSummary(key)!;
        HostFlightPlanResult Reject(string message)
        {
            Audit(key, "FlightPlanActivationRejected", message);
            return new() { AircraftKey = key, SessionId = session.SessionId,
                PreviewVersion = previewVersion, Message = message };
        }
        if (!pilotConfirmed)
            return Reject("飞行员未明确确认该飞行计划，未激活。");
        HostFlightPlanResult? stored;
        lock (_previewGate)
        {
            stored = _latestPreviews.TryGetValue(key, out var current)
                && current.Version == previewVersion && current.SessionId == session.SessionId
                ? current.Result
                : null;
        }
        if (stored is null)
            return Reject("飞行计划预览版本已失效或不属于当前会话，未激活。");
        if (stored.Status != HostFlightPlanStatus.Accepted)
            return Reject("飞行计划预览未通过校验，未激活。");
        var activation = _workspace.ActivateFlightPlan(key, new FlightPlanActivationRequest
        {
            PreviewVersion = previewVersion,
            PilotConfirmed = pilotConfirmed,
            Callsign = stored.Plan?.Callsign,
            Plan = stored.Plan,
            Airac = stored.Airac,
            Aircraft = stored.Aircraft
        });
        if (!activation.IsAccepted)
            return Reject(activation.Message);
        var active = stored with { Status = HostFlightPlanStatus.Accepted, Message = activation.Message };
        UpdatePreview(key, session.SessionId, active);
        Audit(key, "FlightPlanActivated", activation.Message);
        return active;
    }

    public HostFlightPlanResult CheckAirac(string? aircraftKey,
        AiracCompatibilityRequest? request)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var result = _airac.Evaluate(request);
        Audit(key, result.IsAccepted ? "AiracCompatible" : "AiracConflict", result.Message);
        return new()
        {
            Status = result.IsAccepted ? HostFlightPlanStatus.Accepted : HostFlightPlanStatus.Rejected,
            AircraftKey = key, Airac = result, Message = result.Message
        };
    }

    public HostFlightPlanResult CheckAircraft(string? aircraftKey,
        AircraftCapabilityProfile? profile)
    {
        if (Gate(aircraftKey) is { } rejected) return rejected;
        var key = aircraftKey!.Trim();
        var result = _aircraft.Evaluate(profile);
        Audit(key, result.AtcContinues ? "AircraftChecked" : "AircraftRejected",
            result.Message);
        return new()
        {
            // Degraded still accepts: ATC continues with isolated features.
            Status = result.AtcContinues ? HostFlightPlanStatus.Accepted : HostFlightPlanStatus.Rejected,
            AircraftKey = key, Aircraft = result, Message = result.Message
        };
    }

    private long NextPreviewSequence(string key)
    {
        lock (_previewGate)
        {
            // Different tool windows may create separate coordinators. A new
            // preview must not restart at version one after an active plan.
            _previewSequence = Math.Max(_previewSequence, _workspace.GetActiveFlightPlan(key)?.PreviewVersion ?? 0);
            return ++_previewSequence;
        }
    }

    private void StorePreview(string key, string sessionId, HostFlightPlanResult result)
    {
        lock (_previewGate)
            _latestPreviews[key] = new PreviewState(sessionId, result.PreviewVersion, result);
    }

    private void UpdatePreview(string key, string sessionId, HostFlightPlanResult result)
    {
        lock (_previewGate)
        {
            if (!_latestPreviews.TryGetValue(key, out var current)
                || current.SessionId != sessionId || current.Version != result.PreviewVersion)
                return;
            _latestPreviews[key] = new PreviewState(sessionId, result.PreviewVersion, result);
        }
    }

    private bool IsCurrentPreview(string key, string sessionId, long version)
    {
        if (version <= 0) return false;
        lock (_previewGate)
            return _latestPreviews.TryGetValue(key, out var current)
                && current.Version == version && current.SessionId == sessionId;
    }

    private HostFlightPlanResult? Gate(string? aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey?.Trim()))
            return new()
            {
                Status = HostFlightPlanStatus.Rejected,
                Message = "航空器标识缺失，飞行计划判定未应用。"
            };
        if (_workspace.GetSummary(aircraftKey.Trim()) is null)
            return new()
            {
                Status = HostFlightPlanStatus.Rejected,
                AircraftKey = aircraftKey.Trim(),
                Message = "未找到航空器会话，飞行计划判定未应用。"
            };
        return null;
    }

    private void Audit(string key, string kind, string message)
    {
        lock (_auditGate)
        {
            _audit.Add(new() { Timestamp = _clock(), AircraftKey = key, Kind = kind, Message = message });
            if (_audit.Count > MaxAuditEvents) _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
        }
    }
}
