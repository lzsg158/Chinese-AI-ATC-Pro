using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-facing access to one local ATC history directory. It never selects a cloud path,
/// never modifies persisted events and never replaces the Core store's validation rules.
/// Read operations surface validation errors to the caller instead of returning partial history.
/// </summary>
public sealed class HostHistoryWorkspace
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string HistoryDirectoryName = "history";

    public HostHistoryWorkspace(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
            throw new ArgumentException("本地通话历史目录不能为空。", nameof(directoryPath));

        DirectoryPath = Path.GetFullPath(directoryPath);
        Store = new AtcSessionEventJournalFileStore(DirectoryPath);
    }

    /// <summary>The local event sink shared with sessions created by the Host workspace.</summary>
    public AtcSessionEventJournalFileStore Store { get; }

    public string DirectoryPath { get; }

    public static string DefaultDirectory
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("无法确定当前用户的本地应用数据目录。");

            return Path.Combine(root, ApplicationDirectoryName, HistoryDirectoryName);
        }
    }

    public IReadOnlyList<AtcSessionEventJournalSummary> ListSessions() => Store.ListSessions();

    public IReadOnlyList<AtcCallHistoryEntry> SearchCallHistory(AtcCallHistorySearchQuery query) =>
        Store.SearchCallHistory(query);

    public IReadOnlyList<AtcSessionEvent> ReadReadbackHistory(string sessionId) =>
        Store.ReadReadbackHistory(sessionId);

    /// <summary>
    /// Preview local call-history retention without deleting anything. Active session IDs
    /// are protected; invalid and unreadable files remain untouched and are reported.
    /// </summary>
    public CallHistoryRetentionReport PreviewRetention(
        CallHistoryRetentionPolicy policy,
        IReadOnlyCollection<string>? activeSessionIds = null,
        DateTimeOffset? nowUtc = null) =>
        new CallHistoryRetentionService(
            DirectoryPath,
            nowUtc is { } clockNow ? () => clockNow : null).Preview(
                policy,
                activeSessionIds ?? Array.Empty<string>());

    /// <summary>
    /// Execute validated local call-history retention cleanup. The caller must confirm
    /// the returned plan; active sessions and unreadable entries are never deleted.
    /// </summary>
    public CallHistoryRetentionReport ExecuteRetention(
        CallHistoryRetentionPolicy policy,
        IReadOnlyCollection<string>? activeSessionIds = null,
        DateTimeOffset? nowUtc = null) =>
        new CallHistoryRetentionService(
            DirectoryPath,
            nowUtc is { } clockNow ? () => clockNow : null).Execute(
                policy,
                activeSessionIds ?? Array.Empty<string>());

    public void ExportSession(string sessionId, Stream destination) =>
        Store.WriteSessionJsonLines(sessionId, destination);

    /// <summary>
    /// Exports one validated session to a caller-chosen file. The target must be outside
    /// the history directory so a user export can never add an unrecognized .jsonl file
    /// or overwrite a live journal. Writes use a temp file and only move it into place
    /// after the store has completed the whole export.
    /// </summary>
    public void ExportSession(string sessionId, string destinationPath, bool overwrite = false)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("导出目标路径不能为空。", nameof(destinationPath));

        var destination = Path.GetFullPath(destinationPath);
        var relative = Path.GetRelativePath(DirectoryPath, destination);
        var insideHistoryDirectory = !Path.IsPathRooted(relative)
            && relative != ".."
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        if (insideHistoryDirectory)
            throw new ArgumentException("导出目标不能位于本地通话历史目录内。", nameof(destinationPath));

        var directory = Path.GetDirectoryName(destination)
            ?? throw new ArgumentException("导出目标缺少目录。", nameof(destinationPath));
        var temporary = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            using (var stream = new FileStream(
                temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                Store.WriteSessionJsonLines(sessionId, stream);
            }
            File.Move(temporary, destination, overwrite);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}
