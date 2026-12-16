# API and Integration Reference

This file distinguishes implemented Core contracts from planned integration boundaries.

## Implemented Core types
- AircraftSnapshot: current simulator/demo aircraft state.
- AtcRequest: parsed pilot request, including callsign, station, intent, altitude, speed, heading, runway, route and untrusted-field markers.
- AtcResponse: deterministic Core response and safety-validation metadata.
- AtcIntentParser: deterministic Chinese/English intent and field parser. Recognizes DEL/GND/APRON/TWR/DEP/APP/ACC station names/codes, nine Core intents, Chinese spoken numbers, grouped numeric values, metric altitude, flight levels, runways and route text. Conflicting/out-of-range fields are marked untrusted.
- AtcResponseEngine: conservative response generation.
- AtcSession: single-aircraft session, active controller, flight phase, expected/pending handoff, response history and pending readback state.
- ReadbackInstruction: structured pending controller instruction with callsign and optional protected runway, altitude, heading and speed.
- ReadbackVerifier: compares a pilot text readback against the protected fields of a pending instruction.
- ReadbackMismatch: identifies the protected field, expected value, actual value and whether the value was omitted.
- ReadbackVerificationResult: instruction ID, status and mismatch list.
- FlightPhaseStateMachine: deterministic allowed-transition rules and phase-to-controller mapping.
- FlightPhaseTransitionResult: accepted/rejected transition result, including stale-state, invalid-transition, no-change and unknown-target statuses.
- FlightPhaseTransitionRecord: timestamped accepted phase transition.
- ControllerHandoffResult: logical handoff result and active/expected/pending station snapshot.
- ControllerHandoffRecord: timestamped pending, completed or phase-change-cancelled handoff event.

## Flight phase state machine
AtcSession exposes:
- CurrentFlightPhase: current Core phase, initially Unknown.
- TryTransitionFlightPhase(expectedCurrentPhase, nextPhase): applies a guarded transition only if the current phase still matches the caller's expected phase.
- FlightPhaseHistory: accepted phase transitions.
- ExpectedNextStation: controller position required by the current phase when it differs from the active controller.
- ActiveStation: currently active controller. SetActiveStation is for initial session setup only; after initialization, controller changes must use the handoff workflow.

Allowed transition graph:
- Unknown → Parked
- Parked → Pushback or Taxi
- Pushback → Taxi or Parked
- Taxi → Takeoff or Parked
- Takeoff → Climb
- Climb → Cruise or Descent
- Cruise → Descent
- Descent → Cruise or Approach
- Approach → Landing or GoAround
- Landing → Taxi
- GoAround → Climb

Phase-to-controller mapping:
- Parked / Pushback / Taxi → Ground
- Takeoff / Landing → Tower
- Climb → Departure
- Cruise / Descent → Center
- Approach / GoAround → Approach

## Logical controller handoff
AtcSession exposes:
- TryBeginControllerHandoff(targetStation, targetFrequency): starts a frequency-backed pending handoff only when the target matches ExpectedNextStation, no protected readback is pending and the catalogue frequency assignment is valid. It does not change ActiveStation.
- TryConfirmControllerHandoff(targetStation, radioState): changes ActiveStation only when the pending target still matches and a fresh RadioState reports the exact target active frequency on the configured COM unit.
- PendingHandoffStation: pending logical target.
- HandoffHistory: timestamped handoff events.

The previous caller-supplied boolean confirmation is no longer used. The current Core compares a timestamped radio observation against the pending catalogue frequency and COM unit. Core still does not read or tune COM radios; until a Windows/MSFS 2024 adapter is implemented and tested, no real radio handoff can be claimed.

## Readback verification contract
AtcSession exposes:
- SetPendingReadbackInstruction(ReadbackInstruction): validates the callsign and requires at least one protected field.
- VerifyReadback(string): returns a ReadbackVerificationResult and records it in ReadbackHistory.

ReadbackStatus values:
- NoPendingInstruction: there is no instruction awaiting readback.
- Correct: every configured protected field was present and matched; the session clears the pending instruction.
- Incorrect: at least one reported protected value did not match; the instruction remains pending.
- Incomplete: one or more protected fields were omitted and none of the reported fields were wrong; the instruction remains pending.

Currently supported protected fields: callsign, runway, altitude in feet, heading in degrees and speed in knots. This is a text-level Core capability. The Core also provides automatic/manual-click/push-to-talk text dispatch and deterministic Chinese correction phrase generation. UI controls, STT/TTS audio playback, actual radio I/O and operational clearance issuance remain outside this Core implementation.

## Planned internal boundaries
These are design targets, not implemented public APIs yet.

| Contract | Responsibility | Status |
|---|---|---|
| ISimulatorConnection | Connect/disconnect and health state | Planned |
| IAircraftDataSource | Own-aircraft telemetry snapshots | Planned |
| ITrafficDataSource | AI/SimObject/multiplayer traffic snapshots | Planned |
| IAirportDataSource | Airport, runway, taxiway and parking data | Planned |
| IFrequencyCatalog | Project-authored fictional frequency lookup | Planned |
| IRadioController | Read/tune active and standby COM frequencies where supported | Implemented contract only; adapter planned |
| IAtcSpeechRecognizer | STT adapter | Planned |
| IAtcSpeechSynthesizer | TTS adapter | Planned |
| IAudioScheduler | Shared voice queue, priority and interruption | Planned |
| IFlightPlanProvider | SimBrief and manual flight plan adapters | Planned |
| IFlightRecorder | Timestamped telemetry and event recording | Planned |
| IFlightReplay | Timeline and synchronized replay | Planned |
| ILandingAnalyzer | Aircraft-aware landing metrics and report | Planned |
| IDiagnosticsService | System checks and diagnostic report | Planned |
| IAccountService | Phone/email account integration | Planned |
| ISettingsStore | Local settings and optional cloud sync | Planned |

## MSFS 2024 integration boundary
The architecture draft specifies an out-of-process SimConnect Bridge and IPC to the .NET 8 ATC Host/Core. SimConnect calls must be serialized on the bridge's owning thread. Validate every variable's documented unit and runtime availability.

## External providers
- Doubao STT/TTS: exact endpoint, model, voice inventory and account entitlements must be verified against the user's authorized service documentation before implementation.
- SimBrief: use its supported public/user-authorized flight-plan interface; never request or store account passwords.
- Cloud backend: provider not finalized. Confirm mainland reachability, free quotas, SMS charges, data location and export/migration path before selecting.
- External live-flight data: optional future adapter; provider, licensing, latency and geographic coverage are not selected.

## Secrets
Never commit API keys, phone verification secrets, passwords, access tokens or private user data. Use local secure storage and server-side secret management appropriate to the selected platform.


## M1-03 frequency catalogue and radio contracts

### Frequency-plan model
- FrequencyPlan: schema version, plan ID/version, origin marker, update time, regions, cities, airports, routes and optional coverage scope.
- FrequencyAssignment: frequency in MHz, channel spacing, enabled flag and COM unit.
- FrequencyPosition: airport DEL/GND/TWR/DEP/APP/APRON station record.
- FrequencyAccSector: city ACC sector with adjacency and handoff-target references.
- FrequencyPositionInfo: flattened read-only catalogue lookup including the mapped AtcStation.
- FrequencyPlanJson: JSON serialization/deserialization for the project-owned catalogue.
- FrequencyPlanCatalog: resolves a position ID, controller station, frequency assignment and configured handoff route.
- FrequencyPlanValidator: validates IDs and relationships, channel bounds/raster, COM-unit assignment and regional duplicate use.

### Frequency validation policy
- Supported COM assignment envelope: 118.000–136.990 MHz.
- Frequency precision is limited to 0.001 MHz.
- 25 kHz assignments must lie on the 25 kHz grid anchored at 118.000 MHz.
- 8.33 kHz channel labels are checked against the supported nominal channel-label pattern; this is not implemented as a naive decimal 8.33 kHz modulo operation.
- Every frequency assignment specifies COM1, COM2 or COM3.
- Enabled duplicate frequencies are rejected within the same simulated region unless the airport positions explicitly declare a combined-seat relationship in combinedWithPositionIds. Reuse in distinct regions is allowed by the current data model; overlapping coverage still requires data-owner review.
- These are technical radio compatibility constraints. All actual catalogue frequency values remain project-authored fictional simulation values.

### Radio adapter contract
- IRadioController.ReadStateAsync(radioUnit): reads active and standby frequency plus an observation timestamp.
- IRadioController.TuneStandbyAsync(radioUnit, frequencyMHz): writes standby only and must not silently change active frequency.
- IRadioController.ActivateStandbyAsync(radioUnit): swaps standby to active; caller must re-read and verify afterward.
- RadioState carries COM unit, availability, active/standby values and observation time.
- RadioOperationResult reports success/failure; success alone is not proof that a frequency was actually set.

### RadioHandoffCoordinator
- PrepareHandoffAsync(session, fromPositionId, targetPositionId, automaticallyActivateStandby): requires a configured route, the source position to match the current active controller, source and target to use the same COM unit, the active radio frequency to match the source catalogue assignment, a valid enabled target frequency and no pending protected readback.
- Manual mode prepares the target in standby and leaves the handoff pending until the user tunes/switches active and verification succeeds.
- Automatic mode tunes standby, reads it back, activates it, reads the radio again and only then asks AtcSession to confirm.
- VerifyPendingHandoffAsync reads the current COM state and confirms only if the active frequency and COM unit match the pending catalogue assignment.
- Failed/unavailable radio operations leave the active controller unchanged. The pending handoff can be retried or cancelled.

### AtcSession M1-03 handoff API
- TryBeginControllerHandoff(targetStation, targetFrequency): begins a frequency-backed pending handoff after readback and phase/controller checks.
- TryConfirmControllerHandoff(targetStation, radioState): requires a fresh observation, matching COM unit and exact active frequency.
- CancelControllerHandoff(reason): cancels a pending handoff without changing the active controller.
- PendingHandoffFrequency and PendingHandoffStartedAt expose the pending target assignment and request time.

### Integration boundary
The Core contains only interfaces and orchestration. No concrete SimConnect COM adapter is implemented. A Windows/MSFS 2024 bridge must implement IRadioController, validate aircraft capability, and prove active/standby readback behavior in simulator tests before automatic or manual radio I/O can be marked complete.


## M1-04A airport identity catalogue

- AirportCatalog: versioned identity catalogue with the 2025-12-31 CAAC baseline and source metadata.
- AirportCatalogRecord: internal airport ID, official name, province/municipality, CAAC region, licence status, per-airport schedule verification status, optional city and simulator identifier, and source-page provenance.
- AirportCatalogJson.Deserialize/Serialize: JSON reader/writer.
- AirportCatalogValidator.Validate: checks the 270-record baseline, sequential IDs, duplicate names, province/region values, source-page provenance, status fields and the prohibition on importing real frequency data.
- AirportCatalogValidationResult: errors and warnings. Pending city, schedule and simulator mappings are warnings until independently verified.
- Airport catalogue data is an identity reference only. It contains no frequency assignment and does not imply that MSFS airport-scene matching is complete.


### AirportCatalogRecord city-mapping evidence
- CityName: project city/terminal grouping name; null until verified.
- CityMappingStatus: not-verified or verified.
- CityMappingSourceUrl: independent evidence URL required when CityMappingStatus is verified.
- AirportCatalogValidator rejects a verified city mapping without a non-empty city name and HTTP(S) evidence URL. Unverified records must keep both city name and city source URL null.


## M1-08 deterministic parser contract
- Controller position recognition: Chinese labels and English labels/codes for Clearance Delivery (DEL), Ground (GND), Apron (APRON), Tower (TWR), Departure (DEP), Approach (APP) and Center (ACC).
- Core intents: CheckIn, RequestPushback, RequestTaxi, ReadyForDeparture, RequestTakeoff, ReportAltitude, ReportSpeed, RequestLanding and GoAround.
- Numeric normalization: Chinese spoken numbers (including digit-by-digit runway/heading readouts), full-width digits, grouped thousands, metres to feet and FL/flight-level conversion.
- Route extraction: ReportedRoute captures the route text and stops before subsequent altitude, heading, speed, runway or request fields.
- Callsign precedence: an explicit callsign in the current message wins; AircraftSnapshot.Callsign is a fallback only when the message has no callsign.
- UntrustedFields: conflicting duplicate values, multiple distinct callsigns/routes, and out-of-range runway/heading/speed/altitude values are not silently selected. The response engine requests clarification rather than using an aircraft snapshot to overwrite an untrusted pilot report.
- Readback verification treats an ambiguous/untrusted protected field as missing, so it cannot be accepted as correct.


## M1-09 end-to-end workflow and final safety contract
- `AtcSession`: integrates pilot-message parsing/response, pending readback instruction lifecycle, dispatch mode/trigger, verification/correction, flight-phase state and logical handoff history.
- `ReadbackCorrectionBuilder`: validates the instruction ID, protected field, expected value, mismatch status and actual value before formatting Chinese correction text; malformed or inconsistent results are rejected.
- `RadioHandoffCoordinator`: catches non-cancellation adapter exceptions during COM state read, standby tuning, activation and verification. Failed operations return a failure status and do not falsely update the logical active controller.
- `AtcSession.TryBeginControllerHandoff`: requires an already assigned active controller and blocks handoff while a protected readback is pending.
- `AtcSession.SetPendingReadbackInstruction`: requires a stable instruction ID and valid callsign/protected-field values.
- Adapter-based workflow tests use deterministic fake radios. They validate Core state transitions and contracts, not real MSFS 2024 COM I/O or SimConnect runtime behavior.
- Phase 1 acceptance: commit `dc2d62f34500bb74f6c67ddf6ff883f1f462330d`; CI run `49559389225`; 220 tests passed, 0 failed, 0 skipped; Release build 0 warnings/0 errors.


## AIRMAP-003-O1 · 离线扫描兼容性（2026-12-16）

机场根 JSONL 中可选 `aprons`。缺省或 null 为未知，0 表示来源明确返回零条，1 至 2147483647 表示有记录。负数、非整数、字符串和越界值令该根记录无效。此字段是导入协议的扩展，不断言原生 SDK 可读取机坪。旧 Bridge 未发送时不作推断。

账本 v2 的设施引用和审核快照保留可选计数。每项 `geometry.aprons` 取 `unknown`、`no-records`、`records-present`。旧账本省略该字段时读取为 `unknown`。覆盖报告的同名属性是按状态汇总的计数对象，只统计已核验身份。账本结构约束同步兼容现有自动核验审计字段及人工候选来源。


### AIRMAP-004-O1 · 核查待办

现有 `report` 命令的 Markdown 增加“核查待办”，JSON 新增 `followUp`。每项含 airportRecordId、airportName、matchStatus、sceneStatus、actionCode、action、missingGeometry。原 unresolvedAirports 保留。

- 未核验身份时每个机场一个动作。scan 统一采集，rescan 补扫，repair-names 检查编码，review 复核唯一候选，resolve 排查冲突，search 从完整扫描查其他名称，reconsider 核查拒绝原因，check-unavailable 复核不可用证据。
- 已核验身份后，scene 表示待查地景，geometry 逐项列出未知或部分几何。明确计数为零时记为无记录。待办数可能超过机场数，不能作为覆盖率或阶段完成依据。仅生成报告，不修改审核决定。

## ARCH-203 · 待评审的交接接口变更

现有签名与实现保持不变。[交接设计](ARCH_203_HANDOFF.md) 建议为新版会话补充 activePositionId、expectedPositionId。协调器读取前固定会话与连接代次、计划版本、交接编号、阶段版本、起终点和设备。每次读写返回、取消和最终确认都要核对同一请求。回调不得用当前 PendingHandoffId 替换发起时的编号。适配器另需报告能力、观测顺序和在途命令状态。未知能力不授予自动写入。

## ROUTE-COV-01 离线航线检查

先运行 `dotnet run --project src/ChineseAiAtc.Demo -- route-key route.json`，使用输出的 routeKey 组装审查请求，再运行 `dotnet run --project src/ChineseAiAtc.Demo -- route-check coverage-request.json`。两条命令只读输入；不写模拟器、不读取 COM、不自动新建区调或频率。

- 航线 JSON：originAirportId、destinationAirportId、navigationVersion、按顺序排列的 legs（fromFixId、toFixId，必要时有 altitudeBandId）。如检查终端交接，departurePositionId 与 approachPositionId 必须同时给出。
- 检查请求 JSON：route、coverageVersion、frequencyVersion、definitions（routeKey、coverageVersion、frequencyVersion、assignments）、frequencies（frequencyId、positionId、origin）、edges（fromPositionId、toPositionId）。assignments 的 legIndex 从 0 开始；每项另含 positionId、frequencyId。调用方必须从同一批审核过的目录提供交接边和频率引用。工具只能核对条目标称来源 `project-authored-fictional` 与引用关系，不能证明其来源真实性或授权状态。
- 输出：isReady、routeKey、有序 assignments、diagnostics。退出码 0 为就绪，2 为阻止（无可发布分配）、64 为命令用法错误、65 为无效输入。覆盖为逐个已解析区间的检查，不解析 SimBrief、AIRAC、空间边界或运行中航迹。航线键固定到规范化字段；后续格式改变须显式迁移。

## ROUTE-COV-01 审核航线包与离线放行

`dotnet run --project src/ChineseAiAtc.Demo -- route-release-test route.json reviewed-catalog.json <trusted-sha256>`

- 审核包为 UTF-8 JSON：schemaVersion 为 1，含 coverageVersion、frequencyVersion、definitions、frequencies、edges。独立可信的校验值来源应是审核后的配置或审核记录，不能采用待导入文件自报的值。比较的是未经重排、替换或规范化的整文件字节；一致只证明文件等于所钉版本，不证明频率来源或审核者身份。
- 首次 `RouteReleaseGate.Activate` 必须有审核包和精确匹配的全程计划，含离场、进近及有向交接；仅有巡航区调覆盖不能标成放行就绪。输出只代表离线测试，返回码 0 通过、2 阻止、64 用法错误、65 输入错误。
- 改航使用 `RouteReleaseGate.Reroute`，要求当前激活标记、由调用方已独立确认的航点／区调席位与航段发生位置。完整修订计划保留已飞部分。通过才在 Core 中替换快照，失败保留旧快照；这不是授权继续沿旧航线飞行，也不是新的 ATC 许可。宿主仍负责核实遥测、已飞进度、许可、复诵及 COM。

## 飞行计划区调预览

`dotnet run --project src/ChineseAiAtc.Demo -- route-preview <route.json> <catalog.json> <catalog-sha256> <channels.json> <channels-sha256> [--json]`

输入为既有 RoutePlan JSON，不是原始 SimBrief 或 AIRAC 文件。两个摘要须从**同一份可信审核发布记录**取得。程序校验字节、匹配精确航线和版本，核对离场／进近频率及每个区调的项目原创条目，接受仅离线、针对首批试点的 25 kHz 样本。文本输出离场、按序航段与进近；`--json` 返回 mode、isReady、routeKey、originAirportId、destinationAirportId、departure、rows、approach、diagnostics。失败退出码 2 且不出现可用席位或部分列表；错误输入用法沿用退出码 64/65。不会签发许可、调用运行时改航或访问电台。只有 MSFS 2024 宿主接口实现并验证后，才可把它带入真正的放行流程。

## MSFS XML 航线文件离线预览

```text
route-preview-pln <flight.pln> <binding.json> <binding-sha256> <catalog.json> <catalog-sha256> <channels.json> <channels-sha256> [--json]
```

`MsfsPlnRouteImporter.Import` 校验审核记录的外部摘要、原始 PLN 字节摘要、起降机场、有序航点身份和航线键。绑定文件包含审核选定的导航版本、内部机场与航点 ID、离场及进近席位；PLN 的 AppVersion 只标明文件格式，不是 AIRAC。外部三个摘要应来自同一份可信审核记录，不能根据收到的未知文件重新计算后当作已审核。导入得到的路线还必须精确通过原有目录和原创频道校验才能预览。

只接受 [MSFS 2024 任务 PLN XML](https://docs.flightsimulator.com/msfs2024/retail/content-configuration/mission-xml-files/flight-plan-xml-pln-file-properties/) 的 IFR、有序、已绑定身份子集。不会用坐标猜航点；暂不支持 EFB 扩展、重复航点、机场间中途落地、自定义航点、航路或程序展开。字段不足、身份冲突、不支持字段或摘要不符均拒绝，无部分分配。CLI 用法、I/O、校验结果分别使用退出码 64、65、2；预览通过为 0。仅预览，无许可、改航、COM 写入或模拟器读取。

### MSFS 2024 EFB 的 IFR 子集

相同的 `route-preview-pln` 命令可接收按 [MSFS 2024 SDK EFB 格式](https://docs.flightsimulator.com/msfs2024/retail/content-configuration/mission-xml-files/efb-flight-plan-xml-pln-file-properties/) 编写的已绑定文件。绑定 `format` 必须是 `msfs-efb-pln-binding-v1`，不能和任务 PLN 的绑定互换。EFB XML 用起降字段确定两个机场，用有序航点确定中间路径，不重复添加机场航点。文件须是 IFR，含标题、描述、正整数巡航英尺高度、主版本至少为 12、四字母起降代码及带两字符 ICAO 区码的有名航点（Intersection、VOR、NDB）。主版本不代替导航资料版本；巡航高度字段不产生许可或飞行指令。

绑定中，首尾的 `id` 等于各自机场代码且不填 `region`，中间点 `id` 采用 `类型-ICAO区码-标识`；各点仍有明确内部 `fixId`。跑道或程序等字段不会被忽略后强行匹配：不支持离场／到达／进近程序、跑道或过渡、航路及自定义、坐标航点。带 XML 航点别名或 ICAOAirport 限定的文件也暂不支持。实际 EFB 导出文件兼容性仍待验证。
