using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAirportFacilityGeometryServiceTests
{
    // Synthetic fixture, matching the native bridge.cpp field names and
    // OPEN -> full facility rows -> facilityResult sequence, not airport data.
    private static readonly string[] NativeRows =
    [
        """{"type":"connection","status":"connected"}""",
        """{"type":"facility","kind":"airport","icao":"TST1","reportedIcao":"TST1","name64":"Test airport","lat":30,"lon":110,"runways":1,"taxiPoints":2,"taxiPaths":1,"parkingSpots":1,"taxiNames":1}""",
        """{"type":"facility","kind":"runway","icao":"TST1","index":0,"lat":30,"lon":110,"headingDeg":90,"lengthM":1000,"widthM":30,"primaryNumber":9,"secondaryNumber":27}""",
        """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":0,"pointType":1,"biasXM":0,"biasZM":100}""",
        """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":1,"pointType":1,"biasXM":100,"biasZM":100}""",
        """{"type":"facility","kind":"taxiPath","icao":"TST1","index":0,"pathType":1,"start":0,"end":1,"nameIndex":0,"widthM":15}""",
        """{"type":"facility","kind":"parking","icao":"TST1","index":0,"name":10,"number":1,"biasXM":100,"biasZM":200,"radiusM":15}""",
        """{"type":"facility","kind":"taxiName","icao":"TST1","index":0,"name":"A"}""",
        """{"type":"facilityResult","icao":"TST1","status":"complete","reason":"sdk_end"}"""
    ];

    [TestMethod]
    public async Task SharedFacilityCache_IdentityAndThreeMapsUseOneNativeRequest()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "ChineseAiAtcBridge.exe");
        File.WriteAllText(path, "fixture");
        try
        {
            var calls = 0;
            var now = DateTimeOffset.UtcNow;
            var cache = new LocalTcAirportFacilityCache((_, args, _) =>
            {
                Assert.AreEqual("--airport-facility", args[0]);
                calls++;
                return Task.FromResult<IReadOnlyList<string>>(NativeRows);
            }, () => now);
            var identity = new HostPc01BridgeFacilitySource(path, cache.RunAsync);
            Assert.IsTrue((await identity.QueryByIdentAsync("TST1")).IsComplete);
            for (var i = 0; i < 3; i++)
            {
                var mapService = new HostAirportFacilityGeometryService(() => path, cache.RunAsync);
                var map = await mapService.LoadAsync("TST1");
                Assert.IsTrue(map.Succeeded, map.Message);
                Assert.IsNotNull(map.Map);
            }
            Assert.AreEqual(1, calls, "recognition + maps must reuse the same complete native response");
            now = now.AddMinutes(3);
            Assert.IsTrue((await identity.QueryByIdentAsync("TST1")).IsComplete);
            Assert.AreEqual(2, calls);
            cache.Invalidate();
            Assert.IsTrue((await identity.QueryByIdentAsync("TST1")).IsComplete);
            Assert.AreEqual(3, calls);
        }
        finally { Directory.Delete(directory, true); }
    }

    [TestMethod]
    public async Task IncompleteFacility_IsNotCached_AndFollowingQueryRecovers()
    {
        var calls = 0;
        var cache = new LocalTcAirportFacilityCache((_, _, _) =>
            Task.FromResult<IReadOnlyList<string>>(++calls == 1
                ? NativeRows.Where(x => !x.Contains("\"kind\":\"parking\"")).ToArray() : NativeRows));
        var first = await cache.RunAsync("bridge", ["--airport-facility", "TST1"], default);
        Assert.IsFalse(Parse(first).Succeeded);
        var second = await cache.RunAsync("bridge", ["--airport-facility", "TST1"], default);
        Assert.IsTrue(Parse(second).Succeeded);
        Assert.IsTrue(Parse(await cache.RunAsync("bridge", ["--airport-facility", "TST1"], default)).Succeeded);
        Assert.AreEqual(2, calls);
    }

    [TestMethod]
    public async Task ConcurrentRequestsShareResponse_AndGenerationChangeRejectsOldData()
    {
        var calls = 0;
        var release = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cache = new LocalTcAirportFacilityCache((_, _, _) => { calls++; return release.Task; });
        var first = cache.RunAsync("bridge", ["--airport-facility", "TST1"], default);
        var second = cache.RunAsync("bridge", ["--airport-facility", "TST1"], default);
        Assert.AreEqual(1, calls);
        release.SetResult(NativeRows);
        await Task.WhenAll(first, second);
        Assert.AreEqual(1, calls);
        cache.Invalidate();
        release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var old = cache.RunAsync("bridge", ["--airport-facility", "TST1"], default);
        cache.Invalidate();
        release.SetResult(NativeRows);
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () => { await old; });
        Assert.IsTrue(Parse(await cache.RunAsync("bridge", ["--airport-facility", "TST1"], default)).Succeeded);
        Assert.AreEqual(3, calls);
    }

    [TestMethod]
    public void NativeConnectionAndFacilityRowsRenderAllAvailableLayers()
    {
        var result = Parse(NativeRows);
        Assert.IsTrue(result.Succeeded, result.Message);
        Assert.IsNotNull(result.Map);
        Assert.AreEqual("TST1", result.Ident);
        Assert.AreEqual("Test airport", result.AirportName);
        Assert.AreEqual(1, result.Map.Features.Count(x => x.Layer == AirportMapLayerKind.Runways));
        Assert.AreEqual(1, result.Map.Features.Count(x => x.Layer == AirportMapLayerKind.Taxiways));
        Assert.AreEqual(1, result.Map.Features.Count(x => x.Layer == AirportMapLayerKind.Stands));
        Assert.AreEqual(0, result.Map.Features.Count(x => x.Layer == AirportMapLayerKind.Aprons));
    }

    [TestMethod]
    public void FailedConnectionAndIncompleteOrWrongAirportNeverDraw()
    {
        var failed = NativeRows.ToArray();
        failed[0] = """{"type":"connection","status":"open_failed","code":1}""";
        Assert.IsFalse(Parse(failed).Succeeded);
        Assert.IsFalse(Parse(NativeRows.Where(x => !x.Contains("\"kind\":\"parking\""))).Succeeded);
        Assert.IsFalse(Parse(NativeRows.Select(x => x.Replace("TST1", "TST2"))).Succeeded);
        Assert.IsFalse(Parse(NativeRows.Append(NativeRows[0])).Succeeded);
        Assert.IsFalse(Parse(NativeRows.Take(NativeRows.Length - 1)).Succeeded);
    }

    [TestMethod]
    public void NoGeometryIsNotACompletedMap()
    {
        var result = Parse([
            NativeRows[0],
            """{"type":"facility","kind":"airport","icao":"TST1","reportedIcao":"TST1","lat":30,"lon":110,"runways":0,"taxiPoints":0,"taxiPaths":0,"parkingSpots":0,"taxiNames":0}""",
            NativeRows[^1]
        ]);
        Assert.IsFalse(result.Succeeded);
        Assert.AreEqual("facility-geometry-unavailable", result.Status);
        Assert.IsNull(result.Map);
    }

    [TestMethod]
    public void LiveGeometryFeedsBothGroundViewersWithoutAnImportOrFabricatedDimensions()
    {
        var result = Parse(NativeRows);
        var twoD = new HostAirportGroundMapWorkspace();
        Assert.IsTrue(twoD.LoadLiveGeometry(result).Succeeded);
        Assert.AreSame(result.Map, twoD.GetState().Map);
        Assert.IsFalse(twoD.GetState().CanSave, "No imported document to export.");
        var threeD = new HostAirportGround3DWorkspace();
        Assert.IsTrue(threeD.LoadLiveGeometry(result).Succeeded);
        var state = threeD.GetState();
        Assert.AreEqual(AirportGroundViewMode.ThreeD, state.EffectiveMode);
        Assert.AreEqual(3, state.Scene.Meshes.Count);
        var runway = state.Scene.Meshes.Single(mesh => mesh.Layer == AirportMapLayerKind.Runways);
        Assert.IsNull(runway.AppliedWidthMeters, "Native runway footprint must not depend on an operator width.");
        Assert.AreEqual(1000d, runway.Vertices.Max(p => p.East) - runway.Vertices.Min(p => p.East), 0.001);
        Assert.AreEqual(30d, runway.Vertices.Max(p => p.North) - runway.Vertices.Min(p => p.North), 0.001);
        var taxi = state.Scene.Meshes.Single(mesh => mesh.Layer == AirportMapLayerKind.Taxiways);
        Assert.AreEqual(15d, taxi.AppliedWidthMeters!.Value);
        StringAssert.Contains(taxi.DimensionSource, "模拟器设施");
        Assert.AreEqual(HostAirportGround3DWorkspace.LiveVisualThicknessMeters, taxi.VisualThicknessMeters);
        Assert.IsFalse(state.GroundMap.CanSave);
        var failure = HostAirportFacilityGeometryResult.Failed("unavailable", "missing", "TST2");
        Assert.IsFalse(twoD.LoadLiveGeometry(failure).Succeeded);
        Assert.IsNull(twoD.GetState().Map);
        Assert.IsFalse(threeD.LoadLiveGeometry(failure).Succeeded);
        Assert.IsNull(threeD.GetState().GroundMap.Map);
        Assert.AreEqual(AirportGroundViewMode.TwoD, threeD.GetState().EffectiveMode);
    }

    [TestMethod]
    public void NativeFacilityTaxiPreviewUsesRealIndexNamespacesAndClearsOnMapChange()
    {
        string[] rows =
        [
            NativeRows[0],
            """{"type":"facility","kind":"airport","icao":"TST1","reportedIcao":"TST1","lat":30,"lon":110,"closed":0,"runways":1,"taxiPoints":3,"taxiPaths":4,"parkingSpots":1,"taxiNames":1}""",
            NativeRows[2],
            NativeRows[3],
            NativeRows[4].Replace("\"pointType\":1","\"pointType\":2"),
            """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":2,"pointType":2,"biasXM":0,"biasZM":-100}""",
            """{"type":"facility","kind":"taxiPath","icao":"TST1","index":0,"pathType":3,"start":0,"end":0,"nameIndex":0,"widthM":15}""",
            """{"type":"facility","kind":"taxiPath","icao":"TST1","index":1,"pathType":1,"start":0,"end":1,"nameIndex":0,"widthM":15}""",
            """{"type":"facility","kind":"taxiPath","icao":"TST1","index":2,"pathType":1,"start":0,"end":2,"nameIndex":0,"widthM":15}""",
            """{"type":"facility","kind":"taxiPath","icao":"TST1","index":3,"pathType":5,"start":1,"end":2,"nameIndex":0,"widthM":15}""",
            NativeRows[6],
            NativeRows[7],
            NativeRows[^1]
        ];
        var result = Parse(rows);
        Assert.IsTrue(result.Succeeded, result.Message);
        Assert.IsNotNull(result.TaxiPreview);
        var workspace = new HostAirportGroundMapWorkspace();
        Assert.IsTrue(workspace.LoadLiveGeometry(result).Succeeded);
        var stand = new TaxiNodeId(TaxiNodeKind.Stand,0);
        var hold = new TaxiNodeId(TaxiNodeKind.Point,1);
        var preview = workspace.PlanTaxiPreview(stand,hold);
        Assert.IsNotNull(preview);
        CollectionAssert.AreEqual(new[]{0,1}, preview.PathIds.ToArray());
        Assert.IsNull(workspace.PlanTaxiPreview(stand,new(TaxiNodeKind.Point,2)));
        Assert.IsFalse(workspace.LoadJson("bad JSON").Succeeded);
        Assert.IsNull(workspace.GetState().TaxiPreview);
        Assert.IsNull(workspace.PlanTaxiPreview(stand,hold));
        workspace.LoadLiveGeometry(result);
        workspace.LoadLiveGeometry(HostAirportFacilityGeometryResult.Failed("loading","airport changed"));
        Assert.IsNull(workspace.PlanTaxiPreview(stand,hold));
        var shutPath = rows.Select(x => x.Contains("\"kind\":\"taxiPath\"") && x.Contains("\"index\":1")
            ? x.Replace("\"pathType\":1","\"pathType\":5") : x).ToArray();
        var noRoute = Parse(shutPath);
        Assert.IsTrue(noRoute.Succeeded);
        Assert.IsNull(noRoute.TaxiPreview, "Only remaining hold is across a runway.");
        rows[1] = rows[1].Replace("\"closed\":0","\"closed\":1");
        var closed = Parse(rows);
        Assert.IsTrue(closed.Succeeded);
        Assert.IsNull(closed.TaxiPreview);
    }


    [TestMethod]
    public void AutomaticRunwayHoldRequiresExplicitStartFlagsAndRunwayPathTopology()
    {
        // Synthetic facility only. 09 start at x=-490 m, 27 at +490 m.
        string[] rows =
        [
            NativeRows[0],
            """{"type":"facility","kind":"airport","icao":"TST1","reportedIcao":"TST1","lat":0,"lon":0,"closed":0,"runways":1,"taxiPoints":4,"taxiPaths":4,"parkingSpots":1,"taxiNames":1,"starts":2}""",
            """{"type":"facility","kind":"runway","icao":"TST1","index":0,"lat":0,"lon":0,"headingDeg":90,"lengthM":1000,"widthM":30,"primaryNumber":9,"primaryDesignator":0,"secondaryNumber":27,"secondaryDesignator":0,"primaryClosed":0,"secondaryClosed":0,"primaryTakeoff":1,"secondaryTakeoff":1}""",
            """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":0,"pointType":1,"biasXM":-490,"biasZM":200}""",
            """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":1,"pointType":2,"biasXM":-490,"biasZM":100}""",
            """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":2,"pointType":1,"biasXM":-490,"biasZM":0}""",
            """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":3,"pointType":1,"biasXM":490,"biasZM":0}""",
            """{"type":"facility","kind":"taxiPath","icao":"TST1","index":0,"pathType":3,"start":0,"end":0,"nameIndex":0}""",
            """{"type":"facility","kind":"taxiPath","icao":"TST1","index":1,"pathType":1,"start":0,"end":1,"nameIndex":0}""",
            """{"type":"facility","kind":"taxiPath","icao":"TST1","index":2,"pathType":1,"start":1,"end":2,"nameIndex":0}""",
            """{"type":"facility","kind":"taxiPath","icao":"TST1","index":3,"pathType":2,"start":2,"end":3,"runwayNumber":9,"runwayDesignator":0}""",
            """{"type":"facility","kind":"parking","icao":"TST1","index":0,"name":10,"number":1,"biasXM":-490,"biasZM":300,"radiusM":15}""",
            NativeRows[7],
            """{"type":"facility","kind":"start","icao":"TST1","index":0,"startType":1,"number":9,"designator":0,"lat":0,"lon":-0.00440}""",
            """{"type":"facility","kind":"start","icao":"TST1","index":1,"startType":1,"number":27,"designator":0,"lat":0,"lon":0.00440}""",
            NativeRows[^1]
        ];
        var good = Parse(rows);
        Assert.IsTrue(good.Succeeded, good.Message);
        Assert.IsNotNull(good.TaxiPreview);
        var candidate = good.RunwayHoldCandidates.Single();
        Assert.AreEqual("09",candidate.RunwayEnd);
        Assert.AreEqual(new TaxiNodeId(TaxiNodeKind.Point,1),candidate.Hold);
        Assert.IsNotNull(LocalTcAutomaticTaxiAdvisor.Pick(good.TaxiPreview,new(TaxiNodeKind.Stand,0),good.RunwayHoldCandidates));
        var now = DateTimeOffset.UtcNow;
        var age = 0.5;
        var process = Guid.NewGuid();
        var airport = new HostCurrentAirportObservation(HostCurrentAirportState.FacilityIdentified,
            null,"Synthetic","TST1",null,null,0,now,"Synthetic",[],[],[]);
        const string telemetry = """{"type":"telemetry","source":"MSFS2024_SIMCONNECT","generation":1,"seq":2,"flightSequence":1,"paused":false,"onGround":true,"lat":0.002713,"lon":-0.00440}""";
        var bridge = new BridgeDiagnosticSnapshot(process,true,new(process,1,2,telemetry),null,null,null);
        var workspace = new HostAirportGroundMapWorkspace(()=>now,_=>age);
        Assert.IsTrue(workspace.LoadLiveGeometry(good,GroundMapLiveKey.Read(bridge,airport)).Succeeded);
        Assert.AreEqual(1,workspace.GetState(bridge,airport).RunwayHoldCandidateCount);
        var automatic = workspace.PlanAutomaticTaxiPreview(new(TaxiNodeKind.Stand,0),bridge,airport);
        Assert.IsNotNull(automatic);
        Assert.IsTrue(workspace.GetState(bridge,airport).GuidanceMarks.Any(m=>m.Kind==LocalTcTaxiMarkKind.Arrow));
        age = 3;
        Assert.AreEqual(0,workspace.GetState(bridge,airport).GuidanceMarks.Count);
        Assert.IsNull(workspace.PlanAutomaticTaxiPreview(new(TaxiNodeKind.Stand,0),bridge,airport));
        age = 0.5;
        workspace.LoadLiveGeometry(good); // no same-flight binding
        Assert.IsNull(workspace.PlanAutomaticTaxiPreview(new(TaxiNodeKind.Stand,0),bridge,airport));
        // Closing the nearest actual runway end must not choose its far reciprocal.
        var closed = Parse(rows.Select(x => x.Replace("\"primaryClosed\":0","\"primaryClosed\":1")));
        Assert.IsTrue(closed.Succeeded);
        Assert.AreEqual(0,closed.RunwayHoldCandidates.Count);
        var missing = Parse(rows.Where((_,i)=>i!=14));
        Assert.IsTrue(missing.Succeeded);
        Assert.AreEqual(0,missing.RunwayHoldCandidates.Count);
        var unknownPath = Parse(rows.Select(x=>x.Replace("\"runwayNumber\":9","\"runwayNumber\":0")));
        Assert.IsTrue(unknownPath.Succeeded);
        Assert.AreEqual(0,unknownPath.RunwayHoldCandidates.Count);
        // A nearby hold without the explicit connecting path is not a match.
        var disconnected = Parse(rows.Select((x,i)=>i==9?x.Replace("\"pathType\":1","\"pathType\":5"):x));
        Assert.IsTrue(disconnected.Succeeded);
        Assert.AreEqual(0,disconnected.RunwayHoldCandidates.Count);
    }

    private static HostAirportFacilityGeometryResult Parse(IEnumerable<string> rows) =>
        HostAirportFacilityGeometryService.ParseFacilityLines(rows, "TST1", DateTimeOffset.UtcNow);
}
