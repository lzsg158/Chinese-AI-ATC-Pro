# 真实 ATC 管制区划与航线链数据层（阶段二 2-1）

本文件说明 `data/real-atc-airspace.json` 的数据格式、两层关系、解析规则和来源。当前只覆盖两条样板航线所需的现实管制单位顺序；其余航线保持未知，由解析器明确返回“不可用/待核实”，不编造管制链。本层只做数据与离线解析，不改 ATC 话术、Host 会话、UI 或现有频率计划。

## 1. 范围与边界

- 样板航线 1：北京首都 `CN-APT-0017`（ZBAA）→ 上海虹桥 `CN-APT-0074`（ZSSS）。
  - 北京放行 → 北京地面 → 北京塔台 → 北京离场 → 北京区调 → 济南区调 → 上海区调 → 上海进近 → 虹桥塔台 → 虹桥地面。
- 样板航线 2：广州白云 `CN-APT-0033`（ZGGG）→ 长沙黄花 `CN-APT-0035`（ZGHA）。
  - 广州放行 → 广州地面 → 广州塔台 → 广州离场 → 广州区调（多段内部移交）→ 长沙区调（多段内部移交）→ 长沙进近 → 长沙塔台 → 长沙地面。
- 项目机场 ID 只取项目机场目录（`CN-APT-...`）；解析器不把 ICAO 代码当成项目机场 ID。
- 管制单位名称按公开资料核对；只录入公开资料可核实存在的单位，不编造“廊坊区调”“石家庄区调”等不存在的单位。
- 频率为项目自有频点，取自 `data/frequency-plan.json` 未占用的 25 kHz 信道，来自项目原创数据而非真实 AIP 频率；不得导入真实 AIP 频率。
- 公开资料无法核实的官方扇区编号/边界不编造：`SEG-ATCAIR-*` 只是本层内部移交段 ID，对外显示名始终使用所属单位的真实名称。多段区调移交通过同一单位下多个内部段和不同频点表达。
- 界面与播报不得出现“项目模拟”“模拟频率”等字样；频率来源仅在本开发文档和数据注释中说明。
- 绝不修改 `data/frequency-plan.json` 与本层无关的 2A-2 模型/生成器；本层频率若与 2A-2 冲突，由校验器报告并拒绝生成管制链。

## 2. 模型与数据格式

`data/real-atc-airspace.json`（schemaVersion 1，planId `real-atc-airspace`，planVersion `0.1.0`，origin `project-authored-fictional`）包含：

| 字段 | 说明 |
| --- | --- |
| `units` | 管制单位/管理单位：`id`、`kind`、`realName`、`region`、`parentUnitId`、`sourceUrl`。`kind` 为 `Administration`/`ClearanceDelivery`/`Ground`/`Tower`/`Departure`/`Approach`/`AreaControl`；非管理单位的 `parentUnitId` 必须指向一个 `Administration` 单位。 |
| `frequencies` | 项目自有频点：`id`、`frequencyMHz`、`spacingKHz`、`origin`、`role`、`note`。本层使用 `project-authored-fictional`、25 kHz，频点不得与现有 2A-2 频率冲突，也不得使用保留频点。 |
| `segments` | 内部移交段：`id`、`unitId`、`frequencyId`、`note`。段 ID 不是官方扇区编号；段必须引用存在的单位与频点，每个段占用一个唯一频点。 |
| `routes` | 航线链：`id`、`originAirportId`、`destinationAirportId`、`sourceNote`、`segmentIds`（有序）。起降机场必须是项目机场 ID；链不得为空，不得重复段、不得自环，同一机场对不得重复定义。 |
| `unverifiedItems` | 未核实项清单（id/topic/reason），见第 7 节。 |

层级关系：`Administration`（地区空管局）→ 机场放行/地面/塔台/离场/进近/区调单位 → 内部移交段（`segment`）→ 航线有序段序列（`route`）。解析结果中的每个段给出单位显示名、单位类型、所属地区、父级单位、频率、频率来源以及下一段 ID；不把内部段 ID 当作对外扇区名。

## 3. 公开资料来源

每个单位在 `data/real-atc-airspace.json` 的 `sourceUrl` 中保存来源链接；下表按单位列出，链接内容以公开页面为准，链接失效时需复核而不是猜测。

| 单位/管理单位 | 类型 | 来源链接 |
| --- | --- | --- |
| 民航华北地区空中交通管理局、北京区调 | Administration / AreaControl | http://www.atmb.net.cn/ContentNew.aspx?newsid=14F6619AFB77482F |
| 民航华东地区空中交通管理局、上海区调 | Administration / AreaControl | http://www.atmb.net.cn/SecondContent.aspx?detailid=99A98358E35A5207&areanum=0F223829DD0748A8 |
| 民航中南地区空中交通管理局、广州区调 | Administration / AreaControl | http://www.atmb.net.cn/SecondContent.aspx?detailid=F1AD99D40D9B8F9F&areanum=A2FD7EFFA8CA72F1 |
| 北京放行 | ClearanceDelivery | https://www.vatprc.net/zh-cn/docs/aerodromes/ZBAA |
| 北京地面 | Ground | http://caacnews.com.cn/1/5/202204/t20220426_1343288_wap.html |
| 北京塔台 | Tower | https://www.bcia.com.cn/airportkgxwxqy/11462/11462_c7712505cdf748fda0c80237c7742bba.html |
| 北京离场 | Departure | http://caacnews.com.cn/1/3/202507/t20250729_1389156_wap.html |
| 济南区调 | AreaControl | http://caacnews.com.cn/1/3/202003/t20200313_1295465.html |
| 上海进近 | Approach | http://ats.atmb.net.cn/UploadFiles/20200908115047800.pdf |
| 虹桥塔台 | Tower | http://www.atmb.net.cn/SecondContent.aspx?detailid=AD7DF307C9A1F3BA&areanum=0F223829DD0748A8 |
| 虹桥地面 | Ground | http://fuwu.caacnews.com.cn/1/2/202604/t20260424_1394649.html |
| 广州放行 | ClearanceDelivery | https://news.cnr.cn/native/gd/kx/20251028/t20251028_527410233.shtml |
| 广州地面 | Ground | http://caacnews.com.cn/1/3/202510/t20251028_1390906.html |
| 广州塔台 | Tower | http://www.atmb.net.cn/ContentNew.aspx?newsid=0DB1F1383229BE4C |
| 广州离场 | Departure | http://caacnews.com.cn/1/3/202510/t20251031_1390993.html |
| 长沙区调 | AreaControl | http://www.atmb.net.cn/ContentNew.aspx?newsid=4B5F7EFE37EE4876 |
| 长沙进近 | Approach | http://caacnews.com.cn/1/3/202411/t20241122_1382962.html |
| 长沙塔台 | Tower | http://caacnews.com.cn/1/5/202501/t20250116_1384380.html |
| 长沙地面 | Ground | http://caacnews.com.cn/1/3/202305/t20230511_1367259.html |

## 4. 校验器（`RealAtcAirspaceValidator`）

入口：`RealAtcAirspaceValidator.Validate(AtcAirspacePlan? plan, FrequencyPlan? existingFrequencyPlan = null)`，返回 `AtcAirspaceValidationResult(IsValid, Issues)`。校验离线执行、无网络/文件/时间依赖；发现以下情况拒绝生成管制链：

- 空/缺失计划、schema/origin 非法，单位/航线/段 ID 重复，真实名称为空，来源链接不是公开 http(s) 链接；非管理单位父级不存在或不是 `Administration`。
- 把城市级 ACC 冒充现实区调：拒绝 ID 形如 `ACC-CN-CITY*`、名称含“城市级/服务区”、来源指向 frequency-plan/city-node 等内部网络数据的单位（`CITY_ACC_IMPERSONATION`）。
- 频率越界、非 25 kHz 对齐、重复、保留频点、非项目原创来源，以及与现有 2A-2 全部机场与 ACC 频点冲突（`FREQUENCY_CONFLICTS_WITH_2A2_PLAN`）；同一频点不得被多个段复用。
- 航线/段引用缺失、空链、重复段、自环、重复航线，或起降机场不是 `CN-APT-...` 项目机场 ID（`ROUTE_EMPTY_CHAIN`、`ROUTE_AIRPORT_ID_NOT_PROJECT` 等）。
- 其他稳定问题代码包括 `AIRSPACE_PLAN_MISSING`、`SCHEMA_VERSION_UNSUPPORTED`、`PLAN_ID_MISSING`、`PLAN_VERSION_MISSING`、`PLAN_ORIGIN_NOT_PROJECT`、`PLAN_DISCLAIMER_MISSING`、`UNIT_ID_MISSING`、`UNIT_KIND_INVALID`、`UNIT_NAME_MISSING`、`UNIT_NAME_FORBIDDEN_TEXT`、`UNIT_REGION_MISSING`、`UNIT_SOURCE_INVALID`、`UNIT_PARENT_NOT_FOUND`、`UNIT_PARENT_NOT_ADMIN`、`UNIT_PARENT_CYCLE`、`DUPLICATE_UNIT_ID`、`SEGMENT_UNIT_NOT_FOUND`、`SEGMENT_FREQUENCY_NOT_FOUND`、`SEGMENT_ADMIN_UNIT_FORBIDDEN`、`DUPLICATE_SEGMENT_ID`、`FREQUENCY_OUT_OF_RANGE`、`FREQUENCY_GRID_INVALID`、`FREQUENCY_ORIGIN_NOT_PROJECT`、`RESERVED_FREQUENCY`、`DUPLICATE_FREQUENCY_ID`、`DUPLICATE_FREQUENCY_VALUE`、`FREQUENCY_ASSIGNED_MULTIPLE_TIMES`、`ROUTE_NULL`、`ROUTE_SEGMENT_NOT_FOUND`、`ROUTE_DUPLICATE_SEGMENT`、`ROUTE_SELF_LOOP`、`ROUTE_ADMIN_UNIT_FORBIDDEN`、`DUPLICATE_ROUTE_ID`、`DUPLICATE_ROUTE_ENDPOINT_PAIR` 等。

## 5. 解析器（`RealAtcRouteResolver`）

入口：

```csharp
RealAtcRouteResolution Resolve(
    AtcAirspacePlan? plan,
    string? originAirportId,
    string? destinationAirportId,
    FrequencyPlan? existingFrequencyPlan = null)
```

成功时返回 `Status = Available`、`RouteId`、起降项目机场 ID、有序 `Segments`（`Sequence`、`SegmentId`、`UnitId`、`UnitKind`、`DisplayName`、`Region`、`ParentUnitId`、`FrequencyMHz`、`SpacingKHz`、`FrequencyOrigin`、`HandoffToNextSegmentId`）和空问题列表。解析规则：

1. 起降项目机场 ID 缺失 → `AIRPORT_PROJECT_ID_REQUIRED`。
2. 输入不是 `CN-APT-...` 项目机场 ID（例如 ICAO）→ `AIRPORT_ID_NOT_PROJECT`，不猜编号。
3. 计划为 null → `AIRSPACE_PLAN_MISSING`。
4. 计划校验失败 → `AIRSPACE_PLAN_INVALID` 并附校验问题，不返回部分链。
5. 该起降机场组合未包含在数据中 → `ROUTE_NOT_VERIFIED`，状态 `Unavailable`，消息明确“不可用/待核实”，不编造链。
6. 成功时严格按 `segmentIds` 顺序输出，不重新排序；多段区调（如广州区调两段、长沙区调两段）各自输出独立段和频率，并与下一段建立 `HandoffToNextSegmentId` 链接。
7. 相同输入在相同数据下结果确定；不访问网络、Bridge、COM、MSFS、文件或第三方机模；不更改现有 2A-2 频率计划或 ATC 引擎。

## 6. 与 2A-2 频率计划的关系

- `data/frequency-plan.json`（2A-2）是项目服务区网络：7 个模拟地区、267 个城市/服务区的城市级 ACC、270 个机场及项目原创虚构频率/席位/交接路线；其中 ACC 是项目服务区网络中的“城市级 ACC”，**不是现实区调**，不得作为本层现实管制链来源。
- 本层 `real-atc-airspace.json` 是独立的现实管制单位/航线链数据源，只服务两条已核实样板航线；不修改、不覆盖、不生成 2A-2 的频率计划、模型或生成器。
- 本层频率只选 2A-2 未占用信道并避开保留频点；校验器在加载现有频率计划时检查冲突，冲突就报告，不写入 `frequency-plan.json`。
- 本层通过项目机场 ID 与机场目录关联，不依赖 PC-01 扫描、MSFS 地图映射、Bridge/COM 或网络；未知航线返回明确不可用，后续由 ATC 层决定人工引导/兜底策略。

## 7. 未核实项清单

当前数据 `unverifiedItems` 明确记录：

- `UNV-01` 官方区调内部扇区编号与边界：公开资料未给出可核对的官方扇区编号/边界；本层只用内部段 ID，不对外宣称官方扇区。
- `UNV-02` 真实 AIP 频率：按项目边界不导入真实 AIP 频率，使用不与 2A-2 冲突的项目自有频点。
- `UNV-03` 放行/地面/离场席位与合并席位细则：公开报道可核对主要单位存在，但完整席位合并、开放时间与扇区化细则仍待官方资料核实。
- `UNV-04` 程序、航路、高度与雷达引导：本层只覆盖单位/扇区/交接顺序。
- `UNV-05` 其余机场与航线：只录入两条样板航线所需数据，其他机场/航线保持未知并按未覆盖返回不可用/待核实。

来源页面与未核实项应在后续任务中持续复核；在获得可核对的官方资料前，不扩展其他航线、不补齐官方扇区编号或边界、不替换为真实 AIP 频率。
