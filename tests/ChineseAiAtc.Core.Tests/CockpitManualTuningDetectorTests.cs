using Microsoft.VisualStudio.TestTools.UnitTesting;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CockpitManualTuningDetectorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    private static RadioState State(
        decimal? active, decimal? standby, DateTimeOffset observedAt, bool available = true) =>
        new()
        {
            RadioUnit = RadioUnit.COM1,
            IsAvailable = available,
            ActiveFrequencyMHz = active,
            StandbyFrequencyMHz = standby,
            ObservedAt = observedAt
        };

    [TestMethod]
    public void FirstObservationEstablishesBaseline()
    {
        var detector = new CockpitManualTuningDetector();

        var result = detector.Observe(State(118.5m, 121.5m, Now));

        Assert.AreEqual(CockpitManualTuningStatus.Baseline, result.Status);
        Assert.IsFalse(result.IsManualChange);
        Assert.IsFalse(result.ActiveChanged);
        Assert.IsFalse(result.StandbyChanged);
    }

    [TestMethod]
    public void ChangedActiveWithoutExpectationIsManual()
    {
        var detector = new CockpitManualTuningDetector();
        detector.Observe(State(118.5m, 121.5m, Now));

        var result = detector.Observe(State(119.0m, 121.5m, Now.AddSeconds(1)));

        Assert.AreEqual(CockpitManualTuningStatus.ManualChange, result.Status);
        Assert.IsTrue(result.IsManualChange);
        Assert.IsTrue(result.ActiveChanged);
        Assert.IsFalse(result.StandbyChanged);
        Assert.AreEqual(118.5m, result.PreviousActiveFrequencyMHz);
        Assert.AreEqual(119.0m, result.ActiveFrequencyMHz);
        StringAssert.Contains(result.Message, "检测到驾驶舱手调 COM1");
    }

    [TestMethod]
    public void ChangedStandbyWithoutExpectationIsManual()
    {
        var detector = new CockpitManualTuningDetector();
        detector.Observe(State(118.5m, 121.5m, Now));

        var result = detector.Observe(State(118.5m, 121.0m, Now.AddSeconds(1)));

        Assert.AreEqual(CockpitManualTuningStatus.ManualChange, result.Status);
        Assert.IsFalse(result.ActiveChanged);
        Assert.IsTrue(result.StandbyChanged);
        Assert.AreEqual(121.5m, result.PreviousStandbyFrequencyMHz);
        Assert.AreEqual(121.0m, result.StandbyFrequencyMHz);
    }

    [TestMethod]
    public void ChangeMatchingExpectationIsNotManual()
    {
        var detector = new CockpitManualTuningDetector();
        detector.Observe(State(118.5m, 121.5m, Now));

        var active = detector.Observe(
            State(119.0m, 121.5m, Now.AddSeconds(1)), expectedActiveFrequencyMHz: 119.0m);
        var standby = detector.Observe(
            State(119.0m, 121.0m, Now.AddSeconds(2)), expectedStandbyFrequencyMHz: 121.0m);

        Assert.AreEqual(CockpitManualTuningStatus.ExpectedChange, active.Status);
        Assert.IsFalse(active.IsManualChange);
        Assert.IsTrue(active.ActiveChanged);
        Assert.IsTrue(active.ActiveMatchedExpectation);
        Assert.AreEqual(CockpitManualTuningStatus.ExpectedChange, standby.Status);
        Assert.IsFalse(standby.IsManualChange);
        Assert.IsTrue(standby.StandbyChanged);
        Assert.IsTrue(standby.StandbyMatchedExpectation);
    }

    [TestMethod]
    public void UnmatchedChannelMakesCombinedChangeManual()
    {
        var detector = new CockpitManualTuningDetector();
        detector.Observe(State(118.5m, 121.5m, Now));

        var result = detector.Observe(
            State(119.0m, 121.0m, Now.AddSeconds(1)),
            expectedActiveFrequencyMHz: 119.0m,
            expectedStandbyFrequencyMHz: 120.0m);

        Assert.AreEqual(CockpitManualTuningStatus.ManualChange, result.Status);
        Assert.IsTrue(result.ActiveChanged);
        Assert.IsTrue(result.StandbyChanged);
        Assert.IsTrue(result.ActiveMatchedExpectation);
        Assert.IsFalse(result.StandbyMatchedExpectation);
    }

    [TestMethod]
    public void StaleOrRepeatedObservationDoesNotReplaceBaseline()
    {
        var detector = new CockpitManualTuningDetector();
        detector.Observe(State(118.5m, 121.5m, Now));

        var stale = detector.Observe(State(119.0m, 121.5m, Now));
        var older = detector.Observe(State(119.0m, 121.5m, Now.AddSeconds(-1)));
        var unchanged = detector.Observe(State(118.5m, 121.5m, Now.AddSeconds(1)));

        Assert.AreEqual(CockpitManualTuningStatus.StaleObservation, stale.Status);
        Assert.IsFalse(stale.IsManualChange);
        Assert.AreEqual(CockpitManualTuningStatus.StaleObservation, older.Status);
        Assert.AreEqual(CockpitManualTuningStatus.Unchanged, unchanged.Status);
    }

    [TestMethod]
    public void UnavailableStateResetsBaseline()
    {
        var detector = new CockpitManualTuningDetector();
        detector.Observe(State(118.5m, 121.5m, Now));

        var unavailable = detector.Observe(
            State(118.5m, 121.5m, Now.AddSeconds(1), available: false));
        var baseline = detector.Observe(State(119.0m, 121.5m, Now.AddSeconds(2)));

        Assert.AreEqual(CockpitManualTuningStatus.Unavailable, unavailable.Status);
        Assert.IsFalse(unavailable.IsManualChange);
        Assert.AreEqual(CockpitManualTuningStatus.Baseline, baseline.Status);
    }

    [TestMethod]
    public void MissingStandbyDoesNotInventAChange()
    {
        var detector = new CockpitManualTuningDetector();
        detector.Observe(State(118.5m, null, Now));

        var result = detector.Observe(State(118.5m, 121.5m, Now.AddSeconds(1)));

        Assert.AreEqual(CockpitManualTuningStatus.Unchanged, result.Status);
        Assert.IsFalse(result.StandbyChanged);
        Assert.IsFalse(result.IsManualChange);
    }

    [TestMethod]
    public void ResetForgetsBaseline()
    {
        var detector = new CockpitManualTuningDetector();
        detector.Observe(State(118.5m, 121.5m, Now));
        detector.Reset();

        var result = detector.Observe(State(119.0m, 121.5m, Now.AddSeconds(1)));

        Assert.AreEqual(CockpitManualTuningStatus.Baseline, result.Status);
    }
}
