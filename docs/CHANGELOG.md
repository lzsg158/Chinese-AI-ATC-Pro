## 2027-01-01 · LocalTC 一键跑道候选与前方滑行标记

- 适配 runway_use.py 和 taxi_guide.py，两批均复用当前游戏完整设施、实际等待点和已有搜索；地图内黄色箭头、止挡与候选排序，断线/歧义清空；不代表许可。新增三项合成回归，待 CI。

## 2027-01-01 · StormATC 机场地面定位与候选滑行进度

- MIT 算法移植：附近唯一机位、滑行道、路段投影及转向；接入现有 2D 地面图，自动填充空的候选机位、剩余米数和下一转弯。旧遥测、离地、切飞行、歧义与关闭路段不得给出误导性进度；不自动控制、发许可、穿越跑道或修改正式引导。
- 4 个 Core 与 1 个 Host.Core 合成回归；CI/实机以实际验证记录为准。

## 2027-01-01 · LocalTC 滑行路径算法适配

- 移植 LocalTC 实际滑行搜索而非另写最短路；接入现成 2D 地图，用当前机场设施真实索引规划机位至等待点的候选。黄色虚线显示与原绿色引导隔离；保留原许可路径、EFB 不扩展；五个合成回归待 CI，未做游戏验收。

## 2027-01-01 · 独立 EFB 应用本机构建与下降程序审核材料（待 CI / MSFS 验收）

- 新增原创中文 EFB App/AppView 源码、图标、`build-efb-terrain.mjs`（prepare/build/verify/install）。复用官方本机 MSFS 2024 SDK EFB 样板的注册入口、npm 构建和 Copy 包工程，独立命名 `ChineseAiAtcTerrainApp` / `chinese-ai-atc-terrain-efb`，在新工作目录复制 SDK 样板而非修改原文件；支持 SDK Package Tool 构建。校验 layout 文件长度、命名空间、应用协议与图标，安装复制回读 SHA256，拒绝覆盖同名插件或原厂文件。样板结构/入口不兼容时明确失败。统一包仅附原创源码与本机构建工具，不含 SDK 样板、SDK 二进制或预编译 EFB 成品；真实 SDK 构建、游戏加载和响应须在 Windows 实测。
- 复用原有唯一游戏 STAR 航点/过渡匹配，保留完整选定路径坐标、实际程序名称、原始 SDK 归一化限制及唯一 OFP 绑定索引；Host 新增 `HostDescentProcedureReviewMaterial`，要求确切活动计划对象及 SHA256、当前游戏目的地、跑道、单一程序路径及每航段完整高度比对记录。版本不同、未知限制和冲突保留为审核材料，主窗口仅在实时同航班、计划、会话及新鲜遥测条件下显示总结，不注册可信走廊、不签发许可。未改变许可、复诵、COM、交通与独立连续地形/障碍物审核门。
- EFB 生成器补充 SDK 样板包命名、单一内联 Container.use 注册、可选 ContentInfo 元数据、保留本机 SDK API dist/bin 与小写包路径验证；未知结构拒绝，仍待实际 SDK 构建。
- 本轮未新移植第三方 ATC 代码、未删除原业务代码或写入机场、频率、真实程序数据，PC 验收统计不变。新增 7 条 Node 合成 SDK 与包校验回归、1 条 Host.Core 游戏 STAR 审核材料回归；双平台 CI 以实际结果为准。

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

## 2026-12-30 · 恢复 PC-01 跨线程机场识别与管制台接线（待实机验证）

- 12c9922 用户截图显示 ZSSS by-ident WPF 跨线程异常。将 Bridge 设施查询路径固定为实际连接时解析的路径，不再持有 UI 控件回调；恢复 5023b03 已验过的实时结果发布、遥测身份与新鲜度保护、重连/飞行切换缓存失效、ICAO+中文名状态显示。
- 新增真实异步查询形状的 ZSSS 无账本识别与工作区发布回归测试；保留云登录、飞行计划、地图等其他改动。未扫描或改写任何机场数据。CI 及实机复测待完成。

## 2026-12-30 · 云授权通过后首次本机登录失败修复（待 CI / Windows 验证）

- 服务端：查询日志确认认证 HTTP 200、授权 HTTP 403；迁移 `20261230141608_fix_profiles_authenticated_entitlement_read` 恢复仅本人授权只读权限，保留原永久授权，收紧普通角色及注册触发器 RPC 权限。真实数据库角色验证及注册触发器事务测试通过。
- 客户端：原镜像层误以为不存在的本机账号会返回 AccountNotFound；实际返回 InvalidCredentials。现先创建镜像，确认 AccountExists 才恢复密码，核验会话有效性；云密码与本机格式不一致时使用适配的本机凭据。不改变云授权门，保留原账号 ID，不冲掉历史数据；本机存储写入失败时回滚账号/密码的内存变更。
- 新增首次登录、重启及密码变更、密码长度差异、失效会话、存储失败重试回归测试；当前环境无 .NET SDK，等待 CI 构建和 Windows 实际登录验收，不提前标记通过。

## 2026-12-30 · 修 CI #152 飞行计划窗口找不到主题资源（离线，未实机验证）

- 根因：`UnifiedFlightPlanWindow` 根属性与子控件用 `StaticResource Product*`，资源只在 `App.xaml` 合并的 `Themes/ProductTheme.xaml` 里；WPF 回归测试无 `Application` 实例直接构造窗口，主题未加载，`ProductBackgroundBrush` 找不到抛错。生产环境 App 正常加载主题，不受影响。
- 修复：窗口自带 `Window.Resources` 合并 `Themes/ProductTheme.xaml`，根属性 Background/Foreground/FontFamily 改 `DynamicResource`（BAML 加载时根属性先于 Resources 赋值，StaticResource 仍会找不到）；子控件 StaticResource 在 Resources 赋值后创建，正常解析。内嵌 `ManualRoutePanel`/`FlightPlanConfirmationPanel` 构造时尚未加入窗口逻辑树，同样自带合并字典+根 DynamicResource，避免带 context 构造时同类失败。`App.xaml` 主题合并保持不变。
- 验证：Host Release 与 Windows 测试项目 Release 本地构建均 0 警告 0 错误；WPF 测试本机 Linux 无法运行，CI 实跑待推送后确认，未冒充通过。电脑验证 6/22 不回退。本地提交未推送。

## 2026-12-30 · 品牌图标改构建时生成，修 CI 缺图标文件失败（离线，未实机验证）

- 根因：`Assets/app-icon.ico`/`app-icon.png` 二进制推送通道传不了，远程仓库缺文件而 `ChineseAiAtc.Host.csproj` 的 `ApplicationIcon` 与两个 `Resource` 引用它们，CI #146/#149-#151 构建失败。
- 修复：图标二进制移出仓库（`.gitignore` 忽略生成文件），`ChineseAiAtc.Host.csproj` 内联 MSBuild 任务 `GenerateAppIcon` 在 `BeforeBuild` 按原图标几何与配色确定性生成 16/24/32/48/64/128/256 多尺寸 ico 与 256 png（4x 超采样抗锯齿）；`ApplicationIcon`、全部窗口 `Icon="/Assets/app-icon.ico"` 引用不变，任务栏/窗口图标保留。无外部工具依赖，Windows/Linux dotnet 构建均可生成。
- 验证：删图标文件模拟全新检出，Host Release 构建 0 警告 0 错误且图标自动生成；ico 7 个尺寸条目逐个解码正常，png 目视与原图标一致；增量二次构建通过，生成文件不进 git 状态。CI 实跑待推送后确认，未冒充通过。电脑验证 6/22 不回退。本地提交未推送。

## 2026-12-30 · 飞行计划重复入口合并为三步统一窗口（离线，未实机验证）

- 主界面只保留一个「飞行计划...」入口；删除手动计划草稿、SimBrief 导入、飞行计划确认三个独立入口（模块页「手动计划...」改指向统一窗口）。统一窗口按 lin 批准设计图三步：①选择飞机 ②SimBrief 导入或手动输入航路 ③核对并确认（确认按钮与多来源核对在此步）。
- 原三窗口原样转内嵌面板保留全部业务逻辑：`SimBriefImportPanel`（本机 OFP 导入、AIRAC 复核、预览激活）在第②步 SimBrief 页高级折叠区；`ManualRoutePanel`（逐航点草稿编辑、整版差异确认）在手动页高级折叠区，草稿面板只建一次不因切步/换会话重建丢弃；`FlightPlanConfirmationPanel`（四源核对、.pln 导入、差异表、ATC 链路）在第③步，计划变化重新核验规则不变。面板随所选航空器重建以保证会话绑定准确；SimBrief 面板仅在宿主窗口关闭时清理，切标签不取消读取。
- 下拉框显示对象类型修复：主题 ComboBoxItem 模板补 Content/ContentTemplate 绑定；机场/会话/航线等全部下拉选项类型补中文 ToString（机场显示「编号 · 中文名」），不再出现 HostManualAirportChoice/AirportOption 等类型名。
- 验证：WPF Host Release 构建 0 警告 0 错误；Host.Core/Core 测试项目构建通过，vstest 沙箱连不上 testhost（既有环境问题，CI 为准），未冒充测试通过。未实机截图验证，电脑验证 6/22 不回退。本地提交未推送。

## 2026-12-30 · 启动登录窗（正式版先登录，离线，未实机验证）

- 新增启动登录门 `LoginWindow`：塔台背景铺满整窗融合清晰（不模糊）、苹果风无边框毛玻璃卡片、无三页签（登录/注册/找回以文字链接切换）、无手机号文字；账号密码登录/注册/找回接现有本机离线账户（`HostAccountCloudLinkage`/`OfflineAccountService`），注册成功自动登录，会话校验通过才进主界面，未登录关闭登录窗直接退出不进主界面。
- 记住登录（DPAPI）仅家庭模式：启动自动恢复成功直达主界面；网吧/受限模式不读不存记住登录、开关禁用并明示。已认证会话经 `MainWindow` 可选参数传入，主界面与登录门共用同一 linkage。
- 云授权预留 `IHostCloudAuthorizationService`：当前 `HostOfflineCloudAuthorizationService` 如实标注服务器未接通、仅校验本机账号未校验付费授权；未来服务器返回拒绝/不可用时登录门 fail-closed 拦截。纯决策 `HostLoginGate` 新增测试 4 条。
- 验证：WPF Host 构建 0 警告 0 错误；测试项目构建通过，vstest 沙箱连不上 testhost（既有环境问题，CI 为准），未冒充测试通过。未实机截图验证。本地提交未推送。

## 2026-12-30 · SimConnect 依赖彻底解决（自动加载游戏自带组件，离线，未实机验证）

- 许可核实：MSFS 2024 SimConnect.dll/SimConnect.msi 再分发无公开授权确认（DevSupport 多帖未获授权答复），继续禁止打包，清单与打包脚本对 SimConnect.dll/SimConnect_internal.dll/SimConnect.msi 三名 fail-closed。依据与方案见 docs/SIMCONNECT_RUNTIME.md。
- Bridge 不再链接 SimConnect.lib（构建只用官方头文件类型），启动时自动检测运行中游戏目录、注册表/Steam（含多库）/Xbox·Store 安装目录的 SimConnect_internal.dll 并 LoadLibraryExW 动态加载，fail-closed 校验 14 个导出，SDK 副本仅兜底；找不到输出 simconnect_runtime_missing。Host 一键连接启动前先检测，缺失时给验证/修复游戏的合规引导，明示不需手动找 DLL、不需装开发 SDK。PC-01 扫描工具不再暂存复制 DLL。
- 测试：新增 Host.Core 6 条（检测来源优先级/Steam 库解析/缺失引导/一键拦截不启动），Host.Core 全量 640/640（反射运行器，vstest 沙箱受限 CI 为准）；C++ simconnect_loader_test 通过并入 Linux CI；Core/WPF Host/扫描工具构建 0 错误；Bridge 加载段桩头语法检查通过，真实 MSVC/SDK 编译待 CI。
- 边界：未安装开发 SDK 的 Windows 环境一键连接未实机验证，需 lin 新机或卸载 SDK 后实测，不得宣称已通过。电脑验证 6/22 不回退。本地提交未推送。

## 2026-12-30 · UI 第五六七批集成（离线，未实机验证）

- 以最新 main 为基准只集成未合入改动：第五批飞行计划与账户普通流程（38ede29→6d7b6ec）、第六批全入口审计与剩余窗口（9d498cc→f924f35）、第七批计划刷新指纹与许可守卫（2e70d2f→bb19391）；第四批已集成去重跳过（包内 09bb8b0 未重复引入）。CloudBackupWindow 冲突保留第六批标题/最小尺寸与已集成第四批备份逻辑；账户、网吧模式、自动推出、备份业务逻辑未改，电脑验证 6/22 不回退，未建分支。
- 飞行计划变化检测指纹补齐结构化航路数据：RouteAnalysis 元素/航段/限制/SID/STAR 程序引用与 AiInvolved 一并参与指纹，航路-only 变化也触发重新核验。
- 测试：Host.Core 全量 634/634、Core 全量 1954 通过 1 不确定（权限环境 Assert.Inconclusive；反射运行器完整口径，vstest 沙箱受限，CI 为准），WPF Host Release 构建 0 警告 0 错误。本地提交未推送。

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
## 2026-12-30 · PC-01 第三批：扩大扫描分类、批量设施生成与动态识别补强（专项离线批，未通过）

- 新增有效映射 **0**，剩余 **99**；三项计数不变（数据库 270 / 动态识别 171 / 实际可用 171）；PC-01 部分完成、不打勾，电脑验证 6/22 不变。
- `Pc01FacilityAutomation.ClassifyScan`：扩大扫描逐 270 自动分类有效/缺失/冲突/设施不完整/候选待审并标注默认/第三方/原创补充来源；171 继承不重验，扫描消失记回归冲突不静默取消核验；候选三级发现只浮现待审永不自动绑定。
- 设施生成：批量生成整批 fail-closed、补 layout.json 占位、修正机位/滑行路径节点索引；十堰标高未确认仍拒绝生成、不计入计数。第三方登记补全 99 条（2 已核实 + 97 显式 unknown）。
- 动态识别：按名解析、重复标识冲突明示、缓存地景变更竞态与重连失效；Host 接入接口契约写清供主聊天/芝芝协调，未改 Host/UI 范围。
- 测试：PC-01 相关 26/26 通过，构建 0 错误；vstest 本机回环被沙箱拦截，CI 为准。本地提交未推送。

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
- 最终 GitHub Actions [Acceptance CI #114](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201)：[Linux acceptance / job 162631788231](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201/job/162631788231) 与 [Windows acceptance / job 162631787717](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201/job/162631787717) 均 success。Linux 全量 Core **1861/1861**、Host.Core **496/496**（均 0 失败、0 跳过）、Python 11/11、C++ 推出协议通过；Windows Host.Core **496/496**，38 组 Core 定向筛选合计 1162 次通过、1 次跳过、0 失败（组间可能有重叠，不作为独立测试总数），WPF Host Release **0 警告 0 错误**，C++ 推出协议、官方 SDK Bridge 原生编译与打包成功。执行环境没有 .NET SDK，未运行本地 .NET/WPF 测试；XAML XML 解析和 Git 差异检查不是构建/测试通过证据。
- 真实 SimBrief 网络/账号所有权、实际 Windows UI 操作、真实音频、MSFS 2024 与 COM 未验证；`LIVE_MSFS_VALIDATION=NOT_RUN`。不改地图、广播、ATIS、管制区划、账户或数据、PC_VERIFICATION，不引入 X-Plane 或其他平台；2-16 .flt 格式研究阻塞状态不变，无 2-17。统计不变：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44。等待主控验收。

## 2026-12-29 · 2-16 MSFS 2024 .flt 格式调研（功能阻塞）

- 仅提交调研报告及文档。基线 `05d95a3`；官方 SDK 确认 CFG 风格的 FLT 及计划相关节，但两份公开 2024 实际保存样例均无活动航路，终点与航路字段实际语义尚未核实；详见[完整调研与两份样例对照](MSFS_FLT_FORMAT_RESEARCH.md)。
- 按任务卡停止，不新增 FLT 解析器/UI/API/测试，不修改 .pln 四源确认或恢复 .fms。功能状态 BLOCKED / NOT_IMPLEMENTED；无本卡功能 CI 或实机验收，不改变统计。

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

- 代码 `93c3545`：`DestinationIntroductionLibrary` 增 `CreateNational(AirportCatalog)`，按项目 `AirportRecordId` 为全部 270 个机场生成通用到港文案（不含地标）；保留 5 条精修；`DestinationIntroductionService.Sync` 增 `destinationAirportRecordId` 并检测变化；快照/结果/窗口显示机场名与记录 ID。新增 `HostDestinationAirportResolver` 仅使用已核验映射解析 ICAO→记录 ID，`HostDestinationIntroductionDefaults` 合并精修与全国文案并接入 Host 工作区/主窗口。Core 4 项、Host.Core 2 项新测试；Core 1731/1731、Host.Core 456/456、WPF 0 警告 0 错误；CI：GitHub Actions 运行 [52428679790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52428679790) 的 Linux acceptance（job `162182432737`）、Windows acceptance（job `162182433311`）均 **success**。真实 TTS/音频/MSFS 与英文官方译名未验证。下一项 2-10（广播/ATIS 音频、候机楼/登机广播）。

## 2026-12-29 · 2-8 Host 可选自动推出（离线安全编排）与 Bridge PUSHBACK

- 新增严格 `sdk/pushback_protocol.hpp` 与协议测试；Bridge 支持 `PUSHBACK` 命令、事件 140 `TOGGLE_PUSHBACK`、`pushbackResult` 与代次/地面/新鲜度 Guard；不触发电台 TUNE/STANDBY/SWAP 语义。`LiveAirportBridgeHost` 增加私有管道 `RequestPushbackAsync` 与回执等待；Host.Core 新增 `HostAutoPushbackWorkspace`（默认关闭、显式确认、一次尝试、失联/离地/代次变更/接管/语音忙碌中止，运动与完成仅由后续遥测/阶段证据产生），`AtcSession` 记录已核验复诵场景与批准 ID，`HostSessionWorkspace.GetLastCompletedClearanceReadback` 仅暴露该完成事实；WPF 新增 `PushbackWindow` 与“功能页 → 航线与计划 → 自动推出...”入口，主窗口显式组合 Bridge 命令、待复诵、接管与语音状态。
- 本地 Core **1727/1727**、Host.Core **454/454**、WPF Host Release **0 警告 0 错误**；C++ 严格协议测试通过。CI 占位：GitHub Actions 运行 [52410423219](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52410423219) 的 Linux acceptance（job 162120824846）、Windows acceptance（job 162120824329）均 success。真实 MSFS 2024、SimConnect 推移动/事件回执、真实 COM/音频未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`；不改 2-1/2-2 频率数据、不改统计勾选，电脑验证新增 PC-21（3/21 已验证，0 项新增通过）。

## 2026-12-29 · 2-6-R1 复诵快捷键统一与不确定语音人工确认

- 2-6 审查修改：`HostSpeechWorkspace` 增加不确定语音的人工确认事件；`ReadbackWindow` 统一使用无线电面板复诵键，PTT 与复诵分离；主窗口将待确认文本填入输入框并清理失效稿。新增 3 项 Host.Core 回归，本地 Host.Core 447/447、WPF 0 警告 0 错误，[CI #101](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52380875418) 双平台 success；不改 2-5 语义、未进入 2-7、未做真实语音/COM/MSFS 验证，统计不变。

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

- 代码 `6270f9dd11d016fd6c031e57b20379fe316ed157`（`[windows-test]`）。修复四类闭环缺陷：① 激活备用必须复用原始 HandoffOperationContext，当前备用应为已核验的目标频率，而非移交开始时的原始备用；② 原生独立匹配后态提供 ObservedApplied 回执，更新的完整独立电台样本提供结算，再由第三个严格更新的观察供既有 RadioWriteCoordinatorV2 核验；③ 原生电台序列不再随遥测输出/单一回调递增，只有完整新活动/TX、备用与 metadata 观测组进入新序列，结算须全部在发送后采样、同代次且当前 TX 匹配；④ 传输绑定进程实例/Host generation/epoch/原生 generation，私有管道发送前复核并固定原始代次；独立结算先于查询到达时保留至消费，异代次、断连、未知写入不能自动释放/重发。
- [CI #96](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675) 对代码 `6270f9dd11d016fd6c031e57b20379fe316ed157`：Linux acceptance [job 161958826937](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675/job/161958826937) success，Core 1721/1721、Host.Core 421/421，均 0 失败/0 跳过，Python 11/11、便携 C++ 协议通过；Windows acceptance [job 161958827543](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52362806675/job/161958827543) success，Host.Core 421/421、WPF Host Release 0 Warning(s)/0 Error(s)、Core 定向回归（末组合 553 通过/1 跳过/0 失败，非全量）、OFFICIAL_SDK_NATIVE_BUILD=PASS、PACKAGE_STATUS=success。
- 仅 main；2-5 仍待复核（🔄），不宣告验收通过、不进入 2-6、不改变 2-2/2-3/2-4 状态；2-1/2-2 数据/频率、PC_VERIFICATION、44 模块 17/26/1/0、140 追踪项 72/66/1/1、PC 3/20、产品验收 0/44 均保持不变。

## 2026-12-28 — 2-5 Bridge 严格备用/交换与 Host V2 生产电台组合

- 提交 `bc223ba8a023c9f4cc3e7035fc200f16a6a78149`：Bridge 保留 TUNE 规则，新增严格 STANDBY/SWAP 命令、独立 `radioSettlement` 最终结算、COM 能力/状态/频道间隔/电台序列/专用命令映射遥测与事件 128–139；Host.Core 新增 `LiveBridgeRadioControllerV2`、实时 Bridge 传输、生产控制/可用性/航段来源与显式组合根，MainWindow 仅在 `enableLiveBridgeRadioHandoff`/`CreateWithLiveBridgeRadioHandoff()` 显式启用，默认仍失败关闭。
- 本地验证：Core 1720/1720、Host.Core 419/419、Python 11/11、WPF Host Release 0 警告 0 错误；C++ `radio_protocol_test.cpp` 通过。[CI #95](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52325527277)：Linux acceptance job `161830919290` success（Core 1720/1720、Host.Core 419/419、Python 11/11），Windows acceptance job `161830918750` success（Host.Core 419/419、WPF Host Release 0 Warning(s)/0 Error(s)、Core 定向回归、官方 SDK Bridge 编译/链接/打包及 C++ 测试）；真实 MSFS/COM 未执行，`LIVE_MSFS_VALIDATION=NOT_RUN`。

## 2026-12-28 — 2-2 V2 当前移交话术时机

- `dd5c624`：经当前 V2 授权的移交固定生成即时联系话术，已进入爬升阶段的塔台交离场不再输出“起飞后联系”。
- 新增 1 项回归；CI #82 Linux/Windows 均成功，Linux Core 1678/1678、Host.Core 364/364，Windows 官方 SDK Bridge 编译和打包通过。未执行 MSFS 实机。

## 2026-12-28 — R01.04 身份清理 CI 验收完成

- `5c993b5` 将呼号比较改为规范化比较，大小写和首尾空白不会误触发身份清理。
- CI #81 Linux/Windows 双作业通过。Linux Core 1677/1677、Host.Core 364/364、Python 11/11；Windows SDK Bridge 编译和打包通过。
- 仍未声称真实 MSFS 2024 实机验证。

## 2026-12-28 — R01.04 身份变化安全清理

- 呼号变化时撤销旧待复诵、活动播报、待交接和转频授权，防止旧航空器状态作用于新身份。
- 新增身份变化取消事件与 3 项回归测试，并把测试加入 Windows acceptance 定向筛选。
- 这是离线 Core 状态清理，不等于 Bridge 或 MSFS 2024 实机验收。

## 2026-12-28 — 2-2 复审第 2 轮：许可与移交授权边界

- 代码 `17d9ebe`、`5f7d2ba`、`4a8e050`：可信原始解析对象、V2 当前交接授权、会话精确审批消费、拒绝复用与身份变化，内部模板测试不冒充实际授权。新增 9 项回归；Windows 定向包含模板、会话审批及 V2 测试。
- CI #77/#78/#79 双作业均通过；#79 Linux Core 1674/1674、Host.Core 364/364、Python 11/11，Windows 官方 SDK Bridge 编译/打包及离线验收通过。生产审批源未接；不关闭 2-2，不启动 2-3。详见 `HANDOFF.md#latest`。

## 2026-12-17 — R01.10 Windows acceptance failure confirmed
- Exact diagnostic code commit: `b1af803158a877d74c6e413d427e59721e9662ad`. CircleCI Linux SDK and Linux .NET passed; Windows Acceptance failed (workflow `f5abb7bf-7083-4abd-a63f-1546d1af2159`, job `5b0ee8ce-9a23-488c-b6af-60694ceb158f`).
- The available GitHub status exposes only the Windows job-level failure. It does not identify which Windows step failed. The exit code alone is not evidence that the official SDK compiler was reached.
- No source-code fix is made in this record. R01.10 remains open until the authenticated CircleCI failure report and uploaded diagnostics are inspected; no cause is guessed and no acceptance checkbox changes.

## 2026-12-26 — MOD-19 R03.02 无线电面板手动调谐入口（离线范围）
- 新增 `HostRadioTuneRequestBuilder.TryBuild`：从最新 Bridge 无线电遥测校验 COM1/COM2、2 秒新鲜度、可用性、118.000–136.975 MHz/25 kHz 步进与同频拒绝，只生成期望/目标 kHz 请求；不直接改频，仍由 Bridge TUNE/radioResult 校验。
- `RadioPanelWindow` 增加手动调谐区域，操作员显式点击后经 `LiveAirportBridgeHost.TuneActiveFrequencyAsync` 发出请求并显示接受/拒绝或错误；`MainWindow` 传入 Bridge 监督器并修正预选会话键。新增 Host.Core 测试 3 项；本地 Host.Core **336/336**（Core 未改动，最近全量 1588/1588）、WPF Host Release **0 警告 0 错误**；提交 `1e104a9`，CI 运行 [51899198964](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51899198964) 的 Linux、Windows 作业均 success。R03.02/MOD-19 保持 🔄（真实 COM、全局快捷键与实机待验），统计不变（44 模块 17/26/1/0，140 项 72/66/1/1，电脑验证 0/20，完整产品验收 0/44）。

# Changelog

## 2026-12-29 — 2-7 广播文案真实感重做（首版）

- 机长 12 类、客舱 4 类×Purser/CabinCrew、餐食 5 类与 5 个目的地介绍的中英文文案扩写，补充安全与流程信息；新增 `AnnouncementContentTests` 3 项。提交 `0cac680`；CI 占位符：GitHub Actions 运行 [52385578926](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52385578926) 的 Linux、Windows 作业均 success。仅离线和文案范围，不代表真实 TTS/音频/全国覆盖完成。

## 2026-12-27 · 阶段二2-2 主控审查修复（离线 Core）

- 根据主控审查修复 2-2 移交话术：所有指令场景不再无条件追加移交，新增独立 `AtcPhraseologyScenario.Handoff` 与 `AtcPhraseologyHandoffCondition`（`Immediate`/`AfterTakeoff`/`AfterLanding`/`AfterEstablished`/`AfterGoAround`）；`AtcPhraseologyTemplateRequest.HandoffCondition` 可显式指定时机，起飞/落地/进近/复飞上下文强制对应条件前缀，不允许“立即联系”绕过。
- 自然终点识别：最后一段且未声明移交时 `AtcPhraseologyResult.IsNaturalRouteEndpoint=true`，指令或 `Handoff` 仅提示“当前已是本航线最后管制段，无后续移交，等待进一步指挥”，不报 `NEXT_SEGMENT_UNAVAILABLE`、不要求人工接管；声明移交但缺下一段、交接链不一致或解析不可用时才降级并报 `HANDOFF_CHAIN_MISMATCH`/`NEXT_SEGMENT_UNAVAILABLE` 等。进跑道等待、穿越跑道、取消许可、推出缺滑行数据、普通区调指令、落地许可、复飞报告均不附带移交。
- 同步 `docs/ATC_PHRASEOLOGY.md` 与黄金链路测试；`AtcPhraseologyTemplateTests` 由 14 项增至 **17 项**（自然终点、声明移交缺失、非移交指令、条件移交/复飞上下文回归及黄金链路指令/移交分离校验）。本地：定向 17/17；Core **1659/1659**、Host.Core **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 代码提交 `d103a7ea5271384671a0fab12f4410120aacb492`（`[windows-test] 阶段二2-2：解耦话术移交并修复自然终点`）；GitHub Actions 运行 [52137908090](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52137908090)：Linux acceptance 作业 `161219768977`、Windows acceptance 作业 `161219769245` 均 **success**（运行 conclusion `success`）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。未改 Host/UI/数据/统计/PC_VERIFICATION，未做 PC 验证。

## 2026-12-27 · 阶段二2-2 现实 ATC 话术模板层（离线 Core）

- 范围：新增 Core 离线中文 ATC 话术模型/服务、与阶段二 2-1 现实管制单位链的交接联动及测试；保留旧 `AtcResponseEngine.Generate` 公开行为和字段兼容。未改 Host/UI/`AtcSession`/会话状态机/账户/广播/安装/统计，未改 `data/frequency-plan.json`、`data/real-atc-airspace.json` 或 2A-2 数据/模型/生成器，未导入真实频率，未做 2-3，未做 PC 验证。
- 新增 `src/ChineseAiAtc.Core/Models/AtcPhraseologyModels.cs`：场景、状态、行类型、输入/输出、`ReportedValues` 与 `AuthorizedValues`、结构化 `SafetyNote`、稳定问题码；`AtcPhraseologyIssueCodes` 覆盖空请求、许可上下文缺失/未验证、各许可字段缺失、路由与下一段不可用、复诵输入无效、禁播文本等。
- 新增 `src/ChineseAiAtc.Core/Services/AtcPhraseologyTemplateService.cs`：`Generate(AtcPhraseologyTemplateRequest?)` 纯离线确定性格式化。仅 `ClearanceValidationStatus.ValidatedForControllerReview` 上下文可作为授权；`Reported*` 只用于复述/提示，永不作为许可依据；覆盖放行、推出/滑行、进跑道等待/起飞、离场、区调、进近/着陆、复飞/取消、复诵纠错及信息类共 8 大类场景；缺关键字段输出“数据不完整/待核实/保持”并带问题码，不猜测数值或编造下一单位。
- 2-1 联动：不硬编码单位名或频率；调用方以 `data/frequency-plan.json` 加载 `FrequencyPlan` 调用 `RealAtcRouteResolver.Resolve`，再把结果与 `CurrentSegmentIndex` 传入；下一段存在时生成“联系{单位}，频率{频率}”移交行及 `NextController`/`NextFrequency` 复诵项；解析不可用/Issues 非空/无下一段时不生成联系下一单位话术，降级为待人工接管。两条样板航线（含广州区调/长沙区调多段内部移交）可由数据驱动跑通。
- `AtcResponseEngine.GeneratePhraseology(AtcPhraseologyTemplateRequest?)` 委托新服务；旧 `Generate` 与旧意图测试全部通过。对外 Lines/Text 阻止“城市级 ACC/项目模拟/模拟频率/这不是许可”，来源/安全说明仅进入 `SafetyNote` 与结构化字段。
- 新增 `tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs` **14 项**（黄金链路、数据驱动、缺字段/空上下文/未授权/未知航线/无下一段、复诵纠错、禁播文本、确定性）。本地验证：定向 14/14；Core **1656/1656**、Host.Core **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 新增 `docs/ATC_PHRASEOLOGY.md`（模板范围、缺数据降级规则、2-1 联动、已知限制），同步 `docs/API_REFERENCE.md`、`docs/TESTING.md`、`docs/DEVELOPMENT_STATUS.md`、`docs/HANDOFF.md`。
- 代码提交 `021add21e1fac4a760a6002d0bc41b09176261c0`（`[windows-test] 阶段二2-2：新增现实 ATC 话术模板层`）；GitHub Actions 运行 [52134079584](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52134079584)：Windows acceptance 作业 `161207503655`、Linux acceptance 作业 `161207503826` 均 **success**（运行 conclusion `success`）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。仍未接 Host/UI/COM/MSFS/语音/网络，未完成 2-3。

## 2026-12-27 · 阶段二2-1 真实管制区划与航线链数据层（离线 Core）

- 范围：只新增 Core 真实管制区划/航线链数据、模型、校验器、解析器和测试，以及文档；不改 Host/UI、ATC 引擎、`data/frequency-plan.json` 或 2A-2 既有模型/生成器，不改账户/广播/安装/统计与追踪项，不改 PC_VERIFICATION，只使用 main，不导入真实频率或编造现实单位。
- 新增 `data/real-atc-airspace.json`（schemaVersion 1、planVersion 0.1.0、origin `project-authored-fictional`）：仅覆盖北京首都 `CN-APT-0017`→上海虹桥 `CN-APT-0074`（10 段）与广州白云 `CN-APT-0033`→长沙黄花 `CN-APT-0035`（11 段）两条样板航线；22 个单位（3 个地区空管局 + 19 个管制单位）、21 个内部移交段、21 个项目自有频点（25 kHz，全部来自 frequency-plan 未占用信道并避开保留频点）。广州区调/长沙区调各用两个内部段与不同频点表达多段移交，对外显示真实单位名；官方扇区编号/边界未核实不编造。数据内 `unverifiedItems` 记录官方扇区、真实 AIP 频率、席位合并细则、程序/高度/雷达引导及未覆盖航线。
- 新增 `src/ChineseAiAtc.Core/Models/AtcAirspaceModels.cs`、`Services/RealAtcAirspaceJson.cs`、`Services/RealAtcAirspaceValidator.cs`、`Services/RealAtcRouteResolver.cs`：校验非法单位/重复 ID/空链/来源/项目机场 ID/城市级 ACC 冒充/频率冲突（含与 2A-2 全部机场与 ACC 频点冲突）及保留/重复频点；解析器按起降项目机场 ID 返回完整有序链，未覆盖返回 `Unavailable`+`ROUTE_NOT_VERIFIED`（不可用/待核实），空计划/非法计划/ICAO 均明确降级问题码且不抛异常、不依赖扫描/网络/Bridge/COM/第三方机模；相同输入结果确定。
- 新增 `tests/ChineseAiAtc.Core.Tests/RealAtcAirspaceTests.cs` 9 项，覆盖两条航线顺序、区调多段移交、未知航线不编造、ICAO 拒绝、缺失/非法计划不崩溃、频率冲突检测、非法数据拒绝、确定性；测试项目复制新数据文件。Core 全量 **1642/1642**、Host.Core **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 新增 `docs/ATC_AIRSPACE.md`（层级、数据格式、公开来源链接、解析规则、与 2A-2 的关系、未核实项清单），同步 `docs/API_REFERENCE.md`、`docs/TESTING.md`、`docs/DEVELOPMENT_STATUS.md`、`docs/HANDOFF.md`。
- 2A-2 的城市级 ACC 保留不删，仅在文档与数据注释中说明它是项目服务区网络，不是现实区调，不得作为本层现实管制链来源；本层频率不与 2A-2 冲突。
- 提交 `7cb71ae9209f79b370832f3fbe31e4c57d68fc04`（`[windows-test] 阶段二2-1：新增真实管制区划与航线链数据层`）；GitHub Actions 运行 [52127075405](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52127075405)：Linux acceptance 作业 `161184993737` 与 Windows acceptance 作业 `161184994097` 均 **success**（运行 conclusion `success`）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。未做 2-2 及真实空域几何/ATC 话术/Host 接线/MSFS/COM/网络/PC 验证。

## 2026-12-27 · 阶段一2A-2 区调多扇区结构与相邻关系

- 范围：按任务卡 2A-2 扩展 Core 频率计划、校验器、逐段解析与服务层；仅为版本字符串修改 Host `RoutePreviewWindow.xaml(.cs)`，不改 UI 布局/行为；不改 ATC 引擎、Host 会话状态机、账户/安装/云/广播/COM/MSFS/网络；不改 44 模块/140 追踪项统计与 PC_VERIFICATION，不导入真实频率或真实空域几何。
- `tools/generate_national_frequency_plan.py`：7 个区域枢纽城市各 4 个 ACC 扇区、其余 260 个城市各 2 个，共 548 个；主扇区 `ACC-{cityId}` 保留 2A-1 ID/名称/频率（兰州主扇区仍为 130.000 MHz），新增扇区 `-S2`/`-S3`/`-S4` 名称非空可区分；按既有城市邻接（枢纽—辐射 + 七枢纽环）生成同城两两相邻、相邻城市完全二部图、对称且无自环/重复的相邻关系，`handoffTargetSectorIds` 覆盖全部相邻扇区，为每个有向相邻对生成新路线 ID；旧 2964 条路线全部保留。新增 ACC 频率使用固定种子确定性分配，COM1/25 kHz/130.000–136.975 MHz；主扇区 267 频点全局唯一且不变，同城与相邻扇区不重复，非相邻允许复用；保留 121.500/122.800/123.450 与 1A 兜底 7 频点不分配。`planVersion=0.6.0`、固定 `updatedAt=2026-12-27T12:00:00Z`，两次生成字节一致，SHA-256 `fd1cc38a9b7fd27ee9ff12306456429c9fb8e6b3b0ed15d7fe0ce9379c7ecc45`；`.gitattributes` 固定该 JSON 为 LF，修复 Windows checkout CRLF 导致哈希校验失败。
- `data/frequency-plan.json`：548 ACC 扇区、267 城市、270 机场、1620 逻辑席位、1350 机场通信组、1898 个启用通信频率（1350 机场组 + 548 ACC；含 270 个 APRON 共享行共 2168 个启用逻辑频率行）、7418 条交接路线（2430 机场/终端 + 4988 ACC，原 2964 全部保留）；全国不同频道值 668，ACC 不同频道值 273；全部项目原创虚构频率，不对应真实频率/空域。
- Core：`FrequencyPlanValidator` 新增 schema v2 多扇区校验（主扇区存在启用有效、扇区 ID 归属与不重复、相邻对称/无自环/无重复、同城互邻、handoff target 必须相邻且有对应有向路线、同城/相邻频点不重复、主扇区频点全局唯一）；`FormalFrequencyRouteResolver` 版本 0.6.0；`FlightPlanAccRouteResolver` 新增可选逐段 `sectorClaims` 与 `ResolvedAccSectorLeg.UsedDefaultPrimarySector/SelectionBasis`，未声明时多扇区确定性采用主扇区并标注“默认主扇区，未确定具体扇区”，主扇区禁用/无效报错不换扇区；`InitialStationAssignmentService` 与 `BasicFrequencyFallbackService` 的 Center 角色同样只以主扇区作城市级默认并明确标注，主扇区不可用时保留不阻断兜底/报错；`FrequencyPlanCoverageReportTests` 等同步 0.6.0/548/1898/7418。
- 测试：Core **1633/1633**、Host.Core **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）；未做 UI 截图或 PC 验证。
- 代码提交 `b9ca2bba4ec2a81fa033746f8447db0af77175ed`（前序提交 `33d2d28` 因 Windows CRLF 哈希失败，由本提交修复）；GitHub Actions 运行 [52119014887](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52119014887) Windows acceptance 作业 `161159296186`、Linux acceptance 作业 `161159296489` 均 **success**（run conclusion success）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。未改 2A-1 已有主扇区频率/路线语义；真实空域几何、自动扇区判定、MSFS/COM/网络、UI/实机验收仍待后续；等待主控审查。

## 2026-12-27 · 阶段一2A-1 全国频率分角色重编（去顺序化）

- 范围：按任务卡 2A-1 重编全国原创频率；主控补充允许最小修改 `FormalFrequencyRouteResolver` 的版本常量/注释/错误文案 0.4.0→0.5.0、Host 静态版本文字（`RoutePreviewWindow.xaml`、`RoutePreviewWindow.xaml.cs`、`README.md`）及当前生效文档版本同步；只同步版本/文案，不改解析逻辑或界面布局。未改统计、PC_VERIFICATION、44/140 状态；未接真实频率、COM/MSFS 或网络，未做 2A-2 扇区结构。
- `tools/generate_national_frequency_plan.py`：固定种子 `20261227` + 角色/地区标签 SHA-256 派生洗牌；按角色划分频段（TWR 118–119.475、GND/APRON 119.5–120.975、DEL 121–122.475、DEP 122.5–123.975、APP 124–129.975、ACC 130–136.975 MHz），分配前按项目 ID 排序，ACC 必须包含 130.000 MHz、其余信道洗牌后与城市 ID 配对且整体不连续（当前 130.000 分给兰州 CN-CITY-0043，不固定给排序首个）；把 121.500/122.800/123.450 与 1A 兜底 7 个频点 126.500/126.600/126.700/126.800/126.900/127.000/127.100 显式列入不分配清单。输出 `planVersion=0.5.0`、固定 `updatedAt=2026-12-27T12:00:00Z`，两次生成字节一致（SHA-256 `b78cf59235e761f924d136b8cc83013b2bf2229b49938e5abb11828d02c5a630`）；结构与计数保持 7 地区/267 城市/270 机场/1620 逻辑席位/1350 通信组/267 ACC/2964 路线。
- `data/frequency-plan.json`：重编 1617 个启用频率；按角色唯一频道值 TWR 60、GND 60、APRON 60、DEL 59、DEP 58、APP 158、ACC 267，全国不同分配值 662；各模拟大区启用值唯一（DB 168、HB 221、HD 311、XB 144、XJ 168、XN 341、ZN 264）；保留及 1A 兜底频点 0 使用。数据仍为项目原创虚构频率，不对应真实空域/电台。
- 测试：`NationalAirportFrequencyPlanTests` 新增 3 项（结构/计数保持、角色频段与 10 个保留频点未分配、按项目 ID 排序的 ACC 不递增）；同步版本断言 0.5.0 与重编后的路线/预览频点，不弱化断言。`FormalFrequencyRouteResolver` 版本常量/文案与 Host 静态版本文字同步 0.5.0。
- 验证：Core 全量 **1622/1622**（新增 3 项）、Host.Core 全量 **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 代码提交 `56189558aca5c478abc7592680a03668edc59555`（`[windows-test] 阶段一2A-1：全国频率分角色重编（区域唯一、去顺序化）`）；GitHub Actions 运行 [52113250538](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52113250538)：Windows acceptance 作业 `161140885860` 与 Linux acceptance 作业 `161140886078` 均 **success**（运行 conclusion `success`）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。2A-2 扇区结构/相邻关系与后续真实验证仍待后续任务。

## 2026-12-27 · 阶段一1C 飞行计划确认 Host 离线接线

- 范围：阶段一 1C 仅做离线 Host.Core 工作区、WPF“飞行计划确认”窗口与 MainWindow 入口；不改 ATC 引擎、会话状态机、无线电/COM 面板、广播、账户、安装、云备份、数据文件或映射，不改 44 模块/140 追踪项状态与统计，不改 PC_VERIFICATION；不解析任何 .pln/.flt/FMS 原始文件，不联网、不调用 SimConnect。
- 新增 `src/ChineseAiAtc.Host.Core/HostFlightPlanConfirmationWorkspace.cs`：包装 1B `FlightPlanConfirmationService.Confirm`，提供输入、刷新 `Refresh`、`UpdateInput`、选择来源 `SelectSource`、显式确认 `ConfirmSelectedSource`、`LoadAirports(dataDirectory, frequencyPlan)`；换计划/换机场/刷新/会话变化均清空已确认状态；显式选择后仅保留选择、确认时才生成已确认结果；所选来源不可用时保持未确认、不自动切换并保留 `SELECTED_SOURCE_UNAVAILABLE`；未确认时 `Result.AtcBinding` 为安全降级占位（不暴露可当正式计划使用的 ATC 链路），只有 `ConfirmedAtcBinding`/`ConfirmedPlan` 在显式确认后可读；结果仅保存在内存，关闭窗口不保留。
- 新增 `src/ChineseAiAtc.Host/FlightPlanConfirmationWindow.xaml(.cs)`：顶部显示当前会话/机模键、SimBrief 是否存在及是否已接受、频率计划缺失降级提示；起降机场从项目机场目录/频率计划显式选择“项目编号 + 名称”，不按 ICAO 猜编号，允许不选并按降级显示；三张来源卡显示状态、缺失字段、问题码、AIRAC 周期、来源披露（真实界面的 FMS/MSFS 未提供时显示“适配器未接入/未提供”，不伪造）；差异 DataGrid；状态区显示待确认/多源一致但待确认/已确认/降级及人工/雷达引导说明；按钮刷新、选择来源、确认所选来源按可用性启用；未确认时隐藏 ATC 链路，确认后显示已确认计划摘要与 ATC 链路并明确标注“正式计划”或“基础兜底（非完整正式计划、非真实频率）”或降级，永不触发 COM、无线电、交接或 ATC 会话动作。
- `MainWindow`“航线与计划”工具组新增“飞行计划确认...”入口：使用当前选中会话的 `aircraftKey`，通过 `HostSessionWorkspace.GetActiveFlightPlan(aircraftKey)?.Plan` 传入已接受计划；频率计划沿用 `HostCoverageWorkspace.DefaultDataDirectory` 的 `frequency-plan.json` 加载，读不到/损坏传 null，机场目录沿用 `HostCoverageWorkspace` 默认数据目录；刷新/选择/确认不写文件、不联网、不改 Host 会话状态。
- 新增 `tests/ChineseAiAtc.Host.Core.Tests/HostFlightPlanConfirmationWorkspaceTests.cs` 7 项：无会话/无计划 Degraded 不抛且未确认不暴露 ATC 链路；仅已接受 SimBrief 时待确认，未选机场编号确认后 Degraded+AIRPORT_ID_MISSING，选起降项目编号并确认后才允许 ATC 链路（无路线声明时基础兜底并标非真实频率）；SimBrief+FMS 实质差异、显式选 FMS 只确认 FMS、换机场/刷新回到未确认；显式选择不可用 FMS 保持未确认且保留 SELECTED_SOURCE_UNAVAILABLE；频率计划缺失时确认后 ATC 绑定降级不崩；未确认时不提供正式/兜底 ATC 链；项目机场加载 270 条且不从 ICAO 猜编号。
- 验证：Host.Core 全量 **364/364**（新增 7 项；由 357 起）、Core 全量 **1619/1619**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图验证。
- 提交 `da2c42175fd2fa54e7dfe8cfe5d0460cbdf344f3`；GitHub Actions 运行 [52109578723](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52109578723)：Windows acceptance 作业 `161129198088` 与 Linux acceptance 作业 `161129198383` 均 **success**（运行 conclusion `success`）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。1C 仅为界面/工作区离线接线；真实 .pln/.flt/FMS/机模文件解析、FMS/MSFS 世界导航适配器、导航数据库身份验证、真实 COM/MSFS 与 PC-15/PC-16 界面人工验收仍待后续。

## 2026-12-27 · 阶段一1B 退回修复（离线 Core）

- 修复 `FlightPlanConfirmationService.cs` 确认逻辑：只有 `request.SelectedSource == null` 时，唯一可用源才允许凭 `OperatorConfirmed=true` 确认；显式选择不可用来源时保持未确认、`SelectedSource=null`、`ConfirmedPlan=null` 并保留 `SELECTED_SOURCE_UNAVAILABLE`，不会切换到其他来源。
- 修复 `EvaluateSimBrief` / `SimBriefRoutePlanBuilder`：缺项目机场编号时不再把 SimBrief ICAO 当作 `OriginAirportRecordId`/`DestinationAirportRecordId`，改走新增 `SimBriefRoutePlanBuilder.BuildNavigation(plan, navigationVersion)` 仅提取航点、不构造 `RoutePlan`；SimBrief 快照仍可作导航源，但 ATC 绑定保持 `Degraded`、`AIRPORT_ID_MISSING`、无 `FormalRoute`/RoutePlan，`BuildRoutePlanForAtc` 也先校验项目机场编号。
- 测试新增 3 项：显式不可用来源 + `OperatorConfirmed` 组合不确认且保留问题码；缺项目机场编号（全缺/单缺）时 SimBrief 仍可用、AtcBinding 降级与 `AIRPORT_ID_MISSING`、`BuildNavigation` 返回无 `Plan` 航点；`SimBriefRoutePlanBuilder.BuildNavigation` 不伪造 `RoutePlan`。Core 全量 **1619/1619**（服务测试 13、构建器测试 8）。
- 其余本地验证：Host.Core **357/357**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 提交 `ec7760ba313753816316dc623094377685fa6397`；GitHub Actions 运行 [52107494545](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52107494545) Linux acceptance job `161122569959`、Windows acceptance job `161122570238` 均 success。未改 UI/Host/数据/统计/PC 验证。

## 2026-12-27 · 阶段一1B 四源飞行计划确认与降级（离线 Core）

- 范围：仅新增 Core 层四源飞行计划确认服务与测试，不解析原始 .pln/.flt/FMS/机模二进制文件，不接 Host/UI、不改 Host 状态机/ATC 引擎/账户/广播/安装/数据文件，不联网、不读 Bridge/COM/MSFS，不新增频率/席位/程序。
- 新增 `src/ChineseAiAtc.Core/Models/FlightPlanConfirmationModels.cs`：四源标识 `FlightPlanNavigationSourceKind`（SimBrief/AircraftFms/MsfsWorldNavigation）、确认状态 `FlightPlanConfirmationStatus`（Degraded/NeedsConfirmation/Consistent/Confirmed）、问题严重度、ATC 来源，以及标准化航点/快照、请求、来源快照、差异、已确认快照、ATC 绑定与结果模型。
- 新增 `src/ChineseAiAtc.Core/Services/FlightPlanConfirmationService.cs`：纯函数、确定性、离线 `Confirm(FlightPlanConfirmationRequest?)`。直接复用现有 `SimBriefRoutePlanBuilder` 与 `FormalFrequencyRouteResolver`，正式频率数据缺失时调用 1A `BasicFrequencyFallbackService` 并标注“正式计划/基础兜底/降级”；不补造航路点/坐标/程序或频率。无源、空输入、null、缺起降机场/航路点均返回 Degraded 与人工/雷达引导降级说明，不抛异常。多源差异逐项列出字段、双方来源与值、是否实质；只有显式选择来源（或单可用源经显式确认）才生成 ConfirmedPlan，`NavigationIdentityValidated=false`；航线/程序/AIRAC 状态保留未验证语义，AIRAC 不一致或未知仅记 Warning 不阻断；空机场项目编号返回 `AIRPORT_ID_MISSING`。
- 新增 `tests/ChineseAiAtc.Core.Tests/FlightPlanConfirmationServiceTests.cs` 11 项：多源一致与确定性；航点顺序/起降机场/跑道/巡航高度差异；显式选择 FMS/MSFS 形成对应已确认计划且多源未选来源不确认；单源初步计划与显式确认；全缺失/半缺失降级与引导；AIRAC 不一致/未知非阻断；无坐标/异常航点问题码；正式 ATC 链；缺席位 ATC 基础兜底与确定性和非真实频率标注；空机场编号；ATC 数据不生成航路点。
- 验证：Core **1616/1616**、Host.Core **357/357**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 提交 `f89d8e9c435d79866ac4c3a894657f75b3ff76af`；GitHub Actions 运行 [52097244828](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52097244828) 的 Linux acceptance（job `161089656600`）与 Windows acceptance（job `161089656857`）均 success。
- 统计不变：44 模块 17/26/1/0；140 追踪项 72/66/1/1；电脑验证 3/20；完整产品验收 0/44。1C Host/UI 接线、真实数据解析、真实 COM/MSFS 与导航数据库身份验证仍待后续任务/电脑验证。

## 2026-12-27 · 阶段一1A 基础兜底数据与缺数据不阻断（离线 Core）

- 对应追踪项：MOD-04/R17.04 为主，关联 MOD-03/R02.05、MOD-19/R03.07 子范围；仅实现阶段一 1A，不改 1B、ATC 话术/广播/自动推出/UI，不标记任何追踪项完成。
- 只读审计：现有正式频率计划已覆盖 270 机场、267 城市/ACC、1620 逻辑席位（1350 通信组/标准席位）、1617 启用频率、2964 交接路线，校验 0 错误 0 警告；完整正式路径由既有 `FrequencyPlanCatalog`/`FormalFrequencyRouteResolver` 解析，无需重造。真实缺口是缺少计划/专属席位/频率/区调/交接边时没有独立的项目原创通用角色与频率池、没有有序默认链、没有结构化来源与降级标识，空计划/未知机场会要求调用方先有有效正式数据。
- 新增 `src/ChineseAiAtc.Core/Models/BasicFrequencyFallbackModels.cs`、`src/ChineseAiAtc.Core/Services/BasicFrequencyFallbackService.cs`：7 个 `project-authored-fictional` 通用角色（DEL 126.500、APRON 126.600、GND 126.700、TWR 126.800、DEP 126.900、APP 127.000、CTR 127.100 MHz，COM1/25 kHz，与正式计划 1617 个启用频率无交集）。`ResolvePosition` / `ResolveOrderedChain` 只读、确定性、纯离线，完整正式数据原样走原路径；仅在缺失处填充“基础兜底”或“降级”结果并给出稳定问题代码，不依赖 PC-01 扫描、MSFS 映射、网络、Bridge/COM 或第三方机模。未改动 `data/frequency-plan.json` 或任何现有正式数据。
- 新增 `tests/ChineseAiAtc.Core.Tests/BasicFrequencyFallbackTests.cs` 5 项：缺席位/停用席位/停用频率来源标识；缺区调与交接边的有序默认链；270 机场起飞/降落完整正式链不被兜底覆盖；空计划/未知机场/不支持席位不崩溃且明确降级；重复解析确定性及兜底池与正式频率无交集。
- 验证：Core **1605/1605**、Host.Core **357/357**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 提交 `a557ba4deeaff2b3283e9c6024b307033a710cd9`；GitHub Actions 运行 [52071916737](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52071916737) 的 Linux acceptance（job `161008491728`）与 Windows acceptance（job `161008491999`）均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。1B 四源飞行计划确认、Host 接线、ATC 真实化与真实 COM/MSFS 验证仍未开始/待验证。

## 2026-12-27 · 主控制台与登录界面按设计图重做（离线 UI）

- 按用户提供的 `主界面.png`、`登录.png`、`背景.webp`（Muse 生成设计稿）重做 Host 界面：`MainWindow` 改为无系统边框的深蓝控制台，左侧品牌/搜索/概览/五组功能入口/连接与网吧模式开关，右侧“管制台”含连接、当前机场、当前席位、电台、接管状态卡、通话记录区、蓝色 PTT 按钮、复诵 F9 / 转频 F10 入口与输入栏；原有全部功能按钮、会话/交通/诊断/环境控件保留在工具抽屉中，并支持侧栏搜索与分组切换。
- `AccountWindow` 按登录图更新：塔台照片背景、ATC 圆标、标题、玻璃登录卡片、用户名/密码输入、绿色“记住用户名和密码（本机）”开关、忘记密码与立即注册入口、底部未登录状态条。
- 背景资源：`Assets/login-background.png` 使用用户提供的塔台图；`Assets/main-background.png` 由用户提供的 `背景 (1).webp` 转 PNG 并加入 `ChineseAiAtc.Host.csproj` 的 Resource。
- WPF Host Release **0 警告 0 错误**；窗口拖动、最小化/最大化/关闭、侧栏搜索与工具分组已接线；Core/Host.Core 未改动（最近 Core 1600/1600、Host.Core 357/357）。提交 `2b22fbb`；GitHub Actions 运行 [52051974339](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52051974339) 的 Linux acceptance（job `160944920137`）与 Windows acceptance（job `160944920456`）均 success。。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。界面人工/视觉验收仍需 PC-15/PC-16。


## 2026-12-27 · MOD-39 深蓝图塔台登录界面重做（离线）

- 按设计图重做 `AccountWindow`：无边框深蓝塔台背景（`src/ChineseAiAtc.Host/Assets/login-background.png`）、ATC 圆标、用户名/密码表单、记住勾选、忘记密码、主按钮、立即注册与返回登录链接、白色未登录/已登录状态条；保留登录/注册/找回密码三态、密码占位、窗口工作区收缩和滚动。
- 账号核心未改：任意用户名注册即登录、离线账号持久化、用户名找回密码、DPAPI 记住登录；WPF Host Release 0 警告 0 错误、账户测试 10/10、Host.Core 最近 357/357。提交 `23e69dc`、`fe53811`，CI 运行 [52041371012](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52041371012) 结果 Linux acceptance、Windows acceptance 均 success。统计不变（44 模块 17/26/1/0，140 项 72/66/1/1，电脑验证 3/20，完整产品验收 0/44）。

## 2026-12-27 · R01.04 当前机场自动识别与项目频率数据加载

- 新增 `HostCurrentAirportWorkspace`：基于已核验 MSFS 映射账本和 5 海里内、10 秒新鲜的本机遥测识别当前机场，歧义/过期/未审核/范围外均明确返回状态；识别后自动加载项目原创席位、城市 ACC 扇区与相关交接路线，不自动换席或改 COM。
- 新增 `HostAirportMappingLedgerStore`：优先加载 `%LOCALAPPDATA%\ChineseAiAtcPro\msfs-airport-mapping.json`，校验失败明确提示并回退内置基线；当前基线 0/270 已核验，不会猜测机场。`MainWindow` 仪表板与“当前机场...”窗口接入。Host.Core 测试 357/357、WPF 0 警告 0 错误；提交 `7c97016`，CI 运行 [52031294848](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52031294848) Linux acceptance、Windows acceptance 均 success。统计不变（44 模块 17/26/1/0，140 项 72/66/1/1，电脑验证 3/20，完整产品验收 0/44）。

## 2026-12-27 · R01.04 Bridge 机场清单行步长修复与 PowerShell BOM

- 修复 PC-01 机场清单解析：`sdk/inventory.hpp` 接受 36/40/41 字节行步长（36 数据字节+可选尾部），新增 `rowStride()` 与 `decodeAirportInventoryRow`；`sdk/bridge.cpp` 按固定偏移解码，不再使用编译器 `sizeof` 作为行宽。新增 41/40 步长与字段偏移离线断言；`sdk/README.md` 更新。
- 为 5 个含中文 `.ps1` 补 UTF-8 BOM，修复 Windows PowerShell 5.1 中文源码解析失败。本地 `g++` 离线断言通过；提交 `27253a0`（CI [51988741570](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51988741570) 两作业 success）、`ad2d21b`（CI [51989203673](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51989203673) 两作业 success）。
- PC-01 首次电脑验证（2026-12-27）因该缺陷未通过：74 包全拒、`sdk_timeout`，未产生扫描 JSONL/账本；证据 `C:\PC-evidence\PC-01-20261227\`。PC-01 保持 ☐，电脑验证仍 3/20，完整产品验收 0/44；待新 Bridge 复测。

## 2026-12-27 · MOD-39 找回密码、离线账号持久化与记住登录（离线参考）

- 用户要求保留找回密码并开发“记住登录用户名和密码”。`OfflineAccountService` 新增可选 `accountStorePath`：`%LOCALAPPDATA%\ChineseAiAtcPro\offline-accounts.json` 持久化离线参考账号（仅 PBKDF2-SHA256 盐/哈希与显示名，不存明文密码），启动加载、注册/验证/找回后原子写回。Username 找回无需手机号/邮箱/验证码：重设密码、标记已核实并撤销该账号全部会话；未知用户名/短密码/空用户名分别返回明确拒绝。
- 新增 `AccountRememberStore`（Windows DPAPI `CryptProtectData`/`CryptUnprotectData` 当前用户范围）保存 `account-remember.json`；`AccountWindow` 新增“找回密码”页签与“记住用户名和密码（本机）”选项，成功登录/注册后勾选才加密保存，关闭重开自动填入；取消勾选或找回成功后清除；DPAPI 失败不保存并提示；会话令牌仍仅窗口内存。Core 手机/邮箱渠道与验证仍在边界内保留。
- 新增 `UsernameRecoveryAndAccountStorePersistAcrossRestart` 测试；账户测试 10/10；本地 Core **1600/1600**、WPF Host Release **0 警告 0 错误**；提交 `1536a23`，GitHub Actions 运行 [51986957321](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51986957321) 的 Linux、Windows 作业 的 Linux、Windows 作业均 success。统计不变：44 模块 17/26/1/0，140 项 72/66/1/1，电脑验证 3/20，完整产品验收 0/44；真实云账号、真实身份找回、DPAPI/Windows 实机与 PC-16 仍待验证。

## 2026-12-27 · MOD-39 统一任意用户名注册登录（离线范围）

- 用户要求取消手机号登录；`AccountChannel` 新增 `Username`（去首尾空白、1–32 字符、拒绝控制字符，任意用户名），Host 账户窗口只保留登录/注册两态与用户名/密码/显示名，移除渠道、验证码与找回密码输入；旧 Phone/Email 渠道保留在 Core 服务边界内。
- 离线参考服务对用户名注册直接创建已核实账户并返回会话；`AccountClient.RegisterAsync` 自动保存会话；重复注册、短密码、空用户名/超长用户名有明确拒绝；新增 `UsernameRegistrationIsDirectAndAcceptsArbitraryNames` 测试。
- 本地 Core **1599/1599**、WPF Host Release **0 警告 0 错误**；提交 `8a7587b`，GitHub Actions [51984695494](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51984695494) 的 Linux、Windows 作业均 success。统计不变：44 模块 17/26/1/0，140 项 72/66/1/1，电脑验证 3/20，完整产品验收 0/44。

## 2026-12-27 · PC-02 第三次复测通过（电脑验证 3/20）
- PC-02 第三次电脑验证通过：用 main `3068880` 重新构建并 self-contained 发布的 Host + CI 运行 51974766572 的 Bridge，在 Windows 10 Pro 23H2 22631.6060 x64 / .NET 8.0.428 / MSFS 1.9.37.0 地面驻停 A321 复测。呼号始终 `ASXGS`；首次连接、断开重连、重载飞行（`flightSequence` 1→2）、重启 Bridge（新 PID，`flightSequence` 回到 1）四阶段 SessionId 全部新建，历史存储全部 `Healthy`，无 `SEQUENCE_MISMATCH`；证据为用户上传的 `summary(4).md`、5 张截图与 `state-*.txt`。
- 电脑验证由 2/20 变为 **3/20**（PC-19、PC-15、PC-02）；开发统计不变（44 模块 17/26/1/0，140 项 72/66/1/1）；完整产品验收仍 0/44。

## 2026-12-27 · PC-02 第二次未通过（SessionId 复用）与 Host 新会话修复
- PC-02 第二次电脑验证未通过：新 Bridge 呼号修复验证通过（`callsign="ASXGS"`、首次 `sim:user` 创建、断开移除会话），但重连、重载飞行（`flightSequence` 1→2）及重启 Bridge 后复用旧 SessionId `40b51…`，历史 `Degraded / SEQUENCE_MISMATCH`，`sim:user` 未清理/未重建。证据为用户上传的 `summary(3).md`、5 张截图、`state-*.txt` 与 `initial-connect-uia.txt`，电脑验证仍 2/20。
- Host 修复 `3068880`：`HostFlightAutomationCoordinator.ObserveUserTelemetry` 删除自动 `RecoverSession`，始终创建新 `sim:user` 会话（手动 `RecoverSession` 保留为显式路径）；测试覆盖断开重连、`flightSequence` 变化与 Bridge 进程变化新建会话。本地 Host.Core 347/347、WPF Host Release 0 警告 0 错误；CI [51977473454](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51977473454) Linux/Windows 均 success；待新 Host 构建复测 PC-02。

## 2026-12-26 · PC-02 首次未通过与 Bridge 呼号读取修复
- PC-02 首次电脑验证未通过：Bridge 连接/遥测正常，`callsign` 为 `null`，`sim:user` 未创建；独立 SimConnect 读回 `ATC ID=ASXGS`。证据 `C:\PC-evidence\PC-02-20261226\`，电脑验证仍 2/20。
- Bridge 修复 `eaf5b12`：`ATC ID` STRING32 并入每秒用户遥测定义并保留独立请求兜底，空值不覆盖，仅在机型/飞行重置时清空；同步协议文档。CI [51974766572](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51974766572) Linux/Windows 均 success；待新产物复测 PC-02。

## 2026-12-26 · PC-15 复测通过（电脑验证 2/20）

- PC-15 用 main `820b8115ae5229ba2c1e43a1e2fa892da37e07c1`（含修复 `5144e4a`）复测通过：Host 构建 0 警告 0 错误、Host.Core 346/346、Core 1597 通过 + 1 个 Linux-only 跳过；F1–F5 全通过，F6 按新版指南口径通过（空 `flights` 目录显示 0 条说明；全新无目录报告 1 条 `SOURCE_DIRECTORY_MISSING` 诚实缺测说明）；诊断导出、SHA-256 与脱敏检查通过。证据 `C:\PC-evidence\PC-15-20261226-retest\`（截图 01–49、日志、诊断、哈希清单、summary.md）。
- 电脑验证 2/20（PC-19、PC-15）；44 模块 17/26/1/0、140 追踪项 72/66/1/1 不变；完整产品验收 0/44。

## 2026-12-26 · PC-19 通过、PC-15 首次未通过与 F1–F6 修复（电脑验证与界面修正）

- PC-19（覆盖面板）电脑验证通过：270/270 机场、1350/1350 标准席位、1620 逻辑席位、1350 通信组、267 城市、267 ACC、1617 有效频率、2964 路线、0 错误/警告、映射 0/270；重复读取/关闭重开与独立 SHA-256 复核一致。证据 `C:\PC-evidence\PC-19-20261226\`（代码 `1123faa`、Windows 10 Pro 23H2 22631.6060、Host 自包含 .NET 8.0.34）。电脑验证 1/20；完整产品验收仍 0/44。
- PC-15 首次电脑验证未通过（F1–F6）：主界面默认窗口“已注册会话”操作按钮被交通区裁切且无滚动条（最大化仍缺 9 个）；功能页“账户与更新”摘要与可打开离线账户中心不一致；功能页摘要列出多于实际按钮的入口（计划/机组/语音/记录页）；快捷键冲突拒绝后分析仍显示旧键位未发现冲突且错误带 `(Parameter 'settings')`；关闭会话作用域窗口清空会话选择；航班记录空态显示“1 个问题”。证据 `C:\PC-evidence\PC-15-20261226\`。
- 修复提交 `5144e4a`：MainWindow 左栏 `ScrollViewer`+`StackPanel`（新建会话→已注册会话 140 高、32 按钮 WrapPanel→Bridge 交通 180 高）；`MainDashboardService.Pages` 摘要与可用性对齐 `ModulePagesWindow.ActionsFor`；`HostRadioPanelWorkspace.Save` 错误消息去掉 `nameof(settings)`；`RadioPanelWindow` 失败保存保留输入分析预览；`RefreshWorkspaceKeepingSelection` 在 5 处操作后保留选择；`FlightRecordWindow` 空态改为“条说明”；`tools/detect-environment.ps1` 加 UTF-8 BOM；新增 `HostRadioPanelWorkspaceTests.ShortcutConflictFailureMessageHasNoParameterSuffix`。
- 本地 Host.Core **346/346**、Core **1598/1598**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）；GitHub Actions 运行 [51958916797](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51958916797) 的 Linux acceptance（job 160647461325）与 Windows acceptance（job 160647461818）均 success。
- 统计：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **1/20**；完整产品验收 0/44。PC-15 仍为 ⚠️ 未通过，需在 Windows 复测。

## 2026-12-26 · Bridge 可执行文件更名 ChineseAiAtcBridge（离线范围）

- Bridge 的 SimConnect 应用名改为 `Chinese AI ATC Pro Bridge`，原生输出与全部有效引用统一为 `ChineseAiAtcBridge.exe`：`sdk/bridge.cpp`、`sdk/radio_protocol.hpp`、`sdk/build.ps1`、`sdk/scan-airports.ps1`、`src/ChineseAiAtc.Core/Services/LiveAirportBridgeHost.cs`、`SystemDiagnosticsService.cs`、`src/ChineseAiAtc.Demo/BridgeMonitorCli.cs`、`SystemDiagnosticsCli.cs`、`src/ChineseAiAtc.Host/MainWindow.xaml.cs`、`src/ChineseAiAtc.Host/README.md`、`tools/package_bridge_monitor.ps1`、`tools/review_bridge_report.py`、`tools/ci/windows-acceptance.ps1`、`.circleci/config.yml`、`.circleci/scripts/ci-native-build.ps1` 及 README/PC 指南等。未改 Bridge/无线电通信协议与行为；旧名仅保留在历史文档和拒绝旧名的测试中。
- 新增 Core 测试 `LiveAirportBridgeHostTests.LegacyBridgeFileNameIsRejected`：旧文件名 `YunjiSimConnect.exe` 在构造 `LiveAirportBridgeHost` 时由文件名校验拒绝（`ArgumentException`）。本地 Core **1598/1598**、Host.Core **345/345**、WPF Host Release **0 警告 0 错误**、Demo Release **0 警告 0 错误**、Python `tests/test_review_bridge_report.py` **11/11**；Core 测试工程保留 1 个既有 CS1998 警告。
- 提交 `d7dc426` 已推送；GitHub Actions 运行 [51938653127](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51938653127) 的 Linux acceptance（job 160583918345）与 Windows acceptance（job 160583918617）均 success。
- 清单与统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20；完整产品验收 0/44。更名不改变任何电脑验证边界。

## 2026-12-26 — MOD-40 离线云提供方适配层（离线范围）
- 新增云提供方适配模型、目录与评估器：只读公开评估清单构造目录，按已声明能力/地域/套餐/账号资格给出选择结果，提供仅预览的迁移计划；未核实项 fail-closed，不调用云 API、不声明未验证的备份或迁移能力。
- 新增 Core 测试 9 项；本地 Core **1597/1597**，Host.Core 未改动（最近 345/345），WPF Host 未改动（最近 0 警告 0 错误）。提交 `722e4af`，GitHub Actions [51912897195](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51912897195) Linux/Windows 均 success；统计不变（44 模块 17/26/1/0，140 项 72/66/1/1，电脑验证 0/20，完整产品验收 0/44）。

## 2026-12-26 — MOD-39 R16.09 账户窗口登录界面重设计（离线参考）
- 重设计 `AccountWindow` 视觉与交互：品牌左栏、离线状态提示、登录/注册/找回密码三态切换、统一表单与会话栏；不改变离线参考账号服务语义，不发送短信/邮件，提示不要输入真实账号密码。
- WPF Host Release 0 警告 0 错误；Core/Host.Core 未改动（最近 1588/1588、345/345）；提交 `ddc10f8`，GitHub Actions [51910112927](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51910112927) Linux/Windows 均 success；统计不变（44 模块 17/26/1/0，140 项 72/66/1/1，电脑验证 0/20，完整产品验收 0/44）。

## 2026-12-26 — MOD-06/07/08/10 Host 自动化联动控制台（离线范围）
- 新增共享协调器集合 `HostAutomationCoordinators`、`HostPilotTakeoverFactory.CreateDefaultSet`、严格 JSON 的 `HostAutomationConsoleWorkspace`（10 个操作）和 `AutomationConsoleWindow`；主窗口增加“自动化联动...”入口。来源固定为操作员确认，不连接真实系统。
- Host.Core 测试 345/345（Core 未改动，最近 1588/1588）、WPF Host Release 0 警告 0 错误；提交 `c013b57`，GitHub Actions [51902491603](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51902491603) Linux/Windows 均 success。相关协调器项目仍为 🔄，统计不变（44 模块 17/26/1/0，140 项 72/66/1/1，电脑验证 0/20，产品验收 0/44）。

## 2026-12-26 — MOD-30 R14.04 Host ATIS 离线播放入口（离线范围）
- 新增 `HostAtisSnapshotJson`（严格快照 JSON 读取，≤1 MiB、拒绝未知字段/注释/尾逗号、BOM 兼容）和 `AtisPlaybackWindow`（加载快照、显示版次中英文文本，手动/自动播报经 `HostAtisPlaybackWorkspace` 进入共享队列；默认适配器不真实播放）。`MainWindow` 增加“ATIS播报...”按钮并复用共享 `GlobalAudioManager`。
- Host.Core 测试 339/339（Core 未改动，最近 1588/1588）、WPF Host Release 0 警告 0 错误；提交 `6fe3a09`，GitHub Actions [51900436707](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51900436707) Linux/Windows 均 success。R14.04/MOD-30 保持 🔄，统计不变（44 模块 17/26/1/0，140 项 72/66/1/1，电脑验证 0/20，产品验收 0/44）。

## 2026-12-26 — MOD-08 R04.09 Host 飞行员接管入口接线（离线范围）
- 新增 `HostPilotTakeoverFactory.CreateDefault`：默认把语音雷达引导、自动驾驶联动、进近排序、进近引导、跑道冲突五个协调器接入统一接管；`MainWindow` 顶部增加“飞行员接管/解除接管”按钮并写日志与仪表板；解除不会重开自动驾驶联动或恢复已撤销语音引导。新增 Host.Core 测试 1 项；本地 Host.Core **333/333**（Core 未改动，最近全量 1588/1588）、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `c4e5107`；GitHub Actions [51897591938](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51897591938) 的 Linux、Windows 作业均 success；R04.09/MOD-08 保持 🔄，统计不变（44 模块 17/26/1/0，140 项 72/66/1/1，电脑验证 0/20，完整产品验收 0/44）。真实 MSFS 自动驾驶/语音与实机接管待 PC-09/PC-10。

## 2026-12-26 — 离线批次：交通展示、账号/AI/豆包/云备份与安装脚本
- 提交 `a323667`：Host Bridge 活动频率调谐请求客户端（fixture 验证，无界面/真实 COM）、Host 交通快照完整/部分展示与来源/样本年龄/未知分类、多人能力模型与展示器及 Host 状态显示；Core 4 项、Host.Core 5 项、桥接调谐回归 2 项新测试。
- 提交 `5a8491f`：Host 离线账户窗口、OpenAI 兼容 HTTP AI 候选提供方、豆包 v3 协议帧/STT/TTS 客户端、可选同步目录云备份（Service/Transport/Host 工作区/窗口/3 项测试）、单 Windows 安装包脚本（Inno Setup、环境检测、更新清单检查、卸载清理）。本地 Core **1588/1588**、Host.Core **332/332**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- CI：运行 [51882701069](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51882701069) 与 [51887324986](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51887324986) 的 Linux、Windows 作业均 success。清单：V01、R16.02、R16.03、R04.03、R15.08 置 ☑️（离线范围）；MOD-32、MOD-37 转 ☑️；MOD-36、MOD-42 转 🔄；统计 44 模块 ☑️17/🔄26/⚠️1/☐0；140 项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20（新增 PC-20），完整产品验收 0/44。真实 Windows/MSFS/COM/豆包/云/安装环境均待验。

## 2026-12-26 — MOD-04 R17.04 从已确认飞行计划激活离线放行状态（Host 接入）
- `HostRouteReleaseCoordinator` 新增 `ActivatePlanFiles` / `ActivatePlan`：将当前会话已确认的 `SimBriefPlanResult` 经 `SimBriefRoutePlanBuilder` 规范化为 `RoutePlan`，仅完整计划进入 `RouteReleaseGate.Activate`；机场项目编号、导航版本与离/进近席位由操作员提供，审核包与独立 SHA-256 必填；失败保留原快照并呈现问题码；导航身份未验证，不驱动 COM/MSFS 或产生许可。
- `RoutePreviewWindow` 增加“当前计划放行”页；`MainWindow`/`CoverageWindow` 传入当前会话活动计划；新增 Host.Core 3 项测试。本地 Core **1558/1558**、Host.Core **326/326**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `9e63ab9`；GitHub Actions 运行 [51870619481](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51870619481) 的 Linux acceptance、Windows acceptance 均 success。；R17.04/MOD-04 保持 🔄；按矩阵重新统计为 44 模块 ☑️15/🔄25/⚠️1/☐3、140 追踪项 ☑️67/🔄62/⚠️1/☐10（此前 15/23/1/5 与 67/53/1/19 有误）；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-26 — MOD-19 V19 复诵与转频独立配置及六种组合（离线范围）
- 补齐 V19 原离线实现（提交 `833a878`）的 CI 证据：新增 2 项 Core 回归覆盖模式配置相互独立与非法转频模式拒绝；既有测试覆盖六种组合、三种人工授权触发、自动/人工确认及取消/阶段清理。
- 本地 Core **1558/1558**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `833a878`、`f252c39`；GitHub Actions [51866834121](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51866834121) Linux acceptance、Windows acceptance 均 success；V19 置 ☑️（离线范围），MOD-19 保持 ⚠️（真实 COM 转频、系统级触发与实机组合验证待 PC-06/LIVE-01）；统计：44 模块 ☑️15/🔄23/⚠️1/☐5，140 追踪项 ☑️67/🔄53/⚠️1/☐19，电脑验证 0/19，完整产品验收 0/44。


## 2026-12-26 — MOD-04 R17.04 SimBrief OFP 航路规范化（离线子范围）
- 新增 `SimBriefRoutePlanBuilder`：将已接受 OFP 规范化为 `RoutePlan` 与 `RouteWaypointClaim`，重复同名航点按出现序号编号，结构化航路限制 token 仅绑定匹配航段，SID/STAR 未展开和坐标缺测显式报告，断链/自环/非法输入 fail-closed；`NavigationIdentityValidated` 恒为 false。
- 新增 Core `SimBriefRoutePlanBuilderTests` 7 项；本地 Core **1556/1556**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `5ac5806`，GitHub Actions [51864599813](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51864599813) Linux acceptance、Windows acceptance 均 success；R17.04/MOD-04 保持 🔄；统计不变：44 模块 ☑️15/🔄23/⚠️1/☐5，140 追踪项 ☑️66/🔄54/⚠️1/☐19，电脑验证 0/19，完整产品验收 0/44。

## 2026-12-26 — MOD-21 R09.01 检查单机模联动与换机重验（离线范围）
- 新增 `HostChecklistAircraftLinkWorkspace`（操作员声明机模标题→4 类检查单类别，最多 100 条，原子保存，不根据标题猜测）与 `HostChecklistAircraftLinkTracker`（按 Bridge 进程/代次/标题身份检测变化）；新增 `CopilotChecklistSession.RevalidateForAircraftChange` 与 Host 包装重验；身份变化/失效时清空确认并回到航前，缺失身份或无联动时等待人工确认。
- `CopilotChecklistWindow` 增加机模身份/联动状态、绑定/解除按钮与 1 秒身份轮询，`MainWindow` 传入 Bridge 监督器；自动读项仍只入统一音频队列、不自动确认。
- 新增 Core 1 项、Host.Core 4 项回归；本地 Core **1549/1549**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）；提交 `e028029`，GitHub Actions [51862144608](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51862144608) Linux acceptance、Windows acceptance 均 success；R09.01 置 ☑️（离线范围），MOD-21 置 ☑️（离线范围）；统计：44 模块 ☑️15/🔄23/⚠️1/☐5，140 追踪项 ☑️66/🔄54/⚠️1/☐19，电脑验证 0/19，完整产品验收 0/44。

## 2026-12-26 — MOD-06 R04.01 Host 自机飞行条（离线范围）
- 新增 `HostOwnshipStripWorkspace`，将最新 Bridge 遥测映射为 `OwnshipObservation` 并复用 Core `OwnshipFlightStripAssembler` 的节流/新鲜度/缺测处理；`MainWindow` 会话遥测驱动飞行条，`RouteMapWindow` 显示飞行条、缺测与问题；只读、不接 MSFS/COM/网络。
- 新增 Host.Core `HostOwnshipStripWorkspaceTests` 4 项；本地 Core **1548/1548**、Host.Core **319/319**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `d46147c`，GitHub Actions [51860731827](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51860731827) Linux acceptance、Windows acceptance 均 success；R04.01 置 ☑️（离线范围），MOD-06 保持 🔄；统计：44 模块 ☑️14/🔄24/⚠️1/☐5，140 追踪项 ☑️65/🔄55/⚠️1/☐19，电脑验证 0/19，完整产品验收 0/44。

## 2026-12-26 — MOD-01 R01.10 Host 离线许可审核预览（离线子范围）
- 新增 `HostClearanceReviewWorkspace`：操作员请求 JSON 显式提供呼号/机场/席位/阶段/意图与证据，缺省 policy 不信任任何观测；METAR 必须可解析且带观测时间；经真实 `OperationalClearanceGate`/`AtcSession` 审核并返回证据快照，只表示可提交管制员复核，不表示已发出许可。
- 新增 WPF `ClearanceReviewWindow` 与主窗口“许可审核...”入口，只读显示审核结果、失败原因与证据快照；不接 MSFS/COM/网络。
- 新增 Host.Core 测试 7 项；本地 Core **1548/1548**、Host.Core **315/315**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `57a7b26`；GitHub Actions [51859522146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51859522146) 两个作业 success。R01.10 与 MOD-01 保持 🔄；统计不变：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️64/🔄56/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
## 2026-12-26 — MOD-19 R03.03 驾驶舱手调检测（离线范围）
- 新增 `CockpitManualTuningDetector`：比较同一 COM 连续观测，未匹配调用方预期频率的变化判为手调，匹配预期为预期变化；缺测重置基线、过期/重复时间戳忽略，不调谐电台或改变会话。Host 无线电面板显示手调提示，`ClearTelemetry`/重建基线清除。
- Core 检测器测试 9 项、Host.Core 面板回归 1 项；本地 Core **1548/1548**、Host.Core **308/308**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `bdc43b0`；GitHub Actions [51858133566](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51858133566) 两个作业 success。R03.03 置为 ☑️（离线范围）；MOD-19 保持 ⚠️（真实主备读回、实机手调/自动流程撤权待 LIVE-01/02）；统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️64/🔄56/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
## 2026-12-26 — MOD-43 R16.08 安全退出、凭据与会话文件清理（离线范围）
- 新增 `HostSafeExitService`：`active-session.json` 会话标记（进程编号+启动时间）；网吧模式退出清理 SimBrief/豆包凭据设置、`processed-events.jsonl`、`flight-identities.jsonl`、`history/`、`flights/`，保留非敏感偏好；路径校验、重解析点拒绝、失败保留标记并在下次启动重试；`session-policy.json` 持久化网吧模式；异常退出恢复在进程存活时跳过、标记无效时不删文件。
- `MainWindow` 增加“网吧模式（退出时清理凭据与会话文件）”复选框；启动先恢复上一会话再创建本地存储，关闭时停采集/释放 Bridge 后执行安全退出；家庭模式不删除持久数据。
- 新增 `HostSafeExitServiceTests` 9 项；本地 Core **1539/1539**、Host.Core **307/307**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `230c278`；GitHub Actions [51856831909](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51856831909) 两个作业 success。R16.08 置为 ☑️（离线范围）；MOD-43 置为 🔄（R16.13/Windows 网吧环境未完成）；统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️63/🔄57/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
## 2026-12-26 — MOD-09 R05.01 独立机场地图离线渲染（离线范围）
- 新增 `HostAirportMapWorkspace`：严格 JSON 加载机场地图请求（2 MiB 上限、拒绝重复属性/未知成员），按可信来源、机场绑定、UTC 30 秒新鲜度与完整集合调用 `AirportMapService.BuildMapView`；评估时间默认主机 UTC，可显式指定 UTC 快照时间；不可靠几何保留但缺坐标。
- 新增 WPF `AirportMapWindow` 与主窗口“机场地图...”入口：Canvas 按东向/北向 mm 绘制可靠点要素，支持四类图层开关，列出图层说明/要素清单/未绘制要素/问题；不连接 MSFS、COM 或实时交通。
- `AirportMapService` 地图说明更新为“供独立地图窗口渲染，不代表实时模拟器数据”。
- 新增 `HostAirportMapWorkspaceTests` 5 项；本地 Core **1539/1539**、Host.Core **298/298**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `51c552c`；GitHub Actions [51854879532](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51854879532) 两个作业 success。R05.01 置为 ☑️（离线范围），MOD-09 保持 🔄（实时设施/实机未验）；统计：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️62/🔄57/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
## 2026-12-26 — MOD-04 R17.04 Host 离线放行/改航状态入口（离线子范围）
- 新增 `HostRouteReleaseCoordinator`：按会话键持有独立 `RouteReleaseGate`；严格解析路线 JSON，审核航线包按原字节校验独立 SHA-256，支持激活、锚点改航和取消待处理改航；拒绝时保留当前生效快照并返回稳定错误码；不接 COM/MSFS/AtcSession，不生成许可或转频。
- `RoutePreviewWindow` 增加“放行 / 改航”页，`MainWindow`/`CoverageWindow` 共享协调器并按会话 ID 隔离；新增 `HostRouteReleaseCoordinatorTests` 6 项；本地 Core **1539/1539**、Host.Core **293/293**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `11b94c7`；GitHub Actions [51853620585](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51853620585) 两个作业 success。R17.04 与 MOD-04 保持 🔄（完整航路/实际计划接入、真实 COM 与实机未验）；统计不变：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️61/🔄58/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
## 2026-12-25 — MOD-41 R16.05 仪表板与完整功能页（离线范围）
- 新增 `DesktopShellModels`、`MainDashboardService`：固定仪表板合成连接、当前席位、收发、电台与人工接管状态，缺测/过期/等待转频显式标注、问题去重；七个功能页目录（计划与导航、机场与雷达、机组与客舱、语音、记录与回放、账户与更新、诊断）标明可用/部分可用/不可用。
- `MainWindow` 增加顶部固定仪表板与“功能页...”入口，`ModulePagesWindow` 路由到现有桌面窗口；不编造遥测、不强制登录、不连接真实 COM/音频、不注册全局快捷键。
- Core `MainDashboardServiceTests` 6 项；本地 Core **1539/1539**、Host.Core **287/287**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `901e4d0`；GitHub Actions [51787605701](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51787605701) 两个作业均 success。R16.05 置为 ☑️（离线范围）；MOD-41 置为 ☑️（离线范围；真实 COM/音频、全局快捷键与 Windows 实机未验）。统计：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️61/🔄58/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
## 2026-12-25 — MOD-41 V41 无线电面板与快捷键冲突检查（离线范围）
- 新增 `RadioPanelModels`、`RadioPanelService`、`RadioPanelShortcutAnalyzer`：面板只读快照显示 COM1/COM2 主备频率、过期/缺测、发射电台选择、席位联系状态与最近发送结果；缺测不猜测、不调谐。
- 新增 Host “无线电面板...”只读窗口、Bridge 频率遥测解析和快捷键设置文件（F8/F9/F10 默认）；无效键与复诵/转频同键冲突在保存前拒绝；不接真实 COM/音频、不注册全局快捷键。
- Core `RadioPanelServiceTests` 7 项、Host.Core `HostRadioPanelWorkspaceTests` 7 项；本地 Core **1533/1533**、Host.Core **287/287**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `f32a5b7`；GitHub Actions [51783851057](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51783851057) 两个作业 success。V41 置为 ☑️（离线范围）；R16.05 保持 ☐，MOD-41 调整为 🔄。统计：44 模块 ☑️13/🔄24/⚠️1/☐6；140 追踪项 ☑️60/🔄59/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
## 2026-12-25 — MOD-35 R06.04/R16.01 离线航线地图层与进度（离线范围）
- 新增 `RouteMapModels`、`RouteMapService`：计划线/实际轨迹/自机/已核实进度分层，缺少坐标不连线，位置失效停更并标注，按计划版本与序号推进，不跳到重复同名航点，改版重置进度但保留轨迹。
- Host 增加只读“航线地图...”窗口与 Bridge 遥测轨迹记录、活动计划访问器；不接 MSFS/COM、不改变飞行或电台状态。
- 新增 Core `RouteMapServiceTests` 7 项与 Host.Core 活动计划访问器测试 1 项；本地 Core **1526/1526**、Host.Core **280/280**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `82f657b`；GitHub Actions [51780774618](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51780774618) 两个作业 success。R06.04、R16.01 置为 ☑️（离线范围）；MOD-35 置为 ☑️（离线核心与 Host 显示；真实 MSFS/Windows 实机仍属 PC-09）。统计：44 模块 ☑️13/🔄23/⚠️1/☐7；140 追踪项 ☑️59/🔄60/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
## 2026-12-25 — MOD-39 R16.09 手机及邮箱注册登录、验证与找回（离线账号边界）
- 新增 `AccountChannel`/`AccountVerificationPurpose`/`AccountOperationStatus`/`AccountSession`/`AccountResult`、`AccountValidation`、`IAccountService`、`OfflineAccountService`、`IAccountSessionVault`/`InMemoryAccountSessionVault`/`AccountScopedDataStore`、`AccountClient`：离线参考服务管理验证码 10 分钟有效、重发冷却 60 秒、最多 5 次尝试、PBKDF2-SHA256 100000 次凭据、30 天会话、退出/找回撤销会话；客户端只保存最小会话、切换/退出清空账号数据、离线退出明确返回 `SignedOutLocally`、服务不可达返回 `ServiceUnavailable` 并保留本地 ATC，账号云状态经 `CloudServiceContinuity` 上报。
- 新增 `AccountServiceTests` 8 项；本地 Core **1519/1519**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `7a49114`；GitHub Actions [51771978541](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51771978541) 两个作业 success。R16.09 置为 ☑️（离线范围）；MOD-39 置为 ☑️（离线账号边界；真实云账号/短信/邮件、OS 受保护持久化会话与 Windows 实机未验）。统计：44 模块 ☑️12/🔄24/⚠️1/☐7；140 追踪项 ☑️57/🔄62/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
## 2026-12-25 — MOD-40 R16.10 国内云成本记录与 R16.12 云故障本地管制边界（离线范围）
- 新增 `CloudServiceEvaluation` 数据模型、`CloudServiceEvaluationValidator`、`CloudServiceEvaluationJson` 及 `data/cloud-service-evaluation.json`、`data/cloud-service-evaluation.schema.json`；记录腾讯云与阿里云国内短信公开套餐/阶梯单价、免费额度条件、来源、抓取日期和未登录账号/未核实资格等限制，明确不据此选定供应商（阿里云“100 条免费短信”仅限中国境外，不计入国内免费额度）。
- 新增 `CloudServiceContinuity`：账号、短信验证、云备份、语音合成四类可选云特性独立报告；`LocalBasicAtcAvailable` 恒为 true；未知/故障状态不可用，可用状态清除故障；不做网络调用。
- 新增 Core 8 项成本评估回归、5 项连续性回归和 Host.Core 2 项云故障本地 ATC 回归；本地 Core **1511/1511**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `f795dda`、`4a4b873`、`60c0c46`；GitHub Actions [#51757846741](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51757846741)、[#51758815874](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51758815874) 两个作业均 success。R16.10、R16.12 进入 ☑️（离线范围）；MOD-40 保持 🔄（R16.09 未完成，真实云账号/短信/云备份与 Windows 实机未验）。统计：44 模块 ☑️11/🔄25/⚠️1/☐7；140 追踪项 ☑️56/🔄63/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
## 2026-12-25 — MOD-20 全国航司呼号目录与识别（离线范围）
- `AirlineCallsignCatalog` 扩展至 54 家国内公共运输承运人：新增北京航空（BJN/京华）与中航货运航空（CCO/远望），移除国航内蒙古（CNM）；`AirlineCallsign` 增加英文无线电别名与来源，目录新增 `FindAllByIataCode` 用于 IATA 同码冲突识别；`AtcIntentParser` 与读法覆盖全目录。
- 测试更新 `AtcAirlineAndRouteRecognitionTests`（54 家、唯一性、CA/CZ 冲突、别名、BJN/CCO 读法）；本地 Core **1498/1498**、Host.Core **277/277**、WPF Host Release **0 警告 0 错误**。提交 `f2a96da`；GitHub Actions [#51753147964](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51753147964) 两个作业均 success。R10.01/R10.03/R10.04/R10.05 进入 ☑️（离线范围），R10.02 仍 🔄（逐家最终核实与真实语音待验），MOD-20 保持 🔄。
## 2026-12-25 — MOD-34 R15.05–R15.07 Host 着陆分析入口（离线范围）
- 新增 `HostLandingAnalysisWorkspace`、WPF `LandingAnalysisWindow` 与主窗口“着陆分析...”入口；请求 JSON 可携带采样/跑道几何/气象/规则，`Samples` 为空时按 `FlightId` 读取本机航班记录 `StatusObserved` 样本；缺测与归档问题显式报告，不接 MSFS/COM。
- 新增 5 项 Host.Core 回归；本地 Core **1475/1475**、Host.Core **277/277**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `c997cab`；GitHub Actions [#51739517735](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51739517735) 两个作业均 success。R15.05–R15.07 与 MOD-34 进入 ☑️（离线范围）；真实 MSFS/COM、真实天气/机型/跑道规则数据与 Windows 实机未验。
## 2026-12-25 — MOD-13 R06.02 Host 手动计划草稿航点级编辑（离线范围）
- `HostManualRouteWorkspace` 新增航点级插入/替换/删除/移动预览；`ManualRouteWindow` 新增编辑区，仍需整版差异确认。
- 新增 4 项 Host.Core 回归；本地 Core **1475/1475**、Host.Core **272/272**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `8e71022`；GitHub Actions [#51737687152](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51737687152)。R06.02 与 MOD-13 进入 ☑️（离线范围）；真实导航、MSFS/COM 与 Windows 桌面人工操作未验。
## 2026-12-25 — MOD-32 R15.01 Host 自动飞行事件记录（离线范围）
- 扩展 `HostCrewEventRecorder` 生命周期与自动记录方法，主窗口从 Bridge 遥测、阶段/航线事件、已处理消息和复诵核对调用；`HostSessionWorkspace.GetLatestCompletedHandoff` 为席位变化提供已完成交接的频率/电台；WPF“飞行事件...”入口更新。
- 新增 Host.Core 回归：`AutomaticFlightEventsRecordLifecycleAndOnlyObservedValues` 等；本地 Core **1475/1475**、Host.Core **268/268**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `8287b9b`；GitHub Actions [#51732013814](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51732013814) 两个作业均 success。R15.01 进入 ☑️（离线范围），MOD-32 因 R15.08 云备份保持 🔄；真实 COM/实机未验。
## 2026-12-25 — MOD-28 R13.02/R13.03/R13.08 离线完成审计
- 复核现有离线音频队列与控制台：优先级/FIFO、安全关键请求抢占前的停止确认、同逻辑通道互斥/跨通道并行、安全提示优先均已有实现与回归。将 R13.02/R13.03/R13.08 置 ☑️（离线范围），R13.04 仍 🔄；MOD-28 仍 🔄。证据提交 `0c9f824` + Actions [#51716937146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51716937146) 成功。
## 2026-12-25 — MOD-27 R13.01 全角色共享队列与 Host 管制回复消费者（离线子范围）
- 新增 `HostAudioPlaybackWorkspace.EnqueueControllerReply`，把已处理管制回复以 AtcController/High/原语言/取消策略加入共享队列；主窗口在会话处理后调用，入队失败只记日志。
- 新增 Host.Core 2 项回归；本地 Core **1475/1475**、Host.Core **267/267**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `0c9f824`；GitHub Actions 运行 [#51716937146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51716937146) 成功。R13.01 进入 ☑️，MOD-27 保持 🔄；真实 TTS/物理音频与系统级告警源未验。
## 2026-12-25 — MOD-21 R09.02 自动播报（离线子范围）
- `HostCopilotChecklistWorkspace` 增加可选统一音频管理器、自动读项开关与最后入队信息；类别/阶段切换、确认、重置、复飞后自动将读项文本入队，读取不自动确认，阶段完成时清理待播提示。WPF 检查单窗口增加自动读项/初始读取/状态显示并接收主窗口共享音频管理器。
- 新增 Host.Core 4 项回归；本地 Core **1475/1475**、Host.Core **265/265**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `e366d77`；GitHub Actions 运行 [#51712984118](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51712984118) 成功。R09.02 进入 ☑️，R09.01/MOD-21 保持 🔄；真实 TTS/音频与实机未验。
## 2026-12-25 — MOD-32 R15.02 副驾驶与客舱事件记录 Host 接入（离线范围）
- 新增 `HostCrewEventRecorder`、`HostCrewEventSettingsStore`、WPF `CrewEventRecordingWindow` 与主窗口入口；检查单和客舱广播事件按用户开关与活动飞行 ID 写入，失败不补造。
- 新增 Host.Core 8 项回归；本地 Core **1475/1475**、Host.Core **261/261**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `1d0848e`；GitHub Actions 运行 [#51710723285](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51710723285) 成功。R15.02 进入 ☑️，MOD-32 保持 🔄；真实机组语音/实机未验。
## 2026-12-25 — R13.05 消息过期完成审计（离线范围）
- 依据离线队列 TTL、Host 控制台过期设置与回归、CI 成功证据，将 R13.05 标记为 ☑️；真实音频物理播放期间过期仍为电脑验证。
- 统计更新为 44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️39/🔄80/⚠️1/☐20；完整产品验收 0/44。
## 2026-12-25 — MOD-28 Host 抢占与过期控制台接入（离线子范围）
- `HostAudioPlaybackWorkspace` 与 WPF 音频控制台新增按通道启动、确认宿主停止、取消/重播中断策略、过期时间与待停止状态显示；新增 Host.Core 2 项回归。
- 本地 Host.Core **253/253**、Core **1475/1475**，WPF **0 警告 0 错误**；提交 `2be0f97`；GitHub Actions 运行 [#51698586790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51698586790) 成功。R13.02/R13.03/R13.04/R13.05/R13.08 保持 🔄；PTT 打断、片段继续与真实音频待验。
## 2026-12-25 — MOD-27 R13.07 手动暂停恢复与播放历史 Host 接入（离线子范围）
- 新增 `GlobalAudioManager.PendingRequests` 与 `HostAudioPlaybackWorkspace`，在共享统一音频管理器的逻辑队列上支持开始下一条、暂停、恢复、完成、失败、取消、移除待播和内存历史；新增 WPF 音频控制台与主窗口入口，可创建离线演示请求并查看待播/活动/历史。
- 本地 Core **1475/1475**、Host.Core **251/251**、Python **11/11**、WPF **0 警告 0 错误**。提交 `91e9fe8` 已推送；GitHub Actions 运行 [#51697004713](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51697004713) 已成功（Linux acceptance、Windows acceptance 均 success）。R13.07 进入 ☑️，MOD-27 保持 🔄；真实 TTS/音频暂停与播放历史待验。
## 2026-12-25 — MOD-27 R13.06 分角色音频设置接入统一队列（离线子范围）
- `GlobalAudioManager` 入队时从 `GlobalAudioSettings` 固化当前角色的中/英语音、音量、语速、风格及默认通道到 `AudioRequest.Synthesis`；显式通道优先，已入队请求不随后续设置修改。Host 主窗口先加载角色设置再构造共享管理器，使各广播工作区的后续请求遵循同一配置。
- 本地 Core **1474/1474**、Host.Core **248/248**、Python **11/11**、WPF **0 警告 0 错误**。提交 `0c3434b` 已推送；GitHub Actions 运行 [#51694879843](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51694879843) 已成功（Linux acceptance、Windows acceptance 均 success）。R13.06/MOD-27 保持 🔄；真实 TTS/试听/播放与实机待验。
## 2026-12-25 — MOD-26 R12.06 目的地介绍（离线子范围）
- 新增进近前 Descent 窗口一次性的乘务长目的地介绍状态机；入统一队列，首个队列开始信号记为已播；进入 Approach 取消未播内容；同一会话内目的地变化/复飞不重置；缺文案或目的地未知明确跳过。内置 5 个目的地的项目原创中英文城市/地标文案，不接外部数据。
- 新增 Host 工作区、WPF 目的地介绍窗口及主窗口入口；本地 Core **1469/1469**、Host.Core **248/248**、Python **11/11**、WPF **0 警告 0 错误**；提交 `bf4b0d8`；GitHub Actions 运行 [#51689298241](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51689298241) 成功。R12.06 与 MOD-26 进入 ☑️；真实音频/首帧/实机待验。
## 2026-12-25 — MOD-25 R12.02–R12.04 送餐广播（离线子范围）
- 新增巡航自动/手动送餐、餐饮/饮料/特殊餐入队、手动暂停/恢复、颠簸/安全暂停与原因清除、结束终止、下一航班重置；安全暂停未清除前不可手动恢复，所有广播只入统一队列、使用乘务员角色。
- 新增 Host 工作区、WPF“送餐广播...”窗口及主窗口入口；按飞机隔离并订阅已接受阶段。本地 Core **1461/1461**、Host.Core **245/245**、Python **11/11**、WPF **0 警告 0 错误**；提交 `8288cf5`；GitHub Actions 运行 [#51685348274](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51685348274) 成功。R12.02–R12.04 与 MOD-25 进入 ☑️；真实音频/事件源/实机待验。
## 2026-12-25 — MOD-24 AI 客舱广播（离线子范围）
- 新增阶段驱动的中文/英文/双语欢迎、安全须知、空中服务与到达准备广播；双语由乘务长/乘务员 4 个片段组成，单片段活动；支持手动暂停/恢复/停止/重播/中断与恢复，自动手动共享状态并去重；音频请求只进入统一 Global Audio Manager，不合成或播放音频。
- 新增 Host 工作区、WPF 客舱广播窗口及主窗口入口；与机长广播共享音频管理器。本地 Core **1453/1453**、Host.Core **238/238**、Python **11/11**、WPF Host Release **0 警告 0 错误**；提交 `80ae63a`；GitHub Actions 运行 [#51683164060](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51683164060) 成功（Linux/Windows acceptance）。R12.01、R12.05、V24 进入 ☑️，MOD-24 转为 ☑️；真实音频/实机仍待电脑验证。
## 2026-12-25 — MOD-23 R11.01–R11.05 AI 机长广播（离线子范围）
- 新增阶段驱动入队、手动播控/重播、中英双语、Captain 角色、延误/颠簸/备降场景；Host 工作区与 WPF“机长广播...”窗口接入主窗口；真实 TTS/音频、全局优先级中断和实机未验。
- 本地 Core **1446/1446**、Host.Core **232/232**、Python **11/11**、WPF **0 警告 0 错误**；提交 `f59abbe`；GitHub Actions 运行 [#51677589674](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51677589674) 成功（Linux/Windows acceptance）。
## 2026-12-25 — MOD-22 R09.04/R09.06 起飞性能与构型文字播报
- 新增仅接受飞行员输入的 V 速度校验、起飞/构型文字播报引擎和格式化；缺 V 值跳过，按起飞尝试去重，支持 V1/VR/V2、抬轮、正上升率、起落架/襟翼变化，结束航班清除状态。
- 新增 Host 工作区与 WPF“性能播报...”窗口；不读取 MSFS/COM、不推断性能、不播放音频。本地 Core **1436/1436**、Host.Core **228/228**、Python **11/11**、WPF **0 警告 0 错误**；提交 `99f93b6`；GitHub Actions 运行 [#51674376780](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51674376780) 成功（Linux/Windows acceptance）。
## 2026-12-25 — MOD-21 R09.03/R09.05 Host 检查单窗口与手动确认
- 新增 `HostCopilotChecklistWorkspace`、WPF `CopilotChecklistWindow` 和主窗口入口；支持读取、人工逐项确认、阶段切换/重置、复飞、进度与着陆构型提醒显示；无模拟器遥测、音频或自动确认。
- 本地 Core **1430/1430**、Host.Core **223/223**、Python **11/11**、WPF 0 警告 0 错误。提交 `e08d5b4`；GitHub Actions #51672817089 成功；R09.03、R09.05 进入 ☑️，R09.01 仍 🔄，R09.02 仍 ☐。
## 2026-12-25 — MOD-21 R09.01/R09.03/R09.05 离线检查单引擎
- 新增 4 类机型 × 10 阶段（160 项）原创通用检查单、逐项读取/手动确认状态、阶段回退重置、复飞重置、着陆构型提醒与换机型清空；仅 Core 离线逻辑，不接真实音频、机模、UI 或模拟器。
- 本地 Core **1430/1430**、Host.Core **219/219**、Python **11/11**、WPF 0 警告 0 错误。提交 `ca17d19`；GitHub Actions #51671274498 成功（Linux/Windows acceptance）；R09.01/R09.03/R09.05 保持 🔄。
## 2026-12-25 — 自动构建平台迁移到 GitHub Actions
- 因 TeamCity 免费构建额度超限、AppVeyor 账号不可用，提交 `2e75c3d` 新增 `.github/workflows/windows-linux-ci.yml`（Linux + Windows 验收）并移除 `.appveyor.yml`。首次运行在 Windows 的 `sdk/build.ps1` 上因 `Get-FileHash` 不被子进程识别而失败；修复提交 `90f9903` 改用 .NET SHA-256 后复跑，两作业均成功。
- 通过运行 `#51670233358` 的 Windows 证据：`OFFICIAL_SDK_NATIVE_BUILD=PASS`、`LIVE_MSFS_VALIDATION=NOT_RUN`，并生成 Bridge 监控程序 ZIP。TeamCity 暂停新触发，CircleCI 历史配置保留；电脑验证仍 0/19、完整产品验收 0/44。
## 2026-12-25 — MOD-19 / V19 复诵与转频独立配置及六种组合
- 新增自动/人工转频模式、人工授权状态和待授权交接状态；人工模式支持点击/快捷键/驾驶舱手调授权，未授权不确认调谐；模式切换、取消、完成和阶段变化清理授权；设置 schema v2 兼容 v1；WPF 复诵窗口显示独立配置。
- 这是离线状态机与配置，不执行真实 COM 自动调谐、全局快捷键、驾驶舱手调检测或实机验证。提交 `833a878` 已推送；本地 Core **1421/1421**、Host.Core **219/219**、Python **11/11**、WPF **0 警告 0 错误**；CI 待核实。
## 2026-12-25 — MOD-18 / R01.05–R01.08、V18 Host 离线复诵控制台与 PTT 设置
- 新增 Host 复诵工作区与 WPF 控制台，接入模式切换、点击/PTT 演示触发、文本核对/中文纠错和播报生命周期状态；新增本地复诵模式与 PTT 键设置。
- 不接真实音频、COM 或许可发出；窗口内 PTT 不是全局键盘或摇杆 PTT。提交 `f95f545`；本地 Core **1402/1402**、Host.Core **214/214**、Python **11/11**、WPF 0 警告 0 错误，CI pending。

## 2026-12-25 — MOD-17 / R08.05-R08.07 分角色音色分配与未验证状态
- TTS 设置新增按角色/管制席位的音色分配（音色、音量、语速、风格），校验授权清单与席位规则并持久化；新增 Host 分配窗口，试听明确未接入。
- 新增本地 TTS 服务状态：模型/音色可用性“未验证”、额度“未知”，不从本地配置推断云端结果。提交 `b6331ff`、`b4ead9a`；本地 Core **1402/1402**、Host.Core **198/198**、WPF 0 警告 0 错误，CI pending。

## 2026-12-25 — MOD-17 / R08.04 授权音色 ID 允许清单
- TTS 设置新增操作员登记的音色 ID 允许清单，限制格式、数量与重复项并持久化；WPF 设置窗口增加多行输入。清单不代表云端授权。提交 `3d092e3`；本地 Core **1400/1400**、Host.Core **198/198**、WPF 0 警告 0 错误。

## 2026-12-25 — MOD-17 / R08.03 豆包 TTS 安全配置
- 新增 TTS 非密钥设置模型、端点/变量校验器、本机 JSON 存储、Host 工作区与 WPF 设置窗口；通过 `DOUBAO_TTS_` 环境变量名称引用凭据，不保存或回显密钥。
- 本地 Core **1399/1399**、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `c4cafa1`；CI 仍 pending，真实豆包合成未验证。

## 2026-12-25 — MOD-16 / R08.01、R08.08 豆包 STT 安全配置与密钥保护
- 新增非密钥设置模型、端点/环境变量校验器、本机 JSON 存储、脱敏器和 Host/WPF 设置窗口；密钥只通过 `DOUBAO_STT_` 环境变量名称引用，配置文件和界面不回显密钥。
- 本地 Core **1392/1392**、Host.Core **195/195**、Python **11/11**、WPF Host Release **0 警告 0 错误**（含 R08.02 测试）。提交 `2c4925f`、`a862ea3`；真实豆包连接、账号权限与云端日志审计未验证。

## 2026-12-25 — MOD-16 / R08.02 普通话转写闸门与航空文本规范化
- 新增 PTT 单轮/代次闸门与普通话航空文本规范化器；部分字幕不作为最终文本，取消/断开/新轮次后拒绝迟到结果，低置信度和残留数字单位转人工复核。
- 新增 7 项 Core 测试；提交 `0d66cb8` 已推送；本地 Core **1392/1392**、Host.Core **195/195**、WPF Host Release **0 警告 0 错误**；真实音频/识别与实机验收未完成。


## 2026-12-24 — MOD-12 / R06.01 plan source and AI participation disclosure
- `SimBriefPlanResult` now exposes input source, AI involvement and explicit display text; preview UI shows them before the preview version. Network fetch truth remains separate from input origin. No AI is introduced by this change.
- Local Core 1378/1378, Host.Core 192/192, WPF Release 0 warnings/0 errors. Commit `b6c51e7`; TeamCity #107/#108 pending at record time.

## 2026-12-24 — MOD-12 / R06.01 pilot-confirmed preview activation
- Session plan context now accepts an operator-confirmed, current preview only when it matches the session callsign, is AIRAC-accepted and is aircraft-compatible; it does not validate navigation identity or change radio/phase/clearances. Callsign changes clear it.
- Host preview versioning/owner binding and WPF confirmation/activation controls added; main session table shows the active-plan label.
- Local Core 1374/1374, Host.Core 190/190, Python 11/11, WPF Release 0 warnings/0 errors. Commit `6789668`; TeamCity master #101 / Job 1 #102 success.

## 2026-12-24 — MOD-12 / R06.01 local SimBrief grant management
- Added `SimBriefAuthorizationReference` and `HostSimBriefAuthorizationWorkspace`; network fetch now requires a non-expired, non-revoked grant whose username-derived reference matches the current username; failed checks send no HTTP request.
- Added local grant/revoke/clear UI and 30-day grant; each fetch still requires explicit consent. Files store no username, password or token. Offline OFP preview keeps its synthetic marker.
- Added Core/Host tests; local Core 1372/1372, Host.Core 188/188, Python 11/11, WPF Release 0 warnings/0 errors. R06.01 remains in progress; TeamCity #97/#98 confirmed success. Commit `5572dd8`.

## 2026-12-24 — MOD-15 / R07.05–06 local aircraft capability profile persistence
- Added `HostAircraftProfileWorkspace` to save/load/delete per-title capability declarations (strict JSON, 256 KiB, 100 profiles, atomic writes); paid-licence and modified-version confirmations are never persisted.
- WPF compatibility window can save/load/delete profiles; loading clears old results. Identity/generation invalidation remains. No interface probing, plan activation or COM writes.
- Added 5 Host.Core tests; local Host.Core 184/184, WPF Release 0 warnings/0 errors. R07 remains in progress; TeamCity #95/#96 reported failure (logs inaccessible), needs review. Commit `22ea6b8`.

## 2026-12-24 — MOD-15 / R07.05–06 aircraft identity changes invalidate declarations
- `BridgeAircraftIdentity` now carries Bridge process instance and generation plus `SourceKey`; `BridgeAircraftIdentityReader.Read` attaches them and `FromJson` keeps its old call shape via optional parameters.
- `AircraftCompatibilityWindow` refreshes identity every two seconds; a changed title/process/generation, or unavailable/stale telemetry, clears the old category, paid-licence, modified-verification, six capability declarations and result text. Same identity keeps operator declarations.
- Added/updated 6 `BridgeAircraftIdentityReaderTests`; targeted 6/6 pass; Core and WPF Release builds 0 warnings/0 errors. No real aircraft probing, protected API, COM or MSFS validation. R07 remains in progress; development counts unchanged. Code commit `e679870`; TeamCity builds #85/#86 success.

## 2026-12-24 — MOD-14 / R06.07 candidate evidence must contain resolved target
- `AiracCompatibilityEvaluator` rejects nonempty substitute candidate lists that omit the evidence-resolved target with `AIRAC_TARGET_NOT_CANDIDATE`, preserving the original route; pilot confirmation cannot override. Empty/absent candidate lists keep the existing single-evidence-target auto-substitution rule.
- Added 1 Core test; local Core 1364/1364, Host.Core 161/161, WPF Host Release 0 warnings/0 errors. R06.07 remains in progress.

## 2026-12-24 — MOD-14 / R06.05–07 AIRAC pending confirmation structure
- Added `AiracPendingConfirmation` and `AiracCompatibilityResult.PendingConfirmations`; multiple substitute candidates now return the original waypoint, evidence-resolved target and deduplicated nonblank candidates while preserving the original route. Confirming the evidence target makes the result compatible and clears pending confirmations; mismatched confirmations still fail; single-candidate auto-substitution and missing-candidate rules are unchanged.
- Added 1 Core test; local Core 1363/1363, Host.Core 161/161, Python 11/11, WPF Host Release 0 warnings/0 errors. R06.06 remains in progress; development counts unchanged (modules 4/23/1/16, tracking 21/72/1/46, PC 0/19, full 0/44).

## 2026-12-24 — MOD-12 / R06.03 SimBrief OFP navlog parsing (offline sub-scope)
- Added `SimBriefNavlogParser`, `SimBriefNavlogFix` and `SimBriefNavlogParseResult`; parsed OFP `<navlog><fix>` fields including identifiers, optional type/via-airway and raw coordinates. Missing navlog/identifier/coordinate values and invalid coordinates are explicitly reported; at most 5000 points are parsed. `NavigationIdentityValidated` stays false.
- `SimBriefLatestPlanProvider.ParseDocument` attaches navlog results and promotes plans to `ParsedWithWarnings` when navlog issues exist. The WPF SimBrief preview shows the point count and first six raw points, clearly marked as not checked against navigation data.
- Added 4 `SimBriefNavlogParserTests`; local Core 1362/1362, Host.Core 161/161, Python 11/11, WPF Host Release 0 warnings/0 errors. No real SimBrief network, trusted navigation data, COM, Windows or MSFS validation. R06.03 remains in progress; development counts unchanged (modules 4/23/1/16, tracking 21/72/1/46, PC 0/19, full 0/44).

## 2026-12-23 — MOD-01 / R01.09 call-history date filter and retention cleanup
- Merged AI-A retention service (`68ff47c` -> `221d92c`) and AI-B date-range filtering (`e13eda7` -> `514e1e2`). Core retention validates every journal, protects active session IDs, never deletes corrupt, unknown, invalid or linked files, and reports failed deletions honestly.
- Host now filters call history by local date range (converted to UTC; end date inclusive), passes live session IDs as a protected set, and exposes a preview-then-confirm retention tab with age/session/size limits.
- Added 10 Core retention tests, 6 Host date-filter tests and Host retention/active-session coverage; local Core 1132/1132, Host.Core 103/103, Python 11/11, WPF Host Release build 0 warnings/0 errors. Code commit [f9e5e30](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f9e5e30b55fb40ea42b71a51a99ea8b8c7b6ab42) passed the [CircleCI](https://app.circleci.com/workflow/2ff311d3-cdbc-4e85-9a93-e30c65e28f47) `linux-sdk`, `linux-dotnet` and `windows-acceptance` checks. R01.09 entered ☑️ for the original checklist scope (call/readback history and event journal; date filter, retention cleanup and active-session protection integrated). Static encryption, cloud backup and history session restore are outside this checklist scope; Windows desktop and MSFS 2024 verification remain deferred. Development counts became 44 modules 4/16/1/23 and 140 items 20/47/1/72.

## 2026-12-23 — MOD-01 / R01.04 durable processed-event dedupe
- Added optional `IAtcProcessedEventStore` and `AtcProcessedEventJournalFileStore`; manager now loads and appends bounded event-ID records using message SHA-256 only, degrading to in-memory dedupe on persistence failure.
- Added 5 Core tests and 1 Host workspace test; local Core 1122/1122, Host.Core 95/95, Python 11/11, WPF Host Release build 0 warnings/0 errors. R01.04 remains in progress; session identity restoration, automatic telemetry, automatic traffic admission, cross-process identity and live MSFS verification remain open. Code commit [2bf37e2](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/2bf37e2799f792fa64f8b0809cf8a73d0ceef18f) passed the [CircleCI](https://app.circleci.com/workflow/cfe3c652-6568-4262-bb7f-752ef80db0e9) `linux-sdk`, `linux-dotnet` and `windows-acceptance` checks.

## 2026-12-23 — MOD-01 / R01.04 multi-session isolation acceptance tests
- Merged AI-A `8c6d8cd` (10 Core tests) and AI-B `f8514db` (7 Host tests) after ordering them behind `51fde25`; no production behavior changed. Windows Core regression filter now includes `AtcMultiSessionIsolationAcceptanceTests`.
- Targeted Core 10/10 and Host 7/7; local Core 1117/1117, Host.Core 94/94, Python 11/11; WPF Host Release build 0 warnings/0 errors. R01.04 remains in progress; live telemetry, auto traffic admission, cross-process identity, persistent dedupe and MSFS verification remain open. Code commit [cf5ff4d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cf5ff4d27bf4563441415319f8be764b6dd473f2) passed the [CircleCI](https://app.circleci.com/workflow/cd15a152-0bf2-4af6-9df0-eae9438e497c) `linux-sdk`, `linux-dotnet` and `windows-acceptance` checks.

## 2026-12-23 — MOD-01 / R01.04 multi-session phase controls
- Added `AtcSessionManager.TryTransitionFlightPhase` and `HostSessionWorkspace.TransitionFlightPhase`, with guarded phase transitions, missing-aircraft diagnostics and manager serialization.
- WPF MainWindow now has a phase selector and apply button; stale, invalid or missing sessions are rejected without changing state. The phase remains operator-driven and is not inferred from telemetry.
- Added 5 Core tests and 2 Host tests. Local Core 1107/1107, Host.Core 87/87, Python 11/11, WPF Host Release build 0 warnings/0 errors. Code commit [51fde25](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/51fde25aa2b492863a1c0cd89f0e7d6e4cbfb948) passed the [CircleCI](https://app.circleci.com/workflow/43c459c7-9cf6-419e-be59-c34f690fcc42) `linux-sdk`, `linux-dotnet` and `windows-acceptance` checks. R01.04 remains in progress.

## 2026-12-23 — MOD-01 / R01.01 and R01.03 language closure and spoken parameters
- AI-A added the missing English branches for deterministic session, manager, radio-handoff, phase, seat-guidance, response-engine and AI-candidate status text; language switches do not rewrite history.
- AI-B extended `AtcIntentParser` for Chinese/English digit-by-digit and grouped callsigns, English number words, spoken parameters and km/h-to-knot conversion; conflicting known intents become untrusted fields. Host now shows read-only fields recognized from the latest pilot message.
- Added 20 tests (`AtcLanguageClosureTests` 11, `AtcParameterRecognitionCompletionTests` 7, `HostRecognizedFieldsTests` 2). Local Core 1102/1102, Host.Core 85/85, Python 11/11, WPF Host Release build 0 warnings/0 errors. Code commit [460afb0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/460afb04467fd6bd211bd3b00e12749163276824) passed the [CircleCI](https://app.circleci.com/workflow/9d5aa272-b9ce-457a-8c6f-fa8bcce9c13d) `linux-sdk`, `linux-dotnet` and `windows-acceptance` checks; R01.01 and R01.03 move to development-complete.

## 2026-12-23 — MOD-38 / R04.10 external real-flight lane
- Added the reserved read-only external real-flight input models and `IExternalFlightTrafficSource`; targets cannot be filled from simulator traffic, position is nullable, and simulator/external stable keys are separate.
- Added `HostExternalFlightWorkspace` and `ExternalTrafficWindow` plus the Host “外部航班...” entry. The default lane is explicitly unconnected; incomplete, stale, invalid, duplicate or source-mismatched targets are hidden; provider failures clear the lane.
- Added 10 `HostExternalFlightWorkspaceTests`; local Core 1084/1084, Host.Core 83/83, Python 11/11, WPF Host Release build 0 warnings/0 errors. R04.10 interface reservation is development-complete; R16.04 and MOD-38 remain in progress because no real external provider is connected. Code commit [62947d0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/62947d0386f49e2a8df2fef2e345c3a9ba5a8135) passed the [CircleCI](https://app.circleci.com/workflow/5bdc2131-a8d4-40a5-b5dc-dba8fe496320) `linux-sdk`, `linux-dotnet` and `windows-acceptance` checks.

## 2026-12-17 — R01.10 clean Windows stage diagnostics
- Rebuilt the native-build wrapper from the last known-good diagnostic version, separating VsDevCmd initialization (exit 11) from sdk/build.ps1 (exit 21). Added SDK stage markers and line-based log parsing in report schema version 2. Exact Windows CI validation is pending.

## 2026-12-17 — R01.10 Windows native-build exit-code separation
- The latest CircleCI screenshot shows the native child process returned exit code 1, but the previous batch wrapper merged Visual Studio environment initialization and SDK build-script failures into one result.
- Added distinct wrapper exit codes (11 for VsDevCmd environment initialization, 21 for sdk/build.ps1), explicit SDK build-stage markers, and structured exit-code/stage fields in the diagnostic report.
- Added fixture assertions for SDK build stage markers. Official SDK native compile/link and live simulator validation remain unaccepted pending exact Windows and live-simulator evidence.

## 2026-12-17 — R01.10 Windows native-build diagnostics
- Recorded the CircleCI Windows native-build failure on commit 834e4a9. The supplied screenshot shows only the outer wrapper error; it does not establish the actual failure stage or prove a compiler error.
- Updated the CI script to emit named stages, original exception details, a PowerShell transcript, a machine-readable build report and failure-details.txt.
- The CircleCI job now invokes the build script in the current PowerShell session and uses teardown artifact capture so diagnostic evidence survives failure, cancellation or timeout.
- Exact diagnostic commit `da4feae03a0426504b2869867634cb815d4b0f5f`: Linux SDK and Linux .NET passed; Windows Acceptance failed. The GitHub status does not identify the failing step. CircleCI failure report command: `circleci run get 0d36b510-3c21-424f-8a0c-13cc2befd9e3 --failure-report`.
- GitHub Actions run `50064997349` on the same commit also failed before any job steps were recorded; no job logs were available. This does not establish a source/compiler failure.
- Inspect the failure report and artifacts before attributing the failure to a build stage or making a targeted correction. Native compile/link remains unaccepted; live simulator verification remains separate and pending.

## 2026-12-17 — R01.10 official SDK native Bridge CircleCI build
- The first GitHub Actions attempt failed before any job step started, so no native build was attempted there; the workflow was removed rather than counted as acceptance.
- Moved the official MSFS 2024 SDK Core download, MSI signature validation, installation and full sdk/build.ps1 native compile/link into the existing CircleCI windows-acceptance job.
- Added a machine-readable build report, SHA-256 evidence and CircleCI artifact storage for the executable and logs.
- This automates the native build without requiring the user to operate a Windows PC. It does not run MSFS 2024 or validate live CommBus/Coherent runtime behavior. R01.10 remains open pending Windows CI and live simulator acceptance.

## 2026-12-15 — Phase 1 accepted: final Core workflow and safety hardening
Accepted Core commit: dc2d62f34500bb74f6c67ddf6ff883f1f462330d
Exact CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49559389225
- Release build succeeded with 0 warnings and 0 errors.
- 220 automated tests passed, 0 failed, 0 skipped.
- Added end-to-end request/readback/correction/phase-change/radio-backed logical handoff acceptance coverage.
- Added stale-handoff cancellation and late-confirmation rejection coverage.
- Added pending-instruction and malformed-correction validation.
- Added radio-adapter exception handling for state reads, standby tuning and standby activation; failures do not falsely change the logical active controller.
- Added parser false-positive regression cases for controller handoff phrases, taxiway reports and regional-weather wording.
- Updated the formal Phase 1 acceptance record. Phase 2 remains locked pending a separate user instruction.


All notable project changes are recorded here.

## 2026-12-15 — M1-08 deterministic Chinese/English phraseology and parser coverage
Code commit: 85f25306e526c527fabf3085a71940bbb32af894
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49556169280 (Release build succeeded; 193 passed, 0 failed, 0 skipped)
- Added recognition for all seven controller positions through Chinese, English and DEL/GND/APRON/TWR/DEP/APP/ACC labels.
- Added deterministic Chinese/English phrase variants for all nine agreed Core intents.
- Added Chinese spoken-number, grouped-thousands, metric-altitude and flight-level parsing.
- Added structured route extraction.
- Made explicit message callsigns take precedence over aircraft snapshot fallbacks.
- Rejects conflicting/out-of-range parsed fields rather than silently selecting or replacing values.
- Added station-specific Chinese check-in response names and safe response tests for all Core intents.
- Readback now rejects ambiguous protected values and accepts grouped-thousands altitude text generated by the dispatcher.


## 2026-12-15 — M1-07 unified ATC session event journal
Commit: f9321da58a5c9f69e379a8e035b0f90d1d323a4e
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49550147583 (121 passed, 0 failed, 0 skipped; Release build succeeded)
- Added stable session IDs, unique event IDs, monotonic per-session sequence numbers and non-decreasing UTC timestamps.
- Correlated pilot messages and controller responses.
- Recorded readback instruction assignment, mode changes, trigger waits, dispatch, verification and correction.
- Recorded accepted/rejected phase transitions and controller handoff start, rejection, completion and cancellation.
- Exposed a read-only event journal while retaining existing typed histories.
- Durable persistence, search and export remain later product work.


## 2026-12-15 — M1-06 deterministic Chinese readback correction phraseology
Commit: ecb4689814d2cf1975a1ae367dbff05a9183e0d1
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49548858477 (110 passed, 0 failed, 0 skipped; Release build succeeded)
- Added a deterministic correction builder for incorrect and incomplete readbacks.
- Identifies wrong or missing callsign, runway, altitude, heading and speed fields.
- States the expected value and the reported wrong value where available.
- Rejects mismatched instruction IDs and correction data inconsistent with the pending clearance.
- Keeps the original pending instruction active until the readback is correctly verified.
- Actual TTS correction playback remains pending for the voice stage.


## 2026-12-15 — M1-05 Core readback dispatch modes
Commit: b54cb07f34a5a89f252f188dfd4f2b8d52f40189
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49547530848 (102 passed, 0 failed, 0 skipped; Release build succeeded)
- Added automatic, manual-click and push-to-talk readback modes to the Core session.
- Automatic mode generates a deterministic readback text payload when a protected instruction is assigned.
- Manual-click and push-to-talk modes require their matching explicit trigger.
- Added duplicate-dispatch protection and retained pending instructions until correct verification.
- Correct readback clears the pending dispatch; incorrect readback leaves it active.
- This is Core text dispatch only; actual TTS playback and audio scheduling remain in the later voice stage.
- Corrected the development gate: Phase 1 remains active; Phase 2 nationwide data work is locked until Phase 1 acceptance.


## 2026-12-15 — M1-04B2 second verified city-mapping batch
Commit: b78bd6d3c35d252ed1f19c4d17675ad906741ef9
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49544848747 (93 passed, 0 failed, 0 skipped; build 0 warnings/errors)
- Added 10 additional evidence-backed airport-to-city mappings, increasing the verified total from 10 to 20.
- Preserved separate government, CAAC, airport-operator or airline evidence URLs for each mapping.
- Kept the remaining 250 city mappings and all MSFS scene identifiers unverified.
- Extended the airport catalogue regression test to assert all 20 exact airport/city pairs.
- No frequency values were generated or imported; the production frequency master remains empty.
- M1-04B2 accepted after Release build and all 93 automated tests passed.

## 2026-12-15 — M1-04B1 first verified city-mapping batch
Commit: 2c98045cc24629abc927205ed818f828f1c47563
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49543732052 (93 passed, 0 failed, 0 skipped; build 0 warnings/errors)
- Added explicit city-mapping status and per-record evidence URL fields.
- Verified 10 core airport-to-city mappings from independent government, airport-operator, CAAC or airline sources.
- Kept 260 other city mappings and all MSFS scene identifiers unverified.
- Added validator rules and regression tests requiring source evidence for verified city mappings.
- No real ATC frequency data was added; the production frequency master remains empty.
- M1-04B1 accepted after Release build and all 93 automated tests passed.

## 2026-12-15 — M1-04A official airport identity registry
Commit: 3701607bcd9f5474ae491bbfc0d5c31b4b060869
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49541858505 (91 passed, 0 failed, 0 skipped; build 0 warnings/errors)
- Added 270 airport identity records transcribed from the CAAC 2025-12-31 transport-airport directory (27 pages).
- Added sequential project IDs and page-level source provenance for every record.
- Left city mapping, airport-level scheduled-service status and MSFS scene identifiers unverified instead of inferring them.
- Added AirportCatalog models, JSON reader/writer, validator, JSON Schema and regression tests.
- The production fictional frequency plan remains empty; no real-world frequency data was imported.
- M1-04A accepted after Release build and all 91 automated tests passed.

## 2026-12-15 — M1-03 fictional frequency catalogue and radio handoff
Commit: 00563310fe21027abe9a5d718bd6d5deba4de532
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49538822829 (84 passed, 0 failed, 0 skipped)
- Added typed versioned frequency plan models and JSON reader/writer.
- Added validation for COM range, frequency precision, 25 kHz grid and supported 8.33 kHz channel labels.
- Added relationship and handoff-route validation plus duplicate enabled-frequency detection within a simulated region.
- Added COM active/standby radio adapter contracts.
- Added manual and automatic handoff coordination; active controller changes only after a fresh active-frequency observation matches the catalogue target.
- Added tests for catalogue structure, radio mismatch/failure, readback gating and manual/automatic transfer.
- Real SimConnect radio I/O and national frequency data population remain pending.

## 2026-12-15 — M1-02 flight-phase state machine and controller handoff
Implementation/test commit: bc20546261236021829ba7a2632ee188fed76e99
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49533020732
- Added deterministic flight-phase transition rules with stale-state rejection.
- Added phase-to-controller mapping.
- Added active, expected and pending controller state separation.
- Added readback-pending handoff gate and a test proving a correct readback unlocks handoff initiation.
- Added radio-verification gate before changing the active controller.
- Added cancellation of stale pending handoffs after phase changes.
- Added regression coverage; build succeeded with 0 warnings/errors and 53 tests passed.

## 2026-12-15 — M1-01 structured readback verification
Commit: 67bd2b9111434defd50c5909549de78c802066a3
- Added a structured pending instruction model.
- Added text readback verification for callsign, runway, altitude, heading and speed.
- Added correct, incorrect, incomplete and no-pending result states.
- Pending instructions remain active after incorrect or incomplete readbacks and clear only after a correct readback.
- Added runway parsing for numeric and Chinese digit forms.
- Added regression tests; CI passed 17 tests.

## 2026-12-15 — Engineering foundation
Commit: 258d255ab780471f30566aa7d50894263dbe2441
- Added the product-wide requirements checklist and explicit completion policy.
- Added project master, decisions, API reference, testing, development status and handoff documents.
- Added a .NET 8 MSTest project for the existing ATC Core baseline.
- Extended GitHub Actions to build the Core/Demo project and run the Core tests.
- CI result: 7 passed, 0 failed, 0 skipped.


## 2026-12-16 — QA-001 airport mapping test baseline repair

Commit: 2b9cc20116aad2ed2dfd16a740fffb4fbf74a017

- Removed a stale test assertion that required exactly 20 verified city mappings, allowing the evidence-backed airport catalogue to grow.
- Preserved the original 20 city mappings as regression fixtures.
- Strengthened evidence validation so verified city mappings require HTTPS source URLs and non-empty city names.
- No airport data or runtime product code changed.
- CI run #122 passed: Release build 0 warnings/errors; 220 tests passed, 0 failed, 0 skipped.


## 2026-12-16 — Sixth nationwide airport service-city mapping batch

Data commit: f8fc47fe51fbf2820261ccf291440d81d1c2a6be

- Added 10 source-backed primary service-city mappings: Dalian, Yinchuan, Lanzhou, Ganzhou, Dongying, Anqing, Mudanjiang, Shenyang, Yuncheng and Zhongwei.
- Airport identity baseline remains 270 records; primary service-city mapping progress is now 69/270 verified, 201 pending.
- Catalogue version updated to 0.5.0. All verified mappings have HTTPS evidence; unverified city fields remain null.
- Administrative-location worklog now tracks 60 complete, 10 partial and 1 pending source records. No administrative-location schema field was added.
- CI run #126 passed: Release build 0 warnings/errors; 220 tests passed, 0 failed, 0 skipped.


## 2026-12-16 — Seventh nationwide airport service-city mapping batch

Data commit: 858706a06fb769deeb4212db23b51c4d9a2c9de7

- Added nine source-backed primary service-city mappings: Chizhou, Jiamusi, Datong, Zhangjiakou, Korla, Lianyungang, Golmud, Guyuan and Hanzhong.
- Catalogue version updated to 0.6.0; 78/270 primary service-city mappings verified, 192 pending.
- Administrative-location evidence worklog now tracks 66 complete, 13 partial and 1 pending records.
- Explicitly left Baishan Changbaishan and Jinzhou Jinzhouwan city mappings unresolved.
- CI run #128 passed: Release build 0 warnings/errors; 220 tests passed, 0 failed, 0 skipped.


## 2026-12-16 — Eighth nationwide airport service-city mapping batch

Data commit: 672725b7f5cee5e607e11d94d1e6cdfa3323760a

- Added ten source-backed primary service-city mappings: Xiangyang, Mianyang, Zhuhai, Beihai, Hengyang, Nanyang, Jingdezhen, Quanzhou, Quzhou and Changde.
- Catalogue version remains 0.7.0; 88/270 primary service-city mappings verified, 182 pending.
- Administrative-location evidence worklog now tracks 72 complete, 17 partial and 1 pending records.
- CI run #131 passed: Release build 0 warnings/errors; 220 tests passed, 0 failed, 0 skipped.


## 2026-12-16 — Confirmed Option A: MSFS airports as the airport base

- User selected Option A: use MSFS 2024 in-game default/installed supported third-party airports and scenery as the airport base.
- Reframed nationwide mapping from external real-world city/administrative-location research to mapping the 270 candidate airport records to MSFS facility/scenery identifiers and recording actual geometry capability.
- Archived the 88/270 city evidence and administrative-location source work as historical only; they are no longer stage-gate requirements or progress metrics.
- Reaffirmed that frequencies, controller positions, terminal/ACC sectors, handoff routes and ATC logic are project-authored. No real-world frequencies/procedures/handoff tables or MSFS airport frequency fields may populate the project frequency plan.
- Documentation-only update; no production code, airport JSON or schema was changed.


## 2026-12-16 — AIRMAP-001 official MSFS facility discovery

- Confirmed the official world-wide `SimConnect_RequestAllFacilities` API (SimConnect SDK 1.4.1+, MSFS 2024 Sim Update 3+), distinct from reality-bubble cache APIs.
- Updated the native bridge to use the world-wide API and added one-shot per-airport detail mode.
- Added airport `NAME64`, `REGION`, `CITY_STATE` and `COUNTRY` diagnostic fields while continuing to exclude simulator frequency fields.
- Added SDK preflight validation for the required API version.
- Preserved the 88 legacy airport-city association rows as 85 unique candidate city/service-area labels in `data/city-node-candidates.json`; no final control areas or frequencies are assigned.
- Added regression tests for the candidate seed catalogue. Live Windows SDK and MSFS validation remain pending.


## 2026-12-16 — AIRMAP-001 bridge update and CI

Latest bridge commit: b6fb3a3c81f14386636ca4b32f5a78173b0cc27b

- Added optional region disambiguation to `--airport-facility <ICAO> [REGION]`.
- .NET CI run #49662543285 passed: Release build 0 warnings/errors; 221 tests passed, 0 failed, 0 skipped.
- SDK portable CI run #49662543383 passed: wire and airport inventory packet assertions passed offline.
- Native Windows SDK build and live MSFS 2024 validation remain pending; AIRMAP-001 is still in progress.


## 2026-12-16 — AIRMAP-001 handoff/status verification

- Updated the authoritative handoff with the latest AIRMAP-001 task ledger, 85 city-node candidates / 88 seed associations and the Windows/MSFS validation requirement.
- Documentation snapshot CI run #49662864309 passed: Release build 0 warnings/errors; 221 tests passed, 0 failed, 0 skipped.
- No claim of native bridge compilation or live simulator compatibility is made.

## 0.2.0 — 2026-12-16
- Added schema-v2 MSFS airport mapping decision ledger with per-status coverage counters and backward migration for unreviewed schema-v1 ledgers.
- Persisted exact-name facility suggestions and ambiguous candidates without automatic acceptance or silent deduplication.
- Added source JSONL SHA-256 evidence, attributed facility review, selected-facility uniqueness checks and append-only review history.
- Added independent visual scenery review with reviewer, UTC timestamp, evidence reference/digest and scenery package identity.
- Clarified that no exact normalized-name candidate in a complete scan does not prove the airport is absent from MSFS.

## Unreleased — 2026-12-16
- Added single-session MSFS airport facility batch mode with unique per-request IDs and bounded per-airport timeout.
- Added resumable PowerShell nationwide scan orchestration and JSONL evidence assembly.
- Added .NET airport mapping import CLI that writes a separate generated ledger.
- Added conservative reconciliation for missing inventory region when a unique detail identity supplies the region.
- Added offline regression coverage for batch manifests and empty-region import behavior.
- Added a CI end-to-end smoke test for the mapping import CLI, including safe initialization when no baseline ledger exists.

## Unreleased — 2026-12-16 — automatic airport mapping and coverage report
- Added strict automatic facility identity verification with complete-scan, exact unique name, China COUNTRY field, valid two-letter ICAO REGION matching the standard four-letter ICAO ident prefix and consistent across inventory/root/result and optional catalogue ICAO gates.
- Added per-airport catalogue-bound evidence digests, raw scan digest retention and auditable automatic check lists.
- Preserved human review as an exception/override path for ambiguous and conflicting candidates.
- Added Markdown/JSON nationwide airport coverage report builder and CLI.
- Integrated report generation into the resumable PowerShell nationwide scan pipeline.
- Added unit and CLI smoke tests for automatic decisions and coverage report generation.


- Corrected SimConnect airport REGION semantics: it is an ICAO region identifier, not a country code; automatic verification now uses the separate COUNTRY field and a valid consistent ICAO REGION key (rule v2).

- Added MSFS 2024 local scenery-package inventory script and integrated it into the nationwide airport scan; added fixture-based PowerShell tests and CI parser coverage. Package-folder presence is not treated as VFS mount or visual-scene verification.

- Verified the ICAO-region v2 and scenery-package inventory updates in CI: 267/267 Core tests; PowerShell parser and fixture package inventory tests passed.

- Added review-facility and review-scene CLI commands for attributed manual decisions with evidence digests and package IDs; validated by end-to-end CLI CI smoke tests.

- Simplified nationwide scan startup: scan-airports.ps1 can auto-build the native bridge with the local official SDK and MSVC x64 environment, while retaining explicit resume/reset controls.

- Verified scan auto-build orchestration and manual review CLI changes in CI #49701917094 / #49701917226; Windows native SDK and live MSFS validation remain pending.

- Added complete-scan facility search and manual mapping for airports with no exact name candidate; selection is evidence-digest-bound and prevents duplicate facility assignment.

- Refined scenery package classification for core airport data, airport life/services, third-party airport packages, core generic scenery and third-party regional/world scenery; portable fixture CI passed.


## 2026-12-16 · AIRMAP-003-O1

增加机坪独立计数、状态及汇总，校验设施与几何的一致性。否决设施时清理失效状态并保留地景审核历史。修正覆盖报告中的旧 REGION 文案，补齐分组拒绝和不可用数量。全量扫描导入按键索引，按批复用完整性判断与源摘要。


## 2026-12-16 · AIRMAP-004-O1

全国覆盖报告增加中文待办分组和 JSON 逐机场任务，未采集前统一提示批量扫描。设施核验后单列地景与几何缺项。

离线验收记录：`d696ea2` 的 CI 49718275788 通过 282 项。`9a7a827` 的 CI 49718577959 通过 286 项，含 270 条目录回归。机场实扫数据未变。


## 2026-12-16 · AIRMAP-001-O1

☑️ AIRMAP-001-O1　[65a2a71](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/65a2a716533e911e1aafee81ff5b885371f810b7) 的 [Windows 和 Ubuntu 扫描回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49719852146) 各通过 15 个场景，含损坏、丢包、非零退出、重试、旧记录隔离及断点恢复。原清单与有效片段合并后可复现。[.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49719852243) 两次 Release 构建均为 0 警告、0 错误，286 项全部通过。仅验收测试进程驱动的离线流程。

- ☑️ AIRMAP-001-O2　[44bc6da](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/44bc6da01e7afb57ba4a6b65d7896b4339fd4b46) 的 [扫描与协议回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720236625) 已通过。Windows 和 Ubuntu 各通过 16 个扫描场景及独立测试目录中文匹配，MSVC x64 与 Linux g++ 通过 wire_test.cpp。此前中文样例改名后损坏用例未真正修改测试文件，已纠正并增加断言。[.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720236684) 287/287，构建 0 警告、0 错误。只验证离线读取器与导入链路，未编译官方 SDK Bridge。
- ☑️ AIRMAP-003-O2　[49d7b74](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/49d7b7486cf61c874824c475651e8ecf8d71f3fb) 通过 [Windows 与 Ubuntu 离线回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720435899) 和 [.NET 287/287](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720435913)。盘点能区分完整、部分、空目录、不可用，能识别缺失及损坏清单，避免误取服务包名称中的 LIFE。两平台各通过 16 个模拟扫描场景，未连接真实 MSFS。

## 2026-12-16 · 采用方案 B，启动 V2 阶段二

保留方案 A 的机场来源规则。实机验证调整为发布前必验，新增集中追踪清单。ARCH-201 初步核对目录 ID、设施证据、原创频率计划与 COM 交接接口。仅文档变更，未修改实机映射、正式频率、代码或安装程序。

## 2026-12-16 · ARCH-202 全国节点分组与交接评审

新增 [架构评审稿](ARCH_202_NETWORK.md)、[机场分组表](ARCH_202_AIRPORTS.csv)、[双向连接样例](ARCH_202_LINKS.csv) 和[复核记录](ARCH_202_CHECKS.md)。记录连续区调交接限制与旧计划迁移建议。只更新 docs，未启用新席位、频道或实机绑定。

## 2026-12-16 · ARCH-203 连续区调和转频设计

记录现有同角色限制、取消后重试同一目标的迟到回读风险及 COM 能力边界。新增[设计稿](ARCH_203_HANDOFF.md)、[场景表](ARCH_203_CASES.csv)和[离线推演](ARCH_203_CHECKS.md)。同步架构、接口、测试、频率、进度及交接说明。仅修改 docs。

## Unreleased · ROUTE-COV-01

Added offline exact-route/interval coverage validator, route-key and route-check commands, and synthetic regressions. No canonical routes, frequencies, runtime release or COM integration added.

## Unreleased · Reviewed route release preflight

Added pinned reviewed-route catalogue loading, offline initial-release and reroute gating, and an offline Demo route-release-test command. No live clearance, simulator writes, or canonical route data were added.

## Unreleased · Offline simulation pilot data

Added two independently specified Daxing–Jinan plans and one distinct return, separate offline-only numeric allocations, and pinned-data CLI regression. No canonical frequency or MSFS data changed.

## Unreleased · Read-only route preview

Added the Demo route-preview command, with Chinese text and JSON outputs, using independently pinned route and channel files. Added Core and Linux/Windows pilot regressions; no live clearance, frequency writes, SimBrief client, or new pilot data.

## Unreleased · R02.07 reviewed route batch audit

Audit every entry in a pinned expected route list against the existing offline reviewed route and channel catalogues. Retain duplicate, invalid and unassigned entries in the reported denominator. No new input integration or runtime authority.

## Unreleased · R02.07 second offline simulation batch

Added three pinned Daxing–Changsha sample plans with 16 ACC intervals and 15 directed handoff links, and verified them through the established offline tools. No production frequencies, runtime behavior, or completion flags changed.

## Unreleased · R02.07 shared-ACC, different-airport pilot

Added two pinned synthetic directions for Daxing and Beijing Capital sharing Beijing ACC but using distinct terminal seats. Existing offline checks cover swapped identities and missing dedicated approach handoff. No production or runtime change.

## Unreleased · R02.07 first pending acceptance register

Recorded eight predeclared simulator test requests, their missing evidence and the release/runtime gates. This is a documentation-only change; no route assignments, production frequencies, or acceptance marks added.


## Unreleased · ARCH-204 fallback handoff design review

Refined the offline fallback-handoff design with explicit failure-evidence boundaries, a versioned reviewed-rule contract, unique direct-fallback eligibility, separated handoff/radio/contact/control states, pilot-takeover behavior, audit fields and a future acceptance matrix. Documentation only: no runtime behavior, fallback rule, production frequency or module completion status changed.


## Unreleased · MSFS 2024 COM bridge capability audit

Compared the current native bridge and .NET radio contract with the MSFS 2024 Key Events and SimVars. Recorded the active-frequency direct-tune limitation, missing standby read/write/swap and COM3 frequency support, 25 kHz/airborne guard limits, accepted-versus-observed semantics, and missing handoff-correlated controller response. Documentation only; no radio code, runtime behavior, production frequency or completion status changed.


## Unreleased · V2 asynchronous handoff context review

Recorded the gap between the existing PendingHandoffId/event correlation and the current asynchronous coordinator, which does not carry immutable handoff, position, plan, connection-generation and observation context through every adapter call. Added proposed V2 contracts for HandoffOperationContext, per-COM capabilities, non-terminal operation results, controller-contact observations and logical controller-seat availability. Design only; no M1-09 API or runtime code changed.


## Unreleased · ARCH-203/204 documentation CI verification

Exact commit b36dabfbd2e6cfc42f53bda29320b374a5c64dc8 passed GitHub Actions run 49787732979: Release build 0 warnings/0 errors, 334 Core tests passed, Windows simulation-pilot smoke passed. This verifies repository regression health only; it does not accept the radio adapter or fallback-handoff feature.


## Unreleased · latest handoff snapshot

Recorded the latest verified main baseline and exact-commit CI evidence for the ARCH-203/204 review. No implementation or acceptance status changed.

## 2026-12-16 · V2 测试编译修复

修复 ARCH-203/204 回执测试 CS1061，补测重试和证据版本隔离。[a2d6e00 的验证](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49798591908) 367 项通过。同步 API 审查、测试、进度与交接记录。

## 2026-12-16 · V2 离线事件顺序测试

新增五项接管、交换去重、席位与有向连接恢复测试。[372 项通过](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49800105016)。仅涉及测试及文档。

## 2026-12-16 · V2 阶段三启动与 ARCH-203-W01 离线验收

- [cd7736f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cd7736f044e23249b6943388961df0f30702e05a) 增加按设备共享的写入协调器和 12 项回归，[CI 49804574563](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49804574563) 384/384 通过。
- [462676e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/462676e85a7fff262a72f817fab5a383edccbcd3) 处理发送前及回执后取消，更新接口说明，[CI 49804897592](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49804897592) 386/386 通过。
- 新增 Windows 专项检查和测试记录。[977fd92](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/977fd92f96ae43dba762e364cb8007ce415e1663) 的 [CI 49805066311](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49805066311) 通过。Ubuntu Release 两次构建均为 0 警告、0 错误，Core 386/386 通过。Windows 离线航线检查及 [14 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49805066311/job/153446900973) 通过。两平台均无失败或跳过。Windows 重跑的是上述 386 项中的 14 项。
- 更新总纲、需求、ARCH-203、开发状态、变更与交接记录。未开放实机转频。

## 2026-12-16 · ARCH-203-W02

☑️ ARCH-203-W02 离线会话接入。仅验收受控适配器下的 Core 路径。[17310d6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17310d65f8d3ad208c10e9a3f864bb4c5269be60) 增加 RadioHandoffSessionV2、协调器按请求撤权和 6 项回归。[CI 49806963869](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49806963869) 通过。Ubuntu Release 0 警告、0 错误，Core 392/392。Windows 离线航线检查及同一测试集中的 [20 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49806963869/job/153453513120) 通过，均无失败或跳过。

保留旧会话入口。新增离线换席通知和在途撤权处理，未启用真实 COM 或备用规则。

## 2026-12-16 · ARCH-203-W03 连续区调离线验收

- [60d12ec](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/60d12ecc32c114a9f6e7472f2fd755f6670afadc) 新增边界核验和七项离线测试，[399 项 Core 和 Windows 27 项电台回归通过](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49810121748)。
- [acafb99](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/acafb99215cc8759ec3c24281d47782bb4b78493) 防止改航回退或跳过重复席位，补充第八项测试、接口和测试说明。[CI 49810572058](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49810572058) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 400/400。Windows 离线航线检查通过，另重跑其中的 [28 项电台测试](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49810572058/job/153466211271)。两平台均无失败或跳过。
- 同步总纲、需求、架构、开发状态、变更记录与交接。

## 2026-12-16 · ARCH-203-W04 目标席回应离线验收

新增离线会话回应状态、来源绑定、去重、撤销、超时和共享 COM 失效检查。原五参数 Begin 入口继续可用。[cb9a089](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cb9a089579b99ba182b07b9a094e70da8b504bc7) 的 [CI 49813696487](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49813696487) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 413/413。Windows 离线航线检查通过，并重跑其中的 [41 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49813696487/job/153477251678)。两平台均无失败、无跳过。 同步更新接口、架构、功能清单、测试、状态和交接记录。

## 2026-12-16 · ARCH-204-W01 席位与有向连接健康事件离线验收

新增待交接目标席及单向连接的独立事件记录、证据摘要比对、过期与恢复检查。[ee24b52](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ee24b52c4045e9e35963f306844666bccb2fc952) 的 [CI 49815599433](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49815599433) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 428/428。Windows 离线航线检查通过，并重跑其中的 [56 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49815599433/job/153483915971)。两平台均无失败或跳过。 同步更新接口、架构、功能清单、测试、状态和交接记录。


## 2026-12-16 · ARCH-204-W02 备用候选资格离线实现

- 新增 `FallbackHandoffRuleV2`、`FallbackDirectedLinkV2` 和只读 `FallbackCandidateQualificationV2`；不接入运行时写入、席位切换或新交接创建。
- 新增 32 项专项回归，覆盖审核/撤销、有效期、版本与范围、故障证据、飞行员接管、控制代次、在途操作、COM 能力、唯一直接边、目标启用、故障域隔离及多候选拒绝。
- 基于 ARCH-202 CSV 对 236 条单连接机场记录分别核对进/出两个方向，共 472 项无 Approved 规则的 ManualOnly 检查。
- 更新 Windows CI，使其也运行 W02 专项用例。[CI 49826565406](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49826565406) 通过：Ubuntu Core 460/460，Windows 电台+W02 88/88，两端 Release 均 0 警告、0 错误。
- 正式备用规则仍为 0；频率主表未变；真实 Host 审批信任链及 MSFS/COM 实测未完成。W02 离线候选资格工程子任务已验收。


## 2026-12-17 · ARCH-204 官方签名与撤销验证范围校正

按用户明确批准的范围，移除额外的本地管理员二次确认、设备绑定确认凭据、本地停用审批接口及其专属测试。保留官方 ECDSA P-256 / SHA-256 签名、规范化规则摘要、可信密钥校验、签名密钥有效期/撤销检查、官方签名撤销快照、24 小时有效期和序号防回退。将实现命名调整为官方验证，不再使用双重审核或独立子任务编号。

官方验证仅用于 ARCH-204 原有规则审核与撤销设计，验证通过仍只允许只读候选资格核验，不激活运行时、不创建交接、不写 COM、不换席。44 个模块、140 个追踪项和正式备用规则数量均不改变。

精确提交 [7cc1b6e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7cc1b6e6b907952fb38aa5b304df3b729ab59087) 的 [GitHub Actions 49843320208](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49843320208) 已通过：Ubuntu Release 构建 0 警告、0 错误，Core 476/476；Windows Release 构建 0 警告、0 错误，定向电台/备用资格/官方签名与撤销回归 104/104；Windows simulation-pilot 构建及离线路线验证通过。两平台均 0 失败、0 跳过。

## 2026-12-17 · MOD-19 / R03.04 · COM1/2 备用频率只读遥测

[代码 5c2c9ac](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5c2c9ac9617e6151cee43a122edb545fc083694d) 在 [Bridge](../sdk/bridge.cpp) 中单独订阅 COM1 和 COM2 备用频率，增加可空的 `com1StandbyKhz`、`com2StandbyKhz`。单路缺值、格式异常、过期或无法准确转换为整数 kHz 时输出 null。保留原有活动频率、发射选择和 TUNE 限制。独立读数不能证明主备同步、手调或交换成功。

代码提交的 [SDK 离线测试](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49873992865) 和 [.NET 回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49873992951) 通过，Ubuntu Core 476/476，Windows 定向 104/104。[1b92617](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/1b9261736e30520ea758f2ba2149ec5696d782dd) 仅更新 `.github/workflows/sdk-portable-tests.yml`，新增的 [Windows MSVC x64 电台协议测试步骤](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49874268654/job/153692487983) 已通过。尚未用官方 SDK 编译完整 Bridge 或接入 MSFS 2024。

⚠️ 完整主备读回和兼容性仍待验，未更新产品完成数。

## 2026-12-17 · V2 阶段二 · ARCH-201 机场标识复核

当前按用户要求先完成 V2 阶段二技术架构，暂停阶段三正式开发。保留已有实现和历史验收记录，阶段二完成并经用户确认后再恢复编码。[ARCH-201 复核](ARCHITECTURE.md#arch201-review)记录了目录换版风险、账本与地景证据、v1 兼容性、绑定失效及回退设计。仅文档变更，未改动产品功能、数据、测试或清单勾选。

## 2026-12-17 · V2 阶段二设计送审

[技术方案与 140 项矩阵](STAGE_2_REVIEW.md)覆盖原有 44 个模块。复核 ARCH-201 至 204，补充机模与接口边界、调度、账号及统一交付设计，校正此前仅有活动频率的过时描述，保留原代码与产品状态。[设计提交 e73c12c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e73c12cf35ebfd7daaab35079df2f957759be8ba) 的 [CI 49878990720](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49878990720) 已通过。Ubuntu Core 476/476，Windows 定向 104/104，均无失败或跳过。本次仅更新送审、检查及交接文档。阶段三继续暂停。

## 2026-12-17 · 阶段三恢复，MOD-09 / R05.03

带机场参数的实时 Bridge 在连接及首个有效遥测后请求设施。失败最多重试两次，单次 15 秒，分别等待 1 秒及 3 秒。通过列表校验后才输出同一请求的数据，明确缺滑行数据时允许保留完整的其他设施记录。专用写线程隔离慢输出并限制缓存。管道完全堵塞时仍可能收不到数据，输出失败或控制消息严重积压时结束隔离连接，Host 需要负责恢复。无参数遥测、机场清单、单机场和批量扫描命令保持原用法。未修改正式地景账本、频率、自动驾驶或电台写入规则。[代码 9113c2f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9113c2f9b269c32f483359aaba97d2678ed00de0) 的 [SDK 离线检查](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49884235031) 和 [.NET 回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49884235051) 已通过，含 Linux C++、Windows MSVC x64 电台和设施恢复、Windows 实际匿名管道停读、两平台机场扫描回归、Ubuntu Core 476/476 及 Windows 定向 104/104。尚未在游戏中验收。

## 2026-12-17 · MOD-09 / R05.03 设施接收组件

为后续 Windows Host 提供 .NET 接收层，核对当前机场证据、进程实例、飞行代次、请求与完整列表；故障、过期或场景变化时清除旧快照。增加同一专项的 Windows 离线回归，不声称桌面接入或实机验收。未改正式设施账本、频率和其他功能，完成数不变。

## 2026-12-17 · MOD-09 / R05.03 子进程接线

新增只读宿主进程适配器，连接既有实时设施接收组件与 Bridge 标准输出；启动、退出、撤销及换代隔离。新增真实子进程管道的离线集成用例及 Windows CI。不改真实地景或许可证据，不声称实际桌面 UI、SimConnect 或 MSFS 2024 已验收。

## 2026-12-17 · MOD-11 / R05.04 离线机位识别

使用当前设施清单隔离机位证据，拒绝歧义、过期和冲突；仅明确的同机位审核证据可用于认定远机位。不增加运行数据、不控制廊桥，不视为实机通过。

## 2026-12-17 · MOD-09 / R05.05 离线滑行规划

增加严格的有向路网输入校验与候选路线规划、逐段重验；禁止跑道、越过等待点、路网信息推测及未经核验的放行。新增离线测试，不修改正式机场数据或启用运行行为。

## 2026-12-17 · MOD-13 / R06.02 离线手动航线录入

新增参数式手动录入与草稿预览，保留航点与航路原序；不导入计划、不解析未知导航点、不激活航班。保留实机和完整交互验收。

## 2026-12-17 · MOD-13 / R06.02 手动草稿审阅

增加位置级航点差异与会话内草稿整版确认；旧审阅、跨目录版本和并发覆盖受限制。不改变活动计划、不导入文件、不激活航班。

## 2026-12-17 · AIRMAP-004 全国覆盖报告回归修正

保留空账本回归；正式账本 CI 按实际记录校验总量和分类，不再拒绝非零覆盖本身。增加现有合成证据的报告验证，不修改生产账本。

## 2026-12-17 · MOD-13 / R06.02 原入口审阅确认

原手动参数入口接入整份草稿的差异审阅、明确确认与取消；不启用新界面、文件读入或运行计划切换。


## 2026-12-17 · MOD-19 简化正常自动转频方案确认

用户确认正常转频采用全自动、无逐步人工确认的操作体验。系统负责判断转频时机、选择项目原创频率、自动切换电台、联系下一席位并在后台完成交接；手动转频保留，飞行员拥有最高控制权。异常恢复留在后台，未知结果不盲目重试，未确认接收前不释放原管制责任。本次仅更新设计与交接文档，不代表功能已实现或验收通过。


## 2026-12-17 · 取消 R02.07-B01 固定八条试飞路线

按用户决定，原 B01 八条预设路线全部取消并归档。用户将在 MSFS 2024 中自由选择实际航线进行测试。R02.07 通用航线计划解析、逐段区调覆盖和原创频率校验仍保留。无代码修改，无任务编号或验收勾选变化。

## 2026-12-17 · 用户确认产品可靠性与简化操作原则

用户确认：机场编号、席位共享、全国区调、AIRAC 兼容和备用管制由项目内部负责，不再要求用户逐项决策。正常游戏不主动制造故障或数据冲突；数据兼容、自动转频、恢复和安全降级由后台处理；界面保持简单，飞行员拥有最高控制权。更新需求、架构、阶段门禁、状态和交接文档；无代码修改、无任务编号或完成状态变化。

## 2026-12-17 · MOD-01 / R01.09 本地持久化事件历史离线子任务

新增可选本地 JSONL 事件存储、会话列表与完整读取，并增加顺序、身份、时间戳、容量、损坏文件和存储失败隔离回归。精确提交 b072ace 的 Ubuntu Release/Core 全量和 Windows 定向事件日志 CI 通过。生产 Host 接线、界面、搜索、导出、保留策略和加密仍未完成；不改变产品清单勾选或任务编号。


## 2026-12-17 · MOD-01 / R01.09 通话与复诵历史查询

新增通话/管制回复关联查询、完整复诵生命周期查询、未完成通话保留、关联与顺序冲突拒绝、只读结果及大小写不敏感的重复 JSON 字段检测。代码提交 e93286c；精确 CI 49926746688：Ubuntu 553/553、Windows 定向 14/14，全部通过。生产 Host、UI、搜索/导出、保留策略、加密及实机验收仍未完成；R01.09 不打勾。

## 2026-12-17 · MOD-01 / R01.09 通话搜索与 JSONL 导出

新增跨会话/单会话通话搜索（呼号、文本、席位、UTC 时间、结果数过滤）和完整版本化 JSONL 导出。搜索在任一会话损坏时整体失败，导出先验证源日志且不修改原始记录。代码提交 [a7719fc](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a7719fcfce019f4ede59617a1cc974f2e5957a4a)；CI [49928813622](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49928813622)：Ubuntu 559/559、Windows 定向 20/20，全部通过。生产 Host/UI、保留策略、加密和实机验证仍未完成；R01.09 不打勾.


## 2026-12-17 · MOD-01 / R01.10 确定性安全许可审核门

新增推离/滑行/起飞/着陆的结构化许可候选与确定性证据审核门。仅可信 Host 证据提供器可供数；缺少、过期、冲突或无效证据一律拒绝。正向结果仅允许提交管制员复核，不等于发出许可，不写 COM 或 MSFS。代码提交 [7823e6c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7823e6cc0a62391ea4463fdeead3247f3bfe8d64)；CI [49930834125](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49930834125)：Ubuntu 575/575、Windows 定向 16/16，全部通过。生产证据提供器、AtcSession 接线和实机验证仍待完成；R01.10 不打勾。



## 2026-12-17 · MOD-01 / R01.10 AtcSession 审核接线与持久化审计

将安全许可审核门接入 AtcSession，增加审核申请/完成/取消事件及同一关联编号；完整记录审核结论、拒绝原因和结构有效的证据快照。会话呼号、席位或飞行阶段在异步取证期间发生变化时，原本通过的结果会被降级为拒绝。新增许可审核历史查询；本地日志升级为 V2 并继续读取 V1。代码提交 [6c7758b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6c7758b13d4211231cfd71b4e10d4ffc4a4873eb)；CI [49934211075](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49934211075)：Ubuntu 581/581、Windows 新增定向测试 5/5，全部通过。

## 2026-12-17 · MOD-01 / R01.10 证据新鲜度最终时刻核验

修正异步取证耗时导致的证据过期窗口：现在以证据提供器返回后的审核时刻计算数据年龄，取证期间超过五秒的数据会被拒绝。新增延迟提供器回归测试。代码提交 [90325ec](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/90325ec3093eca3b53590f36decefa4beb5e34f2)；CI [49934924009](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49934924009)：Ubuntu 582/582、Windows 许可审核 17/17、会话审核 5/5，全部通过。生产证据提供器、Windows Host/UI 和 MSFS 实机验收仍待完成；R01.10 不打勾。


## 2026-12-17 · MOD-01 / R01.10 Bridge 环境天气观测扩展

Bridge 新增风速、风向、环境粒子可见度、温度和降水采样，附采样位置、时刻与年龄；Host 新增有进程/代次/序号绑定的强类型天气观测和过期清除。每项独立范围校验，异常字段保持未知。增加 Linux/Windows 可移植 C++ 测试和 Host 管道测试。该数据不是 METAR/RVR 或机场天气，不生成安全许可结论；官方 SDK 原生编译和 MSFS 实机验收仍待完成。

## 2026-12-17 · MOD-01 / R01.10 环境天气观测 CI 验收

代码提交 [87a3843](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/87a3843c7f986515910c1c42e2238abc4e083f14)，测试修正 [3f50902](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3f5090240ba5c21d93ef766fa15fd73b5832cb6d)。[.NET CI 49941076053](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49941076053) 成功：Ubuntu 586/586，Windows Bridge Host 14/14、许可门 17/17、会话审计 5/5、日志 21/21。[SDK CI 49941076071](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49941076071) 的 Linux/Windows 可移植测试和扫描恢复测试全部通过。原生 Bridge 官方 SDK 编译及 MSFS 实机测试仍未完成。

## 2026-12-17 · MOD-01 / R01.10 · SimConnect nearby-aircraft observation

Added a bounded 100 km SimConnect aircraft-object query using SIMCONNECT_SIMOBJECT_TYPE_AIRCRAFT. The Bridge parses fixed-width identity and motion fields, tracks the SDK's 1-based entry index and reported total, and emits per-target records plus a completeness summary. The portable batch validator rejects missing/duplicate/inconsistent entries, invalid required values and object counts above 256. The Windows Host independently validates provenance, bounds, counters, duplicate rows and transport completeness. No-response remains unknown; partial data is never separation proof.

Added portable C++ batch tests and .NET real-pipe Host tests. The feature remains an observation layer only: no separation algorithm, runway occupancy, clearance evidence provider, official SDK native build or live MSFS test is claimed.

## 2026-12-17 · MOD-01 / R01.10 · 周边飞机采集 CI 验收

代码基线 [c05d448](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c05d44866f3a1e3fc09bb59167d48c809f93ac93)：[.NET CI 49945652400](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49945652400) 与 [SDK Portable CI 49945652513](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49945652513) 均成功。新增 C++ traffic batch 回归、Windows/MSVC 便携测试及 Windows Host 离线管道测试通过。官方 SDK 原生 Bridge 编译与 MSFS 实机采样仍未完成。

## 2026-12-17 · MOD-01 / R01.10 · Traffic ground track and deterministic projection

Extended each nearby-aircraft sample with true ground track, sample elapsed time and receipt-age provenance. The Bridge requests GPS GROUND TRUE TRACK in radians, converts it to degrees, uses a zero course only for stationary objects at or below 1 kt when the SimVar is unavailable, and rejects moving objects without a valid track. Corrected the traffic definition's vertical-speed unit to feet per minute; the portable wire contract now pins the ten numeric fields and 58 eight-byte definition elements.

Added TrafficSeparationEvaluator with an explicit policy and no implicit minima. It validates process/generation/sequence binding, complete enumeration, freshness, sample-time alignment and prediction-horizon coverage; projects all aircraft to the current assessment instant; and checks overlapping horizontal/vertical conflict windows. The output is TrafficProjectionStatus, not the operational clearance status. It is not connected to the production evidence provider and cannot issue a clearance.

Validation: [.NET CI 49976980373](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49976980373) passed 607/607 with no skips; [SDK portable CI 49976674660](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49976674660) passed on Linux and Windows/MSVC. Official SDK native compilation and live MSFS testing remain open.

## 2026-12-17 · MOD-01 / R01.10 · Runway occupancy observation first implementation

Added RunwayOccupancyEvaluator as a projection-only observation layer using reviewed live airport facility evidence and the existing complete nearby-aircraft snapshot. It resolves a requested runway end against the facility's primary/secondary designations, validates the complete runway row set and geometry, projects aircraft positions into a runway-centered rectangle, checks on-ground and low-AGL aircraft, and requires the entire runway footprint to fit inside the traffic observation radius.

Hardened LiveAirportFacilityReceiver runway-row validation for physical geometry bounds, endpoint identifiers/designators and operational flags. Added 19 offline evaluator tests, multi-runway receiver fixtures and a Windows CI test step.

The output uses RunwayObservationStatus, not operational RunwayOccupancyStatus. A negative observation means only that no on-ground or configured low-AGL aircraft was detected in the supplied SimConnect aircraft set. It is not runway-clear evidence, does not include ground vehicles or all external multiplayer providers, and is not connected to the operational clearance gate. Validation: [.NET CI 49991883433](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49991883433) passed on fd07bc7b3f57d0f65bff356a424e0a16a65f1812 (Core 626/626; Windows runway evaluator 19/19 and full Windows simulation-pilot job passed). [SDK portable CI 49991883365](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49991883365) also passed on Linux and Windows/MSVC. Official SDK native compilation and live MSFS testing remain open.

## 2026-12-17 · MOD-01 / R01.10 · Airport-local ambient weather observation first implementation

The Host now preserves Bridge weather sample elapsed time and cross-checks the reported weather age against the telemetry elapsed clock. Inconsistent weather timestamps are rejected without stopping telemetry.

Added AirportAmbientWeatherEvaluator as a locality/freshness qualification layer. It requires reviewed current airport facility evidence, same process/generation/sequence, fresh weather and telemetry, a ground-level user aircraft, sample/user co-location and proximity to the airport reference coordinate. Added 18 offline evaluator tests, one Host timestamp-alignment regression and a Windows CI test step.

This is only an airport-proximate ambient SimVar observation. MSFS 2024 marks legacy SimConnect weather station/interpolated observation functions deprecated; ambient weather SimVars are calculated at the user aircraft position. AMBIENT VISIBILITY is particle visibility, not METAR visibility or RVR. The evaluator does not produce METAR, RVR, cloud base or WeatherOperationalStatus.WithinLimits. Validation: [.NET CI 49993348125](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49993348125) passed on 9f4b94e9af90735326179272f056ddc5c2d8782b (Core 645/645; Windows Host 20/20 and airport ambient weather evaluator 18/18; full Windows job passed). [SDK portable CI 49993348173](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49993348173) also passed on Linux and Windows/MSVC. Official SDK native compilation and live MSFS testing remain open.

## 2026-12-17 · MOD-01 / R01.10 · METAR/SPECI parser first implementation

Added a source-independent MetarReportParser for simulator-provided raw METAR/SPECI strings. It extracts wind/gust, variable direction, prevailing visibility and qualifiers, runway visual range, weather codes, cloud layers/ceiling, temperature/dew point, altimeter, modifiers and remarks. Unknown groups remain unparsed; missing values are not inferred.

Added 24 offline parser tests and a Windows CI step. The parser does not fetch METAR, resolve report freshness or produce operational weather status.

The Coherent call index lists GET_METAR_BY_IDENT and GET_METAR_BY_LATLON, but listener documentation remains Work In Progress without a stable signature/return schema. This is only a candidate simulator source; no runtime adapter is connected. Validation: [.NET CI 49996203126](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49996203126) passed on 5b9bd6ef1db1b971a20453467fb1583a751cb6bc (Core 669/669; Windows METAR parser 24/24 and Host 20/20; full Windows simulation-pilot job passed). [SDK portable CI 49996203017](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49996203017) passed on the same commit; Linux and Windows/MSVC portable and scanner-recovery suites succeeded.

## 2026-12-17 · R01.10 · METAR UTC timestamp and freshness

Added deterministic DDHHMMZ calendar resolution using the nearest valid UTC date in the previous/current/next month, with leap-year and month-boundary handling. Future reports, impossible/ambiguous date groups and stale reports are rejected. Added explicit freshness policy with no production default and regression coverage for boundary conditions. This layer does not retrieve weather or create operational weather clearance evidence. Exact-commit [.NET CI 49997238241](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49997238241) passed on cbfd5cd12153975bf2c71d82909a5405b1b47819: Core 678/678; Windows METAR parser 33/33, including timestamp and freshness regressions; full Windows simulation-pilot job succeeded.


## 2026-12-17 · R01.10 · Coherent METAR panel-to-Host transport first implementation

Added a bounded panel CommBus result adapter and a native Bridge subscription for `ChineseAiAtc.Metar.Result.v1`. The versioned envelope carries a request GUID, airport identifier and raw METAR string. The native Bridge accepts only one complete packet; it rejects multi-packet events because the SDK does not expose a message correlation token that would make cross-sender fragment assembly safe. The Host validates the exact JSON schema, station/airport match and METAR syntax, and exposes the result as an observation with a local receipt timestamp. Duplicate request IDs are suppressed.

The official CommBus API documents the JavaScript `callSimConnect` and C++ `SimConnect_SubscribeToCommBusEvent` flow. The candidate `GET_METAR_BY_IDENT` listener remains Work In Progress without a published parameter/return schema, so the provider call and response extractor are injected and are not claimed as live-integrated. CI, official SDK Bridge compilation and in-simulator provider verification remain separate gates.


Exact-commit validation on `96c14fee42e48689f1d2fa1119d8d83ef4b51720`: [.NET CI 50004940811](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50004940811) and [SDK portable CI 50004940829](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50004940829) both succeeded. Full Core and Windows simulation-pilot jobs passed; Linux GCC, Node, Windows/MSVC portable C++ and scanner-recovery jobs passed. Official SDK compilation of the complete Bridge and live simulator provider verification remain open.


## 2026-12-17 · 官方 SimConnect CommBus SDK 构建前置检查

为原生 Bridge 构建脚本增加官方头文件 API 契约预检，并新增缺失接口逐项拒绝回归。预检覆盖机场全量设施请求 API、CommBus 订阅/接收接口、接收结构继承关系所需 token、payload 宏及分包字段。测试在 Ubuntu 与 Windows PowerShell 通过。精确提交 [95c002b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/95c002b5b2a8af207c71f3d7334608b2cab84aa6)；[SDK CI 50008176401](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50008176401) 与 [.NET CI 50008176454](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50008176454) 均成功。完整官方 SDK Bridge 编译和 MSFS 2024 实机验证仍未完成，不改变 MOD-01 / R01.10 状态。


## 2026-12-17 · Coherent METAR Host outer-envelope hardening

The Host now rejects extra properties on the Bridge-to-Host `coherentMetar` JSONL wrapper and accepts only the exact `type`/`source`/`payload` contract. Added real child-process pipe tests for unknown wrapper properties and duplicate request-ID replay with a conflicting report body. This is protocol hardening only; it does not authenticate the sender, verify the live Coherent provider, or connect METAR to operational clearance.

Validation for [d19104a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d19104a9ef12597b3ecfcb586e6a969fa7db28bf): [.NET CI 50012527112](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50012527112) passed; Release 0 warnings/0 errors, Core 687/687, Windows Host 24/24 and full simulation-pilot job successful.


## 2026-12-17 · Coherent METAR native packet-boundary hardening

The Bridge now checks the received CommBus buffer length against the SDK-defined `rgData` offset before reading event fields. Payload extraction uses a bounded packet view and requires a NUL terminator within the received byte range. Added portable C++ regressions for truncated headers/offsets, unterminated and empty payloads, oversized payloads and invalid packet metadata. Full official SDK compilation and live simulator verification remain separate gates.


## 2026-12-17 · Coherent METAR native packet-boundary validation

Exact-commit CI for [6b7c31e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6b7c31e662a43924e9c98ffca6394fd9e10a3e56) passed: [.NET CI 50013673041](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50013673041) completed the Core and Windows offline simulation-pilot jobs successfully; [SDK portable CI 50013672884](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50013672884) passed Linux GCC/Node, Windows/MSVC x64 and both scanner-recovery jobs. This does not replace full official SDK Bridge compilation or live MSFS 2024 verification.


## 2026-12-17 · R01.10 METAR parser contradiction and fraction hardening

Reject contradictory CAVOK plus separate prevailing visibility/RVR groups in either token order. Accept only positive proper statute-mile fractions; malformed, zero, improper and overflowing fractions remain unparsed rather than becoming numeric visibility. Added offline regression coverage. No weather minima, source-authenticity claim, production evidence provider or clearance behavior is introduced.


## 2026-12-17 · R01.10 METAR parser hardening — CI passed

Exact-commit [.NET CI 50015976842](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50015976842) passed for [7c91a5a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7c91a5a7d581983b3103ccb38b5c68dc348fc9b1): Core 690/690, Windows METAR parser 36/36, and full Windows offline simulation-pilot job succeeded; no failures or skipped tests. Official SDK Bridge build and live MSFS validation remain separate gates.


## 2026-12-17 · R01.10 ICAO RVR trend suffix compatibility

The METAR parser now accepts the ICAO/WMO appended U/D/N RVR tendency suffix for metric reports while retaining the existing U.S. FT slash-suffix form. Added a metric variable-RVR regression. No operational minima or clearance behavior is added.


## 2026-12-17 · R01.10 ICAO RVR trend suffix — CI passed

Exact-commit [.NET CI 50016864402](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50016864402) passed for [6535bce](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6535bce9f69659ae7de61eae7ac239d7abd152a5): Core 691/691, Windows METAR parser 37/37, and full Windows offline simulation-pilot job succeeded; no failures or skipped tests. Official SDK Bridge build and live MSFS validation remain separate gates.


## 2026-12-17 · R01.10 METAR RVR runway-designator bounds

Accept RVR runway designators only in the range 01–36 with optional L/C/R suffix. Invalid groups remain unparsed instead of creating runway-visual-range observations. Added invalid and boundary regression tests. This does not establish airport runway existence or operational minima.


## 2026-12-17 · R01.10 METAR RVR runway-designator bounds — CI passed

[.NET CI 50019553470](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50019553470) passed for [a41715b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a41715bdff1c997e66318f21463d92c549a03842): Linux Release/Core 693/693; Windows METAR parser 39/39; full Windows offline simulation-pilot job succeeded; 0 failures and 0 skipped tests. No airport runway existence or operational-minima decision is inferred.


## 2026-12-17 · R01.10 exact runway-specific METAR RVR qualification

Added an observation-only evaluator that requires an explicit freshness policy, exact airport-station match and exactly one RVR group for the requested runway. Missing/duplicate groups, stale/future/invalid reports and invalid inputs return Unknown. It does not establish source authenticity, airport runway existence or operating minima, and does not connect to clearance.


## 2026-12-17 · R01.10 exact runway-specific METAR RVR qualification — CI passed

[.NET CI 50022132055](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50022132055) passed for [8d4e86a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/8d4e86a4c4060354cc660f37a4323c27bd566e96): Linux Release/Core 701/701; Windows METAR parser 39/39; Windows runway-specific RVR evaluator 8/8; full Windows offline simulation-pilot job succeeded. Zero failures and zero skipped tests. The test fixture/import issues from the two earlier attempts were corrected. This evaluator remains observation-only and does not establish source authenticity, runway existence or operating minima.


## 2026-12-17 · R01.10 bind runway-specific METAR RVR to reviewed airport facility

Added an evaluator that requires a current, still-bound reviewed airport facility batch and an exact unique runway-end match before returning the fresh runway-specific RVR observation. Missing/stale/withdrawn facility evidence, incomplete or ambiguous runway data, airport mismatch and unavailable RVR return Unknown. No source authenticity or operating-minima claim is added.


## 2026-12-17 · R01.10 reviewed-facility binding for runway-specific METAR RVR — CI passed

[.NET CI 50024312019](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/50024312019) passed for [61670bd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/61670bdc24c90da9ced7c6794d488ad0769e08cf): Linux Release/Core 708/708; Windows METAR parser 39/39; Windows runway RVR evaluator 8/8; Windows reviewed-facility RVR binding 7/7; full Windows offline simulation-pilot job succeeded. Zero failures and zero skipped tests. The two earlier test-only issues were corrected; accepted CI includes all tests and no skipped tests. This binding layer remains observation-only and does not authenticate the weather sender or determine operating minima.


## 2026-12-17 · GitHub Pro Actions cost-control policy

Optimized CI triggers without moving the private repository or purchasing external runners: docs-only .NET changes are ignored; same-workflow/ref runs cancel superseded runs; Linux tests remain on code pushes; The .NET Windows compatibility job runs for pull requests, manual dispatches, and explicitly tagged main acceptance commits containing [windows-test]; SDK/Panel changes retain their existing Linux/Windows matrix. Feature completion still requires Windows success. This policy does not make Pro usage unlimited; an account-level zero-overage budget must be configured separately. CI validation for the policy change is pending.

## 2026-12-17 · Add CircleCI Free CI configuration (validation pending)

Prepared .circleci/config.yml for the existing private GitHub repository. It defines Linux .NET/Core/airport/route tests, Linux Node/C++ SDK tests, and opt-in Windows .NET/MSVC/PowerShell acceptance tests. Free-plan use is limited to 30,000 monthly credits; Windows acceptance is gated by [windows-test] or a manual pipeline parameter. No repository migration, branch creation, public exposure, or server purchase. CircleCI GitHub authorization and the first real pipeline remain pending; no CI pass is claimed.


## 2026-12-17 · Add CircleCI Free CI configuration (validation pending)

Prepared .circleci/config.yml for the existing private GitHub repository. It defines Linux .NET/Core/airport/route CLI tests, Linux Node/C++ SDK tests, and opt-in Windows .NET/MSVC/PowerShell acceptance tests. Free-plan use is limited to 30,000 monthly credits; Windows acceptance is gated by [windows-test] or a manual pipeline parameter. No repository migration, branch creation, public exposure, or server purchase. CircleCI GitHub authorization and the first real pipeline remain pending; no CI pass is claimed.


### CircleCI 配置提交记录

- 初始配置与文档：44c4da56cbe65bebecf9f9d632a422d2a049f9ca（新增 .circleci/config.yml；更新 DEVELOPMENT_STATUS、HANDOFF、TESTING、CHANGELOG）。
- Shell 测试换行字面量修正：ca0468ea48bb9b078f8e698abd554aeceb47049b。
- Windows PowerShell Core 安装改为 .NET 全局工具回退，不依赖 Chocolatey 管理员权限：835a3993bb0c9f2717d732e2378c73e7eec4afdb。
- 当前 main：835a3993bb0c9f2717d732e2378c73e7eec4afdb。
- 以上提交只修改 CI 配置和项目交接/测试文档，不修改 ATC 产品代码；CircleCI 首次真实运行仍待 GitHub 授权，当前不得声称配置验收通过。


## 2026-12-17 · CircleCI 首次真实构建结果（失败，待日志诊断）

- CircleCI 已成功接通原私有仓库并自动响应 main push。
- 触发提交：323b932566ed842c76d78b4fe51e8bfe9893f386。
- Pipeline：c750ba6d-c8cd-42ab-9ed9-aba4855cf3af。
- linux-dotnet：失败；任务链接：https://app.circleci.com/workflow/c750ba6d-c8cd-42ab-9ed9-aba4855cf3af/job/47dbe7f2-53bf-48c9-8954-b5afbed7a583
- linux-sdk：失败；任务链接：https://app.circleci.com/workflow/c750ba6d-c8cd-42ab-9ed9-aba4855cf3af/job/03573eca-bdef-4cba-bfa5-4a41de413e22
- GitHub commit status 给出的诊断提示为 CircleCI CLI failure report，但 ChatGPT 当前没有 CircleCI 日志/API 凭证，无法读取两个任务的具体失败步骤。
- **验收状态：CircleCI 接通已确认；Linux 构建/测试未通过；Windows 任务尚未执行；不允许将任何产品功能标记为完成。**
- 下一步需获取两个 job 页面中首个红色步骤的错误输出，再修复 config 或代码，并在 main 重新运行。


## 2026-12-17 · Record CircleCI log access limitation

Recorded that CircleCI is connected and both Linux jobs failed, but this ChatGPT session only has GitHub status/repository access, not CircleCI API/CLI/MCP access to private job logs. User explicitly does not want to provide screenshots or copy logs; do not ask them to. Root cause remains unknown until a secure automated diagnostic channel is available. No product code was changed or marked complete.


## 2026-12-17 · CI failure triage (verified evidence)

- The user's CircleCI screen confirms the main pipeline has two failed jobs: `linux-dotnet` and `linux-sdk`. GitHub commit statuses for source commit `323b932566ed842c76d78b4fe51e8bfe9893f386` confirm both contexts failed, but their descriptions contain only the generic message `Job failed`; this connection cannot access the private CircleCI job logs.
- The last green GitHub Actions run for both Linux .NET and SDK portable tests was run `50032280718` / `50032280782` on commit `1fcf4d2e25e4bf2ad4ebd1786486264cfd4522f4`. The .NET build, airport mapping CLI/report checks, route checks, Core tests, portable SDK tests, and Windows scanner/MSVC checks in that run passed.
- Comparing `1fcf4d2` to `835a399` shows the four intervening commits changed only `.circleci/config.yml` and project documentation; no ATC product source or test files changed.
- GitHub Actions runs created by those later CI-only commits failed immediately before any step ran. The job API reports `runner_id: 0`, blank runner name, and an empty steps array. A direct retry (run `50039749186`, attempt 2) did the same. This is a runner-allocation/startup failure, not evidence of a source-code test failure.
- Do not mark CircleCI as passed or infer its root cause from the generic status. Do not change ATC product code blindly. Do not ask the user for screenshots, copied logs, or manual troubleshooting. Continue only when a machine-readable CircleCI failure report or a functioning runner/log channel is available.


## 2026-12-17 · CircleCI executor image correction

The failed jobs were blocked while pulling their Docker executor images, before project tests began. Replaced unavailable/invalid executor image references with Microsoft's .NET 8 SDK image and the official Node 20 Bookworm image. Removed sudo from apt-get commands for root-running containers. No product code changed. Build/test acceptance is pending the next CircleCI run.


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


## 2026-12-17 · Windows CMD loop replaced with PowerShell Visual Studio discovery

The Windows MSVC acceptance step failed at its Visual Studio discovery loop with `%i was unexpected at this time.` Replaced the loop with PowerShell vswhere discovery and a generated CMD script that initializes VsDevCmd and executes the same six MSVC SDK test builds and binaries. No product source or test expectations changed; Windows acceptance remains pending.


## 2026-12-17 · Full CI acceptance passed on main

Verified against GitHub commit status for `ffbad8a103957eb0d0c2d199120795c0473d513e` (current `main` HEAD at verification time):

- `ci/circleci: linux-sdk`: **success**.
- `ci/circleci: linux-dotnet`: **success**.
- `ci/circleci: windows-acceptance`: **success**.
- Combined commit status: **success**.
- CircleCI workflow: https://app.circleci.com/workflow/7bef2bf1-86db-484f-90d1-398268cf18bf
- The Windows MSVC acceptance script correction is therefore verified by a successful Windows job. The Linux Docker executor image corrections are also verified by successful Linux jobs.
- Scope of this result: CI acceptance jobs passed for this commit. This does not mean all ATC product features or all project development phases are complete. Continue with the next item in the approved development checklist; do not skip ahead or mark unrelated features complete.

## 2026-12-17 · Coherent METAR cache lifecycle hardening

The Windows Host now invalidates its cached METAR observation when simulator telemetry becomes stale or the Bridge telemetry generation advances. This prevents a report cached for a previous flight/reposition generation from remaining exposed as the current observation. Added child-process pipe regressions for both transitions. No provider schema, sender-authenticity, weather-minima or live-simulator claim is added.

## 2026-12-17 · Coherent METAR source adapter timeout

Added a bounded, configurable timeout to the injected Coherent METAR provider adapter (10-second default, configurable 1–60 seconds). Timeout and provider failures cannot publish an envelope, and late provider results are discarded. Added Node regression coverage. No WIP SDK call signature or response schema was guessed; live MSFS verification remains outstanding.

## 2026-12-17 · Coherent METAR source timeout CI pass

The source-adapter timeout implementation and its Node regression suite passed the exact-commit CircleCI matrix: Linux SDK, Linux .NET and Windows acceptance all succeeded on `32594e5536f2f0bbc29b4b1987bb124e990941d2`. Live provider and MSFS 2024 native integration remain outstanding.

## 2026-12-17 · Official SDK build preflight hardening

Reordered the SDK build script's x64 architecture check before compiler discovery and expanded PowerShell preflight regressions for missing SDK root/header/library, missing API tokens, wrong target architecture and compiler absence. This tests only the build preflight with synthetic fixtures; native Bridge compilation against the official SDK and live MSFS 2024 validation remain outstanding.

## 2026-12-17 — R01.10 exact-commit CI status
- Diagnostic code commit b1af803158a877d74c6e413d427e59721e9662ad: CircleCI Linux SDK passed; Linux .NET and Windows acceptance were pending at the latest poll. GitHub Actions fallback run 50071302586 exposed no steps/logs and is not a compiler result.


## 2026-12-17 — R01.10 screenshot and artifact upload evidence
- User screenshot confirms CircleCI failed at the named step “Build native Bridge against official MSFS 2024 SDK” after 1m16s. This confirms the job entered the native-build wrapper, but does not prove that SDK installation, MSVC initialization, or C++ compile/link completed.
- User-uploaded CircleCI log excerpt confirms teardown uploaded all six artifacts successfully to destination `msfs2024-official-sdk-native-bridge`: `failure-details.txt` (1.6 KB), `build-report.json` (1.8 KB), `native-build.stdout.log` (3.2 KB), `native-build.stderr.log` (445 B), `native-build.transcript.log` (13 KB), and `sdk-install.log` (6.1 MB).
- The uploaded excerpt contains only artifact upload confirmations, not artifact contents. Root cause remains unknown until `failure-details.txt` and `build-report.json` are inspected.
- No source-code fix or R01.10 acceptance is claimed.

## 2026-12-17 — R01.10 compiler/linker failure stage confirmed
- User supplied the contents of failure-details.txt for CircleCI Windows job 5b0ee8ce-9a23-488c-b6af-60694ceb158f.
- Confirmed: FAILURE_STAGE=sdk_compile_and_link; NATIVE_COMMAND_STAGE=run_sdk_build; MSVC_ENV_EXIT_CODE=0; SDK_BUILD_EXIT_CODE=1; SDK_BUILD_STAGE=compile_and_link.
- The build script reached sdk/build.ps1's compile_and_link stage and invoked cl.exe; the command returned nonzero. The SDK download/install and MSVC environment initialization are not the current failure.
- Exact compiler diagnostic is not included in failure-details.txt. Next inspect native-build.stderr.log (445 B), then native-build.stdout.log (3.2 KB) if needed. No speculative source patch and no R01.10 acceptance yet.

## 2026-12-17 — R01.10 MSVC failure wrapper output received
- User supplied native-build.stderr.log text: "MSVC native bridge compile/link failed: 2", thrown at sdk/build.ps1 line 66 after checking $LASTEXITCODE.
- This confirms the cl.exe invocation returned a nonzero status reported as 2. The supplied stderr excerpt is the PowerShell wrapper exception, not the underlying compiler/linker diagnostic.
- Need native-build.stdout.log to inspect cl.exe's actual C/C++ diagnostics and identify the source-level root cause. No code change or acceptance is claimed.


## 2026-12-18 — R01.10 native Bridge compile error fixed in source
- The official MSFS 2024 SDK compiler output identified exactly two C2039 errors in sdk/bridge.cpp (lines 568 and 863): Batch has no member enumerationComplete.
- sdk/traffic.hpp already defines Batch::enumeration_complete() using the project's snake_case API convention. sdk/bridge.cpp also already used enumeration_complete() at line 819.
- Applied the minimal source fix: changed the two incorrect trafficBatch.enumerationComplete() calls to trafficBatch.enumeration_complete(). No Batch fields, SimConnect API, enumeration logic, timeout, or completeness semantics were changed.
- Existing sdk/traffic_test.cpp already tests enumeration_complete() for complete, partial, duplicate, invalid, overflow, and protocol-error batches. Official Windows SDK build and exact-commit CI must pass before accepting the fix.


## 2026-12-18 — Trigger exact Windows acceptance for the R01.10 method-name fix
- The source correction is in commit 34420b4b1eb6a4162b409b6a63aa1c13e460a150.
- CircleCI workflow configuration gates windows-acceptance on commit subject containing [windows-test] (or an explicit pipeline parameter). The source-fix commit omitted that trigger token, so only linux-dotnet and linux-sdk were started.
- This documentation-only follow-up includes [windows-test] in its commit subject to run the official Windows SDK Bridge compile/link against the corrected main tree. No source code or acceptance result is changed by this trigger commit.


## 2026-12-18 · R01.10 官方 SDK Bridge 原生编译/链接验收通过

- 修复提交 `34420b4b1eb6a4162b409b6a63aa1c13e460a150` 将 `sdk/bridge.cpp` 两处错误的 `Batch::enumerationComplete()` 调用改为 `Batch::enumeration_complete()`。
- 验收提交 `06727c7a8245ce327d49ff181f2e4723ee107086` 的 CircleCI Linux SDK、Linux .NET 和 Windows Acceptance 均为 success。
- Windows job 执行官方 MSFS 2024 SDK 下载/签名验证、MSVC x64 初始化、Bridge 编译/链接，并验证 `YunjiSimConnect.exe` 存在及计算 SHA-256。
- 本次只验收官方 SDK 原生编译/链接子任务；真实 MSFS 2024 SimConnect、CommBus 和 Coherent METAR provider 运行时验证仍待完成。R01.10 与所属产品模块保持 🔄。


## 2026-12-18 · R01.10 Bridge process supervision and stale-session isolation

Added `ILiveAirportBridgeSession` and `LiveAirportBridgeSupervisor`. Unexpected Bridge child exit or startup exception is retried with bounded backoff; each retry creates a fresh process instance, and the previous session is removed before retry so telemetry/weather/traffic/METAR snapshots cannot cross process lifetimes. Cancellation stops retries and disposes only the owned Bridge child. Added offline lifecycle regression tests and Windows CI coverage. This does not claim live MSFS reconnection or Coherent/CommBus runtime acceptance.


## 2026-12-18 · R01.10 Windows Bridge diagnostic package acceptance

The exact main commit `e2819b916f8a51f10d4d7ad193d338205ffceca0` passed all three configured CircleCI checks: Linux SDK, Linux .NET and Windows Acceptance. The Windows job executed the official SDK Bridge build and the hardened self-contained .NET 8 multi-file packaging script. The script validates the Bridge hash against the official SDK build report, required runtime/data files, packaged `bridge-monitor --help`, and required ZIP entries. The ZIP is stored as the `bridge-monitor-win-x64` CircleCI artifact; package diagnostics are retained separately.

This is build/package acceptance only. The artifact manifest/hash values have not been independently downloaded and inspected in this review, and no live MSFS 2024 session has been run. SimConnect OPEN/telemetry, process recovery against the simulator, CommBus delivery and the Coherent `GET_METAR_BY_IDENT` provider remain unverified. MOD-01 / R01.10 stays in progress; formal module/task counts and completion checkboxes are unchanged.


## 2026-12-18 · MOD-01 / R01.10 · Bridge 运行报告离线核对
新增只读工具 `python3 tools/review_bridge_report.py <报告路径>`。按 BridgeMonitorCli 的 JSONL 核对连接状态、进程归属、遥测来源、代次与序号、经纬度范围和结束摘要。读取报告无需联网，无需上传到 GitHub。工具仅用于开发核验，不随用户安装程序交付。
新增 tests/test_review_bridge_report.py 和 CircleCI 检查，同步测试说明、状态与交接。产品勾选不变。


## 2026-12-18 · MOD-01 / R01.10 · 许可审核异步等待与取消
OperationalClearanceGate 增加独立的 evidenceLookupTimeout，默认 5 秒，可配置 1 毫秒至 1 分钟。超时拒绝本次审核，沿用 EvidenceProviderFailure，不发许可、不复用迟到快照。调用方取消优先，AtcSession 记录取消事件。后续申请重新取证。证据新鲜度仍单独核对。
新增三项会话回归测试，保留原验收状态。

## 2026-12-18 · MOD-01 / R01.10 · 遥测中断后的旧观测隔离

修正 Host 在遥测失效而连接仍打开时接受迟到交通和 METAR 的问题。即使未收到 Bridge 失效通知，也会在读写时核对 6 秒期限。恢复后拒绝引用中断前遥测的交通批次。保留现有接口及放行限制。

R01.10 的工程诊断包恢复多文件发布、归档路径分隔符统一、打包报告及失败诊断。保留 Linux 离线报告测试。b8fec97 的 CircleCI 三项均通过，[复验范围与限制](TESTING.md#r0110-gap-tests)见测试说明。用户发行方式不变。

## 2026-12-18 · MOD-01 / R01.10 · 诊断观测同次读取

Bridge 诊断命令每轮在 Host 的同一把锁下读取连接、自机遥测、环境天气、交通和 METAR，按同一时刻检查各自有效期。不再因采集线程碰上暂停、恢复或重载，把不同读取轮次的数据写成一组。观测本身可以有不同采样时间，不证明来源真实性或运行适用性，不进入生产放行。


## 2026-12-22 · MOD-01 / R01.10 · Bridge 运行报告暂停、恢复与代次证据复核

- `tools/review_bridge_report.py` 要求遥测包含 `paused` 与 `simRate`，校验其类型和取值范围，并按进程统计暂停、运行、暂停切换、先暂停后恢复和代次递增观察。
- 保持 `liveAcceptance=not_assessed`；报告统计不证明暂停/加载语义、旧观测失效或实机放行条件。
- 新增回归覆盖暂停恢复、进程隔离、代次递增及缺失/非法字段；本地 Python 11/11 通过。代码提交 [8ec2df7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/8ec2df7e790d7e262e2228ee031cb3aaa1f397e3) 的 [CircleCI](https://app.circleci.com/workflow/6a6898f6-a579-410e-b81e-ed93f8672043) `linux-dotnet` 与 `linux-sdk` 均为 success；未触发 Windows 验收。R01.10 仍为 🔄，产品清单勾选不变。


## 2026-12-22 · MOD-01 / R01.04 · 多航空器会话管理离线 Core

- 新增 `AtcSessionManager`，以稳定飞行/航空器键隔离会话，支持显式键路由与唯一呼号路由；同呼号多机、呼号冲突、缺失呼号和不匹配呼号均拒绝处理并返回明确状态，不修改无关会话。
- 可选事件 ID 在管理器内有界去重，重复事件不重复处理，冲突事件 ID 拒绝；缓存不持久化。
- 新增 9 项多机会话测试；本地 Release Core 733/733、Python 报告核对 11/11 通过。代码提交 [0b91de5](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/0b91de58dda9ec775e4296c4f2f963afbc215c4b) 的 [CircleCI](https://app.circleci.com/workflow/6f298bfd-def3-4d22-9ae0-8d7350b92fa5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success。R01.04 仍为 🔄，产品清单勾选不变。


## 2026-12-22 · MOD-01 / R01.04 · Windows Host 会话工作区与 WPF 离线预览

- 为多机会话管理器增加 `AtcSessionSummary` 与 `GetSessionSummaries()`，以稳定键排序返回不可变 UI 摘要。
- 新增 `ChineseAiAtc.Host.Core` 的 `HostSessionWorkspace` 和 WPF `ChineseAiAtc.Host` 离线开发预览，支持手动添加航空器会话、按稳定键/呼号发送和显示歧义或最近回复。
- Host 明确标注未连接 MSFS 2024，不包含模拟器数据源或最终 UI。本地 Core 734/734、Host 工作区 6/6、WPF 构建 0 警告通过；代码提交 [9a196b5](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9a196b56ae194e8f154220e099025bd04214c0fa) 的 [CircleCI](https://app.circleci.com/workflow/b769bc69-3b78-4b52-bbe8-c0fab972aae7) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 工作区测试。R01.04、MOD-41 和所有产品勾选不变。


## 2026-12-22 · MOD-01 / R01.04 · Bridge 本机呼号与 Host 自动会话

- Bridge 增加独立可选的用户 `ATC ID` 周期读取，并以 `telemetry.callsign` 输出；读取不可用不影响必要遥测。
- Host 增加有界呼号解析与 `sim:user` 自动会话跟踪器，并在 WPF 开发预览中增加实验性 Bridge 连接、本机席位选择、状态显示和断开清理。
- 不自动导入模拟器交通目标；尚无独立飞行身份、席位推断或遥测会话状态更新。本地 Core 734/734、Host 14/14、Python 11/11，WPF 构建 0 警告。代码提交 [75746c0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/75746c089599f0a498331c37385ac15268a6bb2b) 的 [CircleCI](https://app.circleci.com/workflow/8006f7d0-b68e-40e1-b3e9-d10bfb9929f3) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success。R01.04 / MOD-41 与产品勾选不变。


## 2026-12-22 · MOD-01 / R01.04 · 本机飞行序列与同呼号重载隔离

- Bridge 遥测增加进程内 `flightSequence`，在 `FlightLoaded` 或机型标题变化时递增；Host 要求有效序列，并在序列变化时清理/重建 `sim:user` 会话，即使呼号相同也不沿用旧历史。
- 新增 Host 测试覆盖序列解析、同呼号重载替换、缺少呼号时的清理与恢复、缺少序列的拒绝。本地 Core 734/734、Host 18/18、Python 11/11 通过。代码提交 [7f88329](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7f88329f70535de8e0ce75101a5ddda7783cfb30) 的 [CircleCI](https://app.circleci.com/workflow/4060cc49-723b-4c87-bc6d-025bb253cc90) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success。R01.04 / MOD-41 与产品勾选不变。


## 2026-12-22 · MOD-01 / R01.04 · 交通目标稳定 Token 与缺席清理

- 新增 `traffic::IdentityRegistry`：为交通目标分配进程内稳定 `trafficToken`，按对象身份连续性复用，身份变化重新分配，完整枚举退休缺席目标，不完整枚举不推断缺席，飞行/机型变化重置且 token 不复用。
- `trafficTarget` 输出 `trafficToken`；Host 校验正整数及批内唯一性，并保存到 `BridgeTrafficTarget`。尚未建立交通会话映射。
- 新增 portable 交通身份测试及 Host 重复 token 测试。本地 Core 735/735、Host 18/18、Python 11/11 通过，WPF 构建 0 警告。代码提交 [96581d4](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/96581d40239e29fcec75141d9090621c39ff978e) 的 [CircleCI](https://app.circleci.com/workflow/7c1d1771-04ac-4013-80b0-a134dba3bfef) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success。R01.04 / MOD-41 与产品勾选不变。


## 2026-12-22 · MOD-01 / R01.04 · 交通目标会话准入与缺席清理

- 新增 `BridgeTrafficSessionTracker`，以 `processInstance + trafficToken` 建立操作员确认的交通会话；完整快照缺席清理、不完整快照不清除、不重建手动移除会话、不触碰同名外部会话。
- WPF Host 增加交通目标列表与建立会话操作；同呼号目标可独立存在，按呼号路由返回歧义。
- 新增 7 项 Host 测试。本地 Core 735/735、Host 25/25、Python 11/11 通过，WPF 构建 0 警告。代码提交 [5131de4](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5131de4a05138604ac78ecbedb8581a796b54a38) 的 [CircleCI](https://app.circleci.com/workflow/d4d96ad1-f96b-4fba-9bc5-3d8e8e9a4a2a) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success。R01.04 / MOD-41 与产品勾选不变。


## 2026-12-22 · MOD-01 / R01.09 · Host 本地历史接入与查询窗口

- Host 新会话可注入本地 JSONL 事件日志 sink；会话摘要新增持久化状态和错误码。
- 新增 `HostHistoryWorkspace` 与 WPF“通话与复诵历史”窗口，支持通话查询、复诵历史读取和整会话 JSONL 导出；文件导出目标不能位于历史目录内，并采用临时文件完成后替换；历史目录不可用时以内存模式运行。
- 新增 4 项 Host 测试。本地 Core 735/735、Host 29/29、Python 11/11 通过，WPF 构建 0 警告。代码提交 [cd8c859](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cd8c859688b5d41a74999cd4045bdfd9f8e6be7d) 的 [CircleCI](https://app.circleci.com/workflow/b604d06f-71d0-40f4-af8b-c5c1e8865c5f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success。R01.09 / MOD-41 与产品勾选不变。


## 2026-12-22 · MOD-01 / R01.01 · 可配置英文确定性通话模式（离线）

- 新增 AtcPhraseologyLanguage，中文/English 可配置；AtcResponseEngine 支持九个意图的英文管制回复，ReadbackDispatch/Correction 支持英文文本并携带语言。AtcSessionManager、HostSessionWorkspace 和 WPF Host 可切换；解析器补充英文复诵字段。
- 默认中文行为与安全语义不变；新增 23 项 Core 测试和 1 项 Host 测试。本地 Core 758/758、Host 30/30、Python 11/11 通过，WPF 构建 0 警告。代码提交 [349c03a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/349c03ace571dd6ba03c1ce7978ca3253a724d49) 的 [CircleCI](https://app.circleci.com/workflow/9c3d93a8-5a78-446b-98ce-b7356bcdfd4c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。R01.01 / MOD-01 与产品勾选不变。


## 2026-12-22 · MOD-18 / V18 · 复诵播报生命周期（离线 Core）

- 新增播报开始/完成/失败/取消状态机与独立 playbackId；完成不触发复诵通过，失败/取消保持待复诵和交接阻断；新指令替换自动取消旧播报。事件日志加入四个播报事件，schemaVersion 升为 3 并兼容 1/2。
- 新增 8 项播报生命周期测试与 schema v2 兼容测试；Core 767/767、Host 30/30、Python 11/11 通过，WPF 构建 0 警告。代码提交 [f743e1d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f743e1d91af4cbcba5b6c2f0e06bb5e4e24595c3) 的 [CircleCI](https://app.circleci.com/workflow/b6f61e91-add4-4138-b2a0-97cb45f961c0) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。V18 从 ☐ 进入 🔄，140 项统计改为 0/31/1/108，产品完成仍为 0。


## 2026-12-22 · MOD-01 / R01.03 · 航司与英文航路识别（离线）

- AtcRequest 增加 ReportedAirline，识别 10 家中文航司别名并规范化为中文航司名；冲突呼号和实体快照回退不猜测航司。英文航线提取增加后续字段/请求停止边界。
- 新增 26 项 Core 测试；Core 793/793 通过。代码提交 [58cb330](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/58cb330cebf45a5990e15bb18738395db54d997a) 的 [CircleCI](https://app.circleci.com/workflow/757c1e6b-484b-408e-8ac8-1bcfacf65be7) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host 并运行 Host 测试。R01.03 / MOD-01 与产品勾选不变；拉丁航司代码、英文名称、读音和完整航司库仍归 R10。


## 2026-12-22 · MOD-27 / R13.01 · 全角色共享音频队列（离线 Core）

- 新增全角色共享的线程安全 FIFO GlobalAudioQueue、AudioRequest/AudioRole 和入队结果；校验编号、文本、角色、语言及长度，拒绝待播报重复编号。
- 新增 4 项 Core 测试；Windows 核心回归过滤器加入最近语言/航司/播报/队列测试类。代码提交 [58c31de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/58c31de9ad9f5e4d278471febab4b262e6c5fed9) 的 [CircleCI](https://app.circleci.com/workflow/6acee239-66df-4a7c-9662-70fa6fbc64c2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已运行扩展后的 Core 回归（含最近语言、航司、播报和队列测试类）并构建 Host。MOD-27 / R13.01 进入 🔄，产品完成仍为 0；统计更新为模块 0/10/1/33、追踪项 0/32/1/107。


## 2026-12-22 · MOD-28 / R13.02、R13.05、R13.08 · 音频优先级与过期（离线 Core）

- AudioRequest 增加优先级和 UTC 过期时间；GlobalAudioQueue 按优先级降序、同级 FIFO 排序，TryDequeue/PruneExpired 丢弃过期请求，非法优先级/过期时间拒绝。
- 新增 3 项队列测试；Core 800/800。代码提交 [d3dc998](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d3dc99801e1cec3cba43e5a66038a42fe31fd06a) 的 [CircleCI](https://app.circleci.com/workflow/87814b4d-fbf1-461e-8570-70d18a025163) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioQueueTests 并构建 Host。MOD-28、R13.02/R13.05/R13.08 进入 🔄；产品完成仍为 0。统计变为模块 0/11/1/32、追踪项 0/35/1/104。


## 2026-12-22 · MOD-28 / R13.03、R13.04 · 活动播报与单输出防重叠（离线 Core）

- 新增 GlobalAudioManager/AudioPlayback/AudioPlaybackResult，基于共享队列实现单活动播报、准确 playbackId 完成/失败/取消和全局不重叠；无抢占、暂停/恢复、历史或实际音频。
- 新增 4 项管理测试和 Windows 回归过滤器。Core 804/804。代码提交 [fd06a8c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/fd06a8c68463f0405b8dfe1168c87c582820633e) 的 [CircleCI](https://app.circleci.com/workflow/00a6ff83-b922-4e2b-b8c4-f99b77ed90be) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests 并构建 Host。R13.03/R13.04 进入 🔄，产品完成仍为 0；统计更新为模块 0/11/1/32、追踪项 0/37/1/102。


## 2026-12-22 · MOD-28 / R13.02、R13.04、R13.08 · 音频抢占与停止确认（离线 Core）

- 新增中断策略、队列 TryPeek、严格更高优先级抢占请求和停止确认；Cancel 丢弃、Restart 整段重排队，确认前不允许下一条；无真实音频/通道/片段恢复。
- 新增 5 项测试；Core 809/809。代码提交 [3dd505c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3dd505cc7105a10616ccc384b0a40730f0d41272) 的 [CircleCI](https://app.circleci.com/workflow/28cf3738-6019-4087-9105-8dc4e1696ad9) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests/GlobalAudioQueueTests 并构建 Host。R13.02/R13.04/R13.08 继续 🔄，产品完成仍为 0；统计不变。


## 2026-12-22 · MOD-27 / R13.07 · 手动暂停/恢复与播放历史（离线 Core）

- GlobalAudioManager 增加 PausePlayback/ResumePlayback、终态内存 PlaybackHistory（1024 条）与 ClearPlaybackHistory；暂停保留活动槽，抢占停止待确认时拒绝暂停/恢复。
- 新增 4 项测试；Core 813/813。代码提交 [f511e82](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f511e8207d0e105bf281e2b84fd21a14798d649f) 的 [CircleCI](https://app.circleci.com/workflow/f052e67f-effa-4d22-9a40-5f7d618ceeb5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests 并构建 Host。R13.07 进入 🔄，产品完成仍为 0；统计更新为模块 0/11/1/32、追踪项 0/38/1/101。


## 2026-12-22 · MOD-27 / R13.06 · 分角色音频设置（离线 Core）

- 新增 GlobalAudioSettings/AudioRoleProfile 与校验结果：八角色可配置可选 VoiceId、音量、语速、Style，非法值不修改、可 Reset；未实现授权/通道/TTS/持久化。
- 新增 5 项测试；Core 818/818。代码提交 [f974596](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f974596fc09e47d251183d97e2e1e648289c24ea) 的 [CircleCI](https://app.circleci.com/workflow/a40b602d-8b2c-448a-8190-aa171914899f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioSettingsTests 并构建 Host。R13.06 进入 🔄，产品完成仍为 0；统计更新为模块 0/11/1/32、追踪项 0/39/1/100。


## 2026-12-22 · MOD-27 / R13.06 · 分角色音频设置的 Host 界面与本地保存（离线 Host）

- 新增 HostAudioSettingsWorkspace 版本化本地 JSON 持久化、原子保存、损坏/无效项回退；WPF Host 新增音频设置窗口与入口，支持配置八角色 VoiceId/音量/语速/风格及恢复默认；仍无实际 TTS、通道或 Provider 验证。
- 新增 4 项 Host.Core 测试。代码提交 [284ed3b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/284ed3b62208e0fd1a8b03bfd53c43ddc1dfce75) 的 [CircleCI](https://app.circleci.com/workflow/373a7ac4-df6d-4459-87a8-d7d4b93bd444) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。R13.06 保持 🔄，产品完成仍为 0；统计不变。


## 2026-12-22 · MOD-27 / R13.06 · 中英文分支音色配置（离线 Host/Core）

- 角色配置增加 ChineseVoiceId/EnglishVoiceId 与 GetEffectiveVoiceId 回退规则；Host 窗口和本地 JSON 支持三个 Voice ID，旧文件兼容；仍未接入授权音色或真实 TTS。
- 新增 1 项 Core 测试；Core 819/819。代码提交 [022d3bd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/022d3bd52d98a47466f8ddffa7eaf6b533eeff0c) 的 [CircleCI](https://app.circleci.com/workflow/38fc0ccc-b341-43be-8768-2563a5acedd5) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。R13.06 保持 🔄，产品完成仍为 0；统计不变。


## 2026-12-22 · MOD-28 / R13.03 · 逻辑输出通道（离线 Core）

- 增加 OutputChannel、按通道队列选择和管理器每通道活动状态；默认通道兼容旧 API，支持跨通道并行且同通道不重叠；抢占限于同通道。
- 新增 4 项测试；Core 823/823。代码提交 [44237b0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/44237b05174352e62abcdbcbaf592879af883919) 的 [CircleCI](https://app.circleci.com/workflow/cc3ac58e-9f18-4c17-93e6-f979e13719af) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 GlobalAudioManagerTests/GlobalAudioQueueTests，Host 构建与 Host.Core 回归通过。R13.03 继续 🔄，产品完成仍为 0；统计不变。


## 2026-12-22 · MOD-27 / R13.06 · 分角色输出通道配置（离线 Host/Core）

- AudioRoleProfile 增加 OutputChannel 与 InvalidOutputChannel 校验；Host 设置窗口和本地 JSON 支持角色输出通道；管理器仍未消费设置或绑定物理输出。
- 扩展设置/持久化测试；Core 823/823。代码提交 [7955286](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/795528641a68134e75082462faab1fcce37b7eee) 的 [CircleCI](https://app.circleci.com/workflow/e70d41d5-fe2e-4282-bbf4-c15e7e07bd8c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 Host 并运行 Host.Core 回归。R13.06 保持 🔄，产品完成仍为 0；统计不变。


## 2026-12-22 · MOD-20 / R10.01、R10.02、R10.05 · 初始航司呼号目录（离线 Core）

- 新增十家国内航司的 AirlineCallsignCatalog 和 AirlineCallsign；已知 ICAO 前缀拉丁呼号回填规范中文航司名，IATA 二字码不冒充语音呼号，未知三字码不猜测。
- 新增 11 个测试用例；Core 834/834。代码提交 [00a233d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/00a233dbbaf02b38dc471d5d4b4d19e3a200da0b) 的 [CircleCI](https://app.circleci.com/workflow/624725f5-11fd-43a5-8c01-7c55bde44825) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。MOD-20 与 R10.01/R10.02/R10.05 进入 🔄，产品完成仍为 0；统计更新为模块 0/12/1/31、追踪项 0/42/1/97。


## 2026-12-22 · MOD-20 / R10.05 · 英文无线电呼号识别（离线 Core）

- 解析器支持十家航司的英文无线电呼号前缀并映射规范中文名；避免 Xiamen/Shenzhen Air 的 AIR 子串冲突；仍未实现读法、航班号匹配与完整官方核实。
- 新增 10 个测试用例；Core 844/844。代码提交 [1be4a85](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/1be4a85ae5e2f2c99fb5a11a7c9538a422be1581) 的 [CircleCI](https://app.circleci.com/workflow/835676d4-8211-4a22-ad97-1f4ea5d86fc2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。R10.05 继续 🔄，产品完成仍为 0；统计不变。


## 2026-12-22 · MOD-20 / R10.03、R10.04 · 呼号称读与规范化（离线 Core）

- 增加中文简称、TryResolveCallsign/TryNormalizeCallsign 和中英文数字读法文本；不接入 TTS 或会话路由，尾字母读法未实现。
- 新增 22 个测试用例；Core 866/866。代码提交 [6545427](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/654542788f31ec5cbc8e6ebc688e990d2e080595) 的 [CircleCI](https://app.circleci.com/workflow/e24963a9-6a4e-4c1d-b088-01973d4f2d59) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。R10.03/R10.04 进入 🔄，产品完成仍为 0；统计变为模块 0/12/1/31、追踪项 0/44/1/95。


## 2026-12-22 · MOD-20 / R10.04 · 会话与复诵的航司别名匹配（离线 Core）

- AtcSessionManager/ReadbackVerifier 使用规范化呼号键；AtcSession 将别名规范为会话航空器呼号以保持响应/复诵/许可上下文一致；IATA 不匹配 ICAO；许可门保持精确匹配。
- 新增 4 个测试并更新复诵错误预期；Windows 过滤器覆盖 ReadbackVerifierTests/ReadbackCorrectionTests。Core 870/870。代码提交 [06fc93f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/06fc93f9283fd3d9ebbe9f8c591b419a6769c7bd) 的 [CircleCI](https://app.circleci.com/workflow/39f5a306-bd72-40fa-b1f6-68c7560a94fc) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 AtcSessionManagerTests、ReadbackVerifierTests、ReadbackCorrectionTests，Host 构建与 Host.Core 回归通过。R10.04 继续 🔄，产品完成仍为 0；统计不变。


## 2026-12-22 · MOD-20 / R10.03、R10.04 · 尾字母读法（离线 Core）

- AirlineCallsignReadout 增加 ICAO 英语字母表尾字母读法，保留前导零；新增 4 个读法测试。代码提交 [41592a1](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/41592a1e7e0081a34141b062f0261e68d00e5640) 的 [CircleCI](https://app.circleci.com/workflow/baf65b0b-6f69-40df-ab39-3d328957818c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。R10.03/R10.04 保持 🔄，产品完成仍为 0；统计不变。


## 2026-12-22 · MOD-20 / R10.02、R10.03 · 中文无线电台呼号（离线 Core）

- 增加 ChineseRadioCallsign 与中文别名查询；解析器接受全称/常用简称/电台呼号；中文读法使用电台呼号（东方/南方/白鹭/吉航等）；英文及匹配规则保持。公开资料存在差异，最终官方核实未完成。
- 新增 20 个测试用例；Core 894/894。代码提交 [9d21674](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9d21674e3c9d8066b530b99400e93a0a487f2d55) 的 [CircleCI](https://app.circleci.com/workflow/f0b11504-2f41-4098-bd19-0214214f5713) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 AtcAirlineAndRouteRecognitionTests，Host 构建与 Host.Core 回归通过。R10.02/R10.03 保持 🔄，产品完成仍为 0；统计不变。


## 2026-12-22 · MOD-04 / R02.04、R17.04 · 全国原创区调骨干第一批（离线数据）

- 正式 frequency-plan 0.2.0 新增 7 个模拟大区、267 个城市/服务区节点、267 个 ACC 扇区与原创频率、534 条 ACC 交接边；机场与终端仍为空。新增生成器和 4 项数据测试；代码提交 [02f561b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/02f561ba4a250f164c617911a9cbfb3d23f027b9) 的 [CircleCI](https://app.circleci.com/workflow/2a16fc47-b400-45ac-bdb5-37c08fbc76be) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器实际运行 NationalAccBackboneTests，Host 构建与 Host.Core 回归通过。MOD-04、R02.04/R17.04 进入 🔄，产品完成仍为 0；统计更新为模块 0/13/1/30、追踪项 0/46/1/93。


## 2026-12-22 · MOD-04 / R02.08 · 频率计划覆盖报告（离线 Core/CLI）

- 新增 FrequencyPlanCoverageReportBuilder 与 Demo frequency-coverage 命令；当前报告为仅区调骨干 0/270 机场、0/1350 席位；新增 4 项测试。Core 902/902。代码提交 [ad8afbb](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ad8afbb72b8665ccc58a14c92f9e66fb26ffa20a) 的 [CircleCI](https://app.circleci.com/workflow/337e7b52-3a40-4cfc-aea5-1ecca772d5da) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 NationalAccBackboneTests 与 FrequencyPlanCoverageReportTests，Host 构建与 Host.Core 回归通过。R02.08 继续 🔄，统计不变。


## 2026-12-23 · R02.05、R02.07 · 机场频率与全国频率网络（schema v2）

- 用户要求机场频率不等待 MSFS 设施证据；频率计划升级为 schema v2，机场行使用 `airportRecordId`，`simAirportIdent` 可选，模拟器绑定保持独立。旧 v1 schema 兼容保留。
- 正式计划 0.3.0 新增 270 机场、1350 个 DEL/GND/TWR/DEP/APP 标准席位、1350 个机场原创频率和 1890 条机场/终端交接路线；连同 267 个 ACC，共 1617 个启用频率和 2424 条路线；城市终端引用全部绑定。
- 生成器更名为 `generate_national_frequency_plan.py`，频率网络设计文档更新。新增 6 项测试；Core 908/908、Host 34/34、Python 11/11；WPF/Demo 0 警告/0 错误。代码提交 [9bd1167](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9bd1167934838e40b9713c27611aec188acceaf8) 的 [CircleCI](https://app.circleci.com/workflow/c688bff2-b1c0-4ef7-8403-7555a01cb931) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已包含 NationalAirportFrequencyPlanTests，Host 构建与 Host.Core 回归通过。R02.05/R02.07 进入 🔄；统计变为模块 0/13/1/30、追踪项 0/48/1/91；MSFS 绑定仍为 0/270。


## 2026-12-23 · 开发/电脑验证双轨与首批开发验收

- 用户确认补充清单口径：☑️ 只表示开发完成，实机/外部任务单列。新增 docs/PC_VERIFICATION.md，共 18 项电脑验证任务；当前 0 已验证，PC-01 至 PC-04 可开始。
- 首批开发完成 R02.01、R02.04、R02.05、R02.06、R02.07；MOD-03 开发完成。开发统计：模块 1/12/1/30、追踪项 5/43/1/91；完整产品验收仍 0/44。依据 main 9bd1167 / CI c688bff2。


## 2026-12-23 · MOD-02 / R02.08 · Host 缺项与覆盖面板

- Host 新增 HostCoverageWorkspace 与 CoverageWindow，主窗口增加“覆盖面板...”，展示频率计划覆盖（270/270 机场、1350/1350 席位、1617 频率、校验问题）和机场设施映射覆盖（0/270 已核验、270 待处理、未解决机场与几何计数）。
- 覆盖报告增加 AssignedFrequencyCount；新增 3 项 Host.Core 测试，Host.Core 现 37/37；Core 908/908。代码提交 [40562d1](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/40562d11ed37bd32395d314c5c6123f63592e4a9) 的 [CircleCI](https://app.circleci.com/workflow/849a0525-34c8-4c59-8124-29d6009ff42a) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。R02.08 进入 ☑️（开发口径），MOD-02 仍 🔄；开发统计 6/42/1/91；电脑验证新增 PC-19，当前 0/19（5 项可开始）；完整产品验收仍 0/44。


## 2026-12-23 · MOD-05 / R02.03 · APRON/GND 机坪合并席位

- 270 机场新增 APRON 逻辑席位并与 GND 合并为同一通信组；每场 6 个逻辑席位、5 个通信组、9 条交接路线；计划升至 0.4.0，总路线 2964，有效频率仍 1617。
- 校验器增加合并组同机场、启用、双向互认和同频/同间隔/同 COM 校验；新增 3 项测试。Core 911/911、Host.Core 37/37。代码提交 [23627c6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/23627c621eb412ee8fe488eebaa46551a99506ef) 的 [CircleCI](https://app.circleci.com/workflow/afd8069c-705a-444d-a66c-6609a1de01ec) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。R02.03 进入 ☑️（开发口径），MOD-05 仍 🔄；开发统计 7/42/1/90，电脑验证 0/19（5 项可开始）；完整产品验收 0/44。


## 2026-12-23 · MOD-05 / R01.02 · 七类席位中文专业用语库

- 新增 SeatPhraseologyLibrary：DEL/APRON/GND/TWR/DEP/APP/ACC 七席，每席首次联系提示及至少两条中文飞行员/管制员用语示例；安全门控标记保留。
- AtcResponseEngine CheckIn 按席位追加对应提示，英文模式与现有九类意图安全短语保持兼容。新增 8 项测试；Core 919/919、Host.Core 37/37。代码提交 [67f107d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/67f107d83826db335d61f86ce5bb9900261c206e) 的 [CircleCI](https://app.circleci.com/workflow/035e677d-7dc6-45fd-a57b-06258bcde37c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归（37/37）并执行 Core 定向回归。
- R01.02 进入 ☑️（开发口径），MOD-05 达成 ☑️（开发口径）；开发统计 8/41/1/90（模块 2/11/1/30），电脑验证 0/19，完整产品验收 0/44。


## 2026-12-23 · MOD-02 / R02.02 · 机场身份、省区与状态审计

- 审计确认 AirportCatalogRecord/Validator 已覆盖身份、省区、民航地区、机场状态、定期航班状态、模拟器标识和匹配状态；真实 MSFS 绑定仍属于 PC-01。
- 新增 4 项边界测试，Core 923/923、Host.Core 37/37。代码提交 [40531a0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/40531a072aad4053ec7a2a6e41219fc1f4087aac) 的 [CircleCI](https://app.circleci.com/workflow/56ee7fff-1149-4a8d-854a-e1038fdd547c) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 核心回归过滤器已加入 AirportCatalogTests，Host 构建与 Host.Core 回归通过。R02.02 进入 ☑️（开发口径），MOD-02 仍 🔄；开发统计 9/40/1/90（模块 2/11/1/30），电脑验证 0/19，完整产品验收 0/44。


## 2026-12-23 · MOD-04 / R17.04 · 正式频率计划逐段路线解析子范围

- AI-A 通过 bundle 交付 commit 51f4bc7；主控审查后合入。新增 FormalFrequencyRouteResolver，使用正式计划 0.4.0 的机场链、ACC 责任席、APRON/GND 并席、频率与交接边进行逐段解析。
- 调用方必须为每个航段声明 ACC 责任席；缺段、未知/错误席位、缺/歧义交接边、频点/并席冲突、计划版本/结构异常均阻止发布部分结果。新增 9 项测试；Core 932/932。
- 仅合入离线子范围；R17.04 继续 🔄，开发统计不变，电脑验证仍 0/19。


## 2026-12-23 · MOD-31 / R16.11 · 一键系统诊断与导出（离线子范围）

- AI-B 通过 bundle 交付后合入；新增 `SystemDiagnosticsService`、`SystemDiagnosticsReportExporter`、`HostDiagnosticsWorkspace` 和 Demo `diagnostics` 入口，WPF Host 增加“一键诊断...”按钮。报告包含环境/版本、数据文件校验与 SHA-256、检查状态、能力/限制和处置建议，导出脱敏 JSON/Markdown。
- 诊断只读离线：不连接 MSFS、不读取遥测、不访问/调谐真实 COM、不播放音频、不调用 STT/TTS；连接、遥测、机模、COM、音频输出和语音/账号服务均保持未测，不改变电脑验证状态。
- 新增 4 项 `SystemDiagnosticsServiceTests` 和 2 项 `HostDiagnosticsWorkspaceTests`；合并后 Core 936/936、Host.Core 39/39、Python 11/11，WPF/Demo 0 警告 0 错误。代码提交 [b82f8d7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b82f8d74dd2aed445ffe30d27154efde5a843aee) 的 [CircleCI](https://app.circleci.com/workflow/7badd74f-7b74-4b8c-b45c-4304f9a18ac5) 三项均 success。
- R16.11/MOD-31 进入 ☑️（仅开发口径）；开发统计为模块 3/11/1/29、追踪项 10/40/1/89；PC-15 仍待 Windows 人工操作。


## 2026-12-23 · MOD-04 / R17.04 · Host 航线区调预览接入（离线子范围）

- Host.Core 新增 `HostRoutePreviewWorkspace`，读取正式 `frequency-plan.json`，严格解析路线 JSON 与逐段 ACC 责任席声明后调用 `FormalFrequencyRouteResolver`；输入错误使用稳定问题码，失败时不发布部分结果。
- WPF Host 新增“航线区调预览（离线模拟）”窗口，入口位于主窗口和覆盖面板；显示航段、频率、交接边和问题，不连接 MSFS、不读取遥测、不调谐 COM、不签发许可。责任席由操作员逐段提供，未恢复 B01 固定路线，不自动导入飞行计划或推断责任席。
- 新增 8 项 `HostRoutePreviewWorkspaceTests`；本地 Core 936/936、Host.Core 47/47、Python 11/11；WPF Host Release 与 Demo 0 警告 0 错误。代码提交 [7a26d4b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7a26d4b44f40379a1ae880037949eecfa62fcbc3) 的 [CircleCI](https://app.circleci.com/workflow/e9ea4325-5b1a-4b15-bd70-5d35be488729) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收运行 Host 构建、Host.Core 回归和 Core 定向回归。
- R17.04 继续 🔄；开发统计不变（模块 3/11/1/29、追踪项 10/40/1/89）；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-01 / R01.03 · 报告航向与复合飞行参数识别（AI-A）

- AI-A 通过 bundle 交付 commit `42ca08c`，主控 cherry-pick 为 `1b9d7ad`。新增 `AtcIntent.ReportHeading`，支持中英文报告航向、0–359 边界、洞/幺逐位读法，以及高度/速度/航向复合字段保真；冲突/越界航向标记为不可信，不静默选值。中文/English 确定性回复增加保守报告确认，报告不替代许可。
- 净增 27 个测试；合并后本地 Core 972/972、Host.Core 47/47、Python 11/11；WPF Host Release 与 Demo 0 警告 0 错误。R01.03 继续 🔄；电脑验证 0/19，完整产品验收 0/44。
- 代码合并提交 [ffa86de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ffa86debb7d69a94cbc1e20a6e7845a8d97db705) 的 [CircleCI](https://app.circleci.com/workflow/feeee869-0c61-45fe-b676-2dc2fb2367f1) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。


## 2026-12-23 · MOD-32 / R15.01 · 离线航班自动记录基础（AI-B）

- AI-B 通过 bundle 交付 commit `afc607b`，主控 cherry-pick 为 `20e5299`。新增 `FlightRecorder`、`JsonlFlightRecordStore`、严格事件校验、按飞行序号隔离、JSONL 恢复/去重/缺口报告；缺失观测不推断，写入失败不发布事件、不消耗序号。
- 新增 9 项 FlightRecorderTests；合并后本地 Core 972/972、Host.Core 47/47、Python 11/11；WPF/Demo 0 警告 0 错误。仅离线 Core 基础，不接入 MSFS/Bridge/Host/云端，不含自动采集、回放、着陆分析或云备份。R15.01/MOD-32 调整为 🔄；开发统计变为模块 3/12/1/28、追踪项 10/41/1/88；电脑验证 0/19，完整产品验收 0/44。
- 代码合并提交 [ffa86de](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ffa86debb7d69a94cbc1e20a6e7845a8d97db705) 的 [CircleCI](https://app.circleci.com/workflow/feeee869-0c61-45fe-b676-2dc2fb2367f1) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-23 · MOD-01 / V01 · AI 候选意图 Core 安全边界

- 新增 `IAiIntentCandidateProvider`、候选模型、`AiIntentCandidateGate` 和 `AtcSession.ProcessPilotMessageWithAiCandidateAsync`；供应商只提交候选，安全门只允许补全未识别意图，候选飞行参数不写回，置信度/呼号/冲突/报告值均经受控检查，失败/超时回退确定性路径。
- 新增 AI 审核事件与事件文件存储校验，保持 schema v3 兼容；默认供应商超时 3 秒、最大 30 秒，调用方取消继续传播。未接入真实 AI、语音、Host 界面、MSFS 或 COM。
- 新增 17 项 `AtcAiIntentCandidateTests`；本地 Core 989/989、Host.Core 47/47、Python 11/11；WPF Host Release 0 警告 0 错误。Windows 核心回归过滤器已加入 `AtcAiIntentCandidateTests`。代码提交 [d635289](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d6352899d67806dce2d80a97c5f9e62b5bef53f6) 的 [CircleCI](https://app.circleci.com/workflow/9779289d-679b-47a5-8ccd-b0e51229dc70) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- V01 调整为 🔄，MOD-01 继续 🔄；开发统计模块 3/12/1/28、追踪项 10/42/1/87；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-30 / MOD-32 · ATIS 文本与本地记录归档（离线 Core）

- 合入 AI-A `AtisInformationManager`：情报版次和 A–Z 循环、同内容不换码、变更推进、过期/未生效拒绝、缺测和冲突不可用、未知跑道不编造、中英文同版；合入 AI-B `FlightRecordArchive`：本地检索、单飞行 JSON 导出、损坏/重复/缺口报告、活动文件保护和保留策略。
- 主控修正 ATIS 内容哈希的字段分隔符/空值碰撞，禁止归档导出目标位于源记录目录；Windows 核心回归过滤器加入 `AtisInformationManagerTests` 与 `FlightRecordArchiveTests`。
- 合并后本地 Core 1022/1022、Host.Core 47/47、Python 11/11；WPF Host Release 与 Demo 0 警告、0 错误。仅离线 Core，不含 R14.04 播放、R15.08 云备份或 Host 集成；R14.02/R14.03 进入 ☑️（开发口径），R15.08 调整为 🔄。代码提交 [4b33b3b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/4b33b3bb92de3b024195319cb5a1b2299c99c564) 的 [CircleCI](https://app.circleci.com/workflow/7dcd64e9-f7f4-487d-bf47-dc21286a522f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-23 · MOD-01 / V01 · Host 离线 AI 候选演示入口

- `AtcSessionManager` 新增按航空器键/唯一呼号的异步 AI 候选路由：消息门内解析目标、门外调用供应商、回门内校验并处理；歧义/路由失败不调用供应商，失败/超时回退确定性路径，调用方取消继续传播。`AtcPilotMessageRoutingResult` 增加 AI 评估。
- Host.Core `HostSessionWorkspace` 增加异步 AI 发送方法；`DemoAiIntentCandidateProvider` 只识别“挪一下/移个位/move over”并提议申请滑行，不是真实模型。WPF 主窗口增加“AI 候选（离线演示）”复选框、候选状态显示和异步发送禁用保护。
- 新增 4 项 Core 管理器测试和 4 项 `HostAiIntentCandidateTests`；本地 Core 1026/1026、Host.Core 51/51、Python 11/11；WPF Host Release 构建 0 警告 0 错误。未运行真实 AI/STT/TTS、Windows 桌面、COM 或 MSFS 2024；V01 保持 🔄。代码提交 [c0ec2f9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c0ec2f9bfe9f46c99493c761d7ee911b55f89de1) 的 [CircleCI](https://app.circleci.com/workflow/9723cf33-c102-457a-9bea-af72a0c0b6b2) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-23 · MOD-29 / MOD-32 · 天气输入适配与副驾驶/客舱事件时间戳

- 合入 AI-A `SimulatorWeatherInputAdapter`（bundle `b6d8258`，cherry-pick `30e593b`）：区分本机环境、仪表设定和机场观测，区分缺测/过期/异地/不可用/未验证；QNH 仅来自机场观测；缺失天气或跑道不补造；可转换为既有 ATIS 输入。主控补充本机环境云况隔离。
- 合入 AI-B R15.02 机组事件（bundle `449fabb`，cherry-pick `ec742fa`）：`CopilotEvent`/`CabinEvent`、角色/来源、UTC 时间戳与共享序号、记录/校验入口、旧 JSONL 兼容；不含用户设置或 Host 接入。
- 新增 18 项测试；本地 Core 1044/1044、Host.Core 51/51、Python 11/11；WPF Host Release 0 警告 0 错误。Windows 核心回归过滤器加入 `SimulatorWeatherInputAdapterTests` 和 `FlightRecordCrewEventTests`。代码提交 [29f623e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/29f623ed36c103ef099e66647286e92a6c56d4b1) 的 [CircleCI](https://app.circleci.com/workflow/b9f5471c-6e9e-477d-88ba-9da81ace4e45) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。
- R14.01、R15.02 由 ☐ 调整为 🔄；MOD-29 进入 🔄、MOD-32 保持 🔄；开发统计模块 3/14/1/26、追踪项 12/45/1/82；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-34 / R15.05–R15.07 · 离线着陆分析核心

- 新增 `LandingAnalysisService`：按时间排序识别每次接地，默认 5 秒转换上限；区分弹跳、复飞和再次着陆，保留每次接地前后样本；提取 V/S、地速、姿态、构型、位置和跑道中线偏差，缺失/非法/几何不匹配显式标注。
- 新增项目机型/跑道评分规则模型，要求规则集、版本、证据引用和合法阈值/单位；按 Safety/Trajectory/Touchdown 分层评分、取最低层，缺测为 Incomplete，不内置通用机型限值。QNH 只接受匹配机场的机场观测。
- 新增 19 项 `LandingAnalysisServiceTests`；本地 Core 1063/1063、Host.Core 51/51、Python 11/11；WPF Host Release 0 警告/0 错误。R15.05–R15.07、MOD-34 由 ☐ 进入 🔄（离线 Core）；尚未接入回放、Host、MSFS、COM 或真实机型规则。Windows 核心回归过滤器已加入 `LandingAnalysisServiceTests`。代码提交 [ee0496f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ee0496f8814a69de1eb696ca47d4cce6c89b969d) 的 [CircleCI](https://app.circleci.com/workflow/00f216a7-fe55-423f-80e9-854deaeba015) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-23 · MOD-13 / R06.02 · Host 手动计划草稿窗口（离线子范围）

- Host 新增 `HostManualRouteWorkspace`、`ManualRouteWindow` 和主窗口“手动计划...”入口；读取项目机场目录，填写起降机场、导航版本和空白分隔航路/航点 token，先显示整版差异，再显式确认替换内存草稿。非法输入、取消、未提交或过期审阅不改动当前草稿；不写飞行计划文件。
- 新增 6 项 `HostManualRouteWorkspaceTests`；本地 Host.Core 57/57、Core 1063/1063、Python 11/11；WPF Host Release 0 警告/0 错误。R06.02 保持 🔄；不解析导航数据、不激活计划、不连接 MSFS/COM。
- 代码提交 [0298acd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/0298acd92ed1c4bdc68e3c9a45da6d38e75ab9d3) 的 [CircleCI](https://app.circleci.com/workflow/5708470f-3a6e-45b4-8450-536e1d46f98f) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-23 · MOD-29 / R14.05–R14.06 · Host 只读天气观测面板

- Host.Core 新增 `HostWeatherWorkspace`：把 Bridge 本机环境采样与机场 METAR 分开适配，保留来源、观测时间、年龄、状态和问题；机场 METAR 观测时间无法解析时标记 `Unverified`、清空可用 QNH 并记录 `OBSERVATION_TIME_UNRESOLVED`，不猜测月份/年份。
- Host 新增“天气面板...”与 `WeatherWindow`：只读显示本机和机场观测、风、能见度、温度/露点、云况、QNH 和问题，每秒刷新；仅可用/部分缺测的机场观测显示 QNH；过期、异地、未验证和不可用明确标注；不根据天气推断跑道。
- 新增 7 项 `HostWeatherWorkspaceTests`；本地 Host.Core 64/64、Core 1063/1063（本轮未改 Core）、Python 11/11；WPF Host Release 0 警告/0 错误。R14.05/R14.06 进入 ☑️；R14.01 仍为 🔄；开发统计模块 3/15/1/25、追踪项 14/48/1/77；未运行真实 MSFS 天气读取、Windows 桌面、COM、TTS 或云。
- 代码提交 [a42ebd9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a42ebd967ee37c23e2df8ee177421d3207c53b68) 的 [CircleCI](https://app.circleci.com/workflow/4ffc5d67-3cb5-4fbc-a55e-1d5d7d505232) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。


## 2026-12-23 · MOD-32 / R15.08 · Host 航班记录归档窗口

- Host 新增“航班记录...”入口和 `FlightRecordWindow`：查询本地航班记录、显示文件问题、按航班导出 JSON；可按最大文件数/最老天数/总大小执行二次确认的保留清理。
- 新增 `HostFlightRecordWorkspace` 与 4 项测试；本地 Host.Core 68/68、Core 1063/1063、Python 11/11；WPF Host Release 0 警告 0 错误。R15.08 保持 🔄，可选云备份仍缺；未接真实录制器、MSFS 或 COM。
- 代码提交 [b13aec9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b13aec968235c88e7338ede71370a65cf1a49be5) 的 [CircleCI](https://app.circleci.com/workflow/92a53acb-8de5-411c-9621-e700982480af) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-23 · MOD-30 / MOD-33 · ATIS 播放编排与只读回放核心

- 合入 AI-A R14.04：`AtisPlaybackCoordinator` 统一自动、手动和已识别语音请求，经 `GlobalAudioManager` 排队；同版次去重、新版替换待播旧版、过期/非播报版拒绝、ATIS 不抢占安全和更高优先级角色、取消/完成/失败状态。未接真实 TTS/STT 或 Host。
- 合入 AI-B R15.03/R15.04：`FlightPlaybackTimeline`/`FlightPlaybackPlayer` 只读回放，暂停/继续、定位、0.1–16 倍速；快照重建状态、航迹、文字与日志，序列缺口标断点并不填充。只影响回放时钟。
- 新增 21 项 Core 测试；本地 Core 1084/1084、Host.Core 68/68、Python 11/11；WPF Host Release 0 警告/0 错误。Windows 核心回归过滤器加入 `AtisPlaybackCoordinatorTests`、`FlightPlaybackTests`。
- R14.04、R15.03、R15.04 由 ☐ 进入 🔄；MOD-30 保持 🔄、MOD-33 进入 🔄。开发统计：44 模块 ☑️ 3、🔄 16、⚠️ 1、☐ 24；140 追踪项 ☑️ 14、🔄 51、⚠️ 1、☐ 74；电脑验证 0/19，完整产品验收 0/44。代码合并提交 9896dd6（R14.04）和 382296e（R15.03/R15.04）；提交 [9d4f766](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9d4f766e3e9a649ed78a0ecea0d835a6deefa4e5) 的 [CircleCI](https://app.circleci.com/workflow/3db42aa2-cf3e-4a29-a6e1-cb3d0f90cf61) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归（含 `AtisPlaybackCoordinatorTests`、`FlightPlaybackTests`）。

## 2026-12-23 · MOD-33 / R15.03–R15.04 · Host 只读回放窗口

- 新增 `HostReplayWorkspace`：本地 JSONL 航班分组、只读载入时间轴和播放器；新增 5 项 Host.Core 测试。
- WPF Host 新增“航班回放...”入口和 `ReplayWindow`：播放/暂停、回到起点/跳到结尾、倍速、位置滑块；同步显示重建状态、航迹图/坐标点、文字、事件日志和序列断点。只读，不写记录、不接 MSFS/COM、不发送指令。
- 本地 Host.Core **73/73**、Core **1084/1084**（未改 Core）、Python **11/11**；WPF Host Release 0 警告/0 错误。R15.03、R15.04 与 MOD-33 进入 ☑️（开发口径）；真实录制接入、Windows 桌面人工验收仍待做。开发统计：44 模块 ☑️ 4、🔄 15、⚠️ 1、☐ 24；140 追踪项 ☑️ 16、🔄 49、⚠️ 1、☐ 74；电脑验证 0/19，完整产品验收 0/44；代码提交 [c502327](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c5023279350de3b01e788e7ce7c18ba650f421da) 的 [CircleCI](https://app.circleci.com/workflow/a2f16d0d-63d4-444e-9e83-266e80594393) `linux-sdk`、`linux-dotnet`、`windows-acceptance` 三项均 success；Windows 验收已构建 WPF Host、运行 Host.Core 回归并执行 Core 定向回归。

## 2026-12-24 · MOD-12/14/15 审查整改第一批

- R06.01/R06.03：新增 SimBrief 官方 latest OFP HTTPS 读取适配器，显式用户操作和同意、无密码、固定端点、取消/超时、禁 DTD、有限响应大小；WPF 主窗口按选定会话打开预览。原文航路 token 不充作已解析导航点；非法 AIRAC 明示未知；异步结果会话代次变化时拒绝。仅预览、不激活、不写电台。公开接口并非账号所有权认证；真实账号网络待验证。
- R06.05–07：三来源独立周期、逐出现位置导航身份与航段证据；新旧周期可兼容，名称列表不能冒充证据，替代歧义/身份冲突/航段缺失整条原计划保留，非连续重复保留。实际导航适配器、可信映射及区调接线仍待开发。
- R07.01–06：未知及缺档机模保留基础 ATC，免费第三方分类，通用接口能力和受保护专用能力隔离；真实机型探测和实际功能控制仍待开发/实机。
- 新增/改写离线回归及 Host 会话预览入口；TeamCity 尚待本提交验证，未执行实机；11 项仍为 🔄，不改变既有开发统计与电脑验证清单。

## 2026-12-24 · MOD-12 / R06.01、R06.03 飞行计划接入第二批

- Host SimBrief 网络/离线预览统一经 ReviewPreview：绑定当前航空器键、会话 ID，复用航司目录呼号标准化，呼号不一致拒绝导入预览，不覆盖原会话。读取既有机场目录及 MSFS 映射账本，复用两个验证器；仅唯一已审核设施 ICAO 可转换为项目机场 ID。WPF SimBrief 窗口显示起降及备降匹配结果。未匹配保留预览，不能激活；账本身份匹配不等于当前地景可用。
- 新增跨呼号与未审核/异常账本回归，尚待对应 TeamCity 构建结果。现有映射 0/270，真实航路解析、AIRAC 适配、自动区调责任、机模探测及实机仍未完成；11 个追踪项继续 🔄，统计不变。未新增清单编号。

## 2026-12-24 · MOD-12 / R06.03 航路语法解析（离线子范围）

- 新增 `SimBriefRouteParser`、结构化航路模型和 `SimBriefPlanResult.RouteAnalysis`；区分航点、坐标、航路、DCT、限制、SID/STAR 与未知项，原文保留、问题显式报告，程序/未知项处不伪造直飞段，导航身份始终未验证。
- Host 预览与 WPF SimBrief 窗口接入语法摘要；计划仅预览，不激活、不写电台。新增 7 项 Core 测试与 1 项 Host 测试；本地 Core 1358/1358、Host.Core 161/161、Python 11/11、WPF Host Release 0 警告 0 错误。首次 Core 运行命中既有 Bridge 超时，重跑通过。代码提交 `6a9cfb5` 已推送；TeamCity 访问返回 401，本次 CI 结果未核实。
- R06.03 保持 🔄（可信导航身份、真实网络、完整交互与实机未完成），不改变统计（模块 4/23/1/16，追踪项 21/72/1/46，电脑验证 0/19）。


## 2026-12-24 · MOD-14 / R06.05–07 OFP 兼容预览绑定（离线子范围）

- HostFlightPlanCoordinator.CheckPreviewAirac 新增会话、OFP 航路语法、导航日志顺序及 SimBrief 周期一致性校验，再复用 AiracCompatibilityEvaluator；保留既有 CheckAirac 接口。结果仅预览，不激活、不写 COM。新增 Host 拒绝路径回归测试。
- 本次未运行本地测试，TeamCity 待核实；真实导航适配器、可信证据来源、界面调用及同会话预览版本管理仍待完成。R06.05–07 保持开发中，不改变统计。

## 2026-12-24 · MOD-14 / R06.05–07 同会话预览版本与过期阻断

- `HostFlightPlanResult.PreviewVersion` 与 Host 预览版本表：每次接受的 OFP 预览分配单调版本；`CheckPreviewAirac` 拒绝旧版本、跨会话版本及手工构造的无版本预览；被拒绝的 OFP 不覆盖当前已接受预览。
- WPF SimBrief 预览窗口显示预览版本号；计划仍仅预览，不激活、不写电台。
- 新增 4 项 Host.Core 回归；本地 Core 1364/1364、Host.Core 165/165、Python 11/11、WPF Host Release 0 警告 0 错误。R06.05–R06.07 保持 🔄，统计不变；补记 `922f058` TeamCity 主构建 #69 / Job 1 #70 success；提交 `f55b51f` 的 TeamCity 主构建 #73 / Job 1 #74 均 success。

## 2026-12-24 · MOD-12 / R06.01 SimBrief 用户名可选本机保存

- 新增 `HostSimBriefSettingsWorkspace`（schema v1）：只保存可选用户名，不保存密码、令牌或授权；损坏/超限/无效文件忽略并告警；支持原子保存与清除。
- SimBrief 预览窗口增加“在本机记住 SimBrief 用户名”，每次读取仍需显式勾选授权；仍仅预览，不激活计划。
- 新增 8 项 Host.Core 回归；本地 Core 1364/1364、Host.Core 173/173、Python 11/11、WPF Host Release 0 警告 0 错误。R06.01 保持 🔄，统计不变；提交 `b71a0df` 的 TeamCity 主构建 #77 / Job 1 #78 均 success。

## 2026-12-24 · MOD-15 / R07.01–06 机模标题读取与兼容声明入口

- 新增 `BridgeAircraftIdentityReader` / `BridgeAircraftIdentity`：只读取当前未过期的 Bridge 遥测 SimConnect `TITLE`，不沿用旧标题，不推断机模分类、授权或能力。
- 新增 WPF“机模兼容...”窗口：操作员显式声明分类、付费许可、修改版核实及专用/通用能力，复用现有兼容性评估显示降级结果；只检查，不探测受保护接口、不激活计划。
- 新增 5 项 Core 测试；本地 Core 1369/1369、Host.Core 173/173、Python 11/11、WPF Host Release 0 警告 0 错误（Core 构建保留既有 CS1998 警告）。R07.01–R07.06 保持 🔄，统计不变（模块 4/23/1/16，追踪项 21/72/1/46，电脑验证 0/19）；真实机模探测、授权取得、修改版核实、实际接口控制与实机验收仍未完成。提交 `210e67e` 已推送；GitHub 状态为 success：TeamCity 主构建 #81、Job 1 #82 均成功（日志页面仍需 TeamCity 登录）。

## 2026-12-24 · MOD-12 / R06.01 本机 OFP XML 离线导入

- 新增 `HostFlightPlanCoordinator.ImportOfflineOfpFile`，仅解析操作员本机 SimBrief OFP XML 并进入既有预览；要求本次文件授权、文件大小/字符上限与 DTD 禁用，不发起网络请求、不声称 SimBrief 网络来源、不激活计划或写 COM。WPF 预览窗口新增离线文件入口。
- 新增 2 项 Host.Core 测试；本地 Host.Core 175/175、WPF Host Release 0 警告 0 错误。R06.01 保持 🔄（真实 SimBrief 网络/账号归属与实机未完成）；提交 `f4ba2f4` 的 TeamCity 主构建 #89、Job 1 #90 均 success。

## 2026-12-24 · MOD-14 / R06.05–07 AIRAC 替代人工复核界面

- 新增 `HostAiracReviewWorkspace`、`HostAiracEvidenceFile` 与 WPF `AiracReviewWindow`：复核时清空调用方预置确认，只允许对证据确定的待确认目标逐项确认或重置；证据 JSON 有大小/严格成员限制，不验证来源真实性、不冒充导航适配器。仍然只预览，不激活计划或写 COM。
- 新增 4 项 Host.Core 测试；本地 Host.Core 179/179、WPF Host Release 0 警告 0 错误。R06.05–R06.07 保持 🔄；提交 `e5947e7` 的 TeamCity 主构建 #91、Job 1 #92 均 success。

## 2026-12-24 · MOD-14 / R06.05–07 SID/STAR 同名内容冲突拒绝

- `AiracCompatibilityStatus` 新增 `ProcedureConflict`，新增 `AiracProcedureEvidence`；评估器要求三源同名 SID/STAR 航段身份序列一致，缺失/非法证据与同名不同内容均拒绝并保留原计划，Host 复核绑定预览程序名。
- 新增/更新 Core 与 Host.Core 回归；本地 Core 1377/1377、Host.Core 192/192、Python 11/11、WPF Host Release 0 警告 0 错误。R06.06 保持 🔄；提交 `47d1be2` 已推送，TeamCity #105/#106 当前 pending。

## 2026-12-28 · 阶段二 2-2 / 待复诵身份与许可话术授权日志

- `bbe49a9`：待复诵指令绑定规范化当前会话呼号；未知或跨飞机身份在取消旧状态前被拒绝；V2 保护当前待交接授权。新增 Core 4 项、Host.Core 1 项。
- `0e512ee`：新增精确授权话术审计事件，保留独立审批、提案和证据关联；本地事件日志 schema v4 兼容读取 v1–v3；拒绝非法审批 ID 及不一致的审计事件。新记录只证明话术生成，不证明实际播报/设备动作。
- CI #83 Linux/Windows 均 success；CI #84 Linux/Windows 均 success，Linux Core 1685/1685、Host.Core 365/365、Python 11/11，Windows WPF 0 警告 0 错误、Host.Core 365/365、定向回归通过、官方 SDK Bridge 编译链接及打包成功（LIVE_MSFS_VALIDATION=NOT_RUN）。2-2 仍未关闭；2-3 暂停。

## 2026-12-28 · 2-2 Host 注册会话许可接线

- `9702a73`：新增可注入的受信任指令/证据/独立审批运行时，实际 Host 路由回复与最新会话、日志原文、候选快照绑定；拒绝跨会话、迟到及重放。不将离线文件数据提升为生产权威。桌面入口展示生成结果，授权文本不播报；Core 返回审批到期时间及支持会话存活守卫。
- CI #85 Linux/Windows 均 success，Linux Core 1685/1685、Host.Core 374/374、Python 11/11；Windows Host.Core 374/374、WPF 0 警告 0 错误、官方 SDK Bridge 编译链接及打包通过（LIVE_MSFS_VALIDATION=NOT_RUN）。真实运行源、播报链、设备控制和实机仍未接通；2-2 保持进行中、2-3 暂停。

## 2026-12-28 · 2-2 可信许可证据与候选数据源

- `OperationalClearanceEvidenceSnapshot.Provenance` 为每个运行证据字段记录 `Source`、`ObservedAtUtc`、`Trust`、可选 `Detail`；`OperationalEvidenceField` 覆盖电台/跑道/地面路线/机位/穿越/占用/天气/交通。Gate 按意图要求字段并提供逐项可信与时序检查，天气使用 90 分钟独立上限；缺失、未信任或过期返回 `EvidenceNotTrusted`/`StaleEvidence`，不删除既有失败码。离线证据源同步填充 provenance，保留现有离线语义。
- 新增 `HostOperationalClearanceDataSource`（同时实现 `IHostClearanceInstructionSource` 与 `IOperationalClearanceEvidenceProvider`）及显式 `HostOperationalClearanceHostSource`/`HostOperationalClearanceRuntimeFactory`。只接受精确注册会话 ID、已确认活动计划、显式机场映射/当前机场、当前席位阶段和原始链路；缺遥测/天气/交通/设施/电台或任意不可信、过期、不一致输入时保持 null/Unknown，不猜值、不触网、不调用 COM、不产生批准。工厂仅在显式 source 与独立 authority 同时提供时创建运行时，默认 `MainWindow` 仍为 `RuntimeUnavailable`。
- 新增/调整测试：`OperationalClearanceGateTests` 3 项 provenance 回归，`HostOperationalClearanceDataSourceTests` 5 项、`HostOperationalClearanceHostSourceTests` 3 项；`HostSessionWorkspace` 增加按精确 ID 捕获。
- 本地验证：Core **1689/1689**、Host.Core **382/382**、Python **11/11**、WPF Host Release **0 警告 0 错误**。无真实频率、无 PC/MSFS/COM 验证；不改变 44/140 统计。

## 2026-12-28 · 2-2 旧安全项与 P2 边界收口

- `AtcSession` 在复诵音频播放期间拒绝开始/确认席位交接和授权转频，避免在复诵结束前转频；`RadioHandoffCoordinator` 在每个异步 COM 读写边界后重新核对待交接 ID/目标席位/频率，手动模式未获转频授权时只保留备用频率、不激活。
- `TelemetryFlightPhaseInferenceService` 拒绝同一或倒退时间戳的遥测样本，不推进阶段防抖；`TaxiGuidanceEvaluator` 在路线已越过未确认的等待点/跑道节点时拒绝引导（`HOLD_SHORT_UNCONFIRMED`），Host 透传 `ConfirmedNodeIds` 并输出 `NextNodeId`。
- `RunwayConflictEvaluator`/`ApproachSequenceEvaluator` 将进近 traffic 的 ETA 按观测时间归一到评估时刻，统一时间基准并修正冲突/排序判断。
- `AtcPhraseologyTemplateService` 保留跑道前导零（`09`/`09L`）；新话术数字统一为无千分位整数，高度/速度/航向边界与复诵规则一致（速度 1..999、航向 0..359），风速复诵可省略。
- 测试：Core 增加 ETA 归一/非法值、遥测重复与旧时间戳、滑行未确认等待点、复诵播放阻断交接、手动转频保护、电台异步身份变化、话术边界/前导零/高度格式回归；Host.Core 增加身份清理回归并更新遥测夹具为递增时间戳。本地 Core **1702/1702**、Host.Core **384/384**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**。未做 PC/MSFS/真实 COM 验证；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0，140 追踪项 ☑️72/🔄66/⚠️1/☐1，电脑验证 3/20，完整产品验收 0/44。2-2 仍 🔄，2-3 暂停。


## 2026-12-28 · 2-2 生产确定性许可审批源

- 新增 `src/ChineseAiAtc.Core/Services/DeterministicAtcPhraseologyClearanceAuthority.cs`：实现 `IAtcPhraseologyClearanceAuthority`，只对完整的同一不可变审批请求做确定性批准；默认不安装、不自动接线。严格校验审核/证据 ID、UTC 时效、请求与证据上下文、四类场景与席位/阶段、字段完整性和场景互斥、地面路线/跑道一致性、可选路线解析验证及审批 ID；异常和任意不满足均返回 `null`，无静态可变状态、无缓存、无重放。
- 新增 `tests/ChineseAiAtc.Core.Tests/DeterministicAtcPhraseologyClearanceAuthorityTests.cs`（18 项执行）：四类场景直接批准与经 `AtcSession.GenerateApprovedPhraseologyAsync` 成功消费并拒绝重放、无审批源默认降级、非空/上下文/审核/证据/时间/字段/场景/路线/审批 ID 与配置边界拒绝、固定时钟和固定 ID 可复现；测试纯离线。
- 严格不修改：`AtcSession.GenerateApprovedPhraseologyAsync` 校验/消费/降级逻辑、`IAtcPhraseologyClearanceAuthority` 接口、`HostOperationalClearanceRuntimeFactory`（不自动 new 审批源）、`MainWindow` 默认启动链、2-3、UI、COM/TTS、2A 数据或 44/140 统计。
- 本地验证：Core **1720/1720**、Host.Core **384/384**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**。GitHub Actions [CI #88](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52254566680) Linux（job `161593499417`）与 Windows（job `161593499035`）均 **success**；离线测试与构建，`LIVE_MSFS_VALIDATION=NOT_RUN`。2-2 仍未整体关闭，2-3 暂停。

## 2026-12-28 · 2-3 Host 生产运行时 + 许可文字复诵（待主控审查）

- 新增默认桌面生产组合：实际四份本地数据校验、现有只读 Bridge 及当前机场输入、独立确定性审批、同一 workspace 一次挂载共享运行时；缺失数据或未建立受信实时证据停止签发。
- 已授权推进至同一会话待复诵，扩展受保护场景/滑行道/等待点字段，正确清除、错误纠正、缺项保持；不覆盖待复诵、候选二次捕获不一致/证据过期/状态变化阻止授权。Host 显示授权与复诵状态，授权及复诵不播报、不写 COM。
- 功能 `2d7ecc0`、补强 `8a7b5b0`；最终 [CI #90](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52266861329) Linux/Windows success；Core 1720、Host.Core 389、Python 11（Linux 全量均 0 失败），WPF Release 0 警告/0 错误。保留既有验收与 PC 统计，不开展 2-4。

## 2026-12-28 · 2-4 Host V2 移交接入（待主控审查）

- 新增 HostRadioHandoffWorkspace 与显式 IHostRadioControllerV2 适配契约，共用主 AtcSession 与单一无线电协调器；默认无控制器安全关闭。最小无线电面板添加申请、取消及状态/源目标频率显示，等待复诵时飞行员消息只进入 V2，互斥保护 2-3 已授权许可，正确复诵后严格备用调谐→核验→激活备用→核验，未通过不换席。
- 复用 2-1 原始经验证解析的实际单位顺序与项目频点；相邻区调使用逻辑段绑定的 CenterBoundaryV2，保留原航点校验与旧 V2 独立构造。会话、计划、阶段、航段、连接/纪元、可用性及证据变化撤销请求；未独立结算写入继续阻塞，不重发。
- 功能 `8fdd6e8`、补强 `f673b84`、回归 `2fe3a6e`、时序补强 `c78d2b5`（均含 [windows-test]）。最终 [CI #94](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52286217399)（代码 `c78d2b5`）：Linux acceptance（job `161698246352`）success，Core 1720/1720、Host.Core 400/400、Python 11/11（均零失败）；Windows acceptance（job `161698245735`）success，Host.Core 400/400、WPF Host Release 0 Warning(s)/0 Error(s)、既有 Core 定向回归及官方 SDK Bridge 编译/链接/打包成功。Windows 既有组合测试组的 1 skipped 不等于 Linux 全量结果。 本地 Python 11/11。生产默认未注入真实 V2 控制器、独立结算和可信当前航段/可用性来源，移交不可用；当前只做中文文字复诵及自动转频模式的离线协议验证。2-1 的经校验逻辑管制段不是地理航点/实际区调边界；同一航链的重新放行与已飞前缀受保护，缺少已审核的改航链不猜测。所有频率仍为项目自有频点、非真实 AIP。无 COM、TTS/音频、MSFS 运行、地图开发或 PC 验证；LIVE_MSFS_VALIDATION=NOT_RUN。 既有数据、PC 记录、44/140 统计与各任务完成状态不变；不进入 2-5。

### 2026-12-30 — PC-01 大陆候选身份独立导入

- 新增基于固定来源、全球唯一 ICAO 和候选完整设施的独立核验入口；原世界扫描自动判定保持严格。
- 所有原始来源哈希、Region、位置、设施计数保留；生成独立账本，待审冲突不降级既有审核或自动声明视觉地景。
- 已有 PC 扫描原始证据无需重扫。首批参考 13 条；实际输入独立审计 9 条满足条件、4 条待审。正式代码执行/CI 尚待验证；不更改 PC-01/PC-22 验收记录。


### 2026-12-30 — PC-01 真机文件离线账本验证

- 新增专用 CI 自包含 Linux 机场映射 CLI 打包入口，实际扫描数据不上传仓库。
- 已使用正式 CLI 对用户实际扫描文件完成首批独立账本生成与校验：9/270 身份，261 待处理，0 地景。内置账本不变；PC-01 不虚标通过。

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

### 2026-12-31 — 放行申请及授权链补强（待本次 CI）

- 新增 IFR 放行申请意图，并接入文本/PTT 共用的 Host 许可路径；明确缺飞行计划、错误席位/阶段及可信放行资料不足等状态。
- 新增与会话、机场、飞行计划版本和可信电台状态绑定的独立放行资料输入，严格校验目的地、航路、初始高度、应答机编码。现有巡航高度、AI 或飞行员话术均不作为放行授权。
- 扩展经审核许可及待复诵记录，逐项验证目的地、航路、高度、应答机；识别 N 型注册呼号，F9 复诵包含新增字段。
- 当前桌面默认配置没有独立的放行数据生产源，仍不能主动签发 IFR 放行；本次不降低 PC 真机验收标准，不将测试用数据作为产品证据。

### 2026-12-31 — 开源协作移植第一批：机场身份 / 地面设施共享（待本次 CI）

- lin 选择方案 A（接受 AGPL 条件）：移植 LocalTC 固定提交 `217479b62e18241f15a4b31107f39654c029a858` 的设施标识过滤、距离排序及按 ICAO 缓存/请求去重逻辑，保持 C# / native Bridge；`LICENSE`、`THIRD_PARTY_NOTICES.md`、界面许可入口及发行包精确源码链接。未搬移真实频率、地图素材、模型或整个上游应用。
- 正常连接只读机场目录和可选原创频率计划，不再读取或导入 `msfs-airport-mapping.json`；历史账本及扫描工具保留在高级诊断/证据路径。实时物理机场身份与项目管制绑定分开，唯一且有效的未绑定机场可显示地图，不给任何原创管制授权或频率；冲突、歧义、无跑道、过期遥测不显示为已确认。
- 同一连接/飞行内 PC-01、机场地图、2D、3D 共用经身份及几何双校验的原始设施回包（最大 8 个、2 分钟有效，实际附近列表仍实时查询）。并发详情请求合并、失败不缓存、连接/飞行变化清空、旧请求不得写回；地图读取失败后 15 秒自动重试。此批并未把旁路 Bridge 查询改成单一 native 连接，也未删除仍被诊断使用的旧代码。
- 新增五项 C# 回归（独立几何身份、Host 只显示、共享缓存/超时失效、失败恢复、并发/代次隔离）；当前编辑环境无 dotnet / Windows SDK，以本次 Linux/Windows CI 为准。真实 MSFS 2024 和 PC-01/04/05 不提前验收；既有实机证据不变。


### 2026-12-31 · 主界面手动 ATC 快捷申请

新增联系管制、申请放行、申请推出、申请滑行、准备起飞、申请起飞、申请着陆、报告复飞；复用现有文字请求，不复制 StormATC UI，不直接签发许可。兼容 N7378B 等相同有效注册号的本机身份核验。

### 2026-12-31 · SimBrief 下降预告与模拟器导航兼容第一批（待 CI）

- OFP 增加计划起降跑道、航点计划高度、阶段、原始累计时间和程序标志；TOC/TOD 保留在原始航路图，但不再作为 AIRAC 航点身份声明。
- 确认计划 + 新鲜本机遥测 + 巡航/区域或进近席位 → 沿 OFP 航段估算至明确 TOD 的距离与时间 → 五分钟/一分钟档控制台提示及复用统一语音队列；不创建下降许可或待复诵，偏航、已过 TOD、歧义、接管及待复诵时不提醒。
- 按需查询计划起降机场，复用现有 LocalTC 设施缓存和 native Bridge 回包；对比计划跑道、报告目的跑道进近摘要。无需全场扫描或手动 JSON；未取得设施时一分钟后尝试，重复状态不刷屏；不替换跑道、不宣称 FMS 航点身份/AIRAC 或完整程序核验。
- 仍需完整航点同名/跨版本按距离比对、原生 SID/STAR 与进近航段、机模 FMS 周期适配、独立自动下降/着陆许可源及实机验证。未改任何验收完成计数。新增 Core/Host 回归，当前环境没有 dotnet，待 CI 执行。

### 2027-01-01 · 主动下降独立可信证据

- 下降许可新增明确登记的审核通道生产者与桌面启动层注入接口；来源审计绑定完整计划指纹、路线、区调段、时间与位置。
- 真实 Bridge 交通在配置预测时域内检查整个目标下降高度包络；暂停、非正常倍速、缺失或不完整数据拒绝，不接受调用方自报交通为满足。
- 新增及扩充回归测试；默认未部署经审核通道与交通策略时继续缺证拒绝。本批未新增实机验收或更改正式验收统计。


### 2027-01-01 · 手动计划与运行时机场身份

- 手动计划支持可选起降 ICAO 查询码；本次飞行实际识别过的唯一项目机场可自动补线索，重新核实完整起降对后才生效。
- 多重代码、不同项目身份、无回包、不完整设施或连接/飞行变化不绑定；按 ident 查询禁止取歧义回包第一条。
- 手动导航、目的地广播、航线材料使用同一核验对，不改变历史诊断账本、原创频率及真实 COM 的默认边界。
