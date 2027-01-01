using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public enum HostFlightPhaseLinkageStatus
{
    /// <summary>A confirmed phase change drove the announcement workspaces.</summary>
    Triggered,

    /// <summary>Telemetry agrees with the current phase; nothing re-triggered.</summary>
    NoChange,

    /// <summary>A different phase is inferred but not yet debounce-confirmed.</summary>
    Debouncing,

    /// <summary>Missing, paused, malformed or stale telemetry; nothing triggered.</summary>
    RejectedTelemetry,

    /// <summary>Automatic linkage is switched off; nothing triggered.</summary>
    Disabled,

    /// <summary>Pilot takeover is active; automatic announcements are held.</summary>
    TakeoverActive
}

public sealed record HostFlightPhaseLinkageResult
{
    public HostFlightPhaseLinkageStatus Status { get; init; }
    public FlightPhase Phase { get; init; } = FlightPhase.Unknown;
    public string Message { get; init; } = string.Empty;
    public CaptainAnnouncementEnqueueResult? Captain { get; init; }
    public CabinAnnouncementStartResult? Cabin { get; init; }
    public CopilotChecklistActionResult? Checklist { get; init; }
    public DestinationIntroductionResult? Destination { get; init; }
}

/// <summary>
/// PC-13 producer linkage: fresh Bridge ownship telemetry -> derived
/// <see cref="FlightPhase"/> -> captain/cabin announcements, copilot
/// checklist phase and the destination-introduction window. Phase derivation
/// reuses <see cref="TelemetryFlightPhaseInferenceService"/> (debounce, legal
/// transitions, stale rejection); this layer never invents a phase from
/// missing, paused or expired telemetry, never re-triggers the same phase,
/// and stays silent while automatic linkage is off or pilot takeover is
/// active. Captain/cabin services additionally deduplicate against the
/// session <c>FlightPhaseChanged</c> path, so the two producers cannot
/// double-announce one phase. Takeoff-performance callouts are deliberately
/// not fed here: Bridge telemetry carries no indicated airspeed, gear or
/// flap fields, and ground speed must not be substituted for airspeed.
/// </summary>
public sealed class HostFlightPhaseAnnouncementLinkage
{
    private readonly HostCaptainAnnouncementWorkspace _captain;
    private readonly HostCabinAnnouncementWorkspace _cabin;
    private readonly HostCopilotChecklistWorkspace _checklist;
    private readonly HostDestinationIntroductionWorkspace _destination;
    private readonly TelemetryFlightPhaseOptions _options;
    private readonly TelemetryFlightPhaseInferenceService _inference;
    private readonly Func<string, FlightPhase?>? _sessionPhase;
    private DateTimeOffset _now;
    private FlightPhase _currentPhase = FlightPhase.Unknown;
    private bool _hasFlown;
    private bool _destinationSettled;

    public HostFlightPhaseAnnouncementLinkage(
        HostCaptainAnnouncementWorkspace captain,
        HostCabinAnnouncementWorkspace cabin,
        HostCopilotChecklistWorkspace checklist,
        HostDestinationIntroductionWorkspace destination,
        TelemetryFlightPhaseOptions? options = null,
        Func<string, FlightPhase?>? sessionPhase = null)
    {
        _captain = captain ?? throw new ArgumentNullException(nameof(captain));
        _cabin = cabin ?? throw new ArgumentNullException(nameof(cabin));
        _checklist = checklist ?? throw new ArgumentNullException(nameof(checklist));
        _destination = destination ?? throw new ArgumentNullException(nameof(destination));
        _sessionPhase = sessionPhase;
        _options = options ?? new TelemetryFlightPhaseOptions();
        _options.Validate();
        _inference = new TelemetryFlightPhaseInferenceService(_options, () => _now);
    }

    /// <summary>Last confirmed phase this linkage acted on.</summary>
    public FlightPhase CurrentPhase => _currentPhase;

    /// <summary>
    /// Forgets the derived phase (disconnect or flight change) so the next
    /// flight re-derives from scratch instead of inheriting stale state.
    /// </summary>
    public void Reset()
    {
        _currentPhase = FlightPhase.Unknown;
        _hasFlown = false;
        _destinationSettled = false;
        _inference.Reset();
    }

    /// <summary>
    /// Feeds one Bridge ownship telemetry payload. <paramref name="telemetryAge"/>
    /// is how old the payload is when observed; payloads older than the
    /// configured maximum age (or from the future) are rejected fail-closed.
    /// </summary>
    public HostFlightPhaseLinkageResult Observe(
        string aircraftKey,
        string? telemetryJson,
        string? callsign,
        DateTimeOffset now,
        TimeSpan telemetryAge,
        bool autoEnabled,
        bool takeoverActive, BridgeTelemetryObservation? liveTelemetry = null)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey))
            return Reject("航空器标识为空，阶段联动未触发。");
        if (!autoEnabled)
            return new HostFlightPhaseLinkageResult
            {
                Status = HostFlightPhaseLinkageStatus.Disabled,
                Phase = _currentPhase,
                Message = "阶段广播自动联动已关闭，未触发。"
            };
        if (takeoverActive)
            return new HostFlightPhaseLinkageResult
            {
                Status = HostFlightPhaseLinkageStatus.TakeoverActive,
                Phase = _currentPhase,
                Message = "飞行员接管中，阶段广播自动联动暂停，未触发。"
            };
        if (telemetryAge < TimeSpan.Zero || telemetryAge > _options.MaxTelemetryAge)
            return Reject("自机遥测已过期或时间异常，未触发阶段联动，不沿用旧阶段猜测。");
        if (!BridgeTelemetrySnapshotParser.TryParse(
                telemetryJson, callsign ?? string.Empty, now - telemetryAge,
                out var snapshot, out var aglFeet))
            return Reject("自机遥测缺失、暂停或字段无效，未触发阶段联动。");

        if (liveTelemetry is not null && liveTelemetry.Json == telemetryJson)
            snapshot = snapshot with { IndicatedAirspeedKnots = BridgeAircraftControlsReader.Read(liveTelemetry).IndicatedAirspeedKnots };

        // Mid-flight start: adopt the session's already-accepted phase as
        // the baseline without re-announcing it (the session event path
        // already fired); telemetry inference only allows Parked from
        // Unknown, so without this the linkage could never catch up.
        if (_currentPhase == FlightPhase.Unknown
            && _sessionPhase?.Invoke(aircraftKey.Trim()) is { } baseline
            && baseline != FlightPhase.Unknown && Enum.IsDefined(baseline))
        {
            _currentPhase = baseline;
            _hasFlown = baseline is not (FlightPhase.Parked or FlightPhase.Pushback
                or FlightPhase.Taxi);
            _inference.Reset();
            // Checklist has no session-event path, so align it on adoption.
            if (baseline == FlightPhase.GoAround)
                _checklist.ReportGoAround();
            else
                _checklist.SetPhase(MapChecklistPhase(baseline, _hasFlown));
        }

        _now = now;
        var inference = _inference.Infer(
            _currentPhase, snapshot,
            new TelemetryFlightPhaseContext { HeightAboveGroundFeet = aglFeet });

        if (!inference.ShouldTransition)
        {
            // The destination window may open late (session phase or flight
            // plan catching up); Sync is idempotent, so retry while in
            // Descent until it settles instead of missing the window.
            DestinationIntroductionResult? retry = null;
            if (_currentPhase == FlightPhase.Descent && !_destinationSettled)
                retry = SyncDestination(aircraftKey.Trim());
            return new HostFlightPhaseLinkageResult
            {
                Status = inference.Status == TelemetryPhaseInferenceStatus.Debouncing
                    ? HostFlightPhaseLinkageStatus.Debouncing
                    : inference.Status == TelemetryPhaseInferenceStatus.NoChange
                        ? HostFlightPhaseLinkageStatus.NoChange
                        : HostFlightPhaseLinkageStatus.RejectedTelemetry,
                Phase = _currentPhase,
                Message = inference.Message,
                Destination = retry
            };
        }

        var key = aircraftKey.Trim();
        var phase = inference.InferredPhase;
        _currentPhase = phase;
        if (phase is FlightPhase.Takeoff or FlightPhase.Climb or FlightPhase.Cruise
            or FlightPhase.Descent or FlightPhase.Approach or FlightPhase.GoAround)
            _hasFlown = true;

        var captain = _captain.NotifyPhase(key, phase);
        var cabin = _cabin.NotifyPhase(key, phase);
        var checklist = phase == FlightPhase.GoAround
            ? _checklist.ReportGoAround()
            : _checklist.SetPhase(MapChecklistPhase(phase, _hasFlown));
        DestinationIntroductionResult? destination = null;
        if (phase is FlightPhase.Descent or FlightPhase.Approach)
        {
            _destinationSettled = false;
            destination = SyncDestination(key);
        }

        return new HostFlightPhaseLinkageResult
        {
            Status = HostFlightPhaseLinkageStatus.Triggered,
            Phase = phase,
            Message = $"阶段联动：已确认进入{phase}，机长/客舱广播与检查单已同步"
                + (destination is null ? "。" : $"，目的地介绍：{destination.Message}"),
            Captain = captain,
            Cabin = cabin,
            Checklist = checklist,
            Destination = destination
        };
    }

    internal static CopilotChecklistPhase MapChecklistPhase(FlightPhase phase, bool hasFlown) =>
        phase switch
        {
            FlightPhase.Parked => hasFlown
                ? CopilotChecklistPhase.Shutdown
                : CopilotChecklistPhase.Preflight,
            FlightPhase.Pushback => CopilotChecklistPhase.EngineStart,
            FlightPhase.Taxi => CopilotChecklistPhase.Taxi,
            FlightPhase.Takeoff => CopilotChecklistPhase.Takeoff,
            FlightPhase.Climb => CopilotChecklistPhase.Climb,
            FlightPhase.Cruise => CopilotChecklistPhase.Cruise,
            FlightPhase.Descent => CopilotChecklistPhase.Descent,
            FlightPhase.Approach => CopilotChecklistPhase.Approach,
            FlightPhase.Landing => CopilotChecklistPhase.Landing,
            FlightPhase.GoAround => CopilotChecklistPhase.Approach,
            _ => CopilotChecklistPhase.Preflight
        };

    private DestinationIntroductionResult? SyncDestination(string key)
    {
        var result = _destination.Sync(key);
        _destinationSettled = result?.Status is DestinationIntroductionStatus.Queued
            or DestinationIntroductionStatus.AlreadyQueued
            or DestinationIntroductionStatus.AlreadyIntroduced
            or DestinationIntroductionStatus.CopyUnavailable;
        return result;
    }

    private HostFlightPhaseLinkageResult Reject(string message) => new()
    {
        Status = HostFlightPhaseLinkageStatus.RejectedTelemetry,
        Phase = _currentPhase,
        Message = message
    };
}
