namespace ChineseAiAtc.Core.Models;

/// <summary>Honest geometry capability grades; never inferred beyond evidence.</summary>
public static class AirportGeometryGrades
{
    public const string Readable = "readable";
    public const string Partial = "partial";
    public const string Unknown = "unknown";
}

public sealed record AirportGeometryCapabilityAssessment
{
    public string AirportRecordId { get; init; } = string.Empty;
    public string Runways { get; init; } = AirportGeometryGrades.Unknown;
    public string TaxiwayNetwork { get; init; } = AirportGeometryGrades.Unknown;
    public string Aprons { get; init; } = AirportGeometryGrades.Unknown;
    public string Parking { get; init; } = AirportGeometryGrades.Unknown;
    public string Jetways { get; init; } = AirportGeometryGrades.Unknown;
    public string Overall { get; init; } = AirportGeometryGrades.Unknown;
    public IReadOnlyList<string> Issues { get; init; } = [];
}
