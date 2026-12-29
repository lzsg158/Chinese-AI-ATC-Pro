using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AirportGround3DTests
{
    private static readonly DateTimeOffset Observed = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly AirportGround3DParameters OperatorDimensions = new(40, 20, 24, 2);

    // Pure test coordinates in metres; no actual airport geometry or default input values.
    private static AirportGroundFeature Feature(string id, AirportMapLayerKind layer, AirportGroundShape shape,
        params AirportGroundPoint[] points) => new(id, layer, id, shape, "test fixture only", Observed, true, points);

    private static AirportGroundMap Map(params AirportGroundFeature[] features) =>
        new("TEST-ONLY", new(0, 0), features, [], []);

    private static AirportGroundFeature Runway() =>
        Feature("R", AirportMapLayerKind.Runways, AirportGroundShape.Polyline, new(0, 0), new(100, 0));

    private static AirportGroundFeature ConcaveApron(bool reversed = false)
    {
        AirportGroundPoint[] points = [new(0, 0), new(100, 0), new(100, 20), new(20, 20), new(20, 100), new(0, 100)];
        return Feature("A", AirportMapLayerKind.Aprons, AirportGroundShape.Polygon,
            reversed ? points.Reverse().ToArray() : points);
    }

    [TestMethod]
    public void RunwayStripUsesOperatorWidthAndThicknessWithClosedOutwardMesh()
    {
        var scene = AirportGround3DBuilder.Build(Map(Runway()), OperatorDimensions);
        Assert.IsTrue(scene.HasGeometry);
        var mesh = scene.Meshes.Single();
        Assert.AreEqual(8, mesh.Vertices.Count);
        Assert.AreEqual(36, mesh.TriangleIndices.Count);
        Assert.AreEqual(0, mesh.Vertices.Min(p => p.East), .000001);
        Assert.AreEqual(100, mesh.Vertices.Max(p => p.East), .000001);
        Assert.AreEqual(-20, mesh.Vertices.Min(p => p.North), .000001);
        Assert.AreEqual(20, mesh.Vertices.Max(p => p.North), .000001);
        Assert.AreEqual(-2, mesh.Vertices.Min(p => p.Up), .000001);
        Assert.AreEqual(0, mesh.Vertices.Max(p => p.Up), .000001);
        Assert.AreEqual(40d, mesh.AppliedWidthMeters!.Value);
        Assert.AreEqual(2d, mesh.VisualThicknessMeters);
        Assert.AreEqual("test fixture only", mesh.GeometrySource);
        Assert.AreEqual(Observed, mesh.ObservedAtUtc);
        Assert.AreEqual(AirportGround3DBuilder.OperatorDimensionSource, mesh.DimensionSource);
        AssertClosedAndValid(mesh);
        Assert.AreEqual(4000, TopArea(mesh), .000001);
        Assert.AreEqual(8000, SignedVolume(mesh), .000001);
    }

    [TestMethod]
    public void BentTaxiwayUsesSegmentWidthsAndAnOutsideBevelJoin()
    {
        var taxi = Feature("T", AirportMapLayerKind.Taxiways, AirportGroundShape.Polyline,
            new(0, 0), new(100, 0), new(100, 100));
        var mesh = AirportGround3DBuilder.Build(Map(taxi), OperatorDimensions).Meshes.Single();
        // Two rectangular prisms and one triangular bevel prism, not a surveyed union.
        Assert.AreEqual(22, mesh.Vertices.Count);
        Assert.AreEqual(32, mesh.TriangleIndices.Count / 3);
        Assert.AreEqual(20d, mesh.AppliedWidthMeters!.Value);
        Assert.AreEqual(-10, mesh.Vertices.Min(p => p.North), .000001);
        Assert.AreEqual(110, mesh.Vertices.Max(p => p.East), .000001);
        Assert.IsTrue(mesh.Vertices.Any(p => p == new AirportGround3DPoint(100, -10, 0)));
        Assert.IsTrue(mesh.Vertices.Any(p => p == new AirportGround3DPoint(110, 0, 0)));
        AssertClosedAndValid(mesh);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ConcavePolygonTriangulationKeepsFootprintAreaAndWinding(bool reverse)
    {
        var feature = ConcaveApron(reverse);
        var mesh = AirportGround3DBuilder.Build(Map(feature), new(VisualThicknessMeters: 3)).Meshes.Single();
        Assert.IsNull(mesh.AppliedWidthMeters);
        Assert.AreEqual(12, mesh.Vertices.Count);
        Assert.AreEqual(20, mesh.TriangleIndices.Count / 3);
        Assert.AreEqual(3600, TopArea(mesh), .000001);
        Assert.AreEqual(10800, SignedVolume(mesh), .000001);
        AssertClosedAndValid(mesh);
        foreach (var (a, b, c) in Triangles(mesh).Where(t => t.A.Up == 0 && t.B.Up == 0 && t.C.Up == 0))
        {
            var east = (a.East + b.East + c.East) / 3;
            var north = (a.North + b.North + c.North) / 3;
            Assert.IsTrue(east <= 20 || north <= 20, "Triangle must not fill the missing concave corner.");
        }
    }

    [TestMethod]
    public void CollinearIntermediatePolygonVertexDoesNotChangeArea()
    {
        var apron = Feature("A", AirportMapLayerKind.Aprons, AirportGroundShape.Polygon,
            new(0, 0), new(50, 0), new(100, 0), new(100, 100), new(0, 100));
        var mesh = AirportGround3DBuilder.Build(Map(apron), OperatorDimensions).Meshes.Single();
        Assert.AreEqual(8, mesh.Vertices.Count);
        Assert.AreEqual(10000, TopArea(mesh), .000001);
        AssertClosedAndValid(mesh);
    }

    [TestMethod]
    public void PointStandNeedsExplicitSideAndPolygonStandUsesOriginalBoundary()
    {
        var point = Feature("S", AirportMapLayerKind.Stands, AirportGroundShape.Point, new AirportGroundPoint(30, 50));
        var polygon = Feature("P", AirportMapLayerKind.Stands, AirportGroundShape.Polygon,
            new(60, 0), new(90, 0), new(90, 10), new(60, 10));
        var map = Map(point, polygon);
        var partial = AirportGround3DBuilder.Build(map, new(VisualThicknessMeters: 1));
        Assert.AreEqual("P", partial.Meshes.Single().FeatureId);
        Assert.IsNull(partial.Meshes[0].AppliedWidthMeters);
        Assert.IsTrue(partial.Issues.Any(i => i.Code == "WIDTH_REQUIRED"));
        var scene = AirportGround3DBuilder.Build(map, OperatorDimensions);
        var block = scene.Meshes.Single(m => m.FeatureId == "S");
        Assert.AreEqual(18, block.Vertices.Min(v => v.East), .000001);
        Assert.AreEqual(42, block.Vertices.Max(v => v.East), .000001);
        Assert.AreEqual(38, block.Vertices.Min(v => v.North), .000001);
        Assert.AreEqual(62, block.Vertices.Max(v => v.North), .000001);
        Assert.AreEqual(576, TopArea(block), .000001);
        Assert.AreEqual(300, TopArea(scene.Meshes.Single(m => m.FeatureId == "P")), .000001);
        foreach (var mesh in scene.Meshes) AssertClosedAndValid(mesh);
    }

    [TestMethod]
    public void NoThicknessOrMissingWidthsNeverCreatesDefaultSolids()
    {
        var map = Map(Runway());
        Assert.AreEqual("THICKNESS_REQUIRED", AirportGround3DBuilder.Build(map, new(40, 20, 24)).Issues.Single().Code);
        var noWidth = AirportGround3DBuilder.Build(map, new(VisualThicknessMeters: 1));
        Assert.IsFalse(noWidth.HasGeometry);
        Assert.IsTrue(noWidth.Issues.Any(i => i.Code == "WIDTH_REQUIRED"));
        Assert.IsTrue(noWidth.Issues.Any(i => i.Code == "NO_3D_GEOMETRY"));
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(-1.0)]
    [DataRow(0.049)]
    [DataRow(501.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void InvalidWidthRejectsEntireScene(double width)
    {
        var result = AirportGround3DBuilder.Build(Map(Runway(), ConcaveApron()), new(width, 20, 24, 2));
        Assert.IsFalse(result.HasGeometry);
        Assert.AreEqual("DIMENSIONS_INVALID", result.Issues.Single().Code);
    }

    [TestMethod]
    [DataRow(0.0)]
    [DataRow(51.0)]
    [DataRow(double.NegativeInfinity)]
    public void InvalidThicknessRejectsEntireScene(double thickness)
    {
        var result = AirportGround3DBuilder.Build(Map(ConcaveApron()), new(VisualThicknessMeters: thickness));
        Assert.IsFalse(result.HasGeometry);
        Assert.AreEqual("DIMENSIONS_INVALID", result.Issues.Single().Code);
    }

    [TestMethod]
    public void UnreliableGeometryIsExcludedEvenWhenDimensionsAreSupplied()
    {
        var unreliable = Runway() with { GeometryReliable = false };
        Assert.IsFalse(AirportGround3DBuilder.Build(Map(unreliable), OperatorDimensions).HasGeometry);
        var scene = AirportGround3DBuilder.Build(Map(unreliable, ConcaveApron()), OperatorDimensions);
        Assert.AreEqual("A", scene.Meshes.Single().FeatureId);
        Assert.IsTrue(scene.Issues.Any(i => i.Code == "GEOMETRY_UNRELIABLE"));
        Assert.IsFalse(AirportGround3DBuilder.Build(null, OperatorDimensions).HasGeometry);
    }

    [TestMethod]
    [DataRow("duplicate")]
    [DataRow("self-crossing")]
    [DataRow("zero-area")]
    [DataRow("wrong-shape")]
    [DataRow("nan")]
    [DataRow("outside")]
    [DataRow("expanded-outside")]
    public void MalformedDirectInputCannotCreateMesh(string kind)
    {
        var feature = kind switch
        {
            "duplicate" => Runway() with { Points = [new(0, 0), new(0, 0)] },
            "self-crossing" => ConcaveApron() with { Points = [new(0, 0), new(100, 100), new(0, 100), new(80, 0)] },
            "zero-area" => ConcaveApron() with { Points = [new(0, 0), new(10, 0), new(20, 0)] },
            "wrong-shape" => Runway() with { Shape = AirportGroundShape.Point },
            "nan" => Runway() with { Points = [new(0, 0), new(double.NaN, 0)] },
            "outside" => Runway() with { Points = [new(0, 0), new(21_000, 0)] },
            _ => Runway() with { Points = [new(19_999, 0), new(19_999, 1)] }
        };
        var scene = AirportGround3DBuilder.Build(Map(feature), OperatorDimensions);
        Assert.IsFalse(scene.HasGeometry, kind);
        Assert.IsTrue(scene.Issues.Any(i => i.Code is "MESH_INVALID" or "GEOMETRY_INVALID"));
    }

    [TestMethod]
    public void BoundedMeshBudgetFailsClosedInsteadOfReturningTruncatedScene()
    {
        var points = Enumerable.Range(0, 100).Select(i => new AirportGroundPoint(i * 10, 0)).ToArray();
        var features = Enumerable.Range(0, 400)
            .Select(i => Feature($"R{i}", AirportMapLayerKind.Runways, AirportGroundShape.Polyline, points)).ToArray();
        var scene = AirportGround3DBuilder.Build(Map(features), OperatorDimensions);
        Assert.IsFalse(scene.HasGeometry);
        Assert.AreEqual("MESH_LIMIT", scene.Issues.Single().Code);
    }

    [TestMethod]
    public void CameraFitProjectsAllVerticesAndProducesOrthogonalPose()
    {
        var scene = AirportGround3DBuilder.Build(Map(Runway(), ConcaveApron()), OperatorDimensions);
        var camera = AirportGround3DCamera.Fit(scene, 800d / 450);
        foreach (var point in scene.Meshes.SelectMany(m => m.Vertices))
        {
            var p = camera.Project(point, 800, 450)!.Value;
            Assert.IsTrue(p.X is >= 0 and <= 800 && p.Y is >= 0 and <= 450);
        }
        var pose = camera.Pose();
        var look = pose.LookDirection;
        var up = pose.UpDirection;
        Assert.AreEqual(0, look.East * up.East + look.North * up.North + look.Up * up.Up, .000001);
        Assert.AreEqual(1, Math.Sqrt(up.East * up.East + up.North * up.North + up.Up * up.Up), .000001);
        Assert.AreEqual(camera.CenterEast, pose.Position.East + look.East, .000001);
        Assert.AreEqual(camera.CenterNorth, pose.Position.North + look.North, .000001);
        Assert.AreEqual(0, pose.Position.Up + look.Up, .000001);
    }

    [TestMethod]
    public void CameraTopNorthUpFunctionalOrbitAndZoomAreDeterministicAndBounded()
    {
        var camera = AirportGround3DCamera.Fit(AirportGround3DBuilder.Build(Map(Runway()), OperatorDimensions), 1);
        var top = camera.Top();
        Assert.AreEqual(90d, top.ElevationDegrees);
        var origin = top.Project(new(top.CenterEast, top.CenterNorth, 0), 600, 600)!.Value;
        Assert.AreEqual(300, origin.X, .000001);
        Assert.AreEqual(300, origin.Y, .000001);
        var north = top.Project(new(top.CenterEast, top.CenterNorth + 10, 0), 600, 600)!.Value;
        Assert.IsTrue(north.Y < origin.Y);
        Assert.AreEqual(45d, top.Operational().ElevationDegrees);
        var turn = camera.Orbit(-15, -1000);
        Assert.AreEqual(345d, turn.AzimuthDegrees);
        Assert.AreEqual(AirportGround3DCamera.MinElevationDegrees, turn.ElevationDegrees);
        Assert.AreEqual(90d, turn.Orbit(20, 1000).ElevationDegrees);
        Assert.AreEqual(5d, turn.Orbit(20, 1000).AzimuthDegrees);
        Assert.AreEqual(AirportGround3DCamera.MinWidthMeters, turn.Zoom(1e-20).WidthMeters);
        Assert.AreEqual(AirportGround3DCamera.MaxWidthMeters, turn.Zoom(1e20).WidthMeters);
        Assert.AreEqual(turn, turn.Zoom(double.NaN));
        Assert.AreEqual(turn, turn.Orbit(double.PositiveInfinity, 0));
        Assert.IsNull(turn.Project(new(double.NaN, 0, 0), 600, 600));
        Assert.IsNull(turn.Project(new(0, 0, 0), 0, 600));
    }

    [TestMethod]
    public void PanKeepsScreenTranslationAtObliqueRotatedViewAndBoundsCenter()
    {
        var camera = AirportGround3DCamera.Fit(AirportGround3DBuilder.Build(Map(Runway()), OperatorDimensions), 1)
            .Orbit(37, -15);
        var point = new AirportGround3DPoint(45, 3, 0);
        var before = camera.Project(point, 800, 600)!.Value;
        var after = camera.Pan(37, -25, 800).Project(point, 800, 600)!.Value;
        Assert.AreEqual(before.X + 37, after.X, .000001);
        Assert.AreEqual(before.Y - 25, after.Y, .000001);
        var bound = camera.Pan(1e9, 1e9, 800);
        Assert.IsTrue(Math.Abs(bound.CenterEast) <= 40_000 && Math.Abs(bound.CenterNorth) <= 40_000);
        Assert.AreEqual(camera, camera.Pan(double.NaN, 0, 800));
    }

    private static IEnumerable<(AirportGround3DPoint A, AirportGround3DPoint B, AirportGround3DPoint C)> Triangles(AirportGround3DMesh mesh)
    {
        for (var i = 0; i < mesh.TriangleIndices.Count; i += 3)
            yield return (mesh.Vertices[mesh.TriangleIndices[i]], mesh.Vertices[mesh.TriangleIndices[i + 1]],
                mesh.Vertices[mesh.TriangleIndices[i + 2]]);
    }

    private static double TopArea(AirportGround3DMesh mesh) => Triangles(mesh)
        .Where(t => t.A.Up == 0 && t.B.Up == 0 && t.C.Up == 0)
        .Sum(t => ((t.B.East - t.A.East) * (t.C.North - t.A.North)
            - (t.B.North - t.A.North) * (t.C.East - t.A.East)) / 2);

    private static double SignedVolume(AirportGround3DMesh mesh) => Triangles(mesh)
        .Sum(t => (t.A.East * (t.B.North * t.C.Up - t.B.Up * t.C.North)
            + t.A.North * (t.B.Up * t.C.East - t.B.East * t.C.Up)
            + t.A.Up * (t.B.East * t.C.North - t.B.North * t.C.East)) / 6);

    private static void AssertClosedAndValid(AirportGround3DMesh mesh)
    {
        Assert.AreEqual(0, mesh.TriangleIndices.Count % 3);
        Assert.IsTrue(mesh.Vertices.All(v => double.IsFinite(v.East) && double.IsFinite(v.North) && double.IsFinite(v.Up)));
        Assert.IsTrue(mesh.TriangleIndices.All(i => i >= 0 && i < mesh.Vertices.Count));
        var edges = new Dictionary<(int, int), int>();
        for (var i = 0; i < mesh.TriangleIndices.Count; i += 3)
            for (var k = 0; k < 3; k++)
            {
                var a = mesh.TriangleIndices[i + k];
                var b = mesh.TriangleIndices[i + (k + 1) % 3];
                Assert.AreNotEqual(a, b);
                var key = (Math.Min(a, b), Math.Max(a, b));
                edges[key] = edges.GetValueOrDefault(key) + 1;
            }
        Assert.IsTrue(edges.Values.All(count => count == 2));
        Assert.IsTrue(Triangles(mesh).All(t =>
        {
            var a = t.A; var b = t.B; var c = t.C;
            var x = (b.North - a.North) * (c.Up - a.Up) - (b.Up - a.Up) * (c.North - a.North);
            var y = (b.Up - a.Up) * (c.East - a.East) - (b.East - a.East) * (c.Up - a.Up);
            var z = (b.East - a.East) * (c.North - a.North) - (b.North - a.North) * (c.East - a.East);
            return x * x + y * y + z * z > 0;
        }));
    }
}
