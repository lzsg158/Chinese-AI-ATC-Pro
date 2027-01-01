using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Playground;

/// <summary>无需模拟器的命令行演练台：中文通话、复诵、滑行、米制高度、区调、ATIS、CPDLC、特情。</summary>
internal static class Program
{
    private static readonly Dictionary<AtcStation, decimal> DemoFrequencies = new()
    {
        [AtcStation.ClearanceDelivery] = 121.600m,
        [AtcStation.Ground] = 121.900m,
        [AtcStation.Tower] = 118.100m,
        [AtcStation.Departure] = 125.075m,
        [AtcStation.Center] = 125.175m,
        [AtcStation.Approach] = 119.600m,
        [AtcStation.Apron] = 121.700m
    };

    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        if (args.Length > 0 && args[0] == "--selftest")
            return RunSelfCheck() ? 0 : 1;

        while (true)
        {
            Console.WriteLine();
            Console.WriteLine("===== 中文 ATC 移植功能演练台（无需模拟器） =====");
            Console.WriteLine("1 中文通话（AtcSession）");
            Console.WriteLine("2 复诵训练（四档严格度）");
            Console.WriteLine("3 滑行路线与场面进展");
            Console.WriteLine("4 米制 RVSM 高度层");
            Console.WriteLine("5 区调移交时间线（读取 data/real-atc-airspace.json）");
            Console.WriteLine("6 ATIS 中英双语示例");
            Console.WriteLine("7 CPDLC 会话演示");
            Console.WriteLine("8 特情导演演示");
            Console.WriteLine("9 指令监视与快捷回复（Mock 模拟器联动）");
            Console.WriteLine("10 呼号识别与区调扇区定位");
            Console.WriteLine("11 自检");
        Console.WriteLine("12 航班记录器（2Hz 采样与落地报告）");
        Console.WriteLine("13 着陆点评（G 值评分与离线点评）");
        Console.WriteLine("14 话音路由与指令卡提取");
        Console.WriteLine("15 英文意图解析（确定性，无模型）");
            Console.WriteLine("0 退出");
            Console.Write("选择: ");
            string? choice = Console.ReadLine();
            if (choice is null) break;

            switch (choice.Trim())
            {
                case "1": RunDialog(); break;
                case "2": RunReadback(); break;
                case "3": RunTaxi(); break;
                case "4": RunRvsm(); break;
                case "5": RunCenterTimeline(); break;
                case "6": RunAtis(); break;
                case "7": RunCpdlc(); break;
                case "8": RunEmergency(); break;
                case "9": RunMonitorDemo(); break;
                case "10": RunAirspaceDemo(); break;
                case "11": RunSelfCheck(); break;
                case "12": RunRecorderDemo(); break;
                case "13": RunLandingReviewDemo(); break;
                case "14": RunSpeechToolsDemo(); break;
                case "15": RunEnglishIntentDemo(); break;
                case "16": RunPortedExtensionsDemo(); break;
                case "0": return 0;
                default: Console.WriteLine("无效选择。"); break;
            }
        }

        return 0;
    }

    // ---------------------------------------------------------------- 1 中文通话
    private static void RunDialog()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        bool initialized = session.TrySetInitialFlightState(FlightPhase.Parked, AtcStation.ClearanceDelivery);
        Console.WriteLine(initialized
            ? "已建立会话：阶段 Parked，席位 放行（ClearanceDelivery），呼号 CCA1234。"
            : "初始化失败：会话不是全新状态。");
        Console.WriteLine("示例：申请推出 / 申请滑行 / 准备起飞 / 申请起飞 / 报告高度 / 申请落地。");
        Console.WriteLine("/handoff 转频移交到预期下一席位   /status 查看状态   回车返回。");

        while (true)
        {
            Console.Write("飞行员> ");
            string? line = Console.ReadLine();
            if (line is null || line.Trim().Length == 0) break;

            string text = line.Trim();
            if (text == "/status") { PrintStatus(session); continue; }

            if (text == "/handoff")
            {
                TryHandoff(session);
                continue;
            }

            AtcResponse response = session.ProcessPilotMessage(text);
            Console.WriteLine($"管制员[{response.Station}] ({response.RecognizedIntent}): {response.Text}");
            AdvancePhase(session, response.RecognizedIntent);
        }
    }

    private static void AdvancePhase(AtcSession session, AtcIntent intent)
    {
        FlightPhase current = session.CurrentFlightPhase;
        FlightPhase? next = (current, intent) switch
        {
            (FlightPhase.Parked, AtcIntent.RequestPushback) => FlightPhase.Pushback,
            (FlightPhase.Pushback, AtcIntent.RequestTaxi) => FlightPhase.Taxi,
            (FlightPhase.Taxi, AtcIntent.RequestTakeoff) => FlightPhase.Takeoff,
            (FlightPhase.Takeoff, AtcIntent.ReportAltitude) => FlightPhase.Climb,
            (FlightPhase.Climb, AtcIntent.ReportAltitude) => FlightPhase.Cruise,
            (FlightPhase.Cruise, AtcIntent.ReportAltitude) => FlightPhase.Descent,
            (FlightPhase.Descent, AtcIntent.RequestLanding) => FlightPhase.Approach,
            (FlightPhase.Approach, AtcIntent.RequestLanding) => FlightPhase.Landing,
            (FlightPhase.Landing, AtcIntent.RequestTaxi) => FlightPhase.Taxi,
            _ => null
        };

        if (next is null)
            return;

        FlightPhaseTransitionResult result = session.TryTransitionFlightPhase(current, next.Value);
        if (result.IsAccepted)
        {
            Console.WriteLine($"[阶段] {current} → {next.Value}");
            if (session.ExpectedNextStation is AtcStation expected && expected != session.ActiveStation)
                Console.WriteLine($"[移交] 预期下一席位 {expected}，输入 /handoff 演示切换频率。");
        }
        else
        {
            Console.WriteLine($"[阶段] {current} → {next.Value} 被拒绝：{result.Message}");
        }
    }

    private static void TryHandoff(AtcSession session)
    {
        AtcStation? target = session.ExpectedNextStation;
        if (target is null || target == AtcStation.Unknown)
        {
            Console.WriteLine("当前没有预期移交席位。");
            return;
        }

        decimal mhz = DemoFrequencies.TryGetValue(target.Value, out decimal value) ? value : 118.100m;
        var frequency = new FrequencyAssignment
        {
            FrequencyMHz = mhz,
            SpacingKHz = 25m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        };

        ControllerHandoffResult begin = session.TryBeginControllerHandoff(target.Value, frequency);
        Console.WriteLine($"[移交开始] {begin.Status}: {begin.Message}");
        if (!begin.IsAccepted || session.PendingHandoffStation != target.Value)
            return;

        ControllerHandoffResult confirm = session.TryConfirmControllerHandoff(target.Value, new RadioState
        {
            RadioUnit = RadioUnit.COM1,
            IsAvailable = true,
            ActiveFrequencyMHz = mhz,
            ObservedAt = DateTimeOffset.UtcNow,
            Detail = "Playground 演示频道"
        });
        Console.WriteLine($"[移交确认] {confirm.Status}: {confirm.Message}");
    }

    private static void PrintStatus(AtcSession session)
    {
        Console.WriteLine($"阶段={session.CurrentFlightPhase} 席位={session.ActiveStation} " +
                          $"预期下一席位={session.ExpectedNextStation?.ToString() ?? "无"} " +
                          $"呼号={session.Aircraft.Callsign}");
    }

    // ---------------------------------------------------------------- 2 复诵
    private static void RunReadback()
    {
        var evaluator = new ReadbackEvaluator();
        (string Label, ReadbackInstruction Instruction)[] cases =
        {
            ("起飞许可", new ReadbackInstruction { Callsign = "CCA1234", Runway = "36L", AltitudeFeet = 9000, HeadingDegrees = 90, SpeedKnots = 180 }),
            ("滑行许可", new ReadbackInstruction { Callsign = "CCA1234", TaxiRoute = "A B", HoldShortPoint = "36L" }),
            ("进近指令", new ReadbackInstruction { Callsign = "CCA1234", Runway = "18R", AltitudeFeet = 6000, SpeedKnots = 210 })
        };

        var strictness = ReadbackStrictness.Standard;
        int index = 0;
        Console.WriteLine("输入复诵文本进行判定；/严格 /标准 /宽松 /确认 切换严格度；/换题 切换示例；回车返回。");

        while (true)
        {
            var item = cases[index];
            Console.WriteLine();
            Console.WriteLine($"示例[{index + 1}/{cases.Length}] {item.Label}（严格度 {strictness}）：{ReadbackEvaluator.DescribeInstruction(item.Instruction)}");
            Console.Write("复诵> ");
            string? line = Console.ReadLine();
            if (line is null || line.Trim().Length == 0) break;

            string text = line.Trim();
            if (text.StartsWith("/"))
            {
                switch (text)
                {
                    case "/严格": strictness = ReadbackStrictness.Strict; Console.WriteLine("严格度：Strict"); continue;
                    case "/标准": strictness = ReadbackStrictness.Standard; Console.WriteLine("严格度：Standard"); continue;
                    case "/宽松": strictness = ReadbackStrictness.Relaxed; Console.WriteLine("严格度：Relaxed"); continue;
                    case "/确认": strictness = ReadbackStrictness.Confirm; Console.WriteLine("严格度：Confirm（近音需确认）"); continue;
                    case "/换题": index = (index + 1) % cases.Length; continue;
                    default: Console.WriteLine("未知命令。"); continue;
                }
            }

            ReadbackEvaluation evaluation = evaluator.Evaluate(item.Instruction, text, strictness);
            Console.WriteLine($"状态={evaluation.Status} 通过={evaluation.IsAccepted} 需确认={evaluation.NeedsConfirmation}");
            foreach (ReadbackItemResult r in evaluation.Items)
            {
                string mark = r.Outcome switch
                {
                    ReadbackItemOutcome.Correct => "✔",
                    ReadbackItemOutcome.Incorrect => "✘",
                    ReadbackItemOutcome.Missing => "…",
                    _ => "-"
                };
                Console.WriteLine($"  {mark} {r.Label}: 期望={r.Expected} 听到={r.Heard} 关键={r.IsCritical} 需确认={r.NeedsConfirmation}");
            }

            if (!string.IsNullOrWhiteSpace(evaluation.CorrectionText))
                Console.WriteLine($"纠正：{evaluation.CorrectionText}");
        }
    }

    // ---------------------------------------------------------------- 3 滑行
    private static (List<TaxiGraphNode> Nodes, List<TaxiGraphEdgeInput> Edges, TaxiGraphRouter Router) BuildDemoTaxi()
    {
        const double lat0 = 40.0801;
        const double lon0 = 116.5846;
        var nodes = new List<TaxiGraphNode>
        {
            new() { Id = "G1", Latitude = lat0, Longitude = lon0, Usage = "parking", StandName = "B12" },
            new() { Id = "N1", Latitude = lat0, Longitude = lon0 + 0.002 },
            new() { Id = "N2", Latitude = lat0, Longitude = lon0 + 0.004 },
            new() { Id = "N3", Latitude = lat0, Longitude = lon0 + 0.006 },
            new() { Id = "H1", Latitude = lat0, Longitude = lon0 + 0.008 },
            new() { Id = "R1", Latitude = lat0, Longitude = lon0 + 0.010 },
            new() { Id = "N4", Latitude = lat0 + 0.002, Longitude = lon0 + 0.004 },
            new() { Id = "N5", Latitude = lat0 - 0.002, Longitude = lon0 + 0.004 }
        };
        var edges = new List<TaxiGraphEdgeInput>
        {
            new() { From = "G1", To = "N1", Name = "A", DistanceMeters = 220, WidthMeters = 23 },
            new() { From = "N1", To = "N2", Name = "A", DistanceMeters = 220, WidthMeters = 23 },
            new() { From = "N2", To = "N3", Name = "B", DistanceMeters = 220, WidthMeters = 23 },
            new() { From = "N3", To = "H1", Name = "B", DistanceMeters = 220, WidthMeters = 23 },
            new() { From = "H1", To = "R1", Name = "36L/18R", Kind = "runway", DistanceMeters = 220 },
            new() { From = "N2", To = "N4", Name = "C", DistanceMeters = 220, WidthMeters = 23 },
            new() { From = "N2", To = "N5", Name = "D", DistanceMeters = 220, WidthMeters = 23 }
        };
        var router = new TaxiGraphRouter();
        router.LoadAirport("ZBAA", nodes, edges);
        return (nodes, edges, router);
    }

    private static void RunTaxi()
    {
        var demo = BuildDemoTaxi();
        TaxiRouteResult? route = demo.Router.SuggestRoute(new TaxiRouteQuery
        {
            AirportIcao = "ZBAA",
            Latitude = demo.Nodes[0].Latitude,
            Longitude = demo.Nodes[0].Longitude,
            PreferredRunways = new[] { "36L" },
            AircraftSize = "medium"
        });

        if (route is null)
        {
            Console.WriteLine("未找到滑行路线。");
            return;
        }

        Console.WriteLine($"路线: {string.Join(" → ", route.Path)}");
        Console.WriteLine($"滑行道: {string.Join(" ", route.Taxiways)}  目标跑道: {route.TargetRunway}  " +
                          $"距离: {route.DistanceMeters:F0} m  代价: {route.Cost:F0}  跑道穿越: {route.RunwayCrossings}");

        foreach (string nodeId in route.Path)
        {
            TaxiGraphNode node = demo.Nodes.First(n => n.Id == nodeId);
            TaxiRouteProgress progress = TaxiSurfaceAdvisor.Analyze(demo.Nodes, demo.Edges, route, node.Latitude, node.Longitude);
            Console.WriteLine($"位置 {nodeId}: 在路线上={progress.IsOnRoute} 当前={progress.CurrentTaxiway ?? "-"} " +
                              $"下一={progress.NextTaxiway ?? "-"} 转弯={progress.NextTurn?.ToString() ?? "-"} " +
                              $"下一指令={progress.DistanceToNextInstructionMeters:F0} m 剩余={progress.RemainingDistanceMeters:F0} m " +
                              $"到达={progress.IsAtDestination} 等待点接近={progress.IsApproachingHoldShort}");
        }
    }

    // ---------------------------------------------------------------- 4 米制高度层
    private static void RunRvsm()
    {
        Console.WriteLine($"东向 (090): {string.Join(" ", ChinaRvsmLevels.LevelsForTrack(90))} m");
        Console.WriteLine($"西向 (270): {string.Join(" ", ChinaRvsmLevels.LevelsForTrack(270))} m");
        Console.WriteLine("输入高度（如 8900米 / M8900 / FL291 / 29100ft），回车返回：");

        string? line = Console.ReadLine();
        if (line is null || line.Trim().Length == 0) return;

        MetricAltitude? parsed = ChinaRvsmLevels.ParseAltitudeString(line.Trim());
        if (parsed is null)
        {
            Console.WriteLine("无法识别该高度。");
            return;
        }

        Console.WriteLine($"米={parsed.Metres?.ToString() ?? "未知"} 英尺={parsed.Feet?.ToString() ?? "未知"} " +
                          $"米制={parsed.IsMetric} CAAC={parsed.ToCaacString()}");
        if (parsed.Metres is int metres)
            Console.WriteLine($"航向 090 最近高度层: {ChinaRvsmLevels.NearestLevel(metres, 90)} m");
    }

    // ---------------------------------------------------------------- 5 区调时间线
    private static void RunCenterTimeline()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "data", "real-atc-airspace.json");
        if (!File.Exists(path))
        {
            Console.WriteLine($"找不到数据文件：{path}");
            return;
        }

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement root = doc.RootElement;

        var unitNames = new Dictionary<string, string>();
        foreach (JsonElement unit in root.GetProperty("units").EnumerateArray())
        {
            string? id = unit.GetProperty("id").GetString();
            string? name = unit.TryGetProperty("realName", out JsonElement realName) ? realName.GetString() : null;
            if (id is not null)
                unitNames[id] = name ?? id;
        }

        var frequencies = new Dictionary<string, (double Mhz, string Role)>();
        foreach (JsonElement freq in root.GetProperty("frequencies").EnumerateArray())
        {
            string? id = freq.GetProperty("id").GetString();
            double mhz = freq.GetProperty("frequencyMHz").GetDouble();
            string role = freq.TryGetProperty("role", out JsonElement roleElement) ? roleElement.GetString() ?? string.Empty : string.Empty;
            if (id is not null)
                frequencies[id] = (mhz, role);
        }

        var segments = new Dictionary<string, (string UnitId, string FrequencyId)>();
        foreach (JsonElement segment in root.GetProperty("segments").EnumerateArray())
        {
            string? id = segment.GetProperty("id").GetString();
            if (id is not null)
                segments[id] = (
                    segment.TryGetProperty("unitId", out JsonElement unitId) ? unitId.GetString() ?? string.Empty : string.Empty,
                    segment.GetProperty("frequencyId").GetString() ?? string.Empty);
        }

        foreach (JsonElement route in root.GetProperty("routes").EnumerateArray())
        {
            string routeId = route.GetProperty("id").GetString() ?? "ROUTE";
            var sectors = new List<HandoffSector>();
            foreach (JsonElement segmentIdElement in route.GetProperty("segmentIds").EnumerateArray())
            {
                string segmentId = segmentIdElement.GetString() ?? string.Empty;
                if (!segments.TryGetValue(segmentId, out var segmentRef))
                    continue;
                if (!frequencies.TryGetValue(segmentRef.FrequencyId, out var frequency))
                    continue;

                var sector = new HandoffSector
                {
                    UnitName = unitNames.GetValueOrDefault(segmentRef.UnitId, segmentId),
                    FrequencyMHz = frequency.Mhz,
                    Role = frequency.Role,
                    PlannedSeconds = frequency.Role switch
                    {
                        "clearance" => 420,
                        "ground" => 600,
                        "tower" => 420,
                        "departure" => 600,
                        "area" => 900,
                        "approach" => 600,
                        _ => 600
                    }
                };
                sectors.Add(sector);
            }

            Console.WriteLine();
            Console.WriteLine($"== {routeId}：{sectors.Count} 个席位段");
            var planner = new CenterHandoffPlanner();
            HandoffPlan plan = planner.Plan("CCA1234", sectors);
            foreach (HandoffEvent e in plan.Events)
            {
                Console.WriteLine($"[{e.AtSeconds,6:F0}s] {CenterHandoffPlanner.EventKindName(e.Kind)} {e.UnitName} " +
                                  $"{CenterHandoffPlanner.FormatFrequency(e.FrequencyMHz)} {e.Text}");
            }

            if (plan.SkippedUnits.Count > 0)
                Console.WriteLine($"跳过: {string.Join(", ", plan.SkippedUnits)}");
        }

        Console.WriteLine();
        Console.WriteLine("按任意键继续...");
        Console.ReadLine();
    }

    // ---------------------------------------------------------------- 6 ATIS
    private static void RunAtis()
    {
        var input = new AtisWeatherInput
        {
            AirportName = "北京首都",
            Icao = "ZBAA",
            InformationLetter = 'A',
            ObservationTimeUtc = "0800",
            WindDirectionDegrees = 180,
            WindSpeedMetersPerSecond = 5,
            VisibilityMeters = 9999,
            CloudSummary = "少云",
            CloudSummaryEnglish = "few",
            TemperatureCelsius = 12,
            DewPointCelsius = 4,
            QnhHectopascals = 1018,
            ActiveRunway = "36L",
            HoldingPoint = "B12"
        };

        AtisTextResult result = AtisTextGenerator.Generate(input);
        Console.WriteLine($"情报通播 {result.LetterWord}");
        Console.WriteLine(result.ChineseText);
        Console.WriteLine();
        Console.WriteLine(result.EnglishText);
        Console.WriteLine();
        Console.WriteLine("按任意键继续...");
        Console.ReadLine();
    }

    // ---------------------------------------------------------------- 7 CPDLC
    private static void RunCpdlc()
    {
        var manager = new CpdlcSessionManager();
        Console.WriteLine("CPDLC 演示：/logon ZBPE、/uplink 文本、/respond MRN WILCO、/history、/prompt、直接输入=自由下行、回车返回。");

        while (true)
        {
            Console.Write("cpdlc> ");
            string? line = Console.ReadLine();
            if (line is null || line.Trim().Length == 0) break;

            string text = line.Trim();
            if (text.StartsWith("/logon ", StringComparison.OrdinalIgnoreCase))
            {
                int mrn = manager.Logon(text[7..]);
                Console.WriteLine($"已登录 {manager.LoggedOnTo}，下行 MRN={mrn}");
            }
            else if (text.StartsWith("/uplink ", StringComparison.OrdinalIgnoreCase))
            {
                CpdlcMessage uplink = manager.ReceiveUplink(text[8..]);
                Console.WriteLine($"上行 MRN={uplink.Mrn} 状态={uplink.Status} 回应下行={uplink.ResponseMrn}");
            }
            else if (text.StartsWith("/respond ", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 3 && int.TryParse(parts[1], out int mrn))
                {
                    int? newMrn = manager.PilotRespond(mrn, parts[2]);
                    Console.WriteLine(newMrn.HasValue ? $"已应答，新下行 MRN={newMrn}" : "应答失败：未知 MRN 或非法响应。");
                }
                else
                {
                    Console.WriteLine("用法：/respond <mrn> WILCO");
                }
            }
            else if (text.Equals("/history", StringComparison.OrdinalIgnoreCase))
            {
                foreach (CpdlcMessage message in manager.GetHistory())
                    Console.WriteLine($"#{message.Mrn} {message.Direction} [{message.Status}] {message.Text}");
            }
            else if (text.Equals("/prompt", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine(manager.BuildPromptBlock());
            }
            else
            {
                int mrn = manager.SendFreeText(text);
                Console.WriteLine($"下行 MRN={mrn} 已发送。");
            }
        }
    }

    // ---------------------------------------------------------------- 8 特情
    private static void RunEmergency()
    {
        var director = new EmergencyDirector(EmergencyLevel.High, random: new Random(20270101));
        var airborne = new EmergencySnapshot { OnGround = false, AltitudeFeet = 30000, AirspeedKnots = 450 };
        Console.WriteLine("特情导演：/level none|low|medium|high、/air、/ground、/manual <type>、/clear、回车返回。");

        while (true)
        {
            Console.Write("emerg> ");
            string? line = Console.ReadLine();
            if (line is null || line.Trim().Length == 0) break;

            string text = line.Trim();
            if (text.StartsWith("/level ", StringComparison.OrdinalIgnoreCase))
            {
                if (Enum.TryParse(text[7..].Trim(), true, out EmergencyLevel level))
                {
                    director.Level = level;
                    director.MinInterval = EmergencyDirector.DefaultMinInterval(level);
                    Console.WriteLine($"档位={level}");
                }
                else
                {
                    Console.WriteLine("无效档位。");
                }
            }
            else if (text.Equals("/air", StringComparison.OrdinalIgnoreCase))
            {
                PrintTrigger(director.Evaluate(airborne));
            }
            else if (text.Equals("/ground", StringComparison.OrdinalIgnoreCase))
            {
                PrintTrigger(director.Evaluate(new EmergencySnapshot { OnGround = true, AltitudeFeet = 0, AirspeedKnots = 0 }));
            }
            else if (text.StartsWith("/manual ", StringComparison.OrdinalIgnoreCase))
            {
                string name = text[8..].Trim();
                if (Enum.TryParse(name.Replace("_", ""), true, out EmergencyType type))
                    PrintTrigger(director.ManualTrigger(type));
                else
                    Console.WriteLine("无效类型。可选：EngineFire/EngineFailure/GearStuck/HydraulicFailure/ElectricalFailure/BirdStrike");
            }
            else if (text.Equals("/clear", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine(director.Clear() ? "已清除。" : "当前没有活跃特情。");
            }
            else
            {
                Console.WriteLine("未知命令。");
            }
        }
    }

    private static void PrintTrigger(EmergencyTrigger? trigger)
    {
        if (trigger is null)
        {
            Console.WriteLine("未触发。");
            return;
        }

        Console.WriteLine($"[特情] {trigger.Type} 告警={trigger.AlertMessage}");
        Console.WriteLine($"       模拟器事件={trigger.SimulatorEvent} 声音={trigger.WarningSound}");
        Console.WriteLine($"       ATC 提示={trigger.AtcPrompt}");
    }

    // ---------------------------------------------------------------- 9 指令监视与快捷回复
    private static void RunMonitorDemo()
    {
        var feed = new MockSimulatorFeed("CCA1234");
        for (int i = 0; i < 6; i++) feed.AdvanceStage(); // 停机位→推出→滑行→等待点→进跑道→起飞滑跑→爬升
        feed.Step(TimeSpan.FromSeconds(30));
        AircraftSnapshot snapshot = feed.ToSnapshot();
        Console.WriteLine($"Mock：{snapshot.Callsign} 阶段={feed.Stage} 高度={snapshot.AltitudeFeet:0} ft 空速={snapshot.IndicatedAirspeedKnots:0} kt 地面={snapshot.IsOnGround}");
        Console.WriteLine($"COM1={feed.State.Com1ActiveMHz:0.000} 目标高度={feed.State.TargetAltitudeFeet:0} ft");

        var monitor = new AtcInstructionMonitor();
        monitor.UpdateInstruction("Climb and maintain 9000 feet, contact tower 118.100", feed.Timestamp);
        var telemetry = new AtcMonitorTelemetry
        {
            IsOnGround = snapshot.IsOnGround,
            AltitudeFeet = snapshot.AltitudeFeet,
            IndicatedAirspeedKnots = snapshot.IndicatedAirspeedKnots ?? 0,
            HeadingDegrees = snapshot.HeadingDegrees,
            VerticalSpeedFpm = snapshot.VerticalSpeedFpm,
            Com1FrequencyMHz = (double)feed.State.Com1ActiveMHz,
            Latitude = snapshot.Latitude,
            Longitude = snapshot.Longitude
        };
        AtcMonitorIssue? issue = monitor.Evaluate(telemetry, "Tower", feed.Timestamp.AddSeconds(60));
        Console.WriteLine(issue is null ? "指令监视：未发现偏差" : $"指令监视提示：{issue.Type}（{issue.Detail}）");

        var quick = new QuickReplyEngine();
        QuickReplyRenderResult? reply = quick.Render(
            "readback_correct",
            new Dictionary<string, string?> { ["callsign"] = snapshot.Callsign },
            "zh");
        Console.WriteLine(reply is null ? "快速回复：模板不存在" : $"快速回复：{reply.Text}");
        QuickReplyRenderResult? matched = quick.AutoMatch(
            "收到，明白", "Tower", new Dictionary<string, string?> { ["callsign"] = snapshot.Callsign });
        Console.WriteLine(matched is null ? "自动匹配：无" : $"自动匹配：{matched.Text}");

        var chatter = new BackgroundChatterService(random: new Random(7));
        ChatterLine? chatterLine = chatter.Generate(
            snapshot.Callsign, "TAXIING", "TAKEOFF_ROLL", new Dictionary<string, string> { ["rwy"] = "36L" });
        Console.WriteLine(chatterLine is null ? "背景通话：无" : $"背景通话（{chatterLine.NewState}）：{chatterLine.Text}");

        var evaluator = new ReadbackEvaluator();
        var instruction = new ReadbackInstruction { Callsign = snapshot.Callsign, AltitudeFeet = 9000, Runway = "36L" };
        foreach (ReadbackStrictness strictness in new[] { ReadbackStrictness.Strict, ReadbackStrictness.Standard, ReadbackStrictness.Relaxed, ReadbackStrictness.Confirm })
        {
            ReadbackEvaluation evaluation = evaluator.Evaluate(instruction, "CCA1234 跑道36L 高度9000英尺", strictness);
            Console.WriteLine($"复诵[{strictness}]：{evaluation.Status}，接受={evaluation.IsAccepted}");
        }
    }

    // ---------------------------------------------------------------- 10 呼号与区调扇区
    private static void RunAirspaceDemo()
    {
        var sectors = new[]
        {
            new CenterSector
            {
                Id = "DEMO-ZBPE-01",
                UnitId = "ZBPE",
                DisplayName = "北京区调 01（自绘演示）",
                FrequencyMHz = 125.175,
                FloorM = 6000,
                CeilingM = 12500,
                Rings = new[] { (IReadOnlyList<CenterGeoPoint>)new[]
                {
                    new CenterGeoPoint { Latitude = 39.0, Longitude = 115.0 },
                    new CenterGeoPoint { Latitude = 41.0, Longitude = 115.0 },
                    new CenterGeoPoint { Latitude = 41.0, Longitude = 117.5 },
                    new CenterGeoPoint { Latitude = 39.0, Longitude = 117.5 }
                } },
                Verified = false
            },
            new CenterSector
            {
                Id = "DEMO-ZBPE-02",
                UnitId = "ZBPE",
                DisplayName = "北京区调 02（自绘演示）",
                FrequencyMHz = 125.350,
                FloorM = 6000,
                CeilingM = 12500,
                Rings = new[] { (IReadOnlyList<CenterGeoPoint>)new[]
                {
                    new CenterGeoPoint { Latitude = 39.0, Longitude = 117.5 },
                    new CenterGeoPoint { Latitude = 41.0, Longitude = 117.5 },
                    new CenterGeoPoint { Latitude = 41.0, Longitude = 119.5 },
                    new CenterGeoPoint { Latitude = 39.0, Longitude = 119.5 }
                } },
                Verified = false
            }
        };

        IReadOnlyList<CenterAirspaceValidationFinding> findings = CenterAirspaceValidator.Validate(sectors);
        Console.WriteLine(findings.Count == 0 ? "扇区数据校验：通过" : $"扇区数据校验：{findings.Count} 项问题");
        foreach (var finding in findings) Console.WriteLine($"  {finding.Code} {finding.SectorId}: {finding.Message}");

        var locator = new CenterSectorLocator(sectors);
        foreach (var probe in new[] { (40.0, 116.2, 10000d), (40.0, 118.3, 10000d), (40.0, 116.2, 4000d) })
        {
            CenterSector? hit = locator.Locate(probe.Item1, probe.Item2, probe.Item3);
            Console.WriteLine(hit is null
                ? $"({probe.Item1}, {probe.Item2}, {probe.Item3:0} m) → 未识别"
                : $"({probe.Item1}, {probe.Item2}, {probe.Item3:0} m) → {hit.DisplayName} {hit.FrequencyMHz:0.000} MHz");
        }

        Console.WriteLine();
        Console.WriteLine("呼号比对：");
        foreach (var (heard, expected) in new[] { ("CCA1234", "CCA1234"), ("CCA1235", "CCA1234"), ("国航1234", "CCA1234"), ("CSN3321", "CCA1234"), ("", "CCA1234") })
        {
            Console.WriteLine($"  听到「{heard}」期望「{expected}」→ {CallsignMatcher.Compare(heard, expected)}");
        }
    }

    // ---------------------------------------------------------------- 11 自检
    // ---------------------------------------------------------------- 12 航班记录器
    private static void RunRecorderDemo()
    {
        var recorder = new FlightDataRecorder(clock: () => new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0, AirspeedKnots = 50 });
        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 30, IsOnGround = false, AltitudeFeet = 10000, AirspeedKnots = 250, VerticalSpeedFpm = 100 });
        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 61, IsOnGround = true, AltitudeFeet = 20, AirspeedKnots = 120, GForce = 1.2, VerticalSpeedFpm = -600 });
        recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 63, IsOnGround = true, AltitudeFeet = 20, AirspeedKnots = 0, ParkingBrakeSet = true });

        LandingCapture? landing = recorder.Landing;
        Console.WriteLine(landing is null
            ? "落地：未检测到"
            : $"落地：G {landing.GForce:0.00}，垂速 {landing.VerticalSpeedFpm} fpm，速度 {landing.TouchdownSpeedKnots:0} kt，弹跳 {landing.Bounces}，乘客反应 {landing.Reaction}");
        FlightRecorderReport? report = recorder.LastReport;
        Console.WriteLine(report is null
            ? "报告：未生成（飞行不足 1 分钟或尚未关车）"
            : $"报告 {report.ReportId}：时长 {report.DurationMinutes} 分钟，最大高度 {report.MaxAltitudeFeet:0} ft，最大速度 {report.MaxAirspeedKnots:0} kt，最大垂速 {report.MaxVerticalSpeedFpm:0} fpm，采样 {report.DataPoints}");
        FlightStats stats = recorder.ComputeStats();
        Console.WriteLine($"统计：记录 {stats.TotalRecords} 条，空中 {stats.AirborneTimeSeconds:0.0} 秒，平均油耗 {stats.AvgFuelFlowPph:0} pph");
    }

    // ---------------------------------------------------------------- 13 着陆点评
    private static void RunLandingReviewDemo()
    {
        var landing = new LandingCapture
        {
            GForce = 1.15, Bounces = 0, TouchdownSpeedKnots = 128,
            HeadingStabilityDegrees = 1.8, Flaps = 1.0, VerticalSpeedFpm = -160
        };
        LandingReview review = new LandingReviewService(new Random(1)).GenerateQuickReview(landing);
        Console.WriteLine($"评分：{review.Score}（{review.GradeDescription}），G {review.GForce:0.00}，速度 {review.TouchdownSpeedKnots:0} kt");
        Console.WriteLine($"点评：{review.Comment}");
        Console.WriteLine("问题：" + string.Join("；", review.Issues));
    }

    // ---------------------------------------------------------------- 14 话音路由与指令卡
    private static void RunSpeechToolsDemo()
    {
        var router = new AtcSpeechRouter();
        foreach (string line in new[]
        {
            "request taxi", "with information A", "hold short runway 36L",
            "mayday mayday mayday", "passing 5000", "banana"
        })
        {
            AtcRoutingResult routed = router.Route(line);
            Console.WriteLine($"[{routed.Mode}] {routed.Intent} | {line} -> {routed.NormalizedText} {routed.Reply}");
            if (routed.Entities is { } e)
            {
                Console.WriteLine($"   ATIS={e.Atis ?? "-"} ALT={e.Altitude ?? "-"} RWY={e.Runway ?? "-"} hold={e.HoldShort}");
            }
        }

        string instruction = "climb to M840, fly heading 270, contact departure 125.175, taxi to runway 36L via A B12 hold short runway 36L";
        Console.WriteLine($"指令：{instruction}");
        foreach (AtcInstructionCard card in AtcInstructionExtractor.Extract(instruction))
        {
            Console.WriteLine($"   {card.Type} {card.Value} ({card.Label})");
        }
    }

    // ---------------------------------------------------------------- 15 英文意图解析
    private static void RunEnglishIntentDemo()
    {
        var parser = new EnglishPilotIntentParser();
        foreach (string line in new[]
        {
            "ready for departure runway 36 left",
            "request taxi via alpha bravo hold short runway 18",
            "cleared to land runway 36 left",
            "contact departure 125.175",
            "mayday mayday engine fire",
            "banana split"
        })
        {
            EnglishPilotIntentResult result = parser.Parse(line, "CCA1234");
            Console.WriteLine($"{line} -> {result.Type} ({result.Confidence:0.00}) 呼号={result.Callsign ?? "-"}");
            if (result.Entities.Taxiways.Count > 0)
            {
                Console.WriteLine($"   滑行={string.Join(",", result.Entities.Taxiways)} 跑道={result.Entities.Runway ?? "-"} 高度={result.Entities.AltitudeFeet?.ToString() ?? "-"} 频率={result.Entities.FrequencyMHz?.ToString() ?? "-"}");
            }
        }
    }

    // ---------------------------------------------------------------- 16 外推模块综合演练
    private static void RunPortedExtensionsDemo()
    {
        DateTimeOffset now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Console.WriteLine("== 区调检查应答（ICAO 风格） ==");
        Console.WriteLine(CenterCheckInResponder.Respond("CCA1234", 10100, 10000, CenterCheckInStyle.Icao).Text);

        Console.WriteLine("== 话术方言转换 ==");
        Console.WriteLine(PhraseologyDialectRenderer.RenderFor(PhraseologyDialect.Icao, "altimeter", "CCA1234", "1018"));
        Console.WriteLine(PhraseologyDialectRenderer.RenderFor(PhraseologyDialect.Faa, "altimeter", "CCA1234", "1018"));

        Console.WriteLine("== 个人关键字与口语整理 ==");
        var vocabulary = new PersonalKeywordVocabulary();
        vocabulary.AddCorrection("got it", "roger");
        Console.WriteLine(new DisfluencyFilter().Filter("CCA1234, um, request, request taxi").Text);
        Console.WriteLine(vocabulary.Normalize("um yes runway 36"));

        Console.WriteLine("== 等待航线与 VFR 起落航线 ==");
        HoldEntryPlan entry = HoldPatternEngine.Plan(
            new HoldingPatternSpec { FixName = "DUMET", InboundCourseDegrees = 300, Turns = HoldTurnDirection.Right }, 250);
        Console.WriteLine($"进场航向 250 → {entry.Entry}（{entry.DescriptionZh}），入航航向 {entry.EntryHeadingDegrees}");
        VfrCircuitPlan circuit = VfrCircuitPlanner.Plan(new VfrCircuitSpec { AirportIcao = "ZBAA", RunwayDesignator = "36L" });
        foreach (VfrCircuitLegInstruction leg in circuit.Legs)
            Console.WriteLine($"  {leg.Leg} {leg.HeadingDegrees}° {leg.TargetAltitudeFeet}ft — {leg.InstructionZh}");

        Console.WriteLine("== 副驾告警 ==");
        foreach (CopilotCallout callout in CopilotCalloutEngine.Evaluate(new CopilotCalloutInput
                 {
                     AltitudeFeet = 3200, TargetAltitudeFeet = 3000, VerticalSpeedFpm = -1500,
                     IsOnGround = false, FlightPhase = "approach", RadioAltitudeFeet = 900, GearDown = false
                 }))
            Console.WriteLine($"  [{callout.Severity}] {callout.TextZh}");

        Console.WriteLine("== 区调席位命名 ==");
        Console.WriteLine(CenterSectorNaming.Resolve(40.0, 116.6, new[]
        {
            new CenterNamedAirport { Icao = "ZBAA", Name = "北京首都", Latitude = 40.08, Longitude = 116.58, LongestRunwayMeters = 3800 }
        })?.SuggestedName);

        Console.WriteLine("== AI 流量状态与频率目录 ==");
        var tracker = new AiTrafficStateTracker();
        tracker.Update(new TrafficAircraftUpdate { Callsign = "CCA1234", Latitude = 40, Longitude = 116, OnGround = false, AltitudeFeet = 2000, AirspeedKnots = 150, VerticalSpeedFpm = -600 }, now);
        AiTrafficStateChange? change = tracker.Update(new TrafficAircraftUpdate { Callsign = "CCA1234", Latitude = 40, Longitude = 116, OnGround = false, AltitudeFeet = 2000, AirspeedKnots = 150, VerticalSpeedFpm = -600 }, now.AddSeconds(3));
        Console.WriteLine($"  CCA1234 → {(change is null ? "无变化" : change.To.ToString())}，语音 {AiTrafficStateTracker.AssignVoice("CCA1234")}，应答机 {AiTrafficStateTracker.ModeSIdForCallsign("CCA1234")}");

        Console.WriteLine("== 摇杆 PTT 绑定 ==");
        var monitor = new JoystickPushToTalkMonitor();
        monitor.Configure(new JoystickButtonBinding(1, "Stick", 0), enabled: true);
        Console.WriteLine($"  按下={monitor.OnButtonState(1, 0, true)} 松开={monitor.OnButtonState(1, 0, false)}");

        Console.WriteLine("== 回放时间线 ==");
        ReplayTimeline timeline = new ReplayTimelineBuilder().Build("演示回放", new[]
        {
            new ReplayTimelineEvent { TimestampUtc = now, Kind = ReplayTimelineEventKind.PilotCall, Speaker = "CCA1234", Text = "请求滑行", Station = "Ground" },
            new ReplayTimelineEvent { TimestampUtc = now.AddSeconds(20), Kind = ReplayTimelineEventKind.ControllerInstruction, Speaker = "Ground", Text = "CCA1234 taxi to runway 36L", Station = "Ground" }
        }, "CCA1234");
        Console.WriteLine(timeline.ShareText);
        Console.WriteLine();
    }

    private static bool RunSelfCheck()
    {
        var results = new List<(string Name, Func<bool> Test)>
        {
            ("复诵评估器", () =>
            {
                ReadbackEvaluation evaluation = new ReadbackEvaluator().Evaluate(
                    new ReadbackInstruction { Callsign = "CCA1234", Runway = "36L", AltitudeFeet = 9000 },
                    "CCA1234 跑道36L 高度9000英尺");
                return evaluation.IsAccepted;
            }),
            ("滑行寻路", () =>
            {
                var demo = BuildDemoTaxi();
                TaxiRouteResult? route = demo.Router.SuggestRoute(new TaxiRouteQuery
                {
                    AirportIcao = "ZBAA",
                    Latitude = demo.Nodes[0].Latitude,
                    Longitude = demo.Nodes[0].Longitude,
                    PreferredRunways = new[] { "36L" }
                });
                return route is not null && route.Path.Count > 0 && route.Path.Contains("H1");
            }),
            ("米制高度层", () => ChinaRvsmLevels.LevelsForTrack(90).Contains(8900) && ChinaRvsmLevels.ParseAltitudeString("8900米")?.Metres == 8900),
            ("区调进入退出", () =>
            {
                CenterPhaseGateResult exit = CenterPhaseGate.Evaluate(20000, -400, 35000);
                CenterPhaseGateResult enter = CenterPhaseGate.Evaluate(20000, 0, 35000);
                return exit.ShouldExitCenter && enter.ShouldContactCenter;
            }),
            ("区调移交计划", () =>
            {
                HandoffPlan plan = new CenterHandoffPlanner().Plan("CCA1234", new[]
                {
                    new HandoffSector { UnitName = "U1", FrequencyMHz = 125.175, PlannedSeconds = 600 },
                    new HandoffSector { UnitName = "U2", FrequencyMHz = 125.350, PlannedSeconds = 900 }
                });
                return plan.Events.Count > 0;
            }),
            ("ATIS 生成", () =>
            {
                string text = AtisTextGenerator.Generate(new AtisWeatherInput
                {
                    AirportName = "北京首都",
                    Icao = "ZBAA",
                    InformationLetter = 'A',
                    VisibilityMeters = 9999,
                    QnhHectopascals = 1018,
                    ActiveRunway = "36L"
                }).ChineseText;
                return text.Contains("情报通播") && text.Contains("修正海压");
            }),
            ("CPDLC 会话", () =>
            {
                var manager = new CpdlcSessionManager();
                int mrn = manager.Logon("ZBPE");
                CpdlcMessage uplink = manager.ReceiveUplink("CLIMB TO FL350 [MRN/1]");
                return mrn == 1 && uplink.ResponseMrn == 1 && manager.GetPending().Count == 0;
            }),
            ("特情导演", () => new EmergencyDirector(EmergencyLevel.Low).ManualTrigger(EmergencyType.GearStuck) is not null),
            ("话术校验", () =>
            {
                var facts = new Dictionary<string, string>
                {
                    ["callsign"] = "CCA1234", ["runway"] = "36L", ["squawk"] = "4521",
                    ["frequency"] = "118.100", ["takeoff"] = "approved"
                };
                return new PhraseologyValidator()
                    .Validate("国航1234，北京塔台，跑道36L，可以起飞，应答机4521，频率118.1。", facts)
                    .IsValid;
            }),
            ("快捷回复", () =>
            {
                QuickReplyRenderResult? reply = new QuickReplyEngine().Render(
                    "readback_correct",
                    new Dictionary<string, string?> { ["callsign"] = "CCA1234" },
                    "zh");
                return reply is not null && reply.Text.Contains("复诵正确");
            }),
            ("指令监视", () =>
            {
                var monitor = new AtcInstructionMonitor();
                DateTimeOffset now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
                monitor.UpdateInstruction("Maintain 7000", now);
                AtcMonitorIssue? issue = monitor.Evaluate(new AtcMonitorTelemetry
                {
                    IsOnGround = false, AltitudeFeet = 8100, IndicatedAirspeedKnots = 200,
                    HeadingDegrees = 90
                }, "Tower", now.AddSeconds(20));
                return issue is not null && issue.Type == AtcMonitorIssueTypes.AltitudeDeviation;
            }),
            ("值对象", () =>
                RunwayIdentifier.Parse("runway one eight left")?.ToDisplay() == "18L"
                && Altitude.Parse("flight level one two zero")?.Feet == 12000
                && SquawkCode.TryParse("squawk four two seven one", out SquawkCode? squawk)
                && squawk?.Digits == "4271"
                && Frequency.Parse("contact departure 125.175")?.Megahertz == 125.175m),
            ("英文数字读法", () =>
                SpokenNumbers.Altitude(7000) == "seven thousand"
                && PhoneticAlphabet.ExtractTaxiwayIdentifiers("apron, Alfa six").SequenceEqual(new[] { "apron", "A6" })),
            ("英文意图解析", () =>
            {
                EnglishPilotIntentResult result = new EnglishPilotIntentParser().Parse(
                    "request taxi via alpha bravo hold short runway 18", "CCA1234");
                return result.Type == EnglishPilotIntentType.RequestTaxi
                    && result.Entities.Runway == "18"
                    && result.Entities.Taxiways.Count == 2;
            }),
            ("模板应答", () =>
            {
                var responder = new AtcTemplateResponder(_ => "36L", (_, _) => "118.100");
                string? reply = responder.Respond("request_taxi", new AtcTemplateContext
                {
                    Callsign = "CCA1234", Role = "Ground", CurrentAirport = "ZBAA",
                    GroundTaxiways = new[] { "A" }
                });
                return reply == "CCA1234, taxi to runway 36L via A, hold short runway 36L.";
            }),
            ("话音路由", () =>
                new AtcSpeechRouter().Route("request taxi").Intent == "request_taxi"),
            ("指令提取", () =>
                AtcInstructionExtractor.Extract("climb to M840")
                    .Any(c => c.Type == "ALT" && c.Value == "M840")),
            ("SimBrief XML", () =>
            {
                SimBriefPlanResult result = new SimBriefOfpXmlReader().ReadXml(
                    "<OFP><general><atc_callsign>CCA1234</atc_callsign><initial_altitude>30000</initial_altitude><route>RENOB A461 BGM</route></general><origin><icao_code>ZBAA</icao_code></origin><destination><icao_code>ZSHA</icao_code></destination><alternate><icao_code>ZSPD</icao_code></alternate><aircraft><icaocode>A320</icaocode></aircraft><navlog/></OFP>");
                return result.IsAccepted && result.Callsign == "CCA1234";
            }),
            ("着陆点评", () =>
                new LandingReviewService(new Random(1))
                    .GenerateQuickReview(new LandingCapture { GForce = 1.1, Flaps = 1.0 })
                    .Score == "S"),
            ("航班记录器", () =>
            {
                var recorder = new FlightDataRecorder();
                recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 0, AirspeedKnots = 50 });
                recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 1, IsOnGround = false, AirspeedKnots = 130 });
                recorder.OnTelemetry(new FlightRecorderSample { TimestampSeconds = 2, IsOnGround = true, AirspeedKnots = 120, GForce = 1.2 });
                return recorder.Landing is not null && recorder.Landing.Reaction == PassengerReaction.Applause;
            }),
            ("背景通话", () =>
            {
                ChatterLine? line = new BackgroundChatterService(random: new Random(1)).Generate("CCA1234", "PARKED", "PUSHBACK");
                return line is not null && line.Text.Contains("Air China 1234");
            }),
            ("Mock 模拟器", () =>
            {
                var feed = new MockSimulatorFeed("CCA1234");
                for (int i = 0; i < 6; i++) feed.AdvanceStage();
                feed.Step(TimeSpan.FromSeconds(30));
                AircraftSnapshot snapshot = feed.ToSnapshot();
                return feed.Stage == MockFlightStage.Climbing && snapshot.AltitudeFeet > 0 && !snapshot.IsOnGround;
            }),
            ("呼号匹配", () =>
                CallsignMatcher.Compare("CCA1234", "CCA1234") == CallsignMatchOutcome.Correct &&
                CallsignMatcher.Compare("CCA1235", "CCA1234") == CallsignMatchOutcome.NearMiss),
            ("区调扇区定位", () =>
            {
                var sector = new CenterSector
                {
                    Id = "DEMO-01", UnitId = "ZBPE", DisplayName = "演示扇区", FrequencyMHz = 125.175,
                    FloorM = 6000, CeilingM = 12500,
                    Rings = new[] { (IReadOnlyList<CenterGeoPoint>)new[]
                    {
                        new CenterGeoPoint { Latitude = 39.0, Longitude = 115.0 },
                        new CenterGeoPoint { Latitude = 41.0, Longitude = 115.0 },
                        new CenterGeoPoint { Latitude = 41.0, Longitude = 117.5 },
                        new CenterGeoPoint { Latitude = 39.0, Longitude = 117.5 }
                    } }
                };
                var locator = new CenterSectorLocator(new[] { sector });
                return locator.Locate(40.0, 116.2, 10000) is not null &&
                       locator.Locate(40.0, 116.2, 4000) is null;
            }),
            ("ATIS 版次", () =>
            {
                var weather = new AtisWeatherInput
                {
                    AirportName = "北京首都", Icao = "ZBAA", ObservationTimeUtc = "0000",
                    WindDirectionDegrees = 320, WindSpeedMetersPerSecond = 3, VisibilityMeters = 9999,
                    CloudSummary = "少云", CloudSummaryEnglish = "few", TemperatureCelsius = 12,
                    DewPointCelsius = 4, QnhHectopascals = 1018, ActiveRunway = "36L"
                };
                var service = new AtisEditionService();
                DateTimeOffset now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
                AtisBroadcastLoopUpdate first = service.Update(weather, "ZBAA", "北京首都", 128.625, now);
                AtisBroadcastLoopUpdate same = service.Update(weather, "ZBAA", "北京首都", 128.625, now.AddMinutes(1));
                AtisBroadcastLoopUpdate changed = service.Update(weather with { QnhHectopascals = 1019 }, "ZBAA", "北京首都", 128.625, now.AddMinutes(2));
                return first.Changed && first.Edition.InformationLetter == 'A' && !same.Changed && changed.Changed && changed.Edition.InformationLetter == 'B';
            }),
            ("区调与话术扩展", () =>
            {
                var layers = new[]
                {
                    new CenterSectorSourceLayer
                    {
                        Source = CenterSectorSource.Invented,
                        Label = "自造",
                        Sectors = new[]
                        {
                            new CenterSector
                            {
                                Id = "INV", UnitId = "INV", DisplayName = "自造扇区", FrequencyMHz = 125.1,
                                FloorM = 6000, CeilingM = 12500,
                                Rings = new[] { (IReadOnlyList<CenterGeoPoint>)new[]
                                {
                                    new CenterGeoPoint { Latitude = 39, Longitude = 115 },
                                    new CenterGeoPoint { Latitude = 41, Longitude = 115 },
                                    new CenterGeoPoint { Latitude = 41, Longitude = 117.5 },
                                    new CenterGeoPoint { Latitude = 39, Longitude = 117.5 }
                                } }
                            }
                        }
                    }
                };
                CenterSectorSourceMatch? match = CenterSectorPriorityResolver.Resolve(40.0, 116.2, 10000, layers);
                var dialect = PhraseologyDialectRenderer.RenderFor(PhraseologyDialect.Faa, "altimeter", "CCA1234", "2992");
                var checkIn = CenterCheckInResponder.Respond("CCA1234", 10200, 10000, CenterCheckInStyle.Icao);
                return match is not null && match.Source == CenterSectorSource.Invented
                    && dialect == "CCA1234, altimeter 2992"
                    && checkIn.AltitudeMismatch;
            }),
            ("等待航线与 VFR", () =>
            {
                HoldEntryPlan entry = HoldPatternEngine.Plan(
                    new HoldingPatternSpec { FixName = "DUMET", InboundCourseDegrees = 300, Turns = HoldTurnDirection.Right },
                    250);
                VfrCircuitPlan circuit = VfrCircuitPlanner.Plan(new VfrCircuitSpec
                {
                    AirportIcao = "ZBAA", RunwayDesignator = "36L", PatternAltitudeFeet = 1000, LeftTraffic = true
                });
                return entry.Entry == HoldEntryType.Direct && entry.EntryHeadingDegrees == 300
                    && circuit.RunwayValid && circuit.Legs.Count == 4 && circuit.Legs[0].HeadingDegrees == 270;
            }),
            ("AI 流量与频率目录", () =>
            {
                var tracker = new AiTrafficStateTracker();
                DateTimeOffset now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
                tracker.Update(new TrafficAircraftUpdate { Callsign = "CCA1234", Latitude = 40, Longitude = 116, OnGround = false, AltitudeFeet = 2000, AirspeedKnots = 150, VerticalSpeedFpm = -600 }, now);
                AiTrafficStateChange? change = tracker.Update(new TrafficAircraftUpdate { Callsign = "CCA1234", Latitude = 40, Longitude = 116, OnGround = false, AltitudeFeet = 2000, AirspeedKnots = 150, VerticalSpeedFpm = -600 }, now.AddSeconds(3));
                return change is not null && change.To == AiTrafficState.Approach && tracker.Count == 1;
            }),
            ("摇杆与存储路径", () =>
            {
                var monitor = new JoystickPushToTalkMonitor();
                monitor.Configure(new JoystickButtonBinding(1, "Stick", 0), enabled: true);
                var paths = new AppStoragePaths("/tmp/atc-data", "/tmp/atc-root");
                return monitor.OnButtonState(1, 0, true) == JoystickPushToTalkTransition.Pressed
                    && monitor.OnButtonState(1, 0, false) == JoystickPushToTalkTransition.Released
                    && paths.DatabasePath.EndsWith("history.db", StringComparison.Ordinal);
            })
        };

        bool all = true;
        foreach (var (name, test) in results)
        {
            bool passed;
            try
            {
                passed = test();
            }
            catch (Exception ex)
            {
                passed = false;
                Console.WriteLine($"FAIL {name}: {ex.Message}");
            }

            if (!passed) all = false;
            Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {name}");
        }

        Console.WriteLine(all ? "自检通过。" : "自检失败。");
        return all;
    }
}
