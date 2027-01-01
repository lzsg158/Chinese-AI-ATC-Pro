# 无模拟器演练台（Playground）

`src/ChineseAiAtc.Playground` 是一个不依赖 MSFS / X-Plane、不需要登录、不需要麦克风的控制台入口，
把已经移植进 `ChineseAiAtc.Core` 的开源 ATC 能力直接跑起来。用于离线自检、复诵训练和演示。

## 运行

正常 Windows 机器（已装 .NET 8 SDK）：

```powershell
dotnet run --project src/ChineseAiAtc.Playground
dotnet run --project src/ChineseAiAtc.Playground -- --selftest
```

受限环境（如本仓库的 Linux 构建机）需要显式指定 globalization 与 GC 堆上限：

```bash
export DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 DOTNET_GCHeapHardLimit=0x40000000
/root/.dotnet/dotnet run --project src/ChineseAiAtc.Playground -- --selftest
```

`--selftest` 会依次执行 8 项自检（复诵评估、滑行寻路、米制高度层、区调进入退出、区调移交计划、
ATIS 生成、CPDLC 会话、特情导演），全部通过返回 0，否则返回 1。

## 菜单

| 选项 | 内容 | 用到的移植模块 |
|---|---|---|
| 1 | 中文通话：`AtcSession` 会话，申请推出 / 滑行 / 起飞 / 报告高度 / 申请落地；`/handoff` 转频移交到预期下一席位；`/status` 查看阶段与席位 | `AtcSession`、`FrequencyAssignment`、`RadioState` |
| 2 | 复诵训练：起飞许可 / 滑行许可 / 进近指令三个样例；`/严格 /标准 /宽松 /确认` 切四档严格度；逐项显示呼号、跑道、高度、航向、速度对错与纠正句 | `ReadbackEvaluator`、`CallsignMatcher` |
| 3 | 滑行路线与场面进展：ZBAA 演示图 G1→N1→N2→N3→H1（N2 度 4 热点，另接 C、D 死胡同；H1–R1 为 36L/18R 跑道边）；输出路径、滑行道、距离、代价、跑道穿越数和沿途节点进展 | `TaxiGraphRouter`、`TaxiSurfaceAdvisor` |
| 4 | 米制 RVSM：东向/西向高度层表，输入 `8900米 / M8900 / FL291 / 29100ft` 解析，并给出航向 090 最近高度层 | `ChinaRvsmLevels`、`MetricAltitude` |
| 5 | 区调移交时间线：读取 `data/real-atc-airspace.json` 的两条样板航线（ZBAA→ZSSS 10 段、ZGGG→ZGHA 11 段），按单位真实名称生成联系 / 驻留 / 重呼 / 预置 / 守听 / 兜底事件 | `CenterHandoffPlanner` |
| 6 | ATIS：中英双语确定性播报（NATO 字母、风向风速、能见度、云况、温度露点、修正海压、跑道、等待点） | `AtisTextGenerator` |
| 7 | CPDLC：`/logon <设施>`、`/uplink <文本>`、`/respond <MRN> WILCO`、`/history`、`/prompt`，直接输入则发自由下行；MRN 1–63 循环 | `CpdlcSessionManager` |
| 8 | 特情导演：`/level none|low|medium|high`、`/air`、`/ground`、`/manual <类型>`（支持下划线写法如 `gear_stuck`）、`/clear` | `EmergencyDirector` |
| 9 | 自检（同上 `--selftest`） | 全部 |

## 数据与边界

- 区调航线数据来自仓库自带 `data/real-atc-airspace.json`，是**项目自有、非真实 AIP** 的样板数据：
  只覆盖两条航线、单位顺序参考公开资料，不对应官方区调扇区编号与边界，也不含真实 AIP 频率。
  其余航线、全国扇区几何与频率仍需按 `docs/ATC_CENTER_CN_DESIGN.md` 的 `cn-center-airspace.json` 方案补齐。
- 滑行图、高度层、ATIS 天气、特情都是演示数据，不是实机遥测。
- Playground 是离线演练台，不连接模拟器、不调用网络、不需要账号；插件（`ChineseAiAtc.Host`）的界面、
  模拟器、语音与模型对接仍在后续批次。

## 移植来源与许可

- StormATC（MIT）：`ReadbackEvaluator`、`TaxiSurfaceAdvisor`、`RadioEffectProcessor`、`TranscriptNormalizer`、
  `PhraseologyValidator`、`ProviderEndpointPolicy`、`SensitiveDataRedactor` 等。
- OpenFrequency（MIT）：`TaxiGraphRouter`、`ChinaRvsmLevels`、`AtisTextGenerator`、`AviationSttPostProcessor`、
  `CenterPhaseGate`、`CpdlcSessionManager`、`EmergencyDirector` 等。
- LocalTC / WilcoATC（AGPL-3.0）只借用行为思路（四档复诵、呼号近音、扇区移交规则），不复制代码。
- 完整清单与进度见 `docs/OPEN_SOURCE_PORTING_ANALYSIS.md`、根目录 `THIRD_PARTY_NOTICES.md`。
