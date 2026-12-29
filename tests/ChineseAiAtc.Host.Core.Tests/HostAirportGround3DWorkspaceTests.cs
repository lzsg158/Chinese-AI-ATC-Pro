using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAirportGround3DWorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Process = Guid.Parse("539f4d49-f9bc-41fc-834a-cb74c20f0b7b");

    // Structural test-only coordinates, never bundled with the product.
    private const string Document = """
        {"version":1,"airportRecordId":"TEST-ONLY","reference":{"latitudeDegrees":0,"longitudeDegrees":0},
          "features":[
            {"featureId":"R","name":"R-TEST","layer":"Runways","shape":"Polyline","source":"test source",
             "observedAtUtc":"2026-12-01T00:00:00Z","geometryReliable":true,
             "coordinates":[{"latitudeDegrees":0,"longitudeDegrees":0},{"latitudeDegrees":0,"longitudeDegrees":0.005}]},
            {"featureId":"T","name":"T-TEST","layer":"Taxiways","shape":"Polyline","source":"test source",
             "observedAtUtc":"2026-12-01T00:00:00Z","geometryReliable":true,
             "coordinates":[{"latitudeDegrees":0.001,"longitudeDegrees":0},{"latitudeDegrees":0.001,"longitudeDegrees":0.005}]},
            {"featureId":"A","name":"A-TEST","layer":"Aprons","shape":"Polygon","source":"test source",
             "observedAtUtc":"2026-12-01T00:00:00Z","geometryReliable":true,
             "coordinates":[{"latitudeDegrees":0.002,"longitudeDegrees":0},{"latitudeDegrees":0.002,"longitudeDegrees":0.002},
             {"latitudeDegrees":0.003,"longitudeDegrees":0.002},{"latitudeDegrees":0.003,"longitudeDegrees":0}]},
            {"featureId":"S","name":"S-TEST","layer":"Stands","shape":"Point","source":"test source",
             "observedAtUtc":"2026-12-01T00:00:00Z","geometryReliable":true,
             "coordinates":[{"latitudeDegrees":0.0025,"longitudeDegrees":0.001}]},
            {"featureId":"U","name":"U-TEST","layer":"Runways","shape":"Polyline","source":"unreliable fixture",
             "observedAtUtc":"2026-12-01T00:00:00Z","geometryReliable":false,
             "coordinates":[{"latitudeDegrees":0.01,"longitudeDegrees":0},{"latitudeDegrees":0.01,"longitudeDegrees":0.005}]}
          ]}
        """;

    private const string Telemetry = """
        {"type":"telemetry","source":"MSFS2024_SIMCONNECT","generation":1,"seq":2,"paused":false,"lat":0,"lon":0.001}
        """;

    private static BridgeDiagnosticSnapshot Bridge(string json = Telemetry, bool connected = true, Guid? process = null) =>
        new(Process, connected, new(process ?? Process, 1, 2, json), null, null, null);

    private static HostAirportGround3DWorkspace Loaded(Func<BridgeTelemetryObservation, double>? age = null)
    {
        var workspace = new HostAirportGround3DWorkspace(() => Now, age ?? (_ => .5));
        Assert.IsTrue(workspace.LoadJson(Document).Succeeded);
        return workspace;
    }

    private static void ApplyAll(HostAirportGround3DWorkspace workspace) =>
        Assert.IsTrue(workspace.ApplyDimensions("40", "20", "18", "2").Succeeded);

    [TestMethod]
    public void DefaultNoMapAndMissingDimensionsFallbackWithoutInventedGeometry()
    {
        var workspace = new HostAirportGround3DWorkspace(() => Now);
        var empty = workspace.GetState();
        Assert.AreEqual(AirportGroundViewMode.ThreeD, empty.RequestedMode);
        Assert.AreEqual(AirportGroundViewMode.TwoD, empty.EffectiveMode);
        Assert.IsNotNull(empty.FallbackReason);
        Assert.IsNull(empty.GroundMap.Map);
        Assert.IsTrue(workspace.LoadJson(Document).Succeeded);
        var loaded = workspace.GetState();
        Assert.AreEqual(AirportGroundViewMode.TwoD, loaded.EffectiveMode);
        Assert.IsTrue(loaded.GroundMap.CanSave);
        Assert.IsNotNull(loaded.GroundMap.Map);
        Assert.AreEqual(4, loaded.GroundMap.Map.Features.Count);
        Assert.IsFalse(loaded.Scene.HasGeometry);
        Assert.IsNull(loaded.Parameters.RunwayWidthMeters);
        Assert.IsNull(loaded.Parameters.VisualThicknessMeters);
        Assert.IsTrue(loaded.Scene.Issues.Any(i => i.Code == "THICKNESS_REQUIRED"));
    }

    [TestMethod]
    public void ValidatedSameImportBuildsAllFourLayersWithoutUnreliableFeature()
    {
        var workspace = Loaded();
        ApplyAll(workspace);
        var state = workspace.GetState();
        Assert.AreEqual(AirportGroundViewMode.ThreeD, state.EffectiveMode);
        Assert.IsNull(state.FallbackReason);
        Assert.AreEqual(4, state.Scene.Meshes.Count);
        Assert.AreEqual(4, state.Scene.Meshes.Select(m => m.Layer).Distinct().Count());
        Assert.IsFalse(state.Scene.Meshes.Any(m => m.FeatureId == "U"));
        Assert.IsTrue(state.GroundMap.Issues.Any(i => i.Code == "GEOMETRY_MISSING_OR_UNRELIABLE"));
        Assert.AreEqual(40d, state.Scene.Meshes.Single(m => m.FeatureId == "R").AppliedWidthMeters!.Value);
        Assert.AreEqual(20d, state.Scene.Meshes.Single(m => m.FeatureId == "T").AppliedWidthMeters!.Value);
        Assert.AreEqual(18d, state.Scene.Meshes.Single(m => m.FeatureId == "S").AppliedWidthMeters!.Value);
        Assert.IsNull(state.Scene.Meshes.Single(m => m.FeatureId == "A").AppliedWidthMeters);
        Assert.IsTrue(state.Scene.Meshes.All(m => m.GeometrySource == "test source"
            && m.DimensionSource == AirportGround3DBuilder.OperatorDimensionSource));
    }

    [TestMethod]
    public void MissingWidthsCanShowOnlyPolygonWithExplicitThicknessAndWarnings()
    {
        var workspace = Loaded();
        Assert.IsTrue(workspace.ApplyDimensions("", null, "  ", "2").Succeeded);
        var state = workspace.GetState();
        Assert.AreEqual(AirportGroundViewMode.ThreeD, state.EffectiveMode);
        Assert.AreEqual("A", state.Scene.Meshes.Single().FeatureId);
        Assert.AreEqual(3, state.Scene.Issues.Count(i => i.Code == "WIDTH_REQUIRED"));
        Assert.AreEqual(4, state.GroundMap.Map!.Features.Count);
    }

    [TestMethod]
    [DataRow("NaN", "20", "18", "2")]
    [DataRow("0", "20", "18", "2")]
    [DataRow("40", "501", "18", "2")]
    [DataRow("40", "20", "bad", "2")]
    [DataRow("40", "20", "18", "51")]
    public void InvalidOperatorInputClearsPreviouslyAppliedMeshesAndPreserves2D(
        string runway, string taxiway, string stand, string thickness)
    {
        var workspace = Loaded();
        ApplyAll(workspace);
        Assert.IsFalse(workspace.ApplyDimensions(runway, taxiway, stand, thickness).Succeeded);
        var state = workspace.GetState();
        Assert.AreEqual(AirportGroundViewMode.TwoD, state.EffectiveMode);
        Assert.IsTrue(state.GroundMap.CanSave);
        Assert.IsFalse(state.Scene.HasGeometry);
        Assert.IsNotNull(state.FallbackReason);
        Assert.AreEqual("DIMENSIONS_INVALID", state.Scene.Issues.Single().Code);
        Assert.IsNull(state.Parameters.RunwayWidthMeters);
    }

    [TestMethod]
    public void Explicit2DAndInitializationFailureKeepOriginalMapAndRequireRetry()
    {
        var workspace = Loaded();
        ApplyAll(workspace);
        var before = workspace.GetState(Bridge());
        workspace.RequestMode(AirportGroundViewMode.TwoD);
        var manual = workspace.GetState(Bridge());
        Assert.AreEqual(AirportGroundViewMode.TwoD, manual.EffectiveMode);
        Assert.IsNull(manual.FallbackReason);
        Assert.IsNull(manual.OwnshipMarker);
        Assert.IsNotNull(manual.GroundMap.Ownship.Position);
        workspace.RequestMode(AirportGroundViewMode.ThreeD);
        Assert.AreEqual(AirportGroundViewMode.ThreeD, workspace.GetState().EffectiveMode);

        workspace.Report3DRenderFailure(); // deterministic WPF viewport initialization failure notification
        var failed = workspace.GetState(Bridge());
        Assert.AreEqual(AirportGroundViewMode.ThreeD, failed.RequestedMode);
        Assert.AreEqual(AirportGroundViewMode.TwoD, failed.EffectiveMode);
        StringAssert.Contains(failed.FallbackReason!, "初始化或绘制失败");
        Assert.AreSame(before.GroundMap.Map, failed.GroundMap.Map);
        Assert.AreSame(before.Scene, failed.Scene);
        Assert.IsTrue(failed.GroundMap.CanSave);
        Assert.IsNotNull(failed.GroundMap.Ownship.Position);
        Assert.IsNull(failed.OwnshipMarker);
        Assert.AreEqual(AirportGroundViewMode.TwoD, workspace.GetState().EffectiveMode);
        workspace.RequestMode(AirportGroundViewMode.ThreeD);
        Assert.AreEqual(AirportGroundViewMode.ThreeD, workspace.GetState().EffectiveMode);
    }

    [TestMethod]
    public void MapReloadAndDimensionEditClearPreviousMeshAndInvalidJsonClears2D()
    {
        var workspace = Loaded();
        ApplyAll(workspace);
        workspace.ClearDimensions();
        Assert.AreEqual(AirportGroundViewMode.TwoD, workspace.GetState().EffectiveMode);
        ApplyAll(workspace);
        Assert.IsTrue(workspace.LoadJson(Document).Succeeded);
        Assert.IsFalse(workspace.GetState().Scene.HasGeometry);
        Assert.IsNull(workspace.GetState().Parameters.VisualThicknessMeters);
        ApplyAll(workspace);
        Assert.IsFalse(workspace.LoadJson(Document.Replace("\"version\":1", "\"version\":1,\"extra\":4")).Succeeded);
        var failed = workspace.GetState();
        Assert.IsNull(failed.GroundMap.Map);
        Assert.IsFalse(failed.GroundMap.CanSave);
        Assert.IsFalse(failed.Scene.HasGeometry);
        Assert.AreEqual(AirportGroundViewMode.TwoD, failed.EffectiveMode);
    }

    [TestMethod]
    public void NoReliableGeometryFallbackEvenWithValidDimensions()
    {
        var workspace = new HostAirportGround3DWorkspace(() => Now);
        Assert.IsTrue(workspace.LoadJson(Document.Replace("\"geometryReliable\":true", "\"geometryReliable\":false")).Succeeded);
        Assert.IsFalse(workspace.ApplyDimensions("40", "20", "18", "2").Succeeded);
        var state = workspace.GetState(Bridge());
        Assert.AreEqual(AirportGroundViewMode.TwoD, state.EffectiveMode);
        Assert.IsFalse(state.Scene.HasGeometry);
        Assert.AreEqual(0, state.GroundMap.Map!.Features.Count);
        Assert.IsNull(state.OwnshipMarker);
        Assert.AreEqual(GroundMapOwnshipStatus.NoGeometry, state.GroundMap.Ownship.Status);
    }

    [TestMethod]
    public void OwnshipUsesExactlyValidated2DProjectionAndDisappearsOnLossExpiryOrInvalidSample()
    {
        var age = .5;
        var workspace = Loaded(_ => age);
        ApplyAll(workspace);
        var live = workspace.GetState(Bridge());
        var actual = live.GroundMap.Ownship.Position!.Value;
        Assert.AreEqual(new AirportGround3DPoint(actual.EastMeters, actual.NorthMeters, 0), live.OwnshipMarker!.Value);
        var sameScene = workspace.GetState(Bridge());
        Assert.AreSame(live.Scene, sameScene.Scene);
        Assert.IsNull(workspace.GetState().OwnshipMarker);
        Assert.IsNull(workspace.GetState(Bridge(connected: false)).OwnshipMarker);
        Assert.IsNull(workspace.GetState(Bridge(process: Guid.Empty)).OwnshipMarker);
        Assert.IsNull(workspace.GetState(Bridge(Telemetry.Replace("\"paused\":false", "\"paused\":true"))).OwnshipMarker);
        Assert.IsNull(workspace.GetState(Bridge(Telemetry.Replace("\"lon\":0.001", "\"lon\":1"))).OwnshipMarker);
        age = 2.01;
        Assert.IsNull(workspace.GetState(Bridge()).OwnshipMarker);
        Assert.AreEqual(AirportGroundViewMode.ThreeD, workspace.GetState(Bridge()).EffectiveMode);
    }

    [TestMethod]
    public void FileImportAndSaveKeepOriginalStrict2DDocumentWithoutDisplayDimensionsOrTelemetry()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var source = Path.Combine(directory.FullName, "input.json");
            var dest = Path.Combine(directory.FullName, "output.json");
            File.WriteAllText(source, Document);
            var workspace = new HostAirportGround3DWorkspace(() => Now, _ => 0);
            Assert.IsTrue(workspace.LoadFile(source).Succeeded);
            ApplyAll(workspace);
            Assert.IsNotNull(workspace.GetState(Bridge()).OwnshipMarker);
            Assert.IsTrue(workspace.SaveFile(dest).Succeeded);
            Assert.AreEqual(Document, File.ReadAllText(dest));
        }
        finally { directory.Delete(recursive: true); }
    }
}
