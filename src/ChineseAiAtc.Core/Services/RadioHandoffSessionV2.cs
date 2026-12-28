using System.Security.Cryptography;
using System.Globalization;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Host-approved route and assignment. Replace on any routing or version change.</summary>
public sealed record RadioRouteV2(string PlanVersion, string CoverageVersion, string FrequencyPlanVersion,
    string RouteKey, int LegIndex, string SourceId, string TargetId, AtcStation Target,
    RadioUnit Unit, decimal SourceMHz, decimal TargetMHz, decimal SpacingKHz)
{
    // Non-ACC routes need an explicit reviewed ID to receive directed-link evidence.
    public string? DirectedHandoffLinkId { get; init; }
}

public sealed record HandoffNoticeV2(string SessionId, string HandoffId, string PositionId);

/// <summary>
/// Offline session owner. The host supplies authorized routes and the shared Bridge coordinator.
/// Only verified swaps can produce a notice. No audio or simulator I/O is performed here.
/// </summary>
public sealed class RadioHandoffSessionV2
{
    private readonly AtcSession session;
    private readonly RadioWriteCoordinatorV2 writes;
    private object Gate => writes.SessionGate;
    private RadioRouteV2? route;
    private HandoffOperationContext? pending;
    private HandoffNoticeV2? notice;
    private HandoffContactV2? contact;
    private HandoffAvailabilityV2? availability;
    private static readonly ControllerContactSnapshotV2 NoContact =
        new(ControllerContactStateV2.NotAttempted, null, null, null, null);
    private long phaseVersion;
    private string positionId;
    private CenterBoundaryV2? boundary;
    private int centerLeg;
    private IReadOnlyList<RouteAssignment>? trackedAssignments;
    private readonly bool hostBound;
    private int hostSegment;
    private ActiveFlightPlan? hostPlan;
    private string? hostCallsign;
    private bool hostReadbackCorrect;
    private bool hostPhraseIssued;
    private bool hostStandbyVerified;
    private string? hostTargetName;

    /// <summary>Use the actual Host session, never a competing ATC message engine.</summary>
    public RadioHandoffSessionV2(RadioWriteCoordinatorV2 writes, AtcSession hostSession,
        string initialId)
    {
        this.writes = writes ?? throw new ArgumentNullException(nameof(writes));
        session = hostSession ?? throw new ArgumentNullException(nameof(hostSession));
        ArgumentException.ThrowIfNullOrWhiteSpace(initialId);
        positionId = initialId;
        hostBound = true;
        CenterRoutes = new RouteReleaseGate(Gate, OnActivationChanged, CanPublishAt);
        if (!session.AttachHostHandoff(this))
            throw new InvalidOperationException("Host 会话已有移交所有者或待处理移交。");
    }

    public bool HasPendingHostHandoff { get { lock (Gate) return hostBound && pending is not null; } }
    public bool HostReadbackCorrect { get { lock (Gate) return hostBound && pending is not null && hostReadbackCorrect; } }
    public int HostSegmentIndex { get { lock (Gate) return hostSegment; } }

    /// <summary>Publish a verified logical chain, retaining the traversed prefix on re-release.</summary>
    public ActiveAirspaceRouteSnapshot? PublishHostRoute(RealAtcRouteResolution resolved, int index)
    {
        ArgumentNullException.ThrowIfNull(resolved);
        lock (Gate)
        {
            if (!hostBound || session.ActiveFlightPlan is not { } plan
                || !RealAtcRouteResolver.IsVerifiedForBroadcast(resolved)
                || index < 0 || index >= resolved.Segments.Count
                || resolved.Segments[index].SegmentId != positionId
                || StationFor(resolved.Segments[index].UnitKind) != session.ActiveStation)
                return null;
            var previous = CenterRoutes.AirspaceActive;
            if (previous is not null && (index != hostSegment
                || previous.Resolution.OriginAirportId != resolved.OriginAirportId
                || !previous.Resolution.Segments.Take(index + 1).SequenceEqual(resolved.Segments.Take(index + 1))))
                return null;
            hostSegment = index;
            hostPlan = plan;
            hostCallsign = session.Aircraft.Callsign;
            return CenterRoutes.PublishAirspace(resolved, plan.PreviewVersion);
        }
    }

    private bool HostContextCurrent(HandoffOperationContext c) =>
        !hostBound || (ReferenceEquals(hostPlan, session.ActiveFlightPlan)
            && hostCallsign == session.Aircraft.Callsign
            && session.CurrentFlightPhase == c.FlightPhase
            && session.ActiveStation == c.SourceStation && c.SourcePositionId == positionId
            && CenterRoutes.AirspaceActive is { } active && active.Stamp.ToString("N") == c.PlanVersion
            && c.LegIndex == hostSegment
            && writes.UtcNow >= c.StartedAtUtc
            && writes.UtcNow - c.StartedAtUtc <= HandoffV2ContractValidator.DefaultMaximumObservationAge);

    private RadioRouteV2? VerifiedHostRoute(RadioUnit unit, bool center)
    {
        var active = CenterRoutes.AirspaceActive;
        if (!hostBound || active is null || !ReferenceEquals(hostPlan, session.ActiveFlightPlan)
            || hostCallsign != session.Aircraft.Callsign || hostSegment >= active.Resolution.Segments.Count - 1)
            return null;
        var from = active.Resolution.Segments[hostSegment];
        var to = active.Resolution.Segments[hostSegment + 1];
        if (from.SegmentId != positionId || StationFor(from.UnitKind) != session.ActiveStation
            || (from.UnitKind == AtcAirspaceUnitKind.AreaControl && to.UnitKind == AtcAirspaceUnitKind.AreaControl) != center
            || from.SpacingKHz != to.SpacingKHz || from.FrequencyMHz == to.FrequencyMHz)
            return null;
        return new(active.Stamp.ToString("N"), active.CoverageVersion, active.FrequencyVersion,
            active.Resolution.RouteId!, hostSegment, from.SegmentId, to.SegmentId,
            StationFor(to.UnitKind), unit, from.FrequencyMHz, to.FrequencyMHz, to.SpacingKHz)
        { DirectedHandoffLinkId = center ? null : $"AIRSPACE/{active.Resolution.RouteId}/{hostSegment}" };
    }

    public RadioRouteV2? PrepareHostRoute(RadioUnit unit, string confirmedSourceSegmentId)
    {
        lock (Gate)
        {
            if (!hostBound || confirmedSourceSegmentId != positionId) return null;
            var direct = VerifiedHostRoute(unit, false);
            if (direct is not null) { SetRoute(direct); return direct; }
            var cross = VerifiedHostRoute(unit, true);
            if (cross is null || CenterRoutes.AirspaceActive is not { } active) return null;
            CenterChannelV2 Channel(int i)
            {
                var item = active.Resolution.Segments[i];
                return new(item.SegmentId, active.FrequencyIds[i], item.FrequencyOrigin, true,
                    new FrequencyAssignment { RadioUnit = unit, FrequencyMHz = item.FrequencyMHz, SpacingKHz = item.SpacingKHz });
            }
            return SetCenterBoundary(new(active.Stamp, hostSegment, confirmedSourceSegmentId,
                active.FrequencyVersion, Channel(hostSegment), Channel(hostSegment + 1)));
        }
    }

    public void CancelHostHandoff()
    {
        lock (Gate) { if (hostBound) { Invalidate(); route = null; boundary = null; } }
    }


    public RouteReleaseGate CenterRoutes { get; }

    public RadioHandoffSessionV2(RadioWriteCoordinatorV2 writes, AtcStation initial, string initialId,
        AircraftSnapshot? aircraft = null)
    {
        session = new AtcSession(aircraft);
        this.writes = writes ?? throw new ArgumentNullException(nameof(writes));
        ArgumentException.ThrowIfNullOrWhiteSpace(initialId);
        positionId = initialId;
        session.SetActiveStation(initial);
        CenterRoutes = new RouteReleaseGate(Gate, OnActivationChanged, CanPublishAt);
    }

    public AtcStation ActiveStation { get { lock (Gate) return session.ActiveStation; } }
    public string PositionId { get { lock (Gate) return positionId; } }

    private void Invalidate()
    {
        if (pending is not null) writes.Revoke(pending);
        if (session.PendingHandoffId is not null
            && (!hostBound || pending?.HandoffId == session.PendingHandoffId))
            session.CancelControllerHandoff();
        hostReadbackCorrect = false;
        hostPhraseIssued = false;
        hostStandbyVerified = false;
        hostTargetName = null;
        pending = null;
        notice = null;
        contact = null;
        availability = null;
    }

    // Called under the same lock used by Begin, DispatchAsync and TryComplete.
    private void OnActivationChanged()
    {
        Invalidate();
        route = null;
        boundary = null;
        if (CenterRoutes.AirspaceActive is not null) return;
        var assignments = CenterRoutes.Active!.Assignments;
        if (!ReferenceEquals(assignments, trackedAssignments))
        {
            trackedAssignments = assignments;
            centerLeg = CenterRoutes.FirstUnflownLeg;
        }
    }

    private bool CanPublishAt(int anchor)
    {
        if (anchor < centerLeg) return false;
        if (!CanCrossCenter) return true;
        if (trackedAssignments is null || anchor >= trackedAssignments.Count) return false;
        for (var i = centerLeg; i <= anchor; i++)
            if (trackedAssignments[i].PositionId != positionId) return false;
        return true;
    }

    private bool CanCrossCenter => session.ActiveStation == AtcStation.Center
        && session.CurrentFlightPhase is FlightPhase.Cruise or FlightPhase.Descent;

    /// <summary>Replace Host evidence. Invalid or withdrawn evidence cancels the old authorization.</summary>
    public RadioRouteV2? SetCenterBoundary(CenterBoundaryV2? approval)
    {
        lock (Gate)
        {
            var resolved = !CanCrossCenter ? null : hostBound
                ? (CenterRoutes.AirspaceActive is { } active
                    ? approval?.ResolveAirspace(active, positionId, hostSegment) : null)
                : approval?.Resolve(CenterRoutes, positionId, centerLeg);
            if (resolved is not null && approval == boundary && route == resolved) return route;
            Invalidate();
            boundary = resolved is null ? null : approval;
            route = resolved;
            return route;
        }
    }

    private bool Expected(RadioRouteV2 candidate) => hostBound
        ? (boundary is null
            ? candidate == VerifiedHostRoute(candidate.Unit, false) && candidate.Target == session.ExpectedNextStation
            : CanCrossCenter && CenterRoutes.AirspaceActive is { } active
                && candidate == boundary.ResolveAirspace(active, positionId, hostSegment))
        : boundary is null ? candidate.Target == session.ExpectedNextStation
        : CanCrossCenter && candidate == boundary.Resolve(CenterRoutes, positionId, centerLeg);

    public void SetRoute(RadioRouteV2? approved)
    {
        lock (Gate)
        {
            if (approved is not null && approved == route && boundary is null) return;
            Invalidate();
            boundary = null;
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
            boundary = null;
            return true;
        }
    }

    public void RequireReadback(ReadbackInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        lock (Gate)
        {
            session.ValidateReadbackInstruction(instruction);
            // An unrelated instruction from the current seat does not erase a
            // completed exchange. A new readback during a transfer still revokes it.
            if (pending is not null) Invalidate();
            notice = null;
            session.SetPendingReadbackInstruction(instruction);
        }
    }

    public ReadbackVerificationResult VerifyReadback(string message)
    {
        lock (Gate)
        {
            if (!hostBound) return session.VerifyReadback(message);
            if (pending is not { } c || !HostContextCurrent(c) || !Authorized(c) || !HostAvailabilityCurrent())
            {
                Invalidate();
                return new() { Status = ReadbackStatus.NoPendingInstruction };
            }
            if (!hostPhraseIssued || hostReadbackCorrect)
                return new() { InstructionId = c.HandoffId, Status = ReadbackStatus.NoPendingInstruction };
            var parts = Regex.Split(message ?? "", "[，,。；;]+").Select(x => x.Trim())
                .Where(x => x.Length > 0).ToArray();
            var errors = new List<ReadbackMismatch>();
            var callsign = parts.ElementAtOrDefault(0);
            var target = parts.ElementAtOrDefault(1);
            var frequency = parts.ElementAtOrDefault(2);
            var canonicalMatch = AirlineCallsignCatalog.TryNormalizeCallsign(callsign, out var actual)
                && AirlineCallsignCatalog.TryNormalizeCallsign(session.Aircraft.Callsign, out var expected)
                && actual == expected;
            var exactReadout = AirlineCallsignReadout.TryRead(session.Aircraft.Callsign,
                AtcPhraseologyLanguage.Chinese, out var spoken) && callsign == spoken;
            if (!canonicalMatch && !exactReadout)
                errors.Add(new(ReadbackField.Callsign, session.Aircraft.Callsign, callsign, callsign is null));
            var controller = "联系" + hostTargetName;
            var channel = "频率" + c.TargetFrequencyMHz.ToString("0.000", CultureInfo.InvariantCulture);
            if (target != controller)
                errors.Add(new(ReadbackField.NextController, controller, target, target is null));
            if (frequency != channel || parts.Length > 3)
                errors.Add(new(ReadbackField.NextFrequency, channel, frequency, frequency is null));
            var status = errors.Count == 0 ? ReadbackStatus.Correct
                : errors.Any(x => !x.IsMissing) ? ReadbackStatus.Incorrect : ReadbackStatus.Incomplete;
            hostReadbackCorrect = status == ReadbackStatus.Correct;
            return new() { InstructionId = c.HandoffId, Status = status, Mismatches = errors.AsReadOnly() };
        }
    }

    internal AtcResponse ProcessHostReadback(string message)
    {
        lock (Gate)
        {
            var result = VerifyReadback(message);
            return new() { Callsign = session.Aircraft.Callsign, Station = session.ActiveStation,
                Language = session.PhraseologyLanguage, HandoffReadbackStatus = result.Status,
                Text = result.Status switch
                {
                    ReadbackStatus.Correct => "移交复诵正确，等待备用频率调谐与回执核验。",
                    ReadbackStatus.Incorrect => "移交复诵错误，请完整重述呼号、目标席位和频率；保持当前频率。",
                    ReadbackStatus.Incomplete => "移交复诵不完整，请完整重述呼号、目标席位和频率；保持当前频率。",
                    _ => pending is null ? "移交已失效，未处理本通话；请重新申请。"
                        : "移交正在核验，暂不处理其他通话。"
                }
            };
        }
    }

    // The host supplies monotonically increasing ownership/connection versions.
    public bool ChangeControl(long generation, long epoch)
    {
        lock (Gate)
        {
            if (!writes.AdvanceControl(generation, epoch)) return false;
            Invalidate();
            route = null;
            boundary = null;
            return true;
        }
    }

    public HandoffOperationContext? Begin(RadioRouteV2 approved, long generation, long epoch,
        long baseline, decimal standbyMHz) =>
        Begin(approved, generation, epoch, baseline, standbyMHz, null);

    public HandoffOperationContext? Begin(RadioRouteV2 approved, long generation, long epoch,
        long baseline, decimal standbyMHz, ControllerContactSourceV2? contactSource) =>
        Begin(approved, generation, epoch, baseline, standbyMHz, contactSource, null);

    public HandoffOperationContext? Begin(RadioRouteV2 approved, long generation, long epoch,
        long baseline, decimal standbyMHz, ControllerContactSourceV2? contactSource,
        ControllerAvailabilitySourceV2? availabilitySource)
    {
        ArgumentNullException.ThrowIfNull(approved);
        if (availabilitySource is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(availabilitySource.AuthorityId);
            ArgumentOutOfRangeException.ThrowIfNegative(availabilitySource.Generation);
            ArgumentOutOfRangeException.ThrowIfNegative(availabilitySource.SequenceBaseline);
        }
        if (contactSource is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(contactSource.SourceId);
            ArgumentOutOfRangeException.ThrowIfNegative(contactSource.Generation);
            ArgumentOutOfRangeException.ThrowIfNegative(contactSource.SequenceBaseline);
        }
        lock (Gate)
        {
            if (pending is not null && !writes.Current(pending)) Invalidate();
            if (pending is not null || approved != route || approved.SourceId != positionId
                || string.Equals(approved.SourceId, approved.TargetId, StringComparison.OrdinalIgnoreCase)
                || session.PendingReadbackInstruction is not null || !Expected(approved))
                return null;
            var target = new FrequencyAssignment { RadioUnit = approved.Unit,
                FrequencyMHz = approved.TargetMHz, SpacingKHz = approved.SpacingKHz };
            var result = hostBound
                ? session.BeginHostHandoff(this, approved.Target, target, boundary is not null, writes.UtcNow)
                : boundary is null ? session.TryBeginControllerHandoff(approved.Target, target)
                    : session.BeginCenterCrossing(target);
            if (result.Status != ControllerHandoffStatus.PendingRadioVerification) return null;
            try
            {
                var c = new HandoffOperationContext(session.SessionId, session.PendingHandoffId!,
                    positionId, approved.TargetId, session.ActiveStation, approved.Target,
                    approved.PlanVersion, approved.CoverageVersion, approved.FrequencyPlanVersion,
                    approved.RouteKey, approved.LegIndex, null,
                    boundary is null ? approved.DirectedHandoffLinkId : FormattableString.Invariant($"ACC/{approved.RouteKey}/{approved.LegIndex}"),
                    session.CurrentFlightPhase,
                    phaseVersion, generation, baseline, contactSource?.SourceId, contactSource?.Generation,
                    contactSource?.SequenceBaseline ?? 0, availabilitySource?.AuthorityId,
                    availabilitySource?.Generation, availabilitySource?.SequenceBaseline ?? 0,
                    approved.Unit, approved.SourceMHz, standbyMHz, approved.TargetMHz,
                    approved.SpacingKHz, session.PendingHandoffStartedAt!.Value, epoch);
                pending = c;
                if (!writes.Current(c)) { Invalidate(); return null; }
                contact = new HandoffContactV2(c);
                availability = availabilitySource is null ? null : new HandoffAvailabilityV2(c);
                pending = c;
                if (hostBound && !HostContextCurrent(c)) { Invalidate(); return null; }
                return c;
            }
            catch
            {
                if (hostBound && pending is null && session.PendingHandoffId is not null)
                    session.CancelControllerHandoff();
                Invalidate(); throw;
            }
        }
    }

    private bool Authorized(HandoffOperationContext c) =>
        c == pending && HostContextCurrent(c) && writes.Current(c) && c.HandoffId == session.PendingHandoffId
        && session.PendingReadbackInstruction is null && session.ActiveReadbackPlaybackId is null
        && session.IsHandoffTransferAuthorized && c.FlightPhaseVersion == phaseVersion
        && c.FlightPhase == session.CurrentFlightPhase && c.SourcePositionId == positionId
        && c.SourceStation == session.ActiveStation && route is not null
        && c.TargetStation == route.Target && Expected(route)
        && c.PlanVersion == route.PlanVersion && c.CoverageVersion == route.CoverageVersion
        && c.FrequencyPlanVersion == route.FrequencyPlanVersion && c.RouteKey == route.RouteKey
        && c.LegIndex == route.LegIndex && c.TargetPositionId == route.TargetId;

    /// <summary>
    /// Formats an already authorized, current handoff, not a route-only preview.
    /// Exact 2-1 segment identity is required; unit names are not position IDs.
    /// The shared lock prevents a revoked context from being used during generation.
    /// </summary>
    public AtcPhraseologyResult GenerateHandoffPhraseology(HandoffOperationContext c,
        AtcPhraseologyTemplateRequest request)
    {
        ArgumentNullException.ThrowIfNull(c);
        ArgumentNullException.ThrowIfNull(request);
        var formatter = new AtcPhraseologyTemplateService();
        // Strip all caller-selected timing and clearance metadata. The fallback
        // cannot produce an operational handoff even if the request is forged.
        var safe = request with
        {
            Scenario = AtcPhraseologyScenario.Handoff,
            ClearanceContext = null,
            HandoffCondition = null
        };
        lock (Gate)
        {
            if (!ReferenceEquals(c, pending) || !Authorized(c)
                || safe.Request is not { } pilot
                || !string.Equals(pilot.Callsign, session.Aircraft.Callsign, StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(pilot.Callsign) || pilot.Callsign == "未知呼号"
                || pilot.UntrustedFields is not { Count: 0 }
                || (pilot.Station != AtcStation.Unknown && pilot.Station != c.SourceStation)
                || !RealAtcRouteResolver.IsVerifiedForBroadcast(safe.RouteResolution, c.FrequencyPlanVersion)
                || safe.RouteResolution is not { } resolved
                || resolved.RouteId != c.RouteKey || safe.CurrentSegmentIndex is not int index
                || c.LegIndex != index || index < 0 || index >= resolved.Segments.Count - 1)
                return formatter.Generate(safe);

            var current = resolved.Segments[index];
            var next = resolved.Segments[index + 1];
            if (current.SegmentId != c.SourcePositionId || next.SegmentId != c.TargetPositionId
                || current.FrequencyMHz != c.ExpectedActiveFrequencyMHz
                || next.FrequencyMHz != c.TargetFrequencyMHz || next.SpacingKHz != c.TargetSpacingKHz
                || StationFor(current.UnitKind) != c.SourceStation || StationFor(next.UnitKind) != c.TargetStation)
                return formatter.Generate(safe);

            // Begin/Authorized already require the expected phase and current
            // control epoch. Do not infer an early transfer from an instruction
            // or let a caller select a different condition.
            if (hostBound && (hostPhraseIssued || !HostAvailabilityCurrent())) return formatter.Generate(safe);
            var result = formatter.FormatVerifiedHandoff(safe with
            {
                HandoffCondition = AtcPhraseologyHandoffCondition.Immediate
            });
            if (hostBound && result.Status == AtcPhraseologyStatus.Ready)
            {
                hostPhraseIssued = true;
                hostTargetName = next.DisplayName;
            }
            return result;
        }
    }

    private static AtcStation StationFor(AtcAirspaceUnitKind kind) => kind switch
    {
        AtcAirspaceUnitKind.ClearanceDelivery => AtcStation.ClearanceDelivery,
        AtcAirspaceUnitKind.Ground => AtcStation.Ground,
        AtcAirspaceUnitKind.Tower => AtcStation.Tower,
        AtcAirspaceUnitKind.Departure => AtcStation.Departure,
        AtcAirspaceUnitKind.Approach => AtcStation.Approach,
        AtcAirspaceUnitKind.AreaControl => AtcStation.Center,
        _ => AtcStation.Unknown
    };

    private bool HostAvailabilityCurrent() => availability?.Read(writes.UtcNow) is { } evidence
        && evidence.Target.Status == ControllerAvailabilityStatus.Available
        && evidence.DirectedLink.Status == ControllerAvailabilityStatus.Available;

    private bool HostCanWrite(HandoffOperationContext context) => !hostBound
        || (hostReadbackCorrect && HostAvailabilityCurrent());

    public Task<bool> DispatchAsync(HandoffOperationContext c, string id, RadioOperationKind kind,
        RadioCapabilitySnapshot caps, RadioObservation before, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(c);
        lock (Gate)
            return Authorized(c) && HostCanWrite(c)
                && (!hostBound || kind == RadioOperationKind.TuneStandby || hostStandbyVerified)
                ? writes.TryDispatchAsync(c, id, kind, caps, before, token)
                : Task.FromResult(false);
    }

    public bool TryVerifyStandby(RadioCommandSettlement proof, RadioObservation after)
    {
        lock (Gate)
        {
            if (!hostBound || proof.Request.SessionId != session.SessionId
                || proof.Kind != RadioOperationKind.TuneStandby) return false;
            var outcome = writes.Reconcile(proof, after);
            if (outcome == RadioWriteResolution.StillBlocked || proof.Request != pending) return false;
            if (outcome == RadioWriteResolution.Verified && Authorized(proof.Request)
                && HostCanWrite(proof.Request))
            {
                hostStandbyVerified = true;
                return true;
            }
            Invalidate();
            return false;
        }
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
            if (resolution != RadioWriteResolution.Verified || !Authorized(c) || !HostCanWrite(c))
            {
                Invalidate();
                return false;
            }
            if (proof.Kind != RadioOperationKind.ActivateStandby) return false;
            if (hostBound && !hostStandbyVerified) { Invalidate(); return false; }
            var radio = new RadioState
            {
                RadioUnit = after.RadioUnit, IsAvailable = true, ObservedAt = after.ObservedAtUtc,
                ActiveFrequencyMHz = after.ActiveFrequencyMHz, StandbyFrequencyMHz = after.StandbyFrequencyMHz
            };
            var result = hostBound
                ? session.ConfirmHostHandoff(this, c.TargetStation, radio, writes.UtcNow)
                : session.TryConfirmControllerHandoff(c.TargetStation, radio);
            if (result.Status != ControllerHandoffStatus.Completed) { Invalidate(); return false; }
            if (hostBound) hostSegment++;
            else if (boundary is not null) centerLeg = boundary.SourceLegIndex + 1;
            positionId = c.TargetPositionId;
            contact!.Switched(after, writes.UtcNow);
            availability = null;
            notice = new(session.SessionId, c.HandoffId, positionId);
            pending = null;
            route = null;
            boundary = null;
            return true;
        }
    }

    /// <summary>Only the pending primary target and its exact directed link are in scope.</summary>
    public HandoffAvailabilitySnapshotV2? Availability
    {
        get
        {
            lock (Gate)
                return pending is not null && availability is not null && Authorized(pending)
                    ? availability.Read(writes.UtcNow) : null;
        }
    }

    /// <summary>
    /// True means the observation changed the evidence ledger, including a
    /// conflict or an invalid digest. Read Availability to determine status.
    /// Host authenticates the publisher and binds the original bytes to the event.
    /// </summary>
    public bool RecordAvailability(HandoffOperationContext request,
        ControllerAvailabilityObservation observation, ReadOnlySpan<byte> evidence = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(observation);
        // Hash outside the shared radio lock. Check the request again under the lock.
        var digest = observation.Status == ControllerAvailabilityStatus.Unavailable && !evidence.IsEmpty
            ? Convert.ToHexString(SHA256.HashData(evidence)) : null;
        lock (Gate)
        {
            var changed = availability is not null && Authorized(request)
                && availability.Record(observation, digest, writes.UtcNow);
            if (changed && hostBound && availability!.Read(writes.UtcNow) is { } snapshot)
            {
                var subject = observation.SubjectKind == ControllerAvailabilitySubjectKind.Position
                    ? snapshot.Target : snapshot.DirectedLink;
                if (subject.Status != ControllerAvailabilityStatus.Available)
                    Invalidate();
            }
            return changed;
        }
    }

    public bool RevokeAvailabilitySource(HandoffOperationContext request)
    {
        ArgumentNullException.ThrowIfNull(request);
        lock (Gate)
        {
            if (availability is null || !Authorized(request)) return false;
            if (hostBound) Invalidate();
            else availability = null;
            return true;
        }
    }

    private HandoffContactV2? CurrentContact()
    {
        if (contact is not null && !contact.Current(writes)) Invalidate();
        return contact;
    }

    public ControllerContactSnapshotV2 Contact
    {
        get { lock (Gate) return CurrentContact()?.Snapshot ?? NoContact; }
    }

    public bool TryRecordContact(ControllerContactObservation response)
    {
        ArgumentNullException.ThrowIfNull(response);
        lock (Gate) return CurrentContact()?.Observe(response, writes.UtcNow) == true;
    }

    /// <summary>Host timeout or manual stop. A late timer must not undo a verified answer.</summary>
    public bool EndContactWait(string handoffId)
    {
        lock (Gate)
        {
            var active = CurrentContact();
            return active is not null && active.Snapshot.State == ControllerContactStateV2.AwaitingResponse
                && active.Close(handoffId);
        }
    }

    /// <summary>Host lost trust in this request's response source, including during dispatch.</summary>
    public bool RevokeContactSource(string handoffId)
    {
        lock (Gate) return CurrentContact()?.Close(handoffId) == true;
    }

    public HandoffNoticeV2? TakeNotice()
    {
        lock (Gate)
        {
            if (CurrentContact() is null) return null;
            var result = notice;
            notice = null;
            return result;
        }
    }
}
