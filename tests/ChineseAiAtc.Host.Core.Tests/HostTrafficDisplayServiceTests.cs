using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostTrafficDisplayServiceTests
{
    private static BridgeTrafficObservation Observation(bool complete, params BridgeTrafficTarget[] targets) =>
        new(Guid.NewGuid(), 1, 7, 10, 100000, 1.0, 2.0, complete ? targets.Length : 2,
            complete ? targets.Length : 1, targets.Length,
            0, complete ? 0 : 1, 0, complete, complete, !complete, false,
            complete ? "all_targets_received" : "enumeration_incomplete", targets, 0);

    private static BridgeTrafficTarget Target(ulong token, string? callsign) =>
        new(11, token, 1, callsign, null, null, "A320", 30, 110, 3000, 250, 0, false, 90, 90, 1000, 1.0, 0.1);

    [TestMethod]
    public void UnavailableNeverMeansNoTraffic()
    {
        var view = HostTrafficDisplay.From(null);
        Assert.AreEqual(HostTrafficSnapshotState.Unavailable, view.State);
        Assert.IsFalse(view.CanPromoteAny);
        StringAssert.Contains(view.DetailText, "不表示附近没有其他航空器");
    }

    [TestMethod]
    public void CompleteSnapshotMarksReadableAndUnknownTargets()
    {
        var view = HostTrafficDisplay.From(Observation(true, Target(1, "CCA1234"), Target(2, "  ")));
        Assert.AreEqual(HostTrafficSnapshotState.Complete, view.State);
        Assert.IsTrue(view.CanPromoteAny);
        Assert.AreEqual(2, view.Rows.Count);
        Assert.AreEqual("MSFS2024_SIMCONNECT", view.Rows[0].Source);
        Assert.IsTrue(view.Rows[0].CanEstablishSession);
        StringAssert.Contains(view.Rows[0].Classification, "可读目标");
        StringAssert.Contains(view.Rows[0].Classification, "交通类型未知");
        StringAssert.Contains(view.Rows[1].Classification, "未知目标");
        StringAssert.Contains(view.Rows[0].SourceTimestamp, "样本年龄");
    }

    [TestMethod]
    public void PartialSnapshotStaysVisibleButCannotCreateSessions()
    {
        var view = HostTrafficDisplay.From(Observation(false, Target(3, "CES5678")));
        Assert.AreEqual(HostTrafficSnapshotState.Partial, view.State);
        Assert.IsFalse(view.CanPromoteAny);
        Assert.AreEqual(1, view.Rows.Count);
        Assert.IsFalse(view.Rows[0].CanEstablishSession);
        StringAssert.Contains(view.DetailText, "不能据此建立会话");
        StringAssert.Contains(view.DetailText, "1/2");
    }
}
