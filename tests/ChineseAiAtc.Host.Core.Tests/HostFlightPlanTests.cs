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
        var preview = coordinator.ImportSimBriefPlan("sim:user", new SimBriefAuthorization
        {
            State = SimBriefAuthorizationState.Authorized, CredentialReferenceId = "fixture",
            ExpiresAtUtc = Now.AddHours(1)
        }, new SimBriefPlanPayload
        {
            Source = SimBriefPlanSource.SyntheticFixture, Callsign = "CCA1234",
            AircraftType = "B738", OriginIcao = "ZBAA", DestinationIcao = "ZSSS",
            CruiseAltitudeFeet = 35000, RouteTokens = ["WXI"]
        });
        Assert.IsTrue(preview.IsAccepted);
        Assert.IsTrue(preview.PreviewVersion > 0);
        var request = new AiracCompatibilityRequest { RequestedWaypoints = ["WXI"] };
        var wrong = coordinator.CheckPreviewAirac("sim:user",
            preview with { SessionId = "other-session" }, request);
        Assert.IsFalse(wrong.IsAccepted);
        StringAssert.Contains(wrong.Message, "会话不一致");
        var missing = coordinator.CheckPreviewAirac("sim:user", preview, request);
        Assert.IsFalse(missing.IsAccepted);
        StringAssert.Contains(missing.Message, "导航日志");
    }

    [TestMethod]
    public void NewPreviewInvalidatesOlderPreviewInSameSession()
    {
        var coordinator = Setup();
        var auth = new SimBriefAuthorization
        {
            State = SimBriefAuthorizationState.Authorized, CredentialReferenceId = "fixture",
            ExpiresAtUtc = Now.AddHours(1)
        };
        static SimBriefPlanPayload Payload(string waypoint) => new()
        {
            Source = SimBriefPlanSource.SyntheticFixture, Callsign = "CCA1234",
            AircraftType = "B738", OriginIcao = "ZBAA", DestinationIcao = "ZSSS",
            CruiseAltitudeFeet = 35000, RouteTokens = [waypoint]
        };
        var first = coordinator.ImportSimBriefPlan("sim:user", auth, Payload("WXI"));
        var second = coordinator.ImportSimBriefPlan("sim:user", auth, Payload("SHA"));
        Assert.IsTrue(first.IsAccepted);
        Assert.IsTrue(second.IsAccepted);
        Assert.IsTrue(second.PreviewVersion > first.PreviewVersion);
        var stale = coordinator.CheckPreviewAirac("sim:user", first,
            new AiracCompatibilityRequest { RequestedWaypoints = ["WXI"] });
        Assert.IsFalse(stale.IsAccepted);
        StringAssert.Contains(stale.Message, "预览版本");
    }

    [TestMethod]
    public void ManuallyConstructedPreviewWithoutVersionIsRejected()
    {
        var coordinator = Setup();
        var preview = new HostFlightPlanResult
        {
            Status = HostFlightPlanStatus.Accepted, AircraftKey = "sim:user",
            SessionId = "session-1", Plan = new SimBriefPlanResult
            { Status = SimBriefPlanStatus.Parsed }
        };
        var result = coordinator.CheckPreviewAirac("sim:user", preview,
            new AiracCompatibilityRequest { RequestedWaypoints = ["WXI"] });
        Assert.IsFalse(result.IsAccepted);
        StringAssert.Contains(result.Message, "预览版本");
    }

    [TestMethod]
    public void RejectedPreviewDoesNotInvalidateCurrentPreviewVersion()
    {
        var coordinator = Setup();
        var auth = new SimBriefAuthorization
        {
            State = SimBriefAuthorizationState.Authorized, CredentialReferenceId = "fixture",
            ExpiresAtUtc = Now.AddHours(1)
        };
        var current = coordinator.ImportSimBriefPlan("sim:user", auth, new SimBriefPlanPayload
        {
            Source = SimBriefPlanSource.SyntheticFixture, Callsign = "CCA1234",
            AircraftType = "B738", OriginIcao = "ZBAA", DestinationIcao = "ZSSS",
            CruiseAltitudeFeet = 35000, RouteTokens = ["WXI"]
        });
        var rejected = coordinator.ImportSimBriefPlan("sim:user", auth, new SimBriefPlanPayload
        {
            Source = SimBriefPlanSource.SyntheticFixture, Callsign = "CCA9999",
            AircraftType = "B738", OriginIcao = "ZBAA", DestinationIcao = "ZSSS",
            CruiseAltitudeFeet = 35000, RouteTokens = ["SHA"]
        });
        Assert.IsTrue(current.IsAccepted);
        Assert.IsFalse(rejected.IsAccepted);
        var result = coordinator.CheckPreviewAirac("sim:user", current,
            new AiracCompatibilityRequest { RequestedWaypoints = ["WXI"] });
        StringAssert.Contains(result.Message, "导航日志");
    }

    private static string OfpXml(string callsign = "CCA1234", string cycle = "2413") =>
        $"""
        <OFP>
          <fetch><status>Success</status></fetch>
          <general>
            <route>WXI DCT SHA</route>
            <initial_altitude>35000</initial_altitude>
            <sid_ident>WXI1D</sid_ident>
            <star_ident>SHA2A</star_ident>
          </general>
          <atc><callsign>{callsign}</callsign></atc>
          <aircraft><icaocode>B738</icaocode></aircraft>
          <origin><icao_code>ZBAA</icao_code></origin>
          <destination><icao_code>ZSSS</icao_code></destination>
          <alternate><icao_code>ZSPD</icao_code></alternate>
          <params><airac>{cycle}</airac></params>
          <navlog>
            <fix><ident>WXI</ident><type>WPT</type><pos_lat>40.0</pos_lat><pos_long>116.0</pos_long><via_airway>DCT</via_airway></fix>
            <fix><ident>SHA</ident><type>WPT</type><pos_lat>31.0</pos_lat><pos_long>121.0</pos_long><via_airway>DCT</via_airway></fix>
          </navlog>
        </OFP>
        """;

    [TestMethod]
    public void OfflineOfpXmlFileParsesNavlogOnlyWithConsent()
    {
        var coordinator = Setup();
        var path = Path.Combine(Path.GetTempPath(), "atc-ofp-" + Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(path, OfpXml());
        try
        {
            var denied = coordinator.ImportOfflineOfpFile("sim:user", path, userConfirmed: false);
            Assert.AreEqual(HostFlightPlanStatus.Rejected, denied.Status);
            StringAssert.Contains(denied.Message, "确认");
            var result = coordinator.ImportOfflineOfpFile("sim:user", path, userConfirmed: true);
            Assert.AreEqual(HostFlightPlanStatus.Accepted, result.Status);
            Assert.IsTrue(result.Plan!.IsAccepted);
            Assert.IsFalse(result.Plan.ActuallyFetchedFromSimBrief);
            Assert.AreEqual(2, result.Plan.Navlog.Count);
            Assert.AreEqual("WXI", result.Plan.Navlog[0].Identifier);
            Assert.AreEqual("SHA", result.Plan.Navlog[1].Identifier);
            Assert.IsTrue(result.PreviewVersion > 0);
            StringAssert.Contains(result.Message, "未接 SimBrief 网络");
            Assert.IsFalse(coordinator.AuditEvents.Any(e => e.Message.Contains(path)));
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void OfflineOfpFileRejectsMissingAndInvalidXml()
    {
        var coordinator = Setup();
        var missing = coordinator.ImportOfflineOfpFile("sim:user", "/tmp/not-a-real-ofp.xml", true);
        Assert.AreEqual(HostFlightPlanStatus.Rejected, missing.Status);
        StringAssert.Contains(missing.Message, "不存在");
        var path = Path.Combine(Path.GetTempPath(), "atc-ofp-bad-" + Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(path, "<!DOCTYPE x [<!ENTITY e SYSTEM \"file:///etc/passwd\">]><OFP>&e;</OFP>");
        try
        {
            var rejected = coordinator.ImportOfflineOfpFile("sim:user", path, true);
            Assert.AreEqual(HostFlightPlanStatus.Rejected, rejected.Status);
            Assert.IsTrue(rejected.Airac is null && rejected.Plan is null);
        }
        finally { File.Delete(path); }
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

    [TestMethod]
    public void ActivationRequiresConfirmationCurrentVersionAndSessionCallsign()
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1", AircraftKey = "sim:user", SessionId = "session-1",
            Callsign = "CCA1234", Phase = FlightPhase.Parked,
            Station = AtcStation.ClearanceDelivery, AirportRecordId = "CN-APT-0001", UpdatedAt = Now
        });
        var coordinator = new HostFlightPlanCoordinator(workspace, clock: () => Now);
        var auth = new SimBriefAuthorization
        {
            State = SimBriefAuthorizationState.Authorized, CredentialReferenceId = "fixture",
            ExpiresAtUtc = Now.AddHours(1)
        };
        static SimBriefPlanPayload Payload(string waypoint) => new()
        {
            Source = SimBriefPlanSource.SyntheticFixture, Callsign = "CCA1234",
            AircraftType = "B738", OriginIcao = "ZBAA", DestinationIcao = "ZSSS",
            CruiseAltitudeFeet = 35000, RouteTokens = [waypoint]
        };
        var first = coordinator.ImportSimBriefPlan("sim:user", auth, Payload("WXI"));
        Assert.IsTrue(first.IsAccepted);

        var unconfirmed = coordinator.ActivatePreview("sim:user", first.PreviewVersion, false);
        Assert.IsFalse(unconfirmed.IsAccepted);
        StringAssert.Contains(unconfirmed.Message, "确认");
        Assert.AreEqual(0, workspace.GetSummary("sim:user")!.ActiveFlightPlanVersion);

        var unknownVersion = coordinator.ActivatePreview("sim:user",
            first.PreviewVersion + 99, true);
        Assert.IsFalse(unknownVersion.IsAccepted);
        Assert.AreEqual(0, workspace.GetSummary("sim:user")!.ActiveFlightPlanVersion);

        var activated = coordinator.ActivatePreview("sim:user", first.PreviewVersion, true);
        Assert.IsTrue(activated.IsAccepted);
        StringAssert.Contains(activated.Message, "导航身份未验证");
        Assert.AreEqual(first.PreviewVersion,
            workspace.GetSummary("sim:user")!.ActiveFlightPlanVersion);
        Assert.AreEqual("ZBAA", workspace.GetSummary("sim:user")!.ActiveFlightPlanOrigin);

        var replay = coordinator.ActivatePreview("sim:user", first.PreviewVersion, true);
        Assert.IsFalse(replay.IsAccepted);
        StringAssert.Contains(replay.Message, "版本");

        var second = coordinator.ImportSimBriefPlan("sim:user", auth, Payload("SHA"));
        Assert.IsTrue(second.IsAccepted);
        Assert.IsTrue(second.PreviewVersion > first.PreviewVersion);
        var stale = coordinator.ActivatePreview("sim:user", first.PreviewVersion, true);
        Assert.IsFalse(stale.IsAccepted);
        var replaced = coordinator.ActivatePreview("sim:user", second.PreviewVersion, true);
        Assert.IsTrue(replaced.IsAccepted);
        Assert.AreEqual(second.PreviewVersion,
            workspace.GetSummary("sim:user")!.ActiveFlightPlanVersion);
    }

    [TestMethod]
    public void AiracConflictBlocksActivationAndCompatibleCheckIsStored()
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1", AircraftKey = "sim:user", SessionId = "session-1",
            Callsign = "CCA1234", Phase = FlightPhase.Parked,
            Station = AtcStation.ClearanceDelivery, AirportRecordId = "CN-APT-0001", UpdatedAt = Now
        });
        var coordinator = new HostFlightPlanCoordinator(workspace, clock: () => Now);
        var path = Path.Combine(Path.GetTempPath(), "atc-activation-" + Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(path, OfpXml());
        try
        {
            var preview = coordinator.ImportOfflineOfpFile("sim:user", path, userConfirmed: true);
            Assert.IsTrue(preview.IsAccepted);
            var incomplete = coordinator.CheckPreviewAirac("sim:user", preview,
                new AiracCompatibilityRequest
                {
                    Cycles = [new() { SourceName = "FMS", Cycle = "2413" }],
                    CycleSetComplete = true,
                    RequestedWaypoints = ["WXI", "SHA"]
                });
            Assert.IsFalse(incomplete.IsAccepted);
            var blocked = coordinator.ActivatePreview("sim:user", preview.PreviewVersion, true);
            Assert.IsFalse(blocked.IsAccepted);
            Assert.AreEqual(0, workspace.GetSummary("sim:user")!.ActiveFlightPlanVersion);

            AiracSourceRouteEvidence Evidence() => new() { LegsVerified = true,
                Occurrences = [new("WXI", "WXI", "id-WXI"), new("SHA", "SHA", "id-SHA")] };
            var compatible = coordinator.CheckPreviewAirac("sim:user", preview,
                new AiracCompatibilityRequest
                {
                    Cycles = [new() { SourceName = "FMS", Cycle = "2413" },
                        new() { SourceName = "MSFS", Cycle = "2413" },
                        new() { SourceName = "SimBrief", Cycle = "2413" }],
                    CycleSetComplete = true,
                    RouteEvidence = [Evidence() with { SourceName = "FMS", Cycle = "2413" },
                        Evidence() with { SourceName = "MSFS", Cycle = "2413" },
                        Evidence() with { SourceName = "SimBrief", Cycle = "2413" }],
                    RequestedWaypoints = ["WXI", "SHA"],
                    AvailableWaypoints = ["WXI", "SHA"], AvailableSetComplete = true
                });
            Assert.IsTrue(compatible.IsAccepted, compatible.Message);
            var activated = coordinator.ActivatePreview("sim:user", preview.PreviewVersion, true);
            Assert.IsTrue(activated.IsAccepted, activated.Message);
            Assert.AreEqual(preview.PreviewVersion,
                workspace.GetSummary("sim:user")!.ActiveFlightPlanVersion);
            Assert.AreEqual("session-1", workspace.GetSummary("sim:user")!.SessionId);
            Assert.AreEqual(FlightPhase.Parked,
                workspace.GetSummary("sim:user")!.CurrentFlightPhase);
            Assert.AreEqual(AtcStation.ClearanceDelivery,
                workspace.GetSummary("sim:user")!.ActiveStation);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void ActiveFlightPlanAccessorReturnsActivatedPlanOnly()
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1", AircraftKey = "sim:user", SessionId = "session-1",
            Callsign = "CCA1234", Phase = FlightPhase.Parked,
            Station = AtcStation.ClearanceDelivery, AirportRecordId = "CN-APT-0001", UpdatedAt = Now
        });
        var coordinator = new HostFlightPlanCoordinator(workspace, clock: () => Now);
        var auth = new SimBriefAuthorization
        {
            State = SimBriefAuthorizationState.Authorized, CredentialReferenceId = "fixture",
            ExpiresAtUtc = Now.AddHours(1)
        };
        var imported = coordinator.ImportSimBriefPlan("sim:user", auth, new SimBriefPlanPayload
        {
            Source = SimBriefPlanSource.SyntheticFixture, Callsign = "CCA1234",
            AircraftType = "B738", OriginIcao = "ZBAA", DestinationIcao = "ZSSS",
            CruiseAltitudeFeet = 35000, RouteTokens = ["WXI"]
        });
        Assert.IsTrue(imported.IsAccepted);
        Assert.IsNull(workspace.GetActiveFlightPlan("sim:user"));
        Assert.IsNull(workspace.GetActiveFlightPlan(""));
        Assert.IsNull(workspace.GetActiveFlightPlan("unknown"));

        var activated = coordinator.ActivatePreview("sim:user", imported.PreviewVersion, true);
        Assert.IsTrue(activated.IsAccepted);
        var plan = workspace.GetActiveFlightPlan("sim:user");
        Assert.IsNotNull(plan);
        Assert.AreEqual(imported.PreviewVersion, plan!.PreviewVersion);
        Assert.AreEqual("ZBAA", plan.Plan.OriginIcao);
    }
}
