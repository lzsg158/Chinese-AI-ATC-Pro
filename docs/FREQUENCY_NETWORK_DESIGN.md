# 全国原创频率网络：机场、终端与区调

## 当前基线

2026-12-23 的正式 [frequency-plan.json](../data/frequency-plan.json) 为 **schemaVersion 2 / planVersion 0.4.0**，全部频率和拓扑均为项目原创模拟数据，未读取或导入真实民航频率、AIP、在线频率库、MSFS 内置机场频率字段。

| 项目 | 当前数量 |
|---|---:|
| 模拟管制大区 | 7 |
| 城市/服务区节点 | 267 |
| 机场 | 270/270 |
| 机场逻辑席位 | 1620（每场 DEL/APRON/GND/TWR/DEP/APP） |
| 机场标准席位 | 1350（每场 DEL/GND/TWR/DEP/APP） |
| 机场通信组 | 1350（每场 5 组，APRON 与 GND 共用） |
| ACC 区调扇区 | 267 |
| 启用频率 | 1617（1350 个机场通信组 + 267 个 ACC） |
| 交接路线 | 2964（2430 条机场/终端 + 534 条区调） |
| 机场记录中的 `simAirportIdent` | 0/270（不阻塞频率计划） |

每场六个逻辑职责都保留；当前项目默认把 APRON 与 GND 合为同一通信组，二者都启用、使用同一 COM1/25 kHz 频率并双向声明 `combinedWithPositionIds`。机场标准席位仍按每场五个必需席位统计，APRON 是额外的逻辑席位，不丢失也不冒充独立频率。

## 机场频率不再等待 MSFS 设施证据

用户于 2026-12-23 明确要求机场频率也要写入，不得把 MSFS 设施证据作为频率编制的前置条件。此前把 `simAirportIdent` 必填与频率计划绑定是两项职责的错误耦合，现已分开：

- **频率计划**按项目机场目录 ID `airportRecordId` 识别机场，安排原创席位、频率和交接路线。
- **模拟器绑定账本** `data/msfs-airport-mapping.json` 继续独立核验 MSFS 2024 设施/场景标识；未验证不影响频率计划。
- schema v2 要求 `airportRecordId`，`simAirportIdent` 可为空；schema v1 兼容保留，v1 机场仍要求模拟器标识。
- 机场名称、民航地区、城市/服务区归属来自 `data/airport-catalog.json` 与 `data/city-node-candidates.json`；频率仍全部项目原创。

## 城市/服务区与区调

- 85 个候选城市标签（覆盖 88 个已核验城市关联机场）继续使用。
- 其余 182 个没有已验证城市标签的机场，各建立一个项目定义的 `CN-CITY-SVC-*` 服务区节点。
- 每个城市/服务区节点有 1 个 ACC 区调扇区，共 267 个。
- ACC 频率按项目规则从 130.000 MHz 起、25 kHz 步长、COM1，267 个频率全局唯一，范围 130.000–136.650 MHz。
- 区调网为七地区枢纽—辐射加七枢纽环：北京、沈阳、上海、广州、成都、西安、乌鲁木齐。枢纽、辐射和环边都是项目原创设计，不是真实扇区边界声明。

## 机场席位与交接

项目当前默认采用“机坪合并”席位策略：APRON 与 GND 是同一通信组中的两个逻辑席位，其余 DEL/TWR/DEP/APP 各自独立。每个机场有 6 个逻辑席位、5 个通信组。

```text
放行 DEL → 机坪 APRON → 地面 GND → 塔台 TWR → 离场 DEP → 城市 ACC
                                                              ↓
到达：城市 ACC → 进近 APP → 塔台 TWR → 地面 GND → 机坪 APRON
```

- `APRON` 与 `GND` 都启用、使用同一 25 kHz/COM1 频率，并双向互列；`GND→APRON` 和 `APRON→GND` 都是逻辑交接边，共频不跳过进出机坪的许可和复诵条件。
- 离场席 `DEP` 的交接目标是所属城市/服务区的 ACC 扇区。
- 到达时区调以 `ACC → APP` 有向手递进入城市终端进近；`APP` 再接入塔台。
- 每个城市/服务区节点的 `terminalPositionIds` 引用其下所有机场的 DEP/APP 席位；当前 267 个节点均有终端席位引用。
- 机场通信频率从 118.000 MHz 起按地区分配，25 kHz 步长、COM1；同一模拟管制大区内的机场通信组和 ACC 频率不重复。全国机场通信组共有 285 个不同的 25 kHz 频道值，跨地区按规则复用；跨地区重复不构成同一区域冲突。
- 每个机场产生 9 条交接路线：DEL→APRON、APRON→GND、GND→TWR、GND→APRON、TWR→DEP、TWR→GND、DEP→ACC、ACC→APP、APP→TWR。加上 534 条 ACC→ACC 路线，共 2964 条；其中机场/终端路线 2430 条。

## 数据结构和兼容性

- `data/frequency-plan.schema.json`：正式 schema v2，`airports[].airportRecordId` 必填，`simAirportIdent` 可选。
- `data/frequency-plan.v1.schema.json`：旧 v1 结构保留；v1 机场行仍要求 `simAirportIdent`。
- `FrequencyPlanValidator` 接受 schema v1/v2；v2 校验 `airportRecordId` 必填及唯一，v1 仍校验模拟器标识。
- 频率验证继续检查 118.000–136.990 MHz、25 kHz 栅格、8.33 kHz 合法标称值、COM 设备、区域重复和合并席位声明。
- 合并组新增校验：成员必须属于同一机场、都启用、双向互认，并使用相同的频率、间隔和 COM 设备；错误组不会被当作普通重复频率接受。对应错误码包括 `COMBINED_POSITION_AIRPORT_MISMATCH`、`COMBINED_POSITION_DISABLED`、`COMBINED_POSITION_NOT_MUTUAL` 和 `COMBINED_POSITION_FREQUENCY_MISMATCH`。
- 项目样例 `data/frequency-plan.sample.json` 保持 v1 示例地位，不代表全国计划。

## 生成与验证

- 生成器：`tools/generate_national_frequency_plan.py`。只读取上述两份项目数据，输出正式模拟频率计划；不访问真实频率库。
- 当前 `FrequencyPlanValidator`：0 错误、0 警告。
- Core 数据测试覆盖：
  - 7 地区、267 城市节点、270 机场、1620 个逻辑席位、1350 个机场通信组；
  - 机场使用项目 `airportRecordId`，没有模拟器标识也可以通过 v2 验证；
  - 各机场 5 个通信组启用、25 kHz/COM1、频率合法；APRON/GND 共频且双向互认；
  - 每个地区的机场通信组+ACC 启用频率不重复；
  - 每个机场的 9 条交接路线、DEP/APP 与城市 ACC/终端引用；
  - schema v1 仍要求模拟器标识，schema v2 缺 `airportRecordId` 被拒绝；
  - 单边合并、频率不一致、合并组包含停用席位会被拒绝。
- `FrequencyPlanCoverageReportBuilder` 与 `frequency-coverage` 命令现在对频率计划范围报告 270/270 机场、1350/1350 标准席位、1620 个逻辑席位、1350 个机场通信组、1617 个有效频率、0 个未配置频率、0 错误/0 警告，阶段为“完整”。Host 的覆盖面板同时显示该频率计划覆盖和独立的机场设施映射覆盖（0/270 待实机核验）。
- 频率计划“完整”只表示主数据自洽；不表示 MSFS 2024 设施绑定、Windows Host、真实 COM 读写或实机验收完成。映射账本仍为 **0/270**。

## 边界与下一步

- 不把 `FrequencyPlanCoverageReportBuilder` 的“完整”解释为产品完成；MOD-03、MOD-04 的产品勾选仍需 Host/COM 兼容和实机验收等五项条件。
- 真实飞行计划逐段区调/频率覆盖仍按用户实际航线核对；枢纽图可达不能代替精确路线责任席证明。
- 下一步：基于实际航线的逐段覆盖（R02.07/R17.04）。当前已合入 FormalFrequencyRouteResolver 离线子范围：由调用方提供每段 ACC 责任席，再按正式计划校验机场链、并席、频点、交接边和问题码；仍缺航路点/扇区自动解析、实际飞行计划导入、Host/COM 和实机兼容验证。APRON/GND 当前为项目默认合并；后续可按机场显式配置改为独立 APRON 或 DEL/APRON/GND 地面合并，但不得破坏双向、同频、启用和同机场约束。
