namespace ChineseAiAtc.Core.Models;

public sealed record AtcResponse
{
    public string Callsign { get; init; } = "未知呼号";
    public AtcStation Station { get; init; } = AtcStation.Unknown;
    public AtcIntent RecognizedIntent { get; init; } = AtcIntent.Unknown;
    public string Text { get; init; } = string.Empty;
    public AtcPhraseologyLanguage Language { get; init; } = AtcPhraseologyLanguage.Chinese;
    public double RecognitionConfidence { get; init; }
    public bool RequiresOperationalValidation { get; init; }
    public string? SafetyNote { get; init; }
    public ReadbackStatus? HandoffReadbackStatus { get; init; }
    public ReadbackStatus? ClearanceReadbackStatus { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
