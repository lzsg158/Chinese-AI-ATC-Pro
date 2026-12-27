Warning: truncated output (original token count: 99760)
Total output lines: 2617

# Development Status

## 2026-12-28 · R01.04 身份变化撤销旧复诵与交接

- 修复 `AtcSession.UpdateAircraft` 的已知安全缺口。呼号变化现在会同步撤销旧飞行计划、待复诵指令、活动播报、待交接目标和自动/手动转频授权。
- 新增 `ReadbackInstructionCancelled` 事件和 `ControllerHandoffStatus.CancelledByIdentityChange`，保留旧身份的审计记录；相同呼号更新不触发清理。
- 新增 3 项 Core 回归，Windows acceptance 定向筛选器加入 `AtcSessionIdentityInvalidationTests`。
- 本轮仍属于离线 Core 修复。真实 Bridge 身份切换、Host 生命周期和 MSFS 2024 实机验证仍未完成，R01.04 与 2-2 继续保持开发中。

Last updated: 2026-12-28

## 2026-12-28 · 2-2 复审修复第 2 轮（Core 安全边界，CI 已完成）

- 基线 `b06c5850626527ead90d22cb9e59dfc5d21d20ef`；只用 main。第 1 轮 `e12c7ce` 的 [CI #76](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52165736244) Linux/Windows 最终均通过；Linux Core 1665、Host.Core 364、Python 11 全部通过。
- [17d9ebe](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17d9ebe94e283f20427a4c6a7f0c144fa34df3a5)：`RealAtcRouteResolver.cs`、`AtcPhraseologyTemplateService.cs`、`RadioHandoffSessionV2.cs`、Core csproj、`AtcPhraseologyTemplateTests.cs`、`RadioWriteCoordinatorV2Tests.cs`、Windows CI 脚本。P1-09 原始解析对象绑定已实现：正式频率计划完整校验、只读段、身份级验证证据，with 副本/构造对象/不带频率计划的解析不得用于公开播报；V2 进一步校验频率计划版本、航线/段索引、源目标段 ID/席位/频率/间隔。P0-02：公开独立 Handoff 无权发出移交；V2 当前 pending 的授权在共享锁内核验身份、阶段、复诵/播报、转频授权、control epoch，忽略调用方的时机/许可声明；控制撤销或不同路线不能生成移交。自然终点保留信息提示。新增 4 项测试。 [CI #77](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52167477217) Linux/Windows 均 success；Linux Core 1669/1669、Host.Core 364/364、Python 11/11；Windows 定向组通过，WPF 构建 0 警告 0 错误。
- [5f7d2ba](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5f7d2ba806b71da2e41b8a184a095db725602393)：`AtcPhraseologyModels.cs`、`AtcPhraseologyTemplateService.cs`、`AtcSession.cs`、`OperationalClearanceGate.cs`、`AtcSessionClearanceReviewTests.cs`、`AtcPhraseologyTemplateTests.cs`。P0-01：`GenerateApprovedPhraseologyAsync` 仅在既有运行审核（推出/滑行/起飞/着陆）通过后由构造注入的可信 `IAtcPhraseologyClearanceAuthority` 消费独立审批，严格绑定会话、提案、机场、当前席位/阶段、跑道/地面路线 ID、完整话术字段、证据 ID/时效、计划版本、事件代次与身份变更；无权威审批、拒绝、过期、复用、上下文变化均降级。推出版授权不携带滑行许可；测试内部格式预览不再标记为已授权。新增 4 项测试。[CI #78](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52168139031) Linux 已通过 Core 1673/1673、Host.Core 364/364、Python 11/11；Windows 后续核验通过。
- [4a8e050](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/4a8e050fe17236d92f71f59ff78940dd871341d7)：`AtcSession.cs`、`AtcSessionClearanceReviewTests.cs`。同一审批编号不可换提案重复消费；拒绝没有解析对象的段索引；按已核实链的席位首/末出现位置定位起降席位，不硬编码下标。新增 1 项测试。[CI #79](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52168404166) Linux/Windows 双作业均 success。Linux Core 1674/1674、Host.Core 364/364、Python 11/11；Windows WPF 构建 0 警告/0 错误、Core 定向回归通过、官方 SDK Bridge 编译/链接成功并生成自包含 Bridge Monitor 包。
- 验收边界：新增 9 项测试，全部话术格式夹具和正式入口的授权回归分开。实际 Host 必须串行化会话操作并提供可信管制审批来源，当前未接入该生产来源；运行安全门未覆盖的场景仍只可安全降级，不能声称完整许可签发可用。V2 移交授权属于离线状态机，真实 Host 接管、COM/TTS/MSFS 链尚未验收；原始频率目录的信任仍由可信调用方负责，不声称来源签名。无本地 .NET SDK，未执行本地定向或全量测试；按实际 CI 核验。2-2 暂不能关闭，2-3 暂停。旧模块 B1-P1-02/03/04/05/06/08/10 和相应 P2、第 2–5 批尚未执行。
- 额外发现（第 5 批文档真实性待处理）：`docs/TESTING.md` 原始 blob `e4d23f1d87a00032b9ba0d10e97535a2047b24be`，字节数 222036 与仓库一致，文件第 1 行已含 `Warning: truncated output`，第 1060 行含 `11136 tokens truncated`，这是已存储的文本截断而非本轮读取显示限制。保留原文件作为证据，待第 5 批从 Git 历史恢复缺失记录并逐条核实，不猜补历史测试。
- 状态：R01.04 维持 🔄；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️71/🔄67/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。没有新增需求编号、真实频率、第三方代码、PC 结果或分支。

## 2026-12-28 · 2-2 复审修复第 1 轮（未验收）

- 用户已撤销旧执行窗口的只读/逐项确认限制，授权 main 单分支自行修复、提交、核对 CI。先关闭 2-2 与第一批核心安全缺陷，再顺序处理第 2–5 批。2-3 保持暂停。无真实频率、无新增需求编号、无实机状态变更。
- 基线 `c9c3c4267adc7ff5578c561e3ecbd736171e0b09`；代码 [e12c7ce](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e12c7ce59d35ade345a475c917dc2c8954e938d3)，文件 `src/ChineseAiAtc.Core/Services/AtcPhraseologyTemplateService.cs`、`tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs`。
- 已提交：拒绝场景不匹配/非空失败项的上下文（P0-01 部分）；已提供但失效的路线前置阻断、明确索引、推出不附带滑行、正确的黄金路线目的地及当前发送单位、固定安全降级称呼、项目频率来源标记与网格检查、取消许可不要求空中保持位置、空区调指令拒绝、高度方向与目标校验、未实际授权时不返回 AuthorizedValues。
- 新增 6 项回归测试（共 23 项话术模板测试）；本环境无 .NET SDK、无法直接 clone，未运行本地定向/全量测试。GitHub Actions [52165736244](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52165736244) 已触发，记录时 Linux/Windows 尚在运行，不能报通过。不得以旧提交 CI 替代本轮验收。
- 未解决：P0-01 完整授权来源、会话/提案/字段/时效绑定（安全审核仅允许交管制员复核，不等于已签发许可）；P0-02 独立 Handoff 仍需消费已核验且未撤销的交接授权，校验复诵/飞行阶段/接管/确切链路；P1-09 来源标签不等于可信解析结果，仍须绑定经过正式频率计划核验的解析结果；其余 2-2 P2 逐项核验仍待完成。旧模块 B1-P1-02/03/04/05/06/08/10 与对应 P2 未修，第 2–5 批未开始。不能关闭 2-2 或启动 2-3。
- R01.04 从 ☑️ 改回 🔄：基线及代码提交中的 `AtcSession.cs:100–109` 呼号变化仅清理活动计划，未撤销旧待复诵、播报、交接授权；`642–686` 待复诵设置未与当前身份绑定。这是离线缺陷，不是 PC 验证结果变更。当前 44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️71/🔄67/⚠️1/☐1；电脑验证 3/20（保持原记录），完整产品验收 0/44。

## 2026-12-27 · 阶段二2-2 主控审查修复（离线 Core）

- 修复移交耦合：指令场景与移交解耦，新增独立 `Handoff` 场景与 `HandoffCondition`；自然终点（最后一段且未声明移交）不再误报 `NEXT_SEGMENT_UNAVAILABLE` 或要求人工接管；声明移交但缺下一段/链路不一致才降级；起飞/落地/进近/复飞上下文移交强制条件前缀。
- 黄金链路测试改为逐段分别校验指令（无自动移交）与显式 `Handoff`（条件移交）；新增自然终点、声明移交缺失、非移交指令、条件移交/复飞回归。定向 **17/17**；Core **1659/1659**、Host.Core **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 Core 测试工程 CS1998 警告）。代码提交 `d103a7ea5271384671a0fab12f4410120aacb492`；CI 运行 [52137908090](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52137908090) Linux job `161219768977`、Windows job `161219769245` 均 success。
- 同步 `docs/ATC_PHRASEOLOGY.md`、`docs/API_REFERENCE.md`、`docs/TESTING.md`、`docs/CHANGELOG.md`、`docs/HANDOFF.md`。未改 `frequency-plan.json`、`real-atc-airspace.json`、2A-2 数据/模型/生成器、Host/UI/会话状态机/账户/广播/安装/统计与 PC_VERIFICATION；未做 2-3、未接 COM/MSFS/语音/网络/PC 验证。统计不变：44 模块 17/26/1/0；140 项 72/66/1/1；电脑验证 3/20；完整产品验收 0/44。

## 2026-12-27 · 阶段二2-2 现实 ATC 话术模板层（离线 Core）

- 新增 Core 话术模型 `AtcPhraseologyModels` 与离线确定性服务 `AtcPhraseologyTemplateService.Generate`，覆盖放行、推出/滑行、进跑道等待/起飞、离场、区调、进近/着陆、复飞/取消、复诵纠错及信息类场景；仅已校验许可上下文可生成许可措辞，`Reported*` 与 `Authorized*` 结构化分离，缺数据/未授权/未知航线/无下一段不猜测、不编造，返回稳定问题码和保守等待/人工接管话术，对外播报不含内部/免责声明禁用字样。
- 与 2-1 管制链联动：不硬编码单位名/频率；调用方传入 `FrequencyPlan` 解析出的 `RealAtcRouteResolution` 和当前段索引，下一段存在时生成移交话术与复诵项；两条样板航线（含区调多段移交）可由数据驱动生成黄金话术。`AtcResponseEngine.GeneratePhraseology` 提供新入口，旧 `Generate` 兼容不变。
- 新增 14 项 Core 测试，定向 14/14；Core 全量 **1656/1656**、Host.Core **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 Core 测试工程 CS1998 警告）。新增 `docs/ATC_PHRASEOLOGY.md` 并同步 API_REFERENCE/TESTING/CHANGELOG/HANDOFF。
- 未改 `frequency-plan.json`、`real-atc-airspace.json` 或 2A-2 数据/模型/生成器，不改 Host/UI/`AtcSession`/状态机/账户/广播/安装/统计与 PC_VERIFICATION；未做 2-3、未接 COM/MSFS/语音/网络/PC 验证。统计不变：44 模块 17/26/1/0；140 项 72/66/1/1；电脑验证 3/20；完整产品验收 0/44。

## 2026-12-27 · 阶段二2-1 真实管制区划与航线链数据层（离线 Core）

- 新增独立 Core 数据 `data/real-atc-airspace.json`：仅覆盖 `CN-APT-0017`→`CN-APT-0074` 与 `CN-APT-0033`→`CN-APT-0035` 两条样板航线（22 个单位、21 个内部段、21 个项目自有频点、2 条路线）；现实单位名称与公开来源链接录入数据，城市级 ACC 不作为现实区调来源，官方扇区编号/边界不编造，未核实项单列。项目机场 ID 从机场目录取用，不用 ICAO 冒充。
- 新增 `AtcAirspaceModels`、`RealAtcAirspaceJson`、`RealAtcAirspaceValidator`、`RealAtcRouteResolver`：校验重复 ID/非法单位/空链/频率冲突（含与 2A-2 现有计划冲突）/城市级 ACC 冒充/项目机场 ID 等；解析器返回有序管制链，未知航线明确 `Unavailable`+`ROUTE_NOT_VERIFIED`（不可用/待核实），缺失/非法计划不抛异常且不依赖网络/扫描/外部数据；新增 9 项 Core 测试，Core **1642/1642**、Host.Core **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 Core 测试工程 CS1998 警告）。
- 新增 `docs/ATC_AIRSPACE.md` 并更新 API_REFERENCE/TESTING/CHANGELOG/HANDOFF。未改 `frequency-plan.json` 或 2A-2 模型/生成器、Host/UI/ATC 引擎/话术，不改统计与 PC_VERIFICATION；无真实频率、无网络/COM/MSFS/PC 验证。代码提交 `7cb71ae9209f79b370832f3fbe31e4c57d68fc04`；CI 运行 [52127075405](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52127075405) Linux job `161184993737`、Windows job `161184994097` 均 success。统计不变：44 模块 17/26/1/0；140 项 72/66/1/1；电脑验证 3/20；完整产品验收 0/44。

## 2026-12-27 · 阶段一2A-2 区调多扇区结构与相邻关系

- 全国原创频率计划升级为 schema v2 / planVersion 0.6.0：7 个枢纽城市各 4 个 ACC 扇区、其余 260 个城市各 2 个，共 548 个；主扇区 `ACC-{cityId}` 保留 2A-1 ID/名称/频率（兰州主扇区仍 130.000 MHz），新增扇区 `-S2`/`-S3`/`-S4`；城市邻接沿用枢纽—辐射+七枢纽环，同城两两相邻、相邻城市完全二部图，对称/无自环/无重复，每个有向相邻对均有交接路线；旧 2964 条路线全部保留，总路线 7418（2430 机场/终端 + 4988 ACC）。固定种子确定性分配新增 ACC 频率，主扇区 267 频点全局唯一且不变，同城/相邻不重复、非相邻复用，保留 10 个不分配频点；两次生成字节一致，SHA-256 `fd1cc38a9b7fd27ee9ff12306456429c9fb8e6b3b0ed15d7fe0ce9379c7ecc45`；`.gitattributes` 固定该数据为 LF。
- `FrequencyPlanValidator` 增加 schema v2 多扇区拓扑/频率校验；`FlightPlanAccRouteResolver` 支持可选逐段 `sectorClaims` 并标注默认主扇区/选择依据，主扇区缺失/禁用/无效 fail-closed 不猜其他扇区；`InitialStationAssignmentService`、`BasicFrequencyFallbackService` 的 Center 角色仅在多扇区城市以主扇区作为默认并明确标注，主扇区不可用保留不阻断兜底；`FormalFrequencyRouteResolver` 与 Host 静态版本文字同步 0.6.0（Host 仅 `RoutePreviewWindow.xaml(.cs)` 字符串）。
- Core **1633/1633**、Host.Core **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 Core 测试工程 CS1998 警告）；代码提交 `b9ca2bba4ec2a81fa033746f8447db0af77175ed`；CI 运行 [52119014887](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52119014887) Windows job `161159296186`、Linux job `161159296489` 均 success。
- 边界与待后续：不导入真实频率/空域几何，不改统计/44/140/PC_VERIFICATION/UI 行为；真实空域几何与自动具体扇区判定、MSFS/COM/网络、UI 与实机验收仍待后续；等待主控审查。统计不变：44 模块 17/26/1/0；140 项 72/66/1/1；电脑验证 3/20；完整产品验收 0/44。

## 2026-12-27 · 阶段一2A-1 全国频率分角色重编（去顺序化）

- 按任务卡 2A-1 重编全国原创频率：生成器采用固定种子 + 角色/地区 SHA-256 派生洗牌、分角色频段、按项目 ID 排序、同地区唯一、ACC 必须包含 130.000 MHz 并与洗牌后的城市 ID 配对（当前分给兰州 CN-CITY-0043，不固定给排序首个，整体非连续）；显式把 121.500/122.800/123.450 与 1A 兜底 7 个频点列入不分配清单；`planVersion 0.5.0`、固定 `updatedAt`、两次输出字节一致（SHA-256 `b78cf59235e761f924d136b8cc83013b2bf2229b49938e5abb11828d02c5a630`）；结构保持 7/267/270/1620/1350/267/2964，启用频率 1617，全国不同分配值 662（TWR 60、GND/APRON 各 60、DEL 59、DEP 58、APP 158、ACC 267），各模拟大区唯一。
- 主控授权的最小同步：`FormalFrequencyRouteResolver` 版本常量/注释/错误文案 0.4.0→0.5.0（解析逻辑不变），Host `RoutePreviewWindow.xaml`/`.xaml.cs`/`README.md` 静态版本文字同步；当前生效文档版本同步，历史 CHANGELOG/HANDOFF 旧条目保留。
- 新增 3 项 Core 测试（结构/计数、角色频段与保留频点、ACC 非递增），同步版本断言与重编后频点；Core **1622/1622**、Host.Core **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）。代码提交 `56189558aca5c478abc7592680a03668edc59555`；CI 运行 [52113250538](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52113250538) Windows job `161140885860`、Linux job `161140886078` 均 success。
- 边界与待后续：无真实频率/网络/COM/MSFS，不改统计/PC_VERIFICATION/44 模块/140 追踪项状态；2A-2 扇区结构与相邻关系、模拟器适配器和真实世界验证仍待后续。统计不变：44 模块 17/26/1/0；140 项 72/66/1/1；电脑验证 3/20；完整产品验收 0/44。

## 2026-12-27 · 阶段一1C 飞行计划确认 Host 离线接线

- 新增 `HostFlightPlanConfirmationWorkspace`（Host.Core）与 `FlightPlanConfirmationWindow`（WPF），并在 MainWindow“航线与计划”工具栏接入“飞行计划确认...”入口：当前选中会话 aircraftKey → `HostSessionWorkspace.GetActiveFlightPlan(aircraftKey)?.Plan`，频率计划沿用 `HostCoverageWorkspace.DefaultDataDirectory` 的 `frequency-plan.json`，读不到/损坏传 null 并显示降级；起降机场从项目机场目录显式选择“项目编号 + 名称”，允许不选但不猜 ICAO。
- 工作区包装 1B `FlightPlanConfirmationService.Confirm`：Refresh/UpdateInput 换计划、换机场、刷新均清空已确认状态；选择来源与显式确认分离；不可用来源保持未确认且不切换并保留 `SELECTED_SOURCE_UNAVAILABLE`；未确认时 `Result.AtcBinding` 为安全降级占位，不暴露可用于正式 ATC 的链路；确认后才提供 `ConfirmedAtcBinding`/`ConfirmedPlan`，界面分别标注正式计划/基础兜底（非完整正式计划、非真实频率）/降级，不触发 COM、无线电、交接或 ATC 动作，结果仅内存保存。
- 界面三张来源卡显示未提供/部分不可用/可用、缺失字段、问题码、AIRAC 周期、来源披露，真实界面 FMS/MSFS 未提供显示“适配器未接入/未提供”；差异列表、待确认/多源一致但待确认/已确认/降级状态与人工/雷达引导说明齐全；未确认时隐藏 ATC 链路。
- 新增 Host.Core 测试 7 项（无会话/无计划、仅 SimBrief 与 AIRPORT_ID_MISSING/确认门禁、差异与换输入/刷新重置、不可用来源不切换、频率计划缺失降级、未确认不暴露 ATC 链路、项目机场加载）；Host.Core **364/364**、Core **1619/1619**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。提交 `da2c42175fd2fa54e7dfe8cfe5d0460cbdf344f3`；CI 运行 [52109578723](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52109578723) Windows acceptance 作业 `161129198088` 与 Linux acceptance 作业 `161129198383` 均 **success**（运行 conclusion `success`）。
- 边界与待后续：不改 ATC 引擎/会话状态机/无线电/COM/广播/账户/安装/云/数据文件/映射，不改 44 模块/140 追踪项状态与统计或 PC_VERIFICATION；不解析原始 .pln/.flt/FMS 文件、不联网、不接 SimConnect、不伪造适配器数据；未做 UI 截图验证。真实文件解析、FMS/MSFS 导航适配器、导航数据库身份验证、真实 COM/MSFS 与 PC-15/PC-16 界面人工验收仍待后续。统计不变：44 模块 17/26/1/0；140 项 72/66/1/1；电脑验证 3/20；完整产品验收 0/44。

## 2026-12-27 · 阶段一1B 退回修复（离线 Core）

- 修复确认逻辑：仅 `SelectedSource == null` 时可用 `OperatorConfirmed` 确认唯一可用源；显式不可用来源保持未确认并保留 `SELECTED_SOURCE_UNAVAILABLE`，不切换来源。
- 修复 SimBrief：缺项目机场编号时不把 ICAO 当机场项目编号传给 `SimBriefRoutePlanBuilder`，改走 `BuildNavigation` 仅提取航点且不构造 `RoutePlan`；快照仍可作导航源，AtcBinding 降级并明确 `AIRPORT_ID_MISSING`；新增 3 项测试，Core **1619/1619**、Host.Core **357/357**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `ec7760ba313753816316dc623094377685fa6397`，CI 运行 [52107494545](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52107494545) 双作业 success。统计与范围不变：44 模块 17/26/1/0；140 项 72/66/1/1；PC 3/20；产品验收 0/44；未改 UI/Host/数据/PC 验证。

## 2026-12-27 · 阶段一1B 四源飞行计划确认（离线 Core）

- 新增 Core `FlightPlanConfirmationModels` / `FlightPlanConfirmationService.Confirm` 与 11 项测试：SimBrief 复用现有构建器，机模 FMS/MSFS 只接标准化快照，项目 ATC 先用 `FormalFrequencyRouteResolver`、缺席位/频率/区调/交接链时用 1A `BasicFrequencyFallbackService` 并标注基础兜底；多源差异/显式来源确认、AIRAC 非阻断警告、无源 Degraded+人工/雷达引导、航点坐标保持未验证不伪造、空机场 ID `AIRPORT_ID_MISSING`；不联网、不读文件/受保护机模/COM/MSFS，不改数据文件或 Host/UI。
- 本地 Core **1616/1616**、Host.Core **357/357**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 1 个 CS1998 警告）。提交 `f89d8e9c435d79866ac4c3a894657f75b3ff76af`；GitHub Actions 运行 [52097244828](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52097244828) Linux job `161089656600`、Windows job `161089656857` 均 success。
- 仅阶段一 1B Core 离线范围；1C Host/UI 接线、真实数据解析、导航数据库身份验证与真实 COM/MSFS 电脑验证未做。统计不变：44 模块 17/26/1/0；140 追踪项 72/66/1/1；电脑验证 3/20；完整产品验收 0/44。

## 2026-12-27 · 主控制台与登录界面按设计图重做（离线 UI）

- 用户提供 Muse 生成的 `主界面.png`、`登录.png`、`背景.webp` 并要求界面与其一致。`MainWindow` 重做为无边框深蓝控制台：左侧品牌区、搜索框、概览“管制台”、五组功能入口（航线与计划/通话与广播/飞行工具/记录与分析/设置与诊断）、连接与网吧模式开关；右侧管制台状态卡（连接/机场/席位/电台/接管）、通话记录空态、大号 PTT 按钮、复诵 F9 与转频 F10 快捷按钮、输入栏与发送按钮。原有功能按钮、会话表、交通目标表、诊断/环境面板全部保留在工具抽屉（点击侧栏分组或搜索打开），不删功能。
- `AccountWindow` 按 `登录.png` 更新：塔台背景、ATC 圆标、玻璃卡片、用户名/密码、绿色记住开关、忘记密码与立即注册链接、会话状态条；原有登录/注册/找回密码三态、密码占位、窗口拖动/最小化/关闭逻辑保留。
- 资源：`Assets/login-background.png`（用户提供塔台图）；`Assets/main-background.png`（用户提供 `背景 (1).webp` 转 PNG，已加入 `Resource`）。
- 本地 WPF Host Release **0 警告 0 错误**；未改动 Core/Host.Core（最近 Core 1600/1600、Host.Core 357/357）；主界面搜索/分组导航、窗口拖动/最大化/关闭、空记录占位已接线。提交 `2b22fbb`；GitHub Actions 运行 [52051974339](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52051974339) 的 Linux acceptance（job `160944920137`）与 Windows acceptance（job `160944920456`）均 success。。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。Windows 实机界面验收仍待 PC-15/PC-16。

## 2026-12-27 · MOD-39 深蓝图塔台登录界面重做（离线）

- 按用户提供的 `B深蓝电台.png` 重做 Host 账户窗口：`AccountWindow.xaml` 使用无系统边框窗口、`Assets/login-background.png` 深蓝黄昏塔台背景、ATC 圆标、标题副标题、用户名/密码输入、记住勾选、忘记密码、蓝色主按钮、立即注册链接和白色会话状态条；登录/注册/找回密码三态以链接切换，密码占位符随输入显示/隐藏，窗口按工作区收缩并保留滚动。
- 账号核心逻辑未改（任意用户名注册即登录、离线账号持久化、用户名找回密码、DPAPI 记住登录）；`AccountWindow.xaml.cs` 保留 `AccountClient`、`LoadRememberedLogin`、`UpdateRememberedLogin`、恢复成功清理记住文件；手机/邮箱兼容边界仍在 Core。
- 本地 WPF Host Release **0 警告 0 错误**；账户测试 **10/10**；Host.Core 未改动（最近 357/357）。提交 `23e69dc`、`fe53811` 已推送；CI 运行 [52041371012](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52041371012) 的 Linux/Windows acceptance 结果 Linux acceptance、Windows acceptance 均 success。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。真实 Windows 界面人工验收仍待 PC-16。

## 2026-12-27 · R01.04 当前机场自动识别与项目频率数据加载（离线范围）

- 新增 `HostCurrentAirportWorkspace`（`src/ChineseAiAtc.Host.Core`）：仅使用 `matchStatus == verified-match` 且 `facilityVerificationStatus == verified` 的项目机场；以 5 海里内、10 秒新鲜的本机遥测匹配，歧义（两个候选相距 <1 海里）或非空中高于机场标高 5000 英尺的高空飞越不识别；缺遥测/过期/映射未审核/范围外返回明确状态，不猜测。识别后按项目 `airportRecordId` 从 `frequency-plan.json` 自动加载 6 类席位、所属城市 ACC 扇区和相关交接路线，**不自动选择活动席位或改 COM**。
- 新增 `HostAirportMappingLedgerStore`：优先用户映射账本 `%LOCALAPPDATA%\ChineseAiAtcPro\msfs-airport-mapping.json`，校验失败明确提示并回退内置基线（当前 0/270 已核验，因此不会把候选当已识别机场）；`CurrentAirportWindow` 显示映射来源，`MainWindow` 仪表板与按钮已接入。新增 Host.Core 测试 10 项；本地 Host.Core **357/357**、WPF Host Release **0 警告 0 错误**；提交 `7c97016` 已推送，CI 运行 [52031294848](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52031294848) Linux acceptance、Windows acceptance 均 success。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。仍需 PC-01 审核映射导入与 Windows/MSFS 实机验证。

## 2026-12-27 · R01.04 Bridge 机场清单行步长修复与 PowerShell BOM（PC-01 阻塞修复）

- `sdk/inventory.hpp` 新增 `rowStride()` 与 `decodeAirportInventoryRow`：`InventoryProgress::packet` 按 payload 字节数接受 36/40/41 字节行步长（`rowBytes` 为 36 数据字节，41=36+5 尾部），其余步长整包拒绝；`sdk/bridge.cpp` 的 `inventoryPacket` 改用固定偏移（Ident@0/9 字节、Region@9/3 字节、Lat/Lon/Alt@12/20/28）读取，不再依赖 `sizeof(SIMCONNECT_DATA_FACILITY_AIRPORT)`，修复 MSFS 2024 机场清单 74 包全部被拒的问题。`sdk/inventory_test.cpp` 增加 41/40 步长与偏移解码断言；`sdk/README.md` 同步说明。
- 5 个含中文的 `.ps1`（`installer/build-installer.ps1`、`sdk/scan-airports.ps1`、`sdk/scan-scenery-packages.ps1`、`tools/package_bridge_monitor.ps1`、`tools/update-check.ps1`）补 UTF-8 BOM，修复 Windows PowerShell 5.1 将中文源码按 GBK 误读的问题。
- 本地离线 `g++ -std=c++20 -O2 -Wall -Wextra -Werror -pedantic -I sdk sdk/inventory_test.cpp` 通过；无 MSVC 未本地编译 bridge，由 Windows CI 验证。提交 `27253a0`（CI [51988741570](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51988741570) 两作业 success）、`ad2d21b`（CI [51989203673](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51989203673) 两作业 success）。
- **PC-01 首次电脑验证未通过**（2026-12-27）：清点阶段 `expectedPackets=74, receivedPackets=0, rejectedPackets=74, reason=sdk_timeout`，脚本 `Incomplete inventory packets.`，未进入设施批次；证据 `C:\PC-evidence\PC-01-20261227\`。根因与修复对应，仍需最新 Bridge 复测；电脑验证保持 3/20，完整产品验收 0/44，开发统计不变。

## 2026-12-27 · MOD-39 找回密码、离线账号持久化与记住登录（离线参考）

- `OfflineAccountService` 新增 `accountStorePath`（Host 默认 `%LOCALAPPDATA%\ChineseAiAtcPro\offline-accounts.json`），持久化账号标识、显示名与 PBKDF2-SHA256 盐/哈希（无明文密码）；启动加载、注册/验证/找回成功后原子写回。Username `RecoverAsync` 无需验证码：校验用户名存在与新密码合法后重设、标记已核实并撤销该账号全部会话；未知用户 `AccountNotFound`。手机/邮箱找回仍保留在 Core 边界。
- `AccountWindow` 增加“找回密码”页签（用户名、新密码、确认新密码）与“记住用户名和密码（本机）”选项；`AccountRememberStore` 用 Windows DPAPI（P/Invoke crypt32）加密密码后保存到 `account-remember.json`，下次打开自动填入并勾选；取消勾选登录成功或找回成功后清除；DPAPI 失败不保存并提示；会话令牌仍仅当前窗口内存。`AccountWindow.xaml.cs` 修复“记住”保存失败提示被结果覆盖的问题。
- 新增 `AccountServiceTests.UsernameRecoveryAndAccountStorePersistAcrossRestart`；账户测试 **10/10**；本地 Core **1600/1600**、WPF Host Release **0 警告 0 错误**；Host.Core 未改动（最近 347/347）。提交 `1536a23`，GitHub Actions 运行 [51986957321](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51986957321) 的 Linux/Windows 作业 的 Linux/Windows 作业均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。真实云账号/找回身份校验/短信邮件、DPAPI 记住登录与 Windows PC-16 界面仍待验证。


## 2026-12-27 · MOD-39 统一任意用户名注册登录（离线范围）

- `AccountChannel` 新增 `Username`：任意用户名 1–32 字符（去首尾空白、拒绝控制字符），无需手机号/邮箱/验证码；离线参考服务对用户名注册直接创建已核实账户并自动建立会话，`RegisterAsync` 返回会话，`RequestVerificationCodeAsync`/`VerifyAsync` 返回 `AlreadyVerified`，`RecoverAsync` 不支持离线找回；手机/邮箱旧渠道保留兼容。
- `AccountWindow` 改为“登录 / 注册”两态，仅用户名、密码、显示名（注册）；删除渠道切换、验证码和找回密码页签。`AccountClient.RegisterAsync` 注册成功即保存会话。
- 新增 `AccountServiceTests.UsernameRegistrationIsDirectAndAcceptsArbitraryNames`；本地 Core **1599/1599**、WPF Host Release **0 警告 0 错误**；提交 `8a7587b`，GitHub Actions [51984695494](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51984695494) 的 Linux、Windows 作业均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。

## 2026-12-27 · PC-02 第三次复测通过（电脑验证 3/20）

- PC-02 第三次电脑验证通过：main `3068880` 源码重新构建并 self-contained 发布的 Host（exe 151,552 字节 sha256 `A4960BE185EEF4763031CA843B192CD9B1FFE1D662D9AB233CF06C93BC26EA25`）+ CI 运行 51974766572 的 Bridge（401,920 字节 sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`）；Windows 10 Pro 23H2 22631.6060 x64 网吧环境，.NET 8.0.428，MSFS 1.9.37.0 地面驻停 A321。呼号始终 `ASXGS`；首次连接、断开重连、重载飞行（`flightSequence` 1→2）、重启 Bridge（新 PID，`flightSequence` 回到 1）四阶段 SessionId 全部新建（`108c9354…` → `aa4af365…` → `81b218fb…` → `d7b16652…`），历史存储全部 `Healthy`、错误码为空，无 `SEQUENCE_MISMATCH`。证据为用户上传的 `summary(4).md`、5 张截图与 `state-*.txt`。电脑验证由 **2/20** 变为 **3/20**（PC-19、PC-15、PC-02）；完整产品验收仍 **0/44**。
- 开发统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1。仅执行 PC-02 复测，未重跑 PC-15/PC-19。

## 2026-12-27 · PC-02 第二次未通过（SessionId 复用）与 Host 新会话修复（电脑验证 2/20）

- PC-02 第二次电脑验证未通过（Host main `820b8115`；CI 运行 51974766572 的 Bridge 401,920 字节 sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`；Windows 10 Pro 23H2 22631.6060 x64，.NET 8.0.428，MSFS 1.9.37.0 地面驻停）：呼号修复验证通过（`callsign="ASXGS"`、首次 `sim:user` 创建、断开移除会话），但重连、重载飞行（`flightSequence` 1→2）和重启 Bridge（新 PID、`flightSequence` 重置 1）后复用同一 SessionId `40b51…`，历史 `Degraded / SEQUENCE_MISMATCH`，旧 `sim:user` 未清理/未重建。证据为用户上传的 `summary(3).md`、5 张截图、`state-*.txt` 与 `initial-connect-uia.txt`。电脑验证保持 **2/20**，完整产品验收 **0/44**。
- 修复 `3068880`：`HostFlightAutomationCoordinator.ObserveUserTelemetry` 删除自动 `RecoverSession`，始终 `Admit` 新的 `sim:user` 会话；手动 `RecoverSession` 保留为操作员显式路径；Host.Core 测试断言断开重连后新 SessionId、`flightSequence`/桥进程变化各建新会话。本地 Host.Core **347/347**、WPF Host Release **0 警告 0 错误**；CI 运行 [51977473454](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51977473454) Linux job 160706039718、Windows job 160706039510 均 success。待从最新 main 重新构建自包含 Host 后复测 PC-02。

## 2026-12-26 · PC-02 首次未通过与 Bridge 呼号读取修复（电脑验证 2/20）

- PC-02 首次电脑验证未通过（main `820b8115`；Windows 10 Pro 23H2 22631.6060 x64，MSFS 2024 1.9.37.0 地面驻停）：Host/Bridge 连接、遥测、断线均正常，但 Bridge 输出的 `callsign` 始终为 `null`，`sim:user` 未创建；独立 SimConnect 客户端读回 `ATC ID=ASXGS`。证据 `C:\PC-evidence\PC-02-20261226\`。电脑验证保持 **2/20**，完整产品验收 **0/44**。
- 修复 `eaf5b12`：Bridge 将可选 `ATC ID` STRING32 并入每秒遥测定义，读入 `userCallsign`；保留独立请求兜底，空值不覆盖，仅机型/飞行重置时清空；同步 `sdk/README.md`、`docs/API_REFERENCE.md`。CI 运行 [51974766572](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51974766572) Linux job 160697502399、Windows job 160697502089 均 success；待用该运行 `windows-native-evidence` 的 Bridge 复测。

## 2026-12-26 · PC-15 复测通过（电脑验证 2/20）

- PC-15 用 main `820b8115`（含修复 `5144e4a`）复测通过：Windows 10 Pro 23H2 22631.6060 x64 网吧环境，Host 自包含 .NET 8.0.34；构建 0 警告 0 错误，Host.Core 346/346，Core 1597 通过 + 1 Linux-only 跳过；F1–F5 全通过，F6 按新版指南口径通过（空 `flights` 目录显示 0 条说明；全新无目录显示 1 条 `SOURCE_DIRECTORY_MISSING` 诚实说明）；证据 `C:\PC-evidence\PC-15-20261226-retest\`。电脑验证由 1/20 变为 **2/20**（PC-19、PC-15）；完整产品验收仍 0/44。详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · PC-19 通过、PC-15 首次未通过与 F1–F6 修复

- PC-19 电脑验证通过（代码 `1123faa`，Windows 10 Pro 23H2 22631.6060，Host 自包含 .NET 8.0.34；270/270 机场、1350/1350 标准席位、1620 逻辑席位、1350 通信组、267 城市、267 ACC、1617 有效频率、2964 路线、0 错误/警告、映射 0/270；证据 `C:\PC-evidence\PC-19-20261226\`）；电脑验证 1/20，完整产品验收仍 0/44。
- PC-15 首次电脑验证未通过，F1–F6 记录于 [PC_VERIFICATION.md](PC_VERIFICATION.md)（证据 `C:\PC-evidence\PC-15-20261226\`）：主界面默认窗口操作按钮裁切且无滚动条、功能页摘要与实际入口/接入状态不一致、快捷键冲突失败后分析不刷新且错误文本带参数名、关闭作用域窗口后清空会话选择、航班记录空态显示“1 个问题”。
- 修复提交 `5144e4a`：主机左栏滚动布局与按钮可达（会话区 140 高、交通区 180 高）、功能页摘要对齐实际入口、快捷键失败消息与保留输入分析、操作后保留会话选择、记录空态文案、`tools/detect-environment.ps1` UTF-8 BOM；新增 Host.Core 测试。本地 Host.Core **346/346**、Core **1598/1598**、WPF Host Release **0 警告 0 错误**。GitHub Actions 运行 [51958916797](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51958916797) 的 Linux/Windows 作业均 success；PC-15 仍为 ⚠️ 未通过，需用最新 ZIP 重新在 Windows 上验证。
- 开发统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **1/20**；完整产品验收 **0/44**。

## 2026-12-26 · Bridge 可执行文件更名 ChineseAiAtcBridge（离线范围）

- Bridge 的 SimConnect 应用名改为 `Chinese AI ATC Pro Bridge`，原生输出与全部有效引用统一为 `ChineseAiAtcBridge.exe`：`sdk/bridge.cpp`、`sdk/radio_protocol.hpp`、`sdk/build.ps1`、`sdk/scan-airports.ps1`、`src/ChineseAiAtc.Core/Services/LiveAirportBridgeHost.cs`、`SystemDiagnosticsService.cs`、`src/ChineseAiAtc.Demo/BridgeMonitorCli.cs`、`SystemDiagnosticsCli.cs`、`src/ChineseAiAtc.Host/MainWindow.xaml.cs`、`src/ChineseAiAtc.Host/README.md`、`tools/package_bridge_monitor.ps1`、`tools/review_bridge_report.py`、`tools/ci/windows-acceptance.ps1`、`.circleci/config.yml`、`.circleci/scripts/ci-native-build.ps1` 及 README/PC 指南等。未改 Bridge/无线电通信协议与行为；旧名仅保留在历史文档和拒绝旧名的测试中。
- 新增 Core 测试 `LiveAirportBridgeHostTests.LegacyBridgeFileNameIsRejected`：旧文件名 `YunjiSimConnect.exe` 在构造 `LiveAirportBridgeHost` 时由文件名校验拒绝（`ArgumentException`）。本地 Core **1598/1598**、Host.Core **345/345**、WPF Host Release **0 警告 0 错误**、Demo Release **0 警告 0 错误**、Python `tests/test_review_bridge_report.py` **11/11**；Core 测试工程保留 1 个既有 CS1998 警告。
- 提交 `d7dc426` 已推送；GitHub Actions 运行 [51938653127](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51938653127) 的 Linux acceptance（job 160583918345）与 Windows acceptance（job 160583918617）均 success。
- 清单与统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20；完整产品验收 0/44。更名不改变任何电脑验证边界。

## 2026-12-26 · MOD-40 离线云提供方适配层（离线范围）

- 新增 `src/ChineseAiAtc.Core/Models/CloudProviderAdapterModels.cs` 与 `src/ChineseAiAtc.Core/Services/CloudProviderAdapters.cs`：`ICloudProviderAdapter`、`EvaluationCloudProviderAdapter`、`CloudProviderAdapterCatalog`，从 `CloudServiceEvaluation` 构造只读提供方目录；只映射已声明的短信/邮件能力，`AccountVerified` 须评估标记与 `account-verified` 同时成立，不推断备份/账号/迁移能力。
- 选择评估检查能力、地域、公开价格套餐名、账号资格与操作员确认，未核实或不满足时 fail-closed；成功时的迁移计划为 4 步预览（首步本地保留无需网络），不调用云 API、不执行迁移。
- 新增 `CloudProviderAdapterTests` 9 项；本地 Core **1597/1597**、Host.Core 未改动（最近 345/345）、WPF Host 未改动（最近 Release 0 警告 0 错误）。提交 `722e4af`；GitHub Actions [51912897195](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51912897195) 的 Linux、Windows 作业均 success。
- 清单与统计不变：MOD-40 保持 🔄（真实云账号/API、短信发送与实机未验）；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。电脑操作指引见 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md)。

## 2026-12-26 · MOD-39 R16.09 账户窗口登录界面重设计（离线参考）

- 重设计 `AccountWindow`：左侧品牌区与离线状态提示，右侧登录/注册/找回密码三态切换；会话栏显示当前登录并控制“校验会话/退出登录”可用状态。保持本地离线参考服务，不发送短信/邮件，提示不要输入真实账号密码。
- 本地 WPF Host Release **0 警告 0 错误**；Core/Host.Core 未改动（最近 Core 1588/1588、Host.Core 345/345）。提交 `ddc10f8`；GitHub Actions [51910112927](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51910112927) Linux/Windows 均 success。
- 清单与统计不变：MOD-39/R16.09 保持 ☑️（离线参考范围）；44 模块 17/26/1/0；140 项 72/66/1/1；电脑验证 0/20；完整产品验收 0/44。

## 2026-12-26 · MOD-06/07/08/10 Host 自动化联动控制台（离线范围）

- 新增 `HostAutomationCoordinators` 与 `HostPilotTakeoverFactory.CreateDefaultSet`，共享统一接管与各自动化协调器实例；`HostAutomationConsoleWorkspace` 提供严格 JSON 载荷的 10 个离线操作（联动开关/手动操纵、联动评估、语音引导、进近排序、进近引导、手动复飞、跑道冲突、滑行引导），来源固定 `OperatorConfirmed`。
- 新增 `AutomationConsoleWindow` 与主窗口“自动化联动...”入口；不连接 MSFS/COM，不执行真实联动/语音/渲染；JSON 内容需操作员提供。
- 新增 Host.Core 测试 6 项；本地 Host.Core **345/345**（Core 未改动，最近全量 1588/1588）、WPF Host Release **0 警告 0 错误**。提交 `c013b57`；GitHub Actions [51902491603](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51902491603) Linux/Windows 均 success。
- 清单状态保持：MOD-06/07/08/10 及各子项仍 🔄（离线入口接入，真实/实机待验）；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。

## 2026-12-26 · MOD-30 R14.04 Host ATIS 离线播放入口与快照载入（离线范围）

- 新增 `HostAtisSnapshotJson`：严格读取操作员选择的 ATIS 快照 JSON（未知成员/注释/尾逗号拒绝、≤1 MiB、UTF-8 BOM 兼容），仅解析；有效期、机场一致和版次由 `AtisInformationManager.Sample` 校验。
- 新增 `AtisPlaybackWindow` 与主窗口“ATIS播报...”入口：显示当前 ATIS 版次中英文文本与问题，手动/自动请求经 `HostAtisPlaybackWorkspace` 进入共享音频队列并显示结果与审计；默认适配器如实报告未真实播放。复用共享 `GlobalAudioManager`，不接 MSFS/COM/网络。
- 新增 Host.Core `HostAtisSnapshotJsonTests` 3 项；本地 Host.Core **339/339**（Core 未改动，最近全量 **1588/1588**）、WPF Host Release **0 警告 0 错误**。提交 `6fe3a09`；GitHub Actions [51900436707](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51900436707) 的 Linux、Windows 作业均 success。
- 清单状态：R14.04 与 MOD-30 保持 🔄（真实 TTS/音频播放、语音请求识别与实机验证待 PC-11）；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。

## 2026-12-26 · MOD-19 R03.02 无线电面板手动调谐入口（离线范围）

- 新增 Host.Core `HostRadioTuneRequestBuilder.TryBuild`（COM1/COM2、2 秒新鲜度、可用性、活动/目标 118000–136975 kHz 的 25 kHz 精确步进、同频拒绝；只生成 `HostRadioTuneRequest`，不改频、不代表 Bridge 接受）。
- `RadioPanelWindow` 新增“手动调谐”区域，由操作员显式点击后调用 `LiveAirportBridgeHost.TuneActiveFrequencyAsync` 并经 Bridge TUNE/radioResult 返回接受或拒绝；`MainWindow` 传入 Bridge 监督器并修正预选会话键（`AircraftKey`）。新增 Host.Core 测试 3 项；本地 Host.Core **336/336**（Core 未改动，最近全量 1588/1588）、WPF Host Release **0 警告 0 错误**；提交 `1e104a9`，GitHub Actions [51899198964](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51899198964) 的 Linux、Windows 作业均 success。
- R03.02/MOD-19 保持 🔄（真实 COM、全局快捷键与实机组合待 PC-03/PC-06），V41 为 ☑️ 离线范围；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。

## 2026-12-26 · MOD-08 R04.09 Host 飞行员接管入口接线（离线范围）

- 新增 `HostPilotTakeoverFactory.CreateDefault`：默认把语音雷达引导、自动驾驶联动、进近排序、进近引导、跑道冲突五个既有协调器接入 `HostPilotTakeoverCoordinator`，共享会话工作区与 `GlobalAudioManager`；只组合，不馈入遥测、不产生许可或转频。`MainWindow` 顶部新增“飞行员接管/解除接管”按钮，对所选会话调用统一接管/解除（解除按钮即显式确认），结果写入日志和仪表板；解除不自动重开自动驾驶联动或恢复已撤销语音引导。
- 新增 Host.Core `HostPilotTakeoverFactoryTests` 1 项，覆盖默认五协调器接入、未集成列表为 0、接管生效且无音频入队、未确认解除被拒、确认解除释放。本地 Host.Core **333/333**（Core 未改动，最近全量 **1588/1588**）、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `c4e5107` 已推送；GitHub Actions 运行 [51897591938](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51897591938) 的 Linux acceptance、Windows acceptance 均 success。
- 清单状态：R04.09 与 MOD-08 保持 🔄（补齐 Host 按钮与五协调器默认接入；真实 MSFS 自动驾驶/语音、生产数据与实机接管待 PC-09/PC-10）；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。

## 2026-12-26 · 离线批次：交通展示、账号/AI/豆包/云备份与安装脚本（多模块）

- 提交 `a323667`（MOD-19/MOD-36/MOD-37）：Host Bridge 客户端增加活动频率调谐命令（fixture 验证 TUNE/radioResult，不含界面与真实 COM）；Host 交通展示 `HostTrafficDisplay` 显式呈现完整/部分快照、来源、样本年龄、可读/未知目标与未知 AI 分类，部分快照不可建立会话；Core 增加 `MultiplayerTrafficPresenter` 与能力模型，Host 显示多人能力/可见范围，仅来源明确的才标为联机。新增 Host.Core 测试 5 项、Core 测试 4 项和桥接调谐回归 2 项。
- 提交 `5a8491f`（MOD-32/MOD-40/MOD-41/MOD-42）：新增 Host 离线账户窗口（注册/验证/登录/找回/退出、账号数据隔离）；OpenAI 兼容 HTTP AI 候选提供方（仅候选、确定性校验在外、密钥从环境变量读取、失败回退离线规则，Host 可按 `CHINESE_ATC_AI_*` 环境变量启用）；豆包 v3 协议帧与 STT/TTS 客户端（真实授权/音频待验）；可选云备份（复制航班 JSONL 到操作员指定/同步目录、保留份数、恢复、Host 窗口，不接云服务 API）；单 Windows 安装脚本（Inno Setup 生成 `Chinese-AI-ATC-Pro-Setup.exe`、环境检测、更新清单校验、卸载清理，未在 Windows 构建/实测）。
- 本地验证：Core **1588/1588**、Host.Core **332/332**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 清单更新：V01、R16.02、R16.03、R04.03、R15.08 置 ☑️（离线范围）；MOD-32、MOD-37 转 ☑️；MOD-36、MOD-42 转 🔄（R04.02 因桥接不提供可信 AI/对象分类保持 🔄；MOD-42 五项因未在 Windows 构建实测保持 🔄）。统计：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1（仅 R16.13 未开始）；电脑验证 0/20（新增 PC-20），完整产品验收 0/44。
- 提交 CI：`a323667` 的运行 [51882701069](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51882701069) 与 `5a8491f` 的运行 [51887324986](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51887324986) 的 Linux acceptance、Windows acceptance 均 success。
- 下一项：原清单的离线可写代码已补齐，剩余均需 Windows/MSFS 2024、真实 COM/音频、真实豆包或外部服务验证，按 [PC_VERIFICATION.md](PC_VERIFICATION.md) 逐项完成（当前 0/20）。

## 2026-12-26 · MOD-04 R17.04 从已确认飞行计划激活离线放行状态（Host 接入）

- `HostRouteReleaseCoordinator` 新增 `ActivatePlanFiles` / `ActivatePlan`：用 `SimBriefRoutePlanBuilder` 把当前会话已确认的 `SimBriefPlanResult` 规范化为 `RoutePlan`，仅完整计划才进入 `RouteReleaseGate.Activate`；起降机场项目编号、导航版本与离/进近席位由操作员提供（机场目录未保存可离线映射的模拟器标识），审核包原字节与独立 SHA-256 仍须提供；失败保留旧快照并返回问题码。导航身份仍未验证，不接 COM/AtcSession，不发出许可或转频。
- `RoutePreviewWindow` 新增“当前计划放行”页，沿用“放行 / 改航”页的审核包与 SHA；`MainWindow` 与 `CoverageWindow` 把当前会话的 `ActiveFlightPlan.Plan` 传入窗口。`HostChecklistAircraftLinkWorkspace` 修正 1 处既有 CS8619 可空警告，Host.Core 构建 0 警告。
- `HostRouteReleaseCoordinatorTests` 新增 3 项（从 OFP 成功发布并核对航段/审核包 SHA、缺计划或审核包拒绝且不发布、文件入口读取审核包并在失败时保留旧状态）；本地 Core **1558/1558**、Host.Core **326/326**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `9e63ab9` 已推送；GitHub Actions 运行 [51870619481](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51870619481) 的 Linux acceptance、Windows acceptance 均 success。
- R17.04 与 MOD-04 保持 🔄：剩余完整航路点/扇区解析、真实计划与 COM/MSFS 实机验证。按追踪矩阵重新统计：44 模块 ☑️15/🔄25/⚠️1/☐3；140 追踪项 ☑️67/🔄62/⚠️1/☐10（此前记录的 15/23/1/5 与 67/53/1/19 有误，本次按矩阵行逐项重算）；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-26 · MOD-19 V19 复诵与转频独立配置及六种组合（离线范围）

- V19 原离线实现（提交 `833a878`）此前缺少 CI 证据；新增 2 项 Core 回归：修改复诵或转频其中一项模式不改变另一配置，非法转频模式拒绝且保持当前模式。既有 `HandoffTransferModeTests` 覆盖六种复诵/转频组合、三种人工授权触发、自动/人工确认、取消与阶段变化清理、无待交接和重复授权拒绝。
- 本地 Core **1558/1558**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `833a878`（原离线实现）与 `f252c39`（补充回归）均在 main；GitHub Actions 运行 [51866834121](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51866834121) 的 Linux acceptance、Windows acceptance 均 success。
- 将 V19 置为 ☑️（离线范围）；MOD-19 保持 ⚠️：R03.01、R03.02、R03.05–R03.07 的真实 COM 调谐/席位切换、系统级点击与快捷键、驾驶舱手调与实机组合验证仍未完成（PC-06/LIVE-01）。统计：44 模块 ☑️15/🔄23/⚠️1/☐5；140 追踪项 ☑️67/🔄53/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：继续按清单复核剩余开发项的可离线子范围；Windows/MSFS 2024、真实 COM、音频与外部服务项继续挂起，不因等待而虚构完成。

## 2026-12-26 · MOD-04 R17.04 SimBrief OFP 航路规范化（离线子范围）

- 新增 `SimBriefRoutePlanBuilder`（`src/ChineseAiAtc.Core/Services/SimBriefRoutePlanBuilder.cs`）：把已接受的操作员 OFP 计划规范化为 `RoutePlan` 与 `RouteWaypointClaim`，不声称导航身份已验证；校验起降机场非同一、项目机场编号与导航版本、离站/进近席位成对（均合法时保留，缺一即报错）。优先使用 navlog 航点，缺失时使用结构化航路航段；SID/STAR 未展开时显式报告 `ROUTE_PROCEDURE_NOT_EXPANDED` 且不猜测程序航点；重复同名航点按出现顺序加 `#2`/`#3` 序号，避免把重复点误认为同一位置；结构化航路的限制 token（如 `F350`）只绑定到 From/To 精确匹配的航段并作为 `AltitudeBandId`，未匹配/多匹配/冲突逐项报告；坐标缺失、只有一维或越界时置空并报告，不自造值。断链、自环、空/非法航点、航点不足等均 fail-closed 返回无计划。
- 新增 Core `SimBriefRoutePlanBuilderTests` 7 项（重复航点与坐标、限制绑定精确航段、无 navlog 的结构化航路、限制与席位、非法输入、断链/自环、单点/坐标不全）；本地 Core **1556/1556**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `5ac5806` 已推送；GitHub Actions 运行 [51864599813](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51864599813) 的 Linux acceptance、Windows acceptance 均 success。
- R17.04 与 MOD-04 保持 🔄：本次补充 OFP 航路规范化为 RoutePlan/航点声明；完整航路点/扇区解析、实际飞行计划接入、真实 COM 与实机验收仍待完成。统计不变：44 模块 ☑️15/🔄23/⚠️1/☐5；140 追踪项 ☑️66/🔄54/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：继续按清单复核剩余开发项的可离线子范围；Windows/MSFS 2024、真实 COM、音频与外部服务项继续挂起，不因等待而虚构完成。


## 2026-12-26 · MOD-21 R09.01 检查单机模联动与换机重验（离线范围）

- 新增 `HostChecklistAircraftLinkWorkspace`：操作员显式声明 Bridge 机模标题到 4 类检查单模板的联动（`checklist-aircraft-links.json`，schema v1，最多 100 条，128 KiB 上限，严格 JSON，原子保存，失败回滚），不根据标题猜测类别。
- 新增 `HostChecklistAircraftLinkTracker`，按 Bridge 进程实例、连接代次与标题检测身份变化/失效；`CopilotChecklistSession.RevalidateForAircraftChange` 与 Host 包装重验会清空全部确认并回到航前，有联动时应用声明类别，无联动或身份缺失时保留当前类别并等待人工确认。
- `CopilotChecklistWindow` 增加机模身份/联动状态、绑定/解除按钮与 1 秒身份轮询；`MainWindow` 传入 Bridge 监督器；自动读项仍只入统一音频队列，不自动确认。
- 新增 Core 1 项、Host.Core 4 项回归；本地 Core **1549/1549**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `e028029`；GitHub Actions 运行 [51862144608](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51862144608) 的 Linux acceptance、Windows acceptance 均 success。
- R09.01 置 ☑️（离线范围）；MOD-21 置 ☑️（离线范围；R09.02 自动播报、R09.03 手动操作及逐项确认、R09.05 着陆构型提醒均已 ☑️）。真实机模探测、各机型专属程序内容、真实 TTS/音频、Windows 人工交互与 MSFS 2024 实机仍属 PC-13。统计：44 模块 ☑️15/🔄23/⚠️1/☐5；140 追踪项 ☑️66/🔄54/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-26 · MOD-06 R04.01 Host 自机飞行条（离线范围）

- 新增 `HostOwnshipStripWorkspace`：读取最新 Bridge 遥测并映射为 `OwnshipObservation`，调用 Core `OwnshipFlightStripAssembler` 处理节流、新鲜度与缺测；无效遥测保留旧观测，缺呼号不伪造，`Clear` 回到 Missing。
- `MainWindow` 遥测更新时推进飞行条并在会话切换时清空；`RouteMapWindow` 显示自机飞行条、缺测与问题。只读离线，不接 MSFS/COM/网络。
- 新增 Host.Core `HostOwnshipStripWorkspaceTests` 4 项；本地 Core **1548/1548**、Host.Core **319/319**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `d46147c`；GitHub Actions [51860731827](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51860731827) Linux acceptance、Windows acceptance 均 success。
- R04.01 置为 ☑️（离线范围）；MOD-06 保持 🔄。统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️65/🔄55/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-26 · MOD-01 R01.10 Host 离线许可审核预览（离线子范围）

- 新增 `HostClearanceReviewWorkspace`：读取操作员选择的请求 JSON（2 MiB 上限、拒绝未知成员），按显式的呼号/机场/席位/阶段/意图与证据输入调用真实 `OperationalClearanceGate`；缺省 policy 不信任任何观测，METAR 必须可解析并同时提供观测时间；审核结果只表示可提交管制员复核，不是已发出许可，不接 MSFS/COM/网络。
- 新增 WPF `ClearanceReviewWindow` 与主窗口“许可审核...”入口，只读显示审核结果、失败原因与证据快照；不改变现有会话、电台或航班记录。
- 新增 Host.Core `HostClearanceReviewWorkspaceTests` 7 项；本地 Core **1548/1548**、Host.Core **315/315**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `57a7b26` 已推送；GitHub Actions 运行 [51859522146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51859522146) 的 Linux acceptance、Windows acceptance 均 success。
- R01.10 与 MOD-01 保持 🔄：本次只补 Host 离线审核预览；生产证据提供器、Host 真实流程接线、MSFS 2024 飞行执行报告与实机验收仍未完成。统计不变：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️64/🔄56/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单继续复核剩余可离线子项（不得把实机门槛等同于整个条目不可离线）；真实 Windows/MSFS 2024、COM、音频与外部服务项继续挂起。

## 2026-12-26 · MOD-19 R03.03 驾驶舱手调检测（离线范围）

- 新增 `CockpitManualTuningDetector` 与 `CockpitManualTuningModels`：比较同一 COM 的连续 `RadioState`，支持调用方传入预期的活动/备用频率；未匹配预期的频率变化返回 `ManualChange`，匹配预期返回 `ExpectedChange`，不可用/缺测重置基线，时间戳不晚于上次的观测返回 `StaleObservation` 且不更新基线。检测器不调谐电台、不取消命令或改变会话；调用方命中后停止自动流程、重新读取设备并转人工确认。
- `HostRadioPanelWorkspace.ObserveTelemetry` 在解析 Bridge 遥测后对 COM1/COM2 运行检测，手调命中写入面板 `Issues`；`ClearTelemetry`、基线与不可用状态清除提示。面板仍只读，不连接真实 COM/音频。
- 新增 Core `CockpitManualTuningDetectorTests` 9 项、Host.Core `HostRadioPanelWorkspaceTests` 1 项；本地 Core **1548/1548**、Host.Core **308/308**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `bdc43b0` 已推送；GitHub Actions 运行 [51858133566](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51858133566) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R03.03 置为 ☑️（离线范围）；MOD-19 保持 ⚠️（R03.04 真实主备读回及实机手调、自动流程撤权与六种组合仍待 PC-03/LIVE-01/02 验证）。统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️64/🔄56/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单复核剩余开发项的可离线子范围；安装/发布（R16.13）、云备份（R16.06/R16.07）、真实来源（R16.04）、交通与联机（R04.02/R16.02/R16.03/R04.03）及实机/语音项当前依赖 Windows、MSFS 2024、外部服务或真实设备，按电脑验证清单挂起，不因等待而虚构完成。

## 2026-12-26 · MOD-43 R16.08 安全退出、凭据与会话文件清理（离线范围）

- 新增 `HostSafeExitService`：在应用数据目录写入 `active-session.json` 会话标记（schema v1，含进程编号与进程启动时间）；正常退出删除标记；网吧模式退出时只删除应用自有凭据与账号文件（`simbrief-authorization.json`、`simbrief-settings.json`、`doubao-stt-settings.json`、`doubao-tts-settings.json`）和会话文件（`processed-events.jsonl`、`flight-identities.jsonl`、`history/`、`flights/`），保留非敏感偏好（音频、机模档案、回读设置等）。删除前拒绝重解析点并校验路径位于应用数据目录内；有任何删除失败或非空残目录时报问题并保留标记，下次启动重试。
- 异常退出恢复：`RecoverPreviousSession` 在启动阶段、历史/航班存储创建前调用；若标记进程已死亡则按标记或当前 `session-policy.json` 的网吧模式清理，若进程仍存活则保留标记不清理；无效标记只报告、不删文件。`MainWindow` 增加“网吧模式（退出时清理凭据与会话文件）”复选框并持久化策略，`OnClosed` 在停采集、释放 Bridge 监控后调用 `CompleteSession`。
- 新增 `HostSafeExitServiceTests` 9 项；本地 Core **1539/1539**、Host.Core **307/307**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `230c278` 已推送；GitHub Actions 运行 [51856831909](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51856831909) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R16.08 置为 ☑️（离线范围）；MOD-43 由 ☐ 调整为 🔄（R16.13 发布打包、兼容矩阵与验收记录未完成，真实 Windows/网吧环境验证未做）。统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️63/🔄57/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：复核剩余离线可做项（MOD-19 / R03.03 驾驶舱手调检测可评估离线检测子范围；R16.13/R16.06/R16.07 安装打包与 R16.04 真实来源、R04.02/R16.02/R16.03 交通、R04.03 联机等仍依赖 Windows/MSFS/外部环境）。

## 2026-12-26 · MOD-09 R05.01 独立机场地图离线渲染（离线范围）

- 新增 `HostAirportMapWorkspace`：读取操作员选择的机场地图请求 JSON（严格 JSON、2 MiB 上限、拒绝重复属性与未知成员），按可信来源、同一机场、UTC 30 秒新鲜度、要素集合完整与唯一要素 ID 调用 `AirportMapService.BuildMapView`；评估时间默认取主机 UTC，也可显式提供 UTC 快照时间；不可靠几何要素保留但缺坐标，不绘制在 (0,0)。
- 新增 WPF `AirportMapWindow` 与主窗口“机场地图...”入口：调用上述工作区，按东向/北向 mm 在 Canvas 绘制可靠点要素，支持跑道/滑行道/机坪/机位图层开关，并列出图层说明、要素清单、未绘制要素与问题；不连接 MSFS、COM 或实时交通。
- `AirportMapService` 的地图说明不再声称“WPF 真渲染未接”，改为“供独立地图窗口渲染，不代表实时模拟器数据”。
- 新增 `HostAirportMapWorkspaceTests` 5 项；本地 Core **1539/1539**、Host.Core **298/298**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `51c552c` 已推送；GitHub Actions 运行 [51854879532](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51854879532) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R05.01 置为 ☑️（离线范围）；MOD-09 保持 🔄（R05.02/R05.03/R05.05/R05.09 的实时设施证据与实机验证未完成）。统计：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️62/🔄57/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-43 / R16.08 安全退出与凭据/会话文件清理的离线可验证部分；随后复核剩余项。

## 2026-12-26 · MOD-04 R17.04 Host 离线放行/改航状态入口（离线子范围）

- 新增 `HostRouteReleaseCoordinator`：按会话键为每条离线飞行持有独立 `RouteReleaseGate`，用严格 JSON 解析路线、以审核包原字节校验独立 SHA-256，支持首次激活、锚点改航和取消待处理改航；失败保留当前生效快照并返回稳定错误码。
- `RoutePreviewWindow` 增加“放行 / 改航”页（审核包与 SHA、当前放行状态、改航锚点/航点/席位、取消待处理改航），`MainWindow` 与 `CoverageWindow` 共享协调器并按当前会话 ID 隔离；窗口仍只做离线状态操作，不接 COM/MSFS/AtcSession，不生成 ATC 许可或转频。
- 新增 Host.Core `HostRouteReleaseCoordinatorTests` 6 项；本地 Core **1539/1539**、Host.Core **293/293**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `11b94c7` 已推送；GitHub Actions 运行 [51853620585](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51853620585) 的 Linux acceptance、Windows acceptance 均 success。
- R17.04 与 MOD-04 保持 🔄：本次补充 Host 离线放行/改航状态入口，完整航路点/扇区解析、实际飞行计划接入、真实 COM 与实机验收仍待完成；统计不变（44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️61/🔄58/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44）。

## 2026-12-25 · MOD-41 R16.05 仪表板与功能页（离线范围）

- 新增 `DesktopShellModels` 与 `MainDashboardService`：固定仪表板合成连接、当前席位、收发、电台与人工接管状态，缺失/过期/等待转频显式标注并对问题去重；内置计划与导航、机场与雷达、机组与客舱、语音、记录与回放、账户与更新、诊断七个功能页目录，标明可用/部分可用/不可用；不编造遥测、不强制登录。
- `MainWindow` 增加顶部固定仪表板与“功能页...”入口，`ModulePagesWindow` 将页面动作路由到现有桌面入口；账户与更新、机场与雷达等未接入部分明确标注；不连接真实 COM/音频、不注册全局快捷键。
- 新增 Core `MainDashboardServiceTests` 6 项；本地 Core **1539/1539**、Host.Core **287/287**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `901e4d0` 已推送；GitHub Actions 运行 [51787605701](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51787605701) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R16.05 置为 ☑️（离线范围）；MOD-41 置为 ☑️（离线范围）。统计：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️61/🔄58/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-41 V41 无线电面板与快捷键冲突检查（离线范围）

- 新增 `RadioPanelModels` 与 `RadioPanelService`（含 `RadioPanelShortcutAnalyzer`）：构建只读无线电面板快照（COM1/COM2 主备频率、可用/过期/缺测、模拟器与面板发射选择、席位/联系状态、待确认复诵、最近发送结果）；缺失或过期数据显式标注，不猜测或调谐频率。
- 新增 `HostRadioPanelWorkspace`、`BridgeRadioTelemetryParser`、`HostRadioPanelShortcutStore` 与 Host “无线电面板...”只读窗口；`MainWindow` 从 Bridge 遥测解析频率与发射电台并在断连时清除；PTT/复诵/转频快捷键可保存，无效键和复诵/转频同键冲突在保存前拒绝；不注册全局快捷键、不接真实 COM/音频。
- 新增 Core `RadioPanelServiceTests` 7 项、Host.Core `HostRadioPanelWorkspaceTests` 7 项；本地 Core **1533/1533**、Host.Core **287/287**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `f32a5b7` 已推送；GitHub Actions 运行 [51783851057](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51783851057) 的 Linux acceptance、Windows acceptance 均 success。
- 将 V41 置为 ☑️（离线范围）；R16.05 保持 ☐；MOD-41 由 ☐ 调整为 🔄（仅 V41 离线部分完成，R16.05 未开始）。统计：44 模块 ☑️13/🔄24/⚠️1/☐6；140 追踪项 ☑️60/🔄59/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-35 R06.04/R16.01 离线航线地图与 Host 显示（离线范围）

- 新增 `src/ChineseAiAtc.Core/Models/RouteMapModels.cs` 与 `src/ChineseAiAtc.Core/Services/RouteMapService.cs`：按计划版本与航点序号推进航段进度，计划线、实际轨迹、自机与已核实进度保持独立图层；缺少坐标的航点不猜测、不跨缺口连线；位置过期时自机标记失效并停更进度；不跳到后续同名航点；改版重置进度但保留已飞轨迹。
- Host 增加只读“航线地图...”窗口 `RouteMapWindow`（Canvas 投影、分层绘制、提示与进度文本、每秒刷新），`MainWindow` 从 Bridge 遥测写入 `FlightTrackRecorder`，`HostSessionWorkspace.GetActiveFlightPlan` 提供活动计划；入口不连接 MSFS/COM、不修改飞行或电台状态。
- 新增 `RouteMapServiceTests` 7 项与 `HostFlightPlanTests.ActiveFlightPlanAccessorReturnsActivatedPlanOnly` 1 项；本地 Core **1526/1526**、Host.Core **280/280**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `82f657b` 已推送；GitHub Actions 运行 [51780774618](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51780774618) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R06.04、R16.01 置为 ☑️（离线范围）；MOD-35 置为 ☑️（离线核心与 Host 只读显示；真实 MSFS 计划/遥测接入与 Windows 地图人工操作、实机验证仍属 PC-09）。统计：44 模块 ☑️13/🔄23/⚠️1/☐7；140 追踪项 ☑️59/🔄60/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-39 R16.09 手机及邮箱注册登录、验证与找回（离线账号边界）

- 新增 `AccountModels`、`AccountValidation`、`IAccountService`、`OfflineAccountService`、`AccountSessionVault`（`IAccountSessionVault`、`InMemoryAccountSessionVault`、`AccountScopedDataStore`）和 `AccountClient`。离线参考服务管理验证码有效期（10 分钟）、60 秒重发冷却、最多 5 次尝试、PBKDF2-SHA256（100000 次、32 字节、随机盐）凭据、30 天会话以及退出/找回会话撤销；手机号与邮箱分别注册、验证、登录和找回，重复提交返回明确状态。
- 客户端只保存最小会话信息（令牌不含密码），会话仅保存在进程内存 vault；切换账号与离线退出清空 `AccountScopedDataStore`；离线退出返回 `SignedOutLocally` 并保持本地基础管制；服务不可达返回 `ServiceUnavailable` 且不丢弃当前会话；账号云特性状态通过 `CloudServiceContinuity` 上报。
- `AccountServiceTests` 8 项覆盖：手机注册/验证/登录/退出、冷却/过期/尝试上限、邮箱找回与会话撤销、输入/未知会话、跨账号数据隔离与离线退出、离线退出标记云不可用、服务不可达保留本地 ATC、会话过期。本地 Core **1519/1519**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `7a49114` 已推送；GitHub Actions 运行 [51771978541](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51771978541) 两个作业 success。R16.09、MOD-39 置为 ☑️（离线范围）；真实云账号/短信/邮件、OS 受保护持久化会话、账号界面与 Windows 实机验证仍属电脑验证，不能据此判完整产品验收。
- 统计：44 模块 ☑️12/🔄24/⚠️1/☐7；140 追踪项 ☑️57/🔄62/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-40 R16.10 国内云成本记录与 R16.12 云故障本地管制边界（离线范围）

- 新增 `CloudServiceEvaluation`/`CloudServiceProvider`/`CloudServiceFreeTier`/`CloudServicePrice`/`CloudServiceEvaluationSource`、`CloudServiceEvaluationValidator` 与 `CloudServiceEvaluationJson`，配套 [data/cloud-service-evaluation.json](../data/cloud-service-evaluation.json) 和 [schema](../data/cloud-service-evaluation.schema.json)。记录腾讯云与阿里云国内短信（验证码/通知）公开套餐价、阶梯价、免费额度条件、来源和抓取日期；未登录供应商账号、未开通服务、未核对实名/企业认证资格与账号实际报价，记录仅作候选资料，不选定供应商。腾讯云首次开通个人认证 100 条/企业认证 200 条国内验证码/通知短信、3 个月有效；阿里云“100 条免费短信”仅限中国境外，不计入国内免费额度；CloudBase 短信/邮箱额度未取得可核实明细。
- 新增 `CloudServiceContinuity`：账号、短信验证、云备份、语音合成四类可选云特性独立报告；`LocalBasicAtcAvailable` 恒为 true；未知/故障状态不可用，可用状态清除故障；不发起网络调用。
- 测试：Core `CloudServiceEvaluationTests` 8 项、`CloudServiceContinuityTests` 5 项；Host.Core `CloudOutageLocalAtcTests` 2 项（全部云特性故障时本地 ATC 仍处理报文，恢复不改变会话状态）。本地 Core **1511/1511**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `f795dda`、`4a4b873`、`60c0c46` 已推送；GitHub Actions 运行 [#51757846741](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51757846741) 两个作业 success，运行 [#51758815874](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51758815874)（`60c0c46`）两个作业 success。
- 将 R16.10、R16.12 置为 ☑️（离线范围）；MOD-40 保持 🔄（R16.09 未完成；真实云账号/短信/云备份、实际账户资格与 Windows 实机未验）。统计：44 模块 ☑️11/🔄25/⚠️1/☐7；140 追踪项 ☑️56/🔄63/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-40 R16.10 国内云成本记录与 R16.12 云故障本地管制边界（离线范围）

- 新增 `CloudServiceEvaluation`/`CloudServiceProvider`/`CloudServiceFreeTier`/`CloudServicePrice`/`CloudServiceEvaluationSource`、`CloudServiceEvaluationValidator` 与 `CloudServiceEvaluationJson`，配套 [data/cloud-service-evaluation.json](../data/cloud-service-evaluation.json) 和 [schema](../data/cloud-service-evaluation.schema.json)。记录腾讯云与阿里云国内短信（验证码/通知）公开套餐价、阶梯价、免费额度条件、来源和抓取日期；未登录供应商账号、未开通服务、未核对实名/企业认证资格与账号实际报价，记录仅作候选资料，不选定供应商。腾讯云首次开通个人认证 100 条/企业认证 200 条国内验证码/通知短信、3 个月有效；阿里云“100 条免费短信”仅限中国境外，不计入国内免费额度；CloudBase 短信/邮箱额度未取得可核实明细。
- 新增 `CloudServiceContinuity`：账号、短信验证、云备份、语音合成四类可选云特性独立报告；`LocalBasicAtcAvailable` 恒为 true；未知/故障状态不可用，可用状态清除故障；不发起网络调用。
- 测试：Core `CloudServiceEvaluationTests` 8 项、`CloudServiceContinuityTests` 5 项；Host.Core `CloudOutageLocalAtcTests` 2 项（全部云特性故障时本地 ATC 仍处理报文，恢复不改变会话状态）。本地 Core **1511/1511**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `f795dda`、`4a4b873`、`60c0c46` 已推送；GitHub Actions 运行 [#51757846741](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51757846741) 两个作业 success，运行 [#51758815874](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51758815874)（`60c0c46`）两个作业 success。
- 将 R16.10、R16.12 置为 ☑️（离线范围）；MOD-40 保持 🔄（R16.09 未完成；真实云账号/短信/云备份、实际账户资格与 Windows 实机未验）。统计：44 模块 ☑️11/🔄25/⚠️1/☐7；140 追踪项 ☑️56/🔄63/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-20 全国航司呼号目录与识别（离线范围；R10.02 仍 🔄）

- `AirlineCallsignCatalog` 由 10 家扩展为 54 家国内公共运输承运人（2026-10 公开航司清单口径）：新增北京航空（BJN/CA，京华，AIR JINGHUA）与中航货运航空（CCO/ZY，远望，AVIC CARGO），移除国航内蒙古（CNM，蒙元/MENGYUAN）；每条记录含中文名、中文简称、中文无线电台呼号、英文名、ICAO、IATA、英文无线电呼号、经交叉核对的英文别名与来源。ICAO、中文名、中文呼号和英文无线电呼号全目录唯一。
- `AirlineCallsign` 增加 `RadioAliases` 与 `Source`；目录增加 `FindAllByIataCode` 返回全部同码航司（CA 4 家：CCA/CCD/BJN/CAO；CZ 2 家：CSN/CSG），IATA 仍不参与语音呼号解析。`AtcIntentParser`、`TryResolveCallsign`/`TryNormalizeCallsign` 与 `AirlineCallsignReadout` 覆盖 54 家，保留前导零与尾字母读法。
- 更新 `AtcAirlineAndRouteRecognitionTests`：目录数 54，ICAO/中文名/中文呼号/英文无线电呼号唯一、字段完整且来源非空；CA/CZ 的 `FindAllByIataCode` 冲突结果、别名（Shanghai Air/China United/Bo Hai/Shunfeng/浪花）、CNM 不存在、BJN/CCO 识别与中英文读法。本地 Core **1498/1498**、Host.Core **277/277**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `f2a96da` 已推送；GitHub Actions 运行 [#51753147964](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51753147964) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R10.01、R10.03、R10.04、R10.05 置为 ☑️（离线范围）；R10.02 保持 🔄（54 家已用 FAA JO 7340.2P、CAAC 公告与公开航司清单交叉核对，逐家最终核实与真实语音/发音验收未完成）；MOD-20 保持 🔄。统计：44 模块 ☑️11/🔄24/⚠️1/☐8；140 追踪项 ☑️54/🔄65/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-34 R15.05–R15.07 Host 着陆分析入口（离线范围）

- 新增 `HostLandingAnalysisWorkspace` 与 WPF `LandingAnalysisWindow`，主窗口增加“着陆分析...”入口；只读分析操作员选择的着陆请求 JSON（采样、跑道几何、气象与评分规则取自文件）；`Samples` 为空时按 `FlightId` 从本机航班记录的 `StatusObserved` 事件构造样本，无空地状态的观测不参与。未记录的姿态、构型等保持缺测，不连接 MSFS/COM，不修改飞行或电台状态。
- 报告展示飞行/呼号/机型/机场跑道/跑道几何/气象、问题与缺测、每次接地的全部指标、弹跳/再次着陆、评分与规则、复飞；请求过大、损坏、缺少时间策略或归档检索问题都显式报告，不生成未经验证的合格结论。本机航班记录只有高度、空速/地速、航向、垂速、位置与空地状态，因此俯仰/坡度/构型等仍标注为缺测。
- 新增 5 项 `HostLandingAnalysisWorkspaceTests`（指标与缺测、匹配规则与缺测规则、非法请求、超大请求、本机航班记录补样本）；本地 Core **1475/1475**、Host.Core **277/277**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `c997cab` 已推送；GitHub Actions 运行 [#51739517735](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51739517735) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R15.05、R15.06、R15.07 置为 ☑️（离线范围）；MOD-34 置为 ☑️；真实 MSFS/COM、真实天气/机型/跑道规则数据、Windows 桌面人工操作与实机验证仍属电脑验证。统计：44 模块 ☑️11/🔄24/⚠️1/☐8；140 追踪项 ☑️50/🔄69/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-13 R06.02 Host 手动计划草稿航点级编辑（离线范围）

- `HostManualRouteWorkspace` 新增 `PreviewInsertWaypoint`、`PreviewReplaceWaypoint`、`PreviewRemoveWaypoint`、`PreviewMoveWaypoint`，复用 `ManualRouteDraftEditor` 生成整版差异审阅；位置、标签或入向航路不合法时直接拒绝，旧基线返回 `null`，原草稿不变。
- WPF `ManualRouteWindow` 新增航点级编辑区（插入、替换、删除、上移、下移）；操作只预览差异，仍需对整版差异明确确认后才替换当前草稿。首航点入向航路、越界位置和空标签在界面层拦截。
- 新增 4 项 `HostManualRouteWorkspaceTests`：插入/替换/删除/上下移动与整版差异、非法位置/标签/航路与旧基线拒绝、删除最后航点后通过整版审阅。本地 Core **1475/1475**、Host.Core **272/272**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `8e71022` 已推送；GitHub Actions 运行 [#51737687152](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51737687152) 的 Linux acceptance、Windows acceptance 均 success。
- 将 **R06.02** 置为 ☑️（原清单范围：手动输入航路和航点；桌面人工操作与真实导航数据仍属电脑验证）；MOD-13 置为 ☑️；不解析真实导航、不激活计划、不连接 MSFS/COM；统计：44 模块 ☑️10/🔄25/⚠️1/☐8；140 追踪项 ☑️47/🔄72/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-32 R15.01 Host 自动飞行事件记录（离线范围）

- 用户启动飞行记录后，`HostCrewEventRecorder` 在 `FlightStarted`/`FlightEnded` 生命周期内按飞行 ID 写入状态、阶段、航线、管制回复、复诵核对和席位/频率变化；仍复用 `FlightRecorder` 校验与 JSONL 写入，不推断缺失值，记录失败不阻断基础管制。
- `MainWindow` 在 Bridge 遥测（约 1 秒节流状态、捕获阶段/航线事件）、已处理报文（管制事件和席位变化）与 `ReadbackWindow.Verify`（复诵事件）处调用自动记录器；`HostSessionWorkspace.GetLatestCompletedHandoff` 仅提供已完成交接记录用于频率/电台。WPF 入口为“飞行事件...”。不包含真实 COM 调谐、真实音频或 MSFS 实机。
- 生命周期回归与自动事件测试：`HostCrewEventRecorderTests` 覆盖状态/航向归一、阶段、航线、管制、复诵、转频、错误飞行 ID 忽略及结束写入；本地 Core **1475/1475**、Host.Core **268/268**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `8287b9b` 已推送；GitHub Actions 运行 [#51732013814](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51732013814) 的 Linux acceptance、Windows acceptance 均 success。
- 将 **R15.01** 置为 ☑️（离线范围）；MOD-32 保持 🔄（R15.08 可选云备份、真实 MSFS/COM 与实机验证待做）；统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️46/🔄73/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-28 R13.02/R13.03/R13.08 离线完成审计

- 基于 `GlobalAudioQueue`/`GlobalAudioManager` 与 Host 控制台的既有实现和回归，确认优先级调度、安全关键抢占需宿主确认停止、同逻辑通道互斥、跨通道并行和安全提示优先在离线范围内完成；Host 控制台可启动通道、确认停止和触发抢占。
- 本地 Core **1475/1475**、Host.Core **267/267**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `0c9f824`，GitHub Actions 运行 [#51716937146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51716937146) 成功；前置 `2be0f97` 的 [#51698586790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51698586790) 成功。
- R13.02、R13.03、R13.08 置为 ☑️（离线范围）；R13.04 仍 🔄（片段续播/真实音频待验），MOD-28 保持 🔄。统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️45/🔄74/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-27 R13.01 全角色共享队列与 Host 管制回复消费者（离线子范围）

- `HostAudioPlaybackWorkspace.EnqueueControllerReply` 将已处理管制回复以 `AtcController`、`High`、原语言、取消策略加入统一队列；`MainWindow` 在会话处理后调用，入队失败仅记录日志。新增 2 项 Host.Core 回归。
- 本地 Core **1475/1475**、Host.Core **267/267**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 CS1998 警告）。提交 `0c9f824`；GitHub Actions 运行 [#51716937146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51716937146) 成功。
- 将 R13.01 置为 ☑️（离线范围）；MOD-27 保持 🔄；真实 TTS/物理音频与系统级告警源未验证。统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️42/🔄77/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-21 R09.02 自动播报（离线子范围）

- `HostCopilotChecklistWorkspace` 接入可选 `GlobalAudioManager`、`AutoReadEnabled` 与 `LastAudioMessage`：切换类别/阶段、确认、重置、复飞后自动将读项文本入统一队列，读取不自动确认；显式读取始终可入队，阶段完成/替换提示时移除旧待播。
- WPF `CopilotChecklistWindow` 增加自动读项开关、初始读取与入队状态显示；主窗口传入共享音频管理器。仅离线队列/文本，无真实 TTS、物理音频或模拟器联动。
- 新增 Host.Core 4 项回归；本地 Core **1475/1475**、Host.Core **265/265**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 CS1998 警告）。
- 提交 `e366d77` 已推送；GitHub Actions 运行 [#51712984118](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51712984118) 已成功（Linux acceptance、Windows acceptance 均 success）。
- R09.02 进入 ☑️（离线子范围）；R09.01 仍 🔄、MOD-21 保持 🔄；真实 TTS/音频、Windows 人工交互与 MSFS 2024 实机待验；电脑验证 0/19。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️41/🔄78/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-32 R15.02 副驾驶与客舱事件记录 Host 接入（离线范围）

- 新增 `HostCrewEventRecorder`：用户启动记录后按飞行 ID 将副驾驶检查单和客舱广播事件经 `FlightRecorder` 写入；飞行 ID 不匹配、对应开关关闭或记录失败时返回 null，不补造时间戳或阶段。
- 新增 `HostCrewEventSettingsStore`（`crew-event-settings.json`）、WPF `CrewEventRecordingWindow` 和主窗口“机组事件记录...”入口；`HostCabinAnnouncementWorkspace` 上报已接受的广播开始，`CopilotChecklistWindow` 上报检查单读项/确认。不接真实语音、MSFS/COM。
- 新增 Host.Core 6 项 `HostCrewEventRecorderTests` 与 2 项客舱广播开始事件测试；本地 Core **1475/1475**、Host.Core **261/261**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 CS1998 警告）。
- 提交 `1d0848e` 已推送；GitHub Actions 运行 [#51710723285](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51710723285) 已成功（Linux acceptance、Windows acceptance 均 success）。
- R15.02 进入 ☑️（离线范围），MOD-32 保持 🔄；统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️40/🔄79/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-27 R13.07 手动暂停恢复与播放历史 Host 接入（离线子范围）

- `GlobalAudioManager` 新增只读 `PendingRequests`，返回待播请求快照副本。新增 `HostAudioPlaybackWorkspace` 封装共享管理器的开始下一条、暂停、恢复、完成、失败、取消、移除待播与清除历史，并提供活动播报/待播/历史快照。
- 新增 WPF `AudioPlaybackWindow` 与主窗口“音频控制台...”入口：支持创建不同角色/优先级/通道的离线演示请求，手动暂停/恢复/完成/失败/取消活动播报，显示待播请求与内存播放历史并清理。仅驱动逻辑状态机，不合成语音、不打开声卡，不声称真实音频已暂停或播放。
- 新增 Core 1 项、Host.Core 3 项回归；本地 Core **1475/1475**、Host.Core **251/251**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- 提交 `91e9fe8` 已推送；GitHub Actions 运行 [#51697004713](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51697004713) 已成功（Linux acceptance、Windows acceptance 均 success）。R13.07 进入 ☑️，MOD-27 保持 🔄；真实音频暂停/恢复、真实播放历史采集、Windows 人工交互与 MSFS 2024 实机仍待电脑验证（0/19）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️38/🔄81/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-27 R13.06 分角色音频设置接入统一队列（离线子范围）

- `GlobalAudioManager` 新增 `GlobalAudioSettings?` 构造参数与只读 `Settings`；入队时按当前角色配置生成 `AudioRequest.Synthesis` 的音色/音量/语速/风格快照，并把默认输出通道写入请求；显式通道优先，已入队请求不随后续设置变化。
- Host 主窗口在构造共享音频管理器前加载角色音频设置，并把设置窗口的修改作用于后续入队请求；四个离线广播工作区共享该管理器。未接真实 TTS、试听、物理输出或模拟器。
- 新增 Core 5 项回归；本地 Core **1474/1474**、Host.Core **248/248**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 CS1998 警告）。R13.06/MOD-27 保持 🔄，真实音频与电脑验证 0/19 不变。
- 提交 `0c3434b` 已推送；GitHub Actions 运行 [#51694879843](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51694879843) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️37/🔄82/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-26 R12.06 目的地介绍（离线子范围）

- 新增 `DestinationIntroductionModels`、`DestinationIntroductionLibrary`、`DestinationIntroductionService`：进近前仅 Descent 窗口、目的地明确且本航班未播时加入乘务长介绍；统一队列的已开始信号记为本航班已播；进入 Approach 撤销未播内容；同一会话内目的地变化、复飞不重置；新会话按新航班；缺文案跳过。只读项目原创 5 个目的地城市/地标文案，不抓取外部数据。
- 新增 `HostDestinationIntroductionWorkspace`、WPF `DestinationIntroductionWindow` 和主窗口“目的地介绍...”入口；按飞机隔离并订阅阶段/计划变化；不接真实 TTS/音频或模拟器。
- 本地 Core **1469/1469**、Host.Core **248/248**、Python **11/11**、WPF Host Release **0 警告 0 错误**（保留既有 CS1998 警告）。
- R12.06 进入 ☑️，MOD-26 转为 ☑️；真实 TTS/音频、真实首帧检测、Windows 人工交互和 MSFS 2024 实机仍待电脑验证。
- 提交 `bf4b0d8` 已推送；GitHub Actions 运行 [#51689298241](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51689298241) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️37/🔄82/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-25 R12.02–R12.04 送餐广播（离线子范围）

- 新增 `MealServiceModels`、`MealServiceSession`、`MealServiceText`：巡航自动/手动开始送餐，三类内容入队，手动/颠簸/安全暂停与原因清除，结束终止及下一航班重置；安全暂停未清除前禁止手动恢复，暂停/安全事件使用对应音频优先级并取消未播内容，全部经乘务员角色进入统一队列，仅入队不播放。
- 新增 `HostMealServiceWorkspace`、WPF `MealServiceWindow` 和主窗口“送餐广播...”入口，按飞机隔离并订阅已接受阶段变化；不接真实 TTS/音频、真实颠簸/安全源或模拟器。
- 本地 Core **1461/1461**、Host.Core **245/245**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R12.02、R12.03、R12.04 进入 ☑️，MOD-25 转为 ☑️；真实 TTS/音频、真实事件源、Windows 人工交互和 MSFS 2024 实机仍待电脑验证。
- 提交 `8288cf5` 已推送；GitHub Actions 运行 [#51685348274](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51685348274) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️8/🔄26/⚠️1/☐9；140 追踪项 ☑️36/🔄82/⚠️1/☐21；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-24 R12.01/R12.05/V24 AI 客舱广播（离线子范围）

- 新增 `CabinAnnouncementModels`、`CabinAnnouncementText`、`CabinAnnouncementService`：阶段自动映射欢迎/安全须知/空中服务/到达准备，支持中文/英文/双语；双语按乘务长与乘务员角色生成 4 个片段，单片段活动。手动开始、暂停/恢复/停止/重播、中断/恢复；手动与自动共享状态并去重，阶段切换清除旧广播。只入统一 `GlobalAudioManager`，不合成或播放音频。
- 新增 `HostCabinAnnouncementWorkspace`、WPF `CabinAnnouncementWindow` 和主窗口“客舱广播...”入口；与机长广播共享音频管理器；窗口可演示入队/播报状态，不接真实 TTS/音频或模拟器。
- 本地：Core **1453/1453**、Host.Core **238/238**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R12.01、R12.05、V24 进入 ☑️，MOD-24 转为 ☑️；真实 TTS/音色合成、真实音频输出、全局音频优先级/中断联动、Windows 人工交互与 MSFS 2024 实机验收仍待电脑验证，电脑验证 0/19。
- 提交 `80ae63a` 已推送；GitHub Actions 运行 [#51683164060](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51683164060) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️7/🔄26/⚠️1/☐10；140 追踪项 ☑️33/🔄82/⚠️1/☐24；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-23 R11.01–R11.05 AI 机长广播（离线子范围）

- 新增 Core `CaptainAnnouncementModels`、`CaptainAnnouncementService`、`CaptainAnnouncementText`：阶段驱动自动入队、手动当前阶段/暂停/恢复/停止/重播、中英双语、Captain 角色，以及需要核实输入的延误/颠簸/备降场景；自动与手动去重，场景失效后清空旧内容；只向统一音频队列入队，不合成/播放真实音频。
- 新增 `HostCaptainAnnouncementWorkspace`、WPF `CaptainAnnouncementWindow` 和主窗口“机长广播...”入口；主窗口持有工作区并在关闭时释放，因此工作区存在期间阶段广播自动入队。窗口显示队列/活动状态和手动控制，不接真实 TTS/音频。
- 本地：Core **1446/1446**、Host.Core **232/232**、Python **11/11**、WPF Host Release **0 警告 0 错误**（C# 测试工程保留既有 CS1998 警告）。
- R11.01–R11.05 进入 ☑️，MOD-23 转为 ☑️；真实 TTS/音色合成与音频输出、全局音频优先级/中断联动、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证，电脑验证 0/19。
- 提交 `f59abbe` 已推送；GitHub Actions 运行 [#51677589674](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51677589674) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️6/🔄26/⚠️1/☐11；140 追踪项 ☑️30/🔄82/⚠️1/☐27；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-22 R09.04/R09.06 起飞性能与构型文字播报（离线子范围）

- 新增 Core `TakeoffPerformanceModels`、`TakeoffPerformanceValidator`、`TakeoffCalloutEngine`、`TakeoffCalloutFormatter`：只接受飞行员手动输入的性能数据，校验 V 速度范围/顺序、单位和飞行员确认；缺 V 值跳过对应播报；V1/VR 地面穿越、抬轮、V2、正上升率（≥300 英尺/分钟）、起落架/襟翼变化按起飞尝试去重；中止、新尝试和结束航班会清除旧状态。只有文字事件，不推断性能数据、不读取模拟器、不播放音频。
- 新增 `HostTakeoffPerformanceWorkspace`、WPF `TakeoffPerformanceWindow` 和主窗口“性能播报...”入口；窗口手动输入性能/遥测并显示文字历史。已验证机型性能数据适配器未实现。
- 本地：Core **1436/1436**、Host.Core **228/228**、Python **11/11**、WPF Host Release **0 警告 0 错误**（C# 测试工程保留既有 CS1998 警告）。提交 `99f93b6` 已推送；GitHub Actions 运行 [#51674376780](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51674376780) 已成功（Linux acceptance、Windows acceptance 均 success）。
- R09.04、R09.06 进入 ☑️，MOD-22 转为 ☑️；真实 MSFS/COM 遥测、真实音频、经验证的机型性能数据、Windows 人工交互和实机验收仍待电脑验证，电脑验证 0/19。
- 统计：44 模块 ☑️5/🔄26/⚠️1/☐12；140 追踪项 ☑️25/🔄82/⚠️1/☐32；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-21 R09.03/R09.05 Host 检查单窗口与手动确认（离线子范围）

- 新增 `HostCopilotChecklistWorkspace` 和 WPF `CopilotChecklistWindow`，主窗口增加“检查单...”入口；支持 4 类机型、10 阶段、读取/人工确认、重置阶段、报告复飞、阶段前后切换、逐项状态与着陆构型提醒显示。
- 本地：Core **1430/1430**、Host.Core **223/223**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `e08d5b4` 已推送；GitHub Actions 运行 [#51672817089](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51672817089) 已成功（Linux acceptance、Windows acceptance 均 success）。
- R09.03、R09.05 进入 ☑️；R09.01 仍 🔄、R09.02 仍 ☐。无模拟器遥测、真实音频/TTS、机模联动或实机验收。
- 统计：44 模块 ☑️4/🔄26/⚠️1/☐13；140 追踪项 ☑️23/🔄82/⚠️1/☐34；电脑验证 0/19；完整产品验收 0/44。

## 2026-12-25 · MOD-21 R09.01/R09.03/R09.05 离线检查单引擎（离线子范围）

- 新增 `CopilotChecklistModels`、`CopilotChecklistLibrary`、`CopilotChecklistSession`：4 类机型 × 10 阶段原创通用检查单（160 项）；读取不自动确认，允许手动确认；阶段回退清空后…49760 tokens truncated…呼号、身份变化、完整/不完整缺席、重置后不复用）以及 Host 重复 token 拒绝测试。Core 735/735、Host 18/18、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告。
- 当时尚未将交通 token 映射到 `AtcSessionManager` 会话；同日后续已新增操作员显式交通会话准入（见下一节），仍未进行实机验证；代码提交 [96581d4](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/96581d40239e29fcec75141d9090621c39ff978e) 的 [CircleCI](https://app.circleci.com/workflow/7c1d1771-04ac-4013-80b0-a134dba3bfef) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；CircleCI 已以 UBSan 编译并运行 portable 交通测试。R01.04 / MOD-01 保持 🔄，44 模块与 140 追踪项统计不变。


## 2026-12-22 · MOD-01 / R01.04 · 交通目标会话准入与缺席清理

- Host.Core 新增 `BridgeTrafficSessionTracker`：只接受完整交通快照中的目标，要求目标属于该快照、呼号有效和操作员指定初始席位；会话键为 `sim:traffic:{processInstance:N}:{trafficToken}`。
- 完整交通快照缺少目标或 Bridge 进程变化时移除跟踪器拥有的会话；不完整或空观测不退休；不会重建操作员手动移除的会话；不会清理同名外部会话。
- 同呼号不同 token 建立两个独立会话；按呼号路由返回 `AmbiguousCallsign`，按稳定键路由才会处理目标会话。
- WPF Host 增加交通目标列表、初始席位选择和“建立会话”按钮；只展示当前完整交通快照；在进程变化、连接断开、飞行/机型变化和窗口关闭时清理交通会话。
- 仍不自动为交通目标建立会话，初始席位由操作员选择；跨进程持久会话、自动准入策略、遥测状态更新和真实 MSFS 2024 验证未完成。
- 本地 Core 735/735、Host 25/25、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告；代码提交 [5131de4](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5131de4a05138604ac78ecbedb8581a796b54a38) 的 [CircleCI](https://app.circleci.com/workflow/d4d96ad1-f96b-4fba-9bc5-3d8e8e9a4a2a) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success。未运行真实 MSFS 2024。
- R01.04 / MOD-01 保持 🔄，44 模块与 140 追踪项统计不变。


## 2026-12-22 · MOD-01 / R01.09 · Host 本地历史接入与查询窗口

- 用户选择按清单继续离线开发后，本轮推进 R01.09 的 Host/UI 集成；未依赖 MSFS、Windows 或外部服务凭据。
- `HostSessionWorkspace` 新增可选事件日志 sink，只注入之后通过 `AddAircraft` 创建的会话；已有管理器会话不自动改接新 sink。`AtcSessionSummary` 新增事件持久化状态和错误码，WPF 所选会话详情显示该状态。
- 新增 `HostHistoryWorkspace`，封装本地目录的会话列表、通话搜索、复诵历史读取和整会话 JSONL 导出。默认目录 `%LOCALAPPDATA%\ChineseAiAtcPro\history`，不写云端。
- WPF Host 新增“通话历史...”窗口：查询条件含会话、呼号、内容关键词、管制席位；通话页自动加载最近最多 500 条记录；复诵页按所选会话加载；导出会重新校验整份会话并写出 JSONL。目录初始化失败时 Host 继续以内存模式运行，会话详情显示降级及错误码。
- 新增 4 项 Host 测试：跨重启的会话持久化与通话搜索/导出、文件路径故障时持久化降级但不阻塞 ATC、复诵生命周期读取、导出目标必须位于历史目录之外并生成可重新校验的日志。本地 Core 735/735、Host 29/29、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告。
- 尚未完成：WPF 历史窗口人工运行验收、记录保留/清理策略、静态加密、云备份、历史会话恢复、界面日期范围筛选和最终产品 UI。R01.09 / MOD-01 继续 🔄，44 模块和 140 追踪项统计不变；代码提交 [cd8c859](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cd8c859688b5d41a74999cd4045bdfd9f8e6be7d) 的 [CircleCI](https://app.circleci.com/workflow/b604d06f-71d0-40f4-af8b-c5c1e8865c5f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。


## 2026-12-22 · MOD-01 / R01.01 · 可配置英文确定性通话模式（离线）

- `AtcPhraseologyLanguage` 提供中文/English 两种输出语言。`AtcResponseEngine` 默认中文，可为九个 Core 意图输出英文管制回复，并对冲突/越界字段请求澄清；起飞/着陆等安全语义仍是“非许可、需验证”。
- `AtcSession` 支持构造时指定语言和 `SetPhraseologyLanguage`；后续 `ProcessPilotMessage`、待复诵分发和纠错文本使用所选语言，已有历史不改写。`AtcSessionManager` 可切换全部活动会话，`AtcSessionSummary` 暴露语言。
- `ReadbackDispatchCoordinator`、`ReadbackCorrectionBuilder` 输出英文复诵文本/纠错文本与英文状态消息，并在结果中携带语言；中文默认输出和行为保持不变。`AtcIntentParser` 增加英文跑道后缀和高度字段识别，以支持生成英文复诵的闭环核对。
- WPF Host 顶栏增加全局“通话语言”选择器；切换会更新当前会话，后续手动、Bridge 本机和交通目标会话沿用当前语言；所选会话详情显示语言。英文模式仅影响后续确定性管制回复、复诵/纠错文本，历史记录和已存事件不改写。
- 新增 23 项 Core 测试，覆盖默认中文、七个席位英文称谓、九意图英文安全文本、英文冲突字段澄清、英文复诵字段解析、英文复诵文本与核对闭环、英文纠错、会话/管理器语言切换和非法语言拒绝；Host 新增 1 项语言切换测试。
- 本地 Core 758/758、Host 30/30、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告、0 错误。
- 尚未完成：完整英文 UI、Core 状态/错误文本、无线电交接诊断文本、AI 候选对话、STT/TTS 播放、WPF 人工运行验收和真实 MSFS 2024 验证。R01.01 / MOD-01 保持 🔄，44 模块和 140 追踪项统计不变；代码提交 [349c03a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/349c03ace571dd6ba03c1ce7978ca3253a724d49) 的 [CircleCI](https://app.circleci.com/workflow/9c3d93a8-5a78-446b-98ce-b7356bcdfd4c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。


## 2026-12-22 · MOD-18 / V18 · 复诵播报生命周期（离线 Core）

- 新增 `ReadbackPlaybackStatus`、`ReadbackPlaybackOperationStatus`、`ReadbackPlaybackResult`。`AtcSession` 新增 `StartReadbackPlayback`、`CompleteReadbackPlayback`、`FailReadbackPlayback`、`CancelReadbackPlayback`；播报 ID 唯一，同一会话同时只有一个活动播报，旧 ID 不能影响新播报。
- 播报开始要求当前待复诵指令与 ReadyToSpeak 分发文本匹配；完成播报不置复诵正确、不清理待复诵指令。失败/取消保留待复诵指令，仍阻止交接；新待复诵指令自动取消活动播报。播报消息按会话语言输出中/英文。
- 新增四个播报事件类型和 `ReadbackPlaybackStatus` 事件字段；`ReadReadbackHistory` 纳入播报事件；Host 历史窗口能显示这些事件。事件日志 schemaVersion 升至 3，读取器兼容 1、2、3；新增 schemaVersion 2 兼容测试。
- 新增 8 项 Core 播报生命周期测试（开始/完成/重复/错误 ID、失败后重试、取消与交接阻断、新指令替换、无分发拒绝、中英文消息、JSONL 持久化）和 1 项 schema v2 兼容测试。
- 本地 Core 767/767、Host 30/30、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告、0 错误。
- 未接入实际 TTS/音频播放器、Host 播报操作或自动播报联动；V18 从 ☐ 进入 🔄。44 模块仍为 0/9/1/34；140 追踪项改为 ☑️ 0、🔄 31、⚠️ 1、☐ 108（完成/开发中/待处理/未开始）。代码提交 [f743e1d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f743e1d91af4cbcba5b6c2f0e06bb5e4e24595c3) 的 [CircleCI](https://app.circleci.com/workflow/b6f61e91-add4-4138-b2a0-97cb45f961c0) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。


## 2026-12-22 · MOD-01 / R01.03 · 航司与英文航路识别（离线）

- `AtcRequest` 新增 `ReportedAirline`。当前解析器对现有 10 家中文航司的 20 个别名/全称进行规范化映射；冲突呼号、拉丁呼号和飞机快照回退均不猜测航司。
- 英文路线提取增加英文停止边界（maintain/altitude/heading/speed/runway、ready for departure、request pushback/taxi/takeoff/landing 等），避免无逗号消息中把后续字段吞入航路。
- 新增 20 条航司别名数据行及 6 个英文/冲突/回退测试，共 26 项 Core 测试。本地 Core 793/793、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- 航司代码（ICAO/IATA）、英文名称、读音、呼号规则和完整国内航司库仍归 R10 / MOD-20；Host 当前不展示 ReportedAirline。R01.03 / MOD-01 保持 🔄，产品统计不变：44 模块 0/9/1/34，140 追踪项 0/31/1/108。代码提交 [58cb330](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/58cb330cebf45a5990e15bb18738395db54d997a) 的 [CircleCI](https://app.circleci.com/workflow/757c1e6b-484b-408e-8ac8-1bcfacf65be7) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.01 · 全角色共享音频队列（离线 Core）

- 新增 `AudioRole`、`AudioRequest`、`AudioQueueEnqueueResult` 和线程安全的 `GlobalAudioQueue`。队列对所有角色使用同一个 FIFO 队列，覆盖 ATC、副驾驶、机长、乘务长、客舱乘务员、系统警报，并预留 ATIS 与试听角色。
- 入队校验角色、语言、请求编号及文本长度；拒绝仍在队列中的重复请求编号；`TryDequeue`、`Snapshot`、`Clear` 均通过锁保护，Snapshot 返回副本。请求编号上限 128 字符，文本上限 4096 字符。
- 未实现语音合成/实际播放、优先级/抢占、过期、分角色音色音量、暂停/恢复和播放历史；Host、语音适配器和 V18 播报状态机尚未消费此队列。
- 新增 4 项 Core 队列测试，覆盖全部角色共享 FIFO、重复编号、边界/非法请求、Snapshot/Clear 与出队。Windows 核心回归过滤器增加最近的语言、航司、播报和队列测试类。
- 本地 Core 797/797、Host 30/30、Python 报告 11/11、WPF Host Release 构建 0 警告、0 错误；代码提交 [58c31de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/58c31de9ad9f5e4d278471febab4b262e6c5fed9) 的 [CircleCI](https://app.circleci.com/workflow/6acee239-66df-4a7c-9662-70fa6fbc64c2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已运行扩展后的 Core 回归（含最近语言、航司、播报和队列测试类）并构建 Host。MOD-27 由 ☐ 进入 🔄、R13.01 进入 🔄；44 模块统计变为 ☑️ 0、🔄 10、⚠️ 1、☐ 33；140 追踪项变为 ☑️ 0、🔄 32、⚠️ 1、☐ 107。


## 2026-12-22 · MOD-28 / R13.02、R13.05、R13.08 · 音频优先级与过期（离线 Core）

- `AudioRequest` 新增 `AudioPriority` 和可选 `ExpiresAtUtc`。`GlobalAudioQueue` 从 FIFO 队列升级为按优先级降序、同级 FIFO 的共享队列；安全关键请求在队列排序上先于普通客舱广播。
- `TryDequeue(next, nowUtc?)` 先丢弃到期或过期请求，再返回最高优先级且最旧的请求；`PruneExpired` 可单独清理过期项。过期项不论优先级都不会在有效窗口之后被取出。过期时间必须为有效 UTC，否则拒绝入队。
- 仍未实现活动播放抢占、同通道设备锁定、恢复/取消策略、分角色音色音量、暂停/恢复和播放历史；Host/语音适配器尚未消费队列。
- 新增 3 项测试，覆盖优先级与同级 FIFO、过期清理和取队首前清理，并扩展非法优先级/过期时间校验。本地 Core 800/800、Host 30/30、Python 报告 11/11 通过，WPF Host Release 构建 0 警告、0 错误。
- MOD-28 从 ☐ 进入 🔄；R13.02、R13.05、R13.08 进入 🔄；R13.03/R13.04 仍未开始。44 模块 0/11/1/32；140 追踪项 0/35/1/104；产品完成数仍为 0。代码提交 [d3dc998](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d3dc99801e1cec3cba43e5a66038a42fe31fd06a) 的 [CircleCI](https://app.circleci.com/workflow/87814b4d-fbf1-461e-8570-70d18a025163) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioQueueTests 并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-28 / R13.03、R13.04 · 活动播报与单输出防重叠（离线 Core）

- 新增 `GlobalAudioManager`、`AudioPlayback`、`AudioPlaybackResult`、`AudioPlaybackOperationStatus`。管理器复用 `GlobalAudioQueue`，只允许一个活动播报；`TryStartNext` 在活动期间返回 `PlaybackAlreadyActive`。
- 活动播报必须使用准确 playbackId 完成/失败/取消；错误 ID 不影响当前活动播报。释放后需要显式再次开始下一条，不自动连播。队列的优先级/过期规则在开始前生效。
- 当前为单一逻辑输出的全局串行，不是按通道并发；没有活动抢占、暂停/恢复、播放历史、分角色音色音量，Host/语音适配器尚未消费。
- 新增 4 项管理测试，覆盖单活动防重叠、准确 ID 完成/失败/取消、优先级/过期跳过与非法操作；Windows 核心回归过滤器新增 GlobalAudioManagerTests。
- 本地 Core 804/804、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- 产品统计：44 模块 0/11/1/32；140 追踪项 0/37/1/102（R13.03、R13.04 进入 🔄，R13.07 仍未开始）；产品完成数仍为 0。代码提交 [fd06a8c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/fd06a8c68463f0405b8dfe1168c87c582820633e) 的 [CircleCI](https://app.circleci.com/workflow/00a6ff83-b922-4e2b-b8c4-f99b77ed90be) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests 并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-28 / R13.02、R13.04、R13.08 · 音频抢占与停止确认（离线 Core）

- AudioRequest 新增 AudioInterruptionPolicy（Cancel/Restart）；队列新增 TryPeek；管理器的活动 ID 与待播队列 ID 共同参与编号占用。
- GlobalAudioManager 在当前活动播报存在严格更高优先级待播请求时返回 InterruptionRequired；宿主必须先物理停止当前播报并调用 ConfirmStopped，随后显式 TryStartNext 才能开始下一条。重复 TryStartNext 返回 WaitingForStopConfirmation；低/同优先级不抢占。
- ConfirmStopped 只接受当前活动 ID，并按策略丢弃或重新排队整段请求；没有片段级恢复、PTT、物理停止验证、通道并发、分角色音色音量、暂停/恢复或播放历史。
- 新增 5 项测试：队首 peek（含过期清理）、抢占前停止确认、Restart 重新排队、同/低优先级不抢占、无停止请求时拒绝确认。本地 Core 809/809、Host 30/30、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- R13.02/R13.04/R13.08 保持 🔄，产品完成仍为 0；统计不变：44 模块 0/11/1/32，140 追踪项 0/37/1/102。代码提交 [3dd505c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3dd505cc7105a10616ccc384b0a40730f0d41272) 的 [CircleCI](https://app.circleci.com/workflow/28cf3738-6019-4087-9105-8dc4e1696ad9) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests/GlobalAudioQueueTests 并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.07 · 手动暂停/恢复与播放历史（离线 Core）

- GlobalAudioManager 新增 PausePlayback、ResumePlayback、IsActivePlaybackPaused、PlaybackHistory 和 ClearPlaybackHistory。暂停/恢复必须匹配当前活动 ID；暂停保留活动槽，TryStartNext 返回 PlaybackPaused；抢占停止确认待处理时拒绝暂停/恢复。
- 完成、失败、取消和停止确认会清除暂停状态并把终态尝试写入内存历史；历史最多 1024 条，包含请求、开始/结束 UTC、状态和消息，按终态顺序返回副本。暂停/恢复不单独占历史条目；历史不持久化，不代表物理音频已播放。
- 新增 4 项管理器测试：暂停/恢复准确 ID 与活动槽保持、暂停态抢占、终态历史与时间戳/清理、历史上限。本地 Core 813/813、Host 30/30、Python 报告 11/11 通过，WPF Host Release 构建 0 警告、0 错误。
- R13.07 从 ☐ 进入 🔄；产品完成仍为 0；44 模块 0/11/1/32，140 追踪项 0/38/1/101。代码提交 [f511e82](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f511e8207d0e105bf281e2b84fd21a14798d649f) 的 [CircleCI](https://app.circleci.com/workflow/f052e67f-effa-4d22-9a40-5f7d618ceeb5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests 并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.06 · 分角色音频设置（离线 Core）

- 新增 GlobalAudioSettings、AudioRoleProfile、AudioSettingsUpdateStatus/Result。八个角色（含 ATIS/试听）均有内存配置；默认音色/样式未分配、音量 80、语速 1.0。
- UpdateProfile 校验角色、音量、有限语速、音色 ID（<=128）和样式（<=64）；裁剪文本、空白归一为 null；非法输入不改变已有配置。支持 GetProfile、Snapshot、Reset。
- 未实现授权音色列表、供应商支持/额度状态、语言分支音色、通道映射、Host 设置界面、持久化或 TTS 消费；设置中的 VoiceId 只是调用方提供的字符串，不代表已授权或可用。
- 新增 5 项 Core 测试，覆盖默认值、文本归一、边界值、非法值不修改和 Reset。本地 Core 818/818、Host 30/30、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- R13.06 从 ☐ 进入 🔄；产品完成数仍为 0；44 模块 0/11/1/32，140 追踪项 0/39/1/100。代码提交 [f974596](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f974596fc09e47d251183d97e2e1e648289c24ea) 的 [CircleCI](https://app.circleci.com/workflow/a40b602d-8b2c-448a-8190-aa171914899f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioSettingsTests 并构建 Host。未运行 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.06 · 分角色音频设置的 Host 界面与本地保存（离线 Host）

- 新增 HostAudioSettingsWorkspace，默认文件 `%LOCALAPPDATA%\ChineseAiAtcPro\audio-settings.json`；带版本号 JSON、原子写入、读取/保存异常处理，缺失使用默认，损坏/超大/版本不支持/无效角色项告警并保留默认或有效项。
- WPF 新增“音频设置...”窗口与 MainWindow 入口，支持八个角色的 VoiceId、音量、语速、风格编辑、应用保存和全部恢复默认；界面明确提示当前语音服务未接入、不能试听、Voice ID 不验证供应商授权。
- 新增 4 项 Host.Core 测试，覆盖缺失文件默认值、保存/重开加载、损坏 JSON 回退和无效角色项跳过。Host.Core 34/34、Core 818/818、Python 11/11、WPF Host Release 构建 0 警告、0 错误。
- 未实现实际 TTS、Provider 语音列表、通道映射、Host 播放控制/音频历史窗口或实机验证；R13.06 保持 🔄，产品完成仍为 0；产品统计不变：44 模块 0/11/1/32，140 追踪项 0/39/1/100。代码提交 [284ed3b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/284ed3b62208e0fd1a8b03bfd53c43ddc1dfce75) 的 [CircleCI](https://app.circleci.com/workflow/373a7ac4-df6d-4459-87a8-d7d4b93bd444) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.06 · 中英文分支音色配置（离线 Host/Core）

- AudioRoleProfile 增加 ChineseVoiceId/EnglishVoiceId 可选字段；GlobalAudioSettings.GetEffectiveVoiceId(role, language) 按语言覆盖回退到默认 VoiceId。UpdateProfile 校验并裁剪三个音色字段，空白归一为 null。
- WPF 音频设置窗口增加中文/English Voice ID 输入，并与默认 VoiceId 一起保存到原有本地 JSON；缺失新增字段的旧文件仍可读取。
- 新增 1 项 Core 测试，覆盖语言覆盖、默认回退和无效角色/未配置情况；Host 往返测试验证三个音色字段。Core 819/819、Host 34/34、Python 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- 仍未接入授权音色、Provider 状态、通道映射或实际 TTS；R13.06 保持 🔄，产品完成仍为 0；统计不变：44 模块 0/11/1/32，140 追踪项 0/39/1/100。代码提交 [022d3bd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/022d3bd52d98a47466f8ddffa7eaf6b533eeff0c) 的 [CircleCI](https://app.circleci.com/workflow/38fc0ccc-b341-43be-8768-2563a5acedd5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


## 2026-12-22 · MOD-28 / R13.03 · 逻辑输出通道与按通道播放（离线 Core）

- AudioRequest 增加 OutputChannel；GlobalAudioQueue 支持通道化试看/出队并按通道清理过期项。GlobalAudioManager 改为每通道至多一个活动播报，默认通道保留原兼容 API，并新增 TryStartNextForChannel、ActivePlaybackForChannel、ActivePlaybacks 和按通道停止/暂停查询。
- 不同通道可并行播放，同通道仍禁止重叠；抢占、暂停/恢复、停止确认和结束操作按准确 playbackId 定位通道。通道是逻辑标识，调用方负责将其映射到互不相同的物理输出；角色通道设置和 Host/TTS 物理输出版定未实现。
- 新增 4 项 Core 测试：通道内优先级和通道名归一、跨通道并行且同通道互斥、抢占仅作用于同通道、重启后保持原通道。Core 823/823、Host 34/34、Python 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- R13.03 继续 🔄；产品完成仍为 0；统计不变：44 模块 0/11/1/32，140 追踪项 0/39/1/100。代码提交 [44237b0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/44237b05174352e62abcdbcbaf592879af883919) 的 [CircleCI](https://app.circleci.com/workflow/cc3ac58e-9f18-4c17-93e6-f979e13719af) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests/GlobalAudioQueueTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-27 / R13.06 · 分角色输出通道配置（离线 Host/Core）

- AudioRoleProfile 增加 OutputChannel 可选字段；GlobalAudioSettings 验证长度/裁剪/空白归一，默认 null 表示管理器默认通道。WPF 音频设置窗口增加输出通道输入并保存到本地 JSON；旧文件兼容。
- 区域仍是逻辑通道配置：GlobalAudioManager 不读取角色设置，Host/TTS 尚未把角色通道复制到请求或绑定到物理设备。没有实际音频、设备断线检测或 Provider 验证。
- 扩展 Core 设置测试和 Host 持久化往返测试；Core 823/823、Host 34/34、Python 11/11、WPF 构建 0 警告、0 错误。
- R13.06 继续 🔄，产品完成仍为 0；统计不变：44 模块 0/11/1/32，140 追踪项 0/39/1/100。代码提交 [7955286](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/795528641a68134e75082462faab1fcce37b7eee) 的 [CircleCI](https://app.circleci.com/workflow/e70d41d5-fe2e-4282-bbf4-c15e7e07bd8c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.01、R10.02、R10.05 · 初始航司呼号目录（离线 Core）

- 新增 AirlineCallsignCatalog（十家航司：中国国际航空、中国东方航空、中国南方航空、海南航空、四川航空、厦门航空、深圳航空、山东航空、春秋航空、吉祥航空）及中英文名称、ICAO/IATA、英文无线电呼号。
- AtcIntentParser 将通过已知 3 字 ICAO 前缀的拉丁呼号映射到规范中文航司名；IATA 二字码前缀不作为语音呼号映射，未知 3 字码不猜测航司。解析器既有中文别名的行为保持不变。
- 尚未实现完整全国航司库、英文无线电名称识别、中英文读法、航班数字读法与匹配、发音和完整核实；R10.03/R10.04 未开始。MOD-20 与 R10.01/R10.02/R10.05 进入 🔄。
- 本地 Core 834/834、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- 产品完成仍为 0；统计变为模块 ☑️ 0、🔄 12、⚠️ 1、☐ 31；追踪项 ☑️ 0、🔄 42、⚠️ 1、☐ 97。代码提交 [00a233d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/00a233dbbaf02b38dc471d5d4b4d19e3a200da0b) 的 [CircleCI](https://app.circleci.com/workflow/624725f5-11fd-43a5-8c01-7c55bde44825) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.05 · 英文无线电呼号识别（离线 Core）

- AtcIntentParser 通过目录的英文 RadioCallsign 识别十家航司的英文口头呼号并映射规范中文航司名；英文名称匹配覆盖包含 AIR 子串的拉丁呼号误匹配（Xiamen/Shenzhen Air），不引入冲突。
- 仍不实现中文/English 读法输出、航班数字读法与匹配、别名到会话呼号的规范化或完整官方核实；R10.03/R10.04 保持未开始。
- 新增 10 个 DataRow 测试；本地 Core 844/844、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- 产品统计不变：44 模块 0/12/1/31，140 追踪项 0/42/1/97；产品完成仍为 0。代码提交 [1be4a85](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/1be4a85ae5e2f2c99fb5a11a7c9538a422be1581) 的 [CircleCI](https://app.circleci.com/workflow/835676d4-8211-4a22-ad97-1f4ea5d86fc2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.03、R10.04 · 呼号称读与规范化（离线 Core）

- 航司目录增加中文简称；新增 TryResolveCallsign/TryNormalizeCallsign，解析 ICAO、中文全称/简称、英文无线电呼号及航班号，保留前导零/尾字母并拒绝 IATA。
- 新增 AirlineCallsignReadout，生成中英文数字读法样例；仅支持纯数字航班号，尾字母读法和实际 TTS 未实现。规范化键尚未接入 AtcSessionManager 路由或会话呼号匹配。
- 新增 22 个测试用例；本地 Core 866/866、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- R10.03/R10.04 从 ☐ 进入 🔄；产品完成仍为 0；44 模块 0/12/1/31，140 追踪项 0/44/1/95。代码提交 [6545427](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/654542788f31ec5cbc8e6ebc688e990d2e080595) 的 [CircleCI](https://app.circleci.com/workflow/e24963a9-6a4e-4c1d-b088-01973d4f2d59) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.04 · 会话与复诵的航司别名匹配（离线 Core）

- AtcSessionManager 和 ReadbackVerifier 使用目录规范化键匹配呼号；AtcSession 在响应/历史中将匹配别名规范为会话航空器呼号，保持复诵与许可上下文一致。IATA 前缀不匹配 ICAO；未知格式保留原去空白/大小写匹配。
- 已更新旧的复诵错误预期（别名不再判错），并新增会话路由/会话呼号保持/IATA 不匹配/复诵别名测试；Windows 回归过滤器新增 ReadbackVerifierTests、ReadbackCorrectionTests。
- 本地 Core 870/870、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- R10.04 继续 🔄；产品完成仍为 0；统计不变：44 模块 0/12/1/31，140 追踪项 0/44/1/95。代码提交 [06fc93f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/06fc93f9283fd3d9ebbe9f8c591b419a6769c7bd) 的 [CircleCI](https://app.circleci.com/workflow/39f5a306-bd72-40fa-b1f6-68c7560a94fc) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 AtcSessionManagerTests、ReadbackVerifierTests、ReadbackCorrectionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.03、R10.04 · 航班号尾字母读法（离线 Core）

- AirlineCallsignReadout 增加 ICAO 英语字母表尾字母读法；数字仍按中文/English 逐位读，前导零保留。
- 中文呼号前缀仍使用现有产品别名，官方中文无线电呼号核实、完整航司库和实际 TTS 未完成；R10.03/R10.04 保持 🔄。
- 新增 4 个读法 DataRow，并同步更新拒绝尾字母的旧断言；本地 Core 874/874、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- 产品统计不变：44 模块 0/12/1/31，140 追踪项 0/44/1/95；产品完成 0。代码提交 [41592a1](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/41592a1e7e0081a34141b062f0261e68d00e5640) 的 [CircleCI](https://app.circleci.com/workflow/baf65b0b-6f69-40df-ab39-3d328957818c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-20 / R10.02、R10.03 · 中文无线电台呼号（离线 Core）

- 目录增加 ChineseRadioCallsign，并与中文常用简称分开；初始十家采用公开资料交叉核对的国航/东方/南方/海南/四川/白鹭/深圳/山东/春秋/吉航。
- 解析器中文航司识别改为目录驱动，接受中文全称、常用简称和中文电台呼号；中文读法使用电台呼号；英文/ICAO/英文无线电呼号规则保持。
- 公开资料对个别航司（如吉祥航空的中文/英文呼号）存在差异，仍需最终授权核实；新增 20 个测试用例。本地 Core 894/894、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- R10.02/R10.03 保持 🔄，产品完成仍为 0；统计不变：44 模块 0/12/1/31，140 追踪项 0/44/1/95。代码提交 [9d21674](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9d21674e3c9d8066b530b99400e93a0a487f2d55) 的 [CircleCI](https://app.circleci.com/workflow/f0b11504-2f41-4098-bd19-0214214f5713) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-22 · MOD-04 / R02.04、R17.04 · 全国原创区调骨干第一批（离线数据）

- 新增 generation 工具和正式计划 0.2.0：7 个模拟管制大区、267 个城市/服务区节点（85 个候选城市 + 182 个机场服务区）、267 个 ACC 扇区/频率、534 条 ACC 交接边；机场、终端席位和机场→终端→ACC 路线为 0。数据全部 project-authored-fictional，不读取真实频率。
- 新增 NationalAccBackboneTests 4 项，验证地区/覆盖、频率合规且唯一、交接图连通、验证器只有机场未填充警告。本地 Core 898/898、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- R02.04/R17.04 进入 🔄，MOD-04 进入 🔄，R02.07 仍为 ☐；产品完成仍为 0；统计变为模块 ☑️ 0、🔄 13、⚠️ 1、☐ 30；追踪项 ☑️ 0、🔄 46、⚠️ 1、☐ 93。代码提交 [02f561b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/02f561ba4a250f164c617911a9cbfb3d23f027b9) 的 [CircleCI](https://app.circleci.com/workflow/2a16fc47-b400-45ac-bdb5-37c08fbc76be) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 NationalAccBackboneTests，Host 构建与 Host.Core 回归通过。未运行 Windows/MSFS 2024。


## 2026-12-22 · MOD-04 / R02.08 · 频率计划覆盖报告（离线 Core/CLI）

- 新增 FrequencyPlanCoverageReportBuilder 与 Demo `frequency-coverage [--markdown]`：报告机场/席位目标与当前、城市/服务区、ACC 扇区、有效频率、未配置频率、交接路线、校验问题与覆盖阶段。
- 当前正式计划显示“仅区调骨干”：机场 0/270、标准席位 0/1350、ACC 267、有效 ACC 频率 267、未配置频率 0、区调交接路线 534、校验 0 错误/1 警告。
- 新增 4 项报告测试；本地 Core 902/902、Host 34/34、Python 报告 11/11 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。
- 不改变 MOD-04/R02.04/R02.08/R17.04 的 🔄 状态；产品完成仍为 0；统计不变（44 模块 0/13/1/30，140 追踪项 0/46/1/93）。代码提交 [ad8afbb](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ad8afbb72b8665ccc58a14c92f9e66fb26ffa20a) 的 [CircleCI](https://app.circleci.com/workflow/337e7b52-3a40-4cfc-aea5-1ecca772d5da) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 NationalAccBackboneTests 与 FrequencyPlanCoverageReportTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-23 · R02.05、R02.07 · 机场频率与全国频率网络写入 schema v2

- 用户明确要求机场频率也要写入；频率编制与 MSFS 模拟器绑定解耦。正式计划 0.3.0 使用 `airportRecordId`，`simAirportIdent` 可为空；v1 兼容保留。
- 新增 270 机场、1350 个启用标准席位（DEL/GND/TWR/DEP/APP）、1350 个机场原创频率（118.000–125.100 MHz，25 kHz，COM1，地区内唯一），以及 7 条/机场的交接路线；原有 267 个 ACC/267 频率保留；总计 1617 个启用频率、2424 条路线。
- 267 个城市/服务区的终端席位引用已绑定到所属机场 DEP/APP。
- 新增 6 项测试；Core 908/908、Host 34/34、Python 11/11 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。频率计划覆盖报告对自身范围显示 270/270 机场、1350/1350 席位、0 个未配置频率。
- MSFS 设施/场景绑定账本仍为 0/270；频率计划完整不等于 Windows Host/COM 或 MSFS 实机验收。R02.05/R02.07 进入 🔄；R02.04/R17.04 继续 🔄；产品完成仍为 0。
- 统计：44 模块 ☑️ 0、🔄 13、⚠️ 1、☐ 30；140 追踪项 ☑️ 0、🔄 48、⚠️ 1、☐ 91。代码提交 [9bd1167](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9bd1167934838e40b9713c27611aec188acceaf8) 的 [CircleCI](https://app.circleci.com/workflow/c688bff2-b1c0-4ef7-8403-7555a01cb931) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 NationalAirportFrequencyPlanTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。


## 2026-12-23 · 开发/电脑验证双轨口径与首批开发验收

用户确认把“开发完成”和“电脑操作验证任务”分开，便于区分已经写完的功能与必须在本机 Windows/MSFS/COM/外部服务上验证的任务。

- ☑️ 改为只表示开发完成；电脑验证统一列入 [PC_VERIFICATION.md](PC_VERIFICATION.md)，当前 0/18，已验证数不混入开发统计。
- 首批开发完成：R02.01、R02.04、R02.05、R02.06、R02.07；MOD-03 成为首个开发完成模块。
- 依据：main 9bd1167 / CircleCI c688bff2-...，Core 908/908、Host 34/34、Python 11/11，WPF/Demo 0 警告 0 错误。仅是开发验收。
- 开发统计：44 模块 ☑️ 1、🔄 12、⚠️ 1、☐ 30；140 项 ☑️ 5、🔄 43、⚠️ 1、☐ 91。完整产品验收 0/44。
- 电脑验证：4 项可开始（PC-01 至 PC-04），其余 14 项待开发完成；尚未实测。


## 2026-12-23 · MOD-02 / R02.08 · Host 缺项与覆盖面板

- Host 新增 `HostCoverageWorkspace` 与 `CoverageWindow`，MainWindow 增加“覆盖面板...”入口；读取本地正式频率计划、机场目录和映射账本，独立显示频率计划与机场设施映射覆盖。
- 频率计划页显示 270/270 机场、1350/1350 标准席位、267 城市/服务区、267 ACC、1617 个有效频率、2424 条路线、缺失/无效频率和校验问题；机场设施页显示设施/场景核验、待处理、匹配状态、五类几何计数和未解决机场列表。
- `FrequencyPlanCoverageReport` 增加总有效频率 `AssignedFrequencyCount`；Core/CLI/Markdown 同步更新。
- 新增 3 项 Host.Core 覆盖工作区测试；Core 908/908、Host.Core 37/37、Python 11/11 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [40562d1](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/40562d11ed37bd32395d314c5c6123f63592e4a9) 的 [CircleCI](https://app.circleci.com/workflow/849a0525-34c8-4c59-8124-29d6009ff42a) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。
- R02.08 由 🔄 进入 ☑️（开发口径）；MOD-02 仍为 🔄；新增电脑验证任务 PC-19。开发统计变为模块 1/12/1/30、追踪项 6/42/1/91；电脑验证 0/19，5 项可开始；完整产品验收仍为 0/44。


## 2026-12-23 · MOD-05 / R02.03 · APRON/GND 机坪合并席位

- 270 个机场全部新增启用 APRON 逻辑席位，与 GND 同一通信组：同频、同 25 kHz/COM1、双向 `combinedWithPositionIds`；每场 6 个逻辑席位、5 个通信组。
- 每场机场席位链更新为 DEL→APRON→GND→TWR→DEP→ACC 及 ACC→APP→TWR→GND→APRON，机场/终端路线 2430 条；总计 2964 条。
- 正式频率计划升至 0.4.0；总有效频率仍为 1617（1350 个机场通信组 + 267 个 ACC）。
- `FrequencyPlanValidator` 增加同一机场、全部启用、双向互认、同频率/间隔/COM 的合并组校验；3 项新测试覆盖单边合并、频率不一致和停用成员。
- 覆盖报告增加逻辑席位 1620、机场通信组 1350；Host 覆盖面板同步显示。
- 本地 Core 911/911、Host.Core 37/37、Python 11/11 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [23627c6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/23627c621eb412ee8fe488eebaa46551a99506ef) 的 [CircleCI](https://app.circleci.com/workflow/afd8069c-705a-444d-a66c-6609a1de01ec) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。未运行 Windows Host/COM 实机或 MSFS 2024。
- R02.03 由 ☐ 进入 ☑️（开发口径），MOD-05 仍为 🔄；开发统计变为模块 1/12/1/30、追踪项 7/42/1/90；电脑验证仍 0/19（5 项可开始）；完整产品验收仍为 0/44。


## 2026-12-23 · MOD-05 / R01.02 · 七类席位中文专业用语库

- 新增 SeatPhraseologyLibrary，覆盖 DEL、APRON、GND、TWR、DEP、APP、ACC 七个席位；每席含首次联系提示和至少两条中文标准用语示例，带安全门控标记。
- AtcResponseEngine 的 CheckIn 回复按席位追加对应首次联系提示；保留原有安全短语和英文模式。
- 新增 8 项 SeatPhraseologyLibraryTests；Core 919/919、Host.Core 37/37、Python 11/11；WPF/Demo 0 警告 0 错误。代码提交 [67f107d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/67f107d83826db335d61f86ce5bb9900261c206e) 的 [CircleCI](https://app.circleci.com/workflow/035e677d-7dc6-45fd-a57b-06258bcde37c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。
- R01.02 由 🔄 进入 ☑️（开发口径）；MOD-05 两个子项均完成，模块进入 ☑️（开发口径）。开发统计变为模块 2/11/1/30、追踪项 8/41/1/90；电脑验证仍 0/19，5 项可开始；完整产品验收仍 0/44。


## 2026-12-23 · MOD-02 / R02.02 · 机场身份、省区、模拟器标识及状态

- 审计确认 AirportCatalogRecord 和 AirportCatalogValidator 已覆盖稳定 ID、机场名称、省区、民航地区、机场状态、定期航班状态、模拟器标识和匹配状态；270 条目录记录通过现有校验。
- 当前模拟器标识 0/270、逐机场定期航班状态全部未核验是诚实待验数据；实际 MSFS 绑定仍由 PC-01 处理，未编造值。
- 新增 4 项测试：省区/民航地区/机场状态非法、定期航班/模拟器状态非法、verified-match 缺标识、单条验证记录可接受且不填其他机场。
- 本地 Core 923/923、Host.Core 37/37、Python 11/11；WPF/Demo 0 警告 0 错误。代码提交 [40531a0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/40531a072aad4053ec7a2a6e41219fc1f4087aac) 的 [CircleCI](https://app.circleci.com/workflow/56ee7fff-1149-4a8d-854a-e1038fdd547c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已加入 AirportCatalogTests，Host 构建与 Host.Core 回归通过。
- R02.02 由 🔄 进入 ☑️（开发口径）；MOD-02 仍 🔄；开发统计变为模块 2/11/1/30、追踪项 9/40/1/90；电脑验证仍 0/19，5 项可开始；完整产品验收仍 0/44。


## 2026-12-23 · MOD-04 / R17.04 · 正式频率计划逐段路线解析子范围

- AI-A 通过 bundle 交付 commit 51f4bc7；主控审查后 fast-forward 合入。新增 FormalFrequencyRouteResolver，将正式计划 0.4.0 的机场/终端/ACC/APRON-GND 并席和交接边接入逐段路线解析。
- 解析器要求调用方为每条航段提供 ACC 责任席；逐段校验未知/错误类型/重复/越界、缺交接边/歧义边、停用席、频点冲突、APRON/GND 并席冲突和计划版本/结构；未就绪时不返回部分结果。
- 新增 9 项 FormalFrequencyRouteResolverTests；合并后 Core 932/932、Host.Core 37/37、Python 11/11，WPF/Demo 0 警告 0 错误。代码提交 [284a8ea](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/284a8ea313087b46ce1f63c320d23490d0ab8845)（包含 AI-A 交付 `51f4bc7`）的 [CircleCI](https://app.circleci.com/workflow/ba9f07ca-3a93-4215-b5c8-5d4b6d45dc66) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 FormalFrequencyRouteResolverTests，Host 构建与 Host.Core 回归通过。
- R17.04 仍为 🔄：尚未实现航路点/扇区自动解析、SID/STAR/导航版本、实际计划导入、自动转频或 MSFS/COM；开发统计不变（9/40/1/90），电脑验证 0/19，完整产品验收 0/44。


## 2026-12-23 · MOD-31 / R16.11 · 一键系统诊断与导出

- AI-B 通过 bundle 交付（bundle HEAD `b70283c`，基于 `1613b4b`）；主控合入 `main`。Core 新增 `SystemDiagnosticsService`/`SystemDiagnosticsReportExporter`，Host.Core 新增 `HostDiagnosticsWorkspace`，Demo 新增 `diagnostics` 入口，WPF Host 增加“一键诊断...”按钮。
- 只读离线检查覆盖运行环境/版本、数据目录、机场目录、频率计划、机场映射账本、音频设置、Bridge 文件和本地存储；报告区分通过/警告/失败/未测/无权限，并导出脱敏 JSON/Markdown 与处置建议。
- 不连接 MSFS、不读取遥测、不访问/调谐真实 COM、不播放音频、不调用 STT/TTS；连接、遥测、机模、COM、音频输出和语音/账号服务保持未测，不改变 PC 验证状态。
- 新增 4 项 `SystemDiagnosticsServiceTests`、2 项 `HostDiagnosticsWorkspaceTests`；Windows 核心回归过滤器已加入 `SystemDiagnosticsServiceTests`。
- 合并后 Core **936/936**、Host.Core **39/39**、Python **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [b82f8d7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b82f8d74dd2aed445ffe30d27154efde5a843aee) 的 [CircleCI](https://app.circleci.com/workflow/7badd74f-7b74-4b8c-b45c-4304f9a18ac5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 `SystemDiagnosticsServiceTests`，Host 构建与 Host.Core 回归通过。
- R16.11 由 ☐ 进入 ☑️（开发口径），MOD-31 进入 ☑️（开发口径）；开发统计变为模块 3/11/1/29、追踪项 10/40/1/89；电脑验证仍 0/19（5 项可开始）；完整产品验收仍为 0/44。PC-15 仍待 R16.05/V41 与 Windows 人工操作。


## 2026-12-23 · MOD-04 / R17.04 · Host 航线区调预览接入

- Host.Core 新增 `HostRoutePreviewWorkspace`，读取本机正式 `frequency-plan.json`，严格解析路线 JSON 和逐段责任席 JSON（`{"claims":[{"legIndex":0,"positionId":"ACC-..."}]}`），再调用 `FormalFrequencyRouteResolver`。路线/责任席输入错误使用稳定问题码，解析失败时不返回部分航段。
- WPF Host 新增“航线区调预览（离线模拟）”窗口，主窗口和覆盖面板均提供入口；显示航段/频率、交接边和问题，不连接 MSFS、不读取遥测、不调谐 COM、不签发许可。
- 路线必须由调用方提供，ACC 责任席必须逐段明确声明；未恢复 B01 固定路线，不自动导入飞行计划或推断责任席，R17.04 继续 🔄。
- 本地 Core 936/936、Host.Core 47/47、Python 11/11；WPF Host Release 与 Demo 构建 0 警告、0 错误。新增 8 项 Host 路线预览测试。Windows 桌面人工验证、真实 COM 和 MSFS 2024 未运行。
- 代码提交 [7a26d4b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7a26d4b44f40379a1ae880037949eecfa62fcbc3) 的 [CircleCI](https://app.circleci.com/workflow/e9ea4325-5b1a-4b15-bd70-5d35be488729) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 开发统计变为：44 模块 ☑️ 3、🔄 12、⚠️ 1、☐ 28；140 追踪项 ☑️ 10、🔄 41、⚠️ 1、☐ 88；电脑验证 0/19，5 项可开始；完整产品验收 0/44。

## 2026-12-23 · MOD-01 / R01.03 · 报告航向与复合飞行参数识别

- AI-A 交付 commit `42ca08c`（cherry-pick 为 `1b9d7ad`）：新增 `AtcIntent.ReportHeading`，支持中英文报告航向、0–359 度边界、洞/幺读法，以及高度/速度/航向复合保真；冲突或越界航向标记为不可信，不静默取值。
- 报告航向仅是观测；不替代许可、复诵或安全校验。中文/English 确定性回复均已增加保守用语；R01.03 继续 🔄。
- 净增 27 个测试用例；本地 Core 972/972、Host.Core 47/47、Python 11/11；WPF/Demo 0 警告 0 错误。Windows 核心回归过滤器已加入 `AtcIntentParserCoverageTests`、`AtcResponsePhraseologyCoverageTests`。
- 代码合并提交 [ffa86de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ffa86debb7d69a94cbc1e20a6e7845a8d97db705) 的 [CircleCI](https://app.circleci.com/workflow/feeee869-0c61-45fe-b676-2dc2fb2367f1) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。


## 2026-12-23 · MOD-32 / R15.01 · 离线航班自动记录 Core 基础

- AI-B 交付 commit `afc607b`（cherry-pick 为 `20e5299`）：新增 FlightRecorder、JSONL 存储、严格事件校验、按飞行隔离的单调序号与恢复/去重/缺口报告；缺失字段不推断，失败不发布事件或消耗序号。
- 9 项 `FlightRecorderTests` 全部通过；本地 Core 972/972、Host.Core 47/47、Python 11/11；WPF/Demo 0 警告 0 错误。Windows 核心回归过滤器已加入 `FlightRecorderTests`。
- 代码合并提交 [ffa86de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ffa86debb7d69a94cbc1e20a6e7845a8d97db705) 的 [CircleCI](https://app.circleci.com/workflow/feeee869-0c61-45fe-b676-2dc2fb2367f1) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 仅离线 Core 基础，不接入 MSFS/Bridge/Host/云端，不含自动采集、回放、着陆分析或云备份。R15.01 与 MOD-32 调整为 🔄；开发统计变为模块 3/12/1/28、追踪项 10/41/1/88；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-01 / V01 · AI 候选意图 Core 安全边界

- 新增 `IAiIntentCandidateProvider`、候选/评估/处理结果模型和 `AiIntentCandidateGate`。供应商只能提交候选，不能修会话状态、签发许可或调谐电台；候选不会把高度、速度、航向、跑道或航路写回请求。
- 候选只在确定性意图为 `Unknown` 且没有不可信字段时咨询；只允许补全意图，置信度门槛 0.8；呼号、报告值、字段冲突和非法值均需通过安全门。供应商默认超时 3 秒、最大 30 秒，失败/超时回退确定性路径，调用方取消继续传播。
- `AtcSession.ProcessPilotMessageWithAiCandidateAsync` 在咨询供应商时记录 `AiIntentCandidateEvaluated` 审核事件，包含有界供应商 ID、状态、提议/最终意图和置信度；事件日志仍为 schema v3，旧日志兼容。审核事件结构由事件文件存储重新校验。
- 新增 17 项 `AtcAiIntentCandidateTests`；本地 Core 989/989、Host.Core 47/47、Python 11/11；WPF Host Release 构建 0 警告 0 错误。Windows 核心回归过滤器已加入 `AtcAiIntentCandidateTests`。代码提交 [d635289](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d6352899d67806dce2d80a97c5f9e62b5bef53f6) 的 [CircleCI](https://app.circleci.com/workflow/9779289d-679b-47a5-8ccd-b0e51229dc70) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 本轮未接入真实 AI 模型、语音输入、Host 界面、MSFS、COM 或云端凭据；V01 保持 🔄，MOD-01 保持 🔄。开发统计：模块 3/12/1/28，追踪项 10/42/1/87；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-30 / MOD-32 · ATIS 文本与本地记录归档

- AI-A `AtisInformationManager` 与 AI-B `FlightRecordArchive` 已合入：ATIS 提供情报版次、中英文文本、缺测/冲突、过期和跑道核验；记录归档提供本地检索、单飞行 JSON 导出与保留策略。主控修正了 ATIS 内容哈希的字段分隔符碰撞风险，并禁止把导出目标放入源记录目录。
- 合并后本地 Core 1022/1022、Host.Core 47/47、Python 11/11；WPF Host Release 与 Demo 0 警告、0 错误。代码提交 [4b33b3b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/4b33b3bb92de3b024195319cb5a1b2299c99c564) 的 [CircleCI](https://app.circleci.com/workflow/7dcd64e9-f7f4-487d-bf47-dc21286a522f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；未运行 Windows 桌面、真实 COM、MSFS 2024、播报或云备份。
- 状态：R14.02、R14.03 由 ☐ 经 🔄 进入 ☑️（开发口径）；R15.08 调整为 🔄（本地部分已实现，云备份/Host 未实现）。MOD-30、MOD-32 继续 🔄；开发统计模块 3/13/1/27、追踪项 12/43/1/84；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-23 · MOD-01 / V01 · Host 离线 AI 候选演示入口

- `AtcSessionManager` 增加按航空器键/唯一呼号的异步 AI 候选路由：消息门内解析目标并序列化会话处理，供应商在门外调用；歧义/路由失败不调用供应商，失败/超时回退确定性路径，调用方取消继续传播。`AtcPilotMessageRoutingResult` 增加 AI 评估。
- Host.Core `HostSessionWorkspace` 增加异步 AI 发送方法并刷新；`DemoAiIntentCandidateProvider` 只识别“挪一下/移个位/move over”并提议申请滑行，不是真实模型。WPF 主窗口增加“AI 候选（离线演示）”复选框、候选状态和异步发送禁用保护。
- 新增 4 项 Core 管理器测试和 4 项 `HostAiIntentCandidateTests`；本地 Core 1026/1026、Host.Core 51/51、Python 11/11；WPF Host Release 构建 0 警告 0 错误。未运行真实 AI/STT/TTS、Windows 桌面、COM 或 MSFS 2024；V01 保持 🔄，开发统计不变。
- 代码提交 [c0ec2f9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c0ec2f9bfe9f46c99493c761d7ee911b55f89de1) 的 [CircleCI](https://app.circleci.com/workflow/9723cf33-c102-457a-9bea-af72a0c0b6b2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-23 · MOD-29 / MOD-32 · 天气输入适配与副驾驶/客舱事件时间戳

- AI-A cherry-pick `30e593b`：新增离线气象输入模型和 `SimulatorWeatherInputAdapter`，区分本机环境/仪表设定/机场观测，区分缺失、过期、异地、不可用和未验证，QNH 仅来自机场观测；可转换为既有 ATIS 输入。主控补充本机环境云况隔离。
- AI-B cherry-pick `ec742fa`：新增 `CopilotEvent`/`CabinEvent`、角色和来源、`RecordCopilotEvent`/`RecordCabinEvent`，复用单调序号和 UTC 时间戳，并校验角色/来源/观测，兼容旧 JSONL。未实现按用户设置记录、Host 入口或真实采集。
- 新增 18 项测试；本地 Core 1044/1044、Host.Core 51/51、Python 11/11；WPF Host Release 0 警告 0 错误。Windows 核心回归过滤器加入 `SimulatorWeatherInputAdapterTests` 和 `FlightRecordCrewEventTests`。代码提交 [29f623e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/29f623ed36c103ef099e66647286e92a6c56d4b1) 的 [CircleCI](https://app.circleci.com/workflow/b9f5471c-6e9e-477d-88ba-9da81ace4e45) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- R14.01、R15.02 调整为 🔄；MOD-29 进入 🔄、MOD-32 保持 🔄。开发统计：44 模块 ☑️ 3、🔄 14、⚠️ 1、☐ 26；140 追踪项 ☑️ 12、🔄 45、⚠️ 1、☐ 82；电脑验证 0/19，完整产品验收 0/44。

<a id="r1505-r1507-landing-analysis"></a>
## 2026-12-23 · MOD-34 / R15.05–R15.07 · 离线着陆分析核心

- `LandingAnalysisService.Analyze(LandingAnalysisRequest)` 从通话/遥测样本中识别每次接地，保留接地前后样本，默认 5 秒转换上限；接地后 8 秒内无复飞的再次接地标为弹跳，超过窗口的标为再次着陆，`FlightPhase.GoAround` 单独报告。零间隔、逆向、跨越无效窗口不推断为接地。
- 指标包括 V/S、地速、接地高度、经纬度、姿态、构型（襟翼/起落架/扰流板）、跑道纵向距离与中线偏差；姿态/构型缺接地样本时回退最近前序样本，仍缺测则以 `Missing` 原因返回 null。中线坐标使用项目局部等距圆柱投影，几何缺失/非法/跑道不匹配时不计算，不补造默认跑道。
- `LandingAnalysisIssue` 和 `LandingMetricMissingReason` 区分未观测、非法值、几何不可用/非法/不匹配等；气象仅接受匹配机场且状态可用的 `AirportObservation`，其他观测标为不可用；QNH 只来自机场观测，缺测保持 null。
- 项目规则集要求明确的飞机型别、跑道、规则版本、每条规则的阈值和证据引用，并拒绝异机/异跑道、空证据、非法范围/单位。评分按 Safety/Trajectory/Touchdown 分层，整体取最低层；必需指标缺测时 `Incomplete`，不能宣称完整或合格；引擎不内置通用机型限值。
- 新增 19 项测试；本地 Core 1063/1063、Host.Core 51/51、Python 11/11；WPF Host Release 0 警告 0 错误。代码提交 [ee0496f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ee0496f8814a69de1eb696ca47d4cce6c89b969d) 的 [CircleCI](https://app.circleci.com/workflow/00f216a7-fe55-423f-80e9-854deaeba015) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 不接 `FlightRecorder`/回放/遥测、Host、MSFS、COM、真实天气服务、云或真实机型/跑道规则数据；R15.05–R15.07、MOD-34 保持 🔄。

<a id="r0602-host-window"></a>
## 2026-12-23 · MOD-13 / R06.02 · Host 手动计划草稿窗口（离线）

- 新增 `HostManualRouteWorkspace`：读取项目机场目录 270 个机场；生成初始未解析草稿、按空白拆分 token、调用 `ManualRouteDraftEditor` 做整版差异审阅，显式确认后替换内存草稿。非法输入、取消、未提交或过期审阅不改动当前草稿，且不写入文件。
- WPF Host 新增“手动计划...”窗口和主窗口入口；起降机场、导航版本、token 文本和审阅差异可见；确认新草稿覆盖或替换前需要用户确认，并在提交时重新核对审阅签名。没有导航解析、计划激活、MSFS/COM 或自动导入。
- 新增 6 项 `HostManualRouteWorkspaceTests`；本地 Host.Core **57/57**、Core **1063/1063**、Python **11/11**；WPF Host Release 构建 0 警告/0 错误。Core 测试构建保留既有 CS1998 警告；未做 Windows 桌面人工操作。
- 代码提交 [0298acd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/0298acd92ed1c4bdc68e3c9a45da6d38e75ab9d3) 的 [CircleCI](https://app.circleci.com/workflow/5708470f-3a6e-45b4-8450-536e1d46f98f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- R06.02 保持 🔄；44 模块 ☑️ 3、🔄 15、⚠️ 1、☐ 25；140 追踪项 ☑️ 12、🔄 48、⚠️ 1、☐ 79；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-29 / R14.05–R14.06 · Host 只读天气观测面板

- Host.Core `HostWeatherWorkspace` 把 Bridge 最新本机环境采样和机场 METAR 分别交给 `SimulatorWeatherInputAdapter`，保留状态、来源、观测时间、数据年龄和问题；机场报文时间无法解析时强制 `Unverified` 并清空可用 QNH。
- WPF Host 新增“天气面板...”及 `WeatherWindow`，只读显示本机和机场观测；只有可用/部分缺测的机场观测显示 QNH，过期、异地、未验证和不可用分别标注；本机气压或气压表设定不会当作机场 QNH，面板不显示或推断跑道。
- 新增 7 项 `HostWeatherWorkspaceTests`；本地 Host.Core 64/64、Core 1063/1063（本轮未改 Core）、Python 11/11；WPF Host Release 0 警告/0 错误。未运行真实 MSFS 天气读取、Windows 桌面人工操作、COM、TTS 或云。
- R14.05、R14.06 由 ☐ 进入 ☑️（开发口径）；R14.01 保持 🔄。开发统计模块 3/15/1/25、追踪项 14/48/1/77；电脑验证 0/19，完整产品验收 0/44。
- 代码提交 [a42ebd9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a42ebd967ee37c23e2df8ee177421d3207c53b68) 的 [CircleCI](https://app.circleci.com/workflow/4ffc5d67-3cb5-4fbc-a55e-1d5d7d505232) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。


## 2026-12-23 · MOD-32 / R15.08 · Host 航班记录归档窗口

- 新增 `HostFlightRecordWorkspace` 与 `FlightRecordWindow`：默认读取 `%LOCALAPPDATA%\ChineseAiAtcPro\flights`；支持航班 ID/呼号/事件类型筛选、文件问题页签、单航班导出及最大文件数/最老天数/总大小清理规则，清理前二次确认并在界面显示失败和跳过文件。
- 列表/导出仍只使用本地 JSONL；导出目标防误写入记录目录，源记录不修改或补写。当前无法识别正在写入的活动文件，界面要求用户先停止录制或确认没有活动记录。
- 新增 4 项 `HostFlightRecordWorkspaceTests`；本地 Host.Core **68/68**、Core **1063/1063**、Python **11/11**，WPF Host Release 0 警告 0 错误；未做 Windows 桌面人工或真实录制数据验证。
- R15.08、MOD-32 保持 🔄；可选云备份、真实录制器到 Host 的写入、自动采集和实机验证未完成。开发统计仍为模块 3/15/1/25、追踪项 14/48/1/77。
- 代码提交 [b13aec9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b13aec968235c88e7338ede71370a65cf1a49be5) 的 [CircleCI](https://app.circleci.com/workflow/92a53acb-8de5-411c-9621-e700982480af) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-23 · MOD-30 R14.04 / MOD-33 R15.03–R15.04 · ATIS 播放编排与只读回放核心

- `AtisPlaybackCoordinator`：自动/手动/调用方已识别语音三类请求进入同一稳定请求 ID 路径，经 `GlobalAudioManager` 按 ATIS 角色排队；同版去重、新版本替换待播旧版、过期与非播报版拒绝、取消/完成/失败状态和优先级保护。未接入真实 TTS/STT、音频播放器或 Host 入口。
- `FlightPlaybackTimeline` / `FlightPlaybackPlayer`：只读时间轴，暂停/继续、定位、0.1–16 倍速；每次快照重建状态、航迹、文字和事件日志，序列缺口以断点呈现且不补造。只影响回放时钟，不发送任何设备或会话指令；未接入 Host 回放界面或真实记录。
- 新增 21 项测试（ATIS 11、回放 10）；本地 Core **1084/1084**、Host.Core **68/68**、Python **11/11**，WPF Host Release 构建 0 警告/0 错误。Core 测试构建保留既有 CS1998 警告；Windows 核心回归过滤器已加入 `AtisPlaybackCoordinatorTests`、`FlightPlaybackTests`。
- R14.04、R15.03、R15.04 由 ☐ 进入 🔄；MOD-30 保持 🔄、MOD-33 进入 🔄。开发统计：44 模块 ☑️ 3、🔄 16、⚠️ 1、☐ 24；140 追踪项 ☑️ 14、🔄 51、⚠️ 1、☐ 74；电脑验证 0/19，完整产品验收 0/44。
- 提交 [9d4f766](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9d4f766e3e9a649ed78a0ecea0d835a6deefa4e5) 的 [CircleCI](https://app.circleci.com/workflow/3db42aa2-cf3e-4a29-a6e1-cb3d0f90cf61) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归（含 `AtisPlaybackCoordinatorTests`、`FlightPlaybackTests`）。
- 尚未真实运行 TTS/STT、Windows 桌面、COM/MSFS 2024、真实记录或真实回放数据；未新增许可签发、频率或自动转频能力。

## 2026-12-23 · MOD-33 R15.03–R15.04 · Host 只读回放窗口

- 新增 `HostReplayWorkspace` 与 `ReplayWindow`：扫描本地归档、按航班载入只读时间轴；播放/暂停、回到起点/跳到结尾、倍速和位置滑块；按回放位置同步重建飞行状态、航迹图/坐标点、文字消息、事件日志和序列断点。
- 仅使用本地 JSONL；不写、不删、不改原始记录，不发送许可、频率、COM、MSFS 或自动驾驶指令；载入失败清空旧播放器；损坏行和非法回放数据显式报告。主窗口新增“航班回放...”入口，使用默认本地记录目录。
- 新增 5 项 `HostReplayWorkspaceTests`；本地 Host.Core **73/73**、Core **1084/1084**（未改 Core）、Python **11/11**；WPF Host Release 构建 0 警告/0 错误。Core 测试构建保留既有 CS1998 警告；代码提交 [c502327](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c5023279350de3b01e788e7ce7c18ba650f421da) 的 [CircleCI](https://app.circleci.com/workflow/a2f16d0d-63d4-444e-9e83-266e80594393) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- R15.03、R15.04 由 🔄 进入 ☑️；MOD-33 由 🔄 进入 ☑️。开发统计：44 模块 ☑️ 4、🔄 15、⚠️ 1、☐ 24；140 追踪项 ☑️ 16、🔄 49、⚠️ 1、☐ 74；电脑验证 0/19，完整产品验收 0/44。
- 未接真实录制器到 Host 的写入、真实飞行数据回放、Windows 桌面人工操作、COM 或 MSFS 2024；着陆分析尚未接入回放界面。


## 2026-12-23 · MOD-38 / R04.10 · 外部真实航班接口与独立车道

- 新增 `ExternalFlightTarget`/`ExternalFlightTrafficSnapshot`/`IExternalFlightTrafficSource`，外部目标位置可空、不接受缺省坐标；`FlightTrafficLaneKeys` 将模拟器与外部目标稳定键分到不同命名空间。
- 新增 `HostExternalFlightWorkspace`：空态默认不显示目标，校验来源、观测龄、完整性、目标来源一致性和数值范围；过期、不完整、无效或重复目标不显示；`RefreshAsync` 预留 provider，失败只清空，不借用模拟器交通。
- 新增 Host `ExternalTrafficWindow` 与“外部航班...”入口；目前没有 provider，窗口显示未接入空态。该车道不创建 ATC 会话、不改频率或飞行状态、不接 COM/MSFS。
- 新增 10 项 `HostExternalFlightWorkspaceTests`；本地 Core **1084/1084**、Host.Core **83/83**、Python **11/11**；WPF Host Release 构建 0 警告 0 错误。未运行 Windows 桌面人工操作或真实外部来源。
- R04.10 进入 ☑️（接口预留）；R16.04、MOD-38 保持 🔄。开发统计：44 模块 ☑️ 4、🔄 16、⚠️ 1、☐ 23；140 追踪项 ☑️ 17、🔄 50、⚠️ 1、☐ 72。代码提交 [62947d0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/62947d0386f49e2a8df2fef2e345c3a9ba5a8135) 的 [CircleCI](https://app.circleci.com/workflow/5bdc2131-a8d4-40a5-b5dc-dba8fe496320) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行全部 Host.Core 测试并执行 Core 定向回归。

## 2026-12-23 · MOD-01 R01.01 / R01.03 · 英文闭包与口语参数识别

- R01.01：补全 `AtcSession`、`AtcSessionManager`、`RadioHandoffCoordinator`、`FlightPhaseStateMachine`、`SeatPhraseologyLibrary`、`AtcResponseEngine` 与 `AiIntentCandidateGate` 的可配置英文状态/诊断文本；不重写历史事件，不包含最终 UI 本地化。
- R01.03：解析器支持中文/英文逐位数字、百/千分组呼号、英文数字参数和 km/h→节换算；冲突的已知意图进入不可信字段。Host 新增只读识别字段展示（`LastRecognizedRequest`、`LastRecognizedSummary`），不改变路由、许可或会话状态。
- 新增 `AtcLanguageClosureTests` 11 项、`AtcParameterRecognitionCompletionTests` 7 项、`HostRecognizedFieldsTests` 2 项；本地 Core 1102/1102、Host.Core 85/85、Python 11/11，WPF Host Release 0 警告 0 错误。Core 测试构建保留既有 CS1998 警告；Windows 核心回归过滤器已加入两个新 Core 测试类。
- R01.01、R01.03 由 🔄 进入 ☑️；代码提交 [460afb0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/460afb04467fd6bd211bd3b00e12749163276824) 的 [CircleCI](https://app.circleci.com/workflow/9d5aa272-b9ce-457a-8c6f-fa8bcce9c13d) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行全部 Host.Core 测试并执行 Core 定向回归（含两个新测试类）。
- 不接真实语音/云模型、MSFS 或完整英文 UI；开发统计：模块 4/16/1/23、追踪项 19/48/1/72；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-01 / R01.04 · 多会话阶段转换 Host 接入

- 新增 `AtcSessionManager.TryTransitionFlightPhase`：在消息门和状态锁内调用单机阶段状态机，按管理器语言报告错误；不存在的航空器返回新增的 `AircraftNotFound`，不修改其他会话。`HostSessionWorkspace.TransitionFlightPhase` 包装并刷新摘要。
- WPF 主窗口发送区新增“变更阶段”下拉框与“应用阶段”按钮；选择会话时显示当前阶段，提交时携带期望阶段以避免过期 UI 操作；成功后重新选中同一稳定键。发送期间禁用阶段操作。
- 新增 `AtcSessionManagerFlightPhaseTests` 5 项和 `HostSessionWorkspaceTests` 阶段覆盖 2 项；本地 Core 1107/1107、Host.Core 87/87、Python 11/11；WPF Host Release 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告；Windows 核心回归过滤器加入 `AtcSessionManagerFlightPhaseTests`。
- 代码提交 [51fde25](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/51fde25aa2b492863a1c0cd89f0e7d6e4cbfb948) 的 [CircleCI](https://app.circleci.com/workflow/43c459c7-9cf6-419e-be59-c34f690fcc42) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。R01.04 保持 🔄：阶段仍由操作员显式选择，未接 Bridge 自动遥测、自动交通准入、跨进程身份、持久化去重或实机验收；开发统计不变（模块 4/16/1/23、追踪项 19/48/1/72；电脑验证 0/19，完整产品验收 0/44）。

<a id="r0104-multisession-acceptance-tests"></a>
## 2026-12-23 · MOD-01 / R01.04 · 多会话隔离验收测试合入

- 合入 AI-A `8c6d8cd`（主控 `fb195dc`）与 AI-B `f8514db`（主控 `ebdd7cd`），分别新增 10 项 Core 与 7 项 Host 多会话隔离验收测试；两个 bundle 均基于 `f721e36`，在 `51fde25` 之后顺序合入，无冲突。字段/测试覆盖包括同呼号独立路由与歧义拒送、跨会话事件去重与冲突、阶段/复诵/交接隔离、语言历史不改写、并发与 AI 异步候选、会话移除与重注册，以及 Host 记录/展示不串台。
- 本轮只合入测试，未改变生产代码；Windows 核心回归过滤加入 `AtcMultiSessionIsolationAcceptanceTests`。定向 Core 10/10、Host 7/7；合并后本地 Core 1117/1117、Host.Core 94/94、Python 11/11；WPF Host Release 构建 0 警告 0 错误；Core 测试构建保留既有 CS1998 警告。R01.04 仍为 🔄；开发统计不变（模块 4/16/1/23、追踪项 19/48/1/72；电脑验证 0/19，完整产品验收 0/44）。
- 代码提交 [cf5ff4d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cf5ff4d27bf4563441415319f8be764b6dd473f2) 的 [CircleCI](https://app.circleci.com/workflow/cd15a152-0bf2-4af6-9df0-eae9438e497c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。未运行真实语音、Windows 桌面人工操作、COM 或 MSFS 2024。

## 2026-12-23 · MOD-01 / R01.04 · 事件 ID 持久去重

- 新增 `AtcProcessedEventRecord`、`IAtcProcessedEventStore` 与 `AtcProcessedEventJournalFileStore`（JSONL schema v1）。记录包括事件 ID、会话 ID、消息 SHA-256 和时间；不保存通话正文。内存保留最近 4096 条，文件超过 8192 条时压缩为最近 4096 条；单条/文件分别有 2048 字节/16 MiB 上限。
- `AtcSessionManager` 可选接收去重存储并暴露 `ProcessedEventPersistenceStatus` 与错误码。启动加载、成功处理后追加；重复/冲突继续按会话 ID 与消息哈希判断；加载、追加或压缩失败时转为 `Degraded`，只使用内存去重，不停止路由。
- Host 在本地历史可用时使用 `%LOCALAPPDATA%\ChineseAiAtcPro\processed-events.jsonl`；历史不可用时仍使用无持久存储的管理器。新增 5 项 `AtcProcessedEventPersistenceTests` 和 1 项 Host 工作区重启去重测试；Windows 核心回归过滤器加入新测试类。
- 本地 Core 1122/1122、Host.Core 95/95、Python 11/11；WPF Host Release 0 警告 0 错误。代码提交 [2bf37e2](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/2bf37e2799f792fa64f8b0809cf8a73d0ceef18f) 的 [CircleCI](https://app.circleci.com/workflow/cfe3c652-6568-4262-bb7f-752ef80db0e9) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- R01.04 仍为 🔄：重启不恢复会话 ID，新会话重用旧事件 ID 得到 `EventConflict`；自动遥测、自动交通准入、可信初始席位、跨进程飞行身份和实机验收仍未完成。

## 2026-12-23 · MOD-01 / R01.09 · 通话历史日期筛选与保留清理

- 合入 AI-A 保留清理实现（bundle `68ff47c`，主控 `221d92c`）与 AI-B 日期筛选实现（bundle `e13eda7`，主控 `514e1e2`）；两者均基于当时主线 `04a9536`。
- 新增 `CallHistoryRetentionPolicy`（MaxAgeDays/MaxSessions/MaxTotalBytes，至少一个规则）、`CallHistoryRetentionService`（Preview/Execute、可选活动会话 ID、时钟注入）和报告/条目模型；已完整校验的会话 JSONL 才进入清理，损坏/未知/链接/非法命名文件只报告不删除，活动会话不删除，删除失败不伪报成功。
- AI-B 的 `HostHistoryTimeFilter` 将本地日期边界转换为 UTC（结束日期按整天包含）；历史窗口显示日期筛选错误。新增 `HostHistoryTimeFilterTests` 6 项和 `CallHistoryRetentionTests` 10 项。
- 主控增加 `AtcSessionManager.GetRegisteredSessionIds`、`HostSessionWorkspace.ActiveSessionIds`、`HostHistoryWorkspace.PreviewRetention/ExecuteRetention`；`HistoryWindow` 新增“保留清理”页并执行预览、确认和结果展示；活动会话集合由主窗口传入；转换器增加保留动作/原因标签。Host 新增 2 项保留清理/活动会话测试。
- 本地验证：Core 1132/1132、Host.Core 103/103、Python 11/11；WPF Host Release 构建 0 警告 0 错误。Core 测试构建保留既有 CS1998 警告。代码提交 [f9e5e30](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f9e5e30b55fb40ea42b71a51a99ea8b8c7b6ab42) 的 [CircleCI](https://app.circleci.com/workflow/2ff311d3-cdbc-4e85-9a93-e30c65e28f47) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- R01.09 按原清单进入 ☑️；静态加密、云备份、历史会话恢复不属原清单验收范围；Windows 桌面操作和 MSFS 2024 实机验证暂缓。开发统计：模块 4/16/1/23，追踪项 20/47/1/72；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-01 / R01.04 + R01.10 + V01 · 离线子步合并

- R01.04 自动遥测阶段推断（新增 25 项测试）、R01.10 离线证据提供器组装（芝芝，新增 7 项）、V01 AI 候选意图离线收紧（芝芝，新增 6 项）合并完成；三项均保持 🔄，未打勾。
- 本地 Core **1169 通过 / 0 失败**、Host.Core **103/103**、Python **11/11**；Windows 验证用 TeamCity Cloud。
- 统计不变：模块 4/16/1/23，追踪项 20/47/1/72；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-01 / R01.04 离线完成 + MOD-02 / R17.01 台账校验

- R01.04 自动阶段应用/交通准入/初始席位/身份恢复完成；R17.01 台账导入冲突校验（芝芝）合入，映射仍 0/270。
- 本地 Core **1198 通过 / 0 失败**、Host.Core **117/117**、Python **11/11**；TeamCity Windows 验证。
- R01.04 打勾待用户决定；统计暂不变 4/16/1/23、20/47/1/72；电脑验证 0/19，完整验收 0/44。

## 2026-12-23 · MOD-01 / R01.04 打勾

- 用户决定 R01.04 离线范围完成打勾 ☑️；实机验证仍属电脑验证 0/19。
- 统计：模块 4/16/1/23，追踪项 21/46/1/72；完整验收 0/44。

## 2026-12-23 · MOD-02 / R17.02 + R17.03 + V02 离线子步

- 三项离线完成合并，均保持 🔄；本地 Core **1218/0 失败**、Host.Core **117/117**、Python **11/11**；TeamCity 验证后才打勾。
- 统计不变 4/16/1/23、21/46/1/72；电脑验证 0/19，完整验收 0/44。

## 2026-12-23 · R17.04 + R04.01 + R04.04 离线子步

- 三项离线完成合并，均保持 🔄；本地 Core **1243/0 失败**、Host.Core **117/117**、Python **11/11**；TeamCity 验证后才打勾。
- 统计不变 4/16/1/23、21/46/1/72；电脑验证 0/19，完整验收 0/44。

- 2026-12-24 R04.05 航向高度速度引导离线校验合入（重写版，经用户审核三点修正：当前状态只服务空中、高度提示带最小值、相对转弯航向未知拒绝）。Core 1259 通过/0 失败/1 既有 Inconclusive，Host.Core 117/117，Python 11/11。未接 MSFS 遥测/自动驾驶/语音/Host UI，R04.05 保持 🔄，电脑验证仍 0/19。

- 2026-12-24 R04.06 进近、复飞与交接离线评估+Host入口协调器合入（证据绑定、稳定门、低高度保护、手动复飞经协调器）。Core 1273 通过/0 失败/1 既有 Inconclusive，Host.Core 123/123，Python 11/11。Bridge 真实数据、界面调用、语音、COM切席未接，R04.06 保持 🔄，电脑验证仍 0/19。

- 2026-12-24 R01.04 补完真实入口接入：协调器接入 MainWindow（遥测准入/自动阶段/交通准入/手动经协调器/断开持久化重启恢复），身份日志跨进程锁，空速未知不填0不报假数字。Core 1277 通过/0 失败/1 既有 Inconclusive，Host.Core 127/127，Python 11/11。机场编号无可信来源、Bridge 无 IAS、实机未验，电脑验证仍 0/19。

- 2026-12-24 R04.07 跑道占用及地空冲突离线判定+Host入口合入（占用一致性、受信来源白名单、同跑道占用/双进近间隔/地空冲突 fail-closed 拒绝，手动经协调器）。新增 Core 16 项、Host 入口集成 5 项，Host.Core 132/132，Python 11/11。Bridge 无真实占用数据、界面未调用、实机未验；双进近落地间隔 90 秒与地面操作进近保护窗 120 秒为 lin 已确认的项目设计值。R04.07 保持 🔄 不打勾，电脑验证仍 0/19。

- 2026-12-24 R01.04 真实入口接入提交 fb8129e，TeamCity Run #12 Success（Host.Core 127/127，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/25）。电脑验证仍 0/19。
- 2026-12-24 R04.07 跑道占用及地空冲突提交 1f09da3，TeamCity Run #14 Success（Host.Core 132/132，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/29）。R04.07 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 R14.04 ATIS 播放 Host 入口离线提交 96bbed7，TeamCity Run #15 Success（Host.Core 136/136，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/31）。真实音频/语音未接，R14.04 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 R04.06 审核修复（芝芝只读对抗审核两条中等+四条低）：跑道与着陆许可证据来源改受信白名单（TrustedSimulator/OperatorConfirmed，随便填的来源按未知/无许可）；稳定门以上继续进近附带未稳定原因、话术降级明说不得着陆；跑道占用门上硬警告、门下及高度未知仍必复飞；复飞无高度时按公布复飞程序话术、不编造高度；协调器空航空器标识统一拒绝不抛空引用。交接塔台不等于落地许可。R04.06 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 R04.06 审核修复提交 47964b1，TeamCity Run #16 Success（Host.Core 137/137，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/33）。R04.06 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 V06 进近排序离线判定+Host入口合入（复用 R04.07 进近记录与 90 秒最小落地间隔，按预计落地时间排序、间隔不足累计延后建议、排序明说不是着陆许可，来源白名单/时效/绑定 fail-closed，手动经协调器）。新增 Core 12 项、Host 入口集成 4 项。Bridge 无真实进近 ETA 数据、界面未调用、实机未验。V06 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 V06 进近排序提交 0003cc6，TeamCity Run #17 Success（Host.Core 141/141，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/35）。V06 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 MOD-07/08 三项离线入口合入：R04.08 语音雷达引导（R04.05 校验后中文文本入统一音频队列，优先级/过期/同通道防重叠，来源白名单/时效 fail-closed，默认适配器如实未播放 ActuallyPlayed=false）；V07 可选自动驾驶联动（默认关闭、飞行员显式开启才联动，手动操作/接管立即解除，数据不可信/过期拒绝，指令模型明说未执行）；R04.09 统一接管协调（Core 注册表为权威状态，传播到已接入协调器的既有 SetPilotTakeover，手动功能保留，恢复自动须显式确认，未接入协调器逐名列出不冒充已停）。新增 Core 20 项、Host 入口集成 10 项。真实 TTS/自动驾驶/Bridge 数据、界面调用、实机均未接未验。R04.08/V07/R04.09 保持 🔄 不打勾；统计更新为模块 ☑️4/🔄19/⚠️1/☐20、追踪项 ☑️21/🔄55/⚠️1/☐63，电脑验证仍 0/19。
- 2026-12-24 MOD-07/08 提交 b7dca07，TeamCity Run #18 Success（Host.Core 151/151，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/37）。R04.08/V07/R04.09 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 MOD-09/10 六项离线入口合入：R05.01 地图图层组装（跑道/滑行道/机坪/机位图层、缩放平移状态、图层开关，无可靠几何空图层标注不编造坐标，WPF 真渲染未接）；R05.02 地景来源识别（默认/第三方一致才认定，冲突/未知降级不猜）；R05.09 按可靠几何重算（新几何重算滑行路线、旧路线失效标注，不可靠拒绝重算保留旧值标注失效）；R05.06/R05.07/R05.08 游戏内引导离线模型（绿色箭头方位/距离、HUD 文本、滑行道名/转弯/等待点/偏航判定，位置过期或不可信拒绝引导，默认如实未显示 ActuallyDisplayed=false）。新增 Core 9 项、Host 入口集成 5 项。真实几何/位置数据、WPF 与游戏内渲染、实机均未接未验。六项保持 🔄 不打勾；统计更新为模块 ☑️4/🔄20/⚠️1/☐19、追踪项 ☑️21/🔄61/⚠️1/☐57，电脑验证仍 0/19。
- 2026-12-24 MOD-09/10 提交 8ac9f0b，TeamCity Run #19 Success（Host.Core 156/156，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/39）。六项保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 MOD-12/14/15 十一项离线入口合入：R06.01/R06.03 SimBrief 离线解析（未授权/过期/撤销拒绝读取，凭据只存引用不入日志，合成样本标注，字段缺失标注不猜，未接真实网络 ActuallyFetchedFromSimBrief=false）；R06.05/R06.06/R06.07 AIRAC 兼容（周期不一致冲突提示不静默选边，航点缺失明说，单一替代自动替换并明说替了什么，多候选须飞行员确认，无候选保留原航点不伪造）；R07.01–R07.06 机模兼容（默认/付费/修改版分类，FMS/电台/自动驾驶/襟翼/起落架/状态检测能力档案，未知按不可用，单项缺失隔离降级不拖停 ATC，付费授权不绕过、修改版未核实降级）。新增 Core 11 项、Host 入口集成 3 项。真实 SimBrief 网络、真实导航数据、实机均未接未验。十一项保持 🔄 不打勾；统计更新为模块 ☑️4/🔄23/⚠️1/☐16、追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证仍 0/19。另修 CI 过滤器：Host 测试类不在 Core.Tests 工程，原 Host 类过滤无匹配，已移除（Host.Core 全量运行覆盖）。

## 2026-12-24 · MOD-12/14/15 审查整改第一批

- R06.01/R06.03：新增 SimBrief 官方 latest OFP HTTPS 读取适配器，显式用户操作和同意、无密码、固定端点、取消/超时、禁 DTD、有限响应大小；WPF 主窗口按选定会话打开预览。原文航路 token 不充作已解析导航点；非法 AIRAC 明示未知；异步结果会话代次变化时拒绝。仅预览、不激活、不写电台。公开接口并非账号所有权认证；真实账号网络待验证。
- R06.05–07：三来源独立周期、逐出现位置导航身份与航段证据；新旧周期可兼容，名称列表不能冒充证据，替代歧义/身份冲突/航段缺失整条原计划保留，非连续重复保留。实际导航适配器、可信映射及区调接线仍待开发。
- R07.01–06：未知及缺档机模保留基础 ATC，免费第三方分类，通用接口能力和受保护专用能力隔离；真实机型探测和实际功能控制仍待开发/实机。
- 新增/改写离线回归及 Host 会话预览入口；TeamCity 尚待本提交验证，未执行实机；11 项仍为 🔄，不改变既有开发统计与电脑验证清单。

## 2026-12-24 · MOD-12 / R06.01、R06.03 飞行计划接入第二批

- Host SimBrief 网络/离线预览统一经 ReviewPreview：绑定当前航空器键、会话 ID，复用航司目录呼号标准化，呼号不一致拒绝导入预览，不覆盖原会话。读取既有机场目录及 MSFS 映射账本，复用两个验证器；仅唯一已审核设施 ICAO 可转换为项目机场 ID。WPF SimBrief 窗口显示起降及备降匹配结果。未匹配保留预览，不能激活；账本身份匹配不等于当前地景可用。
- 新增跨呼号与未审核/异常账本回归，尚待对应 TeamCity 构建结果。现有映射 0/270，真实航路解析、AIRAC 适配、自动区调责任、机模探测及实机仍未完成；11 个追踪项继续 🔄，统计不变。未新增清单编号。

## 2026-12-24 · MOD-12 / R06.03 航路语法解析（离线子范围）

- 新增 SimBrief 航路语法解析器与结构化模型，输出航点/坐标/航路/DCT/限制/程序/未知元素和航段；未知项、无航段限制、程序边界不猜测、不静默丢弃，不伪造直飞段。可信导航身份未接入，`NavigationValidated=false`，计划仍仅预览。
- Host 预览与 WPF SimBrief 窗口显示语法问题和航段摘要；呼号/会话绑定与机场匹配策略不变。
- 本地验证：Core 1358/1358、Host.Core 161/161、Python 11/11、WPF Release 0 警告 0 错误；首次全量 Core 出现既有 Bridge open-ack 超时，重跑通过。代码提交 `6a9cfb5` 已推送；GitHub 状态为 success：TeamCity 主构建 #51、Job 1 #52 均成功。
- R06.03 保持 🔄；统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。

## 2026-12-24 · MOD-12 / R06.03 SimBrief OFP 导航日志解析（离线子范围）

- 新增 `SimBriefNavlogParser` 与 `SimBriefNavlogFix`、`SimBriefNavlogParseResult`；`SimBriefPlanResult.Navlog` 保存 OFP 提供的原始点。最大 5000 点；缺失导航日志、缺失标识、缺失/非法坐标和截断均显式报告，不猜测、不补值。
- `SimBriefLatestPlanProvider.ParseDocument` 附加导航日志结果，出现导航日志问题时把已解析计划降为 `ParsedWithWarnings`；WPF SimBrief 预览显示点数、前 6 个原值点，并注明未与导航数据库核对。
- 新增 4 项 Core 测试；本地 Core **1362/1362**、Host.Core **161/161**、Python **11/11**、WPF Host Release **0 警告 0 错误**。真实 SimBrief 网络、可信导航数据、真实 COM、Windows 与 MSFS 2024 均未验证。
- R06.03 保持 🔄：导航身份校验、程序有效性、完整交互与实机验收仍未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整产品验收 0/44。
- 提交 `3217544` 已推送；GitHub 状态为 success：TeamCity 主构建 #55、Job 1 #56 均成功。

## 2026-12-24 · MOD-14 / R06.05–07 AIRAC 待确认替代结构化

- 新增 `AiracPendingConfirmation` 和 `AiracCompatibilityResult.PendingConfirmations`；多候选未经飞行员确认时保留原计划，并结构化返回原航点、证据已核验目标和去重候选。飞行员确认证据目标后结果兼容并清空待确认；错误确认仍拒绝；单一候选自动替代规则不变。
- 新增 1 项 Core 测试；本地 Core **1363/1363**、Host.Core **161/161**、Python **11/11**、WPF Host Release **0 警告 0 错误**。未接真实导航数据、真实机模探测或实机；TeamCity 主构建 #59 与 Job 1 #60 均成功。
- R06.06 保持 🔄：真实导航候选来源、界面确认交互与实机验收仍未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整产品验收 0/44。

- 提交 `956a41f`（`[windows-test] MOD-14 R06.06 expose structured AIRAC pending confirmations`）已推送；GitHub 状态为 success：TeamCity 主构建 #59、Job 1 #60 均成功。

## 2026-12-24 · MOD-14 / R06.07 候选证据必须包含已核验目标

- 替代时若调用方候选列表非空但不包含已核验目标，返回 `AIRAC_TARGET_NOT_CANDIDATE` 并保留原航路；飞行员确认该目标也不能绕过。未提供/空候选时维持单一证据目标自动并明说的既有规则。
- 新增 1 项 Core 测试；本地 Core **1364/1364**、Host.Core **161/161**、WPF Host Release **0 警告 0 错误**。R06.07 保持 🔄（真实导航数据待接），统计不变；TeamCity 结果 success（主构建 #63 / Job 1 #64 均成功）。

- 提交 `68dc497`（`[windows-test] MOD-14 R06.07 reject candidates that omit resolved target`）已推送；GitHub 状态为 success：TeamCity 主构建 #63、Job 1 #64 均成功。


## 2026-12-24 · MOD-14 / R06.05–07 OFP 兼容预览绑定（离线子范围）

- HostFlightPlanCoordinator.CheckPreviewAirac 新增会话、OFP 航路语法、导航日志顺序及 SimBrief 周期一致性校验，再复用 AiracCompatibilityEvaluator；保留既有 CheckAirac 接口。结果仅预览，不激活、不写 COM。新增 Host 拒绝路径回归测试。
- 本次未运行本地测试，TeamCity 待核实；真实导航适配器、可信证据来源、界面调用及同会话预览版本管理仍待完成。R06.05–07 保持开发中，不改变统计。

- 2026-12-24：MOD-14 / R06.05–07 离线子范围增加同会话 OFP 预览版本管理。`HostFlightPlanResult.PreviewVersion` 记录已接受预览版本；`HostFlightPlanCoordinator.CheckPreviewAirac` 仅允许当前会话最新版本，旧版本、跨会话或手工构造的无版本预览被拒绝，被拒绝的 OFP 不覆盖当前已接受预览。WPF SimBrief 预览显示版本号；仍不激活计划、不写 COM。新增 4 项 Host.Core 测试；本地 Core 1364/1364、Host.Core 165/165、Python 11/11、WPF Host Release 0 警告 0 错误。R06.05–R06.07 保持 🔄（真实导航适配器、可信周期证据、界面调用和实机验收未完成），统计不变；补记 `922f058` 的 TeamCity 主构建 #69 / Job 1 #70 均 success；本次提交 `f55b51f` 的 TeamCity 主构建 #73 / Job 1 #74 均 success。

- 2026-12-24：MOD-12 / R06.01 增加 SimBrief 用户名可选本机保存（离线账号配置子范围）。`HostSimBriefSettingsWorkspace` 仅在用户勾选时保存用户名，schema v1 文件只含版本与用户名；不保存密码、令牌或授权。WPF SimBrief 预览窗口加载/清除用户名，但每次读取仍必须主动勾选授权。新增 8 项 Host.Core 测试；本地 Core 1364/1364、Host.Core 173/173、Python 11/11、WPF Host Release 0 警告 0 错误。真实 SimBrief 网络、账号所有权验证、完整授权管理与实机未完成；R06.01 保持 🔄，统计不变；提交 `b71a0df` 的 TeamCity 主构建 #77 / Job 1 #78 均 success。

- 2026-12-24：MOD-15 / R07.01–06 增加机模标题自动读取与兼容声明入口（离线子范围）。`BridgeAircraftIdentityReader` 只读取当前、未过期的 Bridge 遥测 `aircraft`（SimConnect `TITLE`），不据此推断默认/付费/修改版分类或能力；`AircraftCompatibilityWindow` 由操作员明确声明分类、付费许可、修改版核实和专用/通用能力，再调用现有兼容性评估检查降级；主窗口“机模兼容...”入口已接入。新增 5 项 Core 测试；本地 Core 1369/1369、Host.Core 173/173、Python 11/11、WPF Host Release 0 警告 0 错误（Core 构建保留既有 CS1998 警告）。R07.01–R07.06 保持 🔄：真实机模探测、付费授权取得、修改版核实、接口能力探测、实际功能控制与实机验收未完成；统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。提交 `210e67e` 已推送；GitHub 状态为 success：TeamCity 主构建 #81、Job 1 #82 均成功（日志页面仍需 TeamCity 登录）。


- 2026-12-24：MOD-15 / R07.05–06 增加机模身份变化清理（离线子范围）。`BridgeAircraftIdentity` 增加 `ProcessInstance`、`Generation`、`SourceKey`；`AircraftCompatibilityWindow` 每 2 秒刷新当前身份，标题、Bridge 进程或连接代次变化，或遥测过期/缺失/非法时，清空旧分类、授权、修改版核实、能力声明及检查结果，避免继承旧机模声明；同身份保留声明。定向 6 项 Core 测试通过；Core/WPF Release 均 0 警告 0 错误；真实机模探测、受保护接口、COM 和实机仍未验证。R07.01–R07.06 保持 🔄；统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。提交 `e679870` 已推送；GitHub 状态为 success：TeamCity 主构建 #85、Job 1 #86 均成功。

- 2026-12-24：MOD-12 / R06.01 离线子范围增加本机 OFP XML 导入。`HostFlightPlanCoordinator.ImportOfflineOfpFile` 仅接受操作员显式确认的本机文件，执行 8 MB/8M 字符上限与 DTD 禁用，解析后仍进入现有预览流程；不发起网络请求、不激活计划、不写 COM。WPF SimBrief 窗口增加对应入口。新增 2 项 Host.Core 回归；本地 Host.Core 175/175、WPF Host Release 0 警告 0 错误；R06.01 保持 🔄（真实网络与账号归属未验证），统计不变。提交 `f4ba2f4` 已推送；GitHub 状态为 success：TeamCity 主构建 #89、Job 1 #90 均成功。

- 2026-12-24：MOD-14 / R06.05–07 离线子范围增加 AIRAC 替代人工复核界面。`HostAiracReviewWorkspace` 丢弃调用方预置确认，只允许对证据确定的待确认目标逐项确认或重置，基线失效则清空旧确认；`HostAiracEvidenceFile` 以 256 KiB、严格成员和深度限制读取操作员证据 JSON，不验证来源真实性；WPF `AiracReviewWindow` 提供文件读取与确认/重置。仍不激活计划、不写 COM。新增 4 项 Host.Core 测试；本地 Host.Core 179/179、WPF Host Release 0 警告 0 错误；R06.05–R06.07 保持 🔄，统计不变。提交 `e5947e7` 已推送；GitHub 状态为 success：TeamCity 主构建 #91、Job 1 #92 均成功。

- 2026-12-24：MOD-15 / R07.05–06 离线子范围增加机模能力声明本机档案。`HostAircraftProfileWorkspace` 以 schema v1 保存标题、类型、分类和六类能力声明，最多 100 条、严格 JSON、256 KiB 上限、原子写入；不保存付费授权或修改版核实，加载后仍需操作员重新确认。WPF 窗口增加保存/加载/删除档案入口，加载会清空旧检查结果；身份/连接代次清理规则保持。新增 5 项 Host.Core 测试；本地 Host.Core 184/184、WPF Host Release 0 警告 0 错误。R07.01–R07.06 仍为 🔄，统计不变；提交 `22ea6b8` 已推送，但 TeamCity 主构建 #95 / Job 1 #96 为 failure，原因待查、不能视为通过。

- 2026-12-24：MOD-12 / R06.01 离线子范围增加 SimBrief 本机授权授予/撤销。`HostSimBriefAuthorizationWorkspace` schema v1 仅保存用户名派生引用和授予/到期/撤销时间，不保存用户名/密码/令牌；严格 JSON、16 KiB 上限、原子写入；网络 `FetchAsync` 现在要求有效授权并校验用户名引用匹配，失败不发送 HTTP。WPF 增加授予 30 天/撤销/清除和状态显示，每次读取仍须勾选同意；离线 OFP 仍使用合成标记。新增/更新 Core 与 Host.Core 测试；本地 Core 1372/1372、Host.Core 188/188、Python 11/11、WPF Host Release 0 警告 0 错误。R06.01 仍为 🔄，统计不变；提交 `5572dd8` 已推送，TeamCity 主构建 #97 / Job 1 #98 待核实。
- 2026-12-24：MOD-14 / R06.05–07 增加 SID/STAR 同名内容冲突检查。`AiracCompatibilityEvaluator` 要求 FMS/MSFS/SimBrief 三源对已请求 SID/STAR 的航段身份序列一致，缺证据/非法/同名不同内容均拒绝并保留原计划；Host 复核从绑定预览读取程序名。新增/更新 Core 与 Host.Core 回归；本地 Core 1377/1377、Host.Core 192/192、Python 11/11、WPF Host Release 0 警告 0 错误。R06.06 保持 🔄；统计不变（模块 4/23/1/16，追踪项 21/72/1/46，电脑验证 0/19）。提交 `47d1be2` 已推送，TeamCity 主构建 #105 / Job 1 #106 当前 pending。

## 2026-12-25 · MOD-28 抢占/过期 Host 控制台接入（离线子范围）

- `HostAudioPlaybackWorkspace` 新增按通道 `StartNext`、`ConfirmStopped`、请求级 `InterruptionPolicy`/`ExpiresAtUtc` 入队参数，并把停止确认状态汇总到所有活动通道；WPF 音频控制台加入启动通道、中断策略、过期秒数与“确认已停止”按钮。
- Host.Core 新增 2 项回归（重播重排、取消丢弃、过期清理、非默认通道抢占确认）；本地 Host.Core **253/253**、Core **1475/1475**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- 提交 `2be0f97` 已推送；GitHub Actions 运行 [#51698586790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51698586790) 已成功（Linux acceptance、Windows acceptance 均 success）。R13.02/R13.03/R13.04/R13.05/R13.08 保持 🔄；PTT 打断、已播片段继续、真实音频物理停止与实机仍待完成；电脑验证 0/19。统计不变：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️38/🔄81/⚠️1/☐19；完整产品验收 0/44。

## 2026-12-25 · MOD-28 R13.05 消息过期完成审计

- 依据 `GlobalAudioQueue` 的 UTC TTL、`2be0f97` 的 Host 过期设置与不启动行为、`HostAudioPlaybackWorkspaceTests` 回归及 CI #51698586790，将 R13.05 标记 ☑️（离线队列范围）。真实音频播放中的过期和物理停止仍属电脑验证。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️39/🔄80/⚠️1/☐20；电脑验证 0/19；完整产品验收 0/44。MOD-28 仍为 🔄（R13.02/R13.03/R13.04/R13.08 继续待完成）。
