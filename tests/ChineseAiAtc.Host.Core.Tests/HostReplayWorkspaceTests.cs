using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostReplayWorkspaceTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 23, 0, 0, 0, TimeSpan.Zero);

    private static string NewDirectory() =>
        Directory.CreateTempSubdirectory("ATC host replay ").FullName;

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private static FlightRecordEventDraft Status(
        double altitude,
        double latitude,
        double longitude) =>
        new()
        {
            Type = FlightRecordEventType.StatusObserved,
            Phase = FlightPhase.Cruise,
            AltitudeFeet = altitude,
            GroundSpeedKnots = 450,
            HeadingDegrees = 90,
            LatitudeDegrees = latitude,
            LongitudeDegrees = longitude,
            IsOnGround = false
        };

    private static FlightRecordEventDraft ControllerEvent() =>
        new()
        {
            Type = FlightRecordEventType.ControllerEvent,
            Phase = FlightPhase.Descent,
            Station = AtcStation.Tower,
            InstructionText = "下降至三千英尺。"
        };

    private static string WriteFlight(
        string directory,
        string fileName,
        string flightId,
        DateTimeOffset start,
        params FlightRecordEventDraft[] drafts)
    {
        var path = Path.Combine(directory, fileName);
        var clock = start;
        var recorder = new FlightRecorder(
            () =>
            {
                var current = clock;
                clock = clock.AddSeconds(5);
                return current;
            },
            new JsonlFlightRecordStore(path));
        foreach (var draft in drafts)
        {
            recorder.Record(draft with
            {
                FlightId = flightId,
                Callsign = "CCA1234"
            });
        }
        return path;
    }

    [TestMethod]
    public void ListFlights_GroupsByFlightAndOrdersNewestFirst()
    {
        var directory = NewDirectory();
        try
        {
            Directory.CreateDirectory(directory);
            WriteFlight(directory, "first.jsonl", "flight-1", Start,
                Status(35000, 39.0, 116.0), Status(34000, 39.1, 116.1));
            WriteFlight(directory, "second.jsonl", "flight-2", Start.AddMinutes(10),
                Status(30000, 31.0, 121.0));
            var workspace = new HostReplayWorkspace(new HostFlightRecordWorkspace(directory));

            var flights = workspace.ListFlights();

            Assert.AreEqual(2, flights.Count);
            Assert.AreEqual("flight-2", flights[0].FlightId);
            Assert.AreEqual(1, flights[0].EventCount);
            Assert.AreEqual("CCA1234", flights[0].Callsign);
            Assert.AreEqual("flight-1", flights[1].FlightId);
            Assert.AreEqual(2, flights[1].EventCount);
            Assert.AreEqual(Start.AddMinutes(10), flights[0].StartUtc);
            Assert.AreEqual(Start.AddSeconds(5), flights[1].EndUtc);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void LoadFlight_BuildsTimelineAndReplayControlsWithoutChangingFile()
    {
        var directory = NewDirectory();
        try
        {
            Directory.CreateDirectory(directory);
            var path = WriteFlight(directory, "flight.jsonl", "flight-1", Start,
                Status(35000, 39.0, 116.0),
                Status(34000, 39.1, 116.1),
                ControllerEvent());
            var bytesBefore = File.ReadAllBytes(path);
            var workspace = new HostReplayWorkspace(new HostFlightRecordWorkspace(directory));

            var result = workspace.LoadFlight("flight-1");

            Assert.IsTrue(result.Found);
            Assert.IsNull(result.Error);
            Assert.IsNotNull(result.Timeline);
            Assert.IsNotNull(result.Player);
            Assert.AreEqual(3, result.Timeline.Events.Count);
            Assert.AreEqual("CCA1234", result.Timeline.Callsign);
            Assert.AreEqual(TimeSpan.FromSeconds(10), result.Timeline.Duration);
            Assert.IsTrue(workspace.HasLoadedFlight);
            var initial = workspace.Snapshot();
            Assert.AreEqual(1, initial.AppliedEventCount);
            Assert.AreEqual(FlightPlaybackState.Paused, initial.State);

            workspace.Play();
            workspace.SetSpeed(4);
            workspace.Advance(TimeSpan.FromSeconds(1));
            var first = workspace.Snapshot();
            Assert.AreEqual(Start.AddSeconds(4), first.PositionUtc);
            Assert.AreEqual(1, first.AppliedEventCount);
            Assert.AreEqual(1, first.Track.Count);

            workspace.Advance(TimeSpan.FromSeconds(1));
            var second = workspace.Snapshot();
            Assert.AreEqual(Start.AddSeconds(8), second.PositionUtc);
            Assert.AreEqual(2, second.AppliedEventCount);
            Assert.AreEqual(34000, second.FlightState.AltitudeFeet);
            Assert.AreEqual(2, second.Track.Count);

            workspace.SeekToEnd();
            var end = workspace.Snapshot();
            Assert.AreEqual(3, end.AppliedEventCount);
            Assert.IsTrue(end.IsAtEnd);
            Assert.AreEqual(FlightPlaybackState.Ended, end.State);
            Assert.AreEqual(1, end.Messages.Count);
            CollectionAssert.AreEqual(bytesBefore, File.ReadAllBytes(path));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void LoadFlight_ReportsMissingFlightAndClearsPreviousPlayer()
    {
        var directory = NewDirectory();
        try
        {
            Directory.CreateDirectory(directory);
            WriteFlight(directory, "flight.jsonl", "flight-1", Start,
                Status(35000, 39.0, 116.0));
            var workspace = new HostReplayWorkspace(new HostFlightRecordWorkspace(directory));
            Assert.IsTrue(workspace.LoadFlight("flight-1").Found);

            var missing = workspace.LoadFlight("missing-flight");

            Assert.IsFalse(missing.Found);
            Assert.IsNotNull(missing.Error);
            Assert.IsNull(missing.Player);
            Assert.IsFalse(workspace.HasLoadedFlight);
            Assert.ThrowsException<InvalidOperationException>(() => workspace.Play());
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void LoadFlight_ReportsMalformedLinesAndKeepsValidEvents()
    {
        var directory = NewDirectory();
        try
        {
            Directory.CreateDirectory(directory);
            var path = WriteFlight(directory, "flight.jsonl", "flight-1", Start,
                Status(35000, 39.0, 116.0));
            File.AppendAllText(path, "not-json\n");
            var workspace = new HostReplayWorkspace(new HostFlightRecordWorkspace(directory));

            var result = workspace.LoadFlight("flight-1");

            Assert.IsTrue(result.Found);
            Assert.IsNull(result.Error);
            Assert.AreEqual(1, result.Issues.Count);
            Assert.AreEqual("MALFORMED_JSON", result.Issues[0].Code);
            Assert.IsNotNull(result.Player);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [TestMethod]
    public void Controls_ValidateArgumentsBeforePlayerUse()
    {
        var workspace = new HostReplayWorkspace(
            new HostFlightRecordWorkspace(NewDirectory()));
        try
        {
            Assert.ThrowsException<InvalidOperationException>(() => workspace.Play());
            Assert.ThrowsException<ArgumentException>(() => workspace.LoadFlight(" "));

            var directory = Path.GetTempPath();
            var flightDirectory = Directory.CreateTempSubdirectory("ATC host replay args ").FullName;
            try
            {
                WriteFlight(flightDirectory, "flight.jsonl", "flight-1", Start,
                    Status(35000, 39.0, 116.0));
                var loaded = new HostReplayWorkspace(
                    new HostFlightRecordWorkspace(flightDirectory));
                Assert.IsTrue(loaded.LoadFlight("flight-1").Found);
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => loaded.SetSpeed(0.05));
                Assert.ThrowsException<ArgumentException>(() =>
                    loaded.Seek(new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.FromHours(8))));
            }
            finally
            {
                DeleteDirectory(flightDirectory);
            }
        }
        finally
        {
            if (Directory.Exists(workspace.DirectoryPath))
                DeleteDirectory(workspace.DirectoryPath);
        }
    }
}
