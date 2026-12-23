using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// MOD-07 / V07 entry-level integration: sessions through the real
// HostSessionWorkspace entry, linkage through
// HostAutopilotLinkageCoordinator; Core evaluator never newed here.
[TestClass]
public sealed class HostAutopilotLinkageTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);

    private static HostAutopilotLinkageCoordinator Setup()
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1",
            AircraftKey = "sim:user",
            SessionId = "session-1",
            Callsign = "国航1234",
            Phase = FlightPhase.Approach,
            Station = AtcStation.Approach,
            AirportRecordId = "CN-APT-0001",
            UpdatedAt = Now
        });
        return new HostAutopilotLinkageCoordinator(workspace, clock: () => Now);
    }

    private static HostAutopilotLinkageUpdate Update(
        string callsign = "国航1234", DateTimeOffset? observed = null) => new()
        {
            ObservedAtUtc = observed ?? Now.AddSeconds(-5),
            Vector = new RadarVectorRequest
            {
                Callsign = callsign,
                CurrentHeadingDegrees = 90,
                CurrentAltitudeMeters = 3000,
                Components =
                [
                    new RadarVectorComponent
                    {
                        Kind = RadarVectorComponentKind.TurnRightToHeading, Value = 180
                    }
                ]
            }
        };

    [TestMethod]
    public void DefaultOffExplicitEnablePreparesUnexecutedCommand()
    {
        var coordinator = Setup();
        Assert.AreEqual(AutopilotLinkageState.Disabled,
            coordinator.GetLinkageState("sim:user"));
        var off = coordinator.EvaluateLinkage("sim:user", Update());
        Assert.AreEqual(HostAutopilotLinkageStatus.DisabledNotLinked, off.Status);
        Assert.IsNull(off.CoreResult!.Command);

        var enabled = coordinator.EnableLinkage("sim:user");
        Assert.AreEqual(HostAutopilotLinkageStatus.LinkageEnabled, enabled.Status);
        Assert.IsFalse(enabled.ActuallyExecuted);
        var on = coordinator.EvaluateLinkage("sim:user", Update());
        Assert.AreEqual(HostAutopilotLinkageStatus.CommandPreparedNotExecuted, on.Status);
        Assert.IsFalse(on.ActuallyExecuted);
        Assert.AreEqual(180, on.CoreResult!.Command!.TargetHeadingDegrees);
        StringAssert.Contains(on.Message, "未执行");
    }

    [TestMethod]
    public void ManualControlAndTakeoverDisengageUntilExplicitReenable()
    {
        var coordinator = Setup();
        coordinator.EnableLinkage("sim:user");
        var manual = coordinator.NotifyManualControl("sim:user");
        Assert.AreEqual(HostAutopilotLinkageStatus.DisengagedByPilot, manual.Status);
        Assert.AreEqual(HostAutopilotLinkageStatus.DisabledNotLinked,
            coordinator.EvaluateLinkage("sim:user", Update()).Status);

        coordinator.EnableLinkage("sim:user");
        coordinator.SetPilotTakeover("sim:user", true);
        Assert.AreEqual(AutopilotLinkageState.DisengagedByPilot,
            coordinator.GetLinkageState("sim:user"));
        Assert.AreEqual(HostAutopilotLinkageStatus.Rejected,
            coordinator.EnableLinkage("sim:user").Status);
        coordinator.SetPilotTakeover("sim:user", false);
        // Release never re-enables linkage by itself.
        Assert.AreEqual(HostAutopilotLinkageStatus.DisabledNotLinked,
            coordinator.EvaluateLinkage("sim:user", Update()).Status);
        coordinator.EnableLinkage("sim:user");
        Assert.AreEqual(HostAutopilotLinkageStatus.CommandPreparedNotExecuted,
            coordinator.EvaluateLinkage("sim:user", Update()).Status);
    }

    [TestMethod]
    public void UntrustedWrongCallsignStaleAndMissingSessionRejected()
    {
        var coordinator = Setup();
        coordinator.EnableLinkage("sim:user");
        Assert.AreEqual(HostAutopilotLinkageStatus.Rejected, coordinator.EvaluateLinkage(
            "sim:user", Update(), AircraftObservationTrust.Unknown).Status);
        Assert.AreEqual(HostAutopilotLinkageStatus.Rejected, coordinator.EvaluateLinkage(
            "sim:user", Update(callsign: "东航9999")).Status);
        Assert.AreEqual(HostAutopilotLinkageStatus.Rejected, coordinator.EvaluateLinkage(
            "sim:user", Update(observed: Now.AddSeconds(-60))).Status);
        Assert.AreEqual(HostAutopilotLinkageStatus.Rejected,
            coordinator.EvaluateLinkage("sim:nobody", Update()).Status);
        Assert.AreEqual(HostAutopilotLinkageStatus.Rejected,
            coordinator.EnableLinkage("sim:nobody").Status);
        Assert.AreEqual(HostAutopilotLinkageStatus.Rejected,
            coordinator.EnableLinkage(null).Status);
    }
}
