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

    public bool IsDeviceManaged => _audio.IsDeviceManaged;

    public HostAudioPlaybackSnapshot Snapshot()
    {
        var active = _audio.ActivePlaybacks;
        return new HostAudioPlaybackSnapshot
        {
            ActivePlaybacks = active,
            PendingRequests = _audio.PendingRequests,
            History = _audio.PlaybackHistory,
            IsStopConfirmationPending = active.Any(playback =>
                _audio.IsStopConfirmationPendingForChannel(playback.Request.OutputChannel))
        };
    }

    /// <summary>
    /// Queues the controller text returned for a correctly routed pilot message. The
    /// message keeps its response language and joins the same shared queue as every other
    /// role; no synthesis or physical playback is claimed here.
    /// </summary>
    public AudioQueueEnqueueResult EnqueueControllerReply(
        AtcPilotMessageRoutingResult? routingResult)
    {
        if (IsDeviceManaged) return new() { Status = AudioQueueEnqueueStatus.InvalidText, Message = "设备模式仅接受已审核的 Host 对话发布。" };
        if (routingResult is null
            || !routingResult.IsProcessed
            || routingResult.Response is null
            || string.IsNullOrWhiteSpace(routingResult.Response.Text))
        {
            return new AudioQueueEnqueueResult
            {
                Status = AudioQueueEnqueueStatus.InvalidText,
                Message = "没有可播报的管制回复。"
            };
        }

        var response = routingResult.Response;
        if (!Enum.IsDefined(response.Language))
        {
            return new AudioQueueEnqueueResult
            {
                Status = AudioQueueEnqueueStatus.InvalidLanguage,
                Message = "管制回复语言无效。"
            };
        }

        return _audio.Enqueue(new AudioRequest
        {
            RequestId = "atc-reply-" + Guid.NewGuid().ToString("N"),
            Role = AudioRole.AtcController,
            Text = response.Text,
            Language = response.Language,
            Priority = AudioPriority.High,
            InterruptionPolicy = AudioInterruptionPolicy.Cancel
        });
    }

    public AudioQueueEnqueueResult EnqueueDemo(
        AudioRole role,
        string text,
        AudioPriority priority = AudioPriority.Normal,
        string? outputChannel = null,
        AudioInterruptionPolicy interruptionPolicy = AudioInterruptionPolicy.Cancel,
        DateTimeOffset? expiresAtUtc = null)
    {
        if (IsDeviceManaged) return new() { Status = AudioQueueEnqueueStatus.InvalidText, Message = "设备模式不接受演示播报请求。" };
        var request = new AudioRequest
        {
            RequestId = "console-" + Guid.NewGuid().ToString("N"),
            Role = role,
            Text = text ?? string.Empty,
            Language = AtcPhraseologyLanguage.Chinese,
            Priority = priority,
            OutputChannel = outputChannel,
            InterruptionPolicy = interruptionPolicy,
            ExpiresAtUtc = expiresAtUtc
        };
        return _audio.Enqueue(request);
    }

    public AudioPlaybackResult StartNext(string? channel = null) =>
        _audio.TryStartNextForChannel(channel);

    /// <summary>
    /// Confirms that the host has stopped an active playback after an interruption request.
    /// This only clears the logical playback slot and applies the request's Cancel/Restart
    /// policy; it does not start the next request or prove physical audio stopped.
    /// </summary>
    public AudioPlaybackResult ConfirmStopped(string playbackId) =>
        _audio.ConfirmStopped(playbackId);

    public AudioPlaybackResult Pause(string playbackId) => _audio.PausePlayback(playbackId);

    public AudioPlaybackResult Resume(string playbackId) => _audio.ResumePlayback(playbackId);

    public AudioPlaybackResult Complete(string playbackId) => _audio.CompletePlayback(playbackId);

    public AudioPlaybackResult Fail(string playbackId, string? message = null) =>
        _audio.FailPlayback(playbackId, message);

    public AudioPlaybackResult Cancel(string playbackId) => _audio.CancelPlayback(playbackId);

    public bool RemovePending(string requestId) => _audio.RemovePending(requestId);

    public int ClearHistory() => _audio.ClearPlaybackHistory();
}
