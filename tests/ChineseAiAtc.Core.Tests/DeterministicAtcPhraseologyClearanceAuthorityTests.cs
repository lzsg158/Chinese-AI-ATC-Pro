using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class DeterministicAtcPhraseologyClearanceAuthorityTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private const string FixedApprovalId = "APPROVAL-FIXED-0001";

    [DataRow(AtcIntent.RequestPushback)]
    [DataRow(AtcIntent.RequestTaxi)]
    [DataRow(AtcIntent.RequestTakeoff)]
    [DataRow(AtcIntent.RequestLanding)]
    [TestMethod]
    public void Authority_ApprovesCompleteRequestForEachScenario(AtcIntent intent)
    {
        var request = ValidRequest(intent);
        var authority = Authority();

        var decision = authority.ConsumeApproval(request);

        Assert.IsNotNull(decision);
        Assert.AreSame(request, decision!.Request);
        Assert.AreEqual(FixedApprovalId, decision.ApprovalId);
        Assert.AreEqual(Now, decision.ApprovedAtUtc);
        Assert.IsTrue(decision.ExpiresAtUtc > Now);
        Assert.IsTrue(decision.ExpiresAtUtc <= request.Review.EvidenceSnapshot!.ObservedAtUtc
            + OperationalClearanceGate.DefaultMaximumEvidenceAge);
    }

    [TestMethod]
    public void Authority_FixedClockAndIdProduceRepeatableDecisionWithoutCaching()
    {
        var request = ValidRequest(AtcIntent.RequestTakeoff);
        var authority = Authority();

        var first = authority.ConsumeApproval(request);
        var second = authority.ConsumeApproval(request);

        Assert.IsNotNull(first);
        Assert.IsNotNull(second);
        Assert.AreNotSame(first, second);
        Assert.AreSame(request, first!.Request);
        Assert.AreEqual(first.ApprovalId, second!.ApprovalId);
        Assert.AreEqual(first.ApprovedAtUtc, second.ApprovedAtUtc);
        Assert.AreEqual(first.ExpiresAtUtc, second.ExpiresAtUtc);
    }

    [TestMethod]
    public async Task Pushback_IsApprovedThroughSessionAndReplayIsRejected()
        => await AssertApprovedThroughSession(AtcIntent.RequestPushback, AtcPhraseologyScenario.PushbackInstruction);

    [TestMethod]
    public async Task Taxi_IsApprovedThroughSessionAndReplayIsRejected()
        => await AssertApprovedThroughSession(AtcIntent.RequestTaxi, AtcPhraseologyScenario.TaxiInstruction);

    [TestMethod]
    public async Task Takeoff_IsApprovedThroughSessionAndReplayIsRejected()
        => await AssertApprovedThroughSession(AtcIntent.RequestTakeoff, AtcPhraseologyScenario.TakeoffInstruction);

    [TestMethod]
    public async Task Landing_IsApprovedThroughSessionAndReplayIsRejected()
        => await AssertApprovedThroughSession(AtcIntent.RequestLanding, AtcPhraseologyScenario.LandingInstruction);

    [TestMethod]
    public async Task SessionWithoutInjectedAuthority_DoesNotIssueClearance()
    {
        var session = CreateSession(AtcIntent.RequestTakeoff, authority: null, out var proposal, out var phraseology);

        var result = await session.GenerateApprovedPhraseologyAsync(phraseology, proposal, "ZSSS");

        Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
        Assert.IsNull(result.ClearanceApprovalId);
        Assert.IsNull(result.ClearanceProposalId);
        Assert.IsNull(result.ClearanceEvidenceSnapshotId);
    }

    [TestMethod]
    public void Authority_RejectsNullOrMissingRequestParts()
    {
        var request = ValidRequest(AtcIntent.RequestTakeoff);
        var authority = Authority();

        Assert.IsNull(authority.ConsumeApproval(null!));
        Assert.IsNull(authority.ConsumeApproval(request with { Proposal = null! }));
        Assert.IsNull(authority.ConsumeApproval(request with { SessionContext = null! }));
        Assert.IsNull(authority.ConsumeApproval(request with { Review = null! }));
        Assert.IsNull(authority.ConsumeApproval(request with { Phraseology = null! }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = request.Phraseology with { Request = null! }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = request.Phraseology with { ClearanceContext = null }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Review = request.Review with { EvidenceSnapshot = null }
        }));
    }

    [TestMethod]
    public void Authority_RejectsUnvalidatedReviewAndEvidenceIdentityMismatch()
    {
        var request = ValidRequest(AtcIntent.RequestTakeoff);
        var authority = Authority();

        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Review = new ClearanceValidationResult(
                ClearanceValidationStatus.Rejected,
                Array.Empty<ClearanceValidationFailure>(),
                request.Review.EvidenceSnapshotId) { EvidenceSnapshot = request.Review.EvidenceSnapshot }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Review = new ClearanceValidationResult(
                ClearanceValidationStatus.ValidatedForControllerReview,
                new[] { ClearanceValidationFailure.StaleEvidence },
                request.Review.EvidenceSnapshotId) { EvidenceSnapshot = request.Review.EvidenceSnapshot }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Review = request.Review with { EvidenceSnapshotId = null }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Review = request.Review with { EvidenceSnapshotId = "different-snapshot" }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Review = request.Review with { EvidenceSnapshotId = "" }
        }));
    }

    [TestMethod]
    public void Authority_RejectsEvidenceContextAndProposalInconsistency()
    {
        var request = ValidRequest(AtcIntent.RequestTakeoff);
        var authority = Authority();
        var evidence = request.Review.EvidenceSnapshot!;

        Assert.IsNull(authority.ConsumeApproval(WithEvidence(request,
            evidence with { SessionId = Guid.NewGuid().ToString("N") })));
        Assert.IsNull(authority.ConsumeApproval(WithEvidence(request,
            evidence with { Callsign = "OTHER123" })));
        Assert.IsNull(authority.ConsumeApproval(WithEvidence(request,
            evidence with { AirportId = "ZGGG" })));
        Assert.IsNull(authority.ConsumeApproval(WithEvidence(request,
            evidence with { ActiveStation = AtcStation.Ground })));
        Assert.IsNull(authority.ConsumeApproval(WithEvidence(request,
            evidence with { CurrentFlightPhase = FlightPhase.Parked })));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Proposal = request.Proposal with { ProposalId = "" }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Proposal = request.Proposal with { ProposalId = "bad\nproposal" }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Proposal = request.Proposal with { SessionId = Guid.NewGuid().ToString("N") }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Proposal = request.Proposal with { Callsign = "OTHER123" }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Proposal = request.Proposal with { AirportId = "ZGGG" }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Proposal = request.Proposal with { RequestedByStation = AtcStation.Ground }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            SessionContext = request.SessionContext with { SessionId = Guid.NewGuid().ToString("N") }
        }));
    }

    [TestMethod]
    public void Authority_RejectsStaleFutureAndNonUtcTimes()
    {
        var request = ValidRequest(AtcIntent.RequestTakeoff);
        var authority = Authority();
        var evidence = request.Review.EvidenceSnapshot!;

        Assert.IsNull(authority.ConsumeApproval(WithEvidence(request,
            evidence with { ObservedAtUtc = Now.AddSeconds(-6) })));
        Assert.IsNull(authority.ConsumeApproval(WithEvidence(request,
            evidence with { ObservedAtUtc = Now.AddSeconds(1) })));
        Assert.IsNull(authority.ConsumeApproval(WithEvidence(request,
            evidence with { ObservedAtUtc = Now.ToOffset(TimeSpan.FromHours(8)) })));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            RequestedAtUtc = Now.AddSeconds(1)
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            RequestedAtUtc = Now.AddSeconds(-6)
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            RequestedAtUtc = Now.ToOffset(TimeSpan.FromHours(8))
        }));
    }

    [TestMethod]
    public void Authority_RejectsScenarioIntentPilotAndClearanceContextMismatch()
    {
        var request = ValidRequest(AtcIntent.RequestTakeoff);
        var authority = Authority();
        var phraseology = request.Phraseology;
        var clearance = phraseology.ClearanceContext!;

        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = phraseology with { Scenario = AtcPhraseologyScenario.LandingInstruction }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = phraseology with
            {
                ClearanceContext = clearance with { Scenario = AtcPhraseologyScenario.LandingInstruction }
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = phraseology with
            {
                ClearanceContext = clearance with
                {
                    ValidationFailures = new[] { ClearanceValidationFailure.EvidenceNotTrusted }
                }
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = phraseology with
            {
                Request = phraseology.Request with
                {
                    UntrustedFields = new[] { AtcParsedField.Runway }
                }
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = phraseology with
            {
                Request = phraseology.Request with { Callsign = "OTHER123" }
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = phraseology with
            {
                Request = phraseology.Request with { Station = AtcStation.Ground }
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = phraseology with
            {
                Request = phraseology.Request with { Intent = AtcIntent.RequestLanding }
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = phraseology with
            {
                ClearanceContext = clearance with { Status = ClearanceValidationStatus.Rejected }
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Proposal = request.Proposal with { Intent = AtcIntent.RequestLanding }
        }));
    }

    [TestMethod]
    public void Authority_RejectsMissingOrMismatchedScenarioFields()
    {
        var authority = Authority();
        var pushback = ValidRequest(AtcIntent.RequestPushback);
        var taxi = ValidRequest(AtcIntent.RequestTaxi);
        var takeoff = ValidRequest(AtcIntent.RequestTakeoff);
        var landing = ValidRequest(AtcIntent.RequestLanding);

        Assert.IsNull(authority.ConsumeApproval(WithContext(pushback,
            c => c with { Stand = null })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(pushback,
            c => c with { Runway = "36" })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(pushback,
            c => c with { WindDirectionDegrees = 360 })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(pushback,
            c => c with { TaxiRoute = "A1" })));

        Assert.IsNull(authority.ConsumeApproval(WithContext(taxi,
            c => c with { TaxiRoute = null })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(taxi,
            c => c with { HoldShortPoint = null })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(taxi,
            c => c with { Runway = null })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(taxi,
            c => c with { GroundRouteId = "OTHER-ROUTE" })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(taxi,
            c => c with { WindSpeedKnots = 5 })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(taxi,
            c => c with { Stand = "A01" })));

        Assert.IsNull(authority.ConsumeApproval(WithContext(takeoff,
            c => c with { WindDirectionDegrees = null })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(takeoff,
            c => c with { WindSpeedKnots = null })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(takeoff,
            c => c with { WindSpeedKnots = 201 })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(takeoff,
            c => c with { Runway = "18" })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(takeoff,
            c => c with { Stand = "A01" })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(takeoff,
            c => c with { GroundRouteId = "ROUTE-1" })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(takeoff,
            c => c with { Destination = "ZSSS" })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(takeoff,
            c => c with { AltitudeInstruction = AtcPhraseologyAltitudeInstruction.Climb })));

        Assert.IsNull(authority.ConsumeApproval(WithContext(landing,
            c => c with { WindDirectionDegrees = null })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(landing,
            c => c with { Runway = "09" })));
        Assert.IsNull(authority.ConsumeApproval(WithContext(landing,
            c => c with { TaxiRoute = "A1" })));
    }

    [TestMethod]
    public void Authority_ValidatesOptionalRouteResolutionWithoutAcceptingForgedOrOutOfRangeRoutes()
    {
        var authority = Authority();
        var request = ValidRequest(AtcIntent.RequestTakeoff);
        var resolution = LoadRoute();
        var verified = WithAirport(request, "CN-APT-0017");

        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = request.Phraseology with
            {
                RouteResolution = resolution,
                CurrentSegmentIndex = 0
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(request with
        {
            Phraseology = request.Phraseology with
            {
                RouteResolution = forgedResolution(resolution),
                CurrentSegmentIndex = 0
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(verified with
        {
            Phraseology = verified.Phraseology with
            {
                RouteResolution = resolution,
                CurrentSegmentIndex = -1
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(verified with
        {
            Phraseology = verified.Phraseology with
            {
                RouteResolution = resolution,
                CurrentSegmentIndex = resolution.Segments.Count
            }
        }));
        Assert.IsNull(authority.ConsumeApproval(verified with
        {
            Phraseology = verified.Phraseology with
            {
                RouteResolution = resolution,
                CurrentSegmentIndex = 0
            },
            Proposal = verified.Proposal with { AirportId = "ZSSS" }
        }));
        Assert.IsNull(authority.ConsumeApproval(verified with
        {
            Phraseology = verified.Phraseology with { RouteResolution = resolution }
        }));
        Assert.IsNotNull(authority.ConsumeApproval(verified with
        {
            Phraseology = verified.Phraseology with
            {
                RouteResolution = resolution,
                CurrentSegmentIndex = 0
            }
        }));
    }

    [TestMethod]
    public void Authority_RejectsInvalidApprovalIdAndInvalidConfiguredBounds()
    {
        var request = ValidRequest(AtcIntent.RequestTakeoff);

        Assert.IsNull(Authority(approvalIdFactory: () => "").ConsumeApproval(request));
        Assert.IsNull(Authority(approvalIdFactory: () => new string('A', 129)).ConsumeApproval(request));
        Assert.IsNull(Authority(approvalIdFactory: () => "bad\nid").ConsumeApproval(request));
        Assert.IsNull(Authority(approvalIdFactory: () => null!).ConsumeApproval(request));
        Assert.IsNull(Authority(approvalIdFactory: () => throw new InvalidOperationException())
            .ConsumeApproval(request));
        Assert.IsNull(Authority(utcNow: () => throw new InvalidOperationException())
            .ConsumeApproval(request));
        Assert.IsNull(Authority(utcNow: () => new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.FromHours(8)))
            .ConsumeApproval(request));
        Assert.IsNull(Authority(utcNow: () => default).ConsumeApproval(request));
        Assert.IsNull(Authority(approvalValidity: TimeSpan.Zero).ConsumeApproval(request));
        Assert.IsNull(Authority(approvalValidity: TimeSpan.FromMinutes(2)).ConsumeApproval(request));
        Assert.IsNull(Authority(maximumEvidenceAge: TimeSpan.Zero).ConsumeApproval(request));
        Assert.IsNull(Authority(maximumEvidenceAge: TimeSpan.FromMinutes(91)).ConsumeApproval(request));
    }

    private static DeterministicAtcPhraseologyClearanceAuthority Authority(
        Func<DateTimeOffset>? utcNow = null,
        Func<string>? approvalIdFactory = null,
        TimeSpan? approvalValidity = null,
        TimeSpan? maximumEvidenceAge = null) =>
        new(utcNow ?? (() => Now),
            approvalIdFactory ?? (() => FixedApprovalId),
            approvalValidity,
            maximumEvidenceAge);

    private static OperationalClearanceProposal Proposal(AtcIntent intent) => new()
    {
        ProposalId = Guid.NewGuid().ToString("N"),
        SessionId = Guid.NewGuid().ToString("N"),
        Callsign = "CCA1234",
        AirportId = "ZSSS",
        Intent = intent,
        RequestedByStation = Station(intent),
        Runway = intent is AtcIntent.RequestPushback ? null : "36",
        GroundRouteId = intent is AtcIntent.RequestPushback or AtcIntent.RequestTaxi
            ? "ROUTE-1"
            : null
    };

    private static AtcStation Station(AtcIntent intent) =>
        intent is AtcIntent.RequestTakeoff or AtcIntent.RequestLanding
            ? AtcStation.Tower
            : AtcStation.Ground;

    private static FlightPhase Phase(AtcIntent intent) => intent switch
    {
        AtcIntent.RequestPushback or AtcIntent.RequestTaxi => FlightPhase.Parked,
        AtcIntent.RequestTakeoff => FlightPhase.Taxi,
        AtcIntent.RequestLanding => FlightPhase.Approach,
        _ => FlightPhase.Parked
    };

    private static AtcPhraseologyScenario Scenario(AtcIntent intent) => intent switch
    {
        AtcIntent.RequestPushback => AtcPhraseologyScenario.PushbackInstruction,
        AtcIntent.RequestTaxi => AtcPhraseologyScenario.TaxiInstruction,
        AtcIntent.RequestTakeoff => AtcPhraseologyScenario.TakeoffInstruction,
        AtcIntent.RequestLanding => AtcPhraseologyScenario.LandingInstruction,
        _ => AtcPhraseologyScenario.Unknown
    };

    private static AtcPhraseologyApprovalRequest ValidRequest(AtcIntent intent)
    {
        var proposal = Proposal(intent);
        var context = new OperationalClearanceContext(proposal.SessionId,
            proposal.Callsign, proposal.AirportId, proposal.RequestedByStation, Phase(intent));
        var observed = Now.AddMilliseconds(-100);
        var evidence = new OperationalClearanceEvidenceSnapshot
        {
            SessionId = context.SessionId,
            Callsign = context.Callsign,
            AirportId = context.AirportId,
            ObservedAtUtc = observed,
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
            Provenance = TestClearanceEvidence.Trusted(observed)
        };
        var review = new ClearanceValidationResult(
            ClearanceValidationStatus.ValidatedForControllerReview,
            Array.Empty<ClearanceValidationFailure>(),
            evidence.SnapshotId)
        {
            EvidenceSnapshot = evidence
        };
        var scenario = Scenario(intent);
        var clearance = new AtcPhraseologyClearanceContext
        {
            Status = ClearanceValidationStatus.ValidatedForControllerReview,
            Scenario = scenario,
            GroundRouteId = proposal.GroundRouteId,
            Stand = intent == AtcIntent.RequestPushback ? "A01" : null,
            TaxiRoute = intent == AtcIntent.RequestTaxi ? "A1" : null,
            HoldShortPoint = intent == AtcIntent.RequestTaxi ? "A1" : null,
            Runway = proposal.Runway,
            WindDirectionDegrees = intent is AtcIntent.RequestTakeoff or AtcIntent.RequestLanding ? 360 : null,
            WindSpeedKnots = intent is AtcIntent.RequestTakeoff or AtcIntent.RequestLanding ? 5 : null,
            ValidationFailures = Array.Empty<ClearanceValidationFailure>()
        };
        var phraseology = new AtcPhraseologyTemplateRequest
        {
            Request = new AtcRequest
            {
                Callsign = proposal.Callsign,
                Station = context.ActiveStation,
                Intent = intent,
                Confidence = 1
            },
            Scenario = scenario,
            ClearanceContext = clearance
        };
        return new AtcPhraseologyApprovalRequest(proposal, context, review, phraseology, null, Now);
    }

    private static AtcPhraseologyApprovalRequest WithEvidence(
        AtcPhraseologyApprovalRequest request,
        OperationalClearanceEvidenceSnapshot evidence) =>
        request with
        {
            Review = new ClearanceValidationResult(
                ClearanceValidationStatus.ValidatedForControllerReview,
                Array.Empty<ClearanceValidationFailure>(),
                evidence.SnapshotId)
            {
                EvidenceSnapshot = evidence
            }
        };

    private static AtcPhraseologyApprovalRequest WithContext(
        AtcPhraseologyApprovalRequest request,
        Func<AtcPhraseologyClearanceContext, AtcPhraseologyClearanceContext> change) =>
        request with
        {
            Phraseology = request.Phraseology with
            {
                ClearanceContext = change(request.Phraseology.ClearanceContext!)
            }
        };

    private static AtcPhraseologyApprovalRequest WithAirport(
        AtcPhraseologyApprovalRequest request,
        string airportId)
    {
        var proposal = request.Proposal with { AirportId = airportId };
        var context = request.SessionContext with { AirportId = airportId };
        var evidence = request.Review.EvidenceSnapshot! with { AirportId = airportId };
        var review = new ClearanceValidationResult(
            ClearanceValidationStatus.ValidatedForControllerReview,
            Array.Empty<ClearanceValidationFailure>(),
            evidence.SnapshotId)
        {
            EvidenceSnapshot = evidence
        };
        return request with
        {
            Proposal = proposal,
            SessionContext = context,
            Review = review
        };
    }

    private static RealAtcRouteResolution LoadRoute()
    {
        var data = Path.Combine(
            Path.GetDirectoryName(typeof(DeterministicAtcPhraseologyClearanceAuthorityTests).Assembly.Location)!,
            "data");
        var airspace = RealAtcAirspaceJson.Deserialize(
            File.ReadAllText(Path.Combine(data, "real-atc-airspace.json")));
        var frequency = FrequencyPlanJson.Deserialize(
            File.ReadAllText(Path.Combine(data, "frequency-plan.json")));
        var resolution = RealAtcRouteResolver.Resolve(
            airspace, "CN-APT-0017", "CN-APT-0074", frequency);
        Assert.AreEqual(RealAtcRouteStatus.Available, resolution.Status);
        return resolution;
    }

    private static RealAtcRouteResolution forgedResolution(RealAtcRouteResolution resolution) =>
        new(RealAtcRouteStatus.Available, resolution.RouteId,
            resolution.OriginAirportId, resolution.DestinationAirportId,
            resolution.Segments, resolution.Issues);

    private static async Task AssertApprovedThroughSession(
        AtcIntent intent,
        AtcPhraseologyScenario expectedScenario)
    {
        var counting = new CountingAuthority(new DeterministicAtcPhraseologyClearanceAuthority());
        var session = CreateSession(intent, counting, out var proposal, out var phraseology);

        var first = await session.GenerateApprovedPhraseologyAsync(phraseology, proposal, proposal.AirportId);

        Assert.AreEqual(AtcPhraseologyStatus.Ready, first.Status);
        Assert.AreEqual(expectedScenario, first.Scenario);
        Assert.IsTrue(first.SafetyNote.IsClearanceAuthorized);
        Assert.IsNotNull(first.ClearanceApprovalId);
        Assert.AreEqual(proposal.ProposalId, first.ClearanceProposalId);
        Assert.IsNotNull(first.ClearanceEvidenceSnapshotId);
        var callsAfterFirst = counting.Calls;

        var replay = await session.GenerateApprovedPhraseologyAsync(phraseology, proposal, proposal.AirportId);

        Assert.IsFalse(replay.SafetyNote.IsClearanceAuthorized);
        Assert.AreEqual(callsAfterFirst, counting.Calls);
        Assert.AreEqual(1, counting.LastRequestCountFor(proposal.ProposalId));
    }

    private static AtcSession CreateSession(
        AtcIntent intent,
        IAtcPhraseologyClearanceAuthority? authority,
        out OperationalClearanceProposal proposal,
        out AtcPhraseologyTemplateRequest phraseology)
    {
        var gate = new OperationalClearanceGate(new FreshEvidenceProvider());
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = "CCA1234" },
            operationalClearanceGate: gate,
            phraseologyClearanceAuthority: authority);
        session.SetActiveStation(Station(intent));
        var transitions = intent switch
        {
            AtcIntent.RequestPushback or AtcIntent.RequestTaxi =>
                new[] { FlightPhase.Parked },
            AtcIntent.RequestTakeoff =>
                new[] { FlightPhase.Parked, FlightPhase.Taxi },
            AtcIntent.RequestLanding =>
                new[]
                {
                    FlightPhase.Parked, FlightPhase.Taxi, FlightPhase.Takeoff,
                    FlightPhase.Climb, FlightPhase.Cruise, FlightPhase.Descent, FlightPhase.Approach
                },
            _ => Array.Empty<FlightPhase>()
        };
        var current = FlightPhase.Unknown;
        foreach (var next in transitions)
        {
            var transition = session.TryTransitionFlightPhase(current, next);
            Assert.IsTrue(transition.IsAccepted, transition.Message);
            current = next;
        }

        proposal = Proposal(intent);
        proposal = proposal with
        {
            SessionId = session.SessionId,
            RequestedByStation = session.ActiveStation,
            AirportId = "CN-APT-0017"
        };
        var scenario = Scenario(intent);
        var context = new AtcPhraseologyClearanceContext
        {
            Status = ClearanceValidationStatus.ValidatedForControllerReview,
            Scenario = scenario,
            GroundRouteId = proposal.GroundRouteId,
            Stand = intent == AtcIntent.RequestPushback ? "A01" : null,
            TaxiRoute = intent == AtcIntent.RequestTaxi ? "A1" : null,
            HoldShortPoint = intent == AtcIntent.RequestTaxi ? "A1" : null,
            Runway = proposal.Runway,
            WindDirectionDegrees = intent is AtcIntent.RequestTakeoff or AtcIntent.RequestLanding ? 360 : null,
            WindSpeedKnots = intent is AtcIntent.RequestTakeoff or AtcIntent.RequestLanding ? 5 : null,
            ValidationFailures = Array.Empty<ClearanceValidationFailure>()
        };
        phraseology = new AtcPhraseologyTemplateRequest
        {
            Request = new AtcRequest
            {
                Callsign = "CCA1234",
                Station = session.ActiveStation,
                Intent = intent,
                Confidence = 1
            },
            Scenario = scenario,
            ClearanceContext = context
        };
        return session;
    }

    private sealed class FreshEvidenceProvider : IOperationalClearanceEvidenceProvider
    {
        public Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(
            OperationalClearanceProposal proposal,
            OperationalClearanceContext context,
            CancellationToken cancellationToken = default)
        {
            var observed = DateTimeOffset.UtcNow.AddMilliseconds(-100);
            return Task.FromResult<OperationalClearanceEvidenceSnapshot?>(
                new OperationalClearanceEvidenceSnapshot
                {
                    SessionId = context.SessionId,
                    Callsign = context.Callsign,
                    AirportId = context.AirportId,
                    ObservedAtUtc = observed,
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
                    Provenance = TestClearanceEvidence.Trusted(observed)
                });
        }
    }

    private sealed class CountingAuthority(IAtcPhraseologyClearanceAuthority inner)
        : IAtcPhraseologyClearanceAuthority
    {
        private int _lastProposalCount;
        private string? _lastProposalId;

        public int Calls { get; private set; }

        public int LastRequestCountFor(string proposalId) =>
            string.Equals(_lastProposalId, proposalId, StringComparison.Ordinal) ? _lastProposalCount : 0;

        public AtcPhraseologyApprovalDecision? ConsumeApproval(AtcPhraseologyApprovalRequest request)
        {
            Calls++;
            _lastProposalId = request.Proposal.ProposalId;
            _lastProposalCount++;
            return inner.ConsumeApproval(request);
        }
    }
}
