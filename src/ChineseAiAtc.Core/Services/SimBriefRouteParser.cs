using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// MOD-12 / R06.03 offline route token syntax parsing. This parser structures
/// waypoint/coordinate/airway/direct/restriction tokens and checks SID/STAR
/// name syntax only. It never claims navigation identity or procedure validity:
/// trusted navigation data is not connected, so NavigationValidated stays false.
/// Unrecognized tokens are retained as elements and reported, never silently
/// dropped or guessed into a fix.
/// </summary>
public sealed class SimBriefRouteParser
{
    private const int MaxTokens = 512;
    private const int MaxTokenLength = 64;

    public SimBriefRouteParseResult Parse(IReadOnlyList<string>? routeTokens,
        string? sid = null, string? star = null)
    {
        var issues = new List<SimBriefPlanIssue>();
        var elements = new List<SimBriefRouteElement>();
        var legs = new List<SimBriefRouteLeg>();
        var sidReference = ParseProcedure(sid, SimBriefProcedureKind.Sid, issues);
        var starReference = ParseProcedure(star, SimBriefProcedureKind.Star, issues);

        if (routeTokens is null || routeTokens.Count == 0)
        {
            issues.Add(new("ROUTE_EMPTY",
                "航路为空，无法形成结构化航路；已保留原字段。"));
            return Build(issues, elements, legs, sidReference, starReference);
        }
        if (routeTokens.Count > MaxTokens)
        {
            issues.Add(new("ROUTE_TOO_MANY_TOKENS",
                $"航路 token 数量超过 {MaxTokens} 项，无法作为可靠航路解析。"));
        }

        SimBriefRoutePoint? lastPoint = null;
        string? pendingConnector = null;
        SimBriefRouteRestriction? pendingRestriction = null;
        var pointCount = 0;

        for (var index = 0; index < routeTokens.Count; index++)
        {
            var raw = routeTokens[index]?.Trim() ?? string.Empty;
            if (!IsAllowedToken(raw))
            {
                issues.Add(new("ROUTE_TOKEN_INVALID",
                    $"航路第 {index + 1} 项缺失、过长或含非法字符，已保留原位置，不猜测。"));
                elements.Add(new()
                {
                    Index = index, RawToken = raw, Kind = SimBriefRouteElementKind.Unknown,
                    IsRecognized = false
                });
                if (pendingRestriction is not null)
                    issues.Add(new("ROUTE_RESTRICTION_NO_LEG",
                        $"航路第 {index + 1} 项前的速度/高度限制没有可用航段，未猜测归属。"));
                lastPoint = null;
                pendingConnector = null;
                pendingRestriction = null;
                continue;
            }

            var classified = Classify(raw);
            switch (classified.Kind)
            {
                case SimBriefRouteElementKind.Waypoint:
                case SimBriefRouteElementKind.Coordinate:
                    pointCount++;
                    elements.Add(new()
                    {
                        Index = index, RawToken = raw, Kind = classified.Kind,
                        Point = classified.Point, IsRecognized = true
                    });
                    if (classified.Point is not null)
                    {
                        if (lastPoint is not null)
                        {
                            var airway = pendingConnector is null or "DCT"
                                ? null
                                : pendingConnector;
                            legs.Add(new()
                            {
                                From = lastPoint,
                                To = classified.Point,
                                Airway = airway,
                                IsDirect = airway is null,
                                Restriction = pendingRestriction
                            });
                        }
                        else if (pendingRestriction is not null)
                        {
                            issues.Add(new("ROUTE_RESTRICTION_NO_LEG",
                                $"航路第 {index + 1} 项“{raw}”前的速度/高度限制没有可用航段，未猜测归属。"));
                        }
                    }
                    lastPoint = classified.Point;
                    pendingConnector = null;
                    pendingRestriction = null;
                    break;

                case SimBriefRouteElementKind.Airway:
                    elements.Add(new()
                    {
                        Index = index, RawToken = raw, Kind = classified.Kind,
                        Airway = raw, IsRecognized = true
                    });
                    if (pendingConnector is not null)
                    {
                        issues.Add(new("ROUTE_MULTIPLE_CONNECTORS",
                            $"航路第 {index + 1} 项“{raw}”前已有连接符，不能形成唯一航段。"));
                    }
                    pendingConnector = raw;
                    break;

                case SimBriefRouteElementKind.Direct:
                    elements.Add(new()
                    {
                        Index = index, RawToken = raw, Kind = classified.Kind,
                        IsRecognized = true
                    });
                    if (pendingConnector is not null)
                    {
                        issues.Add(new("ROUTE_MULTIPLE_CONNECTORS",
                            $"航路第 {index + 1} 项“{raw}”前已有连接符，不能形成唯一航段。"));
                    }
                    pendingConnector = "DCT";
                    break;

                case SimBriefRouteElementKind.Restriction:
                    elements.Add(new()
                    {
                        Index = index, RawToken = raw, Kind = classified.Kind,
                        Restriction = classified.Restriction, IsRecognized = true
                    });
                    if (pendingRestriction is not null)
                    {
                        issues.Add(new("ROUTE_MULTIPLE_RESTRICTIONS",
                            $"航路第 {index + 1} 项“{raw}”前已有高度/速度限制，不合并猜测。"));
                    }
                    pendingRestriction = classified.Restriction;
                    break;

                case SimBriefRouteElementKind.Procedure:
                    elements.Add(new()
                    {
                        Index = index, RawToken = raw, Kind = classified.Kind,
                        IsRecognized = true
                    });
                    // A procedure boundary may terminate a route connector (for
                    // example "… A461 STAR5A"). It is not turned into a fix, and
                    // no direct leg is invented across an opaque procedure.
                    if (pendingRestriction is not null)
                        issues.Add(new("ROUTE_RESTRICTION_NO_LEG",
                            $"航路第 {index + 1} 项程序“{raw}”前的速度/高度限制没有可用航段，未猜测归属。"));
                    lastPoint = null;
                    pendingConnector = null;
                    pendingRestriction = null;
                    break;

                default:
                    elements.Add(new()
                    {
                        Index = index, RawToken = raw, Kind = SimBriefRouteElementKind.Unknown,
                        IsRecognized = false
                    });
                    issues.Add(new("ROUTE_TOKEN_UNRECOGNIZED",
                        $"航路第 {index + 1} 项“{raw}”无法识别为航点、坐标、航路、直飞、限制或程序，已保留原文，不猜测。"));
                    // Do not draw a leg across an unrecognized element.
                    if (pendingRestriction is not null)
                        issues.Add(new("ROUTE_RESTRICTION_NO_LEG",
                            $"航路第 {index + 1} 项“{raw}”前的速度/高度限制没有可用航段，未猜测归属。"));
                    lastPoint = null;
                    pendingConnector = null;
                    pendingRestriction = null;
                    break;
            }
        }

        if (pointCount == 0)
        {
            issues.Add(new("ROUTE_NO_POINT",
                "航路未解析出任何航点或坐标，不能作为结构化航路使用。"));
        }
        if (pendingConnector is not null and not "DCT")
        {
            issues.Add(new("ROUTE_TRAILING_AIRWAY",
                $"航路末尾的“{pendingConnector}”没有终止航点，未补造航点。"));
        }
        if (pendingRestriction is not null)
        {
            issues.Add(new("ROUTE_TRAILING_RESTRICTION",
                "航路末尾存在未绑定航段的速度/高度限制，未猜测归属。"));
        }

        return Build(issues, elements, legs, sidReference, starReference);
    }

    private static SimBriefRouteParseResult Build(List<SimBriefPlanIssue> issues,
        List<SimBriefRouteElement> elements, List<SimBriefRouteLeg> legs,
        SimBriefProcedureReference sid, SimBriefProcedureReference star) => new()
    {
        IsSyntaxValid = issues.Count == 0 && elements.Count > 0,
        NavigationValidated = false,
        Elements = elements,
        Legs = legs,
        Issues = issues,
        Sid = sid,
        Star = star
    };

    private static SimBriefProcedureReference ParseProcedure(string? value,
        SimBriefProcedureKind kind, List<SimBriefPlanIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(value))
            return new() { Kind = kind, IsProvided = false, IsSyntaxValid = false };
        var name = value.Trim();
        var valid = name.Length is >= 2 and <= 12
            && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
        if (!valid)
        {
            issues.Add(new(kind == SimBriefProcedureKind.Sid
                    ? "SID_SYNTAX_INVALID" : "STAR_SYNTAX_INVALID",
                $"{kind} 名称“{name}”语法非法，已保留原文，不猜测程序。"));
        }
        return new() { Kind = kind, Name = name, IsProvided = true, IsSyntaxValid = valid };
    }

    private static bool IsAllowedToken(string token) =>
        token.Length is > 0 and <= MaxTokenLength
        && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '/' or '.' or '+');

    private static ClassifiedToken Classify(string token)
    {
        if (token == "DCT")
            return new(SimBriefRouteElementKind.Direct);
        if (TryParseRestriction(token, out var restriction))
            return new(SimBriefRouteElementKind.Restriction, Restriction: restriction);
        if (TryParseCoordinate(token, out var point))
            return new(SimBriefRouteElementKind.Coordinate, Point: point);
        if (IsAirway(token))
            return new(SimBriefRouteElementKind.Airway);
        if (IsProcedure(token))
            return new(SimBriefRouteElementKind.Procedure);
        if (token.Length is >= 1 and <= 5 && token.All(char.IsAsciiLetterUpper))
            return new(SimBriefRouteElementKind.Waypoint, Point: new()
            {
                Identifier = token, Kind = SimBriefRoutePointKind.Fix
            });
        return new(SimBriefRouteElementKind.Unknown);
    }

    private static bool IsAirway(string token)
    {
        var letters = 0;
        while (letters < token.Length && char.IsAsciiLetterUpper(token[letters])) letters++;
        if (letters is < 1 or > 2 || letters == token.Length) return false;
        var digits = 0;
        for (var i = letters; i < token.Length; i++)
        {
            if (!char.IsAsciiDigit(token[i])) return false;
            digits++;
        }
        return digits is >= 1 and <= 3;
    }

    private static bool IsProcedure(string token)
    {
        var letters = 0;
        while (letters < token.Length && char.IsAsciiLetterUpper(token[letters])) letters++;
        if (letters is < 3 or > 5) return false;
        var digits = 0;
        var i = letters;
        while (i < token.Length && char.IsAsciiDigit(token[i])) { digits++; i++; }
        if (digits is < 1 or > 2) return false;
        return i == token.Length
            || (i == token.Length - 1 && char.IsAsciiLetterUpper(token[i]));
    }

    private static bool IsAllDigits(ReadOnlySpan<char> value)
    {
        foreach (var c in value)
            if (!char.IsAsciiDigit(c)) return false;
        return true;
    }

    private static bool TryParseRestriction(string token,
        out SimBriefRouteRestriction? restriction)
    {
        restriction = null;
        if (token.Length is >= 6 and <= 10 && token[0] is 'N' or 'M')
        {
            var f = token.IndexOf('F', 1);
            if (f < 0 || f == token.Length - 1) return false;
            var speed = token.AsSpan(1, f - 1);
            var level = token.AsSpan(f + 1);
            if (speed.Length is < 3 or > 4 || level.Length != 3
                || !IsAllDigits(speed) || !IsAllDigits(level))
                return false;
            var speedValue = int.Parse(speed, CultureInfo.InvariantCulture);
            var levelValue = int.Parse(level, CultureInfo.InvariantCulture);
            if (levelValue is < 10 or > 600) return false;
            if (token[0] == 'N')
            {
                if (speedValue is < 100 or > 600) return false;
                restriction = new()
                {
                    RawToken = token, SpeedKnots = speedValue, FlightLevel = levelValue
                };
            }
            else
            {
                if (speedValue is < 60 or > 99) return false;
                restriction = new()
                {
                    RawToken = token, MachHundredths = speedValue, FlightLevel = levelValue
                };
            }
            return true;
        }
        if (token.Length == 4 && token[0] == 'F'
            && IsAllDigits(token.AsSpan(1)))
        {
            var level = int.Parse(token.AsSpan(1), CultureInfo.InvariantCulture);
            if (level is < 10 or > 600) return false;
            restriction = new() { RawToken = token, FlightLevel = level };
            return true;
        }
        if (token.Length == 5 && token[0] == 'S'
            && IsAllDigits(token.AsSpan(1)))
        {
            var level = int.Parse(token.AsSpan(1), CultureInfo.InvariantCulture);
            if (level <= 0) return false;
            restriction = new() { RawToken = token, MetricLevelTensOfMeters = level };
            return true;
        }
        return false;
    }

    private static bool TryParseCoordinate(string token,
        out SimBriefRoutePoint? point)
    {
        point = null;
        if (token.Length < 4) return false;

        char latHemisphere;
        char lonHemisphere;
        string latDigits;
        string lonDigits;

        if (token[0] is 'N' or 'S')
        {
            latHemisphere = token[0];
            var e = -1;
            for (var i = 1; i < token.Length; i++)
            {
                if (token[i] is 'E' or 'W') { e = i; break; }
            }
            if (e < 0) return false;
            latDigits = token[1..e];
            lonHemisphere = token[e];
            lonDigits = token[(e + 1)..];
        }
        else
        {
            var hemisphere = -1;
            for (var i = 1; i < token.Length; i++)
            {
                if (token[i] is 'N' or 'S') { hemisphere = i; break; }
            }
            if (hemisphere < 0) return false;
            latDigits = token[..hemisphere];
            latHemisphere = token[hemisphere];
            var e = -1;
            for (var i = hemisphere + 1; i < token.Length; i++)
            {
                if (token[i] is 'E' or 'W') { e = i; break; }
            }
            if (e < 0) return false;
            lonDigits = token[(hemisphere + 1)..e];
            lonHemisphere = token[e];
        }

        if (!latDigits.All(char.IsAsciiDigit) || !lonDigits.All(char.IsAsciiDigit))
            return false;

        int latDegrees;
        int latMinutes;
        int lonDegrees;
        int lonMinutes;
        if (latDigits.Length == 2 && lonDigits.Length == 3)
        {
            latDegrees = int.Parse(latDigits, CultureInfo.InvariantCulture);
            latMinutes = 0;
            lonDegrees = int.Parse(lonDigits, CultureInfo.InvariantCulture);
            lonMinutes = 0;
        }
        else if (latDigits.Length == 4 && lonDigits.Length == 5)
        {
            latDegrees = int.Parse(latDigits[..2], CultureInfo.InvariantCulture);
            latMinutes = int.Parse(latDigits[2..], CultureInfo.InvariantCulture);
            lonDegrees = int.Parse(lonDigits[..3], CultureInfo.InvariantCulture);
            lonMinutes = int.Parse(lonDigits[3..], CultureInfo.InvariantCulture);
        }
        else
        {
            return false;
        }

        if (latDegrees > 90 || latMinutes > 59
            || (latDegrees == 90 && latMinutes != 0)
            || lonDegrees > 180 || lonMinutes > 59
            || (lonDegrees == 180 && lonMinutes != 0))
            return false;

        var latitude = latDegrees + latMinutes / 60d;
        var longitude = lonDegrees + lonMinutes / 60d;
        if (latHemisphere == 'S') latitude = -latitude;
        if (lonHemisphere == 'W') longitude = -longitude;
        point = new()
        {
            Identifier = token, Kind = SimBriefRoutePointKind.Coordinate,
            LatitudeDegrees = latitude, LongitudeDegrees = longitude
        };
        return true;
    }

    private sealed record ClassifiedToken(SimBriefRouteElementKind Kind,
        SimBriefRoutePoint? Point = null,
        SimBriefRouteRestriction? Restriction = null);
}
