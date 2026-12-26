namespace ChineseAiAtc.Core.Models;

/// <summary>Optional cloud backup policy. Backup is opt-in and never changes the local
/// foundation: failures are reported and local flight records remain authoritative.</summary>
public sealed record CloudBackupPolicy
{
    public const int MaximumKeepPerFlight = 50;
    public const int MaximumUploadBytes = 32 * 1024 * 1024;

    public bool Enabled { get; init; }
    public int KeepPerFlight { get; init; } = 5;
    public int MaxUploadBytes { get; init; } = 8 * 1024 * 1024;
}

/// <summary>Outcome of uploading a single flight export to the configured backup transport.</summary>
public sealed record CloudBackupResult
{
    public bool Succeeded { get; init; }
    public string FlightId { get; init; } = string.Empty;
    public string? RemoteName { get; init; }
    public long Bytes { get; init; }
    public int PrunedCount { get; init; }
    public string Message { get; init; } = string.Empty;
}

/// <summary>Outcome of restoring one export from backup. A restored file is validated as a
/// flight-record-export document before it is written to the local destination.</summary>
public sealed record CloudBackupRestoreResult
{
    public bool Succeeded { get; init; }
    public string? LocalPath { get; init; }
    public string Message { get; init; } = string.Empty;
}

/// <summary>Outcome of a transport upload. Transports must not report success unless the bytes
/// were fully written/uploaded and can be listed again.</summary>
public sealed record CloudBackupUploadResult
{
    public bool Succeeded { get; init; }
    public string? RemoteName { get; init; }
    public string Message { get; init; } = string.Empty;
}
