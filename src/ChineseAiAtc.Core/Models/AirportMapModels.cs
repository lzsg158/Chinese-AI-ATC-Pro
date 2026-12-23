using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Models;

/// <summary>Airport map layers (R05.01). Unknown is never rendered.</summary>
public enum AirportMapLayerKind { Unknown, Runways, Taxiways, Aprons, Stands }

/// <summary>Scenery origin (R05.02). Unknown is the safe default; never guessed.</summary>
public enum SceneryOrigin { Unknown, Default, ThirdParty }

/// <summary>Rejected is the default for every MOD-09/10 result.</summary>
public enum AirportMapStatus { Rejected, Accepted, Degraded }

public sealed record AirportMapIssue(string Code, string Message);

/// <summary>
/// One map feature with provenance. Coordinates are nullable: unknown
/// geometry stays unknown and is never invented to fill a layer.
/// </summary>
public sealed record AirportMapFeatureRecord
{
    public string? FeatureId { get; init; }
    public AirportMapLayerKind Layer { get; init; }
    public string? Name { get; init; }
    public string? AirportRecordId { get; init; }
    public long? EastMm { get; init; }
    public long? NorthMm { get; init; }
    /// <summary>True only when geometry is reliably surveyed/read. Null = unknown.</summary>
    public bool? GeometryReliable { get; init; }
    public string? Source { get; init; }
    public DateTimeOffset? ObservedAtUtc { get; init; }
}

public sealed record AirportMapViewRequest
{
    public string? AirportRecordId { get; init; }
    public DateTimeOffset? EvaluationTimeUtc { get; init; }
    public IReadOnlyList<AirportMapFeatureRecord?>? Features { get; init; }
    /// <summary>True only when the feature set is known complete. Null = unknown.</summary>
    public bool? FeatureSetComplete { get; init; }
    public IReadOnlyList<AirportMapLayerKind>? VisibleLayers { get; init; }
    /// <summary>Zoom level 1..20. Null = caller default applied by UI, not guessed here.</summary>
    public double? ZoomLevel { get; init; }
    public long? CenterEastMm { get; init; }
    public long? CenterNorthMm { get; init; }
}

public sealed record AirportMapLayerView
{
    public AirportMapLayerKind Layer { get; init; }
    public bool Visible { get; init; }
    public IReadOnlyList<AirportMapFeatureRecord> Features { get; init; } = [];
    /// <summary>Honest empty-layer note; empty never means "nothing exists there".</summary>
    public string Note { get; init; } = string.Empty;
}

public sealed record AirportMapViewResult
{
    public AirportMapStatus Status { get; init; }
    public bool IsAccepted => Status == AirportMapStatus.Accepted;
    public IReadOnlyList<AirportMapLayerView> Layers { get; init; } = [];
    public double? ZoomLevel { get; init; }
    public IReadOnlyList<AirportMapIssue> Issues { get; init; } = [];
    public string ChineseText { get; init; } = string.Empty;
}

/// <summary>One scenery-origin observation (R05.02) with provenance.</summary>
public sealed record SceneryObservationRecord
{
    public string? AirportRecordId { get; init; }
    public SceneryOrigin Origin { get; init; }
    public string? PackageId { get; init; }
    public string? Source { get; init; }
    public DateTimeOffset? ObservedAtUtc { get; init; }
}

public sealed record SceneryIdentificationRequest
{
    public string? AirportRecordId { get; init; }
    public DateTimeOffset? EvaluationTimeUtc { get; init; }
    public IReadOnlyList<SceneryObservationRecord?>? Observations { get; init; }
    public bool? ObservationSetComplete { get; init; }
}

public sealed record SceneryIdentificationResult
{
    public AirportMapStatus Status { get; init; }
    public bool IsAccepted => Status == AirportMapStatus.Accepted;
    /// <summary>Unknown unless every trusted observation agrees.</summary>
    public SceneryOrigin Origin { get; init; }
    public string? PackageId { get; init; }
    public IReadOnlyList<AirportMapIssue> Issues { get; init; } = [];
    public string ChineseText { get; init; } = string.Empty;
}

/// <summary>
/// R05.09: recalculate a taxi route against new geometry. The previous
/// route is identified by its review key; a new graph with a different
/// review revision invalidates it. Unreliable new geometry keeps the
/// previous result, explicitly labelled stale, never silently replaced.
/// </summary>
public sealed record GeometryRecalculationRequest
{
    public DateTimeOffset? EvaluationTimeUtc { get; init; }
    public OfflineTaxiRoute? PreviousRoute { get; init; }
    public ReviewedTaxiGraph? NewGraph { get; init; }
    public TaxiReviewKey? CurrentKey { get; init; }
    /// <summary>True only when new geometry is reliably verified. Null = unknown.</summary>
    public bool? NewGeometryReliable { get; init; }
}

public enum GeometryRecalculationStatus { Rejected, Recalculated, KeptPreviousStale }

public sealed record GeometryRecalculationResult
{
    public GeometryRecalculationStatus Status { get; init; }
    public bool IsAccepted => Status == GeometryRecalculationStatus.Recalculated;
    public OfflineTaxiRoute? Route { get; init; }
    /// <summary>True when the previous route must no longer be used as current.</summary>
    public bool PreviousInvalidated { get; init; }
    public IReadOnlyList<AirportMapIssue> Issues { get; init; } = [];
    public string ChineseText { get; init; } = string.Empty;
}

/// <summary>Shared evidence freshness for MOD-09/10 (same 30 s rule as R04.06).</summary>
public sealed record AirportMapOptions
{
    public TimeSpan EvidenceMaxAge { get; init; } = TimeSpan.FromSeconds(30);
    public void Validate()
    {
        if (EvidenceMaxAge <= TimeSpan.Zero || EvidenceMaxAge > TimeSpan.FromHours(1))
            throw new ArgumentException("Invalid airport map options.");
    }
}
