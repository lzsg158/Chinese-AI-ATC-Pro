using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CloudServiceContinuityTests
{
    [TestMethod]
    public void UnknownCloudFeaturesAreNotAvailableAndLocalAtcIsIndependent()
    {
        var now = new DateTimeOffset(2026, 12, 25, 8, 0, 0, TimeSpan.Zero);
        var continuity = new CloudServiceContinuity(() => now);

        var snapshot = continuity.Snapshot();

        Assert.IsTrue(snapshot.LocalBasicAtcAvailable);
        Assert.IsTrue(continuity.LocalBasicAtcAvailable);
        Assert.AreEqual(now, snapshot.CapturedAtUtc);
        Assert.AreEqual(Enum.GetValues<CloudDependentFeature>().Length, snapshot.Features.Count);
        Assert.IsTrue(snapshot.Features.All(feature => feature.State == CloudServiceState.Unknown));
        Assert.IsTrue(snapshot.Features.All(feature => feature.Failure == CloudFailureKind.None));
        Assert.IsTrue(snapshot.Features.All(feature => feature.Explanation.Contains("本地基础管制继续")));
        Assert.IsTrue(Enum.GetValues<CloudDependentFeature>().All(feature => !continuity.CanUse(feature)));
    }

    [TestMethod]
    public void EveryFailureKindIsReportedWithoutDisablingLocalBasicAtc()
    {
        var now = new DateTimeOffset(2026, 12, 25, 8, 0, 0, TimeSpan.Zero);
        var continuity = new CloudServiceContinuity(() => now);

        foreach (var failure in Enum.GetValues<CloudFailureKind>().Where(kind => kind != CloudFailureKind.None))
        {
            continuity.ReportUnavailable(CloudDependentFeature.SmsVerification, failure, "测试故障");

            var status = continuity.GetStatus(CloudDependentFeature.SmsVerification);
            Assert.AreEqual(CloudServiceState.Unavailable, status.State);
            Assert.AreEqual(failure, status.Failure);
            Assert.IsFalse(continuity.CanUse(CloudDependentFeature.SmsVerification));
            Assert.IsTrue(status.Explanation.Contains("本地基础管制继续"));
            Assert.IsTrue(status.Explanation.Contains("测试故障"));
            Assert.IsTrue(continuity.Snapshot().LocalBasicAtcAvailable);
        }
    }

    [TestMethod]
    public void DegradedReportWithoutFailureKindIsTreatedAsServiceFailure()
    {
        var continuity = new CloudServiceContinuity();

        continuity.Report(CloudDependentFeature.CloudBackup, CloudServiceState.Degraded);

        var status = continuity.GetStatus(CloudDependentFeature.CloudBackup);
        Assert.AreEqual(CloudServiceState.Degraded, status.State);
        Assert.AreEqual(CloudFailureKind.ServiceFailure, status.Failure);
        Assert.IsFalse(continuity.CanUse(CloudDependentFeature.CloudBackup));
        StringAssert.Contains(status.Explanation, "仅云端功能受限");
        StringAssert.Contains(status.Explanation, "本地基础管制继续");
        Assert.IsTrue(continuity.LocalBasicAtcAvailable);
    }

    [TestMethod]
    public void AvailableReportClearsFailureAndAllowsOnlyThatFeature()
    {
        var continuity = new CloudServiceContinuity();
        continuity.ReportUnavailable(CloudDependentFeature.Account, CloudFailureKind.Arrears);

        continuity.ReportAvailable(CloudDependentFeature.Account, "账号服务已恢复");

        var status = continuity.GetStatus(CloudDependentFeature.Account);
        Assert.AreEqual(CloudServiceState.Available, status.State);
        Assert.AreEqual(CloudFailureKind.None, status.Failure);
        Assert.AreEqual("账号服务已恢复", status.Explanation);
        Assert.IsTrue(continuity.CanUse(CloudDependentFeature.Account));
        Assert.IsFalse(continuity.CanUse(CloudDependentFeature.SmsVerification));
        Assert.IsTrue(continuity.Snapshot().LocalBasicAtcAvailable);
    }

    [TestMethod]
    public void SnapshotReportsEachFeatureAndInjectedClockObservation()
    {
        var now = new DateTimeOffset(2026, 12, 25, 8, 0, 0, TimeSpan.Zero);
        var reportedAt = now;
        var continuity = new CloudServiceContinuity(() => now);
        continuity.ReportUnavailable(CloudDependentFeature.SmsVerification, CloudFailureKind.QuotaExceeded);
        continuity.ReportDegraded(CloudDependentFeature.SpeechSynthesis, CloudFailureKind.NetworkFailure);
        now = now.AddMinutes(3);

        var snapshot = continuity.Snapshot();

        Assert.AreEqual(now, snapshot.CapturedAtUtc);
        Assert.AreEqual(reportedAt, continuity.GetStatus(CloudDependentFeature.SmsVerification).ObservedAtUtc);
        Assert.AreEqual(CloudFailureKind.QuotaExceeded,
            snapshot.Features.Single(feature => feature.Feature == CloudDependentFeature.SmsVerification).Failure);
        Assert.AreEqual(CloudServiceState.Degraded,
            snapshot.Features.Single(feature => feature.Feature == CloudDependentFeature.SpeechSynthesis).State);
        Assert.AreEqual(CloudServiceState.Unknown,
            snapshot.Features.Single(feature => feature.Feature == CloudDependentFeature.Account).State);
        Assert.IsTrue(snapshot.LocalBasicAtcAvailable);
    }
}
