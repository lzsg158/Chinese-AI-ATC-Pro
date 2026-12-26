namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Non-secret settings for a vendor-neutral chat-completions AI provider.
/// The API key is read from the named environment variable at request time and
/// is never persisted or logged here.
/// </summary>
public sealed record AiProviderSettings
{
    public string Endpoint { get; init; } = "https://api.openai.com/v1/chat/completions";
    public string Model { get; init; } = string.Empty;
    public string ApiKeyEnvironmentVariable { get; init; } = "CHINESE_ATC_AI_API_KEY";
    public int TimeoutSeconds { get; init; } = 20;
}
