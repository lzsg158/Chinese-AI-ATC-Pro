namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Operator-controlled optional cloud backup settings. The backup destination is an
/// operator-selected local or synced folder; no cloud provider is contacted directly and
/// no sync or upload to a cloud service is claimed.
/// </summary>
public sealed record CloudBackupSettings
{
    public bool Enabled { get; init; }
    public string BackupDirectory { get; init; } = string.Empty;
    public int KeepPerFlight { get; init; } = 5;

    public const int MinimumKeepPerFlight = 1;
    public const int MaximumKeepPerFlight = 50;

    public IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        if (KeepPerFlight < MinimumKeepPerFlight || KeepPerFlight > MaximumKeepPerFlight)
            issues.Add($"每个航班的备份保留数量必须在 {MinimumKeepPerFlight} 至 {MaximumKeepPerFlight} 之间。");
        if (Enabled && string.IsNullOrWhiteSpace(BackupDirectory))
            issues.Add("启用云备份前必须指定备份目录。");
        return issues;
    }
}
