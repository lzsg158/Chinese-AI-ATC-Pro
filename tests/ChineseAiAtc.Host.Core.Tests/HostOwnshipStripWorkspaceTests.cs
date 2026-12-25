using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostOwnshipStripWorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 0, 0, 0, TimeSpan.Zero);

    private static string Telemetry(
        double altitude = 12000,
        double heading = 90,
        bool onGround = false) =>
        "{\"lat\":39.9,\"lon\":116.4,\"altitudeFt\":" +
        altitude.ToString(System.Globalization.CultureInfo.InvariantCulture) +
        ",\"groundSpeedKt\":250,\"verticalFpm\":0,\"headingDeg\":" +
        heading.ToString(System.Globalization.CultureInfo.InvariantCulture) +
        ",\"aglFt\":3000,\"onGround\":" + (onGround ? "true" : "false") + "}";

    [TestMethod]
    public void Observe_ValidTelemetry_BuildsFreshStrip()
    {
        var workspace = new HostOwnshipStripWorkspace();

        var accepted = workspace.Observe(
            Telemetry(), "CCA1234", "巡航", Now, out var strip);

        Assert.IsTrue(accepted);
        Assert.AreEqual(OwnshipStripFreshness.Fresh, strip.Freshness);
        Assert.AreEqual("CCA1234", strip.Callsign);
        Assert.AreEqual(12000, strip.AltitudeFeet);
        Assert.AreEqual(250, strip.GroundSpeedKnots);
        Assert.AreEqual(90, strip.HeadingDegrees);
        Assert.AreEqual("巡航", strip.FlightPhase);
        Assert.AreEqual(0, strip.MissingFields.Count);
        Assert.AreEqual(0, strip.Issues.Count);
        StringAssert.Contains(strip.DisplayText, "CCA1234");
    }

    [TestMethod]
    public void Observe_InvalidTelemetry_KeepsPreviousStripAndAgesIt()
    {
        var workspace = new HostOwnshipStripWorkspace();
        Assert.IsTrue(workspace.Observe(Telemetry(), "CCA1234", "巡航", Now, out _));

        var accepted = workspace.Observe("{\"lat\":100}", "CCA1234", "巡航", Now.AddSeconds(1), out var strip);

        Assert.IsFalse(accepted);
        Assert.AreEqual("CCA1234", strip.Callsign);
        Assert.AreEqual(OwnshipStripFreshness.Fresh, strip.Freshness);
        Assert.AreEqual(OwnshipStripFreshness.Aging,
            workspace.Build(Now.AddSeconds(10)).Freshness);
        Assert.AreEqual(OwnshipStripFreshness.Stale,
            workspace.Build(Now.AddSeconds(16)).Freshness);
    }

    [TestMethod]
    public void Observe_MissingCallsign_StaysMissingAndThrottlesRapidUpdates()
    {
        var workspace = new HostOwnshipStripWorkspace();

        Assert.IsTrue(workspace.Observe(Telemetry(), null, null, Now, out var strip));
        Assert.IsNull(strip.Callsign);
        CollectionAssert.Contains(strip.MissingFields.ToList(), "callsign");
        CollectionAssert.Contains(strip.MissingFields.ToList(), "flightPhase");

        Assert.IsFalse(workspace.Observe(
            Telemetry(altitude: 13000), "CCA1234", "巡航",
            Now.AddMilliseconds(100), out var throttled));
        Assert.IsNull(throttled.Callsign);
        Assert.AreEqual(12000, throttled.AltitudeFeet);

        Assert.IsTrue(workspace.Observe(
            Telemetry(altitude: 13000), "CCA1234", "巡航",
            Now.AddSeconds(1), out var updated));
        Assert.AreEqual("CCA1234", updated.Callsign);
        Assert.AreEqual(13000, updated.AltitudeFeet);
        Assert.AreEqual("巡航", updated.FlightPhase);
    }

    [TestMethod]
    public void Clear_ReturnsStripToMissing()
    {
        var workspace = new HostOwnshipStripWorkspace();
        Assert.IsTrue(workspace.Observe(Telemetry(), "CCA1234", "巡航", Now, out _));

        workspace.Clear();
        var strip = workspace.Build(Now);

        Assert.AreEqual(OwnshipStripFreshness.Missing, strip.Freshness);
        Assert.IsNull(strip.Callsign);
        Assert.AreEqual(6, strip.MissingFields.Count);
    }
}
