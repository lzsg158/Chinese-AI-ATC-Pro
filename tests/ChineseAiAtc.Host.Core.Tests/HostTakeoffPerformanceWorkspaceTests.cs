using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostTakeoffPerformanceWorkspaceTests
{
    [TestMethod]
    public void InvalidProfileIsNotAppliedAndNoAttemptStarts()
    {
        var workspace = new HostTakeoffPerformanceWorkspace();
        var validation = workspace.ApplyProfile(Profile(160, 150, 170));
        var snapshot = workspace.Snapshot();

        Assert.IsFalse(validation.IsValid);
        Assert.IsFalse(snapshot.HasProfile);
        Assert.IsFalse(snapshot.IsProfileValid);
        Assert.IsFalse(workspace.BeginTakeoffAttempt());
        Assert.AreEqual(0, workspace.ProcessTelemetry(Snapshot(150, true, true, 5, 0)).Count);
        StringAssert.Contains(snapshot.Status, "性能数据未应用");
        StringAssert.Contains(workspace.Snapshot().Status, "请先应用有效");
    }

    [TestMethod]
    public void ValidProfileProducesCalloutsOnlyAfterExplicitAttempt()
    {
        var workspace = new HostTakeoffPerformanceWorkspace();
        Assert.IsTrue(workspace.ApplyProfile(Profile(140, 150, 160)).IsValid);
        Assert.IsFalse(workspace.Snapshot().IsAttemptActive);
        Assert.AreEqual(0, workspace.ProcessTelemetry(Snapshot(150, true, true, 5, 0)).Count);
        StringAssert.Contains(workspace.Snapshot().Status, "请先开始起飞尝试");

        Assert.IsTrue(workspace.BeginTakeoffAttempt());
        Assert.AreEqual(0, workspace.ProcessTelemetry(Snapshot(0, true, true, 5, 0)).Count);
        var events = workspace.ProcessTelemetry(Snapshot(141, true, true, 5, 0));
        CollectionAssert.AreEqual(new[] { TakeoffCalloutKind.V1 }, events.Select(e => e.Kind).ToArray());
        Assert.IsTrue(workspace.Snapshot().Events.Count == 1);
        Assert.IsTrue(workspace.Snapshot().IsAttemptActive);
    }

    [TestMethod]
    public void AbortClearsAttemptButKeepsValidatedProfileForANewAttempt()
    {
        var workspace = new HostTakeoffPerformanceWorkspace();
        workspace.ApplyProfile(Profile(140, 150, 160));
        workspace.BeginTakeoffAttempt();
        workspace.ProcessTelemetry(Snapshot(141, true, true, 5, 0));
        Assert.AreEqual(1, workspace.Snapshot().Events.Count);

        workspace.AbortTakeoff();
        Assert.IsFalse(workspace.Snapshot().IsAttemptActive);
        Assert.AreEqual(0, workspace.Snapshot().Events.Count);
        Assert.IsTrue(workspace.Snapshot().HasProfile);
        Assert.AreEqual(0, workspace.ProcessTelemetry(Snapshot(141, true, true, 5, 0)).Count);

        Assert.IsTrue(workspace.BeginTakeoffAttempt());
        workspace.ProcessTelemetry(Snapshot(0, true, true, 5, 0));
        var events = workspace.ProcessTelemetry(Snapshot(141, true, true, 5, 0));
        CollectionAssert.AreEqual(new[] { TakeoffCalloutKind.V1 }, events.Select(e => e.Kind).ToArray());
    }

    [TestMethod]
    public void ClearFlightRemovesProfileAndEventsAndRequiresFreshInput()
    {
        var workspace = new HostTakeoffPerformanceWorkspace();
        workspace.ApplyProfile(Profile(140, 150, 160));
        workspace.BeginTakeoffAttempt();
        workspace.ProcessTelemetry(Snapshot(141, true, true, 5, 0));

        workspace.ClearFlight();
        var snapshot = workspace.Snapshot();
        Assert.IsFalse(snapshot.HasProfile);
        Assert.IsNull(snapshot.Validation);
        Assert.IsFalse(snapshot.IsAttemptActive);
        Assert.AreEqual(0, snapshot.Events.Count);
        StringAssert.Contains(snapshot.Status, "清除性能数据");
        Assert.IsFalse(workspace.BeginTakeoffAttempt());
        StringAssert.Contains(workspace.Snapshot().Status, "请先应用有效");
    }

    [TestMethod]
    public void MissingVSpeedIsExplicitlySkippedAndTextIsChinese()
    {
        var workspace = new HostTakeoffPerformanceWorkspace();
        workspace.ApplyProfile(Profile(140, null, null));
        Assert.IsTrue(workspace.Snapshot().Validation!.IsValid);
        StringAssert.Contains(workspace.Snapshot().Status, "V1/VR/V2");
        workspace.BeginTakeoffAttempt();
        workspace.ProcessTelemetry(Snapshot(0, true, true, 5, 0));
        var events = workspace.ProcessTelemetry(Snapshot(145, true, true, 5, 0));
        Assert.AreEqual(1, events.Count);
        Assert.AreEqual(TakeoffCalloutKind.V1, events[0].Kind);
        Assert.AreEqual("V1", events[0].Text);
    }

    private static TakeoffPerformanceProfile Profile(double? v1, double? vr, double? v2) => new()
    {
        V1 = v1,
        Vr = vr,
        V2 = v2,
        PilotConfirmed = true
    };

    private static TakeoffTelemetrySnapshot Snapshot(
        double airspeedKnots,
        bool onGround,
        bool gearDown,
        int flapsDegrees,
        double verticalSpeedFeetPerMinute) => new(
            airspeedKnots, onGround, gearDown, flapsDegrees, verticalSpeedFeetPerMinute);
}
