using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MsfsPlnFlightPlanParserTests
{
    private static string Plan(string extraFields, string waypoints) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <SimBase.Document Type="AceXML" version="1,0">
          <FlightPlan.FlightPlan>
            <Title>Test plan</Title>
            <DepartureID>ZBAA</DepartureID>
            <DestinationID>ZSSS</DestinationID>
            <CruisingAlt>32000</CruisingAlt>
            <DepartureRunway>36L</DepartureRunway>
            <ArrivalRunway>18L</ArrivalRunway>
            {extraFields}
            {waypoints}
          </FlightPlan.FlightPlan>
        </SimBase.Document>
        """;

    private static string Waypoint(string id, string position) => $"""
        <ATCWaypoint id="{id}">
          <ATCWaypointType>Waypoint</ATCWaypointType>
          <WorldPosition>{position}</WorldPosition>
        </ATCWaypoint>
        """;

    [TestMethod]
    public void CompletePlnParsesFieldsAndCoordinates()
    {
        var xml = Plan("", Waypoint("ZBAA", "N40° 4' 49.00\",E116° 35' 50.00\"")
            + Waypoint("WANGZ", "N39° 30' 0.00\",E116° 50' 0.00\""));
        var result = new MsfsPlnFlightPlanParser().Parse(xml);

        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.AreEqual(0, result.Issues.Count);
        Assert.IsNotNull(result.Snapshot);
        Assert.AreEqual("ZBAA", result.Snapshot!.OriginIcao);
        Assert.AreEqual("ZSSS", result.Snapshot.DestinationIcao);
        Assert.AreEqual(32000, result.Snapshot.CruiseAltitudeFeet);
        Assert.AreEqual("36L", result.Snapshot.DepartureRunway);
        Assert.AreEqual("18L", result.Snapshot.ArrivalRunway);
        Assert.IsNull(result.Snapshot.AiracCycle);
        Assert.AreEqual(2, result.Snapshot.OrderedWaypoints!.Count);
        var first = result.Snapshot.OrderedWaypoints![0]!;
        Assert.AreEqual("ZBAA", first.Identifier);
        Assert.AreEqual(40.080278, first.LatitudeDegrees!.Value, 0.000001);
        Assert.AreEqual(116.597222, first.LongitudeDegrees!.Value, 0.000001);
        StringAssert.Contains(result.Message, "未连接 MSFS 世界导航");
    }

    [TestMethod]
    public void MissingFieldsAndBadPositionAreReportedNotInvented()
    {
        var xml = """
            <SimBase.Document><FlightPlan.FlightPlan>
              <ATCWaypoint id="AAA"><WorldPosition>not-a-position</WorldPosition></ATCWaypoint>
              <ATCWaypoint id="BBB"></ATCWaypoint>
            </FlightPlan.FlightPlan></SimBase.Document>
            """;
        var result = new MsfsPlnFlightPlanParser().Parse(xml);

        Assert.IsTrue(result.IsAccepted);
        Assert.IsNotNull(result.Snapshot);
        Assert.IsNull(result.Snapshot!.OriginIcao);
        Assert.IsNull(result.Snapshot.DestinationIcao);
        Assert.IsNull(result.Snapshot.CruiseAltitudeFeet);
        CollectionAssert.Contains(result.Issues.ToList(), "PLN_ORIGIN_MISSING");
        CollectionAssert.Contains(result.Issues.ToList(), "PLN_DESTINATION_MISSING");
        CollectionAssert.Contains(result.Issues.ToList(), "PLN_WAYPOINT_POSITION_INVALID:AAA");
        Assert.IsNull(result.Snapshot.OrderedWaypoints![0]!.LatitudeDegrees);
        Assert.IsNull(result.Snapshot.OrderedWaypoints![0]!.LongitudeDegrees);
        Assert.IsNull(result.Snapshot.OrderedWaypoints![1]!.LatitudeDegrees);
    }

    [TestMethod]
    public void SouthWestAndDecimalCoordinatesParse()
    {
        var xml = Plan("", Waypoint("SYD", "S33.9461,E151.1772") + Waypoint("SFO", "N37° 37' 8.00\",W122° 22' 30.00\""));
        var result = new MsfsPlnFlightPlanParser().Parse(xml);

        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.AreEqual(-33.9461, result.Snapshot!.OrderedWaypoints![0]!.LatitudeDegrees!.Value, 0.0001);
        Assert.AreEqual(151.1772, result.Snapshot.OrderedWaypoints[0]!.LongitudeDegrees!.Value, 0.0001);
        Assert.AreEqual(37.618889, result.Snapshot.OrderedWaypoints[1]!.LatitudeDegrees!.Value, 0.000001);
        Assert.AreEqual(-122.375, result.Snapshot.OrderedWaypoints[1]!.LongitudeDegrees!.Value, 0.000001);
    }

    [TestMethod]
    public void InvalidXmlAndMissingPlanAreRejected()
    {
        var parser = new MsfsPlnFlightPlanParser();
        Assert.AreEqual("PLN_XML_INVALID", parser.Parse("<SimBase.Document><FlightPlan.FlightPlan>").Issues[0]);
        Assert.AreEqual("PLN_PLAN_MISSING", parser.Parse("<SimBase.Document />").Issues[0]);
        Assert.AreEqual("PLN_EMPTY", parser.Parse("  ").Issues[0]);
        Assert.AreEqual("PLN_WAYPOINTS_MISSING", parser.Parse("<SimBase.Document><FlightPlan.FlightPlan /></SimBase.Document>").Issues[0]);
    }

    [TestMethod]
    public void FileReadAndSizeLimitsAreChecked()
    {
        var parser = new MsfsPlnFlightPlanParser();
        Assert.AreEqual("PLN_FILE_REQUIRED", parser.ParseFile("").Issues[0]);
        Assert.AreEqual("PLN_FILE_NOT_FOUND", parser.ParseFile("/nonexistent/does-not-exist.pln").Issues[0]);
        Assert.AreEqual("PLN_TOO_LARGE", parser.Parse(new string('a', MsfsPlnFlightPlanParser.MaxFileBytes + 1)).Issues[0]);

        var path = Path.Combine(Path.GetTempPath(), $"atc-pln-{Guid.NewGuid():N}.pln");
        try
        {
            File.WriteAllText(path, Plan("", Waypoint("WPT", "N1° 0' 0.00\",E1° 0' 0.00\"")));
            var result = parser.ParseFile(path);
            Assert.IsTrue(result.IsAccepted, result.Message);
            Assert.AreEqual(1, result.Snapshot!.OrderedWaypoints!.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
