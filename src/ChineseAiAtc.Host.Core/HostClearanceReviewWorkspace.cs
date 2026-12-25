using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// One operator-supplied offline request for the safety clearance gate. The
/// evidence block describes only what the operator explicitly declares; every
/// omitted or unknown input stays Unknown, and nothing is inferred from live
/// simulator state.
/// </summary>
public sealed record HostClearanceReviewRequest
{
    public string Callsign { get; init; } = string.Empty;
    public string AirportId { get; init; } = string.Empty;
    public AtcStation ActiveStation { get; init; } = AtcStation.Unknown;
    public FlightPhase FlightPhase { get; init; } = FlightPhase.Unknown;
    public AtcIntent Intent { get; init; } = AtcIntent.Unknown;
    public string? Runway { get; init; }
    public string? GroundRouteId { get; init; }
    public DateTimeOffset? NowUtc { get; init; }
    public OfflineEvidencePolicy? Policy { get; init; }
    public HostClearanceEvidence Evidence { get; init; } = new();
}

/// <summary>Explicit, file-supplied observation states for one offline review.</summary>
public sealed record HostClearanceEvidence
{
    public TrafficProjectionStatus TrafficStatus { get; init; } = TrafficProjectionStatus.Unknown;
    public RunwayObservationStatus RunwayStatus { get; init; } = RunwayObservationStatus.Unknown;
    public string? RunwayDesignator { get; init; }
    public string? Metar { get; init; }
    public DateTimeOffset? MetarObservedAtUtc { get; init; }
    public bool ActiveRadioVerified { get; init; }
    public GroundAreaSafetyStatus StandAreaStatus { get; init; } = GroundAreaSafetyStatus.Unknown;
    public GroundRouteValidationStatus GroundRouteStatus { get; init; } = GroundRouteValidationStatus.Unknown;
    public RunwayCrossingAuthorizationStatus RunwayCrossingStatus { get; init; } =
        RunwayCrossingAuthorizationStatus.Unknown;
}

/// <summary>Result of one offline safety-clearance review.</summary>
public sealed record HostClearanceReviewResult(
    bool Evaluated,
    string Message,
    ClearanceValidationResult? Validation,
    OperationalClearanceEvidenceSnapshot? Evidence,
    string SessionId);

/// <summary>
/// Host-facing, read-only offline entry for the R01.10 safety clearance gate.
/// The request file supplies the proposal and explicit evidence inputs; the
/// workspace runs the real <see cref="OperationalClearanceGate"/> through a new
/// <see cref="AtcSession"/> using the explicit offline evidence adapter. A
/// positive result is only a candidate for controller review, never an issued
/// clearance; this workspace never touches MSFS, COM, radios or a logbook.
/// Production evidence sources and real-device acceptance remain separate.
/// </summary>
public sealed class HostClearanceReviewWorkspace
{
    public const int MaximumRequestBytes = 2 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        MaxDepth = 64,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Reads a bounded UTF-8 request file and runs one offline review.</summary>
    public async Task<HostClearanceReviewResult> ReviewFileAsync(
        string? filePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return Failed("请选择许可审核请求 JSON 文件。");

        string json;
        try
        {
            var fullPath = Path.GetFullPath(filePath);
            var file = new FileInfo(fullPath);
            if (!file.Exists)
                return Failed("未找到许可审核请求文件。");
            if (file.Length > MaximumRequestBytes)
                return Failed($"许可审核请求文件超过 {MaximumRequestBytes} 字节上限。");
            json = File.ReadAllText(fullPath, new UTF8Encoding(false, true));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or SecurityException
            or DecoderFallbackException)
        {
            return Failed($"读取许可审核请求文件失败：{error.Message}");
        }

        return await ReviewAsync(json, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Parses one request and evaluates it through the real gate. Missing or
    /// malformed input is reported as a Host error; a gate rejection is still a
    /// completed review and is returned as Evaluated=true with its failures.
    /// </summary>
    public async Task<HostClearanceReviewResult> ReviewAsync(
        string? json, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Failed("许可审核请求 JSON 为空。");

        HostClearanceReviewRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<HostClearanceReviewRequest>(json, JsonOptions);
        }
        catch (Exception error) when (error is JsonException or NotSupportedException
            or InvalidOperationException)
        {
            return Failed($"许可审核请求 JSON 无效：{error.Message}");
        }
        if (request is null)
            return Failed("许可审核请求内容为空。");
        if (!Enum.IsDefined(request.ActiveStation) || request.ActiveStation == AtcStation.Unknown)
            return Failed("请求缺少有效的当前席位 activeStation。");
        if (!Enum.IsDefined(request.FlightPhase) || request.FlightPhase == FlightPhase.Unknown)
            return Failed("请求缺少有效的飞行阶段 flightPhase。");
        if (!Enum.IsDefined(request.Intent))
            return Failed("请求缺少有效的意图 intent。");
        if (request.Evidence is null)
            return Failed("请求缺少证据输入 evidence。");

        var policy = request.Policy ?? new OfflineEvidencePolicy();
        if (!policy.IsValid)
            return Failed("请求的安全审核策略 policy 无效。");

        var evidence = request.Evidence;
        MetarObservation? metar = null;
        if (!string.IsNullOrWhiteSpace(evidence.Metar))
        {
            var parsed = MetarReportParser.Parse(evidence.Metar);
            if (!parsed.Success || parsed.Observation is null)
                return Failed($"请求的 METAR 无法解析：{parsed.Error ?? "未知原因"}");
            if (evidence.MetarObservedAtUtc is null)
                return Failed("提供 metar 时必须同时提供 metarObservedAtUtc。");
            metar = parsed.Observation;
        }
        else if (evidence.MetarObservedAtUtc is not null)
        {
            return Failed("提供 metarObservedAtUtc 时必须同时提供 metar。");
        }

        var now = (request.NowUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var inputs = new OfflineEvidenceInputs
        {
            Traffic = BuildTraffic(evidence.TrafficStatus),
            Runway = BuildRunway(request.AirportId, request.Runway, evidence),
            Metar = metar,
            MetarObservedAtUtc = evidence.MetarObservedAtUtc?.ToUniversalTime(),
            ActiveRadioVerified = evidence.ActiveRadioVerified,
            StandAreaStatus = evidence.StandAreaStatus,
            GroundRouteStatus = evidence.GroundRouteStatus,
            GroundRouteId = request.GroundRouteId,
            RunwayCrossingStatus = evidence.RunwayCrossingStatus
        };

        var provider = new OfflineOperationalClearanceEvidenceProvider(() => inputs, policy, () => now);
        var session = new AtcSession(
            operationalClearanceGate: new OperationalClearanceGate(provider));
        session.UpdateAircraft(new AircraftSnapshot { Callsign = request.Callsign });
        if (!session.TrySetInitialFlightState(request.FlightPhase, request.ActiveStation))
            return Failed("无法初始化审核会话的飞行阶段或当前席位。");

        var proposal = new OperationalClearanceProposal
        {
            SessionId = session.SessionId,
            Callsign = request.Callsign,
            AirportId = request.AirportId,
            Intent = request.Intent,
            RequestedByStation = request.ActiveStation,
            Runway = request.Runway,
            GroundRouteId = request.GroundRouteId
        };

        ClearanceValidationResult validation;
        try
        {
            validation = await session.ReviewOperationalClearanceAsync(
                proposal, request.AirportId, now, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException
            or NotSupportedException)
        {
            return Failed($"许可审核执行失败：{error.Message}");
        }

        var failureText = string.Join("、", validation.Failures.Select(DescribeFailure));
        var message = validation.CanPresentForControllerReview
            ? "安全审核通过，可提交管制员复核；尚未发出许可。"
            : $"安全审核未通过：{failureText}；未发出许可。";
        return new HostClearanceReviewResult(
            true,
            message,
            validation,
            validation.EvidenceSnapshot,
            session.SessionId);
    }

    private static TrafficSeparationAssessment BuildTraffic(TrafficProjectionStatus status)
    {
        var (projection, reason) = status switch
        {
            TrafficProjectionStatus.NoConflictWithinProjection =>
                (status, TrafficSeparationEvaluationReason.NoConflictWithinConfiguredModel),
            TrafficProjectionStatus.ConflictPredicted =>
                (status, TrafficSeparationEvaluationReason.ConflictDetected),
            _ => (TrafficProjectionStatus.Unknown,
                TrafficSeparationEvaluationReason.TrafficSnapshotUnavailable)
        };
        return new TrafficSeparationAssessment(
            projection,
            reason,
            0,
            0,
            0,
            Array.Empty<TrafficConflictPair>());
    }

    private static RunwayOccupancyAssessment BuildRunway(
        string airportId, string? runway, HostClearanceEvidence evidence)
    {
        var (reason, status) = evidence.RunwayStatus switch
        {
            RunwayObservationStatus.AircraftOnRunway =>
                (RunwayOccupancyEvaluationReason.AircraftDetectedOnRunway, evidence.RunwayStatus),
            RunwayObservationStatus.LowAircraftWithinRunwayFootprint =>
                (RunwayOccupancyEvaluationReason.LowAircraftDetectedWithinRunwayFootprint, evidence.RunwayStatus),
            RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet =>
                (RunwayOccupancyEvaluationReason.NoSurfaceOrLowAircraftDetectedWithinObservedSet, evidence.RunwayStatus),
            _ => (RunwayOccupancyEvaluationReason.FacilityUnavailableOrStale,
                RunwayObservationStatus.Unknown)
        };
        return new RunwayOccupancyAssessment(
            status,
            reason,
            null,
            airportId,
            string.IsNullOrWhiteSpace(evidence.RunwayDesignator) ? runway : evidence.RunwayDesignator,
            null,
            null,
            0,
            null,
            null,
            null,
            Array.Empty<RunwayAircraftContact>());
    }

    private static HostClearanceReviewResult Failed(string message) =>
        new(false, message, null, null, string.Empty);

    private static string DescribeFailure(ClearanceValidationFailure failure) => failure switch
    {
        ClearanceValidationFailure.EvidenceProviderUnavailable => "无证据提供器",
        ClearanceValidationFailure.EvidenceProviderFailure => "证据提供器失败",
        ClearanceValidationFailure.EvidenceUnavailable => "证据不可用",
        ClearanceValidationFailure.InvalidProposal => "申请无效",
        ClearanceValidationFailure.UnsupportedIntent => "不支持的意图",
        ClearanceValidationFailure.InvalidContext => "会话上下文无效",
        ClearanceValidationFailure.ContextMismatch => "会话上下文不匹配",
        ClearanceValidationFailure.StationNotAllowed => "当前席位不允许该申请",
        ClearanceValidationFailure.FlightPhaseNotAllowed => "当前阶段不允许该申请",
        ClearanceValidationFailure.InvalidEvidence => "证据结构无效",
        ClearanceValidationFailure.StaleEvidence => "证据过期",
        ClearanceValidationFailure.RadioNotVerified => "活动无线电未验证",
        ClearanceValidationFailure.StandAreaNotClear => "停机位区未确认清爽",
        ClearanceValidationFailure.GroundRouteNotValidated => "地面路线未验证",
        ClearanceValidationFailure.RunwayCrossingNotAuthorized => "跑道穿越未授权",
        ClearanceValidationFailure.RunwayMismatch => "跑道不匹配",
        ClearanceValidationFailure.RunwayNotClear => "跑道未确认空闲",
        ClearanceValidationFailure.WeatherNotWithinLimits => "气象未确认在限值内",
        ClearanceValidationFailure.TrafficSeparationNotConfirmed => "交通间隔未确认",
        _ => failure.ToString()
    };
}
