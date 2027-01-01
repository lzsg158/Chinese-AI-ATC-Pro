namespace ChineseAiAtc.Core.Models;

/// <summary>滑行图节点（对应 OpenFrequency ground layout 的 taxi_nodes / startup_locations）。</summary>
public sealed record TaxiGraphNode
{
    public string Id { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public string Usage { get; init; } = "both";
    public string StandName { get; init; } = string.Empty;
}

/// <summary>滑行图边（对应 OpenFrequency ground layout 的 taxi_edges）。</summary>
public sealed record TaxiGraphEdgeInput
{
    public string From { get; init; } = string.Empty;
    public string To { get; init; } = string.Empty;
    public double? DistanceMeters { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = "taxiway";
    public string Direction { get; init; } = "twoway";
    public double WidthMeters { get; init; }
    public string Surface { get; init; } = string.Empty;
}

public sealed record TaxiRouteQuery
{
    public string AirportIcao { get; init; } = string.Empty;
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public IReadOnlyList<string> PreferredRunways { get; init; } = Array.Empty<string>();
    public string AircraftSize { get; init; } = "medium";
    public bool LowVisibility { get; init; }
}

public sealed record TaxiRouteResult
{
    public string AirportIcao { get; init; } = string.Empty;
    public string StartNode { get; init; } = string.Empty;
    public string EndNode { get; init; } = string.Empty;
    public string TargetRunway { get; init; } = string.Empty;
    public IReadOnlyList<string> Path { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Taxiways { get; init; } = Array.Empty<string>();
    public double Cost { get; init; }
    public double DistanceMeters { get; init; }
    public int RunwayCrossings { get; init; }
}
