using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PendingReadbackInstructionValidationTests
{
    private static ReadbackInstruction CreateInstruction() => new()
    {
        Id = "validation-instruction-001",
        Callsign = "CCA1234",
        Runway = "36",
        AltitudeFeet = 3000
    };

    [TestMethod]
    public void SetPendingInstruction_RejectsBlankInstructionId()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });

        Assert.ThrowsException<ArgumentException>(() =>
            session.SetPendingReadbackInstruction(CreateInstruction() with { Id = " " }));
        Assert.IsNull(session.PendingReadbackInstruction);
    }

    [DataTestMethod]
    [DataRow("00")]
    [DataRow("37")]
    [DataRow("18X")]
    [DataRow("36LR")]
    public void SetPendingInstruction_RejectsInvalidRunway(string runway)
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });

        Assert.ThrowsException<ArgumentException>(() =>
            session.SetPendingReadbackInstruction(CreateInstruction() with { Runway = runway }));
        Assert.IsNull(session.PendingReadbackInstruction);
    }

    [DataTestMethod]
    [DataRow("01")]
    [DataRow("9")]
    [DataRow("36")]
    [DataRow("18L")]
    [DataRow("09C")]
    public void SetPendingInstruction_AcceptsValidRunwayTokens(string runway)
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });

        session.SetPendingReadbackInstruction(CreateInstruction() with { Runway = runway });

        Assert.AreEqual(runway, session.PendingReadbackInstruction!.Runway);
    }

    [TestMethod]
    public void SetPendingInstruction_RejectsAltitudeAboveSupportedRange()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });

        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            session.SetPendingReadbackInstruction(CreateInstruction() with { AltitudeFeet = 100001 }));
    }

    [TestMethod]
    public void SetPendingInstruction_RejectsHeadingOutsideZeroTo359()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });

        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            session.SetPendingReadbackInstruction(CreateInstruction() with { HeadingDegrees = 360 }));
    }

    [TestMethod]
    public void SetPendingInstruction_RejectsSpeedAboveSupportedRange()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });

        Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
            session.SetPendingReadbackInstruction(CreateInstruction() with { SpeedKnots = 1000 }));
    }
}

[TestClass]
public sealed class InitialControllerHandoffValidationTests
{
    [TestMethod]
    public void TryBeginHandoff_RequiresInitialActiveControllerAssignment()
    {
        var session = new AtcSession();
        Assert.IsTrue(session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked).IsAccepted);

        var result = session.TryBeginControllerHandoff(AtcStation.Ground, new FrequencyAssignment
        {
            FrequencyMHz = 118.025m,
            SpacingKHz = 25m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        });

        Assert.AreEqual(ControllerHandoffStatus.NoExpectedHandoff, result.Status);
        Assert.AreEqual(AtcStation.Unknown, session.ActiveStation);
        Assert.IsNull(session.PendingHandoffStation);
    }
}

[TestClass]
public sealed class ReadbackCorrectionMalformedInputTests
{
    private readonly ReadbackVerifier _verifier = new();
    private readonly ReadbackCorrectionBuilder _builder = new();

    private static ReadbackInstruction CreateInstruction() => new()
    {
        Id = "malformed-correction-001",
        Callsign = "CCA1234",
        HeadingDegrees = 270
    };

    private static ReadbackVerificationResult CreateWrongHeadingVerification() =>
        new ReadbackVerifier().Verify(CreateInstruction(), "CCA1234，航向090度");

    [TestMethod]
    public void Build_MalformedNumericActualReturnsInvalidInsteadOfThrowing()
    {
        var verification = CreateWrongHeadingVerification() with
        {
            Mismatches = new[]
            {
                new ReadbackMismatch(ReadbackField.Heading, "270", "east", false)
            }
        };

        var result = _builder.Build(CreateInstruction(), verification);

        Assert.AreEqual(ReadbackCorrectionStatus.InvalidVerification, result.Status);
    }

    [TestMethod]
    public void Build_DuplicateMismatchFieldsAreRejected()
    {
        var verification = CreateWrongHeadingVerification();
        var mismatch = verification.Mismatches.Single();
        var tampered = verification with { Mismatches = [mismatch, mismatch] };

        var result = _builder.Build(CreateInstruction(), tampered);

        Assert.AreEqual(ReadbackCorrectionStatus.InvalidVerification, result.Status);
    }

    [TestMethod]
    public void Build_IncompleteStatusCannotContainWrongValue()
    {
        var verification = CreateWrongHeadingVerification() with
        {
            Status = ReadbackStatus.Incomplete
        };

        var result = _builder.Build(CreateInstruction(), verification);

        Assert.AreEqual(ReadbackCorrectionStatus.InvalidVerification, result.Status);
    }

    [TestMethod]
    public void Build_CorrectStatusWithNullMismatchCollectionIsRejected()
    {
        var verification = new ReadbackVerificationResult
        {
            InstructionId = "malformed-correction-001",
            Status = ReadbackStatus.Correct,
            Mismatches = null!
        };

        var result = _builder.Build(CreateInstruction(), verification);

        Assert.AreEqual(ReadbackCorrectionStatus.InvalidVerification, result.Status);
    }
}
