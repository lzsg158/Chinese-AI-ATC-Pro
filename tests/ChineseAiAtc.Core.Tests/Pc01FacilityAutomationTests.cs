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
