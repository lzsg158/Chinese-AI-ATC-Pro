using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedSimBriefOfpTests
{
    private const string FullPlan = """
<OFP>
  <fetch><status>Success</status></fetch>
  <general>
    <atc_callsign>CCA1234</atc_callsign>
    <icao_airline>CCA</icao_airline>
    <flight_number>1234</flight_number>
    <initial_altitude>35000</initial_altitude>
    <sid_ident>RENOB1A</sid_ident>
    <star_ident>SHA2A</star_ident>
    <route>RENOB1A RENOB A461 BGM SHA2A</route>
  </general>
  <origin><icao_code>ZBAA</icao_code><plan_rwy>36L</plan_rwy></origin>
  <destination><icao_code>ZSHA</icao_code><plan_rwy>18</plan_rwy></destination>
  <alternate><icao_code>ZSPD</icao_code></alternate>
  <aircraft><icaocode>A320</icaocode><reg>B-1234</reg></aircraft>
  <params><nav_airac>2401</nav_airac></params>
  <navlog>
    <fix><ident>ZBAA</ident><pos_lat>40.08</pos_lat><pos_long>116.6</pos_long></fix>
    <fix><ident>RENOB</ident><via_airway>RENOB1A</via_airway><pos_lat>40.5</pos_lat><pos_long>116.2</pos_long></fix>
  </navlog>
</OFP>
""";

    [TestMethod]
    public void FullPlan_ParsesPayloadAndNavlog()
    {
        SimBriefPlanResult result = new SimBriefOfpXmlReader().ReadXml(FullPlan);

        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.AreEqual("CCA1234", result.Callsign);
        Assert.AreEqual("A320", result.AircraftType);
        Assert.AreEqual("ZBAA", result.OriginIcao);
        Assert.AreEqual("ZSHA", result.DestinationIcao);
        Assert.AreEqual("ZSPD", result.AlternateIcao);
        Assert.AreEqual(35000, result.CruiseAltitudeFeet);
        Assert.AreEqual("RENOB1A", result.Sid);
        Assert.AreEqual("SHA2A", result.Star);
        Assert.AreEqual("2401", result.AiracCycle);
        Assert.AreEqual(5, result.RouteTokens.Count);
        Assert.AreEqual(SimBriefPlanSource.OperatorProvided, result.Source);
        Assert.IsFalse(result.ActuallyFetchedFromSimBrief);
        Assert.AreEqual(2, result.Navlog.Count);
        Assert.AreEqual("RENOB", result.Navlog[1].Identifier);
        Assert.AreEqual("RENOB1A", result.Navlog[1].ViaAirway);
        Assert.AreEqual(40.5, result.Navlog[1].LatitudeDegrees);
        Assert.AreEqual(116.2, result.Navlog[1].LongitudeDegrees);
    }

    [TestMethod]
    public void FetchFailure_IsRejected()
    {
        SimBriefPlanResult result = new SimBriefOfpXmlReader().ReadXml(
            "<OFP><fetch><status>Error: user not found</status></fetch></OFP>");

        Assert.IsFalse(result.IsAccepted);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "SIMBRIEF_FETCH_FAILED"), result.Message);
    }

    [TestMethod]
    public void MissingAerodrome_IsRejectedByExistingParser()
    {
        SimBriefPlanResult result = new SimBriefOfpXmlReader().ReadXml(
            "<OFP><general/><origin><icao_code>ZBAA</icao_code></origin></OFP>");

        Assert.AreEqual(SimBriefPlanStatus.Rejected, result.Status);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "DESTINATION_INVALID"), result.Message);
    }

    [TestMethod]
    public void Callsign_DerivedFromAirlineAndFlightNumber()
    {
        SimBriefPlanResult result = new SimBriefOfpXmlReader().ReadXml(
            "<OFP><general><icao_airline>CES</icao_airline><flight_number>510</flight_number><initial_altitude>30000</initial_altitude><route>SHA A1 ZBAA</route></general><origin><icao_code>ZSPD</icao_code></origin><destination><icao_code>ZBAA</icao_code></destination><alternate><icao_code>ZSSS</icao_code></alternate><aircraft><icaocode>A320</icaocode></aircraft><navlog/></OFP>");

        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.AreEqual("CES510", result.Callsign);
    }

    [TestMethod]
    public void InvalidNavlogCoordinate_IsClearedWithIssue()
    {
        SimBriefPlanResult result = new SimBriefOfpXmlReader().ReadXml(
            FullPlan.Replace("<pos_lat>40.5</pos_lat>", "<pos_lat>123.0</pos_lat>"));

        Assert.IsTrue(result.IsAccepted, result.Message);
        SimBriefNavlogFix fix = result.Navlog[1];
        Assert.IsNull(fix.LatitudeDegrees);
        Assert.IsNull(fix.LongitudeDegrees);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "NAVLOG_COORDINATE_INVALID"), result.Message);
    }

    [TestMethod]
    public void MissingNavlog_AddsIssue()
    {
        string xml = FullPlan[..FullPlan.IndexOf("<navlog>", StringComparison.Ordinal)] + "</OFP>";
        SimBriefPlanResult result = new SimBriefOfpXmlReader().ReadXml(xml);

        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.AreEqual(0, result.Navlog.Count);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "NAVLOG_MISSING"), result.Message);
    }

    [TestMethod]
    public void InvalidXml_IsRejected()
    {
        SimBriefPlanResult result = new SimBriefOfpXmlReader().ReadXml("<OFP><general></OFP>");

        Assert.AreEqual(SimBriefPlanStatus.Rejected, result.Status);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "SIMBRIEF_XML_INVALID"), result.Message);
    }
}
