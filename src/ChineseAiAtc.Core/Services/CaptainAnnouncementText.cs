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
                chinese = "女士们、先生们，欢迎登机。请您按照登机牌上的座位号就座，将随身行李妥善放置在行李架内，并保持客舱通道畅通。需要帮助时，请随时联系客舱乘务员。";
                english = "Ladies and gentlemen, welcome aboard. Please take your seat according to your boarding pass, stow your carry-on baggage safely in the overhead bin, and keep the aisle clear. If you need assistance, please contact the cabin crew.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.DepartureBriefing:
                chinese = "女士们、先生们，飞机即将推出。请您回到座位，系好安全带，收起小桌板，调直座椅靠背，并将手机等电子设备调至飞行模式。乘务员请检查客舱并做好起飞前准备。";
                english = "Ladies and gentlemen, we are about to push back. Please take your seat, fasten your seat belt, stow your tray table, return your seat back to the upright position, and switch electronic devices to airplane mode. Cabin crew, please prepare the cabin for departure.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.TakeoffPreparation:
                chinese = "女士们、先生们，飞机即将起飞。请您再次确认安全带已系好，收起小桌板并调直座椅靠背。起飞过程中请保持安静，听从客舱乘务员的安全提示。";
                english = "Ladies and gentlemen, we are about to take off. Please confirm that your seat belt is securely fastened, your tray table is stowed, and your seat back is upright. Please follow the cabin crew's safety instructions during takeoff.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.AfterTakeoff:
                chinese = "女士们、先生们，飞机已经起飞并进入爬升阶段。请您留在座位上并系好安全带，直到安全带指示灯熄灭。需要帮助时，请联系客舱乘务员。";
                english = "Ladies and gentlemen, we have taken off and are climbing. Please remain seated with your seat belt fastened until the seat belt sign is switched off. Contact the cabin crew if you need assistance.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.Cruise:
                chinese = "女士们、先生们，飞机已到达巡航高度。现在您可以解开安全带在客舱内适当活动，但为了安全，请尽量保持安全带系好。需要帮助时，请联系客舱乘务员。";
                english = "Ladies and gentlemen, we have reached our cruising altitude. You may leave your seat, but please keep your seat belt fastened whenever you are seated. Contact the cabin crew if you need assistance.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.DescentBriefing:
                chinese = "女士们、先生们，飞机开始下降。请您回到座位，系好安全带，收起小桌板，调直座椅靠背，并将行李妥善固定。客舱乘务员将进行着陆前的客舱检查。";
                english = "Ladies and gentlemen, we have started our descent. Please return to your seat, fasten your seat belt, stow your tray table, return your seat back to the upright position, and secure your baggage. The cabin crew will prepare the cabin for landing.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.ApproachBriefing:
                chinese = "女士们、先生们，飞机即将进近。请您再次确认安全带已系好，收起小桌板，调直座椅靠背，并保持洗手间无人使用。";
                english = "Ladies and gentlemen, we are approaching our destination. Please confirm that your seat belt is fastened, your tray table is stowed, your seat back is upright, and the lavatories are unoccupied.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.Landing:
                chinese = "女士们、先生们，飞机即将着陆。请保持安全带系好，直到飞机完全停稳。停稳后，请您听从客舱乘务员安排，取回随身行李。";
                english = "Ladies and gentlemen, we are about to land. Please keep your seat belt fastened until the aircraft has come to a complete stop. After the aircraft stops, please follow the cabin crew's instructions when retrieving your carry-on baggage.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.GoAround:
                chinese = "女士们、先生们，由于运行原因，飞机正在复飞。请您留在座位上，保持安全带系好，听从客舱乘务员的安排。我们将在管制员许可后重新进近。";
                english = "Ladies and gentlemen, we are going around for operational reasons. Please remain seated with your seat belt fastened and follow the cabin crew's instructions. We will make another approach after receiving clearance from air traffic control.";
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

                chinese = $"女士们、先生们，由于运行原因，本次航班预计延误{delayMinutes}分钟。由此给您带来的不便，我们深表歉意。请您在客舱内耐心等候，并留意客舱乘务员的广播。";
                english = $"Ladies and gentlemen, this flight is expected to be delayed by {delayMinutes} minutes for operational reasons. We apologize for the inconvenience. Please remain in the cabin and pay attention to further announcements from the cabin crew.";
                return CaptainAnnouncementBuildStatus.Ok;

            case CaptainAnnouncementKind.Turbulence:
                chinese = "女士们、先生们，飞机正在经历颠簸。请您立即回到座位，系好安全带，收起小桌板，调直座椅靠背，停止使用洗手间，并听从客舱乘务员的安排。";
                english = "Ladies and gentlemen, we are experiencing turbulence. Please return to your seat immediately, fasten your seat belt, stow your tray table, return your seat back to the upright position, and leave the lavatories. Follow the cabin crew's instructions.";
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

                chinese = $"女士们、先生们，由于运行原因，本次航班将备降{airport}。请您保持安全带系好，留在座位上，听从客舱乘务员的安排。我们将及时通知后续航班信息。";
                english = $"Ladies and gentlemen, this flight will divert to {airport} for operational reasons. Please keep your seat belt fastened, remain seated, and follow the cabin crew's instructions. We will provide further information as soon as possible.";
                return CaptainAnnouncementBuildStatus.Ok;

            default:
                error = "未知的机长广播类型。";
                return CaptainAnnouncementBuildStatus.InvalidInput;
        }
    }
}
