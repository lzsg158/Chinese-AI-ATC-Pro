namespace ChineseAiAtc.Core.Models;

/// <summary>Outcome of one offline system-diagnostics check (R16.11 / MOD-31).</summary>
public enum SystemDiagnosticCheckStatus
{
    Passed,
    Warning,
    Failed,
    NotTested,
    NoPermission
}

/// <summary>Rolled-up outcome of a whole diagnostics report.</summary>
public enum SystemDiagnosticOverallStatus
{
    Passed,
    PassedWithNotTested,
    Warning,
    Failed
}

/// <summary>Availability of a capability the diagnostics could assess offline.</summary>
public enum SystemDiagnosticCapabilityStatus
{
    Available,
    Degraded,
    Unavailable,
    NotTested
}

/// <summary>
/// Inputs for an offline diagnostics run. Paths are used only to locate local
/// files; they are never copied into the exported report.
/// </summary>
public sealed record SystemDiagnosticsOptions
{
    public string DataDirectory { get; init; } = string.Empty;
    public string? StorageDirectory { get; init; }
    public string? AudioSettingsPath { get; init; }
    public string? BridgePath { get; init; }
    public string ApplicationName { get; init; } = "Chinese AI ATC Pro";
    public string? ApplicationVersion { get; init; }
}

/// <summary>Sanitized environment/version facts safe to export.</summary>
public sealed record SystemDiagnosticEnvironment
{
    public string ApplicationName { get; init; } = string.Empty;
    public string ApplicationVersion { get; init; } = string.Empty;
    public string CoreAssemblyVersion { get; init; } = string.Empty;
    public string OperatingSystem { get; init; } = string.Empty;
    public string OperatingSystemArchitecture { get; init; } = string.Empty;
    public string ProcessArchitecture { get; init; } = string.Empty;
    public bool Is64BitProcess { get; init; }
    public string FrameworkDescription { get; init; } = string.Empty;
    public string RuntimeVersion { get; init; } = string.Empty;
    public int LogicalProcessorCount { get; init; }
}

/// <summary>One validation issue found while checking a data file.</summary>
public sealed record SystemDiagnosticIssue
{
    public string Code { get; init; } = string.Empty;
    public string Severity { get; init; } = string.Empty;
    public string Path { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}

/// <summary>One diagnostics check with its outcome, reason and advice.</summary>
public sealed record SystemDiagnosticCheck
{
    public string Id { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public SystemDiagnosticCheckStatus Status { get; init; }
    public string Summary { get; init; } = string.Empty;
    public string? FailureReason { get; init; }
    public string? Recommendation { get; init; }
    public IReadOnlyDictionary<string, string> Details { get; init; } =
        new Dictionary<string, string>();
}

/// <summary>Metadata and validation outcome for one local data file.</summary>
public sealed record SystemDiagnosticDataFile
{
    public string LogicalPath { get; init; } = string.Empty;
    public bool Exists { get; init; }
    public long? SizeBytes { get; init; }
    public string? Sha256 { get; init; }
    public DateTimeOffset? LastModifiedUtc { get; init; }
    public int? SchemaVersion { get; init; }
    public string? DataId { get; init; }
    public string? DataVersion { get; init; }
    public int? RecordCount { get; init; }
    public SystemDiagnosticCheckStatus ValidationStatus { get; init; }
    public int ErrorCount { get; init; }
    public int WarningCount { get; init; }
    public IReadOnlyList<SystemDiagnosticIssue> Issues { get; init; } = [];
}

/// <summary>One capability assessed (or explicitly not assessed) offline.</summary>
public sealed record SystemDiagnosticCapability
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public SystemDiagnosticCapabilityStatus Status { get; init; }
    public string Summary { get; init; } = string.Empty;
}

/// <summary>Check counts by status.</summary>
public sealed record SystemDiagnosticSummary
{
    public int PassedCount { get; init; }
    public int WarningCount { get; init; }
    public int FailedCount { get; init; }
    public int NotTestedCount { get; init; }
    public int NoPermissionCount { get; init; }
}

/// <summary>
/// Exportable, sanitized one-click system diagnostics report. It contains no
/// user name, machine name, absolute path, voice id or credential.
/// </summary>
public sealed record SystemDiagnosticsReport
{
    public int SchemaVersion { get; init; } = 1;
    public DateTimeOffset GeneratedAtUtc { get; init; }
    public SystemDiagnosticOverallStatus OverallStatus { get; init; }
    public SystemDiagnosticEnvironment Environment { get; init; } = new();
    public SystemDiagnosticSummary Summary { get; init; } = new();
    public IReadOnlyList<SystemDiagnosticCheck> Checks { get; init; } = [];
    public IReadOnlyList<SystemDiagnosticDataFile> DataFiles { get; init; } = [];
    public IReadOnlyList<SystemDiagnosticCapability> Capabilities { get; init; } = [];
    public IReadOnlyList<string> Limitations { get; init; } = [];
    public IReadOnlyList<string> Recommendations { get; init; } = [];
}
