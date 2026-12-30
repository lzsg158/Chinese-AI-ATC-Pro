// PC-01 一键扫描工具：双击运行，自动检测 MSFS 2024、查找 Bridge、
// 扩大范围批量扫描机场、生成分类清单，并把证据打包 ZIP 到桌面。
// 普通用户不需要输入任何命令或选择路径。
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
var log = new List<string>();
void Say(string message)
{
    Console.WriteLine(message);
    log.Add($"[{DateTime.Now:HH:mm:ss}] {message}");
}

var baseDir = AppContext.BaseDirectory;
var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
// Resume the newest incomplete scan in this folder when present, so a
// rerun only completes the failed batches instead of rescanning all.
var resumeDir = FindResumeDir(baseDir);
var resuming = resumeDir is not null;
var workDir = resumeDir ?? Path.Combine(baseDir, "scan-" + stamp);
Directory.CreateDirectory(workDir);
var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
if (string.IsNullOrWhiteSpace(desktop) || !Directory.Exists(desktop))
    desktop = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
var zipPath = Path.Combine(desktop, $"PC01扫描证据-{stamp}.zip");
var success = false;
var failureReason = "";

Say("========================================");
Say("  PC-01 全国机场一键扫描（扩大范围版）");
Say("  不用输入任何命令，等它跑完就行。");
Say("========================================");

try
{
    // 1. 检测 MSFS 2024
    Say("[1/5] 检测 MSFS 2024 是否正在运行……");
    var simRunning = new[] { "FlightSimulator2024", "FlightSimulator" }
        .Any(name => Process.GetProcessesByName(name).Length > 0);
    if (!simRunning)
    {
        failureReason = "没检测到 MSFS 2024 正在运行。请先打开游戏、进入主菜单或任意机场，再双击本工具。";
        throw new InvalidOperationException(failureReason);
    }
    Say("      游戏正在运行 ✓");

    // 2. 查找 Bridge
    Say("[2/5] 自动查找 Bridge 程序……");
    var bridge = FindBridge(baseDir);
    if (bridge is null)
    {
        failureReason = "没找到 Bridge 程序（ChineseAiAtcBridge.exe）。v3 工具包应自带 Bridge，请确认解压完整、不要只拷单个文件；旧版工具请换 v3 完整包后重试。";
        throw new InvalidOperationException(failureReason);
    }
    Say($"      找到 Bridge：{bridge}");
    // Bridge 需要官方 SimConnect.dll 才能启动。该 DLL 分发许可未确认，
    // 不随工具包分发；工具自动查找本机 MSFS SDK 并暂存到工作目录
    // 与 Bridge 一起加载，用户不用手动找文件或复制。
    bridge = StageBridgeRuntime(bridge, baseDir, workDir, Say);

    // 3. 扩大范围扫描
    Say("[3/5] 开始批量扫描机场（扩大范围：全部Z字头 + 全国地理范围）……");
    Say("      这一步可能要几分钟，窗口不要关。");
    var scanScript = Path.Combine(baseDir, "sdk", "scan-airports.ps1");
    if (!File.Exists(scanScript))
        throw new InvalidOperationException("工具包不完整：缺少扫描脚本。请重新下载完整工具包，不要只拷单个文件。");
    var summaryPath = Path.Combine(workDir, "airport-summary.jsonl");
    if (resuming)
        Say("      发现上次未扫完的批次，只补扫失败批次，不重跑全部。");
    var scanExit = RunStreaming("powershell.exe",
        $"-NoProfile -ExecutionPolicy Bypass -File \"{scanScript}\" -ExpandedCandidates -NoAutoBuild " +
        (resuming ? "-Resume " : "") +
        $"-BridgePath \"{bridge}\" -OutputPath \"{summaryPath}\"", Say);
    var inventoryPath = summaryPath + ".work" + Path.DirectorySeparatorChar + "inventory.jsonl";
    if (!File.Exists(inventoryPath) || !File.Exists(summaryPath))
    {
        failureReason = "扫描没完成，证据不完整。常见原因：游戏还没进到主菜单、Bridge 版本太旧、或扫描中途关了游戏。保持游戏开着，再双击重试一次。";
        throw new InvalidOperationException(failureReason);
    }
    if (scanExit != 0)
        Say($"      注意：扫描有批次未完整（退出码 {scanExit}），证据仍会打包，分类可能不完整。");

    // 4. 生成账本与分类清单
    Say("[4/5] 生成机场分类清单……");
    var mappingTool = Path.Combine(baseDir, "airport-mapping.exe");
    var catalog = Path.Combine(baseDir, "data", "airport-catalog.json");
    var baseline = Path.Combine(baseDir, "data", "msfs-airport-mapping.json");
    var ledgerOut = Path.Combine(workDir, "msfs-airport-mapping.generated.json");
    var classifyOut = Path.Combine(workDir, "pc01-classification.json");
    if (File.Exists(mappingTool) && File.Exists(catalog) && File.Exists(baseline))
    {
        // Derived outputs from a previous run are regenerated.
        if (File.Exists(ledgerOut)) File.Delete(ledgerOut);
        if (File.Exists(classifyOut)) File.Delete(classifyOut);
        var applyExit = RunStreaming(mappingTool,
            $"apply-simulator-identities --inventory \"{inventoryPath}\" --summary \"{summaryPath}\" " +
            $"--catalog \"{catalog}\" --ledger \"{baseline}\" --output \"{ledgerOut}\"", Say);
        if (applyExit == 0 && File.Exists(ledgerOut))
        {
            RunStreaming(mappingTool,
                $"pc01-classify --ledger \"{ledgerOut}\" --output \"{classifyOut}\"", Say);
            Say("      分类清单已生成 ✓");
        }
        else
        {
            Say("      分类清单没生成（证据本身仍完整打包，发回后由开发侧分类）。");
        }
    }
    else
    {
        Say("      工具包缺少分类程序，跳过分类，证据仍完整打包。");
    }
    success = scanExit == 0;
}
catch (Exception ex)
{
    if (failureReason.Length == 0) failureReason = ex.Message;
    Say("");
    Say("扫描没成功：" + failureReason);
}
finally
{
    // 5. 打包证据到桌面（成功失败都打包，方便排查）
    try
    {
        Say("[5/5] 把扫描证据打包到桌面……");
        File.WriteAllLines(Path.Combine(workDir, "扫描日志.txt"), log, new UTF8Encoding(false));
        WriteManifest(workDir);
        if (File.Exists(zipPath)) File.Delete(zipPath);
        // Slim evidence: batch .tmp streams duplicate the summary; keep
        // summary, inventory, snapshot, logs and classification only.
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            foreach (var file in Directory.EnumerateFiles(workDir, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                // Staged Bridge/SimConnect runtime is not evidence and the
                // official DLL must not be redistributed inside the zip.
                if (Path.GetRelativePath(workDir, file).StartsWith(
                        "bridge-runtime" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                archive.CreateEntryFromFile(file,
                    Path.GetRelativePath(workDir, file), CompressionLevel.Optimal);
            }
        }
        Say($"      已保存：{zipPath}");
        // Split into <20 MB parts so each part can be uploaded directly.
        var partCount = SplitFile(zipPath, 20 * 1024 * 1024);
        if (partCount > 1)
            Say($"      证据包较大，已拆成 {partCount} 份（.part001 起），把这几份都发回。");
    }
    catch (Exception ex)
    {
        Say("打包失败：" + ex.Message);
        Say($"原始证据在：{workDir}");
    }
}

Say("");
if (success)
{
    Say("✅ 扫描完成！把桌面上这个 ZIP 文件发回给 Muse 就行：");
    Say("   " + zipPath);
}
else
{
    Say("❌ 这次没扫成功。按上面的提示处理后，再双击重试。");
    Say("   桌面上的 ZIP 是排查日志，也可以发回给 Muse 看。");
}
Say("");
Say("按任意键关闭窗口。");
try { Console.ReadKey(intercept: true); } catch { /* 非交互环境直接退出 */ }
return success ? 0 : 1;

static string StageBridgeRuntime(string bridge, string baseDir, string workDir, Action<string> say)
{
    var dll = FindSimConnectDll(bridge, baseDir);
    if (dll is null)
    {
        throw new InvalidOperationException(
            "Bridge 缺少官方 SimConnect.dll，本机也没找到 MSFS SDK。这个文件许可未确认、不能随工具包分发，只能用你电脑上游戏 SDK 自带的。" +
            "请在游戏里打开开发者模式（设置→通用→开发者），顶部菜单 Help→SDK Installer 装一次 SDK，" +
            "然后再双击本工具——它会自动找到并加载，不用你手动复制任何文件。");
    }
    say($"      找到 SimConnect：{dll}");
    var runtimeDir = Path.Combine(workDir, "bridge-runtime");
    Directory.CreateDirectory(runtimeDir);
    var stagedBridge = Path.Combine(runtimeDir, "ChineseAiAtcBridge.exe");
    File.Copy(bridge, stagedBridge, overwrite: true);
    File.Copy(dll, Path.Combine(runtimeDir, "SimConnect.dll"), overwrite: true);
    say("      Bridge 运行环境已自动准备好 ✓");
    return stagedBridge;
}

static string? FindSimConnectDll(string bridge, string baseDir)
{
    var candidates = new List<string>();
    var bridgeDir = Path.GetDirectoryName(bridge);
    if (!string.IsNullOrWhiteSpace(bridgeDir))
        candidates.Add(Path.Combine(bridgeDir, "SimConnect.dll"));
    candidates.Add(Path.Combine(baseDir, "SimConnect.dll"));
    foreach (var envName in new[] { "MSFS2024_SDK", "MSFS_SDK" })
    {
        var sdkRoot = Environment.GetEnvironmentVariable(envName);
        if (!string.IsNullOrWhiteSpace(sdkRoot))
            candidates.Add(Path.Combine(sdkRoot, "SimConnect SDK", "lib", "SimConnect.dll"));
    }
    candidates.AddRange(new[]
    {
        @"C:\MSFS 2024 SDK\SimConnect SDK\lib\SimConnect.dll",
        @"C:\MSFS SDK\SimConnect SDK\lib\SimConnect.dll",
        @"D:\MSFS 2024 SDK\SimConnect SDK\lib\SimConnect.dll",
        @"D:\MSFS SDK\SimConnect SDK\lib\SimConnect.dll",
    });
    foreach (var candidate in candidates)
        if (File.Exists(candidate)) return candidate;
    // Bounded search under likely SDK roots only (no full-disk scan).
    foreach (var root in new[] { @"C:\MSFS 2024 SDK", @"C:\MSFS SDK", @"D:\MSFS 2024 SDK", @"D:\MSFS SDK" })
    {
        if (!Directory.Exists(root)) continue;
        var found = SearchBounded(root, "SimConnect.dll", maxDepth: 4);
        if (found is not null) return found;
    }
    return null;
}

static string? FindBridge(string baseDir)
{
    var candidates = new List<string>
    {
        Path.Combine(baseDir, "ChineseAiAtcBridge.exe"),
        Path.Combine(baseDir, "Bridge", "ChineseAiAtcBridge.exe"),
        @"C:\ATC-PC03\Bridge\ChineseAiAtcBridge.exe",
        @"C:\ATC-PC03\ChineseAiAtcBridge.exe",
    };
    var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    if (!string.IsNullOrWhiteSpace(localAppData))
        candidates.Add(Path.Combine(localAppData, "ChineseAiAtcPro", "Bridge", "ChineseAiAtcBridge.exe"));
    foreach (var candidate in candidates)
        if (File.Exists(candidate)) return candidate;

    // Bounded search in common user folders (depth-limited, no full-disk scan).
    var roots = new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
        @"C:\ATC-PC03",
    };
    foreach (var root in roots)
    {
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
        var found = SearchBounded(root, "ChineseAiAtcBridge.exe", maxDepth: 4);
        if (found is not null) return found;
    }
    return null;
}

static string? SearchBounded(string dir, string fileName, int maxDepth)
{
    try
    {
        var direct = Path.Combine(dir, fileName);
        if (File.Exists(direct)) return direct;
        if (maxDepth <= 0) return null;
        foreach (var sub in Directory.EnumerateDirectories(dir))
        {
            var found = SearchBounded(sub, fileName, maxDepth - 1);
            if (found is not null) return found;
        }
    }
    catch { /* 无权限的目录跳过 */ }
    return null;
}

static int RunStreaming(string fileName, string arguments, Action<string> say)
{
    var psi = new ProcessStartInfo(fileName, arguments)
    {
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardOutputEncoding = Encoding.UTF8,
        StandardErrorEncoding = Encoding.UTF8,
        CreateNoWindow = false,
    };
    using var process = Process.Start(psi)
        ?? throw new InvalidOperationException($"无法启动：{fileName}");
    var stderrTask = Task.Run(() =>
    {
        string? line;
        while ((line = process.StandardError.ReadLine()) is not null)
            if (!string.IsNullOrWhiteSpace(line)) say("      " + line);
    });
    string? outLine;
    while ((outLine = process.StandardOutput.ReadLine()) is not null)
        if (!string.IsNullOrWhiteSpace(outLine)) say("      " + outLine);
    process.WaitForExit();
    stderrTask.Wait(TimeSpan.FromSeconds(5));
    return process.ExitCode;
}

static void WriteManifest(string workDir)
{
    var lines = new List<string>
    {
        $"工具: PC-01 一键扫描（扩大范围 china-expanded-candidates-v2）",
        $"时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
        $"机器: {Environment.MachineName}",
        "文件清单（SHA-256）:",
    };
    foreach (var file in Directory.EnumerateFiles(workDir, "*", SearchOption.AllDirectories)
                 .Where(f => !Path.GetRelativePath(workDir, f).StartsWith(
                     "bridge-runtime" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                 .OrderBy(f => f, StringComparer.Ordinal))
    {
        using var stream = File.OpenRead(file);
        var hash = Convert.ToHexString(SHA256.HashData(stream));
        lines.Add($"{hash}  {stream.Length}  {Path.GetRelativePath(workDir, file)}");
    }
    File.WriteAllLines(Path.Combine(workDir, "证据清单.txt"), lines, new UTF8Encoding(false));
}

static int SplitFile(string path, int partSize)
{
    var info = new FileInfo(path);
    if (info.Length <= partSize) return 1;
    using var input = File.OpenRead(path);
    var buffer = new byte[partSize];
    var index = 1;
    int read;
    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
    {
        var partPath = Path.ChangeExtension(path, null) + $".part{index:000}";
        using var output = File.Create(partPath);
        output.Write(buffer, 0, read);
        index++;
    }
    return index - 1;
}

static string? FindResumeDir(string baseDir)
{
    // The previous scan folder may sit in the old tool folder (Desktop /
    // Downloads / next to this tool). Bounded search, newest first.
    var roots = new List<string> { baseDir };
    var parent = Directory.GetParent(baseDir.TrimEnd(Path.DirectorySeparatorChar))?.FullName;
    if (parent is not null) roots.Add(parent);
    foreach (var folder in new[]
    {
        Environment.SpecialFolder.DesktopDirectory,
        Environment.SpecialFolder.MyDocuments,
    })
    {
        var path = Environment.GetFolderPath(folder);
        if (!string.IsNullOrWhiteSpace(path)) roots.Add(path);
    }
    var downloads = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    roots.Add(downloads);
    var found = new List<string>();
    foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
    {
        if (!Directory.Exists(root)) continue;
        try
        {
            found.AddRange(Directory.EnumerateDirectories(root, "scan-*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true })
                .Where(d => File.Exists(Path.Combine(d, "airport-summary.jsonl.work", "snapshot.json"))));
        }
        catch { /* 无权限目录跳过 */ }
    }
    return found.OrderByDescending(d => d, StringComparer.Ordinal).FirstOrDefault();
}
