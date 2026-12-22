namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Local flight-record search filter (MOD-32 / R15.08). All fields are
/// optional; the time range is [FromUtc, ToUtc). Searching never modifies
/// the source logs.
/// </summary>
public sealed record FlightRecordQuery
{
    public string? FlightId { get; init; }
    public string? Callsign { get; init; }
    public DateTimeOffset? FromUtc { get; init; }
    public DateTimeOffset? ToUtc { get; init; }
    public IReadOnlyCollection<FlightRecordEventType>? Types { get; init; }
    public FlightPhase? Phase { get; init; }
}

/// <summary>One problem found in a local record file during search/export.</summary>
public sealed record FlightRecordFileIssue(
    string FileName, int LineNumber, string Code, string Message);

/// <summary>Stable-ordered local search result plus per-file problems.</summary>
public sealed record FlightRecordSearchResult
{
    public IReadOnlyList<FlightRecordEvent> Events { get; init; } = [];
    public IReadOnlyList<FlightRecordFileIssue> Issues { get; init; } = [];
    public int FilesScanned { get; init; }
    public int DuplicateCount { get; init; }
}

/// <summary>
/// Exported single-flight record document. Events keep sequence order;
/// missing sequences appear only as gaps — never as fabricated events.
/// </summary>
public sealed record FlightRecordExportDocument
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public string Kind { get; init; } = "flight-record-export";
    public DateTimeOffset ExportedAtUtc { get; init; }
    public string FlightId { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public int EventCount { get; init; }
    public IReadOnlyList<FlightRecordSequenceGap> Gaps { get; init; } = [];
    public int DuplicateCount { get; init; }
    public IReadOnlyList<FlightRecordFileIssue> Issues { get; init; } = [];
    public IReadOnlyList<FlightRecordEvent> Events { get; init; } = [];
}

/// <summary>Outcome of exporting one flight's complete local record.</summary>
public sealed record FlightRecordExportResult
{
    public bool Found { get; init; }
    public string FlightId { get; init; } = string.Empty;
    public string? DestinationPath { get; init; }
    public int EventCount { get; init; }
    public IReadOnlyList<FlightRecordSequenceGap> Gaps { get; init; } = [];
    public int DuplicateCount { get; init; }
    public IReadOnlyList<FlightRecordFileIssue> Issues { get; init; } = [];
}

/// <summary>
/// Explicit local retention rules. At least one rule must be set. The active
/// (currently written) file is never deleted or modified.
/// </summary>
public sealed record FlightRecordRetentionPolicy
{
    /// <summary>Keep at most this many newest record files.</summary>
    public int? MaxFiles { get; init; }

    /// <summary>Delete files last written strictly before now - MaxAge.</summary>
    public TimeSpan? MaxAge { get; init; }

    /// <summary>Keep total record-file bytes at or below this limit.</summary>
    public long? MaxTotalBytes { get; init; }
}

/// <summary>One retention deletion that failed; the original file remains.</summary>
public sealed record FlightRecordRetentionFailure(string FileName, string Error);

/// <summary>Outcome of applying a retention policy to a local directory.</summary>
public sealed record FlightRecordRetentionResult
{
    public IReadOnlyList<string> DeletedFiles { get; init; } = [];
    public IReadOnlyList<string> KeptFiles { get; init; } = [];
    public IReadOnlyList<string> SkippedActiveFiles { get; init; } = [];
    public IReadOnlyList<FlightRecordRetentionFailure> Failures { get; init; } = [];
    public long BytesFreed { get; init; }
}
