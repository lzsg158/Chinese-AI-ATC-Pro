using ChineseAiAtc.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostBridgeConnectionSettingsStoreTests
{
    private string _dir = string.Empty;

    [TestInitialize]
    public void Init()
    {
        _dir = Path.Combine(Path.GetTempPath(), "atc-bridge-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private string MakeBridge(string subdir = "")
    {
        var dir = string.IsNullOrEmpty(subdir) ? _dir : Path.Combine(_dir, subdir);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, HostBridgeConnectionSettingsStore.BridgeExecutableName);
        File.WriteAllBytes(path, [0x4D, 0x5A]);
        return path;
    }

    [TestMethod]
    public void SaveAndLoad_RemembersValidBridgePathAndStation()
    {
        var bridge = MakeBridge();
        var file = Path.Combine(_dir, "bridge-connection.json");
        var store = new HostBridgeConnectionSettingsStore(file);
        Assert.IsTrue(store.Save(bridge, 3));

        var reloaded = new HostBridgeConnectionSettingsStore(file);
        reloaded.Load();
        Assert.AreEqual(bridge, reloaded.Settings.BridgePath);
        Assert.AreEqual(3, reloaded.Settings.StationIndex);
    }

    [TestMethod]
    public void LegacyDefaultMigratesToAutomaticButNewManualSelectionIsRetained()
    {
        var file = Path.Combine(_dir, "bridge-connection.json");
        File.WriteAllText(file, """{"stationIndex":2}""");
        var store = new HostBridgeConnectionSettingsStore(file);
        store.Load();
        Assert.AreEqual(HostBridgeConnectionSettings.AutomaticStationIndex, store.Settings.StationIndex);
        Assert.IsTrue(store.Save(null, 2));
        store.Load();
        Assert.AreEqual(2, store.Settings.StationIndex);
        Assert.IsTrue(store.Save(null, HostBridgeConnectionSettings.AutomaticStationIndex));
        store.Load();
        Assert.AreEqual(HostBridgeConnectionSettings.AutomaticStationIndex, store.Settings.StationIndex);
    }

    [TestMethod]
    public void Load_DropsRememberedPathThatNoLongerExists()
    {
        var bridge = MakeBridge();
        var file = Path.Combine(_dir, "bridge-connection.json");
        Assert.IsTrue(new HostBridgeConnectionSettingsStore(file).Save(bridge, 2));
        File.Delete(bridge);

        var reloaded = new HostBridgeConnectionSettingsStore(file);
        reloaded.Load();
        Assert.IsNull(reloaded.Settings.BridgePath);
    }

    [TestMethod]
    public void Save_RejectsNonBridgeOrRelativePaths()
    {
        var file = Path.Combine(_dir, "bridge-connection.json");
        var store = new HostBridgeConnectionSettingsStore(file);
        Assert.IsTrue(store.Save("ChineseAiAtcBridge.exe", 2));
        Assert.IsNull(store.Settings.BridgePath);
        Assert.IsFalse(store.Save(null, -1));
    }

    [TestMethod]
    public void NewUnifiedPackageUsesItsOwnBridgeUnlessCustomWasExplicitlySelected()
    {
        var old = MakeBridge("old");
        var newPackage = Path.Combine(_dir, "new");
        var bundled = MakeBridge(Path.Combine("new", "bridge"));
        var file = Path.Combine(_dir, "bridge-connection.json");
        var store = new HostBridgeConnectionSettingsStore(file);
        Assert.IsTrue(store.Save(old, 2));
        store.Load();
        Assert.AreEqual(bundled,
            HostBridgeConnectionSettingsStore.SelectStartupBridgePath(newPackage, store.Settings));
        Assert.IsTrue(store.Save(old, 2, explicitCustomBridge: true));
        store.Load();
        Assert.AreEqual(old,
            HostBridgeConnectionSettingsStore.SelectStartupBridgePath(newPackage, store.Settings));
        File.Delete(old);
        store.Load();
        Assert.AreEqual(bundled,
            HostBridgeConnectionSettingsStore.SelectStartupBridgePath(newPackage, store.Settings));
        Assert.IsTrue(store.Save(bundled, 2));
        store.Load();
        Assert.AreEqual(bundled,
            HostBridgeConnectionSettingsStore.SelectStartupBridgePath(Path.Combine(_dir, "unbundled"), store.Settings));
    }

    [TestMethod]
    public void DiscoverBundledBridge_FindsBesideHostAndSubfolderOnly()
    {
        Assert.IsNull(HostBridgeConnectionSettingsStore.DiscoverBundledBridgePath(_dir));
        var sub = MakeBridge("bridge");
        Assert.AreEqual(sub,
            HostBridgeConnectionSettingsStore.DiscoverBundledBridgePath(_dir));
        var beside = MakeBridge();
        Assert.AreEqual(beside,
            HostBridgeConnectionSettingsStore.DiscoverBundledBridgePath(_dir));
    }

    [TestMethod]
    public void SessionRefresh_PreservesUnchangedSummaryIdentity()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("sim:user", "N7378B", AtcStation.Ground);
        var before = workspace.Sessions.Single();
        workspace.Refresh();
        Assert.AreSame(before, workspace.Sessions.Single());
    }
}
