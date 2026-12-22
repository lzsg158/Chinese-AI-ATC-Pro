using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args.Length > 0 && args[0] == "diagnostics")
    return ChineseAiAtc.Demo.SystemDiagnosticsCli.Run(args[1..]);

if (args.Length > 0 && args[0] == "bridge-monitor")
    return await ChineseAiAtc.Demo.BridgeMonitorCli.RunAsync(args[1..]);

if (args.Length > 0 && args[0] == "frequency-coverage")
{
    if (args.Length > 2 || (args.Length == 2 && args[1] != "--markdown"))
    {
        Console.Error.WriteLine("用法：frequency-coverage [--markdown]");
        return 64;
    }

    try
    {
        var planPath = Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json");
        var plan = FrequencyPlanJson.Deserialize(File.ReadAllText(planPath));
        var builder = new FrequencyPlanCoverageReportBuilder();
        var report = builder.Build(plan);
        Console.WriteLine(args.Length == 2
            ? builder.ToMarkdown(report)
            : builder.ToJson(report));
        return 0;
    }
    catch (Exception error) when (error is IOException or UnauthorizedAccessException
        or System.Text.Json.JsonException or ArgumentException or InvalidOperationException)
    {
        Console.Error.WriteLine($"无法读取或校验频率计划：{error.Message}");
        return 65;
    }
}

if (args.Length > 0 && args[0] == "route-manual")
{
    const string reviewSeparator = "--review";
    var reviewAt = Array.IndexOf(args, reviewSeparator, 1);
    var originalEnd = reviewAt < 0 ? args.Length : reviewAt;
    if (originalEnd is < 6 or > 515
        || (reviewAt >= 0 && (args.Length - reviewAt - 1 is < 5 or > 514
            || Array.LastIndexOf(args, reviewSeparator) != reviewAt)))
    {
        Console.Error.WriteLine("用法：route-manual <起飞编号> <到达编号> <导航版本> <航点> [via:航路名] <航点> ...");
        Console.Error.WriteLine("编辑现有草稿时，可在原参数后加 --review，再输入一整份新草稿。");
        return 64;
    }
    try
    {
        var catalogPath = Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json");
        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(catalogPath));
        var json = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        ManualRouteDraft Parse(int start, int end) => ManualRouteDraft.Preview(
            catalog, args[start], args[start + 1], args[start + 2], args[(start + 3)..end]);
        void Print<T>(T value) => Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(value, json));

        var draft = Parse(1, originalEnd);
        if (reviewAt < 0)
        {
            Print(draft);
            return 0;
        }

        var proposed = Parse(reviewAt + 1, args.Length);
        var editor = new ManualRouteDraftEditor(draft);
        var review = editor.PreviewEdit(editor.Current, proposed)
            ?? throw new InvalidOperationException("无法从同一内置目录审阅草稿。");
        Print(new
        {
            stage = "review",
            baselineRevision = review.Baseline.Revision,
            before = review.Baseline.Draft,
            after = review.Proposed,
            review.OriginChanged,
            review.DestinationChanged,
            review.ClaimedNavigationVersionChanged,
            review.WaypointChanges
        });
        Console.Out.Flush();
        var confirmed = false;
        if (review.HasChanges)
        {
            Console.Error.WriteLine("核对以上差异后，输入 confirm 整份替换本次草稿；其他输入或输入结束均取消。");
            confirmed = string.Equals(Console.ReadLine(), "confirm", StringComparison.Ordinal);
        }

        var committed = confirmed && editor.TryCommit(review);
        var current = editor.Current;
        Print(new
        {
            stage = "result",
            committed,
            reason = committed ? "confirmed" : review.HasChanges ? "cancelled" : "unchanged",
            current.Revision,
            current.Draft
        });
        return 0;
    }
    catch (ArgumentException error)
    {
        Console.Error.WriteLine($"手动计划草稿无效：{error.Message}");
        return 65;
    }
    catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
    {
        Console.Error.WriteLine("无法读取内置机场目录。");
        return 65;
    }
}
if (args.Length > 0 && args[0] is "route-key" or "route-check" or "route-release-test" or "route-preview" or "route-coverage-report")
    return RouteCoverageCli.Run(args);

var aircraft = new AircraftSnapshot
{
    Callsign = "CCA1234",
    AltitudeFeet = 5200,
    IndicatedAirspeedKnots = 185,
    GroundSpeedKnots = 178,
    HeadingDegrees = 35,
    IsOnGround = false
};

var session = new AtcSession(aircraft);
Console.WriteLine("Chinese AI ATC Pro — 核心规则演示");
Console.WriteLine("输入中文呼叫；输入 exit 退出。");
Console.WriteLine("示例：北京进近，国航1234，报告高度3000米。");
Console.WriteLine();

while (true)
{
    Console.Write("飞行员 > ");
    var input = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(input))
        continue;
    if (input.Equals("exit", StringComparison.OrdinalIgnoreCase))
        break;

    var response = session.ProcessPilotMessage(input);
    Console.WriteLine($"管制员 > {response.Text}");
    Console.WriteLine($"[识别：{response.RecognizedIntent}；置信度：{response.RecognitionConfidence:P0}]");
    if (response.RequiresOperationalValidation && response.SafetyNote is not null)
        Console.WriteLine($"[安全提示：{response.SafetyNote}]");
    Console.WriteLine();
}

return 0;
