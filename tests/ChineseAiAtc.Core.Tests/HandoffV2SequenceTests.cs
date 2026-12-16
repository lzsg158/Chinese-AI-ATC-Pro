using System.Linq;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// Stage-two reference model only. These tests exercise ordered callbacks against
// the real V2 predicates without opening a radio or authorizing a fallback.
public sealed partial class HandoffV2ContractTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 0, 0, 0, TimeSpan.Zero);

    private sealed class SwapTrial(HandoffOperationContext request)
    {
        private string? issued;
        private bool closed;
        public long Epoch { get; private set; } = request.ControlEpoch;
        public int Writes { get; private set; }
        public int Applied { get; private set; }

        public void TakeOver() => Epoch++;

        public bool TryIssue(string id)
        {
            if (issued != null || Epoch != request.ControlEpoch) return false;
            issued = id;
            Writes++;
            return true;
        }

        public void Receive(RadioOperationReceipt receipt)
        {
            if (issued is null || closed || Epoch != request.ControlEpoch
                || !HandoffV2ContractValidator.IsCorrelatedReceipt(request, receipt, issued,
                    RadioOperationKind.ActivateStandby)) return;
            if (!receipt.IsTerminal) return;
            closed = true;
            if (HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(request, receipt,
                    issued, RadioOperationKind.ActivateStandby, Start.AddSeconds(3)))
                Applied++;
        }
    }

    private static RadioOperationReceipt SwapResult(HandoffOperationContext c,
        RadioOperationLifecycleStatus status, string id = "OP-1")
    {
        var applied = status == RadioOperationLifecycleStatus.ObservedApplied;
        return new RadioOperationReceipt(id, c.HandoffId, c.RadioUnit, c.RadioConnectionGeneration,
            RadioOperationKind.ActivateStandby, status, c.TargetFrequencyMHz, Start.AddSeconds(1),
            applied ? Start.AddSeconds(2) : null, applied ? c.RadioObservationSequenceBaseline + 1 : null);
    }

    [TestMethod]
    public void Sequence_TakeoverBeforeOrAfterDispatchBlocksOldEpoch()
    {
        var c = Context(startedAt: Start);
        var before = new SwapTrial(c);
        before.TakeOver();
        Assert.IsFalse(before.TryIssue("OP-1"));
        Assert.AreEqual(0, before.Writes);

        var after = new SwapTrial(c);
        Assert.IsTrue(after.TryIssue("OP-1"));
        after.TakeOver();
        var late = SwapResult(c, RadioOperationLifecycleStatus.ObservedApplied);
        Assert.IsTrue(HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(c, late,
            "OP-1", RadioOperationKind.ActivateStandby, Start.AddSeconds(3)));
        after.Receive(late);
        Assert.AreEqual(0, after.Applied);
        Assert.AreEqual(1, after.Writes);
    }

    [TestMethod]
    public void Sequence_SubmittedThenAppliedCountsOnlyOnce()
    {
        var c = Context(startedAt: Start);
        var trial = new SwapTrial(c);
        Assert.IsTrue(trial.TryIssue("OP-1"));
        trial.Receive(SwapResult(c, RadioOperationLifecycleStatus.Submitted));
        trial.Receive(SwapResult(c, RadioOperationLifecycleStatus.Unknown, "UNRELATED"));
        Assert.AreEqual(0, trial.Applied);
        var applied = SwapResult(c, RadioOperationLifecycleStatus.ObservedApplied);
        trial.Receive(applied);
        trial.Receive(applied);
        Assert.AreEqual(1, trial.Applied);
        Assert.AreEqual(1, trial.Writes);
    }

    [TestMethod]
    public void Sequence_UncertainSwapNeverReissuesEvenWithNewId()
    {
        foreach (var status in new[] { RadioOperationLifecycleStatus.Unknown,
            RadioOperationLifecycleStatus.TimedOut, RadioOperationLifecycleStatus.Cancelled,
            RadioOperationLifecycleStatus.Rejected })
        {
            var c = Context(startedAt: Start);
            var trial = new SwapTrial(c);
            Assert.IsTrue(trial.TryIssue("OP-1"));
            trial.Receive(SwapResult(c, status));
            Assert.IsFalse(trial.TryIssue("OP-1"));
            Assert.IsFalse(trial.TryIssue("OP-2"));
            trial.Receive(SwapResult(c, RadioOperationLifecycleStatus.ObservedApplied));
            Assert.AreEqual(1, trial.Writes);
            Assert.AreEqual(0, trial.Applied);
        }
    }

    private static ControllerAvailabilityObservation Health(HandoffOperationContext c,
        long sequence, ControllerAvailabilityStatus status, bool link = false, string? authority = null)
    {
        var failure = status switch
        {
            ControllerAvailabilityStatus.Unknown => ControllerAvailabilityFailureKind.Unknown,
            ControllerAvailabilityStatus.Available => ControllerAvailabilityFailureKind.None,
            _ => link ? ControllerAvailabilityFailureKind.DirectedHandoffLinkDisabled
                      : ControllerAvailabilityFailureKind.PositionDisabled
        };
        return new(c.SessionId, c.PlanVersion, c.CoverageVersion, c.FrequencyPlanVersion,
            c.ControllerAvailabilityAuthorityGeneration!.Value, sequence, Start.AddSeconds(1),
            link ? ControllerAvailabilitySubjectKind.DirectedHandoffLink : ControllerAvailabilitySubjectKind.Position,
            link ? c.DirectedHandoffLinkId! : c.TargetPositionId, link ? c.SourcePositionId : null,
            link ? c.TargetPositionId : null, status, failure, authority ?? c.ControllerAvailabilityAuthorityId!,
            "EV-" + sequence, new string('a', 64));
    }

    // Select the latest trusted event for this exact subject before asking
    // whether it constitutes failure. Never filter out recovery first.
    private static bool LatestFailure(HandoffOperationContext c, DateTimeOffset now,
        params ControllerAvailabilityObservation[] events)
    {
        var subject = events[0];
        var latest = events.Where(e => e.SessionId == c.SessionId && e.PlanVersion == c.PlanVersion
            && e.CoverageVersion == c.CoverageVersion && e.FrequencyPlanVersion == c.FrequencyPlanVersion
            && e.AuthorityId == c.ControllerAvailabilityAuthorityId
            && e.AuthorityGeneration == c.ControllerAvailabilityAuthorityGeneration
            && e.SubjectKind == subject.SubjectKind && e.SubjectId == subject.SubjectId
            && e.FromPositionId == subject.FromPositionId && e.ToPositionId == subject.ToPositionId
            && e.ObservationSequence > c.ControllerAvailabilitySequenceBaseline)
            .GroupBy(e => e.ObservationSequence).OrderByDescending(g => g.Key).FirstOrDefault();
        if (latest is null) return false;
        var unique = latest.Distinct().Take(2).ToArray();
        return unique.Length == 1 && HandoffV2ContractValidator.IsAuthoritativeControllerFailure(c, unique[0], now);
    }

    [TestMethod]
    public void Sequence_RecoveryAndUnknownSuppressReplayedFailureForPositionAndLink()
    {
        var c = Context(startedAt: Start);
        var now = Start.AddSeconds(2);
        foreach (var link in new[] { false, true })
        {
            var down = Health(c, 31, ControllerAvailabilityStatus.Unavailable, link);
            var up = Health(c, 32, ControllerAvailabilityStatus.Available, link);
            var unknown = Health(c, 32, ControllerAvailabilityStatus.Unknown, link);
            Assert.IsTrue(LatestFailure(c, now, down, down));
            Assert.IsFalse(LatestFailure(c, now, down, up, down));
            Assert.IsFalse(LatestFailure(c, now, down, unknown, down));
            Assert.IsTrue(LatestFailure(c, now, down, up, Health(c, 33, ControllerAvailabilityStatus.Unavailable, link)));
        }
    }

    [TestMethod]
    public void Sequence_HealthConflictsExpireAndUnrelatedRecoveryIsIsolated()
    {
        var c = Context(startedAt: Start);
        var now = Start.AddSeconds(2);
        var down = Health(c, 31, ControllerAvailabilityStatus.Unavailable);
        Assert.IsTrue(LatestFailure(c, now, down, Health(c, 32, ControllerAvailabilityStatus.Available, link: true)));
        Assert.IsTrue(LatestFailure(c, now, down, Health(c, 32, ControllerAvailabilityStatus.Available, authority: "OTHER")));
        Assert.IsFalse(LatestFailure(c, now, down, Health(c, 31, ControllerAvailabilityStatus.Available)));
        Assert.IsFalse(LatestFailure(c, now.AddSeconds(11), down));
    }
}
