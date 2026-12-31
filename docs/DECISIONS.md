# Confirmed Product Decisions

This file records explicit user decisions. Do not silently reverse them.

## Platform and delivery
- Target simulator: MSFS 2024.
- Main product is a Windows desktop companion with an independent map; optional in-simulator panel is a later component.
- Only one Windows installer is to be distributed. Home PCs and internet-cafe PCs use the same installer and application. No second ZIP portable release.
- The same GitHub repository is used throughout. Only main is allowed; no new branches or replacement repositories.

## Airports and frequencies
- Airport coverage: mainland China civil transport airports only.
- Baseline target: 270 licensed transport airports as of 2025-12-31; the project airport catalogue currently contains 270 records. Frequency authoring covers all 270; MSFS facility binding remains separate.
- All project frequencies are fictional and authored for this product. Do not reference, copy or import real civil aviation frequencies.
- Build airport positions and city ACC sectors with configurable handoff routes.
- Airport frequency authoring must not wait for MSFS facility evidence. Use the stable project airport record ID (`airportRecordId`) as the frequency-plan key; MSFS facility/scene IDs are verified separately for runtime binding. See the 2026-12-23 decision below.

## ATC and navigation
- Chinese-language ATC is the primary experience.
- Automatic readback, manual click readback and configurable key/push-to-talk readback are required.
- Automatic and manual frequency transfer are both required.
- Support old aircraft FMS AIRAC, MSFS navigation data and old/new SimBrief AIRAC as far as interfaces allow. Mismatches must be visible and safely handled.
- Full-route radar guidance supports voice and optional autopilot linkage; the pilot can take over at any time.
- Default, paid and modified aircraft compatibility is a goal, but no bypass of third-party protections. Missing capabilities must degrade safely.

## Maps and traffic
- Show an independent airport map and in-simulator guidance together.
- In-simulator taxi guidance style: green ground arrows plus HUD navigation prompts.
- Live route map displays all simulator aircraft that can be reliably read, including own aircraft, AI and available multiplayer traffic.
- Reserve an adapter for external real-flight data and clearly distinguish it from simulator traffic.

## Voice roles
- Copilot: automatic and manual checklist modes.
- Captain PA: automatic and manual modes.
- Cabin PA: Mandarin and English.
- Catering: automatic and manual modes.
- Destination city/landmark introduction: spoken by the purser; automatic playback only once before approach; no automatic playback in other phases.
- All voice roles share Global Audio Manager. No overlapping audio on the same output channel; priorities, interruption and stale-message cancellation are required.

## Accounts and backend
- Registration and login support both phone number and email.
- Backend should be accessible from mainland China. A free-tier provider is only a candidate until current quota, verification and SMS costs are confirmed.

## Development and acceptance
- Develop incrementally.
- Each feature has a separate checkbox and status.
- A feature is checked only after code, tests, compatibility checks, documentation and GitHub main commit all pass.
- 仓库保留用户此前批准阶段三的记录。新窗口按当次明确安排执行。
- 原 GitHub 仓库的 `main` 保存成果。自动构建和测试使用 CircleCI，GitHub Actions 的历史记录只供追溯。

## Airport data source and mapping — confirmed 2026-12-16 (Option A; supersedes prior mapping decision)

The user selected **Option A**: use airports/scenery inside MSFS 2024 as the airport base; author the ATC system and all ATC-specific data independently.

- MSFS 2024 default scenery and installed supported third-party scenery are the runtime source of airport facility identifiers and airport geometry where exposed by supported interfaces.
- The existing 270-airport mainland transport-airport catalogue is a candidate coverage index only; it does not prove that every airport is present in every user's installed scenery.
- The nationwide mapping task is to map each candidate airport to an MSFS 2024 facility/scenery identifier and record whether the airport/geometry is available. Unavailable data must remain explicitly unavailable; never fabricate it.
- External research to prove primary service city, physical administrative location or scheduled-service status is **not required** and is removed from the Stage 1 acceptance gate.
- The previously collected 88/270 city-source mappings and administrative-location research are historical artifacts only. Preserve for traceability; do not continue that research or count it as current MSFS mapping progress.
- All project ATC frequencies, airport controller positions, terminal/ACC sectors, handoff routes, phraseology and simulated controller logic are authored by this project.
- Never copy real-world radio frequencies, procedures or handoff tables. Never use MSFS airport frequency fields as input to the project's fictional frequency plan.
- MSFS telemetry, in-simulator weather and installed scenery data may be read through supported interfaces; unavailable values must not be fabricated.
- The revised V2 Stage 1 gate is 270 candidate records mapped to MSFS airport facilities/scenery or explicitly classified as unavailable, with geometry capability recorded where supported. This evidence remains mandatory before release under the following scheduling decision.

## 2026-12-16 · 方案 B 仅调整开发顺序

用户同意先推进离线工作、阶段二技术架构及后续开发，统一后置依赖 Windows 实机、MSFS 2024、已安装地景和实际机模的验证。此前要求完成 270 条实机映射后才能开始阶段二的规定失效。方案 A 的机场数据来源与原创频率原则继续有效。

- 独立离线任务的既有验收保留。实机依赖项单列为 ⚠️ 等待实测，完整功能仍须通过原五项验收。
- 后续离线工作按实际依赖和原授权范围推进。V2 阶段二开展研究与设计。正式编码仍遵循用户原有授权规则。
- 全部后置检查须在发布前完成。阶段一暂未取得完整实机验收，不能据此放行安装程序。详见 [实机验收清单](PHASE_GATES.md#deferred-live-checks)。


## 2026-12-16 · ARCH-204-W02 只读候选资格边界

- 备用规则资格核验仅返回供进一步审核的候选，不是运行许可，不自动创建 handoffId、不写入 COM、不改变活动席位。
- 规则必须精确绑定机场或航段、当前源席、主目标、主故障对象、备用目标、三种版本、飞行阶段、COM、有效期和独立故障域。
- 备用必须是当前覆盖中的唯一启用 source → fallback 直接有向边；反向、多跳、多个候选、目标禁用或共享故障域均拒绝。
- 规则必须列出全部当前安全 COM 能力，且同一 COM 的能力快照全部 Supported。当前 Bridge 不具备该能力时不得从其它机模或设备推断。
- Approved 字段目前只是结构化声明。签名、审核方身份、撤销服务和发布链未接入前，不得导入正式备用规则或启用自动备用。
- 472 个方向的空规则回归只用于 ARCH-202 离线拓扑草案，不代表实机机场覆盖或运行授权。


## 2026-12-17 · ARCH-204 信任边界范围校正（用户明确同意）

本决定取代 2026-12-16 曾记录的“官方数字签名 + 用户本地管理员二次确认”方案。用户已明确同意移除本地管理员二次确认及其设备绑定证明/本地停用审批机制。

- 保留官方审核、ECDSA P-256 / SHA-256 / IEEE P1363 签名、规范化规则摘要、可信公钥校验、签名密钥有效期/撤销检查、官方签名撤销快照、24 小时新鲜度和审批/撤销序号防回退。
- 不要求用户在本机再进行管理员二次确认；不实现管理员主体/设备绑定确认记录、OS 保护证明、本地停用审批门或相应 Host 验证接口。
- 官方签名与撤销验证是 ARCH-204 原有审核/撤销/发布设计中的技术能力，不建立独立任务编号，不增加 44 个模块或 140 个追踪项。
- 离线验证通过只允许进入只读候选资格核验，不等于运行许可；正式备用规则、COM 自动备用和活动席位变更仍须经过原有完整验收。
- 当前生产官方密钥/根信任引导、签名发布服务、撤销发布服务、最高已见序号持久化及真实 Host 集成仍未实现。

## 2026-12-17 · 恢复按阶段顺序工作

当前按用户要求先完成 V2 阶段二技术架构，暂停阶段三正式开发。保留已有实现和历史验收记录，阶段二完成并经用户确认后再恢复编码。此前 R03.04 的下一步编码安排暂停。方案 A 的机场数据来源、方案 B 的发布前实测要求、44 个模块、140 个追踪项及原有验收条件不变。[ARCH-201 复核](ARCHITECTURE.md#arch201-review)中的目录换版与频率计划迁移建议仍待确认。

## 2026-12-17 · 恢复开发并优先保障航班连续性

用户在阶段二评审后明确要求开始开发，并优先保障航班连续运行。按此恢复 V2 阶段三，先处理原清单 MOD-09 / R05.03 的实时机场设施读取。R03.04 未取消，保留 ⚠️。本次范围不新增功能编号，不将技术选型候选或第三方授权写成已确认事实。机场异常时按功能隔离，严禁用缺行、其他版本或另一地景的滑行路径代替实测数据。


## 2026-12-17 · MOD-19 正常自动转频简化方案（用户明确确认）

用户明确接受：正常情况下自动转频应由系统连续自动完成，不应把内部步骤变成要求飞行员逐项点击或确认的复杂操作。

- 系统根据当前有效飞行计划、已审核的交接路线和管制覆盖，自动判断转频时机。
- 系统自动选择下一管制席位对应的项目原创频率，自动发出联系下一席位的指令，并在设备能力已验证时自动切换飞机电台。
- 系统在后台核对实际电台状态、下一席位联系和交接结果；正常流程不要求飞行员逐步确认。
- 自动转频是默认模式；手动转频保留为兼容或备用操作。
- 飞行员始终拥有最高控制权。飞行员手动操作或接管时，自动流程必须立即撤销后续写入权限。
- 异常恢复在后台进行。仅在结果明确且安全时自动重试；结果未知时不得盲目重复切换。无法安全自动完成时，保留当前管制责任并转入明确的手动兼容处理，不得虚报转频或交接成功。
- 故障处理是后台保护，不代表允许正常运行频繁失败。支持的机模和设备在正常条件下应以自动完成为目标；外部模拟器或机模能力限制必须如实识别。

本决议只确认 MOD-19 的正常操作体验和异常处理原则，不代表代码已实现或通过测试，不改变原有任务编号、开发顺序和五项验收要求。MOD-19 / R03.04 的实机主备频率读写及交换验证仍按原状态处理。


## 2026-12-17 · 用户决定取消固定八条试飞航线

用户明确要求取消原 R02.07-B01 的八条预设测试航线，改为由用户在 MSFS 2024 游戏内自行选择任意航线进行测试。

- R02.07-B01 八条固定路线全部取消，不再作为必须完成的验收批次、固定测试分母或开发前置条件。
- 用户可在游戏内自由选择起点、终点和实际飞行计划；测试记录以用户当次实际选择的计划为准，不预设路线。
- R02.07 的通用能力要求仍保留：对用户实际选择的计划进行航点解析、逐段管制覆盖和原创频率校验；不得猜测缺失数据或伪报覆盖成功。
- 取消的是八条指定样例，不是航线功能、航线覆盖检查、全国原创区调网络或实机测试。
- 不要求用户为了项目专门飞大兴—济南、大兴—长沙或首都—大兴等固定路线。
- 旧 B01 编号和路线只保留为已取消的历史记录，不计入当前待验数量。

本决议不修改代码，不新增产品功能编号，不改变 44 个模块及 140 个追踪任务的完成状态。今后交接文件中的旧“B01 0/8”记录均视为历史状态，以本决议为准。

## 2026-12-17 · 用户确认产品运行原则：技术问题由软件后台处理

用户明确同意：Chinese AI ATC Pro 的目标是让用户专注于 MSFS 2024 飞行，不让用户承担机场编号、席位配置、区调划分、导航数据版本和备用管制等技术决策，也不把日常技术故障或数据冲突变成游戏玩法。

### 正式产品原则

- **不主动制造故障**：正常游戏中不加入故意的转频失败、管制席故障、数据冲突或要求用户排障的玩法。故障注入仅可用于隔离的自动化测试环境，不得进入正常游戏流程。
- **不向用户暴露内部复杂性**：机场身份、席位、区调网络、频率、AIRAC 兼容和备用规则由项目内部统一管理。用户不需要逐项配置或确认。
- **统一数据管理**：机场使用稳定身份键和独立目录关联键；机场职责默认独立，只有经过项目规则审核的通信组才允许共享；全国终端区、区调扇区和有向交接网络由项目统一设计。
- **自动兼容导航数据**：对支持的 AIRAC / 导航数据版本进行自动识别、映射和内部标准化。优先保持用户当前有效飞行计划的航路意图，不要求用户手动比较版本或选择技术方案；不得静默篡改航路，也不得伪造无法确认的航点。
- **自动恢复和安全降级**：正常转频默认全自动。后台自动处理可恢复的内部异常；备用管制仅能使用已审核、已授权且当前有效的方案。没有安全可用方案时，保留最后确认的管制责任，不虚报成功，不要求用户诊断后台原因。
- **界面保持简单**：正常运行不显示内部校验步骤、版本差异和技术故障细节。只有外部环境确实限制某项能力且会影响当前飞行时，才给出简短、明确的状态提示；不要求用户处理技术配置。
- **飞行员控制权不变**：飞行员始终拥有最高控制权，用户主动手动操作时，自动流程必须尊重接管。

### 五项架构选择转为项目内部职责

ARCH-201 至 ARCH-204 及 AIRAC 兼容方案不再作为等待用户逐项确认的产品问题。项目按上述原则自行完成技术设计、实现、测试和验收：机场编号保持稳定；机场职责默认分离并按审核规则共享；全国区调网络由项目原创设计；导航版本由软件自动兼容；备用管制由后台按授权规则处理。

### 可靠性承诺边界

产品验收目标是发布前消除已知软件缺陷和未解决的数据冲突，并通过自动化、集成及兼容性测试验证正常流程和恢复能力。任何软件都无法保证 MSFS 2024、Windows、网络或第三方机模永远不发生外部故障；项目必须隔离外部问题、自动恢复或安全降级，不能伪造数据或把技术排障责任转嫁给用户。

本决议只明确产品体验和技术责任归属，不表示上述功能已经实现，不改变 44 个模块、140 个追踪任务、原开发顺序或五项验收标准；不新增任务编号，不提前勾选任何功能。

## 2026-12-17 · 交通冲突投影与放行证据边界

- 交通间隔阈值必须通过显式 TrafficSeparationPolicy 注入；不得在 evaluator 内部隐式选择或把测试阈值当作现实法规/生产运行标准。
- 原始 SimConnect 目标样本、交通投影结果和 operational clearance evidence 是三个不同层次。TrafficProjectionStatus 不得与放行门使用的 TrafficSeparationStatus 混用。
- NoConflictWithinProjection 只表示在已验证的 SimConnect 飞机对象集合、覆盖半径、样本新鲜度、恒定航迹/垂直率假设和预测时域内没有计算出冲突；不代表全部外部流量可见，也不构成放行授权。
- 不完整、过期、进程/代次不匹配、样本时间无法对齐或覆盖半径不足时必须返回 Unknown。
- 生产 IOperationalClearanceEvidenceProvider 只能在跑道占用、机场本地气象、外部交通覆盖边界和实际 SDK/实机兼容性得到独立验证后接入；不得直接把投影结果转为正向许可。

## 2026-12-17 · 跑道占用观测与放行证据边界

- 跑道几何来自经审核的 MSFS 机场设施批次；不得使用机场名称、静态滑行图或猜测坐标代替 runway facility 行。
- 申请跑道端必须与唯一一条设施 runway 记录的 primary/secondary number 和 designator 精确匹配；缺失、重复、歧义或几何无效必须 Unknown。
- 负向观测前，完整跑道矩形及显式几何边距必须落在本次交通观察半径内；否则不能据此报告没有占用。
- 跑道观测必须消费完整、新鲜、同进程/同代次、时间对齐的交通样本，并同时检查用户飞机与其他飞机。
- RunwayObservationStatus 与 operational RunwayOccupancyStatus 分离。NoSurfaceOrLowAircraftDetectedWithinObservedSet 不是 RunwayOccupancyStatus.Clear，不得直接填入放行证据。
- 当前枚举只声明覆盖完整的 SimConnect aircraft-object set；不推断地面车辆或所有外部多人联机流量可见。生产证据提供器须在覆盖边界、机场本地天气和实机兼容性独立验证后另行实现。

## 2026-12-17 · 机场本地环境天气与放行证据边界

- MSFS 2024 SimConnect 文档将旧天气站/插值天气请求函数标为 deprecated；不得把这些函数当作可靠的生产接口。
- 当前 AMBIENT 天气 SimVar 按用户飞机位置计算。只有样本新鲜、与自机遥测同序号、用户飞机接地且采样点接近机场时，才可标记为机场邻近地面环境观测。
- AMBIENT VISIBILITY 只表示粒子能见度，不能替代 METAR 能见度、RVR 或云底。
- AirportAmbientWeatherEvaluator 的 LocalAmbientSampleAvailable 不是 WeatherOperationalStatus.WithinLimits，不得填入放行证据。
- 如果无法取得可信的机场级 METAR/RVR/云底来源，天气运行状态保持 Unknown；不得使用附近飞机高度层的天气或外部不一致数据补造机场天气。

## 2026-12-17 · METAR/SPECI 解析与模拟器天气来源

- METAR/SPECI 文本解析必须独立于数据来源；解析器只结构化原始报告，不抓取天气、不推断缺失字段、不判断报告新鲜度，也不生成 WeatherOperationalStatus。
- DDHHMMZ 只包含日/时/分；没有可信参考日期时不得猜测年月或报告年龄。
- 未识别 token 必须保留为 UnparsedTokens；缺失的风、能见度、RVR、云底等字段保持 null。
- MSFS Coherent call index 虽列出 GET_METAR_BY_IDENT 和 GET_METAR_BY_LATLON，但 listener 文档为 Work In Progress；没有实机确认前不得将其作为生产天气接口。
- 不使用外部真实天气源替代模拟器天气；若模拟器内机场级 METAR 来源无法可靠获取，机场天气放行状态保持 Unknown。


## 2026-12-23 · 机场频率不再等待模拟器设施证据

用户明确要求机场频率也要写入，并质疑为何必须取得机场设施证据。频率编制与 MSFS 模拟器绑定是两项职责，此前把 `simAirportIdent` 必填当成频率计划前置条件是错误的耦合。

- 正式频率计划 schema v2 使用 `data/airport-catalog.json` 的项目机场记录 ID `airportRecordId` 识别机场，可以填写 `simAirportIdent`，但不要求它在频率计划中存在。
- 机场 DEL/GND/TWR/DEP/APP 席位及频率、城市终端引用和机场→终端→ACC 路线全部由项目原创编写。
- MSFS 2024 设施/场景标识继续由 `data/msfs-airport-mapping.json` 映射账本独立核验；未绑定不影响频率计划，但进入实机设施/COM 操作前仍须完成相应绑定。
- 不代表真实频率、真实扇区边界或 MSFS 实机验收。


## 2026-12-23 · 开发完成与电脑验证双轨

用户明确要求区分已经开发完成的功能和必须在电脑上验证的任务。清单的 ☑️ 现在只表示开发完成：实现、功能测试、本地兼容性/数据校验、技术文档、main 提交和 CI 证据齐备。

- Windows Host、MSFS 2024、真实 COM、豆包授权、云/短信、安装与网吧环境验证单独列入 `docs/PC_VERIFICATION.md`，不混入开发完成统计。
- 实机验证未完成时，开发项可以为 ☑️，但发布验收不通过；正式发布仍要求全部 AIRMAP/LIVE 发布前门禁通过。
- 不得用离线模拟、合成记录或未核实的实机结果勾选电脑验证任务。

## 2026-12-27 · MOD-39 离线参考账号的用户名入口与持久化边界

- 原有手机/邮箱注册登录的产品能力要求继续保留在 Core/未来云服务边界。
- 当前离线参考 Host 为降低操作负担，使用任意用户名作为登录、注册和找回密码的界面入口。该入口不发送短信或邮件，也不证明真实身份。
- 离线账号文件只保存随机盐和密码哈希等必要字段，不保存明文密码。可选的“记住用户名和密码”使用 Windows 当前用户 DPAPI，保护失败时不落盘。当前登录会话仍仅保存在进程内存中，真实云端、跨设备和 Windows/网吧行为必须通过 PC-16 验证。

## 2026-12-31 · 开源复用和取消运行时映射依赖

用户明确选择方案 A（AGPL 许可条件下直接复用代码）。保留唯一 main，项目程序采用 AGPL-3.0-or-later，独立素材/SDK/第三方依赖遵循各自权利。正常 MSFS 连接不加载历史映射账本；账本作为离线证据而非产品运行前提。地图使用实际模拟器机场身份，管制仍须匹配本项目原创席位；不将真实频率、第三方机场库或导航程序复制到项目。
