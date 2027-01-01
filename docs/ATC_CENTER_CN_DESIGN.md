# 国内区调（Center / Area Control）实现方案

> 状态：设计稿（未实现）。适用对象：`Chinese-AI-ATC-Pro` 本插件。
> 现有约束沿用 `docs/ATC_AIRSPACE.md`：频率为项目自有（非真实 AIP 分配）；内部移交段 ID 不对标官方扇区编号/边界；不编造官方资料未公布的内容，未确认项进 `unverifiedItems`。

## 1. 目标

把现有“逻辑段链式”的区调，做成可用的**国内区调**：

1. 起飞离场后，离场管制把飞机移交给所在地区区调（Area Control Center，界面显示“北京区调 / 济南区调 / 上海区调”）。
2. 巡航/下降中，沿航路（或雷达引导后的实际航迹）判定当前所在区调扇区；跨区调边界（或到达移交点）时，触发相邻区调之间的移交：新席位呼号 + 频率 + 复诵 + 保持旧频等待。
3. 进入终端区后，由区调移交给进近。
4. 全程使用中国国内话术与米制高度层，而非英尺/FL 模板。

范围外（本期不做）：真实 AIP 频率库、VATSIM 联机、扇区席位合并的真实规则（只做可配置的扇区→席位映射）。

## 2. 现状盘点（已有骨架，不需要重写）

| 现有件 | 位置 | 能直接用的部分 | 缺什么 |
|---|---|---|---|
| `AtcStation.Center` | `Models/AtcEnums.cs` | 席位枚举、意图识别“区调”→ Center | — |
| `AtcAirspacePlan/Unit/Segment/Route` | `Models/AtcAirspaceModels.cs` | 单位/频率/段/航线模型 | 无扇区几何、无高度层、无 FIR |
| `RealAtcAirspaceValidator` / `RealAtcRouteResolver` | `Services/` | 校验（频率冲突、冒充城市级 ACC、未核实航线）；按 起降机场 解析段链 | 只有 2 条样板航线（ZBAA→ZSSS、ZGGG→ZGHA） |
| `CenterBoundaryV2` | `Services/CenterBoundaryV2.cs` | 相邻段同 RadioUnit、同间隔、不同频率；确认点必须等于当前 leg 的 ToFixId；禁止跳过中间段 | 触发只看 leg 索引，不看坐标/高度 |
| `RadioHandoffSessionV2` | `Services/` | 移交会话状态（提议/等待/接受/超时） | 需要接入“位置/高度”触发与“跨扇区”判定 |
| `FlightPhaseStateMachine` | `Services/FlightPhaseStateMachine.cs:70-72` | Climb→Departure、Cruise/Descent→Center、Approach→Approach | 无 Departure→Center、Center→Approach 迁移 |
| `AtcResponseEngine` / `SeatPhraseologyLibrary` | `Services/` | Center 中文名“区域管制”、英文 “Center” | 高度只有英尺；无区调专用句式与米制 |
| `SimBriefRouteModels.MetricLevelTensOfMeters` | `Models/SimBriefRouteModels.cs:35` | 已能读米制高度层 | 未接入话术与复诵校验 |

## 3. 数据模型（新增，不破坏 schema v1）

新增文件：`data/cn-center-airspace.json`（schemaVersion 2），或把 v1 升级为含以下节点的 v2。建议独立文件，避免动现有 2 条已核实航线。

```jsonc
{
  "schemaVersion": 2,
  "planId": "cn-center-airspace",
  "origin": "project-authored-fictional",   // 频率仍为项目自有
  "disclaimer": "仿真用途；扇区几何为项目自绘简化边界，不代表官方边界与编号。",
  "fir": [                                  // 飞行情报区（名称公开，仅作归属）
    { "id": "FIR-ZBPE", "name": "北京飞行情报区", "region": "CN-N",
      "rings": [[[lon,lat],...]] }
  ],
  "sectors": [
    {
      "id": "SEC-BJ-ACC-01",
      "unitId": "UNIT-ZBACC",               // 对应 units[] 中的 AreaControl 单位
      "displayName": "北京区调",
      "firId": "FIR-ZBPE",
      "stratum": "low",                      // low / high
      "floorM": 0, "ceilingM": 12500,
      "rings": [[[lon,lat],...]],
      "labelPoint": [lon, lat],
      "handoffPoints": [                     // 可选：与哨兵点绑定的边界移交点
        { "fixId": "RENOB", "toSectorId": "SEC-SH-ACC-02" }
      ],
      "verified": false, "sourceNote": "项目自绘"
    }
  ],
  "fixes": [ { "id": "RENOB", "lat": 0.0, "lon": 0.0 } ],
  "frequencyOverrides": []                   // 可选：扇区→频率，未配则回落到现有 segment 频率
}
```

设计要点：

- **扇区 = 单位(unitId) + 几何(rings) + 高度带(floorM..ceilingM)**。`unitId` 复用现有 `AtcAirspaceUnit{Kind=AreaControl, RealName}`，显示名优先 `RealName`（如“北京区调”），没有则 `displayName`。
- **不写官方扇区编号**：`SEC-*`、`SEG-ATCAIR-*` 都是内部 ID；`verified=false` 的扇区不对外显示编号，只显示区调名。
- **频率只来自现有 `frequencies[]`**（项目自有 25 kHz 间隔，且经过 `FREQUENCY_CONFLICTS_WITH_2A2_PLAN` 校验）。不为扇区另造频率；如一个扇区需要独立频点，从项目自有频点表里分配并登记冲突检查。
- **高度带单位统一用米**（与国内层表一致），内部换算只用于英尺界面/复诵提示。

## 4. 新增服务：`CenterSectorLocator`（几何判定）

仿 LocalTC/WilcoATC 的 point-in-polygon，保持与仓库风格一致（纯 Core、可单测、无外部依赖）。

- 预处理：每个扇区计算 bbox、经纬度环（经度已归一化）、面积；`List<SectorShape>`。
- `Locate(lat, lon, altitudeM, assignedAltitudeM, isClimbing)`：
  1. 高度：爬升/下降中用**已分配高度**判层（避免逐层乱交），否则用当前高度；再回退到巡航高度。
  2. 用 bbox 粗筛 → ray-casting（中国范围不跨日界线，按普通处理；保留 +360 归一化以防未来跨区）。
  3. 同层重叠时取**面积最小**者（更具体扇区）；同面积按 `handoffPoints` 最近者。
  4. 返回 `SectorMatch { SectorId, UnitId, DisplayName, FrequencyMHz, Stratum, Source }`。
- 无几何命中时返回 `null`，由上层按“路由段链 → 最近区调单位（仅名称，不编扇区号）”降级，并标 `unverified`。
- 缓存键：`(round(lat,2), round(lon,2), altitudeBandIndex)`，避免每帧重算。

配套：`CenterAirspaceJson` 加载器与 `CenterAirspaceValidator`（沿用 `RealAtcAirspaceValidator` 模式）：

- `rings` 闭合、点数 ≥3、`floorM < ceilingM`、`labelPoint` 在环内；
- 同层重叠必须同 `unitId`（或明确父子扇区关系）；
- `unitId` 必须存在且 `Kind == AreaControl`；
- 每个 `toSectorId` 必须存在；
- 扇区频率必须命中 `frequency-plan.json` 未占用信道且不与 2A-2 冲突；
- 校验失败项进 `unverifiedItems`，不阻塞加载（与现有设计一致）。

## 5. 移交触发与状态机

### 5.1 路由段链仍为权威

- 有 `RealAtcRouteResolver` 结果（已核实 2 条样板航线）时，按段链推进，几何仅作校验/日志：若几何判定与段链不一致，记录 `LOCATOR_DISAGREES_WITH_ROUTE`，以段链为准。
- 未覆盖航线（Resolver 返回 Unavailable）：用 `CenterSectorLocator` 按位置链路走；不得凭空编造未核实的区调单位链。

### 5.2 三处迁移要补齐

1. **离场 → 区调**：在 `FlightPhaseStateMachine` 增加 `Climb → Center` 迁移；触发条件二选一：到达 SID 终点/离场区边界，或几何上离开进近/离场扇区进入 Center 扇区。由 `RadioHandoffSessionV2` 发起“联系 XX区调 FREQ”。
2. **区调 → 相邻区调**：沿用 `CenterBoundaryV2`（相邻段、同 RadioUnit、同间隔、不同频率、确认 fix = 当前 leg ToFixId）。新增触发条件：
   - 前方距离/时间门限：`distanceToBoundaryNm <= GS * HANDOFF_LEAD`，`HANDOFF_LEAD` 取 120–240 s，由 `hash(callsign + sectorId)` 固定（确定性、可复现）；
   - 或已到达 `handoffPoints[].fixId` 且该 fix 为当前 leg 终点。
   - 触发只在当前无未完成复诵、无等待中的移交时发生。
3. **区调 → 进近**：下降进入终端区（距离目的地 40 nm 左右或过最后移交点）时移交；否则区调继续引导。

### 5.3 防护规则（做成纯函数，单测覆盖）

| 规则 | 默认值 | 来源借鉴 |
|---|---|---|
| 航段内无确认点的边界切换等待 | 30 s 确认区间 | LocalTC `SECTOR_DWELL_S=30` |
| 目标扇区驻留过短则跳过 | `< 240 s`（航程跨 4 分钟以下不交） | WilcoATC `SHORT_SECTOR_S=240` |
| 刚交出去又切回需冷却 | 600 s | WilcoATC `BACK_AGAIN_S` |
| 空管保持旧频等待时长 | 120 s | LocalTC `HANDOFF_LISTENING_S` |
| 未收到复诵时重复提议间隔 | 90 s | WilcoATC `REOFFER_AFTER_S` |
| 无几何数据时的兜底最长驻留 | 1200 s | LocalTC `SECTOR_MIN_S` |
| 判层优先用已分配高度 | 始终 | WilcoATC |

这些常量集中放 `CenterHandoffRules`（新文件），不散落在字符串逻辑里。

### 5.4 边界与席位

- 跨区调移交只允许相邻单位（`CenterBoundaryV2.ResolveAirspace` 已有此约束）；不允许 A→B→A 跳过中间段。
- 扇区 → 频率：优先 `frequencyOverrides`，否则按现有 segment 频率；如一个区调单位多个扇区共用一个频率，仍视为同 RadioUnit 的有效移交（`CenterBoundaryV2` 要求不同频率时，需将其放宽为“同单位不同扇区允许同频，只显示扇区名/席位名变化，不产生调频动作”）。
  - 注意：这是对现有 `CenterBoundaryV2` 的一个明确扩展点，需单独在 `HandoffV2ContractValidator` 增加“同频跨扇区”分支并补测试。

## 6. 国内话术与米制高度

### 6.1 区调常用句（中文）

- 首次联系：`{callsign}，{区调名}，雷达已识别，保持 {高度层}。`
- 上升/下降：`{callsign}，上升到 {高度}米，保持。` / `下降到 {高度}米，保持。`
- 移交：`{callsign}，联系{目标区调} {频率}。`
- 应答：`联系{目标区调} {频率}，{callsign}。`（复诵校验目标一致）
- 移交后新席位：`{callsign}，{区调名}，保持 {高度层}。`
- 高度单位澄清（已有）：`请重复报告高度，并说明单位是英尺还是米。`

接入点：`AtcResponseEngine`（`.BuildAltitudeReply` 增加米制分支）、`SeatPhraseologyLibrary`（Center 条目加国内句式）、`AtcPhraseologyTemplateService`（若存在模板层）。英文话术保留现有 Center 模板，仅调用方切换。

### 6.2 米制高度层

- 国内高空区调使用米制层。标准层表以 CAAC 公布为准，代码**不内建“猜”的表**：从 `SimBriefRouteModels.MetricLevelTensOfMeters` 或路线数据读入；没有时按英尺回复（现状），不要硬套国外 500 m 表。
- 校验规则：回复中的高度必须可换算回 `assignedAltitudeFeet`（±30 m 容差），复诵不一致触发重新询问。
- 单位切换：以 `AltitudeReference`（Feet/Metres）保存在会话里，由进近/区调交接时更新；TTS 读“米”而不是“英尺”。

## 7. 数据来源与合规边界

- 单位名称：公开资料（民航局/地区空管局公开信息），来源写 `sourceUrl`。
- 飞行情报区名单（名称公开，仅作归属字段，不作为几何依据）：北京 ZBPE、沈阳 ZYSH、上海 ZSHA、广州 ZGZU、兰州 ZLHW、昆明 ZPKM、乌鲁木齐 ZWUQ、三亚 ZJSA。
- 扇区几何：本期用**项目自绘简化边界**（标 `verified=false`），或在取得许可后引入 VATSIM/SimAware 数据并保留 CC BY-SA 署名；不得复制官方 AIP 边界资料。
- 频率：严禁导入真实 AIP 频率；继续用项目自有频点并过冲突校验（`frequency-plan.json`、2A-2 规则）。

## 8. 实施里程碑（建议顺序）

- **M1 数据与校验**：新增 `Models/CenterAirspaceModels.cs`、`Services/CenterAirspaceJson.cs`、`Services/CenterAirspaceValidator.cs`、`data/cn-center-airspace.json`（先放 3–5 个自绘扇区：北京/济南/上海 东段 + 广州/长沙 段，供 2 条样板航线跑通）；测试 validator 全部分支。
- **M2 几何服务**：`Services/CenterSectorLocator.cs`（bbox + ray-casting + 高度带 + 爬升用已分配高度 + 缓存），纯单测（矩形/嵌套/重叠/高度边界/无命中）。
- **M3 触发与移交**：`Services/CenterHandoffRules.cs`；扩展 `FlightPhaseStateMachine` 与 `RadioHandoffSessionV2` 的 Center 触发；`HandoffV2ContractValidator` 增加“同频跨扇区”分支；用 2 条样板航线做离线走查。
- **M4 话术与米制**：`AtcResponseEngine` 米制分支 + 复诵校验；`SeatPhraseologyLibrary` 国内区调句式；`MetricLevelTensOfMeters` 接入（缺数据回退英尺）。
- **M5 覆盖扩展与验证**：扩充 `real-atc-airspace.json` 航线（逐条核实后标 valid）；`RouteCoverageValidator` 回归；跑 `dotnet test`；更新 `docs/DEVELOPMENT_STATUS.md` 与未验证项清单。

## 9. 测试与验收

- 单元：点面判定、跨 0° 经线、高度带边界（floor 含/ceiling 不含）、爬升用已分配高度、最短扇区跳过、回切冷却、复诵超时重提议、同频跨扇区移交、米制换算与容差、频率冲突校验。
- 集成（无 MSFS 可跑）：用 mock 轨迹沿 `ROUTE-REAL-ZBAA-ZSSS` 每 1 s 推进，断言移交序列恰为 北京区调→济南区调→上海区调，且无重复/跳过；`ROUTE-REAL-ZGGG-ZGHA` 多段同逻辑。
- 验收门槛：2 条既有样板航线全程通过；新扇区 `verified` 仍为 false 时界面不显示扇区号；`dotnet test` 全绿；live MSFS 验证保持 `NOT_RUN` 标注，不隐瞒。

## 10. 已知风险

- `CenterBoundaryV2` 的“不同频率”约束与“同单位多扇区同频”冲突，需要明确放宽分支，否则国内简化扇区无法移交。
- 区调几何与路由段链双源，可能不一致；以段链为准并记录差异，避免用户看到“位置在 A 扇区但被交给 B”。
- 米制层表若从外部数据缺失，不要编造标准层；留回退英尺路径并在诊断中显示原因。
