using System.Globalization;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Observed simulator facility inventory only, not FMS cycle or procedure validation.</summary>
public sealed record HostLiveAirportNavigationResult(bool Available, IReadOnlyList<string> Runways,
    IReadOnlyList<string> ApproachRunways, string Message)
{
    public IReadOnlyList<SimulatorFinalRunway> FinalRunways { get; init; } = [];
    public string Describe(string? planned, bool arrival)
    {
        if (!Available) return Message;
        if (planned is null) return $"已读取 {Runways.Count} 个跑道端；计划未指定跑道。";
        if (!Runways.Contains(planned, StringComparer.Ordinal))
            return $"计划跑道 {planned} 不在当前游戏设施中；保留原计划，不自动猜测替换。";
        var approach = arrival
            ? ApproachRunways.Contains(planned, StringComparer.Ordinal)
                ? "；游戏设施含该跑道的进近摘要（不等于程序或航电数据库已验证）"
                : "；未发现该跑道的进近摘要"
            : "";
        return $"计划跑道 {planned} 与当前游戏设施匹配{approach}。";
    }
}

/// <summary>On-demand queries only for the active OFP; never scans all facilities or uses a mapping ledger.</summary>
public sealed record HostLivePlanNavigationResult(string Message, bool RetryNeeded)
{
    public SimulatorFinalRunway? FinalRunway { get; init; }
    public LiveRouteFixReport? RouteFixes { get; init; }
    public ProcedureComparison? DepartureProcedure { get; init; }
    public ProcedureComparison? ArrivalProcedure { get; init; }
    public string? ObservedArrivalAirport { get; init; }
}

public sealed class HostLiveAirportNavigationReader(HostPc01BridgeFacilitySource.BridgeRunner runner)
{
    public async Task<HostLivePlanNavigationResult> CheckAsync(string bridgePath, SimBriefPlanResult plan, CancellationToken token)
    {
        var departure = await ReadAsync(bridgePath, plan.OriginIcao, token).ConfigureAwait(false);
        var arrival = await ReadAsync(bridgePath, plan.DestinationIcao, token).ConfigureAwait(false);
        var message = $"导航兼容：OFP AIRAC {plan.AiracCycle ?? "未知"}；MSFS/FMS 导航周期未取得，"
            + $"完整进近尚未核验。起飞 {plan.OriginIcao ?? "未知"}："
            + departure.Describe(plan.PlannedDepartureRunway, false)
            + $" 目的地 {plan.DestinationIcao ?? "未知"}：" + arrival.Describe(plan.PlannedArrivalRunway, true);
        var retry = (IsIdent(plan.OriginIcao) && !departure.Available)
            || (IsIdent(plan.DestinationIcao) && !arrival.Available);
        ProcedureComparison? departureProcedure = null, arrivalProcedure = null;
        string? observedArrivalAirport = null;
        foreach (var (ident, name, runway, isArrival) in new[]
        {
            (plan.OriginIcao, plan.Sid, plan.PlannedDepartureRunway, false),
            (plan.DestinationIcao, plan.Star, plan.PlannedArrivalRunway, true)
        })
        {
            if (!IsIdent(ident) || string.IsNullOrWhiteSpace(name)) continue;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            HostLiveProcedureResult? procedures = null;
            // Older game runtimes can reject optional SDK restriction fields.
            // Retry the original horizontal-only request within the same time budget.
            // Its absent constraint fields remain unknown; never infer unrestricted.
            foreach (var command in new[] { "--airport-navigation", "--airport-navigation-basic" })
            {
                if (timeout.IsCancellationRequested) break;
                try
                {
                    procedures = HostLiveProcedureReader.Parse(await runner(bridgePath,
                        [command, ident!], timeout.Token).ConfigureAwait(false), ident!);
                    if (procedures.Available) break;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                catch (Exception) { /* isolated failure; basic query may still work */ }
            }
            token.ThrowIfCancellationRequested();
            if (procedures is not { Available: true })
            {
                retry = true;
                message += $" {ident}：{procedures?.Message ?? "游戏程序查询不可用。"}";
                continue;
            }
            var comparison = LocalTcProcedureCompatibility.Compare(name, runway, isArrival,
                isArrival ? procedures.Arrivals : procedures.Departures, plan.Navlog);
            if (isArrival) { arrivalProcedure = comparison; observedArrivalAirport = ident; }
            else departureProcedure = comparison;
            message += " " + comparison.Message;
        }
        var fixes = await new HostLiveRouteFixReader(runner).CheckAsync(bridgePath,plan,token).ConfigureAwait(false);
        message += " " + fixes.Message;
        retry |= fixes.RetryNeeded;
        var finals = arrival.FinalRunways.Where(r => r.Runway == plan.PlannedArrivalRunway).ToArray();
        return new(message, retry) { FinalRunway = finals.Length == 1 ? finals[0] : null, RouteFixes = fixes,
            DepartureProcedure = departureProcedure, ArrivalProcedure = arrivalProcedure,
            ObservedArrivalAirport = observedArrivalAirport };
    }

    private async Task<HostLiveAirportNavigationResult> ReadAsync(string path, string? ident,
        CancellationToken token)
    {
        if (!IsIdent(ident))
            return Failed("没有可查询的模拟器机场标识。");
        // A failure for one airport must not prevent the other query.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        try
        {
            var lines = await runner(path, ["--airport-facility", ident!], timeout.Token).ConfigureAwait(false);
            return Parse(lines, ident!);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        { return Failed("读取游戏导航设施超时。"); }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        { return Failed("游戏导航设施不可用：" + error.Message); }
    }

    public static HostLiveAirportNavigationResult Parse(IReadOnlyList<string> lines, string ident)
    {
        if (lines.Count > 200_000 || !HostPc01BridgeFacilitySource.ParseByIdentLines(lines, ident).IsComplete)
            return Failed("游戏机场设施查询未完整完成。");
        int? expectedRunways = null, expectedApproaches = null;
        var runwayRows = new HashSet<int>();
        var approachRows = new HashSet<int>();
        var runways = new HashSet<string>(StringComparer.Ordinal);
        var approaches = new HashSet<string>(StringComparer.Ordinal);
        var connected = false;
        var starts = new List<(string Name,double Lat,double Lon)>();
        var runwayCenters = new List<(string Name,double Lat,double Lon)>();
        int? expectedStarts = null;
        var startRows = new HashSet<int>();
        try
        {
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                using var document = JsonDocument.Parse(line);
                var row = document.RootElement;
                if (Str(row, "type") == "connection")
                { connected = Str(row, "status") == "connected"; continue; }
                if (Str(row, "type") != "facility") continue;
                if (!connected || Str(row, "icao") != ident)
                    return Failed("游戏设施响应机场或连接不一致。");
                switch (Str(row, "kind"))
                {
                    case "airport":
                        expectedRunways = Num(row, "runways");
                        expectedApproaches = Num(row, "approaches");
                        expectedStarts = Num(row, "starts");
                        break;
                    case "runway":
                        if (Num(row, "index") is not int r || r < 0 || !runwayRows.Add(r)
                            || !AddRunway(row, "primary", runways) || !AddRunway(row, "secondary", runways))
                            return Failed("游戏跑道设施行不完整或冲突。");
                        if (Coordinates(row) is { } center)
                            foreach (var prefix in new[] { "primary", "secondary" })
                                if (Num(row,prefix+"Closed")==0 && Num(row,prefix+"Landing")==1
                                    && EndName(Num(row,prefix+"Number"),Num(row,prefix+"Designator")) is { } end)
                                    runwayCenters.Add((end,center.Lat,center.Lon));
                        break;
                    case "start":
                        if (Num(row,"index") is not int index || index<0 || !startRows.Add(index))
                            return Failed("游戏跑道起始点行冲突。");
                        if (Num(row,"startType")==1 && Coordinates(row) is { } start
                            && EndName(Num(row,"number"),Num(row,"designator")) is { } name)
                            starts.Add((name,start.Lat,start.Lon));
                        break;
                    case "approach":
                        if (Num(row, "index") is not int a || a < 0 || !approachRows.Add(a)
                            || Num(row, "approachType") is null
                            || !AddEnd(Num(row, "runwayNumber"), Num(row, "runwayDesignator"), approaches))
                            return Failed("游戏进近摘要行不完整或冲突。");
                        break;
                }
            }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        { return Failed("游戏导航设施响应格式错误。"); }
        if (!connected || expectedRunways is null or < 0 or > 20000
            || expectedApproaches is null or < 0 or > 20000
            || runwayRows.Count != expectedRunways || approachRows.Count != expectedApproaches
            || runwayRows.Any(i => i >= expectedRunways.Value)
            || approachRows.Any(i => i >= expectedApproaches.Value))
            return Failed("游戏跑道或进近设施数量不完整。");
        SimulatorFinalRunway[] finals = [];
        if (expectedStarts is >= 0 and <= 20000 && startRows.Count == expectedStarts
            && startRows.All(i => i < expectedStarts.Value))
            finals = runwayCenters.Where(c => runwayCenters.Count(x=>x.Name==c.Name)==1)
                .SelectMany(c => starts.Where(x=>x.Name==c.Name && starts.Count(y=>y.Name==c.Name)==1)
                    .Select(x=>new SimulatorFinalRunway(ident,c.Name,x.Lat,x.Lon,c.Lat,c.Lon))).ToArray();
        return new(true, runways.OrderBy(x => x).ToArray(),
            approaches.OrderBy(x => x).ToArray(), "游戏机场设施读取完成。") { FinalRunways = finals };
    }

    private static string? EndName(int? number,int? designator) =>
        number is >=1 and <=36 && designator is >=0 and <=3
            ? number.Value.ToString("00",CultureInfo.InvariantCulture)+(designator switch { 1=>"L",2=>"R",3=>"C",_=>"" }) : null;
    private static (double Lat,double Lon)? Coordinates(JsonElement row)
    {
        if (!row.TryGetProperty("lat",out var a)||a.ValueKind!=JsonValueKind.Number||!a.TryGetDouble(out var lat)
            || !row.TryGetProperty("lon",out var b)||b.ValueKind!=JsonValueKind.Number||!b.TryGetDouble(out var lon)
            || !double.IsFinite(lat)||!double.IsFinite(lon)||Math.Abs(lat)>90||Math.Abs(lon)>180) return null;
        return (lat,lon);
    }

    private static bool IsIdent(string? ident) => ident is { Length: >= 3 and <= 5 }
        && ident.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9');

    private static bool AddRunway(JsonElement row, string prefix, HashSet<string> values) =>
        AddEnd(Num(row, prefix + "Number"), Num(row, prefix + "Designator"), values);

    private static bool AddEnd(int? number, int? designator, HashSet<string> values)
    {
        if (number is null or < 0 or > 44 || designator is null or < 0 or > 6) return false;
        // Zero, compass designators, water and special markings are not standard
        // numbered runway ends; do not convert them into invented runway names.
        if (number is 0 or > 36 || designator > 3) return true;
        var suffix = designator switch { 1 => "L", 2 => "R", 3 => "C", _ => "" };
        values.Add(number.Value.ToString("00", CultureInfo.InvariantCulture) + suffix);
        return true;
    }
    private static string? Str(JsonElement row, string key) =>
        row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static int? Num(JsonElement row, string key) =>
        row.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number
        && v.TryGetInt32(out var n) ? n : null;
    private static HostLiveAirportNavigationResult Failed(string reason) => new(false, [], [], reason);
}
