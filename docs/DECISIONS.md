# Confirmed Product Decisions

This file records explicit user decisions. Do not silently reverse them.

## Platform and delivery
- Target simulator: MSFS 2024.
- Main product is a Windows desktop companion with an independent map; optional in-simulator panel is a later component.
- Only one Windows installer is to be distributed. Home PCs and internet-cafe PCs use the same installer and application. No second ZIP portable release.
- The same GitHub repository is used throughout. Only main is allowed; no new branches or replacement repositories.

## Airports and frequencies
- Airport coverage: mainland China civil transport airports only.
- Baseline target: 270 licensed transport airports as of 2025-12-31; catalogue records still need to be built and verified.
- All project frequencies are fictional and authored for this product. Do not reference, copy or import real civil aviation frequencies.
- Build airport positions and city ACC sectors with configurable handoff routes.

## ATC and navigation
- Chinese-language ATC is the primary experience.
- Automatic readback, manual click readback and configurable key/push-to-talk readback are required.
- Automatic and manual frequency transfer are both required.
- Support old aircraft FMS AIRAC, MSFS navigation data and old/new SimBrief AIRAC as far as interfaces allow. Mismatches must be visible and safely handled.
- Full-route radar guidance supports voice and optional autopilot linkage; the pilot can take over at any time.
- Default, paid and modified aircraft compatibility is a goal, but no bypass of third-party protections. Missing capabilities must degrade safely.

## Maps and traffic
- Show an independent airport map and in-simulator guidance together.
- In-simulator taxi guidance style: green ground arrows plus HUD navigation prompts.
- Live route map displays all simulator aircraft that can be reliably read, including own aircraft, AI and available multiplayer traffic.
- Reserve an adapter for external real-flight data and clearly distinguish it from simulator traffic.

## Voice roles
- Copilot: automatic and manual checklist modes.
- Captain PA: automatic and manual modes.
- Cabin PA: Mandarin and English.
- Catering: automatic and manual modes.
- Destination city/landmark introduction: spoken by the purser; automatic playback only once before approach; no automatic playback in other phases.
- All voice roles share Global Audio Manager. No overlapping audio on the same output channel; priorities, interruption and stale-message cancellation are required.

## Accounts and backend
- Registration and login support both phone number and email.
- Backend should be accessible from mainland China. A free-tier provider is only a candidate until current quota, verification and SMS costs are confirmed.

## Development and acceptance
- Develop incrementally.
- Each feature has a separate checkbox and status.
- A feature is checked only after code, tests, compatibility checks, documentation and GitHub main commit all pass.
- User has authorized staged development in the current conversation.

## Airport data source and mapping — confirmed 2026-12-16 (Option A; supersedes prior mapping decision)

The user selected **Option A**: use airports/scenery inside MSFS 2024 as the airport base; author the ATC system and all ATC-specific data independently.

- MSFS 2024 default scenery and installed supported third-party scenery are the runtime source of airport facility identifiers and airport geometry where exposed by supported interfaces.
- The existing 270-airport mainland transport-airport catalogue is a candidate coverage index only; it does not prove that every airport is present in every user's installed scenery.
- The nationwide mapping task is to map each candidate airport to an MSFS 2024 facility/scenery identifier and record whether the airport/geometry is available. Unavailable data must remain explicitly unavailable; never fabricate it.
- External research to prove primary service city, physical administrative location or scheduled-service status is **not required** and is removed from the Stage 1 acceptance gate.
- The previously collected 88/270 city-source mappings and administrative-location research are historical artifacts only. Preserve for traceability; do not continue that research or count it as current MSFS mapping progress.
- All project ATC frequencies, airport controller positions, terminal/ACC sectors, handoff routes, phraseology and simulated controller logic are authored by this project.
- Never copy real-world radio frequencies, procedures or handoff tables. Never use MSFS airport frequency fields as input to the project's fictional frequency plan.
- MSFS telemetry, in-simulator weather and installed scenery data may be read through supported interfaces; unavailable values must not be fabricated.
- The revised V2 Stage 1 gate is 270 candidate records mapped to MSFS airport facilities/scenery or explicitly classified as unavailable, with geometry capability recorded where supported. This evidence remains mandatory before release under the following scheduling decision.

## 2026-12-16 · 方案 B 仅调整开发顺序

用户同意先推进离线工作、阶段二技术架构及后续开发，统一后置依赖 Windows 实机、MSFS 2024、已安装地景和实际机模的验证。此前要求完成 270 条实机映射后才能开始阶段二的规定失效。方案 A 的机场数据来源与原创频率原则继续有效。

- 独立离线任务的既有验收保留。实机依赖项单列为 ⚠️ 等待实测，完整功能仍须通过原五项验收。
- 后续离线工作按实际依赖和原授权范围推进。V2 阶段二开展研究与设计。正式编码仍遵循用户原有授权规则。
- 全部后置检查须在发布前完成。阶段一暂未取得完整实机验收，不能据此放行安装程序。详见 [实机验收清单](PHASE_GATES.md#deferred-live-checks)。


## 2026-12-16 · ARCH-204-W02 只读候选资格边界

- 备用规则资格核验仅返回供进一步审核的候选，不是运行许可，不自动创建 handoffId、不写入 COM、不改变活动席位。
- 规则必须精确绑定机场或航段、当前源席、主目标、主故障对象、备用目标、三种版本、飞行阶段、COM、有效期和独立故障域。
- 备用必须是当前覆盖中的唯一启用 source → fallback 直接有向边；反向、多跳、多个候选、目标禁用或共享故障域均拒绝。
- 规则必须列出全部当前安全 COM 能力，且同一 COM 的能力快照全部 Supported。当前 Bridge 不具备该能力时不得从其它机模或设备推断。
- Approved 字段目前只是结构化声明。签名、审核方身份、撤销服务和发布链未接入前，不得导入正式备用规则或启用自动备用。
- 472 个方向的空规则回归只用于 ARCH-202 离线拓扑草案，不代表实机机场覆盖或运行授权。


## 2026-12-16 · ARCH-204-W03 双重审核制度选择（用户选择 C）

用户选择 **C：官方数字签名 + 用户本地管理员二次确认**。

- 官方只负责审核规则并使用官方私钥签名；私钥不得进入仓库、客户端或普通云 API。
- 本地管理员必须在本机明确确认，并通过 Windows Host 的管理员身份与设备绑定 OS 保护证明验证；不能接受 UI 传入的普通布尔值。
- 规则内容摘要使用固定规范化二进制编码和 SHA-256；官方签名使用 ECDSA P-256 / SHA-256 / IEEE P1363。
- 官方签名撤销快照必须有效且新鲜，最长 24 小时；Host 持久化最高已见序号，拒绝旧快照回放。
- 官方撤销或本地管理员停用任一发生，规则都不得继续使用。规则版本或任一签名字段变化会使原本地确认失效。
- 双重审核门禁通过仅允许进入只读候选资格核验，不等于运行许可；自动创建交接、电台写入和活动席位变更仍由后续独立运行时验收决定。
- 当前只实现 Core 离线验证器和 Host 接口契约；生产官方密钥、密钥根信任更新、Windows 管理员认证、设备保护存储、撤销持久化及真实 Host 集成仍待开发。
