using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AnnouncementContentTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 28, 0, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void CaptainAnnouncementsAreLongFormAndKeepSafetyInformation()
    {
        foreach (CaptainAnnouncementKind kind in Enum.GetValues(typeof(CaptainAnnouncementKind)))
        {
            var input = kind switch
            {
                CaptainAnnouncementKind.Delay => new CaptainAnnouncementInput
                {
                    Source = CaptainAnnouncementInputSource.PilotOrOperator,
                    DelayMinutes = 45
                },
                CaptainAnnouncementKind.Turbulence => new CaptainAnnouncementInput
                {
                    Source = CaptainAnnouncementInputSource.VerifiedState
                },
                CaptainAnnouncementKind.Diversion => new CaptainAnnouncementInput
                {
                    Source = CaptainAnnouncementInputSource.PilotOrOperator,
                    DiversionAirport = "济南遥墙国际机场"
                },
                _ => null
            };

            var status = CaptainAnnouncementText.TryBuild(kind, input, Now,
                out var chinese, out var english, out var error);

            Assert.AreEqual(CaptainAnnouncementBuildStatus.Ok, status, $"{kind}: {error}");
            Assert.IsTrue(chinese.Length >= 50, $"{kind} 中文广播文本过短。");
            Assert.IsTrue(english.Length >= 100, $"{kind} 英文广播文本过短。");
        }

        CaptainAnnouncementText.TryBuild(CaptainAnnouncementKind.Boarding, null, Now,
            out var boardingZh, out var boardingEn, out _);
        StringAssert.Contains(boardingZh, "欢迎登机");
        StringAssert.Contains(boardingEn, "welcome aboard");

        CaptainAnnouncementText.TryBuild(CaptainAnnouncementKind.Turbulence,
            new CaptainAnnouncementInput { Source = CaptainAnnouncementInputSource.VerifiedState },
            Now, out var turbulenceZh, out var turbulenceEn, out _);
        StringAssert.Contains(turbulenceZh, "颠簸");
        StringAssert.Contains(turbulenceEn, "turbulence");

        CaptainAnnouncementText.TryBuild(CaptainAnnouncementKind.Landing, null, Now,
            out var landingZh, out var landingEn, out _);
        StringAssert.Contains(landingZh, "完全停稳");
        StringAssert.Contains(landingEn, "complete stop");

        CaptainAnnouncementText.TryBuild(CaptainAnnouncementKind.Diversion,
            new CaptainAnnouncementInput
            {
                Source = CaptainAnnouncementInputSource.PilotOrOperator,
                DiversionAirport = "济南遥墙国际机场"
            }, Now, out var diversionZh, out var diversionEn, out _);
        StringAssert.Contains(diversionZh, "备降济南遥墙国际机场");
        StringAssert.Contains(diversionEn, "divert to 济南遥墙国际机场");
    }

    [TestMethod]
    public void CabinAnnouncementsKeepPurserAndCrewRolesWithSubstantiveCopy()
    {
        foreach (CabinAnnouncementKind kind in Enum.GetValues(typeof(CabinAnnouncementKind)))
        {
            Assert.IsTrue(CabinAnnouncementText.TryBuild(
                kind, CabinAnnouncementLanguage.Both, out var segments, out var error), error);
            Assert.AreEqual(4, segments.Count, $"{kind} 双语广播应为四段。");
            Assert.AreEqual(CabinAnnouncementSpeaker.Purser, segments[0].Speaker);
            Assert.AreEqual(CabinAnnouncementSpeaker.CabinCrew, segments[1].Speaker);
            Assert.AreEqual(CabinAnnouncementSpeaker.Purser, segments[2].Speaker);
            Assert.AreEqual(CabinAnnouncementSpeaker.CabinCrew, segments[3].Speaker);
            Assert.AreEqual(AtcPhraseologyLanguage.Chinese, segments[0].Language);
            Assert.AreEqual(AtcPhraseologyLanguage.Chinese, segments[1].Language);
            Assert.AreEqual(AtcPhraseologyLanguage.English, segments[2].Language);
            Assert.AreEqual(AtcPhraseologyLanguage.English, segments[3].Language);

            foreach (var segment in segments)
                Assert.IsTrue(segment.Text.Length >= 30, $"{kind} {segment.Speaker} 广播过短。");
        }
    }

    [TestMethod]
    public void MealAnnouncementsStaySubstantiveAndSafetyAware()
    {
        StringAssert.Contains(MealServiceText.Start(AtcPhraseologyLanguage.Chinese), "送餐");
        StringAssert.Contains(MealServiceText.Content(MealServiceContent.Meal, AtcPhraseologyLanguage.Chinese), "正餐");
        StringAssert.Contains(MealServiceText.Pause(MealServicePauseReason.Turbulence,
            AtcPhraseologyLanguage.Chinese), "颠簸");
        StringAssert.Contains(MealServiceText.Pause(MealServicePauseReason.Turbulence,
            AtcPhraseologyLanguage.English), "turbulence");
        StringAssert.Contains(MealServiceText.Resume(AtcPhraseologyLanguage.Chinese), "恢复");
        StringAssert.Contains(MealServiceText.End(AtcPhraseologyLanguage.English), "ended");
        Assert.IsTrue(MealServiceText.Start(AtcPhraseologyLanguage.Chinese).Length >= 20);
        Assert.IsTrue(MealServiceText.Pause(MealServicePauseReason.Safety,
            AtcPhraseologyLanguage.English).Length >= 40);
    }
}
