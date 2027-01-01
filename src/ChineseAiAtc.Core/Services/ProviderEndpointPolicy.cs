namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 凭据类请求只允许发往官方 HTTPS 端点。移植自 StormATC 的 ProviderEndpointPolicy（MIT）：
/// 任何本地设置、环境变量或命令行参数都不能把 API Key 重定向到其它主机。
/// </summary>
public static class ProviderEndpointPolicy
{
    public static bool IsAllowedOpenAI(string? value) => IsAllowed(value, "https", "api.openai.com", "/v1");
    public static bool IsAllowedOpenRouter(string? value) => IsAllowed(value, "https", "openrouter.ai", "/api/v1");
    public static bool IsAllowedGroq(string? value) => IsAllowed(value, "https", "api.groq.com", "/openai/v1");
    public static bool IsAllowedDeepSeek(string? value) => IsAllowed(value, "https", "api.deepseek.com", "/");
    public static bool IsAllowedAnthropic(string? value) => IsAllowed(value, "https", "api.anthropic.com", "/");
    public static bool IsAllowedDeepgramRest(string? value) => IsAllowed(value, "https", "api.deepgram.com", "/");
    public static bool IsAllowedDeepgramStreaming(string? value) => IsAllowed(value, "wss", "api.deepgram.com", "/v1/listen");
    public static bool IsAllowedSimBrief(string? value) =>
        IsAllowed(value, "https", "www.simbrief.com", "/api/xml.fetcher.php");

    public static bool IsOfficialEndpoint(string? value) =>
        IsAllowedOpenAI(value) || IsAllowedOpenRouter(value) || IsAllowedGroq(value)
        || IsAllowedDeepSeek(value) || IsAllowedAnthropic(value) || IsAllowedDeepgramRest(value)
        || IsAllowedDeepgramStreaming(value) || IsAllowedSimBrief(value);

    private static bool IsAllowed(string? value, string requiredScheme, string requiredHost, string requiredPath)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)) return false;
        if (!uri.Scheme.Equals(requiredScheme, StringComparison.OrdinalIgnoreCase)) return false;
        if (!uri.IdnHost.Equals(requiredHost, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrEmpty(uri.UserInfo)) return false;
        if (!uri.IsDefaultPort) return false;
        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)) return false;
        string path = uri.AbsolutePath.TrimEnd('/');
        string expected = requiredPath.TrimEnd('/');
        return path.Equals(expected, StringComparison.OrdinalIgnoreCase);
    }
}
