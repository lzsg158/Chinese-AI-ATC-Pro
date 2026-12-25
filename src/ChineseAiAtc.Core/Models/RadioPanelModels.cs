namespace ChineseAiAtc.Core.Models;

/// <summary>Operator actions that share one shortcut conflict domain (V41).</summary>
public enum RadioPanelShortcutAction
{
    PushToTalk,
    Readback,
    FrequencyTransfer
}

public sealed record RadioPanelShortcutBinding
{
    public RadioPanelShortcutAction Action { get; init; }
    public string Key { get; init; } = string.Empty;
}

public sealed record RadioPanelShortcutConflict
{
    public string Key { get; init; } = string.Empty;
    public IReadOnlyList<RadioPanelShortcutAction> Actions { get; init; } =
        Array.Empty<RadioPanelShortcutAction>();
    public string Message { get; init; } = string.Empty;
}

/// <summary>
/// Result of checking the PTT/readback/frequency-transfer shortcut set. One key
/// must never authorize readback and frequency transfer at the same time.
/// </summary>
public sealed record RadioPanelShortcutAnalysis
{
    public IReadOnlyList<RadioPanelShortcutBinding> Bindings { get; init; } =
        Array.Empty<RadioPanelShortcutBinding>();
    public IReadOnlyList<RadioPanelShortcutConflict> Conflicts { get; init; } =
        Array.Empty<RadioPanelShortcutConflict>();
    public IReadOnlyList<string> Issues { get; init; } = Array.Empty<string>();
    public bool IsValid => Issues.Count == 0 && Conflicts.Count == 0;
}

public enum RadioPanelContactStatus
{
    NoSession,
    NoStation,
    ContactEstablished,
    AwaitingRadioConfirmation
}

/// <summary>One COM radio's display values. Missing observations stay explicitly "缺测".</summary>
public sealed record RadioPanelDeviceView
{
    public RadioUnit Unit { get; init; }
    public string UnitLabel => Unit.ToString();
    public bool IsAvailable { get; init; }
    public bool IsStale { get; init; }
    public decimal? ActiveFrequencyMHz { get; init; }
    public decimal? StandbyFrequencyMHz { get; init; }
    public bool IsSelectedForTransmit { get; init; }
    public bool IsSimulatorTransmit { get; init; }
    public string ActiveText { get; init; } = "缺测";
    public string StandbyText { get; init; } = "缺测";
    public string StatusText { get; init; } = string.Empty;
    public string TransmitText { get; init; } = string.Empty;
}

/// <summary>Read-only V41 radio panel snapshot for one aircraft session.</summary>
public sealed record RadioPanelView
{
    public string AircraftKey { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public bool HasSession { get; init; }
    public AtcStation ActiveStation { get; init; }
    public AtcStation? ExpectedNextStation { get; init; }
    public AtcStation? PendingHandoffStation { get; init; }
    public RadioPanelContactStatus ContactStatus { get; init; }
    public string ContactText { get; init; } = string.Empty;
    public bool HasPendingReadback { get; init; }
    public RadioUnit? SimulatorTransmitRadio { get; init; }
    public RadioUnit? SelectedTransmitRadio { get; init; }
    public string TransmitSummary { get; init; } = string.Empty;
    public string SendResultText { get; init; } = string.Empty;
    public DateTimeOffset? RadiosObservedAt { get; init; }
    public IReadOnlyList<RadioPanelDeviceView> Devices { get; init; } =
        Array.Empty<RadioPanelDeviceView>();
    public RadioPanelShortcutAnalysis Shortcuts { get; init; } = new();
    public IReadOnlyList<string> Issues { get; init; } = Array.Empty<string>();
}

public sealed record RadioPanelRequest
{
    public string AircraftKey { get; init; } = string.Empty;
    public AtcSessionSummary? Session { get; init; }
    public IReadOnlyList<RadioState> Radios { get; init; } = Array.Empty<RadioState>();
    public RadioUnit? SimulatorTransmitRadio { get; init; }
    public RadioUnit? SelectedTransmitRadio { get; init; }
    public IReadOnlyList<RadioPanelShortcutBinding> ShortcutBindings { get; init; } =
        Array.Empty<RadioPanelShortcutBinding>();
    public DateTimeOffset NowUtc { get; init; }
    public TimeSpan StaleAfter { get; init; } = TimeSpan.FromSeconds(2);
}
