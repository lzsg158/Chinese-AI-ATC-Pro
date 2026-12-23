using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-07 / V07 adversarial tests: linkage off by default, explicit pilot
// enable only, manual/takeover disengages immediately, untrusted or stale
// data never links, prepared command never reported as executed.
[TestClass]
public sealed class AutopilotLinkageEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);
    private readonly AutopilotLinkageEvaluator _evaluator = new();

    private static RadarVectorRequest Vector() => new()
    {
        Callsign = "国航1234",
        CurrentHeadingDegrees = 90,
        CurrentAltitudeMeters = 3000,
        Components =
        [
            new RadarVectorComponent { Kind = RadarVectorComponentKind.TurnLeftToHeading, Value = 360 },
            new RadarVectorComponent { Kind = RadarVectorComponentKind.ClimbToAltitude, Value = 4500 }
        ]
    };

    private static AutopilotLinkageRequest Request(
        bool? enabled = true,
        bool? manual = false,
        bool? takeover = false,
        RadarVectorRequest? vector = null,
        string? source = RunwayEvidenceSources.TrustedSimulator,
        DateTimeOffset? observed = null,
        bool omitVector = false,
        bool omitObserved = false) => new()
        {
            PilotExplicitlyEnabled = enabled,
            ManualControlDetected = manual,
            PilotTakeoverActive = takeover,
            Vector = omitVector ? null : vector ?? Vector(),
            Source = source,
            ObservedAtUtc = omitObserved ? null : observed ?? Now.AddSeconds(-5),
            EvaluationTimeUtc = Now
        };

    [TestMethod]
    public void DefaultOffAndExplicitEnablePreparesUnexecutedCommand()
    {
        var off = _evaluator.Evaluate(Request(enabled: false));
        Assert.AreEqual(AutopilotLinkageStatus.DisabledNotLinked, off.Status);
        Assert.AreEqual(AutopilotLinkageState.Disabled, off.State);
        Assert.IsNull(off.Command);
        Assert.IsFalse(off.ActuallyExecuted);

        var on = _evaluator.Evaluate(Request());
        Assert.AreEqual(AutopilotLinkageStatus.CommandPreparedNotExecuted, on.Status);
        Assert.AreEqual(AutopilotLinkageState.Enabled, on.State);
        Assert.IsFalse(on.ActuallyExecuted);
        Assert.IsFalse(on.Command!.ActuallyExecuted);
        StringAssert.Contains(on.Message, "未执行");
        Assert.AreEqual(360, on.Command.TargetHeadingDegrees);
        Assert.AreEqual(RadarTurnDirection.Left, on.Command.TurnDirection);
        Assert.AreEqual(4500, on.Command.TargetAltitudeMeters);
        // No speed component: unknown stays null, never a default.
        Assert.IsNull(on.Command.TargetSpeedKnots);
    }

    [TestMethod]
    public void ManualControlDisengagesImmediatelyEvenWithBadData()
    {
        var result = _evaluator.Evaluate(Request(
            manual: true, source: "Invented", omitVector: true,
            observed: Now.AddHours(-1)));
        Assert.AreEqual(AutopilotLinkageStatus.DisengagedByPilot, result.Status);
        Assert.AreEqual(AutopilotLinkageState.DisengagedByPilot, result.State);
        Assert.IsNull(result.Command);
    }

    [TestMethod]
    public void TakeoverDisengagesAndUnknownGatesFailClosed()
    {
        Assert.AreEqual(AutopilotLinkageStatus.DisengagedByPilot,
            _evaluator.Evaluate(Request(takeover: true)).Status);
        foreach (var request in new[]
        {
            Request(enabled: null),
            Request(manual: null),
            Request(takeover: null),
            new AutopilotLinkageRequest()
        })
        {
            var result = _evaluator.Evaluate(request);
            Assert.AreEqual(AutopilotLinkageStatus.Rejected, result.Status);
            Assert.IsNull(result.Command);
            Assert.IsFalse(result.ActuallyExecuted);
        }
    }

    [TestMethod]
    public void UntrustedStaleFutureOrMissingEvidenceNeverLinks()
    {
        foreach (var request in new[]
        {
            Request(source: null),
            Request(source: "InventedSource"),
            Request(observed: Now.AddSeconds(-31)),
            Request(observed: Now.AddSeconds(1)),
            Request(omitObserved: true)
        })
        {
            var result = _evaluator.Evaluate(request);
            Assert.AreEqual(AutopilotLinkageStatus.Rejected, result.Status);
            // Linkage stays armed; only this command is refused.
            Assert.AreEqual(AutopilotLinkageState.Enabled, result.State);
            Assert.IsNull(result.Command);
        }
        Assert.AreEqual(AutopilotLinkageStatus.CommandPreparedNotExecuted,
            _evaluator.Evaluate(Request(observed: Now.AddSeconds(-30))).Status);
    }

    [TestMethod]
    public void IllegalVectorNeverLinks()
    {
        var nan = Vector() with
        {
            CurrentHeadingDegrees = double.PositiveInfinity
        };
        var undefined = Vector() with
        {
            Components = [new RadarVectorComponent { Kind = (RadarVectorComponentKind)999, Value = 90 }]
        };
        var unknownCurrent = Vector() with { CurrentHeadingDegrees = null };
        foreach (var vector in new[] { nan, undefined, unknownCurrent })
        {
            var result = _evaluator.Evaluate(Request(vector: vector));
            Assert.AreEqual(AutopilotLinkageStatus.Rejected, result.Status);
            Assert.IsNull(result.Command);
        }
        Assert.AreEqual(AutopilotLinkageStatus.Rejected,
            _evaluator.Evaluate(Request(omitVector: true)).Status);
    }

    [TestMethod]
    public void DefaultResultIsRejectedDisabledNoCommand()
    {
        var fallback = new AutopilotLinkageResult();
        Assert.AreEqual(AutopilotLinkageStatus.Rejected, fallback.Status);
        Assert.AreEqual(AutopilotLinkageState.Disabled, fallback.State);
        Assert.IsNull(fallback.Command);
        Assert.IsFalse(fallback.ActuallyExecuted);
    }
}
