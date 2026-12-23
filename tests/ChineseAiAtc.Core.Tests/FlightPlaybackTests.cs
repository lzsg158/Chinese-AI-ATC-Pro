using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FlightPlaybackTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);

    private static FlightRecordEvent Event(
        long sequence, int minutes,
        FlightRecordEventType type = FlightRecordEventType.StatusObserved,
        FlightPhase phase = FlightPhase.Cruise) =>
        new()
        {
            FlightId = "flight-1",
            Callsign = "CCA1234",
            Sequence = sequence,
            TimestampUtc = Start.AddMinutes(minutes),
            Type = type,
            Phase = phase
        };

    private static List<FlightRecordEvent> Sample() =>
    [
        Event(1, 0, FlightRecordEventType.FlightStarted, FlightPhase.Parked) with
        {
            OriginAirportId = "CN-APT-0001",
            DestinationAirportId = "CN-APT-0002",
            LatitudeDegrees = 30.0,
            LongitudeDegrees = 120.0,
            IsOnGround = true
        },
        Event(2, 10) with
        {
            AltitudeFeet = 10000,
            HeadingDegrees = 90,
            LatitudeDegrees = 30.1,
            LongitudeDegrees = 120.1,
            IsOnGround = false
        },
        Event(3, 20, FlightRecordEventType.ControllerEvent) with
        {
            Station = AtcStation.Center,
            InstructionText = "爬升到 9000 米"
        },
        Event(4, 20, FlightRecordEventType.ReadbackEvent) with
        {
            ReadbackText = "爬升到 9000 米，CCA1234",
            ReadbackStatus = ReadbackStatus.Correct
        },
        Event(5, 30) with { AltitudeFeet = 30000 },
        Event(6, 40, FlightRecordEventType.FrequencyChanged) with
        {
            FromStation = AtcStation.Center,
            ToStation = AtcStation.Approach,
            ToFrequencyMHz = 120.300m,
            RadioUnit = RadioUnit.COM1
        },
        Event(7, 50, FlightRecordEventType.FlightEnded, FlightPhase.Landing)
    ];

    private static FlightPlaybackPlayer Player() =>
        new(new FlightPlaybackTimeline(Sample()));

    [TestMethod]
    public void PauseAndResume_OnlyReplayClockMoves()
    {
        var player = Player();
        Assert.AreEqual(FlightPlaybackState.Paused, player.State);
        player.Advance(TimeSpan.FromMinutes(5));
        Assert.AreEqual(Start, player.PositionUtc);

        player.Play();
        player.Advance(TimeSpan.FromMinutes(5));
        Assert.AreEqual(Start.AddMinutes(5), player.PositionUtc);
        player.Pause();
        player.Advance(TimeSpan.FromMinutes(5));
        Assert.AreEqual(Start.AddMinutes(5), player.PositionUtc);
        player.Play();
        player.Advance(TimeSpan.FromMinutes(5));
        Assert.AreEqual(Start.AddMinutes(10), player.PositionUtc);
    }

    [TestMethod]
    public void Seek_ToPastAndEnd_RebuildsWithoutStaleFrame()
    {
        var player = Player();
        player.SeekToEnd();
        var end = player.Snapshot();
        Assert.AreEqual(FlightPlaybackState.Ended, player.State);
        Assert.AreEqual(30000, end.FlightState.AltitudeFeet);
        Assert.AreEqual(120.300m, end.FlightState.FrequencyMHz);
        Assert.AreEqual(7, end.AppliedEventCount);

        player.Seek(Start.AddMinutes(10));
        var past = player.Snapshot();
        Assert.AreEqual(FlightPlaybackState.Paused, player.State);
        Assert.AreEqual(10000, past.FlightState.AltitudeFeet);
        Assert.IsNull(past.FlightState.FrequencyMHz);
        Assert.IsNull(past.FlightState.LastInstructionText);
        Assert.AreEqual(2, past.AppliedEventCount);
        Assert.AreEqual(2, past.Track.Count);
        Assert.AreEqual(0, past.Messages.Count);

        player.Seek(Start.AddHours(-1));
        Assert.AreEqual(Start, player.PositionUtc);
        player.Seek(Start.AddHours(5));
        Assert.AreEqual(Start.AddMinutes(50), player.PositionUtc);
        Assert.IsTrue(player.IsAtEnd);
    }

    [TestMethod]
    public void Speed_ChangesAdvanceRateAndValidatesRange()
    {
        var player = Player();
        player.SetSpeed(4);
        player.Play();
        player.Advance(TimeSpan.FromMinutes(5));
        Assert.AreEqual(Start.AddMinutes(20), player.PositionUtc);
        player.SetSpeed(0.5);
        player.Advance(TimeSpan.FromMinutes(10));
        Assert.AreEqual(Start.AddMinutes(25), player.PositionUtc);

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => player.SetSpeed(0));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => player.SetSpeed(100));
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => player.SetSpeed(double.NaN));
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => player.Advance(TimeSpan.FromSeconds(-1)));
        Assert.ThrowsException<ArgumentException>(
            () => player.Seek(Start.ToOffset(TimeSpan.FromHours(8))));
    }

    [TestMethod]
    public void DuplicateTimestamps_ApplyInSequenceOrder()
    {
        var player = Player();
        player.Seek(Start.AddMinutes(20));
        var frame = player.Snapshot();
        Assert.AreEqual(4, frame.AppliedEventCount);
        Assert.AreEqual(4, frame.CurrentEvent!.Sequence);
        CollectionAssert.AreEqual(
            new[] { "爬升到 9000 米", "爬升到 9000 米，CCA1234" },
            frame.Messages.Select(message => message.Text).ToArray());
    }

    [TestMethod]
    public void Snapshot_TrackTextAndLogStayInSync()
    {
        var player = Player();
        player.Seek(Start.AddMinutes(30));
        var frame = player.Snapshot();
        Assert.AreEqual(5, frame.EventLog.Count);
        Assert.AreEqual(2, frame.Track.Count);
        Assert.AreEqual(30.1, frame.Track[1].LatitudeDegrees);
        Assert.AreEqual(2, frame.Messages.Count);
        Assert.AreEqual(FlightPlaybackTextKind.Instruction, frame.Messages[0].Kind);
        Assert.AreEqual(FlightPlaybackTextKind.Readback, frame.Messages[1].Kind);
        Assert.AreEqual("CN-APT-0001", frame.FlightState.OriginAirportId);
        Assert.AreEqual(AtcStation.Center, frame.FlightState.Station);
        Assert.AreEqual(ReadbackStatus.Correct, frame.FlightState.LastReadbackStatus);
        // Unobserved values stay missing, never interpolated.
        Assert.IsNull(frame.FlightState.IndicatedAirspeedKnots);
    }

    [TestMethod]
    public void SequenceGap_IsBreakpointAndNeverFilled()
    {
        var events = new[]
        {
            Event(1, 0) with { AltitudeFeet = 1000 },
            Event(2, 10) with { AltitudeFeet = 2000 },
            Event(5, 40) with { AltitudeFeet = 5000 }
        };
        var player = new FlightPlaybackPlayer(new FlightPlaybackTimeline(events));
        Assert.AreEqual(1, player.Timeline.Breakpoints.Count);
        Assert.AreEqual(3, player.Timeline.Breakpoints[0].FromSequence);
        Assert.AreEqual(4, player.Timeline.Breakpoints[0].ToSequence);

        player.Seek(Start.AddMinutes(25));
        var inGap = player.Snapshot();
        Assert.IsTrue(inGap.InBreakpoint);
        Assert.AreEqual(2, inGap.AppliedEventCount);
        Assert.AreEqual(2000, inGap.FlightState.AltitudeFeet);

        player.Seek(Start.AddMinutes(40));
        var after = player.Snapshot();
        Assert.IsFalse(after.InBreakpoint);
        Assert.AreEqual(3, after.AppliedEventCount);
        Assert.IsFalse(after.EventLog.Any(e => e.Sequence is 3 or 4));
    }

    [TestMethod]
    public void EmptyRecord_PlayerIsEndedWithEmptyFrame()
    {
        var player = new FlightPlaybackPlayer(
            new FlightPlaybackTimeline(Array.Empty<FlightRecordEvent>()));
        Assert.AreEqual(FlightPlaybackState.Ended, player.State);
        Assert.IsNull(player.PositionUtc);
        player.Play();
        player.Advance(TimeSpan.FromMinutes(1));
        var frame = player.Snapshot();
        Assert.AreEqual(0, frame.AppliedEventCount);
        Assert.IsTrue(frame.IsAtEnd);
        Assert.IsNull(frame.FlightState.AltitudeFeet);
    }

    [TestMethod]
    public void IllegalInput_IsRejected()
    {
        Assert.ThrowsException<ArgumentException>(() =>
            new FlightPlaybackTimeline(
                [Event(1, 0), Event(2, 10) with { FlightId = "flight-2" }]));
        Assert.ThrowsException<ArgumentException>(() =>
            new FlightPlaybackTimeline([Event(1, 0), Event(1, 10)]));
        Assert.ThrowsException<ArgumentException>(() =>
            new FlightPlaybackTimeline(
                [Event(1, 0) with { TimestampUtc = default }]));
        Assert.ThrowsException<ArgumentNullException>(() =>
            new FlightPlaybackTimeline(null!));
        Assert.ThrowsException<ArgumentNullException>(() =>
            new FlightPlaybackPlayer(null!));
    }

    [TestMethod]
    public void Playback_HasNoSideEffectsOnSourceOrRecorder()
    {
        var source = Sample();
        var sourceCopy = source.ToList();
        var recorder = new FlightRecorder(() => Start);
        recorder.Record(new FlightRecordEventDraft
        {
            FlightId = "live-flight",
            Callsign = "CCA9999",
            Type = FlightRecordEventType.StatusObserved,
            Phase = FlightPhase.Cruise,
            AltitudeFeet = 35000
        });

        var player = new FlightPlaybackPlayer(new FlightPlaybackTimeline(source));
        player.SetSpeed(16);
        player.Play();
        player.Advance(TimeSpan.FromMinutes(10));
        player.Seek(Start.AddMinutes(10));
        _ = player.Snapshot();

        CollectionAssert.AreEqual(sourceCopy, source);
        Assert.AreEqual(1, recorder.Snapshot("live-flight").Count);
        Assert.AreEqual(35000, recorder.Snapshot("live-flight")[0].AltitudeFeet);
    }

    [TestMethod]
    public void PlayFromEnd_RestartsAtBeginning()
    {
        var player = Player();
        player.SeekToEnd();
        player.Play();
        Assert.AreEqual(FlightPlaybackState.Playing, player.State);
        Assert.AreEqual(Start, player.PositionUtc);
        player.Advance(TimeSpan.FromMinutes(60));
        Assert.AreEqual(FlightPlaybackState.Ended, player.State);
        Assert.AreEqual(Start.AddMinutes(50), player.PositionUtc);
    }
}
