using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class PortedHostIntegrationTests
{
    private static readonly DateTimeOffset Now = new(2027, 1, 1, 6, 0, 0, TimeSpan.Zero);

    private const string OfpXml = """
<OFP>
  <fetch><status>Success</status></fetch>
  <general>
    <atc_callsign>CCA1234</atc_callsign>
    <icao_airline>CCA</icao_airline>
    <flight_number>1234</flight_number>
    <initial_altitude>35000</initial_altitude>
    <sid_ident>RENOB1A</sid_ident>
    <star_ident>SHA2A</star_ident>
    <route>RENOB1A RENOB A461 BGM SHA2A</route>
  </general>
  <origin><icao_code>ZBAA</icao_code><plan_rwy>36L</plan_rwy></origin>
  <destination><icao_code>ZSHA</icao_code><plan_rwy>18</plan_rwy></destination>
  <alternate><icao_code>ZSPD</icao_code></alternate>
  <aircraft><icaocode>A320</icaocode><reg>B-1234</reg></aircraft>
  <params><nav_airac>2401</nav_airac></params>
  <navlog>
    <fix><ident>ZBAA</ident><pos_lat>40.08</pos_lat><pos_long>116.6</pos_long></fix>
    <fix><ident>RENOB</ident><via_airway>RENOB1A</via_airway><pos_lat>40.5</pos_lat><pos_long>116.2</pos_long></fix>
  </navlog>
</OFP>
""";

    private static HostSessionWorkspace WorkspaceWithParked()
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1", AircraftKey = "sim:user", SessionId = "session-1",
            Callsign = "国航1234", Phase = FlightPhase.Parked, Station = AtcStation.ClearanceDelivery,
            AirportRecordId = "CN-APT-0001", UpdatedAt = Now
        });
        return workspace;
    }

    [TestMethod]
    public void OfflineOfpXmlTextImportsNavlogThroughHostEntry()
    {
        var coordinator = new HostFlightPlanCoordinator(WorkspaceWithParked(), clock: () => Now);
        var denied = coordinator.ImportOfflineOfpXml("sim:user", OfpXml, userConfirmed: false);
        Assert.AreEqual(HostFlightPlanStatus.Rejected, denied.Status);
        var result = coordinator.ImportOfflineOfpXml("sim:user", OfpXml, userConfirmed: true);
        Assert.IsTrue(result.IsAccepted, result.Message);
        Assert.IsFalse(result.Plan!.ActuallyFetchedFromSimBrief);
        Assert.AreEqual(2, result.Plan.Navlog.Count);
        Assert.AreEqual("RENOB", result.Plan.Navlog[1].Identifier);
        Assert.IsTrue(result.PreviewVersion > 0);
    }

    [TestMethod]
    public void AtisWeatherEditionRotatesInformationCodeThroughHost()
    {
        var workspace = new HostAtisPlaybackWorkspace(
            new AtisInformationManager(() => Now), new GlobalAudioManager(), clock: () => Now);
        var weather = new AtisWeatherInput
        {
            AirportName = "北京首都", Icao = "ZBAA", WindDirectionDegrees = 180,
            WindSpeedMetersPerSecond = 5, VisibilityMeters = 8000,
            TemperatureCelsius = 10, QnhHectopascals = 1013,
            ActiveRunway = "18R", ObservationTimeUtc = "0600"
        };
        var first = workspace.UpdateWeatherEdition(weather, "ZBAA", "北京首都", 126.400);
        Assert.AreEqual('A', first.Edition.InformationLetter);
        Assert.IsTrue(first.Changed);
        var same = workspace.UpdateWeatherEdition(
            weather with { ObservationTimeUtc = "0610" }, "ZBAA", "北京首都", 126.400);
        Assert.IsFalse(same.Changed);
        Assert.AreEqual('A', same.Edition.InformationLetter);
        var changed = workspace.UpdateWeatherEdition(
            weather with { WindSpeedMetersPerSecond = 9 }, "ZBAA", "北京首都", 126.400);
        Assert.IsTrue(changed.Changed);
        Assert.AreEqual('B', changed.Edition.InformationLetter);
        Assert.AreEqual("Alfa", changed.PreviousInformationCode);
        Assert.IsTrue(workspace.AuditEvents.Any(e => e.Kind == "WeatherEdition"));
    }

    [TestMethod]
    public void UserTelemetryFeedsRecorderAndLandingReview()
    {
        var now = Now;
        var coordinator = new HostFlightAutomationCoordinator(
            new HostSessionWorkspace(),
            new HostFlightAutomationOptions
            {
                InferenceOptions = new TelemetryFlightPhaseOptions { RequiredConsecutiveSamples = 1 }
            },
            clock: () => now);
        const ulong flightSequence = 7;
        var process = Guid.NewGuid();
        BridgeTelemetryObservation Obs(ulong sequence, double speed, double altitude,
            bool onGround, double verticalFpm) => new(process, 1, sequence,
            "{\"flightSequence\":" + flightSequence + ",\"callsign\":\"CCA1234\"," +
            "\"lat\":30,\"lon\":120,\"altitudeFt\":" + altitude.ToString(System.Globalization.CultureInfo.InvariantCulture) +
            ",\"groundSpeedKt\":" + speed.ToString(System.Globalization.CultureInfo.InvariantCulture) +
            ",\"verticalFpm\":" + verticalFpm.ToString(System.Globalization.CultureInfo.InvariantCulture) +
            ",\"onGround\":" + (onGround ? "true" : "false") +
            ",\"aglFt\":" + (onGround ? "0" : "500") + ",\"headingDeg\":90}");

        var airborne = coordinator.ObserveUserTelemetry(Obs(1, 150, 2000, false, 0));
        Assert.IsTrue(airborne.SessionActive, airborne.Message);
        now = now.AddSeconds(65);
        coordinator.ObserveUserTelemetry(Obs(2, 60, 100, true, -300));
        Assert.IsNotNull(coordinator.Recorder.Landing);
        now = now.AddSeconds(1);
        coordinator.ObserveUserTelemetry(Obs(3, 0, 100, true, 0));
        Assert.IsNotNull(coordinator.RecorderReport);
        Assert.IsTrue(coordinator.RecorderReport!.DurationMinutes >= 1);
        var review = coordinator.ReviewLastLanding();
        Assert.IsNotNull(review);
        Assert.IsFalse(string.IsNullOrEmpty(review!.Score));
    }

    [TestMethod]
    public void DialogueRoutesPilotMessageAndExtractsInstructionCards()
    {
        var workspace = new HostSessionWorkspace();
        var unit = workspace.AddAircraftWithInitialState(
            "sim:user", "CCA1234", FlightPhase.Parked, AtcStation.Ground);
        Assert.IsTrue(unit.IsRegistered, unit.Message);
        var dialogue = new HostDialogueWorkspace(workspace);
        var result = dialogue.SendAsync("sim:user",
            "request taxi to runway 36L via Alpha Bravo", false).GetAwaiter().GetResult();
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Routing.Status,
            result.Routing.Message);
        Assert.IsNotNull(dialogue.LastPilotRouting);
        Assert.AreEqual("request_taxi", dialogue.LastPilotRouting!.Intent);
        var reply = dialogue.SuggestTemplateReply("say_again", new AtcTemplateContext
        {
            Callsign = "CCA1234", Role = "Tower"
        });
        Assert.IsNotNull(reply);
        StringAssert.Contains(reply, "again");
        Assert.IsTrue(dialogue.QuickReplies.TemplatesForRole("Tower").Count > 0);
    }

    [TestMethod]
    public void HostReadbackWorkspaceExposesDetailedEvaluation()
    {
        var workspace = new HostSessionWorkspace();
        var unit = workspace.AddAircraftWithInitialState(
            "sim:user", "CCA1234", FlightPhase.Parked, AtcStation.Ground);
        Assert.IsTrue(unit.IsRegistered, unit.Message);
        var evaluation = workspace.EvaluateReadback("sim:user", "squawk 1234");
        Assert.IsNotNull(evaluation);
        Assert.AreEqual(ReadbackStatus.NoPendingInstruction, evaluation!.Status);
    }
}
