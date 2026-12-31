using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostRadioHandoffCompositionTests
{
    private static string Data => Path.Combine(AppContext.BaseDirectory, "data");

    private sealed class SilentTransport : IBridgeRadioV2Transport
    {
        public bool IsConnected => false;
        public Guid ProcessInstance => Guid.Empty;
        public long ConnectionGeneration => 0;
        public long ControlEpoch => 0;
        public BridgeTelemetryObservation? LatestTelemetry => null;
        public Task<BridgeRadioCommandResult> SendRadioCommandAsync(BridgeRadioTransportBinding binding, BridgeRadioCommandKind kind,
            RadioUnit unit, int expectedActiveKhz, int? expectedStandbyKhz, int? targetKhz,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(BridgeRadioCommandResult.Local("not_connected"));
        public Task<BridgeRadioSettlement?> WaitForRadioSettlementAsync(BridgeRadioTransportBinding binding, ulong id,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<BridgeRadioSettlement?>(null);
    }

    [TestMethod]
    public void ExplicitCompositionRequiresTransportAndValidData()
    {
        var sessions = new HostSessionWorkspace(new AtcSessionManager());
        var transport = new SilentTransport();
        Assert.IsFalse(HostRadioHandoffComposition.TryCreate(sessions, Data, null!, null,
            out var none, out var nullMessage));
        Assert.IsNull(none);
        StringAssert.Contains(nullMessage, "不可用");

        Assert.IsFalse(HostRadioHandoffComposition.TryCreate(sessions, Path.Combine(Data, "missing"), transport,
            null, out var missing, out var missingMessage));
        Assert.IsNull(missing);
        StringAssert.Contains(missingMessage, "不可用");

        Assert.IsTrue(HostRadioHandoffComposition.TryCreate(sessions, Data, transport, null,
            out var production, out var message), message);
        Assert.IsNotNull(production);
        Assert.IsNotNull(production!.Controller);
        Assert.IsNotNull(production.ControlSource);
        Assert.IsNotNull(production.RouteSource);
        Assert.IsNotNull(production.Availability);
        Assert.IsNotNull(production.Workspace);
        StringAssert.Contains(message, "显式组合");
    }

    [TestMethod]
    public void LiveBridgeCompositionStaysUnavailableUntilAChildHostExists()
    {
        var sessions = new HostSessionWorkspace(new AtcSessionManager());
        Assert.IsTrue(HostRadioHandoffComposition.TryCreateFromLiveBridge(sessions, Data, () => null, null,
            out var production, out var message), message);
        Assert.IsNotNull(production);
        var status = production!.Workspace.GetStatus(null);
        Assert.AreEqual(HostHandoffStage.Unavailable, status.Stage);
        StringAssert.Contains(status.Message, "不可用");
    }
    [TestMethod]
    public void ExplicitLiveIdentityCompositionDoesNotRequireLedger()
    {
        var dir = Path.Combine(Path.GetTempPath(), "atc-live-handoff-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            foreach (var file in new[] {"airport-catalog.json", "frequency-plan.json", "real-atc-airspace.json"})
                File.Copy(Path.Combine(Data, file), Path.Combine(dir, file));
            Assert.IsTrue(HostRadioHandoffComposition.TryCreate(new HostSessionWorkspace(), dir,
                new SilentTransport(), null, null, out var production, out var message,
                new HostLivePlanAirportIdentity()), message);
            Assert.IsNotNull(production);
            Assert.AreEqual(HostHandoffStage.Unavailable, production!.Workspace.GetStatus(null).Stage);
        }
        finally { Directory.Delete(dir, true); }
    }
}
