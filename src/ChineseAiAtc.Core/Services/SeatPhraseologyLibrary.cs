using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Project-authored Chinese phraseology for the seven controller seats. Examples
/// remain conservative and never imply an unvalidated clearance.
/// </summary>
public static class SeatPhraseologyLibrary
{
    public static IReadOnlyList<SeatPhraseologyProfile> Profiles { get; } =
    [
        new SeatPhraseologyProfile
        {
            Station = AtcStation.ClearanceDelivery,
            ChineseName = "放行",
            EnglishName = "Clearance Delivery",
            InitialContactInstruction = "如申请离场许可，请同时报告目的地、停机位和执行航线。",
            EnglishInitialContactInstruction = " For departure clearance, also report destination, stand and planned route.",
            Examples =
            [
                new SeatPhraseologyExample
                {
                    Context = "首次联系",
                    PilotPhrase = "放行，国航1234，首次联系。",
                    ControllerPhrase = "国航1234，放行收到，请报告停机位和离场许可申请。",
                    RequiresOperationalValidation = false
                },
                new SeatPhraseologyExample
                {
                    Context = "离场许可申请",
                    PilotPhrase = "放行，国航1234，停机位201，申请离场许可。",
                    ControllerPhrase = "国航1234，放行收到。离场许可条件尚未核验，请报告目的地和执行航线，保持等待。",
                    RequiresOperationalValidation = true
                }
            ]
        },
        new SeatPhraseologyProfile
        {
            Station = AtcStation.Apron,
            ChineseName = "机坪",
            EnglishName = "Apron",
            InitialContactInstruction = "如申请推出开车，请报告停机位、推出方向和机坪周围安全确认情况。",
            EnglishInitialContactInstruction = " For pushback and start, report stand, pushback direction and apron area safety confirmation.",
            Examples =
            [
                new SeatPhraseologyExample
                {
                    Context = "推出开车申请",
                    PilotPhrase = "机坪，国航1234，停机位201，申请推出开车。",
                    ControllerPhrase = "国航1234，机坪收到。请确认机位周围安全；当前仅记录申请，尚未授权推出或开车。",
                    RequiresOperationalValidation = true
                },
                new SeatPhraseologyExample
                {
                    Context = "机坪协调",
                    PilotPhrase = "机坪，国航1234，请求机位协调。",
                    ControllerPhrase = "国航1234，机坪收到，请报告当前停机位和所需的机位服务。",
                    RequiresOperationalValidation = false
                }
            ]
        },
        new SeatPhraseologyProfile
        {
            Station = AtcStation.Ground,
            ChineseName = "地面",
            EnglishName = "Ground",
            InitialContactInstruction = "如申请滑行，请报告停机位、目标跑道和滑行意图。",
            EnglishInitialContactInstruction = " For taxi, report stand, target runway and taxi intentions.",
            Examples =
            [
                new SeatPhraseologyExample
                {
                    Context = "滑行申请",
                    PilotPhrase = "地面，国航1234，停机位201，申请滑行至跑道三六左。",
                    ControllerPhrase = "国航1234，地面收到。请保持当前位置，等待滑行路线核验；请报告停机位和目标跑道。",
                    RequiresOperationalValidation = true
                },
                new SeatPhraseologyExample
                {
                    Context = "滑行复诵",
                    PilotPhrase = "地面，国航1234，滑行道A1、B2至跑道三六左等待点。",
                    ControllerPhrase = "国航1234，地面收到；复诵仅记录，滑行许可尚未下发，请保持等待。",
                    RequiresOperationalValidation = true
                }
            ]
        },
        new SeatPhraseologyProfile
        {
            Station = AtcStation.Tower,
            ChineseName = "塔台",
            EnglishName = "Tower",
            InitialContactInstruction = "如准备起飞或着陆，请报告跑道和当前飞行阶段。",
            EnglishInitialContactInstruction = " If ready for departure or landing, report runway and current flight phase.",
            Examples =
            [
                new SeatPhraseologyExample
                {
                    Context = "准备起飞",
                    PilotPhrase = "塔台，国航1234，跑道三六左外等待，准备起飞。",
                    ControllerPhrase = "国航1234，塔台收到。请保持等待；起飞许可需核验跑道占用、风况及间隔。",
                    RequiresOperationalValidation = true
                },
                new SeatPhraseologyExample
                {
                    Context = "复飞报告",
                    PilotPhrase = "塔台，国航1234，复飞。",
                    ControllerPhrase = "国航1234，塔台收到复飞报告。请保持复飞程序并等待下一条明确指令。",
                    RequiresOperationalValidation = true
                }
            ]
        },
        new SeatPhraseologyProfile
        {
            Station = AtcStation.Departure,
            ChineseName = "离场",
            EnglishName = "Departure",
            InitialContactInstruction = "请继续报告离场高度、航向和离场方式。",
            EnglishInitialContactInstruction = " Continue reporting departure altitude, heading and departure method.",
            Examples =
            [
                new SeatPhraseologyExample
                {
                    Context = "离场首次联系",
                    PilotPhrase = "离场，国航1234，高度900米，航向270。",
                    ControllerPhrase = "国航1234，离场收到。请继续报告高度、航向和离场方式。",
                    RequiresOperationalValidation = false
                },
                new SeatPhraseologyExample
                {
                    Context = "离场高度报告",
                    PilotPhrase = "离场，国航1234，报告高度3000米。",
                    ControllerPhrase = "国航1234，离场收到，高度报告已记录。",
                    RequiresOperationalValidation = false
                }
            ]
        },
        new SeatPhraseologyProfile
        {
            Station = AtcStation.Approach,
            ChineseName = "进近",
            EnglishName = "Approach",
            InitialContactInstruction = "请继续报告高度、速度和进近意图。",
            EnglishInitialContactInstruction = " Continue reporting altitude, speed and approach intentions.",
            Examples =
            [
                new SeatPhraseologyExample
                {
                    Context = "进近首次联系",
                    PilotPhrase = "进近，国航1234，高度3000米，申请进近。",
                    ControllerPhrase = "国航1234，进近收到。请保持当前模拟程序并报告高度、速度和进近意图。",
                    RequiresOperationalValidation = true
                },
                new SeatPhraseologyExample
                {
                    Context = "速度高度报告",
                    PilotPhrase = "进近，国航1234，报告速度180节，高度3000米。",
                    ControllerPhrase = "国航1234，进近收到，速度和高度报告已记录，请继续等待进近指令。",
                    RequiresOperationalValidation = false
                }
            ]
        },
        new SeatPhraseologyProfile
        {
            Station = AtcStation.Center,
            ChineseName = "区域管制",
            EnglishName = "Center",
            InitialContactInstruction = "请继续报告高度、航向和航路。",
            EnglishInitialContactInstruction = " Continue reporting altitude, heading and route.",
            Examples =
            [
                new SeatPhraseologyExample
                {
                    Context = "区调首次联系",
                    PilotPhrase = "区调，国航1234，高度FL350，航向270。",
                    ControllerPhrase = "国航1234，区域管制收到。请继续报告高度、航向和航路。",
                    RequiresOperationalValidation = false
                },
                new SeatPhraseologyExample
                {
                    Context = "移交联系",
                    PilotPhrase = "区调，国航1234，联系你。",
                    ControllerPhrase = "国航1234，区域管制收到，请报告当前高度、航向和航路。",
                    RequiresOperationalValidation = false
                }
            ]
        }
    ];

    private static readonly IReadOnlyDictionary<AtcStation, SeatPhraseologyProfile> ByStation =
        Profiles.ToDictionary(profile => profile.Station);

    public static SeatPhraseologyProfile? Find(AtcStation station) =>
        ByStation.TryGetValue(station, out var profile) ? profile : null;
}
