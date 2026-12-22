# 全国机场自动匹配与覆盖报告

## 目标

把 MSFS 2024 的世界机场设施清单映射到项目 270 条机场身份目录。自动化只负责设施身份匹配，不自动推断视觉地景安装情况，不导入 MSFS 或真实世界频率。

## 自动确认规则

自动确认规则版本：exact-name-china-country-icao-region-unique-v2。

必须同时满足：

1. 世界范围机场清单完整。
2. 每个 ICAO+Region 请求都有且只有一个完整设施根记录和完整结束结果。
3. 全部设施名称可读，设施 ICAO 与请求 ICAO 一致，坐标有效。
4. 目录机场名称与 MSFS 设施名称规范化后精确相同。
5. 该名称在 270 条目录中唯一，在完整 MSFS 设施清单中也唯一。
6. MSFS `COUNTRY` 字段明确属于中国。`REGION` 是 ICAO 区域标识，不是国家代码；必须为有效的两位 ASCII 字母，且与标准四字母 ICAO 标识的前两位一致，并且全局清单、机场根记录和结束记录的 ICAO+Region 组合键一致。
7. 如果目录的 SimulatorAirportIdent 已填写，必须与设施 ICAO 一致。
8. 该 ICAO+Region 没有被其他目录机场选中。

自动确认会把设施身份设为已核验，但视觉地景仍为 not-verified。几何能力来自设施记录，只有设施身份已核验的机场才进入覆盖报告中的几何统计。

## 不能自动确认的情况

| 情况 | 处理 |
|---|---|
| 扫描不完整、设施缺失、名称乱码或重复组合键 | 待处理，修复/重试扫描 |
| 国家或 Region 信息缺失/未知 | 保留唯一候选，待确认 |
| 明确的外国国家 | 冲突/歧义 |
| Region 缺失、格式无效或组合键不一致 | 待处理/待审核，不得把 Region 当成国家代码 |
| 目录 ICAO 与 MSFS ICAO 不一致 | 冲突/歧义 |
| 一个名称对应多个设施 | 冲突/歧义 |
| 完整扫描中没有精确名称 | 无精确候选，不代表机场不存在 |

人工审核只处理自动规则无法解决的冲突。现有审核服务保留审批/拒绝、审核人、UTC 时间、证据摘要和历史记录；自动核验结果也允许被审核人显式推翻。

## 证据与防止旧结论复用

每个机场保存原始 JSONL 的 SHA-256。该机场的证据摘要还绑定目录身份字段和自动规则版本。因此：
- 扫描内容变化会改变证据摘要；
- 目录机场名称、省份、民航地区或 SimulatorAirportIdent 变化也会改变摘要；
- 规则版本升级会改变摘要；
- 旧审核历史会被归档，不会静默套用到新证据。

账本加载时重新检查自动核验规则、选中设施的名称/国家/Region/ICAO、坐标、扫描完整性元数据及必需检查清单。

## 输出文件

运行：

~~~powershell
.\sdk\scan-airports.ps1
~~~

会生成：

- sdk/out/msfs-airport-scan.jsonl
- sdk/out/msfs-airport-mapping.generated.json
- sdk/out/msfs-airport-coverage-report.md
- sdk/out/msfs-airport-coverage-report.json

单独生成报告：

~~~powershell
dotnet run --project tools\ChineseAiAtc.AirportMapping\ChineseAiAtc.AirportMapping.csproj --configuration Release -- report --catalog data\airport-catalog.json --ledger sdk\out\msfs-airport-mapping.generated.json --output sdk\out\msfs-airport-coverage-report.md --json-output sdk\out\msfs-airport-coverage-report.json
~~~

报告包含总数、自动/人工核验、待处理/冲突/无精确候选、民航地区和省份分布、已核验设施的跑道/滑行道/机坪/停机位/廊桥几何数据，以及独立的视觉地景状态。

## 当前验收边界

仓库 270 条目录记录目前没有已填入的 SimulatorAirportIdent；因此只有在真实 MSFS 2024 扫描数据满足严格规则时，自动匹配才会产生结果。这不阻塞频率计划：频率表使用项目 airportRecordId，模拟器绑定是独立运行前步骤。此代码和 CI 不代表已经完成 Windows SDK 编译或实机扫描。原始基线账本保持 0/270；必须导入真实模拟器证据后才能更新覆盖数字。

## Automated verification status

- .NET CI run #49696628471: both Release builds succeeded with 0 warnings/errors; import, automatic-match and coverage-report CLI smoke tests passed; 265/265 Core tests passed.
- SDK portable CI run #49696628468: all portable checks and PowerShell scanner syntax parsing passed.
- The canonical baseline is still 0/270 verified because no live MSFS 2024 scan has been run in this environment.

## Current baseline report artifact

GitHub Actions run [#49696911466](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49696911466) generated and uploaded the current canonical baseline report as artifact nationwide-airport-coverage-baseline (Markdown + JSON). It confirms 270 catalogue rows, 0 verified facility identities and 270 pending. This does not represent a live MSFS scan.



## SimConnect 字段语义纠正（2026-12-16）

此前 v1 规则错误地把 `Region` 当成国家代码并要求其等于 `CN`。已按 Microsoft 官方 SDK 定义修正：`SIMCONNECT_DATA_FACILITY_AIRPORT.region` 是 ICAO 区域标识；机场设施数据另有独立的 `COUNTRY` 字段。新 v2 规则以 `COUNTRY` 确认中国，并要求 `REGION` 是两位字母 ICAO 区域代码、与标准四字母机场 ICAO 标识的前两位一致，且 inventory/root/result 复合键一致。旧 v1 自动核验规则不再使用。

官方依据：[SIMCONNECT_DATA_FACILITY_AIRPORT](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_data_facility_airport/)；[AIRPORT REGION / COUNTRY 字段](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/)。


## 本机地景包盘点

scan-airports.ps1 会调用 scan-scenery-packages.ps1，读取 MSFS 2024 UserCfg.opt 指向的安装包根目录，并盘点 Community/Community2024/Official/Official2020/Official2024/StreamedPackages。机场包候选 ICAO 来自包命名约定和 AirportServices/ICAO/ 路径；Package Order Hint 只在清单提供时使用。

输出 msfs-scenery-package-inventory.json 与 .md。目录存在不证明 VFS 已挂载，也不证明机场可视地景生效，因此不会自动核验 SceneStatus。


Package inventory implementation was validated in SDK portable CI run #49700837211. The fixture test checks Community2024 airport-package detection, Official2024 generic airport data classification, regional scenery classification, and the rule that folder presence does not verify VFS mount or visible scenery. Actual machine package inventory remains pending.


## 人工审核命令

设施身份人工审核（只允许审核当前账本中存在的候选；批准多候选时必须指定 ICAO|REGION 组合键）：

~~~powershell
dotnet run --project tools\ChineseAiAtc.AirportMapping\ChineseAiAtc.AirportMapping.csproj --configuration Release -- review-facility --catalog data\airport-catalog.json --ledger sdk\out\msfs-airport-mapping.generated.json --output sdk\out\msfs-airport-mapping.reviewed.json --airport-id CN-APT-0001 --decision approved --reviewer operator --selected-facility-key "ZBAA|ZB"
~~~

视觉地景人工审核（必须先有独立核验通过的设施身份；已确认默认/第三方可视地景时必须提供 package id）：

~~~powershell
dotnet run --project tools\ChineseAiAtc.AirportMapping\ChineseAiAtc.AirportMapping.csproj --configuration Release -- review-scene --catalog data\airport-catalog.json --ledger sdk\out\msfs-airport-mapping.reviewed.json --output sdk\out\msfs-airport-mapping.scene-reviewed.json --airport-id CN-APT-0001 --status third-party-scenery-verified --reviewer operator --evidence-file sdk\out\msfs-scenery-package-inventory.json --scenery-package-id vendor-airport-package --note "已在模拟器中核验机场画面"
~~~

review-scene 会对 evidence-file 计算 SHA-256，并保存证据路径、摘要、审核人、UTC 时间、Package ID 和备注。地景包目录清单本身不能证明画面生效；确认视觉地景时应提供能支持该结论的截图或其他实机证据。每次审核写入独立输出账本，不覆盖原始基线或输入账本。


### 无精确名称候选时的人工映射

先在完整扫描证据中搜索设施（支持 ICAO、Region、设施名称、城市/州和国家字段）：

~~~powershell
dotnet run --project tools\ChineseAiAtc.AirportMapping\ChineseAiAtc.AirportMapping.csproj --configuration Release -- search-facilities --scan sdk\out\msfs-airport-scan.jsonl --query "Beijing"
~~~

然后把搜索得到的 ICAO|REGION 组合键提交审核。必须使用生成该机场当前账本证据的同一份完整扫描文件；如果扫描文件改变，证据摘要校验会拒绝旧选择：

~~~powershell
dotnet run --project tools\ChineseAiAtc.AirportMapping\ChineseAiAtc.AirportMapping.csproj --configuration Release -- review-facility --catalog data\airport-catalog.json --ledger sdk\out\msfs-airport-mapping.generated.json --output sdk\out\msfs-airport-mapping.reviewed.json --airport-id CN-APT-0001 --decision approved --reviewer operator --scan sdk\out\msfs-airport-scan.jsonl --selected-facility-key "ZBAA|ZB" --note "人工核对中英文机场名称和地景包"
~~~

此路径只对 no-exact-name-candidate 开放，并要求全量扫描完整；人工选择会保存设施快照、当前扫描证据摘要、审核人、UTC 时间和审核备注。已被其他机场占用的设施不能重复分配。


### Package-type classification refinement — 2026-12-16
- The local package inventory now distinguishes GENERIC_AIRPORT and BESPOKE_AIRPORT core airport data, CUSTOM_AIRPORT_LIFE airport-service packages, third-party airport packages/patches, GENERIC_SCENERY core generic scenery, third-party local/world scenery and scenery patches.
- Exact-commit SDK portable CI [#49704331196](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704331196) passed the PowerShell parser and fixture test for Community2024 airport package, Official2024 generic airport data, CUSTOM_AIRPORT_LIFE and regional scenery classification.
- Exact-commit .NET CI [#49704331227](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704331227) passed both Release builds with 0 warnings/errors and 269/269 Core tests.
- This remains package inventory code/fixture verification; it is not a scan of the user's installed packages or proof of VFS mount/visible scenery.


## AIRMAP-003-O1 离线几何与审核一致性（2026-12-16）

- 全国扫描明细按 ICAO 和 ICAO+REGION 建索引。仅当同一 ICAO 在清单、根记录、结果中各唯一时才尝试补全缺失区域。重复、冲突、损坏和部分扫描继续阻止自动核验。
- 可选的机场根字段 `aprons` 只代表来源明确给出的独立机坪记录数。当前原生 Bridge 没有提供该字段，旧扫描及未提供计数的机场保留未知。不得用停机位、廊桥、包名、机场名称或地图外观推算。
- 覆盖报告仅汇总已核验身份。审核人否决已自动确认的设施后，清空当前几何、设施键与地景结论，保存原审核证据及历史。重新批准时按选中设施重新计算几何。
- 本更新不改变实机采集能力，不修改 270 条基线。


### AIRMAP-004-O1 · 核查待办

现有 `report` 命令的 Markdown 增加“核查待办”，JSON 新增 `followUp`。每项含 airportRecordId、airportName、matchStatus、sceneStatus、actionCode、action、missingGeometry。原 unresolvedAirports 保留。

- 未核验身份时每个机场一个动作。scan 统一采集，rescan 补扫，repair-names 检查编码，review 复核唯一候选，resolve 排查冲突，search 从完整扫描查其他名称，reconsider 核查拒绝原因，check-unavailable 复核不可用证据。
- 已核验身份后，scene 表示待查地景，geometry 逐项列出未知或部分几何。明确计数为零时记为无记录。待办数可能超过机场数，不能作为覆盖率或阶段完成依据。仅生成报告，不修改审核决定。

## AIRMAP-001-O1 · 中断恢复与证据隔离

- `-Resume` 校验 v2 快照、原始清单 SHA-256、Bridge 文件、批量大小和重新取得的全球清单。清单不完整时先恢复模拟器连接再试。快照损坏、旧格式、Bridge 或设施发生变化时先保留旧工作目录，再选择新输出路径或明确使用 `-Reset`。重置会删除原工作目录。若只变更地景细节而清单标识与坐标不变，须主动重新扫描。
- 每个成功批次独立保存 `.jsonl.ok.json`，绑定本次扫描 ID、原清单、Bridge、请求列表和结果文件。缺失或不一致时只重扫该批次。进度摘要 `checkpoint.json` 可重建。默认额外重试一次，`-RetryCount` 可设 0–3。
- 批次退出码非零、结果缺失、机场根记录不一致等都会阻止复用。失败输出保存在 `.failed` 和 `.error.json`，仅供排查，历史失败文件不代表当前状态。合并前复验摘要，只合并原清单及当前成功批次。未完成返回 2。初次清单无效或恢复前置检查失败时终止，不发布新结果，之前的输出不可当作本轮成功证据。
- 同一路径使用独占文件锁。临时文件写完后才替换目标。摘要用于检查一致性，不证明模拟器正在运行或视觉地景可见。

## 地景盘点结果判读

| ScanStatus | 含义与处理 |
|---|---|
| complete | 发现包，所识别的元数据检查通过。仍需单独核查挂载与可视地景。 |
| empty | 有可识别的包目录，但没有发现带清单文件的包。检查客户端是否使用其他目录或流式内容。 |
| partial | 部分目录读取失败，或包的 manifest、layout 缺失或异常。查看 Issues 和 Markdown 中的“需要检查的项目”。 |
| unavailable | 找不到有效配置、安装路径或受支持的包根目录。 |

不从损坏的 layout 中提取部分候选。服务包目录中的 airport-life 前缀不作为机场代码。包目录状态不影响已有设施身份，不改变地景审核结论。未发现可读取目录不等于游戏内没有机场。
