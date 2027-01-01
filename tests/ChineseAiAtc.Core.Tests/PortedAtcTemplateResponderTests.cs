using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedAtcTemplateResponderTests
{
    private static AtcTemplateResponder Make() => new(
        preferredRunway: _ => "36L",
        frequencyFor: (_, role) => role == "Tower" ? "118.100" : null);

    [TestMethod]
    public void SayAgain_EchoesCallsign()
    {
        string? reply = Make().Respond("say_again", new AtcTemplateContext { Callsign = "CCA1234", Role = "Tower" });
        Assert.AreEqual("CCA1234, say again.", reply);
    }

    [TestMethod]
    public void WithAtis_ClearanceIncludesInformationLetter()
    {
        string? reply = Make().Respond("with_atis",
            new AtcTemplateContext { Callsign = "CCA1234", Role = "Clearance Delivery" },
            new AtcRouterEntities { Atis = "A" });
        Assert.AreEqual("CCA1234, information A received, clearance on request.", reply);
    }

    [TestMethod]
    public void Clearance_IncludesSidRunwayAndDeterministicSquawk()
    {
        var responder = Make();
        string? reply = responder.Respond("request_ifr_clearance",
            new AtcTemplateContext
            {
                Callsign = "CCA1234", Role = "Clearance",
                Destination = "ZSHA", Route = "RENOB1A RENOB A461 BGM", CurrentAirport = "zbaa"
            });
        string squawk = AtcTemplateResponder.SquawkForCallsign("CCA1234");
        Assert.AreEqual(4, squawk.Length);
        Assert.IsTrue(squawk.All(c => c is >= '0' and <= '7'));
        Assert.AreEqual("CCA1234, cleared to ZSHA via RENOB1A, runway 36L, squawk " + squawk + ".", reply);
    }

    [TestMethod]
    public void Taxi_UsesGroundRoute()
    {
        string? reply = Make().Respond("request_taxi",
            new AtcTemplateContext
            {
                Callsign = "CCA1234", Role = "Ground", CurrentAirport = "ZBAA",
                GroundTaxiways = new[] { "A", "B12" }
            });
        Assert.AreEqual("CCA1234, taxi to runway 36L via A, B12, hold short runway 36L.", reply);
    }

    [TestMethod]
    public void ReadyDeparture_GroundContactsTowerFrequency()
    {
        string? reply = Make().Respond("ready_departure",
            new AtcTemplateContext { Callsign = "CCA1234", Role = "Ground", CurrentAirport = "ZBAA" });
        Assert.AreEqual("CCA1234, contact tower on 118.100.", reply);
    }

    [TestMethod]
    public void Climb_UsesCruiseAltitude()
    {
        string? reply = Make().Respond("request_climb",
            new AtcTemplateContext { Callsign = "CCA1234", Role = "Center", CruiseAltitudeFeet = 29000 });
        Assert.AreEqual("CCA1234, climb and maintain 29000.", reply);
    }

    [TestMethod]
    public void InitialCheckIn_TowerUsesRunwayEntity()
    {
        string? reply = Make().Respond("initial_checkin",
            new AtcTemplateContext { Callsign = "CCA1234", Role = "Tower", CurrentAirport = "ZBAA" },
            new AtcRouterEntities { Runway = "18R" });
        Assert.AreEqual("CCA1234, continue approach runway 18R.", reply);
    }

    [TestMethod]
    public void ReadbackAck_ReturnsEmpty_UnknownReturnsNull()
    {
        var responder = Make();
        Assert.AreEqual(string.Empty, responder.Respond("readback_ack",
            new AtcTemplateContext { Callsign = "CCA1234", Role = "Tower" }));
        Assert.IsNull(responder.Respond("something_else",
            new AtcTemplateContext { Callsign = "CCA1234", Role = "Tower" }));
    }
}
