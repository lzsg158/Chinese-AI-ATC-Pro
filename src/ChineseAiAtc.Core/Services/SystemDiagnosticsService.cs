using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// One-click offline system diagnostics (R16.11 / MOD-31). Implementations
/// inspect local installation, data files and settings only; they must not
/// connect to MSFS, read telemetry, touch a real COM radio, play audio or
/// call speech services, and must not mark computer verification as passed.
/// </summary>
public interface IDiagnosticsService
{
    SystemDiagnosticsReport Run(SystemDiagnosticsOptions options);
}

/// <summary>
/// Default offline diagnostics service. Every check is isolated: a missing,
/// malformed or semantically damaged file fails only its own check and never
/// prevents the rest of the report from being produced.
/// </summary>
public sealed class SystemDiagnosticsService : IDiagnosticsService
{
    public const string AirportCatalogFileName = "airport-catalog.json";
    public const string FrequencyPlanFileName = "frequency-plan.json";
    public const string AirportMappingFileName = "msfs-airport-mapping.json";
    public const string BridgeFileName = "ChineseAiAtcBridge.exe";

    private const long MaxDataFileBytes = 16 * 1024 * 1024;
    private const long MaxAudioSettingsBytes = 256 * 1024;
    private const long MaxBridgeHashBytes = 64 * 1024 * 1024;
    private const int MaxIssuesPerFile = 20;

    public SystemDiagnosticsReport Run(SystemDiagnosticsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.DataDirectory))
            throw new ArgumentException("诊断数据目录不能为空。", nameof(options));

        var checks = new List<SystemDiagnosticCheck>();
        var dataFiles = new List<SystemDiagnosticDataFile>();

        checks.Add(RunRuntimeCheck(options));
        checks.Add(RunVersionCheck(options));
        checks.Add(RunDirectoryCheck(
            "installation.data-directory", "installation", "本地数据目录",
            options.DataDirectory, options,
            "恢复随程序发布的数据目录，或重新安装程序。"));

        var catalog = CheckAirportCatalog(options, checks, dataFiles);
        CheckFrequencyPlan(options, checks, dataFiles);
        CheckAirportMapping(options, catalog, checks, dataFiles);
        checks.Add(RunAudioSettingsCheck(options));
        checks.Add(RunBridgeCheck(options));
        checks.Add(RunStorageCheck(options));
        checks.AddRange(NotTestedChecks());

        var summary = new SystemDiagnosticSummary
        {
            PassedCount = checks.Count(c => c.Status == SystemDiagnosticCheckStatus.Passed),
            WarningCount = checks.Count(c => c.Status == SystemDiagnosticCheckStatus.Warning),
            FailedCount = checks.Count(c => c.Status == SystemDiagnosticCheckStatus.Failed),
            NotTestedCount = checks.Count(c => c.Status == SystemDiagnosticCheckStatus.NotTested),
            NoPermissionCount = checks.Count(c => c.Status == SystemDiagnosticCheckStatus.NoPermission)
        };
        var overall = summary.FailedCount > 0 || summary.NoPermissionCount > 0
            ? SystemDiagnosticOverallStatus.Failed
            : summary.WarningCount > 0
                ? SystemDiagnosticOverallStatus.Warning
                : summary.NotTestedCount > 0
                    ? SystemDiagnosticOverallStatus.PassedWithNotTested
                    : SystemDiagnosticOverallStatus.Passed;

        return new SystemDiagnosticsReport
        {
            SchemaVersion = 1,
            GeneratedAtUtc = DateTimeOffset.UtcNow,
            OverallStatus = overall,
            Environment = BuildEnvironment(options),
            Summary = summary,
            Checks = checks,
            DataFiles = dataFiles,
            Capabilities = BuildCapabilities(checks),
            Limitations =
            [
                "本报告为离线本地检查：未连接 MSFS 2024，未读取遥测，未识别当前机模。",
                "未访问、读取或调谐真实 COM1/COM2；不得据此认定电台可用。",
                "未枚举或播放音频设备，未调用 STT/TTS，未验证账号、音色授权或额度。",
                "数据目录与本地存储只做存在和读取探测，未做写入探测。",
                "本报告不改变任何电脑验证（PC）任务的状态。"
            ],
            Recommendations = checks
                .Where(c => c.Status is not SystemDiagnosticCheckStatus.Passed
                    && !string.IsNullOrWhiteSpace(c.Recommendation))
                .Select(c => c.Recommendation!)
                .Distinct(StringComparer.Ordinal)
                .ToList()
        };
    }

    private static SystemDiagnosticEnvironment BuildEnvironment(SystemDiagnosticsOptions options)
    {
        var entry = Assembly.GetEntryAssembly();
        var core = typeof(SystemDiagnosticsService).Assembly;
        return new SystemDiagnosticEnvironment
        {
            ApplicationName = string.IsNullOrWhiteSpace(options.ApplicationName)
                ? "Chinese AI ATC Pro"
                : options.ApplicationName.Trim(),
            ApplicationVersion = FirstNonEmpty(
                options.ApplicationVersion,
                entry?.GetName().Version?.ToString(),
                "unknown"),
            CoreAssemblyVersion = FirstNonEmpty(
                core.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
                core.GetName().Version?.ToString(),
                "unknown"),
            OperatingSystem = RuntimeInformation.OSDescription,
            OperatingSystemArchitecture = RuntimeInformation.OSArchitecture.ToString(),
            ProcessArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
            Is64BitProcess = Environment.Is64BitProcess,
            FrameworkDescription = RuntimeInformation.FrameworkDescription,
            RuntimeVersion = Environment.Version.ToString(),
            LogicalProcessorCount = Environment.ProcessorCount
        };
    }

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? "unknown";

    private static SystemDiagnosticCheck RunRuntimeCheck(SystemDiagnosticsOptions options)
    {
        var isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
        var isX64 = RuntimeInformation.ProcessArchitecture == Architecture.X64;
        var isNet8 = Environment.Version.Major == 8;
        var matches = isWindows && isX64 && isNet8;
        return new SystemDiagnosticCheck
        {
            Id = "runtime.environment",
            Category = "runtime",
            Name = "运行环境",
            Status = matches
                ? SystemDiagnosticCheckStatus.Passed
                : SystemDiagnosticCheckStatus.Warning,
            Summary = matches
                ? "运行环境与 Windows x64 / .NET 8 目标一致。"
                : "离线诊断可运行，但运行环境与 Windows x64 / .NET 8 目标不完全一致。",
            Recommendation = matches ? null : "在 Windows x64 与 .NET 8 环境复核 Host 行为。",
            Details = new Dictionary<string, string>
            {
                ["operatingSystem"] = RuntimeInformation.OSDescription,
                ["processArchitecture"] = RuntimeInformation.ProcessArchitecture.ToString(),
                ["framework"] = RuntimeInformation.FrameworkDescription
            }
        };
    }

    private static SystemDiagnosticCheck RunVersionCheck(SystemDiagnosticsOptions options)
    {
        var environment = BuildEnvironment(options);
        return new SystemDiagnosticCheck
        {
            Id = "installation.version",
            Category = "installation",
            Name = "程序版本",
            Status = SystemDiagnosticCheckStatus.Passed,
            Summary = $"已记录程序版本 {environment.ApplicationVersion}。",
            Details = new Dictionary<string, string>
            {
                ["application"] = environment.ApplicationName,
                ["applicationVersion"] = environment.ApplicationVersion,
                ["coreAssemblyVersion"] = environment.CoreAssemblyVersion
            }
        };
    }

    private static SystemDiagnosticCheck RunDirectoryCheck(
        string id, string category, string name, string path,
        SystemDiagnosticsOptions options, string recommendation)
    {
        try
        {
            if (!Directory.Exists(path))
            {
                return Check(id, category, name, SystemDiagnosticCheckStatus.Failed,
                    "目录不存在。", "本地目录缺失。", recommendation);
            }

            // Read probe only: enumerate at most one entry, never write.
            using var enumerator = Directory.EnumerateFileSystemEntries(path).GetEnumerator();
            _ = enumerator.MoveNext();
            return Check(id, category, name, SystemDiagnosticCheckStatus.Passed,
                "本地数据目录存在且可读取；本次未做写入探测。");
        }
        catch (UnauthorizedAccessException error)
        {
            return Check(id, category, name, SystemDiagnosticCheckStatus.NoPermission,
                "目录存在但当前用户无读取权限。", Sanitize(error.Message, options),
                "检查目录权限后重试诊断。");
        }
        catch (Exception error) when (IsProbeError(error))
        {
            return Check(id, category, name, SystemDiagnosticCheckStatus.Failed,
                "目录读取探测失败。", Sanitize(error.Message, options), recommendation);
        }
    }

    private sealed record FileProbe(
        bool Exists, long? SizeBytes, string? Sha256,
        DateTimeOffset? LastModifiedUtc, string? Text, string? Error);

    private static FileProbe ProbeFile(string path, long maxBytes, bool readText)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
                return new FileProbe(false, null, null, null, null, null);
            if (info.Length > maxBytes)
            {
                return new FileProbe(true, info.Length, null,
                    info.LastWriteTimeUtc, null,
                    $"文件超过 {maxBytes / 1024} KiB 上限，未读取内容。");
            }

            var bytes = File.ReadAllBytes(path);
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            return new FileProbe(true, bytes.LongLength, hash, info.LastWriteTimeUtc,
                readText ? Encoding.UTF8.GetString(bytes) : null, null);
        }
        catch (Exception error) when (IsProbeError(error))
        {
            return new FileProbe(false, null, null, null, null, error.Message);
        }
    }

    private static bool IsProbeError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException
            or InvalidDataException or NotSupportedException or ArgumentException
            or NullReferenceException or InvalidOperationException
            or System.Security.SecurityException;

    private AirportCatalog? CheckAirportCatalog(
        SystemDiagnosticsOptions options,
        List<SystemDiagnosticCheck> checks,
        List<SystemDiagnosticDataFile> dataFiles)
    {
        var path = Path.Combine(options.DataDirectory, AirportCatalogFileName);
        var probe = ProbeFile(path, MaxDataFileBytes, readText: true);
        var file = BaseFile($"data/{AirportCatalogFileName}", probe);
        try
        {
            if (!probe.Exists || probe.Text is null)
                throw new InvalidDataException(probe.Error ?? "机场目录文件不存在。");

            var catalog = AirportCatalogJson.Deserialize(probe.Text);
            var validation = new AirportCatalogValidator().Validate(catalog);
            var status = validation.ErrorCount > 0
                ? SystemDiagnosticCheckStatus.Failed
                : validation.WarningCount > 0
                    ? SystemDiagnosticCheckStatus.Warning
                    : SystemDiagnosticCheckStatus.Passed;
            file = file with
            {
                SchemaVersion = catalog.SchemaVersion,
                DataId = catalog.CatalogId,
                DataVersion = catalog.CatalogVersion,
                RecordCount = catalog.AirportRecords?.Count,
                ValidationStatus = status,
                ErrorCount = validation.ErrorCount,
                WarningCount = validation.WarningCount,
                Issues = validation.Issues.Take(MaxIssuesPerFile).Select(issue =>
                    new SystemDiagnosticIssue
                    {
                        Code = issue.Code,
                        Severity = issue.Severity.ToString(),
                        Path = issue.Path,
                        Message = Sanitize(issue.Message, options)
                    }).ToList()
            };
            dataFiles.Add(file);
            checks.Add(Check("data.airport-catalog", "data", "机场目录", status,
                $"机场目录 {catalog.CatalogVersion} 可读取，{catalog.AirportRecords?.Count ?? 0} 条记录，" +
                $"校验 {validation.ErrorCount} 错误/{validation.WarningCount} 警告。",
                status == SystemDiagnosticCheckStatus.Failed ? "机场目录校验存在错误。" : null,
                status == SystemDiagnosticCheckStatus.Passed
                    ? null
                    : "按校验问题修复或更新机场目录数据。"));
            return validation.ErrorCount == 0 ? catalog : null;
        }
        catch (Exception error) when (IsProbeError(error))
        {
            dataFiles.Add(file with
            {
                ValidationStatus = SystemDiagnosticCheckStatus.Failed,
                ErrorCount = 1
            });
            checks.Add(Check("data.airport-catalog", "data", "机场目录",
                SystemDiagnosticCheckStatus.Failed,
                "机场目录无法读取或校验。", Sanitize(error.Message, options),
                "恢复随程序发布的机场目录文件后重试。"));
            return null;
        }
    }

    private void CheckFrequencyPlan(
        SystemDiagnosticsOptions options,
        List<SystemDiagnosticCheck> checks,
        List<SystemDiagnosticDataFile> dataFiles)
    {
        var path = Path.Combine(options.DataDirectory, FrequencyPlanFileName);
        var probe = ProbeFile(path, MaxDataFileBytes, readText: true);
        var file = BaseFile($"data/{FrequencyPlanFileName}", probe);
        try
        {
            if (!probe.Exists || probe.Text is null)
                throw new InvalidDataException(probe.Error ?? "频率计划文件不存在。");

            var plan = FrequencyPlanJson.Deserialize(probe.Text);
            var report = new FrequencyPlanCoverageReportBuilder().Build(plan);
            var status = report.ValidationErrorCount > 0
                ? SystemDiagnosticCheckStatus.Failed
                : report.ValidationWarningCount > 0 || !report.IsComplete
                    ? SystemDiagnosticCheckStatus.Warning
                    : SystemDiagnosticCheckStatus.Passed;
            file = file with
            {
                SchemaVersion = plan.SchemaVersion,
                DataId = plan.PlanId,
                DataVersion = plan.PlanVersion,
                RecordCount = plan.Airports?.Count,
                ValidationStatus = status,
                ErrorCount = report.ValidationErrorCount,
                WarningCount = report.ValidationWarningCount,
                Issues = report.ValidationIssues.Take(MaxIssuesPerFile).Select(issue =>
                    new SystemDiagnosticIssue
                    {
                        Code = issue.Code,
                        Severity = issue.Severity.ToString(),
                        Path = issue.Path,
                        Message = Sanitize(issue.Message, options)
                    }).ToList()
            };
            dataFiles.Add(file);
            checks.Add(new SystemDiagnosticCheck
            {
                Id = "data.frequency-plan",
                Category = "data",
                Name = "原创频率计划",
                Status = status,
                Summary =
                    $"频率计划 {plan.PlanVersion} 覆盖阶段 {report.CoverageStage}，" +
                    $"机场 {report.RegisteredAirportCount}/{report.TargetAirportCount}，" +
                    $"有效频率 {report.AssignedFrequencyCount}，" +
                    $"校验 {report.ValidationErrorCount} 错误/{report.ValidationWarningCount} 警告。",
                FailureReason = status == SystemDiagnosticCheckStatus.Failed
                    ? "频率计划校验存在错误。"
                    : null,
                Recommendation = status == SystemDiagnosticCheckStatus.Passed
                    ? null
                    : "按校验问题修复或更新原创频率计划。",
                Details = new Dictionary<string, string>
                {
                    ["coverageStage"] = report.CoverageStage.ToString(),
                    ["assignedFrequencyCount"] =
                        report.AssignedFrequencyCount.ToString(CultureInfo.InvariantCulture),
                    ["handoffRouteCount"] =
                        report.HandoffRouteCount.ToString(CultureInfo.InvariantCulture)
                }
            });
        }
        catch (Exception error) when (IsProbeError(error))
        {
            dataFiles.Add(file with
            {
                ValidationStatus = SystemDiagnosticCheckStatus.Failed,
                ErrorCount = 1
            });
            checks.Add(Check("data.frequency-plan", "data", "原创频率计划",
                SystemDiagnosticCheckStatus.Failed,
                "频率计划无法读取或校验。", Sanitize(error.Message, options),
                "恢复随程序发布的频率计划文件后重试。"));
        }
    }

    private void CheckAirportMapping(
        SystemDiagnosticsOptions options,
        AirportCatalog? catalog,
        List<SystemDiagnosticCheck> checks,
        List<SystemDiagnosticDataFile> dataFiles)
    {
        var path = Path.Combine(options.DataDirectory, AirportMappingFileName);
        var probe = ProbeFile(path, MaxDataFileBytes, readText: true);
        var file = BaseFile($"data/{AirportMappingFileName}", probe);
        try
        {
            if (!probe.Exists || probe.Text is null)
                throw new InvalidDataException(probe.Error ?? "机场映射账本文件不存在。");

            var ledger = MsfsAirportMappingLedgerJson.Deserialize(probe.Text);
            var entries = ledger.AirportMappings ?? [];
            var verified = entries.Count(entry => entry is not null
                && entry.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                && entry.FacilityVerificationStatus
                    == MsfsAirportFacilityVerificationStatuses.Verified);
            file = file with
            {
                SchemaVersion = ledger.SchemaVersion,
                DataId = ledger.LedgerId,
                DataVersion = ledger.LedgerVersion,
                RecordCount = entries.Count
            };

            if (catalog is null)
            {
                dataFiles.Add(file with
                {
                    ValidationStatus = SystemDiagnosticCheckStatus.NotTested
                });
                checks.Add(Check("data.airport-mapping", "data", "MSFS 机场映射账本",
                    SystemDiagnosticCheckStatus.NotTested,
                    "机场目录不可用，未做映射账本跨文件校验。",
                    "缺少可用的机场目录作为跨文件校验基准。",
                    "先修复机场目录，再重新运行诊断。"));
                return;
            }

            var issues = MsfsAirportMappingLedgerValidator.Validate(ledger, catalog);
            var pending = entries.Count(entry => entry is not null
                && entry.MatchStatus.StartsWith("pending-", StringComparison.Ordinal));
            var status = issues.Count > 0
                ? SystemDiagnosticCheckStatus.Failed
                : verified < entries.Count
                    ? SystemDiagnosticCheckStatus.Warning
                    : SystemDiagnosticCheckStatus.Passed;
            dataFiles.Add(file with
            {
                ValidationStatus = status,
                ErrorCount = issues.Count,
                Issues = issues.Take(MaxIssuesPerFile).Select(code =>
                    new SystemDiagnosticIssue
                    {
                        Code = code,
                        Severity = "Error",
                        Path = "airportMappings",
                        Message = code
                    }).ToList()
            });
            checks.Add(Check("data.airport-mapping", "data", "MSFS 机场映射账本", status,
                $"映射账本 {ledger.LedgerVersion} 状态 {ledger.Status}，" +
                $"设施已核验 {verified}/{entries.Count}，待处理 {pending}，" +
                $"跨文件校验问题 {issues.Count}。",
                status == SystemDiagnosticCheckStatus.Failed
                    ? "映射账本跨文件校验存在问题。"
                    : null,
                status == SystemDiagnosticCheckStatus.Passed
                    ? null
                    : "完成 MSFS 设施扫描与人工核验后再更新映射账本；未核验不得标记为通过。"));
        }
        catch (Exception error) when (IsProbeError(error))
        {
            dataFiles.Add(file with
            {
                ValidationStatus = SystemDiagnosticCheckStatus.Failed,
                ErrorCount = 1
            });
            checks.Add(Check("data.airport-mapping", "data", "MSFS 机场映射账本",
                SystemDiagnosticCheckStatus.Failed,
                "机场映射账本无法读取或校验。", Sanitize(error.Message, options),
                "恢复随程序发布的映射账本文件后重试。"));
        }
    }

    private static SystemDiagnosticDataFile BaseFile(string logicalPath, FileProbe probe) =>
        new()
        {
            LogicalPath = logicalPath,
            Exists = probe.Exists,
            SizeBytes = probe.SizeBytes,
            Sha256 = probe.Sha256,
            LastModifiedUtc = probe.LastModifiedUtc,
            ValidationStatus = SystemDiagnosticCheckStatus.NotTested
        };

    private sealed class AudioSettingsFile
    {
        public int Version { get; set; }
        public List<AudioRoleProfile>? Profiles { get; set; }
    }

    private SystemDiagnosticCheck RunAudioSettingsCheck(SystemDiagnosticsOptions options)
    {
        const string id = "audio.settings";
        if (string.IsNullOrWhiteSpace(options.AudioSettingsPath))
        {
            return Check(id, "audio", "音频设置文件",
                SystemDiagnosticCheckStatus.NotTested,
                "调用方未提供音频设置路径，未检查本地角色配置。",
                null, "在 Host 中打开分角色音频设置确认配置。");
        }

        var probe = ProbeFile(options.AudioSettingsPath, MaxAudioSettingsBytes, readText: true);
        if (!probe.Exists)
        {
            return Check(id, "audio", "音频设置文件",
                SystemDiagnosticCheckStatus.Warning,
                "未发现音频设置文件，Host 将使用默认角色配置。",
                probe.Error is null ? null : Sanitize(probe.Error, options),
                "如需自定义音色，在 Host 中保存分角色音频设置。");
        }
        if (probe.Text is null)
        {
            return Check(id, "audio", "音频设置文件",
                SystemDiagnosticCheckStatus.Warning,
                "音频设置文件过大或不可读，Host 将使用默认角色配置。",
                Sanitize(probe.Error ?? "音频设置文件不可读。", options),
                "检查音频设置文件后重新保存。");
        }

        try
        {
            var jsonOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                PropertyNameCaseInsensitive = true,
                Converters = { new JsonStringEnumConverter() }
            };
            var file = JsonSerializer.Deserialize<AudioSettingsFile>(probe.Text, jsonOptions);
            if (file is null || file.Version != 1 || file.Profiles is null)
            {
                return Check(id, "audio", "音频设置文件",
                    SystemDiagnosticCheckStatus.Warning,
                    "音频设置文件版本不受支持或缺少角色列表，Host 将使用默认角色配置。",
                    null, "在 Host 中重新保存分角色音频设置。");
            }

            var settings = new GlobalAudioSettings();
            var valid = 0;
            var invalid = 0;
            var configuredVoices = 0;
            foreach (var profile in file.Profiles)
            {
                if (profile is null)
                {
                    invalid++;
                    continue;
                }
                if (settings.UpdateProfile(profile).IsUpdated)
                {
                    valid++;
                    if (!string.IsNullOrWhiteSpace(profile.VoiceId)
                        || !string.IsNullOrWhiteSpace(profile.ChineseVoiceId)
                        || !string.IsNullOrWhiteSpace(profile.EnglishVoiceId))
                        configuredVoices++;
                }
                else
                {
                    invalid++;
                }
            }

            // Voice ids themselves are never exported; only counts are.
            var status = invalid > 0
                ? SystemDiagnosticCheckStatus.Warning
                : SystemDiagnosticCheckStatus.Passed;
            return new SystemDiagnosticCheck
            {
                Id = id,
                Category = "audio",
                Name = "音频设置文件",
                Status = status,
                Summary =
                    $"音频设置可读取：有效角色 {valid}，无效角色 {invalid}，" +
                    $"已配置音色的角色 {configuredVoices}；未验证音色授权。",
                Recommendation = invalid > 0
                    ? "在 Host 中修正无效的音频角色配置并重新保存。"
                    : null,
                Details = new Dictionary<string, string>
                {
                    ["validRoleCount"] = valid.ToString(CultureInfo.InvariantCulture),
                    ["invalidRoleCount"] = invalid.ToString(CultureInfo.InvariantCulture),
                    ["configuredVoiceRoleCount"] =
                        configuredVoices.ToString(CultureInfo.InvariantCulture)
                }
            };
        }
        catch (Exception error) when (IsProbeError(error))
        {
            return Check(id, "audio", "音频设置文件",
                SystemDiagnosticCheckStatus.Warning,
                "音频设置文件无法解析，Host 将使用默认角色配置。",
                Sanitize(error.Message, options),
                "在 Host 中重新保存分角色音频设置。");
        }
    }

    private SystemDiagnosticCheck RunBridgeCheck(SystemDiagnosticsOptions options)
    {
        const string id = "installation.bridge";
        if (string.IsNullOrWhiteSpace(options.BridgePath))
        {
            return Check(id, "installation", "Bridge 可执行文件",
                SystemDiagnosticCheckStatus.NotTested,
                "调用方未提供 Bridge 路径，未检查安装文件；诊断不会启动 Bridge。",
                null, "在 Host 中选择 ChineseAiAtcBridge.exe 后重新运行诊断。");
        }
        if (!string.Equals(Path.GetFileName(options.BridgePath.Trim()), BridgeFileName,
                StringComparison.OrdinalIgnoreCase))
        {
            return Check(id, "installation", "Bridge 可执行文件",
                SystemDiagnosticCheckStatus.Failed,
                $"Bridge 文件名不是 {BridgeFileName}。",
                "所选文件不是预期的 Bridge 可执行文件。",
                $"选择正确的 {BridgeFileName}。");
        }

        var probe = ProbeFile(options.BridgePath.Trim(), MaxBridgeHashBytes, readText: false);
        if (!probe.Exists)
        {
            return Check(id, "installation", "Bridge 可执行文件",
                SystemDiagnosticCheckStatus.Failed,
                "Bridge 可执行文件不存在或不可读。",
                probe.Error is null ? null : Sanitize(probe.Error, options),
                $"重新选择或重新部署 {BridgeFileName}。");
        }
        if (probe.Sha256 is null)
        {
            return Check(id, "installation", "Bridge 可执行文件",
                SystemDiagnosticCheckStatus.Warning,
                "Bridge 文件存在，但超过哈希上限，未计算 SHA-256；诊断不会启动 Bridge。",
                Sanitize(probe.Error ?? "文件过大，未计算哈希。", options),
                "核对 Bridge 部署来源与版本。");
        }
        return new SystemDiagnosticCheck
        {
            Id = id,
            Category = "installation",
            Name = "Bridge 可执行文件",
            Status = SystemDiagnosticCheckStatus.Passed,
            Summary = "Bridge 文件存在且已记录大小与 SHA-256；诊断不会启动 Bridge。",
            Details = new Dictionary<string, string>
            {
                ["fileName"] = BridgeFileName,
                ["sizeBytes"] = (probe.SizeBytes ?? 0).ToString(CultureInfo.InvariantCulture),
                ["sha256"] = probe.Sha256
            }
        };
    }

    private SystemDiagnosticCheck RunStorageCheck(SystemDiagnosticsOptions options)
    {
        const string id = "storage.local";
        if (string.IsNullOrWhiteSpace(options.StorageDirectory))
        {
            return Check(id, "storage", "本地存储",
                SystemDiagnosticCheckStatus.NotTested,
                "调用方未提供本地存储目录，未检查。",
                null, "确认 Host 本地应用数据目录可用。");
        }

        try
        {
            if (!Directory.Exists(options.StorageDirectory))
            {
                return Check(id, "storage", "本地存储",
                    SystemDiagnosticCheckStatus.Warning,
                    "本地存储目录尚不存在；导出或保存时通常可创建，但本次未做写入探测。",
                    null, "首次保存设置或导出报告时确认目录可创建。");
            }
            using var enumerator =
                Directory.EnumerateFileSystemEntries(options.StorageDirectory).GetEnumerator();
            _ = enumerator.MoveNext();

            var details = new Dictionary<string, string>();
            try
            {
                var root = Path.GetPathRoot(Path.GetFullPath(options.StorageDirectory));
                if (!string.IsNullOrEmpty(root))
                {
                    var drive = new DriveInfo(root);
                    details["driveFormat"] = drive.DriveFormat;
                    details["totalBytes"] = drive.TotalSize.ToString(CultureInfo.InvariantCulture);
                    details["availableBytes"] =
                        drive.AvailableFreeSpace.ToString(CultureInfo.InvariantCulture);
                }
            }
            catch (Exception error) when (IsProbeError(error))
            {
                details["driveInfo"] = "unavailable";
            }
            return new SystemDiagnosticCheck
            {
                Id = id,
                Category = "storage",
                Name = "本地存储",
                Status = SystemDiagnosticCheckStatus.Passed,
                Summary = "本地存储存在且可读取；本次未做写入探测。",
                Details = details
            };
        }
        catch (UnauthorizedAccessException error)
        {
            return Check(id, "storage", "本地存储",
                SystemDiagnosticCheckStatus.NoPermission,
                "本地存储目录无读取权限。", Sanitize(error.Message, options),
                "检查本地应用数据目录权限。");
        }
        catch (Exception error) when (IsProbeError(error))
        {
            return Check(id, "storage", "本地存储",
                SystemDiagnosticCheckStatus.Failed,
                "本地存储读取探测失败。", Sanitize(error.Message, options),
                "检查本地存储目录后重试。");
        }
    }

    private static IEnumerable<SystemDiagnosticCheck> NotTestedChecks()
    {
        yield return Check("connection.msfs", "connection", "MSFS 2024 连接",
            SystemDiagnosticCheckStatus.NotTested,
            "未连接 MSFS 2024，未验证 SimConnect/Bridge 会话。",
            null, "在电脑验证中启动 MSFS 2024 后连接 Bridge 核对。");
        yield return Check("telemetry.freshness", "telemetry", "遥测时效",
            SystemDiagnosticCheckStatus.NotTested,
            "未读取自机/交通/气象遥测，未验证时效与完整性。",
            null, "在电脑验证中观察遥测更新与过期处理。");
        yield return Check("aircraft.capability", "aircraft", "机模能力",
            SystemDiagnosticCheckStatus.NotTested,
            "未识别当前机模，未验证 FMS、电台、自动驾驶或状态检测能力。",
            null, "在电脑验证中逐机模核对能力识别。");
        yield return Check("radio.com", "radio", "真实 COM 电台",
            SystemDiagnosticCheckStatus.NotTested,
            "未访问、读取或调谐真实 COM1/COM2。",
            null, "仅在明确的电脑验证任务中核对 COM 读写。");
        yield return Check("audio.output", "audio", "音频输出设备",
            SystemDiagnosticCheckStatus.NotTested,
            "未枚举或播放音频设备，未验证物理输出通道。",
            null, "在电脑验证中逐通道试听确认。");
        yield return Check("voice.service", "voice", "STT/TTS 语音服务",
            SystemDiagnosticCheckStatus.NotTested,
            "未调用 STT/TTS，未验证账号、模型、音色授权、额度或网络。",
            null, "在电脑验证中用授权账号核对语音服务。");
    }

    private static IReadOnlyList<SystemDiagnosticCapability> BuildCapabilities(
        IReadOnlyList<SystemDiagnosticCheck> checks)
    {
        SystemDiagnosticCapabilityStatus FromCheck(string id)
        {
            var check = checks.FirstOrDefault(c => c.Id == id);
            return check?.Status switch
            {
                SystemDiagnosticCheckStatus.Passed =>
                    SystemDiagnosticCapabilityStatus.Available,
                SystemDiagnosticCheckStatus.Warning =>
                    SystemDiagnosticCapabilityStatus.Degraded,
                SystemDiagnosticCheckStatus.Failed
                    or SystemDiagnosticCheckStatus.NoPermission =>
                    SystemDiagnosticCapabilityStatus.Unavailable,
                _ => SystemDiagnosticCapabilityStatus.NotTested
            };
        }

        SystemDiagnosticCapability Capability(
            string id, string name, SystemDiagnosticCapabilityStatus status, string summary) =>
            new() { Id = id, Name = name, Status = status, Summary = summary };

        return
        [
            Capability("offline-diagnostics", "离线系统诊断",
                SystemDiagnosticCapabilityStatus.Available,
                "可离线生成并导出脱敏诊断报告。"),
            Capability("airport-catalog", "机场目录数据",
                FromCheck("data.airport-catalog"), "依据机场目录校验结果。"),
            Capability("frequency-plan", "原创频率计划",
                FromCheck("data.frequency-plan"), "依据频率计划覆盖与校验结果。"),
            Capability("airport-mapping", "MSFS 机场映射",
                FromCheck("data.airport-mapping"), "依据映射账本跨文件校验与核验进度。"),
            Capability("audio-settings", "分角色音频配置",
                FromCheck("audio.settings"), "仅本地配置可读性，未验证音色授权。"),
            Capability("bridge-installation", "Bridge 安装文件",
                FromCheck("installation.bridge"), "仅文件存在性，未启动 Bridge。"),
            Capability("msfs-connection", "MSFS 2024 连接",
                SystemDiagnosticCapabilityStatus.NotTested, "离线诊断未连接模拟器。"),
            Capability("radio-com", "真实 COM 电台",
                SystemDiagnosticCapabilityStatus.NotTested, "离线诊断未访问真实电台。"),
            Capability("voice-service", "STT/TTS 语音服务",
                SystemDiagnosticCapabilityStatus.NotTested, "离线诊断未调用语音服务。")
        ];
    }

    private static SystemDiagnosticCheck Check(
        string id, string category, string name,
        SystemDiagnosticCheckStatus status, string summary,
        string? failureReason = null, string? recommendation = null) =>
        new()
        {
            Id = id,
            Category = category,
            Name = name,
            Status = status,
            Summary = summary,
            FailureReason = failureReason,
            Recommendation = recommendation
        };

    /// <summary>
    /// Removes absolute paths, the user name and the machine name from a
    /// message before it enters an exportable report, and truncates it.
    /// </summary>
    internal static string Sanitize(string? message, SystemDiagnosticsOptions options)
    {
        var text = message ?? string.Empty;
        var secrets = new List<string?>
        {
            options.DataDirectory, options.StorageDirectory,
            options.AudioSettingsPath, options.BridgePath,
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.UserName, Environment.MachineName
        };
        foreach (var secret in secrets)
        {
            if (!string.IsNullOrWhiteSpace(secret) && secret.Length >= 3)
                text = text.Replace(secret, "<redacted>", StringComparison.OrdinalIgnoreCase);
        }
        text = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return text.Length <= 300 ? text : text[..300] + "…";
    }
}

/// <summary>Serializes and atomically exports a diagnostics report.</summary>
public static class SystemDiagnosticsReportExporter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static string ToJson(SystemDiagnosticsReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, JsonOptions);
    }

    public static string ToMarkdown(SystemDiagnosticsReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var builder = new StringBuilder();
        builder.AppendLine("# Chinese AI ATC Pro 系统诊断报告");
        builder.AppendLine();
        builder.AppendLine(
            $"- 生成时间（UTC）：{report.GeneratedAtUtc.UtcDateTime:yyyy-MM-dd HH:mm:ss}");
        builder.AppendLine($"- 报告 schema：{report.SchemaVersion}");
        builder.AppendLine($"- 总体状态：{OverallLabel(report.OverallStatus)}");
        builder.AppendLine(
            $"- 检查汇总：通过 {report.Summary.PassedCount}，警告 {report.Summary.WarningCount}，" +
            $"失败 {report.Summary.FailedCount}，未测 {report.Summary.NotTestedCount}，" +
            $"无权限 {report.Summary.NoPermissionCount}");
        builder.AppendLine();
        builder.AppendLine("## 环境与版本");
        builder.AppendLine();
        var env = report.Environment;
        builder.AppendLine($"- 程序：{env.ApplicationName} {env.ApplicationVersion}");
        builder.AppendLine($"- Core 程序集版本：{env.CoreAssemblyVersion}");
        builder.AppendLine($"- 操作系统：{env.OperatingSystem}（{env.OperatingSystemArchitecture}）");
        builder.AppendLine(
            $"- 进程架构：{env.ProcessArchitecture}；64 位进程：{(env.Is64BitProcess ? "是" : "否")}");
        builder.AppendLine($"- .NET：{env.FrameworkDescription}；运行时 {env.RuntimeVersion}");
        builder.AppendLine($"- 逻辑处理器：{env.LogicalProcessorCount}");
        builder.AppendLine();
        builder.AppendLine("## 检查结果");
        builder.AppendLine();
        builder.AppendLine("| 类别 | 检查 | 状态 | 摘要 |");
        builder.AppendLine("|---|---|---|---|");
        foreach (var check in report.Checks)
        {
            builder.AppendLine(
                $"| {Escape(check.Category)} | {Escape(check.Name)} | " +
                $"{StatusLabel(check.Status)} | {Escape(check.Summary)} |");
        }

        var problems = report.Checks
            .Where(c => c.Status is SystemDiagnosticCheckStatus.Failed
                or SystemDiagnosticCheckStatus.NoPermission)
            .ToList();
        if (problems.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("## 失败原因");
            builder.AppendLine();
            foreach (var check in problems)
                builder.AppendLine($"- {check.Name}：{check.FailureReason ?? check.Summary}");
        }

        builder.AppendLine();
        builder.AppendLine("## 数据文件");
        builder.AppendLine();
        builder.AppendLine("| 文件 | 存在 | 大小 | SHA-256 | schema | 数据版本 | 记录数 | 校验 |");
        builder.AppendLine("|---|---|---:|---|---:|---|---:|---|");
        foreach (var file in report.DataFiles)
        {
            builder.AppendLine(
                $"| {Escape(file.LogicalPath)} | {(file.Exists ? "是" : "否")} | " +
                $"{file.SizeBytes?.ToString(CultureInfo.InvariantCulture) ?? "-"} | " +
                $"{file.Sha256 ?? "-"} | " +
                $"{file.SchemaVersion?.ToString(CultureInfo.InvariantCulture) ?? "-"} | " +
                $"{Escape(file.DataVersion ?? "-")} | " +
                $"{file.RecordCount?.ToString(CultureInfo.InvariantCulture) ?? "-"} | " +
                $"{StatusLabel(file.ValidationStatus)}" +
                $"（{file.ErrorCount} 错误/{file.WarningCount} 警告） |");
        }

        builder.AppendLine();
        builder.AppendLine("## 可用能力");
        builder.AppendLine();
        foreach (var capability in report.Capabilities)
        {
            builder.AppendLine(
                $"- {capability.Name}：{CapabilityLabel(capability.Status)}。{capability.Summary}");
        }

        if (report.Recommendations.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("## 处置建议");
            builder.AppendLine();
            foreach (var recommendation in report.Recommendations)
                builder.AppendLine($"- {recommendation}");
        }

        builder.AppendLine();
        builder.AppendLine("## 限制");
        builder.AppendLine();
        foreach (var limitation in report.Limitations)
            builder.AppendLine($"- {limitation}");
        return builder.ToString();
    }

    /// <summary>
    /// Atomically writes the report (temporary file then move). Refuses to
    /// overwrite a protected input file, and refuses to overwrite an existing
    /// file unless <paramref name="overwrite"/> is set.
    /// </summary>
    public static void Export(
        SystemDiagnosticsReport report,
        string outputPath,
        bool markdown,
        bool overwrite,
        IEnumerable<string>? protectedPaths = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("诊断报告输出路径不能为空。", nameof(outputPath));

        var fullOutput = Path.GetFullPath(outputPath);
        foreach (var protectedPath in protectedPaths ?? [])
        {
            if (!string.IsNullOrWhiteSpace(protectedPath)
                && string.Equals(fullOutput, Path.GetFullPath(protectedPath),
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "拒绝覆盖受保护的输入文件，请选择其他诊断报告输出路径。");
            }
        }
        if (File.Exists(fullOutput) && !overwrite)
            throw new IOException("诊断报告文件已存在；如需覆盖请显式确认。");

        var directory = Path.GetDirectoryName(fullOutput)
            ?? throw new InvalidOperationException("诊断报告输出路径缺少目录。");
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, Path.GetRandomFileName());
        try
        {
            File.WriteAllText(temporary,
                markdown ? ToMarkdown(report) : ToJson(report),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporary, fullOutput, overwrite);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private static string Escape(string value) =>
        value.Replace("|", "\\|", StringComparison.Ordinal)
            .Replace('\r', ' ')
            .Replace('\n', ' ');

    private static string StatusLabel(SystemDiagnosticCheckStatus status) => status switch
    {
        SystemDiagnosticCheckStatus.Passed => "通过",
        SystemDiagnosticCheckStatus.Warning => "警告",
        SystemDiagnosticCheckStatus.Failed => "失败",
        SystemDiagnosticCheckStatus.NotTested => "未测",
        SystemDiagnosticCheckStatus.NoPermission => "无权限",
        _ => status.ToString()
    };

    private static string OverallLabel(SystemDiagnosticOverallStatus status) => status switch
    {
        SystemDiagnosticOverallStatus.Passed => "通过",
        SystemDiagnosticOverallStatus.PassedWithNotTested => "通过（含未测项）",
        SystemDiagnosticOverallStatus.Warning => "警告（含未测项）",
        SystemDiagnosticOverallStatus.Failed => "失败",
        _ => status.ToString()
    };

    private static string CapabilityLabel(SystemDiagnosticCapabilityStatus status) =>
        status switch
        {
            SystemDiagnosticCapabilityStatus.Available => "可用",
            SystemDiagnosticCapabilityStatus.Degraded => "降级可用",
            SystemDiagnosticCapabilityStatus.Unavailable => "不可用",
            SystemDiagnosticCapabilityStatus.NotTested => "未测",
            _ => status.ToString()
        };
}
