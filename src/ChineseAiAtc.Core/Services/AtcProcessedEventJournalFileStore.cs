using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Append-only JSONL storage for manager-level processed event IDs. The caller chooses
/// the local file path; this store never selects a cloud, simulator or application path.
/// Records contain a message hash rather than the message text. When the file grows beyond
/// the configured threshold it is compacted to the most recent records with a temp-and-move.
/// </summary>
public sealed class AtcProcessedEventJournalFileStore : IAtcProcessedEventStore
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxRememberedRecords = 4096;
    public const int CompactionThreshold = 8192;
    public const int MaxRecordBytes = 2048;
    public const long MaxFileBytes = 16L * 1024 * 1024;

    private const int MaxEventIdLength = 128;
    private const int MaxSessionIdLength = 128;
    private const int MessageHashLength = 64;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly object _gate = new();
    private readonly List<AtcProcessedEventRecord> _records = [];
    private readonly string _filePath;
    private bool _loaded;

    public AtcProcessedEventJournalFileStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("本地事件去重文件路径不能为空。", nameof(filePath));

        _filePath = Path.GetFullPath(filePath);
    }

    public string FilePath => _filePath;

    public bool TryLoad(
        out IReadOnlyList<AtcProcessedEventRecord> records,
        out string errorCode)
    {
        lock (_gate)
        {
            if (!ReadAllLocked(out var loaded, out errorCode))
            {
                records = Array.Empty<AtcProcessedEventRecord>();
                return false;
            }

            _records.Clear();
            _records.AddRange(loaded);
            _loaded = true;
            records = _records.ToArray();
            return true;
        }
    }

    public bool TryAppend(AtcProcessedEventRecord record, out string errorCode)
    {
        if (record is null)
        {
            errorCode = "INVALID_RECORD";
            return false;
        }

        lock (_gate)
        {
            if (!IsValidRecord(record))
            {
                errorCode = "INVALID_RECORD";
                return false;
            }

            if (!_loaded)
            {
                if (!ReadAllLocked(out var loaded, out errorCode))
                    return false;

                _records.Clear();
                _records.AddRange(loaded);
                _loaded = true;
            }

            byte[] line;
            try
            {
                line = SerializeLine(record);
            }
            catch (JsonException)
            {
                errorCode = "SERIALIZATION_FAILED";
                return false;
            }

            if (line.Length > MaxRecordBytes)
            {
                errorCode = "RECORD_TOO_LARGE";
                return false;
            }

            try
            {
                var directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                using var stream = new FileStream(
                    _filePath, FileMode.Append, FileAccess.Write, FileShare.Read);
                stream.Write(line);
            }
            catch (Exception error) when (IsExpectedIoError(error))
            {
                errorCode = "APPEND_FAILED";
                return false;
            }

            _records.Add(record);
            if (_records.Count > CompactionThreshold)
            {
                var compacted = CompactLocked(out errorCode);
                if (!compacted)
                    return false;
            }

            errorCode = string.Empty;
            return true;
        }
    }

    private bool ReadAllLocked(
        out IReadOnlyList<AtcProcessedEventRecord> records,
        out string errorCode)
    {
        records = Array.Empty<AtcProcessedEventRecord>();
        if (!File.Exists(_filePath))
        {
            errorCode = string.Empty;
            return true;
        }

        try
        {
            if (new FileInfo(_filePath).Length > MaxFileBytes)
            {
                errorCode = "FILE_TOO_LARGE";
                return false;
            }

            var loaded = new List<AtcProcessedEventRecord>();
            using var stream = new FileStream(
                _filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = new StreamReader(stream, StrictUtf8, detectEncodingFromByteOrderMarks: true);
            while (reader.ReadLine() is { } line)
            {
                if (line.Length == 0)
                    continue;

                if (StrictUtf8.GetByteCount(line) > MaxRecordBytes)
                {
                    errorCode = "RECORD_TOO_LARGE";
                    return false;
                }

                JournalLine? parsed;
                try
                {
                    parsed = JsonSerializer.Deserialize<JournalLine>(line, SerializerOptions);
                }
                catch (JsonException)
                {
                    errorCode = "INVALID_JSON";
                    return false;
                }

                if (parsed is null
                    || parsed.SchemaVersion != CurrentSchemaVersion
                    || parsed.Record is null
                    || !IsValidRecord(parsed.Record))
                {
                    errorCode = "INVALID_RECORD";
                    return false;
                }

                loaded.Add(parsed.Record);
            }

            records = loaded;
            errorCode = string.Empty;
            return true;
        }
        catch (Exception error) when (IsExpectedIoError(error) || error is DecoderFallbackException)
        {
            errorCode = "READ_FAILED";
            return false;
        }
    }

    private bool CompactLocked(out string errorCode)
    {
        var keep = _records
            .Skip(Math.Max(0, _records.Count - MaxRememberedRecords))
            .ToArray();
        var temporary = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(
                temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                foreach (var record in keep)
                    stream.Write(SerializeLine(record));
            }

            File.Move(temporary, _filePath, overwrite: true);
            _records.Clear();
            _records.AddRange(keep);
            errorCode = string.Empty;
            return true;
        }
        catch (Exception error) when (IsExpectedIoError(error) || error is JsonException)
        {
            errorCode = "COMPACTION_FAILED";
            return false;
        }
        finally
        {
            if (File.Exists(temporary))
            {
                try
                {
                    File.Delete(temporary);
                }
                catch (Exception error) when (IsExpectedIoError(error))
                {
                    // The compaction result already reports failure; the temp file is non-authoritative.
                }
            }
        }
    }

    private static byte[] SerializeLine(AtcProcessedEventRecord record)
    {
        var json = JsonSerializer.Serialize(
            new JournalLine(CurrentSchemaVersion, record),
            SerializerOptions);
        return StrictUtf8.GetBytes(json + "\n");
    }

    private static bool IsValidRecord(AtcProcessedEventRecord record) =>
        !string.IsNullOrWhiteSpace(record.EventId)
        && record.EventId.Length <= MaxEventIdLength
        && !string.IsNullOrWhiteSpace(record.SessionId)
        && record.SessionId.Length <= MaxSessionIdLength
        && record.MessageHash.Length == MessageHashLength
        && record.MessageHash.All(Uri.IsHexDigit);

    private static bool IsExpectedIoError(Exception error) =>
        error is IOException
            or UnauthorizedAccessException
            or NotSupportedException
            or SecurityException;

    private sealed record JournalLine(int SchemaVersion, AtcProcessedEventRecord? Record);
}
