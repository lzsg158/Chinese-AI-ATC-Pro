using System.IO.Compression;
using System.Diagnostics;
using System.Security.Cryptography;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostUpdateApplierTests
{
    private static byte[] Zip(params (string Name, string Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var writer = new StreamWriter(archive.CreateEntry(name).Open());
                writer.Write(content);
            }
        }
        return stream.ToArray();
    }

    private static HostUpdateCheckResult Update(byte[] zip, string? sha = null) => new(
        HostUpdateStatus.UpdateAvailable, "new",
        "0.2.0",
        "https://github.com/lzsg158/Chinese-AI-ATC-Pro/releases/download/v0.2.0/ChineseAiAtcPro-0.2.0-win-x64.zip",
        sha ?? Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant());

    [TestMethod]
    public void DefaultFeed_IsGitHubReleasesLatest()
    {
        StringAssert.Contains(HostUpdateLinkage.DefaultFeedUrl,
            "github.com/lzsg158/Chinese-AI-ATC-Pro/releases/latest/download/update-feed.json");
    }

    [TestMethod]
    public void UnifiedZipFeed_Accepted_WrongVersionZipRejected()
    {
        var linkage = new HostUpdateLinkage("0.1.0", HostUpdateLinkage.DefaultFeedUrl);
        var sha = new string('a', 64);
        var ok = $$"""{"schemaVersion":1,"productId":"ChineseAiAtcPro","version":"0.2.0","url":"https://github.com/lzsg158/Chinese-AI-ATC-Pro/releases/download/v0.2.0/ChineseAiAtcPro-0.2.0-win-x64.zip","sha256":"{{sha}}"}""";
        Assert.AreEqual(HostUpdateStatus.UpdateAvailable, linkage.EvaluateFeed(ok).Status);
        var wrong = ok.Replace("ChineseAiAtcPro-0.2.0", "ChineseAiAtcPro-9.9.9");
        Assert.AreEqual(HostUpdateStatus.Rejected, linkage.EvaluateFeed(wrong).Status);
    }

    [TestMethod]
    public async Task HashMismatch_FailsClosed()
    {
        var zip = Zip(("ChineseAiAtc.Host.exe", "x"));
        var applier = new HostUpdateApplier((_, _) => Task.FromResult(zip));
        var result = await applier.DownloadVerifyAndStageAsync(
            Update(zip, new string('0', 64)), Path.GetTempPath(), 1);
        Assert.IsFalse(result.Started);
        StringAssert.Contains(result.Message, "SHA-256");
    }

    [TestMethod]
    public async Task MissingRequiredEntry_FailsClosed()
    {
        var zip = Zip(("readme.txt", "x"));
        var applier = new HostUpdateApplier((_, _) => Task.FromResult(zip));
        var result = await applier.DownloadVerifyAndStageAsync(
            Update(zip), Path.GetTempPath(), 1);
        Assert.IsFalse(result.Started);
        StringAssert.Contains(result.Message, "缺少");
    }

    [TestMethod]
    public void ZipSlip_Rejected()
    {
        var zip = Zip(("../evil.exe", "x"));
        var destination = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(destination);
        try
        {
            Assert.ThrowsException<InvalidDataException>(
                () => HostUpdateApplier.ExtractSafely(zip, destination));
        }
        finally { Directory.Delete(destination, recursive: true); }
    }

    [TestMethod]
    public void ApplyScript_PreservesUserFilesAndRestarts()
    {
        var script = HostUpdateApplier.BuildApplyScript(
            @"C:\Temp\stage", @"C:\Apps\ATC", 1234);
        StringAssert.Contains(script, "Wait-Process -Id 1234");
        StringAssert.Contains(script, "[IO.File]::Copy");
        StringAssert.Contains(script, "[System.Security.Cryptography.SHA256]::Create()");
        Assert.IsFalse(script.Contains("Get-FileHash"));
        Assert.IsFalse(script.Contains("Remove-Item -LiteralPath $install"));
        StringAssert.Contains(script, "ChineseAiAtc.Host.exe");
    }

    [TestMethod]
    public void Manifest_RejectsWrongVersionAndModifiedFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            foreach (var relative in HostUnifiedPackageManifestBuilder.RequiredRelativePaths)
            {
                var path = Path.Combine(root, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, "test content");
            }
            HostUnifiedPackageManifestBuilder.WriteTo(root, "0.2.0", new string('a', 40), DateTimeOffset.UtcNow);
            HostUpdateApplier.ValidateExtractedManifest(root, "0.2.0");
            Assert.ThrowsException<InvalidDataException>(
                () => HostUpdateApplier.ValidateExtractedManifest(root, "0.3.0"));
            File.WriteAllText(Path.Combine(root, "ChineseAiAtc.Host.dll"), "changed content");
            Assert.ThrowsException<InvalidDataException>(
                () => HostUpdateApplier.ValidateExtractedManifest(root, "0.2.0"));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void DuplicateArchivePathRejected()
    {
        var destination = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(destination);
        try
        {
            var zip = Zip(("data/a.txt", "first"), ("data/A.txt", "second"));
            Assert.ThrowsException<InvalidDataException>(
                () => HostUpdateApplier.ExtractSafely(zip, destination));
        }
        finally { Directory.Delete(destination, recursive: true); }
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void WindowsApplyScript_PreservesSettingsAndRollsBackOnCopyFailure(bool forceFailure)
    {
        if (!OperatingSystem.IsWindows())
            return; // Executed by Windows acceptance; no PowerShell on Linux.
        var root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var payload = Path.Combine(root, "payload");
        var install = Path.Combine(root, "install");
        Directory.CreateDirectory(payload);
        Directory.CreateDirectory(install);
        try
        {
            File.WriteAllText(Path.Combine(install, "a.dll"), "old");
            File.WriteAllText(Path.Combine(install, "settings.json"), "keep");
            File.WriteAllText(Path.Combine(payload, "a.dll"), "new");
            File.WriteAllText(Path.Combine(payload, "z.dll"), "additional");
            // Stub process launch: this test exercises PowerShell against only
            // the temporary installation, never starting a real Host.
            var script = """
                function Start-Process($FilePath, $WorkingDirectory) {
                    Set-Content -LiteralPath (Join-Path $WorkingDirectory 'restart.marker') -Value 'restart'
                }

                """ + HostUpdateApplier.BuildApplyScript(payload, install, int.MaxValue);
            if (forceFailure)
                script = script.Replace(
                    "[IO.File]::Copy($entry.Source, $entry.Target, $true)",
                    "[IO.File]::Copy($entry.Source, $entry.Target, $true); if ($touched.Count -eq $plan.Count) { throw 'test copy failure' }");
            var path = Path.Combine(root, "test.ps1");
            File.WriteAllText(path, script);
            var info = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            info.ArgumentList.Add("-NoProfile");
            info.ArgumentList.Add("-ExecutionPolicy");
            info.ArgumentList.Add("Bypass");
            info.ArgumentList.Add("-File");
            info.ArgumentList.Add(path);
            info.Environment["LOCALAPPDATA"] = root;
            using var process = Process.Start(info)!;
            if (!process.WaitForExit(30000))
            {
                process.Kill(entireProcessTree: true);
                Assert.Fail("PowerShell update test timed out.");
            }
            var logPath = Path.Combine(root, "ChineseAiAtcPro", "update.log");
            var updateLog = File.Exists(logPath) ? File.ReadAllText(logPath) : "(update log missing)";
            // Print exact script error on CI instead of losing it with the
            // temporary fixture. A preflight failure cannot pass rollback.
            Console.WriteLine(updateLog);
            Assert.AreEqual(0, process.ExitCode, updateLog);
            if (forceFailure)
            {
                StringAssert.Contains(updateLog, "test copy failure");
                StringAssert.Contains(updateLog, "touched: 2");
            }
            else
            {
                StringAssert.Contains(updateLog, "update applied", updateLog);
                Assert.IsFalse(updateLog.Contains("update failed"), updateLog);
            }
            Assert.AreEqual(forceFailure ? "old" : "new", File.ReadAllText(Path.Combine(install, "a.dll")), updateLog);
            Assert.AreEqual("keep", File.ReadAllText(Path.Combine(install, "settings.json")));
            Assert.AreEqual(!forceFailure, File.Exists(Path.Combine(install, "z.dll")));
            Assert.IsTrue(File.Exists(Path.Combine(install, "restart.marker")));
            StringAssert.Contains(File.ReadAllText(Path.Combine(root, "ChineseAiAtcPro", "update.log")),
                forceFailure ? "Rollback complete" : "update applied");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [TestMethod]
    public void ProgressText_ContainsPercentSizesAndSpeed()
    {
        var text = HostUpdateApplier.FormatDownloadProgress(
            10 * 1024 * 1024, 40 * 1024 * 1024, 2.5 * 1024 * 1024);
        StringAssert.Contains(text, "25.0%");
        StringAssert.Contains(text, "10.0 MB / 40.0 MB");
        StringAssert.Contains(text, "2.5 MB/s");
        Assert.AreEqual("正在下载 0 B",
            HostUpdateApplier.FormatDownloadProgress(0, null, null));
    }

    [TestMethod]
    public async Task StreamingDownload_ReportsProgressAndSpeed()
    {
        var zip = Zip(("readme.txt", "x"));
        var reports = new List<HostUpdateProgress>();
        var applier = new HostUpdateApplier(downloadStream: async (_, onProgress, _) =>
        {
            onProgress(50, 100);
            await Task.Delay(250);
            onProgress(100, 100);
            return zip;
        });
        var result = await applier.DownloadVerifyAndStageAsync(
            Update(zip, new string('0', 64)), Path.GetTempPath(), 1,
            progressReport: report => reports.Add(report));
        Assert.IsFalse(result.Started);
        var downloads = reports.Where(r => r.Stage == HostUpdateStage.Downloading).ToList();
        Assert.IsTrue(downloads.Count >= 1);
        var last = downloads[^1];
        Assert.AreEqual(zip.Length, last.BytesDownloaded);
        Assert.AreEqual(zip.Length, last.TotalBytes);
        Assert.AreEqual(1d, last.Fraction ?? 0d, 0.0001);
        Assert.IsTrue(last.BytesPerSecond is > 0);
        StringAssert.Contains(last.Message, "/s");
        StringAssert.Contains(reports[0].Message, "正在下载新版本");
        StringAssert.Contains(reports.Last().Message, "SHA-256");
        Assert.IsTrue(reports.Any(r => r.Stage == HostUpdateStage.Verifying));
    }

    [TestMethod]
    public async Task InjectedDownload_WithoutStream_ReportsCompletionSpeed()
    {
        var zip = Zip(("readme.txt", "x"));
        var reports = new List<HostUpdateProgress>();
        var applier = new HostUpdateApplier((_, _) => Task.FromResult(zip));
        var result = await applier.DownloadVerifyAndStageAsync(
            Update(zip, new string('0', 64)), Path.GetTempPath(), 1,
            progressReport: report => reports.Add(report));
        Assert.IsFalse(result.Started);
        var last = reports.Last(r => r.Stage == HostUpdateStage.Downloading);
        Assert.AreEqual(zip.Length, last.BytesDownloaded);
        Assert.IsTrue(last.BytesPerSecond is > 0);
    }
}
