# ARCH-203 · 连续区调交接与飞行员转频

🔄 阶段二评审稿，2026-12-16。关联 R02.07、R03.01 至 R03.07、V18、V19。依据 [f67dd02](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f67dd02aa5b65b0db29c355cffe07a6c030d5b3d) 的源码与 [ARCH-202 测试网络](ARCH_202_NETWORK.md)。下列变更均为建议，未改变运行逻辑。

## 1. 一次飞行中的两次区调交接

使用图中的北京、天津、济南三个模拟节点作例子。三者的角色都为 Center。当前身份、预期目标和交接编号各自独立。

| 时刻 | 当前席位 | 待确认请求 | 对回读的处理 |
|---|---|---|---|
| 飞机还在北京区调 | 北京 | H1 北京 → 天津 | H1 核对通过才把当前席位改成天津 |
| 准备第二次交接 | 天津 | H2 天津 → 济南 | H1 的迟到确认或取消不得改变 H2 |
| 已核实济南目标频道 | 济南 | 无 | H2 重复结果不再写入电台，也不重复播报 |

两个不同区调可以交接。重复请求同一席位仅返回当前状态。同角色、同名、同频都不能单独证明席位身份。上述城市序列只演示软件行为，不代表现实航路。

## 2. 对照现有接口

| 位置 | 当前行为 | 建议调整 |
|---|---|---|
| [AtcSession](../src/ChineseAiAtc.Core/Services/AtcSession.cs) | TryBeginControllerHandoff 将相同角色判为 AlreadyActive，RefreshExpectedNextStation 也会清空相同角色目标 | 保留角色控制飞行阶段。另存 activePositionId 和 expectedPositionId，允许同角色下经批准的不同扇区。缺少 ID 的旧会话保留原能力，不推断具体区调 |
| [RadioHandoffCoordinator](../src/ChineseAiAtc.Core/Services/RadioHandoffCoordinator.cs) | 准备时取得起终点 ID，却只把角色与分配传给会话。VerifyPendingHandoffAsync 等待后以角色与状态确认 | 在第一次异步调用前捕获不可变请求标识。任何回调必须核对原请求，禁止回调时改取当前编号代替 |
| [AtcSession](../src/ChineseAiAtc.Core/Services/AtcSession.cs) | 已生成 PendingHandoffId，检查设备、观测时间和频道。确认入口未接收发起读数时的编号 | 保留既有检查，补充关联编号、会话与连接代次、计划版本、预期席位和观测序号。取消也须匹配编号 |
| [FrequencyPlanCatalog](../src/ChineseAiAtc.Core/Services/FrequencyPlanCatalog.cs) | 按方向查起终点，不计算 Condition | 将有向边、有效覆盖、阶段、启用状态与交出许可一起校验。目标不唯一、条件未知或仅有间接路径时不自动选席 |
| [IRadioController](../src/ChineseAiAtc.Core/Services/IRadioController.cs) 与 [Bridge](../sdk/bridge.cpp) | 接口分开读状态、写备用和激活。桥接代码可见 COM1/2 活动读数及受限活动写入，缺少完整备用交接链路 | 由适配器明确报告能力，禁止用直接改活动频道替代主备交换。COM3 发射状态也不能证明该设备可调谐 |

**同一目标重试的风险。** H1 异步读取期间取消，H2 向相同目标重新发起。若 H1 的采样发生在 H2 开始后，时间、设备、角色和频道都可能匹配。此时仍须丢弃 H1。这个场景来自接口分析，尚未在实际运行中复现。

## 3. 交接时序和接管边界

1. 由会话串行处理交接状态。同一会话仅一笔待处理交接，同一设备最多一个写入者。将会话、连接代次、计划版本、交接编号、起终席位、飞行阶段版本、COM、目标频道、间隔和观测起点绑定到请求。当前席位必须与源 ID 匹配。复诵未完成时只显示建议，不发送调谐命令。
2. 受保护指令核对通过，且原频道复诵已结束后，重读 COM。读数必须属于本次连接和正确设备，不能早于请求。沿用现有最终确认的时间容差，最多滞后 10 秒、超前 1 秒，边界值可接受。另用单调序号拒绝乱序、重复和早于操作的缓存样本。每次写入和交换后须有可归因于该操作之后的新采样。
3. 活动侧已为目标时重新核实交接条件，可直接确认。若活动侧既非源也非目标，则放弃自动写入，提示飞行员。并席同频仅限显式授权的通信组，仍需有效交接，不执行调谐。
4. 活动侧在源频道时，按模式取得写入许可。备用未就绪才写一次，写后核对备用和活动两侧。备用原本已就绪时省略写入。交换前再次读取并核对任务、控制权、活动侧和备用侧。若飞行员已切到目标，取消余下写入并按目标核验。若备用被改成其他值，暂停交接，禁止覆盖用户设置。
5. 交换至多发出一次。操作返回成功后等待活动侧新读数。在提交前重新检查请求、控制权、路线、复诵、设备和目标。一次性更新席位、关闭请求、记录事件。语音调度用会话、交接编号和事件类型去重。提交后收到重复回执不再触发播报。
6. 用户明确取消或接管、换计划、失去路线条件、断线或新指令要求复诵时，撤销旧写入许可。已发出的命令可能仍然执行。先隔离旧回调并等待在途操作结束，再读取设备实际状态。禁止盲目重试交换或写回原频道。结果不明时显示“电台状态待核实”，保留最后确认席位和其他可用 ATC 服务。恢复后使用新编号重新核验，禁止自动续写旧请求。

**并发限制。** 交换前重读不能消除读取与设备执行之间的时间差。适配器若无法保证命令有序、检测用户改动或辨别新旧观测，降级为人工调谐与只读核验。只有在完成设备实测后，才为具体机模开放自动写入。

## 4. 复诵和转频分别设置

| 原频道复诵方式 | 自动转频 | 手动转频 |
|---|---|---|
| 自动复诵 | 复诵通过且播完后进入自动流程 | 等待用户操作 |
| 点击复诵 | 点击后等待复诵真正完成 | 复诵点击不会同时授权转频 |
| 按键或 PTT 复诵 | 确认复诵结果并结束占用后自动处理 | 另一次转频操作或驾驶舱手调 |

手动模式建议默认只读。点击转频或快捷键可授权当前交接执行一次完整换频，点击后必须重新读取电台。驾驶舱自行调至目标也可在有效请求内确认。显式接管会终止请求，即使随后恰好调到目标也不追认已取消的交接。复诵失败、取消或中断均不能放行转频。此设计保留现有低层接口中“先准备备用、由人激活”的能力，界面不得在用户未授权时自行调用该写入路径。

## 5. 按设备能力降级

| 当前设备和机模证据 | 允许行为 |
|---|---|
| 活动、备用均可读，备用可写，可交换，可识别接管和操作后的观测，间隔匹配 | 按模式执行全流程。对每个 COM 单独评估 |
| 活动可读，备用不可读、不可写或不可交换 | 只提示目标，由用户调谐。有效请求下核实活动读数后确认 |
| 只能直接写活动频道 | 不使用直写捷径。有可靠活动回读时走上一行 |
| 设备不可读或数据过期 | 维持原席位，提示人工处理，不伪造成功 |
| 设备错配、跨 COM、间隔未知或不支持 | 不写入，不换席。重新选择受支持的设备与计划后另发请求 |

25 kHz 和 8.33 kHz 分别沿用[计划校验器](../src/ChineseAiAtc.Core/Services/FrequencyPlanValidator.cs)的标称频道规则。通过静态校验仍须核实设备能力，不将不支持的目标舍入到相邻频道。不得导入现实频率。重连、机模或适配器变化时使旧能力快照失效。

## 6. 评审与后续工作

[48 个场景](ARCH_203_CASES.csv) 和[离线模型](ARCH_203_CHECKS.md)说明拟议规则。尚待核对适配器的采样顺序、手调检测方式、在途命令完成边界、超时策略和各机模支持范围。超时不能直接使用观测新鲜度代替。[LIVE-01、LIVE-02](PHASE_GATES.md#deferred-live-checks) 保留实机验证。

下一项 ARCH-204 评估 ARCH-202 中 229 个单连接节点的故障影响，比较备用交接方案与人工接管路径。备用连接须独立评审，不从连通性自动生成运行许可。


## 7. MSFS 2024 COM Bridge 能力核对（2026-12-16）

本节依据当前仓库的 sdk/bridge.cpp、sdk/radio_protocol.hpp、sdk/radio_protocol_test.cpp、RadioModels.cs、IRadioController.cs 与 RadioHandoffCoordinator.cs，并对照 Microsoft MSFS 2024 SDK。结论只描述源码和公开接口，不代表已在真实机模中运行。

### 7.1 官方 SDK 提供的接口类别

MSFS 2024 官方文档分别列出活动频率、备用频率、COM 可用性、状态、频道间隔和发射选择等 SimVar；同时列出活动调谐、备用调谐及活动/备用交换事件。参考：
- [MSFS 2024 Key Events Index](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/key-events/key-events-index/)
- [Aircraft Radio Navigation Variables](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/aircraft-simvars/aircraft-radio-navigation-variables/)
- [Aircraft Radio Navigation Events](https://docs.flightsimulator.com/html/Programming_Tools/Event_IDs/Aircraft_Radio_Navigation_Events.htm)

SDK 存在这些通用事件和变量，不保证每一种第三方机模都完整实现；必须按机模逐项探测并实测，不能将 SDK 名称存在等同于设备能力存在。

### 7.2 当前仓库 Bridge 的真实能力

| 能力 | 当前源码情况 |
|---|---|
| COM1 活动频率读取 | 有，读取 COM ACTIVE FREQUENCY:1 |
| COM2 活动频率读取 | 有，读取 COM ACTIVE FREQUENCY:2 |
| COM3 活动频率读取 | 无 |
| COM1/2/3 发射选择观察 | 有，读取 COM TRANSMIT:1/2/3；这只表示发射选择，不是收到目标席回应 |
| COM1/2 备用频率读取 | 无 |
| COM3 备用频率读取 | 无 |
| COM1/2/3 备用频率写入 | 无 |
| COM1/2/3 活动/备用交换 | 无 |
| COM1/2 直接活动频率写入 | 有，映射 COM_RADIO_SET_HZ / COM2_RADIO_SET_HZ |
| COM3 频率写入 | 无 |
| COM AVAILABLE / COM STATUS / COM SPACING MODE | 当前 Bridge 未读取 |
| 8.33 kHz 调谐 | 当前协议不支持，只接受 25 kHz 网格 |
| 地面调谐 | 当前 Guard 要求 on_ground=false，不能用于地面阶段 |

当前 TUNE 命令是受控的“直接设置活动频率”，不是“写备用频率”。它先核对旧活动频率、发射选择、连接代次、数据新鲜度和飞行状态，然后发出活动调谐事件。radioResult 的 accepted / submitted_wait_for_readback 只表示 SimConnect 已接收提交请求；真正结果仍需新的活动频率观测确认。

### 7.3 与现有 .NET 接口的差异

现有 IRadioController 契约要求读取活动与备用频率、只写备用、激活备用并在之后重新读取核实。现有 C++ Bridge 不满足上述接口。RadioState 虽有 StandbyFrequencyMHz 字段，但当前 Bridge 协议没有传送该值。RadioOperationResult 的 Succeeded 也不能直接代表 SimConnect 事件已完成，因为 Bridge 当前回执的 accepted 语义是“已提交，等待读回”。

**强制限制：不得把当前 TUNE 命令接到 TuneStandbyAsync，也不得把 COM_RADIO_SET_HZ 当成备用调谐或把 accepted 当成调谐成功。**

### 7.4 后续适配器能力快照建议

未来 Bridge 应对每个 COM 独立提供能力快照，至少包括 radioUnit、connectionGeneration、observedAt、observationSequence、isAvailable、radioStatus、spacingMode、canReadActive、canReadStandby、canWriteStandby、canSwap、canObserveTransmitSelection、canDetectManualActiveChange、canDetectManualStandbyChange、commandOrdering、inFlightCommandTracking、canConfirmCommandSettled 和 supportedSpacing。

未知能力按 false/unknown 处理，不从机型名称推断。能力变化、换机、断线重连或代次变化时，旧能力快照和旧请求立即失效。

操作回执建议区分 Submitted、ObservedApplied、Rejected、TimedOut、Unknown。只有在同一请求 ID、连接代次和设备下取得命令后的新鲜备用读回，才可确认备用写入；只有随后取得新鲜活动读回与目标精确匹配，才可确认交换。超时或结果不明不得自动重试交换。

### 7.5 目标席回应不是 COM 发射状态

COM TRANSMIT 只表示驾驶舱选择了哪个发射电台，不表示目标管制席已经回应。当前 Bridge 不提供接收音频内容或目标席身份；当前 Core 的活动席位仍以 AtcStation 角色表示，也没有把具体 positionId 与本次 handoffId 的目标回应关联起来。

后续若实现联系确认，应由独立 ControllerContactObservation 提供 sessionId、handoffId、targetPositionId、radioUnit、receivedAt、sequence 和消息来源。没有新鲜且与本次请求匹配的回应时，联系状态必须保持 Unknown / AwaitingResponse。

### 7.6 ARCH-203 设计结论

- 当前 Bridge 可保留为受限的活动频率实验接口，但不能作为完整的主备转频适配器。
- 正式适配器必须优先实现读状态、能力探测、备用写入、备用读回、交换、活动读回、用户手调识别和在途操作收束。
- 对只支持活动直写的机模，自动转频能力为不支持；不允许绕过备用槽实现。
- 对只支持 25 kHz 的机模，8.33 kHz 频道保持不支持；不允许四舍五入到相邻频道。
- 地面、空中、COM1/2/3 和默认/第三方机模能力分别验收。
- 本节为源码与 SDK 文档核对，不是 Bridge 原生构建或 MSFS 实机测试。LIVE-01/02 继续等待真实 Windows/MSFS 2024 环境。
