using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 指令监视器：用本地确定性规则把“飞机实际状态”与“最近发布的 ATC 指令”对比，
/// 只在发现偏差时提示（高度/航向/速度偏差、转频未完成、等待点、落地许可、五边、
/// 10,000 ft 限速、交通接近）。不自带事件总线也不调用 LLM，由调用方驱动
/// UpdateInstruction / Evaluate。移植自 OpenFrequency core/atc_monitor.py（MIT）。
/// </summary>
public sealed class AtcInstructionMonitor
{
    public const double CheckIntervalSeconds = 8;
    public const double GlobalCooldownSeconds = 35;
    public const double IssueCooldownSeconds = 120;
    public const double LlmTimeoutCooldownSeconds = 20;
    public const double RecheckAfterInstructionSeconds = 12;
    public const double RadarContactIntervalSeconds = 600;

    private static readonly Regex AltitudeRegex = new(
        @"(?:maintain|climb(?: and maintain)?|descend(?: and maintain)?|altitude)\s+(?:flight level\s*)?(\d{2,5})",
        RegexOptions.Compiled);
    private static readonly Regex FlightLevelRegex = new(@"\bfl\s?(\d{2,3})\b", RegexOptions.Compiled);
    private static readonly Regex HeadingRegex = new(@"(?:heading|turn (?:left|right) heading|fly heading)\s+(\d{2,3})", RegexOptions.Compiled);
    private static readonly Regex SpeedRegex = new(@"(?:speed|maintain speed|reduce speed to|increase speed to)\s+(\d{2,3})", RegexOptions.Compiled);
    private static readonly Regex HoldShortRegex = new(@"hold short(?: of)?(?: runway)?\s*([0-9]{1,2}[lrc]?)?", RegexOptions.Compiled);
    private static readonly Regex FrequencyRegex = new(@"\b(1[1-3][0-9]\.\d{2,3})\b", RegexOptions.Compiled);

    private static readonly string[] RadarRoles = { "Approach", "Departure", "Center", "Radar", "TRACON" };
    private static readonly string[] AdvisoryRoles = { "Tower", "Approach", "Departure", "Center", "Radar" };

    private AtcInstructionState _instructions = new();
    private DateTimeOffset _lastCheck = DateTimeOffset.MinValue;
    private DateTimeOffset _lastIssueRaised = DateTimeOffset.MinValue;
    private readonly Dictionary<string, DateTimeOffset> _issueLastSeen = new();
    private readonly Dictionary<string, int> _issueRepeatCount = new();
    private double? _radarContactGivenFrequency;
    private double? _lastKnownFrequency;

    public AtcInstructionState Instructions => _instructions;

    /// <summary>记录一条刚发布的 ATC 指令；相同状态保留，空字段不覆盖旧值。</summary>
    public void UpdateInstruction(string? text, DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var lower = text.ToLowerInvariant();
        var altitude = ParseAltitude(lower);
        var heading = ParseHeading(lower);
        var speed = ParseSpeed(lower);
        var holdShort = ParseHoldShort(lower);
        var frequency = ParseFrequency(lower);

        _issueRepeatCount.Clear();

        var next = _instructions with
        {
            AltitudeFeet = altitude ?? _instructions.AltitudeFeet,
            HeadingDegrees = heading ?? _instructions.HeadingDegrees,
            SpeedKnots = speed ?? _instructions.SpeedKnots,
            HoldShortRunway = holdShort ?? _instructions.HoldShortRunway,
            TakeoffCleared = _instructions.TakeoffCleared || lower.Contains("cleared for takeoff", StringComparison.Ordinal),
            LandingCleared = _instructions.LandingCleared
                || lower.Contains("cleared to land", StringComparison.Ordinal)
                || lower.Contains("cleared for landing", StringComparison.Ordinal)
                || lower.Contains("cleared touch-and-go", StringComparison.Ordinal)
                || lower.Contains("cleared for touch", StringComparison.Ordinal),
            HandoffFrequencyMHz = frequency ?? _instructions.HandoffFrequencyMHz,
            UpdatedAtUtc = nowUtc,
            Text = text.Trim()
        };

        if (lower.Contains("hold short", StringComparison.Ordinal))
        {
            next = next with
            {
                HoldShortRunway = holdShort ?? "runway",
                TakeoffCleared = false
            };
        }

        _instructions = next;

        if (lower.Contains("radar contact", StringComparison.Ordinal))
        {
            _radarContactGivenFrequency = frequency ?? _lastKnownFrequency;
        }
    }

    /// <summary>评估一次遥测；返回本时刻应提示的偏差，未到时/冷却中返回 null。</summary>
    public AtcMonitorIssue? Evaluate(
        AtcMonitorTelemetry aircraft,
        string role,
        DateTimeOffset nowUtc,
        bool isVfr = false,
        IReadOnlyList<AtcTrafficTarget>? traffic = null)
    {
        if ((nowUtc - _lastCheck).TotalSeconds < CheckIntervalSeconds)
        {
            return null;
        }

        _lastCheck = nowUtc;

        var issue = DetectIssue(aircraft, role ?? string.Empty, nowUtc, isVfr, traffic);
        if (issue is null)
        {
            return null;
        }

        if (_issueLastSeen.TryGetValue(issue.Type, out var lastSeen) &&
            (nowUtc - lastSeen).TotalSeconds < IssueCooldownSeconds)
        {
            return null;
        }

        if (_issueRepeatCount.TryGetValue(issue.Type, out var count) && count >= MaxRepeats(issue.Type))
        {
            return null;
        }

        if (issue.Type != AtcMonitorIssueTypes.TrafficProximityConflict &&
            (nowUtc - _lastIssueRaised).TotalSeconds < LlmTimeoutCooldownSeconds)
        {
            return null;
        }

        _issueLastSeen[issue.Type] = nowUtc;
        _issueRepeatCount[issue.Type] = count + 1;
        _lastIssueRaised = nowUtc;
        return issue;
    }

    public static double? ParseAltitude(string text)
    {
        var lower = (text ?? string.Empty).ToLowerInvariant();
        var match = AltitudeRegex.Match(lower);
        if (!match.Success)
        {
            var fl = FlightLevelRegex.Match(lower);
            return fl.Success ? double.Parse(fl.Groups[1].Value) * 100 : null;
        }

        var value = double.Parse(match.Groups[1].Value);
        return value < 600 ? value * 100 : value;
    }

    public static double? ParseHeading(string text)
    {
        var match = HeadingRegex.Match((text ?? string.Empty).ToLowerInvariant());
        return match.Success ? double.Parse(match.Groups[1].Value) % 360 : null;
    }

    public static double? ParseSpeed(string text)
    {
        var match = SpeedRegex.Match((text ?? string.Empty).ToLowerInvariant());
        return match.Success ? double.Parse(match.Groups[1].Value) : null;
    }

    public static string? ParseHoldShort(string text)
    {
        var match = HoldShortRegex.Match((text ?? string.Empty).ToLowerInvariant());
        if (!match.Success)
        {
            return null;
        }

        return match.Groups[1].Success && match.Groups[1].Value.Length > 0
            ? match.Groups[1].Value.ToUpperInvariant()
            : "runway";
    }

    public static double? ParseFrequency(string text)
    {
        var match = FrequencyRegex.Match((text ?? string.Empty).ToLowerInvariant());
        return match.Success ? double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    public static IReadOnlyList<string> ParseTaxiRoute(string? text)
    {
        var value = text ?? string.Empty;
        if (!value.ToLowerInvariant().Contains("taxi", StringComparison.Ordinal))
        {
            return Array.Empty<string>();
        }

        var route = new List<string>();
        foreach (var token in Regex.Split(value, @"[, ]+"))
        {
            var clean = token.Trim().Trim('.').ToUpperInvariant();
            if (Regex.IsMatch(clean, "^[A-Z][0-9]{0,2}$"))
            {
                route.Add(clean);
                if (route.Count >= 12)
                {
                    break;
                }
            }
        }

        return route;
    }

    private AtcMonitorIssue? DetectIssue(
        AtcMonitorTelemetry aircraft,
        string role,
        DateTimeOffset nowUtc,
        bool isVfr,
        IReadOnlyList<AtcTrafficTarget>? traffic)
    {
        if ((nowUtc - _instructions.UpdatedAtUtc).TotalSeconds < RecheckAfterInstructionSeconds)
        {
            return null;
        }

        var currentFrequency = RoundFrequency(aircraft.Com1FrequencyMHz);
        if (currentFrequency is double current && current != _lastKnownFrequency)
        {
            _lastKnownFrequency = current;
            if (current != _radarContactGivenFrequency)
            {
                _radarContactGivenFrequency = null;
            }
        }

        var onGround = aircraft.IsOnGround;
        var altitude = aircraft.AltitudeFeet;
        var airspeed = aircraft.IndicatedAirspeedKnots;
        var heading = aircraft.HeadingDegrees;
        var verticalSpeed = aircraft.VerticalSpeedFpm;

        // 初始雷达接触：机在空中、刚调频且本频率尚未给过雷达接触
        if (!onGround && airspeed > 60 && currentFrequency is double freq &&
            _radarContactGivenFrequency != freq &&
            (nowUtc - _instructions.UpdatedAtUtc).TotalSeconds > 30 &&
            (_issueLastSeen.TryGetValue(AtcMonitorIssueTypes.RadarContactInitial, out var radarSeen)
                ? (nowUtc - radarSeen).TotalSeconds > RadarContactIntervalSeconds
                : true) &&
            RadarRoles.Any(r => role.Contains(r, StringComparison.OrdinalIgnoreCase)))
        {
            return Issue(AtcMonitorIssueTypes.RadarContactInitial, role,
                $"aircraft just tuned {freq:0.000}, no radar contact given yet on this frequency");
        }

        if (!isVfr)
        {
            if (_instructions.AltitudeFeet is double assignedAltitude && !onGround)
            {
                var deviation = altitude - assignedAltitude;
                var movingAway = (deviation > 400 && verticalSpeed > 300) || (deviation < -400 && verticalSpeed < -300);
                if (Math.Abs(deviation) > 700 || movingAway)
                {
                    return Issue(AtcMonitorIssueTypes.AltitudeDeviation, role,
                        $"assigned {assignedAltitude:0} ft, actual {altitude:0} ft");
                }
            }

            if (_instructions.HeadingDegrees is double assignedHeading && !onGround && airspeed > 80)
            {
                var delta = Math.Abs((heading - assignedHeading + 540) % 360 - 180);
                if (delta > 30)
                {
                    return Issue(AtcMonitorIssueTypes.HeadingDeviation, role,
                        $"assigned heading {assignedHeading:000}, actual {heading:000}, deviation {delta:0} degrees");
                }
            }

            if (_instructions.SpeedKnots is double assignedSpeed && !onGround && airspeed > 60 &&
                Math.Abs(airspeed - assignedSpeed) > 35)
            {
                return Issue(AtcMonitorIssueTypes.SpeedDeviation, role,
                    $"assigned {assignedSpeed:0} kt, actual {airspeed:0} kt");
            }
        }
        else if (role.Contains("Tower", StringComparison.OrdinalIgnoreCase) && !onGround)
        {
            var patternIssue = DetectVfrPatternIssue(aircraft, role);
            if (patternIssue is not null)
            {
                return patternIssue;
            }
        }

        if (!onGround && altitude < 10000 && airspeed > 255 && !role.Contains("Center", StringComparison.OrdinalIgnoreCase))
        {
            return Issue(AtcMonitorIssueTypes.Below10000Speed, role,
                $"below 10000 ft at {airspeed:0} kt");
        }

        if (_instructions.HandoffFrequencyMHz is double handoff &&
            currentFrequency is double currentFreq &&
            Math.Abs(currentFreq - handoff) >= 0.01 &&
            (nowUtc - _instructions.UpdatedAtUtc).TotalSeconds > 45)
        {
            if (onGround && airspeed < 5)
            {
                _instructions = _instructions with { HandoffFrequencyMHz = null };
            }
            else
            {
                return Issue(AtcMonitorIssueTypes.HandoffNotCompleted, role,
                    $"instructed contact {handoff:0.000}, current COM1 {currentFreq:0.000}");
            }
        }

        if (onGround && role.Contains("Ground", StringComparison.OrdinalIgnoreCase) &&
            _instructions.HoldShortRunway is not null && !_instructions.TakeoffCleared && airspeed > 35)
        {
            return Issue(AtcMonitorIssueTypes.HoldShortPossibleViolation, role,
                $"hold short {_instructions.HoldShortRunway} but aircraft accelerating");
        }

        if (!onGround && altitude < 800 && role.Contains("Tower", StringComparison.OrdinalIgnoreCase) &&
            !_instructions.LandingCleared && verticalSpeed < -150)
        {
            return Issue(AtcMonitorIssueTypes.LandingClearanceMissing, role,
                "short final below 800 ft without tracked landing clearance");
        }

        return DetectTrafficConflict(aircraft, currentFrequency, role, nowUtc, traffic);
    }

    private AtcMonitorIssue? DetectVfrPatternIssue(AtcMonitorTelemetry aircraft, string role)
    {
        var altitude = aircraft.AltitudeFeet;
        var verticalSpeed = aircraft.VerticalSpeedFpm;
        var airspeed = aircraft.IndicatedAirspeedKnots;

        if (_instructions.TakeoffCleared && altitude > 3000 && verticalSpeed > 300)
        {
            return Issue(AtcMonitorIssueTypes.VfrPatternHighDeparture, role,
                $"aircraft climbing through {altitude:0} ft after takeoff clearance with make-traffic instruction — possible departure vs. pattern confusion");
        }

        if (!_instructions.LandingCleared && altitude < 1200 && verticalSpeed < -200 && airspeed > 60)
        {
            return Issue(AtcMonitorIssueTypes.VfrBaseFinalNoClearance, role,
                $"aircraft descending through {altitude:0} ft at {verticalSpeed:0} fpm, appears on base/final, no landing clearance issued");
        }

        return null;
    }

    private AtcMonitorIssue? DetectTrafficConflict(
        AtcMonitorTelemetry aircraft,
        double? currentFrequency,
        string role,
        DateTimeOffset nowUtc,
        IReadOnlyList<AtcTrafficTarget>? traffic)
    {
        if (aircraft.IsOnGround || traffic is null || traffic.Count == 0)
        {
            return null;
        }

        if (!AdvisoryRoles.Any(r => role.Contains(r, StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        foreach (var target in traffic)
        {
            if (Math.Abs(target.AltitudeFeet - aircraft.AltitudeFeet) > 1000)
            {
                continue;
            }

            var distanceNm = HaversineNm(aircraft.Latitude, aircraft.Longitude, target.Latitude, target.Longitude);
            if (distanceNm >= 5.0)
            {
                continue;
            }

            var key = "traffic_conflict_" + Shorten(target.Callsign, 8);
            if (_issueLastSeen.TryGetValue(key, out var seen) && (nowUtc - seen).TotalSeconds <= IssueCooldownSeconds)
            {
                continue;
            }

            _issueLastSeen[key] = nowUtc;
            return Issue(AtcMonitorIssueTypes.TrafficProximityConflict, role,
                $"{target.Callsign} is {distanceNm:0.0} NM away at {target.AltitudeFeet:0} ft (own altitude {aircraft.AltitudeFeet:0} ft)");
        }

        return null;
    }

    private AtcMonitorIssue Issue(string type, string role, string detail) => new()
    {
        Type = type,
        Role = role,
        Detail = detail,
        InstructionText = _instructions.Text
    };

    private static int MaxRepeats(string issueType) => issueType switch
    {
        AtcMonitorIssueTypes.HandoffNotCompleted => 2,
        AtcMonitorIssueTypes.RadarContactInitial => 1,
        AtcMonitorIssueTypes.VfrBaseFinalNoClearance => 2,
        AtcMonitorIssueTypes.VfrPatternHighDeparture => 1,
        AtcMonitorIssueTypes.TrafficProximityConflict => 3,
        _ => 8
    };

    private static double? RoundFrequency(double? value) => value is double v ? Math.Round(v, 3) : null;

    private static string Shorten(string value, int length) =>
        string.IsNullOrEmpty(value) ? "traffic" : value.Length <= length ? value : value[..length];

    private static double HaversineNm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusNm = 3440.065;
        var phi1 = DegreesToRadians(lat1);
        var phi2 = DegreesToRadians(lat2);
        var dPhi = DegreesToRadians(lat2 - lat1);
        var dLambda = DegreesToRadians(lon2 - lon1);
        var a = Math.Sin(dPhi / 2) * Math.Sin(dPhi / 2) +
                Math.Cos(phi1) * Math.Cos(phi2) * Math.Sin(dLambda / 2) * Math.Sin(dLambda / 2);
        return earthRadiusNm * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180.0;
}
