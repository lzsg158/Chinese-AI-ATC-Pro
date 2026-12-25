using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostCrewEventRecorderTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void SettingsStoreSavesAndLoadsBothSwitchesAndDefaultsWhenMissing()
    {
        var directory = TempDirectory();
        try
        {
            var store = new HostCrewEventSettingsStore(Path.Combine(directory, "settings.json"));
            var defaults = store.Load();
            Assert.IsTrue(defaults.RecordCopilotChecklistEvents);
            Assert.IsTrue(defaults.RecordCabinAnnouncementEvents);

            store.Save(new HostCrewEventSettings
            {
                RecordCopilotChecklistEvents = false,
                RecordCabinAnnouncementEvents = true
            });
            var loaded = store.Load();
            Assert.IsFalse(loaded.RecordCopilotChecklistEvents);
            Assert.IsTrue(loaded.RecordCabinAnnouncementEvents);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void SettingsStoreRejectsUnknownJsonField()
    {
        var directory = TempDirectory();
        try
        {
            var path = Path.Combine(directory, "settings.json");
            File.WriteAllText(path, "{\"RecordCopilotChecklistEvents\":true,\"Extra\":true}");
            var store = new HostCrewEventSettingsStore(path);

            Assert.ThrowsException<JsonException>(() => store.Load());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void RecordingWritesCopilotAndCabinEventsWithStrongTypeAndSequence()
    {
        var directory = TempDirectory();
        try
        {
            var recorder = new HostCrewEventRecorder(directory, new HostCrewEventSettings(), () => Start);
            Assert.IsNull(recorder.RecordCopilotChecklist(
                "flight-1", FlightPhase.Parked, "PREFLIGHT", "未开始记录"));
            recorder.Begin("flight-1", "CCA1234");

            var copilot = recorder.RecordCopilotChecklist(
                "flight-1", FlightPhase.Parked, "PREFLIGHT", "人工确认");
            var cabin = recorder.RecordCabinAnnouncement(
                "flight-1",
                FlightPhase.Cruise,
                CabinAnnouncementKind.InFlightService,
                CabinAnnouncementLanguage.Both,
                "broadcast-1");

            Assert.IsNotNull(copilot);
            Assert.IsNotNull(cabin);
            Assert.AreEqual(2, copilot.Sequence);
            Assert.AreEqual(3, cabin.Sequence);
            Assert.AreEqual(Start, copilot.TimestampUtc);
            Assert.AreEqual(FlightRecordEventType.CopilotEvent, copilot.Type);
            Assert.AreEqual(FlightRecordActorRole.Copilot, copilot.ActorRole);
            Assert.AreEqual(FlightRecordEventSource.Checklist, copilot.EventSource);
            Assert.AreEqual("PREFLIGHT", copilot.CrewEventCode);
            Assert.AreEqual(FlightRecordEventType.CabinEvent, cabin.Type);
            Assert.AreEqual(FlightRecordActorRole.CabinCrew, cabin.ActorRole);
            Assert.AreEqual(FlightRecordEventSource.Announcement, cabin.EventSource);
            Assert.AreEqual("CABIN_INFLIGHTSERVICE", cabin.CrewEventCode);
            Assert.IsTrue(cabin.EventText!.Contains("broadcast-1", StringComparison.Ordinal));
            Assert.AreEqual(3, recorder.Snapshot().Count);
            Assert.AreEqual(FlightRecordEventType.FlightStarted, recorder.Snapshot()[0].Type);

            var loaded = FlightRecordRecovery.Load(Path.Combine(directory, "flight-1.jsonl"));
            Assert.IsTrue(loaded.Flights.ContainsKey("flight-1"));
            Assert.AreEqual(3, loaded.Flights["flight-1"].Events.Count);
            Assert.AreEqual(0, loaded.Flights["flight-1"].Gaps.Count);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void DisabledSwitchesSkipOnlyThatCrewEventTypeAndResumeImmediately()
    {
        var directory = TempDirectory();
        try
        {
            var recorder = new HostCrewEventRecorder(directory, new HostCrewEventSettings(), () => Start);
            recorder.Begin("flight-1", "CCA1234");
            recorder.UpdateSettings(new HostCrewEventSettings
            {
                RecordCopilotChecklistEvents = false,
                RecordCabinAnnouncementEvents = true
            });

            Assert.IsNull(recorder.RecordCopilotChecklist(
                "flight-1", FlightPhase.Parked, "ITEM", "不记录"));
            var cabin = recorder.RecordCabinAnnouncement(
                "flight-1",
                FlightPhase.Cruise,
                CabinAnnouncementKind.InFlightService,
                CabinAnnouncementLanguage.Chinese,
                "cabin-1");
            Assert.IsNotNull(cabin);
            Assert.AreEqual(2, cabin.Sequence);

            recorder.UpdateSettings(new HostCrewEventSettings
            {
                RecordCopilotChecklistEvents = true,
                RecordCabinAnnouncementEvents = false
            });
            var copilot = recorder.RecordCopilotChecklist(
                "flight-1", FlightPhase.Parked, "ITEM", "记录");
            Assert.IsNotNull(copilot);
            Assert.AreEqual(3, copilot.Sequence);
            Assert.IsNull(recorder.RecordCabinAnnouncement(
                "flight-1",
                FlightPhase.Cruise,
                CabinAnnouncementKind.InFlightService,
                CabinAnnouncementLanguage.Chinese,
                "cabin-2"));
            Assert.AreEqual(3, recorder.Snapshot().Count);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void AutomaticFlightEventsRecordLifecycleAndOnlyObservedValues()
    {
        var directory = TempDirectory();
        try
        {
            var recorder = new HostCrewEventRecorder(directory, new HostCrewEventSettings(), () => Start);
            recorder.Begin("flight-1", "CCA1234", FlightPhase.Taxi);
            var status = recorder.RecordStatusObserved(
                "flight-1",
                FlightPhase.Taxi,
                new AircraftSnapshot
                {
                    Callsign = "CCA1234",
                    AltitudeFeet = 3200,
                    IndicatedAirspeedKnots = 250,
                    GroundSpeedKnots = 300,
                    HeadingDegrees = 360,
                    VerticalSpeedFpm = 1500,
                    Latitude = 39.9,
                    Longitude = 116.4,
                    IsOnGround = false
                });
            var phase = recorder.RecordPhaseChanged("flight-1", FlightPhase.Takeoff);
            var route = recorder.RecordRouteObserved("flight-1", "ZBAA", "ZSSS");
            var controller = recorder.RecordControllerEvent(
                "flight-1", AtcStation.Tower, "event-1", "联系离场");
            var readback = recorder.RecordReadbackEvent(
                "flight-1", "event-1", "塔台，联系离场", ReadbackStatus.Correct, AtcStation.Tower);
            var frequency = recorder.RecordFrequencyChanged(
                "flight-1", AtcStation.Tower, AtcStation.Departure, 121.9m, RadioUnit.COM1, 118.1m);

            Assert.IsNotNull(status);
            Assert.IsNotNull(phase);
            Assert.IsNotNull(route);
            Assert.IsNotNull(controller);
            Assert.IsNotNull(readback);
            Assert.IsNotNull(frequency);
            Assert.AreEqual(1, recorder.Snapshot()[0].Sequence);
            Assert.AreEqual(FlightRecordEventType.FlightStarted, recorder.Snapshot()[0].Type);
            Assert.AreEqual(FlightPhase.Taxi, recorder.Snapshot()[0].Phase);
            Assert.AreEqual(2, status.Sequence);
            Assert.AreEqual(FlightRecordEventType.StatusObserved, status.Type);
            Assert.AreEqual(3200, status.AltitudeFeet);
            Assert.AreEqual(0, status.HeadingDegrees);
            Assert.AreEqual(250, status.IndicatedAirspeedKnots);
            Assert.AreEqual(FlightPhase.Taxi, status.Phase);
            Assert.AreEqual(3, phase.Sequence);
            Assert.AreEqual(FlightPhase.Takeoff, phase.Phase);
            Assert.AreEqual(FlightPhase.Taxi, phase.PreviousPhase);
            Assert.AreEqual(4, route.Sequence);
            Assert.AreEqual("ZBAA", route.OriginAirportId);
            Assert.AreEqual("ZSSS", route.DestinationAirportId);
            Assert.AreEqual(FlightPhase.Takeoff, route.Phase);
            Assert.AreEqual(5, controller.Sequence);
            Assert.AreEqual(AtcStation.Tower, controller.Station);
            Assert.AreEqual("event-1", controller.InstructionId);
            Assert.AreEqual("联系离场", controller.InstructionText);
            Assert.AreEqual(6, readback.Sequence);
            Assert.AreEqual(ReadbackStatus.Correct, readback.ReadbackStatus);
            Assert.AreEqual("塔台，联系离场", readback.ReadbackText);
            Assert.AreEqual(7, frequency.Sequence);
            Assert.AreEqual(AtcStation.Tower, frequency.FromStation);
            Assert.AreEqual(AtcStation.Departure, frequency.ToStation);
            Assert.AreEqual(118.1m, frequency.FromFrequencyMHz);
            Assert.AreEqual(121.9m, frequency.ToFrequencyMHz);
            Assert.AreEqual(RadioUnit.COM1, frequency.RadioUnit);

            Assert.IsNull(recorder.RecordStatusObserved(
                "flight-2", FlightPhase.Taxi,
                new AircraftSnapshot { Callsign = "CES5678" }));
            Assert.IsNull(recorder.RecordPhaseChanged("flight-1", FlightPhase.Unknown));
            Assert.IsNull(recorder.RecordReadbackEvent(
                "flight-2", null, "错误飞行", ReadbackStatus.Correct));
            Assert.IsNull(recorder.RecordFrequencyChanged(
                "flight-2", AtcStation.Tower, AtcStation.Departure));

            Assert.AreEqual(7, recorder.Snapshot().Count);
            recorder.End();
            Assert.AreEqual(0, recorder.Snapshot().Count);

            var loaded = FlightRecordRecovery.Load(Path.Combine(directory, "flight-1.jsonl"));
            Assert.AreEqual(8, loaded.Flights["flight-1"].Events.Count);
            Assert.AreEqual(0, loaded.Flights["flight-1"].Gaps.Count);
            Assert.AreEqual(FlightRecordEventType.FlightEnded, loaded.Flights["flight-1"].Events[^1].Type);
            Assert.AreEqual(FlightPhase.Takeoff, loaded.Flights["flight-1"].Events[^1].Phase);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void WrongFlightEventsAreIgnoredAndStopPreventsFurtherWrites()
    {
        var directory = TempDirectory();
        try
        {
            var recorder = new HostCrewEventRecorder(directory, new HostCrewEventSettings(), () => Start);
            recorder.Begin("flight-1", "CCA1234");
            Assert.IsTrue(recorder.IsRecordingFlight("flight-1"));
            Assert.IsFalse(recorder.IsRecordingFlight("flight-2"));
            Assert.IsNull(recorder.RecordCabinAnnouncement(
                "flight-2",
                FlightPhase.Cruise,
                CabinAnnouncementKind.InFlightService,
                CabinAnnouncementLanguage.Chinese,
                "wrong-flight"));
            Assert.ThrowsException<InvalidOperationException>(
                () => recorder.Begin("flight-2", "CES5678"));

            Assert.IsNotNull(recorder.RecordCopilotChecklist(
                "flight-1", FlightPhase.Parked, "ITEM", "有效"));
            recorder.End();
            Assert.IsFalse(recorder.IsRecording);
            Assert.IsNull(recorder.ActiveFlightId);
            Assert.IsNull(recorder.ActiveCallsign);
            Assert.AreEqual(0, recorder.Snapshot().Count);
            Assert.IsNull(recorder.RecordCopilotChecklist(
                "flight-1", FlightPhase.Parked, "ITEM", "停止后"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void InvalidFlightIdentityIsRejectedAndIOFailureIsReportedWithoutThrowing()
    {
        var directory = TempDirectory();
        try
        {
            var recorder = new HostCrewEventRecorder(directory, new HostCrewEventSettings(), () => Start);
            Assert.ThrowsException<ArgumentException>(() => recorder.Begin("", "CCA1234"));
            Assert.ThrowsException<ArgumentException>(() => recorder.Begin("flight-1", "CCA1234!"));
            Assert.ThrowsException<ArgumentException>(() => recorder.Begin(
                new string('x', 129), "CCA1234"));

            var blocked = Path.Combine(directory, "blocked");
            File.WriteAllText(blocked, "occupied");
            var failing = new HostCrewEventRecorder(blocked, new HostCrewEventSettings(), () => Start);
            failing.Begin("flight-1", "CCA1234");
            var rejected = failing.RecordCopilotChecklist(
                "flight-1", FlightPhase.Parked, "ITEM", "无法写入");
            Assert.IsNull(rejected);
            Assert.IsNotNull(failing.LastError);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string TempDirectory()
    {
        var directory = Path.Combine(
            Path.GetTempPath(), "ChineseAiAtcHostCrewEvents-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
