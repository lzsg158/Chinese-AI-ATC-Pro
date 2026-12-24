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
                        "女士们、先生们，欢迎乘坐本次航班。"),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.Chinese,
                        "请按照登机牌座位号就座，并将随身行李妥善放置。")
                };
                english = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.English,
                        "Ladies and gentlemen, welcome aboard this flight."),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.English,
                        "Please take your assigned seat and stow your carry-on baggage safely.")
                };
                break;
            case CabinAnnouncementKind.SafetyBriefing:
                chinese = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.Chinese,
                        "现在由客舱乘务组进行安全广播。"),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.Chinese,
                        "请系好安全带，收起小桌板，调直座椅靠背，并遵守客舱安全规定。")
                };
                english = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.English,
                        "The cabin crew will now present the safety briefing."),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.English,
                        "Please fasten your seat belt, stow your tray table, return your seat back to the upright position, and follow all cabin safety instructions.")
                };
                break;
            case CabinAnnouncementKind.InFlightService:
                chinese = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.Chinese,
                        "飞行途中，我们将为各位提供客舱服务。"),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.Chinese,
                        "请留在座位上并系好安全带，需要帮助时请联系乘务员。")
                };
                english = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.English,
                        "Cabin service will be provided during the flight."),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.English,
                        "Please remain seated with your seat belt fastened and contact a crew member if you need assistance.")
                };
                break;
            case CabinAnnouncementKind.ArrivalPreparation:
                chinese = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.Chinese,
                        "我们即将开始下降，请做好着陆前的准备。"),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.Chinese,
                        "请系好安全带，收起小桌板，调直座椅靠背，并将行李妥善固定。")
                };
                english = new[]
                {
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.Purser,
                        AtcPhraseologyLanguage.English,
                        "We will soon begin our descent. Please prepare for landing."),
                    new CabinAnnouncementTemplate(
                        CabinAnnouncementSpeaker.CabinCrew,
                        AtcPhraseologyLanguage.English,
                        "Please fasten your seat belt, stow your tray table, return your seat back to the upright position, and secure your baggage.")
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
