namespace ChineseAiAtc.Core.Models;

/// <summary>可随机触发的特情类型。改写自 OpenFrequency core/emergency_director.py（MIT）。</summary>
public enum EmergencyType
{
    EngineFire,
    EngineFailure,
    GearStuck,
    HydraulicFailure,
    ElectricalFailure,
    BirdStrike
}

/// <summary>随机特情概率档位。</summary>
public enum EmergencyLevel
{
    None,
    Low,
    Medium,
    High
}

/// <summary>每飞行分钟的基础概率表（与上游默认值一致）。</summary>
public sealed record EmergencyProbabilityTable
{
    public double EngineFire { get; init; } = 0.00015;
    public double EngineFailure { get; init; } = 0.00035;
    public double GearStuck { get; init; } = 0.00020;
    public double HydraulicFailure { get; init; } = 0.00020;
    public double ElectricalFailure { get; init; } = 0.00015;
    public double BirdStrike { get; init; } = 0.00025;

    public double For(EmergencyType type) => type switch
    {
        EmergencyType.EngineFire => EngineFire,
        EmergencyType.EngineFailure => EngineFailure,
        EmergencyType.GearStuck => GearStuck,
        EmergencyType.HydraulicFailure => HydraulicFailure,
        EmergencyType.ElectricalFailure => ElectricalFailure,
        EmergencyType.BirdStrike => BirdStrike,
        _ => 0d
    };

    public IReadOnlyList<EmergencyType> Order => new[]
    {
        EmergencyType.EngineFire,
        EmergencyType.EngineFailure,
        EmergencyType.GearStuck,
        EmergencyType.HydraulicFailure,
        EmergencyType.ElectricalFailure,
        EmergencyType.BirdStrike
    };
}

/// <summary>触发随机特情前的飞机快照。</summary>
public sealed record EmergencySnapshot
{
    public bool OnGround { get; init; } = true;
    public double AltitudeFeet { get; init; }
    public double AirspeedKnots { get; init; }
    public double VerticalSpeedFpm { get; init; }
}

/// <summary>一次已触发的特情。</summary>
public sealed record EmergencyTrigger
{
    public EmergencyType Type { get; init; }
    public int EngineNumber { get; init; }
    public string? SystemDetail { get; init; }
    public string AlertMessage { get; init; } = string.Empty;
    public string AtcPrompt { get; init; } = string.Empty;
    public string SimulatorEvent { get; init; } = string.Empty;
    public string WarningSound { get; init; } = string.Empty;
    public DateTimeOffset TriggeredAt { get; init; }
}
