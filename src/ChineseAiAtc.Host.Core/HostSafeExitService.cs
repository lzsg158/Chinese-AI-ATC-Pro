using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Outcome of a safe-exit or recovery-cleanup operation. Removed files and
/// directories are app-owned relative paths; issues are non-fatal steps that
/// leave the session marker in place so the next start can retry.
/// </summary>
public sealed record HostSafeExitResult(
    bool Succeeded,
    bool HadSession,
    bool CleanedUp,
    string Message,
    IReadOnlyList<string> RemovedFiles,
    IReadOnlyList<string> RemovedDirectories,
    IReadOnlyList<string> Issues)
{
    /// <summary>Session id written into the marker by BeginSession; empty otherwise.</summary>
    public string SessionId { get; init; } = string.Empty;
}

/// <summary>
/// Three-state session policy. A missing policy file is Home (first run);
/// an unreadable/corrupt policy is Invalid and must be treated as
/// restricted (fail-closed), never silently as Home: on a shared machine a
/// corrupted policy would otherwise keep the previous user's credentials
/// and remembered login visible to the next user.
/// </summary>
public enum HostSessionPolicy
{
    Home,
    InternetCafe,
    Invalid
}

/// <summary>
/// MOD-43 / R16.08 offline boundary for safe exit. It tracks one active
/// session marker, cleans only app-owned credential/session files when
/// internet-cafe mode is enabled, and retries leftover cleanup on the next
/// start after an abnormal exit. It never touches simulator or third-party
/// scenery files and does not implement the Windows installer.
/// </summary>
public sealed class HostSafeExitService
{
    public const string SessionMarkerFileName = "active-session.json";
    public const string PolicyFileName = "session-policy.json";
    public const int PolicySchemaVersion = 1;
    public const int SessionSchemaVersion = 2;

    private readonly Func<int, DateTimeOffset?> _processStartedAtUtc;
    private readonly Func<DateTimeOffset> _utcNow;
    private string _sessionId = string.Empty;

    public HostSafeExitService(
        string applicationDirectory,
        Func<int, DateTimeOffset?>? processStartedAtUtc = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        if (string.IsNullOrWhiteSpace(applicationDirectory))
            throw new ArgumentException("本地应用数据目录不能为空。", nameof(applicationDirectory));

        ApplicationDirectory = Path.GetFullPath(applicationDirectory);
        _processStartedAtUtc = processStartedAtUtc ?? TryGetProcessStartTimeUtc;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public string ApplicationDirectory { get; }

    public string SessionMarkerPath => Path.Combine(ApplicationDirectory, SessionMarkerFileName);

    public string PolicyPath => Path.Combine(ApplicationDirectory, PolicyFileName);

    public static string DefaultApplicationDirectory
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("无法确定当前用户的本地应用数据目录。");

            return Path.Combine(root, HostHistoryWorkspace.ApplicationDirectoryName);
        }
    }

    /// <summary>
    /// Writes the active-session marker. An existing marker is not silently
    /// overwritten; the caller must recover the previous session first.
    /// </summary>
    public HostSafeExitResult BeginSession(int processId, bool internetCafeMode)
    {
        var issues = new List<string>();
        if (processId <= 0)
            issues.Add("进程编号必须为正整数。");
        if (File.Exists(SessionMarkerPath))
            issues.Add("存在未处理的会话标记；请先执行上一会话恢复。");
        if (issues.Count > 0)
            return Failed(false, false, "无法开始会话。", issues);

        var startedAt = _processStartedAtUtc(processId) ?? _utcNow();
        var sessionId = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
        try
        {
            Directory.CreateDirectory(ApplicationDirectory);
            var json = JsonSerializer.Serialize(new
            {
                schemaVersion = SessionSchemaVersion,
                sessionId,
                internetCafeMode,
                processId,
                processStartedAtUtc = startedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)
            });
            var temporary = SessionMarkerPath + ".tmp";
            File.WriteAllText(temporary, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporary, SessionMarkerPath, overwrite: true);
        }
        catch (Exception error) when (IsFileError(error))
        {
            issues.Add($"写入会话标记失败：{error.Message}");
            return Failed(false, false, "无法写入会话标记。", issues);
        }

        _sessionId = sessionId;
        return Ok(false, false, "已记录当前会话标记。") with { SessionId = sessionId };
    }

    /// <summary>
    /// Removes the current session marker on a normal exit. In internet-cafe
    /// mode the app-owned credential and session artifacts are deleted first.
    /// </summary>
    public HostSafeExitResult CompleteSession(bool internetCafeMode) =>
        CompleteSession(internetCafeMode ? HostSessionPolicy.InternetCafe : HostSessionPolicy.Home);

    /// <summary>
    /// Policy-aware completion. InternetCafe removes every catalog entry
    /// flagged for cafe cleanup; Invalid (restricted) removes credential
    /// class only and keeps history/flight records; Home removes nothing.
    /// Ownership is verified against the marker's session id first: a marker
    /// belonging to another instance is never deleted and its data is never
    /// cleaned by this instance. An unreadable marker also refuses
    /// (fail-closed) because ownership cannot be proven.
    /// </summary>
    public HostSafeExitResult CompleteSession(HostSessionPolicy policy)
    {
        // Unknown enum values are treated as restricted, never as Home.
        if (policy is not (HostSessionPolicy.Home or HostSessionPolicy.InternetCafe
                or HostSessionPolicy.Invalid))
            policy = HostSessionPolicy.Invalid;
        var issues = new List<string>();
        var files = new List<string>();
        var directories = new List<string>();
        var cleanup = policy is HostSessionPolicy.InternetCafe or HostSessionPolicy.Invalid;

        if (File.Exists(SessionMarkerPath))
        {
            if (!TryReadMarker(out var marker, out var markerError))
            {
                issues.Add(markerError);
                return Failed(true, false,
                    "会话标记无效，无法核对归属，未清理任何文件。", issues);
            }
            if (marker.SessionId.Length > 0 &&
                !string.Equals(marker.SessionId, _sessionId, StringComparison.Ordinal))
            {
                issues.Add("会话标记属于另一实例，拒绝删除其标记或清理其数据。");
                return Failed(true, false,
                    "会话标记归属不符，安全退出已拒绝。", issues);
            }
        }

        if (policy == HostSessionPolicy.InternetCafe)
            CleanCatalogData(AppDataCatalog.InternetCafeCleanupEntries, files, directories, issues);
        else if (policy == HostSessionPolicy.Invalid)
            CleanCatalogData(AppDataCatalog.RestrictedCleanupEntries, files, directories, issues);

        if (issues.Count == 0)
            TryDeleteMarker(issues);

        if (issues.Count > 0)
            return Failed(true, cleanup,
                "安全退出未完成，会话标记已保留，以便下次启动重试。", issues, files, directories);

        _sessionId = string.Empty;
        return Ok(false, cleanup, policy switch
        {
            HostSessionPolicy.InternetCafe => "网吧模式安全退出完成：已清理凭据与会话文件。",
            HostSessionPolicy.Invalid => "受限模式安全退出完成：已清理凭据类文件，历史与航程记录保留。",
            _ => "已结束当前会话。"
        }, files, directories);
    }

    /// <summary>
    /// Called at startup before opening any history/flight stores. If the
    /// previous session marker belongs to a dead process and that session was
    /// an internet-cafe session, the known credential/session files are
    /// removed. A marker whose process is still alive is left alone.
    /// </summary>
    public HostSafeExitResult RecoverPreviousSession()
    {
        var issues = new List<string>();
        if (!File.Exists(SessionMarkerPath))
            return Ok(false, false, "没有未清理的会话标记。");

        if (!TryReadMarker(out var marker, out var markerError))
        {
            issues.Add(markerError);
            return Failed(true, false, "会话标记无效，未清理任何文件。", issues);
        }

        if (IsSameLiveProcess(marker))
            return Ok(true, false, "上一会话仍在运行，保留其会话标记。");

        var files = new List<string>();
        var directories = new List<string>();
        // The operator may switch internet-cafe mode during the session; use
        // either the persisted policy or the marker so an abnormal exit after
        // enabling the mode still cleans up on the next start. A corrupt
        // policy is restricted: credential class is cleaned, records kept.
        var policy = LoadPolicy(out _);
        var cafeCleanup = marker.InternetCafeMode || policy == HostSessionPolicy.InternetCafe;
        var restrictedCleanup = !cafeCleanup && policy == HostSessionPolicy.Invalid;
        var cleanup = cafeCleanup || restrictedCleanup;
        if (cafeCleanup)
            CleanCatalogData(AppDataCatalog.InternetCafeCleanupEntries, files, directories, issues);
        else if (restrictedCleanup)
            CleanCatalogData(AppDataCatalog.RestrictedCleanupEntries, files, directories, issues);

        if (issues.Count == 0)
            TryDeleteMarker(issues);

        if (issues.Count > 0)
            return Failed(true, cleanup,
                "上一会话清理未完成，会话标记已保留。", issues, files, directories);

        return Ok(true, cleanup, cafeCleanup
            ? "已清理异常退出会话的凭据与会话文件。"
            : restrictedCleanup
                ? "会话策略损坏（受限模式）：已清理异常退出会话的凭据类文件，历史与航程记录保留。"
                : "上一会话为家庭模式，未删除持久数据。",
            files, directories);
    }

    /// <summary>Compatibility wrapper; new code should use <see cref="LoadPolicy"/>.</summary>
    public bool LoadInternetCafeMode(out string message) =>
        LoadPolicy(out message) == HostSessionPolicy.InternetCafe;

    /// <summary>
    /// Reads the persisted session policy. Missing file = Home (first run).
    /// Any unreadable/corrupt/oversized/unknown-field policy = Invalid
    /// (restricted, fail-closed) with an explanatory message; it is never
    /// silently downgraded to Home.
    /// </summary>
    public HostSessionPolicy LoadPolicy(out string message)
    {
        message = string.Empty;
        if (!File.Exists(PolicyPath))
            return HostSessionPolicy.Home;

        try
        {
            var info = new FileInfo(PolicyPath);
            if (info.Length > 4096)
            {
                message = "会话策略文件超过大小上限，按受限模式处理（禁自动/记住登录、退出清凭据）。";
                return HostSessionPolicy.Invalid;
            }

            var json = File.ReadAllText(PolicyPath, Encoding.UTF8);
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 4
            });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("会话策略根节点必须为对象。");

            var names = new HashSet<string>(StringComparer.Ordinal);
            var schemaVersion = 0;
            var internetCafeMode = false;
            var hasMode = false;
            foreach (var property in root.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new InvalidDataException("会话策略包含重复属性。");

                switch (property.Name)
                {
                    case "schemaVersion":
                        if (property.Value.ValueKind != JsonValueKind.Number
                            || !property.Value.TryGetInt32(out schemaVersion))
                            throw new InvalidDataException("会话策略版本无效。");
                        break;
                    case "internetCafeMode":
                        if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                            throw new InvalidDataException("网吧模式字段必须为布尔值。");
                        internetCafeMode = property.Value.GetBoolean();
                        hasMode = true;
                        break;
                    default:
                        throw new InvalidDataException($"会话策略包含未知字段：{property.Name}");
                }
            }

            if (schemaVersion != PolicySchemaVersion || !hasMode)
                throw new InvalidDataException("会话策略版本或字段不完整。");

            return internetCafeMode ? HostSessionPolicy.InternetCafe : HostSessionPolicy.Home;
        }
        catch (Exception error) when (IsFileError(error) || error is JsonException or InvalidDataException)
        {
            message = $"读取会话策略失败，按受限模式处理（禁自动/记住登录、退出清凭据、保留历史记录）：{error.Message}";
            return HostSessionPolicy.Invalid;
        }
    }

    public HostSafeExitResult SaveInternetCafeMode(bool internetCafeMode)
    {
        var issues = new List<string>();
        try
        {
            Directory.CreateDirectory(ApplicationDirectory);
            var json = JsonSerializer.Serialize(new
            {
                schemaVersion = PolicySchemaVersion,
                internetCafeMode
            });
            var temporary = PolicyPath + ".tmp";
            File.WriteAllText(temporary, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporary, PolicyPath, overwrite: true);
        }
        catch (Exception error) when (IsFileError(error))
        {
            issues.Add($"写入会话策略失败：{error.Message}");
            return Failed(false, false, "无法保存网吧模式设置。", issues);
        }

        return Ok(false, false, internetCafeMode ? "已启用网吧模式：退出时清理凭据与会话文件。" : "已关闭网吧模式：退出时保留本地数据。");
    }

    /// <summary>
    /// Deletes exactly the catalog entries given (derived from
    /// <see cref="AppDataCatalog"/>), plus each file's ".tmp" write residue
    /// so an interrupted atomic write cannot leave credential content behind.
    /// </summary>
    private void CleanCatalogData(
        IReadOnlyList<AppDataEntry> entries,
        List<string> removedFiles,
        List<string> removedDirectories,
        List<string> issues)
    {
        foreach (var entry in entries)
        {
            if (entry.IsDirectory)
            {
                DeleteDirectory(entry.RelativePath, removedDirectories, issues);
            }
            else
            {
                DeleteFile(entry.RelativePath, removedFiles, issues);
                DeleteFile(entry.RelativePath + ".tmp", removedFiles, issues);
            }
        }
    }

    private void DeleteFile(string relativePath, List<string> removed, List<string> issues)
    {
        var fullPath = ResolveChild(relativePath);
        if (!File.Exists(fullPath))
            return;

        try
        {
            var attributes = File.GetAttributes(fullPath);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                issues.Add($"跳过重解析点文件：{relativePath}");
                return;
            }

            if ((attributes & FileAttributes.ReadOnly) != 0)
                File.SetAttributes(fullPath, attributes & ~FileAttributes.ReadOnly);
            File.Delete(fullPath);
            removed.Add(relativePath);
        }
        catch (Exception error) when (IsFileError(error))
        {
            issues.Add($"无法删除 {relativePath}：{error.Message}");
        }
    }

    private void DeleteDirectory(string relativePath, List<string> removed, List<string> issues)
    {
        var fullPath = ResolveChild(relativePath);
        if (!Directory.Exists(fullPath))
            return;

        try
        {
            var attributes = File.GetAttributes(fullPath);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                issues.Add($"跳过重解析点目录：{relativePath}");
                return;
            }

            foreach (var child in Directory.EnumerateFileSystemEntries(fullPath))
            {
                var childName = Path.GetFileName(child);
                var childRelative = relativePath + "/" + childName;
                var childAttributes = File.GetAttributes(child);
                if ((childAttributes & FileAttributes.ReparsePoint) != 0)
                {
                    issues.Add($"跳过重解析点：{childRelative}");
                    continue;
                }

                if ((childAttributes & FileAttributes.Directory) != 0)
                    DeleteDirectory(childRelative, removed, issues);
                else
                    DeleteFile(childRelative, removed, issues);
            }

            if (!Directory.EnumerateFileSystemEntries(fullPath).Any())
            {
                Directory.Delete(fullPath, recursive: false);
                removed.Add(relativePath);
            }
            else
            {
                issues.Add($"目录仍包含未清理内容：{relativePath}");
            }
        }
        catch (Exception error) when (IsFileError(error))
        {
            issues.Add($"无法删除目录 {relativePath}：{error.Message}");
        }
    }

    private string ResolveChild(string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(ApplicationDirectory, relativePath));
        var root = ApplicationDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(root, StringComparison.Ordinal))
            throw new InvalidOperationException("清理路径不在应用数据目录内。");
        return fullPath;
    }

    private void TryDeleteMarker(List<string> issues)
    {
        // Interrupted atomic-write residue of the marker itself.
        DeleteFile(SessionMarkerFileName + ".tmp", new List<string>(), issues);
        if (!File.Exists(SessionMarkerPath))
            return;

        try
        {
            var attributes = File.GetAttributes(SessionMarkerPath);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                issues.Add("会话标记为重解析点，未删除。");
                return;
            }

            File.Delete(SessionMarkerPath);
        }
        catch (Exception error) when (IsFileError(error))
        {
            issues.Add($"无法删除会话标记：{error.Message}");
        }
    }

    private bool IsSameLiveProcess(SessionMarker marker)
    {
        var actualStart = _processStartedAtUtc(marker.ProcessId);
        if (actualStart is null)
            return false;

        return Math.Abs((actualStart.Value.ToUniversalTime() - marker.ProcessStartedAtUtc).TotalSeconds) <= 2;
    }

    private bool TryReadMarker(out SessionMarker marker, out string error)
    {
        marker = new SessionMarker(false, 0, DateTimeOffset.MinValue, string.Empty);
        error = string.Empty;
        try
        {
            var info = new FileInfo(SessionMarkerPath);
            if (info.Length > 4096)
            {
                error = "会话标记超过大小上限。";
                return false;
            }

            var json = File.ReadAllText(SessionMarkerPath, Encoding.UTF8);
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 4
            });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                error = "会话标记根节点必须为对象。";
                return false;
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            var schemaVersion = 0;
            var internetCafeMode = false;
            var hasMode = false;
            var processId = 0;
            var sessionId = string.Empty;
            DateTimeOffset? processStartedAtUtc = null;
            foreach (var property in root.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    error = "会话标记包含重复属性。";
                    return false;
                }

                switch (property.Name)
                {
                    case "schemaVersion":
                        if (property.Value.ValueKind != JsonValueKind.Number
                            || !property.Value.TryGetInt32(out schemaVersion))
                        {
                            error = "会话标记版本无效。";
                            return false;
                        }
                        break;
                    case "internetCafeMode":
                        if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                        {
                            error = "会话标记网吧模式字段无效。";
                            return false;
                        }
                        internetCafeMode = property.Value.GetBoolean();
                        hasMode = true;
                        break;
                    case "sessionId":
                        if (property.Value.ValueKind != JsonValueKind.String)
                        {
                            error = "会话标记会话编号无效。";
                            return false;
                        }
                        sessionId = property.Value.GetString() ?? string.Empty;
                        if (sessionId.Length is 0 or > 64 ||
                            sessionId.Any(ch => !Uri.IsHexDigit(ch)))
                        {
                            error = "会话标记会话编号无效。";
                            return false;
                        }
                        break;
                    case "processId":
                        if (property.Value.ValueKind != JsonValueKind.Number
                            || !property.Value.TryGetInt32(out processId) || processId <= 0)
                        {
                            error = "会话标记进程编号无效。";
                            return false;
                        }
                        break;
                    case "processStartedAtUtc":
                        if (property.Value.ValueKind != JsonValueKind.String
                            || !DateTimeOffset.TryParse(property.Value.GetString(),
                                CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var started))
                        {
                            error = "会话标记进程启动时间无效。";
                            return false;
                        }
                        processStartedAtUtc = started;
                        break;
                    default:
                        error = $"会话标记包含未知字段：{property.Name}";
                        return false;
                }
            }

            // Schema 1 markers (pre-sessionId) remain readable for recovery;
            // schema 2 must carry a session id for ownership verification.
            if (schemaVersion is not (1 or SessionSchemaVersion) || !hasMode
                || processStartedAtUtc is null
                || (schemaVersion == SessionSchemaVersion && sessionId.Length == 0))
            {
                error = "会话标记字段不完整或版本不受支持。";
                return false;
            }

            marker = new SessionMarker(internetCafeMode, processId, processStartedAtUtc.Value, sessionId);
            return true;
        }
        catch (Exception error2) when (IsFileError(error2) || error2 is JsonException or InvalidDataException)
        {
            error = $"读取会话标记失败：{error2.Message}";
            return false;
        }
    }

    private static DateTimeOffset? TryGetProcessStartTimeUtc(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static bool IsFileError(Exception error) =>
        error is IOException or UnauthorizedAccessException or ArgumentException
            or InvalidDataException or NotSupportedException or SecurityException;

    private static HostSafeExitResult Ok(
        bool hadSession,
        bool cleanedUp,
        string message,
        IReadOnlyList<string>? files = null,
        IReadOnlyList<string>? directories = null) =>
        new(true, hadSession, cleanedUp, message,
            files ?? Array.Empty<string>(), directories ?? Array.Empty<string>(),
            Array.Empty<string>());

    private static HostSafeExitResult Failed(
        bool hadSession,
        bool cleanedUp,
        string message,
        IReadOnlyList<string> issues,
        IReadOnlyList<string>? files = null,
        IReadOnlyList<string>? directories = null) =>
        new(false, hadSession, cleanedUp, message,
            files ?? Array.Empty<string>(), directories ?? Array.Empty<string>(), issues);

    private sealed record SessionMarker(
        bool InternetCafeMode,
        int ProcessId,
        DateTimeOffset ProcessStartedAtUtc,
        string SessionId);
}
