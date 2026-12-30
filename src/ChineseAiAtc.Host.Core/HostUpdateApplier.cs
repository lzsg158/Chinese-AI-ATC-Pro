using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace ChineseAiAtc.Host.Core;

public sealed record HostUpdateApplyResult(bool Started, string Message);

/// <summary>
/// One-click update apply (user-confirmed only, never silent): downloads the
/// unified ZIP over HTTPS, verifies SHA-256 against the feed, extracts with
/// zip-slip protection, verifies package-manifest.json and required files,
/// then hands off to a PowerShell script that waits for this process to
/// exit, copies package files over the install directory (never deleting
/// extra files, so user data/settings in the install folder survive; app
/// data under LocalAppData is untouched) and restarts the Host. Any failure
/// aborts before touching the install directory (fail-closed).
/// </summary>
public sealed class HostUpdateApplier
{
    private const long MaximumPackageBytes = 512L * 1024 * 1024;
    private static readonly string[] RequiredEntries =
    {
        "ChineseAiAtc.Host.exe", "ChineseAiAtc.Host.dll",
        "bridge/ChineseAiAtcBridge.exe", "package-manifest.json"
    };

    private readonly Func<string, CancellationToken, Task<byte[]>> _download;

    public HostUpdateApplier(Func<string, CancellationToken, Task<byte[]>>? download = null) =>
        _download = download ?? DownloadHttpsAsync;

    public async Task<HostUpdateApplyResult> DownloadVerifyAndStageAsync(
        HostUpdateCheckResult update, string installDirectory, int currentProcessId,
        Action<string>? progress = null, CancellationToken cancellationToken = default)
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
        try
        {
            progress?.Invoke($"正在下载新版本 {update.TargetVersion}…");
            var bytes = await _download(update.InstallerUrl, cancellationToken)
                .ConfigureAwait(false);
            if (bytes.Length == 0 || bytes.Length > MaximumPackageBytes)
                return new(false, "更新包大小异常，已取消更新，当前版本未受影响。");
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (!string.Equals(hash, update.Sha256, StringComparison.OrdinalIgnoreCase))
                return new(false, "更新包 SHA-256 与清单不一致，已拒绝更新，当前版本未受影响。");

            progress?.Invoke("校验通过，正在解压…");
            Directory.CreateDirectory(staging);
            ExtractSafely(bytes, staging);
            foreach (var required in RequiredEntries)
            {
                var path = Path.Combine(staging,
                    required.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(path) || new FileInfo(path).Length == 0)
                    return new(false, $"更新包缺少 {required}，已取消更新，当前版本未受影响。");
            }

            var scriptPath = Path.Combine(staging, "apply-update.ps1");
            File.WriteAllText(scriptPath,
                BuildApplyScript(staging, installDirectory, currentProcessId),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            progress?.Invoke("准备完成，软件将关闭、替换文件并自动重启…");
            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            return new(true, $"正在更新到 {update.TargetVersion}，软件即将重启。");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                                       or IOException or InvalidDataException
                                       or UnauthorizedAccessException
                                       or System.ComponentModel.Win32Exception)
        {
            return new(false, $"更新失败：{ex.Message}；当前版本未受影响。");
        }
    }

    public static void ExtractSafely(byte[] zipBytes, string destination)
    {
        var root = Path.GetFullPath(destination);
        using var archive = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
                continue;
            var target = Path.GetFullPath(Path.Combine(root,
                entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"更新包含越界路径：{entry.FullName}");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var source = entry.Open();
            using var file = File.Create(target);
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
            $log = Join-Path $env:LOCALAPPDATA 'ChineseAiAtcPro\update.log'
            try {
                New-Item -ItemType Directory -Path (Split-Path $log) -Force | Out-Null
                # Wait for the old Host (and its Bridge child) to exit.
                try { Wait-Process -Id {{processId}} -Timeout 60 -ErrorAction Stop } catch {}
                Get-Process ChineseAiAtcBridge -ErrorAction SilentlyContinue |
                    Stop-Process -Force -ErrorAction SilentlyContinue
                Start-Sleep -Seconds 1
                # Copy package files over the install dir; never delete extra
                # files so user data/settings placed there are preserved.
                Get-ChildItem -LiteralPath $staging -Recurse -File |
                    Where-Object { $_.Name -ne 'apply-update.ps1' } |
                    ForEach-Object {
                        $relative = $_.FullName.Substring($staging.Length).TrimStart('\')
                        $target = Join-Path $install $relative
                        New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
                        Copy-Item -LiteralPath $_.FullName -Destination $target -Force
                    }
                "$(Get-Date -Format o) update applied" | Add-Content $log
            } catch {
                "$(Get-Date -Format o) update failed: $($_.Exception.Message)" |
                    Add-Content $log -ErrorAction SilentlyContinue
            } finally {
                Start-Process -FilePath (Join-Path $install 'ChineseAiAtc.Host.exe') `
                    -WorkingDirectory $install
            }
            """;
    }

    private static async Task<byte[]> DownloadHttpsAsync(string url, CancellationToken ct)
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
        return await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }
}
