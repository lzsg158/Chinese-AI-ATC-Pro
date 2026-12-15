using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 保守型规则回复引擎。未接入机场/跑道/交通/气象数据前，绝不自动发出起飞或着陆许可。
/// </summary>
public sealed class AtcResponseEngine
{
    public AtcResponse Generate(AtcRequest request, AircraftSnapshot? aircraft = null)
    {
        ArgumentNullException.ThrowIfNull(request);

        var callsign = request.Callsign;
        var stationName = ToChinese(request.Station);

        if (request.UntrustedFields.Count > 0)
        {
            var fields = string.Join("、", request.UntrustedFields.Select(ToChinese));
            var spokenCallsign = callsign == "未知呼号" ? "航空器" : callsign;
            return new AtcResponse
            {
                Callsign = callsign,
                Station = request.Station,
                RecognizedIntent = request.Intent,
                Text = $"{spokenCallsign}，检测到{fields}报告存在冲突或超出可识别范围的内容，当前未采信相关数据，请重新清晰报告。",
                RecognitionConfidence = request.Confidence,
                RequiresOperationalValidation = true,
                SafetyNote = "解析到冲突或越界字段，已拒绝静默选择或使用不可信数据。"
            };
        }

        var (text, requiresValidation, note) = request.Intent switch
        {
            AtcIntent.CheckIn => (
                $"{callsign}，{stationName}收到，请报告当前高度、位置及飞行意图。",
                false,
                null),

            AtcIntent.RequestPushback => (
                $"{callsign}，收到推出开车申请。请确认已按机组检查单完成推出前检查，并确认周围区域安全；当前仅记录申请，尚未授权推出或开车。",
                true,
                "尚未接入机位、地面车辆及推出路线状态。"),

            AtcIntent.RequestTaxi => (
                $"{callsign}，收到滑行申请。请报告当前停机位、目标跑道及机场名称；在滑行路线核验前，请保持当前位置。",
                true,
                "尚未接入机场滑行道图、施工区和地面交通数据。"),

            AtcIntent.ReadyForDeparture => (
                $"{callsign}，收到准备起飞报告，请保持等待，等待明确的起飞许可。",
                true,
                "准备就绪报告不等于起飞许可。"),

            AtcIntent.RequestTakeoff => (
                $"{callsign}，收到起飞申请，请保持等待。当前系统尚未核验跑道占用、风况、放行条件及间隔，因此这不是起飞许可。",
                true,
                "未接入跑道状态、气象和交通间隔数据，禁止自动批准起飞。"),

            AtcIntent.ReportAltitude => BuildAltitudeReply(request, aircraft, callsign),

            AtcIntent.ReportSpeed => BuildSpeedReply(request, aircraft, callsign),

            AtcIntent.RequestLanding => (
                $"{callsign}，收到进近/着陆申请。请保持当前模拟飞行程序并等待明确指令；当前系统尚未核验跑道状态和进近间隔，这不是着陆许可。",
                true,
                "未接入跑道状态、气象和进近排序数据，禁止自动批准着陆。"),

            AtcIntent.GoAround => (
                $"{callsign}，复飞报告收到。请按当前模拟器程序保持复飞航迹，并等待下一条明确指令。",
                true,
                "复飞后的航向和高度指令需要结合机场程序与实时交通确定。"),

            _ => (
                $"{callsign}，{stationName}收到，但未能准确识别你的意图。请使用简短标准用语重新呼叫，例如：申请滑行、报告高度三千英尺、准备起飞。",
                false,
                "意图识别置信度较低。")
        };

        return new AtcResponse
        {
            Callsign = callsign,
            Station = request.Station,
            RecognizedIntent = request.Intent,
            Text = text,
            RecognitionConfidence = request.Confidence,
            RequiresOperationalValidation = requiresValidation,
            SafetyNote = note
        };
    }

    private static (string Text, bool RequiresValidation, string? Note) BuildAltitudeReply(
        AtcRequest request, AircraftSnapshot? aircraft, string callsign)
    {
        var altitude = request.ReportedAltitudeFeet
            ?? (aircraft is not null ? (int)Math.Round(aircraft.AltitudeFeet) : (int?)null);

        return altitude is null
            ? ($"{callsign}，请重复报告高度，并说明单位是英尺还是米。", false, null)
            : ($"{callsign}，报告高度已记录：{altitude.Value:N0}英尺。", false, null);
    }

    private static (string Text, bool RequiresValidation, string? Note) BuildSpeedReply(
        AtcRequest request, AircraftSnapshot? aircraft, string callsign)
    {
        var speed = request.ReportedSpeedKnots
            ?? (aircraft is not null ? (int)Math.Round(aircraft.IndicatedAirspeedKnots) : (int?)null);

        return speed is null
            ? ($"{callsign}，请重复报告速度，单位为节。", false, null)
            : ($"{callsign}，速度报告已记录：{speed.Value}节。", false, null);
    }

    private static string ToChinese(AtcStation station) => station switch
    {
        AtcStation.ClearanceDelivery => "放行",
        AtcStation.Ground => "地面",
        AtcStation.Apron => "机坪",
        AtcStation.Tower => "塔台",
        AtcStation.Departure => "离场",
        AtcStation.Approach => "进近",
        AtcStation.Center => "区域管制",
        _ => "管制"
    };

    private static string ToChinese(AtcParsedField field) => field switch
    {
        AtcParsedField.Callsign => "呼号",
        AtcParsedField.Runway => "跑道",
        AtcParsedField.Altitude => "高度",
        AtcParsedField.Heading => "航向",
        AtcParsedField.Speed => "速度",
        AtcParsedField.Route => "航路",
        _ => "未知字段"
    };
}
