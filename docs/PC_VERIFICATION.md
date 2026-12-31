## 2026-12-30 · PC-17 在线更新发布闭环（待 CI 和实机验证）

- 修复构建始终使用 0.1.0、仅 Actions ZIP 未上传更新清单/发布 Release 的缺口：CI 统一递增版本，双平台通过后上传已校验 ZIP 与 feed，draft 回读验证后发布 latest；陈旧提交不发布。
- 更新器新增包内版本/文件哈希校验、大小和路径保护、覆盖前备份、失败回滚，不全局结束 Bridge 进程；Windows 临时目录脚本测试覆盖正常替换和人为注入复制失败后恢复，设置保留。
- 未修改机场、登录授权、主窗口布局、SDK 和业务功能。不创建分支。真实旧版到新版升级和 MSFS 实机回归未验证，PC-17 与 PC-01 不提前打勾；旧更新器首次升级无新回滚保护。

## 2026-12-30 · PC-01 实机回归故障（12c9922，待修复包复测）

- 实机截图确认登录及一键连接通过，本机呼号 N7378B；附近查询找到了 ZSSS，但 by-ident 连续出现 WPF 跨线程访问异常，当前机场未识别。此为客户端回归，不是跑道/地景缺失或账本不足。
- 对照曾验证 ZSSS 成功的 `5023b03`，后续 MainWindow 修改覆盖了两处生产接线：Bridge 路径改由异步线程读取 WPF 文本框、运行时结果只记日志不更新当前机场工作区。恢复使用已解析的不可变路径、结果发布、当前遥测身份/代次/飞行序列检查、重连和飞行切换失效，以及 ICAO+中文机场名显示；禁止未来将 UI 路径回调传给设施源。保留登录、原有功能和 SDK 连接改动。
- 新增异步 nearby→by-ident 测试夹具（ZSSS、ZXZ47），不要求用户扫描，不改账本，不降低 270/270 完整验收口径；当前只判登录与 Bridge 连接已实测通过，机场识别修复待 CI 与实机验证。

## 2026-12-30 · PC-01 实时识别第二次复测

- 4395323 统一包连接成功，截图记录 ZXZ47 周边设施冲突，当前机场未识别；不视为 PC-01 通过。基于此前上传的 inventory/airport-summary 修复非项目五位设施干扰和唯一城市简称识别，不要求重新扫描。不改变历史核验计数、完整验收标准；待新版 CI 和实机复测。

## 2026-12-30 · PC-01 实机连接成功，机场运行时协议缺陷修复（待复测）

- 用户截图（统一包 2230279）：MSFS 2024 一键连接成功、本机呼号 N7378B、电台已读取；PC-01 失败为 `protocol-mismatch: Unexpected Bridge facility message type 'connection'`；不能据此判定无 SDK 环境或 PC-01 整项通过。
- 对照原生 Bridge 输出和此前用户保存的 ZBAA 设施证据，修复连接确认行、Nearby 缺名称/跑道时自动按需查询设施、原生 name64/parkingSpots 字段解析、实时识别结果发布到当前机场工作区及主界面。新用户不需要扫描或导入账本即可尝试识别；只加载现有项目原创频率，拒绝冲突、不完整设施，不新增持久映射。
- 新增真实协议形状的回归夹具（ZBAA 名称与字段来自实机证据），覆盖无账本识别、显示状态、高空/过期/重置及异常协议；本地无 .NET/Windows 环境，等待 CI 与新版 Windows 实机复测。此前 171/270 设施核验与 6/22 电脑验证记录保持，270/270 验收标准不变，PC-01 不打钩。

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

## 2026-12-30 · PC-01 第二批：别名短名发现、自动化工具与动态识别架构（专项离线批，未通过）

- 新增有效映射 **0**，剩余 **99**（171/270 保留不重复验证）；PC-01 部分完成、不打勾，电脑验证 6/22 不变。
- 别名匹配：短名候选发现（城市部/专名部）只浮现待审永不自动绑定；99 别名检索键登记 `data/pc01-alias-search-keys.json`（派生键非别名证据）；第三方地景登记 `data/pc01-third-party-scenery.json`（已核实 2 条：ZHSY flightsim.to 2020 包兼容未验证、ZHES IMPES 制作中；其余 97 unknown，无授权不打包再分发）；十堰样板规格 `data/pc01-zhsy-sample-package.json`（坐标/跑道有公开来源，标高冲突未写死）。
- 自动化工具落地：`Pc01FacilityAutomation` 批量分类（有效/缺失/冲突/设施不完整/待扫描）、原创补充设施包生成器（机场 XML 跑道编号/滑行网络/机坪机位、包定义、manifest、来源标识；规格 fail-closed，标高未知拒绝生成）、滑行网络连通校验、离线批量验收；工具命令 `pc01-classify`、`pc01-generate-package` 已冒烟（分类基线账本 270 待扫描；ZHSY 标高未知拒绝、合成标高生成源工程成功）。生成物是 SDK 源工程非已编译包，须 Windows SDK 编译+实机验收，不计入计数。
- 动态识别架构（lin 指令）：新增 `Pc01DynamicAirportIdentification`（坐标+模拟器身份/名称提示自动识别当前机场、飞行计划起降自动解析、默认/第三方地景同路、新旧冲突与缺失 fail-closed 不虚构）与 `Pc01OnDemandFacilityCache`（按需加载、TTL、地景变更失效、失败 stale 明示）。正常运行不再以全国预扫描/静态账本导入为前置；扫描/映射工具降为高级诊断与批量验收。**接口变更点名**：新增 Core 公开类型供主聊天接 Host 一键连接流程、芝芝接界面状态展示，本批未改 Host/UI 他人范围。
- 三项计数分别记录：270 机场数据库覆盖 **270**、动态识别能力 **171**（已核验设施可识别）、实际模拟器设施可用 **171**；270/270 标准未降低。
- 测试：PC-01 相关 22/22 通过（映射 13 + 自动化 5 + 动态识别 4）；Host.Core 505/505；Core 全量进程内运行器 1900 用例中 LiveAirportBridgeHostTests 37 条因本机环境 TaskCanceled 失败（单独复跑亦失败，与本批改动无关，CI vstest 为准），其余通过、1 不确定。vstest 本机回环仍被沙箱拦截。
- 实机最简批量步骤（一次）：关 Slew/旧 Host/Bridge、新版 Host 连接截图 ZBAA；内容更新最新后全量复扫发回 inventory/summary；游戏选 ZHSY 截图确认跑道与标高。其余分类/别名审核/设施生成/账本/验收离线批量完成，不逐机场手动。

# 电脑操作验证任务

Last updated: 2026-12-30

## 口径

本页是**需要实际电脑/模拟器/真实账号或设备**才能完成的验证任务，和[开发完成清单](HANDOFF.md#44-个模块与逐项状态)分开统计：

- 开发完成 ☑️：实现、功能测试、本地兼容性/数据校验、技术文档、main 提交和 CI 已有证据。
- 电脑验证：必须在 Windows PC、MSFS 2024、真实 COM、豆包授权账号、国内云/短信或安装环境中完成。
- **本页任务没有已验证证据前，不得勾选为通过；电脑验证通过不等于产品整体完成。**
- 当前：**6/22 已验证**；其中 **2 项当前可开始**（PC-01、PC-20，开发预览或工具已具备），其余需等待对应开发完成。
- 具体操作步骤、命令和证据模板见 [电脑测试操作指引](PC_TEST_GUIDE.md)。
- 正式发布仍须完成 [发布前实机验收清单](PHASE_GATES.md#deferred-live-checks)。
- **2026-12-23 用户决定（历史）：** 当时没有可用 Windows 测试电脑，电脑验证任务整体待定，待用户以后到网吧统一处理；2026-12-26 已在网吧完成 PC-19、PC-15，其余任务继续按可用环境推进。待定不是通过，本页不改写任何验证结论。

每个任务完成后，在本页记录：日期、代码提交、Windows/MSFS 版本、机模/机场、操作步骤、预期、实测、证据文件和结论。没有证据不能改成 ☑️。

## 2026-12-30 · PC-06 真实语音链组合与手动转频接线（离线，未实机验证）

- 语音生产组合（此前生产入口从未注入适配器，语音恒不可用）：新增 `HostSpeechComposition`，fail-closed 逐项核查采集/输出设备、豆包 STT/TTS 设置校验、TTS 授权音色白名单非空、按 AuthMode 所需环境变量已设置（只查存在、密钥值永不进提示）；全部满足才组合豆包识别/合成，缺项逐条中文说明并保持文本模式。`App` 启动时以默认设置路径尝试组合，成功才把真实 Windows 麦克风/扬声器适配器传主窗口，失败不弹窗不崩溃。
- Windows 设备适配器（新增 `WindowsSpeechDevices.cs`，winmm waveIn/waveOut）：采集 16kHz/16bit 单声道、上限 120 秒截断、停止等缓冲全部返回才交 PCM、缓冲缺口抛错不交残缺音频；输出按采样率分块、真正写进设备后才报开始、终态只来自设备完成回调（无定时器冒充）、取消 Reset 后等回调排空才返回 Cancelled。仅 Linux 交叉编译通过，真实设备/驱动时序未实机验证。
- TTS 音色白名单门：请求音色不在 `AuthorizedVoiceTypes` 直接拒绝不碰网络；无音色时按角色分配回退（仍须在白名单，同角色多音色歧义不猜）。
- 手动转频接线（此前手动模式无授权入口、转频键 F10 配置了却不处理）：移交复诵通过后手动模式不再直接调谐，提示按转频键；F10 授权后走与自动模式相同的备用调谐+激活回执核验链，失败保留原席。自动模式不变：原频道复诵通过后自动调谐、活动频率核验后换席。
- 复诵闭环调用链（既有运行时本批接通生产入口）：管制话术播报设备确认完成→按自动/点击/按键触发复诵播报→设备回执后提交复诵文本走统一通话入口核验→移交复诵正确后自动/手动转频换席；识别低置信度填输入框人工核对不自动提交；播报失败保留文字、不确认复诵。
- 测试：Host.Core **532 通过、0 失败**（完整口径，新增 8 用例：组合缺项/设置无效/环境变量缺失不泄密钥/白名单为空/成功组合/音色拦截与角色回退）；WPF Host Release 构建 0 警告 0 错误；Core 本批未改（上批 1904 通过、1 不确定、0 失败）。vstest 本机沙箱回环限制，CI 以 vstest 全量为准。
- 边界：真实麦克风采集、豆包云端识别/合成、扬声器播放、真实 COM 自动转频与换席、全局快捷键均未实机验证，PC-06 仍部分验证不勾选；电脑验证 **6/22** 保留。远程基线 `7073e57`，未碰 PC-01，未改全局 UI。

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
- 边界：Host WPF 界面截图未取得（UI 控制审批超时，验证基于实际发布 Host 二进制生产 API 与真实用户账本路径）；地景目视核验仍为 0。PC-01 仍未通过，不预填通过；电脑验证 6/22（恢复 PC-04 已验记录），完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-30 · PC-01 方案 A 模拟器身份核验机制（离线实现，未通过）

- 规则调整（lin 指令）：恢复项目最初方案 A，以 MSFS 2024 游戏内实际机场设施为运行基础、自建空管体系，现实民航官方 ICAO 资料不再是模拟器机场绑定的强制前置条件；停止大规模搜索官方代码表。现有 71 条官方身份核验成果保留，4 条官方轨冲突（ZUGY/ZUUU/ZUTF Region 冲突、ZYCC SDK 旧名）不变。
- 身份区分：账本证据新增 `identityKind`（`official-identity` / `simulator-facility-identity`）与 `simulatorIdentityEvidence`，账本新增派生计数 `officialIdentityVerifiedCount` / `simulatorIdentityVerifiedCount`；Schema 同步。旧账本（无 identityKind、旧证据摘要）仍可加载校验，计数加载时重算；模拟器条目证据摘要覆盖新字段，篡改 fail-closed。模拟器身份不宣称游戏标识等于官方 ICAO 代码。
- 新机制 `SimulatorFacilityIdentityMapping`（规则 `simulator-facility-identity-v1`）与官方阶段共用同一严格扫描解析（完整全球清单、候选范围、原始 SHA 绑定、设施结果完整、坐标一致）。绑定条件：精确同名唯一或 41 条固化别名表、Region 等于标识前缀、标识为 Z 开头四字母、无明确国别冲突、设施至少一条跑道、证据摘要绑定。官方参考机场不被模拟器阶段触碰。
- 离线分类（528 根清单复算，设施完整性/国别以 Windows 重跑为准）：官方轨 75（71 已核验 + 4 冲突）；模拟器可绑定预计 92（精确同名 51，含 ZSOF 合肥新桥；别名 41）；冲突 7（ZBLA/ZULS/ZUCK/ZUXC Region 冲突，ZSYT 莱山/ZPPP 巫家坝/ZSQD 流亭为旧机场设施），逐条保留原始 SDK 数据记 ambiguous；不可用 96（92 无候选 + ZHEC/ZHES/ZSGZ/ZUZY 无 SDK 根），明确记录 unavailable 不虚报覆盖。预计上限已核验 163/270、冲突 11、不可用 96，实际以重跑为准。
- CLI 新增 `apply-simulator-identities`：先官方阶段再模拟器阶段，一次生成独立账本，不覆盖基线/已有账本。Host 导入校验、当前机场自动识别、目的地解析均只接受 verified 条目，模拟器身份绑定后可被识别/解析，ambiguous/unavailable 永不猜测。覆盖报告分列官方/模拟器核验数。
- 测试：Core 1568 通过、1 不确定、0 失败；Host.Core 485 通过、0 失败（进程内 MSTest 运行器，沙箱回环限制，CI 以 vstest 全量为准）。新增 5 用例覆盖分类、Region/无跑道冲突、篡改拒绝、旧账本兼容、别名/冲突表唯一性。
- 边界：本机无原始扫描文件，未生成新账本；账本重跑、Host 实际导入与当前机场识别实机验证待 Windows 侧 DeepSeek 执行。PC-01 未通过，不预填通过；电脑验证 5/22（PC-03 已通过，保留 GPT 记录 `0d1f9c3`），完整验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 当前可开始（2 项）

| ID | 相关项 | 在电脑上验证什么 | 前置 | 状态 |
|---|---|---|---|---|
| PC-01 | R02.02、R17.01、R17.02、R17.03、V02 | 用 Windows 官方 SDK 构建的 Bridge 运行全国机场设施扫描，核对清单/详情完整性、ICAO/Region 唯一性和账本生成 | Windows、MSFS 2024、官方 SDK；按 [sdk/README.md](../sdk/README.md) | ☐ 未验证（2026-12-27 首次失败，2026-12-30 第二次复测仍失败：CI 52562118201 的新 Bridge（438,784 字节，SHA-256 `6FFD21E4…`）在 MSFS 1.9.37.0 下 74 个清单包全部被拒（`rejectedPackets=74`、`sdk_timeout`）；已提交 `6b5a10c` 自适应行几何识别与 `airportInventoryRejected` 诊断；CI 运行 [52613607126](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52613607126) 的 Linux job 162809860011、Windows job 162809860427 均 success，产物 `windows-native-evidence` id 18184616716，待新 Bridge 再测。另：审核后的 `verified` 映射账本可放入 `%LOCALAPPDATA%\ChineseAiAtcPro\msfs-airport-mapping.json` 供 Host 自动识别当前机场并加载项目频率数据；当前内置基线 0/270 已核验，不会猜测；2026-12-30 后续复测已完成全球清单 74/74 包、84271 条及 528/528 大陆候选详情，真实数据离线独立账本 9/270 已核验、261 待处理，范围与地景未最终核验；详见下方记录） |
| PC-20 | V01 | 用真实 OpenAI 兼容端点与凭据验证 AI 候选提供方：候选受确定性校验约束、失败回退离线规则、审计不含密钥；核对 Host 环境配置与中文候选注入 | 真实端点与凭据；Host 开发预览 | ☐ 未验证（2026-12-30 离线 stub 落地：配置组装/模式显示/超时统一/严格解析已测，真实端点与凭据未验） |

PC-01/PC-20 是当前可开始的**实机证据采集、Host 面板核对、真实端点验证或 Windows 界面操作**，不是最终产品功能验收。实际飞机/机模/机场数量、扫描完整性和异常记录均按 SDK 文档执行。PC-19 与 PC-15 已于 2026-12-26 通过、PC-02 于 2026-12-27 通过、PC-22、PC-03 与 PC-04 于 2026-12-30 经用户实测确认通过，见下方验证记录。


## 已验证（6 项）

| ID | 相关项 | 在电脑上验证什么 | 结果与证据 |
|---|---|---|---|
| PC-19 | R02.08 | 覆盖面板：频率计划与机场映射核对 | ☑️ 2026-12-26 通过（代码 `1123faa`；Windows 10 Pro 23H2 22631.6060，Host 自包含 .NET 8.0.34；270/270 机场、1350/1350 席位的覆盖面板核对通过；映射 0/270；证据 `C:\PC-evidence\PC-19-20261226\`）。详见下方验证记录。 |
| PC-15 | R16.05、R16.11、V41 | 完整主界面、模块页、无线电面板、快捷键冲突和诊断导出 | ☑️ 2026-12-26 通过（复测代码 `820b8115`，含修复 `5144e4a`；Windows 10 Pro 23H2 22631.6060 x64 网吧环境，Host 自包含 .NET 8.0.34；F1–F5 全通过，F6 空 `flights` 目录显示 0 条说明、全新无目录显示 1 条 `SOURCE_DIRECTORY_MISSING` 诚实说明；证据 `C:\PC-evidence\PC-15-20261226-retest\`）。详见下方复测记录。 |
| PC-02 | R05.03、R01.04、R01.10 | 启动 Windows Host 开发预览，连接/重连 Bridge，核对遥测、本机呼号、`flightSequence` 和自动会话清理 | ☑️ 2026-12-27 通过（代码 `3068880`，由最新 main 重新构建的自包含 Host，exe sha256 `A4960BE1…`；Bridge 沿用 CI 51974766572 产物 401,920 字节 sha256 `DFDE4AFA…`；Windows 10 Pro 23H2 22631.6060 x64 网吧环境，.NET 8.0.428，MSFS 1.9.37.0 地面驻停 A321；呼号始终 `ASXGS`，四阶段 SessionId 均新建、历史全部 `Healthy`，`flightSequence` 1→2→1；证据为用户上传的 `summary(4).md`、5 张截图与 `state-*.txt`）。详见下方第三次验证记录。 |
| PC-22 | R06.01、R06.02（2-18 统一入口） | 真实 SimBrief 用户名读取、手动计划预览、未绑定草稿、明确确认绑定会话激活、失败不覆盖原计划 | ☑️ 2026-12-30 通过（用户 Windows 实测截图与复测确认；首测构建 `4d6cd90`、草稿修复 `ffcdb12`；详见 PC-22 验证记录）。 |
| PC-03 | R03.03、R03.04 | Bridge/Host COM1/2 主备频率读取、驾驶舱手调识别、跨机模及 8.33/25 kHz 读数边界、合法调谐与实际回读 | ☑️ 2026-12-30 通过（A321 与 MSFS 自带 737 MAX 8；复测交付 Host `ffcdb12`、Bridge `96eb471`；用户实测截图；手调 136.975→118.025、软件调谐 118.050 接受且座舱回读一致；详见下方复测记录）。自动交接、完整撤权组合与 8.33 kHz 写入不在本次通过范围。 |
| PC-04 | R17.03、R05.02、R05.04、V02 | 核对场景机场设施及来源：跑道、滑行节点/路径、停机位、廊桥 | ☑️ 2026-12-30 通过（ZBAA SDK 完整读回，用户确认默认地景及三张实际场景截图，三跑道/滑行道/远机位和廊桥可见；40 条廊桥关联保持未知，非逐设施比对或第三方地景兼容验收）。详见下方复测记录。 |

### PC-19 验证记录（2026-12-26，通过）

- 代码/版本：main `1123faa132b3dc5822a95de5ebdf6e512a560c30`；下载 ZIP 2,339,163 字节，sha256 `2352b57767f0ef4a88d744248f1ef7c94751c314248242b0f1fd52ac8f8f78d0`（678 个文件）。
- 环境：Windows 10 Pro 23H2（22631.6060 x64），网吧环境；Host 自包含 .NET 8.0.34；MSFS 2024 1.9.37.0 运行但本次未连接。
- 步骤：按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md) 启动 Host，打开“覆盖面板”，核对计数/错误/映射，重复读取并关闭重开，另用独立 PowerShell 重算数据文件 SHA-256。
- 预期：270/270 机场、1350/1350 标准席位、1620 逻辑席位、1350 通信组、267 城市、267 ACC、1617 有效频率、2964 路线；0 错误/警告；映射 0/270、270 待处理；重开数值/像素一致；数据哈希与仓库一致。
- 实际：全部符合；独立 PowerShell 重算一致；另有 3 条非阻断观察（默认窗口主界面操作按钮裁切已由 PC-15 F1 跟踪并在 `5144e4a` 修复；`tools/detect-environment.ps1` 无 BOM 在 PS 5.1 解析中文失败已在 `5144e4a` 修复；用户级 .NET SDK 不在 apphost 默认路径，采用自包含发布）。
- 证据：`C:\PC-evidence\PC-19-20261226\`（01–06 截图、`independent-data-recheck.json`、`data-file-sha256.json`），证据目录及 SHA-256 清单由电脑端 DSH 生成。
- 结论：PC-19 通过，电脑验证 **1/20**；非阻断观察不影响其结论。产品整体验收仍为 0/44。

## 开发完成后再验证（14 项）

| ID | 相关项 | 在电脑上验证什么 | 当前状态 |
|---|---|---|---|
| PC-05 | R05.01、R05.05–R05.09 | 机场地图、滑行路线、绿色箭头、HUD、转弯/等待点提示 | ☐ 部分验证（2026-12-30：ZBAA 实际扫描转换的 2D/3D 几何显示、2D 本机投影、适配/缩放/视角、缺失图层告警与 3D 自动回退通过；2D 标签密集重叠、3D 本机无新鲜遥测待复测，实际滑行路线与绿色箭头/HUD 待开发及验收；未通过完整 PC-05） |
| PC-06 | R01.05–R01.08、R02.03、R03.01–R03.07、V18、V19 | 自动/点击/PTT 三种复诵，自动/手动转频，原频道复诵后调谐、活动频率匹配后换席、失败保留原席；APRON/GND 并席组不重复调谐但保留逻辑交接 | ☐ 部分验证（2026-12-30：三种复诵模式及两种转频设置、F9 窗口内无待复诵拒绝通过；实际语音复诵、自动 COM 转频、换席、全局快捷键及完整端到端流程待验） |
| PC-07 | R06.01–R06.07、R02.07、R17.04 | 实际飞行计划、航点、SID/STAR、SimBrief、AIRAC 新旧周期和逐段区调/原创频率核对 | ☐ 部分验证（2026-12-30：真实 SimBrief 38 点计划读取、呼号不符拒绝、绑定、重新选择会话后读取当前计划、无计划/审核包拒绝放行通过；自动逐段区调/导航与完整放行未验） |
| PC-08 | R07.01–R07.06 | 默认、付费、可兼容修改版机模的 FMS、电台、自动驾驶、襟翼、起落架和状态检测 | ☐ 待开发完成 |
| PC-09 | R04.01–R04.07、R04.10、R16.01–R16.04 | 自机雷达、交通、多人目标、外部真实航班的来源分离和跑道占用/地空冲突 | ☐ 部分（离线分类/来源分离/冲突自动联动已落地，见本页顶部 2026-12-30 PC-09 条；真实 AI/多人分类、外部航班源、跑道占用生产者与实机雷达/冲突待验，未通过） |
| PC-10 | R04.08、R04.09、V07 | 语音引导、自动驾驶联动和飞行员随时接管后的解除 | ☐ 部分（离线登记上下文自动联动已落地：完整可信快照自动经语音/联动协调器重跑、指纹去重、接管停自动、过期清除须重登记，见本页顶部 2026-12-30 PC-10 条；真实遥测生产者登记、TTS 播放、自动驾驶执行与实机接管/解除待验，未通过） |
| PC-11 | R14.01、R14.02–R14.06 | 模拟器天气、METAR、ATIS 文本/修订/语音及缺失/过期处理 | ☐ 待电脑验证（R14.02–R14.04 离线 Core 与 Host 快照载入/播放入口已开发；真实天气/METAR、TTS/音频与实机待完成） |
| PC-12 | R08.01–R08.08、R13.01–R13.08 | 豆包 STT/TTS 安全配置、普通话/术语、授权音色、额度和分角色实际播放 | ☐ 待电脑验证（豆包 v3 协议帧与 STT/TTS 客户端已实现；真实账号/授权、音频与额度待验） |
| PC-13 | R09.01–R09.05、R11.01–R11.05、R12.01–R12.06 | 检查单、性能播报、机长/客舱广播、目的地介绍和音频优先级/中断 | ☐ 待电脑验证（离线开发已完成，含全国 270 条通用目的地文案；真实机模探测/专属程序内容、真实 TTS/音频、Windows 人工交互与 MSFS 实机未验） |
| PC-14 | R15.01–R15.08 | 航程记录、回放时间轴、着陆分析及缺测标注 | ☐ 待电脑验证（R15.01、R15.02、R15.05–R15.08 离线开发完成；R15.08 可选备份到操作员指定/同步目录已实现，真实云服务同步未实现；需 Windows/MSFS 2024、真实 COM 与实际飞行数据验证） |
| PC-16 | R16.09、R16.10、R16.12 | 统一用户名注册登录（任意用户名，无需手机号/邮箱/验证码）、找回密码、记住登录、短信成本、云备份和云故障时本地管制连续性 | ☐ 待电脑验证（R16.09/R16.10/R16.12 离线开发完成，账户窗口为深蓝图塔台背景的登录/注册/找回密码三态界面，含账号文件持久化与 DPAPI 记住登录；真实账号/短信/邮件/云服务与 Windows 实机未验） |
| PC-17 | R16.06–R16.08、R16.13、V42a–V42c | 统一安装包、MSFS 环境检测、自动更新、配置保存、安全退出、完整卸载 | ☐ 部分（离线启动联动已落地：环境报告自动消费、更新源 HTTPS/哈希/版本 fail-closed 检查、未配置不联网，见本页顶部 2026-12-30 PC-17 条；真实 Windows 安装/升级/卸载与更新源待验，未通过） |
| PC-18 | LIVE-05、R16.13 | 家庭与网吧环境全流程发布验收、凭据清理和兼容矩阵记录 | ☐ 部分（离线已落地：应用数据清单单一事实源、网吧/受限凭据清理与门控、14 格兼容矩阵与证据登记、安装脚本修正，见本页顶部 2026-12-30 PC-18 条；真实 Windows 家庭/网吧全流程与下一用户不可见待验，LIVE-05 Incomplete，未通过） |
| PC-21 | R17.04（2-8 自动推出） | 可选自动推出：在 MSFS 2024 中经批准的推出许可正确复诵后，验证 Bridge `PUSHBACK` / SimConnect 事件 140 `TOGGLE_PUSHBACK` 真实起作用、停止/失联/接管/代次变化撤销、不会重复启动；离线编排已实现，真实事件与推移动未验 | ☐ 部分（离线共享实例联动/去重/撤销/严格遥测已落地，见本页顶部 2026-12-30 PC-21 条；真实 `TOGGLE_PUSHBACK` 推移动、Bridge C++ 编译与实机停止/接管/失联待验，未通过；需 PC-03 推出复诵链，`LIVE_MSFS_VALIDATION=NOT_RUN`） |

> PC-15 的 R16.05 离线仪表板与功能页、R16.11 离线诊断与导出、V41 离线无线电面板与快捷键冲突检查均已开发完成并可独立运行；2026-12-26 电脑首测未通过（F1–F6），修复提交 `5144e4a` 后同日在 Windows 复测通过（见下方复测记录）。PC-15 是 Windows 界面人工操作项，不包含真实 COM/音频/全局快捷键（这些单独由 PC-03/PC-06/PC-12 等验证）；电脑验证现为 3/22（PC-19、PC-15、PC-02；新增 PC-22 待验）。

### PC-15 首次电脑验证记录（2026-12-26，未通过）

- 代码/版本：main `1123faa132b3dc5822a95de5ebdf6e512a560c30`（与 PC-19 同一 ZIP）。
- 环境：Windows 10 Pro 23H2（22631.6060 x64），网吧环境；Host 自包含 .NET 8.0.34；MSFS 2024 1.9.37.0 运行但全程未连接。
- 通过部分：功能页 7 页、13 入口打开无崩溃；无线电缺测显示正确；快捷键冲突拒绝、合法保存与两次重启读回（F7/F12/F11）通过；诊断 JSON/Markdown 脱敏导出成功。
- 实际失败/问题（详见 `C:\PC-evidence\PC-15-20261226\`）：
  - F1（高，阻塞）：默认 1206×893 主界面“已注册会话”操作按钮被下方 Bridge 交通区挤压裁切；最大化 1920×1040 仍只显示 23/32 个按钮，后 9 个无法点击，且无滚动条。
  - F2（中）：功能页“账户与更新”摘要/状态仍写账户窗口尚未接入，与实际可打开离线账户中心不一致。
  - F3（中）：功能页摘要列出的入口多于实际按钮（计划页、机组页、语音页、记录页）。
  - F4（低）：快捷键冲突拒绝后“快捷键分析”仍显示旧键位“未发现冲突”，保存失败文本带 `(Parameter 'settings')`。
  - F5（低）：关闭部分会话作用域窗口后会话选择被清空，复诵控制需重新选择会话。
  - F6（提示）：航班记录空态显示“扫描 0 个文件，1 个问题”。
- 证据：`C:\PC-evidence\PC-15-20261226\`（01–31 截图、诊断 JSON/Markdown、`host-data-after`、`environment-20261226` 等）；测试后 Host 正常关闭，`%LOCALAPPDATA%\ChineseAiAtcPro` 已归档后删除。
- 结论：**未通过**；修复提交 `5144e4a` 已处理 F1–F6 并本地通过 Core 1598/1598、Host.Core 346/346、WPF Host Release 0 警告 0 错误，GitHub Actions [51958916797](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51958916797) Linux/Windows 作业均 success；仍须在 Windows 电脑重新执行 PC-15 后才能打勾。

### PC-15 复测验证记录（2026-12-26，通过）

- 日期：2026-12-26 22:22–22:47（Asia/Shanghai）。
- 代码/版本：main `820b8115ae5229ba2c1e43a1e2fa892da37e07c1`，含修复提交 `5144e4a3f919914013b60d4563829db7ddb570fb`（其后仅两个文档提交）；ZIP 2,345,573 字节，sha256 `f9a1170c9ffd1c7bb0b8be0a4fd5ebaaab78b5a6b665dc4c4c34c6d877ac2222`（678 个文件，解压至 `C:\Chinese-AI-ATC-Pro-820b8115`）。
- 环境：Windows 10 Pro 23H2（22631.6060 x64），网吧环境；.NET SDK 8.0.428，Host 自包含 .NET 8.0.34；MSFS 2024 1.9.37.0 运行但全程未连接。
- 构建/回归：`dotnet build src\ChineseAiAtc.Host\ChineseAiAtc.Host.csproj -c Release` 0 警告 0 错误；Host.Core **346/346**；Core **1597 通过 + 1 个 Linux-only 跳过**（共 1598）。
- 步骤：按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md) 用最新 ZIP 启动 Host，创建内存离线会话 `pc15-rt / rt123` 与 `pc15-rt2 / rt456`，复测 F1–F6 与 PC-15 其余项（功能页、无线电面板、诊断导出等），导出并核对诊断 JSON/Markdown，检查数据文件 SHA-256 与脱敏扫描，关闭 Host 后归档删除 `%LOCALAPPDATA%\ChineseAiAtcPro`。
- 实际：F1 通过（默认 1206×893 与最大化 1920×1040 均出现纵向滚动条，32/32 个会话按钮真实触发）；F2/F3 通过（7 页摘要与实际 13 个入口一致，账户页文案与离线账户窗口一致）；F4 通过（冲突保存后约 0.3 秒显示冲突，1.8 秒后截图 SHA-256 不变，错误无 `(Parameter 'settings')`，冲突不写文件）；F5 通过（关闭复诵控制台及 4 个广播/介绍窗口后会话选择保留）；F6 按新版指南口径通过（已存在空 `flights` 目录显示“扫描 0 个文件，0 条说明。”；全新无目录时显示“扫描 0 个文件，1 条说明。”并报告 `SOURCE_DIRECTORY_MISSING`，属于诚实缺测说明）。一键诊断导出 JSON 15,263 字节 sha256 `2300bacc5aaee032d278602f1fe5a34952dc80d70f90178e767a27c6b0519d37`、Markdown 4,854 字节 sha256 `036d98e4fecec5914df142b4d1668ad9b7498f5b7c5a04f11b383f0f0bbc498f`，摘要“通过 4、警告 4、失败 0、未测 7、无权限 0”，脱敏扫描敏感串 0 命中。
- 预期：F1–F6 修复后均符合新版指南，其余 PC-15 项通过。
- 证据：`C:\PC-evidence\PC-15-20261226-retest\`（截图 01–49、`main-button-click-log.json`、构建/测试日志、诊断 JSON/Markdown、`sha256-manifest`、`summary.md`）；测试后 Host 正常关闭，`%LOCALAPPDATA%\ChineseAiAtcPro` 已归档后删除。PC-19 未重跑（只打开覆盖面板确认入口后关闭）。
- 结论：**通过**，电脑验证 **2/20**；F6 的“全新无目录显示 1 条说明”为已记录的诚实行为，不阻塞本次通过（若将来要求首次无目录也必须 0 条，可再调整后单独复测）。完整产品验收仍为 **0/44**。


### PC-02 首次电脑验证记录（2026-12-26，未通过）

- 日期：2026-12-26 23:58–2026-12-27 00:13（Asia/Shanghai）。
- 代码/版本：main `820b8115ae5229ba2c1e43a1e2fa892da37e07c1`；使用 CI 运行 [51958916797](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51958916797) 的 Windows 原生 Bridge 产物 `ChineseAiAtcBridge.exe`（401,408 字节，sha256 `62EF00F4C65C98B879FEF8DE294A135C0505BF1D6DC5DE4FA5759C54B3AFAFE1`）；Host 为自包含 `ChineseAiAtc.Host.exe`。
- 环境：Windows 10 Pro 23H2（22631.6060 x64），网吧环境；MSFS 2024 1.9.37.0，已载入驾驶舱地面驻停（`paused=false`、`simRate=1`、`onGround=true`、地速约 0）；本机初始席位选择“地面”。
- 步骤：Host 选择 `sdk\out\ChineseAiAtcBridge.exe` 并连接；观察遥测、呼号与 `sim:user`；断开重连；通过监督器重启 Bridge；观察 `flightSequence` 与历史文件变化。
- 预期：Bridge 连接并输出实时遥测；Bridge 读取 `ATC ID`（独立客户端同一飞行读回 `ASXGS`）并以 `callsign` 输出；Host 据此创建 `sim:user`，`flightSequence` 变化或新进程时清理/重建。
- 实际：Host 显示“Bridge 已连接”、遥测有效，断线显示“未连接”；但 Bridge 原始遥测与直接启动的 Bridge stdout 全部为 `"callsign": null`，`sim:user` 全程未创建。独立 SimConnect 客户端同一飞行读回 `ATC ID=ASXGS`（保存状态 `TailNumber=ASXGS`、`AirlineCallSign=CCA`、`FlightNumber=123`），与 Bridge 不一致。同一 Bridge 进程内 `flightSequence` 为 1→2→3（两次“检测到飞行或机型变化，已清理交通会话”）；重连新进程与监督器重启进程均从 1 重新开始。由于呼号缺失，无法验证有呼号的 `sim:user` 清理/重建；Host 不编造呼号、不建会话属于保护行为，但不能算通过。
- 证据：`C:\PC-evidence\PC-02-20261226\`（`summary.md`、6 张截图、`state-*.txt`、`uia-state-*.txt`、`independent-atc-id-readback.txt`、`bridge-direct-telemetry.txt`、`artifact-preparation.txt`）。
- 结论：**未通过**，电脑验证仍为 **2/20**。定位到的 Bridge 呼号读取修复提交 `eaf5b12`（将 `ATC ID` STRING32 并入每秒用户遥测定义，保留独立请求作为补充；只在机型/飞行重置时清空呼号；读取到空值不覆盖）已推送，等待新 CI Bridge 产物后在 Windows 复测 PC-02。

### PC-02 第二次电脑验证记录（2026-12-27，未通过）

- 日期：2026-12-27 00:36–00:40（Asia/Shanghai）。
- 代码/版本：Host 为自包含 `C:\PC-evidence\build\host-self-contained-retest-820b8115\ChineseAiAtc.Host.exe`（main `820b8115`）；Bridge 为 CI 运行 [51974766572](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51974766572) 的 `windows-native-evidence` 产物中的 `ChineseAiAtcBridge.exe`（401,920 字节，sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`）。
- 环境：Windows 10 Pro 23H2（22631.6060 x64），网吧环境；.NET 8.0.428 用户级安装；MSFS 2024 1.9.37.0 已载入地面驻停（A321，`onGround=true`、`paused=false`、地速约 0）；本机初始席位选择“地面”。
- 步骤：按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md) 启动 Host 连接新 Bridge，观察遥测/呼号/`sim:user`；断开重连；执行一次 `SimConnect_FlightLoad` 重载飞行（`flightload_hr=0x00000000`）；kill Bridge 进程由监督器拉起；每步记录 `flightSequence`、Bridge PID 与 `sim:user` SessionId/历史存储状态。
- 预期：Bridge 输出 `callsign=ASXGS` 并创建 `sim:user`；断开移除本机会话；重连、`flightSequence` 变化或 Bridge 进程变化后清理/重建新会话，不沿用旧 SessionId，历史不串到新飞行。
- 实际：
  - 呼号修复验证通过：首次连接 `callsign="ASXGS"`、`flightSequence=1`，Host 日志显示“本机呼号会话：ASXGS。”并创建 `sim:user`（SessionId `40b51bd592bd4f2887b981c173a2e649`，阶段“停机”，EventJournalCount 1，持久化 Healthy）。
  - 断开（00:38:21）：Bridge 退出，会话行移除（`session_dataitems=0`），日志“Bridge 已断开；本机自动会话与交通会话已移除。”。
  - 重连（00:38:33，新 PID 26940、seq 7/gen 1、`flightSequence=1`）：会话行恢复但**仍是同一 SessionId `40b51…`**，持久化变为 **Degraded / SEQUENCE_MISMATCH**。
  - 重载飞行（00:39:00，同 PID 26940、seq 41/gen 3、`flightSequence` 1→2）：日志仅新增“检测到飞行或机型变化，已清理交通会话。”；`sim:user` 未清理也未重建，SessionId 仍为 `40b51…` 且仍 Degraded / SEQUENCE_MISMATCH。
  - 重启 Bridge（00:39:50 kill PID 26940，约 4 秒后监督器拉起新 PID 22616，seq 10/gen 1、`flightSequence` 重置为 1）：kill 后约 300 ms 及新进程连上后，`sim:user` 仍为同一 SessionId `40b51…`，未出现新的“本机呼号会话”创建日志，仍 Degraded / SEQUENCE_MISMATCH。
  - 通过子项：`callsign` 实际为 `ASXGS`、非 null；首次连接自动创建 `sim:user`；断开移除会话；重连恢复会话行；`flightSequence` 在重载后 1→2、新 Bridge 进程重置为 1；Bridge PID 24968→26940→22616。
  - 未通过子项：重连后复用旧 SessionId 并出现 `SEQUENCE_MISMATCH`；重载飞行与重启 Bridge 后旧 `sim:user` 未清理/未重建，核心“按 `flightSequence`/进程清理或重建”验收不成立。
- 证据：用户上传的 `summary(3).md`、5 张截图（`01-connected-asxgs-sim-user.png`、`02-disconnected.png`、`03-reconnected-same-session-degraded.png`、`04-after-flight-reload-fs2-same-session.png`、`05-after-bridge-restart-fs1-same-session.png`）、`state-*.txt`（含 `---CURRENT_BRIDGE_PROCESS_LATEST---` 段）与 `initial-connect-uia.txt`。仅执行 PC-02 复测，未重跑 PC-15/PC-19。
- 结论：**未通过**，电脑验证仍为 **2/20**，完整产品验收仍 **0/44**。定位修复提交 `3068880`：`HostFlightAutomationCoordinator.ObserveUserTelemetry` 删除自动 `RecoverSession`（按呼号恢复持久化会话会复用旧 SessionId），改为始终 `Admit` 新 `sim:user` 会话；手动 `RecoverSession` 保留为操作员显式路径；更新 Host.Core 测试（断开重连后新 SessionId、`flightSequence`/进程变化各建新会话）。本地 Host.Core **347/347**、WPF Host Release **0 警告 0 错误**；CI 运行 [51977473454](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51977473454)（Linux acceptance job `160706039718`、Windows acceptance job `160706039510`）均 success。仍须从最新 main 重新构建自包含 Host 后在 Windows 复测 PC-02（Bridge 未变，沿用同一 401,920 字节产物）。

### PC-02 第三次电脑验证记录（2026-12-27，通过）

- 代码/版本：main `3068880291035113665a95acb79d725075fa5d00`（含新会话修复 `3068880`）；`main.zip` 2,351,478 字节，sha256 `3B882DF4CC70F83157D4E7D8B35056E629588BFA72E12FA368BFBF8F4B2C70D4`；从源码重新构建 Host Release（0 警告 0 错误）并 `dotnet publish -r win-x64 --self-contained true`（471 个文件），新 Host exe 151,552 字节 sha256 `A4960BE185EEF4763031CA843B192CD9B1FFE1D662D9AB233CF06C93BC26EA25`。Bridge 沿用 CI 运行 51974766572 的 `windows-native-evidence` 产物（`ChineseAiAtcBridge.exe` 401,920 字节 sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`；`3068880` 未改动 Bridge）。
- 环境：Windows 10 Pro 23H2（22631.6060 x64），网吧环境；.NET SDK 8.0.428；MSFS 2024 1.9.37.0 地面驻停 A321；本机初始席位“地面”。
- 步骤：按指南在 Host 选择 Bridge exe 并连接；依次执行断开→重连、重载飞行（`SimConnect_FlightLoad` 返回 `0x00000000`）、终止并等待监督器重启 Bridge；每阶段核对连接/呼号、`sim:user` SessionId、`flightSequence` 与历史存储状态。
- 实际：四阶段 SessionId 依次为 `108c93549e5e4b53b1c3967c1b83c770` →（断开移除）→ `aa4af3657582470eb520b3e3e8e620d2` → `81b218fb14664303a6969135f61e5bdb` → `d7b16652dce249868d7146274d0fea39`，均不同且每次新建；全部历史存储 `Healthy`、错误码为空，未出现 `SEQUENCE_MISMATCH`；呼号始终 `ASXGS`；Bridge PID 11172→26124→25708，`flightSequence` 1→1→2→1；重连、重载、Bridge 重启后均出现新的“本机呼号会话：ASXGS。”日志；最终状态 `sim:user` 为 `d7b16652…`、`EventJournalCount=1`、`HistoryCount=0`、`CurrentFlightPhase=Parked`、`ActiveStation=Ground`。
- 证据：用户上传的 `summary(4).md`、5 张截图（`01-connected-new-host-new-session.png`、`02-disconnected.png`、`03-reconnected-new-session.png`、`04-reload-fs2-new-session.png`、`05-restart-bridge-fs1-new-session.png`）、`state-01-initial.txt` 至 `state-05-after-bridge-restart.txt`、`build-provenance.txt`、`main-commit.json`。仅执行 PC-02 复测，未重跑 PC-15/PC-19。
- 结论：**通过**，PC-02 第三次复测通过；电脑验证由 **2/20** 变为 **3/20**（PC-19、PC-15、PC-02）；完整产品验收仍 **0/44**。呼号读取修复 `eaf5b12` 与新会话修复 `3068880` 均获 PC 实测确认。


### PC-01 首次电脑验证记录（2026-12-27，未通过）

- 日期/环境：2026-12-27 01:11–01:17（Asia/Shanghai）；Windows 11 Pro 23H2 22631.6060 x64（注册表显示 Windows 10 Pro）；MSFS 2024 1.9.37.0 实际驾驶舱会话（A321 地面驻停）；MSFS SDK 1.8.3；main 提交 `3068880291035113665a95acb79d725075fa5d00` 解压源码（无 git）；Bridge 为 CI 51974766572 产物，401,920 字节 sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`。
- 步骤：关闭 Host 后以 `-NoAutoBuild -BridgePath <上述 Bridge>` 运行 `sdk\scan-airports.ps1`（未加 `-Reset`）；PowerShell 5.1 下用隔离副本为 12 个无 BOM 的 `.ps1` 临时补 BOM 才加载脚本（该环境问题已在 `ad2d21b` 修复：仓库 5 个含中文脚本补 BOM）。
- 预期：MSFS 返回全部 74 个清单包并进入逐机场设施扫描和账本生成。
- 实际：Bridge 输出 `{"type":"airportInventoryResult","status":"unavailable","reason":"sdk_timeout","expectedPackets":74,"receivedPackets":0,"reportedRows":0,"validRows":0,"invalidRows":0,"rejectedPackets":74}`；脚本约 46 秒后以 `Incomplete inventory packets.` 退出（exit 1）；`-Resume` 因无 `snapshot.json` 被拒；独立原始 Bridge 复核 45.46 秒结果相同；未生成正式扫描 JSONL、映射账本或覆盖报告；未从 SDK 导入频率、未补造机场。
- 结论：**未通过**，电脑验证保持 **3/20**。根因：`sdk/bridge.cpp` 用 `sizeof(SIMCONNECT_DATA_FACILITY_AIRPORT)` 作为行宽，而 MSFS 2024 清单为 36 数据字节、步长 36/40/41（41 含 5 字节尾部），导致 74 个包全部被 `InventoryProgress` 拒绝。已提交 `27253a0` 固定偏移解码与步长兼容、`ad2d21b` PowerShell BOM；需重新构建 Bridge 后复测。证据：`C:\PC-evidence\PC-01-20261227\` 的 `summary(5).md`、`scan-console.log`、`attempt4-inventory.*`、`inventory-direct-retry.stdout.txt`、`preflight-msfs.txt` 等。


### PC-01 第二次电脑验证记录（2026-12-30，未通过）

- 环境/版本：Windows 11 Pro 23H2 22631.6060 x64 网吧环境；MSFS 2024 1.9.37.0 飞行中 A321/N7378B 位于 ZSPD；MSFS SDK 1.8.3 安装到 `C:\MSFS 2024 SDK`；最新 main 源码（无 git）。Bridge 为 CI 运行 52562118201 的 `windows-native-evidence` 产物 438,784 字节，SHA-256 `6FFD21E4A5316E83884FB20920C915FFE002CD282BDC17C48A604885FB141B98`；产物缺 `SimConnect.dll`，复制 SDK DLL 并加入 PATH 后启动。
- 步骤：MSFS 进入飞行、关闭 Host，运行 `sdk\scan-airports.ps1 -BridgePath <新Bridge> -NoAutoBuild`，再以独立输出目录 `retry-2` 重跑一次。
- 预期：74 个清单包全部有效并继续逐机场设施扫描、写出账本。
- 实际：两次均 `airportInventoryResult {"status":"unavailable","reason":"sdk_timeout","expectedPackets":74,"receivedPackets":0,"reportedRows":0,"validRows":0,"invalidRows":0,"rejectedPackets":74}`；脚本报 `Incomplete inventory packets.`（`sdk\scan-airports.ps1:91`）退出；未写出 scan JSONL、snapshot/checkpoint 或映射账本。说明 `27253a0` 的 36/40/41 字节步长仍不匹配 MSFS 1.9.37.0 实际 payload；需要自适应行几何与拒绝诊断。证据：`C:\PC-evidence\PC-01-20261230\`（`summary.md`、`inventory.jsonl`、`retry-2\*`、控制台日志与截图）。

### PC-03 首次电脑验证记录（2026-12-30，部分验证，未通过）

- 环境：Windows 11 22631；MSFS 1.9.37.0；A321/N7378B 位于 ZSPD；Host 为 main `5eceefa` 自包含发布（.NET SDK 8.0.404）；Bridge 同 PC-01 第二次的新 Bridge（SHA-256 `6FFD21E4…`）。
- 实际：COM1/COM2 活动与备用频率和座舱/乘客 RMP 一致；地面 118.025 被拒 `ground_or_unknown`；飞行中 118.025 接受（id 7，代次 1）并回读 118.025；同频与非法 25 kHz 步进（118.030）在 Host 本地拒绝；暂停时 118.075 被拒 `paused_or_unknown`；驾驶舱手调 118.050→118.075 被识别并提示人工确认。额外观察：起飞时 124.850→124.000 未被检出（可能状态切换重置基线，待复查）；Bridge 初期偶发 `sdk_exception code=7`。
- 未完成：换第二台机模/飞机、8.33/25 kHz 跨机模边界。结论：**未通过（部分验证）**，电脑验证仍 3/22。证据：`C:\PC-evidence\PC-03-20261230\summary.md` 与截图。

### PC-04 首次电脑验证记录（2026-12-30，部分验证，未通过）

- 环境：PC-01/03 同机；飞机在 ZSPD，未在 ZBAA 场景内。
- 实际：`--airport-facility ZBAA` 返回 `facilityResult status=complete reason=sdk_end`；1,920,204 字节/12,194 行（连接 1 + 设施 12,192 + 结果 1），stderr 空；根记录 `北京首都机场`，runways 3、taxiPoints 5009、taxiPaths 6524、parkingSpots 384、taxiNames 135、jetways 106、starts 6、approaches 24，逐类计数一致；3 条跑道尺寸/航向/关闭/起降标志齐全，滑行路径端点全在节点范围，机位字段齐全，廊桥字段齐全；`parkingSpot` 与 parking index 仅 66/106 匹配，另 40 条与 `parking.number` 匹配，引用语义无法唯一确定，按未知标注；JSONL 无频率字段。
- 结论：**仅设施数据库可读且完整**；未在 ZBAA 场景内目视对照跑道/滑行/机位/廊桥，未区分地景包来源与画面可见性，**未通过**，电脑验证仍 3/22。证据：`C:\PC-evidence\PC-04-20261230\summary.md`、`facility-ZBAA.jsonl`、stderr 与截图。


### PC-22 电脑验证记录（2026-12-30，通过）

- 环境及构建：用户实际操作的 Windows Host 界面（截图含 PowerShell/记事本及两页签窗口）；版本截图 `BUILD-COMMIT.txt` 为 `4d6cd90faff611689e3b31121c68046780f76fc0`。草稿恢复修复提交 `ffcdb12451d91345188829342e2bef3480483e0b`。[CI #117](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52617461016) 的 [Linux job 162823088167](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52617461016/job/162823088167) 与 [Windows job 162823088570](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52617461016/job/162823088570) 均 success（代码回归证据，与人工操作证据分开）。
- 预期与实测：统一入口两页均可使用；未勾本人计划确认时出现 `SIMBRIEF_CONSENT_REQUIRED`、当前计划不变。用户随后真实 SimBrief 读取成功，显示 ZBAA→ZGGG、备降 ZGSZ、36100 ft、38 个 OFP 航点、无解析问题、导航身份未验证、尚未绑定/未激活；只显示保存待用计划按钮。账号标识不写入仓库。
- 手动输入截图：CCA1234、CN-APT-0017→CN-APT-0074、35000 ft、`WXI DCT AND`；预览显示项目机场目录身份、未验证导航身份，无会话时只能保存待用草稿。修改字段使旧预览失效；选定 `offline-pc22` 航空器会话后明确确认，目标会话显示活动计划 #1。输入 60001 ft 被 `CRUISE_ALTITUDE_INVALID` 拒绝，界面明确当前计划不变且 #1 仍保留。用户确认草稿关闭重开复测通过，并再次确认 PC-22 已通过，要求本次正式补录。
- 证据来源：本次对话中用户提供的 Windows 原始界面及版本截图、用户对复测和验收的确认；未直接访问电脑本地证据目录，未收到单独 summary.md、Windows 精确版本、修复版 BUILD-COMMIT.txt 或可复核 exe SHA-256，不补造这些信息。修复版窗口回归见 CI #117。草稿只在 Host 运行期保留，退出 Host 后不承诺跨进程恢复；未独立声称重启持久化已验证。
- 结论：PC-22（仅飞行计划统一入口人工操作及真实 SimBrief 用户名读取）按用户实测确认通过，电脑验证 **4/22**；不证明账号所有权、真实导航身份/AIRAC/机模 FMS、实际 MSFS 飞行、COM、语音音频或产品整体验收通过。PC-01/03/04/20 状态不变；完整产品验收 0/44。


## 任务与发布门禁

- 本页按“验证操作”拆分；[PHASE_GATES.md](PHASE_GATES.md#deferred-live-checks) 的 AIRMAP-001 至 004、LIVE-01 至 05 是发布门禁归集，两者都必须在发布前完成。
- 开发清单标记为 ☑️ 的项，可以在本页仍有未完成电脑验证；这是有意分离，不是漏项。
- 浏览器/手机账号验证在外部网络设备上进行时，也归入电脑/外部验证；不能只凭离线模拟或合成数据打勾。


### PC-01 后续电脑扫描与离线账本实际核验（2026-12-30，阶段性成功，仍未最终通过）

- 用户 Windows 实测 Bridge `8ddcfed` 获取全球完整机场清单：74/74 包、84271/84271 条、拒绝和无效记录均为 0；脚本 `335f375` 的大陆候选设施扫描 528/528 完成（6/6 批次）。范围标记 `mainland-icao-prefix-candidates-v1`、`coverageProven=false`。
- 用户上传的 `inventory.jsonl` 与 `airport-summary.jsonl` SHA-256 分别为 `E3D899FAE760608409C8882224BFACB269B75D40892C3C745C3874BF849F2CEB`、`1A59DEB3F822C3E35F9EE50559B3051CDACEE93691988EAC2AF1EA9ACBFBBE6A`。原始文件未上传仓库。
- 独立身份规则实现 `c2aa40d`：[CI #121](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52630981216) Linux/Windows 均 success，Core 1874/1874，Host.Core 496/496，WPF Release 0 警告、0 错误。
- 由 main `a3bc019` 的 [独立 Linux CLI 发布](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52632925301) 成功获取离线工具（job 162875538629，artifact 18192411919），在 GPT 工作环境对真实的上述两个文件实际执行 `apply-mainland-identities`，生成独立账本，9/270 已核验、261/270 待处理。已核验 ZBAA/ZBAD/ZGGG/ZGHA/ZSSS/ZSPD/ZGSZ/ZSHC/ZJSY；ZUUU/ZUTF/ZUGY 的 Region 冲突、ZYCC SDK 名称冲突保持待处理。
- `report` 真实回读成功；JSON Schema 校验通过；相同真实输入重复导入新增 0 且输出逐字节一致；临时副本坐标篡改被拒（`INVALID_SCOPED_IDENTITY_VERIFICATION_AUDIT:CN-APT-0017`）。独立账本 SHA-256 `09ACE2CE81690F182B205A508E22360117E35A79CD96F82948B59A8D5E1FBC51`。独立账本与验证报告保留给用户，未改内置基线或导入电脑 Host；地景目视核验仍为 0。
- 本记录只证明实际采集及首批身份的离线账本生成；未证明全大陆覆盖或全部 270 条身份，不将 PC-01 标为通过。电脑验证保持 **4/22**，其他验收项不变。
### PC-01 第二批参考录入记录（2026-12-30，离线，未通过）

- 基线 `644c028`。`MainlandScopedAirportMapping` 参考表由 13 条扩至 72 条：新增 59 条逐机场来源/版本参考（42 条 ICAO 2024-06-25 拟列入 APAC ANP 机场表、17 条 APAC ANP Volume I 2020-12 修订 Table AOP I-1 China），既有 13 条保持 June 2026 来源，旧账本 9 条已核验条目校验兼容不变。证据与审计校验按每条参考自己的来源/版本执行，空值/篡改 fail-closed；Schema 同步改为三来源/三版本枚举。
- 未录入并保持待处理：ZBLA/ZULS/ZUCK/ZUXC（SDK Region 与 ICAO 前缀冲突）、ZSYT（SDK 为旧莱山机场位置）、ZSOF/ZPPP/ZSQD（旧资料与当前机场版本错配）、ZHES/ZSGZ/ZUZY（528 候选中无 SDK 根记录）；既有 ZUUU/ZUTF/ZUGY/ZYCC 冲突不变。未修改任何 SDK Region、名称或坐标。
- 本地 Linux 测试：Core 1878 通过、1 跳过、0 失败，Host.Core 496/496（沙箱拦截回环 TCP，vstest 无法连接 testhost，以进程内 MSTest 运行器执行同一测试程序集）；WPF 无法在 Linux 构建，待 CI Windows 作业。
- 边界：本环境无 Windows 原始扫描文件，未重跑 `apply-mainland-identities`、未生成新独立账本、未覆盖内置基线。正式核验仍为 9/270；59 条录入后的预计上限 68/270 须以真实扫描重跑为准。离线录入不等于 PC-01 实机通过，电脑验证保持 **4/22**，地景目视核验仍为 0。

### PC-01 剩余 187 机场待处理登记记录（2026-12-30，离线，未通过）

- 基线 `d385a53`，仅 main，未推送。新增 `data/pc01-uncovered-airport-candidates.json`：270 条目录减去 72 条参考、11 条排除冲突后的剩余 187 条逐条登记（`airportRecordId`/`catalogName`/`status`/`icao`/`sdkName`/`source`/`edition`），文件头含 `schemaVersion`/`generatedFrom`/`counts`/`nextStep`。本轮新增录入 `MainlandScopedAirportMapping.References` 0 条，累计参考仍 72 条；187 条均无 SDK 名称证据，`sdkName` 一律为 null，未猜测、未录入 References。
- 分类：4 条 `official-icao-pending-sdk-name`——CN-APT-0081 大同云冈国际机场 ZBDT、CN-APT-0242 二连浩特赛乌素国际机场 ZBER、CN-APT-0053 运城盐湖国际机场 ZBYC、CN-APT-0212 鄂州花湖国际机场 ZHEC，来源为 CAAC AIP CHINA AD 1.3 机场索引 2025-9-1 版（EFF2510011600，CAAC 发布，公开镜像 PDF 链接记在 JSON 的 `source` 字段）；183 条 `pending-official-icao-and-sdk-name`，`icao`/`source`/`edition` 均为 null（不在 AD 1.3：国内机场在 NAIP，无公开官方全量四字代码表；民航局运输机场名录只有名称无代码；GB/T 44379-2024 只有 IATA 三字码）。交接官方材料（2024 ICAO 表、2021 AOP I-1、2025 示例表、AP30-35 附录）均不覆盖这 187 个。
- 新增 Core 测试 2 用例（`MainlandScopedAirportMappingTests.UncoveredCandidates_*`，测试工程同步把该 JSON 复制到输出 `data/`）：恰 187 条且 ID 唯一、与 `data/airport-catalog.json` 名称一致、与 72 条参考及 11 条排除冲突 ID 无交集、72+187+11=270 与目录全集相等、4 条官方 ICAO 精确值与来源/版本、其余 `icao`/`sdkName` 为 null。本地 Linux 测试：Core 全量 1880 通过、1 跳过、0 失败；Host.Core 全量 496/496。本环境沙箱拦截回环 TCP，vstest 无法连接 testhost，测试以进程内 MSTest 运行器执行同一批测试程序集（子进程夹具需 `DOTNET_ROOT` 指向本机 SDK）；WPF 无法在 Linux 构建，留待推送后 CI 的 Windows 作业验证。
- 边界：本轮只是待处理登记，不生成账本、不改内置基线。正式核验仍为 9/270，PC-01 未通过，电脑验证保持 4/22，完整产品验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`。下一步：Windows 侧导出 528 候选根的 `icao`/`name64`/`region`/`lat`/`lon` 清单后批量匹配（4 条核对 SDK 精确名称与 Region，183 条先取得官方 ICAO 来源再核对 SDK 名称）；证据齐全前不录入 References。

### 2026-12-30 · PC-01 68/270 账本核对与 528 根匹配 187 机场（离线，未通过）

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

## 2026-12-30 · PC-03 第二机模实机复测（通过）

- 证据口径：用户在 Windows 的 MSFS 2024 中实测并回传本次对话截图（面板时间 11:11–11:21）；本次未直接读取用户电脑的完整版本号、二进制哈希或原始日志，不能将交付包元数据冒充本机独立复核。首次 A321 的版本、环境和原始记录见前述 PC-03 首次验证。
- 复测交付：`ChineseAiAtcPro-PC03-win-x64.zip` SHA-256 `533aeb9cbbe2f0ee77b86089195b72927f6e5ca01dc2d7c8319c8ce125bff28a`，Host 源提交 `ffcdb12451d91345188829342e2bef3480483e0b`，Bridge 源提交 `96eb4717b2b563dc0a8cd2b183d65ea529371391`；Bridge 初次因缺少 SimConnect.dll 启动失败，用户补充本机 SDK DLL 后实际连接成功。机场映射未导入，仍由 PC-01 独立处理。
- 第二机模：用户确认 MSFS 自带 Boeing 737 MAX 8，`sim:user` / N7378B，模拟器发射选择 COM1；11:11:45 面板与驾驶舱 COM1 活动 118.250、备用 125.830；COM2 活动/备用均 124.850，完全一致。未独立确认本次机场，不猜造。
- 8.33 kHz 读数：11:13:19 驾驶舱/Host COM1 活动 118.005、备用 118.250；25 kHz 上界：11:14:40 活动 136.975、备用 118.005，均精确一致。证明本次观察的频道读数，非全频段穷举，不声称 8.33 kHz 写入支持。
- 飞行中手调：用户确认起飞后稳定飞行；11:18:58 活动 118.025、备用 136.975 与座舱一致。11:20:51 问题列表明确显示“检测到驾驶舱手调 COM1：活动 136.975 → 118.025 MHz；备用 118.025 → 136.975 MHz。已改为人工确认，须重新读取设备状态后再继续交接。” 此次稳定飞行中的手调已检出；不声称恰在地空切换瞬间的上一异常已被穷尽复现或修复。
- 第二机模主动调谐：11:21:41，飞行中用户从 Host 手动调谐 COM1 至 118.050，Bridge 返回接受（id 1，代次 1），面板及驾驶舱实际活动 118.050、备用 136.975 一致；以实际回读为成功依据。首次 A321 中地面/暂停、非法步进、同频拒绝和飞行中成功回读的证据继续保留，不声称本次重复这些全部分支或新增过期请求试验。
- 对话证据文件名（保留于用户提供的截图，本仓库未上传原图）：初始对照 `image(20261230-031152).webp` / `image(20261230-031207).webp`；8.33 `image(20261230-031326).webp` / `image(20261230-031338).webp`；25 kHz 上界 `image(20261230-031441).webp` / `image(20261230-031447).webp`；飞行手调 `image(20261230-031907).webp` / `image(20261230-031916).webp`、识别提示 `image(20261230-032059).png`；软件调频 `image(20261230-032150).webp` / `image(20261230-032156).webp`。本节为复测补录，不冒称写入 Windows 本机 summary.md。
- 结论：PC-03 无线电读取、跨机模、频道边界、手调提示与主动调谐回读通过；电脑验证 **5/22**（PC-19、PC-15、PC-02、PC-22、PC-03）。真实自动移交/完整 COM 控制组合、全局快捷键、语音、8.33 写入不在本项通过范围；完整产品验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`（完整验收口径）不变。未修改源码或机场数据、未重新执行 CI；PC-01 继续由 Muse 处理，PC-04 下一项待目视核对。

## 2026-12-30 · PC-04 ZBAA 默认地景目视复测（通过）

- 首次实机设施证据沿用前述 PC-04 记录：`C:\PC-evidence\PC-04-20261230\summary.md` / `facility-ZBAA.jsonl`，SDK 结果 complete / sdk_end，3 跑道、5009 滑行节点、6524 滑行路径、384 机位、106 廊桥记录；此前字段、计数和拓扑端点校验通过，未包含真实频率。40 个廊桥与机位关联的引用语义仍不唯一，保持未知。
- 本次用户按指引进入 MSFS 2024 北京首都机场 ZBAA，明确说明使用默认地景。三张用户实机截图（`image(20261230-032959).webp`、`image(20261230-033108).webp`、`image(20261230-033228).webp`）分别展示航站楼近景的停机位、地面标线和廊桥；中高视角的滑行道、机坪、远机位和廊桥；更高俯视中前、中、远三条平行跑道及连接滑行网络，后两图有“北京首都机场”场景标签。用户确认 MSFS 默认地景，未独立读取本机具体包标识/版本或第三方安装清单；只记录用户报告来源与实景可见性，不当作 SDK 可证明的包归属。
- 预期/实测：SDK 完整设施数据与所抽样观察到的场景设施类别、三跑道数量相符；本次不逐一盘点所有滑行节点、路径、384 机位或 106 廊桥，不声称逐条坐标、跑道端号或全部廊桥匹配已比对。没有将未核验关联改成已知，没有生成或导入地景核验账本。
- 本次为此前 PC-04 缺失的 ZBAA 场景目视与默认来源补证，结论：PC-04 在设施数据库读取和单机场默认场景抽样核对范围内通过；第三方地景兼容性、逐设施精确关联、全大陆覆盖、引导箭头实际运行及完整地图/滑行链仍待相应任务验收。电脑验证 **6/22**，完整产品验收 0/44，`LIVE_MSFS_VALIDATION=NOT_RUN`（完整验收口径）不变。原始截图在用户对话中，未上传仓库；未独立读取/改写电脑端 summary.md，未重跑 SDK 扫描或 CI。本次只补录文档；PC-01 继续由 Muse 处理。

## 2026-12-30 · PC-05 ZBAA 2D/3D 地面图实机部分验证（未通过完整项）

- 环境与输入：继续 PC-04 的 MSFS 2024 ZBAA 默认场景和 PC-03 交付测试包（Host 源 `ffcdb12`、Bridge 源 `96eb471`，未独立读取本次电脑二进制哈希/实际版本）。用户上传原始 `facility-ZBAA.jsonl`（1,920,204 字节、SHA-256 `85756df5d5977c61dced08952761fe9b6540f265a61da4fecc540d85cb949148`），实际读回 complete。转换用原始机场基准点、跑道中心/航向/长度与 SDK 局部米制偏移，经 WGS84 本地切平面投影交叉核对，120 个跑道路径端点的中位横向偏差约 0.786 m、P95 约 1.69 m；5378 条 type=4 路径按实际相邻边合并为 1498 条折线，受现有 2000 要素上限约束；未纳入 417 条停车连接、669 条车辆路径、60 条已单绘跑道的路径，未猜机坪边界/廊桥关联。
- 转换交付 `ZBAA-ground-map.json`（1,203,513 字节、SHA-256 `00bf2ab7ce4876b557e3ba8cc5d2bd203dd41e0f8b9e2494798730781ff7dad7`），3 跑道中心线、1498 路径组合、384 机位点、1 缺失机坪提示，共 1885 可绘几何；原始 JSONL 无采集 UTC，源字段明确 `observedAtUtc=archive read time`（归档读取 2026-12-30T03:40:48Z），不当作实时采集/地景真实性证明。文件及截图留在用户对话，不上传仓库。
- 2D：用户打开旧独立点图窗口空白，无请求文件（未验证其输入/拒绝路径）；改用 2D 地面图导入实际文件，面板显示 1885 可绘，跑道 3/3、路径组合 1498/1498、机位 384/384、机坪缺少可靠几何 0/1，Bridge 新鲜遥测本机符号可见。初次导入视野偏下有裁切；用户点击适配全图、缩小后全图居中可见。大量路径和机位标签重叠，需缩放分级、密度控制及复查初次适配。证据 `image(20261230-033537).webp`、`image(20261230-034237).webp`、`image(20261230-034330).webp`。
- 3D：无厚度时明确自动回退 2D；输入显示尺寸跑道 60 m、路径 20 m、机位点 10 m、厚度 0.5 m（仅统一显示参数，不是实际设施宽度或标高），生成 1885 网格，三类计数与 2D 一致，机坪缺失正确报告；缩放及功能/旋转视角变化可见。3D 显示“本机未显示：Bridge 未连接或无新鲜遥测”，没有将其标为通过；需保持连接及新鲜遥测复测，原因尚未定位。证据 `image(20261230-034420).webp`、`image(20261230-034557).webp`、`image(20261230-034704).webp`。
- 边界：尚未实测自动生成/执行滑行路线、绿色箭头、HUD、转弯/等待点提示、完整图层开关/另存回读等，不能标 PC-05 通过；上述显示尺寸仅演示，未接入实时设施自动地图生成，未声称真实飞行导航。无源码修改和 CI 重跑。PC-04 已验记录 `79ee05a` 在 `e0a7016` 文档被旧文本覆盖，本次恢复 PC-04 已验证状态及完整记录，不改 PC-01 新机制与未验证结论。电脑验证仍 **6/22**（PC-19、PC-15、PC-02、PC-22、PC-03、PC-04），完整产品验收 0/44。

## 2026-12-30 · PC-06 复诵与转频设置实机部分验证（未通过完整项）

- 环境：继续 Windows MSFS 2024 PC 测试，沿用前序 Host/Bridge 测试包；本轮未独立读取二进制版本、哈希或 Windows 版本。
- 证据：用户截图 `image(20261230-035512).png` 显示自动/自动转频且“复诵与转频设置已保存”；`image(20261230-035603).webp` 显示手动点击/手动转频，按指引关闭重开仍保留（未独立核对配置文件或重启应用后的保存）；`image(20261230-035658).webp` 显示按键/自动转频，F9 后“没有已听到且当前无线电一致的待复诵；请使用文字/手动语音”，待复诵无、播报未开始。未配套驾驶舱频率读回截图，不声称本轮实际 COM 无写入已独立证实。
- PC-06 部分实测：自动复诵/自动转频设置保存，手动点击/手动转频模式关闭重开保留，按键复诵/自动转频选项及窗口内 F9 无待复诵指令时拒绝、播报未开始。未验证有真实待复诵指令时的三种成功复诵、全局快捷键、原频道复诵后自动 COM 调谐/活动频率确认与换席，未验证失败保留原席或并席组；完整 PC-06 不勾选。
- 连接体验问题：重启 Host 后 Bridge 路径空白、一键连接要求手动输入已有 Bridge exe 绝对路径（Host 预览包与 Bridge 分离）；后续进入复诵窗口。复诵窗口曾显示“Bridge 进程已变化，旧通话与播报已取消”，原因未定位，不判定已发生意外重启。待修复自动发现/有效配置记忆、合规一体化交付及连接状态反馈。 相关截图 `image(20261230-035321).webp`、`image(20261230-035347).webp`、`image(20261230-035603).webp`。
- 仅补录文档，未修改源码、机场账本或其他验收结论，未重跑 CI。电脑验证仍 6/22，完整产品验收 0/44；PC-01 由 Muse 继续负责。

## 2026-12-30 · PC-07 真实 SimBrief 计划与区调预览部分验证（未通过完整项）

- PC-07 部分实测：正式项目频率计划 0.6.0 加载，空计划拒绝放行；真实 SimBrief 计划 ZBAA→ZGGG、备降 ZGSZ、巡航 36100 ft、38 个 OFP 导航日志点读取成功，呼号 N261SB 与本机 N7378B 不一致时拒绝且当前计划不变；重生成呼号匹配的计划后 sim:user 显示活动计划 #2，手动重选本机会话后航线预览正确读取计划，缺审核航线包时拒绝放行。
- 截图证据：`image(20261230-035943).webp`、`image(20261230-040011).webp`、`image(20261230-040049).webp`（加载、空态与拒绝）；`image(20261230-040253).webp`（尚无计划）；`image(20261230-040336).webp`、`image(20261230-040409).png`（预览、呼号不匹配拒绝）；`image(20261230-040615).png`（活动计划 #2）；`image(20261230-040648).webp`（预览仍无当前计划）；`image(20261230-040838).webp`（重选会话后正确读回并拒绝缺审核包）。仅用户截图，未独立读取用户二进制/日志/导航数据库，不将航点文本当作已校验导航数据。
- 联动缺陷：计划已激活后首次打开路线预览仍报无计划；重新选中 sim:user 后恢复。代码路径中 HostSessionWorkspace.Refresh 清空重建会话集合，MainWindow.RoutePreviewButton_Click 依赖 SessionGrid.SelectedItem；可能导致选择丢失，需保留同一会话选择并防止跨会话误绑定。当前计划放行仍需人工提供项目机场编号、导航版本、进离场席位、审核包及 SHA-256，未实现自动确定逐段 ACC 和频点/真实导航身份校验。
- PC-07 未通过完整项；实际 SID/STAR、AIRAC 兼容、逐段区调、审核通过的放行与改航、FMS/COM 实际执行均待验证。只补录文档，未修改源码/机场映射数据、未重跑 CI；电脑验证仍 6/22，完整产品验收 0/44。
- 主分支 3762987 的文档再次覆盖 5e758f0 中 PC-04/05/06 历史证据及计数；本次恢复完整已验记录，保留 PC-01 新分类和实际 161/270 报告（预计 171/270 仍待新账本重跑），PC-01 不勾选。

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


### 2026-12-31 · PC-01/04/05 实时识别及机场地图回归

正常用户无需扫描或导入映射账本。实机检查：新鲜游戏连接后自动识别机场；机场图、2D/3D 地面图共用设施来源；临时读取失败时提示并重试；切换飞行不得显示旧机场。未完成项目席位绑定时可显示有效设施，但不能虚构席位或许可。未取得实机证据前不增加任何通过数。
