using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>PC-20: how the Host AI candidate provider was composed at startup.</summary>
public enum HostAiCandidateMode
{
    /// <summary>No AI configuration variables present: explicit offline demo.</summary>
    OfflineDemo,

    /// <summary>Complete, valid OpenAI-compatible HTTP configuration.</summary>
    HttpOpenAiCompatible,

    /// <summary>
    /// Some configuration was supplied but is incomplete or invalid. The AI
    /// candidate is disabled; it never silently falls back to the demo, so a
    /// broken real-endpoint setup can never be mistaken for a working one.
    /// </summary>
    InvalidConfiguration
}

/// <summary>
/// Startup composition result for the AI candidate provider. The API key value
/// is never stored here; only whether the named variable is configured.
/// <see cref="SafeStatusText"/> and <see cref="Issues"/> contain no endpoint
/// path/query/fragment and no credential material, so they are safe to show
/// in the UI and startup log.
/// </summary>
public sealed record HostAiCandidateComposition(
    HostAiCandidateMode Mode,
    IAiIntentCandidateProvider? Provider,
    TimeSpan ProviderTimeout,
    string SafeStatusText,
    IReadOnlyList<string> Issues,
    AiProviderSettings? Settings)
{
    public bool IsEnabled => Provider is not null;

    /// <summary>Checkbox label that always names the actual mode.</summary>
    public string CheckboxLabel => Mode switch
    {
        HostAiCandidateMode.HttpOpenAiCompatible => "AI 候选（真实端点）",
        HostAiCandidateMode.InvalidConfiguration => "AI 候选（配置无效，已禁用）",
        _ => "AI 候选（离线演示）"
    };
}

/// <summary>
/// PC-20 environment composition. Variables:
/// CHINESE_ATC_AI_MODEL, CHINESE_ATC_AI_ENDPOINT,
/// CHINESE_ATC_AI_API_KEY_VARIABLE (names the variable holding the key,
/// default CHINESE_ATC_AI_API_KEY) and CHINESE_ATC_AI_TIMEOUT_SECONDS
/// (integer 1-30, default 10).
///
/// If none of the four is present the offline demo is used and labelled as
/// such. If any is present the operator clearly intended a real endpoint, so
/// the whole configuration must be valid: model required, endpoint HTTPS
/// without userinfo/query/fragment (absent endpoint uses the OpenAI default),
/// key variable name valid and its value non-empty, timeout in range. Any
/// failure yields <see cref="HostAiCandidateMode.InvalidConfiguration"/> with
/// no provider instead of a silent demo fallback. The single timeout value
/// feeds both <see cref="AiProviderSettings.TimeoutSeconds"/> (HTTP layer)
/// and the session-manager provider timeout, ending the old 20s/3s split.
/// </summary>
public static class HostAiCandidateCompositionFactory
{
    public const string ModelVariable = "CHINESE_ATC_AI_MODEL";
    public const string EndpointVariable = "CHINESE_ATC_AI_ENDPOINT";
    public const string ApiKeyVariableVariable = "CHINESE_ATC_AI_API_KEY_VARIABLE";
    public const string DefaultApiKeyVariable = "CHINESE_ATC_AI_API_KEY";
    public const string TimeoutVariable = "CHINESE_ATC_AI_TIMEOUT_SECONDS";
    public const int DefaultTimeoutSeconds = 10;
    public const int MinimumTimeoutSeconds = 1;
    public const int MaximumTimeoutSeconds = 30;

    public static HostAiCandidateComposition Create(
        Func<string, string?>? readEnvironment = null,
        HttpClient? httpClient = null)
    {
        var read = readEnvironment ?? Environment.GetEnvironmentVariable;
        var model = read(ModelVariable);
        var endpoint = read(EndpointVariable);
        var keyVariable = read(ApiKeyVariableVariable);
        var timeoutText = read(TimeoutVariable);

        if (model is null && endpoint is null && keyVariable is null && timeoutText is null)
        {
            return new HostAiCandidateComposition(
                HostAiCandidateMode.OfflineDemo,
                new DemoAiIntentCandidateProvider(),
                TimeSpan.FromSeconds(DefaultTimeoutSeconds),
                "AI 候选：离线演示（offline-demo，未配置真实端点，不是真实模型）。",
                [],
                null);
        }

        var issues = new List<string>();

        var trimmedModel = model?.Trim() ?? string.Empty;
        if (trimmedModel.Length == 0)
            issues.Add($"已设置 AI 配置但缺少 {ModelVariable}（模型名必填）。");
        else if (trimmedModel.Length > 128 ||
                 trimmedModel.Any(ch => char.IsWhiteSpace(ch) || char.IsControl(ch)))
            issues.Add($"{ModelVariable} 必须是 1 至 128 个字符且不含空白或控制字符。");

        var endpointText = endpoint is null
            ? new AiProviderSettings().Endpoint
            : endpoint.Trim();
        Uri? endpointUri = null;
        if (endpointText.Length == 0 ||
            endpointText.Any(ch => char.IsWhiteSpace(ch) || char.IsControl(ch)) ||
            !Uri.TryCreate(endpointText, UriKind.Absolute, out endpointUri) ||
            endpointUri.Scheme != Uri.UriSchemeHttps ||
            endpointUri.Host.Length == 0)
        {
            issues.Add($"{EndpointVariable} 必须是有效的 HTTPS 地址。");
            endpointUri = null;
        }
        else
        {
            if (endpointUri.UserInfo.Length > 0)
                issues.Add($"{EndpointVariable} 不得包含用户信息（userinfo），密钥只能放在环境变量里。");
            if (endpointUri.Query.Length > 0)
                issues.Add($"{EndpointVariable} 不得包含查询字符串（query）。");
            if (endpointUri.Fragment.Length > 0)
                issues.Add($"{EndpointVariable} 不得包含片段（fragment）。");
        }

        var keyVariableName = keyVariable is null
            ? DefaultApiKeyVariable
            : keyVariable.Trim();
        var keyConfigured = false;
        if (!IsValidEnvironmentVariableName(keyVariableName))
        {
            issues.Add($"{ApiKeyVariableVariable} 必须是合法的环境变量名（字母、数字、下划线，不以数字开头）。");
        }
        else
        {
            // Presence check only; the value itself is never stored or shown.
            keyConfigured = !string.IsNullOrWhiteSpace(read(keyVariableName));
            if (!keyConfigured)
                issues.Add($"密钥环境变量 {keyVariableName} 未设置或为空。");
        }

        var timeoutSeconds = DefaultTimeoutSeconds;
        if (timeoutText is not null)
        {
            if (!int.TryParse(timeoutText.Trim(), NumberStyles.None,
                    CultureInfo.InvariantCulture, out timeoutSeconds) ||
                timeoutSeconds is < MinimumTimeoutSeconds or > MaximumTimeoutSeconds)
            {
                issues.Add($"{TimeoutVariable} 必须是 {MinimumTimeoutSeconds} 至 {MaximumTimeoutSeconds} 的整数秒。");
                timeoutSeconds = DefaultTimeoutSeconds;
            }
        }

        var providerTimeout = TimeSpan.FromSeconds(timeoutSeconds);
        if (issues.Count > 0)
        {
            return new HostAiCandidateComposition(
                HostAiCandidateMode.InvalidConfiguration,
                null,
                providerTimeout,
                "AI 候选：配置无效，已禁用（不会回退离线演示）：" + string.Join(" ", issues),
                issues,
                null);
        }

        var settings = new AiProviderSettings
        {
            Endpoint = endpointText,
            Model = trimmedModel,
            ApiKeyEnvironmentVariable = keyVariableName,
            TimeoutSeconds = timeoutSeconds
        };
        // Defense in depth: the Core validator must agree before we build.
        var validatorIssues = AiProviderSettingsValidator.Validate(settings);
        if (validatorIssues.Count > 0)
        {
            return new HostAiCandidateComposition(
                HostAiCandidateMode.InvalidConfiguration,
                null,
                providerTimeout,
                "AI 候选：配置无效，已禁用（不会回退离线演示）：" +
                string.Join(" ", validatorIssues),
                validatorIssues,
                null);
        }

        var provider = new HttpAiIntentCandidateProvider(settings, httpClient, read);
        var authority = endpointUri!.IsDefaultPort
            ? endpointUri.Host
            : $"{endpointUri.Host}:{endpointUri.Port}";
        return new HostAiCandidateComposition(
            HostAiCandidateMode.HttpOpenAiCompatible,
            provider,
            providerTimeout,
            $"AI 候选：真实端点 {endpointUri.Scheme}://{authority}｜模型 {trimmedModel}｜" +
            $"超时 {timeoutSeconds} 秒｜密钥{(keyConfigured ? "已配置" : "未配置")}。",
            [],
            settings);
    }

    private static bool IsValidEnvironmentVariableName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 128) return false;
        if (!char.IsLetter(name[0]) && name[0] != '_') return false;
        return name.All(ch => char.IsLetterOrDigit(ch) || ch == '_');
    }
}
