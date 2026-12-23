namespace ChineseAiAtc.Core.Models;

/// <summary>
/// R14.04 offline ATIS playback orchestration. Triggers only enqueue text
/// into the shared audio queue; no STT, TTS, cloud model or audio player
/// is implemented here, and no clearance, seat, frequency or flight state
/// is changed.
/// </summary>
public enum AtisPlaybackTrigger
{
    Automatic,
    Manual,
    VoiceRequest
}

/// <summary>Intent already recognised by the caller; raw audio is never parsed.</summary>
public enum AtisRecognizedIntent
{
    RequestAtis,
    Other
}

/// <summary>
/// A voice request as recognised upstream. Only the recognised text/intent
/// crosses this boundary; it cannot issue clearances or change state.
/// </summary>
public sealed record AtisVoiceRequestInput(
    string? RecognizedText,
    AtisRecognizedIntent Intent,
    long? ExpectedEditionSequence = null);

public enum AtisPlaybackRequestStatus
{
    Queued,
    Deduplicated,
    SupersededPending,
    RejectedNoBroadcastableEdition,
    RejectedStaleEdition,
    RejectedInvalid,
    Cancelled,
    Failed,
    Completed,
    NotFound
}

/// <summary>
/// One ATIS playback request. The ID is stable for a given airport,
/// edition, language and logical output channel, so repeats deduplicate.
/// </summary>
public sealed record AtisPlaybackRequest
{
    public required string RequestId { get; init; }
    public required string AirportId { get; init; }
    public required long EditionSequence { get; init; }
    public required char InformationCode { get; init; }
    public required AtcPhraseologyLanguage Language { get; init; }
    public AudioRole Role { get; init; } = AudioRole.Atis;
    public string? OutputChannel { get; init; }
    public required AtisPlaybackTrigger Trigger { get; init; }
    public required DateTimeOffset RequestedAt { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
}

public sealed record AtisPlaybackResult(
    AtisPlaybackRequestStatus Status,
    AtisPlaybackRequest? Request,
    string Message)
{
    public bool IsQueued => Status is AtisPlaybackRequestStatus.Queued
        or AtisPlaybackRequestStatus.SupersededPending;
}
