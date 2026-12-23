using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcSessionManagerFlightPhaseTests
{
    private static AtcSession CreateSession(string callsign) =>
        new(new AircraftSnapshot { Callsign = callsign });

    [TestMethod]
    public void TryTransitionFlightPhase_UpdatesOnlyTheAddressedSession()
    {
        var manager = new AtcSessionManager();
        var first = CreateSession("CCA1234");
        var second = CreateSession("CES5678");
        manager.RegisterSession("aircraft-a", first);
        manager.RegisterSession("aircraft-b", second);

        var result = manager.TryTransitionFlightPhase(
            "aircraft-a",
            FlightPhase.Unknown,
            FlightPhase.Parked);

        Assert.AreEqual(FlightPhaseTransitionStatus.Accepted, result.Status);
        Assert.AreEqual(FlightPhase.Parked, first.CurrentFlightPhase);
        Assert.AreEqual(1, first.FlightPhaseHistory.Count);
        Assert.IsTrue(first.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.FlightPhaseChanged
            && item.CurrentFlightPhase == FlightPhase.Parked));
        Assert.AreEqual(FlightPhase.Unknown, second.CurrentFlightPhase);
        Assert.AreEqual(0, second.FlightPhaseHistory.Count);
        Assert.IsFalse(second.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.FlightPhaseChanged));
    }

    [TestMethod]
    public void TryTransitionFlightPhase_RejectsStaleExpectedPhaseWithoutMutation()
    {
        var manager = new AtcSessionManager();
        var session = CreateSession("CCA1234");
        manager.RegisterSession("aircraft-a", session);
        Assert.AreEqual(
            FlightPhaseTransitionStatus.Accepted,
            manager.TryTransitionFlightPhase("aircraft-a", FlightPhase.Unknown, FlightPhase.Parked).Status);

        var stale = manager.TryTransitionFlightPhase(
            "aircraft-a",
            FlightPhase.Unknown,
            FlightPhase.Taxi);

        Assert.AreEqual(FlightPhaseTransitionStatus.StaleState, stale.Status);
        Assert.AreEqual(FlightPhase.Parked, session.CurrentFlightPhase);
        Assert.AreEqual(1, session.FlightPhaseHistory.Count);
    }

    [TestMethod]
    public void TryTransitionFlightPhase_InvalidTransitionDoesNotChangePhase()
    {
        var manager = new AtcSessionManager();
        var session = CreateSession("CCA1234");
        manager.RegisterSession("aircraft-a", session);
        manager.TryTransitionFlightPhase("aircraft-a", FlightPhase.Unknown, FlightPhase.Parked);

        var invalid = manager.TryTransitionFlightPhase(
            "aircraft-a",
            FlightPhase.Parked,
            FlightPhase.Cruise);

        Assert.AreEqual(FlightPhaseTransitionStatus.InvalidTransition, invalid.Status);
        Assert.AreEqual(FlightPhase.Parked, session.CurrentFlightPhase);
        Assert.AreEqual(1, session.FlightPhaseHistory.Count);
    }

    [TestMethod]
    public void TryTransitionFlightPhase_MissingAircraftIsReportedWithoutChanges()
    {
        var manager = new AtcSessionManager();
        var session = CreateSession("CCA1234");
        manager.RegisterSession("aircraft-a", session);

        var missing = manager.TryTransitionFlightPhase(
            "missing-aircraft",
            FlightPhase.Unknown,
            FlightPhase.Parked);

        Assert.AreEqual(FlightPhaseTransitionStatus.AircraftNotFound, missing.Status);
        Assert.AreEqual(FlightPhase.Unknown, session.CurrentFlightPhase);
        Assert.AreEqual(0, session.FlightPhaseHistory.Count);
        StringAssert.Contains(missing.Message, "未找到");
    }

    [TestMethod]
    public void TryTransitionFlightPhase_MissingAircraftMessageFollowsManagerLanguage()
    {
        var manager = new AtcSessionManager();
        manager.SetPhraseologyLanguage(AtcPhraseologyLanguage.English);

        var missing = manager.TryTransitionFlightPhase(
            "missing-aircraft",
            FlightPhase.Unknown,
            FlightPhase.Parked);

        Assert.AreEqual(FlightPhaseTransitionStatus.AircraftNotFound, missing.Status);
        StringAssert.Contains(missing.Message, "not found");
    }
}
