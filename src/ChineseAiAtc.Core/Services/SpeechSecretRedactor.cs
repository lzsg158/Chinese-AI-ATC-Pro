using System.Text.RegularExpressions;

namespace ChineseAiAtc.Core.Services;

/// <summary>Best-effort redaction for speech diagnostic text before it can be logged
/// or shown. It strips known credential values plus common auth headers and query
/// parameters; callers must still avoid deliberately writing secrets to logs.</summary>
public static class SpeechSecretRedactor
{
    private static readonly Regex AuthHeaderPattern = new(
        @"(?i)\b(X-Api-Key|X-Api-Access-Key|X-Api-App-Key)\s*[:=]\s*[^\s,;]+",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex AuthorizationHeaderPattern = new(
        @"(?i)\b(Authorization|Proxy-Authorization)\s*[:=]\s*(?:(?:Bearer|Basic)\s+)?[^\s,;]+",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex NamedCredentialPattern = new(
        @"(?i)\b(api[_-]?key|access[_-]?key|app[_-]?key|secret[_-]?key|token|password)\s*[:=]\s*[""']?[^\s""',;]+",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex QueryCredentialPattern = new(
        @"(?i)([?&](?:api[_-]?key|access[_-]?key|app[_-]?key|token)=)[^&\s]+",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static string Redact(string? text, IEnumerable<string?>? knownSecrets = null)
    {
        if (string.IsNullOrEmpty(text))
            return string.Empty;

        var result = text;
        if (knownSecrets is not null)
        {
            foreach (var secret in knownSecrets)
            {
                if (!string.IsNullOrEmpty(secret) && secret.Length >= 4)
                    result = result.Replace(secret, "[REDACTED]", StringComparison.Ordinal);
            }
        }

        result = AuthHeaderPattern.Replace(result, "$1: [REDACTED]");
        result = AuthorizationHeaderPattern.Replace(result, "$1: [REDACTED]");
        result = NamedCredentialPattern.Replace(result, "$1: [REDACTED]");
        result = QueryCredentialPattern.Replace(result, "$1[REDACTED]");
        return result;
    }
}
