namespace ChineseAiAtc.Core.Models;

/// <summary>
/// 英文管制通话的确定性意图类型（移植自 StormATC DeterministicPilotIntentParser，MIT）。
/// </summary>
public enum EnglishPilotIntentType
{
    Unknown,
    Mayday,
    PanPan,
    GoAround,
    SayAgain,
    Unable,
    Correction,
    RadioCheck,
    RequestFrequency,
    RequestIfrClearance,
    RequestPushback,
    RequestTaxiToStand,
    RequestProgressiveTaxi,
    RequestTaxi,
    ReportHoldingShort,
    ReadyForDeparture,
    ReportRunwayVacated,
    ReportAirborne,
    ReportEstablished,
    RequestApproach,
    RequestDirect,
    RequestDeviation,
    RequestClimb,
    RequestDescent,
    CheckIn,
    ClearanceReadback,
    TaxiReadback,
    TakeoffReadback,
    LandingReadback,
    AltitudeReadback,
    HeadingReadback,
    FrequencyReadback,
    InitialCall,
    PilotAcknowledgement
}

public sealed record EnglishPilotIntentEntities
{
    public string? Runway { get; init; }
    public int? AltitudeFeet { get; init; }
    public string? Squawk { get; init; }
    public decimal? FrequencyMHz { get; init; }
    public int? HeadingDegrees { get; init; }
    public IReadOnlyList<string> Taxiways { get; init; } = Array.Empty<string>();
    public string? Waypoint { get; init; }
    public string? ApproachName { get; init; }
    public string? Stand { get; init; }
    public string? PushbackDirection { get; init; }
    public bool MentionsHoldShort { get; init; }
    public string? HoldShortRunway { get; init; }
}

public sealed record PilotReadbackMatch
{
    public string Type { get; init; } = string.Empty;
    public string NormalizedValue { get; init; } = string.Empty;
}

public sealed record EnglishPilotIntentResult
{
    public EnglishPilotIntentType Type { get; init; }
    public double Confidence { get; init; }
    public string? Callsign { get; init; }
    public EnglishPilotIntentEntities Entities { get; init; } = new();
    public IReadOnlyList<PilotReadbackMatch> ReadbackItems { get; init; } = Array.Empty<PilotReadbackMatch>();
    public string SourceTranscript { get; init; } = string.Empty;
    public bool RequiresClarification { get; init; }
    public string? ClarificationReason { get; init; }
    public bool IsUnknown => Type == EnglishPilotIntentType.Unknown;
}

/// <summary>
/// 调用方注入的待复诵上下文；替代上游对 AtcSession.PendingReadback 的直接依赖。
/// </summary>
public sealed record PendingReadbackContext
{
    public EnglishPilotIntentType ExpectedReadbackType { get; init; } = EnglishPilotIntentType.Unknown;
    public IReadOnlyList<string> ExpectedItemTypes { get; init; } = Array.Empty<string>();
}
