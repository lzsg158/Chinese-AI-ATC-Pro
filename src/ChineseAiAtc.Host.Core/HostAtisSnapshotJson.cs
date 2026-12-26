using System.Security;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Reads an operator-supplied ATIS snapshot JSON file for the offline Host
/// window. It only parses the file; validity, edition issuance and stale
/// checks remain the responsibility of AtisInformationManager and the Core
/// playback coordinator. Unknown members, comments and duplicate JSON
/// members are rejected rather than silently ignored.
/// </summary>
public static class HostAtisSnapshotJson
{
    public const int MaximumInputBytes = 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        MaxDepth = 16,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static bool TryReadFile(
        string? filePath,
        out AtisSnapshot? snapshot,
        out string message)
    {
        snapshot = null;
        if (string.IsNullOrWhiteSpace(filePath))
        {
            message = "请选择 ATIS 快照 JSON 文件。";
            return false;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(filePath);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException
            or PathTooLongException or SecurityException)
        {
            message = $"ATIS 快照路径无效：{error.Message}";
            return false;
        }

        try
        {
            if (!File.Exists(fullPath))
            {
                message = $"ATIS 快照文件不存在：{fullPath}";
                return false;
            }
            var info = new FileInfo(fullPath);
            if (info.Length > MaximumInputBytes)
            {
                message = $"ATIS 快照文件超过 {MaximumInputBytes / 1024} KiB 上限。";
                return false;
            }
            var text = File.ReadAllText(fullPath);
            snapshot = JsonSerializer.Deserialize<AtisSnapshot>(text, Options);
            if (snapshot is null)
            {
                message = "ATIS 快照 JSON 为空。";
                return false;
            }
            message = "已读取 ATIS 快照文件。";
            return true;
        }
        catch (JsonException error)
        {
            message = $"ATIS 快照 JSON 无法解析：{error.Message}";
            return false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or NotSupportedException or SecurityException)
        {
            message = $"读取 ATIS 快照失败：{error.Message}";
            return false;
        }
    }
}
