using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R01.04: append-only JSONL storage for flight identities, following the
/// same mold as <see cref="AtcProcessedEventJournalFileStore"/>: strict
/// schema validation, bounded record/file sizes, temp-and-move compaction
/// and fail-closed reads. A corrupt journal never yields a partial identity;
/// recovery reports the corruption instead of inventing a session.
///
/// The latest record per aircraft key wins. If the latest records disagree
/// about a flight id (different aircraft key or callsign), lookups report a
/// conflict rather than silently choosing one side.
///
/// Cross-process boundary: every append, lookup and compaction runs under
/// an exclusive lock file (<c>path + ".lock"</c>, FileShare.None, bounded
/// retry) and re-reads the journal from disk inside the lock, so two Host
/// processes sharing one journal cannot interleave writes, lose each
/// other's appends during compaction, or act on a stale in-memory copy.
/// A lock that cannot be acquired in time fails closed; nothing is
/// written and no identity is invented.
/// </summary>
public sealed class FlightIdentityJournalFileStore
{
    public const int CurrentSchemaVersion = 1;
    public const int MaxRememberedRecords = 1024;
    public const int CompactionThreshold = 2048;
    public const int MaxRecordBytes = 2048;
    public const long MaxFileBytes = 4L * 1024 * 1024;

    private const int MaxIdLength = 128;
    private const int MaxCallsignLength = 32;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _gate = new();
    private readonly List<FlightIdentityRecord> _records = [];
    private readonly string _filePath;

    public FlightIdentityJournalFileStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("本地飞行身份文件路径不能为空。", nameof(filePath));

        _filePath = Path.GetFullPath(filePath);
    }

    public string FilePath => _filePath;

    /// <summary>Appends one identity snapshot; returns false with an error code on failure.</summary>
    public bool TryAppend(FlightIdentityRecord record, out string errorCode)
    {
        if (record is null || !IsValidRecord(record))
        {
            errorCode = "INVALID_RECORD";
            return false;
        }

        lock (_gate)
        {
            using var crossProcess = AcquireCrossProcessLock();
            if (crossProcess is null)
            {
                errorCode = "LOCK_TIMEOUT";
                return false;
            }

            if (!ReloadLocked(out errorCode))
                return false;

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
                return CompactLocked(out errorCode);

            errorCode = string.Empty;
            return true;
        }
    }

    /// <summary>
    /// Finds the latest identity for one aircraft key. Corruption and
    /// cross-key flight-id conflicts fail closed with a reason.
    /// </summary>
    public FlightIdentityLookupResult LookupByAircraftKey(
        string aircraftKey,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        string Msg(string chinese, string english) =>
            language == AtcPhraseologyLanguage.English ? english : chinese;

        if (string.IsNullOrWhiteSpace(aircraftKey))
        {
            return new FlightIdentityLookupResult
            {
                Status = FlightIdentityLookupStatus.NotFound,
                Message = Msg("航空器标识为空，无可恢复的飞行身份。",
                    "Aircraft key is empty; there is no flight identity to recover.")
            };
        }

        lock (_gate)
        {
            using var crossProcess = AcquireCrossProcessLock();
            if (crossProcess is null)
            {
                return new FlightIdentityLookupResult
                {
                    Status = FlightIdentityLookupStatus.Corrupt,
                    ErrorCode = "LOCK_TIMEOUT",
                    Message = Msg("飞行身份记录被其他进程占用，已拒绝恢复，不编造会话。",
                        "The flight identity journal is held by another process; recovery is refused instead of inventing a session.")
                };
            }

            if (!ReloadLocked(out var errorCode))
            {
                return new FlightIdentityLookupResult
                {
                    Status = FlightIdentityLookupStatus.Corrupt,
                    ErrorCode = errorCode,
                    Message = Msg("飞行身份记录损坏或不可读，已拒绝恢复，不编造会话。",
                        "The flight identity journal is corrupt or unreadable; recovery is refused instead of inventing a session.")
                };
            }

            var key = aircraftKey.Trim();
            var latest = LatestByAircraftKeyLocked();
            if (!latest.TryGetValue(key, out var record))
            {
                return new FlightIdentityLookupResult
                {
                    Status = FlightIdentityLookupStatus.NotFound,
                    Message = Msg($"未找到 {key} 的飞行身份记录。",
                        $"No flight identity record exists for {key}.")
                };
            }

            var conflict = latest.Values.Any(other =>
                !string.Equals(other.AircraftKey, key, StringComparison.Ordinal)
                && string.Equals(other.FlightId, record.FlightId, StringComparison.Ordinal));
            if (conflict)
            {
                return new FlightIdentityLookupResult
                {
                    Status = FlightIdentityLookupStatus.Conflict,
                    ErrorCode = "FLIGHT_ID_CONFLICT",
                    Message = Msg("同一飞行 ID 出现在多个航空器标识下，身份冲突，已拒绝恢复。",
                        "The same flight id appears under multiple aircraft keys; identity conflict, recovery refused.")
                };
            }

            return new FlightIdentityLookupResult
            {
                Status = FlightIdentityLookupStatus.Found,
                Record = record,
                Message = Msg($"已找到飞行身份 {record.FlightId}（{record.Callsign}）。",
                    $"Found flight identity {record.FlightId} ({record.Callsign}).")
            };
        }
    }

    private Dictionary<string, FlightIdentityRecord> LatestByAircraftKeyLocked()
    {
        var latest = new Dictionary<string, FlightIdentityRecord>(StringComparer.Ordinal);
        foreach (var record in _records)
            latest[record.AircraftKey] = record;
        return latest;
    }

    private bool ReloadLocked(out string errorCode)
    {
        // Always re-read inside the cross-process lock: another process may
        // have appended or compacted since this instance last looked.
        if (!ReadAllLocked(out var loaded, out errorCode))
            return false;

        _records.Clear();
        _records.AddRange(loaded);
        return true;
    }

    private FileStream? AcquireCrossProcessLock()
    {
        var lockPath = _filePath + ".lock";
        for (var attempt = 0; attempt < 100; attempt++)
        {
            try
            {
                var directory = Path.GetDirectoryName(lockPath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                return new FileStream(
                    lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite,
                    FileShare.None);
            }
            catch (Exception error) when (IsExpectedIoError(error))
            {
                Thread.Sleep(20);
            }
        }

        return null;
    }

    private bool ReadAllLocked(
        out IReadOnlyList<FlightIdentityRecord> records,
        out string errorCode)
    {
        records = Array.Empty<FlightIdentityRecord>();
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

            var loaded = new List<FlightIdentityRecord>();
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
        // Keep only the latest record per aircraft key, bounded.
        var latest = LatestByAircraftKeyLocked().Values
            .OrderBy(record => record.UpdatedAt)
            .TakeLast(MaxRememberedRecords)
            .ToArray();
        var temporary = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(
                temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                foreach (var record in latest)
                    stream.Write(SerializeLine(record));
            }

            File.Move(temporary, _filePath, overwrite: true);
            _records.Clear();
            _records.AddRange(latest);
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

    private static byte[] SerializeLine(FlightIdentityRecord record)
    {
        var json = JsonSerializer.Serialize(
            new JournalLine(CurrentSchemaVersion, record),
            SerializerOptions);
        return StrictUtf8.GetBytes(json + "\n");
    }

    internal static bool IsValidRecord(FlightIdentityRecord record) =>
        IsValidId(record.FlightId)
        && IsValidId(record.AircraftKey)
        && IsValidId(record.SessionId)
        && !string.IsNullOrWhiteSpace(record.Callsign)
        && record.Callsign.Trim().Length <= MaxCallsignLength
        && !string.Equals(record.Callsign.Trim(), "未知呼号", StringComparison.Ordinal)
        && Enum.IsDefined(record.Phase)
        && Enum.IsDefined(record.Station)
        && (record.AirportRecordId is null
            || (record.AirportRecordId.Trim().Length is > 0 and <= MaxIdLength))
        && record.UpdatedAt != default;

    private static bool IsValidId(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= MaxIdLength;

    private static bool IsExpectedIoError(Exception error) =>
        error is IOException
            or UnauthorizedAccessException
            or NotSupportedException
            or SecurityException;

    private sealed record JournalLine(int SchemaVersion, FlightIdentityRecord? Record);
}
