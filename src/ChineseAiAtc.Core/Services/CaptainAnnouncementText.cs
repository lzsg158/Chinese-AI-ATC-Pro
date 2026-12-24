using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

internal enum CaptainAnnouncementBuildStatus
{
    Ok,
    MissingVerifiedInput,
    InvalidInput
}

internal static class CaptainAnnouncementText
{
    public static bool TryMapPhase(FlightPhase phase, out CaptainAnnouncementKind kind)
    {
        switch (phase)
        {
            case FlightPhase.Parked:
                kind = CaptainAnnouncementKind.Boarding;
                return true;
            case FlightPhase.Pushback:
                kind = CaptainAnnouncementKind.DepartureBriefing;
                return true;
            case FlightPhase.Takeoff:
                kind = CaptainAnnouncementKind.TakeoffPreparation;
                return true;
            case FlightPhase.Climb:
                kind = CaptainAnnouncementKind.AfterTakeoff;
                return true;
            case FlightPhase.Cruise:
                kind = CaptainAnnouncementKind.Cruise;
                return true;
            case FlightPhase.Descent:
                kind = CaptainAnnouncementKind.DescentBriefing;
                return true;
            case FlightPhase.Approach:
                kind = CaptainAnnouncementKind.ApproachBriefing;
                return true;
            case FlightPhase.Landing:
                kind = CaptainAnnouncementKind.Landing;
                return true;
            case FlightPhase.GoAround:
                kind = CaptainAnnouncementKind.GoAround;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    public static bool TryGetPhaseForKind(CaptainAnnouncementKind kind, out FlightPhase phase)
    {
        switch (kind)
        {
            case CaptainAnnouncementKind.Boarding:
                phase = FlightPhase.Parked;
                return true;
            case CaptainAnnouncementKind.DepartureBriefing:
                phase = FlightPhase.Pushback;
                return true;
            case CaptainAnnouncementKind.TakeoffPreparation:
                phase = FlightPhase.Takeoff;
                return true;
            case CaptainAnnouncementKind.AfterTakeoff:
                phase = FlightPhase.Climb;
                return true;
            case CaptainAnnouncementKind.Cruise:
                phase = FlightPhase.Cruise;
                return true;
            case CaptainAnnouncementKind.DescentBriefing:
                phase = FlightPhase.Descent;
                return true;
            case CaptainAnnouncementKind.ApproachBriefing:
                phase = FlightPhase.Approach;
                return true;
            case CaptainAnnouncementKind.Landing:
                phase = FlightPhase.Landing;
                return true;
            case CaptainAnnouncementKind.GoAround:
                phase = FlightPhase.GoAround;
                return true;
            default:
                phase = FlightPhase.Unknown;
                return false;
        }
    }

    public static bool IsScenario(CaptainAnnouncementKind kind)
    {
        return kind is CaptainAnnouncementKind.Delay
            or CaptainAnnouncementKind.Turbulence
            or CaptainAnnouncementKind.Diversion;
    }

    public static CaptainAnnouncementBuildStatus TryBuild(
        CaptainAnnouncementKind kind,
        CaptainAnnouncementInput? input,
        DateTimeOffset nowUtc,
        out string chinese,
        out string english,
        out string error)
    {
        chinese = string.Empty;
        english = string.Empty;
        error = string.Empty;

        if (!Enum.IsDefined(kind))
        {
            error = "未知的机长广播类型。";
            return CaptainAnnouncementBuildStatus.InvalidInput;
        }

        if (IsScenario(kind))
        {
            if (input is null
                || !Enum.IsDefined(input.Source)
                || input.Source == CaptainAnnouncementInputSource.Unspecified)
            {
                error = "场景广播需要已核实状态或飞行员/操作员输入。";
                return CaptainAnnouncementBuildStatus.MissingVerifiedInput;
            }

            if (input.ExpiresAtUtc is { } expires && expires <= nowUtc)
            {
                error = "场景输入已过期，不能播报或恢复。";
                return CaptainAnnouncementBuildStatus.InvalidInput;
            }
        }

        switch (kind)
        {
            case CaptainAnnouncementKind.Boarding:
                chinese = "女士们、先生们，欢迎登机。请按照登机牌就座，并将行李放置在行李架内。";
                english = "Ladies and gentlemen, welcome aboard. Please take your seats according to your boarding pass and stow your baggage in the overhead bins.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.DepartureBriefing:
                chinese = "女士们、先生们，飞机即将推出。请系好安全带，收起小桌板，调直座椅靠背。";
                english = "Ladies and gentlemen, we are about to push back. Please fasten your seat belts, stow your tray tables, and return your seat backs to the upright position.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.TakeoffPreparation:
                chinese = "女士们、先生们，飞机即将起飞。请确认安全带已系好，听从客舱乘务员安排。";
                english = "Ladies and gentlemen, we are about to take off. Please make sure your seat belts are fastened and follow the cabin crew's instructions.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.AfterTakeoff:
                chinese = "女士们、先生们，飞机已经起飞并进入爬升阶段。请保持安全带系好，听从客舱乘务员安排。";
                english = "Ladies and gentlemen, we have taken off and are climbing. Please keep your seat belts fastened and follow the cabin crew's instructions.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.Cruise:
                chinese = "女士们、先生们，飞机已到达巡航高度。请保持安全带系好，需要帮助请联系客舱乘务员。";
                english = "Ladies and gentlemen, we have reached our cruising altitude. Please keep your seat belts fastened and contact the cabin crew if you need assistance.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.DescentBriefing:
                chinese = "女士们、先生们，飞机开始下降。请回到座位，系好安全带，收起小桌板，调直座椅靠背。";
                english = "Ladies and gentlemen, we have started our descent. Please return to your seats, fasten your seat belts, stow your tray tables, and return your seat backs to the upright position.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.ApproachBriefing:
                chinese = "女士们、先生们，飞机即将进近。请调直座椅靠背，收起小桌板，系好安全带。";
                english = "Ladies and gentlemen, we are approaching our destination. Please return your seat backs to the upright position, stow your tray tables, and fasten your seat belts.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.Landing:
                chinese = "女士们、先生们，飞机即将着陆。请保持安全带系好，直至飞机完全停稳。";
                english = "Ladies and gentlemen, we are about to land. Please keep your seat belts fastened until the aircraft has come to a complete stop.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.GoAround:
                chinese = "女士们、先生们，由于运行原因，飞机正在复飞。请保持座位并系好安全带，听从客舱乘务员安排。";
                english = "Ladies and gentlemen, we are going around for operational reasons. Please remain seated with your seat belts fastened and follow the cabin crew's instructions.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.Delay:
                if (input?.DelayMinutes is not int delayMinutes)
                {
                    error = "延误广播需要核实或输入的延误分钟数。";
                    return CaptainAnnouncementBuildStatus.MissingVerifiedInput;
                }

                if (delayMinutes < 1 || delayMinutes > 1440)
                {
                    error = "延误分钟数必须在 1 到 1440 之间。";
                    return CaptainAnnouncementBuildStatus.InvalidInput;
                }

                chinese = $"女士们、先生们，由于运行原因，本次航班预计延误{delayMinutes}分钟。";
                english = $"Ladies and gentlemen, this flight is expected to be delayed by {delayMinutes} minutes for operational reasons.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.Turbulence:
                chinese = "女士们、先生们，飞机正在经历颠簸。请回到座位，系好安全带，听从客舱乘务员安排。";
                english = "Ladies and gentlemen, we are experiencing turbulence. Please return to your seats, fasten your seat belts, and follow the cabin crew's instructions.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.Diversion:
                if (string.IsNullOrWhiteSpace(input?.DiversionAirport))
                {
                    error = "备降广播需要核实或输入的备降机场。";
                    return CaptainAnnouncementBuildStatus.MissingVerifiedInput;
                }

                var airport = input.DiversionAirport.Trim();
                if (airport.Length > 40
                    || airport.Any(character => char.IsControl(character) || !(char.IsLetterOrDigit(character) || character == ' ' || character == '-')))
                {
                    error = "备降机场名称无效。";
                    return CaptainAnnouncementBuildStatus.InvalidInput;
                }

                chinese = $"女士们、先生们，由于运行原因，本次航班将备降{airport}。";
                english = $"Ladies and gentlemen, this flight will divert to {airport} for operational reasons.";
                return CaptainAnnouncementBuildStatus.Ok;

            default:
                error = "未知的机长广播类型。";
                return CaptainAnnouncementBuildStatus.InvalidInput;
        }
    }
}
