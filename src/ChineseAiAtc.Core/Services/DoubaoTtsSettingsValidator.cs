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

        ValidateAssignments(settings, seen, issues);
        return issues;
    }

    private static void ValidateAssignments(
        DoubaoTtsSettings settings,
        HashSet<string> authorizedVoices,
        List<string> issues)
    {
        var assignments = settings.VoiceAssignments ?? Array.Empty<TtsVoiceAssignment>();
        if (assignments.Length > 64)
            issues.Add("分角色/席位音色分配最多保存 64 条。");

        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < assignments.Length; index++)
        {
            var item = assignments[index];
            var label = $"第 {index + 1} 条音色分配";
            if (item is null)
            {
                issues.Add(label + "为空。");
                continue;
            }

            if (!Enum.IsDefined(item.Role))
            {
                issues.Add(label + "的角色无效。");
            }
            else if (item.Role == AudioRole.AtcController)
            {
                if (!IsControllerStation(item.Station))
                    issues.Add(label + "必须选择有效的管制席位。");
            }
            else if (item.Station != AtcStation.Unknown)
            {
                issues.Add(label + "的非管制角色不能指定管制席位。");
            }

            if (string.IsNullOrWhiteSpace(item.VoiceType)
                || !VoiceTypePattern.IsMatch(item.VoiceType))
                issues.Add(label + "的音色 ID 格式无效。");
            else if (!authorizedVoices.Contains(item.VoiceType))
                issues.Add(label + "的音色 ID 不在本机授权清单中。");

            if (item.Volume is < 0 or > 100)
                issues.Add(label + "的音量必须在 0 至 100 之间。");

            if (double.IsNaN(item.Speed) || double.IsInfinity(item.Speed)
                || item.Speed < 0.5 || item.Speed > 2.0)
                issues.Add(label + "的语速必须在 0.5 至 2.0 之间。");

            if (item.Style is not null && item.Style.Length > 64)
                issues.Add(label + "的风格不能超过 64 个字符。");

            var key = $"{(int)item.Role}:{(int)item.Station}";
            if (!keys.Add(key))
                issues.Add(label + "与已有角色/席位重复。");
        }
    }

    private static bool IsControllerStation(AtcStation station) => station is
        AtcStation.ClearanceDelivery or AtcStation.Ground or AtcStation.Apron
        or AtcStation.Tower or AtcStation.Departure or AtcStation.Approach or AtcStation.Center;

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


/// <summary>Builds a local, non-fabricated status snapshot for Doubao TTS. It never reads
/// credentials and always leaves cloud model/voice/quota checks unverified.</summary>
public static class DoubaoTtsStatusEvaluator
{
    public static DoubaoTtsServiceStatus Evaluate(DoubaoTtsSettings? settings, bool credentialsPresent)
    {
        if (settings is null)
            return new() { Message = "未配置豆包 TTS。" };

        var issues = DoubaoTtsSettingsValidator.Validate(settings);
        if (issues.Count > 0)
            return new()
            {
                CredentialsPresent = credentialsPresent,
                ResourceId = settings.ResourceId ?? string.Empty,
                Message = "本地配置无效：" + string.Join("；", issues)
            };

        var voiceCount = (settings.AuthorizedVoiceTypes ?? Array.Empty<string>()).Length;
        var assignmentCount = (settings.VoiceAssignments ?? Array.Empty<TtsVoiceAssignment>()).Length;
        return new()
        {
            IsLocallyValid = true,
            CredentialsPresent = credentialsPresent,
            ResourceId = settings.ResourceId,
            AuthorizedVoiceCount = voiceCount,
            AssignmentCount = assignmentCount,
            ModelAvailability = "未验证",
            VoiceAvailability = "未验证",
            QuotaStatus = "未知",
            Message = $"模型/资源 ID：{settings.ResourceId}；本机登记音色 {voiceCount} 个，分角色/席位分配 {assignmentCount} 条；" +
                      $"云端模型与音色可用性未验证，额度状态未知（凭据环境变量{(credentialsPresent ? "已设置" : "未设置")}）。"
        };
    }
}
