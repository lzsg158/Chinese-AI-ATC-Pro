using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Host-approved route and assignment. Replace on any routing or version change.</summary>
public sealed record RadioRouteV2(string PlanVersion, string CoverageVersion, string FrequencyPlanVersion,
    string RouteKey, int LegIndex, string SourceId, string TargetId, AtcStation Target,
    RadioUnit Unit, decimal SourceMHz, decimal TargetMHz, decimal SpacingKHz);

public sealed record HandoffNoticeV2(string SessionId, string HandoffId, string PositionId);

/// <summary>
/// Offline session owner. The host supplies authorized routes and the shared Bridge coordinator.
/// Only verified swaps can produce a notice. No audio or simulator I/O is performed here.
/// </summary>
public sealed class RadioHandoffSessionV2
{
    private readonly AtcSession session = new();
    private readonly RadioWriteCoordinatorV2 writes;
    private object Gate => writes.SessionGate;
    private RadioRouteV2? route;
    private HandoffOperationContext? pending;
    private HandoffNoticeV2? notice;
    private long phaseVersion;
    private string positionId;

    public RadioHandoffSessionV2(RadioWriteCoordinatorV2 writes, AtcStation initial, string initialId)
    {
        this.writes = writes ?? throw new ArgumentNullException(nameof(writes));
        ArgumentException.ThrowIfNullOrWhiteSpace(initialId);
        positionId = initialId;
        session.SetActiveStation(initial);
    }

    public AtcStation ActiveStation { get { lock (Gate) return session.ActiveStation; } }
    public string PositionId { get { lock (Gate) return positionId; } }

    private void Invalidate()
    {
        if (pending is not null) writes.Revoke(pending);
        if (session.PendingHandoffId is not null) session.CancelControllerHandoff();
        pending = null;
        notice = null;
    }

    public void SetRoute(RadioRouteV2? approved)
    {
        lock (Gate)
        {
            if (approved == route) return;
            Invalidate();
            route = approved;
        }
    }

    public bool Transition(FlightPhase expected, FlightPhase next)
    {
        lock (Gate)
        {
            if (!session.TryTransitionFlightPhase(expected, next).IsAccepted) return false;
            phaseVersion++;
            Invalidate();
            route = null;
            return true;
        }
    }

    public void RequireReadback(ReadbackInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        lock (Gate)
        {
            Invalidate();
            session.SetPendingReadbackInstruction(instruction);
        }
    }

    public ReadbackVerificationResult VerifyReadback(string message)
    {
        lock (Gate) return session.VerifyReadback(message);
    }

    // The host supplies monotonically increasing ownership/connection versions.
    public bool ChangeControl(long generation, long epoch)
    {
        lock (Gate)
        {
            if (!writes.AdvanceControl(generation, epoch)) return false;
            Invalidate();
            route = null;
            return true;
        }
    }

    public HandoffOperationContext? Begin(RadioRouteV2 approved, long generation, long epoch,
        long baseline, decimal standbyMHz)
    {
        ArgumentNullException.ThrowIfNull(approved);
        lock (Gate)
        {
            if (pending is not null && !writes.Current(pending)) Invalidate();
            if (pending is not null || approved != route || approved.SourceId != positionId
                || string.Equals(approved.SourceId, approved.TargetId, StringComparison.OrdinalIgnoreCase)
                || session.PendingReadbackInstruction is not null || session.ExpectedNextStation != approved.Target)
                return null;
            var target = new FrequencyAssignment { RadioUnit = approved.Unit,
                FrequencyMHz = approved.TargetMHz, SpacingKHz = approved.SpacingKHz };
            var result = session.TryBeginControllerHandoff(approved.Target, target);
            if (result.Status != ControllerHandoffStatus.PendingRadioVerification) return null;
            try
            {
                var c = new HandoffOperationContext(session.SessionId, session.PendingHandoffId!,
                    positionId, approved.TargetId, session.ActiveStation, approved.Target,
                    approved.PlanVersion, approved.CoverageVersion, approved.FrequencyPlanVersion,
                    approved.RouteKey, approved.LegIndex, null, null, session.CurrentFlightPhase,
                    phaseVersion, generation, baseline, null, null, 0, null, null, 0,
                    approved.Unit, approved.SourceMHz, standbyMHz, approved.TargetMHz,
                    approved.SpacingKHz, session.PendingHandoffStartedAt!.Value, epoch);
                if (!writes.Current(c)) { Invalidate(); return null; }
                pending = c;
                return c;
            }
            catch { Invalidate(); throw; }
        }
    }

    private bool Authorized(HandoffOperationContext c) =>
        c == pending && writes.Current(c) && c.HandoffId == session.PendingHandoffId
        && session.PendingReadbackInstruction is null && c.FlightPhaseVersion == phaseVersion
        && c.FlightPhase == session.CurrentFlightPhase && c.SourcePositionId == positionId
        && c.SourceStation == session.ActiveStation && c.TargetStation == session.ExpectedNextStation
        && route is not null && c.PlanVersion == route.PlanVersion && c.CoverageVersion == route.CoverageVersion
        && c.FrequencyPlanVersion == route.FrequencyPlanVersion && c.RouteKey == route.RouteKey
        && c.LegIndex == route.LegIndex && c.TargetPositionId == route.TargetId;

    public Task<bool> DispatchAsync(HandoffOperationContext c, string id, RadioOperationKind kind,
        RadioCapabilitySnapshot caps, RadioObservation before, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(c);
        lock (Gate)
            return Authorized(c) ? writes.TryDispatchAsync(c, id, kind, caps, before, token)
                : Task.FromResult(false);
    }

    // A cancelled request still needs reconciliation to release the physical device.
    public bool TryComplete(RadioCommandSettlement proof, RadioObservation after)
    {
        ArgumentNullException.ThrowIfNull(proof);
        lock (Gate)
        {
            var c = proof.Request;
            if (c.SessionId != session.SessionId) return false;
            var resolution = writes.Reconcile(proof, after);
            if (resolution == RadioWriteResolution.StillBlocked || c != pending) return false;
            if (resolution != RadioWriteResolution.Verified || !Authorized(c))
            {
                Invalidate();
                return false;
            }
            if (proof.Kind != RadioOperationKind.ActivateStandby) return false;
            var result = session.TryConfirmControllerHandoff(c.TargetStation, new RadioState
            {
                RadioUnit = after.RadioUnit, IsAvailable = true, ObservedAt = after.ObservedAtUtc,
                ActiveFrequencyMHz = after.ActiveFrequencyMHz, StandbyFrequencyMHz = after.StandbyFrequencyMHz
            });
            if (result.Status != ControllerHandoffStatus.Completed) { Invalidate(); return false; }
            positionId = c.TargetPositionId;
            notice = new(session.SessionId, c.HandoffId, positionId);
            pending = null;
            route = null;
            return true;
        }
    }

    public HandoffNoticeV2? TakeNotice()
    {
        lock (Gate)
        {
            var result = notice;
            notice = null;
            return result;
        }
    }
}
