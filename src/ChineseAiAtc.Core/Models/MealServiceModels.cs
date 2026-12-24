namespace ChineseAiAtc.Core.Models;

public enum MealServiceStatus
{
    NotStarted,
    InService,
    Paused,
    Ended
}

public enum MealServiceStartSource
{
    Automatic,
    Manual
}

[Flags]
public enum MealServicePauseReason
{
    None = 0,
    Manual = 1,
    Turbulence = 2,
    Safety = 4
}

public enum MealServiceContent
{
    Meal,
    Beverage,
    SpecialMeal
}

public enum MealServiceOperationStatus
{
    Started,
    ContentQueued,
    Paused,
    Resumed,
    Ended,
    Reset,
    ReasonCleared,
    AlreadyStarted,
    AlreadyEnded,
    NotInService,
    NotEnded,
    AlreadyPaused,
    NotPaused,
    ReasonNotActive,
    BlockedBySafety,
    BlockedWhilePaused,
    InvalidSource,
    InvalidLanguage,
    InvalidContent,
    InvalidReason,
    InvalidPhase,
    AutomaticDisabled,
    NoAutomaticAction,
    QueueRejected
}

public sealed record MealServiceSnapshot
{
    public string ServiceId { get; init; } = string.Empty;
    public MealServiceStatus Status { get; init; }
    public MealServicePauseReason PauseReasons { get; init; }
    public MealServiceStartSource? StartSource { get; init; }
    public MealServiceContent? LastContent { get; init; }
    public IReadOnlyList<MealServiceContent> AnnouncedContents { get; init; } =
        Array.Empty<MealServiceContent>();
    public AtcPhraseologyLanguage Language { get; init; }
    public FlightPhase CurrentPhase { get; init; }
    public bool AutoStartOnCruise { get; init; } = true;
    public bool IsPaused => Status == MealServiceStatus.Paused;
    public bool IsSafetyPaused =>
        (PauseReasons & (MealServicePauseReason.Turbulence | MealServicePauseReason.Safety)) != 0;
}

public sealed record MealServiceOperationResult
{
    public MealServiceOperationStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
    public MealServiceSnapshot Snapshot { get; init; } = new();
}
