using System.IO;
using System.Security;
using System.Text;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>MOD-09 R05.01 offline map preview driven by an operator-selected JSON file.</summary>
public sealed record HostAirportMapPreviewResult(
    bool Succeeded, AirportMapViewResult? Map, string Message);

/// <summary>
/// Loads an airport map request from a strict JSON file and assembles the
/// R05.01 layer view. Evaluation time is the host clock unless the operator
/// explicitly supplies a UTC snapshot time; file timestamps are never trusted
/// as the evaluation time. No MSFS/COM data is read or invented here.
/// </summary>
public sealed class HostAirportMapWorkspace
{
    private readonly Func<DateTimeOffset> _clock;
    private readonly AirportMapService _service;

    public HostAirportMapWorkspace(Func<DateTimeOffset>? clock = null, AirportMapService? service = null)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _service = service ?? new AirportMapService();
    }

    public HostAirportMapPreviewResult PreviewFile(string? path, DateTimeOffset? evaluationTimeUtc = null)
    {
        if (string.IsNullOrWhiteSpace(path))
            return Rejected("MAP_FILE_PATH", "机场地图文件路径不能为空。");
        string json;
        try
        {
            json = HostRoutePreviewWorkspace.ReadBoundedText(path, "机场地图");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or InvalidDataException or NotSupportedException
            or SecurityException or DecoderFallbackException)
        {
            return Rejected("MAP_FILE_READ", $"读取机场地图文件失败：{error.Message}");
        }

        return Preview(json, evaluationTimeUtc);
    }

    public HostAirportMapPreviewResult Preview(string? json, DateTimeOffset? evaluationTimeUtc = null)
    {
        var document = HostRoutePreviewWorkspace.ParseStrict<AirportMapDocument>(
            json, "机场地图", out var error);
        if (document is null)
            return Rejected("MAP_JSON_INVALID", error ?? "机场地图 JSON 无效。");

        List<AirportMapLayerKind>? visible = null;
        if (document.VisibleLayers is not null)
        {
            visible = new List<AirportMapLayerKind>();
            foreach (var raw in document.VisibleLayers)
            {
                if (!TryParseLayer(raw, out var layer))
                    return Rejected("MAP_JSON_INVALID", $"可见图层名称无效：{raw}");
                visible.Add(layer);
            }
        }

        List<AirportMapFeatureRecord?>? features = null;
        if (document.Features is not null)
        {
            features = new List<AirportMapFeatureRecord?>();
            foreach (var feature in document.Features)
            {
                if (feature is null)
                {
                    features.Add(null);
                    continue;
                }

                var layerKnown = TryParseLayer(feature.Layer, out var layer);
                if (!layerKnown)
                    return Rejected("MAP_JSON_INVALID",
                        $"要素 {feature.FeatureId ?? "(未命名)"} 的图层名称无效：{feature.Layer}");
                features.Add(new AirportMapFeatureRecord
                {
                    FeatureId = feature.FeatureId,
                    Layer = layer,
                    Name = feature.Name,
                    AirportRecordId = feature.AirportRecordId,
                    EastMm = feature.EastMm,
                    NorthMm = feature.NorthMm,
                    GeometryReliable = feature.GeometryReliable,
                    Source = feature.Source,
                    ObservedAtUtc = feature.ObservedAtUtc
                });
            }
        }

        var now = evaluationTimeUtc ?? _clock();
        if (now == default || now.Offset != TimeSpan.Zero)
            return Rejected("EVALUATION_TIME_INVALID", "评估时间必须为 UTC 时间。");

        var request = new AirportMapViewRequest
        {
            AirportRecordId = document.AirportRecordId,
            EvaluationTimeUtc = now,
            Features = features,
            FeatureSetComplete = document.FeatureSetComplete,
            VisibleLayers = visible,
            ZoomLevel = document.ZoomLevel,
            CenterEastMm = document.CenterEastMm,
            CenterNorthMm = document.CenterNorthMm
        };
        var map = _service.BuildMapView(request);
        if (map.Status == AirportMapStatus.Rejected)
        {
            var message = string.Join(" ", map.Issues.Select(i => $"{i.Code}：{i.Message}"));
            return new HostAirportMapPreviewResult(false, map,
                string.IsNullOrWhiteSpace(message) ? "机场地图未生成。" : message);
        }

        return new HostAirportMapPreviewResult(true, map, map.ChineseText);
    }

    private static HostAirportMapPreviewResult Rejected(string code, string message) =>
        new(false, null, $"{code}：{message}");

    private static bool TryParseLayer(string? text, out AirportMapLayerKind layer)
    {
        layer = AirportMapLayerKind.Unknown;
        var value = text?.Trim();
        if (string.IsNullOrEmpty(value))
            return false;
        switch (value)
        {
            case "跑道": layer = AirportMapLayerKind.Runways; return true;
            case "滑行道": layer = AirportMapLayerKind.Taxiways; return true;
            case "机坪": layer = AirportMapLayerKind.Aprons; return true;
            case "机位": layer = AirportMapLayerKind.Stands; return true;
        }

        return Enum.TryParse(value, ignoreCase: false, out layer)
            && Enum.IsDefined(layer) && layer != AirportMapLayerKind.Unknown;
    }

    private sealed record AirportMapDocument
    {
        public string? AirportRecordId { get; init; }
        public List<AirportMapFeatureDocument?>? Features { get; init; }
        public bool? FeatureSetComplete { get; init; }
        public List<string?>? VisibleLayers { get; init; }
        public double? ZoomLevel { get; init; }
        public long? CenterEastMm { get; init; }
        public long? CenterNorthMm { get; init; }
    }

    private sealed record AirportMapFeatureDocument
    {
        public string? FeatureId { get; init; }
        public string? Layer { get; init; }
        public string? Name { get; init; }
        public string? AirportRecordId { get; init; }
        public long? EastMm { get; init; }
        public long? NorthMm { get; init; }
        public bool? GeometryReliable { get; init; }
        public string? Source { get; init; }
        public DateTimeOffset? ObservedAtUtc { get; init; }
    }
}
