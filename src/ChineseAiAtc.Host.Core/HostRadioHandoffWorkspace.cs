using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Explicit adapter extension: a receipt alone cannot prove a physical command settled.</summary>
public interface IHostRadioControllerV2 : IRadioControllerV2
{
    Task<RadioObservation?> ReadInitialObservationAsync(RadioUnit unit, CancellationToken token);
    Task<RadioCommandSettlement?> ReadSettlementAsync(HandoffOperationContext request,
        string operationId, RadioOperationKind kind, CancellationToken token);
}

public sealed record HostHandoffControl(bool Connected, long Generation, long Epoch);
/// <summary>Trusted source observation, not a pilot message or inferred geographic boundary.</summary>
public sealed record HostHandoffRouteObservation(string SessionId, long PlanVersion,
    string RouteId, string CoverageVersion, string FrequencyPlanVersion, int SegmentIndex,
    string SourceSegmentId, AtcStation Station, FlightPhase Phase,
    RadioUnit Unit, DateTimeOffset ObservedAtUtc, ControllerAvailabilitySourceV2 AvailabilitySource,
    ControllerContactSourceV2? ContactSource = null);
public sealed record HostHandoffAvailabilityInput(ControllerAvailabilityObservation Observation,
    byte[]? OriginalEvidence = null);

public enum HostHandoffStage
{
    Unavailable, Ready, AwaitingReadback, Authorized, VerifyingStandby,
    VerifyingActivation, Failed, Completed, Cancelled
}

public sealed record HostRadioHandoffStatus(HostHandoffStage Stage, string Message,
    HandoffOperationContext? Request = null, string? SourceName = null, string? TargetName = null,
    Guid? RouteStamp = null, string? NewPhraseology = null)
{
    public string Describe() => Request is { } c
        ? $"{Message} | {SourceName} {c.ExpectedActiveFrequencyMHz:0.000} → {TargetName} {c.TargetFrequencyMHz:0.000} MHz"
        : Message;
}

/// <summary>
/// UI-thread-owned per-flight handoff workspace. One write coordinator owns the physical radio.
/// Every awaited result is checked against the original registered session and logical route.
/// Uncertain writes remain blocked until the adapter supplies independent settlement evidence.
/// </summary>
public sealed class HostRadioHandoffWorkspace
{
    private sealed class Entry(AtcSession session, RadioHandoffSessionV2 owner)
    {
        public AtcSession Session { get; } = session;
        public RadioHandoffSessionV2 Owner { get; } = owner;
        public HostHandoffRouteObservation? Observation;
        public ActiveFlightPlan? Plan;
        public HandoffOperationContext? Request;
        public CancellationTokenSource? Cancellation;
        public HostRadioHandoffStatus Status = new(HostHandoffStage.Ready, "可申请当前下一席位移交。");
        public bool Busy;
        public bool ReleaseCancelled;
    }
    private sealed record Outstanding(Entry Entry, HandoffOperationContext Request, string Id, RadioOperationKind Kind);

    private readonly HostSessionWorkspace sessions;
    private readonly IHostRadioControllerV2? radio;
    private readonly Func<HostHandoffControl?>? controlSource;
    private readonly Func<HostClearanceSessionSnapshot, HostHandoffRouteObservation?>? routeSource;
    private readonly Func<HandoffOperationContext, IReadOnlyList<HostHandoffAvailabilityInput>>? availabilitySource;
    private readonly TimeProvider clock;
    private readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);
    private readonly AirportCatalog? catalog;
    private readonly AtcAirspacePlan? airspace;
    private readonly FrequencyPlan? frequency;
    private readonly IReadOnlyDictionary<string, string>? mapping;
    private readonly HostLivePlanAirportIdentity? liveAirportIdentity;
    private readonly string unavailable;
    private RadioWriteCoordinatorV2? writes;
    private HostHandoffControl? control;
    private bool disconnected;
    private bool starting;
    private bool reconciling;
    private string? beginningKey;
    private CancellationTokenSource? beginCancellation;
    private readonly Dictionary<string, HostRadioHandoffStatus> lastAttempts = new(StringComparer.Ordinal);
    private Outstanding? outstanding;

    public HostRadioHandoffWorkspace(HostSessionWorkspace sessions, string dataDirectory,
        IHostRadioControllerV2? controller = null,
        Func<HostHandoffControl?>? controlSource = null,
        Func<HostClearanceSessionSnapshot, HostHandoffRouteObservation?>? routeSource = null,
        Func<HandoffOperationContext, IReadOnlyList<HostHandoffAvailabilityInput>>? availabilitySource = null,
        TimeProvider? clock = null, IReadOnlyDictionary<string, string>? reviewedMapping = null,
        HostLivePlanAirportIdentity? liveAirportIdentity = null)
    {
        this.sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        radio = controller;
        this.liveAirportIdentity = liveAirportIdentity;
        this.controlSource = controlSource;
        this.routeSource = routeSource;
        this.availabilitySource = availabilitySource;
        this.clock = clock ?? TimeProvider.System;
        unavailable = controller is null ? "尚未接入真实 COM/控制器，移交不可用。"
            : "缺少可信控制代次、当前航段或可用性观察来源，移交不可用。";
        try
        {
            string Read(string name) => File.ReadAllText(Path.Combine(dataDirectory, name));
            var airports = AirportCatalogJson.Deserialize(Read("airport-catalog.json"));
            var freq = FrequencyPlanJson.Deserialize(Read("frequency-plan.json"));
            var chain = RealAtcAirspaceJson.Deserialize(Read("real-atc-airspace.json"));
            if (!new AirportCatalogValidator().Validate(airports).IsValid
                || !new FrequencyPlanValidator().Validate(freq).IsValid
                || !RealAtcAirspaceValidator.Validate(chain, freq).IsValid)
                throw new InvalidDataException("机场/映射/频率/空域数据无效。");
            if (liveAirportIdentity is not null)
                mapping = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            else
            {
                var ledger = MsfsAirportMappingLedgerJson.Deserialize(Read("msfs-airport-mapping.json"));
                if (MsfsAirportMappingLedgerValidator.Validate(ledger, airports).Count != 0)
                    throw new InvalidDataException("机场映射无效。");
                var active = HostAirportMappingLedgerStore.LoadActive(airports, ledger, out _);
                if (MsfsAirportMappingLedgerValidator.Validate(active, airports).Count != 0)
                    throw new InvalidDataException("当前映射无效。");
                mapping = reviewedMapping is not null
                    ? new Dictionary<string, string>(reviewedMapping, StringComparer.OrdinalIgnoreCase)
                    : active.AirportMappings.Where(e => e.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                        && e.FacilityVerificationStatus == MsfsAirportFacilityVerificationStatuses.Verified
                        && e.Facility is not null)
                        .GroupBy(e => e.Facility!.Icao, StringComparer.OrdinalIgnoreCase)
                        .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single().AirportRecordId,
                            StringComparer.OrdinalIgnoreCase);
            }
            catalog = airports;
            frequency = freq;
            airspace = chain;
        }
        catch (Exception error)
        {
            if (controller is not null) unavailable = $"移交数据不可用：{error.Message}";
        }
        sessions.AttachHandoffWorkspace(this);
    }

    // No old direct active-frequency writes may coexist with explicitly owned V2 hardware.
    public bool OwnsRadio => radio is not null;
    public bool HasUnsettledWrite => outstanding is not null;

    /// <summary>
    /// Read-only verified segment state for the production route source. Returns
    /// only an existing workspace entry whose confirmed plan matches; it never
    /// guesses a segment from coordinates, callsigns or station names.
    /// </summary>
    public int? GetVerifiedHostSegmentIndex(string sessionId, ActiveFlightPlan plan)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || plan is null)
            return null;
        foreach (var entry in entries.Values)
        {
            if (entry.Session.SessionId == sessionId && ReferenceEquals(entry.Plan, plan)
                && entry.Owner.CenterRoutes.AirspaceActive is not null)
                return entry.Owner.HostSegmentIndex;
        }
        return null;
    }
    private bool Configured => radio is not null && controlSource is not null
        && routeSource is not null && availabilitySource is not null
        && catalog is not null && mapping is not null && airspace is not null && frequency is not null;

    private DateTimeOffset Now => clock.GetUtcNow();
    private bool Fresh(DateTimeOffset at) => at != default && at.Offset == TimeSpan.Zero
        && at <= Now && Now - at <= HandoffV2ContractValidator.DefaultMaximumObservationAge;

    private bool ObserveControl()
    {
        if (!Configured) return false;
        HostHandoffControl? next;
        try { next = controlSource!(); } catch { next = null; }
        if (next is not { Connected: true, Generation: >= 0, Epoch: >= 0 })
        {
            if (!disconnected) CancelAll("连接断开或控制状态未知，移交已撤销。");
            disconnected = true;
            return false;
        }
        if (control is { } previous)
        {
            if (next.Generation < previous.Generation || next.Epoch < previous.Epoch
                || (disconnected && next.Generation == previous.Generation && next.Epoch == previous.Epoch))
                return false;
            if (next != previous)
            {
                CancelAll("连接代次或控制纪元变化，移交已撤销。");
                if (writes is not null && !writes.AdvanceControl(next.Generation, next.Epoch)) return false;
            }
        }
        control = next;
        disconnected = false;
        writes ??= new RadioWriteCoordinatorV2(radio!, next.Generation, next.Epoch, clock);
        return true;
    }

    private bool TryCapture(string key, out AtcSession session, out ActiveFlightPlan plan,
        out HostHandoffRouteObservation observed, out RealAtcRouteResolution resolved)
    {
        session = null!; plan = null!; observed = null!; resolved = null!;
        if (!Configured || !ObserveControl() || !sessions.TryGetSession(key, out var current)
            || current?.ActiveFlightPlan is not { } active
            || sessions.GetClearanceSessionSnapshot(key) is not { } snapshot)
            return false;
        try
        {
            var input = routeSource!(snapshot);
            if (input is null || input.SessionId != current.SessionId || input.PlanVersion != active.PreviewVersion
                || input.CoverageVersion != airspace!.PlanVersion || input.FrequencyPlanVersion != frequency!.PlanVersion
                || input.Station != current.ActiveStation || input.Phase != current.CurrentFlightPhase
                || !Enum.IsDefined(input.Unit) || !Fresh(input.ObservedAtUtc)
                || input.AvailabilitySource is not { Generation: >= 0, SequenceBaseline: >= 0 } source
                || string.IsNullOrWhiteSpace(source.AuthorityId)) return false;
            string? Airport(string? icao)
            {
                if (icao is null || !mapping!.TryGetValue(icao, out var id)) return null;
                return catalog!.AirportRecords.Count(record => record.Id == id) == 1 ? id : null;
            }
            string? originId, destinationId;
            if (liveAirportIdentity is not null)
            {
                if (liveAirportIdentity.Get(current.SessionId, active) is not { } pair) return false;
                originId = pair.Origin.RecordId;
                destinationId = pair.Destination.RecordId;
                if (catalog!.AirportRecords.Count(r => r.Id == originId) != 1
                    || catalog.AirportRecords.Count(r => r.Id == destinationId) != 1) return false;
            }
            else
            {
                originId = Airport(active.Plan.OriginIcao);
                destinationId = Airport(active.Plan.DestinationIcao);
            }
            var chain = RealAtcRouteResolver.Resolve(airspace, originId, destinationId, frequency);
            if (!chain.IsAvailable || chain.RouteId != input.RouteId
                || input.SegmentIndex < 0 || input.SegmentIndex >= chain.Segments.Count
                || chain.Segments[input.SegmentIndex].SegmentId != input.SourceSegmentId
                || Station(chain.Segments[input.SegmentIndex].UnitKind) != current.ActiveStation)
                return false;
            session = current; plan = active; observed = input; resolved = chain;
            return true;
        }
        catch (Exception) { return false; }
    }

    private static AtcStation Station(AtcAirspaceUnitKind kind) => kind switch
    {
        AtcAirspaceUnitKind.ClearanceDelivery => AtcStation.ClearanceDelivery,
        AtcAirspaceUnitKind.Ground => AtcStation.Ground,
        AtcAirspaceUnitKind.Tower => AtcStation.Tower,
        AtcAirspaceUnitKind.Departure => AtcStation.Departure,
        AtcAirspaceUnitKind.Approach => AtcStation.Approach,
        AtcAirspaceUnitKind.AreaControl => AtcStation.Center,
        _ => AtcStation.Unknown
    };

    private bool Current(string key, Entry entry)
    {
        if (!entry.Owner.HasPendingHostHandoff || entry.Request is not { } c
            || !TryCapture(key, out var session, out var plan, out var obs, out _)
            || !ReferenceEquals(session, entry.Session) || !ReferenceEquals(plan, entry.Plan)
            || entry.Observation is not { } old || (old with { ObservedAtUtc = obs.ObservedAtUtc }) != obs
            || obs.ObservedAtUtc < old.ObservedAtUtc || control!.Generation != c.RadioConnectionGeneration
            || control.Epoch != c.ControlEpoch || !Fresh(c.StartedAtUtc)
            || entry.Owner.CenterRoutes.AirspaceActive?.Stamp.ToString("N") != c.PlanVersion
            || session.PendingHandoffId != c.HandoffId) return false;
        var available = entry.Owner.Availability is { } availability
            && availability.Target.Status == ControllerAvailabilityStatus.Available
            && availability.DirectedLink.Status == ControllerAvailabilityStatus.Available;
        if (available) entry.Observation = obs;
        return available;
    }

    public void Refresh()
    {
        if (!Configured) return;
        ObserveControl();
        foreach (var pair in entries.ToArray())
        {
            var entry = pair.Value;
            if (!sessions.TryGetSession(pair.Key, out var live) || !ReferenceEquals(live, entry.Session))
            {
                CancelEntry(entry, "航空器会话已更换，旧移交撤销。");
                entries.Remove(pair.Key);
                continue;
            }
            if (entry.Request is not null && entry.Status.Stage is
                HostHandoffStage.AwaitingReadback or HostHandoffStage.Authorized
                or HostHandoffStage.VerifyingStandby or HostHandoffStage.VerifyingActivation)
            {
                if (!Current(pair.Key, entry))
                    CancelEntry(entry, "会话、航段、证据或授权已变化，移交撤销。");
                else if (entry.Status.Stage == HostHandoffStage.AwaitingReadback && entry.Owner.HostReadbackCorrect)
                    Set(entry, HostHandoffStage.Authorized, "移交复诵正确，已授权待调频。");
            }
        }
    }

    private static void Set(Entry entry, HostHandoffStage stage, string message) =>
        entry.Status = entry.Status with { Stage = stage, Message = message, NewPhraseology = null };

    private void CancelEntry(Entry entry, string reason, HostHandoffStage stage = HostHandoffStage.Cancelled)
    {
        entry.Owner.CancelHostHandoff();
        entry.Cancellation?.Cancel();
        Set(entry, stage, reason);
    }

    public void CancelAll(string reason)
    {
        beginCancellation?.Cancel();
        foreach (var entry in entries.Values)
            if (entry.Owner.HasPendingHostHandoff || entry.Busy)
                CancelEntry(entry, reason);
    }

    public void Cancel(string key)
    {
        if (beginningKey == key) beginCancellation?.Cancel();
        if (entries.TryGetValue(key, out var entry))
            CancelEntry(entry, "移交已取消；未核实的无线电命令仍待独立结算。");
    }

    public HostRadioHandoffStatus GetStatus(string? key)
    {
        Refresh();
        if (!Configured) return new(HostHandoffStage.Unavailable, unavailable);
        if (!ObserveControl()) return new(HostHandoffStage.Unavailable, "连接或控制纪元不可用，移交不可用。");
        if (key is not null && entries.TryGetValue(key, out var entry)) return entry.Status;
        if (key is not null && lastAttempts.TryGetValue(key, out var attempt)) return attempt;
        if (key is null || !TryCapture(key, out _, out _, out _, out _))
            return new(HostHandoffStage.Unavailable, "缺少经核验的当前会话、航段或放行数据，移交不可用。");
        return new(HostHandoffStage.Ready, "可申请当前航段下一席位移交。");
    }

    public async Task<HostRadioHandoffStatus> BeginAsync(string key, CancellationToken token = default)
    {
        var result = await BeginCoreAsync(key, token);
        if (entries.TryGetValue(key, out var entry))
        {
            if (!entry.Owner.HasPendingHostHandoff && !entry.Busy)
                entry.Status = result with { NewPhraseology = null };
        }
        else lastAttempts[key] = result with { NewPhraseology = null };
        sessions.Speech?.PublishHandoff(key, result);
        return result;
    }

    private async Task<HostRadioHandoffStatus> BeginCoreAsync(string key, CancellationToken token)
    {
        if (!Configured) return new(HostHandoffStage.Unavailable, unavailable);
        Refresh();
        if (outstanding is not null && !starting && !reconciling && !entries.Values.Any(e => e.Busy))
            await ReconcileOutstandingAsync(token);
        if (sessions.BlocksSpeechHandoff(key))
            return new(HostHandoffStage.Failed, "当前通话、播报或复诵尚未结束，禁止开始移交。");
        if (sessions.HasPendingCandidateMessage)
            return new(HostHandoffStage.Failed, "飞行员通话仍在等待 AI 候选处理，不能开始新移交。");
        if (starting || reconciling || outstanding is not null || entries.Values.Any(e => e.Busy || e.Owner.HasPendingHostHandoff))
            return new(HostHandoffStage.Failed, "已有移交或未结算无线电命令，不能开始新移交。");
        if (!TryCapture(key, out var session, out var plan, out var observed, out var resolved)
            || observed.SegmentIndex >= resolved.Segments.Count - 1)
            return new(HostHandoffStage.Unavailable, "缺少当前已核验航段或后续席位，移交不可用。");
        if (session.PendingReadbackInstruction is not null || session.ActiveReadbackPlaybackId is not null
            || session.PendingHandoffId is not null)
            return new(HostHandoffStage.Failed, "主会话仍有待复诵/播报或待交接，不允许新移交。");
        if (session.FrequencyTransferMode != FrequencyTransferMode.Automatic)
            return new(HostHandoffStage.Unavailable, "当前 V2 文字闭环仅支持自动转频模式；未授权手动切频。");
        if (control is not { } initialControl) return new(HostHandoffStage.Unavailable, unavailable);
        starting = true;
        beginningKey = key;
        using var begin = CancellationTokenSource.CreateLinkedTokenSource(token);
        beginCancellation = begin;
        begin.CancelAfter(HandoffV2ContractValidator.DefaultMaximumObservationAge);
        Entry? entry = null;
        try
        {
            var initial = await radio!.ReadInitialObservationAsync(observed.Unit, begin.Token).WaitAsync(begin.Token);
            begin.Token.ThrowIfCancellationRequested();
            if (initial is null || initial.RadioUnit != observed.Unit
                || initial.ConnectionGeneration != initialControl.Generation
                || initial.Availability != RadioAvailabilityStatus.Available || !Fresh(initial.ObservedAtUtc)
                || initial.StandbyFrequencyMHz is null || initial.ActiveFrequencyMHz != resolved.Segments[observed.SegmentIndex].FrequencyMHz
                || initial.SpacingKHz != resolved.Segments[observed.SegmentIndex].SpacingKHz
                || !TryCapture(key, out var again, out var againPlan, out var againObservation, out _)
                || !ReferenceEquals(again, session) || !ReferenceEquals(againPlan, plan)
                || (observed with { ObservedAtUtc = againObservation.ObservedAtUtc }) != againObservation
                || control != initialControl || sessions.HasPendingCandidateMessage || sessions.BlocksSpeechHandoff(key)
                || session.PendingReadbackInstruction is not null
                || session.ActiveReadbackPlaybackId is not null || session.PendingHandoffId is not null)
                return new(HostHandoffStage.Failed, "无线电或会话观察已变化，未签发移交。");
            if (!entries.TryGetValue(key, out entry) || !ReferenceEquals(entry.Session, session))
            {
                entry = new(session, new RadioHandoffSessionV2(writes!, session, observed.SourceSegmentId));
                entries[key] = entry;
            }
            var owner = entry.Owner;
            if (entry.ReleaseCancelled && ReferenceEquals(entry.Plan, plan))
                return new(HostHandoffStage.Failed, "航链放行已撤销，须重新放行。");
            if (owner.CenterRoutes.AirspaceActive is null || !ReferenceEquals(entry.Plan, plan))
                if (owner.PublishHostRoute(resolved, observed.SegmentIndex) is null)
                    return new(HostHandoffStage.Failed, "放行航链或当前航段不一致，拒绝移交。");
            entry.Plan = plan;
            entry.ReleaseCancelled = false;
            if (owner.HostSegmentIndex != observed.SegmentIndex || owner.PositionId != observed.SourceSegmentId)
                return new(HostHandoffStage.Failed, "当前航段与 V2 已核验席位不一致，拒绝跳段。");
            var route = owner.PrepareHostRoute(observed.Unit, observed.SourceSegmentId);
            if (route is null || writes!.IsBlocked(observed.Unit))
                return new(HostHandoffStage.Failed, "下一席位或无线电尚未满足移交条件。");
            var request = owner.Begin(route, initialControl.Generation, initialControl.Epoch,
                initial.ObservationSequence, initial.StandbyFrequencyMHz.Value,
                observed.ContactSource, observed.AvailabilitySource);
            if (request is null) return new(HostHandoffStage.Failed, "V2 未授权当前移交；检查飞行阶段及席位。");
            entry.Request = request;
            entry.Observation = againObservation;
            entry.Cancellation?.Dispose();
            entry.Cancellation = new CancellationTokenSource();
            entry.Status = new(HostHandoffStage.AwaitingReadback, "等待移交复诵。",
                request, resolved.Segments[observed.SegmentIndex].DisplayName,
                resolved.Segments[observed.SegmentIndex + 1].DisplayName, owner.CenterRoutes.AirspaceActive!.Stamp);
            foreach (var item in availabilitySource!(request))
                owner.RecordAvailability(request, item.Observation, item.OriginalEvidence ?? []);
            if (!Current(key, entry))
            {
                CancelEntry(entry, "缺少独立且当前的目标/方向可用性证据，未签发移交。", HostHandoffStage.Failed);
                return entry.Status;
            }
            var phrase = owner.GenerateHandoffPhraseology(request, new AtcPhraseologyTemplateRequest
            {
                Request = new AtcRequest { Callsign = session.Aircraft.Callsign, Station = session.ActiveStation },
                Scenario = AtcPhraseologyScenario.Handoff,
                RouteResolution = owner.CenterRoutes.AirspaceActive!.Resolution,
                CurrentSegmentIndex = observed.SegmentIndex
            });
            if (phrase.Status != AtcPhraseologyStatus.Ready || !Current(key, entry))
            {
                CancelEntry(entry, "移交话术未获授权，未执行调频。", HostHandoffStage.Failed);
                return entry.Status;
            }
            return entry.Status with { NewPhraseology = phrase.Text };
        }
        catch (Exception error)
        {
            if (entry is not null) CancelEntry(entry, "移交申请未完成，未授权调频。", HostHandoffStage.Failed);
            return new(HostHandoffStage.Failed, $"移交申请失败：{error.Message}");
        }
        finally { starting = false; beginningKey = null; beginCancellation = null; sessions.Refresh(); }
    }

    public bool RecordAvailability(string key, ControllerAvailabilityObservation observation, byte[]? originalEvidence = null)
    {
        if (!entries.TryGetValue(key, out var entry) || entry.Request is not { } request
            || !entry.Owner.HasPendingHostHandoff) return false;
        var result = entry.Owner.RecordAvailability(request, observation, originalEvidence ?? []);
        Refresh();
        return result;
    }

    public bool RevokeAvailability(string key)
    {
        if (!entries.TryGetValue(key, out var entry) || entry.Request is not { } request) return false;
        var revoked = entry.Owner.RevokeAvailabilitySource(request);
        CancelEntry(entry, "可用性来源已撤销。");
        return revoked;
    }

    public ControllerContactSnapshotV2? GetContact(string key)
    {
        Refresh();
        return entries.TryGetValue(key, out var entry) && sessions.TryGetSession(key, out var live)
            && ReferenceEquals(live, entry.Session) && ReferenceEquals(entry.Plan, live?.ActiveFlightPlan)
            && ObserveControl() ? entry.Owner.Contact : null;
    }

    public bool RecordContact(string key, ControllerContactObservation observation) =>
        entries.TryGetValue(key, out var entry)
        && TryCapture(key, out var live, out var active, out var current, out _)
        && ReferenceEquals(live, entry.Session) && ReferenceEquals(entry.Plan, active)
        && current.SegmentIndex == entry.Owner.HostSegmentIndex
        && current.SourceSegmentId == entry.Owner.PositionId
        && entry.Owner.TryRecordContact(observation);

    // The independently approved activation is invalidated; no pending receipt can advance the new stamp.
    public bool CancelReleasedRoute(string key, Guid expectedStamp)
    {
        if (!entries.TryGetValue(key, out var entry) || !entry.Owner.CenterRoutes.CancelReroutes(expectedStamp))
            return false;
        entry.ReleaseCancelled = true;
        CancelEntry(entry, "原航链放行代次已撤销，须重新放行。");
        return true;
    }

    public bool RepublishReleasedRoute(string key)
    {
        if (starting || !entries.TryGetValue(key, out var entry)
            || !TryCapture(key, out var session, out var plan, out var observation, out var resolved)
            || !ReferenceEquals(session, entry.Session)) return false;
        CancelEntry(entry, "航链重新放行，旧移交已撤销。");
        if (entry.Owner.PublishHostRoute(resolved, observation.SegmentIndex) is null) return false;
        entry.Plan = plan;
        entry.ReleaseCancelled = false;
        return true;
    }

    public async Task<HostRadioHandoffStatus> ExecuteAuthorizedAsync(string key, CancellationToken token = default)
    {
        Refresh();
        if (sessions.BlocksSpeechHandoff(key))
            return new(HostHandoffStage.Failed, "当前播报/复诵尚未得到设备终态，禁止调频。");
        if (!entries.TryGetValue(key, out var entry) || entry.Busy || outstanding is not null
            || !entry.Owner.HostReadbackCorrect || !Current(key, entry))
            return new(HostHandoffStage.Failed, "尚无当前有效的正确移交复诵，禁止调频。");
        entry.Busy = true;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, entry.Cancellation!.Token);
        linked.CancelAfter(HandoffV2ContractValidator.DefaultMaximumObservationAge);
        try
        {
            if (!await ExecuteStage(key, entry, RadioOperationKind.TuneStandby, linked.Token)
                || !await ExecuteStage(key, entry, RadioOperationKind.ActivateStandby, linked.Token))
            {
                if (entry.Status.Stage != HostHandoffStage.Cancelled)
                    CancelEntry(entry, "无线电回执或独立结算核验失败；未完成移交。", HostHandoffStage.Failed);
                return entry.Status;
            }
            Set(entry, HostHandoffStage.Completed, "备用调谐及激活回执均已核验，已完成移交。");
            return entry.Status;
        }
        catch (Exception)
        {
            if (entry.Status.Stage != HostHandoffStage.Cancelled)
                CancelEntry(entry, "无线电操作取消或失败，未完成移交。", HostHandoffStage.Failed);
            return entry.Status;
        }
        finally
        {
            entry.Busy = false;
            if (outstanding is not null)
                await ReconcileOutstandingAsync();
            sessions.Refresh();
        }
    }

    private async Task<bool> ExecuteStage(string key, Entry entry, RadioOperationKind kind, CancellationToken token)
    {
        if (sessions.BlocksSpeechHandoff(key) || !Current(key, entry) || entry.Request is not { } request) return false;
        Set(entry, kind == RadioOperationKind.TuneStandby ? HostHandoffStage.VerifyingStandby : HostHandoffStage.VerifyingActivation,
            kind == RadioOperationKind.TuneStandby ? "备用频率调谐与验证中。" : "激活备用频率与验证中。");
        var caps = await radio!.ReadCapabilitiesAsync(request.RadioUnit, token).WaitAsync(token);
        var before = await radio.ReadObservationAsync(request, token).WaitAsync(token);
        if (sessions.BlocksSpeechHandoff(key) || !Current(key, entry)) return false;
        var id = Guid.NewGuid().ToString("N");
        outstanding = new(entry, request, id, kind);
        if (!await entry.Owner.DispatchAsync(request, id, kind, caps, before, token))
        {
            if (!writes!.IsBlocked(request.RadioUnit)) outstanding = null;
            return false;
        }
        if (!Current(key, entry)) return false;
        var receipt = await radio.ReadOperationReceiptAsync(request, id, token).WaitAsync(token);
        if (receipt is not null) writes!.TryRecordReceipt(receipt);
        var proof = await radio.ReadSettlementAsync(request, id, kind, token).WaitAsync(token);
        var after = await radio.ReadObservationAsync(request, token).WaitAsync(token);
        if (proof is null || !Current(key, entry)) return false;
        var verified = kind == RadioOperationKind.TuneStandby
            ? entry.Owner.TryVerifyStandby(proof, after)
            : entry.Owner.TryComplete(proof, after);
        if (!writes!.IsBlocked(request.RadioUnit)) outstanding = null;
        return verified;
    }

    /// <summary>Read only; never retries a write. A late result cannot authorize a cancelled request.</summary>
    public async Task<bool> ReconcileOutstandingAsync(CancellationToken token = default)
    {
        ObserveControl();
        if (outstanding is not { } pending || radio is null || writes is null) return true;
        if (pending.Entry.Busy || reconciling) return false;
        if (!writes.IsBlocked(pending.Request.RadioUnit)) { outstanding = null; return true; }
        reconciling = true;
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(HandoffV2ContractValidator.DefaultMaximumObservationAge);
            var proof = await radio.ReadSettlementAsync(pending.Request, pending.Id, pending.Kind, limit.Token).WaitAsync(limit.Token);
            var after = await radio.ReadObservationAsync(pending.Request, limit.Token).WaitAsync(limit.Token);
            if (proof is null || !ReferenceEquals(pending, outstanding)) return false;
            // Revoked operations are released only, never advanced into a new session.
            var resolution = writes.Reconcile(proof, after);
            if (resolution == RadioWriteResolution.StillBlocked) return false;
            outstanding = null;
            return true;
        }
        catch (Exception) { return false; }
        finally { reconciling = false; }
    }
}
