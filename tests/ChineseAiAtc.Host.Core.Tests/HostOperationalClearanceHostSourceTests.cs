using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostOperationalClearanceHostSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    private static string DataPath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "data", name);

    private static (HostSessionWorkspace Workspace, string SessionId) RegisteredSession(
        string aircraftKey, string callsign, string origin, string destination)
    {
        var workspace = new HostSessionWorkspace();
        var added = workspace.AddAircraftWithInitialState(
            aircraftKey, callsign, FlightPhase.Parked, AtcStation.Ground);
        Assert.IsTrue(added.IsRegistered, added.Message);
        var activation = workspace.ActivateFlightPlan(aircraftKey,
            new FlightPlanActivationRequest
            {
                PreviewVersion = 1,
                PilotConfirmed = true,
                Callsign = callsign,
                Plan = new SimBriefPlanResult
                {
                    Status = SimBriefPlanStatus.Parsed,
                    Source = SimBriefPlanSource.OperatorProvided,
                    Callsign = callsign,
                    OriginIcao = origin,
                    DestinationIcao = destination,
                    RouteTokens = ["TEST"]
                }
            });
        Assert.IsTrue(activation.IsAccepted, activation.Message);
        return (workspace, workspace.GetSummary(aircraftKey)!.SessionId);
    }

    private static HostOperationalClearanceHostSource Source(
        HostSessionWorkspace workspace, bool withLiveFeeds = true)
    {
        var catalog = AirportCatalogJson.Deserialize(
            File.ReadAllText(DataPath("airport-catalog.json")));
        var frequency = FrequencyPlanJson.Deserialize(
            File.ReadAllText(DataPath("frequency-plan.json")));
        var airspace = RealAtcAirspaceJson.Deserialize(
            File.ReadAllText(DataPath("real-atc-airspace.json")));
        if (!withLiveFeeds)
            return new HostOperationalClearanceHostSource(
                workspace, catalog, airspace, frequency,
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["ZBAA"] = "CN-APT-0017",
                    ["ZSSS"] = "CN-APT-0074"
                }, utcNow: () => Now);

        var currentAirport = new HostCurrentAirportObservation(
            HostCurrentAirportState.Identified,
            "CN-APT-0017", "北京首都国际机场", "ZBAA", "ZB", "测试机场", 0, Now, "verified",
            [new HostCurrentAirportPosition("POS-CN-APT-0017-GND", "地面", "地面",
                119.975m, 25, true, true, [], [])],
            [], []);
        var radio = new BridgeRadioTelemetry
        {
            Com1 = new RadioState
            {
                RadioUnit = RadioUnit.COM1,
                IsAvailable = true,
                ActiveFrequencyMHz = 119.975m,
                ObservedAt = Now.AddSeconds(-1)
            },
            TransmitRadio = RadioUnit.COM1,
            ObservedAt = Now.AddSeconds(-1)
        };
        return new HostOperationalClearanceHostSource(
            workspace,
            catalog,
            airspace,
            frequency,
            airportRecordIdsByIcao: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["ZBAA"] = "CN-APT-0017",
                ["ZSSS"] = "CN-APT-0074"
            },
            currentAirport: () => currentAirport,
            telemetry: () => new BridgeTelemetryObservation(Guid.NewGuid(), 1, 1, "{}"),
            traffic: () => null,
            weather: () => null,
            metar: () => null,
            radio: () => radio,
            ground: sessionId => new HostClearanceGroundObservation
            {
                Source = "test-ground",
                SessionId = sessionId,
                AirportRecordId = "CN-APT-0017",
                AirportIcao = "ZBAA",
                ObservedAtUtc = Now.AddSeconds(-1),
                Runway = "09",
                GroundRouteId = "ROUTE-TEST",
                StandAreaStatus = GroundAreaSafetyStatus.Clear,
                GroundRouteStatus = GroundRouteValidationStatus.Validated,
                RunwayCrossingStatus = RunwayCrossingAuthorizationStatus.NotRequired
            },
            facilityReceiver: _ => null,
            facilityEvidence: _ => null,
            utcNow: () => Now);
    }

    [TestMethod]
    public void HostSource_CapturesExactRegisteredSessionAndLiveFeeds()
    {
        var (workspace, sessionId) = RegisteredSession("aircraft-1", "CCA1234", "ZBAA", "ZSSS");
        var source = Source(workspace);

        var inputs = source.CaptureBySessionId(sessionId);

        Assert.IsNotNull(inputs);
        Assert.AreEqual(sessionId, inputs!.Session!.SessionId);
        Assert.AreEqual("aircraft-1", inputs.Session.AircraftKey);
        Assert.AreEqual("CN-APT-0017", inputs.OriginAirportRecordId);
        Assert.AreEqual("CN-APT-0074", inputs.DestinationAirportRecordId);
        Assert.AreEqual("CN-APT-0017", inputs.CurrentAirport!.AirportRecordId);
        Assert.AreEqual("test-ground", inputs.Ground!.Source);
        Assert.AreEqual(119.975m, inputs.Radio!.Com1.ActiveFrequencyMHz);
        Assert.AreEqual("MSFS 2024 Bridge", inputs.Weather!.Source);
        Assert.IsNotNull(inputs.Telemetry);
        Assert.IsNull(source.CaptureBySessionId("unknown-session"));
        Assert.IsNull(source.CaptureBySessionId(Guid.NewGuid().ToString("N")));
    }

    [TestMethod]
    public void HostSource_AmbiguousOrUnknownPlanEndpointsFailClosed()
    {
        var (workspace, sessionId) = RegisteredSession("aircraft-1", "CCA1234", "NO-SUCH-ICAO", "ZSSS");
        var source = Source(workspace, withLiveFeeds: false);

        Assert.IsNull(source.CaptureBySessionId(sessionId));
    }

    [TestMethod]
    public void HostFactory_RequiresExplicitSourceAndIndependentAuthority()
    {
        var (workspace, _) = RegisteredSession("aircraft-1", "CCA1234", "ZBAA", "ZSSS");
        var source = Source(workspace, withLiveFeeds: false);
        var authority = new NeverApproves();

        Assert.IsNull(HostOperationalClearanceRuntimeFactory.Create(source, null, null));
        Assert.IsNull(HostOperationalClearanceRuntimeFactory.Create(null, null, authority));
        var runtime = HostOperationalClearanceRuntimeFactory.Create(source, null, authority);
        Assert.IsNotNull(runtime);
        Assert.IsNotNull(runtime);
    }

    private sealed class NeverApproves : IAtcPhraseologyClearanceAuthority
    {
        public AtcPhraseologyApprovalDecision? ConsumeApproval(AtcPhraseologyApprovalRequest request) => null;
    }
}
