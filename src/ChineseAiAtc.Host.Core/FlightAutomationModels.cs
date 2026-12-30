using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// How much the host trusts the source of an aircraft observation.
/// Only trusted simulator telemetry (or an explicit operator confirmation)
/// may auto-admit a session or drive automatic phase changes; anything else
/// is display data and never creates control state (R01.04).
/// </summary>
public enum AircraftObservationTrust
{
    Unknown,
    Untrusted,
    TrustedSimulator,
    OperatorConfirmed
}

/// <summary>Options for <see cref="HostFlightAutomationCoordinator"/>.</summary>
public sealed record HostFlightAutomationOptions
{
    /// <summary>Master switch for automatic telemetry phase application.</summary>
    public bool AutoPhaseEnabled { get; init; } = true;

    /// <summary>
    /// After a manual phase change, automatic application holds off for this
    /// long (pilot/operator highest control authority). Zero disables the hold.
    /// </summary>
    public TimeSpan ManualOverrideHoldDuration { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Maximum sessions created by automatic admission.</summary>
    public int MaxAutoAdmittedSessions { get; init; } = 32;

    /// <summary>Thresholds passed to the telemetry phase inference service.</summary>
    public TelemetryFlightPhaseOptions InferenceOptions { get; init; } = new();

    public void Validate()
    {
        if (ManualOverrideHoldDuration < TimeSpan.Zero)
            throw new ArgumentException(
                "手动覆盖保持时间不能为负。", nameof(ManualOverrideHoldDuration));
        if (MaxAutoAdmittedSessions < 1)
            throw new ArgumentException(
                "自动准入上限至少为 1。", nameof(MaxAutoAdmittedSessions));
        InferenceOptions.Validate();
    }
}

/// <summary>Outcome of feeding one telemetry sample to automatic phase application.</summary>
public enum AutomaticPhaseApplicationStatus
{
    /// <summary>Inferred phase was applied through the normal transition path.</summary>
    Applied,

    /// <summary>Telemetry agrees with the current phase.</summary>
    NoChange,

    /// <summary>Waiting for debounce confirmation; state unchanged.</summary>
    Debouncing,

    /// <summary>Inference was rejected (stale/invalid/insufficient/illegal); state unchanged.</summary>
    InferenceRejected,

    /// <summary>The session transition path rejected the suggested change; state unchanged.</summary>
    TransitionRejected,

    /// <summary>Automatic phase application is switched off.</summary>
    Disabled,

    /// <summary>A recent manual change holds off automation; state unchanged.</summary>
    ManualOverrideHold,

    /// <summary>No session exists for the aircraft key.</summary>
    SessionNotFound,

    /// <summary>The observation source is not trusted; state unchanged.</summary>
    UntrustedSource
}

public sealed record AutomaticPhaseApplicationResult
{
    public AutomaticPhaseApplicationStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public FlightPhase PreviousPhase { get; init; }
    public FlightPhase CurrentPhase { get; init; }
    public TelemetryFlightPhaseInference? Inference { get; init; }
    public FlightPhaseTransitionResult? Transition { get; init; }
    public DateTimeOffset? ManualHoldUntil { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsApplied => Status == AutomaticPhaseApplicationStatus.Applied;
}

/// <summary>
/// One candidate for automatic session admission, built from trusted
/// telemetry (user aircraft or a complete traffic snapshot target).
/// </summary>
public sealed record TrafficAdmissionCandidate
{
    public string AircraftKey { get; init; } = string.Empty;
    public string? Callsign { get; init; }
    public AircraftObservationTrust Trust { get; init; }

    /// <summary>Telemetry snapshot for conservative phase derivation, when available.</summary>
    public AircraftSnapshot? Snapshot { get; init; }

    /// <summary>
    /// Explicit trusted phase, when the source establishes one. When null the
    /// phase is derived conservatively (stopped on ground = Parked, otherwise
    /// Unknown) and never guessed beyond the evidence.
    /// </summary>
    public FlightPhase? TrustedPhase { get; init; }

    /// <summary>Trusted project airport record id for initial-station resolution.</summary>
    public string? AirportRecordId { get; init; }

    /// <summary>Trusted height above ground for inference context, when available.</summary>
    public double? HeightAboveGroundFeet { get; init; }

    /// <summary>
    /// Initial station explicitly confirmed by the operator in the Host UI.
    /// Used only when trusted airport evidence cannot assign a station;
    /// never inferred from telemetry.
    /// </summary>
    public AtcStation? OperatorInitialStation { get; init; }
}

/// <summary>
/// Guidance context registered by the host for one live session (PC-10:
/// R04.08 voice guidance + V07 autopilot linkage auto-linkage). The host's
/// trusted source supplies the R04.05 vector and the UTC time the state it
/// was built from was observed; nothing here is invented from telemetry
/// positions, and a later snapshot never refreshes
/// <see cref="ObservedAtUtc"/> — stale evidence fails closed and the host
/// must re-register fresh evidence. <see cref="Trust"/> defaults to
/// <see cref="AircraftObservationTrust.Unknown"/>, which is untrusted and
/// rejects fail-closed.
/// </summary>
public sealed record HostGuidanceLinkageContext
{
    public RadarVectorRequest? Vector { get; init; }
    public DateTimeOffset? ObservedAtUtc { get; init; }
    public AircraftObservationTrust Trust { get; init; } =
        AircraftObservationTrust.Unknown;
}

/// <summary>Outcome of one automatic guidance/linkage re-run (PC-10).</summary>
public enum HostGuidanceLinkageAutoStatus
{
    /// <summary>Rejected; safe default. Context kept unless ContextCleared.</summary>
    Rejected = 0,

    /// <summary>
    /// Voice guidance queued (or deduplicated) and linkage evaluated
    /// through the existing gated coordinators. Queued is not played and
    /// a prepared linkage command is not executed.
    /// </summary>
    Completed,

    /// <summary>Pilot takeover stopped the automatic re-run; manual paths remain.</summary>
    StoppedByPilotTakeover,

    /// <summary>
    /// Evidence was expired, untrusted or otherwise defective in the
    /// registered context itself; the context was cleared fail-closed and
    /// the host must re-register fresh evidence.
    /// </summary>
    EvidenceRejectedContextCleared
}

/// <summary>Result of one automatic guidance/linkage re-run (PC-10).</summary>
public sealed record HostGuidanceLinkageAutoResult
{
    public HostGuidanceLinkageAutoStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;

    /// <summary>Voice outcome; null when deduplicated or stopped by takeover.</summary>
    public HostVoiceRadarGuidanceResult? VoiceResult { get; init; }

    /// <summary>Linkage outcome; null when stopped by takeover.</summary>
    public HostAutopilotLinkageResult? LinkageResult { get; init; }

    /// <summary>Same vector fingerprint already queued; voice not re-queued.</summary>
    public bool VoiceDeduplicated { get; init; }

    /// <summary>Registered context was cleared; host must re-register.</summary>
    public bool ContextCleared { get; init; }
    public string Message { get; init; } = string.Empty;

    /// <summary>Always false offline: queued guidance is never reported played.</summary>
    public bool ActuallyPlayed => false;

    /// <summary>Always false offline: no real autopilot is connected.</summary>
    public bool ActuallyExecuted => false;
}

/// <summary>Outcome of one user-aircraft Bridge telemetry observation.</summary>
public sealed record HostUserTelemetryObservationResult
{
    public bool SessionActive { get; init; }
    public bool SessionChanged { get; init; }
    public string? Callsign { get; init; }
    public AutomaticPhaseApplicationResult? PhaseResult { get; init; }

    /// <summary>
    /// Automatic voice-guidance/autopilot-linkage re-run for the ownship
    /// session triggered by this telemetry snapshot (PC-10), when a
    /// guidance context is registered; otherwise null.
    /// </summary>
    public HostGuidanceLinkageAutoResult? GuidanceLinkageResult { get; init; }
    public string Message { get; init; } = string.Empty;
}

/// <summary>Outcome of one complete Bridge traffic snapshot observation.</summary>
public sealed record HostTrafficObservationResult
{
    public int AdmittedCount { get; init; }
    public int RemovedCount { get; init; }
    public int RejectedCount { get; init; }
    /// <summary>R04.02 source-separation violations in this snapshot.</summary>
    public int SeparationIssueCount { get; init; }
    /// <summary>Runway-conflict checks auto-run from this snapshot (R04.07).</summary>
    public int RunwayConflictCheckCount { get; init; }
    /// <summary>Guidance/linkage re-runs auto-run from this snapshot (PC-10).</summary>
    public int GuidanceLinkageCheckCount { get; init; }
    public string Message { get; init; } = string.Empty;
}

public enum TrafficAdmissionStatus
{
    Admitted,
    AlreadyAdmitted,
    RejectedUntrustedSource,
    RejectedInvalidCallsign,
    RejectedDuplicateKey,
    RejectedAmbiguousCallsign,
    RejectedCapacityReached,
    RejectedInvalidCandidate
}

public sealed record TrafficAdmissionResult
{
    public TrafficAdmissionStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string? Callsign { get; init; }
    public string? FlightId { get; init; }
    public FlightPhase Phase { get; init; }
    public InitialStationAssignment? StationAssignment { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsAdmitted => Status == TrafficAdmissionStatus.Admitted;
}

public enum FlightSessionRecoveryStatus
{
    Recovered,
    AlreadyLive,
    NotFound,
    CorruptIdentity,
    IdentityConflict,
    RegistrationRejected
}

public sealed record FlightSessionRecoveryResult
{
    public FlightSessionRecoveryStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public FlightIdentityRecord? Identity { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsRecovered => Status == FlightSessionRecoveryStatus.Recovered;
}

/// <summary>One bounded audit entry for automation decisions (R01.04).</summary>
public sealed record FlightAutomationAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;

    /// <summary>Machine-readable kind: PhaseApplied, PhaseRejected, ManualHold, Admitted, AdmissionRejected, Recovered, RecoveryRejected, StationAssigned, StationUnassigned.</summary>
    public string Kind { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
