using Microsoft.VisualStudio.TestTools.UnitTesting;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MainDashboardServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    private static AtcSessionSummary Session() => new()
    {
        AircraftKey = "sim:user",
        SessionId = "session-1",
        Callsign = "CCA1234",
        ActiveStation = AtcStation.Ground,
        ExpectedNextStation = AtcStation.Tower,
        HasPendingReadback = true,
        HistoryCount = 3,
        LastControllerResponse = "地面，沿 A 滑行。"
    };

    private static RadioPanelView Radio() => new()
    {
        AircraftKey = "sim:user",
        Callsign = "CCA1234",
        HasSession = true,
        ActiveStation = AtcStation.Ground,
        ExpectedNextStation = AtcStation.Tower,
        ContactStatus = RadioPanelContactStatus.ContactEstablished,
        ContactText = "当前联系 地面。下一席位 塔台。",
        HasPendingReadback = true,
        TransmitSummary = "COM1 为发射电台。",
        SendResultText = "最近发送结果：地面，沿 A 滑行。",
        Devices =
        [
            new RadioPanelDeviceView { Unit = RadioUnit.COM1, IsAvailable = true },
            new RadioPanelDeviceView { Unit = RadioUnit.COM2, IsAvailable = true }
        ]
    };

    [TestMethod]
    public void Build_WithoutSession_ShowsExplicitEmptyStates()
    {
        var view = MainDashboardService.Build(new DashboardRequest
        {
            Connection = DashboardConnectionState.Disconnected,
            NowUtc = Now
        });

        Assert.AreEqual("连接：未连接。", view.ConnectionText);
        StringAssert.Contains(view.StationText, "未选择会话");
        StringAssert.Contains(view.ExchangeText, "无活动会话");
        StringAssert.Contains(view.RadioText, "无活动会话");
        StringAssert.Contains(view.TakeoverText, "未选择会话");
        Assert.AreEqual(0, view.Issues.Count);
        Assert.AreEqual(7, view.Pages.Count);
    }

    [TestMethod]
    public void Build_ConnectedSessionAndRadio_ShowsSharedSnapshot()
    {
        var view = MainDashboardService.Build(new DashboardRequest
        {
            Session = Session(),
            Connection = DashboardConnectionState.Connected,
            Radio = Radio(),
            TakeoverActive = false,
            TrafficTargetCount = 2,
            NowUtc = Now
        });

        StringAssert.Contains(view.ConnectionText, "Bridge 已连接");
        StringAssert.Contains(view.ConnectionText, "交通目标 2 架");
        StringAssert.Contains(view.StationText, "CCA1234 / 地面");
        StringAssert.Contains(view.StationText, "下一席位 塔台");
        StringAssert.Contains(view.ExchangeText, "最近回复：地面，沿 A 滑行。");
        StringAssert.Contains(view.ExchangeText, "通话 3 次");
        StringAssert.Contains(view.ExchangeText, "等待复诵确认");
        StringAssert.Contains(view.RadioText, "当前联系 地面");
        StringAssert.Contains(view.RadioText, "COM1 为发射电台");
        StringAssert.Contains(view.RadioText, "最近发送结果");
        StringAssert.Contains(view.TakeoverText, "未接管");
        Assert.AreEqual(0, view.Issues.Count);
    }

    [TestMethod]
    public void Build_WaitingForTelemetry_ShowsDetail()
    {
        var view = MainDashboardService.Build(new DashboardRequest
        {
            Connection = DashboardConnectionState.WaitingForTelemetry,
            ConnectionDetail = "SimConnect 已连接，等待有效遥测。",
            NowUtc = Now
        });

        StringAssert.Contains(view.ConnectionText, "等待有效遥测");
        StringAssert.Contains(view.ConnectionText, "SimConnect 已连接");
    }

    [TestMethod]
    public void Build_MissingRadioAndUnknownTakeover_ReportsIssues()
    {
        var session = Session() with
        {
            ExpectedNextStation = null,
            PendingHandoffStation = AtcStation.Tower,
            HasPendingReadback = false
        };
        var view = MainDashboardService.Build(new DashboardRequest
        {
            Session = session,
            Connection = DashboardConnectionState.Disconnected,
            Radio = null,
            TakeoverActive = null,
            NowUtc = Now
        });

        StringAssert.Contains(view.StationText, "等待转至 塔台");
        StringAssert.Contains(view.RadioText, "尚未读取无线电快照");
        StringAssert.Contains(view.TakeoverText, "状态未知");
        CollectionAssert.Contains(view.Issues.ToList(), "尚未读取无线电快照。");
        CollectionAssert.Contains(view.Issues.ToList(), "接管状态未知。");
    }

    [TestMethod]
    public void Build_RadioAwaitingConfirmation_KeepsIssuesVisible()
    {
        var session = Session() with
        {
            PendingHandoffStation = AtcStation.Tower,
            HasPendingReadback = false
        };
        var radio = new RadioPanelView
        {
            AircraftKey = "sim:user",
            Callsign = "CCA1234",
            HasSession = true,
            ActiveStation = AtcStation.Ground,
            PendingHandoffStation = AtcStation.Tower,
            ContactStatus = RadioPanelContactStatus.AwaitingRadioConfirmation,
            ContactText = "等待无线电确认转至 塔台。",
            Devices =
            [
                new RadioPanelDeviceView { Unit = RadioUnit.COM1, IsAvailable = true },
                new RadioPanelDeviceView { Unit = RadioUnit.COM2, IsAvailable = false, StatusText = "不可用" }
            ],
            Issues = ["COM2 无线电不可用。", "COM2 无线电不可用。"]
        };

        var view = MainDashboardService.Build(new DashboardRequest
        {
            Session = session,
            Connection = DashboardConnectionState.Connected,
            Radio = radio,
            TakeoverActive = true,
            NowUtc = Now
        });

        StringAssert.Contains(view.RadioText, "等待无线电确认转至 塔台");
        StringAssert.Contains(view.TakeoverText, "飞行员已接管");
        CollectionAssert.Contains(view.Issues.ToList(), "COM2 无线电不可用。");
        CollectionAssert.Contains(view.Issues.ToList(), "等待无线电确认转频。");
        Assert.AreEqual(1, view.Issues.Count(issue => issue == "COM2 无线电不可用。"));
    }

    [TestMethod]
    public void Catalog_ProvidesEveryDedicatedModulePage()
    {
        var pages = MainDashboardService.Pages;

        Assert.AreEqual(7, pages.Count);
        CollectionAssert.AreEquivalent(
            Enum.GetValues<ModulePageId>(),
            pages.Select(page => page.Id).ToArray());
        Assert.AreEqual(7, pages.Select(page => page.Title).Distinct().Count());
        Assert.AreEqual(ModulePageAvailability.Available,
            pages.Single(page => page.Id == ModulePageId.FlightPlanAndNavigation).Availability);
        Assert.AreEqual(ModulePageAvailability.Partial,
            pages.Single(page => page.Id == ModulePageId.AirportAndRadar).Availability);
        Assert.AreEqual(ModulePageAvailability.Partial,
            pages.Single(page => page.Id == ModulePageId.AccountAndUpdate).Availability);
        Assert.IsTrue(pages.All(page => page.Title.Length > 0
            && page.Summary.Length > 0 && page.AvailabilityText.Length > 0));
    }
}
