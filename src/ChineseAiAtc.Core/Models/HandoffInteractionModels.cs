namespace ChineseAiAtc.Core.Models;

/// <summary>Frequency-transfer interaction mode, independent of the readback trigger mode.</summary>
public enum FrequencyTransferMode
{
    Automatic,
    Manual
}

/// <summary>Action that may authorize a manual frequency transfer.</summary>
public enum HandoffTransferTrigger
{
    Automatic,
    ManualClick,
    ManualShortcut,
    CockpitManualTune
}

public enum HandoffTransferAuthorizationStatus
{
    Authorized,
    AlreadyAuthorized,
    NoPendingHandoff,
    ReadbackPending,
    WrongTrigger
}

/// <summary>
/// Result of an attempted manual transfer authorization. Authorized means the
/// session may attempt the pending frequency transfer; it does not claim that
/// a radio was tuned or that the active frequency was verified.
/// </summary>
public sealed record HandoffTransferAuthorizationResult
{
    public FrequencyTransferMode Mode { get; init; } = FrequencyTransferMode.Automatic;
    public HandoffTransferTrigger? Trigger { get; init; }
    public HandoffTransferAuthorizationStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsAuthorized =>
        Status is HandoffTransferAuthorizationStatus.Authorized
            or HandoffTransferAuthorizationStatus.AlreadyAuthorized;
}
