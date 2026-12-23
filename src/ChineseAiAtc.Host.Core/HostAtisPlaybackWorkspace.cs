using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// R14.04 host entry point for ATIS playback (offline): manual, automatic
/// and recognised-voice triggers over the Core
/// <see cref="AtisPlaybackCoordinator"/> and the shared
/// <see cref="GlobalAudioManager"/> queue. Playback execution goes through
/// an injectable adapter; the default adapter plays nothing and the result
/// says so — queued is never reported as played. Expired or missing ATIS
/// editions are rejected by the Core coordinator, never extended here.
/// </summary>
public sealed class HostAtisPlaybackWorkspace
{
    private const int MaxAuditEvents = 512;
    private readonly AtisInformationManager _atis;
    private readonly AtisPlaybackCoordinator _coordinator;
    private readonly IHostAtisPlaybackAdapter _adapter;
    private readonly Func<DateTimeOffset> _clock;
    private readonly List<HostAtisAuditEvent> _audit = [];
    private readonly object _gate = new();

    public HostAtisPlaybackWorkspace(
        AtisInformationManager atis,
        GlobalAudioManager audio,
        IHostAtisPlaybackAdapter? adapter = null,
        Func<DateTimeOffset>? clock = null)
    {
        _atis = atis ?? throw new ArgumentNullException(nameof(atis));
        ArgumentNullException.ThrowIfNull(audio);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _coordinator = new AtisPlaybackCoordinator(atis, audio, _clock);
        _adapter = adapter ?? new NullHostAtisPlaybackAdapter();
    }

    public IReadOnlyList<HostAtisAuditEvent> AuditEvents
    {
        get { lock (_gate) return _audit.ToArray(); }
    }

    /// <summary>Current broadcastable edition, or null when missing/expired.</summary>
    public AtisEdition? CurrentBroadcastable => _atis.GetBroadcastable(_clock());

    public HostAtisPlaybackEntryResult RequestManual(
        AtcPhraseologyLanguage language, string? outputChannel = null,
        long? expectedEditionSequence = null) =>
        Dispatch(_coordinator.RequestManual(language, outputChannel,
            expectedEditionSequence), "Manual");

    public HostAtisPlaybackEntryResult RequestAutomatic(
        AtcPhraseologyLanguage language, string? outputChannel = null) =>
        Dispatch(_coordinator.RequestAutomatic(language, outputChannel), "Automatic");

    public HostAtisPlaybackEntryResult RequestFromRecognizedVoice(
        AtisVoiceRequestInput? input,
        AtcPhraseologyLanguage language, string? outputChannel = null) =>
        Dispatch(_coordinator.RequestFromRecognizedVoice(input, language,
            outputChannel), "VoiceRequest");

    public int PruneExpired() => _coordinator.PruneExpired(_clock());

    private HostAtisPlaybackEntryResult Dispatch(AtisPlaybackResult core, string kind)
    {
        HostAtisPlaybackOutcome outcome;
        string message;
        if (core.IsQueued && core.Request is not null)
        {
            outcome = _adapter.Dispatch(core.Request);
            message = outcome == HostAtisPlaybackOutcome.NotPlayedNoAdapter
                ? "ATIS已进入离线队列，未真实播放（无播放适配器）。"
                : core.Message;
        }
        else if (core.Status == AtisPlaybackRequestStatus.Deduplicated)
        {
            outcome = HostAtisPlaybackOutcome.Deduplicated;
            message = core.Message;
        }
        else
        {
            outcome = HostAtisPlaybackOutcome.Rejected;
            message = core.Message;
        }

        lock (_gate)
        {
            _audit.Add(new HostAtisAuditEvent
            {
                Timestamp = _clock(),
                Kind = kind,
                Message = message
            });
            if (_audit.Count > MaxAuditEvents)
                _audit.RemoveRange(0, _audit.Count - MaxAuditEvents);
        }

        return new HostAtisPlaybackEntryResult
        {
            CoreResult = core,
            Outcome = outcome,
            Message = message
        };
    }
}
