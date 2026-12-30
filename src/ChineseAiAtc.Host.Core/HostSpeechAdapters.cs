using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Explicit, nonblocking capture boundary. Stop must return captured PCM only;
/// Cancel must discard the turn. No default microphone or simulated speech exists.</summary>
public interface IHostSpeechCapture
{
    IHostSpeechCaptureTurn Begin();
}

public interface IHostSpeechCaptureTurn
{
    Task<ReadOnlyMemory<byte>> StopAsync(CancellationToken token);
    void Cancel();
}

public sealed record HostSpeechRecognition(bool IsFinal, string? Text, double? Confidence);
public interface IHostSpeechRecognizer
{
    Task<HostSpeechRecognition> RecognizeAsync(ReadOnlyMemory<byte> pcm, CancellationToken token);
}

public sealed record HostSynthesizedSpeech(ReadOnlyMemory<byte> Pcm, int SampleRate);
public interface IHostSpeechSynthesizer
{
    Task<HostSynthesizedSpeech?> SynthesizeAsync(AudioRequest exactRequest, CancellationToken token);
}

/// <summary>Terminal result must come from the device's output/stop callback, not
/// a timer, queue reservation or successful TTS. Cancellation is a stop request;
/// the task must not finish before the device has stopped. The owner will not
/// start a second physical output while this task is outstanding.</summary>
public enum HostAudioTerminal { Completed, Failed, Cancelled }

public interface IHostAudioOutput
{
    Task<HostAudioTerminal> PlayAsync(HostSynthesizedSpeech speech, Action outputStarted, CancellationToken stop);
}

public sealed record HostSpeechAdapters(
    IHostSpeechCapture Capture, IHostSpeechRecognizer Recognizer,
    IHostSpeechSynthesizer Synthesizer, IHostAudioOutput Output,
    bool IsOfflineSimulation = false);

/// <summary>Optional explicit provider adapter; no network calls at construction.
/// Existing STT client lacks provider confidence, so even final results require
/// operator review rather than inventing a score. The raw provider errors are
/// never surfaced to Host UI or logs.</summary>
public sealed class HostDoubaoSpeechRecognizer(DoubaoSttSettings settings, HostSpeechUsageGuard? usageGuard = null) : IHostSpeechRecognizer
{
    public async Task<HostSpeechRecognition> RecognizeAsync(ReadOnlyMemory<byte> pcm, CancellationToken token)
    {
        if (usageGuard is not null && !usageGuard.TryAdmitStt(pcm.Length))
            return new(false, null, null);
        var result = await new DoubaoSttClient().TranscribePcmAsync(settings, pcm, cancellationToken: token);
        return new(result.Completed && result.Chunks.Any(chunk => chunk.IsFinal), result.Text, null);
    }
}

public sealed class HostDoubaoSpeechSynthesizer(DoubaoTtsSettings settings, HostSpeechUsageGuard? usageGuard = null) : IHostSpeechSynthesizer
{
    public async Task<HostSynthesizedSpeech?> SynthesizeAsync(AudioRequest exactRequest, CancellationToken token)
    {
        // Allowlist gate runs before any network access: a voice outside
        // AuthorizedVoiceTypes is rejected here and never reaches the client.
        var voice = ResolveAuthorizedVoice(settings, exactRequest);
        if (voice is null) return null;
        if (usageGuard is not null && !usageGuard.TryAdmitTts(exactRequest.Text.Length))
            return null;
        var result = await new DoubaoTtsClient().SynthesizePcmAsync(
            settings, voice, exactRequest.Text, cancellationToken: token);
        return result.Completed && result.Pcm.Length > 0 ? new(result.Pcm, 24000) : null;
    }

    /// <summary>Resolves the voice for one request against the operator
    /// allowlist (ordinal comparison), without any network access. An explicit
    /// request VoiceId must itself be allowlisted. When the request carries no
    /// VoiceId, the VoiceAssignments entry matching the request Role supplies
    /// the voice, which must also be allowlisted; if role-matching entries
    /// disagree on the voice (e.g. different controller stations, which the
    /// request cannot distinguish) the result is null rather than a guess.</summary>
    public static string? ResolveAuthorizedVoice(DoubaoTtsSettings? settings, AudioRequest? request)
    {
        if (settings is null || request is null) return null;
        var authorized = settings.AuthorizedVoiceTypes ?? Array.Empty<string>();

        var requested = request.Synthesis?.VoiceId;
        if (!string.IsNullOrWhiteSpace(requested))
            return authorized.Contains(requested, StringComparer.Ordinal) ? requested : null;

        var assigned = (settings.VoiceAssignments ?? Array.Empty<TtsVoiceAssignment>())
            .Where(item => item is not null && item.Role == request.Role)
            .Select(item => item.VoiceType)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (assigned.Length != 1) return null;
        return authorized.Contains(assigned[0], StringComparer.Ordinal) ? assigned[0] : null;
    }
}

/// <summary>Only the caller's verified current session radio observation. No
/// catalogue value or user text supplies live radio evidence. In offline tests
/// the source is injected explicitly alongside the device simulator.</summary>
public sealed record HostSpeechRadioBinding(RadioUnit Unit, decimal ActiveFrequencyMHz, long Generation, Guid ProcessInstance = default, ulong FlightSequence = 0);
public enum HostPilotMessageSource { Text, Speech, OfflineSimulation, DeviceReadback, OfflineDeviceReadback }
public sealed record HostSpeechStatus(string Message, string? Transcript = null, string? SpeakingText = null);
