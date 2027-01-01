using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class UnifiedFlightPlanValidationTests
{
    private static AirportCatalog Catalog() => AirportCatalogJson.Deserialize(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json")));
    private static ManualFlightPlanInput Input() =>
        new("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI DCT AND", "35000");

    [TestMethod]
    public void ManualUsesExactCatalogueNamesIdsAndNeverGuessesIcao()
    {
        var catalog = Catalog();
        var name = catalog.AirportRecords.Single(a => a.Id == "CN-APT-0017").AirportName;
        var result = UnifiedFlightPlanValidation.PreviewManual(Input() with
        { OriginAirport = name, AlternateAirport = "CN-APT-0001" }, catalog);
        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.AreEqual(SimBriefPlanSource.ManualInput, result.Source);
        Assert.AreEqual("手动输入", result.SourceDisclosure);
        Assert.AreEqual("CN-APT-0017", result.OriginAirportRecordId);
        Assert.AreEqual("CN-APT-0074", result.DestinationAirportRecordId);
        Assert.AreEqual("CN-APT-0001", result.AlternateAirportRecordId);
        Assert.IsNull(result.OriginIcao);
        Assert.IsNull(result.DestinationIcao);
        Assert.IsNull(result.AlternateIcao);
        Assert.IsNull(result.AircraftType);
        Assert.IsNull(result.AiracCycle);
        Assert.AreEqual(35000, result.CruiseAltitudeFeet);
        Assert.IsTrue(result.RouteAnalysis!.IsSyntaxValid);
        Assert.IsFalse(result.RouteAnalysis.NavigationValidated);
        Assert.AreEqual(1, result.RouteAnalysis.Legs.Count);
        CollectionAssert.AreEqual(new[] { "WXI", "DCT", "AND" }, result.RouteTokens.ToArray());
        Assert.IsFalse(result.ActuallyFetchedFromSimBrief);
    }

    [TestMethod]
    public void DeclaredIcaoHintsAreNormalizedButNotVerifiedOrUsedAsProjectIds()
    {
        var result = UnifiedFlightPlanValidation.PreviewManual(Input() with
        { OriginIcao = " zbaa ", DestinationIcao = "zsss" }, Catalog());
        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.AreEqual("ZBAA", result.OriginIcao);
        Assert.AreEqual("ZSSS", result.DestinationIcao);
        Assert.AreEqual("CN-APT-0017", result.OriginAirportRecordId);
        Assert.AreEqual("CN-APT-0074", result.DestinationAirportRecordId);
        Assert.IsFalse(result.RouteAnalysis!.NavigationValidated);
        Assert.IsTrue(result.Issues.Any(i => i.Code == "MANUAL_NAVIGATION_UNVERIFIED"));
        var partial = UnifiedFlightPlanValidation.PreviewManual(Input() with { DestinationIcao = "ZSSS" }, Catalog());
        Assert.IsTrue(partial.IsAccepted, partial.Message);
        Assert.IsNull(partial.OriginIcao);
        Assert.IsTrue(partial.Issues.Any(i => i.Code == "MANUAL_ICAO_LOOKUP_INCOMPLETE"));
    }

    [TestMethod]
    [DataRow("AABC", "ZSSS", "MANUAL_ORIGIN_ICAO_INVALID")]
    [DataRow("ZB1A", "ZSSS", "MANUAL_ORIGIN_ICAO_INVALID")]
    [DataRow("ZBAA", "ZSS", "MANUAL_DESTINATION_ICAO_INVALID")]
    [DataRow("ZBAA", "zbaa", "MANUAL_ICAO_EQUALS_DESTINATION")]
    public void InvalidOrDuplicateQueryCodesDoNotCreatePlan(string origin, string destination, string code)
    {
        var result = UnifiedFlightPlanValidation.PreviewManual(Input() with
        { OriginIcao = origin, DestinationIcao = destination }, Catalog());
        Assert.IsFalse(result.IsAccepted);
        Assert.IsTrue(result.Issues.Any(i => i.Code == code), result.Message);
    }

    [TestMethod]
    [DataRow("---", "CN-APT-0017", "CN-APT-0074", "WXI DCT AND", "35000", null, "CALLSIGN_INVALID")]
    [DataRow("", "CN-APT-0017", "CN-APT-0074", "WXI DCT AND", "35000", null, "CALLSIGN_INVALID")]
    [DataRow("CCA1234", "", "CN-APT-0074", "WXI DCT AND", "35000", null, "ORIGIN_INVALID")]
    [DataRow("CCA1234", "ZBAA", "CN-APT-0074", "WXI DCT AND", "35000", null, "ORIGIN_INVALID")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-9999", "WXI DCT AND", "35000", null, "DESTINATION_INVALID")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-0017", "WXI DCT AND", "35000", null, "ORIGIN_EQUALS_DESTINATION")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI DCT AND", "35000", "ZZZZ", "ALTERNATE_INVALID")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI DCT AND", "FL350", null, "CRUISE_ALTITUDE_INVALID")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI DCT AND", "60001", null, "CRUISE_ALTITUDE_INVALID")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-0074", "", "35000", null, "ROUTE_MISSING_OR_TOO_LONG")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI", "35000", null, "MANUAL_ROUTE_INCOMPLETE")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI A1 DCT AND", "35000", null, "ROUTE_MULTIPLE_CONNECTORS")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI DCT WXI", "35000", null, "MANUAL_ROUTE_INCOMPLETE")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI DCT AND DCT", "35000", null, "MANUAL_ROUTE_INCOMPLETE")]
    [DataRow("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI @ AND", "35000", null, "ROUTE_TOKEN_INVALID")]
    public void InvalidManualDoesNotProducePlan(string callsign, string origin, string destination,
        string route, string altitude, string? alternate, string code)
    {
        var result = UnifiedFlightPlanValidation.PreviewManual(new(callsign, origin, destination, route, altitude, alternate), Catalog());
        Assert.IsFalse(result.IsAccepted);
        Assert.IsTrue(result.Issues.Any(i => i.Code == code), result.Message);
        Assert.IsNull(result.OriginAirportRecordId);
        Assert.IsNull(result.DestinationAirportRecordId);
    }

    [TestMethod]
    public void MissingCatalogRejectsAndManualDoesNotPretendToBeSimBrief()
    {
        var missing = UnifiedFlightPlanValidation.PreviewManual(Input(), null);
        Assert.IsFalse(missing.IsAccepted);
        var manual = UnifiedFlightPlanValidation.PreviewManual(Input(), Catalog());
        Assert.IsTrue(manual.IsAccepted);
        var result = FlightPlanConfirmationService.Confirm(new() { SimBrief = manual });
        var sim = result.Sources.Single(s => s.Source == FlightPlanNavigationSourceKind.SimBrief);
        Assert.IsFalse(sim.IsProvided);
        Assert.IsFalse(sim.IsUsable);
    }
}
