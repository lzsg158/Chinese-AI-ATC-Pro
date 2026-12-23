using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FlightIdentityPersistenceTests
{
    private string _directory = string.Empty;
    private string _path = string.Empty;

    [TestInitialize]
    public void SetUp()
    {
        _directory = Path.Combine(
            Path.GetTempPath(), "atc-flight-identity-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _path = Path.Combine(_directory, "flight-identities.jsonl");
    }

    [TestCleanup]
    public void TearDown()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private static FlightIdentityRecord Record(
        string flightId = "flight-1",
        string aircraftKey = "sim:user",
        string sessionId = "session-1",
        FlightPhase phase = FlightPhase.Taxi,
        AtcStation station = AtcStation.Ground) => new()
        {
            FlightId = flightId,
            AircraftKey = aircraftKey,
            SessionId = sessionId,
            Callsign = "CCA1234",
            Phase = phase,
            Station = station,
            AirportRecordId = "REC-1",
            UpdatedAt = DateTimeOffset.UtcNow
        };

    [TestMethod]
    public void AppendAndLookup_RoundTripsAcrossStoreInstances()
    {
        var store = new FlightIdentityJournalFileStore(_path);
        Assert.IsTrue(store.TryAppend(Record(), out var error), error);

        var reopened = new FlightIdentityJournalFileStore(_path);
        var lookup = reopened.LookupByAircraftKey("sim:user");

        Assert.AreEqual(FlightIdentityLookupStatus.Found, lookup.Status);
        Assert.AreEqual("flight-1", lookup.Record!.FlightId);
        Assert.AreEqual("session-1", lookup.Record.SessionId);
        Assert.AreEqual(FlightPhase.Taxi, lookup.Record.Phase);
        Assert.AreEqual(AtcStation.Ground, lookup.Record.Station);
    }

    [TestMethod]
    public void Lookup_LatestRecordWins()
    {
        var store = new FlightIdentityJournalFileStore(_path);
        Assert.IsTrue(store.TryAppend(Record(), out _));
        Assert.IsTrue(store.TryAppend(
            Record(phase: FlightPhase.Climb, station: AtcStation.Departure), out _));

        var lookup = new FlightIdentityJournalFileStore(_path)
            .LookupByAircraftKey("sim:user");

        Assert.AreEqual(FlightPhase.Climb, lookup.Record!.Phase);
        Assert.AreEqual(AtcStation.Departure, lookup.Record.Station);
    }

    [TestMethod]
    public void Lookup_MissingKeyIsNotFound()
    {
        var lookup = new FlightIdentityJournalFileStore(_path)
            .LookupByAircraftKey("sim:user");

        Assert.AreEqual(FlightIdentityLookupStatus.NotFound, lookup.Status);
        Assert.IsNull(lookup.Record);
    }

    [TestMethod]
    public void Lookup_CorruptJournalFailsClosed()
    {
        File.WriteAllText(_path, "{\"schemaVersion\":1,\"record\":broken}\n");

        var lookup = new FlightIdentityJournalFileStore(_path)
            .LookupByAircraftKey("sim:user");

        Assert.AreEqual(FlightIdentityLookupStatus.Corrupt, lookup.Status);
        Assert.IsNull(lookup.Record);
        Assert.IsFalse(string.IsNullOrEmpty(lookup.ErrorCode));
    }

    [TestMethod]
    public void Lookup_SameFlightIdUnderTwoKeysIsConflict()
    {
        var store = new FlightIdentityJournalFileStore(_path);
        Assert.IsTrue(store.TryAppend(Record(), out _));
        Assert.IsTrue(store.TryAppend(
            Record(aircraftKey: "sim:traffic:x:1", sessionId: "session-2"), out _));

        var lookup = new FlightIdentityJournalFileStore(_path)
            .LookupByAircraftKey("sim:user");

        Assert.AreEqual(FlightIdentityLookupStatus.Conflict, lookup.Status);
        Assert.IsNull(lookup.Record);
    }

    [TestMethod]
    public void Append_InvalidRecordIsRejected()
    {
        var store = new FlightIdentityJournalFileStore(_path);

        Assert.IsFalse(store.TryAppend(Record(flightId: ""), out var error));
        Assert.AreEqual("INVALID_RECORD", error);
        Assert.IsFalse(File.Exists(_path));
    }

    [TestMethod]
    public void RestoredSession_KeepsSessionIdPhaseAndStation()
    {
        var session = new AtcSession(
            new AircraftSnapshot { Callsign = "CCA1234" },
            restoredSessionId: "session-1");

        Assert.IsTrue(session.TryRestoreFlightState(FlightPhase.Climb, AtcStation.Departure));
        Assert.AreEqual("session-1", session.SessionId);
        Assert.AreEqual(FlightPhase.Climb, session.CurrentFlightPhase);
        Assert.AreEqual(AtcStation.Departure, session.ActiveStation);
        Assert.IsTrue(session.EventJournal.Any(
            entry => entry.Type == AtcSessionEventType.SessionRestored));
    }

    [TestMethod]
    public void RestoreFlightState_RejectsLiveSessionOverwrite()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Ground);
        Assert.IsTrue(session.TryTransitionFlightPhase(
            FlightPhase.Unknown, FlightPhase.Parked).IsAccepted);

        Assert.IsFalse(session.TryRestoreFlightState(FlightPhase.Climb, AtcStation.Departure));
        Assert.AreEqual(FlightPhase.Parked, session.CurrentFlightPhase);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }
}
