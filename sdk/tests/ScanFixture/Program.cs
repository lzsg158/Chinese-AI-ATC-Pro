using System.Text.Json;

// Isolated live-pipe fixture, copied beside a per-test marker. No SDK.
var live = Path.Combine(AppContext.BaseDirectory, "live-test");
if (File.Exists(live + ".jsonl"))
{
    if (args.Length > 1 || args.Length == 1 && args[0] != "ZBXX") return 65;
    if (!Console.IsInputRedirected || Console.Read() != -1) return 66;
    File.WriteAllText(live + ".args", string.Join(",", args));
    Console.Error.Write(new string('x', 256 * 1024));
    Console.Error.Flush();
    Console.OutputEncoding = new System.Text.UTF8Encoding(false);
    Console.Write(File.ReadAllText(live + ".jsonl"));
    Console.Out.Flush();
    for (var i = 0; i < 1800 && !File.Exists(live + ".exit"); i++)
    {
        if (File.Exists(live + ".next"))
        {
            Console.Write(File.ReadAllText(live + ".next"));
            Console.Out.Flush();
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
    if (scenario == "changed") codes[2] = "TSTD";
    if (scenario == "reorder") Array.Reverse(codes);
    if (scenario == "duplicate") codes[2] = codes[0];
    foreach (var (icao, index) in codes.Select((value, index) => (value, index)))
        Emit(new { type = "airportInventory", source = "MSFS2024_SIMCONNECT", icao,
            region = icao == "TSTA" ? "" : "TS", lat = 1, lon = 2, elevationM = 3,
            packetIndex = 0, rowIndex = index });
    Emit(new { type = "airportInventoryResult", status = "complete", expectedPackets = 1,
        receivedPackets = scenario == "lost-packet" ? 0 : 1, reportedRows = 3,
        validRows = 3, invalidRows = 0, rejectedPackets = 0 });
    return 0;
}
if (args is not ["--airport-facility-batch", var manifest]) return 64;
var first = File.ReadLines(manifest).First().Split('|')[0];
File.AppendAllText(log, first + "\n");
var initial = first == "TSTA";
var transient = initial && scenario == "retry" && File.ReadLines(log).Count(line => line == first) == 1;
foreach (var line in File.ReadLines(manifest))
{
    var icao = line.Split('|')[0];
    if (initial && scenario == "truncated") { Console.WriteLine("{"); return 0; }
    var reportedIcao = initial && scenario == "mismatch" ? "TSTZ" : icao;
    Emit(new { type = "facility", kind = "airport", icao, reportedIcao, region = "TS",
        name64 = initial && scenario == "unreadable" ? "\uFFFD" : icao == "TSTA" ? "测试机场" : "Test " + icao,
        country = "中国", lat = 1, lon = 2, elevationM = 3, runways = 1,
        taxiPoints = 0, taxiPaths = 0, parkingSpots = 0, taxiNames = 0, jetways = 0,
        starts = 0, approaches = 0 });
    Emit(new { type = "facilityResult", icao, region = "TS", status = "complete", reason = "fixture" });
}
return transient || (initial && scenario == "exit-error") ? 4 : 0;
