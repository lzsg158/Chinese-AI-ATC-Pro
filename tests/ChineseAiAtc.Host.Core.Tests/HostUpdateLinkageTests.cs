using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostUpdateLinkageTests
{
    private static string Feed(string version = "0.2.0", string url =
        "https://example.com/Chinese-AI-ATC-Pro-Setup.exe", string sha = null!) =>
        $$"""{"schemaVersion":1,"productId":"ChineseAiAtcPro","version":"{{version}}","url":"{{url}}","sha256":"{{sha ?? new string('a', 64)}}"}""";

    [TestMethod]
    public async Task NoFeedConfigured_NeverFetches()
    {
        var linkage = new HostUpdateLinkage("0.1.0", null,
            (_, _) => throw new InvalidOperationException("must not fetch"));
        var result = await linkage.CheckAsync();
        Assert.AreEqual(HostUpdateStatus.NotConfigured, result.Status);
    }

    [TestMethod]
    public async Task NewerValidFeed_ReportsUpdateWithHash()
    {
        var linkage = new HostUpdateLinkage("0.1.0", "https://example.com/feed.json",
            (_, _) => Task.FromResult(Feed()));
        var result = await linkage.CheckAsync();
        Assert.AreEqual(HostUpdateStatus.UpdateAvailable, result.Status);
        Assert.AreEqual("0.2.0", result.TargetVersion);
        Assert.AreEqual(new string('a', 64), result.Sha256);
    }

    [TestMethod]
    public void DowngradeOrSame_IsUpToDateNotUpdate()
    {
        var linkage = new HostUpdateLinkage("0.2.0", "https://example.com/feed.json");
        Assert.AreEqual(HostUpdateStatus.UpToDate, linkage.EvaluateFeed(Feed("0.2.0")).Status);
        Assert.AreEqual(HostUpdateStatus.UpToDate, linkage.EvaluateFeed(Feed("0.1.0")).Status);
    }

    [TestMethod]
    public void UnsafeFeed_RejectedFailClosed()
    {
        var linkage = new HostUpdateLinkage("0.1.0", "https://example.com/feed.json");
        Assert.AreEqual(HostUpdateStatus.Rejected,
            linkage.EvaluateFeed(Feed(url: "http://example.com/Chinese-AI-ATC-Pro-Setup.exe")).Status);
        Assert.AreEqual(HostUpdateStatus.Rejected,
            linkage.EvaluateFeed(Feed(url: "https://example.com/other.exe")).Status);
        Assert.AreEqual(HostUpdateStatus.Rejected,
            linkage.EvaluateFeed(Feed(sha: "")).Status);
        Assert.AreEqual(HostUpdateStatus.Rejected, linkage.EvaluateFeed("not json").Status);
        Assert.AreEqual(HostUpdateStatus.Rejected, linkage.EvaluateFeed(null).Status);
    }

    [TestMethod]
    public async Task NonHttpsFeedUrl_RejectedWithoutFetch()
    {
        var linkage = new HostUpdateLinkage("0.1.0", "http://example.com/feed.json",
            (_, _) => throw new InvalidOperationException("must not fetch"));
        Assert.AreEqual(HostUpdateStatus.Rejected, (await linkage.CheckAsync()).Status);
    }

    [TestMethod]
    public void EnvironmentReport_MissingStatedPresentParsed()
    {
        var missing = HostUpdateLinkage.ReadEnvironmentReport(
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "environment-report.json"));
        Assert.IsFalse(missing.Found);

        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(path,
                """{"msfs2024":{"detected":true},"dotnet":{"windowsDesktop8Found":false}}""");
            var summary = HostUpdateLinkage.ReadEnvironmentReport(path);
            Assert.IsTrue(summary.Found);
            Assert.IsTrue(summary.Msfs2024Detected);
            Assert.IsFalse(summary.WindowsDesktop8Found);
        }
        finally { File.Delete(path); }
    }
}
