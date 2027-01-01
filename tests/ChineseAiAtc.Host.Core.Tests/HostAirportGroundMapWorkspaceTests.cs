using System.Text;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAirportGroundMapWorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Process = Guid.Parse("539f4d49-f9bc-41fc-834a-cb74c20f0b7b");

    // Synthetic input strictly for repeatable tests, not a real airport or default dataset.
    private const string Document = """
        {
          "version":1,"airportRecordId":"TEST-ONLY",
          "reference":{"latitudeDegrees":0,"longitudeDegrees":0},
          "features":[
            {"featureId":"R","name":"TEST R","layer":"Runways","shape":"Polyline","source":"test fixture",
             "observedAtUtc":"2026-12-01T00:00:00Z","geometryReliable":true,
             "coordinates":[{"latitudeDegrees":0,"longitudeDegrees":0},{"latitudeDegrees":0,"longitudeDegrees":0.005}]},
            {"featureId":"S","name":"TEST S","layer":"Stands","shape":"Point","source":"test fixture",
             "observedAtUtc":"2026-12-01T00:00:00Z","geometryReliable":false,
             "coordinates":[{"latitudeDegrees":0,"longitudeDegrees":0.001}]}
          ]
        }
        """;

    private const string TelemetryJson =
        """{"type":"telemetry","source":"MSFS2024_SIMCONNECT","generation":1,"seq":2,"paused":false,"lat":0,"lon":0.001}""";

    private static BridgeDiagnosticSnapshot Bridge(string json = TelemetryJson, bool connected = true,
        Guid? process = null, ulong generation = 1, ulong sequence = 2) =>
        new(Process, connected, new(process ?? Process, generation, sequence, json), null, null, null);

    private static HostAirportGroundMapWorkspace Loaded(Func<BridgeTelemetryObservation, double>? age = null)
    {
        var workspace = new HostAirportGroundMapWorkspace(() => Now, age ?? (_ => 0.5));
        Assert.IsTrue(workspace.LoadJson(Document).Succeeded);
        return workspace;
    }

    [TestMethod]
    public void DefaultAndRejectedStateHaveNoMapOrSaveOrOwnship()
    {
        var workspace = new HostAirportGroundMapWorkspace(() => Now);
        Assert.IsFalse(workspace.GetState(Bridge()).CanSave);
        Assert.AreEqual(GroundMapOwnshipStatus.NoMap, workspace.GetState(Bridge()).Ownship.Status);
        Assert.IsFalse(workspace.SaveFile("never-written.json").Succeeded);
        Assert.IsTrue(workspace.LoadJson(Document).Succeeded);
        Assert.IsFalse(workspace.LoadJson("{}").Succeeded);
        var state = workspace.GetState(Bridge());
        Assert.IsNull(state.Map);
        Assert.IsFalse(state.CanSave);
        Assert.IsNull(state.Ownship.Position);
        Assert.AreEqual(GroundMapOwnshipStatus.NoMap, state.Ownship.Status);
    }

    [TestMethod]
    public void ReadSaveRoundTripPreservesProvenanceAndExcludedGeometryAndNeverSavesTelemetry()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var original = Path.Combine(directory.FullName, "original.json");
            var saved = Path.Combine(directory.FullName, "saved.json");
            File.WriteAllText(original, Document, new UTF8Encoding(true));
            var workspace = new HostAirportGroundMapWorkspace(() => Now, _ => 0);
            Assert.IsTrue(workspace.LoadFile(original).Succeeded);
            var state = workspace.GetState(Bridge());
            Assert.IsTrue(state.CanSave);
            Assert.AreEqual(AirportMapStatus.Degraded, state.Map!.Status);
            Assert.AreEqual(1, state.Map.Features.Count);
            Assert.AreEqual(GroundMapOwnshipStatus.Available, state.Ownship.Status);
            Assert.IsTrue(workspace.SaveFile(saved).Succeeded);
            Assert.AreEqual(Document, File.ReadAllText(saved));
            Assert.IsFalse(File.ReadAllText(saved).Contains("MSFS2024_SIMCONNECT", StringComparison.Ordinal));
            var next = new HostAirportGroundMapWorkspace(() => Now);
            Assert.IsTrue(next.LoadFile(saved).Succeeded);
            Assert.AreEqual(1, next.GetState().Map!.Features.Count);
            Assert.AreEqual(GroundMapOwnshipStatus.NoTelemetry, next.GetState().Ownship.Status);
            Assert.IsTrue(next.GetState().Issues.Any(i => i.Code == "GEOMETRY_MISSING_OR_UNRELIABLE"));
            Assert.AreEqual(2, directory.GetFiles().Length);
        }
        finally { directory.Delete(recursive: true); }
    }

    [TestMethod]
    public void FileLimitsAndInvalidUtf8ClearPreviousMap()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "input.json");
            var workspace = Loaded();
            File.WriteAllBytes(path, new byte[AirportGroundMapJson.MaxInputBytes + 1]);
            Assert.IsFalse(workspace.LoadFile(path).Succeeded);
            Assert.IsNull(workspace.GetState().Map);
            Assert.IsTrue(workspace.LoadJson(Document).Succeeded);
            File.WriteAllBytes(path, [0xC3, 0x28]);
            Assert.IsFalse(workspace.LoadFile(path).Succeeded);
            Assert.IsFalse(workspace.GetState().CanSave);
            Assert.IsFalse(workspace.LoadFile(Path.Combine(directory.FullName, "not-present.json")).Succeeded);
        }
        finally { directory.Delete(recursive: true); }
    }

    [TestMethod]
    public void SaveFailurePreservesLoadedDocumentAndDoesNotLeaveTemporaryFile()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var workspace = Loaded();
            // An existing directory is not a valid destination file.
            Assert.IsFalse(workspace.SaveFile(directory.FullName + Path.DirectorySeparatorChar).Succeeded);
            Assert.IsTrue(workspace.GetState().CanSave);
            Assert.AreEqual(0, directory.GetFiles().Length);
            Assert.IsFalse(workspace.SaveFile(Path.Combine(directory.FullName, "missing", "output.json")).Succeeded);
            Assert.IsTrue(workspace.GetState().CanSave);
        }
        finally { directory.Delete(recursive: true); }
    }

    [TestMethod]
    public void FreshBridgePositionUsesIdenticalProjectionAndDisappearsOnLossOrExpiry()
    {
        var age = 0.5;
        var workspace = Loaded(_ => age);
        var live = workspace.GetState(Bridge());
        Assert.AreEqual(GroundMapOwnshipStatus.Available, live.Ownship.Status);
        Assert.IsTrue(AirportGroundMapProjection.TryProject(live.Map!.Reference, new(0, .001), out var expected));
        Assert.AreEqual(expected, live.Ownship.Position!.Value);
        Assert.IsNull(workspace.GetState().Ownship.Position);
        Assert.IsNull(workspace.GetState(Bridge(connected: false)).Ownship.Position);
        age = HostAirportGroundMapWorkspace.MaxTelemetryAgeSeconds;
        Assert.IsNotNull(workspace.GetState(Bridge()).Ownship.Position);
        age += 0.001;
        Assert.AreEqual(GroundMapOwnshipStatus.NoTelemetry, workspace.GetState(Bridge()).Ownship.Status);
        Assert.IsNull(workspace.GetState(Bridge()).Ownship.Position);
        age = -0.1;
        Assert.IsNull(workspace.GetState(Bridge()).Ownship.Position);
        age = double.NaN;
        Assert.IsNull(workspace.GetState(Bridge()).Ownship.Position);
    }

    [TestMethod]
    [DataRow("lat", "\"lat\":91")]
    [DataRow("lon", "\"lon\":181")]
    [DataRow("lat-missing", "\"latitude\":0")]
    [DataRow("lon-invalid", "\"lon\":\"bad\"")]
    [DataRow("paused", "\"paused\":true")]
    [DataRow("paused-unknown", "\"paused\":null")]
    [DataRow("source", "\"source\":\"fixture\"")]
    [DataRow("type", "\"type\":\"trafficTarget\"")]
    [DataRow("seq", "\"seq\":3")]
    [DataRow("generation", "\"generation\":2")]
    [DataRow("duplicate", "\"lat\":0,\"lat\":1")]
    public void InvalidBridgeEnvelopeOrPositionCannotPlotOwnship(string test, string replacement)
    {
        var original = test switch
        {
            "lat" or "lat-missing" or "duplicate" => "\"lat\":0",
            "lon" or "lon-invalid" => "\"lon\":0.001",
            "paused" or "paused-unknown" => "\"paused\":false",
            "source" => "\"source\":\"MSFS2024_SIMCONNECT\"",
            "type" => "\"type\":\"telemetry\"",
            "seq" => "\"seq\":2",
            _ => "\"generation\":1"
        };
        var workspace = Loaded();
        var state = workspace.GetState(Bridge(TelemetryJson.Replace(original, replacement)));
        Assert.AreEqual(GroundMapOwnshipStatus.InvalidTelemetry, state.Ownship.Status);
        Assert.IsNull(state.Ownship.Position);
    }

    [TestMethod]
    public void StaleProcessAndOffMapPositionDoNotPlotAndNoGeometryDoesNotInventOrigin()
    {
        var workspace = Loaded();
        Assert.AreEqual(GroundMapOwnshipStatus.NoTelemetry,
            workspace.GetState(Bridge(process: Guid.Empty)).Ownship.Status);
        Assert.AreEqual(GroundMapOwnshipStatus.OutsideMap,
            workspace.GetState(Bridge(TelemetryJson.Replace("\"lon\":0.001", "\"lon\":1"))).Ownship.Status);
        var missing = Document.Replace("\"geometryReliable\":true", "\"geometryReliable\":false");
        Assert.IsTrue(workspace.LoadJson(missing).Succeeded);
        var state = workspace.GetState(Bridge());
        Assert.AreEqual(GroundMapOwnshipStatus.NoGeometry, state.Ownship.Status);
        Assert.IsNull(state.Ownship.Position);
    }

    [TestMethod]
    public void LiveSurfaceAndSelectedRouteRequireCurrentAirportFlightAndFreshGroundTelemetry()
    {
        string[] rows =
        [
            """{"type":"connection","status":"connected"}""",
            """{"type":"facility","kind":"airport","icao":"TST1","reportedIcao":"TST1","lat":0,"lon":0,"closed":0,"runways":1,"taxiPoints":2,"taxiPaths":2,"parkingSpots":1,"taxiNames":1}""",
            """{"type":"facility","kind":"runway","icao":"TST1","index":0,"lat":0,"lon":0,"headingDeg":90,"lengthM":1000,"widthM":30,"primaryNumber":9,"secondaryNumber":27}""",
            """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":0,"pointType":1,"biasXM":0,"biasZM":200}""",
            """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":1,"pointType":2,"biasXM":100,"biasZM":200}""",
            """{"type":"facility","kind":"taxiPath","icao":"TST1","index":0,"pathType":3,"start":0,"end":0,"nameIndex":0,"widthM":15}""",
            """{"type":"facility","kind":"taxiPath","icao":"TST1","index":1,"pathType":1,"start":0,"end":1,"nameIndex":0,"widthM":15}""",
            """{"type":"facility","kind":"parking","icao":"TST1","index":0,"name":10,"number":1,"biasXM":0,"biasZM":300,"radiusM":15}""",
            """{"type":"facility","kind":"taxiName","icao":"TST1","index":0,"name":"A"}""",
            """{"type":"facilityResult","icao":"TST1","status":"complete","reason":"sdk_end"}"""
        ];
        var result = HostAirportFacilityGeometryService.ParseFacilityLines(rows, "TST1", Now);
        Assert.IsTrue(result.Succeeded, result.Message);
        Assert.IsNotNull(result.TaxiPreview);
        var age = 0.5;
        var workspace = new HostAirportGroundMapWorkspace(() => Now, _ => age);
        var airport = new HostCurrentAirportObservation(HostCurrentAirportState.FacilityIdentified,
            null, "Test", "TST1", null, null, 0, Now, "Synthetic", [], [], []);
        var standPoint = result.TaxiPreview.Stands.Single().Point;
        // Projection at latitude 0: approximately 111 km per degree.
        string json = $$"""{"type":"telemetry","source":"MSFS2024_SIMCONNECT","generation":1,"seq":2,"flightSequence":1,"paused":false,"onGround":true,"lat":{{(standPoint.NorthMeters / 111195.0).ToString(System.Globalization.CultureInfo.InvariantCulture)}},"lon":0}""";
        var bridge = Bridge(json);
        var key = GroundMapLiveKey.Read(bridge, airport);
        Assert.IsNotNull(key);
        Assert.IsTrue(workspace.LoadLiveGeometry(result, key).Succeeded);
        Assert.AreEqual(StormTaxiSurfaceKind.Stand, workspace.GetState(bridge, airport).Surface.Kind);
        Assert.AreEqual(0, workspace.GetState(bridge, airport).Surface.StandIndex!.Value);
        var selected = workspace.PlanTaxiPreview(new(TaxiNodeKind.Stand, 0), new(TaxiNodeKind.Point, 1));
        Assert.IsNotNull(selected);
        var state = workspace.GetState(bridge, airport);
        Assert.AreEqual(StormTaxiProgressKind.OnRoute, state.Progress.Kind);
        Assert.IsTrue(state.Progress.RemainingMeters is > 195 and <= 200);
        foreach (var invalid in new[]
        {
            Bridge(json.Replace("\"onGround\":true", "\"onGround\":false")),
            Bridge(json.Replace("\"paused\":false", "\"paused\":true")),
            Bridge(json.Replace("\"flightSequence\":1", "\"flightSequence\":2")),
            Bridge(json, connected: false),
            Bridge(json, process: Guid.Empty)
        })
        {
            var rejected = workspace.GetState(invalid, airport);
            Assert.AreEqual(StormTaxiSurfaceKind.Unknown, rejected.Surface.Kind);
            Assert.AreEqual(StormTaxiProgressKind.Unknown, rejected.Progress.Kind);
        }
        Assert.AreEqual(StormTaxiProgressKind.Unknown,
            workspace.GetState(bridge, airport with { MatchedIcao = "TST2" }).Progress.Kind);
        Assert.AreEqual(StormTaxiProgressKind.Unknown,
            workspace.GetState(bridge, airport with { EvaluatedAtUtc = Now.AddSeconds(-11) }).Progress.Kind);
        age = 3;
        Assert.AreEqual(StormTaxiSurfaceKind.Unknown, workspace.GetState(bridge, airport).Surface.Kind);
        age = 0.5;
        workspace.ClearTaxiPreview();
        Assert.AreEqual(StormTaxiProgressKind.Unknown, workspace.GetState(bridge, airport).Progress.Kind);
        Assert.IsFalse(workspace.LoadJson("{}").Succeeded);
        Assert.AreEqual(StormTaxiSurfaceKind.Unknown, workspace.GetState(bridge, airport).Surface.Kind);
    }
    [TestMethod]
    public void ArrivalCandidateAvoidsObservedTrafficAndWithdrawsOnNewOccupancyOrLostEvidence()
    {
        TaxiNodeId P(int i) => new(TaxiNodeKind.Point, i);
        TaxiNodeId S(int i) => new(TaxiNodeKind.Stand, i);
        LocalTcTaxiPreviewNode N(TaxiNodeId id, double x, double y, TaxiStop stop = TaxiStop.Normal)
            => new(id, stop, new(x,y), id.ToString());
        var map = new AirportGroundMap("TST1", new(0,0),
            [new("runway-0", AirportMapLayerKind.Runways, "test", AirportGroundShape.Polygon,
                "synthetic", Now, true, [new(-500,-15),new(500,-15),new(500,15),new(-500,15)]),
             new("taxipath-0", AirportMapLayerKind.Taxiways, "A", AirportGroundShape.Polyline,
                "synthetic", Now, true, [new(100,200),new(300,200)]),
             new("stand-0", AirportMapLayerKind.Stands, "S0", AirportGroundShape.Point,
                "synthetic", Now, true, [new(100,300)]),
             new("stand-1", AirportMapLayerKind.Stands, "S1", AirportGroundShape.Point,
                "synthetic", Now, true, [new(300,300)])], [], []);
        var graph = LocalTcTaxiPreviewGraph.Create(map,
            [N(P(0),100,200), N(P(1),300,200), N(S(0),100,300), N(S(1),300,300),
             N(P(2),400,200,TaxiStop.HoldShort)],
            [new(0,P(0),P(1),"A",false),new(1,P(0),S(0),"B",false),
             new(2,P(1),S(1),"C",false),new(3,P(1),P(2),"A",false)]);
        Assert.IsNotNull(graph);
        var geometry = new HostAirportFacilityGeometryResult(true,"complete","test",map,"TST1",null,
            new Dictionary<string,double> { ["stand-0"] = 30, ["stand-1"] = 30 }) { TaxiPreview = graph };
        var airport = new HostCurrentAirportObservation(HostCurrentAirportState.FacilityIdentified,
            null, "Test", "TST1", null, null, 0, Now, "Synthetic", [], [], []);
        var workspace = new HostAirportGroundMapWorkspace(() => Now, _ => 0.5);
        const string json = """{"type":"telemetry","source":"MSFS2024_SIMCONNECT","generation":1,"seq":2,"flightSequence":1,"paused":false,"onGround":true,"lat":0.00180874,"lon":0.00134747}""";
        var target = new BridgeTrafficTarget(10,1,1,null,null,null,null,300/110574.0,100/111319.0,
            0,0,0,true,0,0,0,1,0);
        var traffic = new BridgeTrafficObservation(Process,1,1,2,100000,0,1,2,2,1,1,0,0,
            true,true,false,false,"complete",[target],System.Diagnostics.Stopwatch.GetTimestamp());
        var bridge = Bridge(json) with { Traffic = traffic };
        Assert.IsTrue(workspace.LoadLiveGeometry(geometry, GroundMapLiveKey.Read(bridge, airport)).Succeeded);
        Assert.IsTrue(workspace.GetState(bridge, airport).CanPlanArrival);
        var route = workspace.PlanArrivalPreview(bridge, airport);
        Assert.IsNotNull(route);
        Assert.AreEqual(S(1), route.Destination);
        Assert.IsNotNull(workspace.GetState(bridge, airport).ActiveArrivalPreview);
        var nowOccupied = bridge with { Traffic = traffic with { Targets = [target with { Longitude = 300/111319.0 }] } };
        Assert.IsNull(workspace.GetState(nowOccupied, airport).ActiveArrivalPreview);
        Assert.IsNull(workspace.PlanArrivalPreview(bridge with { Traffic = traffic with { IsComplete = false } }, airport));
        Assert.IsNull(workspace.PlanArrivalPreview(bridge with { Traffic = traffic with { Generation = 2 } }, airport));
        Assert.IsNotNull(workspace.PlanArrivalPreview(bridge, airport));
        Assert.IsNull(workspace.GetState(bridge with { Traffic = null }, airport).ActiveArrivalPreview);
        Assert.IsNotNull(workspace.PlanArrivalPreview(bridge, airport));
        Assert.IsNull(workspace.GetState(bridge with { IsConnected = false }, airport).ActiveArrivalPreview);
    }
}
