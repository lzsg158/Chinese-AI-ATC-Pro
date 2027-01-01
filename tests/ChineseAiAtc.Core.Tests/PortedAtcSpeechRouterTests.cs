using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedAtcSpeechRouterTests
{
    private readonly AtcSpeechRouter _router = new();

    [TestMethod]
    public void Empty_Clarifies()
    {
        AtcRoutingResult result = _router.Route("   ");
        Assert.AreEqual(AtcRouterMode.Clarify, result.Mode);
        Assert.AreEqual("Say again.", result.Reply);
    }

    [TestMethod]
    public void RequestTaxi_Normalized()
    {
        AtcRoutingResult result = _router.Route("request taxi");
        Assert.AreEqual(AtcRouterMode.Normalized, result.Mode);
        Assert.AreEqual("request_taxi", result.Intent);
        Assert.AreEqual(0.95, result.Confidence, 1e-9);
        Assert.AreEqual("Pilot requests taxi instructions.", result.NormalizedText);
    }

    [TestMethod]
    public void ReadyForPushback_Normalized()
    {
        AtcRoutingResult result = _router.Route("ready for pushback");
        Assert.AreEqual(AtcRouterMode.Normalized, result.Mode);
        Assert.AreEqual("request_pushback", result.Intent);
    }

    [TestMethod]
    public void RequestIfrClearance_Normalized()
    {
        AtcRoutingResult result = _router.Route("request IFR clearance");
        Assert.AreEqual(AtcRouterMode.Normalized, result.Mode);
        Assert.AreEqual("request_ifr_clearance", result.Intent);
    }

    [TestMethod]
    public void WithAtis_ExtractsInformationLetter()
    {
        AtcRoutingResult result = _router.Route("with information A");
        Assert.AreEqual(AtcRouterMode.Normalized, result.Mode);
        Assert.AreEqual("with_atis", result.Intent);
        Assert.IsNotNull(result.Entities);
        Assert.AreEqual("A", result.Entities!.Atis);
    }

    [TestMethod]
    public void Mayday_EscalatesAsComplex()
    {
        AtcRoutingResult result = _router.Route("mayday mayday mayday");
        Assert.AreEqual(AtcRouterMode.Escalate, result.Mode);
        Assert.AreEqual("complex_request", result.Intent);
        Assert.AreEqual("complex_phrase_detected", result.Reason);
        Assert.AreEqual("mayday mayday mayday", result.NormalizedText);
    }

    [TestMethod]
    public void HoldShortReadback_ExtractsRunwayAndHoldShort()
    {
        AtcRoutingResult result = _router.Route("hold short runway 36L");
        Assert.AreEqual(AtcRouterMode.Normalized, result.Mode);
        Assert.AreEqual("readback_ack", result.Intent);
        Assert.AreEqual("36L", result.Entities!.Runway);
        Assert.IsTrue(result.Entities!.HoldShort);
    }

    [TestMethod]
    public void PassingAltitude_CheckInExtractsAltitude()
    {
        AtcRoutingResult result = _router.Route("passing 5000");
        Assert.AreEqual(AtcRouterMode.Normalized, result.Mode);
        Assert.AreEqual("initial_checkin", result.Intent);
        Assert.AreEqual("5000", result.Entities!.Altitude);
    }

    [TestMethod]
    public void Unrecognized_Clarifies()
    {
        AtcRoutingResult result = _router.Route("banana");
        Assert.AreEqual(AtcRouterMode.Clarify, result.Mode);
        Assert.AreEqual("unknown", result.Intent);
        Assert.AreEqual("Transmission unreadable, say again.", result.Reply);
    }
}
