using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Deterministic validation for the non-secret Doubao TTS configuration.
/// It never reads credential values.</summary>
public static class DoubaoTtsSettingsValidator
{
    private static readonly Regex ResourceIdPattern = new("^[A-Za-z0-9._-]{1,128}$",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex VariableNamePattern = new("^DOUBAO_TTS_[A-Z0-9_]{1,64}$",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex VoiceTypePattern = new("^[A-Za-z0-9._-]{1,128}$",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static IReadOnlyList<string> Validate(DoubaoTtsSettings? settings)
    {
        var issues = new List<string>();
        if (settings is null)
        {
            issues.Add("缺少豆包 TTS 配置。");
            return issues;
        }

        if (!IsOfficialEndpoint(settings.Endpoint))
            issues.Add("仅支持豆包官方流式合成端点 wss://openspeech.bytedance.com/api/v3/tts/bidirection。");

        if (!ResourceIdPattern.IsMatch(settings.ResourceId ?? string.Empty))
            issues.Add("资源 ID 必须为 1 至 128 位字母、数字、点、短横线或下划线。");

        switch (settings.AuthMode)
        {
            case DoubaoTtsAuthMode.ApiKey:
                if (!IsVariableName(settings.ApiKeyEnvironmentVariable))
                    issues.Add("API Key 仅通过 DOUBAO_TTS_ 前缀的环境变量名称配置，不能把密钥本身写入设置。");
                break;
            case DoubaoTtsAuthMode.AppKeyAndAccessKey:
                if (!IsVariableName(settings.AppKeyEnvironmentVariable)
                    || !IsVariableName(settings.AccessKeyEnvironmentVariable))
                    issues.Add("AppKey 与 AccessKey 均须使用 DOUBAO_TTS_ 前缀的环境变量名称，不能把密钥本身写入设置。");
                else if (string.Equals(settings.AppKeyEnvironmentVariable,
                             settings.AccessKeyEnvironmentVariable, StringComparison.Ordinal))
                    issues.Add("AppKey 与 AccessKey 必须指向不同的环境变量。");
                break;
            default:
                issues.Add("认证方式无效。");
                break;
        }

        var voices = settings.AuthorizedVoiceTypes ?? Array.Empty<string>();
        if (voices.Length > 128)
            issues.Add("授权音色 ID 最多保存 128 个。");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var voice in voices)
        {
            if (string.IsNullOrWhiteSpace(voice) || !VoiceTypePattern.IsMatch(voice))
                issues.Add("授权音色 ID 只能包含字母、数字、点、短横线或下划线，长度 1 至 128。");
            else if (!seen.Add(voice))
                issues.Add("授权音色 ID 不能重复。");
        }

        return issues;
    }

    /// <summary>Only the official WSS endpoint path is accepted; credentials must not be
    /// smuggled through user-info or query parameters.</summary>
    public static bool IsOfficialEndpoint(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint) || !Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
            return false;
        return string.Equals(uri.Scheme, "wss", StringComparison.OrdinalIgnoreCase)
            && string.Equals(uri.Host, "openspeech.bytedance.com", StringComparison.OrdinalIgnoreCase)
            && uri.Port == 443
            && string.IsNullOrEmpty(uri.UserInfo)
            && string.IsNullOrEmpty(uri.Query)
            && string.IsNullOrEmpty(uri.Fragment)
            && string.Equals(uri.AbsolutePath, "/api/v3/tts/bidirection", StringComparison.Ordinal);
    }

    public static bool IsVariableName(string? name) =>
        !string.IsNullOrEmpty(name) && VariableNamePattern.IsMatch(name);
}
