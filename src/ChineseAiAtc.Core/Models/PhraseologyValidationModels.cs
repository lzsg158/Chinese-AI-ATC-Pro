namespace ChineseAiAtc.Core.Models;

/// <summary>许可类话术规则：文本出现该话术时，批准事实里必须存在任一对应键。</summary>
public sealed record PhraseologyPermissionRule
{
    public string Phrase { get; init; } = string.Empty;

    /// <summary>满足任一键即可（兼容中英文事实键）。</summary>
    public IReadOnlyList<string> RequiredFactKeys { get; init; } = Array.Empty<string>();
}

/// <summary>
/// 话术校验请求，移植自 StormATC 的 PhraseologyValidator（MIT）：
/// 生成文本必须覆盖必需事实、不得包含禁止内容、不得出现未经批准的许可语、数字必须在批准值集合内。
/// </summary>
public sealed record PhraseologyValidationRequest
{
    public string SpokenText { get; init; } = string.Empty;

    /// <summary>批准事实（key → 值），例如 runway=36、squawk=4521、frequency=118.100。</summary>
    public IReadOnlyDictionary<string, string> ApprovedFacts { get; init; } =
        new Dictionary<string, string>();

    /// <summary>禁止出现的短语。</summary>
    public IReadOnlyList<string> ProhibitedPhrases { get; init; } = Array.Empty<string>();

    /// <summary>自定义许可规则；为空时使用内置中英文规则。</summary>
    public IReadOnlyList<PhraseologyPermissionRule>? PermissionRules { get; init; }
}

public sealed record PhraseologyValidationResult
{
    public bool IsValid { get; init; }

    public IReadOnlyList<string> Problems { get; init; } = Array.Empty<string>();

    public static PhraseologyValidationResult Valid() => new() { IsValid = true };

    public static PhraseologyValidationResult Invalid(string problem) =>
        new() { IsValid = false, Problems = new[] { problem } };

    public static PhraseologyValidationResult Invalid(IReadOnlyList<string> problems) =>
        new() { IsValid = false, Problems = problems };
}
