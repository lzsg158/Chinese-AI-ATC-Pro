## 2027-01-01 · 开源移植第六、七批（待 CI）

- v0.1.182 CI #182 双平台与发布均成功；继续适配 LocalTC 跑道候选距离排序、固定箭头及等待点止挡。真实开放标记、START、runway path 和等待点拓扑才生成一键候选；不推断风/性能/许可或跨跑道。地图内完成，不生成 MSFS 对象。完整范围、未移植和来源见 [开源移植总报告](OPEN_SOURCE_PORTING_REPORT.md)。

## 2027-01-01 · 开源移植第五批：实时地面位置和候选滑行进度（待 CI）

- 上一批 v0.1.181（04f0711）已通过 Linux/Windows 及自动发行；本批从 StormATC MIT 固定提交 `659e5de` 实际移植 `TaxiSurfaceAdvisor` 的定位、路段投影、剩余距离和转向算法，适配当前游戏设施的米制坐标，并归档完整许可。
- 2D 地面图实时显示几何上的候选机位、滑行道、关闭路段、跑道位置；独一近邻机位仅填充空的候选起点（不覆盖手选）。对用户选定的 LocalTC 候选路线显示剩余距离、下一转向和接近等待点；不选择等待点、不签发许可，不替代绿色原引导。
- 新增本项目保守门：相近不同候选/重叠路径不猜测；机位 45 m、路段/路线 35 m、候选差距 5 m；同航班、进程、代次和机场绑定，地面且新鲜遥测（2 s），当前机场结果不超过 10 s；离地/断开/切航班/旧响应/离线路线不再输出实时结论。跑道、关闭及歧义位置不显示转向。阈值均为游戏预览参数而非真实航空标准。
- 4 个 Core + 1 个 Host.Core 合成回归；本地无 dotnet，编译和全量回归由 CI 执行。未更改许可、EFB、COM、地景数据或 PC 验收计数，实际显示仍待游戏验证。

## 2027-01-01 · 开源移植第四批：实时设施滑行候选路线（待 CI）

- 从 LocalTC `4524c44` 的 `taxi_route.py` 移植转弯、滑行道名称变化和无名路段代价，重用现有 native Bridge、设施缓存和地面地图；原始点/机位索引保持分域。2D 地图可选实际机位与实际等待点，自动产生黄色虚线路线。未增加第三方依赖、未扩展 EFB。
- 仅几何规划：关闭/非飞机路段、跑道路径、穿过已知跑道面、其他等待点作为中间点及断开的设施网络不得进入候选。不能证明单向限制、飞机尺寸、交通或授权；原 ReviewedTaxiGraph/OperationalClearanceGate 不变，未签发许可。
- 读过 WilcoATC taxi.py、taxiways.py、runways.py 与 LocalTC runway_use.py、taxi_guide.py：可继续复用的候选，但不要重复移植同一短路或使用上游机场数据。StormATC README/MIT 已查，具体业务源码仍需核验；OpenFrequency 和 BlueSky 本轮未移植。
- Core 4 项、Host.Core 1 项新增合成回归；当前 Linux 环境无 dotnet，双平台 CI 为实际编译验收。电脑/完整验收统计不变。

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

## 2026-12-30 · PC-22 飞行计划统一入口电脑验证补录

- 用户实测确认通过：真实 SimBrief 用户名读取、本人确认门槛、无会话草稿与恢复、手动计划、明确绑定/激活、非法高度拒绝且旧计划不变。草稿恢复修复 `ffcdb12`，CI [#117](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52617461016) 双作业 success。人工证据与 CI 分开记录，详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- 仅文档补录，电脑验证 4/22（PC-19、PC-15、PC-02、PC-22），剩余当前可开始 PC-01/03/04/20；开发统计 44 模块 17/26/1/0、140 项 71/67/1/1、完整产品验收 0/44 维持不变。导航身份、真实 MSFS/COM、真实音频仍未由本项验证。

## 2026-12-30 · 新增电脑验证任务 PC-22（飞行计划统一入口）

- 仅文档：用户批准把 2-18 飞行计划统一入口纳入独立电脑验证项 PC-22，覆盖 `UnifiedFlightPlanWindow` 的真实 SimBrief 用户名读取、手动输入、无会话待用草稿、确认绑定当前会话、失败不覆盖原计划，以及重启后草稿丢失的已知边界。
- 更新 `docs/PC_VERIFICATION.md`（当前可开始 5 项，3/22 已验证）与 `docs/PC_TEST_GUIDE.md`（标题 PC-01 至 PC-22，新增操作步骤）；不修改代码、开发统计、既有电脑验证结论与完整产品验收（0/44）。PC-22 未实测，不预填通过；历史条目中的 3/21 保留当时数值。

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

## 2026-12-29 · 2-16 MSFS 2024 .flt 格式调研（功能阻塞）

- 基线 `05d95a3`，仅 main。已核对官方 SDK、Cardiff / Edmonton 两份公开 2024 保存文件；两者航点数均为 0，未取得能验证正向路线字段的原生样例。详见[完整调研与两份样例对照](MSFS_FLT_FORMAT_RESEARCH.md)。
- 功能 **BLOCKED / NOT_IMPLEMENTED**，只交报告与文档；现有 .pln 和四源确认不变，无新解析/导入入口或测试，不把调研标为功能完成。需真实带路线的 2024 FLT 和明确字段证据或由主控调整范围。
- 2-15 基线 CI #112 Linux/Windows success 已核对；非 2-16 新 CI。本地未运行 .NET/WPF，`LIVE_MSFS_VALIDATION=NOT_RUN`。44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44，不改 PC_VERIFICATION。停在 2-16 等主控，不开始 2-17。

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

## 2026-12-29 · 2-13 广播角色校正（离线）

- 基线 `1c05327`，功能提交 `9a7f570`（`[windows-test] 2-13: route boarding announcement to purser`，仅 main）。
- `CaptainAnnouncementService.CreateRequest`：`CaptainAnnouncementKind.Boarding` 使用 `AudioRole.Purser`，其余 11 种使用 `AudioRole.Captain`；自动、手动和重播共享该路径。沿用 GlobalAudioManager 的角色语音/频道配置与显式输出频道覆盖行为，不改变优先级、过期、输入审核和队列控制。
- `CaptainAnnouncementWindow` 新增说明：“登机广播由乘务长频道播出，其余由机长频道播出”。
- `CaptainAnnouncementServiceTests.EveryAnnouncementUsesExpectedRoleAndConfiguredChannel` 新增 12 个 DataRow 用例，显式覆盖全部枚举；不同角色配置不同频道及中英文 voice ID，逐个断言两条入队请求的角色、频道、语言和语音配置，模拟队列完成后无残留。原 `AutomaticPhaseAnnouncementIsBilingualAndDoesNotRepeat` 同时断言自动登机的中英文请求均为 Purser，保留文本/去重断言。
- CI Linux 全量 Core **1753/1753**、Host.Core **461/461**（均 0 失败、0 跳过）；Windows Host.Core **461/461**，Core 38 组筛选回归合计执行 1131 次通过、1 次跳过、0 失败（筛选组可能重叠，不是独立测试总数）；WPF Host Release **0 警告 0 错误**。本执行环境没有 .NET SDK，未运行本地 .NET/WPF 测试。 GitHub Actions [Acceptance CI #109](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52521511403)：Linux acceptance（job [162491845458](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52521511403/job/162491845458)）与 Windows acceptance（job [162491845760](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52521511403/job/162491845760)）均 success。
- 仅验证离线角色、配置选择和队列；真实 TTS/音色、声卡播放、Windows 人工 UI、COM、MSFS 未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。未改其他广播文案、真实设备、账户、地图、频率或空域数据。 统计不变：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44。 后续按任务卡顺序处理 2-14（2D 机场地面图），本卡不实现。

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

- `DestinationIntroductionLibrary` 支持 ICAO 与项目 `AirportRecordId` 双键，保留 5 条精修并新增全国 270 条通用到港文案（不编造地标；英文不含未核实城市/景点译名）；`DestinationIntroductionService` 增记录 ID 输入与变化检测；`DestinationIntroductionWindow` 显示机场名/记录 ID。
- 新增 `HostDestinationAirportResolver`（仅用已核验映射账本）与 `HostDestinationIntroductionDefaults`；`HostDestinationIntroductionWorkspace` 和 `MainWindow` 经解析器使用记录 ID。新增 Core 4 项与 Host.Core 2 项测试。
- 本地 Core **1731/1731**、Host.Core **456/456**、WPF Host Release **0 警告 0 错误**；CI 占位：GitHub Actions 运行 [52428679790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52428679790) 的 Linux acceptance（job `162182432737`）、Windows acceptance（job `162182433311`）均 **success**。真实 TTS/音频/MSFS/Windows UI 未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。统计不变：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整验收 0/44。

# Development Status

## 2026-12-29 · 2-8 Host 可选自动推出（离线安全编排）

- 新增 `sdk/pushback_protocol.hpp`（严格单行 `PUSHBACK id generation START|STOP`）与测试；Bridge 增加 `PUSHBACK`/事件 140 `TOGGLE_PUSHBACK`/`pushbackResult`，以既有 Guard 校验连接、运行、暂停、ground、遥测新鲜度与代次；不更改 TUNE/STANDBY/SWAP 与 2-5 结算语义。`LiveAirportBridgeHost.RequestPushbackAsync` 复用私有 stdin 管道和 6 秒回执窗口；`HostAutoPushbackWorkspace` 默认关闭、需显式打开，每个已核验推出复诵只自动启动一次，遥测过期/代次或会话变化/拒绝/离地/接管/语音忙碌即失败或停止，运动/完成只来自后续速度、航向与阶段证据，不自动重试、不伪造回执。`AtcSession` 仅在正确完成带批准 ID/场景的许可复诵时记录该事实，Host 通过 `GetLastCompletedClearanceReadback` 暴露。新增 `PushbackWindow` 与功能页“自动推出...”入口。
- 本地 Core **1727/1727**、Host.Core **454/454**（含 7 项自动推出测试与 Bridge 私有管道新测试）、WPF Host Release **0 警告 0 错误**、C++ 协议测试通过。CI 占位：GitHub Actions 运行 [52410423219](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52410423219) 的 Linux acceptance（job 162120824846）、Windows acceptance（job 162120824329）均 success。真实 MSFS 2024/SimConnect PUSHBACK 事件、真实推移动与 COM/音频未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`；不改变频率/空域数据、2-5 语义、44 模块 17/26/1/0 与 140 项 71/67/1/1；电脑验证总数因新增 PC-21 为 3/21，完整验收 0/44。

## 2026-12-29 · 2-7 广播文案真实感重做（首版，离线）

- `0cac680`：重写机长 12 类、客舱 4 类×双角色、餐食与 5 个目的地介绍的中英文长文案，新增 3 项文案契约测试；Core 1726/1726、Host.Core 447/447、WPF 0 警告 0 错误、Python 11/11；CI 占位符：GitHub Actions 运行 [52385578926](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52385578926) 的 Linux、Windows 作业均 success。不改接口、ATIS 逻辑、数据、统计与 PC 状态；全国 5 个目的地以外仍待补。


## 2026-12-29 · 2-6-R1 复诵快捷键统一与不确定语音人工确认

- `f16ff50`：`HostSpeechWorkspace.TranscriptNeedsReview` 将缺置信度/低置信度/需人工复核/非法置信度的 STT 文本交人工确认，不自动提交、不伪造置信度；`ReadbackWindow` 改用无线电面板配置的复诵键（默认 F9），主窗口 PTT/复诵分离；待确认稿在新 PTT、会话切换、PTT 取消、断连、接管与关闭时清理。新增 3 项 Host.Core 测试。
- 本地 Host.Core 447/447、WPF 0 警告 0 错误；[CI #101](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52380875418) Linux/Windows 均 success。2-5 语义、2-1/2-2 数据与统计不变；2-6 仍待主控验收，不进入 2-7，`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-29 · 2-6 Host 语音通话与复诵闭环（离线，待主控审查）

- MainWindow 的文本、窗口内 PTT（默认 F8，鼠标按住/松开、设置中的 PTT 键）、设备完成的自动复诵均经 `HostDialogueWorkspace.SendAsync` → `HostSessionWorkspace` 现有路由/候选/2-3 审批或 V2 复诵链。保留文字显示、错误/纠正和人工文字复诵；语音适配器必须显式注入。识别空白、低置信度、非最终/不可信置信度、超时、异常、过长或旧话轮拒绝进入通话。统一入口保留飞行记录的复诵事件。显示识别来源及播放文本；注入离线适配器时状态及通话日志明确标注“离线模拟”。
- 已发布的确定性许可/移交文本逐字合成；不播未审核的候选、旧通用许可、V2 中间确认提示。许可结构化保护字段生成复诵，先用现有 verifier 验证；Automatic 在管制话术设备完成后触发、ManualClick 与 PushToTalk 只接相应单次触发，人工语音 PTT 由 STT 进入同一核对。常规回复须不需要额外运行审核；拒绝不绑定新许可。旧未经过本语音运行时授权发布的雷达等 ATC 音频请求不会被直接播报；未增加新的紧急许可审批来源。当前 2-3 审批有效期用于签发消费，不另用其 5 秒审批窗口伪造播放完成；已经签发后的复诵仍需同一会话、指令、阶段/席位/计划和当前无线电状态。
- 一个共享 GlobalAudioManager 持有唯一设备输出租约；所有角色同一有界队列。安全最高、已授权许可/必要复诵次之、常规管制其后、普通客舱/机长等辅助最低（同优先级 FIFO）。设备模式物理输出全局串行，即使逻辑通道不同；高优先级请求停止低优先级输出，等待设备终态再开始，取消的许可/复诵不自动重放。未配置拒绝音频入队、保留文本；队列满/重复、TTS/设备失败均不产生虚假完成。客舱分段只在管理器的实际完成记录后继续；活动输出槽不等于设备已开始。复诵窗口及音频控制台不再支持人为标记设备完成或注入演示许可。
- 复诵的当前性绑定 Session 引用、呼号、阶段、席位、计划、语言、复诵模式、待复诵或移交 ID、无线电活跃频率及进程/代次/飞行序列。会话选择、飞机/阶段/频率变化、断开重连、接管或关闭撤销旧语音；设备仍未确认停止时禁止任何新物理输出与 V2 Begin/ExecuteAuthorized。自动/点击/按键的许可复诵真实设备开始及完成后才走核对；取消/失败或变化保持待复诵（或由原会话失效规则清除旧指令）；文字人工回退不依赖物理音频。
- 基线 `c6e982a4ac931fb50e618f53f9b00d9c86cc7c22`（2-5 主控批准）；功能 `0a97880545946259cb2f45c0f016e90ec53be07e`，编译修复 `cb3828ad670746c48b8f534c84e75559a308ba39`，停止回执/客舱补强 `ac7cf6dd266fffb7a7b6b5dd19dbcf5784a24c5f`，最终功能 `88079f40b9214693058da481c79d55a9f3d1c47f`（均 [windows-test]，仅 main）。首轮 #97 的 C# 变量命名冲突已修复；以下以最终代码的 CI 证据为准。
- [CI #100](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640)：Linux acceptance [job 161994860378](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640/job/161994860378) success，Core **1723/1723**、Host.Core **444/444**，均 0 失败/0 跳过，Python 11/11、C++ 离线协议/设施测试通过；Windows acceptance [job 161994860860](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640/job/161994860860) success，Host.Core 444/444（0 失败/0 跳过）、WPF Host Release 0 Warning(s)/0 Error(s)、38 组 Core 定向执行累计 1129 通过/0 失败/1 跳过（组间可能重叠，Linux 全量零跳过），OFFICIAL_SDK_NATIVE_BUILD=PASS、PACKAGE_STATUS=success、LIVE_MSFS_VALIDATION=NOT_RUN。本地执行环境没有 .NET SDK，C# 和 WPF 证据来自上述 CI；本地 Python 11/11、7 组 C++ 离线协议/设施测试、git diff --check 通过。
- 本卡只证明离线可注入设备与确定性回执链。生产默认没有麦克风/声卡适配器、没有自动联网，不伪造识别置信度或播放回执；可选豆包 STT 客户端目前没有可信 provider confidence，因此其最终文本需要人工文字确认；真实网络、凭据、音色授权、设备和声学效果尚未测试。真实 Windows 麦克风/声卡、全局键盘/摇杆 PTT、MSFS 2024、COM 读写/采样/结算、8.33 kHz、实际跨代次结算恢复及真实音频试听均留 PC 验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。没有设备终态证明时禁止启动另一物理输出或 V2 调频；保留文字功能与安全门。
- 2-5 已批准语义不变；默认启动仍禁用真实 V2 Bridge 组合，仅命令行显式参数 `--enable-live-v2-handoff` 进入已有组合，缺可信来源仍不可用；原生 `on_ground` 为 true/unknown 时禁止自动换频（UI 明示）。不改 2-1/2-2 数据、频率、PC_VERIFICATION；44 模块 17/26/1/0、140 追踪项 72/66/1/1、电脑验证 3/20、完整产品验收 0/44 保持原值。不自行给任务打勾、不宣布主控通过、不进入 2-7。

## 2026-12-29 · 2-5 主控批准离线验收

- 主控已明确批准 2-5 离线验收；验收基线为代码 `6270f9dd11d016fd6c031e57b20379fe316ed157`、此前文档 `ce163cc63a2bb1eb05a7488037a42c323184a594`，依据 [CI #96](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675) Linux/Windows 均 success、Core 1721/1721、Host.Core 421/421、Python 11/11、WPF Release 0 警告/0 错误以及官方 SDK 原生编译/打包通过。此前“待复核”属于审查历史，本记录为最新结论：**2-5 离线开发与回归验收通过**。
- 此批准不代表真实 COM/MSFS 2024、音频/TTS、8.33 kHz、实际跨代次独立结算恢复或 PC/完整产品验收通过；默认安全关闭行为与未验证缺口不变，`LIVE_MSFS_VALIDATION=NOT_RUN`。不调整 2-2/2-3/2-4 完成状态、44 模块 17/26/1/0、140 追踪项 72/66/1/1、PC 3/20、完整产品验收 0/44，不改数据、频率或 PC_VERIFICATION。
- 本次只记录主控批准，不修改运行代码。下一项建议为 2-6 Host 语音通话与复诵闭环（离线）；正式任务范围须在开工前明确，尚未开始 2-6 编码。

## 2026-12-29 · 2-5 主控审查补强（离线，待复核）

- 基线 `98ab85a`；审查补强代码 `6270f9dd11d016fd6c031e57b20379fe316ed157`。修复四类闭环缺陷：① 激活备用必须复用原始 HandoffOperationContext，当前备用应为已核验的目标频率，而非移交开始时的原始备用；② 原生独立匹配后态提供 ObservedApplied 回执，更新的完整独立电台样本提供结算，再由第三个严格更新的观察供既有 RadioWriteCoordinatorV2 核验；③ 原生电台序列不再随遥测输出/单一回调递增，只有完整新活动/TX、备用与 metadata 观测组进入新序列，结算须全部在发送后采样、同代次且当前 TX 匹配；④ 传输绑定进程实例/Host generation/epoch/原生 generation，私有管道发送前复核并固定原始代次；独立结算先于查询到达时保留至消费，异代次、断连、未知写入不能自动释放/重发。
- [CI #96](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675) 对代码 `6270f9dd11d016fd6c031e57b20379fe316ed157`：Linux acceptance [job 161958826937](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675/job/161958826937) success，Core 1721/1721、Host.Core 421/421，均 0 失败/0 跳过，Python 11/11、便携 C++ 协议通过；Windows acceptance [job 161958827543](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675/job/161958827543) success，Host.Core 421/421、WPF Host Release 0 Warning(s)/0 Error(s)、Core 定向回归（末组合 553 通过/1 跳过/0 失败，非全量）、OFFICIAL_SDK_NATIVE_BUILD=PASS、PACKAGE_STATUS=success。
- 仍存在的边界：不改变 MainWindow 默认不注入真实 V2 控制器的行为；真实机模/COM/SimConnect 事件、实际无线电采样时序与结算、8.33 kHz、真实跨代次独立结算恢复、音频/TTS、PC 验证仍未实测。无跨代次正向证明时保留潜在在途写入阻塞，不以重连/超时/取消代替结算。`LIVE_MSFS_VALIDATION=NOT_RUN`，无真实 MSFS 运行。
- 仅 main；2-5 仍待复核（🔄），不宣告验收通过、不进入 2-6、不改变 2-2/2-3/2-4 状态；2-1/2-2 数据/频率、PC_VERIFICATION、44 模块 17/26/1/0、140 追踪项 72/66/1/1、PC 3/20、产品验收 0/44 均保持不变。

## 2026-12-28 · 2-5 Bridge 严格备用/交换与 Host V2 生产电台组合（待主控审查）

- 功能提交 `bc223ba8a023c9f4cc3e7035fc200f16a6a78149`（`[windows-test]`），仅 main。SDK Bridge 的 TUNE 保持既有 observe/Guard 语义；新增严格 STANDBY/SWAP 解析、备用与能力 metadata 两秒新鲜度/可用性/状态/频道间隔/序列门槛、独立最终 `radioSettlement`，事件与订阅迁至未占用 ID 128–139；缺字段、不支持映射、旧读回、重复/乱序 ID、过期待确认均拒绝且不猜测。
- Host 新增 `IBridgeRadioV2Transport`/`LiveBridgeRadioV2Transport`/`HostBridgeHandoffControlSource`、`LiveBridgeRadioControllerV2`、`HostControllerAvailabilityAuthority`、`HostRadioHandoffRouteSource`、`HostRadioHandoffComposition`；显式组合根加载并校验四份本地数据、使用已核验映射，以真实 Bridge 遥测/结算提供 V2 读写能力，不注入测试假来源。MainWindow 显式开关才创建该组合，默认 `controller=null` 的失败关闭路径不变。
- 验证：本地 Core 1720/1720、Host.Core 419/419、Python 11/11、WPF Host Release 0 警告 0 错误；C++ 协议离线测试通过。[CI #95](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52325527277)：Linux acceptance job `161830919290` success（Core 1720/1720、Host.Core 419/419、Python 11/11），Windows acceptance job `161830918750` success（Host.Core 419/419、WPF Host Release 0 Warning(s)/0 Error(s)、Core 定向回归、官方 SDK Bridge 编译/链接/打包及 C++ 测试）。真实 MSFS/COM、真实机模事件响应和 Windows 私有管道未执行，`LIVE_MSFS_VALIDATION=NOT_RUN`。
- 边界：不改 Core 的 `IRadioControllerV2`/`RadioHandoffSessionV2` 校验规则与接口、不改统计（44 模块 17/26/1/0，140 追踪项 72/66/1/1，PC 验证 3/20，完整产品验收 0/44）；不改变 2-2/2-3/2-4 状态，不进入 2-6，不自行宣告任务卡验收通过。2-5 保持 🔄 等待主控审查。

## 2026-12-28 · 2-2 V2 当前移交话术时机修复

- 提交 `dd5c624`：`RadioHandoffSessionV2.GenerateHandoffPhraseology` 在现有当前授权检查通过后固定 `Immediate`，不再由塔台→离场等路线种类推断已经过去的条件式联系时间。保留当前上下文、精确路线与控制代次校验。
- 新增 1 项 Core 回归。GitHub Actions [CI #82](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52174638270) Linux/Windows 双作业均 success；Linux Core 1678/1678、Host.Core 364/364，Windows 官方 SDK Bridge 编译、打包与定向测试通过。
- 2-2 继续开发中；2-3 暂停；没有真实 MSFS 实机验证或清单状态变化。

## 2026-12-28 · R01.04 身份清理 CI 验收完成

- 提交 `5c993b5` 修正呼号身份比较，使用规范化值判断大小写与首尾空白，避免同一航空器更新被误判为新身份。
- GitHub Actions [CI #81](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52172928408) Linux/Windows 双作业均 success。Linux Core 1677/1677、Host.Core 364/364、Python 11/11；Windows 定向回归、WPF 构建、官方 SDK Bridge 编译/链接和 Bridge Monitor 打包均通过。
- R01.04 的本项离线 Core 安全修复已取得跨平台 CI 证据。Bridge 自动身份发现、Host 生命周期闭环和 MSFS 2024 实机验证仍未完成，不能关闭 R01.04 或 2-2。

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

- 新增 `CopilotChecklistModels`、`CopilotChecklistLibrary`、`CopilotChecklistSession`：4 类机型 × 10 阶段原创通用检查单（160 项）；读取不自动确认，允许手动确认；阶段回退清空后续阶段；进近/着陆显示未确认的着陆构型提醒；复飞重置进近和着陆；换机型类别清空确认。
- 仅 Core 状态与模板；不接机模探测、真实音频/TTS、全局快捷键、Host/WPF 界面、模拟器数据或自动播报。R09.01/R09.03/R09.05 进入 🔄，R09.02 仍 ☐，不勾选 ☑️。
- 本地：Core **1430/1430**、Host.Core **219/219**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `ca17d19` 已推送；GitHub Actions 运行 [#51671274498](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51671274498) 已成功。
- 统计：44 模块 ☑️4/🔄26/⚠️1/☐13；140 追踪项 ☑️21/🔄84/⚠️1/☐34；电脑验证 0/19；完整产品验收 0/44。

## 2026-12-25 · MOD-19 V19 复诵与转频独立配置及六种组合（离线子范围）

- `AtcSession` 增加自动/人工转频模式和人工授权状态：人工模式下点击、快捷键、驾驶舱手调触发授权后才允许确认转频；未授权、重复授权、错误触发和无待交接均拒绝；待交接可取消/完成/改阶段并清理授权，模式切换不改变另一配置。覆盖六种复诵/转频组合及三种人工触发。
- 新增 Host schema v2 设置（兼容 v1）、工作区快照/授权入口和 WPF 复诵窗口显示；这是离线配置/状态，不是实际 COM 调谐或系统级快捷键。
- 本地：Core **1421/1421**、Host.Core **219/219**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `833a878` 已推送；CI 待核实。V19 进入 🔄、未勾选 ☑️。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄81/⚠️1/☐37；电脑验证 0/19；完整产品验收 0/44。

## 2026-12-25 · MOD-18 R01.05–R01.08/V18 Host 离线复诵控制台与 PTT 设置（离线子范围）

- 新增 `HostReadbackWorkspace`、WPF `ReadbackWindow` 和主窗口“复诵控制...”入口，暴露自动/点击/PTT 模式、复诵文本、核对/中文纠错和播报生命周期状态；不发出许可、不写 COM、不播放真实音频。
- 新增 `HostReadbackTriggerSettingsStore`，以严格 JSON 保存模式与窗口内演示 PTT 键（默认自动/F8；不保存凭据）；全局键盘/摇杆 PTT、真实 TTS/STT 和实机验收未完成。
- 本地：Core **1402/1402**、Host.Core **214/214**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `f95f545` 已推送，TeamCity CI 仍 pending；各项保持 🔄。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄80/⚠️1/☐38；电脑验证 0/19；完整产品验收 0/44。

## 2026-12-25 · MOD-17 R08.05/R08.06/R08.07 分角色音色分配与未验证状态（离线子范围）

- 新增 `TtsVoiceAssignment`：按角色与管制席位配置本机授权音色、音量、语速和风格；校验授权清单、唯一键、席位规则、范围和风格长度；随 TTS 设置持久化。
- 新增 `TtsVoiceAssignmentsWindow` 并接入 `TtsSettingsWindow`；试听明确提示真实音频未接入。新增 `DoubaoTtsStatusEvaluator`/`DoubaoTtsServiceStatus`，模型/音色可用性与额度必须显示“未验证/未知”。
- 本地：Core **1402/1402**、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998）。提交 `b6331ff`、`b4ead9a` 已推送，CI 仍 pending；三项保持 🔄。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄80/⚠️1/☐38；电脑验证 0/19；完整产品验收 0/44。


## 2026-12-25 · MOD-17 R08.04 授权音色 ID 允许清单（离线子范围）

- `DoubaoTtsSettings` 增加 `AuthorizedVoiceTypes`；校验最多 128 项、ID 格式与重复项，并随 TTS 非密钥设置保存。`TtsSettingsWindow` 增加多行输入；仅表示操作员本机登记，不代表云端音色已授权。
- 本地：Core **1400/1400**、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `3d092e3` 已推送，CI 仍 pending；R08.04 保持 🔄。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄77/⚠️1/☐41；电脑验证 0/19；完整产品验收 0/44。


## 2026-12-25 · MOD-17 R08.03 豆包 TTS 安全配置（离线子范围）

- 新增 `DoubaoTtsSettings`、`DoubaoTtsSettingsValidator`、`DoubaoTtsSettingsStore`、`HostDoubaoTtsSettingsWorkspace` 与 WPF `TtsSettingsWindow`；主窗口增加“语音合成...”按钮。只保存官方端点、资源 ID、认证模式和环境变量引用名，不保存或读取密钥值；限制 `DOUBAO_TTS_` 前缀变量、官方 WSS 端点及严格 JSON 文件。
- 本地：Core **1399/1399**、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `c4cafa1` 已推送，CI 仍 pending；真实豆包 TTS 连接、音色授权与额度未验证，R08.03 保持 🔄。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄76/⚠️1/☐42；电脑验证 0/19；完整产品验收 0/44。


## 2026-12-25 · MOD-16 R08.01/R08.08/R08.02 离线安全配置、密钥保护与转写闸门

- **R08.01/R08.08**：新增 `DoubaoSpeechSettings`、`DoubaoSttSettingsValidator`、`DoubaoSttSettingsStore`、`SpeechSecretRedactor`、`HostDoubaoSttSettingsWorkspace` 与 WPF `SpeechSettingsWindow`。只保存端点、资源 ID、认证方式和**环境变量引用名**，不读取、也不把密钥写入配置文件；界面只显示环境变量是否存在，诊断文本可通过脱敏器处理。默认官方端点为 `wss://openspeech.bytedance.com/api/v3/sauc/bigmodel_async`；真实豆包连接、账号权限与云端日志审计未验证。
- **R08.02**：新增 `SpeechTranscriptTurnGate` 与 `MandarinAviationTextNormalizer`。按 PTT 轮次和代次隔离部分字幕与最终字幕，取消/断开/新轮次后拒绝迟到结果，低置信度和残留中文数字单位要求人工复核；规范化映射洞/幺/两/拐及全角数字，处理多数字序列与小数读法并保留原文，不记录音频和凭据。
- 本地：Core **1392/1392**、Host.Core **195/195**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留现有 CS1998 警告）。提交 `2c4925f`、`a862ea3`、`0d66cb8` 已推送 main；TeamCity CI 仍 pending，未取得通过证据前 R08.01/R08.02/R08.08 保持 🔄。
- 统计更新：44 模块 ☑️4/🔄24/⚠️1/☐15；140 追踪项 ☑️21/🔄75/⚠️1/☐43；电脑验证 0/19；完整产品验收 0/44。真实豆包 STT/TTS、Windows 音频输入和人为操作未验证。


## 2026-12-24 · MOD-12 / R06.01 计划来源与 AI 参与声明
- `SimBriefPlanResult.Source`/`AiInvolved` and computed disclosure texts separate network fetch, synthetic fixture, operator OFP and unknown input; WPF preview displays source and AI participation before preview version. Parser fills source from payload.
- Local: Core **1378/1378**, Host.Core **192/192**, WPF Host Release **0 warnings 0 errors**. Commit `b6c51e7`; TeamCity #107/#108 pending. R06.01 remains 🔄.

## 2026-12-24 · MOD-12 / R06.01 已确认预览计划接入（离线子范围）

- `FlightPlanActivationRequest`/`ActiveFlightPlan`/`FlightPlanActivationResult` and `AtcSession.TryActivateFlightPlan` bind a pilot-confirmed, current, AIRAC-accepted and aircraft-compatible preview into session plan context; callsign change clears it. No navigation identity validation, COM/radio tuning, phase/station change or clearance generation.
- Host previews are versioned and owner-session bound; `HostFlightPlanCoordinator.ActivatePreview` requires explicit confirmation and a current preview; AIRAC rejection blocks activation. WPF `SimBriefImportWindow` adds confirmation/activation controls and the main session table shows the active-plan label.
- Local: Core **1374/1374**, Host.Core **190/190**, Python **11/11**, WPF Host Release **0 warnings 0 errors**. Commit `6789668` pushed; TeamCity success: master #101 / Job 1 #102. Also recorded `5572dd8` success #97/#98. R06.01 remains 🔄 (real SimBrief/FMS, navigation identity, plan activation in routing/ATC and simulator verification remain open). Development counts unchanged: 44 modules ☑️4/🔄23/⚠️1/☐16; 140 tracking items ☑️21/🔄72/⚠️1/☐46; PC verification 0/19; full product acceptance 0/44.

## Current governing decision and status — 2026-12-17
- User confirmed Option A: use MSFS 2024 default/installed supported third-party airports and scenery as the airport base; author the ATC system and ATC-specific data independently.
- Revised V2 Stage 1 target: map the 270 candidate airport records to MSFS airport facility/scenery identifiers and record match/availability plus geometry capability where supported.
- Current airport catalogue check: 270 candidate records; 0 MSFS scene/facility matches verified; 270 unverified.
- Legacy city evidence comprises 88 airport-to-city association rows and 85 unique city/service-area labels. The 85 labels are preserved as candidate-only seeds in `data/city-node-candidates.json`; they do not represent final ATC topology. Administrative-location research is archived and no longer an acceptance requirement.
- Stop external city/administrative-location/scheduled-service research. No need to prove real-world city or administrative location for the airport mapping gate.
- All frequencies, controller positions, city terminal/ACC sectors, handoff routes, phraseology and ATC logic remain project-authored. Do not import real frequencies, procedures or handoff tables.
- 2026-12-23: user explicitly required airport frequencies to be written without waiting for MSFS facility evidence. Frequency authoring uses the project `airportRecordId`; simulator binding remains a separate mapping-ledger step. The formal plan now contains 270 airports, 1620 logical airport positions (1350 communication groups), 267 ACC sectors and 2964 handoff routes; APRON is merged with GND by default.
- 2026-12-23: 主控和协作 AI 只能从 140 项追踪清单中选择/推进任务；任务说明须写明追踪项编号、范围、验收边界和未完成项，主控审查、测试和 CI 证据确认前不得标 ☑️。
- 2026-12-23: 用户明确当前没有可用 Windows 测试电脑；需要 Windows/MSFS 2024、真实 COM 或真实设备验证的项目暂置待定，待用户以后到网吧时统一处理。不依赖这些条件的离线项继续推进；待定不算验证通过，也不改变产品完成计数。
- The initial Option A decision commit was documentation-only. Subsequent AIRMAP-001 commits now update the native bridge source, add city-node candidate JSON/schema and regression tests; live MSFS validation remains pending.
- 2026-12-22：用户授权在 R01.10 等待实机报告期间推进 R01.04。Core 新增 `AtcSessionManager` 多机会话隔离、呼号歧义拒绝和可选事件 ID 内存去重；Windows Host 已有离线工作区和 WPF 开发预览，并增加实验性 Bridge 接入、可选本机呼号、`flightSequence` 与 `sim:user` 自动会话。Bridge 已提供带缺席清理规则的进程内交通 `trafficToken`，Host 现允许操作员从完整交通快照建立交通会话并按完整快照清理；自动准入、席位推断、跨进程飞行身份和完整实机验收仍未完成，R01.04 保持 🔄。详见[最新任务与状态](HANDOFF.md#r0109-retention-and-date-filter)。- 2026-12-23：R01.09 增加本地通话历史日期筛选与保留清理：Core 支持按最老天数/会话数/总大小清理已校验会话 JSONL，损坏、未知、链接和非法命名文件不删，活动会话保护；Host 历史窗口增加本地日期范围筛选和保留清理页，先预览再二次确认。合并 AI-A/AI-B 及主控 Host 接线后本地 Core 1132/1132、Host.Core 103/103、Python 11/11；WPF Host Release 0 警告 0 错误。R01.09 按原清单进入 ☑️；静态加密、云备份、历史会话恢复不属本项原清单，Windows 桌面操作和实机验收暂缓。开发统计：模块 4/16/1/23，追踪项 20/47/1/72。

- 用户确认 V2 阶段三继续按原清单推进，技术复杂性由项目后台处理。MOD-01 / R01.09 已有本地持久化、通话/复诵查询、通话搜索和 JSONL 导出 Core 能力，并已接入 WPF Host 的本地历史窗口；R01.01 已支持中文/English 确定性管制回复、复诵和纠错文本及 Host 全局语言切换；V18 已增加复诵播报开始/完成/失败/取消状态与独立事件；R01.03 已增加已知中文航司别名识别和英文航路边界；Global Audio Manager 已建立全角色共享音频队列，并增加按优先级排序、过期丢弃、按逻辑通道的活动播报、停止确认式抢占、手动暂停/内存历史和分角色音频配置；WPF Host 已有分角色音频设置窗口、本地保存及中英文分支音色配置；Core 音频管理器已支持按逻辑输出通道播放，Host 音频设置已可配置角色输出通道；MOD-20 已建立十家国内航司的 ICAO/IATA 初始呼号目录，支持英文无线电呼号识别、公开资料交叉核对的中文无线电台呼号、呼号称读文字（含 ICAO 尾字母）、规范化键以及会话/复诵别名匹配；MOD-05 已建立七类席位项目原创中文专业用语库并完成开发验收；机场身份/省区/模拟器状态字段与校验已完成开发验收；MOD-04/MOD-03 已建立 7 地区、267 城市节点、270 机场、1620 个逻辑席位（1350 个通信组）、267 ACC、1617 个原创启用频率和 2964 条交接路线；频率计划不等待 MSFS 设施证据；Host 已接入频率计划和机场设施映射的覆盖面板；270 机场已实现 APRON/GND 机坪合并席位和 9 段交接链；清单分为开发完成与电脑验证两轨，电脑验证任务见 PC_VERIFICATION.md；MOD-01 / R01.10 已有确定性安全许可审核门、AtcSession 接线、持久化审核事件、决策时刻证据新鲜度校验，以及 Bridge 原始环境天气观测采集与 Host 接收；MOD-31 / R16.11 已增加离线一键系统诊断与脱敏 JSON/Markdown 报告导出（不连接 MSFS/COM/语音服务）；Host 已增加航线区调预览，把正式频率计划 0.5.0 与操作员逐段提供的 ACC 责任席声明交给离线解析器，显示航段、频率、交接边和问题（不导入飞行计划、不连接 MSFS、不自动转频）；R01.03 已加入报告航向与复合飞行参数识别，R15.01 已建立离线航班自动记录 Core 基础并接入 Host 自动采集（真实 MSFS/COM 调谐、回放与云备份未完成）；V01 已增加 AI 候选意图 Core 安全边界、供应商接口、会话异步路径和审核事件，并接入 Host 离线演示复选框与演示供应商；真实模型、语音与正式对话界面尚未接入；MOD-30 已有离线 ATIS 情报代码与中英文文本能力（R14.02/R14.03 已通过 Windows CI 纳入开发完成口径；R14.04 已有离线播放编排与 Host 入口，真实音频/语音未做），R15.03/R15.04 已有离线只读回放核心并接入 Host 回放窗口（真实记录接入未做）；MOD-32 / R15.08 已有本地记录检索、单飞行导出与保留策略（Host 归档窗口已接入；可选云备份未做）；R14.01 已增加离线气象输入适配（MSFS/COM 天气读取未做），R15.02 已增加副驾驶与客舱事件时间戳及校验，并接入 Host 机组事件记录入口和用户设置（真实机组语音/实机未做）；R15.05–R15.07 已增加离线着陆分析核心（多次接地/弹跳/复飞/再次着陆、指标与缺测来源/单位、跑道坐标和分层规则评分；未接回放、Host、MSFS 或真实机型规则数据）；R14.05/R14.06 已完成 Host 只读天气观测面板（本机采样与机场 METAR 分离、机场 QNH 来源限制、过期/异地/未验证标注、不推断跑道；R14.01 的真实 MSFS/COM 天气读取仍未做）；周边飞机交通、机场级气象解释、跑道占用、生产证据提供器和 Windows/MSFS 实机仍待完成；Host 已增加手动计划草稿窗口，复用 Core 的未解析草稿、整版差异确认和显式替换，不导入或激活飞行计划。MOD-38 已增加外部真实航班只读接口与独立 Host 图层（R04.10 接口预留完成，R16.04 因真实来源未接仍为 🔄），不连接真实外部航班服务。见[最新任务与状态](HANDOFF.md#r0109-retention-and-date-filter)。

- 2026-12-23：R01.04 增加管理器级事件 ID 持久去重：新增 `IAtcProcessedEventStore` 与 `AtcProcessedEventJournalFileStore`，仅持久化事件 ID、会话 ID 和消息哈希，最多保留最近 4096 条；`AtcSessionManager` 启动时加载、处理后追加，加载/追加失败时降级为有界内存去重，不中断路由。Host 在本地历史可用时把去重文件放在应用数据目录的 `processed-events.jsonl`。新增 5 项 Core 与 1 项 Host 去重测试；本地 Core 1122/1122、Host.Core 95/95、Python 11/11；WPF Host Release 0 警告 0 错误。R01.04 仍为 🔄（会话身份持久化、自动遥测、自动交通准入、跨进程身份和实机验收未完成）。

- 2026-12-23：R01.04 增加多会话阶段转换：`AtcSessionManager.TryTransitionFlightPhase`、`HostSessionWorkspace.TransitionFlightPhase` 和 WPF 主窗口“变更阶段/应用阶段”。阶段转换受单机状态机和期望阶段校验保护，过期或缺失会话不改变任何状态；新增 5 项 Core 与 2 项 Host 阶段测试。R01.04 保持 🔄（未接自动遥测、自动交通准入、跨进程身份或持久化去重）。本地 Core 1107/1107、Host.Core 87/87、Python 11/11，WPF Host Release 0 警告 0 错误。代码提交 [51fde25](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/51fde25aa2b492863a1c0cd89f0e7d6e4cbfb948) 的 [CircleCI](https://app.circleci.com/workflow/43c459c7-9cf6-419e-be59-c34f690fcc42) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- 2026-12-23：R01.01 英文输出闭包与 R01.03 口语数字/单位参数识别、Host 最近报文识别字段展示已合入并通过 Windows CI；Core 1102/1102、Host.Core 85/85、Python 11/11，WPF Host Release 0 警告 0 错误；两项转为 ☑️。未接入真实 STT/TTS、豆包、MSFS 或完整英文 UI。代码提交 [460afb0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/460afb04467fd6bd211bd3b00e12749163276824) 的 [CircleCI](https://app.circleci.com/workflow/9d5aa272-b9ce-457a-8c6f-fa8bcce9c13d) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行全部 Host.Core 测试并执行 Core 定向回归（含两个新测试类）。

## Repository state
- Repository: lzsg158/Chinese-AI-ATC-Pro
- Canonical branch: main only. Do not create branches or a replacement repository.
- M1-02 implementation commit: bc20546261236021829ba7a2632ee188fed76e99.
- M1-02 GitHub Actions run 49533020732 succeeded: Release build passed with 0 warnings and 0 errors; 53 tests passed, 0 failed, 0 skipped.
- CI: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49533020732.
- 上述 M1-02 为历史结果。当前使用 [CircleCI](TESTING.md) 构建和测试，原 GitHub `main` 保存成果。
- Phase 1 accepted Core commit: dc2d62f34500bb74f6c67ddf6ff883f1f462330d; exact CI run 49559389225; Release build 0 warnings/0 errors; 220 tests passed, 0 failed, 0 skipped.

## Existing implementation baseline
- .NET 8 Core library, deterministic Chinese intent parser, conservative response engine and single-aircraft session.
- .NET 8 console demo and offline HTML phone demo.
- Architecture, roadmap, airport coverage, fictional frequency schema and project handoff documents.
- Automated MSTest project under tests/ChineseAiAtc.Core.Tests.
- Core text readback verifier checks callsign, runway, altitude, heading and speed against a pending structured instruction.
- The 270 airport records are a candidate coverage index with unique internal IDs. The legacy city labels now yield 88 airport-city association rows / 85 unique candidate labels, retained only as planning seeds. MSFS facility identifiers and visual scenery matches remain unverified.
- Frequency master has empty regions, cities, airports and handoffRoutes.
- A native Windows x64 SimConnect bridge source exists in `sdk/` with global airport inventory and per-airport facility detail modes. It is not yet compiled against the installed official SDK or live-tested in MSFS; integration is not accepted.

## Completed engineering tasks
- [x] Create automated Core unit-test project and GitHub Actions test workflow.
- [x] Add durable product requirements, project master, decisions, API reference, testing and handoff documents.
- [x] Verify Core build and baseline tests.
- Evidence: commit 258d255ab780471f30566aa7d50894263dbe2441; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49528107029; 7 tests passed.

## M1-01 — Structured readback verification core (completed)
- [x] Add structured pending instruction model.
- [x] Verify callsign, runway, altitude, heading and speed.
- [x] Distinguish correct, incorrect, incomplete and no-pending-instruction results.
- [x] Keep a pending instruction after an incorrect/incomplete readback.
- [x] Clear the pending instruction only after a correct readback.
- [x] Add regression tests.
- Evidence: commit 67bd2b9111434defd50c5909549de78c802066a3; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49529120442; 17 tests passed.

## M1-02 — Flight-phase state machine and logical controller handoff (Core complete)
- [x] Add explicit, deterministic flight-phase transition rules.
- [x] Require the expected current phase to reject stale transition events.
- [x] Reject invalid phase skips, duplicate transitions and unknown target phases.
- [x] Map each flight phase to its responsible controller position.
- [x] Track active controller, expected next controller and pending handoff separately.
- [x] Block handoff initiation while a readback instruction is pending.
- [x] Permit handoff initiation after a correct readback.
- [x] Do not change the active controller until active COM frequency verification is reported.
- [x] Cancel a pending handoff when a phase change makes its target stale.
- [x] Add transition, controller mapping, readback gate and handoff regression tests.
- [ ] Verify actual COM frequency and perform real automatic/manual radio tuning; requires later radio/SimConnect integration.
- Evidence: implementation/test commit bc20546261236021829ba7a2632ee188fed76e99; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49533020732; 53 tests passed.

## M1-03 — Fictional frequency catalogue and radio handoff contract
- [x] Add typed, versioned frequency-plan models matching the project JSON format.
- [x] Add JSON reader/writer with COM-unit string enum support.
- [x] Validate COM band range, decimal precision, 25 kHz raster and supported 8.33 kHz channel labels.
- [x] Validate region/city/airport/position/sector relationships and handoff route references.
- [x] Detect duplicate enabled frequencies within the same simulated control region; permit reuse across distinct regions.
- [x] Add COM1/COM2/COM3 active/standby radio observation and tune interfaces.
- [x] Add manual and automatic standby-frequency handoff orchestration with active-frequency re-read verification.
- [x] Replace caller-supplied boolean handoff confirmation with a timestamped radio observation matching the configured frequency and COM unit.
- [x] Add regression tests for catalogue loading, relationships, duplicate assignments, channel raster, radio mismatch, manual/automatic transfer and readback gating.
- [ ] Implement and test a real MSFS 2024 SimConnect COM radio adapter on Windows.
- [ ] Populate nationwide airport, city, ACC and handoff-route data. The production frequency master remains an empty, explicit catalogue skeleton; the sample file is fictional test data only.
- M1-03 acceptance: commit 00563310fe21027abe9a5d718bd6d5deba4de532; CI run 49538822829 succeeded; Release build passed and 84 tests passed, 0 failed, 0 skipped.

## M1-04A — Official airport identity registry (completed)
- [x] Read the CAAC transport-airport directory snapshot dated 2025-12-31 across all 27 pages.
- [x] Register 270 airport identity records, with 270 unique internal IDs and names.
- [x] Preserve the source page number and URL for every record.
- [x] Add a versioned airport catalogue model, JSON reader/writer and structural validator.
- [x] Add airport-catalog.schema.json with a fixed 270-record baseline.
- [x] Add tests for the official record count, uniqueness, provenance, safe unknown fields, policy and JSON round-trip.
- [x] Verify the M1-04A GitHub Actions run for the exact commit.
- [ ] Verify MSFS 2024 airport-scene identifiers individually.
- [ ] Verify scheduled-service status per airport. The official aggregate is 266; the list does not identify the four airports without scheduled service.
- No frequencies were generated or imported in this subtask. The production frequency master remains empty.
- M1-04A acceptance: commit 3701607bcd9f5474ae491bbfc0d5c31b4b060869; CI run 49541858505 succeeded; Release build passed with 0 warnings and 0 errors; 91 tests passed, 0 failed, 0 skipped.

## M1-04B1 — First verified city-mapping batch (completed)
- [x] Add cityMappingStatus and cityMappingSourceUrl to every airport identity record.
- [x] Verify 10 core airports' city associations from government, airport-operator, CAAC or airline sources.
- [x] Store a separate evidence URL for each verified mapping.
- [x] Keep the remaining 260 city mappings explicitly unverified.
- [x] Keep all MSFS scene identifiers unverified; no simulator was available for scene inspection.
- [x] Add regression tests for verified-city evidence and rejection of a verified mapping without a source URL.
- [x] Verify the M1-04B1 GitHub Actions run for the exact commit.

## M1-04B2 — Second verified city-mapping batch (completed)
- [x] Verify 10 additional airport-to-city mappings from government, CAAC, airport-operator or airline sources.
- [x] Store a separate evidence URL for each verified mapping.
- [x] Increase verified airport-to-city mappings from 10 to 20; keep the remaining 250 unverified.
- [x] Keep all MSFS scene identifiers unverified; no simulator was available for scene inspection.
- [x] Extend tests to assert the exact 20 verified airport/city pairs.
- [x] Verify the M1-04B2 GitHub Actions run for the exact commit.

## M1-05 — Core readback dispatch modes (completed; voice playback pending)
- [x] Add automatic, manual-click and push-to-talk readback modes.
- [x] Automatically create a deterministic readback text payload when an instruction is assigned in automatic mode.
- [x] Require an explicit click trigger in manual mode.
- [x] Require a push-to-talk trigger in key mode.
- [x] Reject mismatched triggers and prevent duplicate dispatch of the same pending instruction.
- [x] Keep the protected instruction pending until a correct readback is verified.
- [x] Clear the dispatch state only after correct verification.
- [x] Add regression tests for all three modes, trigger mismatch, duplicate prevention, retry state and instruction clearing.
- [ ] Connect dispatch payloads to real TTS playback and the global audio queue; this belongs to the later voice stage and is not claimed complete here.
- Acceptance: commit b54cb07f34a5a89f252f188dfd4f2b8d52f40189; CI run 49547530848 succeeded; Release build succeeded and 102 tests passed, 0 failed, 0 skipped.

## Current development phase
**Phase 1 — Chinese ATC Core and controller workflow: ACCEPTED and CLOSED (2026-12-15).**
V2 Stage 3 development is active. MOD-01 / R01.09 Core includes durable event history, call/readback queries, search and JSONL export; MOD-01 / R01.10 has a fail-closed deterministic clearance-review gate. Production Host integration, trusted evidence providers and live MSFS checks remain pending. Nationwide deployment has not been accepted.

## Phase 1 completion gate — all criteria accepted
- [x] Deterministic Chinese ATC parser and conservative response baseline.
- [x] Structured text readback verification for callsign, runway, altitude, heading and speed.
- [x] Flight-phase state machine and logical controller handoff.
- [x] Fictional frequency catalogue model, validation and Core automatic/manual handoff coordinator.
- [x] Core automatic/manual-click/push-to-talk readback text dispatch and duplicate protection.
- [x] Core Chinese correction phraseology, tied to the original instruction and expected values.
- [x] In-memory unified session event journal with ordering and event/session/correlation IDs.
- [x] Deterministic phraseology/parser coverage for seven positions and nine agreed Core intents.
- [x] End-to-end workflow and stale-handoff cancellation tests.
- [x] Safety validation for malformed instructions, conflicting data, invalid boundaries and malformed correction results.
- [x] Radio adapter exception handling; failed/unavailable radio operations cannot falsely change the logical active controller.
- [x] Final Release build, complete automated suite, documentation and exact-commit CI evidence.
- Final acceptance: code commit dc2d62f34500bb74f6c67ddf6ff883f1f462330d; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49559389225; 220 passed, 0 failed, 0 skipped; build 0 warnings, 0 errors.


## M1-06 — Controller correction phraseology (Core complete; voice playback pending)
- [x] Generate deterministic Chinese correction prompts from readback mismatches.
- [x] Identify the exact incorrect or missing protected field without changing the original clearance.
- [x] Keep the pending instruction active until a correct readback is verified.
- [x] Cover wrong callsign, runway, altitude, heading, speed and incomplete readbacks.
- [x] Reject correction generation when the verification result belongs to another instruction or its expected values do not match the pending instruction.
- [ ] Connect correction text to actual TTS playback in the later voice stage.
- Acceptance: commit ecb4689814d2cf1975a1ae367dbff05a9183e0d1; CI run 49548858477 succeeded; Release build succeeded and 110 tests passed, 0 failed, 0 skipped.

## M1-07 — Unified session event journal (Core in-memory implementation complete)
- [x] Assign each session a stable SessionId and each event a unique EventId.
- [x] Append monotonically increasing per-session sequence numbers and non-decreasing UTC timestamps.
- [x] Correlate pilot messages with generated controller responses.
- [x] Record readback instruction assignment, mode changes, awaiting-trigger state, dispatch, verification and correction.
- [x] Record accepted/rejected flight-phase transitions.
- [x] Record handoff start, rejection, completion and cancellation, correlated by handoff ID.
- [x] Expose a read-only event-journal view while preserving the existing typed histories.
- [x] Add tests for ordering, timestamps, correlation, lifecycle events, read-only access and session isolation.
- [ ] Durable persistence, search and export of event history remain later product work.
- Acceptance: commit f9321da58a5c9f69e379a8e035b0f90d1d323a4; CI run 49550147583 succeeded; Release build succeeded and 121 tests passed, 0 failed, 0 skipped.

## M1-08 — Deterministic phraseology and parser coverage (accepted)
- [x] Cover all seven controller positions: DEL, GND, APRON, TWR, DEP, APP and ACC, including Chinese names, English names and position abbreviations.
- [x] Cover all nine agreed Core intents in Chinese and English: check-in, pushback, taxi, ready for departure, takeoff request, altitude report, speed report, landing request and go-around.
- [x] Parse Chinese spoken numbers, digit-by-digit runway numbers, grouped thousands, metric-to-feet conversion and flight levels.
- [x] Add structured route extraction and stop route capture before subsequent report fields.
- [x] Prefer a callsign explicitly spoken in the current message; use the aircraft snapshot only as a fallback.
- [x] Reject conflicting or out-of-range callsign/runway/altitude/heading/speed/route values instead of silently selecting one.
- [x] Prevent untrusted parsed values from being replaced by aircraft-snapshot fallbacks in the response engine.
- [x] Add regression tests for positive, negative, ambiguous, duplicate-identical and boundary cases, plus station-specific Chinese response names and safe phraseology for every Core intent.
- Acceptance: code commit 85f25306e526c527fabf3085a71940bbb32af894; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49556169280; Release build succeeded; 193 tests passed, 0 failed, 0 skipped.

## M1-09 — End-to-end Core workflow and final safety acceptance (completed)
- [x] Integrated pilot request → controller response → readback dispatch → incorrect readback → Chinese correction → correct verification → phase transition → radio-backed logical handoff.
- [x] Verify event ordering, IDs, timestamps and correlation across the full workflow.
- [x] Verify stale phase changes cancel pending handoffs and late radio confirmations are rejected.
- [x] Validate pending-instruction identity, runway/altitude/heading/speed ranges, initial active-controller assignment and malformed correction results.
- [x] Catch radio-adapter read/tune/activate exceptions without falsely completing a logical handoff.
- [x] Final code review: no TODO/FIXME/NotImplementedException matches in Core source.
- Acceptance: Core commit dc2d62f34500bb74f6c67ddf6ff883f1f462330d; exact CI run 49559389225; Release build 0 warnings/0 errors; 220 tests passed, 0 failed, 0 skipped.

## Remaining product work outside Phase 1
The following are intentionally not claimed complete: TTS/STT and spoken playback; physical UI click/keyboard/PTT bindings; real COM radio I/O and MSFS SimConnect runtime integration; durable event-journal persistence/search/export; nationwide airport/city/sector/frequency population; radar, traffic, airport maps and taxi guidance; copilot/cabin/weather/flight-analysis modules; accounts, installer and final desktop UI.

Phase 1 acceptance applies only to the simulator-independent deterministic ATC Core and logical controller workflow. See [PHASE_1_ACCEPTANCE_REPORT.md](PHASE_1_ACCEPTANCE_REPORT.md) for the scope boundary and exact evidence.


## Development gates
1. Implement one bounded task at a time.
2. Add/update tests with each behavior change.
3. Run CI and inspect the exact commit's result.
4. Update docs and checkboxes only after acceptance.
5. Commit directly to main; never create a branch.
6. Do not claim MSFS integration without a Windows MSFS 2024 test.


## 2026-12-16 — User V2 Stage 1 nationwide airport mapping

Status: 🔄 In progress. This is a requirements/data-research task, not formal code development.

- User confirmed that the airport's primary service city/ATC node and its physical administrative location must be stored separately.
- The existing city mapping field represents the primary service city. It must not be replaced with the airport's physical county/district.
- Each of the two values requires independent, traceable evidence. Do not infer either value from the airport name alone.
- Example: Xining Caojiabao Airport has Xining as its primary service city and is physically located in Huzhu Tuzu Autonomous County, Haidong City.
- Current catalogue status is 59/270 primary service-city mappings verified and 211/270 unverified.
- A first research worklog has been added at docs/AIRPORT_CITY_MAPPING_STAGE1.md. It contains 40 complete administrative-location source candidates, 2 partial source candidates and 1 pending location-source item; these have not been integrated into the airport JSON and do not count as completed mappings.
- The current airport catalogue schema has no administrativeLocation field. The field hierarchy, source fields, migration and compatibility rules are deferred to the user's V2 Stage 2 technical-architecture work. No source code or schema was changed in this Stage 1 update.
- User V2 Stage 1 is not complete until all 270 primary service cities and all 270 physical administrative locations have traceable evidence and the 270 records have been cross-checked.
- Once that gate is met, begin user V2 Stage 2 (technical architecture research) as requested. This is distinct from the repository's historical product Phase 2 and does not authorize formal coding.
- User V2 Stage 3 formal development remains locked until the exact user authorization phrase: "需求确认完成，开始开发".
- Next task: continue researching and validating the remaining airport city/location evidence; preserve the existing 20 verified mappings.


### Source-research batch update — 2026-12-16
- Updated the airport mapping worklog with 26 complete physical-location source records, 2 partial records and 1 pending source item.
- Added government/airport/operator evidence for Guangzhou Baiyun, Wuhan Tianhe, Hangzhou Xiaoshan and Jinan Yaoqiang; replaced inaccessible or weaker links for Chongqing Jiangbei, Nanjing Lukou and Qingdao Jiaodong.
- Primary service-city catalogue verification remains 20/270. No catalogue JSON or schema changes have been made.


### CAAC location-evidence batch — 2026-12-16
- Used the CAAC Airport Department's AC-158-CA-2024-06 guide as an official physical-location source for additional catalogue airports: Hohhot Baita, Nanning Wuxu, Changsha Huanghua, Shanghai Pudong, Shanghai Hongqiao and Chengdu Tianfu.
- The worklog now tracks 32 complete physical-location source records, 2 partial records and 1 pending source item.
- Primary service-city verification in the production airport catalogue remains 20/270; no JSON/schema or source-code change has been made.


### Regional location-evidence batch — 2026-12-16
- Added location evidence for Changchun Longjia, Taiyuan Wusu, Shijiazhuang Zhengding, Yinchuan Hedong, Chengdu Shuangliu, Kunming Changshui, Yanji Chaoyangchuan and Hulunbuir Hailar airports.
- The worklog now tracks 40 complete physical-location source records, 2 partial records and 1 pending source item.
- Primary service-city verification in the production airport catalogue is now 59/270; 211/270 remain unverified. No JSON/schema or source-code change has been made.


### Northeast / regional location-evidence batch — 2026-12-16
- Added full location evidence for Harbin Taiping, Changzhou Benniu, Zhangjiajie Hehua, Handan, Daqing Saertu and Tonghua Sanyuanpu airports.
- Added partial location evidence for Dalian Zhoushuizi (airport-company address only) and Yushu Batang (city-level only; county/township still needs confirmation).
- The mapping worklog now tracks 46 complete physical-location source records, 4 partial records and 1 pending source item.
- Primary service-city verification in the production airport catalogue is now 59/270; 211/270 remain unverified. No JSON/schema or source-code change has been made.


### Southwest / central location-evidence batch — 2026-12-16
- Added full physical-location evidence for Lijiang Sanyi, Guilin Liangjiang and Yichang Three Gorges airports using China Southern's airport information pages.
- Added partial evidence for Guiyang Longdongbao; the city-level relation is clear, but its exact administrative boundary still needs confirmation.
- The worklog now tracks 49 complete physical-location source records, 5 partial records and 1 pending source item.
- Primary service-city verification in the production airport catalogue is now 59/270; 211/270 remain unverified. No JSON/schema or source-code change has been made.


### Service-city catalogue batch — 2026-12-16
- Added 31 source-backed primary service-city mappings to data/airport-catalog.json, preserving the previous 20 verified mappings.
- Current service-city mapping: 59/270 verified, 211/270 remain unverified.
- Structural checks on the exact JSON content passed: 270 records, 270 unique sequential IDs, all 51 verified records have cityName and HTTPS source URLs, all 219 unverified records retain null cityName/source fields.
- Data commit: 048d1cb9d1b7e7e11c8e22ea521caca0c50a8b54.
- No GitHub Actions push run was returned for that exact commit; do not claim CI passed.
- Administrative-location research remains separate: 46 complete source records, 5 partial and 1 pending; no administrative-location field has yet been added to the production schema.
- Stage 1 remains open. No code or schema changes; user V2 Stage 2 has not started.


### Third service-city batch — 2026-12-16
- Added primary service-city mappings for Luoyang, Ningbo and Kashgar; preserved the previous 51 verified records.
- Current service-city mapping: 59/270 verified, 211/270 remain unverified.
- Data commit: e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab.
- Exact GitHub Actions run #95 was in progress when checked; final conclusion still needs verification.
- Administrative-location research totals: 55 complete source records, 7 partial and 1 pending. No schema/code changes.


### CI result for service-city data commit — 2026-12-16
- Exact data commit: e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab.
- GitHub Actions run #95: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650299117 — final conclusion: failure.
- Demo/Core Release build succeeded with 0 warnings and 0 errors.
- Core unit tests: 219 passed, 1 failed, 0 skipped.
- Failing test: AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence. It hard-codes an expected count of 20 verified mappings, while the catalogue now contains 54.
- Independent structural checks passed for the catalogue shape: 270 records, 270 unique sequential IDs, 54 verified city mappings each with a source URL, 216 unverified records still null.
- Do not report CI as passed or mark the mapping task complete. The fixed test expectation needs reconciliation in a future formal-code stage. User V2 Stage 1 forbids formal code work, so no test/code edits are made now.
- Current Stage 1 progress: 59/270 primary service cities verified; administrative-location research 55 complete, 7 partial, 1 pending. The production schema still has no administrativeLocation field.


### Fourth airport mapping batch — 2026-12-16
- Added primary service-city mappings for Linzhi, Urumqi, Huai'an, Heze and Ordos; current catalogue count is 59/270 verified, 211/270 unverified.
- Added/strengthened physical-location evidence for Linzhi Milin, Wanzhou Wuqiao, Liancheng Guanzhaishan, Huai'an Lianshui, Heze Mudan, Ordos Ejin Horo and Kashgar Laining. Urumqi Tianshan is currently verified only to city level.
- Administrative-location worklog totals: 55 complete, 7 partial and 1 pending.
- Latest catalogue data commit: 60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7. Run #95 failure remains documented; no test/code changes made.


### Latest mapping totals and CI — 2026-12-16
- Current primary service-city mappings: 59/270 verified, 211/270 remain unverified.
- Physical administrative-location research: 55 complete source records, 7 partial and 1 pending.
- Latest catalogue commits: 60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7 (five new service-city mappings) and 83ac1353501b1461f1a0836c4a525ef4923740d2 (Kashgar source strengthened to Xinjiang Civil Affairs standard-place-name notice).
- GitHub Actions run #104: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650834238 — failure.
- GitHub Actions run #105: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650955870 — failure.
- Both builds succeeded; tests were 219 passed, 1 failed, 0 skipped. The single failure is AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence, whose hard-coded expected count is 20 while the catalogue now contains 59.
- Do not mark the mapping task complete or claim CI passed. User V2 Stage 1 prohibits formal code/test edits; keep the test-baseline mismatch for the later formally authorized development stage.


### Additional CI run #121 — 2026-12-16
- Run #121: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49651457080 — failure.
- Release build succeeded with 0 warnings/errors; Core tests 219 passed, 1 failed, 0 skipped.
- Exact failure: AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence; AirportCatalogTests.cs line 35 expects 20 but the current airport catalogue contains 59 verified service-city mappings.
- Do not mark this work complete or claim CI passed. No code/test changes are permitted during user V2 Stage 1.


## 2026-12-16 — QA-001 airport mapping test baseline fix

Status: ☑️ Complete (test-maintenance task only; does not complete airport mapping MOD-02).

- User explicitly authorized development with the exact phrase "需求确认完成，开始开发". The authorization was applied narrowly to the requested CI/test repair.
- Updated `tests/ChineseAiAtc.Core.Tests/AirportCatalogTests.cs`: removed the obsolete exact assertion `Assert.AreEqual(20, verified.Count)`. The original 20 mappings remain regression fixtures and must still be present with their expected city names.
- Strengthened the test so every verified city mapping must have a non-empty city name and an HTTPS evidence URL. Unverified records must continue to have null city name and source URL.
- No airport catalogue records were deleted or changed. Current catalogue remains 270 airport identities and 59 verified primary service-city mappings.
- Build and test result for code commit `2b9cc20116aad2ed2dfd16a740fffb4fbf74a017`: Release build succeeded, 0 warnings, 0 errors; 220 passed, 0 failed, 0 skipped.
- Exact CI run #122: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49651817451 — success.
- The patch changes test expectations only; it does not claim MSFS 2024 runtime or aircraft compatibility validation.
- Nationwide airport mapping remains incomplete: 59/270 primary service-city mappings are verified; the physical administrative-location research worklog remains separate and incomplete.
- Scope boundary: this authorization fixes the requested test failure. It does not mark Stage 1 airport mapping complete or authorize unrelated product modules by implication.


## 2026-12-16 — Sixth nationwide airport mapping batch

- Added 10 evidence-backed primary service-city mappings to `data/airport-catalog.json`: Dalian, Yinchuan, Lanzhou, Ganzhou, Dongying, Anqing, Mudanjiang, Shenyang, Yuncheng and Zhongwei.
- Catalogue version: 0.5.0. Airport identities remain 270/270; primary service-city mappings are now 69/270 verified and 201/270 unverified.
- Structural validation: all 69 verified mappings have a non-empty city name and HTTPS evidence URL; all 201 unverified mappings retain null city/source fields; IDs remain unique and sequential.
- Administrative-location worklog: 60 complete source records, 10 partial, 1 pending. These are research records only; the production schema still has no administrativeLocation field.
- Data commit: `f8fc47fe51fbf2820261ccf291440d81d1c2a6be`.
- GitHub Actions run #126: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49654169415 — success. Release build: 0 warnings, 0 errors. Core tests: 220 passed, 0 failed, 0 skipped.
- No real frequencies, MSFS scene identifiers, per-airport scheduled-service statuses or simulator telemetry were added or inferred.
- MOD-02 nationwide airport mapping remains 🔄 in progress. User V2 Stage 1 remains open; do not mark the module complete or start V2 Stage 2 until all 270 primary service-city and 270 physical administrative-location records are independently sourced and checked.


## 2026-12-16 — Seventh nationwide airport mapping batch

- Added 9 evidence-backed primary service-city mappings: Chizhou, Jiamusi, Datong, Zhangjiakou, Korla, Lianyungang, Golmud, Guyuan and Hanzhong.
- Catalogue version: 0.6.0. Airport identities remain 270/270; primary service-city mappings are now 78/270 verified and 192/270 unverified.
- Structural checks passed: all 78 verified mappings have non-empty city names and HTTPS source URLs; unverified records retain null city/source fields; identity IDs remain unique and sequential.
- Administrative-location worklog: 66 complete source records, 13 partial, 1 pending. Partial records are not treated as complete.
- Data commit: `858706a06fb769deeb4212db23b51c4d9a2c9de7`.
- GitHub Actions run #128: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49654968389 — success; Release build 0 warnings, 0 errors; Core tests 220 passed, 0 failed, 0 skipped.
- Multi-node cases remain explicitly unresolved: Baishan Changbaishan Airport and Jinzhou Jinzhouwan Airport are not marked verified in this batch.
- MOD-02 nationwide airport mapping remains 🔄 in progress. User V2 Stage 1 remains open.


## 2026-12-16 — Eighth nationwide airport mapping batch

- Added 10 evidence-backed primary service-city mappings: Xiangyang, Mianyang, Zhuhai, Beihai, Hengyang, Nanyang, Jingdezhen, Quanzhou, Quzhou and Changde.
- Catalogue version remains 0.7.0. Airport identities remain 270/270; primary service-city mappings are now 88/270 verified and 182/270 unverified.
- Structural checks passed: all 88 verified mappings have non-empty city names and HTTPS evidence URLs; unverified records retain null city/source fields; identity IDs remain unique and sequential.
- Administrative-location worklog: 72 complete source records, 17 partial, 1 pending. Partial records are not treated as complete.
- Data commit: `672725b7f5cee5e607e11d94d1e6cdfa3323760a`.
- GitHub Actions run #131: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49655727977 — success; Release build 0 warnings, 0 errors; Core tests 220 passed, 0 failed, 0 skipped.
- MOD-02 nationwide airport mapping remains 🔄 in progress. User V2 Stage 1 remains open.


## AIRMAP-001 — MSFS 2024 facility discovery update (2026-12-16)

- Official API research confirmed `SimConnect_RequestAllFacilities` for world-wide facility enumeration. It requires SimConnect SDK 1.4.1 or newer (MSFS 2024 Sim Update 3+); the `*_EX1` facilities-list APIs are reality-bubble cache APIs and are not the world-wide scan.
- The bridge source in `sdk/bridge.cpp` now calls `SimConnect_RequestAllFacilities`, validates split response packets, and has a one-shot `--airport-facility <ICAO>` mode for detailed facility geometry.
- Per-airport detail requests expose airport name/region/city-state/country diagnostic strings, runways, taxi points/paths, parking, jetways and approach/start groups. The definition deliberately excludes `FREQUENCY`.
- `sdk/build.ps1` checks for the 1.4.1+ API before attempting the Windows x64 build.
- Added `data/city-node-candidates.json`: 88 legacy airport-city association rows collapse to 85 unique city/service-area candidate labels. The 85 labels are planning seeds only; no control area, frequency or operational assignment is defined.
- Added regression test coverage for the candidate catalogue and all 88 seed links.
- Portable CI can test packet validation and JSON seed integrity, but cannot compile the native bridge against the licensed SDK or validate a running MSFS instance.
- Current mapping state: 270 candidate airports; verified MSFS facility identifiers 0/270; geometry compatibility in live MSFS 0/270; visual scenery verified 0/270.
- AIRMAP-001 remains 🔄 pending Windows SDK build and live MSFS validation. AIRMAP-002 through AIRMAP-004 remain ☐.


## Latest verified AIRMAP-001 repository and CI state — 2026-12-16

- Latest main commit: `b6fb3a3c81f14386636ca4b32f5a78173b0cc27b`.
- Native bridge global inventory uses `SimConnect_RequestAllFacilities` (SDK 1.4.1+); single-airport detail mode accepts ICAO and optional region.
- City node seeds: 88 legacy airport-city links, 85 unique city/service-area candidate labels; regression test validates all links and confirms no operational frequencies/coordinates/control areas are assigned.
- .NET CI run #49662543285: Release build succeeded, 0 warnings, 0 errors; 221 passed, 0 failed, 0 skipped.
- SDK portable CI run #49662543383: protocol and inventory packet validation passed offline.
- Native `bridge.cpp` has not yet been compiled against the installed official Windows SDK; no live MSFS 2024 runtime or scenery compatibility test has been performed.
- Current airport mapping remains 0/270 verified facility identifiers, 0/270 live geometry validations and 0/270 visual-scene verifications.
- AIRMAP-001 remains 🔄; AIRMAP-002 through AIRMAP-004 remain ☐. No phase gate is accepted by this update.


## Handoff/status documentation verification — 2026-12-16

- Documentation snapshot before this handoff refresh: `58615ce49b556523e1ef811c33eb60a1d53d9368`.
- GitHub Actions run #49662864309 passed: Release build 0 warnings/errors; 221 passed, 0 failed, 0 skipped.
- Latest verified implementation commit remains `b6fb3a3c81f14386636ca4b32f5a78173b0cc27b`; SDK portable run #49662543383 passed offline protocol/inventory tests.
- Native Windows SDK compilation and live MSFS 2024 testing remain pending.

## AIRMAP-002 — mapping decision ledger implementation (2026-12-16)

Status: implementation committed; live MSFS mapping remains blocked pending a complete facility inventory export from a Windows MSFS 2024 session.

- Added schema 2 mapping-ledger fields for candidate facilities, independent facility-verification status, reviewer audit records, scene-review audit records, append-only review histories and per-status coverage counters.
- Added a conservative planner contract: a complete readable unique facility scan is required for positive suggestions and no-exact-name decisions. Duplicate facility keys are never deduplicated. no-exact-name-candidate does not claim that an airport is absent from MSFS.
- Added MsfsAirportMappingDecisionService.ApplyImport to persist one decision for each catalogue airport and recalculate the ledger.
- Added attributed facility approval/rejection, stale-evidence rejection, unique selected-facility enforcement and separate scenery review requiring its own evidence reference, SHA-256 and package identity for verified visual scenery.
- Identical evidence re-import preserves human review; changed evidence archives previous facility/scene reviews and resets current verification.
- Added schema 1 to 2 migration for unreviewed ledgers. Legacy reviewed rows without attributable audit data are rejected rather than silently grandfathered.
- The checked-in mapping ledger remains 0/270 verified; no MSFS facility data or visual-scene results were fabricated. AIRMAP-002 code/tests do not constitute AIRMAP-001 native Windows SDK or live-simulator acceptance.
- Main implementation commit `099e6179e2a6dbbc512e90054208c69afb8cc776`: Release build succeeded; 249 tests passed, 0 failed, 1 nullable warning (subsequently corrected).
- Follow-up main commit `06840cfbdd31393091615fc22acdaea42c47825b`: [Actions run 49680869948](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49680869948) passed; Release build 0 warnings, 0 errors; 250 passed, 0 failed, 0 skipped.
- MSFS inventory region is optional when the simulator does not supply one; uniqueness remains enforced on the combined ICAO/region key. No facility match or scenery result has been added to the checked-in 270-row ledger.

## AIRMAP-002 — Windows batch scanner and ledger import tooling (2026-12-16)

Status: source implementation added; native Windows/MSFS execution is pending.

- Added a portable ICAO|Region manifest parser with duplicate-key rejection and support for empty region values.
- Added native --airport-facility-batch mode. It reuses one SimConnect session, assigns distinct request IDs, validates each airport independently and continues after per-airport failures.
- Added sdk/scan-airports.ps1 for inventory capture, bounded facility batches, per-batch retries, resumable work fragments and final JSONL assembly.
- Added tools/ChineseAiAtc.AirportMapping to apply scans through the existing importer/decision service and write a separate generated ledger without modifying the canonical baseline.
- Added unique-ICAO empty-region reconciliation; it never resolves ambiguous repeated identifiers by guessing.
- Added offline parser regression tests and importer regression tests. .NET CI run #49685118680 passed: 251/251 tests, 0 warnings/errors. SDK portable CI run #49685118343 passed: C++ portable tests and PowerShell scanner syntax check.
- Added a CI end-to-end CLI smoke test using a synthetic one-airport fixture; it produced a schema-v2 generated ledger with one review-required suggestion and did not write the missing baseline input. Latest .NET run #49685619161 passed: 251 tests, 0 warnings/errors.
- No Windows SDK build or live MSFS facility scan has been performed. The source workflow is CI-verified only; AIRMAP-001/AIRMAP-002 and Stage 1 remain open; canonical mapping remains 0/270 verified.

## 2026-12-16 — AIRMAP-002 strict automatic matching and AIRMAP-004 coverage report

Status: source implementation added; CI and live simulator acceptance pending.

- Added automatic verification rule exact-name-china-country-icao-region-unique-v2: complete global scan, unique exact normalized airport name, China in the separate COUNTRY field, valid two-letter ICAO REGION matching the first two letters of a standard four-letter ICAO ident and consistent across inventory/root/result, valid facility identity/coordinates, and matching catalogue SimulatorAirportIdent when present.
- Exact name alone is no longer enough. Unknown country or missing/invalid ICAO region stays a single-candidate review item; known foreign country, explicit catalogue-ICAO conflict and multiple facilities are marked ambiguous. Incomplete/unreadable scans remain pending. SimConnect REGION is an ICAO region identifier, not a country code; the earlier v1 Region=CN condition was incorrect and has been superseded.
- Added automatic-verification audit fields, required check list, raw scan SHA-256 and per-airport evidence digest bound to catalogue identity and rule version. The validator independently rechecks the selected facility name, country, region, catalogue ICAO and scan completeness metadata.
- Identical evidence preserves automatic/human decisions; a changed scan or catalogue identity produces a new per-airport evidence digest and resets current verification while archiving review history.
- Added Markdown/JSON coverage report builder and airport-mapping report CLI. Report includes total/auto/human verified counts, unresolved queue, CAAC-region/province breakdowns, verified-facility geometry coverage and separate visual-scene status.
- sdk/scan-airports.ps1 now generates msfs-airport-coverage-report.md and .json beside the generated mapping ledger.
- Added regression tests for automatic acceptance, unknown/foreign country, missing/conflicting region, explicit ICAO mismatch, automatic override, audit tampering, report totals and output formats. .NET CI run #49696628471 passed: 265/265 tests, 0 warnings/errors; both CLI smoke paths (coverage report and strict auto-verification) passed. SDK portable CI run #49696628468 passed, including PowerShell scanner syntax parsing.
- No Windows SDK native build or live MSFS 2024 scan has been performed. The canonical baseline remains 0/270 verified; no real airport match or scenery status is fabricated.

- Follow-up CI run [#49696911466](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49696911466) passed after adding canonical baseline-report generation. It confirmed the checked-in 270-row ledger is 0 verified / 270 pending and uploaded Markdown+JSON as artifact nationwide-airport-coverage-baseline (artifact ID 16953925514). Release builds: 0 warnings, 0 errors; 265/265 Core tests passed.



## 2026-12-16 — correction to SimConnect airport REGION semantics
- Official MSFS 2024 documentation defines `SIMCONNECT_DATA_FACILITY_AIRPORT.region` as the ICAO region; airport facility data exposes `REGION` and `COUNTRY` as separate fields.
- Replaced the incorrect v1 rule that required `Region=CN` with v2: China is verified from `COUNTRY`; `REGION` must be a valid two-letter ICAO region matching the standard four-letter ICAO ident prefix and remain consistent across inventory, root and result records.
- Updated regression fixture and tests to use `ZB` as an ICAO region example rather than `CN` as a region value.
- This is a correctness fix to the matching rule, not an increase in real-world airport coverage. The live MSFS baseline remains 0/270 until actual scanning.


## 2026-12-16 — AIRMAP-003 local scenery-package inventory implementation
- Added a read-only PowerShell package inventory scanner for MSFS 2024 package roots discovered from UserCfg.opt / InstalledPackagesPath.
- Scans Community, Community2024, Official, Official2020, Official2024 and StreamedPackages; reads manifest.json/layout.json; extracts airport ICAO candidates from official package-name convention and AirportServices/ICAO paths.
- Classifies explicit Package Order Hints only; missing hints remain unknown. Folder presence never sets VFS mount state or visual-scene verification.
- Integrated the package inventory into sdk/scan-airports.ps1 and added a fixture-based PowerShell test plus CI parser/test step. CI for this change is pending.


### Exact-commit CI verification — 2026-12-16
- Commit: 175da48e8e727c62f4ba7452a136eb4790fb82f4.
- .NET run [#49700837125](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49700837125): both Release builds succeeded with 0 warnings/errors; airport import, strict auto-verification and baseline coverage-report CLI smoke tests passed; 267/267 Core tests passed.
- SDK portable run [#49700837211](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49700837211): wire, airport inventory and radio C++ tests passed; all three PowerShell scripts parsed; fixture-based scenery package inventory test passed.
- This validates source and portable tests only. Native Windows official SDK compilation, VFS mount inspection and live MSFS 2024 scanning remain outstanding. Canonical facility identity baseline remains 0/270.


## 2026-12-16 — manual review CLI and exact-commit CI
- Added airport-mapping review-facility and review-scene commands. Facility review records approve/reject, reviewer, UTC time, current evidence digest and candidate snapshots; ambiguous approvals require an explicit ICAO|REGION key.
- Scene review requires a separately verified facility identity; verified default/third-party scenery statuses require a package ID. Evidence files are SHA-256 hashed and stored with the review.
- .NET run [#49701426901](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49701426901) passed both Release builds with 0 warnings/errors, import/review/auto-match/report CLI smoke tests, and 267/267 Core tests.
- Manual review tooling does not create actual simulator evidence. Live 270-airport facility scanning and visual-scene verification remain pending.


- Added optional automatic native bridge build to sdk/scan-airports.ps1. It uses the local MSFS2024_SDK environment variable or -SdkRoot and still requires MSVC x64 Native Tools; this improves launch workflow but does not constitute a native compile in this environment.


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


## 2026-12-16 · AIRMAP-003-O1 离线验证

🔄 MOD-02 / R17.03 / V02 机坪独立记录与审核一致性已通过离线 CI，实机能力待验。范围仅离线导入、校验、报告及回归测试。原生采集和实际地景验证仍待 Windows/MSFS 2024，270 条均未实测，正式模块验收仍为 0/44。


### 2026-12-16 · MOD-02 离线核验

- ☑️ AIRMAP-003-O1　[d696ea2](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d696ea2e0704a11a602f862d9e11464304d455d7) 的 [CI 49718275788](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49718275788) 通过，两次 Release 构建 0 警告、0 错误，282 项测试通过，0 失败、0 跳过。覆盖 3000 条乱序样例、旧版账本、机坪独立计数、无效证据、审核否决与历史保留。只验收离线工具。
- ☑️ AIRMAP-004-O1　[9a7a827](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9a7a82777625cd9932107db515053e3bc718f4ad) 的 [CI 49718577959](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49718577959) 通过，两次 Release 构建 0 警告、0 错误，286 项通过、0 失败、0 跳过。中文待办与 JSON 逐机场分组已通过真实目录基线和合成场景回归。该次 CI 已生成 nationwide-airport-coverage-baseline 报告（制品 16963550064）。此项只涉及离线报告。R02.08、R17.03 与 V02 保持 🔄。正式产品仍为 0/44，完整模块状态 6 项进行中，1 项问题待处理，37 项未开始。全国实机核验 0/270，V2 阶段一未通过，下一项实机工作 AIRMAP-001。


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
| ARCH-201 | 🔄 | [机场键与兼容方案](ARCHITECTURE.md#arch201-review)已复核。建议保留旧编号、分开目录键和计划键。随阶段二送审 |
| ARCH-202 | 🔄 | [机场与区调](ARCH_202_NETWORK.md#stage2-review)已复核。三种通信分组、同节点双机场和有向覆盖已核查。随阶段二送审 |
| ARCH-203 | 🔄 | [交接时序](ARCH_203_HANDOFF.md#stage2-review)已复核。六种组合模型通过，实际设备能力未验。随阶段二送审 |
| ARCH-204 | 🔄 | [备用交接](ARCH_204_FALLBACK.md#stage2-review)已复核。已有只读工程成果，未启用运行时备用。随阶段二送审 |
| AIRMAP-001 至 003 | ⚠️ | 三项实机部分后置。五项离线工具子任务保留验收。正式目录 270 条，实机 0 条，待采集 270 条，证实不可用 0 条 |
| AIRMAP-004 | ☐ | 待实扫证据齐备后生成全国验收报告 |
| LIVE-01 至 05 | ⚠️ | [发布前实机清单](PHASE_GATES.md#deferred-live-checks) 持续跟踪全部实机集成与安装验收 |

44 个模块、140 个原追踪项与五项验收标准保留。模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37。架构研究和实机验收分组不重复计入模块数。正式频率主表四类集合均为空，未新增、虚构或自动分配机场标识。设计登记不代表正式实现。

### ARCH-202 复核结论与未决项

保持桌面 Host、独立 Bridge 与确定性 Core。88 条候选关系沿用，另提 182 条项目分组。离线图全部节点间可达，229 个节点只有一条连接。10 组双机场共享关系、备用交接条件和新版机场键仍待评审。现有会话按角色拒绝连续 Center 交接，具体席位编号方案见 ARCH-203。正式主表为空，实机仍为 0/270，270 条待采集，证实不可用 0 条。MOD-02 至 MOD-05、MOD-19 未新增验收，44 个模块统计保持不变。

### ARCH-203 复核结论与未决项

[ARCH-202 基线 f67dd02](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f67dd02aa5b65b0db29c355cffe07a6c030d5b3d) 的 [.NET 测试 287/287 通过](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49723315969)。ARCH-203 另做 48 组事件检查与 26,184 次两段交接推演，均符合设计预期，未接入产品。复诵与转频独立设置，飞行员接管后停止后续写入。现有异步确认入口未接收原请求编号，需防止同目标重试误认旧回读。备用读写、用户手调检测、超时和在途写入边界仍待验证。

MOD-05、MOD-18、MOD-19 和 V19 不增加验收，模块总数和实机进度不变。方案 A、方案 B 与发布前检查继续有效。本次文档提交和修改文件见 [main 交接历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。新窗口读取最新交接后继续 ARCH-204，不得从测试图自动生成实机交接许可。

## 2026-12-16 · ARCH-204 备用交接评审

🔄 [ARCH-204](ARCH_204_FALLBACK.md) 初稿和离线拓扑复核已提交。229 个单连接节点对应 236 个机场，按 472 个方向审查。无任何正式备用规则；主连接明确故障且存在唯一有效的受审直连，才可以另起新请求。无候选或电台状态不明时转人工并停止自动写入。仅验证设计图，不是功能测试。正式验收保持 0/44，机场实机核验 0/270；下一步为架构评审。

## 2026-12-16 · 航线全程指定区调

🔄 [ROUTE-COV-01 技术设计](ROUTE_COVERAGE_DESIGN.md) 细化现有 R02.07、R17.04。每条航线版本放行前逐段指定唯一责任席和原创频率；有缺项先补齐再重检，不猜测、不删分母。72,630 个异场有向机场对是草案拓扑规模，不是已分配航线。此提交仅文档，未写代码、未启用频率，阶段一实机仍 0/270。下一步在用户发送完整口令后实现航线版本、全程覆盖校验与回归。

## 2026-12-16 · ROUTE-COV-01 离线预检实现

🔄 已实现航线稳定键和逐段检查：同端点不同走向区分，按航线／覆盖版本／频率版本精确查找。单独报告缺段、冲突、错误方向或非原创来源；失败不返回任何区调分配。新增 Demo `route-key`、`route-check` 命令及合成回归。正式航线、全国原创频率及许可绑定仍未导入，未接入运行时放行或转频。阶段一实机 0/270、正式模块 0/44，均未新增勾选。下一步：审核版数据装载、明确实际航段来源和接入放行前预检；再做真实 MSFS 验收。修改文件及 CI 见 [main 提交记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。
  
## 2026-12-16 · ROUTE-COV-01 审核数据与模拟放行

🔄 已实现审核航线包的离线装载、首次模拟放行检查和改航保护。审核方提供独立可信的 SHA-256；数据文件自身不能宣布通过。数据不符、区调缺配或离场／进近交接不全时，不产生已激活航线。在飞航班的改航先校验当前有效标记、已核实航段和全程新计划；未通过不替换旧计划，不占用 ATC 的指令或复诵状态。过期标记不能覆盖较新的计划。

当前交付只面向离线 Core 和 Demo 测试命令，无正式审核航线包入库、无 Windows Host／SimConnect 接线、无真实 COM 读写。阶段一实机仍 0/270，正式模块不新增勾选。下一步先选一批模拟航线、审核原创区调归属和频率数据，再接入桌面放行、改航提示与实机回归。修改文件及 GitHub CI 见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

## 2026-12-16 · 首批离线模拟航线

🔄 [SIM-COV-01 首批航线](../data/simulation-pilot/README.md) 已编写并复核：北京大兴到济南遥墙两条不同走法，加独立返程一条；9 个区调航段、8 项原创模拟频率、10 条有向交接。候选机场只有 2 座参与，不是全国覆盖。数据包哈希由独立清单固定，CI 通过 Demo 检查精确区调顺序并拒绝倒放去程冒用返程。未修改正式频率主表、未载入 COM、未做 Windows／MSFS 2024 实机，阶段一仍 0/270，正式模块勾选不变。下一步把首批路线接入计划导入与桌面流程的只读预览，再按实机条件验证。修改文件及运行链接见 main 提交历史。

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


## 2026-12-16 · ARCH-204 备用交接评审细化

本轮依据 main 上的 ARCH-202 机场分组表和有向连接表重新核对：270 个唯一机场键、260 个节点、570 条有向边、229 个单连接节点、236 条关联机场记录、472 个方向审查单元。正式频率主表四类集合仍为空，未发现正式备用规则。

🔄 ARCH-204 已细化故障触发证据、备用规则字段、唯一候选判定、四轴状态、人工路径提示、审计字段和未来离线验收矩阵。核心约束：只有当前版本的明确主目标失效证据才能进入备用核验；超时、沉默、STT/TTS、COM、Bridge 或 SimConnect 故障不得触发自动备用；备用必须是同一精确航段内唯一经过审核的源席直连，不能由图可达性自动生成。

本轮为阶段二架构设计更新，不是运行时实现或功能验收。未创建备用规则、未分配频率、未修改 Core/Bridge，不增加 44 个正式模块或 140 个追踪项的完成数。正式模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37；全国机场实机核验仍 0/270；R02.07-B01 仍为 0/8 已审核路线、0/8 实机通过。

下一项离线工作：评估权威主目标失效事件来源、Bridge 能力/在途操作契约及目标席回应关联接口；B01 机场设施与飞行计划证据仍等待 Windows/MSFS 2024 实机环境。


## 2026-12-16 · MSFS 2024 COM Bridge 能力审查

本轮检查 sdk/bridge.cpp、sdk/radio_protocol.hpp、RadioModels.cs、IRadioController.cs、RadioHandoffCoordinator.cs，并对照 Microsoft MSFS 2024 官方 Key Events 与 SimVars 文档。

发现并记录的差距：
- Bridge 仅读取 COM1/COM2 活动频率；COM1/2/3 发射选择可观察，但不读取备用频率。
- 当前 TUNE 使用 COM_RADIO_SET_HZ / COM2_RADIO_SET_HZ，直接设置活动频率，不是备用调谐。
- 未实现备用写入、备用读回、活动/备用交换、COM3 频率读写和 COM 状态/可用性/间隔探测。
- 当前协议只接受 25 kHz 网格且要求飞机离地；不满足全阶段及 8.33 kHz 需求。
- accepted 回执仅表示事件已提交；不能作为调谐完成。COM 发射选择也不能证明目标席回应。
- 因此当前 Bridge 不满足 .NET IRadioController 主备契约，不得接入自动或手动席位转频流程。

🔄 ARCH-203 / ARCH-204 继续阶段二设计审查；本轮没有修改 Bridge/Core 代码、没有增加机模兼容声明、没有执行实机测试或增加模块完成标记。下一步完成 RadioCapabilitySnapshot、命令收束状态和 ControllerContactObservation 的契约评审，再决定实现顺序。LIVE-01/02 仍待 Windows/MSFS 2024 实测。


## 2026-12-16 · V2 异步交接上下文审查

进一步检查确认：AtcSession 已有 PendingHandoffId，并写入事件 CorrelationId；但 RadioHandoffCoordinator 没有在每个 await 前固定并传递该 ID、具体 positionId、连接代次、计划版本和观测序号。当前确认 API 仍主要按 AtcStation 角色和当前会话状态确认。RadioState / RadioOperationResult 也缺少 generation、sequence、operationId 和 Submitted/Unknown 等状态。

🔄 ARCH-203 已补充不可变 HandoffOperationContext、逐 COM RadioCapabilitySnapshot、非终态操作回执、目标席回应与逻辑席位健康事件的设计草案及未来离线验收场景。未修改现有 M1-09 API 或代码；M1-09 已验收范围不变。ARCH-203/204 仍处阶段二设计审查，不能标记为最终完成。


## 2026-12-16 · ARCH-203/204 文档审查提交验收

- 最新设计文档提交：b36dabfbd2e6cfc42f53bda29320b374a5c64dc8。
- 精确提交 CI：[49787732979](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49787732979) 成功。
- Release 构建：0 警告、0 错误；Core 自动化测试：334 通过、0 失败、0 跳过。
- Windows simulation-pilot smoke：成功。
- 验收范围：仅证明本次文档提交没有破坏现有构建和离线测试；不证明 COM 主备调谐、目标席回应、机模兼容或 ARCH-203/204 设计已最终批准。


## 2026-12-16 · 最新阶段二审查基线

最近一次已验证主分支基线：25ba1691e846d03d7aed120d3f1487fec94da6c5。精确提交 CI [49788069955](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49788069955) 成功：Release 构建 0 警告、0 错误，Core 334/334 通过，Windows simulation-pilot smoke 成功。

本轮仍只完成 ARCH-203/204 的阶段二源码、SDK 与接口设计审查。未修改运行代码，未创建备用规则，未启用 COM 主备转频。正式模块状态不变：44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个追踪任务 ☑️ 0、🔄 26、⚠️ 1、☐ 113。

<a id="v2-regression-current"></a>
## 2026-12-16 · ARCH-203/204 最新 V2 回归记录

🔄 [a2d6e00](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a2d6e004fd9db344152555b6e970e5c1f2bb7192) 修复 [f809e77 构建失败](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49792486280)。测试不再引用不存在的 CanCommit。确认 Unknown 回执可关联、已终止但不能认定已生效。新增同目标重试的旧交接号和旧操作号隔离，以及计划与频率版本不匹配的失效证据拒绝测试。

[精确提交 CI 49798591908](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49798591908) 通过。Release 构建 0 警告、0 错误，Core 367/367 通过，Windows simulation-pilot 离线冒烟测试通过。当前 main 已含 V2 模型、适配器接口和校验器。本轮仅修复与增加测试并同步文档，未改运行逻辑。[接口核对及备用规则审批建议](API_REFERENCE.md#v2-review-current) 仍待评审。

下一项沿 ARCH-203/204 验证飞行员接管后旧 ControlEpoch 的迟到回执不能改变会话、Unknown 操作不能重复交换，核对 Host 最新恢复事件对失效证据的撤销。当前单次校验无法替代会话状态核对。未启用备用规则或真实 COM 写入。实机映射 0/270，R02.07-B01 精确路线 0/8、实机 0/8。44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。最新文档提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="handoff-sequence-current"></a>
## 2026-12-16 · ARCH-203/204 事件顺序复核

🔄 [e80c689](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e80c689bcd7f5e4d22d829b67e659710de72ff79) 的 [CI 49800105016](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49800105016) 通过。Release 零警告、零错误，Core 372/372，Windows simulation-pilot 离线检查通过。新增 5 项[时序检查](TESTING.md#handoff-sequence-tests)，覆盖接管、重复回执、未决交换及席位与连接恢复。测试专用模型使用现有 V2 校验器。未改正式运行代码，未执行实际转频，未启用备用规则。

下一项仍属 ARCH-203/204。验证旧请求的交换结果未知时，新交接不能绕过同一 COM 的在途操作限制。区分命令已结束与设备实际已收束，再核对重连与接管的迟到结果。真实 Host 证据、会话接入和实机回归待验。实机映射 0/270，R02.07-B01 精确路线和实机验证均为 0/8。44 模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。最新提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

## 2026-12-16 · V2 阶段三启动与 ARCH-203-W01 离线验收

☑️ ARCH-203-W01　[同一 COM 跨请求写入隔离](API_REFERENCE.md#radio-write-v2)通过[离线验收](TESTING.md#radio-write-regression)。只验收使用模拟适配器的 .NET 8 Core 组件。[977fd92](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/977fd92f96ae43dba762e364cb8007ce415e1663) 的 [CI 49805066311](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49805066311) 通过。Ubuntu Release 两次构建均为 0 警告、0 错误，Core 386/386 通过。Windows 离线航线检查及 [14 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49805066311/job/153446900973) 通过。两平台均无失败或跳过。Windows 重跑的是上述 386 项中的 14 项。

⚠️ MOD-19 / R03.04 仍缺实际 Bridge 主备读写和交换验证。未写入模拟器，未改变正式频率或启用备用规则。44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 已审核精确路线 0/8、实机 0/8。

☑️ ARCH-203-W02 离线会话接入。仅验收受控适配器下的 Core 路径。[17310d6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17310d65f8d3ad208c10e9a3f864bb4c5269be60) 增加 RadioHandoffSessionV2、协调器按请求撤权和 6 项回归。[CI 49806963869](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49806963869) 通过。Ubuntu Release 0 警告、0 错误，Core 392/392。Windows 离线航线检查及同一测试集中的 [20 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49806963869/job/153453513120) 通过，均无失败或跳过。

[离线会话契约](API_REFERENCE.md#offline-session-v2)及[回归范围](TESTING.md#offline-session-tests)已更新。这里的通知只交给本地待取接口，未接入音频播放。未改变 M1-09。44 个模块与 140 个产品追踪项统计不变，MOD-19 仍为 ⚠️。最新文档见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

🔄 ARCH-203/204 下一项核对连续区调的同角色不同席位交接。现有 AtcSession 仍按飞行阶段预期角色限制目标，须先确保具体有向边、覆盖和目标席位身份有效，保留未授权路径拒绝测试。Host 事件、实际手调检测、目标席回应、备用规则审批与 LIVE-01/02 仍待验。

## 2026-12-16 · ARCH-203-W03 连续区调离线验收

☑️ ARCH-203-W03　[连续区调交接](ARCH_203_HANDOFF.md#center-session-w03)完成离线验收。巡航和下降时，同为 Center 的不同席位可按生效航线逐段交接。错误方向、缺失覆盖、身份不匹配、越席、撤权及旧激活标识均不能推进交接。已核对重复席位下的改航起点与进度。

[acafb99](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/acafb99215cc8759ec3c24281d47782bb4b78493) [CI 49810572058](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49810572058) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 400/400。Windows 离线航线检查通过，另重跑其中的 [28 项电台测试](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49810572058/job/153466211271)。两平台均无失败或跳过。

MOD-04 的正式配置仍为 ☐，MOD-05 仍为 🔄，MOD-19 / R03.04 仍为 ⚠️。44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 精确路线和实机均为 0/8。未改正式频率表。

☐ ARCH-203-W04 建议下一步核对目标席回应。在已确认换席后按会话、交接编号、目标席、COM、来源、代次和时序关联可信回应，拒绝迟到、重复或错席消息。当前换席通知只交给本地待取接口。Host 事件来源、实际手调与主备读写、音频、备用规则审批及 LIVE-01/02 仍待验。

## 2026-12-16 · ARCH-203-W04 目标席回应离线验收

☑️ ARCH-203-W04　[目标席回应核验](API_REFERENCE.md#controller-contact-v2)已通过[13 项新增离线回归](TESTING.md#controller-contact-tests)。主备频率读回、逻辑换席和通信确认分别记录。只有换席后收到与本次交接及可信来源一致的新回应，联系状态才为 Confirmed。超时和来源撤销均不能触发备用或重复写入。

[cb9a089](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cb9a089579b99ba182b07b9a094e70da8b504bc7) 的 [CI 49813696487](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49813696487) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 413/413。Windows 离线航线检查通过，并重跑其中的 [41 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49813696487/job/153477251678)。两平台均无失败、无跳过。

MOD-05、MOD-18 仍为 🔄，MOD-19 / R03.04 仍为 ⚠️。44 个完整模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 精确路线和实机各 0/8。正式频率和备用规则均未改动。

☐ ARCH-204-W01 建议将已有的席位及有向连接健康事件校验接入离线会话。按授权来源、代次、三个计划版本、对象和方向选择最新事件，防止旧故障在恢复后重新生效。只判断证据是否有效，不启用备用规则。沉默、音频失败或通信未确认均不得视为主目标失效。

## 2026-12-16 · ARCH-204-W01 席位与有向连接健康事件离线验收

☑️ ARCH-204-W01　[待交接目标席与有向连接状态核验](API_REFERENCE.md#availability-session-v2)已通过[15 项新增离线测试](TESTING.md#availability-tests)。按授权来源、代次、计划版本、覆盖版本、频率版本、对象与方向隔离事件，分别保留最高序号。恢复、未知、冲突、过期及摘要不符均不会重新采用旧故障。

[ee24b52](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ee24b52c4045e9e35963f306844666bccb2fc952) 的 [CI 49815599433](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49815599433) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 428/428。Windows 离线航线检查通过，并重跑其中的 [56 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49815599433/job/153483915971)。两平台均无失败或跳过。

MOD-05 仍为 🔄，MOD-19 / R03.04 仍为 ⚠️。44 个完整模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 已审核精确路线与实机各 0/8。无已批准的备用规则，正式频率表未改动。

☐ ARCH-204-W02 建议按[备用交接评审稿](ARCH_204_FALLBACK.md)实现只读的备用候选资格核验。用合成规则检查审批、撤销、版本、有效期、方向、唯一直连和故障域隔离。核对 472 个无已批准备用的机场方向，确保零自动写入、零换席。不得将离线样本发布为运行许可。


## 2026-12-16 · ARCH-204-W02 备用候选资格离线实现（CI 待最终核验）

☑️ ARCH-204-W02 只读备用候选资格核验通过离线验收。代码提交 [ff3ae87](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ff3ae8776150c9e8c2321820bd42b0516cd58ea4)，文档与 Windows 测试筛选器提交 [6fcdb80](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6fcdb805ad91c6c8ac8b40140df6cfb3f9f30a2b)。精确提交 [CI 49826565406](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49826565406) 通过：Ubuntu Release 0 警告、0 错误，Core 460/460；Windows Release 0 警告、0 错误，电台与 W02 组合回归 88/88。

核验包括 Approved/Draft/Revoked、审核元数据、有效期、三版本、机场/航段/方向、故障证据、源席权限、飞行员接管、ControlEpoch、在途操作收束、12 项 COM 能力、唯一直接有向边、目标启用及故障域独立性。基于 ARCH-202 原始 CSV 的 472 个机场方向均无 Approved 规则，返回 ManualOnly；资格 API 不提供新交接、电台写入或活动席变更接口。

本轮没有建立正式备用规则、没有变更频率主表、没有启用自动备用。审批签名/撤销服务真实性、真实 Host、Bridge、MSFS 和 COM 实测仍未完成。W02 仅作为离线候选资格工程子任务勾选；不改变任何产品模块完成状态。44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113；机场实机 0/270，B01 精确路线和实机均 0/8。


## 2026-12-17 · ARCH-204 官方签名与撤销验证范围校正

根据用户明确批准的范围，已移除本地管理员二次确认、设备绑定确认凭据、本地停用审批接口及其专属测试；保留官方规则签名、规范化 SHA-256 摘要、可信公钥模型、官方撤销快照、24 小时有效期和审批/撤销序号防回退验证。

当前实现属于 ARCH-204 原有审核/撤销设计的内部技术实现，不是新增独立任务，不再使用独立子任务编号，也不计入 44 个产品模块或 140 个追踪项。代码与测试已改名为官方验证语义。精确提交 [7cc1b6e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7cc1b6e6b907952fb38aa5b304df3b729ab59087) 的 [GitHub Actions 49843320208](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49843320208) 已通过：Ubuntu Release 构建 0 警告、0 错误，Core 476/476；Windows Release 构建 0 警告、0 错误，定向电台/备用资格/官方签名与撤销回归 104/104；Windows simulation-pilot 构建及离线路线验证通过。两平台均 0 失败、0 跳过。

生产官方私钥/公钥与根信任引导、签名工具及发布服务、撤销快照发布服务、最高已见序号持久化和真实 Host 集成仍未完成。离线验证不等于正式备用规则批准，不启用自动备用，不改变频率主表，不连接 MSFS 或真实 COM。

正式模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个产品追踪项仍为 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机核验仍 0/270，正式备用规则仍为 0。


<a id="r0304-standby-readback"></a>
## 2026-12-17 · MOD-19 / R03.04 · COM1/2 备用频率只读遥测

⚠️ MOD-19 / R03.04 保持待处理。44 个模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37，140 个追踪项仍为 ☑️ 0、🔄 26、⚠️ 1、☐ 113。未新增任务，未变更正式频率或启用备用调谐、交换及自动换席。

[代码 5c2c9ac](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5c2c9ac9617e6151cee43a122edb545fc083694d) 在 [Bridge](../sdk/bridge.cpp) 中单独订阅 COM1 和 COM2 备用频率，增加可空的 `com1StandbyKhz`、`com2StandbyKhz`。单路缺值、格式异常、过期或无法准确转换为整数 kHz 时输出 null。保留原有活动频率、发射选择和 TUNE 限制。独立读数不能证明主备同步、手调或交换成功。

代码提交的 [SDK 离线测试](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49873992865) 和 [.NET 回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49873992951) 通过，Ubuntu Core 476/476，Windows 定向 104/104。[1b92617](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/1b9261736e30520ea758f2ba2149ec5696d782dd) 仅更新 `.github/workflows/sdk-portable-tests.yml`，新增的 [Windows MSVC x64 电台协议测试步骤](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49874268654/job/153692487983) 已通过。尚未用官方 SDK 编译完整 Bridge 或接入 MSFS 2024。

下一步仍按 R03.04 核对机模可用性与主备读数的有效性，再接入 Host。按 [LIVE-01/02](PHASE_GATES.md#deferred-live-checks) 用官方 SDK、Windows x64 和 MSFS 2024 对照驾驶舱，逐路手调备用频率、手动交换并检查缺一路、切换机型与重连。保留每种机模的版本、读数和证据。未经验证不得接通写入或换席。

<a id="arch201-current"></a>
## 2026-12-17 · V2 阶段二 · ARCH-201 机场标识复核

🔄 [ARCH-201 复核](ARCHITECTURE.md#arch201-review)。基线 [47b556c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/47b556c4be7dd6c19cffd828e753e293888a5f18)。逐条比较目录、账本和节点分组，三者各有 270 个唯一机场编号且集合一致。10 个节点各含两场。顺序与重编号推演表明，必须区分来源页码、机场身份、节点和设施键。现有 v1 文件和代码未变，未建立运行绑定。

44 个模块保持 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个追踪项保持 ☑️ 0、🔄 26、⚠️ 1、☐ 113。⚠️ MOD-19 / R03.04 保持原状态，暂停后续编码。机场实测 0/270。后续仅按 ARCH-202 复核并席、归属和有向交接，不改变频率主表。

<a id="stage2-review"></a>
## 2026-12-17 · V2 阶段二技术设计送审

V2 阶段二技术设计与离线复核已完成，等待用户确认。阶段三暂停，保留既有实现，不自动恢复编码。ARCH-201 至 ARCH-204 已逐项复核，沿用 🔄 表示等待整体确认。[设计矩阵](STAGE_2_REVIEW.md#matrix)对应原 126 个 R 编号及 14 个 V 编号，未增加或改派任务。44 个产品模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个追踪项仍为 ☑️ 0、🔄 26、⚠️ 1、☐ 113。

[设计提交 e73c12c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e73c12cf35ebfd7daaab35079df2f957759be8ba) 的 [CI 49878990720](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49878990720) 已通过。Ubuntu Core 476/476，Windows 定向 104/104，均无失败或跳过。详见[离线核查记录](TESTING.md)及[待验条件](STAGE_2_REVIEW.md#decision)。未提交运行代码、正式数据或安装程序。R03.04 保留 ⚠️，不得将 V2 阶段二设计交付视为全国机场映射、自动调频或产品发布验收。

<a id="r0503-live"></a>
## 2026-12-17 · MOD-09 / R05.03 实时机场读取与故障隔离

🔄 MOD-09 从 ☐ 转为 🔄，仅 R05.03 进入开发。其余四项未开始。44 个模块为 ☑️ 0、🔄 7、⚠️ 1、☐ 36。140 个追踪项为 ☑️ 0、🔄 27、⚠️ 1、☐ 112。无独立产品验收或新编号。

带机场参数的实时 Bridge 在连接及首个有效遥测后请求设施。失败最多重试两次，单次 15 秒，分别等待 1 秒及 3 秒。通过列表校验后才输出同一请求的数据，明确缺滑行数据时允许保留完整的其他设施记录。专用写线程隔离慢输出并限制缓存。管道完全堵塞时仍可能收不到数据，输出失败或控制消息严重积压时结束隔离连接，Host 需要负责恢复。

[代码 9113c2f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9113c2f9b269c32f483359aaba97d2678ed00de0) 的 [SDK 离线检查](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49884235031) 和 [.NET 回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49884235051) 已通过，含 Linux C++、Windows MSVC x64 电台和设施恢复、Windows 实际匿名管道停读、两平台机场扫描回归、Ubuntu Core 476/476 及 Windows 定向 104/104。详见[测试步骤](TESTING.md#r0503-live)。本轮未完成官方 SDK 原生构建和整航班验证。下一步沿用 R05.03，在 Host 侧按进程实例、机场、飞行代次及请求号接收完整批次，校验当前地景和设施证据，防止旧包覆盖新数据。R05.05、R05.09 的规划与重算依赖可靠路网和许可，未执行。R03.04 仍为 ⚠️，主备读数及单位须实测。

<a id="r0503-receiver"></a>
## 2026-12-17 · MOD-09 / R05.03 · Host 侧设施接收组件

🔄 MOD-09 / R05.03 保持开发中。已实现并离线复核分离的实时设施接收组件，逐批核实机场、进程、飞行代次、请求、账本及当前地景证据，超时、重连或换场后废弃旧数据。缺滑行数据不授权引导。源代码集成在已有 .NET 8 Core 项目，现有仓库没有生产 Windows Host 可执行程序，本次未接入桌面真实进程。见[接口](API_REFERENCE.md#r0503-receiver)、[验收](TESTING.md#r0503-receiver-test)、[交接](HANDOFF.md#r0503-receiver-next)。

统计不变：44 模块 0/7/1/36、140 追踪项 0/27/1/112（完成/开发中/待处理/未开始）。实机机场 0/270，B01 正式路线审核和实飞均为 0/8。原清单下一步为 Host 私有管道及可信当前地景证据接线，随后按 R05.03 实机验收。不提前打勾，不新增任务。

<a id="r0503-host-process"></a>
## 2026-12-17 · MOD-09 / R05.03 · Bridge 进程适配器

🔄 R05.03 保持开发中。已将既有设施接收器接到 .NET [宿主进程适配器](API_REFERENCE.md#r0503-process-host)，使用受信部署路径启动自己的只读 Bridge 子进程。场景证据缺失、不匹配或撤销不能使用旧设施，仍可读独立遥测；无有效机场绑定则以无机场参数启动。从退出、失联和启动超时撤销运行快照，不重启模拟器。已用真实子进程管道的合成测试复核。项目没有完整桌面 Host 或实机可信地景证据来源，未在 MSFS 2024 验收。

<a id="r0504-offline"></a>
## 2026-12-17 · MOD-11 / R05.04 · 机位证据核对

🔄 已新增[机位识别接口](API_REFERENCE.md#r0504-r0505-offline)和[离线回归](TESTING.md#r0504-r0505-offline)，按当前设施及地景证据判断廊桥/远机位，缺失或冲突时返回未知；实际连桥状态未采集。无实机来源或机位兼容验收，不打勾。R05.03 仍在开发，实机后置。当前 44 模块为 0/8/1/35，140 项为 0/28/1/111（完成/开发中/待处理/未开始）。

<a id="r0505-offline"></a>
## 2026-12-17 · MOD-09 / R05.05 · 离线滑行规划与校验

🔄 已开发[路线规划与验证](API_REFERENCE.md#r0505-offline)，仅基于显式审核的有向离线路网。无实际路网、占用或权限来源，未接通生产管制、HUD、实机滑行或偏航重算，不打勾。独立源码复核、局部 Linux 6/6 通过。R05.04 的[精确 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49894076928) Ubuntu 525/525、Windows 机位专项 11/11 通过，仍须实机验收。当前 44 模块 0/8/1/35，140 项 0/29/1/110（完成/开发中/待处理/未开始）。

<a id="r0602-manual"></a>
## 2026-12-17 · MOD-13 / R06.02 · 手动飞行计划草稿

🔄 按原清单新增[手动航线草稿](API_REFERENCE.md#r0602-manual)的离线入口。输入机场目录键、声明的导航版本、按序航点及可选航路，只预览，未连接真实导航数据、尚未集成整版替换或桌面输入。未引入 .PLN/EFB 或外部数据导入，不打勾。44 模块为 0/9/1/34，140 项为 0/30/1/109（完成/开发中/待处理/未开始）。

<a id="r0602-edit"></a>
## 2026-12-17 · MOD-13 / R06.02 · 手动草稿整版审阅

🔄 [接口](API_REFERENCE.md#r0602-edit)可比较并确认替换会话内未解析草稿。原[草稿入口的 GitHub Actions](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49895685620) Ubuntu 全量 535/535、Windows 专项 4/4 均通过，无失败或跳过。新增编辑回归见[测试说明](TESTING.md#r0602-edit)，完整桌面交互、可信导航数据及兼容性未验，不打勾。44 模块 0/9/1/34，140 项 0/30/1/109（完成/开发中/待处理/未开始）。

<a id="airmap004-mutable-ledger"></a>
## 2026-12-17 · AIRMAP-004 · 全国覆盖报告回归修正

只修复既有 CI 和账本测试误把空账本数值当成固定正式验收条件的问题。保留 270 个稳定编号、现行账本证据校验、报告与记录对应检查。未写真实设施或地景证据，实测 0/270；AIRMAP-004 尚未验收。产品模块和追踪项状态不变。

<a id="r0602-review-entry"></a>
## 2026-12-17 · MOD-13 / R06.02 · 现有入口验证

🔄 将草稿审阅与显式确认接入原有 `route-manual`，原用法兼容。未新增桌面界面、导入方式或航班激活，不写文件。此前[编辑核心 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49896605505) Ubuntu 539/539、Windows 专项 8/8 通过；[全国报告修正 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49896983635) 双平台通过，未增加真实证据。当前 44 模块为 0/9/1/34，140 项为 0/30/1/109（完成/开发中/待处理/未开始）；R06.02 完整桌面交互与真实兼容性待验。


## 2026-12-17 · MOD-19 正常自动转频设计确认

用户确认正常转频采用简化的全自动体验：系统判断转频时机、选择项目原创频率、自动切换电台、联系下一席位并在后台完成交接；正常情况下不要求飞行员逐项点击确认。手动转频保留为兼容/备用方式，飞行员始终拥有最高控制权。异常恢复留在后台，结果未知时不盲目重复切换，下一席位确认接收前不释放原管制责任。

本次只确认设计原则，不修改代码、不新增任务、不调整开发顺序，也不改变验收状态。MOD-19 / R03.04 仍为 ⚠️，原因仍是实际 Bridge 主备频率读写、交换和机模兼容尚待实机验证。44 个模块与 140 个追踪项的统计及所有完成勾选保持不变。


## 2026-12-17 · 用户决定取消 R02.07-B01 固定八条试飞路线

用户明确要求取消原 B01 八条预设航线，由用户在 MSFS 2024 中自行选择任意实际航线进行测试。B01 已归档为取消状态，八条路线不再构成验收分母、必测路线或开发前置条件。

R02.07 通用能力保留：按用户当次实际飞行计划解析航点和航段，核对逐段责任管制席及项目原创频率；不支持或缺数据时如实提示，不猜测、不伪报。取消固定路线不影响 MOD-04、MOD-05、MOD-13、MOD-19 等既有功能需求，也不取消全国机场映射和实机验收。

本次仅更新需求、决议、路线设计、状态、交接及 B01 历史记录文档；不改代码、不新增任务编号、不改变任何模块或追踪项勾选。旧记录中的 B01 0/8 均为历史数据，不再作为当前进度指标。

## 2026-12-17 · 用户确认：技术问题由软件后台处理

用户明确同意将产品目标定为“用户专注飞行，软件处理技术复杂性”。机场编号、机场席位共享、全国区调划分、AIRAC 兼容和备用管制不再作为等待用户逐项选择的事项，全部转为项目内部设计与实现责任。

执行要求：
- 不在正常游戏中主动制造故障、转频失败或导航数据冲突；故障注入只用于隔离测试。
- 机场身份使用稳定键；席位默认分离，按项目规则审核共享；全国区调网络由项目原创设计。
- 支持的 AIRAC 版本由软件自动识别、映射和标准化，保持用户当前有效计划的航路意图，不静默改航、不伪造航点。
- 正常转频全自动；恢复与安全降级由后台执行；未经审核授权不得启用备用管制。
- 正常 UI 不要求用户处理技术问题；外部环境影响当前能力时只给简短状态提示。
- 飞行员最高控制权不变。

本次为产品原则确认和文档更新，不表示相关代码已实现或实机测试通过。44 个模块、140 个追踪任务、五项验收标准和当前开发顺序均不变；不新增任务编号、不改变任何完成勾选。

## 2026-12-17 · MOD-01 / R01.09 · 本地持久化事件历史离线子任务

已在 Core 中加入可选事件存储接口和版本化 JSONL 文件存储。每个会话独立文件，支持会话列表及整段读取；写入/读取均校验事件身份、序号、时间戳、大小和格式。损坏或截断的历史不返回部分结果。存储失败时会话继续使用内存事件，不中断 ATC 处理。

代码与回归：
- 初始实现 [139e26e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/139e26e2249fd8d2a107221d6453b8c7275d266d)。
- 顺序、重复 ID、时间戳和容量边界修正 [b072ace](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b072ace2f1642b9d0f8f0c5a7172aafa7c81de8b)。
- 精确 CI [49925208700](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49925208700) 通过：Ubuntu Release/Core 全量及 Windows 定向事件日志测试均成功。

边界：生产 Windows Host 尚不存在/未接线，当前应用未默认启用持久化；界面、搜索、导出、保留策略和加密未完成。R01.09 与 MOD-01 保持 🔄，不打勾。44 模块仍为 0/9/1/34，140 追踪项仍为 0/30/1/109（完成/开发中/待处理/未开始）；本轮未新增任务编号。


## 2026-12-17 · MOD-01 / R01.09 · 通话与复诵历史查询子任务

在前一提交的版本化本地 JSONL 持久化基础上，新增两类 Core 查询：
- `ReadCallHistory(sessionId)`：按共享关联 ID 配对飞行员通话和管制回复；保留尚无持久化回复的飞行员通话；拒绝重复/缺失关联、孤立回复和回复顺序倒置。
- `ReadReadbackHistory(sessionId)`：按原序返回复诵模式、指令分配、等待触发、分发、分发拒绝、核验和中文纠正事件。
- 两类查询均返回只读集合；同时拒绝仅大小写不同的重复 JSON 字段，防止读取时出现字段歧义。

代码提交：[e93286c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e93286c9460924d31a4c3a56a8ad28b9e30dac8e)。
精确 CI：[49926746688](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49926746688) 已通过：Ubuntu Release/Core 553/553；Windows 定向事件日志 14/14；两项 CI job 均成功。

**尚未完成**：生产 Windows Host 接线、用户界面、文本搜索/导出、保留策略和加密；未进行 MSFS 2024 实机测试。R01.09 和 MOD-01 仍为 🔄，不打勾。44 模块仍为 0/9/1/34，140 追踪项仍为 0/30/1/109（完成/开发中/待处理/未开始）；无新增任务编号。

## 2026-12-17 · MOD-01 / R01.09 · 通话历史搜索与事件导出

新增 Core 查询与导出接口：
- `SearchCallHistory(AtcCallHistorySearchQuery)` 支持跨会话或指定会话搜索；可按呼号（忽略大小写精确匹配）、飞行员/管制文本片段、管制席位、UTC 时间范围过滤；默认最多返回 500 条，允许 1–10,000 条；按最新通话优先排序，结果只读。
- `WriteSessionJsonLines(sessionId, destination)` 将完整、已校验的会话导出为带 schemaVersion 的 JSONL；先完整校验源文件，再写入目标流；目标流由调用方持有，导出不改写原始日志。
- 任一会话文件损坏、截断或顺序异常时，跨会话搜索整体拒绝返回部分结果。拒绝非法会话键、未知席位、非 UTC 时间、倒置时间范围和超限结果数量。

代码提交：[a7719fc](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a7719fcfce019f4ede59617a1cc974f2e5957a4a)。
精确 CI：[49928813622](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49928813622) 全部通过：Ubuntu Release/Core 559/559；Windows 定向持久化日志 20/20；两项 job 均成功。

**边界**：尚无生产 Windows Host 和用户界面接线；未完成 UI 搜索/导出操作、保留策略和静态数据加密，也未进行 MSFS 2024 实机测试。R01.09 与 MOD-01 仍保持 🔄，不打勾。44 模块仍为 0/9/1/34，140 追踪项仍为 0/30/1/109（完成/开发中/待处理/未开始）；没有新增编号或改变勾选。


## 2026-12-17 · MOD-01 / R01.10 · 确定性安全许可审核门离线子任务

新增 `OperationalClearanceGate`、`IOperationalClearanceEvidenceProvider` 和结构化许可候选/证据/结果模型。支持推出、滑行、起飞、着陆四类候选。审核将候选绑定当前会话、呼号、机场、席位和飞行阶段；所有操作要求已核实活动电台和 UTC 新鲜证据（默认不超过 5 秒）。推出核验机位周边与推出路线；滑行核验路线及跑道穿越授权；起飞/着陆核验跑道一致、跑道空闲、气象符合条件及交通间隔满足。缺少提供器、数据缺失、过期、未来时间、冲突或提供器异常均 fail-closed。

**正向结果仅为 `ValidatedForControllerReview`**，不能直接发出许可、播放语音、调谐 COM 或写入 MSFS。现有 `AtcResponseEngine` 对起飞/着陆申请仍明确返回非许可回复。

代码提交：[7823e6c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7823e6cc0a62391ea4463fdeead3247f3bfe8d64)。
精确 CI：[49930834125](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49930834125) 全部通过：Ubuntu Release/Core 575/575；Windows 定向许可审核 16/16；无失败、无跳过。

**未完成边界**：生产证据提供器尚未实现，审核门尚未接入 AtcSession 事件日志和 Windows Host；没有真实 COM/SimConnect 写入，没有 MSFS 实机验收。R01.10 / MOD-01 继续 🔄，不打勾。44 模块仍为 0/9/1/34，140 追踪项仍为 0/30/1/109（完成/开发中/待处理/未开始）；没有新增编号或改变勾选。



## 2026-12-17 · MOD-01 / R01.10 · AtcSession 接线、持久化审计与证据新鲜度

新增 `AtcSession.ReviewOperationalClearanceAsync`，由会话自身提供 SessionId、飞机呼号、当前席位和飞行阶段；机场 ID 必须由可信 Host/模拟器适配器提供。每次审核记录申请及完成/取消事件，使用相同关联编号。审核完成事件保存结构化候选、审核状态、拒绝原因、证据快照 ID 和结构有效的完整证据快照。异步取证期间如会话呼号、席位或飞行阶段变化，结果强制拒绝。无证据提供器时默认拒绝。新增 `ReadClearanceReviewHistory`；日志写入 schema V2，并兼容读取 V1。证据新鲜度按证据提供器返回后的决策时刻计算，取证期间超出有效期的数据会被拒绝。

代码提交：[6c7758b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6c7758b13d4211231cfd71b4e10d4ffc4a4873eb)；精确 CI：[49934211075](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49934211075) 成功：Ubuntu 581/581，Windows 会话审核定向 5/5。证据新鲜度修正提交：[90325ec](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/90325ec3093eca3b53590f36decefa4beb5e34f2)；精确 CI：[49934924009](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49934924009) 成功：Ubuntu 582/582；Windows 许可审核 17/17、会话审核 5/5、持久化日志 21/21，完整 Windows job 成功。 环境天气观测扩展提交：[87a3843](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/87a3843c7f986515910c1c42e2238abc4e083f14)；测试修正：[3f50902](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3f5090240ba5c21d93ef766fa15fd73b5832cb6d)；CI [.NET 49941076053](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49941076053) 和 [SDK 49941076071](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49941076071) 均成功。

**边界**：生产证据提供器、Windows Host 接线、UI 审核操作、MSFS/COM 实机验证仍未完成。R01.10 / MOD-01 继续 🔄，不打勾。44 模块仍为 0/9/1/34，140 追踪项仍为 0/30/1/109（完成/开发中/待处理/未开始）；无新增任务编号、无完成勾选变化。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 周边飞机对象采集

**本轮范围**：按最新 HANDOFF 的下一项工作，在现有 SimConnect Bridge / Windows Host 数据链路中增加附近飞机对象枚举。只增加原始观测，不新增产品任务编号、不调整 44 模块或 140 追踪项状态。

**实现**
- Bridge 使用官方 SimConnect_RequestDataOnSimObjectType 查询 100 km 内 SIMCONNECT_SIMOBJECT_TYPE_AIRCRAFT，读取位置、高度、地速、垂直速度、真航向、AGL、接地状态、ATC ID、航司、航班号和机型标题。
- 使用 SDK 返回的 1-based entry number / total count 进行批次核对；最多接受 256 个对象。重复索引、重复对象 ID、字段越界、总数不一致和超限批次不能标记完整。
- 每个目标带进程内对象 ID、request ID、generation、基础自机遥测序号和 Bridge 接收时刻。
- Host 独立检查身份代次、请求关联、字段范围、目标行数量、重复对象、摘要计数和样本年龄，并暴露 LatestTraffic。完整性必须同时通过 Bridge 和 Host 两侧校验。
- 没有响应时 ExpectedCount=null，明确表示未知而不是空域无飞机。部分目标只可用于诊断/显示，不能用于交通间隔或跑道放行。

**验证**
- 新增 sdk/traffic.hpp 与 sdk/traffic_test.cpp，覆盖乱序、漏项、重复、无效数据、数量不一致及超限。
- 新增 .NET Host 管道回归，覆盖完整/不完整快照、传输漏行、飞行代次变化及无响应未知状态。
- 精确 CI 验收（代码提交 c05d44866f3a1e3fc09bb59167d48c809f93ac93）：[.NET CI 49945652400](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49945652400) 成功，Ubuntu Core 全量测试通过，Windows 离线 Bridge Host、许可审核、会话审计、事件日志及机场/航线回归全部通过；[SDK Portable CI 49945652513](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49945652513) 成功，Ubuntu 与 Windows/MSVC 便携组件测试通过，新增 bounded nearby traffic batch 测试通过。离线测试不等于官方 SDK 原生 Bridge 编译或 MSFS 实机验收。

**未完成边界**：本轮不计算交通间隔、不判断跑道占用、不产生 WeatherOperationalStatus 或正向安全许可。当前枚举仅声明覆盖 SimConnect 可枚举的飞机对象，不声称覆盖所有多人联机提供器、直升机、地面车辆或外部真实航班。官方 SDK Windows 原生构建和 MSFS 实机采样仍待验证。

**项目统计**：44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。R01.10 / MOD-01 继续 🔄，不打勾。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 交通冲突投影首轮

**本轮范围**：在周边飞机原始采集之上增加真地速航迹、样本时刻绑定和纯计算交通冲突投影。没有新增产品任务编号，没有修改 44 模块或 140 追踪项的完成状态。

**数据链路修正**
- SimConnect 交通定义增加 GPS GROUND TRUE TRACK，按官方单位 radians 读取并转换为真地速航迹角。
- VERTICAL SPEED 明确使用 feet per minute。
- 十个数值字段加 384 字节固定字符串载荷，共 58 个 8 字节定义元素；便携测试固定字段顺序、单位和元素数。
- 移动飞机缺少有效地速航迹时，样本无效，整批不能标记完整；地速不超过 1 kt 的静止对象不需要航迹向量，缺失时仅为投影填入 0。
- Host 保留每架目标的 sampleElapsedSeconds、接收时样本年龄，以及请求/观测 elapsed 时间；自机遥测另有 Host 单调接收时间。

**交通投影**
- 新增 TrafficSeparationEvaluator 和显式 TrafficSeparationPolicy。没有默认阈值，也没有擅自采用现实空管标准。
- 核验同一 Bridge 进程、飞行代次、基础遥测序号、完整枚举、唯一自机、目标数量、对象 ID/entry、样本新鲜度、时间对齐及预测时域所需覆盖半径。
- 使用大圆距离/初始方位转换到局部切平面；按恒定真地速航迹、地速和垂直速度投影到当前评估时刻；检查全部飞机对的水平冲突区间与垂直冲突区间是否相交。地面—地面使用独立的地面水平阈值。
- 输出 TrafficProjectionStatus，与放行审核使用的 TrafficSeparationStatus 分离。NoConflictWithinProjection 只表示当前模型范围内没有预测冲突，不是现实法规间隔证明，也不能直接接入正向许可。

**精确验证**
- [.NET CI 49976980373](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49976980373) 成功：Core 607/607，0 失败、0 跳过；Windows 离线 simulation-pilot job 成功。
- [SDK Portable CI 49976674660](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49976674660) 成功：Linux、Windows/MSVC 便携组件及扫描恢复测试成功。

**未完成边界**：官方 SimConnect SDK 原生 Windows Bridge 编译和 MSFS 实机采样未完成；外部多人联机提供器及地面车辆覆盖未证明；未开发跑道占用；未建立机场本地气象证据；未实现生产 IOperationalClearanceEvidenceProvider，未接入放行门。测试中的阈值仅为合成回归输入，不是已批准的项目运行标准。

**项目统计**：44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。R01.10 / MOD-01 继续 🔄，不打勾。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 跑道占用观测首轮（CI 通过）

**本轮范围**：使用已审核机场设施批次与现有周边飞机快照，增加跑道占用的只读观测。没有新增产品任务编号，没有修改 44 模块或 140 追踪项的完成状态。

**实现**
- LiveAirportFacilityReceiver 加强 runway 行校验：中心坐标、标高、方向、长度、宽度、主/次跑道端编号与 designator、关闭/起降标志必须在有效范围内；无效行不会发布设施批次。
- 新增 RunwayOccupancyEvaluator，只接受经 TryBind 审核绑定的 receiver，并在评估时重新核对当前 evidence。
- 精确匹配用户指定的主端或次端跑道编号；零匹配、重复匹配、跑道行缺失、几何无效或设施证据过期均为 Unknown。
- 使用跑道中心、真北方向、长度和宽度建立矩形区域；通过大圆距离/初始方位转换为沿跑道与横跑道距离。
- 自机和周边目标都纳入检测。接地飞机在矩形内时报告 AircraftOnRunway；未接地但低于显式 AGL 阈值时报告 LowAircraftWithinRunwayFootprint。
- 在报告负向观测前，要求整条跑道矩形及显式几何边距完全落在以自机为中心的交通观测半径内；交通快照不完整、过期、样本不新鲜或进程/代次不匹配时为 Unknown。
- 结果使用独立的 RunwayObservationStatus。NoSurfaceOrLowAircraftDetectedWithinObservedSet 不等于 RunwayOccupancyStatus.Clear，不能接入放行审核。

**验证范围**：新增 19 项离线回归，覆盖跑道端匹配、平行/重复跑道歧义、几何边界、低空飞机、接地飞机、覆盖范围、设施过期、交通完整性、样本时间、证据撤销及无效策略。Windows CI 增加同一测试类的离线执行步骤。精确 CI 已通过：.NET CI 49991883433 在提交 fd07bc7b3f57d0f65bff356a424e0a16a65f1812 上成功，Core 626/626；Windows 跑道观测定向测试 19/19，完整 Windows simulation-pilot job 成功；SDK Portable CI 49991883365 的 Linux、Windows/MSVC 便携测试及扫描恢复 job 成功。

**未完成边界**：只覆盖完整 SimConnect 飞机对象集合；没有证明地面车辆或全部外部多人联机流量覆盖；没有生产运行阈值；没有连接 IOperationalClearanceEvidenceProvider 或放行门；没有官方 MSFS SDK 原生 Windows 编译和 MSFS 2024 实机验证。测试策略数值仅为合成回归输入，不是已批准运行标准。

**项目统计**：44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。R01.10 / MOD-01 继续 🔄，不打勾。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 机场本地环境天气观测首轮（CI 通过）

**本轮范围**：在现有 Bridge 环境天气采样上增加采样时刻一致性和机场邻近性资格判断。没有新增产品模块或追踪任务编号，没有修改 44 模块或 140 追踪项完成状态。

**技术核实**
- MSFS 2024 官方 SimConnect API 将天气站/插值天气观测请求函数标为 deprecated。
- 当前 Bridge 读取的 AMBIENT 天气 SimVar 是按用户飞机位置计算，不是任意机场坐标查询。
- AMBIENT VISIBILITY 仅表示环境粒子能见度，不是 METAR 能见度或 RVR。

**实现**
- Bridge Host 保存 SampleElapsedSeconds，并核对 weatherAgeSeconds 与 elapsedSeconds - weatherObservedElapsedSeconds；时钟不一致时只丢弃天气样本，不停止遥测。
- 新增 AirportAmbientWeatherEvaluator，要求当前已审核机场设施证据、自机遥测与天气样本同进程/同代次/同序号，样本新鲜、用户飞机接地且 AGL 在显式阈值内，天气采样位置同时接近用户飞机和机场参考坐标。
- 所有距离、年龄和 AGL 条件由 AirportAmbientWeatherPolicy 显式提供，无生产默认值。
- 输出 LocalAmbientSampleAvailable 或 Unknown；不产生 WeatherOperationalStatus.WithinLimits，不冒充 METAR、RVR、云底或机场正式地面天气。

**验证范围**：新增 18 项天气本地性离线测试，Host 增加 1 项天气样本时钟一致性测试，Windows CI 增加天气评估定向测试步骤。当前精确提交 CI 尚待完成，暂不打勾。

**未完成边界**：没有受支持的任意机场坐标 SimConnect 天气查询；未接入 METAR/RVR/云底来源；没有机场天气运行限制和生产 WeatherOperationalStatus；没有官方 SDK 原生 Windows 编译和 MSFS 实机验证。天气样本只可作为机场附近、地面位置的环境观测，不是放行证据。

**项目统计**：44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。R01.10 / MOD-01 继续 🔄，不打勾。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · METAR/SPECI 解析器首轮（CI 通过）

**本轮范围**：增加独立 METAR/SPECI 文本解析器，为后续模拟器内部机场天气来源适配做准备。没有新增产品模块或追踪任务编号，没有修改 44 模块或 140 追踪项完成状态。

**实现**
- 新增 MetarReportParser，支持 METAR/SPECI 报告头、机场四字代码和 DDHHMMZ 时刻组。
- 解析风向/风速/阵风/可变风向；KT、MPS、KMH 统一为节。
- 解析米制/英制能见度、M/P 限值、CAVOK、9999、混合英里分数。
- 解析跑道视程 RVR、跑道端、米/英尺单位、范围值、M/P 限值和 U/D/N 趋势。
- 解析天气现象、云层、BKN/OVC/VV 云底、未知垂直能见度、温度/露点、QNH/英寸汞柱高度表设置、AUTO/COR 和 RMK。
- 未识别字段保留在 UnparsedTokens；缺失字段保持 null；NIL、无效站点/时间和矛盾 CAVOK 报告拒绝解析。

**接口调查**：MSFS Coherent 调用索引列出 GET_METAR_BY_IDENT 和 GET_METAR_BY_LATLON，但相关 listener 文档标注 Work In Progress，没有稳定参数和返回结构。暂时只列为模拟器内候选来源；必须等 MSFS 2024 实机核验 listener、返回对象、metarString 和数据传输方式后才能接入。未使用外部真实天气数据。

**验证范围**：新增 24 项合成 METAR/SPECI 离线测试；Windows CI 增加解析器专项测试。精确 CI 已通过： [.NET CI 49996203126](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49996203126) 在提交 5b9bd6ef1db1b971a20453467fb1583a751cb6bc 上成功，Core 669/669；Windows METAR 解析器 24/24、Host 20/20，完整 Windows simulation-pilot job 成功。[SDK Portable CI 49996203017](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49996203017) 也在同一提交上成功，Linux、Windows/MSVC 便携测试及 scanner-recovery 均通过。

**未完成边界**：尚未接通 Coherent METAR 来源；DDHHMMZ 尚未解析为完整年月日和新鲜度；尚未建立 RVR/云底/风等运行限制策略；解析成功不等于天气证据完整，不产生 WeatherOperationalStatus.WithinLimits。

**项目统计**：44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。R01.10 / MOD-01 继续 🔄，不打勾。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · METAR UTC 日期与新鲜度

**本轮实现**
- 新增 MetarReportTimestampResolver，将 METAR 的 DDHHMMZ 解析到 UTC 上一月/本月/下一月中最近的有效日历时刻。
- 支持跨月和闰年日期；拒绝未来观测时间、无效日期组和无法唯一判定的时间。
- 新增 MetarReportFreshnessEvaluator，最大报告年龄必须由显式 MetarFreshnessPolicy 注入；不设生产默认值。
- 精确达到最大年龄仍有效，超过最大年龄判定 Stale；未来报告、无效时间和无效策略分别返回独立状态。
- 调用方时间先转换为 UTC，不能因本地时区偏移改变报告时刻解释。

**测试**：新增 UTC 月份边界、闰日、未来时间、无效日期组、最大年龄边界、过期报告、无效策略和非零时区偏移回归。精确提交 [.NET CI 49997238241](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49997238241) 已成功：Core 678/678，0 失败、0 跳过；Windows METAR parser 33/33（包含时间解析与新鲜度回归），完整 Windows simulation-pilot job 成功。

**边界**：DDHHMMZ 本身不含年份和月份；解析器只能在相邻月份范围内确定最近有效日期。时间解析和新鲜度判断不证明 METAR 来源真实，不产生 WeatherOperationalStatus.WithinLimits，也不接入放行审核。

**下一步**：CI 通过后，设计隔离的 MSFS Coherent METAR source adapter 与 panel-to-Host 消息协议；listener 参数和返回结构必须等 MSFS 2024 实机验证，不猜测 API schema。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · Coherent METAR transport 首轮实现（CI 通过）

**本轮代码**
- 新增 panel 结果适配器：固定 CommBus 事件名、版本化 envelope、GUID/机场标识/ASCII 报文校验、串行发送与 1024-byte 总长度上限。
- 新增 C++ Bridge CommBus 订阅与单包接收入口；拒绝多包、乱序/无终止符及超长内容，不把可能交错的分片拼成报告。
- 新增 C# Host envelope parser：拒绝重复/未知字段、错误版本、非法 GUID/机场代码、非 ASCII 报文、站点不匹配和无效 METAR。
- Host 暴露 `LatestMetar` 作为带进程实例、请求 GUID 和接收时间的解析后观察；重复 requestId 在有限缓存内抑制。
- 新增 C++、Node、C# parser 与 Host 回归，并将它们接入 CI。

**接口依据与限制**：MSFS 2024 官方 CommBus 文档公开了 `RegisterCommBusListener`、`callSimConnect`、`SimConnect_SubscribeToCommBusEvent` 和 `SIMCONNECT_RECV_COMM_BUS` 的用法。官方 `GET_METAR_BY_IDENT` / `GET_METAR_BY_LATLON` listener 仍为 Work In Progress，未公开参数和返回 schema；本轮没有猜测调用签名，provider invocation/extractor 仍需注入并实机确认。

**CI 结果**：精确提交 `96c14fee42e48689f1d2fa1119d8d83ef4b51720` 的 [.NET CI 50004940811](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50004940811) 与 [SDK portable CI 50004940829](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50004940829) 均成功。Linux C++/Node portable tests、Windows/MSVC C++ tests、Windows Host process tests、Coherent envelope parser tests、完整 Core suite 与 Windows simulation-pilot job 全部通过。

**当前状态**：传输层首轮实现和离线自动化测试通过，但 MOD-01 / R01.10 仍保持进行中，不打勾。官方 MSFS SDK 原生 Bridge 完整编译和 MSFS 2024 实机接收验证仍未完成。此消息只证明传输 envelope 和 METAR 语法/站点一致性，不证明来源真实、新鲜度合格或运行条件满足；不连接放行审核。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 官方 SimConnect CommBus SDK 构建前置检查

**本轮范围**：补强既有官方 SDK 原生构建入口，不新增产品模块或追踪任务编号，不改变 44 模块或 140 追踪项状态。

**实现**
- sdk/build.ps1 在调用 MSVC 前检查官方 SimConnect.h 是否包含 SimConnect_RequestAllFacilities、SimConnect_SubscribeToCommBusEvent、SIMCONNECT_RECV_ID_COMM_BUS、SIMCONNECT_RECV_COMM_BUS、SIMCONNECT_RECV_LIST_TEMPLATE、SIMCONNECT_STRINGV，以及 Bridge 读取的分包/事件成员。
- 任一必需定义缺失时，构建明确停止并列出缺失项；不下载、不复制、不回退到其他 SDK 头文件，也不注入模拟定义。
- 新增 sdk/build.tests.ps1，逐项删除合成头文件中的必需 token，验证构建前置检查拒绝缺项；完整 fixture 必须通过头文件检查并到达编译器环境门槛。
- 构建前置检查回归分别在 Ubuntu PowerShell 和 Windows PowerShell 执行；Windows x64 MSVC 便携组件回归继续通过。

**精确 CI**
- [SDK Portable CI 50008176401](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50008176401)：success。Linux GCC/Node、Windows/MSVC 便携 C++、Ubuntu/Windows SDK 前置检查、Linux/Windows 扫描恢复均通过。
- [.NET CI 50008176454](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50008176454)：success。Release 构建 0 warnings、0 errors；Core 685/685；Windows 离线 simulation-pilot 定向测试 297 项全部通过。
- 代码与测试提交：[95c002b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/95c002b5b2a8af207c71f3d7334608b2cab84aa6)。

**验收边界**：本轮验收的是 SDK 构建前置检查逻辑和离线回归，不是完整原生 Bridge 编译。CI 使用合成头文件只验证缺项拒绝行为；没有使用安装的官方 MSFS 2024 SDK 编译 sdk/bridge.cpp，也没有连接 MSFS 2024 实机。不得将本轮记录为官方 SDK 原生编译或 R01.10 完成。

**任务状态**：构建前置检查子任务通过；MOD-01 / R01.10 继续 🔄，不打勾。44 模块保持 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项保持 ☑️ 0、🔄 30、⚠️ 1、☐ 109。

**下一项**：在安装 MSFS 2024 官方 SDK 的 Windows x64 / MSVC 环境运行 sdk/build.ps1，核验完整 Bridge 原生编译；成功后再在 MSFS 2024 实机验证 CommBus 订阅、panel 事件接收和真实 Coherent METAR provider 返回。未取得实机样本前不猜测 GET_METAR_BY_IDENT schema、不接入生产天气放行证据。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · Coherent METAR Host 外层信封加固（CI 通过）

在既有 inner payload exact-schema 校验之外，Host 现在也要求 Bridge→Host 的外层 JSONL 信封严格只包含 `type`、`source`、`payload` 三个字段；多余字段直接拒绝，避免未来消费者误把未审核扩展字段当作可信元数据。新增真实子进程管道测试：未知外层字段必须拒绝；相同 requestId 的第二条不同报告不得覆盖第一条已接收观测。

本项属于 MOD-01 / R01.10 既有 Coherent METAR transport 的离线协议加固，不新增产品编号，不改变 44 模块/140 追踪项状态。进程内 128 项去重缓存只用于有限重放抑制，不构成发送者身份认证。精确代码提交 [d19104a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d19104a9ef12597b3ecfcb586e6a969fa7db28bf) 的 [.NET CI 50012527112](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50012527112) 已成功：Release 构建 0 警告、0 错误；Ubuntu Core 687/687；Windows LiveAirportBridgeHostTests 24/24；完整 Windows simulation-pilot job 成功。完整官方 SDK Bridge 编译、真实 Coherent provider 和 MSFS 2024 实机仍未完成。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · CommBus 原生接收边界保护（CI 通过）

**本轮实现**
- 原生 Bridge 在读取 `SIMCONNECT_RECV_COMM_BUS` 字段前，先用官方结构的 `offsetof(..., rgData)` 检查收到的字节数是否覆盖完整事件头。
- 移除基于不同指针相减计算 payload offset 的方式。
- 新增 bounded packet helper：只在收到的数据包长度范围内查找 NUL 结束符，再校验单包序号、非空和 1024-byte 上限。
- C++ 回归覆盖正常包、截断头部/偏移、缺少结束符、空 payload、超长 payload 和无效分包序号。

**精确 CI**：代码提交 [6b7c31e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6b7c31e662a43924e9c98ffca6394fd9e10a3e56) 的 [.NET CI 50013673041](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50013673041) 与 [SDK portable CI 50013672884](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50013672884) 均成功。Core 构建/测试、完整 Windows 离线 simulation-pilot、Linux GCC/Node、Windows/MSVC x64 便携 C++、Linux/Windows scanner-recovery 全部通过。

**范围与验收边界**：属于现有 MOD-01 / R01.10 CommBus transport 的原生接收安全加固，不新增模块或追踪编号，不改变 44 模块/140 追踪项统计。CI 验证了便携 helper 和离线 Host；完整 `sdk/bridge.cpp` 仍须在安装官方 MSFS 2024 SDK 的 Windows x64/MSVC 环境编译，且需要实机验证 CommBus 和 Coherent provider。MOD-01 / R01.10 继续 🔄。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · METAR 解析矛盾与分数边界加固（CI 通过）

**本轮修正**
- CAVOK 与独立能见度组、RVR 组冲突时直接拒绝；不论冲突字段出现在 CAVOK 前或后。
- 英里分数能见度只接受正的真分数，拒绝零分子、零分母、假分数/带分数中的假分数及整数溢出；异常组保留为未解析，不生成错误数值。
- 保留合法混合分数和既有未知字段语义。

**精确 CI**：代码提交 [7c91a5a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7c91a5a7d581983b3103ccb38b5c68dc348fc9b1) 的 [.NET CI 50015976842](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50015976842) 成功：Linux Release/Core 690/690；Windows METAR parser 36/36；完整 Windows offline simulation-pilot job 成功，0 失败、0 跳过。

**验收边界**：仅加固原 R01.10 METAR/SPECI parser，不新增任务编号、不改变 44 模块/140 追踪项状态。不定义天气运行标准，不验证来源真实性，不接入生产天气证据或许可门。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · ICAO RVR 趋势后缀兼容（CI 通过）

RVR parser 增加 ICAO/WMO 形式的直接趋势后缀 U/D/N（如 `R18/0600V1000D`），保留原有美制英尺 FT 加斜杠趋势形式（如 `R27L/0600V1000FT/U`）及既有无趋势/斜杠趋势格式。新增公制可变 RVR 趋势回归。本轮只补齐原 METAR parser 格式兼容，不改变运行标准或许可行为。精确提交 [6535bce](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6535bce9f69659ae7de61eae7ac239d7abd152a5) 的 [.NET CI 50016864402](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50016864402) 成功：Linux Core 691/691、Windows METAR parser 37/37、完整 Windows offline simulation-pilot job 成功，0 失败、0 跳过。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · METAR RVR 跑道编号边界校验（CI 通过）

RVR parser 现在只接受 01–36 的跑道编号，可选 L/C/R 方向标识。R00、R37、R99 和 R27X 等无效组保留在 UnparsedTokens，不生成 RVR 观测；新增 01/36 边界有效样例。此项只验证语法，不代表跑道一定存在于报告机场，也不定义运行最低标准。[.NET CI 50019553470](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50019553470) passed for [a41715b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a41715bdff1c997e66318f21463d92c549a03842): Linux Release/Core 693/693; Windows METAR parser 39/39; full Windows offline simulation-pilot job succeeded; 0 failures and 0 skipped tests. R01.10 / MOD-01 继续 🔄，44 模块/140 追踪项统计不变。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 精确跑道 RVR 观测资格核验（CI 通过）

新增 MetarRunwayVisualRangeEvaluator：调用方必须提供机场 ICAO、请求跑道、当前时刻和显式 METAR 最大报告年龄。仅当报告语法有效、站点代码精确匹配、报告时间新鲜，且请求跑道恰有一条 RVR 组时返回观测；缺失、重复、过期、未来、站点不符、输入或策略无效均返回 Unknown，不提供 RVR 数值。

**安全边界**：只确认报告中存在对应跑道的单一 RVR 观测，不证明来源真实性，不证明跑道存在于经审核机场设施，不计算天气运行最低标准，不产生 WeatherOperationalStatus.WithinLimits，不接放行门。[.NET CI 50022132055](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50022132055) passed for [8d4e86a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/8d4e86a4c4060354cc660f37a4323c27bd566e96): Linux Release/Core 701/701; Windows METAR parser 39/39; Windows runway-specific RVR evaluator 8/8; full Windows offline simulation-pilot job succeeded. Zero failures and zero skipped tests. 44 模块/140 追踪项统计不变。


## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · RVR 与审核机场跑道设施绑定（CI 通过）

新增 MetarRunwayFacilityEvidenceEvaluator：使用当前 LiveAirportFacilityReceiver 和同一份站外 LiveAirportEvidence，要求设施批次仍新鲜有效、跑道列表完整，并且请求的 METAR 跑道编号只对应一条物理跑道记录；之后才调用 RVR 核验器。设施撤销/过期、设施行不完整、跑道不存在或重复、机场站点不匹配、RVR 缺失或报告过期均返回 Unknown，不提供 RVR 数值。

**安全边界**：只将一条新鲜 RVR 观测绑定到当前审核设施批次中的唯一跑道端，不证明 METAR sender/source 真实性，不判断跑道开放状态，不计算运行最低标准，不产生 WithinLimits，不接放行门。[.NET CI 50024312019](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50024312019) passed for [61670bd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/61670bdc24c90da9ced7c6794d488ad0769e08cf): Linux Release/Core 708/708; Windows METAR parser 39/39; Windows runway RVR evaluator 8/8; Windows reviewed-facility RVR binding 7/7; full Windows offline simulation-pilot job succeeded. Zero failures and zero skipped tests. 44 模块/140 追踪项统计不变。


## 2026-12-17 · GitHub Pro Actions 用量优化策略（待 CI 验证）

为控制私有仓库自动构建费用，保留原 GitHub 仓库和 main 主分支，不购买云服务器或第三方 CI：

- .NET 工作流忽略仅修改 Markdown/docs 的 push 和 pull_request；代码与工作流变更仍触发 Linux 构建测试。
- 两个工作流增加按 workflow/ref 的并发组，并取消同一 ref 上已过时的运行，避免旧提交继续消耗运行器时间。
- .NET 工作流的 Windows 兼容性回归改为验收触发：pull_request、workflow_dispatch 始终运行；main push 只有提交说明包含 [windows-test] 才运行 Windows 作业。SDK 工作流保留原有 SDK/Panel 路径过滤，并在这些文件变更时继续运行 Linux 与 Windows 矩阵。
- 开发中的普通代码提交仍运行 Linux 测试；.NET 功能验收提交必须带 [windows-test]，并等待 Windows 作业通过后，才能按五项验收制度标记完成。SDK/Panel 变更仍由 SDK 工作流执行 Windows 矩阵。未触发 Windows 的 .NET 提交不构成兼容性验收。
- Pro 包含用量不是无限用量。本策略不保证永远零费用；账户持有人仍需在 GitHub Billing 为 Actions 设置 $0 额外预算/达到上限停止使用。免费额度耗尽后，自动构建可能暂停，而不是继续产生超额费用。

本次只调整 CI 触发与成本控制策略，不删除测试代码、不降低 Linux 测试范围、不改变产品功能。配置提交后的实际 CI 结果待验证。

## 2026-12-17 · 替代 CI 准备：CircleCI Free（等待授权及首次实跑）

- 已选择 CircleCI Free 作为 GitHub Actions 额度耗尽时的托管构建候选：官方计划说明私有仓库可使用每月 30,000 credits，5 个活跃用户，Free 计划无需信用卡；额度耗尽时个人构建暂停，不自动转为付费。
- 官方费率：Linux x86 Docker medium 10 credits/min；Windows medium 40 credits/min（4 vCPU / 16 GB）。若全部用于单一环境，分别约 3,000 Linux 分钟或 750 Windows 分钟；两种环境共用 30,000 credits。
- 已在仓库准备 .circleci/config.yml：Linux .NET/Core/机场映射/航线工具测试、Linux Node/C++ SDK 测试；Windows 验收任务包含 .NET 兼容性、MSVC SDK、PowerShell 扫描器测试。Windows 验收通过提交主题 [windows-test] 或手动参数触发。
- **当前状态：配置已提交但尚未由 CircleCI 执行；必须完成一次 GitHub 授权并看到首次真实 pipeline 成功后，才能把 CircleCI 标记为可用 CI。** 不代表产品模块或测试验收已完成。
- 不迁移仓库、不创建分支、不公开源码、不购买服务器；原 GitHub Actions 保留为备用配置。CircleCI 与 GitHub Actions 的免费额度相互独立。


## 2026-12-17 · 替代 CI 准备：CircleCI Free（等待授权及首次实跑）

- 已选择 CircleCI Free 作为 GitHub Actions 额度耗尽时的托管构建候选：官方计划说明私有仓库可使用每月 30,000 credits，5 个活跃用户，Free 计划无需信用卡；额度耗尽时个人构建暂停，不自动转为付费。
- 官方费率：Linux x86 Docker medium 10 credits/min；Windows medium 40 credits/min（4 vCPU / 16 GB）。若全部用于单一环境，分别约 3,000 Linux 分钟或 750 Windows 分钟；两种环境共用 30,000 credits。
- 已在仓库准备 .circleci/config.yml：Linux .NET/Core/机场映射/航线 CLI 测试、Linux Node/C++ SDK 测试；Windows 验收任务包含 .NET 兼容性、MSVC SDK、PowerShell 扫描器测试。Windows 验收通过提交主题 [windows-test] 或手动参数触发。
- **当前状态：配置已提交但尚未由 CircleCI 执行；必须完成一次 GitHub 授权并看到首次真实 pipeline 成功后，才能把 CircleCI 标记为可用 CI。** 不代表产品模块或测试验收已完成。
- 不迁移仓库、不创建分支、不公开源码、不购买服务器；原 GitHub Actions 保留为备用配置。CircleCI 与 GitHub Actions 的免费额度相互独立。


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


## 2026-12-17 · V2 阶段三最新进度快照

- 当前正式模块统计：☑️ 0 完成、🔄 9 开发中、⚠️ 1 待处理、☐ 34 未开始（44 模块）。
- 当前正式追踪项统计：☑️ 0 完成、🔄 30 开发中、⚠️ 1 待处理、☐ 109 未开始（140 项）。
- 开发中模块：MOD-01、MOD-02、MOD-03、MOD-05、MOD-09、MOD-11、MOD-13、MOD-18、MOD-44；待处理模块 MOD-19。
- 最近 CI：CircleCI commit `ffbad8a103957eb0d0c2d199120795c0473d513e` 的 Linux SDK、Linux .NET、Windows acceptance 均通过。该结果不代表所有产品模块或 MSFS 2024 实机验收完成。
- 最近完成的离线子任务集中于 MOD-01/R01.10 的交通投影、跑道占用观测、机场邻近天气、METAR/SPECI 解析、RVR 新鲜度与审核设施跑道绑定；这些均未使 MOD-01 完成。
- MSFS 2024 实机机场映射仍为 0/270；生产频率网络仍未填充；真实 COM 主备读写、生产可信放行证据、官方 SDK Bridge 完整实机链路仍待验。
- 下一项按原任务顺序：运行官方 SDK Windows x64/MSVC `sdk/build.ps1` 完整 Bridge 构建，再验证 MSFS 2024 CommBus/Coherent METAR provider 实际行为。不得以 portable CI 或合成 fixture 代替实机验收。
- 固定八条测试路线已按用户决定取消，实机验证改用用户在 MSFS 内自行选择的航线。

## 2026-12-17 · R01.10 Coherent METAR cache lifecycle hardening

- Fixed `LiveAirportBridgeHost` so `LatestMetar` is cleared on `telemetry_stale` and when the Bridge telemetry generation advances.
- Added two child-process pipe regression tests: cached METAR is invalidated after a new simulator generation and after telemetry becomes stale.
- This protects Host observation lifecycle only. It does not validate `GET_METAR_BY_IDENT` invocation/response schema, authenticate the sender, create production weather evidence, or pass MSFS 2024 live validation.
- No product completion checkbox or 44-module/140-item count changed.

## 2026-12-17 · R01.10 Coherent METAR provider timeout hardening

- Added a configurable bounded timeout to the injected panel source adapter (10-second default, 1–60-second range).
- Provider timeout/rejection is propagated; no METAR envelope is published on either path.
- Late provider resolutions after timeout are discarded before extraction/publication.
- Added Node regressions for timeout defaults/range, never-resolving provider, late result, and provider rejection.
- Exact code commit: `32594e5536f2f0bbc29b4b1987bb124e990941d2`.
- At the latest status poll, CircleCI Linux SDK and Linux .NET were successful; Windows acceptance was still pending. The GitHub Actions fallback jobs failed before any steps started and are not used as product test evidence.
- This is adapter contract hardening only. No guessed GET_METAR_BY_IDENT signature/response schema was introduced; no live simulator integration or production weather evidence is claimed.
- Formal 44-module and 140-task completion counts remain unchanged.

## 2026-12-17 · R01.10 Coherent METAR provider timeout · exact CI acceptance

For code commit `32594e5536f2f0bbc29b4b1987bb124e990941d2`, CircleCI returned **success** for all three checks:
- `ci/circleci: linux-sdk`: success (includes Node panel adapter tests).
- `ci/circleci: linux-dotnet`: success.
- `ci/circleci: windows-acceptance`: success.
Workflow: https://app.circleci.com/workflow/a3e1c0a6-3748-4646-8707-1f0fba2da48c

This validates the committed adapter contract and the repository's configured CI jobs. It does not validate the WIP Coherent listener, official SDK native Bridge build, or live MSFS 2024 behavior. The subsequent documentation-only commits use `[skip ci]`.

## 2026-12-17 · R01.10 official SDK build preflight hardening (acceptance pending)

- Reordered the SDK build preflight so an incorrect MSVC target architecture is reported before compiler discovery.
- Expanded `sdk/build.tests.ps1` to reject a missing SDK root, missing official SimConnect header, missing official library, each missing required SDK/CommBus symbol, and a non-x64 toolchain; it also verifies the valid fixture reaches the missing-compiler gate.
- Exact code commit: `1d62a4244cc26cacb5fc04c4715a7f1397f5fe3c`.
- CircleCI Linux SDK is successful. Linux .NET and Windows acceptance were pending at the latest status poll.
- These are SDK build preflight fixture tests only. They do not compile `bridge.cpp` against the official MSFS 2024 SDK and do not replace live simulator verification.
- No formal feature completion checkbox or 44-module/140-task count changed.

## 2026-12-17 · R01.10 official SDK native Bridge CircleCI build

- The first GitHub Actions attempt (run 50059723565) failed before any job step started; the job returned an empty step list and no downloadable logs. No native compile was attempted in that run. The other GitHub Actions fallback jobs on the same commit also failed before steps.
- CircleCI Linux SDK and Linux .NET checks passed on commit d76a751d3c99ddeb995fc920ec756fd8e9723c93.
- Moved the official SDK download/install/native build into the existing CircleCI windows-acceptance job, which already has a working MSVC x64 environment. The job now downloads the Core installer using the official MSFS 2024 SDK manifest, validates the MSI signature, installs the SDK on the temporary Windows runner and executes sdk/build.ps1.
- Build report, installer/build logs and the resulting Bridge executable are saved as CircleCI artifacts, including on failure. The new commit is explicitly marked to trigger the existing Windows acceptance job.
- Native compile/link acceptance remains pending until CircleCI reports success. Live MSFS 2024 CommBus and Coherent provider behavior still requires a running simulator and remains unverified.
- Formal status remains unchanged: 44 modules = 0 complete, 9 in development, 1 pending, 34 not started; 140 tracked items = 0 complete, 30 in development, 1 pending, 109 not started.


## 2026-12-17 · R01.10 Windows native-build failure diagnostics

- Exact main commit 834e4a9fd1b3b670ccf7b455b86e942cb5a99d45: CircleCI Linux SDK and Linux .NET passed; Windows acceptance failed in the newly added official SDK native-build step.
- The supplied screenshot shows the final wrapper-level PowerShell error only. It does not show the original exception or identify whether failure occurred during SDK download, signature validation, installation, SDK discovery, preflight or native compilation. No native compile result is claimed.
- Updated .circleci/scripts/ci-native-build.ps1 to record a named stage, exception type/category/message/position/stack, transcript, machine-readable report and failure-details.txt.
- Updated the CircleCI step to invoke the script in the same PowerShell session so the original error is not hidden behind a child-process exit-code wrapper.
- Moved artifact capture to the native build step teardown, so evidence is retained on failure, cancellation or timeout.
- Exact diagnostic commit `da4feae03a0426504b2869867634cb815d4b0f5f`: CircleCI Linux SDK and Linux .NET passed; Windows Acceptance failed. The GitHub status description does not identify the failing step or expose the failure report, so the diagnostic script's execution and the underlying cause are not yet confirmed.
- CircleCI's status description supplies this failure-report command for job `0d36b510-3c21-424f-8a0c-13cc2befd9e3`: `circleci run get 0d36b510-3c21-424f-8a0c-13cc2befd9e3 --failure-report`. The job log/artifact must be inspected before making a root-cause fix.
- GitHub Actions run `50064997349` on the same code commit also failed with empty job-step lists; GitHub returned no downloadable job logs. This is an Actions runner/workflow-start failure signal, not evidence of a C++ compiler failure.
- R01.10 remains 🔄; no feature checkbox is changed.
- Formal status remains unchanged: 44 modules = 0 complete, 9 in development, 1 pending, 34 not started; 140 tracked items = 0 complete, 30 in development, 1 pending, 109 not started.


## 2026-12-17 · R01.10 Windows native-build exit-code separation

- The user's latest CircleCI screenshot shows the exact wrapper error emitted when the native child process returns exit code 1: "Official SDK native Bridge build failed with exit code 1." It narrows the failure to the native-command invocation, but does not prove that cl.exe was reached; the command wrapper previously collapsed Visual Studio environment initialization and sdk/build.ps1 failures into the same exit code.
- Updated the wrapper to return distinct exit codes: 11 for Visual Studio x64 environment initialization failure and 21 for sdk/build.ps1 failure.
- Added stage markers to sdk/build.ps1 for SDK path/files, baseline SimConnect API, CommBus API, MSVC architecture, compiler discovery, and compile/link.
- Added structured fields to build-report.json and failure-details.txt for wrapper stage, MSVC environment exit code, SDK build exit code, and SDK build stage.
- Expanded PowerShell fixture tests to assert the expected preflight stage markers. These remain fixture tests and are not official SDK build acceptance.
- This diagnostic follow-up is committed to main; exact-commit CircleCI Windows acceptance is pending. R01.10 remains 🔄. No module/task checkbox or formal progress count changes.


## 2026-12-17 · R01.10 Windows native-build stage diagnostics

- The latest screenshot shows the previous native child process returned exit code 1; the old batch wrapper collapsed MSVC environment initialization and SDK build-script failures into one code.
- The clean follow-up uses distinct exit codes 11 (VsDevCmd environment) and 21 (sdk/build.ps1), and emits stage markers through SDK preflight, compiler discovery, and compile/link.
- The diagnostic report schema is version 2 and records wrapper stage, MSVC exit code, SDK build exit code, and SDK build stage. Fixture tests verify preflight markers only.
- A malformed intermediate diagnostic parser was caught during repository read-back and is replaced here using line-based parsing. The exact Windows CI run for this commit is required before trusting the diagnostic result.
- R01.10 remains 🔄; no task or module checkbox changes.


## 2026-12-17 · R01.10 exact-commit CI poll — b1af803

- Current diagnostic code commit: b1af803158a877d74c6e413d427e59721e9662ad.
- CircleCI Linux SDK passed, including the PowerShell preflight stage-marker tests.
- CircleCI Linux .NET and Windows acceptance were still pending at the latest status poll.
- GitHub Actions fallback run 50071302586 failed before any job steps were reported; it is not counted as a code or compiler failure.
- No R01.10 acceptance gate or formal module/task count changed.


## 2026-12-17 · R01.10 Windows acceptance failure confirmed — b1af803

- Exact diagnostic code commit: `b1af803158a877d74c6e413d427e59721e9662ad`.
- CircleCI: Linux SDK = success; Linux .NET = success; Windows Acceptance = failure.
- Windows workflow: `f5abb7bf-7083-4abd-a63f-1546d1af2159`; failed job: `5b0ee8ce-9a23-488c-b6af-60694ceb158f`.
- The Windows job contains several independent build/test steps before the final native Bridge step. The available job-level status does not identify which step failed. Do not claim that the native Bridge compiler ran or failed based on exit code 1 alone.
- The GitHub connection exposes commit status metadata but not the protected CircleCI step logs/artifacts. Root-cause diagnosis requires the authenticated CircleCI failure report and the uploaded `sdk/out/ci-native` artifacts.
- No blind source patch or retry is authorized by this evidence. Keep R01.10 🔄; do not change task/module completion counts.
- Next action: obtain and inspect the exact failed step and its first error from the CircleCI run, then make only the corresponding correction and verify the exact resulting commit.


## 2026-12-17 · R01.10 diagnostic artifacts confirmed uploaded

- The user-provided CircleCI screenshot confirms the failed step is **Build native Bridge against official MSFS 2024 SDK**, duration 1m16s, in Windows job `5b0ee8ce-9a23-488c-b6af-60694ceb158f`.
- The subsequently uploaded CircleCI log excerpt confirms successful upload of all six diagnostic artifacts to `msfs2024-official-sdk-native-bridge`: `failure-details.txt`, `build-report.json`, `native-build.stdout.log`, `native-build.stderr.log`, `native-build.transcript.log`, and `sdk-install.log`.
- The uploaded excerpt lists artifact names and sizes only. It does not contain their contents, so the internal failure stage and root error are not yet known.
- Next action: retrieve `failure-details.txt` and `build-report.json` from the CircleCI job Artifacts tab. Read stdout/stderr and installer/transcript logs only as needed to confirm the first failing operation.
- R01.10 remains 🔄. Do not change code, checkboxes, or progress counts until the actual error is read and a corrected exact commit passes Windows acceptance.

## 2026-12-17 · R01.10 root-cause narrowing — compiler/linker invocation reached

- User-provided failure-details.txt confirms FAILURE_STAGE=sdk_compile_and_link, NATIVE_COMMAND_STAGE=run_sdk_build, MSVC_ENV_EXIT_CODE=0, SDK_BUILD_EXIT_CODE=1, SDK_BUILD_STAGE=compile_and_link.
- This proves the official SDK build script reached its compile_and_link stage and the MSVC x64 environment initialization succeeded. sdk/build.ps1 invokes cl.exe at this stage and returns a nonzero result.
- SDK download/installation, SDK root discovery, preflight API token checks, and MSVC environment initialization are not the failure indicated by this report.
- Remaining unknown: the first actual C++ compiler or linker diagnostic. Retrieve native-build.stderr.log (445 B) first; if it does not include the diagnostic, inspect native-build.stdout.log (3.2 KB).
- R01.10 remains 🔄. Do not change source code until the compiler/linker diagnostic identifies the failing translation unit, symbol, include, or library.

## 2026-12-17 · R01.10 compiler exit-code evidence update

- User supplied the content of native-build.stderr.log: "MSVC native bridge compile/link failed: 2", raised by sdk/build.ps1 at line 66 when $LASTEXITCODE was nonzero.
- Together with failure-details.txt, this confirms the official SDK compile_and_link stage was reached and cl.exe returned exit code 2; MSVC environment initialization returned 0.
- The stderr excerpt is only the wrapper's PowerShell exception. It does not contain the compiler's first C/C++ diagnostic, so it does not identify the actual source-level or linker cause.
- Next required evidence: native-build.stdout.log. The direct CircleCI artifact URL was attempted via the available web reader but is not accessible to this session. Do not infer a cause from exit code 2 alone.
- R01.10 remains 🔄; no source patch or pass status.


## 2026-12-18 · R01.10 C2039 compile error — targeted source correction

- Root cause confirmed by the user's actual MSVC output: sdk/bridge.cpp lines 568 and 863 called Batch::enumerationComplete(), which does not exist.
- The declared API is Batch::enumeration_complete() in sdk/traffic.hpp:170. sdk/bridge.cpp line 819 already uses the correct spelling.
- Fixed only the two incorrect call sites. No compatibility alias or redundant struct member was added; no traffic enumeration behavior was changed.
- Existing portable traffic batch tests exercise enumeration_complete() across successful, partial, duplicate, invalid, overflow, and protocol-error scenarios.
- Pending verification: portable traffic tests and exact-commit CircleCI Windows official SDK compile/link. R01.10 remains 🔄 until the native executable and SHA-256 evidence are produced; live MSFS runtime acceptance remains separate.


## 2026-12-18 · R01.10 Windows acceptance trigger correction

- Source fix commit: 34420b4b1eb6a4162b409b6a63aa1c13e460a150.
- CircleCI config requires [windows-test] in the commit subject to schedule windows-acceptance. The source fix commit omitted it; the initial commit status therefore showed only linux-dotnet and linux-sdk pending.
- A documentation-only follow-up with [windows-test] in its subject is being committed to main to trigger the official Windows SDK compile/link on the corrected source tree. This does not change the code fix or mark it accepted.


## 2026-12-18 · R01.10 官方 MSFS 2024 SDK Bridge 原生编译验收通过

- 源码修复提交：`34420b4b1eb6a4162b409b6a63aa1c13e460a150`。将 `sdk/bridge.cpp` 两处不存在的 `Batch::enumerationComplete()` 调用改为已声明的 `Batch::enumeration_complete()`；未改变数据布局、SimConnect API、枚举语义或超时逻辑。
- 精确验收提交：`06727c7a8245ce327d49ff181f2e4723ee107086`（main）。CircleCI 三项状态均为 success：`linux-sdk`、`linux-dotnet`、`windows-acceptance`。
- Windows Acceptance 工作流确实执行 `Build native Bridge against official MSFS 2024 SDK`：从微软官方 SDK manifest 下载 Core 安装包、验证 MSI Authenticode 签名、安装官方 SDK、初始化 MSVC x64，再运行 `sdk/build.ps1` 编译/链接 `sdk/bridge.cpp`。
- 构建脚本成功路径还会验证 `sdk/out/ci-native/YunjiSimConnect.exe` 存在、计算 SHA-256，并写入 `build-report.json`；脚本只有完成这些检查后才返回成功。Windows job 成功，因此官方 SDK 原生编译/链接子任务通过。CircleCI artifact 内容未能由当前 GitHub 读取器直接打开，故本记录不抄录或猜测具体 SHA-256 字符串。
- 真实 MSFS 2024 运行时验证仍为未运行：SimConnect 连接/重连、CommBus 真实事件收发、Coherent `GET_METAR_BY_IDENT` provider 的实际调用参数与返回 schema 均需在运行中的 MSFS 2024 中验证。不得用 CI、fixture 或合成数据代替。
- R01.10 整体保持 🔄，本次只关闭其官方 SDK 原生编译/链接子门槛，不完成整个模块，不更改产品复选框。
- 正式统计保持：44 个模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 个追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。机场设施/地景实机映射仍为 0/270，正式全国原创频率主表仍未填充。
- 下一项原清单工作：在真实 MSFS 2024 会话中验证 Bridge 连接、SimConnect 遥测、CommBus 消息链路和 Coherent METAR provider；实机环境不可用时保持待验，不虚报完成。


## 2026-12-18 · V2 阶段三 · MOD-01 / R01.10 · Bridge 进程监督与自动恢复

- 新增 `ILiveAirportBridgeSession`，由 `LiveAirportBridgeHost` 实现；新增 `LiveAirportBridgeSupervisor` 负责单个 Bridge 子进程会话的生命周期监督。
- 子进程意外退出或 Host 创建/启动失败时，自动按 1、2、5、10、30、60 秒退避重试；每次调用工厂都必须创建新的 Host/Bridge 会话和进程实例 ID。
- 重连前先从 `CurrentSession` 移除并释放旧会话；重连间隙 telemetry、weather、traffic、METAR 均不可见，禁止旧进程缓存跨代复用。取消 supervisor 后停止重试，只结束其拥有的 Bridge 子进程，不关闭 MSFS。
- `telemetry_stale` 不直接触发重启，避免把可恢复的采样停顿变成无谓进程循环；Host 继续按单调时钟拒绝过期样本。
- 新增 `LiveAirportBridgeSupervisorTests`，覆盖意外退出重启、旧遥测隔离、工厂启动异常重试、退避期间取消及非法重试计划；加入 CircleCI Windows Acceptance 回归入口。
- 这是 R01.10 的进程级恢复实现和离线状态机验收，不代表真实 MSFS 断线重连已通过。桌面 Host 尚需集成该 supervisor；真实 SimConnect 重连、CommBus 实际收发和 Coherent provider 参数/返回仍待 MSFS 2024 实机验证。
- 不修改 44 模块 / 140 追踪项统计，不改变产品完成标记；MOD-01 / R01.10 仍为 🔄。


## 2026-12-18 · V2 阶段三 · MOD-01 / R01.10 · Windows 免安装 Bridge 诊断包（本提交待 CI）

- 上一代码提交 1992f7e13b03b3678f779858529a827a0f8734af 的 CircleCI Linux SDK、Linux .NET、Windows Acceptance 现已全部 success。
- 新增 Windows x64 自包含诊断包构建脚本：先校验官方 SDK native build report 与 Bridge SHA-256，再发布 .NET 8 self-contained win-x64 程序，将 Bridge、机场目录、映射账本、启动脚本和 manifest 组合为 ZIP。
- 包内启动入口运行 packaged executable 的 bridge-monitor --help 做冒烟验证；ZIP 生成后再次检查关键条目。
- CircleCI Windows Acceptance 增加包构建及 bridge-monitor-win-x64 artifact 上传。该验证结果需以本提交精确 commit 的 CI 为准。
- CI 不运行真实 MSFS；不将打包成功误记为 SimConnect/CommBus/Coherent provider 实机通过。
- R01.10 保持开发中；44 模块 / 140 追踪项统计和产品完成勾选不变。


## 2026-12-18 · V2 阶段三 · MOD-01 / R01.10 · Windows 打包诊断加固（本提交待 CI）

- 上一提交 Windows Acceptance 失败；CircleCI 页面日志当前不可读取，失败原因尚未确认，不推测为 SDK 或源码问题。
- 自包含 .NET 8 发布改为多文件布局，保留无需安装 .NET Runtime 的要求。
- 增加发布文件清单验证，覆盖 apphost、托管程序集、runtime config/deps、CoreCLR、hostfxr、hostpolicy 及机场目录和映射账本。
- ZIP 创建改用 System.IO.Compression.ZipFile，压缩后检查所有必要文件。
- 增加分阶段日志、package-report.json、package-failure-details.txt、package-transcript.log；Windows job teardown 保存完整 sdk/out/ci-native 诊断 artifact。
- Linux SDK / Linux .NET / Windows Acceptance 的新提交状态以精确 commit CI 为准；R01.10 继续保持开发中，不得标记实机完成。
- 不更改 44 模块 / 140 追踪项统计与产品完成勾选。


## 2026-12-18 · R01.10 Windows Bridge 诊断包 CI 验收通过

- 精确提交：`e2819b916f8a51f10d4d7ad193d338205ffceca0`（main）。
- CircleCI 三项状态全部 success：Linux SDK、Linux .NET、Windows Acceptance。
- Windows Acceptance 已执行官方 MSFS 2024 SDK Bridge 编译/链接和自包含 .NET 8 多文件诊断包构建。脚本校验 Bridge SHA-256 与官方 build-report 一致、运行时文件及机场数据齐全、打包后的 monitor help 可执行、ZIP 关键条目完整。
- CI artifacts：`bridge-monitor-win-x64` 与 `bridge-monitor-package-diagnostics`。artifact 本体尚未下载审查，因此不记录具体 SHA-256。
- 这不代表 MSFS 2024 实机验收。SimConnect 连接/遥测、暂停/加载期间 stale、Bridge 实机恢复、CommBus 真实收发、Coherent `GET_METAR_BY_IDENT` provider 实际调用与返回仍待实机。
- GitHub Actions 辅助运行没有可读取的步骤/日志，不用它替代 CircleCI 精确验收。
- MOD-01 / R01.10 继续 🔄；正式统计仍为 44 模块：0 完成、9 开发中、1 待处理、34 未开始；140 追踪项：0 完成、30 开发中、1 待处理、109 未开始。产品完成复选框不变。
- 下一项原清单工作：从 CircleCI 下载诊断 ZIP，在真实 MSFS 2024 任意用户自选航线中运行，取得 JSONL 报告；再完成 CommBus 与 Coherent provider 实机核验。


## 2026-12-18 · MOD-01 / R01.10 · Bridge 运行报告离线核对
新增只读工具 `python3 tools/review_bridge_report.py <报告路径>`。按 BridgeMonitorCli 的 JSONL 核对连接状态、进程归属、遥测来源、代次与序号、经纬度范围和结束摘要。读取报告无需联网，无需上传到 GitHub。工具仅用于开发核验，不随用户安装程序交付。
本地 Python 3.12 合成样本测试 8/8 通过，开发提交 [7b6b5a0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7b6b5a0b32b73608ade8a19268e4c98d523da90d) 的 [CircleCI](https://app.circleci.com/workflow/ae865b7b-5c34-49ef-93d4-7346d0377d8a) linux-dotnet、linux-sdk 均通过，未触发 Windows 验收。另以 20,000 帧合成输入核对计数通过。[GitHub Actions #437](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50143794089) 显示失败，步骤为空，日志 404，原因未确认。无新增实机证据。MOD-01 / R01.10 保持 🔄。44 模块和 140 项按 ☑️ / 🔄 / ⚠️ / ☐ 分别为 0/9/1/34 和 0/30/1/109。
下一步按方案 B 保留实测。取得真实自选飞行报告后先核对文件，再复核暂停、加载与重启场景，以及 CommBus 和 Coherent METAR 实际收发。离线核对不能证明数据真实性、暂停原因或恢复质量。详见 [测试说明](TESTING.md)。


<a id="r0110-evidence-timeout"></a>
## 2026-12-18 · MOD-01 / R01.10 · 许可审核异步等待与取消
OperationalClearanceGate 增加独立的 evidenceLookupTimeout，默认 5 秒，可配置 1 毫秒至 1 分钟。超时拒绝本次审核，沿用 EvidenceProviderFailure，不发许可、不复用迟到快照。调用方取消优先，AtcSession 记录取消事件。后续申请重新取证。证据新鲜度仍单独核对。
当前 🔄 MOD-01 / R01.10。[d91e86e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d91e86e9ca895644be32f6e06d5cfccc32f4369b) 的 [CircleCI](https://app.circleci.com/workflow/513a286d-7122-45cc-967e-8db1fc7c50ca) linux-dotnet（含 Core 回归）与 linux-sdk 均通过。本次未触发 CircleCI Windows 验收。[GitHub Actions](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50144837157) 辅助构建失败，无步骤且日志 404，原因未确认。44 模块、140 项按完成/开发中/待处理/未开始仍为 0/9/1/34、0/30/1/109。方案 B 继续后置真实连接、暂停、恢复、CommBus 和机场气象验证。下一步仍需验证生产证据接口及实机飞行报告，禁止用离线结果替代。

<a id="r0110-gap"></a>
## 2026-12-18 · MOD-01 / R01.10 · 遥测中断后的旧观测隔离

🔄 已修改 Host 的交通与机场天气接收逻辑。遥测超时或 Bridge 明示失效时清除旧观测，恢复后核对交通引用的遥测序号。新增 5 个[管道回归场景](TESTING.md#r0110-gap-tests)，本地 Linux 全量 723/723 通过。实机验收后置。生产证据接口仍待验证。44 个模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34。140 个追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。

[412122b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/412122b73fee3a158a2fc7b74f4a4b8fc33bbae5) 的 [CircleCI](https://app.circleci.com/workflow/04aa6064-92d7-4ca8-b819-0d2db3e1b22e) 两项 Linux 检查通过，Windows 验收失败。[Actions #439](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50147841516) 两项失败，步骤为空，日志返回 404。未取得失败步骤，不推定根因。对比确认 1725045 把工程诊断打包脚本和 Windows 打包步骤恢复到了 a1f600f 的旧版。本轮恢复 e2819b9 已通过的多文件打包与失败诊断，保留后续 Linux 测试。

[b8fec97](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b8fec97741b89f5390c2f778122270347057523d) 的 [CircleCI 复验](https://app.circleci.com/workflow/e086ae21-7ccb-4884-856e-6f8fb1ecb67f) 中，linux-dotnet、linux-sdk、windows-acceptance 均通过。该提交保留 412122b 的全部源码和测试。Windows 覆盖离线回归、官方 SDK 原生构建及工程诊断包打包。未运行真实 MSFS 2024。[GitHub Actions #440](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50149358646) 两个辅助作业失败，未返回步骤，日志 404，原因未明。

## 2026-12-18 · MOD-01 / R01.10 · 诊断观测同次读取

Bridge 诊断命令每轮在 Host 的同一把锁下读取连接、自机遥测、环境天气、交通和 METAR，按同一时刻检查各自有效期。不再因采集线程碰上暂停、恢复或重载，把不同读取轮次的数据写成一组。观测本身可以有不同采样时间，不证明来源真实性或运行适用性，不进入生产放行。 MOD-01 / R01.10 保持 🔄，44 模块和 140 追踪项不改勾选。

[代码提交 f73c9ee](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f73c9ee265d8a0a38c03b4b2cad8c473a5543299) 的 [CircleCI](https://app.circleci.com/workflow/152d17dd-3e82-426d-9bd3-5073aa80e033) 已结束，`linux-sdk`、`linux-dotnet`、`windows-acceptance` 均为 success。Windows 验证包括离线回归、官方 SDK 构建和工程诊断打包。未运行 MSFS 2024，不增加产品验收勾选。


## 2026-12-22 · MOD-01 / R01.10 · Bridge 运行报告暂停、恢复与代次证据复核

- 只读工具 `tools/review_bridge_report.py` 现在校验每帧遥测的 `paused`（布尔或空值）与 `simRate`（有限非负数值或空值），字段缺失或类型错误时拒绝该报告。
- 输出新增暂停帧、运行帧、暂停未知帧、按 Bridge 进程计算的暂停切换次数、先暂停后恢复观察标记和代次递增次数。暂停状态按进程隔离，避免把进程重启误判为跨进程暂停恢复。
- `liveAcceptance` 仍为 `not_assessed`；本轮只加强报告结构核对，不提供真实 SimConnect、暂停/加载语义、旧数据失效、CommBus、Coherent METAR 或生产许可证据。
- 本地 Python 回归 11/11 通过；本地 Linux Release Core 基线 724/724 通过。代码提交 [8ec2df7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/8ec2df7e790d7e262e2228ee031cb3aaa1f397e3) 的 [CircleCI](https://app.circleci.com/workflow/6a6898f6-a579-410e-b81e-ed93f8672043) `linux-dotnet` 与 `linux-sdk` 均通过；未触发 Windows 验收。
- R01.10 / MOD-01 保持 🔄；44 模块仍为 0/9/1/34，140 追踪项仍为 0/30/1/109，未添加或修改任何产品勾选。


## 2026-12-22 · MOD-01 / R01.04 · 多航空器会话管理与隔离

- 用户授权在 R01.10 等待真实 MSFS 2024 报告期间，先推进同属 MOD-01 的 R01.04 多机会话管理。
- 新增 `AtcSessionManager` 及查询/路由结果模型。注册使用宿主提供的稳定飞行/航空器键，重复键、重复登记同一会话、呼号不一致、呼号冲突、未知呼号、同呼号多机和重复事件均不会修改无关会话。
- 直接按稳定键路由是权威路径；按呼号路由仅在唯一匹配时生效。同呼号多机返回 `AmbiguousCallsign` 和匹配键列表，由宿主选择或要求明确身份。
- 可选事件 ID 使用有界内存缓存（每个管理器最近 4096 个），重复事件不重复处理，冲突事件 ID 拒绝；缓存不持久化，不能替代 Host 的持久化幂等机制。
- 本地新增 9 项 `AtcSessionManagerTests`，全量 Release Core 733/733、Python 报告核对 11/11 通过。代码提交 [0b91de5](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/0b91de58dda9ec775e4296c4f2f963afbc215c4b) 的 [CircleCI](https://app.circleci.com/workflow/6f298bfd-def3-4d22-9ae0-8d7350b92fa5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 定向回归过滤器包含并通过新测试类。未运行真实 MSFS 2024。
- 这仍是离线 Core 子任务。桌面 Host/UI 多会话路由、会话生命周期界面、持久化事件去重和真实多机模拟器使用均未完成；R01.04 / MOD-01 保持 🔄，44 模块与 140 追踪项勾选不变。


## 2026-12-22 · MOD-01 / R01.04 · Host 会话工作区与 WPF 离线预览

- `AtcSessionManager.GetSessionSummaries()` 返回按稳定键排序的不可变 `AtcSessionSummary`，包含呼号、席位、阶段、交接/复诵状态、通话数、最近管制回复及事件数。
- 新项目 `ChineseAiAtc.Host.Core` 提供 `HostSessionWorkspace`，封装添加/移除离线航空器、按稳定键或呼号发送通话以及 UI 可绑定的摘要集合。无效呼号、未知呼号、无效初始席位和重复键均不会替换已有会话。
- 新 WPF 项目 `ChineseAiAtc.Host` 提供离线开发预览：可手动添加航空器会话、选择会话、发送通话、显示回复和歧义匹配键。窗口明确标注尚未连接 MSFS 2024，未实现模拟器数据源。
- 本地验证：Core 734/734、Host 工作区 6/6、Python 报告核对 11/11 通过；WPF Host Release 构建 0 警告、0 错误。WPF 窗口运行行为未在当前环境人工验证。
- `.circleci/config.yml` 增加 Linux Host 工作区测试、Windows Host 构建与 Host 工作区测试。代码提交 [9a196b5](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9a196b56ae194e8f154220e099025bd04214c0fa) 的 [CircleCI](https://app.circleci.com/workflow/b769bc69-3b78-4b52-bbe8-c0fab972aae7) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 工作区测试。未运行真实 MSFS 2024。
- 该界面是开发预览，未接入 MSFS 2024 Bridge，也未实现真实航空器/交通自动建会话、飞行阶段、复诵、转频和许可的完整 Host 操作；R01.04 与 MOD-41 保持未勾选。44 模块和 140 追踪项统计不变。


## 2026-12-22 · MOD-01 / R01.04 · Bridge 本机呼号与 Host 自动会话

- Bridge 在必要遥测注册之外增加独立可选的 `ATC ID` STRING32 周期请求；读取值以 `telemetry.callsign` 输出，未取得或重置后为 `null`。该请求失败只报告 `user_callsign_unavailable`，不阻止必要遥测。无实机验证。
- Host.Core 新增 `BridgeTelemetryIdentity`：从遥测 JSON 中读取 1–32 个可打印 ASCII 字符的有效呼号，拒绝空值、占位呼号、超长和非法字符。
- 新增 `BridgeUserAircraftSessionTracker`：使用保留键 `sim:user` 创建/替换本机会话；呼号归一化后相同不重置历史，呼号变化会移除旧会话并创建新会话；不接管、也不清理既有外部 `sim:user` 会话。
- WPF Host 新增实验性 Bridge 连接面板：手动选择 `YunjiSimConnect.exe` 和本机初始席位，加载随程序发布的机场目录/映射账本，启动 `LiveAirportBridgeSupervisor`，读取有效遥测并自动创建本机会话，断开或窗口关闭时清理自身子进程与会话。
- 该阶段尚不自动导入交通目标；本机初始席位手动选择；会话状态尚未由遥测持续更新；WPF 运行行为和真实 MSFS 2024 呼号读取未实测。同日后续已新增进程内 `flightSequence` 并隔离同呼号重载，见下一节。
- 本地 Core 734/734、Host 工作区 14/14、Python 报告核对 11/11 通过，WPF Host 构建 0 警告。代码提交 [75746c0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/75746c089599f0a498331c37385ac15268a6bb2b) 的 [CircleCI](https://app.circleci.com/workflow/8006f7d0-b68e-40e1-b3e9-d10bfb9929f3) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已编译官方 SDK Bridge、构建 WPF Host 并运行 Host 工作区测试。未运行真实 MSFS 2024。
- R01.04 / MOD-01 保持 🔄，44 模块与 140 追踪项统计不变。


## 2026-12-22 · MOD-01 / R01.04 · 本机飞行序列与同呼号重载隔离

- Bridge 遥测增加进程内 `flightSequence`：初值 1，`FlightLoaded` 或机型标题变化时递增；同一进程内暂停、恢复、定位和遥测 stale 不递增；进程重启后从 1 重新开始。
- Host 的 `BridgeTelemetryIdentity.TryReadFlightSequence` 只接受正整数字段。`BridgeUserAircraftSessionTracker` 要求有效的 `flightSequence`；序列变化会清空跟踪器拥有的 `sim:user` 会话，新呼号到达后再创建新会话，同呼号也不沿用旧历史。Bridge 进程变化仍由 Host 调用 `Clear`。
- 新增 4 项 Host 测试覆盖飞行序列解析、同呼号新序列替换、新序列缺呼号时先清理后恢复，以及缺少序列时忽略；Host 工作区测试共 18 项。
- 本地 Core 734/734、Host 18/18、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告。代码提交 [7f88329](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7f88329f70535de8e0ce75101a5ddda7783cfb30) 的 [CircleCI](https://app.circleci.com/workflow/4060cc49-723b-4c87-bc6d-025bb253cc90) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已编译官方 SDK Bridge、构建 WPF Host 并运行 Host 工作区测试。未运行真实 MSFS 2024。
- 跨 Bridge 进程的持久飞行身份、交通目标稳定身份、席位推断、遥测状态写入会话和 MSFS 2024 实机验证仍未完成；R01.04 / MOD-01 保持 🔄，44 模块与 140 追踪项勾选不变。


## 2026-12-22 · MOD-01 / R01.04 · 交通目标稳定 Token 与缺席清理

- `sdk/traffic.hpp` 新增 `IdentityRegistry`：以 SimConnect 对象 ID 加上 ATC ID、航司、航班号、机型标题连续性分配进程内 token；身份字段变化会分配新 token；完整交通枚举会退休未出现目标的 token，不完整枚举不会推断缺席；飞行/机型变化重置映射，token 计数在同一进程内不复用。
- Bridge 的 `trafficTarget` 输出新增正整数 `trafficToken`，在请求开始时开始观察、完整枚举结束时按结果退休目标；暂停、恢复、定位和遥测 stale 不重置交通 token 注册表。
- Host.Core 解析并校验 `trafficToken`，要求正整数且同一交通批次内唯一；`BridgeTrafficTarget` 模型已携带该值。
- 本地新增 portable 交通身份测试（多目标、同呼号、身份变化、完整/不完整缺席、重置后不复用）以及 Host 重复 token 拒绝测试。Core 735/735、Host 18/18、Python 报告核对 11/11 通过，WPF Host Release 构建 0 警告。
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

## 2026-12-28 · 2-2 复审：身份绑定与许可话术审计

- [`bbe49a9`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/bbe49a999befe3b6e79f5e6a0cf1fc74eeb190ec)：修复 R01.04 待复诵指令与当前飞机身份绑定。Core 拒绝未知及跨飞机呼号，规范化同一呼号允许；V2 在变更交接前验证，Host preview 入口随 Core 得到保护。使用现有接口，不另建控制器。
- [CI #83](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52176398294) Linux / Windows 均 success，Linux Core 1682/1682、Host.Core 365/365、Python 11/11；Windows 定向回归、官方 SDK Bridge 编译链接及包生成成功（`LIVE_MSFS_VALIDATION=NOT_RUN`）。
- [`0e512ee`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/0e512ee30bd468253221aa8356f2aef7fabe359f)：独立授权成功后记录精确话术和绑定的审批/运行证据，schema v4 并保留旧版读取；补充结构拒绝与持久化回归。CI #84 Linux/Windows 均 success，Linux Core 1685/1685、Host.Core 365/365、Python 11/11，Windows WPF 0 警告 0 错误、Host.Core 365/365、定向回归通过、官方 SDK Bridge 编译链接及打包成功（LIVE_MSFS_VALIDATION=NOT_RUN）。
- 生产批准源、真实 Host 会话数据、COM/TTS/MSFS 运行时仍未接完整；离线审核文件不能作为真实审批依据。R01.04 和 2-2 维持进行中，2-3 暂停；统计 44 模块 17/26/1/0、140 追踪项 71/67/1/1、电脑验证 3/20、完整产品验收 0/44 不变。

## 2026-12-28 · 2-2 Host 许可授权正式会话入口（离线验收）

- 代码 [`9702a73`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9702a73cfa6375e0fcfcc45bde7eab2bd0e85fa0)。新运行时将受信任候选字段、运行证据、独立审批三源显式区分；Host 工作区的创建/恢复会话注入运行门和独立审批，主窗口发送路径调用当前会话生成入口；原始通话日志重解析、会话对象与最新回复匹配、候选精确绑定及异步存活校验。
- 无可信来源、拒绝、失效仍不给许可；成功时显示已生成话术，不进语音或设备队列，避免旧等待回复与授权文本同时播出。离线 JSON 审核永远不进入本链。
- CI #85 Linux/Windows 均 success，Linux Core 1685/1685、Host.Core 374/374、Python 11/11；Windows Host.Core 374/374、WPF 0 警告 0 错误、官方 SDK Bridge 编译链接及打包通过（LIVE_MSFS_VALIDATION=NOT_RUN）。当前桌面默认未配置可信源，真实机场、地面路径、跑道/交通/气象/电台实时证据与独立审批须接入，不代表生产许可或设备操作已可用。
- R01.04、2-2 维持 🔄，2-3 暂停；统计和 PC 验证不变。


## 2026-12-28 · 2-2 生产确定性许可审批源

- 新增生产实现 `DeterministicAtcPhraseologyClearanceAuthority`：构造 UTC 时钟/审批 ID 生成器/审批有效期（默认5秒，上限1分钟）/证据上限（默认5秒，上限90分钟），只对完整、同一不可变请求返回 `AtcPhraseologyApprovalDecision`，否则安全返回 `null`。校验覆盖审核与证据 ID、UTC 时效、请求/证据/提案/会话上下文一致性、四类许可场景与席位阶段、字段完整且场景互斥、路线/跑道一致、可选路线解析验证和审批 ID；无缓存、无重放、无静态可变状态。
- 默认不安装；未改 `AtcSession` 正式入口、接口、Host 工厂、默认主窗口链、2-3、UI、COM/TTS/MSFS 或统计。仅显式注入后才会参与正式审批消费。
- 新增独立 Core 测试类，18 项执行（15 个方法）。本地 Core **1720/1720**、Host.Core **384/384**、Python **11/11**、WPF Host Release **0 警告 0 错误**。GitHub Actions [CI #88](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52254566680) Linux job `161593499417`、Windows job `161593499035` 均 **success**；Windows `LIVE_MSFS_VALIDATION=NOT_RUN`。
- 状态口径不变：2-2 仍 🔄，2-3 暂停；没有真实频率、PC/MSFS/COM 验证或统计变化。

## 2026-12-28 · 2-3 实现补记（待主控审查，不变更统计或完成状态）

- 基线 `b0c4cb2` 后，功能 `2d7ecc0` + 补强 `8a7b5b0`：默认 MainWindow 使用实际本地机场/映射/频率/空域文件与只读 Bridge 快照显式组合生产来源、运行门和确定性审批源；同一 workspace 延迟一次挂载并统一既有与后续会话。缺必要文件为 RuntimeUnavailable，缺可信现场证据不产生许可。
- 正式请求→审核→审批→许可文字→同会话待复诵→正确/纠正/缺失复诵闭环；场景、滑行道/等待点、跑道及已有可表达数值字段受保护，证据/审批过期、会话/阶段/计划/选择变化或既有待复诵/移交阻止新签发，禁止重复或矛盾授权文本。无 COM、真实语音/音频、V2 移交或 MSFS 执行。
- 最终 [CI #90](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52266861329) 双作业 success：Linux Core 1720/1720、Host.Core 389/389、Python 11/11；Windows Host.Core 389/389、WPF Release 0 警告 0 错误。塔台席位使用合成会话夹具，不是实际交接；默认生产环境仍缺经核验映射/地面、设施、明确气象及交通信任策略等许可所需来源。
- 44 模块、140 追踪项、PC 验证和完整产品验收统计保持原值；2-2、2-3 不改成完成状态，等待主控审查，不进入 2-4。

## 2026-12-28 · 2-4 实现补记（等待主控审查，不变更统计或勾选状态）

- 依主控授权从 `3a45ca4` 开始 2-4，2-3 已经过主控审查而本卡没有重做 2-3；历史条目不改完成口径。功能 `8fdd6e8`、补强 `f673b84`、回归 `2fe3a6e`、时序补强 `c78d2b5`（均含 [windows-test]）。MainWindow 默认组合无真实控制器的 HostRadioHandoffWorkspace，缺证据或真实来源明确不可用。
- 离线场景链路：当前计划和可信航段→经验证 RealAtcRouteResolver/FrequencyPlan→V2 SetRoute/CenterBoundaryV2→一次话术→同一会话 V2 复诵→独立可用性及两阶段无线电回执/结算验证→确认席位/段推进；旧主许可链与 V2 互斥，AI 候选不可授权。主会话无待复诵/播报是 Begin 的硬门；连接、身份、计划、阶段、段/席位或证据变化即撤销。
- 最终 [CI #94](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52286217399)（代码 `c78d2b5`）：Linux acceptance（job `161698246352`）success，Core 1720/1720、Host.Core 400/400、Python 11/11（均零失败）；Windows acceptance（job `161698245735`）success，Host.Core 400/400、WPF Host Release 0 Warning(s)/0 Error(s)、既有 Core 定向回归及官方 SDK Bridge 编译/链接/打包成功。Windows 既有组合测试组的 1 skipped 不等于 Linux 全量结果。 十一项新增回归（含北京—济南—上海逻辑全链 9 次移交及实际 2-3 已授权待复诵互斥）。生产默认未注入真实 V2 控制器、独立结算和可信当前航段/可用性来源，移交不可用；当前只做中文文字复诵及自动转频模式的离线协议验证。2-1 的经校验逻辑管制段不是地理航点/实际区调边界；同一航链的重新放行与已飞前缀受保护，缺少已审核的改航链不猜测。所有频率仍为项目自有频点、非真实 AIP。无 COM、TTS/音频、MSFS 运行、地图开发或 PC 验证；LIVE_MSFS_VALIDATION=NOT_RUN。
- 44 模块、140 追踪项、PC 验证及完整产品验收统计原值不变；不把 2-2、2-3、2-4 标为完成，不做 2-5，等待主控审查。
### PC-01 大陆候选身份核验后续（2026-12-30）

已有电脑扫描完成 74/74 全局清单包、84271 条记录和 528/528 候选设施查询。已新增独立来源身份核验代码和回归；离线审计确认首批参考 13 条中 9 条满足条件、4 条冲突待审。正式映射账本仍保留原状态，CI 与真实文件 CLI 执行尚待验收，PC-01 不标记完成；不影响 PC-22 已通过记录。


### PC-01 真实离线账本后续（2026-12-30）

独立 CLI 发布和实际导入成功；9/270 机场设施身份核验，261 待处理，0 视觉地景核验。账本回读/Schema/重复导入/篡改拒绝通过，独立账本保留给用户，内置基线不变。CI #121 Linux/Windows success（Core 1874/1874、Host.Core 496/496、WPF 0 警告 0 错误）。PC-01 未最终通过，电脑验证保持 4/22。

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

### 2026-12-31 · PC-01 / PC-04 / PC-05 开源机场设施复用（待 CI）

正常使用移除映射账本依赖，LocalTC 设施筛选与共享缓存已接入；物理机场识别与原创席位授权分离。历史库/扫描工具不删除，既有验证口径及完成数量不变；本批编译、自动测试、实机地图分别等待对应证据。后续管制台手动申请按钮与 StormATC MIT 代码复用为独立批次。


### 2026-12-31 · 通话快捷申请与本机身份修复

管制台新增 8 个明确的用户申请按钮；统一绑定 sim:user、现有 SubmitMessageAsync/HostDialogueWorkspace，按当前席位和飞行条件走既有真实审批，未通过不能发许可。修复本机许可判断只认航空公司航班呼号的问题，允许精确匹配注册号（例如 N7378B），不同身份或无效遥测仍拒绝。未新增实机通过计数。

### 2026-12-31 · 导航兼容与主动下降预告第一批（待 CI）

生产入口 MainWindow 实时本机遥测已接 OFP 明确 TOD 预计时长提醒与统一语音队列；计划起降跑道通过按需 Bridge 设施回包比对，游戏进近仅摘要。无手工扫描/账本依赖；未知 AIRAC/FMS、航点与完整程序不冒充通过。自动下降许可/着陆许可及跨版本真实航点匹配尚未实现，不增加任何 PC/实机验收。

### 2026-12-31 · 主动下降授权链

开发：绑定 TOD、区调航段、计划版本、可信下降通道证据的独立审核与中文许可、带下降方向的复诵，以及实时入口与去重。默认生产环境仍缺下降通道地形/程序最低高度及交通独立证据提供者；真实下降许可未完成。禁止用预告、OFP 计划值或普通当前高度交通线性投影代替安全证据。实机验收状态不变。

### 2027-01-01 · 主动下降可信来源与交通包络续接（待全量 CI）

恢复未推送的 `181aff8` 和前一窗口的交通包络修改。新增可显式登记经独立审核的下降通道生产者，计划完整指纹、区调航段、进入位置、审核有效期及证据引用绑定；使用当前 Bridge 完整交通高度包络独立审核，而非信任来源自述的交通状态。默认桌面仍缺真实经审核地形/程序通道数据和已批准交通策略，未开启自动下降许可，不冒充实机完成。新增/扩充 C# 回归待全量 CI；本地无 .NET SDK，Python 两套 17 项通过、diff 检查通过。既有 44 模块、140 追踪项、PC 与完整产品验收统计不变。


### 2027-01-01 · 手动计划实时身份衔接（C# 全量 CI 待验）

已实现可选起降 ICAO 查询码、当前飞行唯一已观察设施线索补全、按实际回包与用户选择项目机场核对、已有实时对供手动导航/航线材料/广播使用。新旧址、重复、缺端、失联或换代次不猜测，未改变许可与频率规则。未知远端机场无查询码不能保证匹配，现行许可需活动计划包含完整 ICAO；仍缺真实 MSFS 验收，不更新模块/PC 通过数量。
