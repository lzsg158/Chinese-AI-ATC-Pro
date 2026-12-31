using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostLiveRouteFixReaderTests
{
    private static SimBriefNavlogFix Fix(string id,double longitude,string? type="wpt") =>
        new() { Identifier=id,PointType=type,LatitudeDegrees=0,LongitudeDegrees=longitude };

    [TestMethod]
    public async Task TypedRouteUsesUniqueGeographicCandidateAndPreservesPlan()
    {
        var plan=new SimBriefPlanResult { OriginIcao="TEST",DestinationIcao="DEST",
            Navlog=[Fix("TEST",0,"apt"),Fix("ONE",1),Fix("TWO",2),Fix("THR",3,"vor"),
                Fix("FOUR",4,"ndb"),Fix("TOD",5),Fix("UNKNOWN",6,null),Fix("ONE",9)] };
        var reader=new HostLiveRouteFixReader((_,args,_)=>{
            CollectionAssert.AreEqual(new[]{"--navigation-fixes","W:ONE","W:TWO","V:THR","N:FOUR"},args.ToArray());
            return Task.FromResult<IReadOnlyList<string>>([
                """{"type":"connection","status":"connected"}""",
                """{"type":"routeFix","kind":"W","ident":"ONE","status":"complete","candidates":[{"region":"AA","lat":0,"lon":1},{"region":"BB","lat":0,"lon":8}]}""",
                """{"type":"routeFix","kind":"W","ident":"TWO","status":"complete","candidates":[{"region":"AA","lat":0,"lon":2},{"region":"BB","lat":0,"lon":2.001}]}""",
                """{"type":"routeFix","kind":"V","ident":"THR","status":"complete","candidates":[]}""",
                """{"type":"routeFix","kind":"N","ident":"FOUR","status":"unavailable","candidates":[]}""",
                """{"type":"routeFixResult","status":"complete"}"""
            ]);
        });
        var report=await reader.CheckAsync("bridge",plan,CancellationToken.None);
        CollectionAssert.AreEqual(new[]{LiveRouteFixStatus.Matched,LiveRouteFixStatus.Ambiguous,
            LiveRouteFixStatus.NotReturned,LiveRouteFixStatus.Unavailable,LiveRouteFixStatus.Unverified,
            LiveRouteFixStatus.PositionConflict},report.Matches.Select(x=>x.Status).ToArray());
        Assert.IsTrue(report.RetryNeeded);
        StringAssert.Contains(report.Message,"1/6");
        Assert.AreEqual(9d,plan.Navlog[^1].LongitudeDegrees!.Value);
    }

    [TestMethod]
    public async Task IncompleteTerminalOrForeignRequestPublishesNoMatch()
    {
        var plan=new SimBriefPlanResult { Navlog=[Fix("ONE",1)] };
        string[] valid=[
            """{"type":"connection","status":"connected"}""",
            """{"type":"routeFix","kind":"W","ident":"ONE","status":"complete","candidates":[{"region":"","lat":0,"lon":1}]}""",
            """{"type":"routeFixResult","status":"complete"}"""
        ];
        foreach(var lines in new[] {valid[..^1], new[]{valid[0],valid[1].Replace("ONE","TWO"),valid[2]},
            new[]{valid[0],valid[1],valid[1],valid[2]}})
        {
            var report=await new HostLiveRouteFixReader((_,_,_)=>Task.FromResult<IReadOnlyList<string>>(lines))
                .CheckAsync("bridge",plan,CancellationToken.None);
            Assert.AreEqual(LiveRouteFixStatus.Unavailable,report.Matches.Single().Status);
        }
    }

    [TestMethod]
    public async Task IntegratedReaderQueriesActivePlanAndReportsNotFmsVerified()
    {
        var reader=new HostLiveAirportNavigationReader((_,args,_)=>{
            CollectionAssert.AreEqual(new[]{"--navigation-fixes","W:ONE"},args.ToArray());
            return Task.FromResult<IReadOnlyList<string>>([
                """{"type":"connection","status":"connected"}""",
                """{"type":"routeFix","kind":"W","ident":"ONE","status":"complete","candidates":[{"region":"AA","lat":0,"lon":1}]}""",
                """{"type":"routeFixResult","status":"complete"}"""
            ]);
        });
        var result=await reader.CheckAsync("bridge",new SimBriefPlanResult{Navlog=[Fix("ONE",1)]},CancellationToken.None);
        Assert.AreEqual(LiveRouteFixStatus.Matched,result.RouteFixes!.Matches.Single().Status);
        StringAssert.Contains(result.Message,"机模 FMS");
    }
}
