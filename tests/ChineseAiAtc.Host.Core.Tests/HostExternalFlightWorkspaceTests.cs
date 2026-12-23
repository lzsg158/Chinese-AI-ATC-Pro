using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostExternalFlightWorkspaceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 23, 5, 30, 0, TimeSpan.Zero);

    [TestMethod]
    public void DefaultView_IsUnconnectedAndDoesNotInventTargets()
    {
        var workspace = new HostExternalFlightWorkspace();

        Assert.IsFalse(workspace.View.IsConnected);
        Assert.AreEqual(0, workspace.View.Targets.Count);
        Assert.AreEqual(HostExternalFlightWorkspace.NotConnectedStatus, workspace.View.StatusText);
        Assert.AreEqual(HostExternalFlightWorkspace.NotConnectedLegend, workspace.View.LegendText);
        Assert.AreEqual(HostExternalFlightWorkspace.SeparateLaneLegend,
            workspace.View.SeparateLaneLegendText);
    }

    [TestMethod]
    public void ValidSnapshot_UsesDedicatedExternalLaneAndSeparatesSimulatorKey()
    {
        var workspace = new HostExternalFlightWorkspace();
        var target = NewTarget("abc123");
        var snapshot = NewSnapshot(target);

        workspace.Apply(snapshot, Now);

        Assert.IsTrue(workspace.View.IsConnected);
        Assert.IsFalse(workspace.View.IsStale);
        Assert.AreEqual("ext-demo", workspace.View.SourceId);
        Assert.AreEqual("测试外部源", workspace.View.SourceLabel);
        Assert.AreEqual("2026-12-23 05:29:55 UTC", workspace.View.ObservedAtText);
        Assert.AreEqual("外部真实航班（测试外部源）", workspace.View.LegendText);
        Assert.AreEqual(0, workspace.View.InvalidTargetCount);
        Assert.AreEqual(0, workspace.View.DuplicateTargetCount);
        Assert.AreEqual(1, workspace.View.Targets.Count);

        var row = workspace.View.Targets[0];
        Assert.AreEqual("external:ext-demo:abc123", row.StableKey);
        Assert.AreEqual("CCA1234", row.Callsign);
        Assert.AreEqual("31.20000, 121.40000", row.PositionText);
        Assert.AreEqual("32,000 ft", row.AltitudeText);
        Assert.AreEqual("450 kt", row.SpeedText);
        Assert.AreEqual("090°", row.HeadingText);
        Assert.AreEqual("ZBAA → ZSPD", row.RouteText);
        Assert.AreNotEqual(FlightTrafficLaneKeys.Simulator(Guid.NewGuid(), 1), row.StableKey);
    }

    [TestMethod]
    public void InvalidSource_HidesTargets()
    {
        var workspace = new HostExternalFlightWorkspace();
        var snapshot = NewSnapshot(NewTarget("abc123")) with { SourceId = " " };

        workspace.Apply(snapshot, Now);

        Assert.IsFalse(workspace.View.IsConnected);
        Assert.AreEqual(0, workspace.View.Targets.Count);
        Assert.AreEqual(HostExternalFlightWorkspace.InvalidSourceStatus, workspace.View.StatusText);
    }

    [TestMethod]
    public void IncompleteSnapshot_HidesTargets()
    {
        var workspace = new HostExternalFlightWorkspace();
        var snapshot = NewSnapshot(NewTarget("abc123")) with { IsComplete = false };

        workspace.Apply(snapshot, Now);

        Assert.IsTrue(workspace.View.IsConnected);
        Assert.IsFalse(workspace.View.IsComplete);
        Assert.AreEqual(0, workspace.View.Targets.Count);
        Assert.AreEqual(HostExternalFlightWorkspace.IncompleteStatus, workspace.View.StatusText);
    }

    [TestMethod]
    public void StaleSnapshot_HidesTargetsAndDoesNotReplaceThemWithSimulatorTraffic()
    {
        var workspace = new HostExternalFlightWorkspace();
        var snapshot = NewSnapshot(NewTarget("abc123")) with
        {
            ObservedAtUtc = Now.AddSeconds(-31)
        };

        workspace.Apply(snapshot, Now);

        Assert.IsTrue(workspace.View.IsConnected);
        Assert.IsTrue(workspace.View.IsStale);
        Assert.AreEqual(0, workspace.View.Targets.Count);
        Assert.AreEqual(HostExternalFlightWorkspace.StaleStatus, workspace.View.StatusText);

        var atBoundary = NewSnapshot(NewTarget("abc123")) with
        {
            ObservedAtUtc = Now.AddSeconds(-30)
        };
        workspace.Apply(atBoundary, Now);
        Assert.IsFalse(workspace.View.IsStale);
        Assert.AreEqual(1, workspace.View.Targets.Count);
    }

    [TestMethod]
    public void InvalidAndDuplicateTargets_AreCountedAndNotDisplayed()
    {
        var workspace = new HostExternalFlightWorkspace();
        var snapshot = NewSnapshot(
            NewTarget("bad-latitude") with { LatitudeDegrees = 91 },
            NewTarget("wrong-source") with { SourceId = "another-source" },
            NewTarget("good"),
            NewTarget("good"));

        workspace.Apply(snapshot, Now);

        Assert.AreEqual(1, workspace.View.Targets.Count);
        Assert.AreEqual("good", workspace.View.Targets[0].TargetKey);
        Assert.AreEqual(2, workspace.View.InvalidTargetCount);
        Assert.AreEqual(1, workspace.View.DuplicateTargetCount);
        Assert.IsTrue(workspace.View.Targets.All(row => row.StableKey.StartsWith("external:ext-demo:")));
    }

    [TestMethod]
    public void MissingPosition_IsRejectedInsteadOfShowingZeroCoordinates()
    {
        var workspace = new HostExternalFlightWorkspace();
        var snapshot = NewSnapshot(NewTarget("missing-position") with
        {
            LatitudeDegrees = null,
            LongitudeDegrees = null
        });

        workspace.Apply(snapshot, Now);

        Assert.AreEqual(0, workspace.View.Targets.Count);
        Assert.AreEqual(1, workspace.View.InvalidTargetCount);
    }

    [TestMethod]
    public async Task RefreshAsync_WithProvider_AppliesSeparateExternalRows()
    {
        var workspace = new HostExternalFlightWorkspace();
        var source = new FakeSource(NewSnapshot(NewTarget("from-provider")));

        await workspace.RefreshAsync(source, Now);

        Assert.IsTrue(workspace.View.IsConnected);
        Assert.AreEqual(1, workspace.View.Targets.Count);
        Assert.AreEqual("from-provider", workspace.View.Targets[0].TargetKey);
        Assert.AreEqual("ext-demo", workspace.View.SourceId);
    }

    [TestMethod]
    public async Task RefreshAsync_ProviderFailure_HidesTargets()
    {
        var workspace = new HostExternalFlightWorkspace();
        var source = new FakeSource(new InvalidOperationException("offline"));

        await workspace.RefreshAsync(source, Now);

        Assert.IsFalse(workspace.View.IsConnected);
        Assert.AreEqual(0, workspace.View.Targets.Count);
        Assert.AreEqual("外部来源读取失败，未显示真实航班。", workspace.View.StatusText);
    }

    [TestMethod]
    public async Task RefreshAsync_WithoutProvider_ClearsTheLane()
    {
        var workspace = new HostExternalFlightWorkspace();
        workspace.Apply(NewSnapshot(NewTarget("abc123")), Now);

        await workspace.RefreshAsync(null, Now);

        Assert.IsFalse(workspace.View.IsConnected);
        Assert.AreEqual(0, workspace.View.Targets.Count);
        Assert.AreEqual(HostExternalFlightWorkspace.NotConnectedStatus, workspace.View.StatusText);
    }

    private static ExternalFlightTrafficSnapshot NewSnapshot(params ExternalFlightTarget[] targets) =>
        new()
        {
            SourceId = "ext-demo",
            SourceLabel = "测试外部源",
            ObservedAtUtc = Now.AddSeconds(-5),
            Targets = targets,
            IsComplete = true
        };

    private static ExternalFlightTarget NewTarget(string targetKey) =>
        new()
        {
            SourceId = "ext-demo",
            TargetKey = targetKey,
            ObservedAtUtc = Now.AddSeconds(-5),
            Callsign = "CCA1234",
            AircraftType = "B738",
            LatitudeDegrees = 31.2,
            LongitudeDegrees = 121.4,
            AltitudeFeet = 32000,
            GroundSpeedKnots = 450,
            HeadingDegrees = 90,
            OriginAirportId = "ZBAA",
            DestinationAirportId = "ZSPD"
        };

    private sealed class FakeSource : IExternalFlightTrafficSource
    {
        private readonly ExternalFlightTrafficSnapshot? _snapshot;
        private readonly Exception? _error;

        public FakeSource(ExternalFlightTrafficSnapshot snapshot)
        {
            _snapshot = snapshot;
        }

        public FakeSource(Exception error)
        {
            _error = error;
        }

        public string SourceId => "ext-demo";
        public string SourceLabel => "测试外部源";

        public Task<ExternalFlightTrafficSnapshot> GetSnapshotAsync(
            CancellationToken cancellationToken = default) =>
            _error is not null
                ? Task.FromException<ExternalFlightTrafficSnapshot>(_error)
                : Task.FromResult(_snapshot!);
    }
}
