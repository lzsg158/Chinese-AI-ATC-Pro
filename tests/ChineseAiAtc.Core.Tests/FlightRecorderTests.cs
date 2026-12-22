using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FlightRecorderTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);

    private static Func<DateTimeOffset> TickingClock()
    {
        var current = Start;
        return () =>
        {
            var value = current;
            current = current.AddSeconds(10);
            return value;
        };
    }

    private static FlightRecordEventDraft Draft(
        string flightId = "flight-1",
        string callsign = "CCA1234",
        FlightRecordEventType type = FlightRecordEventType.StatusObserved,
        FlightPhase phase = FlightPhase.Cruise) =>
        new()
        {
            FlightId = flightId,
            Callsign = callsign,
            Type = type,
            Phase = phase,
            AltitudeFeet = type == FlightRecordEventType.StatusObserved ? 35000 : null
        };

    [TestMethod]
    public void Record_InvalidDraft_IsRejectedWithoutConsumingSequence()
    {
        var recorder = new FlightRecorder(TickingClock());
        Assert.ThrowsException<ArgumentException>(() =>
            recorder.Record(Draft(flightId: " ")));
        Assert.ThrowsException<ArgumentException>(() =>
            recorder.Record(Draft(callsign: "CCA 1234!")));
        Assert.ThrowsException<ArgumentException>(() =>
            recorder.Record(Draft() with { HeadingDegrees = 360 }));
        Assert.ThrowsException<ArgumentException>(() =>
            recorder.Record(Draft(type: FlightRecordEventType.PhaseChanged,
                phase: FlightPhase.Unknown)));
        Assert.ThrowsException<ArgumentException>(() =>
            recorder.Record(Draft(type: FlightRecordEventType.FrequencyChanged)
                with { ToFrequencyMHz = 999m }));

        var recorded = recorder.Record(Draft());
        Assert.AreEqual(1, recorded.Sequence);
        Assert.AreEqual(Start, recorded.TimestampUtc);
        Assert.AreEqual(TimeSpan.Zero, recorded.TimestampUtc.Offset);
    }

    [TestMethod]
    public void Record_SequencesAreMonotonicAndIsolatedPerFlight()
    {
        var recorder = new FlightRecorder(TickingClock());
        var first = recorder.Record(Draft());
        var other = recorder.Record(Draft(flightId: "flight-2", callsign: "CES5678"));
        var second = recorder.Record(Draft());

        Assert.AreEqual(1, first.Sequence);
        Assert.AreEqual(1, other.Sequence);
        Assert.AreEqual(2, second.Sequence);
        Assert.AreEqual(2, recorder.Snapshot("flight-1").Count);
        Assert.AreEqual(1, recorder.Snapshot("flight-2").Count);
        CollectionAssert.AreEqual(
            new[] { "flight-1", "flight-2" }, recorder.FlightIds.ToArray());

        Assert.ThrowsException<ArgumentException>(() =>
            recorder.Record(Draft(callsign: "CCA9999")));
    }

    [TestMethod]
    public void Record_AllEventCategories_KeepOnlyObservedValues()
    {
        var recorder = new FlightRecorder(TickingClock());
        recorder.Record(Draft(type: FlightRecordEventType.FlightStarted,
            phase: FlightPhase.Parked));
        var status = recorder.Record(Draft() with
        {
            GroundSpeedKnots = 450,
            IsOnGround = false
            // Heading/position intentionally missing: must stay missing.
        });
        recorder.Record(Draft(type: FlightRecordEventType.PhaseChanged,
            phase: FlightPhase.Descent) with { PreviousPhase = FlightPhase.Cruise });
        recorder.Record(Draft(type: FlightRecordEventType.RouteObserved) with
        {
            OriginAirportId = "CN-APT-0001",
            DestinationAirportId = "CN-APT-0002",
            NextWaypointId = "FIX-A"
        });
        recorder.Record(Draft(type: FlightRecordEventType.ControllerEvent) with
        {
            Station = AtcStation.Center,
            InstructionId = "ins-1",
            InstructionText = "下降到 3000 米"
        });
        recorder.Record(Draft(type: FlightRecordEventType.ReadbackEvent) with
        {
            ReadbackText = "下降到 3000 米，CCA1234",
            ReadbackStatus = ReadbackStatus.Correct
        });
        var frequency = recorder.Record(
            Draft(type: FlightRecordEventType.FrequencyChanged) with
            {
                FromStation = AtcStation.Center,
                ToStation = AtcStation.Approach,
                FromFrequencyMHz = 125.100m,
                ToFrequencyMHz = 120.300m,
                RadioUnit = RadioUnit.COM1
            });
        recorder.Record(Draft(type: FlightRecordEventType.FlightEnded,
            phase: FlightPhase.Landing));

        var events = recorder.Snapshot("flight-1");
        Assert.AreEqual(8, events.Count);
        CollectionAssert.AreEqual(
            Enumerable.Range(1, 8).Select(value => (long)value).ToArray(),
            events.Select(recordEvent => recordEvent.Sequence).ToArray());
        Assert.IsNull(status.HeadingDegrees);
        Assert.IsNull(status.LatitudeDegrees);
        Assert.AreEqual(120.300m, frequency.ToFrequencyMHz);

        var json = FlightRecordJson.Serialize(status);
        Assert.IsFalse(json.Contains("headingDegrees", StringComparison.Ordinal));
        Assert.IsFalse(json.Contains("latitudeDegrees", StringComparison.Ordinal));
    }

    [TestMethod]
    public void JsonlStore_WriteThenReload_RestoresFlightsAndContinuesSequence()
    {
        var root = Directory.CreateTempSubdirectory("atc-flight-record-").FullName;
        try
        {
            var path = Path.Combine(root, "nested", "flight-record.jsonl");
            var recorder = new FlightRecorder(
                TickingClock(), new JsonlFlightRecordStore(path));
            recorder.Record(Draft(type: FlightRecordEventType.FlightStarted,
                phase: FlightPhase.Parked));
            recorder.Record(Draft());
            recorder.Record(Draft(flightId: "flight-2", callsign: "CES5678"));

            var recovery = FlightRecordRecovery.Load(path);
            Assert.AreEqual(0, recovery.Issues.Count);
            Assert.AreEqual(2, recovery.Flights.Count);
            Assert.AreEqual(2, recovery.Flights["flight-1"].Events.Count);
            Assert.IsFalse(recovery.Flights["flight-1"].HasGaps);
            Assert.AreEqual(3, recovery.Flights["flight-1"].NextSequence);

            var restored = FlightRecorder.Restore(
                recovery,
                () => Start.AddHours(1),
                new JsonlFlightRecordStore(path));
            var next = restored.Record(Draft());
            Assert.AreEqual(3, next.Sequence);
            Assert.AreEqual(3, FlightRecordRecovery.Load(path)
                .Flights["flight-1"].Events.Count);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void Recovery_DuplicateSequence_KeepsFirstAndCountsDuplicate()
    {
        var root = Directory.CreateTempSubdirectory("atc-flight-record-").FullName;
        try
        {
            var path = Path.Combine(root, "flight-record.jsonl");
            var recorder = new FlightRecorder(
                TickingClock(), new JsonlFlightRecordStore(path));
            var first = recorder.Record(Draft());
            recorder.Record(Draft());
            // Append a conflicting duplicate of sequence 1.
            File.AppendAllText(path,
                FlightRecordJson.Serialize(first with { AltitudeFeet = 1000 }) + "\n");

            var recovery = FlightRecordRecovery.Load(path);
            var flight = recovery.Flights["flight-1"];
            Assert.AreEqual(2, flight.Events.Count);
            Assert.AreEqual(35000, flight.Events[0].AltitudeFeet);
            Assert.AreEqual(1, flight.DuplicateCount);
            Assert.IsTrue(recovery.Issues.Any(
                issue => issue.Code == "DUPLICATE_SEQUENCE"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void Recovery_SequenceGap_IsMarkedAndNeverFilled()
    {
        var root = Directory.CreateTempSubdirectory("atc-flight-record-").FullName;
        try
        {
            var path = Path.Combine(root, "flight-record.jsonl");
            var events = new[]
            {
                Event(sequence: 1), Event(sequence: 2), Event(sequence: 5)
            };
            File.WriteAllLines(path, events.Select(FlightRecordJson.Serialize));

            var recovery = FlightRecordRecovery.Load(path);
            var flight = recovery.Flights["flight-1"];
            Assert.AreEqual(3, flight.Events.Count);
            Assert.IsTrue(flight.HasGaps);
            Assert.AreEqual(1, flight.Gaps.Count);
            Assert.AreEqual(3, flight.Gaps[0].FromSequence);
            Assert.AreEqual(4, flight.Gaps[0].ToSequence);
            Assert.AreEqual(6, flight.NextSequence);
            Assert.IsFalse(flight.Events.Any(
                recordEvent => recordEvent.Sequence is 3 or 4));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void Recovery_MalformedAndInvalidLines_AreReportedAndSkipped()
    {
        var root = Directory.CreateTempSubdirectory("atc-flight-record-").FullName;
        try
        {
            var path = Path.Combine(root, "flight-record.jsonl");
            File.WriteAllLines(path,
            [
                FlightRecordJson.Serialize(Event(sequence: 1)),
                "{broken-json",
                FlightRecordJson.Serialize(Event(sequence: 2) with
                {
                    TimestampUtc = Start.ToOffset(TimeSpan.FromHours(8))
                }),
                FlightRecordJson.Serialize(Event(sequence: 2))
            ]);

            var recovery = FlightRecordRecovery.Load(path);
            Assert.AreEqual(2, recovery.Flights["flight-1"].Events.Count);
            Assert.AreEqual(2, recovery.Issues.Count);
            Assert.IsTrue(recovery.Issues.Any(issue => issue.Code == "MALFORMED_JSON"));
            Assert.IsTrue(recovery.Issues.Any(issue => issue.Code == "INVALID_EVENT"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class FailingStore : IFlightRecordStore
    {
        public bool Fail { get; set; } = true;

        public void Append(FlightRecordEvent recordEvent)
        {
            if (Fail)
                throw new IOException("synthetic write failure");
        }
    }

    [TestMethod]
    public void Record_WriteFailure_PropagatesAndPublishesNoEvent()
    {
        var store = new FailingStore();
        var recorder = new FlightRecorder(TickingClock(), store);

        var error = Assert.ThrowsException<IOException>(() => recorder.Record(Draft()));
        Assert.AreEqual("synthetic write failure", error.Message);
        Assert.AreEqual(0, recorder.Snapshot("flight-1").Count);

        store.Fail = false;
        var recorded = recorder.Record(Draft());
        // The failed write did not consume the sequence or fabricate an event.
        Assert.AreEqual(1, recorded.Sequence);
        Assert.AreEqual(1, recorder.Snapshot("flight-1").Count);
    }

    [TestMethod]
    public void Record_ClockGoingBackwards_IsRejected()
    {
        var times = new Queue<DateTimeOffset>(
            [Start.AddMinutes(5), Start]);
        var recorder = new FlightRecorder(() => times.Dequeue());
        recorder.Record(Draft());
        Assert.ThrowsException<InvalidOperationException>(() => recorder.Record(Draft()));
        Assert.AreEqual(1, recorder.Snapshot("flight-1").Count);
    }

    private static FlightRecordEvent Event(long sequence) =>
        new()
        {
            FlightId = "flight-1",
            Callsign = "CCA1234",
            Sequence = sequence,
            TimestampUtc = Start.AddSeconds(sequence * 10),
            Type = FlightRecordEventType.StatusObserved,
            Phase = FlightPhase.Cruise,
            AltitudeFeet = 35000
        };
}
