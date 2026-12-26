using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Minimal storage-neutral contract for optional cloud backup. A real cloud adapter (for
/// example a provider SDK or an authorized sync folder) can implement it later; the service
/// and local directory transport are fully usable offline.
/// </summary>
public interface ICloudBackupTransport
{
    Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default);
    Task<CloudBackupUploadResult> UploadAsync(
        string remoteName,
        ReadOnlyMemory<byte> content,
        bool overwrite = false,
        CancellationToken cancellationToken = default);
    Task<byte[]?> DownloadAsync(string remoteName, CancellationToken cancellationToken = default);
    Task<bool> DeleteAsync(string remoteName, CancellationToken cancellationToken = default);
}

/// <summary>
/// Offline-capable transport that stores backup exports in an operator-selected local or
/// synced folder. Names are restricted to a single safe file name and the transport never
/// deletes anything outside its own directory. This is not a cloud provider integration and
/// does not claim that a cloud copy or sync succeeded.
/// </summary>
public sealed class LocalDirectoryCloudBackupTransport : ICloudBackupTransport
{
    public LocalDirectoryCloudBackupTransport(string directoryPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directoryPath);
        DirectoryPath = Path.GetFullPath(directoryPath);
    }

    public string DirectoryPath { get; }

    public Task<IReadOnlyList<string>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Directory.Exists(DirectoryPath))
            return Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
        var names = Directory.EnumerateFiles(DirectoryPath, "*.json", SearchOption.TopDirectoryOnly)
            .Select(Path.GetFileName)
            .Where(name => !string.IsNullOrEmpty(name) && CloudBackupNaming.IsSafeName(name!))
            .Cast<string>()
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        return Task.FromResult<IReadOnlyList<string>>(names);
    }

    public async Task<CloudBackupUploadResult> UploadAsync(
        string remoteName,
        ReadOnlyMemory<byte> content,
        bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        if (!CloudBackupNaming.IsSafeName(remoteName))
            return new CloudBackupUploadResult { Message = "备份文件名无效。" };
        var path = Path.Combine(DirectoryPath, remoteName);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(DirectoryPath);
            if (File.Exists(path) && !overwrite)
                return new CloudBackupUploadResult { Message = "备份文件已存在且未允许覆盖。" };
            await using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None,
                bufferSize: 81920, useAsync: true);
            await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            return new CloudBackupUploadResult { Succeeded = true, RemoteName = remoteName, Message = "已写入备份位置。" };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (IOException)
        {
            return new CloudBackupUploadResult { Message = "写入备份位置失败（磁盘或权限问题）。" };
        }
        catch (UnauthorizedAccessException)
        {
            return new CloudBackupUploadResult { Message = "无权写入备份位置。" };
        }
    }

    public Task<byte[]?> DownloadAsync(string remoteName, CancellationToken cancellationToken = default)
    {
        if (!CloudBackupNaming.IsSafeName(remoteName))
            return Task.FromResult<byte[]?>(null);
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(DirectoryPath, remoteName);
        if (!File.Exists(path))
            return Task.FromResult<byte[]?>(null);
        try
        {
            var bytes = File.ReadAllBytes(path);
            return Task.FromResult<byte[]?>(bytes);
        }
        catch (IOException)
        {
            return Task.FromResult<byte[]?>(null);
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult<byte[]?>(null);
        }
    }

    public Task<bool> DeleteAsync(string remoteName, CancellationToken cancellationToken = default)
    {
        if (!CloudBackupNaming.IsSafeName(remoteName))
            return Task.FromResult(false);
        cancellationToken.ThrowIfCancellationRequested();
        var path = Path.Combine(DirectoryPath, remoteName);
        if (!File.Exists(path))
            return Task.FromResult(false);
        try
        {
            File.Delete(path);
            return Task.FromResult(true);
        }
        catch (IOException)
        {
            return Task.FromResult(false);
        }
        catch (UnauthorizedAccessException)
        {
            return Task.FromResult(false);
        }
    }
}

/// <summary>Deterministic safe naming shared by the backup service and transports.</summary>
public static class CloudBackupNaming
{
    public const string Prefix = "flight-";
    public const string Suffix = ".json";

    public static bool IsSafeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 160)
            return false;
        if (!name.StartsWith(Prefix, StringComparison.Ordinal)
            || !name.EndsWith(Suffix, StringComparison.Ordinal))
            return false;
        if (name.Contains('/') || name.Contains('\\') || name.Contains(':') || name.Contains("..", StringComparison.Ordinal))
            return false;
        foreach (var ch in name)
        {
            if (!(ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '_' or '.'))
                return false;
        }
        return true;
    }

    public static string SafeFlightId(string flightId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(flightId);
        var trimmed = flightId.Trim();
        var chars = trimmed.Select(ch =>
            ch is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '_' ? ch : '_').ToArray();
        var safe = new string(chars);
        if (safe.Length > 64)
            safe = safe[..64];
        return safe.Length == 0 ? "flight" : safe;
    }

    public static string BuildName(string flightId, DateTimeOffset utcNow) =>
        Prefix + SafeFlightId(flightId) + "-" + utcNow.UtcDateTime.ToString("yyyyMMdd'T'HHmmssfff'Z'")
        + Suffix;

    public static bool BelongsToFlight(string remoteName, string flightId)
    {
        var prefix = Prefix + SafeFlightId(flightId) + "-";
        return IsSafeName(remoteName) && remoteName.StartsWith(prefix, StringComparison.Ordinal);
    }
}
