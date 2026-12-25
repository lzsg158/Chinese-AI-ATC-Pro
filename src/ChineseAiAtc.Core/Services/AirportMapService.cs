using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// MOD-09 offline: R05.01 map layer assembly, R05.02 scenery-origin
/// identification, R05.09 geometry recalculation. Fail-closed: evidence
/// must be whitelisted, fresh, airport-bound and set-complete; unknown
/// geometry is labelled, never invented. No rendering happens here.
/// </summary>
public sealed class AirportMapService
{
    private readonly AirportMapOptions _options;
    public AirportMapService(AirportMapOptions? options = null)
    {
        _options = options ?? new AirportMapOptions();
        _options.Validate();
    }

    private bool Fresh(DateTimeOffset? observed, DateTimeOffset now) =>
        observed is { } t && t.Offset == TimeSpan.Zero && t <= now
        && now - t <= _options.EvidenceMaxAge;

    private static bool ValidNow(DateTimeOffset? now) =>
        now is { } t && t != default && t.Offset == TimeSpan.Zero;

    public AirportMapViewResult BuildMapView(AirportMapViewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var issues = new List<AirportMapIssue>();
        var airport = request.AirportRecordId?.Trim();
        if (string.IsNullOrWhiteSpace(airport))
            issues.Add(new("AIRPORT_MISSING", "机场标识缺失，地图未生成。"));
        if (!ValidNow(request.EvaluationTimeUtc))
            issues.Add(new("TIME_INVALID", "评估时间缺失或非 UTC，地图未生成。"));
        if (request.FeatureSetComplete != true)
            issues.Add(new("SET_INCOMPLETE", "地图要素集合未声明完整，拒绝生成。"));
        if (request.Features is null)
            issues.Add(new("FEATURES_MISSING", "地图要素数据缺失，拒绝生成。"));
        if (request.ZoomLevel is { } zoom
            && (!double.IsFinite(zoom) || zoom < 1 || zoom > 20 || zoom != Math.Floor(zoom)))
            issues.Add(new("ZOOM_INVALID", "缩放级别非法，地图未生成。"));
        if ((request.CenterEastMm is null) != (request.CenterNorthMm is null))
            issues.Add(new("CENTER_INCOMPLETE", "地图中心坐标不完整，拒绝生成。"));
        var visible = new HashSet<AirportMapLayerKind>();
        if (request.VisibleLayers is not null)
            foreach (var layer in request.VisibleLayers)
            {
                if (!Enum.IsDefined(layer) || layer == AirportMapLayerKind.Unknown)
                    issues.Add(new("LAYER_INVALID", "图层开关含非法图层，拒绝生成。"));
                else visible.Add(layer);
            }
        else
            foreach (var layer in Enum.GetValues<AirportMapLayerKind>())
                if (layer != AirportMapLayerKind.Unknown) visible.Add(layer);

        var accepted = new List<AirportMapFeatureRecord>();
        var degraded = false;
        if (issues.Count == 0)
        {
            var now = request.EvaluationTimeUtc!.Value;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var f in request.Features!)
            {
                if (f is null || string.IsNullOrWhiteSpace(f.FeatureId)
                    || !Enum.IsDefined(f.Layer) || f.Layer == AirportMapLayerKind.Unknown
                    || !string.Equals(f.AirportRecordId?.Trim(), airport, StringComparison.Ordinal)
                    || !RunwayEvidenceSources.IsTrusted(f.Source)
                    || !Fresh(f.ObservedAtUtc, now)
                    || !ids.Add(f.FeatureId.Trim()))
                { degraded = true; continue; }
                if (f.GeometryReliable != true || f.EastMm is null || f.NorthMm is null)
                {
                    // Kept but coordinate-less: labelled, never plotted at 0,0.
                    degraded = true;
                    accepted.Add(f with { EastMm = null, NorthMm = null });
                }
                else accepted.Add(f);
            }
            if (degraded)
                issues.Add(new("FEATURES_DEGRADED",
                    "部分地图要素证据不可信或几何不可靠，已降级标注，未编造坐标。"));
        }
        if (issues.Any(i => i.Code != "FEATURES_DEGRADED"))
            return new() { Issues = issues };

        var layers = Enum.GetValues<AirportMapLayerKind>()
            .Where(l => l != AirportMapLayerKind.Unknown)
            .Select(l =>
            {
                var feats = accepted.Where(f => f.Layer == l).ToArray();
                return new AirportMapLayerView
                {
                    Layer = l,
                    Visible = visible.Contains(l),
                    Features = feats,
                    Note = feats.Length == 0
                        ? "该图层无可靠数据（空图层不代表实地不存在）。"
                        : string.Empty
                };
            }).ToArray();
        return new()
        {
            Status = degraded ? AirportMapStatus.Degraded : AirportMapStatus.Accepted,
            Layers = layers,
            ZoomLevel = request.ZoomLevel,
            Issues = issues,
            ChineseText = degraded
                ? "机场地图已组装，部分图层数据不可靠已标注；供独立地图窗口渲染，不代表实时模拟器数据。"
                : "机场地图图层已组装；供独立地图窗口渲染，不代表实时模拟器数据。"
        };
    }

    public SceneryIdentificationResult IdentifyScenery(SceneryIdentificationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var issues = new List<AirportMapIssue>();
        var airport = request.AirportRecordId?.Trim();
        if (string.IsNullOrWhiteSpace(airport))
            issues.Add(new("AIRPORT_MISSING", "机场标识缺失，地景未识别。"));
        if (!ValidNow(request.EvaluationTimeUtc))
            issues.Add(new("TIME_INVALID", "评估时间缺失或非 UTC，地景未识别。"));
        if (request.ObservationSetComplete != true)
            issues.Add(new("SET_INCOMPLETE", "地景观测集合未声明完整，拒绝识别。"));
        if (request.Observations is not { Count: > 0 })
            issues.Add(new("OBSERVATIONS_MISSING", "地景观测缺失，来源未知，不猜。"));
        if (issues.Count > 0) return new() { Issues = issues };

        var now = request.EvaluationTimeUtc!.Value;
        var trusted = new List<SceneryObservationRecord>();
        foreach (var o in request.Observations!)
        {
            if (o is null || !Enum.IsDefined(o.Origin) || o.Origin == SceneryOrigin.Unknown
                || !string.Equals(o.AirportRecordId?.Trim(), airport, StringComparison.Ordinal)
                || !RunwayEvidenceSources.IsTrusted(o.Source)
                || !Fresh(o.ObservedAtUtc, now))
                continue;
            trusted.Add(o);
        }
        if (trusted.Count == 0)
            return new()
            {
                Status = AirportMapStatus.Degraded,
                Issues = [new("NO_TRUSTED_OBSERVATION", "无可信地景观测，来源未知，不猜。")],
                ChineseText = "地景来源未知，已降级标注。"
            };
        var origins = trusted.Select(o => o.Origin).Distinct().ToArray();
        var packages = trusted.Select(o => o.PackageId?.Trim())
            .Where(p => !string.IsNullOrWhiteSpace(p)).Distinct(StringComparer.Ordinal).ToArray();
        if (origins.Length > 1 || packages.Length > 1)
            return new()
            {
                Status = AirportMapStatus.Degraded,
                Issues = [new("SCENERY_CONFLICT", "地景观测互相冲突，来源未知，已降级标注。")],
                ChineseText = "地景来源冲突，已降级标注，不猜。"
            };
        return new()
        {
            Status = AirportMapStatus.Accepted,
            Origin = origins[0],
            PackageId = packages.Length == 1 ? packages[0] : null,
            ChineseText = origins[0] == SceneryOrigin.Default
                ? "地景识别为默认地景。" : "地景识别为第三方地景。"
        };
    }

    public GeometryRecalculationResult Recalculate(GeometryRecalculationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var issues = new List<AirportMapIssue>();
        if (!ValidNow(request.EvaluationTimeUtc))
            issues.Add(new("TIME_INVALID", "评估时间缺失或非 UTC，未重算。"));
        if (request.PreviousRoute is null)
            issues.Add(new("PREVIOUS_MISSING", "旧路线缺失，未重算。"));
        if (issues.Count > 0) return new() { Issues = issues };

        var previous = request.PreviousRoute!;
        var now = request.EvaluationTimeUtc!.Value;
        if (request.NewGeometryReliable != true || request.NewGraph is null
            || request.CurrentKey is null)
            return new()
            {
                Status = GeometryRecalculationStatus.KeptPreviousStale,
                Route = previous,
                PreviousInvalidated = true,
                Issues = [new("GEOMETRY_UNRELIABLE",
                    "新几何不可靠或缺失，拒绝重算；旧路线保留但已标注失效，不得当现行路线使用。")],
                ChineseText = "新几何不可靠，未重算，旧路线已标注失效。"
            };
        if (request.CurrentKey == previous.Key)
            return new()
            {
                Status = GeometryRecalculationStatus.KeptPreviousStale,
                Route = previous,
                PreviousInvalidated = false,
                Issues = [new("GEOMETRY_UNCHANGED", "几何版本未变化，无需重算。")],
                ChineseText = "几何未变化，旧路线仍为现行。"
            };
        var route = OfflineTaxiRoutePlanner.Plan(request.NewGraph, request.CurrentKey,
            now, previous.Origin, previous.Destination);
        if (route is null)
            return new()
            {
                Status = GeometryRecalculationStatus.KeptPreviousStale,
                Route = previous,
                PreviousInvalidated = true,
                Issues = [new("RECALC_NO_ROUTE",
                    "新几何下无可用路线，旧路线已标注失效，不得继续使用。")],
                ChineseText = "新几何下无可用路线，旧路线已标注失效。"
            };
        return new()
        {
            Status = GeometryRecalculationStatus.Recalculated,
            Route = route,
            PreviousInvalidated = true,
            ChineseText = "已按新几何重算滑行路线，旧路线失效；路线不是滑行许可。"
        };
    }
}
