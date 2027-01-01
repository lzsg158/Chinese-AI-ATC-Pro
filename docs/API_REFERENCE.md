## 2027-01-01 · 自动滑行候选及标记

- HostAirportFacilityGeometryResult.RunwayHoldCandidates 为显式 START/跑道开放/连接索引验证的几何候选。HostAirportGroundMapWorkspace.PlanAutomaticTaxiPreview(stand,bridge,airport) 要求同航班实际机位。LocalTcAutomaticTaxiAdvisor.Pick 返回候选与现有路径；Marks(route,progress) 返回固定距离/方向地图标记，HostAirportGroundMapState.GuidanceMarks 只在新鲜同航班地面进度有效时发布。

## 2027-01-01 · 2D 地面位置/候选进度（仅地图显示）

- `StormTaxiSurfaceAdvisor.Locate(AirportGroundMap, AirportGroundPoint)` → `StormTaxiSurfacePosition`（Unknown/Ambiguous/Stand/Taxiway/ClosedTaxiway/Runway）；`Analyze(LocalTcTaxiRoutePreview, AirportGroundPoint)` → `StormTaxiRouteProgress`（Unknown/Ambiguous/OffRoute/OnRoute、剩余、下一转弯及等待点接近提示）。
- `GroundMapLiveKey.Read(BridgeDiagnosticSnapshot?, HostCurrentAirportObservation?)` 关联进程/代次/飞行/机场；`HostAirportGroundMapWorkspace.LoadLiveGeometry(result,key)`、`GetState(bridge,currentAirport)`、`PlanTaxiPreview` 和 `ClearTaxiPreview` 管理对应图和候选。旧入口仍兼容；离线导入和无绑定图仅保留原显示，不产生新实时识别/进度。

## 实时滑行几何候选（2027-01-01）

- `HostAirportFacilityGeometryResult.TaxiPreview`: 可选只读 LocalTC 路径图；仅在明确开放、完整的 native 机场几何且存在机位与等待点时生成。与现有 reviewed graph 分离。
- `HostAirportGroundMapWorkspace.PlanTaxiPreview(TaxiNodeId origin, TaxiNodeId destination)`: 按当前 live map 查询，返回实际 path ID、实际路径名、坐标和长度（无授权）；空值代表没有候选或来源已清空。


## 2026-12-28 · R01.04 会话身份变化清理

- `AtcSession.UpdateAircraft` 检测到规范化呼号发生变化时（大小写和首尾空白不算变化），立即清除旧飞行计划、待复诵指令、活动复诵播报、待交接目标和转频授权。
- 旧活动播报写入 `ReadbackPlaybackCancelled`，旧待复诵写入 `ReadbackInstructionCancelled`，旧交接写入 `ControllerHandoffCancelled`，状态为 `CancelledByIdentityChange`。旧 playbackId、handoffId 和 instructionId 在身份变化后均不能继续完成或确认。
- 相同呼号的遥测更新不清理现有状态。该清理只解决 Core 会话内的身份绑定，不代表 Bridge 自动发现或 MSFS 实机验收。
# API and Integration Reference

This file distinguishes implemented Core contracts from planned integration boundaries.

## 2026-12-30 · 飞行计划统一入口（SimBrief 读取 / 手动输入）

- 基线 `6efaecf`；功能提交 `e3e32eb`（`[windows-test] unify SimBrief fetch and manual flight plan entry`），自审补强提交 `d00a6e6`（细化网络/超时/XML/取消错误并拒绝歧义机型与导航日志标识），仅 main。
- `SimBriefLatestPlanProvider.FetchLatestAsync(username, userConsent, cancellationToken)`：不需要授权对象，只在单次确认与有效用户名通过时使用现有 HTTPS 传输；原 `FetchAsync(..., authorization, ...)` 按原授权规则保留。新路径复用 Core 字段验证且额外检查重复计划字段、冲突机型别名、航路完整性及导航日志标识/坐标，分类问题码 `SIMBRIEF_HTTP_ERROR/SIMBRIEF_NETWORK_FAILED/SIMBRIEF_TIMEOUT/SIMBRIEF_XML_INVALID/SIMBRIEF_CANCELLED/SIMBRIEF_OFP_DUPLICATE/UNIFIED_ROUTE_INCOMPLETE/UNIFIED_NAVLOG_INVALID` 等；不写账户或会话。
- SimBrief 用户名 1–128 个非控制字符，使用原公开 OFP endpoint（HTTPS、禁重定向、20 秒截止、8,000,000 XML 字符上限、禁止 DTD/外部实体）；每次读取必须勾选本人计划确认，读取后清除勾选。可选原 `HostSimBriefSettingsWorkspace` 本机仅保存用户名，不输入/保存密码、令牌或账号凭据，不依赖离线参考账号登录或 30 天本机授权。旧授权 overload 仍保留给既有调用者/回归测试，而新、旧可见窗口使用新单次确认 API。预览显示用户名、读取时间 UTC、来源、呼号、起降、航路、航点数量与解析问题，注入 HTTP 测试响应明确是合成样本，不声称真实读取。拒绝缺必需字段、歧义字段、非法航路/不完整航点、非法导航日志；缺可选备降/SID/STAR/AIRAC 等仍为标注缺失，缺导航日志仅在有连续有效的解析航段时可预览。网络/HTTP/超时/XML/取消失败明确提示，原活动计划不变。
- `UnifiedFlightPlanValidation.PreviewManual(ManualFlightPlanInput, AirportCatalog?)` 返回沿用 `SimBriefPlanResult` 的未激活计划容器，`Source=ManualInput`。手动输入呼号、270 机场目录中准确项目编号或唯一机场名称、航路、巡航高度（1000–60000 英尺整数）、可选备降机场。复用 `SimBriefRouteParser` 严格语法，空格分隔、至少两点、航路/直飞符在航点之间、邻点不得相同、不接受未展开程序；最多 512 token / 32768 字符。保存操作员选择的项目机场 ID（`OriginAirportRecordId/DestinationAirportRecordId/AlternateAirportRecordId`）；可额外保存明确提供的起降 ICAO 查询线索，不猜 ICAO 或填入机型、AIRAC、导航日志。来源 `ManualInput` / “手动输入”，不得作为 SimBrief 来源；未验证机场映射继续按既有安全规则降级。
- `HostUnifiedFlightPlanWorkspace`：`ReadSimBriefAsync`、`PreviewManual`、`Invalidate` 管理分源独立的计划修订号和内存草稿；`Confirm(kind, draftRevision, selectedSession, pilotConfirmed)` 返回 Rejected / SavedUnbound / Activated；会话 ID 及呼号都要匹配实际所选会话。失效修订、取消、未确认、缺会话不会激活，缺会话的明确确认只保存待用草稿。
- 两种预览仅能通过 `HostFlightPlanCoordinator.ReviewUnifiedPreview`（现有 ReviewPreview）→ `ActivatePreview` → `HostSessionWorkspace.ActivateFlightPlan` → `AtcSession.TryActivateFlightPlan`，原会话、呼号、预览版本、AIRAC/机模冲突等激活检查未放宽；跨窗口新预览版本严格大于当前活动版本。无会话确认仅保留草稿，编辑或失败读取使该页旧预览失效，过期读取/取消、错误目标/呼号或未明确确认均不激活；成功后消耗对应草稿，失败不覆盖原计划。活动计划只作上下文，导航身份未验证；无自动导航/转频，无真实许可/COM/位置数据。
- 手动计划的项目机场 ID 独立于 ICAO，AtcSessionSummary 仅显示标签回退至项目 ID；仍不把项目编号当作 ICAO 供运行数据消费者使用。`FlightPlanConfirmationService` 不将 ManualInput 当作 SimBrief 导航来源。
- 主窗口“飞行计划...”统一入口（`UnifiedFlightPlanWindow`）提供“SimBrief 读取”和“手动输入”。两页预览独立，不需先建立/选择会话；会话选择器可选择未绑定，保存为待用草稿。草稿只保存在主窗口运行期间内存中，可关闭/重开该窗口继续使用，退出 Host 丢失；不创建会话、不自动绑定、不自动激活。最终按钮及再次确认对话框明确显示目标会话，只有当前精确会话/呼号匹配时才调用原协调器的安全激活。原手动计划编辑、SimBrief 导入（本机 OFP/AIRAC 复核）、四源确认及 .pln 入口保留，SimBrief 旧入口无会话时打开统一窗口。
- 最终 GitHub Actions [Acceptance CI #114](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201)：[Linux acceptance / job 162631788231](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201/job/162631788231) 与 [Windows acceptance / job 162631787717](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52562118201/job/162631787717) 均 success。Linux 全量 Core **1861/1861**、Host.Core **496/496**（均 0 失败、0 跳过）、Python 11/11、C++ 推出协议通过；Windows Host.Core **496/496**，38 组 Core 定向筛选合计 1162 次通过、1 次跳过、0 失败（组间可能有重叠，不作为独立测试总数），WPF Host Release **0 警告 0 错误**，C++ 推出协议、官方 SDK Bridge 原生编译与打包成功。执行环境没有 .NET SDK，未运行本地 .NET/WPF 测试；XAML XML 解析和 Git 差异检查不是构建/测试通过证据。
- 真实 SimBrief 网络/账号所有权、实际 Windows UI 操作、真实音频、MSFS 2024 与 COM 未验证；`LIVE_MSFS_VALIDATION=NOT_RUN`。不改地图、广播、ATIS、管制区划、账户或数据、PC_VERIFICATION，不引入 X-Plane 或其他平台；2-16 .flt 格式研究阻塞状态不变，无 2-17。统计不变：44 模块 17/26/1/0，140 项 71/67/1/1，电脑验证 3/21，完整产品验收 0/44。等待主控验收。


## 2026-12-29 · 2-16 MSFS 2024 .flt 格式调研（功能阻塞）

- 无新增 FLT API：SDK 的 `[Departure]`、`[Arrival]`、`[ATC_ActiveFlightPlan.N]` 等仅为调研依据，不是本项目解析契约。两份 2024 保存样例无活动航路；不能确认正向航点、来源、创建时间等，故不新增解析器/问题码/导入入口。详见[完整调研与两份样例对照](MSFS_FLT_FORMAT_RESEARCH.md)。
- `MsfsPlnFlightPlanParser`、`FlightPlanConfirmationWindow` 现有 PLN 导入及 `MsfsWorldNavigation` 四源确认行为不变。不自动读取 FLT 引用或旁路 PLN，仍不接 SimConnect/COM 或验证导航身份。


## 2026-12-29 · 2-15 3D 机场地面图（离线，2D 备用）

- `AirportGround3DParameters(RunwayWidthMeters?, TaxiwayWidthMeters?, StandPointSideMeters?, VisualThicknessMeters?)`：四项均为当前导入对应的**操作员显示参数**，默认为 null 而非猜测值。非空宽/边长允许 0.05..500 m，厚度 0.05..50 m；每层采用统一宽度/点机位边长，不代表逐要素实测。非法或非有限值拒绝整个 3D 构建；缺厚度不生成任何网格，缺跑道/滑行道宽度或点机位边长仅跳过对应可靠要素并发出问题码；多边形沿导入边界，无宽度需求。所有网格上表面为局部 Up=0，底面 Up=-VisualThicknessMeters，不推断真实地形/机场高程。
- `AirportGround3DBuilder.Build(AirportGroundMap?, AirportGround3DParameters)`：输入为原 `AirportGroundMapJson.Parse` 严格校验的 2D 地图，保留 `FeatureId/Layer/Name/GeometrySource/ObservedAtUtc`；过滤不可靠、非法形状/坐标及无法安全构建的几何。中心线带按输入宽度沿各段垂直扩张，外转角加斜切三角连接；点机位以原点居中的正方形显示块（不代表实际边界/方向）；多边形支持凹形耳切三角剖分，闭合上下/侧面三角网格。`AirportGround3DMesh` 记录 `AppliedWidthMeters`（多边形为 null）、`VisualThicknessMeters`、`DimensionSource=操作员输入（仅显示尺寸，非设施实测）`、局部 `Vertices` (East,North,Up, m) 和 `TriangleIndices`。不填充缺失设施、不从路线猜位置；扩张后的顶点亦须在 20 km 局部范围。保留 2-14 原始要素/坐标限制，另外限制 250,000 顶点、400,000 三角形、10,000,000 几何检查次数；超限返回空场景 + MESH_LIMIT，不返回截断场景。
- `AirportGround3DCamera.Fit(scene, aspectRatio)` / `Top/Operational/Orbit/Zoom/Pan/Pose/Project`：纯正交相机数学，正北朝上俯视 90°、功能视角 45°、仰角限定 15..90°、方位角归一化、可视宽度 1..200,000 m、相机中心 ±40 km。Project 使用同一正交视角把合法 ENU 点映射到屏幕 DIP，用于固定大小本机符号，不产生飞机高度/姿态或导航数据。
- `HostAirportGround3DWorkspace.LoadFile/LoadJson/ClearDimensions/ApplyDimensions/SaveFile/RequestMode/GetState/Report3DRenderFailure`：原 `HostAirportGroundMapWorkspace` 继续唯一负责严格导入、读取、保存和 Bridge 校验；新工作区不修改 v1 文件结构或 2D API。ApplyDimensions 使用操作员字符串（InvariantCulture，点作小数符号，留空未知）；无模型、缺尺寸、非法尺寸或网格超限、同步 3D 渲染/初始化异常时 `EffectiveMode=TwoD` + `FallbackReason`，可手动 2D/3D/重试，保留原有效底图。换图和编辑尺寸必须清除之前尺寸和场景，无定时器自动恢复失败视图。
- `HostAirportGround3DState.OwnshipMarker`：仅当有效模式 ThreeD 且原 2D Bridge 状态为 Available 时返回同一 East/North、显示平面 Up=0；活动 UI 每 500 ms 刷新。没有遥测/过期/暂停/进程或信封不一致/超出投影范围不画本机，保留 2D 的原失效规则。保存只保存原已校验底图，不写入显示尺寸、相机或本机位置。
- WPF 主窗口“航线与计划 → 3D 机场地面图...” → 独立 `AirportGround3DWindow`。内部 `AirportGround3DSurface` 使用原生 Viewport3D/OrthographicCamera，由纯 Core 三角网格绘制；左键旋转、右键平移、滚轮缩放，也可关闭 3D 鼠标操作、用俯视/功能视角、转动/升降/方向/缩放/重置按钮操作。无可用 3D 时回退同一原 `AirportGroundMapSurface`，单独旧 2D 入口及 AirportMapWindow/AirportMapService 不变。真实设施/遥测/UI 渲染未实机验证。


## 2026-12-29 · 2-14 2D 机场地面图（离线）

### 地面图 v1 JSON（严格 UTF-8；camelCase，成员名称区分大小写）

| 位置 | 约束 |
|---|---|
| 根 | `version: 1`；`airportRecordId` 非空（文档声明的机场记录 ID，不是独立核验的身份）；`reference` 地理投影原点；`features` 要素数组。缺/空要素数组生成明确缺层状态，不表示设施不存在。 |
| `reference` 和各 `coordinates[]` | `latitudeDegrees`（-90..90）、`longitudeDegrees`（-180..180），均为有限 JSON 数字；WGS84，平面坐标由同一投影计算，原点弦长限 20 km。 |
| 每条要素 | `featureId`（唯一，忽略大小写）、`name`（跑道编号/滑行道名称等）、`layer`、`shape`、`source`（来源非空）、`observedAtUtc`（明确 Z 或 +00:00 的 ISO UTC 时间，不晚于评估时间）、`geometryReliable`（true / false / null 或缺失）、`coordinates`。ID/名称 ≤100 字符，来源 ≤300 字符且不含控制字符。 |
| `layer` / `shape` | `Runways` / `Taxiways` → `Polyline`（至少 2 点）；`Aprons` → `Polygon`（至少 3 点）；`Stands` → `Point`（恰 1 点）或 `Polygon`（各轴跨度 ≤500 m）。形状与图层名称为精确字符串。 |
| 多边形 | 不重复首点封闭，由渲染器隐式封闭；拒绝重复点、零面积、自交/非相邻边触碰、相邻边倒退重叠。线段拒绝相邻重合点。 |
| 限制 | 2 MiB UTF-8 文件/文本（可有 UTF-8 BOM），最大 JSON 深度 12、2,000 要素、每要素 256 顶点、总计 50,000 顶点；拒绝未知成员、重复属性（含嵌套、大小写及转义）、非法坐标及无效非空形状。 |
| 缺失与可靠性 | `geometryReliable` 只有明确 true 且几何有效才入 `Features`；缺/空坐标或 false/null/缺失标志降级未绘制。即使不可靠，也拒绝非法坐标或非空的非法形状。每层给出 ImportedCount/PlottableCount；Accepted 只表示已提供数据通过结构校验且四层有可绘制数据，不宣称集合完整或为当前地景。 |

- `AirportGroundMapJson.Parse(json, evaluationTimeUtc)` 返回 `AirportGroundMapImportResult`（拒绝时 Map=null，问题码可读；降级时仅可靠几何入图）。原点只是投影参考，不是机场坐标猜测。历史离线观测允许使用，保留 UTC 来源时间，不等同于实时证据；原有点地图 30 秒证据规则不变。
- `AirportGroundMapProjection.TryProject(reference, position, out point)`：WGS84 零椭球高 ECEF 到东/北米制切平面（经度跨界处理自然一致，完整空间弦长防止对跖点误投影）。`AirportGroundViewport.Fit/Pan/ZoomAt/ToScreen/ScaleBarMeters`：纯 2D 摄像机数学，北朝上，屏幕 DIP/米比例，缩放 0.001..20 DIP/米、中心平移限 ±40 km；不是航空导航/滑行许可。
- `HostAirportGroundMapWorkspace.LoadFile/LoadJson/SaveFile/GetState(BridgeDiagnosticSnapshot?)`：导入/另存原始经过校验的文档（UTF-8 无 BOM，不保存本机或相机状态），拒绝导入后不可保存旧图；`GroundMapOwnshipStatus` 区分 NoMap、NoGeometry、NoTelemetry、InvalidTelemetry、OutsideMap 与 Available。主窗口每 500 ms 只读当前 Bridge 诊断快照，不新建连接，不使用计划/文件/人工位置作本机输入；要求 MSFS2024_SIMCONNECT user telemetry 信封、进程一致、代次/序号一致、paused=false、合法经纬及年龄在 0..2 s。
- Windows 入口在主窗口的“航线与计划 → 2D 机场地面图...”。仅使用输入几何，无预置样例、外部瓦片或卫星图。该窗口不向许可/滑行控制/COM 写入任何内容。现有点地图窗口与 API 保持原样。


## 2026-12-29 · 2-13 广播角色校正（离线）

- `CaptainAnnouncementService.CreateRequest`：`CaptainAnnouncementKind.Boarding` 使用 `AudioRole.Purser`，其余 11 种使用 `AudioRole.Captain`；自动、手动和重播共享该路径。沿用 GlobalAudioManager 的角色语音/频道配置与显式输出频道覆盖行为，不改变优先级、过期、输入审核和队列控制。
- `CaptainAnnouncementWindow` 新增说明：“登机广播由乘务长频道播出，其余由机长频道播出”。
- 仅验证离线角色、配置选择和队列；真实 TTS/音色、声卡播放、Windows 人工 UI、COM、MSFS 未验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。未改其他广播文案、真实设备、账户、地图、频率或空域数据。

## 2026-12-28 · 2-2 安全接口（覆盖历史说明）

- `AtcPhraseologyTemplateService.Generate` / `AtcResponseEngine.GeneratePhraseology` 不信任调用方审核状态；许可、非终点移交默认降级。内部 `FormatPreview` 只验证格式，不返回授权状态/字段。
- `AtcSession.GenerateApprovedPhraseologyAsync(request, proposal, airportId, cancellationToken)`：仅受可信 Host 串行调用，先执行既有运行审核，后消费独立可信 `IAtcPhraseologyClearanceAuthority.ConsumeApproval` 返回的当前审批。精确绑定完整 `AtcPhraseologyApprovalRequest`、会话/机场/阶段/席位/提案、字段及证据；审批与提案 ID 单次消费，过期/撤销/无来源拒绝。仅推出/滑行/起飞/着陆，其他场景待相应运行授权来源。结果提供三项审批关联 ID；不直接播报或操作设备。
- `RadioHandoffSessionV2.GenerateHandoffPhraseology(context, request)`：原始 pending 上下文、已验证的精确 2-1 路线、控制 epoch、阶段、复诵/播报、授权与源/目标频率绑定；使用当前单位发话；当前授权通过后固定为即时联系（`Immediate`），不接受调用方或路线种类推断的时机覆盖。
- `RealAtcRouteResolver` 原始带有效项目频率计划的解析对象才可用于公开话术频率元数据；复制或反序列化需重新解析。生产审批源已提供但默认不安装（显式注入）；可信目录和真实 Host/COM/MSFS 接入尚待实现/验证。详见 [当前接口](ATC_PHRASEOLOGY.md) 与 [最新交接](HANDOFF.md#latest)。

> 2026-12-17 · [阶段二接口和数据](STAGE_2_REVIEW.md#contracts) · [官方资料与兼容性](STAGE_2_REVIEW.md#sources)。现有 Bridge 的 COM1/2 主备频率独立采样，设备读数须实测。SimBrief、豆包语音、云账号及其余规划接口仍待实际接入。

## Implemented Core types
- AircraftSnapshot: current simulator/demo aircraft state.
- AtcRequest: parsed pilot request, including callsign, recognized Chinese airline name, station, intent, altitude, speed, heading, runway, route and untrusted-field markers.
- AtcResponse: deterministic Core response, safety-validation metadata and selected phraseology language.
- AtcIntentParser: deterministic Chinese/English intent and field parser. Recognizes DEL/GND/APRON/TWR/DEP/APP/ACC station names/codes, ten Core intents, Chinese spoken numbers, grouped numeric values, metric altitude, flight levels, runways and route text. Conflicting/out-of-range fields are marked untrusted. Known three-letter ICAO airline designators and English radio-telephony callsign prefixes are resolved to a canonical Chinese airline name.
- AtcPhraseologyLanguage: deterministic output language selector (`Chinese` or `English`) for Core controller replies and readback/correction phraseology.
- AirlineCallsign / AirlineCallsignCatalog: seeded Chinese-carrier identity (Chinese/English name, common Chinese short alias, Chinese radio callsign, ICAO, IATA, English radio callsign); resolves and normalizes known callsign forms without treating IATA codes as voice callsigns.
- AirlineCallsignReadout: deterministic Chinese/English digit readout for recognized callsigns; text only, not TTS.
- AudioPriority / AudioInterruptionPolicy / AudioRole / AudioRequest: priority, interruption policy, voice owner, text, language, optional output channel and optional UTC expiry accepted by the shared Global Audio Manager queue.
- GlobalAudioQueue: one thread-safe priority queue for all voice roles; it does not synthesize or play audio yet and cannot interrupt an active playback.
- GlobalAudioManager: host-driven per-channel active playback manager over the shared queue; enforces one active playback per channel, requires the exact playback ID for completion/failure/cancellation, and supports same-channel higher-priority preemption only after explicit stop confirmation.
- AudioPlayback / AudioPlaybackResult / AudioPlaybackOperationStatus: active attempt identity and operation results exposed by GlobalAudioManager, including pause/resume and preemption states.
- AudioPlaybackHistoryEntry: in-memory terminal playback attempt with start/end timestamps, request, status and message.
- AudioRoleProfile / AudioSettingsUpdateResult: per-role default and Chinese/English voice IDs, local volume/speed bounds, optional style and optional logical output channel; provider authorization and availability are not represented as available.
- GlobalAudioSettings: thread-safe in-memory per-role settings with defaults, validation, snapshots and reset.
- AtcResponseEngine: conservative response generation; defaults to Chinese and can generate English replies for every Core intent. Chinese CheckIn replies append the matching seat guidance from `SeatPhraseologyLibrary`.
- SeatPhraseologyProfile / SeatPhraseologyExample / SeatPhraseologyLibrary: project-authored Chinese phraseology for DEL, APRON, GND, TWR, DEP, APP and ACC; each seat has initial-contact guidance and at least two pilot/controller examples with an explicit operational-validation flag. Examples are reference text, not a clearance or a live controller instruction.
- AtcSession: single-aircraft session, active controller, flight phase, expected/pending handoff, response history and pending readback state.
- AtcSessionManager: in-memory multi-aircraft session registry and radio message router. See [Multi-aircraft session management](#multi-aircraft-session-management-r0104).
- AtcSessionRegistrationResult / AtcSessionRegistrationStatus: registration outcome for the multi-aircraft registry.
- AtcPilotMessageRoutingResult / AtcPilotMessageRoutingStatus: routing outcome, clarification reason and optional ATC response.
- AtcSessionSummary: immutable, key-ordered session snapshot for host/UI display; copied values do not expose mutable session collections. It includes event count, event-journal persistence status and persistence error code.
- HostSessionWorkspace: UI-facing workspace over AtcSessionManager, with session summaries, offline preview registration, message routing and an optional event-journal sink for newly created sessions.
- HostHistoryWorkspace: host-facing access to one local ATC history directory for listing sessions, searching calls, reading readback events and exporting validated JSONL.
- HostAudioSettingsWorkspace: host-facing local persistence for GlobalAudioSettings, with schema versioning, atomic save and warning-based fallback for invalid/corrupt files.
- HostCoverageWorkspace: reads Host-local `frequency-plan.json`, `airport-catalog.json` and `msfs-airport-mapping.json`, builds the two independent coverage reports and reports source failures without hiding the other report. It does not connect to MSFS or verify computer tasks.
- BridgeTelemetryIdentity: bounded parser for the optional Bridge user callsign.
- BridgeUserAircraftSessionTracker: creates/replaces the reserved `sim:user` session from Bridge telemetry callsigns without taking over a foreign reserved session.
- BridgeTrafficSessionTracker: promotes targets from complete Bridge traffic snapshots into sessions and reconciles absent targets only from complete snapshots.
- ReadbackInstruction: structured pending controller instruction with callsign and optional protected runway, altitude, heading and speed.
- ReadbackVerifier: compares a pilot text readback against the protected fields of a pending instruction.
- ReadbackMismatch: identifies the protected field, expected value, actual value and whether the value was omitted.
- ReadbackVerificationResult: instruction ID, status and mismatch list.
- ReadbackPlaybackStatus / ReadbackPlaybackOperationStatus: distinct physical playback states and operation results for readback text.
- ReadbackPlaybackResult: playback ID, instruction ID, text, language, operation status and message for one playback attempt.
- FlightPhaseStateMachine: deterministic allowed-transition rules and phase-to-controller mapping.
- FlightPhaseTransitionResult: accepted/rejected transition result, including stale-state, invalid-transition, no-change and unknown-target statuses.
- FlightPhaseTransitionRecord: timestamped accepted phase transition.
- ControllerHandoffResult: logical handoff result and active/expected/pending station snapshot.
- ControllerHandoffRecord: timestamped pending, completed or phase-change-cancelled handoff event.

## Flight phase state machine
AtcSession exposes:
- CurrentFlightPhase: current Core phase, initially Unknown.
- TryTransitionFlightPhase(expectedCurrentPhase, nextPhase): applies a guarded transition only if the current phase still matches the caller's expected phase.
- FlightPhaseHistory: accepted phase transitions.
- ExpectedNextStation: controller position required by the current phase when it differs from the active controller.
- ActiveStation: currently active controller. SetActiveStation is for initial session setup only; after initialization, controller changes must use the handoff workflow.

Allowed transition graph:
- Unknown → Parked
- Parked → Pushback or Taxi
- Pushback → Taxi or Parked
- Taxi → Takeoff or Parked
- Takeoff → Climb
- Climb → Cruise or Descent
- Cruise → Descent
- Descent → Cruise or Approach
- Approach → Landing or GoAround
- Landing → Taxi
- GoAround → Climb

Phase-to-controller mapping:
- Parked / Pushback / Taxi → Ground
- Takeoff / Landing → Tower
- Climb → Departure
- Cruise / Descent → Center
- Approach / GoAround → Approach

## Logical controller handoff
AtcSession exposes:
- TryBeginControllerHandoff(targetStation, targetFrequency): starts a frequency-backed pending handoff only when the target matches ExpectedNextStation, no protected readback is pending and the catalogue frequency assignment is valid. It does not change ActiveStation.
- TryConfirmControllerHandoff(targetStation, radioState): changes ActiveStation only when the pending target still matches and a fresh RadioState reports the exact target active frequency on the configured COM unit.
- PendingHandoffStation: pending logical target.
- HandoffHistory: timestamped handoff events.

The previous caller-supplied boolean confirmation is no longer used. The current Core compares a timestamped radio observation against the pending catalogue frequency and COM unit. Core still does not read or tune COM radios; until a Windows/MSFS 2024 adapter is implemented and tested, no real radio handoff can be claimed.

## Multi-aircraft session management (R01.04)

`AtcSession` remains single-aircraft. `AtcSessionManager` owns multiple independent sessions and does not change their internal state machine or clearance rules.

- `RegisterSession(aircraftKey, session)` registers one session under a stable caller-supplied flight/aircraft key. A duplicate key or a session already registered under another key is rejected without replacing the existing entry.
- `TryUnregisterSession`, `TryGetSession`, `Count`, `AircraftKeys` and `Sessions` provide registry access. Keys are trimmed and matched case-sensitively; the session collection is returned in stable key order.
- `GetSessionSummaries()` returns immutable `AtcSessionSummary` values in stable key order while holding the manager lock. The summary copies callsign, station, phase, handoff/readback flags, history count, last controller response and event count for UI display.
- `ProcessPilotMessage(aircraftKey, message, eventId = null)` is the authoritative route because the host already knows the source aircraft. If the message states a callsign, it must match the target session after recognized Chinese/ICAO/English radio aliases are normalized to the same airline and flight number; a missing callsign may use the session's own callsign. A mismatched or conflicting callsign is rejected without modifying any session. Unknown forms fall back to whitespace/case normalization; IATA-only prefixes do not alias to ICAO.
- `ProcessPilotMessageByCallsign(message, eventId = null)` resolves a unique callsign using the same alias-aware canonical key. Zero matches return `AircraftNotFound`; an untrusted or absent callsign returns `CallsignNotUsable`; multiple sessions with the same key return `AmbiguousCallsign` with the matching keys and modify no session. Hosts must use the stable key to disambiguate same-callsign aircraft.
- `AtcSession.ProcessPilotMessage` rewrites a recognized alias to the session aircraft's callsign before generating replies, so responses, history, readback and clearance context use one session callsign. `ReadbackVerifier` accepts the same recognized aliases when comparing a pilot readback callsign. `OperationalClearanceGate` itself remains an exact-callsign safety check; callers should build proposals/evidence from the session callsign.
- An optional `eventId` provides bounded in-memory idempotency (the most recent 4096 IDs per manager instance). Replaying the same session and message returns `DuplicateEvent`; reusing the ID with another message or session returns `EventConflict`. Neither case processes or records a new ATC response. The cache is not durable across restarts.
- Manager operations are serialized internally. Callers must not mutate returned sessions concurrently outside the manager.
- This is the offline Core component only. Desktop Host/UI routing, session lifetime UI, durable event deduplication and real multi-aircraft simulator use remain unverified, so R01.04 is not checked off.

## Windows Host session workspace (R01.04 preview)

The new [Windows Host preview](../src/ChineseAiAtc.Host/README.md) consumes the Core session manager through `HostSessionWorkspace`:

- `AddAircraft(aircraftKey, callsign, initialStation)` creates and registers an offline/preview session with a stable key and initial controller station. Callsign and station are validated; duplicate keys keep the original session.
- `RemoveAircraft`, `SendPilotMessageByAircraftKey`, `SendPilotMessageByCallsign` and `Refresh` update an `ObservableCollection<AtcSessionSummary>` for UI binding.
- The WPF window displays keys, callsigns, stations, phases, history counts and last responses; it can send by stable key or by callsign and reports ambiguous callsigns with all matching keys.
- The current Host window is explicitly labelled as a development preview. It can optionally launch a locally built `ChineseAiAtcBridge.exe`, show Bridge/telemetry status and create a session for the simulator user callsign. It uses the Bridge process-local `flightSequence` to replace the user session on flight/model changes. An operator can promote a target from a complete traffic snapshot into a traffic session; there is no automatic traffic admission and no station inference. WPF runtime interaction and live MSFS 2024 behavior have not yet been manually verified.
- `BridgeUserAircraftSessionTracker` owns only the session it registered under `sim:user`. A foreign session using that reserved key is never replaced or removed. Within one `flightSequence`, a callsign change replaces its session while the same normalized callsign preserves history; a new `flightSequence` clears the session and requires a fresh callsign before recreating it. The connection panel manually supplies the initial controller station.
- This is not acceptance of R01.04 or MOD-41. The Bridge exposes a process-local stable traffic token with explicit retirement rules; the Host validates it and now supports operator-promoted traffic sessions. Automatic traffic admission, inferred station assignment, cross-process persistent identity, full session lifecycle UI, durable event deduplication and multi-aircraft simulator testing remain outstanding.

### Traffic session promotion (R01.04 preview)

`BridgeTrafficSessionTracker` maps Bridge traffic targets to ATC sessions only through an explicit operator action:

- `Promote(traffic, target, initialStation)` requires a complete traffic snapshot and a target belonging to that snapshot. It requires a valid 1–32 character printable-ASCII callsign and a valid operator-selected initial station.
- The session key is `sim:traffic:{processInstance:N}:{trafficToken}`. It never uses a callsign or an object ID alone. Two targets with the same callsign but different tokens therefore become separate sessions; callsign-only routing returns `AmbiguousCallsign`.
- `Reconcile(traffic)` removes only tracker-owned sessions whose target is absent from a complete snapshot or whose Bridge process instance no longer matches. Incomplete or null observations never assert absence, and reconciliation never recreates sessions the operator removed.
- `Clear()` removes tracker-owned sessions. It never removes a foreign session that happens to use the same key. The WPF Host calls this on process change, connection loss, flight change and window close.
- In the Host UI, the traffic panel shows only targets from the current complete traffic snapshot. A WPF window is not a production admission policy; automatic traffic admission and trusted initial-station sources remain future work.

### User callsign transport (R01.04 / Bridge preview)

The Bridge reads optional `ATC ID` STRING32 both as an optional field in the periodic user-telemetry definition (primary path, so a separate request failure cannot leave `callsign` empty) and as a separate optional request (supplement). Failure to add either definition emits `user_callsign_unavailable` and does not prevent the required telemetry registration. `callsign` is `null` until a value is available or after a flight/model reset. It is not used as clearance, traffic or weather evidence.

The Host bounded parser requires printable ASCII, 1–32 characters, rejects the placeholder `未知呼号`, and does not infer missing values. It never parses the whole telemetry object as a trusted clearance source.

Telemetry also carries `flightSequence`, a process-local sequence starting at 1 and advanced by `FlightLoaded` or an aircraft-title change. It is not a cross-process persistent flight ID. The Host requires a positive integer `flightSequence` for simulator-backed session tracking; a change clears and later recreates the user session even when the callsign is unchanged. Missing or malformed values are rejected rather than defaulted.

## Readback verification contract
AtcSession exposes:
- SetPendingReadbackInstruction(ReadbackInstruction): validates the callsign and requires at least one protected field.
- VerifyReadback(string): returns a ReadbackVerificationResult and records it in ReadbackHistory.

ReadbackStatus values:
- NoPendingInstruction: there is no instruction awaiting readback.
- Correct: every configured protected field was present and matched; the session clears the pending instruction.
- Incorrect: at least one reported protected value did not match; the instruction remains pending.
- Incomplete: one or more protected fields were omitted and none of the reported fields were wrong; the instruction remains pending.

Currently supported protected fields: callsign, runway, altitude in feet, heading in degrees and speed in knots. This is a text-level Core capability. The Core also provides automatic/manual-click/push-to-talk text dispatch and deterministic Chinese/English correction phrase generation. UI controls, STT/TTS audio playback, actual radio I/O and operational clearance issuance remain outside this Core implementation.

## Airline callsign catalog (R10.01/R10.03/R10.04/R10.05; R10.02 partial)

`AirlineCallsignCatalog` is a read-only catalog of 54 Chinese public-transport carriers (2026-10 public list scope: 42 passenger and 12 cargo carriers):

- Each `AirlineCallsign` stores Chinese and English names, a common Chinese short alias (empty when none is recorded), a Chinese radio callsign, three-letter ICAO code, two-letter IATA code, the English radio-telephony callsign, corroborated alternative English telephony designators (`RadioAliases`, for example `CHINA UNITED`, `BO HAI`, `CHONGQING`) and the cross-check source (`Source`). The 54 ICAO codes, Chinese names, Chinese radio callsigns and English radio callsigns are unique. Beijing Airlines (`BJN`/`CA`, 京华, `AIR JINGHUA`) and AVIC Cargo (`CCO`/`ZY`, 远望, `AVIC CARGO`) are included; 国航内蒙古 (`CNM`) is not. Sources are CAAC public notices, FAA JO 7340.2P and the Chinese-language list of mainland airlines, cross-checked on 2026-12-25; final authorized verification per carrier and pronunciation acceptance remain pending.
- `FindByIcaoCode`, `FindByIataCode`, `FindAllByIataCode`, `FindByChineseName`, `FindByChineseAlias`, `FindByEnglishName` and `FindByRadioCallsign` use ordinal case-insensitive lookup; blank input returns null. `FindAllByIataCode` returns every carrier sharing a two-letter code (for example `CA`: CCA/CCD/BJN/CAO; `CZ`: CSN/CSG); IATA codes are never used as voice callsigns. `FindByChineseAlias` matches the full Chinese name, common short alias or Chinese radio callsign.
- `TryResolveCallsign` splits a recognized ICAO, Chinese (full/short) or English-radio callsign into the airline and exact flight number (leading zeros and optional trailing letter preserved); IATA prefixes are rejected. `TryNormalizeCallsign` returns the canonical `ICAO + flight number` key, which `AtcSessionManager` and `ReadbackVerifier` use for callsign matching.
- `AirlineCallsignReadout.TryRead(callsign, language)` returns e.g. `国航幺两三四`, `东方两三四五`, `白鹭六七八九` and `吉航洞幺两三` for Chinese readout, and `AIR CHINA one two three four` / `XIAMEN AIR six seven eight nine` for English readout; it covers all 54 catalog entries. Trailing flight-number letters use the ICAO English spelling alphabet. Runtime TTS and final pronunciation acceptance remain pending.
- `AtcIntentParser` resolves known three-letter ICAO designators, English radio-telephony callsigns including `RadioAliases` (e.g. `Air China 1234`, `Xiamen Air 6789`, `China United 2345`, `Bo Hai 3456`) and Chinese callsigns built from catalog full names, common aliases and radio callsigns (e.g. `东方2345`, `南方3456`, `白鹭6789`, `吉航0123`, `京华1234`) to the canonical Chinese airline name. English-name matches take precedence over the shorter Latin-callsign match they contain (notably `AIR` inside `XIAMEN AIR`/`SHENZHEN AIR`).
- Two-letter IATA-prefixed callsigns are intentionally not treated as voice callsigns; unknown three-letter prefixes stay unresolved; ambiguous/colliding airline reports stay untrusted. The normalized `Callsign` remains the spoken alias form (for example `AIRCHINA1234`); the canonical key is used for session routing and readback verification.
- R10.02 remains in progress: public authoritative sources were cross-checked for all 54 entries, but final per-carrier official verification and real voice/pronunciation acceptance are pending; the catalog is an offline identity source, not an operational authorization.

## Readback playback lifecycle (V18 / offline Core)

`AtcSession` now distinguishes physical playback from dispatch and readback verification:

- `StartReadbackPlayback()` requires the current pending instruction and a `ReadyToSpeak` dispatch whose instruction ID still matches. It returns a unique playback ID and the exact dispatched readback text. Only one playback attempt can be active for a session.
- `CompleteReadbackPlayback`, `FailReadbackPlayback` and `CancelReadbackPlayback` require the exact active playback ID. A stale ID cannot complete, fail, cancel or affect a newer attempt.
- Failure and cancellation leave the pending readback instruction and its verification state unchanged, so a pending instruction still blocks controller handoff. Replacing the pending instruction automatically cancels the active playback.
- Physical playback completion never marks the readback as correct or clears the pending instruction. Synthesis, playback result and readback verification are separate observations.
- Result messages follow the session phraseology language. The Core does not synthesize or play audio; the future Host/TTS adapter must call these methods with actual playback results.
- Four new event types are persisted: `ReadbackPlaybackStarted`, `ReadbackPlaybackCompleted`, `ReadbackPlaybackFailed`, `ReadbackPlaybackCancelled`. Each carries a playback attempt correlation ID and instruction ID, and a `ReadbackPlaybackStatus` value. Event journal schema version is 3; readers accept versions 1, 2 and 3.
- The WPF Host history window labels these events in the readback tab when they were produced by a session. The Host does not yet drive a voice pipeline or provide playback controls, so R01.05–R01.08 and V18 remain in progress.

## Global Audio Manager shared queue (R13.01 / offline Core)

`GlobalAudioQueue` is the shared scheduling component for R13. It currently owns pending requests only:

- `AudioRole` covers ATC controller, copilot, captain, purser, cabin crew, system alerts, ATIS and preview.
- `AudioRequest` carries a caller-provided request ID, role, text, phraseology language, optional logical output channel (max 64 characters; blank means the default channel), priority, interruption policy (Cancel or Restart) and optional absolute UTC expiry. The queue does not synthesize or play text, set voice/volume or persist playback history.
- `Enqueue` validates role, language, priority, interruption policy, expiry, ID, text and output-channel bounds, rejects an ID already pending, and inserts by priority descending with FIFO order inside each priority. IDs are unique among pending entries; the manager additionally reserves active request IDs across channels.
- `TryDequeue(out request, nowUtc?)` discards all requests expired at or before the supplied time (default current UTC), then returns the highest-priority oldest request. `TryPeek(out request, nowUtc?)` prunes expiry and returns the next request without removing it. `TryDequeueForChannel(channel, out request, nowUtc?)` and `TryPeekForChannel(channel, out request, nowUtc?)` select the highest-priority oldest request for one logical channel; null/blank selects the default channel. Channel names are trimmed and ordinal. `PruneExpired(nowUtc)` discards expired requests without dequeueing. Expiry applies regardless of priority so stale safety or routine audio is never selected after its validity window.
- `Snapshot` returns a copy of current pending order; expired entries remain visible there until `TryDequeue` or `PruneExpired` removes them. `Count` has the same visibility boundary. `Clear` removes all pending requests.
- Request IDs are at most 128 characters, text at most 4096 characters and output channels at most 64 characters. Non-UTC/default expiry values, invalid priorities, duplicate pending IDs, overlong channels and invalid requests do not mutate the queue.
- `GlobalAudioManager` adds active playback, preemption, pause/resume, history and logical-channel scheduling over this queue (see below). Role settings are separate in `GlobalAudioSettings`. No Host or speech/TTS adapter consumes the manager yet; physical-channel mapping, segment-level resume and actual audio remain unimplemented. R13.01–R13.08 remain in progress and must not be treated as a complete audio manager.

## Global Audio Manager active playback and preemption (R13.02 / R13.03 / R13.04 / R13.08 partial)

`GlobalAudioManager` wraps the shared queue with one active playback per logical channel and a stop-confirmation preemption flow:

- `Enqueue(request)` delegates to the shared queue, rejects an ID equal to any active request ID across channels, and preserves priority/expiry behavior.
- `TryStartNext(nowUtc?)` operates on the default channel; `TryStartNextForChannel(channel, nowUtc?)` selects that logical channel. If the channel is idle it starts its highest-priority oldest unexpired request and returns a generated `playbackId`, request and start time. Requests for other channels stay pending and may start concurrently when their channel is distinct.
- While that channel has an active playback, its start method returns `PlaybackAlreadyActive` unless a strictly higher-priority pending request exists for the same channel. It then returns `InterruptionRequired` with the active playback ID and marks the audio for a host stop. Repeated calls return `WaitingForStopConfirmation`. A request on another channel does not preempt this channel; channels must map to distinct physical outputs to play concurrently.
- The host must physically stop the active audio and call `ConfirmStopped(playbackId)`. Only that exact active ID is accepted. The interrupted request is either discarded (`AudioInterruptionPolicy.Cancel`, default) or re-queued for a full restart later (`AudioInterruptionPolicy.Restart`). `Stopped` releases that channel slot; the host must call the channel start method explicitly to start the next item.
- `PausePlayback(playbackId)` and `ResumePlayback(playbackId)` require the exact active ID and affect that playback's channel. A paused attempt retains its channel slot; that channel's start method returns `PlaybackPaused` until it is resumed or released. Pause/resume are rejected while a stop confirmation is pending. Completion, failure or cancellation clears the paused state.
- `CompletePlayback`, `FailPlayback` and `CancelPlayback` also require the exact active ID; a stale/mismatched ID cannot affect an active attempt. All terminal paths clear the matching channel slot, its pending stop request and its paused state.
- `PlaybackHistory` returns a copy of terminal attempts in completion order (Completed, Failed, Cancelled or Stopped) with request, start/end timestamps, playback ID, status and message. It retains at most 1024 entries in memory; `ClearPlaybackHistory()` returns and removes them. Pause/resume transitions alter the active attempt and are not separate history entries; history is not persisted and does not prove physical audio happened.
- `ActivePlayback` and the unpinned start/pause/stop properties refer to the default channel for compatibility; `ActivePlaybackForChannel`, `ActivePlaybacks`, `IsStopConfirmationPendingForChannel` and `IsActivePlaybackPausedForChannel` expose channel state. Distinct channel IDs are logical identifiers: the caller must ensure they correspond to distinct physical outputs; role-to-channel settings and actual output devices remain unimplemented. Requiring the host to call a start method to discover a pending preemption is the current pump contract; there is no background signal or automatic audio interruption.
- `AudioPlaybackResult` includes operation status, playback ID, request and message. Failure/cancel messages use caller reasons (bounded to 256 characters) or default text.
- No physical audio is synthesized or played; the Host and TTS adapter do not consume this manager yet. Segment-level resume, PTT-driven interruption, physical-channel mapping/device verification, device failure detection and actual stop verification remain unimplemented. R13.03 / R13.04 remain in progress.

## Global Audio Manager role settings (R13.06 / offline Core)

`GlobalAudioSettings` stores one in-memory profile for every defined `AudioRole` (ATC controller, copilot, captain, purser, cabin crew, system alerts, ATIS and preview):

- Defaults: `VoiceId = null`, `ChineseVoiceId = null`, `EnglishVoiceId = null`, `Style = null`, `OutputChannel = null` (manager default channel), `Volume = 80`, `Speed = 1.0`.
- `AudioRoleProfile` accepts a default provider voice ID, optional Chinese and English override voice IDs, volume 0–100, local speed range 0.5–2.0, an optional opaque style string and an optional logical output channel (trimmed, max 64; blank means the default channel). Voice IDs are caller-supplied: the Core does not list voices, prove authorization, prove model/parameter support or claim quota.
- `GetEffectiveVoiceId(role, language)` uses the Chinese/English override when set, otherwise the default `VoiceId`, and returns null when neither exists or the role/language is invalid.
- `UpdateProfile(profile)` validates a defined role, finite speed, volume, text lengths (voice ID 128, style 64) and output-channel length (64), trims optional text, normalizes empty values to null, and replaces only that role. Invalid input returns `InvalidRole`/`InvalidVolume`/`InvalidSpeed`/`InvalidVoiceId`/`InvalidStyle`/`InvalidOutputChannel` and does not mutate the stored profile.
- `GetProfile(role)` returns the stored immutable profile or null for an undefined role. `Snapshot()` returns all roles ordered by enum value. `Reset()` restores all defaults.
- Settings are thread-safe; Host provides local persistence through `HostAudioSettingsWorkspace`. They are not yet consumed by `GlobalAudioManager` or any TTS adapter. The role stores a logical output channel, but the future Host/TTS adapter must copy it to `AudioRequest.OutputChannel`; physical-device mapping, authorized voice listing, provider availability/quota, actual synthesis and preview remain unimplemented. R13.06 is in progress and does not establish any usable voice ID.
- Role profiles now store an optional output channel, but `GlobalAudioManager` still receives channels on each `AudioRequest`; it does not read these settings. Host/TTS do not yet map roles to physical outputs.
- Host exposure (2026-12-22): `HostAudioSettingsWorkspace` stores versioned JSON at `%LOCALAPPDATA%\ChineseAiAtcPro\audio-settings.json`, validates through `GlobalAudioSettings`, applies valid entries and reports invalid/corrupt/oversized files without throwing into the UI. `AudioSettingsWindow` exposes role selection, default/Chinese/English VoiceId, volume, speed, style and output channel with save/reset. Voice availability, provider support, physical output binding and actual TTS remain unverified/not implemented; the window is configuration-only.

## Planned internal boundaries
These are design targets, not implemented public APIs yet.

| Contract | Responsibility | Status |
|---|---|---|
| ISimulatorConnection | Connect/disconnect and health state | Planned |
| IAircraftDataSource | Own-aircraft telemetry snapshots | Planned |
| ITrafficDataSource | AI/SimObject/multiplayer traffic snapshots | Planned |
| IAirportDataSource | Airport, runway, taxiway and parking data | Planned |
| IFrequencyCatalog | Project-authored fictional frequency lookup | Planned |
| IRadioController | Read/tune active and standby COM frequencies where supported | Implemented contract only; adapter planned |
| IAtcSpeechRecognizer | STT adapter | Planned |
| IAtcSpeechSynthesizer | TTS adapter | Planned |
| IAudioScheduler | Shared voice queue, priority and interruption | Planned |
| IFlightPlanProvider | SimBrief and manual flight plan adapters | Planned |
| IFlightRecorder | Timestamped telemetry and event recording | Implemented (R15.01 offline Core + Host capture) |
| IFlightReplay | Timeline and synchronized replay | Planned |
| ILandingAnalyzer | Aircraft-aware landing metrics and report | Planned |
| IDiagnosticsService | System checks and diagnostic report | Implemented (R16.11 offline scope) |
| IAccountService | Phone/email account integration | Planned |
| ISettingsStore | Local settings and optional cloud sync | Planned |

## MSFS 2024 integration boundary
The architecture draft specifies an out-of-process SimConnect Bridge and IPC to the .NET 8 ATC Host/Core. SimConnect calls must be serialized on the bridge's owning thread. Validate every variable's documented unit and runtime availability.

## External providers
- Doubao STT/TTS: exact endpoint, model, voice inventory and account entitlements must be verified against the user's authorized service documentation before implementation.
- SimBrief: use its supported public/user-authorized flight-plan interface; never request or store account passwords.
- Cloud backend: provider not finalized. Confirm mainland reachability, free quotas, SMS charges, data location and export/migration path before selecting.
- External live-flight data: optional future adapter; provider, licensing, latency and geographic coverage are not selected.

## Secrets
Never commit API keys, phone verification secrets, passwords, access tokens or private user data. Use local secure storage and server-side secret management appropriate to the selected platform.


## M1-03 frequency catalogue and radio contracts

### Frequency-plan model
- FrequencyPlan: schema version, plan ID/version, origin marker, update time, regions, cities, airports, routes and optional coverage scope. Schema v2 adds `FrequencyAirport.AirportRecordId` as the stable project key and makes `SimAirportIdent` optional; schema v1 remains readable.
- FrequencyAirport: plan airport ID, project `airportRecordId`, name, city ID, optional `simAirportIdent` and required DEL/GND/TWR/DEP/APP positions. Frequency design does not depend on MSFS facility evidence.
- FrequencyAssignment: frequency in MHz, channel spacing, enabled flag and COM unit.
- FrequencyPosition: airport DEL/GND/TWR/DEP/APP/APRON station record.
- FrequencyAccSector: city ACC sector with adjacency and handoff-target references.
- FrequencyPositionInfo: flattened read-only catalogue lookup including the mapped AtcStation.
- FrequencyPlanJson: JSON serialization/deserialization for the project-owned catalogue.
- FrequencyPlanCatalog: resolves a position ID, controller station, frequency assignment and configured handoff route.
- FrequencyPlanValidator: validates IDs and relationships, channel bounds/raster, COM-unit assignment, regional duplicate use and merged-seat groups (same airport, enabled, mutual, same frequency/spacing/COM).
- Production plan 0.6.0: 7 simulation regions, 267 city/service-area nodes, 548 ACC sectors (7 hub cities × 4 + 260 cities × 2) with project-authored frequencies (130.000–136.975 MHz), 270 airports with 1620 logical positions and 1350 communication groups (APRON merged with GND), 1350 standard positions, 1898 enabled communication frequencies (1350 airport groups + 548 ACC; 2168 enabled logical rows including 270 APRON shared rows) and 7418 handoff routes (original 2964 routes preserved). Each city keeps primary sector `ACC-{cityId}` with its 2A-1 frequency; additional sectors `-S2`/`-S3`/`-S4` reuse only non-adjacent frequencies. Frequencies are role-banded (TWR/GND-APRON/DEL/DEP/APP/ACC), assigned with a fixed seed and explicit reserved-channel exclusions; airport communication groups remain unique within a simulation region, while ACC requires globally unique primary frequencies and distinct frequencies within the same city and across adjacent sectors (273 distinct ACC values; 668 distinct channel values nationally). Airports use `airportRecordId`; `simAirportIdent` may be empty. `FrequencyPlanValidator` reports 0 errors/0 warnings. See [FREQUENCY_NETWORK_DESIGN.md](FREQUENCY_NETWORK_DESIGN.md).
- FrequencyPlanCoverageReport / FrequencyPlanCoverageReportBuilder: produces JSON/Markdown coverage with target/registered airports, standard-position counts, logical-position count (`ConfiguredAirportLogicalPositionCount`), airport communication-group count (`AirportCommunicationGroupCount`), city/service-area and ACC counts, total assigned-frequency count (`AssignedFrequencyCount`), ACC valid-frequency count, missing-frequency counts, handoff count, validator issues and `AccBackboneOnly`/`Partial`/`Complete` stage. The production plan now reports Complete for its own frequency-plan scope; it explicitly does not claim MSFS facility binding, Windows Host or real COM acceptance.
- CoverageWindow / FrequencyPlanCoverageReport coverage panel: the Windows Host exposes a read-only “全国覆盖面板” with two pages: frequency-plan coverage (270/270 airports, 1350/1350 standard positions, 1620 logical positions, 1350 airport communication groups, 1898 assigned communication frequencies, 548 ACC, 7418 routes, issue list) and airport-facility mapping coverage (0/270 verified, 270 pending, geometry counts and unresolved-airport list). It does not connect to MSFS; PC-19 records visual verification.
- Demo command: `frequency-coverage [--markdown]` prints the report for `data/frequency-plan.json` from the app output directory.

### Frequency validation policy
- Supported COM assignment envelope: 118.000–136.990 MHz.
- Frequency precision is limited to 0.001 MHz.
- 25 kHz assignments must lie on the 25 kHz grid anchored at 118.000 MHz.
- 8.33 kHz channel labels are checked against the supported nominal channel-label pattern; this is not implemented as a naive decimal 8.33 kHz modulo operation.
- Every frequency assignment specifies COM1, COM2 or COM3.
- Enabled duplicate airport communication-group frequencies are rejected within the same simulated region unless the airport positions explicitly declare a combined-seat relationship in combinedWithPositionIds. Schema v2 ACC sectors instead require globally unique primary-sector frequencies and non-duplicate frequencies within the same city and across adjacent sectors; non-adjacent ACC sectors may reuse frequencies. Reuse in distinct regions and non-adjacent ACC reuse remain allowed by the data model; overlapping coverage still requires data-owner review.
- These are technical radio compatibility constraints. All actual catalogue frequency values remain project-authored fictional simulation values.

### Radio adapter contract
- IRadioController.ReadStateAsync(radioUnit): reads active and standby frequency plus an observation timestamp.
- IRadioController.TuneStandbyAsync(radioUnit, frequencyMHz): writes standby only and must not silently change active frequency.
- IRadioController.ActivateStandbyAsync(radioUnit): swaps standby to active; caller must re-read and verify afterward.
- RadioState carries COM unit, availability, active/standby values and observation time.
- RadioOperationResult reports success/failure; success alone is not proof that a frequency was actually set.

### RadioHandoffCoordinator
- PrepareHandoffAsync(session, fromPositionId, targetPositionId, automaticallyActivateStandby): requires a configured route, the source position to match the current active controller, source and target to use the same COM unit, the active radio frequency to match the source catalogue assignment, a valid enabled target frequency and no pending protected readback.
- Manual mode prepares the target in standby and leaves the handoff pending until the user tunes/switches active and verification succeeds.
- Automatic mode tunes standby, reads it back, activates it, reads the radio again and only then asks AtcSession to confirm.
- VerifyPendingHandoffAsync reads the current COM state and confirms only if the active frequency and COM unit match the pending catalogue assignment.
- Failed/unavailable radio operations leave the active controller unchanged. The pending handoff can be retried or cancelled.

### AtcSession M1-03 handoff API
- TryBeginControllerHandoff(targetStation, targetFrequency): begins a frequency-backed pending handoff after readback and phase/controller checks.
- TryConfirmControllerHandoff(targetStation, radioState): requires a fresh observation, matching COM unit and exact active frequency.
- CancelControllerHandoff(reason): cancels a pending handoff without changing the active controller.
- PendingHandoffFrequency and PendingHandoffStartedAt expose the pending target assignment and request time.

### Integration boundary
The Core contains only interfaces and orchestration. No concrete SimConnect COM adapter is implemented. A Windows/MSFS 2024 bridge must implement IRadioController, validate aircraft capability, and prove active/standby readback behavior in simulator tests before automatic or manual radio I/O can be marked complete.


## M1-04A airport identity catalogue

- AirportCatalog: versioned identity catalogue with the 2025-12-31 CAAC baseline and source metadata.
- AirportCatalogRecord: internal airport ID, official name, province/municipality, CAAC region, licence status, per-airport schedule verification status, optional city and simulator identifier, and source-page provenance.
- AirportCatalogJson.Deserialize/Serialize: JSON reader/writer.
- AirportCatalogValidator.Validate: checks the 270-record baseline, sequential IDs, duplicate names, province/region values, source-page provenance, status fields and the prohibition on importing real frequency data.
- AirportCatalogValidationResult: errors and warnings. Pending city, schedule and simulator mappings are warnings until independently verified.
- Airport catalogue data is an identity reference only. It contains no frequency assignment and does not imply that MSFS airport-scene matching is complete.


### AirportCatalogRecord city-mapping evidence
- CityName: project city/terminal grouping name; null until verified.
- CityMappingStatus: not-verified or verified.
- CityMappingSourceUrl: independent evidence URL required when CityMappingStatus is verified.
- AirportCatalogValidator rejects a verified city mapping without a non-empty city name and HTTP(S) evidence URL. Unverified records must keep both city name and city source URL null.


## M1-08 deterministic parser contract
- Controller position recognition: Chinese labels and English labels/codes for Clearance Delivery (DEL), Ground (GND), Apron (APRON), Tower (TWR), Departure (DEP), Approach (APP) and Center (ACC).
- Core intents: CheckIn, RequestPushback, RequestTaxi, ReadyForDeparture, RequestTakeoff, ReportAltitude, ReportSpeed, RequestLanding, GoAround and ReportHeading (appended last in the enum so existing numeric values do not shift).
- ReportHeading: `报告航向`/`报告磁航向`/`航向` and `report heading`/`reporting heading`/`magnetic heading`/`heading` set the ReportHeading intent and fill ReportedHeadingDegrees (0-359; Chinese digit-by-digit readouts including 洞/幺 are accepted). Composite altitude/speed/heading reports retain every field; the single intent slot keeps the existing altitude-then-speed-then-heading precedence, and conflicting or out-of-range headings enter UntrustedFields instead of being silently selected or normalized.
- Numeric normalization: Chinese spoken numbers (including digit-by-digit runway/heading readouts), full-width digits, grouped thousands, metres to feet and FL/flight-level conversion.
- Airline recognition: ReportedAirline exposes a canonical Chinese airline name when the callsign contains one of the recognized Chinese airline aliases. The Latin designator path deliberately remains unresolved until the airline callsign library (R10) is implemented; no airline is guessed from an unknown prefix, an aircraft fallback or conflicting callsigns.
- Route extraction: ReportedRoute captures the route text and stops before subsequent altitude, heading, speed, runway or request fields, including English field/request boundaries such as maintain, runway, heading, speed, ready for departure and request taxi/takeoff/landing.
- Callsign precedence: an explicit callsign in the current message wins; AircraftSnapshot.Callsign is a fallback only when the message has no callsign. A carrier name is never derived from that fallback or from a conflicting-callsign message.
- UntrustedFields: conflicting duplicate values, multiple distinct callsigns/routes, and out-of-range runway/heading/speed/altitude values are not silently selected. The response engine requests clarification rather than using an aircraft snapshot to overwrite an untrusted pilot report.
- Readback verification treats an ambiguous/untrusted protected field as missing, so it cannot be accepted as correct.


## R01.01 · Configurable deterministic phraseology language

`AtcPhraseologyLanguage` selects `Chinese` (default) or `English` for deterministic controller replies and readback/correction text. It is a presentation setting; it never changes clearance validation, flight phase, radio state or simulator data.

- `AtcResponseEngine.Generate(request, aircraft, language)` generates conservative Chinese or English replies for all ten Core intents, including untrusted-field clarification and safety disclaimers. Missing or untrusted reports never become operational clearance. Existing callers that omit `language` keep the Chinese behavior.
- `AtcSession` accepts an optional `phraseologyLanguage` constructor argument and exposes `SetPhraseologyLanguage`. Switching updates future replies and readback/correction text without rewriting existing history, event journal text or stored events.
- `AtcSessionManager.SetPhraseologyLanguage` updates every registered session under the manager lock. `AtcSessionSummary` exposes the session language. The WPF Host exposes a global "通话语言" selector that updates existing sessions and is used for new sessions created by the Host workspace and Bridge trackers.
- `ReadbackDispatchCoordinator` and `ReadbackCorrectionBuilder` produce English readback/correction text and include the selected language in their result models. English mode covers direct controller replies, readback text and correction text.
- `AtcIntentParser` now also recognizes English readback fields: `runway 36 left` (L/R/C and LEFT/RIGHT/CENTER suffixes) and `maintain 3,000 feet` / `report altitude 3000 feet`, in addition to the previously supported English `heading` and `speed` forms.
- Still pending: English for Core status/error messages, radio handoff diagnostics, final UI localization, AI candidate dialogue, STT/TTS playback and real MSFS validation. R01.01 and R01.03 remain in progress and no product checkbox is marked complete.

## M1-09 end-to-end workflow and final safety contract
- `AtcSession`: integrates pilot-message parsing/response, pending readback instruction lifecycle, dispatch mode/trigger, verification/correction, flight-phase state and logical handoff history.
- `ReadbackCorrectionBuilder`: validates the instruction ID, protected field, expected value, mismatch status and actual value before formatting Chinese or English correction text; malformed or inconsistent results are rejected.
- `RadioHandoffCoordinator`: catches non-cancellation adapter exceptions during COM state read, standby tuning, activation and verification. Failed operations return a failure status and do not falsely update the logical active controller.
- `AtcSession.TryBeginControllerHandoff`: requires an already assigned active controller and blocks handoff while a protected readback is pending.
- `AtcSession.SetPendingReadbackInstruction`: requires a stable instruction ID and valid callsign/protected-field values.
- Adapter-based workflow tests use deterministic fake radios. They validate Core state transitions and contracts, not real MSFS 2024 COM I/O or SimConnect runtime behavior.
- Phase 1 acceptance: commit `dc2d62f34500bb74f6c67ddf6ff883f1f462330d`; CI run `49559389225`; 220 tests passed, 0 failed, 0 skipped; Release build 0 warnings/0 errors.


## AIRMAP-003-O1 · 离线扫描兼容性（2026-12-16）

机场根 JSONL 中可选 `aprons`。缺省或 null 为未知，0 表示来源明确返回零条，1 至 2147483647 表示有记录。负数、非整数、字符串和越界值令该根记录无效。此字段是导入协议的扩展，不断言原生 SDK 可读取机坪。旧 Bridge 未发送时不作推断。

账本 v2 的设施引用和审核快照保留可选计数。每项 `geometry.aprons` 取 `unknown`、`no-records`、`records-present`。旧账本省略该字段时读取为 `unknown`。覆盖报告的同名属性是按状态汇总的计数对象，只统计已核验身份。账本结构约束同步兼容现有自动核验审计字段及人工候选来源。


### AIRMAP-004-O1 · 核查待办

现有 `report` 命令的 Markdown 增加“核查待办”，JSON 新增 `followUp`。每项含 airportRecordId、airportName、matchStatus、sceneStatus、actionCode、action、missingGeometry。原 unresolvedAirports 保留。

- 未核验身份时每个机场一个动作。scan 统一采集，rescan 补扫，repair-names 检查编码，review 复核唯一候选，resolve 排查冲突，search 从完整扫描查其他名称，reconsider 核查拒绝原因，check-unavailable 复核不可用证据。
- 已核验身份后，scene 表示待查地景，geometry 逐项列出未知或部分几何。明确计数为零时记为无记录。待办数可能超过机场数，不能作为覆盖率或阶段完成依据。仅生成报告，不修改审核决定。

## ARCH-203 · 待评审的交接接口变更

现有签名与实现保持不变。[交接设计](ARCH_203_HANDOFF.md) 建议为新版会话补充 activePositionId、expectedPositionId。协调器读取前固定会话与连接代次、计划版本、交接编号、阶段版本、起终点和设备。每次读写返回、取消和最终确认都要核对同一请求。回调不得用当前 PendingHandoffId 替换发起时的编号。适配器另需报告能力、观测顺序和在途命令状态。未知能力不授予自动写入。

## ROUTE-COV-01 离线航线检查

先运行 `dotnet run --project src/ChineseAiAtc.Demo -- route-key route.json`，使用输出的 routeKey 组装审查请求，再运行 `dotnet run --project src/ChineseAiAtc.Demo -- route-check coverage-request.json`。两条命令只读输入；不写模拟器、不读取 COM、不自动新建区调或频率。

- 航线 JSON：originAirportId、destinationAirportId、navigationVersion、按顺序排列的 legs（fromFixId、toFixId，必要时有 altitudeBandId）。如检查终端交接，departurePositionId 与 approachPositionId 必须同时给出。
- 检查请求 JSON：route、coverageVersion、frequencyVersion、definitions（routeKey、coverageVersion、frequencyVersion、assignments）、frequencies（frequencyId、positionId、origin）、edges（fromPositionId、toPositionId）。assignments 的 legIndex 从 0 开始；每项另含 positionId、frequencyId。调用方必须从同一批审核过的目录提供交接边和频率引用。工具只能核对条目标称来源 `project-authored-fictional` 与引用关系，不能证明其来源真实性或授权状态。
- 输出：isReady、routeKey、有序 assignments、diagnostics。退出码 0 为就绪，2 为阻止（无可发布分配）、64 为命令用法错误、65 为无效输入。覆盖为逐个已解析区间的检查，不解析 SimBrief、AIRAC、空间边界或运行中航迹。航线键固定到规范化字段；后续格式改变须显式迁移。

## R17.04 · 正式频率计划逐段路线解析（离线 Core）

`FormalFrequencyRouteResolver.Resolve(plan, route, claims)` 把正式频率计划（schema v2 / planVersion 0.6.0）的机场/终端/ACC 席位与 APRON/GND 并席数据接入逐段路线解析。调用方按航段顺序声明每段的 ACC 责任席（`FormalRouteSegmentClaim`：legIndex、positionId）；解析器不猜测路线、最近城市或第一条命中，频率只从正式计划读取。

- 机场链由正式计划生成：起飞 DEL→APRON→GND→TWR→DEP，降落 APP→TWR→GND→APRON；APRON/GND 须双向互认且同频/同间隔/同电台，逻辑交接保留但不要求调谐。起降机场按 `airportRecordId` 精确匹配，路线自带的 departure/approach 席位如与正式计划冲突即报错。
- 每段责任席必须是正式计划中启用且频率有效的 ACC 席；全链相邻交接必须在正式计划 `handoffRoutes` 中有且仅有一条有向边。相邻同席航段不产生交接、不调谐，航段仍分别保留。
- 输出 `FormalRouteResolution`：isReady、planId/planVersion、routeKey、segments（席位、站别、频率、并席标记、是否需调谐）、handoffs（交接边编号、是否需调谐、是否 APRON/GND 并席交接）、issues。缺段（MISSING_SEGMENT）、未知责任席（UNKNOWN_POSITION）、重复/冲突声明、缺交接边、停用席、并席冲突、计划版本或结构问题均以稳定代码加中文原因逐项报告；未就绪时不返回部分 segments/handoffs。
- 纯离线解析：不接真实 COM、不读 MSFS、不签发许可。真实电台调谐与实机交接仍属电脑验证范围。
- 多扇区规则：`FlightPlanAccRouteResolver.Resolve(plan, route, waypoints, anchors, sectorClaims)` 支持可选 `IReadOnlyList<string?>? sectorClaims` 逐航段声明；声明必须存在、启用、频率有效且属于该航段城市（错误码 `ACC_SECTOR_CLAIM_COUNT_MISMATCH`、`ACC_SECTOR_UNKNOWN`、`ACC_SECTOR_NOT_IN_CITY`、`ACC_SECTOR_DISABLED`、`ACC_SECTOR_UNAVAILABLE`）。未声明时，多扇区城市确定性采用主扇区 `ACC-{cityId}`，在 `ResolvedAccSectorLeg` 标注 `UsedDefaultPrimarySector=true` 与“默认主扇区，未确定具体扇区”说明；主扇区缺失/禁用/无效分别报 `ACC_PRIMARY_SECTOR_MISSING`/`ACC_PRIMARY_SECTOR_DISABLED`/`ACC_PRIMARY_SECTOR_UNAVAILABLE`，不自动换其他扇区。`InitialStationAssignmentService` 的 Center 角色与 `BasicFrequencyFallbackService` 同样只以主扇区作城市级默认并明确标记；主扇区不可用时保留不阻断兜底。

<a id="atc-airspace"></a>
## 阶段二2-1 · 真实管制区划与航线链数据层（离线 Core）

- `data/real-atc-airspace.json`（schemaVersion 1、planId `real-atc-airspace`、planVersion `0.1.0`、origin `project-authored-fictional`）只覆盖两条样板航线：`CN-APT-0017`（北京首都）→`CN-APT-0074`（上海虹桥）与 `CN-APT-0033`（广州白云）→`CN-APT-0035`（长沙黄花）；含 22 个管理/管制单位、21 个内部移交段、21 个项目自有频点和 2 条有序路线。广州区调/长沙区调各用两个内部段 ID 与不同频点表示多段移交，对外显示名仍为真实单位名；内部段 ID 不表示官方扇区编号/边界。其余航线保持未知，不编造。
- `src/ChineseAiAtc.Core/Models/AtcAirspaceModels.cs`：`AtcAirspacePlan`、`AtcAirspaceUnit`/`AtcAirspaceUnitKind`、`AtcAirspaceFrequency`、`AtcAirspaceSegment`、`AtcAirspaceRoute`、`AtcAirspaceUnverifiedItem`、`AtcAirspaceIssue`、`AtcAirspaceValidationResult`、`RealAtcRouteStatus`、`RealAtcResolvedSegment`、`RealAtcRouteResolution`。
- `src/ChineseAiAtc.Core/Services/RealAtcAirspaceJson.cs`：`Deserialize(string)` / `Serialize(AtcAirspacePlan, bool indented = true)`，JSON 使用 camelCase、大小写不敏感和字符串枚举。
- `src/ChineseAiAtc.Core/Services/RealAtcAirspaceValidator.cs`：`Validate(AtcAirspacePlan? plan, FrequencyPlan? existingFrequencyPlan = null)` 返回 `AtcAirspaceValidationResult`；校验单位/ID 重复、真实名称与公开来源链接、父级行政单位、禁止城市级 ACC 冒充（`CITY_ACC_IMPERSONATION`）、频率范围/25 kHz/唯一/保留频点/项目来源及与 2A-2 全部机场与 ACC 频点的冲突（`FREQUENCY_CONFLICTS_WITH_2A2_PLAN`）、段与频点复用、路线非空/段引用/重复/自环、项目机场 ID（`ROUTE_AIRPORT_ID_NOT_PROJECT`）等。
- `src/ChineseAiAtc.Core/Services/RealAtcRouteResolver.cs`：`Resolve(AtcAirspacePlan? plan, string? originAirportId, string? destinationAirportId, FrequencyPlan? existingFrequencyPlan = null)`。缺失/非项目机场 ID、空计划、校验失败或未覆盖航线分别返回稳定问题码 `AIRPORT_PROJECT_ID_REQUIRED`、`AIRPORT_ID_NOT_PROJECT`、`AIRSPACE_PLAN_MISSING`、`AIRSPACE_PLAN_INVALID`（附校验问题）、`ROUTE_NOT_VERIFIED`（状态 `Unavailable`，消息“不可用/待核实”），不编造链；成功返回按 `segmentIds` 顺序的段、真实单位名、频率与下一段交接链接，相同输入结果确定，无网络/文件/时间依赖。
- 数据与上述来源链接、未核实项（官方区调扇区编号/边界、真实 AIP 频率、席位合并细则、进离场程序/高度/雷达引导、其余机场航线）详见 [ATC_AIRSPACE.md](ATC_AIRSPACE.md)。
- 与 2A-2 关系：2A-2 `data/frequency-plan.json` 的城市级 ACC 是项目服务区网络，不是现实区调，不得作为本层现实管制链来源；本层不修改 2A-2 数据/模型/生成器，频率只使用未占用信道并避开保留频点；校验器在提供现有频率计划时报告冲突。本层为离线数据与解析，未接 ATC 话术、Host 会话/UI、COM/MSFS/网络。

<a id="atc-phraseology"></a>
## 阶段二2-2 · 现实 ATC 话术模板层（离线 Core）

- 新增 `src/ChineseAiAtc.Core/Models/AtcPhraseologyModels.cs`：`AtcPhraseologyStatus`（`Ready`/`Degraded`/`Unavailable`）、`AtcPhraseologyScenario`（覆盖放行申请/许可、推出/滑行申请与指令、进跑道等待、起飞、离场、区调、进近、着陆、穿越跑道、复飞、取消许可、显式 `Handoff` 移交、复诵纠错、信息报告等 22 个场景）、`AtcPhraseologyAltitudeInstruction`、`AtcPhraseologyHandoffCondition`（`Immediate`/`AfterTakeoff`/`AfterLanding`/`AfterEstablished`/`AfterGoAround`）、`AtcPhraseologyLineKind`、`AtcPhraseologyClearanceContext`、`AtcPhraseologyTemplateRequest`、`AtcPhraseologyReadbackCase`、`AtcPhraseologyReadbackItem`、`AtcPhraseologyIssue`、`AtcPhraseologyLine`、`AtcPhraseologySafetyNote`、`AtcPhraseologyReportedValues`、`AtcPhraseologyAuthorizedValues`、`AtcPhraseologyResult` 及 `AtcPhraseologyIssueCodes`。
- 新增 `src/ChineseAiAtc.Core/Services/AtcPhraseologyTemplateService.cs`：`Generate(AtcPhraseologyTemplateRequest?)` 纯离线确定性格式化，不自行判定许可。输入为现有 `AtcRequest`、可选 `ClearanceContext`（只有 `ClearanceValidationStatus.ValidatedForControllerReview` 才可作为授权）、可选 `RealAtcRouteResolution` 与 `CurrentSegmentIndex`、可选 `ReadbackCase`、可选显式 `Scenario` 与 `HandoffCondition`；输出有序 `Lines`、`Text`、`ExpectedReadbacks`、`Issues`、当前/下一管制单位与频率、`IsNaturalRouteEndpoint`、`HandoffCondition`、`RequiresOperationalValidation`、`SafetyNote`，并分开保存 `ReportedValues`（飞行员报告，仅复述/提示、永不作为许可依据）与 `AuthorizedValues`（仅来自已校验上下文）。
- `AtcResponseEngine.GeneratePhraseology(AtcPhraseologyTemplateRequest?)` 委托调用上述服务；旧 `AtcResponseEngine.Generate` 公开字段与行为保持不变，旧意图测试继续通过。
- 数据联动：不硬编码任何单位名或频率；调用方用从 `data/frequency-plan.json` 加载的 `FrequencyPlan` 调用 `RealAtcRouteResolver.Resolve`，再把结果传入本层。当前段/下一段名称与频率来自 `RealAtcRouteResolution.Segments`。指令与移交解耦：所有指令场景不自动追加“联系下一单位”；需要移交时单独调用 `Scenario = Handoff`，按 `HandoffCondition`（显式或根据起飞/落地/进近/复飞上下文及单位类型推断为起飞后/落地后/建立后/复飞后/立即）生成 `Handoff` 行和 `NextController`/`NextFrequency` 复诵项。最后一段未声明后续移交是自然终点，输出最后管制段提示，不报 `NEXT_SEGMENT_UNAVAILABLE`、不要求人工接管；只有声明移交但缺下一段、交接链不一致、解析不可用/`Issues` 非空、索引无效时才降级为待人工接管。
- 缺数据安全边界：空上下文、未验证/拒绝上下文、缺跑道/风/高度/航路/滑行路线/等待点/进近引导/呼号、未知航线、非法复诵输入、空请求均返回结构化问题码（如 `CLEARANCE_CONTEXT_MISSING`、`CLEARANCE_NOT_VALIDATED`、`RUNWAY_MISSING`、`WIND_MISSING`、`APPROACH_GUIDANCE_MISSING`、`HANDOFF_CHAIN_MISMATCH`、`NEXT_SEGMENT_UNAVAILABLE`、`FORBIDDEN_BROADCAST_TEXT`）和保守保持/等待/待核实话术，不猜测数值、不编造下一单位、不抛异常；对外播报文本不得包含“城市级 ACC”“项目模拟”“模拟频率”“这不是许可”等内部字样，安全说明仅在 `SafetyNote`/结构化字段中。
- 模板覆盖放行、推出/滑行、进跑道等待/起飞、离场爬升/航向/移交、区调上升/下降/直飞/移交、进近引导/着陆、复飞/取消许可、复诵错误纠正等类别；复诵纠错复用现有 `ReadbackCorrectionBuilder`。完整模板、降级规则、2-1 联动和限制见 [ATC_PHRASEOLOGY.md](ATC_PHRASEOLOGY.md)。

## 阶段一A · 基础频率兜底（离线 Core，关联 MOD-04/R17.04、MOD-03/R02.05、MOD-19/R03.07 子范围）

- `src/ChineseAiAtc.Core/Models/BasicFrequencyFallbackModels.cs`：
  - `BasicFallbackResolutionStatus`：`FormalPlan` / `BasicFallback` / `Degraded`。
  - `BasicFallbackPoolRole(Station, RoleKey, PositionId, DisplayName, FrequencyMHz, SpacingKHz, RadioUnit, Origin)`。
  - `BasicFallbackPositionResult(Status, Source, Station, RequestedPositionId, PositionId, DisplayName, Frequency, UsedFallback, IssueCode, Reason)`。
  - `BasicFallbackHandoffResult(FromPositionId, ToPositionId, UsedFallback, Source, IssueCode, Reason)`。
  - `BasicFallbackChainResult(Status, Source, RequestedAirportId, Positions, Handoffs, Issues)`，计算属性 `UsedFallback` 与 `IsCompleteFormalChain`。
- `src/ChineseAiAtc.Core/Services/BasicFrequencyFallbackService.cs`：
  - 常量：`FormalPlanSource = "正式计划"`、`BasicFallbackSource = "基础兜底"`、`DegradedSource = "降级"`、`FallbackOrigin = "project-authored-fictional"`、`FallbackFrequencyNote`。
  - `Pool`（只读 7 项，确定性顺序）：DEL 126.500、APRON 126.600、GND 126.700、TWR 126.800、DEP 126.900、APP 127.000、CTR 127.100 MHz；25 kHz、COM1、来源 `project-authored-fictional`，为模拟用非真实频率，与正式计划 1898 个通信频率（2168 个启用逻辑频率行）无交集。
  - `ResolvePosition(FrequencyPlan? plan, string? airportRecordId, AtcStation station)`：正式计划存在启用席位且频率可用时，返回 `FormalPlan` 与原值克隆；缺计划、机场、席位、频率或区调时只在该缺失处返回项目原创通用角色。`plan == null`、未知机场/停用席位/缺区调属于结构化缺失，返回 `Degraded`（来源仍标 `基础兜底` 并带稳定 `IssueCode`）；不支持的 `AtcStation` 返回 `Degraded`、来源 `降级`、`UsedFallback=false` 且频率禁用。
  - `ResolveOrderedChain(FrequencyPlan? plan, string? airportRecordId, bool arrival = false)`：优先原样输出正式有序链；起飞链为 DEL→APRON→GND→TWR→DEP→CTR，降落链为 CTR→APP→TWR→GND→APRON，交接边对应相邻席位。缺席位/频率/区调/交接边时，只填充缺失处并输出 `BasicFallback` 或 `Degraded` 有序链，来源标注 `基础兜底`，不冒充完整正式计划；完整正式链才返回 `FormalPlan`、`正式计划` 与 `IsCompleteFormalChain=true`。
  - 稳定问题代码包括：`UNSUPPORTED_STATION`、`PLAN_MISSING`、`AIRPORT_NOT_FOUND`、`AIRPORT_POSITION_MISSING`、`AIRPORT_POSITION_DISABLED`、`AIRPORT_FREQUENCY_UNAVAILABLE`、`AIRPORT_CITY_MISSING`、`AIRPORT_CENTER_MISSING`、`AIRPORT_CENTER_UNAVAILABLE`、`AIRPORT_CENTER_AMBIGUOUS`、`HANDOFF_ROUTE_MISSING`、`HANDOFF_ENDPOINT_FALLBACK`。全部输入路径不抛异常、不阻断调用方。
  - 只读、纯离线：不依赖 PC-01 扫描、MSFS 映射、网络、Bridge/COM 或第三方机模；当前未接入 Host UI/会话状态机，仅提供 Core API。不得将兜底结果当作完整正式计划或真实频率。

<a id="r1b-plan-confirmation"></a>
## 阶段一1B · 四源飞行计划确认与降级（离线 Core）

- `src/ChineseAiAtc.Core/Models/FlightPlanConfirmationModels.cs`：
  - `FlightPlanNavigationSourceKind`：`SimBrief` / `AircraftFms` / `MsfsWorldNavigation`。
  - `FlightPlanConfirmationStatus`：`Degraded` / `NeedsConfirmation` / `Consistent` / `Confirmed`；`FlightPlanIssueSeverity`：`Info` / `Warning` / `Error`；`FlightPlanAtcSource`：`NotRequested` / `FormalPlan` / `BasicFallback` / `Degraded`。
  - `FlightPlanWaypoint(Identifier, LatitudeDegrees?, LongitudeDegrees?)`；`FlightPlanNavigationSnapshot`（OriginIcao、DestinationIcao、OrderedWaypoints、CruiseAltitudeFeet、DepartureRunway、ArrivalRunway、AiracCycle）；`FlightPlanConfirmationRequest`（SimBrief、AircraftFms、MsfsWorldNavigation、OriginAirportRecordId、DestinationAirportRecordId、FrequencyPlan、NavigationVersion、AtcRouteClaims、SelectedSource、OperatorConfirmed）。
  - 结果模型：`FlightPlanSourceSnapshot`（IsProvided/IsUsable/IsPartial、字段、MissingFields、Issues、来源说明）、`FlightPlanDifference`（Field、SourceA/B、ValueA/B、IsSubstantive、Message）、`FlightPlanConfirmedSnapshot`（所选来源快照、NavigationIdentityValidated）、`FlightPlanAtcPosition`/`FlightPlanAtcHandoff`/`FlightPlanAtcBinding`、`FlightPlanConfirmationResult`（Status、IsConfirmed、IsDegraded、RequiresExplicitConfirmation、RequiresSourceSelection、RequiresManualEditing、Sources、NotProvidedSources、PartialSources、Differences、HasSubstantiveDifferences、Issues、AtcBinding、SelectedSource、ConfirmedPlan、DegradationReason、ManualRadarGuidance、Summary）。
- `src/ChineseAiAtc.Core/Services/FlightPlanConfirmationService.cs`：
  - 公开常量：`NavigationVerificationNote`、`DegradedGuidance`、`PendingGuidance`、`UnknownNavigationVersion = "UNVERIFIED"`；入口 `FlightPlanConfirmationResult Confirm(FlightPlanConfirmationRequest? request)`，null 按空请求处理，纯函数、确定性、无文件/网络/时间/Bridge/COM/MSFS 依赖。
  - 源解析：SimBrief 复用 `SimBriefRoutePlanBuilder.Build`（项目机场编号齐全时，不重写 OFP 解析）或 `SimBriefRoutePlanBuilder.BuildNavigation(plan, navigationVersion)`（缺项目机场编号时仅提取航点，不构造 `RoutePlan`，不把 ICAO 当机场项目编号），机模 FMS 与 MSFS 世界导航只接受调用方标准化快照；每源提供 `SourceDisclosure`，缺 origin/destination/有序航路点或字段非法时该源 `IsUsable=false` 并在 `MissingFields`/`Issues` 中列出，不猜字段；无坐标航点保持坐标 null。
  - 状态：无可用源（null、空输入、缺起降机场/航路点、全部部分源）返回 `Degraded`，附可读原因与 `ManualRadarGuidance`；单可用源或多源有实质差异且未显式确认返回 `NeedsConfirmation`；多可用源且无实质差异返回 `Consistent`；显式 `SelectedSource`（必须为可用源）或仅在 `SelectedSource == null` 且唯一可用源经 `OperatorConfirmed=true` 确认时才返回 `Confirmed` 并带 `ConfirmedPlan`；显式选择了不可用来源时保持未确认并保留 `SELECTED_SOURCE_UNAVAILABLE`，不切换到其他来源；多源未选来源时即使 `OperatorConfirmed=true` 也不擅自挑选来源。
  - 差异与警告：对可用源两两比较 origin、destination、有序航路点序列、巡航高度以及双方均有值时的起飞/落地跑道，输出字段、双方值、是否实质与中文说明；AIRAC 周期不一致/非法/未知仅记录 `AIRAC_CYCLE_MISMATCH`、`AIRAC_CYCLE_INVALID`、`AIRAC_CYCLE_UNKNOWN` 等 `Warning`，不阻断；结果始终 `NavigationIdentityValidated=false` 并携带“尚未经过导航数据库身份验证”的说明。
  - ATC 绑定：空/缺失起飞机场或降落机场项目编号时 `BuildRoutePlanForAtc` 返回 null、返回 `AIRPORT_ID_MISSING` 并使绑定为 `Degraded`，不当作已匹配机场，也不构造以 ICAO 为机场编号的 `RoutePlan`；有效编号时优先调用 `FormalFrequencyRouteResolver.Resolve(plan, routePlan, AtcRouteClaims)`，正式链完整则来源 `FormalPlan`；正式数据缺席位/频率/区调/交接边、缺计划或 claims 不完整时使用 1A `BasicFrequencyFallbackService.ResolveOrderedChain`，逐段标注 `基础兜底`/`降级` 与 `BasicFrequencyFallbackService.FallbackNote`、`FallbackFrequencyNote`（非真实频率），不把兜底冒充完整正式计划；异常捕获为明确降级问题；项目 ATC 数据不生成航路点/坐标。
  - 稳定问题代码包括：`NO_USABLE_NAVIGATION_SOURCE`、`SOURCE_PARTIAL`、`SOURCE_SELECTION_REQUIRED`、`EXPLICIT_CONFIRMATION_REQUIRED`、`SELECTED_SOURCE_UNAVAILABLE`、`ORIGIN_MISSING`、`ORIGIN_INVALID`、`DESTINATION_MISSING`、`DESTINATION_INVALID`、`ROUTE_AIRPORTS_SAME`、`WAYPOINTS_MISSING`、`WAYPOINTS_INSUFFICIENT`、`WAYPOINT_IDENTIFIER_MISSING`、`WAYPOINT_COORDINATE_INCOMPLETE`、`WAYPOINT_COORDINATE_INVALID`、`CRUISE_ALTITUDE_INVALID`、`SIMBRIEF_PLAN_REJECTED`、`SIMBRIEF_SOURCE_INCOMPLETE`、`AIRAC_CYCLE_*`、`AIRPORT_ID_MISSING`、`ATC_PLAN_MISSING`、`ATC_ROUTE_UNAVAILABLE`、`ATC_ROUTE_CLAIMS_MISSING`、`ATC_FORMAL_ROUTE_UNAVAILABLE`、`ATC_FORMAL_ROUTE_FAILED`、`ATC_FORMAL_*`、`ATC_BASIC_FALLBACK`、`ATC_FALLBACK`、`ATC_FALLBACK_FAILED` 等。
  - `SimBriefRoutePlanBuilder.BuildNavigation(SimBriefPlanResult? plan, string? navigationVersion)`：仅从已接受的 SimBrief 离线计划提取归一化航点声明，允许机场项目编号缺失且 `Plan == null`；默认 `Build(...)` 行为与机场项目编号校验保持不变。
  - 仅离线 Core API 与测试：不接 Host/UI、不读 SimBrief 网络、不访问 MSFS/COM/Bridge、不解析受保护机模文件、不改数据文件；真实导航数据库身份验证、Host 接线与电脑验证仍未完成。

<a id="r1c-plan-confirmation"></a>
## 阶段一1C · 飞行计划确认 Host/UI 离线接线

- `src/ChineseAiAtc.Host.Core/HostFlightPlanConfirmationWorkspace.cs`：
  - `HostFlightPlanAirportChoice(Id, AirportName, SimulatorAirportIdent, DisplayName)`；`HostFlightPlanConfirmationInput` 包含 `SessionAircraftKey`、`SessionId`、`SimBriefPlan`、`AircraftFms`、`MsfsWorldNavigation`、`OriginAirportRecordId`、`DestinationAirportRecordId`、`FrequencyPlan`、`AtcRouteClaims`、`NavigationVersion`，只接受调用方传入的内存数据。
  - `HostFlightPlanConfirmationWorkspace` 公开 `Input`、`Result`、`PreviewAtcBinding`、`ConfirmedAtcBinding`、`ConfirmedPlan`、`IsConfirmed`、`HasConfirmedAtcChain`、`HasSession`、`HasSimBriefPlan`、`HasAcceptedSimBriefPlan`、`SelectedSource`、`IsSelectedSourceAvailable`、`HasSelectedSourceUnavailable`、`CanConfirmSelectedSource`、`Notice`；方法 `Refresh()`、`UpdateInput(input)`、`SelectSource(kind)`、`ConfirmSelectedSource()`、静态 `LoadAirports(dataDirectory, frequencyPlan)`。常量 `UnconfirmedSource = "待确认（尚未形成正式 ATC 链路）"`、`AirportCatalogFileName = "airport-catalog.json"`。
  - `Refresh`/`UpdateInput`/更换机场或计划会清空选择并回到未确认；`SelectSource` 只在可用性探测后保留选择，不直接确认；`ConfirmSelectedSource` 仅在 1B 返回 Confirmed 且来源与操作员选择一致时公开 `ConfirmedAtcBinding`/`ConfirmedPlan`，不可用或未确认时保持未确认并保留 `SELECTED_SOURCE_UNAVAILABLE`，不自动切换来源。未确认时 `Result.AtcBinding` 经安全降级占位（清空席位/交接/正式路线），原始诊断预览只在 `PreviewAtcBinding`；只有显式确认后才允许界面使用已确认 ATC 链路。结果仅内存保存。
  - `LoadAirports(dataDirectory, frequencyPlan)` 先读取项目机场目录；目录不可用时只回退频率计划中带 `AirportRecordId` 的机场，绝不把 ICAO 当项目编号；目录/频率计划缺失时返回空列表而不抛异常。
- `src/ChineseAiAtc.Host/FlightPlanConfirmationWindow.xaml(.cs)`：公开构造 `FlightPlanConfirmationWindow(string? aircraftKey, Func<SimBriefPlanResult?> planProvider, FrequencyPlan? frequencyPlan, string? dataDirectory = null)`。顶部显示会话/机模键、SimBrief 计划是否存在及是否已接受、频率计划版本或缺失降级提示；起降机场下拉显示“项目编号 + 名称”并允许“未选择（按降级显示）”；三张来源卡显示状态、缺失字段、问题码、AIRAC 周期、来源披露（FMS/MSFS 未提供时显示“适配器未接入/未提供”）；差异 DataGrid、状态区（待确认/多源一致但待确认/已确认/降级）、人工/雷达引导说明、刷新/选择来源/确认所选来源按钮（按来源可用性与选择状态启用）；未确认时隐藏已确认计划与 ATC 链路，确认后才显示摘要和 ATC 链路并标注“正式计划”“基础兜底（非完整正式计划、非真实频率）”或降级。刷新/选择/确认不写文件、不联网、不改 Host 会话状态，不触发 COM/无线电/交接/ATC 动作；关闭窗口不保留确认状态。
- `MainWindow`：在“航线与计划”工具组提供“飞行计划确认...”入口，取 `SessionGrid.SelectedItem` 的 `aircraftKey`，通过 `HostSessionWorkspace.GetActiveFlightPlan(aircraftKey)?.Plan` 传入已接受计划；用 `HostCoverageWorkspace.DefaultDataDirectory` 加载 `frequency-plan.json`，读取失败/损坏传 null 使界面显示降级而不崩溃；机场目录沿用 `HostCoverageWorkspace` 数据目录。
- 边界：仅离线 Host/UI 接线；不解析 `.pln/.flt/FMS` 原始文件、不调用 SimBrief 网络、不接真实 FMS/MSFS/COM 适配器，不做 PC-01 映射，不修改数据文件、ATC 引擎、Host 会话状态机、追踪统计或 PC_VERIFICATION；真实导航数据库身份验证与 Windows 界面人工验收仍待后续。

## ROUTE-COV-01 审核航线包与离线放行

`dotnet run --project src/ChineseAiAtc.Demo -- route-release-test route.json reviewed-catalog.json <trusted-sha256>`

- 审核包为 UTF-8 JSON：schemaVersion 为 1，含 coverageVersion、frequencyVersion、definitions、frequencies、edges。独立可信的校验值来源应是审核后的配置或审核记录，不能采用待导入文件自报的值。比较的是未经重排、替换或规范化的整文件字节；一致只证明文件等于所钉版本，不证明频率来源或审核者身份。
- 首次 `RouteReleaseGate.Activate` 必须有审核包和精确匹配的全程计划，含离场、进近及有向交接；仅有巡航区调覆盖不能标成放行就绪。输出只代表离线测试，返回码 0 通过、2 阻止、64 用法错误、65 输入错误。
- 改航使用 `RouteReleaseGate.Reroute`，要求当前激活标记、由调用方已独立确认的航点／区调席位与航段发生位置。完整修订计划保留已飞部分。通过才在 Core 中替换快照，失败保留旧快照；这不是授权继续沿旧航线飞行，也不是新的 ATC 许可。宿主仍负责核实遥测、已飞进度、许可、复诵及 COM。

## 飞行计划区调预览

`dotnet run --project src/ChineseAiAtc.Demo -- route-preview <route.json> <catalog.json> <catalog-sha256> <channels.json> <channels-sha256> [--json]`

输入为既有 RoutePlan JSON，不是原始 SimBrief 或 AIRAC 文件。两个摘要须从**同一份可信审核发布记录**取得。程序校验字节、匹配精确航线和版本，核对离场／进近频率及每个区调的项目原创条目，接受仅离线、针对首批试点的 25 kHz 样本。文本输出离场、按序航段与进近；`--json` 返回 mode、isReady、routeKey、originAirportId、destinationAirportId、departure、rows、approach、diagnostics。失败退出码 2 且不出现可用席位或部分列表；错误输入用法沿用退出码 64/65。不会签发许可、调用运行时改航或访问电台。只有 MSFS 2024 宿主接口实现并验证后，才可把它带入真正的放行流程。

## R02.07 · 航线批次覆盖核对

```text
route-coverage-report <routes.json> <routes-sha256> <catalog.json> <catalog-sha256> <channels.json> <channels-sha256>
```

`routes.json` 是本次应审核的既有 `RoutePlan` JSON 数组（不是外部飞行计划导入）；三份摘要从适用于同一批次的独立审核记录取得。清单被删改、摘要不符时不承认分母，`expectedCount` 与 `blockedCount` 为 null。不能用重算摘要来掩盖删除。最多 128 条；超限报告原分母且全数阻塞，不生成部分报告。

每行用零基 `index` 关联原清单，提供 `routeKey`、`isReady`、`diagnostics`。相同端点、不同航路独立核对；同一精确航线的重复项全部阻塞，坏条目和缺配不从分母删掉。只有非空且全部齐全才退出 0；未通过退出 2，语法／输入错误退出 64／65。使用原有逐段、席位及原创频道核对，不返回许可或可执行分配。


## MSFS 2024 COM Bridge · 当前能力边界（源码核对）

- R03.04 的 C++ Bridge 为 COM1/2 分别读取活动和备用频率，观察 COM1/2/3 发射选择。尚未读取 COM AVAILABLE、COM STATUS 或 COM SPACING MODE。
- [遥测协议](../sdk/README.md)保留 `com1Khz`、`com2Khz`、`transmitRadio`，增加 `com1StandbyKhz`、`com2StandbyKhz`（整数 kHz 或 `null`）。未收到、超出两秒、格式错误或精度不足时为未知。字段缺失同样按未知处理。活动与备用分开采样，不能据此确认交换或赋予写权限。
- 当前 TUNE 命令使用 COM_RADIO_SET_HZ / COM2_RADIO_SET_HZ，直接设置活动频率。它不是 IRadioController.TuneStandbyAsync。
- 当前 Bridge 未实现 COM1/2/3 的备用调谐事件或活动/备用交换；COM3 仅有发射选择观察。
- 当前调谐守卫限制 25 kHz 网格，并要求模拟器运行、未暂停、飞机离地、活动频率和发射选择观测新鲜。
- Bridge 回执 accepted / submitted_wait_for_readback 仅表示 SimConnect 事件已提交；宿主必须等待新鲜的活动频率读回，不能把提交成功当成调谐成功。
- 现有 .NET IRadioController 需要活动/备用双侧读回、备用写入和激活交换。当前 Bridge 不满足该接口，尚无可接受的完整 COM 适配器。
- SDK 公开提供 COM ACTIVE FREQUENCY、COM STANDBY FREQUENCY、COM AVAILABLE、COM STATUS、COM SPACING MODE 等 SimVar，以及活动/备用调谐和交换事件；机模实际能力必须逐机探测与实测，不得只凭 SDK 名称或机型名称推断。

**安全约束：** 在实现并实测备用读写链路前，禁止把当前活动频率直写命令接入自动/手动席位交接流程。没有目标席回应的独立证据时，联系状态保持未知。


## V2 Radio / Handoff correlation contract · 评审草案

Current M1-09 Core has PendingHandoffId and records it as the AtcSessionEvent CorrelationId. However, the current RadioHandoffCoordinator does not snapshot and carry that ID, position IDs, plan versions, connection generation and observation sequence through every asynchronous adapter call. Its confirmation path accepts target AtcStation plus RadioState, rather than the original immutable request context.

Future V2 contract should introduce:
- HandoffOperationContext: immutable sessionId, handoffId, sourcePositionId, targetPositionId, plan/coverage/frequency versions, routeKey/legIndex, airportRecordId when applicable, flightPhaseVersion, connectionGeneration, radioUnit, expected old frequencies, observation sequence baseline and control epoch.
- RadioCapabilitySnapshot: per-COM active/standby read/write/swap support, availability, COM status, spacing mode, manual-change detection and in-flight command settlement.
- RadioState: active/standby values plus observedAt, connectionGeneration and monotonic sequence.
- RadioOperationResult: Submitted, ObservedApplied, Rejected, TimedOut, Unknown and Cancelled. Submitted is non-terminal; only fresh post-command readback can produce ObservedApplied.
- ControllerContactObservation: handoff-correlated target position response. COM transmit selection and frequency match do not establish controller contact.
- ControllerAvailabilityObservation: logical ATC Host seat health. SimConnect connection/telemetry status is not a controller-seat health signal.

All async results must match the original handoffId and context. Do not bind a late callback to whatever PendingHandoffId happens to be current when it returns. These are design proposals; current public Core signatures remain unchanged until the V2 architecture review is approved.

<a id="v2-review-current"></a>
## ARCH-203/204 · V2 接口与当前代码核对（2026-12-16）

此前“仅设计”的描述只适用于历史提交。当前已有 [V2 适配器接口](../src/ChineseAiAtc.Core/Services/IRadioControllerV2.cs)、[电台模型](../src/ChineseAiAtc.Core/Models/RadioV2Models.cs)、[交接上下文与证据](../src/ChineseAiAtc.Core/Models/HandoffV2Models.cs)和[校验器](../src/ChineseAiAtc.Core/Services/HandoffV2ContractValidator.cs)。保留 M1-09 原接口。以下是接入前的审查结论，尚未批准实际自动写入。

| 条件 | 现有接口能判断什么 | 调用方还需保证什么 |
|---|---|---|
| RadioCapabilitySnapshot | 检查设备、连接代次、序号、时效和能力集合 | 按当前机模重取能力，用实际观测核对目标间隔。能力未知时不得尝试自动交换 |
| HandoffOperationContext | 固定席位、阶段、计划、覆盖、频率版本、代次和 ControlEpoch | 会话保管唯一有效请求，每次异步返回与写入前比较当前上下文。单独校验旧快照无法发现飞行员已接管 |
| RadioOperationReceipt | 按请求、操作、设备、代次、目标及读回时序检查。Submitted 仅表示已提交。Unknown 已终止且未证实生效 | 只读查询原操作，未知结果禁止重发交换。先查命令是否收束，再取新鲜主备读数。确认备用写入不能代替确认活动频率 |
| ControllerContactObservation | 验证请求、目标、设备、来源、代次、顺序和 Verified 状态 | 由可信目标席服务提供实际回应。缺失时保持联系未确认，禁止用调谐结果推断 |
| ControllerAvailabilityObservation | 按三个版本、授权来源、代次、方向和对象筛选明确失效事件 | 由本地 ATC Host 授权的席位状态源发布。核实证据原文与摘要、记录最新序号，恢复事件使旧失效证据失效。摘要格式合法本身不足以证明来源 |

ARCH-204 建议的备用规则审批边界如下。仅供阶段二评审，当前不创建运行规则。

1. 草稿固定原目标和替代目标、允许方向、精确航段或机场、适用版本、故障域与证据摘要。目标席失效和单向连接失效分别处理。
2. 审核时排除依赖同一失效席位、同一失效服务或同一故障链路的候选。故障域不明、覆盖不明或多个候选无法唯一选定时保持人工处理。记录审核者、版本和审批摘要。
3. 发布前核实审批记录与实际内容一致。撤销或换版立即阻止新的自动写入，作废待处理许可，隔离已发出的操作并只读核对。撤销不得触发反向调谐。签发者管理、签名验证及真实健康事件接入仍待落实。
4. 即使失效事件校验通过，也只允许进入规则核验。未批准、过期或已撤销的规则没有转频权限。断线、静默、Unknown 与音频故障均不得授予备用许可。

<a id="radio-write-v2"></a>
## ARCH-203/204 · 同一 COM 的跨请求写入隔离

🔄 ARCH-203-W01　[RadioWriteCoordinatorV2](../src/ChineseAiAtc.Core/Services/RadioWriteCoordinatorV2.cs) 面向 IRadioControllerV2。一个 Bridge 生命周期内所有会话共享同一实例，重连沿用该实例。内存中的交接与操作编号用于去重。进程重启后须由 Host 先核实设备没有遗留命令。现有 M1-09 路径不使用该接口。

| 调用 | 调用方责任与返回值 |
|---|---|
| TryDispatchAsync | Host 先串行核对当前交接、航段、许可、阶段和复诵。传入设备能力及主备实读，操作编号全局唯一。返回 true 仅表示发起调用。适配器须快速入队，在设备侧再次核对控制权和代次。异常继续上抛，保留隔离。 |
| TryRecordReceipt | Submitted 后仅按原操作编号只读查询。终态、撤权、其他请求或旧代次的回执不能追认成功。 |
| AdvanceControl | 接管、手调、取消或计划变化时提高控制权序号，重连提高连接代次。两个计数器均不可回退。清除备用就绪资格，保留在途记录。取消令牌可撤销单次操作，整笔交接失效仍须推进控制权序号。 |
| Reconcile | 传入可信适配器对原请求、操作号及类型出具的 RadioCommandSettlement，以及随后取得的主备实读。证明须保证旧写入不会再影响设备，当前连接内的证明与读数使用同一递增序列。重连后须明确覆盖旧代次的在途命令。缺乏证明时保持阻断，禁止用经过时长、目标频率碰巧一致或断线代替。 |

StillBlocked 保留当前 COM 隔离。ReleasedUnconfirmed 解除占用，旧交接不能继续，使用新编号和最新观测重新评估。Verified 仅确认本次调谐或交换，不能确认席位联系、变更管制许可或触发备用规则。备用调谐通过后，同一请求仅允许再交换一次。设备已被其他请求写入时旧资格失效。

<a id="offline-session-v2"></a>
## ARCH-203-W02 · 离线会话接入

[RadioHandoffSessionV2](../src/ChineseAiAtc.Core/Services/RadioHandoffSessionV2.cs) 独占内部 AtcSession。每个 Bridge 共享 W01 协调器。同步判断与提交在同一锁内，异步等待在锁外。原 M1-09 可独立使用。

1. Host 负责审核方向、设施、覆盖和频率来源。通过 Transition 进入阶段，再用 SetRoute 提供本阶段已批准的 RadioRouteV2。版本、方向或航段变化均撤销旧请求。RequireReadback 先撤销再建立复诵要求，VerifyReadback 沿用原会话校验。
2. Begin 绑定当前席位、预期角色、阶段版本和会话分配的交接号。DispatchAsync 返回已发出，不表示成功。每次写入传入独立操作号、能力和最新主备观测。Submitted 后仍须按 W01 只读查询并登记终态。
3. 改航或阶段改变可单独撤销本请求的本地资格，不释放在途占用。实际手调、接管和重连由 Host 调用 ChangeControl 提高控制权序号或连接代次，设备侧仍须拒绝失效命令。不能用本地撤权代替设备侧控制。
4. 每次调谐或交换后调用 TryComplete。旧请求也须提交收束证明和后续读数。仅经复核的交换完成并由会话确认换席才返回 true。false 也可能表示备用调谐已完成，核查 IsBlocked 和备用读数后才可继续同一请求。异常或取消时保留隔离，按 W01 核查，必要时 SetRoute(null) 撤销。
5. TakeNotice 单次取走已换席通知，调用方负责后续调度。无目标席回应、播放成功或备用许可含义。

<a id="center-boundary-v2"></a>
## ARCH-203-W03 · 连续区调离线交接

[RadioHandoffSessionV2](../src/ChineseAiAtc.Core/Services/RadioHandoffSessionV2.cs) 拥有会话专用的 `CenterRoutes`。普通 `SetRoute` 不能授权两个 Center 之间的交接。原有角色接口仍拒绝向当前角色重复申请交接。

1. 可信 Host 对完整计划调用 `CenterRoutes.Activate`。目录须经独立摘要核验。既有校验器检查每段唯一责任席、项目原创频率引用、离场与进近衔接、每次换席的唯一有向直连。校验失败不能发布该计划。
2. 仅在巡航或下降且当前角色为 Center 时调用 `SetCenterBoundary`。传入[边界证据](../src/ChineseAiAtc.Core/Services/CenterBoundaryV2.cs)，包括本次激活标识、从零起算的交出航段序号、已核实的段末航点、频道版本和两席的频道绑定。接收段固定为下一段。允许连续同席航段直接通过，不能跳过中间的其他席位。失效或空证据会撤销旧授权。
3. 调用方负责确认边界事件真实有效、频道号与审核版 MHz 的绑定、席位启用状态和交出许可。Core 核对席位与频率编号、来源、频道间隔、设备和频道合法性。同频并席、跨设备或间隔不一致均不自动交换。离线预览数据不授予运行权限。
4. 将返回的 `RadioRouteV2` 交给 W02 的 `Begin`。上下文使用激活标识的 N 格式作为计划版本，交接连接编号采用 `ACC/{航线键}/{交出段序号}`。发起、提交和完成时复核当前授权。只有 W01 核实设备交换、W02 核实会话后才推进具体席位与航段，管制角色仍为 Center。用 `TakeNotice` 及时取走一次性通知。
5. 同一会话的计划发布、撤权、写入和确认共用协调器的锁。改航或刷新激活标识时撤销旧请求，已发命令仍须复核设备。重新发布相同内容也不会恢复旧请求。改航从 Host 核实的当前段继续，单纯刷新标识保留已交接进度。

改航在发布锁内再次核对已交接进度。重复席位不能作为跳过未交接区调或退回旧航段的依据。拒绝时返回 `STALE_CENTER_LEG` 并保留原计划。此限制适用于会话持有的 CenterRoutes，独立 RouteReleaseGate 保留既有接口。

<a id="controller-contact-v2"></a>
## ARCH-203-W04 · 换席后的目标席回应

[RadioHandoffSessionV2](../src/ChineseAiAtc.Core/Services/RadioHandoffSessionV2.cs) 在 W02 的换席流程中持有[单次交接联系状态](../src/ChineseAiAtc.Core/Services/HandoffContactV2.cs)。由可信 Host 在交接开始前确定回应来源。接收消息时不得从消息本身反推信任关系。

1. 调用 `Begin` 时可传入 `ControllerContactSourceV2`，固定来源 ID、来源代次和该来源已处理的序号。来源序号独立于电台观测序号。保留原五参数重载，无来源仍允许按原规则换席。
2. `Contact` 一次读取不可变快照，包含交接编号、目标席 ID、换席时的主备读数、联系状态和已确认回应。待换席时为 NotAttempted。只有通过设备读回与会话确认后才进入 AwaitingResponse，缺少可信来源时为 Unknown。读取 `TakeNotice` 和播放音频均不改变联系状态。
3. 由 Host 调用 `TryRecordContact`。只接受 VerificationStatus 为 Verified、会话与交接编号、目标席、COM、来源及代次全部匹配的消息。来源序号严格递增，消息 ID 在同一交接内去重。接收时间须晚于本地换席完成时刻，不能在未来，沿用现有 10 秒新鲜度限制。换席前收到的匹配事件、未核实事件也参与防重放。无关来源和其他会话的消息不推进序号。并发下只有首次有效回应返回 true。
4. `EndContactWait(handoffId)` 由 Host 在等待超时或用户决定停止时调用，仅结束当前等待。消息新鲜度不充当等待时限。来源失去信任时调用 `RevokeContactSource(handoffId)`，可在换席前后关闭该请求的确认资格。关闭后为 Unknown，保留已验证的换席事实，拒绝后续回应，不自动重试或选择备用席。
5. 改航、阶段变化、撤权或同一 COM 的新写入使原请求不再可用。查询、取通知及消息处理均在会话锁内核对控制权、连接代次和设备最近一次读数。没有可用请求时快照为 NotAttempted，当前逻辑席位由 `PositionId` 独立提供。

Confirmed 只说明本次换席已取得一条有效应答。真实 Host 订阅、来源认证、设备侧手调检测、语音播放、UI 和备用授权仍需单独接入。

<a id="availability-session-v2"></a>
## ARCH-204-W01 · 目标席与有向连接的状态证据

[RadioHandoffSessionV2](../src/ChineseAiAtc.Core/Services/RadioHandoffSessionV2.cs) 为待处理的主交接维护[两份独立状态](../src/ChineseAiAtc.Core/Services/HandoffAvailabilityV2.cs)。本接口只检查证据，不改变电台操作权限。

1. 可信 Host 在七参数 `Begin` 中传入 `ControllerAvailabilitySourceV2`，指定授权发布者、代次和已处理序号基线。这组字段独立于电台、联系回应和语音。原五、六参数重载继续可用，默认无健康事件订阅。普通航线由 Host 在 `RadioRouteV2.DirectedHandoffLinkId` 提供审核过的线路 ID。连续区调沿用 W03 的精确有向边编号。缺少线路编号时只能核对席位。
2. `RecordAvailability(request, observation, evidence)` 必须传入回调注册时绑定的原请求。Host 先认证发布者，核实事件字段与原始证据的绑定。对 Unavailable，Core 在锁外计算所提供原文的 SHA-256，再在会话锁内核对请求、来源与事件。摘要只证明字节匹配，不能认证发布者。原文不写入会话或日志。
3. 先核对会话、计划版本、覆盖版本、频率版本、来源、代次和序号基线，再按目标席 ID 或线路 ID 及确切起止方向分类。各自只保留最高序号。低序号及完全重复的消息不改变状态。同序号不同内容形成冲突，必须收到更高序号才能消除。无关对象或来源不消耗合法事件序号。
4. 返回 true 表示记录发生变化，包含冲突与无效证据。读取 `Availability` 获取当前快照，分别查看 `Target` 和 `DirectedLink`。只有 Current 才返回该事件的 Available、Unavailable 或 Unknown 状态。Missing、Conflict、InvalidDigest、InvalidTime、Expired 都只显示 Unknown，隐藏事件内容。新事件证据不足时保留序号，禁止退回旧故障。观测时间从请求开始至本地当前时间，沿用 10 秒新鲜度上限，读取时重新核对。
5. `RevokeAvailabilitySource(request)` 仅撤销该请求的状态来源。无来源、来源撤销、请求失效或已经完成换席时，`Availability` 返回 null。换席后若新席发生故障，须按新的活动席重新判断。快照只描述读取当时的证据，不可缓存为交接许可。

电台连接、设备状态、收发选择、语音错误和联系超时均不能产生权威席位故障。本轮未接入真实发布服务，也没有启用备用规则。


<a id="fallback-candidate-v2"></a>
## ARCH-204-W02 · 备用交接候选资格核验（只读）

实现入口：

- `FallbackHandoffRuleV2`：规则编号与版本、审核状态、审核记录/审核方/证据摘要、审核时间、撤销记录、计划/覆盖/频率版本、机场或精确航段范围、源席/主目标/失败对象/备用目标、主故障域、备用依赖故障域、飞行阶段、COM 单元、所需能力和有效期。
- `FallbackDirectedLinkV2`：当前覆盖版本中的一条具体有向直连，分别提供启用状态、目标席启用状态和依赖故障域。
- `FallbackCandidateQualificationInputV2`：不可变请求、W01 当前主目标故障证据、可信拓扑故障域快照、当前有向边、COM 能力快照、源席交出权、飞行员接管状态、在途命令收束状态、控制代次和 UTC 评估时间。
- `FallbackCandidateQualificationV2.Evaluate`：纯只读资格核验，不连接会话、电台适配器、调度器或位置变更接口。

判定要求：

1. 只接受当前 W01 状态为 Current、序号与观察一致且由当前请求验证的明确主目标/主连接 Unavailable 证据。Unknown、Available、过期、错对象或错序号均拒绝。
2. 必须仍由当前源席持有交出权；飞行员接管、控制代次变化或旧电台操作未明确收束时拒绝。
3. 规则必须为 Approved，具有审核记录、审核方、64 位十六进制 SHA-256 格式摘要及不晚于当前时刻的审核时间；Draft 和 Revoked 永远不能候选。有效期采用起始包含、结束不包含。
4. planVersion、coverageVersion、frequencyPlanVersion、airportRecordId、routeKey、legIndex、sourcePositionId、primaryTargetPositionId、失败类型/对象、飞行阶段和 COM 必须与当前请求精确一致。
5. 备用目标不得等于源席或主目标。只查找规则指定 ID 的唯一直接有向边，要求 source → fallback 方向、当前覆盖版本、连接启用、目标席启用。反向边、多跳、缺边、重复边或复用主连接 ID 均拒绝。
6. 规则中的主故障域必须与当前权威拓扑快照完全一致；规则备用依赖必须与当前备用直连的依赖集合完全一致；两组集合不得相交。缺失、冲突或共享故障域均拒绝。
7. 规则必须明确列出全部 12 项当前安全电台能力，且当前同一 COM、同一连接代次的能力快照必须全部 Supported 并且新鲜。跨 COM 能力不作推断。

唯一合格规则的结果仅为 `SingleCandidateAvailableForReview`。它不是运行许可、不是自动备用授权，也不能创建新 handoffId。结果对象的 `MayCreateHandoffRequest`、`MayWriteRadio`、`MayChangeActivePosition` 永远为 false。零候选或多候选一律 ManualOnly，不会按顺序挑选第一条。

**信任边界：** 当前代码检查审核字段完整性和摘要格式，但不验证签名、审核方身份或撤销服务真实性。Approved 是规则数据的声明，不等于可信授权。真实 Host 审核/撤销发布服务仍须另行设计和验证。此接口没有接入运行时，也没有任何正式备用规则。


<a id="fallback-rule-official-verification-v3"></a>
## ARCH-204 · 官方签名、规则摘要与撤销验证（离线验证门）

实现入口：

- `FallbackRuleCanonicalizerV3`：固定字段顺序、UTF-8、BinaryWriter 长度前缀和域分离的规范化二进制编码。规则 SHA-256 摘要覆盖规则身份、官方审批元数据、机场/航段、方向、席位、故障对象、版本、故障域、飞行阶段、COM 能力和有效期；仅排除摘要字段本身，避免递归。
- `OfficialFallbackRuleSignatureV3` / `SignedFallbackRulePackageV3`：官方签名信封。固定算法为 ECDSA P-256、SHA-256、IEEE P1363 64 字节签名；签名绑定规则摘要、AuthorityId、KeyId、签署时间和审批序号。
- `FallbackRuleTrustStoreV3`：由受信任应用启动链固定/注入的官方公钥集合。每个 KeyId 唯一，验证 authority、曲线、有效期及撤销状态。传入的信任库对象本身不是信任根。
- `OfficialFallbackRevocationSnapshotV3`：官方签名撤销快照，包含单调递增序号、签发时间、失效时间及精确 ruleId/ruleVersion/digest 撤销项。
- `FallbackRuleOfficialVerificationGateV3.Evaluate`：验证官方规则签名和最新撤销快照；只有全部检查通过才返回 `EligibleForCandidateQualification`。

强制规则：

1. 规则内容或审批字段任何一字节变化都会改变规范化摘要，原官方签名随即失效。
2. 官方签名只接受受信任公钥；签署时间必须处于密钥有效期，并与规则 `ReviewedAtUtc` 一致。规则审批序号不得低于调用方持久化的最低已见序号。
3. 必须取得官方签名的撤销快照。快照最长有效 24 小时；过期、未来、签名无效、authority 不符或序号回退均拒绝。当前 Core 接收最低撤销序号参数，Host 持久化最高已见序号尚未实现。
4. 官方撤销按 ruleId、ruleVersion 和精确摘要匹配。命中撤销项即拒绝，不存在本地管理员二次确认或本地停用审批门。
5. 规则尚未生效、已经过期、未获官方批准或规则对象自带撤销元数据时拒绝。
6. 任一环节缺失或未知都不能降级为“已批准”；没有新鲜撤销快照时不允许进入候选资格核验。
7. 门禁通过仅允许进入后续只读候选资格核验。结果的 `MayActivateRuntime`、`MayCreateHandoffRequest`、`MayWriteRadio` 和 `MayChangeActivePosition` 永远为 false。

**尚未完成的信任边界：** 仓库不包含官方私钥或生产公钥。生产公钥必须通过受信任应用更新/根密钥引导固定，不能从普通网络响应直接信任。官方签名工具、正式发布服务、撤销快照发布服务、撤销/审批最高序号持久化及真实 Host 集成尚未实现。当前 Core 接口和测试只证明离线密码学验证逻辑，不代表生产签名与撤销服务已上线。

<a id="r0503-live"></a>
## 2026-12-17 · MOD-09 / R05.03 实时机场读取与故障隔离

[实时协议](../sdk/README.md#live-facility)只扩展带 ICAO 参数的飞行会话。新增 facilityRetry 通知，facility 与 facilityResult 增加 generation、requestId、attempt。每次重试单独编号，成功行先于对应结果。最终结果的 taxiData 区分存在记录、缺少滑行数据和未知。缺字段或缺少对应完成结果时禁止自动启用引导。导入账本仍只使用原专用扫描证据，禁止将实时输出当作完整扫描。该接口未实现地图、机位匹配、滑行路线重算或驾驶舱控制。

<a id="r0503-receiver"></a>
## R05.03 · 实时机场设施接收组件

`LiveAirportFacilityReceiver` 是供 Windows Host 调用的 .NET 接收层，不是桌面进程。它按已验证的机场目录、设施账本和当前 Host 证据创建。Host 必须为每次 Bridge 启动发放独立进程令牌，并独立确认该安装的机场设施键、扫描及逐机场证据摘要、当前地景包和地景审核摘要。不能从 Bridge 输出反推地景已审核或适用。

Host 串行传入刚读取的私有标准输出行和当前证据，流结束时传 EOF，每次使用前查当前快照。只在同次完整批次通过请求、机场、区域、代次、列表数量及唯一索引核对后提供只读快照。失去证据、旧连接、遥测过期、换代或缺完整结束不能启用旧设施。缺滑行网络时，其余已核验记录可保留，不能据此发布滑行路线；机坪未读到仍为未知。组件不写电台、自动驾驶、台账或许可，独立遥测与基础管制路径不以设施快照为前置条件。

<a id="r0503-process-host"></a>
## R05.03 · Bridge 进程接线

`LiveAirportBridgeHost` 是 .NET 宿主进程适配器，不是桌面可执行程序。它持有配置指向的独立 Bridge 进程和只读输出通道，按进程令牌接收独立的遥测和设施记录；设施需要当前有效的设施与地景审核证据。进程本身以及输出都不是地景审核来源。Host 的实际部署仍须提供受信安装路径和当前地景证据，不得根据包目录存在就声称已加载。

断流、退出或换会话须停止使用该进程的旧设施快照。设施降级不应撤销独立的新鲜遥测。组件只供当前会话读取，不接管电台、自动驾驶、席位或许可。保留现有离线扫描和正式频率表。

<a id="r0504-r0505-offline"></a>
## R05.04 · 机位类型与实际连桥分开

对当前通过核验的设施批次，以机场目录编号和所选停机位的 SDK 名称、后缀、编号进行精确识别。只有完整的机位列表中名称和后缀唯一、廊桥明确指向该名称和后缀、且引用的滑行点真实存在，才可认作廊桥机位。同机场同名同后缀的两个编号不共用结论。[MSFS 2024 官方设施字段](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/)中的 `JETWAY.PARKING_SPOT` 是滑行点索引，不是停车号，也不是机位列表索引。

没有廊桥记录、机位记为机坪类型都不证明是远机位。远机位需要调用方独立核验的该机位说明，并绑定当前设施批次和地景证据；矛盾、缺记录或失效时返回未知。机位类型不表示舷梯已连接；当前 Bridge 未采集实际连桥状态。官方[实时廊桥数据接口](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/facilities/simconnect_requestjetwaydata/)另有机位索引，不能混用。

<a id="r0505-offline"></a>
## R05.05 · 离线滑行规划与校验

`ReviewedTaxiGraph` 只接受独立核验、有明确类型和方向的模拟滑行路网。地景、进程、设施请求、路网审核及权限由调用方提供当前版本，对应有效期。不能把 SDK 原始 START/END 同号值猜成滑行点或机位。关闭、非航空器通行、跑道、未获许可或占用未知的路段不生成方案。规划使用明确起终点，不穿过等待点、中间机位或跑道，可在等待点结束。仅给出完整的离线规划候选，不发放许可；再次使用前依当前版本、时间、起终点和有向边重新校验，不复用旧结果。没有生产路网或许可提供方，本接口不做偏航重算（R05.09）。

<a id="r0602-manual"></a>
## R06.02 · 手动飞行计划草稿

`route-manual <起飞机场目录编号> <到达机场目录编号> <导航版本> <航点> [via:航路] <航点> ...` 是现有演示程序的离线入口，仅接收手工参数。机场目录来自程序附带的数据，不读取用户指定文件。航空数据仍未核验，返回 `source=manual`、`isResolved=false` 的不可变草稿。保留声明版本、原始航点标签、顺序、同一标签出现次数及选填入向航路；不修改大小写，不猜位置，无效输入整单拒绝。草稿不是 `RoutePlan`，不导入 .PLN/EFB、不使用 SimBrief、不核准 AIRAC、不写模拟器、不激活飞行计划。

<a id="r0602-edit"></a>
## R06.02 · 审阅并整体替换手动草稿

`ManualRouteDraftEditor` 仅保存会话内未解析草稿。编辑端先保留 `Current` 快照，再提交同目录、同版本的新草稿供 `PreviewEdit` 对照。审阅项包含两端机场和声明导航版本的变化，以及按输入位置对照的航点增删和变更（含原始标签、出现次数及入向航路）；位置对照不是导航点等价匹配。用户确认后才对该审阅调用 `TryCommit`。当前版本已变或无变化则不提交，成功时一次替换整版；不改活动计划，不发出管制指令。目录版本改变时重新核对初始草稿，不迁移旧审阅。

<a id="r0602-review-entry"></a>
## R06.02 · 现有手动入口的审阅与确认

现有 `route-manual` 无附加参数时仍只输出一行原草稿 JSON。输入一整份原草稿后，可附 `--review <起飞编号> <到达编号> <导航版本> <航点> ...` 输入一整份候选草稿。先验证两份输入，再输出 `stage=review`（原草稿、候选稿及按位置列出的差异）。若有变化，先显示差异再从标准输入读取一行；只有准确输入 `confirm` 才在本次进程内替换整份草稿。其他输入、空行或 EOF 不改变草稿。最后用 `stage=result` 回报确认结果与当前草稿版本。无变化不等待输入，不增加版本。两份草稿均未解析，不保存文件，也不写活动飞行计划或模拟器。

<a id="r0109-event-journal-persistence"></a>
## R01.09 · 本地持久化 ATC 会话事件历史

IAtcSessionEventJournalSink 是 ATC 会话与持久化层之间的可选边界。AtcSession 可通过 eventJournalSink 注入本地存储；未注入时继续使用内存事件日志，并报告 NotConfigured。注入后，每个事件先进入会话内存日志，再交给存储层追加。持久化失败只将会话记录状态置为 Degraded，后续不再尝试写入该会话；不会回滚内存事件，也不会中断管制会话的处理。

AtcSessionEventJournalFileStore 的数据格式与约束：

- Host 显式提供本地目录；每个会话写入一个 <SessionId>.jsonl 文件，每行包含版本化信封（当前 schemaVersion=4，读取器接受 schemaVersion=1、2、3、4）和一个完整事件。
- 使用稳定会话/事件 GUID、单调递增序号、UTC 非递减时间戳及字符串枚举。当前写入 schemaVersion=4；读取器同时接受 schemaVersion=1、2、3、4。
- 单事件上限 64 KiB、单会话上限 32 MiB、单会话最多 100,000 个事件。
- 追加时拒绝序号跳跃/重复、重复事件 ID、时间倒退、非法身份及超限记录。
- ReadSession 严格检查版本、UTF-8、JSON 重复字段、事件身份、顺序、时间戳和完整行；发现损坏或截断时拒绝返回部分历史。
- ListSessions 返回目录中经过完整校验的会话摘要。

Core 的 `AtcSessionEventJournalFileStore` 不自行选择目录。当前 Windows Host 开发预览把新会话写入 `%LOCALAPPDATA%\ChineseAiAtcPro\history`，并只在该会话创建时注入 sink；已经存在于管理器中的会话不会被重新接线。Host 不访问云服务，不写入 MSFS。保留策略、静态加密、真实窗口运行验收和最终产品 UI 仍未完成；这是 R01.09 的离线开发预览，不代表完整产品功能已验收。


### R01.09 · 通话历史与复诵历史查询

`AtcSessionEventJournalFileStore.ReadCallHistory(sessionId)` reconstructs conversation turns from `PilotMessageReceived` and `ControllerResponseGenerated` events sharing a correlation ID.

- Each entry includes session/correlation IDs, callsign, pilot message, received UTC timestamp and sequence, optional controller response, optional response UTC timestamp and sequence, and controller station.
- A pilot message remains visible when the session ends before its response is durably recorded; the response fields are null rather than silently dropping the call.
- Duplicate/blank correlation IDs, controller responses without a matching pilot message, and responses recorded before their pilot message are rejected as invalid history.
- Results are ordered by the original pilot-message sequence and exposed through a read-only collection.

`ReadReadbackHistory(sessionId)` returns all readback lifecycle events in original event order: mode changes, instruction assignment, waiting for a trigger, dispatch, dispatch rejection, verification, correction, and the separate playback started/completed/failed/cancelled states. The returned collection is read-only and retains the original event IDs, instruction IDs, statuses, timestamps and sequence numbers.

Both methods first call `ReadSession`, so they inherit full file-integrity, schema, event identity, ordering and truncation checks. The WPF Host preview now calls these APIs in a local history window; production UI acceptance, retention policy and encryption remain outstanding.

### R01.09 · 通话历史搜索与 JSONL 导出

`AtcSessionEventJournalFileStore.SearchCallHistory(AtcCallHistorySearchQuery)` supports:
- Optional session ID; when omitted, search all locally persisted sessions.
- Exact callsign match, case-insensitive.
- Case-insensitive substring search across pilot message and controller response.
- Exact controller-station filter.
- Inclusive UTC receipt-time bounds (`FromUtc` / `ToUtc`).
- Bounded result count: default 500, allowed range 1–10,000.
- Results ordered newest-first and returned as a read-only collection.

Search validates all session files before returning. If any session file is malformed, truncated or inconsistent, the operation fails closed rather than returning partial or misleading results. Time bounds must be explicit UTC offsets; inverted ranges and invalid filters are rejected.

`WriteSessionJsonLines(sessionId, destination)` exports the complete validated session as canonical schema-versioned JSONL. It validates the entire source journal before writing, leaves destination-stream ownership with the caller, and does not mutate the stored source journal. Stream write errors propagate to the caller; export is an explicit host action and is not part of ATC message processing.

These are Core data APIs. The WPF Host preview now exposes a searchable history window and whole-session JSONL export, but no user-facing time-range filter, retention/encryption implementation, Windows runtime acceptance or MSFS live acceptance is implied.


### R01.09 · Host 本地历史接入与查询窗口（开发预览）

- `HostSessionWorkspace` 构造函数可接收可选 `IAtcSessionEventJournalSink`，只用于之后通过 `AddAircraft` 新建的会话；已注册会话的持久化配置不在后台被替换。
- `HostHistoryWorkspace` 封装一个本地目录：提供会话列表、通话搜索、复诵历史读取和整会话 JSONL 导出。默认目录为 `%LOCALAPPDATA%\ChineseAiAtcPro\history`；用户可注入其他目录。
- 文件导出先校验完整会话，在目标目录写入临时文件，完成后再替换目标。导出目标不能位于通话历史目录内，避免覆盖活动会话文件或在该目录写入无法识别的 `.jsonl` 文件。
- WPF Host 增加“通话历史...”窗口：可按会话、呼号、内容关键词和管制席位查询通话，自动加载最近最多 500 条；复诵页按所选会话加载；可导出所选会话的完整事件日志。目录初始化失败时会话仍可在内存模式处理，所选会话显示历史存储状态和错误码。
- 该窗口只读取本地记录，不删除、不修改源文件；搜索或导出遇到损坏文件时拒绝返回部分历史。界面尚未经过 Windows 桌面人工验收，也不包含保留策略、静态加密或云备份。

### R01.10 · 确定性安全许可审核门

`OperationalClearanceGate.ValidateAsync(proposal, context, nowUtc)` accepts only structured candidates for pushback, taxi, takeoff and landing. It does not create spoken clearance text, issue an operational clearance, tune COM or write to MSFS.

The gate obtains current data only through the trusted host boundary `IOperationalClearanceEvidenceProvider`. AI/NLU code must not supply or implement this provider. A missing provider, null snapshot, provider exception, invalid identity, stale/future timestamp, unknown state or conflicting evidence is rejected.

Context checks bind the proposal to the current session, callsign, airport, active controller position role and flight phase:
- Pushback: GND/APRON while Parked.
- Taxi: GND while Parked or Pushback.
- Takeoff: TWR while Taxi.
- Landing: TWR while Approach.

All four require a verified active radio and a UTC evidence snapshot no older than five seconds by default (the configured maximum is bounded to one minute). Pushback requires a clear stand area and validated ground route. Taxi requires a validated route and runway crossing marked NotRequired or Authorized. Takeoff/landing require an exact runway match, clear runway occupancy, weather marked WithinLimits and traffic separation marked Satisfied.

The only positive result is `ValidatedForControllerReview`; this means the candidate may be presented for controller review, not that a clearance has been issued. AtcSession integration and durable audit events are described below; a production evidence provider and Windows Host integration are still absent, so the default no-provider configuration always fails closed.



### R01.10 · AtcSession 接线与持久化审核事件

`AtcSession` accepts an optional `OperationalClearanceGate` in its constructor. When omitted, it creates a gate with no evidence provider, so reviews fail closed by default.

`ReviewOperationalClearanceAsync(proposal, airportId, nowUtc, cancellationToken)` builds the trusted session context from the session's own ID, current aircraft callsign, active controller station and flight phase. The airport ID must be supplied by the host/simulator adapter, not by NLU. The method records a `OperationalClearanceReviewRequested` event before validation, then records either `OperationalClearanceReviewCompleted` or `OperationalClearanceReviewCancelled` with the same correlation ID. A session identity, active station or flight-phase change while the evidence provider is running forces a rejected result.

Completed audit events retain the bounded proposal, validation status, every rejection reason, evidence snapshot ID and the complete structurally valid evidence snapshot. Structurally invalid evidence is not copied into the audit payload. `ReadClearanceReviewHistory(sessionId)` returns request/completion/cancellation events in original sequence.

Evidence freshness is evaluated at decision time, including the elapsed duration of the asynchronous evidence-provider lookup; a snapshot that was fresh when requested but too old when returned is rejected.

The only positive result is `ValidatedForControllerReview`; neither this method nor the audit log issues a clearance, plays speech, tunes COM or writes to MSFS. Local journal schema V2 writes the new fields and continues to read V1 and V2 records. Production evidence-provider and Windows Host integration remain outstanding.


## R01.10 · SimConnect ambient weather observation

The read-only Bridge telemetry may include a separate ambient-weather sample with the fields documented in `sdk/README.md`: sample latitude/longitude, Bridge sample age, wind velocity/direction, ambient particle visibility, temperature, precipitation rate/state and pressure. The .NET `LiveAirportBridgeHost.LatestWeather` property exposes a typed sample bound to the Bridge process instance, generation and telemetry sequence. Individual invalid fields remain unknown; a stale sample or sample without valid coordinates is not exposed.

This is an observation contract only. It does not provide airport METAR, RVR, cloud base, runway occupancy or traffic separation, and it does not create `WeatherOperationalStatus.WithinLimits`. In particular, MSFS documents `AMBIENT VISIBILITY` as particle visibility, not a substitute for meteorological visibility/RVR. Airport-specific weather evidence and operating-limit policy remain outstanding.

## R01.10 · SimConnect nearby-aircraft observation

The live Bridge uses SimConnect_RequestDataOnSimObjectType with SIMCONNECT_SIMOBJECT_TYPE_AIRCRAFT and a 100 km radius. The request response's dwentrynumber and dwoutof fields define the 1-based position and total count of the returned object set. The Bridge limits a batch to 256 objects and validates the fixed data-definition layout before parsing each row.

Each trafficTarget contains process-local object ID, a process-local stable `trafficToken`, request/generation/base-telemetry provenance, entry index, callsign/airline/flight number/title, position, altitude, ground speed, vertical speed, heading, AGL and on-ground state. The Bridge assigns the token from object ID plus callsign/airline/flight-number/title continuity; a complete traffic enumeration retires absent tokens, incomplete enumerations do not, and flight/model changes reset the registry. Tokens are never reused after retirement/reset within the Bridge process and do not survive a process restart. The Host requires a positive token unique within each batch. A following trafficSnapshot reports expected, received, valid target, user-aircraft, invalid and duplicate counts, enumeration completeness, truncation and protocol-error flags.

LiveAirportBridgeHost.LatestTraffic exposes the typed snapshot. The Host independently validates row bounds, duplicate IDs/indices, request/generation binding, counters and receipt-time freshness. IsComplete is true only if both Bridge and Host completeness checks pass. Incomplete rows remain diagnostic/display observations only and cannot be used as traffic-separation evidence. A no-response batch has ExpectedCount = null and means unknown, not zero traffic.

This is raw aircraft-object telemetry only. It does not yet derive separation, runway occupancy, conflict state or a positive operational-clearance evidence snapshot. The first implementation does not claim all multiplayer providers, helicopters, ground traffic or external flight data are covered. Native official-SDK Windows compilation and live MSFS validation remain outstanding.

## R01.10 · Deterministic traffic conflict projection

TrafficSeparationEvaluator.Evaluate(userTelemetry, trafficSnapshot, policy) returns a TrafficSeparationAssessment. The evaluator requires an explicit TrafficSeparationPolicy containing the required coverage radius, airborne horizontal/vertical thresholds, ground horizontal threshold, prediction horizon, maximum snapshot/sample ages, maximum time alignment and minimum speed for requiring a track vector. No default minima are supplied.

Before evaluating pairs, it verifies:
- the user telemetry and traffic snapshot share the same Bridge process instance and flight generation;
- the user telemetry sequence is at or after the snapshot's base telemetry sequence and remains within the allowed sequence window;
- the traffic enumeration is complete, untruncated, non-protocol-error, has exactly one user-aircraft row, consistent counters and the expected number of target rows;
- each target has a unique object ID and enumeration entry, valid position/altitude/speed/vertical rate, a valid sample time and a fresh sample;
- user and target samples can be aligned to the current assessment instant;
- the observed radius covers the maximum validated relative closing distance over the configured horizon plus the assessment age and horizontal threshold.

The evaluator projects every sample to the current assessment instant using a great-circle range/bearing calculation, then a local tangent-plane position with constant true ground track, ground speed and vertical rate. It evaluates every aircraft pair. A projected airborne conflict exists only when the time interval inside the horizontal threshold overlaps the time interval inside the vertical threshold. A ground-ground pair uses its separately configured horizontal threshold.

The projection result uses TrafficProjectionStatus.Unknown, NoConflictWithinProjection or ConflictPredicted. This type is intentionally distinct from the operational TrafficSeparationStatus; the evaluator is not wired to IOperationalClearanceEvidenceProvider and cannot itself produce a positive clearance. The projection assumes constant ground track and vertical rate over the configured horizon and covers only the supplied complete SimConnect aircraft-object enumeration. It does not claim external multiplayer-provider coverage or certify regulatory separation.

The test policy's numeric values are synthetic regression inputs only. No project-wide or regulatory separation minima have been approved. Production policy, runway occupancy, airport-local weather evidence, official SDK native build and live MSFS validation remain open.

## R01.10 · Runway occupancy observation

RunwayOccupancyEvaluator.Evaluate(facilityReceiver, currentEvidence, userTelemetry, trafficSnapshot, requestedRunway, policy) returns a RunwayOccupancyAssessment. It requires a LiveAirportFacilityReceiver previously created through TryBind using the reviewed airport mapping/scenery ledger, and calls Current(currentEvidence) again before consuming its published batch. A missing, stale, revoked or mismatched evidence binding returns Unknown.

RunwayOccupancyPolicy is explicit and has no production defaults. It supplies maximum traffic/user/sample ages, maximum sample-time alignment, an aircraft reference-point geometry margin and a low-aircraft AGL threshold. Invalid policy values return Unknown.

The evaluator validates:
- exact airport/process/generation binding between facility receiver, user telemetry and traffic snapshot;
- fresh user telemetry and a complete, non-truncated, non-protocol-error traffic enumeration with exactly one user-aircraft row and consistent counts;
- target object IDs and entry numbers are unique, sample positions/AGL and sample times are valid, and every sample is fresh;
- the airport root's runway count equals the complete set of unique runway rows;
- runway center, heading, length, width, both runway-end identifiers/designators and operational flags are in range;
- the requested runway designation matches exactly one primary or secondary runway end;
- the entire runway rectangle plus explicit margin fits within the traffic observation radius around the user aircraft.

The runway rectangle uses the facility center coordinate, true heading, length and width. Aircraft points are projected with great-circle range/bearing into along-runway and cross-runway coordinates. The user aircraft and nearby targets are both checked. An on-ground aircraft within the rectangle returns AircraftOnRunway; an airborne aircraft at or below the configured low-AGL threshold returns LowAircraftWithinRunwayFootprint; otherwise the result is NoSurfaceOrLowAircraftDetectedWithinObservedSet.

The result uses RunwayObservationStatus, intentionally distinct from operational RunwayOccupancyStatus. In particular, NoSurfaceOrLowAircraftDetectedWithinObservedSet is not proof of runway clearance and cannot populate OperationalClearanceEvidenceSnapshot.RunwayOccupancy = Clear. The evaluator only covers the complete supplied SimConnect aircraft-object set; it does not establish ground-vehicle or external multiplayer-provider coverage. It is not wired to IOperationalClearanceEvidenceProvider.

The numeric values used in tests are synthetic regression fixtures, not approved operational policy. Native official-SDK Windows compilation, live MSFS sampling, broader traffic-provider coverage and production evidence-provider integration remain open.

## R01.10 · Airport-local ambient weather observation

AirportAmbientWeatherEvaluator.Evaluate(facilityReceiver, currentEvidence, userTelemetry, weatherSample, policy) returns an AirportAmbientWeatherAssessment. It consumes a LiveAirportFacilityReceiver bound through the reviewed airport/scenery evidence path and rechecks Current(currentEvidence) before using the airport reference coordinate.

AirportAmbientWeatherPolicy explicitly supplies maximum weather age, maximum user-telemetry age, maximum sample-to-user distance, maximum distance from the airport reference coordinate and maximum user AGL. It has no production defaults. Invalid policy values return Unknown.

The evaluator requires:
- current airport evidence and a complete airport root row with matching ICAO/region and valid coordinates;
- same Bridge process instance and flight generation for facility evidence, telemetry and weather;
- exact weather/telemetry sequence equality;
- fresh weather and telemetry with aligned Bridge elapsed time, including a cross-check between weatherAgeSeconds and weatherObservedElapsedSeconds;
- user aircraft on the ground and below the explicit AGL limit;
- weather sample position close to the user aircraft and within the configured airport-reference radius;
- at least one valid ambient weather field, with each supplied value in range.

The result uses AirportAmbientWeatherStatus.LocalAmbientSampleAvailable or Unknown. It returns the raw BridgeWeatherObservation and sample distances for diagnostics. It does not calculate weather minima and does not create WeatherOperationalStatus.WithinLimits.

MSFS 2024's ambient weather SimVars are calculated at the user aircraft position. The legacy SimConnect weather station/interpolated-observation functions are marked deprecated in the 2024 API. AMBIENT VISIBILITY is particle visibility only, not meteorological visibility or RVR. The observation therefore cannot be treated as airport METAR, RVR, cloud base or certified surface weather. A remote or airborne sample remains Unknown.

## R01.10 · METAR/SPECI report parser

MetarReportParser.Parse(rawReport) returns MetarReportParseResult. It accepts METAR/SPECI reports with an explicit report-type prefix, and provider raw reports beginning with a four-character station identifier. It validates the station identifier and DDHHMMZ group before producing a MetarObservation.

The parser extracts:
- wind direction, speed, gust and variable direction; KT, MPS and KMH are normalized to knots;
- prevailing visibility in metres or statute miles, preserving Exact/AtLeast/LessThan qualifiers;
- runway visual range by a valid runway designator (01–36 with optional L/C/R), preserving metre/feet units, minimum/maximum values, qualifiers and optional U/D/N trend in ICAO appended-suffix form or U.S. slash-suffix form; invalid runway numbers/designators remain unparsed;
- present-weather codes, cloud layers, vertical visibility, lowest BKN/OVC/VV ceiling, temperature/dew point and QNH/altimeter setting;
- AUTO/COR modifiers and RMK remarks.

Unrecognized groups remain in UnparsedTokens. Missing fields remain null. Invalid statute-mile fractions (zero, improper, zero-denominator or overflowing values) are not accepted as visibility and remain unparsed. CAVOK combined with a separate prevailing-visibility or RVR group is rejected regardless of token order; its existing conflicts with separate present-weather or cloud groups are also rejected. A report with an invalid header, invalid station/time group, NIL marker or contradictory CAVOK groups fails parsing. DDHHMMZ is preserved as day/hour/minute only; the parser does not guess month/year or freshness.

This parser is source-independent. It does not call Coherent APIs, retrieve METAR data, fetch external weather or produce WeatherOperationalStatus.WithinLimits. The simulator Coherent call index lists GET_METAR_BY_IDENT and GET_METAR_BY_LATLON, but its listener documentation is Work In Progress; provider integration remains a separate, runtime-verified task.

## R01.10 · METAR UTC timestamp resolution and freshness

MetarReportTimestampResolver.Resolve(observation, now) resolves the METAR DDHHMMZ day/hour/minute group to the nearest valid UTC calendar occurrence in the previous, current or next month. It validates the day/time fields, handles month rollover and leap days, converts the supplied clock to UTC, rejects future observations and reports ambiguous or unresolvable calendar groups without guessing.

MetarReportFreshnessEvaluator.Evaluate(observation, now, policy) applies an explicit MetarFreshnessPolicy.MaximumAge. The policy has no production default; non-positive or excessively large limits are invalid. The exact maximum age is accepted; reports older than the configured limit are Stale. Future reports, invalid date groups and invalid policies remain distinct statuses.

The resolver only has DDHHMMZ, not a year/month. Its bounded adjacent-month rule is deterministic but cannot establish source authenticity or infer a missing publication timestamp. The evaluator does not fetch METAR data and does not produce WeatherOperationalStatus.WithinLimits.

## R01.10 · Exact runway-specific METAR RVR qualification

MetarRunwayVisualRangeEvaluator.Evaluate(rawReport, expectedAirportIdent, requestedRunway, now, freshnessPolicy) returns an observation-only assessment. It requires a canonical uppercase four-character airport identifier, a valid 01–36 runway designator with optional L/C/R, a syntactically valid report whose station exactly matches the expected airport identifier, and an explicit freshness policy. It selects exactly one RVR group for the requested runway. Missing or duplicate same-runway groups, stale/future/invalid report times, airport mismatch, invalid inputs or invalid policy return Unknown without an RVR observation.

An available result proves only that the supplied report contains one fresh syntactically valid RVR group for the requested runway designator. It does not prove the report sender/source is authentic, that the runway exists in the airport's reviewed facility data, or that RVR/weather satisfies any operating minima. It does not produce WeatherOperationalStatus.WithinLimits and is not connected to the clearance gate.

## R01.10 · Reviewed airport-facility binding for METAR RVR

MetarRunwayFacilityEvidenceEvaluator.Evaluate(receiver, currentEvidence, rawReport, requestedRunway, now, freshnessPolicy) first requires the current LiveAirportFacilityReceiver batch still be available under the same out-of-band LiveAirportEvidence binding. It validates the complete airport runway list and maps the requested METAR runway designator to exactly one physical runway record. Only then does it call MetarRunwayVisualRangeEvaluator for the facility's ICAO identifier and return the RVR observation.

A missing/stale/withdrawn facility batch, incomplete runway rows, nonexistent or ambiguous runway identity, airport-station mismatch, missing/duplicate RVR group, stale/future report or invalid policy returns Unknown with no RVR observation. The receiver's verified mapping/scene/process/generation checks remain authoritative; this evaluator does not replace them.

An available result proves only a fresh, exact RVR observation tied to one runway end in the currently reviewed facility batch. It still does not prove METAR sender/source authenticity, runway operational availability, or compliance with operating minima. It does not produce WeatherOperationalStatus.WithinLimits and is not connected to the clearance gate.


## R01.10 · Coherent METAR panel-to-Host transport (first implementation)

The panel result adapter publishes a versioned JSON envelope using the documented MSFS 2024 JavaScript CommBus API:

- Event name: `ChineseAiAtc.Metar.Result.v1`
- Fields: `schemaVersion=1`, `messageType=metarReport`, `requestId` (GUID), `airportIdent` (four uppercase alphanumeric characters), and `rawReport` (printable ASCII).
- Raw report limit: 512 characters; complete JSON payload limit: 1024 bytes.
- Panel sends are serialized. The native Bridge subscribes with `SimConnect_SubscribeToCommBusEvent` and accepts only a single CommBus packet. Multi-packet events are rejected because the SDK packet metadata does not provide a cross-sender message correlation token; joining interleaved fragments could corrupt reports.
- Before reading CommBus event fields, the Bridge verifies that the received byte count reaches the SDK-defined `rgData` offset. It then locates the NUL terminator only within the received packet length; truncated headers, missing terminators, empty payloads and oversized payloads are rejected.
- The Bridge forwards the JSON envelope to the Windows Host as a `coherentMetar` line. The Host validates the exact outer line shape (`type`, `source`, `payload`) and exact inner payload schema, rejects duplicate/unknown properties at both layers, validates the GUID and airport identifier, parses the raw METAR and requires its station identifier to equal `airportIdent`. Duplicate request IDs are ignored within the bounded per-process replay window.

The `GET_METAR_BY_IDENT` listener call remains a separately injected provider: the official Coherent listener page is Work In Progress and does not publish a stable parameter or response schema. Do not hardcode a guessed invocation or result field. A provider must be verified in a live MSFS 2024 session before it is connected.

`LatestMetar` is a parsed observation with a Host receipt timestamp, not proof of report freshness, sender authenticity, official weather provenance or operational suitability. The timestamp resolver/freshness evaluator still requires an explicit policy, and this transport does not produce `WeatherOperationalStatus.WithinLimits` or connect to a clearance gate.

## R01.10 · Coherent METAR observation lifecycle

The Host clears its cached `LatestMetar` observation when the Bridge reports stale telemetry and whenever the simulator telemetry generation advances. A cached report therefore cannot silently carry across a flight reload, reposition or simulator-generation reset. This is a conservative cache invalidation rule; it does not authenticate the Coherent sender, prove the provider response schema, or establish weather minima. A new report must arrive through the current Bridge process and pass the existing payload, station-identity and report-freshness checks.

## R01.10 · Coherent METAR provider timeout boundary

The injected Coherent source adapter has a configurable local timeout (default 10 seconds; allowed 1–60 seconds). Provider timeout/rejection is returned to the caller without publishing a METAR envelope. A late provider resolution after timeout is ignored because extraction/publication occur only after the provider promise wins the timeout race. This bounds the caller's wait but does not forcibly cancel an injected provider that ignores cancellation; the adapter does not claim to know the WIP SDK listener's cancellation semantics or response schema.


## Live Bridge process supervision (R01.10)

- `ILiveAirportBridgeSession` exposes one Bridge child lifetime, its unique `ProcessInstance`, completion task and latest telemetry/weather/traffic/METAR observations.
- `LiveAirportBridgeHost` implements this session contract.
- `LiveAirportBridgeSupervisor` accepts a factory that must create a fresh Host/session for every attempt. It supervises only one child at a time and restarts after an unexpected child exit or startup exception using delays of 1, 2, 5, 10, 30 and then 60 seconds repeatedly.
- Before every retry, the old session is removed from `CurrentSession` and disposed. The supervisor exposes no prior-session snapshots during the reconnect gap; a new Host receives a new process-instance ID and its own sequence/generation scope.
- Disposing the supervisor cancels the retry loop and disposes only the owned Bridge session. It never terminates MSFS.
- `State=Running` means a child session exists; it is not proof that SimConnect has acknowledged `OPEN`. Consumers must continue to require fresh Bridge connection and telemetry evidence.
- This is process-level restart orchestration and offline-tested lifecycle behavior. It does not prove live MSFS reconnection, CommBus delivery or Coherent provider compatibility. The desktop Host must supply the factory and current approved scene when integrating this service.


## 2026-12-18 · MOD-01 / R01.10 · 许可审核异步等待与取消
OperationalClearanceGate 增加独立的 evidenceLookupTimeout，默认 5 秒，可配置 1 毫秒至 1 分钟。超时拒绝本次审核，沿用 EvidenceProviderFailure，不发许可、不复用迟到快照。调用方取消优先，AtcSession 记录取消事件。后续申请重新取证。证据新鲜度仍单独核对。
提供器应迅速返回 Task，响应传入的关联令牌并自行清理资源。WaitAsync 终止对未完成 Task 的等待，无法强制终止同步阻塞或不合作的后台工作。用户取消通过原始令牌抛出 OperationCanceledException。未改日志格式。

## R01.10 · 遥测中断后的观测有效期

`LiveAirportBridgeHost` 在读取观测、接收交通和 METAR、处理下一条有效遥测时检查自机遥测。收到 `telemetry_stale`、距上次有效遥测已达 6 秒或飞行代次更新时，清除旧遥测、环境天气、交通、未完成交通批次及 METAR。暂停期间连接可保持打开。恢复仍须满足原进程序号递增和代次不回退的条件。

- 交通目标行和摘要的 `baseTelemetrySequence` 均须落在当前连续遥测区间，且距最新序号不超过 10。恢复前的序号即使代次相同也不再有效。
- 缺少新鲜遥测时不发布 METAR。此时收到并校验通过的消息 ID 仍进入原有的 128 项进程内去重窗口。恢复后首次到达的未知 ID 无法证明请求发起时间，仍须独立核验来源、报告时效与运行条件。

## 2026-12-18 · MOD-01 / R01.10 · 诊断观测同次读取

Bridge 诊断命令每轮在 Host 的同一把锁下读取连接、自机遥测、环境天气、交通和 METAR，按同一时刻检查各自有效期。不再因采集线程碰上暂停、恢复或重载，把不同读取轮次的数据写成一组。观测本身可以有不同采样时间，不证明来源真实性或运行适用性，不进入生产放行。 `CaptureDiagnosticSnapshot()` 仍为只读；SimConnect 保持连接但遥测无效时，不返回附属观测。


## R16.11 · 一键系统诊断 API

- Core `IDiagnosticsService.Run(SystemDiagnosticsOptions)` 由 `SystemDiagnosticsService` 实现：离线检查运行环境、程序版本、数据目录、机场目录、原创频率计划、MSFS 机场映射账本、音频设置、Bridge 安装文件与本地存储；逐项状态为 Passed/Warning/Failed/NotTested/NoPermission，单个文件损坏只影响自身检查。
- `SystemDiagnosticsReport`（schema v1）含脱敏环境/版本、检查汇总、逐项检查、数据文件元数据与校验问题、可用能力、限制与处置建议；不含用户名、机器名、绝对路径、Voice ID 或凭据。
- `SystemDiagnosticsReportExporter` 提供 `ToJson`、`ToMarkdown` 与原子 `Export`；导出拒绝覆盖受保护输入文件，未显式确认时拒绝覆盖已有报告。
- Host.Core `HostDiagnosticsWorkspace` 绑定 Host 默认数据/存储/音频设置位置与用户所选 Bridge 路径；WPF Host 以“一键诊断...”按钮运行并经保存对话框导出。
- Demo CLI：`diagnostics [--data-dir <目录>] [--storage-dir <目录>] [--audio-settings <文件>] [--bridge <ChineseAiAtcBridge.exe>] [--output <报告.json|.md>] [--json|--markdown] [--overwrite]`；无失败退出 0，有失败/无权限退出 2，用法错误 64，导出错误 65。
- 边界：不连接 MSFS、不读取遥测、不识别机模、不启动 Bridge、不访问/调谐真实 COM、不播放音频、不调用 STT/TTS；这些项目记为 NotTested，不改变电脑验证状态。


## R17.04 · Host 航线区调预览 API

- `HostRoutePreviewWorkspace(string dataDirectory)` 读取 `data/frequency-plan.json`；`Load()` 校验并保留正式 `FrequencyPlan`，失败时 `HadLoadWarning=true`、`Plan=null`，`LoadStatus` 给出中文说明。
- `PreviewFiles(string? routePath, string? claimsPath)` 最多读取每个 2 MiB 的严格 UTF-8 JSON 文件，再调用 `Preview`。
- `Preview(string? routeJson, string? claimsJson)` 使用严格 camelCase JSON 反序列化：拒绝未知属性、重复属性和超出深度限制的文档。路线格式遵循 `RoutePlan`；责任席格式为 `{"claims":[{"legIndex":0,"positionId":"ACC-..."}]}`。
- 返回 `HostRoutePreviewResult(IsReady, PlanId, PlanVersion, RouteKey, OriginAirportId, DestinationAirportId, Segments, Handoffs, Issues)`。输入错误码包括 `ROUTE_FILE_REQUIRED`、`CLAIMS_FILE_REQUIRED`、`ROUTE_FILE_READ`、`CLAIMS_FILE_READ`、`ROUTE_JSON_INVALID`、`CLAIMS_JSON_INVALID`；缺失/未知/错误席位及交接问题沿用解析器问题码。
- 解析器失败时 `Segments` 与 `Handoffs` 为空；路线键仅在路线文档成功解析并可用时返回。该 API 不连接 MSFS、不接收遥测、不调谐 COM、不生成许可。
- WPF `RoutePreviewWindow` 由主窗口“航线预览...”和覆盖面板“航线预览...”打开；界面只做离线展示，Windows 桌面人工操作不属于本 API 单元测试范围。
### R17.04 · Host 离线放行/改航状态（开发预览）

- `HostRouteReleaseCoordinator` 在 Host.Core 按会话键持有独立 `RouteReleaseGate`：`ActiveRoute(flightKey)`、`ActivateFiles(flightKey, routePath, catalogPath, expectedSha256)`、`Activate(flightKey, routeJson, catalogJson, expectedSha256)`、`RerouteFiles(flightKey, expectedStamp, activeLegIndex, confirmedFixId, confirmedPositionId, revisedRoutePath, catalogPath, expectedSha256)`、`Reroute(...)`、`CancelReroute(flightKey, expectedStamp)`；返回 `HostRouteReleaseResult(Accepted, Code, Message, Active, Diagnostics)`。
- 路线采用严格 `RoutePlan` JSON；审核包调用 `ReviewedRouteCatalog.Load(ReadOnlyMemory<byte>, expectedSha256, out diagnostic)` 按原始文件字节校验独立 SHA-256（每个输入最大 2 MiB）。成功码为 `ACTIVE`、`REROUTED`、`CANCELLED`；拒绝保留当前快照并返回稳定错误码（如 `ALREADY_ACTIVE`、`ANCHOR_MISMATCH`、`STALE_ACTIVATION`、`PREFIX_MISMATCH`、`ROUTE_JSON_INVALID`、`CATALOG_FILE_REQUIRED`）。
- 协调器只表示离线放行状态：不连接 COM、MSFS 或 `AtcSession`，不生成 ATC 许可、复诵或频率转移，不写文件。`RoutePreviewWindow` 的“放行 / 改航”页由 `MainWindow`/`CoverageWindow` 共享；无选中会话时键为 `__preview__`。


## MOD-32 / R15.01 · 离线航班自动记录（Core 基础与 Host 自动采集）

- Core `IFlightRecorder` 由 `FlightRecorder` 实现：按飞行隔离记录状态、阶段、航线、管制、复诵和转频事件；注入 UTC 时钟，维护每架航空器的单调事件序号。每个 `FlightRecordEvent`（schema v1）含飞行 ID、呼号、序号、UTC 时间戳、事件类型和阶段。
- 调用方通过 `FlightRecordEventDraft` 只提供已观测值；缺失字段保持缺失（JSON 中省略），记录器不推断、不补齐。`FlightRecordEventValidator` 严格校验身份、序号、UTC 时间戳、阶段、数值范围、频率与各事件类型的必要观测字段。
- `JsonlFlightRecordStore` 以本地 JSONL 追加持久化（逐行 flush）；写入失败时原始错误上抛，事件不发布、序号不消耗，不产生半条记录或伪事件。
- `FlightRecordRecovery.Load` 重新加载 JSONL：按飞行+序号去重（保留首次）、明确报告序号缺口与损坏/无效行，不伪造缺失事件；`FlightRecorder.Restore` 可在恢复后继续记录。
- `HostCrewEventRecorder` 增加 `FlightStarted`/`FlightEnded` 生命周期与自动记录方法：`RecordStatusObserved`、`RecordPhaseChanged`、`RecordRouteObserved`、`RecordControllerEvent`、`RecordReadbackEvent`、`RecordFrequencyChanged`。每个方法校验活动飞行 ID；航向 360 归一为 0；写入失败返回 null 并保留 `LastError`，不补造事件。
- Host 主窗口在用户启动记录后从 Bridge 遥测（状态约 1 秒节流）、工作区阶段/航线事件、已处理消息（管制回复与席位变化）及 `ReadbackWindow.Verify`（复诵结果）调用上述方法。`HostSessionWorkspace.GetLatestCompletedHandoff(string aircraftKey)` 只返回最近一次已完成交接记录，用于附带已观测的频率/电台；不做频率推断。
- 边界：本轮完成 R15.01 的离线 Core 格式与 Host 自动采集（状态、阶段、航线、管制、复诵、席位/频率变化）。不接真实 COM 调谐、MSFS/Bridge 真实飞行、回放、着陆分析或云备份；记录失败不阻断基础管制，但不宣称磁盘满缺口已在界面呈现。R15.01 置 ☑️（离线范围），MOD-32 因 R15.08 可选云备份保持 🔄。

## MOD-01 / V01 · AI 候选意图接入边界

- `IAiIntentCandidateProvider` 提供 `string ProviderId { get; }` 与 `Task<AiIntentCandidate?> TryGetCandidateAsync(AiIntentCandidateContext, CancellationToken = default)`。实现只能返回候选；接口不授予签发许可、写频率或改变会话状态的权限。
- `AiIntentCandidateContext` 包含原始通话、当前会话呼号、活动席位、飞行阶段和通话语言；`AiIntentCandidate` 可提议呼号、意图、高度、速度、航向、跑道、航路和置信度。候选字段是审核元数据，不会覆盖确定性解析结果。
- `AiIntentCandidateGate.Evaluate(request, candidate, providerId)` 对候选做确定性安全检查，返回 `AiIntentCandidateEvaluation`；`Apply` 仅在 Accepted 时把意图和置信度写入副本。默认门槛 0.8，默认供应商超时 3 秒，最大 30 秒。已知意图或存在不可信字段时返回不调用/拒绝，不调用供应商。
- `AtcSession.ProcessPilotMessageWithAiCandidateAsync(message, provider, providerTimeout?, cancellationToken?)` 返回 `AiIntentCandidateProcessingResult(Evaluation, EffectiveRequest, Response)`。供应商异常转 `ProviderFailed`，超时转 `ProviderTimedOut`，调用方取消继续传播；失败回退确定性请求。
- 咨询供应商时记录 `AtcSessionEventType.AiIntentCandidateEvaluated`，其 `AiIntentCandidateEvaluation` 包含有界 ProviderId、状态、提议/最终意图和提议置信度；事件日志 schema v3，字段可选，旧日志兼容。`AtcSessionEventJournalFileStore` 拒绝结构非法的 AI 审核事件及其他事件夹带评估。
- `AtcSessionManager.ProcessPilotMessageWithAiCandidateAsync(...)` / `ProcessPilotMessageByCallsignWithAiCandidateAsync(...)`：在管理器消息门内解析目标，释放门调用供应商，再回门内校验并处理会话；呼号歧义、路由失败或目标不可用不调用供应商。`AtcPilotMessageRoutingResult` 增加可选 AI 评估。
- Host.Core `HostSessionWorkspace.SendPilotMessageByAircraftKeyWithAiCandidateAsync(...)` 与 `SendPilotMessageByCallsignWithAiCandidateAsync(...)` 包装管理器异步路径并在完成后刷新。`DemoAiIntentCandidateProvider`（`ProviderId=offline-demo`）只识别“挪一下/移个位/move over”并提议“申请滑行”，置信度 0.9；不是真实模型。
- WPF 主窗口提供“AI 候选（离线演示）”复选框和候选状态显示；勾选后仅在确定性意图未识别时调用演示供应商，显示供应商、状态、提议意图和最终意图；异步发送期间禁用发送按钮。未勾选时保持原同步确定性路径。
- 当前没有真实 AI 模型、语音适配器、STT/TTS、COM、MSFS 或云端调用；这是 V01 的离线 Core 边界和 Host 演示入口，不是完整 AI 候选对话功能。未连接 MSFS、COM、自动转频或许可签发。
## R14.02/R14.03 · ATIS 信息版本与中英文文本（离线 Core）

`AtisInformationManager` 管理单个机场的 ATIS 信息版次，输入为调用方提供的 `AtisSnapshot`（机场、气象、跑道/运行信息、观测与有效时间）；不连接 MSFS、网络或天气服务，不接真实播报/TTS，不使用真实机场 ATIS 频率或真实 ATIS 文本，模板为项目原创模拟内容。不改变会话、席位、COM、许可或飞行阶段状态。

- 情报代码规则：版次序号从 1 单调递增、永不跳号，代码为序号映射到 A–Z 循环（1=A … 26=Z，27=A），序号区分复用的字母，全部版次保留在 `History` 可追溯。
- 同一有效内容重复采样不换代码（内容哈希判定，含四舍五入后的规范值）；只有有效内容变化才推进下一版。上一版已过期后同内容重新采样按新版次发布并推进代码。有效期不同但内容相同不静默延长原版次有效期。
- 中文 `TextZh` 与英文 `TextEn` 始终属于同一版次、同一代码。
- 缺测、单位冲突（双单位换算不一致）、越界/矛盾字段、未知或未核实跑道均显式标为暂无数据/不可用/未知并记录 `AtisIssue`，不编造、不静默择一。跑道须格式合法且在调用方提供的已知跑道清单内才播报为确定跑道。
- 已过期或尚未生效的快照被拒绝，不进入有效播报状态、不推进代码；`GetBroadcastable(now)` 只在有效期内返回当前版。时间源可注入（构造器时钟或 `Sample` 的 `now` 参数）。
- 内容哈希按带长度前缀的字段和显式空值标记编码，字段中的分隔符或字面量“-”不会造成不同内容同哈希。
- 不做 R14.04 自动/手动/语音播放、实时天气接入、Host 界面与云端服务；R14.04 仍未实现，MOD-30 继续 🔄。

## MOD-32 / R15.08 · 本地记录检索、导出与保留（本地部分）

- Core `FlightRecordArchive` 基于 R15.01 JSONL 格式提供本地检索：按飞行 ID、呼号、UTC 时间范围 [FromUtc, ToUtc)、事件类型和阶段筛选，结果按时间/飞行/序号稳定排序，不修改源日志；损坏、半行、缺失目录与重复记录以问题列表报告，不误读为有效观测、不悄悄丢弃。
- `ExportFlight` 导出单次飞行完整记录（JSON 文档，schema v1），保持事件顺序并保留缺口与重复/问题信息，缺测不补成正常事件；`LoadExport` 可读回校验。导出原子写入，默认拒绝覆盖且不能覆盖源日志；飞行不存在时不写文件。
- `ApplyRetention` 按注入的保留策略（最多文件数、最大年龄、总字节上限）清理顶层 JSONL，边界为恰好到期保留；正在写入的活动文件永不删除或改动；删除失败保留原文件并在结果中报告。目录、时钟与策略均可注入。
- 导出目标不能位于源记录目录内，也不能覆盖源日志；导出文档默认拒绝覆盖已有目标。
- 边界：仅本地部分，不接云备份、Host 界面、MSFS、COM 或真实飞行数据；R15.02 副驾驶/客舱事件接口后续另行加入（见下节），云备份仍未实现，R15.08 继续 🔄。

## MOD-29 / R14.01 · 模拟器气象输入适配（离线）

- `StructuredWeatherObservation` 含 `Kind`（`LocalAmbient`、`InstrumentSetting`、`AirportObservation`）、`Status`（`Available`、`PartiallyMissing`、`Expired`、`RemoteLocation`、`Unavailable`、`Unverified`）、来源、观测时间、采样范围/位置、机场 ID/距离、机场 QNH、本机环境气压、仪表气压设定、风/阵风/能见度/温度/露点/云层/天气现象/降水及问题列表。单位由字段名固定，QNH 只允许机场观测；缺失保持 null。
- `SimulatorWeatherInputPolicy(TimeSpan MaximumAge, double MaximumAirportDistanceMeters)` 默认 30 分钟、10 公里；`IsValid` 限制策略范围。
- `SimulatorWeatherInputAdapter.FromBridgeAmbient(BridgeWeatherObservation?, receivedAt, now, source, policy?, airportLatitude?, airportLongitude?, airportId?)`：将调用方已取得的桥接环境样本转为观测，观测时间 = 接收时间 - 样本年龄；本机气压表示仪表设定，环境气压表示局部大气压，均不写成机场 QNH；露点/云况保持缺测。
- `SimulatorWeatherInputAdapter.FromAirportMetar(MetarObservation?, observedAt, now, source, expectedAirportId?, policy?)`：转换已解析 METAR；站点与期望机场不符时为 `RemoteLocation` 且 QNH 不可用；过期/无来源/未来时间/无效策略不静默升级。
- `SimulatorWeatherInputAdapter.ToAtisWeatherInput(StructuredWeatherObservation)` 返回 `WeatherAtisInputResult(Weather, Issues)`；只接受可用/部分缺失的观测；本机环境只贡献风、能见度、温度等，不贡献 QNH、露点或云况；`InstrumentSetting` 被拒绝。
- 不连接 MSFS/COM/网络/天气服务，不猜测跑道，不调用 TTS。

## MOD-32 / R15.02 · 副驾驶与客舱事件时间戳（离线）

- `FlightRecordEventType` 追加 `CopilotEvent`、`CabinEvent`；`FlightRecordActorRole`（含 `PilotFlying`、`PilotMonitoring`、`Copilot`、`Captain`、`CabinCrew` 等）和 `FlightRecordEventSource`（手动、检查单、客舱内话、广播、系统、导入等）为新增枚举。
- `FlightRecordEventDraft` / `FlightRecordEvent` 增加可选 `ActorRole`、`EventSource`、`CrewEventCode`、`EventText`；旧记录缺这些字段仍加载为 null。新增事件类型要求明确的副驾驶/监控飞行员或客舱角色、非 Unknown 来源，且事件代码或文本至少一项有值。
- `FlightRecordCrewEvents.Copilot(...)` / `Cabin(...)` 生成草稿；`RecordCopilotEvent(...)` / `RecordCabinEvent(...)` 扩展 `IFlightRecorder` 记录并返回事件。复用飞行级单调序号和注入 UTC 时钟；非法时钟或缺失字段被拒绝，不补造时间戳。
- Core 事件/时间戳部分不含 Host、真实机组语音、MSFS/COM、云端或回放。
- Host 侧新增 `HostCrewEventRecorder`（`Begin(flightId, callsign)`、`End()`、`RecordCopilotChecklist(...)`、`RecordCabinBroadcast(...)`、`IsRecordingFlight(...)`、`Snapshot()`、`UpdateSettings(...)`）与 `HostCrewEventSettingsStore`（`Load()`/`Save()`，默认 `crew-event-settings.json`，未知字段拒绝）；`HostCrewEventSettings` 分别控制是否记录副驾驶检查单事件和客舱广播事件。
- WPF `CrewEventRecordingWindow` 提供启停、开关和事件列表；`HostCabinAnnouncementWorkspace` 在已接受广播的开始事件中回调，`CopilotChecklistWindow` 在读项/确认时回调。仍不接真实语音、MSFS/COM 或云端。

## MOD-34 / R15.05–R15.07 · 离线着陆分析 API

- `LandingAnalysisService.Analyze(LandingAnalysisRequest)` 返回 `LandingAnalysisReport`。请求包含飞行/呼号/机型/机场/跑道、可选 `LandingRunwayGeometry`、可选 `StructuredWeatherObservation`、`IReadOnlyList<LandingAnalysisSample>`、`LandingAnalysisPolicy` 和可选 `LandingScoringRuleSet`。
- `LandingAnalysisSample` 包含 UTC 时间、阶段、`IsOnGround`、高度、离地高度、V/S、地速、俯仰/滚转、经纬度、起落架/襟翼/扰流板状态。分析器按 UTC 升序排序；每次 airborne→on-ground 转换需有正时间间隔且不超过 `MaximumTransitionGapSeconds`（默认 5 秒）。`GoAround` 阶段每次单独报告；接地后 `BounceWindowSeconds`（默认 8 秒）内再次接地且无复飞为 `Bounce`，超过窗口为 `SubsequentLanding`。
- `LandingTouchdownReport` 保留 `PreviousAirborneSample`、`TouchdownSample`、`EvidenceGapSeconds`、`GoAroundAfterTouchdown`，并给出 `LandingMetricReport` 列表。指标 `LandingMetricKind` 为 V/S、地速、俯仰、滚转、接地经纬度、跑道纵向距离、中线偏差、起落架、襟翼、扰流板；`LandingMetricAvailability`/`LandingMetricMissingReason` 区分可用、未观测、非法值及跑道几何不可用/非法/不匹配。中线偏差用局部等距圆柱投影相对跑道中心线计算，正值在进近方向右侧。
- `LandingAnalysisPolicy` 有默认 5 秒转换上限和 8 秒弹跳窗口，并校验上限范围；`LandingRunwayGeometry` 必须含机场、跑道、阈值经纬度、真航向、长度和宽度，全部有效才计算坐标指标。
- `LandingScoringRuleSet` 必须声明 `RuleSetId`、`RuleVersion`、`AircraftType`、`RunwayDesignator` 和带非空 `EvidenceReference`、合法阈值/单位的 `LandingScoringRule`。引擎不内置通用机型限值；异机/异跑道、空证据、空规则、非法范围或单位时 `LandingScoringStatus.Unavailable`，无规则时只返回指标和问题。
- 评分按 `Safety`、`Trajectory`、`Touchdown` 分层，层 `Score = PassedRules / (PassedRules + FailedRules)`，`OverallScore` 取最低层；必需指标缺测时状态 `Incomplete`；`Passed` 仅在所有必需规则通过时为 true，安全层失败另标 `SafetyFailed`。
- 气象上下文只接受匹配机场且 `IsUsableForAtis` 的 `AirportObservation`；QNH 只取机场观测的 `QnhHectopascals`，不把本机环境或仪表气压当作机场 QNH。不可用、缺测、非机场观测或机场不匹配时 `LandingWeatherContext.Usable=false`，保持 `Observation` 并给出原因。
- 不读取 FlightRecorder、回放、MSFS、COM、Host 或云；不签发许可、不改变飞行状态、不补造缺失观测或跑道几何。

## R06.02 · Host 手动计划草稿窗口

- `HostManualAirportChoice` 暴露 `Id`、`AirportName`、`ProvinceOrMunicipality`、`SimulatorAirportIdent` 和用于下拉展示的 `DisplayName`。
- `HostManualRouteWorkspace` 加载 `data/airport-catalog.json`，通过 `AirportCatalogJson.Deserialize` 和 `AirportCatalogValidator` 校验后提供 270 个机场选择。公开 `Catalog`、`Airports`、`LoadStatus`、`HadLoadWarning`、`CurrentRevision`、`CurrentDraft`、`HasDraft`。
- `CreateInitialDraft(originId, destinationId, navigationVersion, tokenText)` 创建新的未解析草稿；`SplitTokens` 只按空白拆分输入并保留 `via:XXX` 片段；`PreviewEdit(...)` 调用 `ManualRouteDraftEditor` 返回整版差异审阅；`Commit(review)` 仅在审阅签名仍匹配当前草稿时替换。非法输入、取消、旧审阅和重复提交均不改变当前草稿。
- `PreviewInsertWaypoint(insertBeforePosition, label, via)`、`PreviewReplaceWaypoint(position, label, via)`、`PreviewRemoveWaypoint(position)`、`PreviewMoveWaypoint(fromPosition, toPosition)` 在当前已提交草稿上生成航点级修改的整版差异审阅；位置范围为已提交航点或 `[1, Count+1]` 的插入点，首航点不允许入向航路，空标签由 `ArgumentException` 拒绝，旧基线返回 `null`，原草稿不变。
- `HostManualRouteWindow`（WPF）提供机场下拉、导航版本与 token 输入、新草稿/预览/替换/恢复操作，并在覆盖已有草稿或提交审阅前确认；另有航点级编辑区（位置、标签、入向航路、插入/替换/删除/上移/下移），每次操作先看整版差异再明确确认。窗口状态只在内存中；关闭窗口丢弃草稿，不写飞行计划文件。
- 不解析导航数据库、不推断真实航路、不激活计划、不连接 MSFS/Bridge/COM/云；不自动生成 B01 路线。

## MOD-29 / R14.05–R14.06 · Host 只读天气观测面板

- `HostWeatherWorkspace.Build(BridgeWeatherObservation? ambient, BridgeMetarObservation? metar, DateTimeOffset now, SimulatorWeatherInputPolicy? policy = null, string source = DefaultSource)` 返回 `HostWeatherSnapshot`。`HostWeatherSnapshot` 含本机与机场 `StructuredWeatherObservation`、来源、QNH/跑道提示，以及只读状态文本和 `HasUsableAirportQnh`。
- 本机采样通过 receipt 年龄进入 `SimulatorWeatherInputAdapter.FromBridgeAmbient`；机场 METAR 通过 `MetarReportTimestampResolver.Resolve` 解析观测时间后进入 `FromAirportMetar`。时间无法解析时状态强制为 `Unverified`、`QnhHectopascals = null`，并追加 `OBSERVATION_TIME_UNRESOLVED` 问题。
- `HostWeatherWorkspace.StatusText` 将 `WeatherObservationStatus` 映射为中文状态；面板始终显示 QNH/跑道提示。QNH 只来自可用或部分缺测的机场观测；本机气压/气压表设定不填机场 QNH。
- WPF `WeatherWindow` 接收 `LiveAirportBridgeSupervisor?`，每秒读取 `LatestWeather`/`LatestMetar` 只读刷新；不写设备、不访问 MSFS/COM/网络、不调 TTS、不推断跑道。Bridge 未连接或读取异常时显示不可用，不使用替代观测。


## MOD-32 / R15.08 · Host 航班记录归档窗口

- `HostFlightRecordWorkspace` 包装 `FlightRecordArchive`，公开 `DirectoryPath`、`Archive`、`Search(FlightRecordQuery)`、`ExportFlight(flightId, destinationPath, overwrite = false)` 和 `ApplyRetention(FlightRecordRetentionPolicy, activeFilePath = null)`。`DefaultDirectory` 为 `%LOCALAPPDATA%\ChineseAiAtcPro\flights`；构造时验证并规范化路径。
- `FlightRecordWindow`（WPF）提供航班 ID、呼号、事件类型筛选；事件页签显示时间/序号/航班/呼号/类型/阶段/高度/地速/内容摘要；问题页签显示 `FlightRecordFileIssue`；可按所选航班导出 JSON。保留规则支持 `MaxFiles`、`MaxAge`、`MaxTotalBytes` 中至少一项，执行前二次确认并报告删除/保留/失败；活动文件路径目前未传入，界面要求用户确认没有活动录制。
- `FlightRecordEventTypeLabelConverter` 与 `AtcLabels.FlightEventType` 显示事件类型中文标签；`AtcDisplayConverters` 复用已有 `FlightPhaseLabelConverter` 和 `StationLabelConverter`。
- 不连接 MSFS、Bridge、COM、云或录制器；不生成、补写、排序或改写 FlightRecordEvent，源 JSONL 只读，导出文档保留缺口和问题。云备份和真实录制写入未实现。

## MOD-30 / R14.04 · ATIS 离线播放编排

- `AtisPlaybackCoordinator` 包装 `AtisInformationManager` 和 `GlobalAudioManager`，提供 `RequestAutomatic`、`RequestManual`、`RequestFromRecognizedVoice`、`PruneExpired`、`Cancel`、`Fail`、`Complete`。
- `AtisPlaybackRequest` 含稳定 `RequestId`、机场、版次序号/情报代码、语言、逻辑输出角色/通道、触发类型、请求和过期时间；结果为 `AtisPlaybackResult`，区分已排队、去重、被新版替换、过期、无版次、正在播放、已取消/完成/失败和不支持等状态。
- 自动请求按版次去重且不重复已完成版本；手动可重播已完成版；新版待播请求替换旧待播请求。ATIS 角色不抢占安全/更高优先级角色，也不抢占正在播放内容；过期待播可被清理。语音入口只接收调用方已经识别好的意图/文本，不做 STT。
- 未接真实 TTS、音频播放器或语音设备；Host 入口见下。播放完成/失败需要调用方或 Host 回调，不能据此宣称实际播放成功。

### Host ATIS 离线播放入口

- `HostAtisSnapshotJson.TryReadFile(string? filePath, out AtisSnapshot? snapshot, out string message)`：读取操作员选择的快照 JSON；文件不存在、空、超过 1 MiB、未知成员、注释、尾逗号或非法 JSON 均失败并给出中文原因；UTF-8 BOM 兼容。只解析，不生成或延长版次。
- `AtisPlaybackWindow(GlobalAudioManager)`（WPF）：载入快照后由 `AtisInformationManager.Sample` 生成或沿用版次，显示机场、序号、情报代码/代码字、状态、有效期、中英文文本与问题；手动/自动按钮分别调用 `HostAtisPlaybackWorkspace.RequestManual(RequestAutomatic)`，显示 Core 请求状态、适配器结果、`ActuallyPlayed` 与审计事件。默认 `NullHostAtisPlaybackAdapter` 不真实播放，界面明确标注。
- `MainWindow` 的“ATIS播报...”按钮打开该窗口并复用共享 `GlobalAudioManager`；不连接 MSFS、COM、网络或云端，不发送许可或改频。

## MOD-33 / R15.03–R15.04 · 只读回放核心

- `FlightPlaybackTimeline(IEnumerable<FlightRecordEvent>)` 与 `FromRecovered(RecoveredFlightRecord)`：验证事件、按 UTC 时间/序号稳定排序，暴露 `FlightId`、`Callsign`、`Events`、`StartUtc`、`EndUtc`、`Duration`、`IsEmpty`、`Breakpoints`。
- `FlightPlaybackPlayer`：`Play`、`Pause`、`Seek`、`SeekToStart`、`SeekToEnd`、`SetSpeed`（0.1–16）、`Advance(TimeSpan)`、`Snapshot()`；`FlightPlaybackFrame` 含当前位置、状态、速度、`IsAtEnd`、已应用事件数、当前事件、重建状态、航迹点、文字消息和事件日志。
- 重建状态覆盖阶段、高度、速度、航向、下降率、经纬度、地面状态、起降机场、航路、下一航点、当前管制席位/频率/电台、最近指令/复诵/机组事件；缺失值保持 null，不做默认填充。
- 序列缺口以 `FlightPlaybackBreakpoint` 列出，`ActiveBreakpoint`/`InBreakpoint` 标明当前回放位置；已应用序列按时间/序号排序。所有操作只读，不发送许可、频率、COM、MSFS、自动驾驶或其他设备指令。
- 未接 Host 回放界面、真实 FlightRecorder 实时流或 MSFS；用于回放核心和确定性测试。

## MOD-33 / R15.03–R15.04 · Host 只读回放

- `HostReplayWorkspace(HostFlightRecordWorkspace)`：`ListFlights()` 返回 `HostReplayFlightSummary`（航班 ID、呼号、事件数、起止 UTC）；`LoadFlight(string flightId)` 返回 `HostReplayLoadResult`（Found、Error、Timeline、Player、Issues）。载入先清空旧时间轴/播放器，缺失航班返回 `Found=false`，损坏行通过 `Issues` 报告，非法事件返回不可回放错误。
- `HostReplayWorkspace` 暴露 `Play`、`Pause`、`Seek`、`SeekToStart`、`SeekToEnd`、`SetSpeed`、`Advance`、`Snapshot` 和 `Timeline`；未载入时调用播放控制抛出 `InvalidOperationException`。它只读取本地归档，不写、不删、不改记录。
- `ReplayWindow(HostFlightRecordWorkspace)` 是 WPF Host 只读界面：选择并载入航班，播放/暂停/回到起点/跳到结尾、倍速列表、回放位置滑块；显示重建状态、航迹图与位置点、文字消息、事件日志、序列断点。XAML 命名控件由 `MainWindow` 的“航班回放...”入口打开；无 MSFS/COM 写入或自动广播。
- `HostReplayWorkspace.Timeline` 是 `FlightPlaybackTimeline`；窗口每 100 ms 推进一次回放时钟，`PositionSlider` 定位使用时间轴起始时间加秒数，所有定位时间以 UTC 处理。


## MOD-38 / R04.10 · 外部真实航班模型与 Host 车道

- `ExternalFlightTarget`（`SourceId`、`TargetKey`、`ObservedAtUtc`、可空 `LatitudeDegrees`/`LongitudeDegrees`、`AltitudeFeet`、`GroundSpeedKnots`、`HeadingDegrees`、`Callsign`、`AircraftType`、`OriginAirportId`、`DestinationAirportId`）表示一个只读外部真实的目标观测。
- `ExternalFlightTrafficSnapshot` 是来源快照（`SourceId`、`SourceLabel`、`ObservedAtUtc`、`Targets`、`IsComplete`、`StatusMessage`）；`IExternalFlightTrafficSource.GetSnapshotAsync(CancellationToken)` 是未来外部服务接入点，当前 Host 未注册实现。
- `FlightTrafficLaneKeys.Simulator(Guid, ulong)` / `ExternalReal(string, string)` 提供 `sim:` / `external:` 前缀的独立显示身份，不用于 ATC 会话键。
- `HostExternalFlightWorkspace` 提供 `View`、`Clear()`、`Apply(snapshot, now, maxObservationAge)` 和预留的 `RefreshAsync(source, now, maxObservationAge, cancellationToken)`。默认 `View` 无目标；不完整、过期、来源不匹配、位置/数值非法或重复的目标不显示；失败时清空。`HostExternalFlightView`/`HostExternalFlightTargetView` 提供状态、来源、观测时间、图例、目标列和计数。
- `ExternalTrafficWindow`（WPF）绑定该视图并显示未接入空态；主窗口“外部航班...”入口打开它。窗口和车道不创建 ATC 会话、不写频率、不接 COM/MSFS 或真实服务。

## R01.01/R01.03 · 英文输出闭包与口语参数识别

- `AtcSession`、`AtcSessionManager`、`RadioHandoffCoordinator`、`FlightPhaseStateMachine`、`SeatPhraseologyLibrary`、`AtcResponseEngine`、`AiIntentCandidateGate` 的确定性状态/诊断路径均支持中文或 English；语言切换只影响后续输出和事件，不改写历史。完整 Host UI 本地化不在本轮范围。
- `AtcIntentParser` 接受中文/英文逐位数字、百/千分组的呼号与飞行参数，接受英文数字词；速度带 `km/h` 单位时换算为节。冲突的已知动作意图进入 `UntrustedFields`，不当作已确认意图。
- `AtcParsedField` 新增 `Intent`；`AtcRequest` 保留识别结果。`HostSessionWorkspace` 新增只读 `LastRecognizedRequest` 与 `LastRecognizedSummary`，主窗口在每次发送后显示最近识别字段；该显示在路由前捕获，但绝不改变路由、许可或会话状态。
- 新测试类：`AtcLanguageClosureTests`、`AtcParameterRecognitionCompletionTests`、`HostRecognizedFieldsTests`。真实 STT/TTS、云模型、MSFS 和完整 UI 本地化仍未接入。

## R01.04 · 多会话飞行阶段 Host 接入

- `AtcSessionManager.TryTransitionFlightPhase(string aircraftKey, FlightPhase expectedCurrentPhase, FlightPhase nextPhase)`：在消息门与状态门内调用单机 `AtcSession` 阶段状态机；调用方必须传入观察到的当前阶段，过期操作返回拒绝；不存在航空器返回 `FlightPhaseTransitionStatus.AircraftNotFound`，不改变任何会话。
- `FlightPhaseTransitionStatus` 新增 `AircraftNotFound`；`HostSessionWorkspace.TransitionFlightPhase(...)` 经管理器执行并刷新 UI 摘要。
- WPF 主窗口“变更阶段”下拉框包含十个已知阶段，“应用阶段”按钮提交所选会话当前的期望阶段；成功后重新选中同一航空器键。操作员是当前阶段来源，未接入 Bridge 自动遥测推断。

## R01.04 · Processed event-ID persistence

- `IAtcProcessedEventStore` (Core.Services): `TryLoad(out IReadOnlyList<AtcProcessedEventRecord>, out string errorCode)` and `TryAppend(AtcProcessedEventRecord, out string errorCode)`.
- `AtcProcessedEventJournalFileStore(string filePath)` (Core.Services): versioned JSONL, caller-selected local path; message hash only; bounded entries with temp-and-move compaction; validates event ID, session ID and 64-hex hash. Constants: `MaxRememberedRecords=4096`, `CompactionThreshold=8192`, `MaxRecordBytes=2048`, `MaxFileBytes=16 MiB`.
- `AtcSessionManager(IAtcProcessedEventStore? processedEventStore = null)` exposes `ProcessedEventPersistenceStatus` (`NotConfigured`/`Healthy`/`Degraded`) and `ProcessedEventPersistenceErrorCode`. Persistence failures do not stop routing; in-memory dedupe remains bounded.
- `AtcProcessedEventRecord` (Models): `EventId`, `SessionId`, `MessageHash`, `RecordedAtUtc`.

## R01.09 · 通话历史日期筛选、保留清理与活动会话保护

- `CallHistoryRetentionPolicy` (Models): `MaxAgeDays`、`MaxSessions`、`MaxTotalBytes`，至少设置一个；`Validate()` 校验范围。
- `CallHistoryRetentionService(string directoryPath, Func<DateTimeOffset>? clock = null)` (Services): `Preview(policy, activeSessionIds?)` 与 `Execute(policy, activeSessionIds?)`。只校验并处理目录内顶层 `.jsonl` 会话文件；活动会话、损坏/不完整、非法命名、未知和链接文件不会删除；`Execute` 报告实际删除/失败/释放字节。
- `CallHistoryRetentionReport`：`IsPreview`、`DirectoryExists`、`Items`、`RetainedCount`、`PlannedDeleteCount`、`DeletedCount`、`SkippedCount`、`FailedCount`、`PlannedBytesFreed`、`BytesFreed`。
- `AtcSessionManager.GetRegisteredSessionIds()` 返回当前注册会话 ID 的只读副本；`HostSessionWorkspace.ActiveSessionIds` 暴露它。`HostHistoryWorkspace.PreviewRetention`/`ExecuteRetention` 封装预演/执行。
- `AtcSessionEventJournalFileStore.SearchCallHistory` 查询支持 `FromUtc`/`ToUtc` 时间范围；`HostHistoryTimeFilter` 将本地日期（结束日期含全天）转换为 UTC 边界。WPF `HistoryWindow` 增加本地日期筛选和“保留清理”页（预览、确认、结果）；主窗口传入活动会话集合。

## 2026-12-24 · MOD-12/14/15 审查整改第一批

- R06.01/R06.03：新增 SimBrief 官方 latest OFP HTTPS 读取适配器，显式用户操作和同意、无密码、固定端点、取消/超时、禁 DTD、有限响应大小；WPF 主窗口按选定会话打开预览。原文航路 token 不充作已解析导航点；非法 AIRAC 明示未知；异步结果会话代次变化时拒绝。仅预览、不激活、不写电台。公开接口并非账号所有权认证；真实账号网络待验证。
- R06.05–07：三来源独立周期、逐出现位置导航身份与航段证据；新旧周期可兼容，名称列表不能冒充证据，替代歧义/身份冲突/航段缺失整条原计划保留，非连续重复保留。实际导航适配器、可信映射及区调接线仍待开发。
- R07.01–06：未知及缺档机模保留基础 ATC，免费第三方分类，通用接口能力和受保护专用能力隔离；真实机型探测和实际功能控制仍待开发/实机。
- 新增/改写离线回归及 Host 会话预览入口；TeamCity 尚待本提交验证，未执行实机；11 项仍为 🔄，不改变既有开发统计与电脑验证清单。

## 2026-12-24 · MOD-12 / R06.01、R06.03 飞行计划接入第二批

- Host SimBrief 网络/离线预览统一经 ReviewPreview：绑定当前航空器键、会话 ID，复用航司目录呼号标准化，呼号不一致拒绝导入预览，不覆盖原会话。读取既有机场目录及 MSFS 映射账本，复用两个验证器；仅唯一已审核设施 ICAO 可转换为项目机场 ID。WPF SimBrief 窗口显示起降及备降匹配结果。未匹配保留预览，不能激活；账本身份匹配不等于当前地景可用。
- 新增跨呼号与未审核/异常账本回归，尚待对应 TeamCity 构建结果。现有映射 0/270，真实航路解析、AIRAC 适配、自动区调责任、机模探测及实机仍未完成；11 个追踪项继续 🔄，统计不变。未新增清单编号。

## 2026-12-24 · MOD-12 / R06.03 航路语法解析

- `SimBriefRouteParser.Parse(IReadOnlyList<string>? routeTokens, string? sid = null, string? star = null)`（Core.Services）返回 `SimBriefRouteParseResult`：`IsSyntaxValid`、始终为 false 的 `NavigationValidated`、`NavigationValidationMessage`、`Elements`、`Legs`、`Issues`、`Sid`、`Star`。
- 模型（Core.Models）：`SimBriefRouteElementKind {Waypoint, Coordinate, Airway, Direct, Restriction, Procedure, Unknown}`、`SimBriefRoutePointKind {Fix, Coordinate}`、`SimBriefProcedureKind {Sid, Star}`、`SimBriefRouteRestriction`（`SpeedKnots`/`MachHundredths`/`FlightLevel`/`MetricLevelTensOfMeters` 可空）、`SimBriefRoutePoint`、`SimBriefRouteElement`、`SimBriefRouteLeg`、`SimBriefProcedureReference`、`SimBriefRouteParseResult`。`SimBriefPlanResult.RouteAnalysis` 可空；未解析时为 null。
- 语法规则：DCT；N/M 速度-高度限制、F 高度限制、S 米制高度限制；两种纬经度坐标格式；1–2 字母+1–3 数字航路；3–5 字母+1–2 数字（可加尾字母）程序；1–5 大写字母航点。`ROUTE_TOKEN_UNRECOGNIZED`、`ROUTE_RESTRICTION_NO_LEG`、`ROUTE_TRAILING_RESTRICTION` 等显式报告，原文保留。
- `HostFlightPlanCoordinator.ReviewPreview` 消息与 `SimBriefPreviewReviewed` 审计新增航路语法摘要；不激活计划、不改会话阶段/席位/电台。`SimBriefImportWindow` 显示 `RouteAnalysis` 的语法/问题、航段数量与最多 12 条航段。
- 无导航数据适配器、无真实 SimBrief 网络调用、无真实 COM；所有导航身份与程序有效性均未验证。

## 2026-12-24 · MOD-12 / R06.03 SimBrief OFP 导航日志解析（离线子范围）

- `SimBriefNavlogParser.Parse(XElement? navlog)`（Core.Services）返回 `SimBriefNavlogParseResult`：`Fixes`、`Issues`、`IsAvailable`、始终为 false 的 `NavigationIdentityValidated`。最多解析 5000 个 `<fix>`；缺失导航日志、缺失标识、缺失/非法坐标、超限截断均报告 `SIMBRIEF_NAVLOG_*` 问题，不猜测、不补值。
- 模型（Core.Models）：`SimBriefNavlogFix`（`Identifier`、`Name`、`PointType`、`LatitudeDegrees`、`LongitudeDegrees`、`ViaAirway`，坐标可空）和 `SimBriefPlanResult.Navlog`。坐标仅在解析时保留 OFP 原值，界面按不变文化显示；未与 FMS/MSFS 或任何导航数据库核对。
- `SimBriefLatestPlanProvider.ParseDocument` 将导航日志问题并入既有解析问题；原计划若为 `Parsed`，出现导航日志问题后降为 `ParsedWithWarnings`；致命拒绝仍优先。`SimBriefImportWindow` 显示点数和前 6 个原值点，并明确“未与导航数据库核对”。
- 该能力仍是离线预览数据解析：不激活计划、不修改会话/电台、不调用真实 SimBrief 网络；真实网络授权、导航身份校验、程序有效性和实机验证仍未完成。

## 2026-12-24 · MOD-14 / R06.05–07 AIRAC 待确认替代结构化

- 新增 `AiracPendingConfirmation`（`OriginalWaypoint`、`ResolvedWaypoint`、`Candidates`）与 `AiracCompatibilityResult.PendingConfirmations`。多候选且未经飞行员确认时，结果保留原计划并返回 `AIRAC_SUBSTITUTE_NEEDS_CONFIRMATION`，同时给出原航点、证据确定的已核验目标和去重后的候选列表。
- 飞行员通过 `PilotConfirmedSubstitutes` 确认了证据目标后，结果转为 `Compatible` 且待确认列表清空；确认值不匹配仍返回 `AIRAC_CONFIRMATION_MISMATCH`。单一明确候选仍按既有规则自动替代并明说，不新增自动选择或伪造候选。

## 2026-12-24 · MOD-14 / R06.07 候选证据必须包含已核验目标

- `AiracCompatibilityEvaluator` 在替代发生时校验调用方提供的候选列表：若候选非空但不含证据确定的已核验目标，返回 `AIRAC_TARGET_NOT_CANDIDATE` 并保留原航路；即使 `PilotConfirmedSubstitutes` 给出该目标也不会绕过此校验。空列表或未提供候选列表保持既有“单一证据目标自动并明说”规则。


## 2026-12-24 · MOD-14 / R06.05–07 OFP 兼容预览绑定（离线子范围）

- HostFlightPlanCoordinator.CheckPreviewAirac 新增会话、OFP 航路语法、导航日志顺序及 SimBrief 周期一致性校验，再复用 AiracCompatibilityEvaluator；保留既有 CheckAirac 接口。结果仅预览，不激活、不写 COM。新增 Host 拒绝路径回归测试。
- 本次未运行本地测试，TeamCity 待核实；真实导航适配器、可信证据来源、界面调用及同会话预览版本管理仍待完成。R06.05–07 保持开发中，不改变统计。

## 2026-12-24 · MOD-14 / R06.05–07 同会话预览版本与过期阻断（离线子范围）

- `HostFlightPlanResult` 新增 `PreviewVersion`（0 表示尚未接受任何预览）。`HostFlightPlanCoordinator` 每次接受预览时分配单调递增版本，并记录各航空器键当前会话的最新版本；`CheckPreviewAirac` 只接受与当前会话绑定且版本仍为最新的预览。
- 过期版本、跨会话版本及手工构造的无版本预览均被拒绝；被拒绝的 OFP 不会覆盖或失效当前已接受预览。`SimBriefImportWindow` 显示当前预览版本号。
- 仍仅预览：不激活飞行计划，不写电台/COM，不改会话阶段或席位；真实导航适配器、可信映射和实机未接入。
- 本地验证：Core **1364/1364**、Host.Core **165/165**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `f55b51f` 的 TeamCity 主构建 #73 / Job 1 #74 均 success。R06.05–R06.07 保持 🔄，统计不变。

## 2026-12-24 · MOD-12 / R06.01 SimBrief 用户名可选本机保存（账号配置离线子范围）

- 新增 `HostSimBriefSettingsWorkspace`：文件位于 `%LOCALAPPDATA%/ChineseAiAtcPro/simbrief-settings.json`，schema v1 仅保存 `version` 与可选 `username`。用户名为 1–128 个非控制字符（两端空白会去除）；不保存密码、令牌、OAuth 凭据或跨会话授权。`Load` 对缺失文件不告警，对损坏、超限、版本不支持或用户名无效的文件忽略并告警；`SaveUsername` 原子写入；`Clear` 删除保存值。
- [SimBriefImportWindow](../src/ChineseAiAtc.Host/SimBriefImportWindow.cs) 增加“在本机记住 SimBrief 用户名”选项，加载已存用户名，取消勾选时清除；授权仍限定为本次读取，每次必须重新勾选。仍仅预览，不激活计划、不写电台/COM。
- 新增 8 项 Host.Core 回归；本地 Core **1364/1364**、Host.Core **173/173**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `b71a0df` 的 TeamCity 主构建 #77 / Job 1 #78 均 success；R06.01 保持 🔄；真实 SimBrief 网络、账号所有权验证及完整授权管理仍未完成。

## 2026-12-24 · MOD-15 / R07.01–06 机模标题自动读取与兼容声明入口（离线子范围）

- `BridgeAircraftIdentityReader.Read(BridgeTelemetryObservation?)`（Core.Services）与 `FromJson(string?)` 仅读取当前 Bridge 遥测顶层 `aircraft` 字段（SimConnect `TITLE`）；只接受 6 秒内的遥测与 1–256 个非控制字符的标题，缺失、过期、非法 JSON 或格式非法时不猜测，返回 `BridgeAircraftIdentity.IsAvailable=false`。不推断默认/付费/修改版分类、授权或能力。
- `BridgeAircraftIdentity`（Core.Models）只承载标题、可用性与提示，不保存许可/能力结论。
- WPF `AircraftCompatibilityWindow` 增加“读取当前机模标题”、手动类型输入、分类/付费许可/修改版核实和专用/通用能力声明，调用 `HostFlightPlanCoordinator.CheckAircraft` 显示状态、`AtcContinues`、已确认/不可用能力和问题。主窗口增加“机模兼容...”按钮。该入口仅做本地声明和降级检查，不探测受保护接口、不激活计划、不写 COM/会话阶段。
- 仍为离线子范围：没有真实机模探测、付费授权取得、修改版核实、接口能力探测、实际功能控制或实机验证；R07.01–R07.06 保持 🔄。提交 `210e67e` 已推送；GitHub 状态为 success：TeamCity 主构建 #81、Job 1 #82 均成功（日志页面仍需 TeamCity 登录）。


## 2026-12-24 · MOD-15 / R07.05–06 机模身份/连接代次变化清理声明（离线子范围）

- `BridgeAircraftIdentity` 增加 `ProcessInstance`、`Generation` 与 `SourceKey`；`SourceKey` 在标题、Bridge 进程实例或连接代次变化时不同，无可用标题时为 `unavailable`。`BridgeAircraftIdentityReader.FromJson(string?, Guid processInstance = default, ulong generation = 0)` 保留旧调用方式，并在当前遥测读取时携带进程/代次。
- WPF `AircraftCompatibilityWindow` 每 2 秒刷新当前机模身份；身份键变化或遥测缺失/过期/格式非法时，清空旧的分类、付费许可、修改版核实、六类专用/通用能力声明及检查结果，同时清空旧标题，避免把上一机模或上一连接代次的声明继承给新机模。相同身份下保留操作员的声明。
- 仍仅本地声明与降级检查：没有真实机模探测、付费授权取得、修改版核实、接口能力探测、COM/受保护接口控制，也不自动激活计划或改变会话。R07.01–R07.06 保持 🔄。

## 2026-12-24 · MOD-12 / R06.01 本机 OFP XML 离线导入（离线子范围）

- `HostFlightPlanCoordinator.ImportOfflineOfpFile(string? aircraftKey, string? filePath, bool userConfirmed)`：只解析操作员本机 SimBrief OFP XML，要求显式确认且文件存在/≤8,000,000 字节；使用 DTD 禁止、字符上限 8,000,000 的 `XmlReader`，委托 `SimBriefLatestPlanProvider.ParseDocument` 后进入 `ReviewPreview`。无网络请求，不标记为 SimBrief 网络来源，不激活计划、不写 COM。
- WPF `SimBriefImportWindow` 暴露离线文件入口和本次文件授权勾选；预览仍显示导航日志、航路语法、AIRAC/机场匹配。
- R06.01 保持 🔄：真实网络、账号所有权验证与实机未完成。

## 2026-12-24 · MOD-14 / R06.05–07 AIRAC 替代人工复核工作区（离线子范围）

- `HostAiracReviewWorkspace(HostFlightPlanCoordinator)`：`Review(string? aircraftKey, HostFlightPlanResult? preview, AiracCompatibilityRequest? request)` 启动复核并丢弃调用方预置确认；`Confirm(string? originalWaypoint, string? selectedWaypoint)` 只接受待确认列表中的已核验目标，`Reset()` 清空确认并重算；`Preview`、`Request`、`Result`、`Confirmed`、`PendingConfirmations` 为只读状态。`Result.Airac` 为空（预览或证据绑定失效）时清空旧确认与基线。
- `HostAiracEvidenceFile.Load(string? filePath)` 返回 `HostAiracEvidenceFileResult`（`Request`、`Message`、`IsLoaded`）：上限 262,144 字节、`UnmappedMemberHandling.Disallow`、最大深度 32，拒绝 IO/JSON 问题；不证明证据来源真实性。
- WPF `AiracReviewWindow` 将操作员证据 JSON 交给工作区复核，并支持按待确认项确认/重置；仍不激活计划、不写 COM、不修改会话阶段或席位。R06.05–R06.07 保持 🔄。

## 2026-12-24 · MOD-15 / R07.05–06 机模能力声明本机档案（离线子范围）

- `HostAircraftProfileWorkspace(string filePath)`：`Load()`、`Save(string? title, AircraftCapabilityProfile? profile)`、`Delete(string? title)`、`Find(string? title)`、`HasProfile(string? title)`、`ProfileCount`、`HadLoadWarning`、`LoadStatus`；默认路径 `%LOCALAPPDATA%/ChineseAiAtcPro/aircraft-profiles.json`。保存标题/类型/分类/六类能力；付费授权和修改版核实字段永不持久化，`Find` 返回时固定为 `false`。文件结构为 `{version, profiles:[{title, aircraftType, category, capabilities:[{capability, specific, generic}]}]}`，上限 100 条、256 KiB，严格 JSON 与原子写入。
- `AircraftCompatibilityWindow` 增加保存/加载/删除档案按钮，加载后清空检查结果；身份或连接代次变化仍会清空旧声明。仅本地声明和降级检查，不探测接口、不激活计划、不写 COM。

## 2026-12-24 · MOD-12 / R06.01 SimBrief 本机授权授予/撤销（离线子范围）

- `SimBriefAuthorizationReference.TryBuild(string? username)` 返回 `simbrief-public:` + 小写 SHA-256，仅作本地用户名引用，不证明账号所有权；`IsValidReference` 校验格式。`SimBriefPlanParser.ValidateAuthorization(SimBriefAuthorization?, DateTimeOffset)` 校验授权状态、引用、UTC 到期时间、撤销与过期。
- `SimBriefLatestPlanProvider.FetchAsync(string? username, bool userConsent, SimBriefAuthorization? authorization, CancellationToken)`：无授权、未同意、用户名无效、引用缺失/不匹配或过期/撤销时不发 HTTP；引用必须与当前用户名匹配（`SIMBRIEF_AUTHORIZATION_ACCOUNT_MISMATCH`）；网络结果仍回传 `ActuallyFetchedFromSimBrief`。`ParseDocument(XDocument)`/`ParseDocument(XDocument, SimBriefAuthorization?)` 支持本机预览；`SimBriefAuthorization` 是唯一授权记录格式，保存位置由 Host 工作区管理。
- `HostSimBriefAuthorizationWorkspace(string filePath)`：`GetAuthorizationFor(username, evaluationTimeUtc)` 返回授权记录或明确未授权/过期/撤销状态；`Grant(username, grantedAtUtc, validity)` 有效期 1 分钟至 365 天；`Revoke(revokedAtUtc)` 写撤销时间；`Clear()` 删除记录。文件 `%LOCALAPPDATA%/ChineseAiAtcPro/simbrief-authorization.json` 仅存版本、引用、授予/到期/撤销时间，不含用户名、密码或令牌，上限 16 KiB、严格 JSON、原子写入。到期时间在授予时固定，不可通过修改记录延长。
- `HostFlightPlanCoordinator.FetchSimBriefPlanAsync` 增加 `SimBriefAuthorization?` 参数；`SimBriefImportWindow` 显示授权状态并提供授予/撤销/清除与每次读取同意复选框。离线 OFP 导入仍使用 `local-ofp-preview` 合成标记，不标记为网络来源。

## 2026-12-24 · MOD-12 / R06.01 pilot-confirmed preview activation (offline sub-scope)

- `FlightPlanActivationRequest` carries `PreviewVersion`, `PilotConfirmed`, `Callsign`, and the accepted `SimBriefPlanResult`; `ActiveFlightPlan` stores the bound callsign, aircraft type, origin/destination, route tokens, SID/STAR, AIRAC cycle, route-syntax result and `NavigationIdentityValidated=false`; `FlightPlanActivationResult` reports accepted/rejected with `Message`.
- `AtcSession.TryActivateFlightPlan(FlightPlanActivationRequest)` requires explicit pilot confirmation, a monotonically newer preview version, an accepted plan, accepted AIRAC, aircraft-compatibility continuation and normalized callsign equality with the session. It stores plan context only: no `RoutePlan`, no navigation-identity validation, no frequency tuning, no station/phase change and no clearance issuance. `UpdateAircraft` clears the active plan when callsign changes.
- `HostFlightPlanCoordinator.ActivatePreview(string? aircraftKey, long previewVersion, bool pilotConfirmed)` requires the preview version and owner session to still be current, plus confirmation; `CheckPreviewAirac` stores the latest AIRAC result against that preview, and rejected/missing evidence blocks activation. `HostSessionWorkspace` exposes `ActivateFlightPlan`; session summaries include active-plan version, origin/destination and display label.
- WPF `SimBriefImportWindow` adds a pilot-confirmation checkbox and activation button; a new preview resets confirmation, and successful activation disables repeat activation. Main window session table shows the active-plan label.
- Offline-only: real SimBrief account ownership, FMS feeds, navigation identity/waypoints, plan-to-route activation, COM/ATC response integration and simulator verification remain open. R06.01 stays 🔄; commit `6789668`.

## 2026-12-24 · MOD-14 / R06.05–07 SID/STAR 同名内容冲突

- `AiracCompatibilityStatus` 增加 `ProcedureConflict`。
- `AiracProcedureEvidence { SourceName, Kind, Name, LegIdentityKeys }` 表示某来源对 SID/STAR 的航段身份序列证据；`AiracCompatibilityRequest` 增加 `RequestedSid`、`RequestedStar` 和 `Procedures`。
- `AiracCompatibilityEvaluator` 对已请求的 SID/STAR 要求 FMS、MSFS、SimBrief 三源各有且仅有一条同名同类型证据，且航段身份序列一致；缺失返回 `AIRAC_PROCEDURE_EVIDENCE_MISSING`，证据非法返回 `AIRAC_PROCEDURE_EVIDENCE_INVALID`，同名但内容不同返回 `AIRAC_PROCEDURE_CONTENT_CONFLICT` 和 `ProcedureConflict` 状态，均保留原计划，不自动替换或伪造 SID/STAR 内容。
- `HostAiracReviewWorkspace.Review` 从会话绑定的 `SimBriefPlanResult` 取 `Sid`/`Star` 作为请求程序名，不接受证据文件自报的请求名称；结果仍只进入预览/复核，不激活计划、不写 COM。

## 2026-12-24 · MOD-12 plan source disclosure

- `SimBriefPlanResult` adds `Source` (`SimBriefPlanSource`), `AiInvolved`, `SourceDisclosure` and `AiInvolvementDisclosure`. `ActuallyFetchedFromSimBrief` remains the separate truth for whether an HTTPS fetch happened; `Source` records the input origin.
- `SimBriefPlanParser.Parse` copies `payload.Source` into accepted results. WPF `SimBriefImportWindow` displays source and AI participation in the preview; commit `b6c51e7`.


## 2026-12-25 · MOD-16 / R08.01、R08.08 豆包 STT 安全管理（离线子范围）

- `DoubaoSttSettings` 只保存端点、资源 ID、认证模式和**环境变量引用名**；默认端点为 `wss://openspeech.bytedance.com/api/v3/sauc/bigmodel_async`，默认变量为 `DOUBAO_STT_API_KEY`、`DOUBAO_STT_APP_KEY`、`DOUBAO_STT_ACCESS_KEY`。不保存 API Key、Access Key 或原始凭据。
- `DoubaoSttSettingsValidator.Validate(DoubaoSttSettings?)` 要求官方 WSS 端点、443 端口、无 user-info/query/fragment、资源 ID 与变量名格式；`IsOfficialEndpoint` 与 `IsVariableName` 可单独调用。
- `DoubaoSttSettingsStore.Load/Save` 使用带 schema 版本的本机 JSON 文件（默认位于用户应用数据 `ChineseAiAtcPro/doubao-stt-settings.json`），拒绝未知成员、超大文件、损坏文件与密钥值；`SpeechSecretRedactor.Redact` 清理已知密钥、认证头和查询参数中的凭据。
- `HostDoubaoSttSettingsWorkspace` 提供默认路径、加载/保存和 `CheckCredentialPresence`（只报告环境变量是否存在）；WPF `SpeechSettingsWindow` 提供相应配置界面。不会读取密钥值，也不会发起端点连接。真实豆包鉴权、音频接入和云端日志审计仍需电脑验证。

## 2026-12-25 · MOD-16 / R08.02 普通话转写闸门与航空文本规范化（离线子范围）

- `SpeechTranscriptTurnGate` 管理单个 PTT 轮次和单调递增代次：`BeginTurn`、`UpdatePartial`、`AcceptFinal`、`CancelTurn`、`Disconnect`；取消、断开或新轮次后，旧代次的最终结果被拒绝。部分字幕不会作为最终文本返回。
- `SpeechTranscriptUpdate` 返回 `SpeechTranscriptUpdateStatus`、可选部分/最终原文、最终规范化文本、是否需人工复核与消息；`FinalAccepted` 要求当前轮次、合法置信度与有效文本，低置信度转 `FinalRequiresManualReview`。
- `MandarinAviationTextNormalizer` 保留 `RawText`，输出 `NormalizedText`、警告和 `RequiresManualReview`；支持洞/幺/两/拐、全角数字、多数字序列和小数读法，残留中文数字单位与空文本要求人工复核。
- 未接入真实麦克风、PTT 事件、豆包音频流或真实识别服务；游戏内字幕和实机语音验收仍未完成。


## 2026-12-25 · MOD-17 / R08.03 豆包 TTS 安全配置（离线子范围）

- `DoubaoTtsSettings` 只保存端点、资源 ID、认证模式和 `DOUBAO_TTS_*` 环境变量引用名；默认端点为 `wss://openspeech.bytedance.com/api/v3/tts/bidirection`。
- `DoubaoTtsSettingsValidator.Validate/IsOfficialEndpoint/IsVariableName` 校验官方 WSS 端点、端口、无 user-info/query/fragment、资源 ID 与变量名；`DoubaoTtsSettingsStore.Load/Save` 使用严格 JSON 文件和 16 KB 上限，拒绝原始密钥字段。
- `HostDoubaoTtsSettingsWorkspace` 提供默认文件、加载/保存和凭据存在性检查；WPF `TtsSettingsWindow` 只提供离线配置界面。不会连接豆包或验证账号、音色、模型与额度。


## 2026-12-25 · MOD-17 / R08.04 授权音色 ID 允许清单（离线子范围）

- `DoubaoTtsSettings.AuthorizedVoiceTypes` 是操作员登记的本机音色 ID 数组，默认空。`DoubaoTtsSettingsValidator` 限制 1–128 个条目、每项 `^[A-Za-z0-9._-]{1,128}$` 且不可重复；`DoubaoTtsSettingsStore` 将其作为非密钥设置持久化。
- `TtsSettingsWindow` 提供多行输入并解析换行/逗号/分号分隔项。该清单只是本地允许列表，不验证豆包云端授权、音色存在性或额度。


## 2026-12-25 · MOD-17 / R08.05-R08.07 分角色音色分配与状态

- `DoubaoTtsSettings.VoiceAssignments`：`TtsVoiceAssignment[]`，字段 `Role`、`Station`、`VoiceType`、`Volume`、`Speed`、`Style`。`DoubaoTtsSettingsValidator` 校验：最多 64 条、角色存在、`AtcController` 必须绑定有效席位（ClearanceDelivery/Ground/Apron/Tower/Departure/Approach/Center）、其他角色必须 `Station=Unknown`、音色必须在 `AuthorizedVoiceTypes` 内、音量 0–100、语速 0.5–2.0、风格 ≤64、角色/席位键唯一。`DoubaoTtsSettingsStore` 持久化该数组，不保存密钥。
- `TtsVoiceAssignmentsWindow`（Host）提供 13 个固定槽位（7 个管制席位 + Copilot/Captain/Purser/CabinCrew/SystemAlert/Atis）的音色、音量、语速、风格编辑和保存；试听明确提示真实合成未接入。
- `DoubaoTtsStatusEvaluator.Evaluate(DoubaoTtsSettings?, bool credentialsPresent)` → `DoubaoTtsServiceStatus`：本地校验、凭据环境变量存在性、资源 ID、授权音色与分配计数；`ModelAvailability`/`VoiceAvailability` 固定“未验证”，`QuotaStatus` 固定“未知”。不读取凭据、不查询云端。

## 2026-12-25 · MOD-18 Host 离线复诵工作区与 PTT 设置

- `HostReadbackWorkspace(HostSessionWorkspace)`：`GetSnapshot`、`SetPreviewInstruction`、`ConfigureMode`、`Dispatch`、`Verify`、`StartPlayback`、`CompletePlayback`、`FailPlayback`、`CancelPlayback`；`HostReadbackSnapshot` 暴露模式、待复诵指令、最近分发/核对/纠错/播报结果及历史计数。仅调用 Core 状态机，不播放音频、不写 COM、不发出许可；未知会话返回空快照或抛出明确异常。
- `HostReadbackTriggerSettingsStore(string filePath)`：`EnsureLoaded`、`Load`、`Save`；默认路径 `%LOCALAPPDATA%/ChineseAiAtcPro/readback-trigger.json`，仅保存 `mode` 和演示 `pttKey`，严格 JSON、8 KiB 上限、原子写入，不保存凭据。
- WPF `ReadbackWindow` 提供模式选择、演示 PTT 键、演示文本输入、核对、播报状态按钮；窗口获得焦点时可用演示键触发，**不是**全局键盘或摇杆 PTT。界面明确标注演示指令非许可，真实音频输出未接入。


## 2026-12-25 · MOD-19 / V19 复诵与转频独立配置（离线子范围）

- `FrequencyTransferMode { Automatic, Manual }` 与 `HandoffTransferTrigger { Automatic, ManualClick, ManualShortcut, CockpitManualTune }` 定义独立转频模式及人工授权来源；`HandoffTransferAuthorizationStatus`、`HandoffTransferAuthorizationResult` 报告授权结果。`AtcSession.FrequencyTransferMode` 默认 `Automatic`；`ConfigureFrequencyTransferMode` 禁止在待交接期间切换模式并清除旧授权；`AuthorizeManualHandoffTransfer` 仅接受人工模式下对应的待交接触发，自动模式、无待交接、待复诵和旧代次返回明确的非授权状态。`ControllerHandoffStatus.AwaitingManualTransferAuthorization` 表示等待人工触发；确认转频前必须已授权。这些接口只改变本地会话状态，不调谐 COM、不发出许可。
- `HostReadbackTriggerSettingsStore` schema v2 在原有复诵模式外保存 `FrequencyTransferMode`，v1 文件迁移为自动转频；`HostReadbackWorkspace` 暴露转频模式与人工授权入口，WPF `ReadbackWindow` 展示并保存两种独立配置。


## 2026-12-25 · MOD-21 R09.01/R09.03/R09.05 离线检查单引擎

- `ChecklistAircraftClass { SinglePiston, TwinPiston, Turboprop, Jet }` 与 `CopilotChecklistPhase` 覆盖 4 类机型 × 10 个阶段。`CopilotChecklistLibrary.Default` 为项目原创通用模板，每阶段 4 项；`Find(aircraftClass, phase)`、`GetAircraftClassLabel`、`GetPhaseLabel` 提供查询与中文显示名，不代表特定机模或厂商检查单。
- `CopilotChecklistItemDefinition { Id, Prompt, ExpectedResponse, IsLandingConfiguration }`；`CopilotChecklistSnapshot` 包含当前阶段条目状态、当前项、着陆构型提醒、消息与 `IsPhaseComplete`。
- `CopilotChecklistSession`：`SetAircraftClass`、`SetPhase`、`ReadCurrent`、`ConfirmCurrent`、`ResetCurrentPhase`、`ReportGoAround`、`Snapshot`。读取只把条目置为 `ReadOut`，不确认；手动确认可跳过读取；回退阶段或复飞会重置关联阶段；换机型类别清空全部确认。无音频、模拟器、界面或真实播报依赖。


## 2026-12-25 · MOD-21 Host 检查单窗口

- `HostCopilotChecklistWorkspace` 封装 `CopilotChecklistSession`：`SetAircraftClass`、`SetPhase`、`ReadCurrent`、`ConfirmCurrent`、`ResetCurrentPhase`、`ReportGoAround`、`Snapshot`。仅在 Host 内存中维护状态，不连接模拟器/音频。
- WPF `CopilotChecklistWindow` 提供 4 类机型与 10 阶段选择、读取/确认当前项、重置阶段、复飞、上一/下一阶段、逐项状态、进度、期望回答与着陆构型提醒显示；窗口明确提示离线、非厂商检查单、不自动确认。
- `MainWindow` 增加“检查单...”入口。该窗口是离线人工控制台，不是自动副驾驶或语音播报系统。

## 2026-12-25 · MOD-22 / R09.04 R09.06 起飞性能与构型播报

- `TakeoffSpeedUnit { Knots, KilometersPerHour }`；`TakeoffPerformanceSource { PilotInput }`；`TakeoffPerformanceProfile { Source, Unit, double? V1, Vr, V2, bool PilotConfirmed, string? AircraftLabel }`。只支持飞行员手动输入；`AircraftLabel` 仅显示，不用于推断性能。
- `TakeoffPerformanceValidator.Validate(profile)` 返回 `TakeoffPerformanceValidation(IsValid, V1Knots, VrKnots, V2Knots, Issues)`：允许缺项；有限数值、40–250 节（km/h 除以 1.852 换算）、必须 `PilotConfirmed`、V1≤VR≤V2（容差 0.01 节）。
- `TakeoffCalloutKind { V1, Vr, V2, Rotate, PositiveRate, GearUp, GearDown, Flaps }`；`TakeoffTelemetrySnapshot(AirspeedKnots, OnGround, GearDown, FlapsDegrees, VerticalSpeedFeetPerMinute)`；`TakeoffCalloutEvent(Kind, Value, Text)`。
- `TakeoffCalloutEngine(profile, language = Chinese)`：`ProfileValidation`、`IsAttemptActive`、`BeginTakeoffAttempt()`、`AbortTakeoff()`、`Process(snapshot)`。构造函数拒绝无效 profile；未开始尝试/中止后无播报；首次快照建立起落架/襟翼基线。空速 0–500、襟翼 0–50、VS ±10000；地面达到 V1/VR、地空转换且 VR 已填时 Rotate、离地达到 V2、起落架/襟翼变化与离地后 VS≥300 时生成事件；同一尝试内按类别与襟翼值去重。
- `TakeoffCalloutFormatter.Format(kind, value, language)` 提供中文/英文文本，不播放音频。
- `HostTakeoffPerformanceWorkspace`：`ApplyProfile`、`BeginTakeoffAttempt`、`AbortTakeoff`、`ProcessTelemetry`、`ClearFlight`、`Snapshot`；每窗口内存状态，不持久化性能数据，不连接模拟器/COM/音频。WPF `TakeoffPerformanceWindow` 及主窗口“性能播报...”入口只提供手动输入和文字历史；“已验证机型性能数据适配器”未实现。


## 2026-12-25 · MOD-23 AI 机长广播（离线子范围）

- `CaptainAnnouncementKind`、`CaptainAnnouncementLanguage`、`CaptainAnnouncementEnqueueStatus/Result`、`CaptainAnnouncementControlStatus/Result` 定义阶段/场景广播与队列控制结果；`CaptainAnnouncementText` 提供阶段映射、中英文文本和场景判定。
- `CaptainAnnouncementService(GlobalAudioManager, clock?, outputChannel?)`：`AutoPhaseEnabled`、`NotifyPhase`、`QueueCurrentPhase`、`QueueManual`、`Pause`、`Resume`、`Stop`、`Repeat`、`InvalidateScenario`；音频请求按 2-13 使用 `Boarding → AudioRole.Purser`、其他类型 `AudioRole.Captain`，只入统一队列，不合成/播放真实音频。阶段自动播报与手动请求去重；延误/颠簸/备降需要有效的核实输入，失效后不能恢复原内容。
- `HostCaptainAnnouncementWorkspace(HostSessionWorkspace, GlobalAudioManager?, clock?)`：`SetAutoPhaseEnabled`、`NotifyPhase`、`QueueCurrentPhase`、`QueueManual`、`Pause`、`Resume`、`Stop`、`Repeat`、`InvalidateScenario`、`GetSnapshot`、`Dispose`；订阅 `HostSessionWorkspace.FlightPhaseChanged` 自动入队，快照包含最近入队和播控结果。
- WPF `CaptainAnnouncementWindow` 提供自动开关、手动当前阶段、场景输入、暂停/恢复/重播/停止、队列与活动计数；只显示/操作离线队列，不接真实语音。`MainWindow` 持有工作区并在关闭时释放。


## 2026-12-25 · MOD-24 AI 客舱广播（离线子范围）

- `CabinAnnouncementKind { Welcome, SafetyBriefing, InFlightService, ArrivalPreparation }`；`CabinAnnouncementLanguage { Chinese, English, Both }`；`CabinAnnouncementSpeaker { Purser, CabinCrew }`；`CabinAnnouncementTriggerSource { Automatic, Manual }`；运行/片段/开始/控制状态枚举见 `CabinAnnouncementModels.cs`。
- `CabinAnnouncementStartResult` 与 `CabinAnnouncementControlResult` 报告启动和控制结果；`CabinAnnouncementSnapshot` 包含 `BroadcastId`、`Kind`、`Language`、`TriggerSource`、`Status`、当前片段、暂停标志和片段列表；`CabinAnnouncementSegment` 记录角色、语言、文本、状态和请求 ID。
- `CabinAnnouncementService(GlobalAudioManager, string? outputChannel = null)`：`AutoPhaseEnabled`、`NotifyPhase(phase, language = Both)`、`StartManual(kind, language = Both)`、`Refresh()`、`Pause()`、`Resume()`、`Stop()`、`Repeat()`、`Interrupt()`、`ResumeInterrupted()`、`Snapshot()`。自动阶段映射为 Parked→Welcome、Taxi→SafetyBriefing、Cruise→InFlightService、Descent→ArrivalPreparation；双语生成 4 个片段，只允许一个活动片段；只入队，不合成或播放。
- `HostCabinAnnouncementWorkspace(HostSessionWorkspace, GlobalAudioManager?, clock?)`：`SetAutoPhaseEnabled`、`NotifyPhase`、`StartManual`、`Pause`、`Resume`、`Stop`、`Repeat`、`Interrupt`、`ResumeInterrupted`、`Refresh`、`GetSnapshot`、`TryStartNextSegment`、`CompleteCurrentSegment`、`Dispose`；订阅已接受的阶段转换。`HostCabinAnnouncementSnapshot` 含当前阶段、最近开始/控制结果和广播快照。
- WPF `CabinAnnouncementWindow` 提供自动开关、手动广播、暂停/恢复/停止/重播、队列演示开始/完成与状态显示；主窗口“客舱广播...”入口持有工作区并在关闭时释放。所有入口均为离线队列控制，不是真实 TTS、音频输出、COM 或模拟器控制。

## 2026-12-25 · MOD-25 送餐广播（离线子范围）

- `MealServiceStatus { NotStarted, InService, Paused, Ended }`、`MealServiceStartSource { Automatic, Manual }`、`MealServicePauseReason [Flags] { None, Manual, Turbulence, Safety }`、`MealServiceContent { Meal, Beverage, SpecialMeal }`、`MealServiceOperationStatus`（含 Started/ContentQueued/Paused/Resumed/Ended/Reset、BlockedBySafety/BlockedWhilePaused 等）。
- `MealServiceSession(GlobalAudioManager, string? outputChannel = null, clock = null)`：`AutoStartOnCruise`、`NotifyPhase`、`Start`、`QueueContent`、`Pause`、`Resume`、`ClearReason`、`SetTurbulence`、`SetSafetyEvent`、`End`、`ResetForNextFlight`、`Snapshot`。被接受的 Cruise 阶段可自动进入服务（可关闭）；手动开始不受自动开关影响；颠簸/安全暂停通过原因位保存，未清除前拒绝手动恢复；结束为终止状态，重置后才可开始下一航班；所有广播仅入统一队列，不合成或播放。
- `HostMealServiceWorkspace(HostSessionWorkspace, GlobalAudioManager?, clock?)`：`SetAutoStartEnabled`、`SetAutomaticLanguage`、`NotifyPhase`、`Start`、`QueueContent`、`Pause`、`Resume`、`End`、`SetTurbulence`、`SetSafetyEvent`、`ClearReason`、`ResetForNextFlight(aircraftKey)`、`GetSnapshot(aircraftKey)`、`TryStartNextAudio`、`CompleteCurrentAudio`、`Dispose`；按飞机保存服务状态并订阅已接受阶段变化。WPF `MealServiceWindow` 与主窗口“送餐广播...”入口提供手动控制、阶段显示和队列演示；不接真实 TTS/音频、颠簸/安全数据源或模拟器。

## 2026-12-25 · MOD-26 目的地介绍（离线子范围）

- `DestinationIntroductionScript { DestinationIcao, CityName, Landmarks, ChineseText, EnglishText }`、`DestinationIntroductionStatus`、`DestinationIntroductionResult`、`DestinationIntroductionSnapshot`；`DestinationIntroductionLibrary` 以四位 ICAO 查表，缺文案返回 false。默认库为项目原创 5 个目的地（ZBAA/ZSPD/ZGGG/ZUUU/ZLXY）中英文文案。
- `DestinationIntroductionService(GlobalAudioManager, DestinationIntroductionLibrary?, outputChannel?)`：`Sync(FlightPhase, destinationIcao, language)`、`Snapshot()`、`IsIntroduced`；仅在 Descent 且目的地/文案可用时入队，使用 `AudioRole.Purser`/`AudioPriority.Routine`；统一队列 `PlaybackStarted` 信号标记本航班已播；离开 Descent 撤销待播及剩余活动播报；同一会话重新进入 Descent 不再重播；新会话视为新航班。
- `HostDestinationIntroductionWorkspace(HostSessionWorkspace, GlobalAudioManager?, DestinationIntroductionLibrary?, clock?)`：`Sync`、`GetSnapshot`、`TryStartNextAudio`、`CompleteCurrentAudio`、`Dispose`；按飞机/session 隔离，订阅 `FlightPhaseChanged` 与 `FlightPlanChanged`。WPF `DestinationIntroductionWindow` 主窗口入口提供自动同步与队列演示；不接真实 TTS/音频、不声称真实首帧或实机。

## 2026-12-25 · MOD-27 / R13.06 分角色音频配置接入统一队列（离线子范围）

- `AudioSynthesisSettings { VoiceId, Volume, SpeedRatio, Style }`、`AudioRequest.Synthesis`、`AudioRequest.OutputChannel`；`GlobalAudioManager(GlobalAudioSettings? settings = null)`、只读 `Settings`。`Enqueue` 时从当前 `GlobalAudioSettings` 读取角色与语言，固化音色/音量/语速/风格快照；显式请求通道优先，否则使用角色默认通道；已入队请求不会随后续设置修改。
- `GlobalAudioSettings` 的角色/席位规则仍由 `GlobalAudioSettingsValidator` 校验；Host `HostAudioSettingsWorkspace` 负责本机持久化，主窗口把同一 `GlobalAudioSettings` 注入共享 `GlobalAudioManager`，再传给机长/客舱/送餐/目的地介绍工作区与设置窗口。
- 只完成配置传播与快照；真实 TTS 合成、试听、物理音频输出、全局暂停恢复与历史、Windows/MSFS 验证不在本子范围。

## 2026-12-25 · MOD-27 / R13.07 手动暂停恢复与播放历史（离线子范围）

- `GlobalAudioManager.PendingRequests`：只读 `IReadOnlyList<AudioRequest>`，返回待播队列当前顺序的快照，不改变调度、不启动播放。
- `HostAudioPlaybackWorkspace(HostSessionWorkspace, GlobalAudioManager?)`：`Snapshot()` 返回待播、活动播报与历史元数据；`EnqueueDemo(role, text, priority = AudioPriority.Normal, outputChannel = null)` 入队离线演示请求；`StartNext()`、`Pause(playbackId)`、`Resume(playbackId)`、`Complete(playbackId)`、`Fail(playbackId)`、`Cancel(playbackId)`、`RemovePending(playbackId)`、`ClearHistory()` 仅驱动 `GlobalAudioManager` 的逻辑队列与内存历史。
- `HostAudioPlaybackSnapshot` 包含 `PendingRequests`、`ActivePlaybacks`、`History`；历史仅在进程内存保留，关闭程序即丢失。
- WPF `AudioPlaybackWindow` 为离线控制台：显示并控制活动播报、待播请求与历史，明确标注不合成语音、不打开声卡、不代表真实音频暂停/播放或 TTS 验收。

## 2026-12-25 · MOD-28 Host 抢占与过期控制台（离线子范围）

- `HostAudioPlaybackWorkspace.EnqueueDemo(role, text, priority, outputChannel, interruptionPolicy, expiresAtUtc)`：演示请求可设置取消/重播策略与绝对 UTC 过期时间；`StartNext(channel = null)` 按逻辑通道启动下一条；`ConfirmStopped(playbackId)` 确认宿主停止并应用中断策略；`Snapshot()` 汇总所有通道的待停止确认、待播、活动播报和内存历史。
- WPF `AudioPlaybackWindow` 新增启动通道、中断策略、过期秒数和“确认已停止”控件；仍为离线条目/状态控制，不合成语音、不打开声卡，也不验证 PTT 或物理停止。

## 2026-12-25 · MOD-21 / R09.02 检查单自动读项接入统一音频队列（离线子范围）

- `HostCopilotChecklistWorkspace(CopilotChecklistSession? session = null, GlobalAudioManager? audio = null, Func<DateTimeOffset>? utcNow = null)`：新增只读 `AutoReadEnabled`（默认 true）、`LastAudioMessage` 和 `ClearPendingRequest()`；`ReadCurrent`、`SetAircraftClass`、`SetPhase`、`ConfirmCurrent`、`ResetCurrentPhase`、`ReportGoAround` 在可自动读取时会为当前项生成 `AudioRequest`（`AudioRole.Copilot`、中文、`AudioPriority.Routine`、`AudioInterruptionPolicy.Cancel`、30 秒 UTC 过期、唯一请求编号），替换旧提示时移除旧待播请求；自动读取只把条目置为 ReadOut，不自动确认。
- WPF `CopilotChecklistWindow` 增加可选 `GlobalAudioManager` 构造参数、自动读项开关、初始自动读取和入队状态显示；`MainWindow` 传入共享音频管理器。仅离线队列接入，不连接真实 TTS、物理音频或模拟器。

## 2026-12-25 · MOD-27 / R13.01 Host 管制回复接入共享队列（离线子范围）

- `HostAudioPlaybackWorkspace.EnqueueControllerReply(AtcPilotMessageRoutingResult? routingResult)`：已处理、文本非空且语言有效的管制回复以 `AudioRole.AtcController`、`AudioPriority.High`、回复语言、`Cancel` 策略与 `atc-reply-` 编号入同一 `GlobalAudioManager` 队列；未处理结果/空文本返回 `InvalidText`，无效语言返回 `InvalidLanguage`。`MainWindow` 在会话处理后调用。
- 共享队列已有 ATC、副驾驶、机长、客舱/送餐、目的地介绍、ATIS/试听与系统警报角色的入队路径；该入口只做离线入队，不合成或播放音频。

## 2026-12-25 · MOD-34 / R15.05–R15.07 Host 着陆分析入口（离线）

- `HostLandingAnalysisWorkspace(HostFlightRecordWorkspace? records = null, LandingAnalysisService? service = null)`：`AnalyzeFile(string filePath)` 返回 `HostLandingAnalysisResult`（`Succeeded`、`Error`、`Source`、`Report`）。请求 JSON 上限 `MaximumRequestBytes = 2 * 1024 * 1024`；无效/超限/无样本请求返回中文错误且 `Report` 为空。
- 请求字段沿用 `LandingAnalysisRequest`：`FlightId`、`Callsign`、`AircraftType`、`AirportId`、`RunwayDesignator`、`RunwayGeometry`、`Weather`、`Samples`、`Policy`、`ScoringRules`。`Samples` 为空且提供 `FlightId` 时，从本机航班记录读取该航班 `StatusObserved` 事件生成样本；只映射实际记录的 `IsOnGround`、`AltitudeFeet`、`GroundSpeedKnots`、`VerticalSpeedFeetPerMinute`、经纬度与阶段，俯仰/坡度/构型/离地高度保持缺测。`Source` 为 `request` 或 `request+flight-record`。
- 归档检索问题以 `LandingAnalysisIssue("FlightRecordArchiveIssue", ...)` 并入报告；不修改源记录，不连接 MSFS/COM，不补造观测。
- WPF `LandingAnalysisWindow` 通过 `LandingAnalysisWindow(HostLandingAnalysisWorkspace workspace)` 接收该入口，主窗口“着陆分析...”按钮传入默认航班记录目录；仅显示报告，不写回飞行或电台状态。

## 2026-12-25 · MOD-40 / R16.10 国内云成本评估数据与校验（离线）

- `CloudServiceEvaluation`、`CloudServiceProvider`、`CloudServiceFreeTier`、`CloudServicePrice`、`CloudServiceEvaluationSource`、`CloudServiceEvaluationIssue`、`CloudServiceEvaluationIssueSeverity`、`CloudServiceEvaluationValidationResult`：记录评估范围、抓取日期、币种/地域、账户核实状态、限制、候选提供方、免费额度、套餐/阶梯/按量单价、有效期、条件与来源。`CloudServicePrice` 支持套餐（`Quantity` + `TotalPrice`）、自定义阶梯（`MinQuantity`/`MaxQuantity`）与按量（`Quantity` 用量档位）；`PriceUnit` 为 `per-message`。`SelectionStatus` 固定为 `candidate-only-not-selected`。
- `CloudServiceEvaluationValidator.Validate(CloudServiceEvaluation)` 返回 `CloudServiceEvaluationValidationResult`（`IsValid`、`ErrorCount`、`WarningCount`、`Issues`）。校验 schemaVersion=1、评估编号、抓取日期、CNY、地域/范围、限制、提供方唯一与完整资格说明、核实状态、来源 ID/HTTPS URL/日期/证据类型、免费额度与价格来源、套餐数量与总价、自定义阶梯范围、价格档位与来源；`accountVerified=false` 时禁止声称 `account-verified`，无限制说明则报错。不选定提供方。
- `CloudServiceEvaluationJson.Deserialize(string)` / `Serialize(CloudServiceEvaluation)`：camelCase、大小写不敏感、缩进输出。
- 数据：[cloud-service-evaluation.json](../data/cloud-service-evaluation.json) 与 [schema](../data/cloud-service-evaluation.schema.json)（2026-12-25 抓取的腾讯云/阿里云国内短信公开价格与条款；未登录账号、未核实实际资格）。

## 2026-12-25 · MOD-40 / R16.12 云故障本地基础管制边界（离线）

- `CloudDependentFeature { Account, SmsVerification, CloudBackup, SpeechSynthesis }`、`CloudServiceState { Unknown, Available, Degraded, Unavailable }`、`CloudFailureKind { None, QuotaExceeded, Arrears, ServiceFailure, NetworkFailure, Migration, NotConfigured }`、`CloudFeatureStatus`、`CloudContinuitySnapshot`。
- `CloudServiceContinuity(Func<DateTimeOffset>? clock = null)`：`LocalBasicAtcAvailable`（恒为 true）、`ReportAvailable(feature, detail?)`、`ReportDegraded(feature, failure, detail?)`、`ReportUnavailable(feature, failure, detail?)`、`Report(feature, state, failure, detail?)`、`CanUse(feature)`（仅 Available 为 true）、`GetStatus(feature)`、`Snapshot()`。未上报特性为 Unknown/不可用；故障状态未指定 failure 时按 `ServiceFailure`；Available 清除故障并更新观察时间。只记录适配器上报，不发起网络调用，不阻塞本地 ATC。Host 回归见 [CloudOutageLocalAtcTests](../tests/ChineseAiAtc.Host.Core.Tests/CloudOutageLocalAtcTests.cs)。

## 2026-12-25 · MOD-39 / R16.09 离线账号服务与客户端会话边界

- 模型 `src/ChineseAiAtc.Core/Models/AccountModels.cs`：`AccountChannel { Phone, Email, Username }`、`AccountVerificationPurpose { Register, Login, Recover }`、`AccountOperationStatus { Succeeded, InvalidInput, AccountNotFound, AccountExists, AlreadyVerified, CodeNotFound, CodeExpired, InvalidCode, TooManyCodeAttempts, Cooldown, SessionInvalid, InvalidCredentials, ServiceUnavailable, NotFound, SignedOutLocally, Failed }`、`AccountSession`（会话号、账号号、渠道、规范化地址、令牌、签发/过期 UTC）、`AccountResult`（状态、消息、会话、`OfflineDebugCode`，后者仅离线参考服务返回且文档明示不用于生产）。
- `src/ChineseAiAtc.Core/Services/AccountValidation.cs`：`InvalidIdentifierMessage(channel)`、`TryNormalizeIdentifier(channel, raw, out normalized)`（`Username` 去首尾空白、1–32 字符、拒绝控制字符；旧 `Phone`/`Email` 规则保留）、`IsValidPhone`、`IsValidEmail`、`IsValidPassword`、`IsValidVerificationCode`、`FixedTimeCodeEquals`。
- `IAccountService`：`RequestVerificationCodeAsync`、`RegisterAsync`、`VerifyAsync`、`LoginAsync`、`RecoverAsync`、`LogoutAsync`、`ValidateSessionAsync`、`GetProfileAsync`。`OfflineAccountService(Func<DateTimeOffset>? clock = null, Func<string>? codeGenerator = null, IAccountSessionVault? vault = null)` 提供离线参考实现：验证码 10 分钟有效、重发 60 秒冷却、最多 5 次尝试、PBKDF2-SHA256 100000 次/32 字节/随机盐、会话 30 天、退出或找回撤销会话（找回撤销该账号全部会话）；未注册/重复注册/已核实等返回明确状态。`Username` 渠道的 `RegisterAsync` 直接创建已核实账号并返回会话（无需验证码）；`RequestVerificationCodeAsync`/`VerifyAsync` 返回 `AlreadyVerified`；`RecoverAsync` 返回 `InvalidIdentifier`（不支持离线找回）。账户索引对标识大小写不敏感。
- `IAccountSessionVault`/`InMemoryAccountSessionVault`（仅进程内存，不落盘）与 `AccountScopedDataStore`（按会话账号 ID 存取并在空会话时抛错）。`AccountClient(IAccountService)`：输入校验、只保存最小会话、`CurrentSession`/`CurrentAccountId`、`RequestVerificationCodeAsync`、`RegisterAsync`、`VerifyAsync`、`LoginAsync`、`RecoverAsync`、`LogoutAsync`、`ValidateSessionAsync`、`GetProfileAsync`、`PutAccountValue`/`TryGetAccountValue`/`ClearAccountData`；服务异常返回 `ServiceUnavailable` 并保留当前会话；离线退出 `LogoutAsync` 返回 `SignedOutLocally` 并清空本地会话与数据；`IAccountService` 不可达时通过 `CloudServiceContinuity` 上报 `CloudDependentFeature.Account`，不阻塞本地 ATC。真实云适配器、短信/邮件、OS 受保护持久化 vault 与 Windows 界面验证待做。

## 2026-12-25 · MOD-35 / R06.04、R16.01 离线航线地图层与进度

- `src/ChineseAiAtc.Core/Models/RouteMapModels.cs`：`RouteMapProgressState { Unknown, NotStarted, InProgress, Completed }`、`RouteMapIssueSeverity { Info, Warning, Error }`、`RouteMapIssue`、`RouteMapPoint`、`RouteMapWaypoint`（`HasCoordinates`）、`RouteMapLine`、`RouteMapProgress`、`RouteMapRequest`（`AircraftKey`、`Plan`、`Track`、`NowUtc`、`ArrivalRadiusMeters` 默认 5000）、`RouteMapView`（`Waypoints`、`PlannedRoute`、`ActualTrack`、`VerifiedProgress`、`Ownship`、`OwnshipStale`、`TrackFreshness`、`Progress`、`Issues`）。各图层独立，空集合表示没有绘制数据，不以直线猜测代替。
- `RouteMapService.Update(RouteMapRequest)`：校验机号非空、到达半径为正；按活动计划的 Navlog 生成航点（缺少经纬度明确标记且缺口两侧不连线）；`PlanSignature` 和 `PreviewVersion` 变化时重置进度并保留实际轨迹；按序号推进，只在到达序号对应航点后前进，不跳到后续同名航点（报告 `DUPLICATE_WAYPOINT_NOT_SKIPPED`）；`FlightTrackFreshness.Stale/Missing` 时保留上次进度、`OwnshipStale = true` 并停止推进；改版时已飞轨迹仍来自 `FlightTrackSnapshot`。`RemoveAircraft(string)` 与 `Clear()` 清理缓存进度。
- `HostSessionWorkspace.GetActiveFlightPlan(string aircraftKey)`：仅返回已激活计划（空/未知机号返回 null）。
- `RouteMapWindow(Func<RouteMapView> viewProvider)` 与“航线地图...”入口：Task/Canvas 只读绘制，每秒刷新，底部显示计划、进度与提示；`MainWindow` 从 Bridge 遥测写入 `FlightTrackRecorder`。不连接 MSFS/COM、不修改飞行或电台状态。

## 2026-12-25 · MOD-41 / V41 无线电面板与快捷键冲突检查（离线）

- `RadioPanelShortcutAction { PushToTalk, Readback, FrequencyTransfer }`、`RadioPanelShortcutBinding`（`Action`、`Key`）、`RadioPanelShortcutConflict`（`Key`、`Actions`、`Message`）、`RadioPanelShortcutAnalysis`（`Bindings`、`Conflicts`、`Issues`、`IsValid`）、`RadioPanelContactStatus { NoSession, NoStation, ContactEstablished, AwaitingRadioConfirmation }`、`RadioPanelDeviceView`、`RadioPanelView`、`RadioPanelRequest`。
- `RadioPanelShortcutAnalyzer.IsValidKey(string?)`（字母开头、仅字母数字、长度 1–32）、`ActionLabel(action)`、`Analyze(IReadOnlyList<RadioPanelShortcutBinding>?)`：缺失键、无效键、重复动作与同一键绑定多动作均报告；同键多动作（尤其复诵与转频）为硬冲突，`IsValid` 为 false。
- `RadioPanelService.Build(RadioPanelRequest)`：按 `NowUtc` 与 `StaleAfter`（默认 2 秒）判断无线电状态是否过期；COM1/COM2 按最新观察选取，缺失/过期/不可用分别标注文本；同时报告模拟器发射选择、发射电台可用性与快捷键问题；只读构建，不调谐电台。
- `BridgeRadioTelemetryParser.TryParse(string?, DateTimeOffset, out BridgeRadioTelemetry)`：读取 Bridge 遥测 JSON 中的 `com1Khz`/`com2Khz`/`com1StandbyKhz`/`com2StandbyKhz`/`transmitRadio`，频率范围 118.000–136.995 MHz，格式或范围无效的字段保持未知并写入 `Issues`；不是遥测状态权威来源。
- `HostRadioPanelShortcutStore`（`radio-panel-shortcuts.json`，schema v1，8 KiB 上限，原子写入）：加载不存在/非法/冲突文件时回退默认值并给出警告；`Save` 先校验快捷键再保存。`HostRadioPanelWorkspace(store?)`：`ObserveTelemetry`/`ClearTelemetry`/`Build(...)`/`TrySaveShortcuts(...)`；`HostRadioPanelWorkspaceTests` 覆盖 Bridge 映射、无效字段、JSON 拒绝、快捷键往返/冲突、加载回退与过期状态。 2026-12-26 PC-15 修复后 `Save` 冲突异常消息不再包含 `nameof(settings)` 参数后缀；`HostRadioPanelWorkspaceTests.ShortcutConflictFailureMessageHasNoParameterSuffix` 锁定该行为。
- Host `RadioPanelWindow` 与 `MainWindow` “无线电面板...”入口：显示当前会话、席位、联系状态、发送结果、无线电设备与快捷键冲突；新增“手动调谐”区域，由操作员显式选择 COM1/COM2 并输入目标频率后，经 `LiveAirportBridgeHost.TuneActiveFrequencyAsync` 发出 Bridge TUNE 请求，显示 Bridge 接受/拒绝或失败；不连接真实 COM/音频、不发送语音、不注册全局快捷键。`HostRadioTuneRequestBuilder.TryBuild` 校验遥测新鲜度（≤2 秒）、电台可用性、活动频率、118.000–136.975 MHz/25 kHz 步进与同频拒绝，只构造 `HostRadioTuneRequest`；请求结果仍以 Bridge 的 radioResult 为准。

## 2026-12-25 · MOD-41 / R16.05 仪表板与功能页（离线）

- `src/ChineseAiAtc.Core/Models/DesktopShellModels.cs`：`DashboardConnectionState { Disconnected, WaitingForTelemetry, Connected }`、`ModulePageId { FlightPlanAndNavigation, AirportAndRadar, CrewAndCabin, Voice, RecordsAndReplay, AccountAndUpdate, Diagnostics }`、`ModulePageAvailability { Available, Partial, Unavailable }`、`ModulePageDescriptor`、`DashboardRequest`、`DashboardView`。
- `MainDashboardService.Pages`（7 个功能页）与 `MainDashboardService.Build(DashboardRequest)`：固定显示连接、当前席位、收发/转频、无线电与接管状态，缺测/过期/等待转频显式标注并去重问题；不编造遥测、不强制登录、不调谐电台。 2026-12-26 起 7 页摘要与 `Host` 功能页实际入口/接入状态对齐（计划、机场、机组、语音、记录、账户、诊断），账户页标注离线账户中心已接入而自动更新尚未接入。
- `MainWindow` 顶部仪表板与“功能页...”入口；`ModulePagesWindow` 按页列出现有桌面入口并路由动作；账户与更新、机场与雷达等未接入窗口标注可用性。真实 COM/音频、全局快捷键与 Windows 实机未验。

<a id="r0501-map-preview"></a>
## R05.01 · 独立机场地图离线预览与渲染

`HostAirportMapWorkspace` 从操作员选择的 JSON 文件读取地图请求（`airportRecordId`、`features`、`featureSetComplete`、`visibleLayers`、`zoomLevel`、`centerEastMm`、`centerNorthMm`；每个要素含 `featureId`、`layer`、`name`、`airportRecordId`、`eastMm`、`northMm`、`geometryReliable`、`source`、`observedAtUtc`）。文件上限 2 MiB，使用严格 JSON：拒绝重复属性、未知成员与非法形状；图层名可用 `Runways`/`Taxiways`/`Aprons`/`Stands` 或中文“跑道/滑行道/机坪/机位”。评估时间默认取当前主机 UTC；显式传入的评估时间必须为 UTC。地图仍由 `AirportMapService.BuildMapView` 决定是否接受：可信来源、同一机场、要素 ID 唯一、UTC 30 秒内且要素集合声明完整；不可信/过期/错误机场/重复要素被降级跳过，几何不可靠要素保留但坐标清空、不画到 (0,0)。空图层保留说明，不代表实地不存在。

WPF `AirportMapWindow` 由主窗口“机场地图...”打开，以 Canvas 按东向/北向 mm 绘制可靠点要素，支持四类图层开关（只改变显示，不改变证据判断），并列出图层说明、要素清单、未绘制要素和地图问题。窗口不连接 MSFS、COM 或实时交通，不生成滑行许可；真实机场设施数据与实机验证仍归 PC-04/PC-05。


<a id="r1608-safe-exit"></a>
## R16.08 · 安全退出、凭据与会话文件清理（离线）

`HostSafeExitService(string applicationDirectory, Func<int, DateTimeOffset?>? processStartedAtUtc = null, Func<DateTimeOffset>? utcNow = null)`：默认应用数据目录 `%LOCALAPPDATA%/ChineseAiAtcPro`。对象使用应用自有文件 `active-session.json`（schemaVersion 1，含 `internetCafeMode`、`processId`、`processStartedAtUtc`）与策略文件 `session-policy.json`（schemaVersion 1，`internetCafeMode` 布尔）。`BeginSession(int processId, bool internetCafeMode)` 在已有标记时拒绝覆盖；`CompleteSession(bool internetCafeMode)` 正常退出删除标记，网吧模式再删除凭据/账号设置（`simbrief-authorization.json`、`simbrief-settings.json`、`doubao-stt-settings.json`、`doubao-tts-settings.json`）和会话文件（`processed-events.jsonl`、`flight-identities.jsonl`、`history/`、`flights/`），保留音频、机模档案、回读、机组和无线电快捷键等非敏感偏好；`RecoverPreviousSession()` 在启动时使用：标记进程仍存活则保留，进程已死亡则按标记或当前策略清理，标记无效只报告不删除；`LoadInternetCafeMode(out string message)`/`SaveInternetCafeMode(bool)` 读写策略，非法策略回退家庭模式。清理只作用于应用数据目录，拒绝重解析点，任何删除失败或残留目录会记录到 `Issues` 并保留标记供下次重试。`MainWindow` 的“网吧模式（退出时清理凭据与会话文件）”复选框保存策略，启动时先恢复再创建历史/航班存储，`OnClosed` 停采集并释放 Bridge 后执行安全退出。不实现 Windows 安装程序、第三方地景清理或真实 COM/音频。

<a id="r0303-manual-tuning"></a>
## R03.03 · 驾驶舱手调检测（离线）

- `src/ChineseAiAtc.Core/Models/CockpitManualTuningModels.cs`：`CockpitManualTuningStatus { Baseline, Unchanged, ExpectedChange, ManualChange, Unavailable, StaleObservation }`；`CockpitManualTuningResult` 含 `Unit`、`Status`、`IsManualChange`、`ActiveChanged`/`StandbyChanged`、`ActiveMatchedExpectation`/`StandbyMatchedExpectation`、变化前后的活动/备用 `MHz`、`ObservedAt` 与 `Message`。
- `CockpitManualTuningDetector.Observe(RadioState state, decimal? expectedActiveFrequencyMHz = null, decimal? expectedStandbyFrequencyMHz = null)`：首次观测建立基线；活动/备用频率变化且未匹配对应预期时返回 `ManualChange`，匹配时为 `ExpectedChange`；无变化 `Unchanged`；`IsAvailable` 为 false 或活动频率为空时清除该 COM 基线并返回 `Unavailable`；时间戳不晚于上次的观测返回 `StaleObservation` 且不更新基线。`Forget(RadioUnit)`/`Reset()` 清除状态。检测器只报告变化，不调谐电台、不取消在途命令、不改变会话；调用方命中后应停止自动流程、重读设备并转人工确认。
- `HostRadioPanelWorkspace.ObserveTelemetry` 调用检测器，手动变化的信息并入 `Build` 的 `Issues`；`ClearTelemetry` 清除检测基线与提示。Host 无线电面板现可通过操作员点击“调谐活动频率”经 Bridge TUNE 发出显式调谐请求；手调检测仍不自动触发任何调谐或会话状态变更，自动流程撤权与主备读回仍待验证（PC-03/PC-06/LIVE-01/02）。

<a id="r0110-host-offline-preview"></a>
## R01.10 · Host 离线许可审核预览

- `src/ChineseAiAtc.Host.Core/HostClearanceReviewWorkspace.cs`：`HostClearanceReviewRequest`（Callsign、AirportId、AtcStation ActiveStation、FlightPhase FlightPhase、AtcIntent Intent、Runway、GroundRouteId、DateTimeOffset? NowUtc、OfflineEvidencePolicy? Policy、HostClearanceEvidence Evidence）、`HostClearanceEvidence`（TrafficStatus、RunwayStatus、RunwayDesignator、Metar、MetarObservedAtUtc、ActiveRadioVerified、StandAreaStatus、GroundRouteStatus、RunwayCrossingStatus）、`HostClearanceReviewResult(bool Evaluated, string Message, ClearanceValidationResult? Validation, OperationalClearanceEvidenceSnapshot? Evidence, string SessionId)`。
- `HostClearanceReviewWorkspace.ReviewFileAsync(string? filePath, CancellationToken = default)` 与 `ReviewAsync(string? json, CancellationToken = default)`：UTF-8 文件上限 2 MiB，JSON 拒绝未知成员与非法形状，枚举接受名称或数值；`NowUtc` 提供时统一转换为 UTC，否则使用主机当前 UTC；缺省 policy 不信任任何观测来源，提供 METAR 时必须可解析且同时给出 `MetarObservedAtUtc`；经 `OfflineOperationalClearanceEvidenceProvider` → `OperationalClearanceGate` 审核，返回失败项、证据快照和会话 ID。审核通过只表示可提交管制员复核，不表示已发出许可；不接 MSFS、COM、网络、现有会话或航班记录。
- `src/ChineseAiAtc.Host/ClearanceReviewWindow.xaml(.cs)`：只读离线窗口，列出审核结果、失败项与证据快照；由主窗口“许可审核...”按钮打开。真实生产证据提供器、Host 实际流程接线、MSFS 2024 飞行执行证据与实机验证仍待完成。

<a id="r0401-host-ownship-strip"></a>
## R04.01 · Host 自机飞行条（离线）

- `src/ChineseAiAtc.Host.Core/HostOwnshipStripWorkspace.cs`：`HostOwnshipStripWorkspace(OwnshipFlightStripOptions? options = null)`、`bool Observe(string? telemetryJson, string? callsign, string? flightPhase, DateTimeOffset nowUtc, out OwnshipFlightStrip strip)`、`OwnshipFlightStrip Build(DateTimeOffset nowUtc)`、`void Clear()`。`Observe` 解析 Bridge 遥测为 `OwnshipObservation`，节流、新鲜度与缺测处理由 Core `OwnshipFlightStripAssembler` 完成；无效遥测保留上一观测并随 `nowUtc` 老化，呼号缺失不写入占位值；时间必须为 UTC。
- `src/ChineseAiAtc.Host/RouteMapWindow.xaml.cs`：构造函数增加可选 `Func<OwnshipFlightStrip>? stripProvider`，在 `StripText` 显示 `DisplayText`、缺测字段与问题；未提供提供器时显示“自机飞行条：未提供。”。`MainWindow` 以当前会话摘要的呼号和阶段驱动飞行条，会话变化时清空。
- 只读离线适配器：不连接 MSFS、COM 或网络，不伪造呼号、位置或飞行阶段，不代表实机遥测验证。

<a id="r0901-aircraft-link"></a>
## R09.01 · 检查单机模联动与换机重验（离线）

- `src/ChineseAiAtc.Host.Core/HostChecklistAircraftLinkWorkspace.cs`：`HostChecklistAircraftLinkWorkspace(string filePath)` 读写 `%LOCALAPPDATA%/ChineseAiAtcPro/checklist-aircraft-links.json`（schemaVersion 1、最多 100 条、文件上限 128 KiB）。`Load()`、`Find(string? title)`、`Bind(string? title, ChecklistAircraftClass)`、`Unbind(string? title)`、`LinkCount`、`LoadStatus`、`HadLoadWarning`；标题按去除首尾空白后 1–256 个非控制字符校验并以不区分大小写方式匹配；重复/非法/超限记录在加载时忽略并警告，非法绑定抛 `ArgumentException`，超限抛 `InvalidOperationException`；保存采用同目录临时文件加原子覆盖，失败回滚内存。只保存操作员显式声明，不根据标题推断类别。
- `HostChecklistAircraftLinkTracker`：`Observe(BridgeAircraftIdentity)` 返回 `HostChecklistAircraftLinkUpdate(IsFirstObservation, IdentityChanged, IsAvailable, Title, LinkedClass, Message)`；`SourceKey` 包含 Bridge 进程实例、连接代次与标题，标题变化、进程/代次变化或身份不可用均视为身份变化；身份不可用时不给出联动类别，也不沿用旧标题。
- `CopilotChecklistSession.RevalidateForAircraftChange(ChecklistAircraftClass? aircraftClass = null)` 与 `HostCopilotChecklistWorkspace.RevalidateForAircraftChange(...)`：清空全部阶段确认并回到 `Preflight`，指定类别时切换到该类别（同类也会重验）；未指定时保留当前本地类别并要求人工确认。`HostCopilotChecklistWorkspace` 在自动读项开启时只把当前项加入统一音频队列，不自动确认。
- `CopilotChecklistWindow` 增加“机模联动”区：显示当前身份/联动状态、绑定到所选类别、解除联动按钮；每 1 秒读取最新 `BridgeTelemetryObservation` 的机模标题（`BridgeAircraftIdentityReader` 的 6 秒新鲜度约束），身份变化/失效时调用重验；`MainWindow` 将 `_bridgeSupervisor` 传入窗口。只读离线，不连接 MSFS/COM/网络，不实现真实机模探测、各机型专属程序内容、真实 TTS 或音频。

<a id="r1704-simbrief-route-normalization"></a>
## R17.04 · SimBrief OFP 航路规范化（离线 Core）

- `src/ChineseAiAtc.Core/Services/SimBriefRoutePlanBuilder.cs`：`RoutePlanBuildResult(RoutePlan? Plan, IReadOnlyList<RouteWaypointClaim> Waypoints, IReadOnlyList<SimBriefPlanIssue> Issues, bool IsComplete)`，属性 `IsUsable => Plan is not null`、`NavigationIdentityValidated => false`；`Build(SimBriefPlanResult? plan, string? originAirportId, string? destinationAirportId, string? navigationVersion, string? departurePositionId = null, string? approachPositionId = null)`。起降机场必须不同且满足项目编号格式，导航版本必填，离站/进近席位必须成对（任一单独提供都报 `ROUTE_TERMINALS_REQUIRED`）。计划优先使用 navlog 航点（必须全部带合法标识）；无 navlog 时使用 `SimBriefRouteParser` 的结构化航段，SID/STAR 已提供但未展开时报告 `ROUTE_PROCEDURE_NOT_EXPANDED` 并保持不完整。重复同名航点按出现顺序生成 `FIX:<id>`、`FIX:<id>#2`…；坐标缺失/一维/越界置空并报告 `ROUTE_COORDINATE_INCOMPLETE`，不填写城市或归属来源。结构化航路限制 token（如 `F350`）只挂到 From/To 精确匹配的航段，未匹配/多匹配/冲突分别报告 `ROUTE_BAND_UNMATCHED`、`ROUTE_BAND_AMBIGUOUS`、`ROUTE_BAND_CONFLICT`。断链、自环、非法航点、航点不足均 fail-closed 返回无计划。
- 不验证导航数据身份、不接真实飞行计划或 COM；`RouteWaypointClaim.CityId`/`Latitude`/`Longitude`/`AttributionSource` 保持可见缺测，后续由调用方决定是否补证。

<a id="r1704-host-plan-release"></a>
## R17.04 · Host 从已确认飞行计划激活离线放行状态

- `HostRouteReleaseCoordinator.ActivatePlanFiles(string flightKey, SimBriefPlanResult? plan, string? originAirportId, string? destinationAirportId, string? navigationVersion, string? departurePositionId, string? approachPositionId, string? catalogPath, string? expectedSha256)` 与 `ActivatePlan(..., string? catalogJson, string? expectedSha256)`：先以 `SimBriefRoutePlanBuilder.Build` 规范化（必须 `IsUsable && IsComplete`，否则返回问题码列表且不改变活动状态），再读取审核包并调用 `RouteReleaseGate.Activate`。机场项目编号、导航版本、离/进近席位由操作员提供；审核包与独立 SHA-256 必填。不验证导航身份、不接 COM/AtcSession、不发布许可或转频；`ACTIVE` 仅表示离线放行状态已发布。
- `RoutePreviewWindow` 新增“当前计划放行”页（`PlanOriginBox`、`PlanDestinationBox`、`PlanNavigationVersionBox`、`PlanDeparturePositionBox`、`PlanApproachPositionBox`、`ActivatePlanButton`、`PlanReleaseStatusText`），审核包路径与 SHA 沿用“放行 / 改航”页；`MainWindow` 与 `CoverageWindow` 传入当前会话的 `Func<SimBriefPlanResult?>`（`HostSessionWorkspace.GetActiveFlightPlan(aircraftKey)?.Plan`）。机场目录未保存可离线映射的模拟器标识，因此不从 ICAO 自动猜项目机场编号。


<a id="mod19-bridge-radio-tune"></a>
## MOD-19 · Host Bridge 活动频率调谐请求（离线客户端）

- `src/ChineseAiAtc.Core/Services/LiveAirportBridgeHost.cs`：`TuneActiveFrequencyAsync(RadioUnit unit, int expectedKhz, int targetKhz, CancellationToken cancellationToken = default)` 返回 `Task<BridgeRadioTuneResult>`。`BridgeRadioTuneResult(ulong Id, ulong Generation, bool Accepted, string Reason)`，失败原因如 `unsupported_radio`、`target_outside_supported_channels`、`already_tuned`、`not_connected`、`stale_readback`、`request_id_exhausted`、`bridge_write_failed`、`bridge_wait_failed`/超时、`bridge_reset`、`bridge_stopped`。
- 只支持 COM1/COM2 与 118000–136975 kHz、25 kHz 步进；发送 Host→Bridge 的 `TUNE <id> <generation> <radio> <expectedKhz> <targetKhz>`，按返回的 `radioResult` 匹配 id/代次与状态。要求桥接已连接且遥测新鲜；不直接访问真实 COM，不接 AtcSession/席位/复诵规则。fixture 验证协议，真实无线电与界面未验证。

<a id="mod36-traffic-display"></a>
## MOD-36 / MOD-37 · 交通展示与多人能力（离线）

- `src/ChineseAiAtc.Host.Core/HostTrafficDisplayService.cs`：`HostTrafficDisplay.From(BridgeTrafficObservation? traffic)`；`HostTrafficSnapshotState { Unavailable, Partial, Complete }`；`HostTrafficDisplay(State, StatusText, DetailText, Rows, CanPromoteAny)`；`HostTrafficDisplayRow(Target, Source, Classification, SourceTimestamp, SampleAgeSeconds, CanEstablishSession)`。来源固定 `MSFS2024_SIMCONNECT`；部分快照显示问题、计数与“仅可观察、不可建会话/不可断言无目标”说明；桥接未提供可信 AI/对象分类时显示“交通类型未知”，不猜测。
- `src/ChineseAiAtc.Core/Models/MultiplayerTrafficModels.cs`：`MultiplayerCapabilityInfo.Unavailable(reason)`、`SimulatorOnly(visibleScope)`、`Observable(visibleScope, canEnumerateTargets)`；`MultiplayerTrafficPresenter.Present(MultiplayerCapabilityInfo? capability, IReadOnlyList<MultiplayerObservedTarget>? observed)` 输出 `MultiplayerTrafficView`；仅当能力为可观察且来源明确标记联机时才标为“已确认联机来源”；未取得目标不表示联机人数为零；目标键去重并限量 128 字符。
- `MainWindow` 的 `TrafficGrid` 绑定 `HostTrafficDisplayRow`，显示快照状态文本与来源/年龄列；仅在完整快照中允许建立交通会话；`MultiplayerStatusText` 显示能力、可见范围与限制说明。真实 MSFS 枚举/多人来源待实机验证。

<a id="mod39-host-account-window"></a>
## MOD-39 · Host 离线账户窗口

- `src/ChineseAiAtc.Host/AccountWindow.xaml(.cs)` 与 `MainWindow`/`ModulePagesWindow` 入口：包含“登录 / 注册 / 找回密码”三态，字段为用户名、密码、显示名（注册）、新密码/确认新密码（找回）与“记住用户名和密码（本机）”选项；`AccountChannel.Username` 支持任意用户名 1–32 字符，无需手机号/邮箱/验证码；注册成功自动登录；找回密码无需验证码，离线参考服务不验证真实身份；会话令牌仅当前窗口内存。旧手机/邮箱/验证码流程保留在 Core 服务边界兼容适配器。
- `src/ChineseAiAtc.Core/Services/OfflineAccountService.cs` 构造第三参 `accountStorePath`：加载/原子写回 `offline-accounts.json`（账号标识、显示名、PBKDF2-SHA256 盐/哈希，无明文密码）；Username `RecoverAsync` 重设密码、置 Verified 并撤销该账号全部会话，未知用户返回 `AccountNotFound`。`src/ChineseAiAtc.Host/AccountRememberStore.cs` 用 Windows DPAPI 加密密码保存 `account-remember.json`，供 `AccountWindow` 下次打开自动填充；DPAPI 失败不保存；真实云账号、找回身份校验、Windows 实机与 PC-16 仍待验证。
- 新增 `tests/ChineseAiAtc.Core.Tests/AccountServiceTests.cs` 的 `UsernameRecoveryAndAccountStorePersistAcrossRestart` 覆盖找回、会话撤销、重启持久化与无明文密码；账户测试 10/10，Core 1600/1600。
- 界面重做：`AccountWindow.xaml` 使用 `WindowStyle=None`、`ResizeMode=NoResize`、`Source="/Assets/login-background.png"`（840x1250）深蓝塔台背景；登录/注册/找回密码由链接切换，密码框 `PasswordChanged` 控制占位符，程序按 `SystemParameters.WorkArea` 收缩窗口高度/宽度并保留 ScrollViewer；账号框、记住框、找回字段与 `AccountRememberStore` 逻辑未变。

<a id="v01-http-ai"></a>
## V01 · OpenAI 兼容 HTTP AI 候选提供方（离线接入）

- `src/ChineseAiAtc.Core/Models/AiProviderSettingsModels.cs`：`AiProviderSettings`（`Endpoint` 默认 `https://api.openai.com/v1/chat/completions`、`Model`、`ApiKeyEnvironmentVariable` 默认 `CHINESE_ATC_AI_API_KEY`、`TimeoutSeconds` 默认 20）；`AiProviderSettingsValidator.Validate` 校验端点 HTTPS/形状、模型与变量名、超时范围，凭据只从环境变量读取且不写入设置/日志。
- `src/ChineseAiAtc.Core/Services/HttpAiIntentCandidateProvider.cs`：实现 `IAiIntentCandidateProvider`，`ProviderId = http-chat:<model>`；`TryGetCandidateAsync(AiIntentCandidateContext, CancellationToken)` 在消息为空/超长（>2000 字符）、缺少凭据、非 2xx、超时、响应超限（256 KiB）或无法解析 JSON 时返回 `null`，由确定性规则回退；只产生候选，不执行许可决策；Host 可通过 `CHINESE_ATC_AI_MODEL`、`CHINESE_ATC_AI_ENDPOINT`、`CHINESE_ATC_AI_API_KEY_VARIABLE` 环境变量启用，真实端点/模型/网络验证属 PC-20。

<a id="mod16-doubao-clients"></a>
## MOD-16 / MOD-17 · 豆包 v3 语音协议与客户端（离线）

- `src/ChineseAiAtc.Core/Services/DoubaoSpeechProtocol.cs`：`DoubaoSpeechFrame` 与 `DoubaoSpeechProtocol`（协议版本 1、HeaderSize 1、标志位 0/1/2/3/4、序列化 none/json、压缩 none/gzip；事件 `StartConnection=1`、`ConnectionStarted=50`、`ConnectionFailed=51`、`ConnectionFinished=52`、`StartSession=100`、`CancelSession=101`、`FinishSession=102`、`SessionStarted=150`、`SessionCancelled=151`、`SessionFinished=152`、`SessionFailed=153` 等；`BuildFrame`/事件帧/音频帧/`BuildTtsPayload`/`TryParseFrame`/`DecodePayload` 等），帧头与事件校验失败不抛网络异常。请求序列标志位 0b0100 仅配事件帧；`TryParseFrame` 对标志位与序列校验严格。
- `src/ChineseAiAtc.Core/Models/DoubaoSpeechClientModels.cs`：`DoubaoSttChunk(Text, IsFinal)`、`DoubaoSttResult(Completed, Text, Chunks, Error)`、`DoubaoTtsResult(Completed, Pcm, Error)`。`DoubaoSpeechAuthentication.TryBuildSttHeaders/TryBuildTtsHeaders` 从环境变量构造鉴权头，不落盘、不回显；`DoubaoSttClient.TranscribePcmAsync(...)` 为流式识别调用（s16le PCM 输入，返回文本/分片/完成/错误），`DoubaoTtsClient.SynthesizePcmAsync(...)` 为 TTS 调用（返回 s16le PCM/完成/错误）。
- 只做协议编解码与调用客户端；真实豆包账号/授权、网络、模型/音色、额度与音频播放未验证，Host 实际语音接入仍属后续工作与 PC-12。

<a id="mod32-cloud-backup"></a>
## MOD-32 · 可选云备份（同步目录实现）

- `src/ChineseAiAtc.Core/Models/CloudBackupModels.cs`：`CloudBackupPolicy(Enabled, KeepPerFlight=5≤50, MaxUploadBytes=8MiB≤32MiB)`、`CloudBackupResult`、`CloudBackupRestoreResult`、`CloudBackupUploadResult`；`CloudBackupService` 构造策略与航班日志/备份目录，`ListBackupsAsync`、`BackupFlightAsync(flightId,...)`（单个航班 JSONL 导出、最多保留份数、超限拒绝）、`RestoreAsync(remoteName,...)`（校验导出文件，BOM 容忍，原子恢复可选本地路径）。`CloudBackupTransport` 定义可替换传输（默认本地/同步目录复制）；不包含具体云服务 SDK/API。
- `src/ChineseAiAtc.Host.Core/HostCloudBackupWorkspace.cs`：`FlightsDirectory`/`DataDirectory`/`SettingsPath`（`cloud-backup-settings.json`）/`Settings`/`LoadStatus`/`HadLoadWarning`；`SaveSettings` 拒绝未知属性/非法值并原子写入；`BackupAllAsync` 去重航班后逐个备份、取消传播、错误汇总；`ListBackupsAsync`/`RestoreAsync`。`CloudBackupWindow` 提供配置、刷新、备份全部/单航班、恢复与日志；“账户/云备份”由 Host 入口打开。未接云 API/真实同步，不改变本地基础管制。

<a id="mod42-installer-scripts"></a>
## MOD-42 · 单 Windows 安装包脚本（离线，未实测）

- `installer/Chinese-AI-ATC-Pro.iss`（Inno Setup 6）：`AppId {B7B2E4A1-6C9D-4C3B-9E1D-5F2A7C8D9E01}`、`PrivilegesRequired=lowest`、安装到 `{localappdata}\Programs\Chinese AI ATC Pro`、输出 `dist\Chinese-AI-ATC-Pro-Setup.exe`、安装后运行 `detect-environment.ps1`、卸载询问删除 `{userappdata}\ChineseAiAtcPro`。`installer/build-installer.ps1` 调用 dotnet publish win-x64 与 ISCC 并保证只生成单个 Setup.exe；`installer/update-feed.example.json` 为清单样例。
- `tools/detect-environment.ps1`：检测 Windows 版本、.NET 8 WindowsDesktop 运行时、MSFS 2024 注册表/商店包/Steam/包路径并写 `environment-report.json`；`tools/update-check.ps1`：只允许 HTTPS、清单 schemaVersion=1/productId=ChineseAiAtcPro、版本比较、唯一 Setup 文件名与可选 SHA-256、silent 运行。`src/ChineseAiAtc.Core/Services/InstallationPlanService.cs` 与 `Models/InstallationModels.cs` 定义安装/卸载操作、文件哈希/大小校验、更新版本校验、已知用户数据路径、单包命名常量，均为纯逻辑（无 Windows API 调用）。所有脚本未在 Windows 构建或真实安装环境验证；不得宣布安装程序已验收。

## R04.09 · Host 飞行员接管入口（离线范围）
- `HostPilotTakeoverFactory.CreateDefault(HostSessionWorkspace workspace, GlobalAudioManager audio, Func<DateTimeOffset>? clock = null)` 返回 `HostPilotTakeoverCoordinator`，默认接入 `HostVoiceRadarGuidanceCoordinator`、`HostAutopilotLinkageCoordinator`、`HostApproachSequenceCoordinator`、`HostApproachGuidanceCoordinator`、`HostRunwayConflictCoordinator`；工厂只组合对象，不馈入遥测、不产生许可或转频。
- `MainWindow` 顶部提供“飞行员接管/解除接管”按钮，对所选会话调用 `EngageTakeover` 与 `ReleaseTakeover(explicitPilotConfirmation: true)`，结果写入日志与仪表板；解除不会重新启用自动驾驶联动或恢复已撤销语音引导。真实 MSFS 自动驾驶、语音输出与实机接管仍属 PC-09/PC-10。

## Host 自动化联动控制台（离线入口）

- `HostPilotTakeoverFactory.CreateDefaultSet(HostSessionWorkspace workspace, GlobalAudioManager audio, Func<DateTimeOffset>? clock = null)` 返回 `HostAutomationCoordinators`，一次创建共享的统一接管、语音雷达引导、自动驾驶联动、进近排序、进近引导、跑道冲突、滑行引导协调器；`CreateDefault` 返回同一集合中的 `Takeover`，保证桌面按钮与控制台操作同一实例。
- `HostAutomationConsoleWorkspace.Execute(string? aircraftKey, HostAutomationConsoleAction action, bool manual, string? payloadJson)`：支持 `AutopilotEnable`/`AutopilotDisable`/`AutopilotManualControl`/`ApproachManualGoAround`（无需载荷）及 `AutopilotLinkage`/`VoiceGuidance`/`ApproachSequence`/`ApproachGuidance`/`RunwayConflict`/`TaxiGuidance`（严格 JSON 载荷，字段分别对应 `Host*Update` 模型）。来源固定按 `AircraftObservationTrust.OperatorConfirmed` 传入；解析/参数失败时 `Processed=false`，协调器业务拒绝仍如实返回结果 JSON 与消息。控制台不推断数据、不执行真实联动、语音或渲染。
- `AutomationConsoleWindow(HostAutomationConsoleWorkspace console, HostSessionWorkspace sessions, string? preferredAircraftKey = null)`：桌面离线控制台，选择会话与动作、可选手动入口、输入 JSON 载荷并显示协调器结果与“离线”提示；`MainWindow` 的“自动化联动...”按钮打开它。


<a id="mod40-provider-adapters"></a>
## MOD-40 · 离线云提供方适配层

- `src/ChineseAiAtc.Core/Models/CloudProviderAdapterModels.cs`：`CloudProviderCapability`（SmsVerification/EmailVerification/OptionalBackup/AccountSession/Migration；None=0）、`CloudProviderReadiness`（VerificationRequired/Ready/Unavailable）、`CloudProviderDescriptor`、`CloudProviderSelectionRequest`、`CloudProviderSelectionResult`、`CloudProviderMigrationStep`、`CloudProviderMigrationPlan`（`PreviewOnly=true`）。
- `src/ChineseAiAtc.Core/Services/CloudProviderAdapters.cs`：`ICloudProviderAdapter.EvaluateSelection/PlanMigration`；`EvaluationCloudProviderAdapter` 只按提供方 `Service` 文本声明短信/邮件能力，`AccountVerified` 需评估标记与 `VerificationStatus == "account-verified"` 同时成立；`CloudProviderAdapterCatalog.FromEvaluation(CloudServiceEvaluation)`、`Descriptors`、`Select(providerId, request)`、`PlanMigration(providerId, request)`。缺能力/地域不符/套餐不在公开价格/资格或确认未核实均失败并返回问题；迁移计划为 4 步预览，不执行、不调用云 API。
- 离线范围；真实云账号、短信发送、套餐实际可用性与外部网络属 PC-16。

<a id="bridge-rename"></a>
## Bridge 可执行文件更名（离线范围）

- 原生 Bridge 输出与所有有效引用统一为 `ChineseAiAtcBridge.exe`，SimConnect 应用名为 `Chinese AI ATC Pro Bridge`；`LiveAirportBridgeHost`、`SystemDiagnosticsService.BridgeFileName` 与 `tools/review_bridge_report.py` 均以新名为准。构造 `LiveAirportBridgeHost` 时文件名不是 `ChineseAiAtcBridge.exe` 会抛出 `ArgumentException`。
- 未改 Bridge/无线电协议；真实 MSFS/COM/音频验证边界不变，见 `docs/PC_TEST_GUIDE.md`。


<a id="current-airport-identification"></a>
## 当前机场自动识别与项目频率数据加载（R01.04 离线整合）

- `HostCurrentAirportWorkspace`（`src/ChineseAiAtc.Host.Core/HostCurrentAirportWorkspace.cs`）：构造参数为 `AirportCatalog`、`MsfsAirportMappingLedger`、可选 `FrequencyPlan`、5 海里识别半径、10 秒遥测新鲜度和映射来源文本；只有 `verified-match` 且设施审核 `verified` 的机场才参与识别。`Observe(AircraftSnapshot?, DateTimeOffset)` 返回 `HostCurrentAirportObservation`（`State`：`NoTelemetry/StaleTelemetry/MappingUnavailable/Unmatched/Ambiguous/Identified`，以及机场项目键、ICAO、距离、说明消息和数据集合）。`Ambiguous` 为两个合格候选相距不足 1 海里；非空中高于机场标高 5000 英尺视为飞越不算进入机场；识别成功后从频率计划按 `airportRecordId` 载入席位的 `Station/DisplayName/Frequency/Spacing/Enabled`、城市 ACC 扇区、相关交接路线；不选择活动席位、不写 COM。
- `HostAirportMappingLedgerStore`：`DefaultFilePath = %LOCALAPPDATA%\ChineseAiAtcPro\msfs-airport-mapping.json`；`LoadActive(catalog, bundledLedger, out sourceText, userLedgerPath?)` 在用户账本存在时反序列化并执行 `MsfsAirportMappingLedgerValidator.Validate`，任何读取/JSON/结构问题都会明确报“用户映射账本不可用，已使用内置基线”并回退，不会用损坏账本识别。当前内置基线 0/270 已核验，因此运行时会诚实报告 `MappingUnavailable`，需在 PC-01 审核映射后向用户文件导入已审核账本（后续发布可随安装包提供）。
- `CurrentAirportWindow` 每秒显示 `Current`，展示席位/区调/交接路线三个只读表和映射来源；`MainWindow` 的仪表板“当前机场”状态与“当前机场...”按钮已接入。判定与加载为离线逻辑，不连接 MSFS/COM，不自动转频或换席。

<a id="ui-console-redesign"></a>
## 桌面界面：主控制台与登录窗口（2026-12-27）

- `MainWindow`（`src/ChineseAiAtc.Host/MainWindow.xaml`）改为无系统标题栏的深蓝控制台；`Window_MouseLeftButtonDown` 提供拖动，最小化/最大化/关闭按钮保留窗口控制；`SidebarDashboard_Click`、`SidebarGroup_Click`、`SidebarSearchBox_TextChanged` 切换“管制台/工具抽屉/分组/搜索”；`QuickConnectButton_Click` 连接或断开 Bridge，`InternetCafeModeCheckBox_Changed` 切换网吧模式；`CallLogEmptyState` 在无通话记录时显示占位文本，`AppendLog` 后隐藏。
- 状态卡由 `MainWindow.UpdateDashboard` 更新：`HeaderConnectionText`、`HeaderAirportText`、`HeaderStationText`、`HeaderRadioText`、`HeaderTakeoverText`、`SidebarConnectionText`、`Dashboard*Text`；顶部连接按钮与侧栏连接按钮都走 `QuickConnectButton_Click`。原有 `SessionGrid`、`TrafficGrid`、`BridgePathBox`/`BridgeStationCombo`/`ConnectBridgeButton`、`ModulePagesButton` 与全部功能按钮在 `ToolsPanel` 中保留，按 `ToolsGroup*` 分组显示。
- `AccountWindow` 使用 `Assets/login-background.png` 全窗背景与半透明登录卡片；`UsernameBox`/`PasswordBox`/`RememberCheckBox`/`ForgotPasswordButton`/`LoginButton`/`RegisterButton`/`RecoverButton`/`SessionText` 等既有名称不变，`LoginSwitchPanel`/`RegisterSwitchPanel`/`RecoverSwitchPanel` 三态面板切换。保留任意用户名校验、离线账户文件、用户名找回与 DPAPI 记住登录。
- 资源：`Assets/login-background.png` 与 `Assets/main-background.png` 均通过 `ChineseAiAtc.Host.csproj` 的 `Resource` 编入程序集；窗口背景不依赖网络或外部文件。

## 2026-12-28 · 待复诵身份与许可话术授权审计

- `AtcSession.SetPendingReadbackInstruction` 要求已知会话呼号、规范化后与指令呼号一致；未知身份或不匹配分别抛出 `InvalidOperationException` / `ArgumentException`，且不改变已有待复诵、活动播报、转频授权。V2 `RequireReadback` 在共享锁内首先调用相同验证，失败不会撤销已有交接。
- `GenerateApprovedPhraseologyAsync` 只在成功消费当前独立审批并生成已授权话术后追加 `OperationalClearancePhraseologyAuthorized`。事件关联审批 ID、提案、运行审核及证据快照、精确话术文本；`AtcPhraseologyApprovalAudit` 保存审批 ID、场景、审批/到期 UTC 及可选激活计划版本。审批 ID 非空白、最多 128 字符且无控制字符。
- JSONL 写入 schema v4，保留 v1–v3 读取能力；新事件不接受旧版信封，核对事件/审批/提案/证据身份、场景、审核结果、时间和运行证据字段，不允许其他事件夹带审批审计。历史读取 `ReadClearanceReviewHistory` 包含授权事件。审计只记录生成，不能用于重放审批、播报、调频、控制设备或证明真实执行；持久化仍遵循现有 degraded 机制。

## 2026-12-28 · Host 实际会话许可生成入口

- `HostOperationalClearanceRuntime` 显式组合三类受信任进程内依赖：`IHostClearanceInstructionSource`（当前机场、精确候选字段、可选已核验航链）、`IOperationalClearanceEvidenceProvider`（运行证据）、`IAtcPhraseologyClearanceAuthority`（独立审批）。不从 JSON 文件、AI 候选、飞行员报告值生成权威字段；未配置运行时默认无许可。
- `HostSessionWorkspace(..., clearanceRuntime: ...)` 将运行门与独立审批源传入所有工作区创建/恢复会话。构造时传入的既有 manager 会话不自动获授信。 `GenerateCurrentClearancePhraseologyAsync(routed, cancellationToken)` 仅接受实际当前注册会话最新路由回复，对应原始通话日志重新确定性解析，拒绝不可信字段、错席位、错会话、重放及未提供精确快照候选。候选绑定本次 `HostClearanceInstructionContext` 原对象；独立审批仍由 Core 正式入口完成。
- `MainWindow.SubmitMessageAsync` 调用上述入口，未配置可信来源时保留旧等待答复；独立授权成功时显示“已授权生成，未播报”，不将许可或相矛盾的等待回复送入语音队列。失效会话的旧回复也不播报。Core 正式入口可接收会话存活守卫，异步审核恢复 Host 调用上下文，返回 `ClearanceExpiresAtUtc`；后续播报仍需重新核验当前会话、证据有效期及审批时效。
- 当前默认桌面启动未部署真实的三类运行时来源，不能声称运行许可已真实签发。离线复核窗口继续独立运行，语音/复诵/COM/MSFS 实际执行不在本子范围。

## 2026-12-28 · 2-2 运行许可证据 provenance 与 Host 数据源

- `OperationalEvidenceField`：`ActiveRadio/Runway/GroundRouteId/StandAreaStatus/GroundRouteStatus/RunwayCrossingStatus/RunwayOccupancy/WeatherStatus/TrafficStatus`；`OperationalEvidenceTrust`：`Untrusted/Trusted`；`OperationalEvidenceProvenance(Source, ObservedAtUtc, Trust, Detail?)`。`OperationalClearanceEvidenceSnapshot.Provenance` 缺省空字典。
- `OperationalClearanceGate` 构造新增可选 `maximumWeatherEvidenceAge`（默认 90 分钟，最多 6 小时）；`ClearanceValidationFailure.EvidenceNotTrusted` 追加在末尾，不移动既有数值。校验只接受 UTC 时间，缺来源/非法结构、未信任、超龄分别拒绝；天气只使用天气独立时效。`OfflineOperationalClearanceEvidenceProvider` 为输出补齐 provenance，电台项反映输入验证状态。
- `HostOperationalClearancePolicy`（默认不信任任何来源；`TrustGroundSource/TrustedGroundSource/TrustRadioObservation/TrustWeatherObservation/TrustRunwayObservation/TrustTrafficProjection`、`MaximumInputAge/MaximumWeatherAge/MaximumRadioAge`、天气阈值、`RunwayOccupancy`/`TrafficSeparation` 策略及 `IsValid`）；`HostClearanceGroundObservation`、`HostClearanceSessionSnapshot`、`HostOperationalClearanceInputs`。
- `HostOperationalClearanceDataSource(Func<string,HostOperationalClearanceInputs?> inputsBySessionId, HostOperationalClearancePolicy? policy=null, Func<DateTimeOffset>? utcNow=null)` 实现候选源与证据源；只用显式策略允许的实时快照，失败关闭返回 null/Unknown。
- `HostOperationalClearanceHostSource(workspace, catalog, airspacePlan, frequencyPlan, airportRecordIdsByIcao?, currentAirport?, telemetry?, traffic?, weather?, metar?, radio?, ground?, facilityReceiver?, facilityEvidence?, utcNow?)` 的 `CaptureBySessionId(string)` 精确捕获；未提供显式映射时仅接受目录中唯一匹配的 `SimulatorAirportIdent`，不按 ICAO 猜项目机场；所有 live 回调缺失/异常返回 null。
- `HostOperationalClearanceRuntimeFactory.Create(HostOperationalClearanceDataSource?, IAtcPhraseologyClearanceAuthority?)` 与 `Create(HostOperationalClearanceHostSource?, HostOperationalClearancePolicy?, IAtcPhraseologyClearanceAuthority?)`；缺 source 或 authority 返回 null，不创建默认审批源。`HostSessionWorkspace.GetClearanceSessionSnapshot(aircraftKey)` 与 `GetClearanceSessionSnapshotBySessionId(sessionId)` 提供只读捕获。

## 2026-12-28 · 2-2 旧安全项与 P2 收口

- `RadioHandoffCoordinator` 在每次 COM 适配器调用/await 后核对原 `PendingHandoffId`、目标 `AtcStation` 与 `FrequencyAssignment`；会话交接变化返回 `NoPendingHandoff`，不再继续写电台。`AtcSession` 在存在活动复诵播报时，开始/确认交接与人工转频授权返回 `ReadbackPending`。
- `RadioHandoffCoordinator.PrepareHandoffAsync` 仅在 `session.IsHandoffTransferAuthorized` 时激活活动频率；手动模式未授权时保持备用频率并返回 `AwaitingManualTransferAuthorization`。
- `TelemetryPhaseInferenceStatus.DuplicateTelemetry`：`TelemetryFlightPhaseInferenceService.Infer` 遇到不晚于上次样本的遥测时间戳时返回该状态、不增加防抖样本、保持候选进度。
- `TaxiGuidanceRequest.ConfirmedNodeIds` 为显式确认的等待点/跑道节点集合；已越过的 `HoldShort`/`IlsHoldShort`/`Runway` 节点未确认时返回 `HOLD_SHORT_UNCONFIRMED`，不跳过。`TaxiGuidanceResult.NextNodeId` 返回下一节点 ID；Host `HostTaxiGuidanceUpdate.ConfirmedNodeIds` 透传该集合。
- `RunwayApproachTrafficRecord.EstimatedSecondsToTouchdown` 定义为相对 `ObservedAtUtc` 的剩余秒数；`RunwayConflictEvaluator` 与 `ApproachSequenceEvaluator` 在评估时刻由 `now - ObservedAtUtc` 归一后再比较/排序。
- `AtcPhraseologyTemplateService` 保留原始跑道 token（包括 `09`、`09L` 的前导零）；话术数字不使用千分位，速度限值 1..999、航向 0..359，风速复诵为可选。复诵纠错/分发高度文本同步无千分位。


## 2026-12-28 · 2-2 生产确定性许可审批源

- `DeterministicAtcPhraseologyClearanceAuthority` 实现 `IAtcPhraseologyClearanceAuthority`，构造 `(Func<DateTimeOffset>? utcNow=null, Func<string>? approvalIdFactory=null, TimeSpan? approvalValidity=null, TimeSpan? maximumEvidenceAge=null)`；默认审批有效期 5 秒（上限 1 分钟）、证据上限 5 秒（上限 90 分钟），默认审批 ID 为 GUID `N`。`ConsumeApproval(request)` 仅在完整校验通过时返回绑定同一请求对象的 `AtcPhraseologyApprovalDecision`，否则返回 `null`。
- 校验：请求/Proposal/SessionContext/Review/Phraseology 非空；Review 为 `ValidatedForControllerReview` 且失败数为 0；证据快照 ID 与审核 ID 一致；证据/请求时间 UTC、不过期、不来自未来；证据与提案/上下文的 SessionId/Callsign/AirportId/ActiveStation/CurrentFlightPhase 一致；仅支持 RequestPushback/RequestTaxi/RequestTakeoff/RequestLanding 及其席位/阶段；Pilot 请求字段与上下文一致且不含 `UntrustedFields`；场景候选字段完整、合法、互斥；GroundRouteId 与 Proposal 一致；起飞/着陆 Runway 与 Proposal 一致；可选 RouteResolution 必须为已验证原始解析对象、索引合法、端点机场匹配；审批 ID 合法；到期时间不晚于证据有效边界。
- 审批源无状态、线程安全、无缓存/重放；不修改 `AtcSession` 的消费/降级逻辑、接口、`HostOperationalClearanceRuntimeFactory`、主窗口默认链、UI、COM/TTS/MSFS 或统计。默认不安装，仅显式注入；未注入时 Host 保持 `RuntimeUnavailable`。
- 新增 `tests/ChineseAiAtc.Core.Tests/DeterministicAtcPhraseologyClearanceAuthorityTests.cs` 18 项测试；本地 Core 1720/1720、Host.Core 384/384、Python 11/11、WPF Host Release 0 警告 0 错误。GitHub Actions CI #88（run 52254566680）Linux/Windows 均 success；2-2 仍未整体关闭。

## 2026-12-28 · 2-3 Host 生产许可对话与文字复诵

本节更新上文“默认未启用审批源/既有 manager 不自动挂载/生成不建立待复诵”的实现描述；验收状态不变。

- `HostOperationalClearanceComposition.TryAttachFromData(workspace, dataDirectory, out message, currentAirport?, telemetry?, traffic?, weather?, metar?, radio?, sessionAllowed?, userLedgerPath?)`：校验内置机场目录、映射账本、频率计划、2-1 空域计划；仅采用经校验且唯一的已核验映射。可选用户账本按既有规则处理；必要文件异常返回 false。构造实际 `HostOperationalClearanceHostSource`、`DeterministicAtcPhraseologyClearanceAuthority` 与 `HostOperationalClearanceRuntimeFactory`，不创建占位证据。
- `HostOperationalClearanceComposition.Attach(workspace, source, policy, utcNow?)` 是共享生产组合入口：要求 source 所属工作区一致、策略有效，显式且仅一次挂载同一运行门和审批源。 `AtcSessionManager.ConfigureClearanceRuntime(gate, authority, utcNow?)` 统一既有与以后注册/恢复的会话；不配置则失败关闭。`HostOperationalClearanceHostSource` 新增可选 sessionAllowed，用于将现有 Bridge 只读输入限定到当前本机身份及有效样本；默认桌面缺少受信地面/设施以及明确天气、交通策略，不提升这些输入为权威。
- `HostSessionWorkspace.GenerateCurrentClearancePhraseologyAsync(routed, cancellationToken, isCurrentHostSelection?)`：对实际最新请求重新确定性解析，候选与审核二次捕获的机场、计划版本、飞机 key、航链位置及字段一致；核查注册实例、会话身份、席位、阶段、计划、界面选择、待复诵/移交状态。`AtcSession.GenerateApprovedPhraseologyAsync(..., bindPendingReadback: true)` 在成功审核、消费独立审批并重新验证证据 provenance 及审批有效期后同步绑定待复诵和记录授权审计；原 Core 调用默认 false 保持兼容。重复提案/审批不重新签发。
- `ReadbackInstruction` 新增可空 `ClearanceApprovalId`、`ClearanceScenario`、`TaxiRoute`、`HoldShortPoint`；`ReadbackField` 末尾追加许可类型、滑行道、等待点。已授权指令禁止手工创建或覆盖，类型/适用跑道/路线/等待点及已授权数值字段从实际结果派生。新许可的文字复诵仅接受明确肯定且字段匹配的复诵，错误/缺项分别为 Incorrect/Incomplete，不清除指令；Correct 清除。普通旧复诵保持原语义。
- `AtcResponse.ClearanceReadbackStatus` 与 `HostClearanceAttempt.Message` 提供 Host 显示状态；已授权文本只显示一次“许可话术已授权，等待复诵（未播报）”；纠正/不完整/通过状态分开显示，不送语音队列，也不输出相冲突的通用许可。计划、阶段、身份或运行时变化使旧许可待复诵失效。该链仅是离线文字语义，不写 COM、不播放音频、不接 V2 移交，未证明实际 MSFS 执行。

## 2026-12-28 · 2-4 Host V2 移交文字闭环（离线）

- `HostRadioHandoffWorkspace(HostSessionWorkspace, dataDirectory, controller?, controlSource?, routeSource?, availabilitySource?, clock?, reviewedMapping?)` 是唯一显式 Host 组合入口；加载校验机场目录、映射账本、频率计划、2-1 空域数据。默认 controller 为 null，显示“尚未接入真实 COM/控制器，移交不可用”，没有假控制器、席位、回执或频率。生产映射使用受核验账本，离线测试才显式提供核验映射夹具。
- `IHostRadioControllerV2 : IRadioControllerV2` 新增只读 `ReadInitialObservationAsync` 与 `ReadSettlementAsync`，后者必须从独立可信观察证明本命令已经结算；不能从回执构造结算。共享 `RadioWriteCoordinatorV2` 串联 TuneStandby → 回执/结算/新读值核验 → ActivateStandby → 回执/结算/新读值核验。只有 `TryComplete` 成功才能确认换席。禁止旧活动频率直调完成 V2 移交；已注入 V2 控制器时面板的旧独立直调按钮禁用。取消、连接代次/控制纪元变化仍保留未独立结算的物理写入阻塞；`ReconcileOutstandingAsync` 只读释放，不重发写入。
- `HostHandoffControl` 与 `HostHandoffRouteObservation` 必须来自受信来源，后者绑定 SessionId、已激活计划版本、RouteId、空域/频率版本、当前逻辑段索引和 ID、席位、阶段、RadioUnit、UTC 时间及独立可用性/联系来源。捕获和关键异步边界重新核验；旧/缺/不匹配证据拒绝。由 RealAtcRouteResolver 的原始已验证解析证明及频率 ID 生成 RadioRouteV2；直接段用 SetRoute，相邻实际区调单位用 SetCenterBoundary。逻辑模式的 CenterBoundaryV2 ConfirmedFixId 绑定可信当前段 ID，而非凭空补地理航点；原航点模式校验保留。RouteReleaseGate.AirspaceActive 发布不可变逻辑版本，换段只经 V2 成功结算，重新放行须保持已飞前缀。
- `BeginAsync(key)` 返回只发一次的 `NewPhraseology` 及 HostRadioHandoffStatus（Unavailable、Ready、AwaitingReadback、Authorized、VerifyingStandby、VerifyingActivation、Failed、Cancelled、Completed）；`GetStatus` 查询不重发话术。`ExecuteAuthorizedAsync` 仅正确复诵且当前独立目标/方向可用性成立时可写备用/激活；`Cancel`、`CancelAll`、`CancelReleasedRoute` 取消当前请求，后者要求明确 `RepublishReleasedRoute` 或新的已激活计划才可再申请。RecordAvailability/RevokeAvailability 和 RecordContact/GetContact 只使用 V2 的关联与时效校验；联系确认与频率切换属于不同状态。
- `RadioHandoffSessionV2(writes, hostSession, initialId)` 绑定原主 AtcSession，原独立构造兼容；只有 V2 所有者可调用内部 Begin/ConfirmHostHandoff。主会话仍有待复诵指令或播报时不 Begin；V2 挂起时 `ProcessPilotMessage`、AI 候选入口及 Host 许可生成入口确定性分流为 V2 复诵，不调用旧许可引擎。AtcResponse.HandoffReadbackStatus 区分 Correct/Incorrect/Incomplete/NoPendingInstruction。文字复诵要求正确呼号（已识别 ICAO/别名或原中文呼号读法）、“联系+目标席位”、“频率+三位小数”，不以飞行员/AI 报告值为授权。Host 仍在等待 AI 候选返回时禁止 Begin；若 Core 直接调用在候选等待期间跨过 V2 Begin 代次，则返回 HandoffContextChanged，已关联旧事件 ID 不得重放，不视作新复诵。界面仅文字显示，不入语音队列。
- 限制：生产默认未注入真实 V2 控制器、独立结算和可信当前航段/可用性来源，移交不可用；当前只做中文文字复诵及自动转频模式的离线协议验证。2-1 的经校验逻辑管制段不是地理航点/实际区调边界；同一航链的重新放行与已飞前缀受保护，缺少已审核的改航链不猜测。所有频率仍为项目自有频点、非真实 AIP。无 COM、TTS/音频、MSFS 运行、地图开发或 PC 验证；LIVE_MSFS_VALIDATION=NOT_RUN。

## 2026-12-28 · 2-5 Bridge 严格备用/交换与 Host V2 生产电台组合

- Bridge 私有 ASCII 管道新增严格命令（保留 TUNE）：`STANDBY <id> <generation> <radio> <expectedActiveKhz> <expectedStandbyKhz> <targetKhz>` 与 `SWAP <id> <generation> <radio> <expectedActiveKhz> <expectedStandbyKhz>`。所有命令 ID 严格递增且与 generation 一致；TUNE 保持原有活动频率回读即清除 pending 的兼容语义；STANDBY/SWAP 还要求活动、备用与 metadata 观测都在 2 秒内、电台可用、状态 0、25 kHz 频道间隔可用，且仅在同 generation 的新活动/备用读数与电台序列严格大于发送基线时产生独立最终结算；不写 COM3，不启用 8.33 kHz 网格。
- Bridge 事件/订阅：活动频率定义/请求 118–123、事件 115–117、备用频率定义/请求 128–131、能力 metadata（`COM AVAILABLE`/`COM STATUS`/`COM SPACING MODE`）132–135、STANDBY 136–137、SWAP 138–139。遥测新增可空 `com1StandbyKhz`/`com2StandbyKhz`、`com1Available`/`com2Available`、`com1Status`/`com2Status`、`com1SpacingMode`/`com2SpacingMode`、`com1RadioSequence`/`com2RadioSequence`、`com1StandbyCommandMapped`/`com2StandbyCommandMapped`、`com1SwapCommandMapped`/`com2SwapCommandMapped`、`radioCommandInputAvailable`、`radioSettlementSupported`；缺字段、无效值或超过两秒的读回保持 `null`，不用活动频率或默认值补齐。独立结算行格式：`{"type":"radioSettlement","id":…,"generation":…,"kind":"standby|swap","radio":1|2,"sequence":…,"activeKhz":…,"standbyKhz":…,"settledAtUtc":"…"}`，仅由 Guard 对新读数匹配且序列前进后生成。
- Core `LiveAirportBridgeHost` 新增 `BridgeRadioCommandKind`、`BridgeRadioCommandResult`、`BridgeRadioSettlement`、`SendRadioCommandAsync(kind, unit, expectedActiveKhz, expectedStandbyKhz, targetKhz, cancellationToken)`、`WaitForRadioSettlementAsync(id, cancellationToken)` 与 `ReceiveRadioSettlement`；原 `TuneActiveFrequencyAsync` 继续可用。V2 命令仍只写私有管道，回执分离，强制等待独立结算与新鲜后态，不从回执构造成功。
- Host.Core `BridgeRadioTelemetryParser.TryParseV2(telemetryJson, observedAt, out BridgeRadioV2Telemetry)` 严格解析 V2 可空字段（序列必须为正）；`IBridgeRadioV2Transport` 定义 `IsConnected`、`ProcessInstance`、`ConnectionGeneration`、`ControlEpoch`、`LatestTelemetry`、`SendRadioCommandAsync`、`WaitForRadioSettlementAsync`；`LiveBridgeRadioV2Transport(Func<LiveAirportBridgeHost?>)` 与 `HostBridgeHandoffControlSource(transport)` 提供真实 Bridge 传输/控制代次。`LiveBridgeRadioControllerV2(transport, controlSource?, clock?) : IHostRadioControllerV2` 只在 0–2 秒新鲜、generation/epoch/进程实例一致时读观察；写入回执匹配原命令 id/原始 generation 后仍为 Unknown 并保留同电台 pending，直至独立结算和新序列后态满足；取消、超时、断连或代次/纪元变化不重发，不释放潜在在途写入。
- `HostControllerAvailabilityAuthority(airspace, frequency, controlSource, clock?)` 仅用项目验证空域相邻段、席位、link ID 与新鲜控制代次生成位置可用性观察；`HostRadioHandoffRouteSource(sessions, catalog, mapping, airspace, frequency, availability, latestTelemetry, controlSource, clock?)` 仅从当前已确认计划、已核验映射、当前席位/阶段/航段及新鲜 V2 遥测生成路线观察，无历史时只接受起点段。`HostRadioHandoffWorkspace.GetVerifiedHostSegmentIndex` 对匹配的已核验 V2 挂起/完成请求提供当前段索引。
- `HostRadioHandoffComposition.TryCreate(sessions, dataDirectory, transport, clock, [userLedgerPath], out production, out message)` 与 `TryCreateFromLiveBridge(sessions, dataDirectory, host, clock, [userLedgerPath], out production, out message)` 是显式生产组合根：校验机场目录/映射账本/频率计划/2-1 空域，取已核验映射，创建控制器、控制源、可用性源、路线源和工作区，并仅在显式调用时使用；任何数据、映射或传输缺失返回 false，不创建默认控制器、不伪造来源。MainWindow 默认构造保持 `enableLiveBridgeRadioHandoff=false`（移交不可用），显式 `MainWindow(true)`/`CreateWithLiveBridgeRadioHandoff()` 才组合真实 Bridge；连接/结算/可信数据缺失时继续 fail-closed。不修改 Core 的 IRadioControllerV2/RadioHandoffSessionV2 校验，不声称真实 MSFS/COM、音频/TTS 或实机验证。

## 2026-12-29 · 2-5 主控审查补强（离线，待复核）

- 本节替代 2026-12-28 2-5 条目中较早的 V2 API 及样本序列描述。新增 `BridgeRadioTransportBinding(ProcessInstance, ConnectionGeneration, ControlEpoch, RawGeneration)`；`IBridgeRadioV2Transport.SendRadioCommandAsync(binding, kind, unit, expectedActiveKhz, expectedStandbyKhz, targetKhz, cancellationToken)` 与 `WaitForRadioSettlementAsync(binding, id, cancellationToken)` 必须绑定同一传输身份；`LiveAirportBridgeHost.SendRadioCommandAsync(kind, unit, expectedActiveKhz, expectedStandbyKhz, targetKhz, expectedGeneration, cancellationToken)` 接受显式原生代次，并于队列出队时再次核验；线协议不变，TUNE 兼容入口保留。
- `ObservationSequence` 只有完整更新的活动/TX、备用和 metadata 观测组才前进，不以 JSON 输出计数；`Guard.observe` 要求全部读数及飞行状态采于提交之后、当前 TX 一致、原生代次一致、匹配后态、超过提交基线。
- `LiveBridgeRadioControllerV2` 保持原始请求：TuneStandby 用原备用，ActivateStandby 用目标备用；原生匹配帧提供 ObservedApplied 的原生序号，之后新的完整电台样本生成结算证明，再由 `ReadObservationAsync` 提供更新序号；不变更 Core `RadioWriteCoordinatorV2` 既有严格序号判据。未知在途写入不因换代释放，历史回执/结算不能作为新控制授权；结算先到时保留至查询。
- 仍存在的边界：不改变 MainWindow 默认不注入真实 V2 控制器的行为；真实机模/COM/SimConnect 事件、实际无线电采样时序与结算、8.33 kHz、真实跨代次独立结算恢复、音频/TTS、PC 验证仍未实测。无跨代次正向证明时保留潜在在途写入阻塞，不以重连/超时/取消代替结算。`LIVE_MSFS_VALIDATION=NOT_RUN`，无真实 MSFS 运行。

## 2026-12-29 · 2-6 Host 语音通话与复诵闭环（离线，待主控审查）

- `HostSpeechAdapters(IHostSpeechCapture, IHostSpeechRecognizer, IHostSpeechSynthesizer, IHostAudioOutput, IsOfflineSimulation)`：可选构造注入，默认 null。采集 `Begin()/StopAsync(token)/Cancel()`，STT 返回 `HostSpeechRecognition(IsFinal, Text, Confidence)`，TTS 仅接收精确已发布 `AudioRequest` 并返回 PCM/SampleRate；`IHostAudioOutput.PlayAsync(speech, outputStarted, stop)` 的 Task 只能在物理设备终态回调完成，stop token 是请求停止而非停止证明。异常后无终态证明保持占槽及禁止后续输出；不从 TTS 成功、队列入队或定时器推导播放成功。
- `HostSpeechWorkspace(sessions, sharedAudio, adapters?, radio?, clock?, newId?)` 一次挂载；UI 线程拥有 `Select/BeginPtt/EndPttAsync/Poll/PumpOnceAsync/TriggerReadback/CancelPtt/CancelAll/Close`，通过 `SubmitPilotMessageAsync` 进入统一 `HostDialogueWorkspace.SendAsync`；状态包含 `HostPilotMessageSource`、识别及播报文本；`HostSpeechRadioBinding` 是当前观察（Unit、ActiveFrequencyMHz、Generation、ProcessInstance、FlightSequence），无可信频率不触发生成式自动复诵。无需真实设备的模拟器仅在测试组件显式构造，生产不默认提供。
- `GlobalAudioManager.AttachDeviceOutput(available)` 提供唯一设备租约，`StartNext/ConfirmStarted/Finish/Disable`；StopRequested 仅请求停止，`WaitingForStopConfirmation` 不释放活动槽，不把晚到成功当完成；`HasOutputStarted` 区分槽预留和设备开始。旧直接完成/失败/开始接口在设备模式拒绝，旧无设备租约的纯 Core 测试入口兼容；`GlobalAudioQueue(capacity=1024)` 满返回 QueueFull，设备未配置返回 DeviceUnavailable，活动/待播去重保持。Priority 排序使用 `AudioPriorityOrder.Rank`，ControllerRoutine 新值保留旧枚举数值。
- `AtcSession.DispatchAuthorizedReadback(instructionId, trigger)` 仅生成、验证同一已授权待复诵条目的文本；不改变未接入时旧行为、不批准新许可。Host 设备回执控制 Start/Complete/Fail/CancelReadbackPlayback，最终通过原路由和 verifier；已挂载语音时 `HostReadbackWorkspace` 禁止旧演示写状态/手工完成/直接 Verify。V2 工作区在开始、执行和每个无线电异步写入前核对当前语音状态，不替换其授权、备用/激活、独立结算或证据语义。
- `HostDoubaoSpeechRecognizer/HostDoubaoSpeechSynthesizer` 包装现有客户端与授权/凭据读取流程；构造不联网，不把提供者异常内容/密钥写进状态，STT 不凭空补置信度。实际凭据只在已有认证路径使用。
- 基线 `c6e982a4ac931fb50e618f53f9b00d9c86cc7c22`（2-5 主控批准）；功能 `0a97880545946259cb2f45c0f016e90ec53be07e`，编译修复 `cb3828ad670746c48b8f534c84e75559a308ba39`，停止回执/客舱补强 `ac7cf6dd266fffb7a7b6b5dd19dbcf5784a24c5f`，最终功能 `88079f40b9214693058da481c79d55a9f3d1c47f`（均 [windows-test]，仅 main）。首轮 #97 的 C# 变量命名冲突已修复；以下以最终代码的 CI 证据为准。
- [CI #100](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640)：Linux acceptance [job 161994860378](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640/job/161994860378) success，Core **1723/1723**、Host.Core **444/444**，均 0 失败/0 跳过，Python 11/11、C++ 离线协议/设施测试通过；Windows acceptance [job 161994860860](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52373315640/job/161994860860) success，Host.Core 444/444（0 失败/0 跳过）、WPF Host Release 0 Warning(s)/0 Error(s)、38 组 Core 定向执行累计 1129 通过/0 失败/1 跳过（组间可能重叠，Linux 全量零跳过），OFFICIAL_SDK_NATIVE_BUILD=PASS、PACKAGE_STATUS=success、LIVE_MSFS_VALIDATION=NOT_RUN。本地执行环境没有 .NET SDK，C# 和 WPF 证据来自上述 CI；本地 Python 11/11、7 组 C++ 离线协议/设施测试、git diff --check 通过。
- 本卡只证明离线可注入设备与确定性回执链。生产默认没有麦克风/声卡适配器、没有自动联网，不伪造识别置信度或播放回执；可选豆包 STT 客户端目前没有可信 provider confidence，因此其最终文本需要人工文字确认；真实网络、凭据、音色授权、设备和声学效果尚未测试。真实 Windows 麦克风/声卡、全局键盘/摇杆 PTT、MSFS 2024、COM 读写/采样/结算、8.33 kHz、实际跨代次结算恢复及真实音频试听均留 PC 验证，`LIVE_MSFS_VALIDATION=NOT_RUN`。没有设备终态证明时禁止启动另一物理输出或 V2 调频；保留文字功能与安全门。
- 2-5 已批准语义不变；默认启动仍禁用真实 V2 Bridge 组合，仅命令行显式参数 `--enable-live-v2-handoff` 进入已有组合，缺可信来源仍不可用；原生 `on_ground` 为 true/unknown 时禁止自动换频（UI 明示）。不改 2-1/2-2 数据、频率、PC_VERIFICATION；44 模块 17/26/1/0、140 追踪项 72/66/1/1、电脑验证 3/20、完整产品验收 0/44 保持原值。不自行给任务打勾、不宣布主控通过、不进入 2-7。

## 2026-12-29 · 2-6-R1 语音人工确认与复诵快捷键

- `public event Action<string>? TranscriptNeedsReview;`：`HostSpeechWorkspace` 对缺少可信置信度、低置信度、需人工复核或置信度非法的最终 STT 文本不调用统一提交，仅发出文本供操作员核对；调用方必须由人工点击发送，事件本身不等于许可或复诵状态。非最终文本不触发该事件。
- `ReadbackWindow(HostSessionWorkspace sessions, string aircraftKey, HostSpeechWorkspace speech, Func<string, Task> submitText, string? readbackKey = null)`：复诵触发使用 `readbackKey`（由主窗口传入 `HostRadioPanelShortcuts.ReadbackKey`，默认 F9）；`PttKey` 不再用于复诵触发。复诵窗口仍通过原会话/无线电/待复诵检查，不绕过 2-3/2-4 授权。
- 主窗口保存 STT 待确认稿：新 PTT、选区切换/清空、PTT 取消、失焦、Bridge 断开/进程变化/连接失效、飞行员接管和关闭时清理；用户确认发送即走原 `HostDialogueWorkspace.SendAsync`。
- 离线结果：Host.Core 447/447，WPF 0 警告 0 错误；[CI #101](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52380875418) success。未默认启用真实语音、未改 2-5 语义、未验证真实 COM/MSFS。



## 2026-12-29 · 2-8 Host 可选自动推出（离线安全编排）

- `BridgePushbackResult(Id, Generation, Accepted, Reason)` 与 `LiveAirportBridgeHost.RequestPushbackAsync(bool stop, CancellationToken)`：经现有私有 stdin 管道发送 `PUSHBACK <id> <generation> <START|STOP>`，等待 `pushbackResult` JSON；与电台命令共用 6 秒回执窗口、代次与停机关闭逻辑。accepted 只表示 Bridge 已向 SimConnect 提交 `TOGGLE_PUSHBACK` 事件，不表示飞机已移动、轮挡已撤或 MSFS 已执行；脚本可用 `sdk/pushback_protocol.hpp` 的严格解析器。
- `sdk/pushback_protocol.hpp` 只接受单行 `PUSHBACK id generation START|STOP`，id/generation 为正且不超过 9007199254740991，拒绝额外字段/空白/未知动作；`sdk/bridge.cpp` 新增命令事件 140，按已连接、运行、未暂停、`on_ground`、地面速度与 2 秒新鲜遥测的 Guard 检查，START 期间重复 START 拒绝，STOP 仅在 active 时允许，离地/代次变化/超速清 active，`pushbackResult` 给出 accepted/denied。
- `HostAutoPushbackWorkspace`：默认关闭；`SetAutoEnabled(bool)` 显式打开，`Observe/StartAsync/StopAsync/ObserveAndAutoStartAsync` 每份已核验推出复诵只尝试一次，不自动重试、不伪造运动。开始前需要：自动模式打开、Parked 或 Pushback 阶段、推出许可复诵已通过且无待复诵/待移交、真实遥测 2 秒新鲜、on-ground、速度≤2kt、非暂停、无飞行员接管、语音/复诵空闲；遥测过期、代次/会话变化、拒绝/超时立即 Failed/Stopped，停止只允许 Started/Moving。移动/完成由速度、航向和后续阶段观察，不根据回执文本推断。
- `AtcSession.LastCompletedClearanceReadbackScenario/ApprovalId/AtUtc` 只在 `VerifyReadback` 正确完成带许可批准 ID 与场景的复诵时更新；`HostSessionWorkspace.GetLastCompletedClearanceReadback(string aircraftKey)` 返回该已核验记录，不从呼号、自由文本或历史音频推断。
- `PushbackWindow`（主窗口“功能页... → 航线与计划 → 自动推出...”）：展示状态/遥测/复诵/移动情况，自动模式复选框默认未选，提供立即开始与停止确认，500ms 轮询并在自动模式下经 `ObserveAndAutoStartAsync` 启动。没有 COM 写入、虚拟摇杆/按键注入、飞行员模型或后台静默启动。
- 仍为离线安全编排：默认生产无真实语音/遥测/事件回执，Bridge 事件结果、真实推移动、SimConnect/COM、机模行为及 Windows UI 必须在电脑上验证；不改变 2-1/2-2 频率数据、2-5 电台/移交语义、44/140 或 PC 验证计数。
## 2026-12-29 · 2-9 全国机场目的地介绍（按已审核映射记录）

- `DestinationIntroductionScript` 新增 `AirportRecordId`、`AirportName`；`DestinationIntroductionResult` 新增 `AirportRecordId`；`DestinationIntroductionSnapshot` 新增 `AirportRecordId`、`AirportName`。`DestinationIntroductionLibrary` 同时以 ICAO（4 个 ASCII 字母）和项目 `AirportRecordId` 为键；`TryGet(string? icao, out script)` 与 `TryGet(string? icao, string? recordId, out script)`；`CreateDefault()` 保留 5 条精修，`CreateNational(AirportCatalog)` 为目录全部记录生成通用文案（Landmarks 为空，中文只用机场名/城市，英文为不含未核实城市/景点译名的通用提示）。
- `DestinationIntroductionService.Sync(FlightPhase phase, string? destinationIcao, AtcPhraseologyLanguage language = Chinese, string? destinationAirportRecordId = null)`：ICAO 或记录 ID 变化取消旧待播并重新检查；两者都缺失为 `DestinationUnknown`；仅记录 ID 有效而库无文案为 `CopyUnavailable`；进入进近撤销待播；每航班只播一次。
- `HostDestinationAirportResolver(IEnumerable<MsfsAirportMappingEntry>?)` / `Load(string? dataDirectory = null, string? userLedgerPath = null)` / `Resolve(string? destinationIcao)`：只接受 `MsfsAirportMappingStatuses.VerifiedMatch` 与 `MsfsAirportFacilityVerificationStatuses.Verified` 且提供设施的映射，用其 `Facility.Icao` 和 `AirportRecordId`，不猜测。`HostDestinationIntroductionWorkspace` 新构造参数 `destinationAirportRecordResolver`（可选）；未提供时仍只按 ICAO 查精修库。`HostDestinationIntroductionDefaults` 合并精修+全国文案，读取失败回退 5 条精修。`MainWindow` 注入 `HostDestinationAirportResolver.Load().Resolve`。
## 2026-12-29 · 2-10 候机楼/登机广播与 ATIS 共享语音输出（离线）

- `TerminalAnnouncementScenario { BoardingStarted, FinalCall, Arrival }`；`TerminalAnnouncementRequest` 字段：`AirportRecordId`、`AirportName`、`Scenario`、`AirlineName`、`FlightNumber`、`OtherCity`、`OtherAirportName`、`Gate`；`TerminalAnnouncementService.Build(TerminalAnnouncementRequest?)` 返回 `TerminalAnnouncementBuildResult`（`IsAccepted`、`Text`、`IsGeneric`、`MissingFields`、`Issues`、`Message`）。只使用操作员提供字段与机场名/城市场景，不查真实航班/时刻，不补造登机口，字段缺失时输出通用广播并列出缺失项；到达场景忽略登机口；字段上限：机场记录 64、机场名 80、航司 40、航班号 12、地点 40、登机口 12。
- `HostTerminalAnnouncementWorkspace(GlobalAudioManager? audio = null, string? dataDirectory = null, Func<DateTimeOffset>? clock = null)`：读 `airport-catalog.json` 270 条；`Build(airportRecordId, scenario, ...)`；`Queue(...)` 返回 `HostTerminalAnnouncementQueueResult`（`Build`、`IsQueued`、`RequestId`、`EnqueueStatus`、`Message`），入队使用 `AudioRole.TerminalAnnouncement`、Normal/普通优先级、请求号前缀 `terminal-`、5 分钟过期；`Cancel(requestId)` 取消待播。
- `AudioRole.TerminalAnnouncement` 追加在枚举末尾，原文案角色索引不变；音频窗口显示“候机楼广播”。`TerminalAnnouncementWindow` 经 `ModulePagesWindow` 的“机组与客舱”入口进入；不接真实候机楼/TTS/COM。
- `AtisPlaybackCoordinator`：当共享语音队列中请求已完成移除且无活动播报时结束阻塞并把该版次标记为已播（自动播报不再重复；手动重播可再次排队）。
## 2026-12-29 · 2-11 MSFS .pln 离线导入

- `MsfsPlnFlightPlanParser.Parse(string? xml)` 返回 `FlightPlanImportResult`（`IsAccepted`、`Snapshot`、`Issues`、`Message`）；`ParseFile(string? path)` 读取本地 .pln；常量 `MaxFileBytes = 2 MiB`、`MaxWaypoints = 500`、`Disclosure`。解析 `<FlightPlan.FlightPlan>` 的 `DepartureID`/`DestinationID`/`CruisingAlt`（0..60000）/`DepartureRunway`/`ArrivalRunway` 与 `ATCWaypoint@id`、`WorldPosition`（DMS 如 `N40° 4' 49.00",E116° 35' 50.00"` 或十进制度如 `S33.9461,E151.1772`；南纬/西经为负）；`AiracCycle=null`。问题码：`PLN_EMPTY`、`PLN_TOO_LARGE`、`PLN_XML_INVALID`、`PLN_PLAN_MISSING`、`PLN_WAYPOINTS_MISSING`、`PLN_TOO_MANY_WAYPOINTS`、`PLN_WAYPOINT_ID_MISSING`、`PLN_WAYPOINT_POSITION_INVALID:<id>`、`PLN_ORIGIN_MISSING`、`PLN_DESTINATION_MISSING`、`PLN_CRUISE_ALTITUDE_INVALID`、`PLN_DEPARTURE_RUNWAY_INVALID`、`PLN_ARRIVAL_RUNWAY_INVALID`、`PLN_FILE_REQUIRED`、`PLN_FILE_NOT_FOUND`、`PLN_FILE_READ`。缺失/无效字段只是问题码、从不补造；XML 无效、无计划节点、无航路点或文件不存在/超限则拒绝。
- `FlightPlanConfirmationWindow` 的“导入 MSFS .pln 文件...”通过 `OpenFileDialog` 选择文件，成功后将 `FlightPlanImportResult.Snapshot` 赋给 `HostFlightPlanConfirmationInput.MsfsWorldNavigation` 并 `UpdateInput` 重新评估；不会自动选择或确认来源。所有导入结果只保存在本窗口内存，不写文件、不联网、不调用 SimConnect/COM。

### 大陆候选扫描独立身份核验（PC-01 后续）

`MainlandScopedAirportMapping.Apply(catalog, baseline, inventoryBytes, summaryBytes)` 验证原始完整全球清单、包行唯一性、候选范围和原始 SHA-256 绑定、设施根/结束记录完整且对应、实际 ICAO/Region/坐标一致，再按固定的 ICAO 官方身份来源与明确 SDK 名称核验。新规则 `source-identity-scoped-facility-v1` 保留 `facilityStatus=partial`、`humanReviewed=false`；`scopedIdentityEvidence` 持有来源、范围、原始文件 SHA-256 和原始 Region/坐标，账本校验重新计算证据摘要。原全球自动规则仍要求全量设施完整；不改原数据、不替代视觉地景核验。不接受任意用户提供的身份来源作为自动核验授权。CLI `apply-mainland-identities` 见 SDK README。


### 2026-12-31 · 实时机场设施共用入口

`LocalTcAirportFacilityCache.RunAsync(bridgePath, arguments, cancellationToken)` 实现现有 BridgeRunner 委托；仅缓存通过身份与几何解析的机场明细，附近列表实时查询。
`Invalidate()` 隔离飞行/连接代次；`HostCurrentAirportObservation.CanLoadFacilityMap` 表示可显示物理机场，`IsIdentified` 仍要求项目身份绑定，不能用前者授权管制。

#### 管制主动下降（ControllerDescent）

`HostDialogueWorkspace.TryAutomaticDescentAsync` 由已绑定的本机实时 TOD 窗口触发。可信 Host 可显式注册 `HostDescentClearanceObservation`；候选目标必须绑定计划版本、已验证区调航段、Bridge process/generation/flight、现行发送电台及新鲜下降通道安全证据。Core 审核与独立授权分别复核 `DescentClearanceValues`、`DescentSafetyEvidence`、交通状态；仅允许巡航区调中文下降，不提供任何设备写入。默认桌面未注册该安全证据生产者，缺证拒绝；不是可对外宣称实机完成的功能。

#### 主动下降：独立通道证据与交通高度包络（2027-01-01）

- `TrafficSeparationEvaluator.EvaluateDescentEnvelope(telemetry, traffic, policy, targetAltitudeFeet)` 独立对完整 SimConnect 交通快照中的本机与每一目标比较：在配置的预测时域内检查目标轨迹是否同时进入水平冲突区和当前高度至目标高度的整个高度带（含配置的垂直余量），不沿用当前垂直速度来判断下降安全。正常 1 倍速、明确未暂停、同进程/代次、完整且新鲜的样本及足够覆盖半径都是必要条件。未知不转换为满足，冲突拒绝；此模型不证明预测时域外或第三方交通覆盖。
- `HostDescentClearanceObservation` 不再接受调用方自报交通状态；独立通道生产者只提供目标和已审核地形/程序安全底限，可提供 `EvidenceDetail`。Host 用实时包络结果及其原样本接收时间形成交通审计证据。
- `HostReviewedDescentCorridorSource` 接收由独立审核者显式注册的通道记录。记录必须与完整计划指纹 `ComputePlanSha256`、原项目路线/区调段 ID、审核时间窗口和地理进入范围精确匹配；两份地形/程序证据引用须明确且不同，不能用同名记录重复授权。进入范围最大 5 NM，与现有 TOD 投影最大偏差保持一致，仅是保守模拟器门限。重复、过期、无匹配、计划变化或低于审核底限均不得生成观察。
- `HostOperationalClearanceHostSource` 同一次捕获使用同一遥测样本；`TryAttachFromData` 与 MainWindow 可显式传入已审核通道生产者和独立的 `TrafficSeparationPolicy`。旧委托与新生产者不得同时配置。默认发行构造仍没有独立审核记录及已批准交通参数，故保持主动下降缺证拒绝；不是自动生成地形或程序证明的功能。无设备写入。

#### MSFS 地形离散取样（2027-01-01）

- `HostLiveDescentTerrainReader.PlanPoints/ReadAsync`：基于已激活且唯一 TOD 的 OFP 几何，严格完整批次返回 `HostDescentTerrainResult`，含计划 SHA-256、点坐标及米 AMSL 高程；最高观测海拔仅用于日志。MainWindow 按当前本机/TOD 触发并在结果返回时重核连接、飞行及计划。
- `--terrain-samples`：独立 SimConnect 连接通过 `ChineseAiAtc.Terrain.Request.v1` 发单包，等关联的 `ChineseAiAtc.Terrain.Result.v1`，8 秒超时。传输 `ATCTERRAIN1|<32 lowercase hex>|lat,lon;...`，回包值以逗号分隔；成功输出 connected + terrainSamples JSONL。可用性不影响现有 Bridge 功能。
- 游戏端模块依赖官方 JS_LISTENER_PROFILE_CUT 与 CommBus，见 `panel/TERRAIN-INTEGRATION.md`；当前 ZIP 仅附集成源码，未安装游戏仪表。点样本不能替代独立走廊复核，也不构成自动下降许可。

### 2027-01-01 · 实时计划机场身份统一

- `HostLivePlanAirportIdentity.TryBegin/Complete/Get/Invalidate`：以本机连接、飞行、会话与 exact plan reference 为作用域，接受 PC-01 实际设施的完整起降对。不发布半成品，不回退历史映射；读取时再核当前遥测。缺 ICAO 时可从本次飞行已核实设施取唯一查询线索（见下节）；线索不等于身份。
- `HostOperationalClearanceComposition.TryAttachFromData`、`HostRadioHandoffComposition.TryCreate/TryCreateFromLiveBridge` 可接入同一个身份实例；主窗口已注入。旧无此参数的离线/测试组合保持其独立账本模式。V2 独立路线核对仍执行，所有其他安全/复诵/电台门保留。
- `HostRouteReleaseCoordinator.ActivateAutomatic` 在实时计划路径取同一机场对；已审核地理锚点仍用于离线 ACC 分段，与实时端点冲突会拒绝。手动目录项目号仅允许原离线材料入口，不证明游戏设施。


### 2027-01-01 · 手动飞行计划的实时机场查询线索

- `ManualFlightPlanInput` 追加可选 `OriginIcao/DestinationIcao`，仅允许 Z 开头的四位 ASCII 英文字母，规范为大写；起降相同代码拒绝。其值是计划声明/查找线索，不是已核验映射，仍保持目录机场 ID 独立。无代码或仅一端有代码仍可预览，明确缺项。
- `HostLivePlanAirportIdentity.ObserveCurrent/GetObservedIdent/ClearPlan`：本次有效 Bridge 进程、连接代次、飞行序号下，存储已核实项目机场记录的唯一 ICAO 查询线索；已完整核实的起降对也可供同次飞行之后的手动预览使用。多代码、相同代码相距超过 1 NM 或同码跨项目记录冲突不择一（1 NM 沿用既有附近列表与详情的一致性门限，不是现实管制标准），已声明代码与当前观察冲突时撤销手动身份；连接、飞行或失效遥测清除。未激活计划时仅清除计划身份，不清除有效本次飞行查询线索。
- `HostUnifiedFlightPlanWorkspace.PreviewManual` 只从上述来源填补未提供的线索并显示为待核实；不修改活动计划。激活后 `TryBegin` 仍须得到两个精确查询码，`Complete` 必须同时核实两端实际设施与明确选择的项目记录。不得通过历史账本或中文名猜 ICAO。
- 手动导航只读检查等待完整实时机场对；返回时重核同一对象。目的地广播和离线航线材料使用同一实时身份；只含项目 ID 的离线路径保留。此批未改变原许可审核条件：若已激活计划的 ICAO 仍缺失，需重新生成并确认含完整 ICAO 的计划才允许原许可门继续审核。远端机场无已观察线索时仍需操作员给出查询码；不启动全国扫描。未接真实 COM/新增语音/实机验证。

### EFB 地形查询生命周期与巡航预检

- `panel/efb-terrain-lifecycle.mjs` 的 `createEfbTerrainLifecycle`：`activate(view)` / `deactivate(view)` / `dispose()` / `status()`，单仪表上下文使用单例；与原 Profile Cut / CommBus 协议兼容，不改 Bridge 数据协议。详见 `panel/TERRAIN-INTEGRATION.md`。
- `HostLiveDescentTerrainReader.ProbeAsync(path, HostTerrainPoint, token)` 使用同一严格批次响应解析，返回布尔值而非安全高度；生产入口为 MainWindow.ObserveFlightPlanNavigation → ObserveDescentTerrain → CheckDescentTerrainAsync。探针不作为信任证据；TOD 窗口仍调用 ReadAsync 获取独立诊断结果。

### 独立地形 EFB 本机构建与下降程序审核材料

- `panel/build-efb-terrain.mjs prepare|build <SDK目录> <全新工作目录> [--steam]`；`verify <包目录>` / `install <包目录> <Community目录>`；`build-install <SDK目录> <全新工作目录> <Community目录> [--steam]` 一步构建安装。复用本机 SDK 样板、原有生命周期适配器；不修改原有 SDK、飞机及其他 EFB，未知样板版本拒绝。当前版本不分发 SDK 编译产物。
- `ProcedureComparison.ReviewPath` 为唯一匹配的完整游戏程序路径（名称、跑道、进离场、航段与 OFP 对齐索引）；没有唯一过渡/坐标/顺序即不返回。不能说明机载 FMS 或程序安全。
- `HostDescentProcedureReviewMaterial.TryCreate(active, queriedPlan, result)`：严格绑定确切活动 OFP、目的地、跑道、STAR、唯一游戏路径与每航段高度限制报告。返回可供独立审查的材料及未知/冲突计数，不是审查结论或许可来源。真实主入口 `MainWindow.CheckPlanRunwaysAsync` 先核对当前航班/连接/计划再展示摘要；旧导航数据的未知限制保持未知。
