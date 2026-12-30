using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public enum AirportGroundViewMode { TwoD, ThreeD }

public sealed record HostAirportGround3DState(
    HostAirportGroundMapState GroundMap, AirportGround3DParameters Parameters,
    AirportGround3DScene Scene, AirportGroundViewMode RequestedMode, AirportGroundViewMode EffectiveMode,
    string? FallbackReason)
{
    /// <summary>Only the existing validated Bridge overlay is eligible. The marker is at the display plane, not a measured altitude.</summary>
    public AirportGround3DPoint? OwnshipMarker =>
        EffectiveMode == AirportGroundViewMode.ThreeD
        && GroundMap.Ownship is { Status: GroundMapOwnshipStatus.Available, Position: { } point }
            ? new(point.EastMeters, point.NorthMeters, 0) : null;
}

/// <summary>
/// Composes the existing strict 2D import/Bridge workspace. 3D is an optional
/// display projection; failures do not affect the underlying map or its save/telemetry state.
/// Dimensions are scoped to the current import and never persisted as airport facts.
/// </summary>
public sealed class HostAirportGround3DWorkspace
{
    private readonly HostAirportGroundMapWorkspace _ground;
    private AirportGround3DParameters _parameters = new();
    private AirportGround3DScene _scene;
    private AirportGroundViewMode _requested = AirportGroundViewMode.ThreeD;
    private string? _renderFailure;
    private IReadOnlyDictionary<string, double>? _liveWidthsMeters;
    // Display extrusion only; never a simulation altitude or physical facility height.
    public const double LiveVisualThicknessMeters = 1;

    public HostAirportGround3DWorkspace(Func<DateTimeOffset>? clock = null,
        Func<BridgeTelemetryObservation, double>? telemetryAge = null)
    {
        _ground = new(clock, telemetryAge);
        _scene = AirportGround3DBuilder.Build(null, _parameters);
    }

    public HostAirportGroundMapOperation LoadFile(string? path)
    {
        var result = _ground.LoadFile(path);
        _liveWidthsMeters = null;
        ClearDimensions();
        return result;
    }

    public HostAirportGroundMapOperation LoadJson(string? json)
    {
        var result = _ground.LoadJson(json);
        _liveWidthsMeters = null;
        ClearDimensions();
        return result;
    }

    public HostAirportGroundMapOperation LoadLiveGeometry(HostAirportFacilityGeometryResult result)
    {
        var imported = _ground.LoadLiveGeometry(result);
        _liveWidthsMeters = imported.Succeeded ? result.FeatureWidthsMeters : null;
        _parameters = imported.Succeeded
            ? new(VisualThicknessMeters: LiveVisualThicknessMeters) : new();
        Rebuild();
        return imported;
    }

    public HostAirportGroundMapOperation SaveFile(string? path) => _ground.SaveFile(path);

    public void ClearDimensions()
    {
        _parameters = new();
        Rebuild();
    }

    /// <summary>Every non-empty value is explicit operator input; empty = unknown. Invalid input clears the previous 3D scene.</summary>
    public HostAirportGroundMapOperation ApplyDimensions(string? runway, string? taxiway, string? standPoint, string? thickness)
    {
        if (!TryDimension(runway, AirportGround3DBuilder.MaxWidthMeters, out var runwayWidth)
            || !TryDimension(taxiway, AirportGround3DBuilder.MaxWidthMeters, out var taxiwayWidth)
            || !TryDimension(standPoint, AirportGround3DBuilder.MaxWidthMeters, out var standSide)
            || !TryDimension(thickness, AirportGround3DBuilder.MaxThicknessMeters, out var visualThickness))
        {
            _parameters = new();
            _scene = new(Array.Empty<AirportGround3DMesh>(), Array.AsReadOnly(new[]
            {
                new AirportMapIssue("DIMENSIONS_INVALID", "3D 尺寸输入无效；已清除旧 3D 并保留 2D。")
            }));
            _renderFailure = null;
            return new(false, _scene.Issues[0].Message);
        }

        _parameters = new(runwayWidth, taxiwayWidth, standSide, visualThickness);
        Rebuild();
        return new(_scene.HasGeometry, _scene.HasGeometry
            ? $"已应用操作员显示尺寸，生成 {_scene.Meshes.Count} 个网格；不是实测设施宽度/高度。"
            : _scene.Issues.LastOrDefault()?.Message ?? "3D 无可用网格。");
    }

    public void RequestMode(AirportGroundViewMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        _requested = mode;
        if (mode == AirportGroundViewMode.ThreeD)
            _renderFailure = null; // explicit retry, never a timer-triggered resurrection
    }

    public void Report3DRenderFailure()
    {
        _renderFailure = "3D 初始化或绘制失败，已自动回退 2D；可手动重试 3D。";
    }

    public HostAirportGround3DState GetState(BridgeDiagnosticSnapshot? bridge = null)
    {
        var map = _ground.GetState(bridge);
        var canShow = _scene.HasGeometry && _renderFailure is null;
        var mode = _requested == AirportGroundViewMode.ThreeD && canShow
            ? AirportGroundViewMode.ThreeD : AirportGroundViewMode.TwoD;
        var reason = _requested == AirportGroundViewMode.ThreeD && !canShow
            ? _renderFailure ?? _scene.Issues.LastOrDefault()?.Message ?? "3D 无可用网格。" : null;
        return new(map, _parameters, _scene, _requested, mode, reason);
    }

    private void Rebuild()
    {
        _renderFailure = null;
        try
        {
            _scene = AirportGround3DBuilder.Build(_ground.GetState().Map, _parameters, _liveWidthsMeters);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException
            or ArithmeticException or OutOfMemoryException)
        {
            _scene = new(Array.Empty<AirportGround3DMesh>(), Array.AsReadOnly(new[]
            {
                new AirportMapIssue("MESH_BUILD_FAILED", "3D 网格构建失败，保留 2D。")
            }));
        }
    }

    private static bool TryDimension(string? text, double maximum, out double? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
            return true;
        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            || !AirportGround3DBuilder.ValidDimension(parsed, maximum))
            return false;
        value = parsed;
        return true;
    }
}
