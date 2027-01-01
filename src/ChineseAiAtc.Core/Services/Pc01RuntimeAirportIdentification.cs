using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// PC-01 runtime dynamic identification (lin architecture correction
/// 2026-12-30): identification must work for a brand-new user who never
/// imported a scan ledger. Facilities are read on demand through the
/// Bridge from the simulator itself (default and third-party scenery
/// alike), matched reliably against the 270-airport project database
/// (identity / aliases / known coordinates), associated with the project
/// frequency plan, and cached with scenery-change invalidation.
///
/// The verified ledger is optional enhancement evidence only; it is never
/// a precondition. The 270-airport coverage counters are reported
/// separately and never block identification or ATC operation. Missing,
/// conflicting or unmatched facilities are reported as explicit runtime
/// states, never invented. The 270/270 acceptance standard is unchanged
/// and PC-01 is not checked off by this service.
/// </summary>
public sealed record Pc01BridgeFacility(
    string Ident, string? Name, string? Region,
    double Latitude, double Longitude, double? ElevationM,
    int? RunwayCount, int? TaxiwayCount, int? StandCount,
    string Source)
{
    /// <summary>Normalise untrusted source labels; unknown stays unknown.</summary>
    public string NormalizedSource => Source?.Trim().ToLowerInvariant() switch
    {
        "default" or "msfs-default" => "default",
        "third-party" or "thirdparty" or "community" => "third-party",
        "original-supplement" or "original" => "original-supplement",
        _ => "unknown"
    };

    public bool HasUsableRunway => RunwayCount is > 0;
}

public sealed record Pc01BridgeFacilityQuery(
    string Status, IReadOnlyList<Pc01BridgeFacility> Facilities,
    string SceneryVersion, int ProtocolVersion, string Detail)
{
    public bool IsComplete => Status == "complete" && ProtocolVersion == Pc01RuntimeAirportIdentification.ProtocolVersion;

    public static Pc01BridgeFacilityQuery Failed(string status, string detail) =>
        new(status, [], "", Pc01RuntimeAirportIdentification.ProtocolVersion, detail);
}

/// <summary>
/// Bridge on-demand facility source. Host wiring (main chat) implements
/// this over the Bridge process: nearby uses
/// <c>--airport-nearby &lt;lat&gt; &lt;lon&gt; &lt;radiusNm&gt;</c>
/// (SimConnect reality-bubble facility list, protocol v1 JSON lines),
/// by-ident uses the existing <c>--airport-facility &lt;ident&gt;</c> path.
/// Implementations must fail closed (non-complete status) on timeout,
/// protocol mismatch or malformed output instead of returning guesses.
/// </summary>
public interface IPc01BridgeFacilitySource
{
    Task<Pc01BridgeFacilityQuery> QueryNearbyAsync(
        double latitude, double longitude, double radiusNauticalMiles,
        CancellationToken cancellationToken = default);

    Task<Pc01BridgeFacilityQuery> QueryByIdentAsync(
        string ident, CancellationToken cancellationToken = default);
}

public sealed class Pc01RuntimeAirportIdentification
{
    public const int ProtocolVersion = 1;
    public const double DefaultRadiusNauticalMiles = 5.0;
    public const double AmbiguityMarginNauticalMiles = 1.0;
    public static readonly TimeSpan DefaultQueryTimeout = TimeSpan.FromSeconds(15);

    public sealed record ProjectAirport(
        string AirportRecordId, string CatalogName,
        IReadOnlyList<string> KnownIdents, IReadOnlyList<string> Names,
        double? Latitude, double? Longitude, bool LedgerVerified);

    public sealed record RuntimeIdentification(
        string Status, ProjectAirport? Airport, Pc01BridgeFacility? Facility,
        FrequencyAirport? Frequencies, double? DistanceNauticalMiles,
        string Evidence, string Detail)
    {
        /// <summary>A unique simulator runway facility, independently of a project ATC binding.
        /// This authorizes display of geometry only, never a station or clearance.</summary>
        public bool SimulatorFacilityConfirmed { get; init; }
    }

    /// <summary>Coverage is statistics only; it never gates operation.</summary>
    public sealed record Coverage(
        int DatabaseCoverage, int DynamicIdentificationCapability,
        int LedgerVerifiedFacilityAvailable, int RuntimeObservedAvailable);

    private readonly IReadOnlyList<ProjectAirport> _airports;
    private readonly Dictionary<string, FrequencyAirport> _frequencies;
    private readonly IPc01BridgeFacilitySource _bridge;
    private readonly TimeSpan _queryTimeout;
    private readonly Pc01OnDemandFacilityCache<Pc01BridgeFacility> _facilityCache;

    public Pc01RuntimeAirportIdentification(
        AirportCatalog catalog,
        IPc01BridgeFacilitySource bridge,
        FrequencyPlan? frequencyPlan = null,
        MsfsAirportMappingLedger? ledger = null,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? aliasesByRecordId = null,
        TimeSpan? queryTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
        _queryTimeout = queryTimeout ?? DefaultQueryTimeout;
        if (_queryTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(queryTimeout));

        var frequencyById = (frequencyPlan?.Airports ?? [])
            .Where(a => !string.IsNullOrWhiteSpace(a.AirportRecordId))
            .GroupBy(a => a.AirportRecordId!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var ledgerById = (ledger?.AirportMappings ?? [])
            .GroupBy(row => row.AirportRecordId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        _airports = catalog.AirportRecords.Select(record =>
        {
            var row = ledgerById.GetValueOrDefault(record.Id);
            var verified = row is { MatchStatus: MsfsAirportMappingStatuses.VerifiedMatch }
                && row.Facility is not null;
            var idents = new List<string>();
            if (!string.IsNullOrWhiteSpace(record.SimulatorAirportIdent))
                idents.Add(record.SimulatorAirportIdent.Trim().ToUpperInvariant());
            if (frequencyById.TryGetValue(record.Id, out var frequencyAirport)
                && !string.IsNullOrWhiteSpace(frequencyAirport.SimAirportIdent))
                idents.Add(frequencyAirport.SimAirportIdent.Trim().ToUpperInvariant());
            if (verified && !string.IsNullOrWhiteSpace(row!.Facility!.Icao))
                idents.Add(row.Facility.Icao.Trim().ToUpperInvariant());
            var names = new List<string> { (record.AirportName ?? "").Trim() };
            // The simulator often omits a verified city prefix: for example,
            // 上海虹桥国际机场 -> 虹桥机场. Derive an exact short-name candidate
            // from the existing catalog, never guess by substring/fuzzy match.
            // MatchProject still requires a unique name across all records.
            var coreName = SimulatorFacilityIdentityMapping.NormalizeAirportName(record.AirportName);
            var city = SimulatorFacilityIdentityMapping.NormalizeAirportName(record.CityName);
            if (record.CityMappingStatus == "verified" && city.Length >= 2
                && coreName.StartsWith(city, StringComparison.Ordinal)
                && coreName.Length - city.Length >= 2)
                names.Add(coreName[city.Length..]);
            if (verified && !string.IsNullOrWhiteSpace(row!.Facility!.AirportName))
                names.Add(row.Facility.AirportName.Trim());
            if (aliasesByRecordId is not null
                && aliasesByRecordId.TryGetValue(record.Id, out var aliases))
                names.AddRange(aliases.Where(a => !string.IsNullOrWhiteSpace(a))
                    .Select(a => a.Trim()));
            return new ProjectAirport(
                record.Id, (record.AirportName ?? "").Trim(),
                idents.Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                names.Where(n => n.Length > 0)
                    .Distinct(StringComparer.Ordinal).ToList(),
                verified ? row!.Facility!.Latitude : null,
                verified ? row!.Facility!.Longitude : null,
                verified);
        }).ToList();
        _frequencies = frequencyById;
        _facilityCache = new Pc01OnDemandFacilityCache<Pc01BridgeFacility>(
            async (ident, ct) =>
            {
                var query = await QueryWithTimeout(
                    token => _bridge.QueryByIdentAsync(ident, token), ct)
                    .ConfigureAwait(false);
                return query is { IsComplete: true } && query.Facilities.Count == 1
                    && query.Facilities[0] is { } facility
                    && string.Equals(facility.Ident, ident, StringComparison.OrdinalIgnoreCase)
                    && ValidPosition(facility.Latitude, facility.Longitude)
                    ? facility : null;
            });
    }

    public Coverage GetCoverage(int runtimeObservedAvailable = 0) => new(
        _airports.Count,
        _airports.Count(a => a.Names.Count > 0 || a.KnownIdents.Count > 0),
        _airports.Count(a => a.LedgerVerified),
        Math.Max(0, runtimeObservedAvailable));

    public void NotifySceneryChanged(string sceneryVersion) =>
        _facilityCache.NotifySceneryChanged(sceneryVersion);

    public void InvalidateFacilityCache() => _facilityCache.InvalidateAll();

    /// <summary>
    /// Identify the current airport at runtime: Bridge nearby facilities +
    /// aircraft position + project database. Works with no ledger at all.
    /// </summary>
    public async Task<RuntimeIdentification> IdentifyCurrentAsync(
        double latitude, double longitude,
        double radiusNauticalMiles = DefaultRadiusNauticalMiles,
        DateTimeOffset? now = null, CancellationToken cancellationToken = default)
    {
        if (!ValidPosition(latitude, longitude)
            || !double.IsFinite(radiusNauticalMiles) || radiusNauticalMiles <= 0)
            return new("invalid-position", null, null, null, null, "none",
                "Aircraft coordinates or radius invalid.");
        var query = await QueryWithTimeout(
            ct => _bridge.QueryNearbyAsync(latitude, longitude, radiusNauticalMiles, ct),
            cancellationToken).ConfigureAwait(false);
        if (!query.IsComplete)
            return new("bridge-unavailable", null, null, null, null, "none",
                $"Bridge facility query not complete ({query.Status}): {query.Detail}");

        var nearby = LocalTcAirportCandidates.ByDistance(query.Facilities, latitude, longitude,
            radiusNauticalMiles).ToList();
        if (nearby.Count == 0)
            return new("facility-unavailable", null, null, null, null, "bridge-nearby",
                "No simulator facility within radius; airport may be missing in scenery.");

        // Nationwide licensed mainland transport airport scope. The reality
        // bubble includes scenery-local five-character IDs, helipads and
        // other unrelated facilities. Do not query these unless explicitly
        // known to the project. They must not veto a real transport airport.
        var ranked = nearby.Where(x => IsProjectIdentifierCandidate(x.Facility.Ident)).ToList();
        var skipped = nearby.Count - ranked.Count;
        if (ranked.Count == 0)
            return new("unmatched-facility", null, nearby[0].Facility, null, nearby[0].Distance,
                "bridge-nearby", "Nearby facilities are outside the project transport airport identifier scope.");

        // Resolve details independently. An invalid or slow distant facility
        // cannot veto an already confirmed nearer airport. A failed closer
        // or similarly close eligible candidate remains an explicit blocker.
        var detailed = new List<(Pc01BridgeFacility Facility, double Distance)>();
        var failures = new List<RuntimeIdentification>();
        double? nearestConfirmedDistance = null;
        foreach (var candidate in ranked)
        {
            // By-ident roots may differ from nearby coordinates by up to 1nm.
            // Include that uncertainty in the early-stop bound.
            if (nearestConfirmedDistance is { } confirmed
                && candidate.Distance > confirmed + AmbiguityMarginNauticalMiles + 1.0)
                break;

            var facility = candidate.Facility;
            if (ranked.Count(x => string.Equals(x.Facility.Ident, facility.Ident,
                    StringComparison.OrdinalIgnoreCase)) != 1)
            {
                failures.Add(new("ambiguous", null, facility, null, candidate.Distance,
                    "bridge-nearby", "Multiple nearby facilities share the same identifier."));
                continue;
            }
            if (string.IsNullOrWhiteSpace(facility.Name) || facility.RunwayCount is null)
            {
                var detail = await QueryWithTimeout(
                    ct => _bridge.QueryByIdentAsync(facility.Ident, ct), cancellationToken)
                    .ConfigureAwait(false);
                if (!detail.IsComplete || detail.Facilities.Count != 1)
                {
                    failures.Add(new("bridge-unavailable", null, facility, null, candidate.Distance,
                        "bridge-nearby", $"Facility detail not complete ({facility.Ident}): {detail.Detail}"));
                    continue;
                }
                var root = detail.Facilities[0];
                // Empty list-region is missing metadata, not a contradiction.
                // Explicit nonempty region disagreement still fails closed.
                if (!string.Equals(root.Ident, facility.Ident, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrWhiteSpace(root.Region) && !string.IsNullOrWhiteSpace(facility.Region)
                        && !string.Equals(root.Region, facility.Region, StringComparison.OrdinalIgnoreCase))
                    || !ValidPosition(root.Latitude, root.Longitude)
                    || Pc01DynamicAirportIdentification.DistanceNm(facility.Latitude, facility.Longitude,
                        root.Latitude, root.Longitude) > 1.0
                    || root.RunwayCount is null || string.IsNullOrWhiteSpace(root.Name))
                {
                    failures.Add(new("conflict", null, facility, null, candidate.Distance,
                        "bridge-nearby", "Nearby facility and by-ident detail do not agree."));
                    continue;
                }
                facility = root;
            }
            var distance = Pc01DynamicAirportIdentification.DistanceNm(latitude, longitude,
                facility.Latitude, facility.Longitude);
            if (distance <= radiusNauticalMiles)
            {
                detailed.Add((facility, distance));
                if (facility.HasUsableRunway && MatchProject(facility).Airport is not null)
                    nearestConfirmedDistance = Math.Min(nearestConfirmedDistance ?? distance, distance);
            }
        }
        var matched = detailed.OrderBy(x => x.Distance)
            .Select(x => (x.Facility, x.Distance, Match: MatchProject(x.Facility)))
            .ToList();
        var usable = matched.Where(x => x.Match.Airport is not null).ToList();
        if (usable.Count == 0)
        {
            if (failures.Count != 0)
                return failures.OrderBy(f => f.DistanceNauticalMiles).First();
            if (matched.Count == 0)
                return new("facility-unavailable", null, null, null, null,
                    "bridge-nearby", "No confirmed facility within radius.");
            // LocalTC chooses the nearest runway-equipped airport, not the nearest helipad.
            // Retain the project mismatch status, but make a unique actual simulator airport
            // available for display when there is no conflicting/ambiguous candidate.
            var nearest = matched.FirstOrDefault(x => x.Facility.HasUsableRunway);
            if (nearest.Match is null) nearest = matched[0];
            var physicalConfirmed = nearest.Match.Status == "unmatched-facility"
                && nearest.Facility.HasUsableRunway && nearest.Facility.ElevationM is { } elevation
                && double.IsFinite(elevation) && !string.IsNullOrWhiteSpace(nearest.Facility.Name)
                && !matched.Any(x => !ReferenceEquals(x.Facility, nearest.Facility)
                    && (x.Facility.HasUsableRunway || x.Match.Status is "conflict" or "ambiguous")
                    && x.Distance <= nearest.Distance + AmbiguityMarginNauticalMiles);
            return new(nearest.Match.Status, null, nearest.Facility, null,
                nearest.Distance, "bridge-nearby", nearest.Match.Detail)
                { SimulatorFacilityConfirmed = physicalConfirmed };
        }
        var top = usable[0];
        // Failed candidates' list coordinates are approximate. Account for
        // up to 1nm difference instead of choosing a farther airport blindly.
        var blocker = failures.Where(f => f.DistanceNauticalMiles <= top.Distance
                + AmbiguityMarginNauticalMiles + 1.0)
            .OrderBy(f => f.DistanceNauticalMiles).FirstOrDefault();
        if (blocker is not null)
            return blocker;
        var conflict = matched.FirstOrDefault(x => x.Match.Airport is null
            && (x.Match.Status is "conflict" or "ambiguous"
                || (x.Facility.HasUsableRunway && x.Distance < top.Distance))
            && x.Distance <= top.Distance + AmbiguityMarginNauticalMiles);
        if (conflict.Match is not null)
            return new(conflict.Match.Status, null, conflict.Facility, null,
                conflict.Distance, "bridge-nearby", conflict.Match.Detail);
        var rival = usable.Skip(1).FirstOrDefault(x =>
            x.Match.Airport!.AirportRecordId != top.Match.Airport!.AirportRecordId
            || !string.Equals(x.Facility.Ident, top.Facility.Ident, StringComparison.OrdinalIgnoreCase));
        if (rival.Match is not null
            && rival.Distance - top.Distance < AmbiguityMarginNauticalMiles)
            return new("ambiguous", null, top.Facility, null, top.Distance,
                "bridge-nearby",
                "Multiple project airport facilities within ambiguity margin; not guessed.");
        if (top.Facility.RunwayCount is not > 0)
            return new("facility-incomplete", top.Match.Airport, top.Facility,
                FrequenciesFor(top.Match.Airport), top.Distance, top.Match.Evidence,
                "Simulator facility exists but has no runway; identified as incomplete, not usable for flight.");
        return new("identified", top.Match.Airport, top.Facility,
            FrequenciesFor(top.Match.Airport), top.Distance, top.Match.Evidence,
            $"Identified at runtime from Bridge facility ({top.Facility.NormalizedSource} scenery); no ledger required. "
            + $"Skipped {skipped} out-of-scope nearby facilities.")
            { SimulatorFacilityConfirmed = true };
    }

    /// <summary>
    /// Resolve a flight-plan ident at runtime through the Bridge, then
    /// match the returned facility to the project database by ident/name.
    /// </summary>
    public async Task<RuntimeIdentification> ResolveFlightPlanIdentAsync(
        string? ident, DateTimeOffset? now = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ident))
            return new("unresolved", null, null, null, null, "none",
                "Flight-plan ident empty.");
        var wanted = ident.Trim().ToUpperInvariant();
        if (!IsProjectIdentifierCandidate(wanted))
            return new("unmatched-facility", null, null, null, null, "none",
                "Flight-plan identifier is outside the project transport airport scope.");
        var (facility, cacheStatus) = await _facilityCache.GetAsync(
            wanted, now ?? DateTimeOffset.UtcNow, cancellationToken)
            .ConfigureAwait(false);
        if (facility is null)
            return new(cacheStatus == "facility-unavailable"
                    ? "facility-unavailable" : "bridge-unavailable",
                null, null, null, null, "bridge-by-ident",
                "Bridge could not return a complete facility for this ident; not resolved by guessing.");
        var match = MatchProject(facility);
        if (match.Airport is null)
            return new(match.Status, null, facility, null, null,
                "bridge-by-ident", match.Detail);
        if (facility.RunwayCount is not > 0)
            return new("facility-incomplete", match.Airport, facility,
                FrequenciesFor(match.Airport), null, match.Evidence,
                "Simulator facility exists but has no runway.");
        return new("identified", match.Airport, facility,
            FrequenciesFor(match.Airport), null, match.Evidence,
            $"Resolved at runtime from Bridge facility ({facility.NormalizedSource} scenery, cache {cacheStatus}).");
    }

    private FrequencyAirport? FrequenciesFor(ProjectAirport? airport) =>
        airport is not null && _frequencies.TryGetValue(airport.AirportRecordId, out var f)
            ? f : null;

    private sealed record ProjectMatch(
        ProjectAirport? Airport, string Status, string Evidence, string Detail);

    private bool IsProjectIdentifierCandidate(string ident)
    {
        var code = ident.Trim().ToUpperInvariant();
        return (code.Length == 4 && code[0] == 'Z' && code.Skip(1).All(ch => ch is >= 'A' and <= 'Z'))
            || _airports.Any(a => a.KnownIdents.Contains(code, StringComparer.OrdinalIgnoreCase));
    }

    private ProjectMatch MatchProject(Pc01BridgeFacility facility)
    {
        if (!IsProjectIdentifierCandidate(facility.Ident))
            return new(null, "unmatched-facility", "bridge-facility",
                "Facility identifier is outside the project transport airport scope.");
        var identMatches = _airports.Where(a => a.KnownIdents.Any(id =>
            string.Equals(id, facility.Ident.Trim(), StringComparison.OrdinalIgnoreCase)))
            .ToList();
        var facilityCore = SimulatorFacilityIdentityMapping.NormalizeAirportName(facility.Name);
        var nameMatches = facilityCore.Length == 0
            ? []
            : _airports.Where(a => a.Names.Any(n =>
                SimulatorFacilityIdentityMapping.NormalizeAirportName(n) == facilityCore))
                .ToList();
        if (identMatches.Count > 1 || nameMatches.Count > 1)
            return new(null, "ambiguous", "bridge-facility",
                "Facility ident/name matches multiple project airports; not guessed.");
        var byIdent = identMatches.SingleOrDefault();
        var byName = nameMatches.SingleOrDefault();
        if (byIdent is not null && byName is not null
            && byIdent.AirportRecordId != byName.AirportRecordId)
            return new(null, "conflict", "bridge-facility",
                "Facility ident and name point to different project airports (possible old/new site conflict); not bound.");
        var airport = byIdent ?? byName;
        if (airport is null)
            return new(null, "unmatched-facility", "bridge-facility",
                "Simulator facility exists but does not reliably match any of the 270 project airports.");
        // Known project coordinates (ledger enhancement) must agree with the
        // live facility; a far-away same-name facility is a conflict.
        if (airport.Latitude is { } lat && airport.Longitude is { } lon
            && Pc01DynamicAirportIdentification.DistanceNm(
                lat, lon, facility.Latitude, facility.Longitude) > DefaultRadiusNauticalMiles)
            return new(null, "conflict", "bridge-facility",
                "Facility position contradicts known project airport position; not bound.");
        return new(airport, "matched",
            byIdent is not null && byName is not null ? "ident+name"
                : byIdent is not null ? "ident" : "name",
            "Matched project airport from live simulator facility.");
    }

    private async Task<Pc01BridgeFacilityQuery> QueryWithTimeout(
        Func<CancellationToken, Task<Pc01BridgeFacilityQuery>> query,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_queryTimeout);
        try
        {
            return await query(timeout.Token).ConfigureAwait(false)
                ?? Pc01BridgeFacilityQuery.Failed("bridge-unavailable", "Bridge returned no result.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Pc01BridgeFacilityQuery.Failed("bridge-timeout",
                $"Bridge facility query exceeded {_queryTimeout.TotalSeconds:0}s.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return Pc01BridgeFacilityQuery.Failed("bridge-unavailable", ex.Message);
        }
    }

    private static bool ValidPosition(double lat, double lon) =>
        double.IsFinite(lat) && double.IsFinite(lon)
        && lat is >= -90 and <= 90 && lon is >= -180 and <= 180;

    /// <summary>
    /// Parse Bridge protocol v1 JSON lines
    /// (<c>pc01NearbyFacility</c> rows + terminal <c>pc01NearbyResult</c>).
    /// Fail-closed: wrong protocol version, missing terminal row, invalid
    /// coordinates/counts or malformed JSON make the query non-complete.
    /// </summary>
    public static Pc01BridgeFacilityQuery ParseBridgeNearbyLines(IEnumerable<string> lines)
    {
        var facilities = new List<Pc01BridgeFacility>();
        string? terminalStatus = null;
        var sceneryVersion = "";
        var connected = false;
        try
        {
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                var type = root.GetProperty("type").GetString();
                if (root.TryGetProperty("protocolVersion", out var version)
                    && version.GetInt32() != ProtocolVersion)
                    return Pc01BridgeFacilityQuery.Failed("protocol-mismatch",
                        "Bridge facility protocol version mismatch.");
                if (terminalStatus is not null)
                    return Pc01BridgeFacilityQuery.Failed("protocol-mismatch",
                        "Unexpected message after nearby terminal result.");
                switch (type)
                {
                    case "connection":
                        // Native Bridge emits its SimConnect open acknowledgement
                        // before facility rows. Other statuses are actual failures.
                        var connection = root.GetProperty("status").GetString();
                        if (connection != "connected" || connected || facilities.Count != 0)
                            return Pc01BridgeFacilityQuery.Failed("bridge-unavailable",
                                $"Bridge connection status: {connection}.");
                        connected = true;
                        break;
                    case "pc01NearbyFacility":
                    {
                        var ident = root.GetProperty("icao").GetString() ?? "";
                        var lat = root.GetProperty("lat").GetDouble();
                        var lon = root.GetProperty("lon").GetDouble();
                        if (string.IsNullOrWhiteSpace(ident) || !ValidPosition(lat, lon))
                            return Pc01BridgeFacilityQuery.Failed("invalid-facility-row",
                                "Bridge facility row has invalid ident or coordinates.");
                        facilities.Add(new Pc01BridgeFacility(
                            ident.Trim().ToUpperInvariant(),
                            OptionalString(root, "name"),
                            OptionalString(root, "region"),
                            lat, lon,
                            OptionalDouble(root, "elevationM"),
                            OptionalCount(root, "runways"),
                            OptionalCount(root, "taxiways"),
                            OptionalCount(root, "stands"),
                            OptionalString(root, "source") ?? "unknown"));
                        break;
                    }
                    case "pc01NearbyResult":
                        terminalStatus = root.GetProperty("status").GetString();
                        sceneryVersion = OptionalString(root, "sceneryVersion") ?? "";
                        if (root.TryGetProperty("emitted", out var emitted)
                            && (!emitted.TryGetInt32(out var count) || count != facilities.Count))
                            return Pc01BridgeFacilityQuery.Failed("invalid-bridge-output",
                                "Nearby emitted row count does not match received rows.");
                        break;
                    default:
                        return Pc01BridgeFacilityQuery.Failed("protocol-mismatch",
                            $"Unexpected Bridge facility message type '{type}'.");
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException
            or KeyNotFoundException or FormatException)
        {
            return Pc01BridgeFacilityQuery.Failed("invalid-bridge-output", ex.Message);
        }
        return terminalStatus switch
        {
            "complete" => new("complete", facilities, sceneryVersion, ProtocolVersion,
                "Bridge nearby facility query complete."),
            null => Pc01BridgeFacilityQuery.Failed("incomplete-bridge-output",
                "Bridge nearby query ended without a terminal result."),
            _ => Pc01BridgeFacilityQuery.Failed(terminalStatus,
                "Bridge nearby facility query did not complete.")
        };
    }

    private static string? OptionalString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static double? OptionalDouble(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetDouble(out var number) && double.IsFinite(number)
            ? number : null;

    private static int? OptionalCount(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt32(out var count) || count < 0)
            return null;
        return count;
    }
}
