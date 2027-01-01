using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 特情导演：按概率表投骰、检查安全窗口、生成提示与模拟器事件名。
/// 改写自 OpenFrequency core/emergency_director.py（MIT），去掉线程/
/// SocketIO/模拟器直连，保留可纯逻辑测试的评估与状态迁移。
/// </summary>
public sealed class EmergencyDirector
{
    /// <summary>低档位最小触发间隔。</summary>
    public static readonly TimeSpan LowMinInterval = TimeSpan.FromHours(3);

    /// <summary>中档位最小触发间隔。</summary>
    public static readonly TimeSpan MediumMinInterval = TimeSpan.FromMinutes(75);

    /// <summary>高档位最小触发间隔。</summary>
    public static readonly TimeSpan HighMinInterval = TimeSpan.FromMinutes(30);

    /// <summary>一次特情的活跃保持时间，超时自动清除。</summary>
    public static readonly TimeSpan ActiveHold = TimeSpan.FromMinutes(5);

    private static readonly IReadOnlyDictionary<string, string> Prompts = new Dictionary<string, string>
    {
        ["ENGINE_FIRE"] = "SYSTEM ALERT: Aircraft Engine {engine} Fire detected. Pilot has declared MAYDAY. "
            + "ATC Action: Clear airspace immediately. Offer vectors to nearest airport. "
            + "DO NOT ask for squawk code - use emergency squawk 7700 assumed. "
            + "Priority: IMMEDIATE. Guide pilot to nearest suitable runway.",
        ["ENGINE_FAILURE"] = "SYSTEM ALERT: Aircraft Engine {engine} Failure. Pilot has declared PAN PAN. "
            + "ATC Action: Acknowledge emergency. Offer priority vectors. "
            + "Suggest nearest airports with adequate runway length.",
        ["GEAR_STUCK"] = "SYSTEM ALERT: Landing gear malfunction reported. Gear only partially extended. "
            + "ATC Action: Suggest low pass for visual inspection by tower. "
            + "Prepare emergency services if landing with gear issues.",
        ["HYDRAULIC"] = "SYSTEM ALERT: Hydraulic system failure. Flight controls degraded. "
            + "ATC Action: Clear traffic. Provide extended final approach. "
            + "Pilot may need additional time for manual procedures.",
        ["ELECTRICAL"] = "SYSTEM ALERT: Electrical system failure. Limited avionics available. "
            + "ATC Action: Provide verbal navigation assistance. "
            + "Pilot may have limited radio capability - speak slowly and clearly.",
        ["BIRD_STRIKE"] = "SYSTEM ALERT: Bird strike on Engine {engine}! Possible damage detected. "
            + "ATC Action: Offer immediate return to departure airport. "
            + "Request pilot status and intentions. "
            + "NOTE: Bird strikes can only occur in flight (altitude > 100ft AGL)."
    };

    private static readonly IReadOnlyDictionary<string, string> Alerts = new Dictionary<string, string>
    {
        ["ENGINE_FIRE"] = "ENGINE {engine} FIRE! Declare emergency!",
        ["ENGINE_FAILURE"] = "ENGINE {engine} FAILURE! Check engine parameters!",
        ["GEAR_STUCK"] = "GEAR MALFUNCTION! Landing gear not responding!",
        ["HYDRAULIC"] = "HYDRAULIC FAILURE{system}! Flight controls degraded!",
        ["ELECTRICAL"] = "ELECTRICAL FAILURE{system}! Systems offline!",
        ["BIRD_STRIKE"] = "BIRD STRIKE on Engine {engine}! Inspect engines!"
    };

    private static readonly IReadOnlyDictionary<string, string> Warnings = new Dictionary<string, string>
    {
        ["ENGINE_FIRE"] = "fire_warning.mp3",
        ["ENGINE_FAILURE"] = "master_caution.mp3",
        ["GEAR_STUCK"] = "gear_warning.mp3",
        ["HYDRAULIC"] = "master_caution.mp3",
        ["ELECTRICAL"] = "master_caution.mp3",
        ["BIRD_STRIKE"] = "master_caution.mp3"
    };

    private readonly Random _random;
    private readonly Func<DateTimeOffset> _clock;

    public EmergencyDirector(
        EmergencyLevel level = EmergencyLevel.Low,
        EmergencyProbabilityTable? probabilities = null,
        Random? random = null,
        Func<DateTimeOffset>? clock = null,
        TimeSpan? minInterval = null)
    {
        Level = level;
        Probabilities = probabilities ?? new EmergencyProbabilityTable();
        _random = random ?? new Random();
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        MinInterval = minInterval ?? DefaultMinInterval(level);
    }

    public EmergencyLevel Level { get; set; }

    public EmergencyProbabilityTable Probabilities { get; set; }

    public TimeSpan MinInterval { get; set; }

    /// <summary>当前活跃特情；无则为 null。</summary>
    public EmergencyTrigger? Active { get; private set; }

    /// <summary>最近一次触发时刻。</summary>
    public DateTimeOffset? LastTriggerTime { get; private set; }

    /// <summary>概率档位倍率：None 0、Low 0.05、Medium 0.35、High 1.0。</summary>
    public static double MultiplierFor(EmergencyLevel level) => level switch
    {
        EmergencyLevel.None => 0d,
        EmergencyLevel.Low => 0.05d,
        EmergencyLevel.Medium => 0.35d,
        EmergencyLevel.High => 1.0d,
        _ => 0d
    };

    /// <summary>档位默认最小间隔。</summary>
    public static TimeSpan DefaultMinInterval(EmergencyLevel level) => level switch
    {
        EmergencyLevel.Low => LowMinInterval,
        EmergencyLevel.Medium => MediumMinInterval,
        EmergencyLevel.High => HighMinInterval,
        _ => TimeSpan.MaxValue
    };

    /// <summary>
    /// 随机触发规则：无活跃特情、超过最小间隔、满足飞行安全窗口，且骰中某一型。
    /// 骰中后立即置为活跃并返回触发结果。
    /// </summary>
    public EmergencyTrigger? Evaluate(EmergencySnapshot snapshot)
    {
        DateTimeOffset now = _clock();

        if (Active is not null && now - Active.TriggeredAt >= ActiveHold)
            Active = null;

        if (Active is not null)
            return null;

        double multiplier = MultiplierFor(Level);
        if (multiplier <= 0)
            return null;

        if (LastTriggerTime is DateTimeOffset last && now - last < MinInterval)
            return null;

        if (!IsSafeToTrigger(snapshot))
            return null;

        foreach (EmergencyType type in Probabilities.Order)
        {
            double probability = Probabilities.For(type) * multiplier;
            if (type == EmergencyType.BirdStrike && !IsAirborne(snapshot))
                continue;

            if (_random.NextDouble() < probability)
            {
                EmergencyTrigger trigger = BuildTrigger(type, now);
                Active = trigger;
                LastTriggerTime = now;
                return trigger;
            }
        }

        return null;
    }

    /// <summary>手动触发（训练用），忽略概率与安全窗口。</summary>
    public EmergencyTrigger? ManualTrigger(EmergencyType type)
    {
        if (!Probabilities.Order.Contains(type))
            return null;

        DateTimeOffset now = _clock();
        EmergencyTrigger trigger = BuildTrigger(type, now);
        Active = trigger;
        LastTriggerTime = now;
        return trigger;
    }

    /// <summary>清除当前活跃特情。</summary>
    public bool Clear()
    {
        if (Active is null)
            return false;
        Active = null;
        return true;
    }

    /// <summary>避开地面滑行、低高度、短五边与低速阶段。</summary>
    public static bool IsSafeToTrigger(EmergencySnapshot snapshot)
    {
        if (snapshot.OnGround) return false;
        if (snapshot.AltitudeFeet < 2500d) return false;
        if (snapshot.AltitudeFeet < 5000d && snapshot.VerticalSpeedFpm < -500d) return false;
        if (snapshot.AirspeedKnots < 120d) return false;
        return true;
    }

    /// <summary>鸟击只发生在飞行中（离地且高度大于 100 ft）。</summary>
    public static bool IsAirborne(EmergencySnapshot snapshot) =>
        !snapshot.OnGround && snapshot.AltitudeFeet > 100d;

    /// <summary>按类型映射到模拟器故障事件名。</summary>
    public static string SimulatorEventFor(EmergencyType type, int engineNumber)
    {
        string engine = engineNumber > 0 ? engineNumber.ToString() : "1";
        return type switch
        {
            EmergencyType.EngineFire => $"TOGGLE_ENGINE{engine}_FAILURE",
            EmergencyType.EngineFailure => $"TOGGLE_ENGINE{engine}_FAILURE",
            EmergencyType.GearStuck => "TOGGLE_GEAR_STUCK",
            EmergencyType.HydraulicFailure => "TOGGLE_HYDRAULIC_FAILURE",
            EmergencyType.ElectricalFailure => "TOGGLE_ELECTRICAL_FAILURE",
            EmergencyType.BirdStrike => $"TOGGLE_ENGINE{engine}_FAILURE",
            _ => string.Empty
        };
    }

    private EmergencyTrigger BuildTrigger(EmergencyType type, DateTimeOffset now)
    {
        int engine = type is EmergencyType.EngineFire or EmergencyType.EngineFailure or EmergencyType.BirdStrike
            ? _random.Next(1, 3)
            : 1;

        string? system = type switch
        {
            EmergencyType.HydraulicFailure => _random.Next(0, 3) switch
            {
                0 => "System A",
                1 => "System B",
                _ => "Standby System"
            },
            EmergencyType.ElectricalFailure => _random.Next(0, 4) switch
            {
                0 => "AC Bus 1",
                1 => "AC Bus 2",
                2 => "DC Bat Bus",
                _ => "Standby Power"
            },
            _ => null
        };

        string key = KeyFor(type);
        string prompt = Prompts[key]
            .Replace("{engine}", engine.ToString());
        string alert = Alerts[key]
            .Replace("{engine}", engine.ToString())
            .Replace("{system}", system is null ? string.Empty : $" ({system})");

        return new EmergencyTrigger
        {
            Type = type,
            EngineNumber = engine,
            SystemDetail = system,
            AlertMessage = alert,
            AtcPrompt = prompt,
            SimulatorEvent = SimulatorEventFor(type, engine),
            WarningSound = Warnings[key],
            TriggeredAt = now
        };
    }

    private static string KeyFor(EmergencyType type) => type switch
    {
        EmergencyType.EngineFire => "ENGINE_FIRE",
        EmergencyType.EngineFailure => "ENGINE_FAILURE",
        EmergencyType.GearStuck => "GEAR_STUCK",
        EmergencyType.HydraulicFailure => "HYDRAULIC",
        EmergencyType.ElectricalFailure => "ELECTRICAL",
        EmergencyType.BirdStrike => "BIRD_STRIKE",
        _ => string.Empty
    };
}
