using ChineseAiAtc.Core.Models;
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

    private static HostAirportFacilityGeometryResult Parse(IEnumerable<string> rows) =>
        HostAirportFacilityGeometryService.ParseFacilityLines(rows, "TST1", DateTimeOffset.UtcNow);
}
