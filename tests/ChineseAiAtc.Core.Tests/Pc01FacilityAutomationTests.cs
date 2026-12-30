using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class Pc01FacilityAutomationTests
{
    private static Pc01FacilityAutomation.FacilitySpec ZhsySpec(double? elevation = 325) => new(
        "CN-APT-0128", "ZHSY", "十堰武当山机场", 32.5929, 110.9063, elevation,
        "13/31", 2600, 45, "OurAirports public-domain reference data; synthetic geometry.");

    [TestMethod]
    public void ValidateSpec_FailClosedOnUnknownElevationAndBadData()
    {
        Assert.AreEqual(0, Pc01FacilityAutomation.ValidateSpec(ZhsySpec()).Count);
        // ZHSY elevation sources conflict (325/343 m): unknown blocks generation.
        CollectionAssert.Contains(
            Pc01FacilityAutomation.ValidateSpec(ZhsySpec(null)).ToList(),
            "ELEVATION_UNVERIFIED");
        CollectionAssert.Contains(
            Pc01FacilityAutomation.ValidateSpec(ZhsySpec() with { Latitude = double.NaN }).ToList(),
            "LATITUDE_RANGE");
        CollectionAssert.Contains(
            Pc01FacilityAutomation.ValidateSpec(ZhsySpec() with { RunwayDesignators = "13/30" }).ToList(),
            "RUNWAY_DESIGNATORS_NOT_RECIPROCAL");
        CollectionAssert.Contains(
            Pc01FacilityAutomation.ValidateSpec(ZhsySpec() with { Ident = "ZHS" }).ToList(),
            "IDENT_FORMAT");
        CollectionAssert.Contains(
            Pc01FacilityAutomation.ValidateSpec(ZhsySpec() with { SourceNote = "" }).ToList(),
            "SOURCE_NOTE_EMPTY");
        Assert.ThrowsException<InvalidDataException>(() =>
            Pc01FacilityAutomation.GeneratePackageSource(ZhsySpec(null)));
    }

    [TestMethod]
    public void GeneratePackageSource_ProducesLabelledSdkSourceTree()
    {
        var files = Pc01FacilityAutomation.GeneratePackageSource(ZhsySpec());
        Assert.IsTrue(files.Keys.Any(k => k.EndsWith("ZHSY.xml", StringComparison.Ordinal)));
        var xml = files.Single(kv => kv.Key.EndsWith("ZHSY.xml", StringComparison.Ordinal)).Value;
        StringAssert.Contains(xml, "ident=\"ZHSY\"");
        StringAssert.Contains(xml, "number=\"13\"");
        StringAssert.Contains(xml, "length=\"2600M\"");
        StringAssert.Contains(xml, "TaxiwayParking");
        StringAssert.Contains(xml, "Original supplemental facility");
        StringAssert.Contains(files["README.md"], "不是已编译包");
        StringAssert.Contains(files["manifest.json"], "SCENERY");
        // Deterministic: same spec, same bytes.
        var again = Pc01FacilityAutomation.GeneratePackageSource(ZhsySpec());
        Assert.IsTrue(files.All(kv => again[kv.Key] == kv.Value));
    }

    [TestMethod]
    public void GroundLayout_IsConnectedAndRejectsBrokenNetworks()
    {
        var (nodes, edges) = Pc01FacilityAutomation.BuildGroundLayout(ZhsySpec());
        Assert.IsTrue(Pc01FacilityAutomation.IsGroundNetworkConnected(nodes, edges));
        var broken = edges.Where(e => e.Type != "PARKING").ToList();
        Assert.IsFalse(Pc01FacilityAutomation.IsGroundNetworkConnected(nodes, broken));
        Assert.IsFalse(Pc01FacilityAutomation.IsGroundNetworkConnected([], []));
        Assert.IsFalse(Pc01FacilityAutomation.IsGroundNetworkConnected(nodes,
            [new(0, 999, "TAXI")]));
    }

    [TestMethod]
    public void Classify_ReconcilesValidMissingConflictIncomplete()
    {
        MsfsAirportMappingEntry Entry(string id, string status, string reason = "") => new()
        {
            AirportRecordId = id,
            MatchStatus = status,
            Evidence = new MsfsAirportMappingEvidence { DecisionReason = reason }
        };
        var ledger = new MsfsAirportMappingLedger
        {
            AirportMappings =
            [
                Entry("CN-APT-0001", MsfsAirportMappingStatuses.VerifiedMatch),
                Entry("CN-APT-0002", MsfsAirportMappingStatuses.Unavailable, "no candidate"),
                Entry("CN-APT-0003", MsfsAirportMappingStatuses.Ambiguous,
                    "Simulator identity conflict requires per-airport review: OLD_FACILITY_NAME_CONFLICT."),
                Entry("CN-APT-0004", MsfsAirportMappingStatuses.Ambiguous,
                    "Simulator identity conflict requires per-airport review: FACILITY_WITHOUT_RUNWAY."),
            ]
        };
        var result = Pc01FacilityAutomation.Classify(ledger);
        Assert.AreEqual(4, result.Total);
        Assert.AreEqual(1, result.Valid);
        Assert.AreEqual(1, result.Missing);
        Assert.AreEqual(1, result.Conflict);
        Assert.AreEqual(1, result.Incomplete);
    }

    [TestMethod]
    public void ClassifyScan_ValidInheritedCandidateMissingIncompleteConflict()
    {
        var catalog = new AirportCatalog
        {
            AirportRecords =
            [
                new() { Id = "CN-APT-0017", AirportName = "北京首都国际机场" },
                new() { Id = "CN-APT-0128", AirportName = "十堰武当山机场", SimulatorAirportIdent = "ZHSY" },
                new() { Id = "CN-APT-0212", AirportName = "鄂州花湖国际机场", SimulatorAirportIdent = "ZHEC" },
                new() { Id = "CN-APT-0001", AirportName = "阆中古城机场" },
                new() { Id = "CN-APT-0004", AirportName = "安阳红旗渠机场" },
            ]
        };
        var ledger = new MsfsAirportMappingLedger
        {
            AirportMappings =
            [
                new()
                {
                    AirportRecordId = "CN-APT-0017",
                    MatchStatus = MsfsAirportMappingStatuses.VerifiedMatch,
                    Facility = new MsfsAirportFacilityReference
                    { Icao = "ZBAA", AirportName = "北京首都国际机场", Runways = 3 }
                },
            ]
        };
        Pc01FacilityAutomation.ScanFacility Scan(
            string ident, string name, int runways, string source) =>
            new(ident, name, 30, 110, runways, 10, 10, 5, source);
        var result = Pc01FacilityAutomation.ClassifyScan(catalog, ledger,
        [
            Scan("ZBAA", "北京首都国际机场", 3, "default"),
            Scan("ZHSY", "十堰武当山机场", 0, "default"),       // incomplete
            Scan("ZHEC", "鄂州花湖国际机场", 1, "third-party"), // candidate-review
            Scan("ZULC", "阆中机场", 1, "bogus-source"),         // short-name candidate
            Scan("ZHAY", "安阳机场", 1, "default"),              // short-name candidate
            Scan("ZBAD", "坏行", -1, "default"),                 // invalid row
        ]);
        Assert.AreEqual(5, result.Total);
        Assert.AreEqual(1, result.Valid);
        Assert.AreEqual(1, result.Incomplete);
        Assert.AreEqual(3, result.CandidateReview);
        Assert.AreEqual(0, result.Missing);
        Assert.AreEqual(1, result.InvalidScanRows);
        var ezhou = result.Entries.Single(e => e.AirportRecordId == "CN-APT-0212");
        Assert.AreEqual("third-party", ezhou.Source);
        var langzhong = result.Entries.Single(e => e.AirportRecordId == "CN-APT-0001");
        Assert.AreEqual("unknown", langzhong.Source); // untrusted source normalised
        StringAssert.Contains(langzhong.Detail, "short-name");
        // Verified facility disappearing from scan is a regression conflict,
        // never silently unverified or missing.
        var regressed = Pc01FacilityAutomation.ClassifyScan(catalog, ledger, []);
        var beijing = regressed.Entries.Single(e => e.AirportRecordId == "CN-APT-0017");
        Assert.AreEqual("conflict", beijing.Category);
        StringAssert.Contains(beijing.Detail, "SCAN_REGRESSION");
        Assert.AreEqual(4, regressed.Missing);
    }

    [TestMethod]
    public void GenerateBatch_FailClosedAsBatchAndLayoutPresent()
    {
        var other = ZhsySpec() with
        {
            AirportRecordId = "CN-APT-0212", Ident = "ZHEC", Name = "鄂州花湖国际机场",
            Latitude = 30.3412, Longitude = 115.0393, ElevationM = 26,
            RunwayDesignators = "01/19", RunwayLengthM = 3600
        };
        var files = Pc01FacilityAutomation.GenerateBatchPackageSources([ZhsySpec(), other]);
        Assert.IsTrue(files.ContainsKey("ZHSY/layout.json"));
        Assert.IsTrue(files.ContainsKey("ZHEC/PackageSources/scenery/ZHEC.xml"));
        // Parking/path node indices share one index space.
        StringAssert.Contains(files["ZHSY/PackageSources/scenery/ZHSY.xml"],
            "<TaxiwayParking index=\"7\"");
        Assert.ThrowsException<InvalidDataException>(() =>
            Pc01FacilityAutomation.GenerateBatchPackageSources([ZhsySpec(), ZhsySpec()]));
        Assert.ThrowsException<InvalidDataException>(() =>
            Pc01FacilityAutomation.GenerateBatchPackageSources([ZhsySpec(), other with { ElevationM = null }]));
    }

    [TestMethod]
    public void BatchAccept_FlagsDuplicateIdentAndInvalidSpec()
    {
        var ledger = new MsfsAirportMappingLedger { AirportMappings = [] };
        var ok = Pc01FacilityAutomation.BatchAccept(ledger, 0, [ZhsySpec()]);
        Assert.IsTrue(ok.Passed, string.Join(";", ok.Failures));
        var bad = Pc01FacilityAutomation.BatchAccept(ledger, 270, [ZhsySpec(null)]);
        Assert.IsFalse(bad.Passed);
        Assert.IsTrue(bad.Failures.Any(f => f.StartsWith("TOTAL_MISMATCH", StringComparison.Ordinal)));
        Assert.IsTrue(bad.Failures.Any(f => f.Contains("ELEVATION_UNVERIFIED", StringComparison.Ordinal)));
    }
}
