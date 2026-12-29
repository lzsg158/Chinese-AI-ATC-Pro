using System.Text.Json.Nodes;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AirportGroundMapTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 0, 0, 0, TimeSpan.Zero);

    // Synthetic coordinates and labels for structural tests only; never bundled as airport data.
    private static JsonObject Fixture() => new()
    {
        ["version"] = 1, ["airportRecordId"] = "TEST-ONLY",
        ["reference"] = Coordinate(0, 0),
        ["features"] = new JsonArray(
            Feature("R", "Runways", "Polyline", Coordinate(0, 0), Coordinate(0, .004)),
            Feature("T", "Taxiways", "Polyline", Coordinate(0, .001), Coordinate(.001, .001), Coordinate(.002, .002)),
            Feature("A", "Aprons", "Polygon", Coordinate(.001, 0), Coordinate(.001, .001),
                Coordinate(.002, .001), Coordinate(.002, 0)),
            Feature("S", "Stands", "Point", Coordinate(.001, .0005)),
            Feature("S2", "Stands", "Polygon", Coordinate(.001, .002), Coordinate(.001, .0022),
                Coordinate(.0012, .0022), Coordinate(.0012, .002)))
    };

    private static JsonObject Feature(string id, string layer, string shape, params JsonObject[] coordinates) => new()
    {
        ["featureId"] = id, ["layer"] = layer, ["name"] = id, ["shape"] = shape,
        ["source"] = "synthetic unit test only", ["observedAtUtc"] = "2026-12-01T01:00:00Z",
        ["geometryReliable"] = true, ["coordinates"] = new JsonArray(coordinates)
    };

    private static JsonObject Coordinate(double lat, double lon) => new()
    {
        ["latitudeDegrees"] = lat, ["longitudeDegrees"] = lon
    };

    private static JsonArray Features(JsonObject doc) => doc["features"]!.AsArray();
    private static JsonObject First(JsonObject doc) => Features(doc)[0]!.AsObject();
    private static AirportGroundMapImportResult Parse(JsonObject doc) => AirportGroundMapJson.Parse(doc.ToJsonString(), Now);

    [TestMethod]
    public void ValidGeometryIncludesEveryLayerAndBothStandShapes()
    {
        var result = Parse(Fixture());
        Assert.IsTrue(result.Succeeded, string.Join(" ", result.Issues.Select(i => i.Message)));
        var map = result.Map!;
        Assert.AreEqual(AirportMapStatus.Accepted, map.Status);
        Assert.AreEqual(5, map.Features.Count);
        Assert.AreEqual(4, map.Layers.Count);
        Assert.IsTrue(map.Layers.All(l => !l.HasMissingGeometry));
        Assert.IsTrue(map.Features.All(f => f.GeometryReliable && f.Source == "synthetic unit test only"
            && f.ObservedAtUtc == new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.Zero)));
        Assert.AreEqual(AirportGroundShape.Polyline, map.Features[0].Shape);
        Assert.AreEqual(2, map.Features[0].Points.Count);
        Assert.AreEqual(445.28, map.Features[0].Points[1].EastMeters, .1);
        Assert.AreEqual(0, map.Features[0].Points[1].NorthMeters, .001);
        Assert.AreEqual(AirportGroundShape.Polygon, map.Features[2].Shape);
        Assert.AreEqual(4, map.Features[2].Points.Count);
        Assert.AreEqual(AirportGroundShape.Point, map.Features[3].Shape);
        Assert.AreEqual(AirportGroundShape.Polygon, map.Features[4].Shape);
    }

    [TestMethod]
    [DataRow("unknown-root")]
    [DataRow("unknown-feature")]
    [DataRow("unknown-coordinate")]
    [DataRow("unknown-reference")]
    [DataRow("wrong-case")]
    [DataRow("enum-number")]
    [DataRow("duplicate-root")]
    [DataRow("duplicate-feature")]
    [DataRow("duplicate-coordinate")]
    [DataRow("duplicate-case")]
    [DataRow("duplicate-escaped")]
    [DataRow("malformed")]
    [DataRow("comment")]
    [DataRow("trailing-comma")]
    public void RejectsAmbiguousOrUnknownJson(string kind)
    {
        var doc = Fixture();
        switch (kind)
        {
            case "unknown-root": doc["ownship"] = new JsonObject(); break;
            case "unknown-feature": First(doc)["extra"] = true; break;
            case "unknown-coordinate": First(doc)["coordinates"]![0]!["altitude"] = 0; break;
            case "unknown-reference": doc["reference"]!["source"] = "extra"; break;
            case "wrong-case": doc["Version"] = 1; doc.Remove("version"); break;
            case "enum-number": First(doc)["layer"] = 1; break;
        }
        var json = doc.ToJsonString();
        json = kind switch
        {
            "duplicate-root" => json.Replace("\"version\":1", "\"version\":1,\"version\":1"),
            "duplicate-feature" => json.Replace("\"featureId\":\"R\"", "\"featureId\":\"R\",\"featureId\":\"R\""),
            "duplicate-coordinate" => json.Replace("\"latitudeDegrees\":0", "\"latitudeDegrees\":0,\"latitudeDegrees\":0"),
            "duplicate-case" => json.Replace("\"version\":1", "\"version\":1,\"Version\":1"),
            "duplicate-escaped" => json.Replace("\"version\":1", "\"version\":1,\"ver\\u0073ion\":1"),
            "malformed" => "{",
            "comment" => "/* untrusted */" + json,
            "trailing-comma" => json[..^1] + ",}",
            _ => json
        };
        Assert.IsFalse(AirportGroundMapJson.Parse(json, Now).Succeeded, kind);
    }

    [TestMethod]
    [DataRow("source")]
    [DataRow("observedAtUtc")]
    [DataRow("name")]
    [DataRow("featureId")]
    public void MissingProvenanceOrIdentityRejectsFile(string member)
    {
        var doc = Fixture();
        First(doc).Remove(member);
        Assert.IsFalse(Parse(doc).Succeeded);
    }

    [TestMethod]
    [DataRow("2026-12-01T00:00:00")]
    [DataRow("2026-12-01T00:00:00+08:00")]
    [DataRow("2026-12-30T00:00:00Z")]
    [DataRow("2026-13-01T00:00:00Z")]
    public void InvalidOrFutureObservationTimeRejectsFile(string observed)
    {
        var doc = Fixture();
        First(doc)["observedAtUtc"] = observed;
        Assert.IsFalse(Parse(doc).Succeeded);
    }

    [TestMethod]
    [DataRow("short-line")]
    [DataRow("repeat-line")]
    [DataRow("shape-mismatch")]
    [DataRow("collinear-polygon")]
    [DataRow("crossing-polygon")]
    [DataRow("closed-duplicate")]
    [DataRow("reverse-edge")]
    [DataRow("point-multiple")]
    [DataRow("huge-stand")]
    [DataRow("duplicate-id")]
    [DataRow("unknown-layer")]
    public void RejectsMalformedGeometryAndInvalidFeatureIdentity(string kind)
    {
        var doc = Fixture();
        var features = Features(doc);
        switch (kind)
        {
            case "short-line": First(doc)["coordinates"] = new JsonArray(Coordinate(0, 0)); break;
            case "repeat-line": First(doc)["coordinates"] = new JsonArray(Coordinate(0, 0), Coordinate(0, 0)); break;
            case "shape-mismatch": First(doc)["shape"] = "Polygon"; break;
            case "collinear-polygon": features[2]!["coordinates"] = new JsonArray(Coordinate(0, 0), Coordinate(0, .001), Coordinate(0, .002)); break;
            case "crossing-polygon": features[2]!["coordinates"] = new JsonArray(Coordinate(0, 0), Coordinate(.002, .002), Coordinate(0, .002), Coordinate(.001, 0)); break;
            case "closed-duplicate": features[2]!["coordinates"]!.AsArray().Add(Coordinate(.001, 0)); break;
            case "reverse-edge": features[2]!["coordinates"] = new JsonArray(Coordinate(0, 0), Coordinate(0, .002), Coordinate(0, .001), Coordinate(.001, 0)); break;
            case "point-multiple": features[3]!["coordinates"]!.AsArray().Add(Coordinate(0, 0)); break;
            case "huge-stand": features[4]!["coordinates"] = new JsonArray(Coordinate(0, 0), Coordinate(0, .01), Coordinate(.01, 0)); break;
            case "duplicate-id": features[1]!["featureId"] = "r"; break;
            case "unknown-layer": First(doc)["layer"] = "Unknown"; break;
        }
        Assert.IsFalse(Parse(doc).Succeeded, kind);
    }

    [TestMethod]
    [DataRow("missing")]
    [DataRow("false")]
    public void UnreliableOrUnknownGeometryNeverEntersMap(string reliability)
    {
        var doc = Fixture();
        if (reliability == "false")
            First(doc)["geometryReliable"] = false;
        else
            First(doc).Remove("geometryReliable");
        var result = Parse(doc);
        Assert.IsTrue(result.Succeeded);
        Assert.AreEqual(AirportMapStatus.Degraded, result.Map!.Status);
        Assert.IsFalse(result.Map.Features.Any(f => f.FeatureId == "R"));
        Assert.AreEqual(0, result.Map.Layers.Single(l => l.Layer == AirportMapLayerKind.Runways).PlottableCount);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "GEOMETRY_MISSING_OR_UNRELIABLE"));
        Assert.IsTrue(result.Issues.Any(i => i.Code == "LAYER_MISSING"));
    }

    [TestMethod]
    public void ExplicitNullReliabilityAndMissingCoordinatesAreBothExcluded()
    {
        var doc = Fixture();
        First(doc)["geometryReliable"] = null;
        Features(doc)[1]!.AsObject().Remove("coordinates");
        Features(doc)[2]!["coordinates"] = new JsonArray();
        var result = Parse(doc);
        Assert.IsTrue(result.Succeeded);
        Assert.AreEqual(AirportMapStatus.Degraded, result.Map!.Status);
        Assert.AreEqual(2, result.Map.Features.Count);
        Assert.AreEqual(3, result.Issues.Count(i => i.Code == "GEOMETRY_MISSING_OR_UNRELIABLE"));
    }

    [TestMethod]
    public void EmptyOrMissingSetReportsAllFourLayersMissing()
    {
        foreach (var missing in new[] { true, false })
        {
            var doc = Fixture();
            if (missing) doc.Remove("features");
            else doc["features"] = new JsonArray();
            var map = Parse(doc).Map!;
            Assert.AreEqual(AirportMapStatus.Degraded, map.Status);
            Assert.AreEqual(0, map.Features.Count);
            Assert.AreEqual(4, map.Layers.Count(l => l.HasMissingGeometry));
        }
    }

    [TestMethod]
    [DataRow(90.001, 0.0)]
    [DataRow(-90.001, 0.0)]
    [DataRow(0.0, 180.001)]
    [DataRow(0.0, -180.001)]
    [DataRow(0.0, .19)]
    [DataRow(0.0, 180.0)]
    public void InvalidOrOutOfFrameCoordinatesRejectedEvenWhenUnreliable(double lat, double lon)
    {
        var doc = Fixture();
        First(doc)["geometryReliable"] = false;
        First(doc)["coordinates"]![0] = Coordinate(lat, lon);
        var result = Parse(doc);
        Assert.IsFalse(result.Succeeded);
        Assert.AreEqual("COORDINATE_INVALID", result.Issues[0].Code);
    }

    [TestMethod]
    public void MissingCoordinatesAndNumericOverflowAreRejectedRatherThanDefaultingToZero()
    {
        var doc = Fixture();
        First(doc)["coordinates"]![0]!.AsObject().Remove("longitudeDegrees");
        Assert.IsFalse(Parse(doc).Succeeded);
        var json = Fixture().ToJsonString().Replace("\"latitudeDegrees\":0", "\"latitudeDegrees\":1e999");
        Assert.IsFalse(AirportGroundMapJson.Parse(json, Now).Succeeded);
    }

    [TestMethod]
    public void RejectsInvalidReferenceAndUnsupportedVersion()
    {
        var doc = Fixture();
        doc["reference"] = Coordinate(91, 0);
        Assert.IsFalse(Parse(doc).Succeeded);
        doc = Fixture();
        doc["version"] = 2;
        Assert.IsFalse(Parse(doc).Succeeded);
        doc.Remove("reference");
        Assert.IsFalse(Parse(doc).Succeeded);
    }

    [TestMethod]
    public void SizeAndCollectionLimitsRejectBeforeRendering()
    {
        Assert.AreEqual("MAP_FILE_LIMIT", AirportGroundMapJson.Parse(new string('x', AirportGroundMapJson.MaxInputBytes + 1), Now).Issues[0].Code);
        Assert.AreEqual("MAP_FILE_LIMIT", AirportGroundMapJson.Parse(new string('中', AirportGroundMapJson.MaxInputBytes / 2), Now).Issues[0].Code);
        var doc = Fixture();
        doc["features"] = new JsonArray(new JsonNode?[AirportGroundMapJson.MaxFeatures + 1]);
        Assert.AreEqual("FEATURE_LIMIT", Parse(doc).Issues[0].Code);
        doc = Fixture();
        First(doc)["coordinates"] = new JsonArray(Enumerable.Range(0, AirportGroundMapJson.MaxVerticesPerFeature + 1)
            .Select(_ => Coordinate(0, 0)).ToArray());
        Assert.AreEqual("VERTEX_LIMIT", Parse(doc).Issues[0].Code);
    }

    [TestMethod]
    public void ProjectionBoundaryWrapAndNorthOrientation()
    {
        var origin = new AirportGroundGeoPoint(0, 0);
        Assert.IsTrue(AirportGroundMapProjection.TryProject(origin, new(0, .179), out var east));
        Assert.IsTrue(east.EastMeters is > 19_000 and < 20_000);
        Assert.IsFalse(AirportGroundMapProjection.TryProject(origin, new(0, .181), out _));
        Assert.IsTrue(AirportGroundMapProjection.TryProject(origin, new(.001, 0), out var north));
        Assert.AreEqual(110.57, north.NorthMeters, .1);
        Assert.IsTrue(AirportGroundMapProjection.TryProject(new(0, 179.999), new(0, -179.999), out var wrapped));
        Assert.AreEqual(222.64, wrapped.EastMeters, .1);
        Assert.IsTrue(AirportGroundMapProjection.TryProject(new(90, 180), new(90, -180), out var polar));
        Assert.AreEqual(0, polar.EastMeters, .001);
        Assert.IsFalse(AirportGroundMapProjection.TryProject(origin, new(0, 180), out _));
        Assert.IsFalse(AirportGroundMapProjection.TryProject(origin, new(double.NaN, 0), out _));
        Assert.IsFalse(AirportGroundMapProjection.TryProject(origin, new(0, double.PositiveInfinity), out _));
    }

    [TestMethod]
    public void ViewportFitsZoomsPansAndKeepsMetricScaleAndNorthUp()
    {
        var map = Parse(Fixture()).Map!;
        var view = AirportGroundViewport.Fit(map, 800, 600);
        Assert.IsTrue(map.Features.SelectMany(f => f.Points).All(p =>
        {
            var (x, y) = view.ToScreen(p, 800, 600);
            return x is >= 0 and <= 800 && y is >= 0 and <= 600;
        }));
        var point = map.Features[1].Points[1];
        var screen = view.ToScreen(point, 800, 600);
        var zoomed = view.ZoomAt(2, screen.X, screen.Y, 800, 600);
        var same = zoomed.ToScreen(point, 800, 600);
        Assert.AreEqual(screen.X, same.X, .000001);
        Assert.AreEqual(screen.Y, same.Y, .000001);
        var panned = zoomed.Pan(40, 25).ToScreen(point, 800, 600);
        Assert.AreEqual(screen.X + 40, panned.X, .000001);
        Assert.AreEqual(screen.Y + 25, panned.Y, .000001);
        Assert.IsTrue(view.ToScreen(new(0, 1), 800, 600).Y < view.ToScreen(new(0, 0), 800, 600).Y);
        Assert.IsTrue(view.ScaleBarMeters * view.UnitsPerMeter is > 0 and <= 120.0001);
        Assert.AreEqual(AirportGroundViewport.MaxUnitsPerMeter, view.ZoomAt(1e9, 400, 300, 800, 600).UnitsPerMeter);
        Assert.AreEqual(AirportGroundViewport.MinUnitsPerMeter, view.ZoomAt(1e-9, 400, 300, 800, 600).UnitsPerMeter);
    }
}
