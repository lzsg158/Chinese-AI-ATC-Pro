using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Local flight-record archive (MOD-32 / R15.08 local scope): search,
/// single-flight export and retention over the R15.01 JSONL format.
/// Directory, clock and policy are injectable for offline testing. No cloud
/// backup, Host UI, MSFS, COM or real flight data is involved. Corrupt,
/// half-written, missing and duplicate records are reported, never read as
/// valid observations and never silently dropped.
/// </summary>
public sealed class FlightRecordArchive
{
    private static readonly JsonSerializerOptions ExportJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly Func<DateTimeOffset> _utcClock;

    public FlightRecordArchive(
        string directoryPath,
        Func<DateTimeOffset>? utcClock = null)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
            throw new ArgumentException("航班记录目录不能为空。", nameof(directoryPath));
        DirectoryPath = Path.GetFullPath(directoryPath);
        _utcClock = utcClock ?? (() => DateTimeOffset.UtcNow);
    }

    public string DirectoryPath { get; }

    /// <summary>Searches local JSONL files without modifying them.</summary>
    public FlightRecordSearchResult Search(FlightRecordQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        ValidateQuery(query);
        var load = LoadAll();
        var events = load.Events
            .Where(recordEvent => Matches(recordEvent, query))
            .OrderBy(recordEvent => recordEvent.TimestampUtc)
            .ThenBy(recordEvent => recordEvent.FlightId, StringComparer.Ordinal)
            .ThenBy(recordEvent => recordEvent.Sequence)
            .ToList();
        return new FlightRecordSearchResult
        {
            Events = events,
            Issues = load.Issues,
            FilesScanned = load.FilesScanned,
            DuplicateCount = load.DuplicateCount
        };
    }

    /// <summary>
    /// Exports one flight's complete record in sequence order, preserving
    /// gaps and file problems. A missing flight writes nothing.
    /// </summary>
    public FlightRecordExportResult ExportFlight(
        string flightId,
        string destinationPath,
        bool overwrite = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(flightId);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        var destination = Path.GetFullPath(destinationPath);
        var load = LoadAll();
        if (load.SourceFiles.Any(source =>
                string.Equals(source, destination, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException(
                "导出目标不能覆盖源日志文件。", nameof(destinationPath));
        }
        var relativeToRecords = Path.GetRelativePath(DirectoryPath, destination);
        if (!Path.IsPathRooted(relativeToRecords)
            && relativeToRecords != ".."
            && !relativeToRecords.StartsWith(".." + Path.DirectorySeparatorChar,
                StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "导出目标不能位于航班记录目录内，以免被当作新的记录文件。",
                nameof(destinationPath));
        }

        var events = load.Events
            .Where(recordEvent => string.Equals(
                recordEvent.FlightId, flightId.Trim(), StringComparison.Ordinal))
            .OrderBy(recordEvent => recordEvent.Sequence)
            .ToList();
        if (events.Count == 0)
        {
            return new FlightRecordExportResult
            {
                Found = false,
                FlightId = flightId.Trim(),
                Issues = load.Issues,
                DuplicateCount = load.DuplicateCount
            };
        }
        if (File.Exists(destination) && !overwrite)
            throw new IOException($"导出文件已存在且未允许覆盖：{destination}");

        var gaps = ComputeGaps(events);
        var document = new FlightRecordExportDocument
        {
            ExportedAtUtc = RequireUtc(_utcClock()),
            FlightId = events[0].FlightId,
            Callsign = events[0].Callsign,
            EventCount = events.Count,
            Gaps = gaps,
            DuplicateCount = load.DuplicateCount,
            Issues = load.Issues,
            Events = events
        };
        WriteAtomically(
            destination,
            JsonSerializer.Serialize(document, ExportJsonOptions) + "\n",
            overwrite);
        return new FlightRecordExportResult
        {
            Found = true,
            FlightId = document.FlightId,
            DestinationPath = destination,
            EventCount = events.Count,
            Gaps = gaps,
            DuplicateCount = load.DuplicateCount,
            Issues = load.Issues
        };
    }

    /// <summary>Reads back an exported single-flight document.</summary>
    public static FlightRecordExportDocument LoadExport(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var json = File.ReadAllText(path, Encoding.UTF8);
        var document = JsonSerializer.Deserialize<FlightRecordExportDocument>(
                json, ExportJsonOptions)
            ?? throw new JsonException("航班记录导出文件为空或无法解析。");
        if (document.SchemaVersion != FlightRecordExportDocument.CurrentSchemaVersion
            || document.Kind != "flight-record-export")
            throw new JsonException("航班记录导出文件版本或类型不受支持。");
        foreach (var recordEvent in document.Events)
        {
            var issues = FlightRecordEventValidator.Validate(recordEvent);
            if (issues.Count > 0)
            {
                throw new JsonException(
                    "导出文件含校验失败的事件：" +
                    string.Join("；", issues.Select(issue => issue.Code)));
            }
        }
        return document;
    }

    /// <summary>
    /// Applies explicit count/age/size retention rules to top-level JSONL
    /// files. The active file is never deleted or modified; a failed
    /// deletion keeps the original file and is reported.
    /// </summary>
    public FlightRecordRetentionResult ApplyRetention(
        FlightRecordRetentionPolicy policy,
        string? activeFilePath = null)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ValidatePolicy(policy);
        if (!Directory.Exists(DirectoryPath))
        {
            return new FlightRecordRetentionResult();
        }

        var active = string.IsNullOrWhiteSpace(activeFilePath)
            ? null
            : Path.GetFullPath(activeFilePath);
        var now = RequireUtc(_utcClock());
        var files = ListRecordEntries()
            .Select(path => new FileInfo(path))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ThenBy(file => file.Name, StringComparer.Ordinal)
            .ToList();

        var toDelete = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (policy.MaxAge is { } maxAge)
        {
            var cutoff = now - maxAge;
            foreach (var file in files)
            {
                // Boundary: exactly at the cutoff is kept.
                if (file.LastWriteTimeUtc < cutoff.UtcDateTime)
                    toDelete.Add(file.FullName);
            }
        }
        if (policy.MaxFiles is { } maxFiles)
        {
            foreach (var file in files.Skip(maxFiles))
                toDelete.Add(file.FullName);
        }
        if (policy.MaxTotalBytes is { } maxBytes)
        {
            long total = files
                .Where(file => !toDelete.Contains(file.FullName))
                .Sum(SafeLength);
            foreach (var file in files.AsEnumerable().Reverse())
            {
                if (total <= maxBytes)
                    break;
                if (toDelete.Contains(file.FullName)
                    || IsActive(file.FullName, active))
                    continue;
                toDelete.Add(file.FullName);
                total -= SafeLength(file);
            }
        }

        var deleted = new List<string>();
        var kept = new List<string>();
        var skippedActive = new List<string>();
        var failures = new List<FlightRecordRetentionFailure>();
        long bytesFreed = 0;
        foreach (var file in files)
        {
            if (!toDelete.Contains(file.FullName))
            {
                kept.Add(file.Name);
                continue;
            }
            if (IsActive(file.FullName, active))
            {
                skippedActive.Add(file.Name);
                kept.Add(file.Name);
                continue;
            }
            try
            {
                var length = SafeLength(file);
                File.Delete(file.FullName);
                deleted.Add(file.Name);
                bytesFreed += length;
            }
            catch (Exception error) when (error is IOException
                or UnauthorizedAccessException)
            {
                failures.Add(new FlightRecordRetentionFailure(file.Name, error.Message));
                kept.Add(file.Name);
            }
        }

        return new FlightRecordRetentionResult
        {
            DeletedFiles = deleted,
            KeptFiles = kept,
            SkippedActiveFiles = skippedActive,
            Failures = failures,
            BytesFreed = bytesFreed
        };
    }

    private sealed record LoadResult(
        List<FlightRecordEvent> Events,
        List<FlightRecordFileIssue> Issues,
        List<string> SourceFiles,
        int FilesScanned,
        int DuplicateCount);

    private LoadResult LoadAll()
    {
        var issues = new List<FlightRecordFileIssue>();
        if (!Directory.Exists(DirectoryPath))
        {
            issues.Add(new FlightRecordFileIssue(
                string.Empty, 0, "SOURCE_DIRECTORY_MISSING",
                "航班记录目录不存在，未读取到任何记录。"));
            return new LoadResult([], issues, [], 0, 0);
        }

        var files = ListRecordFiles();
        var events = new List<FlightRecordEvent>();
        var seen = new HashSet<(string FlightId, long Sequence)>();
        var duplicates = 0;
        foreach (var file in files)
        {
            var recovery = FlightRecordRecovery.Load(file);
            var fileName = Path.GetFileName(file);
            issues.AddRange(recovery.Issues.Select(issue =>
                new FlightRecordFileIssue(
                    fileName, issue.LineNumber, issue.Code, issue.Message)));
            foreach (var flight in recovery.Flights.Values
                         .OrderBy(value => value.FlightId, StringComparer.Ordinal))
            {
                duplicates += flight.DuplicateCount;
                foreach (var recordEvent in flight.Events)
                {
                    if (!seen.Add((recordEvent.FlightId, recordEvent.Sequence)))
                    {
                        duplicates++;
                        issues.Add(new FlightRecordFileIssue(
                            fileName, 0, "DUPLICATE_SEQUENCE",
                            $"飞行 {recordEvent.FlightId} 序号 {recordEvent.Sequence} " +
                            "在多个文件中重复，保留首次记录。"));
                        continue;
                    }
                    events.Add(recordEvent);
                }
            }
        }
        return new LoadResult(events, issues, files, files.Count, duplicates);
    }

    // Retention also sees stray directories named *.jsonl so they are
    // reported as failures and kept, never silently ignored or removed.
    private List<string> ListRecordEntries() =>
        Directory.EnumerateFileSystemEntries(
                DirectoryPath, "*.jsonl", SearchOption.TopDirectoryOnly)
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ToList();

    private static long SafeLength(FileInfo file)
    {
        try
        {
            return Directory.Exists(file.FullName) ? 0 : file.Length;
        }
        catch (Exception error) when (error is IOException
            or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private List<string> ListRecordFiles() =>
        Directory.EnumerateFiles(DirectoryPath, "*.jsonl", SearchOption.TopDirectoryOnly)
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ToList();

    private static bool Matches(FlightRecordEvent recordEvent, FlightRecordQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.FlightId)
            && !string.Equals(recordEvent.FlightId, query.FlightId.Trim(),
                StringComparison.Ordinal))
            return false;
        if (!string.IsNullOrWhiteSpace(query.Callsign)
            && !string.Equals(recordEvent.Callsign, query.Callsign.Trim(),
                StringComparison.OrdinalIgnoreCase))
            return false;
        if (query.FromUtc is { } from && recordEvent.TimestampUtc < from)
            return false;
        if (query.ToUtc is { } to && recordEvent.TimestampUtc >= to)
            return false;
        if (query.Types is { Count: > 0 } && !query.Types.Contains(recordEvent.Type))
            return false;
        if (query.Phase is { } phase && recordEvent.Phase != phase)
            return false;
        return true;
    }

    private static List<FlightRecordSequenceGap> ComputeGaps(
        IReadOnlyList<FlightRecordEvent> events)
    {
        var gaps = new List<FlightRecordSequenceGap>();
        long expected = 1;
        foreach (var recordEvent in events)
        {
            if (recordEvent.Sequence > expected)
                gaps.Add(new FlightRecordSequenceGap(expected, recordEvent.Sequence - 1));
            expected = recordEvent.Sequence + 1;
        }
        return gaps;
    }

    private static void ValidateQuery(FlightRecordQuery query)
    {
        if (query.FromUtc is { } from && from.Offset != TimeSpan.Zero)
            throw new ArgumentException("检索起始时间必须是 UTC。", nameof(query));
        if (query.ToUtc is { } to && to.Offset != TimeSpan.Zero)
            throw new ArgumentException("检索结束时间必须是 UTC。", nameof(query));
        if (query.FromUtc is { } start && query.ToUtc is { } end && start >= end)
            throw new ArgumentException("检索时间范围必须满足 FromUtc < ToUtc。", nameof(query));
        if (query.Types is not null && query.Types.Any(type => !Enum.IsDefined(type)))
            throw new ArgumentException("检索事件类型无效。", nameof(query));
        if (query.Phase is { } phase && !Enum.IsDefined(phase))
            throw new ArgumentException("检索飞行阶段无效。", nameof(query));
    }

    private static void ValidatePolicy(FlightRecordRetentionPolicy policy)
    {
        if (policy.MaxFiles is null && policy.MaxAge is null
            && policy.MaxTotalBytes is null)
            throw new ArgumentException("保留策略至少需要一条明确规则。", nameof(policy));
        if (policy.MaxFiles is <= 0)
            throw new ArgumentException("MaxFiles 必须为正数。", nameof(policy));
        if (policy.MaxAge is { } age && age <= TimeSpan.Zero)
            throw new ArgumentException("MaxAge 必须为正。", nameof(policy));
        if (policy.MaxTotalBytes is <= 0)
            throw new ArgumentException("MaxTotalBytes 必须为正数。", nameof(policy));
    }

    private static bool IsActive(string path, string? active) =>
        active is not null
        && string.Equals(path, active, StringComparison.OrdinalIgnoreCase);

    private static DateTimeOffset RequireUtc(DateTimeOffset value) =>
        value.Offset == TimeSpan.Zero
            ? value
            : throw new InvalidOperationException("注入时钟必须返回 UTC 时间。");

    private static void WriteAtomically(string destination, string content, bool overwrite)
    {
        var directory = Path.GetDirectoryName(destination)
            ?? throw new InvalidOperationException("导出文件缺少目录。");
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(
            directory, $".{Path.GetFileName(destination)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, content, Encoding.UTF8);
            File.Move(temporary, destination, overwrite);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}
