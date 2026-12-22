using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R15.02 copilot/cabin event entry points for the offline flight recorder.
/// Events share the R15.01 per-flight sequence and injected UTC clock, so
/// crew events stay traceable and sortable with status/phase/route events.
/// Only caller-observed values are recorded: role and source are explicit,
/// missing text/code stays missing, and timestamps are never fabricated —
/// an invalid or non-UTC clock is rejected by the recorder. No Host, voice,
/// real crew, MSFS, cloud or network integration is involved.
/// </summary>
public static class FlightRecordCrewEvents
{
    public static FlightRecordEventDraft Copilot(
        string flightId,
        string callsign,
        FlightPhase phase,
        FlightRecordEventSource source,
        string? crewEventCode = null,
        string? eventText = null,
        FlightRecordActorRole role = FlightRecordActorRole.Copilot) =>
        new()
        {
            FlightId = flightId,
            Callsign = callsign,
            Type = FlightRecordEventType.CopilotEvent,
            Phase = phase,
            ActorRole = role,
            EventSource = source,
            CrewEventCode = crewEventCode,
            EventText = eventText
        };

    public static FlightRecordEventDraft Cabin(
        string flightId,
        string callsign,
        FlightPhase phase,
        FlightRecordEventSource source,
        string? crewEventCode = null,
        string? eventText = null) =>
        new()
        {
            FlightId = flightId,
            Callsign = callsign,
            Type = FlightRecordEventType.CabinEvent,
            Phase = phase,
            ActorRole = FlightRecordActorRole.CabinCrew,
            EventSource = source,
            CrewEventCode = crewEventCode,
            EventText = eventText
        };

    public static FlightRecordEvent RecordCopilotEvent(
        this IFlightRecorder recorder,
        string flightId,
        string callsign,
        FlightPhase phase,
        FlightRecordEventSource source,
        string? crewEventCode = null,
        string? eventText = null,
        FlightRecordActorRole role = FlightRecordActorRole.Copilot)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        return recorder.Record(Copilot(
            flightId, callsign, phase, source, crewEventCode, eventText, role));
    }

    public static FlightRecordEvent RecordCabinEvent(
        this IFlightRecorder recorder,
        string flightId,
        string callsign,
        FlightPhase phase,
        FlightRecordEventSource source,
        string? crewEventCode = null,
        string? eventText = null)
    {
        ArgumentNullException.ThrowIfNull(recorder);
        return recorder.Record(Cabin(
            flightId, callsign, phase, source, crewEventCode, eventText));
    }
}
