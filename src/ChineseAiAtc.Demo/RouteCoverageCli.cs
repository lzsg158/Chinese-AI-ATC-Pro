using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Services;

internal static class RouteCoverageCli
{
    private const int MaxInputBytes = 2 * 1024 * 1024;
    private const int Blocked = 2;
    private const int BadInput = 65;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static int Run(string[] args)
    {
        var isReleaseTest = args[0] == "route-release-test";
        if (args.Length != (isReleaseTest ? 4 : 2))
        {
            Console.Error.WriteLine("用法：route-key <route.json>、route-check <coverage-request.json> 或 route-release-test <route.json> <reviewed-catalog.json> <trusted-sha256>");
            return 64;
        }

        try
        {
            using var document = JsonDocument.Parse(ReadBounded(args[1]));
            RejectDuplicateProperties(document.RootElement);
            if (args[0] == "route-key")
            {
                var route = document.RootElement.Deserialize<RoutePlan>(JsonOptions)
                    ?? throw new JsonException("缺少航线。");
                var key = RouteCoverageValidator.GetRouteKey(route);
                if (string.IsNullOrWhiteSpace(key))
                    throw new JsonException("航线无效，无法生成航线键。");
                Console.WriteLine(JsonSerializer.Serialize(new { routeKey = key }, JsonOptions));
                return 0;
            }

            if (isReleaseTest)
            {
                var route = document.RootElement.Deserialize<RoutePlan>(JsonOptions)
                    ?? throw new JsonException("缺少航线。");
                var catalogue = ReviewedRouteCatalog.Load(ReadBounded(args[2]), args[3], out var diagnostic);
                var gate = new RouteReleaseGate();
                var decision = gate.Activate(route, catalogue);
                var diagnostics = catalogue is null
                    ? new[] { diagnostic }.Concat(decision.Diagnostics).ToArray()
                    : decision.Diagnostics;
                Console.WriteLine(JsonSerializer.Serialize(new
                {
                    mode = "offline-release-test",
                    accepted = decision.Accepted,
                    active = decision.Active,
                    diagnostics
                }, JsonOptions));
                return decision.Accepted ? 0 : Blocked;
            }

            var request = document.RootElement.Deserialize<Request>(JsonOptions)
                ?? throw new JsonException("缺少检查请求。");
            var result = RouteCoverageValidator.Validate(request.Route, request.CoverageVersion,
                request.FrequencyVersion, request.Definitions, request.Frequencies, request.Edges);
            Console.WriteLine(JsonSerializer.Serialize(result, JsonOptions));
            return result.IsReady ? 0 : Blocked;
        }
        catch (Exception error) when (error is JsonException or IOException or UnauthorizedAccessException
            or ArgumentException)
        {
            Console.Error.WriteLine($"航线检查输入无效：{error.Message}");
            return BadInput;
        }
    }

    private static ReadOnlyMemory<byte> ReadBounded(string path)
    {
        using var stream = File.OpenRead(path);
        var buffer = new byte[MaxInputBytes + 1];
        var count = stream.ReadAtLeast(buffer, buffer.Length, false);
        if (count > MaxInputBytes)
            throw new JsonException("输入超过 2 MiB。");
        return buffer.AsMemory(0, count);
    }

    private static void RejectDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var member in element.EnumerateObject())
            {
                if (!names.Add(member.Name))
                    throw new JsonException($"属性重复：{member.Name}");
                RejectDuplicateProperties(member.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
                RejectDuplicateProperties(child);
        }
    }

    private sealed class Request
    {
        public Request() { }

        public required RoutePlan Route { get; init; }
        public required string CoverageVersion { get; init; }
        public required string FrequencyVersion { get; init; }
        public required IReadOnlyList<RouteCoverageDefinition> Definitions { get; init; }
        public required IReadOnlyList<RouteFrequency> Frequencies { get; init; }
        public required IReadOnlyList<RouteEdge> Edges { get; init; }
    }
}
