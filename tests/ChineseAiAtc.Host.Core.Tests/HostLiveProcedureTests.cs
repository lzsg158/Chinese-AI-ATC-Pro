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

    private static SimBriefNavlogFix Fix(string ident,double lon) =>
        new() { Identifier=ident, LatitudeDegrees=10, LongitudeDegrees=lon, IsProcedure=true, ViaAirway="ABCDE1A" };
}
