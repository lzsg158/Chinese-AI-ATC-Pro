using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostProductionRadioSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static AtcStation Station(AtcAirspaceUnitKind kind) => kind switch
    {
        AtcAirspaceUnitKind.ClearanceDelivery => AtcStation.ClearanceDelivery,
        AtcAirspaceUnitKind.Ground => AtcStation.Ground,
        AtcAirspaceUnitKind.Tower => AtcStation.Tower,
        AtcAirspaceUnitKind.Departure => AtcStation.Departure,
        AtcAirspaceUnitKind.Approach => AtcStation.Approach,
        AtcAirspaceUnitKind.AreaControl => AtcStation.Center,
        _ => AtcStation.Unknown
    };

    private static (HostSessionWorkspace Sessions, HostClearanceSessionSnapshot Snapshot,
        AtcAirspacePlan Airspace, FrequencyPlan Frequency, RealAtcRouteResolution Route) Fixture()
    {
        var sessions = new HostSessionWorkspace(new AtcSessionManager());
        Assert.IsTrue(sessions.AddAircraftWithInitialState("user", "CCA1234",
            FlightPhase.Parked, AtcStation.ClearanceDelivery).IsRegistered);
        var session = sessions.GetClearanceSessionSnapshot("user")!;
        var inputs = HostOperationalClearanceDataSourceTests.Inputs(session.SessionId, "CCA1234");
        var activation = sessions.ActivateFlightPlan("user", new FlightPlanActivationRequest
        {
            PreviewVersion = 1, PilotConfirmed = true, Callsign = "CCA1234",
            Plan = inputs.Session!.ActiveFlightPlan!.Plan
        });
        Assert.IsTrue(activation.IsAccepted, activation.Message);
        var snapshot = sessions.GetClearanceSessionSnapshot("user")!;
        var route = RealAtcRouteResolver.Resolve(inputs.AirspacePlan!, "CN-APT-0017",
            "CN-APT-0074", inputs.FrequencyPlan!);
        Assert.IsTrue(route.IsAvailable);
        return (sessions, snapshot, inputs.AirspacePlan!, inputs.FrequencyPlan!, route);
    }

    private static HandoffOperationContext Context(HostClearanceSessionSnapshot snapshot,
        AtcAirspacePlan airspace, FrequencyPlan frequency, RealAtcRouteResolution route,
        AtcStation targetStation, string link, long generation = 1, long epoch = 1)
    {
        var source = route.Segments[0];
        var next = route.Segments[1];
        var sourceUnit = airspace.Units.Single(unit => unit.Id == airspace.Segments
            .Single(segment => segment.Id == source.SegmentId).UnitId);
        return new(snapshot.SessionId, "handoff", source.SegmentId, next.SegmentId,
            Station(sourceUnit.Kind), targetStation,
            snapshot.ActivePlanVersion!.Value.ToString(CultureInfo.InvariantCulture),
            airspace.PlanVersion, frequency.PlanVersion, route.RouteId, 0, "CN-APT-0017", link,
            snapshot.CurrentFlightPhase, 1, generation, 99, "contact", 1, 99, "availability", 1, 0,
            RadioUnit.COM1, source.FrequencyMHz, next.FrequencyMHz, next.FrequencyMHz, 25m,
            Now, epoch);
    }

    [TestMethod]
    public void AvailabilityAuthorityRequiresExactGenerationLinkAndAdjacentRoute()
    {
        var (_, snapshot, airspace, frequency, route) = Fixture();
        var control = new HostHandoffControl(true, 1, 1);
        var authority = new HostControllerAvailabilityAuthority(airspace, frequency, () => control);
        var target = Station(airspace.Units.Single(unit => unit.Id == airspace.Segments
            .Single(segment => segment.Id == route.Segments[1].SegmentId).UnitId).Kind);
        var link = $"AIRSPACE/{route.RouteId}/0";
        var valid = Context(snapshot, airspace, frequency, route, target, link);
        var observations = authority.Observe(valid);
        Assert.AreEqual(2, observations.Count);
        Assert.IsTrue(observations.All(item => item.Observation.Status == ControllerAvailabilityStatus.Available));
        Assert.IsTrue(observations.Any(item => item.Observation.SubjectKind
            == ControllerAvailabilitySubjectKind.DirectedHandoffLink));
        Assert.IsFalse(string.IsNullOrWhiteSpace(observations[0].Observation.EvidenceId));
        Assert.IsNotNull(observations[0].OriginalEvidence);

        control = new HostHandoffControl(false, 1, 1);
        Assert.AreEqual(0, authority.Observe(valid).Count);
        control = new HostHandoffControl(true, 2, 1);
        Assert.AreEqual(0, authority.Observe(valid).Count);
        control = new HostHandoffControl(true, 1, 2);
        Assert.AreEqual(0, authority.Observe(valid).Count);
        control = new HostHandoffControl(true, 1, 1);
        Assert.AreEqual(0, authority.Observe(Context(snapshot, airspace, frequency, route, target,
            $"AIRSPACE/{route.RouteId}/1")).Count);
        Assert.AreEqual(0, authority.Observe(Context(snapshot, airspace, frequency, route,
            AtcStation.Approach, link)).Count);
    }

    [TestMethod]
    public void RouteSourceUsesVerifiedProjectDataAndFailsClosedOnMissingLiveEvidence()
    {
        var (sessions, snapshot, airspace, frequency, route) = Fixture();
        var control = new HostHandoffControl(true, 1, 1);
        var authority = new HostControllerAvailabilityAuthority(airspace, frequency, () => control);
        BridgeTelemetryObservation? latest = Telemetry(route, valid: true);
        var source = new HostRadioHandoffRouteSource(sessions, Catalog(),
            new Dictionary<string, string> { ["ZBAA"] = "CN-APT-0017", ["ZSSS"] = "CN-APT-0074" },
            airspace, frequency, authority, () => latest, () => control, new Clock());
        var observation = source.Observe(snapshot);
        Assert.IsNotNull(observation);
        Assert.AreEqual(0, observation!.SegmentIndex);
        Assert.AreEqual(route.RouteId, observation.RouteId);
        Assert.AreEqual(route.Segments[0].SegmentId, observation.SourceSegmentId);
        Assert.AreEqual(RadioUnit.COM1, observation.Unit);
        Assert.AreEqual(airspace.PlanVersion, observation.CoverageVersion);
        Assert.AreEqual(frequency.PlanVersion, observation.FrequencyPlanVersion);

        latest = null;
        Assert.IsNull(source.Observe(snapshot));
        latest = Telemetry(route, valid: false);
        Assert.IsNull(source.Observe(snapshot));
        latest = Telemetry(route, valid: true) with { Generation = 8 };
        Assert.IsNull(source.Observe(snapshot));
        control = new HostHandoffControl(false, 1, 1);
        latest = Telemetry(route, valid: true);
        Assert.IsNull(source.Observe(snapshot));
    }

    [TestMethod]
    public void LiveRouteSourceUsesWholePairNotConflictingLegacyMapping()
    {
        var (sessions, snapshot, airspace, frequency, route) = Fixture();
        var control = new HostHandoffControl(true, 1, 1);
        var authority = new HostControllerAvailabilityAuthority(airspace, frequency, () => control);
        var latest = Telemetry(route, valid: true);
        var identity = new HostLivePlanAirportIdentity();
        var source = new HostRadioHandoffRouteSource(sessions, Catalog(),
            new Dictionary<string, string> { ["ZBAA"] = "CN-APT-0074", ["ZSSS"] = "CN-APT-0017" },
            airspace, frequency, authority, () => latest, () => control, new Clock(), identity);
        Assert.IsNull(source.Observe(snapshot));
        static Pc01RuntimeAirportIdentification.RuntimeIdentification Observed(string icao, string recordId) =>
            new("identified", new(recordId, "测试机场", [icao], ["测试机场"], null, null, false),
                new(icao, "测试机场", "ZZ", 0, 0, 0, 1, 0, 0, "unknown"), null, null, "ident", "synthetic test only");
        var request = identity.TryBegin(latest.ProcessInstance, latest.Generation, 1, snapshot.SessionId,
            snapshot.ActiveFlightPlan!, Now)!;
        Assert.IsTrue(identity.Complete(request, Observed("ZBAA", "CN-APT-0017"), Observed("ZSSS", "CN-APT-0074")));
        var observation = source.Observe(snapshot);
        Assert.IsNotNull(observation);
        Assert.AreEqual(route.RouteId, observation!.RouteId);
        identity.Invalidate();
        Assert.IsNull(source.Observe(snapshot));
    }

    private static AirportCatalog Catalog() => AirportCatalogJson.Deserialize(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json")));

    private static BridgeTelemetryObservation Telemetry(RealAtcRouteResolution route, bool valid)
    {
        var active = (int)(route.Segments[0].FrequencyMHz * 1000m);
        var standby = (int)(route.Segments[1].FrequencyMHz * 1000m);
        var json = "{\"type\":\"telemetry\",\"generation\":7," +
            $"\"com1Khz\":{active},\"com1StandbyKhz\":{standby},\"com2Khz\":null,\"com2StandbyKhz\":null," +
            "\"transmitRadio\":1," +
            $"\"com1Available\":{(valid ? "true" : "false")},\"com2Available\":null," +
            $"\"com1Status\":{(valid ? 0 : 1)},\"com2Status\":null," +
            "\"com1SpacingMode\":0,\"com2SpacingMode\":null," +
            "\"com1StandbyCommandMapped\":true,\"com2StandbyCommandMapped\":null," +
            "\"com1SwapCommandMapped\":true,\"com2SwapCommandMapped\":null," +
            "\"com1RadioSequence\":100,\"com2RadioSequence\":null," +
            "\"radioCommandInputAvailable\":true,\"radioSettlementSupported\":true}";
        return new BridgeTelemetryObservation(Guid.NewGuid(), 7, 1, json);
    }
}
