using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class OfflineOperationalClearanceEvidenceProviderTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
    private static readonly string SessionId = Guid.NewGuid().ToString("N");

    private static OperationalClearanceProposal Proposal() => new()
    {
        SessionId = SessionId,
        Callsign = "CCA1234",
        AirportId = "ZBAA",
        Intent = AtcIntent.RequestTakeoff,
        RequestedByStation = AtcStation.Tower,
        Runway = "36L"
    };

    private static OperationalClearanceContext Context() => new(
        SessionId, "CCA1234", "ZBAA", AtcStation.Tower, FlightPhase.Taxi);

    private static TrafficSeparationAssessment Traffic(
        TrafficProjectionStatus status,
        TrafficSeparationEvaluationReason reason =
            TrafficSeparationEvaluationReason.NoConflictWithinConfiguredModel,
        int conflicts = 0) => new(
        status, reason, 0, 50_000, 3,
        Enumerable.Range(0, conflicts)
            .Select(_ => new TrafficConflictPair("A", "B", false, 100, 100, 1, 1))
            .ToArray());

    private static RunwayOccupancyAssessment Runway(
        RunwayObservationStatus status,
        string airport = "ZBAA",
        string requested = "36L",
        int contacts = 0) => new(
        status,
        RunwayOccupancyEvaluationReason.NoSurfaceOrLowAircraftDetectedWithinObservedSet,
        "record-1", airport, requested, "36L/18R", 0, 3, 100, 50_000, 0,
        Enumerable.Range(0, contacts)
            .Select(index => new RunwayAircraftContact(
                $"aircraft-{index}", false, true, 0, 0, 0))
            .ToArray());

    private static MetarObservation Metar(
        string station = "ZBAA", double visibilityMeters = 8000,
        double windKnots = 5, double? gustKnots = null, bool cavok = false) =>
        MetarReportParser.Parse(
            $"METAR {station} 231200Z 180{windKnots:00}"
            + (gustKnots is { } gust ? $"G{gust:00}" : "")
            + $"KT {(cavok ? "CAVOK" : $"{visibilityMeters:0000}")} "
            + "FEW040 10/02 Q1013").Observation!;

    private static OfflineEvidencePolicy TrustedPolicy() => new()
    {
        TrustTrafficProjection = true,
        TrustRunwayObservation = true,
        TrustMetarWeather = true,
        MinimumVisibilityMeters = 550,
        MaximumWindSpeedKnots = 30,
        MaximumGustKnots = 40
    };

    private static OfflineEvidenceInputs FullInputs() => new()
    {
        Traffic = Traffic(TrafficProjectionStatus.NoConflictWithinProjection),
        Runway = Runway(
            RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet),
        Metar = Metar(),
        MetarObservedAtUtc = Now.AddMinutes(-10),
        ActiveRadioVerified = true
    };

    private static async Task<OperationalClearanceEvidenceSnapshot?> Get(
        OfflineEvidenceInputs? inputs,
        OfflineEvidencePolicy? policy = null) =>
        await new OfflineOperationalClearanceEvidenceProvider(
            () => inputs, policy ?? TrustedPolicy(), () => Now)
            .GetEvidenceAsync(Proposal(), Context());

    [TestMethod]
    public async Task FullTrustedInputs_AssemblePositiveEvidence_AndGateValidates()
    {
        var provider = new OfflineOperationalClearanceEvidenceProvider(
            FullInputs, TrustedPolicy(), () => Now);
        var evidence = await provider.GetEvidenceAsync(Proposal(), Context());

        Assert.IsNotNull(evidence);
        Assert.AreEqual(TrafficSeparationStatus.Satisfied, evidence.TrafficStatus);
        Assert.AreEqual(RunwayOccupancyStatus.Clear, evidence.RunwayOccupancy);
        Assert.AreEqual(WeatherOperationalStatus.WithinLimits, evidence.WeatherStatus);
        Assert.AreEqual("36L", evidence.Runway);
        Assert.AreEqual(Now, evidence.ObservedAtUtc);

        var gate = new OperationalClearanceGate(provider);
        var result = await gate.ValidateAsync(Proposal(), Context(), Now);
        Assert.IsTrue(result.CanPresentForControllerReview);
    }

    [TestMethod]
    public async Task DefaultPolicy_TrustsNothing_PositiveStatesStayUnknown()
    {
        var evidence = await Get(FullInputs(), new OfflineEvidencePolicy());

        Assert.IsNotNull(evidence);
        Assert.AreEqual(TrafficSeparationStatus.Unknown, evidence.TrafficStatus);
        Assert.AreEqual(RunwayOccupancyStatus.Unknown, evidence.RunwayOccupancy);
        Assert.AreEqual(WeatherOperationalStatus.Unknown, evidence.WeatherStatus);
    }

    [TestMethod]
    public async Task MissingInputs_StayUnknown_AndNullSupplierReturnsNull()
    {
        var evidence = await Get(new OfflineEvidenceInputs());
        Assert.IsNotNull(evidence);
        Assert.AreEqual(TrafficSeparationStatus.Unknown, evidence.TrafficStatus);
        Assert.AreEqual(RunwayOccupancyStatus.Unknown, evidence.RunwayOccupancy);
        Assert.AreEqual(WeatherOperationalStatus.Unknown, evidence.WeatherStatus);
        Assert.IsFalse(evidence.ActiveRadioVerified);
        Assert.AreEqual(GroundAreaSafetyStatus.Unknown, evidence.StandAreaStatus);

        Assert.IsNull(await Get(null));
        var throwing = new OfflineOperationalClearanceEvidenceProvider(
            () => throw new InvalidOperationException("offline"),
            TrustedPolicy(), () => Now);
        Assert.IsNull(await throwing.GetEvidenceAsync(Proposal(), Context()));
    }

    [TestMethod]
    public async Task TrafficConflict_MapsToConflict_EvenWithoutTrust()
    {
        var conflict = FullInputs() with
        {
            Traffic = Traffic(
                TrafficProjectionStatus.ConflictPredicted,
                TrafficSeparationEvaluationReason.ConflictDetected, conflicts: 1)
        };
        var evidence = await Get(conflict, new OfflineEvidencePolicy());
        Assert.AreEqual(TrafficSeparationStatus.Conflict, evidence!.TrafficStatus);

        var stale = FullInputs() with
        {
            Traffic = Traffic(
                TrafficProjectionStatus.Unknown,
                TrafficSeparationEvaluationReason.TrafficSnapshotStale)
        };
        Assert.AreEqual(
            TrafficSeparationStatus.Unknown,
            (await Get(stale))!.TrafficStatus);
    }

    [TestMethod]
    public async Task RunwayOccupied_MapsOccupied_MismatchStaysUnknown()
    {
        var occupied = FullInputs() with
        {
            Runway = Runway(RunwayObservationStatus.AircraftOnRunway, contacts: 1)
        };
        Assert.AreEqual(
            RunwayOccupancyStatus.Occupied, (await Get(occupied))!.RunwayOccupancy);

        var wrongRunway = FullInputs() with
        {
            Runway = Runway(
                RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet,
                requested: "18R")
        };
        Assert.AreEqual(
            RunwayOccupancyStatus.Unknown,
            (await Get(wrongRunway))!.RunwayOccupancy);

        var wrongAirport = FullInputs() with
        {
            Runway = Runway(
                RunwayObservationStatus.NoSurfaceOrLowAircraftDetectedWithinObservedSet,
                airport: "ZSPD")
        };
        Assert.AreEqual(
            RunwayOccupancyStatus.Unknown,
            (await Get(wrongAirport))!.RunwayOccupancy);
    }

    [TestMethod]
    public async Task Weather_StaleOutsideLimitsOrAmbientOnly_NeverWithinLimits()
    {
        var stale = FullInputs() with { MetarObservedAtUtc = Now.AddHours(-3) };
        Assert.AreEqual(
            WeatherOperationalStatus.Unknown, (await Get(stale))!.WeatherStatus);

        var lowVisibility = FullInputs() with
        {
            Metar = Metar(visibilityMeters: 200)
        };
        Assert.AreEqual(
            WeatherOperationalStatus.OutsideLimits,
            (await Get(lowVisibility))!.WeatherStatus);

        var gusty = FullInputs() with { Metar = Metar(windKnots: 20, gustKnots: 45) };
        Assert.AreEqual(
            WeatherOperationalStatus.OutsideLimits,
            (await Get(gusty))!.WeatherStatus);

        var ambientOnly = new OfflineEvidenceInputs
        {
            AmbientWeather = new AirportAmbientWeatherAssessment(
                AirportAmbientWeatherStatus.LocalAmbientSampleAvailable,
                AirportAmbientWeatherReason.LocalAmbientSampleAvailable,
                "record-1", "ZBAA", 10, 100, 1, null)
        };
        Assert.AreEqual(
            WeatherOperationalStatus.Unknown,
            (await Get(ambientOnly))!.WeatherStatus);

        var wrongStation = FullInputs() with { Metar = Metar(station: "ZSPD") };
        Assert.AreEqual(
            WeatherOperationalStatus.Unknown,
            (await Get(wrongStation))!.WeatherStatus);
    }

    [TestMethod]
    public async Task GroundAndRadioStates_PassThroughOnlyWhenSupplied()
    {
        var supplied = new OfflineEvidenceInputs
        {
            ActiveRadioVerified = true,
            StandAreaStatus = GroundAreaSafetyStatus.Clear,
            GroundRouteStatus = GroundRouteValidationStatus.Validated,
            GroundRouteId = "route-1",
            RunwayCrossingStatus = RunwayCrossingAuthorizationStatus.NotRequired
        };
        var evidence = await Get(supplied);
        Assert.IsTrue(evidence!.ActiveRadioVerified);
        Assert.AreEqual(GroundAreaSafetyStatus.Clear, evidence.StandAreaStatus);
        Assert.AreEqual(
            GroundRouteValidationStatus.Validated, evidence.GroundRouteStatus);
        Assert.AreEqual("route-1", evidence.GroundRouteId);

        var invalidEnum = supplied with
        {
            StandAreaStatus = (GroundAreaSafetyStatus)99
        };
        Assert.AreEqual(
            GroundAreaSafetyStatus.Unknown,
            (await Get(invalidEnum))!.StandAreaStatus);
    }
}
