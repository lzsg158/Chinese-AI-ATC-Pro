## 2027-01-01 · LocalTC 自动候选与图上箭头测试

- LocalTcAutomaticTaxiAdvisorTests：排序、路径可达、重复等待点拒绝、固定箭头/止挡、偏离及坏状态；HostAirportFacilityGeometryServiceTests.AutomaticRunwayHoldRequiresExplicitStartFlagsAndRunwayPathTopology：实际工作区入口、完整 START/拓扑、关闭端、缺数据、断开设施、失去遥测和无航班关联。

## 2027-01-01 · StormATC 地面位置与候选进度回归

- `StormTaxiSurfaceAdvisorTests`：机位、滑行道/关闭路段/跑道、远距离和歧义拒绝、剩余距离及下一左/右转、同名转弯、重叠候选路线及偏离拒绝。
- `HostAirportGroundMapWorkspaceTests.LiveSurfaceAndSelectedRouteRequireCurrentAirportFlightAndFreshGroundTelemetry`：合成 native 完整设施→真实工作区入口→地图匹配与 LocalTC 候选进度；断线、暂停、离地、超时、机场/航班变化、清除及导入错误后不输出进度。不增加 PC 游戏验证通过项。

## 2027-01-01 · LocalTC 滑行几何预览回归

- Core: 同滑行道系列的较长路径因名称变化代价被选中，大转弯代价，排除跑道相交/中间 ILS 等待点、拒绝虚构断网连接。
- Host.Core: 模拟 native 设施原始点/机位索引重名仍分域，实际停车路径及等待点连通、拒绝跨跑道候选；无效导入/机场换图清空，机场关闭禁用。自动化样本不是真实机场数据，Windows 真实 UI/游戏未验证。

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

## 2026-12-30 · PC-21 可选自动推出离线落地（共享实例联动，未实机验证）

- 共享实例+主窗口驱动：此前每次打开模态推出窗口都新建 `HostAutoPushbackWorkspace`，关窗即丢自动模式/去重/停止能力，同一许可重开可重复 START，推出中接管不可达也不撤销。现在 `MainWindow` 构造期建唯一共享工作区（key 固定 `BridgeUserAircraftSessionTracker.AircraftKey`）并经薄封装 `HostPushbackLinkage`（重入守卫、状态/文案跃迁回调记日志、`Revoke`）由现有 500ms Bridge timer 驱动 `ObserveAndAutoStartAsync`；断连/未连接/无遥测分支也 `Observe`/`Revoke` 撤销。`PushbackButton` 只把同一实例交给非模态单实例复用的 `PushbackWindow`（窗口定时器只观察渲染），XAML 仅文案最小改（手动不需勾选自动、关窗不取消）。未改全局 UI 布局，未碰 PC-01，未改 PUSHBACK 协议。
- 工作区修复：去重改 `HashSet<(SessionId,ApprovalId)>` attempted 永不因代次/会话/遥测中断清除，终态仅新 approval 门全过才回 Ready；发命令时捕获绑定快照（key/SessionId/ApprovalId/VerifiedAtUtc/ProcessInstance/Generation/flightSequence），每次 Observe 与 await 后复核，复诵须 SessionId 一致、VerifiedAtUtc 非未来且自动年龄 ≤120 秒（手动可放宽年龄但仍同会话同阶段），key 强制 `sim:user`。手动/自动分离：`StartAsync` 手动免 AutoEnabled、其余门不变，`CanStart` 不要求自动，自动 tick 仍要求自动模式，与 `PC_TEST_GUIDE` PC-21 第 3 步一致。撤销完整化：`UpdateMotion` 每 tick 查飞行员接管（不论 AutoEnabled，关自动不停完成检测），接管/失联/代次变化撤销自动判 Failed 且不盲发 STOP（翻转旧语义）；`_stopMayBeNeeded` 在 START 已接受或结果未知时置位，绑定当前进程/代次/flightSequence 时 `CanStop` 保持至 STOP 接受；START 在途 STOP 排队、结果确认后执行一次；send 异常/取消/回执超时归未知结果不卡死 Requesting 且不重试；写前拒绝（not_connected/stale 等）不消费许可、自动不重试、允许手动重试。
- 遥测严格化：`paused` 必须为 JSON 布尔（缺失/null fail-closed，不再默认 false），新鲜度用 `CurrentAgeSeconds<=2`（可注入年龄函数供测试），JSON generation 须与观测 Generation 一致，flightSequence 必填，航向环绕取最小角判运动，`Publish` 用真实 paused 算 `CanStart`。Core `RequestPushbackAsync` 的 STOP 豁免遥测新鲜度门（START 仍严格），使可能仍在推的飞机在遥测过期时仍可停。
- Bridge 小修 `sdk/bridge.cpp`（本机无 Windows/SimConnect SDK，未能编译验证，如实标注；改动最小保守）：START 新增地速门（未知/非有限/>2kt 拒 `moving_or_unknown`）；STOP 豁免暂停/on-ground/速度/新鲜度守卫（仍 id 单调/代次/active/已映射/sim 运行）；地速 >5kt 或离地不再静默清 `pushbackActive`，只由显式 STOP 或代次/飞行重置结束。`pushback_protocol_test.cpp` 本机 g++ 编译运行通过。
- 测试：新增 Host.Core 16 条（手动免自动其余门拦、共享实例同 approval 不重 START 且 STOP 一次、终态新 approval 可推旧不可、代次+遥测中断不复活、推出中接管撤销不发 STOP 且 CanStop 保留显式 STOP 一次、关自动仍完成检测、START 在途 STOP 排队、send 异常/回执超时未知结果 CanStop 不重试、写前拒绝自动不重试手动可重试、await 期间绑定变化回执不置 Started、复诵过期自动不启手动可启、复诵 SessionId 不符/未来时间/paused null/paused true/年龄 >2/generation 不一致不 Ready、非 sim:user 不 Ready、航向环绕、Linkage tick/跃迁/Revoke）；既有 7 条夹具同步 sim:user/flightSequence/稳定进程/注入遥测年龄。Host.Core 全量 631/631（反射运行器完整口径含 DataRow/DataTestMethod，vstest 沙箱受限，CI 为准），WPF Host Release 构建 0 警告 0 错误。Core `PushbackUsesPrivatePipe...` 子进程夹具用例在本沙箱改动前后均 TaskCanceled 失败（既有环境限制，非本次回归），CI 为准。真实 `TOGGLE_PUSHBACK`、真实推移动、Bridge C++ 编译与 Windows 界面人工核对未验证，PC-21 仍部分/待验不勾选，电脑验证 6/22 保留。本地提交未推送。


## 2026-12-30 · UI 第四批 + PC-01 运行时识别集成（离线，未实机验证）

- 合并芝芝 UI 第四批（3035b74，记录与设置组整改）与 PC-01 运行时动态识别（48438e7，Bridge 按需设施、无账本可识别）；冲突并集保留各方记录，PushbackWindow 冲突保留 PC-21 手动/关窗不取消语义单份文案，电脑验证 6/22 不回退，PC-01 171/270 部分不变。
- Host 接入：新增 `HostPc01BridgeFacilitySource` 实现 `IPc01BridgeFacilitySource`（nearby 走 `--airport-nearby` 协议 v1、by-ident 走 `--airport-facility`，fail-closed），`HostPc01RuntimeLinkage` 节流 `IdentifyCurrentAsync`、飞行计划 `ResolveFlightPlanIdentAsync`、`NotifySceneryChanged`、重连 `InvalidateFacilityCache`；`MainWindow` 一键连接建联动、遥测坐标触发识别记日志、断连失效缓存。Bridge C++ 与真实 MSFS 未实机验证。
- 测试：新增 Host.Core 3 条；Host.Core 全量见 TESTING 本批记录；WPF Host Release 构建 0 警告 0 错误。本地提交未推送。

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

## 2026-12-30 · PC-10 语音引导/自动驾驶联动自动联动（离线，未实机验证）

- 生产者自动联动（仿 PC-09 跑道冲突登记模式）：`HostFlightAutomationCoordinator.RegisterGuidanceLinkageContext` 登记每会话引导上下文（`HostGuidanceLinkageContext`：R04.05 `RadarVectorRequest` 向量 + 证据观测时间 + 信任等级，由宿主受信来源提供、不从遥测编造）；此后每份完整可信 Bridge 交通快照自动重跑全部已登记上下文、自机每份有效用户遥测快照自动重跑自机上下文，均经既有受门控协调器 `HostVoiceRadarGuidanceCoordinator.ObserveVoiceGuidance`（R04.08）与 `HostAutopilotLinkageCoordinator.EvaluateLinkage`（V07），结果存 `LastGuidanceLinkageResult`，交通/遥测观察结果新增联动计数/结果字段。不完整或无效快照不触发，登记本身不入队不生成指令。
- 去重与接管：相同向量指纹（向量内容 + 证据观测时间）已入队则语音去重不重复入队、联动仍逐快照重评；新向量或新鲜证据（新观测时间）为新签发重新入队。飞行员接管（统一 `HostPilotTakeoverCoordinator` 或任一协调器自身开关，R04.09）停自动重跑、上下文保留待解除后恢复，手动语音引导保留，解除接管不自动重开联动（仍须飞行员显式开启，默认关）。
- fail-closed：快照只是触发、永不刷新证据观测时间；证据过期/不可信/缺失、向量缺失或呼号与会话不一致时拒绝并清除上下文、须宿主重新登记新鲜证据（含语音已去重且联动关闭时自动化层仍按共享默认新鲜度上限清除，不让过期上下文滞留）。断开（`ClearAutoAdmittedSessions`）、遗忘会话、身份变化与显式 `ClearGuidanceLinkageContext` 均清上下文/结果/指纹。`MainWindow` 把共享集既有语音/联动/接管实例注入飞行自动化（最小接线，未改全局 UI）。
- 测试：新增 Host.Core 入口集成 10 全过（自动触发、去重、接管停与手动保留、过期/不可信/呼号不符拒绝清除、遥测触发、清理、未接线 fail-closed）；Host.Core 全量 568/568（反射运行器完整口径，vstest 沙箱回环受限，CI 为准）；WPF Host Release 构建 0 警告 0 错误；Core 本批未改。真实 MSFS 遥测生产者登记、真实 TTS 播放、真实自动驾驶执行与实机接管/解除未验证，入队不等于播报、联动指令生成不等于执行，PC-10 仍部分不勾选，电脑验证 6/22 保留。未碰 PC-01。本地提交未推送。

## 2026-12-30 · PC-09 交通分类/来源分离/跑道冲突自动联动（离线，未实机验证）

- R04.02 分类模型（新增 Core `TrafficClassificationModels` + `TrafficSourceSeparation`）：自机/AI/多人/外部真实航班四类只在通道+声称分类+来源白名单三者一致时确认；桥接枚举源 `MSFS2024_SIMCONNECT` 只能证明模拟器目标，AI/多人声称一律如实标「交通类型未知」不猜测。AI 标志与多人适配器来源为预留白名单名，当前桥接不产生，故现无目标可确认 AI/多人。非法枚举、伪造来源、超长/控制字符标识、通道与标识前缀不符全部 fail-closed。
- 来源分离校验：重复稳定标识、自机标识进交通通道、多自机目标为混淆违规，违规目标失去建会话资格不合并；同呼号跨通道合法、只认稳定标识不合并。生产接线三处：交通展示行经分类模型（新增 Kind/Lane/确认标记，重复 token 行不可建会话）；外部真实航班通道拒绝模拟器来源冒充整表、逐目标经分类确认只读永不建会话；完整交通快照准入前先分离校验，重复 token 拒绝不并入既有会话。
- 跑道占用/地空冲突自动联动（R04.07）：`HostFlightAutomationCoordinator.RegisterRunwayConflictContext` 登记会话冲突上下文（机场/跑道/操作/受信占用与进近证据由宿主提供，不从交通位置编造），此后每份完整 Bridge 交通快照自动经同一受门控协调器重跑判定并存 `LastRunwayConflictResult`；不完整快照不触发，飞行员接管停自动判定，证据过期 fail-closed 拒绝须重新登记，断开/遗忘会话清上下文。`MainWindow` 把既有冲突协调器实例注入交通自动化（最小接线，未改全局 UI）。冲突评估器新增外部航班标识拒绝：`external:` 主体/占用/进近永不进模拟器冲突判定；标识长度上限放宽至 160 以容纳 `sim:traffic:` 会话键。
- 测试：新增 Core 4 + Host.Core 入口集成 6 全过；Host.Core 全量 558/558，Core 全量 1906 通过、1 不确定、37 失败（37 条全为 `LiveAirportBridgeHostTests` 本机管道/超时环境失败，与本批无关，CI 复核为准；反射运行器完整口径，vstest 沙箱回环受限）；WPF Host Release 构建 0 警告 0 错误。真实 AI/多人分类、真实外部航班源、真实跑道占用生产者与实机雷达/冲突未验证，PC-09 仍部分不勾选，电脑验证 6/22 保留。未碰 PC-01。本地提交未推送。

## 2026-12-30 · PC-08 机模识别/兼容矩阵/FMS 回退（离线，未实机验证）

- 新增 Core `AircraftCompatibilityMatrix`：标题规范化与已知机型族提示（默认机型族给 Default 提示，PMDG/Fenix/iniBuilds 等第三方只提示不推断付费/授权/能力）；未知/非法/超长/控制字符标题 fail-closed 不猜测。
- 能力矩阵六项（FMS/电台/自动驾驶/襟翼/起落架/状态检测）逐项标有效状态、来源（通用已核验/适配器声明/不可用）与回退动作（SimBrief/手动计划、人工调谐、语音引导、人工检查单、状态降级）。
- FMS 来源选择：仅 FMS 能力已确认可用且有快照才用机模 FMS，否则按 SimBrief→手动→MSFS 世界计划回退并明确标注非机模 FMS 读取；无来源如实报 None。
- Host 入口 `HostAircraftCompatibilityWorkspace` 接当前 Bridge 身份：身份缺失/过期不沿用旧声明，声明机型与当前标题不一致隔离能力声明；`AircraftCompatibilityWindow` 检查结果追加机型族提示、FMS 来源与矩阵。未改全局 UI，未碰 PC-01。
- 测试：新增 Core 5 + Host.Core 3 全过；Host.Core 全量 552/552（反射运行器完整口径，vstest 沙箱回环受限，CI 为准）；WPF 构建 0 警告 0 错误。真实机模探测、付费授权、FMS/COM/自动驾驶实机控制未验证，PC-08 仍部分不勾选，电脑验证 6/22 保留。本地提交未推送。

## 2026-12-30 · PC-06 真实语音链组合与手动转频接线（离线，未实机验证）

- 语音生产组合（此前生产入口从未注入适配器，语音恒不可用）：新增 `HostSpeechComposition`，fail-closed 逐项核查采集/输出设备、豆包 STT/TTS 设置校验、TTS 授权音色白名单非空、按 AuthMode 所需环境变量已设置（只查存在、密钥值永不进提示）；全部满足才组合豆包识别/合成，缺项逐条中文说明并保持文本模式。`App` 启动时以默认设置路径尝试组合，成功才把真实 Windows 麦克风/扬声器适配器传主窗口，失败不弹窗不崩溃。
- Windows 设备适配器（新增 `WindowsSpeechDevices.cs`，winmm waveIn/waveOut）：采集 16kHz/16bit 单声道、上限 120 秒截断、停止等缓冲全部返回才交 PCM、缓冲缺口抛错不交残缺音频；输出按采样率分块、真正写进设备后才报开始、终态只来自设备完成回调（无定时器冒充）、取消 Reset 后等回调排空才返回 Cancelled。仅 Linux 交叉编译通过，真实设备/驱动时序未实机验证。
- TTS 音色白名单门：请求音色不在 `AuthorizedVoiceTypes` 直接拒绝不碰网络；无音色时按角色分配回退（仍须在白名单，同角色多音色歧义不猜）。
- 手动转频接线（此前手动模式无授权入口、转频键 F10 配置了却不处理）：移交复诵通过后手动模式不再直接调谐，提示按转频键；F10 授权后走与自动模式相同的备用调谐+激活回执核验链，失败保留原席。自动模式不变：原频道复诵通过后自动调谐、活动频率核验后换席。
- 复诵闭环调用链（既有运行时本批接通生产入口）：管制话术播报设备确认完成→按自动/点击/按键触发复诵播报→设备回执后提交复诵文本走统一通话入口核验→移交复诵正确后自动/手动转频换席；识别低置信度填输入框人工核对不自动提交；播报失败保留文字、不确认复诵。
- 测试：Host.Core **532 通过、0 失败**（完整口径，新增 8 用例：组合缺项/设置无效/环境变量缺失不泄密钥/白名单为空/成功组合/音色拦截与角色回退）；WPF Host Release 构建 0 警告 0 错误；Core 本批未改（上批 1904 通过、1 不确定、0 失败）。vstest 本机沙箱回环限制，CI 以 vstest 全量为准。
- 边界：真实麦克风采集、豆包云端识别/合成、扬声器播放、真实 COM 自动转频与换席、全局快捷键均未实机验证，PC-06 仍部分验证不勾选；电脑验证 **6/22** 保留。远程基线 `7073e57`，未碰 PC-01，未改全局 UI。

## 2026-12-30 · PC-01 第二批：别名短名发现、自动化工具与动态识别架构（专项离线批，未通过）

- 新增有效映射 **0**，剩余 **99**（171/270 保留不重复验证）；PC-01 部分完成、不打勾，电脑验证 6/22 不变。
- 别名匹配：短名候选发现（城市部/专名部）只浮现待审永不自动绑定；99 别名检索键登记 `data/pc01-alias-search-keys.json`（派生键非别名证据）；第三方地景登记 `data/pc01-third-party-scenery.json`（已核实 2 条：ZHSY flightsim.to 2020 包兼容未验证、ZHES IMPES 制作中；其余 97 unknown，无授权不打包再分发）；十堰样板规格 `data/pc01-zhsy-sample-package.json`（坐标/跑道有公开来源，标高冲突未写死）。
- 自动化工具落地：`Pc01FacilityAutomation` 批量分类（有效/缺失/冲突/设施不完整/待扫描）、原创补充设施包生成器（机场 XML 跑道编号/滑行网络/机坪机位、包定义、manifest、来源标识；规格 fail-closed，标高未知拒绝生成）、滑行网络连通校验、离线批量验收；工具命令 `pc01-classify`、`pc01-generate-package` 已冒烟（分类基线账本 270 待扫描；ZHSY 标高未知拒绝、合成标高生成源工程成功）。生成物是 SDK 源工程非已编译包，须 Windows SDK 编译+实机验收，不计入计数。
- 动态识别架构（lin 指令）：新增 `Pc01DynamicAirportIdentification`（坐标+模拟器身份/名称提示自动识别当前机场、飞行计划起降自动解析、默认/第三方地景同路、新旧冲突与缺失 fail-closed 不虚构）与 `Pc01OnDemandFacilityCache`（按需加载、TTL、地景变更失效、失败 stale 明示）。正常运行不再以全国预扫描/静态账本导入为前置；扫描/映射工具降为高级诊断与批量验收。**接口变更点名**：新增 Core 公开类型供主聊天接 Host 一键连接流程、芝芝接界面状态展示，本批未改 Host/UI 他人范围。
- 三项计数分别记录：270 机场数据库覆盖 **270**、动态识别能力 **171**（已核验设施可识别）、实际模拟器设施可用 **171**；270/270 标准未降低。
- 测试：PC-01 相关 22/22 通过（映射 13 + 自动化 5 + 动态识别 4）；Host.Core 505/505；Core 全量进程内运行器 1900 用例中 LiveAirportBridgeHostTests 37 条因本机环境 TaskCanceled 失败（单独复跑亦失败，与本批改动无关，CI vstest 为准），其余通过、1 不确定。vstest 本机回环仍被沙箱拦截。
- 实机最简批量步骤（一次）：关 Slew/旧 Host/Bridge、新版 Host 连接截图 ZBAA；内容更新最新后全量复扫发回 inventory/summary；游戏选 ZHSY 截图确认跑道与标高。其余分类/别名审核/设施生成/账本/验收离线批量完成，不逐机场手动。

## 2026-12-30 · PC-01 交接确认 171/270 与剩余 99 登记（专项离线批，未通过）

- 交接确认（DeepSeek 报告，main `3762987`）：独立账本实际 **171/270 已核验**（官方 71 + 模拟器 100）、歧义 3、不可用 96、待处理 0，账本 SHA-256 `A2CCC7C625D40C9C50D55DE3904AB68BAD4D9343C7740F82AEB975BDAAF6FD35`；Host 171/171 当前机场识别与目的地解析、负样例 ZHAY/ZHSY/ZSYT/ZZZZ 拒绝；地景抽查 4 审核绑定样本 + 鄂州花湖不可用样本已截图。仍缺新版 Host 连接态 WPF 截图。此前「预计 171 待重跑确认」由此确认，不重复验证。
- 剩余 99 逐条登记 `data/pc01-remaining-99-register.json`（旧址冲突 2、无跑道 1、有官方 ICAO 无 SDK 根 4、默认地景无设施候选 92），171+3+96=270 对账；扩大检索归一化名称候选发现已落地代码（只浮现待审、永不自动绑定）；第三方地景/原创设施包可行性与 lin 最简人工步骤见 [PC01_REMAINING_99.md](PC01_REMAINING_99.md)。
- 测试：Core 1891 通过、1 不确定、0 失败；Host.Core 505/505（进程内运行器完整口径，CI 以 vstest 为准）。
- PC-01 **部分完成，未通过，不打勾**；电脑验证 **6/22** 不变，完整验收 0/44。本批本地提交未推送，等 lin 批准。
## 2026-12-30 · PC-05 滑行叠加层与 Host/Bridge 一体化打包一键连接（离线，未实机验证）

- 分工（lin 2026-12-30 最新协同指令）：主聊天负责 PC-02 至 PC-22 核心业务逻辑、Bridge、COM、语音、航线、自动管制与发布集成，不再独立开发 PC-01、不做全局 UI 改版；PC-01 由旁聊独立负责（171 已核验保留，剩余 99，标准 270/270 不降低）；正式产品 UI、交互与功能界面整合由芝芝负责，界面必须与实际功能接通，禁止空壳按钮、虚假状态与仅供开发测试的操作流程，业务接口变更与主聊天协调。产品化整改纳入正式开发及验收清单：统一界面风格、调试项集中高级诊断页、功能自动联动/自动读数据/自动保存配置，普通玩家只需连接游戏、导入飞行计划、开始飞行；离线演示/测试窗口不算正式完成，不隐藏错误、不删未完成功能冒充完成。
- PC-05 离线推进（`4bc94a3`）：滑行路线叠加层构建器（绿色箭头段、等待点标记、HUD 行，非法输入整批拒绝不部分渲染）、地面图标签去重、地面图窗口渲染绿色路线/箭头/HUD，技术操作移入高级/诊断折叠区，错误保留可见。边界：自动联动未接（`SetTaxiOverlay` 接口已备、无生产者调用）、自动保存未做、游戏内箭头/HUD 未接、未实机目视，PC-05 仍部分验证，不勾选。
- 打包一键连接（`a15bcf1`）：一键连接状态机（发现→启动→等待真实连接证据→状态反馈，失败保留原状态并显示原因）、统一打包脚本与清单 SHA-256；SimConnect.dll 再分发许可未确认，故不打包且发现即报错。边界：Windows 真实打包未实跑，MainWindow 仅最小接口接线，共享文件与芝芝协调后再动界面。
- 合并后全量回归（完整口径进程内 MSTest 运行器，含 DataTestMethod/DataRow 展开）：Core **1904 通过、1 不确定、0 失败**；Host.Core **524 通过、0 失败**；WPF Host Release 本地构建 0 警告 0 错误。vstest 本机仍受沙箱回环限制，CI 以 vstest 全量为准，CI 待推送后。
- 远程基线 `a9d50a8`，推送前已同步核对，旁聊 PC-01 无新推送冲突；本批未碰 PC-01 映射/账本段落，未改全局 UI。电脑验证 **6/22** 保留（PC-02/03/04/15/19/22 通过，PC-05/06/07 部分），部分验证不标完整通过。
- 待推送：相对远程 `a9d50a8` 本批 12 文件代码/测试 + 五份文档更新，等 lin 批准推送并看 CI；推送前再同步远程最新 main 并复查 diff，完整保留旁聊 PC-01 与芝芝 UI 成果。

## 2026-12-30 · 测试计数核实、自动材料与 PC-01 270 标准方案（离线，未实机验证）

- 测试计数减少原因已核实为运行器口径、非代码/测试丢失：合并前 `6c09b66`、远程 `52fe1d0`、合并 `7c730f0` 三处测试源完全一致（Core 142 文件、151 类、1465 个 `TestMethod` + 40 个 `DataTestMethod` + 443 条 `DataRow`；Host.Core 79 文件、77 类、468 + 5 + 31）。反射展开用例 Core **1888**（1887 通过 + 1 不确定）、Host.Core **496**；上批所用窄口径运行器只识别 `TestMethodAttribute`、漏掉 `DataTestMethod` 的 318/11 条 DataRow 展开，故报 1569+1 与 485（加首批新增 5 = 490）。本批用完整口径运行器复跑：Core **1887 通过、1 不确定、0 失败**，Host.Core **505 通过、0 失败**（496 + 首批 5 + 本批 4）。vstest 本机仍因沙箱回环拦截 testhost 连接超时中止（90 秒），CI 以 vstest 全量为准；WPF 待 CI Windows 作业。
- 合并 diff 检查：相对远程 `52fe1d0` 共 9 文件（首批）+ 本批文件，无文件删除；删除行仅 HANDOFF `latest` 锚点移动与会话刷新 Clear 重建 3 行。GPT/DeepSeek 的 PC-04/05/06/07 验收记录完整保留，电脑验证 **6/22** 不回退，部分验证不标完整通过。首批修复未推送、未实机复测，不标记通过。
- ④自动材料（离线实现）：新增 `HostAutomaticRouteMaterialWorkspace` 与一键激活入口。机场项目编号由已核验映射账本按 ICAO 唯一解析（重复/未核验不猜），离场/进近席位取正式频率计划，导航版本由 OFP AIRAC 周期生成并标注未验证，航路点按已核验机场坐标派生的城市锚点自动划分区调责任（超 600 km 或等距歧义 fail-closed），逐段 ACC 声明与审核包 JSON/SHA-256 内部确定性生成并经严格加载器自检。普通用户不再填写机场编号、席位、导航版本、责任席 JSON 或审核包；手填入口保留为调试。边界：自动审核包是项目内部材料、非独立外部审核，导航身份仍未验证，未实机复测，PC-07 不标记通过。
- PC-01 验收标准按 lin 最新要求维持 **270 个机场全部有效映射**，不降低、不虚报。现状预计 171 已核验（官方 71 + 模拟器 100，待新账本重跑确认）、3 冲突（安阳红旗渠游戏为旧殷都址、烟台蓬莱为莱山旧址、十堰武当山设施无跑道）、96 游戏无设施，距标准差 **99**，PC-01 未通过。
- 剩余 99 处理方案（待 lin/GPT 审核，未实施）：①先以最新 MSFS 内容更新与已装地景全量复扫，确认 96 个确实缺失，排除扫描范围/版本遗漏；②十堰单独核查原始设施跑道数据来源，能补齐可信几何才绑定；③安阳/烟台旧址不得冒绑新机场；④对确实缺失者自建合法可分发的项目机场设施包（自有坐标/跑道/滑行/机位几何、唯一标识、来源与合成属性明示，不复制付费地景），安装后复扫并以模拟器身份绑定；⑤逐机场验收：标识唯一、坐标一致、跑道≥1、Host 当前机场识别与目的地解析通过、地景目视抽查。替代绑定到邻近既有机场、或无设施的虚拟身份层，均不计入现行“有效映射”标准，除非 lin/GPT 另行修订验收定义。
- 待推送：相对远程 `52fe1d0` 的全部本地变更（首批 9 文件 + 本批自动材料/测试/文档），等 lin 批准后推送并看 CI；推送前再同步远程最新 main 并复查 diff。

## 2026-12-30 · 全面接管首批：同步远程与连接/会话缺陷修复（离线，未实机验证）

- 基线同步：远程 main `52fe1d0`（GPT PC-04/05/06/07 部分验证记录）与本地 PC-01 分类合并，合并提交 `7c730f0`；五份文档并集保留双方记录，电脑验证 **6/22**（PC-02/03/04/15/19/22 通过，PC-05/06/07 部分验证）不回退，部分验证不标完整通过。
- 修复②连接路径记忆与状态反馈：新增 `HostBridgeConnectionSettingsStore`，上次有效 Bridge 路径与初始席位持久化到 `%LOCALAPPDATA%\ChineseAiAtcPro\bridge-connection.json`，重启 Host 自动恢复；失效路径自动清空不假装可连；浏览选择与成功连接时保存。
- 修复①一键连接（离线部分）：无记忆路径时自动发现 Host 同目录或 `bridge/` 子目录的 `ChineseAiAtcBridge.exe` 并预填，统一打包后可一键连接；不猜测其他位置。打包产物本身与合法依赖清单待 Windows 侧组装验证。
- 修复③飞行计划激活后会话选择丢失：`HostSessionWorkspace.Refresh` 改为原地对账（不再 Clear 重建），未变更摘要保留实例身份；统一飞行计划窗口关闭后恢复同一航空器选择；路线预览在仅一个会话时自动选中。PC-07 记录的“计划已激活仍报无计划、手动重选恢复”待实机复测，不预填通过。
- 未完成：④机场编号/区调/导航/审核材料全自动、⑤自动复诵/转频/滑行/地图完善、PC-05 滑行路线/绿色箭头/HUD、PC-06 真实复诵与自动转频、PC-07 自动区调与完整放行、PC-08 机模兼容、PC-09 起按清单，均为后续批次。
- PC-01 DeepSeek 实机清单：①拉最新 main 用原始 inventory/summary 重跑 `apply-simulator-identities` 生成独立账本，报告实际分类（预计 171 已核验/3 冲突/96 不可用）；②Host 导入新账本，171 机场自动识别与目的地解析全量验证，负样例 ZHAY/ZHSY/ZSYT/ZZZZ 拒绝；③地景目视抽查（含审核绑定样本成都天府、昆明长水、青岛胶东、长春龙嘉与不可用样本）；④Host WPF 界面截图。完成前 PC-01 不通过。
- 测试：Core 1569 通过、1 不确定、0 失败；Host.Core 490 通过、0 失败（进程内 MSTest 运行器，沙箱回环限制，DataRow 展开口径与 vstest 不同，CI 以 vstest 全量为准；WPF 待 CI Windows 作业）。新增 5 用例：路径记忆/失效清空/非法路径拒绝/同目录与子目录自动发现/会话刷新保身份。

## 2026-12-30 · PC-07 真实 SimBrief 计划与区调预览部分验证

- PC-07 部分实测：正式项目频率计划 0.6.0 加载，空计划拒绝放行；真实 SimBrief 计划 ZBAA→ZGGG、备降 ZGSZ、巡航 36100 ft、38 个 OFP 导航日志点读取成功，呼号 N261SB 与本机 N7378B 不一致时拒绝且当前计划不变；重生成呼号匹配的计划后 sim:user 显示活动计划 #2，手动重选本机会话后航线预览正确读取计划，缺审核航线包时拒绝放行。
- 联动缺陷：计划已激活后首次打开路线预览仍报无计划；重新选中 sim:user 后恢复。代码路径中 HostSessionWorkspace.Refresh 清空重建会话集合，MainWindow.RoutePreviewButton_Click 依赖 SessionGrid.SelectedItem；可能导致选择丢失，需保留同一会话选择并防止跨会话误绑定。当前计划放行仍需人工提供项目机场编号、导航版本、进离场席位、审核包及 SHA-256，未实现自动确定逐段 ACC 和频点/真实导航身份校验。
- PC-07 未通过完整项；实际 SID/STAR、AIRAC 兼容、逐段区调、审核通过的放行与改航、FMS/COM 实际执行均待验证。只补录文档，未修改源码/机场映射数据、未重跑 CI；电脑验证仍 6/22，完整产品验收 0/44。 主分支 3762987 的文档再次覆盖 5e758f0 中 PC-04/05/06 历史证据及计数；本次恢复完整已验记录，保留 PC-01 新分类和实际 161/270 报告（预计 171/270 仍待新账本重跑），PC-01 不勾选。 详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-30 · PC-06 复诵与转频设置实机部分验证

- PC-06 部分实测：自动复诵/自动转频设置保存，手动点击/手动转频模式关闭重开保留，按键复诵/自动转频选项及窗口内 F9 无待复诵指令时拒绝、播报未开始。未验证有真实待复诵指令时的三种成功复诵、全局快捷键、原频道复诵后自动 COM 调谐/活动频率确认与换席，未验证失败保留原席或并席组；完整 PC-06 不勾选。
- 连接体验问题：重启 Host 后 Bridge 路径空白、一键连接要求手动输入已有 Bridge exe 绝对路径（Host 预览包与 Bridge 分离）；后续进入复诵窗口。复诵窗口曾显示“Bridge 进程已变化，旧通话与播报已取消”，原因未定位，不判定已发生意外重启。待修复自动发现/有效配置记忆、合规一体化交付及连接状态反馈。
- 仅补录文档，未修改源码、机场账本或其他验收结论，未重跑 CI。电脑验证仍 6/22，完整产品验收 0/44；PC-01 由 Muse 继续负责。 详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-30 · PC-05 ZBAA 2D/3D 地面图实机部分验证

- PC-05 部分实测：用户原始 ZBAA 设施扫描经转换导入现有 2D/3D 地面图，1885 可绘几何（跑道 3、路径组合 1498 对应 5378 原始 type=4 边、机位 384），2D 本机投影/适配及缩放、3D 自动回退/生成/缩放与视角变化得到截图证据。机坪无原始多边形正确告警；原扫描没有采集 UTC，归档读取时间非实时采集。
- 问题与待测：2D 标签严重重叠、初次适配裁切但手动适配恢复，3D 本机因未连接或无新鲜遥测未显示，原因未定位；真实滑行路线、绿色箭头、HUD 和等待/转弯提示等仍待开发及验证。PC-05 不勾选，详细证据、文件哈希及转换边界见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- `e0a7016` 中 PC-04 旧文档覆盖了已提交的 `79ee05a` 复测记录，本次恢复该记录及当前统计，保留 PC-01 方案 A 模拟器身份实现和全部相关记录、不修改代码/数据。电脑验证仍 **6/22**（PC-19、PC-15、PC-02、PC-22、PC-03、PC-04），当前可开始 PC-01（Muse）/PC-20（真实端点）；PC-05 完整验收等待剩余开发，开发统计和完整产品验收 0/44 不变。本次未重新运行 CI。

## 2026-12-30 · PC-04 ZBAA 默认地景目视复测通过

- PC-04 首次 SDK ZBAA 设施读取结果 complete：3 跑道、5009 滑行节点、6524 滑行路径、384 机位、106 廊桥记录。用户随后进入 ZBAA 并确认默认地景，三张实机截图可见三条平行跑道、滑行网络、机坪、远机位、廊桥及机场名称标记，完成单机场抽样目视核对。PC-04 在该范围通过。
- 证据及细节见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。40 条廊桥/机位关联保持未知；未逐个核对全部设施、未独立读取地景包 ID 或本机 summary.md，不声明第三方地景兼容或机场映射全覆盖。仅补录文档，未改源码、机场数据或其他结论，未重跑 CI。
- 当前电脑验证 **6/22**（PC-19、PC-15、PC-02、PC-22、PC-03、PC-04）。PC-01 仍由 Muse 处理；PC-05 按顺序为下一项，但只有离线地图可先测，完整滑行路线/绿色箭头/HUD 等须继续开发；PC-20 有真实端点与凭据时可独立验证。当前可开始 2 项（PC-01、PC-20）；开发统计 44 模块 17/26/1/0、140 项 71/67/1/1、完整产品验收 0/44、`LIVE_MSFS_VALIDATION=NOT_RUN` 不变。

## 2026-12-30 · PC-01 完成审核：13 条冲突逐条结论与审核绑定（离线完成，未通过）

- Region 语义证据：528 根清单统计 521/528 的 Region 等于标识前缀；仅 7 条例外——6 条 ZU 标识 Region=ZP（成都双流/天府、贵阳、重庆、拉萨、西昌，均西南地区，ZP 为昆明情报区一带）与 ZBLA Region=ZY（海拉尔地理属东北）。结论：Region 是地理/地景区域字段，不是身份键；逐机场审核后保留原始 SDK Region 原值绑定模拟器身份，不改数据、不宣称官方身份。
- 审核绑定 10 条（固化 `ReviewedBindings` 表，matchBasis=`reviewed-conflict-binding`，证据摘要绑定、Region/名称与审核表不符 fail-closed、篡改拒绝）：Region 地理区域 7 条 ZBLA 呼伦贝尔海拉尔、ZULS 拉萨贡嘎、ZUCK 重庆江北、ZUXC 西昌青山、ZUGY 贵阳龙洞堡、ZUUU 成都双流、ZUTF 成都天府；新机场址旧名称 3 条——ZYCC 设施坐标 43.998/125.688 与长春龙嘉一致（大房身为旧名）、ZPPP 25.105/102.942 与昆明长水一致（巫家坝旧址在 102.74 一带）、ZSQD 36.362/120.088 与青岛胶东一致（流亭旧名）。其中 ZUGY/ZUUU/ZUTF/ZYCC 为官方轨冲突，审核绑定只绑模拟器身份，官方身份仍未核验、不覆盖官方成果。
- 保持不绑定 3 条：安阳红旗渠 ZHAY 设施坐标 36.134/114.340 为旧安阳殷都机场，红旗渠机场（ZHQQ，2023 年启用）在 35.871/114.462，不同机场址；烟台蓬莱 ZSYT 设施为莱山旧址，与蓬莱机场不同址；十堰武当山 ZHSY 设施在武当山机场址但扫描跑道数为 0，设施不完整不能绑定。别名表由 41 条修正为 39 条，安阳/十堰移入冲突表。
- 不可用 96 条逐条复核：92 条候选扫描无模拟器设施候选 + 4 条有官方 ICAO 无 SDK 根（ZHEC 鄂州花湖、ZHES 恩施许家坪、ZSGZ 赣州黄金、ZUZY 遵义新舟）；528 根中无同名设施，明确记 unavailable，不虚报覆盖。按地区分布：西南 25、中南 16、华东 13、新疆 11、华北 10、东北 9、西北 9（登记内 93 条口径）加排除 3 条。
- 预计分类（Windows 重跑为准）：已核验 171/270（官方 71 + 模拟器 100）、冲突/歧义 3、不可用 96，合计 270，pending 清零。270 个机场全部分类有据：绑定有证据摘要，冲突/不可用逐条记录原因。
- PC-01 验收口径：270 全部分类有据 + 绑定机场 Host 导入/自动识别/目的地解析实机验证 + 冲突/不可用明确记录 + 地景目视抽查 + WPF 界面截图。离线部分已完成；实机剩余项（DeepSeek 清单）：①拉新 main 用原始 inventory/summary 重跑 `apply-simulator-identities` 生成独立账本并报告实际分类（预计 171/3/96）；②Host 导入新账本，171 机场自动识别与目的地解析全量验证，负样例（ZHAY/ZHSY/ZSYT/ZZZZ）拒绝；③地景目视抽查（至少含审核绑定 10 条中的成都天府、昆明长水、青岛胶东、长春龙嘉与不可用样本）；④Host WPF 界面截图。以上完成前 PC-01 不通过，不预填通过；电脑验证 5/22，完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 测试：Core 1887 通过、1 跳过、0 失败；Host.Core 496/496（进程内 MSTest 运行器，沙箱回环限制，CI 以 vstest 全量为准，WPF 待 CI Windows 作业）。新增审核绑定用例（Region 不符拒绝、绑定后篡改 Region 审计拒绝）。

## 2026-12-30 · PC-01 方案 A 实机重跑实际结果（161/270，未通过）

- 账本重跑：Windows 侧（DeepSeek）在 main `e0a7016` 用原始 inventory/summary（SHA 未变）运行 `apply-simulator-identities`，生成独立账本 `source-identity-ledger-e0a7016-20261230.json`（753,971 字节，SHA-256 `7787922610B8C07BA397651B71E9AC8717762F8E6FBB1E15C7D4BF896FC66427`，原始扫描数据未上传仓库，未覆盖内置基线）。账本状态 `mapping-review-required`。
- 实际分类：已核验 **161/270**（官方身份 71 + 模拟器设施身份 90）；官方待处理 4（ZYCC 长春龙嘉 SDK 旧名、ZUGY 贵阳龙洞堡/ZUUU 成都双流/ZUTF 成都天府 Region 冲突）；冲突/歧义 9（安阳红旗渠坐标冲突、昆明长水/青岛胶东/烟台蓬莱旧设施名、拉萨贡嘎/重庆江北/呼伦贝尔海拉尔/西昌青山 Region 冲突、十堰武当山设施无跑道），均不绑定、保留原始 SDK 数据；不可用 96，明确记录不虚报覆盖。161+4+9+96=270。
- 与离线预计差异：预计上限 163/270，实际 161，少 2 条——安阳红旗渠（坐标冲突）与十堰武当山（设施无跑道）在真实扫描证据下记 ambiguous，未强制匹配。
- Host 实机验证：新账本已导入实际用户账本路径 `%LOCALAPPDATA%\ChineseAiAtcPro\msfs-airport-mapping.json`，`LoadActive` 计数 270/161/71/90/4/9/96 与账本一致；当前机场自动识别 161/161 正确，真实遥测样本识别 ZBAA 北京首都国际机场（CN-APT-0017）距离 0.52 NM，模拟器身份样本 ZSOF 合肥新桥识别正确；目的地解析 161/161 正确；负样例 12/12 拒绝（ZUUU/ZUTF/ZUGY/ZYCC/ZPPP/ZSQD/ZSYT/ZULS/ZUCK/ZBLA/ZUXC/ZZZZ 均返回 null）。
- 边界：Host WPF 界面截图未取得（UI 控制审批超时，验证基于实际发布 Host 二进制生产 API 与真实用户账本路径）；地景目视核验仍为 0。PC-01 仍未通过，不预填通过；电脑验证 5/22 不变，完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 边界：Host WPF 界面截图未取得（UI 控制审批超时，验证基于实际发布 Host 二进制生产 API 与真实用户账本路径）；地景目视核验仍为 0。PC-01 仍未通过，不预填通过；电脑验证 6/22（恢复 PC-04 已验记录），完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-30 · PC-01 方案 A 模拟器身份核验机制（离线实现，未通过）

- 规则调整（lin 指令）：恢复项目最初方案 A，以 MSFS 2024 游戏内实际机场设施为运行基础、自建空管体系，现实民航官方 ICAO 资料不再是模拟器机场绑定的强制前置条件；停止大规模搜索官方代码表。现有 71 条官方身份核验成果保留，4 条官方轨冲突（ZUGY/ZUUU/ZUTF Region 冲突、ZYCC SDK 旧名）不变。
- 身份区分：账本证据新增 `identityKind`（`official-identity` / `simulator-facility-identity`）与 `simulatorIdentityEvidence`，账本新增派生计数 `officialIdentityVerifiedCount` / `simulatorIdentityVerifiedCount`；Schema 同步。旧账本（无 identityKind、旧证据摘要）仍可加载校验，计数加载时重算；模拟器条目证据摘要覆盖新字段，篡改 fail-closed。模拟器身份不宣称游戏标识等于官方 ICAO 代码。
- 新机制 `SimulatorFacilityIdentityMapping`（规则 `simulator-facility-identity-v1`）与官方阶段共用同一严格扫描解析（完整全球清单、候选范围、原始 SHA 绑定、设施结果完整、坐标一致）。绑定条件：精确同名唯一或 41 条固化别名表、Region 等于标识前缀、标识为 Z 开头四字母、无明确国别冲突、设施至少一条跑道、证据摘要绑定。官方参考机场不被模拟器阶段触碰。
- 离线分类（528 根清单复算，设施完整性/国别以 Windows 重跑为准）：官方轨 75（71 已核验 + 4 冲突）；模拟器可绑定预计 92（精确同名 51，含 ZSOF 合肥新桥；别名 41）；冲突 7（ZBLA/ZULS/ZUCK/ZUXC Region 冲突，ZSYT 莱山/ZPPP 巫家坝/ZSQD 流亭为旧机场设施），逐条保留原始 SDK 数据记 ambiguous；不可用 96（92 无候选 + ZHEC/ZHES/ZSGZ/ZUZY 无 SDK 根），明确记录 unavailable 不虚报覆盖。预计上限已核验 163/270、冲突 11、不可用 96，实际以重跑为准。
- CLI 新增 `apply-simulator-identities`：先官方阶段再模拟器阶段，一次生成独立账本，不覆盖基线/已有账本。Host 导入校验、当前机场自动识别、目的地解析均只接受 verified 条目，模拟器身份绑定后可被识别/解析，ambiguous/unavailable 永不猜测。覆盖报告分列官方/模拟器核验数。
- 测试：Core 1568 通过、1 不确定、0 失败；Host.Core 485 通过、0 失败（进程内 MSTest 运行器，沙箱回环限制，CI 以 vstest 全量为准）。新增 5 用例覆盖分类、Region/无跑道冲突、篡改拒绝、旧账本兼容、别名/冲突表唯一性。
- 边界：本机无原始扫描文件，未生成新账本；账本重跑、Host 实际导入与当前机场识别实机验证待 Windows 侧 DeepSeek 执行。PC-01 未通过，不预填通过；电脑验证 5/22（PC-03 已通过，保留 GPT 记录 `0d1f9c3`），完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-30 · PC-03 第二机模实机验收通过

- PC-03：用户实测 MSFS 自带 737 MAX 8，交付 Host `ffcdb12` / Bridge `96eb471`（补本机 SDK SimConnect.dll 后连接）。COM1/2 主备频率与驾驶舱一致；8.33 kHz 118.005 与 25 kHz 上界 136.975 精确回读；飞行中手调 136.975→118.025 明确显示人工确认；Host 主动调谐 118.050 获接受（id 1、代次 1）且驾驶舱/Host 回读一致。结合此前 A321 的读写及拒绝路径实测，PC-03 通过。
- 证据为用户回传的实机截图；详细记录及截图文件名见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。未独立读取本轮 Windows 环境版本/二进制哈希或本机 summary.md；未修改源码、机场数据或其他任务结论，未重新跑 CI；完整自动移交、全局热键、8.33 写入未验。
- 当前电脑验证 **5/22**，已通过 PC-19、PC-15、PC-02、PC-22、PC-03；仍可开始 PC-01、PC-04、PC-20。PC-01 由 Muse 继续，下一项 PC-04 场景目视核对；开发统计 44 模块 17/26/1/0、140 项 71/67/1/1、完整产品验收 0/44、`LIVE_MSFS_VALIDATION=NOT_RUN` 保持不变。

## 2026-12-30 · PC-01 71/270 账本确认、50 条官方来源批量查与 133 条别名匹配（离线，未通过）

- 账本确认：Windows 侧在 main `d9850a7` 用原始 inventory/summary（SHA 未变）重跑 `apply-mainland-identities`，独立账本 `source-identity-ledger-d9850a7-20261230.json`（351,043 字节，SHA-256 `75F05E6864E3766D24746FE9D620F37E1DC911A597C066B91B0607D5E4ABC486`，原始扫描数据未上传仓库）。正式核验 **71/270**（新增通过 ZBYC 运城、ZBDT 大同云冈、ZBER 二连浩特），199 待处理；冲突 4 条不变（REGION_CONFLICT ZUGY/ZUUU/ZUTF、SDK_NAME_CONFLICT ZYCC）；未覆盖内置基线，PC-01 未通过。
- 50 条精确同名 sdkCandidate 官方来源批量查：录入 0 条。已查且不覆盖国内机场的官方来源——CAAC AIP CHINA AD 1.3（2025-9-1，EFF2510011600）只列国际机场；NAIP 国内航空资料汇编为非公开资料；ICAO Doc 7910 Location Indicators 为付费出版物、无公开全量表；ICAO APAC ANP/AOP 表（2024/2021/June 2026）不覆盖国内机场；民航局/空管局站内与机场集团官网未见批量四字代码表。非官方列表（维基等）不作录入依据。登记文件逐条 `officialSourceSearch` 注明已查来源；其中吐鲁番交河 SDK 代码 ZWTP（非官方列表作 ZWTL）、佛山沙堤 ZLUU（非官方列表作 ZGFS 且 Region ZL 与广东分区不符）标记疑似非官方 SDK 代码，未核实前不录入。
- 133 条无精确同名别名匹配：用 528 根做去“国际/机场”后缀互为包含（城市名/专名别名）与英文名唯一匹配，新登记 41 条 `sdk-alias-match-pending-official-icao`（含十堰武当山 ZHSY 英文名、日喀则和平 ZURK 英文名），逐条 `matchMethod` 注明匹配方式；阿拉善右旗巴丹吉林→吉林机场为包含假阳性已排除，多候选/歧义未登记。剩余 92 条仍无 SDK 候选。别名登记仅为 SDK 设施证据，官方 `icao`/`source`/`edition` 仍为 null，不录入 References。登记文件现 184 条：1 条 ZHEC 无根 + 50 精确同名 + 41 别名 + 92 待处理，75 参考 + 184 登记 + 11 排除 = 270。
- 测试：登记分类更新（184 条构成、41 别名候选唯一且不与参考重叠、50 精确同名逐条已查来源注明、75+184+11=270 分区）。本地 Linux 进程内 MSTest 运行器：Core 1563 通过、1 不确定（权限环境 Assert.Inconclusive）、0 失败；Host.Core 485 通过、0 失败（运行器 DataRow 展开计数与 vstest 口径不同，CI 以 vstest 全量为准）。沙箱拦截回环 TCP，vstest 无法连接 testhost，以进程内 MSTest 运行器执行同一批测试程序集；WPF 留待推送后 CI Windows 作业。
- 边界与下一步：正式核验 71/270，剩余 199，PC-01 未通过，电脑验证 4/22，完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。50+41 条候选需官方 ICAO 身份来源（NAIP 或民航管理部门/机场运营方官方表，公开渠道暂未找到）才能录入；92 条另需 SDK 名称证据；ZHEC 需 SDK 出现根记录。本地提交，未推送。


## 2026-12-30 · PC-01 68/270 账本核对与 528 根匹配 187 机场（离线，未通过）

- 账本核对：Windows 侧在 main `a5c0a3c` 用原始 inventory/summary 重跑 `apply-mainland-identities` 生成独立账本 `source-identity-ledger-a5c0a3c-20261230.json`（342,966 字节，SHA-256 `3DF5E514770C56FAB409F439E2CBC35D071E0F2BD5126E6751DC454025447EE8`，原始扫描数据未上传仓库）。逐条核对：68 verified、202 pending，与 72 条参考一致——68 条已核验的 ICAO 与参考表逐条相同，剩余 4 条即 REGION_CONFLICT ZUGY/ZUUU/ZUTF（SDK Region=ZP）与 SDK_NAME_CONFLICT ZYCC（SDK 旧名大房身机场）。正式核验由 9/270 更新为 **68/270**，剩余 202；未覆盖内置基线，PC-01 未通过。
- 528 根匹配：用导出的 528 个 SDK 候选根（`msfs-mainland-528-roots.jsonl` SHA-256 `A64769958CF8839929FE20A4C5282CE725ED799B3BFEABE2E85CF4C3A16C2863`）批量匹配 187 条未覆盖机场。目录无坐标字段，只做名称/ICAO/Region 交叉。4 条已有 CAAC AIP CHINA AD 1.3 官方 ICAO 中，ZBDT 大同云冈（SDK 名云冈机场）、ZBER 二连浩特赛乌素（SDK 名二连浩特赛乌苏国际机场）、ZBYC 运城盐湖（SDK 名运城关公机场）在 528 根中有唯一根且 Region 与 ICAO 前缀一致，已录入 `MainlandScopedAirportMapping.References`（新增 CAAC AD 1.3 来源/版本常量，Schema 枚举同步），参考表 72→75 条；ZHEC 鄂州花湖国际机场在 528 根中无根记录，保持待处理。
- 183 条无官方 ICAO 来源不录入：现有规则要求 `curated-official-identity-reference`，MSFS SDK 扫描是设施证据、不是官方身份表，不得冒标官方来源降低标准。其中 50 条与 SDK 根 name64 精确同名且唯一、Region 与候选 ICAO 前缀一致，登记为 `sdk-exact-name-match-pending-official-icao` 并记录 `sdkCandidate`（icao/name/region/lat/lon），官方 `icao`/`source`/`edition` 仍为 null；133 条无精确同名根（别名/旧名/英文名/新机场未建模均未猜测）。登记文件更新为 184 条：1 条 `official-icao-no-sdk-root`（ZHEC）+ 50 + 133，75 参考 + 184 登记 + 11 排除 = 270。
- 测试：参考表 75 条构成（13 June 2026 + 42 2024 + 17 2021 + 3 CAAC AD 1.3）、CAAC 来源机场核验与 JSON 往返、184 条登记分类与 sdkCandidate 唯一性/不与参考重叠、75+184+11=270 分区。本地 Linux：Core 全量 1881 通过、1 不确定（权限环境 Assert.Inconclusive）、0 失败；Host.Core 496/496。沙箱拦截回环 TCP，vstest 无法连接 testhost，以进程内 MSTest 运行器执行同一批测试程序集；WPF 留待推送后 CI Windows 作业。
- 边界与下一步：3 条新录入尚未经真实扫描重跑，正式核验仍为 68/270（预计上限 71/270 以 Windows 重跑新账本为准），剩余 202，PC-01 未通过，电脑验证 4/22，完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。50 条 sdkCandidate 需官方 ICAO 身份来源（NAIP 或民航管理部门/机场运营方官方表）才能录入；133 条另需 SDK 别名证据；ZHEC 需 SDK 出现根记录。本地提交，未推送。

## 2026-12-30 · PC-01 剩余 187 机场结构化待处理登记（离线）

- 基线 `d385a53`，仅 main，未推送。新增 `data/pc01-uncovered-airport-candidates.json`：270 条目录减去 72 条参考、11 条排除冲突后的剩余 187 条逐条登记（`airportRecordId`/`catalogName`/`status`/`icao`/`sdkName`/`source`/`edition`），文件头含 `schemaVersion`/`generatedFrom`/`counts`/`nextStep`。本轮新增录入 `MainlandScopedAirportMapping.References` 0 条，累计参考仍 72 条；187 条均无 SDK 名称证据，`sdkName` 一律为 null，未猜测、未录入 References。
- 分类：4 条 `official-icao-pending-sdk-name`——CN-APT-0081 大同云冈国际机场 ZBDT、CN-APT-0242 二连浩特赛乌素国际机场 ZBER、CN-APT-0053 运城盐湖国际机场 ZBYC、CN-APT-0212 鄂州花湖国际机场 ZHEC，来源为 CAAC AIP CHINA AD 1.3 机场索引 2025-9-1 版（EFF2510011600，CAAC 发布，公开镜像 PDF 链接记在 JSON 的 `source` 字段）；183 条 `pending-official-icao-and-sdk-name`，`icao`/`source`/`edition` 均为 null（不在 AD 1.3：国内机场在 NAIP，无公开官方全量四字代码表；民航局运输机场名录只有名称无代码；GB/T 44379-2024 只有 IATA 三字码）。交接官方材料（2024 ICAO 表、2021 AOP I-1、2025 示例表、AP30-35 附录）均不覆盖这 187 个。
- 新增 Core 测试 2 用例（`MainlandScopedAirportMappingTests.UncoveredCandidates_*`，测试工程同步把该 JSON 复制到输出 `data/`）：恰 187 条且 ID 唯一、与 `data/airport-catalog.json` 名称一致、与 72 条参考及 11 条排除冲突 ID 无交集、72+187+11=270 与目录全集相等、4 条官方 ICAO 精确值与来源/版本、其余 `icao`/`sdkName` 为 null。本地 Linux 测试：Core 全量 1880 通过、1 跳过、0 失败；Host.Core 全量 496/496。本环境沙箱拦截回环 TCP，vstest 无法连接 testhost，测试以进程内 MSTest 运行器执行同一批测试程序集（子进程夹具需 `DOTNET_ROOT` 指向本机 SDK）；WPF 无法在 Linux 构建，留待推送后 CI 的 Windows 作业验证。
- 边界：本轮只是待处理登记，不生成账本、不改内置基线。正式核验仍为 9/270，PC-01 未通过，电脑验证保持 4/22，完整产品验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。下一步：Windows 侧导出 528 候选根的 `icao`/`name64`/`region`/`lat`/`lon` 清单后批量匹配（4 条核对 SDK 精确名称与 Region，183 条先取得官方 ICAO 来源再核对 SDK 名称）；证据齐全前不录入 References。

## 2026-12-30 · PC-01 机场映射第二批参考录入（逐机场来源/版本，离线）

- 基线 `644c028`，仅 main。`MainlandScopedAirportMapping.Reference` 增加逐条 `Source`/`Edition`：既有 13 条保持 ICAO APAC ANP Volume I June 2026 来源（旧账本 9 条已核验条目校验不变）；新增 59 条候选参考录入（42 条 ICAO 2024-06-25 “Aerodromes to be listed in Asia Pacific Air Navigation Plan”、17 条 APAC ANP Volume I 2020-12 修订 Table AOP I-1 China），参考表共 72 条。证据写入与 `IsValidAudit` 均按该机场自己的来源/版本校验，空值或篡改来源/版本 fail-closed（证据摘要同时覆盖）；`data/msfs-airport-mapping.schema.json` 的 `referenceSource`/`referenceEdition` 由单一 const 改为三来源/三版本枚举。
- 59 条已逐条核对：目录 ID/中文名一致、ICAO 唯一、SDK Region 等于 ICAO 前缀、SDK 精确名称（含 ZJQH 尾随空格、ZSYA/ZGDY/ZWSH 别名）按交接证据固定。冲突与版本错配机场未录入：ZBLA/ZULS/ZUCK/ZUXC（Region 冲突）、ZSYT（SDK 旧莱山位置）、ZSOF/ZPPP/ZSQD（旧资料版本错配）、ZHES/ZSGZ/ZUZY（无 SDK 候选根）；既有 ZUUU/ZUTF/ZUGY/ZYCC 冲突保持待处理，未改 Region/名称/坐标凑数。
- 本地 Linux 测试：Core 全量 1878 通过、1 跳过、0 失败（新增 5 用例：72 条构成与冲突排除、2024/2021/June 2026 三来源各自核验与 JSON 往返兼容、来源/版本篡改与空值拒绝）；Host.Core 全量 496/496。本环境沙箱拦截回环 TCP，vstest 无法连接 testhost，测试以进程内 MSTest 运行器执行同一批测试程序集；WPF 无法在 Linux 构建，留待推送后 CI 的 Windows 作业验证。
- 边界：本轮只是参考表与校验代码的离线准备。正式账本生成需 Windows 原始扫描文件（inventory/summary）重跑 `apply-mainland-identities`，本环境没有该文件，未生成新独立账本，内置基线与既有账本未覆盖。当前正式核验仍为 9/270；59 条录入后预计上限 68/270，须以真实扫描重跑结果为准。离线核验不等于 PC-01 实机通过，电脑验证保持 4/22，完整产品验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。剩余 187 个未覆盖机场待后续官方来源。

## 2026-12-30 · 飞行计划统一入口（SimBrief 读取 / 手动输入）

- 基线 `6efaecf`；功能提交 `e3e32eb`（`[windows-test] unify SimBrief fetch and manual flight plan entry`），自审补强提交 `d00a6e6`（细化网络/超时/XML/取消错误并拒绝歧义机型与导航日志标识），仅 main。
- 新增 Core 31 用例：`UnifiedFlightPlanValidationTests`（17：目录名/ID、手动来源、起降同一、缺/非法机场/呼号/高度/航路、无目录、手动不得冒充 SimBrief）、`UnifiedSimBriefUsernameReadTests`（14：单次确认无授权、纯用户名、无网络/超时/HTTP/XML/缺字段、重复/冲突字段、非法导航日志和来源不冒充实读）。新增 Host.Core 5 用例 `HostUnifiedFlightPlanWorkspaceTests`：两页未绑会话草稿、真正会话确认、确认/重放门槛、失效/错呼号会话、失败不覆盖当前计划、跨协调器版本、独立页签与取消。Windows Core 筛选组纳入两组新用例。
- 首轮 [CI #113](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52561042861) 的 [Linux job 162628051381](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52561042861/job/162628051381) / [Windows job 162628052542](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52561042861/job/162628052542) 均 success（Core 1857/1857、Host.Core 496/496、Windows WPF 0/0）；最后以 #114 为准。
- 最终 GitHub Actions [Acceptance CI #114](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201)：[Linux acceptance / job 162631788231](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201/job/162631788231) 与 [Windows acceptance / job 162631787717](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201/job/162631787717) 均 success。Linux 全量 Core **1861/1861**、Host.Core **496/496**（均 0 失败、0 跳过）、Python 11/11、C++ 推出协议通过；Windows Host.Core **496/496**，38 组 Core 定向筛选合计 1162 次通过、1 次跳过、0 失败（组间可能有重叠，不作为独立测试总数），WPF Host Release **0 警告 0 错误**，C++ 推出协议、官方 SDK Bridge 原生编译与打包成功。执行环境没有 .NET SDK，未运行本地 .NET/WPF 测试；XAML XML 解析和 Git 差异检查不是构建/测试通过证据。
- 真实 SimBrief 网络/账号所有权、实际 Windows UI 操作、真实音频、MSFS 2024 与 COM 未验证；`LIVE_MSFS_VALIDATION=NOT_RUN`。不改地图、广播、ATIS、管制区划、账户或数据、PC_VERIFICATION，不引入 X-Plane 或其他平台；2-16 .flt 格式研究阻塞状态不变，无 2-17。统计不变：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44。等待主控验收。

## 2026-12-29 · 2-16 MSFS 2024 .flt 格式调研（功能阻塞）

- 本卡仅研究：核对官方 SDK 与两个真实公开 2024 保存样例（无活动计划、无航点），缺少携带完整计划的正向原生样例，未实现解析器。详见[完整调研与两份样例对照](MSFS_FLT_FORMAT_RESEARCH.md)。
- 新增 Core 测试 0，Host.Core 测试 0；没有新增功能或执行本卡本地 .NET/WPF 测试（环境无 SDK），不触发新功能 CI。原 2-15 [CI #112](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208) Linux/Windows success 为基线，不视为 2-16 通过。
- 今后仅在字段与样例可核实后补正常、缺字段、格式/超限、重复/未知键、活动/请求计划和四源确认回归。不造正向样本来代替验证。LIVE_MSFS_VALIDATION=NOT_RUN。

## 2026-12-29 · 2-15 3D 机场地面图（离线，2D 备用）

- Core `AirportGround3DTests` 新增 28 项：宽度/厚度/网格顶点与索引、闭合边与三角形绕向/体积、折线斜切转接、凹多边形两种绕向与面积、共线中间点、点/面机位、缺尺寸/不可靠/非法坐标及形状、资源限制整场不截断、相机 fit、正交投影、北向、旋转/平移/缩放和边界。
- Host.Core `HostAirportGround3DWorkspaceTests` 新增 13 项：默认/缺尺寸回退、严格 2D 导入后的四层网格、排除不可靠几何、部分缺尺寸警告、非法参数清除旧场景、手动 2D 与确定性初始化失败回退/显式重试、换图/修改参数/拒绝导入失效、无可靠几何、同一 Bridge 投影/断开/过期/超界/无效样本不出现 3D 本机、原文件导入/另存不含显示参数或遥测。测试使用合成夹具，不发布机场数据。
- 首轮 [CI #111](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548100197) 的 [Linux job 162582986890](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548100197/job/162582986890) 与 [Windows job 162582987368](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548100197/job/162582987368) 均因新增 Core 测试夹具缺 shape 参数（CS7036）失败；已按修复提交更正，最终以 #112 为准。
- CI Linux 全量 Core **1830/1830**、Host.Core **491/491**（0 失败、0 跳过），Python 11/11；Windows Host.Core **491/491**，Core 38 组筛选回归合计 1131 次通过、1 次跳过、0 失败（组间可能重叠，不是独立测试总数），WPF Host Release **0 警告 0 错误**。本执行环境无 .NET SDK，未运行本地 .NET/WPF 测试；源代码差异检查、XAML XML 解析及用例静态计数不计作测试通过。
- 最终 GitHub Actions [Acceptance CI #112](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208)：[Linux acceptance / job 162584972102](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208/job/162584972102) 与 [Windows acceptance / job 162584971621](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52548682208/job/162584971621) 均 success。
- 只做离线可视化，无实际设施宽度/高程、外部素材、地图瓦片、卫星图、WebView2/CDN/NuGet 新依赖、不读取 MSFS 内部数据或直接调用 SimConnect/COM。条带由操作员显示尺寸生成，转接是绘制近似；重叠的共面条带/平台不是测绘边界的合并，真实绘制/相交显示效果、鼠标/UI 实际操作、设备兼容、真实 MSFS 设施和遥测叠加仍需 PC 验证；本卡未进行这些实机或 Windows 人工验证。
  `LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-29 · 2-14 2D 机场地面图（离线）

- 新增 `AirportGroundMapTests`（49 项）：全部四层及两种机位形状、未知和重复属性（含转义/大小写）、无效 JSON/来源/时间、未知层与重复 ID、点线面拓扑、自交/退化/倒退边、无可靠/缺失几何、坐标边界/溢出、超限输入、WGS84 米制投影和经度跨界、缩放锚点/平移/北向/比例尺。
- 新增 `HostAirportGroundMapWorkspaceTests`（17 项）：默认/拒绝状态、文件导入/另存往返及保留来源和排除几何、严格 UTF-8/字节上限、失败保存保留地图、本机仅从匹配的 Bridge 遥测投影、过期/断开/进程不一致/无几何/超界、错误来源/类型/代次/序号/重复坐标属性/暂停时隐藏。测试夹具坐标仅用于离线结构测试，未作为机场数据发布。
- CI Linux 全量 Core **1802/1802**、Host.Core **478/478**（0 失败、0 跳过），Python 11/11；Windows Host.Core **478/478**，Core 38 组筛选回归合计 1131 次通过、1 次跳过、0 失败（组间可能重叠，不是独立测试总数），WPF Host Release **0 警告 0 错误**。当前执行环境无 .NET SDK，未运行本地 .NET/WPF 测试；已执行源代码差异检查、XAML XML 解析与测试用例静态计数，不计为测试通过。
- GitHub Actions [Acceptance CI #110](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52540272456)：[Linux acceptance / job 162555984365](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52540272456/job/162555984365) 与 [Windows acceptance / job 162555983700](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52540272456/job/162555983700) 均 success。
- 未导入任何真实机场几何、AIP 频率/程序或外部瓦片/卫星图；当前须由操作员提供带真实来源的本地几何文档。没有直接读取 MSFS 内部数据或调用 SimConnect/COM，未改旧地图及 Bridge；未验证真实 MSFS 设施、真实本机遥测叠加、Windows 人工 UI、3D 或游戏内引导。
  `LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-29 · 2-13 广播角色校正（离线）

- `CaptainAnnouncementServiceTests.EveryAnnouncementUsesExpectedRoleAndConfiguredChannel` 新增 12 个 DataRow 用例，显式覆盖全部枚举；不同角色配置不同频道及中英文 voice ID，逐个断言两条入队请求的角色、频道、语言和语音配置，模拟队列完成后无残留。原 `AutomaticPhaseAnnouncementIsBilingualAndDoesNotRepeat` 同时断言自动登机的中英文请求均为 Purser，保留文本/去重断言。
- CI Linux 全量 Core **1753/1753**、Host.Core **461/461**（均 0 失败、0 跳过）；Windows Host.Core **461/461**，Core 38 组筛选回归合计执行 1131 次通过、1 次跳过、0 失败（筛选组可能重叠，不是独立测试总数）；WPF Host Release **0 警告 0 错误**。本执行环境没有 .NET SDK，未运行本地 .NET/WPF 测试。
- GitHub Actions [Acceptance CI #109](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52521511403)：Linux acceptance（job [162491845458](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52521511403/job/162491845458)）与 Windows acceptance（job [162491845760](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52521511403/job/162491845760)）均 success。
- 仅验证离线角色、配置选择和队列；真实 TTS/音色、声卡播放、Windows 人工 UI、COM、MSFS 未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。未改其他广播文案、真实设备、账户、地图、频率或空域数据。

## 2026-12-29 · 2-11 离线导入 MSFS .pln 飞行计划（四源确认界面接入）

- 新增 Core `MsfsPlnFlightPlanParser`（`Parse(string?)`、`ParseFile(string?)`）：用禁止 DTD、2 MiB 上限的 XML 读取器解析 AceXML `FlightPlan.FlightPlan`；读取 `DepartureID`、`DestinationID`、`CruisingAlt`、`DepartureRunway`、`ArrivalRunway` 与 `ATCWaypoint@id`/`WorldPosition`（DMS 或十进制度、N/S/E/W；最多 500 点）。缺机场/高度/跑道或无效坐标保留为问题码，不补造；XML 无效、缺计划节点、无航路点、文件缺失或超限拒绝；`AiracCycle` 始终 null，来源声明明确未连接 MSFS 世界导航/未验证导航数据库身份与 AIRAC。新增 5 项测试。
- `FlightPlanConfirmationWindow` 增“导入 MSFS .pln 文件...”按钮（文件对话框选择本地 .pln），解析成功后把快照写入 `MsfsWorldNavigation` 并刷新四源/差异视图；失败只显示问题码，不改变已选/已确认状态。顶部说明改为可导入本地 .pln，仍不解析 .flt/机模 FMS、不读机模内部数据、不调用 SimConnect/COM。
- Host.Core 新增 1 项 `ImportedMsfsPln_FlowsIntoConfirmationAsMsfsSource`（解析 .pln → 四源确认 → 选择 MSFS 来源 → 确认，`NavigationIdentityValidated=false`）。
- 本地 Core **1741/1741**、Host.Core **461/461**、WPF Host Release **0 警告 0 错误**、Python 11/11；CI：GitHub Actions 运行 [52462855939](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52462855939) 的 Linux acceptance（job `162295687378`）、Windows acceptance（job `162295687807`）均 **success**。真实 MSFS/COM/TTS/音频、机模 FMS 格式、导航数据库身份与 Windows UI 未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`；统计不变（44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整验收 0/44）。下一项：继续补齐 FMS/.flt 离线导入与 2D/3D 地图等剩余离线范围。

## 2026-12-29 · 2-10 全国候机楼/登机广播与 ATIS 共享语音输出（离线）

- Core `TerminalAnnouncementServiceTests`（4 项）：开始登机/催促登机/到达的完整文案只使用传入航班、登机口与机场名；任一必填字段缺失时退化为不含未确认航班/登机口/地点的通用广播；到达场景忽略登机口；空请求、未知场景、过长字段拒绝。
- Core `AtisPlaybackCoordinatorTests` 新增 `DeviceCompletedPlayback_StopsBlockingManualReplayButNotAutomaticDedup`：共享设备完成播放（请求已从待播/活动队列移除）后不阻塞手动重播，但自动播报仍按版次去重。
- Host.Core `HostTerminalAnnouncementWorkspaceTests`（3 项）：从项目目录加载 270 个机场并接受入队（`AudioRole.TerminalAnnouncement`、普通优先级、请求号 `terminal-`、5 分钟过期）；缺字段走通用文案、未知机场返回 `TERMINAL_AIRPORT_NOT_FOUND`；取消待播后不再出现在音频队列。
- Host.Core `AtisSharedSpeechDeviceTests`（1 项）：ATIS 请求经共享 `HostSpeechWorkspace` 设备合成/播放至终态，终态后不卡手动重播。
- 本地 Core **1736/1736**、Host.Core **460/460**、WPF Host Release **0 警告 0 错误**、Python 11/11；CI：GitHub Actions 运行 [52452775326](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52452775326) 的 Linux acceptance（job `162262670700`）、Windows acceptance（job `162262670346`）均 **success**。真实 TTS/音频设备、候机楼硬件、COM、MSFS 2024 与 Windows UI 未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-29 · 2-6-R1 复诵快捷键统一与不确定语音人工确认

- Host.Core 新增 `Speech_MissingConfidenceOffersTranscriptForManualSendWithoutSubmitting`、`Speech_LowConfidenceOffersTranscriptForManualSendWithoutSubmitting`、`Speech_NonFinalTranscriptIsNotOfferedForReview`；验证缺置信度/低置信度不会自动提交或清除待复诵，人工发送识别文本后仍完成原许可复诵核对，非最终文本不提供人工稿。
- 人工复核约定：`ReadbackWindow` 的复诵触发键来自无线电面板快捷键（默认 F9），不是 PTT 键；`TranscriptNeedsReview` 只填文本不自动发送，新 PTT/会话切换/取消/断连/接管清理待确认稿。
- 本地 Host.Core **447/447**、WPF Host Release 0 警告 0 错误；[CI #101](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52380875418) Linux/Windows 均 success。仅离线可注入设备与文本回退；真实 Windows 音频/麦克风/全局快捷键/COM/MSFS 未验证。统计不变。

## 2026-12-29 · 2-6 Host 语音通话与复诵闭环（离线，待主控审查）

- 新增确定性 `OfflineHostSpeechDevice`（PTT PCM、STT 结果、记录原始 TTS 请求；设备开始及终态由测试显式驱动，可延迟停止，检查并发峰值），无真实麦克风/声卡/网络。生产许可 golden 使用原 2-3 实际审批、运行门、会话与现有数据，V2 golden 使用原解析链与 V2 独立回执/结算，而非伪造许可审批或调频成功。
- Host 回归覆盖：未配置及文字回退、模拟 PTT → 获批许可 → 完全一致 TTS → 离线模拟设备终态 → 自动复诵 → 原核对；点击/配置键各单次触发并分别成功闭环、实际滑行等待点与跑道、起飞跑道等保护字段自动复诵；失败或缺开始回执不成功；手动语音错误/正确复诵；STT 空、低/无/非法置信度、异常及确定性时钟超时、旧话轮撤销；TTS/设备失败、队列满、重复；当前频率/身份/阶段/会话变化及晚到成功拒绝；管制/客舱/机长等待顺序及安全播报抢占、设备无重叠；V2 许可待播/复诵播放中不能开始或写入，设备终态和正确核对后现有两段无线电回执链完成；默认不开真实 V2、显式启动参数及原 C++ 地面拒绝 guard。
- Core 新回归：设备槽独占、实际开始回执、旧手工完成/停止拒绝、未开始却收到完成降为失败、停止后的晚到完成取消、队列满/重复与优先级、客舱段落仅实际终态推进。保留全部已有 2-3/2-4/2-5、Core/Host.Core、Python、C++ 测试及 WPF Release。
- 基线 `c6e982a4ac931fb50e618f53f9b00d9c86cc7c22`（2-5 主控批准）；功能 `0a97880545946259cb2f45c0f016e90ec53be07e`，编译修复 `cb3828ad670746c48b8f534c84e75559a308ba39`，停止回执/客舱补强 `ac7cf6dd266fffb7a7b6b5dd19dbcf5784a24c5f`，最终功能 `88079f40b9214693058da481c79d55a9f3d1c47f`（均 [windows-test]，仅 main）。首轮 #97 的 C# 变量命名冲突已修复；以下以最终代码的 CI 证据为准。
- [CI #100](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640)：Linux acceptance [job 161994860378](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640/job/161994860378) success，Core **1723/1723**、Host.Core **444/444**，均 0 失败/0 跳过，Python 11/11、C++ 离线协议/设施测试通过；Windows acceptance [job 161994860860](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640/job/161994860860) success，Host.Core 444/444（0 失败/0 跳过）、WPF Host Release 0 Warning(s)/0 Error(s)、38 组 Core 定向执行累计 1129 通过/0 失败/1 跳过（组间可能重叠，Linux 全量零跳过），OFFICIAL_SDK_NATIVE_BUILD=PASS、PACKAGE_STATUS=success、LIVE_MSFS_VALIDATION=NOT_RUN。本地执行环境没有 .NET SDK，C# 和 WPF 证据来自上述 CI；本地 Python 11/11、7 组 C++ 离线协议/设施测试、git diff --check 通过。
- 本卡只证明离线可注入设备与确定性回执链。生产默认没有麦克风/声卡适配器、没有自动联网，不伪造识别置信度或播放回执；可选豆包 STT 客户端目前没有可信 provider confidence，因此其最终文本需要人工文字确认；真实网络、凭据、音色授权、设备和声学效果尚未测试。真实 Windows 麦克风/声卡、全局键盘/摇杆 PTT、MSFS 2024、COM 读写/采样/结算、8.33 kHz、实际跨代次结算恢复及真实音频试听均留 PC 验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。没有设备终态证明时禁止启动另一物理输出或 V2 调频；保留文字功能与安全门。
- 2-5 已批准语义不变；默认启动仍禁用真实 V2 Bridge 组合，仅命令行显式参数 `--enable-live-v2-handoff` 进入已有组合，缺可信来源仍不可用；原生 `on_ground` 为 true/unknown 时禁止自动换频（UI 明示）。不改 2-1/2-2 数据、频率、PC_VERIFICATION；44 模块 17/26/1/0、140 追踪项 72/66/1/1、电脑验证 3/20、完整产品验收 0/44 保持原值。不自行给任务打勾、不宣布主控通过、不进入 2-7。

Warning: truncated output (original token count: 61136)

## 2026-12-29 · 2-5 主控审查补强（离线，待复核）

- 新增 Core 1 项（真实隔离子进程管道中先收到独立结算、后查询，错误预期 generation 不写管道）；Host.Core 2 项（真实 LiveBridgeRadioControllerV2 + 真实 RadioWriteCoordinatorV2 同一个不可变上下文完成调谐/激活及三个严格递增序号；设备边界原生代次突变不写）；增强已有换代保留未知 pending、同一上下文两阶段、C++ 旧样本/错误 TX/重复输出与完整观察序列测试。实时输入只由离线测试夹具显式提供，不调用真实 COM。
- 本轮执行环境无 .NET SDK，未本地执行 C# 或 WPF；本地 Python 11/11、C++ `radio_protocol_test.cpp` 使用 `g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined` 通过；其余便携 C++ 协议/设施测试离线通过。.NET 和 WPF 结果来自实际 CI。
- [CI #96](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675) 对代码 `6270f9dd11d016fd6c031e57b20379fe316ed157`：Linux acceptance [job 161958826937](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675/job/161958826937) success，Core 1721/1721、Host.Core 421/421，均 0 失败/0 跳过，Python 11/11、便携 C++ 协议通过；Windows acceptance [job 161958827543](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675/job/161958827543) success，Host.Core 421/421、WPF Host Release 0 Warning(s)/0 Error(s)、Core 定向回归（末组合 553 通过/1 跳过/0 失败，非全量）、OFFICIAL_SDK_NATIVE_BUILD=PASS、PACKAGE_STATUS=success。
- 仍存在的边界：不改变 MainWindow 默认不注入真实 V2 控制器的行为；真实机模/COM/SimConnect 事件、实际无线电采样时序与结算、8.33 kHz、真实跨代次独立结算恢复、音频/TTS、PC 验证仍未实测。无跨代次正向证明时保留潜在在途写入阻塞，不以重连/超时/取消代替结算。`LIVE_MSFS_VALIDATION=NOT_RUN`，无真实 MSFS 运行。

Total output lines: 2045

# Testing and Acceptance Policy

## 2026-12-28 · 2-5 Bridge 严格备用/交换与 Host V2 生产电台组合（离线）

- 测试范围：`sdk/radio_protocol_test.cpp` 覆盖 TUNE 原语义、STANDBY/SWAP 严格格式与字段范围、备用读回/能力状态/间隔/序列守卫、generation 切换、重复 ID/过期待确认/不支持映射拒绝、最终结算（新序列与主备后态）及管道碎片/超长行；C# `LiveBridgeRadioControllerV2Tests` 15 项覆盖 fresh 遥测（拒绝负年龄、超过 2 秒、未来时间、缺失/非法字段）、回执代次/id 匹配、断连/换代/纪元变化、超时/取消/未知回执保留同电台 pending、迟到/重复结算不重发与单飞行操作；`HostRadioHandoffCompositionTests` 2 项覆盖空/重复/未核验映射失败关闭和合法用户映射；`HostProductionRadioSourceTests` 2 项覆盖生产 control/route/availability 来源仅从真实会话、确认计划、空域/频率与新鲜 V2 遥测生成观察。新增 Host.Core 回归 19 项。
- 本地验证：Core 全量 1720/1720、Host.Core 全量 419/419、Python `tests/test_review_bridge_report.py` 11/11；WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release` 0 警告 0 错误。C++ 协议测试在 Linux 以 `g++ -std=c++20 -Wall -Wextra -Werror`（UBSan 通过 CI）编译运行通过；本机缺少 Windows SDK，未本地编译 `bridge.cpp`，Windows CI 使用官方 MSVC x64 工具链编译 `sdk` 并运行 Bridge 测试。
- [CI #95](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52325527277)：Linux acceptance job `161830919290` success（Core 1720/1720、Host.Core 419/419、Python 11/11），Windows acceptance job `161830918750` success（Host.Core 419/419、WPF Host Release 0 Warning(s)/0 Error(s)、Core 定向回归、官方 SDK Bridge 编译/链接/打包及 C++ 测试）。未执行 UI 截图、PC 验证或真实 MSFS 2024 实机；`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 边界：只修改 Bridge 协议/传输、Host.Core V2 控制器与生产组合、MainWindow 显式入口、对应测试及文档；未改 Core 的 `IRadioControllerV2`/`RadioHandoffSessionV2` 校验规则、频率/空域数据、统计或 PC_VERIFICATION；默认 Host 不注入该生产控制器，缺连接/结算/可信来源即不可用。

## 2026-12-27 · 阶段二2-2 主控审查修复（离线 Core）

- 修复内容：指令与移交解耦，所有指令场景不再自动追加移交；新增显式 `Handoff` 场景及 `HandoffCondition`（立即/起飞后/落地后/建立后/复飞后），起飞/落地/进近/复飞上下文强制条件前缀；最后一段未声明移交识别为自然终点，`IsNaturalRouteEndpoint=true`，不报 `NEXT_SEGMENT_UNAVAILABLE`、不要求人工接管；声明移交但缺下一段/交接链不一致才降级。黄金链路测试逐段分开校验指令场景与显式移交场景。
- 新增/更新回归覆盖：自然终点不误报缺下一段；声明移交但缺下一段降级为交接链错误；进跑道等待/穿越跑道/推出缺滑行数据/区调普通指令/落地许可/复飞报告等非移交指令不附带“联系下一单位”；起飞后/落地后/建立后/复飞后条件移交及起飞上下文不能以立即联系绕过。`AtcPhraseologyTemplateTests` 共 **17 项**，定向 **17/17**。
- 本地验证：Core 全量 **1659/1659**（由 1656+3）、Host.Core 全量 **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图或 PC 验证。
- 边界：只改 Core 话术模型/服务、Core 测试与该话术文档/API/TESTING/CHANGELOG/DEVELOPMENT_STATUS/HANDOFF；未改 Host/UI/会话状态机、频率/空域数据、2A-2 模型/生成器、账户/广播/安装/统计或 PC_VERIFICATION；未接 COM/MSFS/语音/网络。代码提交 `d103a7ea5271384671a0fab12f4410120aacb492`；CI 运行 [52137908090](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52137908090) Linux job `161219768977`、Windows job `161219769245` 均 **success**。

## 2026-12-27 · 阶段二2-2 现实 ATC 话术模板层（离线 Core）

- 新增 `tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs` **14 项**：两条 2-1 黄金航线（北京首都→上海虹桥 10 段、广州白云→长沙黄花 11 段及区调多段移交）；单位名/频率由数据驱动而非话术常量；放行/滑行/进跑道/起飞/离场/区调/进近/着陆/复飞/取消/复诵纠错/信息类模板；缺字段、空上下文、未验证/拒绝上下文、未知航线、无下一段不编造；复诵错误纠正；广播不含“城市级 ACC/项目模拟/模拟频率/这不是许可”；相同输入确定性一致；缺起飞跑道与风数据不生成起飞许可。
- 定向测试 **14/14**；Core 全量 **1656/1656**（由 1642+14）；Host.Core 全量 **364/364**；Python `tests/test_review_bridge_report.py` **11/11**；WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。本机 Linux/proot 用 mstest-lite 运行器（测试 DLL 绝对路径，运行目录先复制 data 与 LiveBridgeFixture/ScanFixture）；未写入仓库。未做 UI 截图或 PC 验证。
- 边界：只新增 Core 模型/服务/测试与文档；未改 `frequency-plan.json`、`real-atc-airspace.json`、2A-2 数据/模型/生成器、Host/UI/会话状态机/账户/广播/安装/统计或 PC_VERIFICATION；未接 COM/MSFS/语音/网络。代码提交 `021add21e1fac4a760a6002d0bc41b09176261c0`；CI 运行 [52134079584](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52134079584) Linux job `161207503826`、Windows job `161207503655` 均 success。

## 2026-12-27 · 阶段二2-1 真实管制区划与航线链数据层（离线 Core）

- 新增 `tests/ChineseAiAtc.Core.Tests/RealAtcAirspaceTests.cs` 9 项：数据校验通过且不与 2A-2 频率冲突；北京首都→上海虹桥 10 段顺序与真实单位名；广州白云→长沙黄花 11 段顺序及广州区调/长沙区调多段内部移交；未覆盖航线返回 `Unavailable` + `ROUTE_NOT_VERIFIED` 不编造；ICAO 输入被拒绝且不被当作项目机场 ID；空/缺失/非法计划、缺起降 ID 不抛异常；与现有频率计划冲突时报告并阻止解析；重复 ID、空链、非法城市级 ACC/来源、保留或重复频率等非法数据拒绝；相同输入结果确定且不依赖网络/外部数据。
- 同步 `tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj` 复制 `data/real-atc-airspace.json`；定向新测试 **9/9**；Core 全量 **1642/1642**（由 1633+9）；Host.Core 全量 **364/364**；Python `tests/test_review_bridge_report.py` **11/11**；WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图或 PC 验证。
- 边界：只新增 Core 数据/模型/校验器/解析器/测试与文档；未改 `frequency-plan.json`、2A-2 模型/生成器、ATC 引擎/Host/UI/统计/PC_VERIFICATION；未接真实频率、网络或 COM/MSFS。

## 2026-12-27 · 阶段一2A-2 区调多扇区结构与相邻关系

- 新增/同步测试：`NationalAccBackboneTests` 覆盖 548 扇区（7 城×4 + 260 城×2）、主扇区 ID/名称/2A-1 频率保持（130.000 仍属兰州主扇区）、新增扇区命名唯一、同城两两相邻、相邻城市扇区完全二部图、相邻对称/无自环/无重复、每个有向 handoff target 均有 route、旧 2964 条路线全部保留、总路线 7418、AC/ACC 频率在 130.000–136.975 MHz/25 kHz/COM1 且同城/相邻不相同时非相邻允许复用、固定哈希 `fd1cc38a9b7fd27ee9ff12306456429c9fb8e6b3b0ed15d7fe0ce9379c7ecc45`，以及校验器负向用例（缺主扇区、非法扇区 ID、同城/相邻重复频率、不对称相邻、缺有向路线、重复主扇区频率）。`FormalFrequencyRouteResolverTests` 增加多扇区显式 claim、同城/跨城相邻交接、非相邻和禁用扇区阻断；`FlightPlanAccRouteResolverTests` 增加默认主扇区标记、显式次级扇区 claim、非法/禁用主扇区 fail-closed；`InitialStationAssignmentTests`、`BasicFrequencyFallbackTests` 增加多扇区默认主扇区和主扇区不可用兜底；`FrequencyPlanCoverageReportTests`、`SystemDiagnosticsServiceTests`、`HostCoverageWorkspaceTests`、`HostRoutePreviewWorkspaceTests` 同步 0.6.0/548/1898/7418 期望，未弱化断言。
- 本地验证：Core 全量 **1633/1633**、Host.Core 全量 **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图或 PC 验证。
- 数据与确定性：`tools/generate_national_frequency_plan.py` 连续两次输出 `data/frequency-plan.json` 字节一致，SHA-256 `fd1cc38a9b7fd27ee9ff12306456429c9fb8e6b3b0ed15d7fe0ce9379c7ecc45`；`planVersion=0.6.0`、固定 `updatedAt=2026-12-27T12:00:00Z`；548 扇区、267 城市、270 机场、1620 逻辑席位、1350 机场通信组、1898 启用通信频率（2168 启用逻辑频率行）、7418 路线，旧 2964 路线保留。`.gitattributes` 固定 `data/frequency-plan.json` 为 LF，确保 Windows checkout 与生成器字节哈希一致。
- 代码提交 `b9ca2bba4ec2a81fa033746f8447db0af77175ed`（含 LF 属性修复；上一提交 `33d2d28` 的 Windows CI 因 CRLF 导致哈希测试失败）；GitHub Actions 运行 [52119014887](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52119014887) Windows acceptance 作业 `161159296186`、Linux acceptance 作业 `161159296489` 均 **success**。
- 未导入真实频率、未接 MSFS/COM/网络/真实计划，未改统计、44 模块/140 追踪项状态或 PC_VERIFICATION；具体扇区自动判定、真实空域几何和实机验收仍待后续。

## 2026-12-27 · 阶段一2A-1 全国频率分角色重编（去顺序化）

- 新增/同步测试：`tests/ChineseAiAtc.Core.Tests/NationalAirportFrequencyPlanTests.cs` 新增 3 项——结构/计数保持（7 地区/267 城市/270 机场/1620 逻辑席位/1350 通信组/267 ACC/2964 路线）、角色频段及 10 个保留/兜底频点未被分配（121.500/122.800/123.450 + 126.500–127.100）、按项目 ID 排序的 ACC 频率不递增；`ReservedFrequencies` 同步加入 7 个兜底频点。`FlightPlanAccRouteResolverTests`、`FormalFrequencyRouteResolverTests`、`FrequencyPlanCoverageReportTests`、`NationalAccBackboneTests`、`SystemDiagnosticsServiceTests`、`HostRoutePreviewWorkspaceTests` 仅同步 0.5.0 版本断言与重编后的确定性频点，未弱化断言。
- 本地验证：Core 全量 **1622/1622**（较 1C 的 1619 +3）；Host.Core 全量 **364/364**；Python `tests/test_review_bridge_report.py` **11/11**；WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 数据与确定性：`tools/generate_national_frequency_plan.py` 连续两次输出 `data/frequency-plan.json` 字节一致，SHA-256 `b78cf59235e761f924d136b8cc83013b2bf2229b49938e5abb11828d02c5a630`；`planVersion=0.5.0`、`updatedAt=2026-12-27T12:00:00Z`；结构与 baseline 一致，1617 启用频率重编，角色唯一值 TWR 60、GND/APRON 各 60、DEL 59、DEP 58、APP 158、ACC 267，全国不同分配值 662；各模拟大区（DB/HB/HD/XB/XJ/XN/ZN）频点唯一，保留/兜底频点未分配。频率全部项目原创虚构，不对应真实空域/电台。
- 提交 `56189558aca5c478abc7592680a03668edc59555`；GitHub Actions 运行 [52113250538](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52113250538) Windows acceptance 作业 `161140885860`、Linux acceptance 作业 `161140886078` 均 **success**（运行 conclusion `success`）。
- 未做真实频率导入、网络、COM/MSFS、Windows 实机或 PC 验证；2A-2 扇区结构与相邻关系未做；统计不变：44 模块 17/26/1/0；140 项 72/66/1/1；电脑验证 3/20；完整产品验收 0/44。

## 2026-12-27 · 阶段一1C 飞行计划确认 Host 离线接线

- 新增 `tests/ChineseAiAtc.Host.Core.Tests/HostFlightPlanConfirmationWorkspaceTests.cs` 7 项：`NoSessionOrPlan_ReturnsDegradedWithoutThrowingAndHidesConfirmedChain`（无会话/无计划 Degraded、有引导、未确认无确认链）；`AcceptedSimBrief_WithAirportsAndNoClaims_ConfirmsOnlyAfterExplicitConfirmation`（待确认；未选项目编号确认后 `AIRPORT_ID_MISSING`/Degraded；选起降项目编号并确认后才基础兜底、标注非真实频率）；`MissingFrequencyPlan_DoesNotThrowAndShowsDegradedAtcBinding`（频率计划缺失确认后 ATC 绑定 Degraded，不崩溃）；`ConflictingSimBriefAndFms_RequiresSelectionAndResetsOnInputOrRefresh`（实质差异、显式选 FMS 只确认 FMS、换机场/刷新/换输入回到未确认）；`SelectingUnavailableSource_StaysUnconfirmedAndNeverFallsBack`（显式选不可用 FMS 保持未确认、保留 `SELECTED_SOURCE_UNAVAILABLE`、不切换来源、确认返回 false）；`UnconfirmedWorkspace_DoesNotExposeActionableAtcChain`（未确认不暴露可当正式计划使用的 ATC 链）；`LoadAirports_UsesProjectIdsNeverIcao`（项目机场 270 条且编号非 ICAO）。
- 本地验证：定向 `HostFlightPlanConfirmationWorkspaceTests` 7/7；Host.Core 全量 **364/364**；Core 全量 **1619/1619**；Python `tests/test_review_bridge_report.py` **11/11**；WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。本地 Linux/proot 使用 mstest-lite 运行器（测试 DLL 须绝对路径、先复制 data/fixtures）；未写入仓库。
- 提交 `da2c42175fd2fa54e7dfe8cfe5d0460cbdf344f3`；GitHub Actions 运行 [52109578723](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52109578723) Windows acceptance 作业 `161129198088` 与 Linux acceptance 作业 `161129198383` 均 **success**（运行 conclusion `success`）。
- 未做 UI 截图/人工视觉验收；测试只覆盖离线工作区和离线构造真实界面依赖的数据加载，不证明真实 .pln/.flt/FMS 解析、FMS/MSFS 适配器、导航数据库身份验证、真实 COM/MSFS 或 PC-15/PC-16 通过。

## 2026-12-27 · 阶段一1B 退回修复（离线 Core）

- 新增组合测试：`Confirm_ExplicitUnavailableSourceWithOperatorConfirmed_StaysUnconfirmedAndPreservesIssue` 验证显式选择不可用 SimBrief、仅机模 FMS 可用且 `OperatorConfirmed=true` 时仍为 `NeedsConfirmation`、无 `ConfirmedPlan`、`SelectedSource=null` 并保留 `SELECTED_SOURCE_UNAVAILABLE`；移除显式选择后单可用源确认仍正常。
- 新增缺失机场项目编号测试：`Confirm_SimBriefWithoutProjectAirportIds_KeepsNavigationButDegradesAtcBinding` 覆盖起降项目编号全缺/单缺，断言 SimBrief 快照仍可用且含 3 个航点、AtcBinding 为 `Degraded`/`AIRPORT_ID_MISSING`、无 `FormalRoute`/基础兜底/席位；`SimBriefRoutePlanBuilderTests.BuildNavigationExtractsWaypointsWithoutFabricatingRoutePlan` 验证导航专用路径返回航点但 `Plan == null`。
- 验证：定向服务测试 **13/13**、构建器测试 **8/8**；Core 全量 **1619/1619**（首次本地全量出现既有 `LiveAirportBridgeHostTests` 超时，隔离与全量重跑均通过）、Host.Core **357/357**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 提交 `ec7760ba313753816316dc623094377685fa6397`；GitHub Actions 运行 [52107494545](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52107494545) Linux acceptance job `161122569959`、Windows acceptance job `161122570238` 均 success。未改 UI/Host/数据/统计/PC 验证。

## 2026-12-27 · 阶段一1B 四源飞行计划确认（离线 Core）

- 新增 `tests/ChineseAiAtc.Core.Tests/FlightPlanConfirmationServiceTests.cs` 11 项：多源一致 `Consistent` 且无实质差异、重复结果一致；航点顺序/起降机场/跑道/巡航高度差异 `NeedsConfirmation` 并逐项列出；显式选择 FMS 或 MSFS 后确认对应来源，多源未选择时不擅自确认；单源作初步结果并列出缺失源、显式确认后才 `Confirmed`；空/null/部分源 `Degraded` 带人工/雷达引导说明；AIRAC 不一致/未知为非阻断警告且 `NavigationIdentityValidated=false`；无坐标/异常航点保留未知语义与问题码；正式 ATC 链走 `FormalFrequencyRouteResolver`；正式链不完整时走 1A 基础兜底并标注非真实频率且结果确定；空机场编号返回 `AIRPORT_ID_MISSING`；项目 ATC 数据不生成航路点。
- 验证命令与结果：Core 全量本地 **1616/1616**（`mstest-lite`；Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）、Host.Core 全量 **357/357**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**。
- 提交 `f89d8e9c435d79866ac4c3a894657f75b3ff76af`；GitHub Actions 运行 [52097244828](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52097244828) Linux acceptance job `161089656600`、Windows acceptance job `161089656857` 全部步骤 success。仅离线 Core 服务/测试，不证明真实 SimBrief 网络、MSFS/COM、受保护机模读取或 Host 接线；不修改任何数据文件或 PC 验证记录。

## 2026-12-27 · MOD-39 深蓝图塔台登录界面重做（离线 UI）

- 重做 `AccountWindow` 为无边框深蓝背景图塔台登录界面，保留登录/注册/找回三态、密码占位、记住用户名和密码（DPAPI）与白色状态条；账号 Core 与服务无改动。
- 本地 WPF Host Release **0 警告 0 错误**；Core `AccountServiceTests` **10/10** 通过；Host.Core 未改动（最近 357/357）。提交 `23e69dc`、`fe53811`，GitHub Actions 运行 [52041371012](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52041371012) 结果 Linux acceptance、Windows acceptance 均 success。真实 Windows 界面人工验收仍属 PC-16。

## 2026-12-27 · R01.04 当前机场自动识别与映射账本选择

- 新增 `HostCurrentAirportWorkspaceTests` 7 项：已核验映射识别与席位/区调/路线加载、缺/过期遥测、映射未审核、超出范围、等距歧义、高空飞越、无频率计划不编造数据；`Observe` 结果不自动改席或 COM。
- 新增 `HostAirportMappingLedgerStoreTests` 3 项：用户账本缺失使用内置基线、合法用户账本加载、损坏用户账本明确报告后回退内置基线且说明不会猜测机场。
- 本地 Host.Core 全量 **357/357**、WPF Host Release **0 警告 0 错误**；提交 `7c97016`，GitHub Actions 运行 [52031294848](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52031294848) Linux acceptance、Windows acceptance 均 success。真实 MSFS 遥测、已审核映射导入与自动加载属于 PC-01/PC-03/PC-04 后续电脑验证。

## 2026-12-27 · MOD-39 / R16.09 账号持久化、找回密码与记住登录

- 新增 `UsernameRecoveryAndAccountStorePersistAcrossRestart` 回归：离线账号文件可跨 `OfflineAccountService` 实例读取，文件只保存账号标识、显示名、验证状态、随机盐和 PBKDF2 密码哈希；用户名找回密码后旧会话失效，新密码可登录，错误用户名、短密码和空标识均拒绝，明文密码不会出现在文件中。
- Host `AccountRememberStore` 仅在 Windows 使用当前用户 DPAPI 保护可选记住登录文件，保护失败时不落盘；该能力尚未在本环境人工运行验证。
- 提交 `1536a2320a1813b8323fac6571962bfba50f3055` 的 GitHub Actions [51986957321](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51986957321) Linux acceptance 与 Windows acceptance 均 success。由于当前环境没有 .NET SDK，本窗口未重复本地测试。完整 Windows/网吧/DPAPI 仍属 PC-16，完整产品验收仍为 0/44。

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
- No compile/link pass, executable hash, or live MSFS runtime valid…11136 tokens truncated…//app.circleci.com/workflow/849a0525-34c8-4c59-8124-29d6009ff42a) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。未运行 Windows 桌面 UI 人工操作或 MSFS 2024。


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

## 2026-12-27 · R01.04 Bridge 机场清单行步长与 PowerShell BOM（离线）

- `sdk/inventory_test.cpp` 新增：41 字节步长（2 行 82 字节、1 行 41 字节）与 40 字节步长完成校验；未知步长 38/76/42 字节整包拒绝；按固定偏移解码 `Ident[9]@0/Region[3]@9/lat@12/lon@20/alt@28`；35 字节短行拒绝。命令：`g++ -std=c++20 -O2 -Wall -Wextra -Werror -pedantic -I sdk sdk/inventory_test.cpp -o /tmp/inventory_test && /tmp/inventory_test` 全部断言通过（Linux 无 MSVC，未本地编译 `sdk/bridge.cpp`；Windows CI 编译验证）。
- `sdk/scan-airports.ps1` 等 5 个含中文 PowerShell 脚本补 UTF-8 BOM，避免 PowerShell 5.1 按 GBK 误读；不影响脚本逻辑。
- PC-01 首次电脑验证（2026-12-27）记录在 `docs/PC_VERIFICATION.md`：失败原因 `expectedPackets=74/receivedPackets=0/rejectedPackets=74/sdk_timeout`，未生成 JSONL/账本；本次修复后需重新构建 Bridge 复测，不能据此打勾。

## 主控制台与登录界面重做（离线 UI，2026-12-27）

- 本地验证命令：`dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1`，结果 **0 警告 0 错误**。Core/Host.Core 未改，最近全量 Core 1600/1600、Host.Core 357/357。
- 已接线检查（需 Windows 人工确认）：侧栏“管制台/航线与计划/通话与广播/飞行工具/记录与分析/设置与诊断”切换；搜索过滤按钮；右上角“飞行员接管”“连接 MSFS 2024”与侧栏连接按钮；窗口拖动/最小化/最大化/关闭；空通话记录占位与发送后隐藏；网吧模式开关；工具抽屉内 Bridge 路径/席位/连接、SessionGrid、TrafficGrid、全部功能按钮；账户窗口塔台背景、用户名/密码、记住登录、找回密码/注册链接。
- 不得以 WPF 编译通过替代 PC-15/PC-16 的 Windows 人工界面验收；视觉与入口复核仍待电脑验证。

## 阶段一A · 基础频率兜底（离线 Core，2026-12-27）

- `tests/ChineseAiAtc.Core.Tests/BasicFrequencyFallbackTests.cs`（5 项）：
  1. `ResolvePosition_WhenDedicatedSeatOrFrequencyMissing_UsesBasicFallbackWithSourceLabel`：缺失塔台席位、停用席位、停用频率时均返回对应基础兜底角色，来源为 `基础兜底`、`UsedFallback=true`，问题代码分别为 `AIRPORT_POSITION_MISSING`、`AIRPORT_POSITION_DISABLED`、`AIRPORT_FREQUENCY_UNAVAILABLE`，频率备注含“非真实频率”。
  2. `ResolveOrderedChain_WhenCenterAndHandoffRouteMissing_ReturnsOrderedFallbackChain`：清空机场所在城市区调并删除 TWR→DEP 交接边后，仍返回 6 个起飞席位（DEL/APRON/GND/TWR/DEP/CTR）和 5 条交接边，状态 `BasicFallback`、来源 `基础兜底`；缺区调席位与缺交接边分别带 `AIRPORT_CENTER_MISSING`、`HANDOFF_ROUTE_MISSING`、`HANDOFF_ENDPOINT_FALLBACK`，且不依赖扫描/外部数据。
  3. `ResolveOrderedChain_WithCompleteFormalPlan_KeepsExistingFormalPathForAll270Airports`：全部 270 个正式机场的起飞与降落链均为 `FormalPlan`、来源 `正式计划`、`IsCompleteFormalChain=true`、无问题，不被兜底覆盖。
  4. `MissingPlanUnknownAirportAndUnsupportedStation_DegradeWithoutThrowing`：`plan == null`、未知机场均返回含 6 个兜底席位的 `Degraded` 链而不抛异常；不支持的 `AtcStation.Unknown` 返回 `Degraded`、来源 `降级`、`UsedFallback=false`、频率禁用与 `UNSUPPORTED_STATION`。
  5. `ResolveOrderedChain_IsDeterministicAndPoolUsesNoFormalOrRealFrequency`：相同输入重复解析的席位、频率与交接边完全一致；`Pool` 为 7 个唯一频率、25 kHz、均在 118.000–136.990 MHz 内、来源 `project-authored-fictional`，与正式计划全部机场/区调频率交集为空，备注含“非真实频率”。
- 全量本地结果：Core **1605/1605**、Host.Core **357/357**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。Linux/proot 环境本地 vstest 需通过 LD_PRELOAD 使测试宿主识别 `dotnet`，不写入仓库；CI 不受影响。
- 仅离线 Core 兜底 API 与测试，不改正式 `data/frequency-plan.json`、WPF/Host 会话、账户/安装/云/广播/检查单/性能或 PC_VERIFICATION；不替代真实 COM/MSFS 电脑验证。

## 2026-12-28 · R01.04 会话身份变化清理回归

- `AtcSessionIdentityInvalidationTests` 覆盖呼号变化取消活动复诵播报和待复诵指令、取消待交接与转频授权，以及相同呼号更新保留状态。
- 回归要求旧 playbackId、handoffId 和 instructionId 不能改变新身份会话。Windows acceptance 定向筛选器已加入该测试类，Linux acceptance 仍执行全量 Core 测试。
- 本项是离线 Core 安全边界，未声称 Bridge 自动身份发现或 MSFS 2024 实机验证。

## 2026-12-28 · R01.04 身份清理 CI #81

- 提交 `5c993b5` 的 CI #81 已完成。Linux Core 1677/1677、Host.Core 364/364、Python 11/11；Windows acceptance 成功完成定向 Core 回归、WPF 构建、官方 SDK Bridge 编译/链接和 Bridge Monitor 打包。
- 本轮曾在 CI #80 发现同一呼号首尾空白被误判为身份变化，已在 `UpdateAircraft` 中改为规范化呼号比较，并由 CI #81 回归确认。

## 2026-12-28 · 2-2 V2 当前移交时机回归（CI #82）

- `RadioWriteCoordinatorV2Tests.PhraseologyHandoff_TowerToDepartureAfterClimbIsImmediate`：使用正式频率计划解析项目路线；会话进入爬升且当前 V2 交接授权有效后，只接受即时联系话术，不输出“起飞后联系”，不会执行无线电写入。
- 提交 `dd5c624` 的 [CI #82](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52174638270) 双作业通过；Linux Core 1678/1678、Host.Core 364/364，Windows 定向 Core 回归、WPF 构建、官方 SDK Bridge 编译/链接、Bridge Monitor 打包均通过。`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-28 · 2-2 复审（当前身份与授权事件）

- CI #83 [52176398294](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52176398294)，提交 `bbe49a9`：Linux Core 1682/1682、Host.Core 365/365、Python 11/11；Windows success，官方 SDK Bridge 编译链接及打包成功，`LIVE_MSFS_VALIDATION=NOT_RUN`。新增测试覆盖未知呼号、跨飞机拒绝且保护旧播报、规范化匹配、V2 防止非法复诵撤销当前移交、Host 复诵入口保护。
- CI #84 [52177079977](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52177079977)，提交 `0e512ee`：已有授权消费/防重放测试追加审计关联断言；新增授权事件持久化及非法审计拒绝、非法审批 ID 拒绝、schema v3 兼容读取用例。CI #84 Linux/Windows 均 success，Linux Core 1685/1685、Host.Core 365/365、Python 11/11，Windows WPF 0 警告 0 错误、Host.Core 365/365、定向回归通过、官方 SDK Bridge 编译链接及打包成功（LIVE_MSFS_VALIDATION=NOT_RUN）。
- 当前环境没有 .NET SDK，不声称本地测试。真实 MSFS、真实播报和设备写入均未验证；此文件的历史截断仍待第 5 批原始 Git 证据恢复，不补猜历史结果。

## 2026-12-28 · Host 真实注册会话许可生成入口回归

- `HostOperationalClearanceRuntimeTests`：默认无源不可授权、推出/滑行/起飞/着陆各场景成功消费独立测试审批且不产生待复诵、候选上下文副本拒绝、独立审批拒绝、异步检索证据期间替换会话拒绝、跨同呼号会话拒绝；实际授权生成不向设备发送命令。测试源为明确构造的离线夹具，不能充当生产来源。
- 代码 `9702a73`；[CI #85](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52179643071)。CI #85 Linux/Windows 均 success，Linux Core 1685/1685、Host.Core 374/374、Python 11/11；Windows Host.Core 374/374、WPF 0 警告 0 错误、官方 SDK Bridge 编译链接及打包通过（LIVE_MSFS_VALIDATION=NOT_RUN）。无本地 .NET SDK 实际运行；不声称真实 MSFS/COM/语音执行。旧文档截断留待后续专项修复。

## 2026-12-28 · 2-2 生产许可数据源与 provenance 回归

- 新增/更新的自动化范围：
  - Core `OperationalClearanceGateTests`：缺 provenance、未信任 provenance、过期 provenance 及天气 90 分钟时效边界；既有离线/运行门回归和 `AtcSessionClearanceReviewTests` 夹具同步补 provenance。
  - Host.Core `HostOperationalClearanceDataSourceTests`（5 项）：滑行、起飞（天气/跑道/交通全证据）、缺天气或交通 fail-closed、无活动计划或未识别机场 fail-closed、回调异常或计划呼号不符 fail-closed；`HostOperationalClearanceHostSourceTests`（3 项）：精确会话与 live feeds、未知或歧义端点、工厂要求显式 source 与 authority。
- 本地命令与结果：Core `1689/1689`、Host.Core `382/382`、Python `tests/test_review_bridge_report.py` `11/11`；WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程仍有既有 CS1998 警告）。测试 runner 在本地需将最新 `data/` 复制到其输出目录；不将此 runner 变通写入仓库。
- 严格范围：这些是离线测试，证据源只消费显式注入的 Host 快照，不访问网络、MSFS、第三方机模或 COM；没有宣称许可已真实签发，也没有改 PC 验证记录或 44/140 统计。

## 2026-12-28 · 2-2 旧安全项与 P2 回归

- Core 新增回归：`FlightPhaseAndHandoffTests.TryBeginControllerHandoff_BlocksWhileReadbackPlaybackIsActive`；`FrequencyPlanAndRadioTests` 的 `ManualHandoff_DoesNotWriteActiveFrequencyWhenAutoActivateIsRequested`、`PrepareHandoff_StopsWhenIdentityChangesDuringRadioRead`、`VerifyPendingHandoff_StopsWhenIdentityChangesDuringRadioRead`；`TelemetryFlightPhaseInferenceTests` 的重复时间戳/旧时间戳重放；`TaxiGuidanceEvaluatorTests.UnconfirmedHoldShortCannotBeSkipped`；`RunwayConflictEvaluatorTests` 的 ETA 归一/非法 ETA 边界；`ApproachSequenceEvaluatorTests` 的 ETA 归一；`AtcPhraseologyTemplateTests` 的跑道前导零/高度无千分位/航向 360 与速度 0 边界。
- Host.Core：`BridgeUserAircraftSessionTrackerTests.Observe_CallsignChangeRetiresOldClearanceSessionAndSnapshot`；`HostFlightAutomationTests`/`HostTaxiGuidanceTests` 夹具更新并验证遥测递增时间戳及 `ConfirmedNodeIds` 透传。
- 本地结果：Core **1702/1702**、Host.Core **384/384**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）。测试 runner 需使用最新 `data/` 复制到输出目录。
- 严格范围：上述为离线 Core/Host.Core 回归，不连接 MSFS、COM 或网络，不声称 PC 验证通过；统计不变。2-2 仍 🔄，2-3 暂停。


## 2026-12-28 · 2-2 生产确定性审批源回归

- Core 新增 `DeterministicAtcPhraseologyClearanceAuthorityTests`（18 项执行）：四类场景（推出/滑行/起飞/着陆）直接批准及正式 `AtcSession.GenerateApprovedPhraseologyAsync` 成功消费并拒绝重放；默认无审批源降级；空请求/缺部件、Review 失败或 SnapshotId 不一致、证据过期/未来时间/非 UTC、上下文/提案/字段不一致、场景与意图/席位/阶段不匹配、字段缺失或混入、GroundRouteId/跑道不一致、可选 RouteResolution 伪造/越界/端点不符、非法审批 ID、配置边界与固定时钟/固定 ID 可复现；全部为离线 Core 测试。
- 本地命令与结果：Core **1720/1720**、Host.Core **384/384**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）。测试 runner 需使用最新 `data/` 复制到输出目录。
- GitHub Actions [CI #88](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52254566680)：Linux acceptance（job `161593499417`）Core 1720/1720、Host.Core 384/384、Python 11/11；Windows acceptance（job `161593499035`）Host.Core 384/384、WPF 0 警告 0 错误、Core 定向回归通过、官方 SDK Bridge 编译/链接与打包通过，`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 严格范围：不连接 MSFS、COM、网络或语音；不声称真实许可签发或 PC 验证通过；历史文档截断保持原样，统计不变。

## 2026-12-28 · 2-3 Host 许可对话与复诵离线回归

- 基线 `b0c4cb2`；功能提交 `2d7ecc0`（CI #89 双平台 success），补强提交 `8a7b5b0`。最终 [CI #90](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52266861329) 以 `8a7b5b0` 为准。
- 新增 `HostProductionClearanceDialogueTests` 五项测试：实际生产组合入口、确定性审批源、Host source、gate 不替换，仅固定 UTC 及合成会话/实时观察夹具。ZBAA→ZSSS 推出→正确复诵→滑行→路线/等待点/跑道核验→正确复诵→起飞→正确复诵；塔台以显式已入席的会话夹具表示，不模拟席位移交。断言同一签发会话、批准 ID、授权审计仅一次、待复诵与无播报载荷、通过/纠正/缺项及不生成冲突通用许可。
- 拒绝场景包含地面证据过期、跑道占用、错误许可类型、错误滑行道分隔与等待点、缺失跑道/字段、已有待复诵、新申请不能覆盖、审核期间阶段变化及证据失效；有效数据文件但缺实时证据不发许可，必要文件缺失保持 RuntimeUnavailable。旧 Host 授权测试更新为成功建立待复诵。无 Thread.Sleep 或真实 COM/TTS/MSFS 参与。
- Linux acceptance（job `161633894820`）success：Core 1720/1720、Host.Core 389/389、Python 11/11，失败均为 0。Windows acceptance（job `161633894398`）success：Host.Core 389/389，WPF Host Release 0 Warning(s) / 0 Error(s)，既有 Core 定向回归成功；既有组合测试组有 1 skipped（不等同 Linux 全量结果）。官方 SDK Bridge 编译链接/打包属既有 CI，`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 当前环境无 dotnet SDK，C# 测试/构建数据来自上述真实 CI，Python 11/11 亦已本地验证。WPF 构建为 0/0；GitHub Actions 日志另有既有 Node.js 20 action 弃用提示，不属于 WPF 编译告警。本轮不修改 PC 验证记录、44/140 或其他验收统计，不宣布任务卡通过。

## 2026-12-28 · 2-4 Host V2 移交离线测试

- 基线 `3a45ca4`；功能 `8fdd6e8`、补强 `f673b84`、回归 `2fe3a6e`、时序补强 `c78d2b5`（均含 [windows-test]）。不覆写 2-1/2-2 数据，不重做 2-3。新增 HostRadioHandoffWorkspaceTests 10 个测试与原 HostProductionClearanceDialogueTests 的实际生产许可待复诵阻断移交测试 1 个，不替换真实 V2、RadioWriteCoordinator、RealAtcRouteResolver 或 2-3 生产审批门。仅可信外部 radio/观察、映射与时钟是离线夹具；无 Thread.Sleep。
- 黄金路线 CN-APT-0017 → CN-APT-0074 从现有四份数据解析 10 个逻辑控制段、9 次交接，包括北京区调→济南区调→上海区调→上海进近→虹桥塔台；每次核对源/目标段 ID、席位名、频率（解析结果与空域计划文件），同一 SessionId、当前席位顺序及 TuneStandby/ActivateStandby 成对写入，正确复诵与独立结算通过前无完成；联系观察在换席后以 V2 记录，区调中途重新放行保持前缀和新的 stamp。
- 拒绝/纠正回归：默认无控制器、缺/过期/频率版本不一致或撤销的证据、错误及不完整复诵、新许可与待复诵相互排斥、真实生产批准待复诵阻断 Begin、AI/飞行员文本不授予移交、延迟候选消息不能成为新复诵且旧事件拒绝重放、既有旧确认入口不能绕过、连接/纪元变化和旧回执、计划重新放行/取消、会话删除、飞机呼号/阶段/航段变化、激活独立结算过期；校验待复诵/授权/核验/失败/完成状态及未验证时不推进。
- 最终 [CI #94](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52286217399)（代码 `c78d2b5`）：Linux acceptance（job `161698246352`）success，Core 1720/1720、Host.Core 400/400、Python 11/11（均零失败）；Windows acceptance（job `161698245735`）success，Host.Core 400/400、WPF Host Release 0 Warning(s)/0 Error(s)、既有 Core 定向回归及官方 SDK Bridge 编译/链接/打包成功。Windows 既有组合测试组的 1 skipped 不等于 Linux 全量结果。
- 本地无 dotnet SDK，C# 测试/构建数据为真实 CI 结果；本地 Python `python -m unittest tests/test_review_bridge_report.py` 11/11 及 Git diff --check 通过。生产默认未注入真实 V2 控制器、独立结算和可信当前航段/可用性来源，移交不可用；当前只做中文文字复诵及自动转频模式的离线协议验证。2-1 的经校验逻辑管制段不是地理航点/实际区调边界；同一航链的重新放行与已飞前缀受保护，缺少已审核的改航链不猜测。所有频率仍为项目自有频点、非真实 AIP。无 COM、TTS/音频、MSFS 运行、地图开发或 PC 验证；LIVE_MSFS_VALIDATION=NOT_RUN。 不改变 PC_VERIFICATION、44/140 或产品验收统计，不宣布任务卡通过。

## 2-7 广播文案契约测试（离线）

- `AnnouncementContentTests`：机长全部 12 类中英文文案存在且达到基本长度、包含关键安全信息（欢迎登机、颠簸、完全停稳、备降）；客舱 4 类双语各 4 段且角色顺序为 Purser/CabinCrew/Purser/CabinCrew；餐食开始、正餐、颠簸、安全暂停、恢复、结束文案含关键词和最低长度。
- 本地执行：Core **1726/1726**、Host.Core **447/447**、WPF Host Release 0 警告 0 错误、Python 11/11；未运行真实 TTS/音频/MSFS。



## 2-8 自动推出离线编排（2026-12-29）

- `HostAutoPushbackWorkspaceTests` 7 项：默认关闭无命令；获批复诵后的自动模式只自动启动一次；待移交/待复诵/非 Parked/非 on-ground/速度过高/暂停/飞行员接管/语音未空闲等安全门不满足时不发命令；START 后仅速度/航向/阶段证据可判定 Moving 与 Completed；Bridge 拒绝、遥测丢失 5 秒与代次变化均失败；停止只允许 Started/Moving 且不留 active 或重试。`ObserveAndAutoStartAsync` 单独验证自动模式只启动一次。
- `LiveAirportBridgeHostTests` 新增 `PushbackUsesPrivatePipeAndReturnsBridgeSubmissionReceipts`：真实子进程私有管道发送 `PUSHBACK 1 1 START`/`PUSHBACK 2 1 STOP`，断言回执 id/generation 与 `.commands` 精确内容；原 39 项 Bridge Host 回归保持通过。
- `sdk/pushback_protocol_test.cpp` 覆盖严格字段/动作、边界 ID、非法空白/大小写/额外内容；Linux g++ C++20 通过，CI Linux 使用 UBSan、Windows 使用 MSVC /W4 编译运行。
- 本地：Core **1727/1727**、Host.Core **454/454**、WPF Host Release 0 警告 0 错误；真实 MSFS、SimConnect PUSHBACK 事件、真实语音/桥接回执仍未验证。`LIVE_MSFS_VALIDATION=NOT_RUN`。
## 2-9 全国机场目的地介绍（2026-12-29）

- Core `DestinationNationalCoverageTests` 4 项：目录全部 270 条均生成记录 ID 文案且无编造地标/英文翻译；仅记录 ID 可在下降阶段排队并回填机场名/记录 ID；记录 ID 变化取消旧待播；ICAO 与记录 ID 均缺为 DestinationUnknown，记录 ID 不存在为 CopyUnavailable。
- Host.Core `HostDestinationAirportResolverTests` 2 项：只接受已核验匹配与已核验设施的映射，pending/未审核/未知 ICAO 不解析；Host 工作区通过记录 ID 解析器取到全国通用文案并入队。
- 本地持久验证：Core **1731/1731**、Host.Core **456/456**、WPF Host Release 0 警告 0 错误。真实 TTS/音频、Windows 窗口交互与 MSFS 未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。

### PC-01 大陆候选离线身份核验回归

`MainlandScopedAirportMappingTests` 包括空/本地化/明确 China 国家、名字/Region/国家/坐标冲突、文件哈希不一致、重复 ICAO、缺失结束记录、不完整设施、证据篡改、账本往返、重复执行及旧扫描不可覆盖。Linux 全量、Windows Core 兼容回归均包含本类。真实 PC 上传的 84271 条全球清单与 528 个候选设施已通过独立离线数据审计：首批 13 条身份参考中 9 条满足条件，3 条 Region 冲突、1 条名称冲突；此审计不是 C# 执行结果，不表示正式账本已更新或 PC-01 通过。新的 C# 实际运行与 CI 结果须另行记录。


### PC-01 真实文件离线执行结果（2026-12-30）

[CI #121](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52630981216) Linux/Windows success：Core 1874、Host.Core 496 全部通过；Windows WPF Release 0 警告 0 错误、2 项 WPF 测试通过。通过 [Linux CLI 发布](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52632925301) 获取自包含实际工具后，对用户原始扫描文件实际运行导入、报告回读、Schema 校验、相同证据重复导入逐字节相等、篡改坐标拒绝；均成功。9/270 身份已核验，261 待处理，0 地景，PC-01 不标最终通过。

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

## 2026-12-30 · PC-11 ATIS 天气自动联动（离线）

- 新增 HostAtisWeatherLinkage：Bridge 机场 METAR 可用观测自动发布 ATIS 版次，内容变化才换版，缺失/过期/未验证/异地不发布不沿用；ATIS 窗口 5 秒自动刷新接 Bridge，手动快照保留高级模式。新增 2 测试（新版次/未变化/修订、缺失不发布）；WPF 构建 0 警告 0 错误；反射运行器 Host.Core 540 通过、19 失败为运行器未执行 TestInitialize 的既有环境伪失败，CI vstest 为准。真实天气/TTS/实机待 PC-11，6/22 保留，PC-11 仍部分。

### 2026-12-31 · 开源机场设施移植回归（待 CI）

新增 `ActualSimulatorAirportWithoutProjectBinding_IsDisplayOnly`、`RuntimeOnlyWorkspace_DisplaysUniqueSimulatorAirportWithoutGrantingAtc`、`SharedFacilityCache_IdentityAndThreeMapsUseOneNativeRequest`、`IncompleteFacility_IsNotCached_AndFollowingQueryRecovers`、`ConcurrentRequestsShareResponse_AndGenerationChangeRejectsOldData`。覆盖实际身份无项目绑定、歧义拒绝、管制授权隔离、三地图共用成功回包、TTL/代次失效和失败重新查询。当前执行环境未安装 .NET SDK；C# 测试及 WPF 构建以 GitHub Acceptance CI 为准。真实游戏设施、地图和 SDK 运行不是这些测试的通过结论。


### 2026-12-31 · 快捷申请回归

新增八种意图解析用例、未支持意图拒绝、独立呼号/注册号识别、缺少许可运行时的本机请求路由测试；待 CI 编译/回归，实际 Windows 点击操作未验证。

### 2026-12-31 · 导航兼容第一批回归（新增，CI 待执行）

FlightTodAdvisoryTests：五分钟/一分钟、偏航/逆向/已过/非巡航、缺失重复交叉 TOD、跨日界线、计算点不作为真实航点；HostLiveNavigationAdvisoryTests：真实 Bridge 协议样本跑道/进近回包完整性、仅查询起降机场、未知 FMS 明示、重复播报与待复诵抑制；SimBriefNavlogParserTests 扩展可选字段与跑道归一化。当前环境仅执行 Python 发布校验 6/6 与 Bridge 报告校验 11/11，C# 和 Windows 构建以 CI 为准；模拟器、FMS、实际语音仍待实机。

### 2027-01-01 · 下降许可可信通道与实时交通回归

- Core `TrafficSeparationEvaluatorTests`：中间高度目标、进入高度带的移动目标、无冲突、缺失/不完整/过期/跨进程、覆盖不足/非法半径、非法目标高度、暂停/未知/非正常模拟速度。
- Host `HostAutomaticDescentTests`：已审核通道来源正例经真实 HostSource 捕获、当前计划与区调航段绑定、通道过期/重复/位置不匹配/程序改变、低于最低安全高度、Bridge 交通缺失/冲突/跨代次、错误电台、独立审批和精确下降复诵。
- 本地环境无 dotnet，未执行 C# 测试/构建；`python3 tests/test_verify_update_release.py` 6/6，`python3 tests/test_review_bridge_report.py` 11/11，`git diff --check` 通过。正式验收以 main 对应提交的 Linux/Windows CI 结果为准；Windows/MSFS 实机、真实审核通道数据不在本批验收。


### 2027-01-01 · 手动计划实时身份回归

- Core：查询码规范化、非法/相同码拒绝、缺码只保留离线计划；多设施或非法坐标的按 ident 查询拒绝。
- Host.Core：仅本次飞行唯一观察线索补齐、完整对重新查询、精确项目 ID、单端拒绝、活动计划不被静默修改、明确代码与观察冲突撤销、迟到与换代次拒绝、实际导航材料须匹配选择项目机场。
- Windows：可选 ICAO 文本恢复、重选后原预览失效、不得确认已经编辑的草稿。合成设施测试不代表游戏接通；C# 全量验收以 CI 为准。
