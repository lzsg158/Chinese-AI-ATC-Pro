using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FlightRecordCrewEventTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);

    private static Func<DateTimeOffset> TickingClock()
    {
        var current = Start;
        return () =>
        {
            var value = current;
            current = current.AddSeconds(30);
            return value;
        };
    }

    [TestMethod]
    public void CopilotAndCabinEvents_RecordRoleSourceAndUtcTimestamp()
    {
        var recorder = new FlightRecorder(TickingClock());
        var copilot = recorder.RecordCopilotEvent(
            "flight-1", "CCA1234", FlightPhase.Climb,
            FlightRecordEventSource.Checklist,
            crewEventCode: "after-takeoff-checklist");
        var cabin = recorder.RecordCabinEvent(
            "flight-1", "CCA1234", FlightPhase.Climb,
            FlightRecordEventSource.CabinInterphone,
            crewEventCode: "cabin-ready",
            eventText: "客舱准备完毕");

        Assert.AreEqual(FlightRecordEventType.CopilotEvent, copilot.Type);
        Assert.AreEqual(FlightRecordActorRole.Copilot, copilot.ActorRole);
        Assert.AreEqual(FlightRecordEventSource.Checklist, copilot.EventSource);
        Assert.IsNull(copilot.EventText);
        Assert.AreEqual(Start, copilot.TimestampUtc);
        Assert.AreEqual(TimeSpan.Zero, copilot.TimestampUtc.Offset);
        Assert.AreEqual(FlightRecordEventType.CabinEvent, cabin.Type);
        Assert.AreEqual(FlightRecordActorRole.CabinCrew, cabin.ActorRole);
        Assert.AreEqual(Start.AddSeconds(30), cabin.TimestampUtc);
    }

    [TestMethod]
    public void CrewEvents_SharePerFlightSequenceAndSortWithOtherEvents()
    {
        var recorder = new FlightRecorder(TickingClock());
        recorder.Record(new FlightRecordEventDraft
        {
            FlightId = "flight-1",
            Callsign = "CCA1234",
            Type = FlightRecordEventType.StatusObserved,
            Phase = FlightPhase.Cruise,
            AltitudeFeet = 35000
        });
        recorder.RecordCopilotEvent(
            "flight-1", "CCA1234", FlightPhase.Cruise,
            FlightRecordEventSource.ManualEntry, crewEventCode: "fuel-check");
        recorder.RecordCabinEvent(
            "flight-1", "CCA1234", FlightPhase.Cruise,
            FlightRecordEventSource.Announcement, eventText: "巡航广播");
        recorder.RecordCopilotEvent(
            "flight-2", "CES5678", FlightPhase.Cruise,
            FlightRecordEventSource.Checklist, crewEventCode: "cruise-checklist");

        var events = recorder.Snapshot("flight-1");
        CollectionAssert.AreEqual(
            new long[] { 1, 2, 3 },
            events.Select(recordEvent => recordEvent.Sequence).ToArray());
        CollectionAssert.AreEqual(
            events.OrderBy(recordEvent => recordEvent.TimestampUtc)
                .Select(recordEvent => recordEvent.Sequence).ToArray(),
            events.Select(recordEvent => recordEvent.Sequence).ToArray());
        Assert.AreEqual(1, recorder.Snapshot("flight-2")[0].Sequence);
    }

    [TestMethod]
    public void CrewEvents_MissingRoleSourceOrObservation_AreRejected()
    {
        var recorder = new FlightRecorder(TickingClock());
        // Missing role/source/code are never inferred or fabricated.
        Assert.ThrowsException<ArgumentException>(() => recorder.Record(
            new FlightRecordEventDraft
            {
                FlightId = "flight-1",
                Callsign = "CCA1234",
                Type = FlightRecordEventType.CopilotEvent,
                Phase = FlightPhase.Cruise,
                CrewEventCode = "fuel-check"
            }));
        Assert.ThrowsException<ArgumentException>(() =>
            recorder.RecordCopilotEvent(
                "flight-1", "CCA1234", FlightPhase.Cruise,
                FlightRecordEventSource.Unknown, crewEventCode: "fuel-check"));
        Assert.ThrowsException<ArgumentException>(() =>
            recorder.RecordCopilotEvent(
                "flight-1", "CCA1234", FlightPhase.Cruise,
                FlightRecordEventSource.Checklist));
        // Wrong role for a cabin event is rejected by validation.
        var wrongRole = FlightRecordCrewEvents.Cabin(
            "flight-1", "CCA1234", FlightPhase.Cruise,
            FlightRecordEventSource.CabinInterphone, crewEventCode: "cabin-ready")
            with { ActorRole = FlightRecordActorRole.Copilot };
        Assert.ThrowsException<ArgumentException>(() => recorder.Record(wrongRole));
        Assert.AreEqual(0, recorder.Snapshot("flight-1").Count);
    }

    [TestMethod]
    public void CrewEvents_InvalidClockTime_IsNotFabricated()
    {
        var nonUtc = new FlightRecorder(
            () => Start.ToOffset(TimeSpan.FromHours(8)));
        Assert.ThrowsException<InvalidOperationException>(() =>
            nonUtc.RecordCopilotEvent(
                "flight-1", "CCA1234", FlightPhase.Cruise,
                FlightRecordEventSource.Checklist, crewEventCode: "fuel-check"));
        Assert.AreEqual(0, nonUtc.Snapshot("flight-1").Count);

        // A stored event with a missing/default timestamp fails validation.
        var missingTime = new FlightRecordEvent
        {
            FlightId = "flight-1",
            Callsign = "CCA1234",
            Sequence = 1,
            Type = FlightRecordEventType.CabinEvent,
            Phase = FlightPhase.Cruise,
            ActorRole = FlightRecordActorRole.CabinCrew,
            EventSource = FlightRecordEventSource.Announcement,
            CrewEventCode = "boarding-complete"
        };
        Assert.IsTrue(FlightRecordEventValidator.Validate(missingTime)
            .Any(issue => issue.Code == "TIMESTAMP_INVALID"));
    }

    [TestMethod]
    public void Jsonl_CrewEventsRoundTrip_AndOldRecordsStillLoad()
    {
        var root = Directory.CreateTempSubdirectory("atc-crew-record-").FullName;
        try
        {
            var path = Path.Combine(root, "flight-record.jsonl");
            // Pre-R15.02 record: no crew fields at all.
            File.WriteAllText(path,
                "{\"schemaVersion\":1,\"flightId\":\"flight-1\"," +
                "\"callsign\":\"CCA1234\",\"sequence\":1," +
                "\"timestampUtc\":\"2026-12-23T00:00:00+00:00\"," +
                "\"type\":\"statusObserved\",\"phase\":\"cruise\"," +
                "\"altitudeFeet\":35000}\n");

            var recovery = FlightRecordRecovery.Load(path);
            Assert.AreEqual(0, recovery.Issues.Count);
            var old = recovery.Flights["flight-1"].Events[0];
            Assert.IsNull(old.ActorRole);
            Assert.IsNull(old.EventSource);

            var recorder = FlightRecorder.Restore(
                recovery,
                TickingClock(),
                new JsonlFlightRecordStore(path));
            var copilot = recorder.RecordCopilotEvent(
                "flight-1", "CCA1234", FlightPhase.Descent,
                FlightRecordEventSource.Checklist,
                crewEventCode: "descent-checklist");
            var cabin = recorder.RecordCabinEvent(
                "flight-1", "CCA1234", FlightPhase.Descent,
                FlightRecordEventSource.CabinInterphone,
                crewEventCode: "cabin-secured");
            Assert.AreEqual(2, copilot.Sequence);
            Assert.AreEqual(3, cabin.Sequence);

            var reloaded = FlightRecordRecovery.Load(path);
            Assert.AreEqual(0, reloaded.Issues.Count);
            var events = reloaded.Flights["flight-1"].Events;
            Assert.AreEqual(3, events.Count);
            Assert.AreEqual(FlightRecordEventType.CopilotEvent, events[1].Type);
            Assert.AreEqual("descent-checklist", events[1].CrewEventCode);
            Assert.AreEqual(FlightRecordActorRole.CabinCrew, events[2].ActorRole);
            Assert.IsNull(events[2].EventText);

            var archive = new FlightRecordArchive(root);
            var crewOnly = archive.Search(new FlightRecordQuery
            {
                Types =
                [
                    FlightRecordEventType.CopilotEvent,
                    FlightRecordEventType.CabinEvent
                ]
            });
            Assert.AreEqual(2, crewOnly.Events.Count);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
