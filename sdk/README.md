# MSFS2024 遥测与受控模拟调频

`ChineseAiAtcBridge.exe` 是独立的 Windows x64 辅助进程，从 MSFS2024 官方 SimConnect 接口读取遥测和机场设施。机场全世界清单使用 `SimConnect_RequestAllFacilities`，要求 MSFS 2024 SimConnect SDK 1.4.1 或更新版本（Sim Update 3+）。默认只读，不读 EFB，不访问外部航空数据库或真实频率资料。唯一写入例外是下文宿主私有标准输入管道的受控模拟器活动 COM 调频，不涉及现实无线电。

## 开发机验证

在已安装 **MSFS2024** SDK 的 Windows 机上打开 Visual Studio 2022 的 x64 Native Tools PowerShell：

```powershell
.\sdk\build.ps1 -SdkRoot 'C:\MSFS 2024 SDK' -OutDir '.\out'
.\out\ChineseAiAtcBridge.exe ZGGG
```

可用 `MSFS2024_SDK` 代替显式路径。编译前脚本会检查官方头文件中的 `SimConnect_RequestAllFacilities`，以及 CommBus 接收所需的事件 ID、接收结构、列表基类、订阅函数和分包字段；缺少任一项即停止，不使用替代头文件或模拟定义。编译器和头文件均使用官方安装；不链接 SimConnect.lib，构建后检查 Bridge 不存在静态 SimConnect DLL 依赖。普通玩家启动游戏后一键连接，Bridge 动态加载游戏自己的运行组件；无须安装开发 SDK 或复制 DLL。脚本不下载、不上传，也不打包或发布 SDK。仓库内的 `sdk/build.tests.ps1` 使用隔离的合成头文件验证这些前置检查会拒绝缺失定义；它不是官方 SDK 编译，也不证明模拟器运行兼容。启动模拟器进入实际飞行再读取输出，用 Ctrl+C 停止。无参数时只读遥测。一个辅助进程只请求一个机场；需要换机场时，宿主应先关旧进程/管道，再开新进程。宿主应持续读管道，在停止时关闭读端并等待进程退出；超过宿主的有界等待应终止该隔离进程。启动失败不能用模拟数据伪装连接成功。

<a id="live-facility"></a>
## 飞行中读取单个机场（R05.03）

仅适用于 `ChineseAiAtcBridge.exe <ICAO>`。无参数遥测、离线扫描、`--airport-inventory`、`--airport-facility` 及批量扫描保持原工作方式。无需向模拟器写入电台或自动驾驶数据来恢复设施。

1. 收到连接回执及有效飞机遥测后发起请求，每次至多等待 15 秒。请求失败、超时、结束时缺行或列表不一致、端点越界、缺滑行点或路径时，分别在 1 秒、3 秒后再试，单代次最多 3 次。重试由事件循环检查时钟，不在等待期间阻塞遥测。SDK 定义失败或单次缓存超限直接降级。
2. `facilityRetry` 输出 ICAO、generation、requestId、attempt 和 reason。重试使用新请求号并清空旧行，迟到包不补齐新请求。每个尝试最多缓存 100,000 行、16 MiB JSON 正文。只在收到完整结束且核对行数及索引后输出本次行，最后发 `facilityResult`。终态 partial 或 unavailable 不发布残缺行。
3. 主程序须按进程实例、generation、requestId、ICAO 隔离缓存，以同次结果为准并复核区域与设施身份。换机、重新定位、加载飞行、遥测失效、断线或中途结束时丢弃未提交行和旧引导。已在管道中的单行可能晚到，不能跨代次使用。更换机场仍由宿主重开相应会话。
4. `facilityResult.taxiData` 为 records-present、missing 或 unknown。即便最终缺滑行数据，只要其余列表完整仍可保留其他已核验记录。端点只检查负值与明显超出点、机位两个集合的范围。存在记录不能证明路网可走，仍需核实地景、端点类型、权限及实际连通性。欠缺证据时停用相关滑行提示。
5. 专用线程写标准输出，控制消息优先，阻塞时仅保留最新待发遥测，序号可能跳跃。设施行逐行发送，可与遥测交错。接收端须持续排空并检查数据时效。管道完全堵塞时不能保证数据到达。控制消息积压超过 512 条或输出失败时关闭当前隔离连接。退出最多先等 500 ms，再请求 Windows 取消同步写并再等 500 ms，宿主仍须限制进程退出等待时间。

## 进程输出

标准输出每行一个 JSON 对象；不存在逗号拼接的 JSON 数组。飞机标题和设施标识中的非 ASCII 字节以问号保留可识别的诊断文本，不当作严格机体身份。宿主应按连接进程实例隔离 `seq` 和 `generation`，两者不是跨进程 ID。同一辅助进程内，换机标题、加载飞行、显式定位变化或遥测恢复可提升代际。宿主还需自行判断接收时间，并丢弃旧进程残留的消息。

- `type: connection`：连接状态。只有收到 SDK 的打开回执才报告 `connected`。无回执 15 秒退出，无有效遥测 6 秒报告 `telemetry_stale`；暂停或加载也可能产生采样停顿，不能仅凭这个状态断言串线或断开。可选的用户呼号读取不可用时只报告 `user_callsign_unavailable`，不阻止必要遥测注册。
- `type: telemetry`：`lat/lon` 是地理度；`altitudeFt` 为高度表指示，`geometricFt` 为模拟器的飞机位置高度，`aglFt` 是高出地表的高度，`localTerrainFt` 仅为飞机当前位置的地表高度。该点不证明向前整条航迹净空。地速 `groundSpeedKt`、垂直速度 `verticalFpm` 和接地 `onGround` 为模拟器观测。 `headingDeg` 为机头真航向；`trackDeg` 从连续实际位置推算真航迹，首帧、静止、暂停、掉样或不合物理的跳点时为 `null`，不拿机头航向填补。 `paused`、`simRate` 是各自 SDK 事件的结果，未知时为 `null`。天气读取是独立请求；除 `pressureAltitudeFt`、`barometerHpa`、`barometerStd`、`ambientPressureHpa` 外，还输出 `ambientWindVelocityKt`、`ambientWindDirectionDegTrue`、`ambientVisibilityM`、`ambientTemperatureC`、`ambientPrecipRateMm` 和 `ambientPrecipStateMask`。`weatherSampleLat/Lon`、`weatherObservedElapsedSeconds`、`weatherAgeSeconds` 标识采样位置、采样时刻和 Bridge 输出时的样本年龄；Host 另以本机单调时钟限制接收后的有效期。`callsign` 是可选的本机 `ATC ID`（作为可选 STRING32 字段并入每秒遥测定义，并保留独立 STRING32 请求作为补充；未取得、读取不可用或机型/飞行重置时为 `null`）。该字段只供 Host 标识本机会话，不是交通、气象或许可证据。`flightSequence` 是同一 Bridge 进程内的飞行/机型序列（初值 1，`FlightLoaded` 或机型标题变化时递增，进程重启后重新开始）；Host 必须结合连接进程实例使用，不能把它当作跨进程持久飞行 ID。所有单项范围无效时输出 `null`，不以默认值补齐。
- `type: facility`：`icao` 是请求标识，`kind` 指记录种类，`index` 是该类的 SDK 列表索引。采集了下表这些字段，不从 SDK 读取或导入机场现成频率。
- `type: facilityResult`：`icao`、`region`、`status`、`reason`。`region` 是本次请求/机场根记录返回的区域标识，用于与全局清单中的 ICAO+Region 组合键对应。 `complete` 仅代表收到了同一请求的结束事件且各请求列表索引数量全部吻合；它不能证明第三方场景存在未定义的设施，也不能替代几何和语义检查。 `partial` 是缺少可信结束/部分记录、异常或到达 15 秒上限；`unavailable` 表示没有可用行。应先缓存再按结果启用；不能用不完整的滑行拓扑签发滑行或跑道穿越许可。场景报告零条滑行道，不代表可以自行猜造滑行道。

| kind | 主要字段 |
| --- | --- |
| airport | `reportedIcao`（须和请求相同）、`lat/lon`、`elevationM`、`elevationFt`、`closed`、八类列表数量 |
| runway | 中心点 `lat/lon`、场景标高 `elevationM/elevationFt`、`headingDeg`、`lengthM/widthM`、主副端号及方向后缀、关闭及起降可用标志 |
| start | `lat/lon`、`elevationM/elevationFt`、`headingDeg`、`number/designator/startType`；不是默认精确着陆门槛 |
| approach | `approachType/runwayNumber/runwayDesignator`、`fafIcao/fafRegion/fafHeadingDeg/fafAltitudeM`；程序资料不能证明某机当前建立 LOC/GS |
| taxiPoint | `pointType/orientation/biasXM/biasZM`，保存原始本地米制偏移，保留普通/跑道等待/ILS 等待类型 |
| taxiPath | `pathType/widthM/start/end/nameIndex/runwayNumber/runwayDesignator`，索引按 SDK 类型解析，关闭路段不能当正常通路 |
| parking | `parkingType/pointType/name/suffix/number/headingDeg/radiusM/biasXM/biasZM`，停机类型本身不是有廊桥证明 |
| taxiName | `name`，按列表索引引用 |
| jetway | `parkingGate/parkingSuffix/parkingSpot`，原始引用不能代替第三方机场关联验证；没有可靠匹配则标为未知，不猜廊桥 |

## 受控模拟器调频

正常会话中的遥测增加可空的 `com1Khz`、`com2Khz`、`transmitRadio`、`com1StandbyKhz`、`com2StandbyKhz`、`com1Available`、`com2Available`、`com1Status`、`com2Status`、`com1SpacingMode`、`com2SpacingMode`、`com1RadioSequence`、`com2RadioSequence`、`com1StandbyCommandMapped`、`com2StandbyCommandMapped`、`com1SwapCommandMapped`、`com2SwapCommandMapped`、`radioCommandInputAvailable`、`radioSettlementSupported`。活动/备用频率是 SimConnect 实测整 kHz 读数，不能可靠转为整 kHz 时保持未知；不拿四舍五入的 8.33 kHz 载波冒充有效读数。`transmitRadio` 只由 COM1/2/3 三路实际发射选择唯一确定，不把双接收当发射，不知道通道时不会猜。三路发射读数分开请求；一路缺失不妨碍保留另一路的活动读数，但会阻止自动调频。备用读回、`COM AVAILABLE`、`COM STATUS`、`COM SPACING MODE` 和电台序列独立订阅，各自超过两秒、无效或缺失均按 `null`/未知处理；缺失字段不会被活动频率或默认值补齐。

宿主通过仅有单一写者和读者的私有标准输入管道发送 ASCII 行。控制台、文件输入和全球机场采集模式不接受写入。没有有效命令不写模拟器。支持三条受限命令：

```
TUNE <id> <generation> <radio> <expectedCurrentKhz> <targetKhz>
STANDBY <id> <generation> <radio> <expectedActiveKhz> <expectedStandbyKhz> <targetKhz>
SWAP <id> <generation> <radio> <expectedActiveKhz> <expectedStandbyKhz>
```

- `id` 为每个辅助进程严格递增的正整数；`generation` 是刚收到的遥测代际；`radio` 为 1 或 2。宿主不可为通过命令而虚构当前频率、电台能力、间隔、通道、序列或代际。桥接独立检查飞机和三路电台观测均为两秒内、接通并在飞行状态、未暂停且确实离地、实际唯一发射电台及旧频率均吻合。
- `TUNE` 使用 `COM_RADIO_SET_HZ` / `COM2_RADIO_SET_HZ`，只改活动频率，不写备用频率；目标必须为 118.000–136.975 MHz 的 25 kHz 网格。它保留既有回读规则：只有同代际的新活动频率回读等于目标才清除在途命令，不生成 V2 独立结算。
- `STANDBY` 使用 `COM_STBY_RADIO_SET_HZ` / `COM2_STBY_RADIO_SET_HZ` 设置备用频率，`SWAP` 使用 `COM_RADIO_SWAP` / `COM2_RADIO_SWAP` 交换主备。二者除 TUNE 的基础守卫外，还要求两秒内的备用读回和 `COM AVAILABLE`/`COM STATUS`/`COM SPACING MODE`、电台可用、状态为 0、频道间隔为 0、对应 SDK 事件映射成功且目标符合 25 kHz 网格。缺字段、不支持、事件未映射或状态/间隔不符均拒绝，不退回活动频率写入，不操作 COM3。
- 回执格式为 `{"type":"radioResult","id":1,"generation":1,"status":"accepted","reason":"submitted_wait_for_readback"}`。`accepted` 只表示 SimConnect 已接收设置请求，不是电台成功调频。原生没有实现这些事件的机模、用户主动改频或收到异步异常，都不能据此宣告成功。桥接一次只允许运行一个未完成写请求；取消或未知回执不能由宿主重发在途写入。
- `STANDBY`/`SWAP` 只在同一代际收到新的活动/备用后态、且对应 `com1RadioSequence`/`com2RadioSequence` 严格大于发送基线时产生独立最终结算，格式为 `{"type":"radioSettlement","id":1,"generation":1,"kind":"standby","radio":1,"sequence":7,"activeKhz":118050,"standbyKhz":118025,"settledAtUtc":"2026-12-28T12:00:00.000Z"}`。`kind` 为 `standby` 或 `swap`；结算是精确后态证明，不是 `accepted` 的推导。TUNE 仍没有该独立结算行。
- 格式无效返回 `denied`，无法关联的消息 ID、代际均为 0。其他拒绝返回真实请求 ID、代际及原因。服务只处理有界长度和有限字节，不等待丢失的换行。事件/订阅使用 128–139，避开既有活动频率、交通、天气与身份事件。

离线检查：`g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/pushback_protocol_test.cpp -o /tmp/yunji-pushback && /tmp/yunji-pushback`（推出命令严格解析）；`g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/radio_protocol_test.cpp -o /tmp/yunji-radio && /tmp/yunji-radio`。覆盖管道碎片/超长行、重复/乱序消息、未知/双选/三号发射电台、二号发射许可、地面/暂停/离线、过期、换代、手动改频、在途调频、STANDBY/SWAP 严格字段、备用/metadata 新鲜度、能力/状态/间隔拒绝、序列前进与最终结算。Windows 私有管道、真实 MSFS 和机模事件响应仍需原生验证。参考 MSFS2024 官方[活动 COM 变量](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simvars/aircraft-simvars/aircraft-radio-navigation-variables/)和[活动 COM 设置事件](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/key-events/aircraft-radio-navigation-events/)。

## 机场目录全量采集

```powershell
.\out\ChineseAiAtcBridge.exe --airport-inventory
```

此模式不启动遥测请求，也不读机场频率。它调用 MSFS 2024 新增的 [SimConnect_RequestAllFacilities](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_requestallfacilities/)，请求世界范围内的机场设施清单，不受飞机当前位置影响。旧的 `SimConnect_RequestFacilitiesList_EX1` 只返回现实气泡缓存附近的设施，不用于全国扫描。此程序不请求 VOR、NDB 或航点，也不读取机场频率。注意：世界范围设施清单只证明模拟器设施数据库有记录，**不等于证明某个第三方/默认可视化机场场景已安装并正确渲染**；可视场景仍需单独验证。

- 单条 `type: airportInventory`：`source=MSFS2024_SIMCONNECT`、`icao`、`region`、`lat/lon`、`elevationM/elevationFt`、`packetIndex/rowIndex`。它保留 1–8 位英文数字标识；区域可以未提供。全国自编频率工具应按自身服务范围筛选，不用该行认证设施详情。
- 返回一条终止记录 `type: airportInventoryResult`：`status`、`reason`、`expectedPackets`（未知时为 `null`）、`receivedPackets`、`reportedRows`、`validRows`、`invalidRows`、`rejectedPackets`。已收到的包必须使用同一请求、总包数一致、每个包序号齐全且无重复，所有机场行均有效，才报告 `complete` 并返回 0。 `partial` 或 `unavailable` 返回非零，客户端不能发布该快照为全量；45 秒等待到期不补造缺包。MSFS 2024 机场清单单行按固定偏移解码（Ident[9]@0、Region[3]@9、Latitude@12、Longitude@20、Altitude@28），支持 36/40/41 字节步长（41 字节为 36 数据 + 5 尾部填充；不得使用编译器 `sizeof` 作为行宽）；其余步长或尾部填充长度一律整包拒绝。未逐个请求经纬度以外的地面设施，记录也不证明三方机场覆盖范围。
- 同一机场标识可以出现在不同地区或场景，目录保留原始记录。全国分配工具必须保留地域诊断，不可将单独的 ICAO 标识当成整个世界唯一数据库键。

单机场详细设施查询（只读，不启动遥测）：

```powershell
.\\out\\ChineseAiAtcBridge.exe --airport-facility <ICAO>
```

该模式调用 `SimConnect_RequestFacilityData`，输出机场名称（`name64`）、区域（`region`）、城市/州（`cityState`）、国家（`country`）以及跑道、滑行道节点/路径、停机位、廊桥等设施记录，收到结束事件后退出。可选 `REGION` 用于消除同 ICAO 标识的歧义；应优先使用全局清单对应行返回的 region。机场名称、城市和国家字段支持有效 UTF-8，按 JSON Unicode 转义输出。非法、截断或无法确认的编码使用替换字符，名称含替换字符或问号时禁止自动核验。设施标识仍按 ASCII 规则检查。仅在完整扫描满足严格身份规则后自动核验，其他情况保留待处理状态。请求定义明确不包含 `FREQUENCY`，不得从 MSFS 导入任何机场频率。

`
## 全国机场详细设施批量采集

单次启动 Bridge、复用同一个 SimConnect 会话，按 manifest 顺序逐个请求机场设施详情：

~~~text
ZBAA|CN
ZGGG|CN
ZXYZ|
~~~

每行格式为 ICAO|REGION；region 允许为空。同一 ICAO 在不同 region 下是不同请求，重复的 ICAO+Region 组合会被拒绝。批量模式为每个机场分配独立 request ID，避免上一个请求的迟到事件串入下一个机场；每个机场仍有独立的 15 秒超时，失败机场输出自己的 facilityResult，不伪装为完整。

~~~powershell
.\out\ChineseAiAtcBridge.exe --airport-facility-batch .\out\airport-batch.txt
~~~

### 一键全国扫描与账本导入

在 MSFS 2024 已进入飞行会话、Bridge 已按本机官方 SDK 编译后，从仓库根目录执行：

~~~powershell
.\sdk\scan-airports.ps1
~~~

脚本会：
1. 请求并验证世界范围机场清单；不完整时停止详情请求。
2. 按 ICAO+Region 生成唯一批次 manifest，通过 Bridge 批量读取详情。
3. 每 100 个设施请求保存一个批次片段和检查点；失败批次最多重试一次。
4. 合并原始 JSONL 证据，并调用 .NET 8 导入工具更新 270 条映射账本。
5. 将生成账本写到 sdk\out\msfs-airport-mapping.generated.json，不会覆盖仓库中的基线 data\msfs-airport-mapping.json。

恢复中断的同一份清单：

~~~powershell
.\sdk\scan-airports.ps1 -Resume
~~~

丢弃旧检查点并重新请求一份机场清单：

~~~powershell
.\sdk\scan-airports.ps1 -Reset
~~~

仅生成 JSONL、不运行账本导入：

~~~powershell
.\sdk\scan-airports.ps1 -SkipLedgerImport
~~~

### 中国大陆候选设施扫描（仅证据采集）

只关心大陆机场时，可以避免逐个请求全球机场设施：

~~~powershell
.\sdk\scan-airports.ps1 -MainlandCandidates -NoAutoBuild
~~~

官方 `SimConnect_RequestAllFacilities` 仍返回全球机场清单，不支持国家参数。脚本完整保留清单及 SDK 原始计数，随后只请求实际 ICAO 或 Region 以 ZB/ZG/ZH/ZJ/ZL/ZP/ZS/ZU/ZW/ZY 开头的候选设施。前缀依据 [ICAO APAC ANP Vol I, Table AOP I-1，中国机场示例，2026-03](https://www.icao.int/sites/default/files/APAC/Documents/edocs/ATM/APAC-ANP-Volume-I_Updated_March-2026.pdf)；这是筛选条件而非国别或完整机场覆盖证明，不导入频率、程序或 ICAO 映射。

默认独立写入 `sdk/out/msfs-airport-mainland-candidates.jsonl`，并记录 `airportInventoryScope`。仅候选行进入原有设施请求身份及坐标校验。恢复须同时指定 `-MainlandCandidates -Resume`，核对原始证据哈希、相同候选范围及重新枚举的候选指纹；不能与全球扫描混用。范围模式不运行账本自动导入和地景包盘点；即使候选批次全部成功，全球设施扫描门禁仍拒绝自动核验。未筛到、非标准编号或国别不清的机场不能因此认定不存在。

恢复模式要求相同的 Bridge、BatchSize 和机场清单。它会先重新枚举全局清单，核对设施标识、区域、坐标和标高，忽略数据包顺序，仅在一致时复用此前的详情。-Reset 才会创建新快照。扫描原始数据、分批片段、错误日志和检查点保存在 msfs-airport-scan.jsonl.work 目录。即使部分批次失败，脚本也会保留证据；导入器会把全体机场维持为待处理状态，而不会根据不完整扫描生成无匹配结论。

如果全局清单未提供 region，但唯一的机场详细根记录/结果提供了 region，导入器只在该 ICAO 于 inventory、root、result 三处均唯一时补齐内部组合键；无法唯一判定时不做推断。


~~~bash
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/inventory_test.cpp -o /tmp/yunji-airport-inventory && /tmp/yunji-airport-inventory
~~~` 验证离线包边界、乱序、缺包、行长、行错误、重复和完成判断。此测试未连接真实 MSFS2024。

## 验证边界

`g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/wire_test.cpp -o /tmp/yunji-wire && /tmp/yunji-wire` 只验证离线协议、航迹和列表完整性逻辑。原生验收还必须使用官方 SDK 编译，并采集真实模拟器输出，核对 1 倍/2 倍、暂停和恢复、换机、关闭以及一个默认机场和一个第三方机场的设施。未取得该证据前，不把 Linux 测试算作 Windows 或 MSFS 实测。

官方参考：[SimConnect SDK](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/simconnect-sdk/)、[设施定义](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/)、[请求飞机数据](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/events-and-data/simconnect_requestdataonsimobject/)、[系统事件](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/general/simconnect_subscribetosystemevent/)。


## 全国机场映射 JSONL 导入约定

- 全国设施清单中的每一行 `airportInventory` 使用 `icao + region` 作为设施组合键；不要只按 ICAO 去重。
- 单机场详情的根记录（`type=facility, kind=airport`）包含 `name64`、`region`、`cityState`、`country` 和几何组计数。
- `facilityResult` 同时输出 `icao` 与 `region`，以便导入器把根记录和请求结束状态可靠配对。
- 只有 `facilityResult.status=complete` 且根记录/结束事件完整匹配的详情才可作为候选证据。包含问号或 Unicode 替换字符的名称不得用于自动匹配。
- 完整全国扫描要求：全局机场清单完整；每个清单设施都取得完整详情；ICAO+Region 唯一；每个名称均可读。缺少任何一项时，导入器不得把未命中的机场标成“确认不存在”。

## 自动匹配与全国覆盖报告

批量扫描完成后，导入器按以下严格条件自动确认设施身份：

1. 全量机场清单完整；所有设施请求均有完整结束记录，ICAO+Region 组合键唯一，设施名称可读，坐标有效。
2. 目录机场名称与 MSFS 设施名称规范化后精确一致，且在目录和设施清单中都唯一。
3. MSFS `COUNTRY` 字段明确属于中国。`REGION` 是 ICAO 区域标识，不是国家代码；自动核验要求它是两位 ASCII 字母、与标准四字母机场 ICAO 标识的前两位一致，并且在全局清单、机场根记录和结束记录之间保持同一 ICAO+Region 组合键。
4. 如果目录记录已有 SimulatorAirportIdent，则必须与 MSFS 设施 ICAO 一致。
5. 选中的 ICAO+Region 设施不能被其他目录机场重复占用。

只有全部满足才标记为自动核验。国家或 ICAO Region 缺失/格式无效/与 ICAO 标识前缀不一致时保留唯一候选供审核；明确外国国家、目录 ICAO 冲突或多个候选会标记歧义；扫描不完整则保持待处理。自动核验记录规则版本、逐项检查和原始扫描 SHA-256；每条机场的证据摘要还包含对应目录身份字段，目录变更后旧自动核验不会被错误复用。

运行 sdk/scan-airports.ps1 时，账本导入后会自动生成：

- sdk/out/msfs-airport-mapping.generated.json：独立映射账本。
- sdk/out/msfs-airport-coverage-report.md：中文全国覆盖报告。
- sdk/out/msfs-airport-coverage-report.json：结构化覆盖数据。

也可以单独生成报告：

~~~powershell
dotnet run --project tools\ChineseAiAtc.AirportMapping\ChineseAiAtc.AirportMapping.csproj --configuration Release -- report --catalog data\airport-catalog.json --ledger sdk\out\msfs-airport-mapping.generated.json --output sdk\out\msfs-airport-coverage-report.md --json-output sdk\out\msfs-airport-coverage-report.json
~~~

报告按民航地区和省级行政区统计设施身份匹配、自动/人工核验、待处理、冲突、跑道/滑行道/停机位/廊桥几何数据，以及独立的视觉地景状态。几何统计只计入已核验设施身份；设施记录不等于视觉地景已安装。



> 字段语义依据：Microsoft 官方 SDK 将 `SIMCONNECT_DATA_FACILITY_AIRPORT.region` 定义为 ICAO region；机场设施定义另有独立的 `COUNTRY` 字段。因此禁止将 `Region` 与 `CN` 国家代码比较。参见 [airport facility structure](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_data_facility_airport/) 和 [AIRPORT REGION / COUNTRY members](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/)。



## MSFS 2024 本机地景包盘点

运行全国设施扫描时会自动调用 sdk/scan-scenery-packages.ps1；也可以单独运行：

~~~powershell
pwsh -NoProfile -File .\sdk\scan-scenery-packages.ps1
~~~

默认生成：

- sdk/out/msfs-scenery-package-inventory.json
- sdk/out/msfs-scenery-package-inventory.md

脚本从 MSFS 2024 UserCfg.opt 读取 InstalledPackagesPath，扫描 Community、Community2024、Official、Official2020、Official2024 和 StreamedPackages。它只读取包目录中的 manifest.json 与 layout.json，不修改、不复制模拟器文件。

机场 ICAO 候选仅从官方机场包命名约定（company-airport-ICAO-...）及包内 AirportServices/ICAO/ 路径提取。若存在 Package Order Hint，则按官方类型区分核心机场数据包、第三方机场覆盖包和区域/全球地景包；缺少该字段时保持未知分类，不凭目录来源猜测。

重要限制：本地文件夹存在不等于包已在 VFS 挂载，也不等于机场可视地景已生效。输出中的 MountState 固定为 unknown，SceneVerificationStatus 固定为 not-verified。该清单只是机场场景人工审核的候选证据，不会自动改变 270 条机场账本的视觉地景状态。

Microsoft 官方依据：
- [MSFS 2024 VFS 包目录与 UserCfg.opt](https://docs.flightsimulator.com/msfs2024/retail/devmode/menus/tools_info/virtual-file-system/virtual-file-system-information/)
- [manifest.json、layout.json 和包结构](https://docs.flightsimulator.com/msfs2024/flighting/introduction/using-the-sdk/)
- [机场包与地景 Package Order Hint](https://docs.flightsimulator.com/msfs2024/flighting/sdk-tools/package-tool/package-tool-xml-properties/)
- [机场包命名约定](https://docs.flightsimulator.com/msfs2024/flighting/devmode/editors/project-editor/the-project-editor/)
- [AirportServices 按 ICAO 组织的路径](https://docs.flightsimulator.com/msfs2024/flighting/content-configuration/environment/living-world/airport-services/airport-services/)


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



## 一键启动全国机场扫描

从安装了 MSFS 2024 SDK 的 Windows 电脑上，打开 Visual Studio 2022 的 x64 Native Tools PowerShell，然后运行：

~~~powershell
pwsh -NoProfile -File .\sdk\scan-airports.ps1 -SdkRoot "C:\MSFS 2024 SDK"
~~~

如果 Bridge 尚未编译，脚本会自动调用 build.ps1；如果已编译则直接使用。也可以设置 MSFS2024_SDK 环境变量后省略 -SdkRoot。中断后使用 -Resume 续扫；需要清空旧检查点重新开始时使用 -Reset。-NoAutoBuild 可关闭自动编译。

扫描需要 MSFS 2024 正在运行并处于可响应 SimConnect 的状态。完整世界设施清单和逐机场设施详情可能耗时较长；工作目录和检查点会保存在输出 JSONL 文件旁边。脚本不会因为部分批次失败就伪造完整覆盖率。


The automatic bridge-build orchestration and CLI review commands have passed hosted CI. This does not verify the local MSFS 2024 SDK installation or a live simulator session.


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


Package order hints are classified conservatively: GENERIC_AIRPORT/BESPOKE_AIRPORT are core airport data, CUSTOM_AIRPORT_LIFE is airport services, CUSTOM_AIRPORT and airport patch hints are third-party airport packages, GENERIC_SCENERY is core generic scenery, and CUSTOM_LOCAL_SCENERY/CUSTOM_WORLD_SCENERY plus scenery patch hints are third-party scenery. Missing hints remain unclassified.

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


## R03.04 · 备用频率与电台能力遥测

正常遥测增加 `com1StandbyKhz`、`com2StandbyKhz`、`com1Available`、`com2Available`、`com1Status`、`com2Status`、`com1SpacingMode`、`com2SpacingMode`、`com1RadioSequence`、`com2RadioSequence` 和独立命令映射标志。备用频率按秒请求 `COM STANDBY FREQUENCY:1` / `:2`，按 Hz 接收一个 FLOAT64，沿用活动频率的整 kHz 校验；能力 metadata 分别采样 `COM AVAILABLE`、`COM STATUS`、`COM SPACING MODE`。单路同步注册或请求失败会报告 `radio_standby_unavailable`/`radio_metadata_unavailable`，另一侧及原有活动频率、发射选择订阅继续运行。

缺值、无效报文、无法可靠表示为整 kHz 的载波及超过两秒的旧值均输出 `null`。旧版 Bridge 缺少字段时也按未知处理。暂停状态改变、重置飞行或切换机型时清除缓存。各侧数据独立采样，遥测行不能证明主备同时更新、飞行员手调或交换成功；命令结果必须等待相应的独立结算与新鲜后态。

## IRadioController 兼容性边界

当前 SDK Bridge 提供 TUNE、STANDBY、SWAP 三条受限命令，并由 Host.Core 的 `LiveBridgeRadioControllerV2` 通过真实 Bridge 传输封装为 `IHostRadioControllerV2`；生产组合仅在显式调用 `HostRadioHandoffComposition` 或打开 `MainWindow` 显式入口时安装，默认 Host 仍为 `controller=null` 的失败关闭路径：

- TUNE 使用 `COM_RADIO_SET_HZ` / `COM2_RADIO_SET_HZ`，只写活动频率；STANDBY 使用对应 `COM_STBY_RADIO_SET_HZ`，SWAP 使用 `COM_RADIO_SWAP`/`COM2_RADIO_SWAP`，均需严格守卫、能力 metadata、映射和独立最终结算。
- COM1/2 支持活动/备用读写及主备交换；COM3 仅观察发射选择，没有频率读写。
- 守卫只接受 25 kHz 网格且要求飞机离地；不支持据此宣称 8.33 kHz 或地面阶段转频可用。SDK 事件未映射、电台不可用、状态或频道间隔不符的目标机模安全拒绝。
- accepted / submitted_wait_for_readback 仅表示事件提交；宿主必须等待独立 `radioSettlement` 和同代际、序列前进的新鲜活动/备用观测。取消、断连或代次/纪元变化保留未结算写入阻塞，不重发。
- 未完成真实 Windows 私有管道、机模事件响应、音频/TTS 与 MSFS 2024 实机验证；不把离线组合测试当作实机验收。

官方接口参考见 MSFS 2024 [Key Events Index](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/key-events/key-events-index/) 和 [Radio Navigation SimVars](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/aircraft-simvars/aircraft-radio-navigation-variables/)。


### R01.10 · Bridge ambient weather observation

Normal telemetry now includes an optional, independently sampled ambient-weather block: `weatherSampleLat`, `weatherSampleLon`, `weatherObservedElapsedSeconds`, `weatherAgeSeconds`, `ambientWindVelocityKt`, `ambientWindDirectionDegTrue`, `ambientVisibilityM`, `ambientTemperatureC`, `ambientPrecipRateMm`, and `ambientPrecipStateMask`, alongside the existing pressure fields. Each value is range-checked independently; unavailable or invalid values remain `null`. The .NET Host exposes a typed `LatestWeather` observation bound to process instance, generation and telemetry sequence, and rejects stale/unlocated samples. The Host also expires a sample using its own monotonic receive clock.

**Safety boundary:** these are raw ambient SimVars at the user-aircraft sample position, not airport METAR, RVR or certified weather observations. Microsoft documents `AMBIENT VISIBILITY` as ambient particle visibility, so it must not be treated as meteorological runway visibility. A sample taken while the aircraft is away from an airport is not that airport's weather. No cloud-base or runway-specific weather field is asserted. These observations do not populate `WeatherOperationalStatus` or approve a clearance.

Official references: [MSFS 2024 ambient/weather SimVars](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/miscellaneous-variables/).

<a id="nearby-traffic"></a>
## Nearby aircraft enumeration (R01.10)

The live telemetry Bridge requests SIMCONNECT_SIMOBJECT_TYPE_AIRCRAFT objects within a 100,000 m radius of the user aircraft. The official SimConnect response supplies a 1-based entry number and the reported total object count. The Bridge uses those fields to assemble a bounded batch (maximum 256 objects), rejects inconsistent counts, duplicate entries/object IDs and invalid required motion/position fields, and emits individual trafficTarget rows followed by one trafficSnapshot summary.

Each target is bound to the Bridge process, flight generation, request ID and base user-telemetry sequence. It includes the SimConnect object ID (ephemeral to that process/generation), ATC ID, airline, flight number, aircraft title, latitude/longitude, altitude, ground speed, vertical speed, heading, AGL and on-ground state. Each target also carries a Bridge process-local `trafficToken`. While the same SimConnect object ID continues with the same ATC ID, airline, flight number and aircraft title, the token is reused. A different identity for that object ID allocates a new token; a complete enumeration retires tokens for absent targets, while an incomplete enumeration never asserts absence; `FlightLoaded` or an aircraft-title change resets the registry. Tokens are never reused within the process after retirement or reset and restart with the Bridge process. They are continuity records, not proof of a persistent aircraft identity and not clearance evidence. The Host independently validates every row, checks the summary counters and transport completeness, and exposes `LatestTraffic` for at most five seconds after the summary.

**Safety boundary:** complete is true only when the simulator-reported count is within the configured bound, every entry was received exactly once, every required row passed validation, no duplicate or protocol error was observed, and the Host received every expected target row. A timeout, no response, over-limit count, missing row or invalid field produces an incomplete/unknown snapshot. No response is not proof that the area is empty. Partial targets may be retained for diagnostics/display, but must never be used as proof of traffic separation or runway clearance. This first pass enumerates aircraft objects only; it does not claim coverage of every multiplayer provider, helicopter, ground vehicle or external real-world traffic source.

The request uses the documented SimConnect_RequestDataOnSimObjectType radius limit (maximum 200,000 m) and SIMCONNECT_SIMOBJECT_TYPE_AIRCRAFT. See the official [request API](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/events-and-data/simconnect_requestdataonsimobjecttype/), [object type enumeration](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_simobject_type/) and [SIMOBJECT_DATA response structure](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_recv_simobject_data/).

LatestTraffic is raw observation only. It does not yet calculate separation, runway occupancy, conflict alerts or operational clearance evidence. The official SDK native Windows build and live MSFS sampling remain required.

<a id="traffic-projection"></a>
## Nearby traffic ground-track and projection contract (R01.10)

The aircraft-object definition now has ten numeric fields followed by the existing four fixed-width strings. GPS GROUND TRUE TRACK is requested in radians and converted to true degrees before it is emitted as trackDegTrue. VERTICAL SPEED is requested in the documented feet per minute unit. The complete fixed-width payload is 58 eight-byte definition elements: ten numeric values plus 384 bytes of string payload. The portable contract test pins the variable names, units and element count.

A moving aircraft without a valid ground-track vector invalidates its sample and prevents a complete traffic batch. A stationary object at or below 1 knot does not need a course vector; if its track is unavailable, the Bridge records a zero track for the stationary projection. The Host preserves each target's sampleElapsedSeconds and sampleAgeSecondsAtReceipt, plus the summary's request and observation elapsed times. User-aircraft telemetry also carries a Host monotonic receipt timestamp.

TrafficSeparationEvaluator is a deterministic projection layer, not an operational clearance provider. It requires an explicit TrafficSeparationPolicy; there are no implicit or production default separation minima. It checks the complete, fresh, process/generation-bound snapshot, aligns sample times, projects all aircraft to the current assessment instant using great-circle positioning and constant ground-track/vertical-rate assumptions, then intersects horizontal- and vertical-conflict time windows. Ground-ground pairs use the separately configured ground threshold.

The result uses TrafficProjectionStatus (Unknown, NoConflictWithinProjection, ConflictPredicted), deliberately distinct from the operational TrafficSeparationStatus. NoConflictWithinProjection is not proof of regulatory separation and cannot directly authorize a clearance. The coverage guard requires the observed radius to cover the maximum validated closing speed (two aircraft, each bounded at 1,500 kt) over the prediction horizon plus the request-to-assessment age and the larger configured horizontal threshold. If the radius is insufficient, the result is Unknown.

The regression policy values are test fixtures only, not approved project minima or real-world ATC standards. External multiplayer-provider coverage, ground vehicles, runway occupancy, airport-specific weather evidence, production provider integration, official SDK native compilation and live MSFS validation remain outstanding.

Official SimVar references: [GPS ground true track is reported in radians](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/aircraft-simvars/aircraft-radio-navigation-variables/); [VERTICAL SPEED uses feet per minute](https://docs.flightsimulator.com/msfs2024/retail/content-configuration/modular-simobjects/aircraft/instruments/panel-xml-logic-elements/).

<a id="runway-occupancy-observation"></a>
## Runway geometry and observation contract (R01.10)

The live airport facility receiver already receives one runway row per SimConnect runway facility. The row carries center lat/lon, elevationM, headingDeg, lengthM, widthM, primaryNumber/primaryDesignator, secondaryNumber/secondaryDesignator, and the primary/secondary closed, takeoff and landing flags. These are facility geometry and metadata, not dynamic runway occupancy.

LiveAirportFacilityReceiver now rejects runway rows with invalid coordinates, elevation, heading, non-positive or out-of-range dimensions, invalid runway end identifiers/designators, identical primary/secondary ends, or non-boolean operational flags. The evaluator also verifies that the number of runway rows and their unique zero-based indices exactly match the airport root's reported runway count.

RunwayOccupancyEvaluator accepts only a receiver bound through the reviewed airport mapping and scenery evidence, with the current evidence binding still valid. It matches the requested runway end exactly against primary or secondary designation. Zero matches, multiple matches, missing rows, invalid geometry or stale/revoked facility evidence return Unknown.

The selected runway is treated as a rectangle centered on the facility center, oriented by the runway heading, with half-length and half-width expanded only by the explicit AircraftReferencePointMarginMeters policy value. The evaluator uses a great-circle range/bearing calculation to project each aircraft reference point into along-runway and cross-runway coordinates. Before a negative observation is returned, the entire runway rectangle plus margin must fit inside the traffic snapshot's observation radius around the user aircraft.

The traffic input must be complete, fresh, same-process/same-generation and time-aligned with fresh user telemetry. It includes the user aircraft plus every validated nearby-aircraft target. An on-ground aircraft inside the runway footprint is reported as AircraftOnRunway; a non-ground aircraft at or below the explicit low-aircraft AGL threshold is reported as LowAircraftWithinRunwayFootprint. Otherwise the result is NoSurfaceOrLowAircraftDetectedWithinObservedSet.

**Critical safety boundary:** NoSurfaceOrLowAircraftDetectedWithinObservedSet is not RunwayOccupancyStatus.Clear, does not prove the runway is operationally clear and cannot be passed to the operational clearance gate. The observation covers only the complete supplied SimConnect aircraft-object set; ground vehicles and all external multiplayer-provider traffic are not asserted. Aircraft above the configured low-AGL threshold are not counted as surface/low-aircraft occupancy. The evaluator is not connected to IOperationalClearanceEvidenceProvider. Policy values in regression tests are synthetic only.

Official references: [SimConnect_AddToFacilityDefinition — AIRPORT/RUNWAY fields](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/); [MSFS runway definition properties](https://docs.flightsimulator.com/html/Content_Configuration/Environment/Airports_And_Facilities/Runway_Definition_Properties.htm).

## Airport-local ambient weather qualification (R01.10)

MSFS 2024 marks the SimConnect weather observation/request functions as deprecated, including the station and interpolated-observation requests. The supported ambient weather SimVars currently sampled by this Bridge are calculated at the user aircraft position; they are not arbitrary-coordinate airport weather queries. The Bridge therefore does not attempt to request weather at a remote airport through deprecated APIs.

The Bridge preserves weather sample latitude/longitude, Bridge sample elapsed time, age at output and individual ambient fields. The .NET Host now preserves SampleElapsedSeconds and verifies that weatherAgeSeconds agrees with elapsedSeconds minus weatherObservedElapsedSeconds within a bounded tolerance. A mismatch invalidates the weather sample without stopping ordinary telemetry.

AirportAmbientWeatherEvaluator qualifies a raw ambient sample only when the current approved airport facility evidence is available, user telemetry and weather share process/generation/sequence, both are fresh, the user aircraft is on the ground within the explicit AGL limit, the sample is co-located with the user aircraft, and the sample is within the explicit distance of the airport reference coordinate. All locality and age limits are supplied through AirportAmbientWeatherPolicy; there is no production default.

The result is LocalAmbientSampleAvailable or Unknown. It is an airport-proximate, ground-level ambient observation only. It does not produce METAR, RVR, cloud base, runway visual range, official surface weather, or WeatherOperationalStatus.WithinLimits. In particular, AMBIENT VISIBILITY only measures ambient particle visibility and is not METAR visibility or RVR. If the user aircraft is airborne, remote from the airport, stale, or not aligned with the weather sample, the result remains Unknown.

Official references: [MSFS 2024 SimConnect API — deprecated weather functions](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/simconnect-api-reference/); [MSFS 2024 ambient/weather SimVars and user-aircraft-position note](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/miscellaneous-variables/).

## METAR/SPECI parsing and simulator source boundary (R01.10)

Added a source-independent METAR/SPECI parser for a raw simulator-provided metarString. It preserves the report type, station identifier, DDHHMMZ time group, wind and gust, variable wind direction, prevailing visibility qualifiers, runway visual range (including feet/metres and optional Canadian trend suffix), present-weather groups, cloud layers, lowest reported ceiling, temperature/dew point, altimeter setting, remarks and unparsed tokens.

The parser accepts both a full METAR/SPECI header and a provider raw string that starts with station ID plus DDHHMMZ; a missing report-type prefix is treated as METAR because the input contract is a METAR payload. DDHHMMZ remains day/hour/minute only until a separate trusted UTC-date resolver is implemented.

Unknown or malformed groups are preserved as unparsed or left null. The parser does not resolve DDHHMMZ to a full calendar timestamp, determine report freshness, infer missing visibility/ceiling/RVR, or create WeatherOperationalStatus.WithinLimits. A successful parse means only that the report header was recognized; callers must inspect missing fields and unparsed groups before using any value.

The official Coherent call index lists GET_METAR_BY_IDENT and GET_METAR_BY_LATLON, but the associated listener documentation is marked Work In Progress and does not publish a stable parameter/return schema. These calls are a candidate in-simulator source only. Do not wire them into production until the listener, return object, metarString field, update behavior and local transport are verified in a live MSFS 2024 session. No external real-world weather feed is substituted.

METAR format references: [FAA Aeronautical Information Manual — METAR elements and RVR](https://www.faa.gov/Air_Traffic/publications/media/AIM_Basic_w_Chg_1_dtd_8-7-25.pdf); [FAA Aviation Weather Services — METAR/RVR format](https://www.faa.gov/documentLibrary/media/Advisory_Circular/AC_00-45H.pdf).


## Coherent METAR panel-to-Host transport (R01.10)

The panel-side result adapter uses the documented MSFS 2024 CommBus API. Register a listener with `RegisterCommBusListener()`, then provide it to `createCoherentMetarResultAdapter`; the adapter calls `callSimConnect("ChineseAiAtc.Metar.Result.v1", json)`. The Bridge subscribes to that exact event with `SimConnect_SubscribeToCommBusEvent` and forwards a validated single-packet envelope to the Host.

The wire schema is version 1: `schemaVersion`, `messageType`, `requestId`, `airportIdent`, `rawReport`. Raw METAR is printable ASCII, at most 512 characters; the JSON envelope is at most 1024 bytes. Multi-packet CommBus messages are rejected. The SDK supplies packet index/count but no cross-sender message correlation ID, so fragment concatenation could silently mix concurrent messages.

The source adapter intentionally requires an injected `invokeByIdent` and `extractRawReport`. The official Coherent listener index lists `GET_METAR_BY_IDENT`, but the listener page remains Work In Progress without stable parameter/return documentation. Do not invent its signature or assume a `metarString` field. Verify the provider against MSFS 2024 in a live session before implementing the concrete invocation.

The Host checks the exact envelope schema, GUID, ICAO-style airport code, printable raw report, METAR syntax and equality between report station and requested airport. This is not sender authentication or report-age validation. `LatestMetar` is an observation only; no operational weather status or clearance decision is produced.

Official references: [MSFS 2024 JavaScript Communication API](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/javascript/communication-api/); [MSFS 2024 SimConnect Communication API](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/communication/communication-api/); [SIMCONNECT_RECV_COMM_BUS](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_recv_comm_bus/).

### Coherent METAR source-adapter timeout

The injected provider adapter applies a configurable local timeout (default 10 seconds; accepted range 1–60 seconds). A provider timeout or rejection is propagated to the caller and does not publish a METAR result. If a provider resolves after the timeout, its late result is discarded. The timeout is a project-side guardrail, not a documented MSFS Coherent API timing guarantee; the provider signature and response schema still require live MSFS 2024 verification.

### 大陆候选设施：使用已保存的证据进行独立身份核验（不重新扫描）

此前 `-MainlandCandidates` 的结果仍不是全球设施完整扫描。现在提供
`apply-mainland-identities`，读入同一次扫描的原始 `inventory.jsonl` 和
`airport-summary.jsonl`（通常位于输出路径的 `.work` 目录）。
在安装 .NET 8 SDK 的仓库根目录运行：

```powershell
dotnet run --project tools/ChineseAiAtc.AirportMapping --configuration Release -- apply-mainland-identities --inventory "C:\PC-evidence\PC-01-20261230\mainland\msfs-airport-mainland-candidates.jsonl.work\inventory.jsonl" --summary "C:\PC-evidence\PC-01-20261230\mainland\msfs-airport-mainland-candidates.jsonl.work\airport-summary.jsonl" --catalog data/airport-catalog.json --ledger data/msfs-airport-mapping.json --output "C:\PC-evidence\PC-01-20261230\mainland\source-identity-ledger.json"
```

使用实际文件路径；若文件曾移动，以实际保存位置为准。无需连接模拟器或重新下载 Bridge。
原始清单 SHA-256 必须与候选范围标记一致。新账本不能覆盖旧账本或证据。
首批固定来源仅涵盖 13 个机场身份，核对官方 ICAO APAC ANP Volume I（2026-06），
AOP I-1 中国机场名称与 ICAO 标识；所有设施、坐标及几何计数来自 SDK。
明确的外部国家冲突、名字冲突、Region 冲突、坐标差异、重复或不完整结果不自动核验；
空国家或与 ICAO 完全相符的本地化占位符保持原样。未列入固定来源的机场不受影响。
退出码 0 代表导入完成，不表示 270 个机场、全中国或 PC-01 验收完成。

### 按需读取终端程序
`--airport-navigation <ICAO>` 在独立 SimConnect 会话中读取该机场 SID、STAR、跑道过渡、航路过渡及公共段；输出 `navigation`（含 SDK 父子 ID、列表索引和数量）和 `navigationResult`。Host 只接受已完整结束且父子树通过校验的结果；读取中断不发布程序证据。不扫描全库，不改飞行计划，不控制 FMS。真实 SDK/游戏兼容仍须 Windows 构建及游戏验收。

### 按需比对全程 OFP 航路点（2026-12-31）

`--navigation-fixes W:ABCDE V:ABC N:ABC` 查询本次计划中独立航路点/VOR/NDB；每批最多 128 个标识，独立 SimConnect 会话。输出逐点 `routeFix` 与完整终止 `routeFixResult`，重名时按 SDK 候选类型及坐标比对。Host 只接受唯一且距离不超过 1 NM 的候选；缺失、重名、坐标冲突、未完成和无有效类型/坐标均明确报告，不自动修改 OFP，也不扫描数据库。每次最多查询 512 个独立标识，TOC、TOD 及机场节点不计入航路点。此项验证的是游戏设施数据，不是具体机模 FMS、航路连通性、完整进近或 AIRAC 周期一致性。

产品入口：MainWindow 的飞行计划导航检查 → HostLiveAirportNavigationReader → HostLiveRouteFixReader → 独立 Bridge 查询。在原有机场/跑道、SID/STAR 检查基础上追加状态。Host.Core 新增 3 条回归用例；Windows SDK 编译和真实 MSFS 尚须核验。自动下降许可、真实跑道占用/着陆许可证据不在本提交完成范围。

### SID/STAR 高度与速度限制兼容（2026-12-31）

`--airport-navigation <ICAO>` 增读每个程序航段的 APPROACH_ALT_DESC、ALTITUDE1/2、APPROACH_SPEED_DESC、SPEED_LIMIT（SDK 高度原始单位 m、速度 KIAS）。按完整父子树传输，未知浮点值输出 null。旧运行时拒绝新增字段时，Host 在同一有界请求时限内尝试 `--airport-navigation-basic`，保存原来水平路径检查，未知限制不当作无限制。SimBrief OFP 读取 altitude_feet 与 ind_airspeed（不使用地速或真空速代替 IAS）。唯一程序、跑道、过渡组合及唯一顺序绑定时才逐段比对，重名/重复点/额外受限航段、非定点终止航段和缺失值保留未核验。

容差仅用于数值舍入（高度 1 ft、IAS 0.5 kt）；范围取 SDK 返回两边界的较小/较大值。主窗口通过原有 HostLiveAirportNavigationReader 导航兼容检查显示符合、冲突、不限、未核验及具体差异，返回结构化 DepartureProcedure/ArrivalProcedure 结果。此处对比的是规划值与模拟器设施限制，不从 OFP 推断发布限制、不代表机载 FMS 或实机程序已核验、不自动改计划、不签发下降或着陆许可。新增 Core 6 条、Host.Core 3 条回归；本地 C++ 查询定义测试通过，完整 CI 和游戏实机验证另计。

### MSFS 2024 terrain observations

`--terrain-samples <request-id> <lat,lon> ...` (1–20 points) uses a dedicated, read-only connection and a registered simulator-side adapter; see [integration notes](../panel/TERRAIN-INTEGRATION.md). A valid result is ordered metres AMSL; absence, invalid data and timeout are failures, not zero terrain. The optional CallCommBusEvent runtime export does not affect existing commands. No terrain safety/clearance authorization is inferred.
