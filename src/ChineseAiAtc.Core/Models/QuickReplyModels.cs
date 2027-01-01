namespace ChineseAiAtc.Core.Models;

/// <summary>模板化快速回复定义（移植自 OpenFrequency data/quick_reply_templates.json，MIT）。</summary>
public sealed record QuickReplyTemplate
{
    public string Id { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string? LabelZh { get; init; }
    public string Category { get; init; } = string.Empty;
    public IReadOnlyList<string> Roles { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Triggers { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> TriggersZh { get; init; } = Array.Empty<string>();
    public string TemplateEn { get; init; } = string.Empty;
    public string? TemplateZh { get; init; }
    public string? TemplateJa { get; init; }
    public IReadOnlyList<string> Variables { get; init; } = Array.Empty<string>();
}

public sealed record QuickReplyCategory
{
    public string Label { get; init; } = string.Empty;
    public string? LabelZh { get; init; }
    public string Color { get; init; } = string.Empty;
}

public sealed record QuickReplyRenderResult
{
    public required string TemplateId { get; init; }
    public required string Label { get; init; }
    public required string Text { get; init; }
    public required string Language { get; init; }
    public IReadOnlyList<string> MissingVariables { get; init; } = Array.Empty<string>();
}
