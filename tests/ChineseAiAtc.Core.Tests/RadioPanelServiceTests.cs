using Microsoft.VisualStudio.TestTools.UnitTesting;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class RadioPanelServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    private static RadioPanelShortcutBinding[] DefaultShortcuts() =>
    [
        new RadioPanelShortcutBinding
        {
            Action = RadioPanelShortcutAction.PushToTalk, Key = "F8"
        },
        new RadioPanelShortcutBinding
        {
            Action = RadioPanelShortcutAction.Readback, Key = "F9"
        },
        new RadioPanelShortcutBinding
        {
            Action = RadioPanelShortcutAction.FrequencyTransfer, Key = "F10"
        }
    ];

    [TestMethod]
    public void DefaultShortcutsPassConflictCheck()
    {
        var analysis = RadioPanelShortcutAnalyzer.Analyze(DefaultShortcuts());

        Assert.IsTrue(analysis.IsValid);
        Assert.AreEqual(0, analysis.Conflicts.Count);
        Assert.AreEqual(0, analysis.Issues.Count);
    }

    [TestMethod]
    public void SharedReadbackAndTransferKeyIsHardConflict()
    {
        var analysis = RadioPanelShortcutAnalyzer.Analyze(
        [
            new RadioPanelShortcutBinding
            {
                Action = RadioPanelShortcutAction.PushToTalk, Key = "F8"
            },
            new RadioPanelShortcutBinding
            {
                Action = RadioPanelShortcutAction.Readback, Key = "F9"
            },
            new RadioPanelShortcutBinding
            {
                Action = RadioPanelShortcutAction.FrequencyTransfer, Key = "f9"
            }
        ]);

        Assert.IsFalse(analysis.IsValid);
        Assert.AreEqual(1, analysis.Conflicts.Count);
        StringAssert.Contains(analysis.Conflicts[0].Message, "一次按键不能同时授权复诵与转频");
        Assert.AreEqual(2, analysis.Conflicts[0].Actions.Count);
    }

    [TestMethod]
    public void InvalidAndMissingShortcutKeysAreReported()
    {
        var analysis = RadioPanelShortcutAnalyzer.Analyze(
        [
            new RadioPanelShortcutBinding
            {
                Action = RadioPanelShortcutAction.PushToTalk, Key = "F8"
            },
            new RadioPanelShortcutBinding
            {
                Action = RadioPanelShortcutAction.Readback, Key = "9"
            }
        ]);

        Assert.IsFalse(analysis.IsValid);
        Assert.IsTrue(analysis.Issues.Any(issue => issue.Contains("键位“9”无效")));
        Assert.IsTrue(analysis.Issues.Any(issue => issue.Contains("未设置转频快捷键")));
    }

    [TestMethod]
    public void BuildReportsMissingAndStaleRadiosExplicitly()
    {
        var missing = RadioPanelService.Build(new RadioPanelRequest
        {
            AircraftKey = "A1",
            Radios =
            [
                new RadioState
                {
                    RadioUnit = RadioUnit.COM1,
                    IsAvailable = true,
                    ActiveFrequencyMHz = 118.5m,
                    StandbyFrequencyMHz = 121.5m,
                    ObservedAt = Now
                }
            ],
            SimulatorTransmitRadio = RadioUnit.COM1,
            ShortcutBindings = DefaultShortcuts(),
            NowUtc = Now
        });
        var com1 = missing.Devices.Single(device => device.Unit == RadioUnit.COM1);
        var com2 = missing.Devices.Single(device => device.Unit == RadioUnit.COM2);
        Assert.IsTrue(com1.IsAvailable);
        Assert.AreEqual("118.500 MHz", com1.ActiveText);
        Assert.AreEqual("121.500 MHz", com1.StandbyText);
        Assert.AreEqual("未提供", com2.StatusText);
        Assert.AreEqual("缺测", com2.ActiveText);
        Assert.IsTrue(missing.Issues.Contains("未取得 COM2 无线电状态。"));
        Assert.AreEqual(RadioPanelContactStatus.NoSession, missing.ContactStatus);

        var stale = RadioPanelService.Build(new RadioPanelRequest
        {
            AircraftKey = "A1",
            Radios =
            [
                new RadioState
                {
                    RadioUnit = RadioUnit.COM1,
                    IsAvailable = true,
                    ActiveFrequencyMHz = 118.5m,
                    StandbyFrequencyMHz = 121.5m,
                    ObservedAt = Now.AddSeconds(-5)
                }
            ],
            SimulatorTransmitRadio = RadioUnit.COM1,
            ShortcutBindings = DefaultShortcuts(),
            NowUtc = Now
        });
        var staleCom1 = stale.Devices.Single(device => device.Unit == RadioUnit.COM1);
        Assert.IsTrue(staleCom1.IsStale);
        Assert.IsFalse(staleCom1.IsAvailable);
        Assert.AreEqual("过期", staleCom1.ActiveText);
        Assert.IsTrue(stale.Issues.Contains("COM1 无线电状态已过期。"));
    }

    [TestMethod]
    public void BuildShowsContactAndSendResultFromSession()
    {
        var view = RadioPanelService.Build(new RadioPanelRequest
        {
            AircraftKey = "A1",
            Session = new AtcSessionSummary
            {
                AircraftKey = "A1",
                Callsign = "CES1234",
                ActiveStation = AtcStation.ClearanceDelivery,
                ExpectedNextStation = AtcStation.Ground,
                HasPendingReadback = true,
                LastControllerResponse = "可以推出"
            },
            Radios =
            [
                new RadioState
                {
                    RadioUnit = RadioUnit.COM1,
                    IsAvailable = true,
                    ActiveFrequencyMHz = 121.7m,
                    StandbyFrequencyMHz = 118.1m,
                    ObservedAt = Now
                },
                new RadioState
                {
                    RadioUnit = RadioUnit.COM2,
                    IsAvailable = true,
                    ActiveFrequencyMHz = 118.1m,
                    StandbyFrequencyMHz = 121.7m,
                    ObservedAt = Now
                }
            ],
            SimulatorTransmitRadio = RadioUnit.COM1,
            ShortcutBindings = DefaultShortcuts(),
            NowUtc = Now
        });

        Assert.IsTrue(view.HasSession);
        Assert.AreEqual(RadioPanelContactStatus.ContactEstablished, view.ContactStatus);
        StringAssert.Contains(view.ContactText, "当前联系");
        StringAssert.Contains(view.ContactText, "下一席位");
        StringAssert.Contains(view.ContactText, "有待确认的复诵");
        StringAssert.Contains(view.SendResultText, "可以推出");
        Assert.IsTrue(view.Shortcuts.IsValid);
    }

    [TestMethod]
    public void PendingHandoffAwaitingRadioConfirmationAndUnavailableTransmitAreReported()
    {
        var view = RadioPanelService.Build(new RadioPanelRequest
        {
            AircraftKey = "A1",
            Session = new AtcSessionSummary
            {
                ActiveStation = AtcStation.Ground,
                PendingHandoffStation = AtcStation.Tower
            },
            Radios =
            [
                new RadioState
                {
                    RadioUnit = RadioUnit.COM1,
                    IsAvailable = false,
                    ObservedAt = Now
                }
            ],
            SimulatorTransmitRadio = RadioUnit.COM1,
            SelectedTransmitRadio = RadioUnit.COM1,
            ShortcutBindings = DefaultShortcuts(),
            NowUtc = Now
        });

        Assert.AreEqual(
            RadioPanelContactStatus.AwaitingRadioConfirmation, view.ContactStatus);
        StringAssert.Contains(view.ContactText, "等待无线电确认");
        Assert.IsTrue(view.Issues.Contains("COM1 无线电不可用。"));
        Assert.IsTrue(view.Issues.Contains("发射电台 COM1 当前不可用。"));
    }

    [TestMethod]
    public void InvalidTransmitRadioSelectionIsReported()
    {
        var view = RadioPanelService.Build(new RadioPanelRequest
        {
            AircraftKey = "A1",
            SimulatorTransmitRadio = RadioUnit.COM1,
            SelectedTransmitRadio = RadioUnit.COM3,
            ShortcutBindings = DefaultShortcuts(),
            NowUtc = Now
        });

        Assert.IsTrue(view.Issues.Any(issue => issue.Contains("不受该面板支持")));
    }
}
