namespace ChineseAiAtc.Core.Models;

/// <summary>读音与写法不一致的发现项。</summary>
public sealed record SpokenWrittenMismatch(string Kind, string Written, string Spoken, string MessageZh);

/// <summary>读音/写法一致性检查报告。</summary>
public sealed record SpokenWrittenReport(bool IsConsistent, IReadOnlyList<SpokenWrittenMismatch> Mismatches);
