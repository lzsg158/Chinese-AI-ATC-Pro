using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// MOD-10 offline: R05.06 green arrow, R05.07 HUD text, R05.08 taxiway
/// name / turn / hold-short / deviation. Position evidence must be
/// whitelisted, fresh and airport-bound; stale or untrusted position
/// rejects guidance outright. Nothing is displayed in-game yet.
/// </summary>
public sealed class TaxiGuidanceEvaluator
{
    private readonly TaxiGuidanceOptions _options;
    public TaxiGuidanceEvaluator(TaxiGuidanceOptions? options = null)
    {
        _options = options ?? new TaxiGuidanceOptions();
        _options.Validate();
    }

    public TaxiGuidanceResult Evaluate(TaxiGuidanceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var issues = new List<AirportMapIssue>();
        var airport = request.AirportRecordId?.Trim();
        if (string.IsNullOrWhiteSpace(airport))
            issues.Add(new("AIRPORT_MISSING", "机场标识缺失，滑行引导未生成。"));
        if (request.EvaluationTimeUtc is not { } now || now == default
            || now.Offset != TimeSpan.Zero)
            issues.Add(new("TIME_INVALID", "评估时间缺失或非 UTC，滑行引导未生成。"));
        if (request.RouteSetComplete != true)
            issues.Add(new("SET_INCOMPLETE", "滑行路线集合未声明完整，拒绝引导。"));
        if (request.RouteNodes is not { Count: >= 2 })
            issues.Add(new("ROUTE_MISSING", "滑行路线节点不足，拒绝引导。"));
        var pos = request.Position;
        if (pos is null || string.IsNullOrWhiteSpace(pos.AircraftId)
            || !string.Equals(pos.AirportRecordId?.Trim(), airport, StringComparison.Ordinal)
            || pos.EastMm is null || pos.NorthMm is null
            || pos.HeadingDegrees is not { } heading
            || !double.IsFinite(heading) || heading < 0 || heading >= 360
            || !RunwayEvidenceSources.IsTrusted(pos.Source)
            || pos.ObservedAtUtc is not { } observed || observed.Offset != TimeSpan.Zero
            || (request.EvaluationTimeUtc is { } t
                && (observed > t || t - observed > _options.EvidenceMaxAge)))
            issues.Add(new("POSITION_UNTRUSTED",
                "位置数据缺失、过期或来源不可信，拒绝滑行引导，不猜位置。"));
        if (issues.Count > 0) return new() { Issues = issues };

        var nodes = new List<TaxiGuidanceNode>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var n in request.RouteNodes!)
        {
            if (n is null || string.IsNullOrWhiteSpace(n.NodeId)
                || n.EastMm is null || n.NorthMm is null
                || !Enum.IsDefined(n.Stop) || n.Stop == TaxiStop.Unknown
                || !ids.Add(n.NodeId.Trim()))
                return new()
                {
                    Issues = [new("ROUTE_NODE_INVALID",
                        "滑行路线节点非法或坐标缺失，拒绝引导，不编造坐标。")]
                };
            nodes.Add(n);
        }

        double px = pos!.EastMm!.Value / 1000.0, py = pos.NorthMm!.Value / 1000.0;
        // Nearest segment for deviation; next node = end of that segment.
        var bestDist = double.MaxValue;
        var nextIndex = 1;
        for (var i = 0; i + 1 < nodes.Count; i++)
        {
            var ax = nodes[i].EastMm!.Value / 1000.0;
            var ay = nodes[i].NorthMm!.Value / 1000.0;
            var bx = nodes[i + 1].EastMm!.Value / 1000.0;
            var by = nodes[i + 1].NorthMm!.Value / 1000.0;
            var dx = bx - ax; var dy = by - ay;
            var len2 = dx * dx + dy * dy;
            var s = len2 == 0 ? 0 : Math.Clamp(((px - ax) * dx + (py - ay) * dy) / len2, 0, 1);
            var cx = ax + s * dx; var cy = ay + s * dy;
            var d = Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
            if (d < bestDist) { bestDist = d; nextIndex = i + 1; }
        }
        var confirmed = new HashSet<string>(StringComparer.Ordinal);
        if (request.ConfirmedNodeIds is not null)
        {
            foreach (var id in request.ConfirmedNodeIds)
            {
                if (!string.IsNullOrWhiteSpace(id))
                    confirmed.Add(id.Trim());
            }
        }

        for (var i = 1; i < nextIndex; i++)
        {
            if (nodes[i].Stop is not (TaxiStop.HoldShort or TaxiStop.IlsHoldShort or TaxiStop.Runway))
                continue;
            if (confirmed.Contains(nodes[i].NodeId!.Trim()))
                continue;
            return new()
            {
                Issues = [new("HOLD_SHORT_UNCONFIRMED",
                    $"滑行路线将越过未确认的等待点 {nodes[i].NodeId}，拒绝跳过，必须确认当前路线。")]
            };
        }

        var next = nodes[nextIndex];
        var nx = next.EastMm!.Value / 1000.0 - px;
        var ny = next.NorthMm!.Value / 1000.0 - py;
        var distNext = Math.Sqrt(nx * nx + ny * ny);
        var bearing = (Math.Atan2(nx, ny) * 180 / Math.PI + 360) % 360;
        var rel = ((bearing - pos.HeadingDegrees!.Value + 540) % 360) - 180;
        var turn = Math.Abs(rel) <= 15 ? "直行"
            : rel > 0 ? $"右转约{Math.Round(rel)}度" : $"左转约{Math.Round(-rel)}度";
        var hold = next.Stop is TaxiStop.HoldShort or TaxiStop.IlsHoldShort or TaxiStop.Runway;
        var deviated = bestDist > _options.DeviationThresholdMeters;
        var name = string.IsNullOrWhiteSpace(next.TaxiwayName) ? "滑行道名未知" : next.TaxiwayName.Trim();
        var hud = $"{name}，{turn}，距下一节点{Math.Round(distNext)}米"
            + (hold ? "，前方等待点，未经许可不得穿越" : string.Empty)
            + (deviated ? $"，已偏离路线{Math.Round(bestDist)}米" : string.Empty)
            + "。引导不是滑行许可，游戏内显示未接。";
        return new()
        {
            Status = TaxiGuidanceStatus.Accepted,
            ArrowBearingDegrees = Math.Round(bearing, 1),
            DistanceToNextNodeMeters = Math.Round(distNext, 1),
            NextTaxiwayName = string.IsNullOrWhiteSpace(next.TaxiwayName) ? null : name,
            NextNodeId = next.NodeId!.Trim(),
            TurnInstruction = turn,
            HoldShortAhead = hold,
            Deviation = deviated ? TaxiDeviationState.Deviated : TaxiDeviationState.OnRoute,
            DeviationMeters = Math.Round(bestDist, 1),
            HudText = hud,
            ActuallyDisplayed = false
        };
    }
}
