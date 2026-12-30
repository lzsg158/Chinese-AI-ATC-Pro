using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 全国全机模完整通话记录模板：登机→放行→机坪→地面→塔台→离场→区调→
/// 目的地介绍→进近→着陆滑行停机，含客舱广播、机长广播、副驾驶口令
/// （襟翼/减速板/反推/自动刹车）。变量全部由调用方从飞行计划、设施识别、
/// 频率库、导航数据与天气填入；缺失时降级为通用话术并列入 MissingFields，
/// 不编造机场、频率、跑道、机位或速度。客舱/机长/目的地文案复用现有模块。
/// </summary>
public sealed class FullFlightDialogueService
{
    private readonly DestinationIntroductionLibrary _destinations;

    public FullFlightDialogueService(DestinationIntroductionLibrary? destinations = null)
    {
        _destinations = destinations ?? DestinationIntroductionLibrary.CreateDefault();
    }

    public static AircraftFamily DetectFamily(string? aircraftType)
    {
        if (string.IsNullOrWhiteSpace(aircraftType)) return AircraftFamily.Generic;
        var t = aircraftType.Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");
        if (t.StartsWith("C919") || t.StartsWith("ARJ") || t.StartsWith("C929"))
            return AircraftFamily.Comac;
        if (t.StartsWith("A2") || t.StartsWith("A3") || t.Contains("AIRBUS") || t.Contains("空客"))
            return AircraftFamily.Airbus;
        if (t.StartsWith("B7") || t.StartsWith("B38") || t.StartsWith("B39")
            || t.Contains("BOEING") || t.Contains("波音")
            // Bare Boeing model numbers as typed in flight plans: 737-800,
            // 777-300ER, 787-9 (hyphens already stripped above).
            || t.StartsWith("707") || t.StartsWith("717") || t.StartsWith("727")
            || t.StartsWith("737") || t.StartsWith("747") || t.StartsWith("757")
            || t.StartsWith("767") || t.StartsWith("777") || t.StartsWith("787"))
            return AircraftFamily.Boeing;
        return AircraftFamily.Generic;
    }

    public FullFlightDialogueResult Generate(FullFlightDialogueRequest? request)
    {
        var r = request ?? new FullFlightDialogueRequest();
        var missing = new List<string>();
        var lines = new List<DialogueLine>();
        var family = DetectFamily(r.AircraftType);
        var cs = Req(r.Callsign, "航班号", missing) ?? "本航班";
        var dep = Req(r.DepartureAirportName, "出发机场", missing);
        var dst = Req(r.DestinationAirportName, "目的地", missing);
        var stand = Req(r.DepartureStand, "停机位", missing);
        var depRwy = Req(r.DepartureRunway, "离场跑道", missing);
        var arrRwy = Req(r.ArrivalRunway, "落地跑道", missing);

        void Add(DialogueStage s, DialogueSpeaker sp, string text) =>
            lines.Add(new DialogueLine(s, sp, text));
        string Freq(decimal? f, string name)
        {
            if (f is > 0) return f.Value.ToString("0.00", CultureInfo.InvariantCulture);
            missing.Add(name);
            return "指定频率";
        }

        // 一、登机与机长广播（复用客舱/机长模块文案）
        AddCabin(lines, CabinAnnouncementKind.Welcome);
        AddCaptain(lines, CaptainAnnouncementKind.Boarding);
        Add(DialogueStage.Boarding, DialogueSpeaker.Purser,
            "客舱准备完毕，旅客登机完毕，舱门关闭。");
        Add(DialogueStage.Boarding, DialogueSpeaker.Copilot,
            "舱门关闭，滑梯预位，检查单完成。");

        // 二、放行
        Add(DialogueStage.Clearance, DialogueSpeaker.Pilot,
            $"{dep ?? "出发机场"}放行，{cs}" +
            (stand is null ? "" : $"，停机位{stand}") +
            "，申请放行" + (dst is null ? "。" : $"，目的地{dst}。"));
        var clearance = $"{cs}，{dep ?? "出发机场"}放行，许可至{dst ?? "目的地"}";
        if (!string.IsNullOrWhiteSpace(r.DepartureProcedure))
            clearance += $"，离场程序{r.DepartureProcedure}";
        else missing.Add("离场程序");
        if (r.InitialAltitudeMeters is > 0)
            clearance += $"，初始高度{r.InitialAltitudeMeters}米";
        else missing.Add("初始高度");
        if (!string.IsNullOrWhiteSpace(r.Squawk))
            clearance += $"，应答机{r.Squawk}";
        else missing.Add("应答机");
        clearance += $"，离场频率{Freq(r.DepartureFrequencyMHz, "离场频率")}。";
        Add(DialogueStage.Clearance, DialogueSpeaker.ClearanceDelivery, clearance);
        Add(DialogueStage.Clearance, DialogueSpeaker.Pilot,
            $"许可至{dst ?? "目的地"}，复诵完毕，{cs}。");
        Add(DialogueStage.Clearance, DialogueSpeaker.ClearanceDelivery,
            $"复诵正确，联系机坪{Freq(r.ApronFrequencyMHz, "机坪频率")}。");

        // 三、推出开车
        Add(DialogueStage.Pushback, DialogueSpeaker.Pilot,
            $"{dep ?? "出发机场"}机坪，{cs}" +
            (stand is null ? "" : $"，停机位{stand}") + "，申请推出开车。");
        Add(DialogueStage.Pushback, DialogueSpeaker.Apron,
            $"{cs}，机坪，可以推出" +
            (string.IsNullOrWhiteSpace(r.PushbackDirection)
                ? "" : $"，机头朝{r.PushbackDirection}") + "，推出后等待开车。");
        Add(DialogueStage.Pushback, DialogueSpeaker.Apron,
            $"{cs}，可以开车，联系地面{Freq(r.GroundFrequencyMHz, "地面频率")}。");
        AddCaptain(lines, CaptainAnnouncementKind.DepartureBriefing);

        // 四、滑行
        Add(DialogueStage.Taxi, DialogueSpeaker.Pilot,
            $"{dep ?? "出发机场"}地面，{cs}，申请滑行。");
        Add(DialogueStage.Taxi, DialogueSpeaker.Ground,
            depRwy is null
                ? $"{cs}，地面，沿指定滑行道滑行至等待点。"
                : $"{cs}，地面，滑行至跑道{depRwy}等待点" +
                  (string.IsNullOrWhiteSpace(r.TaxiRouteOut)
                      ? "。" : $"，经滑行道{r.TaxiRouteOut}。"));
        if (string.IsNullOrWhiteSpace(r.TaxiRouteOut)) missing.Add("滑出路线");
        Add(DialogueStage.Taxi, DialogueSpeaker.Copilot,
            $"滑行检查单完成，襟翼{TakeoffFlap(family)}，配平已调。");
        Add(DialogueStage.Taxi, DialogueSpeaker.Ground,
            $"{cs}，联系塔台{Freq(r.TowerFrequencyMHz, "塔台频率")}。");

        // 五、起飞
        Add(DialogueStage.Takeoff, DialogueSpeaker.Pilot,
            $"{dep ?? "出发机场"}塔台，{cs}" +
            (depRwy is null ? "" : $"，{depRwy}外等待") + "，准备起飞。");
        Add(DialogueStage.Takeoff, DialogueSpeaker.Tower,
            $"{cs}，塔台" +
            (string.IsNullOrWhiteSpace(r.DepartureWind)
                ? "" : $"，地面风{r.DepartureWind}") +
            (depRwy is null ? "，可以起飞。" : $"，跑道{depRwy}，可以起飞。"));
        if (string.IsNullOrWhiteSpace(r.DepartureWind)) missing.Add("离场风向风速");
        Add(DialogueStage.Takeoff, DialogueSpeaker.Pilot,
            (depRwy is null ? "可以起飞，" : $"{depRwy}可以起飞，") + $"{cs}。");
        Add(DialogueStage.Takeoff, DialogueSpeaker.Purser, "客舱准备完毕，可以起飞。");
        Add(DialogueStage.Takeoff, DialogueSpeaker.Copilot, TakeoffCallouts(family, r, missing));
        Add(DialogueStage.Takeoff, DialogueSpeaker.Tower,
            $"{cs}，联系离场{Freq(r.DepartureFrequencyMHz, "离场频率")}，再见。");

        // 六、爬升巡航与区调移交
        Add(DialogueStage.ClimbCruise, DialogueSpeaker.Pilot,
            $"{dep ?? "出发机场"}离场，{cs}，上升中。");
        Add(DialogueStage.ClimbCruise, DialogueSpeaker.Departure,
            $"{cs}，雷达识别，沿离场程序上升" +
            (r.InitialAltitudeMeters is > 0 ? $"至{r.InitialAltitudeMeters}米。" : "。"));
        Add(DialogueStage.ClimbCruise, DialogueSpeaker.Copilot,
            $"襟翼收上，自动驾驶接通，起飞后检查单完成。");
        var centers = r.Centers ?? [];
        if (centers.Count == 0) missing.Add("区调移交链");
        foreach (var center in centers)
        {
            Add(DialogueStage.ClimbCruise, DialogueSpeaker.Center,
                $"{cs}，联系{center.Name}区调{Freq(center.FrequencyMHz, $"{center.Name}区调频率")}。");
            Add(DialogueStage.ClimbCruise, DialogueSpeaker.Pilot,
                $"{center.Name}区调，{cs}" +
                (r.CruiseAltitudeMeters is > 0
                    ? $"，巡航高度{r.CruiseAltitudeMeters}米。" : "，巡航中。"));
        }
        if (r.CruiseAltitudeMeters is not > 0) missing.Add("巡航高度");
        AddCaptain(lines, CaptainAnnouncementKind.Cruise);
        AddCabin(lines, CabinAnnouncementKind.InFlightService);

        // 七、目的地介绍（复用目的地库；无文案不编造景点）
        if (_destinations.TryGet(r.DestinationIcao, out var script)
            && !string.IsNullOrWhiteSpace(script.ChineseText))
        {
            Add(DialogueStage.DestinationIntroduction, DialogueSpeaker.Captain, script.ChineseText);
        }
        else
        {
            missing.Add("目的地介绍文案");
            Add(DialogueStage.DestinationIntroduction, DialogueSpeaker.Captain,
                $"各位旅客，我们即将到达{dst ?? "目的地"}，请系好安全带，收起小桌板，调直座椅靠背。");
        }
        AddCabin(lines, CabinAnnouncementKind.ArrivalPreparation);

        // 八、进近
        Add(DialogueStage.Approach, DialogueSpeaker.Center,
            $"{cs}，下降高度4500米，联系进近{Freq(r.ApproachFrequencyMHz, "进近频率")}。");
        Add(DialogueStage.Approach, DialogueSpeaker.Pilot,
            $"{dst ?? "目的地"}进近，{cs}，高度4500米" +
            (string.IsNullOrWhiteSpace(r.AtisCode) ? "。" : $"，通播{r.AtisCode}。"));
        Add(DialogueStage.Approach, DialogueSpeaker.Approach,
            $"{cs}，进近，雷达引导" +
            (arrRwy is null ? "进近" : $"至跑道{arrRwy}盲降") +
            "，下降高度1200米" +
            (r.QnhHpa is > 0 ? $"，修正海压{r.QnhHpa}。" : "。"));
        if (r.QnhHpa is not > 0) missing.Add("修正海压");
        Add(DialogueStage.Approach, DialogueSpeaker.Copilot, ApproachCallouts(family));
        Add(DialogueStage.Approach, DialogueSpeaker.Approach,
            $"{cs}，" + (arrRwy is null ? "可以进近" : $"可以盲降进近跑道{arrRwy}") +
            $"，联系塔台{Freq(r.ArrivalTowerFrequencyMHz, "落地塔台频率")}。");

        // 九、着陆滑行停机
        Add(DialogueStage.LandingTaxiIn, DialogueSpeaker.Pilot,
            $"{dst ?? "目的地"}塔台，{cs}" +
            (arrRwy is null ? "，进近中。" : $"，{arrRwy}盲降，5海里。"));
        Add(DialogueStage.LandingTaxiIn, DialogueSpeaker.Tower,
            $"{cs}，塔台" +
            (string.IsNullOrWhiteSpace(r.ArrivalWind)
                ? "" : $"，地面风{r.ArrivalWind}") +
            (arrRwy is null ? "，可以落地。" : $"，跑道{arrRwy}，可以落地。"));
        if (string.IsNullOrWhiteSpace(r.ArrivalWind)) missing.Add("落地风向风速");
        Add(DialogueStage.LandingTaxiIn, DialogueSpeaker.Copilot, LandingCallouts(family));
        Add(DialogueStage.LandingTaxiIn, DialogueSpeaker.Tower,
            $"{cs}，脱离跑道后联系地面{Freq(r.ArrivalGroundFrequencyMHz, "落地地面频率")}。");
        var arrStand = Req(r.ArrivalStand, "到达停机位", missing);
        Add(DialogueStage.LandingTaxiIn, DialogueSpeaker.Ground,
            arrStand is null
                ? $"{cs}，地面，沿指定滑行道滑行至停机位。"
                : $"{cs}，地面，滑行至停机位{arrStand}" +
                  (string.IsNullOrWhiteSpace(r.TaxiRouteIn)
                      ? "。" : $"，经滑行道{r.TaxiRouteIn}。"));
        if (string.IsNullOrWhiteSpace(r.TaxiRouteIn)) missing.Add("滑入路线");
        Add(DialogueStage.LandingTaxiIn, DialogueSpeaker.Purser,
            $"各位旅客，飞机已降落{dst ?? "目的地"}。飞机还在滑行，请不要解开安全带，不要打开行李架。感谢乘坐本次航班，下次旅途再见。");
        Add(DialogueStage.LandingTaxiIn, DialogueSpeaker.Ground,
            $"{cs}，到位后关车，欢迎来到{dst ?? "目的地"}。");
        Add(DialogueStage.LandingTaxiIn, DialogueSpeaker.Copilot,
            "停机检查单完成，襟翼收上，APU接通。");
        Add(DialogueStage.LandingTaxiIn, DialogueSpeaker.Purser,
            "舱门解除预位，可以开门。");

        return new FullFlightDialogueResult
        {
            Family = family,
            Lines = lines,
            MissingFields = missing.Distinct().ToList()
        };
    }

    private static string? Req(string? value, string name, List<string> missing)
    {
        if (!string.IsNullOrWhiteSpace(value)) return value.Trim();
        missing.Add(name);
        return null;
    }

    private static string TakeoffFlap(AircraftFamily family) => family switch
    {
        AircraftFamily.Airbus => "1+F",
        AircraftFamily.Boeing => "5",
        AircraftFamily.Comac => "2",
        _ => "起飞位"
    };

    private static string TakeoffCallouts(
        AircraftFamily family, FullFlightDialogueRequest r, List<string> missing)
    {
        var speeds = "";
        if (r.V1Knots is > 0 && r.VrKnots is > 0)
            speeds = $"决断速度{r.V1Knots}节，抬轮{r.VrKnots}节。";
        else
        {
            missing.Add("V1/VR速度");
            speeds = "决断速度。抬轮。";
        }
        var flapRetract = family switch
        {
            AircraftFamily.Airbus => "V2加10，襟翼1，襟翼收上。",
            AircraftFamily.Boeing => "襟翼1，襟翼收上。",
            AircraftFamily.Comac => "襟翼1，襟翼收上。",
            _ => "襟翼收上。"
        };
        return $"推力调定，速度活。100节。{speeds}正上升，收轮。{flapRetract}";
    }

    private static string ApproachCallouts(AircraftFamily family) => family switch
    {
        AircraftFamily.Airbus => "襟翼2，减速板预位。放轮，襟翼3，襟翼全，着陆检查单完成。",
        AircraftFamily.Boeing => "襟翼15，减速板预位。放轮，襟翼30，着陆检查单完成。",
        AircraftFamily.Comac => "襟翼3，减速板预位。放轮，襟翼全，着陆检查单完成。",
        _ => "放轮，襟翼着陆位，着陆检查单完成。"
    };

    private static string LandingCallouts(AircraftFamily family)
    {
        const string heights = "1000英尺稳定，500英尺，决断高度，跑道能见，继续。50、40、30、20、10。";
        return family switch
        {
            AircraftFamily.Airbus =>
                heights + "收油门。接地，减速板升起，反推展开，自动刹车工作。80节，反推慢车。",
            AircraftFamily.Boeing =>
                heights + "接地，减速板升起，反推展开，自动刹车工作。60节，反推慢车。",
            AircraftFamily.Comac =>
                heights + "收油门。接地，减速板升起，反推展开，自动刹车工作。80节，反推慢车。",
            _ => heights + "接地，减速板升起，人工刹车。"
        };
    }

    private static void AddCabin(List<DialogueLine> lines, CabinAnnouncementKind kind)
    {
        if (!CabinAnnouncementText.TryBuild(
                kind, CabinAnnouncementLanguage.Chinese, out var segments, out _))
            return;
        var stage = kind switch
        {
            CabinAnnouncementKind.Welcome => DialogueStage.Boarding,
            CabinAnnouncementKind.InFlightService => DialogueStage.ClimbCruise,
            _ => DialogueStage.DestinationIntroduction
        };
        foreach (var segment in segments)
            lines.Add(new DialogueLine(stage, DialogueSpeaker.Purser, segment.Text));
    }

    private static void AddCaptain(List<DialogueLine> lines, CaptainAnnouncementKind kind)
    {
        if (CaptainAnnouncementText.TryBuild(kind, null, DateTimeOffset.UtcNow,
                out var chinese, out _, out _) != CaptainAnnouncementBuildStatus.Ok)
            return;
        var stage = kind switch
        {
            CaptainAnnouncementKind.Boarding => DialogueStage.Boarding,
            CaptainAnnouncementKind.DepartureBriefing => DialogueStage.Pushback,
            _ => DialogueStage.ClimbCruise
        };
        lines.Add(new DialogueLine(stage, DialogueSpeaker.Captain, chinese));
    }
}
