Warning: truncated output (original token count: 158984)
Total output lines: 4652

# Project Handoff

Last updated: 2026-12-28

> [最新交接与下一项任务](#latest) · [44 个模块与追踪清单](#44-个模块与逐项状态) · [电脑操作验证清单](PC_VERIFICATION.md) · [逐项设计与验收条件](STAGE_2_REVIEW.md#matrix)

> **Current handoff note:** Dated entries below include historical project states. The latest authoritative state is the final section of this file. Do not follow older instructions to continue external city, administrative-location or scheduled-service research; those were superseded by the user's Option A decision.

> **Development rule (2026-12-23):** 主控和协作 AI 的开发任务只能来自 140 项追踪清单；每个任务必须写明追踪项编号、范围、验收边界和未完成项。不得自行增加清单外功能或替其他项标 ☑️；主控审查并取得测试/CI 证据后统一更新状态。

## Project
- Name: Chinese AI ATC Pro
- Target: MSFS 2024
- Repository: https://github.com/lzsg158/Chinese-AI-ATC-Pro
- Branch: main only
- No branch creation; no repository recreation.

## User authorization
仓库保留此前进入 V2 阶段三的授权记录。新窗口先读 `main` 最新交接，按用户本轮指令确定工作范围。启动说明中引用「需求确认完成，开始开发」不构成新的开发指令。每次仅处理原清单内一项有明确验收范围的任务。

## Latest governing decision — MSFS airport base (2026-12-16)
The user confirmed **Option A**: use airports/scenery inside MSFS 2024 as the airport base; build the ATC world independently. This decision supersedes older handoff notes that made real-world primary-city and physical-administrative-location evidence mandatory.

- Existing 270 airport records are a candidate coverage index, not proof of installed MSFS scenery coverage.
- V2 Stage 1 now means map those candidate records to MSFS 2024 airport facility/scenery identifiers and record match/availability plus supported geometry capability.
- No external primary-city, physical-administrative-location or scheduled-service research is required. Stop that research.
- Existing city work contains 88 airport-to-city association rows but only 85 unique city/service-area labels. The 85 labels and 88 seed links are preserved in `data/city-node-candidates.json` as candidate-only planning data; no ATC boundaries, frequencies or operational assignments are implied. Administrative-location research is archived and no longer required.
- All frequencies, airport positions, city terminal/ACC sectors, handoff routes, phraseology and ATC logic are project-authored. Never import real frequencies/procedures/handoff tables or use MSFS frequency fields as the project's frequency source.
- Read in-simulator aircraft/weather/scenery data only through supported MSFS interfaces. Missing values are unavailable, not guessed.
- Current catalogue check: 270 candidate records; 0/270 have a verified MSFS facility match; 270 remain unverified. Legacy city data contains 88 airport-city association rows / 85 unique candidate labels and is not an active matching metric.
- 方案 B 允许后置实机验证，发布前仍须完成[全部实机检查](PHASE_GATES.md#deferred-live-checks)。阶段二设计见[评审记录](STAGE_2_REVIEW.md)，当前工作以本文件末节为准。

## Accepted implementation commits
- Phase 1 final Core acceptance: dc2d62f34500bb74f6c67ddf6ff883f1f462330d; exact CI run 49559389225; Release build 0 warnings/0 errors; 220 tests passed, 0 failed, 0 skipped.
- M1-09 end-to-end workflow: 413f4d56b68ba35c2088853604e5a783b004b2a8; CI run 49557409545; 195/195 tests passed.
- M1-08 deterministic Chinese/English phraseology and parser coverage: 85f25306e526c527fabf3085a71940bbb32af894; CI run 49556169280; 193/193 tests passed.
- M1-07 unified session event journal: f9321da58a5c9f69e379a8e035b0f90d1d323a4; CI run 49550147583; 121 tests passed, 0 failed, 0 skipped.
- M1-06 deterministic Chinese readback correction phraseology: ecb4689814d2cf1975a1ae367dbff05a9183e0d1; CI run 49548858477; 110 tests passed, 0 failed, 0 skipped.
- M1-05 Core automatic/manual-click/push-to-talk readback dispatch: b54cb07f34a5a89f252f188dfd4f2b8d52f40189; CI run 49547530848; 102 tests passed, 0 failed, 0 skipped.
- Engineering foundation: 258d255ab780471f30566aa7d50894263dbe2441; CI run 49528107029; 7 tests passed.
- M1-01 structured readback verification: 67bd2b9111434defd50c5909549de78c802066a3; CI run 49529120442; 17 tests passed.
- M1-02 flight-phase state machine and logical handoff: bc20546261236021829ba7a2632ee188fed76e99; CI run 49533020732; 53 tests passed.
- M1-03 fictional frequency catalogue and radio handoff contracts: 00563310fe21027abe9a5d718bd6d5deba4de532; CI run 49538822829; 84 tests passed, 0 failed, 0 skipped.
- M1-03 acceptance documentation: 2521cc81c410561d9b7fc356c2b90ec52dd50be2; CI run 49539075245; Release build and 84 tests passed.

## Product baseline and limitations
- .NET 8 Core, parser, response engine, session and console demo exist.
- Offline phone demo exists.
- A Windows x64 native SimConnect bridge source exists in `sdk/`, including global airport inventory and per-airport facility geometry queries. It is not yet compiled against the installed official SDK or live-tested in MSFS, so no simulator integration is accepted.
- The existing 270 airport records are a candidate coverage index. The legacy city catalogue has 88 airport-city association rows / 85 unique candidate labels; they are retained only as planning seeds, not as active evidence-gathering work or final ATC topology.
- Per-airport scheduled-service status and MSFS scene identifiers remain unverified.
- The legacy city-source work is archived. Current mapping work is based on MSFS 2024 SimConnect facility enumeration and per-airport geometry; Stage 1 remains open.
- The production fictional frequency plan 0.4.0 now has 7 simulation regions, 267 city/service-area nodes, 267 ACC sectors, 270 airports, 1620 logical airport positions (six roles per airport), 1350 communication groups, 1617 project-authored enabled frequencies and 2964 handoff routes. APRON is merged with GND by default; frequency rows use project `airportRecordId`; MSFS binding remains separate. No real frequencies are copied or imported.
- Flight phase transitions are explicit Core events; they are not inferred from live MSFS telemetry.
- The Core defines radio contracts and orchestration but does not read or tune actual COM radios.
- Readback verification is text-level only. Automatic/manual UI controls, STT/TTS, key/PTT input and spoken correction are not implemented.
- No product module should be marked fully complete until all of its requirements pass.

## M1-04A accepted
- 270 official CAAC transport-airport identity records were transcribed from the 27-page directory snapshot dated 2025-12-31.
- Each record has a sequential internal ID CN-APT-0001 through CN-APT-0270 and retains its source page number/URL.
- The official aggregate is 270 licensed transport airports, including 266 airports with scheduled service. The CAAC directory does not mark the four airport-level scheduled-service exceptions; all individual statuses are therefore left not-individually-verified.
- Ten airport city names are verified with independent source URLs; the remaining 260 city mappings and all MSFS scene identifiers remain unverified.
- Added AirportCatalog model, JSON serialization, validator, JSON Schema and regression tests.
- M1-04A accepted: implementation commit 3701607bcd9f5474ae491bbfc0d5c31b4b060869; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49541858505 succeeded; Release build had 0 warnings and 0 errors; 91 tests passed, 0 failed, 0 skipped.

## M1-04B1 accepted
- Added cityMappingStatus and cityMappingSourceUrl fields to every airport record.
- Verified 10 core airport-to-city mappings with independent government, airport-operator, CAAC or airline evidence URLs.
- Kept the remaining 260 city mappings and all MSFS scene identifiers unverified.
- Added tests for the city mapping evidence contract.
- M1-04B1 accepted: implementation commit 2c98045cc24629abc927205ed818f828f1c47563; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49543732052 succeeded; Release build had 0 warnings and 0 errors; 93 tests passed, 0 failed, 0 skipped.

## M1-04B2 accepted
- Verified 10 additional airport-to-city mappings with independent government, CAAC, airport-operator or airline evidence URLs.
- The verified city mapping count is now 20; the remaining 250 are unverified.
- All MSFS scene identifiers remain unverified.
- Tests now assert the exact 20 airport/city pairs.
- M1-04B2 accepted: implementation commit b78bd6d3c35d252ed1f19c4d17675ad906741ef9; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49544848747 succeeded; Release build had 0 warnings and 0 errors; 93 tests passed, 0 failed, 0 skipped.

## M1-05 accepted — Core readback dispatch modes
- Added automatic, manual-click and push-to-talk readback modes to AtcSession.
- Automatic mode creates a deterministic readback text payload when a protected instruction is assigned.
- Manual-click and push-to-talk modes wait for the matching explicit trigger.
- Prevents duplicate dispatch of the same pending instruction.
- A correct text readback clears the pending instruction and dispatch state; incorrect readback keeps it pending.
- The dispatch result is a text payload for the later speech adapter; it does not claim TTS audio has played.
- Accepted: commit b54cb07f34a5a89f252f188dfd4f2b8d52f40189; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49547530848; Release build passed and 102 tests passed, 0 failed, 0 skipped.

## M1-06 accepted — deterministic Chinese correction phraseology
- Added a Core correction builder for incorrect and incomplete readbacks.
- Corrections identify the protected field and state the expected value; wrong values are included when available.
- Handles callsign, runway, altitude, heading, speed and missing fields.
- Rejects stale/mismatched instruction IDs and expected values that do not match the original pending instruction.
- Does not alter or clear the pending instruction; only correct verification clears it.
- Actual spoken correction playback remains pending for the voice stage.
- Accepted: commit ecb4689814d2cf1975a1ae367dbff05a9183e0d1; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49548858477; Release build passed and 110 tests passed, 0 failed, 0 skipped.

## M1-07 accepted — unified session event journal
- Added a stable SessionId and unique EventId for each event.
- Added per-session monotonic sequence numbers and non-decreasing UTC timestamps.
- Correlates pilot messages with controller responses.
- Records readback instruction assignment, mode changes, trigger waits, dispatches, verification and correction.
- Records accepted/rejected phase transitions and handoff start/rejection/completion/cancellation.
- Exposes a read-only event journal while preserving existing typed histories.
- Durable persistence/search/export remain later product work.
- Accepted: commit f9321da58a5c9f69e379a8e035b0f90d1d323a4; CI run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49550147583; Release build passed and 121 tests passed, 0 failed, 0 skipped.

## Current phase and handoff
**Phase 1 — Chinese ATC Core and controller workflow: ACCEPTED and CLOSED.**

- Final accepted Core commit: `dc2d62f34500bb74f6c67ddf6ff883f1f462330d`.
- Exact CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49559389225.
- Release build: 0 warnings, 0 errors.
- Tests: 220 passed, 0 failed, 0 skipped.
- Full acceptance report: `docs/PHASE_1_ACCEPTANCE_REPORT.md`.

Phase 2 is still locked/not started. Wait for the user's separate instruction before nationwide airport/city/frequency population. Do not assume Phase 2 starts automatically when Phase 1 closes.

Phase 1 scope is the simulator-independent deterministic Core and logical controller workflow. No claim is made for real TTS/STT, physical UI key/PTT input, real COM radio I/O, MSFS runtime integration, durable event persistence or complete product modules.


## Current environment caveat
当前构建与测试按 [CircleCI 验收说明](TESTING.md)执行。实机验证仍需 Windows 与 MSFS 2024。


## Legacy MSFS 2024 SimConnect components staged (2026-12-15)
- Imported the `sdk/` application-side bridge sources verbatim from `lzsg158/YUNJI-ATC-NEW` commit `00ba102ebc377d2edc125acdc6919ad27548fb49`.
- Added `sdk/IMPORT-NOTES.md` to document provenance and the integration boundary.
- Added an isolated Linux CI workflow for the portable wire, airport-inventory and radio-protocol tests. Run `49552990152`: all three compile and pass with warnings treated as errors and UBSan enabled.
- Main .NET CI run `49552990140`: Release build passed; 121/121 Core tests passed.
- These checks do not compile the Windows `bridge.cpp`, use the official SDK, or validate a live MSFS 2024 session. The imported directory contains no official `SimConnect.h` or `SimConnect.lib`; its build script requires the official SDK installed locally on Windows.
- This is isolated source staging and offline component testing only. No SimConnect runtime integration was started; Phase 1 has since been accepted as the simulator-independent Core/workflow only. SimConnect runtime work remains outside Phase 1.


## 2026-12-15 — V2 new-window recovery and governance

### Repository recovery
- Recovered the canonical private repository `lzsg158/Chinese-AI-ATC-Pro`; canonical branch remains `main` only.
- Confirmed that all nine requested project documents exist: `PROJECT_MASTER.md` at the repository root and the remaining eight under `docs/`.
- Pre-handoff main HEAD: `a9536f500c67f73b2a8e590794a6af381bac8796`; its push workflow run `49562618974` completed successfully.
- No source-code changes were made as part of this recovery.

### Current accepted implementation and product state
- Phase 1 (simulator-independent deterministic ATC Core and logical controller workflow) is accepted and closed.
- Accepted Core commit: `dc2d62f34500bb74f6c67ddf6ff883f1f462330d`; exact Release CI run `49559389225`; 220 passed, 0 failed, 0 skipped; 0 build warnings and 0 build errors.
- Phase 2 (nationwide airport/city/frequency network) has offline work under V2 Stage 3 but is not complete. Phase 1 acceptance did not by itself authorize live MSFS work.
- Airport identity catalogue: 270/270 records registered; 88 city associations evidence-verified and 182 unverified; per-airport scheduled-service status individually verified: 0; MSFS scene identifiers verified: 0.
- Production fictional frequency plan 0.4.0: 7 simulation regions, 267 city/service-area nodes, 267 ACC sectors, 270 airports with 1620 logical positions and 1350 communication groups, 534 ACC handoff routes and 2430 airport/terminal handoff routes. APRON and GND are mutually merged per airport. Frequency authoring uses project `airportRecordId` and does not wait for MSFS facility evidence; the simulator-binding ledger is still 0/270.
- The imported `sdk/` directory is application-side bridge source staged from `lzsg158/YUNJI-ATC-NEW` commit `00ba102ebc377d2edc125acdc6919ad27548fb49`. Portable offline tests passed 3/3, but the directory does not contain the official `SimConnect.h` or `SimConnect.lib`; the native Windows bridge and live MSFS 2024 integration remain unverified.

### V2 governance rules from the user
- The user's new top-level workflow has three gates: Stage 1 requirements confirmation; Stage 2 technical architecture/API/data/compatibility research; Stage 3 formal development.
- Formal coding/development is prohibited until the user explicitly sends the exact authorization phrase: **`需求确认完成，开始开发`**.
- The user's 44 product modules in the V2 startup instruction are the preserved product-scope baseline. They must be decomposed into uniquely numbered tasks and must not be removed.
- Keep the existing repository roadmap phases 0–7 and milestones M1-01–M1-09 as historical/product implementation tracking. Do not confuse the repository's accepted "Phase 1" (Core implementation) with the user's new three-stage governance gates.
- No active code task is in progress. Current conversation work is project recovery and Stage 1 requirements/status reconciliation only. Wait for the user's next task; do not begin nationwide data population or implementation without authorization.
- Every product task uses the user's status symbols: `☐` not started, `🔄` in progress, `☑️` implemented and tested, `⚠️` issue pending. A task is complete only after implementation, tests, compatibility checks, documentation and a successful commit to `main`.

### Known documentation consistency items
- `docs/ARCHITECTURE.md` §15 contains an older statement that the airport identity records are empty; the current `data/airport-catalog.json` contains 270 records. The current airport status is described in `docs/AIRPORT_COVERAGE.md` and `docs/DEVELOPMENT_STATUS.md`.
- `sdk/IMPORT-NOTES.md` still contains an older sentence saying Phase 1 is active; current `docs/PHASE_GATES.md` and this handoff state that Phase 1 is accepted and Phase 2 is separately locked.
- These are documentation cleanup items only; they were not changed during this recovery.

### Open design/verification items to carry into requirements and architecture review
- Complete the 250 outstanding airport-to-city mappings and verify airport scene identifiers and scheduled-service status from reliable sources.
- Define the nationwide city/region/ACC topology, airport seat configurations and project-authored fictional frequency assignments; validate all handoff routes and conflicts.
- Verify Doubao STT/TTS endpoints, models, authorized voice-ID listing/preview, quota and account requirements. Doubao remains the requested provider; older architecture alternatives must not silently replace it.
- Validate official MSFS 2024 SDK availability and build the native bridge on Windows; prove SimConnect telemetry and COM radio behavior in a live simulator session.
- Determine actual multiplayer traffic visibility and per-aircraft/default/third-party capability support without bypassing licensing or protection.
- Define old/new AIRAC mismatch handling and the supported SimBrief/manual flight-plan interfaces.
- Select a mainland-accessible cloud provider only after validating free quotas, SMS costs, data location and migration/export.
- Complete the detailed UI, diagnostics, account, update, internet-cafe security and single-installer architecture before release work.


## 2026-12-16 — User V2 Stage 1 nationwide airport mapping

### Confirmed mapping rule
- The user confirmed: map each airport's **primary service city / ATC city node** separately from its **actual physical administrative location**.
- Existing city mapping values represent the primary service city; do not overwrite them with the airport's physical county/district.
- Both fields require independent, traceable sources. Do not infer either from the airport name.
- Example: Xining Caojiabao Airport → primary service city Xining; physical location → Huzhu Tuzu Autonomous County, Haidong City.
- Multi-city service areas need one explicit primary node; preserve other service areas separately.

### Current progress
- Official CAAC airport identity baseline: 270/270 records.
- Existing primary service-city mappings with independent evidence: 20/270; remaining 250 are unverified.
- Added docs/AIRPORT_CITY_MAPPING_STAGE1.md as the Stage 1 research worklog.
- First research batch found 50 complete administrative-location source candidates, 7 partial candidates and 1 location-source item still pending. These are not yet written into the airport JSON catalogue and do not count as completed catalogue mappings.
- The current JSON schema has no administrativeLocation field. No code or schema change was made in this update.
- docs/DECISIONS.md, PROJECT_MASTER.md, docs/AIRPORT_COVERAGE.md and docs/DEVELOPMENT_STATUS.md now record the confirmed mapping semantics and Stage 1 gate.

### Stage gates — do not confuse the two roadmaps
- User V2 Stage 1 (requirements confirmation) remains 🔄 in progress. It closes only after all 270 primary service cities and all 270 actual administrative locations have evidence and cross-checks.
- After that, start user V2 Stage 2 (technical architecture research), as requested by the user.
- User V2 Stage 2 is architecture research, not formal coding. The repository's historical product Phase 2 and the user's new V2 Stage 2 are separate labels and must not be conflated.
- User V2 Stage 3 formal development remains locked until the user sends the exact phrase: "需求确认完成，开始开发".
- Do not mark the 270-airport mapping complete, start V2 Stage 2 early, or begin formal code work.

### Next task
Continue source research and validation for the remaining airports, keeping the 20 previously verified service-city mappings unchanged. Update this worklog and HANDOFF after each meaningful batch. No source-code changes were made in this mapping-progress update.


### Source-research batch update — 2026-12-16
- Mapping worklog now tracks 26 complete physical-location source records, 2 partial records and 1 pending source item.
- Added location evidence for Guangzhou Baiyun, Wuhan Tianhe, Hangzhou Xiaoshan and Jinan Yaoqiang; replaced inaccessible/weak source references for Chongqing Jiangbei, Nanjing Lukou and Qingdao Jiaodong.
- Primary service-city catalogue verification remains 20/270; no formal code/schema or airport JSON changes.
- Latest mapping-worklog commit: fb815cbae3a0546d193da1a31421740699da6c89. Continue research; do not close Stage 1 yet.


### CAAC location-evidence batch — 2026-12-16
- Added official CAAC AC-158-CA-2024-06 physical-location evidence for Hohhot Baita, Nanning Wuxu, Changsha Huanghua, Shanghai Pudong, Shanghai Hongqiao and Chengdu Tianfu.
- Airport mapping worklog now tracks 32 complete physical-location source records, 2 partial records and 1 pending source item.
- Primary service-city verification is now 59/270; 211/270 remain unverified; the production airport JSON/schema is unchanged.
- Latest mapping worklog commit: 04ca3358e2f39cbfa28fbd60bc79e8d26b348bd5. Stage 1 remains open.


### Regional location-evidence batch — 2026-12-16
- Added location evidence for Changchun Longjia, Taiyuan Wusu, Shijiazhuang Zhengding, Yinchuan Hedong, Chengdu Shuangliu, Kunming Changshui, Yanji Chaoyangchuan and Hulunbuir Hailar airports.
- The mapping worklog now tracks 40 complete physical-location source records, 2 partial records and 1 pending source item.
- Primary service-city verification is now 59/270; 211/270 remain unverified; the production airport JSON/schema is unchanged.
- Latest mapping worklog commit: a3259fb9032138e25c371f80c6c6d566d226e75e. Stage 1 remains open.


### Northeast / regional location-evidence batch — 2026-12-16
- Added full location evidence for Harbin Taiping, Changzhou Benniu, Zhangjiajie Hehua, Handan, Daqing Saertu and Tonghua Sanyuanpu airports.
- Added partial location evidence for Dalian Zhoushuizi and Yushu Batang; the exact physical location still needs stronger county/township evidence.
- The mapping worklog now tracks 46 complete physical-location source records, 4 partial records and 1 pending source item.
- Primary service-city verification is now 59/270; 211/270 remain unverified; production airport JSON/schema is unchanged.
- Latest mapping worklog commit: d0c6ca4e7f948954bda79b0bcc30b41befa1a35e. Stage 1 remains open.


### Southwest / central location-evidence batch — 2026-12-16
- Added full physical-location evidence for Lijiang Sanyi, Guilin Liangjiang and Yichang Three Gorges airports.
- Added partial location evidence for Guiyang Longdongbao; exact administrative boundary still needs confirmation.
- The mapping worklog now tracks 49 complete physical-location source records, 5 partial records and 1 pending source item.
- Primary service-city verification is now 59/270; 211/270 remain unverified; production airport JSON/schema is unchanged.
- Latest mapping worklog commit: 9ec0bbd17de055ac9b43e09a0f9a5c5b91685d38. Stage 1 remains open.


### Service-city catalogue batch — 2026-12-16
- Added 31 source-backed primary service-city mappings to data/airport-catalog.json; preserved the existing 20 verified records.
- Current city mapping: 59/270 verified; 211/270 remain unverified.
- Structural validation: 270 records, 270 unique sequential IDs, all 51 verified records have cityName and HTTPS source URLs; 219 unverified records retain null cityName/source fields.
- Data commit: https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/048d1cb9d1b7e7e11c8e22ea521caca0c50a8b54
- No GitHub Actions push run was returned for this exact commit; do not claim CI passed.
- Administrative-location research worklog: 46 complete source records, 5 partial and 1 pending; the production schema still has no administrativeLocation field.
- User V2 Stage 1 remains in progress. Do not start V2 Stage 2 until 270/270 service-city and 270/270 administrative-location mappings are sourced and checked. Formal coding remains locked pending the exact authorization phrase.


### Third service-city batch — 2026-12-16
- Added primary service-city mappings for Luoyang, Ningbo and Kashgar; preserved the previous 51 verified records.
- Current service-city mapping: 59/270 verified, 211/270 remain unverified.
- Data commit: https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab
- Exact GitHub Actions run #95 was in progress when last checked; verify final conclusion before claiming CI passed.
- Administrative-location research totals: 55 complete source records, 7 partial and 1 pending; the production schema still has no administrativeLocation field.
- Stage 1 remains open. Do not start V2 Stage 2 until 270/270 city and physical-location mappings have evidence and cross-checks.


### CI result for service-city data commit — 2026-12-16
- Exact data commit: e0177e5ff61a1bf216a3fc7ac8c2469bc47e23ab.
- GitHub Actions run #95: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650299117 — final conclusion: failure.
- Demo/Core Release build succeeded with 0 warnings and 0 errors.
- Core unit tests: 219 passed, 1 failed, 0 skipped.
- Failing test: AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence. It hard-codes an expected count of 20 verified mappings, while the catalogue now contains 54.
- Independent structural checks passed for the catalogue shape: 270 records, 270 unique sequential IDs, 54 verified city mappings each with a source URL, 216 unverified records still null.
- Do not report CI as passed or mark the mapping task complete. The fixed test expectation needs reconciliation in a future formal-code stage. User V2 Stage 1 forbids formal code work, so no test/code edits are made now.
- Current Stage 1 progress: 59/270 primary service cities verified; administrative-location research 55 complete, 7 partial, 1 pending. The production schema still has no administrativeLocation field.

- Next: continue source-backed mapping for the remaining 216 airports and their physical administrative locations. Keep the CI test mismatch documented; do not change tests until formal development is authorized.


### Fourth airport mapping batch — 2026-12-16
- Added primary service-city mappings for Linzhi, Urumqi, Huai'an, Heze and Ordos; current catalogue count is 59/270 verified, 211/270 unverified.
- Added/strengthened physical-location evidence for Linzhi Milin, Wanzhou Wuqiao, Liancheng Guanzhaishan, Huai'an Lianshui, Heze Mudan, Ordos Ejin Horo and Kashgar Laining. Urumqi Tianshan is only verified to city level.
- Administrative-location worklog totals: 55 complete, 7 partial and 1 pending.
- Latest catalogue data commit: https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7
- Run #95 remains failed due to the test expecting 20 city mappings while the catalogue has more. Do not change code/tests during V2 Stage 1.


### Latest mapping totals and CI — 2026-12-16
- Current primary service-city mappings: 59/270 verified, 211/270 remain unverified.
- Physical administrative-location research: 55 complete source records, 7 partial and 1 pending.
- Latest catalogue commits: 60ff6a9cce24a80bbd56a75dd34c88d9b31be3d7 (five new service-city mappings) and 83ac1353501b1461f1a0836c4a525ef4923740d2 (Kashgar source strengthened to Xinjiang Civil Affairs standard-place-name notice).
- GitHub Actions run #104: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650834238 — failure.
- GitHub Actions run #105: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49650955870 — failure.
- Both builds succeeded; tests were 219 passed, 1 failed, 0 skipped. The single failure is AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence, whose hard-coded expected count is 20 while the catalogue now contains 59.
- Do not mark the mapping task complete or claim CI passed. User V2 Stage 1 prohibits formal code/test edits; keep the test-baseline mismatch for the later formally authorized development stage.

- Continue evidence collection in Stage 1; do not start V2 Stage 2 until all 270 service-city and all 270 physical administrative-location records are independently sourced and checked.


### Additional CI run #121 — 2026-12-16
- Run #121: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49651457080 — failure.
- Release build succeeded with 0 warnings/errors; Core tests 219 passed, 1 failed, 0 skipped.
- Exact failure: AirportCatalogue_OnlyStoresCityMappingsWithSourceEvidence; AirportCatalogTests.cs line 35 expects 20 but the current airport catalogue contains 59 verified service-city mappings.
- Do not mark this work complete or claim CI passed. No code/test changes are permitted during user V2 Stage 1.


## 2026-12-16 — QA-001 complete: airport mapping test repair

### Authorization and scope
- User sent the exact authorization phrase: "需求确认完成，开始开发".
- Applied narrowly to the requested test/CI repair. This does not mean the 270-airport mapping gate is complete and does not silently authorize unrelated product modules.

### Code change
- Commit: `2b9cc20116aad2ed2dfd16a740fffb4fbf74a017`
- File changed: `tests/ChineseAiAtc.Core.Tests/AirportCatalogTests.cs`
- Removed the brittle hard-coded assertion that the total verified city mappings must equal 20.
- Retained the original 20 named city mappings as regression fixtures.
- Strengthened evidence checks: every verified mapping must have a non-empty city and an HTTPS source URL; every unverified mapping must keep city/source fields null.
- No airport JSON data or runtime product code was changed.

### Verification
- GitHub Actions run #122: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49651817451 — success.
- Release build: 0 warnings, 0 errors.
- Core tests: 220 passed, 0 failed, 0 skipped.
- The patch is a test-maintenance change; it does not claim live MSFS 2024, SimConnect, or third-party aircraft compatibility.

### Current project gate
- QA-001: ☑️ complete.
- MOD-02 nationwide airport mapping: 🔄 still incomplete; 59/270 primary service-city mappings verified, 211/270 pending.
- Actual administrative-location evidence is tracked separately in `docs/AIRPORT_CITY_MAPPING_STAGE1.md`; it is not yet a complete 270/270 dataset.
- Do not advance to V2 Stage 2 until the user's nationwide mapping acceptance gate is met, unless the user explicitly changes that requirement.
- Next task remains evidence-backed airport mapping research and documentation. Do not assume this narrow QA authorization approves unrelated feature implementation.


## 2026-12-16 — Latest nationwide airport mapping handoff

### Current status
- QA-001 test-baseline repair: ☑️ complete. CI run #122 passed 220/220 tests.
- Latest airport catalogue data commit: `f8fc47fe51fbf2820261ccf291440d81d1c2a6be`.
- Latest data CI run #126: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49654169415 — success; Release build 0 warnings/0 errors; 220 passed, 0 failed, 0 skipped.
- Airport identities: 270/270.
- Primary service-city mappings: 69/270 verified, 201/270 unverified.
- Administrative-location evidence worklog: 60 complete, 10 partial, 1 pending. Administrative-location data is not yet in the production JSON schema.
- Catalogue version: 0.5.0. The 10 new mappings are Dalian, Yinchuan, Lanzhou, Ganzhou, Dongying, Anqing, Mudanjiang, Shenyang, Yuncheng and Zhongwei.
- No frequency data, MSFS airport-scene identifiers, per-airport scheduled-service status or live simulator data was invented or imported.

### Stage gate
- User V2 Stage 1 (nationwide mapping) remains 🔄 in progress.
- Do not begin V2 Stage 2 until 270/270 primary service-city mappings and 270/270 actual administrative-location mappings have independent source evidence and cross-checks, including multi-city service-node decisions.
- User V2 Stage 2 is technical architecture research, not formal code implementation.
- The latest exact authorization phrase was applied to the narrow QA-001 test repair; it does not authorize unrelated product implementation by implication.

### Next task
Continue source research for the remaining 201 primary service-city mappings and the incomplete physical-location records. Prioritize ambiguous service areas (e.g. multi-city airports) for explicit primary-node review. Update the mapping worklog and handoff after each meaningful batch. Keep unverified catalogue fields null; do not infer from airport names.


## 2026-12-16 — Latest nationwide mapping handoff (batch 7)

- Latest data commit: `858706a06fb769deeb4212db23b51c4d9a2c9de7`.
- Latest data CI run #128: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49654968389 — success; Release build 0 warnings/errors; 220/220 Core tests passed.
- Airport identities: 270/270.
- Primary service-city mappings: 78/270 verified; 192/270 remain unverified.
- Administrative-location research: 66 complete, 13 partial, 1 pending.
- Catalogue version: 0.6.0. Nine new primary service-city mappings were added: Chizhou, Jiamusi, Datong, Zhangjiakou, Korla, Lianyungang, Golmud, Guyuan and Hanzhong.
- Baishan Changbaishan Airport remains unresolved because the primary ATC service node may be Baishan or the Changbaishan tourism region. Jinzhou Jinzhouwan Airport remains unverified pending better evidence.
- Do not treat partial administrative-location evidence as complete. Do not infer city names from airport names.
- User V2 Stage 1 remains 🔄 in progress; do not advance to V2 Stage 2 until all 270 primary service cities and 270 physical administrative locations are independently sourced and checked.
- Next: continue source-backed mapping for the remaining 192 airports and close the 13 partial location records.


## 2026-12-16 — Latest nationwide mapping handoff (batch 8)

- Latest data commit: `672725b7f5cee5e607e11d94d1e6cdfa3323760a`.
- Latest data CI run #131: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49655727977 — success; Release build 0 warnings/errors; 220/220 Core tests passed.
- Airport identities: 270/270.
- Primary service-city mappings: 88/270 verified; 182/270 remain unverified.
- Administrative-location research: 72 complete, 17 partial, 1 pending.
- Catalogue version: 0.7.0. Ten new primary service-city mappings were added: Xiangyang, Mianyang, Zhuhai, Beihai, Hengyang, Nanyang, Jingdezhen, Quanzhou, Quzhou and Changde.
- Do not treat partial administrative-location evidence as complete. Keep all remaining unverified catalogue city fields null.
- User V2 Stage 1 remains 🔄 in progress; do not advance to V2 Stage 2 until all 270 primary service cities and 270 physical administrative locations are independently sourced and checked.
- Next: continue source-backed mapping for the remaining 182 airports and close the 17 partial location records.


## 2026-12-16 — Option A decision recorded; mapping gate corrected

### Confirmed direction
Use MSFS 2024 airports/scenery as the base (default and supported installed third-party scenery). Chinese AI ATC Pro independently creates the controller positions, fictional frequencies, terminal/ACC sectors, handoff network, phraseology and ATC logic.

### Current status
- Repository: `lzsg158/Chinese-AI-ATC-Pro`; branch: `main` only.
- Latest pre-decision repository commit: `b17179bbb839bc2387bbfc1d4c397dbe32baf7ba`.
- Airport candidate index: 270 records.
- MSFS facility/scenery matches verified: 0/270; unverified: 270/270.
- Legacy primary-city citations: 88/270; historical only, not a completion metric.
- Legacy physical administrative-location research: 72 complete, 17 partial, 1 pending; archived, no longer required.
- No code, airport JSON or schema was changed in this decision update.
- V2 Stage 1 remains open under the revised definition. V2 Stage 2 technical architecture research remains locked.

### Next task
Define and verify the MSFS 2024 airport facility/scenery inventory path, then map the 270 candidate records to in-simulator identifiers and availability. Do not resume external city/admin-location research. Preserve the original airport and feature requirements.


## V2 Stage 1 task ledger — revised MSFS mapping definition

- `AIRMAP-001` Identify and validate the supported MSFS 2024 airport-facility/scenery inventory path: 🔄 in progress — official API research is complete; Windows SDK build and live MSFS validation remain pending.
- `AIRMAP-002` Match the 270 candidate airport records to MSFS facility identifiers or explicit unavailable states: 🔄 decision-ledger implementation complete; execution awaits a complete live MSFS facility export (0/270 verified).
- `AIRMAP-003` Record default/third-party/facility-only source and per-airport geometry capabilities: ☐ not started.
- `AIRMAP-004` Validate coverage, missing capabilities and mapping consistency; prepare Stage 1 acceptance report: ☐ not started.

These tasks replace the former external city/admin-location research checklist. No task may be checked until its evidence, tests/compatibility checks where applicable, documentation and main-branch commit are complete.

## Decision documentation commits and CI

The Option A decision was synchronized across the project documentation in these main-branch commits:
- `92e935fee81544f44aeb176e301be8d70fe688f6` — PROJECT_MASTER.md.
- `76d59afb52a923793d1f7769c9325733a6ec6bd4` — docs/DECISIONS.md.
- `fda5a50a73f748ba86b35c572d8a64e657006522` — docs/HANDOFF.md.
- `c3385177d9835c15df284d24c2bc087ef7abf508` — docs/DEVELOPMENT_STATUS.md.
- `05481898c2cca66b169e9817f27f13555c6f1789` — archive banner for docs/AIRPORT_CITY_MAPPING_STAGE1.md.
- `9905834d0bf0ffe28b46e94d118072ebccece468` — docs/AIRPORT_COVERAGE.md.
- `ef3905d5da651f53d5b3923fe1eeb3f25c2ede4b` — docs/ROADMAP.md.
- `6d7da86cdbaa8eab663e315ca2e3210693c03a0f` — docs/PHASE_GATES.md.
- `2f091dab0908e158e96f2bc0dd023c0e67b397fc` — docs/FREQUENCY_PLAN.md.
- `597dbba98f0747c4af86c8e439bee687b5583a37` — docs/ARCHITECTURE.md.
- `fba8f97736e7e445702834780b8fb13e3b9c7918` — docs/REQUIREMENTS.md.
- `eddd690b2195253d650ae2f359b0d5e4435e205c` — docs/CHANGELOG.md.

Latest verified CI for the final documentation commit before this handoff refresh: run #49659407073, success; Release build succeeded, 0 warnings, 0 errors; 220 tests passed, 0 failed, 0 skipped.


## 2026-12-16 — AIRMAP-001 official facility discovery and city-node seeds

- Confirmed the official MSFS 2024 world-wide facility API: `SimConnect_RequestAllFacilities` (SimConnect SDK 1.4.1+, MSFS 2024 Sim Update 3+), distinct from reality-bubble cache APIs.
- Updated `sdk/bridge.cpp` to use `SimConnect_RequestAllFacilities`, added one-shot `--airport-facility <ICAO>` detail mode, and added airport name/region/city-state/country fields to the detail response. The facility request still excludes all frequency fields.
- Updated `sdk/build.ps1` to fail early if the installed official SDK does not expose `SimConnect_RequestAllFacilities`.
- Created `data/city-node-candidates.json`: 85 unique city/service-area labels and 88 legacy airport-record seed links. These are candidate labels only, not final operational city nodes. Added JSON Schema and regression tests.
- No MSFS facility matches have been verified yet (0/270); no live MSFS or Windows SDK build has been performed in this environment. AIRMAP-001 remains 🔄 until local SDK compilation and simulator validation pass.
- Next: build on Windows with official SDK 1.4.1+, run `--airport-inventory`, then test one airport with `--airport-facility <ICAO>`. Preserve full and partial status outputs; do not infer visual scenery presence from a facility record.


## Latest authoritative handoff — AIRMAP-001 (2026-12-16)

### Current repository state
- Repository: `lzsg158/Chinese-AI-ATC-Pro`; branch: `main` only.
- Latest verified implementation commit: `b6fb3a3c81f14386636ca4b32f5a78173b0cc27b`. Latest handoff/status documentation snapshot before this refresh: `58615ce49b556523e1ef811c33eb60a1d53d9368`.
- Relevant implementation commits:
  - `ce826fac2995579b7b76b898226e617e66f2232d`: switched global inventory to `SimConnect_RequestAllFacilities`, added single-airport detail mode and airport name/region/city-state/country output.
  - `f00e16de3d9ac1384d6a9082585bc132c88f422b`: added 85 city/service-area candidate labels and 88 seed links, JSON Schema and regression test.
  - `27ae6edd53bf406afa6c4cfd464f856b83e4384a`: documented official facility discovery and updated mapping handoff.
  - `325e70a284325f984c944ca475acc4d52f7ea5af` and `b6fb3a3c81f14386636ca4b32f5a78173b0cc27b`: added optional region disambiguation and cleaned argument validation for detail queries.
- CI for latest code commit `b6fb3a3c81f14386636ca4b32f5a78173b0cc27b`:
  - .NET run #49662543285: success; Release build 0 warnings, 0 errors; 221 passed, 0 failed, 0 skipped.
  - SDK portable run #49662543383: success; wire helpers and airport inventory packet-validation assertions passed (offline only).
- The documentation snapshot CI run #49662864309 also passed: Release build 0 warnings/errors; 221 tests passed. The portable CI does not compile the Windows bridge against the official SDK and does not connect to MSFS. Native Windows build and simulator runtime remain unverified.

### Airport mapping status
- Candidate airport records: 270.
- Verified MSFS facility identifiers: 0/270.
- Detailed geometry compatibility verified in a running MSFS session: 0/270.
- Visual scenery packages verified in a running MSFS session: 0/270.
- The existing 270 candidate records do not contain verified simulator ICAO mappings. Do not infer ICAO from Chinese airport names.
- 88 legacy airport-city association rows represent 85 unique city/service-area candidate labels. All 88 links and 85 labels are preserved in `data/city-node-candidates.json`; they are candidate-only. Beijing, Chengdu and Shanghai each have two seed airport links. No control area, frequency or final airport assignment is defined.

### Task ledger
- `AIRMAP-001` Official API research and bridge source update: 🔄 in progress; waiting for local official SDK build and live MSFS validation.
- `AIRMAP-002` Match 270 candidate airport records to MSFS facility identifiers or explicit unavailable states: 🔄 decision-ledger implementation complete; live mapping execution pending (0/270 verified).
- `AIRMAP-003` Verify per-airport runway/taxi/parking/jetway geometry and visual scene source: ☐ not started.
- `AIRMAP-004` Validate nationwide coverage and prepare Stage 1 acceptance report: ☐ not started.

### Next required action
On a Windows x64 PC with MSFS 2024 running, install/use SimConnect SDK 1.4.1+ and Visual Studio 2022 x64 Native Tools. From the repository root, build with `sdk\build.ps1`, then run `sdk\scan-airports.ps1`. The script captures the world-wide inventory, scans all facility batches with checkpoint recovery and writes a separate generated ledger without overwriting the checked-in baseline. Confirm the inventory and every batch are complete, then inspect at least one default and one installed third-party airport. A facility record alone must never be reported as proof that a visual scenery package is installed.

## 2026-12-16 — AIRMAP-002 mapping decision workflow implementation

### Implemented
- Mapping ledger schema 2 with per-status counts, retained ambiguous facility candidates, facility-verification state, reviewer audit, independent scenery audit and review history.
- Exact normalized-name candidates are suggestions only. No decision is emitted from an incomplete, unreadable or duplicate facility scan.
- no-exact-name-candidate is deliberately narrower than airport absent: it means only that the completed readable scan had no exact normalized-name candidate.
- One facility key (ICAO|region) cannot be selected for multiple catalogue identities.
- Facility review requires reviewer ID, UTC timestamp, current evidence SHA-256 and explicit approve/reject. Scene review is a separate action and requires its own evidence reference/digest; verified visual scenery also requires a scenery package ID.
- A changed scan digest archives old review records and resets the current decision. Reapplying the same digest preserves the existing review.

### Still not complete
- No MSFS 2024 inventory JSONL has been captured in this environment; the checked-in mapping file remains 0/270 verified.
- No Windows SDK native bridge build or live MSFS 2024 runtime validation has been performed.
- No geometry or visual scenery acceptance has been claimed.
- CI for main commit `06840cfbdd31393091615fc22acdaea42c47825b` passed in [run 49680869948](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49680869948): 250/250 tests, 0 warnings and 0 errors.
- Next: obtain a complete airport-inventory plus per-facility detail export from a Windows MSFS 2024 session and apply it through the new ledger service. Keep AIRMAP-001/AIRMAP-002 open until that simulator evidence exists.

## 2026-12-16 — AIRMAP-002 batch scanner and import tooling

### Source implementation added
- sdk/bridge.cpp now supports --airport-facility-batch <manifest> using one SimConnect connection and per-airport request IDs.
- sdk/scan-airports.ps1 runs global inventory capture, batch detail collection, per-batch retry, checkpoint persistence, resume/reset and JSONL assembly.
- tools/ChineseAiAtc.AirportMapping applies the evidence through the existing .NET importer/decision service and writes sdk/out/msfs-airport-mapping.generated.json; it does not overwrite data/msfs-airport-mapping.json.
- ICAO+Region remains the facility identity key. Empty region is only reconciled from a unique matching detail result/root; ambiguous identifiers are not guessed.
- Offline tests cover manifest parsing and empty-region reconciliation.
- .NET CI run [#49685118680](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49685118680) passed: 251/251 tests, 0 warnings/errors. SDK portable run [#49685118343](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49685118343) passed, including PowerShell syntax parsing.
- Latest .NET run [#49685619161](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49685619161) passed the import CLI end-to-end smoke test, confirmed a generated schema-v2 ledger with one candidate suggestion, and confirmed the baseline input remained untouched.

### Still required
- Run sdk/build.ps1 on Windows x64 against the locally installed official MSFS 2024 SDK.
- Run sdk/scan-airports.ps1 with MSFS 2024 in a live flight session.
- Confirm the global inventory and all detail batches are complete; inspect at least one default and one third-party airport.
- Import the generated ledger, review the candidate suggestions, and separately verify visual scenery.
- Until this evidence exists, do not mark AIRMAP-001/AIRMAP-002/AIRMAP-003 or Stage 1 accepted. The checked-in ledger remains 0/270 verified.

## 2026-12-16 — automatic mapping and coverage report handoff

### New behavior
- Strict auto-verification rule v2: complete global inventory, complete unique ICAO+Region details, readable exact normalized airport-name match unique in catalogue and simulator facilities, China identity from the separate COUNTRY field, valid two-letter ICAO REGION matching the first two letters of a standard four-letter ICAO ident and consistent across inventory/root/result, valid coordinates, and catalogue SimulatorAirportIdent match when present. REGION is not a country code.
- Unknown country or missing/invalid ICAO REGION metadata remains a review-required suggestion. Known foreign-country conflicts, multiple facilities, or explicit catalogue ICAO conflicts remain ambiguous. Incomplete scans remain pending.
- Auto-verification stores the rule ID, required checks, raw scan SHA-256 and a per-airport evidence digest that also covers the catalogue identity fields and rule version.
- The existing review API can override an automatically verified match with an attributed decision. Re-importing identical evidence preserves decisions; changed evidence archives review history and recomputes.
- New airport-mapping report CLI emits Markdown and JSON coverage reports. The PowerShell scan pipeline creates both reports after applying the JSONL evidence.

### Outputs after a Windows/MSFS scan
- sdk/out/msfs-airport-scan.jsonl
- sdk/out/msfs-airport-mapping.generated.json
- sdk/out/msfs-airport-coverage-report.md
- sdk/out/msfs-airport-coverage-report.json

### Acceptance boundary
- Source implementation is committed and CI passed: .NET run #49696628471 built both applications with 0 warnings/errors, passed both CLI smoke paths and all 265 Core tests; SDK portable run #49696628468 passed, including the PowerShell scanner parser.
- No Windows SDK compile or live MSFS 2024 scan has occurred in this environment.
- The checked-in baseline remains 0/270 verified. Do not mark AIRMAP-001/002/003/004 accepted until live inventory, per-airport details and separate scenery/geometry checks are reviewed. CI confirms source behavior only; no Windows SDK compile or live simulator evidence is implied.
- The report counts geometry only for verified facility identities and reports visual scenery independently. A facility match must not be described as a verified visual scenery package.

### Latest baseline report artifact
- GitHub Actions [#49696911466](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49696911466) successfully generated and uploaded nationwide-airport-coverage-baseline (artifact ID 16953925514; Markdown and JSON files).
- The checked-in canonical 270-row ledger reports 0 verified facility identities, 0 auto verified, 0 human verified, 270 pending, and 0 visually verified scenes. This is a baseline report only; it is not live MSFS scan evidence.
- The same run passed both Release builds with 0 warnings/errors and 265 Core tests. SDK portable tests and PowerShell syntax parsing passed in run #49696628468.



### 2026-12-16 — SimConnect REGION rule correction
The earlier v1 condition `Region=CN` was based on an incorrect interpretation of the SDK field. Microsoft documents `SIMCONNECT_DATA_FACILITY_AIRPORT.region` as the ICAO region, while airport facility data has a separate `COUNTRY` member. Rule v2 now checks China in COUNTRY and validates REGION as a two-letter ICAO region code matching the first two letters of a standard four-letter airport ICAO ident and consistent across inventory/root/result. Regression fixtures now use `ZB` as the example ICAO region. This corrects matching logic only; no live airport matches have been claimed.


### 2026-12-16 — AIRMAP-003 scenery-package inventory handoff
- New sdk/scan-scenery-packages.ps1 reads UserCfg.opt / InstalledPackagesPath and inventories the MSFS 2024 package roots.
- Outputs msfs-scenery-package-inventory.json and .md. It reads manifest/layout, uses Package Order Hint when present, and extracts airport candidates from package naming and AirportServices/ICAO paths.
- scan-airports.ps1 invokes the package scanner automatically. The scanner never claims VFS mount state or visible-scene verification; SceneStatus remains independent.
- Fixture-based PowerShell tests and CI parser checks are added; hosted CI is pending.


### Latest verified commit — 2026-12-16
- Commit 175da48e8e727c62f4ba7452a136eb4790fb82f4 adds the local MSFS 2024 scenery-package inventory.
- .NET CI #49700837125 passed: 267/267 Core tests, both Release builds with 0 warnings/errors, and all CLI smoke tests.
- SDK portable CI #49700837211 passed: C++ portable tests, PowerShell parser checks and fixture-based package-inventory test.
- Still not a live simulator acceptance: package mount state and visible scenery remain unverified, and facility identity coverage remains 0/270 until the Windows/MSFS scan is run.


### 2026-12-16 — manual review workflow
- New CLI commands: review-facility and review-scene. The first records facility approve/reject decisions and candidate snapshots; the second records scene status, reviewer, UTC time, evidence file SHA-256 and scenery package ID.
- A scene cannot be reviewed until facility identity is verified. Default/third-party visual-scene verification requires a package ID. The package inventory alone is not proof of active or visible scenery.
- Exact CI run #49701426901 passed 267/267 Core tests, both Release builds with 0 warnings/errors, and the import/review/automatic-match/report CLI smoke tests.


### Scan startup simplification
sdk/scan-airports.ps1 now auto-invokes sdk/build.ps1 when the bridge executable is missing. The user still needs a Windows x64 Native Tools PowerShell environment, the official MSFS 2024 SDK and a running simulator. -Resume continues saved batches; -Reset discards the previous checkpoint; -NoAutoBuild disables auto-build.


### Latest exact-commit CI — 2026-12-16
- Commit: 04796ffa3d37aa325e62dc54db50e0d922868ebd.
- .NET run [#49701917094](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49701917094): Release builds 0 warnings/errors; import, facility-review, scene-review, strict auto-verification and coverage-report CLI smoke tests passed; 267/267 Core tests passed.
- SDK portable run [#49701917226](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49701917226): all portable C++ tests and PowerShell parser/package-inventory fixture tests passed.
- The auto-build path itself still requires native Windows/MSVC/official SDK verification; no live MSFS scan has occurred. Facility identity coverage remains 0/270.


### Exact-commit CI — manual mapping without exact name candidate
- Commit: 357e37cf9f580807e12c05dc214cb994f0066b6e.
- .NET run [#49703362221](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49703362221): both Release builds succeeded with 0 warnings/errors; import, facility review, scene review, no-exact-name facility search/manual mapping, auto-match and coverage-report CLI smoke tests passed; 269/269 Core tests passed.
- The test proves a no-exact-name airport can be manually mapped only from the same complete global scan and with an evidence digest match. It is a synthetic fixture test, not real airport mapping.


### Package-type classification refinement — 2026-12-16
- The local package inventory now distinguishes GENERIC_AIRPORT and BESPOKE_AIRPORT core airport data, CUSTOM_AIRPORT_LIFE airport-service packages, third-party airport packages/patches, GENERIC_SCENERY core generic scenery, third-party local/world scenery and scenery patches.
- Exact-commit SDK portable CI [#49704331196](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704331196) passed the PowerShell parser and fixture test for Community2024 airport package, Official2024 generic airport data, CUSTOM_AIRPORT_LIFE and regional scenery classification.
- Exact-commit .NET CI [#49704331227](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704331227) passed both Release builds with 0 warnings/errors and 269/269 Core tests.
- This remains package inventory code/fixture verification; it is not a scan of the user's installed packages or proof of VFS mount/visible scenery.


## 2026-12-16 新窗口交接与 V2 功能清单

**交接状态**　仅恢复项目、核对资料与验收证据，等待用户安排。未启动编码、架构研究或模拟器扫描。下次先读原仓库 `main` 的本文件末节，再核对最新提交和账本。只使用此仓库与 `main`。

- 仓库工程 Phase 0 与 Phase 1 已验收。用户 V2 阶段一为需求确认，沿用已选方案 A 的全国机场映射验收条件，当前仍未关闭。V2 阶段二为架构、接口、数据、兼容性与依赖研究，待映射验收后安排。V2 阶段三正式开发须有用户明确指令「需求确认完成，开始开发」。启动模板对口令的引用及历史专项授权均不扩大本轮范围。
- 恢复基线为 [`3a3fe56`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3a3fe56b53c517c8d167cc78f0fb97a4e230a423)，文档记录地景包分类及 CI。已核对该提交的 [.NET 日志](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704598987) 与 [SDK 离线测试](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704598897)。两次 Release 构建均为 0 警告、0 错误，Core 269 通过、0 失败、0 跳过。命令行导入、审核、匹配、覆盖报告及 C++ 协议、PowerShell 样例测试通过。前两次代码或测试提交为 [`f9e403f`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f9e403f62b91973559bfa481515247f2c921644e) 修正分类测试预期、[`86f8091`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/86f8091ae6c9ca383c559df369b3b7e85385ab28) 细分地景包类型。此次交接仅改 `docs/HANDOFF.md`，提交见[本文件历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。
- 九份文档齐全。[项目总纲](../PROJECT_MASTER.md)、[需求](REQUIREMENTS.md)、[架构](ARCHITECTURE.md)、[开发状态](DEVELOPMENT_STATUS.md)、[决策](DECISIONS.md)、[接口](API_REFERENCE.md)、[测试](TESTING.md)、[变更记录](CHANGELOG.md) 和本文件均已读取。另核对[路线图](ROADMAP.md)、[阶段门槛](PHASE_GATES.md)和[核心验收报告](PHASE_1_ACCEPTANCE_REPORT.md)。历史段落的空目录、城市考据进度、旧版 REGION 规则及早期授权范围不覆盖最新决定。

### 当前最先待执行的工作

**AIRMAP-001 的实机验证**须等用户安排。在 Windows x64、MSVC、官方 SDK 和运行中的 MSFS 2024 环境，验证原生编译与既有扫描流程，检查完整清单与机场详情，保留原始证据。先看 [SDK 说明](../sdk/README.md) 与 [自动匹配规则](AIRPORT_MAPPING_AUTOMATION.md)。未取得实机数据前不推断缺失机场，不用样例、包目录或旧城市资料代替。

| 任务 | 当前状态 | 仍需验收 |
|---|---|---|
| AIRMAP-001 | 🔄 已有 Bridge 源码、批量扫描及断点续扫入口 | ☐ 官方 SDK 原生编译、全量清单和实机详情采集 |
| AIRMAP-002 | 🔄 账本、严格匹配 v2、人工复核及无精确名称时的搜索已有离线证据 | ☐ 导入同一份完整实扫，逐条确认设施或有证据的不可用状态。无精确名称时保留待审 |
| AIRMAP-003 | 🔄 有包分类与地景审核工具 | ☐ 核查挂载、实际可见地景来源和各项几何能力。设施匹配与地景可见分开验收 |
| AIRMAP-004 | ☐ 全国实测报告与阶段验收尚未执行 | 现有报告工具可生成基线。实扫后核清未决、冲突、缺项与覆盖，再提交验收 |

[机场目录](../data/airport-catalog.json)和[映射账本](../data/msfs-airport-mapping.json)各有 270 个唯一 ID，集合相同。逐项核对得出 270 条均为 `pending-msfs-data`，已核验 0，证实不可用 0，视觉地景已核验 0。历史 88 条关联、85 个不同名称仅保留为[命名候选](../data/city-node-candidates.json)。不再采集外部服务城市、行政所在地或定期航班证明。[正式频率主数据](../data/frequency-plan.json)的大区、城市、机场、交接路线均为 0。不得以样例或模拟器频率填充。

### 已有工程验收，按原范围保留

| 任务 | 已验收范围 |
|---|---|
| ☑️ Phase 0 | Core、控制台及离线手机演示、测试工程、CI 和文档基础 |
| ☑️ M1-01 | 呼号、跑道、高度、航向、速度五项文本复诵核对 |
| ☑️ M1-02 | 飞行阶段、席位状态及过期交接取消 |
| ☑️ M1-03 | 原创频率模型与校验、适配器模拟下的逻辑转频 |
| ☑️ M1-04A | 270 条机场身份目录、结构校验与回归测试 |
| ☑️ M1-04B1、M1-04B2 | 各十条历史城市关联批次，已归档，不累计到实机进度 |
| ☑️ M1-05 | 自动、点击、按键三种文本分发与防重复 |
| ☑️ M1-06 | 中文纠错与原指令绑定 |
| ☑️ M1-07 | 会话内存事件顺序与关联记录 |
| ☑️ M1-08 | 七席位、九意图、中英文确定性解析 |
| ☑️ M1-09 | 单机逻辑全流程、边界保护和回归。[`dc2d62f`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/dc2d62f34500bb74f6c67ddf6ff883f1f462330d) 验收时 220 项通过 |
| ☑️ QA-001 | [机场目录测试基线修复](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49651817451)，仅测试维护 |

### 架构边界与待定事项

- Windows 桌面 Host 编排会话、UI、本地数据与语音。独立 x64 SimConnect Bridge 负责模拟器接口。.NET 8 确定性 Core 掌握许可决定权，AI 仅提出意图与措辞。豆包 STT/TTS 经适配器接入，同一输出统一调度。上述为既有设计，尚缺完整桌面与实机集成。WPF 和可选游戏内面板仍属方案，绿色箭头及 HUD 为明确需求。
- 机模缺项须隔离并允许手动降级，飞行员始终有最高控制权。禁止绕过授权、捏造位置气象导航或用真实频率、程序、交接表建立网络。云故障时本地基础管制继续。外部航班与模拟目标分源显示。
- 🔄 V02　机坪独立计数经离线测试，实机来源仍待验证。停机位数据不能代替机坪核验。
- ⚠️ R03.04　[电台契约](RADIO_INTEGRATION.md)要求备用频率写入、核对、激活与活动频率回读。[现有桥接说明](../sdk/README.md)仅描述受限的空中 COM1/2 活动频率写入。地面、备用侧、机型差异与频率间隔支持仍待核对。原频道复诵完成前不转频，实际活动频率不匹配不切席。
- 待定设计包括机场并席规则、城市终端与 ACC 拓扑、原创频率分配和交接路线，SimBrief 与手动计划合并、AIRAC 差异处理，机型适配清单与多人目标可见范围，豆包模型、授权音色及额度，语音抢占恢复细则，界面与更新流程，国内云供应商、短信成本、额度及迁移。外部真实航班只预留接口。技术验证留到对应阶段。
- 唯一发行文件为 `Chinese-AI-ATC-Pro-Setup.exe`。家庭与网吧共用，不发布 ZIP 便携版。自动安装、环境与模拟器检测、自动更新、配置保存、安全退出和完整卸载均保留。

### 44 个模块与逐项状态

开发口径（2026-12-26 起）：44 个模块为 ☑️ 17、🔄 26、⚠️ 1、☐ 0；140 个追踪项为 ☑️ 71、🔄 67、⚠️ 1、☐ 1。☑️ 只表示开发完成，不表示电脑/实机验证完成；电脑操作验证任务见[PC_VERIFICATION.md](PC_VERIFICATION.md) 和 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md)（当前 3/20 已验证，4 项可开始）。完整产品验收仍为 0/44 模块。MOD-09 已推进 R05.03 实时设施读取和 R05.05 离线滑行规划，批量采集工具归 MOD-02；地图、路线和绿色引导尚未验收。进度按本表和[最新交接](#latest)核对，历史快照保留原数值。

> 2026-12-23 用户决定：当前没有可用 Windows 测试电脑；需要电脑、MSFS 2024、真实 COM 或真实设备验证的项目暂置待定，等用户以后到网吧统一处理。离线任务继续推进；待定不是验证通过，电脑验证现为 3/20（PC-19、PC-15，2026-12-26；PC-02，2026-12-27），产品验收仍为 0/44。

[原需求快照](https://github.com/lzsg158/Chinese-AI-ATC-Pro/blob/3a3fe56b53c517c8d167cc78f0fb97a4e230a423/docs/REQUIREMENTS.md)共 17 节 126 个产品复选框，原文件勾选 0 项。R节号.序号固定对应快照内各节的复选框顺序，保留原文全部条件，后续不因插入而重排。V 编号将 V2、总纲、路线图和交互细则另行拆分以便追踪。共 140 个独立追踪项，含 126 个原项和 14 个补充拆分项。既有工程验收单独列示，不重复计为产品验收。

| 模块 | 状态与范围 | 子项编号与状态 |
|---|---|---|
| MOD-01 | 🔄 中文 AI ATC | ☑️ R01.01 中文对话和英文模式 <br> ☑️ R01.03 呼号、航司、意图及飞行参数识别 <br> 🔄 R01.04 飞行阶段和多机会话（已实现离线基础；复审发现身份变更未撤销旧复诵/播报/交接授权，须修复并回归；实机记录不变） <br> ☑️ R01.09 通话与复诵历史（原清单范围完成；Core 保留清理、Host 日期筛选与保留清理已接入） <br> 🔄 R01.10 许可规则校验（[遥测中断隔离已通过离线回归](#r0110-gap)，Host 离线审核预览已接入，生产证据来源与实机待验） <br> ☑️ V01 AI 候选意图接入（Core 安全边界、Host 离线演示入口与 OpenAI 兼容 HTTP 候选提供方已接入；仅候选、不绕过确定性校验，真实模型/网络与语音待验） |
| MOD-02 | 🔄 全国运输机场数据库 | ☑️ R02.01 大陆运输机场目录 <br> ☑️ R02.02 身份、省区、模拟器标识及状态 <br> ☑️ R02.08 缺项和覆盖面板 <br> 🔄 R17.01 设施映射 <br> 🔄 R17.02 地景来源及可用性 <br> 🔄 R17.03 几何能力 <br> 🔄 V02 机坪已独立记录，实机来源未验证 |
| MOD-03 | ☑️ 全国原创机场频率 | ☑️ R02.05 原创频率赋值 <br> ☑️ R02.06 版本、频率间隔和冲突校验 |
| MOD-04 | 🔄 原创城市区调频率 | ☑️ R02.04 终端及 ACC 扇区 <br> ☑️ R02.07 机场至终端至区调的交接路线 <br> 🔄 R17.04 全国原创席位、频率网络与管制逻辑（离线逐段解析、Host 预览、放行/改航状态入口、SimBrief OFP 航路规范化与当前已确认计划放行入口已合入；完整航路点/扇区解析、真实 COM/实机待完成） |
| MOD-05 | ☑️ 七类席位 | ☑️ R01.02 放行、机坪、地面、塔台、离场、进近、区调的中式专业用语 <br> ☑️ R02.03 逐机场席位配置及合并 |
| MOD-06 | 🔄 全程雷达与引导 | ☑️ R04.01 自机目标和飞行条（离线组装与 Host 飞行条已合入，实机待验） <br> 🔄 R04.04 飞行参数与航迹（离线记录已合入，实机待验） <br> 🔄 R04.05 航向高度速度引导（离线校验已合入，实机待验） <br> 🔄 R04.06 进近、复飞与交接（离线评估+Host入口/自动化联动控制台已接入，实机待验） <br> 🔄 R04.07 跑道占用及地空冲突（离线判定+Host入口/自动化联动控制台已接入，实机待验） <br> 🔄 V06 进近排序（离线判定+Host入口/自动化联动控制台已接入，实机待验） |
| MOD-07 | 🔄 语音引导联动 | 🔄 R04.08 语音雷达引导（离线入队+Host入口/自动化联动控制台已接入，真实TTS/实机待验） <br> 🔄 V07 可选自动驾驶联动（离线判定+Host入口/自动化联动控制台已接入，真实自动驾驶/实机待验） |
| MOD-08 | 🔄 飞行员优先 | 🔄 R04.09 随时接管并解除联动（离线统一协调、五协调器默认接入、Host 接管/解除按钮与共享协调器控制台已合入，实机待验） |
| MOD-09 | 🔄 独立机场地图 | ☑️ R05.01 地图显示（离线图层组装、Host 文件入口与 WPF 点图层渲染；真实设施数据与实机待验） <br> 🔄 R05.02 默认及第三方地景识别（离线识别+Host入口） <br> 🔄 R05.03 跑道、滑行道节点、机坪与机位数据（实时读取部分，待实测） <br> 🔄 R05.05 滑行路线规划校验（离线实现，实机待验） <br> 🔄 R05.09 按可靠几何重算（离线重算+Host入口） |
| MOD-10 | 🔄 游戏内滑行引导 | 🔄 R05.06 绿色箭头（离线模型+Host入口/自动化联动控制台，游戏内渲染未接） <br> 🔄 R05.07 HUD（离线提示文本+Host 控制台入口） <br> 🔄 R05.08 滑行道名、转弯、等待点和偏航（离线判定+Host 控制台入口） |
| MOD-11 | 🔄 机位识别 | 🔄 R05.04 区分廊桥和远机位（已做离线核对，实机待验） |
| MOD-12 | 🔄 SimBrief | 🔄 R06.01 授权读取计划（官方 HTTPS 读取+解析+可选本机用户名保存+本机授权授予/撤销及账号引用绑定，真实账号归属与实机未验，每次读取仍需显式同意，计划预览明示来源与 AI 参与声明） <br> 🔄 R06.03 呼号、机型、起降场、备降、巡航高度、航路及 SID/STAR（离线解析+航路语法结构化+OFP 导航日志原值，导航身份待验） |
| MOD-13 | ☑️ 手动计划 | ☑️ R06.02 输入航路和航点（原清单范围的离线草稿与 Host 航点级编辑完成；真实导航数据与 Windows 桌面人工操作见电脑验证） |
| MOD-14 | 🔄 AIRAC 兼容 | 🔄 R06.05 FMS、MSFS、SimBrief 新旧周期（离线周期比较） <br> 🔄 R06.06 冲突提示和手动替代（单一替代自动并明说，多候选待确认结构化，同名 SID/STAR 内容不同拒绝自动替换） <br> 🔄 R06.07 缺失不伪造、不静默替换 |
| MOD-15 | 🔄 机模兼容 | 🔄 R07.01 默认（已从 Bridge 遥测读取当前机模标题；分类/能力需人工声明） <br> 🔄 R07.02 付费（授权不绕过；人工声明与降级） <br> 🔄 R07.03 可兼容修改版（未核实降级；人工声明） <br> 🔄 R07.04 FMS、电台、自动驾驶、襟翼、起落架及状态检测（能力模型+人工声明；真实接口控制未验） <br> 🔄 R07.05 机型能力档案和降级（标题读取+人工声明+身份/代次变化清旧声明+本机档案持久化但不保存付费/修改版确认；真实档案未验） <br> 🔄 R07.06 缺失隔离（单项缺失不拖停 ATC；Host 声明窗口接入） |
| MOD-16 | 🔄 豆包 STT | 🔄 R08.01 安全配置（本机设置+环境变量引用、官方端点/变量名校验、凭据不落盘；豆包 v3 协议帧与客户端已实现，真实豆包连接待验） <br> 🔄 R08.02 普通话识别和航空术语规范化（离线 PTT 转写闸门+航空数字/术语规范化，豆包 v3 流式识别客户端已实现；真实音频与授权待验） <br> 🔄 R08.08 密钥与日志保护（密钥引用/脱敏、日志与设置文件不含密钥；真实云端日志审计待验） |
| MOD-17 | 🔄 豆包 TTS | 🔄 R08.03 安全配置（本机设置+环境变量引用、官方端点/变量名校验、凭据不落盘；豆包 v3 TTS 客户端已实现，真实豆包合成待验） <br> 🔄 R08.04 授权音色 ID 列表（操作员本机允许清单+格式/重复校验+持久化；云端授权未验） <br> 🔄 R08.05 分角色分席位配置与试听（本机角色/席位音色、音量/语速/风格分配+Host 窗口；真实试听未接） <br> 🔄 R08.06 语速音量风格（本机配置与校验；真实 TTS 未接） <br> 🔄 R08.07 模型、音色和额度状态（本地状态明确未验证/未知；云端查询未接） |
| MOD-18 | 🔄 三种复诵 | 🔄 R01.05 自动（Core 自动复诵+Host 离线控制台） <br> 🔄 R01.06 点击（Host 离线触发） <br> 🔄 R01.07 可配置按键或 PTT（本机模式/演示 PTT 键持久化；全局/摇杆待验） <br> 🔄 R01.08 核对及中文纠错（Core+Host 文本入口） <br> 🔄 V18 同一许可文本的播报、失败及取消状态（Core 状态机+Host 状态入口；真实音频待验） |
| MOD-19 | ⚠️ 自动及手动转频 | 🔄 R03.01 自动 <br> 🔄 R03.02 点击或快捷键（Host Bridge TUNE 命令客户端已实现；界面与真实 COM 待验） <br> ☑️ R03.03 驾驶舱手调检测（离线检测器与 Host 无线电面板显示；实机手调与自动流程撤权待 LIVE-01/02） <br> ⚠️ R03.04 活动与备用频率读回（COM1/2 只读遥测已扩展，待实测） <br> 🔄 R03.05 原频道复诵结束后调谐 <br> 🔄 R03.06 实际活动频率匹配后换席 <br> 🔄 R03.07 失败保留原席并降级 <br> ☑️ V19 复诵和转频独立配置及六种组合（离线状态机/配置/界面；真实 COM 与实机组合验证待 PC-06/LIVE-01） |
| MOD-20 | 🔄 国内航司呼号 | ☑️ R10.01 航司名称和标识（54 家，来源与别名已记录） <br> 🔄 R10.02 核实呼号及读音（公开权威来源交叉核对；逐家最终核实与真实语音/发音验收未完成） <br> ☑️ R10.03 中英文读法（全目录与航班号/尾字母） <br> ☑️ R10.04 航班数字读法与匹配（会话与复诵别名匹配） <br> ☑️ R10.05 区分 IATA、ICAO 和口头呼号（新增 IATA 同码冲突查询） |
| MOD-21 | ☑️ AI 副驾驶 | ☑️ R09.01 各机型航前至关车全流程检查单（4 类机型原创通用模板 + 操作员声明的机模标题联动与换机重验；真实机模探测、专属程序内容与实机待验） <br> ☑️ R09.02 自动播报（离线自动读项入统一音频队列；真实 TTS/音频待验） <br> ☑️ R09.03 手动操作及逐项确认（Core 状态机 + Host/WPF 离线检查单窗口） <br> ☑️ R09.05 着陆构型提醒（Core 状态机 + Host/WPF 窗口显示，无真实语音） |
| MOD-22 | ☑️ 性能与构型播报 | ☑️ R09.04 V1、VR、V2、抬轮、正上升率、起落架及襟翼（飞行员输入+文字播报；真实遥测/音频待验） <br> ☑️ R09.06 核实机型性能数据或采用飞行员输入（采用飞行员手动输入；已验证机型性能适配器未实现） |
| MOD-23 | ☑️ AI 机长广播 | ☑️ R11.01 按阶段自动（离线阶段广播入队，真实播报待验） <br> ☑️ R11.02 手动播控和重播（离线队列控制，真实音频待验） <br> ☑️ R11.03 中英双语（文字/请求语言，真实音频待验） <br> ☑️ R11.04 独立音色（Captain 角色与分配模型，真实音色待验） <br> ☑️ R11.05 延误、颠簸及备降等场景（离线场景状态，真实播报待验） |
| MOD-24 | ☑️ AI 客舱广播 | ☑️ R12.01 双语安全及服务广播 <br> ☑️ R12.05 乘务长与乘务员音色 <br> ☑️ V24 自动及手动播控 |
| MOD-25 | ☑️ 送餐广播 | ☑️ R12.02 自动与手动 <br> ☑️ R12.03 餐饮、特殊餐、暂停、恢复与结束 <br> ☑️ R12.04 颠簸及安全暂停 |
| MOD-26 | ☑️ 目的地介绍 | ☑️ R12.06 乘务长仅在进近前播报一次城市风光和地标（离线队列与状态完成；真实音频/首个音频帧/实机待验） |
| MOD-27 | 🔄 Global Audio Manager | ☑️ R13.01 全角色共用队列（统一队列 + Host 管制回复入队；真实 TTS/物理输出待验） <br> 🔄 R13.06 分角色音量、声音和播放设置（角色配置已注入统一队列并形成入队快照；真实 TTS/播放待验） <br> ☑️ R13.07 手动暂停恢复与历史（离线队列控制台与内存历史；真实音频待验） |
| MOD-28 | 🔄 语音优先级 | ☑️ R13.02 优先级与中断（离线逻辑队列与确认停止流程；真实音频/PTT待验） <br> ☑️ R13.03 同通道防重叠（逻辑通道模型与并发/互斥回归；物理通道绑定待验） <br> 🔄 R13.04 恢复或取消（Cancel/Restart 策略与暂停/恢复已实现，音频片段续播待验证） <br> ☑️ R13.05 消息过期（离线队列 TTL 与 Host 控制台过期设置；真实音频待验） <br> ☑️ R13.08 安全提示优先（SafetyCritical 入队优先及确认停止后抢占；真实输出待验） |
| MOD-29 | 🔄 模拟器实时气象 | 🔄 R14.01 QNH、风、温度、露点、能见度和云况（离线输入适配已完成，MSFS/COM 接入待做） <br> ☑️ R14.05 禁止虚构气象或跑道（只读 Host 面板与边界测试） <br> ☑️ R14.06 标明过期或不可用（只读 Host 面板与边界测试） |
| MOD-30 | 🔄 ATIS | ☑️ R14.02 情报代码与修订（离线 Core） <br> ☑️ R14.03 中英文文本（离线 Core） <br> 🔄 R14.04 自动、手动及语音请求播放（离线 Core 编排+Host 快照载入与播放入口已实现，真实音频/TTS/语音与实机待接入） |
| MOD-31 | ☑️ 一键诊断 | ☑️ R16.11 诊断并导出报告 |
| MOD-32 | ☑️ 航班自动记录 | ☑️ R15.01 飞行状态、阶段、航线、管制、复诵和转频记录（离线 Core 基础与 Host 自动采集完成；真实 COM/实机待验） <br> ☑️ R15.02 副驾驶与客舱事件时间戳（Core 校验、用户设置与 Host 机组事件记录入口已实现；真实机组语音/实机验证待做） <br> ☑️ R15.08 本地存储、检索、导出、保留及可选云备份（本地检索/导出/保留、Host 归档窗口与可选同步目录备份已实现；真实云服务同步/实机未验） |
| MOD-33 | ☑️ 回放 | ☑️ R15.03 时间轴暂停、定位和变速（Core 与 Host 只读回放窗口） <br> ☑️ R15.04 航迹、文字与日志同步（Core 与 Host 只读回放窗口） |
| MOD-34 | ☑️ 着陆分析（离线核心与 Host 入口） | ☑️ R15.05 接地垂速、地速、姿态、位置、中线偏差、构型及气象（离线 Core 与 Host 请求入口；样本可来自本机航班记录，真实 MSFS/COM 与实机待验） <br> ☑️ R15.06 按机型和跑道综合评分（离线规则引擎与 Host 入口；真实机型/跑道规则数据待验） <br> ☑️ R15.07 缺测标注（离线 Core 与 Host 报告） |
| MOD-35 | ☑️ 实时航线地图（离线核心与 Host 只读显示） | ☑️ R06.04 航线与进度（离线层与进度状态机；真实 MSFS 导航/Windows 实机待验） <br> ☑️ R16.01 自机、计划航线与实际轨迹（离线图层与 Host 显示；真实遥测/实机待验） |
| MOD-36 | 🔄 模拟器交通 | 🔄 R04.02 AI 及可读取对象（Host 交通表显示来源、样本时间与可读呼号；桥接未提供可信 AI/对象类型，分类未知、实机待验） <br> ☑️ R16.02 展示全部可靠可枚举交通（Host 交通表显示完整/部分快照与目标清单，部分快照不可建会话；真实 MSFS 枚举待验） <br> ☑️ R16.03 目标来源和时间戳（显示桥接来源与样本年龄；实机待验） |
| MOD-37 | ☑️ 多人联机（离线能力与展示） | ☑️ R04.03 联机目标与能力限制提示（离线能力模型/展示器与 Host 状态；仅来源明确标注的才标为联机；真实多人环境待验） |
| MOD-38 | 🔄 外部真实航班 | ☑️ R04.10 接口预留（只读接口与独立车道） <br> 🔄 R16.04 真实与模拟目标分开显示（Host 独立窗口已做，真实来源未接） |
| MOD-39 | ☑️ 账号（离线账号边界） | ☑️ R16.09 统一用户名注册登录（任意用户名 1–32 字符，无需手机号/邮箱/验证码；已补用户名找回密码、离线账号文件持久化与 DPAPI“记住用户名和密码”；Core 保留手机/邮箱渠道兼容边界、Host 离线账户窗口（深蓝塔台背景三态交互）与测试；真实云账号/短信/邮件、OS 受保护持久化与 Windows 实机未验） |
| MOD-40 | 🔄 国内云服务 | ☑️ R16.10 国内免费额度及短信成本（离线公开资料记录与校验；新增离线提供方适配层只读目录/评估/迁移预览，未登录账户、未核实实际资格） <br> ☑️ R16.12 云故障时保留本地基础管制（离线状态边界；未接入真实云适配器） |
| MOD-41 | ☑️ 主界面与模块 UI（离线范围） | ☑️ R16.05 仪表板与完整功能页（离线仪表板与七个功能页入口；Windows 界面人工操作与实机未验） <br> ☑️ V41 无线电面板、发射结果、快捷键冲突提示和电台选择（离线快照/冲突检测与 Host 只读面板；真实 COM/音频、全局快捷键和 Windows 实机未验） |
| MOD-42 | 🔄 统一安装程序（脚本已写，未构建实测） | 🔄 R16.06 家庭及网吧同一安装包（Inno Setup 脚本与单 Setup.exe 构建脚本已写；未在 Windows 构建/实测） <br> 🔄 R16.07 检测 MSFS 2024 和运行环境及自动更新（PowerShell 环境检测与更新清单检查脚本已写；未在 Windows/真实更新源实测） <br> 🔄 V42a 自动安装（安装脚本；未实测） <br> 🔄 V42b 保存配置（安装/卸载保留配置策略已写；未实测） <br> 🔄 V42c 完整卸载（卸载脚本与用户数据询问删除；未实测） |
| MOD-43 | 🔄 家庭与网吧兼容 | ☑️ R16.08 安全退出及凭据清理（离线会话标记、网吧模式凭据/会话文件清理、异常退出下次启动恢复；真实 Windows/网吧环境未验） <br> ☐ R16.13 发布打包、兼容矩阵和验收记录 |
| MOD-44 | 🔄 永久交接 | 🔄 V44a 逐项编号和验收证据 <br> 🔄 V44b 模块及总进度同步 <br> 🔄 V44c 每次任务交接和 main 提交追踪 |

状态口径（2026-12-23 用户确认）：☑️ 表示开发完成，已核对实现、功能测试、本地兼容性/数据校验、技术文档、main 提交和对应 CI；**不等于** Windows/MSFS/真实 COM/豆包/云/安装环境验证通过。需要电脑操作的任务单独列在 [PC_VERIFICATION.md](PC_VERIFICATION.md)，当前 3/20 已验证（PC-19、PC-15、PC-02）。⚠️ 表示开发因实机或外部条件受阻或无法判定完成。正式发布前仍须完成[发布前实机验收清单](PHASE_GATES.md#deferred-live-checks)和全部电脑验证。每次开发验收同步更新需求、模块与总进度、DEVELOPMENT_STATUS.md、HANDOFF.md 和提交记录。


## 2026-12-16 · 阶段一离线机场工具

用户已明确发送「需求确认完成，开始开发」，授权先开发无需用户电脑的阶段一机场工具及测试。上一节 44 模块与 140 项清单继续适用。☑️ AIRMAP-003-O1 机坪离线记录、覆盖报告、索引导入和否决回退已通过离线验收。原生 Bridge 未输出机坪计数时显示未知。仅调整云端可验证部分，原始账本未动，实机 0/270，未开启 V2 阶段二。


### 2026-12-16 · MOD-02 离线核验

- ☑️ AIRMAP-003-O1　[d696ea2](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/d696ea2e0704a11a602f862d9e11464304d455d7) 的 [CI 49718275788](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49718275788) 通过，两次 Release 构建 0 警告、0 错误，282 项测试通过，0 失败、0 跳过。覆盖 3000 条乱序样例、旧版账本、机坪独立计数、无效证据、审核否决与历史保留。只验收离线工具。
- ☑️ AIRMAP-004-O1　[9a7a827](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9a7a82777625cd9932107db515053e3bc718f4ad) 的 [CI 49718577959](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49718577959) 通过，两次 Release 构建 0 警告、0 错误，286 项通过、0 失败、0 跳过。中文待办与 JSON 逐机场分组已通过真实目录基线和合成场景回归。该次 CI 已生成 nationwide-airport-coverage-baseline 报告（制品 16963550064）。此项只涉及离线报告。R02.08、R17.03 与 V02 保持 🔄。正式产品仍为 0/44，完整模块状态 6 项进行中，1 项问题待处理，37 项未开始。全国实机核验 0/270，V2 阶段一未通过，下一项实机工作 AIRMAP-001。

### 上批目录核查与历史待办

本轮两项离线任务合计新增 17 个测试用例，未提交任何模拟机场匹配。目录和账本 ID 集合一致，270 个规范化名称互异，覆盖 31 个省级行政区和 7 个民航地区。按当前基线，270 项归为同一次批量采集，当前无需人工逐条审查。实扫后再按待办核查，有名称冲突或缺项时才按具体原因处理。

| 目录分组 | 机场数 | 待采集 |
|---|---:|---:|
| 华北 | 37 | 37 |
| 东北 | 28 | 28 |
| 华东 | 52 | 52 |
| 中南 | 44 | 44 |
| 西南 | 57 | 57 |
| 西北 | 24 | 24 |
| 新疆 | 28 | 28 |
| 全国 | 270 | 270 |

仍缺官方 SDK 原生构建、实机设施清单和可视地景证据。AIRMAP-001 至 003 保持 🔄，AIRMAP-004 实机验收报告保持 ☐。如继续离线工作，优先检查扫描中断恢复时对旧批次、缺包及损坏证据的处理。每次先读取 main 最新交接与提交，不能用离线测试解锁阶段二。


## 2026-12-16 · AIRMAP-001-O1

☑️ AIRMAP-001-O1　[65a2a71](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/65a2a716533e911e1aafee81ff5b885371f810b7) 的 [Windows 和 Ubuntu 扫描回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49719852146) 各通过 15 个场景，含损坏、丢包、非零退出、重试、旧记录隔离及断点恢复。原清单与有效片段合并后可复现。[.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49719852243) 两次 Release 构建均为 0 警告、0 错误，286 项全部通过。仅验收测试进程驱动的离线流程。

- ☑️ AIRMAP-001-O2　[44bc6da](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/44bc6da01e7afb57ba4a6b65d7896b4339fd4b46) 的 [扫描与协议回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720236625) 已通过。Windows 和 Ubuntu 各通过 16 个扫描场景及独立测试目录中文匹配，MSVC x64 与 Linux g++ 通过 wire_test.cpp。此前中文样例改名后损坏用例未真正修改测试文件，已纠正并增加断言。[.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720236684) 287/287，构建 0 警告、0 错误。只验证离线读取器与导入链路，未编译官方 SDK Bridge。
- ☑️ AIRMAP-003-O2　[49d7b74](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/49d7b7486cf61c874824c475651e8ecf8d71f3fb) 通过 [Windows 与 Ubuntu 离线回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720435899) 和 [.NET 287/287](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49720435913)。盘点能区分完整、部分、空目录、不可用，能识别缺失及损坏清单，避免误取服务包名称中的 LIFE。两平台各通过 16 个模拟扫描场景，未连接真实 MSFS。

## 2026-12-16 · 阶段一交接更新

本轮 AIRMAP-001-O1、AIRMAP-001-O2、AIRMAP-003-O2 三项离线工具已验收。沿用 Windows 桌面 Host、独立 SimConnect Bridge 和确定性 Core。测试进程位于 sdk/tests，只用于隔离回归。先前的离线续扫、重试和损坏检测待办已处理。最新代码和验收链接见上文，文档同步提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

- 🔄 MOD-02 机场目录 270/270，实机核验 0/270，270 条均待采集，没有机场被判定不可用。正式模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37。V2 阶段一未关闭，阶段二未开始。
- 🔄 AIRMAP-001 下一项需在实际安装 MSFS 2024 的 Windows 环境用官方 SDK 编译 Bridge 并采集全球清单及完整设施详情。托管 Windows CI 只编译了离线协议测试，尚未验证官方 SDK 联接或具体地景编码。
- 🔄 AIRMAP-002、AIRMAP-003 等待真实证据。全量输出为 `sdk/out/msfs-airport-scan.jsonl`，本地包清单为 `sdk/out/msfs-scenery-package-inventory.json`。按报告处理冲突，独立核对挂载、可视地景和几何能力。当前原生桥接没有独立机坪数量，缺失时保留未知。若仅替换地景细节，清单指纹可能不变，需使用新输出路径重新采集。
- ☐ AIRMAP-004 待实测完成后生成全国验收报告。不得用测试目录替换正式账本。换窗口先读取 main 的最新 HANDOFF.md。

<a id="current-plan-b"></a>
## 2026-12-16 · 方案 B 生效，V2 阶段二进行中

用户同意将实机验收集中到发布前。既有方案 A 继续决定机场数据来源。旧记录中“实机映射完成后才能启动阶段二”的限制已经取消。阶段一仍有实机待验项，原工程 Phase 1 独立 Core 的验收继续有效。

| 任务 | 状态 | 进度 |
|---|---|---|
| ARCH-201 | 🔄 | [机场标识与频率网络首轮设计](ARCHITECTURE.md#stage2-data) 已核对目录、账本、频率模型、校验器及 COM 契约，草案未写入运行数据 |
| ARCH-202 | 🔄 | [设计稿](ARCH_202_NETWORK.md) 和[静态复核](ARCH_202_CHECKS.md) 已提交评审，暂未定稿。270 条分组、260 个节点、570 条有向连接，不计实机覆盖 |
| ARCH-203 | 🔄 | [连续区调与转频](ARCH_203_HANDOFF.md) 首轮设计和[离线推演](ARCH_203_CHECKS.md) 已记录，运行时关联编号和实际 COM 待验证 |
| ARCH-204 | 🔄 | [备用交接与人工处理](ARCH_204_FALLBACK.md) 已提交评审，未进入实现 |
| AIRMAP-001 至 003 | ⚠️ | 三项实机部分后置。五项离线工具子任务保留验收。正式目录 270 条，实机 0 条，待采集 270 条，证实不可用 0 条 |
| AIRMAP-004 | ☐ | 待实扫证据齐备后生成全国验收报告 |
| LIVE-01 至 05 | ⚠️ | [发布前实机清单](PHASE_GATES.md#deferred-live-checks) 持续跟踪全部实机集成与安装验收 |

44 个模块、140 个原追踪项与五项验收标准保留。模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37。架构研究和实机验收分组不重复计入模块数。正式频率主表四类集合均为空，未新增、虚构或自动分配机场标识。设计登记不代表正式实现。

[c606915](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c6069151d7149761f2a6c0701dd1f277e88f06d3) 已登记方案 B 与 ARCH-201。ARCH-202 与后续设计进度见下文。

### ARCH-202 复核结论与未决项

保持桌面 Host、独立 Bridge 与确定性 Core。88 条候选关系沿用，另提 182 条项目分组。离线图全部节点间可达，229 个节点只有一条连接。10 组双机场共享关系、备用交接条件和新版机场键仍待评审。现有会话按角色拒绝连续 Center 交接，具体席位编号方案见 ARCH-203。正式主表为空，实机仍为 0/270，270 条待采集，证实不可用 0 条。MOD-02 至 MOD-05、MOD-19 未新增验收，44 个模块统计保持不变。

### ARCH-203 复核结论与未决项

[ARCH-202 基线 f67dd02](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f67dd02aa5b65b0db29c355cffe07a6c030d5b3d) 的 [.NET 测试 287/287 通过](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49723315969)。ARCH-203 另做 48 组事件检查与 26,184 次两段交接推演，均符合设计预期，未接入产品。复诵与转频独立设置，飞行员接管后停止后续写入。现有异步确认入口未接收原请求编号，需防止同目标重试误认旧回读。备用读写、用户手调检测、超时和在途写入边界仍待验证。

MOD-05、MOD-18、MOD-19 和 V19 不增加验收，模块总数和实机进度不变。方案 A、方案 B 与发布前检查继续有效。本次文档提交和修改文件见 [main 交接历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。新窗口读取最新交接后继续 ARCH-204，不得从测试图自动生成实机交接许可。

## 2026-12-16 · V2 接手核对

本轮仅恢复项目，不新增代码、不创建分支、不调整验收状态。核对基线：[main `f0868f0`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f0868f02093ede5a8838d1ab962afb48e664af05)。已核对 PROJECT_MASTER.md、REQUIREMENTS.md、ARCHITECTURE.md、DEVELOPMENT_STATUS.md、DECISIONS.md、API_REFERENCE.md、TESTING.md、CHANGELOG.md 和本交接文件。方案 A 继续决定数据来源，方案 B 允许阶段二离线设计先行，发布前实机验收不豁免。

- 44 个正式模块：☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个原追踪项和五项验收门槛不变。早期 Phase 1 Core 与五项离线机场工具的验收仍有效，不等于正式模块验收。
- 270 条机场候选记录全部登记；实机核验 0/270，270 条待采集，尚无条目被证实不可用。88 条旧城市关系仅作设计参考。正式原创频率表仍未填充。基线 [.NET CI 49724923219](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49724923219) 通过 287 项离线 Core 测试，不代替 Windows/MSFS 2024 实机验证。
- 架构保持 Windows Host、独立 SimConnect Bridge、确定性 ATC Core；豆包语音由可替换接口与全局音频调度承接，不能绕过 Core。ARCH-201/202/203 为设计待审。机场稳定键、共享城市节点、连续区调同角色交接、自动转频回读与飞行员手调仲裁仍未定稿或实测。
- 下一项：☐ ARCH-204，评估 229 个单连接节点的备用交接与人工处理路径，等用户安排。正式编码继续遵守指定口令；实机 AIRMAP/LIVE 项仍见上方发布前清单。

<a id="arch-204-review"></a>
## 2026-12-16 · ARCH-204 设计交接

🔄 [ARCH-204 备用交接与人工路径](ARCH_204_FALLBACK.md) 已提交评审。拓扑复核基于 `33a9f435`：229 个单连接节点关联 236 个机场、472 个机场方向；正式备用规则 0 条，失联默认不自动改派、不写电台。设计区分源席失效、单向断链、COM 不明和飞行员接管。无有效候选时保留最后确认状态、可用的文字与人工路径，不长期占用 Core 待交接。

仅更新设计、状态和交接文档，未实现或启用运行逻辑。阶段一实机核验仍为 0/270，MOD-19 仍为 ⚠️，正式产品 0/44。下一步评审规则字段、备用授权及人工提示；未取得既定正式编码授权前不改运行时。修改文件见 [main 提交历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

## 2026-12-16 · 航线全程指定区调

🔄 [ROUTE-COV-01 技术设计](ROUTE_COVERAGE_DESIGN.md) 细化现有 R02.07、R17.04。每条航线版本放行前逐段指定唯一责任席和原创频率；有缺项先补齐再重检，不猜测、不删分母。72,630 个异场有向机场对是草案拓扑规模，不是已分配航线。此提交仅文档，未写代码、未启用频率，阶段一实机仍 0/270。下一步在用户发送完整口令后实现航线版本、全程覆盖校验与回归。

## 2026-12-16 · 最新接手入口

本次逐份复核九份 V2 文档，代码与需求基线为 [`a9636b70`](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a9636b7021b9fa64da2bf126f7c3a875399cd929)；该固定提交的 [GitHub Actions](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49728316255) 已通过，不代表实机验收。44 个正式模块：☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个原追踪项：☑️ 0、🔄 26、⚠️ 1、☐ 113。既有 Core 和离线工具验收单独保留。

- 架构仍为 Windows 桌面 Host、独立 SimConnect Bridge、确定性 ATC Core；统一语音调度与实机集成未作正式验收。方案 A 的机场数据来源不变，方案 B 只将实机检查后置到发布前。270 条机场候选已登记，MSFS 2024 实机核验 0/270；阶段一实机门槛未通过，阶段二设计可先行。
- ARCH-201 至 204 均为设计评审，随后新增 [航线全程覆盖设计](ROUTE_COVERAGE_DESIGN.md)。下一个拟执行项是 ROUTE-COV-01 的航线版本、逐段覆盖校验和回归；不再把 ARCH-204 写作未开始。稳定机场／航线键、同节点双机场、备用授权和 COM 实测未定稿。正式频率表尚未填充。
- 等用户安排，未得到「需求确认完成，开始开发」不开展正式编码。此次只改变 HANDOFF.md，未新增验收勾选。

## 2026-12-16 · ROUTE-COV-01 离线预检实现

🔄 已实现航线稳定键和逐段检查：同端点不同走向区分，按航线／覆盖版本／频率版本精确查找。单独报告缺段、冲突、错误方向或非原创来源；失败不返回任何区调分配。新增 Demo `route-key`、`route-check` 命令及合成回归。正式航线、全国原创频率及许可绑定仍未导入，未接入运行时放行或转频。阶段一实机 0/270、正式模块 0/44，均未新增勾选。下一步：审核版数据装载、明确实际航段来源和接入放行前预检；再做真实 MSFS 验收。修改文件及 CI 见 [main 提交记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。
  
## 2026-12-16 · ROUTE-COV-01 审核数据与模拟放行

🔄 已实现审核航线包的离线装载、首次模拟放行检查和改航保护。审核方提供独立可信的 SHA-256；数据文件自身不能宣布通过。数据不符、区调缺配或离场／进近交接不全时，不产生已激活航线。在飞航班的改航先校验当前有效标记、已核实航段和全程新计划；未通过不替换旧计划，不占用 ATC 的指令或复诵状态。过期标记不能覆盖较新的计划。

当前交付只面向离线 Core 和 Demo 测试命令，无正式审核航线包入库、无 Windows Host／SimConnect 接线、无真实 COM 读写。阶段一实机仍 0/270，正式模块不新增勾选。下一步先选一批模拟航线、审核原创区调归属和频率数据，再接入桌面放行、改航提示与实机回归。修改文件及 GitHub CI 见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

## 2026-12-16 · 首批离线模拟航线

🔄 [SIM-COV-01 首批航线](../data/simulation-pilot/README.md) 已编写并复核：北京大兴到济南遥墙两条不同走法，加独立返程一条；9 个区调航段、8 项原创模拟频率、10 条有向交接。候选机场只有 2 座参与，不是全国覆盖。数据包哈希由独立清单固定，CI 通过 Demo 检查精确区调顺序并拒绝倒放去程冒用返程。未修改正式频率主表、未载入 COM、未做 Windows／MSFS 2024 实机，阶段一仍 0/270，正式模块勾选不变。下一步把首批路线接入计划导入与桌面流程的只读预览，再按实机条件验证。修改文件及运行链接见 main 提交历史。

离线包的审核摘要针对精确字节；`.gitattributes` 将试点 JSON 固定为 LF，避免 Windows 检出改变内容摘要。GitHub 增加 Windows 离线数据／命令烟测；这不是 Windows 桌面产品或 MSFS 2024 的实际运行验收。

## 2026-12-16 · 首批飞行计划的区调预览

🔄 Demo 新增只读 `route-preview`：导入已解析的计划 JSON，用同一份独立审核记录中的航线包和原创频道表摘要验证后，显示离场、每个航段的区调与原创频率、进近。东线、西线、返程分别匹配；混合路线、倒放去程、版本或摘要不符不显示可用分配。不会激活航线、发许可或写 COM。SimBrief/原始 AIRAC 解析、桌面界面和 MSFS 2024 实机联调仍待做。正式模块不新增勾选；机场实机仍 0/270。下一步接入可解析的飞行计划来源，保留选择及同端点路线区分。修改文件及 CI 见 main 历史。

## 2026-12-16 · R02.07 批次航线覆盖核对

🔄 按 [ROUTE-COV-01 第 4 节](ROUTE_…108984 tokens truncated…呼号、机场、席位/阶段、申请意图与证据输入；未提供 policy 时默认不信任任何观测来源，METAR 必须可解析并同时提供观测时间。审核通过真实 `OperationalClearanceGate` 与临时 `AtcSession`（使用 `OfflineOperationalClearanceEvidenceProvider`）执行；结果仅表示可提交管制员复核，不表示已发出许可。
- 新增 WPF `ClearanceReviewWindow` 与主窗口“许可审核...”入口：只读显示审核结果、失败原因、证据快照；不接 MSFS/COM/网络，不改变会话、电台或航班记录。
- 新增 Host.Core `HostClearanceReviewWorkspaceTests` 7 项；本地 Core **1548/1548**、Host.Core **315/315**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `57a7b26` 已推送；GitHub Actions 运行 [51859522146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51859522146) 的 Linux acceptance、Windows acceptance 均 success。
- R01.10 与 MOD-01 保持 🔄：本次仅补 Host 离线审核预览；生产证据提供器、Host 真实流程接线、MSFS 2024 飞行执行证据与实机验收仍待完成。统计不变：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️64/🔄56/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单继续复核剩余可离线子项（不得把实机门槛等同于整个条目不可离线）；真实 Windows/MSFS 2024、COM、音频与外部服务项继续挂起在 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · MOD-06 R04.01 Host 自机飞行条（离线范围）

- 新增 `HostOwnshipStripWorkspace`（`src/ChineseAiAtc.Host.Core/HostOwnshipStripWorkspace.cs`）：从最新 Bridge 遥测映射 `OwnshipObservation` 交给 Core `OwnshipFlightStripAssembler`，解析、节流、新鲜度与缺测处理留在 Core；`Observe` 对无效遥测保留上次观测并使其老化，呼号缺失时只用于解析的占位符不会写入飞行条，`Clear` 使飞行条回到 Missing；只读，不接 MSFS、COM 或网络。
- `MainWindow` 在会话遥测更新时推进自机飞行条，会话切换时清空；`RouteMapWindow` 增加可选飞行条提供器并在 `StripText` 显示 `DisplayText`、缺测与问题，未提供时显示“自机飞行条：未提供。”。
- 新增 Host.Core `HostOwnshipStripWorkspaceTests` 4 项；本地 Core **1548/1548**、Host.Core **319/319**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `d46147c` 已推送；GitHub Actions 运行 [51860731827](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51860731827) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R04.01 置为 ☑️（离线范围）；MOD-06 保持 🔄（实时自机雷达、交通与冲突等其余项待做）。统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️65/🔄55/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单复核剩余可离线子项（重点核实 MOD-21 R09.01 的机模联动/换机重验是否仍有离线可做部分）；Windows/MSFS 2024、真实 COM、音频与外部服务项继续挂在 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · MOD-21 R09.01 检查单机模联动与换机重验（离线范围）

- 新增 `HostChecklistAircraftLinkWorkspace`（`src/ChineseAiAtc.Host.Core/HostChecklistAircraftLinkWorkspace.cs`）：操作员显式声明 Bridge 机模标题到 4 类检查单模板的联动，保存于 `%LOCALAPPDATA%/ChineseAiAtcPro/checklist-aircraft-links.json`（schemaVersion 1、最多 100 条、128 KiB 上限、严格 JSON、原子写入并在失败时回滚）；标题校验 1–256 个非控制字符，匹配不区分大小写；重复/非法/超限条目加载时忽略并警告；不根据标题猜测类别。
- 新增 `HostChecklistAircraftLinkTracker`：按 Bridge 进程实例、连接代次与标题组成的 `SourceKey` 检测身份变化/失效；身份不可用时不给出联动类别、不沿用旧标题。`CopilotChecklistSession.RevalidateForAircraftChange` 与 `HostCopilotChecklistWorkspace.RevalidateForAircraftChange` 会清空全部确认并回到航前；有联动时应用声明类别，无联动或身份缺失时保留当前类别并等待人工确认。
- `CopilotChecklistWindow` 增加机模身份/联动状态、绑定与解除按钮和 1 秒身份轮询（读取 `BridgeAircraftIdentityReader` 的 6 秒新鲜度约束）；`MainWindow` 将 `_bridgeSupervisor` 传入窗口。自动读项仍只把当前项加入统一音频队列，不自动确认。
- 新增 Core 1 项、Host.Core 4 项回归；本地 Core **1549/1549**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `e028029` 已推送；GitHub Actions 运行 [51862144608](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51862144608) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R09.01 置为 ☑️（离线范围）；MOD-21 置为 ☑️（离线范围；R09.02/R09.03/R09.05 均已 ☑️）。真实机模探测、各机型专属程序内容、真实 TTS/音频、Windows 人工交互与 MSFS 2024 实机仍属 PC-13。统计：44 模块 ☑️15/🔄23/⚠️1/☐5；140 追踪项 ☑️66/🔄54/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单复核剩余可离线子项（重点核对 MOD-04 R17.04 的完整航路点/实际飞行计划接入等是否可离线继续）；Windows/MSFS 2024、真实 COM、音频与外部服务项继续挂在 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · MOD-04 R17.04 SimBrief OFP 航路规范化（离线子范围）

- 新增 `SimBriefRoutePlanBuilder`：把已接受的操作员 OFP 计划规范化为 `RoutePlan` 与 `RouteWaypointClaim`；校验起降机场、导航版本与离/进近席位成对；优先 navlog 航点，无 navlog 时用结构化航段，SID/STAR 未展开显式报告且不猜程序航点；重复同名航点按出现顺序编号（`#2`/`#3`）；结构化航路限制 token 仅绑定 From/To 精确匹配的航段；坐标不全/越界置空并报告；断链、自环、非法/不足航点 fail-closed；`NavigationIdentityValidated` 恒为 false。
- 新增 Core `SimBriefRoutePlanBuilderTests` 7 项；本地 Core **1556/1556**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `5ac5806` 已推送；GitHub Actions 运行 [51864599813](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51864599813) 的 Linux acceptance、Windows acceptance 均 success。
- R17.04 与 MOD-04 保持 🔄：本次仅补 OFP 航路规范化；完整航路点/扇区解析、实际飞行计划接入、真实 COM 与实机验收仍待完成。统计不变：44 模块 ☑️15/🔄23/⚠️1/☐5；140 追踪项 ☑️66/🔄54/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：继续按清单复核剩余开发项的可离线子范围；Windows/MSFS 2024、真实 COM、音频与外部服务项继续挂起在 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · MOD-19 V19 复诵与转频独立配置及六种组合（离线范围）

- 补齐 V19 的 CI 证据：原实现提交 `833a878` 的离线状态机、设置与界面覆盖六种复诵/转频组合、三种人工授权触发、自动/人工确认、取消与阶段变化清理；本次新增 2 项回归覆盖单项模式变更不改变另一配置、非法转频模式拒绝并保持当前值。
- 本地 Core **1558/1558**、Host.Core **323/323**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `833a878`、`f252c39` 均已在 main；GitHub Actions 运行 [51866834121](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51866834121) 的 Linux acceptance、Windows acceptance 均 success。
- 将 V19 置为 ☑️（离线范围）；MOD-19 保持 ⚠️：R03.01、R03.02、R03.05–R03.07 的真实 COM 调谐/席位切换、系统级点击与快捷键、驾驶舱手调与实机组合验证仍未完成（PC-06/LIVE-01）。统计：44 模块 ☑️15/🔄23/⚠️1/☐5；140 追踪项 ☑️67/🔄53/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：继续按清单复核剩余开发项的可离线子范围；Windows/MSFS 2024、真实 COM、音频与外部服务项继续挂起在 [PC_VERIFICATION.md](PC_VERIFICATION.md)。

## 2026-12-26 · MOD-04 R17.04 从已确认飞行计划激活离线放行状态（Host 接入）

- `HostRouteReleaseCoordinator` 新增 `ActivatePlanFiles`/`ActivatePlan`：用 `SimBriefRoutePlanBuilder` 把当前会话已确认的 `SimBriefPlanResult` 规范化为 `RoutePlan`，仅完整计划进入 `RouteReleaseGate.Activate`；机场项目编号、导航版本与离/进近席位由操作员提供，审核包原字节与独立 SHA-256 必填，失败保留旧快照并返回问题码；导航身份未验证，不接 COM/AtcSession，不产生许可或转频。
- `RoutePreviewWindow` 新增“当前计划放行”页，复用“放行 / 改航”页的审核包与 SHA；`MainWindow`/`CoverageWindow` 传入当前会话的 `ActiveFlightPlan.Plan`。`HostRouteReleaseCoordinatorTests` 新增 3 项（成功发布并从 OFP 形成 `FIX:A`…`FIX:B`、缺计划/审核包拒绝且不发布、文件入口失败保留旧状态）。
- 本地 Core **1558/1558**、Host.Core **326/326**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。提交 `9e63ab9`；GitHub Actions 运行 [51870619481](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51870619481) 的 Linux acceptance、Windows acceptance 均 success。
- R17.04 与 MOD-04 保持 🔄：剩余完整航路点/扇区解析、真实飞行计划、真实 COM 与 MSFS 实机验证。按追踪矩阵重新统计：44 模块 ☑️15/🔄25/⚠️1/☐3；140 追踪项 ☑️67/🔄62/⚠️1/☐10（此前记录的 15/23/1/5 与 67/53/1/19 有误，本次按矩阵行逐项重算）；电脑验证 0/19，完整产品验收 0/44。
- 下一项：继续按清单复核剩余可离线子项；已核对的剩余项依赖 Windows/MSFS 2024、真实 COM/音频、云账号/凭据、外部来源或权威导航/扇区数据，不能离线伪造。

## 2026-12-26 · 离线批次：交通展示、账号/AI/豆包/云备份与安装脚本（多模块）

- 提交 `a323667`（MOD-19 / MOD-36 / MOD-37）：Host Bridge 客户端新增 `TuneActiveFrequencyAsync`（通过 fixture 验证 TUNE 命令、radioResult 接受/拒绝、超时或停桥失败；未接桌面界面，真实 COM 待验）；Host 新增 `HostTrafficDisplay`，显示完整/部分快照、桥接来源、样本年龄、可读/未知目标和“AI 类型未知”分类，部分快照只用于观察不能建会话；多人部分新增能力模型与 `MultiplayerTrafficPresenter`，Host 状态显示“不可用/仅模拟器”、可见范围与限制说明。CI 运行 [51882701069](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51882701069) 的 Linux、Windows 作业均 success。
- 提交 `5a8491f`（MOD-32 / MOD-40 / MOD-41 / MOD-42）：新增账号离线窗口（注册/验证/登录/找回/退出，隔离账号数据）、OpenAI 兼容 HTTP AI 候选提供方（仅产出候选并受确定性校验约束、密钥只从环境变量读取、失败回退离线规则）、豆包 v3 协议帧与 STT/TTS 客户端（真实授权与音频待验）、可选云备份（航班日志复制到操作员指定/同步目录、保留份数、恢复、Host 窗口；不接云服务 API）、单 Windows 安装包脚本（Inno Setup 生成 `Chinese-AI-ATC-Pro-Setup.exe`、环境检测、更新清单校验、卸载清理；未在 Windows 构建/实测）。CI 运行 [51887324986](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51887324986) 的 Linux、Windows 作业均 success。
- 本地验证：Core **1588/1588**、Host.Core **332/332**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 清单更新：V01、R16.02、R16.03、R04.03、R15.08 置 ☑️（离线范围）；MOD-32、MOD-37 转 ☑️；MOD-36、MOD-42 转 🔄（R04.02 保持 🔄：桥接未提供可信 AI/对象类型分类；MOD-42 五项为 🔄：安装/检测/更新脚本已写但未在 Windows 构建实测）。统计：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1（仅 R16.13 未开始）；电脑验证 **0/20**（新增 PC-20 AI 候选提供方真实端点验证），完整产品验收 0/44。
- 电脑验证盘点见 [PC_VERIFICATION.md](PC_VERIFICATION.md)：本轮新增/改动均需 Windows/MSFS 2024、真实 COM、真实豆包账号、真实外部服务或安装环境验证，已更新 PC-03/PC-09/PC-12/PC-14/PC-16/PC-17 备注并新增 PC-20；待定不等于通过。
- 下一项：原清单的离线可写代码已补齐；剩余追踪项均依赖实机/真实外部环境。按 PC_VERIFICATION.md 完成电脑验证，或等待用户指派新的离线缺口。

## 2026-12-26 · MOD-08 R04.09 Host 飞行员接管入口接线（离线范围）

- 新增 `HostPilotTakeoverFactory.CreateDefault`：构造 `HostPilotTakeoverCoordinator` 时默认接入语音雷达引导、自动驾驶联动、进近排序、进近引导、跑道冲突五个既有协调器；只做组合，不馈入遥测、不产生许可或转频。`MainWindow` 用共享 `GlobalAudioManager` 创建，并在顶部增加“飞行员接管/解除接管”按钮，对所选会话调用统一接管/解除（解除按钮即显式确认），结果写入日志与仪表板；解除不会自动重开自动驾驶联动或恢复已撤销语音引导。
- 新增 Host.Core `HostPilotTakeoverFactoryTests` 1 项：默认工厂接入 5 个协调器且“未集成”为 0；接管后 `IsTakeoverActive` 生效、无音频入队；未确认解除被拒绝；确认解除后状态释放。本地 Host.Core **333/333**（Core 未改动，最近全量 **1588/1588**）、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `c4e5107` 已推送；GitHub Actions 运行 [51897591938](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51897591938) 的 Linux acceptance（job 160453265859）、Windows acceptance（job 160453266172）均 success。
- R04.09 与 MOD-08 保持 🔄：本次补齐桌面接管/解除按钮与五协调器默认接入；真实 MSFS 遥测/自动驾驶、语音输出、进近/排序/冲突生产数据与实机接管验收仍待 PC-09/PC-10。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。
- 下一项：继续把 Host.Core 中未接界面的协调器接入桌面（候选：无线电面板调谐按钮、进近引导/排序 UI、ATIS 播放窗口等）；每项按离线范围验证，不把离线代码完成当成实机通过。

## 2026-12-26 · MOD-19 R03.02 无线电面板手动调谐入口（离线范围）

- 新增 Host.Core `HostRadioTuneRequestBuilder.TryBuild(BridgeRadioTelemetry? telemetry, RadioUnit unit, string? targetMhzText, DateTimeOffset nowUtc, out HostRadioTuneRequest? request, out string message)`：仅允许 COM1/COM2；要求遥测非空、观测时间有效且不超过 2 秒、电台可用且有活动频率；活动频率和目标频率都须精确转换为 118.000–136.975 MHz 内的 25 kHz 步进值；目标与当前活动频率相同拒绝。成功只生成 `HostRadioTuneRequest(Unit, ExpectedKhz, TargetKhz)`；本方法不改频率、不代表 Bridge 接受，也不替代 Bridge 的代次/新鲜度/读回校验。
- Host `RadioPanelWindow` 新增“手动调谐（经 Bridge 请求，非真实 COM 验收）”区域：操作员选择 COM1/COM2、输入目标 MHz 并点击“调谐活动频率”，经 `LiveAirportBridgeHost.TuneActiveFrequencyAsync` 发出 TUNE 请求，显示 Bridge 接受/拒绝（id、Generation、Reason）或超时/连接错误；请求进行中禁用按钮防重。`MainWindow` 传入 Bridge 监督器和选中会话的 `AircraftKey`（同时修正此前误传 `SessionId` 导致预选不匹配的问题）。说明文本同步更新；不发送语音、不接管音频、不注册全局快捷键。
- 新增 `tests/ChineseAiAtc.Host.Core.Tests/HostRadioTuneRequestBuilderTests.cs` 3 项：合法新鲜遥测构造请求；过期或不可用电台拒绝；非法目标/非 25 kHz 活动频率/同频拒绝。本地 Host.Core **336/336**（Core 未改动，最近全量 1588/1588）、WPF Host Release **0 警告 0 错误**。
- 提交 `1e104a9` 已推送（提交标题中的 `MOD-08` 为笔误，本改动属于 MOD-19 / V41 无线电面板）；GitHub Actions 运行 [51899198964](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51899198964) 的 Linux acceptance（job 160458423991）、Windows acceptance（job 160458424299）均 success。
- 清单状态：R03.02 与 MOD-19 保持 🔄（真实 COM、全局快捷键与实机组合验证仍待 PC-03/PC-06）；V41 已为 ☑️ 离线范围。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。
- 下一项：继续把 Host.Core 中未接界面的协调器接入桌面（候选：进近引导/排序 UI、ATIS 播放窗口、滑行引导/自动驾驶联动入口等）；每项只按离线范围验收，不把离线接线当成实机通过。

## 2026-12-26 · MOD-30 / R14.04 Host ATIS 离线播放入口与快照载入（离线范围）

- 新增 `HostAtisSnapshotJson.TryReadFile(string? filePath, out AtisSnapshot? snapshot, out string message)`：只解析操作员选择的 ATIS 快照 JSON，严格拒绝未知成员、注释与尾逗号，字段名大小写不敏感，文件上限 1 MiB；兼容 UTF-8 BOM，缺失/空/超限/非法 JSON/IO 错误返回中文原因。有效期、机场一致与版次由 `AtisInformationManager.Sample` 校验，不在此重复或放宽。
- 新增 WPF `AtisPlaybackWindow(GlobalAudioManager)`：载入快照后显示 `AtisInformationManager` 生成的版次（机场、序号、情报代码/代码字、状态、有效期、中英文文本与问题）；选择中文/English 后点击“手动播报”或“自动播报”，经 `HostAtisPlaybackWorkspace` 把请求放入共享音频队列并显示 Core 状态、适配器结果、真实播放标记与审计记录。默认 `NullHostAtisPlaybackAdapter` 不执行真实播放，窗口与结果均不声称已播放。
- `MainWindow` 增加“ATIS播报...”按钮（位于天气面板之后），复用创建的共享 `GlobalAudioManager`；窗口只读写本机快照文件与音频队列，不连接 MSFS、COM、网络或云服务。
- 新增 `tests/ChineseAiAtc.Host.Core.Tests/HostAtisSnapshotJsonTests.cs` 3 项：合法快照解析、未知成员/坏 JSON 拒绝、缺失/空/超 1 MiB 拒绝。本地 Host.Core **339/339**（Core 未改动，最近全量 **1588/1588**）、WPF Host Release **0 警告 0 错误**。
- 提交 `6fe3a09` 已推送；GitHub Actions 运行 [51900436707](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51900436707) 的 Linux acceptance（job 160462393572）、Windows acceptance（job 160462393935）均 success。
- 清单状态：R14.04 与 MOD-30 保持 🔄（离线 Core 编排、Host 快照载入/手动自动请求入口已实现；真实 TTS/音频播放、语音请求识别与实机验证待 PC-11）；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。
- 下一项：继续把 Host.Core 中尚未接界面的协调器接入桌面（进近引导/排序、跑道冲突、语音雷达引导、自动驾驶联动、滑行引导等），每项补测试、文档、提交与 CI；不得把离线接线计为实机/真实音频验证通过。

## 2026-12-26 · MOD-06/07/08/10 Host 自动化联动控制台（离线范围）

- 新增 `HostAutomationCoordinators` 与 `HostPilotTakeoverFactory.CreateDefaultSet`：一次创建并共享语音雷达引导、自动驾驶联动、进近排序、进近引导、跑道冲突、滑行引导协调器及统一接管协调器；`CreateDefault` 委托该集合，桌面接管按钮与控制台操作同一实例，不再各自维护平行状态。
- 新增 `HostAutomationConsoleWorkspace`（10 个操作）：联动开启/关闭/手动操纵报告（无需载荷）、联动评估、语音雷达引导、进近排序、进近引导、跑道冲突、滑行引导（严格 JSON 载荷，未知字段/注释/尾逗号/枚举名非法即失败，无业务载荷时直接报错）；进近引导支持“手动复飞”。所有载荷固定按 `OperatorConfirmed` 来源交给既有协调器，不冒充真实模拟器；业务拒绝以协调器结果如实显示，控制台不回填、不推断。
- 新增 `AutomationConsoleWindow` 与 `MainWindow` 的“自动化联动...”按钮：选择会话、动作、允许的手动入口，填写 JSON 载荷并显示协调器结果；窗口说明不连接 MSFS/COM、不执行真实自动驾驶/语音/游戏内渲染。JSON 字段说明来自各 `Host*Update` 模型，进近/排序中涉及的真实交通、跑道、位置数据仍须操作员提供，控制台不生成。
- 新增 `HostAutomationConsoleTests` 6 项：共享实例开启/关闭、手动操纵解除、统一接管阻断联动、坏 JSON 不调用协调器、无会话由协调器拒绝、手动复飞经既有阶段转换。本地 Host.Core **345/345**（Core 未改动，最近全量 **1588/1588**）、WPF Host Release **0 警告 0 错误**。
- 提交 `c013b57` 已推送；GitHub Actions 运行 [51902491603](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51902491603) 的 Linux、Windows 作业均 success。
- 清单状态：R04.06/R04.07/V06/R04.08/V07/R04.09/R05.06-R05.08/MOD-10 保持 🔄（离线协调器及 Host 入口已接入；真实交通/遥测/音频/自动驾驶、游戏内渲染与实机待验）；MOD-06/07/08/10 仍为 🔄。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。
- 盘点结论：Host.Core 的离线工作区、协调器与入口已由桌面窗口或“自动化联动...”控制台覆盖，无剩余非 PC 阻塞的离线代码入口；剩余 66 个 🔄、1 个 ⚠️（R03.04 待实测）、1 个 ☐（R16.13）均依赖真实 COM/MSFS/音频/账号/云端/Windows 安装环境或正式数据审核与发布证据。下一项：全部转入 [PC_VERIFICATION.md](PC_VERIFICATION.md) 的 20 项电脑验证（当前 0/20）与正式数据审核/发布，不再新增离线功能分叉。

## 2026-12-26 · MOD-40 离线云提供方适配层（离线范围）

- 新增 `CloudProviderAdapterModels`、`ICloudProviderAdapter`、`EvaluationCloudProviderAdapter` 与 `CloudProviderAdapterCatalog`：只从 `CloudServiceEvaluation` 公开评估清单构造提供方目录，按已声明的 `Service` 文本映射短信/邮件能力，不推断备份、账号会话或迁移能力；`AccountVerified` 需要评估标记与提供方 `VerificationStatus == "account-verified"` 同时成立。
- 选择评估检查非空能力、地域匹配、公开价格中的套餐名、账号资格与操作员 `QualificationVerified`；缺少或未核实信息一律给出明确问题并 fail-closed，不把未核实提供方视为可用。迁移计划仅在评估成功时生成 4 步**预览**（首步保留本地管制与记录、无需网络），不执行迁移、不调用云 API。
- 新增 Core `CloudProviderAdapterTests` 9 项；本地 Core **1597/1597**、Host.Core 未改动（最近 **345/345**）、WPF Host 未改动（最近 Release **0 警告 0 错误**；Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `722e4af` 已推送；GitHub Actions 运行 [51912897195](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51912897195) 的 Linux acceptance（job 160502039141）、Windows acceptance（job 160502038762）均 success。
- 清单状态：MOD-40 保持 🔄（真实云服务账号/API、短信发送与 Windows/MSFS 实机未验）；统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。
- 电脑测试操作指引已写入 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md)：按 PC-19/15/16/20/17 → PC-01/02/03/04 的顺序操作，并逐项说明其余任务当前可测部分与未完成边界。

## 2026-12-26 · MOD-39 / R16.09 账户窗口登录界面重设计（离线参考）

- 重设计 `AccountWindow.xaml`：左侧品牌与状态区（本地离线基础管制可用、账号服务为离线参考模式），右侧“登录 / 注册 / 找回密码”三态切换与统一表单；会话状态、校验/退出入口固定在右上角。
- `AccountWindow.xaml.cs` 增加模式切换与按钮启用状态：登录页保留账号/密码与登录入口，注册页展示显示名/验证码/完成验证，找回页切换“新密码”；不改变 `AccountClient` 与 `OfflineAccountService` 行为。
- 窗口继续明确声明：本地离线参考账号服务，不发送短信或邮件，验证码仅在结果中显示，请勿输入真实账号密码；登录会话仍仅在当前窗口内存保留。
- 本地 `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1`：0 警告 0 错误；未改动 Core/Host.Core，最近全量 Core 1588/1588、Host.Core 345/345。
- 提交 `ddc10f8` 已推送；GitHub Actions 运行 [51910112927](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51910112927) 的 Linux acceptance（job 160493202772）、Windows acceptance（job 160493203078）均 success。
- 清单状态不变：MOD-39/R16.09 保持 ☑️（离线参考范围）；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20，完整产品验收 0/44。真实云端账号、短信/邮件、系统受保护会话持久化与 Windows 界面人工验证仍待 PC-16。

## 2026-12-26 · Bridge 可执行文件更名 ChineseAiAtcBridge（离线范围）

- Bridge 的 SimConnect 应用名改为 `Chinese AI ATC Pro Bridge`，原生输出与全部有效引用统一为 `ChineseAiAtcBridge.exe`：`sdk/bridge.cpp`、`sdk/radio_protocol.hpp`、`sdk/build.ps1`、`sdk/scan-airports.ps1`、`src/ChineseAiAtc.Core/Services/LiveAirportBridgeHost.cs`、`SystemDiagnosticsService.cs`、`src/ChineseAiAtc.Demo/BridgeMonitorCli.cs`、`SystemDiagnosticsCli.cs`、`src/ChineseAiAtc.Host/MainWindow.xaml.cs`、`src/ChineseAiAtc.Host/README.md`、`tools/package_bridge_monitor.ps1`、`tools/review_bridge_report.py`、`tools/ci/windows-acceptance.ps1`、`.circleci/config.yml`、`.circleci/scripts/ci-native-build.ps1` 及 README/PC 指南等。未改 Bridge/无线电通信协议与行为；旧名仅保留在历史文档和拒绝旧名的测试中。
- 新增 Core 测试 `LiveAirportBridgeHostTests.LegacyBridgeFileNameIsRejected`：旧文件名 `YunjiSimConnect.exe` 在构造 `LiveAirportBridgeHost` 时由文件名校验拒绝（`ArgumentException`）。本地 Core **1598/1598**、Host.Core **345/345**、WPF Host Release **0 警告 0 错误**、Demo Release **0 警告 0 错误**、Python `tests/test_review_bridge_report.py` **11/11**；Core 测试工程保留 1 个既有 CS1998 警告。
- 提交 `d7dc426` 已推送；GitHub Actions 运行 [51938653127](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51938653127) 的 Linux acceptance（job 160583918345）与 Windows acceptance（job 160583918617）均 success。
- 清单与统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 0/20；完整产品验收 0/44。更名不改变任何电脑验证边界。

## 2026-12-26 · PC-19 通过、PC-15 首次未通过与 F1–F6 修复

- 电脑端首次运行 PC-19/PC-15（代码 `1123faa`，Windows 10 Pro 23H2 22631.6060，Host 自包含 .NET 8.0.34，MSFS 2024 1.9.37.0 运行但未连接；下载 ZIP 678 文件，sha256 `2352b57767f0ef4a88d744248f1ef7c94751c314248242b0f1fd52ac8f8f78d0`）。
- **PC-19 通过**：覆盖面板显示 270/270 机场、1350/1350 标准席位、1620 逻辑席位、1350 通信组、267 城市、267 ACC、1617 有效频率、2964 路线，0 错误/警告，映射 0/270；重复读取与关闭重开数值/像素一致；独立 PowerShell 重算数据文件 SHA-256 一致。证据 `C:\PC-evidence\PC-19-20261226\`。非阻断观察 3 条：主界面按钮裁切（F1 已修）、`tools/detect-environment.ps1` 无 BOM 在 PS 5.1 解析中文失败（已修）、用户级 .NET SDK 不在 apphost 默认路径（采用自包含发布）。电脑验证 **1/20**；证据与记录已写入 [PC_VERIFICATION.md](PC_VERIFICATION.md)。未改模块开发统计。
- **PC-15 首次未通过**：通过部分为功能页 7 页 13 入口打开无崩溃、无线电缺测显示、快捷键冲突拒绝与合法保存/两次重启读回（F7/F12/F11）、诊断 JSON/Markdown 脱敏导出。失败/问题 F1 默认 1206×893 主界面“已注册会话”操作按钮被 Bridge 交通区挤压裁切，最大化 1920×1040 仍只显示 23/32 且无滚动条；F2 功能页“账户与更新”摘要仍写账户窗口尚未接入；F3 功能页摘要列出的入口多于实际按钮（计划/机组/语音/记录页）；F4 快捷键冲突拒绝后分析仍显示旧键位未发现冲突且失败文本带 `(Parameter 'settings')`；F5 关闭会话作用域窗口后清空会话选择；F6 航班记录空态显示“1 个问题”。证据 `C:\PC-evidence\PC-15-20261226\`（截图 01–31、诊断 JSON/Markdown、host-data-after、environment-20261226）；测试后 Host 正常关闭，`%LOCALAPPDATA%\ChineseAiAtcPro` 归档后删除。PC-15 在 [PC_VERIFICATION.md](PC_VERIFICATION.md) 记为 ⚠️ 未通过，修复后必须重测。
- 修复提交 `5144e4a`：`MainWindow.xaml` 左栏改 `ScrollViewer`+`StackPanel`，新建会话→已注册会话（`SessionGrid Height=140`，WrapPanel 32 按钮）→Bridge 交通（`Height=180`），按钮可滚动访问；`MainDashboardService.Pages` 摘要对齐实际入口与实际可用性；`HostRadioPanelWorkspace.Save` 错误消息去掉 `nameof(settings)`；`RadioPanelWindow` 保存失败保留输入分析预览并在成功前不被定时刷新覆盖；`MainWindow.RefreshWorkspaceKeepingSelection` 在 5 处操作后保留会话选择；`FlightRecordWindow` 空态“条说明”；`tools/detect-environment.ps1` 加 UTF-8 BOM；新增 Host.Core 测试 `ShortcutConflictFailureMessageHasNoParameterSuffix`。
- 本地验证：Host.Core **346/346**、Core **1598/1598**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）。
- CI：GitHub Actions 运行 [51958916797](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51958916797)（Linux acceptance job 160647461325、Windows acceptance job 160647461818）均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **1/20**；完整产品验收 **0/44**。下一步：用户下载最新 ZIP 重跑 PC-15（F1–F6），其余按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md) 继续 PC-20/PC-16/PC-17/PC-18 等。

## 2026-12-26 · PC-15 复测通过（电脑验证 2/20）

- 电脑端用 main `820b8115ae5229ba2c1e43a1e2fa892da37e07c1`（修复 `5144e4a` 为其祖先，其后仅两个文档提交）的 ZIP（2,345,573 字节，sha256 `f9a1170c9ffd1c7bb0b8be0a4fd5ebaaab78b5a6b665dc4c4c34c6d877ac2222`，解压至 `C:\Chinese-AI-ATC-Pro-820b8115`）复测 PC-15；Windows 10 Pro 23H2 22631.6060 x64 网吧环境，.NET SDK 8.0.428，Host 自包含 .NET 8.0.34，MSFS 2024 1.9.37.0 未连接。
- 构建 `ChineseAiAtc.Host.csproj -c Release` 0 警告 0 错误；Host.Core 346/346；Core 1597 通过 + 1 个 Linux-only 跳过。
- 复测结果：F1 左栏滚动与 32/32 按钮、F2/F3 功能页摘要与 13 入口、F4 快捷键冲突即时提示且无 `(Parameter 'settings')`、F5 关闭 5 个窗口后会话选择保留均通过；F6 按新版指南口径通过——空 `flights` 目录显示“扫描 0 个文件，0 条说明。”，全新无目录显示“扫描 0 个文件，1 条说明。”（`SOURCE_DIRECTORY_MISSING`，诚实缺测说明）。诊断导出、哈希与脱敏检查符合预期。
- 证据：`C:\PC-evidence\PC-15-20261226-retest\`（截图 01–49、日志、诊断 JSON/Markdown、哈希清单、summary.md）；PC-19 未重跑；测试后 Host 正常关闭并归档删除 `%LOCALAPPDATA%\ChineseAiAtcPro`。详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **2/20**；完整产品验收 **0/44**。下一步按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md)：PC-16（离线账户/云备份）→ PC-20（真实 AI 端点）→ PC-17（Windows 安装/打包）与 PC-18，然后 Bridge+MSFS 的 PC-01→PC-04 等。

## 2026-12-27 · MOD-39 深蓝图塔台登录界面重做（离线）

- 按用户提供的 `B深蓝电台.png` 重做 `src/ChineseAiAtc.Host/AccountWindow.xaml(.cs)` 与 `src/ChineseAiAtc.Host/Assets/login-background.png`：无系统标题栏的深蓝黄昏塔台背景、居中 ATC 圆标与标题、左对齐用户名/密码表单、右上角最小化/关闭、白色未登录/已登录状态条；登录/注册/找回密码三态通过链接切换，保留密码占位、`记住用户名和密码（本机）` 勾选和`忘记密码？`入口，窗口按工作区收缩并可滚动。
- 账号核心逻辑未改：任意用户名 1–32 字符注册即登录、离线账号文件持久化（PBKDF2 盐/哈希，无明文密码）、用户名找回密码并撤销旧会话、Windows DPAPI 记住登录、手机/邮箱渠道兼容边界保留。未接入真实云账号、短信/邮件、网络或语音。
- 验证：WPF Host Release **0 警告 0 错误**；账户测试 **10/10**；Host.Core 未改动（最近 357/357）；背景图由本地 Pillow 离线生成，无外部服务依赖。
- 提交 `23e69dc`、`fe53811` 已推送；CI 运行 [52041371012](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52041371012) 结果：Linux acceptance、Windows acceptance 均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 **0/44**。真实 Windows 界面人工验收仍属 PC-16。
## 2026-12-27 · R01.04 当前机场自动识别与项目频率数据加载（离线范围）

- 新增 `HostCurrentAirportWorkspace`：只有 `data/msfs-airport-mapping.json`（或用户映射账本）中同时满足 `matchStatus == verified-match` 与 `facilityVerificationStatus == verified` 的项目机场才可作为识别对象；用 5 海里内、10 秒内有效的本机遥测位置匹配，多个候选相距不足 1 海里报歧义，非空中且高于机场标高 5000 英尺按高空飞越排除；缺遥测、过期、映射未审核、范围外或歧义时给出明确原因，不猜测机场、不加载其他机场数据。
- 识别成功后自动从 `frequency-plan.json` 加载该机场项目原创的 6 类席位、所属城市 ACC 扇区及与这些席位/扇区直接相关的交接路线，并显示在“当前机场...”窗口；**不自动选择当前活动席位、不改动 COM 频率**，加载内容仅供管制员核对。
- 新增 `HostAirportMappingLedgerStore.LoadActive`：优先读取 `%LOCALAPPDATA%\ChineseAiAtcPro\msfs-airport-mapping.json` 的用户映射账本，校验失败时明确提示并回退到内置 `data/msfs-airport-mapping.json`（当前基线 0/270 已核验，因此不会把未审核候选当成已识别机场）；窗口显示映射来源。审核后的 verified 账本需由 PC-01 映射流程生成后放入该用户文件（或后续随安装包发布）；在此之前真实运行会诚实显示“映射未审核”。
- `MainWindow` 仪表板新增 `DashboardAirportText` 与“当前机场...”按钮；连接时加载映射与频率计划，遥测无效/断线时重置显示。新增 `HostCurrentAirportWorkspaceTests` 7 项、`HostAirportMappingLedgerStoreTests` 3 项；本地 Host.Core **357/357**、WPF Host Release **0 警告 0 错误**。
- 提交 `7c97016` 已推送；GitHub Actions 运行 [52031294848](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52031294848) 的 Linux/Windows 作业结果：Linux acceptance、Windows acceptance 均 success。
- 清单状态不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 0/44。自动识别仍需已审核映射导入与 Windows/MSFS 实机验证（PC-01/PC-03/PC-04）。

## 2026-12-27 · R01.04 Bridge 机场清单行步长修复与 PowerShell BOM（PC-01 重测前置）

- 用户（m12784）要求“修好” PC-01 的 Bridge 清单解析阻塞。修复 `sdk/inventory.hpp`/`sdk/bridge.cpp`：不再用 `sizeof(SIMCONNECT_DATA_FACILITY_AIRPORT)`/结构体 `memcpy` 作为行宽；改为固定偏移解码（Ident[9]@0、Region[3]@9、Latitude@12、Longitude@20、Altitude@28），按 `m.dwArraySize` 与总字节数接受 **36/40/41 字节**行步长（41=36 数据+5 尾部），其他步长整包拒绝；`InventoryProgress` 保留原有 count/index/rows/重复包/零行/总数一致校验，暴露 `rowStride()` 供写入端使用；新增 `decodeAirportInventoryRow` 供离线单测。`sdk/inventory_test.cpp` 增加 41/40 步长、未知步长拒绝与字段偏移解码断言（35 字节短行拒绝）。
- 同批修复 5 个含中文的 PowerShell 5.1 脚本缺少 UTF-8 BOM：`installer/build-installer.ps1`、`sdk/scan-airports.ps1`、`sdk/scan-scenery-packages.ps1`、`tools/package_bridge_monitor.ps1`、`tools/update-check.ps1`；避免 Windows PowerShell 5.1 把 UTF-8 中文按 GBK 误读导致扫描脚本无法启动。
- 本地离线验证：`g++ -std=c++20 -O2 -Wall -Wextra -Werror -pedantic -I sdk sdk/inventory_test.cpp` 编译并通过全部断言（本轮无 MSVC，未本地编译 `sdk/bridge.cpp`；bridge 编译由 Windows CI 验证）。
- 提交 `27253a0`（清单修复）已推送；GitHub Actions 运行 [51988741570](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51988741570) 的 Linux acceptance job `160741796118`、Windows acceptance job `160741796506` 均 success。提交 `ad2d21b`（BOM）已推送；GitHub Actions 运行 [51989203673](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51989203673) 的 Linux acceptance job `160743259776`、Windows acceptance job `160743260059` 均 success。`sdk/README.md` 同步写明行步长与字段偏移；消息队列/协议不变。
- **PC-01 仍为 ☐ 未验证**：2026-12-27 首次电脑验证（Windows/MSFS 2024，main `3068880` 源码解压，Bridge 为 CI 51974766572 产物 sha256 `DFDE4AFA…`）在清点阶段失败，Bridge 返回 `expectedPackets=74, receivedPackets=0, reportedRows=0, validRows=0, invalidRows=0, rejectedPackets=74, reason=sdk_timeout`，脚本 `scan-airports.ps1:91` 报 `Incomplete inventory packets.`，未进入设施批次，也未生成正式扫描 JSONL/映射账本/覆盖报告；证据 `C:\PC-evidence\PC-01-20261227\`、`summary(5).md`。失败原因与本修复一致，须重新下载最新 main 构建 Bridge 后复测 PC-01（`-NoAutoBuild -BridgePath <新 Bridge>`；脚本 BOM 已修，无需再复制镜像改 BOM）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**（PC-19、PC-15、PC-02）；完整产品验收 **0/44**。下一步：Windows 端从最新 main 重新构建 Bridge → 复测 PC-01（再按指南继续 PC-03/PC-04/PC-20）。

## 2026-12-27 · MOD-39 R16.09 找回密码、离线账号持久化与记住登录（离线参考）

- 用户要求恢复找回密码，并开发“记住登录用户名和密码”。`OfflineAccountService` 新增可选 `accountStorePath`（Host 使用 `%LOCALAPPDATA%\ChineseAiAtcPro\offline-accounts.json`）：启动加载、注册/验证/找回后原子写回；仅保存账号标识、显示名、PBKDF2-SHA256 盐与哈希，**不保存明文密码**；损坏/IO 异常按空目录处理。
- 用户名找回密码：不要求手机号/邮箱/验证码；规范化用户名并校验新密码后重设密码、标记已核实、撤销该账号全部既有会话；未知用户名返回 `AccountNotFound`；手机/邮箱找回仍保留在 Core 边界。Host 账户窗口新增“找回密码”页签（用户名、新密码、确认新密码），明确离线参考服务不验证真实身份。
- 记住登录：`AccountWindow` 新增“记住用户名和密码（本机）”选项；登录/注册成功且勾选时由 `AccountRememberStore` 使用 Windows DPAPI（`CryptProtectData`/`CryptUnprotectData`，当前用户范围）加密密码写入 `%LOCALAPPDATA%\ChineseAiAtcPro\account-remember.json`，下次打开自动填入并勾选；取消勾选成功登录或找回密码成功后清除；非 Windows/DPAPI 失败不保存并提示。会话令牌仍仅当前窗口内存，不落盘。
- 测试：`AccountServiceTests` 新增 `UsernameRecoveryAndAccountStorePersistAcrossRestart`（注册→重启服务登录→找回→旧 token/旧密码失效→新密码成功→第三实例持久登录→非法输入拒绝→存储文件无明文密码）；账户测试 **10/10**；本地 Core **1600/1600**、WPF Host Release **0 警告 0 错误**；Host.Core 未改动（最近 347/347）。
- 提交 `1536a23` 已推送；GitHub Actions 运行 [51986957321](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51986957321) 的 Linux acceptance job `160736117679`、Windows acceptance job `160736118145` 的 Linux acceptance、Windows acceptance 均 success。
- 清单状态不变：MOD-39/R16.09 保持 ☑️（离线参考范围）；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 **0/44**。真实云端账号、真实找回身份校验、短信/邮件、DPAPI 在 Windows 实机上的记住登录与 PC-16 界面验证仍待完成。

## 2026-12-27 · MOD-39 R16.09 统一任意用户名注册登录（离线范围）

- 用户要求取消手机号登录、统一为任意用户名注册。`AccountChannel` 新增 `Username`（Host 账户窗口默认使用）：去掉首尾空白、1–32 个字符、拒绝控制字符，允许任意中文/字母/符号用户名；`OfflineAccountService` 对 Username 直接创建已核实账户并自动建立会话，重复注册返回 `AccountExists`，验证码相关请求返回 `AlreadyVerified`，不支持离线找回；内部账户索引改为大小写不敏感。旧 Phone/Email 渠道与验证流程保留在 Core 服务边界内，未删除。
- `AccountClient.RegisterAsync` 在注册成功时保存返回的会话（注册即自动登录）；`AccountWindow` 移除渠道选择、验证码和找回密码页签，只保留“登录 / 注册”两态与用户名、密码、显示名（注册），界面明确说明无需手机号/邮箱/验证码；旧的三态重设计被本改动取代。
- 新增 `AccountServiceTests.UsernameRegistrationIsDirectAndAcceptsArbitraryNames`；账户测试 9/9 通过；本地 Core **1599/1599**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 1 个 CS1998 警告）；Host.Core 未改动（最近 347/347）。
- 提交 `8a7587b718c9533b8686b45e9f750a55d8c97250` 已推送；GitHub Actions 运行 [51984695494](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51984695494) 的 Linux acceptance job `160728959370`、Windows acceptance job `160728959667` 均 success。
- 清单状态不变：MOD-39/R16.09 保持 ☑️（离线参考范围）；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 **0/44**。真实云端账号、真实短信/邮件、系统受保护会话持久化与 Windows PC-16 界面验证仍待完成。

## 2026-12-27 · PC-02 第三次复测通过（电脑验证 3/20）

- 电脑端用 main `3068880291035113665a95acb79d725075fa5d00` 源码（`main.zip` 2,351,478 字节 sha256 `3B882DF4CC70F83157D4E7D8B35056E629588BFA72E12FA368BFBF8F4B2C70D4`，解压至新目录）重新构建 Host Release（0 警告 0 错误）并 `dotnet publish -r win-x64 --self-contained true`（471 个文件；Host exe 151,552 字节 sha256 `A4960BE185EEF4763031CA843B192CD9B1FFE1D662D9AB233CF06C93BC26EA25`），Bridge 沿用 CI 运行 [51974766572](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51974766572) 产物（401,920 字节 sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`；`3068880` 未改动 Bridge）。环境：Windows 10 Pro 23H2 22631.6060 x64 网吧环境，.NET 8.0.428，MSFS 1.9.37.0 地面驻停 A321，本机初始席位“地面”。仅执行 PC-02，未重跑 PC-15/PC-19。
- **PC-02 通过**：呼号始终 `ASXGS`；首次连接、断开重连、重载飞行（`SimConnect_FlightLoad` 返回 `0x00000000`，`flightSequence` 1→2）、终止并重启 Bridge（新 PID，`flightSequence` 重置 1）四阶段 `sim:user` SessionId 全部新建：`108c93549e5e4b53b1c3967c1b83c770` →（断开移除）→ `aa4af3657582470eb520b3e3e8e620d2` → `81b218fb14664303a6969135f61e5bdb` → `d7b16652dce249868d7146274d0fea39`；各阶段历史存储均为 `Healthy`、错误码为空，未出现 `SEQUENCE_MISMATCH`；Bridge PID 11172→26124→25708，最终 `EventJournalCount=1`、`HistoryCount=0`、`CurrentFlightPhase=Parked`、`ActiveStation=Ground`。
- 证据：用户上传的 `summary(4).md`、5 张截图（`01-connected-new-host-new-session.png`、`02-disconnected.png`、`03-reconnected-new-session.png`、`04-reload-fs2-new-session.png`、`05-restart-bridge-fs1-new-session.png`）、`state-01-initial.txt` 至 `state-05-after-bridge-restart.txt`、`build-provenance.txt`、`main-commit.json`。呼号修复 `eaf5b12` 与新会话修复 `3068880` 均获实测确认。详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- 统计：开发统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**（PC-19、PC-15、PC-02）；完整产品验收 **0/44**。下一步按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md)：当前可开始 PC-01（用已有 Bridge 产物 `-BridgePath`/`-NoAutoBuild` 可跳过本机编译）、PC-03、PC-04、PC-20（真实端点/凭据，暂缓）；不建议重跑 PC-15/PC-19/PC-02。

## 2026-12-27 · PC-02 第二次未通过（SessionId 复用）与 Host 新会话修复（电脑验证 2/20）

- 电脑端用 main `820b8115` 的自包含 Host 与 CI 运行 [51974766572](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51974766572) 的 `windows-native-evidence` Bridge（`ChineseAiAtcBridge.exe` 401,920 字节，sha256 `DFDE4AFA2CF310FE284EA7FA193F4CB14633D223E18F6746965AE75333B027D8`）复测 PC-02（Windows 10 Pro 23H2 22631.6060 x64 网吧环境；.NET 8.0.428；MSFS 1.9.37.0 地面驻停 A321；本机初始席位“地面”；证据为用户上传的 `summary(3).md`、5 张截图、`state-*.txt` 与 `initial-connect-uia.txt`）。仅执行 PC-02 复测，未重跑 PC-15/PC-19。
- 呼号修复验证通过：首次连接 `callsign="ASXGS"`、`flightSequence=1`，Host 创建 `sim:user`（SessionId `40b51bd592bd4f2887b981c173a2e649`，阶段“停机”，EventJournalCount 1，持久化 Healthy）；断开后会话行移除。
- **PC-02 第二次未通过**：重连（新 Bridge PID 26940、`flightSequence=1`）后会话行恢复但复用同一 SessionId `40b51…`，持久化变为 **Degraded / SEQUENCE_MISMATCH**；重载飞行（`SimConnect_FlightLoad` 返回 0，同 PID、seq 41/gen 3、`flightSequence` 1→2）仅清理交通会话，`sim:user` 未清理也未重建；kill 后监督器拉起新 PID 22616（seq 10/gen 1、`flightSequence` 重置 1）后仍是同一 SessionId，仍 Degraded / SEQUENCE_MISMATCH，无新的“本机呼号会话”创建日志。核心“按 `flightSequence`/进程清理或重建”验收不成立，电脑验证仍 **2/20**，完整产品验收仍 **0/44**。详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- 修复提交 `3068880`：`src/ChineseAiAtc.Host.Core/HostFlightAutomationCoordinator.cs` 的 `ObserveUserTelemetry` 删除自动 `RecoverSession`（按呼号恢复持久化会话会复用旧 SessionId 并触发 `SEQUENCE_MISMATCH`），改为始终 `Admit` 新的 `sim:user` 会话；手动 `RecoverSession` 保留为操作员显式路径。`tests/ChineseAiAtc.Host.Core.Tests/HostFlightAutomationTests.cs` 更新/新增用例：断开重连后新 SessionId、`flightSequence` 变化与 Bridge 进程变化各建新会话。本地 Host.Core **347/347**、WPF Host Release **0 警告 0 错误**。
- CI：GitHub Actions 运行 [51977473454](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51977473454)（Linux acceptance job `160706039718`、Windows acceptance job `160706039510`）均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **2/20**；完整产品验收 **0/44**。下一步：从最新 main（含 `3068880`）重新构建/发布自包含 win-x64 Host，Bridge 沿用同一 401,920 字节产物，在 Windows 复测 PC-02（重连、重载飞行、重启 Bridge 均须出现新 SessionId 且历史 Healthy）。

## 2026-12-26 · PC-02 首次未通过与 Bridge 呼号读取修复（电脑验证 2/20）

- 电脑端用 main `820b8115` 的 Host 与 CI 运行 51958916797 的 Bridge 首次执行 PC-02（Windows 10 Pro 23H2 22631.6060 x64，MSFS 2024 1.9.37.0 已载入地面驻停，Host 以自包含方式运行）；Bridge 连接/遥测/断线正常，但 raw stdout 与 Host 的 `callsign` 全为 `null`，Host 因此从未创建 `sim:user`；独立 SimConnect 客户端同一飞行读回 `ATC ID=ASXGS`、`TailNumber=ASXGS`。`flightSequence` 在同一进程为 1→2→3，重连/重启进程归 1。证据 `C:\PC-evidence\PC-02-20261226\`。PC-02 记为首次未通过，电脑验证仍 **2/20**，完整产品验收仍 **0/44**。详见 [PC_VERIFICATION.md](PC_VERIFICATION.md)。
- 修复提交 `eaf5b12`：`sdk/bridge.cpp` 将 `ATC ID` STRING32 作为可选字段并入每秒用户遥测定义（`identityInDefinition`），`telemetry()` 在 TITLE 后读取 ATC ID 并写入 `userCallsign`；保留独立的 `userIdentityDefinition/userIdentityRequest` 请求作为补充，空值不覆盖已有呼号；`resetTracks()` 不再清空呼号，仅在机型标题变化或 `FlightLoaded` 时清空；`sdk/README.md` 与 `docs/API_REFERENCE.md` 同步说明。
- 验证：本地无 MSVC，未本地编译 C++；GitHub Actions 运行 [51974766572](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51974766572)（Linux acceptance job `160697502399`、Windows acceptance job `160697502089`）均 success（Linux 全量 Core 测试；Windows acceptance 构建与测试）。Windows 原生产物 `windows-native-evidence` 来自该运行，需下载后复测 PC-02；此前 51958916797 的旧 Bridge 仍含呼号缺陷。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **2/20**；完整产品验收 **0/44**。下一步：下载 51974766572 的 `windows-native-evidence`，用其中新 `ChineseAiAtcBridge.exe` 复测 PC-02（验证 `callsign=ASXGS`、`sim:user` 创建及清理），再按 [PC_TEST_GUIDE.md](PC_TEST_GUIDE.md) 做 PC-01/PC-03/PC-04。

## 2026-12-27 · 主控制台与登录界面按 Muse 设计图重做（离线 UI）

- 用户提供 `主界面.png`、`登录.png`、`背景.webp` 并要求 UI 与图一致。`src/ChineseAiAtc.Host/MainWindow.xaml(.cs)` 重做为无边框深蓝控制台：左侧品牌/搜索/概览/五组功能入口/连接与网吧模式；右侧“管制台”状态卡（连接/当前机场/当前席位/电台/接管）、通话记录、蓝色 PTT、复诵 F9 / 转频 F10 与输入栏。原全部功能按钮（含 SessionGrid、TrafficGrid、Bridge 路径、功能页、账户、云备份、诊断等）保留在工具抽屉中，点击侧栏分组或搜索可打开，不删功能。
- `src/ChineseAiAtc.Host/AccountWindow.xaml(.cs)` 按 `登录.png` 更新：塔台背景、ATC 圆标、玻璃卡片、用户名/密码输入、绿色记住登录开关、忘记密码/立即注册入口与底部状态条；保留登录/注册/找回密码逻辑、密码占位与 DPAPI 记住登录。
- 资源：`src/ChineseAiAtc.Host/Assets/login-background.png` 使用用户提供塔台图；`src/ChineseAiAtc.Host/Assets/main-background.png` 由 `背景 (1).webp` 转 PNG 并加入 `ChineseAiAtc.Host.csproj` 的 `Resource`。窗口支持拖动、最小化、最大化/还原、关闭；侧栏支持分组切换与按钮文字搜索；空通话记录显示占位文案。
- 验证：WPF Host Release **0 警告 0 错误**；Core/Host.Core 未改动（最近 Core 1600/1600、Host.Core 357/357）；无自动化 UI 测试。提交 `2b22fbb` 已推送；GitHub Actions 运行 [52051974339](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52051974339) 的 Linux acceptance（job `160944920137`）与 Windows acceptance（job `160944920456`）均 success。。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 **0/44**。真实 Windows 界面人工验收与视觉/入口复核仍待 PC-15/PC-16；不能把离线构建通过当电脑验证通过。
## 2026-12-27 · ATC 真实化重做方案与阶段一（阶段一整体待执行；1A 基础兜底已落地，见下方最新交接）

- 用户指出既有 ATC/广播“不像真实航班”，要求重做；同时明确“不希望因为缺少任何数据导致无法正常飞行”。已确认的边界：项目原创频率/席位/程序；AI 只提候选、不绕过确定性校验；不伪造数值/位置/天气/许可；不破解、不修改第三方机模、不读取受保护内部数据。
- 保留的基础：机场目录、原创频率基础、账号、UI 框架、GlobalAudioManager 队列、记录/回放/诊断、检查单/性能框架、云备份、安全退出、安装脚本、Bridge 协议与测试设施。需要重做或大改：ATC 通话与话术、区调/扇区/沿途有序路线、机模+SimBrief+MSFS 导航计划兼容、Host 交接接线、广播/ATIS 内容与角色、可选自动推出；真实 COM/音频/TTS/STT/SimBrief 账号/云/安装/MSFS 交通仍单列电脑验证。
- 四源分离原则：①项目原创 ATC 数据（始终可用）；②MSFS 世界导航；③SimBrief OFP；④机模机载计划。以飞行员确认的当前计划为 ATC 依据；计划缺失/冲突/周期新旧/未知时不阻断，显示差异并让飞行员确认，必要时手动或雷达引导。优先用公开 MSFS/机模接口，读不到就降级；不绕过授权保护。
- 完整六个阶段：1 基础兜底与四源分离；2 ATC 话术与状态机；3 交接与 Host 接线；4 广播与 ATIS；5 可选自动推出；6 测试/文档/CI/电脑验证。
- **阶段一的执行内容（下一步，尚未开始）**：为 270 个机场建立默认席位/频率/通用区调兜底链，正常飞行不依赖 PC-01 扫描或 MSFS 映射；实现“当前飞行计划”来源展示、计划差异与飞行员确认流程，以及手动/雷达引导降级；所有缺数据路径（无 Bridge/COM/天气/SimBrief/AI/TTS/机模计划）都不中断、不伪造；补离线测试、文档并提交 main + CI。阶段一免不了改核心数据/流程，**开始前须按用户要求先给出执行顺序并等用户确认**。
- 现状：main `88b5184`，工作区干净；电脑验证 **3/20**（PC-19、PC-15、PC-02 通过）；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；完整产品验收 **0/44**。PC-01 仍为未通过（需用最新 Bridge 重新构建并复测）；PC-03/PC-04/PC-20 等待做。核心事实：现有 ATC 话术、区调路线和广播仅算骨架，用户已确认要重做，不能把“离线开发完成”当作真实航班体验通过。
- 协作约束：主开发只设一个（本助手）；Muse 只出图；GPT/外部 AI 最多审查，不直接改 main。用户要求“每次都擅自执行 等我命令啊”——每个阶段实施前先给执行顺序，得到确认再动代码。用户当前使用“创造模式”，新窗口做项目开发建议切回“标准模式”。
- 新窗口继续方式：优先右键本会话“分叉会话”（完整继承历史）；或新建标准模式会话，首句发送：`读取 docs/HANDOFF.md 最新交接，按阶段一继续；先贴执行顺序等我确认；不要重复 PC-15/PC-20。`

## 2026-12-27 · 阶段一1A 基础兜底数据与缺数据不阻断（离线 Core）

- 执行任务卡 #001：仅做阶段一 1A（基础兜底层），未做 1B（SimBrief/机模/MSFS 四源计划确认）、ATC 话术、广播、自动推出或 UI 改造；未改 WPF/Host 会话状态机、账户/安装/云/广播/检查单/性能、PC_VERIFICATION，也未做/声称 Windows/MSFS 电脑验证。
- 对应追踪项：**MOD-04/R17.04 为主**，关联 **MOD-03/R02.05** 与 **MOD-19/R03.07** 子范围；未新增清单外编号，未改任何追踪项状态（1A 不单独打勾）。
- 只读审计现状：正式频率计划已有 270 机场、267 城市/ACC、1620 逻辑席位（1350 通信组/标准席位）、1617 启用频率、2964 交接路线，校验 0 错误 0 警告。完整正式席位/频率/区调/交接链已由 `FrequencyPlanCatalog`、`FormalFrequencyRouteResolver`、`RadioHandoffSessionV2` 解析，未重造；真实缺口是缺计划/专属席位/频率/区调/交接边时没有独立于 PC-01 扫描和 MSFS 映射的项目原创通用角色/频率池、没有有序默认链、没有结构化“正式计划/基础兜底/降级”来源与问题代码，空计划/未知机场路径会阻断调用方。
- 改动文件：
  - 新增 `src/ChineseAiAtc.Core/Models/BasicFrequencyFallbackModels.cs`：`BasicFallbackResolutionStatus`（`FormalPlan`/`BasicFallback`/`Degraded`）、`BasicFallbackPoolRole`、`BasicFallbackPositionResult`、`BasicFallbackHandoffResult`、`BasicFallbackChainResult`（含 `UsedFallback`/`IsCompleteFormalChain`）。
  - 新增 `src/ChineseAiAtc.Core/Services/BasicFrequencyFallbackService.cs`：只读池 7 项 `project-authored-fictional` 角色（DEL 126.500、APRON 126.600、GND 126.700、TWR 126.800、DEP 126.900、APP 127.000、CTR 127.100 MHz，COM1/25 kHz，与正式计划 1617 个启用频率无交集）；`ResolvePosition(plan, airportRecordId, station)` 与 `ResolveOrderedChain(plan, airportRecordId, arrival=false)` 优先保留完整正式路径，仅在缺失席位/频率/区调/交接边处填充“基础兜底”或明确“降级”，返回稳定问题代码（如 `PLAN_MISSING`、`AIRPORT_NOT_FOUND`、`AIRPORT_POSITION_MISSING`、`AIRPORT_FREQUENCY_UNAVAILABLE`、`AIRPORT_CENTER_MISSING`、`HANDOFF_ROUTE_MISSING`、`HANDOFF_ENDPOINT_FALLBACK`、`UNSUPPORTED_STATION`），不抛异常、不阻断、不依赖网络/Bridge/COM/MSFS 映射/第三方机模。
  - 新增 `tests/ChineseAiAtc.Core.Tests/BasicFrequencyFallbackTests.cs` 5 项（缺失席位/频率来源标识、缺区调与交接边有序链、270 机场完整正式链不被覆盖、空计划/未知机场/不支持席位降级不崩、确定性且兜底频率不与正式频率重复）。
  - 更新 `docs/CHANGELOG.md`、`docs/API_REFERENCE.md`、`docs/TESTING.md`；未改 `data/frequency-plan.json`，未改 `docs/DEVELOPMENT_STATUS.md`（统计未变化）。
- 本地验证：Core **1605/1605**、Host.Core **357/357**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。Linux/proot 本地 vstest 需通过 LD_PRELOAD 识别 `dotnet`，未写入仓库；CI 正常通过。
- 提交：`a557ba4deeaff2b3283e9c6024b307033a710cd9`（`[windows-test] feat(core): add phase 1A basic frequency fallback`）已推送 main；GitHub Actions 运行 [52071916737](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52071916737) 的 Linux acceptance（job `161008491728`）与 Windows acceptance（job `161008491999`）均 success。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 **3/20**；完整产品验收 0/44。1A 仅为离线 Core 基础兜底，尚非完整阶段一；1B 四源飞行计划确认、Host 接线、ATC 真实化/广播/自动推出与真实 COM/MSFS 验证仍待后续确认与执行。

## 2026-12-27 · 阶段一1B 四源飞行计划确认与降级（离线 Core）

- 执行任务卡 1B：仅新增 Core 层四源飞行计划确认/降级服务及测试，不改 Host/WPF 界面或 Host 状态机，不改 ATC 引擎、账户/广播/安装/数据文件，不新增频率/席位/程序，不修改 44 模块/140 追踪项状态或统计、不改 PC_VERIFICATION；未做/未声称真实 SimBrief 网络、MSFS/COM、受保护机模读取或 Windows 实机验证。
- 新增模型 `src/ChineseAiAtc.Core/Models/FlightPlanConfirmationModels.cs`：`FlightPlanNavigationSourceKind`、`FlightPlanConfirmationStatus`（Degraded/NeedsConfirmation/Consistent/Confirmed）、`FlightPlanIssueSeverity`、`FlightPlanAtcSource`、标准化航点/快照/请求、来源快照、差异、已确认快照、ATC 绑定与结果。新增服务 `src/ChineseAiAtc.Core/Services/FlightPlanConfirmationService.cs`：公开纯函数 `Confirm(FlightPlanConfirmationRequest?)`、常量 `NavigationVerificationNote`、`DegradedGuidance`、`PendingGuidance`、`UnknownNavigationVersion`。
- 行为：SimBrief 直接复用 `SimBriefRoutePlanBuilder.Build`，不重写解析；机模 FMS/MSFS 世界导航只接调用方标准化快照，不读受保护文件/不连 SimConnect；缺源/空输入/null/缺起降机场或航路点时返回 Degraded 与人工/雷达引导说明，不抛异常不阻断；单源可形成初步结果、多源一致为 Consistent、差异逐项列出字段/双方来源与值/是否实质，只有显式选择可用来源（或单源经显式确认）才返回 ConfirmedPlan；`NavigationIdentityValidated=false`，AIRAC 不一致/未知只记 Warning，无坐标航点保持未知不补造；空机场项目编号返回 `AIRPORT_ID_MISSING`。
- ATC 绑定：调用方给出起降机场项目编号和路线 claims 时优先 `FormalFrequencyRouteResolver.Resolve`；正式数据缺席位/频率/区调/交接链、缺计划或不完整时使用 1A `BasicFrequencyFallbackService.ResolveOrderedChain` 并明确标注基础兜底/非真实频率与稳定问题代码，不冒充完整正式计划；项目 ATC 数据不生成航路点/坐标。仅离线 Core，不访问网络/Bridge/COM/MSFS。
- 新增 `tests/ChineseAiAtc.Core.Tests/FlightPlanConfirmationServiceTests.cs` 11 项，覆盖四源一致与确定性、实质差异、显式来源确认、单源初步与显式确认、全缺失/半缺失降级、AIRAC 非阻断、无坐标/异常航点、正式 ATC 链、缺席位 ATC 兜底与确定性/非真实频率、空机场编号、ATC 不造航路点。本地：Core **1616/1616**、Host.Core **357/357**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 提交 `f89d8e9c435d79866ac4c3a894657f75b3ff76af`；GitHub Actions 运行 [52097244828](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52097244828) Linux acceptance job `161089656600`、Windows acceptance job `161089656857` 均 success（全部步骤成功）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。1C Host/UI 接线、真实 .pln/.flt/FMS/机模数据解析、导航数据库身份验证与真实 COM/MSFS 验证仍待后续任务/电脑验证。

## 2026-12-27 · 阶段一1B 退回修复（离线 Core）

- 用户退回 1B 并要求只修两点，未改 UI/Host/数据/统计/PC 验证。
- 确认逻辑：`FlightPlanConfirmationService.cs` 中 `OperatorConfirmed` 确认唯一可用源现在要求 `request.SelectedSource is null`；显式选择不可用来源时保持 `NeedsConfirmation`、未确认、`ConfirmedPlan=null`、`SelectedSource=null`，保留 `SELECTED_SOURCE_UNAVAILABLE`，不再切换到其他可用来源。
- SimBrief 导航源：`EvaluateSimBrief` 缺项目机场编号时不再把 SimBrief ICAO 填入 `OriginAirportRecordId`/`DestinationAirportRecordId`；`SimBriefRoutePlanBuilder` 新增 `BuildNavigation(plan, navigationVersion)`（内部 `BuildCore(..., includeRoutePlan:false)`，默认 `Build` 行为和校验不变），仅提取航点、不构造 `RoutePlan`。SimBrief 快照仍可作为导航源，缺编号时 `BuildRoutePlanForAtc` 返回 null，AtcBinding 为 `Degraded` + `AIRPORT_ID_MISSING` + 无 `FormalRoute`/兜底席位。
- 新增 3 项测试：显式不可用来源 + `OperatorConfirmed` 组合保持未确认并保留问题码；缺项目机场编号（全缺/单缺）SimBrief 仍可用但 ATC 绑定降级；`BuildNavigation` 返回航点且 `Plan == null`。本地 Core **1619/1619**（服务 13/13、构建器 8/8）、Host.Core **357/357**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 代码提交 `ec7760ba313753816316dc623094377685fa6397`；GitHub Actions 运行 [52107494545](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52107494545) Linux acceptance job `161122569959`、Windows acceptance job `161122570238` 均 success（全部步骤成功）。文档 `[skip ci]` 提交后不改变统计：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。1C 与真实数据/COM/MSFS 验证仍未做。


## 2026-12-27 · 阶段一1C 飞行计划确认 Host 离线接线

- 执行任务卡 1C：把 1B 的“飞行计划确认”接到 Host 工作区与 WPF 界面（离线）。不改 ATC 引擎/AtcSessionManager/Host 会话状态机、无线电/COM 面板、广播、账户、安装、云备份、数据文件/airport-catalog/frequency-plan/mapping；不做 PC-01 映射；不改 44 模块/140 追踪项状态与统计，不改 PC_VERIFICATION，不声称 Windows/MSFS 电脑验证通过。
- 新增 `src/ChineseAiAtc.Host.Core/HostFlightPlanConfirmationWorkspace.cs`：输入（`HostFlightPlanConfirmationInput`：当前活动 SimBrief 计划由调用方传入、可选 FMS/MSFS 标准化快照、起降机场项目编号、频率计划、路线声明、会话/机模键）；包装 1B `FlightPlanConfirmationService.Confirm`，暴露 `Result`、`PreviewAtcBinding`、`ConfirmedAtcBinding`、`ConfirmedPlan`、`IsConfirmed`、`HasConfirmedAtcChain`、`HasSession`、`HasSimBriefPlan`、`HasAcceptedSimBriefPlan`、`SelectedSource`、`IsSelectedSourceAvailable`、`HasSelectedSourceUnavailable`、`CanConfirmSelectedSource`、`Notice`；提供 `Refresh`、`UpdateInput`、`SelectSource`、`ConfirmSelectedSource`、`LoadAirports`。换计划/换机场/刷新/会话变化清空已确认状态；选择和确认为两步；显式不可用来源保持未确认、不切换来源并保留 `SELECTED_SOURCE_UNAVAILABLE`；未确认时 `Result.AtcBinding` 为安全降级占位，不提供可当正式计划的 ATC 链路，原始诊断只在 `PreviewAtcBinding`；结果仅内存保存，关闭窗口不保留。
- 新增 `src/ChineseAiAtc.Host/FlightPlanConfirmationWindow.xaml(.cs)`：顶部显示当前会话/机模键、SimBrief 是否存在/已接受、频率计划缺失降级提示；起降机场从项目机场目录/频率计划显式选择“项目编号 + 名称”，允许不选并按降级显示，绝不按 ICAO 猜项目编号；三张来源卡（SimBrief、机模 FMS、MSFS 世界导航）显示状态、缺失字段、问题码、AIRAC 周期、来源披露，真实界面 FMS/MSFS 未提供显示“适配器未接入/未提供”，不伪造；差异列表显示字段、双方来源/值、是否实质；状态区显示待确认/多源一致但待确认/已确认/降级与“缺数据不阻断、需要人工或雷达引导”说明；按钮刷新、选择来源、确认所选来源，按可用性与选择状态启用；所选来源不可用时不回退并提示；确认前隐藏 ATC 链路，确认后显示已确认计划摘要与 ATC 链路并明确标注“正式计划”或“基础兜底（非完整正式计划、非真实频率）”或降级；刷新/选择/确认不写文件、不联网、不改 Host 会话状态，永不触发 COM/无线电/交接/ATC 动作。
- 接入 `MainWindow`：在“航线与计划”工具组新增“飞行计划确认...”入口，使用当前选中会话的 `aircraftKey`，通过 `HostSessionWorkspace.GetActiveFlightPlan(aircraftKey)?.Plan` 获取已接受计划传入窗口；频率计划沿用 `HostCoverageWorkspace.DefaultDataDirectory` 下的 `frequency-plan.json`，读不到/损坏传 null 并显示降级而不崩溃；机场目录沿用 `HostCoverageWorkspace` 默认数据目录；未选择会话也可打开并显示降级。
- 新增 `tests/ChineseAiAtc.Host.Core.Tests/HostFlightPlanConfirmationWorkspaceTests.cs` 7 项，覆盖：无会话/无计划 Degraded 不抛且未确认不暴露 ATC 链路；仅已接受 SimBrief 时待确认；未选项目机场编号时 `AIRPORT_ID_MISSING`/Degraded，选起降项目编号并确认后基础兜底并标非真实频率；SimBrief+FMS 实质差异、选 FMS 只确认 FMS、换机场/刷新/换输入回到未确认；显式选择不可用 FMS 保持未确认、不切换来源、保留 `SELECTED_SOURCE_UNAVAILABLE`；频率计划缺失时确认后 ATC 绑定 Degraded 不崩；`LoadAirports` 加载 270 条项目机场且编号非 ICAO。未做 UI 截图验证。
- 本地验证：定向 7/7；Host.Core 全量 **364/364**（由 357+7）；Core 全量 **1619/1619**；Python `tests/test_review_bridge_report.py` **11/11**；WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 代码提交 `da2c42175fd2fa54e7dfe8cfe5d0460cbdf344f3`（`[windows-test] 阶段一1C：新增离线飞行计划确认工作区与窗口`）；GitHub Actions 运行 [52109578723](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52109578723)：Windows acceptance 作业 `161129198088` 与 Linux acceptance 作业 `161129198383` 均 **success**（运行 conclusion `success`）。文档 `[skip ci]` 提交后不改变统计：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。
- 仍未解决/待后续：真实 `.pln/.flt/FMS` 与受保护机模数据解析、FMS/MSFS 世界导航适配器接入、导航数据库身份验证、真实 COM/MSFS 与 PC-15/PC-16 界面人工/视觉验收；本次 1C 仅为离线界面/工作区接线，不把离线构建或测试通过当作电脑验证通过。

## 2026-12-27 · 阶段一2A-2 区调多扇区结构与相邻关系

- 执行任务卡 2A-2：在 main（基线 `66d5a75`）上扩展区调多扇区结构与相邻/交接关系；未导入真实频率或真实空域几何，未改 ATC 引擎、Host 会话状态机、账户/安装/云/广播/COM/MSFS/网络，未改 UI 布局/行为（Host 仅 `RoutePreviewWindow.xaml`/`.xaml.cs` 静态版本文字 0.5.0→0.6.0），未改 44 模块/140 追踪项统计或 PC_VERIFICATION。
- `tools/generate_national_frequency_plan.py`：7 个区域枢纽城市各 4 个 ACC 扇区、其余 260 个城市/服务区各 2 个，共 548 个；主扇区 `ACC-{cityId}` 保留 2A-1 ID/名称/频率（兰州 `CN-CITY-0043` 主扇区仍 130.000 MHz），新增扇区 `-S2`/`-S3`/`-S4` 名称非空可区分；按既有城市邻接（枢纽—辐射 + 七枢纽环）生成同城两两相邻、相邻城市扇区完全二部图、对称/无自环/无重复的 `adjacentSectorIds`，`handoffTargetSectorIds` 覆盖全部相邻扇区，每个有向相邻对生成新的 handed route，旧 2964 条路线及 ID/语义全部保留。新增 ACC 频率使用固定种子确定性分配（COM1、25 kHz、130.000–136.975 MHz），同城与相邻扇区不重复、非相邻可复用；主扇区 267 频点全局唯一且保持 2A-1 不变；保留 121.500/122.800/123.450 与 1A 兜底 7 频点不分配。`planVersion=0.6.0`、`updatedAt=2026-12-27T12:00:00Z` 固定，两次生成字节一致，SHA-256 `fd1cc38a9b7fd27ee9ff12306456429c9fb8e6b3b0ed15d7fe0ce9379c7ecc45`；`.gitattributes` 固定 `data/frequency-plan.json` 为 LF。
- `data/frequency-plan.json`：548 ACC 扇区、267 城市、270 机场、1620 逻辑席位、1350 机场通信组、1898 个启用通信频率（1350 机场通信组 + 548 ACC；含 270 个 APRON 共频逻辑行则 2168 个启用逻辑频率行）、7418 条交接路线（2430 机场/终端 + 4988 ACC；原 2964 全部保留）；全国不同频道值 668，ACC 不同频道值 273。全部为项目原创虚构频率，不对应真实频率/空域/电台。
- Core：`FrequencyPlanValidator` 新增 schema v2 多扇区校验（主扇区存在/启用/频率有效、扇区 ID 归属/不重复、相邻对称/禁止自环/重复、同城互邻、handoff target 必须相邻且有对应有向 route、同城/相邻频点不重复、主扇区频点全局唯一）；`FormalFrequencyRouteResolver` 版本 0.6.0；`FlightPlanAccRouteResolver.Resolve(..., sectorClaims)` 支持可选逐段扇区声明，未声明时多扇区城市确定性采用主扇区并标注 `UsedDefaultPrimarySector`/“默认主扇区，未确定具体扇区”，显式声明校验存在/启用/频率有效/属于该航段城市，主扇区或声明不可用时 fail-closed 不自动换扇区；`InitialStationAssignmentService`、`BasicFrequencyFallbackService` 的 Center 角色同样只以主扇区作为城市级默认并明确标注，主扇区不可用时保留不阻断兜底/错误；相关覆盖与诊断测试同步 0.6.0/548/1898/7418。
- 测试：Core 全量 **1633/1633**、Host.Core **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图或 PC 验证。
- 代码提交 `b9ca2bba4ec2a81fa033746f8447db0af77175ed`（前序提交 `33d2d28` 在 Windows CI 因 `frequency-plan.json` 被 CRLF 检出导致哈希测试失败，本提交追加 `.gitattributes` 后修复）；GitHub Actions 运行 [52119014887](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52119014887)：Windows acceptance 作业 `161159296186` 与 Linux acceptance 作业 `161159296489` 均 **success**（运行 conclusion `success`）。
- 统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。仍未解决/待后续：基于真实空域几何/航路点的具体扇区自动判定、真实频率以外的 MSFS/导航/COM 适配、实际航线逐段自动覆盖、UI/PC 实机验收；等待主控审查。

## 2026-12-27 · 阶段一2A-1 全国频率分角色重编（去顺序化）

- 执行任务卡 2A-1：重编全国原创频率；主控补充允许 `FormalFrequencyRouteResolver.cs` 仅同步 `FormalPlanVersion` 0.4.0→0.5.0 及版本注释/错误文案（解析逻辑不变）、Host `RoutePreviewWindow.xaml`/`.xaml.cs`/`README.md` 仅同步静态版本文字、当前生效文档版本同步，并把 1A 兜底 7 个频点显式列入生成器不分配清单。未改统计、PC_VERIFICATION、44/140 状态；未改范围外 Core/Host 逻辑；未接真实频率/COM/MSFS/网络；未做 2A-2 扇区结构与相邻关系。
- `tools/generate_national_frequency_plan.py`：固定种子 `20261227` + 角色/地区 SHA-256 派生洗牌；按项目 ID 排序后分角色频段分配（TWR 118.000–119.475、GND/APRON 119.500–120.975、DEL 121.000–122.475、DEP 122.500–123.975、APP 124.000–129.975、ACC 130.000–136.975 MHz）；ACC 必须使用 130.000 MHz，其余信道洗牌选取后与 130.000 组成集合整体洗牌，再与洗牌后的城市/服务区 ID 配对（当前 130.000 分给兰州 CN-CITY-0043，非排序首个）；显式保留 121.500/122.800/123.450 与 1A 兜底 126.500/126.600/126.700/126.800/126.900/127.000/127.100 MHz。`planVersion=0.5.0`、`updatedAt=2026-12-27T12:00:00Z` 固定，连续两次生成 `data/frequency-plan.json` 字节一致（SHA-256 `b78cf59235e761f924d136b8cc83013b2bf2229b49938e5abb11828d02c5a630`）；结构/计数保持 7 地区/267 城市/270 机场/1620 逻辑席位/1350 通信组/267 ACC/2964 路线。
- `data/frequency-plan.json`：重编 1617 个启用频率；角色唯一值 TWR 60、GND 60、APRON 60、DEL 59、DEP 58、APP 158、ACC 267，全国不同分配值 662；各模拟大区启用值唯一（DB 168、HB 221、HD 311、XB 144、XJ 168、XN 341、ZN 264）；10 个保留/兜底频点 0 使用。全部为项目原创虚构频率，不对应真实空域/电台。
- 测试：`NationalAirportFrequencyPlanTests` 新增 3 项（结构/计数保持、角色频段与保留频点未分配、ACC 按 ID 非递增）；同步版本 0.5.0 断言与重编后的路线/预览频点。Core **1622/1622**（+3）、Host.Core **364/364**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。
- 代码提交 `56189558aca5c478abc7592680a03668edc59555`（`[windows-test] 阶段一2A-1：全国频率分角色重编（区域唯一、去顺序化）`）；GitHub Actions 运行 [52113250538](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52113250538)：Windows acceptance 作业 `161140885860` 与 Linux acceptance 作业 `161140886078` 均 **success**；文档 `[skip ci]` 提交后统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。
- 仍未解决/待后续：2A-2 扇区结构与相邻关系、实际航线责任区自动解析、真实频率以外的模拟器/导航/COM/MSFS 适配与 PC 验证仍待后续；本次只重编并确定性生成项目原创模拟频率，不导入真实频率。

<a id="atc-airspace-v1"></a>
## 2026-12-27 · 阶段二2-1 真实管制区划与航线链数据层（离线 Core）

- 执行任务卡 2-1：建立现实 ATC 管制单位/内部扇区/航线链数据模型与解析器，仅覆盖 `CN-APT-0017`（北京首都 ZBAA）→`CN-APT-0074`（上海虹桥 ZSSS）与 `CN-APT-0033`（广州白云 ZGGG）→`CN-APT-0035`（长沙黄花 ZGHA）两条样板航线；未改 ATC 引擎/话术、Host/UI/会话状态机、`data/frequency-plan.json` 或 2A-2 模型/生成器、账户/广播/安装/统计、44 模块/140 追踪项状态与统计、PC_VERIFICATION；未导入真实频率、未做 PC 验证。
- 新增 `data/real-atc-airspace.json`（schemaVersion 1、planVersion 0.1.0、origin `project-authored-fictional`）：22 个单位/管理单位（3 地区空管局 + 19 管制单位）、21 个内部移交段、21 个项目自有频点（25 kHz，来自 frequency-plan 未占用信道并避开保留频点）、2 条路线；北京航线 10 段，广州→长沙航线 11 段，广州区调/长沙区调各以两个内部段+不同频点实现多段移交，对外显示真实单位名。官方区调扇区编号/边界未核实不编造；数据内 `unverifiedItems` 记录官方扇区、真实 AIP 频率、席位合并细则、程序/高度/雷达引导、其余机场/航线未覆盖。
- 新增 `AtcAirspaceModels`、`RealAtcAirspaceJson`、`RealAtcAirspaceValidator`、`RealAtcRouteResolver`：校验重复 ID、真实名称/公开来源链接、非法父级、城市级 ACC 冒充（`CITY_ACC_IMPERSONATION`）、频率范围/25 kHz/唯一/保留/项目来源/与 2A-2 现有频率冲突（`FREQUENCY_CONFLICTS_WITH_2A2_PLAN`）、段/航线引用、空链/自环/重复、项目机场 ID；解析器输入起降项目机场 ID 返回有序链或 `Unavailable`+`ROUTE_NOT_VERIFIED`（不可用/待核实）+ 空计划/非法计划/ICAO 明确问题码，不编造、不抛异常、不依赖 PC-01/网络/Bridge/COM/MSFS/第三方机模，结果确定。2A-2 的城市级 ACC 保留不删并在文档/数据注释中明确为项目服务区网络，不是现实区调，不得作为本层现实管制链来源。
- 新增 `tests/ChineseAiAtc.Core.Tests/RealAtcAirspaceTests.cs` 9 项（两条航线顺序、区调多段移交、未知航线不编造、ICAO 拒绝、缺失/非法计划不崩溃、频率冲突检测、非法数据/重复 ID/空链拒绝、确定性）；测试项目复制新数据。本地验证：Core **1642/1642**、Host.Core **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图/PC 验证。
- 新增 `docs/ATC_AIRSPACE.md`（层级、数据格式、各公开来源链接、解析规则、与 2A-2 的关系、未核实项清单）；同步 `docs/API_REFERENCE.md`、`docs/TESTING.md`、`docs/CHANGELOG.md`、`docs/DEVELOPMENT_STATUS.md`。代码提交 `7cb71ae9209f79b370832f3fbe31e4c57d68fc04`（`[windows-test] 阶段二2-1：新增真实管制区划与航线链数据层`）；GitHub Actions 运行 [52127075405](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52127075405)：Linux acceptance 作业 `161184993737` 与 Windows acceptance 作业 `161184994097` 均 **success**（运行 conclusion `success`）。文档 `[skip ci]` 提交不改变统计。
- 未解决/遗留风险：公开来源链接和席位合并/开放时间细则仍需持续人工复核；官方区调扇区编号/边界、真实 AIP 频率、进离场程序/高度/雷达引导不提供；其余机场/航线未覆盖时明确返回不可用；本层仅为离线数据/解析，未接 ATC 话术/Host 会话/UI/COM/MSFS/网络，也未做任何 PC 验证。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。收到主控审查结论前不继续做 2-2。

<a id="atc-phraseology-v1"></a>
## 2026-12-27 · 阶段二2-2 现实 ATC 话术模板层（离线 Core）

- 执行任务卡 2-2：新增 Core 离线确定性中文 ATC 话术模型/服务、与 2-1 现实管制单位链的交接联动与测试；保留旧 `AtcResponseEngine.Generate` 与旧 `AtcResponse` 字段兼容。未改 Host/UI/`AtcSession`/会话状态机、账户/广播/安装/统计或 PC_VERIFICATION；未改 `data/frequency-plan.json`、`data/real-atc-airspace.json` 或 2A-2 数据/模型/生成器；未导入真实频率，未做 2-3，未做/未声称 PC 验证。
- 新增 `src/ChineseAiAtc.Core/Models/AtcPhraseologyModels.cs`：`AtcPhraseologyTemplateRequest`（现有 `AtcRequest`、可选 `ClearanceContext`、`RouteResolution`、`CurrentSegmentIndex`、`ReadbackCase`、显式 `Scenario`）、`AtcPhraseologyResult`（有序 `Lines`/`Text`、`ExpectedReadbacks`、`Issues`、当前/下一管制单位与频率、`RequiresOperationalValidation`、`SafetyNote`、`ReportedValues` 与 `AuthorizedValues`）、结构化安全说明及 `AtcPhraseologyIssueCodes`。只有 `ClearanceValidationStatus.ValidatedForControllerReview` 可作为授权；`Reported*` 仅复述/提示，`UsesReportedValuesAsAuthorization` 恒为 false。
- 新增 `src/ChineseAiAtc.Core/Services/AtcPhraseologyTemplateService.cs`：`Generate(AtcPhraseologyTemplateRequest?)` 纯离线确定性生成，覆盖放行申请/许可（目的地、航路或离场程序、初始高度、应答机）、推出/滑行申请与指令（滑行路线/等待点/跑道）、进跑道等待/起飞、离场爬升/航向/频率移交、区调上升/下降/直飞/航向/速度/频率移交、进近引导/着陆、复飞/取消许可、复诵错误纠正（复用 `ReadbackCorrectionBuilder`）及信息类场景。缺字段/空上下文/未验证或拒绝上下文/未知航线/无下一段返回“数据不完整/待核实/保持/待人工接管”并带稳定问题码，不猜测数值、不编造下一单位、不抛异常；对外 Lines/Text 不含“城市级 ACC/项目模拟/模拟频率/这不是许可”，来源与安全说明只放 `SafetyNote`/结构化字段。
- 2-1 联动：不硬编码单位名或频率；调用方以从 `data/frequency-plan.json` 加载的 `FrequencyPlan` 调用 `RealAtcRouteResolver.Resolve`，把 `RealAtcRouteResolution` 与 `CurrentSegmentIndex` 传入。`Available` 且 `Issues` 为空时使用当前段/下一段真实显示名与频率；下一段存在时追加“联系{单位}，频率{频率}”移交行与 `NextController`/`NextFrequency` 复诵项；解析不可用、`Issues` 非空、无下一段或索引/交接链异常时不生成联系下一单位话术，降级为待人工接管。两条样板航线（北京首都→上海虹桥 10 段、广州白云→长沙黄花 11 段含区调多段内部移交）可由数据驱动生成黄金话术。
- `AtcResponseEngine.GeneratePhraseology(AtcPhraseologyTemplateRequest?)` 提供新入口；旧 `Generate` 行为与旧意图测试全部通过。新增 `docs/ATC_PHRASEOLOGY.md`（模板范围、缺数据降级规则、2-1 联动、限制），同步 `docs/API_REFERENCE.md`、`docs/TESTING.md`、`docs/CHANGELOG.md`、`docs/DEVELOPMENT_STATUS.md`。
- 新增 `tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs` **14 项**：两条黄金链路、区调多段移交、数据驱动单位名/频率、各类模板、缺字段/空上下文/未授权/未知航线/无下一段不伪造、复诵纠错、禁播文本、确定性；定向 **14/14**；Core 全量 **1656/1656**、Host.Core **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图或 PC 验证。
- 代码提交 `021add21e1fac4a760a6002d0bc41b09176261c0`（`[windows-test] 阶段二2-2：新增现实 ATC 话术模板层`）；GitHub Actions 运行 [52134079584](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52134079584)：Windows acceptance 作业 `161207503655`、Linux acceptance 作业 `161207503826` 均 **success**（运行 conclusion `success`）。
- 未解决/遗留风险：模板仅覆盖本项目定义的离线场景，不是完整民航/ICAO 话术库；程序/高度/雷达引导细节、真实许可判定、导航数据库校验、真实天气与 AI 候选仍不在本层；2-1 仅覆盖两条样板航线，其余航线仍明确不可用/待人工接管；未接 Host/UI/COM/MSFS/TTS/STT/网络，未做 PC 验证。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。完成即停，等待主控审查，不开始 2-3。

<a id="atc-phraseology-handoff-fix"></a>
## 2026-12-27 · 阶段二2-2 主控审查修复（离线 Core）

- 按主控审查意见修复 2-2：话术指令与移交解耦。`AtcPhraseologyModels.cs` 新增独立 `AtcPhraseologyScenario.Handoff`、`AtcPhraseologyHandoffCondition`（`Immediate`/`AfterTakeoff`/`AfterLanding`/`AfterEstablished`/`AfterGoAround`），`AtcPhraseologyTemplateRequest.HandoffCondition` 与 `AtcPhraseologyResult.IsNaturalRouteEndpoint`/`HandoffCondition` 为可选/结构化字段；旧 `AtcResponseEngine.Generate` 兼容不变。
- `AtcPhraseologyTemplateService.cs`：移除所有指令分支无条件追加移交，所有指令场景只输出自身话术（进跑道等待、穿越跑道、取消许可、推出缺滑行数据、普通区调指令、落地许可、复飞报告、离场等均不自动“联系下一单位”）；`Handoff` 场景单独生成移交，按 `ClearanceContext.Scenario`（起飞/落地/进近/复飞强制对应条件前缀，不允许立即联系绕过）或显式 `HandoffCondition`、当前/下一单位类型推断时机。最后一段未声明移交识别为自然终点，指令与移交场景均提示“最后管制段，无后续移交”，不报 `NEXT_SEGMENT_UNAVAILABLE`、不要求人工接管；声明移交但缺下一段/交接链不一致/解析不可用/索引异常才降级并报 `HANDOFF_CHAIN_MISMATCH`/`NEXT_SEGMENT_UNAVAILABLE`/路由问题。
- 更新 `tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs` 至 **17 项**：黄金链路逐段分别校验指令（无自动移交）与显式 `Handoff`（条件移交）；新增自然终点、声明移交但缺下一段、非移交指令（进跑道等待/穿越跑道/推出缺滑行/区调/落地/复飞/取消许可）、起飞后/落地后/建立后/复飞后条件移交及起飞上下文不能立即联系的回归覆盖。
- 本地验证：定向 **17/17**；Core 全量 **1659/1659**、Host.Core **364/364**、Python `tests/test_review_bridge_report.py` **11/11**、WPF Host Release `dotnet build src/ChineseAiAtc.Host/ChineseAiAtc.Host.csproj -c Release --no-restore -m:1` **0 警告 0 错误**（Core 测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。未做 UI 截图或 PC 验证。
- 代码提交 `d103a7ea5271384671a0fab12f4410120aacb492`（`[windows-test] 阶段二2-2：解耦话术移交并修复自然终点`）；GitHub Actions 运行 [52137908090](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52137908090)：Linux acceptance 作业 `161219768977`、Windows acceptance 作业 `161219769245` 均 **success**（运行 conclusion `success`）。
- 同步 `docs/ATC_PHRASEOLOGY.md`、`docs/API_REFERENCE.md`、`docs/TESTING.md`、`docs/CHANGELOG.md`、`docs/DEVELOPMENT_STATUS.md`；未改 `data/frequency-plan.json`、`data/real-atc-airspace.json` 或 2A-2 模型/生成器、Host/UI/`AtcSession`/状态机/账户/广播/安装/统计与 PC_VERIFICATION；未做 2-3、未接 COM/MSFS/语音/网络/PC 验证。统计不变：44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️72/🔄66/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。修复完成后等待主控复审。

<a id="review-round-1"></a>
## 2026-12-28 · 2-2 复审修复第 1 轮（当时未验收，最终结果见最新交接）

- 用户已撤销旧执行窗口的只读/逐项确认限制，授权 main 单分支自行修复、提交、核对 CI。先关闭 2-2 与第一批核心安全缺陷，再顺序处理第 2–5 批。2-3 保持暂停。无真实频率、无新增需求编号、无实机状态变更。
- 基线 `c9c3c4267adc7ff5578c561e3ecbd736171e0b09`；代码 [e12c7ce](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e12c7ce59d35ade345a475c917dc2c8954e938d3)，文件 `src/ChineseAiAtc.Core/Services/AtcPhraseologyTemplateService.cs`、`tests/ChineseAiAtc.Core.Tests/AtcPhraseologyTemplateTests.cs`。
- 已提交：拒绝场景不匹配/非空失败项的上下文（P0-01 部分）；已提供但失效的路线前置阻断、明确索引、推出不附带滑行、正确的黄金路线目的地及当前发送单位、固定安全降级称呼、项目频率来源标记与网格检查、取消许可不要求空中保持位置、空区调指令拒绝、高度方向与目标校验、未实际授权时不返回 AuthorizedValues。
- 新增 6 项回归测试（共 23 项话术模板测试）；本环境无 .NET SDK、无法直接 clone，未运行本地定向/全量测试。GitHub Actions [52165736244](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52165736244) 已触发，记录时 Linux/Windows 尚在运行，不能报通过。不得以旧提交 CI 替代本轮验收。
- 未解决：P0-01 完整授权来源、会话/提案/字段/时效绑定（安全审核仅允许交管制员复核，不等于已签发许可）；P0-02 独立 Handoff 仍需消费已核验且未撤销的交接授权，校验复诵/飞行阶段/接管/确切链路；P1-09 来源标签不等于可信解析结果，仍须绑定经过正式频率计划核验的解析结果；其余 2-2 P2 逐项核验仍待完成。旧模块 B1-P1-02/03/04/05/06/08/10 与对应 P2 未修，第 2–5 批未开始。不能关闭 2-2 或启动 2-3。
- R01.04 从 ☑️ 改回 🔄：基线及代码提交中的 `AtcSession.cs:100–109` 呼号变化仅清理活动计划，未撤销旧待复诵、播报、交接授权；`642–686` 待复诵设置未与当前身份绑定。这是离线缺陷，不是 PC 验证结果变更。当前 44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️71/🔄67/⚠️1/☐1；电脑验证 3/20（保持原记录），完整产品验收 0/44。

<a id="latest"></a>
## 2026-12-28 · 2-2 复审修复第 2 轮（Core 安全边界，待最新 CI）

- 基线 `b06c5850626527ead90d22cb9e59dfc5d21d20ef`；只用 main。第 1 轮 `e12c7ce` 的 [CI #76](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52165736244) Linux/Windows 最终均通过；Linux Core 1665、Host.Core 364、Python 11 全部通过。
- [17d9ebe](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17d9ebe94e283f20427a4c6a7f0c144fa34df3a5)：`RealAtcRouteResolver.cs`、`AtcPhraseologyTemplateService.cs`、`RadioHandoffSessionV2.cs`、Core csproj、`AtcPhraseologyTemplateTests.cs`、`RadioWriteCoordinatorV2Tests.cs`、Windows CI 脚本。P1-09 原始解析对象绑定已实现：正式频率计划完整校验、只读段、身份级验证证据，with 副本/构造对象/不带频率计划的解析不得用于公开播报；V2 进一步校验频率计划版本、航线/段索引、源目标段 ID/席位/频率/间隔。P0-02：公开独立 Handoff 无权发出移交；V2 当前 pending 的授权在共享锁内核验身份、阶段、复诵/播报、转频授权、control epoch，忽略调用方的时机/许可声明；控制撤销或不同路线不能生成移交。自然终点保留信息提示。新增 4 项测试。 [CI #77](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52167477217) Linux/Windows 均 success；Linux Core 1669/1669、Host.Core 364/364、Python 11/11；Windows 定向组通过，WPF 构建 0 警告 0 错误。
- [5f7d2ba](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5f7d2ba806b71da2e41b8a184a095db725602393)：`AtcPhraseologyModels.cs`、`AtcPhraseologyTemplateService.cs`、`AtcSession.cs`、`OperationalClearanceGate.cs`、`AtcSessionClearanceReviewTests.cs`、`AtcPhraseologyTemplateTests.cs`。P0-01：`GenerateApprovedPhraseologyAsync` 仅在既有运行审核（推出/滑行/起飞/着陆）通过后由构造注入的可信 `IAtcPhraseologyClearanceAuthority` 消费独立审批，严格绑定会话、提案、机场、当前席位/阶段、跑道/地面路线 ID、完整话术字段、证据 ID/时效、计划版本、事件代次与身份变更；无权威审批、拒绝、过期、复用、上下文变化均降级。推出版授权不携带滑行许可；测试内部格式预览不再标记为已授权。新增 4 项测试。[CI #78](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52168139031) Linux 已通过 Core 1673/1673、Host.Core 364/364、Python 11/11；Windows 后续核验通过。
- [4a8e050](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/4a8e050fe17236d92f71f59ff78940dd871341d7)：`AtcSession.cs`、`AtcSessionClearanceReviewTests.cs`。同一审批编号不可换提案重复消费；拒绝没有解析对象的段索引；按已核实链的席位首/末出现位置定位起降席位，不硬编码下标。新增 1 项测试。[CI #79](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52168404166) Linux 原始日志确认 checkout 4a8e050，Core 1674/1674、Host.Core 364/364、Python 11/11 全部通过，Windows 尚未结束。
- 验收边界：新增 9 项测试，全部话术格式夹具和正式入口的授权回归分开。实际 Host 必须串行化会话操作并提供可信管制审批来源，当前未接入该生产来源；运行安全门未覆盖的场景仍只可安全降级，不能声称完整许可签发可用。V2 移交授权属于离线状态机，真实 Host 接管、COM/TTS/MSFS 链尚未验收；原始频率目录的信任仍由可信调用方负责，不声称来源签名。无本地 .NET SDK，未执行本地定向或全量测试；按实际 CI 核验。2-2 暂不能关闭，2-3 暂停。旧模块 B1-P1-02/03/04/05/06/08/10 和相应 P2、第 2–5 批尚未执行。
- 额外发现（第 5 批文档真实性待处理）：`docs/TESTING.md` 原始 blob `e4d23f1d87a00032b9ba0d10e97535a2047b24be`，字节数 222036 与仓库一致，文件第 1 行已含 `Warning: truncated output`，第 1060 行含 `11136 tokens truncated`，这是已存储的文本截断而非本轮读取显示限制。保留原文件作为证据，待第 5 批从 Git 历史恢复缺失记录并逐条核实，不猜补历史测试。
- 状态：R01.04 维持 🔄；44 模块 ☑️17/🔄26/⚠️1/☐0；140 追踪项 ☑️71/🔄67/⚠️1/☐1；电脑验证 3/20；完整产品验收 0/44。没有新增需求编号、真实频率、第三方代码、PC 结果或分支。


<a id="latest-ci-79"></a>
## 2026-12-28 · CI #79 完成记录

上一轮代码提交 `4a8e050` 的 GitHub Actions [#79](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52168404166) 已完成，Linux 与 Windows 两个作业均为 success。

- Linux：Core 1674/1674、Host.Core 364/364、Python 11/11。
- Windows：WPF Host 构建 0 警告、0 错误，Core 定向回归通过，官方 MSFS 2024 SDK Bridge 编译/链接成功，并生成自包含 Bridge Monitor 包。
- 证据明确写出 `LIVE_MSFS_VALIDATION=NOT_RUN`。这次结果证明 CI、官方 SDK 编译和离线打包链路通过，不等于真实 MSFS 2024 会话验证。
- 2-2 仍未关闭，2-3 继续暂停。生产审批源、真实 Host 接入、COM/语音链和 MSFS 实机验证仍未完成。

<a id="r0104-identity-invalidation"></a>
## 2026-12-28 · R01.04 身份变化撤销旧状态

本轮继续 2-2 安全复审中的 R01.04 缺口修复。`AtcSession.UpdateAircraft` 发现呼号变化后，立即清除旧飞行计划、待复诵指令、活动复诵播报、待交接和转频授权。旧播报会写入取消事件，旧待复诵会写入 `ReadbackInstructionCancelled`，旧交接会写入 `CancelledByIdentityChange`。相同呼号更新不会清理状态。

- 代码范围：`AtcSession.cs`、`AtcEnums.cs`、`AtcSessionEvent.cs`。
- 测试范围：`AtcSessionIdentityInvalidationTests` 3 项。
- Windows acceptance 已加入该测试类，Linux acceptance 继续跑全量 Core。
- 验收边界：这是离线 Core 会话安全修复，不包含 Bridge 自动身份发现、Host 生命周期接线或真实 MSFS 2024 验证。
- 本轮未关闭 R01.04、2-2 或启动 2-3。
