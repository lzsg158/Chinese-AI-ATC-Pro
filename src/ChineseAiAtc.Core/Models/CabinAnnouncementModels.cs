namespace ChineseAiAtc.Core.Models;

public enum CabinAnnouncementKind
{
    Welcome,
    SafetyBriefing,
    InFlightService,
    ArrivalPreparation
}

public enum CabinAnnouncementLanguage
{
    Chinese,
    English,
    Both
}

public enum CabinAnnouncementSpeaker
{
    Purser,
    CabinCrew
}

public enum CabinAnnouncementTriggerSource
{
    Automatic,
    Manual
}

public enum CabinAnnouncementSegmentStatus
{
    Pending,
    Queued,
    Playing,
    Completed,
    Cancelled
}

public enum CabinAnnouncementRunStatus
{
    None,
    Queued,
    Playing,
    Suspended,
    Completed,
    Cancelled
}

public enum CabinAnnouncementStartStatus
{
    Started,
    Busy,
    InvalidKind,
    InvalidLanguage,
    InvalidPhase,
    AutomaticDisabled,
    NoAnnouncementForPhase,
    AlreadyAnnounced,
    QueueRejected
}

public sealed record CabinAnnouncementStartResult
{
    public CabinAnnouncementStartStatus Status { get; init; }
    public CabinAnnouncementKind Kind { get; init; }
    public CabinAnnouncementLanguage Language { get; init; }
    public string BroadcastId { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public IReadOnlyList<string> RequestIds { get; init; } = Array.Empty<string>();
    public bool IsStarted => Status == CabinAnnouncementStartStatus.Started;
}

public enum CabinAnnouncementControlStatus
{
    Paused,
    Resumed,
    Stopped,
    Interrupted,
    Restored,
    Replayed,
    Busy,
    NoActivePlayback,
    NoSuspendedBroadcast,
    NoPreviousAnnouncement,
    Rejected
}

public sealed record CabinAnnouncementControlResult
{
    public CabinAnnouncementControlStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
}

public sealed record CabinAnnouncementSegment
{
    public int Index { get; init; }
    public CabinAnnouncementSpeaker Speaker { get; init; }
    public AtcPhraseologyLanguage Language { get; init; }
    public string Text { get; init; } = string.Empty;
    public CabinAnnouncementSegmentStatus Status { get; init; }
    public string? RequestId { get; init; }
}

/// <summary>
/// Immutable view of the current or last cabin announcement run. Each segment has its
/// own role, language and request ID while all segments share one broadcast ID.
/// </summary>
public sealed record CabinAnnouncementSnapshot
{
    public string BroadcastId { get; init; } = string.Empty;
    public CabinAnnouncementKind? Kind { get; init; }
    public CabinAnnouncementLanguage Language { get; init; }
    public CabinAnnouncementTriggerSource TriggerSource { get; init; }
    public CabinAnnouncementRunStatus Status { get; init; }
    public int CurrentSegmentIndex { get; init; } = -1;
    public string? CurrentRequestId { get; init; }
    public bool IsPaused { get; init; }
    public IReadOnlyList<CabinAnnouncementSegment> Segments { get; init; } =
        Array.Empty<CabinAnnouncementSegment>();
}
