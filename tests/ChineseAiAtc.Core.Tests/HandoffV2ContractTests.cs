using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed partial class HandoffV2ContractTests
{
    private static HandoffOperationContext Context(
        string handoffId = "HANDOFF-1", long generation = 7,
        long radioSequence = 100, long contactSequence = 20, long availabilitySequence = 30,
        DateTimeOffset? startedAt = null) =>
        new("SESSION-1", handoffId, "POS-GND", "POS-TWR", AtcStation.Ground, AtcStation.Tower,
            "PLAN-3", "COVERAGE-2", "FREQ-5", "ROUTE-ABC", 2, "APT-001", "LINK-1",
            FlightPhase.Climb, 4, generation, radioSequence,
            "trusted-feed", 2, contactSequence, "trusted-host", 3, availabilitySequence,
            RadioUnit.COM1, 121.775m, 118.275m, 118.275m, 25m,
            startedAt ?? DateTimeOffset.UtcNow.AddSeconds(-2), 9);

    private static RadioCapabilitySet Capabilities(RadioCapabilitySupport support = RadioCapabilitySupport.Supported) =>
        new(support, support, support, support, support, support, support, support, support, support, support, support);

    private static RadioCapabilitySnapshot Snapshot(HandoffOperationContext c, RadioCapabilitySet? caps = null,
        DateTimeOffset? at = null, long? sequence = null) =>
        new(c.RadioUnit, RadioAvailabilityStatus.Available, c.RadioConnectionGeneration,
            sequence ?? c.RadioObservationSequenceBaseline + 1, at ?? DateTimeOffset.UtcNow, caps ?? Capabilities(), c.TargetSpacingKHz);

    private static RadioObservation Radio(HandoffOperationContext c, decimal? active = null, decimal? standby = null,
        long? sequence = null, long? generation = null, DateTimeOffset? at = null) =>
        new(c.RadioUnit, RadioAvailabilityStatus.Available, active ?? c.ExpectedActiveFrequencyMHz,
            standby ?? c.TargetFrequencyMHz, c.TargetSpacingKHz, generation ?? c.RadioConnectionGeneration,
            sequence ?? c.RadioObservationSequenceBaseline + 1, at ?? DateTimeOffset.UtcNow);

    [TestMethod]
    public void Context_RequiresRouteKeyAndLegIndexTogether() =>
        Assert.ThrowsException<ArgumentException>(() => new HandoffOperationContext(
            "S", "H", "A", "B", AtcStation.Ground, AtcStation.Tower, "P", "C", "F",
            "ROUTE", null, null, null, FlightPhase.Climb, 1, 1, 0, null, null, 0, null, null, 0,
            RadioUnit.COM1, 121.775m, null, 118.275m, 25m, DateTimeOffset.UtcNow, 1));

    [TestMethod]
    public void Context_RequiresAirportOrExactRouteLeg() =>
        Assert.ThrowsException<ArgumentException>(() => new HandoffOperationContext(
            "S", "H", "A", "B", AtcStation.Ground, AtcStation.Tower, "P", "C", "F",
            null, null, null, null, FlightPhase.Climb, 1, 1, 0, null, null, 0, null, null, 0,
            RadioUnit.COM1, 121.775m, null, 118.275m, 25m, DateTimeOffset.UtcNow, 1));

    [TestMethod]
    public void Context_RejectsNonUtcStartTime() =>
        Assert.ThrowsException<ArgumentException>(() => Context(
            startedAt: DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8))));

    [TestMethod]
    public void CapabilitySnapshot_AllRequiredCapabilitiesAndFreshGenerationAreAccepted()
    {
        var c = Context();
        Assert.IsTrue(Snapshot(c).CanSafelyExecuteStandbyHandoff);
        Assert.IsTrue(HandoffV2ContractValidator.HasSafeRadioCapabilities(c, Snapshot(c), DateTimeOffset.UtcNow, out var code), code);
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
    public void CapabilitySnapshot_WrongRadioGenerationIsRejected()
    {
        var c = Context();
        var snapshot = new RadioCapabilitySnapshot(RadioUnit.COM1, RadioAvailabilityStatus.Available,
            c.RadioConnectionGeneration + 1, 101, DateTimeOffset.UtcNow, Capabilities(), 25m);
        Assert.IsFalse(HandoffV2ContractValidator.HasSafeRadioCapabilities(c, snapshot, DateTimeOffset.UtcNow, out var code));
        Assert.AreEqual("CONNECTION_GENERATION_MISMATCH", code);
    }

    [TestMethod]
    public void CapabilitySnapshot_SequenceMustBeNewerThanRequestBaseline()
    {
        var c = Context();
        Assert.IsFalse(HandoffV2ContractValidator.HasSafeRadioCapabilities(
            c, Snapshot(c, sequence: c.RadioObservationSequenceBaseline), DateTimeOffset.UtcNow, out var code));
        Assert.AreEqual("STALE_CAPABILITY_SNAPSHOT", code);
    }

    [TestMethod]
    public void CapabilitySnapshot_ObservationMustNotPrecedeRequest()
    {
        var c = Context();
        Assert.IsFalse(HandoffV2ContractValidator.HasSafeRadioCapabilities(
            c, Snapshot(c, at: c.StartedAtUtc.AddMilliseconds(-1)), DateTimeOffset.UtcNow, out var code));
        Assert.AreEqual("STALE_CAPABILITY_SNAPSHOT", code);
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
    public void RadioObservation_OriginalStateMustMatchBeforeAnyWrite()
    {
        var c = Context();
        var observation = Radio(c, standby: c.ExpectedStandbyFrequencyMHz);
        Assert.IsTrue(HandoffV2ContractValidator.IsOriginalRadioState(c, observation, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void RadioObservation_UnexpectedOldStandbyBlocksWrite()
    {
        var c = Context();
        Assert.IsFalse(HandoffV2ContractValidator.IsOriginalRadioState(
            c, Radio(c, standby: 119.000m), DateTimeOffset.UtcNow));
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
            c, Radio(c, generation: c.RadioConnectionGeneration + 1), DateTimeOffset.UtcNow));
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
        var receipt = new RadioOperationReceipt("OP-1", c.HandoffId, c.RadioUnit, c.RadioConnectionGeneration,
            RadioOperationKind.TuneStandby, RadioOperationLifecycleStatus.Submitted,
            c.TargetFrequencyMHz, DateTimeOffset.UtcNow.AddMilliseconds(-100));
        Assert.IsFalse(receipt.IsTerminal);
        Assert.IsTrue(HandoffV2ContractValidator.IsCorrelatedReceipt(c, receipt, "OP-1", RadioOperationKind.TuneStandby));
        Assert.IsFalse(HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(
            c, receipt, "OP-1", RadioOperationKind.TuneStandby, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void AppliedReceipt_WithFreshPostCommandReadbackCanCommit()
    {
        var c = Context();
        var now = DateTimeOffset.UtcNow;
        var receipt = new RadioOperationReceipt("OP-1", c.HandoffId, c.RadioUnit, c.RadioConnectionGeneration,
            RadioOperationKind.TuneStandby, RadioOperationLifecycleStatus.ObservedApplied,
            c.TargetFrequencyMHz, now.AddSeconds(-1), now, c.RadioObservationSequenceBaseline + 1);
        Assert.IsTrue(receipt.IsObservedApplied);
        Assert.IsTrue(HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(
            c, receipt, "OP-1", RadioOperationKind.TuneStandby, now));
    }

    [TestMethod]
    public void AppliedReceipt_WrongOperationKindIsRejected()
    {
        var c = Context();
        var now = DateTimeOffset.UtcNow;
        var receipt = new RadioOperationReceipt("OP-1", c.HandoffId, c.RadioUnit, c.RadioConnectionGeneration,
            RadioOperationKind.ActivateStandby, RadioOperationLifecycleStatus.ObservedApplied,
            c.TargetFrequencyMHz, now.AddSeconds(-1), now, c.RadioObservationSequenceBaseline + 1);
        Assert.IsFalse(HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(
            c, receipt, "OP-1", RadioOperationKind.TuneStandby, now));
    }

    [TestMethod]
    public void AppliedReceipt_FromOldGenerationIsRejected()
    {
        var c = Context();
        var now = DateTimeOffset.UtcNow;
        var receipt = new RadioOperationReceipt("OP-1", c.HandoffId, c.RadioUnit, c.RadioConnectionGeneration + 1,
            RadioOperationKind.TuneStandby, RadioOperationLifecycleStatus.ObservedApplied,
            c.TargetFrequencyMHz, now.AddSeconds(-1), now, c.RadioObservationSequenceBaseline + 1);
        Assert.IsFalse(HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(
            c, receipt, "OP-1", RadioOperationKind.TuneStandby, now));
    }

    [TestMethod]
    public void UnknownReceiptIsTerminalButCannotCommit()
    {
        var c = Context();
        var receipt = new RadioOperationReceipt("OP-1", c.HandoffId, c.RadioUnit, c.RadioConnectionGeneration,
            RadioOperationKind.ActivateStandby, RadioOperationLifecycleStatus.Unknown,
            c.TargetFrequencyMHz, DateTimeOffset.UtcNow.AddMilliseconds(-100));
        Assert.IsTrue(receipt.IsTerminal);
        Assert.IsFalse(receipt.IsObservedApplied);
        Assert.IsTrue(HandoffV2ContractValidator.IsCorrelatedReceipt(
            c, receipt, "OP-1", RadioOperationKind.ActivateStandby));
        Assert.IsFalse(HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(
            c, receipt, "OP-1", RadioOperationKind.ActivateStandby, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerContact_ExactVerifiedResponseIsAccepted()
    {
        var c = Context();
        var contact = new ControllerContactObservation(c.SessionId, c.HandoffId, c.TargetPositionId,
            c.RadioUnit, c.ControllerContactSourceGeneration!.Value, c.ControllerContactSequenceBaseline + 1,
            DateTimeOffset.UtcNow, c.ControllerContactSourceId!, "MSG-1", ControllerContactVerificationStatus.Verified);
        Assert.IsTrue(HandoffV2ContractValidator.IsVerifiedControllerContact(c, contact, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerContact_UnverifiedResponseDoesNotConfirmContact()
    {
        var c = Context();
        var contact = new ControllerContactObservation(c.SessionId, c.HandoffId, c.TargetPositionId,
            c.RadioUnit, c.ControllerContactSourceGeneration!.Value, c.ControllerContactSequenceBaseline + 1,
            DateTimeOffset.UtcNow, c.ControllerContactSourceId!, "MSG-1", ControllerContactVerificationStatus.Unverified);
        Assert.IsFalse(HandoffV2ContractValidator.IsVerifiedControllerContact(c, contact, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerContact_OldHandoffCannotConfirmNewRequest()
    {
        var c = Context(handoffId: "HANDOFF-NEW");
        var contact = new ControllerContactObservation(c.SessionId, "HANDOFF-OLD", c.TargetPositionId,
            c.RadioUnit, c.ControllerContactSourceGeneration!.Value, c.ControllerContactSequenceBaseline + 1,
            DateTimeOffset.UtcNow, c.ControllerContactSourceId!, "MSG-OLD", ControllerContactVerificationStatus.Verified);
        Assert.IsFalse(HandoffV2ContractValidator.IsVerifiedControllerContact(c, contact, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerContact_WrongSourceGenerationCannotConfirm()
    {
        var c = Context();
        var contact = new ControllerContactObservation(c.SessionId, c.HandoffId, c.TargetPositionId,
            c.RadioUnit, c.ControllerContactSourceGeneration!.Value + 1, c.ControllerContactSequenceBaseline + 1,
            DateTimeOffset.UtcNow, c.ControllerContactSourceId!, "MSG-OLD", ControllerContactVerificationStatus.Verified);
        Assert.IsFalse(HandoffV2ContractValidator.IsVerifiedControllerContact(c, contact, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_ExactAuthoritativePositionFailureIsAccepted()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.CoverageVersion, c.FrequencyPlanVersion,
            c.ControllerAvailabilityAuthorityGeneration!.Value, c.ControllerAvailabilitySequenceBaseline + 1,
            DateTimeOffset.UtcNow, ControllerAvailabilitySubjectKind.Position, c.TargetPositionId, null, null,
            ControllerAvailabilityStatus.Unavailable, ControllerAvailabilityFailureKind.PositionDisabled,
            c.ControllerAvailabilityAuthorityId!, "EV-1", new string('a', 64));
        Assert.IsTrue(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_UnknownStatusCannotTriggerFallback()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.CoverageVersion, c.FrequencyPlanVersion,
            c.ControllerAvailabilityAuthorityGeneration!.Value, c.ControllerAvailabilitySequenceBaseline + 1,
            DateTimeOffset.UtcNow, ControllerAvailabilitySubjectKind.Position, c.TargetPositionId, null, null,
            ControllerAvailabilityStatus.Unknown, ControllerAvailabilityFailureKind.Unknown,
            c.ControllerAvailabilityAuthorityId!, "EV-1", null);
        Assert.IsFalse(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_WrongDirectedLinkCannotTriggerFallback()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.CoverageVersion, c.FrequencyPlanVersion,
            c.ControllerAvailabilityAuthorityGeneration!.Value, c.ControllerAvailabilitySequenceBaseline + 1,
            DateTimeOffset.UtcNow, ControllerAvailabilitySubjectKind.DirectedHandoffLink, "LINK-2",
            "POS-OTHER", c.TargetPositionId, ControllerAvailabilityStatus.Unavailable,
            ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled,
            c.ControllerAvailabilityAuthorityId!, "EV-1", new string('b', 64));
        Assert.IsFalse(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_WrongAuthorityGenerationCannotTriggerFallback()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.CoverageVersion, c.FrequencyPlanVersion,
            c.ControllerAvailabilityAuthorityGeneration!.Value + 1, c.ControllerAvailabilitySequenceBaseline + 1,
            DateTimeOffset.UtcNow, ControllerAvailabilitySubjectKind.Position, c.TargetPositionId, null, null,
            ControllerAvailabilityStatus.Unavailable, ControllerAvailabilityFailureKind.PositionDisabled,
            c.ControllerAvailabilityAuthorityId!, "EV-1", new string('c', 64));
        Assert.IsFalse(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_ExactDirectedLinkFailureIsAccepted()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.CoverageVersion, c.FrequencyPlanVersion,
            c.ControllerAvailabilityAuthorityGeneration!.Value, c.ControllerAvailabilitySequenceBaseline + 1,
            DateTimeOffset.UtcNow, ControllerAvailabilitySubjectKind.DirectedHandoffLink, "LINK-1",
            c.SourcePositionId, c.TargetPositionId, ControllerAvailabilityStatus.Unavailable,
            ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled,
            c.ControllerAvailabilityAuthorityId!, "EV-1", new string('d', 64));
        Assert.IsTrue(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_WrongLinkIdWithMatchingEndpointsCannotTriggerFallback()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, c.CoverageVersion, c.FrequencyPlanVersion,
            c.ControllerAvailabilityAuthorityGeneration!.Value, c.ControllerAvailabilitySequenceBaseline + 1,
            DateTimeOffset.UtcNow, ControllerAvailabilitySubjectKind.DirectedHandoffLink, "LINK-OTHER",
            c.SourcePositionId, c.TargetPositionId, ControllerAvailabilityStatus.Unavailable,
            ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled,
            c.ControllerAvailabilityAuthorityId!, "EV-2", new string('e', 64));
        Assert.IsFalse(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void ControllerAvailability_OldCoverageVersionCannotTriggerFallback()
    {
        var c = Context();
        var observation = new ControllerAvailabilityObservation(c.SessionId, c.PlanVersion, "COVERAGE-OLD", c.FrequencyPlanVersion,
            c.ControllerAvailabilityAuthorityGeneration!.Value, c.ControllerAvailabilitySequenceBaseline + 1,
            DateTimeOffset.UtcNow, ControllerAvailabilitySubjectKind.Position, c.TargetPositionId, null, null,
            ControllerAvailabilityStatus.Unavailable, ControllerAvailabilityFailureKind.PositionDisabled,
            c.ControllerAvailabilityAuthorityId!, "EV-3", new string('f', 64));
        Assert.IsFalse(HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, observation, DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void AppliedReceipt_SameTargetRetryRejectsOldHandoffAndOperation()
    {
        var c = Context(handoffId: "RETRY");
        var now = c.StartedAtUtc.AddSeconds(2);
        RadioOperationReceipt Applied(string request, string operation) =>
            new(operation, request, c.RadioUnit, c.RadioConnectionGeneration,
                RadioOperationKind.ActivateStandby, RadioOperationLifecycleStatus.ObservedApplied,
                c.TargetFrequencyMHz, now.AddSeconds(-1), now, c.RadioObservationSequenceBaseline + 1);
        bool Accept(RadioOperationReceipt receipt) =>
            HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(
                c, receipt, "OP-2", RadioOperationKind.ActivateStandby, now);

        Assert.IsTrue(Accept(Applied(c.HandoffId, "OP-2")));
        Assert.IsFalse(Accept(Applied("PREVIOUS", "OP-2")));
        Assert.IsFalse(Accept(Applied(c.HandoffId, "OP-1")));
    }

    [TestMethod]
    public void ControllerAvailability_PlanAndFrequencyVersionsMustBothMatch()
    {
        var c = Context();
        var now = c.StartedAtUtc.AddSeconds(2);
        bool Accept(string plan, string frequencies) =>
            HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c,
                new ControllerAvailabilityObservation(c.SessionId, plan, c.CoverageVersion, frequencies,
                    c.ControllerAvailabilityAuthorityGeneration!.Value, c.ControllerAvailabilitySequenceBaseline + 1,
                    now, ControllerAvailabilitySubjectKind.Position, c.TargetPositionId, null, null,
                    ControllerAvailabilityStatus.Unavailable, ControllerAvailabilityFailureKind.PositionDisabled,
                    c.ControllerAvailabilityAuthorityId!, "EV-4", new string('a', 64)), now);

        Assert.IsTrue(Accept(c.PlanVersion, c.FrequencyPlanVersion));
        Assert.IsFalse(Accept("PLAN-OLD", c.FrequencyPlanVersion));
        Assert.IsFalse(Accept(c.PlanVersion, "FREQ-OLD"));
    }
}
