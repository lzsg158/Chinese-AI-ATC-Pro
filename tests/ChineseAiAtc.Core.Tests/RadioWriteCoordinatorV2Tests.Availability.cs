using System.Security.Cryptography;
using System.Text;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Health = ChineseAiAtc.Core.Models.ControllerAvailabilityStatus;
using Failure = ChineseAiAtc.Core.Models.ControllerAvailabilityFailureKind;
using Evidence = ChineseAiAtc.Core.Services.AvailabilityEvidenceStateV2;
using Subject = ChineseAiAtc.Core.Models.ControllerAvailabilitySubjectKind;

namespace ChineseAiAtc.Core.Tests;

public sealed partial class RadioWriteCoordinatorV2Tests
{
    private static readonly ControllerAvailabilitySourceV2 Authority = new("host-health", 12, 30);
    private static RadioRouteV2 GroundLink => Route with { DirectedHandoffLinkId = "GROUND-TO-TOWER" };
    private static readonly byte[] OriginalEvidence = Encoding.UTF8.GetBytes("synthetic host disable event");
    private static readonly string Digest = Convert.ToHexString(SHA256.HashData(OriginalEvidence));

    private HandoffOperationContext Monitor(RadioHandoffSessionV2 s, RadioRouteV2 route)
    {
        var c = s.Begin(route, 7, 9, 100, route.TargetMHz, Feed, Authority);
        Assert.IsNotNull(c);
        clock.Now = c.StartedAtUtc.AddSeconds(1);
        return c;
    }

    private (RadioHandoffSessionV2 Session, HandoffOperationContext Request) MonitoredLink()
    {
        var s = OfflineSession();
        s.SetRoute(GroundLink);
        return (s, Monitor(s, GroundLink));
    }

    private ControllerAvailabilityObservation EventFor(HandoffOperationContext c, long seq,
        Health status = Health.Unavailable, bool link = false, string? id = null,
        string? source = null, long generation = 12, string? session = null,
        string? plan = null, string? coverage = null, string? frequencies = null,
        string? from = null, string? to = null, DateTimeOffset? at = null, string? evidenceId = null) =>
        new(session ?? c.SessionId, plan ?? c.PlanVersion, coverage ?? c.CoverageVersion,
            frequencies ?? c.FrequencyPlanVersion, generation, seq, at ?? clock.Now,
            link ? Subject.DirectedHandoffLink : Subject.Position,
            id ?? (link ? c.DirectedHandoffLinkId! : c.TargetPositionId),
            link ? from ?? c.SourcePositionId : null, link ? to ?? c.TargetPositionId : null,
            status, status switch
            {
                Health.Available => Failure.None,
                Health.Unknown => Failure.Unknown,
                _ => link ? Failure.DirectedHandoffLinkDisabled : Failure.PositionDisabled
            }, source ?? Authority.AuthorityId, evidenceId ?? $"EV-{seq}",
            status == Health.Unavailable ? Digest : null);

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Availability_RecoveryAndUnknownSupersedeOldFailures(bool link)
    {
        var (s, c) = MonitoredLink();
        AvailabilityEvidenceV2 Current() => link ? s.Availability!.DirectedLink : s.Availability!.Target;
        Assert.AreEqual(Evidence.Missing, Current().State);
        var down = EventFor(c, 31, link: link);
        Assert.IsTrue(s.RecordAvailability(c, down, OriginalEvidence));
        Assert.AreEqual(Health.Unavailable, Current().Status);
        Assert.IsFalse(s.RecordAvailability(c, down, OriginalEvidence));
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 32, Health.Available, link)));
        Assert.IsFalse(s.RecordAvailability(c, down, OriginalEvidence));
        Assert.AreEqual(Health.Available, Current().Status);
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 33, link: link), OriginalEvidence));
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 34, Health.Unknown, link)));
        Assert.AreEqual(Health.Unknown, Current().Status);
        Assert.IsFalse(s.RecordAvailability(c, EventFor(c, 33, link: link), OriginalEvidence));
        Assert.AreEqual(34L, Current().Sequence!.Value);
        Assert.AreEqual(0, adapter.Calls);
        Assert.AreEqual("A", s.PositionId);
        Assert.IsNull(s.TakeNotice());
    }

    [TestMethod]
    public void Availability_PositionAndOneWayLinkAreIndependent()
    {
        var (s, c) = MonitoredLink();
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 80), OriginalEvidence));
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 31, link: true), OriginalEvidence));
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 81, Health.Available)));
        Assert.AreEqual(Health.Available, s.Availability!.Target.Status);
        Assert.AreEqual(Health.Unavailable, s.Availability.DirectedLink.Status);
        foreach (var other in new[] {
            EventFor(c, 99, Health.Available, true, from: "B", to: "A"),
            EventFor(c, 99, Health.Available, true, from: "C"),
            EventFor(c, 99, Health.Available, true, to: "C"),
            EventFor(c, 99, Health.Available, true, id: "OTHER") })
            Assert.IsFalse(s.RecordAvailability(c, other));
        Assert.AreEqual(31L, s.Availability.DirectedLink.Sequence!.Value);
        Assert.AreEqual(Health.Unavailable, s.Availability.DirectedLink.Status);
    }

    [TestMethod]
    public void Availability_ForeignEventsDoNotAdvanceTrustedSequence()
    {
        var (s, c) = MonitoredLink();
        Assert.AreEqual(Authority.AuthorityId, c.ControllerAvailabilityAuthorityId);
        Assert.AreEqual(Authority.Generation, c.ControllerAvailabilityAuthorityGeneration!.Value);
        Assert.AreEqual(Authority.SequenceBaseline, c.ControllerAvailabilitySequenceBaseline);
        foreach (var other in new[] {
            EventFor(c, 30), EventFor(c, 100, session: "foreign"), EventFor(c, 100, id: "A"),
            EventFor(c, 100, plan: "wrong"), EventFor(c, 100, coverage: "wrong"),
            EventFor(c, 100, frequencies: "wrong"), EventFor(c, 100, generation: 11),
            EventFor(c, 100, generation: 13), EventFor(c, 100, source: "bridge"),
            EventFor(c, 100, source: "audio"), EventFor(c, 100, source: Feed.SourceId) })
            Assert.IsFalse(s.RecordAvailability(c, other, OriginalEvidence));
        Assert.AreEqual(Evidence.Missing, s.Availability!.Target.State);
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 31), OriginalEvidence));
        Assert.AreEqual(Health.Unavailable, s.Availability.Target.Status);
    }

    [TestMethod]
    public void Availability_MissingOrWrongBytesCannotProveFailure()
    {
        var (s, c) = MonitoredLink();
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 31), OriginalEvidence));
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 32)));
        Assert.AreEqual(Evidence.InvalidDigest, s.Availability!.Target.State);
        Assert.IsNull(s.Availability.Target.Observation);
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 33), new byte[] { 1, 2 }));
        Assert.IsFalse(s.RecordAvailability(c, EventFor(c, 33), OriginalEvidence));
        Assert.AreEqual(Health.Unknown, s.Availability.Target.Status);
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 34), OriginalEvidence));
        Assert.AreEqual(Health.Unavailable, s.Availability.Target.Status);
    }

    [TestMethod]
    public void Availability_ConflictStaysUnknownUntilStrictlyNewerEvidence()
    {
        var (s, c) = MonitoredLink();
        var first = EventFor(c, 31);
        Assert.IsTrue(s.RecordAvailability(c, first, OriginalEvidence));
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 31, Health.Available)));
        Assert.IsFalse(s.RecordAvailability(c, first, OriginalEvidence));
        Assert.AreEqual(Evidence.Conflict, s.Availability!.Target.State);
        Assert.IsNull(s.Availability.Target.Observation);
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 32), OriginalEvidence));
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 32, evidenceId: "other"), OriginalEvidence));
        Assert.AreEqual(Health.Unknown, s.Availability.Target.Status);
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 33, Health.Available)));
        Assert.AreEqual(Health.Available, s.Availability.Target.Status);
    }

    [TestMethod]
    public void Availability_ExpiresOnReadAndInvalidEventsNeverBecomeFresh()
    {
        var (s, c) = MonitoredLink();
        var down = EventFor(c, 31);
        Assert.IsTrue(s.RecordAvailability(c, down, OriginalEvidence));
        clock.Now = clock.Now.AddSeconds(10);
        Assert.AreEqual(Health.Unavailable, s.Availability!.Target.Status);
        clock.Now = clock.Now.AddTicks(1);
        Assert.AreEqual(Evidence.Expired, s.Availability.Target.State);
        clock.Now = down.ObservedAtUtc;
        Assert.AreEqual(Health.Unknown, s.Availability.Target.Status);
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 32, at: c.StartedAtUtc.AddTicks(-1)), OriginalEvidence));
        Assert.AreEqual(Evidence.InvalidTime, s.Availability.Target.State);
        var future = EventFor(c, 33, at: clock.Now.AddSeconds(1));
        Assert.IsTrue(s.RecordAvailability(c, future, OriginalEvidence));
        clock.Now = future.ObservedAtUtc;
        Assert.AreEqual(Evidence.InvalidTime, s.Availability.Target.State);
        Assert.IsFalse(s.RecordAvailability(c, down, OriginalEvidence));
    }

    [TestMethod]
    public void Availability_NoAuthorityOrMissingDirectionalIdCannotBeInferred()
    {
        var s = OfflineSession();
        var c = BeginContact(s);
        Assert.IsNull(s.Availability);
        Assert.IsFalse(s.RecordAvailability(c, EventFor(c, 31), OriginalEvidence));
        s.SetRoute(null);
        s.SetRoute(Route);
        var retry = Monitor(s, Route);
        Assert.IsFalse(s.RecordAvailability(retry, EventFor(retry, 31, link: true, id: "guess"), OriginalEvidence));
        Assert.AreEqual(Evidence.Missing, s.Availability!.DirectedLink.State);
        Assert.IsTrue(s.RecordAvailability(retry, EventFor(retry, 31), OriginalEvidence));
    }

    [TestMethod]
    public void Availability_OldRequestAndRevokedSourceCannotAffectRetry()
    {
        var (s, c) = MonitoredLink();
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 31), OriginalEvidence));
        s.SetRoute(null);
        Assert.IsNull(s.Availability);
        s.SetRoute(GroundLink);
        var retry = Monitor(s, GroundLink);
        Assert.AreNotEqual(c.HandoffId, retry.HandoffId);
        Assert.IsFalse(s.RecordAvailability(c, EventFor(c, 90), OriginalEvidence));
        Assert.IsFalse(s.RevokeAvailabilitySource(c));
        Assert.IsTrue(s.RecordAvailability(retry, EventFor(retry, 31, Health.Available)));
        Assert.IsTrue(s.RevokeAvailabilitySource(retry));
        Assert.IsFalse(s.RecordAvailability(retry, EventFor(retry, 32), OriginalEvidence));
        Assert.IsNull(s.Availability);
    }

    [DataTestMethod]
    [DataRow("control")]
    [DataRow("reconnect")]
    [DataRow("phase")]
    [DataRow("readback")]
    public void Availability_ContextChangeDiscardsEvidence(string change)
    {
        var (s, c) = MonitoredLink();
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 31), OriginalEvidence));
        switch (change)
        {
            case "control": Assert.IsTrue(s.ChangeControl(7, 10)); break;
            case "reconnect": Assert.IsTrue(coordinator.AdvanceControl(8, 9)); break;
            case "phase": Assert.IsTrue(s.Transition(FlightPhase.Takeoff, FlightPhase.Climb)); break;
            case "readback": s.RequireReadback(new ReadbackInstruction { Callsign = "CCA1234", Runway = "36" }); break;
        }
        Assert.IsNull(s.Availability);
        Assert.IsFalse(s.RecordAvailability(c, EventFor(c, 32), OriginalEvidence));
    }

    [TestMethod]
    public async Task Availability_ConcurrentRecoveryBeatsReplayedOutage()
    {
        var (s, c) = MonitoredLink();
        var messages = Enumerable.Range(31, 32).Select(i =>
            EventFor(c, i, i == 62 ? Health.Available : Health.Unavailable)).ToArray();
        await Task.WhenAll(messages.Reverse().Select(m =>
            Task.Run(() => s.RecordAvailability(c, m, OriginalEvidence))));
        Assert.AreEqual(Health.Available, s.Availability!.Target.Status);
        Assert.AreEqual(62L, s.Availability.Target.Sequence!.Value);
        Assert.AreEqual(0, adapter.Calls);
    }

    [TestMethod]
    public async Task Availability_CenterLinkEndsAtSwapAndSilenceNeverReopensIt()
    {
        var s = CenterSession();
        var active = ActivateCenters(s, "ABC");
        var c = Monitor(s, s.SetCenterBoundary(Crossing(active, 0))!);
        Assert.IsNotNull(c.DirectedHandoffLinkId);
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 31, link: true), OriginalEvidence));
        Assert.AreEqual(Health.Unavailable, s.Availability!.DirectedLink.Status);
        Assert.AreEqual(0, adapter.Calls);
        Assert.IsTrue(s.RecordAvailability(c, EventFor(c, 32, Health.Available, true)));
        Assert.IsTrue(await SessionSwap(s, c, () => { }));
        Assert.IsNull(s.Availability);
        Assert.IsTrue(s.EndContactWait(c.HandoffId));
        Assert.IsFalse(s.RecordAvailability(c, EventFor(c, 33), OriginalEvidence));
        Assert.AreEqual("B", s.PositionId);
        Assert.AreEqual(1, adapter.Calls);
    }
}
