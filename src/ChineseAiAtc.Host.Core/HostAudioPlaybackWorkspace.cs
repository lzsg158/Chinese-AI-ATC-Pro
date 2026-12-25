using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public sealed record HostAudioPlaybackSnapshot
{
    public IReadOnlyList<AudioPlayback> ActivePlaybacks { get; init; } = [];
    public IReadOnlyList<AudioRequest> PendingRequests { get; init; } = [];
    public IReadOnlyList<AudioPlaybackHistoryEntry> History { get; init; } = [];
    public bool IsStopConfirmationPending { get; init; }
}

/// <summary>
/// Host-side controls for the shared Global Audio Manager. This is the offline command
/// surface for manual start, pause/resume, completion, failure/cancel and history. It does
/// not synthesize speech, open a physical audio device or claim that a paused request is
/// still producing sound.
/// </summary>
public sealed class HostAudioPlaybackWorkspace
{
    private readonly GlobalAudioManager _audio;

    public HostAudioPlaybackWorkspace(GlobalAudioManager audio)
    {
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
    }

    public GlobalAudioManager Audio => _audio;

    public HostAudioPlaybackSnapshot Snapshot() => new()
    {
        ActivePlaybacks = _audio.ActivePlaybacks,
        PendingRequests = _audio.PendingRequests,
        History = _audio.PlaybackHistory,
        IsStopConfirmationPending = _audio.IsStopConfirmationPending
    };

    public AudioQueueEnqueueResult EnqueueDemo(
        AudioRole role,
        string text,
        AudioPriority priority = AudioPriority.Normal,
        string? outputChannel = null)
    {
        var request = new AudioRequest
        {
            RequestId = "console-" + Guid.NewGuid().ToString("N"),
            Role = role,
            Text = text ?? string.Empty,
            Language = AtcPhraseologyLanguage.Chinese,
            Priority = priority,
            OutputChannel = outputChannel
        };
        return _audio.Enqueue(request);
    }

    public AudioPlaybackResult StartNext() => _audio.TryStartNext();

    public AudioPlaybackResult Pause(string playbackId) => _audio.PausePlayback(playbackId);

    public AudioPlaybackResult Resume(string playbackId) => _audio.ResumePlayback(playbackId);

    public AudioPlaybackResult Complete(string playbackId) => _audio.CompletePlayback(playbackId);

    public AudioPlaybackResult Fail(string playbackId, string? message = null) =>
        _audio.FailPlayback(playbackId, message);

    public AudioPlaybackResult Cancel(string playbackId) => _audio.CancelPlayback(playbackId);

    public bool RemovePending(string requestId) => _audio.RemovePending(requestId);

    public int ClearHistory() => _audio.ClearPlaybackHistory();
}
