using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>One five-minute and one one-minute warning per confirmed live plan.
/// Reconnection to the same session does not replay already delivered notices.</summary>
public sealed class HostTodAdvisoryTracker
{
    private Guid process;
    private ulong flight;
    private string? session;
    private ActiveFlightPlan? plan;
    private int lastBand = 6;

    public FlightTodAdvisory? Observe(Guid processInstance, ulong generation, ulong flightSequence,
        AtcSessionSummary summary, ActiveFlightPlan active, AircraftSnapshot aircraft)
    {
        // Bridge generation invalidates data at the caller; keep deduplication
        // across transient same-process reconnects of the same flight.
        _ = generation;
        if (processInstance == Guid.Empty || string.IsNullOrWhiteSpace(summary.SessionId)
            || summary.ActiveFlightPlanVersion != active.PreviewVersion
            || !BridgeTelemetryIdentity.CallsignsMatch(summary.Callsign, aircraft.Callsign)
            || summary.ActiveStation is not (AtcStation.Center or AtcStation.Approach)
            || summary.HasPendingReadback || summary.PendingHandoffStation is not null) return null;
        if (process != processInstance || flight != flightSequence || session != summary.SessionId
            || !ReferenceEquals(plan, active))
        {
            process = processInstance; flight = flightSequence; session = summary.SessionId;
            plan = active; lastBand = 6;
        }

        var advisory = FlightTodAdvisoryService.Estimate(active, aircraft, summary.CurrentFlightPhase);
        if (advisory is null) return null;
        var band = advisory.Minutes <= 1 ? 1 : 5;
        if (band >= lastBand) return null;
        lastBand = band;
        return advisory;
    }
}
