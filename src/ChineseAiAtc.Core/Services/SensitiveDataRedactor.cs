using System.Text.RegularExpressions;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 日志/导出前的凭据脱敏。移植自 StormATC 的 SensitiveDataRedactor（MIT）：
/// Authorization 头、api_key/token/password 字段、常见 provider key 前缀。
/// </summary>
public static class SensitiveDataRedactor
{
    private const string Replacement = "[REDACTED]";

    private static readonly Regex AuthorizationHeaderRegex = new(
        @"(?i)\b(authorization\s*[:=]\s*(?:bearer|token)\s+)[^\s,;""']+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex CredentialFieldRegex = new(
        @"(?i)([""']?(?:api[_-]?key|access[_-]?token|secret|password)[""']?\s*[:=]\s*[""'])([^""'\r\n]+)([""'])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex ProviderKeyRegex = new(
        @"\b(?:sk-or-v1-|sk-|sk-ant-|gsk_|AIza)[A-Za-z0-9_-]{12,}\b",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Redact(string? value)
    {
        if (string.IsNullOrEmpty(value)) return value ?? string.Empty;
        string redacted = AuthorizationHeaderRegex.Replace(value, match => match.Groups[1].Value + Replacement);
        redacted = CredentialFieldRegex.Replace(redacted,
            match => match.Groups[1].Value + Replacement + match.Groups[3].Value);
        return ProviderKeyRegex.Replace(redacted, Replacement);
    }
}
