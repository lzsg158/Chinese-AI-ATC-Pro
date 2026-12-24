using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Tracks one PTT turn at a time. Partial subtitles are never emitted as final
/// text. Final text is accepted only for the current turn and generation; a
/// cancel, disconnect or new turn makes all late results stale.
/// </summary>
public sealed class SpeechTranscriptTurnGate
{
    private readonly object _sync = new();
    private string? _activeTurnId;
    private long _generation;
    private string? _currentPartial;

    public long Generation
    {
        get
        {
            lock (_sync)
            {
                return _generation;
            }
        }
    }

    public string? ActiveTurnId
    {
        get
        {
            lock (_sync)
            {
                return _activeTurnId;
            }
        }
    }

    public string? CurrentPartial
    {
        get
        {
            lock (_sync)
            {
                return _currentPartial;
            }
        }
    }

    public long BeginTurn(string? turnId)
    {
        if (string.IsNullOrWhiteSpace(turnId))
        {
            throw new ArgumentException("Turn id is required.", nameof(turnId));
        }

        lock (_sync)
        {
            _generation++;
            _activeTurnId = turnId.Trim();
            _currentPartial = null;
            return _generation;
        }
    }

    public SpeechTranscriptUpdate AcceptPartial(string turnId, long generation, string? text)
    {
        lock (_sync)
        {
            var rejection = ValidateTurn(turnId, generation);
            if (rejection is not null)
            {
                return rejection;
            }

            var raw = text ?? string.Empty;
            var trimmed = raw.Trim();
            if (trimmed.Length == 0)
            {
                return new SpeechTranscriptUpdate(
                    SpeechTranscriptUpdateStatus.RejectedEmptyText,
                    null, null, null, true, "临时字幕为空。");
            }

            _currentPartial = trimmed;
            return new SpeechTranscriptUpdate(
                SpeechTranscriptUpdateStatus.PartialAccepted,
                _currentPartial, null, null, false, "临时字幕已接收，尚未提交话轮。");
        }
    }

    public SpeechTranscriptUpdate AcceptFinal(
        string turnId,
        long generation,
        string? text,
        double confidence)
    {
        lock (_sync)
        {
            var rejection = ValidateTurn(turnId, generation);
            if (rejection is not null)
            {
                return rejection;
            }

            if (double.IsNaN(confidence) || confidence < 0 || confidence > 1)
            {
                return new SpeechTranscriptUpdate(
                    SpeechTranscriptUpdateStatus.RejectedInvalidConfidence,
                    null, null, null, true, "识别置信度无效。");
            }

            var raw = text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return new SpeechTranscriptUpdate(
                    SpeechTranscriptUpdateStatus.RejectedEmptyText,
                    null, null, null, true, "最终识别文本为空。");
            }

            var normalization = MandarinAviationTextNormalizer.Normalize(raw);
            var requiresReview = confidence < 0.7 || normalization.RequiresManualReview;
            _currentPartial = null;
            _activeTurnId = null;
            _generation++;

            return new SpeechTranscriptUpdate(
                requiresReview
                    ? SpeechTranscriptUpdateStatus.FinalRequiresManualReview
                    : SpeechTranscriptUpdateStatus.FinalAccepted,
                null,
                normalization.RawText,
                normalization.NormalizedText,
                requiresReview,
                requiresReview
                    ? "识别文本需要人工复核或键入确认。"
                    : "最终识别文本已提交。");
        }
    }

    public void Cancel()
    {
        lock (_sync)
        {
            _generation++;
            _activeTurnId = null;
            _currentPartial = null;
        }
    }

    public void MarkDisconnected()
    {
        lock (_sync)
        {
            _generation++;
            _activeTurnId = null;
            _currentPartial = null;
        }
    }

    private SpeechTranscriptUpdate? ValidateTurn(string? turnId, long generation)
    {
        if (_activeTurnId is null)
        {
            return new SpeechTranscriptUpdate(
                SpeechTranscriptUpdateStatus.RejectedNoActiveTurn,
                null, null, null, true, "当前没有活动话轮。");
        }

        if (!string.Equals(_activeTurnId, turnId?.Trim(), StringComparison.Ordinal))
        {
            return new SpeechTranscriptUpdate(
                SpeechTranscriptUpdateStatus.RejectedTurnMismatch,
                null, null, null, true, "识别结果不属于当前话轮。");
        }

        if (generation != _generation)
        {
            return new SpeechTranscriptUpdate(
                SpeechTranscriptUpdateStatus.RejectedGenerationMismatch,
                null, null, null, true, "识别结果已过期。");
        }

        return null;
    }
}
