using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Models;

/// <summary>Deviation state (R05.08). Unknown is the safe default.</summary>
public enum TaxiDeviationState { Unknown, OnRoute, Deviated }

public enum TaxiGuidanceStatus { Rejected, Accepted }

/// <summary>Ownship ground position evidence. Missing values stay unknown.</summary>
public sealed record TaxiPositionRecord
{
    public string? AircraftId { get; init; }
    public string? AirportRecordId { get; init; }
    public long? EastMm { get; init; }
    public long? NorthMm { get; init; }
    public double? HeadingDegrees { get; init; }
    public string? Source { get; init; }
    public DateTimeOffset? ObservedAtUtc { get; init; }
}

/// <summary>One route node for in-game guidance (R05.06-R05.08).</summary>
public sealed record TaxiGuidanceNode
{
    public string? NodeId { get; init; }
    public long? EastMm { get; init; }
    public long? NorthMm { get; init; }
    public string? TaxiwayName { get; init; }
    public TaxiStop Stop { get; init; }
}

public sealed record TaxiGuidanceRequest
{
    public string? AirportRecordId { get; init; }
    public DateTimeOffset? EvaluationTimeUtc { get; init; }
    public TaxiPositionRecord? Position { get; init; }
    public IReadOnlyList<TaxiGuidanceNode?>? RouteNodes { get; init; }
    /// <summary>True only when the route node set is known complete.</summary>
    public bool? RouteSetComplete { get; init; }
    /// <summary>
    /// Hold-short / runway nodes explicitly confirmed for crossing. A node
    /// omitted here is treated as unconfirmed; guidance refuses to skip it.
    /// </summary>
    public IReadOnlyCollection<string>? ConfirmedNodeIds { get; init; }
}

/// <summary>
/// Offline in-game guidance model. ActuallyDisplayed is always false
/// until a real in-game renderer exists; guidance is never a taxi
/// clearance and never authorises crossing a hold-short line.
/// </summary>
public sealed record TaxiGuidanceResult
{
    public TaxiGuidanceStatus Status { get; init; }
    public bool IsAccepted => Status == TaxiGuidanceStatus.Accepted;
    /// <summary>Green-arrow bearing to next node, degrees true. Null = unknown.</summary>
    public double? ArrowBearingDegrees { get; init; }
    public double? DistanceToNextNodeMeters { get; init; }
    public string? NextTaxiwayName { get; init; }
    public string? NextNodeId { get; init; }
    public string? TurnInstruction { get; init; }
    public bool HoldShortAhead { get; init; }
    public TaxiDeviationState Deviation { get; init; }
    public double? DeviationMeters { get; init; }
    public string HudText { get; init; } = string.Empty;
    public bool ActuallyDisplayed { get; init; }
    public IReadOnlyList<AirportMapIssue> Issues { get; init; } = [];
}

public sealed record TaxiGuidanceOptions
{
    public TimeSpan EvidenceMaxAge { get; init; } = TimeSpan.FromSeconds(30);
    /// <summary>
    /// Deviation threshold, metres. Project design value, not a
    /// real-world procedure standard.
    /// </summary>
    public double DeviationThresholdMeters { get; init; } = 30;
    public void Validate()
    {
        if (EvidenceMaxAge <= TimeSpan.Zero || EvidenceMaxAge > TimeSpan.FromHours(1)
            || !double.IsFinite(DeviationThresholdMeters)
            || DeviationThresholdMeters <= 0 || DeviationThresholdMeters > 1000)
            throw new ArgumentException("Invalid taxi guidance options.");
    }
}
