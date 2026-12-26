using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MultiplayerTrafficPresenterTests
{
    [TestMethod]
    public void UnavailableCapabilityNeverReportsZeroMultiplayerCount()
    {
        var view = MultiplayerTrafficPresenter.Present(
            MultiplayerCapabilityInfo.Unavailable("未接入适配器"),
            [new MultiplayerObservedTarget("a", "CCA1234", true, DateTimeOffset.UtcNow)]);
        Assert.IsFalse(view.MultiplayerCountKnown);
        Assert.IsNull(view.MultiplayerVisibleCount);
        Assert.IsFalse(view.Targets.Single().IsConfirmedMultiplayer);
        StringAssert.Contains(view.StatusText, "不等同于联机人数为零");
    }

    [TestMethod]
    public void SimulatorOnlySourceNeverLabelsTargetsAsMultiplayer()
    {
        var view = MultiplayerTrafficPresenter.Present(
            MultiplayerCapabilityInfo.SimulatorOnly("当前场景可见航空器"),
            [new MultiplayerObservedTarget("a", "CES1234", true, DateTimeOffset.UtcNow)]);
        Assert.AreEqual(MultiplayerDataCapability.SimulatorOnly, view.Capability);
        Assert.IsFalse(view.MultiplayerCountKnown);
        Assert.IsFalse(view.Targets.Single().IsConfirmedMultiplayer);
        StringAssert.Contains(view.Targets.Single().SourceLabel, "未确认");
    }

    [TestMethod]
    public void ConfirmedMultiplayerSourceCountsOnlyExplicitTargets()
    {
        var view = MultiplayerTrafficPresenter.Present(
            MultiplayerCapabilityInfo.Observable("50 公里内已列出目标", true),
            [
                new MultiplayerObservedTarget("a", "CCA1234", true, DateTimeOffset.UtcNow),
                new MultiplayerObservedTarget("b", "CES5678", false, DateTimeOffset.UtcNow),
                new MultiplayerObservedTarget("b", "dup", true, DateTimeOffset.UtcNow)
            ]);
        Assert.IsTrue(view.MultiplayerCountKnown);
        Assert.AreEqual(1, view.MultiplayerVisibleCount);
        Assert.AreEqual(2, view.Targets.Count);
        Assert.IsTrue(view.Targets[0].IsConfirmedMultiplayer);
        Assert.IsFalse(view.Targets[1].IsConfirmedMultiplayer);
        StringAssert.Contains(view.VisibleScopeText, "50 公里");
    }

    [TestMethod]
    public void CapabilityWithoutEnumerationKeepsCountUnknown()
    {
        var view = MultiplayerTrafficPresenter.Present(
            MultiplayerCapabilityInfo.Observable("可见范围未知", false), null);
        Assert.IsTrue(view.MultiplayerCountKnown == false);
        Assert.IsNull(view.MultiplayerVisibleCount);
        StringAssert.Contains(view.StatusText, "无法枚举目标");
    }
}
