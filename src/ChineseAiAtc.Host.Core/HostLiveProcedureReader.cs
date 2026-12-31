using System.Globalization;
using System.Text.Json;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public sealed record HostLiveProcedureResult(bool Available,
    IReadOnlyList<SimulatorTerminalProcedure> Departures,
    IReadOnlyList<SimulatorTerminalProcedure> Arrivals, string Message);

/// <summary>Parses a dedicated SDK facility request. Reject incomplete, duplicate,
/// cross-airport or orphan rows before exposing any procedure evidence.</summary>
public static class HostLiveProcedureReader
{
    private sealed record Row(uint Id, uint Parent, int Index, int Size, bool IsListItem, string Kind, JsonElement Json);
    public static HostLiveProcedureResult Parse(IReadOnlyList<string> lines, string ident)
    {
        if (lines.Count > 100002) return Failed();
        try
        {
            var rows = new Dictionary<uint, Row>();
            bool connected = false, ended = false;
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                using var document = JsonDocument.Parse(line);
                var j = document.RootElement;
                if (ended || j.ValueKind != JsonValueKind.Object
                    || j.EnumerateObject().GroupBy(p=>p.Name,StringComparer.Ordinal).Any(g=>g.Count()>1)) return Failed();
                switch (S(j, "type"))
                {
                    case "connection":
                        if (connected || S(j, "status") != "connected") return Failed();
                        connected = true; break;
                    case "navigation":
                        if (!connected || S(j, "icao") != ident) return Failed();
                        var row = new Row(j.GetProperty("id").GetUInt32(), j.GetProperty("parent").GetUInt32(),
                            N(j,"index"), N(j,"listSize"), j.GetProperty("listItem").GetBoolean(), S(j,"kind"), j.Clone());
                        if (!rows.TryAdd(row.Id, row)) return Failed();
                        break;
                    case "navigationResult":
                        if (!connected || S(j,"icao") != ident || S(j,"status") != "complete") return Failed();
                        ended = true; break;
                    default: return Failed();
                }
            }
            if (!ended) return Failed();
            var roots = rows.Values.Where(r => r.Kind == "airport").ToArray();
            if (roots.Length != 1 || roots[0].Parent != 0 || roots[0].IsListItem || S(roots[0].Json,"reportedIcao") != ident) return Failed();
            var root = roots[0];
            var seen = new HashSet<uint> { root.Id };
            var children = rows.Values.Where(r => r.Id != root.Id).ToLookup(r => (r.Parent,r.Kind));
            Row[] Group(Row parent, string kind, string count)
            {
                var expected = N(parent.Json, count);
                var list = children[(parent.Id,kind)].OrderBy(r => r.Index).ToArray();
                if (expected < 0 || expected > 100000 || list.Length != expected) throw new FormatException();
                for (int i = 0; i < list.Length; ++i)
                    if (!list[i].IsListItem || list[i].Index != i || list[i].Size != expected || !seen.Add(list[i].Id)) throw new FormatException();
                return list;
            }
            SimulatorProcedureLeg[] Legs(Row parent) => Group(parent,"leg","legs").Select(r =>
            {
                var lat = r.Json.GetProperty("lat").GetDouble(); var lon = r.Json.GetProperty("lon").GetDouble();
                if (!double.IsFinite(lat) || !double.IsFinite(lon) || Math.Abs(lat) > 90 || Math.Abs(lon) > 180)
                    throw new FormatException();
                return new SimulatorProcedureLeg(S(r.Json,"fix"), S(r.Json,"region"), N(r.Json,"fixType"),
                    N(r.Json,"legType"), lat, lon)
                {
                    AltitudeLimit = ProcedureLimit.FromSdk(OptionalInt(r.Json,"altitudeDescriptor"),
                        OptionalNumber(r.Json,"altitude1M"), OptionalNumber(r.Json,"altitude2M"), true),
                    SpeedLimit = ProcedureLimit.FromSdk(OptionalInt(r.Json,"speedDescriptor"),
                        OptionalNumber(r.Json,"speedLimitKias"), null, false)
                };
            }).ToArray();
            SimulatorTerminalProcedure Make(Row row) => new(S(row.Json,"name"),
                Group(row,"runway","runways").Select(r => new SimulatorProcedureTransition(
                    Runway(N(r.Json,"number"), N(r.Json,"designator")), Legs(r))).ToArray(),
                Group(row,"transition","transitions").Select(r => new SimulatorProcedureTransition(
                    S(r.Json,"name"), Legs(r))).ToArray(), Legs(row));
            var departures = Group(root,"sid","departures").Select(Make).ToArray();
            var arrivals = Group(root,"star","arrivals").Select(Make).ToArray();
            if (seen.Count != rows.Count) return Failed();
            return new(true, departures, arrivals, "游戏 SID/STAR 设施完整读取。");
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException
            or FormatException or OverflowException or ArgumentException) { return Failed(); }
    }
    private static string Runway(int number, int designator)
    {
        if (number is < 1 or > 36) return $"SPECIAL-{number}-{designator}";
        return number.ToString("00", CultureInfo.InvariantCulture) + (designator switch
        { 0 => "", 1 => "L", 2 => "R", 3 => "C", 4 => "W", 5 => "A", 6 => "B", _ => "?" });
    }
    private static int? OptionalInt(JsonElement j, string key) =>
        j.TryGetProperty(key,out var value) && value.ValueKind==JsonValueKind.Number
        && value.TryGetInt32(out var n) ? n : null;
    private static double? OptionalNumber(JsonElement j,string key) =>
        j.TryGetProperty(key,out var value) && value.ValueKind==JsonValueKind.Number
        && value.TryGetDouble(out var n) && double.IsFinite(n) ? n : null;
    private static string S(JsonElement j, string key) => j.GetProperty(key).GetString() ?? throw new FormatException();
    private static int N(JsonElement j, string key) => j.GetProperty(key).GetInt32();
    private static HostLiveProcedureResult Failed() => new(false, [], [], "游戏 SID/STAR 响应缺失、冲突或不完整；未核验任何程序。");
}
