# Chinese AI ATC Pro

**开源许可：AGPL-3.0-or-later。** 本项目程序及移植部分按 [LICENSE](LICENSE) 发布，第三方来源及修改记录见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)。发布包的 `SOURCE.txt` 指向对应提交的完整项目源码。仅供飞行模拟使用，不作担保。

中文 AI 空中交通管制插件，目标平台为 **Microsoft Flight Simulator 2024（MSFS 2024）**。

> 当前仓库是从零建立的开发原型。当前代码实现确定性中文通话解析与保守型回复规则；它还不是可连接 MSFS 2024 的完整插件。
>
> 现在把“开发完成”和“电脑操作验证”分开：开发状态见[最新交接](docs/HANDOFF.md#44-个模块与逐项状态)，需要在你电脑上验证的任务见[电脑操作验证清单](docs/PC_VERIFICATION.md)。


## 2026-12-16 开发进度

V2 阶段二技术架构研究进行中。方案 B 将实机验证安排在发布前，270 个候选机场仍待实测。详见 [最新交接](docs/HANDOFF.md#current-plan-b) 和 [验收规则](docs/PHASE_GATES.md#deferred-live-checks)。

## 项目目标

- 为 MSFS 2024 提供中文普通话无线电 ATC 体验。
- 支持地面、塔台、离场、进近和区域管制席位。
- 识别飞行员自然语言呼叫，并保留通话会话状态。
- 后续接入普通话语音识别（STT）、语音合成（TTS）和 AI 对话。
- 通过独立 SimConnect Bridge 读取模拟器飞行数据。

## 技术架构

- [完整架构研究与设计](docs/ARCHITECTURE.md)
- [开发路线图](docs/ROADMAP.md)
- [项目主说明](PROJECT_MASTER.md)
- [完整功能需求与打钩清单](docs/REQUIREMENTS.md)
- [当前开发状态](docs/DEVELOPMENT_STATUS.md)
- [已确认设计决定](docs/DECISIONS.md)
- [新窗口交接记录](docs/HANDOFF.md)

## 核心交互设计（架构已纳入，尚待实现）

- 复诵模式：自动复诵、手动点击复诵、可配置按键复诵。
- 转频模式：自动转频、手动点击/快捷键转频，并检测驾驶舱手动调谐。
- 频率交接顺序：先在当前频道完成复诵，再执行转频；只有确认 COM active frequency 匹配后才切换管制席位。
- 复诵与转频是两个独立设置，可自由组合。

详见 [架构文档第 13 节](docs/ARCHITECTURE.md#13-用户确认的核心交互需求复诵与自动手动转频)。

## 全国机场覆盖范围

- 范围已确认：中国大陆民航运输机场，不含港澳台、通航、私人和纯军事机场。
- 现有 270 条机场记录只作为全国覆盖候选索引，不代表这些机场均已出现在用户当前 MSFS 安装中。
- 运行时机场设施清单与几何能力以 MSFS 2024 SimConnect 为准；缺失或无法读取的字段明确标记，不编造。
- [机场覆盖范围与建库规则](docs/AIRPORT_COVERAGE.md)
- [机场目录候选清单](data/airport-catalog.json)
- [机场目录 Schema](data/airport-catalog.schema.json)
- [城市/服务区域节点候选名单](data/city-node-candidates.json)
- 旧目录中有 88 条机场—城市关联记录，去重后为 85 个城市/服务区域名称候选；它们只作为项目节点命名种子，不代表真实管制区边界、席位、频率或最终机场归属。


## Windows 全国机场设施扫描工具

仓库提供 Windows x64 批量设施扫描和账本导入工具，使用本机官方 MSFS 2024 SimConnect SDK：

~~~powershell
# 在 Visual Studio 2022 x64 Native Tools PowerShell 中编译
.\sdk\build.ps1 -SdkRoot 'C:\MSFS 2024 SDK'

# MSFS 2024 进入飞行会话后，从仓库根目录扫描并生成独立账本
.\sdk\scan-airports.ps1

# 恢复中断任务；重新采集全量清单则使用 -Reset
.\sdk\scan-airports.ps1 -Resume
~~~

扫描证据默认保存在 sdk/out/msfs-airport-scan.jsonl，生成账本为 sdk/out/msfs-airport-mapping.generated.json，不会覆盖仓库中的基线映射文件。此工具尚需在真实 Windows/MSFS 2024 环境完成 SDK 编译与实机验证；在此之前不能将 270 个机场标记为已核验。详细说明见 [SDK 扫描说明](sdk/README.md) 和 [机场设施发现记录](docs/MSFS_AIRPORT_FACILITY_DISCOVERY.md)。

## 全国原创模拟频率网络

本项目的全国机场席位、城市终端和城市区调频率全部由项目原创设计，不复制或导入真实民航频率。

- [频率网络规划](docs/FREQUENCY_PLAN.md)
- [频率数据架构与规则](docs/ARCHITECTURE.md#14-全国原创模拟频率网络正式产品要求)
- [频率数据 Schema](data/frequency-plan.schema.json)
- [原创频率样例](data/frequency-plan.sample.json)
- [正式频率主数据目录](data/frequency-plan.json)

机场身份目录已登记 270 条官方名录记录；正式频率计划 0.6.0 已为 270 个机场、1620 个逻辑席位（1350 个通信组，APRON 与 GND 合并）和 267 个城市/服务区的 548 个 ACC 区调扇区写入项目原创频率和 7418 条交接路线（原有 2964 条全部保留）。MSFS 设施/场景绑定仍在独立映射账本中核验，当前 0/270；频率计划完整不等于实机验收。

## 当前版本：v0.2 — Core Prototype

### 已实现的原型能力

- .NET 8 跨平台 ATC 核心库。
- 中文通话意图识别：首次联系、推出、滑行、准备起飞、起飞申请、报告高度/速度、着陆申请、复飞。
- 呼号、高度、速度和航向字段的基础提取。
- 地面、塔台、离场、进近和区域席位识别。
- 会话状态和通信历史。
- 保守型回复规则：没有跑道占用、气象和交通间隔数据时，不会自动发出起飞或着陆许可。
- 安卓浏览器可打开的离线演示界面。

### 尚未实现

- MSFS 2024 / SimConnect 实际连接尚未通过 Windows 实机验收（仓库已有 native bridge 源码和离线协议测试，见 `sdk/README.md`）。
- 在线 AI 模型与真正的自然语言对话。
- 实时语音识别和语音合成。
- 完整机场设施、跑道、滑行道、气象和交通数据库。
- 多飞机冲突检测、进近排序和真实运行验证。

## 仓库结构

```text
Chinese-AI-ATC-Pro/
├── PROJECT_MASTER.md
├── docs/
│   ├── ARCHITECTURE.md
│   ├── ROADMAP.md
│   ├── REQUIREMENTS.md
│   ├── DEVELOPMENT_STATUS.md
│   ├── DECISIONS.md
│   ├── API_REFERENCE.md
│   ├── TESTING.md
│   └── HANDOFF.md
├── data/
├── phone-demo/
├── tests/
├── tools/
├── sdk/
└── src/
    ├── ChineseAiAtc.Core/
    ├── ChineseAiAtc.Demo/
    └── ChineseAiAtc.Playground/
```

## 安卓手机体验

1. 在 GitHub 仓库页面打开 phone-demo/index.html。
2. 下载该文件到安卓手机。
3. 使用 Chrome 或 Edge 打开。
4. 使用快速测试通话，或输入中文呼叫。

手机演示页为离线规则演示，不需要安装开发工具。

## 在电脑上运行命令行 Demo

需要安装 .NET 8 SDK：

```bash
dotnet run --project src/ChineseAiAtc.Demo/ChineseAiAtc.Demo.csproj
```

## 无模拟器演练台（直接能玩）

不需要 MSFS、不需要登录、不需要麦克风，可直接跑开源移植进来的 ATC 能力：

```bash
dotnet run --project src/ChineseAiAtc.Playground
dotnet run --project src/ChineseAiAtc.Playground -- --selftest
```

包含：中文通话与转频移交、四档复诵训练、加权滑行路线与场面进展、米制 RVSM 高度层、区调移交时间线、
中英双语 ATIS、CPDLC 会话、特情导演。详见 [演练台说明](docs/PLAYGROUND.md)。

## 自动化测试

需要安装 .NET 8 SDK：

```bash
dotnet test tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj --configuration Release
```

原 GitHub 仓库的 `main` 保存代码和文档。构建与测试仅使用 [CircleCI](.circleci/config.yml)，旧 GitHub Actions 工作流已移除；验收时按[测试说明](docs/TESTING.md)核对同一代码提交的 Linux 和 Windows 结果。

测试策略与完成验收规则见 [docs/TESTING.md](docs/TESTING.md)。

## 开发原则与安全边界

1. ATC 规则核心与 MSFS 连接层分离。
2. AI 只能协助理解和表达，不能绕过规则引擎发出运行许可。
3. 起飞、着陆、滑行等许可必须依赖机场、跑道、气象和交通状态核验。
4. 当前原型仅用于软件开发和模拟器功能验证，不是现实航空运行系统。
5. MSFS 2024 的编译和实机联调需要 Windows 环境；安卓手机用于继续编写、审阅和体验跨平台部分。
6. 功能只有在实现、自动化测试、兼容性检查、文档更新和 main 分支提交全部通过后才能标记完成。

## 开发状态

项目当前处于分阶段开发。所有功能的真实完成状态以 [docs/DEVELOPMENT_STATUS.md](docs/DEVELOPMENT_STATUS.md) 和 [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) 为准。


## Windows MSFS 2024 Bridge 只读诊断包

Windows Acceptance 通过后，CI 会额外生成一个免安装运行包：ChineseAiAtcPro-BridgeMonitor-win-x64.zip，作为 CircleCI artifact bridge-monitor-win-x64 保存。包内包含官方 SDK 编译的 ChineseAiAtcBridge.exe、自包含 .NET 8 诊断程序、270 机场身份目录、机场映射账本和双击启动脚本。

1. 在 Windows 上解压 ZIP。
2. 启动并进入 Microsoft Flight Simulator 2024。
3. 双击 Start-Bridge-Monitor.cmd。
4. 如需限定观察时长，可从终端运行 Start-Bridge-Monitor.cmd --duration-seconds 120。

程序会在本机 %LOCALAPPDATA%\ChineseAiAtcPro\diagnostics 自动生成 JSONL 诊断报告。它只观察 SimConnect 连接和已收到的数据，不写 COM、不控制飞机、不关闭模拟器。包不包含 MSFS SDK 安装程序或微软 SDK 头文件/库；需要已安装 MSFS 2024 及其可用的 SimConnect 运行环境。CI 打包成功只证明文件组合、启动入口和哈希核验通过，不代表真实模拟器连接已经验收。

## R16.11 一键系统诊断

Host 的“一键诊断...”按钮与 Demo 的 `diagnostics` 命令可离线生成脱敏系统诊断报告（JSON/Markdown）：记录环境/版本、三份数据文件的版本/计数/SHA-256 与校验结果、音频设置可读性、Bridge 安装文件、本地存储、可用能力、失败原因、处置建议和限制。报告不包含用户名、机器名、绝对路径、Voice ID 或凭据，导出拒绝覆盖数据/设置/Bridge 输入文件。

该诊断不连接 MSFS 2024、不读取遥测、不启动 Bridge、不访问或调谐真实 COM、不播放音频、不调用 STT/TTS；连接、遥测、机模、COM、音频输出与语音服务均记为未测，不代表电脑验证通过。

```powershell
dotnet run --project src/ChineseAiAtc.Demo/ChineseAiAtc.Demo.csproj --configuration Release -- diagnostics --output system-diagnostics.json
```
