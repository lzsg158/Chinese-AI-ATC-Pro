using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>Host update for MOD-10; evaluation time from the host clock.</summary>
public sealed record HostTaxiGuidanceUpdate
{
    public string? AirportRecordId { get; init; }
    public TaxiPositionRecord? Position { get; init; }
    public IReadOnlyList<TaxiGuidanceNode?>? RouteNodes { get; init; }
    public bool? RouteSetComplete { get; init; }
    public IReadOnlyCollection<string>? ConfirmedNodeIds { get; init; }
}

public enum HostTaxiGuidanceStatus { Rejected, Guided, ManualGuided }

public sealed record HostTaxiGuidanceResult
{
    public HostTaxiGuidanceStatus Status { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public TaxiGuidanceResult? Guidance { get; init; }
    public string Message { get; init; } = string.Empty;
    public bool IsAccepted => Status is HostTaxiGuidanceStatus.Guided
        or HostTaxiGuidanceStatus.ManualGuided;
}

public sealed record HostTaxiGuidanceAuditEvent
{
    public DateTimeOffset Timestamp { get; init; }
    public string AircraftKey { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}
