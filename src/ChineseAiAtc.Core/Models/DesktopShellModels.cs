namespace ChineseAiAtc.Core.Models;

/// <summary>Bridge transport state used by the fixed dashboard strip.</summary>
public enum DashboardConnectionState
{
    Disconnected,
    WaitingForTelemetry,
    Connected
}

/// <summary>Dedicated module pages required by the desktop/account design.</summary>
public enum ModulePageId
{
    FlightPlanAndNavigation,
    AirportAndRadar,
    CrewAndCabin,
    Voice,
    RecordsAndReplay,
    AccountAndUpdate,
    Diagnostics
}

public enum ModulePageAvailability
{
    Available,
    Partial,
    Unavailable
}

public sealed record ModulePageDescriptor
{
    public ModulePageId Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public ModulePageAvailability Availability { get; init; }
    public string AvailabilityText { get; init; } = string.Empty;
    public override string ToString() => Title;
}

/// <summary>
/// Inputs for the fixed main dashboard. Every value is a snapshot copied from
/// the shared session, radio and takeover state; the builder never invents
/// telemetry or a login.
/// </summary>
public sealed record DashboardRequest
{
    public AtcSessionSummary? Session { get; init; }
    public DashboardConnectionState Connection { get; init; }
    public string? ConnectionDetail { get; init; }
    public RadioPanelView? Radio { get; init; }
    public bool? TakeoverActive { get; init; }
    public int TrafficTargetCount { get; init; }
    public DateTimeOffset NowUtc { get; init; }
}

/// <summary>
/// Main dashboard snapshot: connection, current station, send/receive,
/// radio and takeover state always stay visible, alongside explicit issues
/// and the dedicated module page catalog (R16.05).
/// </summary>
public sealed record DashboardView
{
    public string ConnectionText { get; init; } = string.Empty;
    public string StationText { get; init; } = string.Empty;
    public string ExchangeText { get; init; } = string.Empty;
    public string RadioText { get; init; } = string.Empty;
    public string TakeoverText { get; init; } = string.Empty;
    public IReadOnlyList<string> Issues { get; init; } = Array.Empty<string>();
    public IReadOnlyList<ModulePageDescriptor> Pages { get; init; } =
        Array.Empty<ModulePageDescriptor>();
}
