using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Additive V2 adapter contract. Existing IRadioController and M1-09 behavior stay unchanged.
/// Every write is bound to the immutable context and an idempotent operation ID.
/// </summary>
public interface IRadioControllerV2
{
    Task<RadioCapabilitySnapshot> ReadCapabilitiesAsync(
        RadioUnit radioUnit, CancellationToken cancellationToken = default);

    Task<RadioObservation> ReadObservationAsync(
        HandoffOperationContext context, CancellationToken cancellationToken = default);

    /// <summary>Submitted is not success; reconcile the receipt/readback before continuing.</summary>
    Task<RadioOperationReceipt> TuneStandbyAsync(
        HandoffOperationContext context, string operationId, CancellationToken cancellationToken = default);

    /// <summary>An Unknown result must never be blindly retried.</summary>
    Task<RadioOperationReceipt> ActivateStandbyAsync(
        HandoffOperationContext context, string operationId, CancellationToken cancellationToken = default);

    /// <summary>Read-only reconciliation for an existing operation ID; it must not issue another write.</summary>
    Task<RadioOperationReceipt> ReadOperationReceiptAsync(
        HandoffOperationContext context, string operationId, CancellationToken cancellationToken = default);
}
