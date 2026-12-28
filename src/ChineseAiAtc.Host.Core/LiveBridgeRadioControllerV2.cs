using System.Diagnostics;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Production V2 radio controller over the live Bridge radio telemetry and
/// command/settlement pipe. Every write is bound to one immutable context and
/// operation ID; receipt/settlement queries are read-only and never resend.
/// </summary>
public sealed class LiveBridgeRadioControllerV2 : IHostRadioControllerV2
{
    private static readonly TimeSpan FreshTelemetry = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan SettlementTimeout = TimeSpan.FromSeconds(2);
    private readonly IBridgeRadioV2Transport transport;
    private readonly Func<HostHandoffControl?> controlSource;
    private readonly TimeProvider clock;
    private readonly object gate = new();
    private readonly Dictionary<string, Operation> operations = new(StringComparer.Ordinal);
    private readonly Dictionary<RadioUnit, string> pendingByRadio = new();

    private sealed class Operation
    {
        public required string OperationId { get; init; }
        public required HandoffOperationContext Context { get; init; }
        public required RadioOperationKind Kind { get; init; }
        public required DateTimeOffset SubmittedAtUtc { get; init; }
        public required RadioOperationReceipt? Receipt { get; set; }
        public required long RawGeneration { get; init; }
        public required long HostGeneration { get; init; }
        public required Guid ProcessInstance { get; init; }
        public ulong BridgeId { get; set; }
        public bool Accepted { get; set; }
        public RadioCommandSettlement? Proof { get; set; }
        public string? UncertainReason { get; set; }
        public bool InFlight { get; set; }
    }

    private sealed record FreshRadioTelemetry(BridgeRadioV2Telemetry Value, DateTimeOffset ObservedAt,
        long HostGeneration, Guid ProcessInstance, long RawGeneration);

    public LiveBridgeRadioControllerV2(IBridgeRadioV2Transport transport,
        Func<HostHandoffControl?>? controlSource = null, TimeProvider? clock = null)
    {
        this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
        this.controlSource = controlSource ?? (() =>
        {
            var latest = transport.LatestTelemetry;
            var fresh = transport.IsConnected && latest is not null
                && latest.CurrentAgeSeconds is >= 0 and <= 2.0;
            return new HostHandoffControl(fresh, fresh ? transport.ConnectionGeneration : 0,
                fresh ? transport.ControlEpoch : 0);
        });
        this.clock = clock ?? TimeProvider.System;
    }

    private DateTimeOffset NowUtc()
    {
        var now = clock.GetUtcNow();
        return now.Offset == TimeSpan.Zero ? now : now.ToUniversalTime();
    }

    private static bool TryUnit(RadioUnit unit) =>
        unit is RadioUnit.COM1 or RadioUnit.COM2;

    private static bool TryKhz(decimal MHz, out int khz)
    {
        var value = MHz * 1000m;
        khz = 0;
        if (value != decimal.Truncate(value) || value < 118000m || value > 136975m)
            return false;
        khz = (int)value;
        return khz % 25 == 0;
    }

    private bool TryReadFresh(out FreshRadioTelemetry fresh)
    {
        fresh = null!;
        if (!transport.IsConnected)
            return false;
        var latest = transport.LatestTelemetry;
        if (latest is null)
            return false;
        var age = latest.CurrentAgeSeconds;
        if (!double.IsFinite(age) || age < 0.0 || age > 2.0)
            return false;
        var generation = transport.ConnectionGeneration;
        var process = transport.ProcessInstance;
        if (generation <= 0 || process == Guid.Empty)
            return false;
        var now = NowUtc();
        if (!BridgeRadioTelemetryParser.TryParseV2(latest.Json, now, out var parsed)
            || parsed.ConnectionGeneration is not { } rawGeneration
            || rawGeneration <= 0 || latest.Generation != (ulong)rawGeneration)
            return false;
        fresh = new FreshRadioTelemetry(parsed, now, generation, process, rawGeneration);
        return true;
    }

    private static BridgeRadioV2UnitTelemetry State(BridgeRadioV2Telemetry t, RadioUnit unit) =>
        unit == RadioUnit.COM1 ? t.Com1 : t.Com2;

    private static RadioAvailabilityStatus Availability(BridgeRadioV2UnitTelemetry state)
    {
        if (state.Available == false)
            return RadioAvailabilityStatus.Unavailable;
        if (state.Available == true && state.Status == 0)
            return RadioAvailabilityStatus.Available;
        if (state.Status is not null && state.Status != 0)
            return RadioAvailabilityStatus.Unavailable;
        return RadioAvailabilityStatus.Unknown;
    }

    private static decimal? Spacing(BridgeRadioV2UnitTelemetry state) => state.SpacingMode switch
    {
        0 => 25m,
        1 => 8.33m,
        _ => null
    };

    private static RadioCapabilitySupport Safety(params bool?[] flags)
    {
        if (flags.Any(flag => flag == false))
            return RadioCapabilitySupport.Unsupported;
        if (flags.Any(flag => flag is null))
            return RadioCapabilitySupport.Unknown;
        return RadioCapabilitySupport.Supported;
    }

    private static bool? Present(int? value) => value is null ? null : true;
    private static bool? Present(long? value) => value is null ? null : true;

    private static RadioCapabilitySupport Presence(bool present) =>
        present ? RadioCapabilitySupport.Supported : RadioCapabilitySupport.Unknown;

    private RadioCapabilitySnapshot UnknownCapabilities(RadioUnit unit, DateTimeOffset now)
    {
        const RadioCapabilitySupport u = RadioCapabilitySupport.Unknown;
        return new(unit, RadioAvailabilityStatus.Unknown, 0, 0, now,
            new(u, u, u, u, u, u, u, u, u, u, u, u), null);
    }

    private bool ControlMatches(HandoffOperationContext context)
    {
        try
        {
            var control = controlSource();
            return control is { Connected: true }
                && control.Generation == context.RadioConnectionGeneration
                && control.Epoch == context.ControlEpoch
                && transport.IsConnected
                && transport.ConnectionGeneration == context.RadioConnectionGeneration;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private bool TransportMatches(Operation operation) =>
        transport.IsConnected && transport.ConnectionGeneration == operation.HostGeneration
        && transport.ProcessInstance == operation.ProcessInstance;

    private bool ControlChanged(HandoffOperationContext context)
    {
        try
        {
            var control = controlSource();
            return control is { Connected: true }
                && (control.Generation != context.RadioConnectionGeneration
                    || control.Epoch != context.ControlEpoch);
        }
        catch (Exception)
        {
            return false;
        }
    }

    // Called under gate. A pending command belongs to one exact host generation
    // and process instance; once either changes, an old command can no longer
    // settle and must not block new commands on that radio forever.
    private void ReleaseStalePending()
    {
        if (!transport.IsConnected) return;
        var generation = transport.ConnectionGeneration;
        var process = transport.ProcessInstance;
        HostHandoffControl? control = null;
        try { control = controlSource(); } catch { }
        var stale = pendingByRadio
            .Where(pair => !operations.TryGetValue(pair.Value, out var operation)
                || operation.HostGeneration != generation
                || operation.ProcessInstance != process
                || (control is { Connected: true } && (operation.Context.RadioConnectionGeneration
                    != control.Generation || operation.Context.ControlEpoch != control.Epoch)))
            .Select(pair => pair.Key)
            .ToArray();
        foreach (var radio in stale)
            pendingByRadio.Remove(radio);
    }

    private RadioObservation EmptyObservation(RadioUnit unit, DateTimeOffset now) =>
        new(unit, RadioAvailabilityStatus.Unknown, null, null, null, 0, 0, now);

    public Task<RadioObservation?> ReadInitialObservationAsync(RadioUnit unit, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!TryUnit(unit))
            return Task.FromResult<RadioObservation?>(EmptyObservation(unit, NowUtc()));
        if (!TryReadFresh(out var fresh))
            return Task.FromResult<RadioObservation?>(EmptyObservation(unit, NowUtc()));
        var state = State(fresh.Value, unit);
        var observation = new RadioObservation(unit, Availability(state),
            state.ActiveKhz is int active ? active / 1000m : null,
            state.StandbyKhz is int standby ? standby / 1000m : null, Spacing(state),
            fresh.HostGeneration, state.ObservationSequence ?? 0, fresh.ObservedAt,
            state.Status is null ? null : state.Status == 0 ? "OK" : $"COM_STATUS_{state.Status}");
        return Task.FromResult<RadioObservation?>(observation);
    }

    public Task<RadioObservation> ReadObservationAsync(HandoffOperationContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        if (!TryUnit(context.RadioUnit) || !TryReadFresh(out var fresh))
            return Task.FromResult(EmptyObservation(context.RadioUnit, NowUtc()));
        if (!ControlMatches(context) || fresh.HostGeneration != context.RadioConnectionGeneration)
            return Task.FromResult(EmptyObservation(context.RadioUnit, NowUtc()));
        var state = State(fresh.Value, context.RadioUnit);
        return Task.FromResult(new RadioObservation(context.RadioUnit, Availability(state),
            state.ActiveKhz is int active ? active / 1000m : null,
            state.StandbyKhz is int standby ? standby / 1000m : null, Spacing(state),
            fresh.HostGeneration, state.ObservationSequence ?? 0, fresh.ObservedAt,
            state.Status is null ? null : state.Status == 0 ? "OK" : $"COM_STATUS_{state.Status}"));
    }

    public Task<RadioCapabilitySnapshot> ReadCapabilitiesAsync(RadioUnit radioUnit,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var now = NowUtc();
        if (!TryUnit(radioUnit) || !TryReadFresh(out var fresh))
            return Task.FromResult(UnknownCapabilities(radioUnit, now));
        var state = State(fresh.Value, radioUnit);
        var generationPresent = fresh.Value.ConnectionGeneration is not null;
        var sequencePresent = state.ObservationSequence is not null && generationPresent;
        var availability = Availability(state);
        bool? spacing25 = state.SpacingMode is int mode ? mode == 0 : null;
        bool? availableSafe = availability == RadioAvailabilityStatus.Unknown ? null : availability == RadioAvailabilityStatus.Available;
        var commandInput = fresh.Value.CommandInputAvailable;
        var settlement = fresh.Value.SettlementSupported;
        var active = Present(state.ActiveKhz);
        var standby = Present(state.StandbyKhz);
        var status = Present(state.Status);
        var spacing = Present(state.SpacingMode);
        var availabilityField = Present(state.Available is null ? null : 1);
        var capabilities = new RadioCapabilitySet(
            ReadActiveFrequency: Safety(active, sequencePresent),
            ReadStandbyFrequency: Safety(standby, sequencePresent),
            WriteStandbyFrequency: Safety(state.StandbyCommandMapped, commandInput, settlement,
                spacing25, availableSafe, sequencePresent),
            SwapActiveStandby: Safety(state.SwapCommandMapped, commandInput, settlement,
                spacing25, availableSafe, sequencePresent),
            ReadAvailability: Presence(state.Available is not null),
            ReadStatus: Presence(state.Status is not null),
            ReadSpacingMode: Presence(state.SpacingMode is not null),
            ObserveTransmitSelection: Safety(Present(fresh.Value.TransmitRadio is null ? null : 1),
                active, sequencePresent),
            DetectManualActiveChange: Safety(active, sequencePresent),
            DetectManualStandbyChange: Safety(standby, sequencePresent),
            TrackInFlightCommands: Safety(commandInput, settlement),
            ConfirmCommandSettled: Safety(commandInput, settlement, active, standby, status,
                spacing, availabilityField, sequencePresent));
        return Task.FromResult(new RadioCapabilitySnapshot(radioUnit, availability,
            fresh.HostGeneration, state.ObservationSequence ?? 0, fresh.ObservedAt,
            capabilities, Spacing(state),
            state.Status is null ? null : state.Status == 0 ? "OK" : $"COM_STATUS_{state.Status}"));
    }

    public Task<RadioOperationReceipt> TuneStandbyAsync(HandoffOperationContext context,
        string operationId, CancellationToken cancellationToken = default) =>
        SendAsync(context, operationId, RadioOperationKind.TuneStandby, cancellationToken);

    public Task<RadioOperationReceipt> ActivateStandbyAsync(HandoffOperationContext context,
        string operationId, CancellationToken cancellationToken = default) =>
        SendAsync(context, operationId, RadioOperationKind.ActivateStandby, cancellationToken);

    private RadioOperationReceipt UnknownReceipt(HandoffOperationContext context, string operationId,
        RadioOperationKind kind, string message)
    {
        var now = NowUtc();
        var submitted = context.StartedAtUtc <= now ? now : context.StartedAtUtc;
        return new(operationId, context.HandoffId, context.RadioUnit,
            context.RadioConnectionGeneration, kind, RadioOperationLifecycleStatus.Unknown,
            context.TargetFrequencyMHz, submitted, message: message);
    }

    private RadioOperationReceipt RejectedReceipt(HandoffOperationContext context, string operationId,
        RadioOperationKind kind, string message)
    {
        var now = NowUtc();
        var submitted = context.StartedAtUtc <= now ? now : context.StartedAtUtc;
        return new(operationId, context.HandoffId, context.RadioUnit,
            context.RadioConnectionGeneration, kind, RadioOperationLifecycleStatus.Rejected,
            context.TargetFrequencyMHz, submitted, message: message);
    }

    private async Task<RadioOperationReceipt> SendAsync(HandoffOperationContext context,
        string operationId, RadioOperationKind kind, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        cancellationToken.ThrowIfCancellationRequested();
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));

        lock (gate)
        {
            if (operations.TryGetValue(operationId, out var existing))
            {
                if (existing.Kind != kind || existing.Context != context)
                    return UnknownReceipt(context, operationId, kind, "operation_id_conflict");
                return existing.Receipt ?? UnknownReceipt(context, operationId, kind, "operation_pending");
            }
            ReleaseStalePending();
            if (pendingByRadio.ContainsKey(context.RadioUnit))
                return RejectedReceipt(context, operationId, kind, "request_pending");
        }

        if (!TryUnit(context.RadioUnit))
            return StoreRejected(context, operationId, kind, "unsupported_radio");
        if (!ControlMatches(context))
            return StoreRejected(context, operationId, kind, "control_generation_or_epoch_mismatch");
        if (!TryReadFresh(out var fresh) || fresh.HostGeneration != context.RadioConnectionGeneration
            || fresh.ProcessInstance == Guid.Empty)
            return StoreRejected(context, operationId, kind, "stale_readback");
        if (!TryKhz(context.ExpectedActiveFrequencyMHz, out var expectedActiveKhz)
            || !TryKhz(context.TargetFrequencyMHz, out var targetKhz))
            return StoreRejected(context, operationId, kind, "frequency_changed_or_unknown");
        var state = State(fresh.Value, context.RadioUnit);
        if (Availability(state) != RadioAvailabilityStatus.Available
            || state.Status != 0 || state.SpacingMode != 0 || context.TargetSpacingKHz != 25m)
            return StoreRejected(context, operationId, kind, "radio_capability_or_spacing_unsafe");
        if (state.ActiveKhz != expectedActiveKhz
            || state.ObservationSequence is not long baseline || baseline <= context.RadioObservationSequenceBaseline)
            return StoreRejected(context, operationId, kind, "frequency_changed_or_unknown");

        int expectedStandbyKhz;
        if (kind == RadioOperationKind.TuneStandby)
        {
            if (context.ExpectedStandbyFrequencyMHz is not { } expectedStandbyMHz
                || !TryKhz(expectedStandbyMHz, out var expectedStandby)
                || state.StandbyKhz != expectedStandby
                || targetKhz == expectedActiveKhz || targetKhz == expectedStandby)
                return StoreRejected(context, operationId, kind, "frequency_changed_or_unknown");
            expectedStandbyKhz = expectedStandby;
        }
        else
        {
            if (context.ExpectedStandbyFrequencyMHz is not { } expectedStandbyMHz
                || !TryKhz(expectedStandbyMHz, out var expectedStandby)
                || state.StandbyKhz != expectedStandby
                || expectedStandby != targetKhz || targetKhz == expectedActiveKhz)
                return StoreRejected(context, operationId, kind, "frequency_changed_or_unknown");
            expectedStandbyKhz = expectedStandby;
        }
        if (fresh.Value.CommandInputAvailable != true || fresh.Value.SettlementSupported != true
            || (kind == RadioOperationKind.TuneStandby
                ? state.StandbyCommandMapped != true
                : state.SwapCommandMapped != true))
            return StoreRejected(context, operationId, kind, "radio_command_not_supported");

        var submittedAt = NowUtc();
        var operation = new Operation
        {
            OperationId = operationId, Context = context, Kind = kind, SubmittedAtUtc = submittedAt,
            Receipt = null, RawGeneration = fresh.RawGeneration,
            HostGeneration = fresh.HostGeneration, ProcessInstance = fresh.ProcessInstance,
            BridgeId = 0, Accepted = false, InFlight = true
        };
        lock (gate)
        {
            if (operations.ContainsKey(operationId) || pendingByRadio.ContainsKey(context.RadioUnit))
                return UnknownReceipt(context, operationId, kind, "request_pending");
            operations[operationId] = operation;
            pendingByRadio[context.RadioUnit] = operationId;
        }

        BridgeRadioCommandResult result;
        try
        {
            result = await transport.SendRadioCommandAsync(
                kind == RadioOperationKind.TuneStandby
                    ? BridgeRadioCommandKind.Standby : BridgeRadioCommandKind.Swap,
                context.RadioUnit, expectedActiveKhz, expectedStandbyKhz,
                kind == RadioOperationKind.TuneStandby ? targetKhz : null,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            lock (gate)
            {
                operation.InFlight = false;
                // Cancellation may happen after the write; keep the operation
                // pending for this generation but expose an unknown receipt.
                operation.Receipt ??= UnknownReceipt(context, operationId, kind, "operation_cancelled");
            }
            throw;
        }
        catch
        {
            var unknown = UnknownReceipt(context, operationId, kind, "bridge_transport_failed");
            lock (gate)
            {
                operation.InFlight = false;
                operation.Receipt = unknown;
            }
            return unknown;
        }

        lock (gate)
        {
            operation.InFlight = false;
            var accepted = result.Accepted && result.Id != 0 && operation.RawGeneration > 0 && result.Generation == (ulong)operation.RawGeneration;
            if (!accepted)
            {
                // An accepted bridge receipt whose generation/id does not match
                // is not a definite rejection: the write may already have been
                // transmitted. Keep the radio pending and report unknown.
                var uncertain = result.Accepted || result.Reason is "host_ack_timeout"
                    or "bridge_write_failed" or "bridge_transport_failed";
                var rejected = uncertain
                    ? UnknownReceipt(context, operationId, kind, result.Reason)
                    : RejectedReceipt(context, operationId, kind, result.Reason);
                operation.Receipt = rejected;
                if (!uncertain) pendingByRadio.Remove(context.RadioUnit);
                return rejected;
            }

            operation.BridgeId = result.Id;
            operation.Accepted = true;
            operation.Receipt = new RadioOperationReceipt(operationId, context.HandoffId,
                context.RadioUnit, context.RadioConnectionGeneration, kind,
                RadioOperationLifecycleStatus.Submitted, context.TargetFrequencyMHz,
                submittedAt, message: result.Reason);
            return operation.Receipt;
        }
    }

    private RadioOperationReceipt StoreRejected(HandoffOperationContext context, string operationId,
        RadioOperationKind kind, string reason)
    {
        var receipt = RejectedReceipt(context, operationId, kind, reason);
        lock (gate) operations.TryAdd(operationId, new Operation
        {
            OperationId = operationId, Context = context, Kind = kind,
            SubmittedAtUtc = receipt.SubmittedAtUtc, Receipt = receipt,
            RawGeneration = 0, HostGeneration = context.RadioConnectionGeneration,
            ProcessInstance = Guid.Empty, BridgeId = 0, Accepted = false
        });
        return receipt;
    }

    public Task<RadioOperationReceipt> ReadOperationReceiptAsync(HandoffOperationContext context,
        string operationId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        cancellationToken.ThrowIfCancellationRequested();
        Operation? operation;
        lock (gate)
        {
            ReleaseStalePending();
            operations.TryGetValue(operationId, out operation);
        }
        if (operation is null || operation.Context != context)
            return Task.FromResult(UnknownReceipt(context, operationId,
                operation?.Kind ?? RadioOperationKind.TuneStandby, "operation_not_found"));
        if (!operation.Accepted)
            return Task.FromResult(operation.Receipt
                ?? UnknownReceipt(context, operationId, operation.Kind, "operation_not_submitted"));
        return CompleteReceiptAsync(operation, cancellationToken);
    }

    private async Task<RadioOperationReceipt> CompleteReceiptAsync(Operation operation,
        CancellationToken cancellationToken)
    {
        if (operation.Proof is not null)
            return AppliedReceipt(operation, operation.Proof);
        if (operation.UncertainReason is not null)
            return UnknownReceipt(operation.Context, operation.OperationId, operation.Kind,
                operation.UncertainReason);
        if (!TransportMatches(operation) || ControlChanged(operation.Context))
        {
            MarkUncertain(operation, "control_or_transport_changed");
            return UnknownReceipt(operation.Context, operation.OperationId, operation.Kind,
                operation.UncertainReason!);
        }
        if (!ControlMatches(operation.Context))
            return UnknownReceipt(operation.Context, operation.OperationId, operation.Kind,
                "control_not_current");
        var proof = await EnsureSettlementAsync(operation, cancellationToken).ConfigureAwait(false);
        if (proof is null)
            return operation.UncertainReason is not null
                ? UnknownReceipt(operation.Context, operation.OperationId, operation.Kind,
                    operation.UncertainReason)
                : operation.Receipt!;
        return AppliedReceipt(operation, proof);
    }

    private static RadioOperationReceipt AppliedReceipt(Operation operation, RadioCommandSettlement proof)
    {
        var receipt = new RadioOperationReceipt(operation.OperationId, operation.Context.HandoffId,
            operation.Context.RadioUnit, operation.Context.RadioConnectionGeneration,
            operation.Kind, RadioOperationLifecycleStatus.ObservedApplied,
            operation.Context.TargetFrequencyMHz, operation.SubmittedAtUtc,
            proof.SettledAtUtc, proof.Sequence, "bridge_settlement_observed");
        operation.Receipt = receipt;
        return receipt;
    }

    public Task<RadioCommandSettlement?> ReadSettlementAsync(HandoffOperationContext request,
        string operationId, RadioOperationKind kind, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        token.ThrowIfCancellationRequested();
        Operation? operation;
        lock (gate)
        {
            ReleaseStalePending();
            operations.TryGetValue(operationId, out operation);
        }
        if (operation is null || operation.Context != request || operation.Kind != kind
            || !operation.Accepted)
            return Task.FromResult<RadioCommandSettlement?>(null);
        return SettleAsync(operation, token);
    }

    private async Task<RadioCommandSettlement?> SettleAsync(Operation operation, CancellationToken token)
    {
        var proof = await EnsureSettlementAsync(operation, token).ConfigureAwait(false);
        if (proof is null || !ControlMatches(operation.Context) || !TransportMatches(operation))
            return null;
        return proof;
    }

    private void MarkUncertain(Operation operation, string reason)
    {
        lock (gate) operation.UncertainReason ??= reason;
    }

    private async Task<RadioCommandSettlement?> EnsureSettlementAsync(Operation operation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (operation.Proof is { } cached)
            return ControlMatches(operation.Context) && TransportMatches(operation) ? cached : null;
        if (operation.UncertainReason is not null)
            return null;
        if (!TransportMatches(operation) || ControlChanged(operation.Context))
        {
            MarkUncertain(operation, "control_or_transport_changed");
            return null;
        }
        if (!ControlMatches(operation.Context))
            return null;
        BridgeRadioSettlement? bridge;
        try
        {
            bridge = await transport.WaitForRadioSettlementAsync(operation.BridgeId, cancellationToken)
                .WaitAsync(SettlementTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            MarkUncertain(operation, "settlement_timeout");
            return null;
        }
        catch (OperationCanceledException)
        {
            MarkUncertain(operation, "settlement_cancelled");
            throw;
        }
        if (bridge is null)
        {
            MarkUncertain(operation, "settlement_missing_or_timeout");
            return null;
        }
        if (!TransportMatches(operation) || ControlChanged(operation.Context))
        {
            MarkUncertain(operation, "control_or_transport_changed");
            return null;
        }
        if (!ControlMatches(operation.Context))
            return null;
        var expectedBridgeKind = operation.Kind == RadioOperationKind.TuneStandby
            ? BridgeRadioCommandKind.Standby : BridgeRadioCommandKind.Swap;
        var settledAt = bridge.SettledAtUtc;
        if (bridge.Id != operation.BridgeId || bridge.Generation != (ulong)operation.RawGeneration
            || bridge.Kind != expectedBridgeKind || bridge.Radio != operation.Context.RadioUnit
            || settledAt.Offset != TimeSpan.Zero || settledAt == default
            || settledAt < operation.SubmittedAtUtc || settledAt > NowUtc()
            || bridge.Sequence == 0 || bridge.Sequence > long.MaxValue)
        {
            MarkUncertain(operation, "settlement_invalid_or_stale");
            return null;
        }
        if (!TryKhz(operation.Context.ExpectedActiveFrequencyMHz, out var expectedActive)
            || !TryKhz(operation.Context.TargetFrequencyMHz, out var target)
            || operation.Context.ExpectedStandbyFrequencyMHz is not { } expectedStandbyMHz
            || !TryKhz(expectedStandbyMHz, out var expectedStandby)
            || (operation.Kind == RadioOperationKind.ActivateStandby
                && (expectedStandby != target || target == expectedActive))
            || bridge.Sequence <= (ulong)operation.Context.RadioObservationSequenceBaseline)
        {
            MarkUncertain(operation, "settlement_invalid_or_stale");
            return null;
        }
        if (operation.Kind == RadioOperationKind.TuneStandby)
        {
            if (bridge.ActiveKhz != expectedActive || bridge.StandbyKhz != target)
            {
                MarkUncertain(operation, "settlement_post_state_mismatch");
                return null;
            }
        }
        else if (bridge.ActiveKhz != target || bridge.StandbyKhz != expectedActive)
        {
            MarkUncertain(operation, "settlement_post_state_mismatch");
            return null;
        }

        var deadline = Stopwatch.GetTimestamp() + (long)(SettlementTimeout.TotalSeconds * Stopwatch.Frequency);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!TransportMatches(operation) || ControlChanged(operation.Context))
            {
                MarkUncertain(operation, "control_or_transport_changed");
                return null;
            }
            if (!ControlMatches(operation.Context))
                return null;
            if (TryReadFresh(out var after)
                && after.ProcessInstance == operation.ProcessInstance
                && after.HostGeneration == operation.HostGeneration
                && after.Value.ConnectionGeneration == operation.RawGeneration
                && State(after.Value, operation.Context.RadioUnit).ObservationSequence is long sequence
                && sequence > (long)bridge.Sequence
                && NowUtc() >= settledAt)
                break;
            if (Stopwatch.GetTimestamp() >= deadline)
            {
                MarkUncertain(operation, "post_settlement_telemetry_timeout");
                return null;
            }
            try
            {
                await Task.Delay(50, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                MarkUncertain(operation, "post_settlement_telemetry_cancelled");
                throw;
            }
        }

        var proof = new RadioCommandSettlement(operation.Context, operation.OperationId,
            operation.Kind, operation.HostGeneration, operation.Context.ControlEpoch,
            (long)bridge.Sequence, settledAt);
        lock (gate)
        {
            if (operation.UncertainReason is not null)
                return null;
            operation.Proof = proof;
            pendingByRadio.Remove(operation.Context.RadioUnit);
        }
        return proof;
    }
}
