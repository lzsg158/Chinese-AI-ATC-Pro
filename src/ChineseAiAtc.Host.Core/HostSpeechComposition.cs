using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Production composition root for the Doubao speech adapters.
/// Fail-closed: every missing precondition is listed in the message and no
/// adapter is created until all of them hold. Credential checks only test
/// whether the configured environment variables have a value; secret values
/// are never copied into the message, and a variable name is only echoed
/// after it passes the settings validator's name pattern (so a secret pasted
/// into the name field cannot leak through the message). Composing adapters
/// performs no network or device access and does not prove that the cloud
/// service, the credentials or any voice are actually usable.</summary>
public static class HostSpeechComposition
{
    public static bool TryCreate(
        IHostSpeechCapture? capture,
        IHostAudioOutput? output,
        DoubaoSttSettings? sttSettings,
        DoubaoTtsSettings? ttsSettings,
        Func<string, string?>? envReader,
        out HostSpeechAdapters? adapters,
        out string message)
    {
        adapters = null;
        var problems = new List<string>();

        if (capture is null)
            problems.Add("缺少麦克风采集设备（未提供 IHostSpeechCapture）。");
        if (output is null)
            problems.Add("缺少音频输出设备（未提供 IHostAudioOutput）。");

        var sttIssues = DoubaoSttSettingsValidator.Validate(sttSettings);
        if (sttIssues.Count > 0)
            problems.Add("豆包 STT 设置无效：" + string.Join("；", sttIssues));

        var ttsIssues = DoubaoTtsSettingsValidator.Validate(ttsSettings);
        if (ttsIssues.Count > 0)
            problems.Add("豆包 TTS 设置无效：" + string.Join("；", ttsIssues));

        if (ttsSettings is not null
            && (ttsSettings.AuthorizedVoiceTypes is null
                || ttsSettings.AuthorizedVoiceTypes.Length == 0))
            problems.Add("豆包 TTS 未登记任何授权音色（AuthorizedVoiceTypes 为空），合成会被白名单全部拦截。");

        var read = envReader ?? Environment.GetEnvironmentVariable;
        var checkedNames = new HashSet<string>(StringComparer.Ordinal);
        if (sttSettings is not null && sttIssues.Count == 0)
            CheckCredentials("豆包 STT", RequiredSttVariables(sttSettings), read, checkedNames, problems);
        if (ttsSettings is not null && ttsIssues.Count == 0)
            CheckCredentials("豆包 TTS", RequiredTtsVariables(ttsSettings), read, checkedNames, problems);

        if (problems.Count > 0)
        {
            message = "语音功能未启用，缺少以下条件：" + string.Join(" ", problems);
            return false;
        }

        var usageGuard = new HostSpeechUsageGuard();
        adapters = new HostSpeechAdapters(
            capture!,
            new HostDoubaoSpeechRecognizer(sttSettings!, usageGuard),
            new HostDoubaoSpeechSynthesizer(ttsSettings!, usageGuard),
            output!);
        message = "豆包语音适配器已组合；真实麦克风/扬声器、云端凭据与音色可用性尚未验证。";
        return true;
    }

    /// <summary>Loads the STT/TTS settings from their default files and then
    /// applies the same fail-closed composition. A missing or invalid settings
    /// file is reported per service instead of guessing defaults.</summary>
    public static bool TryCreateFromDefaultSettings(
        IHostSpeechCapture? capture,
        IHostAudioOutput? output,
        out HostSpeechAdapters? adapters,
        out string message)
    {
        adapters = null;
        var problems = new List<string>();

        DoubaoSttSettings? sttSettings = null;
        try
        {
            var loaded = new HostDoubaoSttSettingsWorkspace(
                HostDoubaoSttSettingsWorkspace.DefaultFilePath).Load();
            if (loaded.IsLoaded && loaded.Settings is not null)
                sttSettings = loaded.Settings;
            else
                problems.Add("豆包 STT 设置未载入：" + loaded.Message);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            problems.Add("豆包 STT 设置未载入：无法确定默认设置文件路径。");
        }

        DoubaoTtsSettings? ttsSettings = null;
        try
        {
            var loaded = new HostDoubaoTtsSettingsWorkspace(
                HostDoubaoTtsSettingsWorkspace.DefaultFilePath).Load();
            if (loaded.IsLoaded && loaded.Settings is not null)
                ttsSettings = loaded.Settings;
            else
                problems.Add("豆包 TTS 设置未载入：" + loaded.Message);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            problems.Add("豆包 TTS 设置未载入：无法确定默认设置文件路径。");
        }

        if (problems.Count > 0)
        {
            // Still surface missing devices alongside the load failures so the
            // operator sees every blocker in one message.
            if (capture is null)
                problems.Add("缺少麦克风采集设备（未提供 IHostSpeechCapture）。");
            if (output is null)
                problems.Add("缺少音频输出设备（未提供 IHostAudioOutput）。");
            message = "语音功能未启用，缺少以下条件：" + string.Join(" ", problems);
            return false;
        }

        return TryCreate(capture, output, sttSettings, ttsSettings, null, out adapters, out message);
    }

    private static IEnumerable<string> RequiredSttVariables(DoubaoSttSettings settings) =>
        settings.AuthMode == DoubaoSttAuthMode.AppKeyAndAccessKey
            ? new[] { settings.AppKeyEnvironmentVariable, settings.AccessKeyEnvironmentVariable }
            : new[] { settings.ApiKeyEnvironmentVariable };

    private static IEnumerable<string> RequiredTtsVariables(DoubaoTtsSettings settings) =>
        settings.AuthMode == DoubaoTtsAuthMode.AppKeyAndAccessKey
            ? new[] { settings.AppKeyEnvironmentVariable, settings.AccessKeyEnvironmentVariable }
            : new[] { settings.ApiKeyEnvironmentVariable };

    private static void CheckCredentials(
        string service,
        IEnumerable<string> variableNames,
        Func<string, string?> read,
        HashSet<string> checkedNames,
        List<string> problems)
    {
        foreach (var name in variableNames)
        {
            // Settings already passed validation, so the name matches the
            // DOUBAO_STT_/DOUBAO_TTS_ pattern and is safe to echo. The guard
            // stays as defense in depth: never echo an unvalidated name.
            if (!DoubaoSttSettingsValidator.IsVariableName(name)
                && !DoubaoTtsSettingsValidator.IsVariableName(name))
            {
                problems.Add($"{service} 凭据环境变量名称无效。");
                continue;
            }
            if (!checkedNames.Add(name))
                continue;

            string? value;
            try
            {
                value = read(name);
            }
            catch (Exception)
            {
                problems.Add($"{service} 凭据环境变量 {name} 无法读取。");
                continue;
            }
            if (string.IsNullOrWhiteSpace(value))
                problems.Add($"{service} 凭据环境变量 {name} 未设置。");
        }
    }
}
