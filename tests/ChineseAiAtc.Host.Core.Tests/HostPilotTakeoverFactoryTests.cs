using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostPilotTakeoverFactoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 3, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void CreateDefaultWiresAllAutomaticCoordinatorsAndReleasesOnlyOnConfirmation()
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
        var audio = new GlobalAudioManager();
        var takeover = HostPilotTakeoverFactory.CreateDefault(workspace, audio, () => Now);

        var engaged = takeover.EngageTakeover("sim:user", "测试接管");
        Assert.AreEqual(HostPilotTakeoverStatus.TakeoverEngaged, engaged.Status);
        Assert.AreEqual(5, engaged.IntegratedCoordinators.Count);
        Assert.AreEqual(0, engaged.NotIntegratedCoordinators.Count);
        Assert.IsTrue(takeover.IsTakeoverActive("sim:user"));
        Assert.AreEqual(0, audio.PendingCount);

        var refused = takeover.ReleaseTakeover("sim:user", explicitPilotConfirmation: false);
        Assert.AreEqual(HostPilotTakeoverStatus.Rejected, refused.Status);
        Assert.IsTrue(takeover.IsTakeoverActive("sim:user"));

        var released = takeover.ReleaseTakeover("sim:user", explicitPilotConfirmation: true);
        Assert.AreEqual(HostPilotTakeoverStatus.TakeoverReleased, released.Status);
        Assert.IsFalse(takeover.IsTakeoverActive("sim:user"));
    }
}
