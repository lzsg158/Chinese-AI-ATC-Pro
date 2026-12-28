using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// MOD-10 entry-level integration through HostSessionWorkspace +
// HostTaxiGuidanceCoordinator; Core evaluator never newed here.
[TestClass]
public sealed class HostTaxiGuidanceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);

    private static HostTaxiGuidanceCoordinator Setup()
    {
        var workspace = new HostSessionWorkspace();
        workspace.RestoreAircraft(new FlightIdentityRecord
        {
            FlightId = "flight-1", AircraftKey = "sim:user", SessionId = "session-1",
            Callsign = "国航1234", Phase = FlightPhase.Taxi, Station = AtcStation.Ground,
            AirportRecordId = "CN-APT-0001", UpdatedAt = Now
        });
        return new HostTaxiGuidanceCoordinator(workspace, clock: () => Now);
    }

    private static HostTaxiGuidanceUpdate Update() => new()
    {
        AirportRecordId = "CN-APT-0001", RouteSetComplete = true,
        Position = new TaxiPositionRecord
        {
            AircraftId = "sim:user", AirportRecordId = "CN-APT-0001",
            EastMm = 0, NorthMm = 0, HeadingDegrees = 90,
            Source = RunwayEvidenceSources.TrustedSimulator,
            ObservedAtUtc = Now.AddSeconds(-5)
        },
        RouteNodes =
        [
            new TaxiGuidanceNode { NodeId = "n1", EastMm = 0, NorthMm = 0, TaxiwayName = "A", Stop = TaxiStop.Normal },
            new TaxiGuidanceNode { NodeId = "n2", EastMm = 100_000, NorthMm = 0, TaxiwayName = "A", Stop = TaxiStop.HoldShort }
        ]
    };

    [TestMethod]
    public void GuidanceThroughHostEntryNotDisplayed()
    {
        var coordinator = Setup();
        var r = coordinator.ObserveTaxiGuidance("sim:user", Update());
        Assert.AreEqual(HostTaxiGuidanceStatus.Guided, r.Status);
        Assert.IsTrue(r.Guidance!.HoldShortAhead);
        Assert.IsFalse(r.Guidance.ActuallyDisplayed);
        StringAssert.Contains(r.Message, "不是滑行许可");
    }

    [TestMethod]
    public void SkippedHoldShortRequiresExplicitConfirmation()
    {
        var coordinator = Setup();
        var baseUpdate = Update();
        var route = baseUpdate.RouteNodes!.Append(new TaxiGuidanceNode
        {
            NodeId = "n3", EastMm = 200_000, NorthMm = 0,
            TaxiwayName = "B", Stop = TaxiStop.Normal
        }).ToArray();
        var beyond = baseUpdate with
        {
            Position = baseUpdate.Position! with { EastMm = 150_000, NorthMm = 0 },
            RouteNodes = route
        };

        Assert.AreEqual(HostTaxiGuidanceStatus.Rejected,
            coordinator.ObserveTaxiGuidance("sim:user", beyond).Status);

        var confirmed = beyond with { ConfirmedNodeIds = ["n2"] };
        var accepted = coordinator.ObserveTaxiGuidance("sim:user", confirmed);
        Assert.AreEqual(HostTaxiGuidanceStatus.Guided, accepted.Status);
        Assert.AreEqual("n3", accepted.Guidance!.NextNodeId);
    }

    [TestMethod]
    public void TakeoverStopsAutomaticManualWorksStaleRejected()
    {
        var coordinator = Setup();
        coordinator.SetPilotTakeover("sim:user", true);
        Assert.AreEqual(HostTaxiGuidanceStatus.Rejected,
            coordinator.ObserveTaxiGuidance("sim:user", Update()).Status);
        Assert.AreEqual(HostTaxiGuidanceStatus.ManualGuided,
            coordinator.RequestManualTaxiGuidance("sim:user", Update()).Status);
        var stale = Update() with
        {
            Position = Update().Position! with { ObservedAtUtc = Now.AddMinutes(-5) }
        };
        Assert.AreEqual(HostTaxiGuidanceStatus.Rejected,
            coordinator.RequestManualTaxiGuidance("sim:user", stale).Status);
        Assert.AreEqual(HostTaxiGuidanceStatus.Rejected,
            coordinator.ObserveTaxiGuidance(" ", Update()).Status);
    }
}
