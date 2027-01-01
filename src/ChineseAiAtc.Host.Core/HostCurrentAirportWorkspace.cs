using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Deterministic aircraft-position based airport recognition for the Host.
/// Live facility identification is consumed directly; verified ledger entries
/// remain optional fallback reference evidence. The workspace never guesses an
/// airport, never selects an active ATC position by itself and never tunes a
/// radio; it only loads the project-authored data set after a unique match.
/// </summary>
public enum HostCurrentAirportState
{
    NoTelemetry,
    StaleTelemetry,
    MappingUnavailable,
    Unmatched,
    Ambiguous,
    Identified,
    FacilityIdentified
}

public sealed record HostCurrentAirportPosition(
    string PositionId,
    string DisplayName,
    string Station,
    decimal FrequencyMHz,
    decimal SpacingKHz,
    bool Enabled,
    bool FrequencyEnabled,
    IReadOnlyList<string> CombinedWithPositionIds,
    IReadOnlyList<string> HandoffTargetPositionIds)
{
    public string FrequencyText => $"{FrequencyMHz:0.###} MHz";
    public string StatusText => !Enabled
        ? "席位未启用"
        : FrequencyEnabled ? "已加载（启用）" : "席位启用、频率未启用";
}

public sealed record HostCurrentAirportSector(
    string SectorId,
    string DisplayName,
    decimal FrequencyMHz,
    decimal SpacingKHz,
    bool Enabled,
    bool FrequencyEnabled,
    IReadOnlyList<string> AdjacentSectorIds,
    IReadOnlyList<string> HandoffTargetSectorIds)
{
    public string FrequencyText => $"{FrequencyMHz:0.###} MHz";
    public string StatusText => !Enabled
        ? "区调未启用"
        : FrequencyEnabled ? "已加载（启用）" : "区调启用、频率未启用";
}

public sealed record HostCurrentAirportRoute(
    string RouteId,
    string FromPositionId,
    string ToPositionId,
    string? Condition);

public sealed record HostCurrentAirportObservation(
    HostCurrentAirportState State,
    string? AirportRecordId,
    string? AirportName,
    string? MatchedIcao,
    string? MatchedRegion,
    string? MatchedFacilityName,
    double? DistanceNauticalMiles,
    DateTimeOffset EvaluatedAtUtc,
    string Message,
    IReadOnlyList<HostCurrentAirportPosition> Positions,
    IReadOnlyList<HostCurrentAirportSector> Sectors,
    IReadOnlyList<HostCurrentAirportRoute> Routes)
{
    public bool IsIdentified => State == HostCurrentAirportState.Identified;
    // Display-only geometry must not bypass any existing ATC/permission checks.
    public bool CanLoadFacilityMap => State is HostCurrentAirportState.Identified
        or HostCurrentAirportState.FacilityIdentified;

    /// <summary>PC-01 dynamic identification status (identified/ambiguous/
    /// conflict/facility-unavailable/...), reported verbatim; null when no
    /// position was evaluated. Never upgrades a stricter Host rejection.</summary>
    public string? DynamicIdentificationStatus { get; init; }

    public static HostCurrentAirportObservation Empty(string message, DateTimeOffset evaluatedAtUtc) =>
        new(
            HostCurrentAirportState.NoTelemetry,
            null,
            null,
            null,
            null,
            null,
            null,
            evaluatedAtUtc,
            message,
            Array.Empty<HostCurrentAirportPosition>(),
            Array.Empty<HostCurrentAirportSector>(),
            Array.Empty<HostCurrentAirportRoute>());
}

public sealed class HostCurrentAirportWorkspace
{
    public const double DefaultRadiusNauticalMiles = 5.0;
    public const double DefaultAmbiguityMarginNauticalMiles = 1.0;
    public const double DefaultMaxAltitudeAboveAirportFeet = 5000.0;
    public static readonly TimeSpan DefaultMaxTelemetryAge = TimeSpan.FromSeconds(10);

    private sealed record VerifiedAirport(
        string RecordId,
        string Icao,
        string Region,
        string FacilityName,
        string CatalogName,
        double Latitude,
        double Longitude,
        double ElevationFeet);

    private readonly bool _runtimeOnly;
    private readonly double _radiusNauticalMiles;
    private readonly TimeSpan _maxTelemetryAge;
    private readonly List<VerifiedAirport> _verifiedAirports = [];
    private readonly Dictionary<string, FrequencyAirport> _projectAirports =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, FrequencyCity> _cities =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly FrequencyPlan? _frequencyPlan;
    private readonly int _ledgerEntryCount;
    private readonly int _verifiedMatchCount;
    private readonly int _verifiedFacilityCount;
    private readonly Pc01DynamicAirportIdentification _dynamic;
    private readonly HashSet<string> _catalogIds;
    private (Pc01RuntimeAirportIdentification.RuntimeIdentification Result,
        double Latitude, double Longitude, DateTimeOffset ReceivedAt)? _runtime;
    private static readonly TimeSpan RuntimeMaxAge = TimeSpan.FromSeconds(60);

    public HostCurrentAirportObservation Current { get; private set; }

    public string MappingSource { get; }

    public HostCurrentAirportWorkspace(
        AirportCatalog catalog,
        MsfsAirportMappingLedger ledger,
        FrequencyPlan? frequencyPlan = null,
        double radiusNauticalMiles = DefaultRadiusNauticalMiles,
        TimeSpan? maxTelemetryAge = null,
        string? mappingSource = null, bool runtimeOnly = false)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(ledger);
        MappingSource = string.IsNullOrWhiteSpace(mappingSource)
            ? "内置映射账本（仓库基线）"
            : mappingSource;
        if (!double.IsFinite(radiusNauticalMiles) || radiusNauticalMiles <= 0)
            throw new ArgumentOutOfRangeException(nameof(radiusNauticalMiles),
                "Recognition radius must be a positive finite number of nautical miles.");
        var age = maxTelemetryAge ?? DefaultMaxTelemetryAge;
        if (age <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(maxTelemetryAge),
                "Telemetry age limit must be positive.");

        _runtimeOnly = runtimeOnly;
        _radiusNauticalMiles = radiusNauticalMiles;
        _maxTelemetryAge = age;
        _frequencyPlan = frequencyPlan;
        _ledgerEntryCount = ledger.AirportMappings.Count;
        _dynamic = new Pc01DynamicAirportIdentification(catalog, ledger);

        var records = catalog.AirportRecords
            .Where(record => !string.IsNullOrWhiteSpace(record.Id))
            .GroupBy(record => record.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        _catalogIds = records.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (frequencyPlan is not null)
        {
            foreach (var city in frequencyPlan.Cities)
            {
                if (!string.IsNullOrWhiteSpace(city.Id))
                    _cities.TryAdd(city.Id, city);
            }

            foreach (var airport in frequencyPlan.Airports)
            {
                if (!string.IsNullOrWhiteSpace(airport.AirportRecordId))
                    _projectAirports.TryAdd(airport.AirportRecordId, airport);
            }
        }

        foreach (var entry in ledger.AirportMappings)
        {
            if (entry.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch)
                _verifiedMatchCount++;
            if (entry.FacilityVerificationStatus == MsfsAirportFacilityVerificationStatuses.Verified)
                _verifiedFacilityCount++;

            if (entry.MatchStatus != MsfsAirportMappingStatuses.VerifiedMatch
                || entry.FacilityVerificationStatus != MsfsAirportFacilityVerificationStatuses.Verified
                || string.IsNullOrWhiteSpace(entry.AirportRecordId)
                || !records.TryGetValue(entry.AirportRecordId, out var record)
                || entry.Facility is not { } facility)
                continue;

            if (string.IsNullOrWhiteSpace(facility.Icao)
                || !double.IsFinite(facility.Latitude)
                || !double.IsFinite(facility.Longitude)
                || !double.IsFinite(facility.ElevationM)
                || facility.Latitude is < -90 or > 90
                || facility.Longitude is < -180 or > 180)
                continue;

            if (_verifiedAirports.Any(existing =>
                    string.Equals(existing.RecordId, entry.AirportRecordId, StringComparison.OrdinalIgnoreCase)))
                continue;

            _verifiedAirports.Add(new VerifiedAirport(
                record.Id,
                facility.Icao.Trim(),
                facility.Region.Trim(),
                facility.AirportName.Trim(),
                record.AirportName,
                facility.Latitude,
                facility.Longitude,
                facility.ElevationM * 3.280839895013123));
        }

        Current = HostCurrentAirportObservation.Empty(
            "尚未收到可解析的本机遥测，无法识别当前机场。", DateTimeOffset.UtcNow);
    }

    /// <summary>PC-01 dynamic coverage counters, reported separately.</summary>
    public Pc01DynamicAirportIdentification.Coverage DynamicCoverage => _dynamic.GetCoverage();

    /// <summary>Resolve flight-plan departure/destination via PC-01 dynamic
    /// identification; unresolved/conflict stay as-is, never guessed.</summary>
    public (Pc01DynamicAirportIdentification.Identification Departure,
        Pc01DynamicAirportIdentification.Identification Destination)
        ResolveFlightPlanAirports(string? departureIdent, string? destinationIdent) =>
        _dynamic.ResolveFlightPlan(departureIdent, destinationIdent);

    public void Reset(DateTimeOffset? nowUtc = null)
    {
        _runtime = null;
        Current = HostCurrentAirportObservation.Empty(
            "尚未收到可解析的本机遥测，无法识别当前机场。", nowUtc ?? DateTimeOffset.UtcNow);
    }

    /// <summary>Publish a completed on-demand result from the current Bridge
    /// session. It is revalidated against each fresh position; no ledger mutation.</summary>
    public void ObserveRuntimeResult(
        Pc01RuntimeAirportIdentification.RuntimeIdentification result,
        double queryLatitude, double queryLongitude, DateTimeOffset receivedAtUtc)
    {
        _runtime = (result, queryLatitude, queryLongitude, receivedAtUtc);
    }

    public HostCurrentAirportObservation Observe(
        AircraftSnapshot? snapshot,
        DateTimeOffset evaluatedAtUtc)
    {
        Current = Evaluate(snapshot, evaluatedAtUtc);
        return Current;
    }

    public HostCurrentAirportObservation Observe(
        AircraftSnapshot? snapshot) =>
        Observe(snapshot, DateTimeOffset.UtcNow);

    private HostCurrentAirportObservation Evaluate(
        AircraftSnapshot? snapshot,
        DateTimeOffset nowUtc)
    {
        if (snapshot is null)
        {
            return Rejected(
                HostCurrentAirportState.NoTelemetry,
                "尚未收到可解析的本机遥测，无法识别当前机场。",
                nowUtc);
        }

        var age = nowUtc - snapshot.Timestamp;
        if (age > _maxTelemetryAge || age < -_maxTelemetryAge)
        {
            return Rejected(
                HostCurrentAirportState.StaleTelemetry,
                $"遥测时间与当前时间相差 {Math.Abs(age.TotalSeconds):0.0} 秒，超过 " +
                $"{_maxTelemetryAge.TotalSeconds:0} 秒有效期；不据此识别或加载机场。",
                nowUtc);
        }

        if (!double.IsFinite(snapshot.Latitude) || !double.IsFinite(snapshot.Longitude)
            || snapshot.Latitude is < -90 or > 90
            || snapshot.Longitude is < -180 or > 180)
        {
            return Rejected(
                HostCurrentAirportState.NoTelemetry,
                "本机位置无效，无法识别当前机场。",
                nowUtc);
        }

        if (_runtime is { } live
            && nowUtc >= live.ReceivedAt && nowUtc - live.ReceivedAt <= RuntimeMaxAge
            && DistanceNauticalMiles(snapshot.Latitude, snapshot.Longitude,
                live.Latitude, live.Longitude) <= 1.0)
        {
            var result = live.Result;
            if (result.Status == "identified" && result.Airport is { } airport
                && result.Facility is { RunwayCount: > 0, ElevationM: { } elevation } facility
                && _catalogIds.Contains(airport.AirportRecordId)
                && double.IsFinite(elevation)
                && DistanceNauticalMiles(snapshot.Latitude, snapshot.Longitude,
                    facility.Latitude, facility.Longitude) <= _radiusNauticalMiles
                && (snapshot.IsOnGround || snapshot.AltitudeFeet <=
                    elevation * 3.280839895013123 + DefaultMaxAltitudeAboveAirportFeet))
            {
                var distance = DistanceNauticalMiles(snapshot.Latitude, snapshot.Longitude,
                    facility.Latitude, facility.Longitude);
                var livePositions = new List<HostCurrentAirportPosition>();
                var liveSectors = new List<HostCurrentAirportSector>();
                var liveRoutes = new List<HostCurrentAirportRoute>();
                var loaded = LoadProjectData(airport.AirportRecordId, livePositions, liveSectors, liveRoutes);
                return new HostCurrentAirportObservation(
                    HostCurrentAirportState.Identified, airport.AirportRecordId, airport.CatalogName,
                    facility.Ident, facility.Region, facility.Name, distance, nowUtc,
                    $"已识别 {facility.Ident}（{airport.CatalogName}，实时模拟器设施，非账本核验）"
                    + (loaded ? $"。已加载项目原创席位 {livePositions.Count} 项，不自动切换频率。"
                        : "。无项目频率数据，不生成频率。"),
                    livePositions, liveSectors, liveRoutes)
                    { DynamicIdentificationStatus = result.Status };
            }
            if (result.Status == "unmatched-facility" && result.SimulatorFacilityConfirmed
                && result.Airport is null && result.Facility is { RunwayCount: > 0, ElevationM: { } displayElevation } physical
                && double.IsFinite(displayElevation)
                && DistanceNauticalMiles(snapshot.Latitude, snapshot.Longitude, physical.Latitude, physical.Longitude) <= _radiusNauticalMiles
                && (snapshot.IsOnGround || snapshot.AltitudeFeet <=
                    displayElevation * 3.280839895013123 + DefaultMaxAltitudeAboveAirportFeet))
            {
                return new HostCurrentAirportObservation(HostCurrentAirportState.FacilityIdentified,
                    null, physical.Name ?? physical.Ident, physical.Ident, physical.Region, physical.Name,
                    DistanceNauticalMiles(snapshot.Latitude, snapshot.Longitude, physical.Latitude, physical.Longitude),
                    nowUtc, $"已识别模拟器机场 {physical.Ident}（{physical.Name}）；可加载地图，暂无对应项目管制席位。",
                    [], [], []) { DynamicIdentificationStatus = result.Status };
            }
            if (result.Status is "ambiguous" or "conflict")
                return Rejected(HostCurrentAirportState.Ambiguous,
                    "实时机场设施存在身份冲突或歧义，不加载机场数据。", nowUtc, result.Status);
            if (result.Status == "facility-incomplete")
                return Rejected(HostCurrentAirportState.Unmatched,
                    "实时机场设施不完整，不加载机场数据。", nowUtc, result.Status);
            if (_runtimeOnly || _verifiedAirports.Count == 0)
                return Rejected(HostCurrentAirportState.Unmatched,
                    $"当前机场尚未识别，实时设施状态：{result.Status}。", nowUtc, result.Status);
        }

        if (_runtimeOnly)
            return Rejected(HostCurrentAirportState.Unmatched,
                "正在自动查询模拟器附近机场，无需扫描或导入映射账本。", nowUtc, "waiting-for-live-facility");

        var dynamic = _dynamic.IdentifyCurrent(
            snapshot.Latitude, snapshot.Longitude,
            radiusNauticalMiles: _radiusNauticalMiles);

        if (_verifiedAirports.Count == 0)
        {
            return Rejected(
                HostCurrentAirportState.MappingUnavailable,
                $"映射账本中没有同时通过设施匹配与设施身份验证的机场绑定" +
                $"（账本 {_ledgerEntryCount} 条，verified-match {_verifiedMatchCount} 条，" +
                $"设施已验证 {_verifiedFacilityCount} 条）；动态识别状态 {dynamic.Status}，" +
                "PC-01 设施未加载，无法自动识别机场。",
                nowUtc, dynamic.Status);
        }

        var candidates = new List<(VerifiedAirport Airport, double Distance)>();
        foreach (var airport in _verifiedAirports)
        {
            var distance = DistanceNauticalMiles(
                snapshot.Latitude, snapshot.Longitude, airport.Latitude, airport.Longitude);
            if (distance > _radiusNauticalMiles)
                continue;

            // A high overflight must not be mistaken for being at the airport.
            if (!snapshot.IsOnGround
                && snapshot.AltitudeFeet > airport.ElevationFeet + DefaultMaxAltitudeAboveAirportFeet)
                continue;

            candidates.Add((airport, distance));
        }

        if (candidates.Count == 0)
        {
            return Rejected(
                HostCurrentAirportState.Unmatched,
                $"当前位置（{snapshot.Latitude:0.####}, {snapshot.Longitude:0.####}）" +
                $"{_radiusNauticalMiles:0.#} 海里内没有已验证映射的机场；" +
                $"动态识别状态 {dynamic.Status}，设施未加载，不加载任何机场频率或席位。",
                nowUtc, dynamic.Status);
        }

        candidates.Sort((left, right) =>
        {
            var distance = left.Distance.CompareTo(right.Distance);
            return distance != 0
                ? distance
                : string.Compare(left.Airport.RecordId, right.Airport.RecordId, StringComparison.Ordinal);
        });

        var nearest = candidates[0];
        var ambiguousWith = candidates.Skip(1)
            .FirstOrDefault(candidate =>
                candidate.Distance - nearest.Distance < DefaultAmbiguityMarginNauticalMiles);
        if (ambiguousWith.Airport is not null)
        {
            var listed = string.Join("、", candidates.Take(3)
                .Select(candidate => $"{candidate.Airport.Icao} {candidate.Distance:0.0} 海里"));
            return Rejected(
                HostCurrentAirportState.Ambiguous,
                $"当前位置同时接近多个已验证机场（{listed}），无法唯一识别；" +
                $"动态识别状态 {dynamic.Status}，不加载机场数据。",
                nowUtc, dynamic.Status);
        }

        var matched = nearest.Airport;
        var positions = new List<HostCurrentAirportPosition>();
        var sectors = new List<HostCurrentAirportSector>();
        var routes = new List<HostCurrentAirportRoute>();
        var hasProjectData = LoadProjectData(matched.RecordId, positions, sectors, routes);

        var message = hasProjectData
            ? $"已识别 {matched.Icao}（{matched.CatalogName}，项目机场 {matched.RecordId}，" +
              $"距离 {nearest.Distance:0.0} 海里）。已加载项目原创席位 {positions.Count} 项、" +
              $"区调 {sectors.Count} 项、交接路线 {routes.Count} 条；不自动切换当前活动席位或 COM 频率。"
            : $"已识别 {matched.Icao}（{matched.CatalogName}，项目机场 {matched.RecordId}，" +
              $"距离 {nearest.Distance:0.0} 海里）。项目频率计划未加载或没有该机场的原创数据；" +
              "不生成席位、区调或交接路线。";
        message += $" 动态识别状态 {dynamic.Status}；设施详情按需加载，未加载前地图如实显示未加载。";

        return new HostCurrentAirportObservation(
            HostCurrentAirportState.Identified,
            matched.RecordId,
            matched.CatalogName,
            matched.Icao,
            matched.Region,
            matched.FacilityName,
            nearest.Distance,
            nowUtc,
            message,
            positions,
            sectors,
            routes)
        { DynamicIdentificationStatus = dynamic.Status };
    }

    private HostCurrentAirportObservation Rejected(
        HostCurrentAirportState state,
        string message,
        DateTimeOffset nowUtc,
        string? dynamicStatus = null) =>
        new(
            state,
            null,
            null,
            null,
            null,
            null,
            null,
            nowUtc,
            message,
            Array.Empty<HostCurrentAirportPosition>(),
            Array.Empty<HostCurrentAirportSector>(),
            Array.Empty<HostCurrentAirportRoute>())
        { DynamicIdentificationStatus = dynamicStatus };

    private bool LoadProjectData(
        string airportRecordId,
        List<HostCurrentAirportPosition> positions,
        List<HostCurrentAirportSector> sectors,
        List<HostCurrentAirportRoute> routes)
    {
        if (_frequencyPlan is null
            || !_projectAirports.TryGetValue(airportRecordId, out var airport))
            return false;

        AddPosition(positions, airport.Positions.ClearanceDelivery, AtcStation.ClearanceDelivery);
        AddPosition(positions, airport.Positions.Ground, AtcStation.Ground);
        AddPosition(positions, airport.Positions.Apron, AtcStation.Apron);
        AddPosition(positions, airport.Positions.Tower, AtcStation.Tower);
        AddPosition(positions, airport.Positions.Departure, AtcStation.Departure);
        AddPosition(positions, airport.Positions.Approach, AtcStation.Approach);

        if (_cities.TryGetValue(airport.CityId, out var city))
        {
            foreach (var sector in city.AccSectors)
            {
                if (string.IsNullOrWhiteSpace(sector.Id))
                    continue;

                sectors.Add(new HostCurrentAirportSector(
                    sector.Id,
                    sector.Name,
                    sector.Frequency.FrequencyMHz,
                    sector.Frequency.SpacingKHz,
                    sector.Enabled,
                    sector.Frequency.Enabled,
                    sector.AdjacentSectorIds.ToArray(),
                    sector.HandoffTargetSectorIds.ToArray()));
            }
        }

        var loadedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var position in positions)
            loadedIds.Add(position.PositionId);
        foreach (var sector in sectors)
            loadedIds.Add(sector.SectorId);

        foreach (var route in _frequencyPlan.HandoffRoutes)
        {
            if (!loadedIds.Contains(route.FromPositionId)
                && !loadedIds.Contains(route.ToPositionId))
                continue;

            routes.Add(new HostCurrentAirportRoute(
                route.Id,
                route.FromPositionId,
                route.ToPositionId,
                string.IsNullOrWhiteSpace(route.Condition) ? null : route.Condition));
        }

        return true;
    }

    private static void AddPosition(
        List<HostCurrentAirportPosition> positions,
        FrequencyPosition? position,
        AtcStation station)
    {
        if (position is null || string.IsNullOrWhiteSpace(position.Id))
            return;

        positions.Add(new HostCurrentAirportPosition(
            position.Id,
            position.DisplayName,
            StationLabel(station),
            position.Frequency.FrequencyMHz,
            position.Frequency.SpacingKHz,
            position.Enabled,
            position.Frequency.Enabled,
            position.CombinedWithPositionIds.ToArray(),
            position.HandoffTargetPositionIds.ToArray()));
    }

    private static string StationLabel(AtcStation station) => station switch
    {
        AtcStation.ClearanceDelivery => "放行",
        AtcStation.Ground => "地面",
        AtcStation.Apron => "机坪",
        AtcStation.Tower => "塔台",
        AtcStation.Departure => "离场",
        AtcStation.Approach => "进近",
        AtcStation.Center => "区调",
        _ => "未知"
    };

    internal static double DistanceNauticalMiles(
        double latitude1, double longitude1, double latitude2, double longitude2)
    {
        const double earthRadiusNauticalMiles = 3440.065;
        var latitudeDelta = ToRadians(latitude2 - latitude1);
        var longitudeDelta = ToRadians(longitude2 - longitude1);
        var a = Math.Sin(latitudeDelta / 2) * Math.Sin(latitudeDelta / 2)
            + Math.Cos(ToRadians(latitude1)) * Math.Cos(ToRadians(latitude2))
            * Math.Sin(longitudeDelta / 2) * Math.Sin(longitudeDelta / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0, 1 - a)));
        return earthRadiusNauticalMiles * c;
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
}
