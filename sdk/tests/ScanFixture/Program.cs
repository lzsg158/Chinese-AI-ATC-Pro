using System.Text.Json;

// Isolated live-pipe fixture, copied beside a per-test marker. No SDK.
var live = Path.Combine(AppContext.BaseDirectory, "live-test");
if (File.Exists(live + ".jsonl"))
{
    if (args.Length > 1 || args.Length == 1 && args[0] != "ZBXX") return 65;
    if (!Console.IsInputRedirected) return 66;
    File.WriteAllText(live + ".args", string.Join(",", args));
    Console.Error.Write(new string('x', 256 * 1024));
    Console.Error.Flush();
    Console.OutputEncoding = new System.Text.UTF8Encoding(false);
    var output = new object();
    void EmitLine(string text)
    {
        lock (output) { Console.Write(text); Console.Out.Flush(); }
    }
    // The host owns a private stdin pipe. Commands are intentionally limited to
    // the documented TUNE/STANDBY grammar; malformed commands fail closed.
    var reader = new Thread(() =>
    {
        while (Console.In.ReadLine() is { } command)
        {
            File.AppendAllText(live + ".commands", command + "\n");
            var parts = command.Split(' ');
            if (parts.Length == 6 && parts[0] == "TUNE"
                && ulong.TryParse(parts[1], out var id) && id is > 0 and <= 9007199254740991UL
                && ulong.TryParse(parts[2], out var generation) && generation is > 0 and <= 9007199254740991UL
                && int.TryParse(parts[3], out var radio) && radio is 1 or 2
                && int.TryParse(parts[4], out var expected) && expected is >= 118000 and <= 136975 && expected % 25 == 0
                && int.TryParse(parts[5], out var target) && target is >= 118000 and <= 136975 && target % 25 == 0)
            {
                var denied = target == 136975;
                EmitLine(JsonSerializer.Serialize(new
                {
                    type = "radioResult", id, generation,
                    status = denied ? "denied" : "accepted",
                    reason = denied ? "frequency_changed_or_unknown" : "submitted_wait_for_readback"
                }) + "\n");
            }
            else if (parts.Length == 7 && parts[0] == "STANDBY"
                && ulong.TryParse(parts[1], out var standbyId)
                && ulong.TryParse(parts[2], out var standbyGeneration)
                && int.TryParse(parts[3], out var standbyRadio)
                && int.TryParse(parts[4], out var standbyActive)
                && int.TryParse(parts[6], out var standbyTarget))
            {
                // Deliberately deliver the independent frame before the
                // acknowledgement so the query always happens after both.
                EmitLine(JsonSerializer.Serialize(new
                {
                    type = "radioSettlement", id = standbyId, generation = standbyGeneration,
                    kind = "standby", radio = standbyRadio, sequence = 2, activeKhz = standbyActive,
                    standbyKhz = standbyTarget, settledAtUtc = DateTimeOffset.UtcNow
                }) + "\n");
                EmitLine(JsonSerializer.Serialize(new
                {
                    type = "radioResult", id = standbyId, generation = standbyGeneration,
                    status = "accepted", reason = "submitted_wait_for_readback"
                }) + "\n");
            }
            else if (parts.Length == 4 && parts[0] == "PUSHBACK"
                && ulong.TryParse(parts[1], out var pushbackId) && pushbackId is > 0 and <= 9007199254740991UL
                && ulong.TryParse(parts[2], out var pushbackGeneration)
                && parts[3] is "START" or "STOP")
            {
                var denied = pushbackGeneration != 1;
                EmitLine(JsonSerializer.Serialize(new
                {
                    type = "pushbackResult", id = pushbackId, generation = pushbackGeneration,
                    status = denied ? "denied" : "accepted",
                    reason = denied ? "wrong_generation" : "submitted"
                }) + "\n");
            }
            else
            {
                EmitLine("""{"type":"radioResult","id":0,"generation":0,"status":"denied","reason":"invalid_command"}""" + "\n");
            }
        }
    }) { IsBackground = true };
    reader.Start();
    EmitLine(File.ReadAllText(live + ".jsonl"));
    for (var i = 0; i < 1800 && !File.Exists(live + ".exit"); i++)
    {
        if (File.Exists(live + ".next"))
        {
            EmitLine(File.ReadAllText(live + ".next"));
            File.Delete(live + ".next");
        }
        Thread.Sleep(25);
    }
    return 0;
}

// Test process for the scanner's real command-line and exit-code handling.
// Refuse use outside an isolated test directory. Never connect to MSFS.
var root = Environment.GetEnvironmentVariable("ATC_SCAN_FIXTURE_DIR");
if (string.IsNullOrEmpty(root) || !File.Exists(Path.Combine(root, "scenario.txt"))) return 64;
var scenario = File.ReadAllText(Path.Combine(root, "scenario.txt")).Trim();
var log = Path.Combine(root, "calls.txt");
static void Emit(object row) => Console.WriteLine(JsonSerializer.Serialize(row));

if (args is ["--airport-inventory"])
{
    File.AppendAllText(log, "inventory\n");
    var codes = new[] { "TSTA", "TSTB", "TSTC" };
    if (scenario.StartsWith("mainland-", StringComparison.Ordinal))
        codes = scenario == "mainland-empty" ? ["57", "VHXX"] : ["57", "VHXX", "ZBXX", "ZSXX", "ZMXX"];
    if (scenario == "mainland-changed") codes[3] = "ZYXX";
    if (scenario == "changed") codes[2] = "TSTD";
    if (scenario == "reorder") Array.Reverse(codes);
    if (scenario == "duplicate") codes[2] = codes[0];
    foreach (var (icao, index) in codes.Select((value, index) => (value, index)))
        Emit(new { type = "airportInventory", source = "MSFS2024_SIMCONNECT", icao,
            region = icao is "TSTA" or "57" ? "" : icao[..2], lat = 1, lon = 2, elevationM = 3,
            packetIndex = 0, rowIndex = index });
    Emit(new { type = "airportInventoryResult", status = "complete", expectedPackets = 1,
        receivedPackets = scenario == "lost-packet" ? 0 : 1, reportedRows = codes.Length,
        validRows = codes.Length, invalidRows = 0, rejectedPackets = 0 });
    return 0;
}
if (args is not ["--airport-facility-batch", var manifest]) return 64;
var first = File.ReadLines(manifest).First().Split('|')[0];
File.AppendAllText(log, first + "\n");
var initial = first == "TSTA";
var transient = initial && scenario == "retry" && File.ReadLines(log).Count(line => line == first) == 1;
if (scenario == "poison" && File.ReadLines(manifest).Any(line => line.StartsWith("TSTB|")))
    return 4; // one airport crashes the bridge, even alone
foreach (var line in File.ReadLines(manifest))
{
    var icao = line.Split('|')[0];
    if (initial && scenario == "truncated") { Console.WriteLine("{"); return 0; }
    var reportedIcao = initial && scenario == "mismatch" ? "TSTZ" : icao;
    var region = icao[..2];
    Emit(new { type = "facility", kind = "airport", icao, reportedIcao, region,
        name64 = initial && scenario == "unreadable" ? "\uFFFD" : icao == "TSTA" ? "测试机场" : "Test " + icao,
        country = "中国", lat = 1, lon = 2, elevationM = 3, runways = 1,
        taxiPoints = 0, taxiPaths = 0, parkingSpots = 0, taxiNames = 0, jetways = 0,
        starts = 0, approaches = 0 });
    Emit(new { type = "facilityResult", icao, region, status = "complete", reason = "fixture" });
}
return transient || (initial && scenario == "exit-error") ? 4 : 0;
