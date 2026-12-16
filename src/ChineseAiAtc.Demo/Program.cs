using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

Console.OutputEncoding = System.Text.Encoding.UTF8;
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
