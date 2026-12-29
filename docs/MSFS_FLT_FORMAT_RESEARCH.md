# 2-16 · MSFS 2024 原生 FLT 飞行计划格式调研

调研日期：2026-12-29；基线：`main 05d95a3375a5fa5948ad46c313f7da4615eb6cdb`。
状态：**调研已记录，功能阻塞（BLOCKED / NOT_IMPLEMENTED）**。仅调研与文档，不新增解析器、导入入口或测试夹具。

## 1. 官方契约及其适用边界

| 来源 | 可确认的事实 | 不能据此断言 |
|---|---|---|
| [MSFS 2024 Retail SDK — FLT File Properties](https://docs.flightsimulator.com/msfs2024/retail/content-configuration/flt-files/flt-file-properties/)（Main、Departure、Arrival、ATC_Aircraft.N、ATC_ActiveFlightPlan.N、ATC_RequestedFlightPlan.N、DateTimeSeason） | FLT 是 CFG 风格的分节键值文本，用于飞行初始化及保存状态；官方分别定义起降机场、活动与请求计划、航点计数及若干元数据。 | 并非每个用户保存的 FLT 都含这些节；任务配置文档不是 EFB 导出的完整航路样例。 |
| [MSFS 2024 Retail SDK — FLT Files General Information](https://docs.flightsimulator.com/msfs2024/retail/content-configuration/flt-files/flt-files-general-information/) | FLT 按飞行场景/阶段变化，导出的航点可能是辅助点或需要整理，不一定就是原计划。 | 不可令任意保存的状态航点等于有序计划航路。 |
| [MSFS 2024 Retail SDK — Flight, Weather and Event Examples](https://docs.flightsimulator.com/msfs2024/retail/content-configuration/mission-xml-files/flight-weather-and-event-examples/) | 有完整的伦敦观光 FLT 配置示例，使用 `[Main]` 和 `[Departure]`；另有独立的 PLN 示例。 | FLT 示例的 `AppVersion` 为 10.x，不能将其作为两份 MSFS 2024 原生保存文件之一或用来验证 2024 EFB 的计划路线。 |
| [MSFS 2024 SDK — Flight And Mission XML Files](https://docs.flightsimulator.com/msfs2024/flighting/content-configuration/mission-xml-files/flight-and-mission-xml-files/) | PLN 与 FLT 是分开的文件类型；页面明确提示其中的任务专属内容对 2024 已过时、待更新。 | 不可把历史任务文档或 MSFS 2020 示例视为 2024 原生保存格式的充分依据。 |
| [MSFS 2024 Retail SDK — EFB Flight Plan XML (PLN File) Properties](https://docs.flightsimulator.com/msfs2024/retail/content-configuration/mission-xml-files/efb-flight-plan-xml-pln-file-properties/) | EFB 计划有明确的独立 PLN XML 结构，含计划机场和航路点等字段。 | 不能把 PLN 的字段名直接移植到 FLT，也不能据此断言当前项目的 PLN 解析器支持所有 EFB 变体。 |

## 2. 两份实际公开样例交叉核对

只在公开原始来源核对文本和相关节，不将完整样例、实际频率、坐标、程序或机模状态复制进项目数据/测试。未自行运行游戏，也未读取机模内部文件。样例 A、B 是不同发布者的自由飞行保存文件；版本与发布上下文一致，但均无法从当前环境独立复现游戏保存过程。

- A：[Geoffw1234，MSFS 官方社区论坛 683107/21，2025-01-03](https://forums.flightsimulator.com/t/fs2024-might-have-got-in-progess-save-load-flights-working-on-pc/683107/21)（[第 2 页含完整文本](https://forums.flightsimulator.com/t/fs2024-might-have-got-in-progess-save-load-flights-working-on-pc/683107?page=2)）；发布者称为 MSFS 2024 所保存的 FLT 文本 `friCardiff4.txt`。论坛转贴可能改变空白、换行和编码，不能用作字节级原始样本。
- B：[minchinweb/msfs-airports — edmonton_snow.FLT，固定提交 6d38080](https://github.com/minchinweb/msfs-airports/blob/6d38080ef7d34a49029e840a83f1a0ca53059057/docs/edmonton-bridges/tools/in-sim-review/edmonton_snow.FLT)；通过 GitHub 读取此提交的完整公开文件。该自由飞行审查保存样例内有 2024 版本字段，但不是带完整航路的计划导出文件。

| 检查项 | A：Cardiff | B：Edmonton |
|---|---|---|
| Main.AppVersion | 12.0.1 | 12.0.1 |
| Main.MissionType | FreeFlight | FreeFlight |
| Main.FlightVersion | 0 | 负整数 |
| Departure.ICAO | EGFF | CEF4 |
| Arrival 节 | 未见 | 不存在 |
| ATC_Aircraft.0.ActiveFlightPlan | False | False |
| ATC_Aircraft.0.RequestedFlightPlan | False | False |
| ATC_Aircraft.0.NumberofWaypoints | 0 | 0 |
| ATC_ActiveFlightPlan.0 / ATC_RequestedFlightPlan.0 | 未见相应计划航路节 | 不存在 |
| 可导入的完整起降及有序路线 | 未获得 | 未获得 |

结论：两份样例相互支持 CFG 风格文本、保存状态元数据、起飞机场字段和**无活动航路**的表达；均不是正向的完整计划样例。不能从无航路样本推导航路点语法、终点、顺序、完整性或计划来源。也不能由两个负样本断言任何 2024 FLT 永远不包含活动路线。另外，实际 `FlightVersion` 值与 SDK 中对任务版本的通常描述有差异，更不能当成创建时间或严格递增版本。

辅助证据（仅为观察，非官方文件规范）：
- [MSFS DevSupport，2024-12-27](https://devsupport.flightsimulator.com/t/while-planning-a-free-flight-requestsystemstate-for-flightplan-returns-pln/12437)：自由飞行计划单独出现 PLN 文件，而保存飞行涉及 FLT。该报告不能证明所有版本/机型的 FLT 文件内容。
- [MSFS-Glass 原项目 Known issues](https://github.com/fzsombor/MSFS-Glass)：作者报告 2024 的路线存于独立 PLN，导致旧的 FLT 地图路线读取方式失效。该项目经验不是官方保证，且其 fork 不作为独立样例重复计数。
- [SimConnect Go SDK：Flight Plans](https://simconnect.mrlm.net/docs/nav-flight-plans)：作者记录无计划时 FLT 的 ActiveFlightPlan 为 False；并明确其 EFB/世界地图有计划的行为尚未检查。仅引用观察，不采用其运行时或内部文件访问方式。

还检索了公开 GitHub 代码/文件及 MSFS 社区中 `CustomFlight.flt`、`AppVersion=12.0.1`、`ATC_ActiveFlightPlan.0`、`ActiveFlightPlan=True`、`departure_id`、`destination_id`、`waypoint.0` 等关键词。结果包含 2020 的历史样例、第三方解析器和未携带活动计划的 2024 保存文件；没有取得能够交叉核实的 2024 原生带完整路线正向样例。研究不声称所有可能的公开文件都已穷尽。

## 3. 字段结论及不能确认的内容

| 字段/信息 | 证据等级与处理边界（不是已实现 API） |
|---|---|
| `[Main]` 下 Title、Description、AppVersion、MissionType、FlightType、FlightVersion | 官方定义及部分实际文件可确认是飞行/任务元数据。AppVersion 不单独证明来源真实性，FlightVersion 不证明生成时间。 |
| `[Departure].ICAO` | 官方定义并由两份文件实际交叉确认；仅字面起飞机场标识，不证明设施或导航身份。 |
| `[Arrival].ICAO` | 官方定义目的地机场标识；两份文件均未见该节，2024 实际保存有计划时的稳定性尚未确认。 |
| `[ATC_Aircraft.N].ActiveFlightPlan / RequestedFlightPlan / NumberofWaypoints` | 官方定义，两个样例均明确表示无活动/请求计划和零航点。不能把空路线或未获确认的请求计划视为有效计划。 |
| `[ATC_ActiveFlightPlan.N]` 的 title、description、type、routetype、departure_id、destination_id、waypoint.N | 官方列出计划标题、说明、类型、端点与逗号分隔的航点表示；尚无 2024 原生正向文件确认实际列项、索引、缺值、特殊点、数量、与请求计划/其他航点节的冲突规则。禁止根据 2020/FSX 文档或人工造出的字段补齐。 |
| `[ATC_RequestedFlightPlan.N]` | 官方说明是尚待确认的请求，与活动计划可能共存。不能用请求状态推断批准或选择当前路线。 |
| 创建时间、计划来源（例如 EFB、外部计划、机模 FMS）、AIRAC/导航身份、真实许可、导航程序 | 现有证据不能可靠确认。DateTimeSeason 是模拟环境日期/时间，不是文件创建或计划生成时间；文件名、系统修改时间、OriginalFlight、版本号及导入时间均不能冒充创建时间或证明计划来源。 |
| SimVars、飞机高度/位置、机模状态、频率、天气、门位、真实 AIP/程序等 | 超出本卡范围；不读取/转换为运行证据，不引入项目数据。 |

还未确认的严格解析语义：原生保存编码/BOM 与换行、节/键大小写、同名节与重复键的合法情况、活动计划节的完整允许键集合、真实保存中的可选/未知扩展节，以及多机/多计划索引匹配。由于 FLT 同时包含大量与计划无关的状态节，既不应以少量假定的白名单误拒绝真正文件，也不应接受未知计划数据来冒充完整航线。未建立任何新问题码、限制常量或解析契约。

## 4. 本次决定与产品现状

- 按任务卡强制停机条件，**停止功能编码**；保存文件通用格式已确认，完成路线解析所需字段语义与正向 2024 样例仍不足。没有提交 `[windows-test]` 功能代码、无 FLT 解析器、无 FLT 导入 UI、无新测试或自造样例。
- 原有 `MsfsPlnFlightPlanParser.ParseFile` / `FlightPlanConfirmationWindow.ImportPlnButton_Click` → `HostFlightPlanConfirmationWorkspace.UpdateInput` 的 `MsfsWorldNavigation` 离线快照入口及四源选定/确认流程完全不变。可以继续手动选择已支持的本地 .pln；不自动追踪/打开 FLT 内路径、同目录 PLN、机模文件，不把 .pln 当作 .flt，亦不切换到其他模拟平台或恢复已撤回的 .fms。
- 恢复 2-16 的最小证据：由真实 MSFS 2024 自由飞行/EFB 导出至少两份不同**带计划**的原生 FLT（记录模拟器版本、导出方式、实际 EFB 起降及有序航点），及对应操作员显式导出的 PLN 作为只读比对依据。另保留无计划样例；确认是否发展为独立 PLN，确认字段列、索引、计数、可选/重复/未知键与编码规则后才按原任务卡实现并测试。若 FLT 实际只保留状态且路线独立，应由主控另行确认是否撤回/调整本卡，而不是自行采用旁路读取。
- 代码与测试未变，新增 Core、Host.Core 测试均为 0；本执行环境无 .NET SDK，未运行本地 .NET/WPF，也没有触发本卡功能 CI。此前 2-15 基线代码 `88f20eb` 的 [CI #112](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208) [Linux](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208/job/162584972102) 与 [Windows](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208/job/162584971621) 均为 success，已重新核对 GitHub Actions 作业状态。这是基线证据，**不是 2-16 测试通过**。
- `LIVE_MSFS_VALIDATION=NOT_RUN`，44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44；不改 PC_VERIFICATION、已完成项或其他卡片。研究报告仅提交 main，完成调研后等待主控，不开始 2-17。
