namespace ChineseAiAtc.Core.Models;

/// <summary>
/// R01.09 local call-history retention policy. At least one limit must be
/// set. Limits apply to validated session journals in the history
/// directory; active sessions are never deleted even if a limit stays
/// exceeded because of them.
/// </summary>
public sealed record CallHistoryRetentionPolicy
{
    public int? MaxAgeDays { get; init; }
    public int? MaxSessions { get; init; }
    public long? MaxTotalBytes { get; init; }

    public void Validate()
    {
        if (MaxAgeDays is null && MaxSessions is null && MaxTotalBytes is null)
            throw new ArgumentException(
                "At least one retention limit must be set.", nameof(CallHistoryRetentionPolicy));
        if (MaxAgeDays is < 1 or > 36500)
            throw new ArgumentOutOfRangeException(
                nameof(MaxAgeDays), "MaxAgeDays must be between 1 and 36500.");
        if (MaxSessions is < 1)
            throw new ArgumentOutOfRangeException(
                nameof(MaxSessions), "MaxSessions must be at least 1.");
        if (MaxTotalBytes is < 1)
            throw new ArgumentOutOfRangeException(
                nameof(MaxTotalBytes), "MaxTotalBytes must be at least 1.");
    }
}

public enum CallHistoryRetentionAction
{
    Keep,
    Delete,
    Skip,
    Failed
}

public enum CallHistoryRetentionReason
{
    WithinPolicy,
    Expired,
    ExceedsSessionCount,
    ExceedsTotalBytes,
    ActiveSession,
    CorruptOrIncomplete,
    UnknownFile,
    DeleteFailed
}

public sealed record CallHistoryRetentionItem(
    string FileName,
    string? SessionId,
    long SizeBytes,
    DateTimeOffset? LastEventAt,
    CallHistoryRetentionAction Action,
    CallHistoryRetentionReason Reason,
    string Message);

/// <summary>
/// Preview and execution share this report. In preview, Delete items are
/// planned only: DeletedCount and BytesFreed stay zero and the planned
/// values are reported separately. BytesFreed counts only files verified
/// gone after deletion.
/// </summary>
public sealed record CallHistoryRetentionReport(
    bool IsPreview,
    bool DirectoryExists,
    IReadOnlyList<CallHistoryRetentionItem> Items,
    int RetainedCount,
    int PlannedDeleteCount,
    int DeletedCount,
    int SkippedCount,
    int FailedCount,
    long PlannedBytesFreed,
    long BytesFreed);
