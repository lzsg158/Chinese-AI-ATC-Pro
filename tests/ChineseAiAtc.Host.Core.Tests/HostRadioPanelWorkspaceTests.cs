using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostRadioPanelWorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void BridgeRadioTelemetryMapsFrequenciesAndTransmitRadio()
    {
        Assert.IsTrue(BridgeRadioTelemetryParser.TryParse(
            """
            {"com1Khz":118500,"com2Khz":121500,"com1StandbyKhz":136975,
             "com2StandbyKhz":121000,"transmitRadio":1}
            """, Now, out var telemetry));

        Assert.AreEqual(118.5m, telemetry.Com1.ActiveFrequencyMHz);
        Assert.AreEqual(136.975m, telemetry.Com1.StandbyFrequencyMHz);
        Assert.AreEqual(121.5m, telemetry.Com2.ActiveFrequencyMHz);
        Assert.AreEqual(121.0m, telemetry.Com2.StandbyFrequencyMHz);
        Assert.AreEqual(RadioUnit.COM1, telemetry.TransmitRadio);
        Assert.AreEqual(Now, telemetry.Com1.ObservedAt);
        Assert.AreEqual(0, telemetry.Issues.Count);
        Assert.IsTrue(telemetry.HasRadioData);
    }

    [TestMethod]
    public void InvalidRadioFieldsStayUnknownAndAreReported()
    {
        Assert.IsTrue(BridgeRadioTelemetryParser.TryParse(
            """
            {"com1Khz":117000,"com2Khz":121500,"transmitRadio":3}
            """, Now, out var telemetry));

        Assert.IsNull(telemetry.Com1.ActiveFrequencyMHz);
        Assert.AreEqual(121.5m, telemetry.Com2.ActiveFrequencyMHz);
        Assert.IsNull(telemetry.TransmitRadio);
        Assert.IsTrue(telemetry.Issues.Any(issue => issue.Contains("com1Khz 无效")));
        Assert.IsTrue(telemetry.Issues.Any(issue => issue.Contains("transmitRadio 无效")));
    }

    [TestMethod]
    public void MalformedJsonIsRejected()
    {
        Assert.IsFalse(BridgeRadioTelemetryParser.TryParse(
            "not-json", Now, out _));
        Assert.IsFalse(BridgeRadioTelemetryParser.TryParse("[]", Now, out _));
        Assert.IsFalse(BridgeRadioTelemetryParser.TryParse("", Now, out _));
    }

    [TestMethod]
    public void ShortcutStoreRoundTripsAndRejectsConflictingSave()
    {
        var path = Path.Combine(
            Path.GetTempPath(), $"radio-shortcuts-{Guid.NewGuid():N}.json");
        try
        {
            var store = new HostRadioPanelShortcutStore(path);
            store.Load();
            Assert.IsFalse(store.HadLoadWarning);
            Assert.AreEqual("F8", store.Settings.PttKey);
            Assert.AreEqual("F9", store.Settings.ReadbackKey);
            Assert.AreEqual("F10", store.Settings.FrequencyTransferKey);

            store.Save(new HostRadioPanelShortcutSettings
            {
                PttKey = "F5",
                ReadbackKey = "F6",
                FrequencyTransferKey = "F7"
            });
            var reloaded = new HostRadioPanelShortcutStore(path);
            reloaded.Load();
            Assert.IsFalse(reloaded.HadLoadWarning);
            Assert.AreEqual("F5", reloaded.Settings.PttKey);
            Assert.AreEqual("F6", reloaded.Settings.ReadbackKey);
            Assert.AreEqual("F7", reloaded.Settings.FrequencyTransferKey);

            Assert.ThrowsException<ArgumentException>(() => store.Save(
                new HostRadioPanelShortcutSettings
                {
                    PttKey = "F5",
                    ReadbackKey = "F6",
                    FrequencyTransferKey = "F6"
                }));
            reloaded = new HostRadioPanelShortcutStore(path);
            reloaded.Load();
            Assert.AreEqual("F7", reloaded.Settings.FrequencyTransferKey);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public void InvalidShortcutFileFallsBackToDefaultsWithWarning()
    {
        var path = Path.Combine(
            Path.GetTempPath(), $"radio-shortcuts-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(path,
                """
                {"version":1,"pttKey":"F8","readbackKey":"F9","frequencyTransferKey":"F9"}
                """);
            var store = new HostRadioPanelShortcutStore(path);
            store.Load();

            Assert.IsTrue(store.HadLoadWarning);
            Assert.AreEqual("F10", store.Settings.FrequencyTransferKey);
            StringAssert.Contains(store.LoadStatus, "已忽略并使用默认值");
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public void WorkspaceBuildsFreshAndStalePanelFromLatestTelemetry()
    {
        var workspace = new HostRadioPanelWorkspace();
        workspace.ObserveTelemetry(
            """
            {"com1Khz":118500,"com2Khz":121500,"transmitRadio":1}
            """, Now);

        var fresh = workspace.Build("A1", null, null, Now.AddSeconds(1));
        var com1 = fresh.Devices.Single(device => device.Unit == RadioUnit.COM1);
        Assert.AreEqual("118.500 MHz", com1.ActiveText);
        Assert.IsTrue(com1.IsAvailable);
        Assert.AreEqual(RadioUnit.COM1, fresh.SimulatorTransmitRadio);
        Assert.AreEqual(RadioUnit.COM1, fresh.SelectedTransmitRadio);

        var stale = workspace.Build("A1", null, null, Now.AddSeconds(5));
        var staleCom1 = stale.Devices.Single(device => device.Unit == RadioUnit.COM1);
        Assert.IsTrue(staleCom1.IsStale);
        Assert.AreEqual("过期", staleCom1.ActiveText);
        Assert.IsTrue(stale.Issues.Contains("COM1 无线电状态已过期。"));
    }

    [TestMethod]
    public void WorkspaceWithoutStoreUsesDefaultsAndCannotSave()
    {
        var workspace = new HostRadioPanelWorkspace();

        Assert.IsFalse(workspace.HasShortcutStore);
        Assert.AreEqual("F8", workspace.Shortcuts.PttKey);
        Assert.IsFalse(workspace.TrySaveShortcuts(new(), out var message));
        StringAssert.Contains(message, "未保存");
    }

    [TestMethod]
    public void ShortcutConflictFailureMessageHasNoParameterSuffix()
    {
        var path = Path.Combine(
            Path.GetTempPath(), $"radio-shortcuts-{Guid.NewGuid():N}.json");
        try
        {
            var store = new HostRadioPanelShortcutStore(path);
            store.Load();
            var workspace = new HostRadioPanelWorkspace(store);

            Assert.IsFalse(workspace.TrySaveShortcuts(new HostRadioPanelShortcutSettings
            {
                PttKey = "F8",
                ReadbackKey = "F12",
                FrequencyTransferKey = "F8"
            }, out var message));
            StringAssert.Contains(message, "同时绑定");
            Assert.IsFalse(message.Contains("Parameter", StringComparison.Ordinal));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [TestMethod]
    public void WorkspaceReportsManualTuningAndClearsItOnTelemetryClear()
    {
        var workspace = new HostRadioPanelWorkspace();
        workspace.ObserveTelemetry(
            """
            {"com1Khz":118500,"com2Khz":121500,"transmitRadio":1}
            """, Now);

        var baseline = workspace.Build("A1", null, null, Now.AddSeconds(1));
        Assert.IsFalse(baseline.Issues.Any(issue => issue.Contains("检测到驾驶舱手调")));

        workspace.ObserveTelemetry(
            """
            {"com1Khz":119000,"com2Khz":121500,"transmitRadio":1}
            """, Now.AddSeconds(2));

        var manual = workspace.Build("A1", null, null, Now.AddSeconds(3));
        Assert.IsTrue(manual.Issues.Any(issue =>
            issue.Contains("检测到驾驶舱手调 COM1")
            && issue.Contains("118.500") && issue.Contains("119.000")));

        workspace.ClearTelemetry();
        var cleared = workspace.Build("A1", null, null, Now.AddSeconds(4));
        Assert.IsFalse(cleared.Issues.Any(issue => issue.Contains("检测到驾驶舱手调")));

        workspace.ObserveTelemetry(
            """
            {"com1Khz":119000,"com2Khz":121500,"transmitRadio":1}
            """, Now.AddSeconds(5));

        var baselineAgain = workspace.Build("A1", null, null, Now.AddSeconds(6));
        Assert.IsFalse(baselineAgain.Issues.Any(issue => issue.Contains("检测到驾驶舱手调")));
    }
}
