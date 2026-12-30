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

    /// <summary>Derived from <see cref="AppDataCatalog"/>; never hand-maintain a second list.</summary>
    public static readonly IReadOnlyList<string> KnownUserDataPaths =
        AppDataCatalog.Entries.Select(entry => entry.RelativePath).ToList();
}

/// <summary>What kind of per-user data one app-data entry holds.</summary>
public enum AppDataCategory
{
    /// <summary>Passwords, tokens, API keys, account stores and backup destinations.</summary>
    Credential,
    /// <summary>Per-session journals and markers that reveal the previous user's activity.</summary>
    Session,
    /// <summary>Call history and flight records.</summary>
    Record,
    /// <summary>Non-sensitive operator preferences.</summary>
    Preference,
    /// <summary>Diagnostics and installer environment reports (machine paths, detection state).</summary>
    Diagnostic,
    /// <summary>The session policy itself; must survive so internet-cafe mode stays enabled.</summary>
    Policy,
    /// <summary>Machine/scenery reference data, not personal data.</summary>
    Reference
}

/// <summary>
/// One known entry under the per-user application data directory
/// (%LOCALAPPDATA%\ChineseAiAtcPro). Relative paths use '/' separators.
/// </summary>
public sealed record AppDataEntry(
    string RelativePath,
    bool IsDirectory,
    AppDataCategory Category,
    bool RemoveInInternetCafe,
    bool RemoveOnUninstall,
    string Reason);

/// <summary>
/// Single source of truth for every known per-user data file/directory.
/// The uninstall retained-data list and the internet-cafe / restricted-mode
/// safe-exit cleanup lists are all derived from this catalog, so a new data
/// file only has to be registered here once. Anything not listed here is
/// never deleted by cleanup (fail-closed against deleting unknown files).
/// </summary>
public static class AppDataCatalog
{
    public static readonly IReadOnlyList<AppDataEntry> Entries =
    [
        // Credentials: the next user of a shared machine must never see these.
        new("account-remember.json", false, AppDataCategory.Credential, true, true,
            "DPAPI 记住的账号密码；网吧退出必须删除，否则下一用户会被自动登录恢复成上一用户。"),
        new("offline-accounts.json", false, AppDataCategory.Credential, true, true,
            "本机离线账号库（含密码校验数据）；网吧退出必须删除。"),
        new("simbrief-authorization.json", false, AppDataCategory.Credential, true, true,
            "SimBrief 授权凭据；网吧退出必须删除。"),
        new("simbrief-settings.json", false, AppDataCategory.Credential, true, true,
            "SimBrief 账号设置；网吧退出必须删除。"),
        new("doubao-stt-settings.json", false, AppDataCategory.Credential, true, true,
            "豆包语音识别设置（含 API Key）；网吧退出必须删除。"),
        new("doubao-tts-settings.json", false, AppDataCategory.Credential, true, true,
            "豆包语音合成设置（含 API Key）；网吧退出必须删除。"),
        new("cloud-backup-settings.json", false, AppDataCategory.Credential, true, true,
            "云备份设置（含备份目录）；网吧退出必须删除，防止备份副本继续写入上一用户目录。"),
        new("cloud-backup", true, AppDataCategory.Credential, true, true,
            "本地备份副本目录；网吧退出必须删除，副本不得残留给下一用户。"),
        new("bridge-connection.json", false, AppDataCategory.Credential, true, true,
            "Bridge 连接设置（本机路径/连接信息）；网吧退出必须删除。"),

        // Session artifacts and records: reveal the previous user's activity.
        new("processed-events.jsonl", false, AppDataCategory.Session, true, true,
            "已处理事件日志；网吧退出删除。"),
        new("flight-identities.jsonl", false, AppDataCategory.Session, true, true,
            "飞行身份日志；网吧退出删除。"),
        new("history", true, AppDataCategory.Record, true, true,
            "通话历史；网吧退出删除，受限模式（策略损坏）保留以免误删家庭用户记录。"),
        new("flights", true, AppDataCategory.Record, true, true,
            "航程记录；网吧退出删除，受限模式（策略损坏）保留以免误删家庭用户记录。"),
        new("active-session.json", false, AppDataCategory.Session, false, true,
            "会话标记由安全退出机制按归属校验单独删除，不进批量清理清单。"),

        // Diagnostics reveal machine paths and detection state.
        new("diagnostics", true, AppDataCategory.Diagnostic, true, true,
            "诊断报告目录（含本机路径）；网吧退出删除。"),
        new("installer/environment-report.json", false, AppDataCategory.Diagnostic, true, true,
            "安装器环境检测报告（含本机路径）；网吧退出删除。"),

        // Retained in internet-cafe mode, with reasons.
        new("session-policy.json", false, AppDataCategory.Policy, false, true,
            "保留：网吧模式开关本身，删掉会让下一会话误判为家庭模式。"),
        new("msfs-airport-mapping.json", false, AppDataCategory.Reference, false, true,
            "保留：机场映射是本机地景/设施参考数据而非个人凭据，删除需重新扫描；不含账号信息。"),
        new("audio-settings.json", false, AppDataCategory.Preference, false, true,
            "保留：非敏感音频偏好。"),
        new("aircraft-profiles.json", false, AppDataCategory.Preference, false, true,
            "保留：非敏感机型偏好。"),
        new("checklist-aircraft-links.json", false, AppDataCategory.Preference, false, true,
            "保留：非敏感检查单关联偏好。"),
        new("crew-event-settings.json", false, AppDataCategory.Preference, false, true,
            "保留：非敏感机组事件记录偏好。"),
        new("radio-panel-shortcuts.json", false, AppDataCategory.Preference, false, true,
            "保留：非敏感无线电面板快捷键偏好。"),
        new("readback-trigger.json", false, AppDataCategory.Preference, false, true,
            "保留：非敏感复诵触发偏好。"),
        new("settings", true, AppDataCategory.Preference, true, true,
            "旧版设置目录，当前代码不再写入、内容未知；网吧退出按 fail-closed 删除。")
    ];

    /// <summary>Entries removed on internet-cafe safe exit / abnormal-exit recovery.</summary>
    public static IReadOnlyList<AppDataEntry> InternetCafeCleanupEntries =>
        Entries.Where(entry => entry.RemoveInInternetCafe).ToList();

    /// <summary>
    /// Entries removed in restricted mode (policy file unreadable): credential
    /// class only. History/flight records are kept so a corrupted policy on a
    /// home machine does not destroy the owner's records.
    /// </summary>
    public static IReadOnlyList<AppDataEntry> RestrictedCleanupEntries =>
        Entries.Where(entry => entry.Category == AppDataCategory.Credential).ToList();

    /// <summary>Entries removed when the user explicitly chooses to delete user data on uninstall.</summary>
    public static IReadOnlyList<AppDataEntry> UninstallRemovalEntries =>
        Entries.Where(entry => entry.RemoveOnUninstall).ToList();
}
