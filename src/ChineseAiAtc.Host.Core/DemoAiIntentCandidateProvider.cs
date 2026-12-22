using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Offline demonstration provider for the Host preview. It recognizes a small set of phrases
/// that the deterministic parser deliberately leaves unknown. It is not a real AI service and
/// never issues clearances or changes ATC state.
/// </summary>
public sealed class DemoAiIntentCandidateProvider : IAiIntentCandidateProvider
{
    public const string Id = "offline-demo";

    public string ProviderId => Id;

    public Task<AiIntentCandidate?> TryGetCandidateAsync(
        AiIntentCandidateContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var message = context.PilotMessage ?? string.Empty;
        var recognized = message.Contains("挪一下", StringComparison.OrdinalIgnoreCase)
            || message.Contains("移个位", StringComparison.OrdinalIgnoreCase)
            || message.Contains("move over", StringComparison.OrdinalIgnoreCase);

        var candidate = recognized
            ? new AiIntentCandidate
            {
                Callsign = context.AircraftCallsign,
                Intent = AtcIntent.RequestTaxi,
                Confidence = 0.9
            }
            : null;

        return Task.FromResult(candidate);
    }
}
