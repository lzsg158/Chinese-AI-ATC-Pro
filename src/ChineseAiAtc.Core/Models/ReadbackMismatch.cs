namespace ChineseAiAtc.Core.Models;

public sealed record ReadbackMismatch(
    ReadbackField Field,
    string Expected,
    string? Actual,
    bool IsMissing);
