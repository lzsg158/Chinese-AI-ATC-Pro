using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// PC-05 offline: builds the Host ground-map taxi-route overlay (route
/// polyline, per-segment green arrows, hold markers, HUD lines) from
/// route nodes plus an accepted <see cref="TaxiGuidanceResult"/>.
/// Fail-closed: any missing, illegal or mutually conflicting input
/// rejects the whole overlay with reasons; nothing is partially built
/// and no coordinate, direction or text is invented. The result is a
/// map-window model only — it is not in-game display, does not change
/// <see cref="TaxiGuidanceResult.ActuallyDisplayed"/>, and is not a
/// taxi clearance.
/// </summary>
public static class TaxiRouteOverlayBuilder
{
    private const int MaxRouteNodes = 10_000;

    public static TaxiRouteOverlay Build(TaxiRouteOverlayRequest? request)
    {
        if (request is null)
            return Reject("OVERLAY_REQUEST_MISSING", "滑行路线叠加层请求缺失，未生成。");

        var options = request.Options ?? new TaxiRouteOverlayOptions();
        if (!double.IsFinite(options.ArrowLengthMeters)
            || options.ArrowLengthMeters <= 0 || options.ArrowLengthMeters > 1000
            || options.MaxHudLines is < 1 or > 8)
            return Reject("OVERLAY_OPTIONS_INVALID", "滑行路线叠加层选项非法，未生成。");

        var guidance = request.Guidance;
        if (guidance is null || !guidance.IsAccepted)
            return Reject("GUIDANCE_NOT_ACCEPTED",
                "滑行引导未被接受（缺失或已拒绝），不绘制路线叠加层，不沿用旧引导。");
        if (string.IsNullOrWhiteSpace(guidance.NextNodeId)
            || guidance.ArrowBearingDegrees is not { } bearing
            || !double.IsFinite(bearing) || bearing < 0 || bearing >= 360
            || guidance.DistanceToNextNodeMeters is not { } distance
            || !double.IsFinite(distance) || distance < 0
            || guidance.Deviation == TaxiDeviationState.Unknown
            || !Enum.IsDefined(guidance.Deviation)
            || string.IsNullOrWhiteSpace(guidance.HudText))
            return Reject("GUIDANCE_INCOMPLETE",
                "滑行引导结果不完整（下一节点/方位/距离/偏离/HUD 缺失或非法），不绘制叠加层。");

        if (request.RouteNodes is not { Count: >= 2 and <= MaxRouteNodes } routeNodes)
            return Reject("ROUTE_MISSING", "滑行路线节点不足或过多，拒绝生成叠加层。");

        var nodes = new List<TaxiGuidanceNode>(routeNodes.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in routeNodes)
        {
            if (node is null || string.IsNullOrWhiteSpace(node.NodeId)
                || node.EastMm is null || node.NorthMm is null
                || !Enum.IsDefined(node.Stop) || node.Stop == TaxiStop.Unknown
                || !ids.Add(node.NodeId.Trim()))
                return Reject("ROUTE_NODE_INVALID",
                    "滑行路线节点非法、重名或坐标缺失，拒绝生成叠加层，不编造坐标。");
            nodes.Add(node);
        }

        var points = nodes
            .Select(n => new AirportGroundPoint(n.EastMm!.Value / 1000.0, n.NorthMm!.Value / 1000.0))
            .ToArray();
        for (var i = 0; i + 1 < points.Length; i++)
        {
            if (points[i] == points[i + 1])
                return Reject("ROUTE_SEGMENT_ZERO_LENGTH",
                    "滑行路线存在相邻重合节点，方向无法确定，拒绝生成叠加层。");
        }

        var nextId = guidance.NextNodeId.Trim();
        var nextIndex = nodes.FindIndex(n => n.NodeId!.Trim() == nextId);
        if (nextIndex <= 0)
            return Reject("GUIDANCE_ROUTE_CONFLICT",
                "引导的下一节点不在路线中或为路线起点，与路线冲突，拒绝生成叠加层。");
        var next = nodes[nextIndex];
        var nextIsHold = IsHold(next.Stop);
        if (guidance.HoldShortAhead != nextIsHold)
            return Reject("GUIDANCE_ROUTE_CONFLICT",
                "引导的等待点标记与路线节点类型冲突，拒绝生成叠加层。");
        var guidanceTaxiway = guidance.NextTaxiwayName?.Trim();
        var nodeTaxiway = string.IsNullOrWhiteSpace(next.TaxiwayName) ? null : next.TaxiwayName.Trim();
        if (guidanceTaxiway is not null && guidanceTaxiway != nodeTaxiway)
            return Reject("GUIDANCE_ROUTE_CONFLICT",
                "引导的下一滑行道名与路线节点不一致，拒绝生成叠加层。");

        // HUD lines are the guidance sentences verbatim; never truncated,
        // so the "not a clearance / not displayed in game" wording stays.
        var hudLines = guidance.HudText.Split('。')
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .Select(s => s + "。")
            .ToArray();
        if (hudLines.Length == 0 || hudLines.Length > options.MaxHudLines)
            return Reject("HUD_LINES_EXCEED_LIMIT",
                "HUD 文本行数超过上限，拒绝截断安全提示，未生成叠加层。");

        var arrows = new List<TaxiRouteOverlayArrow>(nodes.Count - 1);
        for (var i = 0; i + 1 < nodes.Count; i++)
        {
            var dx = points[i + 1].EastMeters - points[i].EastMeters;
            var dy = points[i + 1].NorthMeters - points[i].NorthMeters;
            var length = Math.Sqrt(dx * dx + dy * dy);
            var arrowLength = Math.Min(options.ArrowLengthMeters, length);
            var tip = new AirportGroundPoint(
                points[i].EastMeters + dx / length * arrowLength,
                points[i].NorthMeters + dy / length * arrowLength);
            var segmentBearing = (Math.Atan2(dx, dy) * 180 / Math.PI + 360) % 360;
            arrows.Add(new TaxiRouteOverlayArrow(
                nodes[i].NodeId!.Trim(), nodes[i + 1].NodeId!.Trim(),
                points[i], tip, Math.Round(segmentBearing, 1), i + 1 == nextIndex));
        }

        var overlayNodes = nodes.Select((n, i) => new TaxiRouteOverlayNode(
            n.NodeId!.Trim(), points[i],
            string.IsNullOrWhiteSpace(n.TaxiwayName) ? null : n.TaxiwayName.Trim(),
            n.Stop, i == nextIndex)).ToArray();
        var holdMarkers = overlayNodes
            .Where(n => IsHold(n.Stop))
            .Select(n => new TaxiRouteOverlayHoldMarker(
                n.NodeId, n.Point, n.Stop, n.IsNextNode, HoldLabel(n.Stop)))
            .ToArray();

        return new TaxiRouteOverlay
        {
            Status = TaxiGuidanceStatus.Accepted,
            RoutePoints = points,
            Nodes = overlayNodes,
            Arrows = arrows,
            HoldMarkers = holdMarkers,
            HudLines = hudLines,
            NextNodeId = nextId,
            Deviation = guidance.Deviation
        };
    }

    private static bool IsHold(TaxiStop stop) =>
        stop is TaxiStop.HoldShort or TaxiStop.IlsHoldShort or TaxiStop.Runway;

    private static string HoldLabel(TaxiStop stop) => stop switch
    {
        TaxiStop.HoldShort => "等待点",
        TaxiStop.IlsHoldShort => "ILS等待点",
        TaxiStop.Runway => "跑道等待点",
        _ => "等待点"
    };

    private static TaxiRouteOverlay Reject(string code, string message) => new()
    {
        Status = TaxiGuidanceStatus.Rejected,
        Issues = [new AirportMapIssue(code, message)]
    };
}
