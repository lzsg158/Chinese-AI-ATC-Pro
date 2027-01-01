using System.Diagnostics;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Result of one automatic facility-geometry load. On failure
/// <see cref="Map"/> is null and <see cref="Message"/> states the honest
/// reason; no placeholder geometry is ever manufactured.
/// </summary>
public sealed record HostAirportFacilityGeometryResult(
    bool Succeeded,
    string Status,
    string Message,
    AirportGroundMap? Map,
    string? Ident,
    string? AirportName,
    IReadOnlyDictionary<string, double> FeatureWidthsMeters)
{
    public LocalTcTaxiPreviewGraph? TaxiPreview { get; init; }
    public ObservedRunwayFacility? ObservedRunways { get; init; }
    public IReadOnlyList<LocalTcRunwayHoldCandidate> RunwayHoldCandidates { get; init; } = [];

    public static HostAirportFacilityGeometryResult Failed(
        string status, string message, string? ident = null) =>
        new(false, status, message, null, ident, null,
            new Dictionary<string, double>());
}

/// <summary>
/// Automatic airport ground geometry from the simulator itself: runs the
/// Bridge <c>--airport-facility &lt;ident&gt;</c> query (the same PC-01
/// by-ident path used for runtime identification) and converts the full
/// facility rows it already emits — airport reference, runways,
/// taxi points, taxi paths, parking stands and taxiway names — into the
/// renderable <see cref="AirportGroundMap"/> model. No operator-imported
/// JSON and no scan ledger are required; default and third-party scenery
/// are read the same way.
///
/// Parsing is fail-closed, mirroring LiveAirportFacilityReceiver: the
/// terminal facilityResult must be complete, the airport row must report
/// the requested ident, and every consumed list must match the counts the
/// airport row declared. Anything else yields a failed result with the
/// reason, never a partial or guessed map.
///
/// Coordinate frame: taxi point / parking biasX is metres east and biasZ
/// is metres north of the airport reference point (SimConnect airport
/// frame); runway centres are lat/lon projected with
/// <see cref="AirportGroundMapProjection"/> onto the same tangent plane.
/// Taxi path START always indexes the taxi point list; END indexes the
/// parking list only for PARKING paths (pathType 3), otherwise the taxi
/// point list. This geometry is the scenery's own representation for
/// display only — it is not surveyed data and not a taxi clearance.
/// </summary>
public sealed class HostAirportFacilityGeometryService
{
    public const string GeometrySource =
        "MSFS 2024 SimConnect 设施数据（Bridge --airport-facility 实时读取）";

    private const int MaxRows = 200_000;
    private const int MaxListCount = 20_000;
    private const double MaxBiasMeters = AirportGroundMapProjection.MaxDistanceMeters;

    private readonly Func<string?> _bridgePath;
    private readonly HostPc01BridgeFacilitySource.BridgeRunner _runner;
    private readonly Func<DateTimeOffset> _clock;
    private readonly TimeSpan _timeout;

    public HostAirportFacilityGeometryService(
        Func<string?> bridgePath,
        HostPc01BridgeFacilitySource.BridgeRunner? runner = null,
        Func<DateTimeOffset>? clock = null,
        TimeSpan? timeout = null)
    {
        _bridgePath = bridgePath ?? throw new ArgumentNullException(nameof(bridgePath));
        _runner = runner ?? RunBridgeProcessAsync;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _timeout = timeout ?? TimeSpan.FromSeconds(25);
        if (_timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeout));
    }

    /// <summary>
    /// Bridge path resolution that needs no MainWindow wiring: the path
    /// selected for this distribution, unless a valid custom Bridge was
    /// explicitly selected. Returns null when neither is usable; never guesses.
    /// </summary>
    public static string? ResolveDefaultBridgePath()
    {
        try
        {
            var store = new HostBridgeConnectionSettingsStore(
                HostBridgeConnectionSettingsStore.DefaultFilePath);
            store.Load();
            return HostBridgeConnectionSettingsStore.SelectStartupBridgePath(
                AppContext.BaseDirectory, store.Settings);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            // Fall through to bundled discovery; the load result reports
            // bridge-unavailable if that also finds nothing.
        }

        return HostBridgeConnectionSettingsStore.DiscoverBundledBridgePath(
            AppContext.BaseDirectory);
    }

    public async Task<HostAirportFacilityGeometryResult> LoadAsync(
        string? ident, CancellationToken cancellationToken = default)
    {
        var wanted = ident?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(wanted))
            return HostAirportFacilityGeometryResult.Failed(
                "invalid-ident", "尚未识别当前机场，无法自动加载设施几何。");
        var path = _bridgePath()?.Trim();
        if (!HostBridgeConnectionSettingsStore.IsUsableBridgePath(path))
            return HostAirportFacilityGeometryResult.Failed(
                "bridge-unavailable",
                "未找到可用的 Bridge 程序，无法读取模拟器设施几何；请先在主窗口连接 Bridge。",
                wanted);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        try
        {
            var lines = await _runner(path!, ["--airport-facility", wanted], timeout.Token)
                .ConfigureAwait(false);
            return ParseFacilityLines(lines, wanted, _clock());
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return HostAirportFacilityGeometryResult.Failed(
                "bridge-timeout",
                $"读取 {wanted} 设施几何超时（{_timeout.TotalSeconds:0} 秒）；请确认 MSFS 2024 正在运行后重试。",
                wanted);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        {
            return HostAirportFacilityGeometryResult.Failed(
                "bridge-unavailable",
                $"启动 Bridge 读取 {wanted} 设施几何失败：{error.Message}", wanted);
        }
    }

    /// <summary>Fail-closed parse of --airport-facility JSON lines into a ground map.</summary>
    public static HostAirportFacilityGeometryResult ParseFacilityLines(
        IEnumerable<string> lines, string wantedIdent, DateTimeOffset observedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var wanted = wantedIdent?.Trim().ToUpperInvariant() ?? string.Empty;
        if (wanted.Length == 0)
            return HostAirportFacilityGeometryResult.Failed(
                "invalid-ident", "机场标识为空，无法加载设施几何。");
        if (observedAtUtc == default || observedAtUtc.Offset != TimeSpan.Zero)
            return HostAirportFacilityGeometryResult.Failed(
                "invalid-time", "观测时间必须为 UTC 时间。", wanted);

        JsonElement? airport = null;
        string? terminalStatus = null;
        string? terminalReason = null;
        string? lastBridgeStatus = null;
        var connected = false;
        var runways = new Dictionary<int, JsonElement>();
        var taxiPoints = new Dictionary<int, JsonElement>();
        var taxiPaths = new Dictionary<int, JsonElement>();
        var parking = new Dictionary<int, JsonElement>();
        var taxiNames = new Dictionary<int, JsonElement>();
        var starts = new Dictionary<int, JsonElement>();
        var invalidStartRows = false;
        var rowCount = 0;
        try
        {
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                if (++rowCount > MaxRows)
                    return Failed("invalid-bridge-output",
                        "Bridge 设施数据行数超出上限，已拒绝。", wanted);
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    return Failed("invalid-bridge-output",
                        "Bridge 设施数据不是 JSON 对象，已拒绝。", wanted);
                var type = Str(root, "type");
                if (terminalStatus is not null)
                    return Failed("invalid-bridge-output", "Bridge 设施结束消息后仍有数据，已拒绝。", wanted);
                switch (type)
                {
                    case "connection":
                        // Native --airport-facility first emits the SimConnect OPEN acknowledgement.
                        lastBridgeStatus = Str(root, "status");
                        if (connected || airport is not null || lastBridgeStatus != "connected")
                            return Failed("bridge-unavailable",
                                $"Bridge 连接状态：{lastBridgeStatus ?? "(空)"}，无法加载地图。", wanted);
                        connected = true;
                        break;
                    case "status":
                        lastBridgeStatus = Str(root, "status") ?? lastBridgeStatus;
                        break;
                    case "facilityResult":
                        if (terminalStatus is not null)
                            return Failed("invalid-bridge-output",
                                "Bridge 返回了多个设施查询结果，已拒绝。", wanted);
                        var resultIcao = Str(root, "icao");
                        if (resultIcao is not null
                            && !string.Equals(resultIcao, wanted, StringComparison.OrdinalIgnoreCase))
                            return Failed("facility-unavailable",
                                $"Bridge 返回的是 {resultIcao} 的设施，不是当前机场 {wanted}。", wanted);
                        terminalStatus = Str(root, "status");
                        terminalReason = Str(root, "reason");
                        break;
                    case "facility":
                    {
                        var rowIcao = Str(root, "icao");
                        if (rowIcao is not null
                            && !string.Equals(rowIcao, wanted, StringComparison.OrdinalIgnoreCase))
                            return Failed("facility-unavailable",
                                $"Bridge 返回了其他机场（{rowIcao}）的设施行，已拒绝。", wanted);
                        var kind = Str(root, "kind");
                        if (kind == "airport")
                        {
                            if (airport is not null)
                                return Failed("invalid-bridge-output",
                                    "Bridge 返回了多个机场根记录，已拒绝。", wanted);
                            airport = root.Clone();
                            break;
                        }

                        var table = kind switch
                        {
                            "runway" => runways,
                            "taxiPoint" => taxiPoints,
                            "taxiPath" => taxiPaths,
                            "parking" => parking,
                            "taxiName" => taxiNames,
                            "start" => starts,
                            // Jetway and approach rows are not drawn.
                            "jetway" or "approach" => null,
                            _ => null
                        };
                        if (table is null)
                        {
                            if (kind is "jetway" or "approach") break;
                            return Failed("invalid-bridge-output",
                                $"Bridge 返回了未知设施种类「{kind ?? "(空)"}」，已拒绝。", wanted);
                        }

                        var index = Int(root, "index");
                        if (index is null or < 0 || !table.TryAdd(index.Value, root.Clone()))
                        {
                            // START was previously display-irrelevant; do not
                            // regress an otherwise valid manual map, but disable
                            // the new auto-candidate path completely.
                            if (kind == "start") { invalidStartRows = true; break; }
                            return Failed("invalid-bridge-output",
                                $"Bridge 设施行索引无效或重复（{kind} #{index}），已拒绝。", wanted);
                        }
                        break;
                    }
                    default:
                        return Failed("invalid-bridge-output",
                            $"Bridge 返回了未知消息类型「{type ?? "(空)"}」，已拒绝。", wanted);
                }
            }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException
            or KeyNotFoundException or FormatException)
        {
            return Failed("invalid-bridge-output",
                $"Bridge 设施数据无法解析：{error.Message}", wanted);
        }

        if (terminalStatus != "complete")
        {
            var reason = terminalReason ?? lastBridgeStatus ?? "无结束结果";
            return Failed(terminalStatus ?? "incomplete-bridge-output",
                $"模拟器未完整返回 {wanted} 的设施几何（状态 {terminalStatus ?? "未知"}，原因 {reason}）；" +
                "请确认 MSFS 2024 正在运行、已进入飞行后重试。", wanted);
        }

        if (airport is not { } airportRow)
            return Failed("facility-unavailable",
                $"模拟器场景中没有 {wanted} 的机场设施记录。", wanted);
        var reportedIcao = Str(airportRow, "reportedIcao");
        if (!string.Equals(reportedIcao, wanted, StringComparison.OrdinalIgnoreCase))
            return Failed("facility-unavailable",
                $"模拟器返回的机场标识是 {reportedIcao ?? "(空)"}，与当前机场 {wanted} 不一致，已拒绝。", wanted);
        var reference = new AirportGroundGeoPoint(
            Num(airportRow, "lat") ?? double.NaN, Num(airportRow, "lon") ?? double.NaN);
        if (!AirportGroundMapProjection.IsValid(reference))
            return Failed("invalid-facility-row",
                $"{wanted} 机场参考点坐标无效，已拒绝。", wanted);

        var counts = new Dictionary<string, (int Declared, int Received)>
        {
            ["跑道"] = (Count(airportRow, "runways"), runways.Count),
            ["滑行点"] = (Count(airportRow, "taxiPoints"), taxiPoints.Count),
            ["滑行路径"] = (Count(airportRow, "taxiPaths"), taxiPaths.Count),
            ["机位"] = (Count(airportRow, "parkingSpots"), parking.Count),
            ["滑行道名"] = (Count(airportRow, "taxiNames"), taxiNames.Count)
        };
        foreach (var (label, (declared, received)) in counts)
        {
            if (declared < 0 || declared > MaxListCount || received != declared)
                return Failed("incomplete-bridge-output",
                    $"{wanted} 设施数据不完整：{label}应有 {declared} 条，实际收到 {received} 条，已拒绝绘制。", wanted);
        }

        var airportName = Str(airportRow, "name64")?.Trim();
        var features = new List<AirportGroundFeature>();
        var widths = new Dictionary<string, double>();
        var issues = new List<AirportMapIssue>();

        // Runways: centre lat/lon + heading/length/width -> pavement polygon.
        foreach (var (index, row) in runways.OrderBy(pair => pair.Key))
        {
            var centre = new AirportGroundGeoPoint(
                Num(row, "lat") ?? double.NaN, Num(row, "lon") ?? double.NaN);
            var heading = Num(row, "headingDeg");
            var length = Num(row, "lengthM");
            var width = Num(row, "widthM");
            if (!AirportGroundMapProjection.TryProject(reference, centre, out var centrePoint)
                || heading is null or < 0 or > 360
                || length is null or <= 0 or > 15_000
                || width is null or <= 0 or > 300)
                return Failed("invalid-facility-row",
                    $"{wanted} 跑道行 #{index} 几何无效，已拒绝。", wanted);
            var along = Direction(heading.Value);
            var across = new AirportGroundPoint(along.NorthMeters, -along.EastMeters);
            var halfLength = length.Value / 2;
            var halfWidth = width.Value / 2;
            var corners = new[]
            {
                Offset(centrePoint, along, -halfLength, across, -halfWidth),
                Offset(centrePoint, along, halfLength, across, -halfWidth),
                Offset(centrePoint, along, halfLength, across, halfWidth),
                Offset(centrePoint, along, -halfLength, across, halfWidth)
            };
            var name = RunwayName(row);
            features.Add(new AirportGroundFeature(
                $"runway-{index}", AirportMapLayerKind.Runways,
                name.Length > 0 ? $"跑道 {name}" : "跑道",
                AirportGroundShape.Polygon, GeometrySource, observedAtUtc, true, corners));
        }

        // Taxi points and parking stands share the bias frame.
        var previewNodes = new Dictionary<TaxiNodeId, LocalTcTaxiPreviewNode>();
        var previewLinks = new List<LocalTcTaxiPreviewLink>();
        var pointByIndex = new Dictionary<int, AirportGroundPoint>();
        foreach (var (index, row) in taxiPoints)
        {
            if (!TryBiasPoint(row, out var point))
                return Failed("invalid-facility-row",
                    $"{wanted} 滑行点行 #{index} 坐标无效，已拒绝。", wanted);
            pointByIndex[index] = point;
            var pointType = Int(row, "pointType");
            var stop = pointType switch
            {
                1 => TaxiStop.Normal,
                2 or 5 => TaxiStop.HoldShort,
                4 or 6 => TaxiStop.IlsHoldShort,
                _ => TaxiStop.Unknown
            };
            var pointId = new TaxiNodeId(TaxiNodeKind.Point, index);
            if (stop != TaxiStop.Unknown)
                previewNodes.Add(pointId, new(pointId, stop, point,
                    $"{(stop == TaxiStop.IlsHoldShort ? "ILS 等待点" : stop == TaxiStop.HoldShort ? "跑道等待点" : "滑行点")} #{index}"));
            if (pointType is 2 or 4 or 5 or 6)
                features.Add(new AirportGroundFeature(
                    $"holdshort-{index}", AirportMapLayerKind.Taxiways,
                    pointType is 4 or 6 ? "ILS 等待点" : "跑道等待点",
                    AirportGroundShape.Point, GeometrySource, observedAtUtc, true, [point]));
        }

        var standByIndex = new Dictionary<int, AirportGroundPoint>();
        foreach (var (index, row) in parking.OrderBy(pair => pair.Key))
        {
            if (!TryBiasPoint(row, out var point))
                return Failed("invalid-facility-row",
                    $"{wanted} 机位行 #{index} 坐标无效，已拒绝。", wanted);
            standByIndex[index] = point;
            var radius = Num(row, "radiusM");
            var featureId = $"stand-{index}";
            var standId = new TaxiNodeId(TaxiNodeKind.Stand, index);
            previewNodes.Add(standId, new(standId, TaxiStop.Normal, point, $"{StandName(row)} #{index}"));
            if (radius is > 0 and <= 500)
                widths[featureId] = radius.Value * 2;
            features.Add(new AirportGroundFeature(
                featureId, AirportMapLayerKind.Stands, StandName(row),
                AirportGroundShape.Point, GeometrySource, observedAtUtc, true, [point]));
        }

        var nameByIndex = new Dictionary<int, string>();
        foreach (var (index, row) in taxiNames)
        {
            var name = Str(row, "name")?.Trim();
            if (!string.IsNullOrEmpty(name))
                nameByIndex[index] = name;
        }

        // Taxi paths: START is a taxi point; END is a parking stand only
        // for PARKING paths (3). RUNWAY paths (2) are the runway centreline
        // already covered by the runway polygon; VEHICLE/ROAD/PAINTEDLINE/
        // NONE are not aircraft taxiways and are counted, not drawn.
        var drawnPaths = 0;
        var closedPaths = 0;
        var skippedPaths = 0;
        var unresolvedPaths = 0;
        var unnamedPaths = 0;
        foreach (var (index, row) in taxiPaths.OrderBy(pair => pair.Key))
        {
            var pathType = Int(row, "pathType");
            var start = Int(row, "start");
            var end = Int(row, "end");
            if (pathType is null or < 0 or > 8 || start is null || end is null)
                return Failed("invalid-facility-row",
                    $"{wanted} 滑行路径行 #{index} 无效，已拒绝。", wanted);
            if (pathType is 0 or 2 or 6 or 7 or 8)
            {
                skippedPaths++;
                continue;
            }

            if (!pointByIndex.TryGetValue(start.Value, out var from)
                || !(pathType == 3
                    ? standByIndex.TryGetValue(end.Value, out var to)
                    : pointByIndex.TryGetValue(end.Value, out to)))
            {
                unresolvedPaths++;
                continue;
            }

            var nameIndex = UInt(row, "nameIndex");
            string? taxiwayName = null;
            if (nameIndex is { } nameKey && nameKey <= int.MaxValue)
                nameByIndex.TryGetValue((int)nameKey, out taxiwayName);
            if (taxiwayName is null && pathType is 1 or 4)
                unnamedPaths++;
            // Preserve original START/END namespaces, not visual coordinates.
            // Closed, runway and nonaircraft paths are never candidate links.
            var fromId = new TaxiNodeId(TaxiNodeKind.Point, start.Value);
            var toId = new TaxiNodeId(pathType == 3 ? TaxiNodeKind.Stand : TaxiNodeKind.Point, end.Value);
            if (pathType is 1 or 3 or 4 && previewNodes.ContainsKey(fromId) && previewNodes.ContainsKey(toId)
                && fromId != toId)
                previewLinks.Add(new(index, fromId, toId, taxiwayName, pathType == 4 && taxiwayName is null));
            var closed = pathType == 5;
            if (closed) closedPaths++;
            var featureId = closed ? $"taxipath-closed-{index}" : $"taxipath-{index}";
            var width = Num(row, "widthM");
            if (width is > 0 and <= 300)
                widths[featureId] = width.Value;
            features.Add(new AirportGroundFeature(
                featureId, AirportMapLayerKind.Taxiways,
                closed ? $"关闭路段{(taxiwayName is null ? string.Empty : " " + taxiwayName)}"
                    : taxiwayName ?? "滑行道",
                AirportGroundShape.Polyline, GeometrySource, observedAtUtc, true,
                [from, to]));
            drawnPaths++;
        }

        if (unresolvedPaths > 0)
            issues.Add(new AirportMapIssue("TAXI_PATH_ENDPOINT_UNRESOLVED",
                $"{unresolvedPaths} 条滑行路径的端点索引无法解析，未绘制。"));
        if (closedPaths > 0)
            issues.Add(new AirportMapIssue("TAXI_PATH_CLOSED",
                $"{closedPaths} 条路段在场景中标记为关闭，图中以虚线显示。"));
        if (skippedPaths > 0)
            issues.Add(new AirportMapIssue("TAXI_PATH_NOT_AIRCRAFT",
                $"{skippedPaths} 条跑道中心线/车辆道/标线路径未作为滑行道绘制。"));
        if (unnamedPaths > 0)
            issues.Add(new AirportMapIssue("TAXIWAY_NAME_MISSING",
                $"{unnamedPaths} 条滑行道没有名称数据。"));
        issues.Add(new AirportMapIssue("APRON_GEOMETRY_UNAVAILABLE",
            "SimConnect 设施数据不含机坪面几何，机坪图层为空；这不代表机场没有机坪。"));
        if (runways.Count == 0)
            issues.Add(new AirportMapIssue("RUNWAY_GEOMETRY_MISSING",
                "场景设施中没有跑道记录。"));
        if (taxiPoints.Count == 0 || drawnPaths == 0)
            issues.Add(new AirportMapIssue("TAXI_GEOMETRY_MISSING",
                "场景设施中没有可绘制的滑行道网络。"));
        if (parking.Count == 0)
            issues.Add(new AirportMapIssue("STAND_GEOMETRY_MISSING",
                "场景设施中没有机位记录。"));

        var layers = Enum.GetValues<AirportMapLayerKind>()
            .Where(layer => layer != AirportMapLayerKind.Unknown)
            .Select(layer => new AirportGroundLayerState(
                layer,
                layer switch
                {
                    AirportMapLayerKind.Runways => runways.Count,
                    AirportMapLayerKind.Taxiways => drawnPaths,
                    AirportMapLayerKind.Stands => parking.Count,
                    _ => 0
                },
                features.Count(feature => feature.Layer == layer)))
            .ToArray();
        if (features.Count == 0)
            return Failed("facility-geometry-unavailable",
                $"{wanted} 已识别，但模拟器没有返回可绘制的跑道、滑行道或机位。", wanted);
        var map = new AirportGroundMap(wanted, reference, features, layers, issues);
        var displayName = string.IsNullOrWhiteSpace(airportName) ? wanted : airportName;
        var preview = unresolvedPaths == 0 && Int(airportRow, "closed") == 0
            ? LocalTcTaxiPreviewGraph.Create(map, previewNodes.Values.ToArray(), previewLinks)
            : null;
        return new HostAirportFacilityGeometryResult(
            true, "complete",
            $"已自动加载 {displayName}（{wanted}）设施几何：跑道 {runways.Count} 条、" +
            $"滑行道 {drawnPaths} 段、机位 {parking.Count} 个。" +
            "几何来自模拟器当前场景，仅供地面查看，不是滑行许可。",
            map, wanted, airportName, widths)
        {
            // Airport closure may be numeric (native tiny) or absent in older
            // response versions. Require the explicit open value for preview.
            TaxiPreview = preview,
            // The complete native airport and runway rows retain their
            // original identifiers/dimensions and flags. Imported drawings
            // cannot create this source; no reviewed evidence is inferred.
            ObservedRunways = Str(airportRow, "region") is { Length: > 0 } region
                && runways.Count is > 0 and <= 32
                ? new ObservedRunwayFacility(wanted, region,
                    Array.AsReadOnly(runways.OrderBy(pair => pair.Key).Select(pair => pair.Value)
                        .Prepend(airportRow).ToArray()))
                : null,
            RunwayHoldCandidates = preview is not null && !invalidStartRows
                ? BuildRunwayHoldCandidates(airportRow, reference, runways, starts, taxiPaths, pointByIndex, preview)
                : []
        };
    }

    // A candidate requires actual runway START rows, flags and explicit TAXI_PATH
    // runway designator/topology. A mere nearby hold or airport name is insufficient.
    private static IReadOnlyList<LocalTcRunwayHoldCandidate> BuildRunwayHoldCandidates(
        JsonElement airport, AirportGroundGeoPoint reference, Dictionary<int, JsonElement> runways,
        Dictionary<int, JsonElement> starts, Dictionary<int, JsonElement> paths,
        Dictionary<int, AirportGroundPoint> points, LocalTcTaxiPreviewGraph graph)
    {
        var count = Count(airport, "starts");
        if (count < 1 || count > MaxListCount || starts.Count != count || starts.Keys.Any(i => i >= count)) return [];
        var ends = new Dictionary<string, int>(StringComparer.Ordinal);
        var stripEnds = new Dictionary<int, (string Primary, string Secondary)>();
        foreach (var (id, row) in runways)
        {
            var a = StrictRunwayEnd(Int(row, "primaryNumber"), Int(row, "primaryDesignator"));
            var b = StrictRunwayEnd(Int(row, "secondaryNumber"), Int(row, "secondaryDesignator"));
            if (a is null || b is null) continue; // e.g. non-numbered water strip
            if (!ends.TryAdd(a, id) || !ends.TryAdd(b, id)) return [];
            stripEnds.Add(id, (a, b));
        }
        var startPositions = new Dictionary<string, List<AirportGroundPoint>>(StringComparer.Ordinal);
        foreach (var row in starts.Values)
        {
            if (Int(row, "startType") != 1) continue;
            var ident = StrictRunwayEnd(Int(row, "number"), Int(row, "designator"));
            if (ident is null || !AirportGroundMapProjection.TryProject(reference,
                new(Num(row, "lat") ?? double.NaN, Num(row, "lon") ?? double.NaN), out var p)) continue;
            if (!startPositions.TryGetValue(ident, out var list)) startPositions.Add(ident, list = []);
            list.Add(p);
        }

        var runwayNodes = new Dictionary<int, HashSet<int>>();
        foreach (var row in paths.Values.Where(x => Int(x, "pathType") == 2))
        {
            var id = StrictRunwayEnd(Int(row, "runwayNumber"), Int(row, "runwayDesignator"));
            var from = Int(row, "start"); var to = Int(row, "end");
            if (id is null || !ends.TryGetValue(id, out var strip) || from is null || to is null
                || !points.TryGetValue(from.Value, out var origin) || !points.TryGetValue(to.Value, out var dest)
                || !RunwayContains(runways[strip], reference, origin) || !RunwayContains(runways[strip], reference, dest)) return [];
            foreach (var n in new[] { from.Value, to.Value })
            {
                if (!runwayNodes.TryGetValue(n, out var set)) runwayNodes.Add(n, set = []);
                set.Add(strip);
            }
        }

        var holds = graph.Holds.Where(h => h.Stop == TaxiStop.HoldShort).ToDictionary(h => h.Id.Index);
        var connectedStrips = holds.Keys.ToDictionary(i => i, _ => new HashSet<int>());
        foreach (var row in paths.Values.Where(x => Int(x, "pathType") is 1 or 4))
        {
            if (Int(row, "start") is not { } a || Int(row, "end") is not { } b) continue;
            if (connectedStrips.TryGetValue(a, out var aStrips) && runwayNodes.TryGetValue(b, out var bRunways))
                aStrips.UnionWith(bRunways);
            if (connectedStrips.TryGetValue(b, out var bStrips) && runwayNodes.TryGetValue(a, out var aRunways))
                bStrips.UnionWith(aRunways);
        }

        var output = new List<LocalTcRunwayHoldCandidate>();
        foreach (var (holdIndex, strips) in connectedStrips)
        {
            if (strips.Count != 1 || !stripEnds.TryGetValue(strips.Single(), out var pair)) continue;
            var row = runways[strips.Single()];
            if (!startPositions.TryGetValue(pair.Primary, out var a) || a.Count != 1
                || !startPositions.TryGetValue(pair.Secondary, out var b) || b.Count != 1) continue;
            var length = Num(row, "lengthM")!.Value;
            if (!RunwayContains(row, reference, a[0]) || !RunwayContains(row, reference, b[0])
                || Distance(a[0], b[0]) < length / 2) continue;
            var hold = holds[holdIndex];
            var da = Distance(hold.Point, a[0]); var db = Distance(hold.Point, b[0]);
            // Display-only proximity guard: do not turn a mid-field/ambiguous
            // hold into a departure-threshold candidate, or substitute a closed end.
            if (Math.Min(da, db) > 350 || Math.Abs(da - db) <= 25) continue;
            var primary = da < db;
            var prefix = primary ? "primary" : "secondary";
            if (Int(row, prefix + "Closed") != 0 || Int(row, prefix + "Takeoff") != 1) continue;
            output.Add(new(primary ? pair.Primary : pair.Secondary, hold.Id, hold.Point,
                primary ? a[0] : b[0], length));
        }
        return output.AsReadOnly();
    }

    private static bool RunwayContains(JsonElement row, AirportGroundGeoPoint reference, AirportGroundPoint p)
    {
        if (!AirportGroundMapProjection.TryProject(reference,
            new(Num(row, "lat") ?? double.NaN, Num(row, "lon") ?? double.NaN), out var center)) return false;
        var axis = Direction(Num(row, "headingDeg")!.Value);
        var length = Num(row, "lengthM")!.Value;
        var width = Num(row, "widthM")!.Value;
        var x = p.EastMeters - center.EastMeters; var y = p.NorthMeters - center.NorthMeters;
        return Math.Abs(x * axis.EastMeters + y * axis.NorthMeters) <= length / 2 + 5
            && Math.Abs(x * axis.NorthMeters - y * axis.EastMeters) <= width / 2 + 5;
    }

    private static double Distance(AirportGroundPoint a, AirportGroundPoint b) =>
        Math.Sqrt(Math.Pow(a.EastMeters - b.EastMeters, 2) + Math.Pow(a.NorthMeters - b.NorthMeters, 2));

    private static string? StrictRunwayEnd(int? number, int? designator) =>
        number is >= 1 and <= 36 && designator is >= 0 and <= 3 ? RunwayEnd(number, designator) : null;

    /// <summary>
    /// Project fresh ownship telemetry onto the map plane, with the same
    /// strict envelope rules as the ground-map workspace: connected
    /// session, matching process instance, age within 2 s, unpaused,
    /// generation/sequence bound to the sample. Anything else hides the
    /// ownship marker and says why; no last-position fallback.
    /// </summary>
    public static bool TryProjectOwnship(
        BridgeDiagnosticSnapshot? bridge, AirportGroundGeoPoint reference,
        out AirportGroundPoint point, out string message)
    {
        point = default;
        if (bridge is not { IsConnected: true, Telemetry: { } telemetry }
            || bridge.ProcessInstance == Guid.Empty
            || telemetry.ProcessInstance != bridge.ProcessInstance
            || telemetry.CurrentAgeSeconds is not (>= 0 and <= 2))
        {
            message = "本机未显示：Bridge 未连接或无新鲜遥测。";
            return false;
        }

        if (!TryReadTelemetryPosition(telemetry, out var position))
        {
            message = "本机未显示：Bridge 遥测无效或暂停状态未知/暂停。";
            return false;
        }

        if (!AirportGroundMapProjection.TryProject(reference, position, out point))
        {
            message = "本机未显示：遥测位置超出本地图投影范围（20 km）。";
            return false;
        }

        message = "本机：Bridge 新鲜遥测投影。";
        return true;
    }

    private static bool TryReadTelemetryPosition(
        BridgeTelemetryObservation sample, out AirportGroundGeoPoint? position)
    {
        position = null;
        if (sample.Generation == 0 || sample.Sequence == 0
            || string.IsNullOrWhiteSpace(sample.Json) || sample.Json.Length > 64 * 1024)
            return false;
        try
        {
            using var json = JsonDocument.Parse(sample.Json,
                new JsonDocumentOptions { MaxDepth = 4 });
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return false;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (root.EnumerateObject().Any(p => !names.Add(p.Name))
                || !root.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String || type.GetString() != "telemetry"
                || !root.TryGetProperty("source", out var source)
                || source.ValueKind != JsonValueKind.String
                || source.GetString() != "MSFS2024_SIMCONNECT"
                || !root.TryGetProperty("generation", out var generation)
                || generation.ValueKind != JsonValueKind.Number
                || !generation.TryGetUInt64(out var gen) || gen != sample.Generation
                || !root.TryGetProperty("seq", out var seq)
                || seq.ValueKind != JsonValueKind.Number
                || !seq.TryGetUInt64(out var sequence) || sequence != sample.Sequence
                || !root.TryGetProperty("paused", out var paused)
                || paused.ValueKind != JsonValueKind.False
                || !root.TryGetProperty("lat", out var lat)
                || lat.ValueKind != JsonValueKind.Number || !lat.TryGetDouble(out var latitude)
                || !root.TryGetProperty("lon", out var lon)
                || lon.ValueKind != JsonValueKind.Number || !lon.TryGetDouble(out var longitude))
                return false;
            position = new AirportGroundGeoPoint(latitude, longitude);
            return AirportGroundMapProjection.IsValid(position);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    internal static async Task<IReadOnlyList<string>> RunBridgeProcessAsync(
        string bridgePath, IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(bridgePath)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)
            ?? throw new InvalidOperationException("Bridge process did not start.");
        var lines = new List<string>();
        var drainError = process.StandardError.BaseStream.CopyToAsync(Stream.Null, cancellationToken);
        try
        {
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync(cancellationToken)
                       .ConfigureAwait(false)) is not null)
            {
                lines.Add(line);
                if (lines.Count > MaxRows)
                {
                    try { process.Kill(entireProcessTree: true); } catch { /* already gone */ }
                    throw new InvalidDataException("Bridge 设施回包超过行数上限。");
                }
            }

            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            await drainError.ConfigureAwait(false);
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"Bridge 设施读取退出码：{process.ExitCode}。");
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch { /* already gone */ }
            throw;
        }

        return lines;
    }

    private static HostAirportFacilityGeometryResult Failed(
        string status, string message, string ident) =>
        HostAirportFacilityGeometryResult.Failed(status, message, ident);

    private static bool TryBiasPoint(JsonElement row, out AirportGroundPoint point)
    {
        point = default;
        var east = Num(row, "biasXM");
        var north = Num(row, "biasZM");
        if (east is null || north is null
            || Math.Abs(east.Value) > MaxBiasMeters
            || Math.Abs(north.Value) > MaxBiasMeters)
            return false;
        point = new AirportGroundPoint(east.Value, north.Value);
        return true;
    }

    private static AirportGroundPoint Direction(double headingDegrees)
    {
        var radians = headingDegrees * Math.PI / 180;
        return new AirportGroundPoint(Math.Sin(radians), Math.Cos(radians));
    }

    private static AirportGroundPoint Offset(
        AirportGroundPoint centre, AirportGroundPoint along, double alongMeters,
        AirportGroundPoint across, double acrossMeters) =>
        new(centre.EastMeters + along.EastMeters * alongMeters
                + across.EastMeters * acrossMeters,
            centre.NorthMeters + along.NorthMeters * alongMeters
                + across.NorthMeters * acrossMeters);

    private static string RunwayName(JsonElement row)
    {
        var primary = RunwayEnd(Int(row, "primaryNumber"), Int(row, "primaryDesignator"));
        var secondary = RunwayEnd(Int(row, "secondaryNumber"), Int(row, "secondaryDesignator"));
        return primary.Length > 0 && secondary.Length > 0
            ? $"{primary}/{secondary}"
            : primary.Length > 0 ? primary : secondary;
    }

    private static string RunwayEnd(int? number, int? designator)
    {
        if (number is null or <= 0) return string.Empty;
        var suffix = designator switch
        {
            1 => "L", 2 => "R", 3 => "C", 4 => "W", 5 => "A", 6 => "B", _ => string.Empty
        };
        return number.Value switch
        {
            >= 1 and <= 36 => $"{number.Value:00}{suffix}",
            37 => "N", 38 => "NE", 39 => "E", 40 => "SE",
            41 => "S", 42 => "SW", 43 => "W", 44 => "NW",
            _ => string.Empty
        };
    }

    private static string StandName(JsonElement row)
    {
        var name = ParkingNameText(Int(row, "name"));
        var suffix = ParkingNameText(Int(row, "suffix"));
        var number = UInt(row, "number");
        var label = name;
        if (suffix.Length > 0 && suffix != name)
            label = label.Length == 0
                || suffix.StartsWith(label + " ", StringComparison.Ordinal)
                || suffix.EndsWith(" " + label, StringComparison.Ordinal)
                ? suffix
                : $"{label} {suffix}";
        if (number is > 0)
            label = label.Length > 0 ? $"{label} {number}" : $"机位 {number}";
        return label.Length > 0 ? label : "机位";
    }

    // SIMCONNECT facility parking name/suffix enum (official SDK table).
    private static string ParkingNameText(int? value) => value switch
    {
        1 => "PARKING", 2 => "N PARKING", 3 => "NE PARKING", 4 => "E PARKING",
        5 => "SE PARKING", 6 => "S PARKING", 7 => "SW PARKING", 8 => "W PARKING",
        9 => "NW PARKING", 10 => "GATE", 11 => "DOCK",
        >= 12 and <= 37 => $"GATE {(char)('A' + value.Value - 12)}",
        _ => string.Empty
    };

    private static string? Str(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private static double? Num(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetDouble(out var number) && double.IsFinite(number)
            ? number : null;

    private static int? Int(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number) ? number : null;

    private static uint? UInt(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
        && value.TryGetUInt32(out var number) ? number : null;

    private static int Count(JsonElement root, string name) => Int(root, name) ?? -1;
}
