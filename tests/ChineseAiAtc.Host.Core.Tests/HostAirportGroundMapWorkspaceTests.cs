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
}
