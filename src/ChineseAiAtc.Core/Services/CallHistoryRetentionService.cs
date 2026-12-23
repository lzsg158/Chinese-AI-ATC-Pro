using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R01.09: retention cleanup for the local call-history directory.
/// Only top-level, fully validated session .jsonl journals (read back
/// through <see cref="AtcSessionEventJournalFileStore"/>) can be deleted.
/// Corrupt, incomplete, unknown, non-journal and linked files are skipped
/// and listed, never silently removed. Active sessions are never deleted.
/// Nothing outside the configured directory is touched, and the journal
/// format and query semantics are unchanged.
/// </summary>
public sealed class CallHistoryRetentionService
{
    private readonly string _directoryPath;
    private readonly Func<DateTimeOffset> _clock;
    private readonly Action<string> _deleteFile;

    public CallHistoryRetentionService(
        string directoryPath,
        Func<DateTimeOffset>? clock = null)
        : this(directoryPath, clock, File.Delete)
    {
    }

    internal CallHistoryRetentionService(
        string directoryPath,
        Func<DateTimeOffset>? clock,
        Action<string> deleteFile)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
            throw new ArgumentException(
                "History directory must not be empty.", nameof(directoryPath));
        _directoryPath = Path.GetFullPath(directoryPath);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _deleteFile = deleteFile ?? throw new ArgumentNullException(nameof(deleteFile));
    }

    public CallHistoryRetentionReport Preview(
        CallHistoryRetentionPolicy policy,
        IReadOnlyCollection<string>? activeSessionIds = null) =>
        Run(policy, activeSessionIds, preview: true);

    public CallHistoryRetentionReport Execute(
        CallHistoryRetentionPolicy policy,
        IReadOnlyCollection<string>? activeSessionIds = null) =>
        Run(policy, activeSessionIds, preview: false);

    private sealed class Candidate
    {
        public required string Path { get; init; }
        public required string FileName { get; init; }
        public required string SessionId { get; init; }
        public required long SizeBytes { get; init; }
        public required DateTimeOffset LastEventAt { get; init; }
        public bool IsActive { get; init; }
        public CallHistoryRetentionReason? DeleteReason { get; set; }
    }

    private CallHistoryRetentionReport Run(
        CallHistoryRetentionPolicy policy,
        IReadOnlyCollection<string>? activeSessionIds,
        bool preview)
    {
        ArgumentNullException.ThrowIfNull(policy);
        policy.Validate();
        var active = new HashSet<string>(
            activeSessionIds ?? Array.Empty<string>(), StringComparer.Ordinal);

        if (!Directory.Exists(_directoryPath))
        {
            return new CallHistoryRetentionReport(
                preview, false, Array.Empty<CallHistoryRetentionItem>(),
                0, 0, 0, 0, 0, 0, 0);
        }

        var items = new List<CallHistoryRetentionItem>();
        var candidates = new List<Candidate>();
        var store = new AtcSessionEventJournalFileStore(_directoryPath);

        foreach (var path in Directory.EnumerateFileSystemEntries(
                     _directoryPath, "*", SearchOption.TopDirectoryOnly)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            var fileName = Path.GetFileName(path);
            var info = new FileInfo(path);

            // Never follow links or leave the directory; never touch
            // subdirectories or anything that is not a session journal.
            var parent = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.Equals(parent, _directoryPath, StringComparison.Ordinal)
                || info.LinkTarget is not null
                || (info.Attributes & FileAttributes.Directory) != 0
                || !fileName.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase))
            {
                items.Add(Skip(fileName, null, SafeLength(info),
                    CallHistoryRetentionReason.UnknownFile,
                    "Not a session journal file; left untouched."));
                continue;
            }

            var sessionId = Path.GetFileNameWithoutExtension(fileName);
            if (!IsSessionId(sessionId))
            {
                items.Add(Skip(fileName, null, SafeLength(info),
                    CallHistoryRetentionReason.UnknownFile,
                    "File name is not a session ID; left untouched."));
                continue;
            }

            IReadOnlyList<AtcSessionEvent> events;
            try
            {
                events = store.ReadSession(sessionId);
            }
            catch (Exception ex) when (ex is InvalidDataException
                or IOException or UnauthorizedAccessException)
            {
                items.Add(Skip(fileName, sessionId, SafeLength(info),
                    CallHistoryRetentionReason.CorruptOrIncomplete,
                    $"Journal failed validation ({ex.GetType().Name}); left untouched."));
                continue;
            }

            if (events.Count == 0)
            {
                items.Add(Skip(fileName, sessionId, SafeLength(info),
                    CallHistoryRetentionReason.CorruptOrIncomplete,
                    "Journal has no events; left untouched."));
                continue;
            }

            candidates.Add(new Candidate
            {
                Path = path,
                FileName = fileName,
                SessionId = sessionId,
                SizeBytes = info.Length,
                LastEventAt = events[^1].Timestamp,
                IsActive = active.Contains(sessionId)
            });
        }

        SelectDeletions(policy, candidates);

        var retained = 0;
        var planned = 0;
        var deleted = 0;
        var failed = 0;
        long plannedBytes = 0;
        long freedBytes = 0;

        foreach (var candidate in candidates
                     .OrderBy(c => c.LastEventAt)
                     .ThenBy(c => c.SessionId, StringComparer.Ordinal))
        {
            if (candidate.DeleteReason is not { } reason)
            {
                retained++;
                items.Add(new CallHistoryRetentionItem(
                    candidate.FileName, candidate.SessionId, candidate.SizeBytes,
                    candidate.LastEventAt, CallHistoryRetentionAction.Keep,
                    candidate.IsActive
                        ? CallHistoryRetentionReason.ActiveSession
                        : CallHistoryRetentionReason.WithinPolicy,
                    candidate.IsActive
                        ? "Active session; never deleted."
                        : "Within retention policy."));
                continue;
            }

            planned++;
            plannedBytes += candidate.SizeBytes;
            if (preview)
            {
                items.Add(new CallHistoryRetentionItem(
                    candidate.FileName, candidate.SessionId, candidate.SizeBytes,
                    candidate.LastEventAt, CallHistoryRetentionAction.Delete,
                    reason, "Planned for deletion (preview)."));
                continue;
            }

            try
            {
                _deleteFile(candidate.Path);
                if (File.Exists(candidate.Path))
                    throw new IOException("File still exists after deletion.");
                deleted++;
                freedBytes += candidate.SizeBytes;
                items.Add(new CallHistoryRetentionItem(
                    candidate.FileName, candidate.SessionId, candidate.SizeBytes,
                    candidate.LastEventAt, CallHistoryRetentionAction.Delete,
                    reason, "Deleted."));
            }
            catch (Exception ex) when (ex is IOException
                or UnauthorizedAccessException or NotSupportedException)
            {
                failed++;
                items.Add(new CallHistoryRetentionItem(
                    candidate.FileName, candidate.SessionId, candidate.SizeBytes,
                    candidate.LastEventAt, CallHistoryRetentionAction.Failed,
                    CallHistoryRetentionReason.DeleteFailed,
                    $"Deletion failed ({ex.GetType().Name}: {ex.Message}); file kept."));
            }
        }

        return new CallHistoryRetentionReport(
            preview,
            true,
            items.OrderBy(i => i.FileName, StringComparer.Ordinal).ToArray(),
            retained,
            planned,
            deleted,
            items.Count(i => i.Action == CallHistoryRetentionAction.Skip),
            failed,
            plannedBytes,
            freedBytes);
    }

    private void SelectDeletions(
        CallHistoryRetentionPolicy policy, List<Candidate> candidates)
    {
        var now = _clock();
        if (policy.MaxAgeDays is { } maxAgeDays)
        {
            var cutoff = now.AddDays(-maxAgeDays);
            foreach (var candidate in candidates)
                if (!candidate.IsActive && candidate.LastEventAt < cutoff)
                    candidate.DeleteReason = CallHistoryRetentionReason.Expired;
        }

        // Count/byte limits: oldest non-active sessions go first. Active
        // sessions count toward the totals but are never selected, so a
        // limit may remain exceeded only because of them.
        var remaining = candidates
            .Where(c => c.DeleteReason is null)
            .OrderBy(c => c.LastEventAt)
            .ThenBy(c => c.SessionId, StringComparer.Ordinal)
            .ToList();
        var totalBytes = remaining.Sum(c => c.SizeBytes);

        foreach (var candidate in remaining)
        {
            var overCount = policy.MaxSessions is { } maxSessions
                && remaining.Count(c => c.DeleteReason is null) > maxSessions;
            var overBytes = policy.MaxTotalBytes is { } maxBytes
                && totalBytes > maxBytes;
            if (!overCount && !overBytes)
                break;
            if (candidate.IsActive)
                continue;
            candidate.DeleteReason = overCount
                ? CallHistoryRetentionReason.ExceedsSessionCount
                : CallHistoryRetentionReason.ExceedsTotalBytes;
            totalBytes -= candidate.SizeBytes;
        }
    }

    private static CallHistoryRetentionItem Skip(
        string fileName, string? sessionId, long sizeBytes,
        CallHistoryRetentionReason reason, string message) =>
        new(fileName, sessionId, sizeBytes, null,
            CallHistoryRetentionAction.Skip, reason, message);

    private static long SafeLength(FileInfo info)
    {
        try { return info.Exists ? info.Length : 0; }
        catch (IOException) { return 0; }
    }

    private static bool IsSessionId(string? value) =>
        value is { Length: 32 } && Guid.TryParseExact(value, "N", out _);
}
