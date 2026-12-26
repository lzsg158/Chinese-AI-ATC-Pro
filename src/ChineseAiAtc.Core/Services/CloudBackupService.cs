using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Opt-in backup of local flight record exports through an <see cref="ICloudBackupTransport"/>.
/// The local archive stays authoritative: backup upload failures, retention failures and
/// restore validation failures are reported without touching original records. No provider
/// credentials are read or stored here, and no network provider is claimed to be verified.
/// </summary>
public sealed class CloudBackupService
{
    private readonly FlightRecordArchive _archive;
    private readonly ICloudBackupTransport _transport;
    private readonly CloudBackupPolicy _policy;
    private readonly Func<DateTimeOffset> _utcNow;

    public CloudBackupService(
        FlightRecordArchive archive,
        ICloudBackupTransport transport,
        CloudBackupPolicy? policy = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        _archive = archive ?? throw new ArgumentNullException(nameof(archive));
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        _policy = policy ?? new CloudBackupPolicy();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    public CloudBackupPolicy Policy => _policy;

    public bool IsConfiguredValid =>
        _policy.KeepPerFlight is >= 1 and <= CloudBackupPolicy.MaximumKeepPerFlight
        && _policy.MaxUploadBytes is >= 1 and <= CloudBackupPolicy.MaximumUploadBytes;

    public async Task<IReadOnlyList<string>> ListBackupsAsync(CancellationToken cancellationToken = default) =>
        await _transport.ListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<CloudBackupResult> BackupFlightAsync(
        string flightId,
        CancellationToken cancellationToken = default)
    {
        var result = new CloudBackupResult { FlightId = flightId?.Trim() ?? string.Empty };
        if (!_policy.Enabled)
            return result with { Message = "云备份未启用（可选功能）；本地航班记录不受影响。" };
        if (!IsConfiguredValid)
            return result with { Message = "云备份策略无效：保留份数或上传大小超过允许范围。" };
        if (string.IsNullOrWhiteSpace(flightId))
            return result with { Message = "未指定要备份的航班。" };

        string? tempDirectory = null;
        try
        {
            tempDirectory = Path.Combine(Path.GetTempPath(), "ChineseAiAtcBackup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDirectory);
            var exportPath = Path.Combine(tempDirectory, "export.json");
            var export = _archive.ExportFlight(flightId.Trim(), exportPath, overwrite: true);
            if (!export.Found)
                return result with { Message = "未找到该航班记录，未上传任何内容。" };
            if (export.EventCount == 0)
                return result with { Message = "该航班没有可备份的事件。" };
            var bytes = await File.ReadAllBytesAsync(exportPath, cancellationToken).ConfigureAwait(false);
            if (bytes.Length > _policy.MaxUploadBytes)
                return result with { Message = "备份文件超过策略允许的大小上限，未上传。" };
            var remoteName = CloudBackupNaming.BuildName(flightId, _utcNow());
            var upload = await _transport.UploadAsync(remoteName, bytes, overwrite: false, cancellationToken)
                .ConfigureAwait(false);
            if (!upload.Succeeded)
                return result with { Message = "备份上传失败：" + upload.Message };
            var storedName = upload.RemoteName ?? remoteName;
            var pruned = 0;
            var pruneFailed = false;
            var names = await _transport.ListAsync(cancellationToken).ConfigureAwait(false);
            var older = names.Where(name => CloudBackupNaming.BelongsToFlight(name, flightId)
                                            && !string.Equals(name, storedName, StringComparison.Ordinal))
                .OrderByDescending(name => name, StringComparer.Ordinal)
                .Skip(_policy.KeepPerFlight - 1)
                .ToArray();
            foreach (var name in older)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (await _transport.DeleteAsync(name, cancellationToken).ConfigureAwait(false))
                    pruned++;
                else
                    pruneFailed = true;
            }
            return result with
            {
                Succeeded = true,
                RemoteName = storedName,
                Bytes = bytes.Length,
                PrunedCount = pruned,
                Message = pruneFailed
                    ? "备份已上传，但部分旧备份未能清理；本地记录未改动。"
                    : "备份已上传；本地记录未改动。"
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                           or ArgumentException or NotSupportedException
                                           or JsonException or System.Security.SecurityException)
        {
            return result with { Message = "备份失败，本地记录未改动。" };
        }
        finally
        {
            if (tempDirectory is not null)
            {
                try
                {
                    if (Directory.Exists(tempDirectory))
                        Directory.Delete(tempDirectory, recursive: true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }

    public async Task<CloudBackupRestoreResult> RestoreAsync(
        string remoteName,
        string destinationPath,
        bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        if (!_policy.Enabled)
            return new CloudBackupRestoreResult { Message = "云备份未启用（可选功能）。" };
        if (!CloudBackupNaming.IsSafeName(remoteName))
            return new CloudBackupRestoreResult { Message = "备份文件名无效。" };
        if (string.IsNullOrWhiteSpace(destinationPath))
            return new CloudBackupRestoreResult { Message = "未指定恢复目标路径。" };
        try
        {
            var destination = Path.GetFullPath(destinationPath);
            var relative = Path.GetRelativePath(_archive.DirectoryPath, destination);
            if (!Path.IsPathRooted(relative)
                && relative != ".."
                && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                return new CloudBackupRestoreResult { Message = "恢复目标不能位于本地原始记录目录内。" };
            if (File.Exists(destination) && !overwrite)
                return new CloudBackupRestoreResult { Message = "恢复目标文件已存在且未允许覆盖。" };
            var bytes = await _transport.DownloadAsync(remoteName, cancellationToken).ConfigureAwait(false);
            if (bytes is null)
                return new CloudBackupRestoreResult { Message = "备份位置中找不到该文件。" };
            if (bytes.Length == 0 || bytes.Length > _policy.MaxUploadBytes)
                return new CloudBackupRestoreResult { Message = "备份文件为空或超过大小上限。" };
            if (!IsValidExport(bytes))
                return new CloudBackupRestoreResult { Message = "备份内容不是有效的航班记录导出文件。" };
            var directory = Path.GetDirectoryName(destination);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);
            var temp = destination + ".restore-" + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await File.WriteAllBytesAsync(temp, bytes, cancellationToken).ConfigureAwait(false);
                File.Move(temp, destination, overwrite);
            }
            finally
            {
                if (File.Exists(temp))
                    File.Delete(temp);
            }
            return new CloudBackupRestoreResult
            {
                Succeeded = true,
                LocalPath = destination,
                Message = "备份已恢复到指定位置；本地原始记录未被修改。"
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                           or ArgumentException or NotSupportedException
                                           or JsonException or System.Security.SecurityException)
        {
            return new CloudBackupRestoreResult { Message = "恢复失败，本地原始记录未改动。" };
        }
    }

    private static bool IsValidExport(byte[] bytes)
    {
        try
        {
            var payload = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF
                ? bytes.AsSpan(3)
                : bytes.AsSpan();
            using var document = JsonDocument.Parse(payload.ToArray());
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return false;
            return root.TryGetProperty("kind", out var kind) && kind.ValueKind == JsonValueKind.String
                   && string.Equals(kind.GetString(), "flight-record-export", StringComparison.Ordinal)
                   && root.TryGetProperty("schemaVersion", out var schema) && schema.TryGetInt32(out var version)
                   && version == FlightRecordExportDocument.CurrentSchemaVersion
                   && root.TryGetProperty("flightId", out var flightId) && flightId.ValueKind == JsonValueKind.String
                   && !string.IsNullOrWhiteSpace(flightId.GetString());
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
