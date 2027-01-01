namespace ChineseAiAtc.Core.Models;

/// <summary>STT 文本规整结果。原始文本永不丢失，显示文本与解析文本分别保存。</summary>
public sealed record TranscriptNormalizationResult
{
    public string Original { get; init; } = string.Empty;

    /// <summary>显示给用户的整理文本（补空格、规范大小写、统一全半角）。</summary>
    public string DisplayText { get; init; } = string.Empty;

    /// <summary>交由确定性解析器使用的归一化文本（小写、去标点与填充词、修正航空术语）。</summary>
    public string NormalizedText { get; init; } = string.Empty;

    /// <summary>归一化后是否改变了语义相关的字母数字内容。</summary>
    public bool ChangedMeaningfully { get; init; }

    /// <summary>实际生效的规则名，便于诊断。</summary>
    public IReadOnlyList<string> AppliedRules { get; init; } = Array.Empty<string>();
}
