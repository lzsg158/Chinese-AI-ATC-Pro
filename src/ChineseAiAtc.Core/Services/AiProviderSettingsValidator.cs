using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public static class AiProviderSettingsValidator
{
    public static IReadOnlyList<string> Validate(AiProviderSettings? settings)
    {
        var issues = new List<string>();
        if (settings is null)
        {
            issues.Add("AI 服务设置为空。");
            return issues;
        }

        if (settings.Endpoint is null ||
            settings.Endpoint.Any(ch => char.IsWhiteSpace(ch) || char.IsControl(ch)) ||
            !Uri.TryCreate(settings.Endpoint, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || uri.Host.Length == 0)
            issues.Add("AI 服务地址必须是有效的 HTTPS 地址。");
        else if (uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0)
            // Credentials or parameters must never ride in the endpoint URL:
            // they would leak into logs, status text and audit records.
            issues.Add("AI 服务地址不得包含用户信息、查询字符串或片段。");
        if (string.IsNullOrWhiteSpace(settings.Model) || settings.Model.Length > 128 ||
            settings.Model.Any(ch => char.IsWhiteSpace(ch) || char.IsControl(ch)))
            issues.Add("必须填写 1 至 128 个字符且不含空白或控制字符的模型名称。");
        if (!IsValidEnvironmentVariableName(settings.ApiKeyEnvironmentVariable))
            issues.Add("API 密钥环境变量名只能包含字母、数字和下划线，且不能以数字开头。");
        // Aligned with AiIntentCandidateGate.MaximumProviderTimeout so the
        // HTTP layer and the session-manager gate share one timeout budget.
        if (settings.TimeoutSeconds is < 1 or > 30)
            issues.Add("超时秒数必须在 1 至 30 之间。");
        return issues;
    }

    private static bool IsValidEnvironmentVariableName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 128) return false;
        if (!char.IsLetter(name[0]) && name[0] != '_') return false;
        return name.All(ch => char.IsLetterOrDigit(ch) || ch == '_');
    }
}
