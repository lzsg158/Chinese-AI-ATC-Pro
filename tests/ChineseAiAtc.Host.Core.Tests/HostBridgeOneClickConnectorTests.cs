using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostBridgeOneClickConnectorTests
{
    private string _dir = string.Empty;

    [TestInitialize]
    public void Init()
    {
        _dir = Path.Combine(Path.GetTempPath(), "atc-oneclick-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private string MakeBundledBridge()
    {
        var bridgeDir = Path.Combine(_dir, "bridge");
        Directory.CreateDirectory(bridgeDir);
        var path = Path.Combine(bridgeDir, HostBridgeConnectionSettingsStore.BridgeExecutableName);
        File.WriteAllBytes(path, [0x4D, 0x5A]);
        return path;
    }

    private sealed class FakeHandle : IBridgeConnectionHandle
    {
        public bool IsConnected { get; set; }
        public bool HasExited { get; set; }
        public string? FailureReason { get; set; }
        public bool Disposed { get; private set; }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeLauncher(Func<string, IBridgeConnectionHandle> start)
        : IBridgeConnectionLauncher
    {
        public int StartCount { get; private set; }
        public string? LastPath { get; private set; }

        public Task<IBridgeConnectionHandle> StartAsync(
            string bridgePath, CancellationToken cancellationToken)
        {
            StartCount++;
            LastPath = bridgePath;
            return Task.FromResult(start(bridgePath));
        }
    }

    private HostBridgeOneClickConnector MakeConnector(
        IBridgeConnectionLauncher launcher,
        int connectAfterPolls = -1,
        FakeHandle? handle = null)
    {
        var polls = 0;
        var options = new HostBridgeOneClickOptions
        {
            ReadyTimeout = TimeSpan.FromSeconds(2),
            PollInterval = TimeSpan.FromMilliseconds(250),
            Delay = (_, _) =>
            {
                polls++;
                if (handle is not null && connectAfterPolls >= 0 && polls >= connectAfterPolls)
                    handle.IsConnected = true;
                return Task.CompletedTask;
            }
        };
        return new HostBridgeOneClickConnector(launcher, _dir, options);
    }

    [TestMethod]
    public async Task Connect_DiscoversBundledBridge_AndConnectsOnEvidence()
    {
        var bridge = MakeBundledBridge();
        var handle = new FakeHandle();
        var launcher = new FakeLauncher(_ => handle);
        var connector = MakeConnector(launcher, connectAfterPolls: 2, handle: handle);
        var states = new List<HostBridgeOneClickState>();
        connector.StatusChanged += (state, _) => states.Add(state);

        var result = await connector.ConnectAsync(preferredBridgePath: null);

        Assert.IsTrue(result.Success);
        Assert.IsFalse(result.AlreadyConnected);
        Assert.AreEqual(bridge, result.BridgePath);
        Assert.AreEqual(bridge, launcher.LastPath);
        Assert.AreEqual(HostBridgeOneClickState.Connected, connector.State);
        Assert.AreEqual(bridge, connector.ConnectedBridgePath);
        Assert.IsNull(connector.LastFailureMessage);
        CollectionAssert.Contains(states, HostBridgeOneClickState.Discovering);
        CollectionAssert.Contains(states, HostBridgeOneClickState.WaitingForReady);
        Assert.AreEqual(HostBridgeOneClickState.Connected, states[^1]);
    }

    [TestMethod]
    public async Task Connect_UsesExplicitUsablePath()
    {
        var bridge = MakeBundledBridge();
        var handle = new FakeHandle { IsConnected = true };
        var launcher = new FakeLauncher(_ => handle);
        var connector = MakeConnector(launcher);

        var result = await connector.ConnectAsync(bridge);

        Assert.IsTrue(result.Success);
        Assert.AreEqual(bridge, launcher.LastPath);
    }

    [TestMethod]
    public async Task Connect_NoBundledBridge_FailsClosedAndStaysIdle()
    {
        var launcher = new FakeLauncher(_ => new FakeHandle());
        var connector = MakeConnector(launcher);

        var result = await connector.ConnectAsync(preferredBridgePath: null);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(HostBridgeOneClickFailure.BridgeNotFound, result.Failure);
        Assert.AreEqual(0, launcher.StartCount);
        Assert.AreEqual(HostBridgeOneClickState.Idle, connector.State);
        Assert.IsNotNull(connector.LastFailureMessage);
        StringAssert.Contains(result.Message, "未找到内置 Bridge");
    }

    [TestMethod]
    public async Task Connect_InvalidExplicitPath_DoesNotSilentlyFallBackToBundled()
    {
        MakeBundledBridge();
        var launcher = new FakeLauncher(_ => new FakeHandle { IsConnected = true });
        var connector = MakeConnector(launcher);

        var result = await connector.ConnectAsync(Path.Combine(_dir, "nope.exe"));

        Assert.IsFalse(result.Success);
        Assert.AreEqual(HostBridgeOneClickFailure.InvalidBridgePath, result.Failure);
        Assert.AreEqual(0, launcher.StartCount);
        Assert.AreEqual(HostBridgeOneClickState.Idle, connector.State);
    }

    [TestMethod]
    public async Task Connect_LaunchThrows_ReportsReasonAndStaysIdle()
    {
        MakeBundledBridge();
        var launcher = new FakeLauncher(_ => throw new IOException("boom"));
        var connector = MakeConnector(launcher);

        var result = await connector.ConnectAsync(preferredBridgePath: null);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(HostBridgeOneClickFailure.LaunchFailed, result.Failure);
        StringAssert.Contains(result.Message, "boom");
        Assert.AreEqual(HostBridgeOneClickState.Idle, connector.State);
    }

    [TestMethod]
    public async Task Connect_ExitedBeforeReady_ReportsReasonAndDisposesHandle()
    {
        MakeBundledBridge();
        var handle = new FakeHandle { HasExited = true, FailureReason = "exit code 1" };
        var launcher = new FakeLauncher(_ => handle);
        var connector = MakeConnector(launcher);

        var result = await connector.ConnectAsync(preferredBridgePath: null);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(HostBridgeOneClickFailure.ExitedBeforeReady, result.Failure);
        StringAssert.Contains(result.Message, "exit code 1");
        StringAssert.Contains(result.Message, "不需要手动找 DLL");
        Assert.IsTrue(handle.Disposed);
        Assert.AreEqual(HostBridgeOneClickState.Idle, connector.State);
        Assert.IsNull(connector.ConnectedBridgePath);
    }

    [TestMethod]
    public async Task Connect_NativeLoaderMissing_ReportsRepairGuidance()
    {
        MakeBundledBridge();
        var handle = new FakeHandle
        {
            HasExited = true,
            FailureReason = "InvalidOperationException: simconnect_runtime_missing"
        };
        var launcher = new FakeLauncher(_ => handle);
        await using var connector = MakeConnector(launcher);

        var result = await connector.ConnectAsync(null);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(HostBridgeOneClickFailure.SimConnectRuntimeMissing, result.Failure);
        Assert.AreEqual(1, launcher.StartCount);
        Assert.IsTrue(handle.Disposed);
        StringAssert.Contains(result.Message, "不需要手动找 DLL");
        Assert.AreEqual(HostBridgeOneClickState.Idle, connector.State);
    }

    [TestMethod]
    public async Task Connect_NeverReady_TimesOutInsteadOfClaimingConnected()
    {
        MakeBundledBridge();
        var handle = new FakeHandle();
        var launcher = new FakeLauncher(_ => handle);
        var connector = MakeConnector(launcher);

        var result = await connector.ConnectAsync(preferredBridgePath: null);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(HostBridgeOneClickFailure.TimedOutWaitingForReady, result.Failure);
        Assert.IsTrue(handle.Disposed);
        Assert.AreEqual(HostBridgeOneClickState.Idle, connector.State);
    }

    [TestMethod]
    public async Task Connect_WhenAlreadyConnected_DoesNotRelaunch()
    {
        MakeBundledBridge();
        var handle = new FakeHandle { IsConnected = true };
        var launcher = new FakeLauncher(_ => handle);
        var connector = MakeConnector(launcher);

        var first = await connector.ConnectAsync(preferredBridgePath: null);
        var second = await connector.ConnectAsync(preferredBridgePath: null);

        Assert.IsTrue(first.Success);
        Assert.IsTrue(second.Success);
        Assert.IsTrue(second.AlreadyConnected);
        Assert.AreEqual(1, launcher.StartCount);
        Assert.AreEqual(HostBridgeOneClickState.Connected, connector.State);
    }

    [TestMethod]
    public async Task Connect_AfterFailure_CanRetryAndSucceed()
    {
        MakeBundledBridge();
        var attempts = 0;
        var launcher = new FakeLauncher(_ => ++attempts == 1
            ? new FakeHandle { HasExited = true }
            : new FakeHandle { IsConnected = true });
        var connector = MakeConnector(launcher);

        var first = await connector.ConnectAsync(preferredBridgePath: null);
        var second = await connector.ConnectAsync(preferredBridgePath: null);

        Assert.IsFalse(first.Success);
        Assert.IsTrue(second.Success);
        Assert.AreEqual(HostBridgeOneClickState.Connected, connector.State);
        Assert.IsNull(connector.LastFailureMessage);
    }

    [TestMethod]
    public async Task Connect_CancelledWhileWaiting_DisposesAndStaysIdle()
    {
        MakeBundledBridge();
        var handle = new FakeHandle();
        var launcher = new FakeLauncher(_ => handle);
        using var cts = new CancellationTokenSource();
        var options = new HostBridgeOneClickOptions
        {
            ReadyTimeout = TimeSpan.FromSeconds(30),
            PollInterval = TimeSpan.FromMilliseconds(250),
            Delay = (_, token) =>
            {
                cts.Cancel();
                token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }
        };
        var connector = new HostBridgeOneClickConnector(launcher, _dir, options);

        var result = await connector.ConnectAsync(null, cts.Token);

        Assert.IsFalse(result.Success);
        Assert.AreEqual(HostBridgeOneClickFailure.Cancelled, result.Failure);
        Assert.IsTrue(handle.Disposed);
        Assert.AreEqual(HostBridgeOneClickState.Idle, connector.State);
    }

    [TestMethod]
    public async Task Disconnect_DisposesHandleAndReturnsToIdle()
    {
        MakeBundledBridge();
        var handle = new FakeHandle { IsConnected = true };
        var connector = MakeConnector(new FakeLauncher(_ => handle));
        await connector.ConnectAsync(preferredBridgePath: null);

        await connector.DisconnectAsync();

        Assert.IsTrue(handle.Disposed);
        Assert.AreEqual(HostBridgeOneClickState.Idle, connector.State);
        Assert.IsNull(connector.ConnectedBridgePath);
    }

    [TestMethod]
    public void Constructor_RejectsInvalidTimingOptions()
    {
        var launcher = new FakeLauncher(_ => new FakeHandle());
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            new HostBridgeOneClickConnector(launcher, _dir,
                new HostBridgeOneClickOptions { ReadyTimeout = TimeSpan.Zero }));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            new HostBridgeOneClickConnector(launcher, _dir,
                new HostBridgeOneClickOptions
                {
                    ReadyTimeout = TimeSpan.FromSeconds(1),
                    PollInterval = TimeSpan.FromSeconds(2)
                }));
    }
}
