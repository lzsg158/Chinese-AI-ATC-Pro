namespace ChineseAiAtc.Core.Models;

public enum CaptainAnnouncementKind
{
    Boarding,
    DepartureBriefing,
    TakeoffPreparation,
    AfterTakeoff,
    Cruise,
    DescentBriefing,
    ApproachBriefing,
    Landing,
    GoAround,
    Delay,
    Turbulence,
    Diversion
}

public enum CaptainAnnouncementLanguage
{
    Chinese,
    English,
    Both
}

public enum CaptainAnnouncementInputSource
{
    Unspecified,
    VerifiedState,
    PilotOrOperator
}

public sealed record CaptainAnnouncementInput
{
    public CaptainAnnouncementInputSource Source { get; init; }
    public int? DelayMinutes { get; init; }
    public string? DiversionAirport { get; init; }
    public DateTimeOffset? ExpiresAtUtc { get; init; }
}

public enum CaptainAnnouncementEnqueueStatus
{
    Enqueued,
    AlreadyAnnounced,
    AutomaticDisabled,
    InvalidPhase,
    NoAnnouncementForPhase,
    InvalidLanguage,
    MissingVerifiedInput,
    InvalidInput,
    QueueRejected
}

public sealed record CaptainAnnouncementEnqueueResult
{
    public CaptainAnnouncementEnqueueStatus Status { get; init; }
    public CaptainAnnouncementKind Kind { get; init; }
    public string Message { get; init; } = string.Empty;
    public IReadOnlyList<string> RequestIds { get; init; } = Array.Empty<string>();
    public bool IsEnqueued => Status == CaptainAnnouncementEnqueueStatus.Enqueued;
}

public enum CaptainAnnouncementControlStatus
{
    Paused,
    Resumed,
    Stopped,
    Replayed,
    NoActivePlayback,
    NoPreviousAnnouncement,
    NotPaused,
    Rejected
}

public sealed record CaptainAnnouncementControlResult
{
    public CaptainAnnouncementControlStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
}
