namespace ChineseAiAtc.Core.Models;

/// <summary>口误过滤结果。</summary>
public sealed record DisfluencyFilterResult(
    string Text,
    bool Changed,
    IReadOnlyList<string> RemovedFillers,
    int CollapsedRepeats);
