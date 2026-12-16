namespace ChineseAiAtc.Core.Models;

public enum RadioCapabilitySupport { Unknown, Unsupported, Supported }
public enum RadioAvailabilityStatus { Unknown, Available, Unavailable }
public enum RadioOperationLifecycleStatus { Submitted, ObservedApplied, Rejected, TimedOut, Unknown, Cancelled }

/// <summary>Unknown never grants permission to use a radio capability.</summary>
public sealed record RadioCapabilitySet(
    RadioCapabilitySupport ReadActiveFrequency,
    RadioCapabilitySupport ReadStandbyFrequency,
    RadioCapabilitySupport WriteStandbyFrequency,
    RadioCapabilitySupport SwapActiveStandby,
    RadioCapabilitySupport ReadAvailability,
    RadioCapabilitySupport ReadStatus,
    RadioCapabilitySupport ReadSpacingMode,
    RadioCapabilitySupport ObserveTransmitSelection,
    RadioCapabilitySupport DetectManualActiveChange,
    RadioCapabilitySupport DetectManualStandbyChange,
    RadioCapabilitySupport TrackInFlightCommands,
    RadioCapabilitySupport ConfirmCommandSettled)
{
    public bool SupportsSafeStandbyHandoff =>
        ReadActiveFrequency == RadioCapabilitySupport.Supported
        && ReadStandbyFrequency == RadioCapabilitySupport.Supported
        && WriteStandbyFrequency == RadioCapabilitySupport.Supported
        && SwapActiveStandby == RadioCapabilitySupport.Supported
        && ReadAvailability == RadioCapabilitySupport.Supported
        && ReadStatus == RadioCapabilitySupport.Supported
        && ReadSpacingMode == RadioCapabilitySupport.Supported
        && ObserveTransmitSelection == RadioCapabilitySupport.Supported
        && DetectManualActiveChange == RadioCapabilitySupport.Supported
        && DetectManualStandbyChange == RadioCapabilitySupport.Supported
        && TrackInFlightCommands == RadioCapabilitySupport.Supported
        && ConfirmCommandSettled == RadioCapabilitySupport.Supported;
}

/// <summary>Per-COM capability snapshot scoped to one simulator connection generation.</summary>
public sealed record RadioCapabilitySnapshot
{
    public RadioCapabilitySnapshot(
        RadioUnit radioUnit, RadioAvailabilityStatus availability,
        long connectionGeneration, long observationSequence,
        DateTimeOffset observedAtUtc, RadioCapabilitySet capabilities,
        decimal? spacingKHz = null, string? statusCode = null)
    {
        if (!Enum.IsDefined(radioUnit)) throw new ArgumentOutOfRangeException(nameof(radioUnit));
        if (!Enum.IsDefined(availability)) throw new ArgumentOutOfRangeException(nameof(availability));
        if (connectionGeneration < 0 || observationSequence < 0)
            throw new ArgumentOutOfRangeException(nameof(connectionGeneration));
        if (observedAtUtc == default || observedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("A non-default UTC observation time is required.", nameof(observedAtUtc));
        if (spacingKHz is <= 0) throw new ArgumentOutOfRangeException(nameof(spacingKHz));
        ArgumentNullException.ThrowIfNull(capabilities);
        RadioUnit = radioUnit;
        Availability = availability;
        ConnectionGeneration = connectionGeneration;
        ObservationSequence = observationSequence;
        ObservedAtUtc = observedAtUtc;
        Capabilities = capabilities;
        SpacingKHz = spacingKHz;
        StatusCode = statusCode;
    }

    public RadioUnit RadioUnit { get; }
    public RadioAvailabilityStatus Availability { get; }
    public long ConnectionGeneration { get; }
    public long ObservationSequence { get; }
    public DateTimeOffset ObservedAtUtc { get; }
    public RadioCapabilitySet Capabilities { get; }
    public decimal? SpacingKHz { get; }
    public string? StatusCode { get; }
    public bool CanSafelyExecuteStandbyHandoff =>
        Availability == RadioAvailabilityStatus.Available && Capabilities.SupportsSafeStandbyHandoff;

    public bool IsFreshAt(DateTimeOffset nowUtc, TimeSpan maxAge) =>
        nowUtc.Offset == TimeSpan.Zero
        && maxAge > TimeSpan.Zero
        && ObservedAtUtc <= nowUtc.AddSeconds(1)
        && nowUtc - ObservedAtUtc <= maxAge;
}

/// <summary>Sequenced radio state observation; sequence is monotonic within a connection generation.</summary>
public sealed record RadioObservation
{
    public RadioObservation(
        RadioUnit radioUnit, RadioAvailabilityStatus availability,
        decimal? activeFrequencyMHz, decimal? standbyFrequencyMHz, decimal? spacingKHz,
        long connectionGeneration, long observationSequence,
        DateTimeOffset observedAtUtc, string? statusCode = null)
    {
        if (!Enum.IsDefined(radioUnit)) throw new ArgumentOutOfRangeException(nameof(radioUnit));
        if (!Enum.IsDefined(availability)) throw new ArgumentOutOfRangeException(nameof(availability));
        if (activeFrequencyMHz is <= 0) throw new ArgumentOutOfRangeException(nameof(activeFrequencyMHz));
        if (standbyFrequencyMHz is <= 0) throw new ArgumentOutOfRangeException(nameof(standbyFrequencyMHz));
        if (spacingKHz is <= 0) throw new ArgumentOutOfRangeException(nameof(spacingKHz));
        if (connectionGeneration < 0 || observationSequence < 0)
            throw new ArgumentOutOfRangeException(nameof(connectionGeneration));
        if (observedAtUtc == default || observedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("A non-default UTC observation time is required.", nameof(observedAtUtc));
        RadioUnit = radioUnit;
        Availability = availability;
        ActiveFrequencyMHz = activeFrequencyMHz;
        StandbyFrequencyMHz = standbyFrequencyMHz;
        SpacingKHz = spacingKHz;
        ConnectionGeneration = connectionGeneration;
        ObservationSequence = observationSequence;
        ObservedAtUtc = observedAtUtc;
        StatusCode = statusCode;
    }

    public RadioUnit RadioUnit { get; }
    public RadioAvailabilityStatus Availability { get; }
    public decimal? ActiveFrequencyMHz { get; }
    public decimal? StandbyFrequencyMHz { get; }
    public decimal? SpacingKHz { get; }
    public long ConnectionGeneration { get; }
    public long ObservationSequence { get; }
    public DateTimeOffset ObservedAtUtc { get; }
    public string? StatusCode { get; }
}

/// <summary>Submitted is non-terminal; only ObservedApplied may commit a handoff.</summary>
public sealed record RadioOperationReceipt
{
    public RadioOperationReceipt(
        string operationId, string handoffId, RadioUnit radioUnit,
        long connectionGeneration, RadioOperationLifecycleStatus status,
        decimal? requestedFrequencyMHz, DateTimeOffset submittedAtUtc,
        DateTimeOffset? observedAtUtc = null, long? observationSequence = null,
        string? message = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(handoffId);
        if (!Enum.IsDefined(radioUnit)) throw new ArgumentOutOfRangeException(nameof(radioUnit));
        if (connectionGeneration < 0) throw new ArgumentOutOfRangeException(nameof(connectionGeneration));
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        if (requestedFrequencyMHz is <= 0) throw new ArgumentOutOfRangeException(nameof(requestedFrequencyMHz));
        if (submittedAtUtc == default || submittedAtUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("A non-default UTC submission time is required.", nameof(submittedAtUtc));
        if ((observedAtUtc is null) != (observationSequence is null))
            throw new ArgumentException("Observation time and sequence must be supplied together.");
        if (observedAtUtc is not null && (observedAtUtc.Value == default || observedAtUtc.Value.Offset != TimeSpan.Zero))
            throw new ArgumentException("An observation time must be UTC.", nameof(observedAtUtc));
        if (observationSequence is < 0) throw new ArgumentOutOfRangeException(nameof(observationSequence));
        if (status == RadioOperationLifecycleStatus.ObservedApplied
            && (observedAtUtc is null || observationSequence is null || requestedFrequencyMHz is null))
            throw new ArgumentException("ObservedApplied requires a requested frequency and a sequenced readback.");
        if (status != RadioOperationLifecycleStatus.ObservedApplied
            && (observedAtUtc is not null || observationSequence is not null))
            throw new ArgumentException("Only ObservedApplied receipts may carry an applied-state readback.");
        OperationId = operationId;
        HandoffId = handoffId;
        RadioUnit = radioUnit;
        ConnectionGeneration = connectionGeneration;
        Status = status;
        RequestedFrequencyMHz = requestedFrequencyMHz;
        SubmittedAtUtc = submittedAtUtc;
        ObservedAtUtc = observedAtUtc;
        ObservationSequence = observationSequence;
        Message = message ?? string.Empty;
    }

    public string OperationId { get; }
    public string HandoffId { get; }
    public RadioUnit RadioUnit { get; }
    public long ConnectionGeneration { get; }
    public RadioOperationLifecycleStatus Status { get; }
    public decimal? RequestedFrequencyMHz { get; }
    public DateTimeOffset SubmittedAtUtc { get; }
    public DateTimeOffset? ObservedAtUtc { get; }
    public long? ObservationSequence { get; }
    public string Message { get; }
    public bool IsTerminal => Status != RadioOperationLifecycleStatus.Submitted;
    public bool CanCommit => Status == RadioOperationLifecycleStatus.ObservedApplied;
}
