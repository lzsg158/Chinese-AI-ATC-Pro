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
            Assert.AreEqual(1, copilot.Sequence);
            Assert.AreEqual(2, cabin.Sequence);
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
            Assert.AreEqual(2, recorder.Snapshot().Count);

            var loaded = FlightRecordRecovery.Load(Path.Combine(directory, "flight-1.jsonl"));
            Assert.IsTrue(loaded.Flights.ContainsKey("flight-1"));
            Assert.AreEqual(2, loaded.Flights["flight-1"].Events.Count);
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
            Assert.AreEqual(1, cabin.Sequence);

            recorder.UpdateSettings(new HostCrewEventSettings
            {
                RecordCopilotChecklistEvents = true,
                RecordCabinAnnouncementEvents = false
            });
            var copilot = recorder.RecordCopilotChecklist(
                "flight-1", FlightPhase.Parked, "ITEM", "记录");
            Assert.IsNotNull(copilot);
            Assert.AreEqual(2, copilot.Sequence);
            Assert.IsNull(recorder.RecordCabinAnnouncement(
                "flight-1",
                FlightPhase.Cruise,
                CabinAnnouncementKind.InFlightService,
                CabinAnnouncementLanguage.Chinese,
                "cabin-2"));
            Assert.AreEqual(2, recorder.Snapshot().Count);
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
