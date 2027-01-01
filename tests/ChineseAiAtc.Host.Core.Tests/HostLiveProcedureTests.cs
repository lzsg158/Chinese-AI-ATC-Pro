using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostLiveProcedureTests
{
    private static string[] Rows() =>
    [
        """{"type":"connection","status":"connected"}""",
        """{"type":"navigation","icao":"TEST","kind":"airport","id":1,"parent":0,"index":0,"listSize":0,"listItem":false,"reportedIcao":"TEST","region":"ZZ","departures":1,"arrivals":0}""",
        """{"type":"navigation","icao":"TEST","kind":"sid","id":2,"parent":1,"index":0,"listSize":1,"listItem":true,"name":"ABCDE2A","runways":1,"transitions":1,"legs":1}""",
        """{"type":"navigation","icao":"TEST","kind":"runway","id":3,"parent":2,"index":0,"listSize":1,"listItem":true,"number":9,"designator":1,"legs":1}""",
        """{"type":"navigation","icao":"TEST","kind":"leg","id":4,"parent":3,"index":0,"listSize":1,"listItem":true,"fix":"FIXA","region":"ZZ","fixType":87,"legType":18,"lat":10,"lon":20}""",
        """{"type":"navigation","icao":"TEST","kind":"leg","id":5,"parent":2,"index":0,"listSize":1,"listItem":true,"fix":"FIXB","region":"ZZ","fixType":87,"legType":18,"lat":10,"lon":21}""",
        """{"type":"navigation","icao":"TEST","kind":"transition","id":6,"parent":2,"index":0,"listSize":1,"listItem":true,"name":"FIXC","legs":1}""",
        """{"type":"navigation","icao":"TEST","kind":"leg","id":7,"parent":6,"index":0,"listSize":1,"listItem":true,"fix":"FIXC","region":"ZZ","fixType":87,"legType":18,"lat":10,"lon":22}""",
        """{"type":"navigationResult","icao":"TEST","status":"complete"}"""
    ];

    [TestMethod]
    public void RejectsMissingDuplicateOrOrphanRows()
    {
        var rows = Rows();
        Assert.IsTrue(HostLiveProcedureReader.Parse(rows, "TEST").Available);
        Assert.IsFalse(HostLiveProcedureReader.Parse(rows[..^1], "TEST").Available);
        Assert.IsFalse(HostLiveProcedureReader.Parse(rows.Where((_, i) => i != 4).ToArray(), "TEST").Available);
        Assert.IsFalse(HostLiveProcedureReader.Parse([..rows[..^1], rows[4], rows[^1]], "TEST").Available);
        rows[4] = rows[4].Replace("\"parent\":3", "\"parent\":99");
        Assert.IsFalse(HostLiveProcedureReader.Parse(rows, "TEST").Available);
    }

    [TestMethod]
    public void ComparesDifferentRevisionViaActualRunwayAndOrderedCoordinates()
    {
        var parsed = HostLiveProcedureReader.Parse(Rows(), "TEST");
        var fixes = new[] { Fix("FIXA",20), Fix("FIXB",21), Fix("FIXC",22) };
        Assert.IsTrue(LocalTcProcedureCompatibility.DifferentRevision("ABCDE1A","ABCDE2A"));
        var result = LocalTcProcedureCompatibility.Compare("ABCDE1A","09L",false,parsed.Departures,fixes);
        CollectionAssert.AreEqual(new[] { "ABCDE2A" }, result.Candidates.ToArray());
        StringAssert.Contains(result.Message, "3/3");
        StringAssert.Contains(result.Message, "不自动签发");
        Assert.AreEqual(0, LocalTcProcedureCompatibility.Compare("ABCDE1A","09R",false,parsed.Departures,fixes).Candidates.Count);
        var reversed = LocalTcProcedureCompatibility.Compare("ABCDE1A","09L",false,parsed.Departures,fixes.Reverse().ToArray());
        StringAssert.Contains(reversed.Message,"1/3");
        var distant = LocalTcProcedureCompatibility.Compare("ABCDE1A","09L",false,parsed.Departures,[Fix("FIXA",25)]);
        StringAssert.Contains(distant.Message,"0/1");
        var duplicate = LocalTcProcedureCompatibility.Compare("ABCDE1A","09L",false,
            [parsed.Departures[0],parsed.Departures[0] with { Name = "ABCDE3A" }],fixes);
        StringAssert.Contains(duplicate.Message,"多个");
    }

    [TestMethod]
    public async Task ActivePlanQueriesNativeProcedures()
    {
        var calls = new List<string>();
        var reader = new HostLiveAirportNavigationReader((_, args, _) =>
        {
            calls.Add(args[0]);
            return Task.FromResult<IReadOnlyList<string>>(args[0] == "--airport-navigation" ? Rows() : []);
        });
        var result = await reader.CheckAsync("bridge", new SimBriefPlanResult
        {
            OriginIcao="TEST", Sid="ABCDE1A", PlannedDepartureRunway="09L",
            Navlog=[Fix("FIXA",20),Fix("FIXB",21),Fix("FIXC",22)]
        }, CancellationToken.None);
        CollectionAssert.AreEqual(new[] {"--airport-facility","--airport-navigation"},calls);
        StringAssert.Contains(result.Message, "3/3");
    }

    private static string[] RowsWithLimits()
    {
        var rows=Rows();
        rows[4]=rows[4][..^1]+",\"altitudeDescriptor\":2,\"altitude1M\":2438.4,\"altitude2M\":null,\"speedDescriptor\":3,\"speedLimitKias\":250}";
        rows[5]=rows[5][..^1]+",\"altitudeDescriptor\":4,\"altitude1M\":1524,\"altitude2M\":2133.6,\"speedDescriptor\":1,\"speedLimitKias\":210}";
        rows[7]=rows[7][..^1]+",\"altitudeDescriptor\":0,\"altitude1M\":null,\"altitude2M\":null,\"speedDescriptor\":0,\"speedLimitKias\":0}";
        return rows;
    }

    [TestMethod]
    public async Task ActivePlanCarriesNativeRestrictionResultsThroughProductNavigationReader()
    {
        var reader=new HostLiveAirportNavigationReader((_,args,_)=>Task.FromResult<IReadOnlyList<string>>(
            args[0]=="--airport-navigation"?RowsWithLimits():[]));
        var result=await reader.CheckAsync("bridge",new SimBriefPlanResult
        {
            OriginIcao="TEST",Sid="ABCDE1A",PlannedDepartureRunway="09L",
            Navlog=[Fix("FIXA",20) with { PlannedAltitudeFeet=7500,PlannedIndicatedAirspeedKnots=260 },
                Fix("FIXB",21) with { PlannedAltitudeFeet=6000,PlannedIndicatedAirspeedKnots=210 },Fix("FIXC",22)]
        },CancellationToken.None);
        var limits=result.DepartureProcedure!.Constraints;
        Assert.IsTrue(limits.UniquePath);
        Assert.AreEqual(2,limits.Checks.Count(c=>c.Status==ProcedureConstraintStatus.Conflict));
        Assert.AreEqual(2,limits.Checks.Count(c=>c.Status==ProcedureConstraintStatus.Within));
        Assert.AreEqual(2,limits.Checks.Count(c=>c.Status==ProcedureConstraintStatus.NotRestricted));
        StringAssert.Contains(result.Message,"FIXA");
        StringAssert.Contains(result.Message,"高度：符合 1，冲突 1");
    }

    [TestMethod]
    public async Task OlderRuntimeFallsBackToHorizontalWithoutPretendingRestrictionsAreKnown()
    {
        var calls=new List<string>();
        var reader=new HostLiveAirportNavigationReader((_,args,_)=>{
            calls.Add(args[0]);
            return Task.FromResult<IReadOnlyList<string>>(args[0]=="--airport-navigation-basic"?Rows():[]);
        });
        var result=await reader.CheckAsync("bridge",new SimBriefPlanResult
        {
            OriginIcao="TEST",Sid="ABCDE1A",PlannedDepartureRunway="09L",
            Navlog=[Fix("FIXA",20),Fix("FIXB",21),Fix("FIXC",22)]
        },CancellationToken.None);
        CollectionAssert.AreEqual(new[]{"--airport-facility","--airport-navigation","--airport-navigation-basic"},calls);
        Assert.IsTrue(result.DepartureProcedure!.Constraints.UniquePath);
        Assert.AreEqual(6,result.DepartureProcedure.Constraints.Checks.Count(c=>c.Status==ProcedureConstraintStatus.Unverified));
        Assert.IsFalse(result.DepartureProcedure.Constraints.AllCompared);
        StringAssert.Contains(result.Message,"3/3");
    }

    [TestMethod]
    public void MalformedRestrictionNeverBecomesUnrestrictedAndDuplicateFieldsAreRejected()
    {
        var rows=RowsWithLimits();
        rows[4]=rows[4].Replace("2438.4","null").Replace("\"speedDescriptor\":3","\"speedDescriptor\":99");
        var parsed=HostLiveProcedureReader.Parse(rows,"TEST");
        Assert.IsTrue(parsed.Available);
        Assert.IsNull(parsed.Departures.Single().Runways.Single().Legs.Single().AltitudeLimit);
        Assert.IsNull(parsed.Departures.Single().Runways.Single().Legs.Single().SpeedLimit);
        rows[4]=rows[4][..^1]+",\"altitudeDescriptor\":0}";
        Assert.IsFalse(HostLiveProcedureReader.Parse(rows,"TEST").Available);
    }

    [TestMethod]
    public async Task ArrivalReviewMaterialRetainsObservedGeometryAndRestrictionsWithoutApproval()
    {
        var rows = RowsWithLimits();
        rows[1] = rows[1].Replace("\"departures\":1,\"arrivals\":0", "\"departures\":0,\"arrivals\":1");
        rows[2] = rows[2].Replace("\"kind\":\"sid\"", "\"kind\":\"star\"");
        var plan = new SimBriefPlanResult
        {
            Status = SimBriefPlanStatus.Parsed, DestinationIcao = "TEST",
            Star = "ABCDE1A", PlannedArrivalRunway = "09L",
            Navlog = [new() { Identifier = "TOD", LatitudeDegrees = 10, LongitudeDegrees = 23 },
                Fix("FIXC",22), Fix("FIXB",21) with { PlannedAltitudeFeet = 6000 },
                Fix("FIXA",20) with { PlannedAltitudeFeet = 7500 }]
        };
        var active = new ActiveFlightPlan { PreviewVersion = 1, RouteSyntaxValid = true, Plan = plan };
        var reader = new HostLiveAirportNavigationReader((_,args,_) =>
            Task.FromResult<IReadOnlyList<string>>(args[0] == "--airport-navigation" ? rows : []));
        var result = await reader.CheckAsync("bridge",plan,CancellationToken.None);
        var material = HostDescentProcedureReviewMaterial.TryCreate(active,plan,result);
        Assert.IsNotNull(material);
        Assert.AreEqual(HostReviewedDescentCorridorSource.ComputePlanSha256(active),material.PlanSha256);
        Assert.AreEqual("TEST",material.DestinationIcao);
        CollectionAssert.AreEqual(new[]{"FIXC","FIXB","FIXA"},material.Path.Legs.Select(l=>l.Fix).ToArray());
        CollectionAssert.AreEqual(new[]{0,1,2},material.Path.MatchedLegIndices.ToArray());
        Assert.AreEqual(1,material.ConflictingAltitudeCount);
        Assert.AreEqual(0,material.UnknownAltitudeCount);
        Assert.IsFalse(material.ExactProcedureName);
        StringAssert.Contains(material.Message,"不代表地形");
        Assert.IsNull(HostDescentProcedureReviewMaterial.TryCreate(active,plan with {},result));
        Assert.IsNull(HostDescentProcedureReviewMaterial.TryCreate(active,plan,result with { ObservedArrivalAirport = "OTHR" }));
        Assert.IsNull(HostDescentProcedureReviewMaterial.TryCreate(active,plan,result with
        {
            ArrivalProcedure = result.ArrivalProcedure! with { ReviewPath = null }
        }));
        var missingRows = Rows();
        missingRows[1] = rows[1];
        missingRows[2] = rows[2];
        var basic = await new HostLiveAirportNavigationReader((_,args,_) =>
            Task.FromResult<IReadOnlyList<string>>(args[0]=="--airport-navigation-basic"?missingRows:[]))
            .CheckAsync("bridge",plan,CancellationToken.None);
        var missing = HostDescentProcedureReviewMaterial.TryCreate(active,plan,basic);
        Assert.IsNotNull(missing);
        Assert.AreEqual(3,missing.UnknownAltitudeCount);
    }

    private static SimBriefNavlogFix Fix(string ident,double lon) =>
        new() { Identifier=ident, LatitudeDegrees=10, LongitudeDegrees=lon, IsProcedure=true, ViaAirway="ABCDE1A" };
}
