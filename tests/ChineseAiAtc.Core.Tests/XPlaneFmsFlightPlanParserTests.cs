using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class XPlaneFmsFlightPlanParserTests
{
    private const string Plan = """
        I
        1100 Version
        CYCLE 2513
        ADEP ZBAA
        ADES ZSSS
        NUMENR 4
        1 ZBAA ADEP 116.000000 40.080278 116.597222
        11 WANGZ DRCT 0.000000 39.500000 116.833333
        11 PIX DRCT 0.000000 31.198056 121.336389
        1 ZSSS ADES 10.000000 31.197778 121.336667
        """;

    [TestMethod]
    public void CompleteFmsParsesHeaderCycleAndRows()
    {
        var result = XPlaneFmsFlightPlanParser.Parse(Plan);

        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.IsNotNull(result.Snapshot);
        Assert.AreEqual("ZBAA", result.Snapshot!.OriginIcao);
        Assert.AreEqual("ZSSS", result.Snapshot.DestinationIcao);
        Assert.AreEqual("2513", result.Snapshot.AiracCycle);
        Assert.IsNull(result.Snapshot.CruiseAltitudeFeet);
        Assert.IsNull(result.Snapshot.DepartureRunway);
        Assert.IsNull(result.Snapshot.ArrivalRunway);
        Assert.AreEqual(4, result.Snapshot.OrderedWaypoints!.Count);
        Assert.AreEqual("WANGZ", result.Snapshot.OrderedWaypoints[1]!.Identifier);
        Assert.AreEqual(39.5, result.Snapshot.OrderedWaypoints[1]!.LatitudeDegrees!.Value, 0.0001);
        StringAssert.Contains(result.Message, "不连接机模");
        Assert.AreEqual(0, result.Issues.Count);
    }

    [TestMethod]
    public void MissingFieldsAndBadRowsAreReportedNotInvented()
    {
        var text = """
            I
            1100 Version
            CYCLE 999
            NUMENR 3
            11 GOOD DRCT 0 10.0 20.0
            11 BADROW
            11 BADLAT DRCT 0 95.0 20.0
            """;
        var result = XPlaneFmsFlightPlanParser.Parse(text);

        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.IsNotNull(result.Snapshot);
        Assert.IsNull(result.Snapshot!.OriginIcao);
        Assert.IsNull(result.Snapshot.DestinationIcao);
        CollectionAssert.Contains(result.Issues.ToList(), "FMS_ORIGIN_MISSING");
        CollectionAssert.Contains(result.Issues.ToList(), "FMS_DESTINATION_MISSING");
        CollectionAssert.Contains(result.Issues.ToList(), "FMS_WAYPOINT_INVALID:6");
        CollectionAssert.Contains(result.Issues.ToList(), "FMS_WAYPOINT_POSITION_INVALID:BADLAT");
        Assert.AreEqual(1, result.Snapshot.OrderedWaypoints!.Count);
        Assert.IsNull(result.Snapshot.CruiseAltitudeFeet);
    }

    [TestMethod]
    public void SouthWestCoordinatesAndDecimalRowsParse()
    {
        var text = """
            I
            1100 Version
            CYCLE 2513
            ADEP YSSY
            ADES KSFO
            NUMENR 2
            1 YSSY ADEP 21.000000 -33.9461 151.1772
            1 KSFO ADES 13.000000 37.618889 -122.375000
            """;
        var result = XPlaneFmsFlightPlanParser.Parse(text);

        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.AreEqual(-33.9461, result.Snapshot!.OrderedWaypoints![0]!.LatitudeDegrees!.Value, 0.0001);
        Assert.AreEqual(151.1772, result.Snapshot.OrderedWaypoints[0]!.LongitudeDegrees!.Value, 0.0001);
        Assert.AreEqual(-122.375, result.Snapshot.OrderedWaypoints[1]!.LongitudeDegrees!.Value, 0.0001);
    }

    [TestMethod]
    public void UnsupportedVersionAndMissingBlocksAreRejected()
    {
        Assert.AreEqual("FMS_EMPTY", XPlaneFmsFlightPlanParser.Parse(" ").Issues[0]);
        Assert.AreEqual("FMS_VERSION_UNSUPPORTED", XPlaneFmsFlightPlanParser.Parse("""
            I
            3 version
            NUMENR 1
            1 ZBAA ADEP 0 40 116
            """).Issues[0]);
        Assert.AreEqual("FMS_NUMENR_MISSING", XPlaneFmsFlightPlanParser.Parse("I\n1100 Version\nADEP ZBAA").Issues[0]);
        Assert.AreEqual("FMS_NUMENR_INVALID", XPlaneFmsFlightPlanParser.Parse("I\n1100 Version\nNUMENR x").Issues[0]);
        Assert.AreEqual("FMS_WAYPOINTS_MISSING", XPlaneFmsFlightPlanParser.Parse("I\n1100 Version\nNUMENR 0").Issues[0]);
    }

    [TestMethod]
    public void CountMismatchIsReportedAndFileLimitsAreChecked()
    {
        var mismatch = """
            I
            1100 Version
            CYCLE 2513
            ADEP ZBAA
            ADES ZSSS
            NUMENR 2
            1 ZBAA ADEP 0 40.0 116.0
            """;
        var result = XPlaneFmsFlightPlanParser.Parse(mismatch);
        Assert.IsTrue(result.IsAccepted, result.Message);
        CollectionAssert.Contains(result.Issues.ToList(), "FMS_WAYPOINTS_COUNT_MISMATCH");

        Assert.AreEqual("FMS_FILE_REQUIRED", XPlaneFmsFlightPlanParser.ParseFile("").Issues[0]);
        Assert.AreEqual("FMS_FILE_NOT_FOUND", XPlaneFmsFlightPlanParser.ParseFile("/nonexistent/does-not-exist.fms").Issues[0]);
        Assert.AreEqual("FMS_TOO_LARGE", XPlaneFmsFlightPlanParser.Parse(new string('a', XPlaneFmsFlightPlanParser.MaxFileBytes + 1)).Issues[0]);

        var path = Path.Combine(Path.GetTempPath(), $"atc-fms-{Guid.NewGuid():N}.fms");
        try
        {
            File.WriteAllText(path, Plan);
            var file = XPlaneFmsFlightPlanParser.ParseFile(path);
            Assert.IsTrue(file.IsAccepted, file.Message);
            Assert.AreEqual(4, file.Snapshot!.OrderedWaypoints!.Count);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
