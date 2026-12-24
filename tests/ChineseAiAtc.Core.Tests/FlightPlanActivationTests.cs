using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-12 flight-plan confirmation/activation context. These tests prove explicit
// pilot confirmation, session-callsign binding and identity cleanup only; they
// do not validate navigation identity, radio tuning or controller state changes.
[TestClass]
public sealed class FlightPlanActivationTests
{
    private static SimBriefPlanResult Plan() => new()
    {
        Status = SimBriefPlanStatus.Parsed,
        Callsign = "CCA1234",
        AircraftType = "B738",
        OriginIcao = "ZBAA",
        DestinationIcao = "ZSSS",
        RouteTokens = ["WXI"]
    };

    [TestMethod]
    public void ConfirmedPlanBindsToSessionWithoutChangingControllerState()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Approach);
        var station = session.ActiveStation;

        var result = session.TryActivateFlightPlan(new FlightPlanActivationRequest
        {
            PreviewVersion = 7,
            PilotConfirmed = true,
            Callsign = "CCA1234",
            Plan = Plan()
        });

        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.IsNotNull(session.ActiveFlightPlan);
        Assert.AreEqual(7, session.ActiveFlightPlan!.PreviewVersion);
        Assert.IsFalse(session.ActiveFlightPlan.NavigationIdentityValidated);
        Assert.AreEqual(station, session.ActiveStation);
        StringAssert.Contains(result.Message, "导航身份未验证");
    }

    [TestMethod]
    public void CallsignChangeClearsActivePlanAndSameCallsignKeepsIt()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        Assert.IsTrue(session.TryActivateFlightPlan(new FlightPlanActivationRequest
        {
            PreviewVersion = 3, PilotConfirmed = true, Callsign = "CCA1234", Plan = Plan()
        }).IsAccepted);

        session.UpdateAircraft(new AircraftSnapshot { Callsign = "CCA1234" });
        Assert.IsNotNull(session.ActiveFlightPlan);

        session.UpdateAircraft(new AircraftSnapshot { Callsign = "CCA9999" });
        Assert.IsNull(session.ActiveFlightPlan);
    }
}
