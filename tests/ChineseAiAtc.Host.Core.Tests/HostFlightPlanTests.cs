using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// MOD-12/14/15 entry-level integration through HostSessionWorkspace +
// HostFlightPlanCoordinator; Core services never newed here.
[TestClass]
public sealed class HostFlightPlanTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);

    private static HostFlightPlanCoordinator Setup()
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1", AircraftKey = "sim:user", SessionId = "session-1",
            Callsign = "国航1234", Phase = FlightPhase.Parked, Station = AtcStation.ClearanceDelivery,
            AirportRecordId = "CN-APT-0001", UpdatedAt = Now
        });
        return new HostFlightPlanCoordinator(workspace, clock: () => Now);
    }

    [TestMethod]
    public void SimBriefThroughHostEntryUnauthorizedRejected()
    {
        var coordinator = Setup();
        var payload = new SimBriefPlanPayload
        {
            Source = SimBriefPlanSource.SyntheticFixture,
            Callsign = "CCA1234", AircraftType = "B738",
            OriginIcao = "ZBAA", DestinationIcao = "ZSSS",
            CruiseAltitudeFeet = 35000, RouteTokens = ["WXI"]
        };
        var denied = coordinator.ImportSimBriefPlan("sim:user",
            new SimBriefAuthorization(), payload);
        Assert.AreEqual(HostFlightPlanStatus.Rejected, denied.Status);
        var ok = coordinator.ImportSimBriefPlan("sim:user", new SimBriefAuthorization
        {
            State = SimBriefAuthorizationState.Authorized,
            CredentialReferenceId = "cred-ref-1", ExpiresAtUtc = Now.AddHours(1)
        }, payload);
        Assert.AreEqual(HostFlightPlanStatus.Accepted, ok.Status);
        Assert.IsFalse(ok.Plan!.ActuallyFetchedFromSimBrief);
        Assert.IsFalse(coordinator.AuditEvents.Any(e => e.Message.Contains("cred-ref")));
    }

    [TestMethod]
    public void AiracAndAircraftThroughHostEntry()
    {
        var coordinator = Setup();
        var airac = coordinator.CheckAirac("sim:user", new AiracCompatibilityRequest
        {
            Cycles = [new() { SourceName = "FMS", Cycle = "2413" }],
            CycleSetComplete = true,
            RequestedWaypoints = ["OLDPT"],
            AvailableWaypoints = ["NEWPT"],
            AvailableSetComplete = true,
            SubstituteCandidates = new Dictionary<string, IReadOnlyList<string?>>
            { ["OLDPT"] = ["NEWPT"] }
        });
        Assert.AreEqual(HostFlightPlanStatus.Rejected, airac.Status);
        CollectionAssert.AreEqual(new[] { "OLDPT" }, airac.Airac!.FinalWaypoints.ToArray());

        var aircraft = coordinator.CheckAircraft("sim:user", new AircraftCapabilityProfile
        {
            AircraftType = "B738", Category = AircraftAddonCategory.Paid,
            PaidLicenceConfirmed = false,
            Capabilities = Enum.GetValues<AircraftCapability>()
                .ToDictionary(c => c, _ => AircraftCapabilityState.Available)
        });
        Assert.AreEqual(HostFlightPlanStatus.Accepted, aircraft.Status);
        Assert.IsTrue(aircraft.Aircraft!.AtcContinues);
        Assert.AreEqual(AircraftCompatibilityStatus.Degraded, aircraft.Aircraft.Status);
    }

    [TestMethod]
    public void SimBriefRoutePreviewReportsSyntaxAndStaysInactive()
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1", AircraftKey = "sim:user", SessionId = "session-1",
            Callsign = "国航1234", Phase = FlightPhase.Parked, Station = AtcStation.ClearanceDelivery,
            AirportRecordId = "CN-APT-0001", UpdatedAt = Now
        });
        var coordinator = new HostFlightPlanCoordinator(workspace, clock: () => Now);

        var result = coordinator.ImportSimBriefPlan("sim:user", new SimBriefAuthorization
        {
            State = SimBriefAuthorizationState.Authorized, CredentialReferenceId = "fixture",
            ExpiresAtUtc = Now.AddHours(1)
        }, new SimBriefPlanPayload
        {
            Source = SimBriefPlanSource.SyntheticFixture, Callsign = "CCA1234",
            AircraftType = "B738", OriginIcao = "ZBAA", DestinationIcao = "ZSSS",
            CruiseAltitudeFeet = 35000, RouteTokens = ["WXI", "DCT", "SHA"]
        });

        Assert.AreEqual(HostFlightPlanStatus.Accepted, result.Status);
        Assert.IsTrue(result.Plan!.RouteAnalysis!.IsSyntaxValid);
        StringAssert.Contains(result.Message, "航路语法解析为 1 段");
        StringAssert.Contains(result.Message, "导航身份未验证");
        StringAssert.Contains(result.Message, "计划未激活");
        var summary = workspace.GetSummary("sim:user")!;
        Assert.AreEqual("session-1", summary.SessionId);
        Assert.AreEqual(FlightPhase.Parked, summary.CurrentFlightPhase);
        Assert.IsTrue(coordinator.AuditEvents.Any(e => e.Kind == "SimBriefPreviewReviewed"));
    }

    [TestMethod]
    public void DifferentCallsignDoesNotImportIntoExistingSession()
    {
        var c = Setup();
        var result = c.ImportSimBriefPlan("sim:user", new SimBriefAuthorization
        {
            State = SimBriefAuthorizationState.Authorized, CredentialReferenceId = "fixture"
        }, new SimBriefPlanPayload
        {
            Source = SimBriefPlanSource.SyntheticFixture, Callsign = "CCA9999",
            AircraftType = "B738", OriginIcao = "ZBAA", DestinationIcao = "ZSSS",
            CruiseAltitudeFeet = 35000, RouteTokens = ["WXI"]
        });
        Assert.IsFalse(result.IsAccepted);
        Assert.IsNull(result.Plan);
        Assert.IsNull(result.AirportMatches);
        StringAssert.Contains(result.Message, "呼号");
    }

    [TestMethod]
    public void AiracPreviewRejectsDifferentSessionAndMissingNavlog()
    {
        var coordinator = Setup();
        var preview = new HostFlightPlanResult
        {
            Status = HostFlightPlanStatus.Accepted, AircraftKey = "sim:user",
            SessionId = "other-session", Plan = new SimBriefPlanResult
            { Status = SimBriefPlanStatus.Parsed }
        };
        var request = new AiracCompatibilityRequest { RequestedWaypoints = ["WXI"] };
        var wrong = coordinator.CheckPreviewAirac("sim:user", preview, request);
        Assert.IsFalse(wrong.IsAccepted);
        StringAssert.Contains(wrong.Message, "会话不一致");
        var missing = coordinator.CheckPreviewAirac("sim:user",
            preview with { SessionId = "session-1" }, request);
        Assert.IsFalse(missing.IsAccepted);
        StringAssert.Contains(missing.Message, "导航日志");
    }

    [TestMethod]
    public void EmptyKeyAndUnknownSessionReject()
    {
        var coordinator = Setup();
        Assert.AreEqual(HostFlightPlanStatus.Rejected,
            coordinator.CheckAirac(null, null).Status);
        Assert.AreEqual(HostFlightPlanStatus.Rejected,
            coordinator.CheckAircraft("sim:other", null).Status);
    }
}
