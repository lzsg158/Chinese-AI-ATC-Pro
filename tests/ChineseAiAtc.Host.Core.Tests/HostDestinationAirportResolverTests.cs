using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostDestinationAirportResolverTests
{
    [TestMethod]
    public void ResolverAcceptsOnlyVerifiedFacilityMatches()
    {
        var resolver = new HostDestinationAirportResolver(new[]
        {
            Mapping("CN-APT-0001", "ZBAA", MsfsAirportMappingStatuses.VerifiedMatch,
                MsfsAirportFacilityVerificationStatuses.Verified),
            Mapping("CN-APT-0002", "ZSPD", MsfsAirportMappingStatuses.VerifiedMatch,
                MsfsAirportFacilityVerificationStatuses.NotReviewed),
            Mapping("CN-APT-0003", "ZGGG", MsfsAirportMappingStatuses.PendingMsfsData,
                MsfsAirportFacilityVerificationStatuses.Verified)
        });
        Assert.AreEqual("CN-APT-0001", resolver.Resolve("zbaa"));
        Assert.IsNull(resolver.Resolve("ZSPD"));
        Assert.IsNull(resolver.Resolve("ZGGG"));
        Assert.IsNull(resolver.Resolve(null));
        Assert.IsNull(resolver.Resolve("ABCD"));
    }

    [TestMethod]
    public void WorkspaceUsesResolverToReachNationalScriptWithoutCuratedIcao()
    {
        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json")));
        var library = DestinationIntroductionLibrary.CreateNational(catalog);
        var sessions = new HostSessionWorkspace();
        var audio = new GlobalAudioManager();
        using var introductions = new HostDestinationIntroductionWorkspace(
            sessions, audio, library,
            destinationAirportRecordResolver: icao => "CN-APT-0001");
        sessions.AddAircraftWithInitialState(
            "aircraft-a", "CCA1234", FlightPhase.Descent, AtcStation.Center);
        var activation = sessions.ActivateFlightPlan("aircraft-a", new FlightPlanActivationRequest
        {
            PreviewVersion = 1,
            PilotConfirmed = true,
            Callsign = "CCA1234",
            Plan = new SimBriefPlanResult
            {
                Status = SimBriefPlanStatus.Parsed,
                Callsign = "CCA1234",
                AircraftType = "B738",
                OriginIcao = "ZSSS",
                DestinationIcao = "ZBAA",
                RouteTokens = ["WXI"]
            }
        });
        Assert.IsTrue(activation.IsAccepted, activation.Message);
        var snapshot = introductions.GetSnapshot("aircraft-a");
        Assert.AreEqual(DestinationIntroductionStatus.Queued, snapshot.Introduction.LastResult!.Status);
        Assert.AreEqual("CN-APT-0001", snapshot.Introduction.AirportRecordId);
        Assert.AreEqual(1, audio.PendingCount);
        var started = introductions.TryStartNextAudio("aircraft-a");
        Assert.IsNotNull(started);
        Assert.IsTrue(started.Request!.Text.Contains("阆中古城机场", StringComparison.Ordinal));
    }

    private static MsfsAirportMappingEntry Mapping(
        string recordId, string icao, string matchStatus, string verification) => new()
    {
        AirportRecordId = recordId,
        MatchStatus = matchStatus,
        FacilityVerificationStatus = verification,
        Facility = new MsfsAirportFacilityReference
        {
            Icao = icao,
            Region = "ZB",
            AirportName = "test",
            Latitude = 39.5,
            Longitude = 116.4
        }
    };
}
