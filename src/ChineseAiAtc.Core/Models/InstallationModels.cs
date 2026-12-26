namespace ChineseAiAtc.Core.Models;

/// <summary>One file listed by the single Chinese-AI-ATC-Pro-Setup.exe package manifest.</summary>
public sealed record SetupFileEntry(string RelativePath, long Length, string Sha256);

/// <summary>
/// Immutable manifest used by the installer/updater. It only describes files and
/// versions; the actual Windows installer and MSFS detection are verified on a PC.
/// </summary>
public sealed record SetupManifest(
    int SchemaVersion,
    string ProductId,
    string Version,
    string SetupExecutableName,
    IReadOnlyList<SetupFileEntry> Files);

public enum InstallOperationKind
{
    Write,
    Skip
}

public sealed record InstallFileOperation(
    string RelativePath,
    InstallOperationKind Kind,
    string Sha256,
    string Reason);

public sealed record InstallPlan(
    bool IsValid,
    IReadOnlyList<InstallFileOperation> Operations,
    IReadOnlyList<string> Issues);

public sealed record UninstallPlan(
    bool IsValid,
    IReadOnlyList<string> FilesToRemove,
    IReadOnlyList<string> UserDataRetained,
    IReadOnlyList<string> Issues);

public static class InstallationConstants
{
    public const string ProductId = "ChineseAiAtcPro";
    public const string SetupExecutableName = "Chinese-AI-ATC-Pro-Setup.exe";

    public static readonly IReadOnlyList<string> KnownUserDataPaths =
    [
        "settings",
        "history",
        "flights",
        "simbrief-settings.json",
        "simbrief-authorization.json",
        "doubao-stt-settings.json",
        "doubao-tts-settings.json"
    ];
}
