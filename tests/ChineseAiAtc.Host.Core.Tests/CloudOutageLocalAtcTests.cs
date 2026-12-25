using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class CloudOutageLocalAtcTests
{
    [TestMethod]
    public void LocalAtcContinuesWhenCloudFeaturesAreUnavailable()
    {
        var now = new DateTimeOffset(2026, 12, 25, 8, 0, 0, TimeSpan.Zero);
        var continuity = new CloudServiceContinuity(() => now);
        continuity.ReportUnavailable(CloudDependentFeature.Account, CloudFailureKind.Arrears, "账号欠费");
        continuity.ReportUnavailable(CloudDependentFeature.CloudBackup, CloudFailureKind.ServiceFailure, "备份服务故障");
        continuity.ReportDegraded(CloudDependentFeature.SpeechSynthesis, CloudFailureKind.NetworkFailure, "语音网络受限");
        var workspace = new HostSessionWorkspace();
        var registration = workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Approach);
        var expectedHistory = 0;

        foreach (var failure in Enum.GetValues<CloudFailureKind>().Where(kind => kind != CloudFailureKind.None))
        {
            continuity.ReportUnavailable(CloudDependentFeature.SmsVerification, failure, "测试云故障");
            var result = workspace.SendPilotMessageByAircraftKey("aircraft-a", "报告高度3000英尺。");

            Assert.IsTrue(registration.IsRegistered);
            Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
            Assert.IsNotNull(result.Response);
            StringAssert.Contains(result.Response!.Text, "3,000");
            expectedHistory++;
            var checkedSummary = workspace.Sessions.Single(session => session.AircraftKey == "aircraft-a");
            Assert.AreEqual(expectedHistory, checkedSummary.HistoryCount);
            Assert.IsNotNull(checkedSummary.LastControllerResponse);
            Assert.IsFalse(continuity.CanUse(CloudDependentFeature.SmsVerification));
            Assert.IsTrue(continuity.Snapshot().LocalBasicAtcAvailable);
        }

        var snapshot = continuity.Snapshot();
        Assert.IsTrue(snapshot.LocalBasicAtcAvailable);
        Assert.IsTrue(snapshot.Features.All(feature => feature.State != CloudServiceState.Available));
        Assert.IsTrue(snapshot.Features.All(feature => !continuity.CanUse(feature.Feature)));
        Assert.IsTrue(snapshot.Features.All(feature => feature.Explanation.Contains("本地基础管制继续")));
    }

    [TestMethod]
    public void CloudRecoveryDoesNotAlterLocalSessionState()
    {
        var continuity = new CloudServiceContinuity();
        continuity.ReportUnavailable(CloudDependentFeature.Account, CloudFailureKind.ServiceFailure);
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Approach);
        var before = workspace.SendPilotMessageByAircraftKey("aircraft-a", "报告高度3000英尺。");
        var historyBefore = workspace.Sessions.Single().HistoryCount;

        continuity.ReportAvailable(CloudDependentFeature.Account, "账号服务已恢复");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, before.Status);
        Assert.AreEqual(historyBefore, workspace.Sessions.Single().HistoryCount);
        Assert.IsTrue(continuity.CanUse(CloudDependentFeature.Account));
        Assert.IsTrue(continuity.Snapshot().LocalBasicAtcAvailable);
        Assert.IsTrue(workspace.Sessions.Single().LastControllerResponse!.Contains("3,000"));
    }
}
