using System.Diagnostics;
using System.IO;

namespace ChineseAiAtc.Host;

/// <summary>Local bounded crash evidence without passwords, configuration
/// values, request bodies or account identifiers. Shared by product windows.</summary>
internal static class HostFeatureDiagnostics
{
    private static readonly object Gate = new();
    private const long MaxBytes = 512 * 1024;
    public static string ReportPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ChineseAiAtcPro", "diagnostics", "host-errors.log");

    public static void Record(string feature, Exception error)
    {
        try
        {
            // Stack methods, not file paths or exception messages (which may
            // contain user data, paths, or an endpoint credential).
            var frames = new StackTrace(error, false).GetFrames() ?? [];
            var stack = string.Join(Environment.NewLine, frames.Take(32).Select(frame =>
            {
                var method = frame.GetMethod();
                return $"  {method?.DeclaringType?.FullName}.{method?.Name}";
            }));
            var entry = $"{DateTimeOffset.UtcNow:O} [{feature}] {error.GetType().FullName}{Environment.NewLine}{stack}{Environment.NewLine}";
            lock (Gate)
            {
                var path = ReportPath;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (File.Exists(path) && new FileInfo(path).Length >= MaxBytes)
                    File.Delete(path);
                File.AppendAllText(path, entry);
            }
        }
        catch { /* Diagnostics must never throw on the original failure path. */ }
    }
}
