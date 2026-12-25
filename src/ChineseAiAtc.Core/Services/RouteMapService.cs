using System.Globalization;
using System.Text;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// MOD-35 / R06.04、R16.01 offline route-map layer and progress state machine.
/// Plan line, actual track, ownship and verified progress are produced
/// separately. Progress matches waypoints strictly by plan version and
/// ordinal; a duplicated identifier later in the plan is never jumped to.
/// When the current position is unavailable the last progress is frozen and
/// marked unverified instead of being extrapolated.
/// </summary>
public sealed class RouteMapService
{
    private const double EarthRadiusMeters = 6371000d;

    private readonly object _gate = new();
    private readonly Dictionary<string, MapState> _states =
        new(StringComparer.OrdinalIgnoreCase);

    private sealed class MapState
    {
        public long PlanVersion { get; set; }
        public string PlanSignature { get; set; } = string.Empty;
        public int NextOrdinal { get; set; }
        public RouteMapProgressState State { get; set; } = RouteMapProgressState.Unknown;
        public int? FromOrdinal { get; set; }
        public int? ToOrdinal { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Builds one aircraft's map view. The caller supplies the confirmed active
    /// plan and the recorder snapshot; this service never reads simulator data,
    /// invents waypoint coordinates or interpolates a missing position.
    /// </summary>
    public RouteMapView Update(RouteMapRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.AircraftKey))
            throw new ArgumentException("Aircraft key is required.", nameof(request));
        if (!double.IsFinite(request.ArrivalRadiusMeters)
            || request.ArrivalRadiusMeters <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(request), "Arrival radius must be positive.");

        var key = request.AircraftKey.Trim();
        lock (_gate)
        {
            return BuildView(key, request);
        }
    }

    /// <summary>Drops cached progress for one aircraft, for example after it is removed.</summary>
    public bool RemoveAircraft(string aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey))
            return false;

        lock (_gate)
        {
            return _states.Remove(aircraftKey.Trim());
        }
    }

    /// <summary>Drops every aircraft's cached progress.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _states.Clear();
        }
    }

    private RouteMapView BuildView(string key, RouteMapRequest request)
    {
        var issues = new List<RouteMapIssue>();
        var plan = request.Plan;
        var planAvailable = plan is not null && plan.PreviewVersion > 0;
        var planVersion = planAvailable ? plan!.PreviewVersion : 0;
        var waypoints = BuildWaypoints(
            planAvailable ? plan!.Plan.Navlog : Array.Empty<SimBriefNavlogFix>());

        if (!planAvailable)
        {
            issues.Add(Issue(
                "PLAN_UNAVAILABLE",
                "无已确认并激活的飞行计划，不绘制计划线。",
                RouteMapIssueSeverity.Warning));
        }
        else if (plan!.Plan.Navlog.Count == 0)
        {
            issues.Add(Issue(
                "PLAN_NAVLOG_EMPTY",
                "活动飞行计划没有航路点数据，不绘制计划线。",
                RouteMapIssueSeverity.Warning));
        }

        var missingOrdinals = waypoints
            .Where(w => !w.HasCoordinates)
            .Select(w => w.Ordinal)
            .ToList();
        if (missingOrdinals.Count > 0)
        {
            issues.Add(Issue(
                "PLAN_WAYPOINT_COORDINATES_MISSING",
                $"计划航点缺少坐标：序号 {string.Join("、", missingOrdinals)}；不猜测或补造位置，缺口两侧不连线。",
                RouteMapIssueSeverity.Warning));
        }

        if (!_states.TryGetValue(key, out var state))
        {
            state = new MapState();
            _states[key] = state;
        }

        var signature = BuildSignature(waypoints);
        var planReset = state.PlanVersion != planVersion
            || state.PlanSignature != signature
            || (!planAvailable && state.NextOrdinal != 0);
        if (planReset)
        {
            if (planVersion > 0 && state.PlanVersion > 0 && state.PlanVersion != planVersion)
            {
                issues.Add(Issue(
                    "PLAN_VERSION_CHANGED",
                    $"计划版本由 {state.PlanVersion} 变为 {planVersion}，航段进度已重置；已飞实际轨迹保留。",
                    RouteMapIssueSeverity.Info));
            }
            else if (planVersion > 0 && state.PlanVersion == planVersion
                && state.PlanSignature != signature)
            {
                issues.Add(Issue(
                    "PLAN_CONTENT_CHANGED_WITHOUT_VERSION",
                    "计划内容已变化但版本号未变化；为避免误配航段，进度已重置。",
                    RouteMapIssueSeverity.Warning));
            }

            state.PlanVersion = planVersion;
            state.PlanSignature = signature;
            state.NextOrdinal = waypoints.Count > 0 ? 1 : 0;
            state.State = planVersion > 0 && waypoints.Count > 0
                ? RouteMapProgressState.NotStarted
                : RouteMapProgressState.Unknown;
            state.FromOrdinal = null;
            state.ToOrdinal = waypoints.Count > 0 ? 1 : null;
            state.Message = planVersion <= 0
                ? "无活动飞行计划。"
                : waypoints.Count == 0
                    ? "计划没有航路点。"
                    : "等待到达首个计划航点。";
        }

        var actualTrack = BuildTrackLines(key, request.Track);
        var (ownship, ownshipStale, positionFresh) = ResolveOwnship(
            request.Track, issues);

        if (!planAvailable || waypoints.Count == 0)
        {
            state.State = RouteMapProgressState.Unknown;
            state.Message = planAvailable ? "计划没有可用航路点。" : "无活动飞行计划。";
        }
        else if (!positionFresh)
        {
            if (state.State is RouteMapProgressState.NotStarted
                or RouteMapProgressState.InProgress)
            {
                state.Message = "位置失效或缺失，航段进度停更并保留上次已核实航段。";
            }
        }
        else
        {
            AdvanceProgress(key, state, waypoints, ownship!,
                request.ArrivalRadiusMeters, issues);
        }

        var verified = positionFresh
            && state.State is RouteMapProgressState.InProgress
                or RouteMapProgressState.Completed;
        var planLines = BuildWaypointLines(
            key + ":plan", waypoints, waypoints.Count);
        var progressLines = BuildWaypointLines(
            key + ":progress", waypoints, state.FromOrdinal ?? 0);

        return new RouteMapView
        {
            AircraftKey = key,
            PlanVersion = planVersion,
            PlanAvailable = planAvailable,
            Waypoints = waypoints,
            PlannedRoute = planLines,
            ActualTrack = actualTrack,
            VerifiedProgress = progressLines,
            Ownship = ownship,
            OwnshipStale = ownshipStale,
            TrackFreshness = request.Track?.Freshness ?? FlightTrackFreshness.Missing,
            Progress = new RouteMapProgress
            {
                PlanVersion = planVersion,
                State = state.State,
                FromOrdinal = state.FromOrdinal,
                ToOrdinal = state.ToOrdinal,
                Verified = verified,
                Message = state.Message
            },
            Issues = issues
        };
    }

    private static void AdvanceProgress(
        string key,
        MapState state,
        IReadOnlyList<RouteMapWaypoint> waypoints,
        RouteMapPoint position,
        double arrivalRadiusMeters,
        List<RouteMapIssue> issues)
    {
        // Re-try after a previous missing-coordinate stop without losing the
        // last confirmed ordinal.
        if (state.State == RouteMapProgressState.Unknown)
        {
            state.State = state.FromOrdinal is not null
                ? (state.NextOrdinal > waypoints.Count
                    ? RouteMapProgressState.Completed
                    : RouteMapProgressState.InProgress)
                : RouteMapProgressState.NotStarted;
        }

        if (state.State == RouteMapProgressState.Completed)
        {
            state.Message = "已按序号完成全部计划航点。";
            return;
        }

        if (state.NextOrdinal < 1 || state.NextOrdinal > waypoints.Count)
        {
            state.State = RouteMapProgressState.Completed;
            state.ToOrdinal = null;
            state.Message = "已按序号完成全部计划航点。";
            return;
        }

        var next = waypoints[state.NextOrdinal - 1];
        if (!next.HasCoordinates)
        {
            state.State = RouteMapProgressState.Unknown;
            state.ToOrdinal = next.Ordinal;
            state.Message =
                $"第 {next.Ordinal} 航点缺少坐标，进度不明，不跳到后续同名航点。";
            issues.Add(Issue(
                "WAYPOINT_COORDINATES_MISSING",
                $"第 {next.Ordinal} 航点缺少坐标，无法核实到达；进度停在已核实位置。",
                RouteMapIssueSeverity.Warning));
            return;
        }

        var distance = DistanceMeters(
            position.LatitudeDegrees, position.LongitudeDegrees,
            next.LatitudeDegrees!.Value, next.LongitudeDegrees!.Value);
        if (distance <= arrivalRadiusMeters)
        {
            state.FromOrdinal = next.Ordinal;
            state.NextOrdinal = next.Ordinal + 1;
            if (state.NextOrdinal > waypoints.Count)
            {
                state.State = RouteMapProgressState.Completed;
                state.ToOrdinal = null;
                state.Message =
                    $"已按序号核实到达第 {next.Ordinal} 航点（计划终点）。";
            }
            else
            {
                state.State = RouteMapProgressState.InProgress;
                state.ToOrdinal = state.NextOrdinal;
                state.Message =
                    $"已按序号核实到达第 {next.Ordinal} 航点，下一航点第 {state.NextOrdinal}。";
            }

            return;
        }

        state.State = state.FromOrdinal is null
            ? RouteMapProgressState.NotStarted
            : RouteMapProgressState.InProgress;
        state.ToOrdinal = next.Ordinal;
        state.Message = state.FromOrdinal is null
            ? $"位置有效，尚未到达首个计划航点（第 {next.Ordinal}）。"
            : $"位置有效，第 {state.FromOrdinal} 航点已核实，尚未到达第 {state.NextOrdinal} 航点。";

        if (next.Identifier.Length == 0)
            return;

        for (var i = state.NextOrdinal; i < waypoints.Count; i++)
        {
            var later = waypoints[i];
            if (!later.HasCoordinates
                || !string.Equals(later.Identifier, next.Identifier,
                    StringComparison.Ordinal))
                continue;

            var laterDistance = DistanceMeters(
                position.LatitudeDegrees, position.LongitudeDegrees,
                later.LatitudeDegrees!.Value, later.LongitudeDegrees!.Value);
            if (laterDistance <= arrivalRadiusMeters)
            {
                issues.Add(Issue(
                    "DUPLICATE_WAYPOINT_NOT_SKIPPED",
                    $"第 {later.Ordinal} 航点与下一航点同名（{next.Identifier}），已靠近后续同名航点但按序号仍等待第 {next.Ordinal} 航点，未跳转。",
                    RouteMapIssueSeverity.Warning));
                break;
            }
        }
    }

    private static (RouteMapPoint? Point, bool Stale, bool FreshUsable)
        ResolveOwnship(FlightTrackSnapshot? snapshot, List<RouteMapIssue> issues)
    {
        if (snapshot is null)
            return (null, false, false);

        var current = snapshot.CurrentSample;
        if (snapshot.Freshness == FlightTrackFreshness.Fresh
            && current is not null
            && TryMapPoint(current, out var currentPoint))
        {
            return (currentPoint, false, true);
        }

        if (snapshot.LatestSample is { } latest
            && TryMapPoint(latest, out var latestPoint))
        {
            if (snapshot.Freshness == FlightTrackFreshness.Stale)
            {
                issues.Add(Issue(
                    "POSITION_STALE",
                    "位置已过期，仅显示最后位置并停止进度推进。",
                    RouteMapIssueSeverity.Warning));
            }
            else
            {
                issues.Add(Issue(
                    "POSITION_UNAVAILABLE",
                    "当前没有可用的自机位置，仅显示最后位置并停止进度推进。",
                    RouteMapIssueSeverity.Warning));
            }

            return (latestPoint, true, false);
        }

        if (snapshot.Freshness == FlightTrackFreshness.Fresh)
        {
            issues.Add(Issue(
                "POSITION_UNAVAILABLE",
                snapshot.CurrentSample is null
                    ? "轨迹标记为新鲜但没有当前样本，进度不会推进。"
                    : "当前样本缺少有效经纬度，进度不会推进。",
                RouteMapIssueSeverity.Warning));
        }
        else if (snapshot.Freshness == FlightTrackFreshness.Stale)
        {
            issues.Add(Issue(
                "POSITION_STALE",
                "轨迹已过期且没有最后位置可用，进度不会推进。",
                RouteMapIssueSeverity.Warning));
        }

        return (null, false, false);
    }

    private static bool TryMapPoint(FlightParameterSample sample, out RouteMapPoint point)
    {
        point = new RouteMapPoint();
        if (sample.Latitude is not double latitude
            || sample.Longitude is not double longitude
            || !ValidCoordinate(latitude, longitude))
            return false;

        point = new RouteMapPoint
        {
            LatitudeDegrees = latitude,
            LongitudeDegrees = longitude,
            TimestampUtc = sample.TimestampUtc,
            AltitudeFeet = sample.AltitudeFeet
        };
        return true;
    }

    private static IReadOnlyList<RouteMapWaypoint> BuildWaypoints(
        IReadOnlyList<SimBriefNavlogFix> fixes)
    {
        var result = new List<RouteMapWaypoint>(fixes.Count);
        for (var i = 0; i < fixes.Count; i++)
        {
            var fix = fixes[i];
            var hasCoordinates = fix.LatitudeDegrees is double latitude
                && fix.LongitudeDegrees is double longitude
                && ValidCoordinate(latitude, longitude);
            result.Add(new RouteMapWaypoint
            {
                Ordinal = i + 1,
                Identifier = (fix.Identifier ?? string.Empty).Trim(),
                LatitudeDegrees = hasCoordinates ? fix.LatitudeDegrees : null,
                LongitudeDegrees = hasCoordinates ? fix.LongitudeDegrees : null
            });
        }

        return result;
    }

    private static IReadOnlyList<RouteMapLine> BuildTrackLines(
        string aircraftKey, FlightTrackSnapshot? snapshot)
    {
        if (snapshot is null)
            return Array.Empty<RouteMapLine>();

        IEnumerable<IReadOnlyList<FlightTrackPoint>> segments =
            snapshot.Segments.Count > 0
                ? snapshot.Segments
                : snapshot.Points.Count > 0
                    ? new IReadOnlyList<FlightTrackPoint>[] { snapshot.Points }
                    : Array.Empty<IReadOnlyList<FlightTrackPoint>>();

        var lines = new List<RouteMapLine>();
        var segmentIndex = 0;
        foreach (var segment in segments)
        {
            segmentIndex++;
            var points = new List<RouteMapPoint>();
            foreach (var point in segment)
            {
                if (!ValidCoordinate(point.Latitude, point.Longitude))
                {
                    FlushSegments(lines, points, aircraftKey, segmentIndex);
                    continue;
                }

                points.Add(new RouteMapPoint
                {
                    LatitudeDegrees = point.Latitude,
                    LongitudeDegrees = point.Longitude,
                    TimestampUtc = point.TimestampUtc,
                    AltitudeFeet = point.AltitudeFeet
                });
            }

            FlushSegments(lines, points, aircraftKey, segmentIndex);
        }

        return lines;
    }

    private static void FlushSegments(
        List<RouteMapLine> lines,
        List<RouteMapPoint> points,
        string aircraftKey,
        int segmentIndex)
    {
        if (points.Count >= 2)
        {
            lines.Add(new RouteMapLine
            {
                Id = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{aircraftKey}:track:{segmentIndex}:{lines.Count + 1}"),
                Points = points.ToArray()
            });
        }

        points.Clear();
    }

    private static IReadOnlyList<RouteMapLine> BuildWaypointLines(
        string idPrefix,
        IReadOnlyList<RouteMapWaypoint> waypoints,
        int upToOrdinal)
    {
        var lines = new List<RouteMapLine>();
        var points = new List<RouteMapPoint>();
        foreach (var waypoint in waypoints)
        {
            if (upToOrdinal <= 0 || waypoint.Ordinal > upToOrdinal)
                break;

            if (!waypoint.HasCoordinates)
            {
                FlushWaypointLine(lines, points, idPrefix);
                continue;
            }

            points.Add(new RouteMapPoint
            {
                LatitudeDegrees = waypoint.LatitudeDegrees!.Value,
                LongitudeDegrees = waypoint.LongitudeDegrees!.Value
            });
        }

        FlushWaypointLine(lines, points, idPrefix);
        return lines;
    }

    private static void FlushWaypointLine(
        List<RouteMapLine> lines, List<RouteMapPoint> points, string idPrefix)
    {
        if (points.Count >= 2)
        {
            lines.Add(new RouteMapLine
            {
                Id = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{idPrefix}:{lines.Count + 1}"),
                Points = points.ToArray()
            });
        }

        points.Clear();
    }

    private static string BuildSignature(IReadOnlyList<RouteMapWaypoint> waypoints)
    {
        var builder = new StringBuilder();
        foreach (var waypoint in waypoints)
        {
            builder.Append(waypoint.Ordinal).Append(':')
                .Append(waypoint.Identifier.Length).Append(':')
                .Append(waypoint.Identifier).Append(':')
                .Append(waypoint.LatitudeDegrees?.ToString("R", CultureInfo.InvariantCulture))
                .Append(':')
                .Append(waypoint.LongitudeDegrees?.ToString("R", CultureInfo.InvariantCulture))
                .Append('|');
        }

        return builder.ToString();
    }

    private static RouteMapIssue Issue(
        string code,
        string message,
        RouteMapIssueSeverity severity = RouteMapIssueSeverity.Warning) =>
        new() { Code = code, Message = message, Severity = severity };

    private static bool ValidCoordinate(double latitude, double longitude) =>
        double.IsFinite(latitude) && double.IsFinite(longitude)
        && latitude is >= -90 and <= 90
        && longitude is >= -180 and <= 180;

    private static double DistanceMeters(
        double latitude1, double longitude1,
        double latitude2, double longitude2)
    {
        var latitudeDelta = ToRadians(latitude2 - latitude1);
        var longitudeDelta = ToRadians(longitude2 - longitude1);
        var a = Math.Pow(Math.Sin(latitudeDelta / 2), 2)
            + Math.Cos(ToRadians(latitude1)) * Math.Cos(ToRadians(latitude2))
            * Math.Pow(Math.Sin(longitudeDelta / 2), 2);
        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180d;
}
