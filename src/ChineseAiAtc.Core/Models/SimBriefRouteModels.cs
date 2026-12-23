namespace ChineseAiAtc.Core.Models;

/// <summary>MOD-12 route element classification. Classification is syntactic only.</summary>
public enum SimBriefRouteElementKind
{
    Waypoint,
    Coordinate,
    Airway,
    Direct,
    Restriction,
    Procedure,
    Unknown
}

/// <summary>A route point known only by its filed identifier or coordinates.</summary>
public enum SimBriefRoutePointKind
{
    Fix,
    Coordinate
}

public enum SimBriefProcedureKind
{
    Sid,
    Star
}

/// <summary>Filed speed/level restriction token; no altitude conversion is invented.</summary>
public sealed record SimBriefRouteRestriction
{
    public string RawToken { get; init; } = string.Empty;
    public int? SpeedKnots { get; init; }
    public int? MachHundredths { get; init; }
    public int? FlightLevel { get; init; }
    public int? MetricLevelTensOfMeters { get; init; }
}

public sealed record SimBriefRoutePoint
{
    public string Identifier { get; init; } = string.Empty;
    public SimBriefRoutePointKind Kind { get; init; }
    public double? LatitudeDegrees { get; init; }
    public double? LongitudeDegrees { get; init; }
}

public sealed record SimBriefRouteElement
{
    public int Index { get; init; }
    public string RawToken { get; init; } = string.Empty;
    public SimBriefRouteElementKind Kind { get; init; }
    public SimBriefRoutePoint? Point { get; init; }
    public SimBriefRouteRestriction? Restriction { get; init; }
    public string? Airway { get; init; }
    public bool IsRecognized { get; init; }
}

public sealed record SimBriefRouteLeg
{
    public SimBriefRoutePoint From { get; init; } = new();
    public SimBriefRoutePoint To { get; init; } = new();
    /// <summary>Null for a direct leg.</summary>
    public string? Airway { get; init; }
    public bool IsDirect { get; init; }
    public SimBriefRouteRestriction? Restriction { get; init; }
}

public sealed record SimBriefProcedureReference
{
    public SimBriefProcedureKind Kind { get; init; }
    public string? Name { get; init; }
    public bool IsProvided { get; init; }
    public bool IsSyntaxValid { get; init; }
}

public sealed record SimBriefRouteParseResult
{
    public bool IsSyntaxValid { get; init; }
    /// <summary>Always false until a trusted navigation data adapter is connected.</summary>
    public bool NavigationValidated { get; init; }
    public string NavigationValidationMessage { get; init; } =
        "未接入可信导航数据，航点、航路、SID/STAR 的真实性未验证。";
    public IReadOnlyList<SimBriefRouteElement> Elements { get; init; } = [];
    public IReadOnlyList<SimBriefRouteLeg> Legs { get; init; } = [];
    public IReadOnlyList<SimBriefPlanIssue> Issues { get; init; } = [];
    public SimBriefProcedureReference Sid { get; init; } =
        new() { Kind = SimBriefProcedureKind.Sid };
    public SimBriefProcedureReference Star { get; init; } =
        new() { Kind = SimBriefProcedureKind.Star };
}
