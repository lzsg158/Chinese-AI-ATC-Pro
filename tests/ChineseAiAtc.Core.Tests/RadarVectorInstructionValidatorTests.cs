using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-06 / R04.05 offline heading/altitude/speed vectoring, rewritten
// fail-closed: default rejection, null safety, undefined-enum and
// numeric-boundary rejection, conflict rejection, no guessing unknown state.
[TestClass]
public sealed class RadarVectorInstructionValidatorTests
{
    private static RadarVectorComponent C(RadarVectorComponentKind kind, double? value = null) =>
        new() { Kind = kind, Value = value };

    private static RadarVectorRequest Request(
        params RadarVectorComponent[] components) => new()
    {
        Callsign = "国航1234",
        CurrentHeadingDegrees = 90,
        CurrentAltitudeMeters = 3000,
        CurrentSpeedKnots = 250,
        Components = components
    };

    private static void AssertRejected(RadarVectorValidationResult result, string code)
    {
        Assert.IsFalse(result.IsAccepted, $"expected rejection {code}");
        Assert.AreEqual(RadarVectorValidationStatus.Rejected, result.Status);
        Assert.IsNull(result.Instruction);
        Assert.IsTrue(result.Issues.Any(i => i.Code == code),
            $"expected issue {code}, got {string.Join(",", result.Issues.Select(i => i.Code))}");
    }

    // 1) Default does not release.
    [TestMethod]
    public void DefaultResult_IsRejectedWithNoInstruction()
    {
        var result = new RadarVectorValidationResult();
        Assert.AreEqual(RadarVectorValidationStatus.Rejected, result.Status);
        Assert.IsFalse(result.IsAccepted);
        Assert.IsNull(result.Instruction);
        Assert.AreEqual(RadarVectorComponentKind.Unknown, new RadarVectorComponent().Kind);
        Assert.AreEqual(RadarTurnDirection.None, new RadarVectorInstruction().TurnDirection);
    }

    // 2) Null safety.
    [TestMethod]
    public void NullOrEmptyComponents_AreRejectedNotThrown()
    {
        var v = new RadarVectorInstructionValidator();
        AssertRejected(v.Validate(Request() with { Components = null! }), "EMPTY_INSTRUCTION");
        AssertRejected(v.Validate(Request()), "EMPTY_INSTRUCTION");
        AssertRejected(
            v.Validate(Request() with
                { Components = new RadarVectorComponent[] { null! } }), "NULL_COMPONENT");
        AssertRejected(
            v.Validate(Request(C(RadarVectorComponentKind.ClimbToAltitude, 4500), null!)),
            "NULL_COMPONENT");
    }

    [TestMethod]
    public void NullRequest_ThrowsArgumentNull()
    {
        var v = new RadarVectorInstructionValidator();
        Assert.ThrowsException<ArgumentNullException>(() => v.Validate(null!));
    }

    [TestMethod]
    public void MissingOrInvalidCallsign_IsRejected()
    {
        var v = new RadarVectorInstructionValidator();
        var turn = C(RadarVectorComponentKind.TurnRightToHeading, 180);
        AssertRejected(v.Validate(Request(turn) with { Callsign = null }), "MISSING_CALLSIGN");
        AssertRejected(v.Validate(Request(turn) with { Callsign = "  " }), "MISSING_CALLSIGN");
        AssertRejected(v.Validate(Request(turn) with { Callsign = "国航\n1234" }), "INVALID_CALLSIGN");
        AssertRejected(
            v.Validate(Request(turn) with { Callsign = new string('A', 33) }), "INVALID_CALLSIGN");
    }

    // 3) Undefined enum.
    [TestMethod]
    public void UndefinedOrUnknownKind_IsRejected()
    {
        var v = new RadarVectorInstructionValidator();
        AssertRejected(v.Validate(Request(C((RadarVectorComponentKind)999, 90))),
            "UNDEFINED_COMPONENT_KIND");
        AssertRejected(v.Validate(Request(C((RadarVectorComponentKind)(-1), 90))),
            "UNDEFINED_COMPONENT_KIND");
        AssertRejected(v.Validate(Request(new RadarVectorComponent { Value = 90 })),
            "UNDEFINED_COMPONENT_KIND");
    }

    // 4) Numeric boundaries.
    [TestMethod]
    public void NonFiniteNegativeFractionalOrOutOfRangeValues_AreRejected()
    {
        var v = new RadarVectorInstructionValidator();
        foreach (var bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnRightToHeading, bad))),
                "INVALID_HEADING");
            AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.ClimbToAltitude, bad))),
                "ALTITUDE_OUT_OF_RANGE");
            AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.DecreaseSpeedTo, bad))),
                "SPEED_OUT_OF_RANGE");
            AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnLeftByDegrees, bad))),
                "TURN_AMOUNT_OUT_OF_RANGE");
        }
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.ClimbToAltitude, -100))),
            "ALTITUDE_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.ClimbToAltitude, 0))),
            "ALTITUDE_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.ClimbToAltitude, 15001))),
            "ALTITUDE_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.ClimbToAltitude, 4500.5))),
            "ALTITUDE_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.DecreaseSpeedTo, -10))),
            "SPEED_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.DecreaseSpeedTo, 59))),
            "SPEED_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.IncreaseSpeedTo, 601))),
            "SPEED_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.DecreaseSpeedTo, 220.5))),
            "SPEED_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnRightToHeading, 90.5))),
            "INVALID_HEADING");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnLeftByDegrees, 0))),
            "TURN_AMOUNT_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnLeftByDegrees, -30))),
            "TURN_AMOUNT_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnLeftByDegrees, 181))),
            "TURN_AMOUNT_OUT_OF_RANGE");
        // Missing values for non-maintain components.
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.ClimbToAltitude))),
            "ALTITUDE_OUT_OF_RANGE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnRightToHeading))),
            "INVALID_HEADING");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.DecreaseSpeedTo))),
            "SPEED_OUT_OF_RANGE");
    }

    [TestMethod]
    public void InvalidCurrentState_IsRejected()
    {
        var v = new RadarVectorInstructionValidator();
        var climb = C(RadarVectorComponentKind.ClimbToAltitude, 4500);
        AssertRejected(v.Validate(Request(climb) with { CurrentHeadingDegrees = double.NaN }),
            "INVALID_CURRENT_HEADING");
        AssertRejected(v.Validate(Request(climb) with { CurrentAltitudeMeters = -1 }),
            "INVALID_CURRENT_ALTITUDE");
        AssertRejected(v.Validate(Request(climb) with { CurrentAltitudeMeters = 99999 }),
            "INVALID_CURRENT_ALTITUDE");
        AssertRejected(v.Validate(Request(climb) with { CurrentSpeedKnots = double.PositiveInfinity }),
            "INVALID_CURRENT_SPEED");
        // Radar vectoring only serves airborne aircraft: current altitude
        // must be in (MinAltitude, MaxAltitude], current speed in
        // [MinSpeed, MaxSpeed]. Parked/taxiing states are rejected.
        AssertRejected(v.Validate(Request(climb) with { CurrentAltitudeMeters = 0 }),
            "INVALID_CURRENT_ALTITUDE");
        AssertRejected(v.Validate(Request(climb) with { CurrentSpeedKnots = 0 }),
            "INVALID_CURRENT_SPEED");
        AssertRejected(v.Validate(Request(climb) with { CurrentSpeedKnots = 59 }),
            "INVALID_CURRENT_SPEED");
        AssertRejected(v.Validate(Request(climb) with { CurrentSpeedKnots = 601 }),
            "INVALID_CURRENT_SPEED");
        // Boundary values inside the airborne ranges are accepted.
        Assert.IsTrue(v.Validate(Request(
            C(RadarVectorComponentKind.IncreaseSpeedTo, 100))
            with { CurrentSpeedKnots = 60 }).IsAccepted);
        Assert.IsTrue(v.Validate(Request(climb)
            with { CurrentAltitudeMeters = 1 }).IsAccepted);
        // With a custom minimum altitude, the minimum itself is excluded.
        var custom = new RadarVectorInstructionValidator(
            new() { MinAltitudeMeters = 500 });
        AssertRejected(custom.Validate(Request(climb)
            with { CurrentAltitudeMeters = 500 }), "INVALID_CURRENT_ALTITUDE");
        Assert.IsTrue(custom.Validate(Request(climb)
            with { CurrentAltitudeMeters = 501 }).IsAccepted);
    }

    [TestMethod]
    public void AltitudeOutOfRangeMessage_ShowsMinimumAndMaximum()
    {
        var v = new RadarVectorInstructionValidator();
        var result = v.Validate(Request(C(RadarVectorComponentKind.ClimbToAltitude, 0)));
        AssertRejected(result, "ALTITUDE_OUT_OF_RANGE");
        Assert.IsTrue(result.Issues.Any(
            i => i.Message == "高度须为 0 到 15000 米之间的整数。"),
            string.Join(";", result.Issues.Select(i => i.Message)));
        var custom = new RadarVectorInstructionValidator(
            new() { MinAltitudeMeters = 500, MaxAltitudeMeters = 12000 });
        var customResult = custom.Validate(
            Request(C(RadarVectorComponentKind.ClimbToAltitude, 500)));
        AssertRejected(customResult, "ALTITUDE_OUT_OF_RANGE");
        Assert.IsTrue(customResult.Issues.Any(
            i => i.Message == "高度须为 500 到 12000 米之间的整数。"),
            string.Join(";", customResult.Issues.Select(i => i.Message)));
    }

    [TestMethod]
    public void InvalidOptions_Throw()
    {
        Assert.ThrowsException<ArgumentException>(
            () => new RadarVectorInstructionValidator(new() { MaxTurnDegrees = 270 }));
        Assert.ThrowsException<ArgumentException>(
            () => new RadarVectorInstructionValidator(new() { MaxTurnDegrees = double.NaN }));
        Assert.ThrowsException<ArgumentException>(
            () => new RadarVectorInstructionValidator(new() { MinSpeedKnots = -1 }));
        Assert.ThrowsException<ArgumentException>(
            () => new RadarVectorInstructionValidator(new() { MaxAltitudeMeters = 0 }));
    }

    // 5) Conflicts.
    [TestMethod]
    public void ConflictingOrDuplicateComponents_AreRejected()
    {
        var v = new RadarVectorInstructionValidator();
        AssertRejected(v.Validate(Request(
            C(RadarVectorComponentKind.TurnLeftToHeading, 0),
            C(RadarVectorComponentKind.TurnRightToHeading, 180))), "HEADING_CONFLICT");
        AssertRejected(v.Validate(Request(
            C(RadarVectorComponentKind.ClimbToAltitude, 4500),
            C(RadarVectorComponentKind.DescendToAltitude, 2000))), "ALTITUDE_CONFLICT");
        AssertRejected(v.Validate(Request(
            C(RadarVectorComponentKind.IncreaseSpeedTo, 300),
            C(RadarVectorComponentKind.DecreaseSpeedTo, 200))), "SPEED_CONFLICT");
        AssertRejected(v.Validate(Request(
            C(RadarVectorComponentKind.MaintainAltitude, 3000),
            C(RadarVectorComponentKind.ClimbToAltitude, 4500))), "ALTITUDE_CONFLICT");
        AssertRejected(v.Validate(Request(
            C(RadarVectorComponentKind.MaintainHeading, 90),
            C(RadarVectorComponentKind.TurnRightByDegrees, 30))), "HEADING_CONFLICT");
        AssertRejected(v.Validate(Request(
            C(RadarVectorComponentKind.ClimbToAltitude, 4500),
            C(RadarVectorComponentKind.ClimbToAltitude, 4500))), "ALTITUDE_CONFLICT");
    }

    [TestMethod]
    public void RelationMismatches_AreRejected()
    {
        var v = new RadarVectorInstructionValidator();
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.ClimbToAltitude, 3000))),
            "NOT_A_CLIMB");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.ClimbToAltitude, 2000))),
            "NOT_A_CLIMB");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.DescendToAltitude, 3000))),
            "NOT_A_DESCENT");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.IncreaseSpeedTo, 250))),
            "NOT_AN_INCREASE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.DecreaseSpeedTo, 300))),
            "NOT_A_DECREASE");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.MaintainAltitude, 4500))),
            "MAINTAIN_ALTITUDE_MISMATCH");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.MaintainSpeed, 200))),
            "MAINTAIN_SPEED_MISMATCH");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.MaintainHeading, 180))),
            "MAINTAIN_HEADING_MISMATCH");
    }

    // 6) Unknown current state is not guessed.
    [TestMethod]
    public void UnknownCurrentState_RelativeInstructionsAreRejected()
    {
        var v = new RadarVectorInstructionValidator();
        var noState = Request() with
        {
            CurrentHeadingDegrees = null,
            CurrentAltitudeMeters = null,
            CurrentSpeedKnots = null
        };
        AssertRejected(v.Validate(noState with
            { Components = [C(RadarVectorComponentKind.TurnRightToHeading, 180)] }),
            "MISSING_CURRENT_HEADING");
        AssertRejected(v.Validate(noState with
            { Components = [C(RadarVectorComponentKind.TurnToHeading, 180)] }),
            "MISSING_CURRENT_HEADING");
        AssertRejected(v.Validate(noState with
            { Components = [C(RadarVectorComponentKind.MaintainHeading)] }),
            "MISSING_CURRENT_HEADING");
        AssertRejected(v.Validate(noState with
            { Components = [C(RadarVectorComponentKind.MaintainHeading, 90)] }),
            "MISSING_CURRENT_HEADING");
        AssertRejected(v.Validate(noState with
            { Components = [C(RadarVectorComponentKind.ClimbToAltitude, 4500)] }),
            "MISSING_CURRENT_ALTITUDE");
        AssertRejected(v.Validate(noState with
            { Components = [C(RadarVectorComponentKind.MaintainAltitude, 3000)] }),
            "MISSING_CURRENT_ALTITUDE");
        AssertRejected(v.Validate(noState with
            { Components = [C(RadarVectorComponentKind.DecreaseSpeedTo, 200)] }),
            "MISSING_CURRENT_SPEED");
    }

    [TestMethod]
    public void RelativeTurnWithoutCurrentHeading_IsRejected()
    {
        // Fail-closed like other heading instructions: the execution
        // layer cannot act on a null target heading.
        var v = new RadarVectorInstructionValidator();
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnLeftByDegrees, 30))
            with { CurrentHeadingDegrees = null }), "MISSING_CURRENT_HEADING");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnRightByDegrees, 30))
            with { CurrentHeadingDegrees = null }), "MISSING_CURRENT_HEADING");
        // With a known current heading the target is concrete.
        var result = v.Validate(Request(C(RadarVectorComponentKind.TurnLeftByDegrees, 30)));
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(60, result.Instruction!.TargetHeadingDegrees);
        Assert.AreEqual(RadarTurnDirection.Left, result.Instruction.TurnDirection);
        Assert.AreEqual(30, result.Instruction.TurnAmountDegrees);
        Assert.AreEqual("国航1234，左转30度。", result.Instruction.ChineseText);
    }

    // 7) Heading normalization and turn rules.
    [TestMethod]
    public void HeadingNormalization_AndTurnRules()
    {
        Assert.AreEqual(360, RadarVectorInstructionValidator.NormalizeHeading(0));
        Assert.AreEqual(360, RadarVectorInstructionValidator.NormalizeHeading(360));
        Assert.AreEqual(90, RadarVectorInstructionValidator.NormalizeHeading(450));
        Assert.AreEqual(270, RadarVectorInstructionValidator.NormalizeHeading(-90));

        var v = new RadarVectorInstructionValidator();
        // Current 90, target 450 normalizes to 90: already on heading.
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnToHeading, 450))),
            "ALREADY_ON_HEADING");
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnRightToHeading, 90))),
            "ALREADY_ON_HEADING");
        // Current 90, shortest to 270 is exactly opposite: ambiguous.
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnToHeading, 270))),
            "AMBIGUOUS_TURN_DIRECTION");
        // Explicit direction for the opposite heading is fine (180 exactly).
        var opposite = v.Validate(Request(C(RadarVectorComponentKind.TurnLeftToHeading, 270)));
        Assert.IsTrue(opposite.IsAccepted);
        Assert.AreEqual(180, opposite.Instruction!.TurnAmountDegrees);
        // Specified direction over 180: current 90, left to 180 is 270 left.
        AssertRejected(v.Validate(Request(C(RadarVectorComponentKind.TurnLeftToHeading, 180))),
            "TURN_AMOUNT_OUT_OF_RANGE");
        // Shortest picks the smaller side.
        var shortest = v.Validate(Request(C(RadarVectorComponentKind.TurnToHeading, 0)));
        Assert.IsTrue(shortest.IsAccepted);
        Assert.AreEqual(RadarTurnDirection.Left, shortest.Instruction!.TurnDirection);
        Assert.AreEqual(360, shortest.Instruction.TargetHeadingDegrees);
        Assert.AreEqual("国航1234，左转航向360。", shortest.Instruction.ChineseText);
    }

    [TestMethod]
    public void CombinedInstruction_ProducesChineseText()
    {
        var v = new RadarVectorInstructionValidator();
        var result = v.Validate(Request(
            C(RadarVectorComponentKind.TurnLeftToHeading, 360),
            C(RadarVectorComponentKind.ClimbToAltitude, 4500),
            C(RadarVectorComponentKind.DecreaseSpeedTo, 220)));
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(0, result.Issues.Count);
        Assert.AreEqual(360, result.Instruction!.TargetHeadingDegrees);
        Assert.AreEqual(4500, result.Instruction.TargetAltitudeMeters);
        Assert.AreEqual(220, result.Instruction.TargetSpeedKnots);
        Assert.AreEqual("国航1234，左转航向360，上升到4500米，减小速度到220节。",
            result.Instruction.ChineseText);
    }

    [TestMethod]
    public void MaintainInstructions_UseCurrentValues()
    {
        var v = new RadarVectorInstructionValidator();
        var result = v.Validate(Request(
            C(RadarVectorComponentKind.MaintainHeading),
            C(RadarVectorComponentKind.MaintainAltitude),
            C(RadarVectorComponentKind.MaintainSpeed)));
        Assert.IsTrue(result.IsAccepted);
        Assert.IsTrue(result.Instruction!.MaintainHeading);
        Assert.AreEqual("国航1234，保持航向090，保持高度3000米，保持速度250节。",
            result.Instruction.ChineseText);
    }
}
