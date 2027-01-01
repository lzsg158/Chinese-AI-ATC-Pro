# 开源许可与源码来源 / Open source notices

Chinese AI ATC Pro 的项目程序采用 **GNU Affero General Public License v3.0 or later (AGPL-3.0-or-later)**，详见 `LICENSE`。本项目为飞行模拟娱乐用途，按许可证提供，不作担保。适用范围是项目有权授权的程序及其派生作品；第三方商标、独立数据、SDK 与依赖仍由各自权利人及其许可证约束，不据此获得额外授权。

项目对应源码、修改及构建脚本：https://github.com/lzsg158/Chinese-AI-ATC-Pro 。发行包的 `SOURCE.txt` 标注其精确发布提交与对应源码地址。接收者享有 AGPL 所规定的使用、修改和再分发权利。云服务账号及收费本身不改变这些程序许可权利。

## LocalTC — imported and adapted portions

- Upstream: https://github.com/duckiest428/LocalTC
- Copyright: LocalTC authors and contributors (`duckiest428`).
- Upstream revision: `217479b62e18241f15a4b31107f39654c029a858`.
- Upstream license: AGPL-3.0-or-later, as declared in `pyproject.toml`; complete [license text](https://github.com/duckiest428/LocalTC/blob/217479b62e18241f15a4b31107f39654c029a858/LICENSE) included in `LICENSE`.
- 2026-12-31 modifications/port: `src/localtc/sim_bridge/facilities.py` (`plausible_ident`), `src/localtc/sim_bridge/simconnect_source.py` (nearby ranking and on-demand duplicate request handling), `src/localtc/airports/__init__.py` (`AirportCache`), `src/localtc/app.py` (cache publication). Adapted to `LocalTcAirportCandidates.cs` and `LocalTcAirportFacilityCache.cs`; the cache is bounded, session-only and validated against the existing C# native Bridge protocol, not a disk import or prebuilt airport list. The project retains original frequency plans and UI. No upstream map images, scenery, real frequency lists, audio assets, or model weights are incorporated.

Other investigated projects (StormATC, OpenFrequency, WilcoATC, BlueSky) are not incorporated in this batch.

### LocalTC terminal procedures (2026-12-31)
- Same pinned LocalTC revision as above, `src/localtc/atc_core/procedures.py`: adapted `_same_sid`, `_revision` and runway matching to C# in `LocalTcProcedureCompatibility.cs`.
- Candidate matching is intentionally stricter: no ambiguous automatic selection or silent substitution of the OFP; coordinate/order comparison and SDK tree validation are new project code. All data are queried from the installed simulator at runtime.

## WilcoATC — final approach geometry adaptation
- Upstream: https://github.com/GGTNT/WilcoATC (source reference: `wilcoatc/atc/final.py` at `b793f1359b7b87a244b876ecd538b1bb382b57e3`).
- Copyright: WilcoATC authors and contributors. AGPL-3.0, see LICENSE.
- Adapted in `WilcoFinalApproach.cs`: reciprocal-bearing approach cone, course alignment, distance; simulator runway start/center and fresh ownship heading are the inputs. The existing independent operational clearance gate, not upstream geometry, decides authorization.

### LocalTC taxi route search (2027-01-01)
- Upstream revision: `4524c4493dd02745eb5ec9721b21d8f532bb8af5`; `src/localtc/atc_core/airport/taxi_route.py` ([source](https://github.com/duckiest428/LocalTC/blob/4524c4493dd02745eb5ec9721b21d8f532bb8af5/src/localtc/atc_core/airport/taxi_route.py), AGPL-3.0-or-later per same revision `pyproject.toml`).
- Adapted `TaxiGraph.shortest_path`, `sayable`, `_root`, unnamed path cost and turn/name-change costs to `LocalTcTaxiPreviewGraph.cs`. Original topology only: no upstream scenery, airport fixtures, assets, phraseology, or generated links between disconnected taxi networks. Closed/unknown/non-aircraft and runway edges excluded; stop at selected real hold, no intermediate hold or stand; intersecting known runway footprint excluded. Both orientations are geometry proposals only, not directional permission. Actual route IDs/names remain unchanged; no automatic authority or aircraft control.

## StormATC — ground-surface and taxi-progress algorithms (2027-01-01)

- Upstream: https://github.com/stormairfly/StormATC
- Pinned revision: `659e5deb80ebe6c1b95234db6ea5c6e89f96b0ec`; file [TaxiSurfaceAdvisor.cs](https://github.com/stormairfly/StormATC/blob/659e5deb80ebe6c1b95234db6ea5c6e89f96b0ec/src/StormATC.Domain/Airports/TaxiSurfaceAdvisor.cs), blob `ca655a75fb98a3b785f02856e4b240e2f8253ddc`.
- Adapted `Locate`, `Analyze`, `ClassifyTurn`, and `ProjectToSegment` into `StormTaxiSurfaceAdvisor.cs`. Uses our local metre-plane geometry, same-flight correlation, ambiguity and bounded distance guards; no upstream aerodrome data, identifiers, scenery, interface or assets are copied.
- Full upstream LICENSE (MIT and additional notice):

```text
MIT License

Copyright (c) 2026 StormATC contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

---

ADDITIONAL NOTICE

StormATC is an entertainment product for flight simulation only. It must not be
used for real-world aviation, navigation, flight planning, or air traffic
control.

The sample aerodrome, airspace, and flight-plan data distributed with StormATC
is fictional and is not derived from any aeronautical source. StormATC bundles
no real navigation data.
```

### LocalTC automatic departure preview and map guide marks (2027-01-01)

- Same AGPL-3.0-or-later revision `4524c4493dd02745eb5ec9721b21d8f532bb8af5`: [runway_use.py](https://github.com/duckiest428/LocalTC/blob/4524c4493dd02745eb5ec9721b21d8f532bb8af5/src/localtc/atc_core/atis/runway_use.py) (blob `0b5ed8ba35b0f348001f0fb7cee40ca892486834`), `pick/cost`; [taxi_guide.py](https://github.com/duckiest428/LocalTC/blob/4524c4493dd02745eb5ec9721b21d8f532bb8af5/src/localtc/atc_core/airport/taxi_guide.py) (blob `4a4a9b2e16c1a89be0070b2fd920c120389ffbb6`), `point_at/marks`.
- Adapted into `LocalTcAutomaticTaxiAdvisor.cs`. Distance-first ranking uses the connected candidate route and actual runway start, not upstream's assumed wake-category minima, fallback, traffic balancing or ATIS rules. Fixed route marks use 12 m spacing, 25 m first arrow and 320 m look-ahead. Stop bar is the existing exact hold node; no generated hold line, rejoin path, upstream models or in-simulator object spawning. All graphics are project-owned Host preview, not operational guidance.

### WilcoATC arrival taxi candidate (2027-01-01)
- Pinned [wilcoatc/atc/taxi.py](https://github.com/GGTNT/WilcoATC/blob/b793f1359b7b87a244b876ecd538b1bb382b57e3/wilcoatc/atc/taxi.py), blob `3532e2fcf2ae70ce6e67f6913b6000c14f6d7020`; authors and contributors, AGPL-3.0.
- Adapted `plan_arrival`'s observed-layout/free-and-reachable-stand workflow into `LocalTcTaxiPreviewGraph.PlanArrival` and `WilcoArrivalStandAdvisor`. The existing graph is the sole search implementation; additionally restrict to actual open edges, reject ambiguous projections, exclude all runway crossings, and consume only complete correlated nearby simulator traffic. No upstream stand assignments, aircraft-category assumptions, real frequencies, or navigation data. Candidate only, not permission, aircraft fit, or proof of vacancy.

---

# 开源 ATC 模块移植批次（2027-01-01）

## StormATC（MIT）

来源：https://github.com/stormairfly/StormATC （本地镜像 /tmp/port-src/StormATC）
移植内容（改写为 C# 中文 ATC 核心）：
- `ReadbackEvaluator.cs` ← `DeterministicReadbackEvaluator.cs`
- `PhraseologyValidator.cs` ← `PhraseologyValidator.cs`
- `RadioEffectProcessor.cs` ← `RadioEffectProcessor.cs`
- `TranscriptNormalizer.cs` ← `TranscriptNormalizer.cs`
- `TaxiSurfaceAdvisor.cs` ← `TaxiSurfaceAdvisor.cs`（场面定位与滑行进展提示，MIT 改写）
- `AtisEditionService.cs` + `AtisEditionModels.cs` ← `Application/Atis/AtisBroadcast.cs` / `AtisBroadcastService.cs`（30 分钟版次、运行要素签名换码、A–Z 轮换；不含音频播放与宿主调度）
- `MockSimulatorFeed.cs` + `MockSimulatorModels.cs` ← `Infrastructure/Simulator/MockSimulatorConnector.cs`（脚本化飞机物理状态；去掉日志/计时器，改为调用方驱动 Step，不做 ATC 判定）
- `EnglishPilotIntentParser.cs` + `EnglishPilotIntentModels.cs` ← `DeterministicPilotIntentParser.cs`（意图规则、实体提取、待复诵上下文修正；呼号与语音值对象改用本项目模型）
- `Altitude.cs`、`Frequency.cs`、`Heading.cs`、`RunwayIdentifier.cs`、`SquawkCode.cs`、`Callsign.cs` ← `Domain/ValueObjects/`（高度/飞行高度层、频率、航向、跑道、应答机、呼号值对象）
- `SpokenNumbers.cs` ← `Domain/Phraseology/SpokenNumbers.cs`（英文数字读法/反解析；同音歧义词的上下文折叠规则保留）
- `PhoneticAlphabet.cs` ← `Domain/Phraseology/PhoneticAlphabet.cs`（音标字母表、拼读、滑行道标识提取）
- `ProviderEndpointPolicy.cs` ← `ProviderEndpointPolicy.cs`（官方端点白名单校验）
- `SensitiveDataRedactor.cs` ← `SensitiveDataRedactor.cs`（日志/导出脱敏）
- `SimBriefOfpXmlReader.cs` ← `SimBrief/SimBriefFlightPlanProvider.cs` 的 XML 解析段（输入映射到本仓库既有的 `SimBriefPlanParser`，不含网络读取）

```
MIT License

Copyright (c) 2026 StormATC contributors

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## OpenFrequency（MIT）

来源：https://github.com/XNGamingPanda/OpenFrequency （本地镜像 /tmp/port-src/OpenFrequency）
移植内容（翻译/改写为 C#）：
- `TaxiGraphRouter.cs` ← `core/taxi_router.py`
- `ChinaRvsmLevels.cs` ← `core/china_airspace.py`
- `AtisTextGenerator.cs` ← `core/atis_generator.py`
- `AviationSttPostProcessor.cs` ← `core/stt_post_processor.py`
- `CenterPhaseGate.cs` ← `core/atc_handoff.py`（区调进出高度/垂直速度条件）
- `CpdlcSessionManager.cs` + `CpdlcModels.cs` ← `core/cpdlc_manager.py`（简化 CPDLC 会话，MRN 1–63、上下行配对）
- `EmergencyDirector.cs` + `EmergencyModels.cs` ← `core/emergency_director.py`（特情概率与安全窗口，去线程/SocketIO）
- `QuickReplyEngine.cs` + `QuickReplyModels.cs` + `Data/quick-reply-templates.json` ← `core/quick_reply.py` 与 `data/quick_reply_templates.json`（模板化快速回复；自动匹配仅限 acknowledgement 类；数据文件原样内嵌）
- `AtcInstructionMonitor.cs` + `AtcMonitorModels.cs` ← `core/atc_monitor.py`（本地确定性指令偏差监视，去事件总线，调用方驱动 Evaluate）
- `BackgroundChatterService.cs` + `ChatterModels.cs` + `Data/chatter-templates.json` ← `core/chatter_generator.py` 与 `data/chatter_templates.json`（背景无线电通话模板；去事件总线与 TTS，调用方按需生成；数据文件原样内嵌）
- `AiTrafficStateTracker.cs` + `AiTrafficModels.cs` ← `core/traffic_manager.py`（AI 交通状态推断、二秒迟滞、瞬移重置、过期清理、频率上下文过滤、稳定语音与 ModeS 标识；去网络与事件总线）
- `AirportFrequencyDirectory.cs` + `AirportFrequencyDirectoryModels.cs` ← `core/airport_frequency_service.py`（离线 CSV 机场/频率/跑道目录、角色推断、合成区调、附近机场与首选跑道；去网络与 sqlite）
- `AtcTemplateResponder.cs` + `AtcTemplateResponderModels.cs` ← `core/atc_template_responder.py`（确定性英文模板应答；不含机场频率服务实现）
- `AtcSpeechRouter.cs` + `AtcSpeechRouterModels.cs` ← `core/atc_intent_router.py`（仅规则段，不含 LLM 语义解析）
- `AtcInstructionExtractor.cs` + `AtcInstructionCardModels.cs` ← `core/instruction_extractor.py`（指令卡提取，纯文本规则）
- `LandingReviewService.cs` + `LandingReviewModels.cs` ← `core/flight_analyzer.py` / `core/flight_report.py`（评分与离线点评，去 LLM/SocketIO）
- `FlightDataRecorder.cs` + `FlightRecorderModels.cs` ← `core/black_box.py`（2Hz 记录、落地检测与基础报告；去线程/绘图/截图与事件总线）

```
MIT License

Copyright (c) 2026 Xinning Gaming Panda

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## 仅借鉴思路（未复制代码）

- LocalTC（AGPL-3.0）：区调移交常量、复诵严格度分级（含近音确认）、呼号近音匹配、滑行定位等，按思路独立实现（`CenterSectorLocator.cs`、`CallsignMatcher.cs`、`ReadbackEvaluator.cs` Confirm 模式等）。
- WilcoATC（AGPL-3.0）：扇区优先级、多语言话术、音频链思路，按思路独立实现。

## 本地语音 sidecar（`tools/speech-sidecar/sidecar.py`）依赖说明
sidecar 只在运行者本机可选调用以下外部工具，不随本仓库分发其模型或代码：faster-whisper（MIT）、kokoro-onnx（Apache-2.0）、Piper（GPL-3.0，独立进程调用）。若未安装，对应端点返回 503。
