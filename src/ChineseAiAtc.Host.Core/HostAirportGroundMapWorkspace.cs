using System.Security;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public enum GroundMapOwnshipStatus { NoMap, NoGeometry, NoTelemetry, InvalidTelemetry, OutsideMap, Available }

public sealed record GroundMapOwnship(
    GroundMapOwnshipStatus Status, AirportGroundPoint? Position, string Message)
{
    public bool IsOnGround { get; init; }
}

/// <summary>Map load correlation only; not a clearance authority.</summary>
public sealed record GroundMapLiveKey(Guid ProcessInstance, ulong Generation, ulong FlightSequence, string Icao)
{
    public static GroundMapLiveKey? Read(BridgeDiagnosticSnapshot? bridge, HostCurrentAirportObservation? airport)
    {
        if (bridge is not { IsConnected: true, Telemetry: { } telemetry }
            || bridge.ProcessInstance == Guid.Empty || telemetry.ProcessInstance != bridge.ProcessInstance
            || telemetry.Generation == 0 || telemetry.Sequence == 0 || string.IsNullOrWhiteSpace(telemetry.Json)
            || telemetry.Json.Length > 64 * 1024
            || airport is not { CanLoadFacilityMap: true, MatchedIcao: { } ident }
            || string.IsNullOrWhiteSpace(ident)
            || !BridgeTelemetryIdentity.TryReadFlightSequence(telemetry.Json, out var flight)) return null;
        return new(bridge.ProcessInstance, telemetry.Generation, flight, ident.Trim().ToUpperInvariant());
    }
}

public sealed record HostAirportGroundMapState(
    AirportGroundMap? Map, string Message, IReadOnlyList<AirportMapIssue> Issues, GroundMapOwnship Ownship)
{
    public bool CanSave { get; init; } = Map is not null;
    public LocalTcTaxiPreviewGraph? TaxiPreview { get; init; }
    public StormTaxiSurfacePosition Surface { get; init; } = StormTaxiSurfacePosition.Unknown;
    public StormTaxiRouteProgress Progress { get; init; } = StormTaxiRouteProgress.Unknown;
    public IReadOnlyList<LocalTcTaxiMark> GuidanceMarks { get; init; } = [];
    public int RunwayHoldCandidateCount { get; init; }
    public bool CanPlanArrival { get; init; }
    public LocalTcTaxiRoutePreview? ActiveArrivalPreview { get; init; }
}

public sealed record HostAirportGroundMapOperation(bool Succeeded, string Message);

/// <summary>Operator-selected offline document and a read-only, non-persistent Bridge overlay.
/// No sample, route, current airport, or default template can manufacture ownship coordinates.
/// </summary>
public sealed class HostAirportGroundMapWorkspace
{
    public const double MaxTelemetryAgeSeconds = 2;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<BridgeTelemetryObservation, double> _telemetryAge;
    private string? _validatedJson;
    private AirportGroundMap? _map;
    private LocalTcTaxiPreviewGraph? _taxiPreview;
    private IReadOnlyList<LocalTcRunwayHoldCandidate> _runwayHolds = [];
    private IReadOnlyDictionary<string, double> _widths = new Dictionary<string, double>();
    private GroundMapLiveKey? _liveKey;
    private LocalTcTaxiRoutePreview? _selectedPreview;
    private IReadOnlyList<AirportMapIssue> _issues = [];
    private string _message = "地面图未加载：等待当前机场设施数据，或从高级设置导入已校验地面图。";

    public HostAirportGroundMapWorkspace(Func<DateTimeOffset>? clock = null,
        Func<BridgeTelemetryObservation, double>? telemetryAge = null)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _telemetryAge = telemetryAge ?? (sample => sample.CurrentAgeSeconds);
    }

    public HostAirportGroundMapOperation LoadFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return Reject("MAP_FILE_PATH", "请选择地面图 JSON 文件。");
        try
        {
            return LoadJson(HostRoutePreviewWorkspace.ReadBoundedText(path, "地面图"));
        }
        catch (Exception error) when (IsFileError(error))
        {
            return Reject("MAP_FILE_READ", $"地面图读取失败：{error.Message}");
        }
    }

    public HostAirportGroundMapOperation LoadJson(string? json)
    {
        var result = AirportGroundMapJson.Parse(json, _clock());
        if (!result.Succeeded)
        {
            _map = null;
            _taxiPreview = null;
            _runwayHolds = [];
            _liveKey = null;
            _selectedPreview = null;
            _validatedJson = null;
            _issues = result.Issues;
            _message = string.Join(" ", _issues.Select(issue => issue.Message));
            return new(false, _message);
        }

        var map = result.Map!;
        _map = map;
        _taxiPreview = null;
        _runwayHolds = [];
        _liveKey = null;
        _selectedPreview = null;
        var validated = json!;
        _validatedJson = validated[0] == '\uFEFF' ? validated[1..] : validated;
        _issues = result.Issues;
        _message = $"已导入 {map.AirportRecordId}：可绘制 {map.Features.Count} 个几何。"
            + (map.Status == AirportMapStatus.Degraded ? " 存在缺失或不可靠图层，请查看警告。" : "")
            + " 导入声明不代表 MSFS 设施已验证。";
        return new(true, _message);
    }

    /// <summary>Use the same validated live facility result as the main airport map.
    /// Runtime geometry has no imported JSON document to export.</summary>
    public HostAirportGroundMapOperation LoadLiveGeometry(HostAirportFacilityGeometryResult result, GroundMapLiveKey? key = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!result.Succeeded || result.Map is not { } map || map.Features.Count == 0
            || !string.Equals(map.AirportRecordId, result.Ident, StringComparison.OrdinalIgnoreCase))
            return Reject("LIVE_GEOMETRY_UNAVAILABLE", result.Message);
        _map = map;
        _taxiPreview = result.TaxiPreview is { } preview && preview.Airport == map.AirportRecordId ? preview : null;
        _runwayHolds = _taxiPreview is not null ? result.RunwayHoldCandidates : [];
        _widths = result.FeatureWidthsMeters;
        _liveKey = key is not null && key.Icao == map.AirportRecordId ? key : null;
        _selectedPreview = null;
        _validatedJson = null;
        _issues = map.Issues;
        _message = result.Message;
        return new(true, _message);
    }

    /// <summary>Save the validated input document, including excluded features and their provenance.
    /// A temporary sibling file prevents a partially written destination. No telemetry is saved.</summary>
    public HostAirportGroundMapOperation SaveFile(string? path)
    {
        if (_validatedJson is null)
            return new(false, "没有已校验的地面图可保存。");
        if (string.IsNullOrWhiteSpace(path))
            return new(false, "请选择保存路径。");
        string? temporary = null;
        var createdTemporary = false;
        try
        {
            var destination = Path.GetFullPath(path);
            var directory = Path.GetDirectoryName(destination)
                ?? throw new IOException("保存目录缺失。");
            temporary = Path.Combine(directory, $".airport-ground-map-{Guid.NewGuid():N}.tmp");
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                createdTemporary = true;
                var bytes = new UTF8Encoding(false, true).GetBytes(_validatedJson);
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite: true);
            temporary = null;
            return new(true, "已保存经过校验的离线地面图 JSON；不含本机遥测。");
        }
        catch (Exception error) when (IsFileError(error))
        {
            return new(false, $"地面图保存失败：{error.Message}");
        }
        finally
        {
            if (createdTemporary && temporary is not null)
                try { File.Delete(temporary); }
                catch (Exception error) when (IsFileError(error)) { /* best-effort cleanup */ }
        }
    }

    /// <summary>Re-evaluate the current diagnostic observation on every refresh.
    /// No last-position fallback after disconnect, invalid sample, stale data or new map.</summary>
    public HostAirportGroundMapState GetState(BridgeDiagnosticSnapshot? bridge = null,
        HostCurrentAirportObservation? currentAirport = null)
    {
        var ownship = GetOwnship(bridge);
        var surface = StormTaxiSurfacePosition.Unknown;
        var progress = StormTaxiRouteProgress.Unknown;
        IReadOnlyList<LocalTcTaxiMark> marks = [];
        var now = _clock();
        bool canPlanArrival = false;
        if (_map is { } map && _liveKey is not null && _liveKey == GroundMapLiveKey.Read(bridge, currentAirport)
            && currentAirport is { } airport && now >= airport.EvaluatedAtUtc
            && now - airport.EvaluatedAtUtc <= HostCurrentAirportWorkspace.DefaultMaxTelemetryAge
            && ownship is { IsOnGround: true, Position: { } point })
        {
            surface = StormTaxiSurfaceAdvisor.Locate(map, point);
            canPlanArrival = _taxiPreview is not null && surface.Kind == StormTaxiSurfaceKind.Taxiway;
            if (_selectedPreview is { IsArrival: true } arrival && (surface.Kind is StormTaxiSurfaceKind.Runway
                or StormTaxiSurfaceKind.ClosedTaxiway or StormTaxiSurfaceKind.Ambiguous
                || _taxiPreview is not { } graph
                || !WilcoArrivalStandAdvisor.Eligible(map,
                    graph.Stands.Where(s => s.Id == arrival.Destination), _widths, point, bridge).Contains(arrival.Destination)))
                _selectedPreview = null;
            if (_selectedPreview is { } preview
                && surface.Kind is not (StormTaxiSurfaceKind.Runway or StormTaxiSurfaceKind.ClosedTaxiway or StormTaxiSurfaceKind.Ambiguous))
            {
                progress = StormTaxiSurfaceAdvisor.Analyze(preview, point);
                marks = LocalTcAutomaticTaxiAdvisor.Marks(preview, progress);
            }
        }
        else if (_selectedPreview is { IsArrival: true })
            _selectedPreview = null;
        return new(_map, _message, _issues, ownship)
        {
            CanSave = _validatedJson is not null, TaxiPreview = _taxiPreview,
            Surface = surface, Progress = progress, GuidanceMarks = marks,
            RunwayHoldCandidateCount = surface.Kind == StormTaxiSurfaceKind.Stand ? _runwayHolds.Count : 0,
            CanPlanArrival = canPlanArrival,
            ActiveArrivalPreview = _selectedPreview is { IsArrival: true } active ? active : null
        };
    }

    public LocalTcTaxiRoutePreview? PlanTaxiPreview(TaxiNodeId origin, TaxiNodeId destination) =>
        _selectedPreview = _taxiPreview?.Plan(origin, destination);

    public LocalTcAutomaticTaxiPlan? PlanAutomaticTaxiPreview(TaxiNodeId stand,
        BridgeDiagnosticSnapshot? bridge, HostCurrentAirportObservation? airport)
    {
        _selectedPreview = null;
        var state = GetState(bridge, airport);
        if (stand.Kind != TaxiNodeKind.Stand || state.Surface.Kind != StormTaxiSurfaceKind.Stand
            || state.Surface.StandIndex != stand.Index || _taxiPreview is not { } graph) return null;
        var result = LocalTcAutomaticTaxiAdvisor.Pick(graph, stand, _runwayHolds);
        _selectedPreview = result?.Route;
        return result;
    }

    public LocalTcTaxiRoutePreview? PlanArrivalPreview(BridgeDiagnosticSnapshot? bridge,
        HostCurrentAirportObservation? airport)
    {
        _selectedPreview = null;
        var state = GetState(bridge, airport);
        if (!state.CanPlanArrival || state.Ownship.Position is not { } point
            || _map is not { } map || _taxiPreview is not { } graph) return null;
        var eligible = WilcoArrivalStandAdvisor.Eligible(map, graph.Stands, _widths, point, bridge);
        return _selectedPreview = graph.PlanArrival(point, eligible);
    }

    public void ClearTaxiPreview() => _selectedPreview = null;

    private GroundMapOwnship GetOwnship(BridgeDiagnosticSnapshot? bridge)
    {
        if (_map is null)
            return Hidden(GroundMapOwnshipStatus.NoMap, "本机未显示：尚未加载地面图。");
        if (_map.Features.Count == 0)
            return Hidden(GroundMapOwnshipStatus.NoGeometry, "本机未显示：没有可靠底图几何。");
        if (bridge is not { IsConnected: true, Telemetry: { } telemetry }
            || bridge.ProcessInstance == Guid.Empty || telemetry.ProcessInstance != bridge.ProcessInstance
            || _telemetryAge(telemetry) is not (>= 0 and <= MaxTelemetryAgeSeconds))
            return Hidden(GroundMapOwnshipStatus.NoTelemetry, "本机未显示：Bridge 未连接或无新鲜遥测。");
        if (!TryReadPosition(telemetry, out var position, out var onGround))
            return Hidden(GroundMapOwnshipStatus.InvalidTelemetry, "本机未显示：Bridge 遥测无效或暂停状态未知/暂停。");
        if (!AirportGroundMapProjection.TryProject(_map.Reference, position, out var point))
            return Hidden(GroundMapOwnshipStatus.OutsideMap, "本机未显示：遥测位置超出地面图投影范围。");
        return new(GroundMapOwnshipStatus.Available, point,
            "本机：Bridge 新鲜遥测平面投影（不代表已识别机场或地面占用）。") { IsOnGround = onGround };
    }

    // Consume only position fields of the actual user-telemetry wire envelope; no motion,
    // callsign or other unrelated field defaults. The production caller supplies a
    // connected Bridge diagnostic snapshot, never file/UI/plan inputs.
    private static bool TryReadPosition(BridgeTelemetryObservation sample, out AirportGroundGeoPoint? position, out bool onGround)
    {
        position = null;
        onGround = false;
        if (sample.Generation == 0 || sample.Sequence == 0 || string.IsNullOrWhiteSpace(sample.Json)
            || sample.Json.Length > 64 * 1024)
            return false;
        try
        {
            using var json = JsonDocument.Parse(sample.Json, new JsonDocumentOptions { MaxDepth = 4 });
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return false;
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (root.EnumerateObject().Any(p => !names.Add(p.Name))
                || !root.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String
                || type.GetString() != "telemetry"
                || !root.TryGetProperty("source", out var source) || source.ValueKind != JsonValueKind.String
                || source.GetString() != "MSFS2024_SIMCONNECT"
                || !root.TryGetProperty("generation", out var generation) || generation.ValueKind != JsonValueKind.Number
                || !generation.TryGetUInt64(out var gen) || gen != sample.Generation
                || !root.TryGetProperty("seq", out var seq) || seq.ValueKind != JsonValueKind.Number
                || !seq.TryGetUInt64(out var sequence) || sequence != sample.Sequence
                || !root.TryGetProperty("paused", out var paused) || paused.ValueKind != JsonValueKind.False
                || !root.TryGetProperty("lat", out var lat) || lat.ValueKind != JsonValueKind.Number
                || !lat.TryGetDouble(out var latitude)
                || !root.TryGetProperty("lon", out var lon) || lon.ValueKind != JsonValueKind.Number
                || !lon.TryGetDouble(out var longitude))
                return false;
            position = new(latitude, longitude);
            onGround = root.TryGetProperty("onGround", out var ground) && ground.ValueKind == JsonValueKind.True;
            return AirportGroundMapProjection.IsValid(position);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private HostAirportGroundMapOperation Reject(string code, string message)
    {
        _map = null;
        _taxiPreview = null;
        _runwayHolds = [];
        _liveKey = null;
        _selectedPreview = null;
        _validatedJson = null;
        _issues = Array.AsReadOnly(new[] { new AirportMapIssue(code, message) });
        _message = message;
        return new(false, _message);
    }

    private static GroundMapOwnship Hidden(GroundMapOwnshipStatus status, string message) =>
        new(status, null, message);

    private static bool IsFileError(Exception error) =>
        error is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException
            or NotSupportedException or SecurityException;
}
