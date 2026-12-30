using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// PC-01 dynamic airport identification (lin architecture directive
/// 2026-12-30): normal operation must NOT require a nationwide pre-scan or
/// a static mapping ledger import. The 270-airport identity database and
/// the 171 verified facilities are retained as evidence; after connecting
/// to MSFS the current airport is identified from aircraft coordinates plus
/// simulator facility identity/name hints, flight-plan departure/destination
/// are resolved automatically, and facility details are loaded on demand
/// through a cache that invalidates on scenery changes.
///
/// Boundaries: dynamic identification never invents a facility. An airport
/// whose simulator facility is missing/unverified is reported as such, old/
/// new-site conflicts stay ambiguous, and the three counters (database
/// coverage, dynamic identification capability, actual simulator facility
/// availability) are reported separately. The 270/270 standard is unchanged.
/// Host/UI wiring is intentionally left to the main chat / UI owners; this
/// is the PC-01 business interface they consume.
/// </summary>
public sealed class Pc01DynamicAirportIdentification
{
    public sealed record IdentityEntry(
        string AirportRecordId, string CatalogName, string? VerifiedIdent,
        string? FacilityName, double? Latitude, double? Longitude,
        bool FacilityVerified);

    public sealed record Identification(
        string Status, IdentityEntry? Airport, double? DistanceNauticalMiles,
        string Detail);

    public sealed record Coverage(
        int DatabaseCoverage, int DynamicIdentificationCapability,
        int SimulatorFacilityAvailable);

    public const double DefaultRadiusNauticalMiles = 5.0;
    public const double DefaultAmbiguityMarginNauticalMiles = 1.0;

    private readonly IReadOnlyList<IdentityEntry> _entries;
    private readonly Dictionary<string, IdentityEntry> _byIdent;
    private readonly HashSet<string> _duplicateIdents;

    public Pc01DynamicAirportIdentification(
        AirportCatalog catalog, MsfsAirportMappingLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(ledger);
        var ledgerById = ledger.AirportMappings
            .ToDictionary(row => row.AirportRecordId, StringComparer.Ordinal);
        _entries = catalog.AirportRecords.Select(record =>
        {
            var row = ledgerById.GetValueOrDefault(record.Id);
            var verified = row is { MatchStatus: MsfsAirportMappingStatuses.VerifiedMatch }
                && row.Facility is not null;
            return new IdentityEntry(
                record.Id, (record.AirportName ?? "").Trim(),
                verified ? row!.Facility!.Icao : null,
                verified ? row!.Facility!.AirportName : null,
                verified ? row!.Facility!.Latitude : null,
                verified ? row!.Facility!.Longitude : null,
                verified);
        }).ToList();
        var identGroups = _entries.Where(e => e.VerifiedIdent is not null)
            .GroupBy(e => e.VerifiedIdent!, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _byIdent = identGroups.Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single(), StringComparer.OrdinalIgnoreCase);
        // A duplicated verified ident is a data conflict, reported as such
        // instead of looking like an ordinary unresolved ident.
        _duplicateIdents = identGroups.Where(g => g.Count() > 1)
            .Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public Coverage GetCoverage() => new(
        _entries.Count,
        _entries.Count(e => e.FacilityVerified),
        _entries.Count(e => e.FacilityVerified));

    internal static double DistanceNm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusNm = 3440.065;
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0)
            * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * earthRadiusNm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    /// <summary>
    /// Identify the current airport from aircraft position and optional
    /// simulator hints (facility ident/name as reported by the sim, which
    /// covers default and third-party scenery alike). Fail-closed:
    /// non-finite coordinates, no verified facility in radius, ambiguity
    /// between two facilities, or a hint that contradicts position all
    /// return a non-identified status instead of a guess.
    /// </summary>
    public Identification IdentifyCurrent(
        double latitude, double longitude,
        string? simulatorIdentHint = null, string? simulatorNameHint = null,
        double radiusNauticalMiles = DefaultRadiusNauticalMiles)
    {
        if (!double.IsFinite(latitude) || !double.IsFinite(longitude)
            || latitude is < -90 or > 90 || longitude is < -180 or > 180)
            return new("invalid-position", null, null, "Aircraft coordinates invalid.");
        if (!double.IsFinite(radiusNauticalMiles) || radiusNauticalMiles <= 0)
            return new("invalid-position", null, null, "Identification radius invalid.");

        var ranked = _entries
            .Where(e => e.FacilityVerified && e.Latitude is not null && e.Longitude is not null)
            .Select(e => (Entry: e, Distance: DistanceNm(
                latitude, longitude, e.Latitude!.Value, e.Longitude!.Value)))
            .Where(x => x.Distance <= radiusNauticalMiles)
            .OrderBy(x => x.Distance)
            .ToList();

        IdentityEntry? hinted = null;
        if (!string.IsNullOrWhiteSpace(simulatorIdentHint)
            && _byIdent.TryGetValue(simulatorIdentHint.Trim(), out var byIdent))
            hinted = byIdent;
        else if (!string.IsNullOrWhiteSpace(simulatorNameHint))
        {
            var hintCore = SimulatorFacilityIdentityMapping.NormalizeAirportName(simulatorNameHint);
            var nameMatches = _entries.Where(e => e.FacilityVerified && hintCore.Length > 0
                && (SimulatorFacilityIdentityMapping.NormalizeAirportName(e.FacilityName) == hintCore
                    || SimulatorFacilityIdentityMapping.NormalizeAirportName(e.CatalogName) == hintCore))
                .ToList();
            if (nameMatches.Count == 1) hinted = nameMatches[0];
            else if (nameMatches.Count > 1)
                return new("ambiguous", null, null,
                    "Simulator facility name matches multiple verified airports.");
        }

        if (ranked.Count == 0)
            return new("facility-unavailable", hinted, null,
                hinted is null
                    ? "No verified simulator facility within radius; airport not identified, facility may be missing."
                    : "Simulator hint matches a verified airport but position is outside its radius; not identified.");
        var nearest = ranked[0];
        if (ranked.Count > 1
            && ranked[1].Distance - nearest.Distance < DefaultAmbiguityMarginNauticalMiles
            && hinted is null)
            return new("ambiguous", null, nearest.Distance,
                "Two verified facilities within ambiguity margin; not guessed.");
        if (hinted is not null && hinted.AirportRecordId != nearest.Entry.AirportRecordId)
            return new("conflict", null, nearest.Distance,
                "Simulator identity hint contradicts aircraft position (possible old/new site or scenery conflict); not bound.");
        return new("identified", nearest.Entry, nearest.Distance,
            hinted is null ? "Identified by aircraft position."
                           : "Identified by aircraft position and simulator identity hint.");
    }

    /// <summary>Resolve a flight-plan ident (SimBrief or manual) automatically.</summary>
    public Identification ResolveFlightPlanIdent(string? ident)
    {
        if (string.IsNullOrWhiteSpace(ident))
            return new("unresolved", null, null, "Flight-plan ident empty.");
        if (_duplicateIdents.Contains(ident.Trim()))
            return new("conflict", null, null,
                "Ident is bound to multiple verified airports; data conflict, not resolved.");
        return _byIdent.TryGetValue(ident.Trim(), out var entry)
            ? new("identified", entry, null, "Resolved from verified facility identity.")
            : new("unresolved", null, null,
                "Ident has no verified simulator facility; not resolved by guessing.");
    }

    /// <summary>
    /// Resolve a manually entered airport name (catalog name or verified
    /// facility name, normalised) for flight plans without an ident.
    /// Unique verified match only; unverified/missing airports and
    /// ambiguous names stay unresolved/ambiguous, never guessed.
    /// </summary>
    public Identification ResolveByName(string? name)
    {
        var core = SimulatorFacilityIdentityMapping.NormalizeAirportName(name);
        if (core.Length == 0)
            return new("unresolved", null, null, "Airport name empty.");
        var matches = _entries.Where(e => e.FacilityVerified
            && (SimulatorFacilityIdentityMapping.NormalizeAirportName(e.CatalogName) == core
                || SimulatorFacilityIdentityMapping.NormalizeAirportName(e.FacilityName) == core))
            .ToList();
        return matches.Count switch
        {
            1 => new("identified", matches[0], null,
                "Resolved from unique verified airport name."),
            > 1 => new("ambiguous", null, null,
                "Airport name matches multiple verified airports."),
            _ => new("unresolved", null, null,
                "No verified simulator facility for this name; not resolved by guessing.")
        };
    }

    public (Identification Departure, Identification Destination) ResolveFlightPlan(
        string? departureIdent, string? destinationIdent) =>
        (ResolveFlightPlanIdent(departureIdent), ResolveFlightPlanIdent(destinationIdent));
}

/// <summary>
/// On-demand facility detail cache: details (runways/taxiways/aprons/stands)
/// are loaded through the Bridge only for the current/relevant airports,
/// cached with a TTL, and invalidated when the scenery set changes
/// (default or third-party install/update) or explicitly. A failed reload
/// never presents stale data as fresh.
/// </summary>
public sealed class Pc01OnDemandFacilityCache<TDetail> where TDetail : class
{
    private sealed record Slot(TDetail Detail, DateTimeOffset LoadedAt, string SceneryVersion);

    private readonly Func<string, CancellationToken, Task<TDetail?>> _loader;
    private readonly TimeSpan _ttl;
    private readonly Dictionary<string, Slot> _slots = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _gate = new();
    private string _sceneryVersion = "";

    public Pc01OnDemandFacilityCache(
        Func<string, CancellationToken, Task<TDetail?>> loader, TimeSpan? ttl = null)
    {
        _loader = loader ?? throw new ArgumentNullException(nameof(loader));
        _ttl = ttl ?? TimeSpan.FromMinutes(30);
        if (_ttl <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(ttl));
    }

    /// <summary>Call when the installed scenery set changes; drops all cache.</summary>
    public void NotifySceneryChanged(string sceneryVersion)
    {
        lock (_gate)
        {
            _sceneryVersion = sceneryVersion ?? "";
            _slots.Clear();
        }
    }

    public void Invalidate(string ident)
    {
        lock (_gate) _slots.Remove(ident ?? "");
    }

    /// <summary>Drop every cached detail without changing scenery version
    /// (e.g. Bridge reconnect, where facility data may have changed).</summary>
    public void InvalidateAll()
    {
        lock (_gate) _slots.Clear();
    }

    public int CachedCount
    {
        get { lock (_gate) return _slots.Count; }
    }

    public async Task<(TDetail? Detail, string Status)> GetAsync(
        string ident, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ident)) return (null, "invalid-ident");
        Slot? slot;
        string version;
        lock (_gate)
        {
            _slots.TryGetValue(ident.Trim(), out slot);
            version = _sceneryVersion;
        }
        if (slot is not null && slot.SceneryVersion == version
            && now - slot.LoadedAt < _ttl && now >= slot.LoadedAt)
            return (slot.Detail, "cache-hit");
        TDetail? loaded;
        try
        {
            loaded = await _loader(ident.Trim(), cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            // Stale data from a previous scenery set is not served at all.
            return slot is null || slot.SceneryVersion != version
                ? (null, "load-failed")
                : (slot.Detail, "stale-load-failed");
        }
        if (loaded is null)
        {
            lock (_gate) _slots.Remove(ident.Trim());
            return (null, "facility-unavailable");
        }
        lock (_gate)
        {
            // Scenery changed while loading: the detail may describe the
            // old scenery set, so return it labelled and do not cache it.
            if (_sceneryVersion != version)
                return (loaded, "loaded-scenery-changed");
            _slots[ident.Trim()] = new(loaded, now, version);
        }
        return (loaded, "loaded");
    }
}
