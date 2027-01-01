using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedEnglishPilotIntentTests
{
    private readonly EnglishPilotIntentParser _parser = new();

    [TestMethod]
    public void Empty_IsUnknownAndNeedsClarification()
    {
        EnglishPilotIntentResult result = _parser.Parse("   ");
        Assert.AreEqual(EnglishPilotIntentType.Unknown, result.Type);
        Assert.IsTrue(result.RequiresClarification);
        Assert.AreEqual(0, result.Confidence);
    }

    [TestMethod]
    public void Mayday_IsRecognisedWithTopConfidence()
    {
        EnglishPilotIntentResult result = _parser.Parse("mayday mayday engine fire");
        Assert.AreEqual(EnglishPilotIntentType.Mayday, result.Type);
        Assert.AreEqual(0.99, result.Confidence, 0.001);
    }

    [TestMethod]
    public void GoAround_BeatsApproachLanguage()
    {
        EnglishPilotIntentResult result = _parser.Parse("missed approach, going around");
        Assert.AreEqual(EnglishPilotIntentType.GoAround, result.Type);
    }

    [TestMethod]
    public void ReadyForDeparture_ExtractsRunway()
    {
        EnglishPilotIntentResult result = _parser.Parse("ready for departure runway 36 left");
        Assert.AreEqual(EnglishPilotIntentType.ReadyForDeparture, result.Type);
        Assert.AreEqual("36L", result.Entities.Runway);
    }

    [TestMethod]
    public void RequestTaxi_ExtractsTaxiwaysAndHoldShort()
    {
        EnglishPilotIntentResult result = _parser.Parse("request taxi via alpha bravo hold short runway 18");
        Assert.AreEqual(EnglishPilotIntentType.RequestTaxi, result.Type);
        CollectionAssert.AreEqual(new[] { "A", "B" }, result.Entities.Taxiways.ToArray());
        Assert.IsTrue(result.Entities.MentionsHoldShort);
        Assert.AreEqual("18", result.Entities.HoldShortRunway);
        Assert.IsTrue(result.ReadbackItems.Any(i => i.Type == "HoldShortRunway" && i.NormalizedValue == "18"));
        Assert.IsTrue(result.ReadbackItems.Any(i => i.Type == "TaxiRoute" && i.NormalizedValue == "A,B"));
    }

    [TestMethod]
    public void SquawkReadback_ExtractsSquawkAndAltitude()
    {
        EnglishPilotIntentResult result = _parser.Parse("squawk 4271 maintain 5000 feet");
        Assert.AreEqual(EnglishPilotIntentType.ClearanceReadback, result.Type);
        Assert.AreEqual("4271", result.Entities.Squawk);
        Assert.AreEqual(5000, result.Entities.AltitudeFeet);
        Assert.IsTrue(result.ReadbackItems.Any(i => i.Type == "Squawk" && i.NormalizedValue == "4271"));
        Assert.IsTrue(result.ReadbackItems.Any(i => i.Type == "InitialAltitude" && i.NormalizedValue == "5000"));
    }

    [TestMethod]
    public void LandingReadback_IsNotShadowedByClearance()
    {
        EnglishPilotIntentResult result = _parser.Parse("cleared to land runway 36 left");
        Assert.AreEqual(EnglishPilotIntentType.LandingReadback, result.Type);
        Assert.AreEqual("36L", result.Entities.Runway);
    }

    [TestMethod]
    public void ContactDeparture_ExtractsFrequency()
    {
        EnglishPilotIntentResult result = _parser.Parse("contact departure 125.175");
        Assert.AreEqual(EnglishPilotIntentType.FrequencyReadback, result.Type);
        Assert.AreEqual(125.175m, result.Entities.FrequencyMHz);
        Assert.IsTrue(result.ReadbackItems.Any(i => i.Type == "Frequency" && i.NormalizedValue == "125.175"));
    }

    [TestMethod]
    public void Pushback_ExtractsTailDirection()
    {
        EnglishPilotIntentResult result = _parser.Parse("request pushback tail to the left");
        Assert.AreEqual(EnglishPilotIntentType.RequestPushback, result.Type);
        Assert.AreEqual("tail_left", result.Entities.PushbackDirection);
    }

    [TestMethod]
    public void PendingTaxiReadback_ReclassifiesHoldingShort()
    {
        var pending = new PendingReadbackContext
        {
            ExpectedReadbackType = EnglishPilotIntentType.TaxiReadback,
            ExpectedItemTypes = ["Runway", "TaxiRoute"],
        };
        EnglishPilotIntentResult result = _parser.Parse("holding short runway 18 via alpha", null, pending);
        Assert.AreEqual(EnglishPilotIntentType.TaxiReadback, result.Type);
        Assert.AreEqual(0.95, result.Confidence, 0.001);
        Assert.AreEqual("#18", "#" + result.Entities.HoldShortRunway);
    }

    [TestMethod]
    public void CallsignMatch_RaisesConfidence()
    {
        EnglishPilotIntentResult result = _parser.Parse("cca1234 request pushback", "CCA1234");
        Assert.AreEqual("CCA1234", result.Callsign);
        Assert.AreEqual(1.0, result.Confidence, 0.001);
    }

    [TestMethod]
    public void Direct_ExtractsWaypoint_AndGate()
    {
        EnglishPilotIntentResult direct = _parser.Parse("request direct to BGM");
        Assert.AreEqual(EnglishPilotIntentType.RequestDirect, direct.Type);
        Assert.AreEqual("BGM", direct.Entities.Waypoint);

        EnglishPilotIntentResult stand = _parser.Parse("taxi to gate b12");
        Assert.AreEqual(EnglishPilotIntentType.RequestTaxiToStand, stand.Type);
        Assert.AreEqual("B12", stand.Entities.Stand);
    }

    [TestMethod]
    public void EstablishedOnIls_ExtractsApproachName()
    {
        EnglishPilotIntentResult result = _parser.Parse("established on the ils runway 36");
        Assert.AreEqual(EnglishPilotIntentType.ReportEstablished, result.Type);
        Assert.AreEqual("ILS", result.Entities.ApproachName);
        Assert.AreEqual("36", result.Entities.Runway);
    }
}
