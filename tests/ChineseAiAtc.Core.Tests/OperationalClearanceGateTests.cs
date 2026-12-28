using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class OperationalClearanceGateTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    private static OperationalClearanceContext CreateContext(AtcIntent intent)
    {
        var (station, phase) = intent switch
        {
            AtcIntent.RequestPushback => (AtcStation.Ground, FlightPhase.Parked),
            AtcIntent.RequestTaxi => (AtcStation.Ground, FlightPhase.Parked),
            AtcIntent.RequestTakeoff => (AtcStation.Tower, FlightPhase.Taxi),
            AtcIntent.RequestLanding => (AtcStation.Tower, FlightPhase.Approach),
            _ => (AtcStation.Unknown, FlightPhase.Unknown)
        };

        return new OperationalClearanceContext(
            Guid.NewGuid().ToString("N"),
            "CCA1234",
            "ZSSS",
            station,
            phase);
    }

    private static OperationalClearanceProposal CreateProposal(
        AtcIntent intent,
        OperationalClearanceContext context) =>
        new()
        {
            SessionId = context.SessionId,
            Callsign = context.Callsign,
            AirportId = context.AirportId,
            Intent = intent,
            RequestedByStation = context.ActiveStation,
            Runway = intent is AtcIntent.RequestTakeoff or AtcIntent.RequestLanding ? "36" : null,
            GroundRouteId = intent is AtcIntent.RequestPushback or AtcIntent.RequestTaxi ? "ROUTE-01" : null
        };

    private static OperationalClearanceEvidenceSnapshot CreateEvidence(
        OperationalClearanceProposal proposal,
        OperationalClearanceContext context,
        DateTimeOffset? observedAt = null) =>
        new()
        {
            SessionId = context.SessionId,
            Callsign = context.Callsign,
            AirportId = context.AirportId,
            ObservedAtUtc = observedAt ?? Now,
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
            Provenance = TestClearanceEvidence.Trusted(observedAt ?? Now)
        };

    [DataTestMethod]
    [DataRow(AtcIntent.RequestPushback)]
    [DataRow(AtcIntent.RequestTaxi)]
    [DataRow(AtcIntent.RequestTakeoff)]
    [DataRow(AtcIntent.RequestLanding)]
    public async Task ValidateAsync_ValidEvidenceOnlyAllowsControllerReview(AtcIntent intent)
    {
        var context = CreateContext(intent);
        var proposal = CreateProposal(intent, context);
        var provider = new TestEvidenceProvider(CreateEvidence(proposal, context));
        var gate = new OperationalClearanceGate(provider);

        var result = await gate.ValidateAsync(proposal, context, Now);

        Assert.AreEqual(ClearanceValidationStatus.ValidatedForControllerReview, result.Status);
        Assert.IsTrue(result.CanPresentForControllerReview);
        Assert.AreEqual(0, result.Failures.Count);
        Assert.IsNotNull(result.EvidenceSnapshotId);
        Assert.AreEqual(1, provider.CallCount);
    }

    [TestMethod]
    public async Task ValidateAsync_MissingEvidenceProviderFailsClosed()
    {
        var context = CreateContext(AtcIntent.RequestTakeoff);
        var proposal = CreateProposal(AtcIntent.RequestTakeoff, context);
        var gate = new OperationalClearanceGate(null);

        var result = await gate.ValidateAsync(proposal, context, Now);

        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Status);
        CollectionAssert.Contains(
            result.Failures.ToArray(),
            ClearanceValidationFailure.EvidenceProviderUnavailable);
    }

    [TestMethod]
    public async Task ValidateAsync_ProviderFailureFailsClosedWithoutThrowingIntoAtcSession()
    {
        var context = CreateContext(AtcIntent.RequestTakeoff);
        var proposal = CreateProposal(AtcIntent.RequestTakeoff, context);
        var provider = new TestEvidenceProvider(null) { Failure = new IOException("offline") };
        var gate = new OperationalClearanceGate(provider);

        var result = await gate.ValidateAsync(proposal, context, Now);

        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Status);
        CollectionAssert.Contains(
            result.Failures.ToArray(),
            ClearanceValidationFailure.EvidenceProviderFailure);
    }

    [TestMethod]
    public async Task ValidateAsync_StaleOrFutureEvidenceFailsClosed()
    {
        var context = CreateContext(AtcIntent.RequestLanding);
        var proposal = CreateProposal(AtcIntent.RequestLanding, context);
        var stale = new TestEvidenceProvider(CreateEvidence(proposal, context, Now.AddSeconds(-6)));
        var future = new TestEvidenceProvider(CreateEvidence(proposal, context, Now.AddSeconds(1)));

        var staleResult = await new OperationalClearanceGate(stale).ValidateAsync(proposal, context, Now);
        var futureResult = await new OperationalClearanceGate(future).ValidateAsync(proposal, context, Now);

        CollectionAssert.Contains(staleResult.Failures.ToArray(), ClearanceValidationFailure.StaleEvidence);
        CollectionAssert.Contains(futureResult.Failures.ToArray(), ClearanceValidationFailure.StaleEvidence);
        Assert.IsFalse(staleResult.CanPresentForControllerReview);
        Assert.IsFalse(futureResult.CanPresentForControllerReview);
    }

    [TestMethod]
    public async Task ValidateAsync_EvidenceMustStillBeFreshWhenProviderReturns()
    {
        var context = CreateContext(AtcIntent.RequestTakeoff);
        var proposal = CreateProposal(AtcIntent.RequestTakeoff, context);
        var evidence = CreateEvidence(proposal, context, Now.AddSeconds(-4));
        var provider = new DelayedEvidenceProvider(evidence, TimeSpan.FromSeconds(1.2));
        var gate = new OperationalClearanceGate(provider);

        var result = await gate.ValidateAsync(proposal, context, Now);

        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.StaleEvidence);
        Assert.IsFalse(result.CanPresentForControllerReview);
    }

    [TestMethod]
    public async Task ValidateAsync_CallsignMismatchFailsBeforeEvidenceLookup()
    {
        var context = CreateContext(AtcIntent.RequestTakeoff);
        var proposal = CreateProposal(AtcIntent.RequestTakeoff, context) with
        {
            Callsign = "CCA9999"
        };
        var provider = new TestEvidenceProvider(null);
        var gate = new OperationalClearanceGate(provider);

        var result = await gate.ValidateAsync(proposal, context, Now);

        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Status);
        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.ContextMismatch);
        Assert.AreEqual(0, provider.CallCount);
    }

    [TestMethod]
    public async Task ValidateAsync_WrongControllerStationAndFlightPhaseFailBeforeEvidenceLookup()
    {
        var validContext = CreateContext(AtcIntent.RequestTakeoff);
        var wrongStation = validContext with { ActiveStation = AtcStation.Ground };
        var wrongPhase = validContext with { CurrentFlightPhase = FlightPhase.Approach };
        var stationProvider = new TestEvidenceProvider(null);
        var phaseProvider = new TestEvidenceProvider(null);

        var stationResult = await new OperationalClearanceGate(stationProvider).ValidateAsync(
            CreateProposal(AtcIntent.RequestTakeoff, wrongStation),
            wrongStation,
            Now);
        var phaseResult = await new OperationalClearanceGate(phaseProvider).ValidateAsync(
            CreateProposal(AtcIntent.RequestTakeoff, wrongPhase),
            wrongPhase,
            Now);

        CollectionAssert.Contains(stationResult.Failures.ToArray(), ClearanceValidationFailure.StationNotAllowed);
        CollectionAssert.Contains(phaseResult.Failures.ToArray(), ClearanceValidationFailure.FlightPhaseNotAllowed);
        Assert.AreEqual(0, stationProvider.CallCount);
        Assert.AreEqual(0, phaseProvider.CallCount);
    }

    [TestMethod]
    public async Task ValidateAsync_AirportOrSessionMismatchFailsBeforeEvidenceLookup()
    {
        var context = CreateContext(AtcIntent.RequestLanding);
        var airportMismatch = CreateProposal(AtcIntent.RequestLanding, context) with
        {
            AirportId = "ZSPD"
        };
        var sessionMismatch = CreateProposal(AtcIntent.RequestLanding, context) with
        {
            SessionId = Guid.NewGuid().ToString("N")
        };
        var airportProvider = new TestEvidenceProvider(null);
        var sessionProvider = new TestEvidenceProvider(null);

        var airportResult = await new OperationalClearanceGate(airportProvider).ValidateAsync(
            airportMismatch, context, Now);
        var sessionResult = await new OperationalClearanceGate(sessionProvider).ValidateAsync(
            sessionMismatch, context, Now);

        CollectionAssert.Contains(airportResult.Failures.ToArray(), ClearanceValidationFailure.ContextMismatch);
        CollectionAssert.Contains(sessionResult.Failures.ToArray(), ClearanceValidationFailure.ContextMismatch);
        Assert.AreEqual(0, airportProvider.CallCount);
        Assert.AreEqual(0, sessionProvider.CallCount);
    }

    [TestMethod]
    public async Task ValidateAsync_TakeoffRejectsOccupiedRunwayUnsafeWeatherAndTrafficConflict()
    {
        var context = CreateContext(AtcIntent.RequestTakeoff);
        var proposal = CreateProposal(AtcIntent.RequestTakeoff, context);
        var evidence = CreateEvidence(proposal, context) with
        {
            RunwayOccupancy = RunwayOccupancyStatus.Occupied,
            WeatherStatus = WeatherOperationalStatus.OutsideLimits,
            TrafficStatus = TrafficSeparationStatus.Conflict
        };
        var gate = new OperationalClearanceGate(new TestEvidenceProvider(evidence));

        var result = await gate.ValidateAsync(proposal, context, Now);

        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.RunwayNotClear);
        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.WeatherNotWithinLimits);
        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.TrafficSeparationNotConfirmed);
        Assert.IsFalse(result.CanPresentForControllerReview);
    }

    [TestMethod]
    public async Task ValidateAsync_TaxiRejectsBlockedRouteAndUnauthorizedRunwayCrossing()
    {
        var context = CreateContext(AtcIntent.RequestTaxi);
        var proposal = CreateProposal(AtcIntent.RequestTaxi, context);
        var evidence = CreateEvidence(proposal, context) with
        {
            GroundRouteStatus = GroundRouteValidationStatus.Blocked,
            RunwayCrossingStatus = RunwayCrossingAuthorizationStatus.Unauthorized
        };
        var gate = new OperationalClearanceGate(new TestEvidenceProvider(evidence));

        var result = await gate.ValidateAsync(proposal, context, Now);

        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.GroundRouteNotValidated);
        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.RunwayCrossingNotAuthorized);
    }

    [TestMethod]
    public async Task ValidateAsync_PushbackRequiresClearStandAndValidatedRoute()
    {
        var context = CreateContext(AtcIntent.RequestPushback);
        var proposal = CreateProposal(AtcIntent.RequestPushback, context);
        var evidence = CreateEvidence(proposal, context) with
        {
            StandAreaStatus = GroundAreaSafetyStatus.Occupied,
            GroundRouteStatus = GroundRouteValidationStatus.Unknown
        };
        var gate = new OperationalClearanceGate(new TestEvidenceProvider(evidence));

        var result = await gate.ValidateAsync(proposal, context, Now);

        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.StandAreaNotClear);
        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.GroundRouteNotValidated);
    }

    [TestMethod]
    public async Task ValidateAsync_RejectsUnverifiedRadioAndMismatchedRunway()
    {
        var context = CreateContext(AtcIntent.RequestLanding);
        var proposal = CreateProposal(AtcIntent.RequestLanding, context);
        var evidence = CreateEvidence(proposal, context) with
        {
            ActiveRadioVerified = false,
            Runway = "18"
        };
        var gate = new OperationalClearanceGate(new TestEvidenceProvider(evidence));

        var result = await gate.ValidateAsync(proposal, context, Now);

        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.RadioNotVerified);
        CollectionAssert.Contains(result.Failures.ToArray(), ClearanceValidationFailure.RunwayMismatch);
    }

    [TestMethod]
    public async Task ValidateAsync_UnsupportedIntentAndInvalidRunwayAreRejected()
    {
        var context = CreateContext(AtcIntent.RequestTakeoff);
        var proposal = CreateProposal(AtcIntent.RequestTakeoff, context) with { Runway = "37" };
        var provider = new TestEvidenceProvider(null);
        var gate = new OperationalClearanceGate(provider);

        var invalidRunway = await gate.ValidateAsync(proposal, context, Now);
        var unsupported = await gate.ValidateAsync(
            proposal with { Intent = AtcIntent.ReportAltitude },
            context,
            Now);

        CollectionAssert.Contains(invalidRunway.Failures.ToArray(), ClearanceValidationFailure.InvalidProposal);
        CollectionAssert.Contains(unsupported.Failures.ToArray(), ClearanceValidationFailure.UnsupportedIntent);
        Assert.AreEqual(0, provider.CallCount);
    }

    [TestMethod]
    public async Task ResponseEngine_NeverTurnsTakeoffOrLandingRequestsIntoOperationalClearances()
    {
        var engine = new AtcResponseEngine();
        var takeoff = engine.Generate(new AtcRequest
        {
            Callsign = "CCA1234",
            Station = AtcStation.Tower,
            Intent = AtcIntent.RequestTakeoff
        });
        var landing = engine.Generate(new AtcRequest
        {
            Callsign = "CCA1234",
            Station = AtcStation.Tower,
            Intent = AtcIntent.RequestLanding
        });

        Assert.IsTrue(takeoff.RequiresOperationalValidation);
        Assert.IsTrue(landing.RequiresOperationalValidation);
        StringAssert.Contains(takeoff.Text, "这不是起飞许可");
        StringAssert.Contains(landing.Text, "这不是着陆许可");
    }

    private sealed class DelayedEvidenceProvider(
        OperationalClearanceEvidenceSnapshot snapshot,
        TimeSpan delay)
        : IOperationalClearanceEvidenceProvider
    {
        public async Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(
            OperationalClearanceProposal proposal,
            OperationalClearanceContext context,
            CancellationToken cancellationToken = default)
        {
            await Task.Delay(delay, cancellationToken);
            return snapshot;
        }
    }

    private sealed class TestEvidenceProvider(OperationalClearanceEvidenceSnapshot? snapshot)
        : IOperationalClearanceEvidenceProvider
    {
        public Exception? Failure { get; init; }
        public int CallCount { get; private set; }

        public Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(
            OperationalClearanceProposal proposal,
            OperationalClearanceContext context,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            if (Failure is not null)
                throw Failure;
            return Task.FromResult(snapshot);
        }
    }
}

[TestClass]
public sealed class OperationalClearanceProvenanceGateTests
{
    private sealed class Provider(OperationalClearanceEvidenceSnapshot? snapshot)
        : IOperationalClearanceEvidenceProvider
    {
        public Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(
            OperationalClearanceProposal proposal, OperationalClearanceContext context,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(snapshot);
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    private static (OperationalClearanceProposal Proposal, OperationalClearanceContext Context)
        Create(AtcIntent intent = AtcIntent.RequestTakeoff)
    {
        var context = new OperationalClearanceContext(
            Guid.NewGuid().ToString("N"), "CCA1234", "ZSSS",
            AtcStation.Tower, FlightPhase.Taxi);
        var proposal = new OperationalClearanceProposal
        {
            SessionId = context.SessionId,
            Callsign = context.Callsign,
            AirportId = context.AirportId,
            Intent = intent,
            RequestedByStation = context.ActiveStation,
            Runway = "36"
        };
        return (proposal, context);
    }

    private static OperationalClearanceEvidenceSnapshot Evidence(
        OperationalClearanceProposal proposal,
        OperationalClearanceContext context,
        IReadOnlyDictionary<OperationalEvidenceField, OperationalEvidenceProvenance> provenance) =>
        new()
        {
            SessionId = context.SessionId,
            Callsign = context.Callsign,
            AirportId = context.AirportId,
            ObservedAtUtc = Now,
            ActiveStation = context.ActiveStation,
            CurrentFlightPhase = context.CurrentFlightPhase,
            ActiveRadioVerified = true,
            Runway = proposal.Runway,
            StandAreaStatus = GroundAreaSafetyStatus.Clear,
            GroundRouteStatus = GroundRouteValidationStatus.Validated,
            RunwayCrossingStatus = RunwayCrossingAuthorizationStatus.NotRequired,
            RunwayOccupancy = RunwayOccupancyStatus.Clear,
            WeatherStatus = WeatherOperationalStatus.WithinLimits,
            TrafficStatus = TrafficSeparationStatus.Satisfied,
            Provenance = provenance
        };

    [TestMethod]
    public async Task MissingProvenanceIsNotTrusted()
    {
        var (proposal, context) = Create();
        var evidence = Evidence(proposal, context,
            new Dictionary<OperationalEvidenceField, OperationalEvidenceProvenance>());
        var gate = new OperationalClearanceGate(new Provider(evidence));

        var result = await gate.ValidateAsync(proposal, context, Now);

        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Status);
        Assert.IsFalse(result.CanPresentForControllerReview);
        CollectionAssert.Contains(result.Failures.ToList(), ClearanceValidationFailure.EvidenceNotTrusted);
    }

    [TestMethod]
    public async Task UntrustedFieldProvenanceIsRejected()
    {
        var (proposal, context) = Create();
        var provenance = TestClearanceEvidence.Trusted(Now)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        provenance[OperationalEvidenceField.WeatherStatus] = new OperationalEvidenceProvenance(
            "untrusted-weather", Now, OperationalEvidenceTrust.Untrusted, "not verified");
        var evidence = Evidence(proposal, context, provenance);
        var gate = new OperationalClearanceGate(new Provider(evidence));

        var result = await gate.ValidateAsync(proposal, context, Now);

        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Status);
        CollectionAssert.Contains(result.Failures.ToList(), ClearanceValidationFailure.EvidenceNotTrusted);
    }

    [TestMethod]
    public async Task WeatherProvenanceUsesWeatherAgeLimit()
    {
        var (proposal, context) = Create();
        var fresh = TestClearanceEvidence.Trusted(Now)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        fresh[OperationalEvidenceField.WeatherStatus] = new OperationalEvidenceProvenance(
            "metar", Now.AddMinutes(-15), OperationalEvidenceTrust.Trusted, null);
        var freshResult = await new OperationalClearanceGate(new Provider(Evidence(proposal, context, fresh)))
            .ValidateAsync(proposal, context, Now);
        Assert.AreEqual(ClearanceValidationStatus.ValidatedForControllerReview, freshResult.Status);

        var stale = TestClearanceEvidence.Trusted(Now)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        stale[OperationalEvidenceField.WeatherStatus] = new OperationalEvidenceProvenance(
            "metar", Now.AddMinutes(-91), OperationalEvidenceTrust.Trusted, null);
        var staleResult = await new OperationalClearanceGate(new Provider(Evidence(proposal, context, stale)))
            .ValidateAsync(proposal, context, Now);
        Assert.AreEqual(ClearanceValidationStatus.Rejected, staleResult.Status);
        CollectionAssert.Contains(staleResult.Failures.ToList(), ClearanceValidationFailure.StaleEvidence);
    }

    [TestMethod]
    public async Task StaleFieldProvenanceIsRejected()
    {
        var (proposal, context) = Create();
        var provenance = TestClearanceEvidence.Trusted(Now)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        provenance[OperationalEvidenceField.ActiveRadio] = new OperationalEvidenceProvenance(
            "bridge-radio", Now.AddSeconds(-30), OperationalEvidenceTrust.Trusted, null);
        var evidence = Evidence(proposal, context, provenance);
        var gate = new OperationalClearanceGate(new Provider(evidence));

        var result = await gate.ValidateAsync(proposal, context, Now);

        Assert.AreEqual(ClearanceValidationStatus.Rejected, result.Status);
        CollectionAssert.Contains(result.Failures.ToList(), ClearanceValidationFailure.StaleEvidence);
    }
}
