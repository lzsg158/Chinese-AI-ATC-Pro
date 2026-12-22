namespace ChineseAiAtc.Core.Models;

/// <summary>
/// R14.02/R14.03 offline ATIS information editions. All inputs are supplied
/// by the caller as a snapshot; nothing here connects to MSFS, a network or
/// a weather service, and no real ATIS frequency or real-world ATIS text is
/// used. Templates are project-authored simulation content.
/// </summary>
public enum AtisSampleOutcome
{
    IssuedNewEdition,
    Unchanged,
    Rejected
}

public enum AtisEditionStatus
{
    Current,
    Superseded,
    Expired,
    NotYetValid
}

/// <summary>One explicit problem. Code is stable; Message is human-readable.</summary>
public sealed record AtisIssue(string Code, string Message);

/// <summary>
/// Caller-supplied weather. A quantity may be supplied in two unit systems;
/// when both are present they must agree after conversion, otherwise the
/// field is reported as a unit conflict and treated as unavailable rather
/// than silently choosing one value.
/// </summary>
public sealed record AtisWeatherSnapshot
{
    public int? WindDirectionDegrees { get; init; }
    public double? WindSpeedKnots { get; init; }
    public double? WindSpeedMetersPerSecond { get; init; }
    public double? GustKnots { get; init; }
    public double? GustMetersPerSecond { get; init; }
    public double? VisibilityMeters { get; init; }
    public double? VisibilityStatuteMiles { get; init; }
    public string? WeatherPhenomenaZh { get; init; }
    public string? WeatherPhenomenaEn { get; init; }
    public string? CloudDescriptionZh { get; init; }
    public string? CloudDescriptionEn { get; init; }
    public int? TemperatureCelsius { get; init; }
    public int? DewPointCelsius { get; init; }
    public double? QnhHectopascals { get; init; }
    public double? QnhInchesOfMercury { get; init; }
}

/// <summary>
/// Runway/operations input. A runway is only broadcast when it is well
/// formed and present in <see cref="KnownRunways"/>; otherwise it is
/// reported as unknown/unverified instead of being invented.
/// </summary>
public sealed record AtisRunwayInfo
{
    public string? ArrivalRunway { get; init; }
    public string? DepartureRunway { get; init; }
    public IReadOnlyList<string>? KnownRunways { get; init; }
}

public sealed record AtisSnapshot
{
    public string AirportId { get; init; } = string.Empty;
    public string AirportNameZh { get; init; } = string.Empty;
    public string AirportNameEn { get; init; } = string.Empty;
    public DateTimeOffset ObservedAt { get; init; }
    public DateTimeOffset ValidFrom { get; init; }
    public DateTimeOffset ValidUntil { get; init; }
    public AtisWeatherSnapshot? Weather { get; init; }
    public AtisRunwayInfo? Runways { get; init; }
    public string? OperationalNotesZh { get; init; }
    public string? OperationalNotesEn { get; init; }
}

/// <summary>
/// One issued ATIS edition. The information code cycles A-Z; the monotonic
/// <see cref="Sequence"/> never skips and distinguishes editions that reuse
/// a letter after a full cycle, so every change is traceable in history.
/// Chinese and English texts always belong to this same edition.
/// </summary>
public sealed record AtisEdition
{
    public required long Sequence { get; init; }
    public required char Code { get; init; }
    public required string CodeWord { get; init; }
    public required string AirportId { get; init; }
    public required DateTimeOffset IssuedAt { get; init; }
    public required DateTimeOffset ValidFrom { get; init; }
    public required DateTimeOffset ValidUntil { get; init; }
    public required string ContentHash { get; init; }
    public required string TextZh { get; init; }
    public required string TextEn { get; init; }
    public required IReadOnlyList<AtisIssue> Issues { get; init; }

    public bool IsValidAt(DateTimeOffset now) => ValidFrom <= now && now < ValidUntil;

    public AtisEditionStatus StatusAt(DateTimeOffset now, bool isLatest) =>
        !isLatest ? AtisEditionStatus.Superseded
        : now < ValidFrom ? AtisEditionStatus.NotYetValid
        : now >= ValidUntil ? AtisEditionStatus.Expired
        : AtisEditionStatus.Current;
}

public sealed record AtisSampleResult(
    AtisSampleOutcome Outcome,
    AtisEdition? Edition,
    IReadOnlyList<AtisIssue> Issues)
{
    /// <summary>True only when the returned edition may be broadcast now.</summary>
    public bool IsBroadcastableAt(DateTimeOffset now) =>
        Outcome != AtisSampleOutcome.Rejected && Edition is not null && Edition.IsValidAt(now);
}
