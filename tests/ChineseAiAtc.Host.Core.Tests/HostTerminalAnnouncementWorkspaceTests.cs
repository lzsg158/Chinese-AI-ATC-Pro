using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostTerminalAnnouncementWorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 0, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void CatalogCoversAllAirportsAndQueueUsesProjectAirportData()
    {
        var audio = new GlobalAudioManager();
        var workspace = new HostTerminalAnnouncementWorkspace(audio, clock: () => Now);
        Assert.IsNull(workspace.CatalogError);
        Assert.AreEqual(270, workspace.Airports.Count);

        var result = workspace.Queue("CN-APT-0003", TerminalAnnouncementScenario.BoardingStarted,
            "测试航空", "TS1234", "上海", "虹桥国际机场", "A12");
        Assert.IsTrue(result.IsQueued);
        Assert.IsTrue(result.Build.IsAccepted);
        Assert.IsFalse(result.Build.IsGeneric);
        Assert.AreEqual(AudioQueueEnqueueStatus.Enqueued, result.EnqueueStatus);
        Assert.AreEqual(1, audio.PendingCount);
        var pending = audio.PendingRequests[0];
        Assert.AreEqual(AudioRole.TerminalAnnouncement, pending.Role);
        Assert.AreEqual(AudioPriority.Routine, pending.Priority);
        Assert.AreEqual(AtcPhraseologyLanguage.Chinese, pending.Language);
        Assert.AreEqual(result.RequestId, pending.RequestId);
        Assert.IsTrue(pending.Text.Contains("湘西边城机场"));
        Assert.IsTrue(pending.Text.Contains("TS1234"));
        Assert.AreEqual(Now.Add(HostTerminalAnnouncementWorkspace.PendingExpiry).ToUniversalTime(),
            pending.ExpiresAtUtc);
    }

    [TestMethod]
    public void MissingFlightDetailsQueueGenericTextAndUnknownAirportIsRejected()
    {
        var audio = new GlobalAudioManager();
        var workspace = new HostTerminalAnnouncementWorkspace(audio, clock: () => Now);
        var result = workspace.Queue("CN-APT-0001", TerminalAnnouncementScenario.FinalCall);
        Assert.IsTrue(result.IsQueued);
        Assert.IsTrue(result.Build.IsGeneric);
        Assert.AreEqual(1, audio.PendingCount);
        var text = audio.PendingRequests[0].Text;
        Assert.IsTrue(text.Contains("阆中古城机场"));
        Assert.IsFalse(text.Contains("A12"));
        Assert.IsFalse(text.Contains("TS1234"));

        var unknown = workspace.Queue("CN-APT-9999", TerminalAnnouncementScenario.FinalCall);
        Assert.IsFalse(unknown.IsQueued);
        Assert.IsFalse(unknown.Build.IsAccepted);
        Assert.AreEqual("TERMINAL_AIRPORT_NOT_FOUND", unknown.Build.Issues[0]);
        Assert.AreEqual(1, audio.PendingCount);
    }

    [TestMethod]
    public void CancelRemovesOnlyPendingRequest()
    {
        var audio = new GlobalAudioManager();
        var workspace = new HostTerminalAnnouncementWorkspace(audio, clock: () => Now);
        var result = workspace.Queue("CN-APT-0001", TerminalAnnouncementScenario.BoardingStarted,
            "测试航空", "TS1234", "上海", "虹桥国际机场", "A12");
        Assert.IsTrue(result.IsQueued);
        Assert.IsTrue(workspace.Cancel(result.RequestId));
        Assert.AreEqual(0, audio.PendingCount);
        Assert.IsFalse(workspace.Cancel(result.RequestId));
        Assert.IsFalse(workspace.Cancel(" "));
    }
}
