using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CenterSectorLocatorTests
{
    private static CenterSector MakeSector(string id, double minLat, double maxLat, double minLon, double maxLon,
        double floorM, double ceilingM, double frequency)
    {
        return new CenterSector
        {
            Id = id,
            UnitId = "U-" + id,
            DisplayName = "区调 " + id,
            FloorM = floorM,
            CeilingM = ceilingM,
            FrequencyMHz = frequency,
            Rings = new[]
            {
                new[]
                {
                    new CenterGeoPoint { Latitude = minLat, Longitude = minLon },
                    new CenterGeoPoint { Latitude = minLat, Longitude = maxLon },
                    new CenterGeoPoint { Latitude = maxLat, Longitude = maxLon },
                    new CenterGeoPoint { Latitude = maxLat, Longitude = minLon }
                }
            }
        };
    }

    [TestMethod]
    public void OverlapPicksSmallestAndHonoursAltitudeBand()
    {
        var big = MakeSector("BIG", 0, 10, 0, 10, 0, 10000, 125.100);
        var small = MakeSector("SMALL", 2, 4, 2, 4, 0, 5000, 125.200);
        var locator = new CenterSectorLocator(new[] { big, small });

        Assert.AreEqual("SMALL", locator.Locate(3, 3, 3000)?.Id);
        Assert.AreEqual("BIG", locator.Locate(6, 6, 3000)?.Id);
        Assert.AreEqual("BIG", locator.Locate(3, 3, 6000)?.Id, "小扇区高度带不含 6000 米");
        Assert.IsNull(locator.Locate(30, 30, 3000));
    }

    [TestMethod]
    public void ValidatorReportsInvalidSectors()
    {
        var good = MakeSector("OK", 0, 1, 0, 1, 0, 1000, 118.500);
        var duplicate = MakeSector("OK", 0, 1, 0, 1, 0, 1000, 118.500);
        var badBand = MakeSector("BAD-BAND", 0, 1, 0, 1, 5000, 4000, 118.500);
        var badRing = new CenterSector
        {
            Id = "BAD-RING",
            FrequencyMHz = 200.0,
            FloorM = 0,
            CeilingM = 1000,
            Rings = new[] { new[] { new CenterGeoPoint { Latitude = 0, Longitude = 0 }, new CenterGeoPoint { Latitude = 1, Longitude = 1 } } }
        };

        var findings = CenterAirspaceValidator.Validate(new[] { good, duplicate, badBand, badRing });
        var codes = findings.Select(f => f.Code).ToList();
        CollectionAssert.Contains(codes, "CENTER_ID_DUPLICATE");
        CollectionAssert.Contains(codes, "CENTER_BAND_INVALID");
        CollectionAssert.Contains(codes, "CENTER_RING_INVALID");
        CollectionAssert.Contains(codes, "CENTER_FREQUENCY_INVALID");
    }

    [TestMethod]
    public void CenterPhaseGateEntersAndExits()
    {
        var enter = CenterPhaseGate.Evaluate(20000, 0, 35000);
        Assert.IsTrue(enter.ShouldContactCenter);
        Assert.IsFalse(enter.ShouldExitCenter);

        var exit = CenterPhaseGate.Evaluate(20000, -400, 35000);
        Assert.IsFalse(exit.ShouldContactCenter);
        Assert.IsTrue(exit.ShouldExitCenter);

        var hold = CenterPhaseGate.Evaluate(10000, 0, 35000);
        Assert.IsFalse(hold.ShouldContactCenter);
        Assert.IsFalse(hold.ShouldExitCenter);
    }
}

[TestClass]
public sealed class CallsignMatcherTests
{
    [TestMethod]
    public void DistinguishesCorrectNearMissAndDifferent()
    {
        Assert.AreEqual(CallsignMatchOutcome.Correct, CallsignMatcher.Compare("CCA1234", "CCA1234"));
        Assert.AreEqual(CallsignMatchOutcome.NearMiss, CallsignMatcher.Compare("CCA123", "CCA1234"));
        Assert.AreEqual(CallsignMatchOutcome.Different, CallsignMatcher.Compare("CBA1234", "CCA1234"));
        Assert.AreEqual(CallsignMatchOutcome.Different, CallsignMatcher.Compare("CCA1243", "CCA1234"));
        Assert.AreEqual(CallsignMatchOutcome.Missing, CallsignMatcher.Compare(null, "CCA1234"));
    }

    [TestMethod]
    public void ConfirmModeAsksPilotToConfirmNearMiss()
    {
        var instruction = new ReadbackInstruction { Callsign = "CCA1234", Runway = "36L" };
        var evaluator = new ReadbackEvaluator();
        var result = evaluator.Evaluate(instruction, "CCA123 跑道36L", ReadbackStrictness.Confirm);

        Assert.IsTrue(result.NeedsConfirmation);
        Assert.AreEqual(ReadbackStatus.Incomplete, result.Status);
        StringAssert.Contains(result.CorrectionText, "请确认");
    }
}

[TestClass]
public sealed class TaxiSurfaceAdvisorTests
{
    private static readonly TaxiGraphNode[] Nodes =
    {
        new() { Id = "G1", Latitude = 0, Longitude = 0, Usage = "stand", StandName = "B12" },
        new() { Id = "N2", Latitude = 0, Longitude = 0.01 },
        new() { Id = "H1", Latitude = 0, Longitude = 0.02, Usage = "holding" }
    };

    private static readonly TaxiGraphEdgeInput[] Edges =
    {
        new() { From = "G1", To = "N2", Name = "A", Kind = "taxiway" },
        new() { From = "N2", To = "H1", Name = "B", Kind = "taxiway" }
    };

    private static TaxiRouteResult Route() => new()
    {
        Path = new[] { "G1", "N2", "H1" },
        Taxiways = new[] { "A", "B" }
    };

    [TestMethod]
    public void LocatesStandAndRouteProgress()
    {
        var atStand = TaxiSurfaceAdvisor.Locate(Nodes, Edges, 0, 0);
        Assert.IsTrue(atStand.Found);
        Assert.AreEqual("B12", atStand.StandName);

        var atJunction = TaxiSurfaceAdvisor.Analyze(Nodes, Edges, Route(), 0, 0.01);
        Assert.IsTrue(atJunction.Found);
        Assert.IsTrue(atJunction.IsOnRoute);
        Assert.AreEqual("B", atJunction.NextTaxiway);
        Assert.IsNotNull(atJunction.NextTurn);
    }

    [TestMethod]
    public void DetectsDestinationAndHoldShort()
    {
        var atHold = TaxiSurfaceAdvisor.Analyze(Nodes, Edges, Route(), 0, 0.02);
        Assert.IsTrue(atHold.IsAtDestination);
        Assert.IsTrue(atHold.IsApproachingHoldShort);

        var offRoute = TaxiSurfaceAdvisor.Analyze(Nodes, Edges, Route(), 0.05, 0.01);
        Assert.IsFalse(offRoute.IsOnRoute);
    }
}

[TestClass]
public sealed class PortedSecurityUtilityTests
{
    [TestMethod]
    public void EndpointPolicyAcceptsOnlyOfficialRoot()
    {
        Assert.IsTrue(ProviderEndpointPolicy.IsAllowedOpenAI("https://api.openai.com/v1"));
        Assert.IsFalse(ProviderEndpointPolicy.IsAllowedOpenAI("http://api.openai.com/v1"));
        Assert.IsFalse(ProviderEndpointPolicy.IsAllowedOpenAI("https://api.openai.com/v1/chat/completions"));
        Assert.IsFalse(ProviderEndpointPolicy.IsAllowedOpenAI("https://evil.example.com/v1"));
        Assert.IsFalse(ProviderEndpointPolicy.IsAllowedOpenAI("https://user:pass@api.openai.com/v1"));
    }

    [TestMethod]
    public void RedactsHeadersFieldsAndKeyPrefixes()
    {
        string input = "Authorization: Bearer sk-abcdefghijklmnop1234 and api_key=\"secretvalue\"";
        string output = SensitiveDataRedactor.Redact(input);

        StringAssert.Contains(output, "[REDACTED]");
        Assert.IsFalse(output.Contains("sk-abcdefghijklmnop1234"));
        Assert.IsFalse(output.Contains("secretvalue"));
    }
}
