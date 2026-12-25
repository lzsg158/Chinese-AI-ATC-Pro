using System.IO;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAirportMapWorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 0, 0, 0, TimeSpan.Zero);

    private static string MapJson(string layer = "Runways", string airport = "AP-1",
        string? observed = null, bool complete = true, string? extraMember = null,
        bool geometryReliable = true, long? east = 1000, long? north = 2000)
    {
        observed ??= Now.AddSeconds(-5).ToString("O");
        var feature = System.Text.Json.JsonSerializer.Serialize(new
        {
            featureId = "F-1",
            layer,
            name = "跑道 18/36",
            airportRecordId = airport,
            eastMm = east,
            northMm = north,
            geometryReliable,
            source = RunwayEvidenceSources.TrustedSimulator,
            observedAtUtc = observed
        });
        var completion = complete ? "true" : "null";
        var extra = extraMember is null ? string.Empty : "," + extraMember;
        return "{\"airportRecordId\":\"AP-1\",\"featureSetComplete\":" + completion +
               ",\"visibleLayers\":[\"Runways\"],\"zoomLevel\":15," +
               "\"features\":[" + feature + "]" + extra + "}";
    }

    [TestMethod]
    public void FreshTrustedFeatureBuildsLayers()
    {
        var result = new HostAirportMapWorkspace().Preview(MapJson(), Now);

        Assert.IsTrue(result.Succeeded, result.Message);
        Assert.IsNotNull(result.Map);
        Assert.AreEqual(AirportMapStatus.Accepted, result.Map!.Status);
        Assert.AreEqual(4, result.Map.Layers.Count);
        var runways = result.Map.Layers.Single(l => l.Layer == AirportMapLayerKind.Runways);
        Assert.IsTrue(runways.Visible);
        Assert.AreEqual(1, runways.Features.Count);
        Assert.AreEqual(1000, runways.Features[0].EastMm);
        Assert.AreEqual(2000, runways.Features[0].NorthMm);
    }

    [TestMethod]
    public void StaleFeatureIsDegradedAndNotPlotted()
    {
        var json = MapJson(observed: Now.AddSeconds(-60).ToString("O"));

        var result = new HostAirportMapWorkspace().Preview(json, Now);

        Assert.IsTrue(result.Succeeded, result.Message);
        Assert.AreEqual(AirportMapStatus.Degraded, result.Map!.Status);
        Assert.IsTrue(result.Map.Issues.Any(i => i.Code == "FEATURES_DEGRADED"));
        Assert.AreEqual(0, result.Map.Layers
            .Single(l => l.Layer == AirportMapLayerKind.Runways).Features.Count);
    }

    [TestMethod]
    public void IncompleteOrInvalidDocumentIsRejected()
    {
        var workspace = new HostAirportMapWorkspace();

        var incomplete = workspace.Preview(MapJson(complete: false), Now);
        var unknown = workspace.Preview(MapJson(extraMember: "\"unknown\":1"), Now);
        var layer = workspace.Preview(MapJson(layer: "Roads"), Now);
        var localTime = workspace.Preview(MapJson(), new DateTimeOffset(2026, 12, 26, 8, 0, 0, TimeSpan.FromHours(8)));

        Assert.IsFalse(incomplete.Succeeded);
        Assert.IsTrue(incomplete.Message.Contains("SET_INCOMPLETE"), incomplete.Message);
        Assert.IsFalse(unknown.Succeeded);
        Assert.IsTrue(unknown.Message.Contains("MAP_JSON_INVALID"), unknown.Message);
        Assert.IsFalse(layer.Succeeded);
        Assert.IsTrue(layer.Message.Contains("MAP_JSON_INVALID"), layer.Message);
        Assert.IsFalse(localTime.Succeeded);
        Assert.IsTrue(localTime.Message.Contains("EVALUATION_TIME_INVALID"), localTime.Message);
    }

    [TestMethod]
    public void UnreliableGeometryIsKeptCoordinateLessAndWrongAirportSkipped()
    {
        var json = MapJson(geometryReliable: false, east: null, north: null);

        var result = new HostAirportMapWorkspace().Preview(json, Now);

        Assert.IsTrue(result.Succeeded, result.Message);
        Assert.AreEqual(AirportMapStatus.Degraded, result.Map!.Status);
        var runways = result.Map.Layers.Single(l => l.Layer == AirportMapLayerKind.Runways);
        Assert.AreEqual(1, runways.Features.Count);
        Assert.IsNull(runways.Features[0].EastMm);
        Assert.IsNull(runways.Features[0].NorthMm);

        var wrongAirport = new HostAirportMapWorkspace().Preview(MapJson(airport: "AP-OTHER"), Now);
        Assert.IsTrue(wrongAirport.Succeeded, wrongAirport.Message);
        Assert.AreEqual(0, wrongAirport.Map!.Layers
            .Single(l => l.Layer == AirportMapLayerKind.Runways).Features.Count);
    }

    [TestMethod]
    public void FilePreviewReadsJsonAndReportsMissingPath()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, MapJson());
            var workspace = new HostAirportMapWorkspace();

            var loaded = workspace.PreviewFile(path, Now);
            var missing = workspace.PreviewFile(" ", Now);

            Assert.IsTrue(loaded.Succeeded, loaded.Message);
            Assert.IsFalse(missing.Succeeded);
            Assert.IsTrue(missing.Message.Contains("MAP_FILE_PATH"), missing.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
