namespace ChineseAiAtc.Core.Models;

/// <summary>
/// What a traffic object is (R04.02). Unknown is the safe default: the
/// current Bridge enumeration provides no trustworthy AI/multiplayer flag,
/// so simulator targets stay Unknown instead of being guessed as AI.
/// </summary>
public enum TrafficObjectKind
{
    Unknown,
    Ownship,
    AiTraffic,
    MultiplayerTraffic,
    ExternalRealFlight
}

/// <summary>
/// Which input lane a traffic object arrived through (R04.01-R04.03,
/// R04.10, R16.02-R16.04). Lanes are never merged: ownship telemetry,
/// simulator traffic, a future multiplayer adapter and external real
/// flights keep separate identities even when callsigns coincide.
/// </summary>
public enum TrafficSourceLane
{
    Unknown,
    OwnshipTelemetry,
    SimulatorTraffic,
    MultiplayerAdapter,
    ExternalRealFlight
}

/// <summary>
/// Source whitelist for traffic classification. A kind is confirmed only
/// when the claimed kind, the lane and the source all match this table;
/// anything else stays Unknown (fail-closed). The whitelist classifies
/// the claimed source, it does not authenticate the caller: host entry
/// points must only supply a whitelisted source from the real entry that
/// owns it, never from a payload string.
///
/// <see cref="AiFlag"/> and <see cref="MultiplayerVerified"/> are reserved
/// names for future producers. The current Bridge does not emit either,
/// so today no simulator target can be confirmed AI or multiplayer.
/// </summary>
public static class TrafficClassificationSources
{
    /// <summary>Existing Bridge traffic enumeration source.</summary>
    public const string SimulatorBridge = "MSFS2024_SIMCONNECT";

    /// <summary>Reserved entry identity for ownship (user aircraft) telemetry.</summary>
    public const string OwnshipBridge = "MSFS2024_SIMCONNECT_USER";

    /// <summary>Reserved: a future trustworthy per-target AI flag from the Bridge.</summary>
    public const string AiFlag = "MSFS2024_SIMCONNECT_AI_FLAG";

    /// <summary>Reserved: a future multiplayer adapter with verifiable identifiers.</summary>
    public const string MultiplayerVerified = "MULTIPLAYER_ADAPTER_VERIFIED";

    /// <summary>True for every source that belongs to the simulator side.</summary>
    public static bool IsSimulatorSource(string? source) =>
        source?.Trim() is SimulatorBridge or OwnshipBridge or AiFlag;

    /// <summary>Stable key of the ownship session; never a traffic-lane key.</summary>
    public const string OwnshipStableKey = "sim:user";
}

/// <summary>
/// One traffic object as presented for classification/separation checks.
/// <see cref="ClaimedKind"/> is what the producer claims; it is only
/// believed when lane and source whitelist it (see
/// <see cref="TrafficClassificationSources"/>).
/// </summary>
public sealed record TrafficClassificationEvidence
{
    public string? StableKey { get; init; }
    public TrafficSourceLane Lane { get; init; }
    public TrafficObjectKind ClaimedKind { get; init; }
    public string? Source { get; init; }
    public string? Callsign { get; init; }
}

/// <summary>One separation/classification problem: stable code plus Chinese text.</summary>
public sealed record TrafficSeparationIssue(string Code, string Message, string? StableKey);

/// <summary>
/// Classification result for one object. The default instance is Unknown,
/// unconfirmed and cannot establish a session, so a forgotten assignment
/// never promotes a target. <see cref="CanEstablishSession"/> only means
/// classification/separation allow it; snapshot completeness and callsign
/// gates at the host entry still apply.
/// </summary>
public sealed record TrafficClassification
{
    public string StableKey { get; init; } = string.Empty;
    public TrafficSourceLane Lane { get; init; }
    public TrafficObjectKind Kind { get; init; }
    public bool IsKindConfirmed { get; init; }
    public string Source { get; init; } = string.Empty;
    public string Label { get; init; } = "交通类型未知（来源未确认，不猜测）";
    public bool CanEstablishSession { get; init; }
    public IReadOnlyList<TrafficSeparationIssue> Issues { get; init; } = [];
}

/// <summary>
/// Separation verdict over a set of objects from any lanes. Separated
/// means no issue was found; it never merges lanes and never proves a
/// lane is empty (an absent lane is unknown, not zero traffic).
/// </summary>
public sealed record TrafficSeparationResult
{
    public IReadOnlyList<TrafficClassification> Targets { get; init; } = [];
    public IReadOnlyList<TrafficSeparationIssue> Issues { get; init; } = [];
    public bool IsSeparated => Issues.Count == 0;
}
