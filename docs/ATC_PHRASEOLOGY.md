# 现实 ATC 话术模板层（阶段二 2-2）

本文件说明 `ChineseAiAtc.Core` 的离线中文 ATC 话术模板层。它把原来“收到申请/尚未授权/保持等待”的占位回复扩展为确定性、可复诵的话术，并可按阶段二 2-1 的真实管制单位链生成交接话术。本层只负责**格式化话术**，不自行判断是否允许许可，不写 Host/UI/COM/MSFS/语音，也不替换会话状态机。

> **2026-12-28 复审状态：2-2 开发中，未验收。** 首轮修复见 `DEVELOPMENT_STATUS.md` 与 `HANDOFF.md` 最新交接；当前上下文状态仅是调用方声明，不是已经签发的许可。独立 Handoff 尚未绑定真实交接授权，频率来源标记也不等同于可信解析证明，禁止接入自动播报或 COM。2-3 暂停。

## 1. 范围与边界

- 新增模型：`src/ChineseAiAtc.Core/Models/AtcPhraseologyModels.cs`。
- 新增服务：`src/ChineseAiAtc.Core/Services/AtcPhraseologyTemplateService.cs`。
- 兼容入口：`AtcResponseEngine.GeneratePhraseology(AtcPhraseologyTemplateRequest?)`；原有 `AtcResponseEngine.Generate(...)` 的行为与字段保持不变。
- 纯离线、确定性、无网络/文件/时间依赖；不读取或修改 `data/real-atc-airspace.json`、`data/frequency-plan.json`、2A-2 数据，不调用 Host、Bridge、COM、MSFS 或语音服务。
- 本层不声称电脑验证通过，不改 44 模块/140 追踪项状态与统计，不标任何未完成项为 ☑️。

## 2. API 与模型

### 输入

`AtcPhraseologyTemplateRequest`：

| 字段 | 说明 |
| --- | --- |
| `Request` | 现有 `AtcRequest`（呼号、意图、报告值等）。缺少可识别呼号时降级为通用称呼并返回 `CALLSIGN_MISSING`。 |
| `ClearanceContext` | 可选的调用方已校验许可上下文（`AtcPhraseologyClearanceContext`）。当前离线格式化入口要求 `Status == ClearanceValidationStatus.ValidatedForControllerReview`、场景一致且无失败项；这仍不是可信授权证明，真实授权绑定待修复。 |
| `RouteResolution` | 可选的 2-1 `RealAtcRouteResolution`。调用方应先从 `data/frequency-plan.json` 加载 `FrequencyPlan` 并传入 `RealAtcRouteResolver.Resolve`，不得传 `null` 频率计划。 |
| `CurrentSegmentIndex` | 当前管制段索引（从 0 开始）；提供路线时必须显式指定，缺失或非法索引返回 `CURRENT_SEGMENT_INDEX_INVALID`。 |
| `ReadbackCase` | 复诵纠错所需的 `ReadbackInstruction` 和 `ReadbackVerificationResult`。 |
| `Scenario` | 可选显式场景；省略时先用 `ClearanceContext.Scenario`，再按 `AtcRequest.Intent` 保守映射。 |
| `HandoffCondition` | 仅显式 `Handoff` 场景使用的移交时机：`Immediate`/`AfterTakeoff`/`AfterLanding`/`AfterEstablished`/`AfterGoAround`。若 `ClearanceContext.Scenario` 是起飞/落地/进近/复飞，则强制使用对应的条件前缀（起飞后/落地后/建立后/复飞后），不允许以“立即联系”绕过；否则按显式值、当前/下一单位类型推断。 |

`AtcPhraseologyClearanceContext` 保存调用方已核验的许可/指令字段：放行（目的地、航路或离场程序、初始高度、应答机）、场面（机位、滑行路线、等待点、跑道）、空中（指定高度及上升/下降/保持方向、航向、速度、直飞点、进近引导）、风和被取消许可类型，以及 `ValidationFailures`。这些字段**不是**由模板从 `Reported*` 推导出来的。

### 输出

`AtcPhraseologyResult`：

- `Status`：`Ready` / `Degraded` / `Unavailable`；`Degraded` 仍可播报保守的等待/人工接管话术。
- `Lines`：有序 `AtcPhraseologyLine` 列表，每行包含 `Kind`（`Broadcast` / `Handoff` / `Degraded` / `ReadbackCorrection`）、文本、所属管制单位 ID/显示名、频率。
- `Text`：按顺序拼接的对外播报文本。
- `ExpectedReadbacks`：期望复诵字段与值（呼号、许可字段、管制单位、频率等）。
- `Issues`：稳定问题码和中文说明。
- `ControllerUnitId` / `ControllerUnitDisplayName` / `FrequencyMHz` / `FrequencySpacingKHz`：来自当前 2-1 解析段，不硬编码。
- `NextControllerUnitId` / `NextControllerUnitDisplayName` / `NextFrequencyMHz`：来自已验证的下一段；无下一段或解析不可用时为空。
- `CurrentSegmentId` / `NextSegmentId` / `RouteId`：来自解析结果。
- `IsNaturalRouteEndpoint` / `HandoffCondition`：当前段是否为自然终点（最后一段且未声明后续移交），以及显式移交话术实际采用的条件。
- `RequiresOperationalValidation`：该场景是否属于许可/通行指令类。
- `SafetyNote`：结构化安全说明，包含 `Summary`、`Notes`、`IsClearanceAuthorized`，且 `UsesReportedValuesAsAuthorization` 恒为 `false`。
- `ReportedValues`：飞行员报告值（`ReportedAltitudeFeet`、`ReportedSpeedKnots`、`ReportedHeadingDegrees`、`ReportedRunway`、`ReportedRoute`）；只用于复述/提示，永不作为许可依据。
- `AuthorizedValues`：仅由已校验上下文生成的授权字段副本；无有效上下文时为 `null`。

稳定问题码定义在 `AtcPhraseologyIssueCodes`，包括 `REQUEST_MISSING`、`CLEARANCE_CONTEXT_MISSING`、`CLEARANCE_NOT_VALIDATED`、`CLEARANCE_DESTINATION_MISSING`、`CLEARANCE_ROUTE_MISSING`、`CLEARANCE_INITIAL_ALTITUDE_MISSING`、`CLEARANCE_SQUAWK_MISSING`、`RUNWAY_MISSING`、`RUNWAY_INVALID`、`WIND_MISSING`、`WIND_INVALID`、`TAXI_ROUTE_MISSING`、`TAXI_HOLD_POINT_MISSING`、`ALTITUDE_INVALID`、`ALTITUDE_DIRECTION_MISSING`、`HEADING_INVALID`、`SPEED_INVALID`、`APPROACH_GUIDANCE_MISSING`、`ROUTE_RESOLUTION_MISSING`、`ROUTE_UNAVAILABLE`、`ROUTE_SEGMENTS_MISSING`、`CURRENT_SEGMENT_INDEX_INVALID`、`ROUTE_SEGMENT_INVALID`、`HANDOFF_CHAIN_MISMATCH`、`NEXT_SEGMENT_UNAVAILABLE`、`READBACK_CASE_MISSING`、`READBACK_VERIFICATION_INVALID`、`FORBIDDEN_BROADCAST_TEXT` 等。

## 3. 模板覆盖范围

以下场景均按现有中文数字、呼号读法和项目话术风格生成；数字、呼号、单位名和频率均来自输入/数据，不在模板中硬编码。

| 类别 | 场景枚举 | 生成条件与话术要点 |
| --- | --- | --- |
| 放行申请/许可 | `ClearanceRequest`、`ClearanceInstruction` | 申请只确认收到并要求目的地、航路或离场程序、初始高度、应答机；许可必须有已校验上下文和完整字段，话术包含四项并生成复诵项。 |
| 推出/滑行申请与指令 | `PushbackRequest`、`PushbackInstruction`、`TaxiRequest`、`TaxiInstruction` | 推出/滑行申请只确认收到并提示保持；指令需要已校验上下文；滑行指令包含滑行路线、等待点、跑道，缺项降级。 |
| 进跑道等待/起飞许可 | `LineUpAndWaitInstruction`、`TakeoffInstruction`、`ReadyForDeparture` | 进跑道等待需要跑道；起飞许可需要跑道、风向风速；缺跑道或风数据不生成“可以起飞”。 |
| 离场爬升/航向 | `DepartureInstruction` | 需要已校验高度及方向或航向；只生成离场指令，不自动追加移交。 |
| 区调上升/下降/直飞 | `CenterInstruction` | 支持高度及方向、直飞点、航向、速度；只生成区调指令，不自动追加移交。 |
| 显式移交/联系下一单位 | `Handoff` | 独立于所有指令场景。非自然终点且有有效下一段时生成 `Handoff` 行与 `NextController`/`NextFrequency` 复诵；起飞/落地/进近/复飞上下文必须带对应条件前缀；最后一段自然终点只提示无后续移交，不要求人工接管；声明移交但缺下一段或链路不一致才降级。 |
| 进近引导/着陆许可 | `ApproachInstruction`、`LandingInstruction` | 进近需要进近引导和跑道（可带高度/航向/速度）；着陆需要跑道和风；缺项保持等待；移交由独立 `Handoff` 场景处理。 |
| 复飞/取消许可 | `GoAroundReport`、`CancelClearance` | 复飞报告确认并保持复飞航迹；取消许可必须有已校验上下文和 `CancelledClearance`；均不自动附带移交。 |
| 复诵错误纠正 | `ReadbackCorrection` | 复用 `ReadbackCorrectionBuilder`；必须提供原始指令和已校验复诵结果，否则降级要求重新完整复诵。 |
| 其他信息/确认 | `CheckIn`、`ReportAltitude`、`ReportSpeed`、`ReportHeading` | 信息类话术不包含许可；报告值只用于复述，非法或缺少时要求重新报告。 |

## 4. 缺数据降级与安全规则

1. **许可边界**：`ClearanceInstruction`、`PushbackInstruction`、`TaxiInstruction`、`LineUpAndWaitInstruction`、`TakeoffInstruction`、`DepartureInstruction`、`CenterInstruction`、`ApproachInstruction`、`LandingInstruction`、`RunwayCrossingInstruction`、`CancelClearance` 均要求 `ClearanceContext.Status == ValidatedForControllerReview`。`null` 上下文、拒绝/未验证上下文、呼号缺失、授权字段无法构造时，只输出“尚未核验/数据不完整/待核实/保持”类保守话术，`SafetyNote.IsClearanceAuthorized=false`。
2. **字段完整性**：跑道、风、高度、航路/离场程序、航向、滑行路线、等待点、进近引导、呼号等关键字段缺失或格式非法时，不猜测数值/文本，添加对应问题码并降级为保持/等待指令。
3. **报告值不是许可**：`AtcRequest` 中的 `Reported*` 只进入 `ReportedValues` 或信息类复述，不用于生成“可以起飞/可以着陆/许可”等授权措辞；`AtcPhraseologySafetyNote.UsesReportedValuesAsAuthorization` 恒为 `false`。
4. **内部用语隔离**：对外 `Lines`/`Text` 不出现“城市级 ACC”“项目模拟”“模拟频率”“这不是许可”等内部或免责声明字样；若输入数据导致违规，清空话术并返回 `FORBIDDEN_BROADCAST_TEXT` 降级提示。安全/来源说明只放在 `SafetyNote` 和结构化字段。
5. **移交解耦与自然终点**：所有指令场景（放行、推出、滑行、进跑道等待、起飞、离场、区调、进近、着陆、穿越跑道、复飞、取消许可）本身绝不自动追加“联系下一单位”，避免“进跑道等待后联系离场”“穿越跑道后联系下一单位”“落地许可后立即联系地面”或“等待滑行指令同时联系下一单位”等不现实话术。需要移交时只能调用显式 `Handoff` 场景；最后一段且未声明后续移交是**自然终点**，输出“当前已是本航线最后管制段，无后续移交，等待进一步指挥”，不报 `NEXT_SEGMENT_UNAVAILABLE`、不要求人工接管。只有声明移交但缺下一段、当前段交接链不一致、解析不可用/有路由问题、当前段不存在/索引无效时，才不生成“联系下一单位”，报 `NEXT_SEGMENT_UNAVAILABLE` 或相应路由问题并降级为待人工接管。起飞/落地/进近/复飞上下文下的移交必须带“起飞后/落地后/建立后/复飞后”条件，不允许只输出“立即联系”。
6. **不抛异常**：空请求、空上下文、空管线/未知航线、非法复诵输入等均返回结构化降级结果或 `Unavailable`，不向调用方抛异常。

## 5. 与阶段二 2-1 管制链的联动

调用顺序：

1. 调用方读取 `data/frequency-plan.json` 得到 `FrequencyPlan`（不能用 `null` 代替）。
2. 调用 `RealAtcRouteResolver.Resolve(airspacePlan, originAirportId, destinationAirportId, frequencyPlan)` 得到 `RealAtcRouteResolution`。
3. 把 `RouteResolution` 和 `CurrentSegmentIndex` 传入 `AtcPhraseologyTemplateService.Generate`。

行为：

- 当前段的 `DisplayName`、`FrequencyMHz`、`UnitId`、`SegmentId` 来自解析结果；模板中不存在任何机场/单位/频率硬编码。
- 指令场景只输出指令本身，不自动追加移交；解析结果的下一段仅作为结构化信息保留。真正需要移交时，调用方另以 `Scenario = Handoff` 调用，由 `HandoffCondition` 或上下文/单位类型确定时机，生成 `Handoff` 行“{呼号}，[起飞后/落地后/建立后/复飞后]联系{下一段 DisplayName}，频率{下一段 FrequencyMHz}。”及 `NextController`/`NextFrequency` 复诵项和结构化下一段字段。
- 最后一段且未声明后续移交时为自然终点（`IsNaturalRouteEndpoint=true`）；指令与 `Handoff` 场景均输出最后管制段提示，不编造下一单位、不误报 `NEXT_SEGMENT_UNAVAILABLE`、不要求人工接管。声明移交但下一段缺失/交接链不一致/路由解析不可用时才降级。
- 两条 2-1 样板航线可由数据驱动生成完整黄金话术：北京首都→上海虹桥（含济南区调、上海区调）、广州白云→长沙黄花（广州区调和长沙区调各两个内部段、不同频点实现多段移交）；黄金链路测试逐段分别校验指令场景（无自动移交）与显式 `Handoff` 场景（条件移交），外部测试中使用自定义数据验证单位名和频率来自输入数据而非代码常量。
- `data/real-atc-airspace.json` 中频率为项目自有频点，不是真实 AIP 频率；本层不导入真实频率，也不修改 2-1/2A-2 数据。

## 6. 兼容性与测试

- 旧 `AtcResponseEngine.Generate` 的 `AtcResponse` 字段、输出和旧意图测试保持不变；新能力通过新增 `GeneratePhraseology` 和独立服务提供。
- 新增 `tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs` **17 项**，覆盖：
  - 放行、推出/滑行、进跑道/起飞、离场、区调、进近/着陆、复飞/取消、复诵纠错与信息类场景；
  - 两条 2-1 黄金链路及多段区调移交（指令场景与显式 `Handoff` 场景分开校验）；
  - 自然终点不报缺下一段/人工接管；声明移交但缺下一段降级；非移交指令不附带移交；起飞后/落地后/建立后/复飞后条件移交；
  - 缺字段、空上下文、未验证/拒绝上下文、未知航线、无下一段不编造；
  - 复诵错误纠正、频率和单位来自数据、广播不含禁用字样、相同输入确定性一致。
- 本地验证见 `docs/TESTING.md` 最新条目；本层不替代真实 COM/语音/PC 验证。

## 7. 已知限制与待后续

- 模板覆盖的是本项目当前定义的离线场景，不是完整中国民航/ICAO 标准话术库；程序名、高度层、速度限制、雷达引导细节和席位合并规则仍待后续核实与扩展。
- 本层只接收已校验上下文和标准化数据，不负责许可判定、航迹冲突检测、导航数据库校验、真实天气获取或 AI 候选判定。
- 2-1 管制链仅覆盖两条样板航线，其余航线保持未知并按人工接管/降级处理；官方区调扇区编号/边界、真实 AIP 频率、进离场程序/高度/雷达引导未提供。
- 未接 Host/UI、会话状态机、COM、MSFS、TTS/STT、网络或广播；未做 Windows 实机和 PC 验证，不声称电脑验证通过。
