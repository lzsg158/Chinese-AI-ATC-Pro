# 现实 ATC 话术模板层（阶段二 2-2）

本文件说明 `ChineseAiAtc.Core` 的离线中文 ATC 话术模板层。它把原来“收到申请/尚未授权/保持等待”的占位回复扩展为确定性、可复诵的话术，并可按阶段二 2-1 的真实管制单位链生成交接话术。本层只负责**格式化话术**，不自行判断是否允许许可，不写 Host/UI/COM/MSFS/语音，也不替换会话状态机。

> **2026-12-28 当前有效安全契约：** 2-2 修复中，2-3 暂停。公开 `Generate`/`GeneratePhraseology` 只允许信息/纠错或保守降级，不得凭调用者状态签发许可或独立移交。内部 `FormatPreview` 仅供测试格式，`IsClearanceAuthorized=false`、`AuthorizedValues=null`。真实许可格式化必须走 `AtcSession.GenerateApprovedPhraseologyAsync`，由可信注入的 `IAtcPhraseologyClearanceAuthority` 消费精确、当前的审批，且既有 `OperationalClearanceGate` 审核通过；当前只支持推出、滑行、起飞、着陆，其他场景降级。生产确定性审批源 `DeterministicAtcPhraseologyClearanceAuthority` 已提供，但不自动安装，仅由可信 Host 显式注入。移交仅从 `RadioHandoffSessionV2.GenerateHandoffPhraseology` 当前授权生成，不允许调用者声明时机绕过阶段/复诵/接管；授权生成不等于物理 COM 写入。频率元数据仅接受带通过校验的正式频率计划的原始解析对象，副本和反序列化对象需要重新解析。下文表格描述模板字段覆盖而非许可授权。详见 [最新交接](HANDOFF.md#latest)。

## 1. 范围与边界

- 新增模型：`src/ChineseAiAtc.Core/Models/AtcPhraseologyModels.cs`。
- 新增服务：`src/ChineseAiAtc.Core/Services/AtcPhraseologyTemplateService.cs`。
- 兼容入口：`AtcResponseEngine.GeneratePhraseology(AtcPhraseologyTemplateRequest?)`；原有 `AtcResponseEngine.Generate(...)` 的行为与字段保持不变。
- 模板格式化纯离线、确定性、无网络/文件/时间依赖；会话审批消费验证 UTC 时效；不读取或修改 `data/real-atc-airspace.json`、`data/frequency-plan.json`、2A-2 数据，不调用 Host、Bridge、COM、MSFS 或语音服务。
- 本层不声称电脑验证通过，不改 44 模块/140 追踪项状态与统计，不标任何未完成项为 ☑️。

## 2. API 与模型

### 输入

`AtcPhraseologyTemplateRequest`：

| 字段 | 说明 |
| --- | --- |
| `Request` | 现有 `AtcRequest`（呼号、意图、报告值等）。缺少可识别呼号时降级为通用称呼并返回 `CALLSIGN_MISSING`。 |
| `ClearanceContext` | 可选的调用方已校验许可上下文（`AtcPhraseologyClearanceContext`）。状态仅是输入字段，不是授权证明；实际许可由会话消费可信审批后生成，场景一致且无失败项。 |
| `RouteResolution` | 可选的 2-1 `RealAtcRouteResolution`。必须是调用方从可信项目目录加载并传入有效 `FrequencyPlan` 后由 `RealAtcRouteResolver.Resolve` 返回的原始对象；with 副本、构造对象、反序列化对象、无目录解析均不可用于播报。 |
| `CurrentSegmentIndex` | 当前管制段索引（从 0 开始）；提供路线时必须显式指定，缺失或非法索引返回 `CURRENT_SEGMENT_INDEX_INVALID`。 |
| `ReadbackCase` | 复诵纠错所需的 `ReadbackInstruction` 和 `ReadbackVerificationResult`。 |
| `Scenario` | 可选显式场景；省略时先用 `ClearanceContext.Scenario`，再按 `AtcRequest.Intent` 保守映射。 |
| `HandoffCondition` | 仅显式 `Handoff` 场景使用的移交时机：`Immediate`/`AfterTakeoff`/`AfterLanding`/`AfterEstablished`/`AfterGoAround`。该字段仅用于内部格式夹具；正式 V2 所有者清除调用方声明，核验当前阶段与授权后按实际链路类型生成。 |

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
- `RequiresOperationalValidation`：该场景是否属于许可/通行指令类，或非自然终点的正式移交。
- `SafetyNote`：结构化安全说明，包含 `Summary`、`Notes`、`IsClearanceAuthorized`，且 `UsesReportedValuesAsAuthorization` 恒为 `false`。
- `ReportedValues`：飞行员报告值（`ReportedAltitudeFeet`、`ReportedSpeedKnots`、`ReportedHeadingDegrees`、`ReportedRunway`、`ReportedRoute`）；只用于复述/提示，永不作为许可依据。
- `AuthorizedValues`：仅由已消费的精确可信审批生成的相关字段副本；未授权或内部预览时为 `null`。同时返回 `ClearanceApprovalId`、`ClearanceProposalId`、`ClearanceEvidenceSnapshotId`。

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
| 显式移交/联系下一单位 | `Handoff` | 独立于所有指令场景。非自然终点必须有 V2 当前已核验授权与原始解析对象，才能生成 `Handoff` 行与复诵；自然终点只提示无后续移交；缺授权/链路错误时降级。 |
| 进近引导/着陆许可 | `ApproachInstruction`、`LandingInstruction` | 进近需要进近引导和跑道（可带高度/航向/速度）；着陆需要跑道和风；缺项保持等待；移交由独立 `Handoff` 场景处理。 |
| 复飞/取消许可 | `GoAroundReport`、`CancelClearance` | 复飞报告确认并保持复飞航迹；取消许可必须有已校验上下文和 `CancelledClearance`；均不自动附带移交。 |
| 复诵错误纠正 | `ReadbackCorrection` | 复用 `ReadbackCorrectionBuilder`；必须提供原始指令和已校验复诵结果，否则降级要求重新完整复诵。 |
| 其他信息/确认 | `CheckIn`、`ReportAltitude`、`ReportSpeed`、`ReportHeading` | 信息类话术不包含许可；报告值只用于复述，非法或缺少时要求重新报告。 |

## 4. 缺数据降级与安全规则

1. **许可边界**：公开入口不签发任何许可；可信会话入口对当前既有运行门支持的四种场景重新审核，消费独立审批，绑定身份、提案、机场、席位/阶段、相关字段、证据、计划、时效及原始解析对象。其他场景或缺审批时仅输出保守降级，不返回授权字段。
2. **字段完整性**：跑道、风、高度、航路/离场程序、航向、滑行路线、等待点、进近引导、呼号等关键字段缺失或格式非法时，不猜测数值/文本，添加对应问题码并降级为保持/等待指令。
3. **报告值不是许可**：`AtcRequest` 中的 `Reported*` 只进入 `ReportedValues` 或信息类复述，不用于生成“可以起飞/可以着陆/许可”等授权措辞；`AtcPhraseologySafetyNote.UsesReportedValuesAsAuthorization` 恒为 `false`。
4. **内部用语隔离**：对外 `Lines`/`Text` 不出现“城市级 ACC”“项目模拟”“模拟频率”“这不是许可”等内部或免责声明字样；若输入数据导致违规，清空话术并返回 `FORBIDDEN_BROADCAST_TEXT` 降级提示。安全/来源说明只放在 `SafetyNote` 和结构化字段。
5. **移交解耦与自然终点**：所有指令不得自动追加移交。只有 V2 所有者持有精确、当前、未撤销的交接授权且复诵/播报、阶段、转频授权、control epoch、链路及频率计划版本均满足时，才生成正式移交，发送方为当前单位。公开 Handoff 缺授权返回 `HANDOFF_AUTHORIZATION_MISSING`；自然终点提示无后续移交，不误报缺段。
6. **不抛异常**：空请求、空上下文、空管线/未知航线、非法复诵输入等均返回结构化降级结果或 `Unavailable`，不向调用方抛异常。

## 5. 与阶段二 2-1 管制链的联动

调用顺序：

1. 调用方读取 `data/frequency-plan.json` 得到 `FrequencyPlan`（不能用 `null` 代替）。
2. 调用 `RealAtcRouteResolver.Resolve(airspacePlan, originAirportId, destinationAirportId, frequencyPlan)` 得到 `RealAtcRouteResolution`。
3. 把 `RouteResolution` 和 `CurrentSegmentIndex` 传入 `AtcPhraseologyTemplateService.Generate`。

行为：

- 当前段的 `DisplayName`、`FrequencyMHz`、`UnitId`、`SegmentId` 来自解析结果；模板中不存在任何机场/单位/频率硬编码。
- 指令场景只输出指令本身，下一段仅作结构化预览。正式移交通过 `RadioHandoffSessionV2.GenerateHandoffPhraseology`，以当前授权、原始解析对象和确切索引生成，不接收调用者的时机授权声明。
- 最后一段且未声明后续移交为自然终点；Handoff 只提示无后续移交，不编造下一单位。缺授权、链路不一致或数据不可用均降级。
- 两条 2-1 样板航线可由数据驱动生成完整黄金话术：北京首都→上海虹桥（含济南区调、上海区调）、广州白云→长沙黄花（广州区调和长沙区调各两个内部段、不同频点实现多段移交）；黄金链路测试逐段分别校验指令场景（无自动移交）与显式 `Handoff` 场景（条件移交），外部测试中使用自定义数据验证单位名和频率来自输入数据而非代码常量。
- `data/real-atc-airspace.json` 中频率为项目自有频点，不是真实 AIP 频率；本层不导入真实频率，也不修改 2-1/2A-2 数据。

## 6. 兼容性与测试

- 旧 `AtcResponseEngine.Generate` 的 `AtcResponse` 字段、输出和旧意图测试保持不变；新能力通过新增 `GeneratePhraseology` 和独立服务提供。
- `tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs` 共 **26 项**，内部模板夹具与公开授权边界分离；另新增 V2 移交授权测试 1 项、会话审批消费测试 5 项。覆盖：
  - 放行、推出/滑行、进跑道/起飞、离场、区调、进近/着陆、复飞/取消、复诵纠错与信息类场景；
  - 两条 2-1 黄金链路及多段区调移交（指令场景与显式 `Handoff` 场景分开校验）；
  - 自然终点不报缺下一段/人工接管；声明移交但缺下一段降级；非移交指令不附带移交；起飞后/落地后/建立后/复飞后条件移交；
  - 缺字段、空上下文、未验证/拒绝上下文、未知航线、无下一段不编造；
  - 复诵错误纠正、频率和单位来自数据、广播不含禁用字样、相同输入确定性一致。
- 本轮没有本地 .NET 环境；实际 CI 链接和结果见 `DEVELOPMENT_STATUS.md`、`HANDOFF.md`。`TESTING.md` 的历史截断待第 5 批核实恢复。

## 7. 已知限制与待后续

- 模板覆盖的是本项目当前定义的离线场景，不是完整中国民航/ICAO 标准话术库；程序名、高度层、速度限制、雷达引导细节和席位合并规则仍待后续核实与扩展。
- 格式化层不决定许可、冲突、导航、天气或 AI 候选；运行审核与独立可信审批消费由会话负责。生产确定性审批源已提供但默认不安装；未覆盖场景的核验规则、真实 Host/COM/MSFS 接线仍未完成。
- 2-1 管制链仅覆盖两条样板航线，其余航线保持未知并按人工接管/降级处理；官方区调扇区编号/边界、真实 AIP 频率、进离场程序/高度/雷达引导未提供。
- 已接离线会话审批消费与 V2 移交核验；未接生产 Host/UI、COM、MSFS、TTS/STT、网络或广播，未做 Windows 实机和 PC 验证。

## 8. 2026-12-28 · 安全复审补充

- 复诵指令必须与当前会话规范化呼号一致，未知身份或跨飞机指令在任何旧状态变更之前被拒绝，V2 待交接授权也受保护。
- 独立审批消费且精确话术成功生成时记录 `OperationalClearancePhraseologyAuthorized`，关联审批编号、提案、运行证据、批准与到期时间、计划版本及实际生成文本。此记录不是语音播放、复诵、COM 写入或模拟器执行回执；旧审批不能从日志恢复。
- 生产 Host 必须在可信实时证据和独立审批源到位后调用正式入口。操作员载入的离线复核文件不能充当真实运行证据或直接授权话术。2-2 暂未关闭，2-3 暂停。

## 9. Host 当前会话许可生成接线

- 实际桌面发送通话入口 `MainWindow.SubmitMessageAsync` 经过 Host 注册会话路由后，调用 `HostSessionWorkspace.GenerateCurrentClearancePhraseologyAsync`。按当前会话、最新回复和日志原始通话确定性重识别，拒绝 AI 推测为许可意图、错会话或失效请求。
- 可选 `HostOperationalClearanceRuntime` 职责分离：受信任候选字段、运行证据、独立审批。三者均需真实在位并一致，才能由 Core 新版模板生成有审批 ID 和到期时间的中文话术。当前英文仍沿用旧兼容路径。
- 无运行时或审核拒绝保持保守回复；已生成授权话术只展示且写入已有授权审计，不排入播报/复诵/COM 动作。实际 Host 执行链需单独接入和验收；不能将默认未配置的运行时说成真实数据已接通。


## 10. 2026-12-28 · 生产确定性审批源（显式注入）

- 新增 `DeterministicAtcPhraseologyClearanceAuthority : IAtcPhraseologyClearanceAuthority`。它只对完全通过运行审核和模板字段校验的同一个不可变 `AtcPhraseologyApprovalRequest` 返回 `AtcPhraseologyApprovalDecision`，否则返回 `null`；不抛异常、不缓存、不补发、不重放。
- 构造参数为 UTC 时钟（默认 `DateTimeOffset.UtcNow`）、审批 ID 生成器（默认 GUID `N`）、审批有效期（默认 5 秒、上限 1 分钟）和证据上限（默认与 `OperationalClearanceGate.DefaultMaximumEvidenceAge` 一致的 5 秒，上限 90 分钟）。实例无可变状态。
- 校验覆盖：请求/提案/上下文/审核/话术非空；审核状态为 `ValidatedForControllerReview` 且无失败；证据快照 ID 与审核 ID 一致；证据和请求时间为 UTC、不过期、不来自未来；证据与提案/会话上下文的呼号、会话、机场、席位和阶段一致；仅允许推出、滑行、起飞、着陆及对应席位/阶段；话术场景、意图、飞行员请求字段与上下文一致；各场景字段完整且互斥，地面路线与提案一致，起飞/着陆跑道与提案一致；可选 `RouteResolution` 必须为已验证原始解析对象、索引合法、端点机场与请求一致。审批编号须合法，到期时间取审批有效期与证据有效期中较早者。
- 该审批源默认不安装；`HostOperationalClearanceRuntimeFactory`、主窗口默认启动链、`AtcSession.GenerateApprovedPhraseologyAsync`、`IAtcPhraseologyClearanceAuthority` 接口和语音/COM/设备路径均未改动。只有显式注入后，正式会话入口才会消费其审批并生成授权话术。
- 新增独立 Core 测试类 `DeterministicAtcPhraseologyClearanceAuthorityTests`（18 项测试执行/15 个方法），覆盖四类场景直接批准与正式会话消费、重放拒绝、默认无审批源降级、空/错上下文/过期/未来/非 UTC、审核与证据不一致、字段缺失或混入、场景/意图/飞行员字段不一致、伪造/越界/端点不符路线、非法审批 ID 与配置边界、固定时钟/ID 可复现；不写文件、不读网络、不访问模拟器。
