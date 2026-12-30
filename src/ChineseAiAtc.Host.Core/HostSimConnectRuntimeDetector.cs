using System.Diagnostics;
using Microsoft.Win32;

namespace ChineseAiAtc.Host.Core;

/// <summary>Where a usable SimConnect runtime copy was found.</summary>
public enum HostSimConnectRuntimeSource
{
    NotFound,
    RunningSimulator,
    SimulatorInstall,
    BridgeDirectory,
    DeveloperSdk
}

public sealed record HostSimConnectRuntimeResult(
    bool Found,
    string? DllPath,
    HostSimConnectRuntimeSource Source,
    string Message);

/// <summary>
/// Detects the SimConnect runtime that already belongs to the user's own
/// MSFS 2024 installation so one-click connect works with no developer SDK
/// and no manual DLL hunting.
///
/// Licensing boundary: redistribution of Microsoft's SimConnect.dll /
/// SimConnect.msi is not confirmed for this project (no public
/// authorization on MSFS DevSupport), so the package never bundles it.
/// MSFS 2024 ships the in-sim copy as SimConnect_internal.dll; DevSupport
/// staff confirm it differs from the SDK-distributed SimConnect.dll only in
/// same-process version handling, which does not affect external clients.
/// The Bridge dynamically loads that game-provided copy (SDK copy only as a
/// developer fallback) and fail-closed verifies every required export.
///
/// Detection order mirrors sdk/simconnect_loader.hpp: running simulator
/// directory, recorded install locations (Steam / Microsoft Store / Xbox),
/// Bridge directory, then SDK roots. All probes are injectable for tests;
/// the production probes only read process/registry/file metadata.
/// </summary>
public sealed class HostSimConnectRuntimeDetector
{
    /// <summary>Plain-language guidance shown when no copy is found.</summary>
    public const string MissingGuidance =
        "没找到 MSFS 2024 自带的 SimConnect 运行组件。请先启动 MSFS 2024 并进入实际飞行再点一键连接；"
        + "如果游戏已启动仍提示此项，请在 Steam / Xbox 应用里对 MSFS 2024 做一次“验证/修复”后重试。"
        + "不需要手动找 DLL，也不需要安装开发 SDK。";

    private readonly Func<string?> _runningSimDirectory;
    private readonly Func<IReadOnlyList<string>> _installDirectories;
    private readonly Func<string?> _bridgeDirectory;
    private readonly Func<IReadOnlyList<string>> _sdkRoots;
    private readonly Func<string, bool> _fileExists;

    public HostSimConnectRuntimeDetector(
        Func<string?>? runningSimDirectory = null,
        Func<IReadOnlyList<string>>? installDirectories = null,
        Func<string?>? bridgeDirectory = null,
        Func<IReadOnlyList<string>>? sdkRoots = null,
        Func<string, bool>? fileExists = null)
    {
        _runningSimDirectory = runningSimDirectory ?? ProbeRunningSimDirectory;
        _installDirectories = installDirectories ?? ProbeInstallDirectories;
        _bridgeDirectory = bridgeDirectory ?? (() => AppContext.BaseDirectory);
        _sdkRoots = sdkRoots ?? ProbeSdkRoots;
        _fileExists = fileExists ?? File.Exists;
    }

    public HostSimConnectRuntimeResult Detect()
    {
        foreach (var (path, source) in Candidates())
        {
            if (_fileExists(path))
            {
                return new HostSimConnectRuntimeResult(true, path, source,
                    "已找到 MSFS 2024 自带的 SimConnect 运行组件，Bridge 将自动加载。");
            }
        }
        return new HostSimConnectRuntimeResult(false, null,
            HostSimConnectRuntimeSource.NotFound, MissingGuidance);
    }

    /// <summary>Ordered, de-duplicated candidate paths with their source.</summary>
    public IReadOnlyList<(string Path, HostSimConnectRuntimeSource Source)> Candidates()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<(string, HostSimConnectRuntimeSource)>();
        void Add(string? path, HostSimConnectRuntimeSource source)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            if (seen.Add(path)) result.Add((path, source));
        }
        void AddSimDirectory(string? dir, HostSimConnectRuntimeSource source)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            Add(Path.Combine(dir, "SimConnect_internal.dll"), source);
            Add(Path.Combine(dir, "SimConnect.dll"), source);
            Add(Path.Combine(dir, "Content", "SimConnect_internal.dll"), source);
            Add(Path.Combine(dir, "Content", "SimConnect.dll"), source);
        }

        AddSimDirectory(Safe(_runningSimDirectory), HostSimConnectRuntimeSource.RunningSimulator);
        foreach (var dir in SafeList(_installDirectories))
            AddSimDirectory(dir, HostSimConnectRuntimeSource.SimulatorInstall);
        AddSimDirectory(Safe(_bridgeDirectory), HostSimConnectRuntimeSource.BridgeDirectory);
        foreach (var root in SafeList(_sdkRoots))
        {
            if (string.IsNullOrWhiteSpace(root)) continue;
            Add(Path.Combine(root, "SimConnect SDK", "lib", "SimConnect.dll"),
                HostSimConnectRuntimeSource.DeveloperSdk);
        }
        return result;
    }

    private static string? Safe(Func<string?> probe)
    {
        try { return probe(); }
        catch (Exception) { return null; }
    }

    private static IReadOnlyList<string> SafeList(Func<IReadOnlyList<string>> probe)
    {
        try { return probe() ?? []; }
        catch (Exception) { return []; }
    }

    private static string? ProbeRunningSimDirectory()
    {
        if (!OperatingSystem.IsWindows()) return null;
        foreach (var name in new[] { "FlightSimulator2024", "FlightSimulator" })
        {
            foreach (var process in Process.GetProcessesByName(name))
            {
                using (process)
                {
                    try
                    {
                        var file = process.MainModule?.FileName;
                        if (!string.IsNullOrWhiteSpace(file))
                            return Path.GetDirectoryName(file);
                    }
                    catch (Exception)
                    {
                        // Access-denied on another session's process: keep probing.
                    }
                }
            }
        }
        return null;
    }

    private static IReadOnlyList<string> ProbeInstallDirectories()
    {
        var dirs = new List<string>();
        if (OperatingSystem.IsWindows())
        {
            foreach (var rootPath in new[]
                     {
                         @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                         @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
                     })
            {
                using var root = Registry.LocalMachine.OpenSubKey(rootPath);
                if (root is null) continue;
                foreach (var subName in root.GetSubKeyNames())
                {
                    using var sub = root.OpenSubKey(subName);
                    var display = sub?.GetValue("DisplayName") as string;
                    if (display is null
                        || !display.Contains("Flight Simulator 2024", StringComparison.Ordinal))
                        continue;
                    if (sub?.GetValue("InstallLocation") is string { Length: > 0 } location)
                        dirs.Add(location);
                }
            }
            var steamPath = Registry.CurrentUser
                .OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") as string;
            var steamRoots = new List<string>();
            if (!string.IsNullOrWhiteSpace(steamPath)) steamRoots.Add(steamPath);
            steamRoots.Add(@"C:\Program Files (x86)\Steam");
            foreach (var steam in steamRoots)
            {
                dirs.Add(Path.Combine(steam, "steamapps", "common",
                    "Microsoft Flight Simulator 2024"));
                var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(vdf)) continue;
                foreach (var library in ParseSteamLibraryPaths(File.ReadAllText(vdf)))
                    dirs.Add(Path.Combine(library, "steamapps", "common",
                        "Microsoft Flight Simulator 2024"));
            }
        }
        foreach (var drive in new[] { "C", "D", "E", "F" })
        {
            var root = $@"{drive}:\XboxGames\Microsoft Flight Simulator 2024";
            dirs.Add(root);
            dirs.Add(Path.Combine(root, "Content"));
        }
        return dirs;
    }

    /// <summary>Extracts every "path" value from Steam libraryfolders.vdf.</summary>
    public static IReadOnlyList<string> ParseSteamLibraryPaths(string vdfText)
    {
        var paths = new List<string>();
        var pos = 0;
        while (pos < vdfText.Length)
        {
            var key = vdfText.IndexOf("\"path\"", pos, StringComparison.Ordinal);
            if (key < 0) break;
            var open = vdfText.IndexOf('"', key + 6);
            if (open < 0) break;
            var close = vdfText.IndexOf('"', open + 1);
            if (close < 0) break;
            paths.Add(vdfText[(open + 1)..close].Replace(@"\\", @"\"));
            pos = close + 1;
        }
        return paths;
    }

    private static IReadOnlyList<string> ProbeSdkRoots()
    {
        var roots = new List<string>();
        foreach (var name in new[] { "MSFS2024_SDK", "MSFS_SDK" })
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (!string.IsNullOrWhiteSpace(value)) roots.Add(value);
        }
        roots.Add(@"C:\MSFS 2024 SDK");
        roots.Add(@"C:\MSFS SDK");
        return roots;
    }
}
