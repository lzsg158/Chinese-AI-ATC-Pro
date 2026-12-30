using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAccountCloudLinkageTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 30, 0, 0, 0, TimeSpan.Zero);

    private string _root = string.Empty;

    [TestInitialize]
    public void SetUp() => _root = Directory.CreateTempSubdirectory("atc-host-pc16-").FullName;

    [TestCleanup]
    public void TearDown() => Directory.Delete(_root, recursive: true);

    private HostAccountCloudLinkage Linkage(bool backupEnabled = false)
    {
        var flights = Path.Combine(_root, "flights");
        var data = Path.Combine(_root, "data");
        Directory.CreateDirectory(flights);
        var events = new[]
        {
            new FlightRecordEvent
            {
                FlightId = "FLIGHT-1", Callsign = "CCA123", Sequence = 1, TimestampUtc = Start,
                Type = FlightRecordEventType.FlightStarted, Phase = FlightPhase.Parked
            }
        };
        File.WriteAllLines(Path.Combine(flights, "seed.jsonl"), events.Select(FlightRecordJson.Serialize));
        var linkage = new HostAccountCloudLinkage(
            Path.Combine(data, "offline-accounts.json"), flights, data, () => Start.AddHours(1));
        if (backupEnabled)
        {
            var error = linkage.Backup.SaveSettings(new CloudBackupSettings
            {
                Enabled = true,
                BackupDirectory = Path.Combine(_root, "backup"),
                KeepPerFlight = 2
            });
            Assert.IsNull(error);
            linkage.RefreshContinuity();
        }
        return linkage;
    }

    [TestMethod]
    public async Task RememberedLoginAutoRestoresOnceAndStaysHonestAboutCloud()
    {
        var first = Linkage();
        var registered = await first.Client.RegisterAsync(
            AccountChannel.Username, "pilot01", "password-1", "飞行员");
        Assert.AreEqual(AccountOperationStatus.Succeeded, registered.Status);

        // New Host session over the same account store: remembered credentials
        // auto-restore without opening the account window.
        var restarted = Linkage();
        Assert.IsNull(restarted.Client.CurrentSession);
        var restored = await restarted.TryAutoLoginAsync("pilot01", "password-1");
        Assert.IsTrue(restored.Attempted);
        Assert.IsTrue(restored.Succeeded, restored.Message);
        Assert.AreEqual("pilot01", restarted.Client.CurrentSession?.Identifier);

        // No second attempt in the same session, and no cloud claim anywhere.
        var again = await restarted.TryAutoLoginAsync("pilot01", "password-1");
        Assert.IsFalse(again.Attempted);
        var account = restarted.Continuity.GetStatus(CloudDependentFeature.Account);
        Assert.AreEqual(CloudServiceState.Degraded, account.State);
        Assert.AreEqual(CloudFailureKind.NotConfigured, account.Failure);
        Assert.IsFalse(restarted.Continuity.CanUse(CloudDependentFeature.Account));
        Assert.IsTrue(restarted.Continuity.LocalBasicAtcAvailable);
    }

    [TestMethod]
    public async Task WrongRememberedPasswordFailsClosedWithoutRetry()
    {
        var first = Linkage();
        await first.Client.RegisterAsync(AccountChannel.Username, "pilot01", "password-1", "飞行员");

        var restarted = Linkage();
        var failed = await restarted.TryAutoLoginAsync("pilot01", "wrong-password");
        Assert.IsTrue(failed.Attempted);
        Assert.IsFalse(failed.Succeeded);
        Assert.IsNull(restarted.Client.CurrentSession);
        StringAssert.Contains(failed.Message, "本地基础管制继续");

        // Even the correct password is not retried automatically this session.
        var retry = await restarted.TryAutoLoginAsync("pilot01", "password-1");
        Assert.IsFalse(retry.Attempted);
        Assert.IsNull(restarted.Client.CurrentSession);

        // No remembered login at all is a quiet skip, not an error.
        var fresh = Linkage();
        var skipped = await fresh.TryAutoLoginAsync(null, null);
        Assert.IsFalse(skipped.Attempted);
        Assert.IsNull(fresh.Client.CurrentSession);
    }

    [TestMethod]
    public async Task AutoBackupWritesOnceWhenEnabledAndSkipsWhenDisabled()
    {
        var disabled = Linkage();
        var skipped = await disabled.TryAutoBackupFlightAsync("FLIGHT-1");
        Assert.IsFalse(skipped.Attempted);
        Assert.AreEqual(CloudServiceState.Unavailable,
            disabled.Continuity.GetStatus(CloudDependentFeature.CloudBackup).State);
        Assert.AreEqual(0, (await disabled.Backup.ListBackupsAsync()).Count);

        var enabled = Linkage(backupEnabled: true);
        var backedUp = await enabled.TryAutoBackupFlightAsync("FLIGHT-1");
        Assert.IsTrue(backedUp.Attempted);
        Assert.IsTrue(backedUp.Succeeded, backedUp.Message);
        Assert.AreEqual(1, (await enabled.Backup.ListBackupsAsync()).Count);
        StringAssert.Contains(backedUp.Message, "未确认真实云同步");
        // Folder backup is degraded/not-configured cloud, never "cloud available".
        var status = enabled.Continuity.GetStatus(CloudDependentFeature.CloudBackup);
        Assert.AreEqual(CloudServiceState.Degraded, status.State);
        Assert.IsFalse(enabled.Continuity.CanUse(CloudDependentFeature.CloudBackup));

        var duplicate = await enabled.TryAutoBackupFlightAsync("FLIGHT-1");
        Assert.IsFalse(duplicate.Attempted);
        Assert.AreEqual(1, (await enabled.Backup.ListBackupsAsync()).Count);
    }

    [TestMethod]
    public async Task AutoBackupFailureReportsContinuityAndLocalAtcContinues()
    {
        var linkage = Linkage(backupEnabled: true);
        var failed = await linkage.TryAutoBackupFlightAsync("NO-SUCH-FLIGHT");
        Assert.IsTrue(failed.Attempted);
        Assert.IsFalse(failed.Succeeded);
        var status = linkage.Continuity.GetStatus(CloudDependentFeature.CloudBackup);
        Assert.AreEqual(CloudServiceState.Unavailable, status.State);
        Assert.AreEqual(CloudFailureKind.ServiceFailure, status.Failure);
        StringAssert.Contains(status.Explanation, "本地基础管制继续");
        Assert.IsTrue(linkage.Continuity.Snapshot().LocalBasicAtcAvailable);

        // SMS is never claimed: no provider configured.
        var sms = linkage.Continuity.GetStatus(CloudDependentFeature.SmsVerification);
        Assert.AreEqual(CloudServiceState.Unavailable, sms.State);
        Assert.AreEqual(CloudFailureKind.NotConfigured, sms.Failure);
        StringAssert.Contains(linkage.DescribeStatus(), "不依赖云服务");
    }

    [TestMethod]
    public async Task RecoverRevokesSessionAndAutoLoginUsesNewPassword()
    {
        var linkage = Linkage();
        await linkage.Client.RegisterAsync(AccountChannel.Username, "pilot01", "password-1", "飞行员");
        Assert.IsNotNull(linkage.Client.CurrentSession);

        var recovered = await linkage.Client.RecoverAsync(
            AccountChannel.Username, "pilot01", string.Empty, "password-2");
        Assert.AreEqual(AccountOperationStatus.Succeeded, recovered.Status);
        Assert.IsNull(linkage.Client.CurrentSession);

        var oldPassword = await linkage.TryAutoLoginAsync("pilot01", "password-1");
        Assert.IsFalse(oldPassword.Succeeded);
        Assert.IsNull(linkage.Client.CurrentSession);

        var restarted = Linkage();
        var restored = await restarted.TryAutoLoginAsync("pilot01", "password-2");
        Assert.IsTrue(restored.Succeeded, restored.Message);
    }
}
