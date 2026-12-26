using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Demo;

public static class BridgeMonitorCli
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 1 && (args[0] is "--help" or "-h"))
        {
            PrintUsage();
            return 0;
        }

        if (args.Length is not (1 or 3))
        {
            PrintUsage();
            return 64;
        }

        var bridgePath = args[0];
        if (!Path.IsPathFullyQualified(bridgePath)
            || !string.Equals(Path.GetFileName(bridgePath), "ChineseAiAtcBridge.exe", StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine("Bridge 路径必须是 ChineseAiAtcBridge.exe 的绝对路径。");
            PrintUsage();
            return 64;
        }

        if (!File.Exists(bridgePath))
        {
            Console.Error.WriteLine("找不到指定的 ChineseAiAtcBridge.exe。");
            return 64;
        }

        int? durationSeconds = null;
        if (args.Length == 3)
        {
            if (args[1] != "--duration-seconds"
                || !int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
                || parsed is < 1 or > 86400)
            {
                PrintUsage();
                return 64;
            }

            durationSeconds = parsed;
        }

        AirportCatalog catalog;
        MsfsAirportMappingLedger ledger;
        try
        {
            var dataDirectory = Path.Combine(AppContext.BaseDirectory, "data");
            catalog = AirportCatalogJson.Deserialize(
                await File.ReadAllTextAsync(Path.Combine(dataDirectory, "airport-catalog.json")));
            ledger = MsfsAirportMappingLedgerJson.Deserialize(
                await File.ReadAllTextAsync(Path.Combine(dataDirectory, "msfs-airport-mapping.json")));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
            or JsonException or ArgumentException)
        {
            Console.Error.WriteLine($"无法加载随程序发布的机场目录/映射账本：{exception.Message}");
            return 65;
        }

        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localData))
            localData = AppContext.BaseDirectory;

        var reportDirectory = Path.Combine(localData, "ChineseAiAtcPro", "diagnostics");
        string reportPath;
        StreamWriter report;
        try
        {
            Directory.CreateDirectory(reportDirectory);
            var stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture);
            reportPath = Path.Combine(reportDirectory, $"bridge-runtime-{stamp}-{Guid.NewGuid():N}.jsonl");
            report = new StreamWriter(
                new FileStream(reportPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read),
                new UTF8Encoding(false))
            {
                AutoFlush = true
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"无法创建 Bridge 诊断报告：{exception.Message}");
            return 65;
        }

        using (report)
        using (var cancellation = new CancellationTokenSource())
        {
            ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                cancellation.Cancel();
            };

            var supervisor = new LiveAirportBridgeSupervisor(token =>
                new LiveAirportBridgeHost(bridgePath, catalog, ledger, currentScene: null, cancellation: token));

            var startedAt = Stopwatch.GetTimestamp();
            var startedAtUtc = DateTimeOffset.UtcNow;
            var seenProcesses = new HashSet<Guid>();
            var telemetryProcesses = new HashSet<Guid>();
            var connectedObserved = false;
            var telemetryObserved = false;
            var lastState = "";
            Guid? lastProcess = null;
            bool? lastConnected = null;
            bool? lastTelemetryFresh = null;
            var lastRestartCount = -1;
            string? lastFailure = null;
            Guid lastTelemetryProcess = Guid.Empty;
            ulong lastTelemetryGeneration = 0;
            ulong lastTelemetrySequence = 0;
            Guid lastWeatherProcess = Guid.Empty;
            ulong lastWeatherGeneration = 0;
            ulong lastWeatherSequence = 0;
            Guid lastTrafficProcess = Guid.Empty;
            uint lastTrafficRequest = 0;
            Guid lastMetarProcess = Guid.Empty;
            Guid lastMetarRequest = Guid.Empty;

            void Write(object value) => report.WriteLine(JsonSerializer.Serialize(value, JsonOptions));

            Console.WriteLine("Bridge 只读运行诊断已启动；按 Ctrl+C 停止。");
            Console.WriteLine("本模式不授予机场设施审核、不写 COM 频率，也不会关闭 MSFS。");
            Console.WriteLine($"诊断报告：{reportPath}");
            if (durationSeconds is { } seconds)
                Console.WriteLine($"本次观察时长：{seconds} 秒。");
            else
                Console.WriteLine("观察将持续运行，直到按 Ctrl+C。");

            Write(new
            {
                type = "monitorStarted",
                timestampUtc = startedAtUtc,
                bridgeExecutable = Path.GetFileName(bridgePath),
                mode = "read-only-no-scene-approval",
                durationSeconds
            });

            Console.CancelKeyPress += cancelHandler;
            try
            {
                while (!cancellation.IsCancellationRequested)
                {
                    var observations = (supervisor.CurrentSession as LiveAirportBridgeHost)?.CaptureDiagnosticSnapshot();
                    var state = supervisor.State.ToString();
                    var process = observations?.ProcessInstance;
                    var connected = observations?.IsConnected ?? false;
                    var telemetry = observations?.Telemetry;
                    var telemetryFresh = telemetry is not null;
                    var restartCount = supervisor.RestartCount;
                    var failure = supervisor.LastFailure;

                    if (process is { } processId)
                        seenProcesses.Add(processId);
                    if (connected)
                        connectedObserved = true;

                    if (state != lastState || process != lastProcess
                        || connected != lastConnected || telemetryFresh != lastTelemetryFresh
                        || restartCount != lastRestartCount || failure != lastFailure)
                    {
                        Write(new
                        {
                            type = "supervisorState",
                            timestampUtc = DateTimeOffset.UtcNow,
                            state,
                            processInstance = process,
                            simConnectConnected = connected,
                            telemetryFresh,
                            restartCount,
                            lastFailure = failure
                        });
                        Console.WriteLine(
                            $"[{DateTimeOffset.Now:HH:mm:ss}] 进程={state}；SimConnect={(connected ? "已连接" : "未确认")}；" +
                            $"遥测={(telemetryFresh ? "新鲜" : "无/过期")}；重启={restartCount}");

                        lastState = state;
                        lastProcess = process;
                        lastConnected = connected;
                        lastTelemetryFresh = telemetryFresh;
                        lastRestartCount = restartCount;
                        lastFailure = failure;
                    }

                    if (telemetry is not null
                        && (telemetry.ProcessInstance != lastTelemetryProcess
                            || telemetry.Generation != lastTelemetryGeneration
                            || telemetry.Sequence != lastTelemetrySequence))
                    {
                        using var payload = JsonDocument.Parse(telemetry.Json);
                        Write(new
                        {
                            type = "telemetryObserved",
                            timestampUtc = DateTimeOffset.UtcNow,
                            processInstance = telemetry.ProcessInstance,
                            generation = telemetry.Generation,
                            sequence = telemetry.Sequence,
                            payload = payload.RootElement
                        });
                        telemetryObserved = true;
                        telemetryProcesses.Add(telemetry.ProcessInstance);
                        lastTelemetryProcess = telemetry.ProcessInstance;
                        lastTelemetryGeneration = telemetry.Generation;
                        lastTelemetrySequence = telemetry.Sequence;
                    }

                    var weather = observations?.Weather;
                    if (weather is not null
                        && (weather.ProcessInstance != lastWeatherProcess
                            || weather.Generation != lastWeatherGeneration
                            || weather.Sequence != lastWeatherSequence))
                    {
                        Write(new { type = "weatherObserved", timestampUtc = DateTimeOffset.UtcNow, observation = weather });
                        lastWeatherProcess = weather.ProcessInstance;
                        lastWeatherGeneration = weather.Generation;
                        lastWeatherSequence = weather.Sequence;
                    }

                    var traffic = observations?.Traffic;
                    if (traffic is not null
                        && (traffic.ProcessInstance != lastTrafficProcess || traffic.RequestId != lastTrafficRequest))
                    {
                        Write(new { type = "trafficObserved", timestampUtc = DateTimeOffset.UtcNow, observation = traffic });
                        lastTrafficProcess = traffic.ProcessInstance;
                        lastTrafficRequest = traffic.RequestId;
                    }

                    var metar = observations?.Metar;
                    if (metar is not null
                        && (metar.ProcessInstance != lastMetarProcess || metar.RequestId != lastMetarRequest))
                    {
                        Write(new { type = "metarObserved", timestampUtc = DateTimeOffset.UtcNow, observation = metar });
                        lastMetarProcess = metar.ProcessInstance;
                        lastMetarRequest = metar.RequestId;
                    }

                    if (durationSeconds is { } limit
                        && Stopwatch.GetElapsedTime(startedAt) >= TimeSpan.FromSeconds(limit))
                        break;

                    try
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(250), cancellation.Token);
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                    {
                        break;
                    }
                }
            }
            finally
            {
                Console.CancelKeyPress -= cancelHandler;
                await supervisor.DisposeAsync();
            }

            var elapsedSeconds = Stopwatch.GetElapsedTime(startedAt).TotalSeconds;
            var summary = new
            {
                type = "monitorSummary",
                startedAtUtc,
                finishedAtUtc = DateTimeOffset.UtcNow,
                elapsedSeconds,
                simConnectConnectedObserved = connectedObserved,
                freshTelemetryObserved = telemetryObserved,
                bridgeProcessInstancesSeen = seenProcesses.Count,
                processInstancesWithTelemetry = telemetryProcesses.Count,
                bridgeProcessRestarts = supervisor.RestartCount,
                bridgeProcessRecoveryObserved = supervisor.RestartCount > 0 && telemetryProcesses.Count > 1,
                lastFailure = supervisor.LastFailure,
                evidenceStatus = telemetryObserved ? "simconnect_telemetry_observed" : "not_verified",
                reportPath
            };
            Write(summary);
            Console.WriteLine($"诊断结束：{(telemetryObserved ? "已观察到真实遥测" : "未观察到有效遥测")}。");
            Console.WriteLine($"报告已保存：{reportPath}");
            return telemetryObserved ? 0 : 2;
        }
    }

    private static void PrintUsage()
    {
        Console.WriteLine("用法：");
        Console.WriteLine("  dotnet run --project src/ChineseAiAtc.Demo -- bridge-monitor <ChineseAiAtcBridge.exe绝对路径>");
        Console.WriteLine("  dotnet run --project src/ChineseAiAtc.Demo -- bridge-monitor <ChineseAiAtcBridge.exe绝对路径> --duration-seconds <1-86400>");
        Console.WriteLine("该命令只读观察 SimConnect 连接与遥测，按 Ctrl+C 停止，并自动生成 JSONL 诊断报告。");
    }
}
