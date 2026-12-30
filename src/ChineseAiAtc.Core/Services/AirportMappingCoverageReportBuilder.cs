using System.Globalization;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public sealed class AirportMappingCoverageReportBuilder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public AirportMappingCoverageReport Build(
        AirportCatalog catalog,
        MsfsAirportMappingLedger ledger,
        DateTimeOffset? generatedAtUtc = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(ledger);

        var issues = MsfsAirportMappingLedgerValidator.Validate(ledger, catalog);
        if (issues.Count != 0)
            throw new InvalidDataException("Cannot build a coverage report from an invalid mapping ledger: "
                + string.Join(", ", issues));

        var generatedAt = generatedAtUtc ?? DateTimeOffset.UtcNow;
        if (generatedAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("Coverage report timestamp must be UTC.", nameof(generatedAtUtc));

        var entries = ledger.AirportMappings.ToDictionary(entry => entry.AirportRecordId, StringComparer.Ordinal);
        var verified = ledger.AirportMappings.Where(IsVerified).ToList();
        var total = catalog.AirportRecords.Count;

        return new AirportMappingCoverageReport
        {
            GeneratedAtUtc = generatedAt,
            Simulator = ledger.Simulator,
            CatalogueAirportCount = total,
            LedgerAirportCount = ledger.AirportMappings.Count,
            FacilityVerifiedCount = verified.Count,
            AutoVerifiedCount = verified.Count(entry => entry.Evidence?.AutoVerified == true),
            OfficialIdentityVerifiedCount = ledger.OfficialIdentityVerifiedCount,
            SimulatorIdentityVerifiedCount = ledger.SimulatorIdentityVerifiedCount,
            HumanVerifiedCount = verified.Count(entry => entry.Evidence?.HumanReviewed == true),
            PendingCount = ledger.AirportMappings.Count(entry => IsPending(entry.MatchStatus)),
            SuggestedCount = ledger.SuggestedMatchCount,
            AmbiguousCount = ledger.AmbiguousMatchCount,
            NoExactNameCandidateCount = ledger.NoExactNameCandidateCount,
            RejectedCount = ledger.RejectedCandidateCount,
            UnavailableCount = ledger.UnavailableMatchCount,
            FacilityCoveragePercent = total == 0
                ? 0
                : Math.Round(verified.Count * 100d / total, 2, MidpointRounding.AwayFromZero),
            VisualSceneryVerifiedCount = ledger.AirportMappings.Count(entry =>
                entry.SceneStatus is "default-scenery-verified" or "third-party-scenery-verified"),
            FacilityOnlySceneCount = ledger.AirportMappings.Count(entry => entry.SceneStatus == "facility-only"),
            SceneNotVerifiedCount = ledger.AirportMappings.Count(entry => entry.SceneStatus == "not-verified"),
            SceneUnavailableCount = ledger.AirportMappings.Count(entry =>
                entry.SceneStatus is "not-installed" or "unavailable"),
            Geometry = BuildGeometry(verified),
            ByCaacRegion = BuildGroups(catalog, entries, airport => airport.CaacRegion),
            ByProvinceOrMunicipality = BuildGroups(catalog, entries, airport => airport.ProvinceOrMunicipality),
            FollowUp = catalog.AirportRecords
                .OrderBy(airport => airport.Id, StringComparer.Ordinal)
                .SelectMany(airport => GetFollowUp(airport, entries[airport.Id]))
                .ToList(),
            UnresolvedAirports = catalog.AirportRecords
                .Where(airport => !IsVerified(entries[airport.Id]))
                .OrderBy(airport => airport.Id, StringComparer.Ordinal)
                .Select(airport => ToUnresolved(airport, entries[airport.Id]))
                .ToList()
        };
    }

    public string ToJson(AirportMappingCoverageReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return JsonSerializer.Serialize(report, JsonOptions);
    }

    public string ToMarkdown(AirportMappingCoverageReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var builder = new StringBuilder();
        builder.AppendLine("# 全国机场覆盖报告");
        builder.AppendLine();
        builder.AppendLine($"- 生成时间（UTC）：{report.GeneratedAtUtc:yyyy-MM-dd HH:mm:ss}");
        builder.AppendLine($"- 模拟器：{Escape(report.Simulator)}");
        builder.AppendLine($"- 机场目录：{report.CatalogueAirportCount}");
        builder.AppendLine($"- 映射账本记录：{report.LedgerAirportCount}");
        builder.AppendLine();
        builder.AppendLine("## 设施身份匹配");
        builder.AppendLine();
        builder.AppendLine("| 指标 | 数量 |");
        builder.AppendLine("|---|---:|");
        builder.AppendLine($"| 已核验设施身份 | {report.FacilityVerifiedCount}/{report.CatalogueAirportCount} ({FormatPercent(report.FacilityCoveragePercent)}%) |");
        builder.AppendLine($"| 自动核验 | {report.AutoVerifiedCount} |");
        builder.AppendLine($"| 其中官方身份核验 | {report.OfficialIdentityVerifiedCount} |");
        builder.AppendLine($"| 其中模拟器设施身份核验（方案 A，非官方 ICAO 身份） | {report.SimulatorIdentityVerifiedCount} |");
        builder.AppendLine($"| 人工核验 | {report.HumanVerifiedCount} |");
        builder.AppendLine($"| 待处理（扫描不完整/名称不可读等） | {report.PendingCount} |");
        builder.AppendLine($"| 唯一候选，待确认 | {report.SuggestedCount} |");
        builder.AppendLine($"| 冲突/歧义候选 | {report.AmbiguousCount} |");
        builder.AppendLine($"| 完整扫描中无精确名称候选 | {report.NoExactNameCandidateCount} |");
        builder.AppendLine($"| 已拒绝候选 | {report.RejectedCount} |");
        builder.AppendLine($"| 不可用 | {report.UnavailableCount} |");
        builder.AppendLine();
        builder.AppendLine("## 设施几何数据（仅统计已核验身份）");
        builder.AppendLine();
        builder.AppendLine("| 几何类别 | 有记录 | 部分记录 | 无记录 | 未知 |");
        builder.AppendLine("|---|---:|---:|---:|---:|");
        AppendGeometryRow(builder, "跑道", report.Geometry.Runways);
        AppendGeometryRow(builder, "滑行道网络", report.Geometry.TaxiwayNetwork);
        AppendGeometryRow(builder, "机坪", report.Geometry.Aprons);
        AppendGeometryRow(builder, "停机位", report.Geometry.Parking);
        AppendGeometryRow(builder, "廊桥", report.Geometry.Jetways);
        builder.AppendLine();
        builder.AppendLine("## 视觉地景状态（独立于设施身份）");
        builder.AppendLine();
        builder.AppendLine($"- 已核验默认/第三方视觉地景：{report.VisualSceneryVerifiedCount}");
        builder.AppendLine($"- 仅有设施数据，未确认视觉地景：{report.FacilityOnlySceneCount}");
        builder.AppendLine($"- 未核验视觉地景：{report.SceneNotVerifiedCount}");
        builder.AppendLine($"- 未安装或不可用：{report.SceneUnavailableCount}");
        builder.AppendLine();
        AppendGroupTable(builder, "按民航地区覆盖", report.ByCaacRegion);
        AppendGroupTable(builder, "按省级行政区覆盖", report.ByProvinceOrMunicipality);
        builder.AppendLine("## 核查待办");
        builder.AppendLine();
        builder.AppendLine("同一机场可同时需要地景与几何核查。按任务统计，不累计为已核验机场。");
        builder.AppendLine();
        if (report.FollowUp.Count == 0)
            builder.AppendLine("当前没有待办。阶段验收需单独确认。");
        foreach (var group in report.FollowUp.GroupBy(item => item.ActionCode))
        {
            builder.AppendLine($"### {group.First().Action}（{group.Count()} 个机场）");
            builder.AppendLine();
            // A shared acquisition issue needs one scan, not 270 identical manual instructions.
            if (group.Key is "scan" or "rescan" or "repair-names")
            {
                builder.AppendLine("先处理整批扫描，受影响的机场见下方未核验清单。");
                builder.AppendLine();
                continue;
            }
            builder.AppendLine("| 目录 ID | 机场 | 待核查几何 |");
            builder.AppendLine("|---|---|---|");
            foreach (var item in group)
                builder.AppendLine($"| {Escape(item.AirportRecordId)} | {Escape(item.AirportName)} | "
                    + $"{(item.MissingGeometry.Count == 0 ? "—" : string.Join("、", item.MissingGeometry))} |");
            builder.AppendLine();
        }
        builder.AppendLine();
        builder.AppendLine("## 尚未核验机场");
        builder.AppendLine();
        if (report.UnresolvedAirports.Count == 0)
        {
            builder.AppendLine("全部机场设施身份均已核验。视觉地景状态仍需单独检查。");
        }
        else
        {
            builder.AppendLine("| 目录 ID | 机场 | 省级行政区 | 匹配状态 | 原因 | 候选设施 |");
            builder.AppendLine("|---|---|---|---|---|---|");
            foreach (var airport in report.UnresolvedAirports)
            {
                builder.AppendLine($"| {Escape(airport.AirportRecordId)} | {Escape(airport.AirportName)} | "
                    + $"{Escape(airport.ProvinceOrMunicipality)} | {Escape(airport.MatchStatus)} | "
                    + $"{Escape(airport.DecisionReason)} | {Escape(string.Join(", ", airport.CandidateFacilityKeys))} |");
            }
        }

        builder.AppendLine();
        builder.AppendLine("## 统计口径");
        builder.AppendLine();
        builder.AppendLine("- 自动核验只接受完整、唯一、可读的全球设施扫描。机场名称需精确且唯一，COUNTRY 须确认中国，REGION 须与四字母 ICAO 标识的前两位一致，清单、设施和结果的组合键须相符。");
        builder.AppendLine("- 机坪按独立记录数统计。缺少计数时标为未知，停机位、廊桥或地景包均不能证明机坪几何可用。");
        builder.AppendLine("- 国家或 Region 信息缺失时不自动确认；明确冲突或多个候选进入冲突/歧义队列。");
        builder.AppendLine("- “无精确名称候选”不代表机场不存在于 MSFS，只表示本次完整扫描没有找到精确名称候选。");
        builder.AppendLine("- 设施身份核验不等于视觉地景已安装；地景状态必须独立取得证据。");
        return builder.ToString();
    }

    private static AirportMappingGeometryCoverage BuildGeometry(IReadOnlyList<MsfsAirportMappingEntry> entries) => new()
    {
        Runways = CountGeometry(entries, entry => entry.Geometry.Runways),
        TaxiwayNetwork = CountGeometry(entries, entry => entry.Geometry.TaxiwayNetwork),
        Aprons = CountGeometry(entries, entry => entry.Geometry.Aprons),
        Parking = CountGeometry(entries, entry => entry.Geometry.Parking),
        Jetways = CountGeometry(entries, entry => entry.Geometry.Jetways)
    };

    private static AirportMappingGeometryStatusCounts CountGeometry(
        IReadOnlyList<MsfsAirportMappingEntry> entries,
        Func<MsfsAirportMappingEntry, string> selector)
    {
        var values = entries.Select(selector).ToList();
        return new AirportMappingGeometryStatusCounts
        {
            RecordsPresent = values.Count(value => value == "records-present"),
            Partial = values.Count(value => value == "partial"),
            NoRecords = values.Count(value => value == "no-records"),
            Unknown = values.Count(value => value == "unknown")
        };
    }

    private static List<AirportMappingCoverageGroup> BuildGroups(
        AirportCatalog catalog,
        IReadOnlyDictionary<string, MsfsAirportMappingEntry> entries,
        Func<AirportCatalogRecord, string> selector) =>
        catalog.AirportRecords
            .GroupBy(airport => string.IsNullOrWhiteSpace(selector(airport)) ? "未填写" : selector(airport).Trim(),
                StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group =>
            {
                var rows = group.Select(airport => entries[airport.Id]).ToList();
                var verified = rows.Where(IsVerified).ToList();
                return new AirportMappingCoverageGroup
                {
                    Name = group.Key,
                    AirportCount = rows.Count,
                    VerifiedCount = verified.Count,
                    AutoVerifiedCount = verified.Count(entry => entry.Evidence?.AutoVerified == true),
                    HumanVerifiedCount = verified.Count(entry => entry.Evidence?.HumanReviewed == true),
                    PendingCount = rows.Count(entry => IsPending(entry.MatchStatus)),
                    SuggestedCount = rows.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.SuggestedNeedsReview),
                    AmbiguousCount = rows.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.Ambiguous),
                    NoExactNameCandidateCount = rows.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.NoExactNameCandidate),
                    RejectedCount = rows.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.CandidateRejected),
                    UnavailableCount = rows.Count(entry => entry.MatchStatus == MsfsAirportMappingStatuses.Unavailable)
                };
            })
            .ToList();

    private static IEnumerable<AirportMappingFollowUp> GetFollowUp(
        AirportCatalogRecord airport, MsfsAirportMappingEntry entry)
    {
        AirportMappingFollowUp Item(string code, string action, List<string>? missing = null) =>
            new(airport.Id, airport.AirportName, entry.MatchStatus, entry.SceneStatus, code, action, missing ?? []);

        if (!IsVerified(entry))
        {
            yield return entry.MatchStatus switch
            {
                MsfsAirportMappingStatuses.PendingMsfsData => Item("scan", "采集完整模拟器设施清单"),
                MsfsAirportMappingStatuses.PendingIncompleteFacilityScan => Item("rescan", "补齐不完整扫描后重新导入"),
                MsfsAirportMappingStatuses.PendingUnreadableFacilityNames => Item("repair-names", "检查名称编码后重新扫描"),
                MsfsAirportMappingStatuses.SuggestedNeedsReview => Item("review", "复核唯一候选的身份与来源"),
                MsfsAirportMappingStatuses.Ambiguous => Item("resolve", "核对同名或冲突候选"),
                MsfsAirportMappingStatuses.NoExactNameCandidate => Item("search", "在同一份完整扫描中搜索其他名称"),
                MsfsAirportMappingStatuses.CandidateRejected => Item("reconsider", "核查拒绝原因并补充新证据"),
                MsfsAirportMappingStatuses.Unavailable => Item("check-unavailable", "核对不可用结论的证据"),
                _ => throw new InvalidDataException("Unsupported airport mapping status.")
            };
            yield break;
        }

        if (entry.SceneStatus == "not-verified")
            yield return Item("scene", "核查实际地景来源和可见状态");

        // Explicit zero is a known count. Missing or partial data needs separate attention.
        var missing = new List<string>();
        void Check(string status, string label)
        {
            if (status is "unknown" or "partial") missing.Add(label);
        }
        Check(entry.Geometry.Runways, "跑道");
        Check(entry.Geometry.TaxiwayNetwork, "滑行道网络");
        Check(entry.Geometry.Aprons, "机坪");
        Check(entry.Geometry.Parking, "停机位");
        Check(entry.Geometry.Jetways, "廊桥");
        if (missing.Count > 0)
            yield return Item("geometry", "核查未知或不完整的几何能力", missing);
    }

    private static AirportMappingCoverageAirport ToUnresolved(
        AirportCatalogRecord airport,
        MsfsAirportMappingEntry entry)
    {
        var candidates = (entry.CandidateFacilities ?? []).ToList();
        if (entry.Facility is not null)
            candidates.Insert(0, entry.Facility);

        return new AirportMappingCoverageAirport
        {
            AirportRecordId = airport.Id,
            AirportName = airport.AirportName,
            ProvinceOrMunicipality = airport.ProvinceOrMunicipality,
            CaacRegion = airport.CaacRegion,
            MatchStatus = entry.MatchStatus,
            DecisionReason = entry.Evidence?.DecisionReason ?? entry.MatchStatus,
            CandidateCount = candidates.Count,
            CandidateFacilityKeys = candidates
                .Select(MsfsAirportMappingLedgerValidator.FacilityKey)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            SelectedFacilityKey = entry.Facility is null
                ? null
                : MsfsAirportMappingLedgerValidator.FacilityKey(entry.Facility)
        };
    }

    private static bool IsVerified(MsfsAirportMappingEntry entry) =>
        entry.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
        && entry.FacilityVerificationStatus == MsfsAirportFacilityVerificationStatuses.Verified
        && entry.Facility is not null;

    private static bool IsPending(string status) => status is
        MsfsAirportMappingStatuses.PendingMsfsData
        or MsfsAirportMappingStatuses.PendingIncompleteFacilityScan
        or MsfsAirportMappingStatuses.PendingUnreadableFacilityNames;

    private static void AppendGeometryRow(
        StringBuilder builder,
        string label,
        AirportMappingGeometryStatusCounts counts) =>
        builder.AppendLine($"| {label} | {counts.RecordsPresent} | {counts.Partial} | {counts.NoRecords} | {counts.Unknown} |");

    private static void AppendGroupTable(
        StringBuilder builder,
        string heading,
        IReadOnlyList<AirportMappingCoverageGroup> groups)
    {
        builder.AppendLine($"## {heading}");
        builder.AppendLine();
        builder.AppendLine("| 分组 | 机场数 | 已核验 | 自动 | 人工 | 待处理 | 候选 | 冲突 | 无精确候选 | 已拒绝 | 不可用 |");
        builder.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var group in groups)
            builder.AppendLine($"| {Escape(group.Name)} | {group.AirportCount} | {group.VerifiedCount} | "
                + $"{group.AutoVerifiedCount} | {group.HumanVerifiedCount} | {group.PendingCount} | "
                + $"{group.SuggestedCount} | {group.AmbiguousCount} | {group.NoExactNameCandidateCount} | {group.RejectedCount} | {group.UnavailableCount} |");
        builder.AppendLine();
    }

    private static string FormatPercent(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Escape(string? value) =>
        (value ?? string.Empty).Replace("|", "\\|", StringComparison.Ordinal)
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal);
}
