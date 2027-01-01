# 后续开发与最终电脑验收工作台

基线：main `1b7e288`，已发布 v0.1.183（CI #183，run 53123611040）。用户要求开发环境内可实现的任务全部完成，仅保留真实 Windows/MSFS/设备/服务验证。这里是开发积压，不替代 PROJECT_MASTER、REQUIREMENTS、PC_VERIFICATION 的正式验收统计。

| 顺序 | 范围 | 目前需开发/补齐 | 最终电脑验收 |
|---|---|---|---|
| 1 | 地面运行 PC-05/PC-09 | 到达机位候选（v0.1.184 全量 CI 通过并已发布）；正式滑行、机型与跑道占用证据生产者、运行时路径重算、安全地面许可；游戏内渲染源与包的构建路径 | 实际 SDK 场景几何、起降滑行、第三方机场、实际游戏内箭头与 HUD |
| 2 | 飞行的许可链 PC-06/PC-07 | 审批数据的真实生产者、早期下降提醒与可靠下降路线证据、进近/着陆独立审批与复诵、阶段与真实转频交接；验证默认运行入口而非只测注入 | 实际计划、机模导航周期、真人复诵、COM 与整航班 |
| 3 | 雷达与机模 PC-08/09/10 | 实时交通识别、默认跑道占用观察（v0.1.186 全量 CI 通过并发布）和引导上下文；通用 AP/襟翼/起落架只读状态探测（v0.1.185 全量 CI 通过并发布）；已获支持的默认机模 FMS/控制/接管的实际 SDK 适配；未知/专用接口不得猜测或绕过授权 | 实际机模、多机交通、飞行员接管与声音 |
| 4 | 语音/天气/机组 PC-11/12/13 | 核对真实数据来源及默认 Host 调用、授权语音服务与本地配置、错误恢复、音频统一编排；不在缺秘密的情况下声称服务验证通过 | 真实账号、音频、天气与机模程序 |
| 5 | 记录/账号/交付 PC-14/16/17/18/21 | 核对默认入口和发行包；安全记录与备份、账户、更新、安装/卸载、网吧清理、推出及 EFB 的可编译/可部署接口；不伪造外部凭据或服务器 | 真机 Windows、网吧/家庭、实际推出、安装更新和外部服务 |
| 6 | 全国覆盖 PC-01/20 等 | 恢复并对照真实可靠设施证据，自动生成核验材料与覆盖报告；缺失数据不得编造，也不得把 270 身份登记当成实机场景验证 | MSFS 实际场景、独立核对和覆盖验收 |

每项须有真实产品入口、代码、回归测试、可追踪提交、全量 CI；只有独立证据存在才升级正式验收。可用 SDK、服务或许可缺失时仍完成不依赖该缺失的代码，并明确具体外部前置条件。保持 main、禁止覆盖他人修改。当前实机 6/22，整体验收 0/44；离线提交不自动更改实机数字。


## PC-08/PC-13/PC-14 通用控制状态与 IAS 源码接入（v0.1.185）

MSFS 2024 官方 SDK 的 [Aircraft Autopilot And Assistant Variables](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/aircraft-simvars/aircraft-autopilot-and-assistant-variables/)、[Aircraft Control Variables](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/aircraft-simvars/aircraft-control-variables/)、[Aircraft Brake And Landing Gear Variables](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/aircraft-simvars/aircraft-brake-and-landing-gear-variables/) 对应独立 SimConnect 读取组。AP AVAILABLE/MASTER、FLAPS AVAILABLE/HANDLE INDEX、IS GEAR RETRACTABLE/GEAR HANDLE POSITION，以及官方 `AIRSPEED INDICATED`（knots），每组独立定义、请求及 TITLE 绑定；请求失败、无值、非正常数值、身份/航班切换、过期和暂停均不沿用旧状态，不阻断基础遥测或电台。不对自动驾驶、襟翼和起落架写指令。

实际入口：原生 Bridge → 本机已有遥测 JSON → BridgeAircraftControlsReader → WPF 机模兼容页自动刷新；使用者无需对通用读数手动声明。不把可读的 SimVar 当成专用接口或可控制证明，不绕过机模保护。便携 C++ 测试已在开发环境运行，Linux/Windows CI 增加该测试；Core 新增三个测试场景；实际 IAS 仅从新鲜绑定的 Bridge 观测进入阶段应用、检查单/广播、航程记录、路线轨迹；JSON 单独解析保留未知，缺测不使用地速替代。Host.Core 新增一项测试。实机尚未验。


CI #185（run 53132909867，main 7c621fc）：Windows acceptance、Linux acceptance、Publish verified online update 均成功；Linux Core 2025/2025、Host.Core 746/746；发布日志 ONLINE_UPDATE_PUBLISHED=v0.1.185。

## PC-09 默认主界面实时跑道观察（v0.1.186）

生产入口：WPF 默认遥测刷新 → 同航班 BridgeDiagnosticSnapshot 与当前机场唯一身份 → HostLiveRunwayMonitor → 共享 LocalTcAirportFacilityCache / HostAirportFacilityGeometryService → 完整场景跑道设施原始行 → RunwayOccupancyEvaluator.EvaluateObserved → 主界面模拟器交通与跑道观察。复用原有的投影、覆盖、采样时刻及目标合法性计算；没有新造跑道或交通。

连接/航班/机场身份变化撤销旧查询，过期、暂停、不完整枚举、范围不足、冲突跑道编号均不得报告未见占用。显示仅限实际模拟器飞机枚举，不能当作跑道空闲、放行、落地或滑行的正式审批证据；独立审批来源及实际 SDK 场景检验仍需继续工作。测试使用合成设施，覆盖占用、未见、未知、航班切换及地区不符。

CI #186（run 53134943851，main a45d30e）：Windows acceptance、Linux acceptance、Publish verified online update 全部成功；Linux Core 2025/2025、Host.Core 749/749；发布日志 ONLINE_UPDATE_PUBLISHED=v0.1.186。

## PC-06/PC-07 下降审核来源默认启用路径与取证（本批待 CI）

`data/reviewed-descent-corridors.json` 随 Host.Core 内嵌到发行程序集；默认 HostOperationalClearanceComposition 自动加载，无需用户设置目录、复制配置或注入回调。版本、字段、重复字段、记录数、必需策略、记录内容及重复计划/路由/航段严格校验；未审核的空包保持下降许可关闭，但不影响其他许可运行时。未来只允许经独立审核的发行记录随源码/CI 发布；本版为空包，并未假造任何证据。不存在从可修改本地文件、飞行员 OFP 或实时采样自动取得信任的路径。

既有默认导航检查及真实 EFB 地形查询自动把同一连接、航班、会话及活动计划的实际观察汇合到 HostDescentReviewWorkspace；旧航班/旧计划/错误结果不混入。诊断工具“下降审核材料”按需导出本航班实际程序、逐航段限制、点地形与各自观察时间，缺失部分为 null；不含账号、会话 token、呼号或原始 OFP。网吧/受限模式不导出，不自动上传或持久化。不将取证结果转成审核包：稀疏采样不满足独立连续地形、障碍物及程序审核，需要真实可审证据。
