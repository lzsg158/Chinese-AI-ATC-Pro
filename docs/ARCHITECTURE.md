# Chinese AI ATC Pro — 技术架构研究与设计

> **2026-12-17 · V2 阶段二送审**　先读[完整设计与 140 项对应表](STAGE_2_REVIEW.md)。第 1 至 12 节保留早期调研及示意。涉及 Bridge、IPC、语音供应商及实施顺序时，按本次送审稿与[阶段规则](PHASE_GATES.md)核对。现有原生 C++ Bridge 不重复开发，语音按用户指定的豆包方案设计。阶段三已按最新指令恢复，见[当前进度](DEVELOPMENT_STATUS.md#r0503-live)。

> 版本：Architecture Draft 1.0  
> 首轮研究日期：2026-12-15 · [ARCH-201 复核](#arch201-review) 更新于 2026-12-17  
> 目标平台：Microsoft Flight Simulator 2024  
> 产品形态：Windows 外部 ATC 桌面伴侣程序 + 可选的模拟器内面板  
> 当前仓库状态：v0.2 中文规则核心原型

---

## 1. 结论摘要

建议采用 **模块化单体 + 独立 SimConnect Bridge 进程**，而不是把所有功能做成一个 WASM 模块，也不建议一开始就拆成大量微服务。

核心结构：

1. **MSFS Bridge**：独立 Windows 进程，专门处理 SimConnect、飞机/交通/机场数据。
2. **ATC Host**：主桌面程序，负责会话、管制流程、规则校验、AI 编排、语音和 UI。
3. **ATC Core**：确定性规则核心，是唯一能批准或拒绝管制许可的模块。
4. **Voice Pipeline**：普通话语音输入、识别、回读、语音播报。
5. **AI Dialogue Adapter**：理解自然语言、生成结构化候选意图；不能绕过规则核心。
6. **可选 In-Sim Panel**：稳定后再增加模拟器内工具栏/面板，不作为第一阶段的依赖。

微软 MSFS 2024 SDK 明确支持 out-of-process SimConnect 应用，也支持 C# 等 .NET 语言；官方建议优先使用独立进程，而不是 in-process WASM，因为独立进程更容易调试，崩溃通常不会拖垮模拟器。官方还说明 SimConnect 客户端目前不是线程安全的。  
参考：[MSFS 2024 SimConnect SDK](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/simconnect-sdk/)

## 2. 总体架构（早期方案）

```text
┌──────────────────────────── Microsoft Flight Simulator 2024 ────────────────────────────┐
│                                                                                           │
│   User Aircraft     MSFS AI Traffic       Airport / Nav Facilities      Sim Weather       │
│        │                  │                         │                       │             │
└────────┼──────────────────┼─────────────────────────┼───────────────────────┼─────────────┘
         └──────────────────┴──────────────┬──────────┴───────────────────────┘
                                           │ SimConnect
                                           ▼
┌────────────────────────────── MSFS.SimConnectBridge ─────────────────────────────────────┐
│  C# / .NET Framework 4.8 · x64 · 独立进程                                                 │
│  • SimConnect 生命周期、消息泵、重连                                                      │
│  • 用户飞机 SimVar 采集                                                                    │
│  • AI / SimObject 交通目标采集                                                             │
│  • Airport / Runway / Taxiway Facility 数据                                                │
│  • 单线程访问 SimConnect；把数据快照推送给主程序                                           │
└──────────────────────────────────────┬────────────────────────────────────────────────────┘
                                       │ Named Pipes · UTF-8 JSON Lines
                                       ▼
┌──────────────────────────────────── ATC Host ─────────────────────────────────────────────┐
│  Windows Desktop · .NET 8                                                                  │
│                                                                                            │
│  ┌────────────────────────────── Application Orchestrator ─────────────────────────────┐  │
│  │ Session Manager · Flight Phase Manager · Controller Handoff · Event Journal         │  │
│  └───────────────────────────────────┬────────────────────────────────────────────────┘  │
│                                      │                                                     │
│  ┌─────────────────────── ATC Core / Deterministic Rules ──────────────────────────────┐  │
│  │ Intent Parser → State Machine → Clearance Validator → Phraseology Builder            │  │
│  │ Traffic Conflict Monitor · Runway / Taxiway Rules · Stale Data Guard                 │  │
│  └───────────────────────────────────┬────────────────────────────────────────────────┘  │
│                                      │                                                     │
│  ┌──────────────────┐  ┌─────────────┴──────────┐  ┌──────────────────────────────────┐  │
│  │ Voice Pipeline   │  │ AI Dialogue Adapter    │  │ Airport / Traffic / Weather      │  │
│  │ PTT / VAD        │  │ Structured Intent      │  │ Data Providers                   │  │
│  │ STT / TTS        │  │ Context & Clarification │  │ Cache / Validation               │  │
│  └──────────────────┘  └────────────────────────┘  └──────────────────────────────────┘  │
│                                                                                            │
│  ┌──────────────────────────────── Desktop UI ─────────────────────────────────────────┐  │
│  │ Radio Panel · Station Selector · Flight Strip · Radar · Alerts · Transcript History │  │
│  └─────────────────────────────────────────────────────────────────────────────────────┘  │
└────────────────────────────────────────────────────────────────────────────────────────────┘
                                           │
                                           ▼
                              Optional Cloud Speech / AI APIs
```

### 为什么不用单一 WASM 插件承载全部功能？

- 语音识别、AI 网络调用、日志、数据库和 UI 都不适合塞进模拟器内部模块。
- 外部程序崩溃时，模拟器更容易保持运行。
- .NET 生态适合实现桌面 UI、语音、网络、数据库和测试。
- 以后可以增加轻量级模拟器内面板，但把复杂逻辑留在外部进程。

## 3. MSFS 2024 接入层

### 3.1 SimConnect Bridge

建议新增项目：

```text
src/
  ChineseAiAtc.SimConnectBridge/
    ChineseAiAtc.SimConnectBridge.csproj
    Program.cs
    SimConnectHostForm.cs
    SimConnectClient.cs
    SimVarDefinitions.cs
    AircraftSnapshotMapper.cs
    FacilityDataClient.cs
    TrafficDataClient.cs
    Ipc/
      NamedPipeServer.cs
      BridgeMessage.cs
```

**目标框架：.NET Framework 4.8（待 Windows CI / SDK 环境验证）。**

原因：MSFS 2024 官方托管 SimConnect 客户端指南要求 .NET Framework 4.7，并示范通过 Win32 窗口消息接收通知，再调用 `ReceiveMessage()`。因此，第一版采用 .NET Framework 4.8 独立 Bridge 是兼容风险较低的方案。现有 ATC Core 继续使用 .NET 8，不直接引用旧托管 SimConnect DLL，而通过 IPC 交换数据。

参考：[Programming SimConnect Clients Using Managed Code](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/programming-simconnect-clients-using-managed-code/)

### 3.2 线程模型（重要）

SimConnect 客户端不是线程安全的，因此：

- 只有 Bridge 的专用消息线程可以调用 SimConnect API。
- SimConnect 窗口消息到达时，在该线程处理 `ReceiveMessage()`。
- 不允许 AI、语音、UI 或后台任务直接调用 SimConnect。
- Bridge 把收到的数据转换成不可变快照，再异步写入 IPC 队列。
- 所有 request ID、definition ID、event ID 都由集中注册表分配，避免重复。

### 3.3 读取哪些飞行数据

第一阶段建议读取：

| 数据 | 用途 |
|---|---|
| 纬度、经度 | 雷达位置、机场范围判断 |
| 气压/海拔高度 | 高度报告和飞行阶段 |
| 指示空速、地速 | 速度监控、地面/空中状态辅助 |
| 磁航向/真航向 | 航向监控 |
| 垂直速度 | 爬升、下降和高度趋势 |
| SIM ON GROUND | 地面/空中阶段判断 |
| 环境风向、风速、气压 | 塔台和进近上下文 |
| 飞机呼号、机型、飞行计划 | 通话和交通条 |

MSFS SimVar 文档列出了 `PLANE LATITUDE`、`PLANE LONGITUDE`、`PLANE ALTITUDE`、`AIRSPEED INDICATED`、`GROUND VELOCITY`、`PLANE HEADING DEGREES MAGNETIC` 和 `SIM ON GROUND` 等变量。注意：部分变量的单位与名称容易混淆，例如带有 “DEGREES” 的航向变量在文档中可能以弧度作为单位；必须在 Bridge 显式声明单位并统一转换，不能按变量名称猜单位。

参考：[MSFS 2024 Simulation Variables](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/simulation-variables/)

### 3.4 机场与跑道数据

优先使用 SimConnect Facility Data：

- Airport
- Runway
- Airport Start / Parking
- Frequency
- Taxiway Name / Taxiway Path
- 其他可用机场设施

官方示例展示了通过 `SimConnect_AddToFacilityDefinition` 和 `SimConnect_RequestFacilityData` 获取机场及跑道数据；设施结构还包括滑行道名称和路径类型。这样可以先使用模拟器自己的机场数据，不必一开始自行解析 BGL。

参考：[SimConnect Facility Data Definition Sample](https://docs.flightsimulator.com/msfs2024/flighting/samples-tutorials/samples/visualstudio/simconnect-samples/) · [Facility Definition API](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/)

### 3.5 AI 与多人交通

交通来源应抽象成接口，不把所有交通类型混为一谈：

- `ISimAiTrafficSource`：模拟器 AI 航班。
- `ISimObjectTrafficSource`：可通过 SimConnect 查询的其他 SimObject。
- `IMultiplayerTrafficSource`：多人会话中的可见目标；必须按 MSFS 2024 实测确认数据完整度。
- `IExternalTrafficSource`：未来可选的外部网络适配器。

官方 SimConnect 示例支持创建 AI 航空器、设置航路点、创建 enroute ATC aircraft / parked ATC aircraft，并设置飞行计划。这证明可用 SimConnect 管理部分模拟器 AI 交通；但不能据此承诺所有在线多人玩家的完整身份、航路和状态都能通过同一接口取得。多人交通必须单独验证，并允许数据不完整或不可用。

参考：[MSFS 2024 SimConnect AI Traffic Samples](https://docs.flightsimulator.com/msfs2024/flighting/samples-tutorials/samples/visualstudio/simconnect-samples/)

## 4. ATC Core：系统最重要的部分

AI 不是管制许可的最终决策者。建议把 Core 拆成以下职责：

| 模块 | 职责 |
|---|---|
| Intent Parser | 将语音/文字转为标准意图 |
| Callsign Resolver | 识别呼号、航司、数字和复诵 |
| Flight Phase Manager | 判断停机、推出、滑行、起飞、爬升、巡航、下降、进近、着陆、复飞 |
| Station Manager | 管理地面、塔台、离场、进近、区域席位 |
| Clearance State Machine | 管理请求、待确认、已批准、已撤销、已执行 |
| Clearance Validator | 检查跑道、航路、高度、交通、气象和前置条件 |
| Conflict Monitor | 检查跑道占用、地面交叉、空中间隔和冲突趋势 |
| Phraseology Builder | 按配置的中文民航用语模板生成标准通话 |
| Readback Checker | 比较飞行员复诵与已发布许可 |
| Event Journal | 保存每次请求、决策、指令、确认和异常 |

### 4.1 许可决策流程

```text
飞行员语音/文字
       │
       ▼
语音识别 / 文本输入
       │
       ▼
呼号 + 意图 + 参数解析
       │
       ▼
会话状态与当前管制席位
       │
       ▼
构造结构化 Clearance Proposal
       │
       ▼
确定性 Clearance Validator
       │
       ├── 缺少数据 ──→ 询问补充信息 / 保持等待
       │
       ├── 条件不满足 ─→ 拒绝 / 等待 / 给出安全提示
       │
       └── 条件通过 ──→ 生成标准许可文本
                              │
                              ▼
                         语音播报
                              │
                              ▼
                         飞行员复诵
                              │
                              ▼
                         Readback Checker
```

**关键规则：**

- AI 可以提出候选意图或候选参数，不能直接把状态改成 “Cleared”。
- 所有许可都必须有数据来源、时间戳、有效期和校验结果。
- 数据过期、SimConnect 断开、机场数据缺失或交通状态未知时，禁止发出依赖这些数据的许可。
- 起飞和着陆许可必须通过跑道状态、风况、间隔和运行配置检查。
- 滑行许可必须通过机场滑行路线和相关占用检查。
- 飞行员复诵错误时，要求重读关键项目，不得把错误复诵当作已确认。

## 5. 中文 AI 与语音架构

### 5.1 推荐先采用链式语音管线

```text
PTT / 麦克风
    ↓
VAD / 降噪 / 音频缓冲
    ↓
STT（普通话转文字）
    ↓
术语、呼号、数字和单位归一化
    ↓
AI/NLU 结构化意图解析
    ↓
ATC Core 确定性校验
    ↓
标准中文 Phraseology
    ↓
TTS（普通话语音）
    ↓
无线电音效 / 播放 / 中断处理
```

这种结构比让一个自由对话模型直接生成整段管制许可更容易审计，也便于针对数字、跑道编号、航向、高度、频率和呼号做专项校验。

### 5.2 AI 适配层

建议定义接口，而不是把某个模型写死：

- `ISpeechRecognizer`
- `ISpeechSynthesizer`
- `IAtcLanguageUnderstanding`
- `IAtcDialogueProvider`

可选技术方向：

- Azure Speech：官方支持 zh-CN 普通话实时转写，并提供多种 zh-CN 神经语音；可用于第一版 STT/TTS 适配器。
- OpenAI Realtime API：支持低延迟语音到语音、会话状态、工具调用和打断，适合后续探索自然语音体验。但如果采用它，必须让模型通过受限工具提交结构化意图，再由 ATC Core 校验；不要允许模型绕过 Core 直接播报未经验证的许可。

参考：[Azure Speech Language and Voice Support](https://learn.microsoft.com/en-us/azure/ai-services/speech-service/language-support) · [OpenAI Realtime API Guide](https://developers.openai.com/api/docs/guides/realtime) · [Realtime Conversations](https://developers.openai.com/api/docs/guides/realtime-conversations)

### 5.3 无线电交互方式

第一阶段建议使用独立桌面程序的 Push-to-talk：

- 可配置键盘快捷键或按钮。
- AI 播报时，飞行员按下 PTT 可以中断播报。
- 语音识别失败或置信度不足时，要求重复。
- 保留文字转录和可点击的复诵内容。
- 默认不录制或长期保存原始音频，只保存必要的文字记录和事件日志。

**注意：** 不应假设所有第三方飞机的 COM 面板音频都能通过一个通用 SimConnect 接口接管。第一版先实现独立 PTT 和桌面音频；后续再针对支持的飞机增加频率、COM 面板或音频路由适配器。

### 5.4 密钥与隐私

- 不把 API Key 写入 GitHub、HTML、日志或安装包。
- 桌面端密钥使用 Windows Credential Manager 或用户环境变量。
- 浏览器端不能放长期密钥；如使用 Realtime 浏览器连接，采用服务器签发的短期会话凭证。
- 日志默认保存转录和结构化事件，不保存原始音频。

## 6. IPC 协议（历史建议，当前兼容边界见[阶段二设计](STAGE_2_REVIEW.md#contracts)）

Bridge 与 ATC Host 使用 Windows Named Pipes，传输 UTF-8 JSON Lines。

每条消息建议包含：

```json
{
  "protocolVersion": 1,
  "messageId": "unique-id",
  "sequence": 1024,
  "type": "aircraft.snapshot",
  "timestampUtc": "2026-12-15T12:00:00Z",
  "payload": {
    "callsign": "CCA1234",
    "latitudeDegrees": 39.9,
    "longitudeDegrees": 116.4,
    "altitudeFeet": 5200,
    "indicatedAirspeedKnots": 185,
    "groundSpeedKnots": 178,
    "headingMagneticDegrees": 35,
    "verticalSpeedFeetPerMinute": 600,
    "isOnGround": false
  }
}
```

协议至少需要：

- `bridge.hello` / `host.hello`：版本协商。
- `aircraft.snapshot`：用户飞机快照。
- `traffic.snapshot`：交通目标快照。
- `airport.facility`：机场设施数据。
- `sim.status`：连接、暂停、加载、退出等状态。
- `bridge.heartbeat`：心跳和数据新鲜度。
- `bridge.error`：异常与诊断信息。

协议必须支持版本号、序号、时间戳、重连和全量快照恢复。不要把 C# 内存对象直接跨进程共享。

## 7. UI 与雷达

第一版桌面 UI 建议采用 WPF（.NET 8 Windows），主要区域：

1. 顶部状态栏：MSFS 连接、飞行阶段、机场、当前席位。
2. 无线电面板：PTT、当前频率、输入文本、AI 播报状态。
3. 雷达显示：飞机位置、呼号、高度、速度、航向和航迹。
4. 飞行条：每架飞机的状态、许可、待复诵项目。
5. 告警区：跑道占用、潜在冲突、数据过期和通信故障。
6. 通话历史：飞行员原话、识别结果、管制回复和复诵状态。

初期先用本地机场几何和简化地图投影绘制雷达，不要把在线地图服务当作运行必需品。稳定后再考虑模拟器内工具栏面板；MSFS SDK 的 Communication API / CommBus 可用于 SimConnect 客户端与 WASM 模块、JavaScript gauge 或其他客户端交换事件。

## 8. 可靠性、安全和降级策略

| 故障 | 系统行为 |
|---|---|
| SimConnect 断开 | 显示断开、尝试重连；禁止依赖实时状态的许可 |
| 飞机快照过期 | 标记数据陈旧，禁止自动许可 |
| AI 服务超时 | 回退到确定性提示“请重复/请确认”，不猜测指令 |
| STT 低置信度 | 请求重读，不自动补全关键数字 |
| 机场设施缺失 | 禁止自动生成滑行路线和跑道许可 |
| 跑道状态未知 | 不发起飞/着陆许可 |
| 交通目标缺失 | 显示监视不完整，不宣称已完成冲突检查 |
| Bridge 崩溃 | ATC Host 显示故障；模拟器应继续独立运行 |
| Host 崩溃 | Bridge 可安全关闭；不对用户飞机自动施加控制 |

所有管制许可必须带来源和审计记录，方便复现和排错。

## 9. 建议的代码仓库结构

现有 v0.2 文件保留，逐步重构，不一次性推倒重来。

```text
Chinese-AI-ATC-Pro/
├── .github/workflows/
│   ├── dotnet.yml
│   └── windows-build.yml                 # 后续增加
├── docs/
│   ├── ARCHITECTURE.md
│   ├── ROADMAP.md
│   ├── protocol/
│   │   └── bridge-v1.schema.json         # 后续增加
│   └── adr/
│       ├── ADR-001-out-of-process.md     # 后续增加
│       └── ADR-002-clearance-safety.md   # 后续增加
├── phone-demo/
│   └── index.html
├── src/
│   ├── ChineseAiAtc.Core/                # 现有规则核心，继续演进
│   ├── ChineseAiAtc.Demo/                # 现有命令行演示
│   ├── ChineseAiAtc.SimConnectBridge/   # .NET Framework 4.8
│   ├── ChineseAiAtc.Desktop/            # WPF / .NET 8
│   ├── ChineseAiAtc.Voice/              # STT / TTS / PTT
│   ├── ChineseAiAtc.AI/                 # AI/NLU adapters
│   ├── ChineseAiAtc.Data/               # Airport / Traffic / Weather
│   └── ChineseAiAtc.Tests/              # Unit / contract tests
└── README.md
```

第一阶段仍是模块化单体：Core、Voice、AI、Data 在 ATC Host 内以模块组织；只有 SimConnect Bridge 单独进程。以后确有独立部署需求时再拆服务。

## 10. 分阶段交付计划（早期工程路线）

### Phase A — 架构和 Core 整理
- 为意图、命令、许可和会话建立明确领域模型。
- 把 AI 候选意图与许可状态彻底分开。
- 建立规则测试、通话解析测试和事件日志。
- 定义 IPC v1 协议。

### Phase B — SimConnect Bridge
- 建立 .NET Framework 4.8 Bridge。
- 连接、断开、重连和消息泵。
- 读取用户飞机基本 SimVar。
- 将数据通过 Named Pipes 发送到 .NET 8 Host。
- 用 GitHub Windows Actions 编译验证；最终仍需真实 MSFS 2024 实机测试。

### Phase C — 单机场 ATC 闭环
- 选择一个测试机场。
- 读取机场、跑道和滑行道设施。
- 完成地面/塔台基础会话状态。
- 只在数据齐全且规则通过时产生相应许可。
- 记录飞行员复诵和状态变化。

### Phase D — 中文语音
- PTT、STT、TTS、打断和回读。
- 呼号、数字、跑道、频率、高度和速度词表。
- 驾驶舱噪声下的识别评测。

### Phase E — AI 对话与多席位
- AI 处理自然表达、澄清问题和上下文。
- 结构化输出必须经过 Core 校验。
- 地面、塔台、离场、进近、区域管制交接。

### Phase F — 交通与雷达
- AI 交通和 SimObject 目标。
- 多人交通能力验证及独立适配器。
- 跑道占用、滑行冲突和空中冲突告警。
- 交通条、雷达显示和回放。

### Phase G — 稳定性与发布
- 断线、延迟、无网络、AI 失败、数据过期等故障测试。
- 性能与内存测试。
- Windows 安装包、日志诊断和配置管理。
- 真实 MSFS 2024 环境验证后再发布 v1.0。

## 11. 当前 v0.2 与目标架构的差距

| 项目 | 当前仓库 | 目标架构 |
|---|---|---|
| ATC Core | 简单意图解析和回复规则 | 领域模型、状态机、许可校验和测试 |
| SimConnect | 尚无 Bridge | 独立 .NET Framework Bridge |
| IPC | 无 | Named Pipes JSON 协议 |
| AI | 规则模板 | 结构化 AI/NLU 适配层 |
| 语音 | 无 | PTT + STT + TTS |
| 机场 | 无 | SimConnect Facility Data |
| 交通 | 仅示例飞机快照 | AI / SimObject / Multiplayer adapters |
| UI | 手机离线演示 | Windows 桌面 ATC 控制台 |
| 测试 | 基础构建工作流 | 单元、协议、集成和模拟器实测 |

**不要把 v0.2 误认为已具备实际管制能力。** 它是后续架构演进的起点。

## 12. 参考资料（官方文档）

1. [MSFS 2024 SimConnect SDK](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/simconnect-sdk/)
2. [Programming SimConnect Clients Using Managed Code](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/programming-simconnect-clients-using-managed-code/)
3. [MSFS 2024 SimConnect Samples](https://docs.flightsimulator.com/msfs2024/flighting/samples-tutorials/samples/visualstudio/simconnect-samples/)
4. [MSFS 2024 Simulation Variables](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/simulation-variables/)
5. [SimConnect Facility Data Definition API](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/)
6. [OpenAI Realtime API](https://developers.openai.com/api/docs/guides/realtime)
7. [OpenAI Realtime Conversations](https://developers.openai.com/api/docs/guides/realtime-conversations)
8. [Azure Speech Language and Voice Support](https://learn.microsoft.com/en-us/azure/ai-services/speech-service/language-support)

---

**最终架构决策：先把 ATC Core 做成可信、可测试的规则系统；用独立 Bridge 安全连接 MSFS；再接语音和 AI。AI 是管制员的语言能力，不是管制权限本身。**


## 13. 用户确认的核心交互需求：复诵与自动/手动转频

本节将以下内容作为正式产品需求，后续 UI、会话状态机、语音管线和 SimConnect Bridge 均必须遵守。

### 13.1 复诵模式：三种方式全部保留

用户必须能在设置中选择以下模式：

1. **自动复诵（Auto Readback）**：管制员发出可复诵的指令后，系统根据已发布的结构化许可生成飞行员复诵，并自动通过无线电播报。
2. **手动点击复诵（Click Readback）**：管制员发出指令后，界面显示“复诵”按钮；飞行员点击后，系统才播报该许可的复诵内容。
3. **按键复诵（Hotkey Readback）**：保留可配置键盘快捷键。按下快捷键时，触发与点击按钮相同的复诵动作。快捷键默认值应可配置，不能硬编码为某个不可更改的键。

这三种是“触发复诵的方式”，不是三套不同的许可规则。无论使用哪一种方式，复诵内容都必须从同一份结构化 Clearance 对象生成，避免按钮、热键和自动模式出现不同文本。

### 13.2 复诵内容与状态

建议领域模型：

- `ReadbackMode`: `Automatic`、`ManualClick`、`Hotkey`。
- `ReadbackStatus`: `NotRequired`、`Pending`、`Queued`、`Transmitting`、`Sent`、`Cancelled`、`Failed`。
- `ReadbackRecord`: `ClearanceId`、`ExpectedItems`、`ReadbackText`、`Mode`、`Status`、`CreatedAt`、`SentAt`。

工作流程：

1. ATC Core 完成规则校验并正式发布许可。
2. Phraseology Builder 根据许可生成唯一的标准复诵文本。
3. 系统按当前模式自动排队、等待点击或等待快捷键。
4. 复诵通过当前无线电频道发送；必须等待管制员语音结束，不能与管制播报重叠。
5. 记录复诵已发送、失败或取消，并保留通话历史。
6. 对需要复诵的关键项目（跑道、航向、高度、速度、频率、应答代码等）保留结构化字段，以便后续做复诵核对。

**重要区分：** 自动复诵只代表系统自动生成并播报飞行员的复诵，不代表许可自动成立。许可只能由 Clearance Validator 发布；复诵也不能修改或扩大原许可内容。若用户取消播报、音频失败或无线电频道不匹配，不能把它记录为成功复诵。

### 13.3 转频模式：自动与手动两种方式

频率转换必须独立于复诵模式配置。建议设置：

- `FrequencyTransferMode`: `Automatic` 或 `Manual`。
- `RadioUnit`: `COM1`、`COM2`、`COM3`（按飞机实际设备能力显示）。
- 默认目标电台建议 COM1，但用户可以更改；不得假设所有飞机都有 COM2/COM3。

**自动转频（Automatic Handoff）**

1. 当前管制席位发出“联系某席位，频率 XXX.XXX”的交接指令。
2. 系统解析并验证目标席位、目标频率、频率格式及当前可用 COM 电台。
3. 创建 Pending Handoff；界面显示目标席位、频率和倒计时/等待状态。
4. 飞行员先在当前频道完成该指令的复诵。
5. 当前复诵发送结束后，Bridge 将目标频率写入选定 COM 的 standby。
6. 读取 standby 频率确认写入正确，再执行 active/standby swap（或经过验证的等效调谐操作）。
7. 读取 active frequency，确认与目标频率相符。
8. 只有确认调谐成功后，ATC Host 才把 ActiveStation 切换到目标席位，并允许在新频道继续通信。

**手动转频（Manual Handoff）**

1. 收到交接指令后，系统显示目标席位和目标频率，并保留 Pending Handoff。
2. 飞行员可点击“转频”按钮或使用可配置转频快捷键，要求插件执行调谐；也可直接在驾驶舱内手动调节 COM 电台。
3. 如果飞行员在驾驶舱手动调节，Bridge 监视 COM active frequency；当实际 active frequency 与目标频率匹配时，才确认转频完成。
4. 如果飞机/第三方航电不支持可靠的频率读取或调谐事件，界面必须明确显示“未验证”，提供手动确认流程；不能假装已经完成转频。
5. 频率未匹配时，当前席位仍保留为 ActiveStation，不能提前切换到新席位。

### 13.4 复诵与转频的先后关系

频率交接必须遵守以下顺序，避免飞行员还没复诵就离开当前频道：

```text
当前管制员发出转频指令
          │
          ▼
保存目标席位和频率（Pending Handoff）
          │
          ▼
飞行员复诵当前指令
          │
          ▼
确认复诵音频已在当前频道发送结束
          │
          ▼
       判断转频模式
       ┌──────┴──────┐
       ▼             ▼
    自动转频       手动等待
       │             │
       ▼             ▼
写入待机频率     点击/快捷键/驾驶舱手动调谐
       │             │
       ▼             ▼
切换 active       读取 active frequency
       └──────┬──────┘
              ▼
        核验目标频率
              │
       ┌──────┴──────┐
       ▼             ▼
     匹配           不匹配/失败
       │             │
       ▼             ▼
切换管制席位    保留原席位并提示
```

因此，复诵模式和转频模式是两个独立设置，但它们通过 Handoff 状态机进行协调。例如：自动复诵 + 手动转频、手动点击复诵 + 自动转频、按键复诵 + 自动转频，均应支持。

### 13.5 SimConnect 技术映射

MSFS 2024 官方 SDK 提供读取 COM active/standby frequency 的 SimVar，以及调谐和交换频率的 Key Events。Bridge 应优先通过这些接口实现，并在实机上验证不同飞机的兼容性：

- 读取：`COM AVAILABLE`、`COM STATUS`、`COM ACTIVE FREQUENCY`、`COM STANDBY FREQUENCY`、`COM SPACING MODE`。
- 可选识别：`COM ACTIVE FREQ IDENT`、`COM ACTIVE FREQ TYPE`、`COM STANDBY FREQ IDENT`。
- 调谐事件：`COM_RADIO_SET_HZ`、`COM_STBY_RADIO_SET_HZ`，以及 COM2/COM3 对应事件。
- 交换事件：`COM_RADIO_SWAP`、`COM2_RADIO_SWAP`、`COM3_RADIO_SWAP`（按目标电台使用）。

频率 SimVar 使用 BCD16 单位；Key Event 列表同时提供 Hz 形式的调谐事件。代码必须在 MHz、Hz、BCD16 之间使用经过测试的转换函数，不能直接把显示字符串当成 SimConnect 原始数值。

频率有效性检查必须考虑飞机的 COM 可用性和频率间隔（25 kHz / 8.33 kHz）。不能假设所有飞机都具有相同电台数量、相同调谐逻辑或相同航电实现。

官方依据：
- [MSFS 2024 Aircraft Radio Navigation SimVars](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simvars/aircraft-simvars/aircraft-radio-navigation-variables/)
- [MSFS 2024 Key Events Index](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/key-events/key-events-index/)
- [Aircraft Radio Navigation Events](https://docs.flightsimulator.com/html/Programming_Tools/Event_IDs/Aircraft_Radio_Navigation_Events.htm)

### 13.6 UI 设计要求

无线电主面板必须始终保留：

- 当前管制席位与当前 active frequency。
- COM1/COM2（以及可用时 COM3）的 active / standby 显示。
- 待转入席位、目标频率和转频状态。
- “复诵”按钮。
- “转频”按钮（手动模式或需要用户介入时显示）。
- PTT / 可配置复诵快捷键状态提示。
- 最近一次复诵文本和发送结果。

设置页提供两个独立选择器：

- 复诵方式：自动 / 点击 / 按键。
- 转频方式：自动 / 手动。

同时提供快捷键绑定和目标电台选择。快捷键冲突时提示用户重新绑定。

### 13.7 兼容性和失败处理

- SimConnect 未连接：不执行自动调谐；保留待转频信息。
- COM 电台不可用或故障：不宣称转频成功。
- active frequency 未匹配目标频率：不切换 ActiveStation。
- 飞机不支持指定 Key Event：提示手动调谐，不静默失败。
- 复诵音频还未结束：禁止提前转频。
- 用户在待转频期间取消/收到新指令：根据 HandoffId 取消旧任务，避免旧频率延迟覆盖新频率。
- 自动转频失败：保留当前频道状态，显示目标频率和手动操作提示。
- 记录每次复诵、调谐命令、实际频率读数和切换结果，便于排错。

### 13.8 验收标准

1. 自动复诵模式下，收到可复诵许可后自动播报正确复诵，且不与 ATC 播报重叠。
2. 点击复诵模式下，不点击按钮就不会自动播报；点击一次只触发一次。
3. 按键复诵模式下，配置快捷键可以触发同一条复诵，且不会重复排队。
4. 自动转频模式下，先完成当前频道复诵，再调谐；确认 active frequency 匹配后才切换席位。
5. 手动转频模式下，点击/快捷键或驾驶舱手动调谐可完成转频；未匹配时保持原席位。
6. 复诵和转频模式可以任意组合，互不覆盖设置。
7. SimConnect 断线、COM 不可用、调谐失败或频率不匹配时，均能安全降级。
8. 上述功能在至少一架默认 MSFS 2024 飞机上完成端到端测试后，才标记为“已验证”；不能只凭代码编译成功就标记完成。


## 14. 全国原创模拟频率网络（正式产品要求）

用户已明确要求：全国机场各管制席位频率、全国城市区调频率均由本项目自行设计和编写，不参考、复制或导入任何真实民航频率表。此要求是数据设计的硬性约束。

### 14.1 频率数据来源原则

- 所有 MHz 数值均由 Chinese AI ATC Pro 项目原创规划、编写和维护。
- 不从真实机场 AIP、航图、真实 ATC 频率网站、在线航图服务或其他真实频率数据库导入数值。
- 不从 MSFS 自带机场导航数据或第三方机场插件中读取机场无线电频率来自动填充本项目频率。
- MSFS 的机场标识、位置、跑道、滑行道和机场设施可作为机场识别/场景几何数据来源；但频率字段必须由本项目频率计划提供，与模拟器机场设施频率字段隔离。
- 频率值虽为原创，仍必须满足目标 MSFS 飞机 COM 电台实际支持的调谐范围、频道间隔和调谐编码要求。遵循设备技术限制不等于引用真实频率分配。
- 所有数据文件必须标注 `origin: "project-authored-fictional"`、计划版本和更新时间。不得把示例数据误标为全国完整数据。

### 14.2 全国三级频率网络

**A. 机场管制席位（每个纳入项目覆盖范围的机场）**

标准机场席位：

- 放行（Clearance Delivery / DEL）
- 地面（Ground / GND）
- 塔台（Tower / TWR）
- 离场（Departure / DEP）
- 进近（Approach / APP）

可扩展席位：

- 机坪/机位协调（Apron / Ramp，按机场需要启用）
- ATIS 信息播报（单独作为信息服务，不混入管制席位许可状态）

每个机场记录都为上述标准席位预留独立频率字段。机场规模较小时，可将席位标记为 disabled，或配置明确的合并席位映射；不能因为席位合并而丢失原始席位定义。正式计划 0.5.0 当前对全部机场采用 APRON 与 GND 合并：六个逻辑席位、五个通信组，二者启用、同频并双向互认。

**B. 城市终端管制**

每个模拟城市可配置终端区席位，包括进近、离场或合并终端席位。它们与机场 APP/DEP 的关系由项目定义的交接图管理，不能简单假设每个机场都拥有独立终端区。

**C. 城市区域管制（ACC / 区调）**

全国每个项目覆盖城市配置至少一个原创区调席位和频率。繁忙城市可继续拆分为多个逻辑扇区，例如低空/高空、东/西或进/离场扇区。每个扇区拥有独立 ID、频率和覆盖区域引用。城市区调网络通过项目自建的区域邻接关系连接，支持跨城市交接。

### 14.3 频率目录的数据结构

建议新增 `data/frequency-plan.json` 作为正式频率主数据，按以下实体管理：

- `FrequencyPlan`：计划 ID、版本、原创数据来源标记、更新时间和技术兼容配置。
- `Region`：模拟管制大区。
- `City`：城市模拟管制节点及其所属区域。
- `Airport`：计划机场 ID、`airportRecordId`（项目机场目录键）、名称、城市 ID、可选模拟器机场标识和席位配置。
- `ControllerPosition`：席位 ID、席位类型、显示名称、频率 MHz、频道间隔、电台选择和启用状态。
- `AccSector`：区调扇区 ID、城市 ID、扇区名称、频率 MHz、覆盖区域和相邻扇区。
- `HandoffRoute`：席位交接关系、目标席位 ID、交接条件和目标频率引用。

频率数值只在主数据中定义一次。ATC 对话、自动转频、手动转频和 UI 都通过 `positionId` / `sectorId` 引用频率，禁止在代码里散落硬编码频率。机场频率使用 `airportRecordId` 作为项目键；MSFS 设施证据只用于模拟器绑定，不作为频率编制前置条件（schema v2，2026-12-23 用户确认）。

### 14.4 原创频率分配与冲突检查

项目自行设计频道分配规则：

1. 为每个机场席位、终端席位和区调扇区分配项目原创频率。
2. 默认优先避免全国范围内重复；当可用频道资源不足时，只允许在项目定义的非重叠覆盖区域之间复用。
3. 对覆盖区域重叠、相邻扇区、机场相邻席位和交接链路进行冲突检查。
4. 对同一机场的不同席位默认分配不同频率，除非项目明确配置为合并席位。
5. 频率必须通过目标电台支持的频道间隔和调谐能力校验。
6. 频率目录变更必须增加版本号，并记录修改人、原因和变更前后值。
7. 全国数据发布前运行完整校验：重复频率、无效频道、缺失席位、交接目标不存在、城市/区域关系断裂和未覆盖机场。

频率分配辅助工具可以检查或生成候选值，但候选值必须由项目维护者确认后写入主数据；工具不得连接真实频率数据库，也不得以真实频率为种子或模板。

### 14.5 自动转频与全国席位图的连接

自动转频不再只保存一段目标频率文本，而是从全国频率目录读取目标席位：

- 当前席位 ID
- 目标席位 ID
- 目标频率
- 目标电台 COM1/COM2/COM3
- 复诵状态
- 调谐状态
- 实际 active frequency 验证结果

典型离场交接链：

```text
机场放行 → 机场地面 → 机场塔台
                       ↓
                 机场离场/终端离场
                       ↓
                  城市区调扇区
                       ↓
                相邻城市区调扇区
```

典型到达交接链：

```text
城市区调扇区 → 目的城市区调/终端进近
                         ↓
                    机场进近
                         ↓
                    机场塔台
                         ↓
                    机场地面
```

具体链路由机场和航路配置决定，不能把上述示意图当作每个机场的固定流程。

每次交接都必须引用频率主数据中的有效目标席位；频率目录没有对应记录时，系统应提示“目标席位频率未配置”，禁止编造频率或执行自动调谐。

### 14.6 全国覆盖数据的建设步骤

1. 先确定项目机场目录范围，并建立全国机场 ID 清单。
2. 建立城市与模拟管制大区目录。
3. 为每个机场创建标准席位记录。
4. 为每个城市创建区调席位；必要时拆分扇区。
5. 由项目原创编写频率，并运行冲突与设备兼容性校验。
6. 建立机场、终端区和城市区调之间的交接图。
7. 先选择少量测试机场完成端到端转频，再逐批扩展全国目录。
8. 全国数据覆盖完成前，UI 必须显示“部分覆盖”，不能宣称全国频率目录已经完成。

### 14.7 验收标准

- 所有频率均能追溯到项目原创频率主数据。
- 代码、语音模型和 MSFS 机场设施数据均不能私自覆盖频率主数据。
- 任一机场可以查询 DEL/GND/TWR/DEP/APP 席位配置及启用状态。
- 任一城市可以查询其终端席位和 ACC 区调扇区。
- 交接只能指向存在且启用的目标席位。
- 自动/手动转频均使用同一频率主数据。
- 频率目录冲突检查通过后才可发布新版本。
- 全国覆盖状态按已配置机场和城市的实际数量统计，不以空模板或示例数据冒充完成。


## 15. 已确认的全国机场覆盖范围

产品范围已确认：**仅中国大陆民航运输机场**，不含港澳台地区、通用航空机场、私人机场和纯军事机场。

按中国民航局截至 2025-12-31 的名录/统计口径，首个机场目录基线为 270 个颁证运输机场，其中 266 个有定期航班通航。270 个均纳入机场档案目标；定期航班服务状态作为独立字段记录，不能把未开通定期航班的机场当作已正常运行机场。

机场身份名录可使用民航局公布的机场名称和行政归属作为参考，但只用于机场识别，不用于频率。真实塔台、地面、放行、离场、进近、终端和区调频率一律禁止导入。全部频率由项目原创编写。

新增数据文件：
- `docs/AIRPORT_COVERAGE.md`：覆盖范围、来源边界和建库门槛。
- `data/airport-catalog.json`：机场目录主清单和基线元数据。
- `data/frequency-plan.json`：引用机场目录 ID，专门保存原创频率和席位/交接配置。

截至 2026-12-16，机场目录有 270 条候选身份，映射账本有 270 条待采集记录。正式频率计划的大区、城市、机场、交接路线均为空。


## 16. 2026-12-16 — MSFS airport-base decision (Option A)

The user confirmed that the product uses the airports and scenery available inside MSFS 2024 as its airport base. The project independently builds the Chinese ATC system on top of those airports.

- Runtime airport identity, installed-scene availability and airport geometry must come from MSFS 2024 facilities/scenery or a supported scenery adapter, to the extent those interfaces expose the data.
- Default and installed supported third-party scenery are in scope. Record source and capability per airport/geometry element.
- Do not use external real-world primary-city, administrative-location or scheduled-service evidence as a prerequisite for airport mapping.
- The existing 270-airport list is a candidate coverage index, not proof of installed scenery availability. Current MSFS scene/facility matches verified: 0/270.
- All project frequencies, airport controller positions, terminal/ACC sectors, handoff routes and ATC phraseology are project-authored. Never import real-world frequencies/procedures/handoff tables, and never use MSFS airport frequency fields as the project's frequency source.
- If MSFS or a scenery adapter does not expose an airport/geometry field, report it as unavailable. Do not fabricate coordinates, runways, taxiways, parking stands or live telemetry.
- The earlier requirement to collect 270 primary-service-city and 270 physical-administrative-location citations is superseded. The old research log remains archived for traceability only.
- Any production schema changes needed to represent scenery source, match state or geometry capabilities belong to the later V2 Stage 2 architecture review; do not silently mutate the schema during this decision update.

<a id="stage2-data"></a>
## 17. V2 阶段二首轮设计 · 机场标识与原创网络（2026-12-16）

🔄 ARCH-201 评审范围为 MOD-02 至 MOD-05 和 MOD-19。方案 B 允许先完成设计和离线验证。以下是建议的数据关系，未变更正式结构或运行逻辑。

### 已核对的接口

| 对象 | 仓库现状 | 对后续设计的影响 |
|---|---|---|
| [机场目录](../src/ChineseAiAtc.Core/Models/AirportCatalog.cs) | AirportCatalogRecord.Id 是内部编号，SimulatorAirportIdent 可以为空 | 规划时只引用稳定编号，不用名称、城市标签或顺序号推断 ICAO |
| [设施账本](../src/ChineseAiAtc.Core/Models/MsfsAirportMapping.cs) | AirportRecordId 关联目录，设施、地景、几何、证据各自记录 | 仅已核验的设施可绑定运行环境，先核实来源与时效，再按功能检查几何字段 |
| [频率计划](../src/ChineseAiAtc.Core/Models/FrequencyPlan.cs) | AirportCatalogId 指向目录；v2 FrequencyAirport 有 Id、AirportRecordId、CityId、可选 SimAirportIdent、Positions | 频率编制使用项目 airportRecordId；模拟器绑定仍由账本另行核验。v2 不要求 simAirportIdent |
| [频率校验器](../src/ChineseAiAtc.Core/Services/FrequencyPlanValidator.cs) | 接受 schema v1/v2。v1 空模拟器标识产生 SIM_AIRPORT_IDENT_REQUIRED；v2 要求 airportRecordId 且可无 simAirportIdent。城市、席位、扇区和交接目标有引用校验 | 频率计划不能伪造模拟器证据；模拟器绑定由独立账本在运行前核验 |
| [无线电接口](../src/ChineseAiAtc.Core/Services/IRadioController.cs) | 要求读回、写入备用侧、激活与再次读回 | [现有 Bridge](../sdk/bridge.cpp) 提供 COM1/2 主备独立读取及受限活动频率直写，备用写入和交换仍缺失 |

### 离线草案到运行时的建议步骤

1. 按目录 ID 关联机场草案。建议草案包含 airportRecordId、cityNodeId、positionIds 和版本。候选城市仅供命名参考。城市终端、区调扇区、相邻关系、席位合并和交接边由项目独立设计。
2. 对草案检查机场 ID 唯一性、引用完整性、频率间隔和冲突、交接方向及可达性。草案不写入正式主表，也不触发调谐。没有模拟器标识不妨碍这一层检查。
3. 依据同一目录版本和当前模拟器安装的有效账本按 ID 关联。设施键使用 ICAO 与 Region 组合。标识缺失、多义、已拒绝、证据过期或不同设施共享相同 ICAO 而运行接口无法区分时，阻止该机场自动启用，保留原因与手动路径。不得把不完整清单判为机场不存在。
4. 已核验的设施仍需独立检查目标功能。缺少滑行网络时停用路线和绿色箭头，缺少机坪数据时显示未知。地景包存在不证明画面已加载。可靠数据支持的其他功能可继续。
5. 仅将已具备足够证据的配置交给正式频率验证与交接逻辑。不能把模拟器中的真实频率当作项目数据。记录计划版本、目录版本、扫描摘要和被排除条目的原因，避免更换地景后复用过期绑定。

### 核查场景与下一项工作

| 条件 | 设计预期 |
|---|---|
| 270 个候选均未实测 | 保留 270 个可规划编号，可自动启用的实机映射为 0 |
| 唯一候选尚无人核准且未通过自动规则 | 进入审核，不生成运行绑定 |
| 同一设施被两个目录 ID 选中 | 报告冲突，禁止相应自动绑定 |
| 设施已核验，机坪未知 | 可使用其他已有证据，机坪维持未知 |
| 备用频率不可读、复诵未结束或活动频率不匹配 | 保留原席位，提示等待或人工处理，不记录虚假成功 |

<a id="arch201-review"></a>
### ARCH-201 · 机场身份、设施证据与频率计划兼容性复核（2026-12-17）

🔄 阶段二评审稿。范围沿用 MOD-02 至 MOD-05、MOD-19。下文区分仓库现状、复核结果和建议，未修改数据格式、产品代码或批准运行计划。

#### 1. 同一机场如何跨文件识别

| 对象 | 识别依据 | 关联约束 |
|---|---|---|
| [机场目录](../data/airport-catalog.json) | 在指定 `catalogId` 下使用 `airportRecords[].id`，以 `catalogVersion` 选定快照 | ID 精确匹配，跨版延续要核对同一机场。行号、名称、源页码和城市均不作为外键 |
| [设施账本](../data/msfs-airport-mapping.json) | 每个 `airportRecordId` 对应一条目录记录，核实后才关联设施 | 设施键沿用去首尾空格并转大写的 `ICAO` 与 `Region` 组合。Region 是 ICAO 区域码，国家证据单独验证。禁止两个机场共用同一选中设施 |
| [节点草案](ARCH_202_AIRPORTS.csv) | 按 `airportRecordId` 找服务节点 `nodeId` | 允许多机场共用一个节点。查找进近、塔台等席位仍需目的机场与具体席位 ID |
| [原创频率计划](../data/frequency-plan.schema.json) | `planId`、`planVersion` 和计划内 `airports[].id` 定位一行；v2 机场行有 `airportRecordId` | v1 旧计划仍兼容。v2 以 `airportRecordId` 关联目录记录；`simAirportIdent` 可为空，不能把 `cityId` 或计划内机场 ID 当作 MSFS 设施键 |
| [航线与交接](ROUTE_COVERAGE_DESIGN.md) | 起降机场键、方向和精确航线版本确定覆盖，再按计划查席位和频道 | 同一节点的两个机场仍须分别检查出发和到达。通过机场关联只允许继续核对航线，不能触发调频 |

#### 2. 目录换版风险与处理建议

[现有校验器](../src/ChineseAiAtc.Core/Services/AirportCatalogValidator.cs) 要求第 n 行 ID 为按 n 补足四位的 CN-APT 编号，来源页按每十行计算。[结构定义](../data/airport-catalog.schema.json) 也限定恰好 270 行。因此现有规范只适合冻结的 2025-12-31 基线。若按新版来源顺序重新发号，同一个编号可能指向另一座机场。

建议保留当前 270 个编号和原文件顺序。显示排序用副本。换版时先对照原快照逐个核对身份字段，再核对归属和设施证据，禁止用新行号覆盖旧 ID。改名保留经核实的旧 ID，重审受影响的证据。增删、迁址或一对多关系有疑义时，保留历史引用并暂停受影响的自动绑定，待核清身份后再迁移。若未来目录条数或顺序改变，应先评审新版结构与校验器，不放松 v1 检查或用占位行凑数。

#### 3. 从目录到运行计划的条件

1. **固定输入。** 先验证每份文件的版本和结构。核对目录与账本键集合相等、无重复，再按 ID 关联。账本 v2 目前没有目录版本字段，`ledgerVersion` 也不能表示本次扫描。建议在候选绑定时一起记录目录 ID 和版本、计划 ID 和版本、适用的 MSFS 安装与地景范围、源扫描摘要和逐机场证据摘要。来源不明只保留规划用途。
2. **核实设施。** 依照[账本校验规则](../src/ChineseAiAtc.Core/Services/MsfsAirportMappingLedgerFactory.cs)检查 `verified-match`、`verified`、唯一选中设施、无未决候选，并有有效的自动审核或人工批准证据。自动路径仍按[现行规则](AIRPORT_MAPPING_AUTOMATION.md)核验完整扫描、名称、国家、区域、坐标与唯一性。无精确同名项、否决、未扫描和已证实不可用分别保留。只有 ICAO 且无法区分设施时不自动绑定。
3. **重验来源。** [逐机场摘要](../src/ChineseAiAtc.Core/Services/AirportFacilityMatchPlanner.cs)关联源扫描摘要、机场 ID、名称、省区、民航地区、模拟器标识和规则版本。更换扫描、身份字段或规则后重新核验。更换地景或安装后若无法证明原证据仍适用，暂停相应自动绑定。即使摘要相同也须核对当前批准、拒绝和地景状态。
4. **按功能降级。** 设施匹配、地景可见和几何可读分别记录。`facility-only` 不证明地景可见。旧账本省略机坪时按 `unknown` 处理，明确零条才记 `no-records`。滑行点或路径仅一项存在时为 `partial`，不生成路线或箭头。存在廊桥记录也不能推断某个机位已连接廊桥。保留有独立证据支持的本地管制。
5. **核对计划。** v1 保持只读兼容；v2 候选保留计划内机场及席位 ID，另列 `airportRecordId`，同一计划内一一对应。频率主表不要求模拟器标识，使用项目机场目录 ID 通过结构校验。运行前再按目录版本和当前模拟器安装的有效账本按 ID 关联；未绑定机场不能进入实机 COM/设施操作。严禁把示例、模拟器频率或现实频率填入正式计划。
6. **切换与回退。** 逐项复查席位归属、项目原创来源、频道间隔、冲突和有向交接。结构或引用失败时整份候选不发布，列出受影响的机场和航段，不缩减分母。当前有效版本只在证据仍适用时继续。待交接未结束时不切版，过期回执无效。主备独立遥测不能证明交换成功。调频仍受 ARCH-203 控制，飞行员始终可接管。

**兼容性结论。** v1 机场对象禁止附加字段，继续保留；v2 已正式支持 `airportRecordId` 和空 `simAirportIdent`。[现有 JSON 读取器](../src/ChineseAiAtc.Core/Services/FrequencyPlanJson.cs) 读取现有字段，[校验器](../src/ChineseAiAtc.Core/Services/FrequencyPlanValidator.cs) 接受 schemaVersion 1 和 2。不得把目录版本、账本版本、频率计划版本视为可互换的版本号。MSFS 设施证据仍然属于模拟器绑定层，不是频率数据的来源或前置条件。

#### 4. 离线复核证据与验收边界

基于 [main 快照 47b556c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/47b556c4be7dd6c19cffd828e753e293888a5f18)。以下为逐行比对及内存副本推演，没有运行新的生产校验器或连接 MSFS。

| 复核方法 | 结果与含义 |
|---|---|
| 比较目录 0.7.0、账本 0.2.0 和 ARCH-202 分组表的所有机场键 | 三份各 270 条，键集合一致，无重复。分组表的机场名、省区也逐一相符。260 个节点中 10 个各关联两场 |
| 核对目录标识、账本证据与正式频率主表 0.1.0 | 270 条模拟器标识均为空，账本 270 条均待采集且无设施证据。计划目录 ID 相符，但大区、城市、机场、交接路线均为空。可自动绑定 0/270 |
| 倒排账本，另以第二条替换第一条形成重复 | 倒排后按键可还原全部关联。重复副本仍有 270 行，但缺失 CN-APT-0001 并重复 CN-APT-0002，须拒绝 |
| 在目录副本交换首都 CN-APT-0017 与大兴 CN-APT-0046 两行 | ID 集合不变，按当前顺序公式有两处编号和两处来源页不符。若再按行重发编号和页码，这两项检查均无法发现两个 ID 所指机场已互换。两场还共用 CN-CITY-0005，节点也无法消歧 |

**待定**　上述跨版本身份延续规则和独立机场键迁移方案尚待确认。实机按 [AIRMAP-001 至 004](PHASE_GATES.md#deferred-live-checks) 先采集大兴、济南，再对照第三方地景、设施与几何能力。阶段二后续评审按 ARCH-202 核查并席、节点归属和有向交接。此处没有批准变更正式目录、频率或产品状态。

## 18. V2 阶段二 · 机场、并席与连续区调交接

🔄 ARCH-202 [全国节点分组与交接评审稿](ARCH_202_NETWORK.md) 使用 270 个机场键、260 个项目节点与 570 条有向测试连接。[离线复核](ARCH_202_CHECKS.md) 发现 229 个节点只有一个连接。建议单独保存 airportRecordId，保留计划内机场 ID。旧版本不变。并席仅共享通信组，交接需识别具体席位。

## 19. V2 阶段二 · 连续区调交接和 COM 能力

🔄 ARCH-203 [交接时序与设备能力矩阵](ARCH_203_HANDOFF.md) 建议把具体席位 ID 与管制角色分开，用交接编号关联每次异步操作，保留飞行员接管优先权。只有新鲜且与本次任务匹配的活动侧读数才能确认交接。[离线推演](ARCH_203_CHECKS.md) 使用合成事件，实机能力待 LIVE-01、LIVE-02 核验。

☐ ARCH-204 下一项评估 229 个单连接节点的故障影响、备用交接和人工处理路径。

## 20. V2 阶段三 · 区调席位与交接进度

☑️ ARCH-203-W03　[连续区调交接](ARCH_203_HANDOFF.md#center-session-w03)完成离线验收。巡航和下降时，同为 Center 的不同席位可按生效航线逐段交接。错误方向、缺失覆盖、身份不匹配、越席、撤权及旧激活标识均不能推进交接。已核对重复席位下的改航起点与进度。 交接依据、接口及设备限制见[会话说明](API_REFERENCE.md#center-boundary-v2)。ARCH-204 已有[备用交接评审稿](ARCH_204_FALLBACK.md)，运行规则尚未批准。

## 21. V2 阶段三 · 独立确认目标席回应

☑️ ARCH-203-W04　[目标席回应核验](API_REFERENCE.md#controller-contact-v2)已通过[13 项新增离线回归](TESTING.md#controller-contact-tests)。主备频率读回、逻辑换席和通信确认分别记录。只有换席后收到与本次交接及可信来源一致的新回应，联系状态才为 Confirmed。超时和来源撤销均不能触发备用或重复写入。 可信 Host 负责来源授权和消息验证，Core 负责[会话关联、时间核对与防重放](ARCH_203_HANDOFF.md#contact-session-w04)。逻辑席位健康、联系确认和电台状态独立处理。

## 22. V2 阶段三 · 待交接目标的健康事件

☑️ ARCH-204-W01　[待交接目标席与有向连接状态核验](API_REFERENCE.md#availability-session-v2)已通过[15 项新增离线测试](TESTING.md#availability-tests)。按授权来源、代次、计划版本、覆盖版本、频率版本、对象与方向隔离事件，分别保留最高序号。恢复、未知、冲突、过期及摘要不符均不会重新采用旧故障。 [会话证据核对](ARCH_204_FALLBACK.md#availability-w01)独立于 W04 联系状态和 W01 电台协调器。超时、语音失败、断线和遥测异常均不能替代 Host 发布的明确失效事件。

## 23. 2026-12-17 · 用户确认：技术复杂性留在后台

用户确认机场编号、席位并席、全国区调划分、导航数据版本兼容及备用管制均由项目内部设计和处理，不再作为用户逐项确认事项。

- ARCH-201：机场身份 ID 稳定不变；目录、地景和设施标识作为独立关联证据管理。
- ARCH-202：机场管制职责默认独立，只有项目规则审核通过的通信组才共享；全国终端区和区调网络由项目原创设计。
- ARCH-203：正常转频默认全自动，内部状态核验和恢复不要求飞行员逐步确认。
- ARCH-204：备用席位仅在规则已审核、授权、有效且设备能力已验证时自动启用；其余保护在后台执行。
- AIRAC：支持版本自动识别、映射和标准化，保持用户当前有效飞行计划意图；不要求用户手动选择技术版本，不静默篡改航路或伪造航点。

正常游戏不主动注入故障或数据冲突。自动化测试可以在隔离环境模拟异常。外部模拟器或第三方机模故障无法保证绝对为零，Host/Core 必须自动恢复或安全降级，不要求用户诊断内部原因。此决议不代表实现或实机验收已完成。

## 24. V2 阶段三 · 周边交通投影与放行隔离

交通链路分为三层：

1. **SimConnect Bridge**：采集周边飞机对象的身份、位置、地速、垂直速度、真地速航迹、接地状态和样本时刻。批次计数/entry/对象 ID 必须一致。
2. **LiveAirportBridgeHost**：绑定 Bridge 进程实例、flight generation、request ID 和基础自机遥测序号；独立验证每行字段、摘要计数、传输完整性和样本年龄。
3. **TrafficSeparationEvaluator**：只消费完整、新鲜、同进程同代次的样本；显式接收策略阈值；计算当前时刻位置并输出 TrafficProjectionStatus。

第三层不是 IOperationalClearanceEvidenceProvider，其结果类型与放行门的 TrafficSeparationStatus 不同，避免无意把“模型范围内未预测冲突”当作已满足运行间隔。跑道占用和机场本地天气证据仍是独立数据源；只有这些证据全部经过可信 Host 验证后，才可由后续适配器组装审核证据。

## 25. V2 阶段三 · 跑道占用观测与放行隔离

跑道观测链路分为三步：

1. **审核设施接收**：LiveAirportFacilityReceiver.TryBind 将当前 Bridge 进程与已审核的机场映射、场景证据绑定；Current(currentEvidence) 每次使用前重新检查证据撤销和遥测新鲜度。runway 行数、索引、中心坐标、方向、长度、宽度、主/次端标识和标志位均需验证。
2. **跑道唯一匹配与几何**：RunwayOccupancyEvaluator 将请求的 runway end 精确匹配到 primary/secondary 端；建立以中心坐标和真航向为基准的矩形，计算飞机参考点的 along/cross runway 距离。若多个设施行匹配同一端，结果 Unknown。
3. **动态飞机观测**：只接受完整、新鲜、同进程同代次且时间对齐的 traffic snapshot；将用户飞机和其他飞机都投影到跑道矩形。接地飞机在区域内表示 AircraftOnRunway，低于显式 AGL 保护阈值的未接地飞机表示 LowAircraftWithinRunwayFootprint。

该层输出独立的 RunwayObservationStatus，不直接生成 operational RunwayOccupancyStatus。NoSurfaceOrLowAircraftDetectedWithinObservedSet 只描述本次完整 SimConnect 飞机对象集合；不证明地面车辆、外部多人联机提供器或所有地景对象均已覆盖。生产证据提供器和放行门继续 fail-closed。

## 26. V2 阶段三 · 机场邻近地面环境天气观测

天气观测链路分为三步：

1. **Bridge/Host 样本**：Bridge 读取 AMBIENT 压力、风、粒子能见度、温度和降水，并保留 sample latitude/longitude、sample elapsed 和 age。Host 核对 weather age 与两个 elapsed 时钟的关系，过期或时钟不一致时清除天气样本但不停止普通遥测。
2. **机场邻近性资格**：AirportAmbientWeatherEvaluator 使用当前已审核的机场设施根坐标，核验 process/generation/sequence、样本新鲜度、自机接地状态、AGL、天气点与自机距离以及天气点与机场参考点距离。
3. **输出隔离**：只输出 LocalAmbientSampleAvailable 或 Unknown。该层不提供 METAR/RVR/云底，不输出 WeatherOperationalStatus.WithinLimits，也不连接生产放行门。

MSFS 2024 的 AMBIENT 天气 SimVar 按用户飞机位置计算；旧 SimConnect 天气站/插值天气请求函数已标记 deprecated。AMBIENT VISIBILITY 是粒子能见度，不是 RVR。远离机场或处于空中的用户飞机不能为机场生成地面天气证据。

## 27. V2 阶段三 · METAR/SPECI 解析与来源隔离

METAR 链路分为三层：

1. **模拟器来源适配（传输层首轮实现，来源调用仍待实机核验）**：官方 SimConnect CommBus API 已明确支持 JavaScript 的 `RegisterCommBusListener().callSimConnect(name, json)` 与 C++ 的 `SimConnect_SubscribeToCommBusEvent`。项目建立了固定事件名、版本化 JSON envelope、单包限制和 Bridge 接收入口。候选 `GET_METAR_BY_IDENT` / `GET_METAR_BY_LATLON` 的 listener 文档仍为 Work In Progress，参数与返回 schema 未公开；因此来源调用与字段提取必须注入经实机验证的 provider，不猜测签名。
2. **MetarReportParser + Host message parser（解析层首轮实现）**：Host 只接受版本、GUID、机场四字码、ASCII 原始报告均通过校验且 METAR 站点与请求机场一致的消息；再交给既有解析器。未知 token 保留，缺失值不推断。重复 requestId 被抑制。
3. **新鲜度与运行限制（仍未完成）**：必须将 DDHHMMZ 解析结果结合显式新鲜度策略，再核验报告站点/机场匹配、RVR/云底/风字段完整性及适用运行限制。只有独立审核后才能提供 WeatherOperationalStatus。

解析器的 Success 仅代表报告头和语法被识别，不代表机场天气证据完整或适合运行。CommBus 传输层虽使用已公开的 SDK 接口，但 METAR provider 的真实调用参数/返回对象尚未实机确认；来源未验证、消息未通过 Host 校验或新鲜度未审核时，生产机场天气仍为 Unknown。


## 28. V2 阶段三 · Bridge 进程监督与自动恢复（R01.10）

`LiveAirportBridgeSupervisor` 在 .NET Host 层监督单个 `LiveAirportBridgeHost` 会话。子进程意外退出或启动异常时，先清除当前会话引用并释放旧进程，再按 1、2、5、10、30、60 秒的有界退避序列创建全新会话。每次创建必须使用新的 Host/Bridge 进程实例 ID；旧会话的 telemetry、weather、traffic 和 METAR 快照在重连间隙不可见，不能跨进程复用。

`telemetry_stale` 本身不立即触发进程重启：Bridge 仍可能在同一 SimConnect 会话恢复有效采样，Host 继续按单调时钟使旧样本失效。进程退出或启动失败才由 supervisor 触发进程级重启。取消 supervisor 时停止重试并只清理自己拥有的 Bridge 子进程，不关闭 MSFS。

该服务的单元测试只证明进程监督状态机、退避重试、取消及旧数据隔离；它不替代真实 Windows/MSFS 2024 的 SimConnect 断线恢复测试，也不证明 Coherent METAR provider 或 CommBus 实际收发。桌面 Host 尚需在正式集成时提供会话工厂及最新场景审核状态。

### 2026-12-31 · 实时机场设施共享（LocalTC 移植）

`MainWindow` 创建会话级 `LocalTcAirportFacilityCache` → `HostPc01BridgeFacilitySource` 的附近/详情查询 → `LocalTcAirportCandidates` / `Pc01RuntimeAirportIdentification` → `HostCurrentAirportWorkspace`；三个地图入口使用同一个 `RunAsync` 缓存回包，按其原有严格解析器投影几何。`CanLoadFacilityMap` 是显示能力，`IsIdentified` 仍代表项目管制绑定。Cache 双重解析成功才保存，失败可重试，保留原 Bridge 独立设施查询机制（不是单连接重构）。PC-01 的历史扫描/账本仅用于独立核验。
