using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-local wrapper around the deterministically tested MOD-21 checklist
/// session. It keeps manual confirmation mandatory, while optional automatic
/// reading can enqueue the current item into the shared Global Audio Manager.
/// It does not synthesize or play audio itself, read simulator state, or
/// confirm items automatically.
/// </summary>
public sealed class HostCopilotChecklistWorkspace
{
    private readonly CopilotChecklistSession _session;
    private readonly GlobalAudioManager? _audio;
    private readonly Func<DateTimeOffset> _utcNow;
    private string? _lastQueuedRequestId;

    public HostCopilotChecklistWorkspace(
        CopilotChecklistSession? session = null,
        GlobalAudioManager? audio = null,
        Func<DateTimeOffset>? utcNow = null)
    {
        _session = session ?? new CopilotChecklistSession();
        _audio = audio;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// When enabled and a shared audio manager was supplied, advancing or resetting
    /// the checklist automatically reads the current item and queues its text.
    /// Manual explicit reads are always queued when audio is available.
    /// </summary>
    public bool AutoReadEnabled { get; set; } = true;

    /// <summary>
    /// Last queueing result for checklist speech, or null when no queue action was
    /// attempted. The text still requires a real TTS adapter and audio playback.
    /// </summary>
    public string? LastAudioMessage { get; private set; }

    public CopilotChecklistSnapshot Snapshot() => _session.Snapshot();

    public CopilotChecklistActionResult SetAircraftClass(ChecklistAircraftClass aircraftClass)
    {
        LastAudioMessage = null;
        return AutoReadAfter(_session.SetAircraftClass(aircraftClass));
    }

    public CopilotChecklistActionResult RevalidateForAircraftChange(ChecklistAircraftClass? aircraftClass = null)
    {
        LastAudioMessage = null;
        return AutoReadAfter(_session.RevalidateForAircraftChange(aircraftClass));
    }

    public CopilotChecklistActionResult SetPhase(CopilotChecklistPhase phase)
    {
        LastAudioMessage = null;
        return AutoReadAfter(_session.SetPhase(phase));
    }

    public CopilotChecklistActionResult ReadCurrent()
    {
        LastAudioMessage = null;
        var result = _session.ReadCurrent();
        PublishRead(result);
        return result;
    }

    public CopilotChecklistActionResult ConfirmCurrent()
    {
        LastAudioMessage = null;
        return AutoReadAfter(_session.ConfirmCurrent());
    }

    public CopilotChecklistActionResult ResetCurrentPhase()
    {
        LastAudioMessage = null;
        return AutoReadAfter(_session.ResetCurrentPhase());
    }

    public CopilotChecklistActionResult ReportGoAround()
    {
        LastAudioMessage = null;
        return AutoReadAfter(_session.ReportGoAround());
    }

    private CopilotChecklistActionResult AutoReadAfter(CopilotChecklistActionResult result)
    {
        if (result.Status == CopilotChecklistActionStatus.PhaseComplete)
        {
            ClearPendingRequest();
            return result;
        }

        if (!AutoReadEnabled
            || _audio is null
            || result.Status is CopilotChecklistActionStatus.Read
                or CopilotChecklistActionStatus.NoItem
                or CopilotChecklistActionStatus.Rejected)
            return result;

        var read = _session.ReadCurrent();
        if (!PublishRead(read))
            return result;

        return result with
        {
            SpokenText = read.SpokenText,
            Snapshot = read.Snapshot
        };
    }

    private bool PublishRead(CopilotChecklistActionResult read)
    {
        if (_audio is null || string.IsNullOrWhiteSpace(read.SpokenText))
            return false;

        ClearPendingRequest();

        var requestId = "copilot-checklist-" + Guid.NewGuid().ToString("N");
        var result = _audio.Enqueue(new AudioRequest
        {
            RequestId = requestId,
            Role = AudioRole.Copilot,
            Text = read.SpokenText,
            Language = AtcPhraseologyLanguage.Chinese,
            Priority = AudioPriority.Routine,
            InterruptionPolicy = AudioInterruptionPolicy.Cancel,
            ExpiresAtUtc = _utcNow().AddSeconds(30)
        });

        if (!result.IsEnqueued)
        {
            LastAudioMessage = "检查单语音入队失败：" + result.Message;
            return false;
        }

        _lastQueuedRequestId = requestId;
        LastAudioMessage = "检查单语音已加入统一队列，待真实 TTS 合成与播放。";
        return true;
    }

    private void ClearPendingRequest()
    {
        if (_audio is null || _lastQueuedRequestId is null)
            return;

        _audio.RemovePending(_lastQueuedRequestId);
        _lastQueuedRequestId = null;
    }
}
