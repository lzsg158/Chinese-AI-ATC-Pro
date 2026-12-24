using System.Security.Cryptography;
using System.Text;

namespace ChineseAiAtc.Core.Services;

/// <summary>Builds the opaque local grant reference for a SimBrief public username.
/// It is a salted SHA-256 hash, not an OAuth token and not proof of account ownership.</summary>
public static class SimBriefAuthorizationReference
{
    public const string Prefix = "simbrief-public:";
    private const int MaxUsernameLength = 128;
    private const string Domain = "ChineseAiAtcPro.SimBrief.PublicUsername.v1:";

    public static string? TryBuild(string? username)
    {
        var trimmed = username?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxUsernameLength
            || trimmed.Any(char.IsControl))
            return null;
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(
            Domain + trimmed.ToLowerInvariant()));
        return Prefix + Convert.ToHexString(digest).ToLowerInvariant();
    }

    public static bool IsValidReference(string? reference)
    {
        if (reference is null || !reference.StartsWith(Prefix, StringComparison.Ordinal)
            || reference.Length != Prefix.Length + 64)
            return false;
        return reference.AsSpan(Prefix.Length).IndexOfAnyExcept("0123456789abcdef") < 0;
    }
}
