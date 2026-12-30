using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

static int Usage()
{
    Console.Error.WriteLine("用法：");
    Console.Error.WriteLine("  airport-mapping apply --scan <scan.jsonl> --catalog <airport-catalog.json> --ledger <baseline-ledger.json> --output <generated-ledger.json>");
    Console.Error.WriteLine("  airport-mapping apply-mainland-identities --inventory <inventory.jsonl> --summary <airport-summary.jsonl> --catalog <airport-catalog.json> --ledger <baseline-ledger.json> --output <generated-ledger.json>");
    Console.Error.WriteLine("  airport-mapping apply-simulator-identities --inventory <inventory.jsonl> --summary <airport-summary.jsonl> --catalog <airport-catalog.json> --ledger <baseline-ledger.json> --output <generated-ledger.json>");
    Console.Error.WriteLine("  airport-mapping report --catalog <airport-catalog.json> --ledger <mapping-ledger.json> --output <coverage-report.md> [--json-output <coverage-report.json>]");
    Console.Error.WriteLine("  airport-mapping search-facilities --scan <msfs-airport-scan.jsonl> [--query <text>] [--country <name>] [--region <ICAO-region>] [--limit <1-1000>]");
    Console.Error.WriteLine("  airport-mapping review-facility --catalog <airport-catalog.json> --ledger <mapping-ledger.json> --output <reviewed-ledger.json> --airport-id <id> --decision <approved|rejected> --reviewer <id> [--selected-facility-key <ICAO|REGION>] [--scan <complete-scan.jsonl>] [--note <text>] [--reviewed-at <UTC ISO-8601>]");
    Console.Error.WriteLine("  airport-mapping review-scene --catalog <airport-catalog.json> --ledger <mapping-ledger.json> --output <reviewed-ledger.json> --airport-id <id> --status <scene-status> --reviewer <id> --evidence-file <path> [--scenery-package-id <id>] [--note <text>] [--reviewed-at <UTC ISO-8601>]");
    Console.Error.WriteLine("  airport-mapping pc01-classify --ledger <mapping-ledger.json> --output <classification.json>");
    Console.Error.WriteLine("  airport-mapping pc01-generate-package --spec <facility-spec.json> --output-dir <new-directory>");
    return 64;
}

static string Required(IReadOnlyDictionary<string, string> options, string name)
{
    if (!options.TryGetValue(name, out var value) || string.IsNullOrWhiteSpace(value))
        throw new ArgumentException($"缺少必需参数：{name}");
    return value;
}

static Dictionary<string, string> ParseOptions(string[] arguments, int startIndex)
{
    var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = startIndex; i < arguments.Length; i++)
    {
        if (!arguments[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= arguments.Length)
            throw new ArgumentException("参数格式无效；每个 -- 参数都必须有一个值。");
        var key = arguments[i];
        var value = arguments[++i];
        if (!options.TryAdd(key, value))
            throw new ArgumentException($"参数重复：{key}");
    }
    return options;
}

static void WriteAtomically(string path, string content)
{
    var directory = Path.GetDirectoryName(path);
    if (!string.IsNullOrWhiteSpace(directory))
        Directory.CreateDirectory(directory);
    var temporaryPath = path + ".tmp";
    File.WriteAllText(temporaryPath, content, new UTF8Encoding(false));
    File.Move(temporaryPath, path, true);
}

static DateTimeOffset ReadReviewTimestamp(IReadOnlyDictionary<string, string> options)
{
    if (!options.TryGetValue("--reviewed-at", out var value) || string.IsNullOrWhiteSpace(value))
        return DateTimeOffset.UtcNow;
    return DateTimeOffset.Parse(value, CultureInfo.InvariantCulture).ToUniversalTime();
}

static string ComputeFileSha256(string path)
{
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream));
}

static void ValidateLedgerForWrite(string outputPath, params string[] inputPaths)
{
    if (inputPaths.Contains(outputPath, StringComparer.OrdinalIgnoreCase))
        throw new InvalidOperationException("输出账本不能覆盖机场目录、输入账本或审核证据文件；请使用独立的 reviewed 文件。");
}

if (args.Length == 0)
    return Usage();

try
{
    var command = args[0].Trim().ToLowerInvariant();
    var options = ParseOptions(args, 1);

    if (command == "apply-mainland-identities")
    {
        string[] allowed = ["--inventory", "--summary", "--catalog", "--ledger", "--output"];
        if (options.Count != allowed.Length || options.Keys.Any(key => !allowed.Contains(key, StringComparer.OrdinalIgnoreCase)))
            return Usage();
        var inventory = Path.GetFullPath(Required(options, "--inventory"));
        var summary = Path.GetFullPath(Required(options, "--summary"));
        var catalogPath = Path.GetFullPath(Required(options, "--catalog"));
        var ledgerPath = Path.GetFullPath(Required(options, "--ledger"));
        var output = Path.GetFullPath(Required(options, "--output"));
        ValidateLedgerForWrite(output, inventory, summary, catalogPath, ledgerPath);
        if (File.Exists(output))
            throw new InvalidOperationException("输出账本已存在；为保留证据请使用新文件名。");
        if (new FileInfo(inventory).Length > 128 * 1024 * 1024 || new FileInfo(summary).Length > 512 * 1024 * 1024)
            throw new InvalidDataException("输入扫描证据过大。");
        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(catalogPath, Encoding.UTF8));
        var baseline = MsfsAirportMappingLedgerJson.Deserialize(File.ReadAllText(ledgerPath, Encoding.UTF8));
        var applied = MainlandScopedAirportMapping.Apply(catalog, baseline, File.ReadAllBytes(inventory), File.ReadAllBytes(summary));
        // CreateNew is intentional: no accidental overwrite of a prior review.
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        var content = new UTF8Encoding(false).GetBytes(MsfsAirportMappingLedgerJson.Serialize(applied.Ledger));
        using (var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            stream.Write(content);
        foreach (var decision in applied.Decisions)
            Console.WriteLine($"{decision.AirportRecordId} {decision.Icao}: {decision.Status}");
        Console.WriteLine($"新增设施身份核验：{applied.Ledger.VerifiedMatchCount - baseline.VerifiedMatchCount}");
        Console.WriteLine($"账本已核验：{applied.Ledger.VerifiedMatchCount}/{applied.Ledger.AirportCount}");
        Console.WriteLine("未证明完整大陆覆盖、全球设施扫描或地景目视核验；未修改原账本。");
        Console.WriteLine($"输出：{output}");
        return 0;
    }

    if (command == "apply-simulator-identities")
    {
        // Plan A: official-identity phase first (71 verified preserved),
        // then simulator-facility identity for the remaining airports.
        // Conflicts stay ambiguous, missing facilities stay unavailable;
        // nothing is guessed and the baseline ledger is never overwritten.
        string[] allowed = ["--inventory", "--summary", "--catalog", "--ledger", "--output"];
        if (options.Count != allowed.Length || options.Keys.Any(key => !allowed.Contains(key, StringComparer.OrdinalIgnoreCase)))
            return Usage();
        var inventory = Path.GetFullPath(Required(options, "--inventory"));
        var summary = Path.GetFullPath(Required(options, "--summary"));
        var catalogPath = Path.GetFullPath(Required(options, "--catalog"));
        var ledgerPath = Path.GetFullPath(Required(options, "--ledger"));
        var output = Path.GetFullPath(Required(options, "--output"));
        ValidateLedgerForWrite(output, inventory, summary, catalogPath, ledgerPath);
        if (File.Exists(output))
            throw new InvalidOperationException("输出账本已存在；为保留证据请使用新文件名。");
        if (new FileInfo(inventory).Length > 128 * 1024 * 1024 || new FileInfo(summary).Length > 512 * 1024 * 1024)
            throw new InvalidDataException("输入扫描证据过大。");
        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(catalogPath, Encoding.UTF8));
        var baseline = MsfsAirportMappingLedgerJson.Deserialize(File.ReadAllText(ledgerPath, Encoding.UTF8));
        var inventoryBytes = File.ReadAllBytes(inventory);
        var summaryBytes = File.ReadAllBytes(summary);
        var official = MainlandScopedAirportMapping.Apply(catalog, baseline, inventoryBytes, summaryBytes);
        var simulator = SimulatorFacilityIdentityMapping.Apply(catalog, official.Ledger, inventoryBytes, summaryBytes);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        var content = new UTF8Encoding(false).GetBytes(MsfsAirportMappingLedgerJson.Serialize(simulator.Ledger));
        using (var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            stream.Write(content);
        foreach (var decision in official.Decisions)
            Console.WriteLine($"[official] {decision.AirportRecordId} {decision.Icao}: {decision.Status}");
        foreach (var decision in simulator.Decisions)
            Console.WriteLine($"[simulator] {decision.AirportRecordId} {decision.Icao}: {decision.Status}");
        Console.WriteLine($"官方身份核验：{simulator.Ledger.OfficialIdentityVerifiedCount}");
        Console.WriteLine($"模拟器设施身份核验：{simulator.Ledger.SimulatorIdentityVerifiedCount}");
        Console.WriteLine($"账本已核验：{simulator.Ledger.VerifiedMatchCount}/{simulator.Ledger.AirportCount}");
        Console.WriteLine($"冲突/歧义：{simulator.Ledger.AmbiguousMatchCount}，不可用：{simulator.Ledger.UnavailableMatchCount}，待处理：{simulator.Ledger.PendingMatchCount}");
        Console.WriteLine("模拟器身份不等于官方 ICAO 身份；未证明地景目视核验；未修改原账本。");
        Console.WriteLine($"输出：{output}");
        return 0;
    }

    if (command == "apply")
    {
        var scanPath = Path.GetFullPath(Required(options, "--scan"));
        var catalogPath = Path.GetFullPath(Required(options, "--catalog"));
        var ledgerPath = Path.GetFullPath(Required(options, "--ledger"));
        var outputPath = Path.GetFullPath(Required(options, "--output"));

        foreach (var path in new[] { scanPath, catalogPath })
            if (!File.Exists(path))
                throw new FileNotFoundException("找不到必需输入文件。", path);

        if (new[] { scanPath, catalogPath, ledgerPath }.Contains(outputPath, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("输出账本不能覆盖扫描证据、机场目录或原始基线账本；请使用独立的 generated 文件。");

        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(catalogPath, Encoding.UTF8));
        var ledger = File.Exists(ledgerPath)
            ? MsfsAirportMappingLedgerJson.Deserialize(File.ReadAllText(ledgerPath, Encoding.UTF8))
            : MsfsAirportMappingLedgerFactory.CreateEmpty(catalog);
        var scanText = File.ReadAllText(scanPath, Encoding.UTF8);
        var import = new MsfsAirportFacilityJsonlImporter().Import(scanText);
        var updated = new MsfsAirportMappingDecisionService().ApplyImport(catalog, ledger, import);
        var validationIssues = MsfsAirportMappingLedgerValidator.Validate(updated, catalog);
        if (validationIssues.Count != 0)
            throw new InvalidDataException("生成的映射账本未通过校验：" + string.Join(", ", validationIssues));

        WriteAtomically(outputPath, MsfsAirportMappingLedgerJson.Serialize(updated));

        Console.WriteLine("MSFS 2024 机场扫描导入完成");
        Console.WriteLine($"全量清单状态：{import.InventoryStatus}");
        Console.WriteLine($"清单记录：{import.InventoryRecords.Count}");
        Console.WriteLine($"完整设施记录：{import.FacilityRecords.Count}");
        Console.WriteLine($"设施结束记录：{import.FacilityResults.Count}");
        Console.WriteLine($"全量扫描完整：{(import.HasCompleteFacilityScan ? "是" : "否")}");
        Console.WriteLine($"自动核验：{updated.AirportMappings.Count(entry => entry.Evidence?.AutoVerified == true)}");
        Console.WriteLine($"人工核验：{updated.AirportMappings.Count(entry => entry.Evidence?.HumanReviewed == true)}");
        Console.WriteLine($"建议人工审核：{updated.SuggestedMatchCount}");
        Console.WriteLine($"歧义/冲突候选：{updated.AmbiguousMatchCount}");
        Console.WriteLine($"无精确名称候选：{updated.NoExactNameCandidateCount}");
        Console.WriteLine($"待处理：{updated.PendingMatchCount}");
        Console.WriteLine($"已核验设施身份：{updated.VerifiedMatchCount}");
        Console.WriteLine($"账本状态：{updated.Status}");
        Console.WriteLine($"输出：{outputPath}");

        foreach (var issue in import.Issues.Distinct(StringComparer.Ordinal))
            Console.WriteLine($"扫描问题：{issue}");

        return import.HasCompleteFacilityScan ? 0 : 2;
    }

    if (command == "report")
    {
        var catalogPath = Path.GetFullPath(Required(options, "--catalog"));
        var ledgerPath = Path.GetFullPath(Required(options, "--ledger"));
        var outputPath = Path.GetFullPath(Required(options, "--output"));
        var jsonOutputPath = options.TryGetValue("--json-output", out var jsonPath)
            && !string.IsNullOrWhiteSpace(jsonPath)
                ? Path.GetFullPath(jsonPath)
                : null;

        foreach (var path in new[] { catalogPath, ledgerPath })
            if (!File.Exists(path))
                throw new FileNotFoundException("找不到必需输入文件。", path);

        if (new[] { catalogPath, ledgerPath }.Contains(outputPath, StringComparer.OrdinalIgnoreCase)
            || (jsonOutputPath is not null
                && (new[] { catalogPath, ledgerPath, outputPath }.Contains(jsonOutputPath, StringComparer.OrdinalIgnoreCase))))
            throw new InvalidOperationException("报告输出不能覆盖机场目录、映射账本，且 Markdown/JSON 报告必须使用不同路径。");

        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(catalogPath, Encoding.UTF8));
        var ledger = MsfsAirportMappingLedgerJson.Deserialize(File.ReadAllText(ledgerPath, Encoding.UTF8));
        var reportBuilder = new AirportMappingCoverageReportBuilder();
        var report = reportBuilder.Build(catalog, ledger);

        WriteAtomically(outputPath, reportBuilder.ToMarkdown(report));
        if (jsonOutputPath is not null)
            WriteAtomically(jsonOutputPath, reportBuilder.ToJson(report));

        Console.WriteLine("全国机场覆盖报告已生成");
        Console.WriteLine($"机场目录：{report.CatalogueAirportCount}");
        Console.WriteLine($"已核验设施身份：{report.FacilityVerifiedCount} ({report.FacilityCoveragePercent:0.##}%)");
        Console.WriteLine($"自动核验：{report.AutoVerifiedCount}");
        Console.WriteLine($"人工核验：{report.HumanVerifiedCount}");
        Console.WriteLine($"待处理：{report.PendingCount}");
        Console.WriteLine($"冲突/歧义：{report.AmbiguousCount}");
        Console.WriteLine($"视觉地景已核验：{report.VisualSceneryVerifiedCount}");
        Console.WriteLine($"Markdown：{outputPath}");
        if (jsonOutputPath is not null)
            Console.WriteLine($"JSON：{jsonOutputPath}");
        return 0;
    }



    if (command == "search-facilities")
    {
        var scanPath = Path.GetFullPath(Required(options, "--scan"));
        if (!File.Exists(scanPath))
            throw new FileNotFoundException("找不到机场设施扫描文件。", scanPath);
        var query = options.TryGetValue("--query", out var queryValue) ? queryValue : null;
        var countryFilter = options.TryGetValue("--country", out var countryValue) ? countryValue : null;
        var regionFilter = options.TryGetValue("--region", out var regionValue) ? regionValue : null;
        if (string.IsNullOrWhiteSpace(query) && string.IsNullOrWhiteSpace(countryFilter)
            && string.IsNullOrWhiteSpace(regionFilter))
            throw new ArgumentException("search-facilities 至少需要 --query、--country 或 --region。");
        var limit = options.TryGetValue("--limit", out var limitValue)
            ? int.Parse(limitValue, CultureInfo.InvariantCulture)
            : 100;
        if (limit is < 1 or > 1000)
            throw new ArgumentOutOfRangeException("--limit", "搜索结果上限必须为 1 到 1000。");

        var import = new MsfsAirportFacilityJsonlImporter().Import(File.ReadAllText(scanPath, Encoding.UTF8));
        if (!import.HasCompleteFacilityScan)
            throw new InvalidOperationException("设施搜索要求完整的全球机场设施扫描；当前扫描不完整，不能作为人工映射依据。");
        var matches = import.FacilityRecords
            .Select(AirportFacilityMatchPlanner.ToReference)
            .Where(facility =>
                (string.IsNullOrWhiteSpace(query)
                    || facility.Icao.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || facility.Region.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || facility.AirportName.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || facility.CityState.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || facility.Country.Contains(query, StringComparison.OrdinalIgnoreCase))
                && (string.IsNullOrWhiteSpace(countryFilter)
                    || facility.Country.Contains(countryFilter, StringComparison.OrdinalIgnoreCase))
                && (string.IsNullOrWhiteSpace(regionFilter)
                    || string.Equals(facility.Region, regionFilter, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(facility => facility.AirportName, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();

        Console.WriteLine($"匹配设施数（最多显示 {limit} 条）：{matches.Count}");
        foreach (var facility in matches)
        {
            Console.WriteLine(
                $"{MsfsAirportMappingLedgerValidator.FacilityKey(facility)} | {facility.AirportName} | {facility.Country} | {facility.CityState} | {facility.Latitude:F5},{facility.Longitude:F5} | 跑道 {facility.Runways} 滑行道 {facility.TaxiPaths} 停机位 {facility.ParkingSpots}");
        }
        return 0;
    }

    if (command == "review-facility")
    {
        var catalogPath = Path.GetFullPath(Required(options, "--catalog"));
        var ledgerPath = Path.GetFullPath(Required(options, "--ledger"));
        var outputPath = Path.GetFullPath(Required(options, "--output"));
        var airportRecordId = Required(options, "--airport-id");
        var decision = Required(options, "--decision");
        var reviewerId = Required(options, "--reviewer");
        var selectedFacilityKey = options.TryGetValue("--selected-facility-key", out var selectedKey)
            ? selectedKey
            : null;
        var scanPath = options.TryGetValue("--scan", out var scanValue) ? Path.GetFullPath(scanValue) : null;
        var note = options.TryGetValue("--note", out var reviewNote) ? reviewNote : null;

        foreach (var path in new[] { catalogPath, ledgerPath })
            if (!File.Exists(path))
                throw new FileNotFoundException("找不到必需输入文件。", path);
        if (scanPath is not null && !File.Exists(scanPath))
            throw new FileNotFoundException("找不到完整扫描证据文件。", scanPath);
        var reviewInputPaths = new List<string> { catalogPath, ledgerPath };
        if (scanPath is not null)
            reviewInputPaths.Add(scanPath);
        ValidateLedgerForWrite(outputPath, reviewInputPaths.ToArray());

        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(catalogPath, Encoding.UTF8));
        var ledger = MsfsAirportMappingLedgerJson.Deserialize(File.ReadAllText(ledgerPath, Encoding.UTF8));
        var entry = ledger.AirportMappings.SingleOrDefault(item => item.AirportRecordId == airportRecordId)
            ?? throw new KeyNotFoundException($"机场目录记录 {airportRecordId} 不存在。");
        var evidenceSha256 = entry.Evidence?.EvidenceSha256
            ?? throw new InvalidOperationException($"机场 {airportRecordId} 没有可审核的当前扫描证据。");

        Console.WriteLine($"机场：{airportRecordId}");
        foreach (var candidate in entry.CandidateFacilities ?? [])
            Console.WriteLine($"候选设施：{MsfsAirportMappingLedgerValidator.FacilityKey(candidate)} | {candidate.AirportName} | {candidate.Country}");
        if (entry.Facility is not null)
            Console.WriteLine($"当前设施：{MsfsAirportMappingLedgerValidator.FacilityKey(entry.Facility)} | {entry.Facility.AirportName}");

        var decisionService = new MsfsAirportMappingDecisionService();
        MsfsAirportMappingLedger updated;
        if (entry.MatchStatus == MsfsAirportMappingStatuses.NoExactNameCandidate)
        {
            if (scanPath is null || string.IsNullOrWhiteSpace(selectedFacilityKey))
                throw new InvalidOperationException("该机场没有精确名称候选。请先使用 search-facilities 搜索，再通过 --scan 和 --selected-facility-key 提交人工选择。");
            var import = new MsfsAirportFacilityJsonlImporter().Import(File.ReadAllText(scanPath, Encoding.UTF8));
            var selected = import.FacilityRecords
                .Select(AirportFacilityMatchPlanner.ToReference)
                .SingleOrDefault(facility => string.Equals(
                    MsfsAirportMappingLedgerValidator.FacilityKey(facility),
                    selectedFacilityKey,
                    StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException("所选 ICAO|REGION 不存在于扫描证据中。");
            Console.WriteLine($"人工选择设施：{MsfsAirportMappingLedgerValidator.FacilityKey(selected)} | {selected.AirportName} | {selected.Country}");
            updated = decisionService.ReviewFacilityMatchFromCompleteScan(
                catalog, ledger, import, airportRecordId, decision, reviewerId,
                ReadReviewTimestamp(options), selectedFacilityKey, note);
        }
        else
        {
            updated = decisionService.ReviewFacilityMatch(
                catalog, ledger, airportRecordId, decision, reviewerId,
                ReadReviewTimestamp(options), evidenceSha256, selectedFacilityKey, note);
        }
        var validationIssues = MsfsAirportMappingLedgerValidator.Validate(updated, catalog);
        if (validationIssues.Count != 0)
            throw new InvalidDataException("人工设施审核后的账本未通过校验：" + string.Join(", ", validationIssues));

        WriteAtomically(outputPath, MsfsAirportMappingLedgerJson.Serialize(updated));
        var reviewedEntry = updated.AirportMappings.Single(item => item.AirportRecordId == airportRecordId);
        Console.WriteLine($"设施审核结果：{reviewedEntry.MatchStatus}");
        Console.WriteLine($"审核人：{reviewerId}");
        Console.WriteLine($"输出：{outputPath}");
        return 0;
    }

    if (command == "review-scene")
    {
        var catalogPath = Path.GetFullPath(Required(options, "--catalog"));
        var ledgerPath = Path.GetFullPath(Required(options, "--ledger"));
        var outputPath = Path.GetFullPath(Required(options, "--output"));
        var airportRecordId = Required(options, "--airport-id");
        var sceneStatus = Required(options, "--status");
        var reviewerId = Required(options, "--reviewer");
        var evidencePath = Path.GetFullPath(Required(options, "--evidence-file"));
        var sceneryPackageId = options.TryGetValue("--scenery-package-id", out var packageId) ? packageId : null;
        var note = options.TryGetValue("--note", out var reviewNote) ? reviewNote : null;

        foreach (var path in new[] { catalogPath, ledgerPath, evidencePath })
            if (!File.Exists(path))
                throw new FileNotFoundException("找不到必需输入或场景审核证据文件。", path);
        ValidateLedgerForWrite(outputPath, catalogPath, ledgerPath, evidencePath);

        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(catalogPath, Encoding.UTF8));
        var ledger = MsfsAirportMappingLedgerJson.Deserialize(File.ReadAllText(ledgerPath, Encoding.UTF8));
        var evidenceSha256 = ComputeFileSha256(evidencePath);
        var updated = new MsfsAirportMappingDecisionService().ReviewScene(
            catalog,
            ledger,
            airportRecordId,
            sceneStatus,
            reviewerId,
            ReadReviewTimestamp(options),
            evidencePath,
            evidenceSha256,
            sceneryPackageId,
            note);
        var validationIssues = MsfsAirportMappingLedgerValidator.Validate(updated, catalog);
        if (validationIssues.Count != 0)
            throw new InvalidDataException("人工地景审核后的账本未通过校验：" + string.Join(", ", validationIssues));

        WriteAtomically(outputPath, MsfsAirportMappingLedgerJson.Serialize(updated));
        var reviewedEntry = updated.AirportMappings.Single(item => item.AirportRecordId == airportRecordId);
        Console.WriteLine($"视觉地景审核结果：{reviewedEntry.SceneStatus}");
        Console.WriteLine($"证据 SHA-256：{evidenceSha256}");
        Console.WriteLine($"审核人：{reviewerId}");
        Console.WriteLine($"输出：{outputPath}");
        return 0;
    }

    if (command == "pc01-classify")
    {
        // Batch classification: valid / missing / conflict / incomplete.
        // Read-only over the ledger; verified entries are inherited, never
        // re-verified here.
        var ledgerPath = Path.GetFullPath(Required(options, "--ledger"));
        var outputPath = Path.GetFullPath(Required(options, "--output"));
        ValidateLedgerForWrite(outputPath, ledgerPath);
        var ledger = MsfsAirportMappingLedgerJson.Deserialize(
            File.ReadAllText(ledgerPath, Encoding.UTF8));
        var classification = Pc01FacilityAutomation.Classify(ledger);
        WriteAtomically(outputPath, System.Text.Json.JsonSerializer.Serialize(new
        {
            classification.Total, classification.Valid, classification.Missing,
            classification.Conflict, classification.Incomplete, classification.Pending,
            remaining = classification.Total - classification.Valid,
            entries = classification.Entries.Select(e => new
            {
                e.AirportRecordId, e.Category, e.Detail
            })
        }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"有效 {classification.Valid}/{classification.Total}，" +
            $"缺失 {classification.Missing}，冲突 {classification.Conflict}，" +
            $"设施不完整 {classification.Incomplete}，待扫描 {classification.Pending}，剩余 {classification.Total - classification.Valid}");
        Console.WriteLine($"输出：{outputPath}");
        return 0;
    }

    if (command == "pc01-generate-package")
    {
        // Original supplemental facility package source generation.
        // Spec JSON fields: airportRecordId, ident, name, latitude,
        // longitude, elevationM (required, measured/sourced), runway
        // designators/lengthM/widthM, sourceNote. Invalid specs are
        // refused (fail-closed); output must be a new directory.
        var specPath = Path.GetFullPath(Required(options, "--spec"));
        var outputDir = Path.GetFullPath(Required(options, "--output-dir"));
        if (Directory.Exists(outputDir) && Directory.EnumerateFileSystemEntries(outputDir).Any())
            throw new InvalidOperationException("输出目录已存在且非空；为保留证据请使用新目录。");
        using var document = System.Text.Json.JsonDocument.Parse(
            File.ReadAllText(specPath, Encoding.UTF8));
        var root = document.RootElement;
        var runway = root.GetProperty("runway");
        var spec = new Pc01FacilityAutomation.FacilitySpec(
            root.GetProperty("airportRecordId").GetString() ?? "",
            root.GetProperty("ident").GetString() ?? "",
            root.GetProperty("name").GetString() ?? "",
            root.GetProperty("latitude").GetDouble(),
            root.GetProperty("longitude").GetDouble(),
            root.TryGetProperty("elevationM", out var elevation)
                && elevation.ValueKind == System.Text.Json.JsonValueKind.Number
                ? elevation.GetDouble() : null,
            runway.GetProperty("designators").GetString() ?? "",
            runway.GetProperty("lengthM").GetDouble(),
            runway.GetProperty("widthM").GetDouble(),
            root.GetProperty("sourceNote").GetString() ?? "");
        var files = Pc01FacilityAutomation.GeneratePackageSource(spec);
        foreach (var (relativePath, content) in files)
        {
            var path = Path.Combine(outputDir, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content, new UTF8Encoding(false));
            Console.WriteLine($"生成：{relativePath}");
        }
        Console.WriteLine("这是 SDK 源工程，不是已编译包；须 Windows MSFS SDK 编译后放入 Community，实机验收前不计入有效映射。");
        return 0;
    }

    return Usage();
}
catch (Exception exception)
{
    Console.Error.WriteLine($"操作失败：{exception.Message}");
    return 1;
}
