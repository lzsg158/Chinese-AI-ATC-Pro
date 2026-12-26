using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// Stores an opted-in local login for the offline reference account service.
/// The password is protected with Windows DPAPI in the current-user scope; on
/// non-Windows platforms or when protection fails nothing is persisted.
/// </summary>
internal static class AccountRememberStore
{
    public const string FileName = "account-remember.json";

    public static string FilePath =>
        Path.Combine(HostSafeExitService.DefaultApplicationDirectory, FileName);

    public sealed record RememberedLogin(string Username, string Password);

    private sealed record StoredLogin(string Username, string ProtectedPassword);

    public static RememberedLogin? Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return null;
            var stored = JsonSerializer.Deserialize<StoredLogin>(File.ReadAllText(FilePath));
            if (stored is null || string.IsNullOrWhiteSpace(stored.Username) ||
                string.IsNullOrWhiteSpace(stored.ProtectedPassword))
                return null;
            var password = Unprotect(stored.ProtectedPassword);
            return string.IsNullOrEmpty(password)
                ? null
                : new RememberedLogin(stored.Username.Trim(), password);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or FormatException)
        {
            return null;
        }
    }

    public static bool TrySave(string username, string password)
    {
        var protectedPassword = Protect(password);
        if (protectedPassword is null)
            return false;
        try
        {
            var directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);
            var temporary = FilePath + ".tmp";
            File.WriteAllText(temporary,
                JsonSerializer.Serialize(new StoredLogin(username.Trim(), protectedPassword)));
            File.Move(temporary, FilePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static void Clear()
    {
        try
        {
            if (File.Exists(FilePath))
                File.Delete(FilePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Credential cleanup is best effort here; the offline service never
            // requires this file to sign in.
        }
    }

    private const int CryptProtectUiForbidden = 0x1;

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int Size;
        public IntPtr Data;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(
        ref DataBlob dataIn,
        string? description,
        IntPtr optionalEntropy,
        IntPtr reserved,
        IntPtr promptStruct,
        int flags,
        out DataBlob dataOut);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(
        ref DataBlob dataIn,
        IntPtr description,
        IntPtr optionalEntropy,
        IntPtr reserved,
        IntPtr promptStruct,
        int flags,
        out DataBlob dataOut);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr LocalFree(IntPtr memory);

    private static string? Protect(string plainText)
    {
        if (string.IsNullOrEmpty(plainText) || !OperatingSystem.IsWindows())
            return null;
        var bytes = Encoding.UTF8.GetBytes(plainText);
        var inputPointer = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, inputPointer, bytes.Length);
            var input = new DataBlob { Size = bytes.Length, Data = inputPointer };
            if (!CryptProtectData(ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    CryptProtectUiForbidden, out var output))
                return null;
            try
            {
                var protectedBytes = new byte[output.Size];
                if (output.Size > 0)
                    Marshal.Copy(output.Data, protectedBytes, 0, output.Size);
                return Convert.ToBase64String(protectedBytes);
            }
            finally
            {
                if (output.Data != IntPtr.Zero)
                    LocalFree(output.Data);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(inputPointer);
        }
    }

    private static string? Unprotect(string protectedText)
    {
        if (!OperatingSystem.IsWindows())
            return null;
        var bytes = Convert.FromBase64String(protectedText);
        var inputPointer = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, inputPointer, bytes.Length);
            var input = new DataBlob { Size = bytes.Length, Data = inputPointer };
            if (!CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    CryptProtectUiForbidden, out var output))
                return null;
            try
            {
                var plainBytes = new byte[output.Size];
                if (output.Size > 0)
                    Marshal.Copy(output.Data, plainBytes, 0, output.Size);
                return Encoding.UTF8.GetString(plainBytes);
            }
            finally
            {
                if (output.Data != IntPtr.Zero)
                    LocalFree(output.Data);
            }
        }
        finally
        {
            Marshal.FreeHGlobal(inputPointer);
        }
    }
}
