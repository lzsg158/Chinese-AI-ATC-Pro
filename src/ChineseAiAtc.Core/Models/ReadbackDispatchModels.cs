namespace ChineseAiAtc.Core.Models;

public enum ReadbackMode
{
    Automatic,
    ManualClick,
    PushToTalk
}

public enum ReadbackTrigger
{
    Automatic,
    ManualClick,
    PushToTalk
}

public enum ReadbackDispatchStatus
{
    ReadyToSpeak,
    AwaitingManualAction,
    NoPendingInstruction,
    AlreadyDispatched,
    WrongTrigger
}

/// <summary>
/// A deterministic readback text payload ready for a future speech adapter.
/// ReadyToSpeak means dispatch was authorized; it does not claim audio was played.
/// </summary>
public sealed record ReadbackDispatchResult
{
    public string? InstructionId { get; init; }
    public ReadbackMode Mode { get; init; }
    public ReadbackTrigger? Trigger { get; init; }
    public ReadbackDispatchStatus Status { get; init; }
    public AtcPhraseologyLanguage Language { get; init; } = AtcPhraseologyLanguage.Chinese;
    public string Text { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public bool IsReadyToSpeak => Status == ReadbackDispatchStatus.ReadyToSpeak;
}
