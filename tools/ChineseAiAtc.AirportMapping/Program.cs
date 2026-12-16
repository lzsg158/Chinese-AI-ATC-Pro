using System.Text;
using ChineseAiAtc.Core.Services;

static int Usage()
{
    Console.Error.WriteLine("用法：airport-mapping apply --scan <scan.jsonl> --catalog <airport-catalog.json> --ledger <baseline-ledger.json> --output <generated-ledger.json>");
    return 64;
}

static string Required(IReadOnlyDictionary<string, string> options, string name)
{
    if (!options.TryGetValue(name, out var value) || string.IsNullOrWhiteSpace(value))
        throw new ArgumentException($"缺少必需参数：{name}");
    return value;
}

if (args.Length == 0 || !string.Equals(args[0], "apply", StringComparison.OrdinalIgnoreCase))
    return Usage();

try
{
    var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (var i = 1; i < args.Length; i++)
    {
        if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length)
            return Usage();
        if (!options.TryAdd(args[i], args[++i]))
            throw new ArgumentException($"参数重复：{args[i - 1]}");
    }

    var scanPath = Path.GetFullPath(Required(options, "--scan"));
    var catalogPath = Path.GetFullPath(Required(options, "--catalog"));
    var ledgerPath = Path.GetFullPath(Required(options, "--ledger"));
    var outputPath = Path.GetFullPath(Required(options, "--output"));

    foreach (var path in new[] { scanPath, catalogPath })
        if (!File.Exists(path))
            throw new FileNotFoundException("找不到必需输入文件。", path);

    if (string.Equals(ledgerPath, outputPath, StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("输出账本不能覆盖原始基线账本；请使用独立的 generated 文件。");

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

    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
    var temporaryPath = outputPath + ".tmp";
    File.WriteAllText(temporaryPath, MsfsAirportMappingLedgerJson.Serialize(updated), new UTF8Encoding(false));
    File.Move(temporaryPath, outputPath, true);

    Console.WriteLine("MSFS 2024 机场扫描导入完成");
    Console.WriteLine($"全量清单状态：{import.InventoryStatus}");
    Console.WriteLine($"清单记录：{import.InventoryRecords.Count}");
    Console.WriteLine($"完整设施记录：{import.FacilityRecords.Count}");
    Console.WriteLine($"设施结束记录：{import.FacilityResults.Count}");
    Console.WriteLine($"全量扫描完整：{(import.HasCompleteFacilityScan ? "是" : "否")}");
    Console.WriteLine($"建议人工审核：{updated.SuggestedMatchCount}");
    Console.WriteLine($"歧义候选：{updated.AmbiguousMatchCount}");
    Console.WriteLine($"无精确名称候选：{updated.NoExactNameCandidateCount}");
    Console.WriteLine($"待处理：{updated.PendingMatchCount}");
    Console.WriteLine($"已人工核验：{updated.VerifiedMatchCount}");
    Console.WriteLine($"账本状态：{updated.Status}");
    Console.WriteLine($"输出：{outputPath}");

    foreach (var issue in import.Issues.Distinct(StringComparer.Ordinal))
        Console.WriteLine($"扫描问题：{issue}");

    return import.HasCompleteFacilityScan ? 0 : 2;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"导入失败：{exception.Message}");
    return 1;
}
