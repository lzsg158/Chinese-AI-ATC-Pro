using System.Text.Json;
using System.Text.Json.Nodes;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class LiveAirportFacilityReceiverTests
{
    private const uint First = 0x20000001;
    private const string Key = "CN-APT-0001";
    private const string Connected = """{"type":"connection","status":"connected"}""";
    internal sealed class Clock : TimeProvider
    {
        public long Ticks { get; set; }
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Ticks;
    }

    // Synthetic only. Use the actual mapping and scene-review APIs to obtain
    // the ledger; the live JSONL cannot grant itself verified status.
    internal sealed class Session(bool taxi = true, int stands = 1, int runways = 1)
    {
        public readonly int Runways = runways;
        public readonly Clock Clock = new();
        public readonly AirportCatalog Catalog = new()
        {
            AirportRecords = [new AirportCatalogRecord { Id = Key, AirportName = "测试机场" }]
        };
        public MsfsAirportMappingLedger Ledger = null!;
        public LiveAirportEvidence Evidence = null!;
        public LiveAirportFacilityReceiver Receiver = null!;

        public Session Open()
        {
            var f = new MsfsAirportFacilityRecord
            {
                Icao = "ZBXX", ReportedIcao = "ZBXX", Region = "ZB", AirportName = "测试机场",
                Country = "China", Latitude = 30, Longitude = 110, ElevationM = 80,
                Runways = Runways, TaxiPoints = taxi ? 2 : 0, TaxiPaths = taxi ? 1 : 0, ParkingSpots = stands,
                TaxiNames = 1, Jetways = 1, Starts = 1, Approaches = 1
            };
            var scan = new MsfsAirportFacilityImportResult
            {
                InventoryStatus = "complete", InventoryReportedRows = 1, InventoryValidRows = 1,
                InventoryInvalidRows = 0, InventoryRejectedPackets = 0,
                InventoryRecords = [new MsfsAirportInventoryRecord
                {
                    Icao = f.Icao, Region = f.Region, Latitude = 30, Longitude = 110, ElevationM = 80
                }],
                FacilityRecords = [f],
                FacilityResults = [new MsfsAirportFacilityResult
                {
                    Icao = f.Icao, Region = f.Region, Status = "complete", Reason = "sdk_end"
                }],
                SourceSha256 = new string('A', 64)
            };
            var service = new MsfsAirportMappingDecisionService();
            var verified = service.ApplyImport(Catalog, MsfsAirportMappingLedgerFactory.CreateEmpty(Catalog), scan);
            Ledger = service.ReviewScene(Catalog, verified, Key, "default-scenery-verified", "test-reviewer",
                DateTimeOffset.UnixEpoch.AddDays(20000), "evidence://test/scene", new string('B', 64), "test-package");
            Evidence = new(Guid.NewGuid(), Key, scan.SourceSha256, Ledger.AirportMappings.Single().Evidence!.EvidenceSha256,
                "test-package", new string('B', 64));
            Receiver = LiveAirportFacilityReceiver.TryBind(Catalog, Ledger, Evidence, Clock)!;
            Assert.IsNotNull(Receiver);
            Line(Connected);
            Telemetry(1, 1);
            return this;
        }

        public void Line(string? line) => Receiver.Receive(Evidence.ProcessInstance, Evidence, line);
        public LiveAirportFacilityBatch? Current => Receiver.Current(Evidence);

        public void Telemetry(int generation, int seq) => Line(JsonSerializer.Serialize(new
        {
            type = "telemetry", source = "MSFS2024_SIMCONNECT", generation, seq, lat = 30, lon = 110
        }));

        public IEnumerable<string> Batch(int gen = 1, uint id = First, int attempt = 1)
        {
            string Tag(object item)
            {
                var node = JsonSerializer.SerializeToNode(item)!.AsObject();
                node["type"] ??= "facility";
                node["icao"] = "ZBXX";
                node["generation"] = gen;
                node["requestId"] = id;
                node["attempt"] = attempt;
                return node.ToJsonString();
            }

            yield return Tag(new { kind = "taxiName", index = 0, name = "A" });
            yield return Tag(new
            {
                kind = "airport", index = 0, reportedIcao = "ZBXX", region = "ZB", closed = 0,
                lat = 30, lon = 110, elevationM = 80, name64 = "测试机场", country = "China",
                runways = Runways, taxiPoints = taxi ? 2 : 0, taxiPaths = taxi ? 1 : 0,
                parkingSpots = stands, taxiNames = 1, jetways = 1, starts = 1, approaches = 1
            });
            if (taxi)
            {
                for (var i = 0; i < 2; i++)
                    yield return Tag(new { kind = "taxiPoint", index = i, pointType = 1, orientation = 0, biasXM = i, biasZM = 0 });
                yield return Tag(new { kind = "taxiPath", index = 0, pathType = 1, widthM = 10,
                    start = 0, end = 1, nameIndex = 0, runwayNumber = 0, runwayDesignator = 0 });
            }
            for (var i = 0; i < Runways; i++)
                yield return Tag(new { kind = "runway", index = i, lat = 30, lon = 110, elevationM = 80,
                    headingDeg = 90, lengthM = 2000, widthM = 40, primaryNumber = 9, primaryDesignator = 0,
                    secondaryNumber = 27, secondaryDesignator = 0, primaryClosed = 0, secondaryClosed = 0,
                    primaryTakeoff = 1, primaryLanding = 1, secondaryTakeoff = 1, secondaryLanding = 1 });
            for (int i = 0; i < stands; ++i)
                yield return Tag(new { kind = "parking", index = i, parkingType = 1, pointType = 0,
                    name = 1, suffix = 0, number = i + 1, headingDeg = 50, radiusM = 20, biasXM = 2 + i, biasZM = 4 });
            yield return Tag(new { kind = "jetway", index = 0, parkingGate = 1, parkingSuffix = 0, parkingSpot = 0 });
            yield return Tag(new { kind = "start", index = 0, lat = 30, lon = 110, elevationM = 80,
                headingDeg = 90, number = 9, designator = 0, startType = 1 });
            yield return Tag(new { kind = "approach", index = 0, approachType = 0, runwayNumber = 9,
                runwayDesignator = 0, fafIcao = "", fafRegion = "", fafHeadingDeg = 90, fafAltitudeM = 0 });
            yield return Tag(new { type = "facilityResult", region = "ZB", status = "complete",
                reason = "sdk_end", taxiData = taxi ? "records-present" : "missing" });
        }

        public void All(IEnumerable<string> lines)
        {
            foreach (var line in lines) Line(line);
        }
    }

    [TestMethod]
    public void RealWireShape_AllEightListsCanPrecedeRootAndInterleaveTelemetry()
    {
        var s = new Session().Open();
        var batch = s.Batch().ToArray();
        s.All(batch[..^1]);
        Assert.IsNull(s.Current);
        s.Telemetry(1, 5);
        s.Line("""{"type":"connection","status":"radio_standby_unavailable"}""");
        s.Line(batch[^1]);
        Assert.AreEqual(10, s.Current!.Rows.Count);
        Assert.AreEqual("records-present", s.Current.TaxiData);
        Assert.AreEqual("A", s.Current.Rows.Single(r => r.GetProperty("kind").GetString() == "taxiName").GetProperty("name").GetString());
        Assert.AreEqual(s.Evidence, s.Current.Evidence);
    }

    [TestMethod]
    public void MissingTaxiAfterRetriesStillExposesCompleteOtherLists()
    {
        var s = new Session(false).Open();
        for (int attempt = 1; attempt <= 2; ++attempt)
            s.Line(JsonSerializer.Serialize(new { type = "facilityRetry", icao = "ZBXX", generation = 1,
                requestId = First + attempt - 1, attempt, reason = "missing_taxi_data" }));
        s.All(s.Batch());
        Assert.IsNull(s.Current);
        s.All(s.Batch(1, First + 2, 3));
        Assert.AreEqual("missing", s.Current!.TaxiData);
        Assert.AreEqual(7, s.Current.Rows.Count);
    }

    [TestMethod]
    public void ExplicitTaxiLossDoesNotDiscardOtherFacilitiesOrReuseOldTaxiRows()
    {
        var s = new Session().Open();
        s.All(new Session(false).Batch(1, First + 2, 3));
        Assert.AreEqual("missing", s.Current!.TaxiData);
        Assert.AreEqual(7, s.Current.Rows.Count);
    }

    [TestMethod]
    public void NonListRootIndexAndObsoleteProcessEofCannotBreakCurrentStream()
    {
        var s = new Session().Open();
        var lines = s.Batch().ToArray();
        var root = JsonNode.Parse(lines[1])!.AsObject();
        root["index"] = uint.MaxValue;
        lines[1] = root.ToJsonString();
        s.All(lines);
        Assert.IsNotNull(s.Current);
        s.Receiver.Receive(Guid.NewGuid(), null, null);
        Assert.IsNotNull(s.Current);
    }

    [TestMethod]
    public void PriorityRetryBeforeFirstTelemetryDoesNotBlockValidSecondAttempt()
    {
        var s = new Session().Open();
        s.Line(JsonSerializer.Serialize(new { type = "facilityRetry", icao = "ZBXX",
            generation = 2, requestId = First + 1, attempt = 1, reason = "sdk_request_failed" }));
        s.Telemetry(2, 2);
        s.All(s.Batch(2, First + 2, 2));
        Assert.AreEqual(2, s.Current!.Attempt);
    }

    [TestMethod]
    public void ProcessAndGenerationBoundariesPreventOldRowsOverwritingNewOnes()
    {
        var s = new Session().Open();
        var old = s.Batch().ToArray();
        s.All(old[..^1]);
        s.Telemetry(2, 6);
        s.Line(old[^1]);
        Assert.IsNull(s.Current);
        foreach (var line in s.Batch(2, First + 1)) s.Receiver.Receive(Guid.NewGuid(), s.Evidence, line);
        Assert.IsNull(s.Current);
        s.All(s.Batch(2, First + 1));
        var saved = s.Current;
        Assert.AreEqual((ulong)2, saved!.Generation);
        s.Telemetry(1, 7);
        s.All(old);
        s.All(s.Batch(2, First + 1));
        Assert.AreSame(saved, s.Current);
    }

    [TestMethod]
    public void DisconnectOrStaleTelemetryRetiresPublishedBatch()
    {
        foreach (var stop in new string?[] { """{"type":"connection","status":"closed"}""",
            """{"type":"connection","status":"telemetry_stale"}""", null })
        {
            var s = new Session().Open();
            s.All(s.Batch());
            Assert.IsNotNull(s.Current);
            s.Line(stop);
            Assert.IsNull(s.Current);
            s.Telemetry(1, 2);
            s.All(s.Batch(1, First + 1));
            Assert.IsNull(s.Current);
        }
    }

    [TestMethod]
    public void StaleSequenceDoesNotRefreshMonotonicDeadline()
    {
        var s = new Session().Open();
        s.All(s.Batch());
        s.Clock.Ticks = 5900;
        s.Telemetry(1, 1);
        Assert.IsNotNull(s.Current);
        s.Clock.Ticks = 6000;
        Assert.IsNull(s.Current);
        s.Telemetry(2, 8);
        s.All(s.Batch(2, First + 1));
        Assert.IsNotNull(s.Current);
    }

    [TestMethod]
    public void EvidenceMismatchCannotBindOrResurrectPublishedRows()
    {
        var s = new Session().Open();
        var e = s.Evidence;
        foreach (var changed in new[] { e with { AirportRecordId = "CN-APT-0002" },
            e with { ProcessInstance = Guid.Empty }, e with { SceneryPackageId = "different" },
            e with { SourceScanSha256 = new string('C', 64) }, e with { SceneEvidenceSha256 = new string('D', 64) },
            e with { FacilityEvidenceSha256 = new string('E', 64) } })
            Assert.IsNull(LiveAirportFacilityReceiver.TryBind(s.Catalog, s.Ledger, changed));
        s.All(s.Batch());
        Assert.IsNotNull(s.Current);
        Assert.IsNull(s.Receiver.Current(e with { SceneryPackageId = "different" }));
        Assert.IsNull(s.Current);
        Assert.IsNull(LiveAirportFacilityReceiver.TryBind(s.Catalog,
            MsfsAirportMappingLedgerFactory.CreateEmpty(s.Catalog), e));
    }

    [TestMethod]
    public void LossOfEvidenceWhileReadingInvalidatesPendingAndFutureRows()
    {
        var s = new Session().Open();
        var batch = s.Batch().ToArray();
        s.All(batch[..^1]);
        s.Receiver.Receive(s.Evidence.ProcessInstance, null, batch[^1]);
        s.All(batch);
        Assert.IsNull(s.Current);
    }

    [DataTestMethod]
    [DataRow(0, "index", 1)]
    [DataRow(1, "region", "XX")]
    [DataRow(1, "reportedIcao", "ZBXY")]
    [DataRow(1, "lat", 31)]
    [DataRow(1, "taxiPoints", 1)]
    [DataRow(3, "index", 0)]
    [DataRow(4, "end", 2)]
    [DataRow(5, "icao", "ZBXY")]
    [DataRow(6, "attempt", 2)]
    [DataRow(7, "requestId", 536870915)]
    [DataRow(8, "generation", 2)]
    [DataRow(9, "kind", "unknown")]
    [DataRow(10, "status", "partial")]
    [DataRow(10, "status", "unavailable")]
    [DataRow(10, "region", "XX")]
    [DataRow(10, "taxiData", "missing")]
    [DataRow(10, "reason", "sdk_timeout")]
    public void ACorruptedRowOrTrailerPreventsPartialPublication(int index, string field, object changed)
    {
        var s = new Session().Open();
        var lines = s.Batch().ToArray();
        var row = JsonNode.Parse(lines[index])!.AsObject();
        row[field] = JsonSerializer.SerializeToNode(changed);
        lines[index] = row.ToJsonString();
        s.All(lines);
        Assert.IsNull(s.Current);
    }

    [TestMethod]
    public void MalformedDuplicateTruncatedAndScannerInputsFailClosed()
    {
        foreach (var bad in new[] { "{", """{"type":"facility","type":"facility"}""",
            """{"type":"facility","icao":"ZBXX","kind":"airport","index":0}""", new string(' ', 17000) })
        {
            var s = new Session().Open();
            var lines = s.Batch().ToArray();
            s.Line(lines[0]);
            s.Line(bad);
            s.All(lines[1..]);
            Assert.IsNull(s.Current);
        }
        var truncated = new Session().Open();
        truncated.All(truncated.Batch().Skip(1));
        Assert.IsNull(truncated.Current);
    }
}
