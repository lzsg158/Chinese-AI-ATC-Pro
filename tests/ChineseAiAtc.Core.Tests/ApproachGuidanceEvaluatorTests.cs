using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-06 / R04.06 approach guidance, go-around and tower handoff, rewritten
// fail-closed per lin's hard rules: default rejection, null safety,
// undefined-enum and numeric-boundary rejection, evidence-bound runway and
// landing clearance, unknown never guessed into a release.
[TestClass]
public sealed class ApproachGuidanceEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 4, 0, 0, TimeSpan.Zero);
    private readonly ApproachGuidanceEvaluator _evaluator = new();

    private static RunwayOccupancyObservation RunwayEvidence(
        RunwayOccupancyState state = RunwayOccupancyState.Clear) => new()
        {
            State = state,
            Source = RunwayEvidenceSources.TrustedSimulator,
            ObservedAtUtc = Now.AddSeconds(-5),
            AirportRecordId = "CN-APT-0001",
            RunwayDesignator = "18L",
            CoversFullRunway = true
        };

    private static LandingClearanceEvidence ClearanceEvidence() => new()
    {
        ClearanceId = "CLR-1",
        Source = RunwayEvidenceSources.TrustedSimulator,
        Callsign = "国航1234",
        AirportRecordId = "CN-APT-0001",
        RunwayDesignator = "18L",
        IssuedAtUtc = Now.AddMinutes(-1),
        IssuedByStation = AtcStation.Tower,
        IsRevoked = false
    };

    private static ApproachGuidanceRequest Stable(double altitudeFeet = 800) => new()
    {
        Callsign = "国航1234",
        AirportRecordId = "CN-APT-0001",
        RunwayDesignator = "18L",
        EvaluationTimeUtc = Now,
        LocalizerState = ApproachCaptureState.Captured,
        GlideslopeState = ApproachCaptureState.Captured,
        GearState = ApproachGearState.Down,
        RadioAltitudeFeet = altitudeFeet,
        AirspeedKnots = 140,
        TargetSpeedKnots = 140,
        VerticalSpeedFpm = -700,
        RunwayObservation = RunwayEvidence(),
        LandingClearance = ClearanceEvidence()
    };

    private static void AssertRejected(ApproachGuidanceResult result, string code)
    {
        Assert.IsFalse(result.IsAccepted, $"expected rejection {code}");
        Assert.AreEqual(ApproachGuidanceAction.None, result.Action);
        Assert.AreEqual(string.Empty, result.ChineseText);
        Assert.IsTrue(result.Issues.Any(i => i.Code == code),
            $"expected issue {code}, got {string.Join(",", result.Issues.Select(i => i.Code))}");
    }

    private static void AssertGoAround(ApproachGuidanceResult result, string code)
    {
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(ApproachGuidanceAction.GoAround, result.Action);
        Assert.IsTrue(result.Issues.Any(i => i.Code == code),
            $"expected reason {code}, got {string.Join(",", result.Issues.Select(i => i.Code))}");
    }

    [TestMethod]
    public void DefaultResult_IsRejectedWithNoAction()
    {
        var result = new ApproachGuidanceResult();
        Assert.AreEqual(ApproachGuidanceStatus.Rejected, result.Status);
        Assert.AreEqual(ApproachGuidanceAction.None, result.Action);
        Assert.AreEqual(RunwayOccupancyState.Unknown, result.TrustedRunwayState);
        Assert.IsFalse(result.HasTrustedLandingClearance);
        Assert.AreEqual(string.Empty, result.ChineseText);
    }

    [TestMethod]
    public void StableAtGate_HandsOffToTower()
    {
        var result = _evaluator.Evaluate(Stable(1000));
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(ApproachGuidanceAction.HandoffToTower, result.Action);
        Assert.AreEqual("国航1234，联系塔台，跑道18L。", result.ChineseText);
    }

    [TestMethod]
    public void AboveGate_ContinuesNeverHandsOff()
    {
        var result = _evaluator.Evaluate(Stable(1001));
        Assert.AreEqual(ApproachGuidanceAction.ContinueApproach, result.Action);
        Assert.AreEqual("国航1234，继续进近，跑道18L。", result.ChineseText);
    }

    [TestMethod]
    public void EmptyRequest_AndInvalidIdentityFields_AreRejected()
    {
        var empty = _evaluator.Evaluate(new ApproachGuidanceRequest());
        Assert.IsFalse(empty.IsAccepted);
        AssertRejected(_evaluator.Evaluate(Stable() with { Callsign = " " }), "INVALID_CALLSIGN");
        AssertRejected(_evaluator.Evaluate(Stable() with { Callsign = "国航\n1234" }), "INVALID_CALLSIGN");
        AssertRejected(_evaluator.Evaluate(Stable() with { AirportRecordId = "CN-APT-9999" }),
            "INVALID_AIRPORT_RECORD_ID");
        AssertRejected(_evaluator.Evaluate(Stable() with { AirportRecordId = null }),
            "INVALID_AIRPORT_RECORD_ID");
        AssertRejected(_evaluator.Evaluate(Stable() with { RunwayDesignator = "99" }),
            "INVALID_RUNWAY_DESIGNATOR");
        AssertRejected(_evaluator.Evaluate(Stable() with { RunwayDesignator = null }),
            "INVALID_RUNWAY_DESIGNATOR");
        AssertRejected(_evaluator.Evaluate(Stable() with { EvaluationTimeUtc = null }),
            "MISSING_EVALUATION_TIME");
        AssertRejected(_evaluator.Evaluate(Stable() with
        {
            EvaluationTimeUtc = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.FromHours(8))
        }), "EVALUATION_TIME_NOT_UTC");
    }

    [TestMethod]
    public void UndefinedEnums_AndInvalidNumbers_AreRejected()
    {
        AssertRejected(_evaluator.Evaluate(Stable() with
        { LocalizerState = (ApproachCaptureState)999 }), "UNDEFINED_LOCALIZER_STATE");
        AssertRejected(_evaluator.Evaluate(Stable() with
        { GlideslopeState = (ApproachCaptureState)(-1) }), "UNDEFINED_GLIDESLOPE_STATE");
        AssertRejected(_evaluator.Evaluate(Stable() with
        { GearState = (ApproachGearState)999 }), "UNDEFINED_GEAR_STATE");
        AssertRejected(_evaluator.Evaluate(Stable() with { RadioAltitudeFeet = double.NaN }),
            "RADIO_ALTITUDE_OUT_OF_RANGE");
        AssertRejected(_evaluator.Evaluate(Stable() with { AirspeedKnots = double.PositiveInfinity }),
            "AIRSPEED_OUT_OF_RANGE");
        AssertRejected(_evaluator.Evaluate(Stable() with { AirspeedKnots = 140.5 }),
            "AIRSPEED_OUT_OF_RANGE");
        AssertRejected(_evaluator.Evaluate(Stable() with { VerticalSpeedFpm = -7000 }),
            "VERTICAL_SPEED_OUT_OF_RANGE");
        AssertRejected(_evaluator.Evaluate(Stable() with { GoAroundAltitudeMeters = 0 }),
            "GO_AROUND_ALTITUDE_OUT_OF_RANGE");
    }

    [TestMethod]
    public void UnstableAtGate_GoesAround()
    {
        AssertGoAround(_evaluator.Evaluate(Stable() with
        { LocalizerState = ApproachCaptureState.Capturing }), "LOCALIZER_NOT_CAPTURED");
        AssertGoAround(_evaluator.Evaluate(Stable() with
        { GlideslopeState = ApproachCaptureState.Unknown }), "GLIDESLOPE_NOT_CAPTURED");
        AssertGoAround(_evaluator.Evaluate(Stable() with
        { GearState = ApproachGearState.Up }), "GEAR_NOT_DOWN");
        AssertGoAround(_evaluator.Evaluate(Stable() with { AirspeedKnots = 151 }), "SPEED_TOO_HIGH");
        AssertGoAround(_evaluator.Evaluate(Stable() with { AirspeedKnots = 134 }), "SPEED_TOO_LOW");
        AssertGoAround(_evaluator.Evaluate(Stable() with { AirspeedKnots = null }), "SPEED_UNKNOWN");
        AssertGoAround(_evaluator.Evaluate(Stable() with { VerticalSpeedFpm = -1001 }),
            "DESCENT_RATE_TOO_HIGH");
        AssertGoAround(_evaluator.Evaluate(Stable() with { VerticalSpeedFpm = 0 }), "NOT_DESCENDING");
        AssertGoAround(_evaluator.Evaluate(Stable() with { VerticalSpeedFpm = null }),
            "VERTICAL_SPEED_UNKNOWN");
    }

    [TestMethod]
    public void BoundaryValues_AreStable()
    {
        // Exactly +10 kt, exactly -1000 fpm at exactly the gate: stable.
        var result = _evaluator.Evaluate(Stable(1000) with
        { AirspeedKnots = 150, VerticalSpeedFpm = -1000 });
        Assert.AreEqual(ApproachGuidanceAction.HandoffToTower, result.Action);
    }

    [TestMethod]
    public void TrustedOccupiedRunway_GradedByGate()
    {
        // Above the gate: hard warning, continue only, no handoff/landing.
        var above = _evaluator.Evaluate(Stable(3000) with
        { RunwayObservation = RunwayEvidence(RunwayOccupancyState.Occupied) });
        Assert.AreEqual(ApproachGuidanceAction.ContinueApproach, above.Action);
        Assert.IsTrue(above.Issues.Any(i => i.Code == "RUNWAY_OCCUPIED"));
        StringAssert.Contains(above.ChineseText, "禁止着陆");
        // At the gate: mandatory go-around, unchanged.
        AssertGoAround(_evaluator.Evaluate(Stable(1000) with
        { RunwayObservation = RunwayEvidence(RunwayOccupancyState.Occupied) }),
            "RUNWAY_OCCUPIED");
        // Unknown altitude plus occupied: conservative go-around.
        AssertGoAround(_evaluator.Evaluate(Stable() with
        {
            RadioAltitudeFeet = null,
            RunwayObservation = RunwayEvidence(RunwayOccupancyState.Occupied)
        }), "RUNWAY_OCCUPIED");
    }

    [TestMethod]
    public void UntrustedSourceStrings_AreNotTrustedEvidence()
    {
        // Regression (audit): a merely non-empty invented source used to
        // be trusted and could hand off to tower.
        var runway = _evaluator.Evaluate(Stable(800) with
        { RunwayObservation = RunwayEvidence() with { Source = "x" } });
        Assert.AreEqual(RunwayOccupancyState.Unknown, runway.TrustedRunwayState);
        Assert.AreNotEqual(ApproachGuidanceAction.HandoffToTower, runway.Action);
        Assert.IsTrue(runway.EvidenceIssues.Any(i => i.Code == "RUNWAY_SOURCE_UNTRUSTED"));

        var clearance = _evaluator.Evaluate(Stable(400) with
        { LandingClearance = ClearanceEvidence() with { Source = "x" } });
        Assert.IsFalse(clearance.HasTrustedLandingClearance);
        Assert.IsTrue(clearance.EvidenceIssues.Any(i => i.Code == "CLEARANCE_SOURCE_UNTRUSTED"));
        AssertGoAround(clearance, "NO_TRUSTED_LANDING_CLEARANCE");

        var noSource = _evaluator.Evaluate(Stable(400) with
        { LandingClearance = ClearanceEvidence() with { Source = null } });
        Assert.IsFalse(noSource.HasTrustedLandingClearance);
        Assert.IsTrue(noSource.EvidenceIssues.Any(i => i.Code == "CLEARANCE_SOURCE_MISSING"));

        // Whitelist values (trimmed) remain trusted.
        var ok = _evaluator.Evaluate(Stable(800) with
        {
            RunwayObservation = RunwayEvidence() with
            { Source = " OperatorConfirmed " },
            LandingClearance = ClearanceEvidence() with
            { Source = RunwayEvidenceSources.OperatorConfirmed }
        });
        Assert.AreEqual(ApproachGuidanceAction.HandoffToTower, ok.Action);
    }

    [TestMethod]
    public void AboveGate_Unstable_ContinueTextNamesEveryProblem()
    {
        // Regression (audit): above the gate used to return a bare
        // accepted "continue approach" even when nothing was captured.
        var result = _evaluator.Evaluate(Stable(5000) with
        {
            LocalizerState = ApproachCaptureState.NotCaptured,
            GearState = ApproachGearState.Up,
            RunwayObservation = null,
            LandingClearance = null
        });
        Assert.AreEqual(ApproachGuidanceAction.ContinueApproach, result.Action);
        var codes = result.Issues.Select(i => i.Code).ToArray();
        CollectionAssert.Contains(codes, "LOCALIZER_NOT_CAPTURED");
        CollectionAssert.Contains(codes, "GEAR_NOT_DOWN");
        CollectionAssert.Contains(codes, "RUNWAY_NOT_TRUSTED_CLEAR");
        StringAssert.Contains(result.ChineseText, "注意：");
        StringAssert.Contains(result.ChineseText, "航向道未建立");
        StringAssert.Contains(result.ChineseText, "起落架未确认放下");
        StringAssert.Contains(result.ChineseText, "不得着陆");
        Assert.AreNotEqual("国航1234，继续进近，跑道18L。", result.ChineseText);
    }

    [TestMethod]
    public void MissingRadioAltitude_IsRejectedNotGuessed()
    {
        AssertRejected(_evaluator.Evaluate(Stable() with { RadioAltitudeFeet = null }),
            "MISSING_RADIO_ALTITUDE");
    }

    [TestMethod]
    public void LowAltitude_RequiresTrustedClearanceAndClearRunway()
    {
        AssertGoAround(_evaluator.Evaluate(Stable(500) with { LandingClearance = null }),
            "NO_TRUSTED_LANDING_CLEARANCE");
        AssertGoAround(_evaluator.Evaluate(Stable(500) with { RunwayObservation = null }),
            "RUNWAY_NOT_TRUSTED_CLEAR");
        var ok = _evaluator.Evaluate(Stable(500));
        Assert.AreEqual(ApproachGuidanceAction.HandoffToTower, ok.Action);
    }

    [TestMethod]
    public void UntrustedRunwayEvidence_NeverHandsOff()
    {
        var variants = new[]
        {
            RunwayEvidence() with { Source = null },
            RunwayEvidence() with { ObservedAtUtc = null },
            RunwayEvidence() with { ObservedAtUtc = Now.AddSeconds(1) },
            RunwayEvidence() with { ObservedAtUtc = Now.AddSeconds(-31) },
            RunwayEvidence() with
            { ObservedAtUtc = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.FromHours(8)) },
            RunwayEvidence() with { AirportRecordId = "CN-APT-0002" },
            RunwayEvidence() with { RunwayDesignator = "36R" },
            RunwayEvidence() with { CoversFullRunway = false },
            RunwayEvidence() with { CoversFullRunway = null },
            RunwayEvidence() with { State = (RunwayOccupancyState)999 }
        };
        foreach (var evidence in variants)
        {
            var result = _evaluator.Evaluate(Stable(800) with { RunwayObservation = evidence });
            Assert.AreEqual(RunwayOccupancyState.Unknown, result.TrustedRunwayState);
            Assert.AreNotEqual(ApproachGuidanceAction.HandoffToTower, result.Action);
            Assert.IsTrue(result.EvidenceIssues.Count > 0);
        }
        // Exactly 30 s old is still trusted.
        var boundary = _evaluator.Evaluate(Stable(800) with
        { RunwayObservation = RunwayEvidence() with { ObservedAtUtc = Now.AddSeconds(-30) } });
        Assert.AreEqual(ApproachGuidanceAction.HandoffToTower, boundary.Action);
    }

    [TestMethod]
    public void UntrustedClearanceEvidence_CountsAsNoClearance()
    {
        var variants = new[]
        {
            ClearanceEvidence() with { ClearanceId = null },
            ClearanceEvidence() with { Callsign = "国航9999" },
            ClearanceEvidence() with { AirportRecordId = "CN-APT-0002" },
            ClearanceEvidence() with { RunwayDesignator = "36R" },
            ClearanceEvidence() with { IssuedByStation = AtcStation.Approach },
            ClearanceEvidence() with { IssuedByStation = (AtcStation)999 },
            ClearanceEvidence() with { IssuedAtUtc = null },
            ClearanceEvidence() with { IssuedAtUtc = Now.AddMinutes(1) },
            ClearanceEvidence() with { IssuedAtUtc = Now.AddMinutes(-11) },
            ClearanceEvidence() with
            { IssuedAtUtc = new DateTimeOffset(2026, 12, 24, 12, 0, 0, TimeSpan.FromHours(8)) },
            ClearanceEvidence() with { IsRevoked = true },
            ClearanceEvidence() with { IsRevoked = null }
        };
        foreach (var evidence in variants)
        {
            var result = _evaluator.Evaluate(Stable(400) with { LandingClearance = evidence });
            Assert.IsFalse(result.HasTrustedLandingClearance);
            AssertGoAround(result, "NO_TRUSTED_LANDING_CLEARANCE");
        }
        // Exactly 600 s old is still trusted.
        var boundary = _evaluator.Evaluate(Stable(400) with
        { LandingClearance = ClearanceEvidence() with { IssuedAtUtc = Now.AddSeconds(-600) } });
        Assert.AreEqual(ApproachGuidanceAction.HandoffToTower, boundary.Action);
    }

    [TestMethod]
    public void GoAroundText_WithAndWithoutAltitude()
    {
        var withAltitude = _evaluator.Evaluate(Stable() with
        { GearState = ApproachGearState.Up, GoAroundAltitudeMeters = 900 });
        Assert.AreEqual("国航1234，复飞，上升到900米。", withAltitude.ChineseText);
        var without = _evaluator.Evaluate(Stable() with { GearState = ApproachGearState.Up });
        Assert.AreEqual("国航1234，复飞，按公布复飞程序上升，等待进一步指令。",
            without.ChineseText);
    }

    [TestMethod]
    public void InvalidOptions_Throw()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            new ApproachGuidanceEvaluator(new ApproachGuidanceOptions
            { StabilizedGateFeet = double.NaN }));
        Assert.ThrowsException<ArgumentException>(() =>
            new ApproachGuidanceEvaluator(new ApproachGuidanceOptions
            { LowAltitudeProtectionFeet = 1500 }));
        Assert.ThrowsException<ArgumentException>(() =>
            new ApproachGuidanceEvaluator(new ApproachGuidanceOptions
            { RunwayObservationMaxAge = TimeSpan.Zero }));
    }
}
