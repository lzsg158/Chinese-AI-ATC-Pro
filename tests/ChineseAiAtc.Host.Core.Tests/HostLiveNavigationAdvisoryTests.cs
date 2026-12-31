using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostLiveNavigationAdvisoryTests
{
    private static string[] Facility(string ident) =>
    [
        """{"type":"connection","status":"connected"}""",
        $$"""{"type":"facility","kind":"airport","icao":"{{ident}}","reportedIcao":"{{ident}}","lat":31,"lon":121,"region":"ZZ","runways":1,"approaches":1}""",
        $$"""{"type":"facility","kind":"runway","icao":"{{ident}}","index":0,"primaryNumber":18,"primaryDesignator":1,"secondaryNumber":36,"secondaryDesignator":2}""",
        $$"""{"type":"facility","kind":"approach","icao":"{{ident}}","index":0,"approachType":4,"runwayNumber":18,"runwayDesignator":1}""",
        $$"""{"type":"facilityResult","icao":"{{ident}}","region":"ZZ","status":"complete"}"""
    ];

    [TestMethod]
    public void ReportsMatchingRunwayApproachAndDoesNotReplaceMissingRunway()
    {
        var result = HostLiveAirportNavigationReader.Parse(Facility("ZSSS"), "ZSSS");
        Assert.IsTrue(result.Available);
        CollectionAssert.AreEqual(new[] { "18L", "36R" }, result.Runways.ToArray());
        CollectionAssert.AreEqual(new[] { "18L" }, result.ApproachRunways.ToArray());
        StringAssert.Contains(result.Describe("18L", true), "进近摘要");
        StringAssert.Contains(result.Describe("09", false), "不自动猜测替换");
        Assert.IsFalse(HostLiveAirportNavigationReader.Parse(Facility("ZSSS"), "ZSPD").Available);
        Assert.IsFalse(HostLiveAirportNavigationReader.Parse(Facility("ZSSS")[..^1], "ZSSS").Available);
        var missing = Facility("ZSSS").Where((_, i) => i != 3).ToArray();
        Assert.IsFalse(HostLiveAirportNavigationReader.Parse(missing, "ZSSS").Available);
    }

    [TestMethod]
    public async Task QueriesOnlyPlannedAirportsAndDisclosesUnknownFmsCycle()
    {
        var requested = new List<string>();
        var reader = new HostLiveAirportNavigationReader((_, args, _) =>
        {
            Assert.AreEqual("--airport-facility", args[0]);
            requested.Add(args[1]);
            return Task.FromResult<IReadOnlyList<string>>(Facility(args[1]));
        });
        var output = await reader.CheckAsync("test", new SimBriefPlanResult
        {
            OriginIcao = "ZSSS", DestinationIcao = "ZSPD", AiracCycle = "2410",
            PlannedDepartureRunway = "18L", PlannedArrivalRunway = "09"
        }, CancellationToken.None);
        CollectionAssert.AreEqual(new[] { "ZSSS", "ZSPD" }, requested);
        StringAssert.Contains(output.Message, "2410");
        StringAssert.Contains(output.Message, "MSFS/FMS 导航周期未取得");
        StringAssert.Contains(output.Message, "计划跑道 09 不在");
        Assert.IsFalse(output.RetryNeeded);
    }

    [TestMethod]
    public void NoticesDeduplicateAndDoNotInterruptReadback()
    {
        var tracker = new HostTodAdvisoryTracker();
        var process = Guid.NewGuid();
        var plan = new ActiveFlightPlan { PreviewVersion = 1, RouteSyntaxValid = true,
            Plan = new() { Status = SimBriefPlanStatus.Parsed, Navlog =
                [Fix("A", 0), Fix("TOD", 2), Fix("B", 3)] } };
        var summary = new AtcSessionSummary { SessionId = "session", Callsign = "TEST1",
            ActiveFlightPlanVersion = 1, ActiveStation = AtcStation.Center,
            CurrentFlightPhase = FlightPhase.Cruise };
        var own = new AircraftSnapshot { Callsign = "TEST1", Latitude = 0,
            Longitude = 1.55, GroundSpeedKnots = 360, HeadingDegrees = 90 };
        Assert.IsNull(tracker.Observe(process, 1, 1, summary with { HasPendingReadback = true }, plan, own));
        Assert.AreEqual(5, tracker.Observe(process, 1, 1, summary, plan, own)!.Minutes);
        Assert.IsNull(tracker.Observe(process, 2, 1, summary, plan, own));
        Assert.AreEqual(1, tracker.Observe(process, 2, 1, summary, plan, own with { Longitude = 1.92 })!.Minutes);
        Assert.IsNull(tracker.Observe(process, 2, 1, summary, plan, own with { Longitude = 1.92 }));
        Assert.AreEqual(5, tracker.Observe(process, 2, 2, summary, plan, own)!.Minutes);
    }

    private static SimBriefNavlogFix Fix(string id, double longitude) =>
        new() { Identifier = id, LatitudeDegrees = 0, LongitudeDegrees = longitude };
}
