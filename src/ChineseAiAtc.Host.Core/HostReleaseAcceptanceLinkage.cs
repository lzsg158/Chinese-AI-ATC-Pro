using System.Globalization;
using System.Text.Json;

namespace ChineseAiAtc.Host.Core;

/// <summary>Release-acceptance environment (R16.13 / LIVE-05 matrix rows).</summary>
public enum HostReleaseEnvironment
{
    Home,
    InternetCafe
}

/// <summary>Release-acceptance flows (R16.13 / LIVE-05 matrix columns).</summary>
public enum HostReleaseFlow
{
    EnvironmentDetection,
    InstallUpdate,
    ConfigurationPersistence,
    SafeExitCleanup,
    Uninstall,
    AccountLogin,
    OfflineLocalAtcContinuity
}

/// <summary>
/// Matrix cell state. <see cref="Observed"/> means an automatic signal was
/// seen on this machine; it is never evidence of a passed manual acceptance.
/// Only strictly validated evidence registration can set Passed/Failed.
/// </summary>
public enum HostReleaseCellStatus
{
    NotTested,
    Observed,
    Passed,
    Failed
}

/// <summary>
/// What the current session policy allows. Local basic ATC is never gated.
/// </summary>
public sealed record HostReleaseGate(
    bool AllowAutoLogin,
    bool AllowRememberLogin,
    bool AllowAutoBackup,
    bool LocalAtcAlwaysAllowed,
    string Message);

/// <summary>Outcome of one evidence-registration attempt.</summary>
public sealed record HostReleaseEvidenceResult(
    bool Accepted,
    IReadOnlyList<string> Issues);

/// <summary>
/// PC-18 / R16.13 offline linkage: session-policy gating plus the
/// home/internet-cafe release-acceptance matrix (2 environments x 7 flows).
///
/// Fail-closed boundaries: internet-cafe and restricted (corrupt policy)
/// sessions allow no auto-login, no remembered login and no auto-backup, so
/// the next user of a shared machine is never restored into the previous
/// user's account and no backup copy is left behind; unknown policy values
/// are treated as restricted. Automatic signals (environment report, update
/// check, cloud continuity) only mark cells Observed, never Passed. A cell
/// becomes Passed/Failed only through strictly validated evidence JSON
/// (commit, version, SHA-256, timestamp, known cell); LIVE-05 is Passed
/// only when all 14 cells passed, otherwise "Incomplete n/14". Exports are
/// sanitized: no usernames, no full paths, no free-text notes are stored.
/// </summary>
public sealed class HostReleaseAcceptanceLinkage
{
    public const int EvidenceSchemaVersion = 1;
    public const int TotalCells = 14;

    private readonly Dictionary<(HostReleaseEnvironment, HostReleaseFlow), HostReleaseCellStatus> _cells = new();
    private readonly Func<DateTimeOffset> _utcNow;

    public HostReleaseAcceptanceLinkage(HostSessionPolicy policy, Func<DateTimeOffset>? utcNow = null)
    {
        Policy = Normalize(policy);
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        foreach (var environment in Enum.GetValues<HostReleaseEnvironment>())
            foreach (var flow in Enum.GetValues<HostReleaseFlow>())
                _cells[(environment, flow)] = HostReleaseCellStatus.NotTested;
    }

    public HostSessionPolicy Policy { get; private set; }

    public HostReleaseGate Gate => GateFor(Policy);

    public int PassedCount => _cells.Values.Count(status => status == HostReleaseCellStatus.Passed);

    public int ObservedCount => _cells.Values.Count(status => status == HostReleaseCellStatus.Observed);

    /// <summary>"Passed" only at 14/14; otherwise honest "Incomplete n/14".</summary>
    public string Live05Status =>
        PassedCount == TotalCells ? "Passed" : $"Incomplete {PassedCount}/{TotalCells}";

    /// <summary>Pure gating function; unknown policy values are restricted.</summary>
    public static HostReleaseGate GateFor(HostSessionPolicy policy) => Normalize(policy) switch
    {
        HostSessionPolicy.Home => new HostReleaseGate(
            AllowAutoLogin: true, AllowRememberLogin: true, AllowAutoBackup: true,
            LocalAtcAlwaysAllowed: true,
            "家庭模式：允许自动恢复记住的登录、记住登录与自动备份；本地基础管制始终可用。"),
        HostSessionPolicy.InternetCafe => new HostReleaseGate(
            AllowAutoLogin: false, AllowRememberLogin: false, AllowAutoBackup: false,
            LocalAtcAlwaysAllowed: true,
            "网吧模式：禁止自动登录、记住登录与自动备份，退出清理凭据；本地基础管制始终可用。"),
        _ => new HostReleaseGate(
            AllowAutoLogin: false, AllowRememberLogin: false, AllowAutoBackup: false,
            LocalAtcAlwaysAllowed: true,
            "受限模式（会话策略损坏或安全退出不可用）：禁止自动登录、记住登录与自动备份，退出清理凭据类文件；本地基础管制始终可用。")
    };

    /// <summary>Updates the session policy (operator toggled internet-cafe mode).</summary>
    public void SetPolicy(HostSessionPolicy policy) => Policy = Normalize(policy);

    public HostReleaseCellStatus CellStatus(HostReleaseEnvironment environment, HostReleaseFlow flow) =>
        _cells.TryGetValue((environment, flow), out var status)
            ? status
            : HostReleaseCellStatus.NotTested;

    /// <summary>
    /// Records an automatic signal for one cell. Only ever moves
    /// NotTested -&gt; Observed; never sets Passed and never downgrades a
    /// Passed/Failed cell. Illegal enum values are refused.
    /// </summary>
    public bool Observe(HostReleaseEnvironment environment, HostReleaseFlow flow)
    {
        if (!Enum.IsDefined(environment) || !Enum.IsDefined(flow))
            return false;
        if (_cells[(environment, flow)] == HostReleaseCellStatus.NotTested)
            _cells[(environment, flow)] = HostReleaseCellStatus.Observed;
        return true;
    }

    /// <summary>Environment-report signal: a found report observes EnvironmentDetection only.</summary>
    public void ObserveEnvironmentReport(HostEnvironmentReportSummary? summary)
    {
        if (summary is { Found: true } && CurrentEnvironment is { } environment)
            Observe(environment, HostReleaseFlow.EnvironmentDetection);
    }

    /// <summary>
    /// Update-check signal: a completed check (up-to-date or update
    /// available) observes InstallUpdate; not-configured/rejected/failed
    /// observe nothing.
    /// </summary>
    public void ObserveUpdateCheck(HostUpdateCheckResult? result)
    {
        if (result is { Status: HostUpdateStatus.UpToDate or HostUpdateStatus.UpdateAvailable }
            && CurrentEnvironment is { } environment)
            Observe(environment, HostReleaseFlow.InstallUpdate);
    }

    /// <summary>
    /// Continuity signal: local basic ATC available while cloud features are
    /// degraded/unavailable observes OfflineLocalAtcContinuity only.
    /// </summary>
    public void ObserveContinuity(HostAccountCloudLinkage? linkage)
    {
        if (linkage is not null && linkage.Continuity.Snapshot().LocalBasicAtcAvailable
            && CurrentEnvironment is { } environment)
            Observe(environment, HostReleaseFlow.OfflineLocalAtcContinuity);
    }

    /// <summary>
    /// Registers manual acceptance evidence for one cell from JSON:
    /// {schemaVersion, commit, version, environment, flow, result,
    /// evidenceSha256, observedAtUtc}. Strictly validated; unknown or
    /// duplicate fields, illegal cell/result, malformed commit/version/hash
    /// and future timestamps are all rejected and change nothing.
    /// </summary>
    public HostReleaseEvidenceResult RegisterEvidence(string? json)
    {
        var issues = new List<string>();
        if (string.IsNullOrWhiteSpace(json) || json.Length > 8192)
            return new HostReleaseEvidenceResult(false, ["验收证据为空或过大，已拒绝。"]);

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 4
            });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new HostReleaseEvidenceResult(false, ["验收证据根节点必须为对象。"]);

            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in root.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    issues.Add($"验收证据包含重复字段：{property.Name}");
                else if (property.Name is not ("schemaVersion" or "commit" or "version"
                             or "environment" or "flow" or "result"
                             or "evidenceSha256" or "observedAtUtc"))
                    issues.Add($"验收证据包含未知字段：{property.Name}");
            }

            if (!root.TryGetProperty("schemaVersion", out var schema)
                || schema.ValueKind != JsonValueKind.Number
                || !schema.TryGetInt32(out var schemaVersion)
                || schemaVersion != EvidenceSchemaVersion)
                issues.Add("验收证据版本不受支持。");

            var commit = Text(root, "commit") ?? string.Empty;
            if (commit.Length is < 7 or > 40 || commit.Any(ch => !Uri.IsHexDigit(ch)))
                issues.Add("验收证据 commit 必须是 7–40 位十六进制。");

            var version = Text(root, "version") ?? string.Empty;
            if (!Version.TryParse(version, out _))
                issues.Add("验收证据 version 不是有效版本号。");

            var environment = ParseEnvironment(Text(root, "environment"));
            if (environment is null)
                issues.Add("验收证据 environment 必须是 home 或 internetCafe。");

            var flow = ParseFlow(Text(root, "flow"));
            if (flow is null)
                issues.Add("验收证据 flow 不是已知验收流程。");

            var result = Text(root, "result");
            if (result is not ("passed" or "failed"))
                issues.Add("验收证据 result 必须是 passed 或 failed。");

            var sha256 = (Text(root, "evidenceSha256") ?? string.Empty).Trim();
            if (sha256.Length != 64 || sha256.Any(ch => !Uri.IsHexDigit(ch)))
                issues.Add("验收证据 evidenceSha256 必须是 64 位十六进制。");

            var observedText = Text(root, "observedAtUtc") ?? string.Empty;
            if (!DateTimeOffset.TryParse(observedText, CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out var observedAt))
                issues.Add("验收证据 observedAtUtc 不是有效时间。");
            else if (observedAt > _utcNow().AddDays(1))
                issues.Add("验收证据 observedAtUtc 在未来，已拒绝。");

            if (issues.Count > 0)
                return new HostReleaseEvidenceResult(false, issues);

            _cells[(environment!.Value, flow!.Value)] = result == "passed"
                ? HostReleaseCellStatus.Passed
                : HostReleaseCellStatus.Failed;
            return new HostReleaseEvidenceResult(true, []);
        }
        catch (JsonException)
        {
            return new HostReleaseEvidenceResult(false, ["验收证据不是有效 JSON，已拒绝。"]);
        }
    }

    /// <summary>
    /// Sanitized matrix export: cell states and counts only. No usernames,
    /// no full paths and no free-text notes are ever stored or exported.
    /// </summary>
    public string ExportJson()
    {
        var cells = _cells
            .OrderBy(pair => pair.Key.Item1).ThenBy(pair => pair.Key.Item2)
            .Select(pair => new
            {
                environment = EnvironmentName(pair.Key.Item1),
                flow = FlowName(pair.Key.Item2),
                status = pair.Value.ToString()
            })
            .ToList();
        return JsonSerializer.Serialize(new
        {
            schemaVersion = EvidenceSchemaVersion,
            live05 = Live05Status,
            passed = PassedCount,
            observed = ObservedCount,
            total = TotalCells,
            cells
        });
    }

    /// <summary>One-line honest status for the startup log.</summary>
    public string DescribeStatus() =>
        $"发布验收矩阵（家庭/网吧×7流程）：LIVE-05 {Live05Status}，"
        + $"自动信号已观测 {ObservedCount} 格（观测不等于验收通过）；{Gate.Message}";

    /// <summary>Matrix row for the current session; restricted observes nothing.</summary>
    private HostReleaseEnvironment? CurrentEnvironment => Policy switch
    {
        HostSessionPolicy.Home => HostReleaseEnvironment.Home,
        HostSessionPolicy.InternetCafe => HostReleaseEnvironment.InternetCafe,
        _ => null
    };

    private static HostSessionPolicy Normalize(HostSessionPolicy policy) =>
        policy is HostSessionPolicy.Home or HostSessionPolicy.InternetCafe
            ? policy
            : HostSessionPolicy.Invalid;

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static HostReleaseEnvironment? ParseEnvironment(string? name) => name switch
    {
        "home" => HostReleaseEnvironment.Home,
        "internetCafe" => HostReleaseEnvironment.InternetCafe,
        _ => null
    };

    private static HostReleaseFlow? ParseFlow(string? name) => name switch
    {
        "environmentDetection" => HostReleaseFlow.EnvironmentDetection,
        "installUpdate" => HostReleaseFlow.InstallUpdate,
        "configurationPersistence" => HostReleaseFlow.ConfigurationPersistence,
        "safeExitCleanup" => HostReleaseFlow.SafeExitCleanup,
        "uninstall" => HostReleaseFlow.Uninstall,
        "accountLogin" => HostReleaseFlow.AccountLogin,
        "offlineLocalAtcContinuity" => HostReleaseFlow.OfflineLocalAtcContinuity,
        _ => null
    };

    private static string EnvironmentName(HostReleaseEnvironment environment) => environment switch
    {
        HostReleaseEnvironment.Home => "home",
        _ => "internetCafe"
    };

    private static string FlowName(HostReleaseFlow flow) => flow switch
    {
        HostReleaseFlow.EnvironmentDetection => "environmentDetection",
        HostReleaseFlow.InstallUpdate => "installUpdate",
        HostReleaseFlow.ConfigurationPersistence => "configurationPersistence",
        HostReleaseFlow.SafeExitCleanup => "safeExitCleanup",
        HostReleaseFlow.Uninstall => "uninstall",
        HostReleaseFlow.AccountLogin => "accountLogin",
        _ => "offlineLocalAtcContinuity"
    };
}
