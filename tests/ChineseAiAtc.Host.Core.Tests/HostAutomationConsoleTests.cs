using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAutomationConsoleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 5, 0, 0, TimeSpan.Zero);

    private static (HostSessionWorkspace Workspace, HostAutomationCoordinators Set,
        HostAutomationConsoleWorkspace Console) Setup(FlightPhase phase = FlightPhase.Approach)
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1",
            AircraftKey = "sim:user",
            SessionId = "session-1",
            Callsign = "国航1234",
            Phase = phase,
            Station = AtcStation.Approach,
            AirportRecordId = "CN-APT-0001",
            UpdatedAt = Now
        });
        var set = HostPilotTakeoverFactory.CreateDefaultSet(
            workspace, new GlobalAudioManager(), () => Now);
        return (workspace, set, new HostAutomationConsoleWorkspace(set));
    }

    [TestMethod]
    public void EnableAndDisableUseTheSharedLinkageCoordinator()
    {
        var (_, set, console) = Setup();
        var enable = console.Execute(
            "sim:user", HostAutomationConsoleAction.AutopilotEnable, false, null);
        Assert.IsTrue(enable.Processed);
        Assert.IsTrue(enable.Output.Contains("LinkageEnabled", StringComparison.Ordinal));
        Assert.AreEqual(AutopilotLinkageState.Enabled, set.Linkage.GetLinkageState("sim:user"));

        var disable = console.Execute(
            "sim:user", HostAutomationConsoleAction.AutopilotDisable, false, null);
        Assert.IsTrue(disable.Processed);
        Assert.IsTrue(disable.Output.Contains("LinkageDisabled", StringComparison.Ordinal));
        Assert.AreEqual(AutopilotLinkageState.Disabled, set.Linkage.GetLinkageState("sim:user"));
    }

    [TestMethod]
    public void ManualControlDisengagesLinkageThroughTheConsole()
    {
        var (_, set, console) = Setup();
        console.Execute("sim:user", HostAutomationConsoleAction.AutopilotEnable, false, null);

        var result = console.Execute(
            "sim:user", HostAutomationConsoleAction.AutopilotManualControl, false, null);

        Assert.IsTrue(result.Processed);
        Assert.IsTrue(result.Output.Contains("DisengagedByPilot", StringComparison.Ordinal));
        Assert.AreEqual(
            AutopilotLinkageState.DisengagedByPilot,
            set.Linkage.GetLinkageState("sim:user"));
    }

    [TestMethod]
    public void TapkeoverBlocksTheSharedLinkageEnable()
    {
        var (_, set, console) = Setup();
        var engage = set.Takeover.EngageTakeover("sim:user", "测试接管");
        Assert.IsTrue(engage.IsTakeoverActive);

        var result = console.Execute(
            "sim:user", HostAutomationConsoleAction.AutopilotEnable, false, null);

        Assert.IsTrue(result.Processed);
        Assert.IsTrue(result.Output.Contains("Rejected", StringComparison.Ordinal));
        Assert.IsTrue(result.Message.Contains("接管", StringComparison.Ordinal));
    }

    [TestMethod]
    public void InvalidJsonIsReportedWithoutCallingACoordinator()
    {
        var (_, _, console) = Setup();
        var result = console.Execute(
            "sim:user", HostAutomationConsoleAction.VoiceGuidance, false, "{not json");

        Assert.IsFalse(result.Processed);
        Assert.IsTrue(result.Message.Contains("JSON", StringComparison.Ordinal));
        Assert.AreEqual(string.Empty, result.Output);
    }

    [TestMethod]
    public void MissingSessionIsRejectedByTheCoordinatorAsAProcessedResult()
    {
        var (_, _, console) = Setup();
        var result = console.Execute(
            "missing", HostAutomationConsoleAction.AutopilotEnable, false, null);

        Assert.IsTrue(result.Processed);
        Assert.IsTrue(result.Output.Contains("Rejected", StringComparison.Ordinal));
        Assert.IsTrue(result.Message.Contains("未找到航空器会话", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ManualGoAroundUsesTheExistingPhaseTransition()
    {
        var (workspace, _, console) = Setup(FlightPhase.Approach);
        var result = console.Execute(
            "sim:user", HostAutomationConsoleAction.ApproachManualGoAround, false, null);

        Assert.IsTrue(result.Processed);
        Assert.IsTrue(result.Output.Contains("ManualGoAroundApplied", StringComparison.Ordinal));
        Assert.AreEqual(
            FlightPhase.GoAround,
            workspace.GetSummary("sim:user")!.CurrentFlightPhase);
    }
}
