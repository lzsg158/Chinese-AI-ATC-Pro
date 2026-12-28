using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

internal sealed record CabinAnnouncementTemplate(
    CabinAnnouncementSpeaker Speaker,
    AtcPhraseologyLanguage Language,
    string Text);

/// <summary>
/// Original fictional cabin announcements. They are deliberately short, deterministic and
/// independent of any real-world carrier script. Real TTS voice timbre is configured by
/// the host; this table only selects the Purser or CabinCrew audio role.
/// </summary>
internal static class CabinAnnouncementText
{
    public static bool TryMapPhase(FlightPhase phase, out CabinAnnouncementKind kind)
    {
        switch (phase)
        {
            case FlightPhase.Parked:
                kind = CabinAnnouncementKind.Welcome;
                return true;
            case FlightPhase.Taxi:
                kind = CabinAnnouncementKind.SafetyBriefing;
                return true;
            case FlightPhase.Cruise:
                kind = CabinAnnouncementKind.InFlightService;
                return true;
            case FlightPhase.Descent:
                kind = CabinAnnouncementKind.ArrivalPreparation;
                return true;
            default:
                kind = default;
                return false;
        }
    }

    public static bool TryBuild(
        CabinAnnouncementKind kind,
        CabinAnnouncementLanguage language,
        out IReadOnlyList<CabinAnnouncementTemplate> segments,
        out string error)
    {
        var chinese = Array.Empty<CabinAnnouncementTemplate>();
        var english = Array.Empty<CabinAnnouncementTemplate>();
        switch (kind)
        {
            case CabinAnnouncementKind.Welcome:
                chinese = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.Chinese,
                        "女士们、先生们，欢迎乘坐本次航班。客舱乘务组将竭诚为您服务，祝您旅途愉快。"),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.Chinese,
                        "请您按照登机牌上的座位号就座，将随身行李妥善放置在行李架内，保持客舱通道和应急出口畅通。需要帮助时，请随时联系乘务员。")
                };
                english = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.English,
                        "Ladies and gentlemen, welcome aboard this flight. Our cabin crew looks forward to serving you. We wish you a pleasant journey."),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.English,
                        "Please take your assigned seat, stow your carry-on baggage safely in the overhead bin, and keep the aisle and emergency exits clear. Please contact a crew member if you need assistance.")
                };
                break;
            case CabinAnnouncementKind.SafetyBriefing:
                chinese = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.Chinese,
                        "现在由客舱乘务组为您进行安全广播，请您认真观看并听从乘务员的安全指示。"),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.Chinese,
                        "请系好安全带，收起小桌板，调直座椅靠背，打开遮光板，并确认手机等电子设备处于飞行模式。请勿在客舱内吸烟。")
                };
                english = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.English,
                        "The cabin crew will now present the safety briefing. Please watch carefully and follow the crew's safety instructions."),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.English,
                        "Please fasten your seat belt, stow your tray table, return your seat back to the upright position, open the window shade, and set electronic devices to airplane mode. Smoking is not permitted in the cabin.")
                };
                break;
            case CabinAnnouncementKind.InFlightService:
                chinese = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.Chinese,
                        "飞行途中，我们将为您提供客舱服务。请您留在座位上并系好安全带，如有需要请联系乘务员。"),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.Chinese,
                        "服务期间请妥善保管随身物品，热饮请小心饮用。如遇颠簸，请立即回到座位并系好安全带。")
                };
                english = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.English,
                        "Cabin service will be provided during the flight. Please remain seated with your seat belt fastened and contact the crew if you need assistance."),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.English,
                        "Please keep your personal belongings secure during the service and handle hot drinks with care. If turbulence occurs, please return to your seat and fasten your seat belt immediately.")
                };
                break;
            case CabinAnnouncementKind.ArrivalPreparation:
                chinese = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.Chinese,
                        "我们即将开始下降，请您做好着陆前的准备，客舱乘务员将进行客舱检查。"),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.Chinese,
                        "请回到座位，系好安全带，收起小桌板，调直座椅靠背，打开遮光板，并将行李妥善固定。")
                };
                english = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.English,
                        "We will soon begin our descent. Please prepare for landing. The cabin crew will now check the cabin."),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.English,
                        "Please return to your seat, fasten your seat belt, stow your tray table, return your seat back to the upright position, open the window shade, and secure your baggage.")
                };
                break;
            default:
                segments = Array.Empty<CabinAnnouncementTemplate>();
                error = "未知的客舱广播类型。";
                return false;
        }

        var result = new List<CabinAnnouncementTemplate>(4);
        if (language is CabinAnnouncementLanguage.Chinese or CabinAnnouncementLanguage.Both)
        {
            result.AddRange(chinese);
        }

        if (language is CabinAnnouncementLanguage.English or CabinAnnouncementLanguage.Both)
        {
            result.AddRange(english);
        }

        if (result.Count == 0)
        {
            segments = Array.Empty<CabinAnnouncementTemplate>();
            error = "广播语言无效。";
            return false;
        }

        segments = result;
        error = string.Empty;
        return true;
    }

    public static bool IsSafetyBriefing(CabinAnnouncementKind kind) =>
        kind == CabinAnnouncementKind.SafetyBriefing;
}
