# 全国原创频率网络：机场、终端与区调

## 当前基线

2026-12-23 的正式 [frequency-plan.json](../data/frequency-plan.json) 为 **schemaVersion 2 / planVersion 0.3.0**，全部频率和拓扑均为项目原创模拟数据，未读取或导入真实民航频率、AIP、在线频率库、MSFS 内置机场频率字段。

| 项目 | 当前数量 |
|---|---:|
| 模拟管制大区 | 7 |
| 城市/服务区节点 | 267 |
| 机场 | 270/270 |
| 机场标准席位 | 1350（每场 DEL/GND/TWR/DEP/APP） |
| ACC 区调扇区 | 267 |
| 启用频率 | 1617（1350 机场席位 + 267 ACC） |
| 交接路线 | 2424（1890 机场/终端 + 534 区调） |
| 机场记录中的 `simAirportIdent` | 0/270（不阻塞频率计划） |

机场标准席位每个机场 5 个，全部启用；APRON、并席和席位停用仍属于后续席位配置（R02.03），当前没有把 APRON 混入 5 个标准席位。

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

每个机场有以下 5 个启用席位：

```text
放行 DEL → 地面 GND → 塔台 TWR → 离场 DEP → 城市 ACC
                                              ↓
到达：机场 ACC → 进近 APP → 塔台 TWR → 地面 GND
```

- 离场席 `DEP` 的交接目标是所属城市/服务区的 ACC 扇区。
- 到达时区调以 `ACC → APP` 有向手递进入城市终端进近；`APP` 再接入塔台。
- 每个城市/服务区节点的 `terminalPositionIds` 引用其下所有机场的 DEP/APP 席位；当前 267 个节点均有终端席位引用。
- 机场席位频率从 118.000 MHz 起按地区分配，25 kHz 步长、COM1；各机场/区调频率在同一模拟管制大区内不重复。全国机场端共有 285 个不同的 25 kHz 频道值，跨地区按规则复用；跨地区重复不构成同一区域冲突。
- 每个机场产生 7 条交接路线：DEL→GND、GND→TWR、TWR→DEP、TWR→GND、DEP→ACC、ACC→APP、APP→TWR。加上 534 条 ACC→ACC 路线，共 2424 条。

## 数据结构和兼容性

- `data/frequency-plan.schema.json`：正式 schema v2，`airports[].airportRecordId` 必填，`simAirportIdent` 可选。
- `data/frequency-plan.v1.schema.json`：旧 v1 结构保留；v1 机场行仍要求 `simAirportIdent`。
- `FrequencyPlanValidator` 接受 schema v1/v2；v2 校验 `airportRecordId` 必填及唯一，v1 仍校验模拟器标识。
- 频率验证继续检查 118.000–136.990 MHz、25 kHz 栅格、8.33 kHz 合法标称值、COM 设备、区域重复和合并席位声明。
- 项目样例 `data/frequency-plan.sample.json` 保持 v1 示例地位，不代表全国计划。

## 生成与验证

- 生成器：`tools/generate_national_frequency_plan.py`。只读取上述两份项目数据，输出正式模拟频率计划；不访问真实频率库。
- 当前 `FrequencyPlanValidator`：0 错误、0 警告。
- Core 数据测试覆盖：
  - 7 地区、267 城市节点、270 机场、1350 机场席位；
  - 机场使用项目 `airportRecordId`，没有模拟器标识也可以通过 v2 验证；
  - 各机场 5 个席位启用、25 kHz/COM1、频率合法；
  - 每个地区的机场+ACC 启用频率不重复；
  - 每个机场的 7 条交接路线、DEP/APP 与城市 ACC/终端引用；
  - schema v1 仍要求模拟器标识，schema v2 缺 `airportRecordId` 被拒绝。
- `FrequencyPlanCoverageReportBuilder` 与 `frequency-coverage` 命令现在对频率计划范围报告 270/270 机场、1350/1350 标准席位、1617 个有效频率、0 个未配置频率、0 错误/0 警告，阶段为“完整”。Host 的覆盖面板同时显示该频率计划覆盖和独立的机场设施映射覆盖（0/270 待实机核验）。
- 频率计划“完整”只表示主数据自洽；不表示 MSFS 2024 设施绑定、Windows Host、真实 COM 读写或实机验收完成。映射账本仍为 **0/270**。

## 边界与下一步

- 不把 `FrequencyPlanCoverageReportBuilder` 的“完整”解释为产品完成；MOD-03、MOD-04 的产品勾选仍需 Host/COM 兼容和实机验收等五项条件。
- 真实飞行计划逐段区调/频率覆盖仍按用户实际航线核对；枢纽图可达不能代替精确路线责任席证明。
- 下一步：APRON/并席（R02.03）、基于实际航线的逐段覆盖（R02.07/R17.04）、Host 读取正式计划、Windows/COM 实机兼容验证。
