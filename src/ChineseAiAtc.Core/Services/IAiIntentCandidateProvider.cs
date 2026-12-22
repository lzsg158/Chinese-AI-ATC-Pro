using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Pluggable AI language-understanding boundary. Implementations may call a remote model,
/// but they can only return a candidate; they must never issue clearances or change ATC state.
/// The provider contract is vendor-neutral so offline tests can use a deterministic fake.
/// </summary>
public interface IAiIntentCandidateProvider
{
    /// <summary>Stable, non-sensitive identifier recorded with the audit decision.</summary>
    string ProviderId { get; }

    /// <summary>
    /// Returns one structured candidate, or null when no candidate can be produced.
    /// Cancellation and provider failures are isolated by the ATC session.
    /// </summary>
    Task<AiIntentCandidate?> TryGetCandidateAsync(
        AiIntentCandidateContext context,
        CancellationToken cancellationToken = default);
}
