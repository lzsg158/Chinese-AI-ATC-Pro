namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Outcome of requesting or observing a destination introduction. Offline statuses
/// distinguish queue acceptance from actual real-world cabin audio verification.
/// </summary>
public enum DestinationIntroductionStatus
{
    InvalidPhase,
    InvalidLanguage,
    WindowClosed,
    DestinationUnknown,
    CopyUnavailable,
    AlreadyIntroduced,
    AlreadyQueued,
    Queued,
    Started,
    Canceled,
    QueueRejected
}

/// <summary>
/// One project-authored destination introduction. Text and landmarks are not imported
/// from external services and do not claim simulator or navigation-database identity.
/// </summary>
public sealed record DestinationIntroductionScript
{
    public string DestinationIcao { get; init; } = string.Empty;
    public string AirportRecordId { get; init; } = string.Empty;
    public string AirportName { get; init; } = string.Empty;
    public string CityName { get; init; } = string.Empty;
    public IReadOnlyList<string> Landmarks { get; init; } = Array.Empty<string>();
    public string ChineseText { get; init; } = string.Empty;
    public string EnglishText { get; init; } = string.Empty;
}

public sealed record DestinationIntroductionResult
{
    public DestinationIntroductionStatus Status { get; init; }
    public string DestinationIcao { get; init; } = string.Empty;
    public string AirportRecordId { get; init; } = string.Empty;
    public string? RequestId { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool IsQueued => Status == DestinationIntroductionStatus.Queued;

    public bool IsIntroduced => Status is DestinationIntroductionStatus.AlreadyIntroduced
        or DestinationIntroductionStatus.Started;
}

public sealed record DestinationIntroductionSnapshot
{
    public FlightPhase CurrentPhase { get; init; } = FlightPhase.Unknown;
    public string? DestinationIcao { get; init; }
    public string? AirportRecordId { get; init; }
    public string? AirportName { get; init; }
    public bool IsWindowOpen => CurrentPhase == FlightPhase.Descent;
    public bool IsIntroduced { get; init; }
    public string? PendingRequestId { get; init; }
    public string? ActiveRequestId { get; init; }
    public DestinationIntroductionResult? LastResult { get; init; }
    public string? CityName { get; init; }
    public IReadOnlyList<string> Landmarks { get; init; } = Array.Empty<string>();
    public string? ChineseText { get; init; }
    public string? EnglishText { get; init; }
}
