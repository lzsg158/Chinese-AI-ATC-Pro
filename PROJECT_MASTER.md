# Chinese AI ATC Pro — Project Master

## Product identity
- Product: Chinese AI ATC Pro
- Target simulator: Microsoft Flight Simulator 2024 (MSFS 2024)
- Primary language: Simplified Chinese; deterministic English radio replies and readback/correction text are supported in Core and the development Host (voice, full UI and live validation remain pending).
- Product form: one Windows desktop application with an external SimConnect Bridge; an in-simulator panel is optional and later-stage.
- Canonical repository: https://github.com/lzsg158/Chinese-AI-ATC-Pro
- Canonical branch: main only. Do not create branches or replacement repositories.

## 当前维护 · 2027-01-01

- 开源移植七组可直接整合范围见 [开源移植总报告](docs/OPEN_SOURCE_PORTING_REPORT.md)。v0.1.182 CI 已成功，新适配候选跑道/等待点与实时箭头待本批 CI；不计游戏验收。

- 第五批 StormATC MIT 地面定位和滑行进度算法已适配至 2D 地图及 LocalTC 候选；同航班与新鲜地面遥测关联，提示不代表许可。上一版 v0.1.181 已发布，本批待 CI；未增加游戏验收计数。

- 用户要求优先复用成熟开源代码、不要求当前取得电脑；EFB 地形模块保留且暂停扩展。先核对源码/许可证与原调用链，再适配到现有 C# / Bridge。第四批 LocalTC 滑行几何候选接入 2D 地面图，与正式许可严格隔离；代码/CI 与实机分别统计。

## 当前维护 · 2026-12-31
- 本轮用户确认采用开源复用 A 方案（AGPL 条件）：实时机场识别不依赖历史映射账本，三个地图入口共享按需设施缓存。详见 `THIRD_PARTY_NOTICES.md`、`docs/HANDOFF.md` 最新节；新增测试与本次 CI 待验，实机进度不变。
- 用户要求系统复审 Muse 开发成果，范围覆盖最近 PC-01..22、产品 UI、运行时联动与打包。详见 [Muse 开发成果复审与修补记录](docs/MUSE_DEVELOPMENT_AUDIT.md)。只使用 main；已验证的 0.1.161 保留，修补批次需 CI 全量通过后发布；不提前增加实机验收项。
- 已发现并修补地图三入口联动、窗口错误边界和诊断、旧遥测误标为新鲜、最近着陆分析前台入口、授权配置异常降级及语音状态描述。真实 MSFS、云端语音、真实自动调谐、各机模和旧版升级仍需对应实际证据。

## 当前进度 · 2026-12-30

2-18 飞行计划统一入口（SimBrief 用户名读取 / 手动输入）已合入，代码 `e3e32eb`/`d00a6e6`，文档 `e34f788`，CI #114 双作业 success；离线重做 2-13/2-14/2-15 已完成，2-16 研究阻塞，2-17 已取消。**PC-22（飞行计划统一入口）** 已于 2026-12-30 经用户实测确认通过：PC-03（无线电读取、手调识别与调谐回读）同日经 A321 与 737 MAX 8 实测通过；PC-04（ZBAA 默认地景设施读取与抽样目视对照）同日通过；电脑验证 22 项，当前 **6/22 已验证、2 项当前可开始**（PC-01、PC-20），完整产品验收仍为 0/44。开发统计不变：44 模块 17/26/1/0，140 追踪项 71/67/1/1；PC-22 的真实 SimBrief 用户名读取与对应 Windows UI 已通过；导航身份、其他 Windows UI、完整 MSFS/COM 自动流程、音频/云/安装仍按各自电脑验证项处理。

## 当前进度 · 2026-12-29（晚间）

2-11 已合入：离线 MSFS .pln（AceXML）解析器与四源飞行计划确认窗口导入入口，缺字段/坏坐标只报问题不补造，仍不连接 SimConnect 或验证导航数据库身份。最新代码 `3037fad`；Linux Core 1741/1741、Host.Core 461/461、Windows WPF 0 警告 0 错误；CI 运行 `52462855939` 双作业 success。统计不变：44 模块 17/26/1/0，140 追踪项 71/67/1/1，电脑验证 3/21，完整验收 0/44。后续离线：FMS/.flt 导入、2D/3D 地图等；真实 TTS/音频、MSFS、COM、云端与安装仍需电脑验证。

## 当前进度 · 2026-12-29

2-10 离线广播范围已合入：全国候机楼/登机广播（开始登机、催促登机、到达）与 ATIS 共享语音输出终态；2-9 全国 270 机场目的地介绍、2-8 可选自动推出、2-7 广播文稿、2-6 语音/复诵闭环、2-5 V2 电台生产适配、2-4 V2 移交、2-3 许可运行时均已提交。最新代码 `7c5e9bb`；Linux Core 1736/1736、Host.Core 460/460、Windows WPF 0 警告 0 错误，CI 运行 `52452775326` 双作业 success。统计：44 模块 17/26/1/0，140 追踪项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44。真实 TTS/音频、候机楼硬件、COM、MSFS 2024、账号云服务与 Windows 安装环境仍待电脑验证。详见 [最新交接](docs/HANDOFF.md#latest)。

## 历史进度 · 2026-12-28

2-2 核心安全复审修复中，2-3 暂停。用户授权 main 单分支自行修复和提交；最新代码 `9702a73`；CI #85 Linux/Windows 均 success，Linux Core 1685/1685、Host.Core 374/374、Python 11/11；Windows Host.Core 374/374、WPF 0 警告 0 错误、官方 SDK Bridge 编译链接及打包通过（LIVE_MSFS_VALIDATION=NOT_RUN）；CI #83 Linux/Windows 双作业均通过（Core 1682/1682、Host.Core 365/365、Python 11/11）；CI #84 Linux/Windows 均 success，Linux Core 1685/1685、Host.Core 365/365、Python 11/11，Windows WPF 0 警告 0 错误、Host.Core 365/365、定向回归通过、官方 SDK Bridge 编译链接及打包成功（LIVE_MSFS_VALIDATION=NOT_RUN）。V2 已授权当前移交话术固定为即时联系，避免已进入目标飞行阶段后仍输出条件式移交。P0-01 已补可信审批消费接口及 Host 当前注册会话调用链，生产指令/证据/授权源尚未接；P0-02/P1-09 已补离线绑定，2-3 仍暂停。R01.04 已修复呼号变化清理及待复诵身份绑定，仍为 🔄；许可话术授权新增审计事件，不代表实际播报或执行；44 模块 17/26/1/0，140 追踪项 71/67/1/1，电脑验证 3/20，完整产品验收 0/44。详见 [最新交接](docs/HANDOFF.md#latest)。以下保留历史进度快照。

## 历史进度 · 2026-12-26

2026-12-22，用户授权在等待实机报告期间先推进 MOD-01 / R01.04 多机会话管理。Core 新增 `AtcSessionManager`：按宿主稳定飞行/航空器键隔离会话，显式键路由为权威路径，按呼号路由只接受唯一匹配；同呼号多机、呼号冲突或不匹配时不修改任何会话，可选事件 ID 在单个管理器内提供有界内存去重。该能力已通过 Host 会话工作区接入 WPF 开发预览；预览现有实验性 Bridge 接入，可读取可选的本机呼号与进程内 flightSequence，并创建或隔离 sim:user 会话。Bridge 另已为交通目标提供带缺席清理规则的进程内 trafficToken；Host 已允许操作员从完整交通快照显式建立交通会话，并按完整快照清理缺席目标，但尚未自动准入或完成实机验证；去重不持久化，R01.04 复选框保持 🔄。R01.10 的 Bridge 报告复核工具也已补强暂停、恢复与代次证据检查，但真实 MSFS 2024 连接、CommBus、Coherent METAR 和实机放行证据仍待验证。正式产品统计不变。

用户确认 V2 阶段三继续按原清单推进，技术复杂性由项目后台处理。用户另确认按清单继续离线开发，优先处理不依赖 Windows/MSFS 2024 或外部服务凭据的部分。MOD-01 / R01.09 Core 已增加本地 JSONL 持久化、通话/复诵查询、搜索和导出，WPF Host 已接入本地历史窗口、通话搜索与整会话导出（开发预览，未做桌面运行验收）；R01.01 已增加可配置中文/English 确定性管制回复、复诵和纠错文本，并由 WPF Host 全局通话语言选择器切换；V18 已增加复诵播报开始/完成/失败/取消状态机、独立 playbackId、持久化事件和 schemaVersion 3；R01.03 已增加 10 家中文航司别名识别与英文航路边界；MOD-20 已建立 54 家国内公共运输航司的 ICAO/IATA 与中英文无线电呼号目录（含可核对的英文别名、来源和 IATA 同码冲突查询），支持中文全称/简称、英文无线电呼号、ICAO 前缀识别及中英文数字/尾字母读法，IATA 不作为语音呼号；Global Audio Manager 已建立全角色共享队列、按优先级排序与过期丢弃，并通过 GlobalAudioManager 管理按逻辑输出通道的活动播报、同通道停止确认式严格优先级抢占、手动暂停/恢复和内存终态历史，并建立分角色音频配置，WPF Host 已有配置窗口、本地保存、中英文分支音色及逻辑输出通道配置（尚未实现授权音色、角色到物理输出通道配置、片段恢复或实际 TTS 接入）；MOD-01 / R01.10 已加入 fail-closed 确定性安全许可审核门、AtcSession 接线、持久化审核事件、决策时刻证据新鲜度校验，以及 Bridge 原始环境天气观测采集与 Host 接收。2026-12-23，Host 增加覆盖面板，分别显示正式频率计划覆盖和机场设施映射覆盖；270 机场已实现 APRON/GND 并席和六逻辑席位/五通信组；MOD-05 已建立七类席位项目原创中文专业用语库并完成开发验收；R17.04 已合入基于正式计划 0.4.0 的离线逐段路线解析子范围（调用方提供 ACC 责任席），Host 已增加航线区调预览，允许操作员提供路线和逐段 ACC 责任席并离线查看航段、频率、交接与问题；R01.03 已加入报告航向与复合飞行参数识别（报告不替代许可）；R15.01 已建立离线航班自动记录 Core 基础并接入 Host 自动采集（回放、着陆分析与云备份仍未完成）；V01 已增加 AI 候选意图 Core 安全边界、供应商接口、会话异步路径和审核事件（真实模型、语音和界面尚未接入）；R14.04 已增加离线 ATIS 播放编排（真实音频/语音与 Host 入口待接入）；R15.03/R15.04 已增加离线只读回放核心，并接入 Host 只读航班回放窗口（真实记录接入待做）；用户确认把清单拆成“开发完成”和“电脑操作验证任务”两轨，避免把已开发但待实机验证的功能显示成未完成；电脑验证任务单列为 docs/PC_VERIFICATION.md。同日，用户明确要求机场频率也要写入；正式计划 0.4.0 使用 schema v2，270 个机场、1620 个逻辑席位（1350 个通信组，APRON 与 GND 合并）、1617 个有效频率和 2964 条交接路线，机场以 `airportRecordId` 为项目键，模拟器标识可选，MSFS 设施绑定继续由独立账本核验（仍为 0/270）。该数据完整性不代表 Host/COM 或实机验收。Host 覆盖面板现已可显示 270/270 机场、1620 个逻辑席位、1350 个通信组、1350/1350 标准席位、1617 个有效频率和机场设施映射 0/270 的真实状态。2026-12-18，官方 MSFS 2024 SDK Windows x64/MSVC Bridge 原生编译与链接已在 CircleCI Windows Acceptance 通过（验证提交 `06727c7a8245ce327d49ff181f2e4723ee107086`；源代码修复提交 `34420b4b1eb6a4162b409b6a63aa1c13e460a150`）；构建脚本确认 `ChineseAiAtcBridge.exe` 存在并计算 SHA-256。Linux SDK、Linux .NET、Windows Acceptance 三项均通过。真实 MSFS 2024 SimConnect 连接、CommBus 实际收发、Coherent METAR provider 参数/返回及实机遥测仍待验证。周边交通、跑道和天气目前的离线观测/投影不等于生产放行证据；生产可信证据提供器、完整 Windows Host/UI 仍待完成。[最新交接](docs/HANDOFF.md)记录精确验收边界。[阶段二技术设计](docs/STAGE_2_REVIEW.md)继续作为内部设计参考。未实测的能力和外部服务不视为已验收。R15.05–R15.07 已增加离线着陆分析核心（多次接地、弹跳/复飞/再次着陆、指标与缺测来源/单位、跑道坐标和分层规则评分）及 Host 只读着陆分析窗口（请求 JSON；样本为空时可从本机航班记录读取；不接 MSFS/COM 或真实机型规则数据）。Host 已增加手动计划草稿窗口，复用 Core 的未解析草稿和整版差异确认，并支持航点级插入/替换/删除/移动（不导航解析、不激活、不连接 MSFS/COM）。Host 已增加航班记录归档窗口，读取本地 JSONL 并支持查询、单航班导出和需确认的保留清理（不连接 MSFS/COM，可选云备份未实现）。MOD-38 / R04.10 已增加外部真实航班只读接口、独立 Host 显示窗口与空态/分离测试（真实外部来源未接，R16.04 和 MOD-38 仍为 🔄）；该车道不创建 ATC 会话、不改频率或飞行状态。MOD-40 / R16.10 已记录腾讯云与阿里云国内短信公开套餐/阶梯单价、免费额度条件、限制和来源，并以 JSON 数据与校验器保留抓取日期和未核实资格；R16.12 已建立云特性可用性边界，账号、短信、云备份和语音合成故障不关闭本地基础管制（真实云账号/短信/云备份与 Windows 实机未验）；MOD-39 / R16.09 已建立离线账号服务与客户端最小会话边界（手机/邮箱注册、验证、登录、找回、退出和账号数据隔离）；真实短信/邮件/云账号与 Windows 实机未验；R01.01 英文输出闭包与 R01.03 口语数字/单位参数识别、Host 最近报文识别字段展示已合入，并在 Windows CI 通过后转为 ☑️。R01.04 已增加 Host 飞行阶段转换入口（Core 管理器/Host 工作区/WPF 操作）和事件 ID 持久去重（仅会话 ID 与消息哈希；失败降级内存）；仍未接 Bridge 自动遥测、自动交通准入、跨进程身份或实机验收，模块和追踪项勾选不变。R01.09 已按原清单进入 ☑️：通话历史、复诵历史和事件日志已实现，Host 已接入日期筛选、保留清理和活动会话保护；静态加密、云备份和历史会话恢复不属本项原清单验收范围。R06.04/R16.01 已增加离线航线地图层与进度状态机（计划线、实际轨迹、自机位置与已核实进度分层；按计划版本和航点序号匹配、不跳重复同名航点；位置失效停更并标注），Host 增加只读“航线地图...”窗口并从 Bridge 遥测记录实际轨迹；真实 MSFS 导航/遥测接入与 Windows 地图人工操作仍属电脑验证。V41 已增加只读无线电面板与 PTT/复诵/转频快捷键冲突检查（Host 面板读取 Bridge 频率遥测与当前会话，缺测/过期标注，冲突保存前拒绝；真实 COM/音频、全局快捷键与 Windows 实机未验）。R16.05 已增加 Host 顶部固定仪表板（连接、当前席位、收发/转频、电台与接管状态，缺测显式标注、问题去重）与“功能页”窗口（计划与导航、机场与雷达、机组与客舱、语音、记录与回放、账户与更新、诊断七个入口，动作路由到现有桌面窗口，未接入部分标注部分可用）；真实 COM/音频、全局快捷键与 Windows 实机未验。R17.04 已增加 Host 离线放行/改航状态协调器与航线预览窗口“放行 / 改航”页（按会话键用审核包原字节 SHA-256 与完整路线激活、改航或取消，不接 COM/AtcSession，不生成许可或转频；真实飞行计划接入与实机仍未验，MOD-04/R17.04 保持 🔄）。MOD-09 / R05.01 已增加离线独立机场地图：`HostAirportMapWorkspace` 以严格 JSON 读取操作员选择的地图请求并调用 `AirportMapService`（主机 UTC 或显式 UTC 评估时间，可信来源/机场绑定/30 秒新鲜度/完整集合校验，降级要素不编造坐标），WPF `AirportMapWindow` 与主窗口“机场地图...”入口按东向/北向 mm 绘制可靠点要素并提供图层开关、要素与问题清单；不连接 MSFS/COM，真实设施数据与实机未验。MOD-43 / R16.08 已增加离线安全退出服务（会话标记、网吧模式凭据与会话文件清理、异常退出下次启动恢复，保留非敏感偏好；真实 Windows/网吧环境未验）。R03.03 已增加离线驾驶舱手调检测器（比较同一 COM 连续观测；未匹配调用方预期频率的变化判为手调，缺测重置基线、过期观测忽略；Host 无线电面板显示手调提示，不调谐电台、不改会话；真实 COM 读写、实机手调与自动流程撤权仍待 LIVE-01/02 验证）。MOD-01 / R01.10 已增加 Host 离线许可审核预览（操作员选择请求 JSON 并显式提供证据，缺省 policy 不信任观测；经真实安全审核门返回可提交管制员复核/拒绝与证据快照，不接 MSFS/COM、不发出许可；生产证据来源与实机未验）。MOD-06 / R04.01 已增加 Host 离线自机飞行条（`HostOwnshipStripWorkspace` 将最新 Bridge 遥测映射为 `OwnshipObservation` 并复用 Core 组装器，航线地图窗口显示飞行条、缺测与问题；只读，不接 MSFS/COM）。MOD-21 / R09.01 已增加检查单机模联动：操作员显式把 Bridge 机模标题绑定到 4 类检查单模板，身份变化/失效时清空确认并回到航前，无联动或缺失身份时保留人工选择并等待确认；不根据标题猜测类别或沿用旧机模，真实机模探测、专属程序内容与真实音频待验证。R17.04 已增加离线 SimBrief OFP 航路规范化（`SimBriefRoutePlanBuilder` 将已接受计划规范化为 `RoutePlan` 与航点声明，重复同名航点编号、限制 token 精确绑定航段、未展开程序与坐标缺测显式报告，断链/自环/非法输入 fail-closed；不验证导航身份、不接真实计划/COM；MOD-04/R17.04 保持 🔄）。V19 已把复诵与转频的独立配置和六种组合离线状态机/设置/界面补齐回归并通过 CI（真实 COM 调谐、系统级触发与实机组合仍待 PC-06/LIVE-01；MOD-19 保持 ⚠️，V19 置 ☑️ 离线范围）。R17.04 已增加从当前会话已确认 SimBrief/OFP 计划形成路线并激活离线放行状态的 Host 入口（操作员提供机场项目编号/导航版本/离进近席位与审核包，导航身份未验证，不驱动 COM/MSFS；R17.04/MOD-04 保持 🔄）。2026-12-26 离线批次：Host 增加 Bridge TUNE 活动频率客户端的离线协议验证（无界面/真实 COM）、完整/部分交通快照展示与来源/样本年龄/未知 AI 分类、多人能力模型与状态展示；新增 Host 离线账户窗口、OpenAI 兼容 HTTP AI 候选提供方（仅候选，密钥仅环境变量、失败回退离线规则）、豆包 v3 协议帧与 STT/TTS 客户端（真实授权/音频待验）、可选同步目录云备份（Host 窗口、保留份数、恢复，不接云 API）、单 Windows 安装脚本（Inno Setup 单个 Setup.exe、环境检测、更新清单检查、卸载清理；未在 Windows 构建/实测）。V01、R16.02、R16.03、R04.03、R15.08 置 ☑️（离线范围），MOD-32/MOD-37 转 ☑️，MOD-36/MOD-42 转 🔄，R04.02 仍 🔄；统计 44 模块 ☑️17/🔄26/⚠️1/☐0，140 追踪项 ☑️72/🔄66/⚠️1/☐1，电脑验证 0/20（新增 PC-20），完整产品验收 0/44。MOD-08 / R04.09 已增加 Host 飞行员接管入口：`HostPilotTakeoverFactory.CreateDefault` 把语音雷达引导、自动驾驶联动、进近排序、进近引导、跑道冲突五个协调器接入统一接管，主窗口提供接管/解除按钮并写入日志与仪表板（离线；真实 MSFS 自动驾驶/语音与实机接管待验）。MOD-19 / R03.02 已增加无线电面板手动调谐入口：操作员显式点击后用 Bridge TUNE 请求调谐，Host 只构造并校验预期/目标频率请求，结果以 Bridge radioResult 为准（离线；真实 COM、全局快捷键与实机待验）。MOD-30 / R14.04 已增加 Host 离线 ATIS 播放入口：操作员载入快照 JSON 生成或沿用版次并查看中英文文本，手动/自动播报请求进入共享音频队列，默认适配器如实报告未真实播放（真实 TTS/音频、语音请求与实机待验）。MOD-06/07/08/10 已增加 Host 自动化联动控制台：共享统一接管与各自动化协调器实例，以严格 JSON 载荷离线调用联动开关/手动操纵、联动评估、语音引导、进近排序、进近引导、手动复飞、跑道冲突与滑行引导，来源一律按操作员确认，不连接真实系统；真实数据、音频、自动驾驶与实机待验。MOD-40 已增加离线云提供方适配层：从公开评估清单构造只读提供方目录，按已声明能力/地域/套餐/账号资格给出选择评估与仅预览的迁移计划，未核实项 fail-closed，不调用云 API。方案 A、方案 B 及原五项验收规则不变。同一日，Bridge 原生可执行文件正式更名 `ChineseAiAtcBridge.exe`（SimConnect 应用名 `Chinese AI ATC Pro Bridge`），全部有效代码/脚本/CI/当前指南引用同步，旧名仅留历史记录；协议未变，本地 Core 1598/1598、Host.Core 345/345，提交 `d7dc426` 的 Linux/Windows CI 均通过。 2026-12-26 电脑验证：PC-19 覆盖面板通过（270/270 机场、1350/1350 标准席位、1620 逻辑席位、1350 通信组、267 城市、267 ACC、1617 有效频率、2964 路线，0 错误/警告，映射 0/270；证据 `C:\\PC-evidence\\PC-19-20261226\\`），电脑验证 1/20；PC-15 首次未通过（F1–F6：主界面操作按钮裁切无滚动条、功能页摘要与入口/账户接入不一致、快捷键冲突失败分析未刷新且错误带参数名、关闭作用域窗口清空会话选择、记录空态文案），修复提交 `5144e4a`（MainWindow 左栏滚动布局、MainDashboardService 摘要对齐、HostRadioPanelWorkspace 错误消息、RadioPanelWindow 保留失败输入分析、RefreshWorkspaceKeepingSelection、FlightRecordWindow 空态、detect-environment.ps1 BOM；新增 Host.Core 测试；本地 Host.Core 346/346、Core 1598/1598、WPF 0 警告 0 错误）；同日 PC-15 以 main `820b8115`（含 `5144e4a`）复测通过（Host 构建 0 警告 0 错误、Host.Core 346/346、Core 1597 通过 + 1 Linux-only 跳过；F1–F5 全通过，F6 空 `flights` 目录 0 条说明、全新无目录 1 条 `SOURCE_DIRECTORY_MISSING` 诚实说明；证据 `C:\PC-evidence\PC-15-20261226-retest\`）。电脑验证更新为 2/20（PC-19、PC-15）；产品验收仍 0/44。

既有工程成果保留。ARCH-203-W01 至 W04 已通过离线验收，涵盖电台写入隔离、离线会话、连续区调交接及目标席回应核验。ARCH-204-W01 已通过席位与有向连接健康事件的离线验收；ARCH-204 保留官方签名与撤销快照的离线验证基础，不包含本地管理员二次确认，也不另立独立任务。备用转频尚未启用。本次范围校正提交 [7cc1b6e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7cc1b6e6b907952fb38aa5b304df3b729ab59087) 的 [CI 49843320208](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49843320208) 已通过（Ubuntu 476/476、Windows 定向 104/104，构建 0 警告/错误）。阶段一实机验收后置，未决架构事项继续评审。项目正式发布前必须完成全部实机验证。最新任务见 [HANDOFF.md](docs/HANDOFF.md)。

2026-12-26 PC-02 首次电脑验证未通过（Bridge `callsign` 恒为 `null`，`sim:user` 未创建），修复提交 `eaf5b12` 将可选 `ATC ID` 并入每秒用户遥测定义并保留独立请求兜底；CI 运行 51974766572 Linux/Windows 均 success。2026-12-27 PC-02 第二次电脑验证仍未通过：呼号 `ASXGS` 与首次 `sim:user` 创建已修复，但重连、重载飞行（`flightSequence` 1→2）及重启 Bridge 后复用旧 SessionId，历史 `Degraded / SEQUENCE_MISMATCH`；修复提交 `3068880` 在 `HostFlightAutomationCoordinator.ObserveUserTelemetry` 删除自动 `RecoverSession`，始终创建新 `sim:user` 会话（手动 `RecoverSession` 保留为显式路径），本地 Host.Core 347/347、WPF Host Release 0 警告 0 错误，CI 运行 51977473454 Linux/Windows 均 success。2026-12-27 PC-02 第三次电脑验证通过：用 main `3068880` 重新构建并 self-contained 发布的 Host 与 CI 51974766572 的 Bridge 复测，呼号始终 `ASXGS`，首次连接、断开重连、重载飞行（`flightSequence` 1→2）、重启 Bridge（新 PID，`flightSequence` 重置 1）四阶段 `sim:user` SessionId 全部新建且历史存储均为 `Healthy`、无 `SEQUENCE_MISMATCH`（证据为用户上传的 `summary(4).md`、5 张截图与 `state-*.txt`）；电脑验证更新为 3/20（PC-19、PC-15、PC-02），完整产品验收仍 0/44。

2026-12-27 最新：MOD-39 Host 账户窗口按用户提供的深蓝图塔台设计重做为无边框背景图界面（登录/注册/找回密码三态、账号文件持久化、用户名找回密码、Windows DPAPI 记住登录；核心账号逻辑未改；WPF Host Release 0 警告 0 错误，账户测试 10/10，提交 23e69dc、fe53811，CI [52041371012](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52041371012) 结果 Linux acceptance、Windows acceptance 均 success）。电脑验证仍为 3/20，完整产品验收 0/44。

## Mission
Build a Chinese-language AI air traffic control companion for MSFS 2024. The deterministic ATC core owns operational validation. AI may interpret natural language and help phrase messages, but must never bypass safety checks or fabricate simulator data.

## Architecture baseline
Use the existing modular architecture:
1. ATC Core: deterministic parsing, session state, clearance validation and phraseology.
2. MSFS SimConnect Bridge: isolated Windows process for simulator data and radio interaction.
3. ATC Host: desktop UI, orchestration, local data, voice pipeline and logs.
4. Voice services: replaceable STT/TTS adapters and one global audio scheduler.
5. Data catalogues: mainland transport airport identities and project-authored fictional frequencies.

See docs/ARCHITECTURE.md for the architecture draft and docs/ROADMAP.md for the milestone sequence.

## Binding product decisions
- Airport coverage is mainland China civil transport airports only. The 2025-12-31 baseline target is 270 licensed transport airports; all 270 candidate identities are registered. Simulator matches remain unverified.
- All airport, terminal and ACC frequencies must be authored for this product. Do not copy or import real-world aviation frequencies.
- MSFS 2024 is the target. Android is a companion/preview environment, not the target for the Windows SimConnect runtime.
- Automatic and manual readback are required; retain configurable push-to-talk/key operation.
- Automatic and manual frequency transfer are required. A handoff is not complete until the actual COM active frequency is verified.
- Airport map and in-simulator guidance are both required: independent map, green ground arrows and HUD prompts.
- Support legacy and current navigation data where technically possible; missing data must trigger a safe degraded mode, not fabricated values.
- Radar guidance may be voice-led and linked to autopilot where supported, but the pilot can always take over.
- Copilot checklists support automatic and manual operation.
- Captain PA and cabin PA support automatic and manual modes; cabin language is Mandarin and English.
- Cabin catering supports automatic and manual operation.
- Destination city introduction is spoken by the purser, only once before approach; no automatic city-tour playback in other phases.
- All voice roles share Global Audio Manager. No overlapping audio on the same output channel.
- Live map shows all simulator traffic that can be reliably obtained, and reserves an adapter for external real-flight data. Clearly separate real-world data from simulator traffic.
- Provide one Windows installer for home and internet-cafe computers. Do not provide a second ZIP portable distribution.
- User accounts support both phone and email registration/login. Cloud provider and free-tier limits remain subject to validation.
- Development proceeds incrementally. A feature is complete only after implementation, tests, compatibility checks, documentation and a successful main-branch commit.
- 2026-12-23 user decision: the user currently has no suitable Windows test computer. Work that requires PC, MSFS 2024, real COM or real device verification is deferred as pending; offline tasks that do not need those conditions continue. PC verification will be handled together when the user later uses an internet café. Deferral never counts as verification or product completion.

## Development constraints
- Continue in this repository and on main only.
- Never create a new branch or repository.
- Preserve existing code and data unless a change is necessary and documented.
- Do not claim a feature is complete based on a mock UI or a successful compile alone.
- Do not claim MSFS integration works until it has been tested in a Windows MSFS 2024 environment.
- When simulator, aircraft or third-party interfaces are unavailable, expose capability status and degrade safely.
- Never store API secrets or user passwords in source control.

## Current state
The repository contains a .NET 8 ATC Core prototype, a console demo, an offline phone demo, architecture/roadmap documents, and a formal national frequency plan 0.4.0. The frequency plan now contains 270 airports, 1620 logical airport positions (1350 communication groups with APRON merged into GND), 267 ACC sectors, 1617 project-authored enabled frequencies and 2964 handoff routes. Frequency authoring uses project airport record IDs and does not wait for MSFS facility evidence; simulator binding remains a separate 0/270 ledger. It is not yet a complete MSFS-connected product.

See docs/DEVELOPMENT_STATUS.md and docs/HANDOFF.md for the live task state.

## Confirmed airport-data decision — Option A (2026-12-16; supersedes earlier mapping semantics)

The user explicitly selected **Option A**: use the airports and airport scenery available inside Microsoft Flight Simulator 2024 as the airport base; build the entire ATC world for this product independently.

- Use MSFS 2024 default scenery and installed, supported third-party airport scenery as the runtime source for airport availability, simulator airport identifiers and airport geometry where the supported interfaces expose it.
- The existing 270-record mainland transport-airport list remains a planning/candidate coverage index. It is not proof that all 270 airports are present in a user's installed MSFS content.
- Map candidate airport records to MSFS airport facility/scenery identifiers. If an airport or a geometry feature is unavailable, record the capability as unavailable/unmatched; never invent a match, coordinates, runway, taxiway or stand.
- Do **not** require or continue external research into primary service-city evidence, physical administrative-location evidence, scheduled-service status or real-world airport operating details. Those fields are not acceptance gates or runtime dependencies.
- Existing city-mapping fields and the separate real-world location research log are historical/legacy artifacts. Preserve them for traceability, but do not use them as the product's live airport mapping source or progress metric. Any schema cleanup must be designed later and must not silently discard history.
- The project independently authors all ATC-specific data and behavior: fictional frequencies, DEL/GND/APRON/TWR/DEP/APP positions, city terminal and ACC sectors, handoff routes, phraseology, controller logic and simulated traffic scenarios.
- Never import real-world aviation frequencies, procedures, controller handoff tables or live airline schedules. Do not read MSFS airport radio-frequency fields to populate the project's fictional frequency plan.
- The simulator remains the source for simulator state (aircraft position, in-sim weather and supported scenery/facility data). Missing simulator data must be shown as unavailable, not replaced with fabricated telemetry.
- The user V2 Stage 1 airport-mapping gate is now defined as mapping the 270 candidate airport records to MSFS 2024 airport facilities/scenery, with an explicit match/unavailable status and verified geometry capability where accessible. It no longer requires 270 primary-city or 270 physical-administrative-location citations.
- 2026-12-16 · Option B for scheduling supersedes the previous sequencing restriction. V2 Stage 2 technical design is active. Offline work may continue while live checks are pending. All deferred compatibility and simulator checks remain mandatory before release. See [phase gates](docs/PHASE_GATES.md).

## 2026-12-17 · R01.10 traffic observation and projection

The repository now has a bounded SimConnect nearby-aircraft observation path and a deterministic, explicit-policy traffic conflict projection layer. The projection returns its own TrafficProjectionStatus, not operational clearance status. It does not provide runway occupancy, airport-local weather, external-provider coverage or a positive clearance. R01.10 remains in progress; see docs/DEVELOPMENT_STATUS.md and docs/HANDOFF.md.

## 2026-12-17 · R01.10 runway occupancy observation

A first projection-only runway observation layer has been added on top of reviewed airport facility evidence and complete nearby-aircraft snapshots. It matches a runway end uniquely, validates runway geometry, checks on-ground/low-AGL aircraft and requires full runway-footprint coverage. Its negative state is not operational runway-clear evidence; ground vehicles and external traffic-provider coverage are not asserted. CI passed: .NET Core 626/626, Windows runway evaluator 19/19, and SDK portable Linux/Windows suites succeeded. Official SDK native compilation and live MSFS validation remain open. R01.10 remains in progress. See docs/DEVELOPMENT_STATUS.md and docs/HANDOFF.md.

## 2026-12-17 · R01.10 airport-local ambient weather observation

A first locality/freshness qualification layer now binds ambient weather samples to current reviewed airport evidence and same-sequence ground telemetry. It is explicitly an airport-proximate ambient observation only, not METAR/RVR/cloud base or operational weather clearance. MSFS 2024 ambient weather SimVars are calculated at the user aircraft position and legacy SimConnect weather observation functions are deprecated. CI passed on 9f4b94e9af90735326179272f056ddc5c2d8782b: .NET Core 645/645, Windows Host 20/20, airport ambient weather evaluator 18/18, and SDK portable Linux/Windows suites succeeded. Official SDK native compilation and live MSFS validation remain open. R01.10 remains in progress.

## 2026-12-17 · R01.10 METAR/SPECI parser

A source-independent METAR/SPECI parser now extracts wind, visibility, RVR, present weather, cloud layers/ceiling, temperature/dew point, altimeter and remarks while preserving unknown groups. It does not resolve report freshness or create operational weather status. MSFS Coherent METAR calls are a candidate source only; their listener documentation is WIP and runtime integration remains unverified. .NET CI passed on f4f9c9dc596bdf115752a4a100ceb6c9f4a29ed7: Core 669/669, Windows METAR parser 24/24, Host 20/20 and full Windows simulation-pilot job succeeded. SDK portable CI 49996203017 also passed on Linux and Windows/MSVC, including scanner recovery. R01.10 remains in progress.

## 2026-12-24 · CI 平台统一

- lin 确认 TeamCity 为唯一正式自动构建与验收平台。CircleCI 工作流在仓库配置中禁用（`when: false`），保留历史测试定义及共享 SDK 构建脚本，不删除测试、不降低 TeamCity 验收标准。历史 CircleCI 结果仅作历史记录。
- CircleCI 服务端项目连接未解除，可能仍产生空流水线或旧任务通知；已启动的任务不受本提交影响。TeamCity 最新提交验收结果需独立核实，不提前标记通过。

2026-12-27 MOD-39 R16.09 按用户要求取消手机号登录，统一为任意用户名（1–32 字符，去首尾空白、拒绝控制字符）注册：`OfflineAccountService` 对 Username 直接创建已核实账户并建立会话，`AccountClient.RegisterAsync` 注册成功即保存会话，验证码/找回请求分别返回 `AlreadyVerified`/不支持；Host 账户窗口改为“登录 / 注册”两态，移除渠道切换、验证码与找回密码页签，旧 Phone/Email 渠道保留在 Core 服务边界兼容适配器。新增 `UsernameRegistrationIsDirectAndAcceptsArbitraryNames` 测试；本地 Core 1599/1599、WPF Host Release 0 警告 0 错误；提交 `8a7587b`，GitHub Actions 运行 51984695494 的 Linux/Windows 作业均 success。开发统计与电脑验证计数不变。

2026-12-27 MOD-39 R16.09 按用户要求恢复找回密码并新增“记住用户名和密码（本机）”：`OfflineAccountService` 支持 `offline-accounts.json` 持久化账号（仅 PBKDF2 盐/哈希），Username 找回密码无需验证码且撤销该账号全部会话；`AccountWindow` 增加“找回密码”页签与记住登录选项，`AccountRememberStore` 用 Windows DPAPI 加密保存 `account-remember.json`。新增用户名找回/重启持久化测试；本地 Core 1600/1600、WPF Host Release 0 警告 0 错误；提交 `1536a23`，CI 运行 [51986957321](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51986957321) 的 Linux/Windows 作业 的 Linux/Windows 作业均 success。开发统计与电脑验证计数不变（3/20）。

2026-12-27 修复 PC-01 Bridge 机场清单解析：`InventoryProgress` 接受 36/40/41 字节行步长，`inventoryPacket` 按固定偏移读取 `Ident[9]/Region[3]/lat/lon/alt`，不再使用 `sizeof(SIMCONNECT_DATA_FACILITY_AIRPORT)`；新增 41/40 步长与字段偏移离线断言；5 个含中文 PowerShell 脚本补 UTF-8 BOM。提交 `27253a0`（CI 51988741570 两作业 success）、`ad2d21b`（CI 51989203673 两作业 success）。PC-01 首次电脑验证未通过（74 包全拒、`sdk_timeout`，未生成账本），已记录到 `docs/PC_VERIFICATION.md`；电脑验证仍 3/20，完整产品验收 0/44，开发统计不变。
 2026-12-27，Host 增加当前机场自动识别与项目原创数据自动加载：`HostCurrentAirportWorkspace` 仅使用已核验的 MSFS 设施映射与 5 海里/10 秒新鲜的本机遥测识别机场，歧义、过期、映射未审核或范围外都明确说明，不猜测；识别后按项目 `airportRecordId` 载入 6 类席位、城市 ACC 扇区和相关交接路线，不自动换席或改 COM。用户目录中的审核映射账本 `%LOCALAPPDATA%\ChineseAiAtcPro\msfs-airport-mapping.json` 可覆盖内置基线，校验失败会明确提示并回退（当前基线 0/270 已核验，因此实际识别仍待 PC-01 审核映射导入）。
2026-12-27 最新：Host 主控制台与登录窗口按用户提供的 Muse 设计稿（主界面.png/登录.png/背景.webp）重做：无边框深蓝控制台、左侧功能分组与搜索、管制台状态卡/通话记录/PTT/复诵 F9/转频 F10、登录塔台背景与玻璃卡片；原全部功能入口保留在工具抽屉；新增 `Assets/main-background.png` 并加入 csproj Resource；WPF Host Release 0 警告 0 错误，提交 `2b22fbb`，GitHub Actions 运行 [52051974339](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52051974339) 的 Linux acceptance（job `160944920137`）与 Windows acceptance（job `160944920456`）均 success。；电脑验证仍 3/20、完整产品验收 0/44，界面人工验收仍待 PC-15/PC-16。

- 2026-12-29：2-8 Host 可选自动推出（离线安全编排）完成并提交 `ab04ed9`；新增 Bridge `PUSHBACK` 协议/事件 140、Host `RequestPushbackAsync`、`HostAutoPushbackWorkspace`（默认关闭、安全门、一次尝试、遥测驱动完成）、已核验推出复诵记录与 `PushbackWindow`；本地 Core 1727、Host.Core 454、WPF 0 警告 0 错误、C++ 协议测试通过；CI 占位：GitHub Actions 运行 [52410423219](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52410423219) 的 Linux acceptance（job 162120824846）、Windows acceptance（job 162120824329）均 success。真实 MSFS/SimConnect 推出、COM 与真实语音未验，新增 PC-21，电脑验证 3/21，完整验收 0/44。
- 2026-12-29：2-9 全国机场目的地介绍完成并提交 `93c3545`；5 条精修文案 + 按已审核 MSFS 映射记录 ID 覆盖全国 270 条通用到港文案（不编造地标/英文译名），Host 解析器仅接受已核验映射；本地 Core 1731、Host.Core 456、WPF 0 警告 0 错误，CI：GitHub Actions 运行 [52428679790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52428679790) 的 Linux acceptance（job `162182432737`）、Windows acceptance（job `162182433311`）均 success。真实 TTS/音频与 MSFS 未验证，统计不变（17/26/1/0、71/67/1/1、PC 3/21、完整验收 0/44）。
- 2026-12-29：2-7 广播文案真实感重做（首版）完成并提交 `0cac680`；重写机长/客舱/餐食/目的地介绍文案并新增 3 项文案契约测试，Core 1726、Host.Core 447、WPF 0 警告 0 错误、Python 11/11；CI 占位符：GitHub Actions 运行 [52385578926](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52385578926) 的 Linux、Windows 作业均 success。仅离线文案，真实 TTS/音频与全国目的地覆盖未完成，统计不变。
