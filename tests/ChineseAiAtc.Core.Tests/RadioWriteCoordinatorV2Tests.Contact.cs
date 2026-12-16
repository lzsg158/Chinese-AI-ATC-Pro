using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ContactState = ChineseAiAtc.Core.Services.ControllerContactStateV2;
using Verification = ChineseAiAtc.Core.Models.ControllerContactVerificationStatus;

namespace ChineseAiAtc.Core.Tests;

public sealed partial class RadioWriteCoordinatorV2Tests
{
    private static readonly ControllerContactSourceV2 Feed = new("host-seat", 3, 40);

    private static HandoffOperationContext BeginContact(RadioHandoffSessionV2 s,
        RadioRouteV2? route = null, long baseline = 100)
    {
        var selected = route ?? Route;
        var request = s.Begin(selected, 7, 9, baseline, selected.TargetMHz, Feed);
        Assert.IsNotNull(request);
        Assert.AreEqual(Feed.SourceId, request.ControllerContactSourceId);
        Assert.AreEqual(Feed.Generation, request.ControllerContactSourceGeneration!.Value);
        Assert.AreEqual(Feed.SequenceBaseline, request.ControllerContactSequenceBaseline);
        return request;
    }

    private ControllerContactObservation Answer(HandoffOperationContext c, long seq = 41,
        string id = "M1", string? session = null, string? handoff = null, string? position = null,
        RadioUnit? unit = null, long generation = 3, string source = "host-seat",
        DateTimeOffset? at = null, Verification status = Verification.Verified) =>
        new(session ?? c.SessionId, handoff ?? c.HandoffId, position ?? c.TargetPositionId,
            unit ?? c.RadioUnit, generation, seq, at ?? clock.Now, source, id, status);

    private async Task<(RadioHandoffSessionV2 Session, HandoffOperationContext Request)> AwaitAnswer()
    {
        var s = OfflineSession();
        var c = BeginContact(s);
        Assert.IsTrue(await SessionSwap(s, c, () => { }));
        clock.Now = c.StartedAtUtc.AddSeconds(1);
        Assert.AreEqual(ContactState.AwaitingResponse, s.Contact.State);
        return (s, c);
    }

    [TestMethod]
    public async Task Contact_NoSourceLeavesVerifiedSwapAndUnknownContact()
    {
        var s = OfflineSession();
        Assert.AreEqual(ContactState.NotAttempted, s.Contact.State);
        var c = s.Begin(Route, 7, 9, 100, Route.TargetMHz)!;
        Assert.IsTrue(await SessionSwap(s, c, () => { }));
        clock.Now = c.StartedAtUtc.AddSeconds(1);
        Assert.IsFalse(s.TryRecordContact(Answer(c)));
        Assert.AreEqual(ContactState.Unknown, s.Contact.State);
        Assert.AreEqual(c.TargetFrequencyMHz, s.Contact.VerifiedSwap!.ActiveFrequencyMHz!.Value);
        Assert.AreEqual("B", s.PositionId);
        Assert.IsNull(s.Contact.Response);
    }

    [TestMethod]
    public async Task Contact_OnlyOneConcurrentAnswerWinsWithoutRepeatingNoticeOrWrite()
    {
        var (s, c) = await AwaitAnswer();
        Assert.AreEqual(c.HandoffId, s.TakeNotice()!.HandoffId);
        Assert.AreEqual(ContactState.AwaitingResponse, s.Contact.State);
        var response = Answer(c);
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 16)
            .Select(_ => Task.Run(() => s.TryRecordContact(response))));
        Assert.AreEqual(1, outcomes.Count(ok => ok));
        Assert.AreEqual(ContactState.Confirmed, s.Contact.State);
        Assert.AreEqual(response, s.Contact.Response);
        Assert.IsFalse(s.TryRecordContact(Answer(c, 42, "M2")));
        Assert.IsFalse(s.EndContactWait(c.HandoffId));
        Assert.AreEqual(ContactState.Confirmed, s.Contact.State);
        Assert.IsNull(s.TakeNotice());
        Assert.AreEqual(1, adapter.Calls);
    }

    [TestMethod]
    public async Task Contact_UnrelatedEventsCannotConsumeSequenceOrConfirm()
    {
        var (s, c) = await AwaitAnswer();
        foreach (var bad in new[] {
            Answer(c, session: "other"), Answer(c, handoff: "other"), Answer(c, position: "A"),
            Answer(c, unit: RadioUnit.COM2), Answer(c, source: "bridge"),
            Answer(c, generation: 2), Answer(c, generation: 4), Answer(c, 40),
            Answer(c, at: clock.Now.AddMilliseconds(1)) })
        {
            Assert.IsFalse(s.TryRecordContact(bad));
            Assert.AreEqual(ContactState.AwaitingResponse, s.Contact.State);
        }
        Assert.IsTrue(s.TryRecordContact(Answer(c)));
    }

    [TestMethod]
    public async Task Contact_PreSwapMessagesAndReplaysNeverConfirm()
    {
        var s = OfflineSession();
        var c = BeginContact(s);
        Assert.IsTrue(await SessionSwap(s, c, () =>
        {
            Assert.IsFalse(s.TryRecordContact(Answer(c)));
            Assert.AreEqual(ContactState.NotAttempted, s.Contact.State);
        }));
        clock.Now = c.StartedAtUtc.AddSeconds(1);
        Assert.IsFalse(s.TryRecordContact(Answer(c, 41, "new-id")));
        Assert.IsFalse(s.TryRecordContact(Answer(c, 42, "M1")));
        Assert.IsFalse(s.TryRecordContact(Answer(c, 43, "at-swap", at: c.StartedAtUtc)));
        Assert.IsTrue(s.TryRecordContact(Answer(c, 44, "fresh")));
    }

    [TestMethod]
    public async Task Contact_UnverifiedOutOfOrderAndStaleMessagesRemainUnconfirmed()
    {
        var (s, c) = await AwaitAnswer();
        Assert.IsFalse(s.TryRecordContact(Answer(c, 42, "M2", status: Verification.Unverified)));
        Assert.IsFalse(s.TryRecordContact(Answer(c, 41, "M1")));
        Assert.IsFalse(s.TryRecordContact(Answer(c, 43, "M2")));
        Assert.IsFalse(s.TryRecordContact(Answer(c, 44, "M3", status: Verification.Rejected)));
        Assert.IsFalse(s.TryRecordContact(Answer(c, 45, "M4", status: Verification.Unknown)));
        var old = Answer(c, 46, "M5");
        clock.Now = clock.Now.AddSeconds(11);
        Assert.IsFalse(s.TryRecordContact(old));
        Assert.AreEqual(ContactState.AwaitingResponse, s.Contact.State);
        Assert.IsTrue(s.TryRecordContact(Answer(c, 47, "M6")));
    }

    [TestMethod]
    public async Task Contact_TimeoutIsScopedAndNeverRetriesOrSelectsFallback()
    {
        var (s, c) = await AwaitAnswer();
        Assert.IsFalse(s.EndContactWait("previous"));
        Assert.IsTrue(s.EndContactWait(c.HandoffId));
        Assert.IsFalse(s.EndContactWait(c.HandoffId));
        Assert.IsFalse(s.TryRecordContact(Answer(c)));
        Assert.AreEqual(ContactState.Unknown, s.Contact.State);
        Assert.AreEqual(c.TargetPositionId, s.PositionId);
        Assert.IsNotNull(s.Contact.VerifiedSwap);
        Assert.AreEqual(1, adapter.Calls);
    }

    [TestMethod]
    public async Task Contact_SourceRevocationBeforeSwapOrAfterConfirmationIsFinal()
    {
        var s = OfflineSession();
        var c = BeginContact(s);
        Assert.IsTrue(await SessionSwap(s, c, () => Assert.IsTrue(s.RevokeContactSource(c.HandoffId))));
        clock.Now = c.StartedAtUtc.AddSeconds(1);
        Assert.AreEqual(ContactState.Unknown, s.Contact.State);
        Assert.IsFalse(s.TryRecordContact(Answer(c)));
        var next = OfflineSession();
        var second = BeginContact(next, baseline: 105);
        Assert.IsTrue(await SessionSwap(next, second, () => { }));
        clock.Now = second.StartedAtUtc.AddSeconds(1);
        Assert.IsFalse(next.RevokeContactSource(c.HandoffId));
        Assert.IsTrue(next.TryRecordContact(Answer(second)));
        Assert.IsTrue(next.RevokeContactSource(second.HandoffId));
        Assert.IsFalse(next.TryRecordContact(Answer(second, 42, "late")));
        Assert.AreEqual(ContactState.Unknown, next.Contact.State);
        Assert.IsNull(next.Contact.Response);
    }

    [DataTestMethod]
    [DataRow("phase")]
    [DataRow("route")]
    [DataRow("takeover")]
    [DataRow("shared-reconnect")]
    public async Task Contact_ContextLossRejectsLateResponse(string change)
    {
        var (s, c) = await AwaitAnswer();
        switch (change)
        {
            case "phase": Assert.IsTrue(s.Transition(FlightPhase.Takeoff, FlightPhase.Climb)); break;
            case "route": s.SetRoute(null); break;
            case "takeover": Assert.IsTrue(s.ChangeControl(7, 10)); break;
            case "shared-reconnect": Assert.IsTrue(coordinator.AdvanceControl(8, 9)); break;
        }
        Assert.IsFalse(s.TryRecordContact(Answer(c)));
        Assert.IsNull(s.TakeNotice());
        Assert.IsNull(s.Contact.Response);
        Assert.AreEqual(ContactState.NotAttempted, s.Contact.State);
        Assert.AreEqual("B", s.PositionId);
    }

    [TestMethod]
    public async Task Contact_PeerWriteInvalidatesOldRadioProof()
    {
        var (s, c) = await AwaitAnswer();
        var peer = OfflineSession();
        var other = BeginContact(peer, baseline: 105);
        Assert.IsTrue(await SessionSwap(peer, other, () =>
        {
            Assert.IsFalse(s.TryRecordContact(Answer(c)));
            Assert.IsNull(s.TakeNotice());
        }));
        clock.Now = other.StartedAtUtc.AddSeconds(1);
        Assert.IsFalse(s.TryRecordContact(Answer(c)));
        Assert.IsTrue(peer.TryRecordContact(Answer(other)));
    }

    [TestMethod]
    public async Task Contact_CenterToCenterOnlyAcceptsNewTargetAndHandoff()
    {
        var s = CenterSession();
        var active = ActivateCenters(s, "ABC");
        var first = BeginContact(s, s.SetCenterBoundary(Crossing(active, 0)));
        Assert.IsTrue(await SessionSwap(s, first, () => { }));
        var second = BeginContact(s, s.SetCenterBoundary(Crossing(active, 1)), 105);
        Assert.IsTrue(await SessionSwap(s, second, () => { }));
        clock.Now = second.StartedAtUtc.AddSeconds(1);
        Assert.IsFalse(s.TryRecordContact(Answer(first)));
        Assert.IsFalse(s.TryRecordContact(Answer(second, position: "B")));
        Assert.IsFalse(s.TryRecordContact(Answer(second, handoff: first.HandoffId)));
        Assert.IsTrue(s.TryRecordContact(Answer(second)));
        Assert.AreEqual("C", s.Contact.Response!.TargetPositionId);
        Assert.AreEqual(AtcStation.Center, s.ActiveStation);
        Assert.IsTrue(s.CenterRoutes.CancelReroutes(active.Stamp));
        Assert.IsNull(s.Contact.Response);
    }
}
