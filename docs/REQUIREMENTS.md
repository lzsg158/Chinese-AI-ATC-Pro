# Product Requirements — Chinese AI ATC Pro

Legend: [ ] not accepted as complete; [x] only after implementation, automated/manual testing, compatibility checks, documentation and GitHub commit all pass. Requirement confirmation alone never checks a box.

## Phase 1 accepted implementation boundary (2026-12-15)
The Phase 1 acceptance report is `docs/PHASE_1_ACCEPTANCE_REPORT.md`. The accepted deliverable is the simulator-independent deterministic Core and logical controller workflow: structured text readback verification, Core dispatch text payloads/triggers, deterministic Chinese correction, flight-phase state machine, adapter-driven logical frequency handoff, in-memory event journal, seven controller positions, nine agreed intents, Chinese/English deterministic parsing and end-to-end regression tests. It does not accept real TTS/STT playback, physical UI/keyboard/PTT bindings, real COM/SimConnect I/O, durable event persistence or the full desktop product. Product-wide checkboxes below remain unchecked where their full product requirement is not yet implemented.

## 1. Chinese ATC core

Implementation note (2026-12-15): Core automatic/manual-click/push-to-talk dispatch generates a single readback text payload per pending instruction; deterministic Chinese correction text is generated for incorrect/incomplete readbacks; and an in-memory ordered session event journal records ATC/readback/phase/handoff events. These Core behaviors are covered by CI. User-facing voice playback and durable event-history persistence remain unchecked until their later integrations are implemented and tested.
- [ ] Simplified Chinese ATC conversation and configurable English mode.
- [ ] Chinese civil-aviation-style phraseology library for DEL, GND, APRON, TWR, DEP, APP and ACC.
- [ ] Callsign, airline, intent, runway, route, altitude, heading and speed recognition.
- [ ] Flight/session state machine and multi-aircraft session management.
- [ ] Automatic readback.
- [ ] Manual click-to-readback.
- [ ] Configurable push-to-talk / key readback.
- [ ] Readback comparison, error detection and controller correction.
- [ ] Call history, readback history and event journal.
- [ ] Safety-gated clearance proposals; AI cannot issue operational clearances without deterministic validation.

## 2. Mainland airport and fictional frequency network
- [ ] Catalogue of mainland China civil transport airports only; 270-airport baseline.
- [ ] Airport identity, province/municipality, simulator identifier and operational status.
- [ ] Standard airport positions: DEL, GND, TWR, DEP and APP; optional APRON.
- [ ] City terminal positions and ACC sectors.
- [ ] Project-authored fictional frequencies only; no real-world frequency copying.
- [ ] Frequency schema validation, tuning-step checks, duplicate/conflict checks and versioning.
- [ ] Airport-to-terminal-to-ACC handoff routes.
- [ ] Coverage dashboard showing configured and missing records honestly.

## 3. Frequency and controller handoff
- [ ] Automatic frequency transfer.
- [ ] Manual click/shortcut frequency transfer.
- [ ] Detect cockpit manual tuning.
- [ ] Read COM active/standby frequencies where supported.
- [ ] Finish readback on the current channel before automatic transfer.
- [ ] Confirm handoff only after the actual active COM frequency matches the target.
- [ ] Safe fallback when a radio or aircraft interface is unsupported.

## 4. Radar and traffic control
- [ ] Live own-aircraft radar target and flight strip.
- [ ] Simulator AI traffic and other reliably accessible SimObjects.
- [ ] Multiplayer traffic adapter, with capability limits clearly shown.
- [ ] Aircraft position, altitude, speed, heading, vertical rate and track history.
- [ ] Radar vectoring: heading, altitude and speed instructions.
- [ ] Approach guidance, go-around follow-up and controller handoff.
- [ ] Runway occupancy, ground conflict and airborne traffic conflict monitoring.
- [ ] Voice guidance and optional autopilot linkage where supported.
- [ ] Pilot can immediately take over; no hidden or forced autopilot control.
- [ ] External real-flight data adapter reserved for future use and visually separated from simulator traffic.

## 5. Airport maps and taxi guidance
- [ ] Independent airport map.
- [ ] Detect default and third-party airport scenery where data is available.
- [ ] Runway, taxiway, taxiway-node, apron and parking-stand data.
- [ ] Identify bridge stands and remote stands where source data supports it.
- [ ] Taxi route planning and route validation.
- [ ] In-simulator green ground arrows.
- [ ] In-simulator HUD navigation prompts.
- [ ] Show taxiway names, turns, hold-short positions and route deviation.
- [ ] Re-route only from validated airport geometry and safe constraints.

## 6. Flight planning and navigation data
- [ ] SimBrief account/flight-plan retrieval using supported interfaces.
- [ ] Manual route and waypoint entry.
- [ ] Parse callsign, aircraft, origin, destination, alternate, cruise level, route, SID and STAR when available.
- [ ] Route map and route-progress display.
- [ ] Support old/new AIRAC differences across aircraft FMS, MSFS navigation data and SimBrief.
- [ ] Identify mismatches and provide manual/compatible alternatives.
- [ ] Missing or mismatched navigation data must not be fabricated or silently substituted.

## 7. Aircraft compatibility
- [ ] MSFS 2024 default aircraft through supported simulator interfaces.
- [ ] Compatibility adapters for paid third-party aircraft where supported.
- [ ] Compatibility assessment for modified/unofficial aircraft without bypassing licensing or protection.
- [ ] Capability detection for FMS, COM radios, autopilot, flaps, gear and aircraft state.
- [ ] Per-aircraft capability profile and safe degraded mode.
- [ ] One unsupported aircraft feature must not stop unrelated ATC functions.

## 8. Doubao speech integration
- [ ] Secure STT API configuration.
- [ ] Mandarin speech recognition and aviation-term normalization.
- [ ] Secure TTS API configuration.
- [ ] Retrieve/list available voice IDs only through authorized account APIs.
- [ ] Assign and preview distinct voices by controller seat and cabin role.
- [ ] Voice speed, volume and style settings.
- [ ] API/model/voice availability and quota status.
- [ ] No API keys committed to the repository or exposed in client logs.

## 9. AI copilot
- [ ] Aircraft-specific checklists for preflight, engine start, taxi, takeoff, climb, cruise, descent, approach, landing and shutdown.
- [ ] Automatic checklist callouts.
- [ ] Manual checklist operation and item confirmation.
- [ ] V1, VR, V2, rotate, positive rate, gear and flap callouts.
- [ ] Landing configuration reminders.
- [ ] Aircraft-specific values must come from validated aircraft/performance data or pilot input.

## 10. Airline callsign library
- [ ] Domestic airline names and identifiers.
- [ ] Verified radio callsigns and pronunciation.
- [ ] Chinese and English readout rules.
- [ ] Flight-number digit pronunciation and callsign matching.
- [ ] Distinguish IATA codes, ICAO designators and spoken callsigns.

## 11. Captain public-address system
- [ ] Automatic phase-based captain announcements.
- [ ] Manual play, pause, resume, repeat and stop.
- [ ] Mandarin and English.
- [ ] Dedicated captain voice profile.
- [ ] Delay, turbulence, diversion and other scenario announcements based on verified state or pilot input.

## 12. Cabin crew and catering
- [ ] Cabin safety and service announcements in Mandarin and English.
- [ ] Automatic and manual catering announcements.
- [ ] Meal, beverage, special-meal, pause/resume and service-completion messages.
- [ ] Pause service announcements when turbulence/safety state requires it.
- [ ] Purser/cabin crew voice profiles.
- [ ] Destination city and local-landmark introduction spoken by the purser only once before approach; no automatic playback in other phases.

## 13. Global Audio Manager
- [ ] One shared queue for ATC, copilot, captain, purser, cabin crew and system alerts.
- [ ] Priority scheduling and safe interruption.
- [ ] No overlapping playback on the same output channel.
- [ ] Resume/cancel policy for interrupted speech.
- [ ] Expire stale routine announcements.
- [ ] Role-specific voice, volume and playback settings.
- [ ] Manual pause/resume and playback history.
- [ ] Safety-critical callouts must not be blocked by routine cabin announcements.

## 14. Weather and ATIS
- [ ] Read simulator weather and airport QNH, wind, temperature, dew point, visibility and cloud data where available.
- [ ] ATIS information code and revision handling.
- [ ] Generate Chinese and English text ATIS from verified data.
- [ ] Automatic playback, manual playback and pilot voice request for ATIS.
- [ ] Do not invent unavailable weather or runway information.
- [ ] Clearly mark unknown, stale or unavailable data.

## 15. Flight recording, replay and landing analysis
- [ ] Record aircraft state, flight phases, route, controller messages, readbacks and frequency changes.
- [ ] Record copilot/cabin events and timestamps according to user settings.
- [ ] Flight replay timeline with pause, seek and speed controls.
- [ ] Synchronize map/track replay with transcript and event log.
- [ ] Landing report: touchdown vertical speed, groundspeed, pitch, bank, touchdown position, centerline deviation, configuration and available weather.
- [ ] Aircraft/runway-aware landing assessment; do not reward an unsafe landing solely for being soft.
- [ ] Missing telemetry is reported as unavailable, not estimated as measured.
- [ ] Local storage, search, export, retention and optional cloud backup.

## 16. Live map, desktop UI, accounts, diagnostics and release
- [ ] Live route map with own aircraft, planned route and actual track.
- [ ] Show all simulator traffic that can be reliably enumerated.
- [ ] Show source and timestamp for each traffic target.
- [ ] Reserve external real-flight data adapters; separate real and simulated targets.
- [ ] Main dashboard and dedicated module pages.
- [ ] One Windows installer for home and internet-cafe PCs; no second portable ZIP distribution.
- [ ] Automatic simulator/runtime detection and update flow.
- [ ] Internet-cafe sign-out and credential cleanup; do not bypass computer restrictions.
- [ ] Phone and email registration/login, verification and password recovery.
- [ ] Domestic-accessible backend candidate; validate free-tier limits and SMS costs before selection.
- [ ] One-click diagnostics and exportable report.
- [ ] Offline/local ATC basics continue when cloud services are unavailable.
- [ ] Release packaging, compatibility matrix and documented acceptance results.

## Completion rule
A checkbox is checked only when implementation, automated tests, relevant compatibility tests, documentation and a successful commit to the canonical main branch are complete. A prototype, mock screen, compile-only result or untested integration does not qualify.


## 17. Airport base and data-source decision — confirmed 2026-12-16

- [ ] Map the 270 candidate mainland transport-airport records to MSFS 2024 default/installed supported third-party airport facilities or scenery identifiers.
- [ ] Record per-airport match state, scenery source and availability; unmatched/unavailable airports must be explicit, never guessed.
- [ ] Record which airport geometry elements (runway, taxiway, apron, parking stand, bridge stand) are available through supported MSFS interfaces/scenery adapters.
- [ ] Build project-authored controller positions, terminal nodes, ACC sectors, fictional frequencies, handoff routes and ATC logic.
- External evidence for primary service city, physical administrative location and scheduled-service status is not required for this product mapping gate.
- MSFS simulator/scenery data may supply airport geometry, aircraft telemetry and in-simulator weather where supported. Missing values must remain unavailable rather than fabricated.
- Real-world radio frequencies, procedures and handoff tables must never be imported; MSFS airport radio-frequency fields must never populate the project's fictional frequency plan.
- The previous city/admin-location research worklog is historical only and does not count toward these requirements.


### 2026-12-16 · MOD-02 离线核验

- ☑️ AIRMAP-003-O1　[d696ea2](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d696ea2e0704a11a602f862d9e11464304d455d7) 的 [CI 49718275788](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49718275788) 通过，两次 Release 构建 0 警告、0 错误，282 项测试通过，0 失败、0 跳过。覆盖 3000 条乱序样例、旧版账本、机坪独立计数、无效证据、审核否决与历史保留。只验收离线工具。
- ☑️ AIRMAP-004-O1　[9a7a827](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9a7a82777625cd9932107db515053e3bc718f4ad) 的 [CI 49718577959](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49718577959) 通过，两次 Release 构建 0 警告、0 错误，286 项通过、0 失败、0 跳过。中文待办与 JSON 逐机场分组已通过真实目录基线和合成场景回归。该次 CI 已生成 nationwide-airport-coverage-baseline 报告（制品 16963550064）。此项只涉及离线报告。R02.08、R17.03 与 V02 保持 🔄。正式产品仍为 0/44，完整模块状态 6 项进行中，1 项问题待处理，37 项未开始。全国实机核验 0/270，V2 阶段一未通过，下一项实机工作 AIRMAP-001。


## 2026-12-16 · 阶段一机场扫描

☑️ AIRMAP-001-O1　[65a2a71](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/65a2a716533e911e1aafee81ff5b885371f810b7) 的 [Windows 和 Ubuntu 扫描回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49719852146) 各通过 15 个场景，含损坏、丢包、非零退出、重试、旧记录隔离及断点恢复。原清单与有效片段合并后可复现。[.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49719852243) 两次 Release 构建均为 0 警告、0 错误，286 项全部通过。仅验收测试进程驱动的离线流程。

- ☑️ AIRMAP-001-O2　[44bc6da](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/44bc6da01e7afb57ba4a6b65d7896b4339fd4b46) 的 [扫描与协议回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720236625) 已通过。Windows 和 Ubuntu 各通过 16 个扫描场景及独立测试目录中文匹配，MSVC x64 与 Linux g++ 通过 wire_test.cpp。此前中文样例改名后损坏用例未真正修改测试文件，已纠正并增加断言。[.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720236684) 287/287，构建 0 警告、0 错误。只验证离线读取器与导入链路，未编译官方 SDK Bridge。
- ☑️ AIRMAP-003-O2　[49d7b74](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/49d7b7486cf61c874824c475651e8ecf8d71f3fb) 通过 [Windows 与 Ubuntu 离线回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720435899) 和 [.NET 287/287](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720435913)。盘点能区分完整、部分、空目录、不可用，能识别缺失及损坏清单，避免误取服务包名称中的 LIFE。两平台各通过 16 个模拟扫描场景，未连接真实 MSFS。

## 2026-12-16 · 验收顺序更新

方案 B 允许继续 V2 阶段二和按依赖安排的后续离线工作。保留全部功能和原五项验收要求。[实机验证](PHASE_GATES.md#deferred-live-checks) 后置，发布前必须完成。未改动下属功能的验收状态。

## 2026-12-16 · 航线全程指定区调

🔄 [ROUTE-COV-01 技术设计](ROUTE_COVERAGE_DESIGN.md) 细化现有 R02.07、R17.04。每条航线版本放行前逐段指定唯一责任席和原创频率；有缺项先补齐再重检，不猜测、不删分母。72,630 个异场有向机场对是草案拓扑规模，不是已分配航线。此提交仅文档，未写代码、未启用频率，阶段一实机仍 0/270。下一步在用户发送完整口令后实现航线版本、全程覆盖校验与回归。

## 2026-12-16 · R03.01、R03.02、R03.04 至 R03.07 的离线子任务

☑️ ARCH-203-W01　[同一 COM 跨请求写入隔离](API_REFERENCE.md#radio-write-v2)通过[离线验收](TESTING.md#radio-write-regression)。只验收使用模拟适配器的 .NET 8 Core 组件。[977fd92](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/977fd92f96ae43dba762e364cb8007ce415e1663) 的 [CI 49805066311](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49805066311) 通过。Ubuntu Release 两次构建均为 0 警告、0 错误，Core 386/386 通过。Windows 离线航线检查及 [14 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49805066311/job/153446900973) 通过。两平台均无失败或跳过。Windows 重跑的是上述 386 项中的 14 项。

本项属于现有功能的工程子任务。MOD-19 及 R03.04 仍为 ⚠️，实机主备转频和席位交接待验。保留全部 126 个产品复选框及 14 个 V2 补充项的状态。

## 2026-12-16 · ARCH-203-W03 连续区调离线验收

☑️ ARCH-203-W03　[连续区调交接](ARCH_203_HANDOFF.md#center-session-w03)完成离线验收。巡航和下降时，同为 Center 的不同席位可按生效航线逐段交接。错误方向、缺失覆盖、身份不匹配、越席、撤权及旧激活标识均不能推进交接。已核对重复席位下的改航起点与进度。 本项细化 R02.07、R03.05 至 R03.07。仅保留[离线回归](TESTING.md#center-crossing-tests)验收，正式区调网络、实机转频和目标席回应仍待核验。未增加产品复选框。

## 2026-12-16 · ARCH-203-W04 目标席回应离线验收

☑️ ARCH-203-W04　[目标席回应核验](API_REFERENCE.md#controller-contact-v2)已通过[13 项新增离线回归](TESTING.md#controller-contact-tests)。主备频率读回、逻辑换席和通信确认分别记录。只有换席后收到与本次交接及可信来源一致的新回应，联系状态才为 Confirmed。超时和来源撤销均不能触发备用或重复写入。 属于 MOD-05 和 MOD-19 的离线工程子任务。实际管制席回应来源、MSFS 电台操作及机模兼容性仍待实测，保留原产品复选框状态。

## 2026-12-16 · ARCH-204-W01 席位与有向连接健康事件离线验收

☑️ ARCH-204-W01　[待交接目标席与有向连接状态核验](API_REFERENCE.md#availability-session-v2)已通过[15 项新增离线测试](TESTING.md#availability-tests)。按授权来源、代次、计划版本、覆盖版本、频率版本、对象与方向隔离事件，分别保留最高序号。恢复、未知、冲突、过期及摘要不符均不会重新采用旧故障。 本项细化 R02.07、R03.07 的工程验收。仅核对健康事件，不授予备用交接权限，未改变产品复选框状态。


## 2026-12-17 · 用户确认取消固定八条试飞路线

原 R02.07-B01 的八条预设路线已取消，不再作为固定试飞清单、验收分母或开发前置条件。用户将在 MSFS 2024 中自行选择实际航线进行测试。系统仍须保留通用航线处理能力：读取用户实际计划，核对航点、航段、责任管制席和项目原创频率；发现未覆盖或数据不足时如实提示，不猜测、不伪报。取消固定样例不等于取消 R02.07 通用航线覆盖要求，也不取消全国机场、原创区调网络和实机验收要求。

## 2026-12-17 · 产品体验与可靠性原则（用户确认）

Chinese AI ATC Pro 必须让用户专注于 MSFS 2024 飞行。机场身份、管制席、全国区调网络、原创频率、AIRAC 兼容和备用管制均由软件及项目内部管理，不要求用户逐项选择、配置或排障。

- 正常游戏流程不得主动制造管制故障、转频失败、导航数据冲突或故障模拟玩法。故障注入只允许出现在隔离的自动化测试环境。
- 以统一、版本化的数据基线管理机场、席位、频率、航线和导航映射；机场身份键保持稳定。
- 对支持的导航数据版本自动识别和兼容，尽可能自动消除版本差异；保持用户当前有效飞行计划的航路意图，不静默篡改计划，不伪造未知航点。
- 正常转频默认全自动；内部恢复、重试和安全降级由后台处理，不要求飞行员逐步确认。
- 全国区调和席位共享由项目按明确规则统一设计，不要求用户建立网络。
- 备用管制只能使用已审核、已授权且当前有效的方案；无安全方案时保留最后确认的管制责任，不伪报交接成功。
- 正常界面不暴露内部技术复杂性。只有外部环境确实限制当前功能时，才显示简短状态；不得要求用户处理技术配置。
- 飞行员始终拥有最高控制权。

发布目标是没有已知的软件缺陷和未解决的数据冲突，并通过测试验证正常流程及恢复能力。MSFS、Windows、网络或第三方机模的外部故障无法由本软件绝对保证为零；软件必须隔离并自动恢复或安全降级，不能伪造数据。

本节是既有功能的产品质量和交互约束，不新增产品功能编号，不改变现有模块范围或验收状态。

## 2026-12-17 · R01.09 本地持久化、通话与复诵历史查询离线子任务

现有内存事件日志增加可选本地持久化实现：每个会话一个版本化 JSONL 文件，可列出会话并读取完整事件。写入/读取校验身份、序号、UTC 时间戳、重复 ID、文件大小及结构；损坏或截断历史不返回部分结果。存储失败不会中断会话管制，内存日志继续保留。

新增 Core 查询 API：`ReadCallHistory(sessionId)` 按关联 ID 配对飞行员通话和管制回复，保留已记录但尚无持久化回复的通话；拒绝重复/缺失关联、孤立回复及回复顺序倒置。`ReadReadbackHistory(sessionId)` 按原序返回复诵模式、指令分配、等待触发、分发、拒绝、核验和中文纠正事件。查询结果只读，并拒绝仅大小写不同的重复 JSON 字段。

代码提交 [e93286c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e93286c9460924d31a4c3a56a8ad28b9e30dac8e)；精确 CI [49926746688](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49926746688) 通过：Ubuntu 553/553，Windows 定向 14/14。

生产 Windows Host 接线、用户界面、文本搜索/导出、保留策略、加密和 MSFS 2024 实机验证仍待完成；R01.09 与 MOD-01 不因此标记完成。


## 2026-12-17 · R01.09 通话历史搜索与事件导出补充

在本地持久化、通话/回复配对和复诵生命周期查询基础上，Core 增加跨会话或单会话通话搜索，以及完整版本化 JSONL 导出。搜索支持呼号、消息文本、管制席位、UTC 时间范围和有上限的结果数；发现损坏会话时拒绝返回部分搜索结果。导出先完整校验源历史，且不修改原日志。实现和测试不依赖 MSFS 实机；生产 Windows Host/UI 接线与实机验证仍待完成。


## 2026-12-17 · R01.10 安全许可审核门离线子任务

新增确定性许可候选审核门，覆盖推出、滑行、起飞和着陆。候选必须与当前会话、呼号、机场、席位和飞行阶段一致，并由可信 Host 证据提供器给出新鲜的电台、机位/路线、跑道、气象和交通状态。缺少或冲突证据一律拒绝。正向结果仅可提交管制员复核，不等于签发许可。生产证据提供器、AtcSession/审计日志接线、Host 和 MSFS 实机验收仍待完成；R01.10 不因此标记完成。



## 2026-12-17 · R01.10 AtcSession 接线与持久化审计补充

AtcSession 使用会话自身状态创建许可审核上下文，机场 ID 由可信 Host/模拟器适配器提供。每次审核持久化申请及完成/取消事件，并通过关联 ID 配对；保存审核结论、拒绝原因和结构有效的证据快照。异步审核期间会话身份、席位或飞行阶段发生变化时强制拒绝。没有证据提供器时默认拒绝。证据新鲜度按异步提供器返回后的决策时刻计算。JSONL schema V2 保留 V1 读取兼容。此实现仍不等于生产 Host、真实证据提供器或 MSFS 实机验收。



## 2026-12-22 · R01.04 多机会话管理离线 Core 子任务

在现有单机 `AtcSession` 和飞行阶段状态机之上新增 `AtcSessionManager`：以宿主提供的稳定航空器/飞行键隔离会话，支持按稳定键直接路由；按呼号路由时只接受唯一匹配，同呼号多机返回 `AmbiguousCallsign` 且不修改任何会话；消息呼号与目标航空器不一致、呼号冲突或无法确定呼号时同样拒绝处理。可选的调用方事件 ID 在同一管理器实例内提供有界内存去重（最近 4096 个），重复事件不重复处理，事件 ID 冲突不改变任何会话。

该实现属于 R01.04 的离线 Core 工程子任务，未接入桌面 Host/UI，去重缓存不持久化，也未进行多机实机使用验收。R01.04 复选框保持未勾选，产品统计不变。


## 2026-12-22 · R01.04 Host 会话工作区与 WPF 离线预览

新增 `HostSessionWorkspace`，通过 `AtcSessionManager.GetSessionSummaries()` 向界面提供不可变、稳定键排序的会话摘要，并封装离线添加、移除、按稳定键路由和按呼号路由。新增 WPF 项目 `ChineseAiAtc.Host`，可手动添加离线航空器会话、发送通话并显示回复或歧义原因。

当前 Host 明确标注为离线开发预览，未连接 MSFS 2024 Bridge，也没有从模拟器遥测或交通自动创建会话；WPF 窗口运行行为尚未人工验收。R01.04 与 MOD-41 均不打勾。


## 2026-12-22 · R01.04 Bridge 本机呼号与 Host 自动会话

Bridge 增加独立、可选的用户 `ATC ID` 读取，并以 `telemetry.callsign` 输出；该读取不可用时只报告状态，不阻止必要遥测。Host 增加 `BridgeTelemetryIdentity` 有界解析和 `BridgeUserAircraftSessionTracker`：只从有效呼号创建/替换保留键 `sim:user` 的本机会话，不接管同名外部会话，清理时只移除自身拥有的会话。WPF Host 增加实验性本机 Bridge 连接、本机初始席位选择和断开清理。

该阶段不会从模拟器交通目标自动创建会话；本机初始席位由连接面板手动指定。同日后续新增进程内 `flightSequence` 以隔离同一呼号重载（见下一节），跨 Bridge 进程的持久飞行身份仍待解决。R01.04 也未完成与真实 MSFS 2024 的验收，复选框保持未勾选。


## 2026-12-22 · R01.04 本机飞行序列与会话隔离

Bridge 遥测增加进程内 `flightSequence`：初值 1，`FlightLoaded` 或机型标题变化时递增，进程重启后重新开始。Host 只有在读取到正整数的 `flightSequence` 才管理自动本机会话；序列变化会移除旧会话，待新呼号到达后创建新会话，即使呼号相同也不沿用历史。该序列不能替代跨 Bridge 进程的持久飞行 ID，交通目标的稳定身份仍未解决。R01.04 复选框继续保持未勾选。


## 2026-12-22 · R01.04 交通目标稳定 Token 与缺席清理

Bridge 新增 `traffic::IdentityRegistry`，为通过完整性校验的交通目标分配进程内 `trafficToken`：同一 SimConnect 对象 ID 且 ATC ID、航司、航班号、机型标题保持一致时复用；对象身份变化时分配新 token；完整枚举中缺席的目标会被退休，不完整枚举不做缺席断言；`FlightLoaded` 或机型标题变化重置注册表。token 在退休/重置后不复用，跨 Bridge 进程不持久，Host 必须结合进程实例使用。

Host 已解析并校验正整数、批内唯一的 `trafficToken`；当时尚未将其映射为 ATC 会话。同日后续已增加操作员显式准入、席位选择与完整快照缺席清理（见下一节）。R01.04 复选框仍未勾选。


## 2026-12-22 · R01.04 交通目标会话准入与缺席清理

Host 新增 `BridgeTrafficSessionTracker`，仅允许操作员从完整交通快照中选择目标并指定初始席位后建立会话。会话键为 `sim:traffic:{processInstance}:{trafficToken}`；相同呼号的不同交通目标可以独立成为会话，按呼号路由时返回歧义。完整交通快照中缺席的目标或不同 Bridge 进程实例的会话会被移除；不完整快照和空观测不推断缺席；清理只作用于跟踪器创建的会话。WPF Host 增加交通目标列表和建立会话按钮，并在进程、连接、飞行/机型或窗口变化时清理。

这仍是带开发预览性质的显式操作流程，不包含自动交通准入、自动席位推断、跨进程持久会话或真实 MSFS 2024 验收。R01.04 复选框仍未勾选。


## 2026-12-22 · R01.09 本地历史 Host 接入与查询窗口（离线）

HostSessionWorkspace 可接收本地事件日志 sink，新会话的每个事件追加到本地 JSONL；已有管理器会话不自动改用新的 sink。AtcSessionSummary 新增持久化状态和错误码，供 Host 在所选会话中显示。

新增 HostHistoryWorkspace 和 WPF“通话与复诵历史”窗口：可按会话、呼号、内容关键词、管制席位查询通话；按所选会话查看复诵事件；导出所选会话的完整 JSONL 事件日志。默认目录为 `%LOCALAPPDATA%\ChineseAiAtcPro\history`。文件导出先校验完整会话并写入临时文件，完成后替换目标；不允许导出到通话历史目录内，以免覆盖活动会话或制造非法历史文件名。历史目录不可用时不影响内存会话处理。

本次未实现记录保留/清理策略、静态加密、云备份、历史会话恢复、界面日期范围筛选和最终产品 UI；WPF 窗口未在当前环境进行桌面运行验收。R01.09 / MOD-01 继续 🔄，产品勾选不变。


## 2026-12-22 · R01.01 可配置英文确定性通话模式（离线）

- 新增 AtcPhraseologyLanguage（中文/English）。AtcResponseEngine 的九个 Core 意图、冲突字段澄清和中英文安全说明均可输出英文，默认仍为中文；任何未验证的起飞/着陆仍明确不是许可。
- AtcSession 可配置语言，并会将其用于后续管制回复、复诵分发文本和纠错文本；已有历史不被改写。AtcSessionManager 与 HostSessionWorkspace 可切换全部当前会话，后续新会话沿用当前语言；AtcSessionSummary 暴露语言。
- ReadbackDispatchCoordinator / ReadbackCorrectionBuilder 输出英文复诵与纠错文本并携带语言；WPF Host 增加全局“通话语言”选择器。
- AtcIntentParser 增加英文复诵字段识别：`runway 36 left`、LEFT/RIGHT/CENTER 后缀及 `maintain 3,000 feet` / `report altitude 3000 feet`。
- 本次未覆盖：完整英文 UI、Core 状态/错误文本、无线电交接诊断文本、AI 候选对话、STT/TTS 播放、真实 Windows/MSFS 验收。R01.01 / R01.03 与 MOD-01 继续 🔄，产品勾选不变。


## 2026-12-22 · V18 复诵播报生命周期（离线 Core）

- 新增 ReadbackPlaybackStatus、ReadbackPlaybackOperationStatus、ReadbackPlaybackResult；AtcSession 增加 Start/Complete/Fail/Cancel 播报状态操作。每次播报使用独立 playbackId，同一会话同时只允许一个活动播报；旧 playbackId 不能完成或取消新播报。
- 播报开始要求当前待复诵指令和 ReadyToSpeak 分发文本一致；播报完成不等于复诵核对通过，错误/取消保留待复诵指令，仍阻止席位交接；新的待复诵指令会取消旧播报。
- 新增 ReadbackPlaybackStarted/Completed/Failed/Cancelled 事件及 ReadbackPlaybackStatus 字段；ReadReadbackHistory 纳入这些事件，事件日志 schemaVersion 升至 3，读取器兼容 1、2、3。Host 复诵历史页可显示已持久化播报事件。
- 本次未接入实际 TTS/音频播放器、Host 播报操作界面或自动播报联动；播报状态目前是 Core API 与离线测试能力。V18 由 ☐ 进入 🔄，R01.05–R01.08 仍为 🔄，产品完成勾选仍为 0；140 追踪项统计更新为 🔄 31、☐ 108。


## 2026-12-22 · R01.03 航司与英文航路识别（离线）

- AtcRequest 新增 ReportedAirline。当前识别国航/中国国际航空、东航/中国东方航空、南航/中国南方航空、海航/海南航空、川航/四川航空、厦航/厦门航空、深航/深圳航空、山航/山东航空、春秋/春秋航空、吉祥/吉祥航空共 10 家中文航司别名，映射为规范中文航司名；不根据未知拉丁前缀、飞机快照回退或冲突呼号猜测航司。
- 英文航线解析会在后续英文字段/请求前停止，包括 maintain/altitude/heading/speed/runway、ready for departure 和 request pushback/taxi/takeoff/landing 等；补充 7 个英文路线/航司测试场景（含 20 条航司别名数据行）。
- 拉丁三字/两字航司代码到航司身份的核实映射、IATA/ICAO/口头呼号区分、英文航司名、读音和完整航司库留给 R10 / MOD-20；Host 暂不显示 ReportedAirline。R01.03 / MOD-01 继续 🔄，产品完成勾选不变。


## 2026-12-22 · R13.01 全角色共享音频队列（离线 Core）

- 新增 AudioRole（ATC、副驾驶、机长、乘务长、客舱乘务员、系统警报，并包含 ATIS 与试听角色）、AudioRequest 和 GlobalAudioQueue。
- 队列线程安全、FIFO；校验角色/语言/请求编号/文本长度，拒绝仍待播报的重复请求编号；Snapshot 返回副本，Clear 清空待播报项。请求编号上限 128 字符，文本上限 4096 字符。
- 当前只有共享队列基础，不合成或播放音频，不做优先级、抢占、过期、分角色音色音量、暂停/恢复或播放历史；Host 和语音适配器尚未消费该队列。R13.01 / MOD-27 进入 🔄，MOD-27 从 ☐ 进入 🔄，完成勾选仍为 0。


## 2026-12-22 · R13.02 / R13.05 / R13.08 优先级与过期（离线 Core）

- AudioRequest 增加 AudioPriority（Routine/Normal/High/SafetyCritical）和可选 UTC 过期时间；GlobalAudioQueue 按优先级降序、同级先入先出排列，TryDequeue 在取队首前丢弃已过期请求，PruneExpired 可单独清理；过期项不会被取用。
- 过期时间必须是有效 UTC；非法优先级/过期时间/角色/语言/编号/文本不改变队列。安全关键请求在队列排序上先于普通客舱广播，但尚未实现已经播放中的抢占，因此 R13.02/R13.08 只进入开发中。
- 三项 R13 追踪项进入 🔄，MOD-28 进入 🔄；R13.03（同通道防重叠）、R13.04（恢复/取消）仍未开始。产品完成勾选仍为 0。


## 2026-12-22 · R13.03 / R13.04 活动播报与单输出防重叠（离线 Core）

- 新增 GlobalAudioManager、AudioPlayback、AudioPlaybackResult 和 AudioPlaybackOperationStatus。管理器复用 GlobalAudioQueue，以单一逻辑输出运行：同一时刻仅一个活动播报，活动期间 TryStartNext 返回 PlaybackAlreadyActive；完成/失败/取消必须使用准确 playbackId，过期或错误 ID 不能影响当前活动播报。
- 完成后释放活动槽但不会自动开始下一条；失败/取消同样释放活动槽。优先级/过期由队列决定；任何通道级并发、活动抢占、暂停/恢复、播放历史和分角色音色音量仍未实现。
- R13.03 与 R13.04 进入 🔄（R13.04 仅有取消能力，缺少中断后恢复策略）；R13.07 仍未开始。产品完成勾选仍为 0。


## 2026-12-22 · R13.02 / R13.04 / R13.08 音频抢占与停止确认（离线 Core）

- AudioRequest 增加 AudioInterruptionPolicy（Cancel/Restart），AudioPlaybackOperationStatus 增加 InterruptionRequired、WaitingForStopConfirmation、Stopped、StopNotRequested；GlobalAudioQueue 增加 TryPeek。
- GlobalAudioManager 在存在严格更高优先级待播请求时请求抢占当前活动播报，但不会直接开始新音频；宿主必须先停止活动播报并调用 ConfirmStopped 确认，随后显式 TryStartNext 才能开始下一条。Cancel 策略丢弃被中断请求，Restart 策略将整段请求重新排队；尚未实现从已播片段继续的 Resume。
- 未实现通道并发、PTT 中断、物理停止验证、分角色音色音量、暂停/恢复、播放历史或实际 TTS；R13.02/R13.04/R13.08 继续 🔄，产品完成勾选仍为 0。


## 2026-12-22 · R13.07 手动暂停/恢复与播放历史（离线 Core）

- GlobalAudioManager 增加 PausePlayback/ResumePlayback，必须使用准确的活动 playbackId；暂停期间活动槽仍被占用，TryStartNext 返回 PlaybackPaused；有抢占停止请求待确认时拒绝暂停/恢复。完成/失败/取消/确认停止清除暂停状态。
- PlaybackHistory 保存终态尝试（Completed/Failed/Cancelled/Stopped）的请求、开始/结束时间、消息和状态，按终态时间排序，最多 1024 条，仅内存保存；ClearPlaybackHistory 清空。暂停/恢复不单独记录为历史条目。
- 没有实际音频暂停/恢复、Host/TTS 接入或历史持久化；R13.07 进入 🔄，产品完成勾选仍为 0。


## 2026-12-22 · R13.06 分角色音频设置（离线 Core）

- 新增 AudioRoleProfile、AudioSettingsUpdateStatus/Result 和 GlobalAudioSettings。八个角色各有内存配置：VoiceId 可选、音量 0–100、语速 0.5–2.0（仅本地输入范围）、样式可选；默认音色/样式未分配、音量 80、语速 1.0。
- UpdateProfile 校验角色、音量、有限语速、音色 ID（<=128）和样式（<=64），裁剪可选文本并将空白归一为 null；非法更新不修改现有配置。Snapshot/GetProfile/Reset 支持读取和恢复默认。
- 当前没有授权音色列表、供应商支持或额度验证、通道映射、语言分支音色、Host 设置界面或 TTS 消费；设置不持久化。R13.06 进入 🔄，产品完成勾选仍为 0。


## 2026-12-22 · R13.06 分角色设置的 Host 界面与本地保存（离线 Host）

- 新增 HostAudioSettingsWorkspace：从 %LOCALAPPDATA%\ChineseAiAtcPro\audio-settings.json 读取/保存带版本号的角色配置；原子写入，缺失文件使用默认值，损坏、超大、版本不支持或无效角色项给出告警并保留默认/有效项，不让 UI 崩溃。
- WPF Host 新增“音频设置...”窗口，可查看/编辑八个角色的 VoiceId、音量、语速、风格，应用保存及全部恢复默认；MainWindow 启动时加载配置并记录状态。
- 窗口明确提示语音服务未接入、无法试听、Voice ID 不验证授权；没有实际 TTS、Provider 语音列表、通道映射或播放控制接入。R13.06 保持 🔄，产品完成勾选仍为 0。


## 2026-12-22 · R13.06 中英文分支音色配置（离线 Host/Core）

- AudioRoleProfile 增加可选 ChineseVoiceId/EnglishVoiceId；默认 VoiceId 仍可作为回退。GlobalAudioSettings.GetEffectiveVoiceId(role, language) 优先使用对应语言覆盖，否则使用默认 VoiceId；空值归一为 null，长度上限仍为 128。
- Host 音频设置窗口增加中文/English Voice ID 输入并在本地 JSON 保存；旧版本已保存文件缺少新增字段时仍可加载（字段为空）。不会验证供应商授权、模型、额度或实际音色是否存在。
- R13.06 保持 🔄，产品完成勾选仍为 0；没有实际 TTS 或试听。


## 2026-12-22 · R13.03 逻辑输出通道与按通道播放（离线 Core）

- AudioRequest 增加可选 OutputChannel（裁剪、最长 64，空值表示默认通道）；GlobalAudioQueue 增加 TryPeekForChannel/TryDequeueForChannel，在每个通道内按优先级与入队顺序选择并清理过期项。
- GlobalAudioManager 改为按通道持有活动播报；默认通道保留原 TryStartNext/ActivePlayback 兼容 API，新增 TryStartNextForChannel、ActivePlaybackForChannel、ActivePlaybacks、IsStopConfirmationPendingForChannel、IsActivePlaybackPausedForChannel。同通道不允许重叠，不同通道可并行；抢占、停止确认、暂停/恢复和终态操作仍以准确 playbackId 定位。
- 通道只是逻辑标识，调用方必须把不同通道映射到不同物理输出；角色到通道设置、Host/TTS 物理输出版定、PTT/片段恢复仍未实现。R13.03 继续 🔄，产品完成勾选仍为 0。


## 2026-12-22 · R13.06 分角色输出通道配置（离线 Host/Core）

- AudioRoleProfile 增加可选 OutputChannel（逻辑输出通道，裁剪、最长 64，空白归一为 null/默认通道）；UpdateProfile 新增 InvalidOutputChannel 校验。默认值保持 null，不改变 R13.06 的现有音色、音量、语速和风格规则。
- Host 音频设置窗口增加“输出通道”输入并保存到本地 JSON；旧文件缺少该字段时使用默认通道。通道只是逻辑标识，仍需 Host/TTS 将该值复制到 AudioRequest.OutputChannel，并保证不同通道对应不同物理输出。
- GlobalAudioManager 仍未读取角色设置；物理设备映射、Host/TTS 接入与实际音频未实现。R13.06 保持 🔄，产品完成勾选仍为 0。


## 2026-12-22 · MOD-20 / R10.01、R10.02、R10.05 初始航司呼号目录（离线 Core）

- 新增 AirlineCallsign 和 AirlineCallsignCatalog，为解析器已有的十家国内航司提供中文名、英文名、ICAO 三字码、IATA 二字码和英文无线电呼号。AtcIntentParser 将已知 ICAO 前缀的拉丁呼号映射到规范中文航司名；未知三字码和 IATA 前缀不虚构航司。
- 这是十家航司的初始子集，不是完整全国航司库；未实现英文无线电名称识别、中英文读法、航班数字读法/匹配、发音和最终完整核实。R10.01/R10.02/R10.05 进入 🔄，R10.03/R10.04 仍未开始。
- MOD-20 从 ☐ 进入 🔄；产品完成勾选仍为 0；44 模块统计变为 ☑️ 0、🔄 12、⚠️ 1、☐ 31；140 追踪项变为 ☑️ 0、🔄 42、⚠️ 1、☐ 97。


## 2026-12-22 · MOD-20 / R10.05 英文无线电呼号识别（离线 Core）

- AtcIntentParser 使用 AirlineCallsignCatalog 的 RadioCallsign 识别英文无线电呼号（如 Air China 1234、Xiamen Air 6789、Air Spring 9012），并将 ReportedAirline 映射到规范中文名。
- 英文名称匹配优先于其内部较短的拉丁呼号匹配，避免 Xiamen Air 6789 同时被误识别为 AIR6789 而产生冲突；仍只按唯一引用的呼号与航司报告，冲突时保持不可信。
- 未实现中英文读法输出、航班数字读音/匹配、别名到航空器呼号的规范匹配或完整官方核实；R10.03/R10.04 仍未开始，R10.05 继续 🔄。


## 2026-12-22 · MOD-20 / R10.03、R10.04 呼号称读与规范化（离线 Core）

- AirlineCallsign 增加中文简称（沿用现有解析别名），AirlineCallsignCatalog 增加 TryResolveCallsign / TryNormalizeCallsign：识别 ICCAO、中文全称/简称和英文无线电呼号，拆分航司与确切航班号，保留前导零和可选尾字母；IATA 前缀不参与。
- 新增 AirlineCallsignReadout.TryRead，生成中文（国航幺两三四）和 English（AIR CHINA one two three four）数字读法；只接受纯数字航班号，尾字母暂不支持，未接入 TTS。
- 规范化键尚未接入 AtcSessionManager 呼号路由/会话匹配；R10.03/R10.04 进入 🔄，产品完成勾选仍为 0。


## 2026-12-22 · MOD-20 / R10.04 会话与复诵的航司别名匹配（离线 Core）

- AtcSessionManager 和 ReadbackVerifier 使用 AirlineCallsignCatalog 的规范化键比较呼号；已知中文全称/简称、英文无线电呼号和 ICAO 三字码可匹配同一航司同一航班。未知格式仍回退到去空白/大小写规范化；IATA 前缀不匹配 ICAO。
- AtcSession.ProcessPilotMessage 在别名与航空器呼号规范化后相同时，将响应/历史使用的呼号改写为该会话的航空器呼号，保持会话、复诵与许可上下文一致；AtcSessionManager 通过航空器键和按呼号路由均可识别别名。
- ReadbackVerifier 接受已知别名回读，读错或不同航司仍判为错误；维护测试更新了原先把"国航1234"当作 CCA1234 错误呼号的旧预期。运营许可门仍保持精确呼号安全检查。


## 2026-12-22 · MOD-20 / R10.03、R10.04 航班号尾字母读法（离线 Core）

- AirlineCallsignReadout 支持航班号尾部字母：数字按所选语言逐位读，尾字母使用 ICAO 英语字母表（ALFA/BRAVO/…/ZULU）。中文示例"国航幺两三四 ALFA"，English 示例"AIR CHINA one two three four ALFA"。
- 依据公开的民航无线电通话规范，航班子号字母采用 ICAO 英语标准字母；中文呼号前缀仍沿用现有产品别名，官方中文无线电呼号核实仍未完成。
- R10.03/R10.04 保持 🔄，产品完成仍为 0。


## 2026-12-22 · MOD-20 / R10.02、R10.03 中文无线电台呼号（离线 Core）

- AirlineCallsign 增加 ChineseRadioCallsign，与常用中文简称分开；初始十家航司采用公开资料交叉核对的中文电台呼号：国航、东方、南方、海南、四川、白鹭、深圳、山东、春秋、吉航。
- AtcIntentParser 的中文航司识别改由目录驱动，同时接受中文全称、常用简称和中文电台呼号；AirlineCallsignReadout 的中文读法改用中文电台呼号。
- 公开资料存在差异（例如吉祥航空历史/现行资料及英文呼号），仍需以授权官方数据最终核实；IATA、英文无线电呼号、航班号尾字母和会话/复诵别名匹配仍按既有规则。
- R10.02/R10.03 保持 🔄，产品完成仍为 0。


## 2026-12-22 · MOD-04 / R02.04、R17.04 全国原创区调骨干第一批（离线数据）

- 正式 frequency-plan 0.2.0 首次填充区调层：7 个模拟大区、85 个候选城市 + 182 个机场服务区（合计 267 个节点）、267 个 ACC 扇区与 267 个原创频率、534 条 ACC 交接边。每节点一个 ACC；频率 130.000–136.650 MHz、25 kHz 步长、COM1、全局唯一。
- 182 个无已验证城市标签的机场先建立项目服务区节点；节点名称不代表真实行政城市或真实扇区边界。拓扑为七地区枢纽—辐射加七枢纽环。机场、终端席位和机场→终端→ACC 正式路线仍为 0。
- 新增可复现生成器和 4 项数据验证测试；FrequencyPlanValidator 0 错误、仅机场未填充警告。R02.04/R17.04 进入 🔄，MOD-04 进入 🔄；R02.07 仍为 ☐。
- 产品完成勾选仍为 0；44 模块统计变为 ☑️ 0、🔄 13、⚠️ 1、☐ 30；140 追踪项变为 ☑️ 0、🔄 46、⚠️ 1、☐ 93。


## 2026-12-22 · MOD-04 / R02.08 频率计划覆盖报告（离线 Core/CLI）

- 新增 FrequencyPlanCoverageReport、FrequencyPlanCoverageStage 和 FrequencyPlanCoverageReportBuilder；报告给出目标/已登记机场、机场标准席位、城市/服务区节点、ACC 扇区、有效 ACC 频率、未配置/无效频率、交接路线、校验错误/警告和覆盖阶段。
- Demo 新增 frequency-coverage [--markdown] 命令，读取正式 data/frequency-plan.json 并输出 JSON/Markdown。当前结果为“仅区调骨干”：0/270 机场、0/1350 标准席位、267 个 ACC、267 个有效频率、0 个未配置频率、534 条区调交接路线、0 错误/1 个机场未填充警告。
- 报告明确区分部分覆盖与完整覆盖；当前不改变产品完成勾选或模块统计。R02.08 继续 🔄。


## 2026-12-23 · R02.05、R02.07 机场频率与全国频率网络（schema v2）

- 用户明确要求机场频率也要写入：频率编制以项目 `airportRecordId` 为准，不等待 MSFS 设施证据；模拟器绑定仍由独立映射账本核验。此前 `simAirportIdent` 必填是错误耦合，已改为 schema v2 中可选。
- 正式计划 0.3.0 新增 270 个机场、1350 个 DEL/GND/TWR/DEP/APP 标准席位、1350 个机场原创频率和 1890 条机场/终端交接路线；连同原有 267 个 ACC，共 1617 个启用频率、2424 条路线。城市/服务区终端引用均已绑定。
- 新增 6 项测试；Core 908/908。R02.05、R02.07 进入 🔄；R02.04、R17.04 继续 🔄；产品完成仍为 0。统计更新为 44 模块 0/13/1/30、140 追踪项 0/48/1/91。
- MSFS 设施绑定、Host/COM 实机、APRON/并席和真实航线逐段覆盖仍待完成；频率计划的数据完整不等于产品验收。


## 2026-12-23 · MOD-02 / R02.08 Host 缺项与覆盖面板（开发完成）

- Host 新增覆盖面板，读取本地频率计划、机场目录和映射账本，分别显示频率计划覆盖和机场设施映射覆盖。频率计划页显示 270/270 机场、1350/1350 标准席位、267 城市/服务区、267 ACC、1617 个有效频率、2424 条路线、缺失/无效频率和校验问题；机场设施页显示 0/270 已核验、270 待处理、匹配状态、几何计数和未解决机场。
- 频率覆盖报告新增总有效频率字段；新增 3 项 Host.Core 测试；Core 908/908、Host.Core 37/37、Python 11/11。R02.08 进入 ☑️（开发口径），MOD-02 仍为 🔄；开发统计更新为模块 1/12/1/30、追踪项 6/42/1/91。新增电脑验证 PC-19；完整产品验收仍为 0/44。


## 2026-12-23 · MOD-05 / R02.03 APRON/GND 并席（开发完成）

- 270 机场新增 APRON 逻辑席位，与 GND 合并为同一通信组；每场 6 个逻辑席位、5 个通信组；新增 DEL→APRON→GND 与 GND→APRON 交接，机场/终端路线 2430 条，总路线 2964 条。
- 计划 0.4.0；有效频率仍 1617。校验器增加同机场、启用、双向互认、同频/同间隔/同 COM 的合并组检查。
- Core 911/911、Host.Core 37/37；R02.03 进入 ☑️（开发口径），MOD-05 仍 🔄；开发统计 7/42/1/90；电脑验证 0/19（5 项可开始）；完整产品验收 0/44。


## 2026-12-23 · MOD-05 / R01.02 七类席位中文专业用语库（开发完成）

- 新增 SeatPhraseologyLibrary，覆盖 DEL、APRON、GND、TWR、DEP、APP、ACC；每席含首次联系提示和至少两条中文专业用语示例，示例携带安全门控标记。
- AtcResponseEngine CheckIn 回复按席位追加首次联系提示；既有安全短语和英文模式保持兼容。Core 919/919；新增 8 项测试。R01.02 进入 ☑️（开发口径），MOD-05 达成 ☑️（开发口径）；产品开发统计 8/41/1/90，完整产品验收仍 0/44。


## 2026-12-23 · MOD-02 / R02.02 机场身份、省区、模拟器标识及状态（开发完成）

- 审计确认机场身份目录和校验器覆盖稳定 ID、名称、省区、民航地区、机场目录状态、定期航班状态、模拟器标识和匹配状态；270 条记录通过现有校验。
- 实际模拟器标识仍为 0/270，逐机场定期航班状态未核验，MSFS 绑定继续由 PC-01 处理；本项 ☑️ 仅表示开发完成。新增 4 项边界测试；Core 923/923。产品开发统计更新为 9/40/1/90。


## 2026-12-23 · MOD-04 / R17.04 正式频率计划逐段路线解析（离线子范围完成合并）

- 新增 FormalFrequencyRouteResolver，读取正式频率计划 0.4.0 的机场/终端/ACC 席位、APRON/GND 并席、频点和交接边，对已解析路线和调用方逐段提供的 ACC 责任席进行逐段验证。
- 新增 9 项测试；Core 932/932、Host.Core 37/37。R17.04 继续 🔄，不代表完整线路/扇区自动解析、实际飞行计划、COM/实机或自动转频已完成。

## 2026-12-27 · MOD-39 / R16.09 离线账号交互补充

- 原有手机/邮箱账号能力要求保留在 Core 服务边界，不能视为删除。
- 当前离线参考 Host 采用任意用户名作为登录、注册和找回密码入口，用户名 1–32 字符、去首尾空白并拒绝控制字符，不要求手机号、邮箱或验证码。
- 离线账号可选以 schema v1 文件保存密码哈希，用户名找回密码会撤销旧会话；Host 可选使用 Windows 当前用户 DPAPI 保护记住登录。真实云账号、短信/邮件、跨设备会话和 Windows/网吧验证仍未完成。


### 2026-12-31 · 实时机场身份与地图

正常连接以模拟器实时设施为依据，禁止以预扫描账本为前置条件。机场身份与设施图可独立于项目原创席位/频率绑定显示；无绑定、冲突或缺少必要证据时，不提供未经验证的管制授权。历史映射工具保留为诊断用途。
