using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Positive evidence from the adapter that this exact command can no longer
/// change the device. Sequence belongs to the CURRENT connection's radio stream.
/// A terminal receipt, cancellation or reconnect alone cannot supply this proof.
/// </summary>
public sealed record RadioCommandSettlement(
    HandoffOperationContext Request, string OperationId, RadioOperationKind Kind,
    long ConnectionGeneration, long ControlEpoch, long Sequence, DateTimeOffset SettledAtUtc);

public enum RadioWriteResolution { StillBlocked, ReleasedUnconfirmed, Verified }

/// <summary>
/// Share one instance across all sessions on a Bridge, including reconnects.
/// The Host owns route/readback authorization and must advance control on
/// revocation. This service never changes a station or grants a clearance.
/// </summary>
public sealed class RadioWriteCoordinatorV2
{
    private sealed class Pending(HandoffOperationContext request, string id,
        RadioOperationKind kind, long baseline, DateTimeOffset issuedAt, CancellationToken cancellation)
    {
        public HandoffOperationContext Request { get; } = request;
        public string Id { get; } = id;
        public RadioOperationKind Kind { get; } = kind;
        public long Baseline { get; } = baseline;
        public DateTimeOffset IssuedAt { get; } = issuedAt;
        public bool Revoked { get; set; }
        public bool Cancelled => Revoked || cancellation.IsCancellationRequested;
        public bool Returned { get; set; }
        public bool Terminal { get; set; }
        public RadioOperationReceipt? Applied { get; set; }
    }

    private readonly object sync = new();
    private readonly IRadioControllerV2 radio;
    private readonly TimeProvider clock;
    private readonly Dictionary<RadioUnit, Pending> pending = new();
    private readonly Dictionary<RadioUnit, long> lastRead = new();
    private readonly HashSet<string> operationIds = new(StringComparer.Ordinal);
    // A handoff is consumed on dispatch. Only a verified tune can authorize
    // its single continuation to swap, with the same immutable context.
    private readonly HashSet<(string Session, string Handoff)> attempts = new();
    private readonly Dictionary<RadioUnit, HandoffOperationContext> prepared = new();
    private long generation;
    private long epoch;
    private DateTimeOffset controlChangedAt;

    public RadioWriteCoordinatorV2(IRadioControllerV2 radio, long connectionGeneration,
        long controlEpoch, TimeProvider? clock = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(connectionGeneration);
        ArgumentOutOfRangeException.ThrowIfNegative(controlEpoch);
        this.radio = radio ?? throw new ArgumentNullException(nameof(radio));
        this.clock = clock ?? TimeProvider.System;
        generation = connectionGeneration;
        epoch = controlEpoch;
    }

    public bool IsBlocked(RadioUnit unit)
    {
        lock (sync) return pending.ContainsKey(unit);
    }

    public bool AdvanceControl(long connectionGeneration, long controlEpoch)
    {
        lock (sync)
        {
            if (connectionGeneration < generation || controlEpoch < epoch
                || (connectionGeneration == generation && controlEpoch == epoch)) return false;
            if (connectionGeneration != generation) lastRead.Clear();
            prepared.Clear();
            generation = connectionGeneration;
            epoch = controlEpoch;
            controlChangedAt = clock.GetUtcNow();
            // Retain pending commands across takeover and reconnect.
            return true;
        }
    }

    // Sessions use the same short critical section as dispatch and settlement.
    // Never await an adapter while holding this lock.
    internal object SessionGate => sync;
    internal DateTimeOffset UtcNow => clock.GetUtcNow();

    // Caller holds SessionGate. A peer session may have started a new write
    // on this COM, or settled it without changing the connection generation.
    internal bool IsCurrentRead(HandoffOperationContext request, RadioObservation read) =>
        Current(request) && !pending.ContainsKey(request.RadioUnit)
        && lastRead.TryGetValue(request.RadioUnit, out var sequence)
        && sequence == read.ObservationSequence;

    internal void Revoke(HandoffOperationContext request)
    {
        lock (sync)
        {
            var unit = request.RadioUnit;
            if (pending.TryGetValue(unit, out var write) && write.Request == request)
                write.Revoked = true;
            if (prepared.GetValueOrDefault(unit) == request) prepared.Remove(unit);
        }
    }

    internal bool Current(HandoffOperationContext request) =>
        request.RadioConnectionGeneration == generation && request.ControlEpoch == epoch;

    /// <summary>
    /// True means dispatched only. Adapter methods must enqueue synchronously
    /// without blocking and recheck generation and epoch at the device boundary.
    /// </summary>
    public async Task<bool> TryDispatchAsync(HandoffOperationContext request, string operationId,
        RadioOperationKind kind, RadioCapabilitySnapshot capabilities, RadioObservation before,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(capabilities);
        ArgumentNullException.ThrowIfNull(before);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        Pending write;
        Task<RadioOperationReceipt> result;
        lock (sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var now = clock.GetUtcNow();
            var unit = request.RadioUnit;
            var key = (request.SessionId, request.HandoffId);
            var continuation = kind == RadioOperationKind.ActivateStandby
                && prepared.GetValueOrDefault(unit) == request;
            if (!Current(request) || request.StartedAtUtc < controlChangedAt
                || pending.ContainsKey(unit) || operationIds.Contains(operationId)
                || (!continuation && (attempts.Contains(key)
                    || request.RadioObservationSequenceBaseline < lastRead.GetValueOrDefault(unit)))
                || !HandoffV2ContractValidator.HasSafeRadioCapabilities(request, capabilities, now, out _)
                || capabilities.SpacingKHz != request.TargetSpacingKHz
                || capabilities.ObservedAtUtc > now || before.ObservedAtUtc > now
                || before.StandbyFrequencyMHz is null
                || before.ObservationSequence <= lastRead.GetValueOrDefault(unit)
                || request.ExpectedActiveFrequencyMHz == request.TargetFrequencyMHz)
                return false;

            var ready = kind switch
            {
                RadioOperationKind.TuneStandby =>
                    HandoffV2ContractValidator.IsOriginalRadioState(request, before, now),
                RadioOperationKind.ActivateStandby =>
                    HandoffV2ContractValidator.IsStandbyPreparedForTarget(request, before, now),
                _ => false
            };
            if (!ready) return false;

            write = new Pending(request, operationId, kind,
                Math.Max(before.ObservationSequence, capabilities.ObservationSequence), now, cancellationToken);
            pending.Add(unit, write);
            operationIds.Add(operationId);
            attempts.Add(key);
            prepared.Remove(unit);
            try
            {
                result = kind == RadioOperationKind.TuneStandby
                    ? radio.TuneStandbyAsync(request, operationId, cancellationToken)
                    : radio.ActivateStandbyAsync(request, operationId, cancellationToken);
            }
            catch
            {
                write.Returned = true;
                write.Terminal = true;
                throw;
            }
        }

        RadioOperationReceipt receipt;
        try { receipt = await result.ConfigureAwait(false); }
        catch
        {
            lock (sync)
            {
                write.Returned = true;
                write.Terminal = true;
            }
            throw;
        }
        lock (sync)
        {
            write.Returned = true;
            if (receipt is null || !Record(write, receipt)) write.Terminal = true;
        }
        return true;
    }

    /// <summary>Feed a read-only query after Submitted. Never resends a write.</summary>
    public bool TryRecordReceipt(RadioOperationReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        lock (sync)
            return pending.TryGetValue(receipt.RadioUnit, out var write)
                && write.Returned && Record(write, receipt);
    }

    private bool Record(Pending write, RadioOperationReceipt receipt)
    {
        var now = clock.GetUtcNow();
        if (write.Terminal || write.Cancelled || !Current(write.Request)
            || receipt.SubmittedAtUtc < write.IssuedAt || receipt.SubmittedAtUtc > now
            || !HandoffV2ContractValidator.IsCorrelatedReceipt(write.Request, receipt, write.Id, write.Kind))
            return false;

        write.Terminal = receipt.IsTerminal;
        if (receipt.ObservationSequence > write.Baseline && receipt.ObservedAtUtc <= now
            && HandoffV2ContractValidator.IsAppliedReceiptForCurrentContext(
                write.Request, receipt, write.Id, write.Kind, now))
            write.Applied = receipt;
        return true;
    }

    /// <summary>
    /// A fresh, independent read AFTER settlement releases the device. A revoked
    /// or uncertain command cannot become a success, even if the target matches.
    /// </summary>
    public RadioWriteResolution Reconcile(RadioCommandSettlement proof, RadioObservation after)
    {
        ArgumentNullException.ThrowIfNull(proof);
        ArgumentNullException.ThrowIfNull(after);
        lock (sync)
        {
            var now = clock.GetUtcNow();
            var unit = after.RadioUnit;
            if (!pending.TryGetValue(unit, out var write) || !write.Returned
                || write.Request != proof.Request || write.Id != proof.OperationId || write.Kind != proof.Kind
                || (Current(write.Request) && !write.Cancelled && !write.Terminal)
                || proof.ConnectionGeneration != generation || proof.ControlEpoch != epoch
                || proof.SettledAtUtc.Offset != TimeSpan.Zero || proof.SettledAtUtc < write.IssuedAt
                || proof.SettledAtUtc < controlChangedAt || proof.Sequence <= 0
                || (generation == write.Request.RadioConnectionGeneration
                    && (proof.Sequence <= write.Baseline || proof.Sequence <= write.Applied?.ObservationSequence
                        || proof.SettledAtUtc < write.Applied?.ObservedAtUtc))
                || after.ConnectionGeneration != generation || after.ObservationSequence <= proof.Sequence
                || after.ObservedAtUtc < proof.SettledAtUtc || after.ObservedAtUtc > now
                || now - after.ObservedAtUtc > HandoffV2ContractValidator.DefaultMaximumObservationAge
                || after.Availability != RadioAvailabilityStatus.Available
                || after.ActiveFrequencyMHz is null || after.StandbyFrequencyMHz is null || after.SpacingKHz is null)
                return RadioWriteResolution.StillBlocked;

            pending.Remove(unit);
            lastRead[unit] = after.ObservationSequence;
            var request = write.Request;
            if (!Current(request) || write.Cancelled || write.Applied is null)
                return RadioWriteResolution.ReleasedUnconfirmed;

            if (write.Kind == RadioOperationKind.TuneStandby)
            {
                if (!HandoffV2ContractValidator.IsStandbyPreparedForTarget(request, after, now))
                    return RadioWriteResolution.ReleasedUnconfirmed;
                prepared[unit] = request;
                return RadioWriteResolution.Verified;
            }
            return HandoffV2ContractValidator.IsTargetFrequencyActive(request, after, now)
                && after.StandbyFrequencyMHz == request.ExpectedActiveFrequencyMHz
                ? RadioWriteResolution.Verified : RadioWriteResolution.ReleasedUnconfirmed;
        }
    }
}
