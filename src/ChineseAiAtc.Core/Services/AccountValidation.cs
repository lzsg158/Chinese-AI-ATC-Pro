using System.Net.Mail;
using System.Text;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Shared client/server account validation rules for R16.09. Validation performed here
/// is a usability check only; the account service still enforces its own rules.
/// </summary>
public static class AccountValidation
{
    public const int MinimumPasswordLength = 8;
    public const int MaximumPasswordLength = 128;
    public const int VerificationCodeLength = 6;

    public static bool TryNormalizeIdentifier(AccountChannel channel, string? raw, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var value = raw.Trim();
        if (channel == AccountChannel.Phone)
        {
            if (value.StartsWith("+86", StringComparison.Ordinal))
                value = value[3..].TrimStart();
            value = value.Replace(" ", string.Empty).Replace("-", string.Empty);
            if (value.Length != 11 || value[0] != '1' || value[1] < '3' || value[1] > '9')
                return false;
            if (!value.All(char.IsAsciiDigit))
                return false;
            normalized = value;
            return true;
        }

        if (channel == AccountChannel.Email)
        {
            var lower = value.ToLowerInvariant();
            if (lower.Any(char.IsWhiteSpace))
                return false;
            if (!MailAddress.TryCreate(lower, out var address) ||
                !string.Equals(address.Address, lower, StringComparison.Ordinal))
            {
                return false;
            }
            normalized = lower;
            return true;
        }

        return false;
    }

    public static bool IsValidPassword(string? password) =>
        password is { Length: >= MinimumPasswordLength and <= MaximumPasswordLength } &&
        !string.IsNullOrWhiteSpace(password);

    public static bool IsValidVerificationCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return false;
        var value = code.Trim();
        return value.Length == VerificationCodeLength && value.All(char.IsAsciiDigit);
    }

    public static bool FixedTimeCodeEquals(string expected, string actual)
    {
        var left = Encoding.UTF8.GetBytes(expected);
        var right = Encoding.UTF8.GetBytes(actual);
        return left.Length == right.Length &&
               System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(left, right);
    }
}
