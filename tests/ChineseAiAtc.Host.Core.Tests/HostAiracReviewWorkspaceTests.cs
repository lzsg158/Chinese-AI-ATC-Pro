using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAiracReviewWorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);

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

    private static HostFlightPlanResult Preview(HostFlightPlanCoordinator coordinator)
    {
        var path = Path.Combine(Path.GetTempPath(), "atc-airac-ofp-" + Guid.NewGuid().ToString("N") + ".xml");
        File.WriteAllText(path, """
            <OFP>
              <fetch><status>Success</status></fetch>
              <general><route>WXI DCT SHA</route><initial_altitude>35000</initial_altitude></general>
              <atc><callsign>CCA1234</callsign></atc>
              <aircraft><icaocode>B738</icaocode></aircraft>
              <origin><icao_code>ZBAA</icao_code></origin>
              <destination><icao_code>ZSSS</icao_code></destination>
              <params><airac>2413</airac></params>
              <navlog>
                <fix><ident>WXI</ident><type>WPT</type><pos_lat>40.0</pos_lat><pos_long>116.0</pos_long><via_airway>DCT</via_airway></fix>
                <fix><ident>SHA</ident><type>WPT</type><pos_lat>31.0</pos_lat><pos_long>121.0</pos_long><via_airway>DCT</via_airway></fix>
              </navlog>
            </OFP>
            """);
        try
        {
            var result = coordinator.ImportOfflineOfpFile("sim:user", path, true);
            Assert.AreEqual(HostFlightPlanStatus.Accepted, result.Status);
            return result;
        }
        finally { File.Delete(path); }
    }

    private static AiracCompatibilityRequest PendingRequest()
    {
        static AiracSourceRouteEvidence Evidence(string source, string cycle) => new()
        {
            SourceName = source, Cycle = cycle, LegsVerified = true,
            Occurrences =
            [
                new AiracResolvedOccurrence("WXI", "WXIN", "id-wxi"),
                new AiracResolvedOccurrence("SHA", "SHA", "id-sha")
            ]
        };
        return new AiracCompatibilityRequest
        {
            CycleSetComplete = true,
            Cycles =
            [
                new AiracCycleEvidence { SourceName = "FMS", Cycle = "2412" },
                new AiracCycleEvidence { SourceName = "MSFS", Cycle = "2412" },
                new AiracCycleEvidence { SourceName = "SimBrief", Cycle = "2413" }
            ],
            RouteEvidence =
            [
                Evidence("FMS", "2412"), Evidence("MSFS", "2412"), Evidence("SimBrief", "2413")
            ],
            RequestedWaypoints = ["WXI", "SHA"],
            AvailableWaypoints = ["WXIN", "SHA"],
            AvailableSetComplete = true,
            SubstituteCandidates = new Dictionary<string, IReadOnlyList<string?>>
            {
                ["WXI"] = ["WXIN", "WX2"]
            }
        };
    }

    [TestMethod]
    public void PendingSubstituteRequiresExplicitConfirmationAndResetClearsIt()
    {
        var coordinator = Setup();
        var workspace = new HostAiracReviewWorkspace(coordinator);
        var preview = Preview(coordinator);

        // An evidence file cannot smuggle an already-confirmed pilot choice.
        var smuggled = PendingRequest() with
        {
            PilotConfirmedSubstitutes = new Dictionary<string, string?> { ["WXI"] = "WXIN" }
        };
        var pending = workspace.Review("sim:user", preview, smuggled);
        Assert.AreEqual(HostFlightPlanStatus.Rejected, pending.Status);
        Assert.AreEqual(AiracCompatibilityStatus.CycleConflict, pending.Airac!.Status);
        Assert.AreEqual(1, workspace.PendingConfirmations.Count);
        Assert.AreEqual("WXI", workspace.PendingConfirmations[0].OriginalWaypoint);

        var wrong = workspace.Confirm("WXI", "WX2");
        Assert.AreEqual(HostFlightPlanStatus.Rejected, wrong.Status);
        Assert.AreEqual(1, workspace.PendingConfirmations.Count);

        var confirmed = workspace.Confirm("WXI", "WXIN");
        Assert.AreEqual(HostFlightPlanStatus.Accepted, confirmed.Status);
        Assert.AreEqual(0, workspace.PendingConfirmations.Count);
        Assert.AreEqual("WXIN", confirmed.Airac!.FinalWaypoints[0]);
        Assert.AreEqual("SHA", confirmed.Airac.FinalWaypoints[1]);
        StringAssert.Contains(confirmed.Message, "计划未激活");

        var reset = workspace.Reset();
        Assert.AreEqual(HostFlightPlanStatus.Rejected, reset.Status);
        Assert.AreEqual(1, workspace.PendingConfirmations.Count);
    }

    [TestMethod]
    public void StalePreviewReviewClearsEvidenceBaselineAndBlocksConfirmations()
    {
        var coordinator = Setup();
        var workspace = new HostAiracReviewWorkspace(coordinator);
        var first = Preview(coordinator);
        var pending = workspace.Review("sim:user", first, PendingRequest());
        Assert.AreEqual(1, pending.Airac!.PendingConfirmations.Count);

        var second = Preview(coordinator);
        var stale = workspace.Review("sim:user", first, PendingRequest());
        Assert.IsTrue(stale.Airac is null);
        StringAssert.Contains(stale.Message, "预览版本");
        var confirm = workspace.Confirm("WXI", "WXIN");
        Assert.AreEqual(HostFlightPlanStatus.Rejected, confirm.Status);
        StringAssert.Contains(confirm.Message, "没有可确认");
        Assert.AreNotEqual(0, second.PreviewVersion);
    }

    [TestMethod]
    public void EvidenceFileLoadsStrictJsonAndRejectsUnknownMembers()
    {
        var request = PendingRequest();
        var path = Path.Combine(Path.GetTempPath(), "atc-airac-evidence-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(request);
            File.WriteAllText(path, json);
            var loaded = HostAiracEvidenceFile.Load(path);
            Assert.IsTrue(loaded.IsLoaded);
            Assert.AreEqual(3, loaded.Request!.Cycles!.Count);
            StringAssert.Contains(loaded.Message, "来源真实性未验证");

            File.WriteAllText(path, json.TrimEnd('}', ',') + ",\"unknownField\":1}");
            var bad = HostAiracEvidenceFile.Load(path);
            Assert.IsFalse(bad.IsLoaded);
            Assert.IsNull(bad.Request);
        }
        finally { File.Delete(path); }
    }

    [TestMethod]
    public void EvidenceFileRejectsOversizedFiles()
    {
        var path = Path.Combine(Path.GetTempPath(), "atc-airac-big-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllBytes(path, new byte[HostAiracEvidenceFile.MaximumBytes + 1]);
        try
        {
            var loaded = HostAiracEvidenceFile.Load(path);
            Assert.IsFalse(loaded.IsLoaded);
            StringAssert.Contains(loaded.Message, "大小限制");
        }
        finally { File.Delete(path); }
    }
}
