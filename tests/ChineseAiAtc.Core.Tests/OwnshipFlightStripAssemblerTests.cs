using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class OwnshipFlightStripAssemblerTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    private static OwnshipObservation Full(DateTimeOffset at) => new()
    {
        Callsign = "CCA1234",
        Latitude = 39.9,
        Longitude = 116.4,
        AltitudeFeet = 9800,
        GroundSpeedKnots = 420,
        HeadingDegrees = 271,
        FlightPhase = "Cruise",
        ObservedAtUtc = at
    };

    [TestMethod]
    public void NoObservation_StripIsMissingWithAllFieldsListed()
    {
        var strip = new OwnshipFlightStripAssembler().Build(T0);
        Assert.AreEqual(OwnshipStripFreshness.Missing, strip.Freshness);
        Assert.IsNull(strip.Callsign);
        Assert.IsTrue(strip.MissingFields.Contains("callsign"));
        StringAssert.Contains(strip.DisplayText, "--");
    }

    [TestMethod]
    public void FullObservation_AssemblesFreshStrip()
    {
        var assembler = new OwnshipFlightStripAssembler();
        Assert.IsTrue(assembler.TryUpdate(Full(T0)));
        var strip = assembler.Build(T0.AddSeconds(1));
        Assert.AreEqual(OwnshipStripFreshness.Fresh, strip.Freshness);
        Assert.AreEqual("CCA1234", strip.Callsign);
        Assert.AreEqual(0, strip.MissingFields.Count);
        StringAssert.Contains(strip.DisplayText, "CCA1234");
    }

    [TestMethod]
    public void MissingFields_StayMissing_NeverFabricated()
    {
        var assembler = new OwnshipFlightStripAssembler();
        assembler.TryUpdate(new OwnshipObservation
        {
            Callsign = "CCA1234",
            ObservedAtUtc = T0
        });
        var strip = assembler.Build(T0);
        Assert.IsNull(strip.AltitudeFeet);
        Assert.IsNull(strip.HeadingDegrees);
        Assert.IsTrue(strip.MissingFields.Contains("altitude"));
        Assert.IsTrue(strip.MissingFields.Contains("position"));
    }

    [TestMethod]
    public void InvalidValues_AreDroppedAndFlagged()
    {
        var assembler = new OwnshipFlightStripAssembler();
        assembler.TryUpdate(Full(T0) with
        {
            Latitude = 91,
            GroundSpeedKnots = -5,
            HeadingDegrees = double.NaN
        });
        var strip = assembler.Build(T0);
        Assert.IsNull(strip.Latitude);
        Assert.IsNull(strip.GroundSpeedKnots);
        Assert.IsNull(strip.HeadingDegrees);
        Assert.IsTrue(strip.Issues.Count >= 3);
    }

    [TestMethod]
    public void Heading_NormalizesIntoRange()
    {
        var assembler = new OwnshipFlightStripAssembler();
        assembler.TryUpdate(Full(T0) with { HeadingDegrees = 370 });
        Assert.AreEqual(10, assembler.Build(T0).HeadingDegrees);
    }

    [TestMethod]
    public void Updates_AreThrottledAndOutOfOrderRejected()
    {
        var assembler = new OwnshipFlightStripAssembler();
        Assert.IsTrue(assembler.TryUpdate(Full(T0)));
        Assert.IsFalse(assembler.TryUpdate(Full(T0.AddMilliseconds(100))));
        Assert.IsFalse(assembler.TryUpdate(Full(T0.AddSeconds(-1))));
        Assert.IsTrue(assembler.TryUpdate(Full(T0.AddSeconds(1))));
    }

    [TestMethod]
    public void Freshness_DegradesWithAge()
    {
        var assembler = new OwnshipFlightStripAssembler();
        assembler.TryUpdate(Full(T0));
        Assert.AreEqual(OwnshipStripFreshness.Fresh,
            assembler.Build(T0.AddSeconds(3)).Freshness);
        Assert.AreEqual(OwnshipStripFreshness.Aging,
            assembler.Build(T0.AddSeconds(10)).Freshness);
        Assert.AreEqual(OwnshipStripFreshness.Stale,
            assembler.Build(T0.AddSeconds(60)).Freshness);
    }
}
