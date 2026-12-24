using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class TakeoffPerformanceCalloutTests
{
    [TestMethod]
    public void ValidatorConvertsUnitsAndRejectsUnconfirmedOutOfRangeOrMisorderedSpeeds()
    {
        var valid = TakeoffPerformanceValidator.Validate(Profile(140, 150, 160));
        Assert.IsTrue(valid.IsValid, string.Join(";", valid.Issues));
        Assert.AreEqual(140, valid.V1Knots!.Value, 0.01);
        Assert.AreEqual(150, valid.VrKnots!.Value, 0.01);
        Assert.AreEqual(160, valid.V2Knots!.Value, 0.01);

        var kmh = TakeoffPerformanceValidator.Validate(
            Profile(260, 278, 300, unit: TakeoffSpeedUnit.KilometersPerHour));
        Assert.IsTrue(kmh.IsValid, string.Join(";", kmh.Issues));
        Assert.AreEqual(140.39, kmh.V1Knots!.Value, 0.05);
        Assert.AreEqual(150.11, kmh.VrKnots!.Value, 0.05);
        Assert.AreEqual(161.99, kmh.V2Knots!.Value, 0.05);

        Assert.IsFalse(TakeoffPerformanceValidator.Validate(Profile(140, 150, 160, confirmed: false)).IsValid);
        Assert.IsFalse(TakeoffPerformanceValidator.Validate(Profile(160, 150, 170)).IsValid);
        Assert.IsFalse(TakeoffPerformanceValidator.Validate(Profile(30, 150, 160)).IsValid);
        Assert.IsFalse(TakeoffPerformanceValidator.Validate(Profile(140, 150, 260)).IsValid);
        Assert.IsTrue(TakeoffPerformanceValidator.Validate(Profile(null, null, null)).IsValid);
    }

    [TestMethod]
    public void CalloutsAreEmittedOnceInSequenceAndJitterDoesNotRepeatThem()
    {
        var engine = new TakeoffCalloutEngine(Profile(140, 150, 160));
        engine.BeginTakeoffAttempt();

        Assert.AreEqual(0, engine.Process(Snapshot(0, true, true, 5, 0)).Count);
        Assert.AreEqual(0, engine.Process(Snapshot(139, true, true, 5, 0)).Count);
        var v1 = engine.Process(Snapshot(141, true, true, 5, 0));
        CollectionAssert.AreEqual(new[] { TakeoffCalloutKind.V1 }, v1.Select(e => e.Kind).ToArray());
        Assert.AreEqual("V1", v1[0].Text);

        Assert.AreEqual(0, engine.Process(Snapshot(130, true, true, 5, 0)).Count);
        Assert.AreEqual(0, engine.Process(Snapshot(142, true, true, 5, 0)).Count);

        var vr = engine.Process(Snapshot(151, true, true, 5, 0));
        CollectionAssert.AreEqual(new[] { TakeoffCalloutKind.Vr }, vr.Select(e => e.Kind).ToArray());
        Assert.AreEqual("VR", vr[0].Text);

        var liftoff = engine.Process(Snapshot(159, false, true, 5, 100));
        CollectionAssert.AreEqual(new[] { TakeoffCalloutKind.Rotate }, liftoff.Select(e => e.Kind).ToArray());
        Assert.AreEqual("抬轮", liftoff[0].Text);

        var climb = engine.Process(Snapshot(161, false, false, 0, 400));
        CollectionAssert.AreEqual(
            new[]
            {
                TakeoffCalloutKind.GearUp, TakeoffCalloutKind.Flaps,
                TakeoffCalloutKind.V2, TakeoffCalloutKind.PositiveRate
            },
            climb.Select(e => e.Kind).ToArray());
        Assert.AreEqual("起落架收起", climb[0].Text);
        Assert.AreEqual("襟翼 0 度", climb[1].Text);
        Assert.AreEqual("V2", climb[2].Text);
        Assert.AreEqual("正上升率", climb[3].Text);

        Assert.AreEqual(0, engine.Process(Snapshot(161, false, false, 0, 400)).Count);
        Assert.AreEqual(0, engine.Process(Snapshot(100, false, false, 0, 0)).Count);
    }

    [TestMethod]
    public void MissingVSpeedSkipsItsCalloutButStateCalloutsStillWork()
    {
        var engine = new TakeoffCalloutEngine(Profile(140, null, null));
        engine.BeginTakeoffAttempt();
        Assert.AreEqual(0, engine.Process(Snapshot(0, true, true, 5, 0)).Count);
        CollectionAssert.AreEqual(
            new[] { TakeoffCalloutKind.V1 },
            engine.Process(Snapshot(145, true, true, 5, 0)).Select(e => e.Kind).ToArray());

        var airborne = engine.Process(Snapshot(170, false, true, 5, 400));
        CollectionAssert.AreEqual(
            new[] { TakeoffCalloutKind.PositiveRate },
            airborne.Select(e => e.Kind).ToArray());
        Assert.IsFalse(airborne.Any(e => e.Kind is TakeoffCalloutKind.Vr or TakeoffCalloutKind.Rotate or TakeoffCalloutKind.V2));
    }

    [TestMethod]
    public void AbortClearsOldAttemptAndNoCalloutOccursBeforeBegin()
    {
        var engine = new TakeoffCalloutEngine(Profile(140, 150, 160));
        Assert.AreEqual(0, engine.Process(Snapshot(150, true, true, 5, 0)).Count);

        engine.BeginTakeoffAttempt();
        engine.Process(Snapshot(0, true, true, 5, 0));
        Assert.AreEqual(1, engine.Process(Snapshot(141, true, true, 5, 0)).Count);
        engine.AbortTakeoff();
        Assert.IsFalse(engine.IsAttemptActive);
        Assert.AreEqual(0, engine.Process(Snapshot(150, true, true, 5, 0)).Count);

        engine.BeginTakeoffAttempt();
        engine.Process(Snapshot(0, true, true, 5, 0));
        var again = engine.Process(Snapshot(141, true, true, 5, 0));
        CollectionAssert.AreEqual(new[] { TakeoffCalloutKind.V1 }, again.Select(e => e.Kind).ToArray());
    }

    [TestMethod]
    public void PositiveRateWaitsForThresholdAndGearFlapChangesAreDeduplicated()
    {
        var engine = new TakeoffCalloutEngine(Profile(140, 150, 200), AtcPhraseologyLanguage.English);
        engine.BeginTakeoffAttempt();
        engine.Process(Snapshot(0, true, true, 5, 0));

        var airborne = engine.Process(Snapshot(180, false, true, 5, 299));
        CollectionAssert.AreEqual(new[] { TakeoffCalloutKind.Rotate }, airborne.Select(e => e.Kind).ToArray());
        Assert.AreEqual("Rotate", airborne[0].Text);

        var positive = engine.Process(Snapshot(180, false, false, 0, 300));
        CollectionAssert.AreEqual(
            new[]
            {
                TakeoffCalloutKind.GearUp, TakeoffCalloutKind.Flaps, TakeoffCalloutKind.PositiveRate
            },
            positive.Select(e => e.Kind).ToArray());
        Assert.AreEqual("Positive rate", positive[2].Text);

        var gearCycle = engine.Process(Snapshot(180, false, true, 0, 400));
        CollectionAssert.AreEqual(new[] { TakeoffCalloutKind.GearDown }, gearCycle.Select(e => e.Kind).ToArray());
        Assert.AreEqual(0, engine.Process(Snapshot(180, false, true, 0, 500)).Count);
    }

    [TestMethod]
    public void InvalidProfileCannotCreateEngine()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            new TakeoffCalloutEngine(Profile(160, 150, 170)));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            new TakeoffCalloutEngine(Profile(140, 150, 160), (AtcPhraseologyLanguage)999));
    }

    private static TakeoffPerformanceProfile Profile(
        double? v1,
        double? vr,
        double? v2,
        bool confirmed = true,
        TakeoffSpeedUnit unit = TakeoffSpeedUnit.Knots) => new()
    {
        Unit = unit,
        V1 = v1,
        Vr = vr,
        V2 = v2,
        PilotConfirmed = confirmed
    };

    private static TakeoffTelemetrySnapshot Snapshot(
        double airspeedKnots,
        bool onGround,
        bool gearDown,
        int flapsDegrees,
        double verticalSpeedFeetPerMinute) => new(
            airspeedKnots, onGround, gearDown, flapsDegrees, verticalSpeedFeetPerMinute);
}
