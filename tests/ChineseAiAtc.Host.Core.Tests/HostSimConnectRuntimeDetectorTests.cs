using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostSimConnectRuntimeDetectorTests
{
    private static HostSimConnectRuntimeDetector Detector(
        string? running = null,
        IReadOnlyList<string>? installs = null,
        string? bridgeDir = null,
        IReadOnlyList<string>? sdkRoots = null,
        Func<string, bool>? exists = null) =>
        new(() => running,
            () => installs ?? [],
            () => bridgeDir,
            () => sdkRoots ?? [],
            exists ?? (_ => false));

    [TestMethod]
    public void Detect_RunningSimulatorInternalDll_WinsWithoutSdk()
    {
        var gameDir = @"C:\XboxGames\Microsoft Flight Simulator 2024\Content";
        var expected = Path.Combine(gameDir, "SimConnect_internal.dll");
        var result = Detector(running: gameDir,
            sdkRoots: [@"C:\MSFS 2024 SDK"],
            exists: path => path == expected).Detect();
        Assert.IsTrue(result.Found);
        Assert.AreEqual(expected, result.DllPath);
        Assert.AreEqual(HostSimConnectRuntimeSource.RunningSimulator, result.Source);
    }

    [TestMethod]
    public void Detect_SteamInstallDirectory_IsProbedBeforeSdk()
    {
        var steam = @"D:\SteamLibrary\steamapps\common\Microsoft Flight Simulator 2024";
        var expected = Path.Combine(steam, "SimConnect_internal.dll");
        var detector = Detector(installs: [steam],
            sdkRoots: [@"C:\MSFS 2024 SDK"],
            exists: path => path == expected
                || path.EndsWith(@"SimConnect SDK\lib\SimConnect.dll", StringComparison.Ordinal));
        var result = detector.Detect();
        Assert.IsTrue(result.Found);
        Assert.AreEqual(HostSimConnectRuntimeSource.SimulatorInstall, result.Source);
        var candidates = detector.Candidates();
        Assert.AreEqual(HostSimConnectRuntimeSource.DeveloperSdk, candidates[^1].Source);
    }

    [TestMethod]
    public void Detect_NothingFound_GuidanceNeverAsksForManualDllOrSdk()
    {
        var result = Detector().Detect();
        Assert.IsFalse(result.Found);
        Assert.AreEqual(HostSimConnectRuntimeSource.NotFound, result.Source);
        StringAssert.Contains(result.Message, "不需要手动找 DLL");
        StringAssert.Contains(result.Message, "不需要安装开发 SDK");
        StringAssert.Contains(result.Message, "验证/修复");
    }

    [TestMethod]
    public void Candidates_DeduplicateCaseInsensitively()
    {
        var detector = Detector(
            running: @"C:\Sim\Content",
            installs: [@"c:\sim\content", @"C:\Sim"]);
        var paths = detector.Candidates().Select(c => c.Path).ToList();
        Assert.AreEqual(paths.Count,
            paths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [TestMethod]
    public void ParseSteamLibraryPaths_ExtractsEscapedPaths()
    {
        var vdf = "\"libraryfolders\"\n{\n \"0\" { \"path\" \"C:\\\\Program Files (x86)\\\\Steam\" }\n"
            + " \"1\" { \"path\" \"D:\\\\SteamLibrary\" }\n}";
        var paths = HostSimConnectRuntimeDetector.ParseSteamLibraryPaths(vdf);
        CollectionAssert.AreEqual(
            new[] { @"C:\Program Files (x86)\Steam", @"D:\SteamLibrary" }, paths.ToList());
    }

    [TestMethod]
    public async Task OneClick_ManagedProbeMiss_DoesNotBlockNativeConnection()
    {
        var dir = Path.Combine(Path.GetTempPath(), "atc-simconnect-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "bridge"));
        try
        {
            File.WriteAllBytes(
                Path.Combine(dir, "bridge", HostBridgeConnectionSettingsStore.BridgeExecutableName),
                [0x4D, 0x5A]);
            var starts = 0;
            var launcher = new CountingLauncher(() => starts++);
            var connector = new HostBridgeOneClickConnector(launcher, dir,
                new HostBridgeOneClickOptions
                {
                    SimConnectRuntimeDetector = () => new HostSimConnectRuntimeResult(
                        false, null, HostSimConnectRuntimeSource.NotFound,
                        HostSimConnectRuntimeDetector.MissingGuidance)
                });
            var result = await connector.ConnectAsync(null);
            Assert.IsTrue(result.Success);
            Assert.AreEqual(HostBridgeOneClickFailure.None, result.Failure);
            Assert.AreEqual(1, starts);
            await connector.DisposeAsync();
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private sealed class ConnectedHandle : IBridgeConnectionHandle
    {
        public bool IsConnected => true;
        public bool HasExited => false;
        public string? FailureReason => null;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class CountingLauncher(Action onStart) : IBridgeConnectionLauncher
    {
        public Task<IBridgeConnectionHandle> StartAsync(
            string bridgePath, CancellationToken cancellationToken)
        {
            onStart();
            return Task.FromResult<IBridgeConnectionHandle>(new ConnectedHandle());
        }
    }
}
