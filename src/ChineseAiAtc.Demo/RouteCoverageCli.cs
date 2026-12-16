using System.Globalization;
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
        var isPreview = args[0] == "route-preview";
        var isPlnPreview = args[0] == "route-preview-pln";
        var validUsage = isPlnPreview
            ? args.Length == 8 || (args.Length == 9 && args[8] == "--json")
            : isPreview
            ? args.Length == 6 || (args.Length == 7 && args[6] == "--json")
            : args.Length == (isReleaseTest ? 4 : 2);
        if (!validUsage)
        {
            Console.Error.WriteLine("用法：route-key <route.json>、route-check <coverage-request.json> 或 route-release-test <route.json> <reviewed-catalog.json> <trusted-sha256>");
            Console.Error.WriteLine("只读预览：route-preview <route.json> <catalog.json> <catalog-sha256> <channels.json> <channels-sha256> [--json]");
            Console.Error.WriteLine("PLN 只读预览：route-preview-pln <flight.pln> <binding.json> <binding-sha256> <catalog.json> <catalog-sha256> <channels.json> <channels-sha256> [--json]");
            return 64;
        }

        try
        {
            if (isPlnPreview)
            {
                var route = MsfsPlnRouteImporter.Import(ReadBounded(args[1]), ReadBounded(args[2]), args[3],
                    out var importDiagnostic);
                var asJson = args.Length == 9;
                if (route is null)
                    return WritePreview(null,
                        new RoutePreviewResult(false, "", [], [importDiagnostic], null, null),
                        [importDiagnostic], asJson);
                return RunPreview(route, args[4], args[5], args[6], args[7], asJson);
            }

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

            if (isPreview)
                return RunPreview(document.RootElement.Deserialize<RoutePlan>(JsonOptions)
                    ?? throw new JsonException("缺少航线。"), args[2], args[3], args[4], args[5], args.Length == 7);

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

    private static int RunPreview(RoutePlan route, string catalogPath, string catalogPin,
        string channelsPath, string channelsPin, bool asJson)
    {
        var catalogue = ReviewedRouteCatalog.Load(ReadBounded(catalogPath), catalogPin, out var catalogDiagnostic);
        var result = RoutePreviewService.Preview(route, catalogue, ReadBounded(channelsPath), channelsPin);
        var diagnostics = catalogue is null
            ? new[] { catalogDiagnostic }.Concat(result.Diagnostics).ToArray()
            : result.Diagnostics;
        return WritePreview(route, result, diagnostics, asJson);
    }

    private static int WritePreview(RoutePlan? route, RoutePreviewResult result,
        IReadOnlyList<string> diagnostics, bool asJson)
    {
        if (asJson)
        {
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                mode = "offline-route-preview",
                isReady = result.IsReady,
                routeKey = result.RouteKey,
                originAirportId = route?.OriginAirportId,
                destinationAirportId = route?.DestinationAirportId,
                departure = result.Departure,
                rows = result.Rows,
                approach = result.Approach,
                diagnostics
            }, JsonOptions));
        }
        else
        {
            Console.WriteLine("航线区调预览（仅离线模拟，不执行放行或转频）");
            if (result.IsReady && route is not null && result.Departure is { } dep && result.Approach is { } app)
            {
                Console.WriteLine($"{route.OriginAirportId} → {route.DestinationAirportId}");
                Console.WriteLine($"离场：{dep.DisplayName}，频率 {FormatChannel(dep.ChannelKHz)}");
                foreach (var row in result.Rows)
                    Console.WriteLine($"{row.LegIndex + 1}. {row.FromFixId} → {row.ToFixId}：{row.DisplayName}，频率 {FormatChannel(row.ChannelKHz)}");
                Console.WriteLine($"进近：{app.DisplayName}，频率 {FormatChannel(app.ChannelKHz)}");
            }
            else
            {
                Console.WriteLine("预览未通过，没有可用的区调分配。");
                foreach (var diagnostic in diagnostics)
                    Console.WriteLine(diagnostic);
            }
        }
        return result.IsReady ? 0 : Blocked;
    }

    private static string FormatChannel(int channelKHz) =>
        (channelKHz / 1000m).ToString("0.000", CultureInfo.InvariantCulture);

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
