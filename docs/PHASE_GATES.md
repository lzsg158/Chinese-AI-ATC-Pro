# Development Phase Gates

Last updated: 2026-12-17

## 2026-12-17 · 当前工作顺序

用户已确认 V2 阶段三继续按原清单推进，技术复杂性由软件后台处理。R05.03 的设施接收和 Bridge 进程适配已有离线实现，实机仍需 Windows/MSFS 验证。当前 MOD-01 / R01.10 已有 fail-closed 许可审核门、AtcSession 审计接线、证据新鲜度最终时刻校验，以及 SimConnect 原始环境天气字段和 Host 强类型接收。天气观测不是机场 METAR/RVR，周边飞机交通、机场级天气解释、跑道占用、生产证据提供器和实机验收仍未完成；不代表 R01.10 或阶段三完成。R01.09 已具备本地持久化、通话/复诵查询、搜索和 JSONL 导出 Core 能力。外部模拟器、Windows、网络和第三方机模故障不作绝对零故障保证；软件必须隔离并安全降级。实测仍按下方 AIRMAP、LIVE 清单登记。

## 2026-12-17 · V2 阶段二送审（历史记录）

V2 阶段二技术设计与离线复核已完成，等待用户确认。阶段三暂停，保留既有实现，不自动恢复编码。本次[评审记录](STAGE_2_REVIEW.md)覆盖技术方案、数据与接口、依赖、兼容和验证路径。需要用户确认后才能恢复阶段三。既有 44 个产品模块、140 个追踪项、工程里程碑及实机验收条件各自保持原状态。用户确认架构不会自动开通服务、签发备用规则或批准正式发布。

## 2026-12-17 · 工作顺序依据

当前按用户要求先完成 V2 阶段二技术架构，暂停阶段三正式开发。保留已有实现和历史验收记录，阶段二完成并经用户确认后再恢复编码。方案 B 继续允许把依赖 Windows、MSFS、地景和机模的验证列入发布前清单。历史授权及已经通过的离线回归不能替代阶段二评审。

阶段二沿原清单记录每项架构的需求归属、数据与接口、依赖和降级、待确认事项及实机验证方法。先按 ARCH-201 至 ARCH-204 顺序复核，再对照已有需求检查未覆盖的架构事项。不得因某个子任务已有代码或已完成文档就标记产品完成。

## 2026-12-16 · 方案 B 的阶段推进规则

V2 阶段二技术架构研究已经开始。用户同意将实机依赖后置，允许后续离线工作按依赖顺序推进。此规则覆盖旧版“前一阶段未全部实测不得开始下一阶段”的限制。工程里程碑 0–7 与用户 V2 三阶段分开记录。下列条件用于最终验收，不能凭进入下一阶段提前打勾。

1. All in-scope requirements implemented in real code.
2. Automated tests for normal, failure and boundary cases.
3. All relevant integration and compatibility tests, including deferred live tests before release.
4. Updated requirements, roadmap, status and handoff documents.
5. A successful commit to the canonical `main` branch.
6. Successful [CircleCI Release build and test jobs](TESTING.md) for that exact code commit, including applicable Windows checks.
7. An explicit phase acceptance record.

A mock, empty interface, sample data, design note or successful compile alone does not pass a phase gate. If required hardware/software is unavailable, the relevant phase cannot be declared complete; it remains blocked pending that environment.

## Phase 0 — Prototype and engineering foundation

**Status: Accepted**

- Deterministic Chinese intent parsing and conservative response baseline.
- .NET Core prototype, console demo and offline phone demo.
- Automated test project and GitHub Actions.
- Project requirements, architecture and development documentation.

Acceptance evidence:
- Foundation commit: `258d255ab780471f30566aa7d50894263dbe2441`.
- CI: 7 tests passed.

## Phase 1 — Chinese ATC Core and controller workflow

**Status: ACCEPTED — closed on 2026-12-15**

### Scope

Complete the simulator-independent deterministic ATC Core and its controller workflow. This phase does not claim real MSFS connection, COM radio I/O, STT/TTS playback, national airport network population or final desktop UI.

### Accepted subcomponents

- Structured text readback verification for callsign, runway, altitude, heading and speed.
- Flight-phase state machine and logical controller handoff.
- Versioned fictional frequency-plan model and validation.
- Core automatic/manual frequency-handoff coordinator.
- Core automatic/manual-click/push-to-talk readback dispatch, with duplicate protection.
- Deterministic Chinese correction phraseology for incorrect/incomplete readbacks, tied to the original instruction ID and expected values.
- Unified in-memory session event journal with event/session/correlation IDs, monotonic sequence, timestamps and read-only access.
- Deterministic Chinese/English phraseology and parser coverage for all seven controller positions and nine agreed Core intents, including Chinese numerals, routes, flight levels and untrusted/conflicting value rejection.

Latest accepted Core implementations:
- M1-05 commit: `b54cb07f34a5a89f252f188dfd4f2b8d52f40189`; CI: 102 passed, 0 failed, 0 skipped.
- M1-06 commit: `ecb4689814d2cf1975a1ae367dbff05a9183e0d1`; CI: 110 passed, 0 failed, 0 skipped.
- M1-07 commit: `f9321da58a5c9f69e379a8e035b0f90d1d323a4e`; CI: 121 passed, 0 failed, 0 skipped.
- Dispatch and correction results are text payloads only; TTS audio playback is not implemented. The event journal is in-memory; durable storage/search/export are not implemented.

### M1-09 and final Phase 1 acceptance — completed
- [x] End-to-end pilot request, controller response, readback dispatch, incorrect readback, Chinese correction, correct verification, phase transition and radio-backed logical handoff.
- [x] Verify event IDs, session IDs, sequence ordering and correlation across the integrated workflow.
- [x] Verify stale phase changes cancel pending handoffs and late radio confirmations cannot change the active controller.
- [x] Validate malformed pending instructions, runway/altitude/heading/speed boundaries, malformed correction results and initial active-controller assignment.
- [x] Validate radio adapter read/tune/activate exceptions; logical ActiveStation remains unchanged unless the target active frequency is freshly verified.
- [x] Run final Release build and exact-commit CI acceptance.

### Phase 1 final acceptance record
- Accepted Core implementation commit: `dc2d62f34500bb74f6c67ddf6ff883f1f462330d`.
- Exact-commit GitHub Actions run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49559389225.
- Release build: succeeded, 0 warnings, 0 errors.
- Automated tests: 220 passed, 0 failed, 0 skipped.
- Full report: `docs/PHASE_1_ACCEPTANCE_REPORT.md`.

### Phase 1 acceptance condition
**Satisfied. Phase 1 is accepted and closed.** Offline architecture and planning may proceed under Option B. The accepted scope is the simulator-independent deterministic Core and logical workflow; real speech, physical UI input, COM I/O, MSFS runtime integration and national data population remain explicitly outside this phase.


## Phase 2 — Nationwide MSFS airport mapping and project-authored ATC network

**Status: Offline planning allowed. Live mapping acceptance outstanding.**

Scope:
- Map the 270 candidate mainland transport-airport records to MSFS 2024 airport facility/scenery identifiers.
- Identify default scenery, supported installed third-party scenery, facility-only matches and unavailable/unmatched cases.
- Record which airport geometry elements are actually readable through supported MSFS interfaces or scenery adapters.
- Build project-authored airport controller positions, city terminal nodes, ACC sectors, fictional frequencies and handoff routes.
- Do not require external proof of primary service city, physical administrative location or scheduled-service status.
- Never import real-world frequencies, procedures or handoff tables; never populate the project's frequency plan from MSFS airport frequency fields.
- Validate all records and show unsupported/missing geometry honestly.

Existing groundwork:
- The repository contains 270 candidate airport records.
- Current simulator-scene/facility matches verified: 0/270.
- The legacy 88/270 primary-city source mappings and administrative-location worklog are archived historical research, not current mapping progress.
- The production fictional frequency plan 0.5.0 now contains 7 regions, 267 city/service-area nodes, 267 ACC sectors, 270 airports, 1620 logical airport positions (six roles per airport), 1350 communication groups (APRON merged with GND), 1617 project-authored enabled frequencies and 2964 handoff routes. Frequencies use role-banded ranges, a fixed-seed deterministic assignment, region-level uniqueness, and explicit exclusion of reserved/fallback channels. Airport rows use project `airportRecordId`; `simAirportIdent` is optional in schema v2, and MSFS facility/scene evidence remains a separate mapping-ledger requirement (current 0/270). The frequency plan is complete for its data scope; this does not claim live MSFS or COM acceptance.
- Frequency-network provenance and limitations: [FREQUENCY_NETWORK_DESIGN.md](FREQUENCY_NETWORK_DESIGN.md).

User V2 planning gates are separate from this engineering roadmap:
1. V2 Stage 1: requirements and nationwide airport coverage. Deferred live mapping remains a release requirement.
2. V2 Stage 2: research and confirm technical architecture, SDK/API access, data structures, aircraft/scenery compatibility and module dependencies.
3. V2 Stage 3: formal product implementation after the user's required authorization.

## Phase 3 — Speech and AI dialogue

**Status: Planned. Offline tasks may proceed once their dependencies and authorization are in place.**

- Doubao STT/TTS integration.
- Authorized voice-ID discovery, preview and controller/cabin voice profiles.
- Actual spoken readback and controller playback.
- Global audio queue, priority, interruption and resume.
- AI language understanding constrained by deterministic Core validation.

## Phase 4 — MSFS 2024 SimConnect Bridge

**Status: Planned. Offline tasks may proceed once their dependencies and authorization are in place.**

- Independent Windows Bridge process.
- Simulator connection lifecycle and telemetry.
- Real COM active/standby observation and tuning.
- Manual cockpit tuning detection.
- Actual MSFS 2024 end-to-end tests and aircraft capability detection.

## Phase 5 — Radar, traffic, airport map and taxi guidance

**Status: Planned. Offline tasks follow their dependencies.**

- Simulator traffic and own-aircraft tracking.
- Radar vectoring and conflict monitoring.
- Independent airport map.
- Green in-sim taxi arrows and HUD guidance.
- Default and third-party airport geometry/parking compatibility.

## Phase 6 — Copilot, airline, cabin, weather and flight analysis

**Status: Planned. Offline tasks follow their dependencies.**

- Airline callsigns and pronunciation.
- Copilot checklists and takeoff/landing callouts.
- Captain PA and bilingual cabin announcements.
- Catering announcements and destination introduction by the purser before approach.
- Weather/ATIS, flight recording, replay and landing analysis.

## Phase 7 — UI, accounts and release

**Status: Offline preparation allowed. Release blocked pending full acceptance.**

- Complete desktop dashboard and module UI.
- Diagnostics.
- Phone/email account services.
- One Windows installer for home and internet-cafe use.
- Update, compatibility, security and release acceptance.

## Current instruction

The simulator-independent Core remains accepted. Option A governs airport data sources. Option B governs scheduling. The user has authorized continued V2 Stage 3 development against the existing product checklist. Continue in dependency order, prefer offline work while Windows/MSFS validation is unavailable, preserve all deferred live gates, and do not create out-of-scope features or alter product completion counts. Do not resume external city or administrative-location research.


## V2 Stage 1 execution note — 2026-12-16

- All 270 entries still need documented decisions. Outstanding live work is tracked below.
- The automatic identity rule is being corrected to follow the official SimConnect field semantics: `REGION` is an ICAO region identifier; `COUNTRY` is a separate airport field. Do not compare `REGION` with the country code `CN`.
- Rule v2 requires a China value in `COUNTRY`, a two-letter ICAO `REGION` matching the first two letters of a standard four-letter airport ICAO ident, a consistent ICAO+Region key across inventory/root/result, unique exact normalized name, complete global scan, valid coordinates and optional catalogue ICAO agreement.
- Microsoft references: [SIMCONNECT_DATA_FACILITY_AIRPORT](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_data_facility_airport/) and [AIRPORT REGION / COUNTRY members](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/).
- Current real-simulator coverage remains 0/270. Source implementation and hosted tests cannot substitute for Windows SDK compilation and a live MSFS 2024 scan.

- AIRMAP-003 groundwork: a read-only MSFS 2024 local package inventory scanner now reads UserCfg.opt/InstalledPackagesPath, package manifest/layout and airport package ICAO candidates. It does not prove VFS mount state or visual scenery; actual simulator review remains required.

- Latest source CI: .NET run #49700837125 passed 267/267 Core tests and both Release builds; SDK portable run #49700837211 passed C++ portable tests and the scenery-package PowerShell fixture test. These historical checks do not count as live mapping acceptance.

- Manual review workflow: review-facility and review-scene CLI commands are implemented and passed exact-commit CI #49701426901. Scene review is blocked until facility identity is verified and requires evidence SHA-256 plus package ID for verified visual-scene statuses.

- Exact CI for automatic native-bridge build orchestration and review CLI: .NET #49701917094 and SDK portable #49701917226 passed. The Windows native build and live simulator mapping gate remain open.

- No-exact-name manual mapping is implemented: search-facilities queries the complete scan; review-facility --scan can attach a selected facility to a no-exact-name airport only when the per-airport evidence digest matches. Exact-commit CI #49703362221 passed 269 Core tests and all CLI smoke tests.

<a id="deferred-live-checks"></a>
## 发布前实机验收清单

> 这里是发布门禁的归集。逐项需要电脑操作的任务、当前可开始项和记录模板见 [PC_VERIFICATION.md](PC_VERIFICATION.md)；开发完成状态见 [HANDOFF.md](HANDOFF.md#44-个模块与逐项状态)。

⚠️ 表示等待实测，保留已通过的离线子任务。验收记录需能追溯到代码提交、运行环境、测试步骤、预期与实测结果、受限能力和证据位置。未核验、无精确名称、确认不可用三种状态分别统计。

| 任务 | 状态 | 通过条件 |
|---|---|---|
| AIRMAP-001 | ⚠️ | 官方 SDK 与 MSVC x64 原生构建，运行 MSFS 2024，取得完整设施清单、详情和扫描证据 |
| AIRMAP-002 | ⚠️ | 270 个候选逐条记录经证据确认的设施身份或可解释的未匹配、不可用结果，冲突处理可追溯 |
| AIRMAP-003 | ⚠️ | 分别记录默认、已安装第三方地景来源与实际可见性，记录跑道、滑行网络、机坪、停机位和廊桥可读能力及限制 |
| AIRMAP-004 | ☐ | 汇总实测账本、缺项和覆盖报告，核对目录、证据、测试和 main 提交，完成阶段一验收记录 |
| LIVE-01 | ⚠️ | Bridge 连接、重连、遥测与 COM 主备读写、驾驶舱手调、三种复诵与两种转频组合及失败降级 |
| LIVE-02 | ⚠️ | 默认、付费及可兼容修改版机模的能力矩阵，手动接管、导航周期差异、飞行计划与自动驾驶联动 |
| LIVE-03 | ⚠️ | 雷达、可枚举交通与多人目标、机场地图、实际滑行提示、天气和 ATIS 数据可用性 |
| LIVE-04 | ⚠️ | 真实语音输入输出、角色播报与中断、检查单、记录回放和着陆分析的全航程联调 |
| LIVE-05 | ⚠️ | 统一安装程序在家庭与网吧环境的检测、升级、配置、退出清理和卸载，云服务异常下本地管制连续性 |

上表按场景归集既有要求，逐项验收仍以 [需求](REQUIREMENTS.md) 和 [测试规范](TESTING.md) 为准。任何应验未验或影响发布的问题仍未处理时，禁止正式发布。

## 2026-12-17 · 用户确认的产品可靠性与操作体验原则

- 正常游戏流程不得主动制造故障、转频失败或导航数据冲突；故障注入仅可用于隔离自动化测试，不得成为游戏玩法。
- 发布前必须消除已知软件缺陷和未解决的数据冲突，并以自动化、集成、兼容性及实机证据验证正常流程和恢复能力。
- 机场身份、席位、全国区调、原创频率、AIRAC 兼容和备用管制由项目内部统一设计和管理，不把技术选择或诊断任务交给用户。
- 支持的导航版本由软件自动识别、映射和标准化；保持用户当前有效飞行计划意图，不静默篡改航路，不伪造未知航点。
- 正常转频默认全自动，后台处理恢复和安全降级；未经审核授权的备用席位不得启用。
- 正常 UI 不展示内部实现复杂性。只有外部环境实际限制当前能力时才给出简短状态提示。
- MSFS、Windows、网络和第三方机模的外部故障无法被软件绝对保证为零；必须隔离、自动恢复或安全降级，不能伪造数据。

本原则不降低原五项验收门槛，也不允许把未实测功能标记为完成。
