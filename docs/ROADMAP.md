# 开发路线与阶段门禁

## 全局开发规则
- 方案 B 生效。按依赖推进离线工作，实机核验后置至发布前，待验项单列，不能提前勾选。
- 每次只做一个有明确验收标准的子任务。
- 每项功能必须有真实实现、自动化测试、文档更新和 main 分支提交。
- 原型、空接口、演示数据和编译成功不能单独作为功能完成依据。
- 不创建新分支，不创建替代仓库，始终提交到 `main`。
- 阶段定义和解锁条件见 [PHASE_GATES.md](PHASE_GATES.md)。

## 阶段 0 — 中文 ATC 原型与工程基础（已完成）
- [x] 中文意图识别与基础呼号/高度/速度提取。
- [x] 保守型中文回复规则。
- [x] .NET 8 Core 与命令行 Demo。
- [x] 离线手机演示页。
- [x] MSTest 自动化测试项目和 GitHub Actions。
- [x] 项目需求、架构、决策、测试、状态和交接文档。
- 基础验收：commit 258d255ab780471f30566aa7d50894263dbe2441；7 tests passed。

## 阶段 1 — 中文 ATC 核心与管制工作流（已完成并验收）
**当前状态**　工程阶段 1 的独立 Core 已验收。V2 阶段三继续按原清单推进；R05.03 的离线接收/进程适配、R05.04 机位证据核对、R05.05 离线滑行规划及 R06.02 手动计划草稿已有部分离线实现，相关实机或完整集成仍待验。MOD-01 / R01.09 Core 已具备本地 JSONL 持久化、通话/管制回复关联查询、复诵生命周期查询、通话搜索和 JSONL 导出；MOD-01 / R01.10 已有 fail-closed 安全许可审核门、AtcSession 接线、持久化审核事件、决策时刻证据新鲜度校验及 V1/V2 日志兼容，并开始接入 Bridge 原始环境天气观测。该天气观测不是机场 METAR/RVR；周边飞机交通、机场级天气解释、跑道占用、生产可信证据提供器、完整 Windows Host/UI 和实机验收仍未完成。

### 已验收的 Core 子任务
- [x] M1-01：结构化待复诵指令、五项保护字段核对及正确/错误/不完整/无待复诵状态。
- [x] M1-02：飞行阶段状态机、过期状态拒绝、席位映射及过期交接取消。
- [x] M1-03：原创模拟频率目录、JSON、频率栅格/关系校验及适配器驱动的自动/手动逻辑交接。
- [x] M1-05：自动/手动点击/PTT 三种 Core 复诵文本分发模式和重复分发保护。
- [x] M1-06：绑定原始指令 ID 和预期值的中文复诵纠错。
- [x] M1-07：带 SessionId、EventId、序号、时间戳和关联 ID 的只读内存事件日志。
- [x] M1-08：七类席位、九种核心意图的中英文解析、中文数字、航路、FL、公制/英制转换和冲突数据保护。
- [x] M1-09：指令→复诵→错误纠正→正确核验→阶段变化→无线电状态核验后的逻辑席位交接端到端流程。
- [x] 最终安全审查：非法指令字段、伪造/矛盾纠错结果、无线电适配器异常、过期交接和错误解析回归测试。
- [x] 最终 Release 构建和精确提交 CI 验收。

### 最终验收证据
- 核心实现提交：`dc2d62f34500bb74f6c67ddf6ff883f1f462330d`。
- GitHub Actions：`49559389225`；[查看精确提交验收](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49559389225)。
- Release build：成功，0 warnings，0 errors。
- 自动化测试：220 passed，0 failed，0 skipped。
- 详细报告：[PHASE_1_ACCEPTANCE_REPORT.md](PHASE_1_ACCEPTANCE_REPORT.md)。

### 阶段 1 范围边界
阶段 1 验收对象是独立于模拟器的确定性 ATC Core 和逻辑管制工作流。它不代表真实 TTS/STT、UI 按键/PTT、COM 电台 I/O、MSFS SimConnect、全国机场/频率网络或完整桌面产品已经完成。详见正式验收报告。


## 阶段 2 — 全国 MSFS 机场映射与原创空管网络

**当前安排**　工程阶段 2 的机场实测、正式频率和席位配置仍待核验。V2 阶段三按依赖推进，详见[当前阶段规则](PHASE_GATES.md)。

- [ ] 将 270 条候选机场记录映射到 MSFS 2024 默认/已安装受支持第三方机场设施或场景标识。
- [ ] 对每座机场记录场景来源、识别状态和可用性；无匹配时明确标记，不猜测。
- [ ] 从 MSFS 场景/受支持接口读取可用的跑道、滑行道、机坪、停机位和廊桥几何；逐项记录能力。
- [ ] 建立项目自己的机场席位 DEL/GND/TWR/DEP/APP/APRON。
- [ ] 自行设计城市终端管制节点、ACC 扇区和覆盖/交接关系；不要求真实行政区划来源。
- [ ] 由项目原创编写全部模拟频率，不参考、复制或导入真实频率，也不读取 MSFS 机场频率字段。
- [ ] 建立机场、终端和 ACC 之间的原创交接路线。
- [ ] 完成机场/席位/频率/交接关系校验和覆盖率仪表板。

数据边界：现有 270 条机场记录是候选覆盖索引；MSFS 安装内的设施/场景才是运行时机场来源。旧 88/270 城市来源与实际行政所在地研究已归档，不计入当前阶段进度，也不再继续采集。

### V2 Stage 1 既有离线工作记录（2026-12-16）
- 🔄 AIRMAP-002：修正 SimConnect 机场自动核验规则。官方 SDK 的 `REGION` 是 ICAO 区域标识，`COUNTRY` 是独立国家字段；旧版 `Region=CN` 条件不正确。
- ☐ AIRMAP-001：在 Windows/MSFS 2024 上完成官方 SDK 原生编译和全球设施清单/270 机场详情实测。
- 🔄 AIRMAP-003：已加入本机包目录/manifest/layout 盘点、机场 ICAO 候选提取和设施/地景人工审核 CLI；仍需 Windows/MSFS 实测、VFS 挂载确认及可视地景人工验收。
- ☐ AIRMAP-004：导入真实扫描证据，完成 270 条机场设施身份与几何覆盖报告。
- 当前实机数据仍为 0/270；自动匹配程序、CI 或基线报告不计作机场已映射。

## 阶段 3 — 豆包语音与 AI 对话（按依赖推进，实机验收后置）
- [ ] 豆包 STT API、安全密钥管理和普通话识别。
- [ ] 豆包 TTS API、音色 ID 获取、试听和席位音色分配。
- [ ] 将阶段 1 的复诵文本分发接入真实语音播放。
- [ ] 全局音频队列、优先级、中断/恢复和防抢播。
- [ ] AI 自然语言理解与结构化候选意图。
- [ ] 确定性规则引擎继续拥有许可决策权。

## 阶段 4 — MSFS 2024 SimConnect Bridge（按依赖推进，实机验收后置）

当前仓库已有 `sdk/` 下的 Windows x64 native bridge 原型，包含机场全局设施枚举和单机场几何读取代码；它尚未通过官方 SDK Windows 编译和 MSFS 实机兼容性验收，不能打勾或视为集成完成。
- [ ] 独立 Windows Bridge 进程、连接、断线重连和消息泵。
- [ ] 读取飞机位置、高度、速度、航向、地面状态和飞行阶段数据。
- [ ] 读取 COM active/standby。
- [ ] 自动写入备用频率、激活并核验活动频率。
- [ ] 监测驾驶舱手动调谐。
- [ ] 通过真实 MSFS 2024 实机测试验证接口。
- [ ] 机模能力检测和安全降级。

## 阶段 5 — 雷达、交通、机场地图和滑行引导（按依赖推进，实机验收后置）

🔄 [MOD-09 / R05.03](DEVELOPMENT_STATUS.md#r0503-live) 已处理带机场参数的实时设施重读和慢输出隔离。地图、路线及箭头仍待开发。
- [ ] 自机、AI 交通和可可靠读取的多人交通目标。
- [ ] 实时雷达位置、航迹、飞行条和冲突监测。
- [ ] 全程雷达引导：航向、高度、速度和进近排序。
- [ ] 语音引导和可选自动驾驶联动，飞行员随时接管。
- [ ] 独立机场地图与 MSFS 内地面绿色箭头/HUD 同步显示。
- [ ] 默认/第三方机场滑行道、跑道、机坪、廊桥和远机位适配。

## 阶段 6 — 副驾驶、航司、客舱、天气和飞行分析（按依赖推进，实机验收后置）
- [ ] 国内航司呼号、中文/英文读法。
- [ ] 副驾驶自动/手动检查单和 V1/V2/VR、抬轮、起落架、襟翼播报。
- [ ] 机长自动/手动广播。
- [ ] 普通话/英语客舱广播及送餐播报。
- [ ] 目的地城市风光介绍：乘务长在进近前播报一次。
- [ ] 游戏机场 QNH、风速风向和 ATIS。
- [ ] 航班数据记录、回放和着陆分析。

## 阶段 7 — 产品 UI、账号和正式发布（按依赖推进，实机验收后置）
- [ ] 主界面、雷达、地图、无线电、航班计划和设置 UI。
- [ ] 一键诊断和可导出的诊断报告。
- [ ] 手机号/邮箱注册登录和密码恢复。
- [ ] 国内可访问的后端服务和数据保护。
- [ ] 家用电脑/网吧电脑统一 Windows 安装程序。
- [ ] 更新机制、兼容性矩阵、最终验收和正式发布。

## 实机依赖与发布限制
- 当前开发环境没有 .NET SDK；以 GitHub Actions 的 Release 构建和自动测试为验收依据。
- MSFS 实际联调、COM 电台 I/O 和 Windows 安装包必须在 Windows/MSFS 2024 环境完成，不能仅凭 Core 测试宣称通过。


AIRMAP-003 的本机包盘点脚本会随全国扫描生成 JSON/Markdown 证据，但不会将包目录存在直接视为可视地景已安装。


- ☑️ AIRMAP-003 package inventory code: committed and CI-tested (run #49700837211). The full AIRMAP-003 gate remains 🔄 until real Windows/MSFS package inventory, VFS mount and visible-scene checks are completed.


- ☑️ 人工审核 CLI：review-facility / review-scene 已实现并通过 CI #49701426901 的端到端命令测试。实际机场审核仍需真实扫描证据。

- ☑️ 扫描启动流程：scan-airports.ps1 可在缺少 Bridge 时自动调用 build.ps1，并支持显式 SDK 路径；原生编译和实机扫描仍待 Windows 验证。

- ☑️ 扫描脚本自动构建入口和人工审核 CLI 已通过托管 CI；仍需在 Windows/MSFS 2024 实际运行，不能把 CI 结果计作 270 个机场已映射。

- ☑️ 无精确名称候选人工映射：search-facilities + review-facility --scan 已实现，要求完整扫描和证据摘要一致；CI #49703362221 通过。真实机场映射仍需实机数据。

- ☑️ 地景包类型细分：区分核心机场/通用地景、机场服务、第三方机场包及区域地景；CI #49704331196 通过 fixture 测试。实机安装状态仍待验证。


## 2026-12-16 · 阶段一机场扫描

☑️ AIRMAP-001-O1　[65a2a71](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/65a2a716533e911e1aafee81ff5b885371f810b7) 的 [Windows 和 Ubuntu 扫描回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49719852146) 各通过 15 个场景，含损坏、丢包、非零退出、重试、旧记录隔离及断点恢复。原清单与有效片段合并后可复现。[.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49719852243) 两次 Release 构建均为 0 警告、0 错误，286 项全部通过。仅验收测试进程驱动的离线流程。

- ☑️ AIRMAP-001-O2　[44bc6da](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/44bc6da01e7afb57ba4a6b65d7896b4339fd4b46) 的 [扫描与协议回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720236625) 已通过。Windows 和 Ubuntu 各通过 16 个扫描场景及独立测试目录中文匹配，MSVC x64 与 Linux g++ 通过 wire_test.cpp。此前中文样例改名后损坏用例未真正修改测试文件，已纠正并增加断言。[.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720236684) 287/287，构建 0 警告、0 错误。只验证离线读取器与导入链路，未编译官方 SDK Bridge。
- ☑️ AIRMAP-003-O2　[49d7b74](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/49d7b7486cf61c874824c475651e8ecf8d71f3fb) 通过 [Windows 与 Ubuntu 离线回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720435899) 和 [.NET 287/287](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720435913)。盘点能区分完整、部分、空目录、不可用，能识别缺失及损坏清单，避免误取服务包名称中的 LIFE。两平台各通过 16 个模拟扫描场景，未连接真实 MSFS。
