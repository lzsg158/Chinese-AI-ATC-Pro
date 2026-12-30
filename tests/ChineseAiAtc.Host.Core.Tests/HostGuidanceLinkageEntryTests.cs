using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// PC-10 entry-level integration: host-registered guidance contexts
// auto re-run through the shared voice-guidance (R04.08), autopilot
// linkage (V07) and unified pilot-takeover (R04.09) coordinators when
// complete trusted telemetry/traffic snapshots arrive at the production
// HostFlightAutomationCoordinator entries. Core services are never newed
// here; queued guidance is never played and linkage never executed.
[TestClass]
public sealed class HostGuidanceLinkageEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 6, 0, 0, TimeSpan.Zero);
    private static readonly Guid Process = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private const string OwnshipKey = BridgeUserAircraftSessionTracker.AircraftKey;

    private sealed class Rig
    {
        public required HostSessionWorkspace Workspace { get; init; }
        public required GlobalAudioManager Audio { get; init; }
        public required HostAutomationCoordinators Coordinators { get; init; }
        public required HostFlightAutomationCoordinator Automation { get; init; }
        public DateTimeOffset Clock { get; set; } = Now;
    }

    private static Rig Setup(string callsign = "国航1234", bool restoreSession = true)
    {
        var workspace = new HostSessionWorkspace();
        if (restoreSession)
        {
            workspace.RestoreAircraft(new FlightIdentityRecord
            {
                FlightId = "flight-1",
                AircraftKey = OwnshipKey,
                SessionId = "session-1",
                Callsign = callsign,
                Phase = FlightPhase.Approach,
                Station = AtcStation.Approach,
                AirportRecordId = "CN-APT-0001",
                UpdatedAt = Now
            });
        }
        var audio = new GlobalAudioManager();
        Rig? rig = null;
        Func<DateTimeOffset> clock = () => rig!.Clock;
        var coordinators = HostPilotTakeoverFactory.CreateDefaultSet(
            workspace, audio, clock);
        var automation = new HostFlightAutomationCoordinator(
            workspace, clock: clock,
            runwayConflict: coordinators.RunwayConflict,
            voiceGuidance: coordinators.VoiceGuidance,
            autopilotLinkage: coordinators.Linkage,
            pilotTakeover: coordinators.Takeover);
        rig = new Rig
        {
            Workspace = workspace,
            Audio = audio,
            Coordinators = coordinators,
            Automation = automation
        };
        return rig;
    }

    private static HostGuidanceLinkageContext Context(
        string callsign = "国航1234", DateTimeOffset? observed = null,
        AircraftObservationTrust trust = AircraftObservationTrust.TrustedSimulator,
        double targetHeading = 180) => new()
        {
            Vector = new RadarVectorRequest
            {
                Callsign = callsign,
                CurrentHeadingDegrees = 90,
                CurrentAltitudeMeters = 3000,
                Components =
                [
                    new RadarVectorComponent
                    {
                        Kind = RadarVectorComponentKind.TurnRightToHeading,
                        Value = targetHeading
                    }
                ]
            },
            ObservedAtUtc = observed ?? Now.AddSeconds(-5),
            Trust = trust
        };

    private static BridgeTrafficTarget Target(ulong token, string callsign) => new(
        (uint)token, token, (uint)token, callsign, null, null, "A320",
        30, 120, 3000, 250, 0, false, 90, 90, 1000, 1.0, 0.1);

    private static BridgeTrafficObservation Snapshot(
        bool complete, params BridgeTrafficTarget[] targets) => new(
        Process, 1, 7, 10, 100000, 1.0, 2.0, targets.Length, targets.Length,
        targets.Length, 0, 0, 0, complete, complete, !complete, false,
        complete ? "all_targets_received" : "enumeration_incomplete", targets, 0);

    private static BridgeTelemetryObservation Telemetry(string callsign = "CCA1234") => new(
        Process, 1, 1,
        "{\"flightSequence\":1,\"callsign\":\"" + callsign
        + "\",\"lat\":30,\"lon\":120,\"altitudeFt\":100,\"groundSpeedKt\":0"
        + ",\"verticalFpm\":0,\"onGround\":true,\"aglFt\":0,\"headingDeg\":90}");

    [TestMethod]
    public void CompleteTrafficSnapshot_AutoRunsVoiceAndLinkage_DedupSameFingerprint()
    {
        var rig = Setup();
        rig.Coordinators.Linkage.EnableLinkage(OwnshipKey);
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));
        // Registration alone queues and prepares nothing.
        Assert.AreEqual(0, rig.Audio.PendingCount);
        Assert.IsNull(rig.Automation.LastGuidanceLinkageResult(OwnshipKey));

        // Incomplete snapshots never trigger the automatic re-run.
        var incomplete = rig.Automation.ObserveTraffic(
            Snapshot(false, Target(8, "CES5678")));
        Assert.AreEqual(0, incomplete.GuidanceLinkageCheckCount);
        Assert.AreEqual(0, rig.Audio.PendingCount);

        var complete = rig.Automation.ObserveTraffic(
            Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(1, complete.GuidanceLinkageCheckCount);
        var result = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.AreEqual(HostGuidanceLinkageAutoStatus.Completed, result.Status);
        Assert.IsTrue(result.VoiceResult!.IsQueued);
        Assert.IsFalse(result.ActuallyPlayed);
        Assert.AreEqual(1, rig.Audio.PendingCount);
        Assert.AreEqual(HostAutopilotLinkageStatus.CommandPreparedNotExecuted,
            result.LinkageResult!.Status);
        Assert.IsFalse(result.ActuallyExecuted);
        Assert.AreEqual(180,
            result.LinkageResult.CoreResult!.Command!.TargetHeadingDegrees);

        // Same fingerprint on the next snapshot: voice deduplicated,
        // linkage still re-evaluated.
        var again = rig.Automation.ObserveTraffic(
            Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(1, again.GuidanceLinkageCheckCount);
        var deduped = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.AreEqual(HostGuidanceLinkageAutoStatus.Completed, deduped.Status);
        Assert.IsTrue(deduped.VoiceDeduplicated);
        Assert.IsNull(deduped.VoiceResult);
        Assert.AreEqual(1, rig.Audio.PendingCount);
        Assert.AreEqual(HostAutopilotLinkageStatus.CommandPreparedNotExecuted,
            deduped.LinkageResult!.Status);
    }

    [TestMethod]
    public void LinkageOffByDefault_AutoVoiceQueuesLinkageNotLinked()
    {
        var rig = Setup();
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));
        rig.Automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        var result = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.AreEqual(HostGuidanceLinkageAutoStatus.Completed, result.Status);
        Assert.IsTrue(result.VoiceResult!.IsQueued);
        Assert.AreEqual(HostAutopilotLinkageStatus.DisabledNotLinked,
            result.LinkageResult!.Status);
        Assert.IsNull(result.LinkageResult.CoreResult!.Command);
    }

    [TestMethod]
    public void PilotTakeoverStopsAuto_ManualRetained_ReleaseResumes()
    {
        var rig = Setup();
        rig.Coordinators.Linkage.EnableLinkage(OwnshipKey);
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));

        var engaged = rig.Coordinators.Takeover.EngageTakeover(OwnshipKey);
        Assert.AreEqual(HostPilotTakeoverStatus.TakeoverEngaged, engaged.Status);
        var stopped = rig.Automation.ObserveTraffic(
            Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(1, stopped.GuidanceLinkageCheckCount);
        var result = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.AreEqual(
            HostGuidanceLinkageAutoStatus.StoppedByPilotTakeover, result.Status);
        Assert.AreEqual(0, rig.Audio.PendingCount);
        Assert.AreEqual(AutopilotLinkageState.DisengagedByPilot,
            rig.Coordinators.Linkage.GetLinkageState(OwnshipKey));
        // Context is kept for a released takeover; manual guidance works.
        Assert.IsTrue(rig.Automation.HasGuidanceLinkageContext(OwnshipKey));
        var manual = rig.Coordinators.VoiceGuidance.RequestManualVoiceGuidance(
            OwnshipKey, new HostVoiceRadarGuidanceUpdate
            {
                RequestId = "manual-1",
                Vector = Context().Vector,
                ObservedAtUtc = Now.AddSeconds(-5)
            });
        Assert.AreEqual(HostVoiceGuidanceOutcome.ManualQueuedNotPlayed,
            manual.Outcome);
        Assert.AreEqual(1, rig.Audio.PendingCount);

        var released = rig.Coordinators.Takeover.ReleaseTakeover(
            OwnshipKey, explicitPilotConfirmation: true);
        Assert.AreEqual(HostPilotTakeoverStatus.TakeoverReleased, released.Status);
        rig.Automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        var resumed = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.AreEqual(HostGuidanceLinkageAutoStatus.Completed, resumed.Status);
        // Takeover never consumed the fingerprint: auto voice queues now,
        // beside the manual request. Linkage stays off until re-enabled.
        Assert.IsTrue(resumed.VoiceResult!.IsQueued);
        Assert.AreEqual(2, rig.Audio.PendingCount);
        Assert.AreEqual(HostAutopilotLinkageStatus.DisabledNotLinked,
            resumed.LinkageResult!.Status);
    }

    [TestMethod]
    public void ExpiredEvidence_FailClosedClearsContext_MustReregister()
    {
        var rig = Setup();
        rig.Coordinators.Linkage.EnableLinkage(OwnshipKey);
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));

        // Evidence ages past the freshness window; the snapshot trigger
        // must not refresh the observation time.
        rig.Clock = Now.AddSeconds(40);
        var expired = rig.Automation.ObserveTraffic(
            Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(1, expired.GuidanceLinkageCheckCount);
        var result = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.AreEqual(
            HostGuidanceLinkageAutoStatus.EvidenceRejectedContextCleared,
            result.Status);
        Assert.IsTrue(result.ContextCleared);
        StringAssert.Contains(result.Message, "重新登记");
        Assert.AreEqual(0, rig.Audio.PendingCount);
        Assert.IsFalse(rig.Automation.HasGuidanceLinkageContext(OwnshipKey));

        // No context, no further automatic runs.
        var none = rig.Automation.ObserveTraffic(
            Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(0, none.GuidanceLinkageCheckCount);

        // Re-registering fresh evidence restores the automatic linkage.
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context(observed: rig.Clock.AddSeconds(-5))));
        rig.Automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        var fresh = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.AreEqual(HostGuidanceLinkageAutoStatus.Completed, fresh.Status);
        Assert.IsTrue(fresh.VoiceResult!.IsQueued);
        Assert.AreEqual(1, rig.Audio.PendingCount);
        Assert.AreEqual(HostAutopilotLinkageStatus.CommandPreparedNotExecuted,
            fresh.LinkageResult!.Status);
    }

    [TestMethod]
    public void ExpiredWhileDeduplicatedAndLinkageOff_StillClearsContext()
    {
        var rig = Setup();
        // Linkage stays off: after the first queue, voice deduplication
        // and the disabled linkage gate would otherwise never re-check
        // evidence age and the expired context would linger.
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));
        rig.Automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(1, rig.Audio.PendingCount);

        rig.Clock = Now.AddSeconds(40);
        rig.Automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        var result = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.AreEqual(
            HostGuidanceLinkageAutoStatus.EvidenceRejectedContextCleared,
            result.Status);
        Assert.IsTrue(result.VoiceDeduplicated);
        Assert.IsFalse(rig.Automation.HasGuidanceLinkageContext(OwnshipKey));
    }

    [TestMethod]
    public void UntrustedOrMismatchedContext_RejectedAndCleared()
    {
        var rig = Setup();
        rig.Coordinators.Linkage.EnableLinkage(OwnshipKey);
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context(trust: AircraftObservationTrust.Untrusted)));
        rig.Automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        var untrusted = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.AreEqual(
            HostGuidanceLinkageAutoStatus.EvidenceRejectedContextCleared,
            untrusted.Status);
        Assert.AreEqual(0, rig.Audio.PendingCount);
        Assert.IsFalse(rig.Automation.HasGuidanceLinkageContext(OwnshipKey));

        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context(callsign: "东航9999")));
        rig.Automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        var mismatched = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.AreEqual(
            HostGuidanceLinkageAutoStatus.EvidenceRejectedContextCleared,
            mismatched.Status);
        Assert.AreEqual(0, rig.Audio.PendingCount);
        Assert.IsFalse(rig.Automation.HasGuidanceLinkageContext(OwnshipKey));
    }

    [TestMethod]
    public void Register_WithoutCoordinatorsOrSessionFailsClosed()
    {
        var workspace = new HostSessionWorkspace();
        var unwired = new HostFlightAutomationCoordinator(
            workspace, clock: () => Now);
        Assert.IsFalse(unwired.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));

        var rig = Setup();
        Assert.IsFalse(rig.Automation.RegisterGuidanceLinkageContext(
            "sim:traffic:missing:1", Context()));
        Assert.IsFalse(rig.Automation.HasGuidanceLinkageContext(
            "sim:traffic:missing:1"));
    }

    [TestMethod]
    public void ObserveUserTelemetry_AutoRunsOwnshipContext_Dedup()
    {
        var rig = Setup(restoreSession: false);
        var admitted = rig.Automation.ObserveUserTelemetry(
            Telemetry(), AtcStation.Ground, "CN-APT-0001");
        Assert.IsTrue(admitted.SessionActive);
        Assert.IsNull(admitted.GuidanceLinkageResult);

        rig.Coordinators.Linkage.EnableLinkage(OwnshipKey);
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context(callsign: "CCA1234")));

        var triggered = rig.Automation.ObserveUserTelemetry(
            Telemetry(), AtcStation.Ground, "CN-APT-0001");
        Assert.IsNotNull(triggered.GuidanceLinkageResult);
        Assert.AreEqual(HostGuidanceLinkageAutoStatus.Completed,
            triggered.GuidanceLinkageResult!.Status);
        Assert.IsTrue(triggered.GuidanceLinkageResult.VoiceResult!.IsQueued);
        Assert.AreEqual(HostAutopilotLinkageStatus.CommandPreparedNotExecuted,
            triggered.GuidanceLinkageResult.LinkageResult!.Status);
        Assert.AreEqual(1, rig.Audio.PendingCount);

        var deduped = rig.Automation.ObserveUserTelemetry(
            Telemetry(), AtcStation.Ground, "CN-APT-0001");
        Assert.IsTrue(deduped.GuidanceLinkageResult!.VoiceDeduplicated);
        Assert.AreEqual(1, rig.Audio.PendingCount);

        // Malformed telemetry triggers nothing.
        var malformed = rig.Automation.ObserveUserTelemetry(
            new BridgeTelemetryObservation(Process, 1, 1, "not json"));
        Assert.IsNull(malformed.GuidanceLinkageResult);
        Assert.AreEqual(1, rig.Audio.PendingCount);
    }

    [TestMethod]
    public void ChangedVector_ReregisterQueuesNewGuidance_IdenticalDedups()
    {
        var rig = Setup();
        rig.Coordinators.Linkage.EnableLinkage(OwnshipKey);
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));
        rig.Automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(1, rig.Audio.PendingCount);

        // Identical re-registration is the same issuance: deduplicated.
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));
        rig.Automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        Assert.IsTrue(rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!
            .VoiceDeduplicated);
        Assert.AreEqual(1, rig.Audio.PendingCount);

        // A changed vector is a new issuance and queues again.
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context(targetHeading: 270)));
        rig.Automation.ObserveTraffic(Snapshot(true, Target(8, "CES5678")));
        var changed = rig.Automation.LastGuidanceLinkageResult(OwnshipKey)!;
        Assert.IsFalse(changed.VoiceDeduplicated);
        Assert.IsTrue(changed.VoiceResult!.IsQueued);
        Assert.AreEqual(2, rig.Audio.PendingCount);
        Assert.AreEqual(270,
            changed.LinkageResult!.CoreResult!.Command!.TargetHeadingDegrees);
    }

    [TestMethod]
    public void Cleanup_DisconnectForgetAndExplicitClearDropContexts()
    {
        var rig = Setup();
        rig.Coordinators.Linkage.EnableLinkage(OwnshipKey);
        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));

        // Disconnect clears contexts and fingerprints; the operator
        // session itself remains, but nothing auto-runs afterwards.
        rig.Automation.ClearAutoAdmittedSessions();
        Assert.IsFalse(rig.Automation.HasGuidanceLinkageContext(OwnshipKey));
        Assert.IsNull(rig.Automation.LastGuidanceLinkageResult(OwnshipKey));
        var afterDisconnect = rig.Automation.ObserveTraffic(
            Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(0, afterDisconnect.GuidanceLinkageCheckCount);
        Assert.AreEqual(0, rig.Audio.PendingCount);

        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));
        rig.Automation.ForgetSession(OwnshipKey);
        Assert.IsFalse(rig.Automation.HasGuidanceLinkageContext(OwnshipKey));
        var afterForget = rig.Automation.ObserveTraffic(
            Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(0, afterForget.GuidanceLinkageCheckCount);
        Assert.AreEqual(0, rig.Audio.PendingCount);

        Assert.IsTrue(rig.Automation.RegisterGuidanceLinkageContext(
            OwnshipKey, Context()));
        Assert.IsTrue(rig.Automation.ClearGuidanceLinkageContext(OwnshipKey));
        Assert.IsFalse(rig.Automation.HasGuidanceLinkageContext(OwnshipKey));
        var afterClear = rig.Automation.ObserveTraffic(
            Snapshot(true, Target(8, "CES5678")));
        Assert.AreEqual(0, afterClear.GuidanceLinkageCheckCount);
        Assert.AreEqual(0, rig.Audio.PendingCount);
    }
}
