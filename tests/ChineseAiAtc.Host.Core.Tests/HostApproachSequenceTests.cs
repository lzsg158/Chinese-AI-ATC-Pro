using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

// MOD-06 / V06 entry-level integration: sessions through the real
// HostSessionWorkspace entry, sequencing through
// HostApproachSequenceCoordinator; Core evaluator never newed here.
[TestClass]
public sealed class HostApproachSequenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 5, 0, 0, TimeSpan.Zero);

    private static (HostSessionWorkspace Workspace, HostApproachSequenceCoordinator Coordinator) Setup()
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
        return (workspace, new HostApproachSequenceCoordinator(workspace, clock: () => Now));
    }

    private static RunwayApproachTrafficRecord Record(string id, double eta) => new()
    {
        AircraftId = id,
        AirportRecordId = "CN-APT-0001",
        RunwayDesignator = "18L",
        EstimatedSecondsToTouchdown = eta,
        Source = RunwayEvidenceSources.TrustedSimulator,
        ObservedAtUtc = Now.AddSeconds(-5)
    };

    private static HostApproachSequenceUpdate Update(params RunwayApproachTrafficRecord[] records) => new()
    {
        AirportRecordId = "CN-APT-0001",
        RunwayDesignator = "18L",
        Approaches = records,
        ApproachSetComplete = true
    };

    [TestMethod]
    public void AutomaticSequenceThroughHostEntryOrdersAndAudits()
    {
        var (_, coordinator) = Setup();
        var result = coordinator.ObserveApproachSequence("sim:user",
            Update(Record("sim:b", 500), Record("sim:user", 300)));
        Assert.AreEqual(HostApproachSequenceStatus.Sequenced, result.Status);
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual("sim:user", result.Evaluation!.Entries[0].AircraftId);
        StringAssert.Contains(result.Message, "不是着陆许可");
        Assert.IsTrue(coordinator.AuditEvents.Any(e => e.Kind == "ApproachSequence"));
    }

    [TestMethod]
    public void ConflictSequenceIsNotAcceptedAndCarriesDelayAdvice()
    {
        var (_, coordinator) = Setup();
        var result = coordinator.ObserveApproachSequence("sim:user",
            Update(Record("sim:user", 300), Record("sim:b", 340)));
        Assert.AreEqual(HostApproachSequenceStatus.SequencedWithConflicts, result.Status);
        Assert.IsFalse(result.IsAccepted);
        Assert.AreEqual(50, result.Evaluation!.Entries[1].SuggestedDelaySeconds);
    }

    [TestMethod]
    public void PilotTakeoverStopsAutomaticButManualStillWorks()
    {
        var (_, coordinator) = Setup();
        coordinator.SetPilotTakeover("sim:user", true);
        var automatic = coordinator.ObserveApproachSequence("sim:user",
            Update(Record("sim:user", 300)));
        Assert.AreEqual(HostApproachSequenceStatus.Rejected, automatic.Status);
        var manual = coordinator.RequestManualApproachSequence("sim:user",
            Update(Record("sim:user", 300)));
        Assert.AreEqual(HostApproachSequenceStatus.ManualSequenced, manual.Status);
    }

    [TestMethod]
    public void NullKeyUnknownSessionAndUntrustedTrustRejectedWithoutThrowing()
    {
        var (_, coordinator) = Setup();
        Assert.AreEqual(HostApproachSequenceStatus.Rejected,
            coordinator.ObserveApproachSequence(null, Update(Record("sim:user", 300))).Status);
        Assert.AreEqual(HostApproachSequenceStatus.Rejected,
            coordinator.ObserveApproachSequence("sim:ghost", Update(Record("sim:user", 300))).Status);
        Assert.AreEqual(HostApproachSequenceStatus.Rejected,
            coordinator.ObserveApproachSequence("sim:user", Update(Record("sim:user", 300)),
                AircraftObservationTrust.Unknown).Status);
        Assert.ThrowsException<ArgumentException>(() => coordinator.SetPilotTakeover(" ", true));
    }
}
