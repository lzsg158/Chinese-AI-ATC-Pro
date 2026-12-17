using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Supplied out of band by the Host for the current installation and approved
/// mapping. A process instance is a fresh token per launch, NOT a recycled PID.
/// Withdraw the evidence on revocation, scenery change or loss of identity.
/// </summary>
public sealed record LiveAirportEvidence(Guid ProcessInstance, string AirportRecordId,
    string SourceScanSha256, string FacilityEvidenceSha256, string SceneryPackageId,
    string SceneEvidenceSha256);

/// <summary>Complete, read-only Bridge rows, not clearance or taxi-route authority.</summary>
public sealed record LiveAirportFacilityBatch(LiveAirportEvidence Evidence,
    string Icao, string Region, ulong Generation, uint RequestId, int Attempt,
    string TaxiData, IReadOnlyList<JsonElement> Rows);

/// <summary>
/// One serial input stream per Bridge launch. Call Receive on each freshly read
/// stdout line (null at EOF) and Current before use, with fresh Host evidence.
/// No simulator, radio, or session writes; a rejected batch affects only this reader.
/// </summary>
public sealed class LiveAirportFacilityReceiver
{
    private const int MaxRows = 100_000, MaxBytes = 16 * 1024 * 1024;
    private readonly TimeProvider clock;
    private readonly LiveAirportEvidence binding;
    private readonly MsfsAirportFacilityReference airport;
    private readonly Dictionary<(string Kind, int Index), JsonElement> rows = [];
    private readonly Dictionary<string, int> counts;
    private readonly int total;
    private bool connected, closed, fresh, terminal;
    private long lastTelemetry;
    private ulong generation, sequence;
    private uint highestRequest, request;
    private int attempt, bytes;
    private LiveAirportFacilityBatch? published;

    private LiveAirportFacilityReceiver(LiveAirportEvidence evidence,
        MsfsAirportFacilityReference facility, TimeProvider clock)
    {
        this.clock = clock;
        binding = evidence;
        airport = facility;
        counts = new()
        {
            ["runway"] = airport.Runways, ["taxiPoint"] = airport.TaxiPoints,
            ["taxiPath"] = airport.TaxiPaths, ["parking"] = airport.ParkingSpots,
            ["taxiName"] = airport.TaxiNames, ["jetway"] = airport.Jetways,
            ["start"] = airport.Starts, ["approach"] = airport.Approaches
        };
        total = counts.Values.Any(x => x is < 0 or > 65535) ? -1 : 1 + counts.Values.Sum();
    }

    public static LiveAirportFacilityReceiver? TryBind(AirportCatalog catalog,
        MsfsAirportMappingLedger ledger, LiveAirportEvidence evidence, TimeProvider? clock = null)
    {
        if (evidence.ProcessInstance == Guid.Empty || string.IsNullOrWhiteSpace(evidence.AirportRecordId)
            || !MsfsAirportMappingEvidenceDigest.IsValid(evidence.SourceScanSha256)
            || !MsfsAirportMappingEvidenceDigest.IsValid(evidence.FacilityEvidenceSha256)
            || !MsfsAirportMappingEvidenceDigest.IsValid(evidence.SceneEvidenceSha256)
            || string.IsNullOrWhiteSpace(evidence.SceneryPackageId)
            || MsfsAirportMappingLedgerValidator.Validate(ledger, catalog).Count != 0) return null;
        var record = catalog.AirportRecords.SingleOrDefault(r => r.Id == evidence.AirportRecordId);
        var entry = ledger.AirportMappings.SingleOrDefault(r => r.AirportRecordId == evidence.AirportRecordId);
        if (record is null || entry is not
            {
                MatchStatus: MsfsAirportMappingStatuses.VerifiedMatch,
                FacilityVerificationStatus: MsfsAirportFacilityVerificationStatuses.Verified,
                Facility: { } facility,
                Evidence: { InventoryStatus: "complete", FacilityStatus: "complete" } trace,
                SceneStatus: "default-scenery-verified" or "third-party-scenery-verified",
                SceneReview: { } scene
            } || string.IsNullOrWhiteSpace(facility.Region)
            || entry.CandidateFacilities is not { Count: 0 }
            || trace.FacilityKey != MsfsAirportMappingLedgerValidator.FacilityKey(facility)
            || trace.SourceScanSha256 != evidence.SourceScanSha256
            || trace.EvidenceSha256 != evidence.FacilityEvidenceSha256
            || MsfsAirportMappingEvidenceDigest.ForAirport(trace.SourceScanSha256, record) != trace.EvidenceSha256
            || scene.SceneryPackageId != evidence.SceneryPackageId
            || scene.EvidenceSha256 != evidence.SceneEvidenceSha256) return null;

        var reader = new LiveAirportFacilityReceiver(evidence, facility, clock ?? TimeProvider.System);
        return reader.total is > 0 and <= MaxRows ? reader : null;
    }

    public LiveAirportFacilityBatch? Current(LiveAirportEvidence? current)
    {
        if (binding != current) Close();
        if (fresh && clock.GetElapsedTime(lastTelemetry) >= TimeSpan.FromSeconds(6)) Invalidate();
        return published;
    }

    public void Close()
    {
        closed = true;
        Invalidate();
    }

    private void Invalidate()
    {
        fresh = false;
        Reject();
    }

    private void Reject()
    {
        terminal = true;
        published = null;
        ClearRows();
    }

    private void ClearRows()
    {
        rows.Clear();
        bytes = 0;
        request = 0;
    }

    public void Receive(Guid sourceProcess, LiveAirportEvidence? current, string? line)
    {
        if (closed || sourceProcess != binding.ProcessInstance) return;
        Current(current);
        if (closed) return;
        if (line is null) { Close(); return; }
        // The native wire's largest field is 256 bytes before JSON escaping.
        if (line.Length > 16 * 1024) { Reject(); return; }
        try
        {
            using var doc = JsonDocument.Parse(line, new JsonDocumentOptions { MaxDepth = 4 });
            var msg = doc.RootElement;
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in msg.EnumerateObject())
                if (!names.Add(field.Name)) { Reject(); return; }
            var type = msg.GetProperty("type").GetString();
            switch (type)
            {
                case "connection":
                    switch (msg.GetProperty("status").GetString())
                    {
                        case "connected": connected = true; break;
                        case "telemetry_stale": Invalidate(); break;
                        case "closed" or "open_failed" or "telemetry_registration_failed" or "open_ack_timeout":
                            Close(); break;
                    }
                    break;
                case "telemetry" when connected:
                    Telemetry(msg);
                    break;
                case "facility" or "facilityRetry" or "facilityResult" when fresh:
                    Accept(msg, type, Encoding.UTF8.GetByteCount(line));
                    break;
            }
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException
            or KeyNotFoundException or FormatException or ArgumentException or OverflowException)
        {
            Reject();
        }
    }

    private void Telemetry(JsonElement msg)
    {
        var seq = msg.GetProperty("seq").GetUInt64();
        var next = msg.GetProperty("generation").GetUInt64();
        if (next < generation || seq <= sequence) return;
        if (next == 0 || msg.GetProperty("source").GetString() != "MSFS2024_SIMCONNECT"
            || !Coordinates(msg)) { Invalidate(); return; }
        if (next > generation)
        {
            Reject();
            terminal = false;
            generation = next;
            attempt = 0;
        }
        sequence = seq;
        lastTelemetry = clock.GetTimestamp();
        fresh = true;
    }

    private void Accept(JsonElement msg, string type, int size)
    {
        var gen = msg.GetProperty("generation").GetUInt64();
        if (gen != generation || terminal) return;
        var id = msg.GetProperty("requestId").GetUInt32();
        if (id == 0) { Reject(); return; }
        if (id < highestRequest || (id == highestRequest && request == 0)) return;
        // Priority control messages (retry) may precede the first telemetry.
        // Only the first observed tag can establish a later attempt.
        var number = msg.GetProperty("attempt").GetInt32();
        if (attempt == 0) attempt = number;
        if ((request != 0 && request != id) || number is < 1 or > 3 || number != attempt
            || msg.GetProperty("icao").GetString() != airport.Icao) { Reject(); return; }
        highestRequest = request = id;
        if (type == "facilityRetry")
        {
            if (attempt == 3) { Reject(); return; }
            ++attempt;
            ClearRows();
            return;
        }

        if (type == "facility")
        {
            var kind = msg.GetProperty("kind").GetString();
            // The SDK defines ItemIndex only for actual list children.
            var wireIndex = msg.GetProperty("index").GetUInt32();
            var index = kind == "airport" ? 0 : checked((int)wireIndex);
            if (kind is null || size > MaxBytes - bytes || rows.Count >= total
                || !ValidRow(msg, kind, index) || !rows.TryAdd((kind, index), msg.Clone()))
            {
                Reject();
                return;
            }
            bytes += size;
            return;
        }

        // Child indices are unique and bounded by the approved counts.
        // The Bridge may report a complete batch with missing taxi data:
        // only permit a zero count in place of an approved taxi list. Never
        // infer missing rows or a usable route from the historical ledger.
        if (!rows.TryGetValue(("airport", 0), out var root)) { Reject(); return; }
        var points = root.GetProperty("taxiPoints").GetInt32();
        var paths = root.GetProperty("taxiPaths").GetInt32();
        var taxi = points > 0 && paths > 0 ? "records-present" : "missing";
        if (rows.Count != total - airport.TaxiPoints - airport.TaxiPaths + points + paths
            || rows.Keys.Count(k => k.Kind == "taxiPoint") != points
            || rows.Keys.Count(k => k.Kind == "taxiPath") != paths
            || msg.GetProperty("status").GetString() != "complete"
            || msg.GetProperty("reason").GetString() != "sdk_end"
            || msg.GetProperty("region").GetString() != airport.Region
            || msg.GetProperty("taxiData").GetString() != taxi) { Reject(); return; }
        published = new(binding, airport.Icao, airport.Region, generation, id, attempt, taxi,
            Array.AsReadOnly(rows.Where(pair => taxi != "missing" || pair.Key.Kind is not ("taxiPoint" or "taxiPath"))
                .Select(pair => pair.Value).ToArray()));
        terminal = true;
        ClearRows();
    }

    private static bool Coordinates(JsonElement row) =>
        row.GetProperty("lat").GetDouble() is >= -90 and <= 90
        && row.GetProperty("lon").GetDouble() is >= -180 and <= 180;

    private bool ValidRow(JsonElement row, string kind, int index)
    {
        int Number(string field) => row.GetProperty(field).GetInt32();
        double Real(string field) => row.GetProperty(field).GetDouble();
        bool Finite(params string[] fields) => fields.All(f => double.IsFinite(Real(f)));
        bool Integers(params string[] fields) => fields.All(f => row.GetProperty(f).TryGetInt32(out _));
        bool Text(string field) => row.GetProperty(field).ValueKind == JsonValueKind.String;
        if (kind == "airport")
            return index == 0 && row.GetProperty("reportedIcao").GetString() == airport.Icao
                && row.GetProperty("region").GetString() == airport.Region
                && Real("lat") == airport.Latitude && Real("lon") == airport.Longitude
                && Real("elevationM") == airport.ElevationM && Integers("closed")
                && Number("runways") == airport.Runways && Number("parkingSpots") == airport.ParkingSpots
                && (Number("taxiPoints") == 0 || Number("taxiPoints") == airport.TaxiPoints)
                && (Number("taxiPaths") == 0 || Number("taxiPaths") == airport.TaxiPaths)
                && Number("taxiNames") == airport.TaxiNames && Number("jetways") == airport.Jetways
                && Number("starts") == airport.Starts && Number("approaches") == airport.Approaches;
        if (index < 0 || !counts.TryGetValue(kind, out var count) || index >= count) return false;
        var limit = Math.Max(airport.TaxiPoints, airport.ParkingSpots);
        return kind switch
        {
            "runway" => Coordinates(row) && Finite("elevationM", "headingDeg", "lengthM", "widthM")
                && Real("elevationM") is >= -1000 and <= 10000
                && Real("headingDeg") is >= 0 and <= 360
                && Real("lengthM") is > 0 and <= 15000
                && Real("widthM") is > 0 and <= 300
                && Integers("primaryNumber", "primaryDesignator", "secondaryNumber", "secondaryDesignator",
                    "primaryClosed", "secondaryClosed", "primaryTakeoff", "primaryLanding", "secondaryTakeoff", "secondaryLanding")
                && Number("primaryNumber") is >= 1 and <= 44
                && Number("secondaryNumber") is >= 1 and <= 44
                && Number("primaryDesignator") is >= 0 and <= 6
                && Number("secondaryDesignator") is >= 0 and <= 6
                && (Number("primaryNumber") <= 36 || Number("primaryDesignator") == 0)
                && (Number("secondaryNumber") <= 36 || Number("secondaryDesignator") == 0)
                && (Number("primaryNumber") != Number("secondaryNumber")
                    || Number("primaryDesignator") != Number("secondaryDesignator"))
                && Number("primaryClosed") is 0 or 1
                && Number("secondaryClosed") is 0 or 1
                && Number("primaryTakeoff") is 0 or 1
                && Number("primaryLanding") is 0 or 1
                && Number("secondaryTakeoff") is 0 or 1
                && Number("secondaryLanding") is 0 or 1,
            "taxiPoint" => Integers("pointType", "orientation") && Finite("biasXM", "biasZM"),
            "taxiPath" => Number("start") >= 0 && Number("start") < limit
                && Number("end") >= 0 && Number("end") < limit && Finite("widthM")
                && row.GetProperty("nameIndex").TryGetUInt32(out _)
                && Integers("pathType", "runwayNumber", "runwayDesignator"),
            "parking" => Finite("biasXM", "biasZM", "headingDeg", "radiusM")
                && Integers("parkingType", "pointType", "name", "suffix")
                && row.GetProperty("number").TryGetUInt32(out _),
            "taxiName" => Text("name"),
            "jetway" => Integers("parkingGate", "parkingSuffix", "parkingSpot"),
            "start" => Coordinates(row) && Finite("elevationM", "headingDeg")
                && Integers("number", "designator", "startType"),
            "approach" => Integers("approachType", "runwayNumber", "runwayDesignator")
                && Text("fafIcao") && Text("fafRegion") && Finite("fafHeadingDeg", "fafAltitudeM"),
            _ => false
        };
    }
}
