namespace ChineseAiAtc.Core.Models;

/// <summary>机型族，决定副驾驶口令与襟翼档位表。</summary>
public enum AircraftFamily
{
    Generic,
    Airbus,
    Boeing,
    Comac
}

public enum DialogueStage
{
    Boarding,
    Clearance,
    Pushback,
    Taxi,
    Takeoff,
    ClimbCruise,
    DestinationIntroduction,
    Approach,
    LandingTaxiIn
}

public enum DialogueSpeaker
{
    Pilot,
    Copilot,
    ClearanceDelivery,
    Apron,
    Ground,
    Tower,
    Departure,
    Center,
    Approach,
    Purser,
    Captain
}

/// <summary>
/// 全流程通话变量。全部来自飞行计划、设施识别、频率库、导航数据与天气；
/// 缺失字段保持 null，生成时降级为通用话术并在结果中列明，绝不编造。
/// </summary>
public sealed record FullFlightDialogueRequest
{
    public string? Callsign { get; init; }
    public string? AircraftType { get; init; }
    public string? DepartureAirportName { get; init; }
    public string? DestinationAirportName { get; init; }
    public string? DestinationIcao { get; init; }
    public string? DepartureStand { get; init; }
    public string? ArrivalStand { get; init; }
    public string? DepartureRunway { get; init; }
    public string? ArrivalRunway { get; init; }
    public string? TaxiRouteOut { get; init; }
    public string? TaxiRouteIn { get; init; }
    public string? PushbackDirection { get; init; }
    public string? DepartureProcedure { get; init; }
    public string? Squawk { get; init; }
    public int? InitialAltitudeMeters { get; init; }
    public int? CruiseAltitudeMeters { get; init; }
    public int? QnhHpa { get; init; }
    public string? DepartureWind { get; init; }
    public string? ArrivalWind { get; init; }
    public string? AtisCode { get; init; }
    public decimal? ApronFrequencyMHz { get; init; }
    public decimal? GroundFrequencyMHz { get; init; }
    public decimal? TowerFrequencyMHz { get; init; }
    public decimal? DepartureFrequencyMHz { get; init; }
    public decimal? ApproachFrequencyMHz { get; init; }
    public decimal? ArrivalTowerFrequencyMHz { get; init; }
    public decimal? ArrivalGroundFrequencyMHz { get; init; }
    /// <summary>航路依次经过的区调（名称+频率），按飞行计划航路解析。</summary>
    public IReadOnlyList<CenterHandoff> Centers { get; init; } = [];
    public int? V1Knots { get; init; }
    public int? VrKnots { get; init; }
    public int? V2Knots { get; init; }
}

public sealed record CenterHandoff(string Name, decimal? FrequencyMHz);

public sealed record DialogueLine(DialogueStage Stage, DialogueSpeaker Speaker, string Text)
{
    public string SpeakerName => Speaker switch
    {
        DialogueSpeaker.Pilot => "飞行员",
        DialogueSpeaker.Copilot => "副驾驶",
        DialogueSpeaker.ClearanceDelivery => "放行",
        DialogueSpeaker.Apron => "机坪",
        DialogueSpeaker.Ground => "地面",
        DialogueSpeaker.Tower => "塔台",
        DialogueSpeaker.Departure => "离场",
        DialogueSpeaker.Center => "区调",
        DialogueSpeaker.Approach => "进近",
        DialogueSpeaker.Purser => "乘务长",
        DialogueSpeaker.Captain => "机长广播",
        _ => "通话"
    };

    /// <summary>通话记录面板一行格式。</summary>
    public string ToCallLogLine() => $"{SpeakerName}：{Text}";
}

public sealed record FullFlightDialogueResult
{
    public AircraftFamily Family { get; init; }
    public IReadOnlyList<DialogueLine> Lines { get; init; } = [];
    /// <summary>缺失而降级处理的变量名，供界面提示补数据。</summary>
    public IReadOnlyList<string> MissingFields { get; init; } = [];

    public string ToCallLogText() =>
        string.Join(Environment.NewLine, Lines.Select(l => l.ToCallLogLine()));
}
