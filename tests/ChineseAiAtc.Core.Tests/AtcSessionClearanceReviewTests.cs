using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcSessionClearanceReviewTests
{
    private static AtcSession CreateTakeoffSession(
        OperationalClearanceGate? gate = null,
        IAtcSessionEventJournalSink? sink = null,
        IAtcPhraseologyClearanceAuthority? authority = null)
    {
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = "CCA1234" },
            sink,
            gate,
            phraseologyClearanceAuthority: authority);
        session.SetActiveStation(AtcStation.Tower);
        Assert.IsTrue(session.TryTransitionFlightPhase(
            FlightPhase.Unknown, FlightPhase.Parked).IsAccepted);
        Assert.IsTrue(session.TryTransitionFlightPhase(
            FlightPhase.Parked, FlightPhase.Taxi).IsAccepted);
        return session;
    }

    private static OperationalClearanceProposal CreateTakeoffProposal(AtcSession session) => new()
    {
        SessionId = session.SessionId,
        Callsign = "CCA1234",
        AirportId = "ZSSS",
        Intent = AtcIntent.RequestTakeoff,
        RequestedByStation = AtcStation.Tower,
        Runway = "36"
    };

    private static OperationalClearanceEvidenceSnapshot CreateEvidence(
        OperationalClearanceProposal proposal,
        OperationalClearanceContext context,
        DateTimeOffset observedAtUtc) => new()
    {
        SessionId = context.SessionId,
        Callsign = context.Callsign,
        AirportId = context.AirportId,
        ObservedAtUtc = observedAtUtc,
        ActiveStation = context.ActiveStation,
        CurrentFlightPhase = context.CurrentFlightPhase,
        ActiveRadioVerified = true,
        Runway = proposal.Runway,
        GroundRouteId = proposal.GroundRouteId,
        StandAreaStatus = GroundAreaSafetyStatus.Clear,
        GroundRouteStatus = GroundRouteValidationStatus.Validated,
        RunwayCrossingStatus = RunwayCrossingAuthorizationStatus.NotRequired,
        RunwayOccupancy = RunwayOccupancyStatus.Clear,
        WeatherStatus = WeatherOperationalStatus.WithinLimits,
        TrafficStatus = TrafficSeparationStatus.Satisfied,
        Provenance = TestClearanceEvidence.Trusted(observedAtUtc)
    };

    [TestMethod]
    public async Task ReviewOperationalClearanceAsync_WithoutEvidenceProviderFailsClosedAndRecordsBothEvents()
    {
        var session = CreateTakeoffSession();
        var proposal = CreateTakeoffProposal(session);

        var result = await session.ReviewOperationalClearanceAsync(
            proposal,
            "ZSSS",
            DateTimeOffset.UtcNow);

        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Status);
        CollectionAssert.Contains(
            result.Failures.ToArray(),
            ClearanceValidationFailure.EvidenceProviderUnavailable);
        Assert.IsFalse(result.CanPresentForControllerReview);

        var events = session.EventJournal
            .Where(item => item.Type is
                AtcSessionEventType.OperationalClearanceReviewRequested
                or AtcSessionEventType.OperationalClearanceReviewCompleted)
            .ToArray();

        Assert.AreEqual(2, events.Length);
        Assert.AreEqual(events[0].CorrelationId, events[1].CorrelationId);
        Assert.AreEqual(proposal.ProposalId, events[0].ClearanceProposal!.ProposalId);
        Assert.AreEqual(ClearanceValidationStatus.Rejected, events[1].ClearanceValidation!.Status);
        Assert.IsTrue(events[1].Text!.Contains(nameof(ClearanceValidationFailure.EvidenceProviderUnavailable)));
        Assert.IsTrue(events[1].Text!.Contains("未发出许可"));
    }

    [TestMethod]
    public async Task ReviewOperationalClearanceAsync_PersistsSuccessfulReviewAndEvidenceWithoutIssuingClearance()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "ChineseAiAtcClearanceReviewTests",
            Guid.NewGuid().ToString("N"));

        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var now = DateTimeOffset.UtcNow;
            var provider = new DelegateEvidenceProvider((proposal, context, _) =>
                Task.FromResult<OperationalClearanceEvidenceSnapshot?>(
                    CreateEvidence(proposal, context, now)));
            var session = CreateTakeoffSession(new OperationalClearanceGate(provider), store);
            var proposal = CreateTakeoffProposal(session);

            var result = await session.ReviewOperationalClearanceAsync(proposal, "ZSSS", now);

            Assert.AreEqual(ClearanceValidationStatus.ValidatedForControllerReview, result.Status);
            Assert.IsTrue(result.CanPresentForControllerReview);
            Assert.IsNotNull(result.EvidenceSnapshot);
            Assert.AreEqual(AtcSessionEventJournalPersistenceStatus.Healthy,
                session.EventJournalPersistenceStatus);

            var persistedStore = new AtcSessionEventJournalFileStore(directory);
            var history = persistedStore.ReadClearanceReviewHistory(session.SessionId);
            Assert.AreEqual(2, history.Count);
            Assert.AreEqual(AtcSessionEventType.OperationalClearanceReviewRequested, history[0].Type);
            Assert.AreEqual(AtcSessionEventType.OperationalClearanceReviewCompleted, history[1].Type);
            Assert.AreEqual(history[0].CorrelationId, history[1].CorrelationId);
            Assert.AreEqual(proposal.ProposalId, history[1].ClearanceProposal!.ProposalId);
            Assert.AreEqual(ClearanceValidationStatus.ValidatedForControllerReview,
                history[1].ClearanceValidation!.Status);
            Assert.AreEqual(result.EvidenceSnapshotId,
                history[1].ClearanceValidation!.EvidenceSnapshot!.SnapshotId);
            Assert.AreEqual(RunwayOccupancyStatus.Clear,
                history[1].ClearanceValidation!.EvidenceSnapshot!.RunwayOccupancy);
            Assert.IsTrue(history[1].Text!.Contains("尚未发出许可"));

            var allEvents = persistedStore.ReadSession(session.SessionId);
            Assert.IsFalse(allEvents.Any(item => item.Type.ToString().Contains("Issued", StringComparison.Ordinal)));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task ReviewOperationalClearanceAsync_RejectsProposalThatDoesNotMatchSessionIdentity()
    {
        var provider = new DelegateEvidenceProvider((_, _, _) =>
            Task.FromResult<OperationalClearanceEvidenceSnapshot?>(null));
        var session = CreateTakeoffSession(new OperationalClearanceGate(provider));
        var proposal = CreateTakeoffProposal(session) with { Callsign = "MU9999" };

        var result = await session.ReviewOperationalClearanceAsync(
            proposal,
            "ZSSS",
            DateTimeOffset.UtcNow);

        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Status);
        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.ContextMismatch);
        Assert.AreEqual(0, provider.CallCount);
        Assert.IsTrue(session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.OperationalClearanceReviewCompleted
            && item.ClearanceValidation!.Failures.Contains(ClearanceValidationFailure.ContextMismatch)));
    }

    [TestMethod]
    public async Task ReviewOperationalClearanceAsync_RejectsIfSessionIdentityChangesWhileEvidenceIsLoading()
    {
        AtcSession? session = null;
        var now = DateTimeOffset.UtcNow;
        var provider = new DelegateEvidenceProvider((proposal, context, _) =>
        {
            session!.UpdateAircraft(new AircraftSnapshot { Callsign = "MU1234" });
            return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(
                CreateEvidence(proposal, context, now));
        });
        session = CreateTakeoffSession(new OperationalClearanceGate(provider));
        var proposal = CreateTakeoffProposal(session);

        var result = await session.ReviewOperationalClearanceAsync(proposal, "ZSSS", now);

        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Status);
        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.ContextMismatch);
        Assert.IsFalse(result.CanPresentForControllerReview);
    }

    [TestMethod]
    public async Task ReviewOperationalClearanceAsync_RecordsCancellationAndRethrowsCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var provider = new DelegateEvidenceProvider((_, _, token) =>
            throw new OperationCanceledException(token));
        var session = CreateTakeoffSession(new OperationalClearanceGate(provider));
        var proposal = CreateTakeoffProposal(session);

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            session.ReviewOperationalClearanceAsync(
                proposal,
                "ZSSS",
                DateTimeOffset.UtcNow,
                cancellation.Token));

        Assert.AreEqual(0, provider.CallCount);
        var history = session.EventJournal
            .Where(item => item.Type is
                AtcSessionEventType.OperationalClearanceReviewRequested
                or AtcSessionEventType.OperationalClearanceReviewCancelled)
            .ToArray();
        Assert.AreEqual(2, history.Length);
        Assert.AreEqual(history[0].CorrelationId, history[1].CorrelationId);
        Assert.AreEqual(AtcSessionEventType.OperationalClearanceReviewCancelled, history[1].Type);
        Assert.IsTrue(history[1].Text!.Contains("未发出许可"));
    }

    [TestMethod]
    public async Task ReviewOperationalClearanceAsync_TimeoutRejectsLateEvidenceAndAllowsRetry()
    {
        var late = new TaskCompletionSource<OperationalClearanceEvidenceSnapshot?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var first = true;
        var now = DateTimeOffset.UtcNow;
        CancellationToken firstToken = default;
        OperationalClearanceEvidenceSnapshot? delayed = null;
        var provider = new DelegateEvidenceProvider((proposal, context, token) =>
        {
            var evidence = CreateEvidence(proposal, context, now);
            if (!first)
                return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(evidence);
            first = false;
            firstToken = token;
            delayed = evidence;
            return late.Task;
        });
        var session = CreateTakeoffSession(new OperationalClearanceGate(provider,
            evidenceLookupTimeout: TimeSpan.FromMilliseconds(250)));
        var rejected = await session.ReviewOperationalClearanceAsync(
            CreateTakeoffProposal(session), "ZSSS", now).WaitAsync(TimeSpan.FromSeconds(4));
        Assert.IsTrue(firstToken.IsCancellationRequested);
        Assert.IsFalse(rejected.CanPresentForControllerReview);
        Assert.IsNull(rejected.EvidenceSnapshot);
        CollectionAssert.Contains(rejected.Failures.ToArray(), ClearanceValidationFailure.EvidenceProviderFailure);

        var retry = await session.ReviewOperationalClearanceAsync(CreateTakeoffProposal(session), "ZSSS", now);
        Assert.IsTrue(retry.CanPresentForControllerReview);
        late.SetResult(delayed);
        var completed = session.EventJournal.Where(item =>
            item.Type == AtcSessionEventType.OperationalClearanceReviewCompleted).ToArray();
        Assert.AreEqual(2, completed.Length);
        Assert.AreNotEqual(completed[0].CorrelationId, completed[1].CorrelationId);
        Assert.IsFalse(completed[0].ClearanceValidation!.CanPresentForControllerReview);
        Assert.AreEqual(retry.EvidenceSnapshotId, completed[1].ClearanceValidation!.EvidenceSnapshotId);
        Assert.AreNotEqual(delayed!.SnapshotId, retry.EvidenceSnapshotId);
    }

    [TestMethod]
    public async Task ReviewOperationalClearanceAsync_CallerCanCancelUnresponsiveProvider()
    {
        using var cancellation = new CancellationTokenSource();
        var pending = new TaskCompletionSource<OperationalClearanceEvidenceSnapshot?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var provider = new DelegateEvidenceProvider((_, _, _) => pending.Task);
        var session = CreateTakeoffSession(new OperationalClearanceGate(provider));
        var review = session.ReviewOperationalClearanceAsync(
            CreateTakeoffProposal(session), "ZSSS", DateTimeOffset.UtcNow, cancellation.Token);
        Assert.AreEqual(1, provider.CallCount);
        cancellation.Cancel();
        var error = await Assert.ThrowsExceptionAsync<OperationCanceledException>(
            () => review.WaitAsync(TimeSpan.FromSeconds(3)));
        Assert.AreEqual(cancellation.Token, error.CancellationToken);
        pending.SetResult(null);
        Assert.AreEqual(1, session.EventJournal.Count(item =>
            item.Type == AtcSessionEventType.OperationalClearanceReviewCancelled));
        Assert.IsFalse(session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.OperationalClearanceReviewCompleted));
    }

    [TestMethod]
    public async Task ReviewOperationalClearanceAsync_CancellationWinsOverSuccessfulReturn()
    {
        using var cancellation = new CancellationTokenSource();
        var now = DateTimeOffset.UtcNow;
        var provider = new DelegateEvidenceProvider((proposal, context, _) =>
        {
            cancellation.Cancel();
            return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(
                CreateEvidence(proposal, context, now));
        });
        var session = CreateTakeoffSession(new OperationalClearanceGate(provider));
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            session.ReviewOperationalClearanceAsync(
                CreateTakeoffProposal(session), "ZSSS", now, cancellation.Token));
        Assert.IsFalse(session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.OperationalClearanceReviewCompleted));
    }

    private static AtcPhraseologyTemplateRequest TakeoffPhraseology() => new()
    {
        Request = new AtcRequest { Callsign = "CCA1234", Intent = AtcIntent.RequestTakeoff,
            Station = AtcStation.Tower, Confidence = 1 },
        Scenario = AtcPhraseologyScenario.TakeoffInstruction,
        ClearanceContext = new AtcPhraseologyClearanceContext
        {
            Status = ClearanceValidationStatus.ValidatedForControllerReview,
            Scenario = AtcPhraseologyScenario.TakeoffInstruction,
            Runway = "36", WindDirectionDegrees = 360, WindSpeedKnots = 5
        }
    };

    private sealed class ApprovalAuthority(Func<AtcPhraseologyApprovalRequest, AtcPhraseologyApprovalDecision?> consume)
        : IAtcPhraseologyClearanceAuthority
    {
        public int Calls { get; private set; }
        public AtcPhraseologyApprovalDecision? ConsumeApproval(AtcPhraseologyApprovalRequest request)
        {
            Calls++;
            return consume(request);
        }
    }

    private static AtcPhraseologyApprovalDecision Approve(AtcPhraseologyApprovalRequest request) =>
        new(request, Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddSeconds(2));

    private static OperationalClearanceGate FreshGate() => new(new DelegateEvidenceProvider((proposal, context, _) =>
        Task.FromResult<OperationalClearanceEvidenceSnapshot?>(
            CreateEvidence(proposal, context, DateTimeOffset.UtcNow.AddMilliseconds(-100)))));

    [TestMethod]
    public async Task ApprovedPhraseology_ConsumesExactApprovalAndRejectsReplay()
    {
        var authority = new ApprovalAuthority(request =>
        {
            Assert.AreEqual("36", request.Phraseology.ClearanceContext!.Runway);
            Assert.AreEqual("CCA1234", request.SessionContext.Callsign);
            Assert.AreEqual(5, request.Phraseology.ClearanceContext.WindSpeedKnots);
            return Approve(request);
        });
        var session = CreateTakeoffSession(FreshGate(), authority: authority);
        var proposal = CreateTakeoffProposal(session);
        var first = await session.GenerateApprovedPhraseologyAsync(TakeoffPhraseology(), proposal, "ZSSS");
        Assert.AreEqual(AtcPhraseologyStatus.Ready, first.Status);
        Assert.IsTrue(first.SafetyNote.IsClearanceAuthorized);
        StringAssert.Contains(first.Text, "可以起飞");
        Assert.AreEqual(proposal.ProposalId, first.ClearanceProposalId);
        Assert.IsNotNull(first.ClearanceApprovalId);
        Assert.IsNotNull(first.ClearanceEvidenceSnapshotId);
        var replay = await session.GenerateApprovedPhraseologyAsync(TakeoffPhraseology(), proposal, "ZSSS");
        Assert.IsFalse(replay.SafetyNote.IsClearanceAuthorized);
        Assert.AreEqual(1, authority.Calls);
        var audit = session.EventJournal.Single(item =>
            item.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized);
        Assert.AreEqual(first.ClearanceApprovalId, audit.CorrelationId);
        Assert.AreEqual(first.ClearanceApprovalId, audit.PhraseologyApproval!.ApprovalId);
        Assert.AreEqual(first.ClearanceProposalId, audit.ClearanceProposal!.ProposalId);
        Assert.AreEqual(first.ClearanceEvidenceSnapshotId, audit.ClearanceValidation!.EvidenceSnapshotId);
        Assert.AreEqual(first.Text, audit.Text);
        Assert.AreEqual(AtcPhraseologyScenario.TakeoffInstruction, audit.PhraseologyApproval.Scenario);
    }

    [TestMethod]
    public async Task ApprovedPhraseology_PersistsExactAuthorizedTextAndRejectsInvalidAudit()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ChineseAiAtcClearanceReviewTests",
            Guid.NewGuid().ToString("N"));
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var session = CreateTakeoffSession(FreshGate(), store, new ApprovalAuthority(Approve));
            var result = await session.GenerateApprovedPhraseologyAsync(TakeoffPhraseology(),
                CreateTakeoffProposal(session), "ZSSS");
            Assert.IsTrue(result.SafetyNote.IsClearanceAuthorized);
            Assert.AreEqual(AtcSessionEventJournalPersistenceStatus.Healthy,
                session.EventJournalPersistenceStatus);
            var history = new AtcSessionEventJournalFileStore(directory)
                .ReadClearanceReviewHistory(session.SessionId);
            Assert.AreEqual(3, history.Count);
            var audit = history[2];
            Assert.AreEqual(AtcSessionEventType.OperationalClearancePhraseologyAuthorized, audit.Type);
            Assert.AreEqual(result.Text, audit.Text);
            Assert.AreEqual(result.ClearanceApprovalId, audit.PhraseologyApproval!.ApprovalId);
            Assert.AreEqual(result.ClearanceEvidenceSnapshotId, audit.ClearanceValidation!.EvidenceSnapshotId);
            Assert.IsTrue(audit.PhraseologyApproval.ExpiresAtUtc > audit.PhraseologyApproval.ApprovedAtUtc);

            var invalid = audit with
            {
                Sequence = audit.Sequence + 1,
                EventId = Guid.NewGuid().ToString("N"),
                PhraseologyApproval = audit.PhraseologyApproval with
                {
                    Scenario = AtcPhraseologyScenario.LandingInstruction
                }
            };
            Assert.IsFalse(store.TryAppend(invalid, out var error));
            Assert.AreEqual("INVALID_EVENT", error);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task ApprovedPhraseology_InvalidApprovalIdCannotAuthorizeOrJournal()
    {
        foreach (var approvalId in new[] { new string('A', 129), "INVALID\nID" })
        {
            var authority = new ApprovalAuthority(request => Approve(request) with { ApprovalId = approvalId });
            var session = CreateTakeoffSession(FreshGate(), authority: authority);
            var result = await session.GenerateApprovedPhraseologyAsync(TakeoffPhraseology(),
                CreateTakeoffProposal(session), "ZSSS");
            Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
            Assert.IsFalse(session.EventJournal.Any(item =>
                item.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized));
        }
    }

    [TestMethod]
    public async Task ApprovedPhraseology_NoAuthorityOrNoEvidenceCannotIssue()
    {
        var session = CreateTakeoffSession(FreshGate());
        var noAuthority = await session.GenerateApprovedPhraseologyAsync(TakeoffPhraseology(),
            CreateTakeoffProposal(session), "ZSSS");
        Assert.IsFalse(noAuthority.SafetyNote.IsClearanceAuthorized);
        var authority = new ApprovalAuthority(Approve);
        var noEvidence = CreateTakeoffSession(authority: authority);
        var result = await noEvidence.GenerateApprovedPhraseologyAsync(TakeoffPhraseology(),
            CreateTakeoffProposal(noEvidence), "ZSSS");
        Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
        Assert.AreEqual(0, authority.Calls);
    }

    [TestMethod]
    public async Task ApprovedPhraseology_WrongProposalOrReplayedDecisionIsRejected()
    {
        var authority = new ApprovalAuthority(request => Approve(request with { }));
        var session = CreateTakeoffSession(FreshGate(), authority: authority);
        var request = TakeoffPhraseology();
        var wrongRunway = await session.GenerateApprovedPhraseologyAsync(request,
            CreateTakeoffProposal(session) with { Runway = "18" }, "ZSSS");
        Assert.IsFalse(wrongRunway.SafetyNote.IsClearanceAuthorized);
        Assert.AreEqual(0, authority.Calls);
        var wrongDecision = await session.GenerateApprovedPhraseologyAsync(request,
            CreateTakeoffProposal(session), "ZSSS");
        Assert.IsFalse(wrongDecision.SafetyNote.IsClearanceAuthorized);
        Assert.AreEqual(1, authority.Calls);
    }

    [TestMethod]
    public async Task ApprovedPhraseology_ApprovalIdCannotBeReusedForAnotherProposal()
    {
        var authority = new ApprovalAuthority(request => Approve(request) with { ApprovalId = "SAME-APPROVAL" });
        var session = CreateTakeoffSession(FreshGate(), authority: authority);
        var first = await session.GenerateApprovedPhraseologyAsync(TakeoffPhraseology(),
            CreateTakeoffProposal(session), "ZSSS");
        Assert.IsTrue(first.SafetyNote.IsClearanceAuthorized);
        var second = await session.GenerateApprovedPhraseologyAsync(TakeoffPhraseology(),
            CreateTakeoffProposal(session), "ZSSS");
        Assert.IsFalse(second.SafetyNote.IsClearanceAuthorized);
        Assert.IsNull(second.ClearanceApprovalId);
    }

    [TestMethod]
    public async Task ApprovedPhraseology_IdentityChangeDuringApprovalInvalidatesDecision()
    {
        AtcSession? session = null;
        var authority = new ApprovalAuthority(request =>
        {
            session!.UpdateAircraft(new AircraftSnapshot { Callsign = "CCA5678" });
            session.UpdateAircraft(new AircraftSnapshot { Callsign = "CCA1234" });
            return Approve(request);
        });
        session = CreateTakeoffSession(FreshGate(), authority: authority);
        var result = await session.GenerateApprovedPhraseologyAsync(TakeoffPhraseology(),
            CreateTakeoffProposal(session), "ZSSS");
        Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
        Assert.IsNull(result.ClearanceApprovalId);
    }

    private sealed class DelegateEvidenceProvider(
        Func<OperationalClearanceProposal, OperationalClearanceContext, CancellationToken,
            Task<OperationalClearanceEvidenceSnapshot?>> callback)
        : IOperationalClearanceEvidenceProvider
    {
        public int CallCount { get; private set; }

        public Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(
            OperationalClearanceProposal proposal,
            OperationalClearanceContext context,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return callback(proposal, context, cancellationToken);
        }
    }
}
