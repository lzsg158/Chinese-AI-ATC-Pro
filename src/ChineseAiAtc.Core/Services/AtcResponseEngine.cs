using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 保守型规则回复引擎。未接入机场/跑道/交通/气象数据前，绝不自动发出起飞或着陆许可。
/// </summary>
public sealed class AtcResponseEngine
{
    private readonly AtcPhraseologyTemplateService _phraseologyTemplateService = new();

    /// <summary>
    /// 结构化话术模板入口：保留旧 <see cref="Generate"/> 的保守回复兼容行为，
    /// 新调用方可用本方法传入已校验授权上下文和 2-1 现实管制链结果。
    /// </summary>
    public AtcPhraseologyResult GeneratePhraseology(AtcPhraseologyTemplateRequest? request) =>
        _phraseologyTemplateService.Generate(request);

    public AtcResponse Generate(
        AtcRequest request,
        AircraftSnapshot? aircraft = null,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language));

        if (language == AtcPhraseologyLanguage.English)
            return GenerateEnglish(request, aircraft);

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
                Language = AtcPhraseologyLanguage.Chinese,
                Text = $"{spokenCallsign}，检测到{fields}报告存在冲突或超出可识别范围的内容，当前未采信相关数据，请重新清晰报告。",
                RecognitionConfidence = request.Confidence,
                RequiresOperationalValidation = true,
                SafetyNote = "解析到冲突或越界字段，已拒绝静默选择或使用不可信数据。"
            };
        }

        var (text, requiresValidation, note) = request.Intent switch
        {
            AtcIntent.CheckIn => (
                BuildChineseCheckIn(request, callsign, stationName),
                false,
                null),

            AtcIntent.RequestDepartureClearance => (
                $"{callsign}，收到仪表飞行放行申请，请保持等待，正在核对已确认的飞行计划及放行数据。",
                true,
                "申请已记录，尚未签发放行许可。"),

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

            AtcIntent.ReportHeading => BuildHeadingReply(request, aircraft, callsign),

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
            Language = AtcPhraseologyLanguage.Chinese,
            Text = text,
            RecognitionConfidence = request.Confidence,
            RequiresOperationalValidation = requiresValidation,
            SafetyNote = note
        };
    }

    private static string BuildChineseCheckIn(AtcRequest request, string callsign, string stationName)
    {
        var text = $"{callsign}，{stationName}收到，请报告当前高度、位置及飞行意图。";
        var guidance = SeatPhraseologyLibrary.Find(request.Station)?.InitialContactInstruction;
        return string.IsNullOrWhiteSpace(guidance) ? text : text + guidance;
    }

    private static string BuildEnglishCheckIn(AtcRequest request, string callsign, string stationName)
    {
        var text = $"{callsign}, {stationName}, go ahead. Report current altitude, position and intentions.";
        var guidance = SeatPhraseologyLibrary.Find(request.Station)?.EnglishInitialContactInstruction;
        return string.IsNullOrWhiteSpace(guidance) ? text : text + guidance;
    }

    private static AtcResponse GenerateEnglish(AtcRequest request, AircraftSnapshot? aircraft)
    {
        var callsign = request.Callsign;
        var spokenCallsign = callsign == "未知呼号" ? "Aircraft" : callsign;
        var stationName = ToEnglish(request.Station);

        if (request.UntrustedFields.Count > 0)
        {
            var fields = string.Join(", ", request.UntrustedFields.Select(ToEnglish));
            return new AtcResponse
            {
                Callsign = callsign,
                Station = request.Station,
                RecognizedIntent = request.Intent,
                Language = AtcPhraseologyLanguage.English,
                Text = $"{spokenCallsign}, conflicting or out-of-range values were detected in the reported {fields}; those values are not used. Report again clearly.",
                RecognitionConfidence = request.Confidence,
                RequiresOperationalValidation = true,
                SafetyNote = "Conflicting or out-of-range fields were rejected; no untrusted value was used."
            };
        }

        var (text, requiresValidation, note) = request.Intent switch
        {
            AtcIntent.CheckIn => (
                BuildEnglishCheckIn(request, spokenCallsign, stationName),
                false,
                (string?)null),

            AtcIntent.RequestDepartureClearance => (
                $"{spokenCallsign}, IFR clearance request received. Stand by while the confirmed flight plan and clearance data are checked.",
                true,
                "Request received; no clearance has been issued."),

            AtcIntent.RequestPushback => (
                $"{spokenCallsign}, pushback request received. Confirm the pre-pushback checks and that the surrounding area is clear; this records the request only and does not authorize pushback or engine start.",
                true,
                "Aircraft stand, ground vehicle and pushback route status are not available."),

            AtcIntent.RequestTaxi => (
                $"{spokenCallsign}, taxi request received. Report current stand, target runway and airport. Hold position until the taxi route is verified.",
                true,
                "Airport taxi route, work area and ground traffic data are not available."),

            AtcIntent.ReadyForDeparture => (
                $"{spokenCallsign}, ready-for-departure report received. Hold position and await an explicit takeoff clearance.",
                true,
                "A ready report is not a takeoff clearance."),

            AtcIntent.RequestTakeoff => (
                $"{spokenCallsign}, takeoff request received. Hold position. The system has not verified runway occupancy, wind, release conditions or separation; this is not a takeoff clearance.",
                true,
                "Runway status, weather and traffic separation are not connected; automatic takeoff approval is prohibited."),

            AtcIntent.ReportAltitude => BuildAltitudeReplyEnglish(request, aircraft, spokenCallsign),

            AtcIntent.ReportSpeed => BuildSpeedReplyEnglish(request, aircraft, spokenCallsign),

            AtcIntent.ReportHeading => BuildHeadingReplyEnglish(request, aircraft, spokenCallsign),

            AtcIntent.RequestLanding => (
                $"{spokenCallsign}, approach and landing request received. Continue the current simulated procedure and hold. Runway status and approach separation have not been verified; this is not a landing clearance.",
                true,
                "Runway status, weather and approach sequencing are not connected; automatic landing approval is prohibited."),

            AtcIntent.GoAround => (
                $"{spokenCallsign}, go-around report received. Continue the go-around procedure and await further instructions.",
                true,
                "Heading and altitude instructions after a go-around require the airport procedure and current traffic."),

            _ => (
                $"{spokenCallsign}, {stationName} received you, but the intent was not recognized. Use concise standard phraseology, for example: request taxi, report altitude three thousand feet, or ready for departure.",
                false,
                "Intent recognition confidence is low.")
        };

        return new AtcResponse
        {
            Callsign = callsign,
            Station = request.Station,
            RecognizedIntent = request.Intent,
            Language = AtcPhraseologyLanguage.English,
            Text = text,
            RecognitionConfidence = request.Confidence,
            RequiresOperationalValidation = requiresValidation,
            SafetyNote = note
        };
    }

    private static (string Text, bool RequiresValidation, string? Note) BuildAltitudeReplyEnglish(
        AtcRequest request, AircraftSnapshot? aircraft, string callsign)
    {
        var altitude = request.ReportedAltitudeFeet
            ?? (aircraft is not null ? (int)Math.Round(aircraft.AltitudeFeet) : (int?)null);

        return altitude is null
            ? ($"{callsign}, report altitude again, stating feet or meters.", false, null)
            : ($"{callsign}, altitude report recorded: {altitude.Value.ToString("N0", CultureInfo.InvariantCulture)} feet.", false, null);
    }

    private static (string Text, bool RequiresValidation, string? Note) BuildSpeedReplyEnglish(
        AtcRequest request, AircraftSnapshot? aircraft, string callsign)
    {
        // Unknown/invalid indicated airspeed is never reported as a number
        // (in particular never as 0): ask the pilot to report it instead.
        var speed = request.ReportedSpeedKnots
            ?? (aircraft?.IndicatedAirspeedKnots is { } ias
                && double.IsFinite(ias) && ias >= 0
                    ? (int)Math.Round(ias)
                    : (int?)null);

        return speed is null
            ? ($"{callsign}, report speed again in knots.", false, null)
            : ($"{callsign}, speed report recorded: {speed.Value} knots.", false, null);
    }

    private static (string Text, bool RequiresValidation, string? Note) BuildHeadingReplyEnglish(
        AtcRequest request, AircraftSnapshot? aircraft, string callsign)
    {
        // Reported values are shown as reported (parser already range-checks
        // them); only the aircraft fallback is wrapped into 0-359.
        var heading = request.ReportedHeadingDegrees
            ?? NormalizeHeading(aircraft is not null ? (int)Math.Round(aircraft.HeadingDegrees) : (int?)null);

        return heading is null
            ? ($"{callsign}, report heading again in degrees.", false, null)
            : ($"{callsign}, heading report recorded: {heading.Value:D3} degrees.", false, null);
    }

    private static int? NormalizeHeading(int? heading) =>
        heading is null ? null : ((heading.Value % 360) + 360) % 360;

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
        // Unknown/invalid indicated airspeed is never reported as a number
        // (in particular never as 0): ask the pilot to report it instead.
        var speed = request.ReportedSpeedKnots
            ?? (aircraft?.IndicatedAirspeedKnots is { } ias
                && double.IsFinite(ias) && ias >= 0
                    ? (int)Math.Round(ias)
                    : (int?)null);

        return speed is null
            ? ($"{callsign}，请重复报告速度，单位为节。", false, null)
            : ($"{callsign}，速度报告已记录：{speed.Value}节。", false, null);
    }

    private static (string Text, bool RequiresValidation, string? Note) BuildHeadingReply(
        AtcRequest request, AircraftSnapshot? aircraft, string callsign)
    {
        // Reported values are shown as reported (parser already range-checks
        // them); only the aircraft fallback is wrapped into 0-359.
        var heading = request.ReportedHeadingDegrees
            ?? NormalizeHeading(aircraft is not null ? (int)Math.Round(aircraft.HeadingDegrees) : (int?)null);

        return heading is null
            ? ($"{callsign}，请重复报告航向，单位为度。", false, null)
            : ($"{callsign}，航向报告已记录：{heading.Value:D3}度。", false, null);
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

    private static string ToEnglish(AtcStation station) => station switch
    {
        AtcStation.ClearanceDelivery => "Clearance Delivery",
        AtcStation.Ground => "Ground",
        AtcStation.Apron => "Apron",
        AtcStation.Tower => "Tower",
        AtcStation.Departure => "Departure",
        AtcStation.Approach => "Approach",
        AtcStation.Center => "Center",
        _ => "Control"
    };

    private static string ToEnglish(AtcParsedField field) => field switch
    {
        AtcParsedField.Callsign => "callsign",
        AtcParsedField.Runway => "runway",
        AtcParsedField.Altitude => "altitude",
        AtcParsedField.Heading => "heading",
        AtcParsedField.Speed => "speed",
        AtcParsedField.Route => "route",
        _ => "unknown field"
    };
}
