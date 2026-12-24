using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Project-authored generic checklist templates per aircraft class. They are
/// original offline content, not manufacturer procedures, and are not evidence
/// that a specific add-on or aircraft type is supported.
/// </summary>
public sealed class CopilotChecklistLibrary
{
    private readonly IReadOnlyDictionary<(ChecklistAircraftClass, CopilotChecklistPhase), CopilotChecklistDefinition> _definitions;

    private CopilotChecklistLibrary()
    {
        var definitions = BuildDefinitions();
        _definitions = definitions.ToDictionary(d => (d.AircraftClass, d.Phase));
        Definitions = definitions;
    }

    public IReadOnlyList<CopilotChecklistDefinition> Definitions { get; }

    public CopilotChecklistDefinition? Find(ChecklistAircraftClass aircraftClass, CopilotChecklistPhase phase) =>
        _definitions.TryGetValue((aircraftClass, phase), out var definition) ? definition : null;

    public static string GetAircraftClassLabel(ChecklistAircraftClass aircraftClass) => aircraftClass switch
    {
        ChecklistAircraftClass.SinglePiston => "单发活塞",
        ChecklistAircraftClass.TwinPiston => "双发活塞",
        ChecklistAircraftClass.Turboprop => "涡桨",
        ChecklistAircraftClass.Jet => "喷气",
        _ => "未知"
    };

    public static string GetPhaseLabel(CopilotChecklistPhase phase) => phase switch
    {
        CopilotChecklistPhase.Preflight => "航前",
        CopilotChecklistPhase.EngineStart => "启动",
        CopilotChecklistPhase.Taxi => "滑行",
        CopilotChecklistPhase.Takeoff => "起飞",
        CopilotChecklistPhase.Climb => "爬升",
        CopilotChecklistPhase.Cruise => "巡航",
        CopilotChecklistPhase.Descent => "下降",
        CopilotChecklistPhase.Approach => "进近",
        CopilotChecklistPhase.Landing => "着陆",
        CopilotChecklistPhase.Shutdown => "关车",
        _ => "未知"
    };

    private static List<CopilotChecklistDefinition> BuildDefinitions()
    {
        var definitions = new List<CopilotChecklistDefinition>();
        foreach (var aircraftClass in Enum.GetValues<ChecklistAircraftClass>())
        {
            var phaseIndex = 0;
            foreach (var phase in Enum.GetValues<CopilotChecklistPhase>())
            {
                var common = CommonPrompts[phaseIndex];
                var specific = SpecificPrompts[aircraftClass][phaseIndex];
                var prompts = new List<string> { common[0], specific, common[1], common[2] };
                var isLandingPhase = phase is CopilotChecklistPhase.Approach or CopilotChecklistPhase.Landing;
                var items = new List<CopilotChecklistItemDefinition>();
                for (var i = 0; i < prompts.Count; i++)
                {
                    items.Add(new CopilotChecklistItemDefinition
                    {
                        Id = $"{aircraftClass}-{phase}-{i}",
                        Prompt = prompts[i],
                        ExpectedResponse = isLandingPhase ? "已确认构型" : "已核对",
                        IsLandingConfiguration = isLandingPhase
                    });
                }

                definitions.Add(new CopilotChecklistDefinition
                {
                    Id = $"{aircraftClass}-{phase}",
                    AircraftClass = aircraftClass,
                    Phase = phase,
                    Title = $"{GetAircraftClassLabel(aircraftClass)} · {GetPhaseLabel(phase)}检查单",
                    Items = items
                });
                phaseIndex++;
            }
        }

        return definitions;
    }

    private static readonly string[][] CommonPrompts =
    [
        ["航线、航行资料与机场已核对", "燃油量、重量与平衡在本机限制内", "驾驶舱安全、应急设备与文件"],
        ["停机刹车已设置，起动区域安全", "燃油选择、点火与起动顺序", "起动后滑油压力、温度与警告灯"],
        ["滑行灯、防撞灯与外部灯光", "刹车、转向与转弯速度", "滑行路线、等待点与许可"],
        ["起飞襟翼与配平", "跑道、风向风速与起飞许可", "起飞推力或功率设定"],
        ["爬升推力或功率", "起落架收上（如适用）", "增压、防冰与氧气（如适用）"],
        ["巡航推力或功率与配平", "燃油与发动机仪表监控", "导航、许可与高度"],
        ["下降计划、高度与速度", "防冰、除雨与客舱压力", "进近简令、复飞程序与最低高度"],
        ["进近构型与襟翼", "起落架放下与警告（如适用）", "复飞程序与航道"],
        ["着陆构型复核", "跑道、风与复飞准备", "自动刹车、反推或减速板（如适用）"],
        ["停机位、刹车与轮挡", "发动机、螺旋桨与燃油关断", "电气、记录与文件关闭"]
    ];

    private static readonly IReadOnlyDictionary<ChecklistAircraftClass, string[]> SpecificPrompts =
        new Dictionary<ChecklistAircraftClass, string[]>
        {
            [ChecklistAircraftClass.SinglePiston] =
            [
                "机油量与螺旋桨外观", "混合比与燃油选择", "刹车温度与滑行速度",
                "襟翼起飞位", "爬升功率与混合比", "混合比与化油器加温（如适用）",
                "下降功率与混合比", "固定起落架检查", "固定起落架与襟翼复核",
                "磁电机与燃油关断"
            ],
            [ChecklistAircraftClass.TwinPiston] =
            [
                "双发机油与螺旋桨", "双发起动顺序与交叉检查", "双发监控与刹车温度",
                "双发推力或功率一致", "双发爬升功率", "双发监控与燃油选择",
                "单发失效简令", "单发复飞准备", "单发复飞与构型",
                "双发滑油与螺旋桨保护"
            ],
            [ChecklistAircraftClass.Turboprop] =
            [
                "螺旋桨桨距锁定与滑油", "螺旋桨转速与扭矩", "转弯与桨距检查",
                "起飞扭矩与桨距", "桨距与扭矩监控", "防冰与螺旋桨效率",
                "下降扭矩与桨距", "螺旋桨桨距与进近构型", "反桨、桨距与刹车",
                "螺旋桨与燃油关断"
            ],
            [ChecklistAircraftClass.Jet] =
            [
                "起飞数据与性能已核对", "发动机起动顺序与引气", "刹车温度与转弯速度",
                "起飞推力与自动油门", "起落架收上与警告", "燃油管理与系统监控",
                "下降计划与自动飞行", "进近方式与自动刹车", "自动刹车与反推",
                "发动机与燃油关断"
            ]
        };

    // Declared after the static template tables so type initialization sees them.
    public static CopilotChecklistLibrary Default { get; } = new();
}
