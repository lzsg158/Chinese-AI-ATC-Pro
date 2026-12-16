using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args.Length > 0 && args[0] == "route-manual")
{
    if (args.Length is < 6 or > 515)
    {
        Console.Error.WriteLine("用法：route-manual <起飞机场目录编号> <到达机场目录编号> <导航版本> <航点> [via:航路名] <航点> ...");
        return 64;
    }
    try
    {
        var catalogPath = Path.Combine(AppContext.BaseDirectory, "data", "airport-catalog.json");
        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(catalogPath));
        var draft = ManualRouteDraft.Preview(catalog, args[1], args[2], args[3], args[4..]);
        Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(draft,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)));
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
