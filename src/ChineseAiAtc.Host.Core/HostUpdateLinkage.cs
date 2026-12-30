using System.IO;
using System.Net.Http;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public enum HostUpdateStatus
{
    NotConfigured,
    UpToDate,
    UpdateAvailable,
    Rejected,
    Failed
}

public sealed record HostUpdateCheckResult(
    HostUpdateStatus Status,
    string Message,
    string? TargetVersion = null,
    string? InstallerUrl = null,
    string? Sha256 = null);

public sealed record HostEnvironmentReportSummary(
    bool Found,
    bool Msfs2024Detected,
    bool WindowsDesktop8Found,
    string Message);

/// <summary>
/// PC-17 auto-linkage: startup update check and installer environment-report
/// consumption. No feed configured means no network access at all. A feed is
/// trusted only over HTTPS with matching product/schema, a strictly newer
/// version, the single setup executable name and a valid SHA-256; anything
/// else is rejected fail-closed. This never downloads or installs by itself:
/// installing still requires the user to run the verified setup program, and
/// real Windows install/update/uninstall remain PC verification.
/// </summary>
public sealed class HostUpdateLinkage
{
    public const string FeedUrlEnvironmentVariable = "CHINESE_AI_ATC_UPDATE_FEED_URL";
    private const int MaximumFeedBytes = 64 * 1024;

    private readonly string _currentVersion;
    private readonly string? _feedUrl;
    private readonly Func<string, CancellationToken, Task<string>> _fetch;

    public HostUpdateLinkage(
        string currentVersion,
        string? feedUrl,
        Func<string, CancellationToken, Task<string>>? fetch = null)
    {
        _currentVersion = currentVersion ?? string.Empty;
        _feedUrl = string.IsNullOrWhiteSpace(feedUrl) ? null : feedUrl.Trim();
        _fetch = fetch ?? FetchHttpsAsync;
    }

    public static HostUpdateLinkage FromEnvironment(string currentVersion) =>
        new(currentVersion, Environment.GetEnvironmentVariable(FeedUrlEnvironmentVariable));

    public async Task<HostUpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default)
    {
        if (_feedUrl is null)
            return new(HostUpdateStatus.NotConfigured,
                "未配置更新源，不联网检查更新；配置后启动时自动检查。");
        if (!Uri.TryCreate(_feedUrl, UriKind.Absolute, out var feed) ||
            feed.Scheme != Uri.UriSchemeHttps)
            return new(HostUpdateStatus.Rejected, "更新源不是 HTTPS 地址，已拒绝检查。");

        string json;
        try
        {
            json = await _fetch(_feedUrl, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                                       or InvalidOperationException or IOException)
        {
            return new(HostUpdateStatus.Failed, $"更新检查失败：{ex.Message}；当前版本继续可用。");
        }
        return EvaluateFeed(json);
    }

    public HostUpdateCheckResult EvaluateFeed(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > MaximumFeedBytes)
            return new(HostUpdateStatus.Rejected, "更新清单为空或过大，已拒绝。");
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("schemaVersion", out var schema) ||
                schema.ValueKind != JsonValueKind.Number || schema.GetInt32() != 1 ||
                Text(root, "productId") != InstallationConstants.ProductId)
                return new(HostUpdateStatus.Rejected, "更新清单格式或产品标识不受支持，已拒绝。");

            var version = Text(root, "version") ?? string.Empty;
            var url = Text(root, "url") ?? string.Empty;
            var sha256 = (Text(root, "sha256") ?? string.Empty).Trim().ToLowerInvariant();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var installer) ||
                installer.Scheme != Uri.UriSchemeHttps ||
                !installer.AbsolutePath.EndsWith(
                    "/" + InstallationConstants.SetupExecutableName, StringComparison.Ordinal))
                return new(HostUpdateStatus.Rejected,
                    "更新清单未指向 HTTPS 的唯一安装程序，已拒绝。");
            if (sha256.Length != 64 || sha256.Any(ch => !Uri.IsHexDigit(ch)))
                return new(HostUpdateStatus.Rejected,
                    "更新清单缺少有效 SHA-256，已拒绝自动更新提示。");

            var issues = InstallationPlanService.ValidateUpdate(_currentVersion, version);
            if (issues.Count > 0)
            {
                return Version.TryParse(version, out var target) &&
                       Version.TryParse(_currentVersion, out var current) && target <= current
                    ? new(HostUpdateStatus.UpToDate, $"已是最新版本（{_currentVersion}）。")
                    : new(HostUpdateStatus.Rejected,
                        $"更新清单版本无效：{string.Join("；", issues)}");
            }
            return new(HostUpdateStatus.UpdateAvailable,
                $"发现新版本 {version}（当前 {_currentVersion}）；下载安装前须核对 SHA-256，软件不会静默安装。",
                version, url, sha256);
        }
        catch (JsonException)
        {
            return new(HostUpdateStatus.Rejected, "更新清单不是有效 JSON，已拒绝。");
        }
    }

    /// <summary>Reads the installer detect-environment report if present; absence is stated, never guessed.</summary>
    public static HostEnvironmentReportSummary ReadEnvironmentReport(string? reportPath)
    {
        if (string.IsNullOrWhiteSpace(reportPath) || !File.Exists(reportPath))
            return new(false, false, false,
                "未找到安装环境检测报告；MSFS 2024 与运行时状态未知，不猜测。");
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(reportPath));
            var root = document.RootElement;
            var msfs = root.TryGetProperty("msfs2024", out var m) &&
                       m.ValueKind == JsonValueKind.Object &&
                       m.TryGetProperty("detected", out var d) && d.ValueKind == JsonValueKind.True;
            var runtime = root.TryGetProperty("dotnet", out var n) &&
                          n.ValueKind == JsonValueKind.Object &&
                          n.TryGetProperty("windowsDesktop8Found", out var w) &&
                          w.ValueKind == JsonValueKind.True;
            return new(true, msfs, runtime,
                $"安装环境检测：MSFS 2024 {(msfs ? "已探测到" : "未探测到")}，" +
                $".NET 8 桌面运行时 {(runtime ? "已探测到" : "未探测到")}（仅探测，不代表已启动验证）。");
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new(false, false, false, $"安装环境检测报告不可读：{ex.Message}");
        }
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static async Task<string> FetchHttpsAsync(string url, CancellationToken ct)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        using var response = await client.GetAsync(url, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        if (bytes.Length > MaximumFeedBytes)
            throw new InvalidOperationException("更新清单过大。");
        return System.Text.Encoding.UTF8.GetString(bytes);
    }
}
