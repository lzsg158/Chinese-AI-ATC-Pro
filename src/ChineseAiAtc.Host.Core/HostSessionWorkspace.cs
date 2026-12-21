using System.Collections.ObjectModel;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// UI-facing workspace over the multi-aircraft session manager. It exposes copied
/// session summaries and keeps all routing operations serialized through one manager.
/// Call its members on one thread, normally the desktop UI thread, because Refresh
/// mutates the bound ObservableCollection.
/// </summary>
public sealed class HostSessionWorkspace
{
    private readonly AtcSessionManager _manager;
    private readonly IAtcSessionEventJournalSink? _eventJournalSink;

    /// <summary>
    /// Creates a UI workspace. The optional event-journal sink is attached only to
    /// sessions created after construction; pre-existing manager sessions keep their own
    /// persistence configuration and are never silently rewired.
    /// </summary>
    public HostSessionWorkspace(
        AtcSessionManager? manager = null,
        IAtcSessionEventJournalSink? eventJournalSink = null)
    {
        _manager = manager ?? new AtcSessionManager();
        _eventJournalSink = eventJournalSink;
        Refresh();
    }

    /// <summary>Key-ordered immutable session summaries for UI binding.</summary>
    public ObservableCollection<AtcSessionSummary> Sessions { get; } = [];

    /// <summary>
    /// Creates an offline/preview aircraft session for a host-supplied stable key.
    /// Simulator-backed session creation must supply the same stable key once available.
    /// </summary>
    public AtcSessionRegistrationResult AddAircraft(
        string aircraftKey,
        string callsign,
        AtcStation initialStation)
    {
        if (string.IsNullOrWhiteSpace(callsign)
            || string.Equals(callsign.Trim(), "未知呼号", StringComparison.Ordinal))
            throw new ArgumentException("必须提供有效呼号。", nameof(callsign));

        if (initialStation == AtcStation.Unknown || !Enum.IsDefined(initialStation))
            throw new ArgumentOutOfRangeException(nameof(initialStation), "必须指定有效的初始管制席位。");

        var session = new AtcSession(
            new AircraftSnapshot { Callsign = callsign.Trim() },
            eventJournalSink: _eventJournalSink);
        session.SetActiveStation(initialStation);
        var result = _manager.RegisterSession(aircraftKey, session);
        if (result.IsRegistered)
            Refresh();

        return result;
    }

    public bool RemoveAircraft(string aircraftKey)
    {
        var removed = _manager.TryUnregisterSession(aircraftKey);
        if (removed)
            Refresh();

        return removed;
    }

    public AtcPilotMessageRoutingResult SendPilotMessageByAircraftKey(
        string aircraftKey,
        string message,
        string? eventId = null)
    {
        var result = _manager.ProcessPilotMessage(aircraftKey, message, eventId);
        Refresh();
        return result;
    }

    public AtcPilotMessageRoutingResult SendPilotMessageByCallsign(
        string message,
        string? eventId = null)
    {
        var result = _manager.ProcessPilotMessageByCallsign(message, eventId);
        Refresh();
        return result;
    }

    public void Refresh()
    {
        var summaries = _manager.GetSessionSummaries();
        Sessions.Clear();
        foreach (var summary in summaries)
            Sessions.Add(summary);
    }
}
