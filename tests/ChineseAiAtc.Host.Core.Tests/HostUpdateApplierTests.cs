using System.IO.Compression;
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
        StringAssert.Contains(script, "Copy-Item");
        Assert.IsFalse(script.Contains("Remove-Item -LiteralPath $install"));
        StringAssert.Contains(script, "ChineseAiAtc.Host.exe");
    }
}
