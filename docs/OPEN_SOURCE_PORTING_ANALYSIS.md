# 开源 ATC 项目移植功能分析（全量）

> 分析对象：`/tmp/port-src` 下 4 个上游仓库（LocalTC / WilcoATC / OpenFrequency / StormATC）。
> 落点：本插件 `Chinese-AI-ATC-Pro`（.NET 8 Core + WPF Host + 独立 Bridge），模块编号沿用 `docs/HANDOFF.md` 的 MOD-01..44。
> 重要前提：本仓库当前**没有 LICENSE 文件**。在补 LICENSE 之前，AGPL 源码只能借算法与设计、不能整段复制；MIT 源码可复制但必须保留版权与许可声明。

## 0. 结论

- **能直接搬代码的只有两家 MIT**：StormATC（C#，同为 .NET，几乎同构）与 OpenFrequency（Python，需要翻译成 C#）。两者都可以保留版权声明后移植具体实现。
- **AGPL 两家只能“改写”**：LocalTC、WilcoATC 都是 AGPL-3.0。它们的算法、常量、交互设计可以学，代码不能抄进非 AGPL 项目；若本仓库打算整体切 AGPL，则可直接搬。
- 本插件 44 个模块里，LocalTC/WilcoATC 的大部分“体验件”（复诵、检查单、客舱广播、音频队列、ATIS、历史回放、机模档案）已由我们自己实现（多为离线核心），真正的差距集中在：**本地语音链路、无线电音效链、地面实时滑行路由、复诵分级纠错、国内区调扇区/移交、英文与多语言规范话术、真实数据接口**。
- **最先值得移植的 8 项（P0）**：
  1. StormATC（MIT）逐项复诵纠错（点名错的是哪个值）——补 MOD-18；
  2. OpenFrequency（MIT）加权滑行图 + 跑道穿越惩罚/热点规避——补 MOD-09/10；
  3. StormATC（MIT）MSFS 实时场面滑行路由（Facility Data API，从飞机实际位置起步）——补 MOD-09；
  4. LocalTC 四档复诵判断（精确/缺项/错误/近音确认）——补 MOD-18（改写）；
  5. OpenFrequency 米制 RVSM + 中国 FIR/区调频率逻辑——补 MOD-04 与《ATC_CENTER_CN_DESIGN》（改写，层表需以 CAAC 为准）；
  6. WilcoATC 扇区判定与移交规则（多源扇区、提前 120–240 s、短扇区跳过、回切冷却、重复提议）——区调模块（改写）；
  7. LocalTC/Kokoro+Piper 本地 TTS 兜底与 300–3400 Hz 无线电 DSP 链——补 MOD-17/27/28（改写，或 sidecar 调用 Python）；
  8. StormATC（MIT）离线可用原则与 Provider/DPAPI/SQLite 历史工程件——可直搬进 Host/Infrastructure。

## 1. 项目总览

| 项目 | 许可 | 语言/规模 | 模拟器 | 取向 | 代码可直搬 |
|---|---|---|---|---|---|
| LocalTC | AGPL-3.0 | Python，约 558 个 .py，76 MB | MSFS 2020/2024、X-Plane 12 | 离线优先、本地 LLM 兜底、真实进离场程序 | 否（改写） |
| WilcoATC | AGPL-3.0 | Python，约 172 个 .py，ATC 包约 5.3 万行，36 MB | MSFS（+ 面板）、X-Plane（?） | 真实频率/程序/口音/多语言、极细的话术 | 否（改写） |
| OpenFrequency | MIT | Python，约 77 个 .py，14 MB | MSFS、P3D、FSX、X-Plane 12 | LLM 驱动、生涯模式、插件化、安装器 | 可（保留声明） |
| StormATC | MIT | C#/.NET，约 122 个 .cs，5.5 MB | MSFS 2024（SimConnect），可无模拟器跑 | 确定性引擎、离线可用、面滑行训练 | **可直接搬** |

## 2. 移植方式定义

| 级别 | 含义 | 适用 |
|---|---|---|
| **A 直搬** | 源码级复制/小改即可编译或调用 | 仅 MIT（StormATC、OpenFrequency），保留 LICENSE 与版权头 |
| **B 改写** | 只借数据结构、算法、常量、交互，自己用 C# 重写 | AGPL 两家与需要适配本插件架构的部分 |
| **C 借思路** | 借产品设计与规则，不做代码 | 全部 |
| **D 不搬** | 与本插件定位/技术栈冲突或带额外法律风险 | 见第 6 节 |

数据许可单独看：LocalTC 空域数据来自 VATSpy Data Project 与 SimAware TRACON（CC BY-SA 4.0，与 AGPL 代码分开）；WilcoATC 支持 VatGlasses（CC BY-NC-SA，商用受限）、FAA NASR（公共领域）；OpenFrequency 中国空域为手写简化多边形。**真实 AIP 频率与边界数据不得引入本仓库**（与现有“项目自有频点”硬约束冲突，见 `docs/ATC_AIRSPACE.md`）。

## 3. 分领域移植清单

### A. 空域、区调与移交

| 功能 | 来源（文件） | 落点 | 方式 | 优先级 |
|---|---|---|---|---|
| 扇区几何判定（bbox + 射线法，重叠取最小、按高度带取层） | LocalTC `atc_core/airspace/__init__.py`、`engine.py`；WilcoATC `atc/enroute.py` `EnRoute.which()`、`_containing()` | 区调设计 `CenterSectorLocator`（MOD-04） | 改写 | P0 |
| 多源扇区优先级：飞行员扇区表 > VatGlasses > FAA NASR > FIR > 机场借用命名 > invented | WilcoATC `atc/enroute.py` `load_frequencies/load_pilot_sectors/load_sites`、`invented_mhz` | MOD-04 数据适配层 | 借思路 | P1 |
| 移交提前量（120–240 s，哈希播种）、短扇区跳过（240 s）、回切冷却（600 s）、重复提议（90 s）、“最后一刻”（30 s） | WilcoATC `engine.py` 常量与 `_past_short_sectors/_centre_hands_to` | `CenterHandoffRules`（MOD-04/19） | 改写 | P0 |
| 跨边界驻留 30 s 确认、无数据兜底 1200 s、旧频监听 120 s、30 nm 内不换、1800 s 不回头 | LocalTC `engine.py` `SECTOR_DWELL_S/SECTOR_MIN_S/HANDOFF_LISTENING_S` 等 | `CenterHandoffRules` | 改写 | P0 |
| 区调频率解析：模拟器公布频率 → 配置缺省（125.1）→ CRC32 哈希在 132.0–135.975 MHz 按 25 kHz 生成 | LocalTC `atc_core/facilities.py` `_band_frequency`、`area_center()` | 频率网络（MOD-03/04，需继续用项目自有频点表，不能哈希生成真实频点） | 借思路 | P1 |
| 区调席位命名：150 nm 内最长的跑道机场命名 | LocalTC `facilities.py` `sector_center()` | 区调显示名（MOD-04） | 借思路 | P2 |
| FIR 简化多边形 + 中心频率 + 语言 + 名称中英 | OpenFrequency `core/fir_data.py`、`core/china_airspace.py` | 中国 FIR 字段（MOD-04） | 改写 | P1 |
| 10 阶段移交流程（ATIS→…→PARKED） | OpenFrequency `core/atc_handoff.py` | 阶段机（MOD-01/04） | 借思路 | P1 |
| 区调进入/退出条件（进入：>18000 ft 且 |VS|<500；退出：下降率 >300 且低于巡航 80%） | OpenFrequency `core/atc_handoff.py` | 阶段迁移（MOD-01） | P1 |
| 区调进入检查（FAA roger / ICAO identified+高度）、高度层不一致询问 | WilcoATC `atc/controller.py` `_centre_check_in()` | 意图/回复（MOD-01） | 改写 | P1 |
| 背景无线电通话（55–140 s 间隔、三种交换、永不抢飞员话筒） | WilcoATC `atc/centre_traffic.py` | MOD-36 交通/通话生成 | 借思路 | P2 |
| 米制 RVSM 高度层表与换算 | OpenFrequency `core/china_airspace.py` `_EASTBOUND_LEVELS_M` 等（表与 CAAC 不完全一致，只能借结构） | 话术高度（MOD-01，见《ATC_CENTER_CN_DESIGN》） | 借思路 | P1 |

### B. 话术、意图与复诵

| 功能 | 来源 | 落点 | 方式 | 优先级 |
|---|---|---|---|---|
| 逐项复诵检查，纠错时点名错值（“你说的是 180，正确是 18000”） | StormATC `DeterministicReadbackEvaluator.cs`、`PhraseologyValidator.cs` | MOD-18（R01.05–R01.08 增强） | **直搬**（MIT） | P0 |
| 复诵四结果：精确通过 / 错值纠正 / 缺项追问 / 近音确认 | LocalTC `atc_core/readback/*`，README “Readback strictness” | MOD-18 | 改写 | P0 |
| 确定性话术模板（FAA JO 7110.65 / AIM / ICAO Doc 4444），两套方言（美式/ICAO） | WilcoATC `atc/phraseology.py`、`phrasebook.py` | 话术库（MOD-05） | 借思路 | P1 |
| 固定模板 + LLM 只作候选（模型失败回落规则） | LocalTC `atc_core/phraseology`；OpenFrequency `core/atc_template_responder.py`；本插件已有 V01 | MOD-01/V01 | 已有，补细节 | P2 |
| 多语言意图（法/英随飞机语言切换）、双语频率规则（实质发言后换语言，复述整句保持单语） | WilcoATC `atc/intents_fr.py`、`phraseology_fr.py`、`language.py`；OpenFrequency `data/locales` | MOD-01 英文模式扩展 | 借思路 | P2 |
| 意图识别与确定性解析（离线、无 LLM） | StormATC `DeterministicPilotIntentParser.cs`；LocalTC `atc_core/phraseology` 槽位 | MOD-01 | 直搬/改写 | P1 |
| 航空数字、呼号、字母拼读与读音规则 | LocalTC `spoken_numbers.py`、`local_words.py`；WilcoATC `numbers.py/letters.py/vocabulary.py` | MOD-20（已有 54 家航司） | 借思路 | P1 |
| 呼号相似度/误听别名匹配 | LocalTC `readback/callsign_check.py`；WilcoATC `callsigns.py` | MOD-01/18 | 改写 | P1 |
| 管制口误/犹豫词（disfluency）容错 | LocalTC `atc_core/disfluency.py` | STT 前处理（MOD-16） | 借思路 | P2 |
| 不安全/不合法指令拦截与话术校验 | StormATC `PhraseologyValidator.cs`；本插件许可规则校验 R01.10 | MOD-01 | 直搬/已有 | P1 |
| 复诵核对严格度设置（四档） | LocalTC README “Readback strictness”、设计页 12 | MOD-18 设置项 | 借思路 | P1 |

### C. 语音与音频

| 功能 | 来源 | 落点 | 方式 | 优先级 |
|---|---|---|---|---|
| 本地 STT（faster-whisper，航空词表 prompt、术语规范化、PTT 触发） | LocalTC `src/localtc/stt/`；OpenFrequency `core/stt_local.py`、`stt_post_processor.py` | MOD-16（豆包 STT 之外的离线兜底） | 改写/sidecar | P0 |
| 个人关键词与显式纠错词表（不存音频） | StormATC 语音训练器；LocalTC `local_words.py` | MOD-16 | 借思路 | P1 |
| 本地 TTS：Kokoro-82M 主引擎（fp32 310 MB / int8 88 MB，4 线程）+ Piper 离线兜底 | LocalTC `config.py` 第 428–432 行、`src/localtc/tts/` | MOD-17（豆包 TTS 之外） | 改写/sidecar | P0 |
| 无线电音效链：300–3400 Hz 带通、压缩、过激励、静电、载波衰落、静噪；距离越远噪声底越高 | WilcoATC README “The number on the radio/Accents”；LocalTC `src/localtc/dsp/`；StormATC `RadioEffectProcessor.cs`；OpenFrequency `core/tts_engine.py` | MOD-27/28（音效）、MOD-19 | 改写（StormATC 直搬） | P0 |
| 同席位固定音色（按设施名稳定哈希）、声线随地区变化、同场各席位不同人 | WilcoATC README “Voices/Accents” | MOD-17 音色分配 | 借思路 | P1 |
| ATIS 频率自动锁 PTT（只听不发） | OpenFrequency `core/atc_handoff.py`；LocalTC 频率规矩 | MOD-19/27 | 已有类似（V19） | P2 |
| 语音与文字的“读音/写法”一致性（数字、地名读法） | WilcoATC `atc/written.py`、`spoken_numbers.py` | MOD-20 | 借思路 | P1 |
| ATIS 语音循环缓存（同一信息码不重复合成，值变化才生成新码） | StormATC `AtisBroadcastService.cs`（确定性比较） | MOD-30 | 直搬（MIT） | P1 |
| 紧急语音播报（人工可打断、优先级） | 本插件 MOD-28 已有优先级；OpenFrequency `emergency_director.py` | MOD-28/01 | 借思路 | P2 |

### D. 地面、滑行与机场

| 功能 | 来源 | 落点 | 方式 | 优先级 |
|---|---|---|---|---|
| 加权滑行寻路（跑道穿越惩罚、热点规避、机型尺寸限制） | OpenFrequency `core/taxi_router.py` | MOD-09/10（R05.05） | **直搬**（MIT，翻译为 C#） | P0 |
| MSFS 实时场面数据（停机位、滑行点、滑行道名、路径、跑道、频率均取 Facility Data API），从飞机实际位置起步、尽量不穿跑道 | StormATC README “Live MSFS taxi routing”；`MsfsAirportFacilityMapper.cs`、`MsfsAirportDataProvider.cs` | MOD-09（R05.03/R05.05）、Bridge | **直搬**（MIT） | P0 |
| 场面训练展示（当前机位/滑行道、放行界限、剩余路线、下一个转弯、标志牌提示） | StormATC README “VATSIM-style surface training”；Desktop `DashboardViewModel` | MOD-10（HUD/引导） | 直搬 | P1 |
| 机位识别（廊桥/远机位、按几何） | 本插件 MOD-11 已有；LocalTC `gate_data.py`、`gate_requests.py` | MOD-11 | 借思路 | P2 |
| 机场候选/地景覆盖（多来源合成） | LocalTC `airports/`；OpenFrequency `core/airport_frequency_service.py`、`osm_ground_service.py`、`msfs_ground_service.py` | MOD-02/09 | 借思路 | P2 |
| 地面流程：放行/地面/塔台/离场、推出、开车、滑行、等待点 | 四家都覆盖；本插件 MOD-01/05 已有 | MOD-01/05 | 已有 | — |
| 地面服务/周转（行李、旅客、turnaround） | WilcoATC `atc/baggage.py`、`passengers.py`、`turnaround.json`；LocalTC `ground/`（GSX 联动、地面人员） | 新增（MOD-24 扩展或新模块） | 借思路 | P2 |
| 检查单、V 速度、构型、起飞/着陆构型 | WilcoATC `checklist.py`、`vspeeds.py`、`callouts.py`；LocalTC `crew/`；OpenFrequency `crew_manager.py` | MOD-21/22（已有） | 借思路补细节 | P2 |

### E. 飞行计划与导航

| 功能 | 来源 | 落点 | 方式 | 优先级 |
|---|---|---|---|---|
| SimBrief 读取与航路解析（含 OFP、SID/STAR、高度层、单位） | 本插件 MOD-12（已有）；StormATC MIT 的 `FlightPlanProviderRouter.cs`、`SimBrief` 目录可直搬稳健性处理 | MOD-12 | 已有/直搬 | P2 |
| SID/STAR、进离场程序、等待航线（含 EFC）、条件许可、改航、复飞、非脚本请求 | LocalTC `atc_core/procedures.py`、`holds.py`、`diversion.py`、`vectors.py` | MOD-01（R01 语义扩展） | 借思路 | P1 |
| 向量引导（HDG/ALT/SPD）与地形隔离、最低安全高度 | WilcoATC `atc/vectors.py`；LocalTC `atc_core/vectors.py`、`terrain.py`、`radio_range.py` | MOD-06/07 | 借思路 | P2 |
| 进近排序、到达流管理、五边/跑道占用 | LocalTC `atc_core/sequencing.py`、`flow.py`、`ground_priority.py`；WilcoATC `arrival.py/final.py`；本插件 V06 离线已有 | MOD-06/V06 | 已有/借思路 | P1 |
| 目视飞行（VFR）、特殊 VFR（SVFR）、起落航线 | WilcoATC `svfr.py`、`circuit.py`；LocalTC `vfr.py` | MOD-01 扩展 | 借思路 | P2 |
| AFIS/无雷达机场运行 | WilcoATC `atc/afis.py`、`zones.py`、`occupancy.py` | 新模块/暂不 | 借思路 | P3 |
| 机模档案与能力模型（按机型声明、降级） | WilcoATC `atc/profile.py`、`aircraft_class.py`、`systems.py`；本插件 MOD-15 已有能力模型 | MOD-15 补细节 | 借思路 | P2 |
| SimBrief 内置导入（无需外部下载） | StormATC `FlightPlanView*`（MIT） | MOD-12 体验 | 直搬 | P2 |

### F. 交通、联机与气象

| 功能 | 来源 | 落点 | 方式 | 优先级 |
|---|---|---|---|---|
| MSFS 交通读数（FSLTL 模型识别、邻近目标展示、不改流量注入器） | StormATC `MsfsTrafficProvider.cs`、`MsfsTrafficSnapshot.cs`（MIT）；本插件 MOD-36/38 | MOD-36/37/38 | **直搬** | P1 |
| AI 流量感知（LiveTraffic/MSFS AI）、流量进近排序 | OpenFrequency `core/traffic_manager.py`、`sim_provider` | MOD-36 | 改写 | P2 |
| 其他飞机上频率（区域口音/语言与机队匹配、在模拟器内生成） | WilcoATC `atc/traffic.py`（6170 行）、`centre_traffic.py`；LocalTC `traffic/` | MOD-36/01（背景通话） | 借思路 | P2 |
| 气象：METAR/TAF、QNH/风/能见度/云底、ATIS 自动同步 | LocalTC `weather.py`、`metar_data.py`；WilcoATC `weather/`；本插件 MOD-29/30 | MOD-29/30 | 已有离线，补真实源 | P1 |
| 真实世界数据（SIGMET、雷达、NOTAM、TFR、限制区） | LocalTC `atc_core/weather.py`、docs；需外部 API | 新模块/可选 | 借思路 | P3 |
| 联机网络（VATSIM 客户端风格） | WilcoATC/LocalTC 的 VATSIM 相关文件 | 不搬 | D | — |

### G. 机组、客舱与地面服务

| 功能 | 来源 | 落点 | 方式 | 优先级 |
|---|---|---|---|---|
| 检查单数据与流程（航前→关车，逐项确认） | WilcoATC `atc/checklists/`、`checklist_files.py` | MOD-21（已有模板，补内容） | 借思路 | P2 |
| 副驾驶呼报与警告（颠簸、风切变、结冰、油量、到达限制） | LocalTC `copilot.py`、README “Callouts and warnings” | MOD-21/28 | 借思路 | P1 |
| 客舱安全/服务广播（双语、乘务长/乘务员音色） | LocalTC `crew/`、OpenFrequency `core/cabin_crew.py`、`core/cabin/` | MOD-24/25（已有） | 借思路补细 | P2 |
| 优先服务（餐食暂停/恢复、颠簸安全通知） | 本插件 MOD-25 已有 | MOD-25 | — | — |
| 紧急事件导演（鸟击、发动机火警、液压故障，概率可调） | OpenFrequency `core/emergency_director.py` | MOD-01/29 扩展 | 借思路 | P2 |

### H. 记录、回放与数据

| 功能 | 来源 | 落点 | 方式 | 优先级 |
|---|---|---|---|---|
| 本地历史存 SQLite（转写与会话） | StormATC `AppStoragePaths.cs`、SQLite 持久化（MIT）；本插件 MOD-32 已是本地存储 | MOD-32 | 直搬可参考 | P2 |
| 回放格式（文本+音频+时间轴同步）、分享卡、Wrapped 月度/年度统计 | LocalTC `recorder/`、`replay/`、`docs/replay-format.md`、`logbook.py`；OpenFrequency `core/stats.py`、`flight_report.py`、`black_box.py` | MOD-32/33（音频同步为差距） | 借思路 | P1 |
| 着陆分析（垂速、地速、姿态、中线、构型、天气） | 本插件 MOD-34 已有；LocalTC `logbook.py`（landing rate） | MOD-34 | 已有 | — |
| 黑匣子/崩溃遥测（PII 脱敏） | OpenFrequency `core/black_box.py`、`feedback.py` | MOD-31/40 | 借思路 | P3 |
| 飞行报告与统计 | OpenFrequency `core/flight_report.py`、`stats.py` | MOD-34/32 | 借思路 | P2 |

### I. 工程与平台

| 功能 | 来源 | 落点 | 方式 | 优先级 |
|---|---|---|---|---|
| 离线可用（无密钥/无模拟器也可完整文本管制），Mock 模拟器 | StormATC `MockProviders.cs`、`MockSimulatorConnector.cs`、README “Works with nothing configured” | Host 默认（MOD-01/41） | **直搬**（MIT） | P1 |
| Provider 端点策略 + DPAPI 密钥保护 + 敏感数据脱敏 | StormATC `ProviderEndpointPolicy.cs`、`DpapiSecretStore.cs`、`SensitiveDataRedactor.cs`（MIT）；本插件 MOD-16 已有环境变量/脱敏 | 安全（MOD-16/40） | 直搬/已有 | P1 |
| 开源项目接入的密钥与配置校验（不落盘） | StormATC `OpenRouterClient.cs`；本插件已有 | MOD-16/17 | 已有 | — |
| 插件 API / 动态加载 / DLC 安装器 | OpenFrequency `core/plugin_api.py`、`plugin_manager.py`、`addon_installer.py` | 暂无对应（MOD-42 安装器） | 借思路 | P3 |
| MSI 安装器/自动更新/国内镜像 | OpenFrequency `core/updater.py`、Cloudflare Workers；本插件 MOD-42 已有 Inno Setup 脚本 | MOD-42 | 借思路 | P2 |
| 配置集中与多语言界面（中/英/日） | OpenFrequency `data/locales`；WilcoATC `languages.py`；LocalTC `languages.py` | MOD-41 | 借思路 | P2 |
| 多机模/多模拟器桥接抽象 | LocalTC `sim_api/`、`sim_bridge/`；OpenFrequency `sim_provider_factory.py`；本插件 Bridge | Bridge | 借思路 | P2 |
| 手动/自动转频（COM1/COM2 读回、手调检测） | 本插件 MOD-19 已有；WilcoATC 读模拟器频率 4 次/秒；StormATC 频率匹配 | MOD-19/Bridge | 已有，补实时读 | P1 |
| 语音优先 PTT（摇杆/手柄/HOTAS 绑定） | StormATC `IJoystickInputService.cs`、`JoystickDeviceNameResolver.cs`（MIT） | MOD-18/41 | **直搬**（MIT） | P1 |
| 本地历史与配置持久化路径（用户目录、无管理员权限） | StormATC `AppStoragePaths.cs`（MIT）；本插件已有 | MOD-41/42 | 直搬 | P2 |

### J. 不建议移植（D 级）

| 项目/功能 | 理由 |
|---|---|
| LocalTC/WilcoATC 源码整段复制 | AGPL-3.0，与本仓库无 LICENSE 不兼容；只能改写 |
| WilcoATC 的真实 AIP 频率库（24,977 条）、真实扇区表 | 与本插件“项目自有频点、内部段 ID 不对标官方边界”的硬约束冲突，且数据许可与合规风险 |
| OpenFrequency 生涯模式、任务市场、执照 | 与管制插件主线无关，工作量大 |
| CPDLC/Hoppie ACARS | 依赖第三方账号与网络，属于联机数据链，暂不做 |
| 头部追踪、iPhone 伴侣、web tracker、VR | 非本插件目标形态 |
| 崩溃遥测、反馈上传、自动更新到官方服务器 | 需要隐私与同意设计，优先级低 |
| LLM 直接生成管制话术（不经过模板/校验） | 本插件已有“确定性优先、AI 只作候选”的硬规则（V01/许可校验），不采用 |
| X-Plane 专属桥接（LocalTC `sim_bridge/xplane`、OpenFrequency `xplane_provider.py`） | 本插件当前目标平台 MSFS 2024；如将来支持 X-Plane 再单独评估 |

## 4. 与现有模块的对照（缺口版）

| MOD | 已有（离线范围） | 可直接补强 | 优先级 |
|---|---|---|---|
| 01 中文 AI ATC | 意图/呼号/参数识别、会话、许可校验、AI 候选 | StormATC 意图解析；LocalTC 复诵严格度；WilcoATC 区调进入检查 | P0/P1 |
| 02–05 机场/频率/席位 | 目录、原创频点、七席位、区调段链 | OpenFrequency 中国 FIR/频率逻辑；WilcoATC 席位语言/口音 | P1 |
| 06–08 雷达/引导/接管 | 离线目标/条、引导校验、进度、排序 | WilcoATC/LocalTC 向量、地形、排序 | P1 |
| 09–11 地图/滑行/机位 | 离线图层、路线、机位 | **StormATC 实时场面路由 + OpenFrequency 加权图** | **P0** |
| 12–15 计划/机模 | SimBrief、手动、AIRAC、能力模型 | 流程程序（SID/STAR/等待/复飞） | P1 |
| 16–17 语音 | 豆包 STT/TTS 离线边界 | **本地 Whisper/Kokoro/Piper 兜底 + 音效链** | **P0** |
| 18 复诵 | 三种复诵/纠错 | **四档严格度 + 逐项点名纠错** | **P0** |
| 19 转频 | 自动/手动/手调检测 | 频率匹配（8.33/25 kHz）、读回校验 | P1 |
| 20 呼号 | 54 家航司、读音 | WilcoATC/LocalTC 数字、字母、呼号相似度 | P1 |
| 21–28 机组/客舱/音频 | 检查单、播报、音色、队列、优先级 | WilcoATC 检查单内容、LocalTC 呼报、OpenFrequency 紧急事件 | P1/P2 |
| 29–30 气象/ATIS | 离线 ATIS、气象输入 | StormATC 确定性 ATIS 修订；真实气象源 | P1 |
| 31–35 诊断/记录/地图 | 诊断、JSONL 记录、回放、着陆分析、航线图 | LocalTC 回放音频同步、分享卡/Wrapped | P1 |
| 36–38 交通 | 交通表、联机能力、外部接口 | StormATC FSLTL 读取、背景无线电、流量 | P1 |
| 39–43 账号/云/UI/安装 | 离线账号、本地可跑、UI、安装脚本 | Provider 策略、DPAPI、多语言 | P2 |

## 5. 建议实施批次

**批次 1（P0，可直接产生体验差异）**
1. MOD-18：StormATC（MIT）逐项复诵检查器 → 移植 `DeterministicReadbackEvaluator` 的数据结构（字段、错误项、点名纠错），本地化中文话术；补 LocalTC 四档严格度（改写）。
2. MOD-09/10：StormATC（MIT）MSFS Facility Data API 场面数据提供器 + OpenFrequency（MIT）`taxi_router` 加权图（跑道穿越惩罚/热点/机型尺寸）合并为一份滑行路由。
3. MOD-16/17：本地语音 sidecar（faster-whisper、Kokoro-82M/Piper），以现有豆包作为可选云端；增加 WilcoATC 风格 300–3400 Hz 无线电 DSP 链（可参考 StormATC `RadioEffectProcessor.cs`）。
4. MOD-04：按《ATC_CENTER_CN_DESIGN.md》实现扇区/移交；常量取自 WilcoATC/LocalTC（改写）。

**批次 2（P1，补齐“像真度”）**
5. 区调相关：WilcoATC 扇区优先级与检查话术、LocalTC 席位频率/命名规则（全部改写，不导入真实频率）。
6. 程序性内容：SID/STAR/等待/复飞/改航（LocalTC 改写）；进近排序/向量（WilcoATC 思路）；VFR/SVFR。
7. 交通：StormATC（MIT）FSLTL 快照读取 + WilcoATC 背景通话思路。
8. ATIS：StormATC（MIT）确定性修订 + 循环缓存。
9. 记录回放：LocalTC 音频+文本时间轴（借思路，自行实现）。

**批次 3（P2/P3，可选）**
10. 地勤周转/客舱服务、EFB、多语言界面、CPDLC、生涯模式、插件系统等。

## 6. 风险与注意事项

1. **许可**：仓库当前无 LICENSE。若长期要从 LocalTC/WilcoATC 吸取代码级实现，需评估整体改为 AGPL-3.0 或严格保持“只借思路、独立实现”。复制 StormATC/OpenFrequency（MIT）代码时必须在文件头与 `THIRD_PARTY_NOTICES` 保留版权声明。
2. **数据许可**：VATSpy/SimAware 为 CC BY-SA 4.0；VatGlasses 为 CC BY-NC-SA（商用不行）；真实 AIP 资料有版权。沿用本仓库“项目自绘/项目自有频点”路线最稳。
3. **真实频率**：WilcoATC 的“真实频率匹配”不能照搬，本插件频率数据必须继续非真实、并接受冲突校验。
4. **模型与体积**：Kokoro fp32 310 MB / int8 88 MB；Whisper 模型单文件数百 MB；若要打进安装包需评估体积与国内下载路径。
5. **实时数据**：StormATC 的 MSFS Facility Data API、FSLTL 读取依赖 SimConnect；本插件 Bridge 需暴露对应只读接口并实机验证（当前实机验证 0/270）。
6. **双源冲突**：区调几何与路由段链可能不一致，按《ATC_CENTER_CN_DESIGN.md》以已核实路由段链为准并记录差异。
7. **语言**：WilcoATC 的多语言是真的随飞机语言切换，不是 UI 翻译；本插件若要支持，需给每架航班/会话引入 language 字段，且复诵必须整句同语言。

## 7. 移植进度（2027-01-01）

已落地到 `src/ChineseAiAtc.Core`（编译通过，Core 测试 2237/2237，run: mstest-lite）；无模拟器演练入口在 `src/ChineseAiAtc.Playground`（`--selftest` 29/29 通过；Host.Core 测试 771/771）：

| 文件 | 来源 | 说明 |
|---|---|---|
| `ReadbackEvaluator.cs` + `ReadbackEvaluationModels.cs` | StormATC（MIT） | 逐项复诵检查与纠错 |
| `PhraseologyValidator.cs` + `PhraseologyValidationModels.cs` | StormATC（MIT） | 许可话术关键词/数字白名单校验 |
| `RadioEffectProcessor.cs` + `RadioEffectModels.cs` | StormATC（MIT） | 无线电带通/压缩/底噪/限幅/发射咔哒 |
| `TranscriptNormalizer.cs` + `TranscriptNormalizationModels.cs` | StormATC（MIT） | 转写文本规整（填充词、粘连词、通假） |
| `TaxiGraphRouter.cs` + `TaxiGraphModels.cs` | OpenFrequency（MIT） | 加权滑行寻路（跑道穿越、热点、机型、低能见度） |
| `ChinaRvsmLevels.cs` + `MetricAltitudeModels.cs` | OpenFrequency（MIT） | 米制 RVSM 高度层 |
| `AtisTextGenerator.cs` + `AtisDraftModels.cs` | OpenFrequency（MIT） | 中英 ATIS 文本生成 |
| `AviationSttPostProcessor.cs` | OpenFrequency（MIT） | STT 术语/数字/航司规范化与 Whisper 热词 |
| `CenterHandoffPlanner.cs` + `CenterHandoffModels.cs` | 自研（参考 WilcoATC/LocalTC 思路） | 区调移交事件计划（驻留/短扇区/重试/冷却/兜底） |
| `CenterSectorLocator.cs` + `CenterAirspaceModels.cs` | 自研（参考 LocalTC/WilcoATC 区调几何思路） | 区调扇区 bbox+射线定位、高度带、重叠取最小、扇区数据校验 |
| `CenterAirspaceValidator.cs` | 自研 | 扇区数据校验（ID 唯一/高度带/环/频率 25 kHz） |
| `CenterPhaseGate.cs` | OpenFrequency（MIT，`core/atc_handoff.py`） | 区调进入/退出条件（先判退出、再判进入） |
| `CallsignMatcher.cs` + `CallsignMatchModels.cs` | 自研（参考 LocalTC 呼号近音思路） | 呼号 Correct/NearMiss/Missing/Different 判定 |
| `ReadbackEvaluator.cs` Confirm 模式 | StormATC（MIT）/LocalTC 思路 | 四档严格度（Confirm 近音需确认） |
| `TaxiSurfaceAdvisor.cs` + `TaxiSurfaceModels.cs` | StormATC（MIT，`TaxiSurfaceAdvisor.cs`） | 场面定位、滑行进展、下一转弯、等待点与路口标志提示 |
| `ProviderEndpointPolicy.cs` | StormATC（MIT） | LLM/API 官方端点白名单校验 |
| `SensitiveDataRedactor.cs` | StormATC（MIT） | 日志/导出脱敏（Authorization、密钥字段、sk- 前缀） |
| `CpdlcSessionManager.cs` + `CpdlcModels.cs` | OpenFrequency（MIT，`core/cpdlc_manager.py`） | 简化 CPDLC 会话：MRN 1–63、上下行、待响应、提示块 |
| `EmergencyDirector.cs` + `EmergencyModels.cs` | OpenFrequency（MIT，`core/emergency_director.py`） | 特情概率/档位/安全窗口/手动触发/5 分钟自清 |
| `AtisEditionService.cs` + `AtisEditionModels.cs` | StormATC（MIT，`Application/Atis/AtisBroadcast*.cs`） | ATIS 30 分钟时段编号、运行要素签名、未变沿用信息码、变化按 A–Z 轮换 |
| `MockSimulatorFeed.cs` + `MockSimulatorModels.cs` | StormATC（MIT，`Infrastructure/Simulator/MockSimulatorConnector.cs`） | 无模拟器脚本化飞机状态源（14 阶段、位置插值、起飞抬轮、短五边触地、跑道侵入/复飞演示），调用方驱动 Step |
| `QuickReplyEngine.cs` + `QuickReplyModels.cs` + `Data/quick-reply-templates.json` | OpenFrequency（MIT，`core/quick_reply.py`） | 23 条模板化快速回复、中/英/日三语言占位符填充、英文 QNH 逐位读法、中文自动匹配、角色过滤；自动匹配仅限 acknowledgement 类 |
| `AtcInstructionMonitor.cs` + `AtcMonitorModels.cs` | OpenFrequency（MIT，`core/atc_monitor.py`） | 本地确定性指令偏差监视（高度/航向/速度/10000ft 限速/转频未完成/等待点可能违规/未获落地许可/交通冲突/初始雷达引导）；去事件总线，调用方驱动 Evaluate |
| `BackgroundChatterService.cs` + `ChatterModels.cs` + `Data/chatter-templates.json` | OpenFrequency（MIT，`core/chatter_generator.py`） | 16 类背景无线电通话模板：阶段切换映射、航司呼号展开、幽灵呼号、槽位随机与 context 覆盖 |
| `FlightDataRecorder.cs` + `FlightRecorderModels.cs` | OpenFrequency（MIT，`core/black_box.py`） | 2Hz 环形采样、起飞/落地/关车检测、接地 G/弹跳/航向稳定/乘客反应、基础飞行报告与统计；去线程与绘图 |
| `LandingReviewService.cs` + `LandingReviewModels.cs` | OpenFrequency（MIT，`core/flight_analyzer.py` / `core/flight_report.py` 评分段） | 着陆 G 值 S–F 分级、问题检测（过载/弹跳/速度/航向/襟翼）、离线中文点评；去 LLM/SocketIO |
| `SimBriefOfpXmlReader.cs` | StormATC（MIT，`SimBrief/SimBriefFlightPlanProvider.cs` 解析段） | SimBrief OFP XML → 既有 `SimBriefPlanParser` 载荷与 navlog 修正点，非法坐标标注清空；不含网络读取 |
| `AtcSpeechRouter.cs` + `AtcSpeechRouterModels.cs` | OpenFrequency（MIT，`core/atc_intent_router.py` 规则段） | 飞行员话音规则路由：Normalized / Escalate（复杂与应急语句）/ Clarify；ATIS、高度、跑道、等待点槽位提取；不含 LLM |
| `AtcInstructionExtractor.cs` + `AtcInstructionCardModels.cs` | OpenFrequency（MIT，`core/instruction_extractor.py`） | 管制指令卡提取（ALT 含中国米制 M840、FL、HDG、SPD、QNH、ALTIM、APP、FREQ、SQ、TAXI），按类型与值去重 |
| `AtcTemplateResponder.cs` + `AtcTemplateResponderModels.cs` | OpenFrequency（MIT，`core/atc_template_responder.py`） | 常见意图英文确定性模板应答（say_again/with_atis/IFR 放行/推出/滑行/离场/爬升/下降/初始联系/复诵确认），呼号稳定哈希生成应答机编码；跑道与频率由调用方注入 |
| `EnglishPilotIntentParser.cs` + `EnglishPilotIntentModels.cs` | StormATC（MIT，`DeterministicPilotIntentParser.cs`） | 英文管制通话确定性意图解析：33 类规则按优先级匹配（特情/复飞/话音控制/放行/滑行/起飞/雷达/复诵），提取跑道/高度/应答机/频率/航向/滑行道/航路点/进近/机位/推出方向；待复诵上下文与呼号置信度修正，上下文与呼号由调用方注入 |
| `Altitude.cs`、`Frequency.cs`、`Heading.cs`、`RunwayIdentifier.cs`、`SquawkCode.cs`、`Callsign.cs` | StormATC（MIT，`Domain/ValueObjects/`） | 值对象：高度/飞行高度层解析（含口语千英尺、FL 作用域、海拔边界 −1500–60000 ft）；频率 118.000–136.975 解析与读数；航向 1–360 归一与环形差；跑道标识归一、互反、中线航向；四八进制应答机与应急码；呼号归一、匹配与念法 |
| `SpokenNumbers.cs` | StormATC（MIT，`Domain/Phraseology/SpokenNumbers.cs`） | 英文数字读法与反解析：DigitsIndividually/Altitude/FlightLevel/Frequency/FoldDigitWords/ParseSpokenAltitude/ParseSpokenDigitRun/ParseSpokenFrequency/Tokenize/IsHomophone；同音歧义词仅在邻接数字时折叠（one/too/to/for/won/ate/oh），英文意图解析器跑道/高度/应答机/频率/航向无数字时的回退 |
| `PhoneticAlphabet.cs` | StormATC（MIT，`Domain/Phraseology/PhoneticAlphabet.cs`） | 音标字母表（Alfa…Zulu，含 NATO 变体）、SpellOut、ExtractLetters、ExtractTaxiwayIdentifiers（保留后缀数字与 apron/ramp/taxilane 等命名段，单字母/音标词后接 1–2 个数字折叠） |
| `CenterSectorPriorityResolver.cs` + `CenterSectorPriorityModels.cs` | 思路改写（LocalTC 多来源扇区，AGPL 不引代码） | 多来源区调扇区选择：按来源优先级（自造<机场借用<FIR<FAA NASR<VATGlasses<PilotSectors）逐层定位，同层沿用 CenterSectorLocator（重叠取面积最小） |
| `CenterFrequencyResolver.cs` + `CenterFrequencyModels.cs` | 思路改写（LocalTC 频率解析链） | 区调频率解析：模拟器发布 → 频率表 → 配置缺省 → 可选哈希（显式开启，仅演练，非真实频点）；118.0–136.975 校验 |
| `FirCatalog.cs` + `FirModels.cs` | 自研 | FIR 目录：多边形至少 3 点，按代码查找、按点定位（bbox + 射线法）；边界数据由调用方提供 |
| `AtcHandoffPhaseMachine.cs` + `HandoffPhaseModels.cs` | 自研 | 十阶段席位链（ATIS→放行→地面→塔台→离场→区调→进近→到达塔台→到达地面→停机）：Next/CanTransition/中文名 |
| `CenterCheckInResponder.cs` + `CenterCheckInModels.cs` | 思路改写（LocalTC/WilcoATC 检查应答） | 区调初始联系应答：FAA「roger」/ ICAO「identified」并读高度；报告与预期高度差 >100 ft 询问核实 |
| `PhraseologyDialectRenderer.cs` + `PhraseologyDialectModels.cs` | 思路改写（StormATC/ICAO-FAA 方言差异） | ICAO/FAA 模板渲染与固定措辞转换（line up and wait ↔ position and hold、QNH ↔ altimeter），未知键抛异常 |
| `PersonalKeywordVocabulary.cs` + `PersonalKeywordModels.cs` | 思路改写（LocalTC spoken_words、WilcoATC 术语自学习） | 个人关键字同义替换与误听纠正映射，整词匹配，返回规范化文本与命中记录 |
| `SeatVoiceAssigner.cs` + `SeatVoiceModels.cs` | 思路改写（StormATC 席位音色分配） | 席位键+语言稳定映射到音色（FNV-1a 取模），支持偏好音色校验，空池返回空音色 |
| `SpokenWrittenConsistencyChecker.cs` + `SpokenWrittenModels.cs` | 思路改写（LocalTC/WilcoATC 读写一致） | 书面与口语数字一致性检查：逐位数字流（中英读法）、数字串比对、高度上下文豁免 |
| `DisfluencyFilter.cs` + `DisfluencyModels.cs` | 思路改写（LocalTC/WilcoATC 口语容错） | 口语填充词清理、相邻重复词折叠、中文填充词边界清理 |
| `SurfaceTrainingPresenter.cs` + `SurfaceTrainingModels.cs` | 思路改写（StormATC DashboardViewModel 场面展示） | 滑行进度转训练 HUD 提示：route_missing/arrived/hold_short/off_route/next_instruction/sign_cue |
| `HoldPatternEngine.cs` + `HoldPatternModels.cs` | 自研（FAA FIG 5-3-4 / ICAO 70°–110°–180° 扇区规则） | 等待航线入口判定 Direct/Parallel/Teardrop、左转镜像、出航/入航/航向规划与中英说明 |
| `VfrCircuitPlanner.cs` + `VfrCircuitModels.cs` | 思路改写（LocalTC/WilcoATC VFR 起落航线） | VFR/SVFR 起落航线：侧风/三边/四边/五边航向、高度、速度与中文指令；跑道非法时 RunwayValid=false |
| `CopilotCalloutEngine.cs` + `CopilotCalloutModels.cs` | 思路改写（LocalTC/WilcoATC 副驾驶监控） | 确定性副驾告警：失速、超速、坡度、高度/速度/航向偏差、下降率、航向台/下滑道、起落架、襟翼、低油量 |
| `ReplayTimelineBuilder.cs` + `ReplayTimelineModels.cs` | 思路改写（LocalTC/WilcoATC 回放与分享） | 事件按时间排序、会场/阶段分段、统计卡、时长与分享摘要 |
| `AiTrafficStateTracker.cs` + `AiTrafficModels.cs` | OpenFrequency（MIT，`core/traffic_manager.py`） | AI 交通状态推断与二秒迟滞确认、瞬移重置、过期清理、频率上下文过滤、稳定语音与 ModeS 标识（MD5，呼号大小写归一） |
| `AirportFrequencyDirectory.cs` + `AirportFrequencyDirectoryModels.cs` | OpenFrequency（MIT，`core/airport_frequency_service.py`） | 离线 CSV 加载机场/频率/跑道、角色推断、无区调时补合成 Center、模拟机条目去重、最近机场与附近机场、首选跑道（风向或首跑道） |
| `JoystickDeviceNameResolver.cs` + `JoystickInputModels.cs` | StormATC（MIT，`Infrastructure/Input/JoystickDeviceNameResolver.cs`） | 摇杆设备名解析：VID/PID → OEM 名，回退注册表键名（忽略 DINPUT.DLL）与厂商产品名，过滤通用驱动名 |
| `JoystickPushToTalkMonitor.cs` | 思路改写（StormATC IJoystickInputService PTT 语义） | 按住说话按键状态机：仅按下沿产生 Pressed、松开/断开产生 Released、重配清空 |
| `CenterSectorNaming.cs` + `CenterSectorNamingModels.cs` | 思路改写（LocalTC facilities.py sector_center） | 区调席位命名：150 nm 内最长跑道机场命名，无候选则回退单位名 |
| `AppStoragePaths.cs` | StormATC（MIT，`Infrastructure/Storage/AppStoragePaths.cs`） | 每用户可写路径：用户数据在 LocalApplicationData，提示与数据在安装目录旁 |

许可声明见仓库根目录 `THIRD_PARTY_NOTICES.md`。

已接入（2027-01-01）：
- `src/ChineseAiAtc.Core/Services/AtcSession.cs`：`PreparePilotRequest` 在既有解析器返回 Unknown 且无冲突字段时使用 `EnglishPilotIntentParser`（只映射已有 AtcIntent）；新增 `EvaluateReadback(string, ReadbackStrictness)` 暴露四档复诵评估，不改既有 `VerifyReadback` 状态机行为。测试 `AtcSessionPortedIntegrationTests`。
- `src/ChineseAiAtc.Host.Core/HostFlightPlanCoordinator.cs`：`ImportOfflineOfpXml(aircraftKey, xml, userConfirmed)` 复用 `SimBriefOfpXmlReader`（8,000,000 字符上限、确认门、会话检查、拒绝审计 `SimBriefOfflineFileRejected`）。
- `src/ChineseAiAtc.Host.Core/HostAtisPlaybackWorkspace.cs`：`UpdateWeatherEdition(weather, icao, name, frequencyMHz)` 用 `AtisEditionService` 实现 30 分钟版次与信息码轮换、`LastEditionUpdate`、审计 `WeatherEdition`。
- `src/ChineseAiAtc.Host.Core/HostFlightAutomationCoordinator.cs`：用户遥测写入 `FlightDataRecorder`（身份变化清空、相对时间戳、IAS 回退地速），`Recorder`/`RecorderReport`/`ReviewLastLanding()` 暴露 `LandingReviewService`。
- `src/ChineseAiAtc.Host.Core/HostDialogueWorkspace.cs`：注入 `AtcSpeechRouter`/`AtcInstructionExtractor`/`AtcInstructionMonitor`/`QuickReplyEngine`/`AtcTemplateResponder`/`BackgroundChatterService`，暴露 `LastPilotRouting`、`LastInstructionCards`，新增 `SuggestQuickReply`/`SuggestTemplateReply`/`EvaluateMonitor`；不改变既有路由与清理逻辑。
- `src/ChineseAiAtc.Host.Core/HostSessionWorkspace.cs` 与 `HostReadbackWorkspace.cs`：`EvaluateReadback` / `EvaluateDetailed` 暴露详细复诵评估。
- 集成测试 `tests/ChineseAiAtc.Host.Core.Tests/PortedHostIntegrationTests.cs`（5 项：OFP XML 导入、ATIS 版次换码、遥测记录器+落地点评、对话路由+指令卡、详细复诵评估）。
- `src/ChineseAiAtc.Host.Core/HostLocalSpeechSidecar.cs`：回环 sidecar 客户端（/health、/stt、/tts，WAV 解析，仅 16-bit mono）、`HostLocalSpeechSidecarRecognizer/Synthesizer`、`HostLocalSpeechSidecarAdapters` 组合、`HostFallbackSpeechRecognizer/Synthesizer` 回退；单测 `LocalSpeechSidecarTests`。
- `src/ChineseAiAtc.Host.Core/HostWindowsSpeechDevices.cs`：`WindowsWaveInSpeechCapture`（winmm waveIn，16 kHz mono 16-bit）、`WindowsWaveOutAudioOutput`（winmm waveOut，轮询 WHDR_DONE，取消→waveOutReset）、`HostSpeechAdapterBootstrap.FromEnvironment()`（仅当 `CHINESEAICATCPRO_SIDECAR_URL` 为回环 URL 且运行于 Windows 时组合 sidecar+设备，否则返回 null 保持原行为；`Shutdown()` 释放）。
- `src/ChineseAiAtc.Host/App.xaml.cs`：以 `HostSpeechAdapterBootstrap.FromEnvironment()` 启动 `MainWindow`，`OnExit` 调 `Shutdown()`。Linux 上 `net8.0-windows` 的 Host 项目可交叉编译通过，运行时未在 Windows 验证。
- `tools/speech-sidecar/sidecar.py`：仅回环 HTTP sidecar（Whisper / Kokoro→Piper，模型懒加载，缺失返回 503）。
- `src/ChineseAiAtc.Host/PortedFeaturesWindow.xaml(.cs)` + `MainWindow.xaml`「扩展能力...」按钮与 `MainWindow.xaml.cs` 的 `PortedFeaturesButton_Click`：6 个页签接入上述 Host.Core/Core 能力；Linux 交叉编译 0 error 0 warning，未在 Windows 上实机点验。

Playground 已接入批次5–7（菜单 16「外推模块综合演练」与 29 项自检覆盖区调优先级/话术方言/等待航线/VFR/AI 流量/摇杆/存储路径等）。

未落地（后续批次）：
- 本机未安装 Whisper/Kokoro/Piper 模型，sidecar `/stt`、`/tts` 当前返回 503（符合预期）；需在 Windows 上安装模型并实机联调采集/播放设备。
- WPF 界面层：扩展能力已通过 `src/ChineseAiAtc.Host/PortedFeaturesWindow.xaml(.cs)`（主窗口「诊断工具 → 扩展能力...」打开）提供快捷回复/模板应答、指令卡与监视、ATIS 版次、航班记录与落地点评、OFP XML 导入、四档复诵评估入口；界面交互与 Windows 实机渲染尚未在 Windows 上人工验证。
- 上游中依赖 LLM/SocketIO/联网遥测（`stats.py`、`feedback.py`、`cabin_crew.py`、`nav_manager.py`）与模拟器桥接层（见下）不移植。
- 桥接层不移植：MSFS 2024 遥测与机场设施由仓库既有 `sdk/` 官方 SimConnect 组件（`bridge.cpp`、`live_facility.hpp` 等）提供；上游的模拟器适配层（LocalTC/OpenFrequency 的 `sim_bridge`、`sim_provider`、`simconnect_provider`，StormATC 的 `Msfs*Provider` 等）不搬，Core 只接收桥接输出。
