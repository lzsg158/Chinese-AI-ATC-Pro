using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>Host takeover outcome. Rejected is the safe default (0).</summary>
public enum HostPilotTakeoverStatus
{
    Rejected = 0,
    TakeoverEngaged,
    TakeoverReleased,
    AlreadyEngaged,
    AlreadyReleased
}

public sealed record HostPilotTakeoverResult
{
    public HostPilotTakeoverStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public bool IsTakeoverActive { get; init; }
    public PilotTakeoverResult? CoreResult { get; init; }

    /// <summary>
    /// Coordinators actually wired into this unified entry point and
    /// switched by this transition. Anything not listed was NOT switched;
    /// the boundary is reported, never implied.
    /// </summary>
    public IReadOnlyList<string> IntegratedCoordinators { get; init; } = [];

    /// <summary>Known coordinators not wired in; their state was not changed.</summary>
    public IReadOnlyList<string> NotIntegratedCoordinators { get; init; } = [];

    public string Message { get; init; } = string.Empty;
}

/// <summary>One bounded audit entry for takeover transitions (R04.09).</summary>
public sealed record HostPilotTakeoverAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
