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
| [IRadioController](../src/ChineseAiAtc.Core/Services/IRadioController.cs) 与 [Bridge](../sdk/bridge.cpp) | 接口分开读状态、写备用和激活。桥接代码可见 COM1/2 主备读数及受限活动写入，缺少完整备用交接链路 | 由适配器明确报告能力，禁止用直接改活动频道替代主备交换。COM3 发射状态也不能证明该设备可调谐 |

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
| COM1/2 备用频率读取 | R03.04 已增加独立的 COM STANDBY FREQUENCY:1/2 只读订阅，待实机验证 |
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

现有 IRadioController 契约要求读取活动与备用频率、只写备用、激活备用并在之后重新读取核实。现有 C++ Bridge 不满足上述接口。Bridge 的 com1StandbyKhz 和 com2StandbyKhz 为可空的独立观测，尚未接入 RadioState.StandbyFrequencyMHz。缺失时禁止用活动值代替。RadioOperationResult 的 Succeeded 也不能直接代表 SimConnect 事件已完成，因为 Bridge 当前回执的 accepted 语义是“已提交，等待读回”。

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


## 8. Core 异步交接关联与席位身份核对（2026-12-16）

本轮进一步检查 AtcSession.cs、RadioHandoffCoordinator.cs、IRadioController.cs、RadioModels.cs、ControllerHandoffRecord.cs 和 AtcSessionEvent.cs。

### 8.1 已有能力与真实缺口

- AtcSession 已生成 PendingHandoffId，并把它写入事件的 CorrelationId；因此 Core 并非完全没有交接编号。
- 但 RadioHandoffCoordinator 在开始异步读写前没有固定保存 PendingHandoffId、计划版本、连接代次和观测序号；IRadioController 的读写方法也不接收本次交接上下文。
- 异步等待返回后，Coordinator 调用 TryConfirmControllerHandoff(targetStation, state)，当前确认 API 主要按 AtcStation 角色和当前 Pending 状态判断，没有要求调用方提交最初发起的 handoffId。
- AtcSession.ActiveStation 保存 AtcStation 角色，不保存具体 sourcePositionId / activePositionId。相同角色在不同机场或不同席位实例时，角色相等不能证明席位身份相同。
- ControllerHandoffRecord 本身不包含 handoffId；AtcSessionEvent 的 CorrelationId 有交接关联，但两种历史记录的关联能力不一致。
- RadioState 只有 ObservedAt，没有 connectionGeneration、monotonic sequence、设备状态、spacingMode 和能力快照。
- RadioOperationResult 没有 operationId、connectionGeneration、Submitted / TimedOut / Unknown 等非终态；IsSuccess 只代表 Status == Succeeded。
- IRadioController 没有读取每个 COM 能力的接口。

这些缺口不否定当前 M1-09 的确定性 Core 验收范围；它们属于 V2 异步适配器、具体席位身份和真实 COM 接入前必须完成的架构增强。

### 8.2 不可变交接上下文建议

每次交接在第一次 await 之前创建不可变 HandoffOperationContext，至少固定：

- sessionId、handoffId；
- sourcePositionId、targetPositionId，以及 source/target 的 AtcStation 角色；
- connectionGeneration、observationSequenceBaseline；
- planVersion、coverageVersion、frequencyPlanVersion；
- routeKey、legIndex、airportRecordId（适用时）；
- flightPhaseVersion；
- radioUnit、expectedActiveFrequency、expectedStandbyFrequency；
- startedAtUtc、操作触发模式和控制权 epoch。

所有读取、备用写入、交换、回读、取消和最终提交都必须携带同一上下文。异步结果返回时，Core 必须重新验证：
1. sessionId 与 handoffId 仍是当前请求；
2. 当前活动 positionId 仍等于原 sourcePositionId；
3. 计划、航段、阶段、连接代次和控制权 epoch 没有变化；
4. 返回的 COM、generation、sequence 和目标频率匹配；
5. 观测发生在对应命令之后且足够新鲜。

任何一项不匹配都拒绝提交。不得在回调中读取“当前 PendingHandoffId”来替代发起时保存的 ID，否则旧回调可能被错误绑定到同目标的新请求。

### 8.3 适配器 API 草案

- IRadioCapabilityProvider.ReadCapabilitiesAsync(radioUnit)：逐 COM 返回 capability snapshot；不支持或未知能力必须显式表达，不能推断。
- IRadioController.ReadStateAsync(radioUnit)：返回活动/备用频率、可用性、COM 状态、spacingMode、ObservedAt、connectionGeneration 和 monotonic sequence。
- TuneStandbyAsync / ActivateStandbyAsync：接收 operationId、handoffId、connectionGeneration 和预期旧状态；不得接收后静默改活动侧。
- RadioOperationResult：区分 Submitted、ObservedApplied、Rejected、TimedOut、Unknown、Cancelled。Submitted 是非终态；ObservedApplied 必须由同设备、同代次、命令之后的新鲜读回支持。
- AtcSession.TryConfirmControllerHandoff：未来版本应要求完整 HandoffOperationContext，而非只接受 targetStation。提交时同时核对 sourcePositionId、targetPositionId、handoffId 和控制权 epoch。
- ControllerHandoffRecord：后续持久化或导出时应保存 handoffId 和 positionId；事件日志继续使用同一 correlationId。

当前代码不实现以上草案。本节只是阶段二 API 评审，不修改 M1-09 已验收接口。

### 8.4 在途操作与用户手调规则

- 每个 COM 的写操作必须串行；不允许同一设备并行写备用、交换或直接调谐。
- SimConnect 接受事件只产生 Submitted，不代表设备状态已变化。
- 备用写入后等待读回；交换后再次等待活动侧读回。没有读回、读回过期或代次不符时，状态为 Unknown，不得重试交换。
- 发现用户在驾驶舱手动修改活动或备用频率时，取消自动流程的后续写入；重新读取设备状态并转入人工确认。
- 取消、换计划、飞行阶段变化、重连和飞行员接管都会使旧 HandoffOperationContext 失效。
- 旧操作即使在取消后成功返回，也只能记录迟到结果，不能修改当前席位、当前待处理请求或语音队列。
- 飞行员接管应增加控制权 epoch；旧 epoch 的任何写入结果都不得提交。

### 8.5 目标席回应与主席状态来源

ControllerContactObservation 必须绑定 sessionId、handoffId、targetPositionId、radioUnit、receivedAt、sequence、source 和 messageId。只有活动频率已经核验后、来源可信且与本次请求匹配的新回应才能把联系状态改为 Confirmed。当前 COM TRANSMIT、PTT 或活动频率匹配均不满足这一条件。

ControllerAvailabilityObservation 属于 ATC Host 的逻辑席位健康状态，不属于 MSFS SimConnect Bridge。Bridge connection / telemetry 只能描述模拟器数据连接，不能用来宣告 AI 管制席位失效。未知、超时和沉默保持 Unknown；只有明确且可追溯的席位禁用状态才进入 ARCH-204 备用规则核验。

### 8.6 离线验收场景（未来实现）

1. 旧请求取消后，以相同目标创建新请求；旧请求的迟到读回不能确认新请求。
2. A→B→A 连接代次变化后，A 的旧命令回执不能提交。
3. 阶段、航线、频率计划或机场身份变化后，旧上下文全部失效。
4. 同一 AtcStation 角色对应两个不同 positionId 时，不能仅凭角色相同确认交接。
5. SimConnect 返回 Submitted 但没有新鲜读回时，操作状态不得为 Succeeded。
6. 用户在写入前手动修改活动或备用频率时，自动写入必须取消。
7. 交换命令结果 Unknown 时，不自动重发交换。
8. 飞行员接管后，旧 epoch 的迟到成功回执不能更新 ActiveStation。
9. 目标回应的 handoffId、positionId、radioUnit、generation 或 sequence 不匹配时，联系状态不得 Confirmed。
10. 主席状态事件来自 Bridge 连接断开、语音超时或旧计划版本时，ARCH-204 不得触发备用。

本节所有场景尚未执行，不计入现有 334 项 Core 自动化测试。

## 9. ARCH-203-W01 · 跨请求电台写入隔离

本节更新第 8 节中的测试计划。用户已明确确认需求并启动 V2 阶段三。Core 新增[独立协调器](API_REFERENCE.md#radio-write-v2)，沿用既有 V2 模型及校验器。每个 Bridge 由一个协调器跨会话管理 COM1、COM2、COM3。设备占用从发起调用前开始，经过命令终态、独立收束证明和更晚的主备读数三步复核。撤权后旧命令要继续隔离，不能据迟到回执更新席位。重连后的证明须在新连接内明确关联旧操作。若适配器一直未返回或无法确认设备已稳定，保持该 COM 阻断，转入人工核查。

当前为可离线验证的 Core 组件。仍须由 Host 串行管理会话、授权与撤权，适配器须在设备侧复核控制权并出具可信收束证据。现有 Bridge、AtcSession 和 M1-09 逻辑保持原状。实际写入、触发备用交接及目标席联系确认均未开放。详见[测试矩阵](TESTING.md#radio-write-regression)。

## 10. ARCH-203-W02 · 会话提交边界

☑️ ARCH-203-W02 离线会话接入。仅验收受控适配器下的 Core 路径。[17310d6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17310d65f8d3ad208c10e9a3f864bb4c5269be60) 增加 RadioHandoffSessionV2、协调器按请求撤权和 6 项回归。[CI 49806963869](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49806963869) 通过。Ubuntu Release 0 警告、0 错误，Core 392/392。Windows 离线航线检查及同一测试集中的 [20 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49806963869/job/153453513120) 通过，均无失败或跳过。

新增[离线会话](API_REFERENCE.md#offline-session-v2)串行复核交接号、阶段与路由版本、复诵及控制权。设备解除占用和逻辑换席分别处理。模拟手调通过 Host 撤权事件注入。真实机模、同角色跨扇区、目标席回应和全局音频仍未验收。

<a id="center-session-w03"></a>
## 11. ARCH-203-W03 · 同角色的区调间交接

旧版角色入口仍会拒绝重复交接至 Center。V2 会话在巡航、下降阶段按具体席位 ID 识别相邻区调。只有会话持有的生效计划和 Host 核实的交接边界同时有效，才允许调用内部区调交接入口。计划校验沿用 ReviewedRouteCatalog 和 RouteCoverageValidator 的唯一责任席、原创频率引用和正向直连检查。

- 会话提供专用 RouteReleaseGate。计划审核在锁外完成，发布、撤权、写入及确认与 W01 共用锁，发布前复核已交接进度。改航不能以重复席位为由回退或跳过未交接的区调。计划成功更换或激活标识刷新后，旧请求不能恢复。
- W02 每次核对当前交出段、段末航点和下一段。连续同席航段无需交换。合法的 A → B → A 必须保留两次不同交接。完成交换后再次核对授权，更新具体席位与航段，保留 Center 角色，只产生一次可取通知。
- Host 仍需核实航段位置、频道绑定、交出许可与设备能力。测试使用合成数据。未批准同频并席、自动备用、实际设备写入或音频播放。详见[接口](API_REFERENCE.md#center-boundary-v2)和[测试矩阵](TESTING.md#center-crossing-tests)。

<a id="contact-session-w04"></a>
## 12. ARCH-203-W04 · 目标席确认

☑️ ARCH-203-W04　[目标席回应核验](API_REFERENCE.md#controller-contact-v2)已通过[13 项新增离线回归](TESTING.md#controller-contact-tests)。主备频率读回、逻辑换席和通信确认分别记录。只有换席后收到与本次交接及可信来源一致的新回应，联系状态才为 Confirmed。超时和来源撤销均不能触发备用或重复写入。

W02 创建请求时从 Host 绑定消息来源、代次和序号基线。W01 核实设备交换，W02 或 W03 完成逻辑换席。会话保留本次请求身份和核实读数，对照来源与交接上下文校验新消息。未配置来源时保留换席功能并显示通信未知。同一 COM 的新写入、接管、重连和换计划会使旧确认失效。等待结束由 Host 按交接号通知，不将消息新鲜度用作应答等待时限。真实 Host、设备与音频尚待集成。

<a id="stage2-review"></a>
## 13. 阶段二复核 · 交接与设备证据（2026-12-17）

本节统一第 3 至 8 节的设计与第 9 至 12 节的离线实现。[六种组合](#4-复诵和转频分别设置)共用同一许可和控制权规则。每个 COM 在同一 Bridge 内只有一个协调器，不按窗口或席位各建一个。

| 边界 | 可以继续的证据 | 缺失或冲突时 |
|---|---|---|
| 创建请求 | 当前会话、航段、源和目标席 ID、有向许可、设备、计划激活标识、覆盖及频率版本、连接代次和控制代次一致 | 不发请求，展示缺项。角色相同不代表席位相同 |
| 原频道复诵 | 本许可 ID、原文版本、核对通过且播完或有效人工复诵完成 | 合成结束、部分识别、按下按键、打断或取消均不能算完成。手动转频还须独立授权 |
| 设备动作 | 能力按 COM 区分，目标与源在同一设备，频道兼容。重新核对主备、发射选择和授权 | 只读模式提示人工。已在目标时只核验。备用已就绪时不重复写。不同设备、间隔未知或数据过期禁止写入 |
| 交换和确认 | 备用写后取晚于写入的实际观测，交换前复核源与目标。交换后按操作 ID 验终态、设备已收束和更新后的主备读数 | 提交回执不代表生效。结果未知只查原操作，不重发。接管立即撤权，已发操作保持隔离 |
| 逻辑换席与联系 | 有效请求下核实目标活动频道，对同一交接只提交一次。换席后另验目标席响应 | 旧代次、重复消息、错席均无效。未确认联系时单列未知，不用语音播放代替目标回应 |

**操作与时钟。** 设备观测使用同代次单调序号及采样时间，Host 接收时刻仅供诊断。能力、观测、操作、应答分别计时。当前 C++ 频率采样的两秒时效不充当交换超时或应答期限。操作超时后停止自动推进，按原操作查询，只有适配器能证明不会再生效并取到更新读数才释放占用。重连创建新代次，旧操作无从证明时继续限制该 COM。主备值与预期不符但来源无法判明时按可能手调让权，禁止自动纠偏。即使最终读到目标也不追认已撤销交接。

**源码边界。** R03.04 的两路活动与备用字段独立采样，无法证明同一时刻的主备状态。现有 TUNE 是活动频率直写，保持与 V2 交接隔离。真实 Host 需把经过授权的席位应答事件与交接号、目标、COM、来源代次和序号关联。无可靠来源时仅标明联系未知。实际主备写入、手调检测和收束证明继续在 LIVE-01/02 核验。

**复核证据。** [e750921](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e7509210edfe23a1f5eb74ccd0b240d9342fcfb8) 的[离线模型](ARCH_203_CHECKS.md)与 [48 组事件](ARCH_203_CASES.csv)重新运行通过。66,770 个无直接边的异节点组合被排除，4,364 条连续交接路径乘六种操作组合得到 26,184 次顺序推演。结果限于合成事件模型，未连接设备或音频。

**实机读数单位风险。** [MSFS 2024 电台变量表](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/aircraft-simvars/aircraft-radio-navigation-variables/)为 COM ACTIVE FREQUENCY 与 COM STANDBY FREQUENCY 列出的单位是 Frequency BCD16，现有 Bridge 以 Hz、FLOAT64 请求。不得仅据声明推断 SDK 在所有机模都能正确转换。LIVE-01 要将两个设备的原始返回、请求单位、驾驶舱主备显示和输出 kHz 在同一次操作前后逐一对照，尤其覆盖 8.33 kHz 频道标称与载频差异。不能证明转换时显示未知，不把 BCD 位型当 Hz 或舍入填值。能力探测结合 COM AVAILABLE、COM STATUS（0 正常，其他值或未知时不写）及 COM SPACING MODE（0 为 25 kHz，1 为 8.33 kHz），不得把间隔支持当成读写能力证明。


## 14. 2026-12-17 · 用户确认：简化正常自动转频流程

用户明确确认采用简化的正常自动转频体验。此前第 3 至 13 节中的设备状态、异步请求、权限和证据校验继续作为后台安全机制；它们不应被呈现为要求飞行员逐项点击确认的正常操作流程。

### 14.1 正常流程

1. Core 根据当前有效飞行计划、已审核的交接路线和管制覆盖判断转频时机。
2. 系统自动选取下一管制席位绑定的项目原创频率。
3. 系统自动向飞行员发出联系下一席位的管制指令，并在设备能力已验证且获得控制权时自动切换指定 COM。
4. Host / Core 在后台核对实际电台状态，并自动完成下一席位联系及逻辑交接。
5. 正常情况下，飞行员无需逐项点击确认或手动参与。

示例频率只能来自项目原创频率计划；不得使用真实民航频率。

### 14.2 飞行员操作与异常恢复

- 自动转频是默认模式，手动转频保留为兼容或备用操作。
- 飞行员始终拥有最高控制权。检测到飞行员手动调频或接管后，立即撤销自动流程的后续写入权限。
- 可证明操作未生效且仍安全时，后台可自动恢复或重试。
- 操作结果未知、设备状态过期或连接代次不一致时，不得盲目重复切换。
- 下一席位尚未确认接收前，不得释放原管制责任。
- 设备不支持自动调频或无法安全核实时，转入明确的手动兼容处理；不得声称自动转频或交接已经成功。

### 14.3 对现有复杂安全设计的解释

本决议简化的是飞行员看到的正常操作，不删除后台必要的权限、设备读回、请求关联、飞行员接管和防止错误交接机制。正常流程应简单、自动；异常保护留在后台。异常处理不是允许正常运行频繁失败的理由。

本决议为用户确认的设计要求，不是实现或验收记录。MOD-19 / R03.04 的现有状态不变；真实 COM 主备读写、设备兼容及 MSFS 实机验证仍须按原清单完成。

### 14.4 用户确认：正常转频不制造故障，不增加飞行员操作负担

用户明确确认产品应避免在正常游戏中出现人为设计的转频失败或需要用户排障的复杂流程。正常转频以全自动成功完成为目标，后台负责能力核对、状态协调、自动恢复和必要的安全降级；飞行员无需逐项确认。隔离测试可以模拟失败以验证恢复能力，但不得把这些模拟故障带入正常游戏。外部设备能力不足时不得伪报成功，也不得将内部诊断工作交给用户。
