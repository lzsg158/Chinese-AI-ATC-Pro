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

/// <summary>Outcome of one user-aircraft Bridge telemetry observation.</summary>
public sealed record HostUserTelemetryObservationResult
{
    public bool SessionActive { get; init; }
    public bool SessionChanged { get; init; }
    public string? Callsign { get; init; }
    public AutomaticPhaseApplicationResult? PhaseResult { get; init; }
    public string Message { get; init; } = string.Empty;
}

/// <summary>Outcome of one complete Bridge traffic snapshot observation.</summary>
public sealed record HostTrafficObservationResult
{
    public int AdmittedCount { get; init; }
    public int RemovedCount { get; init; }
    public int RejectedCount { get; init; }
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
