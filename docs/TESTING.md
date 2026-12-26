# Testing and Acceptance Policy

## Current automated test setup
- Test projects: tests/ChineseAiAtc.Core.Tests and tests/ChineseAiAtc.Host.Core.Tests
- Framework: MSTest on .NET 8.
- **当前自动构建平台（2026-12-25 已实测）**：GitHub Actions 工作流 [windows-linux-ci.yml](../.github/workflows/windows-linux-ci.yml) 已在提交 `90f9903` 上两个作业成功，运行 [Acceptance CI #51670233358](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51670233358)。`ubuntu-22.04` 执行 Linux 离线验收并上传机场覆盖报告；`windows-2022` 复用 `tools/ci/windows-acceptance.ps1`，构建 WPF Host、运行 Host 工作区测试并执行官方 SDK 原生编译/打包，同时上传 `sdk/out/ci-native` 证据。按用户要求暂停 TeamCity 新触发；CircleCI 仅保留历史配置和记录。
- 首次 GitHub Actions 运行 [#51669480035](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51669480035)（提交 `2e75c3d`）：Linux success，Windows failure；失败原因是 Windows PowerShell 子进程不认识 `sdk/build.ps1` 中的 `Get-FileHash`，而官方 SDK 安装、MSVC 编译链接已经成功。修复提交 `90f9903` 将哈希计算改为 .NET `SHA256` 后复跑两作业成功。
- 通过运行的 Windows 证据：`OFFICIAL_SDK_NATIVE_BUILD=PASS`、`LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session.)`、`BRIDGE_SHA256=64D678F4EC5239729EBE0221D67889B3F61F91B23A4CEDFAACF4A6A909906493`；生成 `ChineseAiAtcPro-BridgeMonitor-win-x64.zip`（构建产物，不是第二安装程序），工件 `airport-coverage-report.zip` 与 `windows-native-evidence.zip`。
- 当前工作流触发：`main` push 和 `workflow_dispatch`；纯文档提交使用 `[skip ci]`。历史 CircleCI 的 `[windows-test]` 规则仅作对照。该 CI 通过不代表 Windows 桌面人工验证、MSFS 2024 实机、真实 COM、真实音频或安装程序验收；电脑验证仍 0/19。
- 下文旧 Actions/CircleCI/TeamCity 记录仅作历史保留。

### Historical engineering results
- Engineering foundation commit 258d255ab780471f30566aa7d50894263dbe2441: 7 passed, 0 failed, 0 skipped.
- Structured readback commit 67bd2b9111434defd50c5909549de78c802066a3: 17 passed, 0 failed, 0 skipped.
- Flight-phase/handoff implementation commit bc20546261236021829ba7a2632ee188fed76e99: 53 passed, 0 failed, 0 skipped.
- M1-02 CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49533020732.

## Environment limitation
CircleCI Windows 作业覆盖离线回归、官方 SDK 编译和工程诊断打包。模拟器联调仍须在 Windows 上运行真实 MSFS 2024 并记录证据。

## Required checks for every code change
1. Restore and build the affected .NET projects in Release configuration.
2. Run automated unit tests.
3. Add regression tests for every fixed defect.
4. Validate JSON data against its schema when data files change.
5. Run integration tests with fakes/mocks for external interfaces.
6. Run simulator integration tests on Windows with MSFS 2024 before marking SimConnect features complete.
7. Record unsupported capabilities and test limitations honestly.
8. Update docs and acceptance status.

## Test layers
- Unit: parser, normalization, state transitions, validators, readback comparison, frequency lookup and data schemas.
- Component: voice scheduler, traffic aggregation, flight recording, replay and diagnostics.
- Integration: SimConnect Bridge IPC, COM read/tune, airport facilities and simulator weather.
- End-to-end: complete flight flows from clearance request through taxi, departure, enroute, arrival and shutdown.
- Compatibility: default aircraft and each third-party aircraft/scenery combination that is actually tested.

## M1-02 flight-phase and handoff regression coverage
- Allowed and disallowed phase transitions.
- Stale expected-phase rejection.
- Duplicate and Unknown phase rejection.
- Phase-to-controller mapping.
- Active/expected/pending controller state separation.
- Handoff blocked by a pending readback.
- Correct readback unlocks handoff initiation.
- No active controller change before verified COM frequency.
- Stale handoff cancellation when the flight phase changes.
- Initial controller selection cannot bypass the handoff workflow later.
- Result: 53 tests passed, 0 failed, 0 skipped in CI run 49533020732.

## Safety-focused regression tests
- Never issue takeoff/landing clearance when required runway, weather or traffic inputs are missing or stale.
- Never mark a readback complete when a protected item mismatches or is missing.
- Never begin a controller handoff while a protected readback is pending.
- Never confirm a controller handoff before the active COM frequency matches the target.
- Never fabricate position, weather, navigation or aircraft telemetry.
- Never let one unsupported aircraft capability crash unrelated ATC functions.
- Never allow two voice messages to overlap on the same output channel.

## Completion rule
A feature is accepted only when implementation, tests, relevant compatibility checks, documentation and a successful commit to main are complete. Build success alone is not feature acceptance.


## M1-03 frequency and radio regression coverage
- Deserialize/serialize the versioned frequency plan and COM-unit enum values.
- Validate the fictional sample catalogue and report an empty production master as a warning rather than inventing national coverage.
- Validate COM band bounds, 0.001 MHz precision, 25 kHz raster and 8.33 kHz channel labels.
- Reject duplicate enabled frequency assignments within a region; allow reuse across separate regions.
- Validate airport-to-city, city-to-region, terminal-position, ACC-sector and handoff-route references.
- Reject routes not present in the catalogue and routes whose source is not the current active controller.
- Block radio handoff while protected readback is pending.
- Manual transfer tunes standby only and waits for active-frequency verification.
- Automatic transfer re-reads standby after tuning, activates it, re-reads active frequency and confirms only on an exact match.
- Radio unavailable, wrong COM unit, tune failure, stale observation or active-frequency mismatch never changes ActiveStation.
- Actual SimConnect COM I/O requires separate Windows/MSFS 2024 integration tests.
- M1-03 CI acceptance: commit 00563310fe21027abe9a5d718bd6d5deba4de532; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49538822829; Release build succeeded; 84 passed, 0 failed, 0 skipped.


## M1-04A airport identity catalogue regression coverage
- Load the official 270-record airport catalogue from the repository data file.
- Assert 270 unique internal IDs and 270 unique airport names.
- Assert source-page provenance covers all 27 CAAC directory pages.
- Assert city, per-airport scheduled-service status and MSFS scene identifiers remain explicitly unverified rather than guessed.
- Reject duplicate airport names.
- Reject a simulator identifier when the record is not marked as a verified scene match.
- Reject any policy that permits copying or importing real ATC frequencies.
- Round-trip the full 270-record JSON catalogue.
- M1-04A acceptance: commit 3701607bcd9f5474ae491bbfc0d5c31b4b060869; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49541858505; Release build succeeded with 0 warnings/errors; 91 passed, 0 failed, 0 skipped.


## M1-04B1 city-mapping regression coverage
- Verify exactly 10 airport-to-city mappings are marked verified and each has a source URL.
- Ensure unverified city records keep both cityName and cityMappingSourceUrl null.
- Reject a verified city mapping without a source URL.
- Preserve scheduled-service and MSFS scene identifiers as unverified until separate evidence exists.
- M1-04B1 acceptance: commit 2c98045cc24629abc927205ed818f828f1c47563; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49543732052; Release build succeeded with 0 warnings/errors; 93 passed, 0 failed, 0 skipped.


## M1-04B2 second city-mapping batch
- Assert the catalogue contains exactly 20 verified airport-to-city mappings.
- Assert the exact city names for the additional 10 airports: Tianjin, Nanjing, Changsha, Chongqing, Qingdao, Haikou, Sanya, Zhengzhou, Xiamen and Jinan.
- Assert every verified city mapping retains an HTTP(S) evidence URL.
- Assert the other 250 city mappings remain explicitly unverified.
- Keep all MSFS scene identifiers unverified until an actual MSFS 2024 scenery inventory or simulator test is available.
- M1-04B2 acceptance: commit b78bd6d3c35d252ed1f19c4d17675ad906741ef9; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49544848747; Release build succeeded with 0 warnings/errors; 93 passed, 0 failed, 0 skipped.


## M1-08 deterministic phraseology/parser regression coverage
- Seven controller positions: Chinese names, English names and DEL/GND/APRON/TWR/DEP/APP/ACC abbreviations.
- Nine Core intents: Chinese and English request/report variants.
- Station-specific Chinese check-in response labels for all seven positions.
- Safe deterministic response text and operational-validation flags for all nine intents; takeoff and landing requests are explicitly not clearances.
- Chinese spoken-number parsing, digit-by-digit runway values, grouped thousands, metric altitude conversion and FL flight levels.
- Structured route extraction with following-field boundary checks.
- Current-message callsign precedence and aircraft snapshot fallback.
- Conflicting callsigns, runways, altitudes and duplicate identical values; invalid runway and heading boundaries.
- Conflicting/out-of-range data cannot be silently replaced by aircraft snapshot values.
- Readback regression: conflicting runway values cannot pass verification; grouped thousands emitted by the readback formatter can be verified.
- M1-08 code acceptance: commit 85f25306e526c527fabf3085a71940bbb32af894; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49556169280; Release build succeeded; 193 passed, 0 failed, 0 skipped.


## M1-09 end-to-end workflow and final Phase 1 acceptance
- Full integrated flow: pilot taxi request → controller response → manual readback dispatch → incorrect protected readback → Chinese correction → correct readback verification → phase transition → radio-backed logical handoff.
- Ground → Tower → Departure handoffs verify active-frequency matching before logical controller changes.
- Event journal assertions cover stable session/event IDs, monotonic sequence, timestamps, message/response correlation, instruction correlation and handoff start/completion correlation.
- Phase changes during a pending handoff cancel the stale target; late radio confirmation is rejected and cannot change ActiveStation.
- Instruction validation rejects missing IDs, unknown callsigns, invalid runway tokens, and out-of-range altitude/heading/speed.
- Correction builder rejects null/malformed/duplicated/inconsistent mismatch collections and numeric values that cannot be safely formatted.
- Radio adapter failure tests cover ReadState, TuneStandby and ActivateStandby exceptions. The logical active controller remains unchanged unless a fresh matching active-frequency observation is received.
- Parser false-positive regression tests cover handoff wording, taxiway reports and generic regional-weather wording.
- Final accepted Core commit: `dc2d62f34500bb74f6c67ddf6ff883f1f462330d`.
- Exact CI: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49559389225.
- Release build: 0 warnings, 0 errors. Test result: 220 passed, 0 failed, 0 skipped.
- Scope note: adapter integration tests use deterministic fakes; they do not claim actual MSFS 2024 COM radio or SimConnect integration.


## AIRMAP-003-O1 · 机场离线回归（2026-12-16）

在现有 .NET 8 测试工程运行 MsfsAirportMappingTests、MsfsAirportMappingDecisionServiceTests 和 AirportMappingCoverageReportTests，随主分支执行全套测试。覆盖旧账本、缺失及显式空机坪计数、零与正数、负数及格式越界、人工批准与否决、地景历史归档、五类几何与设施不一致、覆盖报告口径、重复根记录及非法行。批量用例构造 3000 条乱序测试记录，检查空区域补全和标识关联。样例仅在测试中生成，不写入正式数据库。Windows 原生扫描仍需单独验收。


### AIRMAP-004-O1 · 待办分组测试

核对仓库 270 个机场 ID、规范化名称和地区统计。测试待扫描、扫描不完整、无精确名称、候选审核、独立地景和几何核查，验证明确零条与未知的区别，确保地景审核不会清除几何缺项。

☑️ AIRMAP-004-O1　[9a7a827](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9a7a82777625cd9932107db515053e3bc718f4ad) 的 [CI 49718577959](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49718577959) 通过，两次 Release 构建 0 警告、0 错误，286 项通过、0 失败、0 跳过。中文待办与 JSON 逐机场分组已通过真实目录基线和合成场景回归。该次 CI 已生成 nationwide-airport-coverage-baseline 报告（制品 16963550064）。

另行离线检查通过 Draft 2020-12 的机场目录、城市候选、频率主数据和映射账本结构校验。更新后账本 Schema 同时接受旧基线和新增未知机坪字段的基线，拒绝负数、越界和非法类型。设施引用、机场映射、证据、两类审核、几何共六组模型与 Schema 的字段名集合一致。

## AIRMAP-001-O1 · 扫描中断恢复

PowerShell 7 和 .NET 8 环境运行 `./sdk/scan-airports.tests.ps1`。隔离临时目录内启动独立测试进程并运行正式扫描脚本，使用三个测试 ID、两个批次和含空格路径。检查非零退出码、损坏或缺失片段、损坏进度、跨扫描旧记录、清单重排与变更、丢包、重复标识、错误标识、重试上限和最终证据一致性。测试不读取本机地景，不访问 MSFS，也不生成正式映射。

### AIRMAP-001-O2 · 中文名称链路

在 C++ 读取器检查 ASCII、中文、重音字母、补充平面、超长编码、代理区、截断、控制字符、固定宽度和相邻字段边界。Windows 与 Ubuntu 分别用独立进程模拟 16 次扫描，最后将恢复的文件导入 .NET 测试目录，检查中文匹配、缺失机坪和独立地景状态。Windows 编译目标为 wire_test.cpp，未链接官方 SDK。


### AIRMAP-003-O2 · 地景包盘点回归

隔离临时目录测试无配置、无可识别目录、空目录、清单缺失、格式错误、损坏布局残留候选、服务包命名、元数据修复后重新扫描和报告诊断。不可用、部分与空目录均不得误报为完整，也不得授予可视地景审核状态。

## 2026-12-16 · 方案 B 实机验收后置

离线 CI、模拟接口和 Windows 托管测试只能证明对应的离线范围。后置实机任务按 [发布前实机验收清单](PHASE_GATES.md#deferred-live-checks) 登记，完成之前不得给依赖它们的完整功能打勾。对缺失能力应记录实测环境、原始观测、降级路径与重测结果。所有应验项目通过后方可发布。

## 2026-12-16 · ARCH-202 离线设计复核

[复核步骤与实测结果](ARCH_202_CHECKS.md) 覆盖 270 条目录关联、全图可达性、单对连接中断、8 种无效输入和 810 组并席推演。结果仅适用于指定的两份 CSV 和本次目录。后续分别测试同角色跨席位、跨机场误并席、过期交接确认、v1 迁移失败回滚与用户接管。实机任务仍按 LIVE-01、LIVE-02 跟踪。

## 2026-12-16 · ARCH-203 连续区调与转频评审

[场景表](ARCH_203_CASES.csv) 和[复核片段](ARCH_203_CHECKS.md) 覆盖 48 组事件、4,364 条连续路径的六种模式组合、同目标取消重试和时间边界。后续在实际 Core 中独立覆盖异步完成顺序、用户改动、同角色目标、未确认写入和重连。LIVE-01、LIVE-02 分别记录设备、机模、间隔、原始主备观测和复诵完成时刻。设计推演不计入自动化产品测试数。

## ROUTE-COV-01 离线检查

`RouteCoverageValidatorTests` 使用合成航点、席位和频率条目，覆盖同端点不同路径、航段缺配与修复、重复分配、反向与绕行不构成授权、错误版本、高度带、终端交接边和旧配置隔离。使用 `dotnet test tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj -c Release --filter FullyQualifiedName~RouteCoverageValidatorTests`。CI 的 Demo 烟测检查能配齐、不能部分发布、重复 JSON 字段拒绝。只验证离线结果，不能推断计划已放行或实际 COM 已转频。

## 审核数据与离线放行回归

使用合成的数据包和频率条目。测试首先比对独立 SHA-256，再验证结构及区调覆盖；篡改文件但保持合法 JSON、重新计算摘要却仍缺配、无审核包或无有效终端交接均不会产生已激活航线。改航专项覆盖已飞部分、当前位置和席位、错误或过期标记及失败保留原快照。Demo `route-release-test` 冒烟覆盖通过、摘要不符和结构缺配。测试仅证明离线状态转换，不代表 Windows/MSFS 2024 实机兼容。

## SIM-COV-01 固定模拟航线包

`python3 tools/verify_sim_route_pilot.py` 先核对独立文件摘要、机场目录编号和八个原创频道的引用，再经 Release Demo 的 `route-release-test` 核实三条线路的不同运行结果。独立预期席位序列用于识别同起降两方案互串；倒放去程且尝试使用同一包会被拒绝。只计离线样本，不计全国覆盖、兼容验收或塔台与地面功能。

## 区调预览回归

`RoutePreviewServiceTests` 以合成包验证同端点路线不会混配、反向和不同导航版本被拒、摘要或数据不合法不会给出部分分配。试点 CLI 在 GitHub Linux/Windows 运行 `tools/verify_sim_route_pilot.py`：核对三条计划的前后席位、全部航段、显示名称和原创频率；拒绝东西线混接、倒放去程及错误的频道摘要；另核对中文预览不夹带另一条路的区调。仍不计为实际 MSFS 放行和转频。

## R02.07 · 批次覆盖统计回归

`RouteCoverageBatchAuditTests` 检查正常、空批次、缺配、同端点不同路径、重复或无效项、摘要错配和上限。原有 Linux／Windows 试点脚本用 Demo 入口核对三个已配样本，并用含未登记反向航路的清单验证分母保持且整批失败。删掉缺配项但仍用原摘要须被拦住。通过不计作实机覆盖。

## R02.07 · 大兴至长沙第二批模拟路线

现有 Linux／Windows 试点脚本检查第 2 批外部摘要、机场身份、已选区调的顺序、每个架构草案有向连接及原创频道，并用既有区调预览和批量核对分别验证三个样本。共享席位沿用第 1 批原值；更改已固定批次分母须失败。仅离线数据验收。

## R02.07 · 同区调的双机场交接回归

第三批样本在 Linux／Windows 透过既有预览、模拟放行和批量核对检查大兴／首都两个方向。验证同一北京区调不会替代各场独立离场和进近、字段串场不能产生可用分配、删除首都进近衔接不会影响大兴方向。合成样本不计实机。


## ARCH-204 · 备用交接与人工降级（设计验收计划，尚未执行）

本节是未来实现的测试要求，不计入当前自动化测试数量，也不表示备用交接已经实现。

- 基线核对：270 个唯一机场键、260 个节点、570 条有向边、229 个单连接节点、236 条关联机场记录、472 个方向审查单元。
- 472 个方向没有 Approved 备用规则时，必须保持零备用写入、零自动换席。
- 只有当前版本、当前航段、当前机场/席位身份匹配且存在明确主目标失效证据时，才允许唯一已审核的直接备用候选进入新交接流程。
- 超时、沉默、无回应、STT/TTS 故障、COM 不可读、Bridge/SimConnect 断线和过期观测均不得触发自动备用。
- 规则审核状态、有效期、plan/coverage/frequency 版本、routeKey、legIndex、airportRecordId、源/主/备用 positionId 任一不匹配必须拒绝。
- 反向边、多跳路径、零候选、多候选、共享失效故障域、源席无权交出、跨 COM 能力未知均拒绝。
- 新备用请求必须使用新 handoffId；同目标重试、A→B→A 连接代次变化和迟到回调不得影响当前请求。
- 在途 COM 结果未知时不得发起新的自动写入；飞行员明确接管后，迟到回执不得提交逻辑换席。
- 驾驶舱手动调频只作为只读观测；已取消请求不得因频率碰巧匹配而追认。
- 活动频率匹配与目标席回应必须分别验证；无关联回应时联系状态保持 Unknown / AwaitingResponse。
- 主路径恢复不自动回切，不补发旧语音。
- 以上离线测试通过后，仍须独立完成 LIVE-01、LIVE-02、LIVE-04 的 Windows/MSFS 2024 实机验收。


## SIM-RADIO · 当前 Bridge 与主备 COM 契约核对（设计审查，未执行实机测试）

源码审查已确认当前 Bridge 与 IRadioController 的能力不匹配。未来离线与实机验收必须分别覆盖：

- Bridge 协议不得把 COM_RADIO_SET_HZ / COM2_RADIO_SET_HZ 直接写活动频率误映射为 TuneStandbyAsync。
- 备用写入后，必须通过同一 COM 的新鲜 COM STANDBY FREQUENCY 观测确认；交换后必须通过新鲜 COM ACTIVE FREQUENCY 观测确认。
- COM1、COM2、COM3 分别探测活动读、备用读、备用写、交换、COM AVAILABLE、COM STATUS、COM SPACING MODE 和发射选择能力。
- COM1/2/3 能力缺失时逐设备降级，不因 COM3 只支持发射状态而宣称其可调谐。
- 25 kHz 与 8.33 kHz 分别核对。当前 Bridge 仅支持 25 kHz；不得把 8.33 kHz 标签四舍五入成近似载波。
- 地面与空中阶段分别测试；当前 Guard 限制离地调谐，不能因此声称地面交接已支持。
- SimConnect 事件 accepted 后未发生读回、读回超时、错误 COM、用户手调、备用频率被改写、活动频率意外变化、代次变化和在途命令结果未知时，均不得提交逻辑席位变更。
- 目标席回应必须与 sessionId、handoffId、targetPositionId 关联；COM TRANSMIT、频率匹配和 PTT 不能作为目标席已回应的证据。
- 只有离线测试通过后，仍须在 Windows/MSFS 2024 下对默认、付费及可兼容修改版机模分别进行 LIVE-01/02 实测。

本节是能力差距与未来测试计划，不是已完成的适配器或实机验收。

## ARCH-203/204 · V2 回执和失效证据回归

[HandoffV2ContractTests](../tests/ChineseAiAtc.Core.Tests/HandoffV2ContractTests.cs) 先用正确请求建立正例，逐个更换 handoffId、operationId、planVersion、frequencyPlanVersion，确保其余条件有效时拒绝旧值。Unknown 必须已终止且仍可关联，但不能通过 IsAppliedReceiptForCurrentContext。运行 dotnet test tests/ChineseAiAtc.Core.Tests -c Release。此组测试不连接模拟器。

<a id="handoff-sequence-tests"></a>
## ARCH-203/204 · 2026-12-16 离线时序复核

[HandoffV2SequenceTests.cs](../tests/ChineseAiAtc.Core.Tests/HandoffV2SequenceTests.cs) 与原有 HandoffV2ContractTests 共用固定请求构造器。测试中的 SwapTrial 和 LatestFailure 是阶段二参考模型，调用 Core 的实际 V2 校验器。时间和事件均为合成输入。未接入 AtcSession、设备或 Host。

| 场景 | 可复核的断言 |
|---|---|
| 发出前与发出后接管 | 前者不发命令。后者允许原回执通过静态校验，但当前控制权已变，模型拒绝计入生效 |
| 已提交、无关回执、重复成功 | 同一次尝试只记一次生效，无关操作的终态不关闭本次请求 |
| Unknown、TimedOut、Cancelled、Rejected | 原编号和新编号都不能再次触发同笔交换，迟到成功不追认 |
| 席位与有向连接 | 新恢复或未知事件压制旧故障重放。后续更高序号的有效故障可重新参与证据核验 |
| 过期、同序号冲突、其他主体或来源 | 冲突和过期不能作为失效证据。无关恢复不能清除本对象故障 |

运行 `dotnet test tests/ChineseAiAtc.Core.Tests -c Release --filter FullyQualifiedName~Sequence_`。此过滤条件用于定位时序检查。完整回归另跑未过滤的测试集。

验收边界为单次交接的有序事件。模型的 Writes 是意图计数，Applied 是命令回执计数，不代表实际写入或切换管制席。健康事件按被评估的首条主体限定范围，先隔离授权来源与版本，再取最新序号，最后核验失效。禁止先过滤掉恢复事件。后续需验证跨请求的在途操作隔离、会话并发和从真实 Host 取得的证据。

<a id="radio-write-regression"></a>
## 2026-12-16 · ARCH-203-W01 跨请求电台写入回归

[RadioWriteCoordinatorV2Tests](../tests/ChineseAiAtc.Core.Tests/RadioWriteCoordinatorV2Tests.cs) 以固定 UTC 时钟和 IRadioControllerV2 测试适配器调用正式 Core 协调器。按名称单独运行：

```sh
dotnet test tests/ChineseAiAtc.Core.Tests -c Release --filter FullyQualifiedName~RadioWriteCoordinatorV2Tests
```

| 模拟输入 | 必须观察到的结果 |
|---|---|
| 同一 COM 上 32 个请求竞争 | 仅一个调用进入适配器，另一台 COM 可独立处理 |
| Unknown、TimedOut、Cancelled、Rejected | 新交接或新会话均不能插入调谐或交换。迟到成功无效。解除隔离后拒绝重复交接号、操作号和过期观测基线 |
| Submitted 及错配回执 | 等待关联终态，独立确认命令不再影响设备，取得序号更高的主备读数后才能核实结果 |
| 错误设备、来源请求、编号、控制权、代次或顺序，读数缺项或过期 | 不解除在途隔离 |
| 重连、接管、调用异常、发出前取消或回执后取消 | 拒绝旧控制权与迟到结果，发出前取消不消耗编号，已发操作须复核设备 |
| 备用调谐再交换、手调偏差、间隔冲突 | 每一步独立核验，拒绝重复交换和错误主备状态 |

共 14 个测试用例。完整 CI 还执行原有 Core 和 Windows 离线航线回归。设备收束证明采用合成输入。需要在 LIVE-01/02 验证真实数据来源、故障时序和机模兼容。未验证真实 COM 写入、AtcSession 接入或备用交接。

<a id="offline-session-tests"></a>
## ARCH-203-W02 · 会话与电台

沿用上节 RadioWriteCoordinatorV2Tests 过滤器，现有 20 项。新增 6 项使用真实 AtcSession 和延迟模拟回执。地面转塔台成功后，重复证明只产生一次待取通知。其余五项分别在回执返回前改航并恢复原计划且重开交接、进入爬升、模拟接管提高控制权序号、重连提高连接代次、新增受保护复诵。核验迟到结果可在证明与新读数齐全时解除占用，不能切换席位或产生通知。测试未读取真实驾驶舱，也未驱动音频队列。

<a id="center-crossing-tests"></a>
## ARCH-203-W03 · 连续区调离线回归

[八项回归](../tests/ChineseAiAtc.Core.Tests/RadioWriteCoordinatorV2Tests.Center.cs) 使用合成航段、项目测试频道、独立测试目录与可延迟回执的适配器。Windows 现有电台测试筛选器包含该测试类。可单独执行以下命令。

```sh
dotnet test tests/ChineseAiAtc.Core.Tests -c Release --filter "FullyQualifiedName~RadioWriteCoordinatorV2Tests.Center_"
```

| 场景 | 预期结果 |
|---|---|
| A → B → C | 角色始终为 Center，具体席位按顺序变化。两次交接编号独立，旧证明不能完成新交接，每次只取一次通知 |
| A → B → A → C | 拒绝跳过 B，回到 A 后即使刷新激活标识也不能重放第一段 |
| A → B → A → C 中途改航 | 禁止提前以第二次 A 为锚点或回退至第一次 A。拒绝后保留原计划，实际到达第二次 A 后可正常改航 |
| A → A → B | 相邻同席免交换，下降阶段可核验下一席，进入进近后拒绝原交接 |
| 反向边、缺失覆盖、普通接口 | 反向边和不完整计划不能激活，普通 SetRoute 与旧角色接口不能越权 |
| 错误证据 | 拒绝过期标识、越界编号、错误航点、席位、频率版本或来源、停用及不兼容频道 |
| 在途时重新激活相同内容 | 旧交接失效，迟到结果不推进席位或产生通知 |
| 撤回授权及新增复诵 | 撤权后迟到交换仅按条件解除隔离，待复诵期间不能开始下一次交接 |

此处不验证实机航点触发、Host 证据来源、官方 SDK、机模、语音或备用规则。

<a id="controller-contact-tests"></a>
## ARCH-203-W04 · 目标席回应离线回归

[专项测试](../tests/ChineseAiAtc.Core.Tests/RadioWriteCoordinatorV2Tests.Contact.cs) 使用合成回应、可控时钟和 W02 适配器。Windows 电台测试筛选器包含这些用例。可用以下命令单独运行。

```sh
dotnet test tests/ChineseAiAtc.Core.Tests -c Release --filter "FullyQualifiedName~RadioWriteCoordinatorV2Tests.Contact_"
```

| 覆盖场景 | 断言 |
|---|---|
| 缺少来源、并发重复回应 | 读回成功仍可没有通信确认。16 个并发回调中只有一个成功，不重复换席、写入或通知 |
| 会话、交接、席位、COM、来源、代次、基线、时间不匹配 | 无关消息不能确认，也不能占用合法来源的序号 |
| 换席前到达、重放、乱序、未验证或过期 | 拒绝重复 ID 或旧序号，等待新的有效回应 |
| 等待结束、来源撤销、迟到计时器 | 保留核实过的席位，拒绝追认，不启动备用。过期计时器不能清除确认 |
| 阶段、撤回航线、接管、共享重连、同一设备的其他写入 | 旧响应和未领取通知失效 |
| 连续区调交接 | 拒绝前一席和旧交接，确认正确新席，刷新计划后清除旧证据 |

该组共 13 个用例。消息时间属于本地接收时间。未连接真实 Host、MSFS 或音频服务。

<a id="availability-tests"></a>
## ARCH-204-W01 · 离线健康事件回归

[15 个用例](../tests/ChineseAiAtc.Core.Tests/RadioWriteCoordinatorV2Tests.Availability.cs) 使用合成来源、固定时钟、测试证据原文和 W02 至 W04 会话。Windows 电台测试筛选器包含该组。单独运行命令如下。

```sh
dotnet test tests/ChineseAiAtc.Core.Tests -c Release --filter "FullyQualifiedName~RadioWriteCoordinatorV2Tests.Availability_"
```

| 场景 | 预期结果 |
|---|---|
| 席位及线路分别失效、恢复、未知 | 最新状态覆盖旧故障，重放不生效，两个对象互不干扰 |
| 反向、错端点、错编号、错发布者、错代次或错版本 | 不占用正确来源与对象的序号 |
| 缺少原文、摘要不符、同序号冲突 | 最新证据不可用，状态为 Unknown，不重新采用旧故障 |
| 过期、未来、早于请求、时钟回退 | 读取时复核，已经判为失效的记录不能复活 |
| 旧请求、撤销来源、接管、共享重连、阶段改变、新复诵 | 旧证据与迟到回调均失效 |
| 32 条并发乱序消息 | 序号最高的恢复事件生效，处理证据不产生电台写入 |
| 区调换席及回应超时 | 使用 W03 的有向边，换席后关闭原证据，W04 等待结束不会重开旧故障 |

未覆盖实际 Host 授权链、MSFS、机模或自动备用。472 个机场方向的备用规则审查仍单列。


<a id="fallback-candidate-tests"></a>
## ARCH-204-W02 · 备用候选资格离线回归

[32 项专项用例](../tests/ChineseAiAtc.Core.Tests/FallbackCandidateQualificationV2Tests.cs)，在 Ubuntu 全量测试及 Windows 定向测试中执行。单独运行：

```sh
dotnet test tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj -c Release --filter "FullyQualifiedName~FallbackCandidateQualificationV2Tests"
```

覆盖：

- Approved、Draft、Revoked、缺少审核记录/审核方/摘要、摘要格式错误、未来审核时间、未生效及过期规则。
- plan/coverage/frequency 三个版本、机场键、routeKey/legIndex、源席、主目标、失败对象、飞行阶段及 COM 精确匹配。
- 主目标或主连接的权威失效证据、Unknown/Available/Expired、对象错配和观察序号不一致。
- 源席失去交出权、飞行员接管、ControlEpoch 改变、在途操作未收束。
- 缺少/不新鲜/错误代次/未知能力的 COM 快照，以及规则未列全 12 项安全能力。
- 备用目标等于源席/主目标、目标席禁用、连接禁用、反向边、多跳、缺失/重复直连、覆盖版本错误、复用主连接 ID。
- 主故障域与权威拓扑不符、备用依赖与直连不符、故障域重叠、零候选、多候选和重复规则 ID。
- 使用 `ARCH_202_AIRPORTS.csv` 与 `ARCH_202_LINKS.csv` 重新核对 270 条机场记录、570 条有向边、260 个节点、229 个单连接节点、236 条关联机场记录，并逐机场分别测试进/出两个方向：472 次无 Approved 规则。每次均返回 ManualOnly、无候选、零新交接请求、零电台写入、零位置变化。

472 项是当前 ARCH-202 离线拓扑草案的审查单元，不代表 236 座真实机场已完成实机映射，也不代表真实运行网络或备用许可。专项用例使用合成请求、规则、故障域和电台能力，不连接 MSFS/Bridge/Host。

[CI 49826565406](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49826565406) 通过：Ubuntu Core 460/460；Windows 定向组合回归 88/88；两端 Release 构建均 0 警告、0 错误。Windows 88 项包含既有 56 项电台回归和本组 32 项 W02 测试。


<a id="fallback-rule-official-verification-tests"></a>
## ARCH-204 · 官方签名与撤销验证离线回归

[16 个测试用例](../tests/ChineseAiAtc.Core.Tests/FallbackRuleOfficialVerificationGateV3Tests.cs)。Windows CI 定向筛选器同时执行本组、W02 候选资格和既有电台回归。

覆盖：
- 临时 P-256 密钥签发的合法规则签名与新鲜撤销快照；通过后只允许进入只读候选资格，不允许激活、创建交接、写 COM 或换席。
- 签名篡改、规则字段篡改、签发 authority 错配、未知公钥、已撤销密钥、审批序号回退及未来签名时间。
- 缺失撤销快照、撤销序号回退、过期快照、超过 24 小时的快照、撤销签名篡改及官方精确规则撤销。
- 规则过期，以及仅带 Revoked 状态的规则不能通过。

所有官方私钥均由测试进程临时生成，测试结束即释放；没有私钥或真实签名凭据写入仓库。测试验证的是 Core 离线密码学验证，不是生产密钥根信任引导、签名发布服务、撤销序号持久化或真实 Host 集成。

精确提交 [7cc1b6e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7cc1b6e6b907952fb38aa5b304df3b729ab59087) 的 [GitHub Actions 49843320208](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49843320208) 已通过：Ubuntu Release 构建 0 警告、0 错误，Core 476/476；Windows Release 构建 0 警告、0 错误，定向电台/备用资格/官方签名与撤销回归 104/104；Windows simulation-pilot 构建及离线路线验证通过。两平台均 0 失败、0 跳过。

## 2026-12-17 · MOD-19 / R03.04 备用频率只读遥测

- 离线复现命令为 `g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined -fno-sanitize-recover=all sdk/radio_protocol_test.cpp -o radio_test && ./radio_test`。同时回归 wire_test 和 inventory_test。
- 用合成 FLOAT64 报文检查 COM1/2 的变量与 JSON 字段映射、单路缺失、两秒边界、未来时间、清空与恢复。验证错误定义、字段计数、截断、超长、非有限数、越界及不能精确映射至整 kHz 的载波，错误路应立即输出 null，另一路保持原读数。活动请求不可写入备用缓存。
- LIVE-01 待测。Windows x64 用官方 SDK 和 MSVC 构建 Bridge。在 MSFS 2024 下记录机型、版本、提交和遥测。逐路手调 COM1/2 备用频率，核对驾驶舱与相应字段，确认活动读数和发射选择未受影响。再由飞行员操作交换，分别比对两侧稳定后的读数。测试缺一路、暂停恢复、换机和重连，确认无旧值沿用。按 LIVE-02 对各类机模记录差异，不能用独立采样推断交换已完成。

## 2026-12-17 · V2 阶段二只读复核

[设计与覆盖表](STAGE_2_REVIEW.md#matrix)对应 [e750921](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e7509210edfe23a1f5eb74ccd0b240d9342fcfb8) 的原始需求和交接编号。以下是本轮设计证据，不增加产品勾选。

- 按 REQUIREMENTS 的章节和节内复选框序号枚举 R 编号，对照 HANDOFF 的模块编号及 14 个 V 项。对照矩阵逐行检查唯一性、集合相等及归属不变。44 个模块、126 个 R 项和 14 个 V 项匹配。
- 使用原始 Git blob 核对目录、城市候选、两份 ARCH-202 表及 ARCH-203 场景后，将两篇检查文档的只读 Python 片段按顺序分别运行。Python 3.12.14 保持断言开启。复现 [ARCH-202](ARCH_202_CHECKS.md) 的 8 组错误输入拒绝和 3 种分组结果，复现 [ARCH-203](ARCH_203_CHECKS.md) 的 48 个场景、66,770 个非直连方向、4,364 条连续路径和 26,184 次组合推演。
- 按 [ARCH-204](ARCH_204_FALLBACK.md#stage2-review) 的逐条断边与逐个移除汇接点方法复算，分别有 458 个方向中断、28 个汇接点移除场景出现其他节点失联。离线副本已与正式配置隔离。
- 机型、音色、站点、费用、安装和真实链路仍按[实机清单](PHASE_GATES.md#deferred-live-checks)验证，尤其须对照驾驶舱验证频率读数单位。未在本轮执行 MSFS 联调、生产语音调用或账号操作。

<a id="r0503-live"></a>
## 2026-12-17 · MOD-09 / R05.03 实时机场读取与故障隔离

[代码 9113c2f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9113c2f9b269c32f483359aaba97d2678ed00de0) 的 [SDK 离线检查](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49884235031) 和 [.NET 回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49884235051) 已通过，含 Linux C++、Windows MSVC x64 电台和设施恢复、Windows 实际匿名管道停读、两平台机场扫描回归、Ubuntu Core 476/476 及 Windows 定向 104/104。

- 在仓库根目录执行 `g++ -std=c++20 -pthread -Wall -Wextra -Werror -pedantic -fsanitize=undefined -fno-sanitize-recover=all sdk/live_facility_test.cpp -o live_facility_test && timeout 30s ./live_facility_test`。覆盖重试边界、迟到请求、部分列表隔离、端点越界、持续零滑行数据、缓存上限、失败退出及恢复。阻塞输出时提交 50,000 条遥测，释放后核对最新遥测、控制消息优先级和批次隔离。Windows 使用 MSVC 额外测试真正的匿名管道停读和取消。CI 不含官方 SimConnect SDK。
- 本地运行 AddressSanitizer 与 UndefinedBehaviorSanitizer 检查通过。另用工作区临时 Win32/SimConnect 替身调用 Bridge 的实际请求、设施解析和遥测方法，9 种合成场景重复 100 轮。场景为成功、请求失败、超时、未加载滑行数据、端点越界、截断、换代、持续缺行及持续零滑行数据。临时替身只用于本轮检查，不随产品发布，不代表已在游戏中飞行。终态为完整但滑行数据缺失时，保留其他有效记录并要求停用依赖滑行数据的功能。
- 实机待测（AIRMAP-001/003、LIVE-01/03）。用官方 SDK 和 MSVC x64 编译完整 Bridge，按[实时协议](../sdk/README.md#live-facility)持续读取。先核对大兴、济南的默认及已安装第三方地景。记录游戏、机型、地景、代码版本、进程、代次、请求号、遥测间隔、队列异常和结果。测试加载缓慢、漏行、旧 END、换机、暂停恢复、重定位和 Host 停读后恢复。核实未跨请求拼接，完整缺滑行数据时可继续查看可信设施，失效时没有旧引导。
- 全程验收仍需 Host、管制、地图及对应机型集成。起飞前及落地后分别制造机场数据异常，检查独立遥测、文字管制、人工操作、可靠电台状态和退出均能工作。断开管道时必须标明数据失效，重开后拒绝旧进程消息。记录整航班时长、最长停顿和内存趋势，不用离线压力循环替代。

<a id="r0503-receiver-test"></a>
## R05.03 · 实时设施接收离线回归

`LiveAirportFacilityReceiverTests` 使用离线 Bridge 格式记录与可控时钟。核对成功批次、交错遥测、列表完整性、重试隔离、旧进程与代次、机场及地景证据变化、连接丢失及降级。Windows Actions 复跑同一专项，不替代实际 SimConnect。

实机仍按 [R05.03 验收](#r0503-live)执行。Host 接好进程读取及当前地景证据源后，先用大兴、济南验证地景切换、换机、定位、断线重启、输出延迟、缺滑行数据，保留代码及 SDK/模拟器版本与原始证据。一并核对设施不可用时，独立遥测和基础管制继续，不能用缺数路径发布滑行引导。

<a id="r0503-process-host-test"></a>
## R05.03 · Bridge 子进程离线联合回归

正式 Bridge 的实际调用路径由 Windows Host 负责。离线回归通过同一宿主管道启动测试专用子进程，验证遥测和设施解析、场景批准撤销及连接生命周期；用例不启动 MSFS，也不证实任何地区的真实机场几何。发布前用官方 SDK 编译过的 Bridge 在 Windows/MSFS 2024 复测，先验大兴、济南；记录使用的地景包、设施证据、重连后的进程身份，以及设施故障时遥测与飞行仍能继续。

<a id="r0504-r0505-offline"></a>
## R05.04 · 机位核对离线回归

`AirportStandClassifierTests` 核验相邻机位不串认、滑行点与停车索引不混用、缺失和矛盾返回未知，以及旧场景与旧批次证据不能复用。本专项只用合成设施记录，未证明实机机位类型。实机沿用 R05.03 先采集大兴、济南，再各检查已知廊桥、远机位及未知机位，比较当前地景和实际连桥状态。

<a id="r0505-offline"></a>
## R05.05 · 离线滑行规划测试

`OfflineTaxiRoutePlannerTests` 覆盖同号机位和滑行点、最短路线等长稳定排序、关闭/越权捷径、等待点、跑道和中途机位、未知与缺数据、过期或换场、连续性和方向逐段验证。Windows CI 运行同一专项。不以合成路网取代当前地景、占用和许可。实机需审定路网与许可来源后，先验大兴、济南默认及适用第三方地景，对照实际等待点、跑道及关闭区。

<a id="r0602-manual"></a>
## R06.02 · 手动计划草稿离线验证

`ManualRouteDraftTests` 核对目录编号、声明版本、标签、连续重复拒绝、非连续重复保留、航路位置及容量边界。GitHub Actions 同时从实际 Demo 命令入口核查有效草稿输出与无效输入整单拒绝，Windows 复跑 Core 专项。样本航点只用于合成验证；尚未核对真实航点、导航周期、主界面编辑和整版替换。

<a id="r0602-edit"></a>
## R06.02 · 审阅与整版替换离线回归

原 `ManualRouteDraftTests` CI 测试集覆盖元数据与位置差异、确认前后读到的草稿、过期或跨编辑会话审阅拒绝、并发确认只能成功一个、跨目录版本拒绝和无变化不升级版本。仍需桌面编辑流程和可信导航数据验收。

<a id="airmap004-mutable-ledger"></a>
## AIRMAP-004 · 全国覆盖报告允许真实证据累积

CI 保留空账本工厂的 0/270 基线测试。提交的账本仍须通过证据校验，并覆盖 270 个稳定机场编号；报告的已核验、待处理和机坪数量按当前记录校验，不再要求账本永远为空。CI 也使用现有单机场合成扫描校验非零覆盖报告，合成结果不写入全国账本。

<a id="r0602-review-entry"></a>
## R06.02 · 现有手动入口确认及取消

GitHub Actions 从 Demo 的原手动入口检查原参数兼容、差异输出、明确确认时整份替换、EOF 或非准确确认时保持旧稿、无变化和整份无效输入。Ubuntu 与 Windows 的命令入口回归使用合成航点，不算桌面应用、导航数据或 MSFS 2024 验收。

<a id="r0109-event-journal-persistence"></a>
## R01.09 · 本地持久化事件日志离线回归

AtcSessionEventJournalPersistenceTests 覆盖：

- 事件写入后由全新存储实例重新读取，逐字段比对事件，并验证会话列表摘要。
- 拒绝重复/跳跃序号、重复事件 ID 和倒退时间戳，同时允许随后正确的下一条事件写入。
- 拒绝损坏 JSON、截断历史、非法会话身份和超大事件。
- 模拟存储失败，确认会话仍能生成管制回复、保留内存事件，并进入 Degraded 状态。
- 未配置存储时明确保持内存模式。

精确提交 b072ace 的 GitHub Actions 49925208700 运行 Ubuntu Release/Core 全量测试和 Windows 定向事件日志测试。它们验证本地文件存储与 Core 隔离，不代表生产 Host 已接线，也不替代 MSFS 2024 实机验证。


## 2026-12-17 · R01.09 call/readback history query regression

Added tests for:
- Pairing multiple pilot messages with their controller responses by correlation ID and preserving original sequence.
- Retaining a pilot message whose controller response was not durably recorded.
- Rejecting an orphan controller response and a response that appears before its pilot message.
- Returning all readback lifecycle events in order, including a generated Chinese correction.
- Rejecting case-insensitive duplicate JSON property names.
- Ensuring call-history and readback-history result collections cannot be modified by callers.

Exact code commit: [e93286c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e93286c9460924d31a4c3a56a8ad28b9e30dac8e). Exact GitHub Actions run: [49926746688](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49926746688). Ubuntu Release/Core suite: 553 passed, 0 failed, 0 skipped. Windows targeted event-journal suite: 14 passed, 0 failed, 0 skipped. Both CI jobs succeeded. These are offline Core/file-store tests, not production Host or MSFS 2024 live acceptance.

## 2026-12-17 · R01.09 call-history search and event-journal export

Added regression coverage for:
- Searching multiple sessions newest-first.
- Exact case-insensitive callsign filtering, message substring filtering, controller-station filtering and session-scoped search.
- Inclusive UTC time bounds and maximum-result limits.
- Rejection of malformed session IDs, unknown stations, non-UTC timestamps, inverted ranges and out-of-range limits.
- Fail-closed search when any persisted session is corrupt; no partial result set is returned.
- Exporting every validated event in versioned JSONL, checking schema version, event identity and sequence, and confirming the source journal remains unchanged and the destination stream remains open.
- Explicit +08:00 offset in the non-UTC test so the test is independent of the CI runner's local timezone.

Code commit: [a7719fc](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a7719fcfce019f4ede59617a1cc974f2e5957a4a). Exact CI: [run 49928813622](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49928813622). Ubuntu Release/Core: 559 passed, 0 failed, 0 skipped. Windows targeted durable-event-journal suite: 20 passed, 0 failed, 0 skipped. Both CI jobs succeeded. These are offline Core and Windows file-store tests; production Host/UI and MSFS 2024 live integration remain outstanding.


## 2026-12-17 · R01.10 deterministic operational-clearance gate

Added regression coverage for:
- Valid evidence paths for pushback, taxi, takeoff and landing; positive results are explicitly `ValidatedForControllerReview`, never an issued clearance.
- Missing evidence provider, provider exception, null evidence, stale/future evidence and invalid proposal/context.
- Session, callsign, airport, controller-station and flight-phase mismatch; invalid context is rejected before the provider is called.
- Pushback stand-area and ground-route checks.
- Taxi route validation and runway-crossing authorization.
- Takeoff/landing exact runway match, runway occupancy, weather status and traffic-separation status.
- Active-radio verification.
- Response-engine regression proving takeoff and landing requests remain non-clearance responses pending validation.

Code commit: [7823e6c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7823e6cc0a62391ea4463fdeead3247f3bfe8d64). Exact CI: [run 49930834125](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49930834125). Ubuntu Release/Core: 575 passed, 0 failed, 0 skipped. Windows targeted clearance-gate suite: 16 passed, 0 failed, 0 skipped. Both CI jobs succeeded. No MSFS live test or production evidence-provider integration is implied.



## 2026-12-17 · R01.10 AtcSession clearance-review audit integration

Added regression coverage for:
- Default AtcSession configuration without an evidence provider: rejection is fail-closed and both request/completion events are recorded with one correlation ID.
- Successful review: the result remains `ValidatedForControllerReview`, the complete structurally valid evidence snapshot is durably round-tripped, and no clearance-issued event is generated.
- Proposal callsign mismatch: rejection occurs before the evidence provider is called.
- Live session callsign change during asynchronous evidence retrieval: an otherwise positive gate result is downgraded to rejection with `ContextMismatch`.
- Cancellation: a cancellation audit event is written and cancellation is rethrown.
- Reading clearance-review history from the persisted journal.
- Backward compatibility: schema V1 journal records remain readable; new writes and exports use schema V2.

Session integration code commit: [6c7758b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6c7758b13d4211231cfd71b4e10d4ffc4a4873eb); exact CI [49934211075](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49934211075): Ubuntu Release/Core 581 passed, Windows session-audit tests 5 passed, and the full Windows job succeeded.

## 2026-12-17 · R01.10 evidence-freshness-at-decision-time regression

The gate now measures evidence age at the end of the asynchronous provider lookup, using monotonic elapsed time from lookup start. Added a delayed-provider test proving a snapshot that becomes older than the five-second limit before the provider returns is rejected.

Fix commit: [90325ec](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/90325ec3093eca3b53590f36decefa4beb5e34f2); exact CI [49934924009](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49934924009): Ubuntu Release/Core 582 passed, 0 failed, 0 skipped. Windows full job succeeded; clearance-gate suite 17 passed, session-audit suite 5 passed, durable-journal suite 21 passed. No MSFS live test or production Host/evidence-provider integration is implied.


## 2026-12-17 · R01.10 Bridge ambient weather observations

Added portable C++ validation tests for the ten-field SimConnect weather sample mapping and .NET Host pipe tests for:
- Capturing fresh ambient samples with process/generation/sequence and sample-position provenance.
- Keeping an individually invalid field unknown while retaining other valid fields.
- Rejecting stale or unlocated weather without interrupting aircraft telemetry.
- Clearing weather from an older generation when a new generation has no fresh weather block.

These tests validate the protocol and Host handling with synthetic child-process payloads. They do not compile the native Bridge against the official MSFS SDK or establish live simulator behavior. Ambient visibility is not METAR/RVR, and user-aircraft-position weather is not airport weather when the aircraft is elsewhere.

## 2026-12-17 · R01.10 Bridge ambient weather observations — CI result

Implementation: [87a3843](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/87a3843c7f986515910c1c42e2238abc4e083f14); test correction: [3f50902](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3f5090240ba5c21d93ef766fa15fd73b5832cb6d).

- [.NET CI 49941076053](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49941076053): Ubuntu Release/Core 586 passed, 0 failed, 0 skipped; Windows full job succeeded, including Bridge Host 14/14, clearance gate 17/17, session audit 5/5 and durable journal 21/21.
- [SDK portable CI 49941076071](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49941076071): Linux and Windows portable component suites and scanner-recovery suites succeeded.

The native `sdk/bridge.cpp` is still not compiled against the official MSFS SDK in CI, and no live MSFS sampling has been performed.

## R01.10 · SimConnect nearby-aircraft enumeration regression

sdk/traffic_test.cpp is a portable C++20 regression suite for bounded batch accounting. It covers out-of-order entries, request-ID isolation, missing entries, duplicate entry indices, duplicate object IDs, invalid rows, inconsistent reported totals and over-limit batches. The SDK workflow compiles and runs this suite on Ubuntu and Windows/MSVC.

The .NET LiveAirportBridgeHostTests suite feeds synthetic pipe records through the real child-process Host path. It verifies a complete snapshot with user-aircraft filtering and provenance, partial enumeration, a missing/invalid target line despite a complete Bridge summary, generation invalidation and no-response-as-unknown semantics.

These are offline protocol and Host tests. They do not compile sdk/bridge.cpp against the installed official MSFS SDK, nor prove the simulator actually returns all expected AI or multiplayer objects. Native Windows SDK build and live MSFS testing remain deferred.

## 2026-12-17 · R01.10 nearby traffic CI results

- [.NET CI 49945652400](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49945652400) succeeded on commit c05d44866f3a1e3fc09bb59167d48c809f93ac93. The Core test job passed; the Windows offline Bridge Host process and existing airport/radio/clearance regression steps passed.
- [SDK Portable CI 49945652513](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49945652513) succeeded on the same commit. The new bounded nearby traffic C++ batch test passed in the portable Linux suite; Windows/MSVC scanner-recovery and portable checks passed.
- Neither workflow compiles sdk/bridge.cpp against the official MSFS 2024 SDK or runs a live simulator. Those two acceptance gates remain open.

## 2026-12-17 · R01.10 ground-track and traffic projection regression

Portable C++ coverage now pins the ten-field SimConnect traffic definition, the 58 eight-byte element count, the feet per minute vertical-speed unit, GPS GROUND TRUE TRACK radians conversion, stationary no-track fallback and rejection of moving samples without a valid track. The existing bounded-batch tests continue to cover missing/duplicate entries, inconsistent totals and over-limit enumerations.

The .NET evaluator suite covers head-on projected conflict, vertical crossing during the horizontal conflict window, vertical separation outside the configured limit, ground-ground threshold use, conflicts between two non-user aircraft, a complete user-only snapshot, incomplete/stale snapshots, stale user telemetry, process/generation mismatch, missing track, misaligned target time, insufficient radius for the horizon, invalid policy and projection to the current assessment instant.

- [.NET CI 49976980373](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49976980373): succeeded on 0969d77f7c51b066afe87c3f2647049bfd92a049; Core suite 607 passed, 0 failed, 0 skipped; Windows offline simulation-pilot job succeeded.
- [SDK portable CI 49976674660](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49976674660): succeeded on f74c1fbba961176a13bb2d8c88530658891aae9b; Linux and Windows/MSVC portable component tests and scanner-recovery jobs succeeded.

These workflows do not compile sdk/bridge.cpp against the installed official MSFS 2024 SDK and do not run a live simulator. Those acceptance gates remain open.

## 2026-12-17 · R01.10 runway occupancy observation regression (CI pending)

Added RunwayOccupancyEvaluatorTests and extended the reviewed facility receiver fixture to represent airports with multiple runway rows. The regression suite covers:
- exact primary/secondary end matching and 09L/27R designators;
- ground aircraft and the user aircraft detected within the runway rectangle;
- low-AGL aircraft protection and an explicit AGL threshold;
- aircraft outside the runway rectangle and aircraft above the low-AGL threshold;
- duplicate runway designations, missing runway data and invalid geometry;
- complete runway-footprint coverage by the traffic observation radius;
- incomplete/stale traffic, stale facility telemetry, process/generation mismatch, stale target samples and revoked evidence;
- invalid policy values.

LiveAirportFacilityReceiver now rejects runway geometry and endpoint metadata outside the supported bounds before publishing a facility batch. The evaluator independently rechecks runway row count, unique indices, geometry, runway-end identifiers and flags.

The .NET workflow also runs RunwayOccupancyEvaluatorTests in its Windows offline job. Exact-commit validation:
- [.NET CI 49991883433](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49991883433) succeeded on fd07bc7b3f57d0f65bff356a424e0a16a65f1812; Core suite 626 passed, 0 failed, 0 skipped.
- The Windows offline job ran RunwayOccupancyEvaluatorTests: 19 passed, 0 failed, 0 skipped; the complete Windows simulation-pilot job succeeded.
- [SDK portable CI 49991883365](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49991883365) succeeded; Linux and Windows/MSVC portable component and scanner-recovery jobs passed.

These tests are offline synthetic tests. They do not compile sdk/bridge.cpp against the official MSFS 2024 SDK, exercise an installed scenery package or run a live simulator.

These tests are offline synthetic tests. They do not compile sdk/bridge.cpp against the official MSFS 2024 SDK, exercise an installed scenery package or run a live simulator.

## 2026-12-17 · R01.10 airport-local ambient weather observation regression (CI pending)

Added 18 AirportAmbientWeatherEvaluatorTests covering:
- fresh ground-level sample at the airport reference point;
- airborne user aircraft and excessive AGL rejection;
- sample-to-user and sample-to-airport locality limits;
- weather and user telemetry freshness;
- exact sequence, process and generation binding;
- weather elapsed-time/age consistency;
- invalid ambient values and samples containing only barometer/pressure-altitude data;
- stale or revoked facility evidence;
- missing weather/telemetry and invalid policy.

The Host weather parser now retains the Bridge weather sample elapsed time and checks that the reported weather age agrees with telemetry elapsed time minus weather sample elapsed time. A new Host regression rejects an inconsistent weather timestamp while continuing to publish normal telemetry. The .NET Windows workflow adds a dedicated AirportAmbientWeatherEvaluatorTests step.

Exact-commit validation:
- [.NET CI 49993348125](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49993348125) succeeded on 9f4b94e9af90735326179272f056ddc5c2d8782b; Core suite 645 passed, 0 failed, 0 skipped.
- Windows offline job: LiveAirportBridgeHostTests 20 passed and AirportAmbientWeatherEvaluatorTests 18 passed; full simulation-pilot job succeeded.
- [SDK portable CI 49993348173](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49993348173) succeeded; Linux and Windows/MSVC portable component and scanner-recovery jobs passed.

These tests are offline synthetic tests; they do not request arbitrary-coordinate weather, read live METAR/RVR, compile the official MSFS SDK Bridge or run a live simulator.

## 2026-12-17 · R01.10 METAR/SPECI parser regression (CI pending)

Added 24 MetarReportParserTests covering:
- routine METAR and SPECI headers, station/time validation and optional report-type prefix;
- wind direction, VRB, gust, variable direction and KT/MPS normalization;
- metric and statute-mile visibility, mixed fractions, CAVOK, 9999 and M/P qualifiers;
- runway visual range in metres/feet, multiple runway ends, variable range, M/P qualifiers and U/D/N trend;
- weather phenomena, cloud layers, BKN/OVC/VV ceiling and unknown vertical visibility;
- temperature/dew point, QNH/inHg altimeter conversion, AUTO/COR, RMK remarks;
- invalid station/time, NIL reports, contradictory CAVOK groups and unrecognized tokens.

The parser is deliberately source-independent and uses synthetic test strings. The .NET workflow adds a dedicated MetarReportParserTests step on Windows. Exact-commit validation: .NET runtime code commit f4f9c9dc596bdf115752a4a100ceb6c9f4a29ed7; documentation/SDK test commit 5b9bd6ef1db1b971a20453467fb1583a751cb6bc.
- [.NET CI 49995303831](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49995303831) succeeded on f4f9c9dc596bdf115752a4a100ceb6c9f4a29ed7; Core suite 669 passed, 0 failed, 0 skipped.
- Windows offline job: MetarReportParserTests 24 passed, 0 failed, 0 skipped; LiveAirportBridgeHostTests 20/20; the full simulation-pilot job succeeded.
- [SDK portable CI 49996203017](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49996203017) succeeded on 5b9bd6ef1db1b971a20453467fb1583a751cb6bc; portable component tests and scanner-recovery tests passed on Linux and Windows.
- [.NET CI 49996203126](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49996203126) succeeded on the same branch commit; Core suite 669/669, Windows Host 20/20, METAR parser 24/24, full Windows simulation-pilot job passed.

The tests are offline synthetic tests; they do not connect a Coherent METAR source, compile the official MSFS SDK Bridge or run a live simulator.

The parser does not verify report freshness, resolve month/year from DDHHMMZ, retrieve live simulator METAR, connect a Coherent listener, or calculate operational weather limits.

## 2026-12-17 · METAR UTC date and freshness regression

Added MetarReportTimestampResolver and MetarReportFreshnessEvaluator with regression coverage for UTC month rollover, leap-day resolution, future observations in the current and next month, impossible day groups, exact maximum-age acceptance, stale report rejection, invalid policy rejection and non-zero caller timezone offsets. Freshness limits are injected explicitly; no production default is defined.

The exact-commit [.NET CI 49997238241](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49997238241) succeeded on cbfd5cd12153975bf2c71d82909a5405b1b47819: Core 678/678, 0 failed, 0 skipped; Windows METAR parser 33/33, including timestamp and freshness regressions; the complete Windows simulation-pilot job also succeeded.


## 2026-12-17 · Coherent METAR CommBus transport — regression coverage

Added offline tests for the bounded native single-packet validator, panel envelope serialization and send ordering, invalid/oversized input rejection, C# schema validation, duplicate/unknown property rejection, station/airport mismatch, and Host publication of a valid parsed observation. The SDK portable workflow compiles the C++ test with GCC and MSVC and runs the panel tests with Node; the .NET Windows job runs the Host process tests and the dedicated CoherentMetarMessageParserTests.

These tests use synthetic payloads. They do not invoke the WIP GET_METAR_BY_IDENT provider, compile the complete native Bridge against the installed official MSFS 2024 SDK, or establish live simulator behavior. Multi-packet CommBus payloads are deliberately rejected rather than assembled without a message correlation token.


**Exact-commit CI result for `96c14fee42e48689f1d2fa1119d8d83ef4b51720`:**
- [.NET CI 50004940811](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50004940811): success. The full Core unit-test job and the Windows simulation-pilot job succeeded; Windows LiveAirportBridgeHostTests and CoherentMetarMessageParserTests completed successfully.
- [SDK portable CI 50004940829](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50004940829): success. GCC portable tests, Node panel transport tests, Windows/MSVC portable C++ tests and Linux/Windows scanner-recovery jobs succeeded.
- The CI does not compile `sdk/bridge.cpp` against the user's installed official MSFS 2024 SDK and does not replace live simulator verification of the Coherent provider.



## 2026-12-17 · Official SimConnect CommBus SDK build preflight regression

The build script now checks the installed official SimConnect.h for the required airport inventory API and the CommBus receive contract before invoking MSVC. Required tokens include the subscription function, receive event ID, receive structure, list-template base, payload macro and the packet/event members used by the Bridge. Missing definitions fail closed; no fallback header or mock definition is used.

The PowerShell fixture regression removes each required token in turn and verifies the missing definition is reported. A complete fixture passes the header preflight and reaches the compiler/toolchain gate. The test temporarily hides PATH-resolved compilers during that final check so its expected result is deterministic.

Exact-commit validation on [95c002b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/95c002b5b2a8af207c71f3d7334608b2cab84aa6):
- [SDK Portable CI 50008176401](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50008176401) succeeded. Portable GCC/Node and Windows/MSVC tests passed; the preflight fixture passed on Ubuntu and Windows; scanner-recovery passed on both operating systems.
- [.NET CI 50008176454](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50008176454) succeeded. Release builds completed with 0 warnings and 0 errors; Core suite 685 passed, 0 failed, 0 skipped; the Windows offline simulation-pilot targeted suites passed 297 tests.

These results validate the preflight logic and offline regression only. The fixture is synthetic. Neither workflow compiles sdk/bridge.cpp against the installed official MSFS 2024 SDK or runs a live simulator. Official SDK native compilation and live Coherent provider verification remain open.


## 2026-12-17 · Coherent METAR Bridge-to-Host envelope hardening

The Host now validates the outer JSONL line independently of the inner panel payload. A `coherentMetar` line must contain exactly `type`, `source` and `payload`; additional fields are rejected rather than silently accepted as future trust metadata. Added real-child-process pipe regressions for unknown outer properties and replay of an already accepted request ID with a conflicting report body. The replay must not replace the first observation.

These are offline protocol-hardening tests. They do not establish sender authenticity, invoke the undocumented Coherent provider, compile the full Bridge against the official MSFS 2024 SDK or prove live simulator behavior. The bounded replay cache remains process-local and is not a cryptographic authentication mechanism.


Exact-commit validation for the outer-envelope hardening commit [d19104a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d19104a9ef12597b3ecfcb586e6a969fa7db28bf) passed in [.NET CI 50012527112](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50012527112): Release build completed with 0 warnings and 0 errors; Ubuntu Core suite passed 687/687; Windows LiveAirportBridgeHostTests passed 24/24; the full Windows simulation-pilot job succeeded.


## 2026-12-17 · Coherent METAR native packet-boundary regression

The native Bridge now checks the received CommBus byte count against `offsetof(SIMCONNECT_RECV_COMM_BUS, rgData)` before reading event fields. The payload view is derived from the bounded packet length; the terminator must occur within that range. This removes pointer-difference-based offset calculation from the receive path.

Portable C++ regressions cover a valid bounded packet, truncated header/offset, missing terminator, empty payload, oversized payload and invalid packet index/count. GCC and Windows/MSVC portable CI exercise the helper. This does not compile the complete Bridge against the installed official MSFS 2024 SDK or establish live simulator behavior.


Exact-commit validation for the native packet-boundary change [6b7c31e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6b7c31e662a43924e9c98ffca6394fd9e10a3e56):
- [.NET CI 50013673041](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50013673041) succeeded; the Core build/test job and full Windows offline simulation-pilot job both passed.
- [SDK portable CI 50013672884](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50013672884) succeeded; Linux GCC/Node portable tests, Windows/MSVC x64 portable tests and Linux/Windows scanner-recovery jobs all passed.
- These workflows test the portable helper and offline Host; they do not compile the complete `sdk/bridge.cpp` against the installed official MSFS 2024 SDK or run MSFS 2024.


## 2026-12-17 · R01.10 METAR parser contradiction and fraction hardening

Regression coverage verifies that CAVOK is rejected when a separate prevailing-visibility group appears before or after it, or when a runway-visual-range group is present. Statute-mile fractions must be proper positive fractions: zero numerator, zero denominator, numerator greater than/equal to denominator and integer overflow remain unparsed instead of becoming a numeric visibility. Existing valid mixed fractions remain accepted. These are parser-only checks; they do not define weather operating minima or produce clearance evidence.


Exact-commit CI for [7c91a5a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7c91a5a7d581983b3103ccb38b5c68dc348fc9b1): [.NET CI 50015976842](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50015976842) succeeded. Linux Release/Core tests passed 690/690; Windows METAR parser tests passed 36/36; the full Windows offline simulation-pilot job succeeded. Zero failures and zero skipped tests.


## 2026-12-17 · R01.10 METAR ICAO RVR trend suffix regression

The RVR parser now accepts the ICAO/WMO tendency indicator appended directly to the metric RVR value (for example, `R18/0600V1000D`) as well as the existing U.S. feet form with a slash suffix (for example, `R27L/0600V1000FT/U`). A regression verifies metric variable-range RVR with a direct `D` suffix. Existing slash-suffix and no-trend cases remain covered. This parses the reported observation only; it does not infer operating minima.


Exact-commit CI for [6535bce](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6535bce9f69659ae7de61eae7ac239d7abd152a5): [.NET CI 50016864402](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50016864402) succeeded. Linux Release/Core tests passed 691/691; Windows METAR parser tests passed 37/37; the full Windows offline simulation-pilot job succeeded. Zero failures and zero skipped tests.


## 2026-12-17 · R01.10 METAR RVR runway-designator bounds

RVR groups are accepted only for runway numbers 01–36, optionally followed by L/C/R. Invalid values such as `R00`, `R37`, `R99` and unsupported side designators such as `R27X` remain in `UnparsedTokens` and do not create RVR observations. Boundary regressions verify that runway 01 and runway 36 remain accepted. This is syntax validation only; it does not verify that the runway exists at the reported airport.


## 2026-12-17 · R01.10 METAR RVR runway-designator bounds — CI passed

[.NET CI 50019553470](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50019553470) passed for [a41715b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a41715bdff1c997e66318f21463d92c549a03842): Linux Release/Core 693/693; Windows METAR parser 39/39; full Windows offline simulation-pilot job succeeded; 0 failures and 0 skipped tests.


## 2026-12-17 · R01.10 exact runway-specific METAR RVR qualification

The offline evaluator requires an explicit report-age policy, a canonical airport identifier, a valid runway designator, a parseable report with an exact station match and a fresh report timestamp. It returns one exact RVR group only when exactly one group exists for the requested runway. It returns Unknown for invalid input/policy, invalid report time, stale/future reports, station mismatch, missing runway group or duplicate same-runway groups. Tests do not use operating minima and do not assert sender authenticity or runway existence in airport facility data.


## 2026-12-17 · R01.10 exact runway-specific METAR RVR qualification — CI passed

[.NET CI 50022132055](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50022132055) passed for [8d4e86a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/8d4e86a4c4060354cc660f37a4323c27bd566e96): Linux Release/Core 701/701; Windows METAR parser 39/39; Windows runway-specific RVR evaluator 8/8; full Windows offline simulation-pilot job succeeded. Zero failures and zero skipped tests.

The first CI attempt caught a missing test namespace import; the next caught an incorrectly encoded future-time fixture (DDHHMMZ). Both were corrected before this accepted run.


## 2026-12-17 · R01.10 reviewed-facility binding for runway-specific METAR RVR

Offline tests use the existing synthetic reviewed-facility receiver session. The evaluator returns one RVR observation only when the current receiver batch remains bound to the supplied out-of-band evidence and the requested runway end appears in exactly one physical runway row. Missing runways, duplicate physical identities, receiver withdrawal, incomplete rows, airport-station mismatch, and missing RVR return Unknown without an observation. The test fixture is synthetic and does not claim any real airport facility verification.


## 2026-12-17 · R01.10 reviewed-facility binding for runway-specific METAR RVR — CI passed

[.NET CI 50024312019](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50024312019) passed for [61670bd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/61670bdc24c90da9ced7c6794d488ad0769e08cf): Linux Release/Core 708/708; Windows METAR parser 39/39; Windows runway RVR evaluator 8/8; Windows reviewed-facility RVR binding 7/7; full Windows offline simulation-pilot job succeeded. Zero failures and zero skipped tests.

Earlier attempts exposed and corrected test-only namespace and fixture-filter issues. No test was skipped or suppressed in the accepted run.


## 2026-12-17 · GitHub Actions 成本控制与验收触发策略

- 普通代码 push：执行 Linux Release/Core 与机场工具测试。
- 仅修改 Markdown 或 docs 的 push/PR：跳过 .NET 工作流。
- 同一 workflow/ref 的新运行会取消尚未完成的旧运行。
- .NET Windows 兼容性：所有 pull_request 和手动 workflow_dispatch 均执行；main push 的验收提交说明必须包含 [windows-test] 才执行 Windows 回归。SDK/Panel 路径变更仍由 SDK 工作流自动执行 Linux 与 Windows 矩阵。
- 只有 Linux 与对应 Windows 所需测试均通过，且其余代码、文档、GitHub main 提交验收项完成，功能才可标记完成。没有触发 Windows 的普通 .NET 开发提交不是完整验收。
- GitHub Pro 的包含额度有限；需要账户持有人设置 Actions $0 额外预算硬停止。额度用尽时允许 CI 暂停，不得绕过费用上限。

本策略本身不代表任何产品功能已完成；本次 workflow 修改的 CI 验证结果另行记录。

## 2026-12-17 · CircleCI Free 替代 CI 配置（首次运行待验证）

- 配置文件：.circleci/config.yml。
- linux-dotnet：.NET 8 Demo/Core、全国机场映射 CLI、270 条目录覆盖报告、航线校验和离线航线测试。
- linux-sdk：Node 面板传输测试及 C++ SDK 协议/天气/交通/机场设施测试。
- windows-acceptance：Windows Server 2022 + .NET 8、Windows Core 兼容性回归、MSVC x64 SDK 测试、PowerShell SDK/机场/地景扫描器回归。
- 普通 main 提交运行 Linux 两项任务；commit subject 含 [windows-test] 或手动参数 run_windows_acceptance=true 时运行 Windows 验收任务。
- CircleCI Free 私有仓库额度为 30,000 credits/月；Linux Docker medium 10 credits/min、Windows medium 40 credits/min。两者共用额度。Free 额度用完时任务暂停；不允许开启自动付费或将预算设为可超额。
- **状态：配置文件已提交，尚未完成 CircleCI 解析、GitHub 授权及实际 pipeline 测试。此配置不得标记为验收通过。**


## 2026-12-17 · CircleCI Free 替代 CI 配置（首次运行待验证）

- 配置文件：.circleci/config.yml。
- linux-dotnet：.NET 8 Demo/Core、机场映射 CLI、270 条目录覆盖报告、精确区调航线完整性/发布门、手动飞行计划、离线航线校验。
- linux-sdk：Node 面板传输测试及 C++ SDK 协议/天气/交通/机场设施测试。
- windows-acceptance：Windows Server 2022 + .NET 8、Windows Core 兼容性回归、MSVC x64 SDK 测试、PowerShell SDK/机场/地景扫描器回归。
- 普通 main 提交运行 Linux 两项任务；commit subject 含 [windows-test] 或手动参数 run_windows_acceptance=true 时运行 Windows 验收任务。
- CircleCI Free 私有仓库额度为 30,000 credits/月；Linux Docker medium 10 credits/min、Windows medium 40 credits/min。两者共用额度。Free 额度用完时任务暂停；不允许开启自动付费或将预算设为可超额。
- **状态：配置文件已提交，尚未完成 CircleCI 解析、GitHub 授权及实际 pipeline 测试。此配置不得标记为验收通过。**


### CircleCI 配置提交记录

- 初始配置与文档：44c4da56cbe65bebecf9f9d632a422d2a049f9ca（新增 .circleci/config.yml；更新 DEVELOPMENT_STATUS、HANDOFF、TESTING、CHANGELOG）。
- Shell 测试换行字面量修正：ca0468ea48bb9b078f8e698abd554aeceb47049b。
- Windows PowerShell Core 安装改为 .NET 全局工具回退，不依赖 Chocolatey 管理员权限：835a3993bb0c9f2717d732e2378c73e7eec4afdb。
- 当前 main：835a3993bb0c9f2717d732e2378c73e7eec4afdb。
- 以上提交只修改 CI 配置和项目交接/测试文档，不修改 ATC 产品代码；CircleCI 首次真实运行仍待 GitHub 授权，当前不得声称配置验收通过。


## 2026-12-17 · 用户报告已完成 CircleCI 授权，触发首次 pipeline

- 用户已明确报告完成 CircleCI 授权。
- 为让授权后的 GitHub main 变更触发 CircleCI，已提交本记录作为首次触发提交。
- **验收仍待证据**：需要读取 CircleCI 的 pipeline/job 结果；GitHub commit status/check-runs 目前尚未出现 CircleCI 检查，因此不能把 CI 标记为已运行或通过。
- 若此提交后仍无 CircleCI 检查，说明 GitHub 授权本身尚未完成 CircleCI 项目启用/仓库关联，或 CircleCI 未收到 main push；再按实际错误定位，不让用户重新注册账号。


## 2026-12-17 · CircleCI 项目启用确认（首次运行触发）

- 用户已确认完成 CircleCI 项目 Set Up Project，选择 main 分支并启用 Push 触发。
- 本提交用于在项目启用后向 main 再发送一次新 push，以触发 CircleCI 首次 pipeline；旧提交在项目启用前推送，不作为首次运行依据。
- **验收状态仍待 CircleCI 实际回报**：必须看到 CircleCI job 运行记录和成功结论，才可判定替代 CI 接通。GitHub 检查状态无记录时不得推断构建成功或失败。


## 2026-12-17 · CircleCI 首次真实构建结果（失败，待日志诊断）

- CircleCI 已成功接通原私有仓库并自动响应 main push。
- 触发提交：323b932566ed842c76d78b4fe51e8bfe9893f386。
- Pipeline：c750ba6d-c8cd-42ab-9ed9-aba4855cf3af。
- linux-dotnet：失败；任务链接：https://app.circleci.com/workflow/c750ba6d-c8cd-42ab-9ed9-aba4855cf3af/job/47dbe7f2-53bf-48c9-8954-b5afbed7a583
- linux-sdk：失败；任务链接：https://app.circleci.com/workflow/c750ba6d-c8cd-42ab-9ed9-aba4855cf3af/job/03573eca-bdef-4cba-bfa5-4a41de413e22
- GitHub commit status 给出的诊断提示为 CircleCI CLI failure report，但 ChatGPT 当前没有 CircleCI 日志/API 凭证，无法读取两个任务的具体失败步骤。
- **验收状态：CircleCI 接通已确认；Linux 构建/测试未通过；Windows 任务尚未执行；不允许将任何产品功能标记为完成。**
- 下一步需获取两个 job 页面中首个红色步骤的错误输出，再修复 config 或代码，并在 main 重新运行。


## 2026-12-17 · CircleCI 日志访问限制及用户交互要求

- 用户明确要求：不截图、不复制粘贴日志、不承担构建排障操作；后续不得再要求用户手动提供 CircleCI 截图或日志。
- 当前 ChatGPT GitHub 连接可以读取 main 提交、GitHub commit statuses 和仓库文件，但没有 CircleCI API/CLI/MCP 连接，不能读取 CircleCI 私有 job 的 step 输出或 failure report。
- CircleCI 官方 failure report 命令要求 CLI 已认证且当前身份有该 run 的访问权限；本会话没有 CircleCI API token，不能伪称已经读到日志。
- 当前已确认：CircleCI 接入成功；触发提交 323b932566ed842c76d78b4fe51e8bfe9893f386 的 linux-dotnet 与 linux-sdk 均失败；Windows 验收任务尚未运行。失败根因未知。
- 不允许在没有证据时盲目修改 ATC 产品代码或把测试标为通过。下一步应先建立无需用户手动传日志的安全诊断通道（受控的 CircleCI API/MCP 读取权限，或经审查的自动化失败摘要输出），再修复并重跑。


## 2026-12-17 · CI failure triage (verified evidence)

- The user's CircleCI screen confirms the main pipeline has two failed jobs: `linux-dotnet` and `linux-sdk`. GitHub commit statuses for source commit `323b932566ed842c76d78b4fe51e8bfe9893f386` confirm both contexts failed, but their descriptions contain only the generic message `Job failed`; this connection cannot access the private CircleCI job logs.
- The last green GitHub Actions run for both Linux .NET and SDK portable tests was run `50032280718` / `50032280782` on commit `1fcf4d2e25e4bf2ad4ebd1786486264cfd4522f4`. The .NET build, airport mapping CLI/report checks, route checks, Core tests, portable SDK tests, and Windows scanner/MSVC checks in that run passed.
- Comparing `1fcf4d2` to `835a399` shows the four intervening commits changed only `.circleci/config.yml` and project documentation; no ATC product source or test files changed.
- GitHub Actions runs created by those later CI-only commits failed immediately before any step ran. The job API reports `runner_id: 0`, blank runner name, and an empty steps array. A direct retry (run `50039749186`, attempt 2) did the same. This is a runner-allocation/startup failure, not evidence of a source-code test failure.
- Do not mark CircleCI as passed or infer its root cause from the generic status. Do not change ATC product code blindly. Do not ask the user for screenshots, copied logs, or manual troubleshooting. Continue only when a machine-readable CircleCI failure report or a functioning runner/log channel is available.


## 2026-12-17 · CircleCI Docker image pull failure — configuration fix

- User-provided CircleCI job logs now establish the immediate root cause before any project command or test ran:
  - `linux-dotnet`: Docker daemon denied access while pulling `cimg/dotnet:8.0` (`requested access to the resource is denied`).
  - `linux-sdk`: Docker daemon returned `manifest unknown` while pulling `cimg/node:20`.
- Updated the .NET executor to Microsoft's official `mcr.microsoft.com/dotnet/sdk:8.0` image and the Node executor to the official `node:20-bookworm` image.
- Removed `sudo` from apt package installation commands because these official SDK images run as root by default in the CircleCI Docker executor.
- This is a CI environment configuration correction only; no ATC product source, requirements, or test expectations were changed.
- **Acceptance remains pending** until CircleCI successfully pulls both images, runs the actual build/test steps, and reports success. Do not mark product features complete based on this config commit alone.
- User must not be asked to capture or copy logs; retrieve results through connected platform APIs where available.


## 2026-12-17 · Post-fix CI status for 074297d1da1ff50bf527409a977f3969e40fdf52

- CircleCI `linux-sdk`: **success** (status context `ci/circleci: linux-sdk`).
- CircleCI `linux-dotnet`: **pending** at last GitHub status poll; do not treat as passed.
- CircleCI workflow links:
  - SDK: https://app.circleci.com/workflow/2fafdcb3-be00-4508-8a03-1d265dda0b06/job/03501d8d-5aef-49f7-b9ca-cfbe8ce22a83
  - .NET: https://app.circleci.com/workflow/2fafdcb3-be00-4508-8a03-1d265dda0b06/job/76c3cf5b-3a83-4ec1-b2df-9574270cd0d6
- GitHub Actions fallback run `50048896231` failed before any job steps were recorded; `build-and-test` has an empty steps array. This is not a product test failure and is not used as the primary CI acceptance result.
- Windows CircleCI acceptance remains skipped because this push did not request the `[windows-test]` trigger.
- Overall acceptance remains **in progress**: the image-pull blocker is cleared for SDK; .NET and Windows acceptance are not yet verified.


## 2026-12-17 · Linux CI recovered; Windows acceptance requested

- On commit `074297d1da1ff50bf527409a977f3969e40fdf52`, CircleCI returned success for both `linux-dotnet` and `linux-sdk`. This confirms the Docker image pull configuration fix allowed both Linux jobs to complete.
- The successful contexts are `ci/circleci: linux-dotnet` and `ci/circleci: linux-sdk`.
- The current main push requests the existing Windows acceptance job using the repository's documented `[windows-test]` commit trigger. This does not modify ATC product source.
- Windows compatibility remains pending until CircleCI reports the Windows job result. Do not mark overall CI acceptance complete before that result.


## 2026-12-17 · Windows acceptance failed after Linux recovery

- Latest tested main commit: `17471c4674a98da5ae480fcd366347a25a0ad9e2`.
- CircleCI status contexts:
  - `ci/circleci: linux-sdk`: **success**.
  - `ci/circleci: linux-dotnet`: **success**.
  - `ci/circleci: windows-acceptance`: **failure**.
- Windows job URL: https://app.circleci.com/workflow/36f01c14-4412-4e7d-801e-70435f3fe019/job/8bc5b1d0-9eca-483b-9845-2f6a04e24078
- GitHub commit status exposes only the generic failure report instruction and does not expose the failing Windows step or its output. The connected tools have GitHub repository/status access but no CircleCI job-log/API access. Do not invent the failure cause.
- User explicitly does not want to capture screenshots, copy logs, or perform troubleshooting. Do not ask them to do so.
- No product source or test expectations were changed in response to this failure. Windows acceptance remains failed/unresolved; Linux jobs remain passed. Next action is to establish a secure machine-readable CircleCI diagnostic channel or otherwise obtain the actual failing step output before making a targeted fix.


## 2026-12-17 · Windows MSVC acceptance script correction

- User-provided Windows job output shows the first failing command reports `%i was unexpected at this time.`
- The failure is in the Windows CI script's CMD `for /f` loop used to discover Visual Studio, before MSVC SDK tests compile.
- Replaced the CMD loop with PowerShell `vswhere.exe` discovery and an explicitly generated temporary `.cmd` file to initialize `VsDevCmd.bat` and run all six existing MSVC SDK compile/test pairs in one environment.
- Kept every original C++ test executable and failure check. No test was removed or skipped; no ATC product source was modified.
- Acceptance remains pending until the Windows job completes successfully on a subsequent `[windows-test]` main commit.


## 2026-12-17 · Full CI acceptance passed on main

Verified against GitHub commit status for `ffbad8a103957eb0d0c2d199120795c0473d513e` (current `main` HEAD at verification time):

- `ci/circleci: linux-sdk`: **success**.
- `ci/circleci: linux-dotnet`: **success**.
- `ci/circleci: windows-acceptance`: **success**.
- Combined commit status: **success**.
- CircleCI workflow: https://app.circleci.com/workflow/7bef2bf1-86db-484f-90d1-398268cf18bf
- The Windows MSVC acceptance script correction is therefore verified by a successful Windows job. The Linux Docker executor image corrections are also verified by successful Linux jobs.
- Scope of this result: CI acceptance jobs passed for this commit. This does not mean all ATC product features or all project development phases are complete. Continue with the next item in the approved development checklist; do not skip ahead or mark unrelated features complete.

## R01.10 · Coherent METAR lifecycle regression

- After a valid Coherent METAR has been received, advancing the Bridge telemetry generation must clear `LatestMetar`.
- After a valid Coherent METAR has been received, a `telemetry_stale` connection event must clear `LatestMetar`.
- These are Host cache-lifecycle tests using the real child-process pipe fixture with synthetic protocol messages. They do not verify the live Coherent provider or MSFS 2024 runtime behavior.

## R01.10 · Coherent METAR provider timeout tests

Node tests now cover default and invalid timeout policies, a provider that never resolves, a late provider result after timeout, and a provider rejection. Timeout/failure paths must never publish a METAR envelope. The exact code commit is `32594e5536f2f0bbc29b4b1987bb124e990941d2`; CircleCI Linux SDK (Node adapter suite) and Linux .NET were successful at the latest poll, with Windows acceptance pending.

These are adapter contract tests with injected functions; they do not verify the WIP MSFS provider or its live response schema. The GitHub Actions fallback jobs failed before executing steps and are not counted as test failures or passes.

## R01.10 · Coherent METAR provider timeout exact-commit CI result

CircleCI checks for code commit `32594e5536f2f0bbc29b4b1987bb124e990941d2` all succeeded: Linux SDK (including Node adapter tests), Linux .NET, and Windows acceptance. This validates the offline source-adapter timeout contract in the configured CI matrix only. The WIP Coherent provider and live MSFS 2024 behavior remain unverified.

## R01.10 · Official SDK build preflight regression

The PowerShell preflight suite now verifies missing SDK root, missing official SimConnect.h, missing SimConnect.lib, every required API/CommBus token, non-x64 target architecture and compiler availability. These use synthetic filesystem/header fixtures and do not compile the native Bridge or replace official SDK/live simulator validation. Code commit: `1d62a4244cc26cacb5fc04c4715a7f1397f5fe3c`. CircleCI Linux SDK passed; Linux .NET and Windows acceptance were pending at the latest poll.

## R01.10 · Official MSFS 2024 SDK native Bridge build in CircleCI Windows acceptance

The existing CircleCI windows-acceptance job runs the official SDK installer/build script after the existing MSVC and PowerShell regressions. The script reads the official MSFS 2024 SDK manifest, downloads the Core installer from the Microsoft SDK host, validates the MSI Authenticode signature, installs the SDK on the ephemeral Windows runner, and invokes sdk/build.ps1 inside the Visual Studio x64 Native Tools environment.

A pass requires the complete sdk/bridge.cpp native compile and link against the official SimConnect.h and SimConnect.lib, and a produced YunjiSimConnect.exe with a recorded SHA-256 hash.

The first exact CircleCI run for commit 834e4a9fd1b3b670ccf7b455b86e942cb5a99d45 failed in the native-build step. The supplied screenshot shows only the outer PowerShell wrapper error ("Official MSFS 2024 SDK native Bridge build failed"), not the underlying exception. Therefore the failure stage and native compiler outcome are unknown; this run is not native-build acceptance evidence.

The diagnostic follow-up invokes the script in the existing PowerShell session instead of launching a child powershell.exe and replacing its error with a generic exit-code message. It is designed to record a named build stage, exception type/message/position/stack, a transcript, build report and failure-details.txt. CircleCI teardown is configured to store sdk/out/ci-native even if the build step fails or is canceled.

For exact diagnostic commit `da4feae03a0426504b2869867634cb815d4b0f5f`, Linux SDK and Linux .NET passed, but Windows Acceptance failed. The GitHub status description does not expose the failed step or its output. CircleCI provides the failure-report command `circleci run get 0d36b510-3c21-424f-8a0c-13cc2befd9e3 --failure-report`. The actual failure report and uploaded artifacts must be inspected before attributing the failure to the installer, SDK preflight, MSVC or C++ compiler.

This job does not launch MSFS 2024. A successful native build does not verify live SimConnect connection, CommBus event delivery, Coherent GET_METAR_BY_IDENT parameters/return schema, or simulator runtime compatibility. Those remain separate live-simulator acceptance gates. Synthetic SDK fixtures and portable tests are not substitutes for this native build.


## R01.10 · Windows native-build stage separation

The follow-up to the Windows acceptance failure adds distinct exit codes for Visual Studio x64 environment initialization and the SDK build script. The SDK build script emits named stage markers for SDK root/file checks, SimConnect API checks, CommBus checks, architecture validation, compiler discovery, and native compile/link. The CI wrapper records the last stage and both child exit codes in build-report.json and failure-details.txt. PowerShell fixture tests assert that the preflight stage markers are emitted in order. These tests do not claim an official SDK compile pass; the exact Windows CircleCI job must pass before native compile/link is accepted.


## R01.10 · Windows native-build stage diagnostics

The native command wrapper now returns distinct exit codes: 11 for Visual Studio x64 environment initialization and 21 for the SDK build script. The SDK build script emits named stage markers for SDK root/files, SimConnect API, CommBus API, MSVC architecture, compiler discovery, and compile/link. The wrapper records the last stage and both child exit codes in the version-2 build report and failure-details.txt. Fixture tests verify the SDK preflight stage markers; these tests do not claim official SDK compile acceptance.


## R01.10 · Exact-commit CI status — b1af803

- Linux SDK: success (includes the SDK preflight stage-marker regression).
- Linux .NET: pending.
- Windows acceptance: pending.
- GitHub Actions fallback run 50071302586 failed before its jobs exposed any steps or logs; it is not evidence of a source-code or compiler failure.
- Native compile/link remains unaccepted until the exact Windows acceptance job passes.


## R01.10 · Windows Acceptance failure — exact commit b1af803

- CircleCI Linux SDK and Linux .NET passed; Windows Acceptance failed for code commit `b1af803158a877d74c6e413d427e59721e9662ad`.
- Workflow: `f5abb7bf-7083-4abd-a63f-1546d1af2159`; Windows job: `5b0ee8ce-9a23-488c-b6af-60694ceb158f`.
- The job-level exit code does not identify the failing step. The Windows job runs environment checks, Demo build, Core tests, manual-route tests, MSVC SDK tests, PowerShell regressions, and the official SDK Bridge build. No claim may be made that the final Bridge compile step was reached.
- The authenticated CircleCI failure report and uploaded `sdk/out/ci-native` artifacts are required to identify the root cause. GitHub commit status metadata alone is insufficient.
- This run is a failure, not acceptance evidence. Do not mark R01.10 native compile/link complete; live MSFS runtime validation remains a separate later gate.


## R01.10 · Diagnostic artifact upload confirmed; root cause pending

- Screenshot confirms failure at CircleCI step **Build native Bridge against official MSFS 2024 SDK** (1m16s).
- The uploaded CircleCI log excerpt confirms six artifacts were successfully stored under `msfs2024-official-sdk-native-bridge`: `failure-details.txt` (1.6 KB), `build-report.json` (1.8 KB), `native-build.stdout.log` (3.2 KB), `native-build.stderr.log` (445 B), `native-build.transcript.log` (13 KB), and `sdk-install.log` (6.1 MB).
- The excerpt is only the artifact upload summary. It is not the diagnostic files themselves.
- Root-cause diagnosis requires reading `failure-details.txt` and `build-report.json`; inspect logs to corroborate. Do not mark native compile/link passed unless the report confirms compiler/linker success and the expected Bridge executable exists with a recorded hash.

## R01.10 · Exact compile/link stage failure details

- failure-details.txt from CircleCI Windows job 5b0ee8ce-9a23-488c-b6af-60694ceb158f reports FAILURE_STAGE=sdk_compile_and_link, NATIVE_COMMAND_STAGE=run_sdk_build, MSVC_ENV_EXIT_CODE=0, SDK_BUILD_EXIT_CODE=1, SDK_BUILD_STAGE=compile_and_link.
- The MSVC environment initialized successfully and sdk/build.ps1 reached the cl.exe invocation stage; the compile/link command returned exit code 1.
- This rules out the earlier SDK install and MSVC initialization hypotheses for this particular run. It does not identify the source-level/compiler/linker cause.
- Next diagnostic: read native-build.stderr.log (445 B), then native-build.stdout.log (3.2 KB) if necessary. Only patch after identifying the first concrete C++ diagnostic.
- No compile/link pass, executable hash, or live MSFS validation has been demonstrated. R01.10 remains open.

## R01.10 · MSVC exit code 2 — wrapper error, not root diagnostic

- The supplied native-build.stderr.log excerpt reports "MSVC native bridge compile/link failed: 2" at sdk/build.ps1 line 66.
- The build script checks $LASTEXITCODE after invoking cl.exe and throws this wrapper message when it is nonzero.
- The failure report confirms SDK_BUILD_STAGE=compile_and_link, SDK_BUILD_EXIT_CODE=1 (the PowerShell build script's exit code), and MSVC_ENV_EXIT_CODE=0. The native stderr wrapper reports the underlying cl.exe status as 2.
- The exact compiler/linker diagnostics are still missing. Read native-build.stdout.log before changing bridge.cpp or link configuration.
- No compile/link pass, executable hash, or live MSFS runtime validation has been demonstrated.


## R01.10 · MSVC C2039 Batch::enumerationComplete fix

- Compiler evidence: official MSFS 2024 SDK build failed at bridge.cpp lines 568 and 863 because yunji::sim::traffic::Batch has no member enumerationComplete.
- Root cause: method naming mismatch. The actual declaration in sdk/traffic.hpp is enumeration_complete(); sdk/bridge.cpp already used that exact API at line 819.
- Fix: changed both incorrect call sites to enumeration_complete(). No data layout, SimConnect SDK call, traffic batch completion criteria, or timeout behavior changed.
- Existing sdk/traffic_test.cpp covers enumeration_complete() for complete, partial, duplicate, invalid, overflow, and protocol-error batches.
- Acceptance still requires the portable tests plus a successful official Windows SDK compile/link producing YunjiSimConnect.exe and SHA-256. Live simulator validation is not covered by this source fix.


## R01.10 · Windows acceptance trigger

- The source correction commit 34420b4b1eb6a4162b409b6a63aa1c13e460a150 omitted the CircleCI [windows-test] commit-subject token, so the Windows acceptance job was not scheduled by the repository's configured workflow filter.
- A documentation-only follow-up commit uses the required token to trigger windows-acceptance against the corrected main tree.
- This trigger is not test evidence. Accept the native build only after the Windows job passes and its artifact report records the executable path and SHA-256.


## R01.10 · Official MSFS 2024 SDK native Bridge build acceptance (2026-12-18)

- Source-fix commit: `34420b4b1eb6a4162b409b6a63aa1c13e460a150`.
- Exact verification commit on `main`: `06727c7a8245ce327d49ff181f2e4723ee107086`.
- CircleCI statuses on the exact verification commit: Linux SDK **success**, Linux .NET **success**, Windows Acceptance **success**.
- The Windows job runs the official SDK native build step. Its script downloads the official MSFS 2024 SDK Core package, verifies the MSI Authenticode signature, installs the SDK, initializes Visual Studio/MSVC x64, runs `sdk/build.ps1` against the official SimConnect header/library and CommBus definitions, verifies `YunjiSimConnect.exe` exists, computes SHA-256, and writes `build-report.json`.
- Result: the official SDK Bridge compile/link subtask passed. The CircleCI artifact URL could not be read by the current GitHub reader, so this document does not reproduce the hash value; the successful Windows job is the acceptance evidence for the script's success path.
- Not covered: a running MSFS 2024 session, live SimConnect connection/reconnect, actual CommBus delivery, Coherent METAR provider invocation/response schema, or real aircraft/scenery compatibility. Those gates remain pending and must not be inferred from CI.
- R01.10 and MOD-01 remain 🔄. No full product feature is marked complete by this result.


## R01.10 · Bridge process supervision regression

Added `LiveAirportBridgeSupervisorTests` for:
- unexpected child-session completion causing a fresh session to be created;
- clearing the previous session before reconnect so prior telemetry is not exposed;
- retry after a transient session-factory/startup exception;
- cancellation during the reconnect delay preventing another child launch;
- rejecting empty or non-positive retry schedules.

These tests use an injected fake session factory and prove only the supervisor state machine and process-lifecycle contract. They do not launch MSFS 2024, invoke SimConnect, prove a live reconnection, deliver CommBus messages, or verify the Coherent METAR provider. The Windows acceptance workflow runs this suite alongside `LiveAirportBridgeHostTests`.


## R01.10 · Windows Bridge diagnostic package exact-commit acceptance

For exact main commit `e2819b916f8a51f10d4d7ad193d338205ffceca0`, all configured CircleCI checks passed: Linux SDK, Linux .NET and Windows Acceptance. The Windows job executed the official MSFS 2024 SDK Bridge build and the Windows package script. The package script's success path verifies the official build report and Bridge hash, self-contained runtime files, airport data, packaged monitor help invocation, and ZIP entries.

The CircleCI ZIP artifact is named `bridge-monitor-win-x64`; the failure/success diagnostics artifact is `bridge-monitor-package-diagnostics`. This verifies build and packaging only. It does not launch MSFS 2024 or establish live SimConnect, CommBus or Coherent METAR provider behavior. The artifact contents were not independently downloaded during this review, so no package hash is recorded here.


## 2026-12-18 · MOD-01 / R01.10 · Bridge 运行报告离线核对
新增只读工具 `python3 tools/review_bridge_report.py <报告路径>`。按 BridgeMonitorCli 的 JSONL 核对连接状态、进程归属、遥测来源、代次与序号、经纬度范围和结束摘要。读取报告无需联网，无需上传到 GitHub。工具仅用于开发核验，不随用户安装程序交付。

- 回归命令 `python3 tests/test_review_bridge_report.py -v`，仅使用合成样本。覆盖进程切换、失去新鲜遥测及恢复、错误顺序、附属观测归属、无效载荷、残缺报告、摘要矛盾及 CLI 返回值。
- 退出码 0 表示本工具检查一致且有遥测，2 表示未观察到遥测，1 表示文件不可读取或需人工复核。采样竞态、系统时钟调整也可能导致复核提示。请保留原始文件，不要手改。
- frames 为核对的遥测帧数。freshToUnavailable 只计同一进程由新鲜变为不可用的次数。telemetryAcrossRestart 要求不同进程均有帧且观察到重启计数增长。附属天气、交通和 METAR 仅检查进程归属。输出 liveAcceptance 始终为 not_assessed。原始报告可能包含位置和本地路径，请勿提交。


## 2026-12-18 · MOD-01 / R01.10 · 许可审核异步等待与取消
OperationalClearanceGate 增加独立的 evidenceLookupTimeout，默认 5 秒，可配置 1 毫秒至 1 分钟。超时拒绝本次审核，沿用 EvidenceProviderFailure，不发许可、不复用迟到快照。调用方取消优先，AtcSession 记录取消事件。后续申请重新取证。证据新鲜度仍单独核对。
执行 dotnet test tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj --configuration Release。AtcSessionClearanceReviewTests 新增超时后重试与迟到回包、忽略取消的异步接口、取消与成功同时发生三项回归，并验证预取消不调接口。

<a id="r0110-gap-tests"></a>
## 2026-12-18 · MOD-01 / R01.10 · 遥测中断后的旧观测隔离

在 .NET SDK 8.0.428 的 Linux 环境，用现有 ScanFixture 子进程和系统管道发送合成消息。先复现中断期回填、恢复后旧交通批次重入、无失效通知时旧 METAR 仍可读三项失败。修复后的五个用例还覆盖飞行换代后沿用旧基础序号、静默超时期间有无读取、重复 METAR 以及恢复后的新消息。测试使用真实的 6 秒过期门槛。

```sh
dotnet test tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj -c Release --filter FullyQualifiedName~LiveAirportBridgeHostTests
```

本地 Release 全量 723/723 通过，Demo 构建、bridge-monitor 帮助入口及 Python 报告核对 8/8 通过。测试工程已有一处 CS1998 警告（OperationalClearanceGateTests.cs）。Windows 兼容性见对应提交的 CI。实机另需采集自选飞行 JSONL，复核暂停、加载、恢复和进程重启时的数据边界，不能从合成消息判断实机行为。

补充核验采用隔离的 ScanFixture、实际监控 CLI 和 JSONL 核对工具。合成报告有三帧、一次中断。初始交通批次 125 和恢复后新批次 128 可见，中断时的 126、恢复后引用旧序号的 127 和重复 METAR 均未出现。工具返回 `liveAcceptance=not_assessed`。本地另以 win-x64 多文件方式交叉发布，十个必需文件齐全，两份机场 JSON 与仓库原件一致。

[b8fec97](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b8fec97741b89f5390c2f778122270347057523d) 的 [CircleCI 复验](https://app.circleci.com/workflow/e086ae21-7ccb-4884-856e-6f8fb1ecb67f) 中，linux-dotnet、linux-sdk、windows-acceptance 均通过。该提交保留 412122b 的全部源码和测试。Windows 覆盖离线回归、官方 SDK 原生构建及工程诊断包打包。未运行真实 MSFS 2024。[GitHub Actions #440](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50149358646) 两个辅助作业失败，未返回步骤，日志 404，原因未明。

## 2026-12-18 · MOD-01 / R01.10 · 诊断观测同次读取

沿用真实子进程管道夹具。`DiagnosticSnapshotDoesNotMixObservationsAcrossPauseOrReload` 覆盖初始快照、遥测暂停时保持连接但无附属数据、换代恢复只见新天气、退出后全部清空。现有 CircleCI Linux Core 和 Windows Bridge Host 专项覆盖。不运行 MSFS，不能代替实测。

[代码提交 f73c9ee](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f73c9ee265d8a0a38c03b4b2cad8c473a5543299) 的 [CircleCI](https://app.circleci.com/workflow/152d17dd-3e82-426d-9bd3-5073aa80e033) 已结束，`linux-sdk`、`linux-dotnet`、`windows-acceptance` 均为 success。Windows 验证包括离线回归、官方 SDK 构建和工程诊断打包。未运行 MSFS 2024，不增加产品验收勾选。


<a id="r0110-pause-review"></a>
## 2026-12-22 · MOD-01 / R01.10 · Bridge 运行报告暂停、恢复与代次证据回归

`tools/review_bridge_report.py` 现在要求每帧遥测带有 `paused` 和 `simRate` 字段，并分别核对：

- `paused` 只能是布尔值或空值；缺失、字符串、数字或其他类型拒绝。
- `simRate` 只能是空值或有限的非负数值；布尔值、负数、非有限值和缺失字段拒绝。
- 暂停/恢复状态按 Bridge 进程分别统计；输出 `pausedFrames`、`runningFrames`、`unknownPauseFrames`、`pauseTransitions`、`pausedThenResumed` 和 `generationTransitions`。
- 既有进程归属、代次不倒退、序号递增、连接状态、附属观测归属和摘要一致性检查保留。
- 工具仍不判断实机验收，`liveAcceptance` 固定为 `not_assessed`；暂停或代次统计不能证明旧观测失效、暂停原因、加载阶段或运行许可。

回归命令：

```sh
python3 tests/test_review_bridge_report.py -v
```

本地 11 项通过，覆盖重启、失去遥测及恢复、错误顺序、暂停后恢复、暂停状态跨进程隔离、代次递增、缺失/错误字段、摘要矛盾和 CLI 返回值。代码提交 [8ec2df7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/8ec2df7e790d7e262e2228ee031cb3aaa1f397e3) 的 [CircleCI](https://app.circleci.com/workflow/6a6898f6-a579-410e-b81e-ed93f8672043) `linux-dotnet` 与 `linux-sdk` 均为 success；未触发 Windows 验收。本轮未运行真实 MSFS 2024，也未修改 Core 或生产放行逻辑。


## 2026-12-22 · MOD-01 / R01.04 · 多航空器会话管理回归

新增 `tests/ChineseAiAtc.Core.Tests/AtcSessionManagerTests.cs`，9 项测试覆盖：

- 稳定航空器键注册、重复键拒绝、同一会话重复登记拒绝、取消注册和查询。
- 显式键路由的会话隔离，不改变其他会话的通话历史或事件日志。
- 同呼号多机的呼号路由返回 `AmbiguousCallsign`，不修改任何会话；显式键仍可处理，修改呼号后唯一匹配可恢复。
- 缺失、冲突或未知呼号返回澄清；显式键路由下消息呼号与目标会话不一致时拒绝处理。
- 重复事件 ID（同会话同消息）返回 `DuplicateEvent`，同 ID 跨消息或跨会话返回 `EventConflict`，均不产生重复回复；新事件 ID 可继续处理。
- 呼号匹配忽略空白和大小写。
- 8 个并发请求使用同一事件 ID，只有一个被处理，其余为重复事件；会话历史只有一条。
- 空白键、空消息和非法事件 ID 的参数校验，以及未知航空器键返回 `AircraftNotFound`。

本地 Release Core 全量 733/733 通过；Python 报告核对 11/11 通过。代码提交 [0b91de5](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/0b91de58dda9ec775e4296c4f2f963afbc215c4b) 的 [CircleCI](https://app.circleci.com/workflow/6f298bfd-def3-4d22-9ae0-8d7350b92fa5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 定向回归过滤器包含并通过新测试类。真实 MSFS 多机场景未测试。


## 2026-12-22 · MOD-01 / R01.04 · Host 会话工作区与 WPF 预览回归

新增 `tests/ChineseAiAtc.Host.Core.Tests/HostSessionWorkspaceTests.cs`，6 项测试覆盖：

- 离线会话添加、键排序、摘要字段和重复键不替换。
- 按稳定键发送只更新目标会话摘要，其他会话不受影响。
- 同呼号多机按呼号发送返回歧义，不修改任何会话。
- 事件 ID 通过工作区保持幂等。
- 移除会话及缺失键。
- 非法呼号、未知呼号和未知初始席位不创建会话。

本地验证：

```sh
dotnet test tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj --configuration Release
dotnet test tests/ChineseAiAtc.Host.Core.Tests/ChineseAiAtc.Host.Core.Tests.csproj --configuration Release
dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj --configuration Release
```

本地 Core 734/734、Host 工作区 6/6、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。WPF 窗口运行行为尚未经 Windows 桌面人工验收。代码提交 [9a196b5](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9a196b56ae194e8f154220e099025bd04214c0fa) 的 [CircleCI](https://app.circleci.com/workflow/b769bc69-3b78-4b52-bbe8-c0fab972aae7) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 工作区测试。未运行真实 MSFS 2024。


## 2026-12-22 · MOD-01 / R01.04 · Bridge 本机呼号与 Host 自动会话回归

新增测试覆盖：

- `BridgeTelemetryIdentity.TryReadCallsign`：读取并裁剪有效呼号；拒绝 null、空 JSON、空/占位呼号、超过 32 字符、非 ASCII、错误字段类型和损坏 JSON。
- 有效遥测创建 `sim:user` 会话；同一规范化呼号不重置历史；呼号变化替换会话并清空旧历史。
- 清理只移除跟踪器自己创建的会话；遇到外部占用的 `sim:user` 不接管、不清理。
- 空遥测、非法遥测和非法本机初始席位拒绝处理。

本地验证：

```sh
dotnet test tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj --configuration Release
dotnet test tests/ChineseAiAtc.Host.Core.Tests/ChineseAiAtc.Host.Core.Tests.csproj --configuration Release
dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj --configuration Release
python3 tests/test_review_bridge_report.py -v
```

结果：Core 734/734、Host 工作区 14/14、Python 报告核对 11/11；WPF Host Release 构建 0 警告、0 错误。代码提交 [75746c0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/75746c089599f0a498331c37385ac15268a6bb2b) 的 [CircleCI](https://app.circleci.com/workflow/8006f7d0-b68e-40e1-b3e9-d10bfb9929f3) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已编译官方 SDK Bridge、构建 WPF Host 并运行 Host 工作区测试。未运行真实 MSFS 2024，WPF 连接面板的实际桌面操作尚未人工验收。


## 2026-12-22 · MOD-01 / R01.04 · 本机飞行序列回归

新增测试覆盖：

- `BridgeTelemetryIdentity.TryReadFlightSequence` 只接受正整数，拒绝缺失、零、负数、浮点数、字符串、布尔值和损坏 JSON。
- 同呼号在新 `flightSequence` 下会替换会话并丢弃旧历史；新序列缺少呼号时先清理旧会话，待同一序列的新呼号到达后再创建。
- 缺少 `flightSequence` 的遥测不会创建或修改本机会话。

本地 Core 734/734、Host 工作区 18/18、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告。代码提交 [7f88329](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7f88329f70535de8e0ce75101a5ddda7783cfb30) 的 [CircleCI](https://app.circleci.com/workflow/4060cc49-723b-4c87-bc6d-025bb253cc90) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已编译官方 SDK Bridge、构建 WPF Host 并运行 Host 工作区测试。未运行真实 MSFS 2024。


## 2026-12-22 · MOD-01 / R01.04 · 交通目标稳定 Token 回归

新增 portable `sdk/traffic_test.cpp` 场景：

- 不同对象 ID 即使呼号相同也获得不同 token；
- 完整枚举中缺席的目标被退休，不完整枚举保留已有 token；
- 对象身份字段变化分配新 token，同一对象身份连续时复用；
- `reset` 清空映射但 token 不复用；重新完整枚举缺席后返回新 token；
- 用户航空器不进入交通身份注册表。

新增 Host 测试：同一交通批次重复 `trafficToken` 会被拒绝，批次无法标记为完整。

本地 `sdk/traffic_test.cpp` 通过（无 UBSan 运行库，未带 sanitizer）；Core 735/735、Host 18/18、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告。代码提交 [96581d4](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/96581d40239e29fcec75141d9090621c39ff978e) 的 [CircleCI](https://app.circleci.com/workflow/7c1d1771-04ac-4013-80b0-a134dba3bfef) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；CircleCI 已以 UBSan 编译并运行 portable 交通测试。未运行真实 MSFS 2024。


## 2026-12-22 · MOD-01 / R01.04 · 交通目标会话准入与缺席清理回归

新增 Host 测试覆盖：

- 只有完整快照中的成员目标可以建立会话；不完整快照和非成员目标拒绝。
- 稳定会话键包含 Bridge 进程实例与 `trafficToken`，重复建立返回重复注册。
- 缺少呼号、占位呼号或无效初始席位拒绝建立。
- 完整快照缺席时移除跟踪器拥有的会话；不完整和空观测不推断缺席。
- Bridge 进程变化移除旧进程会话；`Clear` 只清理自身拥有的会话。
- 同呼号不同 token 建立两个独立会话；按呼号发送返回 `AmbiguousCallsign`，按稳定键发送只修改目标会话。

本地 Core 735/735、Host 25/25、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告。代码提交 [5131de4](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5131de4a05138604ac78ecbedb8581a796b54a38) 的 [CircleCI](https://app.circleci.com/workflow/d4d96ad1-f96b-4fba-9bc5-3d8e8e9a4a2a) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success。未运行真实 MSFS 2024，WPF 交通面板尚未人工验收。


## 2026-12-22 · MOD-01 / R01.09 · Host 本地历史集成回归

新增 Host 测试：

- 通过 `HostSessionWorkspace(eventJournalSink: store)` 创建会话并发送通话；重新打开同一历史目录后列出会话、按会话/呼号/关键词/席位搜索到通话，并导出完整 JSONL；验证导出首行 schemaVersion 与事件计数。
- 历史目录路径被文件占用时，ATC 指令仍处理成功，但会话摘要报告持久化 Degraded 及错误码。
- 通过 Host 历史工作区读取完整复诵生命周期事件。
- 文件导出拒绝落在通话历史目录内；导出到其他目录后可由新的日志存储重新列出并校验。

WPF Host 新增“通话与复诵历史”窗口，支持调用查询、复诵事件按会话加载和整会话 JSONL 导出。该窗口尚未在当前环境人工运行验收。

本地 Core 735/735、Host 29/29、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告、0 错误。代码提交 [cd8c859](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cd8c859688b5d41a74999cd4045bdfd9f8e6be7d) 的 [CircleCI](https://app.circleci.com/workflow/b604d06f-71d0-40f4-af8b-c5c1e8865c5f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。


## 2026-12-22 · MOD-01 / R01.01 · 可配置英文确定性通话回归

新增 Core 测试：

- 默认语言为中文；七个席位均有英文称谓；九个 Core 意图的英文回复带原有保守安全语义。
- 英文冲突/越界字段核对要求澄清且不采信；英文跑道 LEFT/RIGHT/CENTER 和高度字段可解析；英文复诵文本可被 `ReadbackVerifier` 正确核对，错误复诵生成英文纠错。
- 会话语言切换、管理器全局切换、摘要语言字段和非法语言拒绝；Host 工作区对既有和后续会话应用语言。
- WPF Host 顶栏增加“通话语言”选择器；WPF 桌面交互尚未在本环境人工验证。

本地 Core 758/758、Host 30/30、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告、0 错误。代码提交 [349c03a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/349c03ace571dd6ba03c1ce7978ca3253a724d49) 的 [CircleCI](https://app.circleci.com/workflow/9c3d93a8-5a78-446b-98ce-b7356bcdfd4c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。


## 2026-12-22 · MOD-18 / V18 · 复诵播报生命周期回归

新增 Core 测试：

- 分发后开始播报；同一会话重复开始被拒绝；错误播放 ID 不影响活动播报；完成后不清除待复诵指令或语言错误结果。
- 失败可重新开始且不重复 `ReadbackDispatched`；取消、失败或关闭后旧 ID 不能完成新播报；新指令替换会自动取消旧播报；未分发文本时开始被拒绝。
- 播报消息按会话中文/English 输出；播报开始/失败/完成事件持久化并由 `ReadReadbackHistory` 返回；`CurrentSchemaVersion=3`，schemaVersion 2 历史仍可读取。
- WPF 历史窗口复诵页显示播报开始/完成/失败/取消事件标签；Host 尚未实际调用播报 API。

本地 Core 767/767、Host 30/30、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告、0 错误。代码提交 [f743e1d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f743e1d91af4cbcba5b6c2f0e06bb5e4e24595c3) 的 [CircleCI](https://app.circleci.com/workflow/b6f61e91-add4-4138-b2a0-97cb45f961c0) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。


## 2026-12-22 · MOD-01 / R01.03 · 航司与英文航路识别回归

- 20 条中文航司别名/全称数据行：所有规范化结果、唯一呼号和 `UntrustedFields` 均为空。
- 拉丁呼号不产生 ReportedAirline；冲突呼号不报告航司且标记 Callsign 不可信；AircraftSnapshot 回退不产生航司。
- 英文 route 在 `maintain 3000 feet`、`runway 36`、`ready for departure` 前停止；同时校验解析到的高度、跑道和意图。

本地 Core 793/793、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [58cb330](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/58cb330cebf45a5990e15bb18738395db54d997a) 的 [CircleCI](https://app.circleci.com/workflow/757c1e6b-484b-408e-8ac8-1bcfacf65be7) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.01 · 全角色共享音频队列回归

- 8 种角色（含 ATC、副驾驶、机长、乘务长、客舱、系统警报及 ATIS/试听）共用同一 FIFO 队列，按入队顺序出队。
- 待播报重复请求编号拒绝且不替换原请求；编号、文本、角色、语言非法与长度边界均拒绝；空队列出队返回 false。
- Snapshot 返回副本，Clear 清空待播报项并允许编号复用；请求出队后编号可重新入队。
- Windows 核心回归过滤器新增 AtcPhraseologyLanguageTests、AtcAirlineAndRouteRecognitionTests、ReadbackPlaybackLifecycleTests 与 GlobalAudioQueueTests。

本地 Core 797/797、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [58c31de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/58c31de9ad9f5e4d278471febab4b262e6c5fed9) 的 [CircleCI](https://app.circleci.com/workflow/6acee239-66df-4a7c-9662-70fa6fbc64c2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已运行扩展后的 Core 回归（含最近语言、航司、播报和队列测试类）并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-28 / R13.02、R13.05、R13.08 · 音频优先级与过期回归

- 不同优先级入队后，Snapshot 和出队顺序为 SafetyCritical → High → Normal → Routine，同级保持先入先出。
- 到期/过期请求通过 PruneExpired 或 TryDequeue 被丢弃；过期条目即使优先级更高也不会被取用；有效高优先级条目仍先出队。
- 非 UTC/default 过期时间、无效优先级被拒绝且不改变队列。原有角色共享、重复编号、长度边界、Snapshot/Clear 测试继续通过。

本地 Core 800/800、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [d3dc998](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d3dc99801e1cec3cba43e5a66038a42fe31fd06a) 的 [CircleCI](https://app.circleci.com/workflow/87814b4d-fbf1-461e-8570-70d18a025163) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioQueueTests 并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-28 / R13.03、R13.04 · 活动播报与单输出防重叠回归

- 新管理器在已有一个活动播报时拒绝第二次开始，且不修改队列；准确 playbackId 完成后才释放，旧/错误 ID 无法结束或取消活动播报。
- 失败和取消释放活动槽后可显式开始下一条；过期条目在开始前被跳过，优先级顺序保持。
- 无待播报开始返回 NoPendingRequest；空 playbackId 抛 ArgumentException；错误 ID 返回 PlaybackNotFound 且不改变活动状态。
- Windows 核心回归过滤器新增 GlobalAudioManagerTests。

本地 Core 804/804、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [fd06a8c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/fd06a8c68463f0405b8dfe1168c87c582820633e) 的 [CircleCI](https://app.circleci.com/workflow/00a6ff83-b922-4e2b-b8c4-f99b77ed90be) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests 并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-28 / R13.02、R13.04、R13.08 · 音频抢占与停止确认回归

- TryPeek 在过期清理后返回队列首项且不移除；过期安全提示不会阻塞有效请求。
- 活动低优先级播报遇到严格更高优先级请求时返回 InterruptionRequired；重复请求返回 WaitingForStopConfirmation；同/低优先级不抢占。
- ConfirmStopped 仅接受当前活动 ID；Cancel 丢弃、Restart 重新排队；确认后显式 TryStartNext 才可在高优先级播报结束后恢复重排队项；无抢占请求或错误 ID 的确认不改变状态。
- 非法中断策略在入队时拒绝；活动请求 ID 不能再次入队。

本地 Core 809/809、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [3dd505c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3dd505cc7105a10616ccc384b0a40730f0d41272) 的 [CircleCI](https://app.circleci.com/workflow/28cf3738-6019-4087-9105-8dc4e1696ad9) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests/GlobalAudioQueueTests 并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.07 · 手动暂停/恢复与播放历史回归

- 暂停/恢复准确活动 ID；暂停后活动槽仍被占用，TryStartNext 返回 PlaybackPaused；重复操作和错误 ID 被拒绝。
- 暂停态遇到更高优先级请求仍进入 InterruptionRequired；待停止确认期间暂停/恢复返回 WaitingForStopConfirmation。
- 完成/失败/取消/停止四类终态写入历史（带时间戳/消息），Clear 清空；历史最多 1024 条，超过时丢弃最旧。
- 历史与暂停/恢复均为内存状态，不代表实际音频已播放，也未持久化。

本地 Core 813/813、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [f511e82](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f511e8207d0e105bf281e2b84fd21a14798d649f) 的 [CircleCI](https://app.circleci.com/workflow/f052e67f-effa-4d22-9a40-5f7d618ceeb5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests 并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.06 · 分角色音频设置回归

- 八角色默认配置（音色/风格为空、音量 80、语速 1.0）；角色更新互不影响。
- VoiceId/Style 空白归一为 null、文本裁剪；音量 0/100、语速 0.5/2.0、音色 128、样式 64 边界通过。
- 未定义角色、音量 -1/101、语速 0.49/2.01/NaN/∞、音色 129、样式 65 被拒绝且不修改已有配置；Reset 恢复默认。
- 音色 ID 仅为输入字符串，不验证供应商授权、支持或额度。

本地 Core 818/818、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [f974596](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f974596fc09e47d251183d97e2e1e648289c24ea) 的 [CircleCI](https://app.circleci.com/workflow/a40b602d-8b2c-448a-8190-aa171914899f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioSettingsTests 并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.06 · 分角色设置的 Host 持久化回归

- Host.Core：缺失设置文件保持默认且无告警；保存后由新工作区重新加载并保留 ATC/客舱角色配置；损坏 JSON 回退默认并告警；无效角色项（音量 200）被跳过、有效项仍加载。
- WPF Host 新增音频设置窗口及入口；仅验证 Release 构建，不包含 Windows 桌面人工操作。
- 设置窗口和 Host.Core 不验证 Provider 音色授权、模型、额度，也不产生真实语音。

本地 Core 818/818、Host.Core 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [284ed3b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/284ed3b62208e0fd1a8b03bfd53c43ddc1dfce75) 的 [CircleCI](https://app.circleci.com/workflow/373a7ac4-df6d-4459-87a8-d7d4b93bd444) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.06 · 中英文分支音色配置回归

- 中文覆盖优先、English 未覆盖时回退默认 VoiceId；未配置角色和无效角色返回 null；更新后 English 覆盖生效。
- 三个 Voice ID 均裁剪、空白归一为 null；中文/English 超过 128 字符被拒绝且不修改现有配置。
- Host 设置 JSON 保存/重新加载保留默认、中文和 English Voice ID；缺失新增字段的旧文件仍可读取。

本地 Core 819/819、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [022d3bd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/022d3bd52d98a47466f8ddffa7eaf6b533eeff0c) 的 [CircleCI](https://app.circleci.com/workflow/38fc0ccc-b341-43be-8768-2563a5acedd5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


## 2026-12-22 · MOD-28 / R13.03 · 逻辑输出通道回归

- 通道名裁剪、空白归一为默认通道；每通道内优先级最高且最旧的请求先出队，其他通道不受影响；超长通道在入队时拒绝。
- 两个通道可同时拥有活动播报且均不重叠；默认通道不消耗其他通道的请求；同通道再次开始被拒绝。
- 一个通道的更高优先级请求不会抢占另一个通道；同通道抢占仍需要停止确认。
- Restart 重新排队后仍保留原通道；完成/取消/暂停仍以 playbackId 定位且不影响其他通道。

本地 Core 823/823、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [44237b0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/44237b05174352e62abcdbcbaf592879af883919) 的 [CircleCI](https://app.circleci.com/workflow/cc3ac58e-9f18-4c17-93e6-f979e13719af) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests/GlobalAudioQueueTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.06 · 分角色输出通道配置回归

- OutputChannel 默认 null，裁剪与空白归一；最大 64 字符接受，超过 64 被 InvalidOutputChannel 拒绝且不修改现有配置。
- Host 保存/重新加载保留角色 OutputChannel；旧文件没有该字段时仍加载为默认通道。
- 管理器仍以请求中的 OutputChannel 为准，不读取角色设置；无物理设备绑定或音频验证。

本地 Core 823/823、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [7955286](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/795528641a68134e75082462faab1fcce37b7eee) 的 [CircleCI](https://app.circleci.com/workflow/e70d41d5-fe2e-4282-bbf4-c15e7e07bd8c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.01、R10.02、R10.05 · 初始航司呼号目录回归

- 十家已知 ICAO 三字码（CCA、CES、CSN、CHH、CSC、CXA、CSZ、CDG、CQH、DKH）解析为对应规范中文航司名。
- 未知 ICAO 三字码（XYZ）不报告航司；IATA 二字码前缀（CA）不作为语音呼号映射。
- 目录按 ICAO/IATA/中文/英文/无线电呼号大小写不敏感查询；IATA 与 ICAO 保持独立。
- 既有中文别名、冲突呼号、航空器快照回退和英文航路测试保持通过。

本地 Core 834/834、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [00a233d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/00a233dbbaf02b38dc471d5d4b4d19e3a200da0b) 的 [CircleCI](https://app.circleci.com/workflow/624725f5-11fd-43a5-8c01-7c55bde44825) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.05 · 英文无线电呼号测试

- 十家航司的英文 RadioCallsign 加航班号均映射到规范中文名；表面呼号去掉空格。
- Xiamen Air / Shenzhen Air 的 AIR 子串不再产生第二个候选；未知三字码与 IATA 前缀仍不映射航司。
- 既有中文别名、冲突呼号、快照回退与英文航路测试继续通过。

本地 Core 844/844、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [1be4a85](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/1be4a85ae5e2f2c99fb5a11a7c9538a422be1581) 的 [CircleCI](https://app.circleci.com/workflow/835676d4-8211-4a22-ad97-1f4ea5d86fc2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.03、R10.04 · 呼号称读与规范化回归

- 国航/中国国际航空/Air China/CCA 等 11 种形式规范化为同一 CCA+航班号；IATA（CA）、未知三字码、缺航班号和五位航班号被拒绝。
- 中文读法使用洞/幺/两等数字；English 读法使用 zero/one 等单词；前导零保留。
- 尾字母、IATA、未知呼号与无效语言不产生读法；未集成会话匹配或 TTS。

本地 Core 866/866、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [6545427](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/654542788f31ec5cbc8e6ebc688e990d2e080595) 的 [CircleCI](https://app.circleci.com/workflow/e24963a9-6a4e-4c1d-b088-01973d4f2d59) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.04 · 会话/复诵别名匹配测试

- 会话呼号 CCA1234：中文“国航1234”经航空器键、英文“Air China 1234”经按呼号路由均处理成功，响应 callsign 统一为 CCA1234。
- 会话注册“国航1234”时，ICAO“CCA1234”可路由并返回注册呼号“国航1234”。
- IATA 前缀 CA1234 不匹配 CCA1234；按键路由返回 CallsignMismatch，按呼号路由返回 AircraftNotFound。
- 复诵别名“国航1234”/“Air China 1234”对 CCA1234 判正确；错误航司仍判呼号错误并生成正确呼号纠错。

本地 Core 870/870、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [06fc93f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/06fc93f9283fd3d9ebbe9f8c591b419a6769c7bd) 的 [CircleCI](https://app.circleci.com/workflow/39f5a306-bd72-40fa-b1f6-68c7560a94fc) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 AtcSessionManagerTests、ReadbackVerifierTests、ReadbackCorrectionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.03、R10.04 · 尾字母读法测试

- `CCA1234A` 中文读作“国航幺两三四 ALFA”，English 读作“AIR CHINA one two three four ALFA”。
- 前导零和尾字母组合 `国航0123Z` / `Air China 0123Z` 读法正确。
- 中文/English 数字读法、IATA/未知呼号拒绝、无效语言拒绝仍通过；尾字母不再被当作不支持的输入。

本地 Core 874/874、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [41592a1](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/41592a1e7e0081a34141b062f0261e68d00e5640) 的 [CircleCI](https://app.circleci.com/workflow/baf65b0b-6f69-40df-ab39-3d328957818c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.02、R10.03 · 中文电台呼号回归

- 中文电台呼号 DataRow：东方、南方、海南、四川、白鹭、深圳、山东、吉航均映射到对应规范中文航司；常用简称/全称继续有效。
- 中文读法使用电台呼号：东航/东方→东方，南航→南方，海航→海南，川航→四川，厦航→白鹭，深航→深圳，山航→山东，吉祥→吉航；数字逐位读法不变。
- 规范化和英文读法规则保持不变。公开资料存在差异，最终官方核实未完成。

本地 Core 894/894、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [9d21674](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9d21674e3c9d8066b530b99400e93a0a487f2d55) 的 [CircleCI](https://app.circleci.com/workflow/f0b11504-2f41-4098-bd19-0214214f5713) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-04 / R02.04、R17.04 · 全国区调骨干数据回归

- 计划包含 7 个模拟大区、267 个城市/服务区、267 个 ACC 扇区；85 个候选城市与 182 个机场服务区完整覆盖 270 个机场；机场/终端条目仍为 0。
- 267 个频率均在 130.000–136.650 MHz、25 kHz 栅格、COM1、启用，且全局唯一。
- 534 条交接路线构成连通图，每个 handoffTargetSectorId 都有对应路由；FrequencyPlanValidator 0 错误、仅 1 个预期 `CATALOGUE_NOT_POPULATED` 警告。

本地 Core 898/898、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。代码提交 [02f561b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/02f561ba4a250f164c617911a9cbfb3d23f027b9) 的 [CircleCI](https://app.circleci.com/workflow/2a16fc47-b400-45ac-bdb5-37c08fbc76be) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 NationalAccBackboneTests，Host 构建与 Host.Core 回归通过。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


## 2026-12-22 · MOD-04 / R02.08 · 频率计划覆盖报告测试

- 正式计划报告为 0/270 机场、0/1350 标准席位、267 城市/服务区、267 ACC、267 有效 ACC 频率、0 未配置频率、534 区调交接、0 错误/1 警告，阶段 AccBackboneOnly。
- 样例完整计划报告 Complete；将 ACC 频率改为无效后 MissingFrequencyCount=1 且不再完整。
- Markdown 包含“仅区调骨干”“0 | 270”“MSFS 2024”等边界说明，不声称全国覆盖。

本地 Core 902/902、Host 34/34、Python 报告 11/11 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [ad8afbb](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ad8afbb72b8665ccc58a14c92f9e66fb26ffa20a) 的 [CircleCI](https://app.circleci.com/workflow/337e7b52-3a40-4cfc-aea5-1ecca772d5da) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 NationalAccBackboneTests 与 FrequencyPlanCoverageReportTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-23 · R02.05、R02.07 机场频率与全网计划测试

- 正式计划 0.3.0 含 270 个机场、1350 个启用标准机场席位、267 个 ACC 扇区、1617 个启用频率、2424 条交接路线；机场/ACC 启用频率按地区核验不重复。
- 机场行均使用项目 `airportRecordId`；schema v2 不要求 `simAirportIdent`。schema v1 仍要求模拟器标识；v2 缺 `airportRecordId` 会被拒绝。
- 每个机场均有 DEL/GND/TWR/DEP/APP 五个启用席位；每个机场存在 DEL→GND、GND→TWR、TWR→DEP、TWR→GND、DEP→ACC、ACC→APP、APP→TWR 七条路线；DEP/APP 均被所属城市引用。
- 覆盖报告对频率计划范围显示 Complete：270/270 机场、1350/1350 标准席位、0 个未配置频率、0 错误/0 警告；MSFS 绑定仍为 0/270 且不混同。

本地 Core 908/908、Host 34/34、Python 报告 11/11 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [9bd1167](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9bd1167934838e40b9713c27611aec188acceaf8) 的 [CircleCI](https://app.circleci.com/workflow/c688bff2-b1c0-4ef7-8403-7555a01cb931) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 NationalAirportFrequencyPlanTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024 或真实 COM。


## 2026-12-23 · MOD-02 / R02.08 · Host 覆盖面板测试

- 新增 3 项 HostCoverageWorkspace 测试：读取本地正式频率计划与机场映射账本生成两报告；缺失数据目录报告警告且不抛出；频率计划 JSON 损坏时仍保留机场映射报告。
- 本地正式数据断言：频率计划 270/270 机场、1350/1350 标准席位、267 ACC、1617 个有效频率、2424 条路线、0 缺失；机场映射 0/270 已核验、270 待处理、270 未解决机场。
- Core 908/908、Host.Core 37/37、Python 11/11；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [40562d1](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/40562d11ed37bd32395d314c5c6123f63592e4a9) 的 [CircleCI](https://app.circleci.com/workflow/849a0525-34c8-4c59-8124-29d6009ff42a) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


## 2026-12-23 · MOD-05 / R02.03 · APRON/GND 合并席位测试

- 正式计划 0.4.0：270 机场、1620 个逻辑席位、1350 个机场通信组、1617 个有效频率、2964 条交接路线；每场 6 个逻辑席位、5 个通信组、9 条路线。
- APRON/GND 均为启用、同频、同 COM/间隔，双向 `combinedWithPositionIds`；DEL→APRON→GND 与 GND→APRON 逻辑交接均存在。
- 合并组校验收紧：单边合并报 `COMBINED_POSITION_NOT_MUTUAL`，频率不一致报 `COMBINED_POSITION_FREQUENCY_MISMATCH`，停用成员报 `COMBINED_POSITION_DISABLED`；同一机场约束同步检查。
- Core 911/911、Host.Core 37/37、Python 11/11；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [23627c6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/23627c621eb412ee8fe488eebaa46551a99506ef) 的 [CircleCI](https://app.circleci.com/workflow/afd8069c-705a-444d-a66c-6609a1de01ec) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。未运行 Windows Host/COM 实机或 MSFS 2024。


## 2026-12-23 · MOD-05 / R01.02 · 七类席位专业用语测试

- SeatPhraseologyLibraryTests 共 8 项：七席均存在、示例数量与字段完整、控制员示例不含“可以起飞/可以着陆”未验证许可、CheckIn 对七席分别追加对应的首次联系提示。
- 既有 AtcResponsePhraseologyCoverageTests 和 AtcPhraseologyLanguageTests 继续通过，英文模式不受影响。
- Core 919/919、Host.Core 37/37、Python 11/11；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [67f107d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/67f107d83826db335d61f86ce5bb9900261c206e) 的 [CircleCI](https://app.circleci.com/workflow/035e677d-7dc6-45fd-a57b-06258bcde37c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。未运行 Windows Host/COM 实机或 MSFS 2024。


## 2026-12-23 · MOD-02 / R02.02 · 机场身份与状态校验

- 新增 4 项 AirportCatalogTests：拒绝非法省区/民航地区/机场状态；拒绝非法定期航班/模拟器匹配状态；verified-match 缺模拟器标识必须拒绝；单条验证记录可接受且不会填充其他机场。
- 270 条目录记录继续通过既有机场目录校验；当前模拟器标识 0/270，逐机场定期航班状态未逐项核验，城市关联 88/182；测试不把未知值当已验证。
- Core 923/923、Host.Core 37/37、Python 11/11；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [40531a0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/40531a072aad4053ec7a2a6e41219fc1f4087aac) 的 [CircleCI](https://app.circleci.com/workflow/56ee7fff-1149-4a8d-854a-e1038fdd547c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已加入 AirportCatalogTests，Host 构建与 Host.Core 回归通过。未运行 Windows Host/COM 实机或 MSFS 2024。


## 2026-12-23 · MOD-04 / R17.04 · 逐段路线解析子范围（AI-A 交付）

- AI-A 交付 commit 51f4bc7，主控 fast-forward 合并。新增 9 项 FormalFrequencyRouteResolverTests，覆盖机场链、ACC 跨段同席、缺段、未知/错误席位类型/重复/越界声明、缺交接边、未知机场/终端不匹配、计划版本/结构异常、停用 ACC 和 APRON/GND 并席冲突。
- 以正式计划 0.4.0 验证 11 个机场/ACC 段与 10 条交接的完整链；解析结果不接真实 COM、MSFS、许可或自动转频。
- 合并后 Core 932/932、Host.Core 37/37、Python 11/11；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [284a8ea](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/284a8ea313087b46ce1f63c320d23490d0ab8845)（包含 AI-A 交付 `51f4bc7`）的 [CircleCI](https://app.circleci.com/workflow/ba9f07ca-3a93-4215-b5c8-5d4b6d45dc66) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 FormalFrequencyRouteResolverTests，Host 构建与 Host.Core 回归通过。

## 2026-12-23 · MOD-31 / R16.11 · 一键系统诊断测试

- Core 新增 4 项 `SystemDiagnosticsServiceTests`：正式数据报告记录环境/版本、三份数据文件版本/计数/SHA-256、校验状态、能力与限制，且 JSON 不含绝对路径/用户名/机器名；频率计划 JSON 损坏、音频无效角色和 Bridge 文件名错误被隔离并脱敏 Voice ID；语义损坏 JSON（null 记录/集合）不抛入调用方；导出原子写入并拒绝覆盖受保护输入。
- Host.Core 新增 2 项 `HostDiagnosticsWorkspaceTests`：本地正式数据可运行并导出 JSON/Markdown；频率计划损坏时仍导出失败报告，且拒绝覆盖数据文件。
- Demo `diagnostics` 入口实测 JSON 导出成功（正式数据总体警告、0 失败、7 未测），用法错误退出 64，数据目录缺失时报告仍导出且退出 2。WPF Host 增加“一键诊断...”入口并 Release 构建通过；未运行 Windows 桌面人工操作。
- 主控合并后本地 Core 936/936、Host.Core 39/39、Python 报告 11/11 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。Windows 核心回归过滤器已加入 `SystemDiagnosticsServiceTests`。代码提交 [b82f8d7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b82f8d74dd2aed445ffe30d27154efde5a843aee) 的 [CircleCI](https://app.circleci.com/workflow/7badd74f-7b74-4b8c-b45c-4304f9a18ac5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 `SystemDiagnosticsServiceTests`，Host 构建与 Host.Core 回归通过。
- 诊断不连接 MSFS、不读取遥测、不访问/调谐真实 COM、不播放音频、不调用 STT/TTS；连接、遥测、机模、COM、音频输出和语音服务均记为未测，不改变电脑验证状态。


## 2026-12-23 · MOD-04 / R17.04 · Host 航线区调预览测试

- Host.Core 新增 8 项 `HostRoutePreviewWorkspaceTests`：正式计划 0.4.0 下完整 11 段/10 交接链、两个 APRON/GND 并席交接均不调谐；缺少责任席阻止并返回 `MISSING_SEGMENT`；未知席位保留解析器 `UNKNOWN_POSITION`；路线/责任席畸形 JSON 返回稳定输入码且不发布部分结果；拒绝未知属性和重复属性；正式计划缺失时给出警告并返回 `PLAN_REQUIRED`；有界文件读取可解析；超过 2 MiB 的路线文件返回 `ROUTE_FILE_READ`。
- 本地 Core 936/936、Host.Core 47/47、Python 报告 11/11 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。新增窗口未在 Windows 桌面人工操作，未连接 MSFS 2024 或真实 COM。
- 代码提交 [7a26d4b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7a26d4b44f40379a1ae880037949eecfa62fcbc3) 的 [CircleCI](https://app.circleci.com/workflow/e9ea4325-5b1a-4b15-bd70-5d35be488729) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收运行了 Host 构建、Host.Core 回归和 Core 定向回归。

## 2026-12-23 · MOD-01 / R01.03 · 报告航向与复合飞行参数识别测试

- AI-A 交付 commit `42ca08c`，主控 cherry-pick 为 `1b9d7ad`。净增 27 个测试用例，覆盖中英文报告航向、0/359 度边界、360/720 越界、重复与冲突、高度/速度/航向复合字段、与其他意图的优先级以及中文/English 响应用语。
- 断言报告航向只是观测：冲突/越界进入 UntrustedFields，不被选中，不替代许可或安全校验。R01.03 继续 🔄。
- 合并后本地 Core 972/972、Host.Core 47/47、Python 11/11；WPF Host Release 与 Demo 0 警告、0 错误。Windows 核心回归过滤器已加入 `AtcIntentParserCoverageTests`、`AtcResponsePhraseologyCoverageTests`。未运行 Windows 桌面人工操作、COM 实机或 MSFS 2024。
- 代码合并提交 [ffa86de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ffa86debb7d69a94cbc1e20a6e7845a8d97db705) 的 [CircleCI](https://app.circleci.com/workflow/feeee869-0c61-45fe-b676-2dc2fb2367f1) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。未改变 Windows 桌面人工操作、COM 实机或 MSFS 2024 状态。


## 2026-12-23 · MOD-32 / R15.01 · 离线航班自动记录基础测试

- 新增 9 项 `FlightRecorderTests`（合成数据）：事件严格校验且失败不消耗序号；每飞行单调序号与隔离、呼号不一致拒绝；状态/阶段/航线/管制/复诵/转频事件只记录已观测值、缺失字段在 JSON 中省略；JSONL 写入后重新加载并恢复续记；重复序号去重保留首次；序号缺口明确标记且不伪造；损坏/无效行报告并跳过；写入失败原始错误上抛、不发布事件且不消耗序号；注入时钟倒退拒绝。
- 9 项 FlightRecorderTests 全部通过；合并后本地 Core 972/972、Host.Core 47/47、Python 11/11；WPF Host Release 与 Demo 0 警告、0 错误。Windows 核心回归过滤器已加入 `FlightRecorderTests`。未运行 Windows 桌面人工操作、COM 实机或 MSFS 2024。
- 代码合并提交 [ffa86de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ffa86debb7d69a94cbc1e20a6e7845a8d97db705) 的 [CircleCI](https://app.circleci.com/workflow/feeee869-0c61-45fe-b676-2dc2fb2367f1) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。未改变 Windows 桌面人工操作、COM 实机或 MSFS 2024 状态。
- 本轮仅 Core 基础：不接入 MSFS、Bridge、Host 或云端，不含回放、着陆分析、云备份与实际飞行接入；R15.01 / MOD-32 继续 🔄。

## 2026-12-23 · MOD-01 / V01 · AI 候选意图边界测试

- 新增 17 项 `AtcAiIntentCandidateTests`：候选被采用但高度/速度/航向/跑道/航路不写回；已知意图和不可信输入不调用供应商；非法意图、低置信度、非法字段、呼号不符、确定性字段冲突、缺少报告值均拒绝；异步会话成功路径、失败、超时、调用方取消与事件日志 round-trip 均覆盖。
- 采用路径只改变意图和置信度，中文通话与事件顺序保持原有确定性路径；`AiIntentCandidateEvaluated` 只在供应商被咨询时记录，事件文件存储重新校验候选评估结构。事件 schema 仍为 v3。
- 测试使用确定性假供应商，不访问网络、不调用真实 AI、不包含厂商凭据；真实模型/**STT/TTS**/Host 界面与 Windows 桌面验收不在本轮范围。
- 本地 Core 989/989、Host.Core 47/47、Python 报告 11/11；WPF Host Release 构建 0 警告 0 错误。Windows 核心回归过滤器已加入 `AtcAiIntentCandidateTests`。代码提交 [d635289](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d6352899d67806dce2d80a97c5f9e62b5bef53f6) 的 [CircleCI](https://app.circleci.com/workflow/9779289d-679b-47a5-8ccd-b0e51229dc70) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## R14.02/R14.03 · ATIS 信息版本与中英文文本测试（离线）

- 新增 `AtisInformationManagerTests`：首版 A 代码与中英文同版、同内容重复采样不换版、微小抖动四舍五入不换版、内容变更 B/C 推进不跳号、27 版代码 A–Z 循环与序号单调、缺测显式不可用、未知/未核实跑道不播报为确定跑道、双单位冲突字段不可用而一致双单位接受、过期快照拒绝且不推进代码、版次随假时钟过期后同内容重发推进代码、未生效拒绝、无效输入（空快照/机场/时间窗/未来观测/机场混入）拒绝、越界与矛盾字段不可用、同内容不同有效期不静默延长、显式 now 覆盖时钟。
- 全部为离线调用方快照与假时钟，不连接 MSFS、网络、天气服务，不做播报/TTS。

## 2026-12-23 · MOD-32 / R15.08 · 本地记录检索、导出与保留测试

- 新增 12 项 `FlightRecordArchiveTests`（合成数据）：按飞行 ID、呼号、UTC 时间范围、事件类型与阶段筛选；空结果与跨文件稳定排序且源日志不被修改；单飞行导出往返保持顺序并保留缺口/重复信息；飞行不存在不写文件、覆盖需显式允许且不能覆盖源日志、导出目标不得位于源记录目录；损坏与半行、缺失目录、跨文件重复均报告而不误读；保留策略覆盖最多文件数、最大年龄恰好到期边界、总字节上限、活动文件永不删除、删除失败保留原文件并报告、无效策略与缺失目录。
- 仅本地部分：不接云备份、Host 界面、MSFS、COM 或真实飞行数据；R15.02 副驾驶/客舱事件测试后续另行加入，云备份仍未实现，R15.08 继续 🔄。

## 2026-12-23 · R14.02/R14.03 与 R15.08 主控合并测试

- AI-A `AtisInformationManagerTests` 新增 1 项分隔符哈希回归，共 21 个测试执行；AI-B `FlightRecordArchiveTests` 新增 1 项导出目录拒绝测试，共 12 项。主控修正了 ATIS 内容哈希的字段分隔符/空值碰撞，并收紧导出目标目录限制。
- 合并后本地 Core **1022/1022**、Host.Core **47/47**、Python **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。Windows 核心回归过滤器已加入 `AtisInformationManagerTests` 与 `FlightRecordArchiveTests`。
- 仅离线 Core：不连接 MSFS、Bridge、Host、天气服务、TTS、COM 或云备份；R14.04 播放、R15.08 可选云备份与 Host 集成仍待完成。
- 代码提交 [4b33b3b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/4b33b3bb92de3b024195319cb5a1b2299c99c564) 的 [CircleCI](https://app.circleci.com/workflow/7dcd64e9-f7f4-487d-bf47-dc21286a522f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。R14.02/R14.03 进入 ☑️（开发口径），R15.08 继续 🔄。

## 2026-12-23 · MOD-01 / V01 · Host 离线 AI 候选演示测试

- Core `AtcAiIntentCandidateTests` 新增 4 项管理器路由测试：按航空器键/唯一呼号咨询供应商、候选补全未知意图、歧义呼号不咨询、供应商失败/超时回退及取消传播。
- Host.Core 新增 4 项 `HostAiIntentCandidateTests`：复选框/工作区异步路径、演示供应商只识别固定短语、呼号歧义不调用、候选不覆盖飞行参数或会话状态。
- 本地 Core **1026/1026**、Host.Core **51/51**、Python **11/11**；WPF Host Release 构建 0 警告 0 错误。Core 测试构建保留既有 CS1998 警告。
- Windows 核心回归过滤器已包含 `AtcAiIntentCandidateTests`，Host.Core 在 Windows Acceptance 中运行全量测试。代码提交 [c0ec2f9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c0ec2f9bfe9f46c99493c761d7ee911b55f89de1) 的 [CircleCI](https://app.circleci.com/workflow/9723cf33-c102-457a-9bea-af72a0c0b6b2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。未运行真实 AI/STT/TTS、Windows 桌面、COM 或 MSFS 2024；V01 仍为 🔄。

## 2026-12-23 · R14.01 与 R15.02 主控合并测试

- `SimulatorWeatherInputAdapterTests` 13 项：桥接环境样本字段/单位/来源/采样年龄、机场 METAR QNH/风/能见度/温度/露点/云况、只保留缺失字段、非法值、过期/异地/未来/无来源隔离、QNH 只来自机场观测、本机环境云况隔离、ATIS 快照兼容。
- `FlightRecordCrewEventTests` 5 项：副驾驶/客舱角色和来源、UTC 时间戳与共享序号、缺失角色/来源/观测拒绝、非 UTC 时钟拒绝、JSONL 往返与旧记录加载。
- 合并后本地 Core **1044/1044**、Host.Core **51/51**、Python **11/11**；WPF Host Release 构建 0 警告 0 错误。Core 测试构建保留既有 CS1998 警告。Windows 核心回归过滤器已加入 `SimulatorWeatherInputAdapterTests`、`FlightRecordCrewEventTests`。代码提交 [29f623e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/29f623ed36c103ef099e66647286e92a6c56d4b1) 的 [CircleCI](https://app.circleci.com/workflow/b9f5471c-6e9e-477d-88ba-9da81ace4e45) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 仅离线 Core：不连接 MSFS/COM、天气服务、Host、云端、TTS 或 ATIS 播报；R14.01、R15.02 仍为 🔄。

## 2026-12-23 · MOD-34 / R15.05–R15.07 · 离线着陆分析测试

- 新增 19 项 `LandingAnalysisServiceTests`：正常/多次接地、弹跳与弹跳窗口、复飞与再次着陆、接地前后样本、V/S/姿态/构型/气象/跑道几何缺测、非法值保留、中线偏差符号与数值、规则集异机/异跑道/空证据/非法阈值、必需指标缺测的 `Incomplete`、逐层评分与安全层失败、无规则/无气象/非法请求的不可用或问题报告。
- 本次先发现并修复 V/S 非法值仍保留数值的问题：`LandingAnalysisService` 现在仅在 `ValidateDouble` 通过时写入 V/S，否则保留 null；另补充 2 项规则校验测试并将表格型中线预期按 0.0001° 纬度对应的 11.12 m 修正。
- 合并后本地 Core **1063/1063**、Host.Core **51/51**、Python 报告 **11/11** 通过；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）。
- Windows 核心回归过滤器已加入 `LandingAnalysisServiceTests`。代码提交 [ee0496f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ee0496f8814a69de1eb696ca47d4cce6c89b969d) 的 [CircleCI](https://app.circleci.com/workflow/00f216a7-fe55-423f-80e9-854deaeba015) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。未运行真实航电/回放数据、Windows 桌面人工操作、COM、MSFS 2024、真实天气服务、真实机型/跑道规则或真实着陆验收。

## 2026-12-23 · MOD-13 / R06.02 · Host 手动计划草稿测试

- 新增 6 项 `HostManualRouteWorkspaceTests`：真实目录 270 机场及展示名、未解析草稿的航点/出现序号/via token、整版预览和提交及旧审阅拒绝、非法预览/新草稿保留原稿、无草稿时预览拒绝、缺失目录拒绝建档。
- 本地 Host.Core **57/57**、Core **1063/1063**、Python **11/11** 通过；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告。Windows 桌面人工操作未运行。
- 代码提交 [0298acd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/0298acd92ed1c4bdc68e3c9a45da6d38e75ab9d3) 的 [CircleCI](https://app.circleci.com/workflow/5708470f-3a6e-45b4-8450-536e1d46f98f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 本轮只增加 Host 草稿窗口，不改变 Core 规则；不解析导航数据、不激活飞行计划、不连接 MSFS/COM。R06.02 保持 🔄。

## 2026-12-23 · MOD-29 / R14.05–R14.06 · Host 天气面板测试

- 新增 7 项 `HostWeatherWorkspaceTests`：本机单独不产生机场 QNH、有效机场 METAR 显示 QNH、异地站、过期、部分缺测、无法解析的观测时间、无来源及不推断跑道。
- 本地 Host.Core **64/64**、Core **1063/1063**（本轮未改 Core）、Python 报告 **11/11**；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告。未运行 Windows 桌面人工操作、真实 MSFS 天气读取、COM、TTS 或云。
- 代码提交 [a42ebd9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a42ebd967ee37c23e2df8ee177421d3207c53b68) 的 [CircleCI](https://app.circleci.com/workflow/4ffc5d67-3cb5-4fbc-a55e-1d5d7d505232) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。


## 2026-12-23 · MOD-32 / R15.08 · Host 航班记录归档测试

- 新增 4 项 `HostFlightRecordWorkspaceTests`：默认记录目录、损坏行检索与问题、导出目标不能写入记录目录且目录外可写、按文件年龄执行保留清理。
- 本地 Host.Core **68/68**、Core **1063/1063**（本轮未改 Core）、Python 报告 **11/11**；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告。未运行 Windows 桌面人工操作、真实录制数据、MSFS 或 COM。
- 代码提交 [b13aec9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b13aec968235c88e7338ede71370a65cf1a49be5) 的 [CircleCI](https://app.circleci.com/workflow/92a53acb-8de5-411c-9621-e700982480af) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-23 · MOD-30 R14.04 与 MOD-33 R15.03–R15.04 主控合并测试

- 新增 `AtisPlaybackCoordinatorTests` 11 项：自动、手动和语音请求；同版次去重；自动不重复播放已完成版、手动可重播；新版本替换旧待播；过期和非播报版拒绝；空/非法输入；过期清理；ATIS 低于安全/高优先级角色；不抢占正在播放内容；取消/完成/失败。
- 新增 `FlightPlaybackTests` 10 项：暂停/继续；定位过去与末尾后重建不保留旧帧；变速和范围校验；重复时间戳按序号顺序；快照的航迹/文字/日志同步；序列缺口断点且不填充；空记录；非法输入；只读无副作用；从末尾重新播放。
- 两组合计 21/21 通过；合并后本地 Core **1084/1084**、Host.Core **68/68**、Python **11/11**；WPF Host Release 构建 0 警告/0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）。
- Windows 核心回归过滤器已加入 `AtisPlaybackCoordinatorTests`、`FlightPlaybackTests`。提交 [9d4f766](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9d4f766e3e9a649ed78a0ecea0d835a6deefa4e5) 的 [CircleCI](https://app.circleci.com/workflow/3db42aa2-cf3e-4a29-a6e1-cb3d0f90cf61) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归（含 `AtisPlaybackCoordinatorTests`、`FlightPlaybackTests`）。 未运行真实音频、语音、Windows 桌面人工、COM 或 MSFS 2024。

## 2026-12-23 · MOD-33 R15.03–R15.04 Host 回放窗口

- 新增 5 项 `HostReplayWorkspaceTests`：按航班分组且新航班在前；载入后通过播放、4 倍速推进、定位到结尾验证事件数/地速/航迹同步且原 JSONL 字节不变；缺失航班返回未找到并清空旧播放器；损坏行报告且保留有效事件；未载入/空 ID/非法倍速/非 UTC 定位的错误处理。
- 本地 Host.Core **73/73**、Core **1084/1084**（未改 Core）、Python **11/11**；WPF Host Release 构建 0 警告/0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）。
- 未运行 Windows 桌面人工操作、真实录制数据、COM 或 MSFS 2024；代码提交 [c502327](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c5023279350de3b01e788e7ce7c18ba650f421da) 的 [CircleCI](https://app.circleci.com/workflow/a2f16d0d-63d4-444e-9e83-266e80594393) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。


## 2026-12-23 · MOD-38 / R04.10 · Host 外部真实航班车道测试

- 新增 10 项 `HostExternalFlightWorkspaceTests`：默认未接入空态、独立外部稳定键与模拟器键分离、来源/位置/范围校验、缺失位置拒绝、无效和重复目标计数、过期与边界观测龄、不完整快照、provider 成功/失败和空 provider 清理。
- 本地 Core **1084/1084**、Host.Core **83/83**、Python **11/11**；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告。未运行 Windows 桌面人工操作、真实外部航班服务或 COM/MSFS。
- R04.10 接口预留进入 ☑️；R16.04、MOD-38 仍为 🔄，因为真实来源未接入。代码提交 [62947d0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/62947d0386f49e2a8df2fef2e345c3a9ba5a8135) 的 [CircleCI](https://app.circleci.com/workflow/5bdc2131-a8d4-40a5-b5dc-dba8fe496320) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行全部 Host.Core 测试并执行 Core 定向回归。

## 2026-12-23 · MOD-01 R01.01/R01.03 · 英文闭包与参数识别测试

- 新增 `AtcLanguageClosureTests` 11 项：英文确定性通话/复诵/纠错、阶段与交接状态、英文席位引导、候选拒绝文本及切换语言不改写历史等覆盖。
- 新增 `AtcParameterRecognitionCompletionTests` 7 项：英文/中文逐位与分组呼号、英文数字参数、km/h→节换算、速度单位、冲突意图进入不可信字段和报告参数等覆盖。
- 新增 `HostRecognizedFieldsTests` 2 项：主窗口最后识别字段摘要显示呼号/航司/意图等；冲突字段不被静默采用。
- 本地 Core **1102/1102**、Host.Core **85/85**、Python **11/11** 通过；WPF Host Release 构建 0 警告 0 错误（Core 测试构建保留既有 CS1998 警告）。代码提交 [460afb0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/460afb04467fd6bd211bd3b00e12749163276824) 的 [CircleCI](https://app.circleci.com/workflow/9d5aa272-b9ce-457a-8c6f-fa8bcce9c13d) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行全部 Host.Core 测试并执行 Core 定向回归（含两个新测试类）。
- 未运行真实 STT/TTS、语音、Windows 桌面人工操作、COM 或 MSFS 2024。

## 2026-12-23 · MOD-01 R01.04 · Host phase controls

- 新增 `AtcSessionManagerFlightPhaseTests` 5 项：只更新指定会话、过期期望阶段拒绝、非法阶段转换拒绝、缺失航空器不改状态、缺失航空器英文诊断。
- `HostSessionWorkspaceTests` 增加 2 项阶段测试：只更新目标摘要、过期操作拒绝；缺失航空器返回 `AircraftNotFound`。共 7 项新增覆盖。
- 本地 Core **1107/1107**、Host.Core **87/87**、Python **11/11** 通过；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）。Windows 核心回归过滤器已加入 `AtcSessionManagerFlightPhaseTests`。代码提交 [51fde25](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/51fde25aa2b492863a1c0cd89f0e7d6e4cbfb948) 的 [CircleCI](https://app.circleci.com/workflow/43c459c7-9cf6-419e-be59-c34f690fcc42) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。未运行真实语音、Windows 桌面人工操作、COM 或 MSFS 2024。

<a id="r0104-multisession-acceptance-tests"></a>
## 2026-12-23 · R01.04 多会话隔离验收测试

- 新增 `AtcMultiSessionIsolationAcceptanceTests` 10 项与 `HostMultiSessionIsolationTests` 7 项；覆盖同呼号独立键与歧义拒送、跨会话事件去重/冲突与重注册、阶段/复诵/交接/语言/许可审核隔离、并发和 AI 异步候选、会话移除，以及 Host 记录归属与识别字段展示。
- 定向：Core 10/10、Host 7/7。合并后本地：Core 1117/1117、Host.Core 94/94、Python 11/11；WPF Host Release 0 警告 0 错误。代码提交 [cf5ff4d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cf5ff4d27bf4563441415319f8be764b6dd473f2) 的 [CircleCI](https://app.circleci.com/workflow/cd15a152-0bf2-4af6-9df0-eae9438e497c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。未运行真实语音、Windows 桌面人工操作、COM 或 MSFS 2024。
- 测试运行仍需保持无真实 MSFS、COM、TTS 或 Windows 桌面人工验证；测试通过不等于实机验收。

## 2026-12-23 · R01.04 durable event-ID dedupe

- `AtcProcessedEventPersistenceTests`（5 项）：哈希写入且无正文、跨管理器冲突、同会话 ID 重启重复、损坏存储降级为内存、非法记录拒绝。`HostSessionWorkspaceTests` 增加 1 项重启后工作区去重测试。
- 本地 Core **1122/1122**、Host.Core **95/95**、Python **11/11** 通过；WPF Host Release 构建 0 警告 0 错误（Core 测试构建保留既有 CS1998 警告）。
- Windows 核心回归过滤加入 `AtcProcessedEventPersistenceTests`。代码提交 [2bf37e2](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/2bf37e2799f792fa64f8b0809cf8a73d0ceef18f) 的 [CircleCI](https://app.circleci.com/workflow/cfe3c652-6568-4262-bb7f-752ef80db0e9) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-23 · R01.09 通话历史日期筛选与保留清理

- 新增 `CallHistoryRetentionTests` 10 项：年龄/会话数/总大小规则、边界、活动会话保护、损坏/未知/链接/非法文件不删、删除失败不伪报、预览不删除、非法规则/活动 ID/非 UTC 时间拒绝。
- 新增 `HostHistoryTimeFilterTests` 6 项：本地日期到 UTC 的边界、结束日期包含全天、非法日期拒绝、无日期筛选保持原查询。
- Host.Core 新增保留清理/活动会话测试；`HistoryWindow` 日期筛选和保留清理页为 WPF 编译覆盖，未在 Windows 桌面人工操作。
- 合并后本地：Core **1132/1132**、Host.Core **103/103**、Python **11/11**；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告。
- Windows 核心回归过滤器包含 `CallHistoryRetentionTests`。代码提交 [f9e5e30](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f9e5e30b55fb40ea42b71a51a99ea8b8c7b6ab42) 的 [CircleCI](https://app.circleci.com/workflow/2ff311d3-cdbc-4e85-9a93-e30c65e28f47) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。 未运行真实音频、COM 或 MSFS 2024。

## 2026-12-24 · MOD-12/14/15 审查整改第一批

- R06.01/R06.03：新增 SimBrief 官方 latest OFP HTTPS 读取适配器，显式用户操作和同意、无密码、固定端点、取消/超时、禁 DTD、有限响应大小；WPF 主窗口按选定会话打开预览。原文航路 token 不充作已解析导航点；非法 AIRAC 明示未知；异步结果会话代次变化时拒绝。仅预览、不激活、不写电台。公开接口并非账号所有权认证；真实账号网络待验证。
- R06.05–07：三来源独立周期、逐出现位置导航身份与航段证据；新旧周期可兼容，名称列表不能冒充证据，替代歧义/身份冲突/航段缺失整条原计划保留，非连续重复保留。实际导航适配器、可信映射及区调接线仍待开发。
- R07.01–06：未知及缺档机模保留基础 ATC，免费第三方分类，通用接口能力和受保护专用能力隔离；真实机型探测和实际功能控制仍待开发/实机。
- 新增/改写离线回归及 Host 会话预览入口；TeamCity 尚待本提交验证，未执行实机；11 项仍为 🔄，不改变既有开发统计与电脑验证清单。

## 2026-12-24 · MOD-12 / R06.01、R06.03 飞行计划接入第二批

- Host SimBrief 网络/离线预览统一经 ReviewPreview：绑定当前航空器键、会话 ID，复用航司目录呼号标准化，呼号不一致拒绝导入预览，不覆盖原会话。读取既有机场目录及 MSFS 映射账本，复用两个验证器；仅唯一已审核设施 ICAO 可转换为项目机场 ID。WPF SimBrief 窗口显示起降及备降匹配结果。未匹配保留预览，不能激活；账本身份匹配不等于当前地景可用。
- 新增跨呼号与未审核/异常账本回归，尚待对应 TeamCity 构建结果。现有映射 0/270，真实航路解析、AIRAC 适配、自动区调责任、机模探测及实机仍未完成；11 个追踪项继续 🔄，统计不变。未新增清单编号。

## 2026-12-24 · CI 平台统一

- lin 确认 TeamCity 为唯一正式自动构建与验收平台。CircleCI 工作流在仓库配置中禁用（`when: false`），保留历史测试定义及共享 SDK 构建脚本，不删除测试、不降低 TeamCity 验收标准。历史 CircleCI 结果仅作历史记录。
- CircleCI 服务端项目连接未解除，可能仍产生空流水线或旧任务通知；已启动的任务不受本提交影响。TeamCity 最新提交验收结果需独立核实，不提前标记通过。

## 2026-12-24 · MOD-12 / R06.03 航路语法解析

- `SimBriefPlanParserTests` 新增 7 项：结构化航点/航路/限制/程序、程序边界不伪造直飞段、无航段限制报告、坐标与 Mach 限制、未知 token 保留、显式语法错误、未识别航路使计划进入 ParsedWithWarnings 且保留原文。
- `HostFlightPlanTests` 新增 1 项：经 Host 预览返回航路语法摘要，明确“导航身份未验证/计划未激活”，会话 ID 与阶段保持不变。
- 本地结果：Core **1358/1358**、Host.Core **161/161**、Python **11/11**、WPF Host Release 0 警告 0 错误。Core 测试构建保留既有 CS1998 警告。首次全量 Core 运行出现既有 `LiveAirportBridgeHostTests.MissingOpenAcknowledgementExpiresWithoutAReadOrExternalCancellation` 超时；立即重跑全量通过，本改动不涉及 Bridge，仍需 TeamCity 复核稳定性。
- 未运行真实 SimBrief 网络、可信导航数据、真实 COM/MSFS、Windows 桌面人工操作；离线语法通过不代表导航或实机验收。提交 `6a9cfb5` 已推送；GitHub 状态为 success：TeamCity 主构建 #51、Job 1 #52 均成功。

## 2026-12-24 · MOD-12 / R06.03 SimBrief OFP 导航日志解析（离线子范围）

- 新增 `SimBriefNavlogParserTests` 4 项：缺失导航日志报告、原始点解析与缺失标识/坐标报告、非法坐标保留空值并报告、Provider 附加导航日志并在缺失时降级为 `ParsedWithWarnings`。
- 本地验证：Core **1362/1362**、Host.Core **161/161**、Python **11/11**、WPF Host Release **0 警告 0 错误**；Core 测试构建仅保留既有 `OperationalClearanceGateTests.cs` CS1998 警告。本次离线样本不含真实 SimBrief 网络、真实导航数据、真实 COM、Windows 桌面人工操作或 MSFS 2024；未据此改变电脑验证清单。
- 提交 `3217544` 已推送；GitHub 状态为 success：TeamCity 主构建 #55、Job 1 #56 均成功。

## 2026-12-24 · MOD-14 / R06.05–07 AIRAC 待确认替代结构化

- `AiracCompatibilityEvaluatorTests` 新增 1 项：多候选时返回原航点、证据目标和去重候选，确认正确目标后状态转为兼容且待确认清空；既有错误确认仍拒绝。
- 本地 Core **1363/1363**、Host.Core **161/161**、Python **11/11**、WPF Host Release **0 警告 0 错误**；Core 构建仅保留既有 CS1998 警告。未接真实导航数据或实机；TeamCity 主构建 #59 与 Job 1 #60 均成功。

- 提交 `956a41f`（`[windows-test] MOD-14 R06.06 expose structured AIRAC pending confirmations`）已推送；GitHub 状态为 success：TeamCity 主构建 #59、Job 1 #60 均成功。

## 2026-12-24 · MOD-14 / R06.07 候选证据必须包含已核验目标

- 新增 1 项 Core 测试 `CandidateEvidenceMustContainResolvedTarget`：非空候选列表不含已核验目标时拒绝并保留原航路，确认目标也不能绕过。本地 Core **1364/1364**、Host.Core **161/161**、WPF Host Release **0 警告 0 错误**；未接真实导航数据或实机，TeamCity 结果 success（主构建 #63 / Job 1 #64 均成功）。

- 提交 `68dc497`（`[windows-test] MOD-14 R06.07 reject candidates that omit resolved target`）已推送；GitHub 状态为 success：TeamCity 主构建 #63、Job 1 #64 均成功。


## 2026-12-24 · MOD-14 / R06.05–07 OFP 兼容预览绑定（离线子范围）

- HostFlightPlanCoordinator.CheckPreviewAirac 新增会话、OFP 航路语法、导航日志顺序及 SimBrief 周期一致性校验，再复用 AiracCompatibilityEvaluator；保留既有 CheckAirac 接口。结果仅预览，不激活、不写 COM。新增 Host 拒绝路径回归测试。
- 本次未运行本地测试，TeamCity 待核实；真实导航适配器、可信证据来源、界面调用及同会话预览版本管理仍待完成。R06.05–07 保持开发中，不改变统计。

## 2026-12-24 · MOD-14 / R06.05–07 同会话预览版本回归

- 新增/更新 Host.Core 回归：`NewPreviewInvalidatesOlderPreviewInSameSession`、`ManuallyConstructedPreviewWithoutVersionIsRejected`、`RejectedPreviewDoesNotInvalidateCurrentPreviewVersion`，并更新 `AiracPreviewRejectsDifferentSessionAndMissingNavlog`。覆盖旧版本阻断、手工伪造版本拒绝、失败读取不覆盖当前预览、跨会话拒绝与原导航日志拦截。
- 本地结果：Core **1364/1364**、Host.Core **165/165**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 未执行真实 SimBrief 网络、真实导航数据、真实 COM、Windows 桌面人工操作或 MSFS 2024；不改变电脑验证 0/19。R06.05–R06.07 保持 🔄，统计不变。
- 补记：提交 `922f058` 的 TeamCity 主构建 #69、Job 1 #70 均 success；本次提交 `f55b51f` 的 TeamCity 主构建 #73、Job 1 #74 均 success；日志页面仍需 TeamCity 登录。

## 2026-12-24 · MOD-12 / R06.01 SimBrief 用户名可选保存回归

- 新增 8 项 `HostSimBriefSettingsWorkspaceTests`：缺失文件、保存后重载、文件不含密码/授权/同意字段、拒绝空值/控制字符/超长用户名、清除、损坏 JSON、版本不支持、存储用户名无效。
- 本地结果：Core **1364/1364**、Host.Core **173/173**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 未执行真实 SimBrief 网络、真实账号授权、Windows 人工点击或 MSFS 2024；电脑验证仍为 0/19。R06.01 保持 🔄。提交 `b71a0df` 的 TeamCity 主构建 #77 / Job 1 #78 均 success。

## 2026-12-24 · MOD-15 / R07.01–06 机模标题读取与兼容声明入口回归

- 新增 5 项 `BridgeAircraftIdentityReaderTests`（Core）：当前遥测合法标题、缺失/非法 JSON、控制字符与超长标题、过期/未来时间戳、缺失遥测。测试只验证标题读取与拒绝，不验证机模分类或任何接口能力。
- 本地结果：Core **1369/1369**、Host.Core **173/173**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。全量 Core 曾两次出现既有 Bridge 时序测试间歇失败，两个失败单测均可单独通过；最终全量 1369/1369 通过。
- 未执行真实 SimBrief/导航数据、真实机模探测、真实 COM/受保护接口、Windows 桌面人工点击或 MSFS 2024；电脑验证仍为 0/19。R07.01–R07.06 保持 🔄。提交 `210e67e` 已推送；GitHub 状态为 success：TeamCity 主构建 #81、Job 1 #82 均成功（日志页面仍需 TeamCity 登录）。


## 2026-12-24 · MOD-15 / R07.05–06 机模身份变化清理声明回归

- 新增/更新 `BridgeAircraftIdentityReaderTests` 共 6 项：当前遥测标题与进程/代次、同一标题在 Bridge 新连接代次下具有不同 `SourceKey`，以及既有缺失/非法 JSON、控制字符/超长、过期/未来、缺失遥测用例。只验证身份读取、来源键与拒绝，不验证真实机模分类或任何接口能力。
- 定向执行 `BridgeAircraftIdentityReaderTests`：**6/6** 通过；Core Release 构建 0 警告 0 错误，WPF Host Release 构建 0 警告 0 错误（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。完整套件与 Windows/WPF 运行由 CI 覆盖，本次未执行真实 Windows 桌面点击。
- 未执行真实机模探测、受保护接口、真实 COM、真实 SimBrief/导航数据或 MSFS 2024；电脑验证仍 0/19。R07.01–R07.06 保持 🔄，统计不变。
- 代码提交 `e679870` 已推送；GitHub 状态为 success：TeamCity 主构建 #85、Job 1 #86 均成功（日志页面仍需 TeamCity 登录）。

## 2026-12-24 · MOD-12 / R06.01 本机 OFP XML 离线导入回归

- 新增 `OfflineOfpXmlFileParsesNavlogOnlyWithConsent`、`OfflineOfpFileRejectsMissingAndInvalidXml`（Host.Core）：验证需显式确认、缺少/非法 XML 被拒绝、合法 OFP 只进入预览并保留导航日志。未验证网络、账号归属或实机。
- 本地 Host.Core **175/175**、WPF Host Release **0 警告 0 错误**；真实 SimBrief 网络、Windows 桌面点击与 MSFS 2024 未执行。R06.01 保持 🔄，统计不变。
- 代码提交 `f4ba2f4` 已推送；GitHub 状态为 success：TeamCity 主构建 #89、Job 1 #90 均成功（日志页面仍需 TeamCity 登录）。

## 2026-12-24 · MOD-14 / R06.05–07 AIRAC 替代人工复核回归

- 新增 4 项 `HostAiracReviewWorkspaceTests`：`PendingSubstituteRequiresExplicitConfirmationAndResetClearsIt`、`StalePreviewReviewClearsEvidenceBaselineAndBlocksConfirmations`、`EvidenceFileLoadsStrictJsonAndRejectsUnknownMembers`、`EvidenceFileRejectsOversizedFiles`。
- 本地 Host.Core **179/179**、WPF Host Release **0 警告 0 错误**；未执行真实 FMS/MSFS 导航适配、真实证据来源核验、Windows 桌面点击或 MSFS 2024。R06.05–R06.07 保持 🔄，统计不变。
- 代码提交 `e5947e7` 已推送；GitHub 状态为 success：TeamCity 主构建 #91、Job 1 #92 均成功（日志页面仍需 TeamCity 登录）。

## 2026-12-24 · MOD-15 机模能力声明档案回归

- 新增 `HostAircraftProfileWorkspaceTests` 5 项：保存后重载且不写入付费/修改版标志、无效/超限/未知成员记录按条忽略、拒绝无效输入与超过 100 条上限、删除后重载为空、严格 JSON 拒绝未知成员。所有测试只验证本地档案与拒绝路径，不验证真实机模分类或接口能力。
- 本地更新：Host.Core **184/184**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）；提交 `22ea6b8` 的 TeamCity 状态为 failure（#95/#96，日志当前 401），需复核，未计为通过。

## 2026-12-24 · MOD-12 SimBrief 本地授权管理回归

- 更新 `SimBriefLatestPlanProviderTests` 4 项，新增 `HostSimBriefAuthorizationWorkspaceTests` 4 项：无同意/无授权/过期/撤销/引用不匹配时不发请求；授权绑定用户名；授予/撤销/持久化与状态；拒绝过长或不支持字段；授权文件不含用户名/密码/令牌。未验证真实 SimBrief 网络、账号所有权或实机。
- 本地更新：Core **1372/1372**、Host.Core **188/188**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `5572dd8` 的 TeamCity 主构建 #97、Job 1 #98 状态为 **success**（通过本机已认证 `gh` 查询；日志页面仍需 TeamCity 登录）。

## 2026-12-24 · MOD-12 / R06.01 plan activation context tests (offline)

- `FlightPlanActivationTests` (Core): confirmed plan binds to the session without changing active station; changing callsign clears the active plan, while re-sending the same callsign retains it.
- `HostFlightPlanTests` (Host.Core): preview activation requires a current accepted preview and explicit pilot confirmation; owner-session binding is enforced; mismatched preview version is rejected; an AIRAC-rejected current preview blocks activation even if the earlier check was accepted; activation leaves phase/station unchanged; second activation with stale version is rejected.
- Results: Core **1374/1374**, Host.Core **190/190**, Python **11/11**, WPF Host Release **0 warnings, 0 errors** (test project keeps the existing CS1998 warning). Code commit `6789668`; GitHub/TeamCity status success: master #101, Job 1 #102. These tests do not prove navigation identity, real SimBrief/FMS behavior, radio tuning or simulator acceptance.

## 2026-12-24 · MOD-14 SID/STAR 同名内容冲突回归

- `AiracCompatibilityEvaluatorTests` 新增 3 项：三源同名同内容程序通过、证据缺失/非法被拒、同名不同航段序列被拒合并保留原计划。
- `HostAiracReviewWorkspaceTests` 新增 2 项：Host 从预览绑定 `Sid`/`Star` 而非证据自报名称；程序冲突阻断兼容结果。
- 本地结果：Core **1377/1377**、Host.Core **192/192**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `47d1be2`；TeamCity #105/#106 当前 pending。以上测试只证明离线合同/复核逻辑，不代表真实 FMS/MSFS 导航内容已验证。

## 2026-12-24 · MOD-12 plan source disclosure regression

- `SourceDisclosureSeparatesOfflineAndNetworkFetch` checks operator/unknown/network/AI disclosure text; synthetic sample test now asserts source and AI participation defaults.
- Local result: Core **1378/1378**, Host.Core **192/192**, WPF Host Release **0 warnings 0 errors** (test project retains existing CS1998 warning). Commit `b6c51e7`; TeamCity #107/#108 pending. This is offline contract evidence only; real SimBrief network and simulator UI acceptance are not covered.


## 2026-12-25 · MOD-16 R08.01/R08.08/R08.02 离线测试

- `DoubaoSttSettingsStoreTests`（7 项）：两种认证模式的合法设置、官方端点白名单、环境变量字段拒绝原始密钥、保存/加载不产生密钥字段、缺失/损坏/超大/非法文件的安全拒绝、脱敏器处理已知密钥/认证头/查询参数并保留普通文本。
- `HostDoubaoSttSettingsWorkspaceTests`（3 项）：默认路径、保存/加载与凭据存在性检查不回显密钥、混合认证模式只报告两个不同变量。
- `SpeechTranscriptTurnGateTests`（7 项）：航空数字规范化并保留原文、残留中文数字与空文本需复核、部分字幕不冒充最终、取消后拒绝迟到结果、断开/新轮次拒绝旧代次、低置信度需人工复核、非法置信度/轮次不匹配被拒。
- 本地结果：Core **1392/1392**、Host.Core **195/195**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `2c4925f`、`a862ea3`、`0d66cb8`；TeamCity CI 仍 pending。未验证真实豆包服务、真实音频输入、Windows 麦克风权限或 MSFS 内语音交互。


## 2026-12-25 · MOD-17 R08.03 豆包 TTS 安全配置离线测试

- `DoubaoTtsSettingsStoreTests`（7 项）：认证模式校验、官方 TTS 端点白名单、拒绝原始密钥作为环境变量、保存/加载不含密钥、损坏/超大/未知字段文件安全拒绝、脱敏器行为。
- `HostDoubaoTtsSettingsWorkspaceTests`（3 项）：默认路径、保存/加载与凭据存在性不回显密钥、混合认证模式变量校验。
- 本地结果：Core **1399/1399**、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `c4cafa1`；TeamCity CI 仍 pending。未验证真实豆包 TTS、账号权限、音色授权、额度或实机音频播放。


## 2026-12-25 · MOD-17 R08.04 授权音色 ID 允许清单回归

- `AuthorizedVoiceTypesAreValidatedAndPersisted`：合法音色 ID 保存/加载一致；包含空格的非法 ID 被校验拒绝。
- 本地结果：Core **1400/1400**、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `3d092e3`；CI 仍 pending。未验证云端音色授权或试听。


## 2026-12-25 · MOD-17 R08.05-R08.07 音色分配与状态回归

- `SeatAssignmentsRequireAllowedVoicesAndUniqueKeys`：角色/席位分配保存加载、未知音色/重复键/非管制角色绑定席位均被拒绝。
- `StatusNeverClaimsCloudAvailabilityFromLocalConfiguration`：本地有效配置下模型/音色仍为“未验证”、额度为“未知”；无效配置不通过本地校验且不虚构额度。
- 本地：Core **1402/1402**、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `b6331ff`、`b4ead9a`；CI 仍 pending。未验证真实 TTS、试听、云端音色授权或额度。

## 2026-12-25 · MOD-18 Host 复诵控制台与 PTT 设置回归

- `HostReadbackWorkspaceTests`（10 项）：自动/点击/PTT 模式、重复触发阻断、错误触发器、自动模式分发、错误复诵生成中文纠错并保留待复诵、正确复诵清除待复诵、播报开始/完成/失败/取消与过期 ID 拒绝、缺失会话显式失败。
- `HostReadbackTriggerSettingsStoreTests`（6 项）：默认自动/F8、保存加载往返、损坏/未知版本文件安全回退、非法命令式 PTT 键和不合法模式被拒绝。
- 本地：Core **1402/1402**、Host.Core **214/214**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `f95f545`；CI 仍 pending。未验证真实音频、全局键盘/摇杆 PTT、Windows 窗口交互或 MSFS 内行为。


## 2026-12-25 · MOD-19 / V19 复诵与转频独立配置回归

- `HandoffTransferModeTests`（12 个测试方法、19 个数据行）：自动模式确认放行、人工模式待授权后点击授权、错误/重复/无待交接触发拒绝、模式切换重置授权、待交接期间禁止切换、取消和阶段变化清理、六种复诵/转频组合、三种人工触发入口。
- `HostReadbackTriggerSettingsStoreTests` 增加 schema v2 往返、v1 迁移、非法模式和保存拒绝；`HostReadbackWorkspaceTests` 增加转频模式/授权入口；WPF 窗口构建通过。
- 本地：Core **1421/1421**、Host.Core **219/219**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `833a878`；TeamCity CI 待核实，不代表真实 COM 转频或实机通过。


## 2026-12-25 · 自动构建平台迁移到 GitHub Actions（已实测）

- 迁移提交 `2e75c3d`（`[skip ci]`）因 TeamCity 免费额度超限、AppVeyor 账号不可用而新增 GitHub Actions 工作流并移除 AppVeyor 配置。
- 首次运行 #51669480035：Linux success，Windows failure；Windows 在官方 SDK 构建脚本的 `Get-FileHash` 处失败。修复提交 `90f9903` 使用 .NET SHA-256。
- 复跑 #51670233358（`90f9903`）：Linux success、Windows success；Windows 日志包含 `OFFICIAL_SDK_NATIVE_BUILD=PASS`、`LIVE_MSFS_VALIDATION=NOT_RUN`，并打包 Bridge 监控程序 ZIP。
- 这仅说明自动构建/离线验收平台恢复；电脑验证仍 0/19、完整产品验收 0/44。TeamCity 暂停新触发，CircleCI 历史配置保留。



## 2026-12-25 · MOD-21 R09.01/R09.03/R09.05 离线检查单回归

- `CopilotChecklistTests`（9 项）：4 类机型 × 10 阶段共 160 个唯一检查项与进近/着陆构型标记；读取不确认且手动确认推进；可跳过读取直接手动确认；全部确认后阶段完成；前进阶段保留早前确认、回退阶段重置后续确认；复飞重置进近/着陆并回到进近；着陆构型提醒仅在全部相关项确认后消失；换机型类别清空确认；非法阶段/类别被拒且状态不变。
- 仅验证离线状态机与原创模板；不证明真实机模、自动播报、音频输出、Windows 界面或模拟器行为。本地：Core **1430/1430**、Host.Core **219/219**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `ca17d19`；GitHub Actions 运行 [#51671274498](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51671274498) 已成功。



## 2026-12-25 · MOD-22 起飞性能播报离线回归

- `TakeoffPerformanceCalloutTests`（6 项）：速度单位换算与 40–250 节/顺序/确认校验；V1→VR→Rotate→V2→Gear→Flaps 顺序与重复/抖动去重；缺 V 值跳过但状态播报仍工作；未开始或中止后不播报；正上升率阈值及起落架/襟翼去重（英文文本）；非法性能数据不能创建引擎。
- `HostTakeoffPerformanceWorkspaceTests`（5 项）：非法数据不应用且不能开始尝试；有效数据仅在显式开始尝试后生成事件；中止后清状态但可重试，必须重新开始；结束本次航班清除性能与事件并要求重新输入；缺 V 值提示中文并跳过相应播报。
- 本地：Core **1436/1436**、Host.Core **228/228**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `99f93b6`；GitHub Actions 运行 [#51674376780](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51674376780) 已成功（Linux acceptance、Windows acceptance 均 success）。仅验证离线逻辑、数据校验和 WPF 编译；不证明 MSFS/COM 遥测、真实音频、已验证机型性能数据或 Windows 人工交互。

## 2026-12-25 · MOD-21 Host 检查单窗口回归

- `HostCopilotChecklistWorkspaceTests`（4 项）：读取只改变当前项为已读取且不自动确认；人工确认推进当前项；换机型类别清除确认并回到航前；进近/着陆未确认项产生提醒、全部确认后提醒消失、复飞回到进近并重置进近/着陆；非法阶段被拒且状态不变。
- 本地 Host.Core **223/223**、Core **1430/1430**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `e08d5b4`；GitHub Actions 运行 [#51672817089](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51672817089) 已成功（Linux acceptance、Windows acceptance 均 success）。WPF 窗口为构建验证，不等同于人工桌面点击或实机验证。

## 2026-12-25 · MOD-23 机长广播离线回归

- `CaptainAnnouncementServiceTests`（10 项）：阶段自动播报中英双语且不重复；场景同事件不重复；自动关闭后仍保留手动去重；人工当前阶段在自动已入队时被抑制；复飞后同一阶段可再次播报；需要核实输入的延误/颠簸/备降；无效场景输入、过期/失效场景拒绝重播；暂停/恢复/停止/重播只操作 Captain 活动播报；英文单语请求。
- `HostCaptainAnnouncementWorkspaceTests`（4 项）：初始会话及已接受阶段转换自动入队；被拒绝的阶段转换不入队；自动关闭仍允许手动但不重复；多飞机手动状态与自动播报状态隔离。
- 本地：Core **1446/1446**、Host.Core **232/232**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `f59abbe`；GitHub Actions 运行 [#51677589674](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51677589674) 已成功（Linux acceptance、Windows acceptance 均 success）。仅验证离线队列状态、文本、输入校验和 WPF 编译；不证明真实 TTS/音色、音频输出、全局优先级中断、Windows 人工交互或 MSFS 实机。

## 2026-12-25 · MOD-24 客舱广播离线回归

- `CabinAnnouncementServiceTests`（7 项）：双语 4 片段顺序与单活动请求；阶段映射去重并跳过未知阶段；关闭自动后仍可手动；忙碌/非法输入不额外入队；中断后从未完成片段恢复；暂停/恢复/停止/重播操作同一序列；英文单语 2 片段并支持手动中断。
- `HostCabinAnnouncementWorkspaceTests`（6 项）：初始会话入队并按已接受阶段转换；被拒绝转换不入队；自动关闭后仍允许手动且按阶段去重；多飞机手动状态隔离；开始/完成只推进指定飞机；中断后恢复不重播已完成片段。
- 本地：Core **1453/1453**、Host.Core **238/238**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `80ae63a`；GitHub Actions 运行 [#51683164060](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51683164060) 已成功（Linux acceptance、Windows acceptance 均 success）。仅验证离线队列、文本/片段状态和 WPF 编译；不证明真实 TTS/音色、音频输出、Windows 人工交互或 MSFS 2024 实机。

## 2026-12-25 · MOD-25 送餐广播离线回归

- `MealServiceSessionTests`（8 项）：巡航自动开始与手动状态共享；餐饮/饮料/特殊餐入队且不合成音频；暂停阻止内容并可手动恢复；颠簸/安全暂停阻止手动恢复，清除后恢复；结束终止与下一航班重置；无效输入不入队不改状态；关闭自动仍可手动并跟踪阶段；安全暂停使用安全优先级并替换未播内容。
- `HostMealServiceWorkspaceTests`（7 项）：已接受巡航阶段自动开始并与手动共享状态；关闭自动不自动入队但允许手动；被拒绝阶段转换不自动开始；多飞机服务隔离；安全暂停清除前拒绝手动恢复；结束后重置允许下一航班且晚到自动不重启；队列模拟使用乘务员角色和共享音频管理器。
- 本地：Core **1461/1461**、Host.Core **245/245**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `8288cf5`；GitHub Actions 运行 [#51685348274](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51685348274) 已成功（Linux acceptance、Windows acceptance 均 success）。仅验证离线状态机、队列文本和 WPF 编译；不证明真实音频、真实颠簸/安全数据源、Windows 人工交互或 MSFS 2024 实机。

## 2026-12-25 · MOD-26 目的地介绍离线回归

- `DestinationIntroductionServiceTests`（8 项）：Descent 窗口仅入队一次且首个开始信号记为已播；目的地变化取消旧待播并加入新目的地；进入 Approach 撤销待播/活动播报；复飞不重置已播；目的地未知或缺文案跳过；英文选择使用乘务长角色与英文文本；无效阶段/语言拒绝；旧请求被取消后其开始信号不能误记为新目的地已播。
- `HostDestinationIntroductionWorkspaceTests`（4 项）：飞行计划激活于 Descent 时入队、Approach 撤销余量；同一飞机 key 的新会话按新航班重新开始；多飞机会话互不共享；阶段/飞行计划订阅自动同步。离线测试以队列开始信号模拟“首个音频帧”，不代表真实音频输出。
- 本地：Core **1469/1469**、Host.Core **248/248**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `bf4b0d8`；GitHub Actions 运行 [#51689298241](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51689298241) 已成功（Linux acceptance、Windows acceptance 均 success）。不证明真实 TTS/音频、真实“首个音频帧”、Windows 人工交互或 MSFS 2024 实机。

## 2026-12-25 · MOD-27 分角色音频设置集成回归

- `GlobalAudioRoleSettingsIntegrationTests`（5 项）：入队时角色中/英语音、音量、语速、风格与默认通道固化到请求；中英文分别解析对应语言音色；显式请求通道覆盖角色通道且不丢失合成配置；入队后修改设置不影响已入队请求；未配置设置的共享管理器不注入合成配置或通道。
- 本地：Core **1474/1474**、Host.Core **248/248**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `0c3434b` 已推送；GitHub Actions 运行 [#51694879843](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51694879843) 已成功（Linux acceptance、Windows acceptance 均 success）。只验证配置传播，不证明真实 TTS 合成、试听、音频输出或 Windows/MSFS 实机。

## 2026-12-25 · MOD-27 R13.07 Host 音频控制台回归

- `GlobalAudioManagerTests.PendingRequests_ReturnsSchedulingOrderWithoutMovingQueue`（1 项）：验证待播快照保持入队顺序且不移动队列。
- `HostAudioPlaybackWorkspaceTests`（3 项）：演示请求入队并按优先级/通道取出；活动播报暂停/恢复与完成/失败状态；取消活动和待播、保留并清理内存历史，且不会输出真实音频。
- 本地：Core **1475/1475**、Host.Core **251/251**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `91e9fe8` 已推送；GitHub Actions 运行 [#51697004713](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51697004713) 已成功（Linux acceptance、Windows acceptance 均 success）。仅验证离线队列、控制台逻辑和 WPF 编译；不证明真实 TTS、音频输出、Windows 人工交互或 MSFS 2024 实机。

## 2026-12-25 · MOD-28 Host 抢占与过期回归

- `HostAudioPlaybackWorkspaceTests` 新增 2 项：Restart 策略被抢占后重新排队并由宿主确认停止、Cancel 策略丢弃、过期请求不启动、非默认通道抢占确认与精确 playbackId 校验。
- 本地 Core **1475/1475**、Host.Core **253/253**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `2be0f97` 已推送；GitHub Actions 运行 [#51698586790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51698586790) 已成功（Linux acceptance、Windows acceptance 均 success）。仅验证离线逻辑队列与 WPF 编译；不证明真实 TTS、PTT、物理停止确认、Windows 人工交互或 MSFS 2024 实机。


## 2026-12-25 · MOD-32 R15.02 Host 机组事件记录回归

- `HostCrewEventRecorderTests`（6 项）：开关保存/加载及缺省值、未知 JSON 字段拒绝、副驾驶/客舱事件强类型与共享序号写入、关闭单一开关只跳过对应类型并可恢复、错误飞行 ID 忽略及停止后不写入、无效飞行身份拒绝与 I/O 失败报告不抛出。
- `HostCabinAnnouncementWorkspaceTests` 新增 2 项：仅被接受的自动/手动广播触发开始事件，重复请求不重复触发；用于驱动客舱事件上报。
- 本地 Core **1475/1475**、Host.Core **261/261**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `1d0848e` 已推送；GitHub Actions 运行 [#51710723285](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51710723285) 已成功（Linux acceptance、Windows acceptance 均 success）。仅验证离线记录逻辑和 WPF 编译；不证明真实机组语音、Windows 人工交互、MSFS 2024 或实机。

## 2026-12-25 · MOD-21 R09.02 自动读项与统一音频队列回归

- `HostCopilotChecklistWorkspaceTests` 新增 4 项：自动读项仅将当前项置为已读取并入队 Copilot 文本、不自动确认；人工确认后自动读下一项并在阶段完成时移除待播提示；关闭自动读项后显式读取仍可入队；切换阶段会替换旧待播提示。
- 本地 Core **1475/1475**、Host.Core **265/265**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 CS1998 警告）。提交 `e366d77`；GitHub Actions 运行 [#51712984118](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51712984118) 已成功（Linux acceptance、Windows acceptance 均 success）。仅验证离线队列/窗口编译，不证明真实 TTS/音频输出、Windows 人工交互或 MSFS 2024 实机。

## 2026-12-25 · MOD-27 R13.01 Host 管制回复共享队列回归

- `HostAudioPlaybackWorkspaceTests` 新增 2 项：已处理管制回复按 `AtcController`/`High`/原语言入共享队列且与客舱角色共用优先级排序；未处理结果、空文本与无效语言被拒绝且不改变待播队列。
- 本地 Core **1475/1475**、Host.Core **267/267**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 CS1998 警告）。提交 `0c9f824` 已推送；GitHub Actions 运行 [#51716937146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51716937146) 已成功（Linux acceptance、Windows acceptance 均 success）。仅验证离线共享队列、Host 入口与 WPF 编译，不证明真实 TTS、音频输出、系统级告警源、Windows 人工交互或 MSFS 2024 实机。

## 2026-12-25 · MOD-28 R13.02/R13.03/R13.08 离线完成审计

- 优先级调度：`GlobalAudioQueueTests.SnapshotAndDequeue_OrderByPriorityThenFifo`（SafetyCritical→High→Normal→Routine，同级 FIFO）。
- 安全中断：`GlobalAudioManagerTests.HigherPriorityPendingRequest_RequiresStopConfirmationBeforePreemption`、`ConfirmStopped_RestartPolicyRequeuesInterruptedRequestForLater`、`PausedPlayback_IsPreemptedOnlyAfterStopConfirmation`、`EqualOrLowerPriorityPendingRequests_DoNotRequestInterruption`（确认停止后方可启动高优先级请求）。
- 通道防重叠：`GlobalAudioManagerTests.Channels_PlayConcurrentlyWithoutOverlapWithinOneChannel`、`ChannelPreemption_IsScopedToTheSameChannel`、`RestartAfterPreemption_KeepsTheOriginalChannel`。
- Host 控制台：`HostAudioPlaybackWorkspaceTests.ConfirmStoppedAppliesInterruptionPolicyAndRequiresExactPlayback`、`ExpiredConsoleRequestIsDiscardedAndNonDefaultChannelPreemptionIsVisible`。
- 本地 Core **1475/1475**、Host.Core **267/267**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `0c9f824`；GitHub Actions 运行 [#51716937146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51716937146) 成功。仅验证离线逻辑队列；物理输出、真实音频停止、PTT 和实机未验。

## 2026-12-25 · MOD-32 R15.01 Host 自动飞行事件记录回归

- `HostCrewEventRecorderTests` 新增 `AutomaticFlightEventsRecordLifecycleAndOnlyObservedValues`：在活动飞行内写入状态（含航向 360→0）、阶段、航线、管制、复诵、席位/频率，校验事件类型、字段、共享序号与结束事件；错误飞行 ID 不被接受；停止后不写入。既有生命周期测试更新为先 `FlightStarted` 后 `FlightEnded` 的序号。
- 本地 Core **1475/1475**、Host.Core **268/268**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `8287b9b` 已推送，GitHub Actions [#51732013814](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51732013814) 两个作业均 success。仅离线逻辑与编译验证；不证明真实 COM、音频、Windows 人工操作或 MSFS 2024 实机。

## 2026-12-25 · MOD-13 R06.02 Host 手动计划航点级编辑回归

- `HostManualRouteWorkspaceTests.WaypointEditsPreviewOnlyAndCommitInOrder`：插入、替换、删除、上移、下移逐次只生成整版差异，按序确认后草稿才改变，航点出现序号随位置更新。
- `InvalidWaypointEditsKeepCommittedDraft`、`WaypointMoveAndRemoveRespectFirstWaypointAirwayRule`、`WaypointEditsRequireDraft`：非法位置/空标签/首航点入向航路、越界移动与无草稿均被拒绝，原草稿保持不变；删除最后航点需经整版审阅确认。
- 本地 Core **1475/1475**、Host.Core **272/272**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `8e71022` 已推送，GitHub Actions [#51737687152](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51737687152)。仅离线逻辑与编译验证；不证明真实导航、Windows 桌面人工操作、MSFS 或 COM。

## 2026-12-25 · MOD-34 R15.05–R15.07 Host 着陆分析回归

- `HostLandingAnalysisWorkspaceTests.AnalyzeFileReportsObservedValuesAndExplicitMissingMetrics`：核对接地垂速（取接地前最后空中样本）、地速、缺测指标（Gear/Flaps/Spoilers/中线偏差）、无规则集与气象不可用。
- `AnalyzeFileUsesSuppliedMatchingRulesAndMarksMissingRule`：匹配规则集下 VS 规则通过、缺测规则令评分 `Incomplete`，规则集编号/状态正确。
- `AnalyzeFileReadsEmptySamplesFromLocalFlightRecord`：`Samples` 为空时从 `HostCrewEventRecorder` 写入的本机航班记录读取 `StatusObserved`，得到呼号、接地与可用指标，未记录的俯仰/构型保持 `NotObserved`。
- `AnalyzeFileRejectsUnreadableUnsafeAndEmptyRequests`、`AnalyzeFileRejectsOversizedRequest`：非法 JSON/空采样/缺失/超限均失败且无报告。
- 本地 Core **1475/1475**、Host.Core **277/277**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `c997cab`，GitHub Actions [#51739517735](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51739517735) 两个作业均 success。仅离线逻辑与编译验证；不证明真实 MSFS/COM、真实天气/机型规则、Windows 人工操作或实机。

## 2026-12-25 · MOD-20 全国航司呼号目录回归

- `Parse_ChineseAirlineCallsignExposesCanonicalAirline` 新增 9 条中文别名/呼号用例（上航、联航、凤凰、顺丰、货航、响箭、京华、北京航空、远望），`Parse_EnglishRadioAirlineCallsignExposesCanonicalAirline` 新增 8 条英文无线电呼号用例（Shanghai Air、Lianhang、China United、Bo Hai、Airchina Freight、Southern Cargo、Air Jinghua、Avic Cargo）。
- `Readout_ProducesChineseAndEnglishDigitPronunciation` 新增 CSH 上航中英文、顺丰中文、China Post 英文、BJN 京华中文、CCO AVIC CARGO 英文用例。
- `AirlineCatalog_SeparatesIcaoAndIataDesignators` 更新为 54 家，校验 ICAO、中文名、中文呼号、英文无线电呼号唯一与字段/来源完整；新增 CA/CZ 的 `FindAllByIataCode` 冲突结果、Shanghai Air/CHINA UNITED/BO HAI/SHUNFENG/浪花别名查询、CNM 不存在、BJN/CCO 存在与 CYZ 的 IATA CF 断言。
- 本地 Core **1498/1498**、Host.Core **277/277**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `f2a96da`，GitHub Actions [#51753147964](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51753147964) 两个作业均 success。仅离线 Core 数据与编译验证；不证明真实语音、发音验收、Windows 人工操作或 MSFS 2024 实机。

## 2026-12-25 · MOD-40 云成本评估与云故障连续性回归

- `CloudServiceEvaluationTests`（8 项）：抓取的评估记录有效并保留资格/限制；套餐与阶梯价格完整；重复提供方与缺失资格被拒；未知来源与非 HTTPS URL 被拒；`accountVerified=false` 时声称账户核实被拒且必须写明限制；套餐缺数量/总价与非法自定义阶梯区间被拒；未核实候选可保存但不补造事实；JSON 往返保留来源与价格。
- `CloudServiceContinuityTests`（5 项）：未知特性不可用且本地 ATC 独立；各类故障均不影响本地基础管制；故障未指定类型按 `ServiceFailure`；Available 仅恢复该特性；快照与注入时钟观察时间。
- `CloudOutageLocalAtcTests`（2 项）：全部可选云特性不可用时本地 ATC 仍处理报文；云恢复不改变本地会话状态。
- 本地 Core **1511/1511**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `f795dda`、`4a4b873`、`60c0c46`，GitHub Actions [#51757846741](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51757846741) 与 [#51758815874](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51758815874) 两个作业均 success。仅离线数据/逻辑与编译验证；不证明真实账号、短信、云备份、实际报价、Windows 人工操作或 MSFS 实机。

## 2026-12-25 · MOD-39 / R16.09 离线账号边界测试

- `tests/ChineseAiAtc.Core.Tests/AccountServiceTests.cs`（8 项）：`PhoneAccountRegistersVerifiesLogsInAndLogsOut`、`PhoneVerificationCodeCooldownExpiryAndAttemptLimit`、`EmailAccountRecoversPasswordAndRevokesSessions`、`InputAndSessionValidation`、`AccountSwitchClearsScopedData`、`OfflineLogoutMarksAccountCloudUnavailable`、`ServiceUnavailabilityDoesNotDropCurrentSessionOrLocalAtc`、`ExpiredSessionIsRejectedByServiceAndClient`。
- 断言密码不进入会话或结果、客户端离线退出标记 `SignedOutLocally`、账号云状态不可用但 `LocalBasicAtcAvailable` 保持 true、切换/退出后 `AccountScopedDataStore` 不可跨账号读取、服务不可达保留会话、到期会话被服务与客户端拒绝。
- 本地 Core **1519/1519**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `7a49114`，GitHub Actions [#51771978541](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51771978541) 两个作业均 success。仅离线参考服务与客户端边界测试；不代表真实短信/邮件发送、真实云账号服务、Windows 受保护持久化、账号界面或 MSFS 实机通过。

## 2026-12-25 · MOD-35 / R06.04、R16.01 离线航线地图与 Host 窗口测试

- `tests/ChineseAiAtc.Core.Tests/RouteMapServiceTests.cs`（7 项）：独立图层与缺坐标断开、按序号且不跳重复同名航点、失效位置冻结进度并标记自机失效、计划改版重置进度但保留轨迹、无计划/空计划处理、到达半径与输入校验、`RemoveAircraft`/`Clear` 缓存清理。
- `tests/ChineseAiAtc.Host.Core.Tests/HostFlightPlanTests.cs` 增加 `ActiveFlightPlanAccessorReturnsActivatedPlanOnly`：未激活/空 key/未知 key 返回 null，激活后返回同一计划版本与计划。
- 本地 Core **1526/1526**、Host.Core **280/280**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `82f657b`，GitHub Actions [51780774618](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51780774618) 两个作业 success。仅离线图层/进度逻辑与 Windows 编译验证；不证明真实 MSFS 遥测、计划接入、Windows 地图窗口人工操作或实机。

## 2026-12-25 · MOD-41 / V41 无线电面板与快捷键冲突测试

- `tests/ChineseAiAtc.Core.Tests/RadioPanelServiceTests.cs`（7 项）：默认快捷键通过；复诵/转频同键硬冲突（含大小写）；无效或缺失键；缺失与过期无线电明确标注；会话联系/发送结果/待复诵；待转频交接等待确认与不可用发射机；无效发射机选择。
- `tests/ChineseAiAtc.Host.Core.Tests/HostRadioPanelWorkspaceTests.cs`（7 项）：Bridge 遥测频率/发射映射；无效字段保持未知并报告；Malformed JSON 拒绝；快捷键存储往返与冲突保存拒绝；无效文件回退默认；工作区新鲜/过期面板；无存储默认且不能保存。
- 本地 Core **1533/1533**、Host.Core **287/287**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `f32a5b7`，GitHub Actions [51783851057](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51783851057) 两个作业 success。仅离线面板/冲突逻辑与 Windows 编译验证；不证明真实 COM、音频、全局快捷键、实际发射或实机。

## 2026-12-25 · MOD-41 / R16.05 仪表板与功能页测试

- `tests/ChineseAiAtc.Core.Tests/MainDashboardServiceTests.cs`（6 项）：无会话空态；连接会话与无线电快照合成；等待遥测详情；缺测无线电/未知接管问题；等待确认转频问题保留；七个功能页目录完整。
- 本地 Core **1539/1539**、Host.Core **287/287**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `901e4d0`，GitHub Actions [51787605701](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51787605701) 两个作业均 success。仅离线逻辑与 Windows 编译验证；不证明 Windows 界面人工操作、真实 COM/音频、全局快捷键或实机。

## 2026-12-26 · MOD-04 / R17.04 Host 离线放行/改航状态测试

- `tests/ChineseAiAtc.Host.Core.Tests/HostRouteReleaseCoordinatorTests.cs`（6 项）：合法审核包与完整路线激活；错误 PIN/无效目录/无效路线不发布；改航需要精确锚点且失败保留旧快照；取消改航使旧 stamp 失效并保留当前计划；不同飞行键状态隔离；文件入口的有界读取与缺失/超限报告。
- 本地 Core **1539/1539**、Host.Core **293/293**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `11b94c7`，GitHub Actions [51853620585](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51853620585) 两个作业 success。仅离线状态逻辑与 Windows 编译验证；不代表真实 COM、实际飞行计划、MSFS 或实机放行通过。

## 2026-12-26 · MOD-09 / R05.01 独立机场地图离线渲染测试

- `tests/ChineseAiAtc.Host.Core.Tests/HostAirportMapWorkspaceTests.cs`（5 项）：可信且新鲜的要素生成四图层并保留坐标；过期要素降级且不绘制；集合不完整/未知成员/非法图层名/非 UTC 评估时间被拒绝并给出稳定错误码；不可靠几何保留但清空坐标、错误机场要素被跳过；文件入口读取 JSON 并报告空路径。
- 本地 Core **1539/1539**、Host.Core **298/298**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `51c552c`，GitHub Actions [51854879532](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51854879532) 两个作业 success。仅离线地图组装/窗口编译与 JSON 边界测试；不证明真实 MSFS 设施数据、实机地图几何或 Windows 窗口人工操作通过。


## 2026-12-26 · MOD-43 / R16.08 安全退出与清理测试

- `tests/ChineseAiAtc.Host.Core.Tests/HostSafeExitServiceTests.cs`（9 项）：家庭模式退出保留持久数据并删除标记；网吧模式退出删除凭据与会话文件/目录但保留非敏感偏好；异常退出后下次启动按网吧模式清理；上会话进程存活时保留标记且不清理；无效标记报告问题且不删除任何文件；家庭模式异常退出只删除标记；会话中启用网吧模式后异常退出仍按当前策略清理；策略读写往返及非法策略回退家庭模式；已有标记时拒绝覆盖开始新会话。
- 本地 Core **1539/1539**、Host.Core **307/307**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `230c278`，GitHub Actions [51856831909](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51856831909) 两个作业 success。仅离线会话标记/文件清理逻辑与 Windows 编译验证；不证明真实 Windows/网吧环境、安装程序或异常断电场景人工验证通过。

## 2026-12-26 · MOD-19 / R03.03 驾驶舱手调检测测试

- `tests/ChineseAiAtc.Core.Tests/CockpitManualTuningDetectorTests.cs`（9 项）：首次观测为基线；无预期时活动/备用变化判手调；匹配预期为预期变化；一通道匹配、另一通道不匹配的合并变化判手调；过期/重复时间戳不替换基线；不可用状态重置基线；缺失备用电台不虚构变化；`Reset` 清除基线。
- `tests/ChineseAiAtc.Host.Core.Tests/HostRadioPanelWorkspaceTests.cs` 新增 1 项：Bridge 遥测频率变化在面板 Issues 显示手调提示，`ClearTelemetry` 后提示消失且重建基线不报手调。
- 本地 Core **1548/1548**、Host.Core **308/308**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `bdc43b0`，GitHub Actions [51858133566](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51858133566) 两个作业 success。仅离线检测与面板显示，不证明真实 COM 读取、驾驶舱手调、自动流程撤权或 Windows/MSFS 实机通过。

## 2026-12-26 · MOD-01 / R01.10 Host 离线许可审核预览测试

- `tests/ChineseAiAtc.Host.Core.Tests/HostClearanceReviewWorkspaceTests.cs`（7 项）：信任证据下请求起飞可提交管制员复核；未提供 policy 时默认不信任并拒绝；跑道占用与交通冲突拒绝；滑行道/地面路线已验证且跑道穿越不要求时通过；缺少证据与不支持意图拒绝；非法席位、损坏 JSON、缺少 METAR 观测时间报 Host 错误；文件入口读取与缺失文件报告。
- 本地 Core **1548/1548**、Host.Core **315/315**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `57a7b26`，GitHub Actions [51859522146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51859522146) 两个作业 success。仅离线审核逻辑与窗口编译验证；不证明生产证据来源、真实 MSFS/COM 流程、界面人工操作或实机放行通过。

## 2026-12-26 · MOD-06 / R04.01 Host 自机飞行条测试

- `tests/ChineseAiAtc.Host.Core.Tests/HostOwnshipStripWorkspaceTests.cs`（4 项）：有效遥测生成新鲜飞行条；无效遥测保留上次观测并按时间老化；缺少呼号时不伪造且节流快速更新；`Clear` 清回 Missing。
- 本地 Core **1548/1548**、Host.Core **319/319**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `d46147c`，GitHub Actions [51860731827](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51860731827) 的 Linux acceptance、Windows acceptance 均 success；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-26 · MOD-21 / R09.01 检查单机模联动与换机重验测试

- 新增 Core 1 项（`CopilotChecklistTests`）：同一类别换机重验仍清空全部确认并回到航前；切换到新类别；未提供类别时保留当前类别并要求人工确认。
- 新增 Host.Core 4 项：`HostCopilotChecklistWorkspaceTests` 验证换机重验清空确认并应用联动类别；`HostChecklistAircraftLinkTests` 验证绑定持久化与解除、非法/重复条目警告、身份跟踪器对身份变化/缺失/未联动标题的处理（不猜测类别）。
- 本地 Core **1549/1549**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `e028029`，GitHub Actions [51862144608](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51862144608) 两个作业 success。仅离线存储、状态机与窗口编译验证；不证明真实机模识别、专属程序内容、真实音频、Windows 界面人工操作或 MSFS 实机通过。

## 2026-12-26 · MOD-04 / R17.04 SimBrief OFP 航路规范化测试

- `tests/ChineseAiAtc.Core.Tests/SimBriefRoutePlanBuilderTests.cs`（7 项）：navlog 重复同名航点按出现顺序得到 `FIX:<id>` / `FIX:<id>#2` 且坐标不丢失；结构化航路限制 token 只绑定精确匹配的 navlog 航段；无 navlog 时使用结构化航段并用 `ROUTE_PROCEDURE_NOT_EXPANDED` 标记未展开 SID/STAR；无 navlog 的结构化航段、限制与席位可生成完整计划；非法输入分别报告 `ROUTE_PLAN_UNAVAILABLE`、`ROUTE_AIRPORTS_INVALID`、`ROUTE_AIRPORTS_SAME`、`ROUTE_NAVIGATION_VERSION_REQUIRED`、`ROUTE_TERMINALS_REQUIRED`、`ROUTE_POINTS_UNAVAILABLE`；断链/自环/单点/坐标不全显式报告且不伪造坐标。
- 本地 Core **1556/1556**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `5ac5806`，GitHub Actions [51864599813](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51864599813) 两个作业 success。仅离线规范化，不证明导航数据身份、真实计划接入或 MSFS/COM 通过。

## 2026-12-26 · MOD-19 / V19 离线补充回归

- `tests/ChineseAiAtc.Core.Tests/HandoffTransferModeTests.cs` 新增 2 项：修改复诵或转频其中一项模式不改变另一配置；非法转频模式抛出 `ArgumentOutOfRangeException` 且保持当前模式。连同原有用例覆盖六种复诵/转频组合、三种人工授权触发、自动/人工确认、取消与阶段变化清理、无待交接和重复授权拒绝。
- 本地 Core **1558/1558**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `f252c39`，GitHub Actions [51866834121](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51866834121) 两个作业 success。仅离线状态/配置，不证明真实 COM 转频、系统级快捷键/手调或实机组合。

## 2026-12-26 · MOD-04 / R17.04 Host 从已确认飞行计划激活离线放行状态测试

- `tests/ChineseAiAtc.Host.Core.Tests/HostRouteReleaseCoordinatorTests.cs` 新增 3 项：`ActivatePlan_FromAcceptedOfpAndReviewedCatalog_PublishesNormalizedRoute`（已接受 OFP 的 navlog A/X/Y/B 生成 `FIX:A`…`FIX:B` 路线，审核包 SHA 一致并发布）；`ActivatePlan_RejectsIncompletePlanOrMissingCatalog_WithoutPublishing`（缺计划 `ROUTE_PLAN_UNAVAILABLE`、单点 `ROUTE_POINTS_INSUFFICIENT`、缺审核包 `NO_REVIEWED_CATALOG`，均不发布）；`ActivatePlanFiles_ReadsCatalogAndKeepsIncumbentOnFailure`（文件读取成功发布，随后文件缺失返回 `INPUT_FILE_READ` 并保留旧活动快照）。
- 本地 Core **1558/1558**、Host.Core **326/326**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `9e63ab9`；GitHub Actions 运行 [51870619481](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51870619481) 的 Linux acceptance、Windows acceptance 均 success。。仅离线放行状态与窗口编译验证，不证明导航身份、真实飞行计划接入、COM 或 MSFS 2024 实机通过。


## 2026-12-26 · MOD-19 / MOD-36 / MOD-37 桥接调谐与交通展示测试

- `tests/ChineseAiAtc.Core.Tests/LiveAirportBridgeHostTests.cs` 新增 2 项：fixture 接收 `TUNE` 后返回匹配的 `radioResult`（接受/拒绝分支），覆盖 id/代次匹配与失败不改原状态；fixture 保持 stdin 打开，测试结束校验进程关闭。
- `tests/ChineseAiAtc.Host.Core.Tests/HostTrafficDisplayServiceTests.cs`（3 项）：空快照不可建立会话且明确“不表示无目标”；完整快照按来源/样本年龄展示并允许建立会话；部分/截断/协议错误快照显示警告、不可建立会话、不猜测 AI 类型。
- `tests/ChineseAiAtc.Core.Tests/MultiplayerTrafficPresenterTests.cs`（4 项）：能力不可用、仅模拟器、可观察能力下明确来源才标联机、无法枚举时人数未知（不把无目标当人数为零）。
- 该批提交时本地 Core **1564/1564**、Host.Core **329/329**（随后并入 `5a8491f` 的 Core **1588/1588**、Host.Core **332/332** 全量结果）；提交 `a323667`；GitHub Actions [51882701069](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51882701069) 两个作业 success。仅离线展示/协议，不证明真实 MSFS 枚举、多人来源或 COM。

## 2026-12-26 · MOD-32 / MOD-40 / MOD-41 / MOD-42 离线批次测试

- `tests/ChineseAiAtc.Core.Tests/CloudBackupServiceTests.cs`（4 项）：备份写出、保留份数裁剪、恢复校验、备份目录超限/无效输入拒绝；测试同时验证导出带 UTF-8 BOM 时仍能校验恢复。
- `tests/ChineseAiAtc.Core.Tests/DoubaoSpeechProtocolTests.cs`（13 项）：帧编码/解码、gzip、事件/音频/JSON 分片、标志位与序列校验、STT 文本提取、TTS 配置请求、失败事件和非法输入。
- `tests/ChineseAiAtc.Core.Tests/HttpAiIntentCandidateProviderTests.cs`（3 项）：无凭据/非 2xx/超时/非法 JSON 返回空候选、合法候选解析、仅环境变量凭据且不泄漏。
- `tests/ChineseAiAtc.Core.Tests/InstallationPlanServiceTests.cs`（4 项）：清单校验、安装/更新/卸载计划与路径约束、单安装包文件名常量。
- `tests/ChineseAiAtc.Host.Core.Tests/HostCloudBackupWorkspaceTests.cs`（3 项）：设置保存/重启读回、全部航班备份并恢复、禁用或非法设置 fail-closed。
- 本地 Core **1588/1588**、Host.Core **332/332**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。提交 `5a8491f`；GitHub Actions [51887324986](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51887324986) 的 Linux、Windows 作业 success。仅离线逻辑/编译验证，不证明真实云服务、豆包账号/音频、AI 端点或 Windows 安装。

## 2026-12-26 · MOD-08 / R04.09 Host 飞行员接管入口测试

- `tests/ChineseAiAtc.Host.Core.Tests/HostPilotTakeoverFactoryTests.cs`（1 项）：`CreateDefault` 接入 5 个协调器且未集成列表为空；接管后 `IsTakeoverActive` 为真且无音频排队；`ReleaseTakeover(..., explicitPilotConfirmation: false)` 被拒绝；确认后解除且状态释放。
- 本地 Host.Core **333/333**（Core 未改动，最近全量 **1588/1588**）、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `c4e5107`，GitHub Actions [51897591938](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51897591938) 的 Linux、Windows 作业均 success。仅离线接线/编译验证，不证明真实 MSFS 自动驾驶、语音或实机接管。

## 2026-12-26 · MOD-19 / R03.02 无线电面板手动调谐请求测试

- `tests/ChineseAiAtc.Host.Core.Tests/HostRadioTuneRequestBuilderTests.cs`（3 项）：新鲜遥测构造 COM1 118.000→118.025 请求；过期或不可用电台拒绝；非法目标频率、非 25 kHz 活动频率与同频拒绝。
- 本地 Host.Core **336/336**（Core 未改动，最近全量 **1588/1588**）、WPF Host Release **0 警告 0 错误**；提交 `1e104a9`，GitHub Actions [51899198964](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51899198964) 的 Linux、Windows 作业均 success。仅离线请求构造/Bridge 协议回归，不证明真实 COM、MSFS 或音频。

## 2026-12-26 · MOD-30 R14.04 Host ATIS 离线播放入口测试
- `tests/ChineseAiAtc.Host.Core.Tests/HostAtisSnapshotJsonTests.cs`（3 项）：合法快照解析机场/天气/跑道字段；未知成员与坏 JSON 拒绝；缺失/空/超过 1 MiB 拒绝（含 UTF-8 BOM 兼容路径）。
- 本地 Host.Core **339/339**（Core 未改动，最近全量 **1588/1588**）、WPF Host Release **0 警告 0 错误**；提交 `6fe3a09`，GitHub Actions [51900436707](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51900436707) 的 Linux、Windows 作业均 success。仅离线快照读取/窗口构建与队列逻辑验证，不证明真实 TTS、音量/设备或实机播报。

## 2026-12-26 · Host 自动化联动控制台测试
- `tests/ChineseAiAtc.Host.Core.Tests/HostAutomationConsoleTests.cs`（6 项）：共享联动协调器开启/关闭、手动操纵解除联动、统一接管阻断共享实例联动开启、坏 JSON 不调用协调器、无会话由协调器拒绝、手动复飞经既有阶段转换。
- 本地 Host.Core **345/345**（Core 未改动，最近全量 1588/1588）、WPF Host Release **0 警告 0 错误**；提交 `c013b57`，GitHub Actions [51902491603](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51902491603) Linux、Windows 作业均 success。仅离线协调器调用与窗口构建，不证明真实交通/遥测/音频/自动驾驶或实机渲染。



## 2026-12-26 · MOD-40 离线云提供方适配层测试
- `tests/ChineseAiAtc.Core.Tests/CloudProviderAdapterTests.cs`（9 项）：公开评估只暴露短信能力与套餐；未核实账号需验证；已核实提供方缺少能力、地域或套餐被拒；合法选择成功 Ready；不声明邮件/备份；目录拒绝重复 id、未知提供方不可用；迁移计划仅预览且首步本地无网络；未核实迁移拒绝且无步骤。
- 本地 Core **1597/1597**；Host.Core 未改动（最近 345/345），WPF Host 未改动（最近 0 警告 0 错误）。提交 `722e4af`，GitHub Actions [51912897195](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51912897195) Linux/Windows 均 success。仅离线目录/评估/迁移预览逻辑，不证明真实云服务、短信发送或资格。

## 2026-12-26 · Bridge 可执行文件更名测试与验证
- 新增 `LiveAirportBridgeHostTests.LegacyBridgeFileNameIsRejected`（旧名 `YunjiSimConnect.exe` 被构造校验拒绝）；Bridge 主机/诊断/打包/CI/评审脚本与当前 PC 指南统一使用 `ChineseAiAtcBridge.exe`。
- 本地：Core **1598/1598**、Host.Core **345/345**、WPF Host Release **0 警告 0 错误**、Demo Release **0 警告 0 错误**、`python3 tests/test_review_bridge_report.py -v` **11/11**（Core 测试工程保留既有 CS1998 警告）。
- 提交 `d7dc426`；GitHub Actions [51938653127](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51938653127) Linux acceptance job 160583918345、Windows acceptance job 160583918617 均 success。仅文件名/打包/展示更名，无真实 MSFS/COM/音频验收声明。

## 2026-12-26 · PC-15 F1–F6 修复测试

- 新增 `HostRadioPanelWorkspaceTests.ShortcutConflictFailureMessageHasNoParameterSuffix`：冲突保存返回失败，消息包含“同时绑定”且不含 `Parameter`。
- 本地验证：Host.Core **346/346**、Core **1598/1598**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）；提交 `5144e4a` 的 GitHub Actions [51958916797](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51958916797) Linux/Windows 作业均 success。
- 界面修复（手动滚动区、功能页摘要、快捷键失败预览、会话选择保留、空态文案、脚本 BOM）用于电脑端 PC-15 复测；离线测试通过不等于 Windows 界面/真实 COM 验证通过。

## 2026-12-26 · PC-15 复测（Windows 电脑验证）
- 版本：main `820b8115ae5229ba2c1e43a1e2fa892da37e07c1`（含修复 `5144e4a`）；Windows 10 Pro 23H2 22631.6060 x64，Host 自包含 .NET 8.0.34；Host 构建 0 警告 0 错误；Host.Core 346/346、Core 1597 通过 + 1 Linux-only 跳过。
- 结果：PC-15 复测通过（F1–F5 全通过；F6 空 `flights` 目录 0 条说明，全新无目录 1 条 `SOURCE_DIRECTORY_MISSING` 诚实说明，按新版指南口径通过）；一键诊断 JSON/Markdown 哈希与脱敏检查通过；证据 `C:\PC-evidence\PC-15-20261226-retest\`。仅 Windows 界面人工验证，不代表真实 MSFS/COM/音频/全局快捷键验证。

## 2026-12-26 · Bridge 呼号读取修复（PC-02 首次未通过）
- 修改 `sdk/bridge.cpp` 把可选 `ATC ID` STRING32 并入每秒用户遥测定义，保留独立 `userIdentity` 请求兜底；`userCallsign` 仅在机型标题变化/`FlightLoaded` 时清空，空值不覆盖；同步 `sdk/README.md`、`docs/API_REFERENCE.md`。
- 本地无 MSVC，未本地编译；CI [51974766572](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51974766572) Linux job `160697502399`、Windows job `160697502089` 均 success。PC-02 真实 MSFS 复测仍需下载 `windows-native-evidence` 产物后执行；本次不改变离线测试计数。

## 2026-12-27 · PC-02 第二次未通过（SessionId 复用）与 Host 新会话修复

- 电脑端复测（Host main `820b8115`，Bridge 来自 CI 运行 51974766572，401,920 字节 sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`；Windows 10 Pro 23H2 22631.6060 x64，.NET 8.0.428，MSFS 1.9.37.0）：`callsign="ASXGS"` 与首次 `sim:user` 创建、断开移除通过；但重连、重载飞行（`flightSequence` 1→2）和重启 Bridge 后复用同一 SessionId，历史 `Degraded / SEQUENCE_MISMATCH`，`sim:user` 未清理/重建。证据为用户上传的 `summary(3).md`、5 张截图、`state-*.txt` 与 `initial-connect-uia.txt`。电脑验证仍 2/20。
- 修复 `3068880`：`HostFlightAutomationCoordinator.ObserveUserTelemetry` 删除自动 `RecoverSession`，始终 `Admit` 新 `sim:user` 会话；手动 `RecoverSession` 保留。Host.Core 测试 `ObserveUserTelemetry_EntryPathAdmitsAppliesPhaseAndCreatesFreshSessionAfterDisconnect` 断言重连后新 SessionId 与初始阶段，新增 `ObserveUserTelemetry_FlightSequenceAndProcessChangeCreateFreshSessions` 断言 `flightSequence` 与进程变化各建新会话。
- 本地 Host.Core **347/347**、WPF Host Release **0 警告 0 错误**；CI 运行 [51977473454](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51977473454) Linux job `160706039718`、Windows job `160706039510` 均 success。`sdk/bridge.cpp` 未改动，Bridge 沿用 51974766572 产物；PC-02 仍需用最新 main 重新构建的自包含 Host 在 Windows 复测。


## 2026-12-27 · PC-02 复测通过（Windows 电脑验证，电脑验证 3/20）
- 版本：main `3068880291035113665a95acb79d725075fa5d00`；由源码重新构建 Host（0 警告 0 错误）并 self-contained 发布（471 个文件，Host exe 151,552 字节 sha256 `A4960BE185EEF4763031CA843B192CD9B1FFE1D662D9AB233CF06C93BC26EA25`）；Bridge 沿用 CI 运行 51974766572 的 `ChineseAiAtcBridge.exe`（401,920 字节 sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`）。
- 环境：Windows 10 Pro 23H2 22631.6060 x64 网吧环境，.NET SDK 8.0.428，MSFS 1.9.37.0 地面驻停 A321，本机初始席位“地面”。
- 结果：呼号始终 `ASXGS`；首次连接 `108c9354…` → 断开移除 → 重连 `aa4af365…` → 重载飞行（`flightSequence` 1→2）`81b218fb…` → 重启 Bridge（新 PID，`flightSequence` 1）`d7b16652…`，四个 SessionId 全部新建；各阶段历史存储均为 `Healthy`、错误码为空，无 `SEQUENCE_MISMATCH`；Bridge PID 11172→26124→25708。证据为用户上传的 `summary(4).md`、5 张截图、`state-01-initial.txt` 至 `state-05-after-bridge-restart.txt` 与 `build-provenance.txt`/`main-commit.json`。仅执行 PC-02，未重跑 PC-15/PC-19，未运行离线测试。
- 结论：PC-02 第三次复测通过，电脑验证由 2/20 变为 **3/20**（PC-19、PC-15、PC-02）；离线测试计数不变。

## 2026-12-27 · MOD-39 统一任意用户名注册登录（离线）

- 新增 `tests/ChineseAiAtc.Core.Tests/AccountServiceTests.cs` 的 `UsernameRegistrationIsDirectAndAcceptsArbitraryNames`：任意用户名（含中文、空格、符号）注册直接 `Succeeded` 并返回会话；`RequestVerificationCodeAsync` 返回 `AlreadyVerified`；错误密码 `InvalidCredentials`；重复注册 `AccountExists`；退出后登录成功；空/33 字符用户名 `InvalidIdentifier`；短密码 `InvalidPassword`。
- 本地：`AccountServiceTests` 9/9 通过；Core **1599/1599**；Host.Core 未改动（最近 347/347）；WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 1 个 CS1998 警告）。提交 `8a7587b`；GitHub Actions [51984695494](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51984695494) 的 Linux acceptance job `160728959370`、Windows acceptance job `160728959667` 均 success。仅离线参考服务，不代表真实云账号/短信/邮件或 Windows 界面验收。

## 2026-12-27 · MOD-39 找回密码、离线账号持久化与记住登录（离线参考）

- 新增 `UsernameRecoveryAndAccountStorePersistAcrossRestart`：注册中文用户名 → 重启服务登录 → 用户名找回（空 code）→ 旧 token 失效、旧密码失效、新密码成功 → 第三个服务实例仍可用新密码登录 → 未知用户 `AccountNotFound`、短密码 `InvalidPassword`、空用户名 `InvalidIdentifier`；并断言账号文件不含明文密码。
- 命令：本地账户测试 `mstest-lite --filter=AccountServiceTests` 通过 **10/10**；Core 全量 **1600/1600**；WPF Host Release **0 警告 0 错误**；Host.Core 最近 347/347（本轮未改）。
- 真实 Windows DPAPI 记住登录、真实云账号/身份找回、短信邮件与 PC-16 界面验证需电脑验证（见 PC_VERIFICATION.md）；本轮 README/API 未将离线测试当成电脑验证通过。
