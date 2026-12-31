using System.Xml.Linq;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class SimBriefNavlogParserTests
{
    [TestMethod]
    public void MissingNavlogIsReportedAndNotInferred()
    {
        var result = SimBriefNavlogParser.Parse(null);
        Assert.IsFalse(result.IsAvailable);
        Assert.AreEqual(0, result.Fixes.Count);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "SIMBRIEF_NAVLOG_MISSING"));
    }

    [TestMethod]
    public void RawFixesParseWithoutNavigationValidation()
    {
        var navlog = XElement.Parse("""
            <navlog>
              <fix>
                <ident>BEKVI</ident><name>BEKVI</name><type>wpt</type>
                <pos_lat>50.073356</pos_lat><pos_long>14.722358</pos_long>
                <via_airway>DCT</via_airway><altitude_feet>32000</altitude_feet><ind_airspeed>285</ind_airspeed><true_airspeed>460</true_airspeed><stage>CRZ</stage>
                <time_total>45</time_total><is_sid_star>0</is_sid_star>
              </fix>
              <fix>
                <ident>LKPR</ident><type>apt</type><via_airway>DCT</via_airway>
              </fix>
              <fix><ident> </ident><pos_lat>1</pos_lat><pos_long>2</pos_long></fix>
            </navlog>
            """);
        var result = SimBriefNavlogParser.Parse(navlog);
        Assert.IsTrue(result.IsAvailable);
        Assert.IsFalse(result.NavigationIdentityValidated);
        Assert.AreEqual(2, result.Fixes.Count);
        var first = result.Fixes[0];
        Assert.AreEqual("BEKVI", first.Identifier);
        Assert.AreEqual("wpt", first.PointType);
        Assert.AreEqual(50.073356, first.LatitudeDegrees!.Value, 0.000001);
        Assert.AreEqual(14.722358, first.LongitudeDegrees!.Value, 0.000001);
        Assert.AreEqual("DCT", first.ViaAirway);
        Assert.AreEqual(32000d, first.PlannedAltitudeFeet!.Value);
        Assert.AreEqual(285d, first.PlannedIndicatedAirspeedKnots!.Value);
        Assert.AreEqual("CRZ", first.Stage);
        Assert.AreEqual("45", first.PlannedElapsedTimeRaw);
        Assert.AreEqual(false, first.IsProcedure);
        var second = result.Fixes[1];
        Assert.IsNull(second.LatitudeDegrees);
        Assert.IsNull(second.LongitudeDegrees);
        Assert.IsNull(second.PlannedIndicatedAirspeedKnots);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "SIMBRIEF_NAVLOG_FIX_COORDINATE_MISSING"));
        Assert.IsTrue(result.Issues.Any(i => i.Code == "SIMBRIEF_NAVLOG_FIX_IDENT_MISSING"));
    }

    [TestMethod]
    public void InvalidCoordinatesStayNullAndAreExplicitlyReported()
    {
        var navlog = XElement.Parse("""
            <navlog><fix><ident>BAD1</ident><pos_lat>abc</pos_lat><pos_long>200</pos_long></fix></navlog>
            """);
        var result = SimBriefNavlogParser.Parse(navlog);
        Assert.AreEqual(1, result.Fixes.Count);
        Assert.IsNull(result.Fixes[0].LatitudeDegrees);
        Assert.IsNull(result.Fixes[0].LongitudeDegrees);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "SIMBRIEF_NAVLOG_FIX_COORDINATE_INVALID"));
    }

    [TestMethod]
    public void ProviderAttachesNavlogAndWarnsWhenAbsent()
    {
        const string withNavlog = """
            <OFP>
              <fetch><status>Success</status></fetch>
              <params><airac>2610</airac></params>
              <general><route>DCT BEKVI BEKV1Q</route><initial_altitude>15000</initial_altitude>
                <sid_ident>BOTP1A</sid_ident><star_ident>BEKV1Q</star_ident></general>
              <atc><callsign>CEF007</callsign></atc>
              <aircraft><icaocode>A319</icaocode></aircraft>
              <origin><icao_code>LKPR</icao_code><plan_rwy>6</plan_rwy></origin>
              <destination><icao_code>LKPD</icao_code><plan_rwy>27R</plan_rwy></destination>
              <alternate><icao_code>LKPR</icao_code></alternate>
              <navlog><fix><ident>BEKVI</ident><type>wpt</type>
                <pos_lat>50.073356</pos_lat><pos_long>14.722358</pos_long>
                <via_airway>DCT</via_airway></fix></navlog>
            </OFP>
            """;
        var withNavlogResult = SimBriefLatestPlanProvider.ParseDocument(XDocument.Parse(withNavlog));
        Assert.IsTrue(withNavlogResult.IsAccepted);
        Assert.AreEqual(1, withNavlogResult.Navlog.Count);
        Assert.AreEqual("BEKVI", withNavlogResult.Navlog[0].Identifier);
        Assert.AreEqual("06", withNavlogResult.PlannedDepartureRunway);
        Assert.AreEqual("27R", withNavlogResult.PlannedArrivalRunway);
        Assert.IsNull(SimBriefLatestPlanProvider.NormalizeRunway("37L"));
        Assert.IsFalse(withNavlogResult.Issues.Any(i => i.Code == "SIMBRIEF_NAVLOG_MISSING"));

        const string withoutNavlog = "<OFP><fetch><status>Success</status></fetch><params><airac>2610</airac></params><general><route>DCT BEKVI</route><initial_altitude>15000</initial_altitude><sid_ident>BOTP1A</sid_ident><star_ident>BEKV1Q</star_ident></general><atc><callsign>CEF007</callsign></atc><aircraft><icaocode>A319</icaocode></aircraft><origin><icao_code>LKPR</icao_code></origin><destination><icao_code>LKPD</icao_code></destination><alternate><icao_code>LKPR</icao_code></alternate></OFP>";
        var noNavlogResult = SimBriefLatestPlanProvider.ParseDocument(XDocument.Parse(withoutNavlog));
        Assert.IsTrue(noNavlogResult.IsAccepted);
        Assert.AreEqual(0, noNavlogResult.Navlog.Count);
        Assert.IsTrue(noNavlogResult.Issues.Any(i => i.Code == "SIMBRIEF_NAVLOG_MISSING"));
    }
}
