using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class HandoffV2ContractTests
{
    private static HandoffOperationContext Context(
        string handoffId = "HANDOFF-1", long generation = 7,
        long radioSequence = 100, long contactSequence = 20, long availabilitySequence = 30,
        DateTimeOffset? startedAt = null) =>
        new("SESSION-1", handoffId, "POS-GND", "POS-TWR", AtcStation.Ground, AtcStation.Tower,
            "PLAN-3", "COVERAGE-2", "FREQ-5", "ROUTE-ABC", 2, "APT-001",
            FlightPhase.Climb, 4, generation, radioSequence, contactSequence, availabilitySequence,
            RadioUnit.COM1, 121.775m, 118.275m, 118.275m, 25m,
            startedAt ?? DateTimeOffset.UtcNow.AddSeconds(-2), 9);

    private static RadioCapabilitySet Capabilities(RadioCapabilitySupport support = RadioCapabilitySupport.Supported) =>
        new(support, support, support, support, support, support, support, support, support, support, support, support);

    private static RadioCapabilitySnapshot Snapshot(HandoffOperationContext c, RadioCapabilitySet? caps = null, DateTimeOffset? at = null) =>
        new(c.RadioUnit, RadioAvailabilityStatus.Available, c.ConnectionGeneration,
            c.RadioObservationSequenceBaseline + 1, at ?? DateTimeOffset.UtcNow, caps ?? Capabilities(), c.TargetSpacingKHz);

    private static RadioObservation Radio(HandoffOperationContext c, decimal? active = null, decimal? standby = null,
        long? sequence = null, long? generation = null, DateTimeOffset? at = null) =>
        new(c.RadioUnit, RadioAvailabilityStatus.Available, active ?? c.ExpectedActiveFrequencyMHz,
            standby ?? c.TargetFrequencyMHz, c.TargetSpacingKHz, generation ?? c.ConnectionGeneration,
            sequence ?? c.RadioObservationSequenceBaseline + 1, at ?? DateTimeOffset.UtcNow);

    [TestMethod]
    public void Context_RequiresRouteKeyAndLegIndexTogether()
    {
        Assert.ThrowsException<ArgumentException>(() => new HandoffOperationContext(
            "S", "H", "A", "B", AtcStation.Ground, AtcStation.Tower, "P", "C", "F",
            "ROUTE", null, null, FlightPhase.Climb, 1, 1, 0, 0, 0, RadioUnit.COM1,
            121.775m, null, 118.275m, 25m, DateTimeOffset.UtcNow, 1));
    }

    [TestMethod]
    public void Context_RequiresAirportOrExactRouteLeg()
    {
        Assert.ThrowsException<ArgumentException>(() => new HandoffOperationContext(
            "S", "H", "A", "B", AtcStation.Ground, AtcStation.Tower, "P", "C", "F",
            null, null, null, FlightPhase.Climb, 1, 1, 0, 0, 0, RadioUnit.COM1,
            121.775m, null, 118.275m, 25m, DateTimeOffset.UtcNow, 1));
    }

    [TestMethod]
    public void Context_RejectsNonUtcStartTime()
    {
        Assert.ThrowsException<ArgumentException>(() => Context(
            startedAt: DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8))));
    }

    [TestMethod]
    public void CapabilitySnapshot_AllRequiredCapabilitiesAndFreshGenerationAreAccepted()
    {
        var c = Context();
        var snapshot = Snapshot(c);
        Assert.IsTrue(snapshot.CanSafelyExecuteStandbyHandoff);
        Assert.IsTrue(HandoffV2ContractValidator.HasSafeRadioCapabilities(c, snapshot, DateTimeOffset.UtcNow, out var code), code);
    }

    [TestMethod]
    public void CapabilitySnapshot_UnknownCapabilityDoesNotGrantPermission()
    {
        var c = Context();
        var snapshot = Snapshot(c, Capabilities() with { WriteStandbyFrequency = RadioCapabilitySupport.Unknown });
        Assert.IsFalse(snapshot.CanSafelyExecuteStandbyHandoff);
        Assert.IsFalse(HandoffV2ContractValidator.HasSafeRadioCapabilities(c, snapshot, DateTimeOffset.UtcNow, out var code));
        Assert.AreEqual("REQUIRED_RADIO_CAPABILITY_UNKNOWN_OR_UNSUPPORTED", code);
    }

    [TestMethod]
    public void CapabilitySnapshot_WrongConnectionGenerationIsRejected()
    {
        var c = Context();
        var snapshot = new RadioCapabilitySnapshot(RadioUnit.COM1, RadioAvailabilityStatus.Available,
            c.ConnectionGeneration + 1, 101, DateTimeOffset.UtcNow, Capabilities(), 25m);
        Assert.IsFalse(HandoffV2ContractValidator.HasSafeRadioCapabilities(c, snapshot, DateTimeOffset.UtcNow, out var code));
        Assert.AreEqual("CONNECTION_GENERATION_MISMATCH", code);
    }

    [TestMethod]
    public void CapabilitySnapshot_StaleObservationIsRejected()
    {
        var c = Context();
        Assert.IsFalse(HandoffV2ContractValidator.HasSafeRadioCapabilities(
            c, Snapshot(c, at: DateTimeOffset.UtcNow.AddSeconds(-20)), DateTimeOffset.UtcNow, out var code));
        Assert.AreEqual("STALE_CAPABILITY_SNAPSHOT", code);
    }

    [TestMethod]
    public void RadioObservation_ExactNewStandbyReadbackIsAccepted()
    {
        var c = Context();
        Assert.IsTrue(HandoffV2ContractValidator.IsStandbyPreparedForTarget(c, Radio(c), DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void RadioObservation_OldSequenceIsRejected()
    {
        var c = Context();
        Assert.IsFalse(HandoffV2ContractValidator.IsFreshRadioObservation(
            c, Radio(c, sequence: c.RadioObservationSequenceBaseline), DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void RadioObservation_OldConnectionGenerationIsRejected()
    {
        var c = Context();
        Assert.IsFalse(HandoffV2ContractValidator.IsFreshRadioObservation(
            c, Radio(c, generation: c.ConnectionGeneration + 1), DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void RadioObservation_UnexpectedActiveFrequencyBlocksStandbyPreparation()
    {
        var c = Context();
        Assert.IsFalse(HandoffV2ContractValidator.IsStandbyPreparedForTarget(
            c, Radio(c, active: c.TargetFrequencyMHz), DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void SubmittedReceipt_IsCorrelatedButCannotCommit()
    {
        var c = Context();
        var receipt = new RadioOperationReceipt("OP-1", c.HandoffId, c.RadioUnit, c.ConnectionGeneration,
            RadioOperationLifecycleStatus.Submitted, c.TargetFrequencyMHz, DateTimeOffset.UtcNow.AddMilliseconds(-100));
        Assert.IsFalse(receipt.IsTerminal);
        Assert.IsTrue(HandoffV2ContractValidator.IsCorrelatedReceipt(c, receipt, "OP-1"));
        Assert.IsFalse(HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(c, receipt, "OP-1", DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ObservedAppliedReceipt_WithFreshPostCommandReadbackCanCommit()
    {
        var c = Context();
        var now = DateTimeOffset.UtcNow;
        var receipt = new RadioOperationReceipt("OP-1", c.HandoffId, c.RadioUnit, c.ConnectionGeneration,
            RadioOperationLifecycleStatus.ObservedApplied, c.TargetFrequencyMHz,
            now.AddSeconds(-1), now, c.RadioObservationSequenceBaseline + 1);
        Assert.IsTrue(receipt.CanCommit);
        Assert.IsTrue(HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(c, receipt, "OP-1", now));
    }

    [TestMethod]
    public void AppliedReceipt_FromOldGenerationIsRejected()
    {
        var c = Context();
        var now = DateTimeOffset.UtcNow;
        var receipt = new RadioOperationReceipt("OP-1", c.HandoffId, c.RadioUnit, c.ConnectionGeneration + 1,
            RadioOperationLifecycleStatus.ObservedApplied, c.TargetFrequencyMHz,
            now.AddSeconds(-1), now, c.RadioObservationSequenceBaseline + 1);
        Assert.IsFalse(HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(c, receipt, "OP-1", now));
    }

    [TestMethod]
    public void UnknownReceiptIsTerminalButCannotCommit()
    {
        var c = Context();
        var receipt = new RadioOperationReceipt("OP-1", c.HandoffId, c.RadioUnit, c.ConnectionGeneration,
            RadioOperationLifecycleStatus.Unknown, c.TargetFrequencyMHz, DateTimeOffset.UtcNow.AddMilliseconds(-100));
        Assert.IsTrue(receipt.IsTerminal);
        Assert.IsFalse(receipt.CanCommit);
    }

    [TestMethod]
    public void ControllerContact_ExactVerifiedResponseIsAccepted()
    {
        var c = Context();
        var contact = new ControllerContactObservation(c.SessionId, c.HandoffId, c.TargetPositionId,
            c.RadioUnit, c.ConnectionGeneration, c.ControllerContactSequenceBaseline + 1,
            DateTimeOffset.UtcNow, "trusted-feed", "MSG-1", ControllerContactVerificationStatus.Verified);
        Assert.IsTrue(HandoffV2ContractValidator.IsVerifiedControllerContact(c, contact, "trusted-feed", DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerContact_UnverifiedResponseDoesNotConfirmContact()
    {
        var c = Context();
        var contact = new ControllerContactObservation(c.SessionId, c.HandoffId, c.TargetPositionId,
            c.RadioUnit, c.ConnectionGeneration, c.ControllerContactSequenceBaseline + 1,
            DateTimeOffset.UtcNow, "trusted-feed", "MSG-1", ControllerContactVerificationStatus.Unverified);
        Assert.IsFalse(HandoffV2ContractValidator.IsVerifiedControllerContact(c, contact, "trusted-feed", DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerContact_OldHandoffCannotConfirmNewRequest()
    {
        var c = Context(handoffId: "HANDOFF-NEW");
        var contact = new ControllerContactObservation(c.SessionId, "HANDOFF-OLD", c.TargetPositionId,
            c.RadioUnit, c.ConnectionGeneration, c.ControllerContactSequenceBaseline + 1,
            DateTimeOffset.UtcNow, "trusted-feed", "MSG-OLD", ControllerContactVerificationStatus.Verified);
        Assert.IsFalse(HandoffV2ContractValidator.IsVerifiedControllerContact(c, contact, "trusted-feed", DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerContact_OldSequenceCannotConfirmContact()
    {
        var c = Context();
        var contact = new ControllerContactObservation(c.SessionId, c.HandoffId, c.TargetPositionId,
            c.RadioUnit, c.ConnectionGeneration, c.ControllerContactSequenceBaseline,
            DateTimeOffset.UtcNow, "trusted-feed", "MSG-OLD", ControllerContactVerificationStatus.Verified);
        Assert.IsFalse(HandoffV2ContractValidator.IsVerifiedControllerContact(c, contact, "trusted-feed", DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_ExactAuthoritativePositionFailureIsAccepted()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.ConnectionGeneration,
            c.ControllerAvailabilitySequenceBaseline + 1, DateTimeOffset.UtcNow,
            ControllerAvailabilitySubjectKind.Position, c.TargetPositionId, null, null,
            ControllerAvailabilityStatus.Unavailable, ControllerAvailabilityFailureKind.PositionDisabled,
            "trusted-host", "EV-1", new string('a', 64));
        Assert.IsTrue(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, "trusted-host", DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_UnknownStatusCannotTriggerFallback()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.ConnectionGeneration,
            c.ControllerAvailabilitySequenceBaseline + 1, DateTimeOffset.UtcNow,
            ControllerAvailabilitySubjectKind.Position, c.TargetPositionId, null, null,
            ControllerAvailabilityStatus.Unknown, ControllerAvailabilityFailureKind.Unknown,
            "trusted-host", "EV-1", null);
        Assert.IsFalse(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, "trusted-host", DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_WrongDirectedLinkCannotTriggerFallback()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.ConnectionGeneration,
            c.ControllerAvailabilitySequenceBaseline + 1, DateTimeOffset.UtcNow,
            ControllerAvailabilitySubjectKind.DirectedHandoffLink, "LINK-2", "POS-OTHER", c.TargetPositionId,
            ControllerAvailabilityStatus.Unavailable, ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled,
            "trusted-host", "EV-1", new string('b', 64));
        Assert.IsFalse(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, "trusted-host", DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_UntrustedAuthorityCannotTriggerFallback()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.ConnectionGeneration,
            c.ControllerAvailabilitySequenceBaseline + 1, DateTimeOffset.UtcNow,
            ControllerAvailabilitySubjectKind.Position, c.TargetPositionId, null, null,
            ControllerAvailabilityStatus.Unavailable, ControllerAvailabilityFailureKind.PositionDisabled,
            "untrusted", "EV-1", new string('c', 64));
        Assert.IsFalse(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, "trusted-host", DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_ExactDirectedLinkFailureIsAccepted()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.ConnectionGeneration,
            c.ControllerAvailabilitySequenceBaseline + 1, DateTimeOffset.UtcNow,
            ControllerAvailabilitySubjectKind.DirectedHandoffLink, "LINK-1", c.SourcePositionId, c.TargetPositionId,
            ControllerAvailabilityStatus.Unavailable, ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled,
            "trusted-host", "EV-1", new string('d', 64));
        Assert.IsTrue(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, "trusted-host", DateTimeOffset.UtcNow));
    }
}
