using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// R01.01 closure: Chinese by default, configurable English for all
// call-related session output; switching never rewrites history and
// English safety text never implies a clearance was issued.
[TestClass]
public sealed class AtcLanguageClosureTests
{
    private static bool HasChinese(string? text) =>
        text is not null && text.Any(c => c is >= '\u4e00' and <= '\u9fff');

    private static AtcSession EnglishSession() => new(
        new AircraftSnapshot { Callsign = "CCA1234" },
        phraseologyLanguage: AtcPhraseologyLanguage.English);

    private static FrequencyAssignment TowerFrequency() => new()
    {
        FrequencyMHz = 118.025m,
        SpacingKHz = 25m,
        Enabled = true,
        RadioUnit = RadioUnit.COM1
    };

    private static AtcSession SessionAtTakeoff(AtcPhraseologyLanguage language)
    {
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = "CCA1234" },
            phraseologyLanguage: language);
        session.SetActiveStation(AtcStation.Ground);
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi);
        session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff);
        return session;
    }

    [TestMethod]
    public void EnglishCheckIn_EverySeatHasEnglishGuidanceNoChinese()
    {
        var engine = new AtcResponseEngine();
        foreach (var station in Enum.GetValues<AtcStation>()
                     .Where(s => s != AtcStation.Unknown))
        {
            var response = engine.Generate(new AtcRequest
            {
                Callsign = "CCA1234",
                Station = station,
                Intent = AtcIntent.CheckIn,
                Confidence = 0.9
            }, language: AtcPhraseologyLanguage.English);
            Assert.IsFalse(HasChinese(response.Text), station.ToString());
            Assert.IsTrue(response.Text.Length > 60, station.ToString());
        }
    }

    [TestMethod]
    public void EnglishResponses_EveryIntentNoChineseAndNoClearanceImplied()
    {
        var engine = new AtcResponseEngine();
        foreach (var intent in Enum.GetValues<AtcIntent>())
        {
            var response = engine.Generate(new AtcRequest
            {
                Callsign = "CCA1234",
                Station = AtcStation.Tower,
                Intent = intent,
                ReportedAltitudeFeet = 3000,
                ReportedSpeedKnots = 180,
                ReportedHeadingDegrees = 270,
                Confidence = 0.9
            }, language: AtcPhraseologyLanguage.English);
            Assert.IsFalse(HasChinese(response.Text), intent.ToString());
            Assert.IsFalse(HasChinese(response.SafetyNote), intent.ToString());
            Assert.IsFalse(response.Text.Contains("cleared", StringComparison.OrdinalIgnoreCase)
                && !response.Text.Contains("not", StringComparison.OrdinalIgnoreCase),
                intent.ToString());
        }
    }

    [TestMethod]
    public void EnglishHandoff_BeginConfirmCancelMessagesEnglish()
    {
        var session = SessionAtTakeoff(AtcPhraseologyLanguage.English);
        var begin = session.TryBeginControllerHandoff(
            AtcStation.Tower, TowerFrequency());
        Assert.AreEqual(
            ControllerHandoffStatus.PendingRadioVerification, begin.Status);
        Assert.IsFalse(HasChinese(begin.Message));
        StringAssert.Contains(begin.Message, "Pending handoff to Tower");

        var wrongUnit = session.TryConfirmControllerHandoff(AtcStation.Tower,
            new RadioState
            {
                RadioUnit = RadioUnit.COM2,
                IsAvailable = true,
                ActiveFrequencyMHz = 118.025m,
                ObservedAt = DateTimeOffset.UtcNow
            });
        Assert.IsFalse(HasChinese(wrongUnit.Message));

        var cancel = session.CancelControllerHandoff();
        Assert.AreEqual(
            ControllerHandoffStatus.CancelledByOperator, cancel.Status);
        Assert.AreEqual("Handoff cancelled by the operator.", cancel.Message);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }

    [TestMethod]
    public void EnglishHandoff_ConfirmSuccessAndRejectionsEnglish()
    {
        var session = SessionAtTakeoff(AtcPhraseologyLanguage.English);
        var wrongTarget = session.TryBeginControllerHandoff(
            AtcStation.Approach, TowerFrequency());
        Assert.IsFalse(HasChinese(wrongTarget.Message));

        session.TryBeginControllerHandoff(AtcStation.Tower, TowerFrequency());
        var confirmed = session.TryConfirmControllerHandoff(AtcStation.Tower,
            new RadioState
            {
                RadioUnit = RadioUnit.COM1,
                IsAvailable = true,
                ActiveFrequencyMHz = 118.025m,
                ObservedAt = DateTimeOffset.UtcNow
            });
        Assert.AreEqual(ControllerHandoffStatus.Completed, confirmed.Status);
        Assert.IsFalse(HasChinese(confirmed.Message));
        StringAssert.Contains(confirmed.Message, "Verified COM1");
        Assert.IsTrue(session.EventJournal.All(e => !HasChinese(e.Text)));
    }

    [TestMethod]
    public void ChineseHandoff_MessagesUnchanged()
    {
        var session = SessionAtTakeoff(AtcPhraseologyLanguage.Chinese);
        var begin = session.TryBeginControllerHandoff(
            AtcStation.Tower, TowerFrequency());
        StringAssert.Contains(begin.Message, "已建立至 Tower 的待交接请求");
        var cancel = session.CancelControllerHandoff();
        Assert.AreEqual("操作员取消交接。", cancel.Message);
    }

    [TestMethod]
    public void EnglishPhaseTransition_MessagesEnglish()
    {
        var session = EnglishSession();
        var ok = session.TryTransitionFlightPhase(
            FlightPhase.Unknown, FlightPhase.Parked);
        Assert.IsFalse(HasChinese(ok.Message));
        var stale = session.TryTransitionFlightPhase(
            FlightPhase.Unknown, FlightPhase.Taxi);
        Assert.IsFalse(HasChinese(stale.Message));
        var invalid = session.TryTransitionFlightPhase(
            FlightPhase.Parked, FlightPhase.Cruise);
        Assert.IsFalse(HasChinese(invalid.Message));
    }

    [TestMethod]
    public void SwitchLanguage_HistoryAndEventsNotRewritten()
    {
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Tower);
        var chinese = session.ProcessPilotMessage("CCA1234 塔台你好");
        var historyBefore = session.History.Select(h => h.Text).ToArray();
        var eventsBefore = session.EventJournal.Select(e => e.Text).ToArray();

        session.SetPhraseologyLanguage(AtcPhraseologyLanguage.English);
        var english = session.ProcessPilotMessage("CCA1234 tower hello");

        Assert.IsTrue(HasChinese(chinese.Text));
        Assert.IsFalse(HasChinese(english.Text));
        CollectionAssert.AreEqual(historyBefore,
            session.History.Take(historyBefore.Length).Select(h => h.Text).ToArray());
        CollectionAssert.AreEqual(eventsBefore,
            session.EventJournal.Take(eventsBefore.Length).Select(e => e.Text).ToArray());
    }

    [TestMethod]
    public void EnglishManager_RoutingAndRegistrationDiagnosticsEnglish()
    {
        var manager = new AtcSessionManager();
        manager.SetPhraseologyLanguage(AtcPhraseologyLanguage.English);
        var session = EnglishSession();
        var registered = manager.RegisterSession("ac-1", session);
        Assert.IsFalse(HasChinese(registered.Message));
        var duplicate = manager.RegisterSession("ac-1", EnglishSession());
        Assert.IsFalse(HasChinese(duplicate.Message));

        var notFound = manager.ProcessPilotMessage("missing", "CCA1234 hello");
        Assert.IsFalse(HasChinese(notFound.Message));
        var noCallsign = manager.ProcessPilotMessageByCallsign("hello there");
        Assert.IsFalse(HasChinese(noCallsign.Message));
    }

    [TestMethod]
    public void ChineseManager_DefaultDiagnosticsUnchanged()
    {
        var manager = new AtcSessionManager();
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, manager.PhraseologyLanguage);
        var registered = manager.RegisterSession("ac-1", new AtcSession());
        Assert.AreEqual("航空器会话已注册。", registered.Message);
    }

    [TestMethod]
    public async Task EnglishClearanceReview_EventsEnglishAndNoClearanceIssued()
    {
        var session = EnglishSession();
        session.SetActiveStation(AtcStation.Tower);
        var result = await session.ReviewOperationalClearanceAsync(
            new OperationalClearanceProposal
            {
                SessionId = session.SessionId,
                Callsign = "CCA1234",
                AirportId = "CN-APT-0001",
                Intent = AtcIntent.RequestTakeoff,
                RequestedByStation = AtcStation.Tower,
                Runway = "36L"
            },
            "CN-APT-0001");

        Assert.IsFalse(result.CanPresentForControllerReview);
        var texts = session.EventJournal.Select(e => e.Text).ToArray();
        Assert.IsTrue(texts.All(t => !HasChinese(t)));
        Assert.IsTrue(texts.Any(t => t is not null
            && t.Contains("no clearance", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void EnglishReadbackDispatchAndCorrection_NoChinese()
    {
        var session = EnglishSession();
        session.SetActiveStation(AtcStation.Tower);
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Id = "ins-1",
            Callsign = "CCA1234",
            Runway = "36L",
            AltitudeFeet = 3000,
            HeadingDegrees = 270,
            SpeedKnots = 180
        });
        Assert.IsNotNull(session.LastReadbackDispatch);
        Assert.IsFalse(HasChinese(session.LastReadbackDispatch!.Text));
        Assert.IsFalse(HasChinese(session.LastReadbackDispatch.Message));

        var verification = session.VerifyReadback("CCA1234 runway 36R");
        Assert.AreNotEqual(ReadbackStatus.Correct, verification.Status);
        Assert.IsNotNull(session.LastReadbackCorrection);
        Assert.IsFalse(HasChinese(session.LastReadbackCorrection!.Text));
        Assert.AreEqual(AtcPhraseologyLanguage.English,
            session.LastReadbackCorrection.Language);
    }
}
