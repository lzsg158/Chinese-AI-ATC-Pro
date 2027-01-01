using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ChineseAiAtc.Host.Core;

public sealed record HostUpdateApplyResult(bool Started, string Message);

/// <summary>自动更新阶段。</summary>
public enum HostUpdateStage
{
    Preparing = 0,
    Downloading = 1,
    Verifying = 2,
    Extracting = 3,
    Validating = 4,
    Staging = 5
}

/// <summary>自动更新进度（下载阶段带已下载字节、总字节、速度；其他阶段 BytesDownloaded 为 0）。</summary>
public sealed record HostUpdateProgress(
    HostUpdateStage Stage,
    long BytesDownloaded,
    long? TotalBytes,
    double? BytesPerSecond,
    string Message)
{
    public double? Fraction => TotalBytes is > 0
        ? Math.Clamp((double)BytesDownloaded / TotalBytes.Value, 0d, 1d)
        : null;
}

/// <summary>
/// One-click update apply (user-confirmed only, never silent): downloads the
/// unified ZIP over HTTPS, verifies SHA-256 against the feed, extracts with
/// zip-slip protection, verifies package-manifest.json and required files,
/// then hands off to a PowerShell script that waits for this process to
/// exit, copies package files over the install directory (never deleting
/// extra files, so user data/settings in the install folder survive; app
/// data under LocalAppData is untouched) and restarts the Host. Preflight failures never touch the installation; a failed copy rolls
/// back touched files before restarting the old Host.
/// </summary>
public sealed class HostUpdateApplier
{
    private const long MaximumPackageBytes = 512L * 1024 * 1024;
    private static readonly IReadOnlyList<string> RequiredEntries =
        HostUnifiedPackageManifestBuilder.RequiredRelativePaths
            .Append(HostUnifiedPackageManifestBuilder.ManifestFileName).ToArray();

    private readonly Func<string, CancellationToken, Task<byte[]>> _download;
    private readonly Func<string, Action<long, long?>, CancellationToken, Task<byte[]>>? _downloadStream;

    public HostUpdateApplier(
        Func<string, CancellationToken, Task<byte[]>>? download = null,
        Func<string, Action<long, long?>, CancellationToken, Task<byte[]>>? downloadStream = null)
    {
        _download = download ?? DownloadHttpsAsync;
        _downloadStream = downloadStream ?? (download is null ? DownloadHttpsStreamingAsync : null);
    }

    public async Task<HostUpdateApplyResult> DownloadVerifyAndStageAsync(
        HostUpdateCheckResult update, string installDirectory, int currentProcessId,
        Action<string>? progress = null, Action<HostUpdateProgress>? progressReport = null,
        CancellationToken cancellationToken = default)
    {
        if (update.Status != HostUpdateStatus.UpdateAvailable ||
            string.IsNullOrWhiteSpace(update.InstallerUrl) ||
            string.IsNullOrWhiteSpace(update.Sha256) ||
            string.IsNullOrWhiteSpace(update.TargetVersion))
            return new(false, "没有可应用的新版本，已取消更新。");
        if (!update.InstallerUrl.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            return new(false, "该更新不是一体包 ZIP，请手动下载安装程序；未做任何更改。");
        if (string.IsNullOrWhiteSpace(installDirectory) || !Directory.Exists(installDirectory))
            return new(false, "找不到当前安装目录，已取消更新。");

        var staging = Path.Combine(Path.GetTempPath(),
            "ChineseAiAtcPro-update-" + Guid.NewGuid().ToString("N"));
        var handedOff = false;
        try
        {
            var downloadWatch = Stopwatch.StartNew();
            var reportedBytes = -1L;
            long? knownTotal = null;
            var smoothedSpeed = 0d;
            var speedSamples = 0;
            var lastReportedAt = TimeSpan.Zero;
            var lastReportedBytes = 0L;
            var streaming = false;

            void ReportStage(HostUpdateStage stage, string message)
            {
                progress?.Invoke(message);
                progressReport?.Invoke(new HostUpdateProgress(stage, 0, null, null, message));
            }

            void ReportDownload(long bytes, long? totalBytes, bool force)
            {
                if (totalBytes is { } t) knownTotal = t;
                if (bytes == reportedBytes) return;
                var elapsed = downloadWatch.Elapsed;
                if (!force && (elapsed - lastReportedAt).TotalMilliseconds < 200) return;
                var deltaSeconds = (elapsed - lastReportedAt).TotalSeconds;
                if (deltaSeconds > 0)
                {
                    var instant = (bytes - lastReportedBytes) / deltaSeconds;
                    if (instant >= 0)
                    {
                        smoothedSpeed = speedSamples == 0 ? instant : smoothedSpeed * 0.6 + instant * 0.4;
                        speedSamples++;
                    }
                }
                lastReportedAt = elapsed;
                lastReportedBytes = bytes;
                reportedBytes = bytes;
                streaming = true;
                progressReport?.Invoke(new HostUpdateProgress(
                    HostUpdateStage.Downloading, bytes, knownTotal,
                    speedSamples > 0 ? smoothedSpeed : null,
                    FormatDownloadProgress(bytes, knownTotal, speedSamples > 0 ? smoothedSpeed : null)));
            }

            ReportStage(HostUpdateStage.Preparing, $"正在下载新版本 {update.TargetVersion}…");
            byte[] bytes;
            if (_downloadStream is not null)
            {
                bytes = await _downloadStream(update.InstallerUrl,
                    (downloaded, total) => ReportDownload(downloaded, total, force: false),
                    cancellationToken).ConfigureAwait(false);
            }
            else
            {
                bytes = await _download(update.InstallerUrl, cancellationToken)
                    .ConfigureAwait(false);
            }
            if (bytes.Length == 0 || bytes.Length > MaximumPackageBytes)
                return new(false, "更新包大小异常，已取消更新，当前版本未受影响。");
            ReportDownload(bytes.Length, bytes.Length, force: true);
            if (!streaming && progressReport is not null)
            {
                // 自定义下载委托不提供中间进度；至少给出一份完成时的平均值。
                var seconds = Math.Max(downloadWatch.Elapsed.TotalSeconds, 0.001);
                progressReport(new HostUpdateProgress(
                    HostUpdateStage.Downloading, bytes.Length, bytes.Length,
                    bytes.Length / seconds,
                    FormatDownloadProgress(bytes.Length, bytes.Length, bytes.Length / seconds)));
            }
            ReportStage(HostUpdateStage.Verifying, "下载完成，正在校验更新包 SHA-256…");
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (!string.Equals(hash, update.Sha256, StringComparison.OrdinalIgnoreCase))
                return new(false, "更新包 SHA-256 与清单不一致，已拒绝更新，当前版本未受影响。");

            ReportStage(HostUpdateStage.Extracting, "校验通过，正在解压…");
            var payload = Path.Combine(staging, "payload");
            Directory.CreateDirectory(payload);
            ExtractSafely(bytes, payload);
            ReportStage(HostUpdateStage.Validating, "正在核对更新包清单与文件…");
            foreach (var required in RequiredEntries)
            {
                var path = Path.Combine(payload,
                    required.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(path) || new FileInfo(path).Length == 0)
                    return new(false, $"更新包缺少 {required}，已取消更新，当前版本未受影响。");
            }

            ValidateExtractedManifest(payload, update.TargetVersion);
            var scriptPath = Path.Combine(staging, "apply-update.ps1");
            File.WriteAllText(scriptPath,
                BuildApplyScript(payload, installDirectory, currentProcessId),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            ReportStage(HostUpdateStage.Staging, "准备完成，软件将关闭、替换文件并自动重启…");
            using var updater = Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (updater is null)
                return new(false, "无法启动更新程序，当前版本未受影响。");
            handedOff = true;
            return new(true, $"正在更新到 {update.TargetVersion}，软件即将重启。");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                                       or IOException or InvalidDataException or JsonException
                                       or InvalidOperationException or ArgumentException
                                       or UnauthorizedAccessException
                                       or System.ComponentModel.Win32Exception)
        {
            return new(false, $"更新失败：{ex.Message}；当前版本未受影响。");
        }
        finally
        {
            if (!handedOff)
            {
                try { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    public static void ValidateExtractedManifest(string directory, string expectedVersion)
    {
        var manifest = JsonSerializer.Deserialize<HostUnifiedPackageManifest>(
            File.ReadAllText(Path.Combine(directory, HostUnifiedPackageManifestBuilder.ManifestFileName)),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (manifest is null || manifest.SchemaVersion != 1 ||
            manifest.PackageId != HostUnifiedPackageManifestBuilder.PackageId ||
            manifest.Version != expectedVersion || manifest.Target != "win-x64" ||
            manifest.HostExecutable != HostUnifiedPackageManifestBuilder.HostExecutableRelativePath ||
            manifest.BridgeExecutable != HostUnifiedPackageManifestBuilder.BridgeExecutableRelativePath ||
            manifest.Files is null || string.IsNullOrWhiteSpace(manifest.CommitSha))
            throw new InvalidDataException("更新包版本或清单身份不匹配。");
        var actual = HostUnifiedPackageManifestBuilder.Build(directory, expectedVersion,
            manifest.CommitSha, DateTimeOffset.UtcNow);
        var declared = manifest.Files.ToDictionary(row => row.RelativePath, StringComparer.OrdinalIgnoreCase);
        if (actual.Files.Count != declared.Count || actual.Files.Any(row =>
                !declared.TryGetValue(row.RelativePath, out var entry) || row.Bytes != entry.Bytes ||
                !string.Equals(row.Sha256, entry.Sha256, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("更新包文件清单或文件哈希不匹配。");
    }

    public static void ExtractSafely(byte[] zipBytes, string destination)
    {
        var root = Path.GetFullPath(destination);
        using var archive = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long totalBytes = 0;
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
                continue;
            totalBytes += entry.Length;
            var parts = entry.FullName.Split('/');
            if (totalBytes > 2 * MaximumPackageBytes || entry.FullName.Contains('\\') ||
                parts.Any(p => p.Length == 0 || p is "." or ".." || p.Contains(':') ||
                    p.EndsWith('.') || p.EndsWith(' ')) || !seen.Add(entry.FullName))
                throw new InvalidDataException($"更新包含不安全或重复路径：{entry.FullName}");
            var target = Path.GetFullPath(Path.Combine(root,
                entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"更新包含越界路径：{entry.FullName}");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var source = entry.Open();
            using var file = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
            source.CopyTo(file);
        }
    }

    public static string BuildApplyScript(
        string staging, string installDirectory, int processId)
    {
        static string Q(string value) => "'" + value.Replace("'", "''") + "'";
        return $$"""
            $ErrorActionPreference = 'Stop'
            $staging = {{Q(staging)}}
            $install = {{Q(installDirectory)}}
            $backup = Join-Path (Split-Path $staging -Parent) ('backup-' + [guid]::NewGuid().ToString('N'))
            $log = Join-Path $env:LOCALAPPDATA 'ChineseAiAtcPro\update.log'
            $touched = [System.Collections.Generic.List[object]]::new()
            $oldExited = $false
            $rollbackOk = $true
            function Get-UpdateFileHash([string]$path) {
                # Windows PowerShell may not have the Utility module available,
                # especially on a restricted machine. Use .NET itself.
                $algorithm = [System.Security.Cryptography.SHA256]::Create()
                try {
                    $stream = [IO.File]::OpenRead($path)
                    try {
                        [BitConverter]::ToString($algorithm.ComputeHash($stream))
                    } finally { $stream.Dispose() }
                } finally { $algorithm.Dispose() }
            }
            function Assert-PlainPath([string]$path) {
                # Validate the destination and each component inside the
                # selected install root. The OS may redirect an ancestor
                # (e.g. a temporary-volume junction) outside that root.
                $current = [IO.Path]::GetFullPath($path)
                $prefix = $install + [IO.Path]::DirectorySeparatorChar
                if (!$current.Equals($install, [StringComparison]::OrdinalIgnoreCase) -and
                    !$current.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
                    throw "Destination outside installation: $current"
                }
                while ($true) {
                    if ([IO.File]::Exists($current) -or [IO.Directory]::Exists($current)) {
                        if ([IO.File]::GetAttributes($current) -band [IO.FileAttributes]::ReparsePoint) {
                            throw "Unsafe reparse point: $current"
                        }
                    }
                    if ($current.Equals($install, [StringComparison]::OrdinalIgnoreCase)) { break }
                    $current = [IO.Path]::GetDirectoryName($current)
                    if ([string]::IsNullOrEmpty($current)) { throw 'Invalid installation path' }
                }
            }
            try {
                [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($log)) | Out-Null
                # Normal Host shutdown stops its own Bridge. Never kill a
                # different installation's process or overwrite a running Host.
                if (Get-Process -Id {{processId}} -ErrorAction SilentlyContinue) {
                    try { Wait-Process -Id {{processId}} -Timeout 60 -ErrorAction Stop } catch {
                        if (Get-Process -Id {{processId}} -ErrorAction SilentlyContinue) { throw }
                    }
                }
                $oldExited = $true
                $install = [IO.Path]::GetFullPath($install).TrimEnd([char]92)
                if ($install.Length -le 2) { throw 'Refusing to update a drive root' }
                $staging = [IO.Path]::GetFullPath($staging).TrimEnd([char]92)
                $files = @(Get-ChildItem -LiteralPath $staging -Recurse -File -Force)
                if ($files.Count -eq 0) { throw 'Empty update payload' }
                # Back up every existing destination before modifying any file.
                $plan = @(
                    foreach ($file in $files) {
                        $relative = $file.FullName.Substring($staging.Length).TrimStart([char]92)
                        $target = Join-Path $install $relative
                        Assert-PlainPath $target
                        $saved = Join-Path $backup $relative
                        $exists = Test-Path -LiteralPath $target
                        if ($exists) {
                            if (![IO.File]::Exists($target)) { throw "Not a file: $target" }
                            if ([IO.File]::GetAttributes($target) -band [IO.FileAttributes]::ReadOnly) {
                                throw "Read-only destination: $target"
                            }
                            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($saved)) | Out-Null
                            [IO.File]::Copy($target, $saved, $false)
                        }
                        [pscustomobject]@{ Source=$file.FullName; Target=$target; Backup=$saved; Existed=$exists }
                    }
                )
                foreach ($entry in $plan) {
                    Assert-PlainPath $entry.Target
                    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($entry.Target)) | Out-Null
                    $touched.Add($entry)
                    [IO.File]::Copy($entry.Source, $entry.Target, $true)
                    if ((Get-UpdateFileHash $entry.Source) -ne
                        (Get-UpdateFileHash $entry.Target)) { throw "Copy verification failed: $($entry.Target)" }
                }
                "$(Get-Date -Format o) update applied" | Add-Content $log
            } catch {
                $failure = "$(Get-Date -Format o) update failed: $($_.Exception.Message); line: $($_.InvocationInfo.ScriptLineNumber); touched: $($touched.Count)"
                $failure | Add-Content $log -ErrorAction SilentlyContinue
                Write-Output $failure
                for ($i = $touched.Count - 1; $i -ge 0; $i--) {
                    $entry = $touched[$i]
                    try {
                        if ($entry.Existed) { [IO.File]::Copy($entry.Backup, $entry.Target, $true) }
                        elseif ([IO.File]::Exists($entry.Target)) {
                            [IO.File]::Delete($entry.Target)
                        }
                    } catch {
                        $rollbackOk = $false
                        "Rollback failed: $($entry.Target): $($_.Exception.Message)" | Add-Content $log -ErrorAction SilentlyContinue
                    }
                }
                if ($rollbackOk) { "Rollback complete" | Add-Content $log -ErrorAction SilentlyContinue }
            } finally {
                if ($oldExited -and $rollbackOk) {
                    Start-Process -FilePath (Join-Path $install 'ChineseAiAtc.Host.exe') `
                        -WorkingDirectory $install
                }
                if ($rollbackOk -and (Test-Path -LiteralPath $backup)) {
                    Remove-Item -LiteralPath $backup -Recurse -Force -ErrorAction SilentlyContinue
                }
            }
            """;
    }

    private static Task<byte[]> DownloadHttpsAsync(string url, CancellationToken ct) =>
        DownloadHttpsStreamingAsync(url, null, ct);

    private static async Task<byte[]> DownloadHttpsStreamingAsync(
        string url, Action<long, long?>? onProgress, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("更新地址不是 HTTPS。");
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ChineseAiAtcPro-Updater");
        using var response = await client.GetAsync(uri,
            HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaximumPackageBytes)
            throw new InvalidOperationException("更新包过大。");
        var total = response.Content.Headers.ContentLength;
        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > MaximumPackageBytes)
                throw new InvalidOperationException("更新包过大。");
            buffer.Write(chunk, 0, read);
            onProgress?.Invoke(buffer.Length, total);
        }
        onProgress?.Invoke(buffer.Length, total ?? buffer.Length);
        return buffer.ToArray();
    }

    /// <summary>下载进度一行文字：百分比（有总长时）、已下载/总长、速度。</summary>
    public static string FormatDownloadProgress(long bytes, long? totalBytes, double? bytesPerSecond)
    {
        var speed = bytesPerSecond is { } s && s > 0 ? $" · {FormatSize(s)}/s" : string.Empty;
        if (totalBytes is { } total && total > 0)
        {
            var fraction = Math.Clamp((double)bytes / total, 0d, 1d);
            return $"正在下载 {fraction * 100:F1}%（{FormatSize(bytes)} / {FormatSize(total)}）{speed}";
        }
        return $"正在下载 {FormatSize(bytes)}{speed}";
    }

    private static string FormatSize(double bytes)
    {
        const double KiB = 1024d, MiB = KiB * 1024d, GiB = MiB * 1024d;
        if (bytes >= GiB) return $"{bytes / GiB:F2} GB";
        if (bytes >= MiB) return $"{bytes / MiB:F1} MB";
        if (bytes >= KiB) return $"{bytes / KiB:F1} KB";
        return $"{bytes:F0} B";
    }
}
