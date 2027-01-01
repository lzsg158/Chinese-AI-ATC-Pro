## 2027-01-01 · 开源移植第六、七批

- 一键跑道/等待点几何候选及实时滑行箭头接入现有 2D 地图。先查 [开源移植总报告](OPEN_SOURCE_PORTING_REPORT.md) 和本次 CI；没有完整游戏证据不增加验收。独立许可链保留。

## 2027-01-01 · 开源复用第五批：StormATC 地面位置和路线进度

- 最新工作：MainWindow → AirportGroundMapWindow → LiveGroundMapLoader（按进程、代次、航班、机场关联）→ HostAirportGroundMapWorkspace → StormTaxiSurfaceAdvisor → 地面位置文本、空机位候选预填、LocalTC 黄色虚线候选进度。完整 MIT 来源在 THIRD_PARTY_NOTICES.md；不移植上游数据、UI 或真实运行规则。
- 下一轮优先检查真实 CI；仅全部通过自动发行。不重复开发同一定位、短路搜索或重复导入机场数据。后续核验开放许可的滑行引导/跑道选择源码及可复用入口，先与现有独立审查/复诵边界比较。EFB 不扩展；游戏内滑行引导和真实飞机相容性尚未完成。

## 2027-01-01 · 开源复用优先：第四批，实时地面候选路线（待 CI）

- lin 要求优先移植成熟开源逻辑，不需当前用户电脑操作；EFB 保留并暂停扩展。基线 b572353/v0.1.180，main only。源码依据和版本见 THIRD_PARTY_NOTICES.md。
- 链路：MainWindow 2D 机场地面图按钮 → LiveGroundMapLoader → 既有 LocalTcAirportFacilityCache / HostAirportFacilityGeometryService.ParseFacilityLines → 原始 point/parking/path 索引 → LocalTcTaxiPreviewGraph → HostAirportGroundMapWorkspace.PlanTaxiPreview → AirportGroundMapSurface 黄色虚线。选定机位至选定等待点自动搜索，不伪造跑道/起点或审核输入。
- 这是几何候选（无真实方向、性能、拥堵、独立许可审核），不注册到 ReviewedTaxiGraph，不改原受审核规划/许可/复诵/COM。旧地图/重新加载/导入/失败清空；关闭路段、未知节点和跨跑道线过滤；不沿用旧图。真实 MSFS/WPF 运行未验。
- 下一批先核查 StormATC 实际滑行许可链及 LocalTC runway_use 的跑道建议算法与现有进场/离场审批；不得重复已覆盖逻辑，不导入外部机场/真实频率/导航数据。

## 2027-01-01 · 独立 EFB 应用本机构建与下降程序审核材料（待 CI / MSFS 验收）

- 新增原创中文 EFB App/AppView 源码、图标、`build-efb-terrain.mjs`（prepare/build/verify/install）。复用官方本机 MSFS 2024 SDK EFB 样板的注册入口、npm 构建和 Copy 包工程，独立命名 `ChineseAiAtcTerrainApp` / `chinese-ai-atc-terrain-efb`，在新工作目录复制 SDK 样板而非修改原文件；支持 SDK Package Tool 构建。校验 layout 文件长度、命名空间、应用协议与图标，安装复制回读 SHA256，拒绝覆盖同名插件或原厂文件。样板结构/入口不兼容时明确失败。统一包仅附原创源码与本机构建工具，不含 SDK 样板、SDK 二进制或预编译 EFB 成品；真实 SDK 构建、游戏加载和响应须在 Windows 实测。
- 复用原有唯一游戏 STAR 航点/过渡匹配，保留完整选定路径坐标、实际程序名称、原始 SDK 归一化限制及唯一 OFP 绑定索引；Host 新增 `HostDescentProcedureReviewMaterial`，要求确切活动计划对象及 SHA256、当前游戏目的地、跑道、单一程序路径及每航段完整高度比对记录。版本不同、未知限制和冲突保留为审核材料，主窗口仅在实时同航班、计划、会话及新鲜遥测条件下显示总结，不注册可信走廊、不签发许可。未改变许可、复诵、COM、交通与独立连续地形/障碍物审核门。
- 本轮未新移植第三方 ATC 代码、未删除原业务代码或写入机场、频率、真实程序数据，PC 验收统计不变。新增 6 条 Node 合成 SDK 与包校验回归、1 条 Host.Core 游戏 STAR 审核材料回归；双平台 CI 以实际结果为准。

## 2027-01-01 · 下降地形 EFB 生命周期和巡航预检（待 CI / MSFS 验收）

- 依据 MSFS 2024 官方 EFB AppView 生命周期与 CommBus 文档，新增独立 EFB 集成 hook（含 TypeScript 声明）：首次打开/恢复启动，暂停/关闭停止应答，重新打开复用单次 SDK 注册、拒绝迟到查询及过期视图；缺失 SDK 或部分注册失败不伪造数据、不重试重复注册。统一包附源码和 SDK 模板对接步骤，未宣称 SDK 应用已编译或已安装。未修改原飞机/仪表。
- 生产主窗口在新鲜本机、当前计划、区调巡航时用原 Bridge 协议查询一个真实游戏地形点，提前显示通道可用/不可用；失败约 1 分钟重试，成功约 2 分钟复检，TOD 预告/窗口切换原完整 21 点诊断（不等待探针冷却）。结果复核进程、代次、航班、会话、计划、巡航状态及新鲜遥测；零海拔有效，不将失败当零。探针和诊断都不参与许可审核。
- 本轮未修改机场、频率、真实 COM、许可、复诵与独立走廊/交通授权，未删除原代码或新移植第三方项目；无 SDK 成品、连续地形/障碍物独立审核来源、Windows/MSFS 实测仍待完成，PC 验收统计不变。新增 JS 生命周期与 Host.Core 单点严格响应回归，CI 结果以实际运行记录为准。

## 2027-01-01 · 新旧机场身份入口整合（待 CI / MSFS 验收）

- 主窗口使用同一个 `HostLivePlanAirportIdentity` 单航班来源：已激活的本机计划 → 新鲜遥测绑定进程、连接代次、飞行序号、会话、计划对象 → 现有 PC-01 按 ICAO 查询起飞/目的设施 → 唯一项目身份、跑道、坐标和显式目录选择校验 → 完整成对发布。任何缺项、冲突或晚到结果拒绝；换计划、换飞行、断线或代次变化清空。与现有 LocalTC 设施缓存共享查询；不写持久化账本、不伪造已审核记录。
- 生产许可组合及显式 V2 移交组合的路线来源和独立核对方，都从同一实时计划机场对读取；不再加载历史账本或在实时失败时回退目录 ICAO/历史映射。默认仍不启用 V2 真实 COM，不改变任何许可、复诵、交通或电台授权门。
- 飞行计划预览如实显示激活后实时核实；自动航路材料采用同一机场对作为端点（显式选定项目编号的手动计划仍可保留原离线材料路径，不算模拟器身份）。历史已审核城市地理锚点仍独立用于离线 ACC 划分；不拿两个机场推造全国扇区。若与实时端点身份冲突则阻断；缺锚点仍不能自动完成材料。目的地介绍改用当前计划绑定；实时机场工作区不再执行重复的旧账本识别。
- 本轮未删除历史映射文件、扫描、覆盖、离线调试工具及其测试；离线组合入口保持兼容。未移植新开源项目，未改写机场、频率或空域数据。无 ICAO 的手动目录计划只能作为离线计划，后续须补游戏端机场身份选择绑定。实时身份不证明导航周期、地景完整、跑道许可或 PC-01 全国验收。
- 新增回归：完整绑定、错误/缺失/歧义、同一机场、显式项目编号冲突、异步迟到、切代次、断连、拒绝旧映射回退、无账本许可/V2 组合、路线来源与独立端点绑定以及锚点冲突。全量 C#、Windows/WPF 以实际 CI 为准；未改变 PC 验收统计。

## 2027-01-01 · MSFS 地形取样与下降诊断（未进行实机验收）

- 依据 MSFS 2024 官方 Profile Cut / CommBus SDK，新增 `--terrain-samples` 独立只读 Bridge 查询、游戏端 JavaScript 适配器及 Host 严格批次解析器。每批 1–20 点，按请求 ID、来源、单位、结果数量绑定；超时、缺项、重复、错误单位或断连拒绝整批，任何失败不生成默认海拔。
- MainWindow 从当前本机、已激活飞行计划和 TOD 预告/窗口进入取样：沿 OFP 计划下降点前 5 至后 25 NM 每 5 NM 取中心/左右各 5 NM 的点，共 21 点；按当前进程、连接代次、飞行序号、会话和计划重新核对后，仅显示最高观测海拔；游戏程序高度/速度比对继续使用已有唯一程序路径报告。
- 采样是开发侧选择的诊断窗口，不是连续地形/障碍物证明，也不是已审查程序或下降安全高度。无独立通道审查与获批交通间隔政策时，默认主动下降许可继续拒绝。未修改机场/频率数据或飞机控制。
- 一体化包包含 panel 集成源码与说明，不是已安装可运行的 Community 包。后续须完成游戏仪表部署与 MSFS 2024 实测，验证响应单位/顺序、断线和地景兼容，并确认连续地形、障碍及程序证据方案。PC 验收计数不变。CI 待实际运行确认。

## 2026-12-30 · PC-17 在线更新发布闭环（待 CI 和实机验证）

- 修复构建始终使用 0.1.0、仅 Actions ZIP 未上传更新清单/发布 Release 的缺口：CI 统一递增版本，双平台通过后上传已校验 ZIP 与 feed，draft 回读验证后发布 latest；陈旧提交不发布。
- 更新器新增包内版本/文件哈希校验、大小和路径保护、覆盖前备份、失败回滚，不全局结束 Bridge 进程；Windows 临时目录脚本测试覆盖正常替换和人为注入复制失败后恢复，设置保留。
- 未修改机场、登录授权、主窗口布局、SDK 和业务功能。不创建分支。真实旧版到新版升级和 MSFS 实机回归未验证，PC-17 与 PC-01 不提前打勾；旧更新器首次升级无新回滚保护。

# Project Handoff

Last updated: 2026-12-30


## 2026-12-30 · UI 第四批 + PC-01 运行时识别集成（离线，未实机验证）

- 合并芝芝 UI 第四批（3035b74，记录与设置组整改）与 PC-01 运行时动态识别（48438e7，Bridge 按需设施、无账本可识别）；冲突并集保留各方记录，PushbackWindow 冲突保留 PC-21 手动/关窗不取消语义单份文案，电脑验证 6/22 不回退，PC-01 171/270 部分不变。
- Host 接入：新增 `HostPc01BridgeFacilitySource` 实现 `IPc01BridgeFacilitySource`（nearby 走 `--airport-nearby` 协议 v1、by-ident 走 `--airport-facility`，fail-closed），`HostPc01RuntimeLinkage` 节流 `IdentifyCurrentAsync`、飞行计划 `ResolveFlightPlanIdentAsync`、`NotifySceneryChanged`、重连 `InvalidateFacilityCache`；`MainWindow` 一键连接建联动、遥测坐标触发识别记日志、断连失效缓存。Bridge C++ 与真实 MSFS 未实机验证。
- 测试：新增 Host.Core 3 条；Host.Core 全量见 TESTING 本批记录；WPF Host Release 构建 0 警告 0 错误。本地提交未推送。

## 2026-12-30 · PC-21 可选自动推出离线落地（共享实例联动，未实机验证）

- 共享实例+主窗口驱动：此前每次打开模态推出窗口都新建 `HostAutoPushbackWorkspace`，关窗即丢自动模式/去重/停止能力，同一许可重开可重复 START，推出中接管不可达也不撤销。现在 `MainWindow` 构造期建唯一共享工作区（key 固定 `BridgeUserAircraftSessionTracker.AircraftKey`）并经薄封装 `HostPushbackLinkage`（重入守卫、状态/文案跃迁回调记日志、`Revoke`）由现有 500ms Bridge timer 驱动 `ObserveAndAutoStartAsync`；断连/未连接/无遥测分支也 `Observe`/`Revoke` 撤销。`PushbackButton` 只把同一实例交给非模态单实例复用的 `PushbackWindow`（窗口定时器只观察渲染），XAML 仅文案最小改（手动不需勾选自动、关窗不取消）。未改全局 UI 布局，未碰 PC-01，未改 PUSHBACK 协议。
- 工作区修复：去重改 `HashSet<(SessionId,ApprovalId)>` attempted 永不因代次/会话/遥测中断清除，终态仅新 approval 门全过才回 Ready；发命令时捕获绑定快照（key/SessionId/ApprovalId/VerifiedAtUtc/ProcessInstance/Generation/flightSequence），每次 Observe 与 await 后复核，复诵须 SessionId 一致、VerifiedAtUtc 非未来且自动年龄 ≤120 秒（手动可放宽年龄但仍同会话同阶段），key 强制 `sim:user`。手动/自动分离：`StartAsync` 手动免 AutoEnabled、其余门不变，`CanStart` 不要求自动，自动 tick 仍要求自动模式，与 `PC_TEST_GUIDE` PC-21 第 3 步一致。撤销完整化：`UpdateMotion` 每 tick 查飞行员接管（不论 AutoEnabled，关自动不停完成检测），接管/失联/代次变化撤销自动判 Failed 且不盲发 STOP（翻转旧语义）；`_stopMayBeNeeded` 在 START 已接受或结果未知时置位，绑定当前进程/代次/flightSequence 时 `CanStop` 保持至 STOP 接受；START 在途 STOP 排队、结果确认后执行一次；send 异常/取消/回执超时归未知结果不卡死 Requesting 且不重试；写前拒绝（not_connected/stale 等）不消费许可、自动不重试、允许手动重试。
- 遥测严格化：`paused` 必须为 JSON 布尔（缺失/null fail-closed，不再默认 false），新鲜度用 `CurrentAgeSeconds<=2`（可注入年龄函数供测试），JSON generation 须与观测 Generation 一致，flightSequence 必填，航向环绕取最小角判运动，`Publish` 用真实 paused 算 `CanStart`。Core `RequestPushbackAsync` 的 STOP 豁免遥测新鲜度门（START 仍严格），使可能仍在推的飞机在遥测过期时仍可停。
- Bridge 小修 `sdk/bridge.cpp`（本机无 Windows/SimConnect SDK，未能编译验证，如实标注；改动最小保守）：START 新增地速门（未知/非有限/>2kt 拒 `moving_or_unknown`）；STOP 豁免暂停/on-ground/速度/新鲜度守卫（仍 id 单调/代次/active/已映射/sim 运行）；地速 >5kt 或离地不再静默清 `pushbackActive`，只由显式 STOP 或代次/飞行重置结束。`pushback_protocol_test.cpp` 本机 g++ 编译运行通过。
- 测试：新增 Host.Core 16 条（手动免自动其余门拦、共享实例同 approval 不重 START 且 STOP 一次、终态新 approval 可推旧不可、代次+遥测中断不复活、推出中接管撤销不发 STOP 且 CanStop 保留显式 STOP 一次、关自动仍完成检测、START 在途 STOP 排队、send 异常/回执超时未知结果 CanStop 不重试、写前拒绝自动不重试手动可重试、await 期间绑定变化回执不置 Started、复诵过期自动不启手动可启、复诵 SessionId 不符/未来时间/paused null/paused true/年龄 >2/generation 不一致不 Ready、非 sim:user 不 Ready、航向环绕、Linkage tick/跃迁/Revoke）；既有 7 条夹具同步 sim:user/flightSequence/稳定进程/注入遥测年龄。Host.Core 全量 631/631（反射运行器完整口径含 DataRow/DataTestMethod，vstest 沙箱受限，CI 为准），WPF Host Release 构建 0 警告 0 错误。Core `PushbackUsesPrivatePipe...` 子进程夹具用例在本沙箱改动前后均 TaskCanceled 失败（既有环境限制，非本次回归），CI 为准。真实 `TOGGLE_PUSHBACK`、真实推移动、Bridge C++ 编译与 Windows 界面人工核对未验证，PC-21 仍部分/待验不勾选，电脑验证 6/22 保留。本地提交未推送。

## 2026-12-30 · PC-20 真实 AI 候选端点离线落地（离线 stub，未实机验证）

- 新增 Host.Core `HostAiCandidateComposition`（`HostAiCandidateCompositionFactory.Create(readEnvironment, httpClient?)`，模式 `OfflineDemo|HttpOpenAiCompatible|InvalidConfiguration`）补齐生产入口缺口：此前 `MainWindow.BuildAiProvider` 在配置错误时静默降级离线演示、复选框固定“AI 候选（离线演示）”、启动不显示模式，且 HTTP 设置超时 20 秒与会话管理器默认 3 秒分裂、真实端点慢于 3 秒会被误杀。现在四个配置变量（`CHINESE_ATC_AI_MODEL`、`CHINESE_ATC_AI_ENDPOINT`、`CHINESE_ATC_AI_API_KEY_VARIABLE`、新增 `CHINESE_ATC_AI_TIMEOUT_SECONDS` 整数 1–30 默认 10）全缺失才用明确标注的离线演示；任一出现即按真实端点意图校验：模型必填、端点须 HTTPS 且无 userinfo/query/fragment（缺省用 OpenAI 默认端点）、密钥变量名合法且其值非空（只判有无、不存值），任一不满足为 `InvalidConfiguration` 且 Provider=null、绝不回退演示。同一超时同步写入 `AiProviderSettings.TimeoutSeconds` 与管理器 `providerTimeout`（经 `HostDialogueWorkspace.SendAsync` 新增参数转发），`AiProviderSettingsValidator` 同步收紧（端点 userinfo/query/fragment 拒绝、超时 1–30、模型不含空白/控制字符）。
- 界面如实显示模式：`MainWindow` 删除 `BuildAiProvider` 改持有组合结果，复选框文案按模式为“AI 候选（离线演示）/（真实端点）/（配置无效，已禁用）”，无效时禁用并在状态行与启动日志显示原因，等待文案带 `SafeStatusText`（仅模式、scheme+host、模型、超时、密钥已配置与否，不含端点路径/query/密钥）；XAML 仅改复选框默认文案与提示。未改全局 UI 布局，未碰 PC-01。
- HTTP 提供方收紧：prompt 中英双语、严格 JSON、intent 只能是非 Unknown 枚举名（不再把 Unknown 列为可选却解析拒绝）、说明中文口语语义（如“挪一下”=RequestTaxi）、要求省略呼号、数值仅飞行员明说才填；请求附语言/席位/阶段上下文但不发会话呼号，中文以 UTF-8 直出。候选严格类型解析：字段类型错、intent 为数字/数字字符串/Unknown、confidence 缺失整单拒绝（不再静默丢弃畸形字段），保留代码围栏剥离与 256 KiB 上限；缺密钥不发请求。
- 测试：新增 Host.Core 10 条（无变量明确演示、完整 HTTP 状态不含密钥/路径哨兵且超时同步、默认值、自定义密钥变量、19 类无效配置全部禁用非演示且状态不含密钥/query 哨兵；stub HTTP 经 `HostDialogueWorkspace` 入口发“CCA1234，我这边想把飞机挪一下。”→ Accepted/RequestTaxi、`ProviderId=http-chat:test-model`、审计序列化不含密钥/路径/query 哨兵、500 与超时回退确定性、已知意图 handler 0 次、无效配置纯确定性不调用演示）与 Core HTTP 4 条（请求含中文与上下文不含呼号/密钥、严格类型畸形整单 null、围栏可解析且缺密钥 handler 0 次、校验器拒绝端点凭据/query/fragment 与超时 31）；Host.Core 全量 615/615（反射运行器完整口径含 DataRow，vstest 沙箱回环受限，CI 为准），Core AI 候选相关 34/34，WPF Host Release 构建 0 警告 0 错误。真实端点、真实凭据、中文候选质量与 Windows 界面人工核对未验证，PC-20 仍部分/未验证不勾选，电脑验证 6/22 保留。本地提交未推送。

## 2026-12-30 · PC-18 家庭/网吧发布验收与凭据清理加固（离线，未实机验证）

- 应用数据清单单一事实源：Core 新增 `AppDataCatalog`（相对路径/类别/网吧清理/卸载删除/理由，覆盖全部已知文件：凭据类 `account-remember.json`、`offline-accounts.json`、SimBrief/豆包设置、`cloud-backup-settings.json`、`cloud-backup/`、`bridge-connection.json`，会话/记录类、诊断类 `diagnostics/`、`installer/environment-report.json` 及 `.tmp` 残留）；`InstallationConstants.KnownUserDataPaths` 与 `HostSafeExitService` 清理列表均由清单派生，不再漂移。网吧退出删凭据/会话/记录/诊断类，保留偏好、`session-policy.json`（删掉会误判家庭模式）与 `msfs-airport-mapping.json`（本机地景参考数据非个人凭据），理由逐项写在清单里。
- 安全退出 fail-closed 加固：会话标记带 `sessionId`（schema 2，旧 schema 1 仍可恢复读取），`CompleteSession` 校验归属、他实例标记拒绝删除/清理、标记损坏拒绝；策略三态 `Home|InternetCafe|Invalid`，策略文件损坏/超限/未知字段按受限模式（禁自动登录/记住登录/自动备份、退出只清凭据类、保留 history/flights、启动告警），不再回退家庭模式；`BeginSession` 失败或安全退出服务构造失败时本会话受限运行，不再照常可记住登录。新增 Host.Core `HostReleaseAcceptanceLinkage`：门控纯函数（家庭全开、网吧/受限全关、非法枚举按受限、本地基础管制永不门控）；R16.13 兼容矩阵家庭/网吧×7 流程=14 格默认 NotTested，环境报告/更新检查/云连续性自动信号只填 Observed 永不标 Passed，证据 JSON 登记严格校验（commit/版本/SHA-256/时间/已知格子/未知重复字段拒绝），14 格全 Passed 才 LIVE-05 Passed、否则 `Incomplete n/14`，导出脱敏不含用户名/完整路径/自由文本。`MainWindow` 最小接线（建联动记日志、自动恢复登录过门控且不读记住凭据、网吧/受限跳过自动备份含关窗路径、更新检查与环境报告结果喂矩阵、关窗按策略清理），`AccountWindow` 记住登录门控最小参数；未改全局 UI/XAML 布局，未碰 PC-01。
- 安装脚本修正：`.iss` 环境报告与卸载删数据路径 `{userappdata}`（Roaming）改 `{localappdata}` 与 Host 数据目录一致，静默卸载默认保留用户数据、仅交互明确选是才删；`build-installer.ps1` 改自包含 publish、`Version` 同步传入程序集与 Inno Setup、Bridge 缺失在打包前中止并断言 `bridge\ChineseAiAtcBridge.exe` 入包；`update-check.ps1` SHA-256 改必填（下载前校验清单哈希格式）、去除静默安装、校验后只报告路径由用户手动运行，与 Host 策略一致。
- 测试：新增 Host.Core 入口集成 10 条（清单覆盖与派生不漂移、网吧退出删凭据/目录/.tmp 且保留策略/映射/偏好、策略损坏受限只清凭据、策略三态往返、他实例标记归属拒绝、损坏策略异常退出恢复、门控矩阵含非法枚举、矩阵默认与观测不冒充通过、证据严格校验与 14 格全过、信号只观测对应格与导出脱敏）；Host.Core 全量 605/605（反射运行器完整口径含 DataRow，vstest 沙箱回环受限，CI 为准）；Core 安装相关 4/4；WPF Host Release 构建 0 警告 0 错误。R16.13 离线部分（兼容矩阵/验收记录机制与打包脚本修正）已落地转 🔄，真实 Windows 家庭/网吧安装、升级、卸载、下一用户不可见与 14 格人工验收证据未做，LIVE-05 仍 Incomplete，PC-18 改部分不勾选，电脑验证 6/22 保留。本地提交未推送。

## 2026-12-30 · PC-17 安装/环境检测/自动更新启动联动（离线，未实机验证）

- 新增 Host.Core `HostUpdateLinkage` 补齐生产入口缺口：此前统一安装包（Inno Setup）、环境检测脚本与更新检查脚本均为独立文件，Host 启动从不消费环境报告、从不检查更新。现在主窗口启动时自动读取安装器 `environment-report.json` 并如实报告 MSFS 2024/.NET 8 桌面运行时探测结果（缺失明示未知不猜测），并按环境变量 `CHINESE_AI_ATC_UPDATE_FEED_URL` 配置自动检查更新；未配置更新源不联网。
- fail-closed：更新源与安装包地址必须 HTTPS、清单 schema/产品标识匹配、指向唯一安装程序 `Chinese-AI-ATC-Pro-Setup.exe`、必须带有效 SHA-256、目标版本必须严格高于当前（同版/降级报已最新不提示更新），非法清单整批拒绝；软件只提示新版本、永不静默下载安装，安装仍须用户运行经哈希核对的安装程序。配置保存与安全退出沿用既有 `HostSafeExitService` 与各设置存储，完整卸载沿用安装器卸载时询问是否删用户数据。`MainWindow` 最小接线（启动日志），未改全局 UI/XAML 布局，未碰 PC-01。
- 测试：新增 Host.Core 入口集成 6 条（未配置不联网、新版提示带哈希、同版/降级不更新、不安全清单拒绝、非 HTTPS 源不抓取、环境报告缺失明示/存在解析）；Host.Core 全量 595/595（反射运行器完整口径，vstest 沙箱回环受限，CI 为准）；WPF Host Release 构建 0 警告 0 错误；Core 本批未改。真实 Windows 安装/升级/卸载、真实更新源托管与签名、MSFS 环境实机检测未验证，PC-17 仍部分不勾选，电脑验证 6/22 保留。本地提交未推送。

## 2026-12-30 · PC-16 账号/记住登录/云备份/云故障本地连续性自动联动（离线，未实机验证）

- 新增 Host.Core `HostAccountCloudLinkage` 补齐生产入口缺口：此前 `CloudServiceContinuity` 从未接生产（`AccountWindow` 自建 `AccountClient` 且 continuity 传 null、每次开窗会话丢失）、记住登录只自动填充表单不恢复登录、云备份只有手动按钮。现在主窗口持有全会话共享联动（同一 `AccountClient`+连续性跟踪+`HostCloudBackupWorkspace`，账户/备份窗口共用同一实例），启动时用 DPAPI 记住的凭据自动恢复登录一次（错密 fail-closed 保持未登录、本次启动不重试、无记住信息静默跳过），航程记录 `Finish`（含关窗 `OnClosed` 有界等待 5 秒）后自动备份该航班（未启用不写、同航班本次只备一次、失败只报状态不抛入管制路径、本地记录不动），启动日志如实报告账号/云状态。
- fail-closed 不冒充：账号仍是本机离线账号文件、短信无服务商、备份仍是操作员指定本地/同步目录，连续性状态一律报 Degraded/Unavailable+NotConfigured（账户窗口操作后 `RefreshContinuity` 纠正客户端的笼统 Available），`CanUse` 永不为真，文案明示「真实云账号未配置/不发送验证码/未确认真实云同步」；云故障（自动备份失败）报 Unavailable+ServiceFailure 且本地基础管制恒可用、不被任何云状态门控。找回密码撤销会话后旧密码自动登录失败、新密码可恢复。`MainWindow`/`AccountWindow`/`CloudBackupWindow` 最小接线，未改全局 UI/XAML 布局。
- 测试：新增 Host.Core 入口集成 5 条（记住登录跨重启自动恢复且只试一次+云状态诚实、错密 fail-closed 不重试、自动备份启用写一次/禁用跳过、备份失败连续性报告与本地继续+短信未配置、找回撤销会话与新密码恢复）；Host.Core 全量 589/589（反射运行器完整口径，vstest 沙箱回环受限，CI 为准）；WPF Host Release 构建 0 警告 0 错误；Core 本批未改。真实云账号、真实短信/邮件找回、真实云同步、DPAPI 与 Windows 界面人工操作未验证，PC-16 仍部分不勾选，电脑验证 6/22 保留。未碰 PC-01。本地提交未推送。

## 2026-12-30 · PC-14 航程记录/回放时间轴/着陆分析自动联动（离线，未实机验证）

- 新增 Host.Core `HostFlightRecordLinkage`（仿 PC-13 生产者联动模式）补齐生产入口缺口：此前记录器只在操作员手动开始后写入、状态路径不查遥测年龄（过期遥测会被写成新鲜观测）、着陆分析只能手动选请求文件、回放时间轴只能手动开回放窗口。现在新鲜 Bridge 自机遥测自动开始航程记录并以 1 Hz 写入 `StatusObserved`（地空转换永不被节流吞掉），记录到的 airborne→on-ground 转换自动触发 `LandingAnalysisService`（样本只取已记录字段），Bridge 进程/飞行变化时 `Finish` 结束自动记录并从持久化归档自动建立 `FlightPlaybackTimeline`（事件数/时长/序号断点/归档问题如实报告）。
- fail-closed 与缺测标注：遥测过期（>10 秒）/暂停/字段缺失或无效、呼号与记录不一致均不写入不触发；手动记录的另一飞行永不接管、手动记录永不被 `Finish` 结束；操作员手动停止自动记录后本飞行不自动重启，切换飞行后恢复。接地证据间隔非正或超过 5 秒上限时不推断接地、不生成着陆结论，只标注证据不足。Bridge 无表速/俯仰坡度/起落架襟翼扰流板字段、离地高度未入记录、无跑道几何/气象/机型机场跑道/评分规则，全部逐项标缺测（指标 `Missing`），地速不冒充表速、不用 0 或默认值补齐、不生成评分。`MainWindow` 最小接线（遥测轮询改走联动、进程/飞行变化 `Finish` 并日志、记录窗口说明文字同步），未改全局 UI/XAML 布局。
- 测试：新增 Host.Core 入口集成 6 条（自动开记+节流+接地分析与缺测标注、过期/暂停/缺字段拒绝、关闭/手动另一飞行/手动停止抑制、证据间隔过大不推断、Finish 建回放时间轴且手动记录不结束、呼号不符不写与纯地面不分析）；Host.Core 全量 584/584（反射运行器完整口径，vstest 沙箱回环受限，CI 为准）；WPF Host Release 构建 0 警告 0 错误；Core 本批未改。真实 MSFS 飞行记录、真实接地样本、回放窗口人工操作与着陆评分规则未验证，自动分析不等于实机着陆验收，PC-14 仍部分不勾选，电脑验证 6/22 保留。未碰 PC-01。本地提交未推送。

## 2026-12-30 · PC-13 阶段广播/检查单/目的地介绍自动联动（离线，未实机验证）

- 新增 Host.Core `HostFlightPhaseAnnouncementLinkage`（仿 PC-11 生产者联动模式）：新鲜 Bridge 自机遥测经 `BridgeTelemetrySnapshotParser` 解析、既有 `TelemetryFlightPhaseInferenceService` 派生 `FlightPhase`（去抖、合法转换、过期拒绝），确认变化时自动 `NotifyPhase` 机长+客舱、检查单 `SetPhase` 映射（Parked→Preflight/已飞后 Shutdown、Pushback→EngineStart、GoAround→`ReportGoAround`，其余同名），进入 Descent/Approach 触发目的地介绍 `Sync`（Descent 窗口内未定版时逐样本幂等重试，Approach 关闭窗口）。中途启动采纳会话已确认阶段为基线不重播、仅对齐检查单；机长/客舱服务自身同阶段去重，与会话 `FlightPhaseChanged` 路径不双播。
- fail-closed：遥测过期（>10 秒）/暂停/字段缺失或无效、自动广播开关关闭、飞行员接管中均不触发不猜测；同阶段去重。起飞性能播报不自动喂入：Bridge 遥测无表速/起落架/襟翼字段，地速不冒充表速，仍为飞行员手动输入。`MainWindow` 最小接线（共享检查单工作区传入检查单窗口、遥测轮询在会话阶段路径后喂联动、Bridge 进程/飞行变化时 `Reset`），未改全局 UI/XAML 布局。
- 测试：新增 Host.Core 入口集成 5 条（地面推进触发+去重、暂停/缺字段/过期拒绝、关闭/接管停与解除恢复、下降目的地入队+进近关窗、Reset 重派生）；Host.Core 全量 578/578（反射运行器完整口径，vstest 沙箱回环受限，CI 为准）；WPF Host Release 构建 0 警告 0 错误；Core 本批未改。真实 MSFS 遥测阶段派生、真实 TTS/音频优先级与中断实播、机模专属检查单内容未验证，入队不等于播报，PC-13 仍部分不勾选，电脑验证 6/22 保留。未碰 PC-01。本地提交未推送。

## 2026-12-30 · PC-12 豆包用量护栏（离线，未实机验证）

- 新增 `HostSpeechUsageGuard`：会话本地计数 STT 音频字节（16kHz PCM）与 TTS 字符，默认上限识别 1 小时、合成 20 万字符，超限 fail-closed 拒绝且不触网络，防卡死循环无限消耗云端用量。状态文本明示本地计数非云端额度、云端额度未知，不冒充额度状态。
- 接线：`HostSpeechComposition` 创建共享护栏注入豆包识别/合成适配器；适配器可选护栏参数，超限识别返回非最终空结果、合成返回 null。音色白名单门仍在护栏与网络之前。
- 测试：新增 Host.Core 3 条（护栏上限、识别/合成超限不触网络）；语音相关反射运行器 12/12，WPF Host Release 构建 0 警告 0 错误；vstest 本机回环受限，CI 为准。真实账号/授权音色/额度/普通话术语识别与分角色实际播放未验证，PC-12 仍待电脑验证不勾选，电脑验证 6/22 保留。未碰 PC-01/全局 UI。本地提交未推送。


> [最新交接与下一项任务](#latest) · [44 个模块与追踪清单](#44-个模块与逐项状态) · [电脑操作验证清单](PC_VERIFICATION.md) · [逐项设计与验收条件](STAGE_2_REVIEW.md#matrix)

> **Current handoff note:** Dated entries below include historical project states. The latest authoritative state is the final section of this file. Do not follow older instructions to continue external city, administrative-location or scheduled-service research; those were superseded by the user's Option A decision.

> **Development rule (2026-12-23):** 主控和协作 AI 的开发任务只能来自 140 项追踪清单；每个任务必须写明追踪项编号、范围、验收边界和未完成项。不得自行增加清单外功能或替其他项标 ☑️；主控审查并取得测试/CI 证据后统一更新状态。

## Project
- Name: Chinese AI ATC Pro
- Target: MSFS 2024
- Repository: https://github.com/lzsg158/Chinese-AI-ATC-Pro
- Branch: main only
- No branch creation; no repository recreation.

## User authorization
仓库保留此前进入 V2 阶段三的授权记录。新窗口先读 `main` 最新交接，按用户本轮指令确定工作范围。启动说明中引用「需求确认完成，开始开发」不构成新的开发指令。每次仅处理原清单内一项有明确验收范围的任务。

## Latest governing decision — MSFS airport base (2026-12-16)
The user confirmed **Option A**: use airports/scenery inside MSFS 2024 as the airport base; build the ATC world independently. This decision supersedes older handoff notes that made real-world primary-city and physical-administrative-location evidence mandatory.

- Existing 270 airport records are a candidate coverage index, not proof of installed MSFS scenery coverage.
- V2 Stage 1 now means map those candidate records to MSFS 2024 airport facility/scenery identifiers and record match/availability plus supported geometry capability.
- No external primary-city, physical-administrative-location or scheduled-service research is required. Stop that research.
- Existing city work contains 88 airport-to-city association rows but only 85 unique city/service-area labels. The 85 labels and 88 seed links are preserved in `data/city-node-candidates.json` as candidate-only planning data; no ATC boundaries, frequencies or operational assignments are implied. Administrative-location research is archived and no longer required.
- All frequencies, airport positions, city terminal/ACC sectors, handoff routes, phraseology and ATC logic are project-authored. Never import real frequencies/procedures/handoff tables or use MSFS frequency fields as the project's frequency source.
- Read in-simulator aircraft/weather/scenery data only through supported MSFS interfaces. Missing values are unavailable, not guessed.
- Current catalogue check: 270 candidate records; 0/270 have a verified MSFS facility match; 270 remain unverified. Legacy city data contains 88 airport-city association rows / 85 unique candidate labels and is not an active matching metric.
- 方案 B 允许后置实机验证，发布前仍须完成[全部实机检查](PHASE_GATES.md#deferred-live-checks)。阶段二设计见[评审记录](STAGE_2_REVIEW.md)，当前工作以本文件末节为准。

## Accepted implementation commits
- Phase 1 final Core acceptance: dc2d62f34500bb74f6c67ddf6ff883f1f462330d; exact CI run 49559389225; Release build 0 warnings/0 errors; 220 tests passed, 0 failed, 0 skipped.
- M1-09 end-to-end workflow: 413f4d56b68ba35c2088853604e5a783b004b2a8; CI run 49557409545; 195/195 tests passed.
- M1-08 deterministic Chinese/English phraseology and parser coverage: 85f25306e526c527fabf3085a71940bbb32af894; CI run 49556169280; 193/193 tests passed.
- M1-07 unified session event journal: f9321da58a5c9f69e379a8e035b0f90d1d323a4; CI run 49550147583; 121 tests passed, 0 failed, 0 skipped.
- M1-06 deterministic Chinese readback correction phraseology: ecb4689814d2cf1975a1ae367dbff05a9183e0d1; CI run 49548858477; 110 tests passed, 0 failed, 0 skipped.
- M1-05 Core automatic/manual-click/push-to-talk readback dispatch: b54cb07f34a5a89f252f188dfd4f2b8d52f40189; CI run 49547530848; 102 tests passed, 0 failed, 0 skipped.
- Engineering foundation: 258d255ab780471f30566aa7d50894263dbe2441; CI run 49528107029; 7 tests passed.
- M1-01 structured readback verification: 67bd2b9111434defd50c5909549de78c802066a3; CI run 49529120442; 17 tests passed.
- M1-02 flight-phase state machine and logical handoff: bc20546261236021829ba7a2632ee188fed76e99; CI run 49533020732; 53 tests passed.
- M1-03 fictional frequency catalogue and radio handoff contracts: 00563310fe21027abe9a5d718bd6d5deba4de532; CI run 49538822829; 84 tests passed, 0 failed, 0 skipped.
- M1-03 acceptance documentation: 2521cc81c410561d9b7fc356c2b90ec52dd50be2; CI run 49539075245; Release build and 84 tests passed.

## Product baseline and limitations
- .NET 8 Core, parser, response engine, session and console demo exist.
- Offline phone demo exists.
- A Windows x64 native SimConnect bridge source exists in `sdk/`, including global airport inventory and per-airport facility geometry queries. It is not yet compiled against the installed official SDK or live-tested in MSFS, so no simulator integration is accepted.
- The existing 270 airport records are a candidate coverage index. The legacy city catalogue has 88 airport-city association rows / 85 unique candidate labels; they are retained only as planning seeds, not as active evidence-gathering work or final ATC topology.
- Per-airport scheduled-service status and MSFS scene identifiers remain unverified.
- The legacy city-source work is archived. Current mapping work is based on MSFS 2024 SimConnect facility enumeration and per-airport geometry; Stage 1 remains open.
- The production fictional frequency plan 0.4.0 now has 7 simulation regions, 267 city/service-area nodes, 267 ACC sectors, 270 airports, 1620 logical airport positions (six roles per airport), 1350 communication groups, 1617 project-authored enabled frequencies and 2964 handoff routes. APRON is merged with GND by default; frequency rows use project `airportRecordId`; MSFS binding remains separate. No real frequencies are copied or imported.
- Flight phase transitions are explicit Core events; they are not inferred from live MSFS telemetry.
- The Core defines radio contracts and orchestration but does not read or tune actual COM radios.
- Readback verification is text-level only. Automatic/manual UI controls, STT/TTS, key/PTT input and spoken correction are not implemented.
- No product module should be marked fully complete until all of its requirements pass.

## M1-04A accepted
- 270 official CAAC transport-airport identity records were transcribed from the 27-page directory snapshot dated 2025-12-31.
- Each record has a sequential internal ID CN-APT-0001 through CN-APT-0270 and retains its source page number/URL.
- The official aggregate is 270 licensed transport airports, including 266 airports with scheduled service. The CAAC directory does not mark the four airport-level scheduled-service exceptions; all individual statuses are therefore left not-individually-verified.
- Ten airport city names are verified with independent source URLs; the remaining 260 city mappings and all MSFS scene identifiers remain unverified.
- Added AirportCatalog model, JSON serialization, validator, JSON Schema and regression tests.
- M1-04A accepted: implementation commit 3701607bcd9f5474ae491bbfc0d5c31b4b060869; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49541858505 succeeded; Release build had 0 warnings and 0 errors; 91 tests passed, 0 failed, 0 skipped.

## M1-04B1 accepted
- Added cityMappingStatus and cityMappingSourceUrl fields to every airport record.
- Verified 10 core airport-to-city mappings with independent government, airport-operator, CAAC or airline evidence URLs.
- Kept the remaining 260 city mappings and all MSFS scene identifiers unverified.
- Added tests for the city mapping evidence contract.
- M1-04B1 accepted: implementation commit 2c98045cc24629abc927205ed818f828f1c47563; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49543732052 succeeded; Release build had 0 warnings and 0 errors; 93 tests passed, 0 failed, 0 skipped.

## M1-04B2 accepted
- Verified 10 additional airport-to-city mappings with independent government, CAAC, airport-operator or airline evidence URLs.
- The verified city mapping count is now 20; the remaining 250 are unverified.
- All MSFS scene identifiers remain unverified.
- Tests now assert the exact 20 airport/city pairs.
- M1-04B2 accepted: implementation commit b78bd6d3c35d252ed1f19c4d17675ad906741ef9; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49544848747 succeeded; Release build had 0 warnings and 0 errors; 93 tests passed, 0 failed, 0 skipped.

## M1-05 accepted — Core readback dispatch modes
- Added automatic, manual-click and push-to-talk readback modes to AtcSession.
- Automatic mode creates a deterministic readback text payload when a protected instruction is assigned.
- Manual-click and push-to-talk modes wait for the matching explicit trigger.
- Prevents duplicate dispatch of the same pending instruction.
- A correct text readback clears the pending instruction and dispatch state; incorrect readback keeps it pending.
- The dispatch result is a text payload for the later speech adapter; it does not claim TTS audio has played.
- Accepted: commit b54cb07f34a5a89f252f188dfd4f2b8d52f40189; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49547530848; Release build passed and 102 tests passed, 0 failed, 0 skipped.

## M1-06 accepted — deterministic Chinese correction phraseology
- Added a Core correction builder for incorrect and incomplete readbacks.
- Corrections identify the protected field and state the expected value; wrong values are included when available.
- Handles callsign, runway, altitude, heading, speed and missing fields.
- Rejects stale/mismatched instruction IDs and expected values that do not match the original pending instruction.
- Does not alter or clear the pending instruction; only correct verification clears it.
- Actual spoken correction playback remains pending for the voice stage.
- Accepted: commit ecb4689814d2cf1975a1ae367dbff05a9183e0d1; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49548858477; Release build passed and 110 tests passed, 0 failed, 0 skipped.

## M1-07 accepted — unified session event journal
- Added a stable SessionId and unique EventId for each event.
- Added per-session monotonic sequence numbers and non-decreasing UTC timestamps.
- Correlates pilot messages with controller responses.
- Records readback instruction assignment, mode changes, trigger waits, dispatches, verification and correction.
- Records accepted/rejected phase transitions and handoff start/rejection/completion/cancellation.
- Exposes a read-only event journal while preserving existing typed histories.
- Durable persistence/search/export remain later product work.
- Accepted: commit f9321da58a5c9f69e379a8e035b0f90d1d323a4; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49550147583; Release build passed and 121 tests passed, 0 failed, 0 skipped.

## Current phase and handoff
**Phase 1 — Chinese ATC Core and controller workflow: ACCEPTED and CLOSED.**

- Final accepted Core commit: `dc2d62f34500bb74f6c67ddf6ff883f1f462330d`.
- Exact CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49559389225.
- Release build: 0 warnings, 0 errors.
- Tests: 220 passed, 0 failed, 0 skipped.
- Full acceptance report: `docs/PHASE_1_ACCEPTANCE_REPORT.md`.

Phase 2 is still locked/not started. Wait for the user's separate instruction before nationwide airport/city/frequency population. Do not assume Phase 2 starts automatically when Phase 1 closes.

Phase 1 scope is the simulator-independent deterministic Core and logical controller workflow. No claim is made for real TTS/STT, physical UI key/PTT input, real COM radio I/O, MSFS runtime integration, durable event persistence or complete product modules.


## Current environment caveat
当前构建与测试按 [CircleCI 验收说明](TESTING.md)执行。实机验证仍需 Windows 与 MSFS 2024。


## Legacy MSFS 2024 SimConnect components staged (2026-12-15)
- Imported the `sdk/` application-side bridge sources verbatim from `lzsg158/YUNJI-ATC-NEW` commit `00ba102ebc377d2edc125acdc6919ad27548fb49`.
- Added `sdk/IMPORT-NOTES.md` to document provenance and the integration boundary.
- Added an isolated Linux CI workflow for the portable wire, airport-inventory and radio-protocol tests. Run `49552990152`: all three compile and pass with warnings treated as errors and UBSan enabled.
- Main .NET CI run `49552990140`: Release build passed; 121/121 Core tests passed.
- These checks do not compile the Windows `bridge.cpp`, use the official SDK, or validate a live MSFS 2024 session. The imported directory contains no official `SimConnect.h` or `SimConnect.lib`; its build script requires the official SDK installed locally on Windows.
- This is isolated source staging and offline component testing only. No SimConnect runtime integration was started; Phase 1 has since been accepted as the simulator-independent Core/workflow only. SimConnect runtime work remains outside Phase 1.


## 2026-12-15 — V2 new-window recovery and governance

### Repository recovery
- Recovered the canonical private repository `lzsg158/Chinese-AI-ATC-Pro`; canonical branch remains `main` only.
- Confirmed that all nine requested project documents exist: `PROJECT_MASTER.md` at the repository root and the remaining eight under `docs/`.
- Pre-handoff main HEAD: `a9536f500c67f73b2a8e590794a6af381bac8796`; its push workflow run `49562618974` completed successfully.
- No source-code changes were made as part of this recovery.

### Current accepted implementation and product state
- Phase 1 (simulator-independent deterministic ATC Core and logical controller workflow) is accepted and closed.
- Accepted Core commit: `dc2d62f34500bb74f6c67ddf6ff883f1f462330d`; exact Release CI run `49559389225`; 220 passed, 0 failed, 0 skipped; 0 build warnings and 0 build errors.
- Phase 2 (nationwide airport/city/frequency network) has offline work under V2 Stage 3 but is not complete. Phase 1 acceptance did not by itself authorize live MSFS work.
- Airport identity catalogue: 270/270 records registered; 88 city associations evidence-verified and 182 unverified; per-airport scheduled-service status individually verified: 0; MSFS scene identifiers verified: 0.
- Production fictional frequency plan 0.4.0: 7 simulation regions, 267 city/service-area nodes, 267 ACC sectors, 270 airports with 1620 logical positions and 1350 communication groups, 534 ACC handoff routes and 2430 airport/terminal handoff routes. APRON and GND are mutually merged per airport. Frequency authoring uses project `airportRecordId` and does not wait for MSFS facility evidence; the simulator-binding ledger is still 0/270.
- The imported `sdk/` directory is application-side bridge source staged from `lzsg158/YUNJI-ATC-NEW` commit `00ba102ebc377d2edc125acdc6919ad27548fb49`. Portable offline tests passed 3/3, but the directory does not contain the official `SimConnect.h` or `SimConnect.lib`; the native Windows bridge and live MSFS 2024 integration remain unverified.

### V2 governance rules from the user
- The user's new top-level workflow has three gates: Stage 1 requirements confirmation; Stage 2 technical architecture/API/data/compatibility research; Stage 3 formal development.
- Formal coding/development is prohibited until the user explicitly sends the exact authorization phrase: **`需求确认完成，开始开发`**.
- The user's 44 product modules in the V2 startup instruction are the preserved product-scope baseline. They must be decomposed into uniquely numbered tasks and must not be removed.
- Keep the existing repository roadmap phases 0–7 and milestones M1-01–M1-09 as historical/product implementation tracking. Do not confuse the repository's accepted "Phase 1" (Core implementation) with the user's new three-stage governance gates.
- No active code task is in progress. Current conversation work is project recovery and Stage 1 requirements/status reconciliation only. Wait for the user's next task; do not begin nationwide data population or implementation without authorization.
- Every product task uses the user's status symbols: `☐` not started, `🔄` in progress, `☑️` implemented and tested, `⚠️` issue pending. A task is complete only after implementation, tests, compatibility checks, documentation and a successful commit to `main`.

### Known documentation consistency items
- `docs/ARCHITECTURE.md` §15 contains an older statement that the airport identity records are empty; the current `data/airport-catalog.json` contains 270 records. The current airport status is described in `docs/AIRPORT_COVERAGE.md` and `docs/DEVELOPMENT_STATUS.md`.
- `sdk/IMPORT-NOTES.md` still contains an older sentence saying Phase 1 is active; current `docs/PHASE_GATES.md` and this handoff state that Phase 1 is accepted and Phase 2 is separately locked.
- These are documentation cleanup items only; they were not changed during this recovery.

### Open design/verification items to carry into requirements and architecture review
- Complete the 250 outstanding airport-to-city mappings and verify airport scene identifiers and scheduled-service status from reliable sources.
- Define the nationwide city/region/ACC topology, airport seat configurations and project-authored fictional frequency assignments; validate all handoff routes and conflicts.
- Verify Doubao STT/TTS endpoints, models, authorized voice-ID listing/preview, quota and account requirements. Doubao remains the requested provider; older architecture alternatives must not silently replace it.
- Validate official MSFS 2024 SDK availability and build the native bridge on Windows; prove SimConnect telemetry and COM radio behavior in a live simulator session.
- Determine actual multiplayer traffic visibility and per-aircraft/default/third-party capability support without bypassing licensing or protection.
- Define old/new AIRAC mismatch handling and the supported SimBrief/manual flight-plan interfaces.
- Select a mainland-accessible cloud provider only after validating free quotas, SMS costs, data location and migration/export.
- Complete the detailed UI, diagnostics, account, update, internet-cafe security and single-installer architecture before release work.


## 2026-12-16 — User V2 Stage 1 nationwide airport mapping

### Confirmed mapping rule
- The user confirmed: map each airport's **primary service city / ATC city node** separately from its **actual physical administrative location**.
- Existing city mapping values represent the primary service city; do not overwrite them with the airport's physical county/district.
- Both fields require independent, traceable sources. Do not infer either from the airport name.
- Example: Xining Caojiabao Airport → primary service city Xining; physical location → Huzhu Tuzu Autonomous County, Haidong City.
- Multi-city service areas need one explicit primary node; preserve other service areas separately.

### Current progress
- Official CAAC airport identity baseline: 270/270 records.
- Existing primary service-city mappings with independent evidence: 20/270; remaining 250 are unverified.
- Added docs/AIRPORT_CITY_MAPPING_STAGE1.md as the Stage 1 research worklog.
- First research batch found 50 complete administrative-location source candidates, 7 partial candidates and 1 location-source item still pending. These are not yet written into the airport JSON catalogue and do not count as completed catalogue mappings.
- The current JSON schema has no administrativeLocation field. No code or schema change was made in this update.
- docs/DECISIONS.md, PROJECT_MASTER.md, docs/AIRPORT_COVERAGE.md and docs/DEVELOPMENT_STATUS.md now record the confirmed mapping semantics and Stage 1 gate.

### Stage gates — do not confuse the two roadmaps
- User V2 Stage 1 (requirements confirmation) remains 🔄 in progress. It closes only after all 270 primary service cities and all 270 actual administrative locations have evidence and cross-checks.
- After that, start user V2 Stage 2 (technical architecture research), as requested by the user.
- User V2 Stage 2 is architecture research, not formal coding. The repository's historical product Phase 2 and the user's new V2 Stage 2 are separate labels and must not be conflated.
- User V2 Stage 3 formal development remains locked until the user sends the exact phrase: "需求确认完成，开始开发".
- Do not mark the 270-airport mapping complete, start V2 Stage 2 early, or begin formal code work.

### Next task
Continue source research and validation for the remaining airports, keeping the 20 previously verified service-city mappings unchanged. Update this worklog and HANDOFF after each meaningful batch. No source-code changes were made in this mapping-progress update.


### Source-research batch update — 2026-12-16
- Mapping worklog now tracks 26 complete physical-location source records, 2 partial records and 1 pending source item.
- Added location evidence for Guangzhou Baiyun, Wuhan Tianhe, Hangzhou Xiaoshan and Jinan Yaoqiang; replaced inaccessible/weak source references for Chongqing Jiangbei, Nanjing Lukou and Qingdao Jiaodong.
- Primary service-city catalogue verification remains 20/270; no formal code/schema or airport JSON changes.
- Latest mapping-worklog commit: fb815cbae3a0546d193da1a31421740699da6c89. Continue research; do not close Stage 1 yet.


### CAAC location-evidence batch — 2026-12-16
- Added official CAAC AC-158-CA-2024-06 physical-location evidence for Hohhot Baita, Nanning Wuxu, Changsha Huanghua, Shanghai Pudong, Shanghai Hongqiao and Chengdu Tianfu.
- Airport mapping worklog now tracks 32 complete physical-location source records, 2 partial records and 1 pending source item.
- Primary service-city verification is now 59/270; 211/270 remain unverified; the production airport JSON/schema is unchanged.
- Latest mapping worklog commit: 04ca3358e2f39cbfa28fbd60bc79e8d26b348bd5. Stage 1 remains open.


### Regional location-evidence batch — 2026-12-16
- Added location evidence for Changchun Longjia, Taiyuan Wusu, Shijiazhuang Zhengding, Yinchuan Hedong, Chengdu Shuangliu, Kunming Changshui, Yanji Chaoyangchuan and Hulunbuir Hailar airports.
- The mapping worklog now tracks 40 complete physical-location source records, 2 partial records and 1 pending source item.
- Primary service-city verification is now 59/270; 211/270 remain unverified; the production airport JSON/schema is unchanged.
- Latest mapping worklog commit: a3259fb9032138e25c371f80c6c6d566d226e75e. Stage 1 remains open.


### Northeast / regional location-evidence batch — 2026-12-16
- Added full location evidence for Harbin Taiping, Changzhou Benniu, Zhangjiajie Hehua, Handan, Daqing Saertu and Tonghua Sanyuanpu airports.
- Added partial location evidence for Dalian Zhoushuizi and Yushu Batang; the exact physical location still needs stronger county/township evidence.
- The mapping worklog now tracks 46 complete physical-location source records, 4 partial records and 1 pending source item.
- Primary service-city verification is now 59/270; 211/270 remain unverified; production airport JSON/schema is unchanged.
- Latest mapping worklog commit: d0c6ca4e7f948954bda79b0bcc30b41befa1a35e. Stage 1 remains open.


### Southwest / central location-evidence batch — 2026-12-16
- Added full physical-location evidence for Lijiang Sanyi, Guilin Liangjiang and Yichang Three Gorges airports.
- Added partial location evidence for Guiyang Longdongbao; exact administrative boundary still needs confirmation.
- The mapping worklog now tracks 49 complete physical-location source records, 5 partial records and 1 pending source item.
- Primary service-city verification is now 59/270; 211/270 remain unverified; production airport JSON/schema is unchanged.
- Latest mapping worklog commit: 9ec0bbd17de055ac9b43e09a0f9a5c5b91685d38. Stage 1 remains open.


### Service-city catalogue batch — 2026-12-16
- Added 31 source-backed primary service-city mappings to data/airport-catalog.json; preserved the existing 20 verified records.
- Current city mapping: 59/270 verified; 211/270 remain unverified.
- Structural validation: 270 records, 270 unique sequential IDs, all 51 verified records have cityName and HTTPS source URLs; 219 unverified records retain null cityName/source fields.
- Data commit: https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/048d1cb9d1b7e7e11c8e22ea521caca0c50a8b54
- No GitHub Actions push run was returned for this exact commit; do not claim CI passed.
- Administrative-location research worklog: 46 complete source records, 5 partial and 1 pending; the production schema still has no administrativeLocation field.
- User V2 Stage 1 remains in progress. Do not start V2 Stage 2 until 270/270 service-city and 270/270 administrative-location mappings are sourced and checked. Formal coding remains locked pending the exact authorization phrase.


### Third service-city batch — 2026-12-16
- Added primary service-city mappings for Luoyang, Ningbo and Kashgar; preserved the previous 51 verified records.
- Current service-city mapping: 59/270 verified, 211/270 remain unverified.
- Data commit: https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab
- Exact GitHub Actions run #95 was in progress when last checked; verify final conclusion before claiming CI passed.
- Administrative-location research totals: 55 complete source records, 7 partial and 1 pending; the production schema still has no administrativeLocation field.
- Stage 1 remains open. Do not start V2 Stage 2 until 270/270 city and physical-location mappings have evidence and cross-checks.


### CI result for service-city data commit — 2026-12-16
- Exact data commit: e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab.
- GitHub Actions run #95: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650299117 — final conclusion: failure.
- Demo/Core Release build succeeded with 0 warnings and 0 errors.
- Core unit tests: 219 passed, 1 failed, 0 skipped.
- Failing test: AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence. It hard-codes an expected count of 20 verified mappings, while the catalogue now contains 54.
- Independent structural checks passed for the catalogue shape: 270 records, 270 unique sequential IDs, 54 verified city mappings each with a source URL, 216 unverified records still null.
- Do not report CI as passed or mark the mapping task complete. The fixed test expectation needs reconciliation in a future formal-code stage. User V2 Stage 1 forbids formal code work, so no test/code edits are made now.
- Current Stage 1 progress: 59/270 primary service cities verified; administrative-location research 55 complete, 7 partial, 1 pending. The production schema still has no administrativeLocation field.

- Next: continue source-backed mapping for the remaining 216 airports and their physical administrative locations. Keep the CI test mismatch documented; do not change tests until formal development is authorized.


### Fourth airport mapping batch — 2026-12-16
- Added primary service-city mappings for Linzhi, Urumqi, Huai'an, Heze and Ordos; current catalogue count is 59/270 verified, 211/270 unverified.
- Added/strengthened physical-location evidence for Linzhi Milin, Wanzhou Wuqiao, Liancheng Guanzhaishan, Huai'an Lianshui, Heze Mudan, Ordos Ejin Horo and Kashgar Laining. Urumqi Tianshan is only verified to city level.
- Administrative-location worklog totals: 55 complete, 7 partial and 1 pending.
- Latest catalogue data commit: https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7
- Run #95 remains failed due to the test expecting 20 city mappings while the catalogue has more. Do not change code/tests during V2 Stage 1.


### Latest mapping totals and CI — 2026-12-16
- Current primary service-city mappings: 59/270 verified, 211/270 remain unverified.
- Physical administrative-location research: 55 complete source records, 7 partial and 1 pending.
- Latest catalogue commits: 60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7 (five new service-city mappings) and 83ac1353501b1461f1a0836c4a525ef4923740d2 (Kashgar source strengthened to Xinjiang Civil Affairs standard-place-name notice).
- GitHub Actions run #104: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650834238 — failure.
- GitHub Actions run #105: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650955870 — failure.
- Both builds succeeded; tests were 219 passed, 1 failed, 0 skipped. The single failure is AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence, whose hard-coded expected count is 20 while the catalogue now contains 59.
- Do not mark the mapping task complete or claim CI passed. User V2 Stage 1 prohibits formal code/test edits; keep the test-baseline mismatch for the later formally authorized development stage.

- Continue evidence collection in Stage 1; do not start V2 Stage 2 until all 270 service-city and all 270 physical administrative-location records are independently sourced and checked.


### Additional CI run #121 — 2026-12-16
- Run #121: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49651457080 — failure.
- Release build succeeded with 0 warnings/errors; Core tests 219 passed, 1 failed, 0 skipped.
- Exact failure: AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence; AirportCatalogTests.cs line 35 expects 20 but the current airport catalogue contains 59 verified service-city mappings.
- Do not mark this work complete or claim CI passed. No code/test changes are permitted during user V2 Stage 1.


## 2026-12-16 — QA-001 complete: airport mapping test repair

### Authorization and scope
- User sent the exact authorization phrase: "需求确认完成，开始开发".
- Applied narrowly to the requested test/CI repair. This does not mean the 270-airport mapping gate is complete and does not silently authorize unrelated product modules.

### Code change
- Commit: `2b9cc20116aad2ed2dfd16a740fffb4fbf74a017`
- File changed: `tests/ChineseAiAtc.Core.Tests/AirportCatalogTests.cs`
- Removed the brittle hard-coded assertion that the total verified city mappings must equal 20.
- Retained the original 20 named city mappings as regression fixtures.
- Strengthened evidence checks: every verified mapping must have a non-empty city and an HTTPS source URL; every unverified mapping must keep city/source fields null.
- No airport JSON data or runtime product code was changed.

### Verification
- GitHub Actions run #122: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49651817451 — success.
- Release build: 0 warnings, 0 errors.
- Core tests: 220 passed, 0 failed, 0 skipped.
- The patch is a test-maintenance change; it does not claim live MSFS 2024, SimConnect, or third-party aircraft compatibility.

### Current project gate
- QA-001: ☑️ complete.
- MOD-02 nationwide airport mapping: 🔄 still incomplete; 59/270 primary service-city mappings verified, 211/270 pending.
- Actual administrative-location evidence is tracked separately in `docs/AIRPORT_CITY_MAPPING_STAGE1.md`; it is not yet a complete 270/270 dataset.
- Do not advance to V2 Stage 2 until the user's nationwide mapping acceptance gate is met, unless the user explicitly changes that requirement.
- Next task remains evidence-backed airport mapping research and documentation. Do not assume this narrow QA authorization approves unrelated feature implementation.


## 2026-12-16 — Latest nationwide airport mapping handoff

### Current status
- QA-001 test-baseline repair: ☑️ complete. CI run #122 passed 220/220 tests.
- Latest airport catalogue data commit: `f8fc47fe51fbf2820261ccf291440d81d1c2a6be`.
- Latest data CI run #126: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49654169415 — success; Release build 0 warnings/0 errors; 220 passed, 0 failed, 0 skipped.
- Airport identities: 270/270.
- Primary service-city mappings: 69/270 verified, 201/270 unverified.
- Administrative-location evidence worklog: 60 complete, 10 partial, 1 pending. Administrative-location data is not yet in the production JSON schema.
- Catalogue version: 0.5.0. The 10 new mappings are Dalian, Yinchuan, Lanzhou, Ganzhou, Dongying, Anqing, Mudanjiang, Shenyang, Yuncheng and Zhongwei.
- No frequency data, MSFS airport-scene identifiers, per-airport scheduled-service status or live simulator data was invented or imported.

### Stage gate
- User V2 Stage 1 (nationwide mapping) remains 🔄 in progress.
- Do not begin V2 Stage 2 until 270/270 primary service-city mappings and 270/270 actual administrative-location mappings have independent source evidence and cross-checks, including multi-city service-node decisions.
- User V2 Stage 2 is technical architecture research, not formal code implementation.
- The latest exact authorization phrase was applied to the narrow QA-001 test repair; it does not authorize unrelated product implementation by implication.

### Next task
Continue source research for the remaining 201 primary service-city mappings and the incomplete physical-location records. Prioritize ambiguous service areas (e.g. multi-city airports) for explicit primary-node review. Update the mapping worklog and handoff after each meaningful batch. Keep unverified catalogue fields null; do not infer from airport names.


## 2026-12-16 — Latest nationwide mapping handoff (batch 7)

- Latest data commit: `858706a06fb769deeb4212db23b51c4d9a2c9de7`.
- Latest data CI run #128: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49654968389 — success; Release build 0 warnings/errors; 220/220 Core tests passed.
- Airport identities: 270/270.
- Primary service-city mappings: 78/270 verified; 192/270 remain unverified.
- Administrative-location research: 66 complete, 13 partial, 1 pending.
- Catalogue version: 0.6.0. Nine new primary service-city mappings were added: Chizhou, Jiamusi, Datong, Zhangjiakou, Korla, Lianyungang, Golmud, Guyuan and Hanzhong.
- Baishan Changbaishan Airport remains unresolved because the primary ATC service node may be Baishan or the Changbaishan tourism region. Jinzhou Jinzhouwan Airport remains unverified pending better evidence.
- Do not treat partial administrative-location evidence as complete. Do not infer city names from airport names.
- User V2 Stage 1 remains 🔄 in progress; do not advance to V2 Stage 2 until all 270 primary service cities and 270 physical administrative locations are independently sourced and checked.
- Next: continue source-backed mapping for the remaining 192 airports and close the 13 partial location records.


## 2026-12-16 — Latest nationwide mapping handoff (batch 8)

- Latest data commit: `672725b7f5cee5e607e11d94d1e6cdfa3323760a`.
- Latest data CI run #131: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49655727977 — success; Release build 0 warnings/errors; 220/220 Core tests passed.
- Airport identities: 270/270.
- Primary service-city mappings: 88/270 verified; 182/270 remain unverified.
- Administrative-location research: 72 complete, 17 partial, 1 pending.
- Catalogue version: 0.7.0. Ten new primary service-city mappings were added: Xiangyang, Mianyang, Zhuhai, Beihai, Hengyang, Nanyang, Jingdezhen, Quanzhou, Quzhou and Changde.
- Do not treat partial administrative-location evidence as complete. Keep all remaining unverified catalogue city fields null.
- User V2 Stage 1 remains 🔄 in progress; do not advance to V2 Stage 2 until all 270 primary service cities and 270 physical administrative locations are independently sourced and checked.
- Next: continue source-backed mapping for the remaining 182 airports and close the 17 partial location records.


## 2026-12-16 — Option A decision recorded; mapping gate corrected

### Confirmed direction
Use MSFS 2024 airports/scenery as the base (default and supported installed third-party scenery). Chinese AI ATC Pro independently creates the controller positions, fictional frequencies, terminal/ACC sectors, handoff network, phraseology and ATC logic.

### Current status
- Repository: `lzsg158/Chinese-AI-ATC-Pro`; branch: `main` only.
- Latest pre-decision repository commit: `b17179bbb839bc2387bbfc1d4c397dbe32baf7ba`.
- Airport candidate index: 270 records.
- MSFS facility/scenery matches verified: 0/270; unverified: 270/270.
- Legacy primary-city citations: 88/270; historical only, not a completion metric.
- Legacy physical administrative-location research: 72 complete, 17 partial, 1 pending; archived, no longer required.
- No code, airport JSON or schema was changed in this decision update.
- V2 Stage 1 remains open under the revised definition. V2 Stage 2 technical architecture research remains locked.

### Next task
Define and verify the MSFS 2024 airport facility/scenery inventory path, then map the 270 candidate records to in-simulator identifiers and availability. Do not resume external city/admin-location research. Preserve the original airport and feature requirements.


## V2 Stage 1 task ledger — revised MSFS mapping definition

- `AIRMAP-001` Identify and validate the supported MSFS 2024 airport-facility/scenery inventory path: 🔄 in progress — official API research is complete; Windows SDK build and live MSFS validation remain pending.
- `AIRMAP-002` Match the 270 candidate airport records to MSFS facility identifiers or explicit unavailable states: 🔄 decision-ledger implementation complete; execution awaits a complete live MSFS facility export (0/270 verified).
- `AIRMAP-003` Record default/third-party/facility-only source and per-airport geometry capabilities: ☐ not started.
- `AIRMAP-004` Validate coverage, missing capabilities and mapping consistency; prepare Stage 1 acceptance report: ☐ not started.

These tasks replace the former external city/admin-location research checklist. No task may be checked until its evidence, tests/compatibility checks where applicable, documentation and main-branch commit are complete.

## Decision documentation commits and CI

The Option A decision was synchronized across the project documentation in these main-branch commits:
- `92e935fee81544f44aeb176e301be8d70fe688f6` — PROJECT_MASTER.md.
- `76d59afb52a923793d1f7769c9325733a6ec6bd4` — docs/DECISIONS.md.
- `fda5a50a73f748ba86b35c572d8a64e657006522` — docs/HANDOFF.md.
- `c3385177d9835c15df284d24c2bc087ef7abf508` — docs/DEVELOPMENT_STATUS.md.
- `05481898c2cca66b169e9817f27f13555c6f1789` — archive banner for docs/AIRPORT_CITY_MAPPING_STAGE1.md.
- `9905834d0bf0ffe28b46e94d118072ebccece468` — docs/AIRPORT_COVERAGE.md.
- `ef3905d5da651f53d5b3923fe1eeb3f25c2ede4b` — docs/ROADMAP.md.
- `6d7da86cdbaa8eab663e315ca2e3210693c03a0f` — docs/PHASE_GATES.md.
- `2f091dab0908e158e96f2bc0dd023c0e67b397fc` — docs/FREQUENCY_PLAN.md.
- `597dbba98f0747c4af86c8e439bee687b5583a37` — docs/ARCHITECTURE.md.
- `fba8f97736e7e445702834780b8fb13e3b9c7918` — docs/REQUIREMENTS.md.
- `eddd690b2195253d650ae2f359b0d5e4435e205c` — docs/CHANGELOG.md.

Latest verified CI for the final documentation commit before this handoff refresh: run #49659407073, success; Release build succeeded, 0 warnings, 0 errors; 220 tests passed, 0 failed, 0 skipped.


## 2026-12-16 — AIRMAP-001 official facility discovery and city-node seeds

- Confirmed the official MSFS 2024 world-wide facility API: `SimConnect_RequestAllFacilities` (SimConnect SDK 1.4.1+, MSFS 2024 Sim Update 3+), distinct from reality-bubble cache APIs.
- Updated `sdk/bridge.cpp` to use `SimConnect_RequestAllFacilities`, added one-shot `--airport-facility <ICAO>` detail mode, and added airport name/region/city-state/country fields to the detail response. The facility request still excludes all frequency fields.
- Updated `sdk/build.ps1` to fail early if the installed official SDK does not expose `SimConnect_RequestAllFacilities`.
- Created `data/city-node-candidates.json`: 85 unique city/service-area labels and 88 legacy airport-record seed links. These are candidate labels only, not final operational city nodes. Added JSON Schema and regression tests.
- No MSFS facility matches have been verified yet (0/270); no live MSFS or Windows SDK build has been performed in this environment. AIRMAP-001 remains 🔄 until local SDK compilation and simulator validation pass.
- Next: build on Windows with official SDK 1.4.1+, run `--airport-inventory`, then test one airport with `--airport-facility <ICAO>`. Preserve full and partial status outputs; do not infer visual scenery presence from a facility record.


## Latest authoritative handoff — AIRMAP-001 (2026-12-16)

### Current repository state
- Repository: `lzsg158/Chinese-AI-ATC-Pro`; branch: `main` only.
- Latest verified implementation commit: `b6fb3a3c81f14386636ca4b32f5a78173b0cc27b`. Latest handoff/status documentation snapshot before this refresh: `58615ce49b556523e1ef811c33eb60a1d53d9368`.
- Relevant implementation commits:
  - `ce826fac2995579b7b76b898226e617e66f2232d`: switched global inventory to `SimConnect_RequestAllFacilities`, added single-airport detail mode and airport name/region/city-state/country output.
  - `f00e16de3d9ac1384d6a9082585bc132c88f422b`: added 85 city/service-area candidate labels and 88 seed links, JSON Schema and regression test.
  - `27ae6edd53bf406afa6c4cfd464f856b83e4384a`: documented official facility discovery and updated mapping handoff.
  - `325e70a284325f984c944ca475acc4d52f7ea5af` and `b6fb3a3c81f14386636ca4b32f5a78173b0cc27b`: added optional region disambiguation and cleaned argument validation for detail queries.
- CI for latest code commit `b6fb3a3c81f14386636ca4b32f5a78173b0cc27b`:
  - .NET run #49662543285: success; Release build 0 warnings, 0 errors; 221 passed, 0 failed, 0 skipped.
  - SDK portable run #49662543383: success; wire helpers and airport inventory packet-validation assertions passed (offline only).
- The documentation snapshot CI run #49662864309 also passed: Release build 0 warnings/errors; 221 tests passed. The portable CI does not compile the Windows bridge against the official SDK and does not connect to MSFS. Native Windows build and simulator runtime remain unverified.

### Airport mapping status
- Candidate airport records: 270.
- Verified MSFS facility identifiers: 0/270.
- Detailed geometry compatibility verified in a running MSFS session: 0/270.
- Visual scenery packages verified in a running MSFS session: 0/270.
- The existing 270 candidate records do not contain verified simulator ICAO mappings. Do not infer ICAO from Chinese airport names.
- 88 legacy airport-city association rows represent 85 unique city/service-area candidate labels. All 88 links and 85 labels are preserved in `data/city-node-candidates.json`; they are candidate-only. Beijing, Chengdu and Shanghai each have two seed airport links. No control area, frequency or final airport assignment is defined.

### Task ledger
- `AIRMAP-001` Official API research and bridge source update: 🔄 in progress; waiting for local official SDK build and live MSFS validation.
- `AIRMAP-002` Match 270 candidate airport records to MSFS facility identifiers or explicit unavailable states: 🔄 decision-ledger implementation complete; live mapping execution pending (0/270 verified).
- `AIRMAP-003` Verify per-airport runway/taxi/parking/jetway geometry and visual scene source: ☐ not started.
- `AIRMAP-004` Validate nationwide coverage and prepare Stage 1 acceptance report: ☐ not started.

### Next required action
On a Windows x64 PC with MSFS 2024 running, install/use SimConnect SDK 1.4.1+ and Visual Studio 2022 x64 Native Tools. From the repository root, build with `sdk\build.ps1`, then run `sdk\scan-airports.ps1`. The script captures the world-wide inventory, scans all facility batches with checkpoint recovery and writes a separate generated ledger without overwriting the checked-in baseline. Confirm the inventory and every batch are complete, then inspect at least one default and one installed third-party airport. A facility record alone must never be reported as proof that a visual scenery package is installed.

## 2026-12-16 — AIRMAP-002 mapping decision workflow implementation

### Implemented
- Mapping ledger schema 2 with per-status counts, retained ambiguous facility candidates, facility-verification state, reviewer audit, independent scenery audit and review history.
- Exact normalized-name candidates are suggestions only. No decision is emitted from an incomplete, unreadable or duplicate facility scan.
- no-exact-name-candidate is deliberately narrower than airport absent: it means only that the completed readable scan had no exact normalized-name candidate.
- One facility key (ICAO|region) cannot be selected for multiple catalogue identities.
- Facility review requires reviewer ID, UTC timestamp, current evidence SHA-256 and explicit approve/reject. Scene review is a separate action and requires its own evidence reference/digest; verified visual scenery also requires a scenery package ID.
- A changed scan digest archives old review records and resets the current decision. Reapplying the same digest preserves the existing review.

### Still not complete
- No MSFS 2024 inventory JSONL has been captured in this environment; the checked-in mapping file remains 0/270 verified.
- No Windows SDK native bridge build or live MSFS 2024 runtime validation has been performed.
- No geometry or visual scenery acceptance has been claimed.
- CI for main commit `06840cfbdd31393091615fc22acdaea42c47825b` passed in [run 49680869948](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49680869948): 250/250 tests, 0 warnings and 0 errors.
- Next: obtain a complete airport-inventory plus per-facility detail export from a Windows MSFS 2024 session and apply it through the new ledger service. Keep AIRMAP-001/AIRMAP-002 open until that simulator evidence exists.

## 2026-12-16 — AIRMAP-002 batch scanner and import tooling

### Source implementation added
- sdk/bridge.cpp now supports --airport-facility-batch <manifest> using one SimConnect connection and per-airport request IDs.
- sdk/scan-airports.ps1 runs global inventory capture, batch detail collection, per-batch retry, checkpoint persistence, resume/reset and JSONL assembly.
- tools/ChineseAiAtc.AirportMapping applies the evidence through the existing .NET importer/decision service and writes sdk/out/msfs-airport-mapping.generated.json; it does not overwrite data/msfs-airport-mapping.json.
- ICAO+Region remains the facility identity key. Empty region is only reconciled from a unique matching detail result/root; ambiguous identifiers are not guessed.
- Offline tests cover manifest parsing and empty-region reconciliation.
- .NET CI run [#49685118680](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49685118680) passed: 251/251 tests, 0 warnings/errors. SDK portable run [#49685118343](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49685118343) passed, including PowerShell syntax parsing.
- Latest .NET run [#49685619161](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49685619161) passed the import CLI end-to-end smoke test, confirmed a generated schema-v2 ledger with one candidate suggestion, and confirmed the baseline input remained untouched.

### Still required
- Run sdk/build.ps1 on Windows x64 against the locally installed official MSFS 2024 SDK.
- Run sdk/scan-airports.ps1 with MSFS 2024 in a live flight session.
- Confirm the global inventory and all detail batches are complete; inspect at least one default and one third-party airport.
- Import the generated ledger, review the candidate suggestions, and separately verify visual scenery.
- Until this evidence exists, do not mark AIRMAP-001/AIRMAP-002/AIRMAP-003 or Stage 1 accepted. The checked-in ledger remains 0/270 verified.

## 2026-12-16 — automatic mapping and coverage report handoff

### New behavior
- Strict auto-verification rule v2: complete global inventory, complete unique ICAO+Region details, readable exact normalized airport-name match unique in catalogue and simulator facilities, China identity from the separate COUNTRY field, valid two-letter ICAO REGION matching the first two letters of a standard four-letter ICAO ident and consistent across inventory/root/result, valid coordinates, and catalogue SimulatorAirportIdent match when present. REGION is not a country code.
- Unknown country or missing/invalid ICAO REGION metadata remains a review-required suggestion. Known foreign-country conflicts, multiple facilities, or explicit catalogue ICAO conflicts remain ambiguous. Incomplete scans remain pending.
- Auto-verification stores the rule ID, required checks, raw scan SHA-256 and a per-airport evidence digest that also covers the catalogue identity fields and rule version.
- The existing review API can override an automatically verified match with an attributed decision. Re-importing identical evidence preserves decisions; changed evidence archives review history and recomputes.
- New airport-mapping report CLI emits Markdown and JSON coverage reports. The PowerShell scan pipeline creates both reports after applying the JSONL evidence.

### Outputs after a Windows/MSFS scan
- sdk/out/msfs-airport-scan.jsonl
- sdk/out/msfs-airport-mapping.generated.json
- sdk/out/msfs-airport-coverage-report.md
- sdk/out/msfs-airport-coverage-report.json

### Acceptance boundary
- Source implementation is committed and CI passed: .NET run #49696628471 built both applications with 0 warnings/errors, passed both CLI smoke paths and all 265 Core tests; SDK portable run #49696628468 passed, including the PowerShell scanner parser.
- No Windows SDK compile or live MSFS 2024 scan has occurred in this environment.
- The checked-in baseline remains 0/270 verified. Do not mark AIRMAP-001/002/003/004 accepted until live inventory, per-airport details and separate scenery/geometry checks are reviewed. CI confirms source behavior only; no Windows SDK compile or live simulator evidence is implied.
- The report counts geometry only for verified facility identities and reports visual scenery independently. A facility match must not be described as a verified visual scenery package.

### Latest baseline report artifact
- GitHub Actions [#49696911466](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49696911466) successfully generated and uploaded nationwide-airport-coverage-baseline (artifact ID 16953925514; Markdown and JSON files).
- The checked-in canonical 270-row ledger reports 0 verified facility identities, 0 auto verified, 0 human verified, 270 pending, and 0 visually verified scenes. This is a baseline report only; it is not live MSFS scan evidence.
- The same run passed both Release builds with 0 warnings/errors and 265 Core tests. SDK portable tests and PowerShell syntax parsing passed in run #49696628468.



### 2026-12-16 — SimConnect REGION rule correction
The earlier v1 condition `Region=CN` was based on an incorrect interpretation of the SDK field. Microsoft documents `SIMCONNECT_DATA_FACILITY_AIRPORT.region` as the ICAO region, while airport facility data has a separate `COUNTRY` member. Rule v2 now checks China in COUNTRY and validates REGION as a two-letter ICAO region code matching the first two letters of a standard four-letter airport ICAO ident and consistent across inventory/root/result. Regression fixtures now use `ZB` as the example ICAO region. This corrects matching logic only; no live airport matches have been claimed.


### 2026-12-16 — AIRMAP-003 scenery-package inventory handoff
- New sdk/scan-scenery-packages.ps1 reads UserCfg.opt / InstalledPackagesPath and inventories the MSFS 2024 package roots.
- Outputs msfs-scenery-package-inventory.json and .md. It reads manifest/layout, uses Package Order Hint when present, and extracts airport candidates from package naming and AirportServices/ICAO paths.
- scan-airports.ps1 invokes the package scanner automatically. The scanner never claims VFS mount state or visible-scene verification; SceneStatus remains independent.
- Fixture-based PowerShell tests and CI parser checks are added; hosted CI is pending.


### Latest verified commit — 2026-12-16
- Commit 175da48e8e727c62f4ba7452a136eb4790fb82f4 adds the local MSFS 2024 scenery-package inventory.
- .NET CI #49700837125 passed: 267/267 Core tests, both Release builds with 0 warnings/errors, and all CLI smoke tests.
- SDK portable CI #49700837211 passed: C++ portable tests, PowerShell parser checks and fixture-based package-inventory test.
- Still not a live simulator acceptance: package mount state and visible scenery remain unverified, and facility identity coverage remains 0/270 until the Windows/MSFS scan is run.


### 2026-12-16 — manual review workflow
- New CLI commands: review-facility and review-scene. The first records facility approve/reject decisions and candidate snapshots; the second records scene status, reviewer, UTC time, evidence file SHA-256 and scenery package ID.
- A scene cannot be reviewed until facility identity is verified. Default/third-party visual-scene verification requires a package ID. The package inventory alone is not proof of active or visible scenery.
- Exact CI run #49701426901 passed 267/267 Core tests, both Release builds with 0 warnings/errors, and the import/review/automatic-match/report CLI smoke tests.


### Scan startup simplification
sdk/scan-airports.ps1 now auto-invokes sdk/build.ps1 when the bridge executable is missing. The user still needs a Windows x64 Native Tools PowerShell environment, the official MSFS 2024 SDK and a running simulator. -Resume continues saved batches; -Reset discards the previous checkpoint; -NoAutoBuild disables auto-build.


### Latest exact-commit CI — 2026-12-16
- Commit: 04796ffa3d37aa325e62dc54db50e0d922868ebd.
- .NET run [#49701917094](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49701917094): Release builds 0 warnings/errors; import, facility-review, scene-review, strict auto-verification and coverage-report CLI smoke tests passed; 267/267 Core tests passed.
- SDK portable run [#49701917226](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49701917226): all portable C++ tests and PowerShell parser/package-inventory fixture tests passed.
- The auto-build path itself still requires native Windows/MSVC/official SDK verification; no live MSFS scan has occurred. Facility identity coverage remains 0/270.


### Exact-commit CI — manual mapping without exact name candidate
- Commit: 357e37cf9f580807e12c05dc214cb994f0066b6e.
- .NET run [#49703362221](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49703362221): both Release builds succeeded with 0 warnings/errors; import, facility review, scene review, no-exact-name facility search/manual mapping, auto-match and coverage-report CLI smoke tests passed; 269/269 Core tests passed.
- The test proves a no-exact-name airport can be manually mapped only from the same complete global scan and with an evidence digest match. It is a synthetic fixture test, not real airport mapping.


### Package-type classification refinement — 2026-12-16
- The local package inventory now distinguishes GENERIC_AIRPORT and BESPOKE_AIRPORT core airport data, CUSTOM_AIRPORT_LIFE airport-service packages, third-party airport packages/patches, GENERIC_SCENERY core generic scenery, third-party local/world scenery and scenery patches.
- Exact-commit SDK portable CI [#49704331196](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704331196) passed the PowerShell parser and fixture test for Community2024 airport package, Official2024 generic airport data, CUSTOM_AIRPORT_LIFE and regional scenery classification.
- Exact-commit .NET CI [#49704331227](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704331227) passed both Release builds with 0 warnings/errors and 269/269 Core tests.
- This remains package inventory code/fixture verification; it is not a scan of the user's installed packages or proof of VFS mount/visible scenery.


## 2026-12-16 新窗口交接与 V2 功能清单

**交接状态**　仅恢复项目、核对资料与验收证据，等待用户安排。未启动编码、架构研究或模拟器扫描。下次先读原仓库 `main` 的本文件末节，再核对最新提交和账本。只使用此仓库与 `main`。

- 仓库工程 Phase 0 与 Phase 1 已验收。用户 V2 阶段一为需求确认，沿用已选方案 A 的全国机场映射验收条件，当前仍未关闭。V2 阶段二为架构、接口、数据、兼容性与依赖研究，待映射验收后安排。V2 阶段三正式开发须有用户明确指令「需求确认完成，开始开发」。启动模板对口令的引用及历史专项授权均不扩大本轮范围。
- 恢复基线为 [`3a3fe56`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3a3fe56b53c517c8d167cc78f0fb97a4e230a423)，文档记录地景包分类及 CI。已核对该提交的 [.NET 日志](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704598987) 与 [SDK 离线测试](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704598897)。两次 Release 构建均为 0 警告、0 错误，Core 269 通过、0 失败、0 跳过。命令行导入、审核、匹配、覆盖报告及 C++ 协议、PowerShell 样例测试通过。前两次代码或测试提交为 [`f9e403f`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f9e403f62b91973559bfa481515247f2c921644e) 修正分类测试预期、[`86f8091`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/86f8091ae6c9ca383c559df369b3b7e85385ab28) 细分地景包类型。此次交接仅改 `docs/HANDOFF.md`，提交见[本文件历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。
- 九份文档齐全。[项目总纲](../PROJECT_MASTER.md)、[需求](REQUIREMENTS.md)、[架构](ARCHITECTURE.md)、[开发状态](DEVELOPMENT_STATUS.md)、[决策](DECISIONS.md)、[接口](API_REFERENCE.md)、[测试](TESTING.md)、[变更记录](CHANGELOG.md) 和本文件均已读取。另核对[路线图](ROADMAP.md)、[阶段门槛](PHASE_GATES.md)和[核心验收报告](PHASE_1_ACCEPTANCE_REPORT.md)。历史段落的空目录、城市考据进度、旧版 REGION 规则及早期授权范围不覆盖最新决定。

### 当前最先待执行的工作

**AIRMAP-001 的实机验证**须等用户安排。在 Windows x64、MSVC、官方 SDK 和运行中的 MSFS 2024 环境，验证原生编译与既有扫描流程，检查完整清单与机场详情，保留原始证据。先看 [SDK 说明](../sdk/README.md) 与 [自动匹配规则](AIRPORT_MAPPING_AUTOMATION.md)。未取得实机数据前不推断缺失机场，不用样例、包目录或旧城市资料代替。

| 任务 | 当前状态 | 仍需验收 |
|---|---|---|
| AIRMAP-001 | 🔄 已有 Bridge 源码、批量扫描及断点续扫入口 | ☐ 官方 SDK 原生编译、全量清单和实机详情采集 |
| AIRMAP-002 | 🔄 账本、严格匹配 v2、人工复核及无精确名称时的搜索已有离线证据 | ☐ 导入同一份完整实扫，逐条确认设施或有证据的不可用状态。无精确名称时保留待审 |
| AIRMAP-003 | 🔄 有包分类与地景审核工具 | ☐ 核查挂载、实际可见地景来源和各项几何能力。设施匹配与地景可见分开验收 |
| AIRMAP-004 | ☐ 全国实测报告与阶段验收尚未执行 | 现有报告工具可生成基线。实扫后核清未决、冲突、缺项与覆盖，再提交验收 |

[机场目录](../data/airport-catalog.json)和[映射账本](../data/msfs-airport-mapping.json)各有 270 个唯一 ID，集合相同。逐项核对得出 270 条均为 `pending-msfs-data`，已核验 0，证实不可用 0，视觉地景已核验 0。历史 88 条关联、85 个不同名称仅保留为[命名候选](../data/city-node-candidates.json)。不再采集外部服务城市、行政所在地或定期航班证明。[正式频率主数据](../data/frequency-plan.json)的大区、城市、机场、交接路线均为 0。不得以样例或模拟器频率填充。

### 已有工程验收，按原范围保留

| 任务 | 已验收范围 |
|---|---|
| ☑️ Phase 0 | Core、控制台及离线手机演示、测试工程、CI 和文档基础 |
| ☑️ M1-01 | 呼号、跑道、高度、航向、速度五项文本复诵核对 |
| ☑️ M1-02 | 飞行阶段、席位状态及过期交接取消 |
| ☑️ M1-03 | 原创频率模型与校验、适配器模拟下的逻辑转频 |
| ☑️ M1-04A | 270 条机场身份目录、结构校验与回归测试 |
| ☑️ M1-04B1、M1-04B2 | 各十条历史城市关联批次，已归档，不累计到实机进度 |
| ☑️ M1-05 | 自动、点击、按键三种文本分发与防重复 |
| ☑️ M1-06 | 中文纠错与原指令绑定 |
| ☑️ M1-07 | 会话内存事件顺序与关联记录 |
| ☑️ M1-08 | 七席位、九意图、中英文确定性解析 |
| ☑️ M1-09 | 单机逻辑全流程、边界保护和回归。[`dc2d62f`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/dc2d62f34500bb74f6c67ddf6ff883f1f462330d) 验收时 220 项通过 |
| ☑️ QA-001 | [机场目录测试基线修复](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49651817451)，仅测试维护 |

### 架构边界与待定事项

- Windows 桌面 Host 编排会话、UI、本地数据与语音。独立 x64 SimConnect Bridge 负责模拟器接口。.NET 8 确定性 Core 掌握许可决定权，AI 仅提出意图与措辞。豆包 STT/TTS 经适配器接入，同一输出统一调度。上述为既有设计，尚缺完整桌面与实机集成。WPF 和可选游戏内面板仍属方案，绿色箭头及 HUD 为明确需求。
- 机模缺项须隔离并允许手动降级，飞行员始终有最高控制权。禁止绕过授权、捏造位置气象导航或用真实频率、程序、交接表建立网络。云故障时本地基础管制继续。外部航班与模拟目标分源显示。
- 🔄 V02　机坪独立计数经离线测试，实机来源仍待验证。停机位数据不能代替机坪核验。
- ⚠️ R03.04　[电台契约](RADIO_INTEGRATION.md)要求备用频率写入、核对、激活与活动频率回读。[现有桥接说明](../sdk/README.md)仅描述受限的空中 COM1/2 活动频率写入。地面、备用侧、机型差异与频率间隔支持仍待核对。原频道复诵完成前不转频，实际活动频率不匹配不切席。
- 待定设计包括机场并席规则、城市终端与 ACC 拓扑、原创频率分配和交接路线，SimBrief 与手动计划合并、AIRAC 差异处理，机型适配清单与多人目标可见范围，豆包模型、授权音色及额度，语音抢占恢复细则，界面与更新流程，国内云供应商、短信成本、额度及迁移。外部真实航班只预留接口。技术验证留到对应阶段。
- 唯一发行文件为 `Chinese-AI-ATC-Pro-Setup.exe`。家庭与网吧共用，不发布 ZIP 便携版。自动安装、环境与模拟器检测、自动更新、配置保存、安全退出和完整卸载均保留。

### 44 个模块与逐项状态

开发口径（2026-12-26 起）：44 个模块为 ☑️ 17、🔄 26、⚠️ 1、☐ 0；140 个追踪项为 ☑️ 71、🔄 67、⚠️ 1、☐ 1。☑️ 只表示开发完成，不表示电脑/实机验证完成；电脑操作验证任务见[PC_VERIFICATION.md](PC_VERIFICATION.md) 和 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md)（当前 5/22 已验证，3 项可开始）。完整产品验收仍为 0/44 模块。MOD-09 已推进 R05.03 实时设施读取和 R05.05 离线滑行规划，批量采集工具归 MOD-02；地图、路线和绿色引导尚未验收。进度按本表和[最新交接](#latest)核对，历史快照保留原数值。

> 2026-12-23 用户决定：当前没有可用 Windows 测试电脑；需要电脑、MSFS 2024、真实 COM 或真实设备验证的项目暂置待定，等用户以后到网吧统一处理。离线任务继续推进；待定不是验证通过，电脑验证现为 5/22（PC-19、PC-15，2026-12-26；PC-02，2026-12-27；PC-22、PC-03，2026-12-30），产品验收仍为 0/44。

[原需求快照](https://github.com/lzsg158/Chinese-AI-ATC-Pro/blob/3a3fe56b53c517c8d167cc78f0fb97a4e230a423/docs/REQUIREMENTS.md)共 17 节 126 个产品复选框，原文件勾选 0 项。R节号.序号固定对应快照内各节的复选框顺序，保留原文全部条件，后续不因插入而重排。V 编号将 V2、总纲、路线图和交互细则另行拆分以便追踪。共 140 个独立追踪项，含 126 个原项和 14 个补充拆分项。既有工程验收单独列示，不重复计为产品验收。

| 模块 | 状态与范围 | 子项编号与状态 |
|---|---|---|
| MOD-01 | 🔄 中文 AI ATC | ☑️ R01.01 中文对话和英文模式 <br> ☑️ R01.03 呼号、航司、意图及飞行参数识别 <br> 🔄 R01.04 飞行阶段和多机会话（已实现离线基础；复审发现身份变更未撤销旧复诵/播报/交接授权，须修复并回归；实机记录不变） <br> ☑️ R01.09 通话与复诵历史（原清单范围完成；Core 保留清理、Host 日期筛选与保留清理已接入） <br> 🔄 R01.10 许可规则校验（[遥测中断隔离已通过离线回归](#r0110-gap)，Host 离线审核预览已接入，生产证据来源与实机待验） <br> ☑️ V01 AI 候选意图接入（Core 安全边界、Host 离线演示入口与 OpenAI 兼容 HTTP 候选提供方已接入；仅候选、不绕过确定性校验，真实模型/网络与语音待验） |
| MOD-02 | 🔄 全国运输机场数据库 | ☑️ R02.01 大陆运输机场目录 <br> ☑️ R02.02 身份、省区、模拟器标识及状态 <br> ☑️ R02.08 缺项和覆盖面板 <br> 🔄 R17.01 设施映射 <br> 🔄 R17.02 地景来源及可用性 <br> 🔄 R17.03 几何能力 <br> 🔄 V02 机坪已独立记录，实机来源未验证 |
| MOD-03 | ☑️ 全国原创机场频率 | ☑️ R02.05 原创频率赋值 <br> ☑️ R02.06 版本、频率间隔和冲突校验 |
| MOD-04 | 🔄 原创城市区调频率 | ☑️ R02.04 终端及 ACC 扇区 <br> ☑️ R02.07 机场至终端至区调的交接路线 <br> 🔄 R17.04 全国原创席位、频率网络与管制逻辑（离线逐段解析、Host 预览、放行/改航状态入口、SimBrief OFP 航路规范化与当前已确认计划放行入口已合入；完整航路点/扇区解析、真实 COM/实机待完成） |
| MOD-05 | ☑️ 七类席位 | ☑️ R01.02 放行、机坪、地面、塔台、离场、进近、区调的中式专业用语 <br> ☑️ R02.03 逐机场席位配置及合并 |
| MOD-06 | 🔄 全程雷达与引导 | ☑️ R04.01 自机目标和飞行条（离线组装与 Host 飞行条已合入，实机待验） <br> 🔄 R04.04 飞行参数与航迹（离线记录已合入，实机待验） <br> 🔄 R04.05 航向高度速度引导（离线校验已合入，实机待验） <br> 🔄 R04.06 进近、复飞与交接（离线评估+Host入口/自动化联动控制台已接入，实机待验） <br> 🔄 R04.07 跑道占用及地空冲突（离线判定+Host入口/自动化联动控制台已接入，实机待验） <br> 🔄 V06 进近排序（离线判定+Host入口/自动化联动控制台已接入，实机待验） |
| MOD-07 | 🔄 语音引导联动 | 🔄 R04.08 语音雷达引导（离线入队+Host入口/自动化联动控制台已接入，真实TTS/实机待验） <br> 🔄 V07 可选自动驾驶联动（离线判定+Host入口/自动化联动控制台已接入，真实自动驾驶/实机待验） |
| MOD-08 | 🔄 飞行员优先 | 🔄 R04.09 随时接管并解除联动（离线统一协调、五协调器默认接入、Host 接管/解除按钮与共享协调器控制台已合入，实机待验） |
| MOD-09 | 🔄 独立机场地图 | ☑️ R05.01 地图显示（离线图层组装、Host 文件入口与 WPF 点图层渲染；真实设施数据与实机待验） <br> 🔄 R05.02 默认及第三方地景识别（离线识别+Host入口） <br> 🔄 R05.03 跑道、滑行道节点、机坪与机位数据（实时读取部分，待实测） <br> 🔄 R05.05 滑行路线规划校验（离线实现，实机待验） <br> 🔄 R05.09 按可靠几何重算（离线重算+Host入口） |
| MOD-10 | 🔄 游戏内滑行引导 | 🔄 R05.06 绿色箭头（离线模型+Host入口/自动化联动控制台，游戏内渲染未接） <br> 🔄 R05.07 HUD（离线提示文本+Host 控制台入口） <br> 🔄 R05.08 滑行道名、转弯、等待点和偏航（离线判定+Host 控制台入口） |
| MOD-11 | 🔄 机位识别 | 🔄 R05.04 区分廊桥和远机位（已做离线核对，实机待验） |
| MOD-12 | 🔄 SimBrief | 🔄 R06.01 授权读取计划（官方 HTTPS 读取+解析+可选本机用户名保存+本机授权授予/撤销及账号引用绑定，真实账号归属与实机未验，每次读取仍需显式同意，计划预览明示来源与 AI 参与声明） <br> 🔄 R06.03 呼号、机型、起降场、备降、巡航高度、航路及 SID/STAR（离线解析+航路语法结构化+OFP 导航日志原值，导航身份待验） |
| MOD-13 | ☑️ 手动计划 | ☑️ R06.02 输入航路和航点（原清单范围的离线草稿与 Host 航点级编辑完成；真实导航数据与 Windows 桌面人工操作见电脑验证） |
| MOD-14 | 🔄 AIRAC 兼容 | 🔄 R06.05 FMS、MSFS、SimBrief 新旧周期（离线周期比较） <br> 🔄 R06.06 冲突提示和手动替代（单一替代自动并明说，多候选待确认结构化，同名 SID/STAR 内容不同拒绝自动替换） <br> 🔄 R06.07 缺失不伪造、不静默替换 |
| MOD-15 | 🔄 机模兼容 | 🔄 R07.01 默认（已从 Bridge 遥测读取当前机模标题；分类/能力需人工声明） <br> 🔄 R07.02 付费（授权不绕过；人工声明与降级） <br> 🔄 R07.03 可兼容修改版（未核实降级；人工声明） <br> 🔄 R07.04 FMS、电台、自动驾驶、襟翼、起落架及状态检测（能力模型+人工声明；真实接口控制未验） <br> 🔄 R07.05 机型能力档案和降级（标题读取+人工声明+身份/代次变化清旧声明+本机档案持久化但不保存付费/修改版确认；真实档案未验） <br> 🔄 R07.06 缺失隔离（单项缺失不拖停 ATC；Host 声明窗口接入） |
| MOD-16 | 🔄 豆包 STT | 🔄 R08.01 安全配置（本机设置+环境变量引用、官方端点/变量名校验、凭据不落盘；豆包 v3 协议帧与客户端已实现，真实豆包连接待验） <br> 🔄 R08.02 普通话识别和航空术语规范化（离线 PTT 转写闸门+航空数字/术语规范化，豆包 v3 流式识别客户端已实现；真实音频与授权待验） <br> 🔄 R08.08 密钥与日志保护（密钥引用/脱敏、日志与设置文件不含密钥；真实云端日志审计待验） |
| MOD-17 | 🔄 豆包 TTS | 🔄 R08.03 安全配置（本机设置+环境变量引用、官方端点/变量名校验、凭据不落盘；豆包 v3 TTS 客户端已实现，真实豆包合成待验） <br> 🔄 R08.04 授权音色 ID 列表（操作员本机允许清单+格式/重复校验+持久化；云端授权未验） <br> 🔄 R08.05 分角色分席位配置与试听（本机角色/席位音色、音量/语速/风格分配+Host 窗口；真实试听未接） <br> 🔄 R08.06 语速音量风格（本机配置与校验；真实 TTS 未接） <br> 🔄 R08.07 模型、音色和额度状态（本地状态明确未验证/未知；云端查询未接） |
| MOD-18 | 🔄 三种复诵 | 🔄 R01.05 自动（Core 自动复诵+Host 离线控制台） <br> 🔄 R01.06 点击（Host 离线触发） <br> 🔄 R01.07 可配置按键或 PTT（本机模式/演示 PTT 键持久化；全局/摇杆待验） <br> 🔄 R01.08 核对及中文纠错（Core+Host 文本入口） <br> 🔄 V18 同一许可文本的播报、失败及取消状态（Core 状态机+Host 状态入口；真实音频待验） |
| MOD-19 | ⚠️ 自动及手动转频 | 🔄 R03.01 自动 <br> 🔄 R03.02 点击或快捷键（Host Bridge TUNE 命令客户端已实现；界面与真实 COM 待验） <br> ☑️ R03.03 驾驶舱手调检测（离线检测器与 Host 无线电面板显示；实机手调与自动流程撤权待 LIVE-01/02） <br> ⚠️ R03.04 活动与备用频率读回（COM1/2 只读遥测已扩展，待实测） <br> 🔄 R03.05 原频道复诵结束后调谐 <br> 🔄 R03.06 实际活动频率匹配后换席 <br> 🔄 R03.07 失败保留原席并降级 <br> ☑️ V19 复诵和转频独立配置及六种组合（离线状态机/配置/界面；真实 COM 与实机组合验证待 PC-06/LIVE-01） |
| MOD-20 | 🔄 国内航司呼号 | ☑️ R10.01 航司名称和标识（54 家，来源与别名已记录） <br> 🔄 R10.02 核实呼号及读音（公开权威来源交叉核对；逐家最终核实与真实语音/发音验收未完成） <br> ☑️ R10.03 中英文读法（全目录与航班号/尾字母） <br> ☑️ R10.04 航班数字读法与匹配（会话与复诵别名匹配） <br> ☑️ R10.05 区分 IATA、ICAO 和口头呼号（新增 IATA 同码冲突查询） |
| MOD-21 | ☑️ AI 副驾驶 | ☑️ R09.01 各机型航前至关车全流程检查单（4 类机型原创通用模板 + 操作员声明的机模标题联动与换机重验；真实机模探测、专属程序内容与实机待验） <br> ☑️ R09.02 自动播报（离线自动读项入统一音频队列；真实 TTS/音频待验） <br> ☑️ R09.03 手动操作及逐项确认（Core 状态机 + Host/WPF 离线检查单窗口） <br> ☑️ R09.05 着陆构型提醒（Core 状态机 + Host/WPF 窗口显示，无真实语音） |
| MOD-22 | ☑️ 性能与构型播报 | ☑️ R09.04 V1、VR、V2、抬轮、正上升率、起落架及襟翼（飞行员输入+文字播报；真实遥测/音频待验） <br> ☑️ R09.06 核实机型性能数据或采用飞行员输入（采用飞行员手动输入；已验证机型性能适配器未实现） |
| MOD-23 | ☑️ AI 机长广播 | ☑️ R11.01 按阶段自动（离线阶段广播入队，真实播报待验） <br> ☑️ R11.02 手动播控和重播（离线队列控制，真实音频待验） <br> ☑️ R11.03 中英双语（文字/请求语言，真实音频待验） <br> ☑️ R11.04 独立音色（Captain 角色与分配模型，真实音色待验） <br> ☑️ R11.05 延误、颠簸及备降等场景（离线场景状态，真实播报待验） |
| MOD-24 | ☑️ AI 客舱广播 | ☑️ R12.01 双语安全及服务广播 <br> ☑️ R12.05 乘务长与乘务员音色 <br> ☑️ V24 自动及手动播控 |
| MOD-25 | ☑️ 送餐广播 | ☑️ R12.02 自动与手动 <br> ☑️ R12.03 餐饮、特殊餐、暂停、恢复与结束 <br> ☑️ R12.04 颠簸及安全暂停 |
| MOD-26 | ☑️ 目的地介绍 | ☑️ R12.06 乘务长仅在进近前播报一次城市风光和地标（离线队列与状态完成；5 条精修 + 按已核验机场映射记录 ID 覆盖全国 270 条通用到港文案，不编造地标/英文地名；真实音频/首个音频帧/实机待验） |
| MOD-27 | 🔄 Global Audio Manager | ☑️ R13.01 全角色共用队列（统一队列 + Host 管制回复入队；真实 TTS/物理输出待验） <br> 🔄 R13.06 分角色音量、声音和播放设置（角色配置已注入统一队列并形成入队快照；真实 TTS/播放待验） <br> ☑️ R13.07 手动暂停恢复与历史（离线队列控制台与内存历史；真实音频待验） |
| MOD-28 | 🔄 语音优先级 | ☑️ R13.02 优先级与中断（离线逻辑队列与确认停止流程；真实音频/PTT待验） <br> ☑️ R13.03 同通道防重叠（逻辑通道模型与并发/互斥回归；物理通道绑定待验） <br> 🔄 R13.04 恢复或取消（Cancel/Restart 策略与暂停/恢复已实现，音频片段续播待验证） <br> ☑️ R13.05 消息过期（离线队列 TTL 与 Host 控制台过期设置；真实音频待验） <br> ☑️ R13.08 安全提示优先（SafetyCritical 入队优先及确认停止后抢占；真实输出待验） |
| MOD-29 | 🔄 模拟器实时气象 | 🔄 R14.01 QNH、风、温度、露点、能见度和云况（离线输入适配已完成，MSFS/COM 接入待做） <br> ☑️ R14.05 禁止虚构气象或跑道（只读 Host 面板与边界测试） <br> ☑️ R14.06 标明过期或不可用（只读 Host 面板与边界测试） |
| MOD-30 | 🔄 ATIS | ☑️ R14.02 情报代码与修订（离线 Core） <br> ☑️ R14.03 中英文文本（离线 Core） <br> 🔄 R14.04 自动、手动及语音请求播放（离线 Core 编排+Host 快照载入与播放入口已实现，真实音频/TTS/语音与实机待接入） |
| MOD-31 | ☑️ 一键诊断 | ☑️ R16.11 诊断并导出报告 |
| MOD-32 | ☑️ 航班自动记录 | ☑️ R15.01 飞行状态、阶段、航线、管制、复诵和转频记录（离线 Core 基础与 Host 自动采集完成；真实 COM/实机待验） <br> ☑️ R15.02 副驾驶与客舱事件时间戳（Core 校验、用户设置与 Host 机组事件记录入口已实现；真实机组语音/实机验证待做） <br> ☑️ R15.08 本地存储、检索、导出、保留及可选云备份（本地检索/导出/保留、Host 归档窗口与可选同步目录备份已实现；真实云服务同步/实机未验） |
| MOD-33 | ☑️ 回放 | ☑️ R15.03 时间轴暂停、定位和变速（Core 与 Host 只读回放窗口） <br> ☑️ R15.04 航迹、文字与日志同步（Core 与 Host 只读回放窗口） |
| MOD-34 | ☑️ 着陆分析（离线核心与 Host 入口） | ☑️ R15.05 接地垂速、地速、姿态、位置、中线偏差、构型及气象（离线 Core 与 Host 请求入口；样本可来自本机航班记录，真实 MSFS/COM 与实机待验） <br> ☑️ R15.06 按机型和跑道综合评分（离线规则引擎与 Host 入口；真实机型/跑道规则数据待验） <br> ☑️ R15.07 缺测标注（离线 Core 与 Host 报告） |
| MOD-35 | ☑️ 实时航线地图（离线核心与 Host 只读显示） | ☑️ R06.04 航线与进度（离线层与进度状态机；真实 MSFS 导航/Windows 实机待验） <br> ☑️ R16.01 自机、计划航线与实际轨迹（离线图层与 Host 显示；真实遥测/实机待验） |
| MOD-36 | 🔄 模拟器交通 | 🔄 R04.02 AI 及可读取对象（Host 交通表显示来源、样本时间与可读呼号；桥接未提供可信 AI/对象类型，分类未知、实机待验） <br> ☑️ R16.02 展示全部可靠可枚举交通（Host 交通表显示完整/部分快照与目标清单，部分快照不可建会话；真实 MSFS 枚举待验） <br> ☑️ R16.03 目标来源和时间戳（显示桥接来源与样本年龄；实机待验） |
| MOD-37 | ☑️ 多人联机（离线能力与展示） | ☑️ R04.03 联机目标与能力限制提示（离线能力模型/展示器与 Host 状态；仅来源明确标注的才标为联机；真实多人环境待验） |
| MOD-38 | 🔄 外部真实航班 | ☑️ R04.10 接口预留（只读接口与独立车道） <br> 🔄 R16.04 真实与模拟目标分开显示（Host 独立窗口已做，真实来源未接） |
| MOD-39 | ☑️ 账号（离线账号边界） | ☑️ R16.09 统一用户名注册登录（任意用户名 1–32 字符，无需手机号/邮箱/验证码；已补用户名找回密码、离线账号文件持久化与 DPAPI“记住用户名和密码”；Core 保留手机/邮箱渠道兼容边界、Host 离线账户窗口（深蓝塔台背景三态交互）与测试；真实云账号/短信/邮件、OS 受保护持久化与 Windows 实机未验） |
| MOD-40 | 🔄 国内云服务 | ☑️ R16.10 国内免费额度及短信成本（离线公开资料记录与校验；新增离线提供方适配层只读目录/评估/迁移预览，未登录账户、未核实实际资格） <br> ☑️ R16.12 云故障时保留本地基础管制（离线状态边界；未接入真实云适配器） |
| MOD-41 | ☑️ 主界面与模块 UI（离线范围） | ☑️ R16.05 仪表板与完整功能页（离线仪表板与七个功能页入口；Windows 界面人工操作与实机未验） <br> ☑️ V41 无线电面板、发射结果、快捷键冲突提示和电台选择（离线快照/冲突检测与 Host 只读面板；真实 COM/音频、全局快捷键和 Windows 实机未验） |
| MOD-42 | 🔄 统一安装程序（脚本已写，未构建实测） | 🔄 R16.06 家庭及网吧同一安装包（Inno Setup 脚本与单 Setup.exe 构建脚本已写；未在 Windows 构建/实测） <br> 🔄 R16.07 检测 MSFS 2024 和运行环境及自动更新（PowerShell 环境检测与更新清单检查脚本已写；未在 Windows/真实更新源实测） <br> 🔄 V42a 自动安装（安装脚本；未实测） <br> 🔄 V42b 保存配置（安装/卸载保留配置策略已写；未实测） <br> 🔄 V42c 完整卸载（卸载脚本与用户数据询问删除；未实测） |
| MOD-43 | 🔄 家庭与网吧兼容 | ☑️ R16.08 安全退出及凭据清理（离线会话标记、网吧模式凭据/会话文件清理、异常退出下次启动恢复；真实 Windows/网吧环境未验） <br> 🔄 R16.13 发布打包、兼容矩阵和验收记录（离线矩阵/证据登记与打包脚本修正已落地，见顶部 PC-18 条；真实 Windows 家庭/网吧验收未做，LIVE-05 Incomplete） |
| MOD-44 | 🔄 永久交接 | 🔄 V44a 逐项编号和验收证据 <br> 🔄 V44b 模块及总进度同步 <br> 🔄 V44c 每次任务交接和 main 提交追踪 |

状态口径（2026-12-23 用户确认）：☑️ 表示开发完成，已核对实现、功能测试、本地兼容性/数据校验、技术文档、main 提交和对应 CI；**不等于** Windows/MSFS/真实 COM/豆包/云/安装环境验证通过。需要电脑操作的任务单独列在 [PC_VERIFICATION.md](PC_VERIFICATION.md)，当前 3/21 已验证（PC-19、PC-15、PC-02）。⚠️ 表示开发因实机或外部条件受阻或无法判定完成。正式发布前仍须完成[发布前实机验收清单](PHASE_GATES.md#deferred-live-checks)和全部电脑验证。每次开发验收同步更新需求、模块与总进度、DEVELOPMENT_STATUS.md、HANDOFF.md 和提交记录。


## 2026-12-16 · 阶段一离线机场工具

用户已明确发送「需求确认完成，开始开发」，授权先开发无需用户电脑的阶段一机场工具及测试。上一节 44 模块与 140 项清单继续适用。☑️ AIRMAP-003-O1 机坪离线记录、覆盖报告、索引导入和否决回退已通过离线验收。原生 Bridge 未输出机坪计数时显示未知。仅调整云端可验证部分，原始账本未动，实机 0/270，未开启 V2 阶段二。


### 2026-12-16 · MOD-02 离线核验

- ☑️ AIRMAP-003-O1　[d696ea2](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d696ea2e0704a11a602f862d9e11464304d455d7) 的 [CI 49718275788](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49718275788) 通过，两次 Release 构建 0 警告、0 错误，282 项测试通过，0 失败、0 跳过。覆盖 3000 条乱序样例、旧版账本、机坪独立计数、无效证据、审核否决与历史保留。只验收离线工具。
- ☑️ AIRMAP-004-O1　[9a7a827](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9a7a82777625cd9932107db515053e3bc718f4ad) 的 [CI 49718577959](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49718577959) 通过，两次 Release 构建 0 警告、0 错误，286 项通过、0 失败、0 跳过。中文待办与 JSON 逐机场分组已通过真实目录基线和合成场景回归。该次 CI 已生成 nationwide-airport-coverage-baseline 报告（制品 16963550064）。此项只涉及离线报告。R02.08、R17.03 与 V02 保持 🔄。正式产品仍为 0/44，完整模块状态 6 项进行中，1 项问题待处理，37 项未开始。全国实机核验 0/270，V2 阶段一未通过，下一项实机工作 AIRMAP-001。

### 上批目录核查与历史待办

本轮两项离线任务合计新增 17 个测试用例，未提交任何模拟机场匹配。目录和账本 ID 集合一致，270 个规范化名称互异，覆盖 31 个省级行政区和 7 个民航地区。按当前基线，270 项归为同一次批量采集，当前无需人工逐条审查。实扫后再按待办核查，有名称冲突或缺项时才按具体原因处理。

| 目录分组 | 机场数 | 待采集 |
|---|---:|---:|
| 华北 | 37 | 37 |
| 东北 | 28 | 28 |
| 华东 | 52 | 52 |
| 中南 | 44 | 44 |
| 西南 | 57 | 57 |
| 西北 | 24 | 24 |
| 新疆 | 28 | 28 |
| 全国 | 270 | 270 |

仍缺官方 SDK 原生构建、实机设施清单和可视地景证据。AIRMAP-001 至 003 保持 🔄，AIRMAP-004 实机验收报告保持 ☐。如继续离线工作，优先检查扫描中断恢复时对旧批次、缺包及损坏证据的处理。每次先读取 main 最新交接与提交，不能用离线测试解锁阶段二。


## 2026-12-16 · AIRMAP-001-O1

☑️ AIRMAP-001-O1　[65a2a71](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/65a2a716533e911e1aafee81ff5b885371f810b7) 的 [Windows 和 Ubuntu 扫描回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49719852146) 各通过 15 个场景，含损坏、丢包、非零退出、重试、旧记录隔离及断点恢复。原清单与有效片段合并后可复现。[.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49719852243) 两次 Release 构建均为 0 警告、0 错误，286 项全部通过。仅验收测试进程驱动的离线流程。

- ☑️ AIRMAP-001-O2　[44bc6da](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/44bc6da01e7afb57ba4a6b65d7896b4339fd4b46) 的 [扫描与协议回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720236625) 已通过。Windows 和 Ubuntu 各通过 16 个扫描场景及独立测试目录中文匹配，MSVC x64 与 Linux g++ 通过 wire_test.cpp。此前中文样例改名后损坏用例未真正修改测试文件，已纠正并增加断言。[.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720236684) 287/287，构建 0 警告、0 错误。只验证离线读取器与导入链路，未编译官方 SDK Bridge。
- ☑️ AIRMAP-003-O2　[49d7b74](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/49d7b7486cf61c874824c475651e8ecf8d71f3fb) 通过 [Windows 与 Ubuntu 离线回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720435899) 和 [.NET 287/287](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720435913)。盘点能区分完整、部分、空目录、不可用，能识别缺失及损坏清单，避免误取服务包名称中的 LIFE。两平台各通过 16 个模拟扫描场景，未连接真实 MSFS。

## 2026-12-16 · 阶段一交接更新

本轮 AIRMAP-001-O1、AIRMAP-001-O2、AIRMAP-003-O2 三项离线工具已验收。沿用 Windows 桌面 Host、独立 SimConnect Bridge 和确定性 Core。测试进程位于 sdk/tests，只用于隔离回归。先前的离线续扫、重试和损坏检测待办已处理。最新代码和验收链接见上文，文档同步提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

- 🔄 MOD-02 机场目录 270/270，实机核验 0/270，270 条均待采集，没有机场被判定不可用。正式模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37。V2 阶段一未关闭，阶段二未开始。
- 🔄 AIRMAP-001 下一项需在实际安装 MSFS 2024 的 Windows 环境用官方 SDK 编译 Bridge 并采集全球清单及完整设施详情。托管 Windows CI 只编译了离线协议测试，尚未验证官方 SDK 联接或具体地景编码。
- 🔄 AIRMAP-002、AIRMAP-003 等待真实证据。全量输出为 `sdk/out/msfs-airport-scan.jsonl`，本地包清单为 `sdk/out/msfs-scenery-package-inventory.json`。按报告处理冲突，独立核对挂载、可视地景和几何能力。当前原生桥接没有独立机坪数量，缺失时保留未知。若仅替换地景细节，清单指纹可能不变，需使用新输出路径重新采集。
- ☐ AIRMAP-004 待实测完成后生成全国验收报告。不得用测试目录替换正式账本。换窗口先读取 main 的最新 HANDOFF.md。

<a id="current-plan-b"></a>
## 2026-12-16 · 方案 B 生效，V2 阶段二进行中

用户同意将实机验收集中到发布前。既有方案 A 继续决定机场数据来源。旧记录中“实机映射完成后才能启动阶段二”的限制已经取消。阶段一仍有实机待验项，原工程 Phase 1 独立 Core 的验收继续有效。

| 任务 | 状态 | 进度 |
|---|---|---|
| ARCH-201 | 🔄 | [机场标识与频率网络首轮设计](ARCHITECTURE.md#stage2-data) 已核对目录、账本、频率模型、校验器及 COM 契约，草案未写入运行数据 |
| ARCH-202 | 🔄 | [设计稿](ARCH_202_NETWORK.md) 和[静态复核](ARCH_202_CHECKS.md) 已提交评审，暂未定稿。270 条分组、260 个节点、570 条有向连接，不计实机覆盖 |
| ARCH-203 | 🔄 | [连续区调与转频](ARCH_203_HANDOFF.md) 首轮设计和[离线推演](ARCH_203_CHECKS.md) 已记录，运行时关联编号和实际 COM 待验证 |
| ARCH-204 | 🔄 | [备用交接与人工处理](ARCH_204_FALLBACK.md) 已提交评审，未进入实现 |
| AIRMAP-001 至 003 | ⚠️ | 三项实机部分后置。五项离线工具子任务保留验收。正式目录 270 条，实机 0 条，待采集 270 条，证实不可用 0 条 |
| AIRMAP-004 | ☐ | 待实扫证据齐备后生成全国验收报告 |
| LIVE-01 至 05 | ⚠️ | [发布前实机清单](PHASE_GATES.md#deferred-live-checks) 持续跟踪全部实机集成与安装验收 |

44 个模块、140 个原追踪项与五项验收标准保留。模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37。架构研究和实机验收分组不重复计入模块数。正式频率主表四类集合均为空，未新增、虚构或自动分配机场标识。设计登记不代表正式实现。

[c606915](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c6069151d7149761f2a6c0701dd1f277e88f06d3) 已登记方案 B 与 ARCH-201。ARCH-202 与后续设计进度见下文。

### ARCH-202 复核结论与未决项

保持桌面 Host、独立 Bridge 与确定性 Core。88 条候选关系沿用，另提 182 条项目分组。离线图全部节点间可达，229 个节点只有一条连接。10 组双机场共享关系、备用交接条件和新版机场键仍待评审。现有会话按角色拒绝连续 Center 交接，具体席位编号方案见 ARCH-203。正式主表为空，实机仍为 0/270，270 条待采集，证实不可用 0 条。MOD-02 至 MOD-05、MOD-19 未新增验收，44 个模块统计保持不变。

### ARCH-203 复核结论与未决项

[ARCH-202 基线 f67dd02](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f67dd02aa5b65b0db29c355cffe07a6c030d5b3d) 的 [.NET 测试 287/287 通过](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49723315969)。ARCH-203 另做 48 组事件检查与 26,184 次两段交接推演，均符合设计预期，未接入产品。复诵与转频独立设置，飞行员接管后停止后续写入。现有异步确认入口未接收原请求编号，需防止同目标重试误认旧回读。备用读写、用户手调检测、超时和在途写入边界仍待验证。

MOD-05、MOD-18、MOD-19 和 V19 不增加验收，模块总数和实机进度不变。方案 A、方案 B 与发布前检查继续有效。本次文档提交和修改文件见 [main 交接历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。新窗口读取最新交接后继续 ARCH-204，不得从测试图自动生成实机交接许可。

## 2026-12-16 · V2 接手核对

本轮仅恢复项目，不新增代码、不创建分支、不调整验收状态。核对基线：[main `f0868f0`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f0868f02093ede5a8838d1ab962afb48e664af05)。已核对 PROJECT_MASTER.md、REQUIREMENTS.md、ARCHITECTURE.md、DEVELOPMENT_STATUS.md、DECISIONS.md、API_REFERENCE.md、TESTING.md、CHANGELOG.md 和本交接文件。方案 A 继续决定数据来源，方案 B 允许阶段二离线设计先行，发布前实机验收不豁免。

- 44 个正式模块：☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个原追踪项和五项验收门槛不变。早期 Phase 1 Core 与五项离线机场工具的验收仍有效，不等于正式模块验收。
- 270 条机场候选记录全部登记；实机核验 0/270，270 条待采集，尚无条目被证实不可用。88 条旧城市关系仅作设计参考。正式原创频率表仍未填充。基线 [.NET CI 49724923219](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49724923219) 通过 287 项离线 Core 测试，不代替 Windows/MSFS 2024 实机验证。
- 架构保持 Windows Host、独立 SimConnect Bridge、确定性 ATC Core；豆包语音由可替换接口与全局音频调度承接，不能绕过 Core。ARCH-201/202/203 为设计待审。机场稳定键、共享城市节点、连续区调同角色交接、自动转频回读与飞行员手调仲裁仍未定稿或实测。
- 下一项：☐ ARCH-204，评估 229 个单连接节点的备用交接与人工处理路径，等用户安排。正式编码继续遵守指定口令；实机 AIRMAP/LIVE 项仍见上方发布前清单。

<a id="arch-204-review"></a>
## 2026-12-16 · ARCH-204 设计交接

🔄 [ARCH-204 备用交接与人工路径](ARCH_204_FALLBACK.md) 已提交评审。拓扑复核基于 `33a9f435`：229 个单连接节点关联 236 个机场、472 个机场方向；正式备用规则 0 条，失联默认不自动改派、不写电台。设计区分源席失效、单向断链、COM 不明和飞行员接管。无有效候选时保留最后确认状态、可用的文字与人工路径，不长期占用 Core 待交接。

仅更新设计、状态和交接文档，未实现或启用运行逻辑。阶段一实机核验仍为 0/270，MOD-19 仍为 ⚠️，正式产品 0/44。下一步评审规则字段、备用授权及人工提示；未取得既定正式编码授权前不改运行时。修改文件见 [main 提交历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

## 2026-12-16 · 航线全程指定区调

🔄 [ROUTE-COV-01 技术设计](ROUTE_COVERAGE_DESIGN.md) 细化现有 R02.07、R17.04。每条航线版本放行前逐段指定唯一责任席和原创频率；有缺项先补齐再重检，不猜测、不删分母。72,630 个异场有向机场对是草案拓扑规模，不是已分配航线。此提交仅文档，未写代码、未启用频率，阶段一实机仍 0/270。下一步在用户发送完整口令后实现航线版本、全程覆盖校验与回归。

## 2026-12-16 · 最新接手入口

本次逐份复核九份 V2 文档，代码与需求基线为 [`a9636b70`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a9636b7021b9fa64da2bf126f7c3a875399cd929)；该固定提交的 [GitHub Actions](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49728316255) 已通过，不代表实机验收。44 个正式模块：☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个原追踪项：☑️ 0、🔄 26、⚠️ 1、☐ 113。既有 Core 和离线工具验收单独保留。

- 架构仍为 Windows 桌面 Host、独立 SimConnect Bridge、确定性 ATC Core；统一语音调度与实机集成未作正式验收。方案 A 的机场数据来源不变，方案 B 只将实机检查后置到发布前。270 条机场候选已登记，MSFS 2024 实机核验 0/270；阶段一实机门槛未通过，阶段二设计可先行。
- ARCH-201 至 204 均为设计评审，随后新增 [航线全程覆盖设计](ROUTE_COVERAGE_DESIGN.md)。下一个拟执行项是 ROUTE-COV-01 的航线版本、逐段覆盖校验和回归；不再把 ARCH-204 写作未开始。稳定机场／航线键、同节点双机场、备用授权和 COM 实测未定稿。正式频率表尚未填充。
- 等用户安排，未得到「需求确认完成，开始开发」不开展正式编码。此次只改变 HANDOFF.md，未新增验收勾选。

## 2026-12-16 · ROUTE-COV-01 离线预检实现

🔄 已实现航线稳定键和逐段检查：同端点不同走向区分，按航线／覆盖版本／频率版本精确查找。单独报告缺段、冲突、错误方向或非原创来源；失败不返回任何区调分配。新增 Demo `route-key`、`route-check` 命令及合成回归。正式航线、全国原创频率及许可绑定仍未导入，未接入运行时放行或转频。阶段一实机 0/270、正式模块 0/44，均未新增勾选。下一步：审核版数据装载、明确实际航段来源和接入放行前预检；再做真实 MSFS 验收。修改文件及 CI 见 [main 提交记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。
  
## 2026-12-16 · ROUTE-COV-01 审核数据与模拟放行

🔄 已实现审核航线包的离线装载、首次模拟放行检查和改航保护。审核方提供独立可信的 SHA-256；数据文件自身不能宣布通过。数据不符、区调缺配或离场／进近交接不全时，不产生已激活航线。在飞航班的改航先校验当前有效标记、已核实航段和全程新计划；未通过不替换旧计划，不占用 ATC 的指令或复诵状态。过期标记不能覆盖较新的计划。

当前交付只面向离线 Core 和 Demo 测试命令，无正式审核航线包入库、无 Windows Host／SimConnect 接线、无真实 COM 读写。阶段一实机仍 0/270，正式模块不新增勾选。下一步先选一批模拟航线、审核原创区调归属和频率数据，再接入桌面放行、改航提示与实机回归。修改文件及 GitHub CI 见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

## 2026-12-16 · 首批离线模拟航线

🔄 [SIM-COV-01 首批航线](../data/simulation-pilot/README.md) 已编写并复核：北京大兴到济南遥墙两条不同走法，加独立返程一条；9 个区调航段、8 项原创模拟频率、10 条有向交接。候选机场只有 2 座参与，不是全国覆盖。数据包哈希由独立清单固定，CI 通过 Demo 检查精确区调顺序并拒绝倒放去程冒用返程。未修改正式频率主表、未载入 COM、未做 Windows／MSFS 2024 实机，阶段一仍 0/270，正式模块勾选不变。下一步把首批路线接入计划导入与桌面流程的只读预览，再按实机条件验证。修改文件及运行链接见 main 提交历史。

离线包的审核摘要针对精确字节；`.gitattributes` 将试点 JSON 固定为 LF，避免 Windows 检出改变内容摘要。GitHub 增加 Windows 离线数据／命令烟测；这不是 Windows 桌面产品或 MSFS 2024 的实际运行验收。

## 2026-12-16 · 首批飞行计划的区调预览

🔄 Demo 新增只读 `route-preview`：导入已解析的计划 JSON，用同一份独立审核记录中的航线包和原创频道表摘要验证后，显示离场、每个航段的区调与原创频率、进近。东线、西线、返程分别匹配；混合路线、倒放去程、版本或摘要不符不显示可用分配。不会激活航线、发许可或写 COM。SimBrief/原始 AIRAC 解析、桌面界面和 MSFS 2024 实机联调仍待做。正式模块不新增勾选；机场实机仍 0/270。下一步接入可解析的飞行计划来源，保留选择及同端点路线区分。修改文件及 CI 见 main 历史。

## 2026-12-16 · R02.07 批次航线覆盖核对

🔄 按 [ROUTE-COV-01 第 4 节](ROUTE_COVERAGE_DESIGN.md#4-分开计数不把图可达当完成) 增加已声明航线逐条核对和分类统计。能单列缺配、冲突、重复或无效项，不能通过删除待配航线来缩小同批次分母。大兴至济南的三条既有离线样本用于回归；没有新增正式航线、频率、输入格式或运行时功能。MOD-04 未打勾，实机仍为 0/270。后续依正式清单补齐并审核模拟交接路线，再验证实机。

## 2026-12-16 · R02.07 第二批模拟交接路线

🔄 [第二批样本](../data/simulation-pilot-02/README.md) 编排北京大兴至长沙黄花的两套模拟区调走法及独立返程，3 条路线、16 个区调航段、15 次不同的有向交接关系。沿用两批共有席位及频道，新席位仅用项目原创模拟频道；正式主表未改。只验证 ARCH-202 草案中的方向衔接和离线样本覆盖，不代表真实航迹、沿途行政城市清单、MSFS 机场已映射或实机管制可用。MOD-04 不打勾，机场实机验收仍 0/270。后续按清单继续审核交接路线与实机相容性，不增设清单外接口。

## 2026-12-16 · R02.07 同一区调下不同机场

🔄 [第三批离线样本](../data/simulation-pilot-03/README.md) 用北京大兴与北京首都的双向计划核对：两条路线共享北京区调，但保持各机场独立离场、进近和原创模拟频道。只换机场或任一末端席位不匹配审核路线；撤掉首都进近交接仅阻断该方向，不影响大兴进近。仅验证既有离线工具与合成数据，不改 Core、生产频率或实机验收门槛。MOD-04 未打勾，机场实机仍 0/270。

## 2026-12-16 · R02.07 首批正式待验登记

🔄 [正式待验批 B01](R02_07_ACCEPTANCE_BATCH_01.md) 固定 8 项测试请求、4 座候选机场。当前 0/8 请求形成已审核航线版本、0/8 实机通过，全部请求仍保留。三批离线样本只作回归；不替代 MSFS 2024 设施、实际计划与导航版本、逐段区调和原创频道审批。下一步按 AIRMAP-001 现有流程先核验大兴和济南设施，随后从首项请求形成可核对的真实模拟器计划证据。全国实机保持 0/270，不给 MOD-04 或 R02.07 打勾。


## 2026-12-16 · ARCH-204 评审细化交接

本轮从 main 基线 c2a4c381 继续，完成 ARCH-204 备用交接设计的第二轮细化。重新核对 ARCH_202_AIRPORTS.csv、ARCH_202_LINKS.csv 和正式频率主表，确认 270 个唯一机场键、260 个节点、570 条有向边、229 个单连接节点、236 条关联机场记录、472 个方向审查单元；正式频率主表仍为空，正式备用规则为 0 条。

- 已补充：明确故障证据与禁止触发类型；备用规则版本/审核/证据/机场或航段身份/故障域/能力字段；唯一直接备用候选的判定顺序；交接、电台、联系、控制权四轴状态；手动调频与飞行员接管的边界；审计字段；未来离线验收矩阵。
- 未做：未写 Core/Bridge 运行代码，未创建备用规则或频率，未接入实际 COM，未执行实机测试。
- 状态不变：44 个正式模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113；机场实机 0/270；R02.07-B01 已审核路线 0/8、实机通过 0/8。
- 本轮只完成 ARCH-204 的评审细化，ARCH-204 仍 🔄，不把设计稿当成最终批准或功能完成。

下一项：继续阶段二，明确权威 PrimaryPositionUnavailable / DirectedLinkUnavailable 事件来源、Bridge 的 COM 能力和在途命令收束契约，以及目标席回应与 handoffId 的关联方式。随后再完成 ARCH-204 最终评审；正式实现按项目授权流程执行。R02.07-B01 及 AIRMAP 实机任务继续等待 Windows + MSFS 2024 环境。


## 2026-12-16 · COM Bridge 能力审查交接

基于提交 80204c61 继续阶段二 API/架构核查。检查了 C++ Bridge、无线电协议、.NET 无线电模型/接口/协调器，并核对 Microsoft MSFS 2024 SDK。

关键发现：
- Bridge 目前只读 COM1/COM2 活动频率；COM1/2/3 发射选择可读。没有备用频率读回。
- 当前 TUNE 命令映射 COM_RADIO_SET_HZ / COM2_RADIO_SET_HZ，属于直接设置活动频率。不能接入 IRadioController.TuneStandbyAsync。
- 尚无备用写入、备用读回、交换事件、COM3 频率调谐、COM AVAILABLE / COM STATUS / COM SPACING MODE 能力检测。
- 当前守卫只接受 25 kHz 网格，并要求飞机离地；8.33 kHz 和地面阶段均不能据此宣称支持。
- accepted / submitted_wait_for_readback 只代表事件已提交；必须等同代次的新鲜频率观测。COM TRANSMIT 只代表发射选择，不代表目标席回应。
- 目标席回应尚无与 handoffId 关联的独立来源；没有可靠证据时联系状态必须未知。

本轮仅完成源码与官方 SDK 文档核对，无代码改动、无实机测试、无功能勾选变化。具体差距和未来测试计划见 ARCH_203_HANDOFF.md、ARCH_204_FALLBACK.md、API_REFERENCE.md、TESTING.md。

下一项：完成 RadioCapabilitySnapshot、操作回执/在途命令收束和 ControllerContactObservation 的接口设计；在架构审查完成前，不接线当前活动频率直写命令，不启用自动备用。B01 / AIRMAP / LIVE 实机仍等待 Windows + MSFS 2024 环境。


## 2026-12-16 · V2 异步交接上下文审查交接

确认现有 Core 并非没有 handoffId：AtcSession.PendingHandoffId 已存在，事件 CorrelationId 也记录该 ID。真正缺口是 RadioHandoffCoordinator 没有将原始 handoffId、positionId、planVersion、connectionGeneration 和 sequence 固定传递到每个异步操作；确认 API 仍主要使用 AtcStation 角色。RadioState / RadioOperationResult 也缺少能力快照、代次/序号和 Submitted/Unknown 等非终态。

已在 ARCH_203_HANDOFF.md 与 API_REFERENCE.md 增补 V2 设计草案：不可变 HandoffOperationContext、逐 COM RadioCapabilitySnapshot、操作回执生命周期、ControllerContactObservation、ControllerAvailabilityObservation 和未来离线验收场景。没有修改现有 Core API 或运行代码。

下一项：继续评审上述 V2 契约的字段和依赖，尤其是用户手调检测、操作收束、控制权 epoch 和位置身份来源；待阶段二架构确认后再安排代码实现。现有 M1-09 仍按其已验收范围保留。


## 2026-12-16 · 最新 CI 与接手状态

当前 main HEAD：b36dabfbd2e6cfc42f53bda29320b374a5c64dc8。

- [精确提交 CI 49787732979](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49787732979)：成功。
- Release 构建：0 警告、0 错误。
- Core 测试：334/334 通过。
- Windows simulation-pilot smoke：成功。
- 最近连续文档提交均在 main；没有创建分支。当前仍未修改运行代码，以上 CI 不计作 ARCH-203/204 功能验收。
- 44 个模块和 140 个追踪任务的完成数未改变；机场实机映射 0/270；R02.07-B01 精确路线 0/8、实机通过 0/8。

下一项：继续阶段二，完成 V2 RadioCapabilitySnapshot、HandoffOperationContext、命令提交/读回/未知状态和 ControllerContactObservation 的最终 API 评审；ARCH-204 的主席失效证据与备用规则审批流程仍未关闭。随后才安排对应实现任务。Windows/MSFS 2024 实机项目继续等待实际环境。


## 2026-12-16 · 最终接手快照

最后核验的 main 基线为 25ba1691e846d03d7aed120d3f1487fec94da6c5；精确 CI [49788069955](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49788069955) 成功（Release 0 警告/0 错误、334 Core tests passed、Windows simulation-pilot smoke passed）。SDK portable tests 与 Windows/Ubuntu scanner recovery 的最近一次完整通过记录为 [49787187291](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49787187291)。

当前接手重点：
1. ARCH-203：完成 RadioCapabilitySnapshot、HandoffOperationContext、命令提交/读回/Unknown 状态和 ControllerContactObservation 的最终 API 评审。
2. ARCH-204：确定权威主席失效证据来源、备用规则审核/撤销流程与故障域约束。
3. 实机任务：AIRMAP 全国设施 0/270；R02.07-B01 精确路线 0/8、实机 0/8，等待 Windows + MSFS 2024。

本轮没有代码变更、没有功能验收勾选。44 个模块：☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个追踪项：☑️ 0、🔄 26、⚠️ 1、☐ 113。此快照是本次文档更新前的最后核验基线；下一窗口仍须先读取 main 最新 HANDOFF 和 DEVELOPMENT_STATUS，再继续，不得使用旧提交号覆盖新 HEAD。

<a id="v2-regression-current"></a>
## 2026-12-16 · ARCH-203/204 最新 V2 回归记录

🔄 [a2d6e00](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a2d6e004fd9db344152555b6e970e5c1f2bb7192) 修复 [f809e77 构建失败](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49792486280)。测试不再引用不存在的 CanCommit。确认 Unknown 回执可关联、已终止但不能认定已生效。新增同目标重试的旧交接号和旧操作号隔离，以及计划与频率版本不匹配的失效证据拒绝测试。

[精确提交 CI 49798591908](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49798591908) 通过。Release 构建 0 警告、0 错误，Core 367/367 通过，Windows simulation-pilot 离线冒烟测试通过。当前 main 已含 V2 模型、适配器接口和校验器。本轮仅修复与增加测试并同步文档，未改运行逻辑。[接口核对及备用规则审批建议](API_REFERENCE.md#v2-review-current) 仍待评审。

下一项沿 ARCH-203/204 验证飞行员接管后旧 ControlEpoch 的迟到回执不能改变会话、Unknown 操作不能重复交换，核对 Host 最新恢复事件对失效证据的撤销。当前单次校验无法替代会话状态核对。未启用备用规则或真实 COM 写入。实机映射 0/270，R02.07-B01 精确路线 0/8、实机 0/8。44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。最新文档提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="handoff-sequence-current"></a>
## 2026-12-16 · ARCH-203/204 事件顺序复核

🔄 [e80c689](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e80c689bcd7f5e4d22d829b67e659710de72ff79) 的 [CI 49800105016](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49800105016) 通过。Release 零警告、零错误，Core 372/372，Windows simulation-pilot 离线检查通过。新增 5 项[时序检查](TESTING.md#handoff-sequence-tests)，覆盖接管、重复回执、未决交换及席位与连接恢复。测试专用模型使用现有 V2 校验器。未改正式运行代码，未执行实际转频，未启用备用规则。

下一项仍属 ARCH-203/204。验证旧请求的交换结果未知时，新交接不能绕过同一 COM 的在途操作限制。区分命令已结束与设备实际已收束，再核对重连与接管的迟到结果。真实 Host 证据、会话接入和实机回归待验。实机映射 0/270，R02.07-B01 精确路线和实机验证均为 0/8。44 模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。最新提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="v2-recovery-ledger"></a>
## 2026-12-16 · V2 新窗口核对结果与待安排任务

**当前停在项目交接。** 已按原仓库 main 的 [6ea8460](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6ea8460990836ee030116072feaa13c77a627f10) 核对九份文档。该提交更新 CHANGELOG、DEVELOPMENT_STATUS、HANDOFF 和 TESTING 四份文档。[CI 49800435520](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49800435520) 两次构建均为 0 警告、0 错误，Core 372 项通过，0 失败、0 跳过，Windows 离线模拟航线检查通过。此次只更新 `docs/HANDOFF.md`，提交见[文件历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。未写产品代码、未做实机测试、未改变验收状态。

### 清单核对

[逐项清单](#44-个模块与逐项状态)的编号继续沿用。[需求](REQUIREMENTS.md)中 17 节的 126 个产品复选框均未勾选，逐一匹配 126 个 R 编号，另有 14 个 V 编号，无重复或遗漏。

| 范围 | ☑️ 已验收 | 🔄 进行中 | ⚠️ 待处理 | ☐ 未开始 |
|---|---:|---:|---:|---:|
| 完整产品模块 | 0 | 6 | 1 | 37 |
| 产品追踪项 | 0 | 26 | 1 | 113 |

- 🔄 MOD-01、02、03、05、18、44。工程 Phase 0、[Phase 1 独立 Core](PHASE_1_ACCEPTANCE_REPORT.md)、机场身份目录、QA-001 与五项 AIRMAP 离线子任务按原范围保留验收。
- ⚠️ MOD-19 / R03.04。现有 Bridge 不能完整执行备用频率写入、读回、交换及活动频率确认。V2 接口、模型、校验器与离线测试已存在，尚未接入真实会话及电台。
- ☐ MOD-04、06 至 17、20 至 43。MOD-04 / R02.07 已有三批离线样本和预检工具，正式区调配置仍未开始。正式频率表的大区、城市、机场、交接路线均为空。
- [机场目录](../data/airport-catalog.json)与[实机账本](../data/msfs-airport-mapping.json)的 270 个唯一编号一致。全部待采集，证实不可用 0，实机核验 0/270。[B01](R02_07_ACCEPTANCE_BATCH_01.md) 仍保留 8 个请求，已审核精确航线 0/8，实机通过 0/8。[实机清单](PHASE_GATES.md#deferred-live-checks)中 AIRMAP-001 至 003、LIVE-01 至 05 等待实测，AIRMAP-004 待实测后汇总。

### 技术边界与下一项

沿用方案 A 的 MSFS 机场和地景来源，独立编制所有管制数据与原创频率。方案 B 允许 V2 阶段二设计与离线核验先行，发布前仍须完成实机验收。Windows Host 统一编排，独立 SimConnect Bridge 对接模拟器，.NET 8 Core 决定许可，豆包语音经适配器接入全局调度。保留飞行员优先、缺失数据降级及本地基础管制。发行仍限家庭与网吧共用的 `Chinese-AI-ATC-Pro-Setup.exe`。

1. 等用户安排后续工作。当前启动指令仅用于恢复。进入正式开发须用户明确发送「需求确认完成，开始开发」。
2. 建议接续 [ARCH-203/204](#handoff-sequence-current)。同一 COM 的旧交换结果未知时，核查新交接能否绕过在途操作限制。分别验证命令结束、设备状态确认以及重连或飞行员接管后的迟到回执。保留[已有五项离线检查](TESTING.md#handoff-sequence-tests)，避免重复开发。
3. [待评审](API_REFERENCE.md#v2-review-current)事项包括 Host 权威失效与恢复事件来源、备用规则签发和撤销、并席与正式频率分配。计划与 AIRAC 冲突处理、机模和多人可见范围、豆包授权与音频中断恢复、桌面 UI、更新流程、国内云额度及短信成本仍待核定。
4. 实机先按 AIRMAP-001 获取完整设施证据，优先核对大兴和济南。下个窗口先读取 main 最新交接记录及开发状态，再核对提交与 CI。

<a id="radio-write-handoff"></a>
## 2026-12-16 · V2 阶段三启动与 ARCH-203-W01 离线验收

用户已明确发送「需求确认完成，开始开发」。当前为 V2 阶段三，按依赖逐项开发。保留方案 A 的 MSFS 机场来源、方案 B 的实测安排及原五项验收规则。换窗口先阅读 main 本节、[开发状态](DEVELOPMENT_STATUS.md)和[完整清单](#44-个模块与逐项状态)，按最新提交复核。

☑️ ARCH-203-W01　[同一 COM 跨请求写入隔离](API_REFERENCE.md#radio-write-v2)通过[离线验收](TESTING.md#radio-write-regression)。只验收使用模拟适配器的 .NET 8 Core 组件。[977fd92](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/977fd92f96ae43dba762e364cb8007ce415e1663) 的 [CI 49805066311](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49805066311) 通过。Ubuntu Release 两次构建均为 0 警告、0 错误，Core 386/386 通过。Windows 离线航线检查及 [14 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49805066311/job/153446900973) 通过。两平台均无失败或跳过。Windows 重跑的是上述 386 项中的 14 项。

- [cd7736f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cd7736f044e23249b6943388961df0f30702e05a) 增加 Core 协调器和测试。[462676e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/462676e85a7fff262a72f817fab5a383edccbcd3) 补齐取消处理、回归及契约。[977fd92](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/977fd92f96ae43dba762e364cb8007ce415e1663) 更新 Windows CI 和测试矩阵。验收文档提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。
- [技术边界](ARCH_203_HANDOFF.md)为每个 Bridge 共享一个协调器。未确认的调谐或交换阻断同一 COM 的新写入。只有旧操作已无法再改变设备且取得更晚的主备实读，才可解除占用。撤权或结果未知时不得追认，不得据此换席。W01 验收时尚未接入会话。下文 W02 已接入离线 AtcSession，实际设备仍待验证。
- ⚠️ MOD-19 / R03.04 仍缺实际 Bridge 主备读写和交换验证。未写入模拟器，未改变正式频率或启用备用规则。44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 已审核精确路线 0/8、实机 0/8。

☑️ ARCH-203-W02 离线会话接入。仅验收受控适配器下的 Core 路径。[17310d6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17310d65f8d3ad208c10e9a3f864bb4c5269be60) 增加 RadioHandoffSessionV2、协调器按请求撤权和 6 项回归。[CI 49806963869](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49806963869) 通过。Ubuntu Release 0 警告、0 错误，Core 392/392。Windows 离线航线检查及同一测试集中的 [20 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49806963869/job/153453513120) 通过，均无失败或跳过。

[离线会话契约](API_REFERENCE.md#offline-session-v2)及[回归范围](TESTING.md#offline-session-tests)已更新。这里的通知只交给本地待取接口，未接入音频播放。未改变 M1-09。44 个模块与 140 个产品追踪项统计不变，MOD-19 仍为 ⚠️。最新文档见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

🔄 ARCH-203/204 下一项核对连续区调的同角色不同席位交接。现有 AtcSession 仍按飞行阶段预期角色限制目标，须先确保具体有向边、覆盖和目标席位身份有效，保留未授权路径拒绝测试。Host 事件、实际手调检测、目标席回应、备用规则审批与 LIVE-01/02 仍待验。

保留[其他未决事项](#v2-recovery-ledger)。实机按 AIRMAP-001 先核对大兴及济南。唯一发行文件仍为 `Chinese-AI-ATC-Pro-Setup.exe`，尚未达到发布条件。

<a id="handoff-after-w02"></a>
## 2026-12-16 · W02 后的新窗口交接

**V2 阶段三已获授权。本次仅恢复项目并核对进度，等待用户安排下一项任务。** 换窗口先读 main 最新交接末节，再查[开发状态](DEVELOPMENT_STATUS.md)与[提交历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。本轮只更新 `docs/HANDOFF.md`，没有代码或验收变动。

已核对 [e71daaa](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e71daaadbde41c7e9258b06af36ceb20468becc8) 的九份指定文档。该提交在 [17310d6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17310d65f8d3ad208c10e9a3f864bb4c5269be60) 后补充 W02 验收记录。[CI 49807438921](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49807438921) 两次 Release 构建 0 警告、0 错误，Ubuntu Core 392/392，Windows 离线航线检查通过，并重跑其中 20 项电台测试，均无失败或跳过。

- ☑️ ARCH-203-W01、W02 均限离线验收。Windows Host 负责授权与事件，独立 SimConnect Bridge 负责设备接口，.NET 8 Core 校验管制许可。[RadioHandoffSessionV2](API_REFERENCE.md#offline-session-v2) 已封装 AtcSession，使用共享写入协调器。换席通知仅供本地取用，尚无实际语音播放或目标席回应确认。
- [逐项清单](#44-个模块与逐项状态)与[需求](REQUIREMENTS.md)一致。126 个 R 编号与 14 个 V 编号无重复、无缺项。44 个完整模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。⚠️ MOD-19 / R03.04 保留实机主备频率读写、交换和手调检测待验状态。
- 机场目录与账本的 270 个编号一致，全部待采集，实机 0/270，证实不可用 0。正式频率表四类集合均为空。[B01](R02_07_ACCEPTANCE_BATCH_01.md) 已审核精确路线 0/8、实机 0/8。沿用方案 A 和 B，实机先按 AIRMAP-001 核对大兴及济南，发布前完成[实机清单](PHASE_GATES.md#deferred-live-checks)。
- ☐ ARCH-203-W03 为本次给上一节既定下一项补记的工程编号，归属 ARCH-203/204。核对连续区调中两个不同席位同为 Center 时的交接。验证源席、目标席、当前航段覆盖和有向交接权限，保留拒绝未授权路径的回归。尚未实施，不增加产品清单分母。
- 待评审事项包括 Host 失效与恢复证据、备用规则审批撤销、并席和原创频率分配，以及[计划与 AIRAC、机模、音频、UI 和国内云服务细节](#v2-recovery-ledger)。保留全部已确认需求和统一安装程序要求。

<a id="handoff-after-w03"></a>
## 2026-12-16 · ARCH-203-W03 连续区调离线验收

V2 阶段三。保留原仓库 main、方案 A 和 B、五项验收要求与唯一安装程序。换窗口先读本节和[开发状态](DEVELOPMENT_STATUS.md)，再核对 [main 最新提交](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

☑️ ARCH-203-W03　[连续区调交接](ARCH_203_HANDOFF.md#center-session-w03)完成离线验收。巡航和下降时，同为 Center 的不同席位可按生效航线逐段交接。错误方向、缺失覆盖、身份不匹配、越席、撤权及旧激活标识均不能推进交接。已核对重复席位下的改航起点与进度。

[60d12ec](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/60d12ecc32c114a9f6e7472f2fd755f6670afadc) 加入连续换席和测试。[acafb99](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/acafb99215cc8759ec3c24281d47782bb4b78493) 增加改航发布保护。[CI 49810572058](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49810572058) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 400/400。Windows 离线航线检查通过，另重跑其中的 [28 项电台测试](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49810572058/job/153466211271)。两平台均无失败或跳过。

[接口](API_REFERENCE.md#center-boundary-v2)由可信 Host 提供已核实的边界和频道，W01 管理设备写入，W02 管理会话，W03 复核生效计划与相邻区调。此次采用模拟适配器，未连接真实 MSFS。

[功能清单](#44-个模块与逐项状态)保留原编号。MOD-04 的正式配置仍为 ☐，MOD-05 仍为 🔄，MOD-19 / R03.04 仍为 ⚠️。44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 精确路线和实机均为 0/8。未改正式频率表。

☐ ARCH-203-W04 建议下一步核对目标席回应。在已确认换席后按会话、交接编号、目标席、COM、来源、代次和时序关联可信回应，拒绝迟到、重复或错席消息。当前换席通知只交给本地待取接口。Host 事件来源、实际手调与主备读写、音频、备用规则审批及 LIVE-01/02 仍待验。实机仍从 AIRMAP-001 核对大兴和济南开始。

<a id="handoff-after-w04"></a>
## 2026-12-16 · ARCH-203-W04 目标席回应离线验收

V2 阶段三继续。原仓库只使用 main。新窗口先核对本节、[开发状态](DEVELOPMENT_STATUS.md)和[最新提交](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。保留方案 A 和 B、五项验收规则及唯一安装程序。

☑️ ARCH-203-W04　[目标席回应核验](API_REFERENCE.md#controller-contact-v2)已通过[13 项新增离线回归](TESTING.md#controller-contact-tests)。主备频率读回、逻辑换席和通信确认分别记录。只有换席后收到与本次交接及可信来源一致的新回应，联系状态才为 Confirmed。超时和来源撤销均不能触发备用或重复写入。

[cb9a089](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cb9a089579b99ba182b07b9a094e70da8b504bc7) 的 [CI 49813696487](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49813696487) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 413/413。Windows 离线航线检查通过，并重跑其中的 [41 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49813696487/job/153477251678)。两平台均无失败、无跳过。

[会话说明](ARCH_203_HANDOFF.md#contact-session-w04)沿用 W01 设备隔离、W02 会话与 W03 连续区调路径，W04 使用合成消息和测试适配器。未连接真实 Host、模拟器和音频系统。换席通知本身不确认目标席已回应。[逐项清单](#44-个模块与逐项状态)保持原编号。MOD-05、MOD-18 仍为 🔄，MOD-19 / R03.04 仍为 ⚠️。44 个完整模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 精确路线和实机各 0/8。正式频率和备用规则均未改动。

☐ ARCH-204-W01 建议将已有的席位及有向连接健康事件校验接入离线会话。按授权来源、代次、三个计划版本、对象和方向选择最新事件，防止旧故障在恢复后重新生效。只判断证据是否有效，不启用备用规则。沉默、音频失败或通信未确认均不得视为主目标失效。

真实 Host 信任来源、手调检测、主备读写、机模和音频仍待 LIVE-01/02/04 核验。机场实测从 AIRMAP-001 大兴、济南开始。

<a id="handoff-after-204-w01"></a>
## 2026-12-16 · ARCH-204-W01 席位与有向连接健康事件离线验收

V2 阶段三继续。原仓库只使用 main。换窗口先核对本节、[开发状态](DEVELOPMENT_STATUS.md)及[最新提交](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。保留方案 A、方案 B、原五项验收要求和统一安装程序。

☑️ ARCH-204-W01　[待交接目标席与有向连接状态核验](API_REFERENCE.md#availability-session-v2)已通过[15 项新增离线测试](TESTING.md#availability-tests)。按授权来源、代次、计划版本、覆盖版本、频率版本、对象与方向隔离事件，分别保留最高序号。恢复、未知、冲突、过期及摘要不符均不会重新采用旧故障。

[ee24b52](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ee24b52c4045e9e35963f306844666bccb2fc952) 的 [CI 49815599433](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49815599433) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 428/428。Windows 离线航线检查通过，并重跑其中的 [56 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49815599433/job/153483915971)。两平台均无失败或跳过。

[技术范围](ARCH_204_FALLBACK.md#availability-w01)限于使用合成事件的待交接会话。Host 授权及证据原文绑定仍需真实接入。健康事件、联系确认和设备状态分开处理。未启用备用、未自动写入或换席，未连接 MSFS。[逐项清单](#44-个模块与逐项状态)保留原编号。MOD-05 仍为 🔄，MOD-19 / R03.04 仍为 ⚠️。44 个完整模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 已审核精确路线与实机各 0/8。无已批准的备用规则，正式频率表未改动。

☐ ARCH-204-W02 建议按[备用交接评审稿](ARCH_204_FALLBACK.md)实现只读的备用候选资格核验。用合成规则检查审批、撤销、版本、有效期、方向、唯一直连和故障域隔离。核对 472 个无已批准备用的机场方向，确保零自动写入、零换席。不得将离线样本发布为运行许可。

实机按 AIRMAP-001 先核对大兴及济南。真实主备读写、手调、机模与音频继续由 LIVE-01/02/04 跟踪。


<a id="handoff-after-204-w02"></a>
## 2026-12-16 · ARCH-204-W02 备用候选资格离线实现

V2 阶段三，继续只使用原仓库 `main`。本次执行有用户明确授权。最新代码提交：[ff3ae87](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ff3ae8776150c9e8c2321820bd42b0516cd58ea4)。

☑️ ARCH-204-W02 只读备用候选资格核验已通过离线验收。代码提交：[ff3ae87](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ff3ae8776150c9e8c2321820bd42b0516cd58ea4)；文档与 Windows 测试筛选器提交：[6fcdb80](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6fcdb805ad91c6c8ac8b40140df6cfb3f9f30a2b)。精确 CI [49826565406](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49826565406) 通过：Ubuntu Release 0 警告、0 错误，Core 460/460；Windows Release 0 警告、0 错误，电台与 W02 组合回归 88/88。

实现文件：
- `src/ChineseAiAtc.Core/Models/FallbackHandoffV2Models.cs`
- `src/ChineseAiAtc.Core/Services/FallbackCandidateQualificationV2.cs`
- `tests/ChineseAiAtc.Core.Tests/FallbackCandidateQualificationV2Tests.cs`
- `tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj`

已更新：API_REFERENCE、TESTING、ARCH_204_FALLBACK、DEVELOPMENT_STATUS、CHANGELOG、DECISIONS、HANDOFF 和 Windows CI 工作流。资格核验只返回唯一候选供进一步审核；结果始终禁止创建新交接、写 COM 或改变活动席位。零候选、多候选、无审核、撤销、过期、版本/身份不符、反向/多跳、目标禁用、故障域重叠、接管、旧命令未收束或能力未知均拒绝。

### 472 方向审查
测试从 ARCH-202 CSV 重算：270 条机场记录、570 条有向边、260 个节点、229 个单连接节点、236 条相关机场记录。236 × 2 = 472 个方向全部使用空规则集，全部 ManualOnly、无候选、无新交接请求、无电台写入、无活动席变更。这是离线草案拓扑核验，不是实机机场映射或运行网络验收。

### 尚未完成的边界
- 正式 Approved 备用规则仍为 0，正式频率主表未改动。
- 规则审核摘要只做格式检查；签名、审核方认证、撤销服务真实性和发布流程仍待设计。
- 真实 Host 权威失效事件、Bridge 主备读写/手调/命令收束、目标席回应来源仍待接入。
- 未连接 MSFS 2024，未做真实 COM 或机模兼容测试。
- MOD-19 / R03.04 仍为 ⚠️；44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 精确路线及实机均 0/8。

### 下一步
1. ☑️ ARCH-204-W02 离线候选资格子任务已通过；不改变 44 个产品模块及 140 个追踪项的完成统计。
2. 下一项先评审真实规则审核/撤销权威来源、签名摘要校验和发布链；确认可信来源前不创建正式备用规则，不启用自动备用。
3. 随后再设计 Host 将当前权威故障证据、规则审批快照和撤销事件接入会话的边界。
4. 真实运行验证仍按 LIVE-01/02/04 和 AIRMAP-001 进行。


<a id="handoff-after-204-official-verification"></a>
## 2026-12-17 · ARCH-204 官方签名与撤销验证范围校正

用户已明确同意移除本地管理员二次确认及其独立任务记录。V2 阶段三继续，只使用原仓库 `main`。本次范围仅限 ARCH-204，不修改原始 44 个模块、140 个追踪项、五项验收标准或开发阶段规则。

### 当前保留的实现

- `src/ChineseAiAtc.Core/Models/FallbackRuleVerificationV3Models.cs`
- `src/ChineseAiAtc.Core/Services/FallbackRuleOfficialVerificationGateV3.cs`
- `tests/ChineseAiAtc.Core.Tests/FallbackRuleOfficialVerificationGateV3Tests.cs`

保留规则规范化 SHA-256 摘要、官方 ECDSA P-256 / SHA-256 / IEEE P1363 签名、可信公钥/authority/密钥有效期与撤销校验、审批序号防回退、官方签名撤销快照、24 小时有效期、精确规则撤销项和只读候选资格边界。

### 已移除的额外设计

- 本地管理员二次确认记录及其管理员主体/设备 ID/OS 保护证明。
- 本地管理员身份与设备绑定证明验证接口。
- 本地停用审批门及其专属失败状态和测试。
- 之前新增的独立子任务编号、独立完成记录和独立验收身份。

本次范围校正不重写历史提交；原始提交历史保留。官方签名与撤销验证作为 ARCH-204 原有审核/撤销/发布设计的一部分，不新建产品模块或追踪项。

### 当前技术边界

- 通过官方验证门只返回 `EligibleForCandidateQualification`，仍禁止激活运行时、创建交接、写 COM 或改变活动席位。
- 仓库不含官方私钥或生产公钥；当前传入的信任库对象本身不是信任根。
- 生产根信任引导、官方签名工具/发布服务、撤销快照发布服务、最高已见审批/撤销序号持久化及真实 Host 集成尚未实现。
- 正式 Approved 备用规则仍为 0，频率主表未改变；没有连接 MSFS 2024 或执行真实 COM 操作。
- 精确提交 [7cc1b6e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7cc1b6e6b907952fb38aa5b304df3b729ab59087) 的 [GitHub Actions 49843320208](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49843320208) 已通过：Ubuntu Release 构建 0 警告、0 错误，Core 476/476；Windows Release 构建 0 警告、0 错误，定向电台/备用资格/官方签名与撤销回归 104/104；Windows simulation-pilot 构建及离线路线验证通过。两平台均 0 失败、0 跳过。
- 此前 CI 49831046613 测试的是包含本地审批机制的旧版本，不能作为本次范围校正的验收证据。

### 项目状态

44 个模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个追踪项仍为 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机核验仍为 0/270，正式备用规则仍为 0。ARCH-204 继续作为既有架构评审范围，不再另设独立子任务。

### 下一步

本次清理和精确提交 CI 验证完成后，等待用户安排下一项原始清单任务；不得自行创建其他清单外独立任务。


<a id="checklist-audit-current"></a>
## 2026-12-17 · V2 开发清单复核与电脑验收安排

V2 阶段三授权有效。换窗口先读原仓库 [main 最新记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)、本节、[开发状态](DEVELOPMENT_STATUS.md)和[逐项清单](#44-个模块与逐项状态)。本轮核查基线为 [eb5e3e1](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/eb5e3e1cffe1e2a5f90bbfdf5c523a1c06f9abb4)，九份指定文档均在库。本次只更新 `docs/HANDOFF.md`，提交见[本文件历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。未新增功能、编号或勾选，未执行实机测试。

### 清单与范围

[原需求](REQUIREMENTS.md)的 126 个 R 项全部有对应编号，加上 14 个 V 项共 140 项，无缺号或重复。保留 44 模块、12 项核心原则和唯一安装程序 `Chinese-AI-ATC-Pro-Setup.exe`。完整功能须同时具备代码、功能测试、兼容性测试、技术文档和 main 提交证据才能勾选。

| 层级 | ☑️ 完成 | 🔄 开发中 | ⚠️ 待处理 | ☐ 未开始 |
|---|---:|---:|---:|---:|
| 44 个产品模块 | 0 | 6 | 1 | 37 |
| 140 个产品追踪项 | 0 | 26 | 1 | 113 |

- 🔄 MOD-01 中文管制、02 机场库、03 原创机场频率、05 七席位、18 三种复诵、44 交接管理。
- ⚠️ MOD-19 / R03.04。[Bridge](../sdk/README.md) 仅有活动频率观测及受限的空中 COM1/2 活动频率直写，尚缺完整主备读写、交换回读和驾驶舱手调验证。
- ☐ MOD-04、06–17、20–43。MOD-04 / R02.07 的三批离线样本和预检工具用于回归。[正式频率表](../data/frequency-plan.json)的大区、城市、机场和交接路线均为空。
- 已有工程成果包括 Phase 0、M1-01 至 03、04A、05 至 09、QA-001、AIRMAP-001-O1/O2、003-O1/O2、004-O1、ARCH-203-W01 至 W04 和 ARCH-204-W01/W02。覆盖文本管制与复诵、机场工具、电台写入隔离、会话及连续区调交接、目标席回应、健康事件和只读备用候选资格。W02 按验收正文及 [CI 49826565406](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49826565406) 已通过离线验收，开发状态中的旧标题仍写待核验。不得重复开发或计作完整产品验收。
- 核对源码、测试和历史勾选后，未发现仍在运行路径中独立于原清单的新增产品功能。控制台和手机离线演示已有 [Phase 0 记录](ROADMAP.md)，不作发行版本。M1-04B1/B2 城市关联研究已归档，不计实机覆盖。曾超出的本地管理员二次确认、设备绑定和本地停用审批已随 [7cc1b6e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7cc1b6e6b907952fb38aa5b304df3b729ab59087) 移除，本轮未见相应实现或测试残留。保留的[官方签名与撤销校验](#handoff-after-204-official-verification)归 ARCH-204，只允许进入候选核验。正式备用规则 0，不能据此发起交接、写电台或换席。
- 基线 [CI 49843894605](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49843894605) 日志显示 Ubuntu Core 476/476、Windows 定向 104/104 通过。两组有重叠，均为离线测试。

### 技术边界和待确认事项

沿用 [Windows Host、独立 x64 SimConnect Bridge、.NET 8 确定性 Core](ARCHITECTURE.md)。计划由豆包 STT/TTS 适配器接入统一语音调度，保留飞行员最高控制权、缺数降级和断云本地管制要求。方案 A 使用 MSFS 设施与地景，管制频率由项目原创。方案 B 允许实测后置，发布前仍须完成。

待定事项包括机场及航线稳定标识、并席与终端/区调拓扑、原创频率分配、飞行计划与 AIRAC 冲突处理、机型及多人可见范围、豆包音色与抢播恢复、界面与更新流程、国内云和短信方案。官方信任根、签名与撤销发布、序号持久化和真实 Host 接入尚未完成。上述事项均不自动转为新增开发任务。

### 需要电脑验证的原清单任务

按[发布前实机清单](PHASE_GATES.md#deferred-live-checks)留存环境、提交、步骤、预期、实测及证据。优先采集机场数据，其他场景待对应功能具备后联调。

| 原编号 | 验证内容 |
|---|---|
| ⚠️ AIRMAP-001/002/003 | Windows x64、MSVC、官方 SimConnect SDK 和运行中的 MSFS 2024。先核对大兴、济南，再逐项核对全国设施、默认与第三方地景、跑滑道、机坪、机位和廊桥。目录与账本 270 个唯一编号一致，实测 0/270，确认不可用 0。 |
| ☐ AIRMAP-004 | 实测后汇总缺项、冲突、覆盖和证据，完成阶段验收。 |
| ☐ R02.07 | [B01](R02_07_ACCEPTANCE_BATCH_01.md) 精确路线审核 0/8、实飞 0/8。取得正式航路和频率证据后逐条验证全程交接。 |
| ⚠️ LIVE-01 | 连接、重连、遥测、主备读写与交换、驾驶舱手调、三种复诵与两种转频的六种组合及失败降级。 |
| ⚠️ LIVE-02 | 默认、付费及兼容修改版机模，飞行员接管、导航周期差异、飞行计划和自动驾驶。 |
| ⚠️ LIVE-03 | 雷达、可枚举交通和多人飞机、地图与滑行提示、实时气象和 ATIS。 |
| ⚠️ LIVE-04 | 麦克风及音频输出、角色播报与打断、检查单、记录回放和着陆分析。 |
| ⚠️ LIVE-05 | 家庭及网吧环境下的自动检测、安装更新、配置保存、安全退出、卸载和断云本地管制。 |

**下一步** 等待用户指定原清单编号。未安排新开发任务。实测首项仍为 AIRMAP-001，未满足发布条件。


<a id="r0304-standby-readback"></a>
## 2026-12-17 · MOD-19 / R03.04 · COM1/2 备用频率只读遥测

本轮按[原清单](#44-个模块与逐项状态)优先处理已有阻塞项。V2 阶段三已获授权，阶段二待审事项沿用[上次复核](#checklist-audit-current)。只在原仓库 main 开发。⚠️ MOD-19 / R03.04 保持待处理。44 个模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37，140 个追踪项仍为 ☑️ 0、🔄 26、⚠️ 1、☐ 113。未新增任务，未变更正式频率或启用备用调谐、交换及自动换席。

[代码 5c2c9ac](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5c2c9ac9617e6151cee43a122edb545fc083694d) 在 [Bridge](../sdk/bridge.cpp) 中单独订阅 COM1 和 COM2 备用频率，增加可空的 `com1StandbyKhz`、`com2StandbyKhz`。单路缺值、格式异常、过期或无法准确转换为整数 kHz 时输出 null。保留原有活动频率、发射选择和 TUNE 限制。独立读数不能证明主备同步、手调或交换成功。

代码提交的 [SDK 离线测试](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49873992865) 和 [.NET 回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49873992951) 通过，Ubuntu Core 476/476，Windows 定向 104/104。[1b92617](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/1b9261736e30520ea758f2ba2149ec5696d782dd) 仅更新 `.github/workflows/sdk-portable-tests.yml`，新增的 [Windows MSVC x64 电台协议测试步骤](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49874268654/job/153692487983) 已通过。尚未用官方 SDK 编译完整 Bridge 或接入 MSFS 2024。

- Windows Host、独立 SimConnect Bridge 和 .NET 8 Core 分工不变。当前只改 Bridge 读取及其离线测试，未接入 IRadioController。见[能力表](ARCH_203_HANDOFF.md)、[测试步骤](TESTING.md)和[开发状态](DEVELOPMENT_STATUS.md#r0304-standby-readback)。
- 下一步仍按 R03.04 核对机模可用性与主备读数的有效性，再接入 Host。按 [LIVE-01/02](PHASE_GATES.md#deferred-live-checks) 用官方 SDK、Windows x64 和 MSFS 2024 对照驾驶舱，逐路手调备用频率、手动交换并检查缺一路、切换机型与重连。保留每种机模的版本、读数和证据。未经验证不得接通写入或换席。
- 机场实测仍从 AIRMAP-001 的大兴、济南开始，实测 0/270。B01 正式路线审核 0/8，实飞 0/8。正式备用规则 0，未满足发布条件。
- 本次交接只更新 `docs/HANDOFF.md`、`docs/DEVELOPMENT_STATUS.md` 和 `docs/CHANGELOG.md`，最新提交见[原仓库 main 记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="arch201-current"></a>
## 2026-12-17 · V2 阶段二 · ARCH-201 机场标识复核

**当前顺序**　当前按用户要求先完成 V2 阶段二技术架构，暂停阶段三正式开发。保留已有实现和历史验收记录，阶段二完成并经用户确认后再恢复编码。本节取代上节继续开发 R03.04 的安排。换窗口先看本节、[阶段规则](PHASE_GATES.md)、[开发状态](DEVELOPMENT_STATUS.md#arch201-current)及[原清单](#44-个模块与逐项状态)。原仓库仅用 main。

- 🔄 [ARCH-201 复核](ARCHITECTURE.md#arch201-review)。本轮完成文档与只读数据比对，未定稿。目录、账本、节点草案各 270 个唯一机场键，集合一致。北京首都和大兴共用一个节点，必须按机场分别识别。重排后按行号重发 ID 有误绑风险。
- **待确认**　建议冻结 v1 目录编号，换版逐项核对身份。新版频率计划保留原机场与席位 ID，单列目录键。账本、安装环境与设施证据重新核对后才允许建立运行绑定。v1 主表、架构接口及正式数据均未改变。
- **保留边界**　Windows Host、独立 SimConnect Bridge、.NET 8 Core 和统一音频调度架构不变。方案 A 沿用 MSFS 设施及地景和项目原创频率，方案 B 仅保留发布前实测安排。机场实测 0/270，B01 精确路线审核与实飞各 0/8，正式备用规则 0。电脑实测先按 AIRMAP-001 采集大兴、济南，LIVE-01/02 电台及机模兼容仍待验。
- **进度**　44 个模块保持 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个追踪项保持 ☑️ 0、🔄 26、⚠️ 1、☐ 113。⚠️ MOD-19 / R03.04 不变。已有代码保留，未新增任务或勾选。
- **下一项**　按 ARCH-202 复核[全国节点与席位草案](ARCH_202_NETWORK.md)，先检查同节点双机场、并席时具体席位的归属、连接方向和缺失覆盖的处理。ARCH-201 建议保持待确认，不能直接写入正式配置。
- **提交**　前次交接 [47b556c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/47b556c4be7dd6c19cffd828e753e293888a5f18)。本次仅更新文档，见[最新 main 提交及文件清单](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="stage2-review"></a>
## 2026-12-17 · V2 阶段二技术设计送审

**当前状态**　V2 阶段二技术设计与离线复核已完成，等待用户确认。阶段三暂停，保留既有实现，不自动恢复编码。本节取代“下一项 ARCH-202”的历史安排。换窗口先看原仓库 [main 最新记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)、[送审稿](STAGE_2_REVIEW.md)、[进度](DEVELOPMENT_STATUS.md#stage2-review)、[原清单](#44-个模块与逐项状态)和[阶段规则](PHASE_GATES.md)。不建分支、不重复已验收的工程工作、不自动添加任务。

- **设计范围**　保留独立原生 SimConnect Bridge、.NET 8 Core、Windows Host、豆包 STT/TTS 与统一音频调度。已复核 [ARCH-201](ARCHITECTURE.md#arch201-review)、[202](ARCH_202_NETWORK.md#stage2-review)、[203](ARCH_203_HANDOFF.md#stage2-review)、[204](ARCH_204_FALLBACK.md#stage2-review)。送审选择包括冻结已有机场编号、计划独立关联目录键、同机场显式并席、精确航段责任席、设备操作和联系确认分离、未授权备用仅人工。详见[待确认项](STAGE_2_REVIEW.md#decision)。
- **清单**　44 个产品模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个追踪项仍为 ☑️ 0、🔄 26、⚠️ 1、☐ 113。设计矩阵与 126 个 R 项及 14 个 V 项逐一对照，无重复、漏项或归属变化。未新增产品功能。历史工程验收不变。
- **实测与外部依赖**　机场 0/270，B01 精确路线审核和实飞各 0/8，正式备用规则 0。按 AIRMAP-001 先看大兴、济南，随后按 [LIVE-01 至 05](PHASE_GATES.md#deferred-live-checks) 验设备、机模、地图、交通、语音、安装和断云。豆包资源与音色授权、云商实际免费额度和短信费用、官方生产信任根与撤销服务尚未核实或部署。没有签发运行授权。
- **验证记录**　[设计提交 e73c12c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e73c12cf35ebfd7daaab35079df2f957759be8ba) 的 [CI 49878990720](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49878990720) 已通过。Ubuntu Core 476/476，Windows 定向 104/104，均无失败或跳过。另见[只读复核](TESTING.md)。本次交接提交仅同步项目总览、阶段规则、路线图、进度、测试、变更日志和本文件。完整文件名见[本文件提交历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。
- **下一步**　等待用户确认阶段二。确认恢复阶段三后，优先沿用原任务 ⚠️ MOD-19 / R03.04，核对 COM 可用性、状态、频道间隔与主备读数有效性。官方变量表与现有 Hz 请求的单位换算要用实机证明，不重写已有只读遥测，不接通直接调频。未满足五项验收要求不得勾选。

<a id="r0503-live"></a>
## 2026-12-17 · MOD-09 / R05.03 实时机场读取与故障隔离

**当前安排**　用户在阶段二评审后明确要求开始开发，并优先保障航班连续运行。按此恢复 V2 阶段三，先处理原清单 MOD-09 / R05.03 的实时机场设施读取。本节取代前文阶段三暂停或优先继续 R03.04 的历史安排。当前仅在[原仓库 main](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)工作，换窗口先看本节、[进度](DEVELOPMENT_STATUS.md#r0503-live)和[原清单](#44-个模块与逐项状态)。

- **清单**　🔄 MOD-09 / R05.03 进入开发。44 个模块为 ☑️ 0、🔄 7、⚠️ 1、☐ 36。140 个追踪项为 ☑️ 0、🔄 27、⚠️ 1、☐ 112。只更新一个原追踪项及其所属模块，没有新增编号或提前打勾。
- **架构**　保留 Windows Host、原生 C++ x64 SimConnect Bridge、.NET 8 Core 和统一语音调度设计。带机场参数的实时 Bridge 在连接及首个有效遥测后请求设施。失败最多重试两次，单次 15 秒，分别等待 1 秒及 3 秒。通过列表校验后才输出同一请求的数据，明确缺滑行数据时允许保留完整的其他设施记录。专用写线程隔离慢输出并限制缓存。管道完全堵塞时仍可能收不到数据，输出失败或控制消息严重积压时结束隔离连接，Host 需要负责恢复。见[实时协议](../sdk/README.md#live-facility)。没有重启游戏、写入模拟器或改变扫描证据格式。
- **证据**　[代码 9113c2f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9113c2f9b269c32f483359aaba97d2678ed00de0) 的 [SDK 离线检查](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49884235031) 和 [.NET 回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49884235051) 已通过，含 Linux C++、Windows MSVC x64 电台和设施恢复、Windows 实际匿名管道停读、两平台机场扫描回归、Ubuntu Core 476/476 及 Windows 定向 104/104。本次进度及文档提交见[交接文件历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。每次提交消息列出修改文件。
- **待测**　[实机验证](TESTING.md#r0503-live)需官方 SDK、Windows x64 和 MSFS 2024。先测大兴、济南的场景切换和故障恢复，再测完整航程。机场实测 0/270，B01 审核 0/8、实飞 0/8，正式备用规则 0。离线检查不能证明整航班不会卡死。方案 A、B 及唯一安装程序要求不变。
- **下一步**　沿用 R05.03，在 Host 侧按进程实例、机场、飞行代次及请求号接收完整批次，校验当前地景和设施证据，防止旧包覆盖新数据。R05.05、R05.09 的规划与重算依赖可靠路网和许可，未执行。R03.04 仍为 ⚠️，主备读数及单位须实测。

<a id="v2-window-recovery-1217"></a>
## 2026-12-17 · 新窗口恢复核对（V2）

已从 [main 快照 51f1bb4](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/51f1bb4291ab826e4d89716957ed20aeacea26d2) 读回九份指定文档。项目总览在根目录，其余八份在 `docs/`。原需求、12 项原则和唯一 Windows 安装程序 `Chinese-AI-ATC-Pro-Setup.exe` 沿用；本次只更新本交接文件，不改代码、不新增任务、不改勾选。最新提交另见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

- **状态**：[逐项清单](#44-个模块与逐项状态)复数为 44 个模块（☑️ 0、🔄 7、⚠️ 1、☐ 36）、140 个追踪项（☑️ 0、🔄 27、⚠️ 1、☐ 112）。工程里程碑 0 和离线 Core 里程碑 1 已验收，不等同完整产品模块。上轮功能代码为 [9113c2f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9113c2f9b269c32f483359aaba97d2678ed00de0)。恢复基线的 [SDK 离线 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49885151000) 和 [.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49885151122) 均通过，不是实机验收。
- **架构**：Windows Host、独立 x64 SimConnect Bridge、.NET 8 确定性 Core，豆包接入统一音频调度仍按设计推进。沿用 MSFS 设施与地景及项目原创频率。机场实测 0/270，B01 正式路线审核及实飞均为 0/8；正式频率主表为空。
- **待确认**：机场编号跨版本迁移、并席及全程区调拓扑与正式赋频、飞行计划及 AIRAC 冲突、机模及联机可见性、运行信任来源、豆包音色与资费、云服务和安装更新方案。阶段二送审稿不等于批准所有候选投入运行。
- **下一项**：等待用户安排。继续时仍走原清单 [MOD-09 / R05.03](#r0503-live)，在 Host 侧核对进程实例、机场、飞行代次及请求号，验证完整设施批次、拒绝过期数据。Bridge 已有离线验证，不重复开发。实机先验大兴、济南；R03.04 的 COM 主备读数、单位与机模兼容仍待验证。

<a id="r0503-receiver-next"></a>
## 2026-12-17 · MOD-09 / R05.03 接收组件与下一步

原仓库仍只用 main。已在现有 .NET 8 Core 项目加入 [实时机场设施接收组件](API_REFERENCE.md#r0503-receiver)，并为同一[离线专项](TESTING.md#r0503-receiver-test)增加 Windows CI 步骤。只接受完成核对的本次设施批次，旧进程、旧代次、旧请求、过期遥测、重复或截断的记录不能覆盖当前设施。不以设施读取控制独立遥测、基础管制、电台或飞行员手动操作；缺滑行数据不产生引导。

局部 Linux Release 专项 28/28 通过，并经独立源码复核。[代码及测试提交 94872a3](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/94872a3d36f68bff489f357138dc7b35b3308f0a) 的 [GitHub Actions 49889532343](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49889532343) 通过：Ubuntu Release 构建通过、Core 全量 504/504，Windows 接收专项 28/28、既有电台及相关回归 104/104，均无失败或跳过。生产 Windows Host 和当前地景证据源尚未接入；6 秒超时是 Host 侧自接收遥测开始计时，不是模拟器发出时间。断流应标明 EOF 或显式关闭，恢复后须使用新的进程令牌。没有借测试记录更新正式机场设施账本、频率或授权。

44 模块为 ☑️ 0、🔄 7、⚠️ 1、☐ 36；140 追踪项为 ☑️ 0、🔄 27、⚠️ 1、☐ 112。实机机场 0/270，B01 审核和实飞均 0/8。当前仍是 R05.03 开发中，待后续在实际 Host 接线，按原任务先核验大兴、济南，不能把合成记录当实测。不重复本组件，不调用模拟器写入。提交文件与 CI 见 [main 记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="r0503-host-process"></a>
## 2026-12-17 · MOD-09 / R05.03 进程接线与下一步

原仓库只用 main。[启动和只读管道适配器](API_REFERENCE.md#r0503-process-host)复用上轮接收组件。允许有效机场绑定或仅遥测；标准输入关闭不发命令，标准输出有界、错误输出独立排空。连接未确认有启动上限，遥测过期不再供读取，重启使用新进程令牌。连接后的持续沉默不会自行重启。每次取得设施前由调用方提供新核实的当前地景证据；缺失、变化或撤销时作废设施快照，不影响独立遥测。进程完成本身不是实机验收。见[子进程回归](TESTING.md#r0503-process-host-test)。

[进程接线提交 2d8248e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/2d8248e29cc959bc610b1f047974675cab2fd408) 经独立源码审查和离线回归。[首轮 .NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49891074678) 的 Windows 临时文件清理失败，修复测试夹具后，[提交 905099a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/905099ad4634f764c906459ac99310ecbddb0955) 的 [精确 CI 49891781941](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49891781941) 通过：Ubuntu Release 全量 514/514，Windows 子进程专项 10/10、设施接收 28/28、既有回归 104/104，均无失败或跳过。进程接线提交的 [SDK 便携回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49891074750) 也通过。测试使用真实管道与合成子进程，不是官方原生 Bridge 或 MSFS 运行。没有修改正式机场、区调频率、管制许可、电台或自动驾驶。44 模块保持 0/7/1/36、140 追踪项保持 0/27/1/112（完成/开发中/待处理/未开始），机场实测 0/270，B01 正式审核和实飞均为 0/8。

**下一步** 仍沿原清单 R05.03：用可运行的 Windows Host 接线及独立的当前地景证据，配合官方 SDK 在 MSFS 2024 核验大兴、济南。现有仓库未交付完整桌面 Host，不能用运行适配器代替实机或擅自启动其他模块。未达到五项验收，不打勾。提交记录见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="r0504-offline"></a>
## 2026-12-17 · 阶段三 · MOD-11 / R05.04 机位识别

当前继续原清单阶段三。机场设施接线 [R05.03](#r0503-host-process) 的实机验收仍后置。R05.04 仅新增[当前机位证据核对](API_REFERENCE.md#r0504-r0505-offline)及离线回归：不把车道索引当机位索引，不把没有廊桥当作远机位，真实连桥状态不推断。独立审查及局部离线验证通过；Windows/Ubuntu Actions 及提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

44 个模块为 ☑️ 0、🔄 8、⚠️ 1、☐ 35，140 个追踪项为 ☑️ 0、🔄 28、⚠️ 1、☐ 111。未改正式地景、数据和频率，未新增任务。仍需可信的实际地景机位证据及 MSFS 2024 验收。离线开发沿原清单 R05.05 处理规划及验证，不把未经验证的设施索引当可滑行路线。

<a id="r0505-offline"></a>
## 2026-12-17 · 阶段三 · MOD-09 / R05.05 离线滑行规划

[离线规划器](API_REFERENCE.md#r0505-offline)只使用审核过的分类、有向边、权限与有效期，若无连续可用路径不发布残缺方案。它可停在等待点，但不穿过等待点、跑道或中途机位，也不自行猜测无类型的 MSFS 原始索引。独立源码复核及局部 Linux 6/6 通过，[专项验收说明](TESTING.md#r0505-offline)。不接通真实管制、引导或 R05.09 重算。

本窗口 [R05.04 提交 4d682d0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/4d682d05d55c81ea2e039b292c2982e698356491) 的 [GitHub CI 49894076928](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49894076928) Ubuntu Release 525/525 及 Windows 机位专项 11/11 通过，仍待可信实机机位、地景和真实连桥状态。

44 模块为 ☑️ 0、🔄 8、⚠️ 1、☐ 35；140 项为 ☑️ 0、🔄 29、⚠️ 1、☐ 110。阶段三仍进行，不报告整体完成。实机场证据仍 0/270，B01 审核与实飞均 0/8。本轮未新建清单任务、不改正式机场和频率。R05.03、R05.04、R05.05 保持开发中，实机后置；实际 Windows Host、当前地景及许可来源均仍未接通。下一轮先按原清单做可离线独立验证的子任务，不建设超出清单的界面或产品。用户要求阶段三完成后再汇报。

<a id="r0602-manual"></a>
## 2026-12-17 · 阶段三 · MOD-13 / R06.02 手动航线草稿入口

仍只在原仓库 main、严格按原清单开发。新入口为[手动计划草稿](API_REFERENCE.md#r0602-manual)：保留声明导航版本、两端机场目录键、航点和航路，未核实的航点只作草稿。不读取 .PLN/EFB、SimBrief 或其他外部计划，不替换现有会话或触发自动管制。真实导航版本、桌面交互及整版审核/替换仍需后续验证。

前一项 [R05.05 提交 997bfba](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/997bfbadf9a9aa8204575a4c499298f86fb8d195) 的[精确 GitHub CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49894544271) Ubuntu 全量 531/531、Windows 路线专项 6/6，其他专项均通过。仍没有实机路网、占用或许可提供方。R05.03 至 R05.05 待实机，R06.02 待完整交互与兼容性验收，任何一项都没有打勾。

44 模块为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 项为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。机场实测 0/270，B01 仍未审核或实飞。不新增或改动清单范围、不重做已有功能。下一步沿原清单继续手动草稿与已审草稿的逐项差异和整版提交（R06.02），不激活未解析数据；待有可信导航输入才核对 R06.05–07。用户要求阶段三全部完成才汇报，未完成不能当正式版。

<a id="r0602-edit"></a>
## 2026-12-17 · 阶段三 · MOD-13 / R06.02 手动草稿审阅和整版提交

沿用原仓库 main 和原清单。本轮补上[仅会话内的草稿审阅和整版替换](API_REFERENCE.md#r0602-edit)。差异按输入位置显示，不以标签推断真实航点；只有确认当前版本的准确草稿才整体替换。不写活动计划、不读取 .PLN/EFB、不激活自动管制。扩大既有 Windows 手动草稿测试集，[测试说明](TESTING.md#r0602-edit)。上一提交 `5f35728` 的[精确 GitHub CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49895685620) Ubuntu 全量 535/535、Windows 专项 4/4 通过。最新提交及文件清单见 [main](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

R06.02 仍为 🔄。44 模块 0/9/1/34；140 项 0/30/1/109（完成/开发中/待处理/未开始）。下一步先核对本次 main CI，再按原清单继续现有桌面交互和可离线核验项；不得用合成样本代替可信导航数据或实际兼容性验收，也不为了草稿另造 UI。机场实测仍 0/270，B01 正式审核与实飞仍 0/8。用户要求阶段三完成后再汇报。

<a id="airmap004-mutable-ledger"></a>
## 2026-12-17 · 阶段三 · AIRMAP-004 全国报告回归修正

修正两个既有检查将正式账本写死为“已核验 0、待处理 270”的问题。原 270 个稳定目录键、证据校验及空账本工厂测试不变；自带的单机场合成扫描只用于检验覆盖从零变为非零。没有导入或改写正式地景、设施、映射或频率。见[测试说明](TESTING.md#airmap004-mutable-ledger)与 [main 历史及 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

正式实测仍 0/270。AIRMAP-004 仍未验收；先按 AIRMAP-001/002/003 取得大兴、济南的真实证据，再做正式导入。R06.02 仍为 🔄，不改变[上节](#r0602-edit)安排。清单统计不变，阶段三不作提前汇报。

<a id="r0602-review-entry"></a>
## 2026-12-17 · 阶段三 · R06.02 原手动入口接线

只做原清单 R06.02。复用既有 [`route-manual`](API_REFERENCE.md#r0602-review-entry) 与编辑组件：原参数继续仅预览；编辑时先核对整份差异，再由明确确认替换未解析草稿。取消、输入结束或无变化均保留原稿。不新增桌面界面、外部文件导入或自动管制，不改计划与模拟器。新增 Ubuntu、Windows 原入口回归，[测试说明](TESTING.md#r0602-review-entry)。

原 [R06.02 编辑核心 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49896605505) Ubuntu 539/539、Windows 草稿专项 8/8 通过；[AIRMAP-004 回归修正 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49896983635) 双平台通过。新提交及文件清单见 [main](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。44 模块 0/9/1/34、140 项 0/30/1/109（完成/开发中/待处理/未开始）。机场实测 0/270，B01 正式审核与实飞仍 0/8。

[提交 51159ae 的 GitHub Actions 49899527939](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49899527939) 已通过：Ubuntu 原命令入口回归、Core 全量测试及 Windows 手动输入确认与取消专项均成功。未修改验收勾选；本次仅补录离线证据。R06.02 完整桌面交互须等正式桌面 Host 提供现有航班输入位置，真实导航周期及兼容性也未验；不另造界面填补依赖，不提前勾选。原清单顺序、实机验收后置和只用 main 的约束继续有效。


<a id="mod19-auto-frequency"></a>
## 2026-12-17 · MOD-19 正常自动转频简化方案确认

**用户决定**　用户明确接受简化方案：正常情况下由系统自动判断转频时机、选择下一管制席位的项目原创频率、自动切换飞机电台、联系下一席位并在后台完成交接。正常流程不要求飞行员逐项点击确认。

**正式设计原则**
- 自动转频为默认模式；手动转频保留为兼容或备用操作。
- 飞行员始终拥有最高控制权。飞行员手动操作或接管时，自动流程立即撤销后续写入。
- 后台负责设备状态核对、交接关联和异常恢复；仅在结果明确且安全时自动重试。
- 操作结果未知时不得盲目重复切换；下一席位未确认接收前，不释放原管制责任。
- 设备不支持或无法安全核实时，进入明确的手动兼容处理，不虚报成功。
- 复杂安全校验保留在后台，不转化为正常流程中的逐项人工确认。项目频率仍全部原创。

**清单状态**　本次为设计决议，不是代码开发或验收。MOD-19 / R03.04 仍为 ⚠️；COM 主备读写、交换、手调检测和机模兼容仍须按原任务验证。未新增任务编号、未调整开发顺序、未修改任何完成勾选。44 个模块保持 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 个追踪项保持 ☑️ 0、🔄 30、⚠️ 1、☐ 109。

**本次变更**　只更新 DECISIONS、ARCH_203_HANDOFF、DEVELOPMENT_STATUS、CHANGELOG 和 HANDOFF；没有修改代码或频率数据，没有运行测试。后续窗口应先读取本节及最新 ARCH-203 设计决议。


<a id="r0207-user-selected-flights"></a>
## 2026-12-17 · R02.07 · 取消固定八条航线，改为用户自由选择实机测试

**用户决定**　原 R02.07-B01 的八条固定测试路线全部取消。用户将在 MSFS 2024 游戏内自行选择想飞的路线进行测试，不再要求按大兴—济南、大兴—长沙、首都—大兴等预设路线完成测试。

**当前执行规则**
- B01 已取消，不再是活跃测试批次，不设 8 条固定路线的验收分母，也不作为开发前置条件。
- 用户每次在模拟器中自行选择实际飞行计划；实机测试记录以当次实际计划、模拟器环境和运行证据为准。
- R02.07 通用航线能力仍保留：解析用户实际计划，核对航点、航段、逐段责任席位和项目原创频率。
- 路线未覆盖、导航数据不足或频率未审核时必须如实提示；不猜测、不伪造，不把缺项说成通过。
- 取消固定八条路线不等于取消航线覆盖功能、全国原创区调网络、机场映射或实机验收。

**历史记录**　原八条 B01 请求只作为取消前的历史记录保留，不再计数。此前文档中的“B01 精确路线 0/8、实机 0/8”均为历史状态；本决议生效后不再作为当前进度指标。

本次仅更新文档，不改代码、不新增功能编号、不改变 44 个模块和 140 个追踪任务的完成状态。

<a id="user-approved-product-principles"></a>
## 2026-12-17 · 用户确认产品原则：用户专注飞行，软件处理技术问题

**用户决定**　用户明确同意：不再要求用户逐项决定机场编号、机场席位合并、全国区调划分、AIRAC 数据兼容或备用管制。上述事项全部由项目内部完成。产品应避免让用户在游戏中处理故障、冲突和技术配置。

**当前执行规则**
- 正常游戏不主动制造故障、转频失败、数据冲突或故障模拟玩法；故障注入仅用于隔离自动化测试。
- 机场编号稳定且不因目录排序变化；机场职责默认独立，通信组按明确项目规则审核共享；全国终端区和 ACC 网络由项目原创设计。
- 支持的 AIRAC / 导航数据版本由软件自动识别、映射和标准化，保持用户当前有效计划的航路意图，不静默篡改航路、不伪造未知航点、不要求用户手动选择技术版本。
- 正常转频默认全自动；恢复和安全降级留在后台。备用席位必须已审核、已授权且当前有效。
- 正常界面隐藏内部技术细节。只有外部环境实际限制当前功能时，才显示简短状态，不要求用户诊断或配置。
- 飞行员始终拥有最高控制权。

**可靠性边界**　发布前目标为消除已知软件缺陷和未解决的数据冲突，并通过自动化、集成、兼容性和实机测试验证。无法承诺 MSFS、Windows、网络或第三方机模永远没有外部故障；软件必须自动恢复或安全降级，不得伪造数据或将排障责任交给用户。隔离测试可以模拟故障，但不得将故障注入正常游戏流程。

**架构决议状态**　ARCH-201 至 ARCH-204 与 AIRAC 兼容不再等待用户逐项确认；按上述产品原则由项目内部完成设计、实现和验收。此前阶段二送审文档中的“等待用户确认五项方案”均视为历史状态，以本节为准。

**项目状态**　本次只更新文档，不改代码、不新增任务编号、不改变 44 个模块或 140 个追踪任务的任何勾选，不改变当前阶段三及原清单开发顺序。当前原任务仍按最新开发状态和交接记录执行。

<a id="r0109-event-journal-persistence"></a>
## 2026-12-17 · MOD-01 / R01.09 · 本地持久化事件历史离线子任务

**实现**　新增可选 IAtcSessionEventJournalSink、AtcSessionEventJournalFileStore 和 AtcSessionEventJournalPersistenceStatus。Host 可注入本地目录；每个 ATC 会话追加到独立版本化 JSONL 文件。支持列出会话摘要及按会话读取完整事件历史。事件包含现有通话、管制回复、复诵、纠正、阶段和席位交接记录。

**保护**　严格校验 GUID 身份、单调序号、非递减 UTC 时间戳、重复事件 ID、字符串枚举、JSON 重复字段、UTF-8、事件/会话容量及完整换行。损坏或截断文件整段拒绝，不返回部分历史。持久化失败不会中断 ATC 会话；会话状态标为 Degraded，停止继续向该会话存储写入，内存日志继续工作。

**代码与验证**
- 初始实现：[139e26e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/139e26e2249fd8d2a107221d6453b8c7275d266d)。
- 追加顺序、重复 ID、时间戳和容量边界修正：[b072ace](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b072ace2f1642b9d0f8f0c5a7172aafa7c81de8b)。
- 精确 GitHub Actions：[49925208700](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49925208700) 已通过 Ubuntu Release/Core 全量和 Windows 定向事件日志测试。

**未完成边界**　当前没有生产 Windows Host，故存储尚未在最终桌面应用中默认启用。搜索、导出、保留策略、加密和 UI 查询仍未完成；无云备份、无 MSFS 写入、无实机测试。本子任务不代表 R01.09 或 MOD-01 完成。

**项目统计**　44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。没有新增任务编号或改变完成勾选。下一轮继续原清单中不依赖用户电脑的工作；实机和 Host 依赖继续单独保留。


<a id="r0109-call-readback-history"></a>
## 2026-12-17 · MOD-01 / R01.09 · 通话与复诵历史查询

**本轮代码**　[提交 e93286c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e93286c9460924d31a4c3a56a8ad28b9e30dac8e)。

**新增能力**
- `AtcSessionEventJournalFileStore.ReadCallHistory(sessionId)`：用相关 ID 配对飞行员通话和管制回复；按原始序号排列。若飞行员通话已保存但回复尚未保存，仍保留该条记录并把回复字段留空。
- `ReadReadbackHistory(sessionId)`：完整返回复诵模式变化、指令分配、等待触发、复诵分发/拒绝、核验和中文纠正事件。
- 查询结果均为只读集合。空/重复关联编号、无原始通话的管制回复、回复早于原始通话及大小写不同的重复 JSON 字段均拒绝。
- 所有查询先执行完整会话文件校验，不绕过已有身份、序号、时间戳、格式和截断检查。

**精确验证**　[GitHub Actions 49926746688](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49926746688) 全部通过：Ubuntu Release/Core 553/553；Windows 定向事件日志 14/14；无失败、无跳过。

**未完成边界**　生产 Windows Host 接线、UI 查询界面、文本搜索/导出、记录保留策略、加密和 MSFS 2024 实机验证仍未完成。不能把本轮离线 Core 查询能力等同于完整 R01.09 验收。

**清单状态**　R01.09 / MOD-01 继续 🔄；44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。无新任务编号、无完成勾选变化。下一步仍按 R01.09 原要求推进 Host/界面集成；依赖用户电脑或 MSFS 的部分继续后置，不要求用户排障。

<a id="r0109-search-export"></a>
## 2026-12-17 · V2 阶段三 · MOD-01 / R01.09 · 通话搜索与事件导出

**本轮代码提交**：[a7719fc](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a7719fcfce019f4ede59617a1cc974f2e5957a4a)。只在原仓库 `main` 分支提交，没有创建分支或新仓库。

**新增 Core 能力**
1. `SearchCallHistory(AtcCallHistorySearchQuery)`：跨全部会话或指定会话搜索；支持呼号精确匹配（忽略大小写）、飞行员/管制文本包含匹配、管制席位、起止 UTC 时间过滤；默认 500 条、上限 10,000 条；最新通话优先，返回只读结果。
2. `WriteSessionJsonLines(sessionId, destination)`：导出完整且经过验证的版本化 JSONL 事件历史；源日志不被修改；目标流由调用方负责关闭。
3. 数据保护：时间边界必须为 UTC，拒绝倒置时间范围、非法过滤条件和越界结果数；搜索遇到任何损坏或截断会话时整体失败，不返回部分结果；导出先完整读取并验证，再写目标流。

**精确验证**：[GitHub Actions 49928813622](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49928813622) 已完成并成功。Ubuntu Release/Core 全量测试 559 通过、0 失败、0 跳过；Windows 定向事件日志测试 20 通过、0 失败、0 跳过。两个 CI job 均成功。此前 CI 曾发现本地时区依赖的测试假设，已改为明确 +08:00 偏移并由最终 CI 验证通过。

**本轮文件**
- `src/ChineseAiAtc.Core/Models/AtcSessionEventJournalModels.cs`
- `src/ChineseAiAtc.Core/Services/AtcSessionEventJournalFileStore.cs`
- `tests/ChineseAiAtc.Core.Tests/AtcSessionEventJournalPersistenceTests.cs`

**未完成边界**：生产 Windows Host 尚未建立/接线；UI 搜索和导出操作、记录保留策略、静态数据加密及 MSFS 2024 实机验证仍未完成。当前交付是 Core API，不代表完整桌面产品验收。R01.09 / MOD-01 继续 🔄，不得打勾。

**项目统计**：44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。无新增编号、无完成状态变化。

**下一步**：继续原清单 MOD-01 的安全许可校验 R01.10 离线 Core 子任务；R01.09 的 Host/UI 集成仍归入桌面产品集成范围，后续在 Windows Host 建立后接线，不用空界面冒充完成。


<a id="r0110-clearance-gate"></a>
## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 确定性安全许可审核门

**代码提交**：[7823e6c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7823e6cc0a62391ea4463fdeead3247f3bfe8d64)。

**实现**
- 新增结构化 `OperationalClearanceProposal`、可信上下文和证据快照、`IOperationalClearanceEvidenceProvider`、`OperationalClearanceGate`。
- 支持推出、滑行、起飞、着陆四类候选。
- 校验会话、呼号、机场、席位、飞行阶段；要求活动电台已核实和 UTC 证据新鲜度（默认 5 秒）。
- 推出要求机位周边清空且推出路线有效；滑行要求路线有效且跑道穿越不需要许可或已有授权；起飞/着陆要求跑道匹配且空闲、气象在许可范围、交通间隔已确认。
- 缺少证据提供器、空证据、异常、过期/未来数据、未知状态或上下文不一致均拒绝。
- 结果只有 `ValidatedForControllerReview`，仅可呈交管制员复核；不代表许可已发出，不调用 TTS、COM 或 SimConnect。
- AI/NLU 不得作为可信证据提供器。当前尚无生产证据提供器，默认无提供器时所有候选 fail-closed。

**精确验证**：[GitHub Actions 49930834125](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49930834125) 成功：Ubuntu Release/Core 575/575；Windows 定向许可审核 16/16；两项 job 均成功。

**未完成**：生产证据提供器、AtcSession/事件日志接线、Host 用户界面及真实 MSFS/COM 兼容性验收。R01.10 / MOD-01 继续 🔄，不得打勾。

**项目统计**：44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。无新增编号、无完成状态变化。

**下一步**：在原 R01.10 范围内，将许可审核结果接入 AtcSession 和可持久化审计事件，再由 Host 提供受信任的模拟器/项目数据证据。没有可靠证据时继续保持拒绝，不允许 AI 绕过审核。



<a id="r0110-session-audit"></a>
## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · AtcSession 接线、持久化审计与证据新鲜度

**代码提交**：[6c7758b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6c7758b13d4211231cfd71b4e10d4ffc4a4873eb)（会话接线）；[90325ec](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/90325ec3093eca3b53590f36decefa4beb5e34f2)（证据新鲜度修正）。均提交到原仓库 `main` 分支。

**实现**
- AtcSession 可注入 `OperationalClearanceGate`；未注入时默认使用无证据提供器的审核门，所有需要证据的申请 fail-closed。
- `ReviewOperationalClearanceAsync` 使用会话内部的 SessionId、Aircraft.Callsign、ActiveStation 和 CurrentFlightPhase 形成可信上下文；机场 ID 由 Host/模拟器适配器传入，不能由 NLU 编造。
- 申请事件与完成/取消事件使用同一个关联 ID；完成事件记录结构化候选、审核状态、拒绝原因、证据快照 ID 和结构有效的完整证据快照。
- 异步取证期间如会话呼号、当前席位或飞行阶段变化，即使审核门原先返回通过，也会强制降级为拒绝。
- 新增 `ReadClearanceReviewHistory(sessionId)`。
- 本地 JSONL schema 升级为 V2，继续读取历史 V1 文件；新写入和导出使用 V2。
- 证据新鲜度以证据提供器返回后的决策时刻核验，计入异步取证耗时；取证期间超过有效期的快照拒绝通过。
- 正向结果仍只有 `ValidatedForControllerReview`，不会签发许可、播放语音、调谐 COM 或写入 MSFS。

**精确验证**
- [GitHub Actions 49934211075](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49934211075) 成功：Ubuntu Release/Core 581 通过；Windows 会话审核定向测试 5/5；完整 Windows job 成功。
- [GitHub Actions 49934924009](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49934924009) 成功：Ubuntu Release/Core 582 通过、0 失败、0 跳过；Windows 许可审核 17/17、会话审核 5/5、持久化日志 21/21；完整 Windows job 成功。

**修改文件**
- `.github/workflows/dotnet.yml`
- `src/ChineseAiAtc.Core/Models/AtcSessionEvent.cs`
- `src/ChineseAiAtc.Core/Models/OperationalClearanceModels.cs`
- `src/ChineseAiAtc.Core/Services/AtcSession.cs`
- `src/ChineseAiAtc.Core/Services/AtcSessionEventJournalFileStore.cs`
- `src/ChineseAiAtc.Core/Services/OperationalClearanceGate.cs`
- `tests/ChineseAiAtc.Core.Tests/AtcSessionClearanceReviewTests.cs`
- `tests/ChineseAiAtc.Core.Tests/AtcSessionEventJournalPersistenceTests.cs`
- `tests/ChineseAiAtc.Core.Tests/OperationalClearanceGateTests.cs`

**未完成边界**：生产证据提供器尚未实现，Windows Host/UI 尚未接线；尚无 MSFS/COM 实机验收。日志存储仍为可选注入，最终桌面产品默认目录、保留策略和加密仍待 Host 集成。R01.10 / MOD-01 继续 🔄，不得打勾。

**项目统计**：44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。无新增任务编号或完成状态变化。

**当前证据源边界（后续开发必须遵守）**
- `AirportStandClassifier` 只识别机位类型；`JetwayAttached` 当前固定为未知。它不测量机位周边是否清空，不能据此批准推出。
- `OfflineTaxiRoutePlanner` 使用经审核的静态滑行图。图中的 `ClearOfTraffic` / `ClearOfRunway` 是图输入的审核标记，不是当前实时交通传感器读数，不能直接当作当前交通间隔证明。
- `LiveAirportFacilityReceiver` 提供机场静态设施几何（跑道、滑行点、停机位、廊桥等），不提供当前跑道占用或飞机间隔。
- 当前 `LiveAirportBridgeHost` 遥测包含本机飞机的位置、高度、速度、地面状态、航向/航迹、模拟速率、暂停状态、气压/气压设置和 COM 状态；目前没有周边 AI/多人飞机清单，也没有足够的风、能见度、云底和跑道占用数据。
- 因此，现有静态机位/滑行图和本机遥测不能拼凑成完整的安全许可证据。缺少动态数据时继续拒绝，禁止用默认值或推测补齐。

**下一步**：先扩展官方 SimConnect Bridge 与 Host 的可信实时数据接收，获取带时间戳和新鲜度的周边交通/飞机位置及所需气象数据，再映射跑道占用、交通间隔和运行天气状态；随后实现生产 `IOperationalClearanceEvidenceProvider`。不把静态设施数据冒充实时占用，不绕过审核。




<a id="r0110-weather-telemetry"></a>
## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · Bridge 环境天气观测扩展

**代码提交**：[87a3843](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/87a3843c7f986515910c1c42e2238abc4e083f14)。随后修正 SimConnect 布尔测试断言：[3f50902](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3f5090240ba5c21d93ef766fa15fd73b5832cb6d)。

**精确验证**
- [.NET CI 49941076053](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49941076053) 成功：Ubuntu Release/Core 586/586；Windows 完整 job 成功，其中 `LiveAirportBridgeHostTests` 14/14、许可审核 17/17、会话审核 5/5、持久化日志 21/21。
- [SDK CI 49941076071](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49941076071) 成功：Linux/Windows 可移植组件测试与机场扫描恢复测试均通过；新增天气字段校验测试通过。

**本轮实现**
- 扩展官方 SimConnect Bridge 天气定义：在已有气压字段之外，增加环境风速、风向、环境粒子可见度、环境温度、降水率和降水状态掩码。
- 每个天气样本携带采样位置、Bridge 单调采样时刻和样本年龄；天气独立于本机位置遥测采集。
- 新增可移植 `sdk/weather.hpp` 范围校验。各字段独立验证；非法、未知或越界值保持 null，不使用默认值。
- `LiveAirportBridgeHost` 新增强类型 `LatestWeather`，绑定 Bridge 进程实例、generation、telemetry sequence，并检查样本坐标和年龄；Host 使用本机单调时钟继续计算样本年龄。进程停止、遥测过期、换代或当前行没有天气样本时清除旧天气。
- 新增 Linux/Windows 可移植天气解析测试及 Host 管道接收测试。

**必须保留的限制**
- `AMBIENT VISIBILITY` 是 MSFS 文档定义的环境粒子可见度，不是机场气象能见度或 RVR。
- 风、温度、压力和降水数据采样于用户飞机当前位置；飞机离开机场时不能当作该机场天气。
- 本轮不提供 METAR、RVR、云底、跑道天气、跑道占用或周边交通；不据此生成 `WeatherOperationalStatus.WithinLimits`。许可门仍 fail-closed。
- 本轮仅新增 Bridge 源码与离线协议/Host 测试；官方 SDK 原生 Windows 编译和 MSFS 实机采样尚未完成。

**修改文件**
- `sdk/weather.hpp`
- `sdk/weather_test.cpp`
- `sdk/bridge.cpp`
- `sdk/README.md`
- `.github/workflows/sdk-portable-tests.yml`
- `src/ChineseAiAtc.Core/Services/LiveAirportBridgeHost.cs`
- `tests/ChineseAiAtc.Core.Tests/LiveAirportBridgeHostTests.cs`
- `docs/API_REFERENCE.md`
- `docs/TESTING.md`
- `docs/CHANGELOG.md`
- `docs/DEVELOPMENT_STATUS.md`
- `docs/HANDOFF.md`
- `PROJECT_MASTER.md`

**项目统计**：44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。无新增任务编号或完成勾选。R01.10 / MOD-01 继续 🔄。

**下一步**：在同一 Bridge/Host 数据链路中实现 SimConnect 附近飞机对象枚举，先可靠输出有边界的原始飞机位置样本和完整性标记，再考虑交通间隔算法。未收到完整且新鲜的飞机数据时，不认定交通已分离。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 周边飞机采集首轮

**本轮代码范围**：sdk/traffic.hpp、sdk/traffic_test.cpp、sdk/bridge.cpp、LiveAirportBridgeHost.cs 和 Host 管道回归。按 SDK dwentrynumber/dwoutof 组装 100 km 内飞机对象快照，单批最多 256 个目标。

**输出契约**
- trafficTarget：目标位置/运动/身份字段、临时 object ID、entry number、reported count、request ID、generation、base telemetry sequence 和 Bridge 接收时间。
- trafficSnapshot：expected/received/target/user/invalid/duplicate 计数、enumerationComplete、complete、truncated、protocolError 和 reason。
- Host LatestTraffic：绑定本进程实例、generation 和 request ID；仅保留五秒内摘要。Host 发现漏行或字段不合法时会把本来完整的 Bridge 摘要降为不完整。
- ExpectedCount=null 表示无响应/未知，不能解释为零架飞机。部分目标只可诊断或显示，不能作为交通间隔证据。

**代码提交链**：[ac53f83](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ac53f83a524756d4ce718a4e222fac9019848575) Bridge 枚举与 C++ 批次校验；[c027fe9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c027fe9dc70c6ce184d49926f29074ec6e4826a5) Host 接收；[2f670f5](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/2f670f567f995b9052fe15e3a650c79b79168b4d) Host 回归；[6058023](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6058023c82eff938e72333e20e8d3d0e91f6bfa9) 严格 JSON/代次校验；[fdb9f2e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/fdb9f2eb30cb31ab9e47406ccd7ffc87a1e323bb) 请求 ID 隔离及失败退避；[c05d448](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c05d44866f3a1e3fc09bb59167d48c809f93ac93) 修正垂直速度单位。代码验证基线：c05d44866f3a1e3fc09bb59167d48c809f93ac93；其后的 main 提交仅同步 DEVELOPMENT_STATUS、HANDOFF、TESTING、CHANGELOG 文档，没有改动运行时代码。

**精确 CI**：[.NET CI 49945652400](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49945652400) success（Ubuntu Core 全量、Windows 离线 Host/许可审核/审计及机场航线回归）；[SDK Portable CI 49945652513](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49945652513) success（Ubuntu + Windows/MSVC 便携测试，新增 traffic batch 测试通过）。

**验证边界**：Portable CI 不编译官方 SimConnect.h Bridge；没有运行 MSFS 2024 实机。不得把本轮标成 R01.10 或 MOD-01 完成。

**下一步**：先核对本轮 .NET 与 SDK portable CI；修复全部失败项。随后继续 R01.10：核对原生 SDK 定义/编译与实机返回行为；再基于新鲜且完整的目标样本实现确定性的交通间隔与跑道占用证据，最后接入生产 IOperationalClearanceEvidenceProvider。静态滑行图和本机位置仍不得代替实时周边交通。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 真地速航迹与交通冲突投影

**运行时代码基线**：0969d77f7c51b066afe87c3f2647049bfd92a049；其后的 main 提交仅更新文档，不改运行时代码。关键实现：Bridge/Host 真地速航迹与样本时刻链路（f74c1fb、6f9ddd1）；交通投影引擎（946be2d）；当前评估时刻投影回归（851f4c7）；覆盖半径保守边界（0969d77）。

**本轮完成**
- Bridge 使用 GPS GROUND TRUE TRACK radians，转为 degrees；移动目标缺航迹时不接受为有效样本；静止目标（≤1 kt）无航迹时使用零向量。
- 修正 VERTICAL SPEED 单位为 feet per minute；固定十个数值字段和 58 个 8 字节定义元素。
- Host 保存每个目标的 Bridge elapsed 采样时刻、样本年龄，以及 traffic request/observation elapsed；自机遥测对象增加 Host 单调接收时间。
- TrafficSeparationEvaluator 使用显式 TrafficSeparationPolicy，无默认最小间隔；核验完整/新鲜/同进程同代次样本、唯一自机、计数和时间；对全部飞机对计算水平和垂直冲突时间区间交集。
- 结果类型是 TrafficProjectionStatus，与放行审核的 TrafficSeparationStatus 分离。不能把 NoConflictWithinProjection 当成许可证据；当前没有生产提供器接线。
- 覆盖半径不足以支持最大验证相对速度、预测时域和请求至评估年龄时，结果保持 Unknown。

**精确 CI**
- [.NET CI 49976980373](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49976980373)：success，607 passed / 0 failed / 0 skipped；Windows 离线 simulation-pilot job 成功。
- [SDK Portable CI 49976674660](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49976674660)：success，Linux 与 Windows/MSVC 便携组件、扫描恢复测试成功。

**必须保留的边界**
- CI 没有使用官方 MSFS SDK 编译 sdk/bridge.cpp，也没有连接 MSFS 2024 实机；不能宣称 SimConnect 原生链路已实机验收。
- 枚举只覆盖当前 SimConnect SIMCONNECT_SIMOBJECT_TYPE_AIRCRAFT 返回的对象；没有证明所有外部多人联机提供器或地面车辆都在集合内。
- 当前投影是恒定地速航迹/垂直速度模型，不是法规间隔计算，不包含转弯、风场预测、复杂机动和所有外部流量。
- 测试阈值不是已批准的项目阈值，不得默认应用于生产。
- 尚无跑道占用、机场本地天气证据或生产 IOperationalClearanceEvidenceProvider；放行门保持 fail-closed。

**下一项开发**：实现跑道占用投影。先核验已审核机场设施批次中的 runway 行字段、跑道端标识、中心坐标、方向、长度和宽度；建立唯一跑道匹配和几何边界。只有设施身份可信、跑道匹配唯一、交通快照完整新鲜且目标位置/接地状态有效时才可判定“当前样本中发现占用”；任何缺项、歧义或过期都为 Unknown。静态滑行图不能替代动态跑道占用。随后再完善机场本地气象证据，最后才接生产证据提供器。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 跑道占用观测首轮（CI 通过）

**代码范围**：实现提交 [fd07bc7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/fd07bc7b3f57d0f65bff356a424e0a16a65f1812)。新增 RunwayOccupancyEvaluator 与 RunwayOccupancyEvaluatorTests；加强 LiveAirportFacilityReceiver 的 runway 行几何和端标识校验；扩展设施接收测试夹具以覆盖多跑道机场；.NET Windows CI 新增跑道观测回归步骤。

**实现**
- 仅消费经 LiveAirportFacilityReceiver.TryBind 审核绑定的机场设施批次，并在每次评估时重新调用 Current(currentEvidence) 检查撤销和新鲜度。
- 跑道设施行必须与机场根记录声明的数量一致，索引唯一且完整；验证中心坐标、标高、heading、length、width、主/次端编号、designator 和关闭/起降标志。
- 将申请的跑道端编号与 primary/secondary 精确匹配；重复匹配、缺失、歧义或无效几何均为 Unknown。
- 使用 runway 中心、heading、length、width 建立几何矩形；大圆距离/方位投影为沿跑道和横跑道坐标，显式 margin 只由 RunwayOccupancyPolicy 提供。
- 同时检查用户飞机与 traffic targets。接地飞机在矩形内为 AircraftOnRunway；未接地但 AGL 不高于显式阈值为 LowAircraftWithinRunwayFootprint。
- 只有当整条跑道矩形及 margin 完全位于以用户飞机为中心的 traffic observation radius 内，并且 traffic/user/facility 同进程、同代次、完整、新鲜且时间对齐时，才可能给出负向观测。

**必须保留的语义边界**
- RunwayObservationStatus 与 operational RunwayOccupancyStatus 分离。
- NoSurfaceOrLowAircraftDetectedWithinObservedSet 仅表示本次完整 SimConnect 飞机对象集合中未检测到接地或低 AGL 飞机，不是 RunwayOccupancyStatus.Clear，不能填入许可审核证据。
- 高于低 AGL 阈值的飞机不计作地面/低空占用；地面车辆、所有外部多人联机提供器及静态地景车辆不在当前覆盖声明内。
- 目前未接入 IOperationalClearanceEvidenceProvider，不产生起飞/着陆放行；无真实生产间隔或低空策略阈值。
- [.NET CI 49991883433](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49991883433) 成功：Core 626/626；Windows RunwayOccupancyEvaluatorTests 19/19，完整 Windows simulation-pilot job 成功。
- [SDK Portable CI 49991883365](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49991883365) 成功：Linux、Windows/MSVC 便携测试及扫描恢复 job 均通过。
- 官方 SDK 原生 Windows 编译及 MSFS 实机采样仍未完成。

**下一步**：等待并核对本轮 .NET/Windows CI，修复全部失败项。通过后继续机场本地气象证据设计与验证；最后才把已独立验证的跑道、天气和交通证据组合进生产 IOperationalClearanceEvidenceProvider。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 机场本地环境天气观测首轮（CI 通过）

**代码提交**：[9f4b94e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9f4b94e9af90735326179272f056ddc5c2d8782b)。

**本轮实现**
- Host 在 BridgeWeatherObservation 中保存 SampleElapsedSeconds；ReadWeather 校验 weatherAgeSeconds 与 elapsedSeconds - weatherObservedElapsedSeconds 的差值，超过容差时拒绝天气样本但保留普通遥测。
- 新增 AirportAmbientWeatherEvaluator 和 18 项离线测试；要求经审核的当前机场设施 evidence、天气与自机遥测同进程/同代次/同序号、样本新鲜、用户飞机接地且低于显式 AGL 阈值、天气采样点接近自机并位于机场参考坐标半径内。
- Windows CI 新增 AirportAmbientWeatherEvaluatorTests 定向步骤。
- 输出仅为 LocalAmbientSampleAvailable 或 Unknown，不映射到 WeatherOperationalStatus.WithinLimits。

**官方接口边界**
- MSFS 2024 SimConnect API 将 WeatherRequestObservationAtStation、WeatherRequestInterpolatedObservation 等天气请求函数标为 deprecated；不使用它们作为受支持依赖。
- AMBIENT 天气 SimVar 按用户飞机位置计算，无法据此宣称可查询任意机场坐标。
- AMBIENT VISIBILITY 是粒子能见度，不是 METAR 能见度或 RVR。当前没有 METAR、RVR、云底或正式机场地面天气证据。

**安全边界**：用户飞机不在机场附近、未接地、样本过期、序号不一致、机场证据撤销或样本时间不一致时必须 Unknown。LocalAmbientSampleAvailable 只是机场附近的地面环境观测，不是天气放行标准，也不接入生产许可门。

**验证**：本轮精确提交 CI 全部通过：[.NET CI 49993348125](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49993348125) 成功，Core 645/645；Windows LiveAirportBridgeHostTests 20/20、AirportAmbientWeatherEvaluatorTests 18/18，完整 Windows simulation-pilot job 成功。[SDK Portable CI 49993348173](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49993348173) 的 Linux、Windows/MSVC 便携测试及扫描恢复 job 全部成功。前一轮跑道观测也已通过 [.NET CI 49991883433](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49991883433)（Core 626/626、Windows runway 19/19）。这些均为离线测试，不等于 MSFS 实机验收。

**下一步**：核对本轮 .NET/Windows CI。通过后，研究 MSFS 2024 中受支持的机场级 METAR/RVR/云底来源；若无可信来源，生产天气证据继续 Unknown，不调用已弃用的天气请求 API，不把环境粒子能见度当作 RVR。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · METAR/SPECI 解析器首轮（CI 通过）

**代码提交**：[f4f9c9d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f4f9c9dc596bdf115752a4a100ceb6c9f4a29ed7)。

**代码范围**：新增 MetarReportParser 与 24 项 MetarReportParserTests；.NET Windows CI 增加 METAR 解析专项步骤。

**解析能力**
- 解析 METAR/SPECI 头、ICAO 站点和 DDHHMMZ；兼容 provider 只返回站点+时间的原始文本。
- 解析风、阵风、可变风向、米/英里能见度、CAVOK、RVR、天气代码、云层/云底、温度/露点、QNH/Altimeter 和 RMK。
- 保留 M/P 限值、RVR 米/英尺、可变 RVR 与 U/D/N 趋势。
- 未识别 token 不猜测，保留在 UnparsedTokens；缺失字段保持 null。

**来源调查**
- MSFS Coherent call index 列出 GET_METAR_BY_IDENT 和 GET_METAR_BY_LATLON；相关 listener 文档标记为 Work In Progress，未给出稳定的参数/返回 schema。
- 暂时不调用该 API，也不接入外部天气源。它是候选的模拟器内数据入口，必须在 MSFS 2024 实机验证 listener 注册、返回对象结构、metarString、更新频率和与 .NET Host 的传输方式后才可实现。
- Parser 只接受原始文本，不解析 DDHHMMZ 的年月，也不判断报告新鲜度；不产生 WeatherOperationalStatus.WithinLimits。

**验证**：本轮 [.NET CI 49996203126](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49996203126) 成功：Core 669/669，Windows METAR parser 24/24、Host 20/20，完整 Windows simulation-pilot job 成功。前置机场附近 ambient weather CI 也通过（Core 645/645、ambient evaluator 18/18）。SDK Portable CI 49996203017 在提交 5b9bd6ef1db1b971a20453467fb1583a751cb6bc 上成功：Linux、Windows/MSVC portable component 与 scanner-recovery 全部通过。

**下一步**：先实现 DDHHMMZ 的 UTC 日期解析与报告新鲜度检查（必须拒绝未来时间、非法日历日期和过期报告）；随后设计隔离的 Coherent METAR source adapter 与 panel-to-Host transport。Coherent listener 的参数/返回 schema 仍需 MSFS 2024 实机核验。未实机确认前，机场 METAR/RVR/云底仍保持 Unknown，不把解析器输出直接接入放行审核。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · METAR UTC 日期与新鲜度首轮

**代码提交**：timestamp resolver 与 freshness evaluator 已提交，当前验证目标为 [cbfd5cd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cbfd5cd12153975bf2c71d82909a5405b1b47819)。

**实现**
- 新增 MetarReportTimestampResolver：根据 DDHHMMZ 在 UTC 前一月、本月、后一月寻找最近的有效日历时刻；支持月末和闰日；拒绝未来、非法或歧义时间。
- 新增 MetarReportFreshnessEvaluator：调用方显式提供最大报告年龄；没有默认生产阈值；超过限制为 Stale，未来为 FutureObservation。
- 新增 9 项回归，覆盖月界、闰日、未来、无效日期、最大年龄边界、过期、无效策略及非零时区偏移。

**CI**：[.NET CI 49997238241](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49997238241) 在提交 cbfd5cd12153975bf2c71d82909a5405b1b47819 上成功：Core 678/678，0 失败、0 跳过；Windows METAR parser 33/33（包含时间解析与新鲜度回归），完整 Windows simulation-pilot job 成功。此轮没有改动 Coherent listener 或天气来源接线。

**安全边界**：DDHHMMZ 不包含年份/月，resolver 只在相邻月份确定最近有效时刻；不证明来源真实性，不产生 WeatherOperationalStatus.WithinLimits，不连接放行门。

**下一项**：CI 通过后，研究并设计隔离的 Coherent METAR source adapter 和 panel-to-Host transport contract。Coherent listener 文档仍为 Work In Progress；在实机验证前不得假定 GET_METAR_BY_IDENT / GET_METAR_BY_LATLON 的参数、返回对象或更新行为。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · Coherent METAR panel-to-Host transport

**本轮实现目标**：在不猜测 WIP METAR listener schema 的前提下，先建立官方 CommBus API 支持的传输层和 Host 校验边界。

**新增代码**
- `sdk/coherent_metar.hpp` / `sdk/coherent_metar_test.cpp`：单包长度、包序号、空内容与 NUL 校验；多包事件直接拒绝，避免不同发送者的分片被错误拼接。
- `sdk/bridge.cpp`：订阅 `ChineseAiAtc.Metar.Result.v1`，接收 CommBus 事件并转为独立 JSONL 消息；订阅失败不影响原有遥测。
- `panel/coherent-metar-result-adapter.mjs`：版本化 envelope、GUID/机场代码/ASCII 校验、串行发送和大小限制；provider 调用与 rawReport 提取作为依赖注入。
- `CoherentMetarMessageParser.cs`：Host 校验 exact schema、请求 ID、机场标识、原始 METAR 语法和站点匹配。
- `LiveAirportBridgeHost`：暴露带接收时间的 `LatestMetar`，并抑制重复 requestId。
- 新增 C++、Node、C# parser 和 Host 集成测试及 CI 步骤。

**官方接口依据**：MSFS 2024 CommBus 文档说明 JS `RegisterCommBusListener().callSimConnect`、C++ `SimConnect_SubscribeToCommBusEvent`、`SIMCONNECT_RECV_ID_COMM_BUS` 和 `SIMCONNECT_RECV_COMM_BUS`。但 `GET_METAR_BY_IDENT` / `GET_METAR_BY_LATLON` 所属 Coherent listener 文档仍为 Work In Progress，没有公开参数与返回结构；不允许猜测 provider schema。

**未完成/不打勾**
1. 精确提交 [.NET CI 50004940811](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50004940811) 与 [SDK portable CI 50004940829](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50004940829) 均已通过，离线回归未发现失败。
2. 使用已安装 MSFS 2024 官方 SDK 编译完整 Bridge 尚未完成。
3. MSFS 2024 实机上验证 Coherent provider 调用、返回对象和 raw report 字段尚未完成。
4. METAR 新鲜度策略、来源真实性、机场天气适用性、RVR/云底/风运行限制尚未完成。
5. 不产生 `WeatherOperationalStatus.WithinLimits`，不接入放行审核。

**下一项**：先安排官方 SDK Windows 编译检查，确认 `SIMCONNECT_RECV_COMM_BUS` / `SimConnect_SubscribeToCommBusEvent` 在目标 SDK 版本中可编译。只有取得 MSFS 2024 实机调用与返回样本后，才可实现具体的 `GET_METAR_BY_IDENT` provider。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 官方 SimConnect CommBus SDK 构建前置检查

**本轮完成**：为既有原生 Bridge 构建脚本增加官方 SDK 头文件契约检查。构建前核对 SimConnect_RequestAllFacilities、CommBus 订阅函数、接收事件 ID、接收结构、列表基类、payload 宏及其分包字段；缺失任何定义即停止，不使用替代头文件或模拟定义。

**新增文件与修改**
- sdk/build.ps1：官方头文件 CommBus 定义预检。
- sdk/build.tests.ps1：缺失 token 逐项拒绝测试；完整 fixture 到达工具链检查。
- .github/workflows/sdk-portable-tests.yml：Ubuntu 与 Windows PowerShell 前置检查回归；保留 Linux/Windows/MSVC 便携测试及扫描恢复。
- sdk/README.md：说明构建预检与验证边界。
- docs/TESTING.md：记录测试方法和精确 CI。

**提交**：[95c002b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/95c002b5b2a8af207c71f3d7334608b2cab84aa6)，只提交到原仓库 main。

**CI 证据**
- [SDK Portable CI 50008176401](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50008176401) success：portable-tests、Windows scanner-recovery、Ubuntu scanner-recovery 全部通过；SDK build preflight 在 Ubuntu 与 Windows 均通过。
- [.NET CI 50008176454](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50008176454) success：Release 构建 0 warnings / 0 errors，Core 685/685，Windows 离线 simulation-pilot 定向测试 297 项通过。

**未完成/不得打勾**
1. 尚未在安装的官方 MSFS 2024 SDK 上编译完整 sdk/bridge.cpp。
2. 尚未在 MSFS 2024 实机验证 CommBus 订阅、Coherent provider 调用、返回对象及 raw METAR 字段。
3. METAR 来源真实性、报告新鲜度生产策略、机场天气适用性、RVR/云底/风运行限制仍未完成。
4. 不产生 WeatherOperationalStatus.WithinLimits，不接入放行审核。

本轮只完成构建前置检查和跨平台离线回归，不改变 44 模块或 140 追踪项状态。MOD-01 / R01.10 继续 🔄。

**下一项**：使用安装 MSFS 2024 官方 SDK 的 Windows x64 / MSVC 环境运行 sdk/build.ps1。完整 Bridge 编译通过后，再做 MSFS 2024 实机 CommBus/provider 验证。不能用合成 fixture、portable CI 或公开文档代替官方 SDK 编译与实机样本。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · Coherent METAR Host 外层信封加固

**本轮范围**：只加固已有 panel→CommBus→Bridge→Host 传输契约，不新增产品功能编号、不扩展放行能力、不猜测 WIP Coherent provider schema。

**实现**：Host 对 `coherentMetar` Bridge→Host JSONL 行增加独立 outer-envelope exact-schema 检查，必须且只能包含 `type`、`source`、`payload` 三个字段。inner payload 仍由既有 CoherentMetarMessageParser 完整校验。新增真实子进程管道回归，覆盖额外外层字段拒绝，以及同一 requestId 携带不同报告内容的重放不能覆盖第一条观测。

**安全边界**：有限进程内 requestId 缓存只提供重放抑制，不是发送者身份认证。LatestMetar 仍只是解析后观测，不证明 METAR 来源真实性、新鲜度、机场运行适用性或放行条件；不接入生产许可门。

**精确验收**：代码提交 [d19104a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d19104a9ef12597b3ecfcb586e6a969fa7db28bf) 的 [.NET CI 50012527112](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50012527112) 成功。Release 构建 0 warnings / 0 errors；Ubuntu Core 687/687；Windows LiveAirportBridgeHostTests 24/24；完整 Windows simulation-pilot job 成功。

**验收边界**：离线外层信封和重放回归通过，不代表发送者身份认证，也不代表官方 SDK 原生 Bridge 编译或真实 Coherent provider 已验证。MOD-01 / R01.10 继续 🔄；44 模块与 140 追踪项统计不变。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · CommBus 原生接收边界保护

**实现**：Bridge 接收 CommBus 事件时，先检查 `size > offsetof(SIMCONNECT_RECV_COMM_BUS, rgData)`，再读取事件 ID 和分包元数据。payload 从整个接收包的有界 `string_view` 中解析，NUL 结束符必须位于实际收到的字节范围内。移除了通过 payload 指针与 packet base 相减推导偏移的旧方式。

**回归**：新增 portable C++ 测试覆盖完整包、头部截断、偏移越界、无 NUL、空内容、超长内容和无效分包序号。代码提交 [6b7c31e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6b7c31e662a43924e9c98ffca6394fd9e10a3e56) 的 [.NET CI 50013673041](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50013673041) 与 [SDK portable CI 50013672884](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50013672884) 均成功，包含 Linux GCC、Windows/MSVC x64、完整 Windows 离线 simulation-pilot 和双平台扫描恢复回归。

**边界**：本轮只验证便携接收边界 helper 和源代码改动；不等于完整官方 SDK Bridge 编译，不等于 MSFS 2024 实机接收。MOD-01 / R01.10 继续 🔄，44 模块和 140 追踪项统计不变。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · CommBus 原生接收边界保护 — CI 验收

代码提交 [6b7c31e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6b7c31e662a43924e9c98ffca6394fd9e10a3e56) 已通过：
- [.NET CI 50013673041](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50013673041)：Core 构建/测试和完整 Windows 离线 simulation-pilot job 成功。
- [SDK portable CI 50013672884](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50013672884)：Linux GCC/Node、Windows/MSVC x64 便携 C++、Linux/Windows scanner-recovery 全部成功。

本轮便携接收边界 helper 和离线回归通过。完整官方 SDK Bridge 原生编译、MSFS 2024 实机 CommBus/provider 验证仍未完成；MOD-01 / R01.10 继续 🔄。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · METAR 解析矛盾与分数边界加固

**实现**：CAVOK 与单独能见度/RVR 组冲突时拒绝，覆盖先后两种 token 顺序。英里分数只接受正真分数，避免把分母为零、零分子、假分数或超大数字错误换算成可用能见度。非法能见度组留在 `UnparsedTokens`，不猜测修复。

**回归**：新增 CAVOK 顺序冲突、CAVOK+RVR、假分数/零分数/溢出等离线测试。合法混合分数和原有解析能力保留。

**精确验收**：代码提交 [7c91a5a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7c91a5a7d581983b3103ccb38b5c68dc348fc9b1) 的 [.NET CI 50015976842](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50015976842) 成功：Linux Core 690/690、Windows METAR parser 36/36、完整 Windows offline simulation-pilot job 成功，0 失败、0 跳过。

**边界**：此项只属于 R01.10 parser 离线加固，不定义运行气象标准，不建立 Coherent 来源真实性，不接生产天气证据，不签发许可。官方 SDK Bridge 编译和 MSFS 2024 实机验证仍单独待办。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · ICAO RVR 趋势后缀兼容

**实现**：RVR parser 同时接受 ICAO/WMO 公制组末尾直接附加 U/D/N 的形式，以及已有美制 FT 后斜杠趋势形式。新增公制可变 RVR 的直接 D 后缀回归；原有 slash-trend/no-trend 测试保留。

**精确验收**：代码提交 [6535bce](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6535bce9f69659ae7de61eae7ac239d7abd152a5) 的 [.NET CI 50016864402](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50016864402) 成功：Linux Core 691/691、Windows METAR parser 37/37、完整 Windows offline simulation-pilot job 成功，0 失败、0 跳过。

**边界**：仅解析 METAR 报告中的 RVR 观测格式，不定义跑道运行标准，不接入生产天气许可。完整官方 SDK Bridge 编译和 MSFS 2024 实机验证仍单独待办。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · METAR RVR 跑道编号边界校验

**实现**：RVR parser 仅接受 01–36 跑道编号及可选 L/C/R 标识。无效编号/标识不被转成 RVR 数值，原始 token 留在 UnparsedTokens。新增 R00/R37/R99/R27X 拒绝回归，以及 01、36 边界有效回归。

**精确验收**：[.NET CI 50019553470](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50019553470) passed for [a41715b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a41715bdff1c997e66318f21463d92c549a03842): Linux Release/Core 693/693; Windows METAR parser 39/39; full Windows offline simulation-pilot job succeeded; 0 failures and 0 skipped tests.

**边界**：语法有效不代表该跑道在机场设施中存在；尚未建立 RVR 与经审核机场跑道设施的唯一匹配，也不计算运行最低标准。生产天气证据、官方 SDK 完整编译及 MSFS 2024 实机验证仍待完成。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 精确跑道 RVR 观测资格核验

**实现**：新增独立 RVR observation evaluator，要求显式新鲜度策略、规范机场 ICAO、有效跑道编号、METAR station 与目标机场精确一致，以及恰好一条请求跑道 RVR 组。报告过期/未来/日期无效、机场不匹配、跑道组缺失/重复或输入无效均返回 Unknown，不泄漏不确定的 RVR 值。

**回归**：新增 8 项离线测试，覆盖成功提取、机场错配、过期、未来、缺少对应跑道、重复跑道组、非法机场/跑道/策略和非法报告时间。

**精确验收**：[.NET CI 50022132055](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50022132055) passed for [8d4e86a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/8d4e86a4c4060354cc660f37a4323c27bd566e96): Linux Release/Core 701/701; Windows METAR parser 39/39; Windows runway-specific RVR evaluator 8/8; full Windows offline simulation-pilot job succeeded. Zero failures and zero skipped tests.

**边界**：不验证 Coherent sender/source 真实性，不验证跑道存在于审核设施批次，不计算运行最低标准，不产生 WithinLimits，不连接放行门。官方 SDK 完整编译和 MSFS 实机验证仍待完成。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · RVR 与审核机场跑道设施绑定

**实现**：新增设施绑定层，先从当前 LiveAirportFacilityReceiver 获取仍有效且与站外 LiveAirportEvidence 一致的完整设施批次，再核验跑道列表，要求目标跑道端只对应一个物理跑道设施记录，最后才读取该机场 METAR 的唯一 RVR 组。

**回归**：新增 7 项离线测试，覆盖成功绑定、跑道不存在、重复物理跑道身份、receiver 证据撤销、机场站点错配、RVR 缺失、非法跑道和不完整设施批次。

**精确验收**：[.NET CI 50024312019](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50024312019) passed for [61670bd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/61670bdc24c90da9ced7c6794d488ad0769e08cf): Linux Release/Core 708/708; Windows METAR parser 39/39; Windows runway RVR evaluator 8/8; Windows reviewed-facility RVR binding 7/7; full Windows offline simulation-pilot job succeeded. Zero failures and zero skipped tests.

**边界**：设施身份/场景/进程/批次校验由现有 receiver 提供；本层不认证 METAR 来源，不判断跑道运行开放状态，不计算运行最低标准，不产生 WithinLimits，不接放行门。


## 2026-12-17 · CI 成本优化交接

- 仍使用原私有仓库 lzsg158/Chinese-AI-ATC-Pro、唯一 main 分支；未迁移仓库、未购买服务器、未接入第三方 CI。
- .github/workflows/dotnet.yml：Markdown/docs-only 变更跳过 .NET 工作流；普通代码提交保留 Linux 全量 Core/机场工具测试；Windows 作业仅在 PR、手动运行或 main 提交说明含 [windows-test] 时执行。
- .github/workflows/sdk-portable-tests.yml：保留现有 SDK/Panel 路径过滤；这些路径变更仍执行 Linux 与 Windows 矩阵测试，并使用并发取消和 10 分钟超时。
- 两个工作流均使用 workflow/ref 并发组取消过时运行，并设置作业超时。
- **验收纪律**：.NET 功能最终验收提交必须在 commit message 中加入 [windows-test]；确认 Windows job 通过后才可标记兼容性测试通过。SDK/Panel 变更仍自动执行 Windows 矩阵。普通提交即使 Linux 通过也不能打勾。
- **费用纪律**：Pro 包含额度有限，不能称为无限免费。账户持有人需在 Billing 设置 Actions $0 额外预算/停止使用；额度用尽时 CI 暂停，禁止继续产生额外费用。
- 本次策略变更后的 GitHub Actions run 结果待确认；确认前不得宣称配置验收通过。

**下一步**：检查本次配置提交触发的 Linux/SDK CI；若通过，再以文档专用提交记录准确的 run ID 和结果。后续每个 .NET 功能验收提交按上述 [windows-test] 规则触发 Windows 回归；SDK/Panel 变更按路径过滤自动触发完整矩阵。

## 2026-12-17 · CircleCI Free 替代构建环境交接（待首次授权/实跑）

- 继续使用原私有仓库 lzsg158/Chinese-AI-ATC-Pro 和唯一 main；没有仓库迁移、分支创建、公开源码或服务器采购。
- 已新增 .circleci/config.yml，包含 Linux .NET/Core 与机场映射/航线测试、Linux Node/C++ SDK 测试，以及 Windows .NET 兼容性、MSVC C++、PowerShell 扫描器测试。
- Windows 作业只在 main commit subject 含 [windows-test] 或手动 pipeline 参数 run_windows_acceptance=true 时执行；普通提交运行 Linux 两项测试。
- CircleCI Free 官方额度：30,000 credits/月、5 活跃用户、无需信用卡；Linux Docker medium 10 credits/min，Windows medium 40 credits/min。额度用尽时 Free 计划会阻止构建，不自动产生超额费用。额度/费率以官方页面为准。
- **当前未完成**：用户尚未通过现有 GitHub 身份授权 CircleCI 访问私有仓库，故 config 尚未被 CircleCI 解析或实际执行。不能将 CircleCI 说成已接通或 CI 已通过。
- 首次接通后必须检查 Linux 两项 job；再使用带 [windows-test] 的验收提交或参数 run_windows_acceptance=true 验证 Windows job。所有既有五项验收规则继续有效。
- GitHub Actions 的 $0 预算/停止开关保持不变；不得为了绕过预算而恢复超额计费。

**下一步**：完成一次 CircleCI ↔ GitHub 私有仓库授权后，触发 main pipeline，修复 config/环境问题，取得真实 Linux 与 Windows 运行记录，再更新本文件及 TESTING/DEVELOPMENT_STATUS。


## 2026-12-17 · CircleCI Free 替代构建环境交接（待首次授权/实跑）

- 继续使用原私有仓库 lzsg158/Chinese-AI-ATC-Pro 和唯一 main；没有仓库迁移、分支创建、公开源码或服务器采购。
- 已新增 .circleci/config.yml，包含 Linux .NET/Core 与机场映射/航线 CLI 测试、Linux Node/C++ SDK 测试，以及 Windows .NET 兼容性、MSVC C++、PowerShell 扫描器测试。
- Windows 作业只在 main commit subject 含 [windows-test] 或手动 pipeline 参数 run_windows_acceptance=true 时执行；普通提交运行 Linux 两项测试。
- CircleCI Free 官方额度：30,000 credits/月、5 活跃用户、无需信用卡；Linux Docker medium 10 credits/min，Windows medium 40 credits/min。额度用尽时 Free 计划会阻止构建，不自动产生超额费用。额度/费率以官方页面为准。
- **当前未完成**：用户尚未通过现有 GitHub 身份授权 CircleCI 访问私有仓库，故 config 尚未被 CircleCI 解析或实际执行。不能将 CircleCI 说成已接通或 CI 已通过。
- 首次接通后必须检查 Linux 两项 job；再使用带 [windows-test] 的验收提交或参数 run_windows_acceptance=true 验证 Windows job。所有既有五项验收规则继续有效。
- GitHub Actions 的 $0 预算/停止开关保持不变；不得为了绕过预算而恢复超额计费。

**下一步**：完成一次 CircleCI ↔ GitHub 私有仓库授权后，触发 main pipeline，修复 config/环境问题，取得真实 Linux 与 Windows 运行记录，再更新本文件及 TESTING/DEVELOPMENT_STATUS。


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


## 2026-12-17 · V2 阶段三最新进度快照（与开发状态统计对齐）

**当前阶段：V2 阶段三正式开发中，未完成。**

### 正式清单统计
- 44 个模块：☑️ 0 完成、🔄 9 开发中、⚠️ 1 待处理、☐ 34 未开始。
- 140 个追踪项：☑️ 0 完成、🔄 30 开发中、⚠️ 1 待处理、☐ 109 未开始。
- 开发中模块：MOD-01、MOD-02、MOD-03、MOD-05、MOD-09、MOD-11、MOD-13、MOD-18、MOD-44。
- 待处理模块：MOD-19（R03.04 实际 COM 主备频率读写、交换和机模兼容验证）。
- 以上为正式产品验收清单状态，不代表已写代码数量；已通过的工程子任务和离线测试不提前计为产品模块完成。

### 已有部分离线实现（均未使所属模块完成）
- MOD-01：R01.09 本地 JSONL 事件持久化、通话/复诵历史查询、搜索与导出；R01.10 fail-closed 许可审核门、AtcSession 审计接线、证据新鲜度校验，以及交通投影、跑道占用观测、机场邻近天气、METAR/SPECI 解析与 RVR-设施绑定等离线组件。
- MOD-02：270 个候选机场身份目录及扫描/映射/覆盖工具；MSFS 2024 实机设施/地景匹配仍为 0/270。
- MOD-03：原创频率数据模型和校验基础；全国正式机场频率尚未分配。
- MOD-05：七类席位的中文管制话术与 Core 流程基础；逐机场席位配置未完成。
- MOD-09：实时设施接收/Bridge 进程适配和离线滑行路线规划基础；官方 SDK 原生构建与 MSFS 实机读取待验，地图界面、绿色箭头/HUD 未完成。
- MOD-11：机位证据离线核对；真实地景廊桥/远机位状态待验。
- MOD-13：R06.02 手动飞行计划离线草稿、审阅和整版替换基础；完整桌面交互、真实导航数据和兼容性待验。
- MOD-18：自动、手动、按键/PTT 复诵的 Core 文本调度与核对基础；实际 TTS 播放和全局音频调度未完成。
- MOD-44：需求编号、交接与进度管理持续维护。

### 最近一次 CI 结果
- CircleCI commit `ffbad8a103957eb0d0c2d199120795c0473d513e`：Linux SDK、Linux .NET、Windows acceptance 三项均 success。
- 该结果证明相应构建/测试作业通过，不代表全部产品模块、官方 SDK 完整实机链路或 MSFS 2024 飞行验收通过。
- CI 修复提交没有修改 ATC 产品功能源代码。

### 尚未跨越的主要验收门
- 官方 MSFS 2024 SDK 下完整 Bridge 原生构建与实机 CommBus/Coherent METAR provider 行为验证。
- 生产可信交通、跑道、机场天气证据提供器及许可门的完整运行时接线。
- 270 个机场设施/地景实机映射仍 0/270。
- 全国原创机场频率、城市终端/ACC 网络和逐段交接正式数据仍未完成。
- COM 实际主备读写、机模兼容、STT/TTS 真实音频、雷达/地图/HUD、飞行记录与分析、统一安装程序均未完成最终验收。
- 固定八条试飞路线已由用户取消；实机测试使用用户在 MSFS 中自行选择的航线，不再统计旧 B01 的 0/8。

### 下一项开发顺序
继续 MOD-01 / R01.10 既有任务：先用官方 SDK Windows x64/MSVC 环境执行 `sdk/build.ps1` 完整 Bridge 原生构建，再在 MSFS 2024 实机验证 CommBus 订阅和 Coherent METAR provider 的真实参数/返回；未验证来源前不得将 METAR/RVR 转为生产放行证据。若实机环境暂不可用，保持相应门槛为待验，不用合成数据冒充实机结果。

## 2026-12-17 · R01.10 Coherent METAR lifecycle follow-up

**Implemented:** `LiveAirportBridgeHost` now clears `LatestMetar` on simulator telemetry staleness and on every higher Bridge telemetry generation. Added real child-process pipe regressions for both invalidation paths. This prevents a report from a prior flight/reposition generation from remaining cached as the current Host observation.

**Acceptance boundary:** offline Host lifecycle hardening only. The Coherent provider remains injected because `GET_METAR_BY_IDENT` parameter/return schema has not been verified in a live MSFS 2024 session. No sender authenticity, operational weather minima or production clearance evidence is claimed. Formal module counts remain unchanged.

**Next:** continue the existing R01.10 sequence with official MSFS 2024 SDK Windows x64/MSVC Bridge build and live CommBus/Coherent provider verification when that environment is available. Do not replace this gate with portable tests.

## 2026-12-17 · R01.10 Coherent METAR provider timeout hardening

**Implemented:** the injected Coherent METAR source adapter now bounds provider wait time (10-second default; configurable 1–60 seconds). Timeout and provider rejection propagate without publishing a result; a late provider result after timeout is discarded. Added Node tests for defaults/range, never-resolving provider, late result and provider rejection.

**Code commit:** `32594e5536f2f0bbc29b4b1987bb124e990941d2`.

**CI at handoff:** CircleCI Linux SDK and Linux .NET passed; Windows acceptance was pending at the last poll. GitHub Actions fallback jobs had no executed steps and are not acceptance evidence.

**Limitations:** this is an adapter contract, not a concrete GET_METAR_BY_IDENT implementation. The official listener schema remains WIP. Timeout is a project guardrail, not an MSFS API timing guarantee; it does not forcibly cancel a provider that ignores cancellation. No real MSFS data or production weather evidence is claimed. Formal module/task counts do not change.

**Next:** continue R01.10 in order with the official MSFS 2024 SDK x64 native Bridge build and live CommBus/Coherent provider verification when that SDK/runtime is available. Portable CI remains separate from that acceptance gate.

## 2026-12-17 · R01.10 provider timeout · final CI result

The source-adapter timeout change is committed at `32594e5536f2f0bbc29b4b1987bb124e990941d2`. Exact-commit CircleCI status is now **success** for all three jobs: Linux SDK, Linux .NET and Windows acceptance. The Linux SDK job includes the Node adapter tests.

The follow-up documentation-only commits on main record this result. This is an offline adapter/CI pass only; it does not complete the official SDK native Bridge build or live MSFS 2024 CommBus/Coherent provider verification.

## 2026-12-17 · R01.10 official SDK build preflight hardening

**Implemented:** build preflight now checks the MSVC x64 target architecture before looking for `cl.exe`. The PowerShell test suite covers missing SDK root, missing official header/library, each required API/CommBus symbol, wrong target architecture, and the missing-compiler gate.

**Code commit:** `1d62a4244cc26cacb5fc04c4715a7f1397f5fe3c`.

**CI at handoff:** CircleCI Linux SDK passed; Linux .NET and Windows acceptance were pending at the latest poll.

**Acceptance boundary:** the SDK fixture tests validate preflight behavior only. They do not compile the native Bridge against the official SDK, verify its ABI, or connect to MSFS 2024. Keep the native build/live simulator gate open. Formal module/task counts remain unchanged.


<a id="r0110-official-sdk-native-build"></a>
## 2026-12-17 · R01.10 official SDK native Bridge CircleCI build

Current main before this change: d76a751d3c99ddeb995fc920ec756fd8e9723c93.

- GitHub Actions native-build run 50059723565 failed before any job step started; its job step list was empty and no logs were available. This is not a native compiler failure because the compile step never ran. The GitHub Actions fallback jobs on the same commit also failed before steps.
- CircleCI Linux SDK and Linux .NET checks passed on d76a751d3c99ddeb995fc920ec756fd8e9723c93.
- Moved the official SDK download/install/native build into the existing CircleCI windows-acceptance job, which has previously passed its MSVC x64 acceptance checks. The job now downloads the Core installer from the official MSFS 2024 SDK manifest, validates the MSI signature, installs the SDK on the temporary Windows runner and runs sdk/build.ps1.
- Artifact storage was configured for the native build output, but artifact availability from the failing 834e4a9 run has not been independently verified.
- The exact 834e4a9 Windows acceptance run failed in the native-build step. The screenshot shows only the wrapper exception; the root cause is unknown. Do not mark native compile/link complete.
- Even after a successful native build, live MSFS 2024 SimConnect connection, CommBus delivery and Coherent METAR provider schema remain unverified until a real simulator session is available.
- Formal counts remain unchanged: 44 modules = 0 complete / 9 in development / 1 pending / 34 not started; 140 tracked items = 0 complete / 30 in development / 1 pending / 109 not started.


## 2026-12-17 · R01.10 Windows native-build diagnostic follow-up

- Base main: 834e4a9fd1b3b670ccf7b455b86e942cb5a99d45.
- The CircleCI screenshot confirms only the final wrapper-level error. It does not reveal the underlying SDK/install/compiler exception.
- The current change adds stage-by-stage diagnostics and persists native-build.transcript.log, build-report.json, failure-details.txt, installer log, and native stdout/stderr logs under sdk/out/ci-native.
- The CircleCI build now invokes the script directly in its existing PowerShell shell, preserving the original exception instead of hiding it behind a child powershell.exe exit code.
- The run step uses CircleCI teardown to upload evidence on failure, cancellation or timeout.
- Exact diagnostic commit `da4feae03a0426504b2869867634cb815d4b0f5f`: Linux SDK and Linux .NET passed; Windows Acceptance failed. The GitHub status only reports `Job failed` and does not disclose the failed step or original exception.
- CircleCI's supplied failure-report command is `circleci run get 0d36b510-3c21-424f-8a0c-13cc2befd9e3 --failure-report`. Inspect that report and the job artifacts (`failure-details.txt`, `build-report.json`, transcript, installer log, native stdout/stderr) before changing SDK/build code.
- GitHub Actions run `50064997349` on the same code commit also ended with empty job-step lists and no downloadable logs; it did not provide an alternate compiler result.
- Do not infer that the new diagnostic script ran successfully or that the compiler was reached. The exact failure stage is still unknown.
- Acceptance boundary: official SDK compile/link must pass first; live MSFS 2024 SimConnect/CommBus/Coherent runtime validation remains separate and pending.


## 2026-12-17 · R01.10 Windows native-build stage separation follow-up

- Base main: d361a494bb91f1674d4df9984f2c7c63b7cccb97.
- The user's CircleCI screenshot for the diagnostic Windows run shows the native-build wrapper error with child exit code 1. The script line that emits this text runs after Start-Process returns a nonzero exit code. This confirms the native command wrapper was invoked; it does not prove that cl.exe ran because the batch wrapper previously mapped both VsDevCmd and sdk/build.ps1 failures to exit code 1.
- The current change separates those paths: batch exit 11 = Visual Studio x64 environment initialization; batch exit 21 = sdk/build.ps1. The SDK script emits named stage markers through compiler discovery and compile/link.
- build-report.json and failure-details.txt now record native command stage, MSVC environment exit code, SDK build exit code, and the last SDK_BUILD_STAGE marker. stdout/stderr logs remain captured as artifacts.
- PowerShell fixture tests verify the stage markers for SDK root/files, SimConnect API, CommBus API, architecture, and compiler discovery.
- Next: inspect the exact new CircleCI Windows job. If it fails, its report now identifies whether failure occurred in VsDevCmd, SDK preflight/compiler discovery, or compile/link. Apply only the matching targeted fix.
- Acceptance boundary remains unchanged: a successful official SDK compile/link is required before accepting R01.10 native build; live MSFS 2024 SimConnect/CommBus/Coherent runtime validation remains a separate pending gate.


## 2026-12-17 · R01.10 Windows stage diagnostics — clean parser follow-up

- The user's screenshot of the previous Windows run shows the native command wrapper returned exit code 1. That result alone does not distinguish VsDevCmd initialization from sdk/build.ps1 failure.
- The diagnostic script is rebuilt from the last known-good version rather than layering another patch over the malformed intermediate parser. It now uses line-based marker extraction and report schema version 2.
- Wrapper exit 11 means Visual Studio x64 environment initialization failed; exit 21 means sdk/build.ps1 failed. SDK_BUILD_STAGE then identifies SDK validation, compiler discovery, or compile/link.
- Exact main commit containing this clean parser must pass CircleCI before its report is treated as valid. No official SDK compile/link acceptance is claimed yet.
- Continue from the exact latest main commit; inspect the new Windows job and make only the fix indicated by its stage report.


## 2026-12-17 · R01.10 exact-commit CI poll — b1af803

- Latest code commit: b1af803158a877d74c6e413d427e59721e9662ad. The native build script was rebuilt from the last known-good diagnostic version; no repeated parser block remains (verified by repository read-back, 287 lines).
- CircleCI Linux SDK passed, including SDK build preflight stage-marker assertions.
- Linux .NET and Windows acceptance were pending at the latest poll. Windows job: https://app.circleci.com/workflow/f5abb7bf-7083-4abd-a63f-1546d1af2159/job/5b0ee8ce-9a23-488c-b6af-60694ceb158f
- GitHub Actions fallback run 50071302586 returned failed jobs with null step lists and no logs; treat it as runner/workflow-start failure, not a compiler result.
- Do not mark official SDK compile/link complete until CircleCI Windows acceptance passes. Live MSFS 2024 runtime validation remains a separate pending gate.
- Latest status snapshot: ci/circleci: linux-dotnet: pending; ci/circleci: windows-acceptance: pending; ci/circleci: linux-sdk: success.


## 2026-12-17 · R01.10 current handoff — Windows failure requires authenticated logs

- Current main before this handoff: `4606e4c1e37c1de84839739daa14eeef7a770139`.
- Latest diagnostic code commit: `b1af803158a877d74c6e413d427e59721e9662ad`.
- Exact CircleCI result: Linux SDK PASS; Linux .NET PASS; Windows Acceptance FAIL. Workflow `f5abb7bf-7083-4abd-a63f-1546d1af2159`; failed Windows job `5b0ee8ce-9a23-488c-b6af-60694ceb158f`.
- The screenshot/job-level exit code 1 does not identify the failed step. The Windows job includes several steps before native Bridge compile/link; do not assume the compiler was reached.
- Current ChatGPT GitHub connection can read repository files and GitHub commit statuses, but cannot read authenticated CircleCI job logs/artifacts. No CircleCI connector/MCP is currently available in this session. Do not ask the user to paste secrets or an API token into chat.
- Do not make another speculative source change or trigger another Windows run until the exact failed step and first underlying error are available. Retrieve CircleCI's authenticated failure report and the uploaded `sdk/out/ci-native` artifacts through an authorized CircleCI connection; then fix only the demonstrated cause.
- R01.10 remains 🔄. Official SDK native compile/link is not accepted; live MSFS 2024 SimConnect/CommBus/Coherent validation remains pending and separate.
- No task/module checkbox or formal progress count changes in this handoff.


## 2026-12-17 · R01.10 handoff — artifacts uploaded, contents still required

- Current main before this documentation recovery: `cff619f62c8383cfd5deaf256f6afdea494fd771`.
- The user-provided screenshot confirms the red failed step **Build native Bridge against official MSFS 2024 SDK**, duration 1m16s, Windows job `5b0ee8ce-9a23-488c-b6af-60694ceb158f`.
- The user then uploaded a CircleCI log excerpt confirming all six diagnostics were successfully uploaded to artifact destination `msfs2024-official-sdk-native-bridge`: `failure-details.txt` (1.6 KB), `build-report.json` (1.8 KB), `native-build.stdout.log` (3.2 KB), `native-build.stderr.log` (445 B), `native-build.transcript.log` (13 KB), and `sdk-install.log` (6.1 MB).
- The uploaded text is only the artifact upload summary; it does not include file contents. Root cause remains unconfirmed.
- Next action: retrieve and attach only `failure-details.txt` first (small, 1.6 KB). If that is insufficient, retrieve `build-report.json` (1.8 KB), then targeted stdout/stderr or installer log sections. Do not ask for another screenshot or any credentials/token.
- No speculative source edit or retry. Fix only the demonstrated failure, then rerun and verify the exact commit. R01.10 remains 🔄; live MSFS 2024 runtime validation is a separate later gate.

## 2026-12-17 · R01.10 handoff — MSVC reached compile/link and failed

- User supplied failure-details.txt from CircleCI Windows job 5b0ee8ce-9a23-488c-b6af-60694ceb158f.
- Confirmed fields: FAILURE_STAGE=sdk_compile_and_link; NATIVE_COMMAND_STAGE=run_sdk_build; MSVC_ENV_EXIT_CODE=0; SDK_BUILD_EXIT_CODE=1; SDK_BUILD_STAGE=compile_and_link.
- Interpretation: the official SDK preflight and MSVC x64 environment setup passed. sdk/build.ps1 reached the compile_and_link stage and invoked cl.exe; the build command returned exit code 1. Do not continue investigating SDK installation or VsDevCmd initialization for this run.
- Remaining evidence needed: native-build.stderr.log (445 B) first; native-build.stdout.log (3.2 KB) if stderr is not enough. The current report does not name the C++ source line, missing symbol, header, or library.
- Do not patch speculatively. Identify the first compiler/linker diagnostic, make the smallest targeted correction, run local/static tests available, then rerun Windows acceptance on the exact commit.
- R01.10 remains 🔄; successful native executable/hash and live MSFS 2024 runtime verification are still required separately.

## 2026-12-17 · R01.10 handoff — cl.exe exit code 2 received

- User provided native-build.stderr.log content: "MSVC native bridge compile/link failed: 2", raised from sdk/build.ps1 line 66.
- Confirmed from the paired failure-details.txt: failure stage sdk_compile_and_link; command stage run_sdk_build; MSVC environment exit code 0; PowerShell SDK build exit code 1; SDK build stage compile_and_link.
- sdk/build.ps1 line 65 invokes cl.exe with sdk/bridge.cpp, official SimConnect include/library, and Windows libraries. Line 66 throws the wrapper error if $LASTEXITCODE is nonzero. Thus cl.exe returned 2, but this message is not the actual compiler diagnostic.
- Required next evidence is native-build.stdout.log (3.2 KB), which should contain cl.exe's compiler/linker output. Do not guess what exit code 2 means or patch source based only on the wrapper exception.
- The current session's web reader cannot access the CircleCI artifact host. If direct artifact opening is possible in the user's browser, use: https://output.circle-artifacts.com/output/job/5b0ee8ce-9a23-488c-b6af-60694ceb158f/artifacts/0/msfs2024-official-sdk-native-bridge/native-build.stdout.log . The user can paste the text; no screenshot or token needed.
- R01.10 remains 🔄; native compile/link and live MSFS 2024 validation are not accepted.


## 2026-12-18 · R01.10 handoff — exact C2039 root cause fixed

- User supplied native-build.stdout.log. It identifies exactly two compiler errors:
  - sdk/bridge.cpp:568: Batch has no member enumerationComplete.
  - sdk/bridge.cpp:863: Batch has no member enumerationComplete.
- sdk/traffic.hpp defines Batch::enumeration_complete() at line 170. sdk/bridge.cpp already uses this correct spelling at line 819; this is a simple inconsistent method-name typo, not an SDK/API or linker incompatibility.
- Source fix on main: both incorrect calls changed to trafficBatch.enumeration_complete(). No new Batch member, no SimConnect changes, no behavior change.
- Existing sdk/traffic_test.cpp tests the declared method and the relevant batch completion states.
- Next: inspect exact commit CI. Require portable tests and Windows official SDK compile/link to pass, and verify YunjiSimConnect.exe plus SHA-256. Only then may the native compile/link subtask be accepted. Live MSFS 2024 SimConnect/CommBus/Coherent runtime validation remains a separate pending gate.


## 2026-12-18 · R01.10 handoff — trigger Windows acceptance after source fix

- Corrected source commit: 34420b4b1eb6a4162b409b6a63aa1c13e460a150 (two trafficBatch.enumerationComplete() calls changed to enumeration_complete()).
- CircleCI config only schedules windows-acceptance when the commit subject contains [windows-test] or the pipeline parameter is explicitly enabled. The source-fix commit omitted this token; its initial status showed only linux-dotnet and linux-sdk pending.
- This follow-up documentation-only commit adds [windows-test] to its commit subject, triggering the Windows official SDK compile/link against the corrected main tree.
- Do not interpret the trigger commit as a pass. Check exact-commit Windows result and build-report.json for nativeBuildStatus=passed, YunjiSimConnect.exe, and SHA-256 before accepting the native build. Live MSFS runtime validation remains separate.


## 2026-12-18 · R01.10 最新交接 — 官方 SDK 原生 Bridge 编译已通过

**当前阶段：V2 阶段三正式开发中。当前主线任务仍属于 MOD-01 / R01.10；本次只更新验收记录，不开启清单外任务。**

### 最新 main 与精确 CI

- 本轮开始时 main HEAD：`06727c7a8245ce327d49ff181f2e4723ee107086`。
- 源码修复提交：`34420b4b1eb6a4162b409b6a63aa1c13e460a150`，修复 `sdk/bridge.cpp` 两处 `enumerationComplete()` 拼写错误，统一调用 `Batch::enumeration_complete()`。
- 验收提交：`06727c7a8245ce327d49ff181f2e4723ee107086`，提交标题带 `[windows-test]`，触发官方 Windows 验收。
- CircleCI workflow：<https://app.circleci.com/workflow/7d3fc362-368f-4418-bfbd-bb6d38c2a404>
  - Linux SDK：success
  - Linux .NET：success
  - Windows Acceptance：success
- Windows Acceptance 包含官方 SDK 下载、MSI 签名验证、安装、MSVC x64 初始化、`sdk/build.ps1` 官方 SimConnect/CommBus 头文件检查、`bridge.cpp` 编译/链接，以及生成文件存在性和 SHA-256 计算检查。成功路径写入 `build-report.json` 并输出 `YunjiSimConnect.exe`。
- 结论：**官方 MSFS 2024 SDK Bridge 原生编译/链接子任务通过**。CI job 与脚本成功路径共同证明构建门通过；artifact 文件本身未能通过当前读取器打开，因此不要编造具体 SHA-256 值。

### 尚未通过的验收门

- R01.10 整体仍为 🔄，不得打勾。
- 未运行真实 MSFS 2024：SimConnect 连接/重连与遥测、CommBus 事件订阅和真实收发、Coherent `GET_METAR_BY_IDENT` provider 参数/返回 schema 均待实机核验。
- METAR parser、RVR 解析/设施绑定和 Coherent transport 目前只证明离线解析、消息契约和 Host 接收边界；不能据此生成生产天气放行证据。
- 机场设施/地景实机匹配仍为 0/270；正式全国原创机场频率和城市终端/ACC 数据仍未建立。
- 用户已取消固定八条试飞路线；实机测试使用用户在 MSFS 内自行选择的任意航线，不恢复旧 B01 0/8 统计。

### 正式清单统计（本次不变）

- 44 个模块：☑️ 0 完成、🔄 9 开发中、⚠️ 1 待处理、☐ 34 未开始。
- 140 个追踪项：☑️ 0 完成、🔄 30 开发中、⚠️ 1 待处理、☐ 109 未开始。
- 开发中模块：MOD-01、MOD-02、MOD-03、MOD-05、MOD-09、MOD-11、MOD-13、MOD-18、MOD-44。
- 待处理模块：MOD-19（R03.04 实际 COM 主备频率读写、交换和机模兼容验证）。

### 下一项原清单工作

在真实 Windows + MSFS 2024 环境中完成 R01.10 的运行时验收：先验证 Bridge 连接/重连和真实遥测，再验证 CommBus 订阅/收发及 Coherent METAR provider 的真实参数、返回和生命周期。缺少实机环境时保留阻塞状态；不得以云端 CI、mock、fixture 或静态文档替代。无需用户截图或手动复制构建日志。

本轮没有新增任务编号，没有改动产品代码、频率数据或模块完成状态。后续窗口必须先读本节及 main 最新状态，再按用户安排继续。


## 2026-12-18 · R01.10 最新交接 — Bridge 进程监督实现

**当前阶段：V2 阶段三正式开发。当前仍在 MOD-01 / R01.10；不切换模块，不把离线测试当作实机验收。**

### 本轮实现
- 新增 `ILiveAirportBridgeSession`，`LiveAirportBridgeHost` 实现该会话接口。
- 新增 `LiveAirportBridgeSupervisor`：一个时刻最多监督一个 Bridge 子进程；异常退出或启动异常后按 1/2/5/10/30/60 秒退避创建新会话。
- 每次重试必须创建新的 Host/Bridge 实例；旧会话先从当前引用移除并释放，重连期间不暴露旧 telemetry、weather、traffic 或 METAR。
- supervisor 取消时停止重试并清理自己启动的 Bridge，不关闭 MSFS。单纯 `telemetry_stale` 不立即重启，允许同一 SimConnect 会话恢复采样。
- 新增离线回归测试并加入 Windows CI。测试只证明生命周期状态机，不等于 MSFS 实机重连。

### 仍待完成的验收
- 真实 MSFS 2024 中 Bridge 首次连接、有效遥测和断线后自动重启/恢复。
- CommBus 订阅和真实事件收发。
- Coherent `GET_METAR_BY_IDENT` 的真实 listener 参数、返回对象、原始 METAR 字段、更新行为及生命周期。官方 listener 文档仍为 WIP，不允许猜测调用签名。
- 桌面 Host 尚需接入 supervisor 并向工厂提供当前场景审核状态；这不改变当前 R01.10 实机验收边界。

### 状态与下一步
- R01.10 保持 🔄；不修改 44 模块 / 140 追踪项统计和任何产品完成勾选。
- 下一步：核对本提交的 Linux SDK、Linux .NET、Windows Acceptance 精确 CI；通过后继续真实 MSFS 2024 运行时验证。实机不可用时如实保持待验。
- 当前 canonical branch 仍为 `main`，不创建分支或新仓库。



## 2026-12-18 · R01.10 最新交接 — Bridge 运行诊断入口

**当前任务仍为 V2 阶段三 / MOD-01 / R01.10。没有切换模块，没有将 CI 或离线 fixture 当作实机验收。**

### 本轮进展
- 提交 `5805d2602ab85928bb9dd011fad6fa945468a6c4` 的 CircleCI 三项检查现已全部 success：Linux SDK、Linux .NET、Windows Acceptance。
- 新增 Host `IsConnected`，单独表示 SimConnect OPEN acknowledgement；遥测 stale 不等于 SimConnect 断开，进程结束则连接状态清零。
- 修复 supervisor 测试的替代会话等待竞态。
- 新增 Demo 命令 `bridge-monitor`：以无场景授权模式启动监督器，观察 SimConnect 连接和实时遥测，记录进程重启以及收到的 weather/traffic/METAR 消息。报告自动写入 Windows LocalApplicationData 的 `ChineseAiAtcPro/diagnostics`，不需要截图或手工复制控制台日志。
- Linux .NET 和 Windows Acceptance 均新增 help 冒烟测试。

### 实机使用方式
```powershell
dotnet run --project src/ChineseAiAtc.Demo/ChineseAiAtc.Demo.csproj --configuration Release -- bridge-monitor "C:\\你的Bridge目录\\YunjiSimConnect.exe" --duration-seconds 120
```
不指定时长则持续运行，按 Ctrl+C 停止。命令只读，不写 COM、不控制飞机、不关闭 MSFS；无有效遥测时以退出码 2 结束。报告路径会在启动时显示，并写入本机 LocalApplicationData。

### 仍未完成的验收
- 在真实 MSFS 2024 中观察 OPEN acknowledgement、实时遥测、暂停/加载期间 stale 行为及进程退出后的恢复。
- 真实 CommBus 订阅和事件收发。
- Coherent `GET_METAR_BY_IDENT` provider 的 listener 参数、实际返回对象、字段、更新及生命周期。官方 listener 文档仍为 WIP，禁止猜测调用签名。
- 完整 WPF 桌面 Host 尚未建立；本轮 CLI 是临时诊断入口，不代表生产桌面集成。
- 实机不可用时，保持上述门槛待验，不虚报通过。

### 正式状态
- 44 个模块：☑️ 0、🔄 9、⚠️ 1、☐ 34。
- 140 个追踪项：☑️ 0、🔄 30、⚠️ 1、☐ 109。
- R01.10 保持 🔄；本轮不修改任何产品完成勾选。
- 下一步：本提交先通过 Linux .NET、Windows Acceptance 和全量 Core 测试；随后用诊断命令在 MSFS 2024 中采集真实运行证据。再继续 CommBus/Coherent provider 的实机验收。


## 2026-12-18 · R01.10 · Windows Bridge 免安装诊断包（本提交待 CI）

### 上一提交验收结果
- 提交 1992f7e13b03b3678f779858529a827a0f8734af 的 CircleCI 三项检查现已全部成功：Linux SDK、Linux .NET、Windows Acceptance。
- 官方 MSFS 2024 SDK x64 原生 Bridge 编译/链接门槛已通过；这仍不等于 MSFS 实机运行验收。

### 本轮新增
- 新增 tools/package_bridge_monitor.ps1：校验官方 SDK build-report 的成功状态及 Bridge SHA-256，再发布 self-contained .NET 8 win-x64 诊断程序。
- 将 YunjiSimConnect.exe、诊断程序、270 机场身份目录、机场映射账本、双击启动脚本和包清单组合为免安装 ZIP。
- 打包脚本在生成 ZIP 前检查关键文件、哈希，并实际运行打包后的 bridge-monitor --help；同时检查 ZIP 中关键入口文件存在。
- CircleCI Windows Acceptance 新增打包步骤，并上传 bridge-monitor-win-x64 artifact。该步骤必须在本提交 Windows job 成功后才算通过。

### 验收边界
- 包只包含本项目 Bridge 可执行文件和诊断程序，不包含微软 SDK 安装程序、头文件或 import library。
- 该工具只读观察，不授予机场场景、不写 COM、不控制飞机、不关闭 MSFS。
- CI 只能证明官方 SDK 编译、打包、文件校验和命令入口可运行；不能证明真实 MSFS 2024 的 SimConnect、CommBus 或 Coherent METAR provider 已工作。
- 真实 MSFS 连接/遥测、进程退出恢复、CommBus 收发及 GET_METAR_BY_IDENT provider 仍须在运行中的模拟器里验证。
- R01.10、MOD-01 保持开发中；不修改 44 模块 / 140 追踪项统计或任何产品完成勾选。

### 下一步
1. 检查本提交 Linux SDK、Linux .NET、Windows Acceptance。
2. 下载 CI artifact，核对 ZIP 内容及 manifest 中的 Bridge SHA-256。
3. 在真实 MSFS 2024 会话中运行诊断包并检查自动生成的 JSONL 证据。
4. 继续 CommBus / Coherent METAR provider 的实机验证；没有真实证据不关闭 R01.10。


## 2026-12-18 · R01.10 · Windows Bridge 打包诊断加固（本提交待 CI）

### 已知验收状态
- 上一提交 a1f600f9354fecc7d687d0621e44755d7913d6a7 的 Linux SDK 与 Linux .NET 通过，Windows Acceptance 失败。
- CircleCI 的 Windows job 页面未能提供可读取的失败日志，因此不能把失败归因于具体代码行；本提交增加可保存的 package-report、failure-details 和 transcript，以便失败时仍能下载诊断证据。

### 本轮调整
- 将自包含 .NET 8 发布改为多文件布局，避免单文件打包与 native self-extract 的额外变量；仍然不需要用户安装 .NET Runtime。
- 发布后逐项验证 apphost、managed assembly、deps/runtimeconfig、CoreCLR/hostfxr/hostpolicy 与两份机场数据。
- 改用 .NET ZipFile 创建 ZIP，并验证压缩包中每一项关键运行文件和数据路径。
- 增加分阶段 PACKAGE_STAGE、package-report.json、package-failure-details.txt、package-transcript.log；CircleCI 无论打包步骤成功或失败都会保存诊断 artifact。
- 保持 Bridge 哈希与官方 SDK build-report 一致性检查；不放宽真实 SDK 依赖，不生成模拟 Bridge。

### 验收边界
- R01.10 / MOD-01 仍在开发中。CI 只能证明 Windows 包装及程序入口可运行，不能替代真实 MSFS 2024 SimConnect/CommBus/Coherent METAR 实机验证。
- 不写 COM、不控制飞机、不自动批准机场或地景证据；不修改 44 模块 / 140 追踪项统计。

### 下一步
1. 检查本提交 Linux SDK、Linux .NET、Windows Acceptance。
2. 如 Windows 再失败，下载 bridge-monitor-package-diagnostics artifact，按 PACKAGE_FAILURE_STAGE 与 ROOT_CAUSE 精确修复。
3. 成功后下载 ZIP，核对 manifest 的 Bridge SHA-256。
4. 运行 MSFS 2024 实机诊断并收集 JSONL 证据，再继续 CommBus 与 Coherent METAR provider 验证。


## 2026-12-18 · R01.10 最新交接 — Windows 诊断包 CI 验收通过

**当前阶段：V2 阶段三；当前主线仍为 MOD-01 / R01.10。没有切换模块，也没有把 CI 结果冒充实机验收。**

### 精确提交与 CI
- main HEAD：`e2819b916f8a51f10d4d7ad193d338205ffceca0`。
- CircleCI 三项精确提交状态全部 success：`linux-sdk`、`linux-dotnet`、`windows-acceptance`。
- Windows Acceptance 成功执行官方 MSFS 2024 SDK Bridge 构建，以及 `tools/package_bridge_monitor.ps1`。
- 打包脚本核验官方 build-report 成功状态、Bridge SHA-256 一致性、自包含 .NET 8 多文件运行文件、机场目录/映射数据、打包后 `bridge-monitor --help` 和 ZIP 必需条目。
- ZIP artifact 名称：`bridge-monitor-win-x64`；诊断 artifact：`bridge-monitor-package-diagnostics`。CircleCI 工作流：<https://app.circleci.com/workflow/662aee2c-6db3-44dc-9f50-0a4c57e83d7a>。
- 本轮没有下载 artifact 本体，因此不抄录或推测包内 manifest 的 Bridge/package SHA-256。

### 验收边界
- 通过的是 CI 官方 SDK 编译/链接及 Windows 诊断包构建门槛。
- 尚未在真实 MSFS 2024 中启动包；SimConnect OPEN acknowledgement、真实遥测、暂停/加载时 stale 行为、Bridge 异常退出后真实恢复、CommBus 实际事件收发、Coherent `GET_METAR_BY_IDENT` 的真实参数/返回/生命周期仍待实机。
- GitHub Actions 辅助工作流本次没有可读取的 job steps/logs；不作为产品验收证据。配置的 CircleCI 三项验收均通过。
- R01.10 / MOD-01 保持 🔄；不修改 44 模块 / 140 追踪项统计，不改变任何产品完成勾选。机场设施/地景实机匹配仍不能因本次构建通过而计数。

### 下一步（原清单顺序）
1. 从上述 CircleCI workflow 的 Artifacts 下载 `bridge-monitor-win-x64`。
2. 在 Windows 上解压；启动 MSFS 2024 并进入任意用户自选航线/飞行。
3. 双击 `Start-Bridge-Monitor.cmd`，建议先运行 120 秒；无需截图或复制控制台日志。
4. 程序会自动生成 `%LOCALAPPDATA%\ChineseAiAtcPro\diagnostics\bridge-runtime-*.jsonl`。将该 JSONL 文件附到对话即可核验真实运行证据。
5. 再继续真实 CommBus 与 Coherent METAR provider 验证。没有实机证据，不关闭 R01.10。

本轮 CI 验收通过后，软件侧诊断包已具备；下一道门槛必须来自真实 MSFS 2024 运行环境，不能由云端继续模拟替代。


<a id="v2-resume-20261218"></a>
## 2026-12-18 · V2 新窗口恢复核对

- 本次只更新 docs/HANDOFF.md。恢复基准为 main 提交 [1725045](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17250451b0583ed4f0a104ae1497a796560e52a0)。已复核根目录 PROJECT_MASTER.md 和 docs 下八份主文档。历史阶段说明以最新交接和阶段规则为准。
- [逐项清单](#44-个模块与逐项状态)已复核。126 个 R 项覆盖需求第 1 至 17 节的全部产品复选框，另有 14 个 V 项，140 个编号无重复。☑️ 0、🔄 30、⚠️ 1、☐ 109。44 个模块为 ☑️ 0、🔄 9、⚠️ 1、☐ 34。唯一 ⚠️ 是 MOD-19 / R03.04，COM1/2 主备频率实际读回及兼容性待验。本轮未修改勾选。
- 方案 A 沿用 MSFS 地景与原创管制数据，270 个候选机场实测匹配 0。方案 B 允许后置实测，发布前须补齐。保留原生 SimConnect Bridge、.NET 8 Core、Windows Host 和统一音频调度设计。[阶段二第七节](STAGE_2_REVIEW.md)已明确五项技术细节由项目内部负责。生产数据、服务授权和实机兼容仍待验证。正式交付仅 Chinese-AI-ATC-Pro-Setup.exe。
- V2 阶段三当前仍为 🔄 MOD-01 / R01.10。已复核 e2819b9 的三项 CircleCI 状态均为 success。详细构建记录及实测步骤见上一节。下一项是取得真实 MSFS 2024 自选飞行的 Bridge JSONL，核验连接、遥测、旧数据隔离及恢复，再验证 CommBus 和 Coherent METAR。没有实机时保留待验，不用模拟数据替代。
- 本轮未编码、未重跑测试。按用户本轮要求，等待下一项安排，严格沿用清单编号。


## 2026-12-18 · MOD-01 / R01.10 · Bridge 运行报告离线核对
新增只读工具 `python3 tools/review_bridge_report.py <报告路径>`。按 BridgeMonitorCli 的 JSONL 核对连接状态、进程归属、遥测来源、代次与序号、经纬度范围和结束摘要。读取报告无需联网，无需上传到 GitHub。工具仅用于开发核验，不随用户安装程序交付。
本地 Python 3.12 合成样本测试 8/8 通过，开发提交 [7b6b5a0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7b6b5a0b32b73608ade8a19268e4c98d523da90d) 的 [CircleCI](https://app.circleci.com/workflow/ae865b7b-5c34-49ef-93d4-7346d0377d8a) linux-dotnet、linux-sdk 均通过，未触发 Windows 验收。另以 20,000 帧合成输入核对计数通过。[GitHub Actions #437](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50143794089) 显示失败，步骤为空，日志 404，原因未确认。无新增实机证据。MOD-01 / R01.10 保持 🔄。44 模块和 140 项按 ☑️ / 🔄 / ⚠️ / ☐ 分别为 0/9/1/34 和 0/30/1/109。
下一步按方案 B 保留实测。取得真实自选飞行报告后先核对文件，再复核暂停、加载与重启场景，以及 CommBus 和 Coherent METAR 实际收发。离线核对不能证明数据真实性、暂停原因或恢复质量。详见 [测试说明](TESTING.md)。

<a id="v2-resume-checkpoint-1218"></a>
## 2026-12-18 · V2 恢复检查点

- 从 [main 7b6b5a0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7b6b5a0b32b73608ade8a19268e4c98d523da90d) 恢复。本轮已读九份指定文档，并复核当前 126 条原需求逐项对应 R 编号，另有 14 个 V 项，140 个编号无遗漏或重复。44 模块为 0/9/1/34，140 项为 0/30/1/109（完成/开发中/待处理/未开始）。未改变任何勾选。
- R01.10 仍为开发中。官方 SDK 原生编译及工程诊断包以 [e2819b9 的 CircleCI](https://app.circleci.com/workflow/662aee2c-6db3-44dc-9f50-0a4c57e83d7a) 三项成功为证；7b6b5a0 的报告核对脚本是独立离线子任务，精确 CI 以其提交检查为准。诊断 ZIP 仅为 CI 工程制品，不是第二种产品安装方式；正式交付仍只有 `Chinese-AI-ATC-Pro-Setup.exe`。
- 下一项仍属 R01.10：按方案 B 后置实机；有真实 MSFS 2024 自选飞行报告时，核对连接、遥测、数据更新和重连，再验 CommBus 与机场天气接口。全国机场实测仍 0/270。保留全部原需求、架构与方案 A/B；本窗口不编码、不开分支、不恢复自动检查，等待用户安排。


<a id="r0110-evidence-timeout"></a>
## 2026-12-18 · MOD-01 / R01.10 · 许可审核异步等待与取消
OperationalClearanceGate 增加独立的 evidenceLookupTimeout，默认 5 秒，可配置 1 毫秒至 1 分钟。超时拒绝本次审核，沿用 EvidenceProviderFailure，不发许可、不复用迟到快照。调用方取消优先，AtcSession 记录取消事件。后续申请重新取证。证据新鲜度仍单独核对。
当前 🔄 MOD-01 / R01.10。[d91e86e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d91e86e9ca895644be32f6e06d5cfccc32f4369b) 的 [CircleCI](https://app.circleci.com/workflow/513a286d-7122-45cc-967e-8db1fc7c50ca) linux-dotnet（含 Core 回归）与 linux-sdk 均通过。本次未触发 CircleCI Windows 验收。[GitHub Actions](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50144837157) 辅助构建失败，无步骤且日志 404，原因未确认。44 模块、140 项按完成/开发中/待处理/未开始仍为 0/9/1/34、0/30/1/109。方案 B 继续后置真实连接、暂停、恢复、CommBus 和机场气象验证。下一步仍需验证生产证据接口及实机飞行报告，禁止用离线结果替代。

<a id="v2-resume-194c856"></a>
## 2026-12-18 · MOD-44 / V44c · V2 接手核查

**当前停在 🔄 MOD-01 / R01.10 许可审核。** 项目此前已进入 V2 阶段三。本轮按用户要求核查原仓库 `main` 的 [194c856](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/194c856073bbba9261fa52ec4df35164b091f24b)，只更新 `docs/HANDOFF.md`，未编码、未重跑测试、未改变验收状态。等待用户安排下一项任务。提交见[本文件历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。

### 清单核对

九份指定文档齐全。[原需求](REQUIREMENTS.md)第 1 至 17 节的 126 项与 `3a3fe56` 快照逐项一致。对应 126 个 R 编号，另有 14 个 V 编号。[清单](#44-个模块与逐项状态)和[设计对应表](STAGE_2_REVIEW.md#matrix)归属一致，无重号、缺项或新增勾选。

| 范围 | ☑️ 完成 | 🔄 正在开发 | ⚠️ 待处理 | ☐ 尚未开始 |
|---|---:|---:|---:|---:|
| 44 个模块 | 0 | 9 | 1 | 34 |
| 140 个追踪项 | 0 | 30 | 1 | 109 |

- 🔄 MOD-01、02、03、05、09、11、13、18、44。⚠️ MOD-19 / R03.04 仍缺 COM1/2 主备频率实机读写、交换、回读和机模兼容验证。其余 34 个模块沿用 ☐。
- 已验收的[离线 Core](PHASE_1_ACCEPTANCE_REPORT.md)涵盖七席九意图、三种文本复诵、纠错、飞行阶段及逻辑交接，验收时 220/220 通过。R01.09 已有本地日志、查询、搜索和导出。R01.10 已有审核、取消和超时保护。交通、跑道和气象观测不能直接用于签发许可。
- 已复核 [d91e86e 的 CircleCI](https://app.circleci.com/workflow/513a286d-7122-45cc-967e-8db1fc7c50ca) 两项 Linux 检查通过，未触发 Windows 验收。[GitHub Actions #438](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50144837157) 构建失败，原因未明。[e2819b9](https://app.circleci.com/workflow/662aee2c-6db3-44dc-9f50-0a4c57e83d7a) 的 Windows 验收覆盖官方 SDK 构建和工程诊断包，实机运行仍待验。

### 已定方案与待验证事项

- 保留 C++ x64 SimConnect Bridge、Windows Host、.NET 8 确定性 Core、豆包语音适配与 Global Audio Manager。AI 只提交候选，飞行员可随时接管。家庭与网吧只发行 `Chinese-AI-ATC-Pro-Setup.exe`。
- 方案 A 以 MSFS 2024 已安装地景为准，管制网络及频率均由项目原创。[机场目录](../data/airport-catalog.json)与[映射账本](../data/msfs-airport-mapping.json)的 270 个编号一致，实机匹配 0/270，全部待采集。[正式频率表](../data/frequency-plan.json)的大区、城市、机场和交接路线均为空。
- [已确认的决策](DECISIONS.md)继续有效。机场编号、并席、区调、AIRAC 和备用管制由项目处理。桌面与存储选型、语音中断恢复细则及着陆评分阈值仍需细化。豆包音色与额度、国内云免费额度与短信成本、机模与多人交通能力仍需验证。

**R01.10 的下一项实机验证待安排。** 按方案 B 继续后置实测。取得 Windows 上 MSFS 2024 自选飞行的 Bridge JSONL 后，依[测试说明](TESTING.md)核验 SimConnect 连接、遥测、暂停与加载时旧数据失效、重启恢复，再核验 CommBus 收发和 Coherent METAR 的真实参数及返回。结合交通覆盖、跑道占用和机场气象，验证生产证据接口。证据不足时不得放行。固定八条试飞航线已取消，含位置和本地路径的原始报告不提交到仓库。

<a id="r0110-gap"></a>
## 2026-12-18 · MOD-01 / R01.10 · 遥测中断后的旧观测隔离

- V2 阶段三按原清单继续。🔄 R01.10 的 Host 现在会在遥测中断时清除关联观测，拒绝过期期间的交通与 METAR，恢复后拒绝跨中断的旧交通序号。原有 METAR 去重窗口继续有效。对恢复后首次收到的陌生请求 ID，仍无法仅凭到达时刻证明消息属于本次飞行。未接通生产放行。
- [本地测试](TESTING.md#r0110-gap-tests)通过，Linux Core 723/723，报告核对 8/8。提交前基线 [89fd4fb](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/89fd4fbbdfb84f98579dfbab1ae76136f769595f)。[产品清单](#44-个模块与逐项状态)勾选不变。44 个模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34。140 个追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。
- 保留上一节架构与方案 A、B。下一步仍属 R01.10，使用含本次修复的版本，在 Windows / MSFS 2024 自选飞行中核验 SimConnect 连接、遥测中断、恢复和重启，再核验 CommBus 与 Coherent METAR 及生产证据接口。实机数据缺失时保留待验。MOD-19 / R03.04 仍为 ⚠️，机场实测 0/270。

[412122b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/412122b73fee3a158a2fc7b74f4a4b8fc33bbae5) 的 [CircleCI](https://app.circleci.com/workflow/04aa6064-92d7-4ca8-b819-0d2db3e1b22e) 两项 Linux 检查通过，Windows 验收失败。[Actions #439](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50147841516) 两项失败，步骤为空，日志返回 404。未取得失败步骤，不推定根因。对比确认 1725045 把工程诊断打包脚本和 Windows 打包步骤恢复到了 a1f600f 的旧版。本轮恢复 e2819b9 已通过的多文件打包与失败诊断，保留后续 Linux 测试。

[b8fec97](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b8fec97741b89f5390c2f778122270347057523d) 的 [CircleCI 复验](https://app.circleci.com/workflow/e086ae21-7ccb-4884-856e-6f8fb1ecb67f) 中，linux-dotnet、linux-sdk、windows-acceptance 均通过。该提交保留 412122b 的全部源码和测试。Windows 覆盖离线回归、官方 SDK 原生构建及工程诊断包打包。未运行真实 MSFS 2024。[GitHub Actions #440](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50149358646) 两个辅助作业失败，未返回步骤，日志 404，原因未明。

<a id="r0110-diagnostic-snapshot"></a>
## 2026-12-18 · MOD-01 / R01.10 · 诊断观测同次读取

Bridge 诊断命令每轮在 Host 的同一把锁下读取连接、自机遥测、环境天气、交通和 METAR，按同一时刻检查各自有效期。不再因采集线程碰上暂停、恢复或重载，把不同读取轮次的数据写成一组。观测本身可以有不同采样时间，不证明来源真实性或运行适用性，不进入生产放行。

继续原仓库 main，构建与测试以 CircleCI 为准。精确验收结果见下。方案 A/B 保留；R01.10 仍 🔄，44 模块为 0/9/1/34、140 项为 0/30/1/109（完成/开发中/待处理/未开始）。下一项仍属 R01.10：核对 Linux 与 Windows 验证，实机后置；有自选飞行报告后再核验连接、暂停、恢复、CommBus、真实机场天气及生产证据接口。

[代码提交 f73c9ee](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f73c9ee265d8a0a38c03b4b2cad8c473a5543299) 的 [CircleCI](https://app.circleci.com/workflow/152d17dd-3e82-426d-9bd3-5073aa80e033) 已结束，`linux-sdk`、`linux-dotnet`、`windows-acceptance` 均为 success。Windows 验证包括离线回归、官方 SDK 构建和工程诊断打包。未运行 MSFS 2024，不增加产品验收勾选。

<a id="v2-review-8ccb620"></a>
## 2026-12-18 · MOD-44 / V44c · 新窗口交接核对

**当前任务为 🔄 MOD-01 / R01.10 许可审核，等待用户安排。** 项目此前已进入 V2 阶段三。本次仅恢复清单并同步文档，未改代码、工作流、产品状态或测试数据。下次接手先核对原仓库 `main` 和[交接提交历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。

### 进度与证据

- 本次读取的 [main 基线 8ccb620](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/8ccb6207eec48139272d0b902bb1c3540b71edec) 只补录测试结果。最近代码 [f73c9ee](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f73c9ee265d8a0a38c03b4b2cad8c473a5543299) 已实现[同一轮读取诊断观测](#r0110-diagnostic-snapshot)。复核 [CircleCI](https://app.circleci.com/workflow/152d17dd-3e82-426d-9bd3-5073aa80e033) 的 Linux .NET、Linux SDK 和 Windows 验收均通过。本轮未重跑。后续只按 [CircleCI](TESTING.md) 核对构建与测试，旧 GitHub Actions 通知不参与当前验收。
- 九份指定文档齐全。[原需求](REQUIREMENTS.md)的 17 节 126 条复选项与 `3a3fe56` 逐条一致。加上 14 个 V 项，[清单](#44-个模块与逐项状态)与[设计对应表](STAGE_2_REVIEW.md#matrix)的编号和模块归属完全一致，无重复或遗漏。

| 范围 | ☑️ 完成 | 🔄 正在开发 | ⚠️ 待处理 | ☐ 尚未开始 |
|---|---:|---:|---:|---:|
| 44 个模块 | 0 | 9 | 1 | 34 |
| 140 个追踪项 | 0 | 30 | 1 | 109 |

- 🔄 MOD-01、02、03、05、09、11、13、18、44。⚠️ MOD-19 / R03.04 还需实测 COM1/2 主备频率读写、交换、回读及机模兼容。☐ MOD-04、06–08、10、12、14–17、20–43。
- 保留[已验收的离线 Core](PHASE_1_ACCEPTANCE_REPORT.md)、机场扫描回归、区调交接和备用资格核验成果。R01.09 已有本地历史查询、搜索与导出。R01.10 已有审核、审计、超时、旧观测隔离和只读诊断。上述工程成果未满足完整产品的五项验收条件。

### 架构与下一项任务

沿用独立 C++ x64 SimConnect Bridge、Windows Host 与 .NET 8 确定性 Core。AI 只提交候选，飞行员可随时接管。豆包 STT/TTS 与 Global Audio Manager 按原方案接入。家庭与网吧唯一发行文件为 `Chinese-AI-ATC-Pro-Setup.exe`，工程诊断包不作为用户发行版。

- 方案 A 以 MSFS 2024 已安装地景为准。目录和账本的 270 个编号一致，全部待采集，实机匹配 0/270。正式频率表的大区、城市、机场、交接路线均为空。频率全部原创。
- 机场身份、并席、全国区调、AIRAC 兼容和备用管制已明确由项目处理。桌面与存储选型、语音中断恢复和着陆评分阈值需细化。豆包音色及额度、国内云和短信费用、机模与联机交通能力需外部验证。
- 方案 B 允许后置实机验证，发布前仍须完成。下一步仍属 R01.10。取得 Windows 上 MSFS 2024 自选飞行的 Bridge JSONL 后，按[测试说明](TESTING.md)核验连接、暂停、加载、恢复与重启，确认旧观测失效。再核验 CommBus 收发、Coherent METAR 的真实调用和返回，以及生产证据接口对交通覆盖、跑道占用与机场气象的判断。证据不足时拒绝放行。保留自选航线，不恢复固定八条试飞路线，不提交含位置和本地路径的原始报告。


<a id="r0110-report-pause"></a>
## 2026-12-22 · MOD-01 / R01.10 · Bridge 运行报告暂停、恢复与代次证据复核

**当前任务仍是 🔄 MOD-01 / R01.10，未切换模块，未修改产品验收状态。**

- `tools/review_bridge_report.py` 现在按 BridgeMonitorCli 的当前 JSONL 结构要求每帧遥测包含 `paused` 和 `simRate` 字段，分别校验布尔/空值与有限非负数值；同时核对每帧进程、代次、序号和既有摘要。
- 新增只读统计：`pausedFrames`、`runningFrames`、`unknownPauseFrames`、按 Bridge 进程分别计算的 `pauseTransitions`、`pausedThenResumed` 和 `generationTransitions`。暂停/恢复和代次变化按进程隔离，不能由进程重启拼出跨进程的暂停恢复结论。
- `liveAcceptance` 仍固定为 `not_assessed`；这些统计只供人工核对真实报告，不能证明暂停语义、加载语义、旧观测失效或实机放行资格。
- 代码提交 [8ec2df7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/8ec2df7e790d7e262e2228ee031cb3aaa1f397e3) 的 [CircleCI](https://app.circleci.com/workflow/6a6898f6-a579-410e-b81e-ed93f8672043) `linux-dotnet`（含 Python 报告回归）与 `linux-sdk` 均为 success；未触发 Windows 验收。本地 Python 11/11 通过；未运行真实 MSFS 2024。
- 本地 Linux Release Core 基线 724/724 通过，本轮未改 Core 或放行逻辑。产品统计保持 44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。

**下一项不变**：取得真实 Windows/MSFS 2024 自选飞行的 Bridge JSONL，按[测试说明](TESTING.md#r0110-pause-review)核验连接、暂停、加载、恢复、重启与旧观测隔离，再继续 CommBus / Coherent METAR 和实机证据验证。未取得实机证据前，生产证据提供器与放行门保持当前边界。


<a id="r0104-session-manager"></a>
## 2026-12-22 · MOD-01 / R01.04 · 多航空器会话管理离线 Core

**用户已授权在当前实机等待期间先推进 R01.04。本轮只完成其离线 Core 子任务，R01.04 / MOD-01 仍为 🔄。**

### 本轮实现

- 新增 `AtcSessionManager`、`AtcSessionRegistration*` 和 `AtcPilotMessageRouting*` 模型。
- 以宿主提供的稳定飞行/航空器键登记和隔离 `AtcSession`；重复键、重复登记同一会话、未知键和 `CallsignMismatch` 均按结果返回，不替换或改动原会话。
- 按稳定键路由是权威路径。按呼号路由在去除空白、忽略大小写后只允许唯一匹配；同呼号多机返回 `AmbiguousCallsign` 和匹配键列表，且不修改任何会话。
- 可选 `eventId` 在同一管理器内有界去重（最近 4096 个）。相同会话和消息重放返回 `DuplicateEvent`；跨消息或跨会话复用返回 `EventConflict`，都不会产生新回复或事件。缓存不持久化。
- 管理器内部串行化注册、查询和消息路由；调用方不得在管理器之外并发修改返回的会话。
- `.circleci/config.yml` 的 Windows 定向回归过滤器已加入 `AtcSessionManagerTests`。代码提交 [0b91de5](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/0b91de58dda9ec775e4296c4f2f963afbc215c4b) 的 [CircleCI](https://app.circleci.com/workflow/6f298bfd-def3-4d22-9ae0-8d7350b92fa5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已运行新测试类。未运行真实 MSFS 2024。

### 验证与边界

- 本地新增 `AtcSessionManagerTests` 9 项，全量 Release Core 733/733 通过；Python 报告核对 11/11 通过。
- 新增测试覆盖重复注册、跨会话隔离、同呼号多机澄清、显式键优先、呼号不匹配、呼号冲突、按呼号无匹配、重复事件幂等、事件 ID 冲突、大小写/空白归一化、并发提交及输入校验。
- 这是 Core API，不是完整产品验收。Windows Host/UI 多会话路由、会话生命周期界面、持久化去重、多机实机测试和完整 R01.04 验收仍待完成。
- 产品统计不变：44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。R01.10 的真实 MSFS 2024 报告门槛也仍然开放。

### 下一项

Core 侧 R01.04 已有可测试的多机隔离与路由能力。后续需要在 Windows Host/UI 中接入稳定航空器键、按呼号路由的歧义提示和持久化事件去重；同时保留 R01.10 的真实 MSFS 2024 运行报告作为实机门槛。等待用户安排下一项或提供实机报告。


<a id="r0104-host-preview"></a>
## 2026-12-22 · MOD-01 / R01.04 · Windows Host 会话工作区与 WPF 离线预览

**当前任务仍为 🔄 MOD-01 / R01.04。用户要求继续后，本轮推进 Host/UI 接线；没有切换模块，没有修改产品验收勾选。**

### 本轮实现

- 为 `AtcSessionManager` 增加 `GetSessionSummaries()` 和 `AtcSessionSummary`：按稳定键排序，复制呼号、席位、阶段、待交接/待复诵状态、通话数、最近管制回复和事件数，供界面安全读取。
- 新增 `ChineseAiAtc.Host.Core` 的 `HostSessionWorkspace`：管理离线/预览航空器会话，支持添加、移除、按稳定键或呼号发送，并维护绑定用的 `ObservableCollection<AtcSessionSummary>`。呼号、未知呼号、初始席位和重复键均有校验。
- 新增 WPF `ChineseAiAtc.Host` 开发预览：可手动添加离线航空器、选择会话、查看呼号和阶段、发送通话、查看最近管制回复；按呼号路由遇到同呼号多机时显示匹配键且不改动会话。
- 窗口顶部明确标注“离线开发预览、未连接 MSFS 2024 Bridge、不是最终产品 UI”；目前没有任何模拟器数据源，所有会话都由手动添加的离线测试数据创建。
- `.circleci/config.yml` 增加 Linux Host 工作区测试，以及 Windows Host 构建与 Host 工作区测试。WPF 运行时交互尚未在当前环境人工验证。

### 验证与边界

- 本地 Release Core 734/734、Host 工作区 6/6、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- 本轮只新增离线预览 Host 和摘要读取 API。真实 MSFS 2024 Bridge 数据源、自动创建航空器会话、飞行阶段/复诵/转频/许可的完整 Host 操作、会话生命周期管理、持久化事件去重和多机实机测试均未完成。
- R01.04、MOD-41 均保持未勾选；产品统计保持 44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。
- 代码提交 [9a196b5](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9a196b56ae194e8f154220e099025bd04214c0fa) 的 [CircleCI](https://app.circleci.com/workflow/b769bc69-3b78-4b52-bbe8-c0fab972aae7) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 工作区测试。未运行真实 MSFS 2024。

### 下一步

继续 R01.04 的 Host 实际数据接入：把稳定航空器键、Bridge 遥测/交通和目标会话接入 `HostSessionWorkspace`，补全会话生命周期 UI 与真实数据验证。取得 Windows/MSFS 2024 报告时，R01.10 的实机门槛仍按原要求执行。


<a id="r0104-bridge-user-session"></a>
## 2026-12-22 · MOD-01 / R01.04 · Bridge 本机呼号与 Host 自动会话

**当前任务仍为 🔄 MOD-01 / R01.04。用户继续后，本轮推进 Host 的本机 Bridge 数据源接入；未切换模块，未修改产品验收勾选。**

### 本轮实现

- Bridge 在必要遥测定义之外增加独立可选的 `ATC ID` STRING32 周期请求，读取本机呼号并以 `telemetry.callsign` 输出；重置跟踪上下文时清空缓存。该可选请求失败只报告 `user_callsign_unavailable`，不使必要遥测注册失败，也不影响既有遥测、交通或 METAR 数据。
- Host.Core 新增 `BridgeTelemetryIdentity` 和 `BridgeUserAircraftSessionTracker`，以保留键 `sim:user` 创建/替换本机呼号会话。呼号匹配忽略空白和大小写；同一呼号不重置历史，呼号变化则移除旧会话并创建新会话；不接管或清理不属于跟踪器的同名会话。
- WPF Host 增加实验性 Bridge 接入面板：选择 `YunjiSimConnect.exe` 和本机初始席位，加载随程序发布的机场目录/映射账本，启动现有 `LiveAirportBridgeSupervisor`，读取遥测、显示连接/遥测状态并自动创建本机会话。连接断开、进程变化或窗口关闭时清理自行创建的会话和子进程。
- Host 明确标注当前不会自动导入模拟器交通目标；避免把交通对象的进程/代次内 ObjectId 当作稳定会话键。

### 尚未完成

- 交通目标到多航空器会话的稳定标识映射。
- 独立飞行 ID，用于同一呼号重新加载/新航班时隔离会话。
- 从飞行阶段或电台状态推断本机初始管制席位；当前由连接面板手动选择。
- 用遥测持续更新会话的高度、位置、阶段、复诵、转频和许可状态。
- WPF 桌面运行人工验收和真实 MSFS 2024 的 `ATC ID` / Bridge 连接验证。

### 验证

- 本地 Core 734/734、Host 工作区 14/14、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- 新增 Host 测试覆盖有效/非法呼号解析、会话创建、同呼号不重置历史、呼号变化替换、清理所有权、外部保留键不接管、无效遥测忽略和非法初始席位。
- 代码提交 [75746c0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/75746c089599f0a498331c37385ac15268a6bb2b) 的 [CircleCI](https://app.circleci.com/workflow/8006f7d0-b68e-40e1-b3e9-d10bfb9929f3) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已编译官方 SDK Bridge、构建 WPF Host 并运行 Host 工作区测试。未运行真实 MSFS 2024 实机验证。

### 下一步

继续 R01.04 的真实会话数据接入：先定义稳定飞行/航空器身份并接入交通目标会话，再解决席位的可信来源，最后在 Windows/MSFS 2024 中验证自动会话、重载隔离与断开恢复。R01.10 的真实 MSFS 2024 运行门槛保持开放。


<a id="r0104-flight-sequence"></a>
## 2026-12-22 · MOD-01 / R01.04 · 本机飞行序列与同呼号重载隔离

**当前任务仍为 🔄 MOD-01 / R01.04。用户继续后，本轮为本机自动会话增加飞行序列隔离；未解决交通目标稳定身份，未修改产品验收勾选。**

### 本轮实现

- Bridge 遥测增加进程内 `flightSequence`：初值 1，`FlightLoaded` 或机型标题变化时递增；暂停、恢复、定位、遥测 stale 不递增；进程重启后从 1 重新开始。该序列只在当前 Bridge 进程内有意义。
- Host 新增正整数字段校验，`BridgeUserAircraftSessionTracker` 要求有效 `flightSequence`。序列变化会清空其拥有的 `sim:user` 会话；新呼号到达后创建新会话，同呼号也不沿用旧历史。缺少或非法序列时不管理自动会话。
- Host UI 仍在 Bridge 进程变化、断开和窗口关闭时清理自动会话；飞行序列变化由跟踪器处理。
- 更新 [sdk/README.md](../sdk/README.md)、[Windows Host README](../src/ChineseAiAtc.Host/README.md) 和 [API 参考](API_REFERENCE.md)。

### 验证

- 本地 Core 734/734、Host 工作区 18/18、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告。
- 新增 4 项测试覆盖 `flightSequence` 解析、同呼号新序列替换、新序列缺呼号时先清理后恢复、缺少序列时忽略。
- 代码提交 [7f88329](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7f88329f70535de8e0ce75101a5ddda7783cfb30) 的 [CircleCI](https://app.circleci.com/workflow/4060cc49-723b-4c87-bc6d-025bb253cc90) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已编译官方 SDK Bridge、构建 WPF Host 并运行 Host 工作区测试。未运行真实 MSFS 2024，`FlightLoaded` 和机型标题事件的实际时序仍未实机验证。

### 尚未完成

- 模拟器交通目标的稳定身份映射，以及交通目标到 ATC 会话的自动建立。
- 跨 Bridge 进程的持久飞行身份/会话恢复。
- 从飞行阶段或电台状态推断本机初始管制席位。
- 用遥测持续更新会话高度、位置、阶段、复诵、转频和许可状态。
- WPF 连接面板与 Bridge 的实机联合验收。

### 下一步

继续 R01.04 的交通目标会话接入前，先为交通目标定义不依赖进程/代次内 ObjectId 的稳定身份与缺席清理规则；没有足够证据时不得把交通对象 ID 当作跨代会话键。R01.10 的实机报告门槛仍保持开放。


<a id="r0104-traffic-token"></a>
## 2026-12-22 · MOD-01 / R01.04 · 交通目标稳定 Token 与缺席清理

**当前任务仍为 🔄 MOD-01 / R01.04。用户继续后，本轮实现交通目标的稳定身份与缺席清理规则；尚未把交通目标映射为 ATC 会话，未修改产品验收勾选。**

### 本轮实现

- `sdk/traffic.hpp` 新增 `IdentityRegistry`。只有通过交通批次校验的 Target 才进入注册表；token 由 SimConnect 对象 ID 与 ATC ID、航司、航班号、机型标题的连续性决定。
- 同一对象 ID 的身份字段变化会分配新 token；不再出现的对象只在完整枚举后被退休；没有完整结束、无法证明缺席的枚举不会退休目标。
- `FlightLoaded` 或机型标题变化时清空交通身份映射；暂停、恢复、定位、遥测 stale 不复位该映射。token 在同一 Bridge 进程内不复用，跨进程不持久，Host 必须同时使用连接进程实例。
- Bridge 的 `trafficTarget` 输出新增 `trafficToken`；Host 要求它是正整数，并在同一批次内唯一。`BridgeTrafficTarget` 已携带该值，供后续会话映射使用。
- 这仍是身份与隔离规则，不代表对象 ID 已成为全局身份，也不证明目标连续或可用于放行证据。

### 验证

- 新增 portable `IdentityRegistry` 测试：不同对象同呼号获得不同 token、完整枚举退休缺席目标、不完整枚举保留目标、身份变化分配新 token、重置后不复用、用户航空器不分配 token。
- 新增 Host 测试：重复 `trafficToken` 使批次在 Host 侧失败，不会被当作完整交通集合。
- 本地 `sdk/traffic_test.cpp` 通过（本地缺少 UBSan 运行库，未带 sanitizer 运行；CircleCI 以 sanitizer 编译）；Core 735/735、Host 18/18、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告。
- 代码提交 [96581d4](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/96581d40239e29fcec75141d9090621c39ff978e) 的 [CircleCI](https://app.circleci.com/workflow/7c1d1771-04ac-4013-80b0-a134dba3bfef) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；CircleCI 已以 UBSan 编译并运行 portable 交通测试。未运行真实 MSFS 2024，交通对象 ID 复用与 `FlightLoaded` 实际时序仍需实机核对。

### 尚未完成

- 将 `trafficToken` 映射为 ATC 会话：需要定义交通会话准入、初始席位/席位来源、与用户会话及手动会话的冲突处理，以及基于完整交通快照的缺席清理。
- 跨 Bridge 进程的持久会话或身份恢复。
- 交通目标的 cockpit/radio 交互以及交通来源和代次的 UI 呈现。
- WPF 与 Bridge 的实机联合验收。

### 下一步

原计划把 `processInstance + flightSequence + trafficToken` 作为同一 Bridge 进程内的稳定会话键；实际实现中 `trafficToken` 在 Bridge 进程内不复用，因此会话键采用 `processInstance + trafficToken`，`flightSequence` 仅用于清理同呼号本机会话。完整交通快照缺席清理由下一节实现；不得把 trafficToken 当作跨进程持久 ID。R01.10 的实机报告门槛仍保持开放。


<a id="r0104-traffic-sessions"></a>
## 2026-12-22 · MOD-01 / R01.04 · 交通目标会话准入与缺席清理

**当前任务仍为 🔄 MOD-01 / R01.04。用户继续后，本轮把上一轮的交通 `trafficToken` 接入会话工作区；采用操作员显式准入，不自动创建全部交通会话，未修改产品验收勾选。**

### 本轮实现

- 新增 `BridgeTrafficSessionTracker`：只有完整交通快照中的目标可由操作员建立会话，且目标必须属于该快照；初始管制席位由操作员选择，不自动推断。
- 交通会话键为 `sim:traffic:{processInstance:N}:{trafficToken}`，不把呼号或 SimConnect ObjectId 单独作为身份。同呼号不同 token 可同时存在，按呼号路由会返回歧义。
- 完整快照缺席目标或 Bridge 进程变化时移除跟踪器拥有的会话；不完整/空快照不推断缺席；不会重建操作员手动移除的会话；不清理外部同名会话。
- WPF Host 增加“Bridge 交通目标（完整快照）”面板、初始席位选择和“建立会话”按钮。目标列表只在当前完整交通快照时提供；进程变化、连接断开、飞行/机型变化或窗口关闭时清理交通会话。
- Host 明确保留人工准入步骤，避免在自动身份和席位规则未经实机验证前为所有 AI 交通创建 ATC 会话。

### 验证

- 新增 7 项 Host 测试，覆盖完整快照/目标成员资格、稳定会话键、重复建立拒绝、非法呼号/席位、完整与不完整缺席清理、进程变化清理、空观测不清除、仅清理自有会话、同呼号独立会话与歧义路由。
- 本地 Core 735/735、Host 25/25、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告。
- 代码提交 [5131de4](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5131de4a05138604ac78ecbedb8581a796b54a38) 的 [CircleCI](https://app.circleci.com/workflow/d4d96ad1-f96b-4fba-9bc5-3d8e8e9a4a2a) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success。未运行真实 MSFS 2024，WPF 交通面板尚未人工验收。

### 尚未完成

- 自动交通会话准入策略及可信的初始席位来源。
- 跨 Bridge 进程的持久会话恢复。
- 交通目标列表的实际运行性能、状态刷新与操作员交互验收。
- 交通会话的遥测高度/位置/阶段更新、复诵和许可操作。
- MSFS 2024 实机中的 `FlightLoaded`、进程变化、完整交通快照和 token 生命周期核对。

### 下一步

继续 R01.04：优先在真实 Windows/MSFS 2024 中验证交通 token、完整快照和缺席退休的实际行为；再决定自动准入策略及初始席位来源，不能把操作员手动准入当作自动多机管制已完成。R01.10 实机报告门槛保持开放。


<a id="completion-all-20261222"></a>
## 2026-12-22 · 用户要求完成全部功能：当前结论与必需外部条件

用户要求“完成所有”。不能在此环境中诚实地把 44 个模块或 140 个追踪项标记为全部完成；本轮未修改代码、未改变任何产品勾选，也未将未实测功能标为通过。

当前正式状态仍是：

- 44 个模块：☑️ 0、🔄 9、⚠️ 1、☐ 34。
- 140 个追踪项：☑️ 0、🔄 30、⚠️ 1、☐ 109。
- 当前主线 R01.04 和 R01.10 均未达到产品验收条件；R01.04 的交通 token、WPF 交通面板等均未经过真实 Windows/MSFS 2024 验收。
- 其他未完成模块包括但不限于雷达与雷达引导、机场地图与滑行引导、飞行计划与 AIRAC、机模兼容、豆包 STT/TTS、复诵/转频的完整 Host 联动、副驾驶与客舱广播、Global Audio Manager、气象/ATIS、记录回放/着陆分析、交通与多人联机、账号与云服务、完整 UI 和唯一 Windows 安装程序。

要完成全部功能，以下条件不能由当前 AArch64 Linux/Android 环境自行生成或替代：

1. **真实 Windows + MSFS 2024 实机环境**（最好是可持续迭代的 Windows 11 测试机或远程访问）：用于官方 SDK Bridge 的真实 SimConnect/CommBus/METAR 运行验证、真实 COM 读写、机场设施与地景映射、交通目标生命周期、机模能力、WPF Host 实际操作和全航程验收。当前环境无法运行 MSFS 2024 或 Windows WPF。
2. **豆包 STT/TTS 授权与额度**：模型、授权音色 ID、账户额度、服务凭据；需通过受保护配置提供，不在对话中明文发送。没有这些只能写适配器和假实现测试，不能完成语音功能验收。
3. **AI 对话模型/服务与账号**：本机确定性 Core 不能替代真实 AI 对话；需明确可用模型、服务端、凭据、额度和国内可达方案。
4. **国内云服务、短信验证和账号方案**：供应商、真实免费额度和短信成本、账户、验证码与数据合规方案；否则账号注册登录与云服务模块不能验收。
5. **Windows 安装与兼容测试资源**：用于构建并在家庭电脑、网吧电脑上验收 `Chinese-AI-ATC-Pro-Setup.exe`、MSFS 自动检测、环境检测、自动更新、配置保存、安全退出和完整卸载的 Windows 环境。
6. **SimBrief/AI 或其他服务的实际测试输入**：若对应模块需要真实账户或授权，需提供测试账户/计划或明确仅做接口适配器的验收边界。

当前环境可以继续完成的是：不依赖 Windows/MSFS 和外部服务凭据的离线 Core 算法、确定性规则、数据验证、Host 适配层、测试、文档和 CI 能编译的代码。但这些工作不能关闭上述实机、外部服务、完整 UI、安装程序和全产品兼容性门槛。

在用户提供上述资源之前，任何“全部完成”的结论都会违反原五项验收规则和“不得伪造/不得提前打勾”的项目约束。下一步需用户至少先提供第 1 项实机测试环境和第 2、3 项语音/AI 服务配置；否则只能按清单继续离线部分，不能完成全部。用户随后选择按清单继续离线开发，见下一节。


<a id="r0109-host-history"></a>
## 2026-12-22 · MOD-01 / R01.09 · Host 本地历史接入与查询窗口

**用户确认按清单继续离线开发。本轮推进 R01.09 的 Host/UI 集成，不依赖 Windows/MSFS 2024 或外部服务凭据；R01.09 / MOD-01 继续 🔄，未修改任何产品勾选。**

### 本轮实现

- `HostSessionWorkspace` 构造函数新增可选 `IAtcSessionEventJournalSink`，只用于之后通过 `AddAircraft` 创建的会话；已有管理器会话的持久化配置不被静默替换。
- `AtcSessionSummary` 增加 `EventJournalPersistenceStatus` 和 `EventJournalPersistenceErrorCode`，Host 在所选会话详情中显示历史存储状态及错误码。
- 新增 `HostHistoryWorkspace`，以单个本地目录提供会话列表、通话搜索、复诵历史读取和整会话 JSONL 导出；默认目录 `%LOCALAPPDATA%\ChineseAiAtcPro\history`。文件导出先校验完整会话，写入临时文件后再替换目标；导出目标不得位于通话历史目录内，避免覆盖活动日志或污染历史目录。它不删除、不修改源文件，也不写云端。
- WPF Host 增加“通话历史...”窗口：支持按会话、呼号、内容关键词和管制席位查询通话；打开时默认加载最近最多 500 条；复诵页按所选会话加载；导出只针对具体会话并重新校验完整事件日志。
- 历史目录初始化失败时，Host 以内存模式继续运行并在日志中说明；所选会话会显示持久化降级及错误码。持久化失败不中断管制会话处理。
- 历史窗口仅做本地读取；损坏或不完整文件不会作为部分历史展示。尚未加入日期范围筛选、记录保留/清理、静态加密、云备份或历史会话恢复。

### 验证

- 新增 4 项 Host 测试：
  - 通过 Host 工作区创建会话、发送通话，重新打开历史目录后能列出会话、检索通话并导出完整事件日志；
  - 历史目标路径不可写/被文件占用时，ATC 处理仍成功，会话摘要进入 Degraded 并带错误码；
  - 本地历史可读出完整复诵生命周期；
  - 文件导出拒绝写入通话历史目录，并可在其他目录生成可重新校验的会话日志。
- 本地 Core 735/735、Host 29/29、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- WPF 历史窗口尚未在 Windows 桌面人工运行验收；代码提交 [cd8c859](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cd8c859688b5d41a74999cd4045bdfd9f8e6be7d) 的 [CircleCI](https://app.circleci.com/workflow/b604d06f-71d0-40f4-af8b-c5c1e8865c5f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。

### 边界与下一步

- 这是 R01.09 的离线 Host 预览集成，不是最终产品 UI 验收。保留策略、静态加密、云备份、历史会话恢复、界面日期范围筛选、WPF 运行验收和最终安装程序均未完成。
- 当前 `main` 产品统计不变：44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。
- 下一步按清单继续未阻塞的离线任务；R01.04 的自动交通准入和跨进程身份仍等待实机验证，R01.09 的剩余生产 UI/保留策略与实机运行验收继续保留。不得因测试通过而提前打勾。


<a id="r0101-english-mode"></a>
## 2026-12-22 · MOD-01 / R01.01 · 可配置英文确定性通话模式

**用户继续授权离线开发。本轮推进 R01.01 的可配置英文输出，不依赖 Windows/MSFS 2024 或外部服务凭据；R01.01 / MOD-01 继续 🔄，未修改任何产品勾选。**

### 本轮实现

- 新增 `AtcPhraseologyLanguage`（中文/English）。`AtcResponseEngine` 默认中文，可按语言生成九个 Core 意图的英文管制回复、英文冲突字段澄清和英文安全说明；起飞/着陆等未验证操作仍明确不是许可。
- `AtcSession` 支持构造时指定语言与 `SetPhraseologyLanguage`；后续管制回复、待复诵分发文本和纠错文本使用所选语言，已有历史与已写事件不被改写。`AtcSessionManager` 在锁内切换全部活动会话，`AtcSessionSummary` 暴露语言。
- `ReadbackDispatchCoordinator` / `ReadbackCorrectionBuilder` 支持英文复诵文本、英文纠错及英文状态消息，并在结果中携带语言；中文默认路径保持原输出。`AtcIntentParser` 增加英文 `runway ... left/right/center`、`maintain ... feet` / `report altitude ... feet` 字段识别，支撑英文复诵的生成—核对闭环。
- WPF Host 顶栏增加全局“通话语言”选择器。切换会更新当前所有会话，后续手动、Bridge 本机呼号和交通目标新会话沿用当前语言；所选会话详情显示语言。英文模式只影响后续确定性管制回复、复诵和纠错文本，不改写历史。

### 验证

- 新增 23 项 Core 测试：默认中文；七个席位英文称谓；九意图英文安全文本；英文冲突字段澄清；英文复诵字段解析；英文复诵文本生成、正确核对和错误纠错；会话内语言切换；管理器全局切换；非法语言拒绝。
- Host 新增 1 项语言切换测试，确认既有和后续会话都使用所选语言。
- 本地 Core 758/758、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- WPF 通话语言选择器尚未在 Windows 桌面人工运行验收；代码提交 [349c03a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/349c03ace571dd6ba03c1ce7978ca3253a724d49) 的 [CircleCI](https://app.circleci.com/workflow/9c3d93a8-5a78-446b-98ce-b7356bcdfd4c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。

### 边界与下一步

- 英文模式当前覆盖确定性管制回复、复诵分发文本和纠错文本；完整英文 UI、Core 状态/诊断文本、无线电交接诊断、AI 候选对话、STT/TTS 实际播放和实机验收仍未完成。
- 本次没有修改任何放行门、许可语义、电台状态、飞行阶段或产品完成勾选。44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。
- 下一步可继续 R01.01 的剩余英文覆盖面，或按清单推进 R01.03 的航司/航线识别与 Host 交互；实机依赖和外部服务的门槛保留。


<a id="v18-readback-playback"></a>
## 2026-12-22 · MOD-18 / V18 · 复诵播报生命周期（离线 Core）

**用户继续离线开发。本轮实现 V18 的播报/失败/取消状态模型，不依赖 Windows/MSFS 2024 或外部语音服务。V18 从 ☐ 进入 🔄，产品完成勾选仍为 0。**

### 本轮实现

- 新增 `ReadbackPlaybackStatus`、`ReadbackPlaybackOperationStatus` 和 `ReadbackPlaybackResult`。`AtcSession` 增加 `StartReadbackPlayback`、`CompleteReadbackPlayback`、`FailReadbackPlayback`、`CancelReadbackPlayback`。
- 每次播报分配独立 `playbackId`，同一会话同时只允许一个活动播报。播报开始要求当前待复诵指令和 `ReadyToSpeak` 分发文本的指令编号一致；旧 `playbackId` 不能完成、失败、取消或影响新的尝试。
- 播报完成不把复诵标记为正确，也不清理待复诵指令；失败/取消同样保留待复诵指令，因此仍会阻止席位交接。新指令替换旧指令时会自动取消活动播报。播报消息按当前会话语言输出中文或英文。
- 新增 `ReadbackPlaybackStarted`、`ReadbackPlaybackCompleted`、`ReadbackPlaybackFailed`、`ReadbackPlaybackCancelled` 事件类型和 `ReadbackPlaybackStatus` 字段；`ReadReadbackHistory` 纳入播报事件；WPF 历史窗口的复诵页增加对应标签。
- 事件日志 `CurrentSchemaVersion` 升至 3，读取器兼容 1、2、3；新增 schemaVersion 2 兼容回归。旧版本历史仍可读取。
- 未接入实际 TTS/音频播放器、Host 播报操作或自动播报联动；Host 目前只读取已持久化的播报事件，不能从界面发起播报。

### 验证

- 新增 8 项播报生命周期测试：开始/完成、重复播报拒绝、错误 playbackId、失败后重试不重复分发、取消并保持交接阻断、新指令替换自动取消、未分发拒绝、中英文消息、JSONL 持久化。
- 新增 1 项 schemaVersion 2 兼容读取测试。
- 本地 Core 767/767、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- 代码提交 [f743e1d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f743e1d91af4cbcba5b6c2f0e06bb5e4e24595c3) 的 [CircleCI](https://app.circleci.com/workflow/b6f61e91-add4-4138-b2a0-97cb45f961c0) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024，未进行 WPF 窗口人工操作验收。

### 边界与下一步

- V18 仍是开发中：实际物理播报由未来的 TTS/音频适配器和 Audio Manager 驱动，当前只有 Core 状态机与事件记录。R01.05–R01.08 的实际音频、Host 交互和实机验收仍在。
- 产品完成勾选仍为 0。44 模块为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项为 ☑️ 0、🔄 31、⚠️ 1、☐ 108。V18 是首个从 ☐ 转入 🔄 的追踪项，未新增编号。
- 下一步可把播报状态接入语音适配器（受豆包/音频资源限制），或在无外部资源时继续清单中的其他离线项；真实 Windows/MSFS 门槛不变。


<a id="r0103-airline-route"></a>
## 2026-12-22 · MOD-01 / R01.03 · 航司与英文航路识别（离线）

**本轮继续 R01.03 的解析识别缺口。产品完成勾选仍为 0；R01.03 / MOD-01 保持 🔄。**

### 本轮实现

- 新增 `AtcRequest.ReportedAirline`。现有中文航司呼号正则现在捕获航司别名，并规范化为中国国际航空、中国东方航空、中国南方航空、海南航空、四川航空、厦门航空、深圳航空、山东航空、春秋航空、吉祥航空共 10 家。
- 只有当前消息中唯一明确的航司呼号才会产生 `ReportedAirline`；冲突呼号不报告航司，拉丁呼号不猜航司，`AircraftSnapshot.Callsign` 回退也不猜航司。
- 英文线路提取增加后续英文字段/请求边界，例如 `maintain 3000 feet`、`runway 36`、`ready for departure` 等；没有逗号分隔时也不再把这些字段吞进 `ReportedRoute`。
- 没有修改任何许可、复诵、电台、飞行阶段或放行逻辑。

### 验证

- 新增 20 条中文航司别名/全称的数据行测试、拉丁呼号不猜航司、冲突呼号不报告航司、飞机快照回退不猜航司、英文路线边界、英文 runway 边界和 ready-for-departure 边界测试，共 26 项 Core 测试。
- 本地 Core 793/793、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- 代码提交 [58cb330](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/58cb330cebf45a5990e15bb18738395db54d997a) 的 [CircleCI](https://app.circleci.com/workflow/757c1e6b-484b-408e-8ac8-1bcfacf65be7) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。未运行 MSFS 2024。

### 边界与下一步

- 本轮只完成中文航司别名识别；ICAO/IATA 代码到航司身份的核实映射、英文航司名、口头呼号读音、IATA/ICAO 区分和完整国内航司库属于 R10 / MOD-20，不得据本轮结果提前勾选。
- Host 当前还未显示 `ReportedAirline`；R01.03 的统计与 Host 展示仍在后续任务范围。
- 产品统计保持：44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 31、⚠️ 1、☐ 108。
- 下一步继续离线清单中的未阻塞任务；R01.03 的航司库/拉丁识别和 R10 需要更完整的数据与核实记录。


<a id="r1301-shared-audio-queue"></a>
## 2026-12-22 · MOD-27 / R13.01 · 全角色共享音频队列（离线 Core）

**本轮开始 MOD-27。实现 Global Audio Manager 的第一块共享队列基础，不依赖 Windows/MSFS 2024 或豆包语音服务。MOD-27 从 ☐ 进入 🔄，R13.01 进入 🔄；产品完成勾选仍为 0。**

### 本轮实现

- 新增 `AudioRole`（ATC、Copilot、Captain、Purser、CabinCrew、SystemAlert，并预留 ATIS、Preview）、`AudioRequest`、`AudioQueueEnqueueStatus` / `AudioQueueEnqueueResult` 和 `GlobalAudioQueue`。
- 所有角色共用同一个线程安全 FIFO 队列。入队校验角色、语言、请求编号和文本长度；拒绝待播报队列中已出现的请求编号；`TryDequeue` 按 FIFO 取出；`Snapshot` 返回副本；`Clear` 清空队列。
- 约束为请求编号 1–128 字符、文本 1–4096 字符；请求编号只在当前待播报队列内唯一，出队后允许复用，直到后续加入播放历史/去重。
- 未实现语音合成或实际播放、优先级与抢占、过期丢弃、分角色音色/音量设置、暂停/恢复、播放历史；Host、语音适配器和 V18 播报状态机尚未消费该队列。当前不能把该队列等同于可播放的 Global Audio Manager。

### 验证

- 新增 4 项 Core 测试：全部角色共享 FIFO、待播报重复编号不替换原请求、非法/超限请求与边界、Snapshot/Clear 不暴露队列内部状态。
- Windows 核心回归过滤器新增最近语言、航司、播报和队列测试类，后续 Windows 验收会执行它们。
- 本地 Core 797/797、Host 30/30、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [58c31de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/58c31de9ad9f5e4d278471febab4b262e6c5fed9) 的 [CircleCI](https://app.circleci.com/workflow/6acee239-66df-4a7c-9662-70fa6fbc64c2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已运行扩展后的 Core 回归（含最近语言、航司、播报和队列测试类）并构建 Host。
- 未运行 MSFS 2024，也未进行 WPF 音频相关人工操作。

### 边界与下一步

- 产品统计更新为：44 模块 ☑️ 0、🔄 10、⚠️ 1、☐ 33；140 追踪项 ☑️ 0、🔄 32、⚠️ 1、☐ 107。MOD-27 / R13.01 由未开始进入开发中；MOD-28 及其余语音优先级项仍未开始。
- 下一步可沿 R13 继续优先级、过期、抢占/恢复和播放历史，再接 V18 播报状态与未来 TTS 适配器；这些都需要补齐后才可验收 Global Audio Manager。


<a id="r1302-priority-expiry"></a>
## 2026-12-22 · MOD-28 / R13.02、R13.05、R13.08 · 音频优先级与过期（离线 Core）

**本轮继续 R13，实现共享队列的优先级排序与过期丢弃。MOD-28 进入 🔄；但还没有活动播放、抢占或恢复，不能视为完整语音优先级模块。**

### 本轮实现

- `AudioPriority` 增加 Routine、Normal、High、SafetyCritical；`AudioRequest` 增加优先级和可选 UTC 过期时间。
- `GlobalAudioQueue` 从 FIFO 升级为按优先级降序、同优先级 FIFO 的调度顺序。安全关键条目在队列排序上先于普通/客舱条目。
- `TryDequeue(out request, nowUtc?)` 先清理已到期条目再取队首；`PruneExpired(nowUtc)` 单独清理；`Snapshot`/`Count` 在未提取时仍能看到待清理的过期条目。过期时间必须为有效 UTC，`default` 或非 UTC 偏移会被拒绝。
- 没有实现活动播放抢占、同通道锁定、恢复/取消、分角色音色音量、暂停/恢复、播放历史、Host 或 TTS 消费。若已有音频正在播放，当前队列不能中断它；R13.02/R13.08 仅部分完成。
- 3 项新增队列测试覆盖优先级与同级 FIFO、过期清理、取队首前清理；非法优先级和非法过期时间纳入既有校验测试。

### 验证

- 本地 Core 800/800、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。
- Windows 核心回归过滤器已包含 GlobalAudioQueueTests，后续 Windows 验收会执行新增测试。
- 代码提交 [d3dc998](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d3dc99801e1cec3cba43e5a66038a42fe31fd06a) 的 [CircleCI](https://app.circleci.com/workflow/87814b4d-fbf1-461e-8570-70d18a025163) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioQueueTests 并构建 Host。未运行 MSFS 2024。

### 边界与下一步

- 产品统计更新：44 模块 ☑️ 0、🔄 11、⚠️ 1、☐ 32；140 追踪项 ☑️ 0、🔄 35、⚠️ 1、☐ 104。R13.03/R13.04 仍未开始；产品完成勾选仍为 0。
- 下一步沿 R13 继续活动播放/同通道锁定、抢占与恢复策略、角色音色音量、暂停/恢复和播放历史；之后接入 V18 播报状态和未来语音适配器。


<a id="r1303-active-playback"></a>
## 2026-12-22 · MOD-28 / R13.03、R13.04 · 活动播报与单输出防重叠（离线 Core）

**本轮把共享队列接入活动播报管理，建立单输出下的不重叠保证。还没有通道级并发、抢占、暂停/恢复或实际 TTS。**

### 本轮实现

- 新增 `GlobalAudioManager`、`AudioPlayback`、`AudioPlaybackResult`、`AudioPlaybackOperationStatus`。管理器复用 `GlobalAudioQueue` 的优先级/过期队列。
- `TryStartNext(nowUtc?)` 在没有活动播报时取出当前最高优先级、未过期请求；有活动播报时返回 `PlaybackAlreadyActive`，不会开始第二条，也不会改变待播报队列。
- `CompletePlayback`、`FailPlayback`、`CancelPlayback` 必须使用当前活动的准确 playbackId；错误或旧 ID 返回 `PlaybackNotFound`，不影响活动播报。完成/失败/取消释放活动槽；下一条仍需显式 `TryStartNext`，不自动连播。
- 当前采用一个逻辑输出，所有角色全局串行；没有通道级并发或角色到物理通道映射。活动播报完成后不保留历史记录。
- 失败/取消原因裁剪到 256 字符，未提供时使用默认中文消息。Host、V18 状态机和未来 TTS 适配器尚未消费该管理器。

### 验证

- 新增 4 项 Core 管理器测试：单活动防重叠与准确完成、错误 ID 不影响活动播报、优先级和过期跳过、失败/取消释放后可开始下一条、无待播报/非法 ID 处理。
- Windows Core 回归过滤器新增 `GlobalAudioManagerTests`。
- 本地 Core 804/804、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [fd06a8c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/fd06a8c68463f0405b8dfe1168c87c582820633e) 的 [CircleCI](https://app.circleci.com/workflow/00a6ff83-b922-4e2b-b8c4-f99b77ed90be) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests 并构建 Host。未运行 MSFS 2024。

### 边界与下一步

- 当前只有单逻辑输出；"同通道"尚未按通道建模。抢占、安全提示中断、暂停/恢复、播放历史、分角色音色/音量、设备断开检测和实际音频播放仍未实现。
- 为避免把取消 API 误报为完整策略：R13.03、R13.04 进入 🔄；R13.04 缺少中断后的恢复/取消策略，R13.07 仍未开始。产品完成勾选仍为 0。
- 44 模块 ☑️ 0、🔄 11、⚠️ 1、☐ 32；140 追踪项 ☑️ 0、🔄 37、⚠️ 1、☐ 102。MOD-28 继续 🔄。
- 下一步沿 R13 继续活动抢占/暂停恢复与通道模型，之后接入 V18 和真实 TTS/语音资源。


<a id="r1302-preemption"></a>
## 2026-12-22 · MOD-28 / R13.02、R13.04、R13.08 · 音频抢占与停止确认（离线 Core）

**本轮在单输出活动播报之上加入严格优先级抢占请求、停止确认和取消/重排队策略。没有实际音频或 TTS；没有新增产品完成勾选。**

### 本轮实现

- `AudioRequest` 增加 `AudioInterruptionPolicy`：Cancel（默认，丢弃被中断请求）或 Restart（整段重新排队）。
- `GlobalAudioQueue` 增加 `TryPeek`，在返回下一请求前清理过期条目；管理器同时占用活动播报 ID 与待播报 ID。
- `GlobalAudioManager.TryStartNext`：
  - 活动播报存在且待播报队首优先级严格更高时，返回 `InterruptionRequired`，不开始新音频；
  - 重复调用返回 `WaitingForStopConfirmation`；
  - 同优先级或低优先级不会抢占。
- 宿主必须确认已物理停止当前活动播报并调用 `ConfirmStopped(playbackId)`；只有当前活动 ID 被接受。Cancel 丢弃被中断请求，Restart 将整段重新入队。确认后宿主需显式再次调用 `TryStartNext` 才能开始下一条。
- 当前仍是一个逻辑输出的全局串行；没有通道级并发或角色通道映射。整段 Restart 不等于从已播片段继续的 Resume；PTT、物理停止验证、实际音频中断、分角色音色/音量、暂停/恢复、播放历史均未实现。

### 验证

- 新增 5 项测试：`TryPeek` 清理过期且不移除下一请求；活动 Routine 遇到 SafetyCritical 触发抢占请求并需要 ConfirmStopped；Restart 在更高优先级完成后重新播放；同/低优先级不抢占；无停止请求或错误 ID 的 ConfirmStopped 被拒绝。
- 本地 Core 809/809、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [3dd505c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3dd505cc7105a10616ccc384b0a40730f0d41272) 的 [CircleCI](https://app.circleci.com/workflow/28cf3738-6019-4087-9105-8dc4e1696ad9) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests/GlobalAudioQueueTests 并构建 Host。未运行 MSFS 2024。

### 边界与下一步

- 当前实现的是“Host 驱动抢占请求 + 停止确认”的 Core 状态，不证明真实音频已被停止或实际播放已完成；`TryStartNext` 必须由宿主调用才能发现抢占需求。
- R13.02/R13.04/R13.08 继续 🔄，因为缺少真实音频、通道模型、片段恢复、PTT 和恢复/取消策略的完整实现；R13.07 仍未开始。
- 产品统计不变：44 模块 ☑️ 0、🔄 11、⚠️ 1、☐ 32；140 追踪项 ☑️ 0、🔄 37、⚠️ 1、☐ 102。下一步继续通道模型和角色音频设置/历史，或把 Core 播报状态接入未来语音适配器。


<a id="r1307-pause-history"></a>
## 2026-12-22 · MOD-27 / R13.07 · 手动暂停/恢复与播放历史（离线 Core）

**本轮继续 R13，在活动播报管理器中加入手动暂停/恢复和终态播放历史。没有真实音频或 Host 接入。**

### 本轮实现

- `PausePlayback(playbackId)` / `ResumePlayback(playbackId)` 只接受当前活动 ID。暂停后仍占用单输出活动槽，`TryStartNext` 返回 `PlaybackPaused`；重复暂停/恢复分别返回 `AlreadyPaused`/`NotPaused`。
- 抢占停止确认待处理时，暂停/恢复返回 `WaitingForStopConfirmation`，不能绕过停止确认。完成、失败、取消或确认停止会清除暂停状态。
- `PlaybackHistory` 保存终态尝试（Completed、Failed、Cancelled、Stopped），包含请求、播放 ID、开始/结束 UTC、状态和消息，按终态顺序返回副本，最多 1024 条。`ClearPlaybackHistory` 清空历史。
- 暂停/恢复是活动尝试的状态变化，不单独占历史条目；历史仅在内存中，不证明物理音频已播放。
- 仍未实现实际音频暂停/恢复、片段级恢复、通道并发、角色音色/音量、Host 或 TTS 接入；历史也不持久化。

### 验证

- 新增 4 项测试：暂停/恢复准确 ID 与单输出活动槽保持；暂停态也能进入抢占停止确认流程；完成/失败/取消/停止四类终态历史、时间戳、清理；历史上限 1024 条丢弃最旧条目。
- 本地 Core 813/813、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [f511e82](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f511e8207d0e105bf281e2b84fd21a14798d649f) 的 [CircleCI](https://app.circleci.com/workflow/f052e67f-effa-4d22-9a40-5f7d618ceeb5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests 并构建 Host。未运行 MSFS 2024。

### 边界与下一步

- R13.07 进入 🔄（手动暂停/恢复与历史已具备 Core 状态/内存记录，但无实际音频与 Host 集成）；产品完成勾选仍为 0。
- 产品统计：44 模块 ☑️ 0、🔄 11、⚠️ 1、☐ 32；140 追踪项 ☑️ 0、🔄 38、⚠️ 1、☐ 101。
- 下一步继续 R13 的通道模型、角色音色/音量与 Host/TTS 接入；R13.06 仍未开始。


<a id="r1306-role-settings"></a>
## 2026-12-22 · MOD-27 / R13.06 · 分角色音频设置（离线 Core）

**本轮增加分角色音色/音量/语速/风格的配置存储与校验。没有授权音色或其他实际音频能力。**

### 本轮实现

- 新增 `GlobalAudioSettings`、`AudioRoleProfile`、`AudioSettingsUpdateStatus`、`AudioSettingsUpdateResult`。
- 八个角色（ATC、副驾驶、机长、乘务长、客舱、系统警报、ATIS、试听）各自有配置：可选 VoiceId、音量 0–100、语速 0.5–2.0（仅本地输入范围）、可选 Style。默认 VoiceId/Style 为 null、音量 80、语速 1.0。
- `UpdateProfile` 校验角色、音量、有限语速、音色 ID 最长 128、样式最长 64；裁剪可选文本，空白归一为 null；非法输入不改变已有配置。`GetProfile`、`Snapshot`、`Reset` 提供读取、快照和恢复默认。
- VoiceId 只是调用方提供的字符串：没有授权音色列表、模型/参数支持或额度验证，不能据此声称豆包或其他供应商可用。未实现语言分支音色、通道映射、Host 设置界面、持久化或 TTS 消费；当前 `GlobalAudioManager` 不读取这些设置。

### 验证

- 新增 5 项 Core 测试：八角色默认值；文本归一与角色隔离；边界值；非法角色/音量/语速/长度不修改现有配置；Reset 恢复默认。
- 本地 Core 818/818、Host 30/30、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [f974596](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f974596fc09e47d251183d97e2e1e648289c24ea) 的 [CircleCI](https://app.circleci.com/workflow/a40b602d-8b2c-448a-8190-aa171914899f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioSettingsTests 并构建 Host。未运行 MSFS 2024。

### 边界与下一步

- R13.06 进入 🔄，但所有 R13 项都仍为进行中；产品完成勾选仍为 0。
- 产品统计：44 模块 ☑️ 0、🔄 11、⚠️ 1、☐ 32；140 追踪项 ☑️ 0、🔄 39、⚠️ 1、☐ 100。
- 下一步继续通道模型与单输出/同通道不重叠的衔接、语言分支音色和供应商授权验证，再接入 Host/TTS；当前设置只能在未来由适配器读取，不能独立产生声音。


<a id="r1306-host-audio-settings"></a>
## 2026-12-22 · MOD-27 / R13.06 · 分角色音频设置的 Host 界面与本地保存（离线 Host）

**本轮把分角色音频配置接入 WPF Host 和本机持久化，仍不产生实际语音。**

### 本轮实现

- 新增 `HostAudioSettingsWorkspace`：默认路径 `%LOCALAPPDATA%\ChineseAiAtcPro\audio-settings.json`，版本化 JSON；保存使用临时文件后替换。缺失文件使用默认配置；损坏、超大、版本不支持或含无效角色项时给出状态/告警，保留默认或有效项，不向 UI 抛异常。
- Host 新增“音频设置...”窗口，支持八个角色（ATC、副驾驶、机长、乘务长、客舱、系统警报、ATIS、试听）的 VoiceId、音量、语速、风格编辑、应用保存与全部恢复默认。MainWindow 启动时加载设置并在日志记录状态。
- 窗口明确标注：语音服务未接入，不能试听或产生真实语音；Voice ID 仅作本地输入，不验证供应商授权、模型或额度；通道映射、语言分支音色仍未实现。
- 没有实际 TTS、语音列表、Host 播放/暂停控制、音频历史窗口或 MSFS 2024 实机验证。

### 验证

- 新增 4 项 Host.Core 测试：缺失文件使用默认；保存后重开加载并保留角色配置；损坏 JSON 回退默认并告警；无效角色项跳过而有效项加载。
- 本地 Core 818/818、Host.Core 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [284ed3b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/284ed3b62208e0fd1a8b03bfd53c43ddc1dfce75) 的 [CircleCI](https://app.circleci.com/workflow/373a7ac4-df6d-4459-87a8-d7d4b93bd444) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。

### 边界与下一步

- R13.06 保持 🔄：真实语音服务、Provider 音色/额度验证、通道与语言分支、试听以及实际播放尚未实现。产品完成勾选仍为 0。
- 产品统计不变：44 模块 ☑️ 0、🔄 11、⚠️ 1、☐ 32；140 追踪项 ☑️ 0、🔄 39、⚠️ 1、☐ 100。
- 下一步继续授权音色/供应商状态、通道模型和实际 TTS/播放控制接入；当前窗口只保存本地配置。


<a id="r1306-language-voices"></a>
## 2026-12-22 · MOD-27 / R13.06 · 中英文分支音色配置（离线 Host/Core）

**本轮为角色音频配置增加中文/English 分支音色，仍不验证供应商音色，也不产生真实语音。**

### 本轮实现

- `AudioRoleProfile` 增加可选 `ChineseVoiceId` / `EnglishVoiceId`，默认 `VoiceId` 继续作为回退；`UpdateProfile` 校验三者长度并裁剪、空白归一为 null。
- `GlobalAudioSettings.GetEffectiveVoiceId(role, language)`：中文使用 ChineseVoiceId，否则默认 VoiceId；English 使用 EnglishVoiceId，否则默认 VoiceId；无效角色、未配置或无效语言返回 null。没有供应商授权、模型、额度或实际可用性验证。
- WPF“音频设置...”窗口增加中文/English Voice ID 输入；Host 本地 JSON 文件保持 schema v1，旧文件缺少新字段时按 null 读取；保存后三个音色字段往返保留。
- 仍没有实际 TTS、试听、Provider 音色列表、通道映射或语言分支音色的真实服务验证。

### 验证

- 新增 1 项 Core 测试（6 项设置测试）：语言覆盖优先、默认回退、未配置/无效角色返回 null；Host 往返测试覆盖默认/中文/English 三个 Voice ID。
- 本地 Core 819/819、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [022d3bd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/022d3bd52d98a47466f8ddffa7eaf6b533eeff0c) 的 [CircleCI](https://app.circleci.com/workflow/38fc0ccc-b341-43be-8768-2563a5acedd5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。

### 边界与下一步

- R13.06 保持 🔄；产品完成勾选仍为 0。语言分支只是配置层，不代表语音服务支持或音色已授权。
- 产品统计不变：44 模块 ☑️ 0、🔄 11、⚠️ 1、☐ 32；140 追踪项 ☑️ 0、🔄 39、⚠️ 1、☐ 100。
- 下一步继续 Provider 授权/可用状态、通道模型、实际 TTS 适配器和 Host 播放控制；在 Windows/凭据就绪前不得把配置窗口当作可用语音功能。


<a id="r1303-logical-channels"></a>
## 2026-12-22 · MOD-28 / R13.03 · 逻辑输出通道与按通道播放（离线 Core）

**本轮实现逻辑输出通道：每个通道至多一个活动播报，不同通道可并行。还没有角色通道设置、物理输出映射或真实音频。**

### 本轮实现

- `AudioRequest` 增加可选 `OutputChannel`（裁剪、最长 64 字符，空白表示默认通道，通道名按序数比较）。
- `GlobalAudioQueue` 增加 `TryPeekForChannel` / `TryDequeueForChannel`：按通道选择最高优先级、最旧且未过期的请求，仍使用同一个共享待播队列。
- `GlobalAudioManager` 改为每通道一个活动播报状态：
  - 默认通道保留 `TryStartNext`、`ActivePlayback`、`IsStopConfirmationPending`、`IsActivePlaybackPaused` 兼容语义；
  - 新增 `TryStartNextForChannel`、`ActivePlaybackForChannel`、`ActivePlaybacks` 和按通道的停止/暂停查询；
  - 同通道已有活动播报时返回 `PlaybackAlreadyActive`，更高优先级请求只对同通道触发 `InterruptionRequired`；
  - 抢占停止确认、暂停/恢复和完成/失败/取消仍只接受准确的 `playbackId`。
- 不同通道允许并行，因此调用方必须把不同通道映射到互不相同的物理输出；Core 不验证物理设备。角色到通道的设置、Host/TTS 物理输出绑定、PTT 和片段级恢复仍未实现。

### 验证

- 新增 4 项测试：通道内优先级与空白/裁剪归一；跨通道并行且同通道互斥；抢占只作用于同通道；Restart 后保持原通道。
- 本地 Core 823/823、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [44237b0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/44237b05174352e62abcdbcbaf592879af883919) 的 [CircleCI](https://app.circleci.com/workflow/cc3ac58e-9f18-4c17-93e6-f979e13719af) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests/GlobalAudioQueueTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。

### 边界与下一步

- R13.03 继续 🔄：逻辑通道已实现，但角色通道配置、物理输出绑定、设备断线失败、实际音频和同通道实机验证仍未完成。产品完成勾选仍为 0。
- 产品统计不变：44 模块 ☑️ 0、🔄 11、⚠️ 1、☐ 32；140 追踪项 ☑️ 0、🔄 39、⚠️ 1、☐ 100。
- 下一步把角色/通道映射接入 R13.06 设置和 Host，再接入实际 TTS/播放适配器。


<a id="r1306-role-channel"></a>
## 2026-12-22 · MOD-27 / R13.06 · 分角色输出通道配置（离线 Host/Core）

**本轮把逻辑输出通道接入角色设置和 Host 本地配置。仍然没有物理设备绑定或真实音频。**

### 本轮实现

- `AudioRoleProfile` 增加可选 `OutputChannel`：裁剪后最长 64 字符，空白归一为 null，表示使用 `GlobalAudioManager` 的默认通道。`UpdateProfile` 新增 `InvalidOutputChannel`，非法输入不修改现有配置。
- WPF“音频设置...”窗口增加“输出通道”输入；Host 本地 JSON 保存该字段，旧文件缺少字段时读取为 null（默认通道）。
- 通道值只是配置中的逻辑标识。当前 `GlobalAudioManager` 仍从每个 `AudioRequest.OutputChannel` 获取通道，不读取角色设置；Host/TTS 尚未把角色通道复制到请求，也没有物理输出设备绑定或验证。

### 验证

- 扩展 Core 设置测试：默认通道为 null、裁剪/空白归一、最大 64 字符、超长拒绝且不修改；Host 保存/重开测试验证角色通道往返。
- 本地 Core 823/823、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [7955286](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/795528641a68134e75082462faab1fcce37b7eee) 的 [CircleCI](https://app.circleci.com/workflow/e70d41d5-fe2e-4282-bbf4-c15e7e07bd8c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。

### 边界与下一步

- R13.06 继续 🔄；产品完成勾选仍为 0。产品统计不变：44 模块 ☑️ 0、🔄 11、⚠️ 1、☐ 32；140 追踪项 ☑️ 0、🔄 39、⚠️ 1、☐ 100。
- 下一步在 Host/TTS 适配器里把角色通道复制到请求并绑定真实物理输出，随后接入授权音色和实际播放；在设备就绪前不能把不同通道并行当作已验收音频。


<a id="r1001-airline-catalog"></a>
## 2026-12-22 · MOD-20 / R10.01、R10.02、R10.05 · 初始航司呼号目录（离线 Core）

**本轮开始 MOD-20，为已有的十家中文别名建立统一的航司身份目录，并让已知 ICAO 前缀的拉丁呼号能够回填规范航司名。**

### 本轮实现

- 新增 `AirlineCallsignCatalog` 与 `AirlineCallsign`。初始十家航司提供中文名、英文名、ICAO 三字码、IATA 二字码和英文无线电呼号：
  - 中国国际航空 / Air China / CCA / CA / AIR CHINA
  - 中国东方航空 / China Eastern Airlines / CES / MU / CHINA EASTERN
  - 中国南方航空 / China Southern Airlines / CSN / CZ / CHINA SOUTHERN
  - 海南航空 / Hainan Airlines / CHH / HU / HAINAN
  - 四川航空 / Sichuan Airlines / CSC / 3U / SI CHUAN
  - 厦门航空 / Xiamen Airlines / CXA / MF / XIAMEN AIR
  - 深圳航空 / Shenzhen Airlines / CSZ / ZH / SHENZHEN AIR
  - 山东航空 / Shandong Airlines / CDG / SC / SHANDONG
  - 春秋航空 / Spring Airlines / CQH / 9C / AIR SPRING
  - 吉祥航空 / Juneyao Airlines / DKH / HO / AIR JUNEYAO
- `AtcIntentParser` 对拉丁呼号提取三字母前缀并查询 ICAO 目录，命中时设置 `ReportedAirline` 为规范中文名；旧的中文别名解析保持不变。两字母 IATA 前缀（如 CA1234）不作为语音呼号映射；未知三字码不猜测航司。
- 这是十家航司初始子集。未实现完整全国航司库、英文无线电名称识别、中英文读法、航班数字读法与匹配、发音、音频和最终核实。R10.01/R10.02/R10.05 进入 🔄，R10.03/R10.04 仍未开始。

### 数据来源交叉核对

初始目录的代码和英文无线电呼号依据公开来源交叉核对，最终产品仍须用授权的完整数据核实：

- [IATA Current Airline Members](https://www.iata.org/en/about/members/airline-list/)（Air China、China Eastern、China Southern、Shandong、Juneyao 官方成员页）
- [CAAC 东航云南无线电呼号公示](http://www.caac.gov.cn/XXGK/XXGK/TZTG/201511/t20151103_10703.html)（CES / CHINA EASTERN）
- [FAA JO 7340.2 Chapter 3](https://www.faa.gov/air_traffic/publications/atpubs/cnt_html/chap3_section_1.html)（CHINA EASTERN、HAINAN、SHANDONG、SI CHUAN、XIAMEN AIR、SHENZHEN AIR、AIR SPRING、AIR JUNEYAO 等）
- [Xiamen Airlines 官方条件](https://cargo.xiamenair.com/Cargo/upload/files/CommonFiles/GCOCE_Xiamen%20Airlines%20General%20Conditions%20of%20Carriage%20for%20Cargo_V1R13.pdf)（MF / CXA）
- [日本国土交通省春秋航空公示](https://www.mlit.go.jp/report/press/kouku04_hh_000056.html)（9C / CQH）
- [List of airlines of China](https://en.wikipedia.org/wiki/List_of_airlines_of_China)（AIR CHINA 等公开呼号交叉核对；非最终官方核验）

### 验证

- 新增 11 个测试用例：十家航司的 ICAO 呼号识别；未知三字码与 IATA 前缀不虚构航司；目录区分 IATA/ICAO、大小写查询和呼号查询。本地 Core 834/834、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [00a233d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/00a233dbbaf02b38dc471d5d4b4d19e3a200da0b) 的 [CircleCI](https://app.circleci.com/workflow/624725f5-11fd-43a5-8c01-7c55bde44825) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。
- 未运行 Windows 桌面或 MSFS 2024；R10.02 仍只是部分核实/目录层实现，不能声称为完整发音或语音验收。

### 边界与下一步

- MOD-20 从 ☐ 进入 🔄；R10.01/R10.02/R10.05 进入 🔄；R10.03/R10.04 仍未开始。产品完成勾选仍为 0。
- 产品统计：44 模块 ☑️ 0、🔄 12、⚠️ 1、☐ 31；140 追踪项 ☑️ 0、🔄 42、⚠️ 1、☐ 97。
- 下一步扩展完整国内航司数据、英文无线电名称与数字读法、语音呼号匹配和航司核实流程；音频真实 TTS 仍受外部服务阻塞。


<a id="r1005-english-callsigns"></a>
## 2026-12-22 · MOD-20 / R10.05 · 英文无线电呼号识别（离线 Core）

**本轮继续 MOD-20，让已核对的英文无线电呼号进入解析器；尚未实现读法输出、航班号匹配或完整官方核实。**

### 本轮实现

- `AtcIntentParser` 从 `AirlineCallsignCatalog.RadioCallsign` 构建英文呼号识别，支持 `Air China 1234`、`China Eastern 2345`、`Xiamen Air 6789`、`Air Spring 9012` 等十家航司的英文口头呼号，并把 `ReportedAirline` 映射为规范中文名。
- 英文名称匹配优先于其内部较短的拉丁呼号匹配，避免 `Xiamen Air 6789` / `Shenzhen Air 7890` 同时产生 `AIR6789` 候选而导致误判；仍只在唯一呼号对应唯一航司时报告，冲突时保持不可信。
- `Callsign` 仍保留去掉空格的呼号表面形式（例如 `AIRCHINA1234`）；未做中英文读法输出、航班数字读音/匹配、别名到航空器会话呼号的规范化，也未完成十家航司全部官方核实。

### 验证

- 新增 10 个英文无线电呼号 DataRow 测试，并继续通过既有中文别名、ICAO、IATA 区分和冲突测试。
- 本地 Core 844/844、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [1be4a85](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/1be4a85ae5e2f2c99fb5a11a7c9538a422be1581) 的 [CircleCI](https://app.circleci.com/workflow/835676d4-8211-4a22-ad97-1f4ea5d86fc2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。未运行 MSFS 2024。

### 边界与下一步

- R10.02/R10.05 继续 🔄；R10.03/R10.04 仍未开始；R10.01 仍是十家初始子集。产品完成勾选仍为 0。
- 产品统计不变：44 模块 ☑️ 0、🔄 12、⚠️ 1、☐ 31；140 追踪项 ☑️ 0、🔄 42、⚠️ 1、☐ 97。
- 呼号来源仍以公开 IATA/CAAC/FAA 交叉核对为依据，最终产品须完成授权完整航司库与读音核实；同时应把别名规范化接入会话匹配。


<a id="r1003-readout"></a>
## 2026-12-22 · MOD-20 / R10.03、R10.04 · 呼号称读与规范化（离线 Core）

**本轮增加呼号拆分/规范化键和中英文数字读法文本；没有接入 TTS，也没有改会话匹配。**

### 本轮实现

- 航司目录增加中文简称（沿用现有解析别名：国航、东航、南航、海航、川航、厦航、深航、山航、春秋、吉祥）。
- `TryResolveCallsign` 支持 ICAO 三字码、中文全称/简称及英文无线电呼号前缀，拆分出航司和确切航班号；保留前导零和可选尾字母；IATA 二字码前缀不识别。
- `TryNormalizeCallsign` 返回 `ICAO + 航班号` 规范化键，供未来呼号匹配使用。
- `AirlineCallsignReadout.TryRead` 输出文本：中文示例 `国航幺两三四`（使用洞/幺/两等无线数字），English 示例 `AIR CHINA one two three four`。尾字母读法暂不支持，未接入 TTS。
- `AtcSessionManager` 尚未使用规范化键匹配会话呼号，避免在未同步清理许可/复诵上下文前改变路由语义；别名匹配集成仍待后续。

### 验证

- 新增 22 个测试用例：11 种呼号形式规范化、IATA/未知/缺号拒绝、9 组中英文读法、IATA/未知/尾字母/无效语言拒绝；既有解析和会话测试继续通过。
- 本地 Core 866/866、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [6545427](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/654542788f31ec5cbc8e6ebc688e990d2e080595) 的 [CircleCI](https://app.circleci.com/workflow/e24963a9-6a4e-4c1d-b088-01973d4f2d59) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。未运行 MSFS 2024。

### 边界与下一步

- R10.03/R10.04 进入 🔄；产品完成勾选仍为 0。产品统计：44 模块 ☑️ 0、🔄 12、⚠️ 1、☐ 31；140 追踪项 ☑️ 0、🔄 44、⚠️ 1、☐ 95。
- 下一步将规范化键接入会话匹配并同步许可/复诵/审计链路的呼号一致性校验，补齐尾字母读音、官方中文无线电呼号核实和实际 TTS。


<a id="r1004-alias-matching"></a>
## 2026-12-22 · MOD-20 / R10.04 · 会话与复诵的航司别名匹配（离线 Core）

**本轮把上一轮呼号规范化键接入会话路由和复诵校验，使同一航班的已知中文/英文/ICAO 呼号可互通。**

### 本轮实现

- `AtcSessionManager` 与 `ReadbackVerifier` 使用 `AirlineCallsignCatalog.TryNormalizeCallsign` 比较呼号；未知格式回退到去空白、忽略大小写。IATA 二字码前缀仍不匹配 ICAO。
- `AtcSession.ProcessPilotMessage` 在请求呼号与航空器呼号规范化后相同的情况下，把解析出的请求呼号改写为会话的航空器呼号。响应的 callsign、历史、复诵和许可上下文因此保持一致。
- `ReadbackVerifier` 接受中文/英文/ICAO 别名回读；不同航空器或不同航班仍判错。`AtcSessionManager` 按航空器键和按呼号路由都支持已知别名。
- 运营许可门 `OperationalClearanceGate` 仍保持精确呼号安全检查；调用方仍需用会话呼号构造 proposal/evidence，不在此轮放宽。

### 验证

- 新增 4 个测试：别名经航空器键/呼号路由并返回会话呼号；中文注册呼号被 ICAO 别名匹配；IATA 前缀不匹配；中文和英文别名复诵均判正确。旧测试中将“国航1234”视为 CCA1234 错误呼号的预期已更新为不同航司叫错。
- Windows 核心回归过滤器新增 `ReadbackVerifierTests`、`ReadbackCorrectionTests`。
- 本地 Core 870/870、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [06fc93f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/06fc93f9283fd3d9ebbe9f8c591b419a6769c7bd) 的 [CircleCI](https://app.circleci.com/workflow/39f5a306-bd72-40fa-b1f6-68c7560a94fc) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 AtcSessionManagerTests、ReadbackVerifierTests、ReadbackCorrectionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。未运行 MSFS 2024。

### 边界与下一步

- R10.04 继续 🔄；R10.03 仍需官方中文无线电呼号及尾字母读音核实。产品完成勾选仍为 0。
- 产品统计不变：44 模块 ☑️ 0、🔄 12、⚠️ 1、☐ 31；140 追踪项 ☑️ 0、🔄 44、⚠️ 1、☐ 95。
- 下一步处理实际 TTS/音频适配、呼号尾字母读音和官方 AL 数据核实，并继续 MOD-20 的完整航司库。


<a id="r1004-suffix-readout"></a>
## 2026-12-22 · MOD-20 / R10.03、R10.04 · 航班号尾字母读法（离线 Core）

**本轮补齐呼号称读中航班号尾部字母的 ICAO 标准读法；数字读法和前缀匹配沿用上一轮。**

### 本轮实现

- `AirlineCallsignReadout.TryRead` 的输入支持 `CCA1234A`、`国航0123Z`、`Air China 0123Z` 等含尾字母形式；尾字母按 ICAO 英语字母表（ALFA、BRAVO、…、ZULU）读出。
- 数字继续按所选语言逐位发音并保留前导零：中文使用洞/幺/两等，English 使用 zero/one 等；尾字母在两种语言中都按 ICAO 英语标准读出。
- 中文呼号前缀仍使用现有产品别名（国航/东航/…），不是最终官方中文无线电呼号核实；完整航司库、官方核实和真实 TTS 尚未完成。

### 依据

- [中国民航局无线电通话规范公开材料](http://www.caac.gov.cn/HDJL/YJZJ/202509/P020250916406588767854.pdf)及[民航无线电通话规范说明](http://ats.atmb.net.cn/UploadFiles/20220411100223500.pdf)：航班号字母按 ICAO 英语字母标准逐位读，数字按中文/English标准逐位读。
- 这是 Core 文本规则，不代表 Windows 语音或已授权航司呼号已验证。

### 验证

- 新增 4 个读法 DataRow，并替换原先“尾字母不支持”的拒绝断言；新增尾字母的中文和 English 示例验证。
- 本地 Core 874/874、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [41592a1](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/41592a1e7e0081a34141b062f0261e68d00e5640) 的 [CircleCI](https://app.circleci.com/workflow/baf65b0b-6f69-40df-ab39-3d328957818c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。未运行 MSFS 2024。

### 边界与下一步

- R10.03/R10.04 继续 🔄；产品完成勾选仍为 0。统计不变：44 模块 ☑️ 0、🔄 12、⚠️ 1、☐ 31；140 追踪项 ☑️ 0、🔄 44、⚠️ 1、☐ 95。
- 下一步扩展完整国内航司库、核实官方中文无线电呼号与英文发音、接入 TTS/音频；当前读法仍为文本规则。


<a id="r1002-chinese-callsigns"></a>
## 2026-12-22 · MOD-20 / R10.02、R10.03 · 中文无线电台呼号（离线 Core）

**本轮纠正中文读法：把航司中文电台呼号与产品常用简称分开，并使用公开资料交叉核对的电台呼号。**

### 本轮实现

- `AirlineCallsign` 增加 `ChineseRadioCallsign`，保留 `ChineseShortName` 作为常用简称。十家初始航司的中文电台呼号：国航、东方、南方、海南、四川、白鹭、深圳、山东、春秋、吉航。
- `AtcIntentParser` 的中文航司识别改为目录驱动，接受中文全称、常用简称及中文电台呼号（例如 `东方2345`、`南方3456`、`白鹭6789`、`吉航0123`）；既有的中文常用简称仍可解析。中文读法使用 `ChineseRadioCallsign`，例如 `CES2345` 中文读作 `东方两三四五`。
- 英文无线电呼号、ICAO/IATA 区分、尾字母读法和会话/复诵别名匹配保持原规则。`FindByChineseAlias` 用于匹配中文全称、常用简称和电台呼号。

### 数据来源与剩余核实

- [中文维基百科中国大陆航空公司列表](https://zh.wikipedia.org/zh-cn/%E4%B8%AD%E5%9B%BD%E5%A4%A7%E9%99%86%E8%88%AA%E7%A9%BA%E5%85%AC%E5%8F%B8%E5%88%97%E8%A1%A8)列出十家航司的中文呼号。
- [CAAC 关于东方航空云南有限公司的公示](http://www.caac.gov.cn/XXGK/XXGK/TZTG/201511/t20151103_10703.html)确认 CES 中文呼号“东方”、英文“CHINA EASTERN”；[民航资源网转载的吉祥航空许可公示](http://www.ccaonline.cn/hqtx/129256.html)记载中文呼号“吉航”（英文当时为 Juneyao Airlines；当前 FAA 资料为 AIR JUNEYAO）。
- 公开资料对个别航司（如吉祥航空）存在差异，尚未取得针对全部十家的最终授权核实；R10.02/R10.03 继续 🔄。

### 验证

- 新增 20 个测试用例：8 个中文电台呼号解析 DataRow、3 个中文电台呼号规范化 DataRow、9 个中文读法 DataRow，以及目录中文别名查询扩展；总测试数 894。
- 本地 Core 894/894、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [9d21674](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9d21674e3c9d8066b530b99400e93a0a487f2d55) 的 [CircleCI](https://app.circleci.com/workflow/f0b11504-2f41-4098-bd19-0214214f5713) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。未运行 MSFS 2024。

### 边界与下一步

- 产品统计不变：44 模块 ☑️ 0、🔄 12、⚠️ 1、☐ 31；140 追踪项 ☑️ 0、🔄 44、⚠️ 1、☐ 95。产品完成仍为 0。
- 下一步完成官方中文/英文电台呼号最终核实、完整国内航司库，并接入 TTS/语音播放；当前仍为 Core 文本与匹配能力。


<a id="acc-backbone-v1"></a>
## 2026-12-22 · MOD-04 / R02.04、R17.04 · 全国原创区调骨干第一批（离线 Core 数据）

**本轮开始 MOD-04。正式频率主数据第一次填充区调骨干层；机场和终端席位仍为空，不能视为全国区调完成。**

### 本轮实现

- `data/frequency-plan.json` 升级为 `planVersion=0.2.0`：
  - 7 个模拟管制大区；
  - 85 个既有候选城市 + 182 个机场服务区 = 267 个城市/服务区节点；
  - 每个节点 1 个 ACC 区调扇区，共 267 个启用扇区；
  - 267 个频率，130.000–136.650 MHz，25 kHz 步长，COM1，全局唯一；
  - 534 条项目原创区调交接边；
  - 机场和终端席位仍为 0，机场→终端→ACC 路线仍为 0。
- 182 个未有城市标签的机场各建立项目定义的 `CN-CITY-SVC-*` 服务区节点；它不是真实行政城市或真实区调边界的认定。
- 拓扑为七地区枢纽—辐射网络加七枢纽环：北京、沈阳、上海、广州、成都、西安、乌鲁木齐。详细规则、来源和限制见 [FREQUENCY_NETWORK_DESIGN.md](FREQUENCY_NETWORK_DESIGN.md)。
- 新增可复现生成器 `tools/generate_national_frequency_plan.py`，只读取项目机场目录和城市候选文件；不访问真实频率数据库。
- 生成结果通过 `FrequencyPlanValidator` 的 0 错误校验；唯一警告是 `CATALOGUE_NOT_POPULATED`（尚无机场/终端条目）。

### 验证

- 新增 4 项 `NationalAccBackboneTests`：7 地区/267 节点并覆盖 270 机场；267 条频率合规且全局唯一；534 条交接边连通且每个目标都有路由；验证器仅有预期的机场空缺警告。
- 本地 Core 898/898、Host 34/34、Python 报告 11/11 通过；WPF Host Release 构建 0 警告、0 错误；代码提交 [02f561b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/02f561ba4a250f164c617911a9cbfb3d23f027b9) 的 [CircleCI](https://app.circleci.com/workflow/2a16fc47-b400-45ac-bdb5-37c08fbc76be) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 NationalAccBackboneTests，Host 构建与 Host.Core 回归通过。未运行 Windows/MSFS 2024。未运行 Windows/MSFS 2024。

### 边界与下一步

- MOD-04 由 ☐ 进入 🔄；R02.04、R17.04 进入 🔄；R02.07 仍为 ☐（机场→终端→ACC 正式路线未建立）。产品完成勾选仍为 0。
- 产品统计：44 模块 ☑️ 0、🔄 13、⚠️ 1、☐ 30；140 追踪项 ☑️ 0、🔄 46、⚠️ 1、☐ 93。
- 下一步验证 270 个模拟器机场标识并补机场/终端席位，再建立机场到区调的正式交接路线；当前枢纽和频率属于项目原创骨干，不是真实扇区或最终路由。


<a id="frequency-coverage-report"></a>
## 2026-12-22 · MOD-04 / R02.08 · 频率计划覆盖报告（离线 Core/CLI）

**本轮补上正式频率计划的覆盖/缺项报告，避免把区调骨干误报成全国覆盖。**

### 本轮实现

- 新增 `FrequencyPlanCoverageReport`、`FrequencyPlanCoverageStage` 和 `FrequencyPlanCoverageReportBuilder`；报告覆盖阶段、目标/已登记机场、机场标准席位、城市/服务区节点、ACC 扇区、有效频率、未配置/无效频率、交接路线、校验问题。
- Demo 新增 `frequency-coverage [--markdown]`，从应用输出目录读取 `data/frequency-plan.json` 并输出 JSON 或 Markdown。
- 当前正式计划 0.2.0 报告为“仅区调骨干”：机场 0/270、机场标准席位 0/1350、城市/服务区节点 267、ACC 267、有效 ACC 频率 267、未配置/无效频率 0、区调交接路线 534、校验 0 错误/1 警告。
- 报告明确写出“不表示 MSFS 2024 实机/Windows Host/真实 COM 可用”；`AccBackboneOnly` 不等于完整覆盖。

### 验证

- 新增 4 项测试：正式 ACC 骨干覆盖数字与部分阶段；样例计划完整时判 Complete；非法频率计数并阻断完整；Markdown 不冒充全国覆盖。
- 本地 Core 902/902、Host 34/34、Python 报告 11/11 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误；代码提交 [ad8afbb](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ad8afbb72b8665ccc58a14c92f9e66fb26ffa20a) 的 [CircleCI](https://app.circleci.com/workflow/337e7b52-3a40-4cfc-aea5-1ecca772d5da) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 NationalAccBackboneTests 与 FrequencyPlanCoverageReportTests，Host 构建与 Host.Core 回归通过。未运行 MSFS 2024。未运行 MSFS 2024。

### 边界与下一步

- R02.08 继续 🔄；产品统计不变：44 模块 ☑️ 0、🔄 13、⚠️ 1、☐ 30；140 追踪项 ☑️ 0、🔄 46、⚠️ 1、☐ 93；产品完成 0。
- 下一步仍需验证 270 个模拟器机场标识并加入机场/终端席位，随后建立机场→终端→ACC 正式交接路线；当前覆盖报告只能诚实显示骨干层。


<a id="airport-frequency-v2"></a>
## 2026-12-23 · R02.05、R02.07 · 机场频率与全国频率网络写入 schema v2

**用户明确要求机场频率也要写入。** 频率编制不等待 MSFS 机场设施证据；模拟器绑定仍独立核验。此前把 `simAirportIdent` 必填和频率计划绑定是错误耦合，本轮纠正。

### 本轮实现

- 正式 [frequency-plan.json](../data/frequency-plan.json) 升级为 **schema v2 / planVersion 0.3.0**：
  - 机场行使用项目机场目录 ID `airportRecordId`，`simAirportIdent` 可为空；
  - 270 个机场、1350 个启用标准席位（每场 DEL/GND/TWR/DEP/APP）；
  - 1350 个机场原创频率（118.000–125.100 MHz，25 kHz，COM1，同一地区内唯一，跨地区按规则复用）；
  - 原有 267 个 ACC 扇区、267 个 ACC 频率（130.000–136.650 MHz，全局唯一）继续保留；
  - 1617 个启用频率、2424 条交接路线（534 条区调 + 1890 条机场/终端）；
  - 267 个城市/服务区全部引用各自机场的 DEP/APP 终端席位。
- schema v2 要求 `airportRecordId`；v1 schema 保留，v1 机场仍要求模拟器标识；`FrequencyPlanValidator` 同时接受 v1/v2，并检查新字段唯一性。
- 生成器更名为 [generate_national_frequency_plan.py](../tools/generate_national_frequency_plan.py)；生成器只读项目机场目录和城市节点候选，不读取真实频率或 MSFS 频率字段。
- [频率网络设计](FREQUENCY_NETWORK_DESIGN.md)更新为完整机场/终端/区调网络的规则与边界。
- 覆盖报告现在对频率计划范围报告 270/270 机场、1350/1350 标准席位、0 个未配置频率、0 错误/0 警告；MSFS 绑定账本仍为 0/270，不能将频率计划完整解释为实机验收。

### 验证

- 新增 6 项测试：3 项机场计划测试（项目键与五席位、地区频率唯一、机场/终端/ACC 路线与终端引用）和 3 项 schema 兼容测试（v2 无模拟器标识通过、v1 仍要求模拟器标识、v2 缺 `airportRecordId` 拒绝）。
- 更新既有 ACC 骨干和覆盖报告测试。本地 Core **908/908**、Host **34/34**、Python 报告 **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误；代码提交 [9bd1167](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9bd1167934838e40b9713c27611aec188acceaf8) 的 [CircleCI](https://app.circleci.com/workflow/c688bff2-b1c0-4ef7-8403-7555a01cb931) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 NationalAirportFrequencyPlanTests，Host 构建与 Host.Core 回归通过。未运行 Windows Host/COM 实机或 MSFS 2024。
- 未新增产品检查项、未改变产品勾选边界。

### 状态与边界

- R02.05（MOD-03）与 R02.07（MOD-04）从 ☐ 进入 🔄；MOD-03、MOD-04 已是 🔄。R02.04、R17.04 继续 🔄。
- 产品统计：44 模块 ☑️ 0、🔄 13、⚠️ 1、☐ 30；140 追踪项 ☑️ 0、🔄 48、⚠️ 1、☐ 91；产品完成仍为 0。
- 频率数据完整不代表产品项全部验收：Host 读取正式计划、APRON/并席、按实际航线的逐段覆盖、真实 COM 和 MSFS 2024 实机兼容性仍待完成。


<a id="development-acceptance-2026-12-23"></a>
## 2026-12-23 · 开发/电脑验证双轨口径与首批开发验收

用户确认把清单拆成两轨：**开发完成**与**电脑操作验证任务**。这样可以看出哪些功能已经写完，哪些必须拿到 Windows 电脑、MSFS 2024、真实 COM、豆包、云服务或安装环境中验证。

### 开发验收口径

- ☑️ 仅表示开发完成：实现、功能测试、本地兼容性/数据校验、技术文档、main 提交和 CI 证据齐备。
- ☑️ 不代表实机、模拟器、真实 COM、语音服务或外部账户验证通过。
- 需要电脑操作的任务统一进入 [PC_VERIFICATION.md](PC_VERIFICATION.md)，当前 **0/18 已验证**；其中 **4 项可开始**，其余等待开发完成。
- 正式发布仍须完成 [PHASE_GATES.md#deferred-live-checks](PHASE_GATES.md#deferred-live-checks) 的 AIRMAP-001 至 004、LIVE-01 至 05。

### 首批开发完成（2026-12-23）

以下五项在最新代码/数据与 CI 证据下按开发口径验收；涉及实机读数的部分仍保持待电脑验证：

| 项目 | 开发完成依据 |
|---|---|
| R02.01 大陆运输机场目录 | 270 条机场目录记录及目录校验/测试；MSFS 设施绑定另列 PC-01 |
| R02.04 终端及 ACC 扇区 | 267 个城市/服务区终端引用、267 个 ACC 扇区和邻接/交接数据；实机交接另列电脑验证 |
| R02.05 原创频率赋值 | 270 个机场、1350 个标准席位和 1617 个启用频率均为项目原创并通过验证；真实 COM 另列 PC-03/PC-06 |
| R02.06 版本、频率间隔和冲突校验 | schema v1/v2、25 kHz/8.33 kHz 校验、地区重复与合并席位检查及回归测试 |
| R02.07 机场至终端至区调的交接路线 | 1890 条机场/终端路线 + 534 条区调路线，终端引用与交接目标校验；实际航线和实机交接另列 PC-06/PC-07 |

依据：main 提交 [`9bd1167`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9bd1167934838e40b9713c27611aec188acceaf8) 的 [CircleCI workflow c688bff2](https://app.circleci.com/workflow/c688bff2-b1c0-4ef7-8403-7555a01cb931) 三项成功；Core 908/908、Host 34/34、Python 11/11，WPF/Demo 构建 0 警告 0 错误。**这是开发验收，不是实机验收。**

### 计数

- 开发完成：44 个模块为 ☑️ 1、🔄 12、⚠️ 1、☐ 30；140 个追踪项为 ☑️ 5、🔄 43、⚠️ 1、☐ 91。
- 电脑/外部验证：0/18 已验证；4 项可开始（PC-01 机场设施扫描、PC-02 Host/Bridge 连接、PC-03 COM 主备读回、PC-04 机场几何/地景）。
- 完整产品验收仍为 0/44 模块；开发完成模块不等于发布验收模块。
- 没有新增或删除需求编号，没有把实机验证任务算作已完成。


<a id="r0208-coverage-panel"></a>
## 2026-12-23 · MOD-02 / R02.08 · Host 缺项与覆盖面板

**R02.08 完成开发验收。** 覆盖面板现已把正式频率计划和机场设施映射两份报告接入 Windows Host。

### 本轮实现

- 新增 `HostCoverageWorkspace`：从 Host 输出目录的 `data/frequency-plan.json`、`airport-catalog.json`、`msfs-airport-mapping.json` 独立读取并生成两份覆盖报告；任一文件缺失或损坏时只清除对应报告，另一份仍显示。
- 新增 WPF `CoverageWindow`，包含“频率计划”和“机场设施映射”两页：
  - 频率计划：阶段、机场/标准席位、城市/服务区、267 个 ACC、1617 个有效频率、未配置/无效频率、2424 条路线、校验错误/警告和问题列表；
  - 机场设施映射：设施/场景核验与待处理数量、匹配状态、五类几何能力计数、未解决机场列表。
- MainWindow 增加“覆盖面板...”入口；Host 工程复制正式频率计划到输出目录。
- `FrequencyPlanCoverageReport` 增加 `AssignedFrequencyCount`，现为 1350 个机场频率 + 267 个 ACC 频率 = 1617；Markdown/JSON/CLI 同步显示。
- 面板不连接 MSFS，不把 0/270 的 MSFS 设施绑定写成 0/270 机场频率；机场设施映射显示“未实机核验”，频率计划显示其自身数据完整。
- 新增电脑验证任务 PC-19（Host 覆盖面板视觉核对），当前 0/19 已验证、5 项可开始。

### 验证

- 新增 3 项 `HostCoverageWorkspace` 测试：本地正式频率计划与映射账本生成两报告；缺失目录警告但不抛出；频率计划 JSON 损坏时保留机场映射报告。
- 更新 Core 覆盖报告测试，加入总有效频率 1617。
- 本地 Core **908/908**、Host.Core **37/37**、Python 报告 **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [40562d1](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/40562d11ed37bd32395d314c5c6123f63592e4a9) 的 [CircleCI](https://app.circleci.com/workflow/849a0525-34c8-4c59-8124-29d6009ff42a) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。未运行 Windows 桌面人工操作或 MSFS 2024。

### 状态

- R02.08 由 🔄 进入 ☑️（仅开发口径）；MOD-02 仍为 🔄。
- 开发统计：44 模块 ☑️ 1、🔄 12、⚠️ 1、☐ 30；140 追踪项 ☑️ 6、🔄 42、⚠️ 1、☐ 91。
- 电脑验证：0/19，已验证 0；5 项可开始（PC-01 至 PC-04、PC-19）。
- 完整产品验收仍为 0/44 模块；PC-19 的界面视觉核对仍待用户 Windows 操作。


<a id="r0203-seat-merge"></a>
## 2026-12-23 · MOD-05 / R02.03 · APRON/GND 机坪合并席位

**R02.03 完成开发验收。** 270 个机场现在具备六个逻辑席位，并以项目默认策略把 APRON 合并到 GND 通信组。

### 本轮实现

- 每个机场新增启用 APRON 席位；APRON 与 GND 使用同一项目频率、25 kHz/COM1，并双向声明 `combinedWithPositionIds`。
- 机场席位链更新为 DEL→APRON→GND→TWR→DEP→ACC 和 ACC→APP→TWR→GND→APRON；每个机场 9 条交接路线。
- 数据基线：270 机场、1620 个机场逻辑席位、1350 个机场通信组、267 ACC、1617 个启用频率、2964 条路线；机场通信组频率仍为每地区唯一，跨地区复用；总有效频率保持不变，APRON 不额外消耗频率。
- `FrequencyPlanValidator` 增加合并组校验：同一机场、全部启用、双向互认、同一频率/间隔/COM 设备；拒绝单边合并、频率不一致、跨机场或含停用席位的组合。
- `FrequencyPlanCoverageReport` 增加逻辑席位与通信组计数；Host 覆盖面板同步显示 1620 个逻辑席位、1350 个通信组和 1617 个有效频率。
- 频率计划版本升至 0.4.0；schemaVersion 仍为 2。生成器更新后不读取真实频率或 MSFS 频率字段。

### 验证

- 新增 3 项合并组校验测试：单边合并、频率不一致、合并组含停用成员。
- 更新机场规划和路线测试：每场 6 个逻辑席位、5 个通信组、9 条路线，APRON/GND 双向互认。
- 本地 Core **911/911**、Host.Core **37/37**、Python 报告 **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [23627c6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/23627c621eb412ee8fe488eebaa46551a99506ef) 的 [CircleCI](https://app.circleci.com/workflow/afd8069c-705a-444d-a66c-6609a1de01ec) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。未运行 Windows Host/COM 实机或 MSFS 2024。

### 状态

- R02.03 由 ☐ 进入 ☑️（仅开发口径）；MOD-05 仍因 R01.02 进行中而保持 🔄。
- 开发统计：44 模块 ☑️ 1、🔄 12、⚠️ 1、☐ 30；140 追踪项 ☑️ 7、🔄 42、⚠️ 1、☐ 90。
- 电脑验证保持 0/19，5 项可开始；完整产品验收仍为 0/44 模块。
- PC-06 已补充 APRON/GND 并席组不重复调谐、但保留逻辑交接的实机核对要求。


<a id="r0102-seat-phraseology"></a>
## 2026-12-23 · MOD-05 / R01.02 · 七类席位中文专业用语库

**R01.02 完成开发验收。** 七个管制席位现在有明确的项目原创中文专业用语库，并接入 Core 首次联系回复。

### 本轮实现

- 新增 `SeatPhraseologyProfile`、`SeatPhraseologyExample` 和 `SeatPhraseologyLibrary`：
  - DEL 放行、APRON 机坪、GND 地面、TWR 塔台、DEP 离场、APP 进近、ACC 区域管制；
  - 每个席位有中文名、英文名、首次联系提示和至少两条飞行员/管制员标准用语示例；
  - 示例全部为项目原创中文模拟通话，保留安全门控标记，不包含未经验证的起飞、着陆、推出或滑行许可。
- `AtcResponseEngine` 的 CheckIn 回复按席位追加首次联系提示；原有“报告当前高度、位置及飞行意图”和英文模式保持兼容。
- 用语库中的示例覆盖首次联系、离场许可申请、推出开车、滑行、准备起飞、复飞、离场/进近/区调联系和高度/速度报告。
- 未新增虚构的 OPERATIONAL 许可、真实频率或第三方语音；实际 TTS 播放仍属后续电脑验证。
- MOD-05 的两个子项 R01.02、R02.03 均完成，模块转为开发完成。

### 验证

- 新增 8 项 `SeatPhraseologyLibraryTests`：七席均由同一库覆盖、每席至少两条中文示例、控制员示例不伪造起飞/着陆许可、CheckIn 对七席分别追加对应提示。
- 本地 Core **919/919**、Host.Core **37/37**、Python 报告 **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [67f107d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/67f107d83826db335d61f86ce5bb9900261c206e) 的 [CircleCI](https://app.circleci.com/workflow/035e677d-7dc6-45fd-a57b-06258bcde37c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。未运行 Windows Host/COM 实机或 MSFS 2024。
- 未新增电脑验证任务；七席实际语音播放仍由既有 PC 任务覆盖。

### 状态

- R01.02 由 🔄 进入 ☑️（仅开发口径）；MOD-05 由 🔄 进入 ☑️（开发口径）。
- 开发统计：44 模块 ☑️ 2、🔄 11、⚠️ 1、☐ 30；140 追踪项 ☑️ 8、🔄 41、⚠️ 1、☐ 90。
- 电脑验证保持 0/19，5 项可开始；完整产品验收仍为 0/44 模块。


<a id="r0202-airport-status"></a>
## 2026-12-23 · MOD-02 / R02.02 · 机场身份、省区、模拟器标识及状态

**R02.02 完成开发验收。** 本轮是开发完成度审计并补充边界测试，未新增模拟器标识或定期航班数据。

### 本轮核对

- `AirportCatalogRecord` 具备稳定 ID、机场名称、省区/直辖市（`ProvinceOrMunicipality`）、民航地区（`CaacRegion`）、机场目录状态（`AirportStatus`）、定期航班状态（`ScheduledServiceStatus`）、模拟器标识（`SimulatorAirportIdent`）及模拟器匹配状态（`SimulatorMatchStatus`）。
- `AirportCatalogValidator` 已校验：
  - 270 个 ID 按目录顺序唯一，机场名称唯一；
  - 省区和民航地区必须在项目允许列表中；
  - 机场必须是 `licensed-transport-airport`；
  - 定期航班状态只能为已通航、无定期航班或未逐机场核验；
  - 模拟器匹配状态只能为未验证、已核验匹配或无匹配；
  - `verified-match` 必须有模拟器标识，未验证记录不得预填标识；
  - 保留来源页码和 URL，未核验城市映射不得预填城市/来源。
- 当前数据：270 条机场身份记录；模拟器标识仍为 0/270；定期航班逐机场状态仍全部为 `not-individually-verified`；城市关联 88 条已核验、182 条未核验。它们是诚实的数据待验状态，不是编造值。实际 MSFS 设施绑定仍由 **PC-01** 电脑验证处理。
- 新增 4 项 `AirportCatalogTests`：省区/民航地区/机场状态非法、定期航班/模拟器状态非法、`verified-match` 缺标识、单条验证记录可接受且不替其他机场填值。

### 验证

- 本地 Core **923/923**、Host.Core **37/37**、Python 报告 **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。代码提交 [40531a0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/40531a072aad4053ec7a2a6e41219fc1f4087aac) 的 [CircleCI](https://app.circleci.com/workflow/56ee7fff-1149-4a8d-854a-e1038fdd547c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已加入 AirportCatalogTests，Host 构建与 Host.Core 回归通过。未运行 Windows Host/COM 实机或 MSFS 2024。
- 未新增电脑验证任务；R02.02 的实际 MSFS 标识/状态绑定仍属于既有 PC-01。

### 状态

- R02.02 由 🔄 进入 ☑️（仅开发口径）；MOD-02 仍为 🔄，剩余设施映射、地景来源、几何能力和机坪实机验证。
- 开发统计：44 模块 ☑️ 2、🔄 11、⚠️ 1、☐ 30；140 追踪项 ☑️ 9、🔄 40、⚠️ 1、☐ 90。
- 电脑验证保持 0/19，5 项可开始；完整产品验收仍为 0/44 模块。


<a id="r1704-formal-route-resolver"></a>
## 2026-12-23 · MOD-04 / R17.04 · 正式频率计划逐段路线解析子范围

AI-A 通过 bundle 交付 `51f4bc7`，主控已完成代码审查、快进合并和全量测试。**R17.04 仍未完成，只合入离线逐段解析子范围。**

### 本轮实现（来自 AI-A，已由主控复核）

- 新增 `FormalFrequencyRouteResolver.Resolve(plan, route, claims)`：把正式频率计划 0.4.0 的机场、终端、ACC 席位与 APRON/GND 并席数据接入逐段解析。
- 输入是已解析的 `RoutePlan` 和调用方逐段提供的 ACC 责任席声明；解析器不猜测路线、最近城市或第一条命中。
- 机场链使用正式计划：起飞 DEL→APRON→GND→TWR→DEP；降落 APP→TWR→GND→APRON。APRON/GND 必须双向互认、同频/同间隔/同 RadioUnit，并保留不调谐的逻辑交接。
- 每段 ACC 责任席必须存在、启用、频率有效；相邻交接必须在正式计划中有唯一有向边。相邻同席航段保留分段但不产生交接/调谐。
- 稳定问题码覆盖：缺段、未知责任席、错误席位类型、重复/越界声明、缺/歧义交接边、停用席、频点冲突、并席已冲突、计划版本/结构不匹配等；未就绪时不发布部分结果。
- 新增 9 项 `FormalFrequencyRouteResolverTests`，以正式计划 0.4.0 和合成航段/责任席声明测试机场链、ACC 跨段、并席和失败路径。
- `docs/API_REFERENCE.md` 已由 AI-A 补充接口说明。

### 边界

- 责任 ACC 由调用方提供；尚未实现航路点/航图到 ACC 扇区的自动解析、SID/STAR/导航版本比较、实际飞行计划导入、自动转频、真实 COM 或 MSFS。
- 这一子范围不代替 R17.04 的完整管制逻辑；R17.04 继续 🔄。真实航线和 COM 验证仍属于 PC-06/PC-07。
- 未连接 MSFS、未读取遥测、未调谐电台、未签发许可。

### 验证

- 主控合并后本地 Core **932/932**、Host.Core **37/37**、Python **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。
- Windows 核心回归过滤器已加入 `FormalFrequencyRouteResolverTests`。代码提交 [284a8ea](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/284a8ea313087b46ce1f63c320d23490d0ab8845)（包含 AI-A 交付 `51f4bc7`）的 [CircleCI](https://app.circleci.com/workflow/ba9f07ca-3a93-4215-b5c8-5d4b6d45dc66) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 FormalFrequencyRouteResolverTests，Host 构建与 Host.Core 回归通过。
- 开发统计不变：44 模块 ☑️ 2、🔄 11、⚠️ 1、☐ 30；140 追踪项 ☑️ 9、🔄 40、⚠️ 1、☐ 90。电脑验证 0/19，5 项可开始；完整产品验收 0/44。


## MOD-31 / R16.11 · 一键系统诊断与脱敏导出（AI-B 交付）

- AI-B 通过 bundle 交付（bundle HEAD `b70283c`，基于 `1613b4b`）；主控合入 `main` 后新增离线一键诊断与报告导出。代码提交 [b82f8d7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b82f8d74dd2aed445ffe30d27154efde5a843aee) 的 [CircleCI](https://app.circleci.com/workflow/7badd74f-7b74-4b8c-b45c-4304f9a18ac5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 `SystemDiagnosticsServiceTests`，Host 构建与 Host.Core 回归通过。
- 新增 `SystemDiagnosticsService`、`SystemDiagnosticsReportExporter`、`HostDiagnosticsWorkspace` 和 Demo `diagnostics` 入口；WPF Host 增加“一键诊断...”按钮。JSON/Markdown 报告包含环境/版本、本地数据文件校验与 SHA-256、运行/安装/数据/音频/存储检查、能力与限制、处置建议。
- 诊断只读且离线：不连接 MSFS、不读取遥测、不访问或调谐 COM、不播放音频、不调用 STT/TTS；连接、遥测、机模、COM、音频输出、语音服务/账号和云服务保持未测，不改变任何 PC 任务状态。
- 报告脱敏：不导出绝对路径、用户名、机器名、Voice ID 或凭据；导出使用临时文件后移动，并拒绝覆盖受保护的输入文件。
- 新增 4 项 `SystemDiagnosticsServiceTests` 和 2 项 `HostDiagnosticsWorkspaceTests`；`SystemDiagnosticsServiceTests` 已加入 Windows 核心回归过滤器。
- 本地验证：Core **936/936**、Host.Core **39/39**、Python **11/11**；WPF Host Release 与 Demo 构建 0 警告、0 错误；Demo `diagnostics` 在本机正式数据上可导出 JSON/Markdown。未运行 Windows 桌面人工操作，PC-15 仍待完成。
- 开发统计变为 44 模块 ☑️ 3、🔄 11、⚠️ 1、☐ 29；140 追踪项 ☑️ 10、🔄 40、⚠️ 1、☐ 89。电脑验证保持 0/19（5 项可开始）；完整产品验收仍为 0/44。

<a id="r1704-host-route-preview"></a>
## 2026-12-23 · MOD-04 / R17.04 · Host 航线区调预览接入（离线子范围）

主控把既有 `FormalFrequencyRouteResolver` 接入 Host，允许操作员在 Windows 桌面离线核对路线、逐段 ACC 责任席、原始频率和交接链。**该接入不把 R17.04 视为完成。**

### 实现

- Host.Core 新增 `HostRoutePreviewWorkspace`：读取本机正式 `frequency-plan.json`（schema v2 / plan 0.4.0），把路线 JSON 与逐段责任席声明交给 `FormalFrequencyRouteResolver`；结果包含航段、交接边、稳定问题码和路线键。
- 路线与责任席 JSON 采用严格反序列化：拒绝未知字段、重复属性、无效 UTF-8、超过 2 MiB 的输入文件；输入错误统一返回 `ROUTE_JSON_INVALID` / `CLAIMS_JSON_INVALID` 或文件错误码，未就绪时不发布部分结果。
- 责任席由操作员明确提供（`{"claims":[{"legIndex":0,"positionId":"ACC-..."}]}`），缺失、重复、未知或非 ACC 席位由解析器逐段报告，Host 不猜测、不自动补全。
- WPF Host 新增“航线区调预览（离线模拟）”窗口，显示航段/频率、交接边和问题；入口位于主窗口“航线预览...”和覆盖面板“航线预览...”。
- 该预览只读取正式计划，不导入飞行计划、不连接 MSFS 2024、不读取遥测、不调谐真实 COM、不签发许可或自动转频。

### 验收边界

- 没有恢复已取消的 B01 固定八条测试路线；本功能使用调用方提供的路线和逐段责任席声明。
- 尚未实现航路点/航图到 ACC 扇区的自动解析、SID/STAR/导航版本比较、实际飞行计划导入或完整全国管制逻辑；R17.04 继续 🔄。
- WPF 窗口仅完成构建和离线 Host.Core 测试，Windows 桌面人工操作、真实 COM 和 MSFS 2024 验证仍未进行。

### 验证

- 本地 Core **936/936**、Host.Core **47/47**、Python 报告 **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。新增 8 项 Host 路线预览回归测试。
- 代码提交 [7a26d4b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7a26d4b44f40379a1ae880037949eecfa62fcbc3) 的 [CircleCI](https://app.circleci.com/workflow/e9ea4325-5b1a-4b15-bd70-5d35be488729) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 未运行 Windows 桌面人工操作或 MSFS 2024，未改变电脑验证和完整产品验收状态。开发统计不变：44 模块 ☑️ 3、🔄 11、⚠️ 1、☐ 29；140 追踪项 ☑️ 10、🔄 40、⚠️ 1、☐ 89；电脑验证 0/19（5 项可开始）；完整产品验收仍为 0/44。

<a id="r0103-report-heading"></a>
## 2026-12-23 · MOD-01 / R01.03 · 报告航向与复合飞行参数识别

- AI-A 通过 bundle 交付 commit `42ca08c`，基于 `dbf5ee0`；主控审查后 cherry-pick 为 `1b9d7ad`。`AtcIntent` 追加 `ReportHeading`（保持既有枚举数值不移动），解析器支持中文“报告航向/报告磁航向/航向”和英文 `report heading/reporting heading/magnetic heading/heading`，0–359 度有效，接受中文逐位读法（含“洞”“幺”）。
- 复合高度/速度/航向报告保留各已观测字段；越界或冲突航向进入 `UntrustedFields`，不静默选值；报告航向不替代许可或复诵。中文/English 确定性响应均增加保守回复。
- 本地新增/扩展 27 个测试用例，覆盖中英文形式、0/359 边界、360/720 越界、重复/冲突、复合参数、与其他意图的优先级及响应用语。合并后 Core **972/972**、Host.Core **47/47**、Python **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。Windows 核心回归过滤器已加入 `AtcIntentParserCoverageTests` 与 `AtcResponsePhraseologyCoverageTests`。
- 代码合并提交 [ffa86de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ffa86debb7d69a94cbc1e20a6e7845a8d97db705) 的 [CircleCI](https://app.circleci.com/workflow/feeee869-0c61-45fe-b676-2dc2fb2367f1) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- R01.03 继续 🔄：本轮只补充报告航向与复合参数子范围，未宣称全部意图/语言/参数覆盖完成；电脑验证仍 0/19，完整产品验收仍 0/44。


<a id="r1501-flight-recorder"></a>
## 2026-12-23 · MOD-32 / R15.01 · 离线航班自动记录基础

- AI-B 通过 bundle 交付 commit `afc607b`，基于 `dbf5ee0`；主控审查后 cherry-pick 为 `20e5299`。Core 新增 `IFlightRecorder`/`FlightRecorder`、`IFlightRecordStore`/`JsonlFlightRecordStore`、`FlightRecordEventValidator`、`FlightRecordJson` 和 `FlightRecordRecovery`。
- 记录器按飞行隔离维护单调事件序号与注入 UTC 时钟；支持状态、阶段、航线、管制、复诵和转频事件。调用方只提供已观测值，缺失字段保持缺失；写入失败不发布事件、不消耗序号；恢复时按飞行+序号去重保留首次、报告序号缺口与损坏/无效行，不伪造事件。
- 新增 9 项 `FlightRecorderTests`；合并后 Core **972/972**、Host.Core **47/47**、Python **11/11** 通过；WPF Host Release 与 Demo 构建 0 警告、0 错误。Windows 核心回归过滤器已加入 `FlightRecorderTests`。
- 代码合并提交 [ffa86de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ffa86debb7d69a94cbc1e20a6e7845a8d97db705) 的 [CircleCI](https://app.circleci.com/workflow/feeee869-0c61-45fe-b676-2dc2fb2367f1) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 边界：仅离线 Core 基础，不接入 MSFS、Bridge、Host 或云端；不含自动采集、回放、着陆分析、云备份或实际飞行接入。R15.01 与 MOD-32 由 ☐ 调整为 🔄；开发统计变为模块 **☑️ 3、🔄 12、⚠️ 1、☐ 28**，追踪项 **☑️ 10、🔄 41、⚠️ 1、☐ 88**；电脑验证仍 0/19（5 项可开始），完整产品验收仍 0/44。

<a id="v01-ai-candidate-boundary"></a>
## 2026-12-23 · MOD-01 / V01 · AI 候选意图接入边界（离线）

**V01 仍为 🔄。** 本轮只完成 Core 的 AI 候选意图接入边界、安全门和会话接线；没有接入真实 AI 服务、语音输入、Host 操作界面或云端模型，因此不能把“AI 候选意图”视为完整产品功能。

### 本轮实现

- 新增 `IAiIntentCandidateProvider` 供应商边界：实现只能返回 `AiIntentCandidate`，不能直接签发许可、写频率或修改会话状态；供应商 ID 有界并用于审核事件。没有厂商凭据依赖，离线测试使用确定性假实现。
- 新增候选上下文、候选、评估和处理结果模型；`AiIntentCandidateStatus` 区分不调用、采用、无候选、非法意图/数值、低置信度、呼号不符、字段冲突、缺少确定性报告值、不可信输入和供应商失败/超时。
- 新增 `AiIntentCandidateGate`：确定性意图已识别或输入含不可信字段时不调用 AI；只允许补全 `Unknown` 意图；置信度门槛为 0.8；候选呼号须与当前会话呼号规范匹配；候选报告字段必须与已识别的确定性字段一致且不得覆盖它们；高度/速度/航向报告须有确定性值；非法、越界、冲突或低置信度候选全部拒绝。
- `AtcSession.ProcessPilotMessageWithAiCandidateAsync` 提供异步候选路径：默认供应商超时 3 秒（最大 30 秒），供应商失败或超时回退到确定性处理，调用方取消会继续传播；仅何时真正咨询了供应商才记录 `AiIntentCandidateEvaluated` 审核事件，原有确定性通话事件顺序和回复路径不变。
- 审核事件保存供应商、状态、提议意图/置信度和最终意图；事件日志仍是 schema v3，新增字段为可选字段，旧日志仍可读取。事件存储重新校验 AI 审核结构，非法状态/枚举/置信度或非 AI 事件夹带评估会被拒绝。
- 候选人字段只作为审核元数据，绝不写回 `AtcRequest`；被采用的候选仅贡献意图和置信度。没有新增真实 COM、MSFS、频率或自动转频能力。

### 验证

- 新增 17 项 `AtcAiIntentCandidateTests`，覆盖候选采用、字段不落地、已知意图不调用、非法意图、低置信度、非法字段、呼号不符、确定性字段冲突、缺少报告值、不可信输入、成功/失败/超时/取消的会话路径以及事件日志 round-trip。
- 本地 Core **989/989**、Host.Core **47/47**、Python **11/11** 通过；WPF Host Release 构建 0 警告、0 错误。Core 测试构建仍有一条既有 CS1998 警告，不在本轮新增路径。
- Windows 核心回归过滤器已加入 `AtcAiIntentCandidateTests`。代码提交 [d635289](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d6352899d67806dce2d80a97c5f9e62b5bef53f6) 的 [CircleCI](https://app.circleci.com/workflow/9779289d-679b-47a5-8ccd-b0e51229dc70) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 未运行真实 AI 服务、语音输入/输出、Windows 桌面人工操作、真实 COM 或 MSFS 2024。

### 状态

- V01 由 ☐ 调整为 🔄；MOD-01 仍为 🔄。开发统计：44 模块 ☑️ 3、🔄 12、⚠️ 1、☐ 28；140 追踪项 ☑️ 10、🔄 42、⚠️ 1、☐ 87。
- 电脑验证保持 0/19（5 项可开始）；完整产品验收仍为 0/44 模块。真实模型/**STT/TTS**/Host 界面与运行验收仍待后续任务。

<a id="r1402-r1508-core"></a>
## 2026-12-23 · MOD-30 / MOD-32 · ATIS 文本与本地记录归档（离线 Core）

### 本轮实现

- AI-A bundle `2f44ce5`（cherry-pick `85a9d98`）新增 `AtisInformationManager`：单机场情报版次，序号从 1 单调递增、情报代码 A–Z 循环；相同有效内容不换代码，内容变化才推进；过期或未生效快照拒绝，缺测、单位冲突、越界字段和未核实跑道显式标注，中英文文本使用同一版次。不连接天气、MSFS 或 TTS，不含 R14.04 播放。
- 主控修正 ATIS 内容哈希：每个字段采用长度前缀，空值使用独立标记，避免调用方文本中的分隔符或字面量“-”造成哈希碰撞、从而漏掉应推进的版次。
- AI-B bundle `4c8cff6`（cherry-pick `10b958b`）新增 `FlightRecordArchive`：对 R15.01 JSONL 做只读检索、单飞行 JSON 导出、查询校验与保留策略；损坏、半行、缺失目录和重复序列显式报告，不伪造事件；活动文件不删除，删除失败保留并报告。
- 主控收紧导出边界：导出目标不能位于源记录目录内，防止导出文件被后续扫描当作日志；源日志不可覆盖。Windows 核心回归过滤器已加入 `AtisInformationManagerTests` 与 `FlightRecordArchiveTests`。
- 本轮均为离线 Core，不连接 MSFS、Bridge、Host、云备份或真实飞行数据；R15.08 的可选云备份、Host 集成和 R14.04 播放入口仍未实现。

### 验证

- 合并后本地 Core **1022/1022**（ATIS 21 个执行、归档 12 项）、Host.Core **47/47**、Python **11/11**；WPF Host Release 与 Demo 构建 0 警告、0 错误。Core 测试构建仍有一条既有 CS1998 警告。
- 代码提交 [4b33b3b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/4b33b3bb92de3b024195319cb5a1b2299c99c564) 的 [CircleCI](https://app.circleci.com/workflow/7dcd64e9-f7f4-487d-bf47-dc21286a522f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 未运行 Windows 桌面人工操作、真实 COM、MSFS 2024、真实天气/ATIS 播报或云备份。

### 状态

- R14.02、R14.03 由 ☐ 经 🔄 进入 ☑️（开发口径）；R15.08 调整为 🔄（本地检索/导出/保留已实现，云备份与 Host 集成未实现），MOD-30、MOD-32 继续 🔄。
- 当前开发统计：44 模块 ☑️ 3、🔄 13、⚠️ 1、☐ 27；140 追踪项 ☑️ 12、🔄 43、⚠️ 1、☐ 84。电脑验证 0/19（5 项可开始）；完整产品验收仍为 0/44。

<a id="v01-host-candidate-ui"></a>
## 2026-12-23 · MOD-01 / V01 · Host 离线 AI 候选演示入口

**V01 仍为 🔄。** 本轮将已有 Core 安全边界接入 Host 和演示供应商，只验证离线候选路径；没有真实 AI 模型、STT/TTS、网络调用或正式对话界面。

### 本轮实现

- `AtcSessionManager` 新增按航空器键/唯一呼号的异步 AI 候选方法。管理器在消息门内解析目标，释放门调用供应商，再回门内校验并完成会话；呼号歧义、路由失败或不可用目标不调用供应商；供应商失败/超时回退确定性处理，调用方取消继续传播。`AtcPilotMessageRoutingResult` 增加 AI 评估。
- Host.Core `HostSessionWorkspace` 增加异步发送方法并在完成后刷新；新增 `DemoAiIntentCandidateProvider`（`offline-demo`），只识别“挪一下/移个位/move over”并提议“申请滑行”，置信度 0.9。它不是真实模型，不能签发许可或改状态。
- WPF 主窗口增加“AI 候选（离线演示）”复选框和候选状态显示；勾选后仅在确定性意图未识别时询问演示供应商，显示供应商、状态、提议意图和最终意图；异步发送期间禁用发送按钮。未勾选时保持原同步确定性路径。
- 候选仍只补意图和置信度；高度、速度、航向、跑道和航路不写回。未接入真实模型、语音、COM、MSFS、转频或许可签发。

### 验证

- 新增 4 项 `HostAiIntentCandidateTests` 和 4 项 Core 管理器 AI 路由测试；Core `AtcAiIntentCandidateTests` 共 21 项。
- 本地 Core **1026/1026**、Host.Core **51/51**、Python **11/11**；WPF Host Release 构建 0 警告、0 错误。Core 测试构建仍有一条既有 CS1998 警告。
- 未运行 Windows 桌面人工操作、真实模型/STT/TTS、COM 或 MSFS 2024。

### 状态

- 代码提交 [c0ec2f9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c0ec2f9bfe9f46c99493c761d7ee911b55f89de1) 的 [CircleCI](https://app.circleci.com/workflow/9723cf33-c102-457a-9bea-af72a0c0b6b2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- V01、MOD-01 保持 🔄；开发统计不变：44 模块 ☑️ 3、🔄 13、⚠️ 1、☐ 27；140 追踪项 ☑️ 12、🔄 43、⚠️ 1、☐ 84。电脑验证 0/19（5 项可开始）；完整产品验收 0/44。

<a id="r1401-r1502-weather-crew"></a>
## 2026-12-23 · MOD-29 / MOD-32 · 天气输入适配与副驾驶/客舱事件时间戳（离线 Core）

**R14.01 与 R15.02 均只进入 🔄。** 本轮实现离线输入适配和机组事件记录/校验，没有接入 MSFS/COM 天气读取、真实气象服务、用户设置界面或 Host 机组事件入口。

### 本轮实现

- AI-A bundle `b6d8258`（cherry-pick `30e593b`）新增 `StructuredWeatherObservation`、`WeatherObservationKind`、`WeatherObservationStatus`、`WeatherObservationIssue` 和 `WeatherCloudLayer`：固定单位并区分本机环境、仪表设定和机场观测；QNH 只允许来自机场观测，缺失、过期、异地、不可用和未验证状态分别记录，不补造天气或跑道。
- 新增 `SimulatorWeatherInputAdapter.FromBridgeAmbient` 和 `FromAirportMetar`，将调用方已经取得的桥接环境样本或已解析 METAR 转为带来源、观测时间、采样范围/位置和单位的观测；再经 `ToAtisWeatherInput` 交给既有 ATIS 快照，只接受状态可用的观测。默认输入策略为 30 分钟内、距机场不超过 10 公里；可注入策略并校验。
- 主控补强本机环境路径：即使调用方手工给本机观测附加云层，`ToAtisWeatherInput` 也不会把云况送入 ATIS；本机环境永远不提供机场 QNH、露点或云况。
- AI-B bundle `449fabb`（cherry-pick `ec742fa`）新增 `CopilotEvent`、`CabinEvent` 事件类型、`FlightRecordActorRole`、`FlightRecordEventSource`，以及 `FlightRecorder` 上的 `RecordCopilotEvent`/`RecordCabinEvent` 扩展入口。事件复用每飞行单调序号和注入 UTC 时钟；副驾驶/客舱角色、来源、事件代码或文本、时间戳均有校验，缺测不推断，旧 JSONL 记录仍可加载。
- Windows 核心回归过滤器已加入 `SimulatorWeatherInputAdapterTests` 和 `FlightRecordCrewEventTests`。没有真实天气服务、MSFS/COM、云端、TTS、Host 机组事件界面或用户事件记录设置。

### 验证

- 新增 18 项测试：`SimulatorWeatherInputAdapterTests` 13 项（气象输入/输出、来源与时间、过期/异地/未验证、QNH 隔离、缺测、ATIS 快照兼容及本机云况隔离）；`FlightRecordCrewEventTests` 5 项（角色/来源/时间戳、共享序号、缺失字段拒绝、非法时钟拒绝、JSONL 往返与旧记录兼容）。
- 合并后本地 Core **1044/1044**、Host.Core **51/51**、Python **11/11**；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告。
- 未运行 Windows 桌面人工操作、真实 COM、MSFS 2024、天气服务、ATIS 播报或云端；代码提交 [29f623e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/29f623ed36c103ef099e66647286e92a6c56d4b1) 的 [CircleCI](https://app.circleci.com/workflow/b9f5471c-6e9e-477d-88ba-9da81ace4e45) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

### 状态

- R14.01、R15.02 由 ☐ 调整为 🔄；MOD-29 由 ☐ 进入 🔄，MOD-32 保持 🔄。开发统计：44 模块 ☑️ 3、🔄 14、⚠️ 1、☐ 26；140 追踪项 ☑️ 12、🔄 45、⚠️ 1、☐ 82；电脑验证 0/19（5 项可开始）；完整产品验收 0/44。
- R14.05/R14.06 继续保持 ☐，待天气读取、Host 展示和跨模块验收；R15.02 的用户设置、Host 入口和实际飞行采集仍待做。

<a id="r1505-r1507-landing-analysis"></a>
## 2026-12-23 · MOD-34 / R15.05–R15.07 · 离线着陆分析核心

**R15.05、R15.06、R15.07 均由 ☐ 调整为 🔄，MOD-34 由 ☐ 进入 🔄。** 本轮实现离线 Core 的接地识别、指标采集、缺测标注和按机型/跑道规则的分层评分；尚未接入飞行记录/回放、Host、MSFS、COM 或真实机型/跑道规则数据，不视为完整产品验收。

### 本轮实现

- 新增 `LandingAnalysisService.Analyze(LandingAnalysisRequest)`：输入按时间升序规范化的 `LandingAnalysisSample`、可选跑道几何、项目规则集与气象观测，输出 `LandingAnalysisReport`。接地识别只接受有正时间间隔且不超过策略上限的 airborne→on-ground 转换；默认单次转换上限 5 秒，可按策略调整；缺少间隔、零间隔、逆向或重复窗口不被推断为接地。
- 每次 `FlightPhase.GoAround` 单独报告为复飞；接地后默认 8 秒内再次接地且中间无复飞标为弹跳（`Bounce`），没有复飞但超过窗口的再次接地标为再次着陆（`SubsequentLanding`）。报告保留每次接地的前后样本，不用后一次接地覆盖前一次。
- 按接地样本提取接地高度、经纬度、地速、跑道和中线偏差；姿态和构型优先接地样本、缺失时回退最近前序样本，并记录来源时刻。V/S 优先前序 airborne 样本，不能读取时保持缺测。
- 跑道中线偏差由项目坐标系（局部等距圆柱投影，固定地球半径）相对跑道中心线和真航向计算，正值在进近方向右侧；几何缺失、非法、跑道/机场不匹配时保持不可用并给出原因，不按默认跑道补造。
- `LandingAnalysisIssue` 标注缺测、非法值、单位错误、无姿态/构型/无天气/无跑道几何/无评分规则等原因；`FlightPhase` 缺失时使用 `Unknown`，指标 `Value` 为 null，不用 0 或“正常”补齐。
- 气象上下文只接受 `AirportObservation` 且机场匹配、状态可用的 `StructuredWeatherObservation`；报告 QNH 只来自机场观测，不可用或过期状态由调用方在观测状态中体现，缺失时 `QnhHectopascals` 保持 null，并记录原因。
- 新增项目机型/跑道规则模型：规则集必须指定 `AircraftType`、`RunwayDesignator`、`RuleVersion` 和每条规则的阈值/证据引用；不符合当前飞机/跑道、证据为空、阈值非法或单位不匹配时评分整体不可用。没有内置通用机型或真实跑道评分数据。启用规则时按 `Safety`、`Trajectory`、`Touchdown` 分层计算通过比例，整体分数取最低层；必需观测缺测时 `Incomplete`，不能声称完整或合格。
- 边界：本轮不接 `FlightRecorder`/回放/遥测、Host、MSFS、COM、真实天气服务或云；尚未实现机型/跑道规则数据、图传/雷达显示和真实接地验证。

### 验证

- 新增 19 项 `LandingAnalysisServiceTests`，覆盖正常/多次接地、弹跳、复飞与再次着陆、接地前后样本、V/S/姿态/气象/几何缺测、非法值保留、预期中线偏差、规则集匹配/缺失/异机/异跑道、规则证据校验、缺测后的 `Incomplete` 与逐层评分及报告中的问题。
- 本地 Core **1063/1063**、Host.Core **51/51**、Python **11/11** 通过；WPF Host Release 构建 0 警告、0 错误。Core 测试构建仍有一条既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）。
- Windows 核心回归过滤器已加入 `LandingAnalysisServiceTests`。代码提交 [ee0496f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ee0496f8814a69de1eb696ca47d4cce6c89b969d) 的 [CircleCI](https://app.circleci.com/workflow/00f216a7-fe55-423f-80e9-854deaeba015) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 未运行真实航电数据回放、Windows 桌面人工操作、真实 COM、MSFS 2024、真实机型/跑道规则或真实着陆验收。

### 状态

- R15.05、R15.06、R15.07 由 ☐ 调整为 🔄；MOD-34 由 ☐ 进入 🔄。开发统计：44 模块 ☑️ 3、🔄 15、⚠️ 1、☐ 25；140 追踪项 ☑️ 12、🔄 48、⚠️ 1、☐ 79。电脑验证 0/19（5 项可开始）；完整产品验收仍为 0/44。

<a id="r0602-host-window"></a>
## 2026-12-23 · MOD-13 / R06.02 · Host 手动计划草稿窗口（离线）

R06.02 仍为 🔄。本轮只复用已有 Core 草稿和整版替换编辑器，新增 Host WPF 草稿窗口；不含导航数据库、真实航路解析、计划激活、飞行模拟器或其他桌面交互验收。

### 本轮实现

- 新增 `HostManualRouteWorkspace`：从 `data/airport-catalog.json` 读取 270 个机场供下拉选择；构造初始未解析草稿、按空白拆分航路/航点 token、调用 `ManualRouteDraftEditor` 生成整版差异审阅，再由显式确认提交。非法输入、取消和未提交的审阅不会改动已有的内存草稿；`Commit` 对已过期或重复使用的审阅直接拒绝。
- 新增 `ManualRouteWindow` 及主窗口“手动计划...”入口：可填写起降机场、导航版本和 token 文本；新草稿覆盖草稿或替换前需要确认，确认时重新核对审阅签名。关闭窗口不会保存草稿，不读取或写入飞行计划文件。
- 不解析导航数据，不激活计划，不推断真实航路，不连接 MSFS、Bridge、COM、云端或自动驾驶；没有 B01 固定路线或自动导入。
- 新增 6 项 `HostManualRouteWorkspaceTests`，覆盖真实目录、未解析草稿/出现序号、整版预览与替换、过期审阅拒绝、非法输入保留、缺目录降级。本地 Host.Core **57/57**、Core **1063/1063**、Python **11/11** 通过；WPF Host Release 构建 0 警告/0 错误；Core 测试构建保留既有 CS1998 警告。未运行 Windows 桌面人工操作。
- 代码提交 [0298acd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/0298acd92ed1c4bdc68e3c9a45da6d38e75ab9d3) 的 [CircleCI](https://app.circleci.com/workflow/5708470f-3a6e-45b4-8450-536e1d46f98f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

### 状态

- R06.02 保持 🔄；开发统计不变：44 模块 ☑️ 3、🔄 15、⚠️ 1、☐ 25；140 追踪项 ☑️ 12、🔄 48、⚠️ 1、☐ 79。电脑验证 0/19（5 项可开始）；完整产品验收仍 0/44。

<a id="r1405-r1406-host-weather"></a>
## 2026-12-23 · MOD-29 / R14.05–R14.06 · Host 天气观测面板（只读）

- Host.Core 新增 `HostWeatherWorkspace`：读取 Bridge 最新本机环境采样和机场 METAR，复用 `SimulatorWeatherInputAdapter` 与 `MetarReportTimestampResolver`；本机采样与机场观测分栏，QNH 只在可用或部分缺测的机场观测中显示。
- 机场 METAR 时间无法解析时，面板将观测标记为 `Unverified`、清空可用 QNH 并加入 `OBSERVATION_TIME_UNRESOLVED`，不猜测月份或年份；本机气压和气压表设定绝不当作机场 QNH，不根据天气推断跑道。
- WPF Host 新增“天气面板...”及 `WeatherWindow`：显示状态、来源、观测时间、数据年龄、风、能见度、温度/露点、云况、天气现象、QNH 和问题；每秒只读刷新；Bridge 未连接或读取失败将显示不可用，不构造替代气象。
- 新增 7 项 `HostWeatherWorkspaceTests`：本机单独不产生机场 QNH、有效机场 METAR、异地、过期、部分缺测、无法解析观测时间、无来源及不推断跑道。
- 本地 Host.Core **64/64**、Core **1063/1063**（本轮未改 Core）、Python **11/11**；WPF Host Release 构建 0 警告、0 错误；Core 测试构建保留既有 CS1998 警告。未运行 Windows 桌面人工操作、真实 MSFS 天气读取、COM、TTS 或云。
- R14.05、R14.06 由 ☐ 进入 ☑️（开发口径，依赖只读 Host 展示和边界测试）；R14.01 仍为 🔄。开发统计：44 模块 ☑️ 3、🔄 15、⚠️ 1、☐ 25；140 追踪项 ☑️ 14、🔄 48、⚠️ 1、☐ 77；电脑验证 0/19（5 项可开始）；完整产品验收仍 0/44。
- 代码提交 [a42ebd9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a42ebd967ee37c23e2df8ee177421d3207c53b68) 的 [CircleCI](https://app.circleci.com/workflow/4ffc5d67-3cb5-4fbc-a55e-1d5d7d505232) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。


<a id="r1508-host-archive"></a>
## 2026-12-23 · MOD-32 / R15.08 · Host 航班记录归档窗口（离线）

R15.08 保持 🔄。本轮把已有的本地航班记录检索、单航班导出和保留策略接入 Host WPF 归档窗口；可选云备份、录制器到 Host 的实际写入和 Windows 桌面人工操作仍未完成。窗口只读取本地 JSONL，不连接 MSFS、Bridge 或 COM，也不补写事件。

### 本轮实现

- 新增 `HostFlightRecordWorkspace`，默认目录为 `%LOCALAPPDATA%\ChineseAiAtcPro\flights`；把 `FlightRecordArchive` 的查询、单航班导出和保留策略暴露给 Host，路径由工作区确定，非法目录不静默降级。
- 新增 `FlightRecordWindow` 和主窗口“航班记录...”入口：可按航班 ID、呼号和事件类型查询，分页签显示事件与文件问题，显示时间、序号、航班、呼号、类型、阶段、高度、地速和内容摘要；按航班导出独立 JSON 文档，保留序列缺口和文件问题。导出目标仍由 Core 拒绝写入记录目录；源 JSONL 不会被修改。
- 保留清理支持填入最大文件数、最老天数或总大小（MB），至少填写一个规则；执行前二次确认，结果报告删除、保留、跳过活动文件、释放字节和失败文件。当前窗口无法识别正在写入的活动记录文件，因此界面明确要求用户先停止录制或确认没有活动记录；不会自动清理。
- 列表空结果、文件问题、转换错误和无目录/无权限情况均显示为界面状态，不构造替代记录。窗口不修改 `FlightRecordEvent`、序号、时间戳或源文件。
- 没有接入真实录制器、云备份、MSFS、COM、自动采集、回放或着陆分析联动。

### 验证

- 新增 4 项 `HostFlightRecordWorkspaceTests`：默认目录、带损坏行的检索与问题、拒绝导出到记录目录并写出目录外文件、按年龄保留清理；本地 Host.Core **68/68**、Core **1063/1063**（本轮未改 Core）、Python **11/11** 通过；WPF Host Release 构建 0 警告/0 错误。Core 测试构建保留既有 CS1998 警告。未运行 Windows 桌面人工操作或真实录制数据。
- 代码提交 [b13aec9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b13aec968235c88e7338ede71370a65cf1a49be5) 的 [CircleCI](https://app.circleci.com/workflow/92a53acb-8de5-411c-9621-e700982480af) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。 R15.08 与 MOD-32 仍为 🔄。

### 状态

- 开发统计不变：44 模块 ☑️ 3、🔄 15、⚠️ 1、☐ 25；140 追踪项 ☑️ 14、🔄 48、⚠️ 1、☐ 77。电脑验证 0/19（5 项可开始）；完整产品验收仍 0/44。

<a id="r1404-r1503-replay-cores"></a>
## 2026-12-23 · MOD-30 R14.04 / MOD-33 R15.03–R15.04 · ATIS 播放编排与只读回放核心（离线）

**R14.04、R15.03、R15.04 均保持 🔄。** 本轮只合入离线 Core 编排与只读回放核心，没有真实 TTS/STT、音频播放器、Host 播放入口、回放界面、真实记录接入或 Windows 桌面人工验收。MOD-30 继续 🔄；MOD-33 由 ☐ 进入 🔄。

### 本轮实现

- AI-A R14.04（bundle `92062ba`，主控 cherry-pick `9896dd6`）：新增 `AtisPlaybackCoordinator` 和播放模型。自动、手动、已识别语音请求统一生成稳定请求 ID，经现有 `GlobalAudioManager` 排队；同版次去重，旧版待播请求被新版本替换，过期/非播报版拒绝；ATIS 角色不抢占安全或更高优先级角色，也不抢占正在播放的内容。语音入口只接受调用方已识别好的文本/意图，不解析真实音频。真实音频合成/播放和语音识别不在本轮范围。
- AI-B R15.03/R15.04（bundle `1137990`，主控 cherry-pick `382296e`）：新增 `FlightPlaybackTimeline` 和 `FlightPlaybackPlayer`。支持暂停/继续、定位、0.1–16 倍速；每次快照按回放时钟重新应用事件，生成重建状态、航迹点、文字消息和事件日志；序列缺口以断点列出且不补造，缺失区间不修改来源记录。暂停、定位、变速只影响回放时钟，不发送管制、频率、COM、自动驾驶或设备指令。
- 这两个核心均未接入 Host 或 MSFS；回放界面、真实录制、语音请求入口和实机 COM 仍待接入。没有新增真实频率、许可签发或自动转频能力。

### 验证

- 新增 21 项测试：`AtisPlaybackCoordinatorTests` 11 项、`FlightPlaybackTests` 10 项；定向测试 21/21 通过。
- 本地 Core **1084/1084**、Host.Core **68/68**、Python **11/11** 通过；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）。
- Windows 核心回归过滤器已加入 `AtisPlaybackCoordinatorTests`、`FlightPlaybackTests`。提交 [9d4f766](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9d4f766e3e9a649ed78a0ecea0d835a6deefa4e5) 的 [CircleCI](https://app.circleci.com/workflow/3db42aa2-cf3e-4a29-a6e1-cb3d0f90cf61) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归（含 `AtisPlaybackCoordinatorTests`、`FlightPlaybackTests`）。
- 未运行真实 AI 服务、真实 TTS/STT、Windows 桌面人工操作、COM 或 MSFS 2024。

### 状态

- R14.04、R15.03、R15.04 由 ☐ 进入 🔄；MOD-33 由 ☐ 进入 🔄。
- 开发统计：44 模块 ☑️ 3、🔄 16、⚠️ 1、☐ 24；140 追踪项 ☑️ 14、🔄 51、⚠️ 1、☐ 74。
- 电脑验证保持 0/19（5 项可开始）；完整产品验收仍为 0/44 模块。

<a id="r1503-host-replay"></a>
## 2026-12-23 · MOD-33 R15.03–R15.04 · Host 只读回放窗口

**R15.03、R15.04 与 MOD-33 进入 ☑️（开发口径）。** 本轮把上一轮合入的只读回放核心接入 Windows Host；真实录制器到 Host 的写入、真实飞行数据回放和 Windows 桌面人工验收仍不在本轮范围。

### 本轮实现

- 新增 `HostReplayWorkspace`：只读扫描本地 JSONL，按航班分组给出摘要，按 `flightId` 建立 `FlightPlaybackTimeline`/`FlightPlaybackPlayer`；空航班、损坏行和非法回放数据分别报告，载入失败时清空旧播放器。它不写、不删、不改原始记录。
- 新增 `ReplayWindow`：候选航班载入、播放/暂停、回到起点/跳到结尾、0.1–16 倍速范围和位置滑块；100 ms 定时推进回放时钟，暂停、定位和变速只影响回放时钟。
- 界面同步显示重建飞行状态、当前已重放航迹图与坐标点、文字消息、事件日志和序列断点；航迹只绘制到当前回放位置，缺口以断点表格和当前断点提示呈现，不插值或补造事件。
- 主窗口新增“航班回放...”入口，默认使用 `%LOCALAPPDATA%\ChineseAiAtcPro\flights`；不连接 MSFS、Bridge、COM 或自动驾驶，不发送任何许可、频率或设备指令。
- 新增 5 项 `HostReplayWorkspaceTests`：航班分组/排序、载入与回放控制且文件不变、缺失航班清理旧播放器、损坏行报告、控制参数校验。

### 验证

- 本轮本地 Host.Core **73/73**、Core **1084/1084**（未改 Core）、Python **11/11**；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）。
- 代码提交 [c502327](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c5023279350de3b01e788e7ce7c18ba650f421da) 的 [CircleCI](https://app.circleci.com/workflow/a2f16d0d-63d4-444e-9e83-266e80594393) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。 Windows 验收会构建 WPF Host 并运行全部 Host.Core 测试。
- 未运行真实录制数据、Windows 桌面人工操作、COM、MSFS 2024 或真实回放数据。

### 状态

- R15.03、R15.04 由 🔄 进入 ☑️；MOD-33 由 🔄 进入 ☑️。
- 开发统计：44 模块 ☑️ 4、🔄 15、⚠️ 1、☐ 24；140 追踪项 ☑️ 16、🔄 49、⚠️ 1、☐ 74。
- 电脑验证保持 0/19（5 项可开始）；完整产品验收仍为 0/44 模块。真实记录、着陆分析和真实数据回放仍待接入。


<a id="r0410-external-lane"></a>
## 2026-12-23 · MOD-38 / R04.10 · 外部真实航班接口与独立车道（离线）

**R04.10 进入 ☑️（接口预留口径）。R16.04 与 MOD-38 保持 🔄。** 本轮完成只读外部真实航班输入接口、独立 Host 显示车道和空态/拒绝测试；没有接入真实外部航班服务或凭据，因此“真实与模拟目标分开显示”的实际真实数据路径仍未完成。

### 本轮实现

- 新增 `ExternalFlightTarget`、`ExternalFlightTrafficSnapshot` 和 `IExternalFlightTrafficSource`。外部目标记录来源、目标键、观测时间、呼号、机型、位置、高度、地速、航向和起降场；位置为可空字段，缺失时不会用 `(0,0)` 伪造位置。
- 新增 `FlightTrafficLaneKeys`：模拟器稳定键与外部目标稳定键使用不同命名空间（`sim:` / `external:`），仅用于显示和追踪分离，不参与 ATC 会话路由。
- 新增 `HostExternalFlightWorkspace`：默认空态、未接入状态、来源/快照完整性/观测龄校验、无效和重复目标计数、过期或未来数据不显示、隔离车道和只读快照应用；`RefreshAsync` 预留 provider 入口，失败时清空并显示读取失败，不抓取模拟器目标。
- 新增 `ExternalTrafficWindow` 和主窗口“外部航班...”入口：显示图例、来源、观测时间、状态、外部目标列和独立车道说明；当前未安装 provider，因此始终显示未接入空态，不显示虚构航班。
- 该车道不创建 ATC 会话、不修改频率或飞行状态、不调用 COM/MSFS，也不覆盖模拟器交通目标。

### 验证

- 新增 10 项 `HostExternalFlightWorkspaceTests`，覆盖默认空态、独立稳定键、来源/位置/范围校验、缺少位置拒绝、无效与重复目标、过期/边界观测龄、不完整快照、provider 成功与失败和清理。
- 本地 Core **1084/1084**、Host.Core **83/83**、Python **11/11** 通过；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）；未运行 Windows 桌面人工操作。
- 代码提交 [62947d0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/62947d0386f49e2a8df2fef2e345c3a9ba5a8135) 的 [CircleCI](https://app.circleci.com/workflow/5bdc2131-a8d4-40a5-b5dc-dba8fe496320) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行全部 Host.Core 测试并执行 Core 定向回归。

### 状态

- R04.10 由 ☐ 进入 ☑️（接口预留）；R16.04 由 ☐ 进入 🔄；MOD-38 由 ☐ 进入 🔄。真实外部来源、显示真实数据与电脑验收仍待完成。
- 开发统计：44 模块 ☑️ 4、🔄 16、⚠️ 1、☐ 23；140 追踪项 ☑️ 17、🔄 50、⚠️ 1、☐ 72；电脑验证仍 0/19（5 项可开始），完整产品验收仍 0/44。

<a id="r0101-r0103-language-parameters"></a>
## 2026-12-23 · MOD-01 R01.01 / R01.03 · 英文输出闭包与口语参数识别（离线）

**R01.01、R01.03 进入 ☑️（开发口径）。** 本轮没有接入真实 STT/TTS、豆包、云服务、完整英文 UI 或 MSFS 2024；电脑验证仍为 0/19。

### 本轮实现

- AI-A R01.01（bundle `63710fb`，主控 cherry-pick `a72b188`）：补全 Core 可配置英文输出，包括 AtcSession 状态、复诵、纠错、阶段、交接和播放状态，AtcSessionManager 通话路由诊断，RadioHandoffCoordinator 交接诊断，FlightPhaseStateMachine 拒绝原因，SeatPhraseologyLibrary 英文席位引导，AtcResponseEngine 英文回复和 AiIntentCandidateGate 候选拒绝文本。切换语言不改写既有历史事件。
- AI-B R01.03（bundle `3a17d44`，主控 cherry-pick `690ddcb`）：AtcIntentParser 支持中文/英文逐位数字和百/千分组呼号、英文数字参数和 km/h→节换算；冲突的已知意图标记为不可信。新增 `AtcParsedField.Intent`。HostSessionWorkspace 新增只读 `LastRecognizedRequest` / `LastRecognizedSummary`，主窗口发送后显示呼号、航司、意图、跑道、航路、高度、航向、速度和不可信字段；该展示不改变路由、许可或会话状态。
- 两个分支均未接入真实语音/云模型、最终英文 UI、MSFS 或 COM。

### 验证

- 新增 20 项测试：`AtcLanguageClosureTests` 11 项、`AtcParameterRecognitionCompletionTests` 7 项、`HostRecognizedFieldsTests` 2 项。
- 合并后本地 Core **1102/1102**、Host.Core **85/85**、Python **11/11** 通过；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）。
- Windows Core 回归过滤器已加入 `AtcLanguageClosureTests`、`AtcParameterRecognitionCompletionTests`；Host 验收运行全部 Host.Core 测试。代码提交 [460afb0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/460afb04467fd6bd211bd3b00e12749163276824) 的 [CircleCI](https://app.circleci.com/workflow/9d5aa272-b9ce-457a-8c6f-fa8bcce9c13d) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行全部 Host.Core 测试并执行 Core 定向回归（含两个新测试类）。
- 未运行真实语音、Windows 桌面人工操作、COM 或 MSFS 2024。

### 状态

- R01.01、R01.03 由 🔄 进入 ☑️；MOD-01 因 R01.04、R01.09、R01.10、V01 仍未完成继续保持 🔄。开发统计：44 模块 ☑️ 4、🔄 16、⚠️ 1、☐ 23；140 追踪项 ☑️ 19、🔄 48、⚠️ 1、☐ 72。
- 电脑验证保持 0/19（5 项可开始）；完整产品验收仍为 0/44 模块。

<a id="r0104-host-phase-control"></a>
## 2026-12-23 · MOD-01 / R01.04 · 多会话飞行阶段 Host 接入

**R01.04 仍为 🔄。** 本轮补齐 Core/Host 的飞行阶段转换入口与 WPF 操作，未接真实 MSFS 遥测、自动交通准入、跨进程飞行身份或持久化事件去重。

### 本轮实现

- `FlightPhaseTransitionStatus` 增加 `AircraftNotFound`；`AtcSessionManager.TryTransitionFlightPhase(aircraftKey, expectedCurrentPhase, nextPhase)` 在消息门与状态锁内调用单机阶段状态机，缺失航空器按管理器语言返回拒绝且不改变其他会话；`HostSessionWorkspace.TransitionFlightPhase` 包装后刷新摘要。
- WPF 主窗口发送区增加“变更阶段”下拉框（十个已知阶段）与“应用阶段”按钮；选择会话时显示当前阶段，提交时携带界面观察到的期望阶段，过期、非法或不存在会话拒绝且不改变状态。成功后刷新会话摘要并重新选中同一稳定键；发送中禁用阶段操作。
- 新增 5 项 `AtcSessionManagerFlightPhaseTests` 与 2 项 `HostSessionWorkspaceTests` 阶段覆盖。

### 验证

- 本地 Core **1107/1107**、Host.Core **87/87**、Python **11/11** 通过；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告。
- Windows 核心回归过滤器已加入 `AtcSessionManagerFlightPhaseTests`。代码提交 [51fde25](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/51fde25aa2b492863a1c0cd89f0e7d6e4cbfb948) 的 [CircleCI](https://app.circleci.com/workflow/43c459c7-9cf6-419e-be59-c34f690fcc42) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 未运行真实语音、Windows 桌面人工操作、COM 或 MSFS 2024。

### 边界

- 阶段来源仍为操作员显式选择；不从 Bridge 遥测自动推断或推进阶段。自动交通准入、可信初始席位来源、跨进程恢复/飞行身份、持久化事件去重和实机多机验收仍未完成。R01.04 保持 🔄；开发统计不变（44 模块 ☑️ 4、🔄 16、⚠️ 1、☐ 23；140 追踪项 ☑️ 19、🔄 48、⚠️ 1、☐ 72）。
- 电脑验证保持 0/19（5 项可开始）；完整产品验收仍为 0/44 模块。

<a id="r0104-multisession-acceptance-tests"></a>
## 2026-12-23 · MOD-01 / R01.04 · 多会话隔离验收测试（测试合入）

**R01.04 仍为 🔄。** 本轮只合入 AI-A 与 AI-B 交付的多会话验收测试，没有改变生产代码、界面、数据或产品勾选。

### 本轮合入

- AI-A `8c6d8cd`（bundle base `f721e36`，主控 cherry-pick `fb195dc`）：新增 `AtcMultiSessionIsolationAcceptanceTests` 10 项，覆盖同呼号不同键、呼号歧义、跨会话事件去重/冲突、重注册旧事件、阶段/复诵/交接隔离、语言切换、许可审核事件归属、并发通话与 AI 异步候选、AI 期间移除会话。
- AI-B `f8514db`（主控 cherry-pick `ebdd7cd`）：新增 `HostMultiSessionIsolationTests` 7 项，覆盖歧义呼号不调用 AI、AI 异步按键只写目标会话、普通发送/刷新事件归属、语言切换不改写历史、移除同呼号对后路由、识别字段展示不重路由、歧义发送只读捕获。
- Windows Core 回归过滤加入 `AtcMultiSessionIsolationAcceptanceTests`；Host 验收运行全部 Host.Core 测试。两个 bundle 均基于 `f721e36`，主控在阶段控制提交 `51fde25` 之后顺序合入，无冲突。

### 验证

- 新增测试定向：Core 10/10、Host 7/7。
- 合并后本地 Core **1117/1117**、Host.Core **94/94**、Python **11/11**；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）。未运行真实语音、Windows 桌面人工操作、COM 或 MSFS 2024。
- 代码提交 [cf5ff4d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cf5ff4d27bf4563441415319f8be764b6dd473f2) 的 [CircleCI](https://app.circleci.com/workflow/cd15a152-0bf2-4af6-9df0-eae9438e497c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。未运行真实语音、Windows 桌面人工操作、COM 或 MSFS 2024。

### 状态

- 本轮为测试合入，未改变产品行为；R01.04 仍为 🔄。自动遥测阶段、自动交通准入、可信初始席位、跨进程飞行身份、持久化事件去重和实机验收仍未完成。
- 开发统计不变：44 模块 ☑️ 4、🔄 16、⚠️ 1、☐ 23；140 追踪项 ☑️ 19、🔄 48、⚠️ 1、☐ 72；电脑验证 0/19，完整产品验收 0/44 模块。

<a id="r0104-durable-event-dedupe"></a>
## 2026-12-23 · MOD-01 / R01.04 · 多会话事件 ID 持久去重（Core/Host）

**R01.04 仍为 🔄。** 本轮只增加管理器级事件 ID 的本地持久去重，未接入自动遥测阶段、自动交通准入、可信初始席位、跨进程飞行身份或 MSFS 2024 实机。

### 本轮实现

- 新增 `AtcProcessedEventRecord`、`IAtcProcessedEventStore` 和 `AtcProcessedEventJournalFileStore`：JSONL schema v1，按追加顺序保存事件 ID、会话 ID、消息 SHA-256 和记录时间；只保存消息哈希，不把飞行员通话正文再写一份。单条记录上限 2048 字节、文件上限 16 MiB；内存最近记录上限 4096，文件超过 8192 条时后台压缩为最近的 4096 条，压缩使用同目录临时文件后替换。
- `AtcSessionManager` 新增可选 `IAtcProcessedEventStore` 构造函数参数和 `ProcessedEventPersistenceStatus`/`ProcessedEventPersistenceErrorCode`。启动时加载最多最近的 4096 条记录；新事件处理成功后追加；重复/冲突仍按会话 ID 与消息哈希拒绝并返回 `DuplicateEvent` 或 `EventConflict`。加载、追加或压缩失败时状态转为 `Degraded`，继续使用有界内存去重，不中断 ATC 路由。
- WPF Host 在本地通话历史可用时，把去重文件放在 `%LOCALAPPDATA%\ChineseAiAtcPro\processed-events.jsonl`，与 `history` 子目录分离；管理器由该存储构造后交给 `HostSessionWorkspace`。历史初始化失败时保留无持久存储的内存管理器。
- 新增 5 项 `AtcProcessedEventPersistenceTests`（哈希写入、重启后事件冲突、同会话 ID 重启后重复事件、损坏文件降级、非法记录拒绝）和 1 项 Host 工作区重启重启去重测试；Windows 核心回归过滤器加入 `AtcProcessedEventPersistenceTests`。

### 验证

- 本地 Core **1122/1122**、Host.Core **95/95**、Python **11/11** 通过；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`）。
- 代码提交 [2bf37e2](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/2bf37e2799f792fa64f8b0809cf8a73d0ceef18f) 的 [CircleCI](https://app.circleci.com/workflow/cfe3c652-6568-4262-bb7f-752ef80db0e9) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 未运行真实语音、Windows 桌面人工操作、COM 或 MSFS 2024。

### 边界

- 持久去重不等同于持久会话身份：重启后新会话使用新的会话 ID，因此同一事件 ID 重放通常得到 `EventConflict` 而非 `DuplicateEvent`；两种状态都不会重复处理或写入历史。会话恢复、跨进程飞行 ID、自动交通准入、可信初始席位和实机验收仍待完成。
- R01.04 保持 🔄；开发统计不变：44 模块 ☑️ 4、🔄 16、⚠️ 1、☐ 23；140 追踪项 ☑️ 19、🔄 48、⚠️ 1、☐ 72。电脑验证仍为 0/19，完整产品验收仍为 0/44 模块。

<a id="r0109-retention-and-date-filter"></a>
## 2026-12-23 · MOD-01 / R01.09 · 通话历史日期筛选与保留清理

**R01.09 完成开发验收（☑️）；用户已明确要求按原清单打勾。** 原清单要求的通话历史、复诵历史和事件日志已实现并接入 Host；保留清理、日期筛选和活动会话保护也已完成。静态加密、云备份和历史会话恢复不在原清单验收范围内，未实现；Windows 桌面和 MSFS 2024 实机验证按用户决定暂缓。

### 本轮实现

- 合入 AI-A 保留清理实现（bundle 提交 `68ff47c`，主控 `221d92c`）：新增 `CallHistoryRetentionPolicy`、`CallHistoryRetentionService` 和报告模型。按最老天数、最多会话数或总大小上限清理经过完整校验的本地会话 JSONL；至少一个规则；删除前先校验每个文件，损坏、不完整、未知、非法命名和链接文件跳过并报告；删除失败按实际结果记录，不伪报释放字节；活动会话 ID 永不删除。
- 合入 AI-B 日期筛选实现（bundle 提交 `e13eda7`，主控 `514e1e2`）：Core 通话搜索支持 UTC 日期/时间范围；Host 历史窗口增加开始/结束本地时间筛选，转换为 UTC 日期边界，结束日期按整天包含；不合法日期显示校验错误，查询仍按会话、呼号、内容、席位和上限执行，不返回损坏或部分历史。
- 主控接线：`AtcSessionManager.GetRegisteredSessionIds`、`HostSessionWorkspace.ActiveSessionIds` 把当前活动会话作为保留清理的保护集合；`HostHistoryWorkspace.PreviewRetention`/`ExecuteRetention` 封装预演与执行；WPF 历史窗口新增“保留清理”页，可填年龄/会话数/总大小（MB），先预览，再二次确认执行；活动会话、未知/损坏文件不会删除；主窗口传入本工作区的活动会话集合。
- 保留清理只在本地历史目录内按已验证会话文件操作，不建立跨进程文件锁。退出及多实例并发写入时的清理保护仍需实机验证，不能把当前活动集合当成权威锁。

### 验证

- 新增 `CallHistoryRetentionTests` 10 项、`HostHistoryTimeFilterTests` 6 项、Host 历史保留清理和活动会话保护测试 2 项；`CallHistoryRetentionServiceTests` 的 5 项目标验证先完成于主控临时实现，未合并重复生产代码。
- 合并 AI 代码后本地 Core **1132/1132**、Host.Core **103/103**、Python **11/11**；WPF Host Release 构建 0 警告、0 错误。Core 测试构建保留既有 CS1998 警告（`tests/OperationalClearanceGateTests.cs:316`），AI-A 测试的 Unix 权限用例已用平台告警 pragma 限定。
- Windows 核心回归过滤器已加入 `CallHistoryRetentionTests`。代码提交 [f9e5e30](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f9e5e30b55fb40ea42b71a51a99ea8b8c7b6ab42) 的 [CircleCI](https://app.circleci.com/workflow/2ff311d3-cdbc-4e85-9a93-e30c65e28f47) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 未运行 Windows 桌面人工操作、真实音频/COM 或 MSFS 2024；静态加密、云备份和历史会话恢复未实现，不属本项原清单验收范围。

### 状态

- R01.09 由 🔄 进入 ☑️；原清单验收范围完成。静态加密、云备份、历史会话恢复未实现，不属本项原清单；Windows 桌面操作和实机验证暂缓。
- 开发统计：44 模块 ☑️ 4、🔄 16、⚠️ 1、☐ 23；140 追踪项 ☑️ 20、🔄 47、⚠️ 1、☐ 72。电脑验证 0/19（用户已决定暂缓到网吧统一处理）；完整产品验收 0/44 模块。

## 2026-12-23 · MOD-01 / R01.04 + R01.10 + V01 · 离线子步合并

- R01.04：新增 `TelemetryFlightPhaseInferenceService` 自动遥测飞行阶段推断（Core），只建议转换、非法跳变拒绝、缺可信离地高度不猜进近、过期/异常遥测拒绝、3 样本防抖；新增 25 项测试。未接 Host/Bridge 遥测管线，自动交通准入、可信初始席位、跨进程飞行身份仍未完成，R01.04 保持 🔄。
- R01.10：合入芝芝（AI-B）离线证据提供器组装（bundle 提交 `2a63134`），`OfflineOperationalClearanceEvidenceProvider` 严格 fail-closed；新增 7 项测试。生产证据真实来源、Host 接线与实机验证未完成，R01.10 保持 🔄。
- V01：合入芝芝（AI-B）AI 候选意图离线收紧（bundle 提交 `53e7498`），参数校验收紧、冲突标不可信、超时降级、审核事件全记录；新增 6 项测试。真实模型/语音/云未接入，V01 保持 🔄。
- 合并后本地验证：Core **1169 通过 / 0 失败 / 1 既有 Inconclusive**、Host.Core **103/103**、Python **11/11**。Windows 验证改用 TeamCity Cloud（`tools/ci/windows-acceptance.ps1`），CircleCI 额度将尽不再触发。
- 开发统计不变：44 模块 ☑️ 4、🔄 16、⚠️ 1、☐ 23；140 追踪项 ☑️ 20、🔄 47、⚠️ 1、☐ 72。电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-01 / R01.04 离线完成 + MOD-02 / R17.01 台账校验

- R01.04 离线剩余四项完成：自动阶段应用接线（HostFlightAutomationCoordinator，手动优先暂停）、自动交通准入（仅可信来源、歧义/容量拒绝）、可信初始席位（InitialStationAssignmentService，无可信数据不猜）、跨进程飞行身份/会话恢复（FlightIdentityJournalFileStore，损坏 fail-closed）。新增 Core 24 项、Host.Core 14 项测试。
- R17.01：合入芝芝台账导入冲突校验（bundle 提交 `51caf14`），新增 5 项测试；真实设施映射仍 0/270，R17.01 保持 🔄。
- 合并后本地 Core **1198 通过 / 0 失败 / 1 既有 Inconclusive**、Host.Core **117/117**、Python **11/11**。Windows 验证 TeamCity Cloud。
- 实机边界：Bridge 真遥测管线接线、WPF 开关界面、MSFS 多机验收、真实重启场景未做。R01.04 是否打勾待用户决定；统计暂不变：模块 4/16/1/23，追踪项 20/47/1/72；电脑验证 0/19，完整验收 0/44。

## 2026-12-23 · MOD-01 / R01.04 打勾

- 用户明确决定 R01.04 按离线完成范围打勾 ☑️。实机边界保留记录：Bridge 真遥测管线接线、WPF 开关界面、MSFS 多机验收、真实重启场景未做，属电脑验证（0/19）与完整验收范围，不因打勾冒充完成。
- 开发统计更新：44 模块 ☑️ 4、🔄 16、⚠️ 1、☐ 23；140 追踪项 ☑️ 21、🔄 46、⚠️ 1、☐ 72。电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-02 / R17.02 + R17.03 + V02 离线子步

- R17.02 地景来源及可用性：来源记录/校验/冲突降级/覆盖统计，270 机场如实全未知；新增 6 项测试。保持 🔄。
- R17.03 几何能力（芝芝 bundle `df83797`）：校验与 readable/partial/unknown 分级，270 行全 unknown；新增 7 项测试。保持 🔄。
- V02 机坪独立记录（旁聊 bundle `36660a6`）：APRON/GND 合并一致性校验与机坪覆盖统计；新增 7 项测试。保持 🔄，实机来源未验证。
- 合并本地 Core **1218 通过 / 0 失败 / 1 既有 Inconclusive**、Host.Core **117/117**、Python **11/11**。Windows 验证 TeamCity，通过后才考虑打勾。
- 统计不变：模块 4/16/1/23，追踪项 21/46/1/72；电脑验证 0/19，完整验收 0/44。

## 2026-12-23 · R17.04 + R04.01 + R04.04 离线子步

- R17.04 区调按飞行计划航路逐段交接（长沙→武汉→郑州→石家庄→北京直达链，绕远拒绝）；新增 7 项。保持 🔄。
- R04.01 自机目标与飞行条（芝芝 355399b）；新增 7 项。保持 🔄。
- R04.04 飞行参数与航迹记录（旁聊 51344d1）；新增 11 项。保持 🔄。
- 合并本地 Core **1243 通过 / 0 失败 / 1 既有 Inconclusive**、Host.Core **117/117**、Python **11/11**。TeamCity 验证通过前不打勾。
- lin 更正：航路点冲突要全自动替代并明说（MOD-14 设计），开发派工必须先问 lin。
- 统计不变：模块 4/16/1/23，追踪项 21/46/1/72；电脑验证 0/19，完整验收 0/44。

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

## 2026-12-24 · CI 平台统一

- lin 确认 TeamCity 为唯一正式自动构建与验收平台。CircleCI 工作流在仓库配置中禁用（`when: false`），保留历史测试定义及共享 SDK 构建脚本，不删除测试、不降低 TeamCity 验收标准。历史 CircleCI 结果仅作历史记录。
- CircleCI 服务端项目连接未解除，可能仍产生空流水线或旧任务通知；已启动的任务不受本提交影响。TeamCity 最新提交验收结果需独立核实，不提前标记通过。

## 2026-12-24 · MOD-12 / R06.03 航路语法解析（离线子范围）

- 新增 `SimBriefRouteParser` 与结构化航路模型：`SimBriefRouteElementKind`、`SimBriefRoutePointKind`、`SimBriefProcedureKind`、`SimBriefRouteRestriction`、`SimBriefRoutePoint`、`SimBriefRouteElement`、`SimBriefRouteLeg`、`SimBriefProcedureReference`、`SimBriefRouteParseResult`；`SimBriefPlanResult` 增加 `RouteAnalysis`。
- 航路 token 按语法区分为航点、坐标、航路、DCT、速度/高度限制、SID/STAR 程序与未知项；SID/STAR 只校验名称语法，不冒称程序有效；未知 token 保留原文并报告，不猜测为航点。
- 不跨未知项或程序边界伪造直飞航段；无可用航段或末尾的限制/航路报告问题，不静默丢弃、不猜测归属。`NavigationValidated` 始终为 false，原始 tokens 保留；计划仍仅预览、不激活、不写电台。
- Host `ReviewPreview` 增加航路语法摘要与审计；WPF SimBrief 窗口显示航路结构、问题与航段前 12 项。起降机场匹配、呼号绑定和未匹配保留预览的既有策略不变。
- 新增 7 项 Core 测试与 1 项 Host 路由预览/不激活测试；本地 Core 1358/1358、Host.Core 161/161、Python 11/11、WPF Host Release 0 警告 0 错误。首次全量 Core 运行命中既有 Bridge open-ack 超时（`LiveAirportBridgeHostTests`），重跑全量通过。代码提交 `6a9cfb5` 已推送；GitHub 状态经已认证 `gh` 查询为 success：TeamCity 主构建 [#51](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/51) 和 [Job 1 #52](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/52) 均成功；日志页面仍需 TeamCity 登录。
- R06.03 保持 🔄：可信导航身份、真实航路数据、完整交互、真实 SimBrief 网络与实机均未做。开发统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整产品验收 0/44。

## 2026-12-24 · MOD-12 / R06.03 SimBrief OFP 导航日志解析（离线子范围）

- 新增 `SimBriefNavlogParser` 与 `SimBriefNavlogFix`、`SimBriefNavlogParseResult`；解析 `<navlog><fix>` 的标识、名称、类型、OFP 坐标和入向航路。最多 5000 点；缺失导航日志、缺失标识、缺失/非法坐标和截断均报告 `SIMBRIEF_NAVLOG_*` 问题，不猜测、不补值。
- `SimBriefLatestPlanProvider.ParseDocument` 在既有解析后附加导航日志；导航日志问题把 `Parsed` 降为 `ParsedWithWarnings`，拒绝结果仍优先。`SimBriefImportWindow` 显示点数、前 6 个原值点和“未与导航数据库核对”提示。
- 新增 4 项 `SimBriefNavlogParserTests`；本地验证：Core **1362/1362**、Host.Core **161/161**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 CS1998 警告）。未执行真实 SimBrief 网络、真实导航数据、真实 COM、Windows 桌面操作或 MSFS 2024；电脑验证仍 0/19。
- R06.03 保持 🔄：可信导航身份、程序有效性、完整计划激活与实机验收仍未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。代码提交 `3217544` 已推送；GitHub 状态经已认证 `gh` 查询为 success：TeamCity 主构建 [#55](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/55) 和 [Job 1 #56](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/56) 均成功；日志页面仍需 TeamCity 登录。

## 2026-12-24 · MOD-14 / R06.05–07 AIRAC 待确认替代结构化

- 新增 `AiracPendingConfirmation`（`OriginalWaypoint`、`ResolvedWaypoint`、`Candidates`）与 `AiracCompatibilityResult.PendingConfirmations`。多候选择代且未经飞行员确认时保留原计划，返回结构化待确认信息（原航点、证据确定目标、去重非空候选）。
- 通过 `PilotConfirmedSubstitutes` 确认证据目标后结果为 `Compatible` 且待确认清空；确认错误仍拒绝；单一明确候选自动替代并明说、无候选保留原航点等既有规则不变。
- 新增 1 项 Core 测试；本地 Core **1363/1363**、Host.Core **161/161**、Python **11/11**、WPF Host Release **0 警告 0 错误**。未接真实导航数据或实机；R06.06 保持 🔄，统计不变。代码提交 `956a41f` 已推送；GitHub 状态经已认证 `gh` 查询为 success：TeamCity 主构建 [#59](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/59) 和 [Job 1 #60](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/60) 均成功；日志页面仍需 TeamCity 登录。

## 2026-12-24 · MOD-14 / R06.07 候选证据必须包含已核验目标

- 替代时若调用方候选列表非空但不含证据确定的已核验目标，返回 `AIRAC_TARGET_NOT_CANDIDATE` 并保留原航路；`PilotConfirmedSubstitutes` 确认该目标也不能绕过。未提供或空候选列表保持既有单一证据目标自动并明说规则。
- 新增 1 项 Core 测试；本地 Core **1364/1364**、Host.Core **161/161**、WPF Host Release **0 警告 0 错误**。未接真实导航数据或实机；R06.07 保持 🔄，统计不变。代码提交 `68dc497` 已推送；GitHub 状态经已认证 `gh` 查询为 `success`：TeamCity 主构建 [#63](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/63) 与 [Job 1 #64](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/64) 均成功；日志页面仍需 TeamCity 登录。


## 2026-12-24 · MOD-14 / R06.05–07 OFP 兼容预览绑定（离线子范围）

- HostFlightPlanCoordinator.CheckPreviewAirac 新增会话、OFP 航路语法、导航日志顺序及 SimBrief 周期一致性校验，再复用 AiracCompatibilityEvaluator；保留既有 CheckAirac 接口。结果仅预览，不激活、不写 COM。新增 Host 拒绝路径回归测试。
- 本次未运行本地测试，TeamCity 待核实；真实导航适配器、可信证据来源、界面调用及同会话预览版本管理仍待完成。R06.05–07 保持开发中，不改变统计。

## 2026-12-24 · MOD-14 / R06.05–07 同会话预览版本与过期阻断（离线子范围）

- `HostFlightPlanResult` 新增 `PreviewVersion`（0 表示无已接受预览）。`HostFlightPlanCoordinator` 在每次接受预览时分配单调递增版本并记录该航空器键当前会话的最新版本；`CheckPreviewAirac` 只接受当前会话最新版本，旧版本、跨会话版本及手工构造的无版本预览均被拒绝。被拒绝的 OFP 不覆盖或使当前已接受预览失效。
- `SimBriefImportWindow` 显示预览版本号；仍仅预览，不激活计划、不写电台/COM、不改会话阶段或席位。
- 新增/更新 4 项 Host.Core 测试；本地 Core **1364/1364**、Host.Core **165/165**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 CS1998 警告）。
- 补记：提交 `922f058` 的 TeamCity 主构建 #69 与 Job 1 #70 均 success；本次提交 `f55b51f` 已推送，TeamCity 主构建 [#73](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/73) 与 [Job 1 #74](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/74) 均 success；日志页面仍需 TeamCity 登录。
- R06.05–R06.07 保持 🔄：真实导航适配器、可信周期证据、飞行员替代确认界面、真实 SimBrief 网络与实机验收仍未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44；未新增清单编号。
- 下一项：继续 MOD-12/14/15 中可离线推进的项，优先把同会话预览版本接入真实界面 AIRAC 检查/待确认替代流程；真实导航数据缺口保持待定，不得伪造证据。

## 2026-12-24 · MOD-12 / R06.01 SimBrief 用户名可选本机保存（账号配置离线子范围）

- 新增 `HostSimBriefSettingsWorkspace`：`%LOCALAPPDATA%/ChineseAiAtcPro/simbrief-settings.json`，schema v1 仅保存 `version` 与可选 `username`；用户名 1–128 个非控制字符，两端空白去除；不保存密码、令牌、OAuth 凭据或跨会话授权。缺失文件不告警；损坏、超限、版本不支持或无效用户名被忽略并告警；`SaveUsername` 原子写入，`Clear` 删除。
- `SimBriefImportWindow` 增加“在本机记住 SimBrief 用户名”选项，加载已存用户名，取消勾选时清除；授权仍只对本次读取有效，每次读取必须重新勾选。仍仅预览，不激活计划、不写电台/COM。
- 新增 8 项 Host.Core 回归；本地 Core **1364/1364**、Host.Core **173/173**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 CS1998 警告）。
- R06.01 保持 🔄：真实 SimBrief 网络、账号所有权验证、完整授权管理、真实界面人工测试与实机验收仍未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44；未新增清单编号。提交 `b71a0df` 已推送，TeamCity 主构建 #77 / Job 1 #78 均 success。
- 下一项：继续 MOD-12/14/15 中可离线推进的业务；账号设置下一步需要确认 SimBrief 官方授权能力，不能用公开用户名接口冒充账号归属认证；AIRAC 真实 FMS/MSFS 适配器与飞行员替代确认界面仍待解决。

## 2026-12-24 · MOD-15 / R07.01–06 机模标题自动读取与兼容声明入口（离线子范围）

- 新增 `BridgeAircraftIdentityReader`（Core.Services）与 `BridgeAircraftIdentity`（Core.Models）：只从当前 Bridge 遥测顶层 `aircraft` 字段读取 SimConnect `TITLE`，约 6 秒内且格式合法才采用；不沿用过期标题，不据此推断默认/付费/修改版分类或任何能力。非法/缺失字段显式给出提示。
- 新增 WPF `AircraftCompatibilityWindow`（Host）：打开时尝试读取当前会话的实时机模标题，也可手动输入；分类、付费许可、修改版核实及六类专用/通用能力由操作员显式声明，调用现有 `HostFlightPlanCoordinator.CheckAircraft` 显示降级结果。主窗口新增“机模兼容...”入口；仅声明与检查，不探测受保护接口、不激活计划、不改会话阶段或电台。
- 新增 5 项 `BridgeAircraftIdentityReaderTests`（Core）：合法标题、缺失/非法 JSON、控制字符/超长、过期/未来时间戳、当前遥测。未新增任何真实机模探测、真实 COM/接口控制、真实 SimBrief/导航数据或实机验证。
- 本地验证：Core **1369/1369**、Host.Core **173/173**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。全量 Core 曾两次出现既有 Bridge 时序测试失败（单测通过），最终全量通过。
- R07.01–R07.06 保持 🔄：真实机模分类、付费授权确认、修改版核实、能力探测、实际接口调用、真实界面人工点击及 Windows/MSFS 2024 实机验收仍未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。提交 `210e67e` 已推送；GitHub 状态为 success：TeamCity 主构建 #81、Job 1 #82 均成功（日志页面仍需 TeamCity 登录）。


## 2026-12-24 · MOD-15 / R07.05–06 机模身份/连接代次变化清理旧声明（离线子范围）

- `BridgeAircraftIdentity` 增加 `ProcessInstance`、`Generation` 与 `SourceKey`；`BridgeAircraftIdentityReader` 从当前 Bridge 遥测携带进程/代次。`AircraftCompatibilityWindow` 每 2 秒刷新当前身份：标题、Bridge 进程或连接代次变化，或遥测缺失/过期/格式非法时，清空旧的分类、付费许可、修改版核实、六类专用/通用能力声明和检查结果，并清空旧标题；相同身份保留操作员声明，避免旧机模/旧连接声明被继承。
- 新增/更新 `BridgeAircraftIdentityReaderTests` 共 6 项；定向测试 **6/6** 通过；Core Release 与 WPF Host Release 均 **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）。未执行真实 Windows 桌面点击、真实机模探测、受保护接口、真实 COM 或 MSFS 2024。
- R07.01–R07.06 保持 🔄：真实机模分类、付费授权取得、修改版核实、接口能力探测、实际功能控制与实机验收未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。
- 提交 `e679870` 已推送；GitHub 状态为 success：TeamCity 主构建 [#85](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/85)、[Job 1 #86](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/86) 均成功（日志页面仍需 TeamCity 登录）。
- 下一项：继续 MOD-12/14/15 中可离线推进的业务；当前机模声明的持久化跨版本/跨连接档案仍不得自动继承，真实适配器与实机项目保持待定。

## 2026-12-24 · MOD-12 / R06.01 本机 OFP XML 离线导入（离线子范围）

- 新增 `HostFlightPlanCoordinator.ImportOfflineOfpFile(string? aircraftKey, string? filePath, bool userConfirmed)`：仅处理操作员本机保存的 SimBrief OFP XML，要求显式确认文件归属；文件上限 8,000,000 字节、禁用 DTD、响应字符上限 8,000,000，经 `SimBriefLatestPlanProvider.ParseDocument` 进入既有 `ReviewPreview`。不发起网络请求、不声称来自 SimBrief 网络，不激活计划、不写电台/COM。
- WPF `SimBriefImportWindow` 增加离线 OFP 读取入口与本次文件授权勾选；解析结果仍显示导航日志、航路语法、AIRAC/机场匹配等既有预览信息。
- 新增 2 项 Host.Core 回归 `OfflineOfpXmlFileParsesNavlogOnlyWithConsent`、`OfflineOfpFileRejectsMissingAndInvalidXml`；本地 Host.Core **175/175**、WPF Host Release **0 警告 0 错误**。未执行真实 SimBrief 网络、账号所有权验证、Windows 桌面点击或 MSFS 2024；R06.01 保持 🔄，统计不变。
- 代码提交 `f4ba2f4` 已推送；GitHub 状态为 success：TeamCity 主构建 [#89](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/89)、[Job 1 #90](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/90) 均成功（日志页面仍需 TeamCity 登录）。

## 2026-12-24 · MOD-14 / R06.05–07 AIRAC 替代人工复核界面（离线子范围）

- 新增 `HostAiracReviewWorkspace`：复核始终丢弃调用方预置确认，由操作员通过 `Confirm(originalWaypoint, selectedWaypoint)` 逐个确认证据目标；只接受待确认列表中的原航点及其已核验目标，`Reset()` 清空确认并重新评估。预览/会话绑定失效时清空基线，避免沿用旧确认。
- 新增 `HostAiracEvidenceFile.Load(string? filePath)`：读取操作员提供的 AIRAC 证据 JSON（上限 262,144 字节，拒绝未知成员）；只做内部一致性评估输入，不验证来源真实性、不作为真实导航适配器证据。
- 新增 WPF `AiracReviewWindow`（Host），支持读取证据文件、展示待确认替代并确认/重置；仍仅预览，不激活计划、不写电台/COM。
- 新增 4 项 Host.Core 回归（待确认确认与重置、过期预览清理基线、严格 JSON 拒绝未知成员、超大文件拒绝）；本地 Host.Core **179/179**、WPF Host Release **0 警告 0 错误**。真实 FMS/MSFS 导航适配器、可信映射与实机未接；R06.05–R06.07 保持 🔄，统计不变。
- 代码提交 `e5947e7` 已推送；GitHub 状态为 success：TeamCity 主构建 [#91](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/91)、[Job 1 #92](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/92) 均成功（日志页面仍需 TeamCity 登录）。

## 2026-12-24 · MOD-15 / R07.05–06 机模能力声明本机档案（离线子范围）

- 新增 `HostAircraftProfileWorkspace`：`%LOCALAPPDATA%/ChineseAiAtcPro/aircraft-profiles.json`，schema v1，最多 100 条；严格 JSON（拒绝未知成员）、文件上限 256 KiB、原子写入。只保存机模标题、类型、分类和六类能力声明，**不保存付费授权或修改版核实**；加载时两项一律为未确认，找到档案后仍需操作员重新确认。损坏/超限/未知字段/无效记录按条忽略并告警；无合法档案时 fail-closed。
- `AircraftCompatibilityWindow` 增加按当前机模标题保存、加载、删除能力档案的入口；加载后清空旧的检查结果及已确认标记，保留新的身份变化/连接代次清理逻辑。仍仅本地声明和降级检查，不探测接口、不激活计划、不写 COM。
- 新增 5 项 `HostAircraftProfileWorkspaceTests`；本地 Host.Core **184/184**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 CS1998 警告）。R07.01–R07.06 保持 🔄：真实机模探测、付费授权取得、修改版核实、接口能力探测、实际功能控制与实机验收未完成；统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。
- 提交 `22ea6b8` 已推送；GitHub 状态显示 TeamCity 主构建 [#95](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/95) 与 [Job 1 #96](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/96) 为 **failure**。TeamCity 日志需登录、当前环境 401，失败原因未确认；该子范围不能视为已通过 CI，需结合后续累计构建或重新触发构建复核。未改变模块/追踪项勾选。

## 2026-12-24 · MOD-12 / R06.01 SimBrief 本机授权授予/撤销（离线子范围）

- 新增 `HostSimBriefAuthorizationWorkspace`：`%LOCALAPPDATA%/ChineseAiAtcPro/simbrief-authorization.json`，schema v1，严格 JSON、上限 16 KiB、原子写入；仅保存用户名派生的授权引用、授予/到期/撤销时间，**不保存密码、令牌或用户名**。`Grant(username, grantedAtUtc, validity)` 有效期 1 分钟至 365 天；`Revoke` 记录撤销时间并保留撤销状态；`Clear` 删除；加载过期/撤销/无效记录时拒绝使用，`GetAuthorizationFor` 返回明确状态。有效期在授予时固定，后续修改 `ExpiresAtUtc` 不影响本机拒绝判定。
- `SimBriefAuthorizationReference.TryBuild/IsValidReference`（Core）统一生成引用；网络 `FetchAsync` 现在必须收到非空 `SimBriefAuthorization`，先验证状态/UTC 到期/撤销，再验证引用与当前用户名匹配（`SIMBRIEF_AUTHORIZATION_ACCOUNT_MISMATCH`），失败不发送 HTTP 请求。授权引用只是公开用户名的本地校验值，不是账号所有权证明；真实 SimBrief 网络仍未验证。
- 此前网络读取用无授权字段的合成标记，现已改为真实授权；离线 OFP 解析仍使用 `local-ofp-preview` 合成标记且不声称来自网络。`SimBriefImportWindow` 显示授权状态，支持授予 30 天、撤销、清除，并继续要求每次读取勾选同意。`HostFlightPlanCoordinator.FetchSimBriefPlanAsync` 增加 `SimBriefAuthorization?` 参数传递。
- 新增/更新 4 项 `SimBriefLatestPlanProviderTests` 与 4 项 `HostSimBriefAuthorizationWorkspaceTests`；本地 Core **1372/1372**、Host.Core **188/188**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。R06.01 保持 🔄：真实账号归属、真实网络成功路径、真实界面人工操作与实机验收未完成；统计不变。
- 提交 `5572dd8` 已推送；GitHub 状态为 **success**：TeamCity 主构建 [#97](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/97)、[Job 1 #98](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/98) 均成功（日志页面仍需 TeamCity 登录）。`22ea6b8` 的 #95/#96 仍为失败，原因未取得，不写成通过。
- 下一项：继续 MOD-12/14/15 可离线子范围；先补齐上述两个提交的 CI 结果、复核 `22ea6b8` failure，再继续真实网络/导航/机模之外的离线业务，不得用离线测试代替电脑验证。


## 2026-12-24 · MOD-12 / R06.01 已预览计划的人工确认与接入（离线子范围）

- `FlightPlanActivationRequest(PreviewVersion, PilotConfirmed, Callsign, Plan)` 与 `ActiveFlightPlan(PreviewVersion, Callsign, AircraftType, OriginIcao, DestinationIcao, RouteTokens, Sid, Star, AiracCycle, RouteSyntaxValid, NavigationIdentityValidated=false, Message, ActivatedAtUtc)`；`FlightPlanActivationResult` 明确表示接受/拒绝与原因。
- `AtcSession.TryActivateFlightPlan(FlightPlanActivationRequest)` 只有在飞行员确认、预览版本大于当前版本、计划已接受、AIRAC 已接受、机模兼容结果继续、计划呼号与会话呼号一致时，才把计划作为会话计划上下文；不创建或替换 `RoutePlan`，不校验导航身份，不调频、不改席位/阶段、不发许可。`AtcSession.UpdateAircraft` 呼号变化时清空已激活计划；会话摘要增加计划版本、起降机场和计划标签。
- `HostFlightPlanCoordinator` 保存预览的会话绑定和版本；`CheckPreviewAirac` 对当前预览写入 AIRAC 结果，缺失/非法证据按失败处理；`ActivatePreview(string? aircraftKey, long previewVersion, bool pilotConfirmed)` 必须完成人工确认且版本仍为当前值。WPF `SimBriefImportWindow` 增加确认复选框和激活按钮，新预览会清空确认，激活成功后禁用；主窗口会话表新增计划标签列。
- 本地验证：Core **1374/1374**、Host.Core **190/190**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `6789668` 已推送；GitHub/TeamCity 状态为 **success**：主构建 [#101](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/101)、Job 1 [#102](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/102)。R06.01 保持 🔄；真实 SimBrief 账号验证、FMS 真实计划、导航身份核验、计划真实生效和实机验证仍未完成。

## 2026-12-24 · MOD-14 / R06.05–07 SID/STAR 同名内容冲突拒绝（离线子范围）

- `AiracCompatibilityStatus` 增加 `ProcedureConflict`；新增 `AiracProcedureEvidence`（来源、类型、名称和航段身份序列）；`AiracCompatibilityRequest` 增加 `RequestedSid`、`RequestedStar`、`Procedures`。`AiracCompatibilityEvaluator` 要求 FMS、MSFS、SimBrief 三源对每个已请求 SID/STAR 的航段身份序列一致；缺证据、来源/类型/名称/航段序列非法或同名不同内容均拒绝并保留原计划，不自动替换。
- `HostAiracReviewWorkspace` 从绑定的计划预览读取 `Sid`/`Star` 作为核对对象，不信任证据文件里的请求名称；冲突或证据缺失时不会把整条计划标记为已兼容。
- 新增/更新 Core 与 Host.Core 回归：同名同内容通过、缺失/非法证据拒绝、同名不同内容拒绝、Host 绑定预览程序名、冲突阻断。本地 Core **1377/1377**、Host.Core **192/192**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。R06.06 保持 🔄；统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。
- 提交 `47d1be2` 已推送；TeamCity 状态待核实：主构建 #105、Job 1 #106 当前 pending。
- 下一项：继续 MOD-12/14/15 可离线子范围；真实导航数据缺口保持待定，不得伪造证据。

## 2026-12-24 · MOD-12 / R06.01 计划来源与 AI 参与声明

- `SimBriefPlanResult` 增加 `Source`、`AiInvolved`、`SourceDisclosure`、`AiInvolvementDisclosure`；网络读取、合成样本、操作员离线 OFP 与未知来源分别显示，AI 参与单独声明。`SimBriefPlanParser` 将输入来源写入结果；WPF 预览在预览版本前显示来源和 AI 参与声明。
- 新增 `SourceDisclosureSeparatesOfflineAndNetworkFetch` 并扩展合成样本断言；本地 Core **1378/1378**、Host.Core **192/192**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- 提交 `b6c51e7` 已推送；TeamCity 状态待核实：主构建 #107、Job 1 #108 当前 pending。声明不证明真实 SimBrief 网络、AI 内容质量或实机验收；R06.01 保持 🔄，统计不变。


## 2026-12-25 · MOD-16 R08.01/R08.08/R08.02 离线安全配置、密钥保护与普通话转写闸门

- **R08.01 安全配置**：新增 `DoubaoSpeechSettings`、`DoubaoSttSettingsValidator`、`DoubaoSttSettingsStore`、`SpeechSecretRedactor`、`HostDoubaoSttSettingsWorkspace` 和 WPF `SpeechSettingsWindow`。仅保存端点、资源 ID、认证模式和**环境变量引用名**，不保存 API Key/Access Key；校验官方 WSS 端点与变量名，界面只显示环境变量是否存在；拒绝把密钥写入配置文件。真实豆包连接未发起。
- **R08.08 密钥与日志保护**：配置文件无密钥；`SpeechSecretRedactor` 可清理已知密钥、认证头和查询参数中的凭据；未知或含密钥的敏感值不能通过设置校验进入持久化。真实云端日志与账号权限审计未验证。
- **R08.02 普通话识别和航空术语规范化**：新增 PTT 单轮转写闸门与普通话航空文本规范化器，保留原文与规范化文本，部分字幕不冒充最终文本，过期/取消/断开/新轮次的迟到结果拒绝，低置信度与残留中文数字单位要求人工复核；不记录凭据或原始音频。
- 代码提交：`2c4925f`、`a862ea3`、`0d66cb8`（均已推送 main）。本地 Core **1392/1392**、Host.Core **195/195**、Python **11/11**、WPF Host Release **0 警告 0 错误**（C# 测试工程保留既有 CS1998 警告）。TeamCity 上述提交状态仍为 pending；未取得通过证据前三项保持 🔄，不计开发完成。
- 统计：44 模块 ☑️4/🔄24/⚠️1/☐15；140 追踪项 ☑️21/🔄75/⚠️1/☐43；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-17 R08.03 豆包 TTS 安全配置（离线子范围）

- 新增 `DoubaoTtsSettings`、`DoubaoTtsSettingsValidator`、`DoubaoTtsSettingsStore`、`HostDoubaoTtsSettingsWorkspace` 与 WPF `TtsSettingsWindow`，并在主窗口增加“语音合成...”入口。只保存端点、资源 ID、认证模式和**环境变量引用名**（`DOUBAO_TTS_*`），不保存或读取 API Key/AccessKey 值。
- 校验官方端点 `wss://openspeech.bytedance.com/api/v3/tts/bidirection`、443 端口、无 user-info/query/fragment、资源 ID 与变量名格式；设置文件严格拒绝未知字段、超大/损坏文件和原始密钥。真实豆包 TTS 连接、授权音色和云端额度未验证。
- 本地：Core **1399/1399**（含 7 项 TTS 设置测试）、Host.Core **198/198**（含 3 项 Host 工作区测试）、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `c4cafa1` 已推送；CI 仍 pending，R08.03 保持 🔄。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄76/⚠️1/☐42；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-17 R08.04 授权音色 ID 允许清单（离线子范围）

- `DoubaoTtsSettings.AuthorizedVoiceTypes` 保存操作员本机登记的授权音色 ID 允许清单；`DoubaoTtsSettingsValidator` 限制最多 128 项、每项 1–128 位字母/数字/点/短横线/下划线并拒绝重复；存储文件持久化该清单但不含任何密钥。
- `TtsSettingsWindow` 增加多行“已授权音色 ID（每行一个）”输入框，支持换行/逗号/分号分隔、去重与校验；仅保存用户登记的本地清单，不自动拉取或断言豆包云端授权。
- 本地：Core **1400/1400**（含新增语音清单测试）、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `3d092e3` 已推送；CI 仍 pending，R08.04 保持 🔄。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄77/⚠️1/☐41；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-17 R08.05/R08.06/R08.07 分角色音色分配与未验证状态（离线子范围）

- `TtsVoiceAssignment` 支持按 `AudioRole` 与 `AtcStation`（放行/地面/机坪/塔台/离场/进近/区调）配置音色 ID、音量 0–100、语速 0.5–2.0 和风格（最多 64 字符）；校验要求音色必须来自本机授权清单、角色/席位组合唯一、非管制角色不得绑定席位。分配随 TTS 非密钥设置持久化，不包含凭据。
- 新增 `TtsVoiceAssignmentsWindow`：可编辑 13 个本机角色/席位槽位并保存；`TtsSettingsWindow` 增加入口。试听按钮明确提示真实音频未接入，不能播放。
- 新增 `DoubaoTtsStatusEvaluator` 与 `DoubaoTtsServiceStatus`，显示模型/资源 ID、本机音色与分配数量、凭据环境变量是否设置；模型/音色可用性固定为“未验证”、额度固定为“未知”，绝不从本地配置推断云端成功。
- 本地：Core **1402/1402**、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998）。提交 `b6331ff`、`b4ead9a` 已推送，CI 仍 pending；R08.05/R08.06/R08.07 保持 🔄。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄80/⚠️1/☐38；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-18 R01.05–R01.08/V18 Host 离线复诵控制台与 PTT 设置（离线子范围）

- 新增 `HostReadbackWorkspace`：在现有 `AtcSession`/`ReadbackDispatchCoordinator`/`ReadbackVerifier`/`ReadbackCorrectionBuilder`/播报生命周期之上提供 Host 侧模式切换、点击/PTT 触发、文本核对、中文纠错与播报开始/完成/失败/取消入口；不接真实音频、TTS/STT、COM 或许可发出。
- 新增 `ReadbackWindow` 与主窗口“复诵控制...”按钮：界面明示“演示指令不构成管制许可、不调谐电台、不播放声音”；展示待复诵、分发、核对、纠错和播报状态。
- 新增 `HostReadbackTriggerSettingsStore`：以严格 JSON 保存复诵模式和演示 PTT 键（默认自动/F8，支持 F8–F12/RightCtrl/LeftCtrl 的窗口内演示；不保存凭据）。全局键盘、摇杆 PTT、真实音频输出与实机验收仍待电脑验证。
- 本地：Core **1402/1402**、Host.Core **214/214**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `f95f545` 已推送；CI 仍 pending。
- R01.05/R01.06/R01.07/R01.08/V18 仍为 🔄；统计不变：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄80/⚠️1/☐38；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-19 / V19 复诵与转频独立配置及六种组合（离线子范围）

- `AtcSession` 新增独立的频率转频模式（默认自动、可切换人工）与人工转频授权状态；人工模式下必须由点击、快捷键或驾驶舱手调等明确触发授权后才允许确认转频，授权前保持待授权，重复授权、错误触发、无待交接和旧代次均被拒绝。重配置转频模式会清除旧授权，待交接期间禁止切换模式；完成、取消和阶段变化清空转频授权。自动模式保持默认且不要求逐项人工确认，飞行员的点击/按键/手调入口优先于自动流程。
- 新增 `HandoffInteractionModels` 接口模型；`HostReadbackTriggerSettingsStore` 升为 schema v2 并兼容 v1，保存独立复诵模式和转频模式；`HostReadbackWorkspace` 暴露设置与人工授权入口；WPF 复诵窗口显示并保存两种独立配置，标注演示入口不构成真实调谐。
- 仅离线状态机、设置和界面；不执行真实 COM 自动调谐、系统级点击/快捷键绑定、驾驶舱手调检测、实际自动转频/席位切换或实机验证。R03.01–R03.07 原有边界不变；V19 从 ☐ 进入 🔄，因尚无对应 CI 证据不勾选 ☑️。
- 本地：Core **1421/1421**、Host.Core **219/219**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。完整 Core 一次出现既有时间敏感用例 `OperationalClearanceGateTests.ValidateAsync_EvidenceMustStillBeFreshWhenProviderReturns` 偶发失败，单独及整轮复跑均通过，未改其产品代码。提交 `833a878` 已推送；TeamCity CI 仍待核实。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄81/⚠️1/☐37；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · 自动构建平台迁移中（AppVeyor，未实测）

> 后续：AppVeyor 账号不可用，此路径已放弃；请以最新 GitHub Actions 实测记录为准。

- 用户报告 TeamCity 免费构建额度超限，并要求更换构建平台（m05925）。仓库新增 `.appveyor.yml` 与 `tools/ci/linux-acceptance.sh`：AppVeyor 的 `Ubuntu` 作业复现迁移前的 Linux 离线验收，`Visual Studio 2022` 作业复用 `tools/ci/windows-acceptance.ps1`，包含 WPF Host、Host.Core、Python、Core 回归、MSVC/SDK 测试、官方 MSFS 2024 SDK 原生编译和 Bridge 监控程序打包。
- **仅配置就绪，尚未实测**：当前没有 AppVeyor 账号/API token，项目尚未在 AppVeyor 创建，也没有触发过任何 AppVeyor 构建。因此不得写成“AppVeyor 已验收”；CircleCI 历史配置和记录继续保留，TeamCity 仅按用户要求暂停新触发，不能写成已停用。
- 需要用户在 AppVeyor 用 GitHub 登录后添加 `lzsg158/Chinese-AI-ATC-Pro`，再对 `main` 做一次非 `[skip ci]` 构建或手动 New build。首次构建必须同时核对 Ubuntu 与 Windows 两个作业；Windows 还需核对 `OFFICIAL_SDK_NATIVE_BUILD=PASS`、`LIVE_MSFS_VALIDATION=NOT_RUN` 以及原生编译日志/产物。任何一项未真实运行前，相关结果保持 pending。
- 本次迁移提交按 AppVeyor 规则使用 `[skip ci]`，避免触发 TeamCity 额度；不修改模块/追踪项/电脑验证统计。
- 统计不变：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄81/⚠️1/☐37；电脑验证 0/19，完整产品验收 0/44。MOD-21 的离线检查单文件仍未提交，另行继续。


<a id="ci-github-actions"></a>
## 2026-12-25 · 自动构建平台迁移完成（GitHub Actions，已实测）

- 用户报告 TeamCity 免费构建额度超限并要求更换平台（m05925）；AppVeyor 账号不可用后（m06046）改用 GitHub Actions。提交 `2e75c3d` 已推送：新增 `.github/workflows/windows-linux-ci.yml`，移除 `.appveyor.yml`，保留 `tools/ci/linux-acceptance.sh`。TeamCity 暂停新触发但未停用；CircleCI 历史配置保留；AppVeyor 路径因账号不可用放弃。
- 首次实际运行：[Acceptance CI #51669480035](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51669480035)（提交 `2e75c3d`）：Linux 验收 success，Windows 验收 failure。失败发生在官方 MSFS 2024 SDK 1.8.3 已安装、`cl.exe` 编译链接成功之后：`sdk/build.ps1` 在 Windows PowerShell 子进程中调用 `Get-FileHash` 报 “not recognized”。这是构建脚本兼容性问题，不是 SDK 或 MSVC 失败。
- 修复提交 `90f9903`（`[windows-test] Fix SDK build hash for Windows PowerShell`）：将 `sdk/build.ps1` 的哈希计算改为 .NET `SHA256`。复跑：[Acceptance CI #51670233358](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51670233358)（提交 `90f9903`）：**Linux acceptance success、Windows acceptance success**。
- Windows 运行日志证据：`OFFICIAL_SDK_NATIVE_BUILD=PASS`、`BRIDGE_SHA256=64D678F4EC5239729EBE0221D67889B3F61F91B23A4CEDFAACF4A6A909906493`、`LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session.)`；生成并校验 `ChineseAiAtcPro-BridgeMonitor-win-x64.zip`（构建产物，不是第二安装程序），上传工件 `airport-coverage-report.zip` 与 `windows-native-evidence.zip`。
- 结论：GitHub Actions 是当前可用且已实测通过的自动构建平台。该 CI 通过不等于 Windows 桌面人工验证、MSFS 2024 实机、真实 COM、真实音频或安装程序验收；电脑验证仍 0/19，完整产品验收 0/44。
- 统计不变：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄81/⚠️1/☐37；电脑验证 0/19，完整产品验收 0/44。MOD-21 离线检查单文件仍待提交，另行继续。

<a id="mod21-core"></a>
## 2026-12-25 · MOD-21 R09.01/R09.03/R09.05 离线检查单引擎（离线子范围）

- 新增 `CopilotChecklistModels`、`CopilotChecklistLibrary`、`CopilotChecklistSession`：4 类机型（单发活塞、双发活塞、涡桨、喷气）×10 个阶段（航前、启动、滑行、起飞、爬升、巡航、下降、进近、着陆、关车）的原创通用检查单，共 160 项；读取只进入 `ReadOut`，不会自动确认；允许手动逐项确认；阶段回退清除该阶段及后续阶段的确认；进近/着陆存在未确认项时显示着陆构型提醒；复飞重置进近和着陆；切换机型类别清空已有确认。
- 本次只有 Core 内容与状态机，不接机模探测、真实音频/TTS、全局快捷键、Host/WPF 界面、模拟器数据或自动播报。R09.01/R09.03/R09.05 从 ☐ 进入 🔄，R09.02 保持 ☐；均未勾选 ☑️。
- 本地：Core **1430/1430**、Host.Core **219/219**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `ca17d19` 已推送；GitHub Actions 运行 [#51671274498](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51671274498) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️4/🔄26/⚠️1/☐13；140 追踪项 ☑️21/🔄84/⚠️1/☐34；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-21 R09.03/R09.05 Host 检查单窗口与手动确认（离线子范围）

- 新增 `HostCopilotChecklistWorkspace`：封装 Core 检查单状态机的机型类别、阶段、读取、手动确认、重置、复飞和快照操作，不接模拟器遥测、音频或自动确认。
- 新增 WPF `CopilotChecklistWindow` 并在 `MainWindow` 增加“检查单...”入口：可选择 4 类机型和 10 个阶段，读取/人工确认当前项、重置当前阶段、报告复飞、前后切换阶段；显示逐项状态、进度、当前期望回答和着陆构型提醒。窗口明确标注不连接机模/模拟器、不播放真实音频、不自动确认。
- 新增 4 项 `HostCopilotChecklistWorkspaceTests` 覆盖读取不确认、换机型清空、着陆提醒与复飞重置、非法阶段拒绝。本地：Core **1430/1430**、Host.Core **223/223**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R09.03（手动操作及逐项确认）与 R09.05（着陆构型提醒）按项目“开发完成”规则进入 ☑️；R09.01 仍为 🔄（4 类通用模板不等同全部机型，自动读项/机模联动未完成），R09.02 自动播报仍为 ☐。☑️ 不代表 Windows/MSFS、真实音频或实机验证通过。
- 提交 `e08d5b4` 已推送；GitHub Actions 运行 [#51672817089](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51672817089) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️4/🔄26/⚠️1/☐13；140 追踪项 ☑️23/🔄82/⚠️1/☐34；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-22 R09.04/R09.06 起飞性能与构型文字播报（离线子范围）

- 新增 Core `TakeoffPerformanceModels`、`TakeoffPerformanceValidator`、`TakeoffCalloutEngine`、`TakeoffCalloutFormatter`：只接受飞行员输入的 V1/VR/V2 与速度单位，未填写的 V 值跳过对应播报；校验 40–250 节、V1≤VR≤V2、单位换算与飞行员确认。按起飞尝试去重，支持 V1、VR、V2、抬轮、正上升率（≥300 英尺/分钟）、起落架及襟翼状态变化的中英文文字事件；中止或新尝试清除旧基线/去重状态，上一航班数据不沿用。
- 新增 `HostTakeoffPerformanceWorkspace`、WPF `TakeoffPerformanceWindow` 和主窗口“性能播报...”入口：手动输入性能数据和遥测，显示文字播报历史；结束本次航班会清除性能数据。不读取 MSFS/COM 遥测，不推断机型性能，不播放真实音频；“已验证机型性能数据适配器”未实现。
- 新增 Core 6 项、Host 5 项测试；本地 Core **1436/1436**、Host.Core **228/228**、Python **11/11**、WPF Host Release **0 警告 0 错误**（C# 测试工程保留既有 CS1998 警告）。
- R09.04、R09.06 进入 ☑️，MOD-22 的两个追踪项均达到开发完成条件；真实遥测、真实音频、经验证的机型性能数据、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证。
- 提交 `99f93b6` 已推送；GitHub Actions 运行 [#51674376780](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51674376780) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️5/🔄26/⚠️1/☐12；140 追踪项 ☑️25/🔄82/⚠️1/☐32；电脑验证 0/19，完整产品验收 0/44。


<a id="mod23"></a>
## 2026-12-25 · MOD-23 R11.01–R11.05 AI 机长广播（离线子范围）

- 新增 Core `CaptainAnnouncementModels`、`CaptainAnnouncementService`、`CaptainAnnouncementText`：按飞行阶段自动生成入队广播，支持手动当前阶段、暂停/恢复/停止/重播和上一条重复，支持中英双语、Captain 音色角色以及延误、颠簸、备降场景；已验证输入和自动/手动去重，场景失效后清空旧内容；仅向统一 Global Audio Manager 入队，不合成或播放真实音频。
- 新增 `HostCaptainAnnouncementWorkspace`、WPF `CaptainAnnouncementWindow` 和主窗口“机长广播...”入口；主窗口持有广播工作区并随窗口关闭释放，自动阶段广播在工作区存续期间持续入队。窗口显示待播/活动队列与手动控制，明确标注不接真实 TTS/音频、场景输入需人工核实。
- 新增 Core 10 项、Host 4 项（共 2 个测试类）回归；本地 Core **1446/1446**、Host.Core **232/232**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R11.01–R11.05 进入 ☑️，MOD-23 转为 ☑️；真实 TTS/音色合成、真实音频输出、全局音频优先级/中断联动、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证，电脑验证 0/19。
- 提交 `f59abbe` 已推送；GitHub Actions 运行 [#51677589674](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51677589674) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️6/🔄26/⚠️1/☐11；140 追踪项 ☑️30/🔄82/⚠️1/☐27；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-24 R12.01/R12.05/V24 AI 客舱广播（离线子范围）

- 新增 Core `CabinAnnouncementModels`、`CabinAnnouncementText`、`CabinAnnouncementService`：按起飞前/滑行/巡航/下降阶段自动映射欢迎、安全须知、空中服务和到达准备广播；支持中文、英文和双语。双语广播由 `Purser`/`CabinCrew` 两个角色和两种语言组成 4 个片段，同一广播仅一个片段处于活动状态。
- 支持手动开始、暂停、恢复、停止、重播、中断和恢复被中断广播；手动与自动共享当前广播状态并去重；阶段变化会取消旧广播。音频请求只使用 `AudioRole.Purser`/`AudioRole.CabinCrew` 进入统一 `GlobalAudioManager`，不合成或播放真实音频。
- 新增 `HostCabinAnnouncementWorkspace`、WPF `CabinAnnouncementWindow` 及主窗口“客舱广播...”入口；与机长广播共享同一个 `GlobalAudioManager`。窗口可演示音频队列的开始/完成步骤，明确标注未接真实 TTS/音频与模拟器。
- 新增 Core 7 项、Host.Core 6 项回归；本地 Core **1453/1453**、Host.Core **238/238**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。仅离线逻辑、队列与 WPF 编译验证，不代表真实音色、音频输出、Windows 人工交互或 MSFS 2024 实机。
- R12.01、R12.05、V24 进入 ☑️，MOD-24 转为 ☑️；真实 TTS/音色合成、真实音频输出、全局音频优先级/中断联动、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证，电脑验证 0/19。
- 提交 `80ae63a` 已推送；GitHub Actions 运行 [#51683164060](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51683164060) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️7/🔄26/⚠️1/☐10；140 追踪项 ☑️33/🔄82/⚠️1/☐24；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-25 R12.02–R12.04 送餐广播（离线子范围）

- 新增 Core `MealServiceModels`、`MealServiceSession`、`MealServiceText`：巡航阶段可自动开始（可关闭，手动开始始终允许），手动与自动共享同一送餐状态；支持餐饮、饮料、特殊餐三类广播入队，以及手动暂停/恢复、颠簸/安全暂停、原因清除、结束和下一航班重置。颠簸/安全暂停未清除前拒绝手动恢复；结束为终止状态，晚到的自动阶段不会再启动。暂停、安全提示使用对应音频优先级并取消未播内容，请求统一使用乘务员角色进入 `GlobalAudioManager`，只入队，不合成或播放真实音频。
- 新增 `HostMealServiceWorkspace`、WPF `MealServiceWindow` 和主窗口“送餐广播...”入口：按飞机隔离服务，订阅已接受的飞行阶段变化，可演示队列开始/完成；不接真实 TTS/音频、真实颠簸/安全数据源或模拟器。
- 新增 Core 8 项、Host.Core 7 项回归；本地 Core **1461/1461**、Host.Core **245/245**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R12.02、R12.03、R12.04 进入 ☑️，MOD-25 转为 ☑️；真实 TTS/音频输出、真实颠簸/安全事件源、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证，电脑验证 0/19。
- 提交 `8288cf5` 已推送；GitHub Actions 运行 [#51685348274](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51685348274) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️8/🔄26/⚠️1/☐9；140 追踪项 ☑️36/🔄82/⚠️1/☐21；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-26 R12.06 目的地介绍（离线子范围）

- 新增 Core `DestinationIntroductionModels`、`DestinationIntroductionLibrary`、`DestinationIntroductionService`：仅在已确认的 Descent 进近前窗口、目的地明确、本航班未播且存在文案时，向统一 `GlobalAudioManager` 加入乘务长介绍；队列开始信号作为离线“首个音频帧”记为本航班已播；进入 Approach 撤销未播余量；同一会话内目的地变化、复飞不重置已播标记；新会话按新航班处理；缺文案明确跳过、不抓取或编造。内置 5 个目的地（ZBAA/ZSPD/ZGGG/ZUUU/ZLXY）的项目原创中英文城市与地标文案，不做导航数据库或 MSFS 设施映射声明。
- 新增 `HostDestinationIntroductionWorkspace`、WPF `DestinationIntroductionWindow` 和主窗口“目的地介绍...”入口；按飞机/会话隔离，订阅已接受阶段与飞行计划变化自动同步；可演示音频队列开始/完成，不接真实 TTS、音频输出或模拟器。
- 新增 Core 8 项、Host.Core 4 项回归；本地 Core **1469/1469**、Host.Core **248/248**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R12.06 进入 ☑️，MOD-26 转为 ☑️；真实 TTS/音频、真实“首个音频帧”检测、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证；电脑验证 0/19。
- 提交 `bf4b0d8` 已推送；GitHub Actions 运行 [#51689298241](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51689298241) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️37/🔄82/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-27 R13.06 分角色音频设置接入统一队列（离线子范围）

- 新增 `AudioSynthesisSettings` 与 `AudioRequest.Synthesis`：`GlobalAudioManager` 可在入队时按 `GlobalAudioSettings` 的当前角色配置，把当前语言对应的音色、音量、语速、风格与默认输出通道固化到请求；请求显式通道优先，已入队请求不受后续设置修改影响；无效角色/语言仍按既有校验拒绝。
- Host 主窗口先加载 `HostAudioSettingsWorkspace`，再用同一 `GlobalAudioSettings` 构造共享 `GlobalAudioManager`，传给机长、客舱、送餐与目的地介绍工作区；`AudioSettingsWindow` 的修改作用于后续入队请求。未接真实 TTS 合成/试听/物理输出或模拟器。
- 新增 Core 5 项回归；本地 Core **1474/1474**、Host.Core **248/248**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。仅队列配置传播与快照验证，不代表真实音色、音频输出或 Windows/MSFS 验收。
- R13.06、MOD-27 保持 🔄；真实 TTS 合成、试听、物理播放、全局暂停恢复与历史联动仍待开发/电脑验证；电脑验证 0/19。
- 提交 `0c3434b` 已推送；GitHub Actions 运行 [#51694879843](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51694879843) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️37/🔄82/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-27 R13.07 手动暂停恢复与播放历史 Host 接入（离线子范围）

- `GlobalAudioManager` 新增 `PendingRequests`（返回待播请求快照副本，不改变调度顺序）。新增 `HostAudioPlaybackWorkspace`，在 Host 层封装共享管理器的开始下一条、暂停、恢复、完成、失败、取消、移除待播和清除历史，并提供活动播报/待播/历史快照。
- 新增 WPF `AudioPlaybackWindow` 与主窗口“音频控制台...”入口：可创建不同角色/优先级/通道的离线演示请求，选择活动播报手动暂停/恢复/完成/失败/取消，显示待播请求、活动播报与内存播放历史，并清理历史。仅驱动逻辑状态机，不合成语音、不打开声卡，也不声称真实音频已暂停或播放。
- 新增 Core 1 项、Host.Core 3 项回归；本地 Core **1475/1475**、Host.Core **251/251**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R13.07 进入 ☑️（离线子范围），MOD-27 继续保持 🔄（R13.01/R13.06 与真实 TTS、物理输出待完成）；真实音频暂停/恢复、真实播放历史采集、Windows 人工交互和 MSFS 2024 实机仍待电脑验证；电脑验证 0/19。
- 提交 `91e9fe8` 已推送；GitHub Actions 运行 [#51697004713](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51697004713) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️38/🔄81/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-28 抢占/过期 Host 控制台接入（离线子范围）

- `HostAudioPlaybackWorkspace` 扩展：按通道启动下一条、确认宿主停止（`ConfirmStopped`）、按请求设置取消/重播中断策略与 UTC 过期时间；快照的停止确认状态汇总全部逻辑通道。WPF 音频控制台加入启动通道、中断策略、过期秒数、“确认已停止”按钮，并在待播/活动/历史视图中显示相关状态。
- 新增 Host.Core 2 项回归，覆盖 Restart 中断后重排队、Cancel 丢弃、精确 playbackId 校验、过期请求清理和非默认通道抢占确认；本地 Host.Core **253/253**、Core **1475/1475**（未改 Core，沿用同次验证）、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。仅验证离线逻辑队列，不代表真实音频、PTT 或 Windows 人工验收。
- 提交 `2be0f97` 已推送；GitHub Actions 运行 [#51698586790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51698586790) 已成功（Linux acceptance、Windows acceptance 均 success）。
- R13.02/R13.03/R13.04/R13.05/R13.08 仍保持 🔄；Host 控制台已可操作抢占与过期，但 PTT 打断、从已播片段继续、真实音频停止确认和实机验证仍未完成。统计不变：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️38/🔄81/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-28 R13.05 消息过期完成审计（离线范围）

- 复核 `GlobalAudioQueue` 的绝对 UTC 过期检查与清理，以及本轮 `2be0f97` 在 `HostAudioPlaybackWorkspace`/WPF 音频控制台加入的过期秒数、过期请求不启动和测试 `HostAudioPlaybackWorkspaceTests`；离线代码、回归、文档与 CI 证据均具备。
- 将 **R13.05 消息过期** 置为 ☑️（离线子范围）；真实音频/物理播放期间过期仍需电脑验证。MOD-28 继续保持 🔄（R13.02/R13.03/R13.04/R13.08 及真实音频/PTT 片段继续待完成）；统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️39/🔄80/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 证据：`2be0f97`（GitHub Actions [#51698586790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51698586790) 成功），文档提交 `db60d96`。

## 2026-12-25 · MOD-32 R15.02 副驾驶与客舱事件记录 Host 接入（离线范围）

- 新增 `HostCrewEventRecorder`：仅在用户启动飞行记录后，将副驾驶检查单/客舱广播事件通过 `FlightRecorder` 写入；飞行 ID 不匹配、未启用对应开关或记录失败时返回 null，不补造时间戳或阶段。
- 新增 `HostCrewEventSettingsStore`（`crew-event-settings.json`，两个独立开关）、WPF `CrewEventRecordingWindow` 与主窗口“机组事件记录...”入口，可启停记录、切换开关并显示事件。
- `HostCabinAnnouncementWorkspace` 在已接受的广播开始事件上报客舱事件；`CopilotChecklistWindow` 在检查单读项/确认时上报副驾驶事件；均不连接真实语音、MSFS/COM。
- 新增 Host.Core 6 项 `HostCrewEventRecorderTests` 与 2 项客舱广播开始事件测试；本地 Core **1475/1475**、Host.Core **261/261**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- 提交 `1d0848e` 已推送；GitHub Actions 运行 [#51710723285](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51710723285) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 将 R15.02 置为 ☑️（离线范围）；MOD-32 保持 🔄（R15.01/R15.08、可选云备份及真实机组语音、Windows/MSFS 实机待做）；统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️40/🔄79/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-21 R09.02 自动播报（离线子范围）

- `HostCopilotChecklistWorkspace` 增加可选 `GlobalAudioManager`、`AutoReadEnabled`（默认开启）与 `LastAudioMessage`：切换机型类别/阶段、确认、重置和复飞后自动把当前读项文本入统一队列（`AudioRole.Copilot`，中文，`AudioPriority.Routine`，取消旧提示，30 秒过期）；读取只进入 ReadOut，不自动确认。显式读取始终可入队；阶段完成或替换提示时移除旧待播请求。
- WPF `CopilotChecklistWindow` 增加自动读项开关、初始读取和入队状态显示；主窗口将共享音频管理器传入。无真实 TTS、物理音频输出或模拟器联动。
- 新增 Host.Core 4 项回归；本地 Core **1475/1475**、Host.Core **265/265**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- 提交 `e366d77` 已推送；GitHub Actions 运行 [#51712984118](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51712984118) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 将 R09.02 自动播布置为 ☑️（离线子范围）；R09.01 仍 🔄（机模联动未完成），MOD-21 保持 🔄；真实 TTS/音频、Windows 人工交互和 MSFS 2024 实机仍待电脑验证；电脑验证 0/19。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️41/🔄78/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-27 R13.01 全角色共享队列与 Host 管制回复消费者（离线子范围）

- `HostAudioPlaybackWorkspace.EnqueueControllerReply(AtcPilotMessageRoutingResult?)`：仅把已处理且文本/语言有效的管制回复以 `AudioRole.AtcController`、`AudioPriority.High`、原回复语言、取消策略和唯一 `atc-reply-` 编号入共享队列；未处理结果、空文本、无效语言被拒绝且不入队。`MainWindow` 在记录管制文本后调用该入口，入队失败只追加日志，不影响会话处理。
- 该队列现已覆盖 ATC（含管制回复与语音雷达引导）、副驾驶、机长、客舱/送餐、目的地介绍、ATIS/试听与系统警报角色；系统警报/演示请求由 Host 音频控制台入队。仅离线排队与状态，不合成语音、不打开声卡、不声称真实音频或系统级告警源已验证。
- 新增 Host.Core 2 项回归；本地 Core **1475/1475**、Host.Core **267/267**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- 提交 `0c9f824` 已推送；GitHub Actions 运行 [#51716937146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51716937146) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 将 R13.01 置为 ☑️（离线范围）；MOD-27 保持 🔄（R13.06 与真实 TTS/物理输出待验）；统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️42/🔄77/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-28 R13.02/R13.03/R13.08 离线完成审计

- 复核 `GlobalAudioQueue`/`GlobalAudioManager` 与 Host 音频控制台：优先级顺序为 SafetyCritical → High → Normal → Routine、同级 FIFO；安全关键请求抢占同通道活动播报时必须先收到 `InterruptionRequired`，宿主确认停止后才能开始；不同逻辑通道各自只允许一条活动播报、可并行，同通道禁止重叠。Host 控制台和测试覆盖停止确认、通道启动与抢占范围。
- 回归证据：`GlobalAudioQueueTests`（优先级/FIFO、通道选择及非法通道）、`GlobalAudioManagerTests`（抢占需确认、确认后停止/重排、同通道互斥、跨通道并行、暂停时抢占）与 `HostAudioPlaybackWorkspaceTests`（控制台确认停止、通道抢占）。本地 Core **1475/1475**、Host.Core **267/267**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 代码状态在 `0c9f824`；对应 GitHub Actions 运行 [#51716937146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51716937146)（Linux/Windows 均 success）；前置抢占与过期控制台提交 `2be0f97` 的 [#51698586790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51698586790) 亦成功。
- 将 **R13.02、R13.03、R13.08** 置为 ☑️（离线逻辑队列范围）；R13.04 仍 🔄（音频片段续播及真实音频播放未验），MOD-28 保持 🔄；真实音频停止、物理通道绑定、PTT 打断与 Windows/MSFS 实机仍待电脑验证（PC-12/PC-13，0/19）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️45/🔄74/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-13 R06.02 Host 手动计划草稿航点级编辑（离线范围）

- `HostManualRouteWorkspace` 新增 `PreviewInsertWaypoint`、`PreviewReplaceWaypoint`、`PreviewRemoveWaypoint`、`PreviewMoveWaypoint`，复用 `ManualRouteDraftEditor` 生成整版差异审阅；非法位置/标签/首航点入向航路直接拒绝，旧基线返回 `null`，原草稿不变。
- WPF `ManualRouteWindow` 新增航点级编辑区（位置、标签、入向航路、插入/替换/删除/上移/下移）；每步先看整版差异，明确确认后才替换当前草稿；窗口仅内存状态，关闭丢弃，不写飞行计划文件。
- 新增 4 项 `HostManualRouteWorkspaceTests`；本地 Core **1475/1475**、Host.Core **272/272**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `8e71022` 已推送；GitHub Actions 运行 [#51737687152](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51737687152) 的 Linux acceptance、Windows acceptance 均 success。
- 将 **R06.02** 置为 ☑️（按原清单范围：手动输入航路和航点；真实导航数据、Windows 桌面人工操作与实机仍属电脑验证，不计入开发完成）；MOD-13 置为 ☑️；不解析真实导航、不激活计划、不连接 MSFS/COM。统计：44 模块 ☑️10/🔄25/⚠️1/☐8；140 追踪项 ☑️47/🔄72/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序继续其余未完成项中可离线验证的部分；最先为 MOD-09 R05.01 的 WPF 机场地图渲染（仅渲染已核验要素与空态，不伪造地图几何或真实设施数据；R05.02/R05.03/R05.05/R05.09 仍待真实地景/设施证据与实机验证）。MOD-12/14/15 离线可验证部分已完成，不重复作为离线项。

## 2026-12-25 · MOD-32 R15.01 Host 自动飞行事件记录（离线范围）

- 用户启动飞行记录后，`HostCrewEventRecorder` 在 `FlightStarted`/`FlightEnded` 生命周期内按飞行 ID 写入状态、阶段、航线、管制回复、复诵核对和席位/频率变化；仍复用 `FlightRecorder` 校验与 JSONL 写入，不推断缺失值，记录失败不阻断基础管制。
- `MainWindow` 在 Bridge 遥测（约 1 秒节流状态、捕获阶段/航线事件）、已处理报文（管制事件和席位变化）与 `ReadbackWindow.Verify`（复诵事件）处调用自动记录器；`HostSessionWorkspace.GetLatestCompletedHandoff` 仅提供已完成交接记录用于频率/电台。WPF 入口为“飞行事件...”。不包含真实 COM 调谐、真实音频或 MSFS 实机。
- 生命周期回归与自动事件测试：`HostCrewEventRecorderTests` 覆盖状态/航向归一、阶段、航线、管制、复诵、转频、错误飞行 ID 忽略及结束写入；本地 Core **1475/1475**、Host.Core **268/268**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `8287b9b` 已推送；GitHub Actions 运行 [#51732013814](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51732013814) 的 Linux acceptance、Windows acceptance 均 success。
- 将 **R15.01** 置为 ☑️（离线范围）；MOD-32 保持 🔄（R15.08 可选云备份、真实 MSFS/COM 与实机验证待做）；统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️46/🔄73/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：MOD-12/14/15 的离线可验证部分已完成，整体仍为 🔄（剩余为真实 SimBrief 网络/账号、可信导航数据与 FMS/MSFS 适配器、机模接口及实机验证），不得重复作为离线开发项；下一窗口应按清单从其余未完成项中继续可离线验证的部分。

## 2026-12-25 · MOD-39 R16.09 手机及邮箱注册登录、验证与找回（离线账号边界）

- 新增 `AccountModels`、`AccountValidation`、`IAccountService`、`OfflineAccountService`、`AccountSessionVault`（`IAccountSessionVault`、`InMemoryAccountSessionVault`、`AccountScopedDataStore`）与 `AccountClient`：离线参考服务管理验证码 10 分钟有效、60 秒重发冷却、最多 5 次尝试、PBKDF2-SHA256 100000 次凭据、30 天会话与退出/找回撤销；手机号/邮箱注册、验证、登录、找回和退出；重复提交、过期/错误验证码和未知会话返回明确状态。
- 客户端只保存最小会话信息（令牌不含密码），会话仅存进程内存 vault；切换账号/离线退出清空 `AccountScopedDataStore`；离线退出返回 `SignedOutLocally` 且本地 ATC 继续；服务不可达返回 `ServiceUnavailable` 并保留当前会话；账号云特性状态经 `CloudServiceContinuity` 上报。
- 新增 `AccountServiceTests` 8 项（含跨账号隔离、离线退出、服务不可达、会话过期）。本地 Core **1519/1519**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `7a49114` 已推送；GitHub Actions 运行 [#51771978541](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51771978541) 两个作业 success。
- R16.09 置为 ☑️（离线范围）；MOD-39 置为 ☑️（离线账号边界）。真实云账号/短信/邮件、OS 受保护持久化会话、WPF 账号界面与 Windows 实机验证仍属电脑验证；统计：44 模块 ☑️12/🔄24/⚠️1/☐7；140 追踪项 ☑️57/🔄62/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-35 / R06.04、R16.01 实时航线地图的离线可验证部分（Core 计划线/自机/实飞轨迹/航段进度与失效标注；真实 MSFS 遥测与 Windows 地图渲染仍归 PC-09）。

## 2026-12-25 · MOD-40 R16.10 国内云成本记录与 R16.12 云故障本地管制边界（离线范围）

- 新增 `CloudServiceEvaluation`/`CloudServiceProvider`/`CloudServiceFreeTier`/`CloudServicePrice`/`CloudServiceEvaluationSource`、`CloudServiceEvaluationValidator` 与 `CloudServiceEvaluationJson`，配套 [data/cloud-service-evaluation.json](../data/cloud-service-evaluation.json) 和 [schema](../data/cloud-service-evaluation.schema.json)。记录腾讯云与阿里云国内短信（验证码/通知）的公开套餐价、阶梯价、免费额度条件、来源、抓取日期与限制；未登录账号、未开通服务、未核对实名/企业认证资格与实际账户报价，仅作候选资料，不选定供应商。腾讯云首次开通个人认证 100 条/企业认证 200 条国内验证码/通知短信、3 个月有效；阿里云“100 条免费短信”仅限中国境外，不计入国内免费额度；CloudBase 短信/邮箱额度未取得可核实明细。
- 新增 `CloudServiceContinuity`：账号、短信验证、云备份、语音合成四类可选云特性独立报告；`LocalBasicAtcAvailable` 恒为 true；未知/故障状态不可用，可用状态清除故障；不发起网络调用，不阻塞本地基础管制。
- 新增 Core `CloudServiceEvaluationTests` 8 项、`CloudServiceContinuityTests` 5 项，Host.Core `CloudOutageLocalAtcTests` 2 项（全部云特性故障时本地 ATC 仍处理报文，恢复不改变本地会话状态）。本地 Core **1511/1511**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `f795dda`、`4a4b873`、`60c0c46` 已推送；GitHub Actions 运行 [#51757846741](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51757846741) 两个作业 success，运行 [#51758815874](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51758815874)（`60c0c46`）两个作业 success。
- 将 R16.10、R16.12 置为 ☑️（离线范围）；MOD-40 保持 🔄（R16.09 未完成；真实云账号/短信/云备份、实际账户资格与 Windows 实机未验）。统计：44 模块 ☑️11/🔄25/⚠️1/☐7；140 追踪项 ☑️56/🔄63/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序做 MOD-39 / R16.09 手机及邮箱注册登录、验证与找回的离线账号边界（服务端规则、客户端受保护会话、换账号与离线退出数据隔离；真实国内云账号/短信/邮件和 Windows 验证仍待电脑验证）。

## 2026-12-25 · MOD-20 全国航司呼号目录与识别（离线范围；R10.02 仍 🔄）

- `AirlineCallsignCatalog` 由 10 家扩展为 54 家国内公共运输承运人（2026-10 公开航司清单口径）：新增北京航空（BJN/CA，京华，AIR JINGHUA）与中航货运航空（CCO/ZY，远望，AVIC CARGO），移除国航内蒙古（CNM，蒙元/MENGYUAN）。每条记录含中文名、中文简称、中文无线电台呼号、英文名、ICAO、IATA、英文无线电呼号、经交叉核对的英文别名（`RadioAliases`）与来源（`Source`）；ICAO、中文名、中文呼号和英文无线电呼号全目录唯一。
- 目录增加 `FindAllByIataCode` 返回全部同码航司（CA 4 家：CCA/CCD/BJN/CAO；CZ 2 家：CSN/CSG）；IATA 仅用于识别与冲突说明，仍不参与语音呼号解析。`AtcIntentParser`、`TryResolveCallsign`/`TryNormalizeCallsign` 与 `AirlineCallsignReadout` 覆盖 54 家并保留前导零与尾字母读法。
- 更新 `AtcAirlineAndRouteRecognitionTests`：目录数 54，ICAO/中文名/中文呼号/英文无线电呼号唯一、字段完整且来源非空，CA/CZ 冲突查询、英文别名（Shanghai Air/China United/Bo Hai/Shunfeng）、中文别名（浪花）、CNM 不存在、BJN/CCO 识别与中英文读法。本地 Core **1498/1498**、Host.Core **277/277**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `f2a96da` 已推送；GitHub Actions 运行 [#51753147964](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51753147964) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R10.01、R10.03、R10.04、R10.05 置为 ☑️（离线范围）；R10.02 保持 🔄（54 家已用 FAA JO 7340.2P、CAAC 公告与公开航司清单交叉核对，逐家最终核实与真实语音/发音验收未完成）；MOD-20 保持 🔄。统计：44 模块 ☑️11/🔄24/⚠️1/☐8；140 追踪项 ☑️54/🔄65/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：R10.02 剩余为逐家官方来源核实与真实语音/发音验收，不再作为离线代码项。按清单顺序复核 MOD-21 R09.01 与 MOD-27–MOD-38 的剩余项后，确认它们均依赖真实机模/MSFS/COM/音频/外部来源；下一项可离线推进的是 MOD-39 R16.09 账号离线边界或 MOD-40 R16.10/R16.12（国内云成本记录、云故障时保留本地基础管制），以最新交接为准；MOD-42/43 依赖 Windows 安装环境。

## 2026-12-25 · MOD-34 R15.05–R15.07 Host 着陆分析入口（离线范围）

- 新增 `HostLandingAnalysisWorkspace` 与 WPF `LandingAnalysisWindow`，主窗口增加“着陆分析...”入口；只读分析操作员选择的着陆请求 JSON（采样、跑道几何、气象与评分规则取自文件）；`Samples` 为空时按 `FlightId` 从本机航班记录读取 `StatusObserved` 事件构造样本，只使用实际记录到的字段。不连接 MSFS/COM，不改变飞行或电台状态。
- 请求文件超过 2 MiB、JSON/形状无效、缺少时间策略、无可用样本或归档检索有问题时显式报告，不生成未经验证的合格结论；姿态、构型等未记录字段仍标注缺测。报告展示每次接地的指标/缺测原因、弹跳/再次着陆、评分与规则、复飞。
- 新增 5 项 `HostLandingAnalysisWorkspaceTests`；本地 Core **1475/1475**、Host.Core **277/277**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `c997cab` 已推送；GitHub Actions 运行 [#51739517735](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51739517735) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R15.05、R15.06、R15.07 置为 ☑️（离线范围）；MOD-34 置为 ☑️；真实 MSFS/COM、真实天气/机型/跑道规则数据、Windows 桌面人工操作与实机验证仍属电脑验证。统计：44 模块 ☑️11/🔄24/⚠️1/☐8；140 追踪项 ☑️50/🔄69/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：MOD-09 R05.01 的 WPF 地图渲染缺少已核验的机场地图要素数据源，离线阶段无法真实呈现，不重复作为离线项；按清单顺序最先可离线推进的是 MOD-20 R10.01–R10.05 的全国航司目录、英文无线电名称与呼号读音/航班号匹配（真实语音、发音验收与 Windows 实机仍待电脑验证）。MOD-12/14/15 离线可验证部分已完成，不重复作为离线项。

## 2026-12-25 · MOD-35 R06.04、R16.01 离线航线地图与 Host 只读显示（离线范围）

- 新增 `RouteMapModels`、`RouteMapService`：计划线、实际轨迹、自机与已核实进度分层；缺少坐标的航点不猜测、不跨缺口连线；位置过期时停更进度并把自机标记为失效；按计划版本与航点序号推进，不跳到后续同名航点；改版重置进度但保留已飞轨迹。
- Host 新增“航线地图...”只读窗口和 Canvas 投影图层，`MainWindow` 从 Bridge 遥测写入 `FlightTrackRecorder`，`HostSessionWorkspace.GetActiveFlightPlan` 提供活动计划；不连接 MSFS/COM，不修改飞行或电台状态。
- 新增 `RouteMapServiceTests` 7 项与 `HostFlightPlanTests.ActiveFlightPlanAccessorReturnsActivatedPlanOnly` 1 项；本地 Core **1526/1526**、Host.Core **280/280**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `82f657b` 已推送；GitHub Actions 运行 [51780774618](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51780774618) 的 Linux acceptance、Windows acceptance 均 success。
- R06.04、R16.01 置为 ☑️（离线范围）；MOD-35 置为 ☑️（离线核心与 Host 只读显示）。真实 MSFS 计划/遥测接入、Windows 地图窗口人工操作与实机验证仍属 PC-09；统计：44 模块 ☑️13/🔄23/⚠️1/☐7；140 追踪项 ☑️59/🔄60/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-41 / R16.05、V41 主界面与模块 UI、无线电面板的离线可验证部分（真实 COM/音频与 Windows 实机仍归 PC-15）；MOD-36/37、MOD-38 R16.04 需 MSFS 或真实外部来源，MOD-42/43 需 Windows 安装与兼容环境。

## 2026-12-25 · MOD-41 V41 无线电面板与快捷键冲突检查（离线范围）

- 新增 `RadioPanelModels` 与 `RadioPanelService`（含 `RadioPanelShortcutAnalyzer`）：从当前会话与无线电状态构建只读面板快照，显示 COM1/COM2 主备频率、可用/过期/缺测状态、模拟器发射选择与面板判定发射电台、当前/预期下一/待转频席位、联系状态、待确认复诵与最近发送结果；缺少或过期数据显式标注，不猜测频率、不调谐电台。
- PTT、复诵、转频快捷键使用统一设置 `HostRadioPanelShortcutStore`（`radio-panel-shortcuts.json`，默认 F8/F9/F10）；无效键或同一按键绑定多个动作（尤其复诵与转频）为硬冲突并在保存前拒绝，问题和冲突在面板显示。该设置不注册全局快捷键。
- Host 新增“无线电面板...”只读窗口；`MainWindow` 从 Bridge 遥测解析 `com1Khz`/`com2Khz`/主备频率与 `transmitRadio`，断连或无效遥测时清除/保持未知；未接入真实 COM、音频、全局按键捕获或自动改频。
- 新增 Core `RadioPanelServiceTests` 7 项、Host.Core `HostRadioPanelWorkspaceTests` 7 项；本地 Core **1533/1533**、Host.Core **287/287**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `f32a5b7` 已推送；GitHub Actions 运行 [#51783851057](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51783851057) 的 Linux acceptance（job 160089300653）、Windows acceptance（job 160089300303）均 success。
- 将 V41 置为 ☑️（离线范围）；R16.05 仍为 ☐（仪表板与完整功能页未开始），MOD-41 由 ☐ 调整为 🔄。统计：44 模块 ☑️13/🔄24/⚠️1/☐6；140 追踪项 ☑️60/🔄59/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-41 R16.05 的离线可验证部分（主仪表板/功能页统一会话快照与入口）；真实 COM/音频、全局快捷键注册与 Windows 实机验证归 PC-15。MOD-42/43 需 Windows 安装与兼容环境，MOD-36/37、MOD-38 R16.04 等需 MSFS 或真实外部来源。

## 2026-12-25 · MOD-41 R16.05 仪表板与功能页（离线范围）

- 新增 `DesktopShellModels` 与 `MainDashboardService`：固定仪表板合成连接、当前席位、收发、电台与人工接管状态，缺失/过期/等待转频显式标注并对问题去重；内置七个功能页目录（计划与导航、机场与雷达、机组与客舱、语音、记录与回放、账户与更新、诊断），标明可用/部分可用/不可用；不编造遥测、不强制登录。
- `MainWindow` 增加顶部固定仪表板与“功能页...”入口；`ModulePagesWindow` 将页面动作路由到现有桌面入口；账户与更新、机场与雷达等未接入部分明确标注；不连接真实 COM/音频、不注册全局快捷键。
- 新增 Core `MainDashboardServiceTests` 6 项；本地 Core **1539/1539**、Host.Core **287/287**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `901e4d0` 已推送；GitHub Actions 运行 [51787605701](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51787605701) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R16.05 置为 ☑️（离线范围）；MOD-41 由 🔄 调整为 ☑️（离线范围；真实 COM/音频、全局快捷键与 Windows 界面人工操作仍属 PC-15，账户/更新窗口归 PC-16/PC-17 对应项）。统计：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️61/🔄58/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：复核剩余未完成项（MOD-36/37 模拟器交通与联机、MOD-38 R16.04 真实外部来源、MOD-42/43 Windows 安装与兼容环境、R01.10 实机证据、R10.02 发音与语音、V01 真实模型、MOD-40 云服务提供方等）均需 Windows/MSFS 2024、真实 COM/音频或外部来源；离线可验证部分已按清单顺序完成，等待用户提供 Windows 测试环境后按 [PC_VERIFICATION.md](PC_VERIFICATION.md) 统一验证。

## 2026-12-26 · MOD-04 R17.04 Host 离线放行/改航状态入口（离线子范围；MOD-04 仍 🔄）

- 新增 `HostRouteReleaseCoordinator`（Host.Core）与 `RoutePreviewWindow` “放行 / 改航”页：按会话键持有独立 `RouteReleaseGate`；审核航线包按原字节固定独立 SHA-256；支持激活、锚点改航、取消待处理改航；拒绝保留当前快照并返回稳定错误码；不接 COM/MSFS/AtcSession，不生成许可或转频。
- `MainWindow`、`CoverageWindow` 共享同一协调器并传当前会话 ID；无选中会话时使用 `__preview__` 预览键。
- 新增 `HostRouteReleaseCoordinatorTests` 6 项；本地 Core **1539/1539**、Host.Core **293/293**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `11b94c7` 已推送；GitHub Actions 运行 [51853620585](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51853620585) 的 Linux acceptance、Windows acceptance 均 success。
- R17.04、MOD-04 保持 🔄（完整航路点/扇区解析、实际飞行计划接入、真实 COM 与实机仍待完成）；统计不变：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️61/🔄58/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-09 / R05.01 独立机场地图的剩余离线部分（现有离线图层组装与 Host 入口已具备，缺少 WPF 真渲染/窗口；真实设施数据与实机仍归 PC-04/PC-05）。之后处理 MOD-43 / R16.08 安全退出与凭据清理的离线部分；MOD-36/37/42、MOD-38 R16.04、R01.10 实机、R10.02 语音等仍依赖 Windows/MSFS/真实 COM/外部来源。

## 2026-12-26 · MOD-09 R05.01 独立机场地图离线渲染（离线范围）

- 新增 `HostAirportMapWorkspace`：严格 JSON 读取操作员选择的机场地图请求（2 MiB 上限，拒绝重复属性/未知成员），按可信来源、同一机场、UTC 30 秒内、要素集合完整与唯一要素 ID 调用 `AirportMapService.BuildMapView`；评估时间默认主机 UTC，也可显式提供 UTC 快照时间；不可靠几何保留但清空坐标，不画到 (0,0)。
- 新增 WPF `AirportMapWindow` 与主窗口“机场地图...”入口：以 Canvas 按东向/北向 mm 绘制可靠点要素，支持跑道/滑行道/机坪/机位图层开关；显示图层说明、要素清单、未绘制要素和问题；不连接 MSFS/COM 或实时交通。
- `AirportMapService` 地图说明改为“供独立地图窗口渲染，不代表实时模拟器数据”。
- 新增 `HostAirportMapWorkspaceTests` 5 项；本地 Core **1539/1539**、Host.Core **298/298**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `51c552c` 已推送；GitHub Actions 运行 [51854879532](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51854879532) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R05.01 置为 ☑️（离线范围）；MOD-09 保持 🔄（R05.02/R05.03/R05.05/R05.09 的实时设施证据与实机验证未完成）。统计：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️62/🔄57/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-43 / R16.08 安全退出与凭据/会话文件清理的离线可验证部分；真实 MSFS/COM、Windows 安装/兼容环境与外部服务验证继续挂起在 PC 清单。

## 2026-12-26 · MOD-43 R16.08 安全退出、凭据与会话文件清理（离线范围）

- 新增 `HostSafeExitService`：应用数据目录下 `active-session.json` 会话标记（schema v1，进程编号+进程启动时间）；`session-policy.json` 持久化网吧模式；网吧模式正常退出清理凭据/账号设置（`simbrief-authorization.json`、`simbrief-settings.json`、`doubao-stt-settings.json`、`doubao-tts-settings.json`）及会话文件（`processed-events.jsonl`、`flight-identities.jsonl`、`history/`、`flights/`），保留音频/机模/回读等非敏感偏好；家庭模式保留本地数据。
- 启动时 `RecoverPreviousSession` 先于历史/航班存储创建：上一会话进程仍存活则保留标记，进程已死亡按标记或当前策略清理；无效标记只报告、不删除；清理限制在应用数据目录、拒绝重解析点、失败保留标记下次重试。`MainWindow` 增加“网吧模式（退出时清理凭据与会话文件）”复选框，`OnClosed` 在停采集/释放 Bridge 后调用 `CompleteSession`。
- 新增 `HostSafeExitServiceTests` 9 项；本地 Core **1539/1539**、Host.Core **307/307**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `230c278` 已推送；GitHub Actions 运行 [51856831909](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51856831909) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R16.08 置为 ☑️（离线范围）；MOD-43 由 ☐ 调整为 🔄（R16.13 发布打包、兼容矩阵与验收记录未完成；Windows 安装/网吧环境未验）。统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️63/🔄57/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：复核并推进剩余可离线子项（先评估 MOD-19 / R03.03 驾驶舱手调检测的离线检测子范围）；MOD-36/37 交通与联机、MOD-42 安装程序、MOD-43 R16.13、R16.04 真实来源、R01.10 实机证据等需 Windows/MSFS/外部环境。

## 2026-12-26 · MOD-19 R03.03 驾驶舱手调检测（离线范围）

- 新增 `CockpitManualTuningDetector` 与 `CockpitManualTuningModels`：比较同一 COM 的连续观测，支持调用方传入预期的活动/备用频率；未匹配预期的变化返回 `ManualChange`，匹配预期返回 `ExpectedChange`，不可用/缺测重置基线，过期或重复时间戳的观测被忽略。检测器只报告变化，不调谐电台、不取消命令或改变会话；调用方命中后停止自动流程、重读设备并转人工确认。
- `HostRadioPanelWorkspace.ObserveTelemetry` 解析 Bridge 遥测后对 COM1/COM2 运行检测，手调命中写入面板 `Issues`；`ClearTelemetry`、基线与不可用状态清除提示。无线电面板仍为只读，不连接真实 COM/音频。
- 新增 Core `CockpitManualTuningDetectorTests` 9 项、Host.Core `HostRadioPanelWorkspaceTests` 1 项；本地 Core **1548/1548**、Host.Core **308/308**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `bdc43b0` 已推送；GitHub Actions 运行 [51858133566](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51858133566) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R03.03 置为 ☑️（离线范围）；MOD-19 保持 ⚠️（R03.04 真实主备读回及实机手调、自动流程撤权与六种组合仍待 PC-03/LIVE-01/02 验证）。统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️64/🔄56/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单复核剩余开发项的可离线子范围；安装/发布（R16.13）、云备份（R16.06/R16.07）、真实来源（R16.04）、交通与联机（R04.02/R16.02/R16.03/R04.03）及实机/语音项当前依赖 Windows、MSFS 2024、外部服务或真实设备，按电脑验证清单挂起，不因等待而虚构完成。

## 2026-12-26 · MOD-01 R01.10 Host 离线许可审核预览（离线子范围；MOD-01 仍 🔄）

- 新增 `HostClearanceReviewWorkspace`：操作员选择请求 JSON，显式声明呼号、机场、席位/阶段、申请意图与证据输入；未提供 policy 时默认不信任任何观测来源，METAR 必须可解析并同时提供观测时间。审核通过真实 `OperationalClearanceGate` 与临时 `AtcSession`（使用 `OfflineOperationalClearanceEvidenceProvider`）执行；结果仅表示可提交管制员复核，不表示已发出许可。
- 新增 WPF `ClearanceReviewWindow` 与主窗口“许可审核...”入口：只读显示审核结果、失败原因、证据快照；不接 MSFS/COM/网络，不改变会话、电台或航班记录。
- 新增 Host.Core `HostClearanceReviewWorkspaceTests` 7 项；本地 Core **1548/1548**、Host.Core **315/315**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `57a7b26` 已推送；GitHub Actions 运行 [51859522146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51859522146) 的 Linux acceptance、Windows acceptance 均 success。
- R01.10 与 MOD-01 保持 🔄：本次仅补 Host 离线审核预览；生产证据提供器、Host 真实流程接线、MSFS 2024 飞行执行证据与实机验收仍待完成。统计不变：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️64/🔄56/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单继续复核剩余可离线子项（不得把实机门槛等同于整个条目不可离线）；真实 Windows/MSFS 2024、COM、音频与外部服务项继续挂起在 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · MOD-06 R04.01 Host 自机飞行条（离线范围）

- 新增 `HostOwnshipStripWorkspace`（`src/ChineseAiAtc.Host.Core/HostOwnshipStripWorkspace.cs`）：从最新 Bridge 遥测映射 `OwnshipObservation` 交给 Core `OwnshipFlightStripAssembler`，解析、节流、新鲜度与缺测处理留在 Core；`Observe` 对无效遥测保留上次观测并使其老化，呼号缺失时只用于解析的占位符不会写入飞行条，`Clear` 使飞行条回到 Missing；只读，不接 MSFS、COM 或网络。
- `MainWindow` 在会话遥测更新时推进自机飞行条，会话切换时清空；`RouteMapWindow` 增加可选飞行条提供器并在 `StripText` 显示 `DisplayText`、缺测与问题，未提供时显示“自机飞行条：未提供。”。
- 新增 Host.Core `HostOwnshipStripWorkspaceTests` 4 项；本地 Core **1548/1548**、Host.Core **319/319**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `d46147c` 已推送；GitHub Actions 运行 [51860731827](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51860731827) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R04.01 置为 ☑️（离线范围）；MOD-06 保持 🔄（实时自机雷达、交通与冲突等其余项待做）。统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️65/🔄55/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单复核剩余可离线子项（重点核实 MOD-21 R09.01 的机模联动/换机重验是否仍有离线可做部分）；Windows/MSFS 2024、真实 COM、音频与外部服务项继续挂在 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · MOD-21 R09.01 检查单机模联动与换机重验（离线范围）

- 新增 `HostChecklistAircraftLinkWorkspace`（`src/ChineseAiAtc.Host.Core/HostChecklistAircraftLinkWorkspace.cs`）：操作员显式声明 Bridge 机模标题到 4 类检查单模板的联动，保存于 `%LOCALAPPDATA%/ChineseAiAtcPro/checklist-aircraft-links.json`（schemaVersion 1、最多 100 条、128 KiB 上限、严格 JSON、原子写入并在失败时回滚）；标题校验 1–256 个非控制字符，匹配不区分大小写；重复/非法/超限条目加载时忽略并警告；不根据标题猜测类别。
- 新增 `HostChecklistAircraftLinkTracker`：按 Bridge 进程实例、连接代次与标题组成的 `SourceKey` 检测身份变化/失效；身份不可用时不给出联动类别、不沿用旧标题。`CopilotChecklistSession.RevalidateForAircraftChange` 与 `HostCopilotChecklistWorkspace.RevalidateForAircraftChange` 会清空全部确认并回到航前；有联动时应用声明类别，无联动或身份缺失时保留当前类别并等待人工确认。
- `CopilotChecklistWindow` 增加机模身份/联动状态、绑定与解除按钮和 1 秒身份轮询（读取 `BridgeAircraftIdentityReader` 的 6 秒新鲜度约束）；`MainWindow` 将 `_bridgeSupervisor` 传入窗口。自动读项仍只把当前项加入统一音频队列，不自动确认。
- 新增 Core 1 项、Host.Core 4 项回归；本地 Core **1549/1549**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `e028029` 已推送；GitHub Actions 运行 [51862144608](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51862144608) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R09.01 置为 ☑️（离线范围）；MOD-21 置为 ☑️（离线范围；R09.02/R09.03/R09.05 均已 ☑️）。真实机模探测、各机型专属程序内容、真实 TTS/音频、Windows 人工交互与 MSFS 2024 实机仍属 PC-13。统计：44 模块 ☑️15/🔄23/⚠️1/☐5；140 追踪项 ☑️66/🔄54/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单复核剩余可离线子项（重点核对 MOD-04 R17.04 的完整航路点/实际飞行计划接入等是否可离线继续）；Windows/MSFS 2024、真实 COM、音频与外部服务项继续挂在 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · MOD-04 R17.04 SimBrief OFP 航路规范化（离线子范围）

- 新增 `SimBriefRoutePlanBuilder`：把已接受的操作员 OFP 计划规范化为 `RoutePlan` 与 `RouteWaypointClaim`；校验起降机场、导航版本与离/进近席位成对；优先 navlog 航点，无 navlog 时用结构化航段，SID/STAR 未展开显式报告且不猜程序航点；重复同名航点按出现顺序编号（`#2`/`#3`）；结构化航路限制 token 仅绑定 From/To 精确匹配的航段；坐标不全/越界置空并报告；断链、自环、非法/不足航点 fail-closed；`NavigationIdentityValidated` 恒为 false。
- 新增 Core `SimBriefRoutePlanBuilderTests` 7 项；本地 Core **1556/1556**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `5ac5806` 已推送；GitHub Actions 运行 [51864599813](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51864599813) 的 Linux acceptance、Windows acceptance 均 success。
- R17.04 与 MOD-04 保持 🔄：本次仅补 OFP 航路规范化；完整航路点/扇区解析、实际飞行计划接入、真实 COM 与实机验收仍待完成。统计不变：44 模块 ☑️15/🔄23/⚠️1/☐5；140 追踪项 ☑️66/🔄54/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：继续按清单复核剩余开发项的可离线子范围；Windows/MSFS 2024、真实 COM、音频与外部服务项继续挂起在 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · MOD-19 V19 复诵与转频独立配置及六种组合（离线范围）

- 补齐 V19 的 CI 证据：原实现提交 `833a878` 的离线状态机、设置与界面覆盖六种复诵/转频组合、三种人工授权触发、自动/人工确认、取消与阶段变化清理；本次新增 2 项回归覆盖单项模式变更不改变另一配置、非法转频模式拒绝并保持当前值。
- 本地 Core **1558/1558**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `833a878`、`f252c39` 均已在 main；GitHub Actions 运行 [51866834121](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51866834121) 的 Linux acceptance、Windows acceptance 均 success。
- 将 V19 置为 ☑️（离线范围）；MOD-19 保持 ⚠️：R03.01、R03.02、R03.05–R03.07 的真实 COM 调谐/席位切换、系统级点击与快捷键、驾驶舱手调与实机组合验证仍未完成（PC-06/LIVE-01）。统计：44 模块 ☑️15/🔄23/⚠️1/☐5；140 追踪项 ☑️67/🔄53/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：继续按清单复核剩余开发项的可离线子范围；Windows/MSFS 2024、真实 COM、音频与外部服务项继续挂起在 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · MOD-04 R17.04 从已确认飞行计划激活离线放行状态（Host 接入）

- `HostRouteReleaseCoordinator` 新增 `ActivatePlanFiles`/`ActivatePlan`：用 `SimBriefRoutePlanBuilder` 把当前会话已确认的 `SimBriefPlanResult` 规范化为 `RoutePlan`，仅完整计划进入 `RouteReleaseGate.Activate`；机场项目编号、导航版本与离/进近席位由操作员提供，审核包原字节与独立 SHA-256 必填，失败保留旧快照并返回问题码；导航身份未验证，不接 COM/AtcSession，不产生许可或转频。
- `RoutePreviewWindow` 新增“当前计划放行”页，复用“放行 / 改航”页的审核包与 SHA；`MainWindow`/`CoverageWindow` 传入当前会话的 `ActiveFlightPlan.Plan`。`HostRouteReleaseCoordinatorTests` 新增 3 项（成功发布并从 OFP 形成 `FIX:A`…`FIX:B`、缺计划/审核包拒绝且不发布、文件入口失败保留旧状态）。
- 本地 Core **1558/1558**、Host.Core **326/326**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。提交 `9e63ab9`；GitHub Actions 运行 [51870619481](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51870619481) 的 Linux acceptance、Windows acceptance 均 success。
- R17.04 与 MOD-04 保持 🔄：剩余完整航路点/扇区解析、真实飞行计划、真实 COM 与 MSFS 实机验证。按追踪矩阵重新统计：44 模块 ☑️15/🔄25/⚠️1/☐3；140 追踪项 ☑️67/🔄62/⚠️1/☐10（此前记录的 15/23/1/5 与 67/53/1/19 有误，本次按矩阵行逐项重算）；电脑验证 0/19，完整产品验收 0/44。
- 下一项：继续按清单复核剩余可离线子项；已核对的剩余项依赖 Windows/MSFS 2024、真实 COM/音频、云账号/凭据、外部来源或权威导航/扇区数据，不能离线伪造。

## 2026-12-26 · 离线批次：交通展示、账号/AI/豆包/云备份与安装脚本（多模块）

- 提交 `a323667`（MOD-19 / MOD-36 / MOD-37）：Host Bridge 客户端新增 `TuneActiveFrequencyAsync`（通过 fixture 验证 TUNE 命令、radioResult 接受/拒绝、超时或停桥失败；未接桌面界面，真实 COM 待验）；Host 新增 `HostTrafficDisplay`，显示完整/部分快照、桥接来源、样本年龄、可读/未知目标和“AI 类型未知”分类，部分快照只用于观察不能建会话；多人部分新增能力模型与 `MultiplayerTrafficPresenter`，Host 状态显示“不可用/仅模拟器”、可见范围与限制说明。CI 运行 [51882701069](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51882701069) 的 Linux、Windows 作业均 success。
- 提交 `5a8491f`（MOD-32 / MOD-40 / MOD-41 / MOD-42）：新增账号离线窗口（注册/验证/登录/找回/退出，隔离账号数据）、OpenAI 兼容 HTTP AI 候选提供方（仅产出候选并受确定性校验约束、密钥只从环境变量读取、失败回退离线规则）、豆包 v3 协议帧与 STT/TTS 客户端（真实授权与音频待验）、可选云备份（航班日志复制到操作员指定/同步目录、保留份数、恢复、Host 窗口；不接云服务 API）、单 Windows 安装包脚本（Inno Setup 生成 `Chinese-AI-ATC-Pro-Setup.exe`、环境检测、更新清单校验、卸载清理；未在 Windows 构建/实测）。CI 运行 [51887324986](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51887324986) 的 Linux、Windows 作业均 success。
- 本地验证：Core **1588/1588**、Host.Core **332/332**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 清单更新：V01、R16.02、R16.03、R04.03、R15.08 置 ☑️（离线范围）；MOD-32、MOD-37 转 ☑️；MOD-36、MOD-42 转 🔄（R04.02 保持 🔄：桥接未提供可信 AI/对象类型分类；MOD-42 五项为 🔄：安装/检测/更新脚本已写但未在 Windows 构建实测）。统计：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1（仅 R16.13 未开始）；电脑验证 **0/20**（新增 PC-20 AI 候选提供方真实端点验证），完整产品验收 0/44。
- 电脑验证盘点见 [PC_VERIFICATION.md](PC_VERIFICATION.md)：本轮新增/改动均需 Windows/MSFS 2024、真实 COM、真实豆包账号、真实外部服务或安装环境验证，已更新 PC-03/PC-09/PC-12/PC-14/PC-16/PC-17 备注并新增 PC-20；待定不等于通过。
- 下一项：原清单的离线可写代码已补齐；剩余追踪项均依赖实机/真实外部环境。按 PC_VERIFICATION.md 完成电脑验证，或等待用户指派新的离线缺口。

## 2026-12-26 · MOD-08 R04.09 Host 飞行员接管入口接线（离线范围）

- 新增 `HostPilotTakeoverFactory.CreateDefault`：构造 `HostPilotTakeoverCoordinator` 时默认接入语音雷达引导、自动驾驶联动、进近排序、进近引导、跑道冲突五个既有协调器；只做组合，不馈入遥测、不产生许可或转频。`MainWindow` 用共享 `GlobalAudioManager` 创建，并在顶部增加“飞行员接管/解除接管”按钮，对所选会话调用统一接管/解除（解除按钮即显式确认），结果写入日志与仪表板；解除不会自动重开自动驾驶联动或恢复已撤销语音引导。
- 新增 Host.Core `HostPilotTakeoverFactoryTests` 1 项：默认工厂接入 5 个协调器且“未集成”为 0；接管后 `IsTakeoverActive` 生效、无音频入队；未确认解除被拒绝；确认解除后状态释放。本地 Host.Core **333/333**（Core 未改动，最近全量 **1588/1588**）、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `c4e5107` 已推送；GitHub Actions 运行 [51897591938](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51897591938) 的 Linux acceptance（job 160453265859）、Windows acceptance（job 160453266172）均 success。
- R04.09 与 MOD-08 保持 🔄：本次补齐桌面接管/解除按钮与五协调器默认接入；真实 MSFS 遥测/自动驾驶、语音输出、进近/排序/冲突生产数据与实机接管验收仍待 PC-09/PC-10。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。
- 下一项：继续把 Host.Core 中未接界面的协调器接入桌面（候选：无线电面板调谐按钮、进近引导/排序 UI、ATIS 播放窗口等）；每项按离线范围验证，不把离线代码完成当成实机通过。

## 2026-12-26 · MOD-19 R03.02 无线电面板手动调谐入口（离线范围）

- 新增 Host.Core `HostRadioTuneRequestBuilder.TryBuild(BridgeRadioTelemetry? telemetry, RadioUnit unit, string? targetMhzText, DateTimeOffset nowUtc, out HostRadioTuneRequest? request, out string message)`：仅允许 COM1/COM2；要求遥测非空、观测时间有效且不超过 2 秒、电台可用且有活动频率；活动频率和目标频率都须精确转换为 118.000–136.975 MHz 内的 25 kHz 步进值；目标与当前活动频率相同拒绝。成功只生成 `HostRadioTuneRequest(Unit, ExpectedKhz, TargetKhz)`；本方法不改频率、不代表 Bridge 接受，也不替代 Bridge 的代次/新鲜度/读回校验。
- Host `RadioPanelWindow` 新增“手动调谐（经 Bridge 请求，非真实 COM 验收）”区域：操作员选择 COM1/COM2、输入目标 MHz 并点击“调谐活动频率”，经 `LiveAirportBridgeHost.TuneActiveFrequencyAsync` 发出 TUNE 请求，显示 Bridge 接受/拒绝（id、Generation、Reason）或超时/连接错误；请求进行中禁用按钮防重。`MainWindow` 传入 Bridge 监督器和选中会话的 `AircraftKey`（同时修正此前误传 `SessionId` 导致预选不匹配的问题）。说明文本同步更新；不发送语音、不接管音频、不注册全局快捷键。
- 新增 `tests/ChineseAiAtc.Host.Core.Tests/HostRadioTuneRequestBuilderTests.cs` 3 项：合法新鲜遥测构造请求；过期或不可用电台拒绝；非法目标/非 25 kHz 活动频率/同频拒绝。本地 Host.Core **336/336**（Core 未改动，最近全量 1588/1588）、WPF Host Release **0 警告 0 错误**。
- 提交 `1e104a9` 已推送（提交标题中的 `MOD-08` 为笔误，本改动属于 MOD-19 / V41 无线电面板）；GitHub Actions 运行 [51899198964](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51899198964) 的 Linux acceptance（job 160458423991）、Windows acceptance（job 160458424299）均 success。
- 清单状态：R03.02 与 MOD-19 保持 🔄（真实 COM、全局快捷键与实机组合验证仍待 PC-03/PC-06）；V41 已为 ☑️ 离线范围。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。
- 下一项：继续把 Host.Core 中未接界面的协调器接入桌面（候选：进近引导/排序 UI、ATIS 播放窗口、滑行引导/自动驾驶联动入口等）；每项只按离线范围验收，不把离线接线当成实机通过。

## 2026-12-26 · MOD-30 / R14.04 Host ATIS 离线播放入口与快照载入（离线范围）

- 新增 `HostAtisSnapshotJson.TryReadFile(string? filePath, out AtisSnapshot? snapshot, out string message)`：只解析操作员选择的 ATIS 快照 JSON，严格拒绝未知成员、注释与尾逗号，字段名大小写不敏感，文件上限 1 MiB；兼容 UTF-8 BOM，缺失/空/超限/非法 JSON/IO 错误返回中文原因。有效期、机场一致与版次由 `AtisInformationManager.Sample` 校验，不在此重复或放宽。
- 新增 WPF `AtisPlaybackWindow(GlobalAudioManager)`：载入快照后显示 `AtisInformationManager` 生成的版次（机场、序号、情报代码/代码字、状态、有效期、中英文文本与问题）；选择中文/English 后点击“手动播报”或“自动播报”，经 `HostAtisPlaybackWorkspace` 把请求放入共享音频队列并显示 Core 状态、适配器结果、真实播放标记与审计记录。默认 `NullHostAtisPlaybackAdapter` 不执行真实播放，窗口与结果均不声称已播放。
- `MainWindow` 增加“ATIS播报...”按钮（位于天气面板之后），复用创建的共享 `GlobalAudioManager`；窗口只读写本机快照文件与音频队列，不连接 MSFS、COM、网络或云服务。
- 新增 `tests/ChineseAiAtc.Host.Core.Tests/HostAtisSnapshotJsonTests.cs` 3 项：合法快照解析、未知成员/坏 JSON 拒绝、缺失/空/超 1 MiB 拒绝。本地 Host.Core **339/339**（Core 未改动，最近全量 **1588/1588**）、WPF Host Release **0 警告 0 错误**。
- 提交 `6fe3a09` 已推送；GitHub Actions 运行 [51900436707](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51900436707) 的 Linux acceptance（job 160462393572）、Windows acceptance（job 160462393935）均 success。
- 清单状态：R14.04 与 MOD-30 保持 🔄（离线 Core 编排、Host 快照载入/手动自动请求入口已实现；真实 TTS/音频播放、语音请求识别与实机验证待 PC-11）；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。
- 下一项：继续把 Host.Core 中尚未接界面的协调器接入桌面（进近引导/排序、跑道冲突、语音雷达引导、自动驾驶联动、滑行引导等），每项补测试、文档、提交与 CI；不得把离线接线计为实机/真实音频验证通过。

## 2026-12-26 · MOD-06/07/08/10 Host 自动化联动控制台（离线范围）

- 新增 `HostAutomationCoordinators` 与 `HostPilotTakeoverFactory.CreateDefaultSet`：一次创建并共享语音雷达引导、自动驾驶联动、进近排序、进近引导、跑道冲突、滑行引导协调器及统一接管协调器；`CreateDefault` 委托该集合，桌面接管按钮与控制台操作同一实例，不再各自维护平行状态。
- 新增 `HostAutomationConsoleWorkspace`（10 个操作）：联动开启/关闭/手动操纵报告（无需载荷）、联动评估、语音雷达引导、进近排序、进近引导、跑道冲突、滑行引导（严格 JSON 载荷，未知字段/注释/尾逗号/枚举名非法即失败，无业务载荷时直接报错）；进近引导支持“手动复飞”。所有载荷固定按 `OperatorConfirmed` 来源交给既有协调器，不冒充真实模拟器；业务拒绝以协调器结果如实显示，控制台不回填、不推断。
- 新增 `AutomationConsoleWindow` 与 `MainWindow` 的“自动化联动...”按钮：选择会话、动作、允许的手动入口，填写 JSON 载荷并显示协调器结果；窗口说明不连接 MSFS/COM、不执行真实自动驾驶/语音/游戏内渲染。JSON 字段说明来自各 `Host*Update` 模型，进近/排序中涉及的真实交通、跑道、位置数据仍须操作员提供，控制台不生成。
- 新增 `HostAutomationConsoleTests` 6 项：共享实例开启/关闭、手动操纵解除、统一接管阻断联动、坏 JSON 不调用协调器、无会话由协调器拒绝、手动复飞经既有阶段转换。本地 Host.Core **345/345**（Core 未改动，最近全量 **1588/1588**）、WPF Host Release **0 警告 0 错误**。
- 提交 `c013b57` 已推送；GitHub Actions 运行 [51902491603](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51902491603) 的 Linux、Windows 作业均 success。
- 清单状态：R04.06/R04.07/V06/R04.08/V07/R04.09/R05.06-R05.08/MOD-10 保持 🔄（离线协调器及 Host 入口已接入；真实交通/遥测/音频/自动驾驶、游戏内渲染与实机待验）；MOD-06/07/08/10 仍为 🔄。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。
- 盘点结论：Host.Core 的离线工作区、协调器与入口已由桌面窗口或“自动化联动...”控制台覆盖，无剩余非 PC 阻塞的离线代码入口；剩余 66 个 🔄、1 个 ⚠️（R03.04 待实测）、1 个 ☐（R16.13）均依赖真实 COM/MSFS/音频/账号/云端/Windows 安装环境或正式数据审核与发布证据。下一项：全部转入 [PC_VERIFICATION.md](PC_VERIFICATION.md) 的 20 项电脑验证（当前 0/20）与正式数据审核/发布，不再新增离线功能分叉。

## 2026-12-26 · MOD-40 离线云提供方适配层（离线范围）

- 新增 `CloudProviderAdapterModels`、`ICloudProviderAdapter`、`EvaluationCloudProviderAdapter` 与 `CloudProviderAdapterCatalog`：只从 `CloudServiceEvaluation` 公开评估清单构造提供方目录，按已声明的 `Service` 文本映射短信/邮件能力，不推断备份、账号会话或迁移能力；`AccountVerified` 需要评估标记与提供方 `VerificationStatus == "account-verified"` 同时成立。
- 选择评估检查非空能力、地域匹配、公开价格中的套餐名、账号资格与操作员 `QualificationVerified`；缺少或未核实信息一律给出明确问题并 fail-closed，不把未核实提供方视为可用。迁移计划仅在评估成功时生成 4 步**预览**（首步保留本地管制与记录、无需网络），不执行迁移、不调用云 API。
- 新增 Core `CloudProviderAdapterTests` 9 项；本地 Core **1597/1597**、Host.Core 未改动（最近 **345/345**）、WPF Host 未改动（最近 Release **0 警告 0 错误**；Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `722e4af` 已推送；GitHub Actions 运行 [51912897195](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51912897195) 的 Linux acceptance（job 160502039141）、Windows acceptance（job 160502038762）均 success。
- 清单状态：MOD-40 保持 🔄（真实云服务账号/API、短信发送与 Windows/MSFS 实机未验）；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。
- 电脑测试操作指引已写入 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md)：按 PC-19/15/16/20/17 → PC-01/02/03/04 的顺序操作，并逐项说明其余任务当前可测部分与未完成边界。

## 2026-12-26 · MOD-39 / R16.09 账户窗口登录界面重设计（离线参考）

- 重设计 `AccountWindow.xaml`：左侧品牌与状态区（本地离线基础管制可用、账号服务为离线参考模式），右侧“登录 / 注册 / 找回密码”三态切换与统一表单；会话状态、校验/退出入口固定在右上角。
- `AccountWindow.xaml.cs` 增加模式切换与按钮启用状态：登录页保留账号/密码与登录入口，注册页展示显示名/验证码/完成验证，找回页切换“新密码”；不改变 `AccountClient` 与 `OfflineAccountService` 行为。
- 窗口继续明确声明：本地离线参考账号服务，不发送短信或邮件，验证码仅在结果中显示，请勿输入真实账号密码；登录会话仍仅在当前窗口内存保留。
- 本地 `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1`：0 警告 0 错误；未改动 Core/Host.Core，最近全量 Core 1588/1588、Host.Core 345/345。
- 提交 `ddc10f8` 已推送；GitHub Actions 运行 [51910112927](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51910112927) 的 Linux acceptance（job 160493202772）、Windows acceptance（job 160493203078）均 success。
- 清单状态不变：MOD-39/R16.09 保持 ☑️（离线参考范围）；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。真实云端账号、短信/邮件、系统受保护会话持久化与 Windows 界面人工验证仍待 PC-16。

## 2026-12-26 · Bridge 可执行文件更名 ChineseAiAtcBridge（离线范围）

- Bridge 的 SimConnect 应用名改为 `Chinese AI ATC Pro Bridge`，原生输出与全部有效引用统一为 `ChineseAiAtcBridge.exe`：`sdk/bridge.cpp`、`sdk/radio_protocol.hpp`、`sdk/build.ps1`、`sdk/scan-airports.ps1`、`src/ChineseAiAtc.Core/Services/LiveAirportBridgeHost.cs`、`SystemDiagnosticsService.cs`、`src/ChineseAiAtc.Demo/BridgeMonitorCli.cs`、`SystemDiagnosticsCli.cs`、`src/ChineseAiAtc.Host/MainWindow.xaml.cs`、`src/ChineseAiAtc.Host/README.md`、`tools/package_bridge_monitor.ps1`、`tools/review_bridge_report.py`、`tools/ci/windows-acceptance.ps1`、`.circleci/config.yml`、`.circleci/scripts/ci-native-build.ps1` 及 README/PC 指南等。未改 Bridge/无线电通信协议与行为；旧名仅保留在历史文档和拒绝旧名的测试中。
- 新增 Core 测试 `LiveAirportBridgeHostTests.LegacyBridgeFileNameIsRejected`：旧文件名 `YunjiSimConnect.exe` 在构造 `LiveAirportBridgeHost` 时由文件名校验拒绝（`ArgumentException`）。本地 Core **1598/1598**、Host.Core **345/345**、WPF Host Release **0 警告 0 错误**、Demo Release **0 警告 0 错误**、Python `tests/test_review_bridge_report.py` **11/11**；Core 测试工程保留 1 个既有 CS1998 警告。
- 提交 `d7dc426` 已推送；GitHub Actions 运行 [51938653127](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51938653127) 的 Linux acceptance（job 160583918345）与 Windows acceptance（job 160583918617）均 success。
- 清单与统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20；完整产品验收 0/44。更名不改变任何电脑验证边界。

## 2026-12-26 · PC-19 通过、PC-15 首次未通过与 F1–F6 修复

- 电脑端首次运行 PC-19/PC-15（代码 `1123faa`，Windows 10 Pro 23H2 22631.6060，Host 自包含 .NET 8.0.34，MSFS 2024 1.9.37.0 运行但未连接；下载 ZIP 678 文件，sha256 `2352b57767f0ef4a88d744248f1ef7c94751c314248242b0f1fd52ac8f8f78d0`）。
- **PC-19 通过**：覆盖面板显示 270/270 机场、1350/1350 标准席位、1620 逻辑席位、1350 通信组、267 城市、267 ACC、1617 有效频率、2964 路线，0 错误/警告，映射 0/270；重复读取与关闭重开数值/像素一致；独立 PowerShell 重算数据文件 SHA-256 一致。证据 `C:\PC-evidence\PC-19-20261226\`。非阻断观察 3 条：主界面按钮裁切（F1 已修）、`tools/detect-environment.ps1` 无 BOM 在 PS 5.1 解析中文失败（已修）、用户级 .NET SDK 不在 apphost 默认路径（采用自包含发布）。电脑验证 **1/20**；证据与记录已写入 [PC_VERIFICATION.md](PC_VERIFICATION.md)。未改模块开发统计。
- **PC-15 首次未通过**：通过部分为功能页 7 页 13 入口打开无崩溃、无线电缺测显示、快捷键冲突拒绝与合法保存/两次重启读回（F7/F12/F11）、诊断 JSON/Markdown 脱敏导出。失败/问题 F1 默认 1206×893 主界面“已注册会话”操作按钮被 Bridge 交通区挤压裁切，最大化 1920×1040 仍只显示 23/32 且无滚动条；F2 功能页“账户与更新”摘要仍写账户窗口尚未接入；F3 功能页摘要列出的入口多于实际按钮（计划/机组/语音/记录页）；F4 快捷键冲突拒绝后分析仍显示旧键位未发现冲突且失败文本带 `(Parameter 'settings')`；F5 关闭会话作用域窗口后清空会话选择；F6 航班记录空态显示“1 个问题”。证据 `C:\PC-evidence\PC-15-20261226\`（截图 01–31、诊断 JSON/Markdown、host-data-after、environment-20261226）；测试后 Host 正常关闭，`%LOCALAPPDATA%\ChineseAiAtcPro` 归档后删除。PC-15 在 [PC_VERIFICATION.md](PC_VERIFICATION.md) 记为 ⚠️ 未通过，修复后必须重测。
- 修复提交 `5144e4a`：`MainWindow.xaml` 左栏改 `ScrollViewer`+`StackPanel`，新建会话→已注册会话（`SessionGrid Height=140`，WrapPanel 32 按钮）→Bridge 交通（`Height=180`），按钮可滚动访问；`MainDashboardService.Pages` 摘要对齐实际入口与实际可用性；`HostRadioPanelWorkspace.Save` 错误消息去掉 `nameof(settings)`；`RadioPanelWindow` 保存失败保留输入分析预览并在成功前不被定时刷新覆盖；`MainWindow.RefreshWorkspaceKeepingSelection` 在 5 处操作后保留会话选择；`FlightRecordWindow` 空态“条说明”；`tools/detect-environment.ps1` 加 UTF-8 BOM；新增 Host.Core 测试 `ShortcutConflictFailureMessageHasNoParameterSuffix`。
- 本地验证：Host.Core **346/346**、Core **1598/1598**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）。
- CI：GitHub Actions 运行 [51958916797](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51958916797)（Linux acceptance job 160647461325、Windows acceptance job 160647461818）均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **1/20**；完整产品验收 **0/44**。下一步：用户下载最新 ZIP 重跑 PC-15（F1–F6），其余按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md) 继续 PC-20/PC-16/PC-17/PC-18 等。

## 2026-12-26 · PC-15 复测通过（电脑验证 2/20）

- 电脑端用 main `820b8115ae5229ba2c1e43a1e2fa892da37e07c1`（修复 `5144e4a` 为其祖先，其后仅两个文档提交）的 ZIP（2,345,573 字节，sha256 `f9a1170c9ffd1c7bb0b8be0a4fd5ebaaab78b5a6b665dc4c4c34c6d877ac2222`，解压至 `C:\Chinese-AI-ATC-Pro-820b8115`）复测 PC-15；Windows 10 Pro 23H2 22631.6060 x64 网吧环境，.NET SDK 8.0.428，Host 自包含 .NET 8.0.34，MSFS 2024 1.9.37.0 未连接。
- 构建 `ChineseAiAtc.Host.csproj -c Release` 0 警告 0 错误；Host.Core 346/346；Core 1597 通过 + 1 个 Linux-only 跳过。
- 复测结果：F1 左栏滚动与 32/32 按钮、F2/F3 功能页摘要与 13 入口、F4 快捷键冲突即时提示且无 `(Parameter 'settings')`、F5 关闭 5 个窗口后会话选择保留均通过；F6 按新版指南口径通过——空 `flights` 目录显示“扫描 0 个文件，0 条说明。”，全新无目录显示“扫描 0 个文件，1 条说明。”（`SOURCE_DIRECTORY_MISSING`，诚实缺测说明）。诊断导出、哈希与脱敏检查符合预期。
- 证据：`C:\PC-evidence\PC-15-20261226-retest\`（截图 01–49、日志、诊断 JSON/Markdown、哈希清单、summary.md）；PC-19 未重跑；测试后 Host 正常关闭并归档删除 `%LOCALAPPDATA%\ChineseAiAtcPro`。详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **2/20**；完整产品验收 **0/44**。下一步按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md)：PC-16（离线账户/云备份）→ PC-20（真实 AI 端点）→ PC-17（Windows 安装/打包）与 PC-18，然后 Bridge+MSFS 的 PC-01→PC-04 等。

## 2026-12-27 · MOD-39 深蓝图塔台登录界面重做（离线）

- 按用户提供的 `B深蓝电台.png` 重做 `src/ChineseAiAtc.Host/AccountWindow.xaml(.cs)` 与 `src/ChineseAiAtc.Host/Assets/login-background.png`：无系统标题栏的深蓝黄昏塔台背景、居中 ATC 圆标与标题、左对齐用户名/密码表单、右上角最小化/关闭、白色未登录/已登录状态条；登录/注册/找回密码三态通过链接切换，保留密码占位、`记住用户名和密码（本机）` 勾选和`忘记密码？`入口，窗口按工作区收缩并可滚动。
- 账号核心逻辑未改：任意用户名 1–32 字符注册即登录、离线账号文件持久化（PBKDF2 盐/哈希，无明文密码）、用户名找回密码并撤销旧会话、Windows DPAPI 记住登录、手机/邮箱渠道兼容边界保留。未接入真实云账号、短信/邮件、网络或语音。
- 验证：WPF Host Release **0 警告 0 错误**；账户测试 **10/10**；Host.Core 未改动（最近 357/357）；背景图由本地 Pillow 离线生成，无外部服务依赖。
- 提交 `23e69dc`、`fe53811` 已推送；CI 运行 [52041371012](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52041371012) 结果：Linux acceptance、Windows acceptance 均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 **0/44**。真实 Windows 界面人工验收仍属 PC-16。
## 2026-12-27 · R01.04 当前机场自动识别与项目频率数据加载（离线范围）

- 新增 `HostCurrentAirportWorkspace`：只有 `data/msfs-airport-mapping.json`（或用户映射账本）中同时满足 `matchStatus == verified-match` 与 `facilityVerificationStatus == verified` 的项目机场才可作为识别对象；用 5 海里内、10 秒内有效的本机遥测位置匹配，多个候选相距不足 1 海里报歧义，非空中且高于机场标高 5000 英尺按高空飞越排除；缺遥测、过期、映射未审核、范围外或歧义时给出明确原因，不猜测机场、不加载其他机场数据。
- 识别成功后自动从 `frequency-plan.json` 加载该机场项目原创的 6 类席位、所属城市 ACC 扇区及与这些席位/扇区直接相关的交接路线，并显示在“当前机场...”窗口；**不自动选择当前活动席位、不改动 COM 频率**，加载内容仅供管制员核对。
- 新增 `HostAirportMappingLedgerStore.LoadActive`：优先读取 `%LOCALAPPDATA%\ChineseAiAtcPro\msfs-airport-mapping.json` 的用户映射账本，校验失败时明确提示并回退到内置 `data/msfs-airport-mapping.json`（当前基线 0/270 已核验，因此不会把未审核候选当成已识别机场）；窗口显示映射来源。审核后的 verified 账本需由 PC-01 映射流程生成后放入该用户文件（或后续随安装包发布）；在此之前真实运行会诚实显示“映射未审核”。
- `MainWindow` 仪表板新增 `DashboardAirportText` 与“当前机场...”按钮；连接时加载映射与频率计划，遥测无效/断线时重置显示。新增 `HostCurrentAirportWorkspaceTests` 7 项、`HostAirportMappingLedgerStoreTests` 3 项；本地 Host.Core **357/357**、WPF Host Release **0 警告 0 错误**。
- 提交 `7c97016` 已推送；GitHub Actions 运行 [52031294848](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52031294848) 的 Linux/Windows 作业结果：Linux acceptance、Windows acceptance 均 success。
- 清单状态不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 0/44。自动识别仍需已审核映射导入与 Windows/MSFS 实机验证（PC-01/PC-03/PC-04）。

## 2026-12-27 · R01.04 Bridge 机场清单行步长修复与 PowerShell BOM（PC-01 重测前置）

- 用户（m12784）要求“修好” PC-01 的 Bridge 清单解析阻塞。修复 `sdk/inventory.hpp`/`sdk/bridge.cpp`：不再用 `sizeof(SIMCONNECT_DATA_FACILITY_AIRPORT)`/结构体 `memcpy` 作为行宽；改为固定偏移解码（Ident[9]@0、Region[3]@9、Latitude@12、Longitude@20、Altitude@28），按 `m.dwArraySize` 与总字节数接受 **36/40/41 字节**行步长（41=36 数据+5 尾部），其他步长整包拒绝；`InventoryProgress` 保留原有 count/index/rows/重复包/零行/总数一致校验，暴露 `rowStride()` 供写入端使用；新增 `decodeAirportInventoryRow` 供离线单测。`sdk/inventory_test.cpp` 增加 41/40 步长、未知步长拒绝与字段偏移解码断言（35 字节短行拒绝）。
- 同批修复 5 个含中文的 PowerShell 5.1 脚本缺少 UTF-8 BOM：`installer/build-installer.ps1`、`sdk/scan-airports.ps1`、`sdk/scan-scenery-packages.ps1`、`tools/package_bridge_monitor.ps1`、`tools/update-check.ps1`；避免 Windows PowerShell 5.1 把 UTF-8 中文按 GBK 误读导致扫描脚本无法启动。
- 本地离线验证：`g++ -std=c++20 -O2 -Wall -Wextra -Werror -pedantic -I sdk sdk/inventory_test.cpp` 编译并通过全部断言（本轮无 MSVC，未本地编译 `sdk/bridge.cpp`；bridge 编译由 Windows CI 验证）。
- 提交 `27253a0`（清单修复）已推送；GitHub Actions 运行 [51988741570](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51988741570) 的 Linux acceptance job `160741796118`、Windows acceptance job `160741796506` 均 success。提交 `ad2d21b`（BOM）已推送；GitHub Actions 运行 [51989203673](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51989203673) 的 Linux acceptance job `160743259776`、Windows acceptance job `160743260059` 均 success。`sdk/README.md` 同步写明行步长与字段偏移；消息队列/协议不变。
- **PC-01 仍为 ☐ 未验证**：2026-12-27 首次电脑验证（Windows/MSFS 2024，main `3068880` 源码解压，Bridge 为 CI 51974766572 产物 sha256 `DFDE4AFA…`）在清点阶段失败，Bridge 返回 `expectedPackets=74, receivedPackets=0, reportedRows=0, validRows=0, invalidRows=0, rejectedPackets=74, reason=sdk_timeout`，脚本 `scan-airports.ps1:91` 报 `Incomplete inventory packets.`，未进入设施批次，也未生成正式扫描 JSONL/映射账本/覆盖报告；证据 `C:\PC-evidence\PC-01-20261227\`、`summary(5).md`。失败原因与本修复一致，须重新下载最新 main 构建 Bridge 后复测 PC-01（`-NoAutoBuild -BridgePath <新 Bridge>`；脚本 BOM 已修，无需再复制镜像改 BOM）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**（PC-19、PC-15、PC-02）；完整产品验收 **0/44**。下一步：Windows 端从最新 main 重新构建 Bridge → 复测 PC-01（再按指南继续 PC-03/PC-04/PC-20）。

## 2026-12-27 · MOD-39 R16.09 找回密码、离线账号持久化与记住登录（离线参考）

- 用户要求恢复找回密码，并开发“记住登录用户名和密码”。`OfflineAccountService` 新增可选 `accountStorePath`（Host 使用 `%LOCALAPPDATA%\ChineseAiAtcPro\offline-accounts.json`）：启动加载、注册/验证/找回后原子写回；仅保存账号标识、显示名、PBKDF2-SHA256 盐与哈希，**不保存明文密码**；损坏/IO 异常按空目录处理。
- 用户名找回密码：不要求手机号/邮箱/验证码；规范化用户名并校验新密码后重设密码、标记已核实、撤销该账号全部既有会话；未知用户名返回 `AccountNotFound`；手机/邮箱找回仍保留在 Core 边界。Host 账户窗口新增“找回密码”页签（用户名、新密码、确认新密码），明确离线参考服务不验证真实身份。
- 记住登录：`AccountWindow` 新增“记住用户名和密码（本机）”选项；登录/注册成功且勾选时由 `AccountRememberStore` 使用 Windows DPAPI（`CryptProtectData`/`CryptUnprotectData`，当前用户范围）加密密码写入 `%LOCALAPPDATA%\ChineseAiAtcPro\account-remember.json`，下次打开自动填入并勾选；取消勾选成功登录或找回密码成功后清除；非 Windows/DPAPI 失败不保存并提示。会话令牌仍仅当前窗口内存，不落盘。
- 测试：`AccountServiceTests` 新增 `UsernameRecoveryAndAccountStorePersistAcrossRestart`（注册→重启服务登录→找回→旧 token/旧密码失效→新密码成功→第三实例持久登录→非法输入拒绝→存储文件无明文密码）；账户测试 **10/10**；本地 Core **1600/1600**、WPF Host Release **0 警告 0 错误**；Host.Core 未改动（最近 347/347）。
- 提交 `1536a23` 已推送；GitHub Actions 运行 [51986957321](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51986957321) 的 Linux acceptance job `160736117679`、Windows acceptance job `160736118145` 的 Linux acceptance、Windows acceptance 均 success。
- 清单状态不变：MOD-39/R16.09 保持 ☑️（离线参考范围）；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 **0/44**。真实云端账号、真实找回身份校验、短信/邮件、DPAPI 在 Windows 实机上的记住登录与 PC-16 界面验证仍待完成。

## 2026-12-27 · MOD-39 R16.09 统一任意用户名注册登录（离线范围）

- 用户要求取消手机号登录、统一为任意用户名注册。`AccountChannel` 新增 `Username`（Host 账户窗口默认使用）：去掉首尾空白、1–32 个字符、拒绝控制字符，允许任意中文/字母/符号用户名；`OfflineAccountService` 对 Username 直接创建已核实账户并自动建立会话，重复注册返回 `AccountExists`，验证码相关请求返回 `AlreadyVerified`，不支持离线找回；内部账户索引改为大小写不敏感。旧 Phone/Email 渠道与验证流程保留在 Core 服务边界内，未删除。
- `AccountClient.RegisterAsync` 在注册成功时保存返回的会话（注册即自动登录）；`AccountWindow` 移除渠道选择、验证码和找回密码页签，只保留“登录 / 注册”两态与用户名、密码、显示名（注册），界面明确说明无需手机号/邮箱/验证码；旧的三态重设计被本改动取代。
- 新增 `AccountServiceTests.UsernameRegistrationIsDirectAndAcceptsArbitraryNames`；账户测试 9/9 通过；本地 Core **1599/1599**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 1 个 CS1998 警告）；Host.Core 未改动（最近 347/347）。
- 提交 `8a7587b718c9533b8686b45e9f750a55d8c97250` 已推送；GitHub Actions 运行 [51984695494](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51984695494) 的 Linux acceptance job `160728959370`、Windows acceptance job `160728959667` 均 success。
- 清单状态不变：MOD-39/R16.09 保持 ☑️（离线参考范围）；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 **0/44**。真实云端账号、真实短信/邮件、系统受保护会话持久化与 Windows PC-16 界面验证仍待完成。

## 2026-12-27 · PC-02 第三次复测通过（电脑验证 3/20）

- 电脑端用 main `3068880291035113665a95acb79d725075fa5d00` 源码（`main.zip` 2,351,478 字节 sha256 `3B882DF4CC70F83157D4E7D8B35056E629588BFA72E12FA368BFBF8F4B2C70D4`，解压至新目录）重新构建 Host Release（0 警告 0 错误）并 `dotnet publish -r win-x64 --self-contained true`（471 个文件；Host exe 151,552 字节 sha256 `A4960BE185EEF4763031CA843B192CD9B1FFE1D662D9AB233CF06C93BC26EA25`），Bridge 沿用 CI 运行 [51974766572](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51974766572) 产物（401,920 字节 sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`；`3068880` 未改动 Bridge）。环境：Windows 10 Pro 23H2 22631.6060 x64 网吧环境，.NET 8.0.428，MSFS 1.9.37.0 地面驻停 A321，本机初始席位“地面”。仅执行 PC-02，未重跑 PC-15/PC-19。
- **PC-02 通过**：呼号始终 `ASXGS`；首次连接、断开重连、重载飞行（`SimConnect_FlightLoad` 返回 `0x00000000`，`flightSequence` 1→2）、终止并重启 Bridge（新 PID，`flightSequence` 重置 1）四阶段 `sim:user` SessionId 全部新建：`108c93549e5e4b53b1c3967c1b83c770` →（断开移除）→ `aa4af3657582470eb520b3e3e8e620d2` → `81b218fb14664303a6969135f61e5bdb` → `d7b16652dce249868d7146274d0fea39`；各阶段历史存储均为 `Healthy`、错误码为空，未出现 `SEQUENCE_MISMATCH`；Bridge PID 11172→26124→25708，最终 `EventJournalCount=1`、`HistoryCount=0`、`CurrentFlightPhase=Parked`、`ActiveStation=Ground`。
- 证据：用户上传的 `summary(4).md`、5 张截图（`01-connected-new-host-new-session.png`、`02-disconnected.png`、`03-reconnected-new-session.png`、`04-reload-fs2-new-session.png`、`05-restart-bridge-fs1-new-session.png`）、`state-01-initial.txt` 至 `state-05-after-bridge-restart.txt`、`build-provenance.txt`、`main-commit.json`。呼号修复 `eaf5b12` 与新会话修复 `3068880` 均获实测确认。详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- 统计：开发统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**（PC-19、PC-15、PC-02）；完整产品验收 **0/44**。下一步按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md)：当前可开始 PC-01（用已有 Bridge 产物 `-BridgePath`/`-NoAutoBuild` 可跳过本机编译）、PC-03、PC-04、PC-20（真实端点/凭据，暂缓）；不建议重跑 PC-15/PC-19/PC-02。

## 2026-12-27 · PC-02 第二次未通过（SessionId 复用）与 Host 新会话修复（电脑验证 2/20）

- 电脑端用 main `820b8115` 的自包含 Host 与 CI 运行 [51974766572](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51974766572) 的 `windows-native-evidence` Bridge（`ChineseAiAtcBridge.exe` 401,920 字节，sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`）复测 PC-02（Windows 10 Pro 23H2 22631.6060 x64 网吧环境；.NET 8.0.428；MSFS 1.9.37.0 地面驻停 A321；本机初始席位“地面”；证据为用户上传的 `summary(3).md`、5 张截图、`state-*.txt` 与 `initial-connect-uia.txt`）。仅执行 PC-02 复测，未重跑 PC-15/PC-19。
- 呼号修复验证通过：首次连接 `callsign="ASXGS"`、`flightSequence=1`，Host 创建 `sim:user`（SessionId `40b51bd592bd4f2887b981c173a2e649`，阶段“停机”，EventJournalCount 1，持久化 Healthy）；断开后会话行移除。
- **PC-02 第二次未通过**：重连（新 Bridge PID 26940、`flightSequence=1`）后会话行恢复但复用同一 SessionId `40b51…`，持久化变为 **Degraded / SEQUENCE_MISMATCH**；重载飞行（`SimConnect_FlightLoad` 返回 0，同 PID、seq 41/gen 3、`flightSequence` 1→2）仅清理交通会话，`sim:user` 未清理也未重建；kill 后监督器拉起新 PID 22616（seq 10/gen 1、`flightSequence` 重置 1）后仍是同一 SessionId，仍 Degraded / SEQUENCE_MISMATCH，无新的“本机呼号会话”创建日志。核心“按 `flightSequence`/进程清理或重建”验收不成立，电脑验证仍 **2/20**，完整产品验收仍 **0/44**。详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- 修复提交 `3068880`：`src/ChineseAiAtc.Host.Core/HostFlightAutomationCoordinator.cs` 的 `ObserveUserTelemetry` 删除自动 `RecoverSession`（按呼号恢复持久化会话会复用旧 SessionId 并触发 `SEQUENCE_MISMATCH`），改为始终 `Admit` 新的 `sim:user` 会话；手动 `RecoverSession` 保留为操作员显式路径。`tests/ChineseAiAtc.Host.Core.Tests/HostFlightAutomationTests.cs` 更新/新增用例：断开重连后新 SessionId、`flightSequence` 变化与 Bridge 进程变化各建新会话。本地 Host.Core **347/347**、WPF Host Release **0 警告 0 错误**。
- CI：GitHub Actions 运行 [51977473454](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51977473454)（Linux acceptance job `160706039718`、Windows acceptance job `160706039510`）均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **2/20**；完整产品验收 **0/44**。下一步：从最新 main（含 `3068880`）重新构建/发布自包含 win-x64 Host，Bridge 沿用同一 401,920 字节产物，在 Windows 复测 PC-02（重连、重载飞行、重启 Bridge 均须出现新 SessionId 且历史 Healthy）。

## 2026-12-26 · PC-02 首次未通过与 Bridge 呼号读取修复（电脑验证 2/20）

- 电脑端用 main `820b8115` 的 Host 与 CI 运行 51958916797 的 Bridge 首次执行 PC-02（Windows 10 Pro 23H2 22631.6060 x64，MSFS 2024 1.9.37.0 已载入地面驻停，Host 以自包含方式运行）；Bridge 连接/遥测/断线正常，但 raw stdout 与 Host 的 `callsign` 全为 `null`，Host 因此从未创建 `sim:user`；独立 SimConnect 客户端同一飞行读回 `ATC ID=ASXGS`、`TailNumber=ASXGS`。`flightSequence` 在同一进程为 1→2→3，重连/重启进程归 1。证据 `C:\PC-evidence\PC-02-20261226\`。PC-02 记为首次未通过，电脑验证仍 **2/20**，完整产品验收仍 **0/44**。详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- 修复提交 `eaf5b12`：`sdk/bridge.cpp` 将 `ATC ID` STRING32 作为可选字段并入每秒用户遥测定义（`identityInDefinition`），`telemetry()` 在 TITLE 后读取 ATC ID 并写入 `userCallsign`；保留独立的 `userIdentityDefinition/userIdentityRequest` 请求作为补充，空值不覆盖已有呼号；`resetTracks()` 不再清空呼号，仅在机型标题变化或 `FlightLoaded` 时清空；`sdk/README.md` 与 `docs/API_REFERENCE.md` 同步说明。
- 验证：本地无 MSVC，未本地编译 C++；GitHub Actions 运行 [51974766572](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51974766572)（Linux acceptance job `160697502399`、Windows acceptance job `160697502089`）均 success（Linux 全量 Core 测试；Windows acceptance 构建与测试）。Windows 原生产物 `windows-native-evidence` 来自该运行，需下载后复测 PC-02；此前 51958916797 的旧 Bridge 仍含呼号缺陷。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **2/20**；完整产品验收 **0/44**。下一步：下载 51974766572 的 `windows-native-evidence`，用其中新 `ChineseAiAtcBridge.exe` 复测 PC-02（验证 `callsign=ASXGS`、`sim:user` 创建及清理），再按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md) 做 PC-01/PC-03/PC-04。

## 2026-12-27 · 主控制台与登录界面按 Muse 设计图重做（离线 UI）

- 用户提供 `主界面.png`、`登录.png`、`背景.webp` 并要求 UI 与图一致。`src/ChineseAiAtc.Host/MainWindow.xaml(.cs)` 重做为无边框深蓝控制台：左侧品牌/搜索/概览/五组功能入口/连接与网吧模式；右侧“管制台”状态卡（连接/当前机场/当前席位/电台/接管）、通话记录、蓝色 PTT、复诵 F9 / 转频 F10 与输入栏。原全部功能按钮（含 SessionGrid、TrafficGrid、Bridge 路径、功能页、账户、云备份、诊断等）保留在工具抽屉中，点击侧栏分组或搜索可打开，不删功能。
- `src/ChineseAiAtc.Host/AccountWindow.xaml(.cs)` 按 `登录.png` 更新：塔台背景、ATC 圆标、玻璃卡片、用户名/密码输入、绿色记住登录开关、忘记密码/立即注册入口与底部状态条；保留登录/注册/找回密码逻辑、密码占位与 DPAPI 记住登录。
- 资源：`src/ChineseAiAtc.Host/Assets/login-background.png` 使用用户提供塔台图；`src/ChineseAiAtc.Host/Assets/main-background.png` 由 `背景 (1).webp` 转 PNG 并加入 `ChineseAiAtc.Host.csproj` 的 `Resource`。窗口支持拖动、最小化、最大化/还原、关闭；侧栏支持分组切换与按钮文字搜索；空通话记录显示占位文案。
- 验证：WPF Host Release **0 警告 0 错误**；Core/Host.Core 未改动（最近 Core 1600/1600、Host.Core 357/357）；无自动化 UI 测试。提交 `2b22fbb` 已推送；GitHub Actions 运行 [52051974339](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52051974339) 的 Linux acceptance（job `160944920137`）与 Windows acceptance（job `160944920456`）均 success。。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 **0/44**。真实 Windows 界面人工验收与视觉/入口复核仍待 PC-15/PC-16；不能把离线构建通过当电脑验证通过。
## 2026-12-27 · ATC 真实化重做方案与阶段一（阶段一整体待执行；1A 基础兜底已落地，见下方最新交接）

- 用户指出既有 ATC/广播“不像真实航班”，要求重做；同时明确“不希望因为缺少任何数据导致无法正常飞行”。已确认的边界：项目原创频率/席位/程序；AI 只提候选、不绕过确定性校验；不伪造数值/位置/天气/许可；不破解、不修改第三方机模、不读取受保护内部数据。
- 保留的基础：机场目录、原创频率基础、账号、UI 框架、GlobalAudioManager 队列、记录/回放/诊断、检查单/性能框架、云备份、安全退出、安装脚本、Bridge 协议与测试设施。需要重做或大改：ATC 通话与话术、区调/扇区/沿途有序路线、机模+SimBrief+MSFS 导航计划兼容、Host 交接接线、广播/ATIS 内容与角色、可选自动推出；真实 COM/音频/TTS/STT/SimBrief 账号/云/安装/MSFS 交通仍单列电脑验证。
- 四源分离原则：①项目原创 ATC 数据（始终可用）；②MSFS 世界导航；③SimBrief OFP；④机模机载计划。以飞行员确认的当前计划为 ATC 依据；计划缺失/冲突/周期新旧/未知时不阻断，显示差异并让飞行员确认，必要时手动或雷达引导。优先用公开 MSFS/机模接口，读不到就降级；不绕过授权保护。
- 完整六个阶段：1 基础兜底与四源分离；2 ATC 话术与状态机；3 交接与 Host 接线；4 广播与 ATIS；5 可选自动推出；6 测试/文档/CI/电脑验证。
- **阶段一的执行内容（下一步，尚未开始）**：为 270 个机场建立默认席位/频率/通用区调兜底链，正常飞行不依赖 PC-01 扫描或 MSFS 映射；实现“当前飞行计划”来源展示、计划差异与飞行员确认流程，以及手动/雷达引导降级；所有缺数据路径（无 Bridge/COM/天气/SimBrief/AI/TTS/机模计划）都不中断、不伪造；补离线测试、文档并提交 main + CI。阶段一免不了改核心数据/流程，**开始前须按用户要求先给出执行顺序并等用户确认**。
- 现状：main `88b5184`，工作区干净；电脑验证 **3/20**（PC-19、PC-15、PC-02 通过）；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；完整产品验收 **0/44**。PC-01 仍为未通过（需用最新 Bridge 重新构建并复测）；PC-03/PC-04/PC-20 等待做。核心事实：现有 ATC 话术、区调路线和广播仅算骨架，用户已确认要重做，不能把“离线开发完成”当作真实航班体验通过。
- 协作约束：主开发只设一个（本助手）；Muse 只出图；GPT/外部 AI 最多审查，不直接改 main。用户要求“每次都擅自执行 等我命令啊”——每个阶段实施前先给执行顺序，得到确认再动代码。用户当前使用“创造模式”，新窗口做项目开发建议切回“标准模式”。
- 新窗口继续方式：优先右键本会话“分叉会话”（完整继承历史）；或新建标准模式会话，首句发送：`读取 docs/HANDOFF.md 最新交接，按阶段一继续；先贴执行顺序等我确认；不要重复 PC-15/PC-20。`

## 2026-12-27 · 阶段一1A 基础兜底数据与缺数据不阻断（离线 Core）

- 执行任务卡 #001：仅做阶段一 1A（基础兜底层），未做 1B（SimBrief/机模/MSFS 四源计划确认）、ATC 话术、广播、自动推出或 UI 改造；未改 WPF/Host 会话状态机、账户/安装/云/广播/检查单/性能、PC_VERIFICATION，也未做/声称 Windows/MSFS 电脑验证。
- 对应追踪项：**MOD-04/R17.04 为主**，关联 **MOD-03/R02.05** 与 **MOD-19/R03.07** 子范围；未新增清单外编号，未改任何追踪项状态（1A 不单独打勾）。
- 只读审计现状：正式频率计划已有 270 机场、267 城市/ACC、1620 逻辑席位（1350 通信组/标准席位）、1617 启用频率、2964 交接路线，校验 0 错误 0 警告。完整正式席位/频率/区调/交接链已由 `FrequencyPlanCatalog`、`FormalFrequencyRouteResolver`、`RadioHandoffSessionV2` 解析，未重造；真实缺口是缺计划/专属席位/频率/区调/交接边时没有独立于 PC-01 扫描和 MSFS 映射的项目原创通用角色/频率池、没有有序默认链、没有结构化“正式计划/基础兜底/降级”来源与问题代码，空计划/未知机场路径会阻断调用方。
- 改动文件：
  - 新增 `src/ChineseAiAtc.Core/Models/BasicFrequencyFallbackModels.cs`：`BasicFallbackResolutionStatus`（`FormalPlan`/`BasicFallback`/`Degraded`）、`BasicFallbackPoolRole`、`BasicFallbackPositionResult`、`BasicFallbackHandoffResult`、`BasicFallbackChainResult`（含 `UsedFallback`/`IsCompleteFormalChain`）。
  - 新增 `src/ChineseAiAtc.Core/Services/BasicFrequencyFallbackService.cs`：只读池 7 项 `project-authored-fictional` 角色（DEL 126.500、APRON 126.600、GND 126.700、TWR 126.800、DEP 126.900、APP 127.000、CTR 127.100 MHz，COM1/25 kHz，与正式计划 1617 个启用频率无交集）；`ResolvePosition(plan, airportRecordId, station)` 与 `ResolveOrderedChain(plan, airportRecordId, arrival=false)` 优先保留完整正式路径，仅在缺失席位/频率/区调/交接边处填充“基础兜底”或明确“降级”，返回稳定问题代码（如 `PLAN_MISSING`、`AIRPORT_NOT_FOUND`、`AIRPORT_POSITION_MISSING`、`AIRPORT_FREQUENCY_UNAVAILABLE`、`AIRPORT_CENTER_MISSING`、`HANDOFF_ROUTE_MISSING`、`HANDOFF_ENDPOINT_FALLBACK`、`UNSUPPORTED_STATION`），不抛异常、不阻断、不依赖网络/Bridge/COM/MSFS 映射/第三方机模。
  - 新增 `tests/ChineseAiAtc.Core.Tests/BasicFrequencyFallbackTests.cs` 5 项（缺失席位/频率来源标识、缺区调与交接边有序链、270 机场完整正式链不被覆盖、空计划/未知机场/不支持席位降级不崩、确定性且兜底频率不与正式频率重复）。
  - 更新 `docs/CHANGELOG.md`、`docs/API_REFERENCE.md`、`docs/TESTING.md`；未改 `data/frequency-plan.json`，未改 `docs/DEVELOPMENT_STATUS.md`（统计未变化）。
- 本地验证：Core **1605/1605**、Host.Core **357/357**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。Linux/proot 本地 vstest 需通过 LD_PRELOAD 识别 `dotnet`，未写入仓库；CI 正常通过。
- 提交：`a557ba4deeaff2b3283e9c6024b307033a710cd9`（`[windows-test] feat(core): add phase 1A basic frequency fallback`）已推送 main；GitHub Actions 运行 [52071916737](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52071916737) 的 Linux acceptance（job `161008491728`）与 Windows acceptance（job `161008491999`）均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 0/44。1A 仅为离线 Core 基础兜底，尚非完整阶段一；1B 四源飞行计划确认、Host 接线、ATC 真实化/广播/自动推出与真实 COM/MSFS 验证仍待后续确认与执行。

## 2026-12-27 · 阶段一1B 四源飞行计划确认与降级（离线 Core）

- 执行任务卡 1B：仅新增 Core 层四源飞行计划确认/降级服务及测试，不改 Host/WPF 界面或 Host 状态机，不改 ATC 引擎、账户/广播/安装/数据文件，不新增频率/席位/程序，不修改 44 模块/140 追踪项状态或统计、不改 PC_VERIFICATION；未做/未声称真实 SimBrief 网络、MSFS/COM、受保护机模读取或 Windows 实机验证。
- 新增模型 `src/ChineseAiAtc.Core/Models/FlightPlanConfirmationModels.cs`：`FlightPlanNavigationSourceKind`、`FlightPlanConfirmationStatus`（Degraded/NeedsConfirmation/Consistent/Confirmed）、`FlightPlanIssueSeverity`、`FlightPlanAtcSource`、标准化航点/快照/请求、来源快照、差异、已确认快照、ATC 绑定与结果。新增服务 `src/ChineseAiAtc.Core/Services/FlightPlanConfirmationService.cs`：公开纯函数 `Confirm(FlightPlanConfirmationRequest?)`、常量 `NavigationVerificationNote`、`DegradedGuidance`、`PendingGuidance`、`UnknownNavigationVersion`。
- 行为：SimBrief 直接复用 `SimBriefRoutePlanBuilder.Build`，不重写解析；机模 FMS/MSFS 世界导航只接调用方标准化快照，不读受保护文件/不连 SimConnect；缺源/空输入/null/缺起降机场或航路点时返回 Degraded 与人工/雷达引导说明，不抛异常不阻断；单源可形成初步结果、多源一致为 Consistent、差异逐项列出字段/双方来源与值/是否实质，只有显式选择可用来源（或单源经显式确认）才返回 ConfirmedPlan；`NavigationIdentityValidated=false`，AIRAC 不一致/未知只记 Warning，无坐标航点保持未知不补造；空机场项目编号返回 `AIRPORT_ID_MISSING`。
- ATC 绑定：调用方给出起降机场项目编号和路线 claims 时优先 `FormalFrequencyRouteResolver.Resolve`；正式数据缺席位/频率/区调/交接链、缺计划或不完整时使用 1A `BasicFrequencyFallbackService.ResolveOrderedChain` 并明确标注基础兜底/非真实频率与稳定问题代码，不冒充完整正式计划；项目 ATC 数据不生成航路点/坐标。仅离线 Core，不访问网络/Bridge/COM/MSFS。
- 新增 `tests/ChineseAiAtc.Core.Tests/FlightPlanConfirmationServiceTests.cs` 11 项，覆盖四源一致与确定性、实质差异、显式来源确认、单源初步与显式确认、全缺失/半缺失降级、AIRAC 非阻断、无坐标/异常航点、正式 ATC 链、缺席位 ATC 兜底与确定性/非真实频率、空机场编号、ATC 不造航路点。本地：Core **1616/1616**、Host.Core **357/357**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 提交 `f89d8e9c435d79866ac4c3a894657f75b3ff76af`；GitHub Actions 运行 [52097244828](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52097244828) Linux acceptance job `161089656600`、Windows acceptance job `161089656857` 均 success（全部步骤成功）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。1C Host/UI 接线、真实 .pln/.flt/FMS/机模数据解析、导航数据库身份验证与真实 COM/MSFS 验证仍待后续任务/电脑验证。

## 2026-12-27 · 阶段一1B 退回修复（离线 Core）

- 用户退回 1B 并要求只修两点，未改 UI/Host/数据/统计/PC 验证。
- 确认逻辑：`FlightPlanConfirmationService.cs` 中 `OperatorConfirmed` 确认唯一可用源现在要求 `request.SelectedSource is null`；显式选择不可用来源时保持 `NeedsConfirmation`、未确认、`ConfirmedPlan=null`、`SelectedSource=null`，保留 `SELECTED_SOURCE_UNAVAILABLE`，不再切换到其他可用来源。
- SimBrief 导航源：`EvaluateSimBrief` 缺项目机场编号时不再把 SimBrief ICAO 填入 `OriginAirportRecordId`/`DestinationAirportRecordId`；`SimBriefRoutePlanBuilder` 新增 `BuildNavigation(plan, navigationVersion)`（内部 `BuildCore(..., includeRoutePlan:false)`，默认 `Build` 行为和校验不变），仅提取航点、不构造 `RoutePlan`。SimBrief 快照仍可作为导航源，缺编号时 `BuildRoutePlanForAtc` 返回 null，AtcBinding 为 `Degraded` + `AIRPORT_ID_MISSING` + 无 `FormalRoute`/兜底席位。
- 新增 3 项测试：显式不可用来源 + `OperatorConfirmed` 组合保持未确认并保留问题码；缺项目机场编号（全缺/单缺）SimBrief 仍可用但 ATC 绑定降级；`BuildNavigation` 返回航点且 `Plan == null`。本地 Core **1619/1619**（服务 13/13、构建器 8/8）、Host.Core **357/357**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 代码提交 `ec7760ba313753816316dc623094377685fa6397`；GitHub Actions 运行 [52107494545](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52107494545) Linux acceptance job `161122569959`、Windows acceptance job `161122570238` 均 success（全部步骤成功）。文档 `[skip ci]` 提交后不改变统计：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。1C 与真实数据/COM/MSFS 验证仍未做。


## 2026-12-27 · 阶段一1C 飞行计划确认 Host 离线接线

- 执行任务卡 1C：把 1B 的“飞行计划确认”接到 Host 工作区与 WPF 界面（离线）。不改 ATC 引擎/AtcSessionManager/Host 会话状态机、无线电/COM 面板、广播、账户、安装、云备份、数据文件/airport-catalog/frequency-plan/mapping；不做 PC-01 映射；不改 44 模块/140 追踪项状态与统计，不改 PC_VERIFICATION，不声称 Windows/MSFS 电脑验证通过。
- 新增 `src/ChineseAiAtc.Host.Core/HostFlightPlanConfirmationWorkspace.cs`：输入（`HostFlightPlanConfirmationInput`：当前活动 SimBrief 计划由调用方传入、可选 FMS/MSFS 标准化快照、起降机场项目编号、频率计划、路线声明、会话/机模键）；包装 1B `FlightPlanConfirmationService.Confirm`，暴露 `Result`、`PreviewAtcBinding`、`ConfirmedAtcBinding`、`ConfirmedPlan`、`IsConfirmed`、`HasConfirmedAtcChain`、`HasSession`、`HasSimBriefPlan`、`HasAcceptedSimBriefPlan`、`SelectedSource`、`IsSelectedSourceAvailable`、`HasSelectedSourceUnavailable`、`CanConfirmSelectedSource`、`Notice`；提供 `Refresh`、`UpdateInput`、`SelectSource`、`ConfirmSelectedSource`、`LoadAirports`。换计划/换机场/刷新/会话变化清空已确认状态；选择和确认为两步；显式不可用来源保持未确认、不切换来源并保留 `SELECTED_SOURCE_UNAVAILABLE`；未确认时 `Result.AtcBinding` 为安全降级占位，不提供可当正式计划的 ATC 链路，原始诊断只在 `PreviewAtcBinding`；结果仅内存保存，关闭窗口不保留。
- 新增 `src/ChineseAiAtc.Host/FlightPlanConfirmationWindow.xaml(.cs)`：顶部显示当前会话/机模键、SimBrief 是否存在/已接受、频率计划缺失降级提示；起降机场从项目机场目录/频率计划显式选择“项目编号 + 名称”，允许不选并按降级显示，绝不按 ICAO 猜项目编号；三张来源卡（SimBrief、机模 FMS、MSFS 世界导航）显示状态、缺失字段、问题码、AIRAC 周期、来源披露，真实界面 FMS/MSFS 未提供显示“适配器未接入/未提供”，不伪造；差异列表显示字段、双方来源/值、是否实质；状态区显示待确认/多源一致但待确认/已确认/降级与“缺数据不阻断、需要人工或雷达引导”说明；按钮刷新、选择来源、确认所选来源，按可用性与选择状态启用；所选来源不可用时不回退并提示；确认前隐藏 ATC 链路，确认后显示已确认计划摘要与 ATC 链路并明确标注“正式计划”或“基础兜底（非完整正式计划、非真实频率）”或降级；刷新/选择/确认不写文件、不联网、不改 Host 会话状态，永不触发 COM/无线电/交接/ATC 动作。
- 接入 `MainWindow`：在“航线与计划”工具组新增“飞行计划确认...”入口，使用当前选中会话的 `aircraftKey`，通过 `HostSessionWorkspace.GetActiveFlightPlan(aircraftKey)?.Plan` 获取已接受计划传入窗口；频率计划沿用 `HostCoverageWorkspace.DefaultDataDirectory` 下的 `frequency-plan.json`，读不到/损坏传 null 并显示降级而不崩溃；机场目录沿用 `HostCoverageWorkspace` 默认数据目录；未选择会话也可打开并显示降级。
- 新增 `tests/ChineseAiAtc.Host.Core.Tests/HostFlightPlanConfirmationWorkspaceTests.cs` 7 项，覆盖：无会话/无计划 Degraded 不抛且未确认不暴露 ATC 链路；仅已接受 SimBrief 时待确认；未选项目机场编号时 `AIRPORT_ID_MISSING`/Degraded，选起降项目编号并确认后基础兜底并标非真实频率；SimBrief+FMS 实质差异、选 FMS 只确认 FMS、换机场/刷新/换输入回到未确认；显式选择不可用 FMS 保持未确认、不切换来源、保留 `SELECTED_SOURCE_UNAVAILABLE`；频率计划缺失时确认后 ATC 绑定 Degraded 不崩；`LoadAirports` 加载 270 条项目机场且编号非 ICAO。未做 UI 截图验证。
- 本地验证：定向 7/7；Host.Core 全量 **364/364**（由 357+7）；Core 全量 **1619/1619**；Python `tests/test_review_bridge_report.py` **11/11**；WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 代码提交 `da2c42175fd2fa54e7dfe8cfe5d0460cbdf344f3`（`[windows-test] 阶段一1C：新增离线飞行计划确认工作区与窗口`）；GitHub Actions 运行 [52109578723](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52109578723)：Windows acceptance 作业 `161129198088` 与 Linux acceptance 作业 `161129198383` 均 **success**（运行 conclusion `success`）。文档 `[skip ci]` 提交后不改变统计：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。
- 仍未解决/待后续：真实 `.pln/.flt/FMS` 与受保护机模数据解析、FMS/MSFS 世界导航适配器接入、导航数据库身份验证、真实 COM/MSFS 与 PC-15/PC-16 界面人工/视觉验收；本次 1C 仅为离线界面/工作区接线，不把离线构建或测试通过当作电脑验证通过。

## 2026-12-27 · 阶段一2A-2 区调多扇区结构与相邻关系

- 执行任务卡 2A-2：在 main（基线 `66d5a75`）上扩展区调多扇区结构与相邻/交接关系；未导入真实频率或真实空域几何，未改 ATC 引擎、Host 会话状态机、账户/安装/云/广播/COM/MSFS/网络，未改 UI 布局/行为（Host 仅 `RoutePreviewWindow.xaml`/`.xaml.cs` 静态版本文字 0.5.0→0.6.0），未改 44 模块/140 追踪项统计或 PC_VERIFICATION。
- `tools/generate_national_frequency_plan.py`：7 个区域枢纽城市各 4 个 ACC 扇区、其余 260 个城市/服务区各 2 个，共 548 个；主扇区 `ACC-{cityId}` 保留 2A-1 ID/名称/频率（兰州 `CN-CITY-0043` 主扇区仍 130.000 MHz），新增扇区 `-S2`/`-S3`/`-S4` 名称非空可区分；按既有城市邻接（枢纽—辐射 + 七枢纽环）生成同城两两相邻、相邻城市扇区完全二部图、对称/无自环/无重复的 `adjacentSectorIds`，`handoffTargetSectorIds` 覆盖全部相邻扇区，每个有向相邻对生成新的 handed route，旧 2964 条路线及 ID/语义全部保留。新增 ACC 频率使用固定种子确定性分配（COM1、25 kHz、130.000–136.975 MHz），同城与相邻扇区不重复、非相邻可复用；主扇区 267 频点全局唯一且保持 2A-1 不变；保留 121.500/122.800/123.450 与 1A 兜底 7 频点不分配。`planVersion=0.6.0`、`updatedAt=2026-12-27T12:00:00Z` 固定，两次生成字节一致，SHA-256 `fd1cc38a9b7fd27ee9ff12306456429c9fb8e6b3b0ed15d7fe0ce9379c7ecc45`；`.gitattributes` 固定 `data/frequency-plan.json` 为 LF。
- `data/frequency-plan.json`：548 ACC 扇区、267 城市、270 机场、1620 逻辑席位、1350 机场通信组、1898 个启用通信频率（1350 机场通信组 + 548 ACC；含 270 个 APRON 共频逻辑行则 2168 个启用逻辑频率行）、7418 条交接路线（2430 机场/终端 + 4988 ACC；原 2964 全部保留）；全国不同频道值 668，ACC 不同频道值 273。全部为项目原创虚构频率，不对应真实频率/空域/电台。
- Core：`FrequencyPlanValidator` 新增 schema v2 多扇区校验（主扇区存在/启用/频率有效、扇区 ID 归属/不重复、相邻对称/禁止自环/重复、同城互邻、handoff target 必须相邻且有对应有向 route、同城/相邻频点不重复、主扇区频点全局唯一）；`FormalFrequencyRouteResolver` 版本 0.6.0；`FlightPlanAccRouteResolver.Resolve(..., sectorClaims)` 支持可选逐段扇区声明，未声明时多扇区城市确定性采用主扇区并标注 `UsedDefaultPrimarySector`/“默认主扇区，未确定具体扇区”，显式声明校验存在/启用/频率有效/属于该航段城市，主扇区或声明不可用时 fail-closed 不自动换扇区；`InitialStationAssignmentService`、`BasicFrequencyFallbackService` 的 Center 角色同样只以主扇区作为城市级默认并明确标注，主扇区不可用时保留不阻断兜底/错误；相关覆盖与诊断测试同步 0.6.0/548/1898/7418。
- 测试：Core 全量 **1633/1633**、Host.Core **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图或 PC 验证。
- 代码提交 `b9ca2bba4ec2a81fa033746f8447db0af77175ed`（前序提交 `33d2d28` 在 Windows CI 因 `frequency-plan.json` 被 CRLF 检出导致哈希测试失败，本提交追加 `.gitattributes` 后修复）；GitHub Actions 运行 [52119014887](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52119014887)：Windows acceptance 作业 `161159296186` 与 Linux acceptance 作业 `161159296489` 均 **success**（运行 conclusion `success`）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。仍未解决/待后续：基于真实空域几何/航路点的具体扇区自动判定、真实频率以外的 MSFS/导航/COM 适配、实际航线逐段自动覆盖、UI/PC 实机验收；等待主控审查。

## 2026-12-27 · 阶段一2A-1 全国频率分角色重编（去顺序化）

- 执行任务卡 2A-1：重编全国原创频率；主控补充允许 `FormalFrequencyRouteResolver.cs` 仅同步 `FormalPlanVersion` 0.4.0→0.5.0 及版本注释/错误文案（解析逻辑不变）、Host `RoutePreviewWindow.xaml`/`.xaml.cs`/`README.md` 仅同步静态版本文字、当前生效文档版本同步，并把 1A 兜底 7 个频点显式列入生成器不分配清单。未改统计、PC_VERIFICATION、44/140 状态；未改范围外 Core/Host 逻辑；未接真实频率/COM/MSFS/网络；未做 2A-2 扇区结构与相邻关系。
- `tools/generate_national_frequency_plan.py`：固定种子 `20261227` + 角色/地区 SHA-256 派生洗牌；按项目 ID 排序后分角色频段分配（TWR 118.000–119.475、GND/APRON 119.500–120.975、DEL 121.000–122.475、DEP 122.500–123.975、APP 124.000–129.975、ACC 130.000–136.975 MHz）；ACC 必须使用 130.000 MHz，其余信道洗牌选取后与 130.000 组成集合整体洗牌，再与洗牌后的城市/服务区 ID 配对（当前 130.000 分给兰州 CN-CITY-0043，非排序首个）；显式保留 121.500/122.800/123.450 与 1A 兜底 126.500/126.600/126.700/126.800/126.900/127.000/127.100 MHz。`planVersion=0.5.0`、`updatedAt=2026-12-27T12:00:00Z` 固定，连续两次生成 `data/frequency-plan.json` 字节一致（SHA-256 `b78cf59235e761f924d136b8cc83013b2bf2229b49938e5abb11828d02c5a630`）；结构/计数保持 7 地区/267 城市/270 机场/1620 逻辑席位/1350 通信组/267 ACC/2964 路线。
- `data/frequency-plan.json`：重编 1617 个启用频率；角色唯一值 TWR 60、GND 60、APRON 60、DEL 59、DEP 58、APP 158、ACC 267，全国不同分配值 662；各模拟大区启用值唯一（DB 168、HB 221、HD 311、XB 144、XJ 168、XN 341、ZN 264）；10 个保留/兜底频点 0 使用。全部为项目原创虚构频率，不对应真实空域/电台。
- 测试：`NationalAirportFrequencyPlanTests` 新增 3 项（结构/计数保持、角色频段与保留频点未分配、ACC 按 ID 非递增）；同步版本 0.5.0 断言与重编后的路线/预览频点。Core **1622/1622**（+3）、Host.Core **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 代码提交 `56189558aca5c478abc7592680a03668edc59555`（`[windows-test] 阶段一2A-1：全国频率分角色重编（区域唯一、去顺序化）`）；GitHub Actions 运行 [52113250538](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52113250538)：Windows acceptance 作业 `161140885860` 与 Linux acceptance 作业 `161140886078` 均 **success**；文档 `[skip ci]` 提交后统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。
- 仍未解决/待后续：2A-2 扇区结构与相邻关系、实际航线责任区自动解析、真实频率以外的模拟器/导航/COM/MSFS 适配与 PC 验证仍待后续；本次只重编并确定性生成项目原创模拟频率，不导入真实频率。

<a id="atc-airspace-v1"></a>
## 2026-12-27 · 阶段二2-1 真实管制区划与航线链数据层（离线 Core）

- 执行任务卡 2-1：建立现实 ATC 管制单位/内部扇区/航线链数据模型与解析器，仅覆盖 `CN-APT-0017`（北京首都 ZBAA）→`CN-APT-0074`（上海虹桥 ZSSS）与 `CN-APT-0033`（广州白云 ZGGG）→`CN-APT-0035`（长沙黄花 ZGHA）两条样板航线；未改 ATC 引擎/话术、Host/UI/会话状态机、`data/frequency-plan.json` 或 2A-2 模型/生成器、账户/广播/安装/统计、44 模块/140 追踪项状态与统计、PC_VERIFICATION；未导入真实频率、未做 PC 验证。
- 新增 `data/real-atc-airspace.json`（schemaVersion 1、planVersion 0.1.0、origin `project-authored-fictional`）：22 个单位/管理单位（3 地区空管局 + 19 管制单位）、21 个内部移交段、21 个项目自有频点（25 kHz，来自 frequency-plan 未占用信道并避开保留频点）、2 条路线；北京航线 10 段，广州→长沙航线 11 段，广州区调/长沙区调各以两个内部段+不同频点实现多段移交，对外显示真实单位名。官方区调扇区编号/边界未核实不编造；数据内 `unverifiedItems` 记录官方扇区、真实 AIP 频率、席位合并细则、程序/高度/雷达引导、其余机场/航线未覆盖。
- 新增 `AtcAirspaceModels`、`RealAtcAirspaceJson`、`RealAtcAirspaceValidator`、`RealAtcRouteResolver`：校验重复 ID、真实名称/公开来源链接、非法父级、城市级 ACC 冒充（`CITY_ACC_IMPERSONATION`）、频率范围/25 kHz/唯一/保留/项目来源/与 2A-2 现有频率冲突（`FREQUENCY_CONFLICTS_WITH_2A2_PLAN`）、段/航线引用、空链/自环/重复、项目机场 ID；解析器输入起降项目机场 ID 返回有序链或 `Unavailable`+`ROUTE_NOT_VERIFIED`（不可用/待核实）+ 空计划/非法计划/ICAO 明确问题码，不编造、不抛异常、不依赖 PC-01/网络/Bridge/COM/MSFS/第三方机模，结果确定。2A-2 的城市级 ACC 保留不删并在文档/数据注释中明确为项目服务区网络，不是现实区调，不得作为本层现实管制链来源。
- 新增 `tests/ChineseAiAtc.Core.Tests/RealAtcAirspaceTests.cs` 9 项（两条航线顺序、区调多段移交、未知航线不编造、ICAO 拒绝、缺失/非法计划不崩溃、频率冲突检测、非法数据/重复 ID/空链拒绝、确定性）；测试项目复制新数据。本地验证：Core **1642/1642**、Host.Core **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图/PC 验证。
- 新增 `docs/ATC_AIRSPACE.md`（层级、数据格式、各公开来源链接、解析规则、与 2A-2 的关系、未核实项清单）；同步 `docs/API_REFERENCE.md`、`docs/TESTING.md`、`docs/CHANGELOG.md`、`docs/DEVELOPMENT_STATUS.md`。代码提交 `7cb71ae9209f79b370832f3fbe31e4c57d68fc04`（`[windows-test] 阶段二2-1：新增真实管制区划与航线链数据层`）；GitHub Actions 运行 [52127075405](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52127075405)：Linux acceptance 作业 `161184993737` 与 Windows acceptance 作业 `161184994097` 均 **success**（运行 conclusion `success`）。文档 `[skip ci]` 提交不改变统计。
- 未解决/遗留风险：公开来源链接和席位合并/开放时间细则仍需持续人工复核；官方区调扇区编号/边界、真实 AIP 频率、进离场程序/高度/雷达引导不提供；其余机场/航线未覆盖时明确返回不可用；本层仅为离线数据/解析，未接 ATC 话术/Host 会话/UI/COM/MSFS/网络，也未做任何 PC 验证。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。收到主控审查结论前不继续做 2-2。

<a id="atc-phraseology-v1"></a>
## 2026-12-27 · 阶段二2-2 现实 ATC 话术模板层（离线 Core）

- 执行任务卡 2-2：新增 Core 离线确定性中文 ATC 话术模型/服务、与 2-1 现实管制单位链的交接联动与测试；保留旧 `AtcResponseEngine.Generate` 与旧 `AtcResponse` 字段兼容。未改 Host/UI/`AtcSession`/会话状态机、账户/广播/安装/统计或 PC_VERIFICATION；未改 `data/frequency-plan.json`、`data/real-atc-airspace.json` 或 2A-2 数据/模型/生成器；未导入真实频率，未做 2-3，未做/未声称 PC 验证。
- 新增 `src/ChineseAiAtc.Core/Models/AtcPhraseologyModels.cs`：`AtcPhraseologyTemplateRequest`（现有 `AtcRequest`、可选 `ClearanceContext`、`RouteResolution`、`CurrentSegmentIndex`、`ReadbackCase`、显式 `Scenario`）、`AtcPhraseologyResult`（有序 `Lines`/`Text`、`ExpectedReadbacks`、`Issues`、当前/下一管制单位与频率、`RequiresOperationalValidation`、`SafetyNote`、`ReportedValues` 与 `AuthorizedValues`）、结构化安全说明及 `AtcPhraseologyIssueCodes`。只有 `ClearanceValidationStatus.ValidatedForControllerReview` 可作为授权；`Reported*` 仅复述/提示，`UsesReportedValuesAsAuthorization` 恒为 false。
- 新增 `src/ChineseAiAtc.Core/Services/AtcPhraseologyTemplateService.cs`：`Generate(AtcPhraseologyTemplateRequest?)` 纯离线确定性生成，覆盖放行申请/许可（目的地、航路或离场程序、初始高度、应答机）、推出/滑行申请与指令（滑行路线/等待点/跑道）、进跑道等待/起飞、离场爬升/航向/频率移交、区调上升/下降/直飞/航向/速度/频率移交、进近引导/着陆、复飞/取消许可、复诵错误纠正（复用 `ReadbackCorrectionBuilder`）及信息类场景。缺字段/空上下文/未验证或拒绝上下文/未知航线/无下一段返回“数据不完整/待核实/保持/待人工接管”并带稳定问题码，不猜测数值、不编造下一单位、不抛异常；对外 Lines/Text 不含“城市级 ACC/项目模拟/模拟频率/这不是许可”，来源与安全说明只放 `SafetyNote`/结构化字段。
- 2-1 联动：不硬编码单位名或频率；调用方以从 `data/frequency-plan.json` 加载的 `FrequencyPlan` 调用 `RealAtcRouteResolver.Resolve`，把 `RealAtcRouteResolution` 与 `CurrentSegmentIndex` 传入。`Available` 且 `Issues` 为空时使用当前段/下一段真实显示名与频率；下一段存在时追加“联系{单位}，频率{频率}”移交行与 `NextController`/`NextFrequency` 复诵项；解析不可用、`Issues` 非空、无下一段或索引/交接链异常时不生成联系下一单位话术，降级为待人工接管。两条样板航线（北京首都→上海虹桥 10 段、广州白云→长沙黄花 11 段含区调多段内部移交）可由数据驱动生成黄金话术。
- `AtcResponseEngine.GeneratePhraseology(AtcPhraseologyTemplateRequest?)` 提供新入口；旧 `Generate` 行为与旧意图测试全部通过。新增 `docs/ATC_PHRASEOLOGY.md`（模板范围、缺数据降级规则、2-1 联动、限制），同步 `docs/API_REFERENCE.md`、`docs/TESTING.md`、`docs/CHANGELOG.md`、`docs/DEVELOPMENT_STATUS.md`。
- 新增 `tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs` **14 项**：两条黄金链路、区调多段移交、数据驱动单位名/频率、各类模板、缺字段/空上下文/未授权/未知航线/无下一段不伪造、复诵纠错、禁播文本、确定性；定向 **14/14**；Core 全量 **1656/1656**、Host.Core **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图或 PC 验证。
- 代码提交 `021add21e1fac4a760a6002d0bc41b09176261c0`（`[windows-test] 阶段二2-2：新增现实 ATC 话术模板层`）；GitHub Actions 运行 [52134079584](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52134079584)：Windows acceptance 作业 `161207503655`、Linux acceptance 作业 `161207503826` 均 **success**（运行 conclusion `success`）。
- 未解决/遗留风险：模板仅覆盖本项目定义的离线场景，不是完整民航/ICAO 话术库；程序/高度/雷达引导细节、真实许可判定、导航数据库校验、真实天气与 AI 候选仍不在本层；2-1 仅覆盖两条样板航线，其余航线仍明确不可用/待人工接管；未接 Host/UI/COM/MSFS/TTS/STT/网络，未做 PC 验证。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。完成即停，等待主控审查，不开始 2-3。

<a id="atc-phraseology-handoff-fix"></a>
## 2026-12-27 · 阶段二2-2 主控审查修复（离线 Core）

- 按主控审查意见修复 2-2：话术指令与移交解耦。`AtcPhraseologyModels.cs` 新增独立 `AtcPhraseologyScenario.Handoff`、`AtcPhraseologyHandoffCondition`（`Immediate`/`AfterTakeoff`/`AfterLanding`/`AfterEstablished`/`AfterGoAround`），`AtcPhraseologyTemplateRequest.HandoffCondition` 与 `AtcPhraseologyResult.IsNaturalRouteEndpoint`/`HandoffCondition` 为可选/结构化字段；旧 `AtcResponseEngine.Generate` 兼容不变。
- `AtcPhraseologyTemplateService.cs`：移除所有指令分支无条件追加移交，所有指令场景只输出自身话术（进跑道等待、穿越跑道、取消许可、推出缺滑行数据、普通区调指令、落地许可、复飞报告、离场等均不自动“联系下一单位”）；`Handoff` 场景单独生成移交，按 `ClearanceContext.Scenario`（起飞/落地/进近/复飞强制对应条件前缀，不允许立即联系绕过）或显式 `HandoffCondition`、当前/下一单位类型推断时机。最后一段未声明移交识别为自然终点，指令与移交场景均提示“最后管制段，无后续移交”，不报 `NEXT_SEGMENT_UNAVAILABLE`、不要求人工接管；声明移交但缺下一段/交接链不一致/解析不可用/索引异常才降级并报 `HANDOFF_CHAIN_MISMATCH`/`NEXT_SEGMENT_UNAVAILABLE`/路由问题。
- 更新 `tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs` 至 **17 项**：黄金链路逐段分别校验指令（无自动移交）与显式 `Handoff`（条件移交）；新增自然终点、声明移交但缺下一段、非移交指令（进跑道等待/穿越跑道/推出缺滑行/区调/落地/复飞/取消许可）、起飞后/落地后/建立后/复飞后条件移交及起飞上下文不能立即联系的回归覆盖。
- 本地验证：定向 **17/17**；Core 全量 **1659/1659**、Host.Core **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图或 PC 验证。
- 代码提交 `d103a7ea5271384671a0fab12f4410120aacb492`（`[windows-test] 阶段二2-2：解耦话术移交并修复自然终点`）；GitHub Actions 运行 [52137908090](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52137908090)：Linux acceptance 作业 `161219768977`、Windows acceptance 作业 `161219769245` 均 **success**（运行 conclusion `success`）。
- 同步 `docs/ATC_PHRASEOLOGY.md`、`docs/API_REFERENCE.md`、`docs/TESTING.md`、`docs/CHANGELOG.md`、`docs/DEVELOPMENT_STATUS.md`；未改 `data/frequency-plan.json`、`data/real-atc-airspace.json` 或 2A-2 模型/生成器、Host/UI/`AtcSession`/状态机/账户/广播/安装/统计与 PC_VERIFICATION；未做 2-3、未接 COM/MSFS/语音/网络/PC 验证。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。修复完成后等待主控复审。

<a id="review-round-1"></a>
## 2026-12-28 · 2-2 复审修复第 1 轮（当时未验收，最终结果见最新交接）

- 用户已撤销旧执行窗口的只读/逐项确认限制，授权 main 单分支自行修复、提交、核对 CI。先关闭 2-2 与第一批核心安全缺陷，再顺序处理第 2–5 批。2-3 保持暂停。无真实频率、无新增需求编号、无实机状态变更。
- 基线 `c9c3c4267adc7ff5578c561e3ecbd736171e0b09`；代码 [e12c7ce](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e12c7ce59d35ade345a475c917dc2c8954e938d3)，文件 `src/ChineseAiAtc.Core/Services/AtcPhraseologyTemplateService.cs`、`tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs`。
- 已提交：拒绝场景不匹配/非空失败项的上下文（P0-01 部分）；已提供但失效的路线前置阻断、明确索引、推出不附带滑行、正确的黄金路线目的地及当前发送单位、固定安全降级称呼、项目频率来源标记与网格检查、取消许可不要求空中保持位置、空区调指令拒绝、高度方向与目标校验、未实际授权时不返回 AuthorizedValues。
- 新增 6 项回归测试（共 23 项话术模板测试）；本环境无 .NET SDK、无法直接 clone，未运行本地定向/全量测试。GitHub Actions [52165736244](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52165736244) 已触发，记录时 Linux/Windows 尚在运行，不能报通过。不得以旧提交 CI 替代本轮验收。
- 未解决：P0-01 完整授权来源、会话/提案/字段/时效绑定（安全审核仅允许交管制员复核，不等于已签发许可）；P0-02 独立 Handoff 仍需消费已核验且未撤销的交接授权，校验复诵/飞行阶段/接管/确切链路；P1-09 来源标签不等于可信解析结果，仍须绑定经过正式频率计划核验的解析结果；其余 2-2 P2 逐项核验仍待完成。旧模块 B1-P1-02/03/04/05/06/08/10 与对应 P2 未修，第 2–5 批未开始。不能关闭 2-2 或启动 2-3。
- R01.04 从 ☑️ 改回 🔄：基线及代码提交中的 `AtcSession.cs:100–109` 呼号变化仅清理活动计划，未撤销旧待复诵、播报、交接授权；`642–686` 待复诵设置未与当前身份绑定。这是离线缺陷，不是 PC 验证结果变更。当前 44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️71/🔄67/⚠️1/☐1；电脑验证 3/20（保持原记录），完整产品验收 0/44。

<a id="review-2-2-round-2"></a>
## 2026-12-28 · 2-2 复审修复第 2 轮（Core 安全边界，待最新 CI）

- 基线 `b06c5850626527ead90d22cb9e59dfc5d21d20ef`；只用 main。第 1 轮 `e12c7ce` 的 [CI #76](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52165736244) Linux/Windows 最终均通过；Linux Core 1665、Host.Core 364、Python 11 全部通过。
- [17d9ebe](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17d9ebe94e283f20427a4c6a7f0c144fa34df3a5)：`RealAtcRouteResolver.cs`、`AtcPhraseologyTemplateService.cs`、`RadioHandoffSessionV2.cs`、Core csproj、`AtcPhraseologyTemplateTests.cs`、`RadioWriteCoordinatorV2Tests.cs`、Windows CI 脚本。P1-09 原始解析对象绑定已实现：正式频率计划完整校验、只读段、身份级验证证据，with 副本/构造对象/不带频率计划的解析不得用于公开播报；V2 进一步校验频率计划版本、航线/段索引、源目标段 ID/席位/频率/间隔。P0-02：公开独立 Handoff 无权发出移交；V2 当前 pending 的授权在共享锁内核验身份、阶段、复诵/播报、转频授权、control epoch，忽略调用方的时机/许可声明；控制撤销或不同路线不能生成移交。自然终点保留信息提示。新增 4 项测试。 [CI #77](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52167477217) Linux/Windows 均 success；Linux Core 1669/1669、Host.Core 364/364、Python 11/11；Windows 定向组通过，WPF 构建 0 警告 0 错误。
- [5f7d2ba](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5f7d2ba806b71da2e41b8a184a095db725602393)：`AtcPhraseologyModels.cs`、`AtcPhraseologyTemplateService.cs`、`AtcSession.cs`、`OperationalClearanceGate.cs`、`AtcSessionClearanceReviewTests.cs`、`AtcPhraseologyTemplateTests.cs`。P0-01：`GenerateApprovedPhraseologyAsync` 仅在既有运行审核（推出/滑行/起飞/着陆）通过后由构造注入的可信 `IAtcPhraseologyClearanceAuthority` 消费独立审批，严格绑定会话、提案、机场、当前席位/阶段、跑道/地面路线 ID、完整话术字段、证据 ID/时效、计划版本、事件代次与身份变更；无权威审批、拒绝、过期、复用、上下文变化均降级。推出版授权不携带滑行许可；测试内部格式预览不再标记为已授权。新增 4 项测试。[CI #78](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52168139031) Linux 已通过 Core 1673/1673、Host.Core 364/364、Python 11/11；Windows 后续核验通过。
- [4a8e050](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/4a8e050fe17236d92f71f59ff78940dd871341d7)：`AtcSession.cs`、`AtcSessionClearanceReviewTests.cs`。同一审批编号不可换提案重复消费；拒绝没有解析对象的段索引；按已核实链的席位首/末出现位置定位起降席位，不硬编码下标。新增 1 项测试。[CI #79](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52168404166) Linux 原始日志确认 checkout 4a8e050，Core 1674/1674、Host.Core 364/364、Python 11/11 全部通过，Windows 尚未结束。
- 验收边界：新增 9 项测试，全部话术格式夹具和正式入口的授权回归分开。实际 Host 必须串行化会话操作并提供可信管制审批来源，当前未接入该生产来源；运行安全门未覆盖的场景仍只可安全降级，不能声称完整许可签发可用。V2 移交授权属于离线状态机，真实 Host 接管、COM/TTS/MSFS 链尚未验收；原始频率目录的信任仍由可信调用方负责，不声称来源签名。无本地 .NET SDK，未执行本地定向或全量测试；按实际 CI 核验。2-2 暂不能关闭，2-3 暂停。旧模块 B1-P1-02/03/04/05/06/08/10 和相应 P2、第 2–5 批尚未执行。
- 额外发现（第 5 批文档真实性待处理）：`docs/TESTING.md` 原始 blob `e4d23f1d87a00032b9ba0d10e97535a2047b24be`，字节数 222036 与仓库一致，文件第 1 行已含 `Warning: truncated output`，第 1060 行含 `11136 tokens truncated`，这是已存储的文本截断而非本轮读取显示限制。保留原文件作为证据，待第 5 批从 Git 历史恢复缺失记录并逐条核实，不猜补历史测试。
- 状态：R01.04 维持 🔄；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️71/🔄67/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。没有新增需求编号、真实频率、第三方代码、PC 结果或分支。


<a id="latest-ci-79"></a>
## 2026-12-28 · CI #79 完成记录

上一轮代码提交 `4a8e050` 的 GitHub Actions [#79](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52168404166) 已完成，Linux 与 Windows 两个作业均为 success。

- Linux：Core 1674/1674、Host.Core 364/364、Python 11/11。
- Windows：WPF Host 构建 0 警告、0 错误，Core 定向回归通过，官方 MSFS 2024 SDK Bridge 编译/链接成功，并生成自包含 Bridge Monitor 包。
- 证据明确写出 `LIVE_MSFS_VALIDATION=NOT_RUN`。这次结果证明 CI、官方 SDK 编译和离线打包链路通过，不等于真实 MSFS 2024 会话验证。
- 2-2 仍未关闭，2-3 继续暂停。生产审批源、真实 Host 接入、COM/语音链和 MSFS 实机验证仍未完成。

<a id="r0104-identity-invalidation"></a>
## 2026-12-28 · R01.04 身份变化撤销旧状态

本轮继续 2-2 安全复审中的 R01.04 缺口修复。`AtcSession.UpdateAircraft` 发现呼号变化后，立即清除旧飞行计划、待复诵指令、活动复诵播报、待交接和转频授权。旧播报会写入取消事件，旧待复诵会写入 `ReadbackInstructionCancelled`，旧交接会写入 `CancelledByIdentityChange`。相同呼号更新不会清理状态。

- 代码范围：`AtcSession.cs`、`AtcEnums.cs`、`AtcSessionEvent.cs`。
- 测试范围：`AtcSessionIdentityInvalidationTests` 3 项。
- Windows acceptance 已加入该测试类，Linux acceptance 继续跑全量 Core。
- 验收边界：这是离线 Core 会话安全修复，不包含 Bridge 自动身份发现、Host 生命周期接线或真实 MSFS 2024 验证。
- 本轮未关闭 R01.04、2-2 或启动 2-3。

<a id="r0104-identity-invalidation-ci81"></a>
## 2026-12-28 · R01.04 身份清理 CI #81 完成

提交 `5c993b5` 修正同一呼号的规范化比较。呼号大小写或首尾空白变化不会清理状态，真实身份变化仍会撤销旧计划、复诵、播报、交接和转频授权。GitHub Actions [CI #81](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52172928408) 的 Linux/Windows 双作业均 success。Linux Core 1677/1677、Host.Core 364/364、Python 11/11；Windows 定向回归、WPF 构建、官方 SDK Bridge 编译/链接及 Bridge Monitor 打包均通过。

这仍是离线 Core 安全修复。Bridge 自动身份发现、Host 生命周期完整接线、COM/TTS 链和真实 MSFS 2024 验证没有完成，因此 R01.04、2-2 和 2-3 的总体状态不变。

<a id="review-2-2-handoff-immediate-ci82"></a>
## 2026-12-28 · 2-2 · V2 实际移交话术时机复审

- 基线 `416acd0`，代码提交 [`dd5c624`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/dd5c6248d7349d3c63020ca24b47fbf982774d53)。`RadioHandoffSessionV2.GenerateHandoffPhraseology` 在当前 pending 上下文、精确路线、阶段、控制代次和转频授权均通过时，固定使用 `Immediate` 时机。已进入爬升阶段的塔台交离场不会再由模板路由种类推断为“起飞后联系”，调用方仍不能覆盖时机。
- 新增 `RadioWriteCoordinatorV2Tests.PhraseologyHandoff_TowerToDepartureAfterClimbIsImmediate`，使用仓库已核验项目频率解析链验证塔台→离场，确认即时联系、没有设备写入。原有定向筛选已覆盖此测试类。
- [CI #82](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52174638270) Linux acceptance（job 161337606517）与 Windows acceptance（job 161337606220）均 success。Linux Core 1678/1678、Host.Core 364/364；Windows Host.Core 364/364、Core 定向全部通过、WPF 构建 0 警告 0 错误、官方 SDK Bridge 编译/链接及 Bridge Monitor 打包成功。`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 文档完整性：将上一版误写入的截断 `HANDOFF.md` 恢复为 `83bd9d4` 中的完整历史加此前身份修复及 CI #81 条目，保留全部历史，不猜补记录。`TESTING.md` 的旧截断仍按前述第 5 批待核实。
- 2-2 仍未关闭，2-3 保持暂停；未接生产审批源、真实 Host/COM/TTS/MSFS 链，未改变模块或电脑验证统计。

<a id="review-2-2-identity-audit-ci84"></a>
## 2026-12-28 · 2-2 · 待复诵身份绑定与许可话术授权审计

- 基线 `73ea5a0`，代码提交 [`bbe49a9`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/bbe49a999befe3b6e79f5e6a0cf1fc74eeb190ec)。补齐第 1 轮记录的 R01.04 待复诵身份缺口。真实入口 `AtcSession.SetPendingReadbackInstruction` 先验证指令形状和已知当前规范化呼号，再允许取消旧播放和替换状态；`RadioHandoffSessionV2.RequireReadback` 在共享锁内先调用同一验证，拒绝外部指令不撤销合法交接。Host 复诵预览同样走现有会话入口。
- 新增 Core 4 项、Host.Core 1 项，旧测试夹具补明确飞机身份。[CI #83](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52176398294) Linux 161343333021、Windows 161343333552 均 success；Linux Core 1682/1682、Host.Core 365/365、Python 11/11；Windows 定向回归、官方 SDK Bridge 编译链接及包生成通过，`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 代码提交 [`0e512ee`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/0e512ee30bd468253221aa8356f2aef7fabe359f)：在 `AtcSession.GenerateApprovedPhraseologyAsync` 的可信审批消费和精确话术生成成功之后写入 `OperationalClearancePhraseologyAuthorized`，带审批 ID/场景/批准和过期时间/计划版本、提案、审核证据及原文。更新 JSONL schema v4，继续读取 v1–v3；非法审批 ID、结构错误或不一致审计记录拒绝；WPF 日志标签明确为已授权（生成）。记录并不表示播报、复诵、COM/MSFS 动作或允许从历史恢复审批。[CI #84](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52177079977) Linux job 161345549757、Windows job 161345550171 均 success，Linux Core 1685/1685、Host.Core 365/365、Python 11/11，Windows WPF 0 警告 0 错误、Host.Core 365/365、定向回归通过、官方 SDK Bridge 编译链接及打包成功（LIVE_MSFS_VALIDATION=NOT_RUN）。
- P0-01 的真实可信审批来源和受信运行证据供给仍缺；当前 Host 许可审查工作区为文件预览，不能提升为真实权威。P0-02/P1-09 前轮离线绑定保留；生产 Host、COM、TTS、MSFS 未验。R01.04、2-2 仍保持 🔄；2-3 暂停，不跳至后续批次。旧模块 B1-P1-02/03/04/05/06/08/10 及对应 P2 仍待核对；`TESTING.md` 历史截断保留待第 5 批恢复。统计不变。

<a id="host-clearance-runtime-ci85"></a>
## 2026-12-28 · 2-2 · Host 实际注册会话许可生成链

- 基线 `53328e8`，代码 [`9702a73`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9702a73cfa6375e0fcfcc45bde7eab2bd0e85fa0)。明确调用链 `MainWindow.SubmitMessageAsync` → 实际路由结果 → `HostSessionWorkspace.GenerateCurrentClearancePhraseologyAsync` → `HostOperationalClearanceRuntime.Instructions` → `AtcSession.GenerateApprovedPhraseologyAsync` → 运行门 → 独立可信审批 → 新版模板/授权审计。全部工作区新建和恢复会话接收可选运行时，既有 manager 会话保留原配置。
- 当前最新实际回复、日志原始请求、会话实例/身份/席位/阶段/活动计划、原始候选上下文、复诵播报和交接状态检查。异步审核保持 Host 调用上下文，Core 授权消费前/后检查会话存活；授权结果带审批过期时间。中文新版模板；英文继续旧回复。
- 默认未部署可信指令、证据及独立审批源时保持等待回复。成功生成仅展示和审计，不送语音、不写 COM；失效旧会话结果不播报。不得将操作员离线复核文件提升为生产运行源。真实生产三源供给仍待完成，后续许可/复诵/转频/语音联动必须验证当前授权与证据时效。
- 新 Host.Core 回归含四类许可、无运行时、候选上下文副本、独立拒绝、异步更换会话、跨同呼号会话。[CI #85](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52179643071) Linux job 161353772105、Windows job 161353771774 均 success，Linux Core 1685/1685、Host.Core 374/374、Python 11/11；Windows Host.Core 374/374、WPF 0 警告 0 错误、官方 SDK Bridge 编译链接及打包通过（LIVE_MSFS_VALIDATION=NOT_RUN）。
- 无真实频率、无 PC 或实际模拟器结果，未改变模块状态/统计。2-2 继续，2-3 暂停；第一批其余缺口及第 2–5 批尚未关闭。

<a id="clearance-evidence-ci86"></a>
## 2026-12-28 · 2-2 · 可信许可证据与候选数据源

- 基线 `45e5bb4`；代码提交 [`641adff`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/641adff3be5812144b12e70788df1d12916f590b)（`[windows-test] 2-2：接通受信许可证据与候选数据源`）。本卡只做离线可验证的许可数据衔接，未改 UI、会话状态机、2A-2/2-1/2-3 或统计。
- Core：`OperationalClearanceEvidenceSnapshot.Provenance` 为电台/跑道/地面路线/机位/穿越/占用/天气/交通逐项记录来源、样本时间、可信度和详情；Gate 按意图强制所需项，拒绝缺失、未信任、结构非法或超龄证据，天气使用独立 90 分钟时效（仍保留既有失败码）；`OfflineOperationalClearanceEvidenceProvider` 同步填充 provenance，测试夹具补可信快照。
- Host.Core：新增 `HostOperationalClearanceDataSource`（同时实现候选源与证据源，只消费显式信任策略、精确注册会话、已确认计划、显式/唯一项目机场映射、当前机场/席位阶段和实时快照；缺失或异常 fail-closed 返回 null/Unknown，不猜值、不触网、不调用 COM、不生成批准）。新增 `HostOperationalClearanceHostSource` 负责从 `HostSessionWorkspace` 与已加载数据/可选回调组合只读输入，`HostOperationalClearanceRuntimeFactory` 仅在显式 source 与独立 authority 同时提供时创建运行时，默认 `MainWindow` 保持 `RuntimeUnavailable`。修复 `HostSessionWorkspace.GetClearanceSessionSnapshotBySessionId` 的精确匹配。
- 本地验证：Core **1689/1689**、Host.Core **382/382**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）。GitHub Actions [CI #86](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52205542905) 的 Linux acceptance（job `161437076415`）与 Windows acceptance（job `161437076753`）均 **success**；无 PC/MSFS/真实 COM 验证，`LIVE_MSFS_VALIDATION=NOT_RUN` 口径不变。
- 文档：`docs/CHANGELOG.md`、`docs/API_REFERENCE.md`、`docs/TESTING.md` 已追加本轮记录；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0，140 追踪项 ☑️72/🔄66/⚠️1/☐1，电脑验证 3/20，完整产品验收 0/44。2-2 仍为 🔄，2-3 暂停。
- 仍未关闭：真实 World/COM/TTS 接入与 Windows 实机验证；本卡完成后继续 2-2 旧安全项 B1-P1-02/03/04/05/06/08/10 及对应 P2，不进入第 2–5 批。


## 2026-12-28 · 2-2 · 旧安全项与 P2 边界收口

- 基线 `4abba1d`；代码提交 [`9d141ce`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9d141ce)（`[windows-test] 2-2：关闭旧安全项与 P2 边界（Core/Host.Core）`）。本轮关闭 HANDOFF 列出的 2-2 旧安全项 B1-P1-02/03/04/05/06/08/10 及对应 P2，未进入 2-3 或第 2–5 批，未改 UI、账户、广播、Install、COM/MSFS 或统计。
- 复诵播放期间（`AtcSession`）：开始/确认席位交接及人工转频授权返回 `ReadbackPending`；`RadioHandoffCoordinator` 在每次 COM 异步调用后核对 `PendingHandoffId`/目标席位/频率，变化即停止写入；手动模式未获授权时保持备用频率，不激活。Host 身份变化回归补在 `BridgeUserAircraftSessionTrackerTests`。
- 遥测阶段推断拒绝相同/倒退时间戳（`DuplicateTelemetry`，不推进防抖）；滑行引导遇到未确认的等待点/跑道节点拒绝跳过（`HOLD_SHORT_UNCONFIRMED`），Host 透传 `ConfirmedNodeIds` 并暴露 `NextNodeId`；`RunwayConflictEvaluator`/`ApproachSequenceEvaluator` 以 `ObservedAtUtc` 归一的 ETA 统一比较/排序；话术保留跑道前导零，数字无千分位，速度限 1..999、航向 0..359，风速复诵可选。
- 本地验证：Core **1702/1702**、Host.Core **384/384**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）。GitHub Actions [CI #87](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52236784245) 的 Linux acceptance（job `161536823219`）与 Windows acceptance（job `161536823737`）均 **success**；结果为离线测试与构建，不包含 PC/MSFS/真实 COM 验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 文档同步 `docs/CHANGELOG.md`、`docs/API_REFERENCE.md`、`docs/TESTING.md`、本交接；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0，140 追踪项 ☑️72/🔄66/⚠️1/☐1，电脑验证 3/20，完整产品验收 0/44。2-2 仍 🔄，2-3 暂停；旧安全项已按清单处理，真实 Host/COM/TTS/MSFS 与历史文档截断仍需后续专项。


<a id="clearance-authority-ci88"></a>
## 2026-12-28 · 2-2 生产确定性许可审批源

- 基线 `6318e08`；代码提交 [`a3f9682`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a3f96822df904abf9a2f5b9be1d6614986b094d2)（`[windows-test] 2-2：新增生产确定性许可审批源与回归测试`）。新增 `src/ChineseAiAtc.Core/Services/DeterministicAtcPhraseologyClearanceAuthority.cs` 和 `tests/ChineseAiAtc.Core.Tests/DeterministicAtcPhraseologyClearanceAuthorityTests.cs`。
- 审批源默认不安装；构造注入 UTC 时钟、审批 ID 生成器、审批有效期（默认5秒/上限1分钟）和证据上限（默认5秒/上限90分钟）。仅对完全通过的同一个不可变 `AtcPhraseologyApprovalRequest` 返回绑定该对象的 `AtcPhraseologyApprovalDecision`，否则返回 `null`；校验审核/证据 ID、UTC 时效、请求与证据上下文、四类场景与席位/阶段、字段完整及场景互斥、地面路线/跑道一致、可选路线解析和审批 ID；无缓存、无重放、无静态可变状态，不抛异常。
- 不修改 `AtcSession.GenerateApprovedPhraseologyAsync`、`IAtcPhraseologyClearanceAuthority` 接口、`HostOperationalClearanceRuntimeFactory`（不自动创建本审批源）、`MainWindow` 默认启动链、2-3、UI、COM/TTS/MSFS 或 44/140 统计。未注入时 Host 仍保持 `RuntimeUnavailable`。
- 新增 Core 测试 18 项执行（15 个方法），覆盖四类场景经正式会话消费与重放拒绝、默认无审批源、缺失/错乱/过期/未来/非 UTC 证据与上下文、字段/场景/路线/审批 ID 边界、固定时钟与固定 ID 可复现；测试纯离线。本地：Core **1720/1720**、Host.Core **384/384**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）。
- GitHub Actions [CI #88](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52254566680)：Linux acceptance（job `161593499417`）success，Core 1720/1720、Host.Core 384/384、Python 11/11；Windows acceptance（job `161593499035`）success，Host.Core 384/384、WPF 0 警告 0 错误、Core 定向回归通过、官方 SDK Bridge 编译/链接与打包通过，`LIVE_MSFS_VALIDATION=NOT_RUN`。文档同步 `docs/API_REFERENCE.md`、`docs/ATC_PHRASEOLOGY.md`、`docs/DEVELOPMENT_STATUS.md`、`docs/CHANGELOG.md`、`docs/TESTING.md` 与本文件；统计不变。
- 仍未解决：真实 Host 运行数据与 COM/TTS/MSFS 实机验证、未覆盖场景的核验来源；离线审批源已提供但默认不启用，不宣称 2-2 已整体关闭。2-3 暂停，不跳至后续批次。

## 2026-12-28 · 2-3 Host 默认生产许可运行时与复诵闭环（待主控审查）

- 基线 `b0c4cb2`；功能提交 [`2d7ecc0`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/2d7ecc0531a624defc50e6c205a1d8becc93b1cd) 和补强提交 [`8a7b5b0`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/8a7b5b0cb56f3ecdb3bb95243a12a334a4123956)，均含 [windows-test]；保持 main。
- 实际入口：MainWindow 默认构造 → HostOperationalClearanceComposition.TryAttachFromData（四份本地数据校验）→ 实际 HostOperationalClearanceHostSource + DeterministicAtcPhraseologyClearanceAuthority + RuntimeFactory → HostSessionWorkspace 一次显式挂载 → AtcSessionManager 统一新旧会话。Bridge 遥测、交通、天气、METAR、无线电只读观察及当前机场使用原有来源；本机身份/进程/飞行序列/样本时效限制。未验证的映射或地面、跑道设施、明确气象/交通策略缺失保持未知，不生成假许可。
- MainWindow.SubmitMessageAsync → 当前路由回复 → HostSessionWorkspace.GenerateCurrentClearancePhraseologyAsync → 精确候选、再次捕获证据 → AtcSession.GenerateApprovedPhraseologyAsync(bindPendingReadback:true) → 生产运行门、独立审批、模板 → 同一会话同步绑定待复诵及授权审计。批准文本和错误/缺失/正确复诵状态仅文字显示；旧通用回复不冒充许可。会话/身份/席位/阶段/计划/选择变化、已有待复诵或待移交、证据/审批过期都拒绝新许可。复诵字段扩展兼容旧模式，不允许人工覆盖授权待复诵，不生成自动播报载荷。
- 五个新生产组合回归，包含北京—上海推出/滑行/起飞正确复诵链及多类拒绝/纠正（塔台以已入席会话夹具表示，不测试交接）；另更新既有 Host 授权测试。最终 [CI #90](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52266861329) Linux job `161633894820` success（Core 1720/1720、Host.Core 389/389、Python 11/11）；Windows job `161633894398` success（Host.Core 389/389、WPF Host Release 0 警告/0 错误、既有 Core 定向回归、SDK Bridge 编译链接与打包通过）。`LIVE_MSFS_VALIDATION=NOT_RUN`；当前开发环境无 dotnet，C# 数据来自 CI。
- 文档同步 API_REFERENCE、TESTING、CHANGELOG、DEVELOPMENT_STATUS、HANDOFF；44/140 模块与追踪项、PC 记录及完整产品验收统计原值保持。本卡停止等待主控审查，不自行宣告通过，不开展 2-4/V2 移交、真实 COM/TTS/音频/MSFS、UI 大改版或 3D 地图。真实可信地面/设施供给及 PC 验证仍是后续缺口。

## 2026-12-28 · 2-4 Host V2 移交与真实感对话回归（等待主控审查）

- 基线 `3a45ca4`，仅 main；功能 `8fdd6e8`、补强 `f673b84`、回归 `2fe3a6e`、时序补强 `c78d2b5`（均含 [windows-test]）。首次 [CI #91](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52283533882) 已双作业 success，后续补强版本 #92、#93 均已双作业 success，最终以 #94 为验收证据。
- 文件：Core Models AtcEnums/AtcResponse/AtcSessionManagerModels；Core Services AtcSession/AtcSessionManager/RadioHandoffSessionV2/CenterBoundaryV2/RealAtcRouteResolver/RouteReleaseGate；Host.Core HostRadioHandoffWorkspace/HostSessionWorkspace；Host MainWindow.xaml.cs、RadioPanelWindow.xaml/.cs；测试 HostRadioHandoffWorkspaceTests、HostProductionClearanceDialogueTests。未更改 2-1/2-2 数据、PC_VERIFICATION、RadioWriteCoordinatorV2 既有安全链或 CI 脚本。
- 真实调用链：MainWindow → HostRadioHandoffWorkspace 默认显式组合（无 controller）→ RadioPanel 申请/取消及状态；注入可信来源后 BeginAsync 重新捕获已激活计划、逻辑段、数据版本、当前 radio 观察及独立可用性→实际 V2 生成单次话术→主 Host 管理器确定性分流 V2 VerifyReadback→ExecuteAuthorizedAsync → V2 TuneStandby → 独立结算/读回验证 → ActivateStandby → 独立结算/读回验证 → TryComplete 更新同一主 AtcSession 及逻辑段；没有真 COM 适配或假生产回执。RecordContact 在确认换席后独立关联可信联系观察。
- 最终 [CI #94](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52286217399)（代码 `c78d2b5`）：Linux acceptance（job `161698246352`）success，Core 1720/1720、Host.Core 400/400、Python 11/11（均零失败）；Windows acceptance（job `161698245735`）success，Host.Core 400/400、WPF Host Release 0 Warning(s)/0 Error(s)、既有 Core 定向回归及官方 SDK Bridge 编译/链接/打包成功。Windows 既有组合测试组的 1 skipped 不等于 Linux 全量结果。 本地 Python 11/11，Git diff --check 通过；本地无 .NET SDK，不虚报本地 C# 测试/构建。新增 11 项 Host.Core 回归，黄金链为原始数据的北京—济南—上海 10 段/9 次移交、阶段及频率逐项核对、区调中途重新放行、所有正确复诵及独立核验后换席。拒绝覆盖错误/缺项、过期/撤销、版本、旧回执、未结算、2-3 许可互斥、AI/飞行员文本、等待候选跨移交代次及旧事件重放、旧确认、身份/计划/阶段/航段/控制代次及纪元变化。
- 已知缺口：生产默认未注入真实 V2 控制器、独立结算和可信当前航段/可用性来源，移交不可用；当前只做中文文字复诵及自动转频模式的离线协议验证。2-1 的经校验逻辑管制段不是地理航点/实际区调边界；同一航链的重新放行与已飞前缀受保护，缺少已审核的改航链不猜测。所有频率仍为项目自有频点、非真实 AIP。无 COM、TTS/音频、MSFS 运行、地图开发或 PC 验证；LIVE_MSFS_VALIDATION=NOT_RUN。 真实控制器若不提供独立结算证明，取消也不能安全释放潜在在途写入；仅保留只读结算入口，不重发。真实改航需要新经核验链及可信地理观察，未以样例填补。
- API_REFERENCE、TESTING、CHANGELOG、DEVELOPMENT_STATUS、HANDOFF 五份同步；既有 44/140、PC 验证及产品整体验收统计原值保持，不改 2-2/2-3/2-4 完成状态，不自行宣告任务卡验收通过。停止等待主控审查，不开展 2-5。

## 2026-12-28 · 2-5 Bridge 严格备用/交换与 Host V2 生产电台组合（等待主控审查）

- 基线 `8f3d2c2`，仅 main；功能提交 `bc223ba8a023c9f4cc3e7035fc200f16a6a78149`（`[windows-test]`）。改动：`sdk/radio_protocol.hpp`、`sdk/radio_protocol_test.cpp`、`sdk/bridge.cpp`；`src/ChineseAiAtc.Core/Services/LiveAirportBridgeHost.cs`；`src/ChineseAiAtc.Host.Core/BridgeRadioTelemetryParser.cs`、`HostRadioHandoffWorkspace.cs` 及新增 `IBridgeRadioV2Transport.cs`、`LiveBridgeRadioV2Transport.cs`、`LiveBridgeRadioControllerV2.cs`、`HostControllerAvailabilityAuthority.cs`、`HostRadioHandoffRouteSource.cs`、`HostRadioHandoffComposition.cs`；`src/ChineseAiAtc.Host/MainWindow.xaml.cs`；Host.Core 测试 `LiveBridgeRadioControllerV2Tests.cs`、`HostRadioHandoffCompositionTests.cs`、`HostProductionRadioSourceTests.cs`。未改 Core 的 `IRadioControllerV2`/`RadioHandoffSessionV2` 校验、频率/空域数据、统计或 CI 脚本。
- Bridge 实现：TUNE 保留旧 Guard 语义；STANDBY/SWAP 严格解析并共享 Guard，要求活动/备用/metadata 的 2 秒新鲜度、电台可用、状态 0、频道间隔 0、映射成功；事件/订阅使用 128–139；metadata 与备用通道独立采样，缺字段输出 null；只有同 generation 的新后态且 `com1RadioSequence`/`com2RadioSequence` 超过发送基线才输出独立 `radioSettlement`，不能由 accepted 回执推导成功。Core `LiveAirportBridgeHost` 将命令回执、待确认与独立结算分开，`radioResult` 只表示写入提交，结算必须等待 `radioSettlement` 与新鲜遥测。
- Host 实现：`HostRadioHandoffComposition` 显式加载校验四份本地数据并生成真实 Bridge 组合；`LiveBridgeRadioV2Transport` 维护进程实例/连接 generation/control epoch；`LiveBridgeRadioControllerV2` 严格校验新鲜度、generation/epoch、命令唯一性、单飞行 pending、回执与结算一致性、未知回执保留 pending、取消/断连/代次变化不重发；`HostControllerAvailabilityAuthority` 只从项目空域/频率及控制代次投影位置可用性；`HostRadioHandoffRouteSource` 只从真实会话计划、核验映射、空域/频率、当前航段和实时 V2 遥测生成路线观察；MainWindow 默认关闭该组合，显式 `MainWindow(bool enableLiveBridgeRadioHandoff)`/`CreateWithLiveBridgeRadioHandoff()` 才启用，失败保持默认 fail-closed。
- 验证：本地 Core 1720/1720、Host.Core 419/419（新增 19 项）、Python 11/11、WPF Host Release 0 警告 0 错误；C++ 协议测试本地通过，`bridge.cpp` 因本机缺 Windows SDK 未本地编译。[CI #95](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52325527277)：Linux acceptance job `161830919290` success（Core 1720/1720、Host.Core 419/419、Python 11/11），Windows acceptance job `161830918750` success（Host.Core 419/419、WPF Host Release 0 Warning(s)/0 Error(s)、Core 定向回归、官方 SDK Bridge 编译/链接/打包及 C++ 测试）。真实 Windows 私有管道/机模事件响应与 MSFS 2024 实机未执行；`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 边界与未完成：2-5 状态仍为 🔄，等待主控审查；不关闭 2-2/2-3/2-4，不进入 2-6；统计保持 44 模块 17/26/1/0、140 项 72/66/1/1、PC 验证 3/20、完整产品验收 0/44。仍未验证真实 COM/SimConnect 映射与结算、8.33 kHz、音频/TTS、实机或 PC 验收；生产默认不注入该显式组合，缺数据/连接/结算即不可用。

## 2026-12-29 · 2-5 主控审查补强（离线，待复核）

- 基线 `98ab85a`；审查补强代码 `6270f9dd11d016fd6c031e57b20379fe316ed157`（`[windows-test]`）。11 个代码/测试文件：`sdk/bridge.cpp`、`sdk/radio_protocol.hpp`、`sdk/radio_protocol_test.cpp`、`sdk/tests/ScanFixture/Program.cs`、`src/ChineseAiAtc.Core/Services/LiveAirportBridgeHost.cs`、Host.Core 的 `IBridgeRadioV2Transport.cs`、`LiveBridgeRadioV2Transport.cs`、`LiveBridgeRadioControllerV2.cs`、Core.Tests 的 `LiveAirportBridgeHostTests.cs`、Host.Core.Tests 的 `HostRadioHandoffCompositionTests.cs`、`LiveBridgeRadioControllerV2Tests.cs`。未改 Core V2 状态机/协调器安全契约。
- 修复四类闭环缺陷：① 激活备用必须复用原始 HandoffOperationContext，当前备用应为已核验的目标频率，而非移交开始时的原始备用；② 原生独立匹配后态提供 ObservedApplied 回执，更新的完整独立电台样本提供结算，再由第三个严格更新的观察供既有 RadioWriteCoordinatorV2 核验；③ 原生电台序列不再随遥测输出/单一回调递增，只有完整新活动/TX、备用与 metadata 观测组进入新序列，结算须全部在发送后采样、同代次且当前 TX 匹配；④ 传输绑定进程实例/Host generation/epoch/原生 generation，私有管道发送前复核并固定原始代次；独立结算先于查询到达时保留至消费，异代次、断连、未知写入不能自动释放/重发。
- 新增 Core 1 项（真实隔离子进程管道中先收到独立结算、后查询，错误预期 generation 不写管道）；Host.Core 2 项（真实 LiveBridgeRadioControllerV2 + 真实 RadioWriteCoordinatorV2 同一个不可变上下文完成调谐/激活及三个严格递增序号；设备边界原生代次突变不写）；增强已有换代保留未知 pending、同一上下文两阶段、C++ 旧样本/错误 TX/重复输出与完整观察序列测试。实时输入只由离线测试夹具显式提供，不调用真实 COM。
- 本轮执行环境无 .NET SDK，未本地执行 C# 或 WPF；本地 Python 11/11、C++ `radio_protocol_test.cpp` 使用 `g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined` 通过；其余便携 C++ 协议/设施测试离线通过。.NET 和 WPF 结果来自实际 CI。
- [CI #96](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675) 对代码 `6270f9dd11d016fd6c031e57b20379fe316ed157`：Linux acceptance [job 161958826937](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675/job/161958826937) success，Core 1721/1721、Host.Core 421/421，均 0 失败/0 跳过，Python 11/11、便携 C++ 协议通过；Windows acceptance [job 161958827543](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675/job/161958827543) success，Host.Core 421/421、WPF Host Release 0 Warning(s)/0 Error(s)、Core 定向回归（末组合 553 通过/1 跳过/0 失败，非全量）、OFFICIAL_SDK_NATIVE_BUILD=PASS、PACKAGE_STATUS=success。
- 仍存在的边界：不改变 MainWindow 默认不注入真实 V2 控制器的行为；真实机模/COM/SimConnect 事件、实际无线电采样时序与结算、8.33 kHz、真实跨代次独立结算恢复、音频/TTS、PC 验证仍未实测。无跨代次正向证明时保留潜在在途写入阻塞，不以重连/超时/取消代替结算。`LIVE_MSFS_VALIDATION=NOT_RUN`，无真实 MSFS 运行。
- 仅 main；2-5 仍待复核（🔄），不宣告验收通过、不进入 2-6、不改变 2-2/2-3/2-4 状态；2-1/2-2 数据/频率、PC_VERIFICATION、44 模块 17/26/1/0、140 追踪项 72/66/1/1、PC 3/20、产品验收 0/44 均保持不变。 五份文档按 CI 成功后 `[skip ci]` 提交。

## 2026-12-29 · 2-5 主控批准离线验收

- 主控已明确批准 2-5 离线验收；验收基线为代码 `6270f9dd11d016fd6c031e57b20379fe316ed157`、此前文档 `ce163cc63a2bb1eb05a7488037a42c323184a594`，依据 [CI #96](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675) Linux/Windows 均 success、Core 1721/1721、Host.Core 421/421、Python 11/11、WPF Release 0 警告/0 错误以及官方 SDK 原生编译/打包通过。此前“待复核”属于审查历史，本记录为最新结论：**2-5 离线开发与回归验收通过**。
- 此批准不代表真实 COM/MSFS 2024、音频/TTS、8.33 kHz、实际跨代次独立结算恢复或 PC/完整产品验收通过；默认安全关闭行为与未验证缺口不变，`LIVE_MSFS_VALIDATION=NOT_RUN`。不调整 2-2/2-3/2-4 完成状态、44 模块 17/26/1/0、140 追踪项 72/66/1/1、PC 3/20、完整产品验收 0/44，不改数据、频率或 PC_VERIFICATION。
- 本次只记录主控批准，不修改运行代码。下一项建议为 2-6 Host 语音通话与复诵闭环（离线）；正式任务范围须在开工前明确，尚未开始 2-6 编码。

## 2026-12-29 · 2-6-R1 复诵快捷键统一与不确定语音人工确认

- 基线 `90e3c6f`；功能提交 `f16ff50`（`[windows-test]`，仅 main）。回应 2-6 审查的两项非阻塞意见。
- `HostSpeechWorkspace` 新增 `TranscriptNeedsReview` 事件；STT 缺少置信度、低于 `SpeechTranscriptTurnGate` 的 0.7 阈值、需人工复核或置信度非法时，不自动提交、不伪造置信度，只通过事件提供识别文本，状态明确提示人工核对。非最终文本不提供待确认稿；高置信度仍走原有统一对话链。新增 3 项 Host.Core 回归（缺失置信度、低置信度、非最终文本），并验证人工发送同一文本仍可完成许可复诵。
- `ReadbackWindow` 不再自带读取 `readback-trigger.json` 的 PTT 键来触发复诵，改为使用传入的主窗口 `HostRadioPanelShortcuts.ReadbackKey`（默认 F9）；主窗口 `ReadbackButton_Click` 传入当前无线电面板复诵键。窗口内显示当前复诵键并提示到无线电面板修改；PTT 键继续只负责手动语音。若操作员保存了旧 PTT 字段，保留该字段但不再用于复诵触发。
- `MainWindow` 订阅 `TranscriptNeedsReview` 并把待确认文本填入现有输入框（不自动发送）。新 PTT、会话选择/清空、PTT 取消、窗口失焦、Bridge 断开/进程变化/连接失效、飞行员接管与关闭时清理待确认稿；`OnClosed` 退订语音事件。
- [CI #101](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52380875418) Linux acceptance（job `162020789200`）、Windows acceptance（job `162020788810`）均 **success**；本地 Host.Core **447/447**、WPF Host Release 0 警告 0 错误。Core 未在本轮修改（前值 1723/1723），未重复声称真实语音/COM/MSFS 验证。
- 生产默认仍不注入麦克风/声卡适配器，仍不联网、不伪造回执；本次未触及 2-5 语义、未进入 2-7。统计保持 44 模块 ☑️17/🔄26/⚠️1/☐0，140 追踪项 ☑️72/🔄66/⚠️1/☐1，电脑验证 3/20，完整产品验收 0/44。`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-29 · 2-6 Host 语音通话与复诵闭环（离线，待主控审查）

- MainWindow 的文本、窗口内 PTT（默认 F8，鼠标按住/松开、设置中的 PTT 键）、设备完成的自动复诵均经 `HostDialogueWorkspace.SendAsync` → `HostSessionWorkspace` 现有路由/候选/2-3 审批或 V2 复诵链。保留文字显示、错误/纠正和人工文字复诵；语音适配器必须显式注入。识别空白、低置信度、非最终/不可信置信度、超时、异常、过长或旧话轮拒绝进入通话。统一入口保留飞行记录的复诵事件。显示识别来源及播放文本；注入离线适配器时状态及通话日志明确标注“离线模拟”。
- 已发布的确定性许可/移交文本逐字合成；不播未审核的候选、旧通用许可、V2 中间确认提示。许可结构化保护字段生成复诵，先用现有 verifier 验证；Automatic 在管制话术设备完成后触发、ManualClick 与 PushToTalk 只接相应单次触发，人工语音 PTT 由 STT 进入同一核对。常规回复须不需要额外运行审核；拒绝不绑定新许可。旧未经过本语音运行时授权发布的雷达等 ATC 音频请求不会被直接播报；未增加新的紧急许可审批来源。当前 2-3 审批有效期用于签发消费，不另用其 5 秒审批窗口伪造播放完成；已经签发后的复诵仍需同一会话、指令、阶段/席位/计划和当前无线电状态。
- 一个共享 GlobalAudioManager 持有唯一设备输出租约；所有角色同一有界队列。安全最高、已授权许可/必要复诵次之、常规管制其后、普通客舱/机长等辅助最低（同优先级 FIFO）。设备模式物理输出全局串行，即使逻辑通道不同；高优先级请求停止低优先级输出，等待设备终态再开始，取消的许可/复诵不自动重放。未配置拒绝音频入队、保留文本；队列满/重复、TTS/设备失败均不产生虚假完成。客舱分段只在管理器的实际完成记录后继续；活动输出槽不等于设备已开始。复诵窗口及音频控制台不再支持人为标记设备完成或注入演示许可。
- 复诵的当前性绑定 Session 引用、呼号、阶段、席位、计划、语言、复诵模式、待复诵或移交 ID、无线电活跃频率及进程/代次/飞行序列。会话选择、飞机/阶段/频率变化、断开重连、接管或关闭撤销旧语音；设备仍未确认停止时禁止任何新物理输出与 V2 Begin/ExecuteAuthorized。自动/点击/按键的许可复诵真实设备开始及完成后才走核对；取消/失败或变化保持待复诵（或由原会话失效规则清除旧指令）；文字人工回退不依赖物理音频。
- 基线 `c6e982a4ac931fb50e618f53f9b00d9c86cc7c22`（2-5 主控批准）；功能 `0a97880545946259cb2f45c0f016e90ec53be07e`，编译修复 `cb3828ad670746c48b8f534c84e75559a308ba39`，停止回执/客舱补强 `ac7cf6dd266fffb7a7b6b5dd19dbcf5784a24c5f`，最终功能 `88079f40b9214693058da481c79d55a9f3d1c47f`（均 [windows-test]，仅 main）。首轮 #97 的 C# 变量命名冲突已修复；以下以最终代码的 CI 证据为准。
- [CI #100](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640)：Linux acceptance [job 161994860378](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640/job/161994860378) success，Core **1723/1723**、Host.Core **444/444**，均 0 失败/0 跳过，Python 11/11、C++ 离线协议/设施测试通过；Windows acceptance [job 161994860860](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640/job/161994860860) success，Host.Core 444/444（0 失败/0 跳过）、WPF Host Release 0 Warning(s)/0 Error(s)、38 组 Core 定向执行累计 1129 通过/0 失败/1 跳过（组间可能重叠，Linux 全量零跳过），OFFICIAL_SDK_NATIVE_BUILD=PASS、PACKAGE_STATUS=success、LIVE_MSFS_VALIDATION=NOT_RUN。本地执行环境没有 .NET SDK，C# 和 WPF 证据来自上述 CI；本地 Python 11/11、7 组 C++ 离线协议/设施测试、git diff --check 通过。
- 功能/测试变更共 27 文件。Core：AudioPlaybackModels、AudioQueueModels、AtcSession、CabinAnnouncementService、CaptainAnnouncementService、GlobalAudioManager、GlobalAudioQueue、ReadbackDispatchCoordinator；Host.Core：HostAudioPlaybackWorkspace、HostCabinAnnouncementWorkspace、HostDialogueWorkspace、HostRadioHandoffWorkspace、HostReadbackWorkspace、HostSessionWorkspace、HostSpeechAdapters、HostSpeechWorkspace；WPF：App.xaml、App.xaml.cs、AudioPlaybackWindow.cs、MainWindow.xaml、MainWindow.xaml.cs、ReadbackWindow.cs；测试：CabinAnnouncementServiceTests、GlobalAudioManagerTests、HostProductionClearanceDialogueTests、HostRadioHandoffWorkspaceTests、OfflineHostSpeechDevice。文档：API_REFERENCE、DEVELOPMENT_STATUS、CHANGELOG、HANDOFF、TESTING。
- 本卡只证明离线可注入设备与确定性回执链。生产默认没有麦克风/声卡适配器、没有自动联网，不伪造识别置信度或播放回执；可选豆包 STT 客户端目前没有可信 provider confidence，因此其最终文本需要人工文字确认；真实网络、凭据、音色授权、设备和声学效果尚未测试。真实 Windows 麦克风/声卡、全局键盘/摇杆 PTT、MSFS 2024、COM 读写/采样/结算、8.33 kHz、实际跨代次结算恢复及真实音频试听均留 PC 验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。没有设备终态证明时禁止启动另一物理输出或 V2 调频；保留文字功能与安全门。
- 2-5 已批准语义不变；默认启动仍禁用真实 V2 Bridge 组合，仅命令行显式参数 `--enable-live-v2-handoff` 进入已有组合，缺可信来源仍不可用；原生 `on_ground` 为 true/unknown 时禁止自动换频（UI 明示）。不改 2-1/2-2 数据、频率、PC_VERIFICATION；44 模块 17/26/1/0、140 追踪项 72/66/1/1、电脑验证 3/20、完整产品验收 0/44 保持原值。不自行给任务打勾、不宣布主控通过、不进入 2-7。

## 2026-12-29 · 2-7 广播文案真实感重做（首版，离线）与文案契约测试

- 系统检查：重写 `CaptainAnnouncementText`（12 类机长广播）与 `CabinAnnouncementText`（4 类 × Purser/CabinCrew 两段）中英文文案，扩写 `MealServiceText` 与 `DestinationIntroductionLibrary` 的 5 个目的地介绍；补入安全带、小桌板、椅背、飞行模式、禁止吸烟、颠簸、复飞、备降、到达后取行李等安全信息。保留并适配既有测试中的“欢迎登机 / welcome aboard / 45 / 巡航高度 / complete stop / turbulence”等关键词；不改变接口、角色/优先级、ATIS 版本/有效期、航班/会话/禁用语义；未导入真实航司文案或真实频率。
- 新增 `AnnouncementContentTests` 3 项：机长长文案与安全信息、客舱中英双语角色与段数、餐食安全与长度。本地 Core **1726/1726**、Host.Core **447/447**、WPF Host Release **0 警告 0 错误**、Python **11/11**。代码提交 `0cac680`（[windows-test]）；CI 占位符：GitHub Actions 运行 [52385578926](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52385578926) 的 Linux、Windows 作业均 success（双平台 success 后替换）。
- 2-7 只完成广播文案第一版：全国机场目的地介绍仍只覆盖 5 个机场（ZBAA/ZSPD/ZGGG/ZUUU/ZLXY），候机楼/登机广播、全国城市文案与真实 TTS/音频仍待后续；不改 ATIS 生成逻辑，不增加真实频率/真实空域数据，不改变 44 模块 17/26/1/0、140 追踪项 71/67/1/1、电脑验证 3/20、完整产品验收 0/44。`LIVE_MSFS_VALIDATION=NOT_RUN`。下一项：2-8 Host 可选自动推出（离线安全编排，阶段 5 起点）。

## 2026-12-29 · 2-8 Host 可选自动推出（离线安全编排）与 Bridge PUSHBACK

- 新增 `sdk/pushback_protocol.hpp`（严格单行 `PUSHBACK id generation START|STOP`，id/generation 1..9007199254740991）与 `sdk/pushback_protocol_test.cpp`；`sdk/bridge.cpp` 增加 `PUSHBACK` 命令、事件 140 `TOGGLE_PUSHBACK`、`pushbackResult`，检查连接/运行/暂停/on_ground/2 秒遥测/代次/active；START 仅提交事件，不代表飞机移动。`LiveAirportBridgeHost.RequestPushbackAsync(stop, ct)` 通过私有 stdin 管道发送并等待回执，`ReceivePushbackResult` 校验并完成待请求，Stop 以 `bridge_stopped` 拒绝未决。
- `AtcSession` 仅在带许可批准 ID 与场景的正确复诵完成后记录 `LastCompletedClearanceReadback*`；`HostSessionWorkspace.GetLastCompletedClearanceReadback(key)` 暴露该完成事实，不从呼号/自由文本推断。`HostAutoPushbackWorkspace` 默认关闭，`SetAutoEnabled(bool)` 显式开启；条件为 Parked/Pushback、已验证推出复诵、无待复诵/移交、2 秒内遥测、on_ground、速度≤2kt、非暂停、无接管、语音空闲；每份复诵只尝试一次，不自动重试；失联/代次或会话变化/拒绝/离地/超速/接管失败或停止；移动/完成只由速度、航向与阶段观察。`PushbackWindow` 与“功能页... → 航线与计划 → 自动推出...”显式入口，默认未勾选自动模式，无 COM 写入/模拟输入。
- 测试：Core 新增 `PushbackUsesPrivatePipeAndReturnsBridgeSubmissionReceipts`（START/STOP 回执与精确 `.commands`）；Host.Core 新增 `HostAutoPushbackWorkspaceTests` 7 项（默认关闭、自动一次、安全门、运动/停止/完成、拒绝/遥测丢失、代次变化、自动启动）；Linux g++ C++20 协议测试通过。本地 Core **1727/1727**、Host.Core **454/454**、WPF Host Release **0 警告 0 错误**；CI 占位：GitHub Actions 运行 [52410423219](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52410423219) 的 Linux acceptance（job 162120824846）、Windows acceptance（job 162120824329）均 success。
- 功能/测试/CI 变更：pushback 协议与测试、Bridge、fixture、`LiveAirportBridgeHost`、`AtcSession`、`HostSessionWorkspace`、`HostAutoPushbackWorkspace`、`PushbackWindow`、`MainWindow`、`ModulePagesWindow`、测试与 CI 脚本；代码提交 `ab04ed9`（[windows-test]，仅 main）。2-1/2-2 频率数据、2-5 语义、模块/追踪勾选不变：44 模块 17/26/1/0，140 项 71/67/1/1；新增 PC-21，电脑验证 3/21，完整验收 0/44。真实 MSFS 2024/SimConnect PUSHBACK 事件、真实推移动、COM/音频与 Windows UI 待 PC 验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。


## 2026-12-29 · 2-12 已撤回（X-Plane FMS 不再纳入）

- 用户指出 X-Plane `.fms` 不属于 MSFS 2024 目标范围；已撤回代码 `02285be` 与文档 `d2d58e7`（`e29eb87`、`b85481e`）。当前 main 内容与 2-11 完成态 `a61dc10` 一致：44 模块 17/26/1/0、140 项 71/67/1/1、电脑验证 3/21、完整验收 0/44；Core 1741/1741、Host.Core 461/461、WPF 0/0。
- 撤回 CI：GitHub Actions 运行 [52514468491](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52514468491) 已完成成功（Linux/Windows 作业 success）。
- 说明：2-12 的 X-Plane FMS 解析器、窗口导入按钮及文档全部移除；2-11 的 MSFS `.pln` 导入保留。后续离线候选：2-13 广播角色校正（登机广播应走乘务长）、2D/3D 机场地图、MSFS `.flt` 导入、R17.04 多区调有序链/扇区；等待用户命令。

## 2026-12-29 · 2-11 离线导入 MSFS .pln 飞行计划（四源确认界面接入）

- 新增 Core `MsfsPlnFlightPlanParser`（`Parse(string?)`、`ParseFile(string?)`）：用禁止 DTD、2 MiB 上限的 XML 读取器解析 AceXML `FlightPlan.FlightPlan`；读取 `DepartureID`、`DestinationID`、`CruisingAlt`、`DepartureRunway`、`ArrivalRunway` 与 `ATCWaypoint@id`/`WorldPosition`（DMS 或十进制度、N/S/E/W；最多 500 点）。缺机场/高度/跑道或无效坐标保留为问题码，不补造；XML 无效、缺计划节点、无航路点、文件缺失或超限拒绝；`AiracCycle` 始终 null，来源声明明确未连接 MSFS 世界导航/未验证导航数据库身份与 AIRAC。新增 5 项测试。
- `FlightPlanConfirmationWindow` 增“导入 MSFS .pln 文件...”按钮（文件对话框选择本地 .pln），解析成功后把快照写入 `MsfsWorldNavigation` 并刷新四源/差异视图；失败只显示问题码，不改变已选/已确认状态。顶部说明改为可导入本地 .pln，仍不解析 .flt/机模 FMS、不读机模内部数据、不调用 SimConnect/COM。
- Host.Core 新增 1 项 `ImportedMsfsPln_FlowsIntoConfirmationAsMsfsSource`（解析 .pln → 四源确认 → 选择 MSFS 来源 → 确认，`NavigationIdentityValidated=false`）。
- 本地 Core **1741/1741**、Host.Core **461/461**、WPF Host Release **0 警告 0 错误**、Python 11/11；CI：GitHub Actions 运行 [52462855939](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52462855939) 的 Linux acceptance（job `162295687378`）、Windows acceptance（job `162295687807`）均 **success**。真实 MSFS/COM/TTS/音频、机模 FMS 格式、导航数据库身份与 Windows UI 未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`；统计不变（44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整验收 0/44）。下一项：继续补齐 FMS/.flt 离线导入与 2D/3D 地图等剩余离线范围。

## 2026-12-29 · 2-10 全国候机楼/登机广播与 ATIS 共享语音输出（离线）

- 代码 `7c5e9bb`：新增 Core `TerminalAnnouncementModels` / `TerminalAnnouncementService`，按项目机场记录生成“开始登机 / 催促登机 / 到达”中文与通用英文文案；只使用机场名/城市及操作员填写航班、登机口，缺字段明确退化，不编造航班/登机口/时刻；增 4 项测试。`AudioRole.TerminalAnnouncement` 追加于末尾并同步音频窗口角色标签。
- 新增 Host.Core `HostTerminalAnnouncementWorkspace`（读取 270 机场目录、`AudioRole.TerminalAnnouncement`、Routine 优先级、5 分钟过期、入队/取消）与 3 项测试；新增 `TerminalAnnouncementWindow`，入口为“功能页 → 机组与客舱 → 候机楼/登机广播...”。不接真实 TTS/音频/候机楼硬件。
- `AtisPlaybackCoordinator` 在请求已从共享队列移除且无活动播报时标记完成（手动重播可用，自动同版次仍去重）；新增 Core 1 项、Host.Core 1 项共享语音设备测试（ATIS 请求经 `HostSpeechWorkspace` 设备合成/播放至终态）。2-3/2-4/2-5/2-6/2-7/2-8/2-9 语义不变。
- 本地 Core **1736/1736**、Host.Core **460/460**、WPF Host Release **0 警告 0 错误**；CI：GitHub Actions 运行 [52452775326](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52452775326) 的 Linux acceptance（job `162262670700`）、Windows acceptance（job `162262670346`）均 **success**。真实 TTS/音频、候机楼硬件、COM 与 MSFS 未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`；统计不变（44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整验收 0/44）。

## 2026-12-29 · 2-9 全国机场目的地介绍（按已审核机场映射记录）

- 基线 `bfb0d07`；功能提交 `93c3545`（`[windows-test]`，仅 main）。
- `DestinationIntroductionLibrary` 改为 ICAO + 项目 `AirportRecordId` 双键；保留 5 条精修介绍（ZBAA/ZSPD/ZGGG/ZUUU/ZLXY），新增 `CreateNational(AirportCatalog)` 为目录全部 270 条生成通用到港文案：中文只使用目录机场名与城市，不含编造地标；英文使用不含未核实城市/景点译名的通用提示；允许地标为空。`DestinationIntroductionService.Sync` 增可选 `destinationAirportRecordId`，ICAO 或记录 ID 变化即取消旧待播；两者都缺失才 `DestinationUnknown`；`DestinationIntroductionSnapshot/Result` 带记录 ID 与机场名。`DestinationIntroductionWindow` 展示机场名/记录 ID，通用文案明确标注无地标。
- `HostDestinationAirportResolver` 只用 `VerifiedMatch` 且设施 `Verified` 的映射账本条目把 ICAO 解析为项目记录 ID，绝不从 `simulatorAirportIdent` 或未审核映射猜测；`HostDestinationIntroductionDefaults.LoadLibrary` 合并 5 条精修与全国 270 条；Host 工作区经解析器把已确认计划的目的地 ICAO 转为记录 ID；`MainWindow` 注入解析器。
- 测试：Core 新增 `DestinationNationalCoverageTests` 4 项（270 条覆盖、无编造地标、记录 ID 排队/显示、记录 ID 变化取消、双缺未知/缺记录不可用）；Host.Core 新增 `HostDestinationAirportResolverTests` 2 项（只接受已核验映射、Host 工作区经解析器使用全国文案）；既有目的地服务、库、窗口和工作区测试保持通过。
- 本地 Core **1731/1731**、Host.Core **456/456**、WPF Host Release **0 警告 0 错误**。首次 Host 全量在 Core 全量并行运行时出现一次 `HostRadioHandoffWorkspaceTests.Golden_EntireResolvedBeijingJinanShanghaiChain` 失败，单独复跑通过、随后 Host 全量重跑 **456/456**；未判定与本次改动有关，以 CI 全量结果为准。
- CI 占位：GitHub Actions 运行 [52428679790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52428679790) 的 Linux acceptance（job `162182432737`）、Windows acceptance（job `162182433311`）均 **success**
- 真实 TTS/音频/首个音频帧/Windows UI/MSFS 仍未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`；全国文案为项目原创的通用到港广播，不代表任何真实机场/城市官方介绍或官方英文译名。不改变 2-1/2-2 数据、2-5/2-6/2-7/2-8 语义与统计：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整验收 0/44。下一项：2-10 广播/ATIS 音频与全国候机楼/登机广播（待规划）。

## 2026-12-29 · 2-13 广播角色校正（离线）

- 基线 `1c05327`，功能提交 `9a7f570`（`[windows-test] 2-13: route boarding announcement to purser`，仅 main）。
- `CaptainAnnouncementService.CreateRequest`：`CaptainAnnouncementKind.Boarding` 使用 `AudioRole.Purser`，其余 11 种使用 `AudioRole.Captain`；自动、手动和重播共享该路径。沿用 GlobalAudioManager 的角色语音/频道配置与显式输出频道覆盖行为，不改变优先级、过期、输入审核和队列控制。
- `CaptainAnnouncementWindow` 新增说明：“登机广播由乘务长频道播出，其余由机长频道播出”。
- `CaptainAnnouncementServiceTests.EveryAnnouncementUsesExpectedRoleAndConfiguredChannel` 新增 12 个 DataRow 用例，显式覆盖全部枚举；不同角色配置不同频道及中英文 voice ID，逐个断言两条入队请求的角色、频道、语言和语音配置，模拟队列完成后无残留。原 `AutomaticPhaseAnnouncementIsBilingualAndDoesNotRepeat` 同时断言自动登机的中英文请求均为 Purser，保留文本/去重断言。
- CI Linux 全量 Core **1753/1753**、Host.Core **461/461**（均 0 失败、0 跳过）；Windows Host.Core **461/461**，Core 38 组筛选回归合计执行 1131 次通过、1 次跳过、0 失败（筛选组可能重叠，不是独立测试总数）；WPF Host Release **0 警告 0 错误**。本执行环境没有 .NET SDK，未运行本地 .NET/WPF 测试。 GitHub Actions [Acceptance CI #109](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52521511403)：Linux acceptance（job [162491845458](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52521511403/job/162491845458)）与 Windows acceptance（job [162491845760](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52521511403/job/162491845760)）均 success。
- 仅验证离线角色、配置选择和队列；真实 TTS/音色、声卡播放、Windows 人工 UI、COM、MSFS 未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。未改其他广播文案、真实设备、账户、地图、频率或空域数据。 统计不变：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44。
- 下一项：2-14 2D 机场地面图（离线），完成并单独汇报后再处理 2-15、2-16、2-17、电脑验证卡；继续禁止其他模拟器平台与未经核实数据。

## 2026-12-29 · 2-14 2D 机场地面图（离线）

- 基线 `084d3f5`；功能提交 `365c9a3`（`[windows-test] 2-14: add offline 2D airport ground map`，仅 main）。
- 新增 `AirportGroundMapJson` / `AirportGroundMapProjection` / `AirportGroundViewport`：独立地面图 v1 JSON、严格校验几何拓扑和来源时间，使用 WGS84 ECEF 到本地米制东/北切平面的投影（原点 20 km 范围），不引入外部地图。只将明确声明可靠且存在有效几何的要素交付渲染；缺失、未知/不可靠的几何及图层显示警告，不补造位置或线面。该可靠声明不等于实际 MSFS 设施身份/来源已验证。
- 新增 `HostAirportGroundMapWorkspace`：导入严格 UTF-8 的本地 JSON、显示状态/问题、另存已校验原始文档（保留未绘制要素的来源及声明，不保存遥测）；失败导入清除旧图，保存失败不损坏当前地图。仅从已连接且进程一致的 Bridge 诊断快照读取新鲜（接收年龄 ≤2 s）、有效未暂停的本机遥测，使用同一投影；无可靠底图、断开、无效/过期、暂停或超出投影范围时不显示本机，不保留旧位置。
- 主窗口“2D 机场地面图...”打开独立 WPF `AirportGroundMapWindow`，四设施图层开关、滚轮及按钮缩放、拖动平移、全图适配、跑道/滑行道名称、比例尺、来源/观测 UTC 及本机标记。固定屏幕线宽仅表达中心线，不是假造的跑道/滑行道宽度；保留已有 `AirportMapWindow` / `AirportMapService` 原行为。
- 新增 `AirportGroundMapTests`（49 项）：全部四层及两种机位形状、未知和重复属性（含转义/大小写）、无效 JSON/来源/时间、未知层与重复 ID、点线面拓扑、自交/退化/倒退边、无可靠/缺失几何、坐标边界/溢出、超限输入、WGS84 米制投影和经度跨界、缩放锚点/平移/北向/比例尺。
- 新增 `HostAirportGroundMapWorkspaceTests`（17 项）：默认/拒绝状态、文件导入/另存往返及保留来源和排除几何、严格 UTF-8/字节上限、失败保存保留地图、本机仅从匹配的 Bridge 遥测投影、过期/断开/进程不一致/无几何/超界、错误来源/类型/代次/序号/重复坐标属性/暂停时隐藏。测试夹具坐标仅用于离线结构测试，未作为机场数据发布。
- CI Linux 全量 Core **1802/1802**、Host.Core **478/478**（0 失败、0 跳过），Python 11/11；Windows Host.Core **478/478**，Core 38 组筛选回归合计 1131 次通过、1 次跳过、0 失败（组间可能重叠，不是独立测试总数），WPF Host Release **0 警告 0 错误**。当前执行环境无 .NET SDK，未运行本地 .NET/WPF 测试；已执行源代码差异检查、XAML XML 解析与测试用例静态计数，不计为测试通过。 GitHub Actions [Acceptance CI #110](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52540272456)：[Linux acceptance / job 162555984365](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52540272456/job/162555984365) 与 [Windows acceptance / job 162555983700](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52540272456/job/162555983700) 均 success。
- 未导入任何真实机场几何、AIP 频率/程序或外部瓦片/卫星图；当前须由操作员提供带真实来源的本地几何文档。没有直接读取 MSFS 内部数据或调用 SimConnect/COM，未改旧地图及 Bridge；未验证真实 MSFS 设施、真实本机遥测叠加、Windows 人工 UI、3D 或游戏内引导。
  `LIVE_MSFS_VALIDATION=NOT_RUN`。 统计不变：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44。R05.01 既有离线状态不重复计数，MOD-09 的真实设施/实机子范围保持未验。
- 下一项 2-15（3D 机场地面图，离线、2D 备用）尚未开工。复用本卡经过校验的 `AirportGroundMap.Features` 与米制投影，不重新发明几何；如无可靠数据则回退 2D 并提示。等待任务卡后再进入。

## 2026-12-29 · 2-15 3D 机场地面图（离线，2D 备用）

- 基线 `d470a8d`；功能提交 `75c18a9`（`[windows-test] 2-15: add offline 3D airport ground view`），修复提交 `88f20eb`（补齐 Core 测试夹具 shape 参数，并隔离 3D 同步渲染/初始化异常），仅 main。
- 新增 Core `AirportGround3DModels`、`AirportGround3DBuilder` 和 `AirportGround3DCamera`。复用 2-14 的严格 JSON 导入和 WGS84 局部米制投影，只有 `GeometryReliable=true` 且通过几何/网格检查的要素进入 3D。中心线按操作员输入宽度建矩形带和斜切转接，机坪/多边形机位沿原边界三角剖分挤出，点机位按操作员输入边长建显示块。宽度/边长均没有默认值；操作员为每层显式输入统一显示宽度/边长和显示厚度（不是实测宽度/高度）；厚度仅向局部地图平面下方挤出，不是机场标高。缺厚度不构建，缺宽度的要素不绘制并警告；超出资源/工作量上限整场回退。
- 新增 `HostAirportGround3DWorkspace` 组合原 `HostAirportGroundMapWorkspace`，换图/编辑尺寸/非法参数清除旧 3D；保留底图及另存原始 JSON（不保存显示参数、相机或遥测）。无可构建网格或报告 3D 初始化/绘制失败时自动回退 2D；失败状态不由定时器自动恢复，可手动重试。只使用原 2D 已校验 Bridge 遥测位置（新鲜、进程匹配、未暂停、同一投影），3D 使用固定屏幕符号标注平面位置，不推断标高/姿态/机身尺寸，失效立即清除。
- 主窗口新增“3D 机场地面图...”独立入口，WPF 原生 `Viewport3D`、正交视角、旋转/缩放/平移、重置/适配、俯视/功能视角、图层开关与鼠标操作关闭选项；按钮可在鼠标操作禁用时使用。内嵌原 `AirportGroundMapSurface` 作 2D 回退并支持手动切换。原 2D 窗口、点地图/服务、Bridge、数据文件、项目依赖均未修改。
- Core `AirportGround3DTests` 新增 28 项：宽度/厚度/网格顶点与索引、闭合边与三角形绕向/体积、折线斜切转接、凹多边形两种绕向与面积、共线中间点、点/面机位、缺尺寸/不可靠/非法坐标及形状、资源限制整场不截断、相机 fit、正交投影、北向、旋转/平移/缩放和边界。
- Host.Core `HostAirportGround3DWorkspaceTests` 新增 13 项：默认/缺尺寸回退、严格 2D 导入后的四层网格、排除不可靠几何、部分缺尺寸警告、非法参数清除旧场景、手动 2D 与确定性初始化失败回退/显式重试、换图/修改参数/拒绝导入失效、无可靠几何、同一 Bridge 投影/断开/过期/超界/无效样本不出现 3D 本机、原文件导入/另存不含显示参数或遥测。测试使用合成夹具，不发布机场数据。
- 首轮 [CI #111](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548100197) 的 [Linux job 162582986890](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548100197/job/162582986890) 与 [Windows job 162582987368](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548100197/job/162582987368) 均因新增 Core 测试夹具缺 shape 参数（CS7036）失败；已按修复提交更正，最终以 #112 为准。
- CI Linux 全量 Core **1830/1830**、Host.Core **491/491**（0 失败、0 跳过），Python 11/11；Windows Host.Core **491/491**，Core 38 组筛选回归合计 1131 次通过、1 次跳过、0 失败（组间可能重叠，不是独立测试总数），WPF Host Release **0 警告 0 错误**。本执行环境无 .NET SDK，未运行本地 .NET/WPF 测试；源代码差异检查、XAML XML 解析及用例静态计数不计作测试通过。 最终 GitHub Actions [Acceptance CI #112](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208)：[Linux acceptance / job 162584972102](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208/job/162584972102) 与 [Windows acceptance / job 162584971621](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208/job/162584971621) 均 success。
- 只做离线可视化，无实际设施宽度/高程、外部素材、地图瓦片、卫星图、WebView2/CDN/NuGet 新依赖、不读取 MSFS 内部数据或直接调用 SimConnect/COM。条带由操作员显示尺寸生成，转接是绘制近似；重叠的共面条带/平台不是测绘边界的合并，真实绘制/相交显示效果、鼠标/UI 实际操作、设备兼容、真实 MSFS 设施和遥测叠加仍需 PC 验证；本卡未进行这些实机或 Windows 人工验证。
  `LIVE_MSFS_VALIDATION=NOT_RUN`。 统计不变：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44。R05.01 不重复计数，真实设施/实机子范围仍未验。
- 下一项 2-16（MSFS .flt 离线导入）尚未开工；先核实 MSFS 2024 原生格式与可确认字段，不引入 X-Plane 或其他平台。等待任务卡后再进入。

## 2026-12-29 · 2-16 MSFS 2024 .flt 格式调研（功能阻塞）

- 基线 `05d95a3`（2-15 已交付）；本卡强制前置调研结果 **BLOCKED / NOT_IMPLEMENTED**，只提交[完整调研与两份样例对照](MSFS_FLT_FORMAT_RESEARCH.md)及五份相关文档，无功能代码、无解析器或新 UI。
- 官方 SDK 说明 FLT 是飞行状态/任务配置文本，存在起降和活动/请求计划相关节，EFB 计划有独立 PLN 格式。实际 Cardiff 与 Edmonton 两份 2024 公开保存文件均无活动航路（NumberofWaypoints=0）；正向路线字段、创建时间、来源、重复/未知键等尚不能可靠核实。不能用人工样本、历史平台字段、读取机模内部数据或 PLN 旁路代替真实证据。
- 原 PLN 导入、四源确认、.fms 撤回及既有代码完全不变。新测试为 0，未跑本地 .NET/WPF 或本卡功能 CI。基线 [CI #112](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208) 的 [Linux job 162584972102](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208/job/162584972102)、[Windows job 162584971621](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208/job/162584971621) 均 success（已重新查询状态，非本卡成功）。
- 等真实 2024 带路线 FLT 正向样例和对照计划，或由主控裁决是否调整范围。统计不变：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44；`LIVE_MSFS_VALIDATION=NOT_RUN`。停在 2-16，等待主控，不开始 2-17。

## 2026-12-30 · 飞行计划统一入口（SimBrief 读取 / 手动输入）

- 基线 `6efaecf`；功能提交 `e3e32eb`（`[windows-test] unify SimBrief fetch and manual flight plan entry`），自审补强提交 `d00a6e6`（细化网络/超时/XML/取消错误并拒绝歧义机型与导航日志标识），仅 main。
- 主窗口“飞行计划...”统一入口（`UnifiedFlightPlanWindow`）提供“SimBrief 读取”和“手动输入”。两页预览独立，不需先建立/选择会话；会话选择器可选择未绑定，保存为待用草稿。草稿只保存在主窗口运行期间内存中，可关闭/重开该窗口继续使用，退出 Host 丢失；不创建会话、不自动绑定、不自动激活。最终按钮及再次确认对话框明确显示目标会话，只有当前精确会话/呼号匹配时才调用原协调器的安全激活。原手动计划编辑、SimBrief 导入（本机 OFP/AIRAC 复核）、四源确认及 .pln 入口保留，SimBrief 旧入口无会话时打开统一窗口。
- SimBrief 用户名 1–128 个非控制字符，使用原公开 OFP endpoint（HTTPS、禁重定向、20 秒截止、8,000,000 XML 字符上限、禁止 DTD/外部实体）；每次读取必须勾选本人计划确认，读取后清除勾选。可选原 `HostSimBriefSettingsWorkspace` 本机仅保存用户名，不输入/保存密码、令牌或账号凭据，不依赖离线参考账号登录或 30 天本机授权。旧授权 overload 仍保留给既有调用者/回归测试，而新、旧可见窗口使用新单次确认 API。预览显示用户名、读取时间 UTC、来源、呼号、起降、航路、航点数量与解析问题，注入 HTTP 测试响应明确是合成样本，不声称真实读取。拒绝缺必需字段、歧义字段、非法航路/不完整航点、非法导航日志；缺可选备降/SID/STAR/AIRAC 等仍为标注缺失，缺导航日志仅在有连续有效的解析航段时可预览。网络/HTTP/超时/XML/取消失败明确提示，原活动计划不变。
- 手动输入呼号、270 机场目录中准确项目编号或唯一机场名称、航路、巡航高度（1000–60000 英尺整数）、可选备降机场。复用 `SimBriefRouteParser` 严格语法，空格分隔、至少两点、航路/直飞符在航点之间、邻点不得相同、不接受未展开程序；最多 512 token / 32768 字符。只保存操作员选择的项目机场 ID（`OriginAirportRecordId/DestinationAirportRecordId/AlternateAirportRecordId`），不猜 ICAO 或填入机型、AIRAC、导航日志。来源 `ManualInput` / “手动输入”，不得作为 SimBrief 来源；未验证机场映射继续按既有安全规则降级。
- 两种预览仅能通过 `HostFlightPlanCoordinator.ReviewUnifiedPreview`（现有 ReviewPreview）→ `ActivatePreview` → `HostSessionWorkspace.ActivateFlightPlan` → `AtcSession.TryActivateFlightPlan`，原会话、呼号、预览版本、AIRAC/机模冲突等激活检查未放宽；跨窗口新预览版本严格大于当前活动版本。无会话确认仅保留草稿，编辑或失败读取使该页旧预览失效，过期读取/取消、错误目标/呼号或未明确确认均不激活；成功后消耗对应草稿，失败不覆盖原计划。活动计划只作上下文，导航身份未验证；无自动导航/转频，无真实许可/COM/位置数据。
- 新增 Core 31 用例：`UnifiedFlightPlanValidationTests`（17：目录名/ID、手动来源、起降同一、缺/非法机场/呼号/高度/航路、无目录、手动不得冒充 SimBrief）、`UnifiedSimBriefUsernameReadTests`（14：单次确认无授权、纯用户名、无网络/超时/HTTP/XML/缺字段、重复/冲突字段、非法导航日志和来源不冒充实读）。新增 Host.Core 5 用例 `HostUnifiedFlightPlanWorkspaceTests`：两页未绑会话草稿、真正会话确认、确认/重放门槛、失效/错呼号会话、失败不覆盖当前计划、跨协调器版本、独立页签与取消。Windows Core 筛选组纳入两组新用例。
- 首轮 [CI #113](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52561042861) 的 [Linux job 162628051381](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52561042861/job/162628051381) / [Windows job 162628052542](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52561042861/job/162628052542) 均 success（Core 1857/1857、Host.Core 496/496、Windows WPF 0/0）；最后以 #114 为准。
- 最终 GitHub Actions [Acceptance CI #114](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201)：[Linux acceptance / job 162631788231](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201/job/162631788231) 与 [Windows acceptance / job 162631787717](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201/job/162631787717) 均 success。Linux 全量 Core **1861/1861**、Host.Core **496/496**（均 0 失败、0 跳过）、Python 11/11、C++ 推出协议通过；Windows Host.Core **496/496**，38 组 Core 定向筛选合计 1162 次通过、1 次跳过、0 失败（组间可能有重叠，不作为独立测试总数），WPF Host Release **0 警告 0 错误**，C++ 推出协议、官方 SDK Bridge 原生编译与打包成功。执行环境没有 .NET SDK，未运行本地 .NET/WPF 测试；XAML XML 解析和 Git 差异检查不是构建/测试通过证据。
- 真实 SimBrief 网络/账号所有权、实际 Windows UI 操作、真实音频、MSFS 2024 与 COM 未验证；`LIVE_MSFS_VALIDATION=NOT_RUN`。不改地图、广播、ATIS、管制区划、账户或数据、PC_VERIFICATION，不引入 X-Plane 或其他平台；2-16 .flt 格式研究阻塞状态不变，无 2-17。统计不变：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44。等待主控验收。
- 主控补充（2026-12-30）：经用户批准新增电脑验证任务 **PC-22（飞行计划统一入口）**，覆盖真实 SimBrief 用户名读取、手动输入、无会话待用草稿、确认绑定当前会话与失败不覆盖原计划；电脑验证条目为 22 项，当前 **3/22 已验证、5 项可开始**（PC-01、PC-03、PC-04、PC-20、PC-22）。PC-22 尚未实测；本次仅更新电脑验证清单、测试指南与当前统计，不改变代码、开发统计和完整产品验收（0/44），历史条目中的 3/21 保留当时数值。

## 2026-12-30 · 电脑端 PC-01/PC-03/PC-04 复测与机场清单解码修复

- 用户授权按顺序继续电脑验证；电脑端回传 `summary(6).md`、`summary(7).md`、`summary(8).md`，证据目录为 `C:\PC-evidence\PC-01-20261230\`、`PC-03-20261230\`、`PC-04-20261230\`。电脑验证仍 **3/22**，完整产品验收 0/44；开发统计不变：44 模块 17/26/1/0、140 项 71/67/1/1。
- PC-01 第二次复测仍失败：CI 52562118201 的新 Bridge（438,784 字节，SHA-256 `6FFD21E4A5316E83884FB20920C915FFE002CD282BDC17C48A604885FB141B98`）在 MSFS 1.9.37.0 下仍 74 个清单包全部 `rejectedPackets=74`、`sdk_timeout`，未收到任何行，脚本报 `Incomplete inventory packets.`；说明 `27253a0` 的 36/40/41 步长仍不匹配实际 payload。
- PC-03 首次部分验证：COM 读取、驾驶舱手调、地面/暂停/同频/非法步进拒绝、飞行中 118.025 接受并回读通过；缺第二台机模/飞机与 8.33/25 kHz 边界，未通过。PC-04 首次部分验证：`--airport-facility ZBAA` 返回 complete，1,920,204 字节，3 跑道/5009 节点/6524 路径/384 机位/106 廊桥计数一致；未在 ZBAA 场景目视对照、未核地景来源与可见性，廊桥 `parkingSpot` 语义 40 条不确定，未通过。
- 修复提交 `6b5a10c`（`[windows-test] fix airport inventory row geometry detection and diagnostics`）：`sdk/inventory.hpp` 新增 `packetWithGeometry`/`Geometry` 与 `rowLeading()`，`decodeAirportInventoryRow` 支持 12/16 字节双精度起始偏移；`sdk/bridge.cpp` 的 `inventoryPacket` 按实际 payload 自适应识别行起始偏移（0–8）、步长（32–64）和尾部填充（≤8），对行字段做可用性评分；全部失败时输出最多 5 条 `airportInventoryRejected`（entryNumber/outOf/rows/payloadBytes/前 64 字节 hex），便于下一轮定位。`sdk/inventory_test.cpp` 新增自适应几何与 8 字节对齐行解码断言并通过本地 g++ 测试。
- CI 运行 [52613607126](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52613607126)：Linux job 162809860011、Windows job 162809860427 均 success，`windows-native-evidence` artifact id `18184616716`（107,452,451 字节）。下一步：CI 成功后取新 `windows-native-evidence` Bridge 再测 PC-01；若仍失败用 `airportInventoryRejected` 诊断定位实际 payload。PC-03 补第二机模；PC-04 需进 ZBAA 场景对照。PC-01/03/04 仍为未通过/部分验证，不得勾选。


## 2026-12-30 · PC-22 飞行计划统一入口用户实测验收补录

- 用户确认 PC-22 已通过并明确要求补录；此前真实 SimBrief 读取、本人确认门槛、未绑定草稿、手动计划、目标会话激活以及非法高度 60001 ft 拒绝且旧计划保持的截图见对话证据。草稿恢复修复 `ffcdb12`，CI [#117](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52617461016) Linux/Windows 均 success；用户确认关闭重开复测通过。未直接读取本机 summary.md、修复版构建标识/哈希或 Windows 具体版本，不补造。详见 [PC-22 验证记录](PC_VERIFICATION.md#pc-22-电脑验证记录2026-12-30通过)。
- 当前电脑验证 **4/22**：PC-19、PC-15、PC-02、PC-22 已通过；不需要重复本轮 PC-22。后续继续 PC-01 → PC-03 → PC-04 → PC-20，PC-01 仍未通过，注意 main `335f375` 的大陆候选扫描不是完整账本核验。
- 此次仅补录 PC-22 证据和统计（历史记录不改写）；44 模块 17/26/1/0、140 项 71/67/1/1、完整产品验收 0/44 不变，不声称真实 MSFS/COM、导航身份或语音已经通过。

### PC-01 离线身份入口交接（2026-12-30）

实际原始证据：全球清单 84271 条、74/74 包、0 拒绝/无效；候选设施 528/528 complete。原始 inventory SHA-256 `E3D899FAE760608409C8882224BFACB269B75D40892C3C745C3874BF849F2CEB`，summary SHA-256 `1A59DEB3F822C3E35F9EE50559B3051CDACEE93691988EAC2AF1EA9ACBFBBE6A`（大小写不影响哈希意义）。独立数据审计按首批固定来源得到 9 条符合规则、3 条 Region 冲突（ZUUU/ZUTF/ZUGY）、1 条 SDK 名称冲突（ZYCC）。本次不上传原始扫描数据、不修改正式账本、不标记 PC-01 通过；运行新的 `apply-mainland-identities` 生成独立账本，CI 和真实导入运行后再记录结果。没有完成全部 270 个身份，也没有验证地景目视覆盖。


### PC-01 首批真实账本已生成（2026-12-30）

前述 C# 实际运行已完成：基于 `a3bc019` 的 [Linux CLI 产物](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52632925301)，对用户上传的两个真实原始文件执行独立导入。9/270 身份核验，261 待处理（ZUUU/ZUTF/ZUGY Region、ZYCC 名称冲突均待处理），0 地景核验。实际 CLI 报告、Schema、同证据重复导入字节一致、篡改拒绝均通过。账本 SHA-256 `09ACE2CE81690F182B205A508E22360117E35A79CD96F82948B59A8D5E1FBC51`，独立交付用户，不覆盖内置账本及既有 Windows 审核。本体 CI #121 Linux/Windows success，Core 1874、Host.Core 496 均 0 失败，WPF 0 警告/0 错误；PC-01 仍待完整验收、电脑验证 4/22。下一轮继续补充独立来源身份，不把 528 候选当成 270 个正式映射。

## 2026-12-30 · PC-01 机场映射第二批参考录入（逐机场来源/版本，离线）

- 基线 `644c028`，仅 main。`MainlandScopedAirportMapping.Reference` 增加逐条 `Source`/`Edition`：既有 13 条保持 ICAO APAC ANP Volume I June 2026 来源（旧账本 9 条已核验条目校验不变）；新增 59 条候选参考录入（42 条 ICAO 2024-06-25 “Aerodromes to be listed in Asia Pacific Air Navigation Plan”、17 条 APAC ANP Volume I 2020-12 修订 Table AOP I-1 China），参考表共 72 条。证据写入与 `IsValidAudit` 均按该机场自己的来源/版本校验，空值或篡改来源/版本 fail-closed（证据摘要同时覆盖）；`data/msfs-airport-mapping.schema.json` 的 `referenceSource`/`referenceEdition` 由单一 const 改为三来源/三版本枚举。
- 59 条已逐条核对：目录 ID/中文名一致、ICAO 唯一、SDK Region 等于 ICAO 前缀、SDK 精确名称（含 ZJQH 尾随空格、ZSYA/ZGDY/ZWSH 别名）按交接证据固定。冲突与版本错配机场未录入：ZBLA/ZULS/ZUCK/ZUXC（Region 冲突）、ZSYT（SDK 旧莱山位置）、ZSOF/ZPPP/ZSQD（旧资料版本错配）、ZHES/ZSGZ/ZUZY（无 SDK 候选根）；既有 ZUUU/ZUTF/ZUGY/ZYCC 冲突保持待处理，未改 Region/名称/坐标凑数。
- 本地 Linux 测试：Core 全量 1878 通过、1 跳过、0 失败（新增 5 用例：72 条构成与冲突排除、2024/2021/June 2026 三来源各自核验与 JSON 往返兼容、来源/版本篡改与空值拒绝）；Host.Core 全量 496/496。本环境沙箱拦截回环 TCP，vstest 无法连接 testhost，测试以进程内 MSTest 运行器执行同一批测试程序集；WPF 无法在 Linux 构建，留待推送后 CI 的 Windows 作业验证。
- 边界：本轮只是参考表与校验代码的离线准备。正式账本生成需 Windows 原始扫描文件（inventory/summary）重跑 `apply-mainland-identities`，本环境没有该文件，未生成新独立账本，内置基线与既有账本未覆盖。当前正式核验仍为 9/270；59 条录入后预计上限 68/270，须以真实扫描重跑结果为准。离线核验不等于 PC-01 实机通过，电脑验证保持 4/22，完整产品验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。剩余 187 个未覆盖机场待后续官方来源。


## 2026-12-30 · PC-01 剩余 187 机场结构化待处理登记（离线）

- 基线 `d385a53`，仅 main，未推送。新增 `data/pc01-uncovered-airport-candidates.json`：270 条目录减去 72 条参考、11 条排除冲突后的剩余 187 条逐条登记（`airportRecordId`/`catalogName`/`status`/`icao`/`sdkName`/`source`/`edition`），文件头含 `schemaVersion`/`generatedFrom`/`counts`/`nextStep`。本轮新增录入 `MainlandScopedAirportMapping.References` 0 条，累计参考仍 72 条；187 条均无 SDK 名称证据，`sdkName` 一律为 null，未猜测、未录入 References。
- 分类：4 条 `official-icao-pending-sdk-name`——CN-APT-0081 大同云冈国际机场 ZBDT、CN-APT-0242 二连浩特赛乌素国际机场 ZBER、CN-APT-0053 运城盐湖国际机场 ZBYC、CN-APT-0212 鄂州花湖国际机场 ZHEC，来源为 CAAC AIP CHINA AD 1.3 机场索引 2025-9-1 版（EFF2510011600，CAAC 发布，公开镜像 PDF 链接记在 JSON 的 `source` 字段）；183 条 `pending-official-icao-and-sdk-name`，`icao`/`source`/`edition` 均为 null（不在 AD 1.3：国内机场在 NAIP，无公开官方全量四字代码表；民航局运输机场名录只有名称无代码；GB/T 44379-2024 只有 IATA 三字码）。交接官方材料（2024 ICAO 表、2021 AOP I-1、2025 示例表、AP30-35 附录）均不覆盖这 187 个。
- 新增 Core 测试 2 用例（`MainlandScopedAirportMappingTests.UncoveredCandidates_*`，测试工程同步把该 JSON 复制到输出 `data/`）：恰 187 条且 ID 唯一、与 `data/airport-catalog.json` 名称一致、与 72 条参考及 11 条排除冲突 ID 无交集、72+187+11=270 与目录全集相等、4 条官方 ICAO 精确值与来源/版本、其余 `icao`/`sdkName` 为 null。本地 Linux 测试：Core 全量 1880 通过、1 跳过、0 失败；Host.Core 全量 496/496。本环境沙箱拦截回环 TCP，vstest 无法连接 testhost，测试以进程内 MSTest 运行器执行同一批测试程序集（子进程夹具需 `DOTNET_ROOT` 指向本机 SDK）；WPF 无法在 Linux 构建，留待推送后 CI 的 Windows 作业验证。
- 边界：本轮只是待处理登记，不生成账本、不改内置基线。正式核验仍为 9/270，PC-01 未通过，电脑验证保持 4/22，完整产品验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。下一步：Windows 侧导出 528 候选根的 `icao`/`name64`/`region`/`lat`/`lon` 清单后批量匹配（4 条核对 SDK 精确名称与 Region，183 条先取得官方 ICAO 来源再核对 SDK 名称）；证据齐全前不录入 References。

## 2026-12-30 · PC-01 68/270 账本核对与 528 根匹配 187 机场（离线，未通过）

- 账本核对：Windows 侧在 main `a5c0a3c` 用原始 inventory/summary 重跑 `apply-mainland-identities` 生成独立账本 `source-identity-ledger-a5c0a3c-20261230.json`（342,966 字节，SHA-256 `3DF5E514770C56FAB409F439E2CBC35D071E0F2BD5126E6751DC454025447EE8`，原始扫描数据未上传仓库）。逐条核对：68 verified、202 pending，与 72 条参考一致——68 条已核验的 ICAO 与参考表逐条相同，剩余 4 条即 REGION_CONFLICT ZUGY/ZUUU/ZUTF（SDK Region=ZP）与 SDK_NAME_CONFLICT ZYCC（SDK 旧名大房身机场）。正式核验由 9/270 更新为 **68/270**，剩余 202；未覆盖内置基线，PC-01 未通过。
- 528 根匹配：用导出的 528 个 SDK 候选根（`msfs-mainland-528-roots.jsonl` SHA-256 `A64769958CF8839929FE20A4C5282CE725ED799B3BFEABE2E85CF4C3A16C2863`）批量匹配 187 条未覆盖机场。目录无坐标字段，只做名称/ICAO/Region 交叉。4 条已有 CAAC AIP CHINA AD 1.3 官方 ICAO 中，ZBDT 大同云冈（SDK 名云冈机场）、ZBER 二连浩特赛乌素（SDK 名二连浩特赛乌苏国际机场）、ZBYC 运城盐湖（SDK 名运城关公机场）在 528 根中有唯一根且 Region 与 ICAO 前缀一致，已录入 `MainlandScopedAirportMapping.References`（新增 CAAC AD 1.3 来源/版本常量，Schema 枚举同步），参考表 72→75 条；ZHEC 鄂州花湖国际机场在 528 根中无根记录，保持待处理。
- 183 条无官方 ICAO 来源不录入：现有规则要求 `curated-official-identity-reference`，MSFS SDK 扫描是设施证据、不是官方身份表，不得冒标官方来源降低标准。其中 50 条与 SDK 根 name64 精确同名且唯一、Region 与候选 ICAO 前缀一致，登记为 `sdk-exact-name-match-pending-official-icao` 并记录 `sdkCandidate`（icao/name/region/lat/lon），官方 `icao`/`source`/`edition` 仍为 null；133 条无精确同名根（别名/旧名/英文名/新机场未建模均未猜测）。登记文件更新为 184 条：1 条 `official-icao-no-sdk-root`（ZHEC）+ 50 + 133，75 参考 + 184 登记 + 11 排除 = 270。
- 测试：参考表 75 条构成（13 June 2026 + 42 2024 + 17 2021 + 3 CAAC AD 1.3）、CAAC 来源机场核验与 JSON 往返、184 条登记分类与 sdkCandidate 唯一性/不与参考重叠、75+184+11=270 分区。本地 Linux：Core 全量 1881 通过、1 不确定（权限环境 Assert.Inconclusive）、0 失败；Host.Core 496/496。沙箱拦截回环 TCP，vstest 无法连接 testhost，以进程内 MSTest 运行器执行同一批测试程序集；WPF 留待推送后 CI Windows 作业。
- 边界与下一步：3 条新录入尚未经真实扫描重跑，正式核验仍为 68/270（预计上限 71/270 以 Windows 重跑新账本为准），剩余 202，PC-01 未通过，电脑验证 4/22，完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。50 条 sdkCandidate 需官方 ICAO 身份来源（NAIP 或民航管理部门/机场运营方官方表）才能录入；133 条另需 SDK 别名证据；ZHEC 需 SDK 出现根记录。本地提交，未推送。

## 2026-12-30 · PC-01 71/270 账本确认、50 条官方来源批量查与 133 条别名匹配（离线，未通过）

- 账本确认：Windows 侧在 main `d9850a7` 用原始 inventory/summary（SHA 未变）重跑 `apply-mainland-identities`，独立账本 `source-identity-ledger-d9850a7-20261230.json`（351,043 字节，SHA-256 `75F05E6864E3766D24746FE9D620F37E1DC911A597C066B91B0607D5E4ABC486`，原始扫描数据未上传仓库）。正式核验 **71/270**（新增通过 ZBYC 运城、ZBDT 大同云冈、ZBER 二连浩特），199 待处理；冲突 4 条不变（REGION_CONFLICT ZUGY/ZUUU/ZUTF、SDK_NAME_CONFLICT ZYCC）；未覆盖内置基线，PC-01 未通过。
- 50 条精确同名 sdkCandidate 官方来源批量查：录入 0 条。已查且不覆盖国内机场的官方来源——CAAC AIP CHINA AD 1.3（2025-9-1，EFF2510011600）只列国际机场；NAIP 国内航空资料汇编为非公开资料；ICAO Doc 7910 Location Indicators 为付费出版物、无公开全量表；ICAO APAC ANP/AOP 表（2024/2021/June 2026）不覆盖国内机场；民航局/空管局站内与机场集团官网未见批量四字代码表。非官方列表（维基等）不作录入依据。登记文件逐条 `officialSourceSearch` 注明已查来源；其中吐鲁番交河 SDK 代码 ZWTP（非官方列表作 ZWTL）、佛山沙堤 ZLUU（非官方列表作 ZGFS 且 Region ZL 与广东分区不符）标记疑似非官方 SDK 代码，未核实前不录入。
- 133 条无精确同名别名匹配：用 528 根做去“国际/机场”后缀互为包含（城市名/专名别名）与英文名唯一匹配，新登记 41 条 `sdk-alias-match-pending-official-icao`（含十堰武当山 ZHSY 英文名、日喀则和平 ZURK 英文名），逐条 `matchMethod` 注明匹配方式；阿拉善右旗巴丹吉林→吉林机场为包含假阳性已排除，多候选/歧义未登记。剩余 92 条仍无 SDK 候选。别名登记仅为 SDK 设施证据，官方 `icao`/`source`/`edition` 仍为 null，不录入 References。登记文件现 184 条：1 条 ZHEC 无根 + 50 精确同名 + 41 别名 + 92 待处理，75 参考 + 184 登记 + 11 排除 = 270。
- 测试：登记分类更新（184 条构成、41 别名候选唯一且不与参考重叠、50 精确同名逐条已查来源注明、75+184+11=270 分区）。本地 Linux 进程内 MSTest 运行器：Core 1563 通过、1 不确定（权限环境 Assert.Inconclusive）、0 失败；Host.Core 485 通过、0 失败（运行器 DataRow 展开计数与 vstest 口径不同，CI 以 vstest 全量为准）。沙箱拦截回环 TCP，vstest 无法连接 testhost，以进程内 MSTest 运行器执行同一批测试程序集；WPF 留待推送后 CI Windows 作业。
- 边界与下一步：正式核验 71/270，剩余 199，PC-01 未通过，电脑验证 4/22，完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。50+41 条候选需官方 ICAO 身份来源（NAIP 或民航管理部门/机场运营方官方表，公开渠道暂未找到）才能录入；92 条另需 SDK 名称证据；ZHEC 需 SDK 出现根记录。本地提交，未推送。

## 2026-12-30 · PC-03 第二机模实机验收通过

- PC-03：用户实测 MSFS 自带 737 MAX 8，交付 Host `ffcdb12` / Bridge `96eb471`（补本机 SDK SimConnect.dll 后连接）。COM1/2 主备频率与驾驶舱一致；8.33 kHz 118.005 与 25 kHz 上界 136.975 精确回读；飞行中手调 136.975→118.025 明确显示人工确认；Host 主动调谐 118.050 获接受（id 1、代次 1）且驾驶舱/Host 回读一致。结合此前 A321 的读写及拒绝路径实测，PC-03 通过。
- 证据为用户回传的实机截图；详细记录及截图文件名见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。未独立读取本轮 Windows 环境版本/二进制哈希或本机 summary.md；未修改源码、机场数据或其他任务结论，未重新跑 CI；完整自动移交、全局热键、8.33 写入未验。
- 当前电脑验证 **5/22**，已通过 PC-19、PC-15、PC-02、PC-22、PC-03；仍可开始 PC-01、PC-04、PC-20。PC-01 由 Muse 继续，下一项 PC-04 场景目视核对；开发统计 44 模块 17/26/1/0、140 项 71/67/1/1、完整产品验收 0/44、`LIVE_MSFS_VALIDATION=NOT_RUN` 保持不变。

## 2026-12-30 · PC-01 方案 A 模拟器身份核验机制（离线实现，未通过）

- 规则调整（lin 指令）：恢复项目最初方案 A，以 MSFS 2024 游戏内实际机场设施为运行基础、自建空管体系，现实民航官方 ICAO 资料不再是模拟器机场绑定的强制前置条件；停止大规模搜索官方代码表。现有 71 条官方身份核验成果保留，4 条官方轨冲突（ZUGY/ZUUU/ZUTF Region 冲突、ZYCC SDK 旧名）不变。
- 身份区分：账本证据新增 `identityKind`（`official-identity` / `simulator-facility-identity`）与 `simulatorIdentityEvidence`，账本新增派生计数 `officialIdentityVerifiedCount` / `simulatorIdentityVerifiedCount`；Schema 同步。旧账本（无 identityKind、旧证据摘要）仍可加载校验，计数加载时重算；模拟器条目证据摘要覆盖新字段，篡改 fail-closed。模拟器身份不宣称游戏标识等于官方 ICAO 代码。
- 新机制 `SimulatorFacilityIdentityMapping`（规则 `simulator-facility-identity-v1`）与官方阶段共用同一严格扫描解析（完整全球清单、候选范围、原始 SHA 绑定、设施结果完整、坐标一致）。绑定条件：精确同名唯一或 41 条固化别名表、Region 等于标识前缀、标识为 Z 开头四字母、无明确国别冲突、设施至少一条跑道、证据摘要绑定。官方参考机场不被模拟器阶段触碰。
- 离线分类（528 根清单复算，设施完整性/国别以 Windows 重跑为准）：官方轨 75（71 已核验 + 4 冲突）；模拟器可绑定预计 92（精确同名 51，含 ZSOF 合肥新桥；别名 41）；冲突 7（ZBLA/ZULS/ZUCK/ZUXC Region 冲突，ZSYT 莱山/ZPPP 巫家坝/ZSQD 流亭为旧机场设施），逐条保留原始 SDK 数据记 ambiguous；不可用 96（92 无候选 + ZHEC/ZHES/ZSGZ/ZUZY 无 SDK 根），明确记录 unavailable 不虚报覆盖。预计上限已核验 163/270、冲突 11、不可用 96，实际以重跑为准。
- CLI 新增 `apply-simulator-identities`：先官方阶段再模拟器阶段，一次生成独立账本，不覆盖基线/已有账本。Host 导入校验、当前机场自动识别、目的地解析均只接受 verified 条目，模拟器身份绑定后可被识别/解析，ambiguous/unavailable 永不猜测。覆盖报告分列官方/模拟器核验数。
- 测试：Core 1568 通过、1 不确定、0 失败；Host.Core 485 通过、0 失败（进程内 MSTest 运行器，沙箱回环限制，CI 以 vstest 全量为准）。新增 5 用例覆盖分类、Region/无跑道冲突、篡改拒绝、旧账本兼容、别名/冲突表唯一性。
- 边界：本机无原始扫描文件，未生成新账本；账本重跑、Host 实际导入与当前机场识别实机验证待 Windows 侧 DeepSeek 执行。PC-01 未通过，不预填通过；电脑验证 5/22（PC-03 已通过，保留 GPT 记录 `0d1f9c3`），完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-30 · PC-01 方案 A 实机重跑实际结果（161/270，未通过）

- 账本重跑：Windows 侧（DeepSeek）在 main `e0a7016` 用原始 inventory/summary（SHA 未变）运行 `apply-simulator-identities`，生成独立账本 `source-identity-ledger-e0a7016-20261230.json`（753,971 字节，SHA-256 `7787922610B8C07BA397651B71E9AC8717762F8E6FBB1E15C7D4BF896FC66427`，原始扫描数据未上传仓库，未覆盖内置基线）。账本状态 `mapping-review-required`。
- 实际分类：已核验 **161/270**（官方身份 71 + 模拟器设施身份 90）；官方待处理 4（ZYCC 长春龙嘉 SDK 旧名、ZUGY 贵阳龙洞堡/ZUUU 成都双流/ZUTF 成都天府 Region 冲突）；冲突/歧义 9（安阳红旗渠坐标冲突、昆明长水/青岛胶东/烟台蓬莱旧设施名、拉萨贡嘎/重庆江北/呼伦贝尔海拉尔/西昌青山 Region 冲突、十堰武当山设施无跑道），均不绑定、保留原始 SDK 数据；不可用 96，明确记录不虚报覆盖。161+4+9+96=270。
- 与离线预计差异：预计上限 163/270，实际 161，少 2 条——安阳红旗渠（坐标冲突）与十堰武当山（设施无跑道）在真实扫描证据下记 ambiguous，未强制匹配。
- Host 实机验证：新账本已导入实际用户账本路径 `%LOCALAPPDATA%\ChineseAiAtcPro\msfs-airport-mapping.json`，`LoadActive` 计数 270/161/71/90/4/9/96 与账本一致；当前机场自动识别 161/161 正确，真实遥测样本识别 ZBAA 北京首都国际机场（CN-APT-0017）距离 0.52 NM，模拟器身份样本 ZSOF 合肥新桥识别正确；目的地解析 161/161 正确；负样例 12/12 拒绝（ZUUU/ZUTF/ZUGY/ZYCC/ZPPP/ZSQD/ZSYT/ZULS/ZUCK/ZBLA/ZUXC/ZZZZ 均返回 null）。
- 边界：Host WPF 界面截图未取得（UI 控制审批超时，验证基于实际发布 Host 二进制生产 API 与真实用户账本路径）；地景目视核验仍为 0。PC-01 仍未通过，不预填通过；电脑验证 5/22 不变，完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。

- 边界：Host WPF 界面截图未取得（UI 控制审批超时，验证基于实际发布 Host 二进制生产 API 与真实用户账本路径）；地景目视核验仍为 0。PC-01 仍未通过，不预填通过；电脑验证 6/22（恢复 PC-04 已验记录），完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-30 · PC-01 完成审核：13 条冲突逐条结论与审核绑定（离线完成，未通过）

- Region 语义证据：528 根清单统计 521/528 的 Region 等于标识前缀；仅 7 条例外——6 条 ZU 标识 Region=ZP（成都双流/天府、贵阳、重庆、拉萨、西昌，均西南地区，ZP 为昆明情报区一带）与 ZBLA Region=ZY（海拉尔地理属东北）。结论：Region 是地理/地景区域字段，不是身份键；逐机场审核后保留原始 SDK Region 原值绑定模拟器身份，不改数据、不宣称官方身份。
- 审核绑定 10 条（固化 `ReviewedBindings` 表，matchBasis=`reviewed-conflict-binding`，证据摘要绑定、Region/名称与审核表不符 fail-closed、篡改拒绝）：Region 地理区域 7 条 ZBLA 呼伦贝尔海拉尔、ZULS 拉萨贡嘎、ZUCK 重庆江北、ZUXC 西昌青山、ZUGY 贵阳龙洞堡、ZUUU 成都双流、ZUTF 成都天府；新机场址旧名称 3 条——ZYCC 设施坐标 43.998/125.688 与长春龙嘉一致（大房身为旧名）、ZPPP 25.105/102.942 与昆明长水一致（巫家坝旧址在 102.74 一带）、ZSQD 36.362/120.088 与青岛胶东一致（流亭旧名）。其中 ZUGY/ZUUU/ZUTF/ZYCC 为官方轨冲突，审核绑定只绑模拟器身份，官方身份仍未核验、不覆盖官方成果。
- 保持不绑定 3 条：安阳红旗渠 ZHAY 设施坐标 36.134/114.340 为旧安阳殷都机场，红旗渠机场（ZHQQ，2023 年启用）在 35.871/114.462，不同机场址；烟台蓬莱 ZSYT 设施为莱山旧址，与蓬莱机场不同址；十堰武当山 ZHSY 设施在武当山机场址但扫描跑道数为 0，设施不完整不能绑定。别名表由 41 条修正为 39 条，安阳/十堰移入冲突表。
- 不可用 96 条逐条复核：92 条候选扫描无模拟器设施候选 + 4 条有官方 ICAO 无 SDK 根（ZHEC 鄂州花湖、ZHES 恩施许家坪、ZSGZ 赣州黄金、ZUZY 遵义新舟）；528 根中无同名设施，明确记 unavailable，不虚报覆盖。按地区分布：西南 25、中南 16、华东 13、新疆 11、华北 10、东北 9、西北 9（登记内 93 条口径）加排除 3 条。
- 预计分类（Windows 重跑为准）：已核验 171/270（官方 71 + 模拟器 100）、冲突/歧义 3、不可用 96，合计 270，pending 清零。270 个机场全部分类有据：绑定有证据摘要，冲突/不可用逐条记录原因。
- PC-01 验收口径：270 全部分类有据 + 绑定机场 Host 导入/自动识别/目的地解析实机验证 + 冲突/不可用明确记录 + 地景目视抽查 + WPF 界面截图。离线部分已完成；实机剩余项（DeepSeek 清单）：①拉新 main 用原始 inventory/summary 重跑 `apply-simulator-identities` 生成独立账本并报告实际分类（预计 171/3/96）；②Host 导入新账本，171 机场自动识别与目的地解析全量验证，负样例（ZHAY/ZHSY/ZSYT/ZZZZ）拒绝；③地景目视抽查（至少含审核绑定 10 条中的成都天府、昆明长水、青岛胶东、长春龙嘉与不可用样本）；④Host WPF 界面截图。以上完成前 PC-01 不通过，不预填通过；电脑验证 5/22，完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 测试：Core 1887 通过、1 跳过、0 失败；Host.Core 496/496（进程内 MSTest 运行器，沙箱回环限制，CI 以 vstest 全量为准，WPF 待 CI Windows 作业）。新增审核绑定用例（Region 不符拒绝、绑定后篡改 Region 审计拒绝）。

## 2026-12-30 · PC-04 ZBAA 默认地景目视复测通过

- PC-04 首次 SDK ZBAA 设施读取结果 complete：3 跑道、5009 滑行节点、6524 滑行路径、384 机位、106 廊桥记录。用户随后进入 ZBAA 并确认默认地景，三张实机截图可见三条平行跑道、滑行网络、机坪、远机位、廊桥及机场名称标记，完成单机场抽样目视核对。PC-04 在该范围通过。
- 证据及细节见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。40 条廊桥/机位关联保持未知；未逐个核对全部设施、未独立读取地景包 ID 或本机 summary.md，不声明第三方地景兼容或机场映射全覆盖。仅补录文档，未改源码、机场数据或其他结论，未重跑 CI。
- 当前电脑验证 **6/22**（PC-19、PC-15、PC-02、PC-22、PC-03、PC-04）。PC-01 仍由 Muse 处理；PC-05 按顺序为下一项，但只有离线地图可先测，完整滑行路线/绿色箭头/HUD 等须继续开发；PC-20 有真实端点与凭据时可独立验证。当前可开始 2 项（PC-01、PC-20）；开发统计 44 模块 17/26/1/0、140 项 71/67/1/1、完整产品验收 0/44、`LIVE_MSFS_VALIDATION=NOT_RUN` 不变。

## 2026-12-30 · PC-05 ZBAA 2D/3D 地面图实机部分验证

- PC-05 部分实测：用户原始 ZBAA 设施扫描经转换导入现有 2D/3D 地面图，1885 可绘几何（跑道 3、路径组合 1498 对应 5378 原始 type=4 边、机位 384），2D 本机投影/适配及缩放、3D 自动回退/生成/缩放与视角变化得到截图证据。机坪无原始多边形正确告警；原扫描没有采集 UTC，归档读取时间非实时采集。
- 问题与待测：2D 标签严重重叠、初次适配裁切但手动适配恢复，3D 本机因未连接或无新鲜遥测未显示，原因未定位；真实滑行路线、绿色箭头、HUD 和等待/转弯提示等仍待开发及验证。PC-05 不勾选，详细证据、文件哈希及转换边界见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- `e0a7016` 中 PC-04 旧文档覆盖了已提交的 `79ee05a` 复测记录，本次恢复该记录及当前统计，保留 PC-01 方案 A 模拟器身份实现和全部相关记录、不修改代码/数据。电脑验证仍 **6/22**（PC-19、PC-15、PC-02、PC-22、PC-03、PC-04），当前可开始 PC-01（Muse）/PC-20（真实端点）；PC-05 完整验收等待剩余开发，开发统计和完整产品验收 0/44 不变。本次未重新运行 CI。

## 2026-12-30 · PC-06 复诵与转频设置实机部分验证

- PC-06 部分实测：自动复诵/自动转频设置保存，手动点击/手动转频模式关闭重开保留，按键复诵/自动转频选项及窗口内 F9 无待复诵指令时拒绝、播报未开始。未验证有真实待复诵指令时的三种成功复诵、全局快捷键、原频道复诵后自动 COM 调谐/活动频率确认与换席，未验证失败保留原席或并席组；完整 PC-06 不勾选。
- 连接体验问题：重启 Host 后 Bridge 路径空白、一键连接要求手动输入已有 Bridge exe 绝对路径（Host 预览包与 Bridge 分离）；后续进入复诵窗口。复诵窗口曾显示“Bridge 进程已变化，旧通话与播报已取消”，原因未定位，不判定已发生意外重启。待修复自动发现/有效配置记忆、合规一体化交付及连接状态反馈。
- 仅补录文档，未修改源码、机场账本或其他验收结论，未重跑 CI。电脑验证仍 6/22，完整产品验收 0/44；PC-01 由 Muse 继续负责。 证据见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-30 · PC-07 真实 SimBrief 计划与区调预览部分验证

- PC-07 部分实测：正式项目频率计划 0.6.0 加载，空计划拒绝放行；真实 SimBrief 计划 ZBAA→ZGGG、备降 ZGSZ、巡航 36100 ft、38 个 OFP 导航日志点读取成功，呼号 N261SB 与本机 N7378B 不一致时拒绝且当前计划不变；重生成呼号匹配的计划后 sim:user 显示活动计划 #2，手动重选本机会话后航线预览正确读取计划，缺审核航线包时拒绝放行。
- 联动缺陷：计划已激活后首次打开路线预览仍报无计划；重新选中 sim:user 后恢复。代码路径中 HostSessionWorkspace.Refresh 清空重建会话集合，MainWindow.RoutePreviewButton_Click 依赖 SessionGrid.SelectedItem；可能导致选择丢失，需保留同一会话选择并防止跨会话误绑定。当前计划放行仍需人工提供项目机场编号、导航版本、进离场席位、审核包及 SHA-256，未实现自动确定逐段 ACC 和频点/真实导航身份校验。
- PC-07 未通过完整项；实际 SID/STAR、AIRAC 兼容、逐段区调、审核通过的放行与改航、FMS/COM 实际执行均待验证。只补录文档，未修改源码/机场映射数据、未重跑 CI；电脑验证仍 6/22，完整产品验收 0/44。 主分支 3762987 的文档再次覆盖 5e758f0 中 PC-04/05/06 历史证据及计数；本次恢复完整已验记录，保留 PC-01 新分类和实际 161/270 报告（预计 171/270 仍待新账本重跑），PC-01 不勾选。 详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-30 · 全面接管首批：同步远程与连接/会话缺陷修复（离线，未实机验证）

- 基线同步：远程 main `52fe1d0`（GPT PC-04/05/06/07 部分验证记录）与本地 PC-01 分类合并，合并提交 `7c730f0`；五份文档并集保留双方记录，电脑验证 **6/22**（PC-02/03/04/15/19/22 通过，PC-05/06/07 部分验证）不回退，部分验证不标完整通过。
- 修复②连接路径记忆与状态反馈：新增 `HostBridgeConnectionSettingsStore`，上次有效 Bridge 路径与初始席位持久化到 `%LOCALAPPDATA%\ChineseAiAtcPro\bridge-connection.json`，重启 Host 自动恢复；失效路径自动清空不假装可连；浏览选择与成功连接时保存。
- 修复①一键连接（离线部分）：无记忆路径时自动发现 Host 同目录或 `bridge/` 子目录的 `ChineseAiAtcBridge.exe` 并预填，统一打包后可一键连接；不猜测其他位置。打包产物本身与合法依赖清单待 Windows 侧组装验证。
- 修复③飞行计划激活后会话选择丢失：`HostSessionWorkspace.Refresh` 改为原地对账（不再 Clear 重建），未变更摘要保留实例身份；统一飞行计划窗口关闭后恢复同一航空器选择；路线预览在仅一个会话时自动选中。PC-07 记录的“计划已激活仍报无计划、手动重选恢复”待实机复测，不预填通过。
- 未完成：④机场编号/区调/导航/审核材料全自动、⑤自动复诵/转频/滑行/地图完善、PC-05 滑行路线/绿色箭头/HUD、PC-06 真实复诵与自动转频、PC-07 自动区调与完整放行、PC-08 机模兼容、PC-09 起按清单，均为后续批次。
- PC-01 DeepSeek 实机清单：①拉最新 main 用原始 inventory/summary 重跑 `apply-simulator-identities` 生成独立账本，报告实际分类（预计 171 已核验/3 冲突/96 不可用）；②Host 导入新账本，171 机场自动识别与目的地解析全量验证，负样例 ZHAY/ZHSY/ZSYT/ZZZZ 拒绝；③地景目视抽查（含审核绑定样本成都天府、昆明长水、青岛胶东、长春龙嘉与不可用样本）；④Host WPF 界面截图。完成前 PC-01 不通过。
- 测试：Core 1569 通过、1 不确定、0 失败；Host.Core 490 通过、0 失败（进程内 MSTest 运行器，沙箱回环限制，DataRow 展开口径与 vstest 不同，CI 以 vstest 全量为准；WPF 待 CI Windows 作业）。新增 5 用例：路径记忆/失效清空/非法路径拒绝/同目录与子目录自动发现/会话刷新保身份。

## 2026-12-30 · 测试计数核实、自动材料与 PC-01 270 标准方案（离线，未实机验证）

- 测试计数减少原因已核实为运行器口径、非代码/测试丢失：合并前 `6c09b66`、远程 `52fe1d0`、合并 `7c730f0` 三处测试源完全一致（Core 142 文件、151 类、1465 个 `TestMethod` + 40 个 `DataTestMethod` + 443 条 `DataRow`；Host.Core 79 文件、77 类、468 + 5 + 31）。反射展开用例 Core **1888**（1887 通过 + 1 不确定）、Host.Core **496**；上批所用窄口径运行器只识别 `TestMethodAttribute`、漏掉 `DataTestMethod` 的 318/11 条 DataRow 展开，故报 1569+1 与 485（加首批新增 5 = 490）。本批用完整口径运行器复跑：Core **1887 通过、1 不确定、0 失败**，Host.Core **505 通过、0 失败**（496 + 首批 5 + 本批 4）。vstest 本机仍因沙箱回环拦截 testhost 连接超时中止（90 秒），CI 以 vstest 全量为准；WPF 待 CI Windows 作业。
- 合并 diff 检查：相对远程 `52fe1d0` 共 9 文件（首批）+ 本批文件，无文件删除；删除行仅 HANDOFF `latest` 锚点移动与会话刷新 Clear 重建 3 行。GPT/DeepSeek 的 PC-04/05/06/07 验收记录完整保留，电脑验证 **6/22** 不回退，部分验证不标完整通过。首批修复未推送、未实机复测，不标记通过。
- ④自动材料（离线实现）：新增 `HostAutomaticRouteMaterialWorkspace` 与一键激活入口。机场项目编号由已核验映射账本按 ICAO 唯一解析（重复/未核验不猜），离场/进近席位取正式频率计划，导航版本由 OFP AIRAC 周期生成并标注未验证，航路点按已核验机场坐标派生的城市锚点自动划分区调责任（超 600 km 或等距歧义 fail-closed），逐段 ACC 声明与审核包 JSON/SHA-256 内部确定性生成并经严格加载器自检。普通用户不再填写机场编号、席位、导航版本、责任席 JSON 或审核包；手填入口保留为调试。边界：自动审核包是项目内部材料、非独立外部审核，导航身份仍未验证，未实机复测，PC-07 不标记通过。
- PC-01 验收标准按 lin 最新要求维持 **270 个机场全部有效映射**，不降低、不虚报。现状预计 171 已核验（官方 71 + 模拟器 100，待新账本重跑确认）、3 冲突（安阳红旗渠游戏为旧殷都址、烟台蓬莱为莱山旧址、十堰武当山设施无跑道）、96 游戏无设施，距标准差 **99**，PC-01 未通过。
- 剩余 99 处理方案（待 lin/GPT 审核，未实施）：①先以最新 MSFS 内容更新与已装地景全量复扫，确认 96 个确实缺失，排除扫描范围/版本遗漏；②十堰单独核查原始设施跑道数据来源，能补齐可信几何才绑定；③安阳/烟台旧址不得冒绑新机场；④对确实缺失者自建合法可分发的项目机场设施包（自有坐标/跑道/滑行/机位几何、唯一标识、来源与合成属性明示，不复制付费地景），安装后复扫并以模拟器身份绑定；⑤逐机场验收：标识唯一、坐标一致、跑道≥1、Host 当前机场识别与目的地解析通过、地景目视抽查。替代绑定到邻近既有机场、或无设施的虚拟身份层，均不计入现行“有效映射”标准，除非 lin/GPT 另行修订验收定义。
- 待推送：相对远程 `52fe1d0` 的全部本地变更（首批 9 文件 + 本批自动材料/测试/文档），等 lin 批准后推送并看 CI；推送前再同步远程最新 main 并复查 diff。

## 2026-12-30 · PC-01 交接确认 171/270 与剩余 99 登记（专项离线批，未通过）

- 交接确认（DeepSeek 报告，main `3762987`）：独立账本实际 **171/270 已核验**（官方 71 + 模拟器 100）、歧义 3（安阳旧殷都址、烟台莱山旧址、十堰设施无跑道）、不可用 96、待处理 0；账本 SHA-256 `A2CCC7C625D40C9C50D55DE3904AB68BAD4D9343C7740F82AEB975BDAAF6FD35`，已导入用户账本路径。Host 生产 API 171/171 当前机场识别、171/171 目的地解析、负样例 ZHAY/ZHSY/ZSYT/ZZZZ 拒绝；地景抽查 4 审核绑定样本 + 鄂州花湖不可用样本已截图（外部跟随地面视角，口径待 GPT 判定）。此前「预计 171 待重跑确认」由此确认，不重复验证。仍缺新版 Host 连接态 WPF 截图（当前机场 ZBAA/用户账本来源）。原始证据在用户电脑 `C:\PC-evidence`，未上传、不得删除。
- 剩余 99 逐条登记：新增 `data/pc01-remaining-99-register.json`，99 条逐机场原因类别（旧址冲突 2、无跑道 1、有官方 ICAO 无 SDK 根 4、默认地景无设施候选 92）、下一步路径、所需证据与验收方式，171+3+96=270 对账有测试覆盖。汇总与可行性研究见 [PC01_REMAINING_99.md](PC01_REMAINING_99.md)：第三方地景须逐包核对授权与兼容、不得随产品再分发无授权作品；原创补充设施包用官方 SDK package/BGL 流程自有几何生成，效果与成本须先做样本机场实机验证，不承诺未验证效果。
- 扩大检索代码改进：`SimulatorFacilityIdentityMapping` 精确同名无候选时增加归一化名称候选发现（全半角/空白/「国际·机场」后缀差异），唯一候选记歧义 `NORMALIZED_NAME_CANDIDATE_REQUIRES_REVIEW` 保留原始设施待逐机场审核，永不自动绑定；多候选记 `MULTIPLE_NORMALIZED_NAME_CANDIDATES`。候选扫描范围扩大（地理/非大陆前缀标识）需同步 Bridge 扫描与范围证明，留实机复扫批；原始扫描数据不在本机，未编造复扫结果。
- 测试：Core **1891 通过、1 不确定、0 失败**（1887 + 新增 4：归一化候选浮现不绑定、多候选歧义、归一化规则、99 登记对账）；Host.Core **505/505**。进程内 MSTest 运行器完整口径（含 DataRow 展开），vstest 本机回环被沙箱拦截，CI 以 vstest 全量为准。
- 边界：PC-01 **部分完成，未通过，不打勾**；电脑验证 **6/22** 不变，PC-05/06/07 部分验证记录不回退，完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。本批仅 PC-01 范围，本地提交未推送，等 lin 批准；推送前同步远程最新 main 并复查 diff。实机下一步：补连接态截图、最新内容全量复扫发回 inventory/summary、十堰跑道目视（最简步骤见 PC01_REMAINING_99.md）。

## 2026-12-30 · PC-01 第二批：别名短名发现、自动化工具与动态识别架构（专项离线批，未通过）

- 新增有效映射 **0**，剩余 **99**（171/270 保留不重复验证）；PC-01 部分完成、不打勾，电脑验证 6/22 不变。
- 别名匹配：短名候选发现（城市部/专名部）只浮现待审永不自动绑定；99 别名检索键登记 `data/pc01-alias-search-keys.json`（派生键非别名证据）；第三方地景登记 `data/pc01-third-party-scenery.json`（已核实 2 条：ZHSY flightsim.to 2020 包兼容未验证、ZHES IMPES 制作中；其余 97 unknown，无授权不打包再分发）；十堰样板规格 `data/pc01-zhsy-sample-package.json`（坐标/跑道有公开来源，标高冲突未写死）。
- 自动化工具落地：`Pc01FacilityAutomation` 批量分类（有效/缺失/冲突/设施不完整/待扫描）、原创补充设施包生成器（机场 XML 跑道编号/滑行网络/机坪机位、包定义、manifest、来源标识；规格 fail-closed，标高未知拒绝生成）、滑行网络连通校验、离线批量验收；工具命令 `pc01-classify`、`pc01-generate-package` 已冒烟（分类基线账本 270 待扫描；ZHSY 标高未知拒绝、合成标高生成源工程成功）。生成物是 SDK 源工程非已编译包，须 Windows SDK 编译+实机验收，不计入计数。
- 动态识别架构（lin 指令）：新增 `Pc01DynamicAirportIdentification`（坐标+模拟器身份/名称提示自动识别当前机场、飞行计划起降自动解析、默认/第三方地景同路、新旧冲突与缺失 fail-closed 不虚构）与 `Pc01OnDemandFacilityCache`（按需加载、TTL、地景变更失效、失败 stale 明示）。正常运行不再以全国预扫描/静态账本导入为前置；扫描/映射工具降为高级诊断与批量验收。**接口变更点名**：新增 Core 公开类型供主聊天接 Host 一键连接流程、芝芝接界面状态展示，本批未改 Host/UI 他人范围。
- 三项计数分别记录：270 机场数据库覆盖 **270**、动态识别能力 **171**（已核验设施可识别）、实际模拟器设施可用 **171**；270/270 标准未降低。
- 测试：PC-01 相关 22/22 通过（映射 13 + 自动化 5 + 动态识别 4）；Host.Core 505/505；Core 全量进程内运行器 1900 用例中 LiveAirportBridgeHostTests 37 条因本机环境 TaskCanceled 失败（单独复跑亦失败，与本批改动无关，CI vstest 为准），其余通过、1 不确定。vstest 本机回环仍被沙箱拦截。
- 实机最简批量步骤（一次）：关 Slew/旧 Host/Bridge、新版 Host 连接截图 ZBAA；内容更新最新后全量复扫发回 inventory/summary；游戏选 ZHSY 截图确认跑道与标高。其余分类/别名审核/设施生成/账本/验收离线批量完成，不逐机场手动。

## 2026-12-30 · PC-05 滑行叠加层与 Host/Bridge 一体化打包一键连接（离线，未实机验证）

- 分工（lin 2026-12-30 最新协同指令）：主聊天负责 PC-02 至 PC-22 核心业务逻辑、Bridge、COM、语音、航线、自动管制与发布集成，不再独立开发 PC-01、不做全局 UI 改版；PC-01 由旁聊独立负责（171 已核验保留，剩余 99，标准 270/270 不降低）；正式产品 UI、交互与功能界面整合由芝芝负责，界面必须与实际功能接通，禁止空壳按钮、虚假状态与仅供开发测试的操作流程，业务接口变更与主聊天协调。产品化整改纳入正式开发及验收清单：统一界面风格、调试项集中高级诊断页、功能自动联动/自动读数据/自动保存配置，普通玩家只需连接游戏、导入飞行计划、开始飞行；离线演示/测试窗口不算正式完成，不隐藏错误、不删未完成功能冒充完成。
- PC-05 离线推进（`4bc94a3`）：滑行路线叠加层构建器（绿色箭头段、等待点标记、HUD 行，非法输入整批拒绝不部分渲染）、地面图标签去重、地面图窗口渲染绿色路线/箭头/HUD，技术操作移入高级/诊断折叠区，错误保留可见。边界：自动联动未接（`SetTaxiOverlay` 接口已备、无生产者调用）、自动保存未做、游戏内箭头/HUD 未接、未实机目视，PC-05 仍部分验证，不勾选。
- 打包一键连接（`a15bcf1`）：一键连接状态机（发现→启动→等待真实连接证据→状态反馈，失败保留原状态并显示原因）、统一打包脚本与清单 SHA-256；SimConnect.dll 再分发许可未确认，故不打包且发现即报错。边界：Windows 真实打包未实跑，MainWindow 仅最小接口接线，共享文件与芝芝协调后再动界面。
- 合并后全量回归（完整口径进程内 MSTest 运行器，含 DataTestMethod/DataRow 展开）：Core **1904 通过、1 不确定、0 失败**；Host.Core **524 通过、0 失败**；WPF Host Release 本地构建 0 警告 0 错误。vstest 本机仍受沙箱回环限制，CI 以 vstest 全量为准，CI 待推送后。
- 远程基线 `a9d50a8`，推送前已同步核对，旁聊 PC-01 无新推送冲突；本批未碰 PC-01 映射/账本段落，未改全局 UI。电脑验证 **6/22** 保留（PC-02/03/04/15/19/22 通过，PC-05/06/07 部分），部分验证不标完整通过。
- 待推送：相对远程 `a9d50a8` 本批 12 文件代码/测试 + 五份文档更新，等 lin 批准推送并看 CI；推送前再同步远程最新 main 并复查 diff，完整保留旁聊 PC-01 与芝芝 UI 成果。

<a id="latest"></a>
## 2026-12-30 · PC-06 真实语音链组合与手动转频接线（离线，未实机验证）

- 语音生产组合（此前生产入口从未注入适配器，语音恒不可用）：新增 `HostSpeechComposition`，fail-closed 逐项核查采集/输出设备、豆包 STT/TTS 设置校验、TTS 授权音色白名单非空、按 AuthMode 所需环境变量已设置（只查存在、密钥值永不进提示）；全部满足才组合豆包识别/合成，缺项逐条中文说明并保持文本模式。`App` 启动时以默认设置路径尝试组合，成功才把真实 Windows 麦克风/扬声器适配器传主窗口，失败不弹窗不崩溃。
- Windows 设备适配器（新增 `WindowsSpeechDevices.cs`，winmm waveIn/waveOut）：采集 16kHz/16bit 单声道、上限 120 秒截断、停止等缓冲全部返回才交 PCM、缓冲缺口抛错不交残缺音频；输出按采样率分块、真正写进设备后才报开始、终态只来自设备完成回调（无定时器冒充）、取消 Reset 后等回调排空才返回 Cancelled。仅 Linux 交叉编译通过，真实设备/驱动时序未实机验证。
- TTS 音色白名单门：请求音色不在 `AuthorizedVoiceTypes` 直接拒绝不碰网络；无音色时按角色分配回退（仍须在白名单，同角色多音色歧义不猜）。
- 手动转频接线（此前手动模式无授权入口、转频键 F10 配置了却不处理）：移交复诵通过后手动模式不再直接调谐，提示按转频键；F10 授权后走与自动模式相同的备用调谐+激活回执核验链，失败保留原席。自动模式不变：原频道复诵通过后自动调谐、活动频率核验后换席。
- 复诵闭环调用链（既有运行时本批接通生产入口）：管制话术播报设备确认完成→按自动/点击/按键触发复诵播报→设备回执后提交复诵文本走统一通话入口核验→移交复诵正确后自动/手动转频换席；识别低置信度填输入框人工核对不自动提交；播报失败保留文字、不确认复诵。
- 测试：Host.Core **532 通过、0 失败**（完整口径，新增 8 用例：组合缺项/设置无效/环境变量缺失不泄密钥/白名单为空/成功组合/音色拦截与角色回退）；WPF Host Release 构建 0 警告 0 错误；Core 本批未改（上批 1904 通过、1 不确定、0 失败）。vstest 本机沙箱回环限制，CI 以 vstest 全量为准。
- 边界：真实麦克风采集、豆包云端识别/合成、扬声器播放、真实 COM 自动转频与换席、全局快捷键均未实机验证，PC-06 仍部分验证不勾选；电脑验证 **6/22** 保留。远程基线 `7073e57`，未碰 PC-01，未改全局 UI。

## 2026-12-30 · PC-01 第三批（专项旁聊，离线，未通过）

- 基线远程 `0bdb910`（主聊天代推上一批，本地树与远程一致后对齐）。新增有效映射 **0**，剩余 **99**；三项计数不变（数据库 270 / 动态识别 171 / 实际可用 171）；PC-01 部分完成不打勾，电脑验证 6/22、PC-05/06/07 部分验证不回退。
- 本批：扩大扫描分类 `ClassifyScan`（来源标注、171 继承、回归冲突、候选待审不绑定）、设施批量生成整批 fail-closed + layout.json + 机位节点索引修正、第三方登记 99 条全覆盖（2 已核实 + 97 unknown）、动态识别按名解析/重复标识冲突/缓存竞态补强与 Host 接入接口契约。详见 [PC01_REMAINING_99.md](PC01_REMAINING_99.md) 第三批节。
- 测试：PC-01 相关 26/26，构建 0 错误；vstest 本机回环被沙箱拦截，CI 为准。本地提交未推送（推送通道在主聊天），交 GPT 审核。

## 2026-12-30 · UI V3 集成 + PC-01 动态接口接入（离线，未实机验证）

- 合并芝芝产品 UI V3（80a81c3，基线 7073e57）到本地 ec12447（PC-06 + 远程 c911ce0 PC-01 第三批），无冲突，合并提交 d3f8620；各方记录完整保留，电脑验证 **6/22** 不回退，部分验证不标完整通过。
- PC-01 动态接口接入：`HostCurrentAirportWorkspace` 构造 `Pc01DynamicAirportIdentification`，每次位置评估同步调用 `IdentifyCurrent`，动态状态（identified/ambiguous/conflict/facility-unavailable 等）原样写入观察结果与主界面当前机场消息，不升级更严格的 Host 拒绝、不猜测；新增 `ResolveFlightPlanAirports`（起降解析）与 `DynamicCoverage` 三计数。地面图未加载文案明示动态识别只确认身份、设施几何未按需加载、不显示假地图。设施详情按需加载（Pc01OnDemandFacilityCache 的 Bridge loader）与游戏内箭头/HUD 仍未接，如实标注未加载。
- 全量回归（完整口径进程内 MSTest 运行器，含 DataTestMethod/DataRow 展开；vstest 本机沙箱回环限制，CI 以 vstest 为准）：Core **1924 通过、1 不确定、0 失败**；Host.Core **533 通过、0 失败**（新增动态状态用例 1）；WPF Host Release 构建 0 警告 0 错误。未做 Windows 实机截图，PC-01 仍 171/270 部分完成不打勾，PC-05/06/07 仍部分。
- 本地提交未推送，待 lin 批准推送并看 CI；推送前同步远程最新 main 复查 diff。

## 2026-12-30 · PC-07 区调扇区覆盖/航段细分/自动放行/导航兼容（离线，未实机验证）

- 航段细分匹配（6ebafe8）：新增 `AccRouteLegSubdivider`，有坐标航段沿大圆 ≤50km 采样逐点按最近城市锚点（≤600km）归属，责任城市变化处插入合成交接点拆分航段，展开航线喂现有 `FlightPlanAccRouteResolver`/目录生成；材料新增 `Handoffs` 交接链。端点歧义/超距/NaN/越界/空锚点/冲突 fail-closed；等距边界带不猜交接点。交接分辨率受 50km 采样约束，不冒充精确扇区边界。
- 扇区覆盖审计：新增 `AccSectorCoverageAuditor`，遍历频率计划全部城市/机场确定性报告无扇区/主扇区缺失禁用/频率不可用冲突/机场归属未知等；真实计划 267 城市、270 机场、548 扇区全部可用 `IsComplete=true`（仅计划数据无 Error，非实机/真实边界验证）。经 `AuditSectorCoverage()` 与材料 `SectorCoverageAudit` 接入生产入口。
- 导航兼容接线（97eb06f）：新增 `HostNavigationCompatibility`，OFP AIRAC 周期非法或参考证据畸形 fail-closed 拦截；周期缺失/与参考不同/无航点身份证据为非拦截诊断并标 UNVERIFIED，不冒充兼容，周期差不丢弃有效航线。`IsCompatibilityVerified` 恒 false（一键路径无 FMS/MSFS 适配器证据）。
- 自动放行闭环：一键入口计划确认→自动材料→扇区链→放行门，导航诊断合并进结果，任一环节失败保留原快照显示原因，高级路径同样堵非法周期；不绕复诵/审核门，成功不代表 ATC 许可。
- 测试（反射运行器完整口径，vstest 本机沙箱受限，CI 为准）：Host.Core **549 通过、0 失败**（新增导航/放行 14、入口级交接链等）；Core 新增细分/审计 10 条全过，`LiveAirportBridgeHostTests` 37 条本机管道/超时失败属既有环境问题、未触碰其代码，不算通过证据；WPF Host Release 构建 0 警告 0 错误。电脑验证 **6/22** 不回退，PC-07 仍部分验证不标完整（真实 SID/STAR、FMS/MSFS 周期证据、实机放行与 COM 执行待验）。本地提交未推送，待 lin 批准。

## 2026-12-30 · PC-07 + UI batch 2/3 合并全量回归（离线，未实机验证）

- 合并芝芝产品 UI batch 2/3（fc8e6c5，基线 cf4512e，17 文件：电台/语音/TTS/ATIS 普通流程、可见电台错误、推出/着陆/天气/覆盖界面）到本地 PC-07 提交 1f07a62，无冲突，合并提交 35a2b0b；各方记录完整保留，电脑验证 **6/22** 不回退，PC-05/06/07 仍部分验证不标完整通过，未碰 PC-01。
- 全量回归（完整口径进程内 MSTest 运行器，含 DataTestMethod/DataRow 展开；vstest 本机沙箱回环限制，CI 以 vstest 为准）：Host.Core **549 通过、0 失败**；Core **1897 通过、1 不确定、37 失败**，37 条全部为 `LiveAirportBridgeHostTests` 本机管道/超时环境失败（TaskCanceled 为主），与本批改动无关、不算通过证据，CI 复核为准；WPF Host Release 构建 0 警告 0 错误。
- 本地提交未推送，待 lin 批准推送并看 CI；推送前同步远程最新 main 复查 diff。下一批 PC-08 机模兼容另批开发。

## 2026-12-30 · PC-08 机模识别/兼容矩阵/FMS 回退（离线，未实机验证）

- 新增 Core `AircraftCompatibilityMatrix`：标题规范化与已知机型族提示（默认机型族给 Default 提示，PMDG/Fenix/iniBuilds 等第三方只提示不推断付费/授权/能力）；未知/非法/超长/控制字符标题 fail-closed 不猜测。
- 能力矩阵六项（FMS/电台/自动驾驶/襟翼/起落架/状态检测）逐项标有效状态、来源（通用已核验/适配器声明/不可用）与回退动作（SimBrief/手动计划、人工调谐、语音引导、人工检查单、状态降级）。
- FMS 来源选择：仅 FMS 能力已确认可用且有快照才用机模 FMS，否则按 SimBrief→手动→MSFS 世界计划回退并明确标注非机模 FMS 读取；无来源如实报 None。
- Host 入口 `HostAircraftCompatibilityWorkspace` 接当前 Bridge 身份：身份缺失/过期不沿用旧声明，声明机型与当前标题不一致隔离能力声明；`AircraftCompatibilityWindow` 检查结果追加机型族提示、FMS 来源与矩阵。未改全局 UI，未碰 PC-01。
- 测试：新增 Core 5 + Host.Core 3 全过；Host.Core 全量 552/552（反射运行器完整口径，vstest 沙箱回环受限，CI 为准）；WPF 构建 0 警告 0 错误。真实机模探测、付费授权、FMS/COM/自动驾驶实机控制未验证，PC-08 仍部分不勾选，电脑验证 6/22 保留。本地提交未推送。

## 2026-12-30 · PC-09 交通分类/来源分离/跑道冲突自动联动（离线，未实机验证）

- R04.02 分类模型（新增 Core `TrafficClassificationModels` + `TrafficSourceSeparation`）：自机/AI/多人/外部真实航班四类只在通道+声称分类+来源白名单三者一致时确认；桥接枚举源 `MSFS2024_SIMCONNECT` 只能证明模拟器目标，AI/多人声称一律如实标「交通类型未知」不猜测。AI 标志与多人适配器来源为预留白名单名，当前桥接不产生，故现无目标可确认 AI/多人。非法枚举、伪造来源、超长/控制字符标识、通道与标识前缀不符全部 fail-closed。
- 来源分离校验：重复稳定标识、自机标识进交通通道、多自机目标为混淆违规，违规目标失去建会话资格不合并；同呼号跨通道合法、只认稳定标识不合并。生产接线三处：交通展示行经分类模型（新增 Kind/Lane/确认标记，重复 token 行不可建会话）；外部真实航班通道拒绝模拟器来源冒充整表、逐目标经分类确认只读永不建会话；完整交通快照准入前先分离校验，重复 token 拒绝不并入既有会话。
- 跑道占用/地空冲突自动联动（R04.07）：`HostFlightAutomationCoordinator.RegisterRunwayConflictContext` 登记会话冲突上下文（机场/跑道/操作/受信占用与进近证据由宿主提供，不从交通位置编造），此后每份完整 Bridge 交通快照自动经同一受门控协调器重跑判定并存 `LastRunwayConflictResult`；不完整快照不触发，飞行员接管停自动判定，证据过期 fail-closed 拒绝须重新登记，断开/遗忘会话清上下文。`MainWindow` 把既有冲突协调器实例注入交通自动化（最小接线，未改全局 UI）。冲突评估器新增外部航班标识拒绝：`external:` 主体/占用/进近永不进模拟器冲突判定；标识长度上限放宽至 160 以容纳 `sim:traffic:` 会话键。
- 测试：新增 Core 4 + Host.Core 入口集成 6 全过；Host.Core 全量 558/558，Core 全量 1906 通过、1 不确定、37 失败（37 条全为 `LiveAirportBridgeHostTests` 本机管道/超时环境失败，与本批无关，CI 复核为准；反射运行器完整口径，vstest 沙箱回环受限）；WPF Host Release 构建 0 警告 0 错误。真实 AI/多人分类、真实外部航班源、真实跑道占用生产者与实机雷达/冲突未验证，PC-09 仍部分不勾选，电脑验证 6/22 保留。未碰 PC-01。本地提交未推送。


## 2026-12-30 · PC-10 语音引导/自动驾驶联动自动联动（离线，未实机验证）

- 生产者自动联动（仿 PC-09 跑道冲突登记模式）：`HostFlightAutomationCoordinator.RegisterGuidanceLinkageContext` 登记每会话引导上下文（`HostGuidanceLinkageContext`：R04.05 `RadarVectorRequest` 向量 + 证据观测时间 + 信任等级，由宿主受信来源提供、不从遥测编造）；此后每份完整可信 Bridge 交通快照自动重跑全部已登记上下文、自机每份有效用户遥测快照自动重跑自机上下文，均经既有受门控协调器 `HostVoiceRadarGuidanceCoordinator.ObserveVoiceGuidance`（R04.08）与 `HostAutopilotLinkageCoordinator.EvaluateLinkage`（V07），结果存 `LastGuidanceLinkageResult`，交通/遥测观察结果新增联动计数/结果字段。不完整或无效快照不触发，登记本身不入队不生成指令。
- 去重与接管：相同向量指纹（向量内容 + 证据观测时间）已入队则语音去重不重复入队、联动仍逐快照重评；新向量或新鲜证据（新观测时间）为新签发重新入队。飞行员接管（统一 `HostPilotTakeoverCoordinator` 或任一协调器自身开关，R04.09）停自动重跑、上下文保留待解除后恢复，手动语音引导保留，解除接管不自动重开联动（仍须飞行员显式开启，默认关）。
- fail-closed：快照只是触发、永不刷新证据观测时间；证据过期/不可信/缺失、向量缺失或呼号与会话不一致时拒绝并清除上下文、须宿主重新登记新鲜证据（含语音已去重且联动关闭时自动化层仍按共享默认新鲜度上限清除，不让过期上下文滞留）。断开（`ClearAutoAdmittedSessions`）、遗忘会话、身份变化与显式 `ClearGuidanceLinkageContext` 均清上下文/结果/指纹。`MainWindow` 把共享集既有语音/联动/接管实例注入飞行自动化（最小接线，未改全局 UI）。
- 测试：新增 Host.Core 入口集成 10 全过（自动触发、去重、接管停与手动保留、过期/不可信/呼号不符拒绝清除、遥测触发、清理、未接线 fail-closed）；Host.Core 全量 568/568（反射运行器完整口径，vstest 沙箱回环受限，CI 为准）；WPF Host Release 构建 0 警告 0 错误；Core 本批未改。真实 MSFS 遥测生产者登记、真实 TTS 播放、真实自动驾驶执行与实机接管/解除未验证，入队不等于播报、联动指令生成不等于执行，PC-10 仍部分不勾选，电脑验证 6/22 保留。未碰 PC-01。本地提交未推送。


## 2026-12-30 · PC-11 ATIS 天气自动联动（离线）

- 新增 HostAtisWeatherLinkage：Bridge 机场 METAR 可用观测自动发布 ATIS 版次，内容变化才换版，缺失/过期/未验证/异地不发布不沿用；ATIS 窗口 5 秒自动刷新接 Bridge，手动快照保留高级模式。新增 2 测试（新版次/未变化/修订、缺失不发布）；WPF 构建 0 警告 0 错误；反射运行器 Host.Core 540 通过、19 失败为运行器未执行 TestInitialize 的既有环境伪失败，CI vstest 为准。真实天气/TTS/实机待 PC-11，6/22 保留，PC-11 仍部分。
## 2026-12-30 · PC-01 运行时动态识别架构纠正（专项离线批，未通过）

- lin 16:03 指令：停止仅围绕静态账本开发；旧动态识别只认已核验账本不符合要求。新增 `Pc01RuntimeAirportIdentification` + `IPc01BridgeFacilitySource`：Bridge 按需读 MSFS 设施（新增 `--airport-nearby` 现实气泡清单协议 v1、按 ident 复用既有设施读取），无账本新用户也能靠实时设施+270 数据库可靠匹配自动识别、关联频率、按需缓存；账本仅增强证据。覆盖率单独统计（数据库 270/动态能力 270/账本可用 171/运行时观测单计）不阻塞运行。详见 PC01_REMAINING_99.md 架构纠正节；Host 接入与界面状态接口已点名协调，未改 Host/UI。
- 新增有效映射 0，剩余 99，270/270 标准不降，PC-01 部分完成不打勾，电脑验证 6/22 不变。测试 PC-01 相关 20/20（进程内运行器）；Bridge C++ 待 CI Windows 编译验证。本地提交未推送，交 GPT 审核。

## 2026-12-30 · CI 52732396985 扫描恢复测试修复（PC-01）

- 根因：v4 失败批次拆小补扫改变失败场景调用序列与证据构成，`sdk/scan-airports.tests.ps1` 旧期望未更新（exit-error/truncated/mismatch/unreadable/poison），且 poison 不完整证据被误作完整导入前提；另空 stdout 时 `Lines` 被展开为 null 导致 WriteAllLines 崩溃。
- 修复：测试期望按拆小补扫正确行为更新并新增 skipped/ salvaged 断言，导入前补完整扫描；`Invoke-CapturedProcess` 强制 string[]、`Write-JsonLines` 空行守卫。未删/跳过任何测试。
- 本地 pwsh 7.4.6 实跑 `sdk/scan-airports.tests.ps1` 全过（23 场景），`sdk/airport-scan-state.tests.ps1` 通过。待主聊天代推触发 CI，确认新版 Host/Bridge 产物。

### 2026-12-31 — IFR 放行链继续交接

已补：正常通话意图 → Host 当前会话与计划核对 → 可信独立资料/电台审核 → 确定性授权 → 四项许可复诵。
现有桌面组合仍缺独立放行资料生产源（可配置的 HostDepartureClearanceObservation 契约默认不信任任何来源），以及其航路导航核验能力、真实模拟器 COM/语音验证。下一步优先建立项目模拟器专用可信放行资料，明确来源及分配策略，不能以巡航高度或手工/AI 话术代替初始放行高度和应答机。当前正向回归只使用独立注入的测试样本，不代表实机成功。仅 main；未改变原验收完成标记。

## 2026-12-31 · 开源协作移植第一批（本次 CI 待验）

- 用户明确选择 A：允许在遵守 AGPL 的前提下移植开源代码。本批只使用 LocalTC 固定提交 `217479b62e18241f15a4b31107f39654c029a858` 的机场候选筛选/缓存设计移植，完整许可、版权来源、修改记录及发行对应源码链接已进入项目。其他项目仍仅作为候选，不宣称已移植。
- PC-01/R01.10 与 PC-04/05 关联：`MainWindow` 连接时不再读取映射账本；`LocalTcAirportCandidates` → `Pc01RuntimeAirportIdentification` → `HostCurrentAirportWorkspace` → `CanLoadFacilityMap`；`LocalTcAirportFacilityCache.RunAsync` 同时注入 `HostPc01BridgeFacilitySource` 和 3 个 `HostAirportFacilityGeometryService`。物理识别不等于 ATC 身份绑定；只有项目独立匹配通过才可用原创席位。缓存按连接/飞行失效，地图失败 15 秒重试。
- 没有删除历史映射/扫描诊断工具、没有修改 native SDK/COM、没有替换付费账户权限逻辑。仍使用原 native Bridge 按需旁路查询；后续考虑真正的单 SimConnect 连接异步设施总线。无真实 Windows/MSFS 运行，新增 C# 测试等 CI；旧版 0.1.165 保留，正式发布只在 CI 全过后。下一批：管制台手动申请按钮、基于 StormATC MIT 的业务复用评估与端到端流程回归。

### 2026-12-31 · 导航兼容第一批交接（待 CI）

- 公共入口：SimBriefLatestPlanProvider → OFP 计划字段/Navlog → ActiveFlightPlan → MainWindow.ObserveFlightPlanNavigation → HostTodAdvisoryTracker/FlightTodAdvisoryService → 文字日志及 HostSpeechWorkspace.PublishDescentAdvisory；仅计划性提示、不生成许可、不模拟飞行员请求。
- 同入口调用 HostLiveAirportNavigationReader（LocalTcAirportFacilityCache.RunAsync，现有 --airport-facility），按真实回包机场身份、跑道和进近行数/索引检查，输出起降跑道匹配和进近摘要。结果与原连接进程/代次/飞行/会话/计划绑定；失败重试，旧结果丢弃。
- 下一步：native 导航设施查询（WPT/VOR/NDB 与 ICAO+region+坐标）、SID/STAR/approach 航段及分级匹配，机模导航版本来源，独立 controller-origin 的下降、着陆许可审批与实际 TTS/COM 验收。不要删除仍用于诊断的历史工具，不建立分支，不降低验证标准。

### 2026-12-31 · 导航兼容第二批（待 CI 和 MSFS 实测）
- LocalTC 名称截短/修订号/跑道匹配移植至 Core；Host 通过原生 Bridge 按计划查询两个机场的 SID/STAR 实际公共段及过渡段，检查完整父子树，然后比较 OFP 标识与坐标顺序。名称或修订号候选不等于 FMS 兼容；不自动修改计划或签发许可。详细来源及许可证见 THIRD_PARTY_NOTICES.md。
- 未完成：全程航路点独立设施核验、完整程序约束/进近兼容、机模 AIRAC 读取和管制主动下降/着陆许可；首批下降预告仍为预告而非许可。

### 2026-12-31 · 管制主动着陆入口（待 CI、待实机）
- WilcoATC `GGTNT/WilcoATC` 固定提交 b793f1359b7b87a244b876ecd538b1bb382b57e3 的 final cone 算法适配到 Core；读取游戏跑道起始点和中心点，跑道允许降落且未关闭才启用最后进近判定。
- MainWindow 当前飞行/计划/会话绑定的鲜活遥测 → HostDialogueWorkspace.TryAutomaticLandingAsync → HostSessionWorkspace.GenerateAutomaticLandingAsync → 独立原有 OperationalClearanceGate → 许可与待复诵 → 原有语音队列；不生成虚假的飞行员语音或通话记录。未取得独立跑道/天气/交通/电台证据时不会签发。仍缺生产证据与 FMS/语音实机闭环；主动下降授权未完成，保留 TOD 五/一分钟预告。

### 2026-12-31 · 主动下降许可审批与复诵（代码与自动化测试，实机未验）

- MainWindow 鲜活本机遥测 → OFP TOD 航迹投影 → HostDialogueWorkspace.TryAutomaticDescentAsync → HostSessionWorkspace.GenerateAutomaticDescentAsync → 独立候选、OperationalClearanceGate、确定性授权 → 待复诵及统一语音队列。不伪造飞行员申请/播报/自动驾驶指令。
- TOD 仅触发审核，按地速换算前30秒至后60秒，跨同次飞行重连去重；拒绝后10秒内不重复尝试。5分钟/1分钟预告仍然只是预告。
- ControllerDescent 仅限中文区调巡航，关联当前会话、已确认计划版本、经项目频率计划验证的区调航段、发送电台、目标高度；独立下降通道地形/程序最低安全高度及交通预测必须同一飞行、来源可信且新鲜；不得以当前高度的线性交通预测或 OFP 计划高度冒充。
- HostOperationalClearanceHostSource、HostOperationalClearanceComposition 支持显式注册 HostDescentClearanceObservation 可信生产者。目前桌面默认仍未具备沿下降通道地形/程序/交通独立证明生产者，因此默认只触发审核并明确报告缺证，**不签发真实 MSFS 主动下降许可**。后续接入自动生产者，不要求用户扫描/手填。
- 复诵必须包含准确下降方向与目标高度；错误、否定、保持、上升、额外航向/速度等拒绝；自动复诵生成同一明确下降语句。无实机语音/COM/飞机控制验收，不增加 PC 通过计数。

### 2027-01-01 · 下降许可接续与下一步（待 CI）

- 远程基线 `e39672c`；恢复原未推送本地提交 `181aff8` 及其 5 个未提交文件，独立副本工作，不覆盖原工作区。后续仅 main，lin 已授权推送与 CI 全部通过后发布。
- 调用链：MainWindow 显式注册经独立审核通道来源、交通策略 → HostOperationalClearanceComposition → HostOperationalClearanceHostSource（同次捕获计划、区调、遥测）→ HostReviewedDescentCorridorSource → HostOperationalClearanceDataSource 独立下降交通包络 → 原 OperationalClearanceGate / 确定性授权 / 中文下降复诵。日常默认未注册来源，不会签发无证下降。
- 审核记录需来自独立地形通道、适用程序约束的实有审核证据，不从 OFP、自机所在点地形或静态示例推断。在本批中只建立来源适配及匹配规则，不包含真实审核记录或全域地形服务；交通预测也仅覆盖当前真实 SimConnect 枚举和显式配置时域。5 NM 为进入范围保守上限，与 TOD 投影匹配，不是现实管制标准。
- 本地无 dotnet；Python 回归 6+11 通过、diff 检查通过；C# 全量以 CI 为准。后续必须落实可分发/可审核的地形与程序通道数据生产者、审核交通策略、自主重评及真实 MSFS 下滑与播报验证。不得修改实机通过计数。


### 2027-01-01 · 手动计划与实时 ICAO 查询线索

- 基线 `291dd5b`（v0.1.176，CI #176 全部成功并发布）；只在 main 开发。
- WPF UnifiedFlightPlanWindow 手动页新增起降可选 ICAO 查询线索，编辑使预览失效，恢复草稿时准确显示。HostUnifiedFlightPlanWorkspace 在同次真实飞行已辨识设施时补齐未填写的查询码；MainWindow → HostLivePlanAirportIdentity → HostPc01RuntimeLinkage → Pc01RuntimeAirportIdentification → 原 Bridge 按 ident 查设施，完整起降对与选定项目 ID 一致才发布，不依赖旧账本。明确代码与新旧址观察冲突时拒绝；不改变活动计划本身。
- 手动计划导航检查仅从实时对启动并重核回包，目的地广播及航线材料使用同一对。只有目录编号且无法取得两个查询码时不编造，保留离线预览；对已激活但缺码的计划，需重新确认包含两端代码的计划才能通过现有许可门。完整自动未知目的地名称检索、可信下降/进近材料仍是独立后续任务，保持实机标记和原创频率不变。
- 本轮新增 Core/Host.Core/Windows 回归，C# 由全量 CI 编译验收；不得将合成设施证据当成 PC/MSFS 实机。
