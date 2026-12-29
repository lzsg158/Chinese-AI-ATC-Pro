using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Plays one Purser destination introduction in the pre-approach window. The manager's
/// Started transition is treated as the offline first-audio-frame signal; no real audio
/// output is claimed. Cancellation always withdraws unplayed copy, and the introduced
/// flag survives destination changes, go-arounds and reconnects within the same flight.
/// </summary>
public sealed class DestinationIntroductionService : IDisposable
{
    private readonly GlobalAudioManager _audio;
    private readonly DestinationIntroductionLibrary _library;
    private readonly string? _outputChannel;
    private readonly object _gate = new();

    private FlightPhase _phase = FlightPhase.Unknown;
    private string? _destinationIcao;
    private string? _destinationAirportRecordId;
    private AtcPhraseologyLanguage _language = AtcPhraseologyLanguage.Chinese;
    private bool _introduced;
    private string? _pendingRequestId;
    private string? _activeRequestId;
    private DestinationIntroductionResult? _lastResult;
    private bool _disposed;

    public DestinationIntroductionService(
        GlobalAudioManager audio,
        DestinationIntroductionLibrary? library = null,
        string? outputChannel = null)
    {
        _audio = audio ?? throw new ArgumentNullException(nameof(audio));
        _library = library ?? DestinationIntroductionLibrary.CreateDefault();
        _outputChannel = string.IsNullOrWhiteSpace(outputChannel) ? null : outputChannel.Trim();
        _audio.PlaybackStarted += OnPlaybackStarted;
    }

    public DestinationIntroductionLibrary Library => _library;

    public bool IsIntroduced
    {
        get { lock (_gate) return _introduced; }
    }

    public DestinationIntroductionResult? LastResult
    {
        get { lock (_gate) return _lastResult; }
    }

    /// <summary>
    /// Synchronizes the service with the current phase, active plan destination and
    /// announcement language. Only a confirmed Descent phase opens the window; entering
    /// Approach withdraws any remaining copy. Repeating the same state is idempotent.
    /// </summary>
    public DestinationIntroductionResult Sync(
        FlightPhase phase,
        string? destinationIcao,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese,
        string? destinationAirportRecordId = null)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (!Enum.IsDefined(phase) || phase == FlightPhase.Unknown)
                return Record(DestinationIntroductionStatus.InvalidPhase, destinationIcao,
                    "当前飞行阶段无法判定目的地介绍窗口。");

            if (!Enum.IsDefined(language))
                return Record(DestinationIntroductionStatus.InvalidLanguage, destinationIcao,
                    "当前播报语言无效。");

            var normalized = NormalizeDestination(destinationIcao);
            var normalizedRecord = NormalizeAirportRecordId(destinationAirportRecordId);
            var destinationChanged = !string.Equals(
                    _destinationIcao, normalized, StringComparison.Ordinal)
                || !string.Equals(
                    _destinationAirportRecordId, normalizedRecord, StringComparison.OrdinalIgnoreCase);

            _phase = phase;
            _destinationIcao = normalized;
            _destinationAirportRecordId = normalizedRecord;
            _language = language;

            if (phase != FlightPhase.Descent)
            {
                CancelPendingLocked("已离开进近前有效窗口，取消未播报的目的地介绍。");
                CancelActiveLocked("已离开进近前有效窗口，撤销目的地介绍的剩余播报。");
                return Record(DestinationIntroductionStatus.WindowClosed, normalized,
                    "目的地介绍仅在已确认的下降阶段、进近之前有效。");
            }

            if (destinationChanged)
                CancelPendingLocked("目的地已更改，取消未播报的旧目的地介绍。");

            if (_introduced)
                return Record(DestinationIntroductionStatus.AlreadyIntroduced, normalized,
                    "本航班已播放过目的地介绍，不会因目的地更改、复飞或重连再次播放。", remember: false);

            if (normalized is null && normalizedRecord is null)
            {
                CancelPendingLocked("目的地未知，取消未播报的目的地介绍。");
                return Record(DestinationIntroductionStatus.DestinationUnknown, null,
                    "目的地 ICAO 和机场记录 ID 均缺失或无效，跳过目的地介绍。");
            }

            if (!_library.TryGet(normalized, normalizedRecord, out var script))
            {
                CancelPendingLocked("没有该目的地的可用介绍文案。");
                return Record(DestinationIntroductionStatus.CopyUnavailable, normalized,
                    "该目的地没有核实文案，按要求跳过介绍。");
            }

            if (_pendingRequestId is not null)
                return Record(DestinationIntroductionStatus.AlreadyQueued, normalized,
                    "目的地介绍已在队列中，不会重复加入。", remember: false);

            var text = language == AtcPhraseologyLanguage.English
                ? script.EnglishText
                : script.ChineseText;
            var request = new AudioRequest
            {
                RequestId = $"dest-{Guid.NewGuid():N}",
                Role = AudioRole.Purser,
                Text = text,
                Language = language,
                OutputChannel = _outputChannel,
                Priority = AudioPriority.Routine,
                InterruptionPolicy = AudioInterruptionPolicy.Cancel,
                ExpiresAtUtc = null
            };

            var enqueue = _audio.Enqueue(request);
            if (!enqueue.IsEnqueued)
                return Record(DestinationIntroductionStatus.QueueRejected, normalized,
                    $"目的地介绍未能进入音频队列：{enqueue.Message}");

            _pendingRequestId = request.RequestId;
            return Record(DestinationIntroductionStatus.Queued, normalized,
                "目的地介绍已进入统一音频队列。", request.RequestId);
        }
    }

    public DestinationIntroductionSnapshot Snapshot()
    {
        lock (_gate)
        {
            DestinationIntroductionScript? script = null;
            if (_destinationIcao is not null || _destinationAirportRecordId is not null)
                _library.TryGet(_destinationIcao, _destinationAirportRecordId, out script);
            return new DestinationIntroductionSnapshot
            {
                CurrentPhase = _phase,
                DestinationIcao = _destinationIcao,
                AirportRecordId = _destinationAirportRecordId,
                AirportName = script?.AirportName,
                IsIntroduced = _introduced,
                PendingRequestId = _pendingRequestId,
                ActiveRequestId = _activeRequestId,
                LastResult = _lastResult,
                CityName = script?.CityName,
                Landmarks = script?.Landmarks ?? Array.Empty<string>(),
                ChineseText = script?.ChineseText,
                EnglishText = script?.EnglishText
            };
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            CancelPendingLocked("服务已释放，取消未播报的目的地介绍。");
            CancelActiveLocked("服务已释放，撤销目的地介绍。");
        }
        _audio.PlaybackStarted -= OnPlaybackStarted;
    }

    private void OnPlaybackStarted(AudioRequest request)
    {
        lock (_gate)
        {
            if (_disposed || _pendingRequestId is null
                || !string.Equals(request.RequestId, _pendingRequestId, StringComparison.Ordinal))
                return;

            _introduced = true;
            _activeRequestId = request.RequestId;
            _pendingRequestId = null;
            _lastResult = new DestinationIntroductionResult
            {
                Status = DestinationIntroductionStatus.Started,
                DestinationIcao = _destinationIcao ?? string.Empty,
                AirportRecordId = _destinationAirportRecordId ?? string.Empty,
                RequestId = request.RequestId,
                Message = "目的地介绍已开始，本航班记为已播。"
            };
        }
    }

    private void CancelPendingLocked(string message)
    {
        if (_pendingRequestId is null)
            return;
        var requestId = _pendingRequestId;
        _pendingRequestId = null;
        _audio.RemovePending(requestId);
        _lastResult = new DestinationIntroductionResult
        {
            Status = DestinationIntroductionStatus.Canceled,
            DestinationIcao = _destinationIcao ?? string.Empty,
            RequestId = requestId,
            Message = message
        };
    }

    private void CancelActiveLocked(string message)
    {
        if (_activeRequestId is null)
            return;
        var active = _audio.ActivePlaybacks.FirstOrDefault(
            p => string.Equals(p.Request.RequestId, _activeRequestId, StringComparison.Ordinal));
        if (active is not null)
        {
            _audio.CancelPlayback(active.PlaybackId, message);
            _lastResult = new DestinationIntroductionResult
            {
                Status = DestinationIntroductionStatus.Canceled,
                DestinationIcao = _destinationIcao ?? string.Empty,
                RequestId = active.Request.RequestId,
                Message = message
            };
        }
        _activeRequestId = null;
    }

    private DestinationIntroductionResult Record(
        DestinationIntroductionStatus status,
        string? destinationIcao,
        string message,
        string? requestId = null,
        bool remember = true)
    {
        var result = new DestinationIntroductionResult
        {
            Status = status,
            DestinationIcao = destinationIcao ?? string.Empty,
            AirportRecordId = _destinationAirportRecordId ?? string.Empty,
            RequestId = requestId,
            Message = message
        };
        if (remember)
            _lastResult = result;
        return result;
    }

    private static string? NormalizeDestination(string? value)
    {
        var trimmed = value?.Trim().ToUpperInvariant();
        if (trimmed is null || trimmed.Length != 4 || trimmed.Any(c => c < 'A' || c > 'Z'))
            return null;
        return trimmed;
    }

    private static string? NormalizeAirportRecordId(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
