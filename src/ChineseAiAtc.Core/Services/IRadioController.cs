using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Simulator-independent contract for reading and operating COM radios.
/// Implementations belong in a simulator bridge; Core contains no SimConnect I/O.
/// </summary>
public interface IRadioController
{
    Task<RadioState> ReadStateAsync(
        RadioUnit radioUnit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tunes only the standby side. It must not silently change the active frequency.
    /// </summary>
    Task<RadioOperationResult> TuneStandbyAsync(
        RadioUnit radioUnit,
        decimal frequencyMHz,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Activates the current standby frequency. The caller must read the radio again
    /// and verify the observed active frequency before confirming a controller handoff.
    /// </summary>
    Task<RadioOperationResult> ActivateStandbyAsync(
        RadioUnit radioUnit,
        CancellationToken cancellationToken = default);
}
