Warning: truncated output (original token count: 159184)
Total output lines: 4659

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

🔄 按 [ROUTE-COV-01 第 4 节](ROUTE_COVERAGE_DESIGN.md#4-分开计数不把图可达当完成) 增加已声明航线逐条核对和分类统计。能单列缺配、冲突、重复或无效项，不能通过删除待配航线来缩小同批次分母。大兴至济南的三条既有离线样本用于回归；没有新增正式航线、频率、输入格式或运行时功能。MOD-04 未打勾，实机仍为 0/270。后续依正式清单补齐并审核模拟交接路线，再验证实机。

## 2026-12-16 · R02.07 第二批模拟交接路线

🔄 [第二批样本](../data/simulation-pilot-02/README.md) 编排北京大兴至长沙黄花的两套模拟区调走法及独立返程，3 条路线、16 个区调航段、15 次不同的有向交接关系。沿用两批共有席位及频道，新席位仅用项目原创模拟频道；正式主表未改。只验证 ARCH-202 草案中的方向衔接和离线样本覆盖，不代表真实航迹、沿途行政城市清单、MSFS 机场已映射或实机管制可用。MOD-04 不打勾，机场实机验收仍 0/270。后续按清单继续审核交接路线与实机相容性，不增设清单外接口。

## 2026-12-16 · R02.07 同一区调下不同机场

🔄 [第三批离线样本](../data/simulation-pilot-03/README.md) 用北京大兴与北京首都的双向计划核对：两条路线共享北京区调，但保持各机场独立离场、进近和原创模拟频道。只换机场或任一末端席位不匹配审核路线；撤掉首都进近交接仅阻断该方向，不影响大兴进近。仅验证既有离线工具与合成数据，不改 Core、生产频率或实机验收门槛。MOD-04 未打勾，机场实机仍 0/270。

## 2026-12-16 · R02.07 首批正式待验登记

🔄 [正式待验批 B01](R02_07_ACCEPTANCE_BATCH_01.md) 固定 8 项测试请求、4 座候选机场。当前 0/8 请求形成已审核航线版本、0/8 实机通过，全部请求仍保留。三批离线样本只作回归；不替代 MSFS 2024 设施、实际计划与导航版本、逐段区调和原创频道审批。下一步按 AIRMAP-001 现有流程先核验大兴和济南设施，随后从首项请求形成可核对的真实模拟器计划证据。全国实机保持 0/270，不给 MOD-04 或 R02.07 打勾。


## 2026-12-16 · ARCH-204 评审细化交接

本轮从 main 基线 c2a4c381 继续，完成 ARCH-204 备用交接设计的第二轮细化。重新核对 ARCH_202_AIRPORTS.csv、ARCH_202_LINKS.csv 和正式频率主表，确认 270 个唯一机场键、260 个节点、570 条有向边、229 个单连接节点、236 条关联机场记录、472 个方向审查单元；正式频率主表仍为空，正式备用规则为 0 条。

- 已补充：明确故障证据与禁止触发类型；备用规则版本/审核/证据/机场或航段身份/故障域/能力字段；唯一直接备用候选的判定顺序；交接、电台、联系、控制权四轴状态；手动调频与飞行员接管的边界；审计字段；未来离线验收矩阵。
- 未做：未写 Core/Bridge 运行代码，未创建备用规则或频率，未接入实际 COM，未执行实机测试。
- 状态不变：44 个正式模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113；机场实机 0/270；R02.07-B01 已审核路线 0/8、实机通过 0/8。
- 本轮只完成 ARCH-204 的评审细化，ARCH-204 仍 🔄，不把设计稿当成最终批准或功能完成。

下一项：继续阶段二，明确权威 PrimaryPositionUnavailable / DirectedLinkUnavailable 事件来源、Bridge 的 COM 能力和在途命令收束契约，以及目标席回应与 handoffId 的关联方式。随后再完成 ARCH-204 最终评审；正式实现按项目授权流程执行。R02.07-B01 及 AIRMAP 实机任务继续等待 Windows + MSFS 2024 环境。


## 2026-12-16 · COM Bridge 能力审查交接

基于提交 80204c61 继续阶段二 API/架构核查。检查了 C++ Bridge、无线电协议、.NET 无线电模型/接口/协调器，并核对 Microsoft MSFS 2024 SDK。

关键发现：
- Bridge 目前只读 COM1/COM2 活动频率；COM1/2/3 发射选择可读。没有备用频率读回。
- 当前 TUNE 命令映射 COM_RADIO_SET_HZ / COM2_RADIO_SET_HZ，属于直接设置活动频率。不能接入 IRadioController.TuneStandbyAsync。
- 尚无备用写入、备用读回、交换事件、COM3 频率调谐、COM AVAILABLE / COM STATUS / COM SPACING MODE 能力检测。
- 当前守卫只接受 25 kHz 网格，并要求飞机离地；8.33 kHz 和地面阶段均不能据此宣称支持。
- accepted / submitted_wait_for_readback 只代表事件已提交；必须等同代次的新鲜频率观测。COM TRANSMIT 只代表发射选择，不代表目标席回应。
- 目标席回应尚无与 handoffId 关联的独立来源；没有可靠证据时联系状态必须未知。

本轮仅完成源码与官方 SDK 文档核对，无代码改动、无实机测试、无功能勾选变化。具体差距和未来测试计划见 ARCH_203_HANDOFF.md、ARCH_204_FALLBACK.md、API_REFERENCE.md、TESTING.md。

下一项：完成 RadioCapabilitySnapshot、操作回执/在途命令收束和 ControllerContactObservation 的接口设计；在架构审查完成前，不接线当前活动频率直写命令，不启用自动备用。B01 / AIRMAP / LIVE 实机仍等待 Windows + MSFS 2024 环境。


## 2026-12-16 · V2 异步交接上下文审查交接

确认现有 Core 并非没有 handoffId：AtcSession.PendingHandoffId 已存在，事件 CorrelationId 也记录该 ID。真正缺口是 RadioHandoffCoordinator 没有将原始 handoffId、positionId、planVersion、connectionGeneration 和 sequence 固定传递到每个异步操作；确认 API 仍主要使用 AtcStation 角色。RadioState / RadioOperationResult 也缺少能力快照、代次/序号和 Submitted/Unknown 等非终态。

已在 ARCH_203_HANDOFF.md 与 API_REFERENCE.md 增补 V2 设计草案：不可变 HandoffOperationContext、逐 COM RadioCapabilitySnapshot、操作回执生命周期、ControllerContactObservation、ControllerAvailabilityObservation 和未来离线验收场景。没有修改现有 Core API 或运行代码。

下一项：继续评审上述 V2 契约的字段和依赖，尤其是用户手调检测、操作收束、控制权 epoch 和位置身份来源；待阶段二架构确认后再安排代码实现。现有 M1-09 仍按其已验收范围保留。


## 2026-12-16 · 最新 CI 与接手状态

当前 main HEAD：b36dabfbd2e6cfc42f53bda29320b374a5c64dc8。

- [精确提交 CI 49787732979](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49787732979)：成功。
- Release 构建：0 警告、0 错误。
- Core 测试：334/334 通过。
- Windows simulation-pilot smoke：成功。
- 最近连续文档提交均在 main；没有创建分支。当前仍未修改运行代码，以上 CI 不计作 ARCH-203/204 功能验收。
- 44 个模块和 140 个追踪任务的完成数未改变；机场实机映射 0/270；R02.07-B01 精确路线 0/8、实机通过 0/8。

下一项：继续阶段二，完成 V2 RadioCapabilitySnapshot、HandoffOperationContext、命令提交/读回/未知状态和 ControllerContactObservation 的最终 API 评审；ARCH-204 的主席失效证据与备用规则审批流程仍未关闭。随后才安排对应实现任务。Windows/MSFS 2024 实机项目继续等待实际环境。


## 2026-12-16 · 最终接手快照

最后核验的 main 基线为 25ba1691e846d03d7aed120d3f1487fec94da6c5；精确 CI [49788069955](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49788069955) 成功（Release 0 警告/0 错误、334 Core tests passed、Windows simulation-pilot smoke passed）。SDK portable tests 与 Windows/Ubuntu scanner recovery 的最近一次完整通过记录为 [49787187291](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49787187291)。

当前接手重点：
1. ARCH-203：完成 RadioCapabilitySnapshot、HandoffOperationContext、命令提交/读回/Unknown 状态和 ControllerContactObservation 的最终 API 评审。
2. ARCH-204：确定权威主席失效证据来源、备用规则审核/撤销流程与故障域约束。
3. 实机任务：AIRMAP 全国设施 0/270；R02.07-B01 精确路线 0/8、实机 0/8，等待 Windows + MSFS 2024。

本轮没有代码变更、没有功能验收勾选。44 个模块：☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个追踪项：☑️ 0、🔄 26、⚠️ 1、☐ 113。此快照是本次文档更新前的最后核验基线；下一窗口仍须先读取 main 最新 HANDOFF 和 DEVELOPMENT_STATUS，再继续，不得使用旧提交号覆盖新 HEAD。

<a id="v2-regression-current"></a>
## 2026-12-16 · ARCH-203/204 最新 V2 回归记录

🔄 [a2d6e00](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a2d6e004fd9db344152555b6e970e5c1f2bb7192) 修复 [f809e77 构建失败](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49792486280)。测试不再引用不存在的 CanCommit。确认 Unknown 回执可关联、已终止但不能认定已生效。新增同目标重试的旧交接号和旧操作号隔离，以及计划与频率版本不匹配的失效证据拒绝测试。

[精确提交 CI 49798591908](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49798591908) 通过。Release 构建 0 警告、0 错误，Core 367/367 通过，Windows simulation-pilot 离线冒烟测试通过。当前 main 已含 V2 模型、适配器接口和校验器。本轮仅修复与增加测试并同步文档，未改运行逻辑。[接口核对及备用规则审批建议](API_REFERENCE.md#v2-review-current) 仍待评审。

下一项沿 ARCH-203/204 验证飞行员接管后旧 ControlEpoch 的迟到回执不能改变会话、Unknown 操作不能重复交换，核对 Host 最新恢复事件对失效证据的撤销。当前单次校验无法替代会话状态核对。未启用备用规则或真实 COM 写入。实机映射 0/270，R02.07-B01 精确路线 0/8、实机 0/8。44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。最新文档提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="handoff-sequence-current"></a>
## 2026-12-16 · ARCH-203/204 事件顺序复核

🔄 [e80c689](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e80c689bcd7f5e4d22d829b67e659710de72ff79) 的 [CI 49800105016](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49800105016) 通过。Release 零警告、零错误，Core 372/372，Windows simulation-pilot 离线检查通过。新增 5 项[时序检查](TESTING.md#handoff-sequence-tests)，覆盖接管、重复回执、未决交换及席位与连接恢复。测试专用模型使用现有 V2 校验器。未改正式运行代码，未执行实际转频，未启用备用规则。

下一项仍属 ARCH-203/204。验证旧请求的交换结果未知时，新交接不能绕过同一 COM 的在途操作限制。区分命令已结束与设备实际已收束，再核对重连与接管的迟到结果。真实 Host 证据、会话接入和实机回归待验。实机映射 0/270，R02.07-B01 精确路线和实机验证均为 0/8。44 模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。最新提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="v2-recovery-ledger"></a>
## 2026-12-16 · V2 新窗口核对结果与待安排任务

**当前停在项目交接。** 已按原仓库 main 的 [6ea8460](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6ea8460990836ee030116072feaa13c77a627f10) 核对九份文档。该提交更新 CHANGELOG、DEVELOPMENT_STATUS、HANDOFF 和 TESTING 四份文档。[CI 49800435520](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49800435520) 两次构建均为 0 警告、0 错误，Core 372 项通过，0 失败、0 跳过，Windows 离线模拟航线检查通过。此次只更新 `docs/HANDOFF.md`，提交见[文件历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。未写产品代码、未做实机测试、未改变验收状态。

### 清单核对

[逐项清单](#44-个模块与逐项状态)的编号继续沿用。[需求](REQUIREMENTS.md)中 17 节的 126 个产品复选框均未勾选，逐一匹配 126 个 R 编号，另有 14 个 V 编号，无重复或遗漏。

| 范围 | ☑️ 已验收 | 🔄 进行中 | ⚠️ 待处理 | ☐ 未开始 |
|---|---:|---:|---:|---:|
| 完整产品模块 | 0 | 6 | 1 | 37 |
| 产品追踪项 | 0 | 26 | 1 | 113 |

- 🔄 MOD-01、02、03、05、18、44。工程 Phase 0、[Phase 1 独立 Core](PHASE_1_ACCEPTANCE_REPORT.md)、机场身份目录、QA-001 与五项 AIRMAP 离线子任务按原范围保留验收。
- ⚠️ MOD-19 / R03.04。现有 Bridge 不能完整执行备用频率写入、读回、交换及活动频率确认。V2 接口、模型、校验器与离线测试已存在，尚未接入真实会话及电台。
- ☐ MOD-04、06 至 17、20 至 43。MOD-04 / R02.07 已有三批离线样本和预检工具，正式区调配置仍未开始。正式频率表的大区、城市、机场、交接路线均为空。
- [机场目录](../data/airport-catalog.json)与[实机账本](../data/msfs-airport-mapping.json)的 270 个唯一编号一致。全部待采集，证实不可用 0，实机核验 0/270。[B01](R02_07_ACCEPTANCE_BATCH_01.md) 仍保留 8 个请求，已审核精确航线 0/8，实机通过 0/8。[实机清单](PHASE_GATES.md#deferred-live-checks)中 AIRMAP-001 至 003、LIVE-01 至 05 等待实测，AIRMAP-004 待实测后汇总。

### 技术边界与下一项

沿用方案 A 的 MSFS 机场和地景来源，独立编制所有管制数据与原创频率。方案 B 允许 V2 阶段二设计与离线核验先行，发布前仍须完成实机验收。Windows Host 统一编排，独立 SimConnect Bridge 对接模拟器，.NET 8 Core 决定许可，豆包语音经适配器接入全局调度。保留飞行员优先、缺失数据降级及本地基础管制。发行仍限家庭与网吧共用的 `Chinese-AI-ATC-Pro-Setup.exe`。

1. 等用户安排后续工作。当前启动指令仅用于恢复。进入正式开发须用户明确发送「需求确认完成，开始开发」。
2. 建议接续 [ARCH-203/204](#handoff-sequence-current)。同一 COM 的旧交换结果未知时，核查新交接能否绕过在途操作限制。分别验证命令结束、设备状态确认以及重连或飞行员接管后的迟到回执。保留[已有五项离线检查](TESTING.md#handoff-sequence-tests)，避免重复开发。
3. [待评审](API_REFERENCE.md#v2-review-current)事项包括 Host 权威失效与恢复事件来源、备用规则签发和撤销、并席与正式频率分配。计划与 AIRAC 冲突处理、机模和多人可见范围、豆包授权与音频中断恢复、桌面 UI、更新流程、国内云额度及短信成本仍待核定。
4. 实机先按 AIRMAP-001 获取完整设施证据，优先核对大兴和济南。下个窗口先读取 main 最新交接记录及开发状态，再核对提交与 CI。

<a id="radio-write-handoff"></a>
## 2026-12-16 · V2 阶段三启动与 ARCH-203-W01 离线验收

用户已明确发送「需求确认完成，开始开发」。当前为 V2 阶段三，按依赖逐项开发。保留方案 A 的 MSFS 机场来源、方案 B 的实测安排及原五项验收规则。换窗口先阅读 main 本节、[开发状态](DEVELOPMENT_STATUS.md)和[完整清单](#44-个模块与逐项状态)，按最新提交复核。

☑️ ARCH-203-W01　[同一 COM 跨请求写入隔离](API_REFERENCE.md#radio-write-v2)通过[离线验收](TESTING.md#radio-write-regression)。只验收使用模拟适配器的 .NET 8 Core 组件。[977fd92](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/977fd92f96ae43dba762e364cb8007ce415e1663) 的 [CI 49805066311](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49805066311) 通过。Ubuntu Release 两次构建均为 0 警告、0 错误，Core 386/386 通过。Windows 离线航线检查及 [14 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49805066311/job/153446900973) 通过。两平台均无失败或跳过。Windows 重跑的是上述 386 项中的 14 项。

- [cd7736f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cd7736f044e23249b6943388961df0f30702e05a) 增加 Core 协调器和测试。[462676e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/462676e85a7fff262a72f817fab5a383edccbcd3) 补齐取消处理、回归及契约。[977fd92](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/977fd92f96ae43dba762e364cb8007ce415e1663) 更新 Windows CI 和测试矩阵。验收文档提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。
- [技术边界](ARCH_203_HANDOFF.md)为每个 Bridge 共享一个协调器。未确认的调谐或交换阻断同一 COM 的新写入。只有旧操作已无法再改变设备且取得更晚的主备实读，才可解除占用。撤权或结果未知时不得追认，不得据此换席。W01 验收时尚未接入会话。下文 W02 已接入离线 AtcSession，实际设备仍待验证。
- ⚠️ MOD-19 / R03.04 仍缺实际 Bridge 主备读写和交换验证。未写入模拟器，未改变正式频率或启用备用规则。44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 已审核精确路线 0/8、实机 0/8。

☑️ ARCH-203-W02 离线会话接入。仅验收受控适配器下的 Core 路径。[17310d6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17310d65f8d3ad208c10e9a3f864bb4c5269be60) 增加 RadioHandoffSessionV2、协调器按请求撤权和 6 项回归。[CI 49806963869](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49806963869) 通过。Ubuntu Release 0 警告、0 错误，Core 392/392。Windows 离线航线检查及同一测试集中的 [20 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49806963869/job/153453513120) 通过，均无失败或跳过。

[离线会话契约](API_REFERENCE.md#offline-session-v2)及[回归范围](TESTING.md#offline-session-tests)已更新。这里的通知只交给本地待取接口，未接入音频播放。未改变 M1-09。44 个模块与 140 个产品追踪项统计不变，MOD-19 仍为 ⚠️。最新文档见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

🔄 ARCH-203/204 下一项核对连续区调的同角色不同席位交接。现有 AtcSession 仍按飞行阶段预期角色限制目标，须先确保具体有向边、覆盖和目标席位身份有效，保留未授权路径拒绝测试。Host 事件、实际手调检测、目标席回应、备用规则审批与 LIVE-01/02 仍待验。

保留[其他未决事项](#v2-recovery-ledger)。实机按 AIRMAP-001 先核对大兴及济南。唯一发行文件仍为 `Chinese-AI-ATC-Pro-Setup.exe`，尚未达到发布条件。

<a id="handoff-after-w02"></a>
## 2026-12-16 · W02 后的新窗口交接

**V2 阶段三已获授权。本次仅恢复项目并核对进度，等待用户安排下一项任务。** 换窗口先读 main 最新交接末节，再查[开发状态](DEVELOPMENT_STATUS.md)与[提交历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。本轮只更新 `docs/HANDOFF.md`，没有代码或验收变动。

已核对 [e71daaa](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e71daaadbde41c7e9258b06af36ceb20468becc8) 的九份指定文档。该提交在 [17310d6](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/17310d65f8d3ad208c10e9a3f864bb4c5269be60) 后补充 W02 验收记录。[CI 49807438921](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49807438921) 两次 Release 构建 0 警告、0 错误，Ubuntu Core 392/392，Windows 离线航线检查通过，并重跑其中 20 项电台测试，均无失败或跳过。

- ☑️ ARCH-203-W01、W02 均限离线验收。Windows Host 负责授权与事件，独立 SimConnect Bridge 负责设备接口，.NET 8 Core 校验管制许可。[RadioHandoffSessionV2](API_REFERENCE.md#offline-session-v2) 已封装 AtcSession，使用共享写入协调器。换席通知仅供本地取用，尚无实际语音播放或目标席回应确认。
- [逐项清单](#44-个模块与逐项状态)与[需求](REQUIREMENTS.md)一致。126 个 R 编号与 14 个 V 编号无重复、无缺项。44 个完整模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。⚠️ MOD-19 / R03.04 保留实机主备频率读写、交换和手调检测待验状态。
- 机场目录与账本的 270 个编号一致，全部待采集，实机 0/270，证实不可用 0。正式频率表四类集合均为空。[B01](R02_07_ACCEPTANCE_BATCH_01.md) 已审核精确路线 0/8、实机 0/8。沿用方案 A 和 B，实机先按 AIRMAP-001 核对大兴及济南，发布前完成[实机清单](PHASE_GATES.md#deferred-live-checks)。
- ☐ ARCH-203-W03 为本次给上一节既定下一项补记的工程编号，归属 ARCH-203/204。核对连续区调中两个不同席位同为 Center 时的交接。验证源席、目标席、当前航段覆盖和有向交接权限，保留拒绝未授权路径的回归。尚未实施，不增加产品清单分母。
- 待评审事项包括 Host 失效与恢复证据、备用规则审批撤销、并席和原创频率分配，以及[计划与 AIRAC、机模、音频、UI 和国内云服务细节](#v2-recovery-ledger)。保留全部已确认需求和统一安装程序要求。

<a id="handoff-after-w03"></a>
## 2026-12-16 · ARCH-203-W03 连续区调离线验收

V2 阶段三。保留原仓库 main、方案 A 和 B、五项验收要求与唯一安装程序。换窗口先读本节和[开发状态](DEVELOPMENT_STATUS.md)，再核对 [main 最新提交](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

☑️ ARCH-203-W03　[连续区调交接](ARCH_203_HANDOFF.md#center-session-w03)完成离线验收。巡航和下降时，同为 Center 的不同席位可按生效航线逐段交接。错误方向、缺失覆盖、身份不匹配、越席、撤权及旧激活标识均不能推进交接。已核对重复席位下的改航起点与进度。

[60d12ec](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/60d12ecc32c114a9f6e7472f2fd755f6670afadc) 加入连续换席和测试。[acafb99](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/acafb99215cc8759ec3c24281d47782bb4b78493) 增加改航发布保护。[CI 49810572058](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49810572058) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 400/400。Windows 离线航线检查通过，另重跑其中的 [28 项电台测试](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49810572058/job/153466211271)。两平台均无失败或跳过。

[接口](API_REFERENCE.md#center-boundary-v2)由可信 Host 提供已核实的边界和频道，W01 管理设备写入，W02 管理会话，W03 复核生效计划与相邻区调。此次采用模拟适配器，未连接真实 MSFS。

[功能清单](#44-个模块与逐项状态)保留原编号。MOD-04 的正式配置仍为 ☐，MOD-05 仍为 🔄，MOD-19 / R03.04 仍为 ⚠️。44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 精确路线和实机均为 0/8。未改正式频率表。

☐ ARCH-203-W04 建议下一步核对目标席回应。在已确认换席后按会话、交接编号、目标席、COM、来源、代次和时序关联可信回应，拒绝迟到、重复或错席消息。当前换席通知只交给本地待取接口。Host 事件来源、实际手调与主备读写、音频、备用规则审批及 LIVE-01/02 仍待验。实机仍从 AIRMAP-001 核对大兴和济南开始。

<a id="handoff-after-w04"></a>
## 2026-12-16 · ARCH-203-W04 目标席回应离线验收

V2 阶段三继续。原仓库只使用 main。新窗口先核对本节、[开发状态](DEVELOPMENT_STATUS.md)和[最新提交](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。保留方案 A 和 B、五项验收规则及唯一安装程序。

☑️ ARCH-203-W04　[目标席回应核验](API_REFERENCE.md#controller-contact-v2)已通过[13 项新增离线回归](TESTING.md#controller-contact-tests)。主备频率读回、逻辑换席和通信确认分别记录。只有换席后收到与本次交接及可信来源一致的新回应，联系状态才为 Confirmed。超时和来源撤销均不能触发备用或重复写入。

[cb9a089](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cb9a089579b99ba182b07b9a094e70da8b504bc7) 的 [CI 49813696487](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49813696487) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 413/413。Windows 离线航线检查通过，并重跑其中的 [41 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49813696487/job/153477251678)。两平台均无失败、无跳过。

[会话说明](ARCH_203_HANDOFF.md#contact-session-w04)沿用 W01 设备隔离、W02 会话与 W03 连续区调路径，W04 使用合成消息和测试适配器。未连接真实 Host、模拟器和音频系统。换席通知本身不确认目标席已回应。[逐项清单](#44-个模块与逐项状态)保持原编号。MOD-05、MOD-18 仍为 🔄，MOD-19 / R03.04 仍为 ⚠️。44 个完整模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 精确路线和实机各 0/8。正式频率和备用规则均未改动。

☐ ARCH-204-W01 建议将已有的席位及有向连接健康事件校验接入离线会话。按授权来源、代次、三个计划版本、对象和方向选择最新事件，防止旧故障在恢复后重新生效。只判断证据是否有效，不启用备用规则。沉默、音频失败或通信未确认均不得视为主目标失效。

真实 Host 信任来源、手调检测、主备读写、机模和音频仍待 LIVE-01/02/04 核验。机场实测从 AIRMAP-001 大兴、济南开始。

<a id="handoff-after-204-w01"></a>
## 2026-12-16 · ARCH-204-W01 席位与有向连接健康事件离线验收

V2 阶段三继续。原仓库只使用 main。换窗口先核对本节、[开发状态](DEVELOPMENT_STATUS.md)及[最新提交](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。保留方案 A、方案 B、原五项验收要求和统一安装程序。

☑️ ARCH-204-W01　[待交接目标席与有向连接状态核验](API_REFERENCE.md#availability-session-v2)已通过[15 项新增离线测试](TESTING.md#availability-tests)。按授权来源、代次、计划版本、覆盖版本、频率版本、对象与方向隔离事件，分别保留最高序号。恢复、未知、冲突、过期及摘要不符均不会重新采用旧故障。

[ee24b52](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ee24b52c4045e9e35963f306844666bccb2fc952) 的 [CI 49815599433](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49815599433) 通过。Ubuntu 两次 Release 构建均为 0 警告、0 错误，Core 428/428。Windows 离线航线检查通过，并重跑其中的 [56 项电台回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49815599433/job/153483915971)。两平台均无失败或跳过。

[技术范围](ARCH_204_FALLBACK.md#availability-w01)限于使用合成事件的待交接会话。Host 授权及证据原文绑定仍需真实接入。健康事件、联系确认和设备状态分开处理。未启用备用、未自动写入或换席，未连接 MSFS。[逐项清单](#44-个模块与逐项状态)保留原编号。MOD-05 仍为 🔄，MOD-19 / R03.04 仍为 ⚠️。44 个完整模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个产品追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 已审核精确路线与实机各 0/8。无已批准的备用规则，正式频率表未改动。

☐ ARCH-204-W02 建议按[备用交接评审稿](ARCH_204_FALLBACK.md)实现只读的备用候选资格核验。用合成规则检查审批、撤销、版本、有效期、方向、唯一直连和故障域隔离。核对 472 个无已批准备用的机场方向，确保零自动写入、零换席。不得将离线样本发布为运行许可。

实机按 AIRMAP-001 先核对大兴及济南。真实主备读写、手调、机模与音频继续由 LIVE-01/02/04 跟踪。


<a id="handoff-after-204-w02"></a>
## 2026-12-16 · ARCH-204-W02 备用候选资格离线实现

V2 阶段三，继续只使用原仓库 `main`。本次执行有用户明确授权。最新代码提交：[ff3ae87](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ff3ae8776150c9e8c2321820bd42b0516cd58ea4)。

☑️ ARCH-204-W02 只读备用候选资格核验已通过离线验收。代码提交：[ff3ae87](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ff3ae8776150c9e8c2321820bd42b0516cd58ea4)；文档与 Windows 测试筛选器提交：[6fcdb80](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6fcdb805ad91c6c8ac8b40140df6cfb3f9f30a2b)。精确 CI [49826565406](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49826565406) 通过：Ubuntu Release 0 警告、0 错误，Core 460/460；Windows Release 0 警告、0 错误，电台与 W02 组合回归 88/88。

实现文件：
- `src/ChineseAiAtc.Core/Models/FallbackHandoffV2Models.cs`
- `src/ChineseAiAtc.Core/Services/FallbackCandidateQualificationV2.cs`
- `tests/ChineseAiAtc.Core.Tests/FallbackCandidateQualificationV2Tests.cs`
- `tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj`

已更新：API_REFERENCE、TESTING、ARCH_204_FALLBACK、DEVELOPMENT_STATUS、CHANGELOG、DECISIONS、HANDOFF 和 Windows CI 工作流。资格核验只返回唯一候选供进一步审核；结果始终禁止创建新交接、写 COM 或改变活动席位。零候选、多候选、无审核、撤销、过期、版本/身份不符、反向/多跳、目标禁用、故障域重叠、接管、旧命令未收束或能力未知均拒绝。

### 472 方向审查
测试从 ARCH-202 CSV 重算：270 条机场记录、570 条有向边、260 个节点、229 个单连接节点、236 条相关机场记录。236 × 2 = 472 个方向全部使用空规则集，全部 ManualOnly、无候选、无新交接请求、无电台写入、无活动席变更。这是离线草案拓扑核验，不是实机机场映射或运行网络验收。

### 尚未完成的边界
- 正式 Approved 备用规则仍为 0，正式频率主表未改动。
- 规则审核摘要只做格式检查；签名、审核方认证、撤销服务真实性和发布流程仍待设计。
- 真实 Host 权威失效事件、Bridge 主备读写/手调/命令收束、目标席回应来源仍待接入。
- 未连接 MSFS 2024，未做真实 COM 或机模兼容测试。
- MOD-19 / R03.04 仍为 ⚠️；44 个模块 ☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个追踪项 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机 0/270，B01 精确路线及实机均 0/8。

### 下一步
1. ☑️ ARCH-204-W02 离线候选资格子任务已通过；不改变 44 个产品模块及 140 个追踪项的完成统计。
2. 下一项先评审真实规则审核/撤销权威来源、签名摘要校验和发布链；确认可信来源前不创建正式备用规则，不启用自动备用。
3. 随后再设计 Host 将当前权威故障证据、规则审批快照和撤销事件接入会话的边界。
4. 真实运行验证仍按 LIVE-01/02/04 和 AIRMAP-001 进行。


<a id="handoff-after-204-official-verification"></a>
## 2026-12-17 · ARCH-204 官方签名与撤销验证范围校正

用户已明确同意移除本地管理员二次确认及其独立任务记录。V2 阶段三继续，只使用原仓库 `main`。本次范围仅限 ARCH-204，不修改原始 44 个模块、140 个追踪项、五项验收标准或开发阶段规则。

### 当前保留的实现

- `src/ChineseAiAtc.Core/Models/FallbackRuleVerificationV3Models.cs`
- `src/ChineseAiAtc.Core/Services/FallbackRuleOfficialVerificationGateV3.cs`
- `tests/ChineseAiAtc.Core.Tests/FallbackRuleOfficialVerificationGateV3Tests.cs`

保留规则规范化 SHA-256 摘要、官方 ECDSA P-256 / SHA-256 / IEEE P1363 签名、可信公钥/authority/密钥有效期与撤销校验、审批序号防回退、官方签名撤销快照、24 小时有效期、精确规则撤销项和只读候选资格边界。

### 已移除的额外设计

- 本地管理员二次确认记录及其管理员主体/设备 ID/OS 保护证明。
- 本地管理员身份与设备绑定证明验证接口。
- 本地停用审批门及其专属失败状态和测试。
- 之前新增的独立子任务编号、独立完成记录和独立验收身份。

本次范围校正不重写历史提交；原始提交历史保留。官方签名与撤销验证作为 ARCH-204 原有审核/撤销/发布设计的一部分，不新建产品模块或追踪项。

### 当前技术边界

- 通过官方验证门只返回 `EligibleForCandidateQualification`，仍禁止激活运行时、创建交接、写 COM 或改变活动席位。
- 仓库不含官方私钥或生产公钥；当前传入的信任库对象本身不是信任根。
- 生产根信任引导、官方签名工具/发布服务、撤销快照发布服务、最高已见审批/撤销序号持久化及真实 Host 集成尚未实现。
- 正式 Approved 备用规则仍为 0，频率主表未改变；没有连接 MSFS 2024 或执行真实 COM 操作。
- 精确提交 [7cc1b6e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7cc1b6e6b907952fb38aa5b304df3b729ab59087) 的 [GitHub Actions 49843320208](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49843320208) 已通过：Ubuntu Release 构建 0 警告、0 错误，Core 476/476；Windows Release 构建 0 警告、0 错误，定向电台/备用资格/官方签名与撤销回归 104/104；Windows simulation-pilot 构建及离线路线验证通过。两平台均 0 失败、0 跳过。
- 此前 CI 49831046613 测试的是包含本地审批机制的旧版本，不能作为本次范围校正的验收证据。

### 项目状态

44 个模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37；140 个追踪项仍为 ☑️ 0、🔄 26、⚠️ 1、☐ 113。机场实机核验仍为 0/270，正式备用规则仍为 0。ARCH-204 继续作为既有架构评审范围，不再另设独立子任务。

### 下一步

本次清理和精确提交 CI 验证完成后，等待用户安排下一项原始清单任务；不得自行创建其他清单外独立任务。


<a id="checklist-audit-current"></a>
## 2026-12-17 · V2 开发清单复核与电脑验收安排

V2 阶段三授权有效。换窗口先读原仓库 [main 最新记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)、本节、[开发状态](DEVELOPMENT_STATUS.md)和[逐项清单](#44-个模块与逐项状态)。本轮核查基线为 [eb5e3e1](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/eb5e3e1cffe1e2a5f90bbfdf5c523a1c06f9abb4)，九份指定文档均在库。本次只更新 `docs/HANDOFF.md`，提交见[本文件历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。未新增功能、编号或勾选，未执行实机测试。

### 清单与范围

[原需求](REQUIREMENTS.md)的 126 个 R 项全部有对应编号，加上 14 个 V 项共 140 项，无缺号或重复。保留 44 模块、12 项核心原则和唯一安装程序 `Chinese-AI-ATC-Pro-Setup.exe`。完整功能须同时具备代码、功能测试、兼容性测试、技术文档和 main 提交证据才能勾选。

| 层级 | ☑️ 完成 | 🔄 开发中 | ⚠️ 待处理 | ☐ 未开始 |
|---|---:|---:|---:|---:|
| 44 个产品模块 | 0 | 6 | 1 | 37 |
| 140 个产品追踪项 | 0 | 26 | 1 | 113 |

- 🔄 MOD-01 中文管制、02 机场库、03 原创机场频率、05 七席位、18 三种复诵、44 交接管理。
- ⚠️ MOD-19 / R03.04。[Bridge](../sdk/README.md) 仅有活动频率观测及受限的空中 COM1/2 活动频率直写，尚缺完整主备读写、交换回读和驾驶舱手调验证。
- ☐ MOD-04、06–17、20–43。MOD-04 / R02.07 的三批离线样本和预检工具用于回归。[正式频率表](../data/frequency-plan.json)的大区、城市、机场和交接路线均为空。
- 已有工程成果包括 Phase 0、M1-01 至 03、04A、05 至 09、QA-001、AIRMAP-001-O1/O2、003-O1/O2、004-O1、ARCH-203-W01 至 W04 和 ARCH-204-W01/W02。覆盖文本管制与复诵、机场工具、电台写入隔离、会话及连续区调交接、目标席回应、健康事件和只读备用候选资格。W02 按验收正文及 [CI 49826565406](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49826565406) 已通过离线验收，开发状态中的旧标题仍写待核验。不得重复开发或计作完整产品验收。
- 核对源码、测试和历史勾选后，未发现仍在运行路径中独立于原清单的新增产品功能。控制台和手机离线演示已有 [Phase 0 记录](ROADMAP.md)，不作发行版本。M1-04B1/B2 城市关联研究已归档，不计实机覆盖。曾超出的本地管理员二次确认、设备绑定和本地停用审批已随 [7cc1b6e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7cc1b6e6b907952fb38aa5b304df3b729ab59087) 移除，本轮未见相应实现或测试残留。保留的[官方签名与撤销校验](#handoff-after-204-official-verification)归 ARCH-204，只允许进入候选核验。正式备用规则 0，不能据此发起交接、写电台或换席。
- 基线 [CI 49843894605](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49843894605) 日志显示 Ubuntu Core 476/476、Windows 定向 104/104 通过。两组有重叠，均为离线测试。

### 技术边界和待确认事项

沿用 [Windows Host、独立 x64 SimConnect Bridge、.NET 8 确定性 Core](ARCHITECTURE.md)。计划由豆包 STT/TTS 适配器接入统一语音调度，保留飞行员最高控制权、缺数降级和断云本地管制要求。方案 A 使用 MSFS 设施与地景，管制频率由项目原创。方案 B 允许实测后置，发布前仍须完成。

待定事项包括机场及航线稳定标识、并席与终端/区调拓扑、原创频率分配、飞行计划与 AIRAC 冲突处理、机型及多人可见范围、豆包音色与抢播恢复、界面与更新流程、国内云和短信方案。官方信任根、签名与撤销发布、序号持久化和真实 Host 接入尚未完成。上述事项均不自动转为新增开发任务。

### 需要电脑验证的原清单任务

按[发布前实机清单](PHASE_GATES.md#deferred-live-checks)留存环境、提交、步骤、预期、实测及证据。优先采集机场数据，其他场景待对应功能具备后联调。

| 原编号 | 验证内容 |
|---|---|
| ⚠️ AIRMAP-001/002/003 | Windows x64、MSVC、官方 SimConnect SDK 和运行中的 MSFS 2024。先核对大兴、济南，再逐项核对全国设施、默认与第三方地景、跑滑道、机坪、机位和廊桥。目录与账本 270 个唯一编号一致，实测 0/270，确认不可用 0。 |
| ☐ AIRMAP-004 | 实测后汇总缺项、冲突、覆盖和证据，完成阶段验收。 |
| ☐ R02.07 | [B01](R02_07_ACCEPTANCE_BATCH_01.md) 精确路线审核 0/8、实飞 0/8。取得正式航路和频率证据后逐条验证全程交接。 |
| ⚠️ LIVE-01 | 连接、重连、遥测、主备读写与交换、驾驶舱手调、三种复诵与两种转频的六种组合及失败降级。 |
| ⚠️ LIVE-02 | 默认、付费及兼容修改版机模，飞行员接管、导航周期差异、飞行计划和自动驾驶。 |
| ⚠️ LIVE-03 | 雷达、可枚举交通和多人飞机、地图与滑行提示、实时气象和 ATIS。 |
| ⚠️ LIVE-04 | 麦克风及音频输出、角色播报与打断、检查单、记录回放和着陆分析。 |
| ⚠️ LIVE-05 | 家庭及网吧环境下的自动检测、安装更新、配置保存、安全退出、卸载和断云本地管制。 |

**下一步** 等待用户指定原清单编号。未安排新开发任务。实测首项仍为 AIRMAP-001，未满足发布条件。


<a id="r0304-standby-readback"></a>
## 2026-12-17 · MOD-19 / R03.04 · COM1/2 备用频率只读遥测

本轮按[原清单](#44-个模块与逐项状态)优先处理已有阻塞项。V2 阶段三已获授权，阶段二待审事项沿用[上次复核](#checklist-audit-current)。只在原仓库 main 开发。⚠️ MOD-19 / R03.04 保持待处理。44 个模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37，140 个追踪项仍为 ☑️ 0、🔄 26、⚠️ 1、☐ 113。未新增任务，未变更正式频率或启用备用调谐、交换及自动换席。

[代码 5c2c9ac](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/5c2c9ac9617e6151cee43a122edb545fc083694d) 在 [Bridge](../sdk/bridge.cpp) 中单独订阅 COM1 和 COM2 备用频率，增加可空的 `com1StandbyKhz`、`com2StandbyKhz`。单路缺值、格式异常、过期或无法准确转换为整数 kHz 时输出 null。保留原有活动频率、发射选择和 TUNE 限制。独立读数不能证明主备同步、手调或交换成功。

代码提交的 [SDK 离线测试](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49873992865) 和 [.NET 回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49873992951) 通过，Ubuntu Core 476/476，Windows 定向 104/104。[1b92617](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/1b9261736e30520ea758f2ba2149ec5696d782dd) 仅更新 `.github/workflows/sdk-portable-tests.yml`，新增的 [Windows MSVC x64 电台协议测试步骤](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49874268654/job/153692487983) 已通过。尚未用官方 SDK 编译完整 Bridge 或接入 MSFS 2024。

- Windows Host、独立 SimConnect Bridge 和 .NET 8 Core 分工不变。当前只改 Bridge 读取及其离线测试，未接入 IRadioController。见[能力表](ARCH_203_HANDOFF.md)、[测试步骤](TESTING.md)和[开发状态](DEVELOPMENT_STATUS.md#r0304-standby-readback)。
- 下一步仍按 R03.04 核对机模可用性与主备读数的有效性，再接入 Host。按 [LIVE-01/02](PHASE_GATES.md#deferred-live-checks) 用官方 SDK、Windows x64 和 MSFS 2024 对照驾驶舱，逐路手调备用频率、手动交换并检查缺一路、切换机型与重连。保留每种机模的版本、读数和证据。未经验证不得接通写入或换席。
- 机场实测仍从 AIRMAP-001 的大兴、济南开始，实测 0/270。B01 正式路线审核 0/8，实飞 0/8。正式备用规则 0，未满足发布条件。
- 本次交接只更新 `docs/HANDOFF.md`、`docs/DEVELOPMENT_STATUS.md` 和 `docs/CHANGELOG.md`，最新提交见[原仓库 main 记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="arch201-current"></a>
## 2026-12-17 · V2 阶段二 · ARCH-201 机场标识复核

**当前顺序**　当前按用户要求先完成 V2 阶段二技术架构，暂停阶段三正式开发。保留已有实现和历史验收记录，阶段二完成并经用户确认后再恢复编码。本节取代上节继续开发 R03.04 的安排。换窗口先看本节、[阶段规则](PHASE_GATES.md)、[开发状态](DEVELOPMENT_STATUS.md#arch201-current)及[原清单](#44-个模块与逐项状态)。原仓库仅用 main。

- 🔄 [ARCH-201 复核](ARCHITECTURE.md#arch201-review)。本轮完成文档与只读数据比对，未定稿。目录、账本、节点草案各 270 个唯一机场键，集合一致。北京首都和大兴共用一个节点，必须按机场分别识别。重排后按行号重发 ID 有误绑风险。
- **待确认**　建议冻结 v1 目录编号，换版逐项核对身份。新版频率计划保留原机场与席位 ID，单列目录键。账本、安装环境与设施证据重新核对后才允许建立运行绑定。v1 主表、架构接口及正式数据均未改变。
- **保留边界**　Windows Host、独立 SimConnect Bridge、.NET 8 Core 和统一音频调度架构不变。方案 A 沿用 MSFS 设施及地景和项目原创频率，方案 B 仅保留发布前实测安排。机场实测 0/270，B01 精确路线审核与实飞各 0/8，正式备用规则 0。电脑实测先按 AIRMAP-001 采集大兴、济南，LIVE-01/02 电台及机模兼容仍待验。
- **进度**　44 个模块保持 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个追踪项保持 ☑️ 0、🔄 26、⚠️ 1、☐ 113。⚠️ MOD-19 / R03.04 不变。已有代码保留，未新增任务或勾选。
- **下一项**　按 ARCH-202 复核[全国节点与席位草案](ARCH_202_NETWORK.md)，先检查同节点双机场、并席时具体席位的归属、连接方向和缺失覆盖的处理。ARCH-201 建议保持待确认，不能直接写入正式配置。
- **提交**　前次交接 [47b556c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/47b556c4be7dd6c19cffd828e753e293888a5f18)。本次仅更新文档，见[最新 main 提交及文件清单](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="stage2-review"></a>
## 2026-12-17 · V2 阶段二技术设计送审

**当前状态**　V2 阶段二技术设计与离线复核已完成，等待用户确认。阶段三暂停，保留既有实现，不自动恢复编码。本节取代“下一项 ARCH-202”的历史安排。换窗口先看原仓库 [main 最新记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)、[送审稿](STAGE_2_REVIEW.md)、[进度](DEVELOPMENT_STATUS.md#stage2-review)、[原清单](#44-个模块与逐项状态)和[阶段规则](PHASE_GATES.md)。不建分支、不重复已验收的工程工作、不自动添加任务。

- **设计范围**　保留独立原生 SimConnect Bridge、.NET 8 Core、Windows Host、豆包 STT/TTS 与统一音频调度。已复核 [ARCH-201](ARCHITECTURE.md#arch201-review)、[202](ARCH_202_NETWORK.md#stage2-review)、[203](ARCH_203_HANDOFF.md#stage2-review)、[204](ARCH_204_FALLBACK.md#stage2-review)。送审选择包括冻结已有机场编号、计划独立关联目录键、同机场显式并席、精确航段责任席、设备操作和联系确认分离、未授权备用仅人工。详见[待确认项](STAGE_2_REVIEW.md#decision)。
- **清单**　44 个产品模块仍为 ☑️ 0、🔄 6、⚠️ 1、☐ 37。140 个追踪项仍为 ☑️ 0、🔄 26、⚠️ 1、☐ 113。设计矩阵与 126 个 R 项及 14 个 V 项逐一对照，无重复、漏项或归属变化。未新增产品功能。历史工程验收不变。
- **实测与外部依赖**　机场 0/270，B01 精确路线审核和实飞各 0/8，正式备用规则 0。按 AIRMAP-001 先看大兴、济南，随后按 [LIVE-01 至 05](PHASE_GATES.md#deferred-live-checks) 验设备、机模、地图、交通、语音、安装和断云。豆包资源与音色授权、云商实际免费额度和短信费用、官方生产信任根与撤销服务尚未核实或部署。没有签发运行授权。
- **验证记录**　[设计提交 e73c12c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e73c12cf35ebfd7daaab35079df2f957759be8ba) 的 [CI 49878990720](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49878990720) 已通过。Ubuntu Core 476/476，Windows 定向 104/104，均无失败或跳过。另见[只读复核](TESTING.md)。本次交接提交仅同步项目总览、阶段规则、路线图、进度、测试、变更日志和本文件。完整文件名见[本文件提交历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。
- **下一步**　等待用户确认阶段二。确认恢复阶段三后，优先沿用原任务 ⚠️ MOD-19 / R03.04，核对 COM 可用性、状态、频道间隔与主备读数有效性。官方变量表与现有 Hz 请求的单位换算要用实机证明，不重写已有只读遥测，不接通直接调频。未满足五项验收要求不得勾选。

<a id="r0503-live"></a>
## 2026-12-17 · MOD-09 / R05.03 实时机场读取与故障隔离

**当前安排**　用户在阶段二评审后明确要求开始开发，并优先保障航班连续运行。按此恢复 V2 阶段三，先处理原清单 MOD-09 / R05.03 的实时机场设施读取。本节取代前文阶段三暂停或优先继续 R03.04 的历史安排。当前仅在[原仓库 main](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)工作，换窗口先看本节、[进度](DEVELOPMENT_STATUS.md#r0503-live)和[原清单](#44-个模块与逐项状态)。

- **清单**　🔄 MOD-09 / R05.03 进入开发。44 个模块为 ☑️ 0、🔄 7、⚠️ 1、☐ 36。140 个追踪项为 ☑️ 0、🔄 27、⚠️ 1、☐ 112。只更新一个原追踪项及其所属模块，没有新增编号或提前打勾。
- **架构**　保留 Windows Host、原生 C++ x64 SimConnect Bridge、.NET 8 Core 和统一语音调度设计。带机场参数的实时 Bridge 在连接及首个有效遥测后请求设施。失败最多重试两次，单次 15 秒，分别等待 1 秒及 3 秒。通过列表校验后才输出同一请求的数据，明确缺滑行数据时允许保留完整的其他设施记录。专用写线程隔离慢输出并限制缓存。管道完全堵塞时仍可能收不到数据，输出失败或控制消息严重积压时结束隔离连接，Host 需要负责恢复。见[实时协议](../sdk/README.md#live-facility)。没有重启游戏、写入模拟器或改变扫描证据格式。
- **证据**　[代码 9113c2f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9113c2f9b269c32f483359aaba97d2678ed00de0) 的 [SDK 离线检查](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49884235031) 和 [.NET 回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49884235051) 已通过，含 Linux C++、Windows MSVC x64 电台和设施恢复、Windows 实际匿名管道停读、两平台机场扫描回归、Ubuntu Core 476/476 及 Windows 定向 104/104。本次进度及文档提交见[交接文件历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/docs/HANDOFF.md)。每次提交消息列出修改文件。
- **待测**　[实机验证](TESTING.md#r0503-live)需官方 SDK、Windows x64 和 MSFS 2024。先测大兴、济南的场景切换和故障恢复，再测完整航程。机场实测 0/270，B01 审核 0/8、实飞 0/8，正式备用规则 0。离线检查不能证明整航班不会卡死。方案 A、B 及唯一安装程序要求不变。
- **下一步**　沿用 R05.03，在 Host 侧按进程实例、机场、飞行代次及请求号接收完整批次，校验当前地景和设施证据，防止旧包覆盖新数据。R05.05、R05.09 的规划与重算依赖可靠路网和许可，未执行。R03.04 仍为 ⚠️，主备读数及单位须实测。

<a id="v2-window-recovery-1217"></a>
## 2026-12-17 · 新窗口恢复核对（V2）

已从 [main 快照 51f1bb4](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/51f1bb4291ab826e4d89716957ed20aeacea26d2) 读回九份指定文档。项目总览在根目录，其余八份在 `docs/`。原需求、12 项原则和唯一 Windows 安装程序 `Chinese-AI-ATC-Pro-Setup.exe` 沿用；本次只更新本交接文件，不改代码、不新增任务、不改勾选。最新提交另见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

- **状态**：[逐项清单](#44-个模块与逐项状态)复数为 44 个模块（☑️ 0、🔄 7、⚠️ 1、☐ 36）、140 个追踪项（☑️ 0、🔄 27、⚠️ 1、☐ 112）。工程里程碑 0 和离线 Core 里程碑 1 已验收，不等同完整产品模块。上轮功能代码为 [9113c2f](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9113c2f9b269c32f483359aaba97d2678ed00de0)。恢复基线的 [SDK 离线 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49885151000) 和 [.NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49885151122) 均通过，不是实机验收。
- **架构**：Windows Host、独立 x64 SimConnect Bridge、.NET 8 确定性 Core，豆包接入统一音频调度仍按设计推进。沿用 MSFS 设施与地景及项目原创频率。机场实测 0/270，B01 正式路线审核及实飞均为 0/8；正式频率主表为空。
- **待确认**：机场编号跨版本迁移、并席及全程区调拓扑与正式赋频、飞行计划及 AIRAC 冲突、机模及联机可见性、运行信任来源、豆包音色与资费、云服务和安装更新方案。阶段二送审稿不等于批准所有候选投入运行。
- **下一项**：等待用户安排。继续时仍走原清单 [MOD-09 / R05.03](#r0503-live)，在 Host 侧核对进程实例、机场、飞行代次及请求号，验证完整设施批次、拒绝过期数据。Bridge 已有离线验证，不重复开发。实机先验大兴、济南；R03.04 的 COM 主备读数、单位与机模兼容仍待验证。

<a id="r0503-receiver-next"></a>
## 2026-12-17 · MOD-09 / R05.03 接收组件与下一步

原仓库仍只用 main。已在现有 .NET 8 Core 项目加入 [实时机场设施接收组件](API_REFERENCE.md#r0503-receiver)，并为同一[离线专项](TESTING.md#r0503-receiver-test)增加 Windows CI 步骤。只接受完成核对的本次设施批次，旧进程、旧代次、旧请求、过期遥测、重复或截断的记录不能覆盖当前设施。不以设施读取控制独立遥测、基础管制、电台或飞行员手动操作；缺滑行数据不产生引导。

局部 Linux Release 专项 28/28 通过，并经独立源码复核。[代码及测试提交 94872a3](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/94872a3d36f68bff489f357138dc7b35b3308f0a) 的 [GitHub Actions 49889532343](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49889532343) 通过：Ubuntu Release 构建通过、Core 全量 504/504，Windows 接收专项 28/28、既有电台及相关回归 104/104，均无失败或跳过。生产 Windows Host 和当前地景证据源尚未接入；6 秒超时是 Host 侧自接收遥测开始计时，不是模拟器发出时间。断流应标明 EOF 或显式关闭，恢复后须使用新的进程令牌。没有借测试记录更新正式机场设施账本、频率或授权。

44 模块为 ☑️ 0、🔄 7、⚠️ 1、☐ 36；140 追踪项为 ☑️ 0、🔄 27、⚠️ 1、☐ 112。实机机场 0/270，B01 审核和实飞均 0/8。当前仍是 R05.03 开发中，待后续在实际 Host 接线，按原任务先核验大兴、济南，不能把合成记录当实测。不重复本组件，不调用模拟器写入。提交文件与 CI 见 [main 记录](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="r0503-host-process"></a>
## 2026-12-17 · MOD-09 / R05.03 进程接线与下一步

原仓库只用 main。[启动和只读管道适配器](API_REFERENCE.md#r0503-process-host)复用上轮接收组件。允许有效机场绑定或仅遥测；标准输入关闭不发命令，标准输出有界、错误输出独立排空。连接未确认有启动上限，遥测过期不再供读取，重启使用新进程令牌。连接后的持续沉默不会自行重启。每次取得设施前由调用方提供新核实的当前地景证据；缺失、变化或撤销时作废设施快照，不影响独立遥测。进程完成本身不是实机验收。见[子进程回归](TESTING.md#r0503-process-host-test)。

[进程接线提交 2d8248e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/2d8248e29cc959bc610b1f047974675cab2fd408) 经独立源码审查和离线回归。[首轮 .NET CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49891074678) 的 Windows 临时文件清理失败，修复测试夹具后，[提交 905099a](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/905099ad4634f764c906459ac99310ecbddb0955) 的 [精确 CI 49891781941](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49891781941) 通过：Ubuntu Release 全量 514/514，Windows 子进程专项 10/10、设施接收 28/28、既有回归 104/104，均无失败或跳过。进程接线提交的 [SDK 便携回归](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49891074750) 也通过。测试使用真实管道与合成子进程，不是官方原生 Bridge 或 MSFS 运行。没有修改正式机场、区调频率、管制许可、电台或自动驾驶。44 模块保持 0/7/1/36、140 追踪项保持 0/27/1/112（完成/开发中/待处理/未开始），机场实测 0/270，B01 正式审核和实飞均为 0/8。

**下一步** 仍沿原清单 R05.03：用可运行的 Windows Host 接线及独立的当前地景证据，配合官方 SDK 在 MSFS 2024 核验大兴、济南。现有仓库未交付完整桌面 Host，不能用运行适配器代替实机或擅自启动其他模块。未达到五项验收，不打勾。提交记录见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

<a id="r0504-offline"></a>
## 2026-12-17 · 阶段三 · MOD-11 / R05.04 机位识别

当前继续原清单阶段三。机场设施接线 [R05.03](#r0503-host-process) 的实机验收仍后置。R05.04 仅新增[当前机位证据核对](API_REFERENCE.md#r0504-r0505-offline)及离线回归：不把车道索引当机位索引，不把没有廊桥当作远机位，真实连桥状态不推断。独立审查及局部离线验证通过；Windows/Ubuntu Actions 及提交见 [main 历史](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

44 个模块为 ☑️ 0、🔄 8、⚠️ 1、☐ 35，140 个追踪项为 ☑️ 0、🔄 28、⚠️ 1、☐ 111。未改正式地景、数据和频率，未新增任务。仍需可信的实际地景机位证据及 MSFS 2024 验收。离线开发沿原清单 R05.05 处理规划及验证，不把未经验证的设施索引当可滑行路线。

<a id="r0505-offline"></a>
## 2026-12-17 · 阶段三 · MOD-09 / R05.05 离线滑行规划

[离线规划器](API_REFERENCE.md#r0505-offline)只使用审核过的分类、有向边、权限与有效期，若无连续可用路径不发布残缺方案。它可停在等待点，但不穿过等待点、跑道或中途机位，也不自行猜测无类型的 MSFS 原始索引。独立源码复核及局部 Linux 6/6 通过，[专项验收说明](TESTING.md#r0505-offline)。不接通真实管制、引导或 R05.09 重算。

本窗口 [R05.04 提交 4d682d0](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/4d682d05d55c81ea2e039b292c2982e698356491) 的 [GitHub CI 49894076928](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49894076928) Ubuntu Release 525/525 及 Windows 机位专项 11/11 通过，仍待可信实机机位、地景和真实连桥状态。

44 模块为 ☑️ 0、🔄 8、⚠️ 1、☐ 35；140 项为 ☑️ 0、🔄 29、⚠️ 1、☐ 110。阶段三仍进行，不报告整体完成。实机场证据仍 0/270，B01 审核与实飞均 0/8。本轮未新建清单任务、不改正式机场和频率。R05.03、R05.04、R05.05 保持开发中，实机后置；实际 Windows Host、当前地景及许可来源均仍未接通。下一轮先按原清单做可离线独立验证的子任务，不建设超出清单的界面或产品。用户要求阶段三完成后再汇报。

<a id="r0602-manual"></a>
## 2026-12-17 · 阶段三 · MOD-13 / R06.02 手动航线草稿入口

仍只在原仓库 main、严格按原清单开发。新入口为[手动计划草稿](API_REFERENCE.md#r0602-manual)：保留声明导航版本、两端机场目录键、航点和航路，未核实的航点只作草稿。不读取 .PLN/EFB、SimBrief 或其他外部计划，不替换现有会话或触发自动管制。真实导航版本、桌面交互及整版审核/替换仍需后续验证。

前一项 [R05.05 提交 997bfba](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/997bfbadf9a9aa8204575a4c499298f86fb8d195) 的[精确 GitHub CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49894544271) Ubuntu 全量 531/531、Windows 路线专项 6/6，其他专项均通过。仍没有实机路网、占用或许可提供方。R05.03 至 R05.05 待实机，R06.02 待完整交互与兼容性验收，任何一项都没有打勾。

44 模块为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 项为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。机场实测 0/270，B01 仍未审核或实飞。不新增或改动清单范围、不重做已有功能。下一步沿原清单继续手动草稿与已审草稿的逐项差异和整版提交（R06.02），不激活未解析数据；待有可信导航输入才核对 R06.05–07。用户要求阶段三全部完成才汇报，未完成不能当正式版。

<a id="r0602-edit"></a>
## 2026-12-17 · 阶段三 · MOD-13 / R06.02 手动草稿审阅和整版提交

沿用原仓库 main 和原清单。本轮补上[仅会话内的草稿审阅和整版替换](API_REFERENCE.md#r0602-edit)。差异按输入位置显示，不以标签推断真实航点；只有确认当前版本的准确草稿才整体替换。不写活动计划、不读取 .PLN/EFB、不激活自动管制。扩大既有 Windows 手动草稿测试集，[测试说明](TESTING.md#r0602-edit)。上一提交 `5f35728` 的[精确 GitHub CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49895685620) Ubuntu 全量 535/535、Windows 专项 4/4 通过。最新提交及文件清单见 [main](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

R06.02 仍为 🔄。44 模块 0/9/1/34；140 项 0/30/1/109（完成/开发中/待处理/未开始）。下一步先核对本次 main CI，再按原清单继续现有桌面交互和可离线核验项；不得用合成样本代替可信导航数据或实际兼容性验收，也不为了草稿另造 UI。机场实测仍 0/270，B01 正式审核与实飞仍 0/8。用户要求阶段三完成后再汇报。

<a id="airmap004-mutable-ledger"></a>
## 2026-12-17 · 阶段三 · AIRMAP-004 全国报告回归修正

修正两个既有检查将正式账本写死为“已核验 0、待处理 270”的问题。原 270 个稳定目录键、证据校验及空账本工厂测试不变；自带的单机场合成扫描只用于检验覆盖从零变为非零。没有导入或改写正式地景、设施、映射或频率。见[测试说明](TESTING.md#airmap004-mutable-ledger)与 [main 历史及 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。

正式实测仍 0/270。AIRMAP-004 仍未验收；先按 AIRMAP-001/002/003 取得大兴、济南的真实证据，再做正式导入。R06.02 仍为 🔄，不改变[上节](#r0602-edit)安排。清单统计不变，阶段三不作提前汇报。

<a id="r0602-review-entry"></a>
## 2026-12-17 · 阶段三 · R06.02 原手动入口接线

只做原清单 R06.02。复用既有 [`route-manual`](API_REFERENCE.md#r0602-review-entry) 与编辑组件：原参数继续仅预览；编辑时先核对整份差异，再由明确确认替换未解析草稿。取消、输入结束或无变化均保留原稿。不新增桌面界面、外部文件导入或自动管制，不改计划与模拟器。新增 Ubuntu、Windows 原入口回归，[测试说明](TESTING.md#r0602-review-entry)。

原 [R06.02 编辑核心 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49896605505) Ubuntu 539/539、Windows 草稿专项 8/8 通过；[AIRMAP-004 回归修正 CI](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49896983635) 双平台通过。新提交及文件清单见 [main](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commits/main/)。44 模块 0/9/1/34、140 项 0/30/1/109（完成/开发中/待处理/未开始）。机场实测 0/270，B01 正式审核与实飞仍 0/8。

[提交 51159ae 的 GitHub Actions 49899527939](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49899527939) 已通过：Ubuntu 原命令入口回归、Core 全量测试及 Windows 手动输入确认与取消专项均成功。未修改验收勾选；本次仅补录离线证据。R06.02 完整桌面交互须等正式桌面 Host 提供现有航班输入位置，真实导航周期及兼容性也未验；不另造界面填补依赖，不提前勾选。原清单顺序、实机验收后置和只用 main 的约束继续有效。


<a id="mod19-auto-frequency"></a>
## 2026-12-17 · MOD-19 正常自动转频简化方案确认

**用户决定**　用户明确接受简化方案：正常情况下由系统自动判断转频时机、选择下一管制席位的项目原创频率、自动切换飞机电台、联系下一席位并在后台完成交接。正常流程不要求飞行员逐项点击确认。

**正式设计原则**
- 自动转频为默认模式；手动转频保留为兼容或备用操作。
- 飞行员始终拥有最高控制权。飞行员手动操作或接管时，自动流程立即撤销后续写入。
- 后台负责设备状态核对、交接关联和异常恢复；仅在结果明确且安全时自动重试。
- 操作结果未知时不得盲目重复切换；下一席位未确认接收前，不释放原管制责任。
- 设备不支持或无法安全核实时，进入明确的手动兼容处理，不虚报成功。
- 复杂安全校验保留在后台，不转化为正常流程中的逐项人工确认。项目频率仍全部原创。

**清单状态**　本次为设计决议，不是代码开发或验收。MOD-19 / R03.04 仍为 ⚠️；COM 主备读写、交换、手调检测和机模兼容仍须按原任务验证。未新增任务编号、未调整开发顺序、未修改任何完成勾选。44 个模块保持 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 个追踪项保持 ☑️ 0、🔄 30、⚠️ 1、☐ 109。

**本次变更**　只更新 DECISIONS、ARCH_203_HANDOFF、DEVELOPMENT_STATUS、CHANGELOG 和 HANDOFF；没有修改代码或频率数据，没有运行测试。后续窗口应先读取本节及最新 ARCH-203 设计决议。


<a id="r0207-user-selected-flights"></a>
## 2026-12-17 · R02.07 · 取消固定八条航线，改为用户自由选择实机测试

**用户决定**　原 R02.07-B01 的八条固定测试路线全部取消。用户将在 MSFS 2024 游戏内自行选择想飞的路线进行测试，不再要求按大兴—济南、大兴—长沙、首都—大兴等预设路线完成测试。

**当前执行规则**
- B01 已取消，不再是活跃测试批次，不设 8 条固定路线的验收分母，也不作为开发前置条件。
- 用户每次在模拟器中自行选择实际飞行计划；实机测试记录以当次实际计划、模拟器环境和运行证据为准。
- R02.07 通用航线能力仍保留：解析用户实际计划，核对航点、航段、逐段责任席位和项目原创频率。
- 路线未覆盖、导航数据不足或频率未审核时必须如实提示；不猜测、不伪造，不把缺项说成通过。
- 取消固定八条路线不等于取消航线覆盖功能、全国原创区调网络、机场映射或实机验收。

**历史记录**　原八条 B01 请求只作为取消前的历史记录保留，不再计数。此前文档中的“B01 精确路线 0/8、实机 0/8”均为历史状态；本决议生效后不再作为当前进度指标。

本次仅更新文档，不改代码、不新增功能编号、不改变 44 个模块和 140 个追踪任务的完成状态。

<a id="user-approved-product-principles"></a>
## 2026-12-17 · 用户确认产品原则：用户专注飞行，软件处理技术问题

**用户决定**　用户明确同意：不再要求用户逐项决定机场编号、机场席位合并、全国区调划分、AIRAC 数据兼容或备用管制。上述事项全部由项目内部完成。产品应避免让用户在游戏中处理故障、冲突和技术配置。

**当前执行规则**
- 正常游戏不主动制造故障、转频失败、数据冲突或故障模拟玩法；故障注入仅用于隔离自动化测试。
- 机场编号稳定且不因目录排序变化；机场职责默认独立，通信组按明确项目规则审核共享；全国终端区和 ACC 网络由项目原创设计。
- 支持的 AIRAC / 导航数据版本由软件自动识别、映射和标准化，保持用户当前有效计划的航路意图，不静默篡改航路、不伪造未知航点、不要求用户手动选择技术版本。
- 正常转频默认全自动；恢复和安全降级留在后台。备用席位必须已审核、已授权且当前有效。
- 正常界面隐藏内部技术细节。只有外部环境实际限制当前功能时，才显示简短状态，不要求用户诊断或配置。
- 飞行员始终拥有最高控制权。

**可靠性边界**　发布前目标为消除已知软件缺陷和未解决的数据冲突，并通过自动化、集成、兼容性和实机测试验证。无法承诺 MSFS、Windows、网络或第三方机模永远没有外部故障；软件必须自动恢复或安全降级，不得伪造数据或将排障责任交给用户。隔离测试可以模拟故障，但不得将故障注入正常游戏流程。

**架构决议状态**　ARCH-201 至 ARCH-204 与 AIRAC 兼容不再等待用户逐项确认；按上述产品原则由项目内部完成设计、实现和验收。此前阶段二送审文档中的“等待用户确认五项方案”均视为历史状态，以本节为准。

**项目状态**　本次只更新文档，不改代码、不新增任务编号、不改变 44 个模块或 140 个追踪任务的任何勾选，不改变当前阶段三及原清单开发顺序。当前原任务仍按最新开发状态和交接记录执行。

<a id="r0109-event-journal-persistence"></a>
## 2026-12-17 · MOD-01 / R01.09 · 本地持久化事件历史离线子任务

**实现**　新增可选 IAtcSessionEventJournalSink、AtcSessionEventJournalFileStore 和 AtcSessionEventJournalPersistenceStatus。Host 可注入本地目录；每个 ATC 会话追加到独立版本化 JSONL 文件。支持列出会话摘要及按会话读取完整事件历史。事件包含现有通话、管制回复、复诵、纠正、阶段和席位交接记录。

**保护**　严格校验 GUID 身份、单调序号、非递减 UTC 时间戳、重复事件 ID、字符串枚举、JSON 重复字段、UTF-8、事件/会话容量及完整换行。损坏或截断文件整段拒绝，不返回部分历史。持久化失败不会中断 ATC 会话；会话状态标为 Degraded，停止继续向该会话存储写入，内存日志继续工作。

**代码与验证**
- 初始实现：[139e26e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/139e26e2249fd8d2a107221d6453b8c7275d266d)。
- 追加顺序、重复 ID、时间戳和容量边界修正：[b072ace](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/b072ace2f1642b9d0f8f0c5a7172aafa7c81de8b)。
- 精确 GitHub Actions：[49925208700](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49925208700) 已通过 Ubuntu Release/Core 全量和 Windows 定向事件日志测试。

**未完成边界**　当前没有生产 Windows Host，故存储尚未在最终桌面应用中默认启用。搜索、导出、保留策略、加密和 UI 查询仍未完成；无云备份、无 MSFS 写入、无实机测试。本子任务不代表 R01.09 或 MOD-01 完成。

**项目统计**　44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。没有新增任务编号或改变完成勾选。下一轮继续原清单中不依赖用户电脑的工作；实机和 Host 依赖继续单独保留。


<a id="r0109-call-readback-history"></a>
## 2026-12-17 · MOD-01 / R01.09 · 通话与复诵历史查询

**本轮代码**　[提交 e93286c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/e93286c9460924d31a4c3a56a8ad28b9e30dac8e)。

**新增能力**
- `AtcSessionEventJournalFileStore.ReadCallHistory(sessionId)`：用相关 ID 配对飞行员通话和管制回复；按原始序号排列。若飞行员通话已保存但回复尚未保存，仍保留该条记录并把回复字段留空。
- `ReadReadbackHistory(sessionId)`：完整返回复诵模式变化、指令分配、等待触发、复诵分发/拒绝、核验和中文纠正事件。
- 查询结果均为只读集合。空/重复关联编号、无原始通话的管制回复、回复早于原始通话及大小写不同的重复 JSON 字段均拒绝。
- 所有查询先执行完整会话文件校验，不绕过已有身份、序号、时间戳、格式和截断检查。

**精确验证**　[GitHub Actions 49926746688](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49926746688) 全部通过：Ubuntu Release/Core 553/553；Windows 定向事件日志 14/14；无失败、无跳过。

**未完成边界**　生产 Windows Host 接线、UI 查询界面、文本搜索/导出、记录保留策略、加密和 MSFS 2024 实机验证仍未完成。不能把本轮离线 Core 查询能力等同于完整 R01.09 验收。

**清单状态**　R01.09 / MOD-01 继续 🔄；44 模块仍为 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 项仍为 ☑️ 0、🔄 30、⚠️ 1、☐ 109。无新任务编号、无完成勾选变化。下一步仍按 R01.09 原要求推进 Host/界面集成；依赖用户电脑或 MSFS 的部分继续后置，不要求用户排障。

<a id="r0109-search-export"></a>
## 2026-12-17 · V2 阶段三 · MOD-01 / R01.09 · 通话搜索与事件导出

**本轮代码提交**：[a7719fc](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/a7719fcfce019f4ede59617a1cc974f2e5957a4a)。只在原仓库 `main` 分支提交，没有创建分支或新仓库。

**新增 Core 能力**
1. `SearchCallHistory(AtcCallHistorySearchQuery)`：跨全部会话或指定会话搜索；支持呼号精确匹配（忽略大小写）、飞行员/管制文本包含匹配、管制席位、起止 UTC 时间过滤；默认 500 条、上限 10,000 条；最新通话优先，返回只读结果。
2. `WriteSessionJsonLines(sessionId, destination)`：导出完整且经过验证的版本化 JSONL 事件历史；源日志不被修改；目标流由调用方负责关闭。
3. 数据保护：时间边界必须为 UTC，拒绝倒置时间范围、非法过滤条件和越界结果数；搜索遇到任何损坏或截断会话时整体失败，不返回部分结果；导出先完整读取并验证，再写目标流。

**精确验证**：[GitHub Actions 49928813622](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49928813622) 已完成并成功。Ubuntu Release/Core 全量测试 559 通过、0 失败、0 跳过；Windows 定向事件日志测试 20 通过、0 失败、0 跳过。两个 CI job 均成功。此前 CI 曾发现本地时区依赖的测试假设，已改为明确 +08:00 偏移并由最终 CI 验证通过。

**本轮文件**
- `src/ChineseAiAtc.Core/Models/AtcSessionEventJournalModels.cs`
- `src/ChineseAiAtc.Core/Services/AtcSessionEventJournalFileStore.cs`
- `tests/ChineseAiAtc.Core.Tests/AtcSessionEventJournalPersistenceTests.cs`

**未完成边界**：生产 Windows Host 尚未建立/接线；UI 搜索和导出操作、记录保留策略、静态数据加密及 MSFS 2024 实机验证仍未完成。当前交付是 Core API，不代表完整桌面产品验收。R01.09 / MOD-01 继续 🔄，不得打勾。

**项目统计**：44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。无新增编号、无完成状态变化。

**下一步**：继续原清单 MOD-01 的安全许可校验 R01.10 离线 Core 子任务；R01.09 的 Host/UI 集成仍归入桌面产品集成范围，后续在 Windows Host 建立后接线，不用空界面冒充完成。


<a id="r0110-clearance-gate"></a>
## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 确定性安全许可审核门

**代码提交**：[7823e6c](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/7823e6cc0a62391ea4463fdeead3247f3bfe8d64)。

**实现**
- 新增结构化 `OperationalClearanceProposal`、可信上下文和证据快照、`IOperationalClearanceEvidenceProvider`、`OperationalClearanceGate`。
- 支持推出、滑行、起飞、着陆四类候选。
- 校验会话、呼号、机场、席位、飞行阶段；要求活动电台已核实和 UTC 证据新鲜度（默认 5 秒）。
- 推出要求机位周边清空且推出路线有效；滑行要求路线有效且跑道穿越不需要许可或已有授权；起飞/着陆要求跑道匹配且空闲、气象在许可范围、交通间隔已确认。
- 缺少证据提供器、空证据、异常、过期/未来数据、未知状态或上下文不一致均拒绝。
- 结果只有 `ValidatedForControllerReview`，仅可呈交管制员复核；不代表许可已发出，不调用 TTS、COM 或 SimConnect。
- AI/NLU 不得作为可信证据提供器。当前尚无生产证据提供器，默认无提供器时所有候选 fail-closed。

**精确验证**：[GitHub Actions 49930834125](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49930834125) 成功：Ubuntu Release/Core 575/575；Windows 定向许可审核 16/16；两项 job 均成功。

**未完成**：生产证据提供器、AtcSession/事件日志接线、Host 用户界面及真实 MSFS/COM 兼容性验收。R01.10 / MOD-01 继续 🔄，不得打勾。

**项目统计**：44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。无新增编号、无完成状态变化。

**下一步**：在原 R01.10 范围内，将许可审核结果接入 AtcSession 和可持久化审计事件，再由 Host 提供受信任的模拟器/项目数据证据。没有可靠证据时继续保持拒绝，不允许 AI 绕过审核。



<a id="r0110-session-audit"></a>
## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · AtcSession 接线、持久化审计与证据新鲜度

**代码提交**：[6c7758b](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6c7758b13d4211231cfd71b4e10d4ffc4a4873eb)（会话接线）；[90325ec](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/90325ec3093eca3b53590f36decefa4beb5e34f2)（证据新鲜度修正）。均提交到原仓库 `main` 分支。

**实现**
- AtcSession 可注入 `OperationalClearanceGate`；未注入时默认使用无证据提供器的审核门，所有需要证据的申请 fail-closed。
- `ReviewOperationalClearanceAsync` 使用会话内部的 SessionId、Aircraft.Callsign、ActiveStation 和 CurrentFlightPhase 形成可信上下文；机场 ID 由 Host/模拟器适配器传入，不能由 NLU 编造。
- 申请事件与完成/取消事件使用同一个关联 ID；完成事件记录结构化候选、审核状态、拒绝原因、证据快照 ID 和结构有效的完整证据快照。
- 异步取证期间如会话呼号、当前席位或飞行阶段变化，即使审核门原先返回通过，也会强制降级为拒绝。
- 新增 `ReadClearanceReviewHistory(sessionId)`。
- 本地 JSONL schema 升级为 V2，继续读取历史 V1 文件；新写入和导出使用 V2。
- 证据新鲜度以证据提供器返回后的决策时刻核验，计入异步取证耗时；取证期间超过有效期的快照拒绝通过。
- 正向结果仍只有 `ValidatedForControllerReview`，不会签发许可、播放语音、调谐 COM 或写入 MSFS。

**精确验证**
- [GitHub Actions 49934211075](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49934211075) 成功：Ubuntu Release/Core 581 通过；Windows 会话审核定向测试 5/5；完整 Windows job 成功。
- [GitHub Actions 49934924009](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49934924009) 成功：Ubuntu Release/Core 582 通过、0 失败、0 跳过；Windows 许可审核 17/17、会话审核 5/5、持久化日志 21/21；完整 Windows job 成功。

**修改文件**
- `.github/workflows/dotnet.yml`
- `src/ChineseAiAtc.Core/Models/AtcSessionEvent.cs`
- `src/ChineseAiAtc.Core/Models/OperationalClearanceModels.cs`
- `src/ChineseAiAtc.Core/Services/AtcSession.cs`
- `src/ChineseAiAtc.Core/Services/AtcSessionEventJournalFileStore.cs`
- `src/ChineseAiAtc.Core/Services/OperationalClearanceGate.cs`
- `tests/ChineseAiAtc.Core.Tests/AtcSessionClearanceReviewTests.cs`
- `tests/ChineseAiAtc.Core.Tests/AtcSessionEventJournalPersistenceTests.cs`
- `tests/ChineseAiAtc.Core.Tests/OperationalClearanceGateTests.cs`

**未完成边界**：生产证据提供器尚未实现，Windows Host/UI 尚未接线；尚无 MSFS/COM 实机验收。日志存储仍为可选注入，最终桌面产品默认目录、保留策略和加密仍待 Host 集成。R01.10 / MOD-01 继续 🔄，不得打勾。

**项目统计**：44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。无新增任务编号或完成状态变化。

**当前证据源边界（后续开发必须遵守）**
- `AirportStandClassifier` 只识别机位类型；`JetwayAttached` 当前固定为未知。它不测量机位周边是否清空，不能据此批准推出。
- `OfflineTaxiRoutePlanner` 使用经审核的静态滑行图。图中的 `ClearOfTraffic` / `ClearOfRunway` 是图输入的审核标记，不是当前实时交通传感器读数，不能直接当作当前交通间隔证明。
- `LiveAirportFacilityReceiver` 提供机场静态设施几何（跑道、滑行点、停机位、廊桥等），不提供当前跑道占用或飞机间隔。
- 当前 `LiveAirportBridgeHost` 遥测包含本机飞机的位置、高度、速度、地面状态、航向/航迹、模拟速率、暂停状态、气压/气压设置和 COM 状态；目前没有周边 AI/多人飞机清单，也没有足够的风、能见度、云底和跑道占用数据。
- 因此，现有静态机位/滑行图和本机遥测不能拼凑成完整的安全许可证据。缺少动态数据时继续拒绝，禁止用默认值或推测补齐。

**下一步**：先扩展官方 SimConnect Bridge 与 Host 的可信实时数据接收，获取带时间戳和新鲜度的周边交通/飞机位置及所需气象数据，再映射跑道占用、交通间隔和运行天气状态；随后实现生产 `IOperationalClearanceEvidenceProvider`。不把静态设施数据冒充实时占用，不绕过审核。




<a id="r0110-weather-telemetry"></a>
## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · Bridge 环境天气观测扩展

**代码提交**：[87a3843](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/87a3843c7f986515910c1c42e2238abc4e083f14)。随后修正 SimConnect 布尔测试断言：[3f50902](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/3f5090240ba5c21d93ef766fa15fd73b5832cb6d)。

**精确验证**
- [.NET CI 49941076053](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49941076053) 成功：Ubuntu Release/Core 586/586；Windows 完整 job 成功，其中 `LiveAirportBridgeHostTests` 14/14、许可审核 17/17、会话审核 5/5、持久化日志 21/21。
- [SDK CI 49941076071](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49941076071) 成功：Linux/Windows 可移植组件测试与机场扫描恢复测试均通过；新增天气字段校验测试通过。

**本轮实现**
- 扩展官方 SimConnect Bridge 天气定义：在已有气压字段之外，增加环境风速、风向、环境粒子可见度、环境温度、降水率和降水状态掩码。
- 每个天气样本携带采样位置、Bridge 单调采样时刻和样本年龄；天气独立于本机位置遥测采集。
- 新增可移植 `sdk/weather.hpp` 范围校验。各字段独立验证；非法、未知或越界值保持 null，不使用默认值。
- `LiveAirportBridgeHost` 新增强类型 `LatestWeather`，绑定 Bridge 进程实例、generation、telemetry sequence，并检查样本坐标和年龄；Host 使用本机单调时钟继续计算样本年龄。进程停止、遥测过期、换代或当前行没有天气样本时清除旧天气。
- 新增 Linux/Windows 可移植天气解析测试及 Host 管道接收测试。

**必须保留的限制**
- `AMBIENT VISIBILITY` 是 MSFS 文档定义的环境粒子可见度，不是机场气象能见度或 RVR。
- 风、温度、压力和降水数据采样于用户飞机当前位置；飞机离开机场时不能当作该机场天气。
- 本轮不提供 METAR、RVR、云底、跑道天气、跑道占用或周边交通；不据此生成 `WeatherOperationalStatus.WithinLimits`。许可门仍 fail-closed。
- 本轮仅新增 Bridge 源码与离线协议/Host 测试；官方 SDK 原生 Windows 编译和 MSFS 实机采样尚未完成。

**修改文件**
- `sdk/weather.hpp`
- `sdk/weather_test.cpp`
- `sdk/bridge.cpp`
- `sdk/README.md`
- `.github/workflows/sdk-portable-tests.yml`
- `src/ChineseAiAtc.Core/Services/LiveAirportBridgeHost.cs`
- `tests/ChineseAiAtc.Core.Tests/LiveAirportBridgeHostTests.cs`
- `docs/API_REFERENCE.md`
- `docs/TESTING.md`
- `docs/CHANGELOG.md`
- `docs/DEVELOPMENT_STATUS.md`
- `docs/HANDOFF.md`
- `PROJECT_MASTER.md`

**项目统计**：44 模块 ☑️ 0、🔄 9、⚠️ 1、☐ 34；140 追踪项 ☑️ 0、🔄 30、⚠️ 1、☐ 109。无新增任务编号或完成勾选。R01.10 / MOD-01 继续 🔄。

**下一步**：在同一 Bridge/Host 数据链路中实现 SimConnect 附近飞机对象枚举，先可靠输出有边界的原始飞机位置样本和完整性标记，再考虑交通间隔算法。未收到完整且新鲜的飞机数据时，不认定交通已分离。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 周边飞机采集首轮

**本轮代码范围**：sdk/traffic.hpp、sdk/traffic_test.cpp、sdk/bridge.cpp、LiveAirportBridgeHost.cs 和 Host 管道回归。按 SDK dwentrynumber/dwoutof 组装 100 km 内飞机对象快照，单批最多 256 个目标。

**输出契约**
- trafficTarget：目标位置/运动/身份字段、临时 object ID、entry number、reported count、request ID、generation、base telemetry sequence 和 Bridge 接收时间。
- trafficSnapshot：expected/received/target/user/invalid/duplicate 计数、enumerationComplete、complete、truncated、protocolError 和 reason。
- Host LatestTraffic：绑定本进程实例、generation 和 request ID；仅保留五秒内摘要。Host 发现漏行或字段不合法时会把本来完整的 Bridge 摘要降为不完整。
- ExpectedCount=null 表示无响应/未知，不能解释为零架飞机。部分目标只可诊断或显示，不能作为交通间隔证据。

**代码提交链**：[ac53f83](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/ac53f83a524756d4ce718a4e222fac9019848575) Bridge 枚举与 C++ 批次校验；[c027fe9](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c027fe9dc70c6ce184d49926f29074ec6e4826a5) Host 接收；[2f670f5](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/2f670f567f995b9052fe15e3a650c79b79168b4d) Host 回归；[6058023](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/6058023c82eff938e72333e20e8d3d0e91f6bfa9) 严格 JSON/代次校验；[fdb9f2e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/fdb9f2eb30cb31ab9e47406ccd7ffc87a1e323bb) 请求 ID 隔离及失败退避；[c05d448](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/c05d44866f3a1e3fc09bb59167d48c809f93ac93) 修正垂直速度单位。代码验证基线：c05d44866f3a1e3fc09bb59167d48c809f93ac93；其后的 main 提交仅同步 DEVELOPMENT_STATUS、HANDOFF、TESTING、CHANGELOG 文档，没有改动运行时代码。

**精确 CI**：[.NET CI 49945652400](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49945652400) success（Ubuntu Core 全量、Windows 离线 Host/许可审核/审计及机场航线回归）；[SDK Portable CI 49945652513](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49945652513) success（Ubuntu + Windows/MSVC 便携测试，新增 traffic batch 测试通过）。

**验证边界**：Portable CI 不编译官方 SimConnect.h Bridge；没有运行 MSFS 2024 实机。不得把本轮标成 R01.10 或 MOD-01 完成。

**下一步**：先核对本轮 .NET 与 SDK portable CI；修复全部失败项。随后继续 R01.10：核对原生 SDK 定义/编译与实机返回行为；再基于新鲜且完整的目标样本实现确定性的交通间隔与跑道占用证据，最后接入生产 IOperationalClearanceEvidenceProvider。静态滑行图和本机位置仍不得代替实时周边交通。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 真地速航迹与交通冲突投影

**运行时代码基线**：0969d77f7c51b066afe87c3f2647049bfd92a049；其后的 main 提交仅更新文档，不改运行时代码。关键实现：Bridge/Host 真地速航迹与样本时刻链路（f74c1fb、6f9ddd1）；交通投影引擎（946be2d）；当前评估时刻投影回归（851f4c7）；覆盖半径保守边界（0969d77）。

**本轮完成**
- Bridge 使用 GPS GROUND TRUE TRACK radians，转为 degrees；移动目标缺航迹时不接受为有效样本；静止目标（≤1 kt）无航迹时使用零向量。
- 修正 VERTICAL SPEED 单位为 feet per minute；固定十个数值字段和 58 个 8 字节定义元素。
- Host 保存每个目标的 Bridge elapsed 采样时刻、样本年龄，以及 traffic request/observation elapsed；自机遥测对象增加 Host 单调接收时间。
- TrafficSeparationEvaluator 使用显式 TrafficSeparationPolicy，无默认最小间隔；核验完整/新鲜/同进程同代次样本、唯一自机、计数和时间；对全部飞机对计算水平和垂直冲突时间区间交集。
- 结果类型是 TrafficProjectionStatus，与放行审核的 TrafficSeparationStatus 分离。不能把 NoConflictWithinProjection 当成许可证据；当前没有生产提供器接线。
- 覆盖半径不足以支持最大验证相对速度、预测时域和请求至评估年龄时，结果保持 Unknown。

**精确 CI**
- [.NET CI 49976980373](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49976980373)：success，607 passed / 0 failed / 0 skipped；Windows 离线 simulation-pilot job 成功。
- [SDK Portable CI 49976674660](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49976674660)：success，Linux 与 Windows/MSVC 便携组件、扫描恢复测试成功。

**必须保留的边界**
- CI 没有使用官方 MSFS SDK 编译 sdk/bridge.cpp，也没有连接 MSFS 2024 实机；不能宣称 SimConnect 原生链路已实机验收。
- 枚举只覆盖当前 SimConnect SIMCONNECT_SIMOBJECT_TYPE_AIRCRAFT 返回的对象；没有证明所有外部多人联机提供器或地面车辆都在集合内。
- 当前投影是恒定地速航迹/垂直速度模型，不是法规间隔计算，不包含转弯、风场预测、复杂机动和所有外部流量。
- 测试阈值不是已批准的项目阈值，不得默认应用于生产。
- 尚无跑道占用、机场本地天气证据或生产 IOperationalClearanceEvidenceProvider；放行门保持 fail-closed。

**下一项开发**：实现跑道占用投影。先核验已审核机场设施批次中的 runway 行字段、跑道端标识、中心坐标、方向、长度和宽度；建立唯一跑道匹配和几何边界。只有设施身份可信、跑道匹配唯一、交通快照完整新鲜且目标位置/接地状态有效时才可判定“当前样本中发现占用”；任何缺项、歧义或过期都为 Unknown。静态滑行图不能替代动态跑道占用。随后再完善机场本地气象证据，最后才接生产证据提供器。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 跑道占用观测首轮（CI 通过）

**代码范围**：实现提交 [fd07bc7](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/fd07bc7b3f57d0f65bff356a424e0a16a65f1812)。新增 RunwayOccupancyEvaluator 与 RunwayOccupancyEvaluatorTests；加强 LiveAirportFacilityReceiver 的 runway 行几何和端标识校验；扩展设施接收测试夹具以覆盖多跑道机场；.NET Windows CI 新增跑道观测回归步骤。

**实现**
- 仅消费经 LiveAirportFacilityReceiver.TryBind 审核绑定的机场设施批次，并在每次评估时重新调用 Current(currentEvidence) 检查撤销和新鲜度。
- 跑道设施行必须与机场根记录声明的数量一致，索引唯一且完整；验证中心坐标、标高、heading、length、width、主/次端编号、designator 和关闭/起降标志。
- 将申请的跑道端编号与 primary/secondary 精确匹配；重复匹配、缺失、歧义或无效几何均为 Unknown。
- 使用 runway 中心、heading、length、width 建立几何矩形；大圆距离/方位投影为沿跑道和横跑道坐标，显式 margin 只由 RunwayOccupancyPolicy 提供。
- 同时检查用户飞机与 traffic targets。接地飞机在矩形内为 AircraftOnRunway；未接地但 AGL 不高于显式阈值为 LowAircraftWithinRunwayFootprint。
- 只有当整条跑道矩形及 margin 完全位于以用户飞机为中心的 traffic observation radius 内，并且 traffic/user/facility 同进程、同代次、完整、新鲜且时间对齐时，才可能给出负向观测。

**必须保留的语义边界**
- RunwayObservationStatus 与 operational RunwayOccupancyStatus 分离。
- NoSurfaceOrLowAircraftDetectedWithinObservedSet 仅表示本次完整 SimConnect 飞机对象集合中未检测到接地或低 AGL 飞机，不是 RunwayOccupancyStatus.Clear，不能填入许可审核证据。
- 高于低 AGL 阈值的飞机不计作地面/低空占用；地面车辆、所有外部多人联机提供器及静态地景车辆不在当前覆盖声明内。
- 目前未接入 IOperationalClearanceEvidenceProvider，不产生起飞/着陆放行；无真实生产间隔或低空策略阈值。
- [.NET CI 49991883433](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49991883433) 成功：Core 626/626；Windows RunwayOccupancyEvaluatorTests 19/19，完整 Windows simulation-pilot job 成功。
- [SDK Portable CI 49991883365](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49991883365) 成功：Linux、Windows/MSVC 便携测试及扫描恢复 job 均通过。
- 官方 SDK 原生 Windows 编译及 MSFS 实机采样仍未完成。

**下一步**：等待并核对本轮 .NET/Windows CI，修复全部失败项。通过后继续机场本地气象证据设计与验证；最后才把已独立验证的跑道、天气和交通证据组合进生产 IOperationalClearanceEvidenceProvider。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · 机场本地环境天气观测首轮（CI 通过）

**代码提交**：[9f4b94e](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/9f4b94e9af90735326179272f056ddc5c2d8782b)。

**本轮实现**
- Host 在 BridgeWeatherObservation 中保存 SampleElapsedSeconds；ReadWeather 校验 weatherAgeSeconds 与 elapsedSeconds - weatherObservedElapsedSeconds 的差值，超过容差时拒绝天气样本但保留普通遥测。
- 新增 AirportAmbientWeatherEvaluator 和 18 项离线测试；要求经审核的当前机场设施 evidence、天气与自机遥测同进程/同代次/同序号、样本新鲜、用户飞机接地且低于显式 AGL 阈值、天气采样点接近自机并位于机场参考坐标半径内。
- Windows CI 新增 AirportAmbientWeatherEvaluatorTests 定向步骤。
- 输出仅为 LocalAmbientSampleAvailable 或 Unknown，不映射到 WeatherOperationalStatus.WithinLimits。

**官方接口边界**
- MSFS 2024 SimConnect API 将 WeatherRequestObservationAtStation、WeatherRequestInterpolatedObservation 等天气请求函数标为 deprecated；不使用它们作为受支持依赖。
- AMBIENT 天气 SimVar 按用户飞机位置计算，无法据此宣称可查询任意机场坐标。
- AMBIENT VISIBILITY 是粒子能见度，不是 METAR 能见度或 RVR。当前没有 METAR、RVR、云底或正式机场地面天气证据。

**安全边界**：用户飞机不在机场附近、未接地、样本过期、序号不一致、机场证据撤销或样本时间不一致时必须 Unknown。LocalAmbientSampleAvailable 只是机场附近的地面环境观测，不是天气放行标准，也不接入生产许可门。

**验证**：本轮精确提交 CI 全部通过：[.NET CI 49993348125](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49993348125) 成功，Core 645/645；Windows LiveAirportBridgeHostTests 20/20、AirportAmbientWeatherEvaluatorTests 18/18，完整 Windows simulation-pilot job 成功。[SDK Portable CI 49993348173](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49993348173) 的 Linux、Windows/MSVC 便携测试及扫描恢复 job 全部成功。前一轮跑道观测也已通过 [.NET CI 49991883433](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49991883433)（Core 626/626、Windows runway 19/19）。这些均为离线测试，不等于 MSFS 实机验收。

**下一步**：核对本轮 .NET/Windows CI。通过后，研究 MSFS 2024 中受支持的机场级 METAR/RVR/云底来源；若无可信来源，生产天气证据继续 Unknown，不调用已弃用的天气请求 API，不把环境粒子能见度当作 RVR。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · METAR/SPECI 解析器首轮（CI 通过）

**代码提交**：[f4f9c9d](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/f4f9c9dc596bdf115752a4a100ceb6c9f4a29ed7)。

**代码范围**：新增 MetarReportParser 与 24 项 MetarReportParserTests；.NET Windows CI 增加 METAR 解析专项步骤。

**解析能力**
- 解析 METAR/SPECI 头、ICAO 站点和 DDHHMMZ；兼容 provider 只返回站点+时间的原始文本。
- 解析风、阵风、可变风向、米/英里能见度、CAVOK、RVR、天气代码、云层/云底、温度/露点、QNH/Altimeter 和 RMK。
- 保留 M/P 限值、RVR 米/英尺、可变 RVR 与 U/D/N 趋势。
- 未识别 token 不猜测，保留在 UnparsedTokens；缺失字段保持 null。

**来源调查**
- MSFS Coherent call index 列出 GET_METAR_BY_IDENT 和 GET_METAR_BY_LATLON；相关 listener 文档标记为 Work In Progress，未给出稳定的参数/返回 schema。
- 暂时不调用该 API，也不接入外部天气源。它是候选的模拟器内数据入口，必须在 MSFS 2024 实机验证 listener 注册、返回对象结构、metarString、更新频率和与 .NET Host 的传输方式后才可实现。
- Parser 只接受原始文本，不解析 DDHHMMZ 的年月，也不判断报告新鲜度；不产生 WeatherOperationalStatus.WithinLimits。

**验证**：本轮 [.NET CI 49996203126](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49996203126) 成功：Core 669/669，Windows METAR parser 24/24、Host 20/20，完整 Windows simulation-pilot job 成功。前置机场附近 ambient weather CI 也通过（Core 645/645、ambient evaluator 18/18）。SDK Portable CI 49996203017 在提交 5b9bd6ef1db1b971a20453467fb1583a751cb6bc 上成功：Linux、Windows/MSVC portable component 与 scanner-recovery 全部通过。

**下一步**：先实现 DDHHMMZ 的 UTC 日期解析与报告新鲜度检查（必须拒绝未来时间、非法日历日期和过期报告）；随后设计隔离的 Coherent METAR source adapter 与 panel-to-Host transport。Coherent listener 的参数/返回 schema 仍需 MSFS 2024 实机核验。未实机确认前，机场 METAR/RVR/云底仍保持 Unknown，不把解析器输出直接接入放行审核。

## 2026-12-17 · V2 阶段三 · MOD-01 / R01.10 · METAR UTC 日期与新鲜度首轮

**代码提交**：timestamp resolver 与 freshness evaluator 已提交，当前验证目标为 [cbfd5cd](https://github.com/lzsg158/Chinese-AI-ATC-Pro/commit/cbfd5cd12153975bf2c71d82909a5405b1b47819)。

**实现**
- 新增 MetarReportTimestampResolver：根据 DDHHMMZ 在 UTC 前一月、本月、后一月寻找最近的有效日历时刻；支持月末和…59184 tokens truncated…项完成：自动阶段应用接线（HostFlightAutomationCoordinator，手动优先暂停）、自动交通准入（仅可信来源、歧义/容量拒绝）、可信初始席位（InitialStationAssignmentService，无可信数据不猜）、跨进程飞行身份/会话恢复（FlightIdentityJournalFileStore，损坏 fail-closed）。新增 Core 24 项、Host.Core 14 项测试。
- R17.01：合入芝芝台账导入冲突校验（bundle 提交 `51caf14`），新增 5 项测试；真实设施映射仍 0/270，R17.01 保持 🔄。
- 合并后本地 Core **1198 通过 / 0 失败 / 1 既有 Inconclusive**、Host.Core **117/117**、Python **11/11**。Windows 验证 TeamCity Cloud。
- 实机边界：Bridge 真遥测管线接线、WPF 开关界面、MSFS 多机验收、真实重启场景未做。R01.04 是否打勾待用户决定；统计暂不变：模块 4/16/1/23，追踪项 20/47/1/72；电脑验证 0/19，完整验收 0/44。

## 2026-12-23 · MOD-01 / R01.04 打勾

- 用户明确决定 R01.04 按离线完成范围打勾 ☑️。实机边界保留记录：Bridge 真遥测管线接线、WPF 开关界面、MSFS 多机验收、真实重启场景未做，属电脑验证（0/19）与完整验收范围，不因打勾冒充完成。
- 开发统计更新：44 模块 ☑️ 4、🔄 16、⚠️ 1、☐ 23；140 追踪项 ☑️ 21、🔄 46、⚠️ 1、☐ 72。电脑验证 0/19，完整产品验收 0/44。

## 2026-12-23 · MOD-02 / R17.02 + R17.03 + V02 离线子步

- R17.02 地景来源及可用性：来源记录/校验/冲突降级/覆盖统计，270 机场如实全未知；新增 6 项测试。保持 🔄。
- R17.03 几何能力（芝芝 bundle `df83797`）：校验与 readable/partial/unknown 分级，270 行全 unknown；新增 7 项测试。保持 🔄。
- V02 机坪独立记录（旁聊 bundle `36660a6`）：APRON/GND 合并一致性校验与机坪覆盖统计；新增 7 项测试。保持 🔄，实机来源未验证。
- 合并本地 Core **1218 通过 / 0 失败 / 1 既有 Inconclusive**、Host.Core **117/117**、Python **11/11**。Windows 验证 TeamCity，通过后才考虑打勾。
- 统计不变：模块 4/16/1/23，追踪项 21/46/1/72；电脑验证 0/19，完整验收 0/44。

## 2026-12-23 · R17.04 + R04.01 + R04.04 离线子步

- R17.04 区调按飞行计划航路逐段交接（长沙→武汉→郑州→石家庄→北京直达链，绕远拒绝）；新增 7 项。保持 🔄。
- R04.01 自机目标与飞行条（芝芝 355399b）；新增 7 项。保持 🔄。
- R04.04 飞行参数与航迹记录（旁聊 51344d1）；新增 11 项。保持 🔄。
- 合并本地 Core **1243 通过 / 0 失败 / 1 既有 Inconclusive**、Host.Core **117/117**、Python **11/11**。TeamCity 验证通过前不打勾。
- lin 更正：航路点冲突要全自动替代并明说（MOD-14 设计），开发派工必须先问 lin。
- 统计不变：模块 4/16/1/23，追踪项 21/46/1/72；电脑验证 0/19，完整验收 0/44。

- 2026-12-24 R01.04 真实入口接入提交 fb8129e，TeamCity Run #12 Success（Host.Core 127/127，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/25）。电脑验证仍 0/19。
- 2026-12-24 R04.07 跑道占用及地空冲突提交 1f09da3，TeamCity Run #14 Success（Host.Core 132/132，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/29）。R04.07 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 R14.04 ATIS 播放 Host 入口离线提交 96bbed7，TeamCity Run #15 Success（Host.Core 136/136，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/31）。真实音频/语音未接，R14.04 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 R04.06 审核修复（芝芝只读对抗审核两条中等+四条低）：跑道与着陆许可证据来源改受信白名单（TrustedSimulator/OperatorConfirmed，随便填的来源按未知/无许可）；稳定门以上继续进近附带未稳定原因、话术降级明说不得着陆；跑道占用门上硬警告、门下及高度未知仍必复飞；复飞无高度时按公布复飞程序话术、不编造高度；协调器空航空器标识统一拒绝不抛空引用。交接塔台不等于落地许可。R04.06 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 R04.06 审核修复提交 47964b1，TeamCity Run #16 Success（Host.Core 137/137，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/33）。R04.06 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 V06 进近排序离线判定+Host入口合入（复用 R04.07 进近记录与 90 秒最小落地间隔，按预计落地时间排序、间隔不足累计延后建议、排序明说不是着陆许可，来源白名单/时效/绑定 fail-closed，手动经协调器）。新增 Core 12 项、Host 入口集成 4 项。Bridge 无真实进近 ETA 数据、界面未调用、实机未验。V06 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 V06 进近排序提交 0003cc6，TeamCity Run #17 Success（Host.Core 141/141，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/35）。V06 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 MOD-07/08 三项离线入口合入：R04.08 语音雷达引导（R04.05 校验后中文文本入统一音频队列，优先级/过期/同通道防重叠，来源白名单/时效 fail-closed，默认适配器如实未播放 ActuallyPlayed=false）；V07 可选自动驾驶联动（默认关闭、飞行员显式开启才联动，手动操作/接管立即解除，数据不可信/过期拒绝，指令模型明说未执行）；R04.09 统一接管协调（Core 注册表为权威状态，传播到已接入协调器的既有 SetPilotTakeover，手动功能保留，恢复自动须显式确认，未接入协调器逐名列出不冒充已停）。新增 Core 20 项、Host 入口集成 10 项。真实 TTS/自动驾驶/Bridge 数据、界面调用、实机均未接未验。R04.08/V07/R04.09 保持 🔄 不打勾；统计更新为模块 ☑️4/🔄19/⚠️1/☐20、追踪项 ☑️21/🔄55/⚠️1/☐63，电脑验证仍 0/19。
- 2026-12-24 MOD-07/08 提交 b7dca07，TeamCity Run #18 Success（Host.Core 151/151，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/37）。R04.08/V07/R04.09 保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 MOD-09/10 六项离线入口合入：R05.01 地图图层组装（跑道/滑行道/机坪/机位图层、缩放平移状态、图层开关，无可靠几何空图层标注不编造坐标，WPF 真渲染未接）；R05.02 地景来源识别（默认/第三方一致才认定，冲突/未知降级不猜）；R05.09 按可靠几何重算（新几何重算滑行路线、旧路线失效标注，不可靠拒绝重算保留旧值标注失效）；R05.06/R05.07/R05.08 游戏内引导离线模型（绿色箭头方位/距离、HUD 文本、滑行道名/转弯/等待点/偏航判定，位置过期或不可信拒绝引导，默认如实未显示 ActuallyDisplayed=false）。新增 Core 9 项、Host 入口集成 5 项。真实几何/位置数据、WPF 与游戏内渲染、实机均未接未验。六项保持 🔄 不打勾；统计更新为模块 ☑️4/🔄20/⚠️1/☐19、追踪项 ☑️21/🔄61/⚠️1/☐57，电脑验证仍 0/19。
- 2026-12-24 MOD-09/10 提交 8ac9f0b，TeamCity Run #19 Success（Host.Core 156/156，OFFICIAL_SDK_NATIVE_BUILD=PASS，LIVE_MSFS_VALIDATION=NOT_RUN，https://lzsg158.teamcity.com/pipeline/ChineseAIATCPro_ChineseAiAtcPro/39）。六项保持 🔄 不打勾，电脑验证仍 0/19。
- 2026-12-24 MOD-12/14/15 十一项离线入口合入：R06.01/R06.03 SimBrief 离线解析（未授权/过期/撤销拒绝读取，凭据只存引用不入日志，合成样本标注，字段缺失标注不猜，未接真实网络 ActuallyFetchedFromSimBrief=false）；R06.05/R06.06/R06.07 AIRAC 兼容（周期不一致冲突提示不静默选边，航点缺失明说，单一替代自动替换并明说替了什么，多候选须飞行员确认，无候选保留原航点不伪造）；R07.01–R07.06 机模兼容（默认/付费/修改版分类，FMS/电台/自动驾驶/襟翼/起落架/状态检测能力档案，未知按不可用，单项缺失隔离降级不拖停 ATC，付费授权不绕过、修改版未核实降级）。新增 Core 11 项、Host 入口集成 3 项。真实 SimBrief 网络、真实导航数据、实机均未接未验。十一项保持 🔄 不打勾；统计更新为模块 ☑️4/🔄23/⚠️1/☐16、追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证仍 0/19。另修 CI 过滤器：Host 测试类不在 Core.Tests 工程，原 Host 类过滤无匹配，已移除（Host.Core 全量运行覆盖）。

## 2026-12-24 · MOD-12/14/15 审查整改第一批

- R06.01/R06.03：新增 SimBrief 官方 latest OFP HTTPS 读取适配器，显式用户操作和同意、无密码、固定端点、取消/超时、禁 DTD、有限响应大小；WPF 主窗口按选定会话打开预览。原文航路 token 不充作已解析导航点；非法 AIRAC 明示未知；异步结果会话代次变化时拒绝。仅预览、不激活、不写电台。公开接口并非账号所有权认证；真实账号网络待验证。
- R06.05–07：三来源独立周期、逐出现位置导航身份与航段证据；新旧周期可兼容，名称列表不能冒充证据，替代歧义/身份冲突/航段缺失整条原计划保留，非连续重复保留。实际导航适配器、可信映射及区调接线仍待开发。
- R07.01–06：未知及缺档机模保留基础 ATC，免费第三方分类，通用接口能力和受保护专用能力隔离；真实机型探测和实际功能控制仍待开发/实机。
- 新增/改写离线回归及 Host 会话预览入口；TeamCity 尚待本提交验证，未执行实机；11 项仍为 🔄，不改变既有开发统计与电脑验证清单。

## 2026-12-24 · MOD-12 / R06.01、R06.03 飞行计划接入第二批

- Host SimBrief 网络/离线预览统一经 ReviewPreview：绑定当前航空器键、会话 ID，复用航司目录呼号标准化，呼号不一致拒绝导入预览，不覆盖原会话。读取既有机场目录及 MSFS 映射账本，复用两个验证器；仅唯一已审核设施 ICAO 可转换为项目机场 ID。WPF SimBrief 窗口显示起降及备降匹配结果。未匹配保留预览，不能激活；账本身份匹配不等于当前地景可用。
- 新增跨呼号与未审核/异常账本回归，尚待对应 TeamCity 构建结果。现有映射 0/270，真实航路解析、AIRAC 适配、自动区调责任、机模探测及实机仍未完成；11 个追踪项继续 🔄，统计不变。未新增清单编号。

## 2026-12-24 · CI 平台统一

- lin 确认 TeamCity 为唯一正式自动构建与验收平台。CircleCI 工作流在仓库配置中禁用（`when: false`），保留历史测试定义及共享 SDK 构建脚本，不删除测试、不降低 TeamCity 验收标准。历史 CircleCI 结果仅作历史记录。
- CircleCI 服务端项目连接未解除，可能仍产生空流水线或旧任务通知；已启动的任务不受本提交影响。TeamCity 最新提交验收结果需独立核实，不提前标记通过。

## 2026-12-24 · MOD-12 / R06.03 航路语法解析（离线子范围）

- 新增 `SimBriefRouteParser` 与结构化航路模型：`SimBriefRouteElementKind`、`SimBriefRoutePointKind`、`SimBriefProcedureKind`、`SimBriefRouteRestriction`、`SimBriefRoutePoint`、`SimBriefRouteElement`、`SimBriefRouteLeg`、`SimBriefProcedureReference`、`SimBriefRouteParseResult`；`SimBriefPlanResult` 增加 `RouteAnalysis`。
- 航路 token 按语法区分为航点、坐标、航路、DCT、速度/高度限制、SID/STAR 程序与未知项；SID/STAR 只校验名称语法，不冒称程序有效；未知 token 保留原文并报告，不猜测为航点。
- 不跨未知项或程序边界伪造直飞航段；无可用航段或末尾的限制/航路报告问题，不静默丢弃、不猜测归属。`NavigationValidated` 始终为 false，原始 tokens 保留；计划仍仅预览、不激活、不写电台。
- Host `ReviewPreview` 增加航路语法摘要与审计；WPF SimBrief 窗口显示航路结构、问题与航段前 12 项。起降机场匹配、呼号绑定和未匹配保留预览的既有策略不变。
- 新增 7 项 Core 测试与 1 项 Host 路由预览/不激活测试；本地 Core 1358/1358、Host.Core 161/161、Python 11/11、WPF Host Release 0 警告 0 错误。首次全量 Core 运行命中既有 Bridge open-ack 超时（`LiveAirportBridgeHostTests`），重跑全量通过。代码提交 `6a9cfb5` 已推送；GitHub 状态经已认证 `gh` 查询为 success：TeamCity 主构建 [#51](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/51) 和 [Job 1 #52](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/52) 均成功；日志页面仍需 TeamCity 登录。
- R06.03 保持 🔄：可信导航身份、真实航路数据、完整交互、真实 SimBrief 网络与实机均未做。开发统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整产品验收 0/44。

## 2026-12-24 · MOD-12 / R06.03 SimBrief OFP 导航日志解析（离线子范围）

- 新增 `SimBriefNavlogParser` 与 `SimBriefNavlogFix`、`SimBriefNavlogParseResult`；解析 `<navlog><fix>` 的标识、名称、类型、OFP 坐标和入向航路。最多 5000 点；缺失导航日志、缺失标识、缺失/非法坐标和截断均报告 `SIMBRIEF_NAVLOG_*` 问题，不猜测、不补值。
- `SimBriefLatestPlanProvider.ParseDocument` 在既有解析后附加导航日志；导航日志问题把 `Parsed` 降为 `ParsedWithWarnings`，拒绝结果仍优先。`SimBriefImportWindow` 显示点数、前 6 个原值点和“未与导航数据库核对”提示。
- 新增 4 项 `SimBriefNavlogParserTests`；本地验证：Core **1362/1362**、Host.Core **161/161**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 CS1998 警告）。未执行真实 SimBrief 网络、真实导航数据、真实 COM、Windows 桌面操作或 MSFS 2024；电脑验证仍 0/19。
- R06.03 保持 🔄：可信导航身份、程序有效性、完整计划激活与实机验收仍未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。代码提交 `3217544` 已推送；GitHub 状态经已认证 `gh` 查询为 success：TeamCity 主构建 [#55](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/55) 和 [Job 1 #56](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/56) 均成功；日志页面仍需 TeamCity 登录。

## 2026-12-24 · MOD-14 / R06.05–07 AIRAC 待确认替代结构化

- 新增 `AiracPendingConfirmation`（`OriginalWaypoint`、`ResolvedWaypoint`、`Candidates`）与 `AiracCompatibilityResult.PendingConfirmations`。多候选择代且未经飞行员确认时保留原计划，返回结构化待确认信息（原航点、证据确定目标、去重非空候选）。
- 通过 `PilotConfirmedSubstitutes` 确认证据目标后结果为 `Compatible` 且待确认清空；确认错误仍拒绝；单一明确候选自动替代并明说、无候选保留原航点等既有规则不变。
- 新增 1 项 Core 测试；本地 Core **1363/1363**、Host.Core **161/161**、Python **11/11**、WPF Host Release **0 警告 0 错误**。未接真实导航数据或实机；R06.06 保持 🔄，统计不变。代码提交 `956a41f` 已推送；GitHub 状态经已认证 `gh` 查询为 success：TeamCity 主构建 [#59](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/59) 和 [Job 1 #60](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/60) 均成功；日志页面仍需 TeamCity 登录。

## 2026-12-24 · MOD-14 / R06.07 候选证据必须包含已核验目标

- 替代时若调用方候选列表非空但不含证据确定的已核验目标，返回 `AIRAC_TARGET_NOT_CANDIDATE` 并保留原航路；`PilotConfirmedSubstitutes` 确认该目标也不能绕过。未提供或空候选列表保持既有单一证据目标自动并明说规则。
- 新增 1 项 Core 测试；本地 Core **1364/1364**、Host.Core **161/161**、WPF Host Release **0 警告 0 错误**。未接真实导航数据或实机；R06.07 保持 🔄，统计不变。代码提交 `68dc497` 已推送；GitHub 状态经已认证 `gh` 查询为 `success`：TeamCity 主构建 [#63](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/63) 与 [Job 1 #64](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/64) 均成功；日志页面仍需 TeamCity 登录。


## 2026-12-24 · MOD-14 / R06.05–07 OFP 兼容预览绑定（离线子范围）

- HostFlightPlanCoordinator.CheckPreviewAirac 新增会话、OFP 航路语法、导航日志顺序及 SimBrief 周期一致性校验，再复用 AiracCompatibilityEvaluator；保留既有 CheckAirac 接口。结果仅预览，不激活、不写 COM。新增 Host 拒绝路径回归测试。
- 本次未运行本地测试，TeamCity 待核实；真实导航适配器、可信证据来源、界面调用及同会话预览版本管理仍待完成。R06.05–07 保持开发中，不改变统计。

## 2026-12-24 · MOD-14 / R06.05–07 同会话预览版本与过期阻断（离线子范围）

- `HostFlightPlanResult` 新增 `PreviewVersion`（0 表示无已接受预览）。`HostFlightPlanCoordinator` 在每次接受预览时分配单调递增版本并记录该航空器键当前会话的最新版本；`CheckPreviewAirac` 只接受当前会话最新版本，旧版本、跨会话版本及手工构造的无版本预览均被拒绝。被拒绝的 OFP 不覆盖或使当前已接受预览失效。
- `SimBriefImportWindow` 显示预览版本号；仍仅预览，不激活计划、不写电台/COM、不改会话阶段或席位。
- 新增/更新 4 项 Host.Core 测试；本地 Core **1364/1364**、Host.Core **165/165**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 CS1998 警告）。
- 补记：提交 `922f058` 的 TeamCity 主构建 #69 与 Job 1 #70 均 success；本次提交 `f55b51f` 已推送，TeamCity 主构建 [#73](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/73) 与 [Job 1 #74](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/74) 均 success；日志页面仍需 TeamCity 登录。
- R06.05–R06.07 保持 🔄：真实导航适配器、可信周期证据、飞行员替代确认界面、真实 SimBrief 网络与实机验收仍未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44；未新增清单编号。
- 下一项：继续 MOD-12/14/15 中可离线推进的项，优先把同会话预览版本接入真实界面 AIRAC 检查/待确认替代流程；真实导航数据缺口保持待定，不得伪造证据。

## 2026-12-24 · MOD-12 / R06.01 SimBrief 用户名可选本机保存（账号配置离线子范围）

- 新增 `HostSimBriefSettingsWorkspace`：`%LOCALAPPDATA%/ChineseAiAtcPro/simbrief-settings.json`，schema v1 仅保存 `version` 与可选 `username`；用户名 1–128 个非控制字符，两端空白去除；不保存密码、令牌、OAuth 凭据或跨会话授权。缺失文件不告警；损坏、超限、版本不支持或无效用户名被忽略并告警；`SaveUsername` 原子写入，`Clear` 删除。
- `SimBriefImportWindow` 增加“在本机记住 SimBrief 用户名”选项，加载已存用户名，取消勾选时清除；授权仍只对本次读取有效，每次读取必须重新勾选。仍仅预览，不激活计划、不写电台/COM。
- 新增 8 项 Host.Core 回归；本地 Core **1364/1364**、Host.Core **173/173**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 CS1998 警告）。
- R06.01 保持 🔄：真实 SimBrief 网络、账号所有权验证、完整授权管理、真实界面人工测试与实机验收仍未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44；未新增清单编号。提交 `b71a0df` 已推送，TeamCity 主构建 #77 / Job 1 #78 均 success。
- 下一项：继续 MOD-12/14/15 中可离线推进的业务；账号设置下一步需要确认 SimBrief 官方授权能力，不能用公开用户名接口冒充账号归属认证；AIRAC 真实 FMS/MSFS 适配器与飞行员替代确认界面仍待解决。

## 2026-12-24 · MOD-15 / R07.01–06 机模标题自动读取与兼容声明入口（离线子范围）

- 新增 `BridgeAircraftIdentityReader`（Core.Services）与 `BridgeAircraftIdentity`（Core.Models）：只从当前 Bridge 遥测顶层 `aircraft` 字段读取 SimConnect `TITLE`，约 6 秒内且格式合法才采用；不沿用过期标题，不据此推断默认/付费/修改版分类或任何能力。非法/缺失字段显式给出提示。
- 新增 WPF `AircraftCompatibilityWindow`（Host）：打开时尝试读取当前会话的实时机模标题，也可手动输入；分类、付费许可、修改版核实及六类专用/通用能力由操作员显式声明，调用现有 `HostFlightPlanCoordinator.CheckAircraft` 显示降级结果。主窗口新增“机模兼容...”入口；仅声明与检查，不探测受保护接口、不激活计划、不改会话阶段或电台。
- 新增 5 项 `BridgeAircraftIdentityReaderTests`（Core）：合法标题、缺失/非法 JSON、控制字符/超长、过期/未来时间戳、当前遥测。未新增任何真实机模探测、真实 COM/接口控制、真实 SimBrief/导航数据或实机验证。
- 本地验证：Core **1369/1369**、Host.Core **173/173**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。全量 Core 曾两次出现既有 Bridge 时序测试失败（单测通过），最终全量通过。
- R07.01–R07.06 保持 🔄：真实机模分类、付费授权确认、修改版核实、能力探测、实际接口调用、真实界面人工点击及 Windows/MSFS 2024 实机验收仍未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。提交 `210e67e` 已推送；GitHub 状态为 success：TeamCity 主构建 #81、Job 1 #82 均成功（日志页面仍需 TeamCity 登录）。


## 2026-12-24 · MOD-15 / R07.05–06 机模身份/连接代次变化清理旧声明（离线子范围）

- `BridgeAircraftIdentity` 增加 `ProcessInstance`、`Generation` 与 `SourceKey`；`BridgeAircraftIdentityReader` 从当前 Bridge 遥测携带进程/代次。`AircraftCompatibilityWindow` 每 2 秒刷新当前身份：标题、Bridge 进程或连接代次变化，或遥测缺失/过期/格式非法时，清空旧的分类、付费许可、修改版核实、六类专用/通用能力声明和检查结果，并清空旧标题；相同身份保留操作员声明，避免旧机模/旧连接声明被继承。
- 新增/更新 `BridgeAircraftIdentityReaderTests` 共 6 项；定向测试 **6/6** 通过；Core Release 与 WPF Host Release 均 **0 警告 0 错误**（Core 测试工程保留既有 CS1998 警告）。未执行真实 Windows 桌面点击、真实机模探测、受保护接口、真实 COM 或 MSFS 2024。
- R07.01–R07.06 保持 🔄：真实机模分类、付费授权取得、修改版核实、接口能力探测、实际功能控制与实机验收未完成。统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。
- 提交 `e679870` 已推送；GitHub 状态为 success：TeamCity 主构建 [#85](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/85)、[Job 1 #86](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/86) 均成功（日志页面仍需 TeamCity 登录）。
- 下一项：继续 MOD-12/14/15 中可离线推进的业务；当前机模声明的持久化跨版本/跨连接档案仍不得自动继承，真实适配器与实机项目保持待定。

## 2026-12-24 · MOD-12 / R06.01 本机 OFP XML 离线导入（离线子范围）

- 新增 `HostFlightPlanCoordinator.ImportOfflineOfpFile(string? aircraftKey, string? filePath, bool userConfirmed)`：仅处理操作员本机保存的 SimBrief OFP XML，要求显式确认文件归属；文件上限 8,000,000 字节、禁用 DTD、响应字符上限 8,000,000，经 `SimBriefLatestPlanProvider.ParseDocument` 进入既有 `ReviewPreview`。不发起网络请求、不声称来自 SimBrief 网络，不激活计划、不写电台/COM。
- WPF `SimBriefImportWindow` 增加离线 OFP 读取入口与本次文件授权勾选；解析结果仍显示导航日志、航路语法、AIRAC/机场匹配等既有预览信息。
- 新增 2 项 Host.Core 回归 `OfflineOfpXmlFileParsesNavlogOnlyWithConsent`、`OfflineOfpFileRejectsMissingAndInvalidXml`；本地 Host.Core **175/175**、WPF Host Release **0 警告 0 错误**。未执行真实 SimBrief 网络、账号所有权验证、Windows 桌面点击或 MSFS 2024；R06.01 保持 🔄，统计不变。
- 代码提交 `f4ba2f4` 已推送；GitHub 状态为 success：TeamCity 主构建 [#89](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/89)、[Job 1 #90](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/90) 均成功（日志页面仍需 TeamCity 登录）。

## 2026-12-24 · MOD-14 / R06.05–07 AIRAC 替代人工复核界面（离线子范围）

- 新增 `HostAiracReviewWorkspace`：复核始终丢弃调用方预置确认，由操作员通过 `Confirm(originalWaypoint, selectedWaypoint)` 逐个确认证据目标；只接受待确认列表中的原航点及其已核验目标，`Reset()` 清空确认并重新评估。预览/会话绑定失效时清空基线，避免沿用旧确认。
- 新增 `HostAiracEvidenceFile.Load(string? filePath)`：读取操作员提供的 AIRAC 证据 JSON（上限 262,144 字节，拒绝未知成员）；只做内部一致性评估输入，不验证来源真实性、不作为真实导航适配器证据。
- 新增 WPF `AiracReviewWindow`（Host），支持读取证据文件、展示待确认替代并确认/重置；仍仅预览，不激活计划、不写电台/COM。
- 新增 4 项 Host.Core 回归（待确认确认与重置、过期预览清理基线、严格 JSON 拒绝未知成员、超大文件拒绝）；本地 Host.Core **179/179**、WPF Host Release **0 警告 0 错误**。真实 FMS/MSFS 导航适配器、可信映射与实机未接；R06.05–R06.07 保持 🔄，统计不变。
- 代码提交 `e5947e7` 已推送；GitHub 状态为 success：TeamCity 主构建 [#91](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/91)、[Job 1 #92](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/92) 均成功（日志页面仍需 TeamCity 登录）。

## 2026-12-24 · MOD-15 / R07.05–06 机模能力声明本机档案（离线子范围）

- 新增 `HostAircraftProfileWorkspace`：`%LOCALAPPDATA%/ChineseAiAtcPro/aircraft-profiles.json`，schema v1，最多 100 条；严格 JSON（拒绝未知成员）、文件上限 256 KiB、原子写入。只保存机模标题、类型、分类和六类能力声明，**不保存付费授权或修改版核实**；加载时两项一律为未确认，找到档案后仍需操作员重新确认。损坏/超限/未知字段/无效记录按条忽略并告警；无合法档案时 fail-closed。
- `AircraftCompatibilityWindow` 增加按当前机模标题保存、加载、删除能力档案的入口；加载后清空旧的检查结果及已确认标记，保留新的身份变化/连接代次清理逻辑。仍仅本地声明和降级检查，不探测接口、不激活计划、不写 COM。
- 新增 5 项 `HostAircraftProfileWorkspaceTests`；本地 Host.Core **184/184**、WPF Host Release **0 警告 0 错误**（Core 测试构建保留既有 CS1998 警告）。R07.01–R07.06 保持 🔄：真实机模探测、付费授权取得、修改版核实、接口能力探测、实际功能控制与实机验收未完成；统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。
- 提交 `22ea6b8` 已推送；GitHub 状态显示 TeamCity 主构建 [#95](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/95) 与 [Job 1 #96](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/96) 为 **failure**。TeamCity 日志需登录、当前环境 401，失败原因未确认；该子范围不能视为已通过 CI，需结合后续累计构建或重新触发构建复核。未改变模块/追踪项勾选。

## 2026-12-24 · MOD-12 / R06.01 SimBrief 本机授权授予/撤销（离线子范围）

- 新增 `HostSimBriefAuthorizationWorkspace`：`%LOCALAPPDATA%/ChineseAiAtcPro/simbrief-authorization.json`，schema v1，严格 JSON、上限 16 KiB、原子写入；仅保存用户名派生的授权引用、授予/到期/撤销时间，**不保存密码、令牌或用户名**。`Grant(username, grantedAtUtc, validity)` 有效期 1 分钟至 365 天；`Revoke` 记录撤销时间并保留撤销状态；`Clear` 删除；加载过期/撤销/无效记录时拒绝使用，`GetAuthorizationFor` 返回明确状态。有效期在授予时固定，后续修改 `ExpiresAtUtc` 不影响本机拒绝判定。
- `SimBriefAuthorizationReference.TryBuild/IsValidReference`（Core）统一生成引用；网络 `FetchAsync` 现在必须收到非空 `SimBriefAuthorization`，先验证状态/UTC 到期/撤销，再验证引用与当前用户名匹配（`SIMBRIEF_AUTHORIZATION_ACCOUNT_MISMATCH`），失败不发送 HTTP 请求。授权引用只是公开用户名的本地校验值，不是账号所有权证明；真实 SimBrief 网络仍未验证。
- 此前网络读取用无授权字段的合成标记，现已改为真实授权；离线 OFP 解析仍使用 `local-ofp-preview` 合成标记且不声称来自网络。`SimBriefImportWindow` 显示授权状态，支持授予 30 天、撤销、清除，并继续要求每次读取勾选同意。`HostFlightPlanCoordinator.FetchSimBriefPlanAsync` 增加 `SimBriefAuthorization?` 参数传递。
- 新增/更新 4 项 `SimBriefLatestPlanProviderTests` 与 4 项 `HostSimBriefAuthorizationWorkspaceTests`；本地 Core **1372/1372**、Host.Core **188/188**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 `OperationalClearanceGateTests.cs:316` CS1998 警告）。R06.01 保持 🔄：真实账号归属、真实网络成功路径、真实界面人工操作与实机验收未完成；统计不变。
- 提交 `5572dd8` 已推送；GitHub 状态为 **success**：TeamCity 主构建 [#97](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/97)、[Job 1 #98](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/98) 均成功（日志页面仍需 TeamCity 登录）。`22ea6b8` 的 #95/#96 仍为失败，原因未取得，不写成通过。
- 下一项：继续 MOD-12/14/15 可离线子范围；先补齐上述两个提交的 CI 结果、复核 `22ea6b8` failure，再继续真实网络/导航/机模之外的离线业务，不得用离线测试代替电脑验证。


## 2026-12-24 · MOD-12 / R06.01 已预览计划的人工确认与接入（离线子范围）

- `FlightPlanActivationRequest(PreviewVersion, PilotConfirmed, Callsign, Plan)` 与 `ActiveFlightPlan(PreviewVersion, Callsign, AircraftType, OriginIcao, DestinationIcao, RouteTokens, Sid, Star, AiracCycle, RouteSyntaxValid, NavigationIdentityValidated=false, Message, ActivatedAtUtc)`；`FlightPlanActivationResult` 明确表示接受/拒绝与原因。
- `AtcSession.TryActivateFlightPlan(FlightPlanActivationRequest)` 只有在飞行员确认、预览版本大于当前版本、计划已接受、AIRAC 已接受、机模兼容结果继续、计划呼号与会话呼号一致时，才把计划作为会话计划上下文；不创建或替换 `RoutePlan`，不校验导航身份，不调频、不改席位/阶段、不发许可。`AtcSession.UpdateAircraft` 呼号变化时清空已激活计划；会话摘要增加计划版本、起降机场和计划标签。
- `HostFlightPlanCoordinator` 保存预览的会话绑定和版本；`CheckPreviewAirac` 对当前预览写入 AIRAC 结果，缺失/非法证据按失败处理；`ActivatePreview(string? aircraftKey, long previewVersion, bool pilotConfirmed)` 必须完成人工确认且版本仍为当前值。WPF `SimBriefImportWindow` 增加确认复选框和激活按钮，新预览会清空确认，激活成功后禁用；主窗口会话表新增计划标签列。
- 本地验证：Core **1374/1374**、Host.Core **190/190**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `6789668` 已推送；GitHub/TeamCity 状态为 **success**：主构建 [#101](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro/101)、Job 1 [#102](https://lzsg158.teamcity.com/buildConfiguration/ChineseAIATCPro_ChineseAiAtcPro_virtual_Job1_V__1/102)。R06.01 保持 🔄；真实 SimBrief 账号验证、FMS 真实计划、导航身份核验、计划真实生效和实机验证仍未完成。

## 2026-12-24 · MOD-14 / R06.05–07 SID/STAR 同名内容冲突拒绝（离线子范围）

- `AiracCompatibilityStatus` 增加 `ProcedureConflict`；新增 `AiracProcedureEvidence`（来源、类型、名称和航段身份序列）；`AiracCompatibilityRequest` 增加 `RequestedSid`、`RequestedStar`、`Procedures`。`AiracCompatibilityEvaluator` 要求 FMS、MSFS、SimBrief 三源对每个已请求 SID/STAR 的航段身份序列一致；缺证据、来源/类型/名称/航段序列非法或同名不同内容均拒绝并保留原计划，不自动替换。
- `HostAiracReviewWorkspace` 从绑定的计划预览读取 `Sid`/`Star` 作为核对对象，不信任证据文件里的请求名称；冲突或证据缺失时不会把整条计划标记为已兼容。
- 新增/更新 Core 与 Host.Core 回归：同名同内容通过、缺失/非法证据拒绝、同名不同内容拒绝、Host 绑定预览程序名、冲突阻断。本地 Core **1377/1377**、Host.Core **192/192**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。R06.06 保持 🔄；统计不变：模块 ☑️4/🔄23/⚠️1/☐16，追踪项 ☑️21/🔄72/⚠️1/☐46，电脑验证 0/19，完整验收 0/44。
- 提交 `47d1be2` 已推送；TeamCity 状态待核实：主构建 #105、Job 1 #106 当前 pending。
- 下一项：继续 MOD-12/14/15 可离线子范围；真实导航数据缺口保持待定，不得伪造证据。

## 2026-12-24 · MOD-12 / R06.01 计划来源与 AI 参与声明

- `SimBriefPlanResult` 增加 `Source`、`AiInvolved`、`SourceDisclosure`、`AiInvolvementDisclosure`；网络读取、合成样本、操作员离线 OFP 与未知来源分别显示，AI 参与单独声明。`SimBriefPlanParser` 将输入来源写入结果；WPF 预览在预览版本前显示来源和 AI 参与声明。
- 新增 `SourceDisclosureSeparatesOfflineAndNetworkFetch` 并扩展合成样本断言；本地 Core **1378/1378**、Host.Core **192/192**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- 提交 `b6c51e7` 已推送；TeamCity 状态待核实：主构建 #107、Job 1 #108 当前 pending。声明不证明真实 SimBrief 网络、AI 内容质量或实机验收；R06.01 保持 🔄，统计不变。


## 2026-12-25 · MOD-16 R08.01/R08.08/R08.02 离线安全配置、密钥保护与普通话转写闸门

- **R08.01 安全配置**：新增 `DoubaoSpeechSettings`、`DoubaoSttSettingsValidator`、`DoubaoSttSettingsStore`、`SpeechSecretRedactor`、`HostDoubaoSttSettingsWorkspace` 和 WPF `SpeechSettingsWindow`。仅保存端点、资源 ID、认证模式和**环境变量引用名**，不保存 API Key/Access Key；校验官方 WSS 端点与变量名，界面只显示环境变量是否存在；拒绝把密钥写入配置文件。真实豆包连接未发起。
- **R08.08 密钥与日志保护**：配置文件无密钥；`SpeechSecretRedactor` 可清理已知密钥、认证头和查询参数中的凭据；未知或含密钥的敏感值不能通过设置校验进入持久化。真实云端日志与账号权限审计未验证。
- **R08.02 普通话识别和航空术语规范化**：新增 PTT 单轮转写闸门与普通话航空文本规范化器，保留原文与规范化文本，部分字幕不冒充最终文本，过期/取消/断开/新轮次的迟到结果拒绝，低置信度与残留中文数字单位要求人工复核；不记录凭据或原始音频。
- 代码提交：`2c4925f`、`a862ea3`、`0d66cb8`（均已推送 main）。本地 Core **1392/1392**、Host.Core **195/195**、Python **11/11**、WPF Host Release **0 警告 0 错误**（C# 测试工程保留既有 CS1998 警告）。TeamCity 上述提交状态仍为 pending；未取得通过证据前三项保持 🔄，不计开发完成。
- 统计：44 模块 ☑️4/🔄24/⚠️1/☐15；140 追踪项 ☑️21/🔄75/⚠️1/☐43；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-17 R08.03 豆包 TTS 安全配置（离线子范围）

- 新增 `DoubaoTtsSettings`、`DoubaoTtsSettingsValidator`、`DoubaoTtsSettingsStore`、`HostDoubaoTtsSettingsWorkspace` 与 WPF `TtsSettingsWindow`，并在主窗口增加“语音合成...”入口。只保存端点、资源 ID、认证模式和**环境变量引用名**（`DOUBAO_TTS_*`），不保存或读取 API Key/AccessKey 值。
- 校验官方端点 `wss://openspeech.bytedance.com/api/v3/tts/bidirection`、443 端口、无 user-info/query/fragment、资源 ID 与变量名格式；设置文件严格拒绝未知字段、超大/损坏文件和原始密钥。真实豆包 TTS 连接、授权音色和云端额度未验证。
- 本地：Core **1399/1399**（含 7 项 TTS 设置测试）、Host.Core **198/198**（含 3 项 Host 工作区测试）、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `c4cafa1` 已推送；CI 仍 pending，R08.03 保持 🔄。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄76/⚠️1/☐42；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-17 R08.04 授权音色 ID 允许清单（离线子范围）

- `DoubaoTtsSettings.AuthorizedVoiceTypes` 保存操作员本机登记的授权音色 ID 允许清单；`DoubaoTtsSettingsValidator` 限制最多 128 项、每项 1–128 位字母/数字/点/短横线/下划线并拒绝重复；存储文件持久化该清单但不含任何密钥。
- `TtsSettingsWindow` 增加多行“已授权音色 ID（每行一个）”输入框，支持换行/逗号/分号分隔、去重与校验；仅保存用户登记的本地清单，不自动拉取或断言豆包云端授权。
- 本地：Core **1400/1400**（含新增语音清单测试）、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**。提交 `3d092e3` 已推送；CI 仍 pending，R08.04 保持 🔄。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄77/⚠️1/☐41；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-17 R08.05/R08.06/R08.07 分角色音色分配与未验证状态（离线子范围）

- `TtsVoiceAssignment` 支持按 `AudioRole` 与 `AtcStation`（放行/地面/机坪/塔台/离场/进近/区调）配置音色 ID、音量 0–100、语速 0.5–2.0 和风格（最多 64 字符）；校验要求音色必须来自本机授权清单、角色/席位组合唯一、非管制角色不得绑定席位。分配随 TTS 非密钥设置持久化，不包含凭据。
- 新增 `TtsVoiceAssignmentsWindow`：可编辑 13 个本机角色/席位槽位并保存；`TtsSettingsWindow` 增加入口。试听按钮明确提示真实音频未接入，不能播放。
- 新增 `DoubaoTtsStatusEvaluator` 与 `DoubaoTtsServiceStatus`，显示模型/资源 ID、本机音色与分配数量、凭据环境变量是否设置；模型/音色可用性固定为“未验证”、额度固定为“未知”，绝不从本地配置推断云端成功。
- 本地：Core **1402/1402**、Host.Core **198/198**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998）。提交 `b6331ff`、`b4ead9a` 已推送，CI 仍 pending；R08.05/R08.06/R08.07 保持 🔄。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄80/⚠️1/☐38；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-18 R01.05–R01.08/V18 Host 离线复诵控制台与 PTT 设置（离线子范围）

- 新增 `HostReadbackWorkspace`：在现有 `AtcSession`/`ReadbackDispatchCoordinator`/`ReadbackVerifier`/`ReadbackCorrectionBuilder`/播报生命周期之上提供 Host 侧模式切换、点击/PTT 触发、文本核对、中文纠错与播报开始/完成/失败/取消入口；不接真实音频、TTS/STT、COM 或许可发出。
- 新增 `ReadbackWindow` 与主窗口“复诵控制...”按钮：界面明示“演示指令不构成管制许可、不调谐电台、不播放声音”；展示待复诵、分发、核对、纠错和播报状态。
- 新增 `HostReadbackTriggerSettingsStore`：以严格 JSON 保存复诵模式和演示 PTT 键（默认自动/F8，支持 F8–F12/RightCtrl/LeftCtrl 的窗口内演示；不保存凭据）。全局键盘、摇杆 PTT、真实音频输出与实机验收仍待电脑验证。
- 本地：Core **1402/1402**、Host.Core **214/214**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `f95f545` 已推送；CI 仍 pending。
- R01.05/R01.06/R01.07/R01.08/V18 仍为 🔄；统计不变：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄80/⚠️1/☐38；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-19 / V19 复诵与转频独立配置及六种组合（离线子范围）

- `AtcSession` 新增独立的频率转频模式（默认自动、可切换人工）与人工转频授权状态；人工模式下必须由点击、快捷键或驾驶舱手调等明确触发授权后才允许确认转频，授权前保持待授权，重复授权、错误触发、无待交接和旧代次均被拒绝。重配置转频模式会清除旧授权，待交接期间禁止切换模式；完成、取消和阶段变化清空转频授权。自动模式保持默认且不要求逐项人工确认，飞行员的点击/按键/手调入口优先于自动流程。
- 新增 `HandoffInteractionModels` 接口模型；`HostReadbackTriggerSettingsStore` 升为 schema v2 并兼容 v1，保存独立复诵模式和转频模式；`HostReadbackWorkspace` 暴露设置与人工授权入口；WPF 复诵窗口显示并保存两种独立配置，标注演示入口不构成真实调谐。
- 仅离线状态机、设置和界面；不执行真实 COM 自动调谐、系统级点击/快捷键绑定、驾驶舱手调检测、实际自动转频/席位切换或实机验证。R03.01–R03.07 原有边界不变；V19 从 ☐ 进入 🔄，因尚无对应 CI 证据不勾选 ☑️。
- 本地：Core **1421/1421**、Host.Core **219/219**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。完整 Core 一次出现既有时间敏感用例 `OperationalClearanceGateTests.ValidateAsync_EvidenceMustStillBeFreshWhenProviderReturns` 偶发失败，单独及整轮复跑均通过，未改其产品代码。提交 `833a878` 已推送；TeamCity CI 仍待核实。
- 统计：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄81/⚠️1/☐37；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · 自动构建平台迁移中（AppVeyor，未实测）

> 后续：AppVeyor 账号不可用，此路径已放弃；请以最新 GitHub Actions 实测记录为准。

- 用户报告 TeamCity 免费构建额度超限，并要求更换构建平台（m05925）。仓库新增 `.appveyor.yml` 与 `tools/ci/linux-acceptance.sh`：AppVeyor 的 `Ubuntu` 作业复现迁移前的 Linux 离线验收，`Visual Studio 2022` 作业复用 `tools/ci/windows-acceptance.ps1`，包含 WPF Host、Host.Core、Python、Core 回归、MSVC/SDK 测试、官方 MSFS 2024 SDK 原生编译和 Bridge 监控程序打包。
- **仅配置就绪，尚未实测**：当前没有 AppVeyor 账号/API token，项目尚未在 AppVeyor 创建，也没有触发过任何 AppVeyor 构建。因此不得写成“AppVeyor 已验收”；CircleCI 历史配置和记录继续保留，TeamCity 仅按用户要求暂停新触发，不能写成已停用。
- 需要用户在 AppVeyor 用 GitHub 登录后添加 `lzsg158/Chinese-AI-ATC-Pro`，再对 `main` 做一次非 `[skip ci]` 构建或手动 New build。首次构建必须同时核对 Ubuntu 与 Windows 两个作业；Windows 还需核对 `OFFICIAL_SDK_NATIVE_BUILD=PASS`、`LIVE_MSFS_VALIDATION=NOT_RUN` 以及原生编译日志/产物。任何一项未真实运行前，相关结果保持 pending。
- 本次迁移提交按 AppVeyor 规则使用 `[skip ci]`，避免触发 TeamCity 额度；不修改模块/追踪项/电脑验证统计。
- 统计不变：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄81/⚠️1/☐37；电脑验证 0/19，完整产品验收 0/44。MOD-21 的离线检查单文件仍未提交，另行继续。


<a id="ci-github-actions"></a>
## 2026-12-25 · 自动构建平台迁移完成（GitHub Actions，已实测）

- 用户报告 TeamCity 免费构建额度超限并要求更换平台（m05925）；AppVeyor 账号不可用后（m06046）改用 GitHub Actions。提交 `2e75c3d` 已推送：新增 `.github/workflows/windows-linux-ci.yml`，移除 `.appveyor.yml`，保留 `tools/ci/linux-acceptance.sh`。TeamCity 暂停新触发但未停用；CircleCI 历史配置保留；AppVeyor 路径因账号不可用放弃。
- 首次实际运行：[Acceptance CI #51669480035](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51669480035)（提交 `2e75c3d`）：Linux 验收 success，Windows 验收 failure。失败发生在官方 MSFS 2024 SDK 1.8.3 已安装、`cl.exe` 编译链接成功之后：`sdk/build.ps1` 在 Windows PowerShell 子进程中调用 `Get-FileHash` 报 “not recognized”。这是构建脚本兼容性问题，不是 SDK 或 MSVC 失败。
- 修复提交 `90f9903`（`[windows-test] Fix SDK build hash for Windows PowerShell`）：将 `sdk/build.ps1` 的哈希计算改为 .NET `SHA256`。复跑：[Acceptance CI #51670233358](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51670233358)（提交 `90f9903`）：**Linux acceptance success、Windows acceptance success**。
- Windows 运行日志证据：`OFFICIAL_SDK_NATIVE_BUILD=PASS`、`BRIDGE_SHA256=64D678F4EC5239729EBE0221D67889B3F61F91B23A4CEDFAACF4A6A909906493`、`LIVE_MSFS_VALIDATION=NOT_RUN (requires a running MSFS 2024 simulator session.)`；生成并校验 `ChineseAiAtcPro-BridgeMonitor-win-x64.zip`（构建产物，不是第二安装程序），上传工件 `airport-coverage-report.zip` 与 `windows-native-evidence.zip`。
- 结论：GitHub Actions 是当前可用且已实测通过的自动构建平台。该 CI 通过不等于 Windows 桌面人工验证、MSFS 2024 实机、真实 COM、真实音频或安装程序验收；电脑验证仍 0/19，完整产品验收 0/44。
- 统计不变：44 模块 ☑️4/🔄25/⚠️1/☐14；140 追踪项 ☑️21/🔄81/⚠️1/☐37；电脑验证 0/19，完整产品验收 0/44。MOD-21 离线检查单文件仍待提交，另行继续。

<a id="mod21-core"></a>
## 2026-12-25 · MOD-21 R09.01/R09.03/R09.05 离线检查单引擎（离线子范围）

- 新增 `CopilotChecklistModels`、`CopilotChecklistLibrary`、`CopilotChecklistSession`：4 类机型（单发活塞、双发活塞、涡桨、喷气）×10 个阶段（航前、启动、滑行、起飞、爬升、巡航、下降、进近、着陆、关车）的原创通用检查单，共 160 项；读取只进入 `ReadOut`，不会自动确认；允许手动逐项确认；阶段回退清除该阶段及后续阶段的确认；进近/着陆存在未确认项时显示着陆构型提醒；复飞重置进近和着陆；切换机型类别清空已有确认。
- 本次只有 Core 内容与状态机，不接机模探测、真实音频/TTS、全局快捷键、Host/WPF 界面、模拟器数据或自动播报。R09.01/R09.03/R09.05 从 ☐ 进入 🔄，R09.02 保持 ☐；均未勾选 ☑️。
- 本地：Core **1430/1430**、Host.Core **219/219**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。提交 `ca17d19` 已推送；GitHub Actions 运行 [#51671274498](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51671274498) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️4/🔄26/⚠️1/☐13；140 追踪项 ☑️21/🔄84/⚠️1/☐34；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-21 R09.03/R09.05 Host 检查单窗口与手动确认（离线子范围）

- 新增 `HostCopilotChecklistWorkspace`：封装 Core 检查单状态机的机型类别、阶段、读取、手动确认、重置、复飞和快照操作，不接模拟器遥测、音频或自动确认。
- 新增 WPF `CopilotChecklistWindow` 并在 `MainWindow` 增加“检查单...”入口：可选择 4 类机型和 10 个阶段，读取/人工确认当前项、重置当前阶段、报告复飞、前后切换阶段；显示逐项状态、进度、当前期望回答和着陆构型提醒。窗口明确标注不连接机模/模拟器、不播放真实音频、不自动确认。
- 新增 4 项 `HostCopilotChecklistWorkspaceTests` 覆盖读取不确认、换机型清空、着陆提醒与复飞重置、非法阶段拒绝。本地：Core **1430/1430**、Host.Core **223/223**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R09.03（手动操作及逐项确认）与 R09.05（着陆构型提醒）按项目“开发完成”规则进入 ☑️；R09.01 仍为 🔄（4 类通用模板不等同全部机型，自动读项/机模联动未完成），R09.02 自动播报仍为 ☐。☑️ 不代表 Windows/MSFS、真实音频或实机验证通过。
- 提交 `e08d5b4` 已推送；GitHub Actions 运行 [#51672817089](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51672817089) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️4/🔄26/⚠️1/☐13；140 追踪项 ☑️23/🔄82/⚠️1/☐34；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-22 R09.04/R09.06 起飞性能与构型文字播报（离线子范围）

- 新增 Core `TakeoffPerformanceModels`、`TakeoffPerformanceValidator`、`TakeoffCalloutEngine`、`TakeoffCalloutFormatter`：只接受飞行员输入的 V1/VR/V2 与速度单位，未填写的 V 值跳过对应播报；校验 40–250 节、V1≤VR≤V2、单位换算与飞行员确认。按起飞尝试去重，支持 V1、VR、V2、抬轮、正上升率（≥300 英尺/分钟）、起落架及襟翼状态变化的中英文文字事件；中止或新尝试清除旧基线/去重状态，上一航班数据不沿用。
- 新增 `HostTakeoffPerformanceWorkspace`、WPF `TakeoffPerformanceWindow` 和主窗口“性能播报...”入口：手动输入性能数据和遥测，显示文字播报历史；结束本次航班会清除性能数据。不读取 MSFS/COM 遥测，不推断机型性能，不播放真实音频；“已验证机型性能数据适配器”未实现。
- 新增 Core 6 项、Host 5 项测试；本地 Core **1436/1436**、Host.Core **228/228**、Python **11/11**、WPF Host Release **0 警告 0 错误**（C# 测试工程保留既有 CS1998 警告）。
- R09.04、R09.06 进入 ☑️，MOD-22 的两个追踪项均达到开发完成条件；真实遥测、真实音频、经验证的机型性能数据、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证。
- 提交 `99f93b6` 已推送；GitHub Actions 运行 [#51674376780](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51674376780) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️5/🔄26/⚠️1/☐12；140 追踪项 ☑️25/🔄82/⚠️1/☐32；电脑验证 0/19，完整产品验收 0/44。


<a id="mod23"></a>
## 2026-12-25 · MOD-23 R11.01–R11.05 AI 机长广播（离线子范围）

- 新增 Core `CaptainAnnouncementModels`、`CaptainAnnouncementService`、`CaptainAnnouncementText`：按飞行阶段自动生成入队广播，支持手动当前阶段、暂停/恢复/停止/重播和上一条重复，支持中英双语、Captain 音色角色以及延误、颠簸、备降场景；已验证输入和自动/手动去重，场景失效后清空旧内容；仅向统一 Global Audio Manager 入队，不合成或播放真实音频。
- 新增 `HostCaptainAnnouncementWorkspace`、WPF `CaptainAnnouncementWindow` 和主窗口“机长广播...”入口；主窗口持有广播工作区并随窗口关闭释放，自动阶段广播在工作区存续期间持续入队。窗口显示待播/活动队列与手动控制，明确标注不接真实 TTS/音频、场景输入需人工核实。
- 新增 Core 10 项、Host 4 项（共 2 个测试类）回归；本地 Core **1446/1446**、Host.Core **232/232**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R11.01–R11.05 进入 ☑️，MOD-23 转为 ☑️；真实 TTS/音色合成、真实音频输出、全局音频优先级/中断联动、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证，电脑验证 0/19。
- 提交 `f59abbe` 已推送；GitHub Actions 运行 [#51677589674](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51677589674) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️6/🔄26/⚠️1/☐11；140 追踪项 ☑️30/🔄82/⚠️1/☐27；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-24 R12.01/R12.05/V24 AI 客舱广播（离线子范围）

- 新增 Core `CabinAnnouncementModels`、`CabinAnnouncementText`、`CabinAnnouncementService`：按起飞前/滑行/巡航/下降阶段自动映射欢迎、安全须知、空中服务和到达准备广播；支持中文、英文和双语。双语广播由 `Purser`/`CabinCrew` 两个角色和两种语言组成 4 个片段，同一广播仅一个片段处于活动状态。
- 支持手动开始、暂停、恢复、停止、重播、中断和恢复被中断广播；手动与自动共享当前广播状态并去重；阶段变化会取消旧广播。音频请求只使用 `AudioRole.Purser`/`AudioRole.CabinCrew` 进入统一 `GlobalAudioManager`，不合成或播放真实音频。
- 新增 `HostCabinAnnouncementWorkspace`、WPF `CabinAnnouncementWindow` 及主窗口“客舱广播...”入口；与机长广播共享同一个 `GlobalAudioManager`。窗口可演示音频队列的开始/完成步骤，明确标注未接真实 TTS/音频与模拟器。
- 新增 Core 7 项、Host.Core 6 项回归；本地 Core **1453/1453**、Host.Core **238/238**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。仅离线逻辑、队列与 WPF 编译验证，不代表真实音色、音频输出、Windows 人工交互或 MSFS 2024 实机。
- R12.01、R12.05、V24 进入 ☑️，MOD-24 转为 ☑️；真实 TTS/音色合成、真实音频输出、全局音频优先级/中断联动、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证，电脑验证 0/19。
- 提交 `80ae63a` 已推送；GitHub Actions 运行 [#51683164060](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51683164060) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️7/🔄26/⚠️1/☐10；140 追踪项 ☑️33/🔄82/⚠️1/☐24；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-25 R12.02–R12.04 送餐广播（离线子范围）

- 新增 Core `MealServiceModels`、`MealServiceSession`、`MealServiceText`：巡航阶段可自动开始（可关闭，手动开始始终允许），手动与自动共享同一送餐状态；支持餐饮、饮料、特殊餐三类广播入队，以及手动暂停/恢复、颠簸/安全暂停、原因清除、结束和下一航班重置。颠簸/安全暂停未清除前拒绝手动恢复；结束为终止状态，晚到的自动阶段不会再启动。暂停、安全提示使用对应音频优先级并取消未播内容，请求统一使用乘务员角色进入 `GlobalAudioManager`，只入队，不合成或播放真实音频。
- 新增 `HostMealServiceWorkspace`、WPF `MealServiceWindow` 和主窗口“送餐广播...”入口：按飞机隔离服务，订阅已接受的飞行阶段变化，可演示队列开始/完成；不接真实 TTS/音频、真实颠簸/安全数据源或模拟器。
- 新增 Core 8 项、Host.Core 7 项回归；本地 Core **1461/1461**、Host.Core **245/245**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R12.02、R12.03、R12.04 进入 ☑️，MOD-25 转为 ☑️；真实 TTS/音频输出、真实颠簸/安全事件源、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证，电脑验证 0/19。
- 提交 `8288cf5` 已推送；GitHub Actions 运行 [#51685348274](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51685348274) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️8/🔄26/⚠️1/☐9；140 追踪项 ☑️36/🔄82/⚠️1/☐21；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-26 R12.06 目的地介绍（离线子范围）

- 新增 Core `DestinationIntroductionModels`、`DestinationIntroductionLibrary`、`DestinationIntroductionService`：仅在已确认的 Descent 进近前窗口、目的地明确、本航班未播且存在文案时，向统一 `GlobalAudioManager` 加入乘务长介绍；队列开始信号作为离线“首个音频帧”记为本航班已播；进入 Approach 撤销未播余量；同一会话内目的地变化、复飞不重置已播标记；新会话按新航班处理；缺文案明确跳过、不抓取或编造。内置 5 个目的地（ZBAA/ZSPD/ZGGG/ZUUU/ZLXY）的项目原创中英文城市与地标文案，不做导航数据库或 MSFS 设施映射声明。
- 新增 `HostDestinationIntroductionWorkspace`、WPF `DestinationIntroductionWindow` 和主窗口“目的地介绍...”入口；按飞机/会话隔离，订阅已接受阶段与飞行计划变化自动同步；可演示音频队列开始/完成，不接真实 TTS、音频输出或模拟器。
- 新增 Core 8 项、Host.Core 4 项回归；本地 Core **1469/1469**、Host.Core **248/248**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R12.06 进入 ☑️，MOD-26 转为 ☑️；真实 TTS/音频、真实“首个音频帧”检测、Windows 人工交互和 MSFS 2024 实机验收仍待电脑验证；电脑验证 0/19。
- 提交 `bf4b0d8` 已推送；GitHub Actions 运行 [#51689298241](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51689298241) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️37/🔄82/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-27 R13.06 分角色音频设置接入统一队列（离线子范围）

- 新增 `AudioSynthesisSettings` 与 `AudioRequest.Synthesis`：`GlobalAudioManager` 可在入队时按 `GlobalAudioSettings` 的当前角色配置，把当前语言对应的音色、音量、语速、风格与默认输出通道固化到请求；请求显式通道优先，已入队请求不受后续设置修改影响；无效角色/语言仍按既有校验拒绝。
- Host 主窗口先加载 `HostAudioSettingsWorkspace`，再用同一 `GlobalAudioSettings` 构造共享 `GlobalAudioManager`，传给机长、客舱、送餐与目的地介绍工作区；`AudioSettingsWindow` 的修改作用于后续入队请求。未接真实 TTS 合成/试听/物理输出或模拟器。
- 新增 Core 5 项回归；本地 Core **1474/1474**、Host.Core **248/248**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。仅队列配置传播与快照验证，不代表真实音色、音频输出或 Windows/MSFS 验收。
- R13.06、MOD-27 保持 🔄；真实 TTS 合成、试听、物理播放、全局暂停恢复与历史联动仍待开发/电脑验证；电脑验证 0/19。
- 提交 `0c3434b` 已推送；GitHub Actions 运行 [#51694879843](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51694879843) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️37/🔄82/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-27 R13.07 手动暂停恢复与播放历史 Host 接入（离线子范围）

- `GlobalAudioManager` 新增 `PendingRequests`（返回待播请求快照副本，不改变调度顺序）。新增 `HostAudioPlaybackWorkspace`，在 Host 层封装共享管理器的开始下一条、暂停、恢复、完成、失败、取消、移除待播和清除历史，并提供活动播报/待播/历史快照。
- 新增 WPF `AudioPlaybackWindow` 与主窗口“音频控制台...”入口：可创建不同角色/优先级/通道的离线演示请求，选择活动播报手动暂停/恢复/完成/失败/取消，显示待播请求、活动播报与内存播放历史，并清理历史。仅驱动逻辑状态机，不合成语音、不打开声卡，也不声称真实音频已暂停或播放。
- 新增 Core 1 项、Host.Core 3 项回归；本地 Core **1475/1475**、Host.Core **251/251**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- R13.07 进入 ☑️（离线子范围），MOD-27 继续保持 🔄（R13.01/R13.06 与真实 TTS、物理输出待完成）；真实音频暂停/恢复、真实播放历史采集、Windows 人工交互和 MSFS 2024 实机仍待电脑验证；电脑验证 0/19。
- 提交 `91e9fe8` 已推送；GitHub Actions 运行 [#51697004713](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51697004713) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️38/🔄81/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-28 抢占/过期 Host 控制台接入（离线子范围）

- `HostAudioPlaybackWorkspace` 扩展：按通道启动下一条、确认宿主停止（`ConfirmStopped`）、按请求设置取消/重播中断策略与 UTC 过期时间；快照的停止确认状态汇总全部逻辑通道。WPF 音频控制台加入启动通道、中断策略、过期秒数、“确认已停止”按钮，并在待播/活动/历史视图中显示相关状态。
- 新增 Host.Core 2 项回归，覆盖 Restart 中断后重排队、Cancel 丢弃、精确 playbackId 校验、过期请求清理和非默认通道抢占确认；本地 Host.Core **253/253**、Core **1475/1475**（未改 Core，沿用同次验证）、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。仅验证离线逻辑队列，不代表真实音频、PTT 或 Windows 人工验收。
- 提交 `2be0f97` 已推送；GitHub Actions 运行 [#51698586790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51698586790) 已成功（Linux acceptance、Windows acceptance 均 success）。
- R13.02/R13.03/R13.04/R13.05/R13.08 仍保持 🔄；Host 控制台已可操作抢占与过期，但 PTT 打断、从已播片段继续、真实音频停止确认和实机验证仍未完成。统计不变：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️38/🔄81/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-28 R13.05 消息过期完成审计（离线范围）

- 复核 `GlobalAudioQueue` 的绝对 UTC 过期检查与清理，以及本轮 `2be0f97` 在 `HostAudioPlaybackWorkspace`/WPF 音频控制台加入的过期秒数、过期请求不启动和测试 `HostAudioPlaybackWorkspaceTests`；离线代码、回归、文档与 CI 证据均具备。
- 将 **R13.05 消息过期** 置为 ☑️（离线子范围）；真实音频/物理播放期间过期仍需电脑验证。MOD-28 继续保持 🔄（R13.02/R13.03/R13.04/R13.08 及真实音频/PTT 片段继续待完成）；统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️39/🔄80/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 证据：`2be0f97`（GitHub Actions [#51698586790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51698586790) 成功），文档提交 `db60d96`。

## 2026-12-25 · MOD-32 R15.02 副驾驶与客舱事件记录 Host 接入（离线范围）

- 新增 `HostCrewEventRecorder`：仅在用户启动飞行记录后，将副驾驶检查单/客舱广播事件通过 `FlightRecorder` 写入；飞行 ID 不匹配、未启用对应开关或记录失败时返回 null，不补造时间戳或阶段。
- 新增 `HostCrewEventSettingsStore`（`crew-event-settings.json`，两个独立开关）、WPF `CrewEventRecordingWindow` 与主窗口“机组事件记录...”入口，可启停记录、切换开关并显示事件。
- `HostCabinAnnouncementWorkspace` 在已接受的广播开始事件上报客舱事件；`CopilotChecklistWindow` 在检查单读项/确认时上报副驾驶事件；均不连接真实语音、MSFS/COM。
- 新增 Host.Core 6 项 `HostCrewEventRecorderTests` 与 2 项客舱广播开始事件测试；本地 Core **1475/1475**、Host.Core **261/261**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- 提交 `1d0848e` 已推送；GitHub Actions 运行 [#51710723285](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51710723285) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 将 R15.02 置为 ☑️（离线范围）；MOD-32 保持 🔄（R15.01/R15.08、可选云备份及真实机组语音、Windows/MSFS 实机待做）；统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️40/🔄79/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。


## 2026-12-25 · MOD-21 R09.02 自动播报（离线子范围）

- `HostCopilotChecklistWorkspace` 增加可选 `GlobalAudioManager`、`AutoReadEnabled`（默认开启）与 `LastAudioMessage`：切换机型类别/阶段、确认、重置和复飞后自动把当前读项文本入统一队列（`AudioRole.Copilot`，中文，`AudioPriority.Routine`，取消旧提示，30 秒过期）；读取只进入 ReadOut，不自动确认。显式读取始终可入队；阶段完成或替换提示时移除旧待播请求。
- WPF `CopilotChecklistWindow` 增加自动读项开关、初始读取和入队状态显示；主窗口将共享音频管理器传入。无真实 TTS、物理音频输出或模拟器联动。
- 新增 Host.Core 4 项回归；本地 Core **1475/1475**、Host.Core **265/265**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- 提交 `e366d77` 已推送；GitHub Actions 运行 [#51712984118](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51712984118) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 将 R09.02 自动播布置为 ☑️（离线子范围）；R09.01 仍 🔄（机模联动未完成），MOD-21 保持 🔄；真实 TTS/音频、Windows 人工交互和 MSFS 2024 实机仍待电脑验证；电脑验证 0/19。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️41/🔄78/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-27 R13.01 全角色共享队列与 Host 管制回复消费者（离线子范围）

- `HostAudioPlaybackWorkspace.EnqueueControllerReply(AtcPilotMessageRoutingResult?)`：仅把已处理且文本/语言有效的管制回复以 `AudioRole.AtcController`、`AudioPriority.High`、原回复语言、取消策略和唯一 `atc-reply-` 编号入共享队列；未处理结果、空文本、无效语言被拒绝且不入队。`MainWindow` 在记录管制文本后调用该入口，入队失败只追加日志，不影响会话处理。
- 该队列现已覆盖 ATC（含管制回复与语音雷达引导）、副驾驶、机长、客舱/送餐、目的地介绍、ATIS/试听与系统警报角色；系统警报/演示请求由 Host 音频控制台入队。仅离线排队与状态，不合成语音、不打开声卡、不声称真实音频或系统级告警源已验证。
- 新增 Host.Core 2 项回归；本地 Core **1475/1475**、Host.Core **267/267**、Python **11/11**、WPF Host Release **0 警告 0 错误**（测试工程保留既有 CS1998 警告）。
- 提交 `0c9f824` 已推送；GitHub Actions 运行 [#51716937146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51716937146) 已成功（Linux acceptance、Windows acceptance 均 success）。
- 将 R13.01 置为 ☑️（离线范围）；MOD-27 保持 🔄（R13.06 与真实 TTS/物理输出待验）；统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️42/🔄77/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-28 R13.02/R13.03/R13.08 离线完成审计

- 复核 `GlobalAudioQueue`/`GlobalAudioManager` 与 Host 音频控制台：优先级顺序为 SafetyCritical → High → Normal → Routine、同级 FIFO；安全关键请求抢占同通道活动播报时必须先收到 `InterruptionRequired`，宿主确认停止后才能开始；不同逻辑通道各自只允许一条活动播报、可并行，同通道禁止重叠。Host 控制台和测试覆盖停止确认、通道启动与抢占范围。
- 回归证据：`GlobalAudioQueueTests`（优先级/FIFO、通道选择及非法通道）、`GlobalAudioManagerTests`（抢占需确认、确认后停止/重排、同通道互斥、跨通道并行、暂停时抢占）与 `HostAudioPlaybackWorkspaceTests`（控制台确认停止、通道抢占）。本地 Core **1475/1475**、Host.Core **267/267**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 代码状态在 `0c9f824`；对应 GitHub Actions 运行 [#51716937146](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51716937146)（Linux/Windows 均 success）；前置抢占与过期控制台提交 `2be0f97` 的 [#51698586790](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51698586790) 亦成功。
- 将 **R13.02、R13.03、R13.08** 置为 ☑️（离线逻辑队列范围）；R13.04 仍 🔄（音频片段续播及真实音频播放未验），MOD-28 保持 🔄；真实音频停止、物理通道绑定、PTT 打断与 Windows/MSFS 实机仍待电脑验证（PC-12/PC-13，0/19）。
- 统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️45/🔄74/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。

## 2026-12-25 · MOD-13 R06.02 Host 手动计划草稿航点级编辑（离线范围）

- `HostManualRouteWorkspace` 新增 `PreviewInsertWaypoint`、`PreviewReplaceWaypoint`、`PreviewRemoveWaypoint`、`PreviewMoveWaypoint`，复用 `ManualRouteDraftEditor` 生成整版差异审阅；非法位置/标签/首航点入向航路直接拒绝，旧基线返回 `null`，原草稿不变。
- WPF `ManualRouteWindow` 新增航点级编辑区（位置、标签、入向航路、插入/替换/删除/上移/下移）；每步先看整版差异，明确确认后才替换当前草稿；窗口仅内存状态，关闭丢弃，不写飞行计划文件。
- 新增 4 项 `HostManualRouteWorkspaceTests`；本地 Core **1475/1475**、Host.Core **272/272**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `8e71022` 已推送；GitHub Actions 运行 [#51737687152](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51737687152) 的 Linux acceptance、Windows acceptance 均 success。
- 将 **R06.02** 置为 ☑️（按原清单范围：手动输入航路和航点；真实导航数据、Windows 桌面人工操作与实机仍属电脑验证，不计入开发完成）；MOD-13 置为 ☑️；不解析真实导航、不激活计划、不连接 MSFS/COM。统计：44 模块 ☑️10/🔄25/⚠️1/☐8；140 追踪项 ☑️47/🔄72/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序继续其余未完成项中可离线验证的部分；最先为 MOD-09 R05.01 的 WPF 机场地图渲染（仅渲染已核验要素与空态，不伪造地图几何或真实设施数据；R05.02/R05.03/R05.05/R05.09 仍待真实地景/设施证据与实机验证）。MOD-12/14/15 离线可验证部分已完成，不重复作为离线项。

## 2026-12-25 · MOD-32 R15.01 Host 自动飞行事件记录（离线范围）

- 用户启动飞行记录后，`HostCrewEventRecorder` 在 `FlightStarted`/`FlightEnded` 生命周期内按飞行 ID 写入状态、阶段、航线、管制回复、复诵核对和席位/频率变化；仍复用 `FlightRecorder` 校验与 JSONL 写入，不推断缺失值，记录失败不阻断基础管制。
- `MainWindow` 在 Bridge 遥测（约 1 秒节流状态、捕获阶段/航线事件）、已处理报文（管制事件和席位变化）与 `ReadbackWindow.Verify`（复诵事件）处调用自动记录器；`HostSessionWorkspace.GetLatestCompletedHandoff` 仅提供已完成交接记录用于频率/电台。WPF 入口为“飞行事件...”。不包含真实 COM 调谐、真实音频或 MSFS 实机。
- 生命周期回归与自动事件测试：`HostCrewEventRecorderTests` 覆盖状态/航向归一、阶段、航线、管制、复诵、转频、错误飞行 ID 忽略及结束写入；本地 Core **1475/1475**、Host.Core **268/268**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `8287b9b` 已推送；GitHub Actions 运行 [#51732013814](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51732013814) 的 Linux acceptance、Windows acceptance 均 success。
- 将 **R15.01** 置为 ☑️（离线范围）；MOD-32 保持 🔄（R15.08 可选云备份、真实 MSFS/COM 与实机验证待做）；统计：44 模块 ☑️9/🔄26/⚠️1/☐8；140 追踪项 ☑️46/🔄73/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：MOD-12/14/15 的离线可验证部分已完成，整体仍为 🔄（剩余为真实 SimBrief 网络/账号、可信导航数据与 FMS/MSFS 适配器、机模接口及实机验证），不得重复作为离线开发项；下一窗口应按清单从其余未完成项中继续可离线验证的部分。

## 2026-12-25 · MOD-39 R16.09 手机及邮箱注册登录、验证与找回（离线账号边界）

- 新增 `AccountModels`、`AccountValidation`、`IAccountService`、`OfflineAccountService`、`AccountSessionVault`（`IAccountSessionVault`、`InMemoryAccountSessionVault`、`AccountScopedDataStore`）与 `AccountClient`：离线参考服务管理验证码 10 分钟有效、60 秒重发冷却、最多 5 次尝试、PBKDF2-SHA256 100000 次凭据、30 天会话与退出/找回撤销；手机号/邮箱注册、验证、登录、找回和退出；重复提交、过期/错误验证码和未知会话返回明确状态。
- 客户端只保存最小会话信息（令牌不含密码），会话仅存进程内存 vault；切换账号/离线退出清空 `AccountScopedDataStore`；离线退出返回 `SignedOutLocally` 且本地 ATC 继续；服务不可达返回 `ServiceUnavailable` 并保留当前会话；账号云特性状态经 `CloudServiceContinuity` 上报。
- 新增 `AccountServiceTests` 8 项（含跨账号隔离、离线退出、服务不可达、会话过期）。本地 Core **1519/1519**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `7a49114` 已推送；GitHub Actions 运行 [#51771978541](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51771978541) 两个作业 success。
- R16.09 置为 ☑️（离线范围）；MOD-39 置为 ☑️（离线账号边界）。真实云账号/短信/邮件、OS 受保护持久化会话、WPF 账号界面与 Windows 实机验证仍属电脑验证；统计：44 模块 ☑️12/🔄24/⚠️1/☐7；140 追踪项 ☑️57/🔄62/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-35 / R06.04、R16.01 实时航线地图的离线可验证部分（Core 计划线/自机/实飞轨迹/航段进度与失效标注；真实 MSFS 遥测与 Windows 地图渲染仍归 PC-09）。

## 2026-12-25 · MOD-40 R16.10 国内云成本记录与 R16.12 云故障本地管制边界（离线范围）

- 新增 `CloudServiceEvaluation`/`CloudServiceProvider`/`CloudServiceFreeTier`/`CloudServicePrice`/`CloudServiceEvaluationSource`、`CloudServiceEvaluationValidator` 与 `CloudServiceEvaluationJson`，配套 [data/cloud-service-evaluation.json](../data/cloud-service-evaluation.json) 和 [schema](../data/cloud-service-evaluation.schema.json)。记录腾讯云与阿里云国内短信（验证码/通知）的公开套餐价、阶梯价、免费额度条件、来源、抓取日期与限制；未登录账号、未开通服务、未核对实名/企业认证资格与实际账户报价，仅作候选资料，不选定供应商。腾讯云首次开通个人认证 100 条/企业认证 200 条国内验证码/通知短信、3 个月有效；阿里云“100 条免费短信”仅限中国境外，不计入国内免费额度；CloudBase 短信/邮箱额度未取得可核实明细。
- 新增 `CloudServiceContinuity`：账号、短信验证、云备份、语音合成四类可选云特性独立报告；`LocalBasicAtcAvailable` 恒为 true；未知/故障状态不可用，可用状态清除故障；不发起网络调用，不阻塞本地基础管制。
- 新增 Core `CloudServiceEvaluationTests` 8 项、`CloudServiceContinuityTests` 5 项，Host.Core `CloudOutageLocalAtcTests` 2 项（全部云特性故障时本地 ATC 仍处理报文，恢复不改变本地会话状态）。本地 Core **1511/1511**、Host.Core **279/279**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `f795dda`、`4a4b873`、`60c0c46` 已推送；GitHub Actions 运行 [#51757846741](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51757846741) 两个作业 success，运行 [#51758815874](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51758815874)（`60c0c46`）两个作业 success。
- 将 R16.10、R16.12 置为 ☑️（离线范围）；MOD-40 保持 🔄（R16.09 未完成；真实云账号/短信/云备份、实际账户资格与 Windows 实机未验）。统计：44 模块 ☑️11/🔄25/⚠️1/☐7；140 追踪项 ☑️56/🔄63/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序做 MOD-39 / R16.09 手机及邮箱注册登录、验证与找回的离线账号边界（服务端规则、客户端受保护会话、换账号与离线退出数据隔离；真实国内云账号/短信/邮件和 Windows 验证仍待电脑验证）。

## 2026-12-25 · MOD-20 全国航司呼号目录与识别（离线范围；R10.02 仍 🔄）

- `AirlineCallsignCatalog` 由 10 家扩展为 54 家国内公共运输承运人（2026-10 公开航司清单口径）：新增北京航空（BJN/CA，京华，AIR JINGHUA）与中航货运航空（CCO/ZY，远望，AVIC CARGO），移除国航内蒙古（CNM，蒙元/MENGYUAN）。每条记录含中文名、中文简称、中文无线电台呼号、英文名、ICAO、IATA、英文无线电呼号、经交叉核对的英文别名（`RadioAliases`）与来源（`Source`）；ICAO、中文名、中文呼号和英文无线电呼号全目录唯一。
- 目录增加 `FindAllByIataCode` 返回全部同码航司（CA 4 家：CCA/CCD/BJN/CAO；CZ 2 家：CSN/CSG）；IATA 仅用于识别与冲突说明，仍不参与语音呼号解析。`AtcIntentParser`、`TryResolveCallsign`/`TryNormalizeCallsign` 与 `AirlineCallsignReadout` 覆盖 54 家并保留前导零与尾字母读法。
- 更新 `AtcAirlineAndRouteRecognitionTests`：目录数 54，ICAO/中文名/中文呼号/英文无线电呼号唯一、字段完整且来源非空，CA/CZ 冲突查询、英文别名（Shanghai Air/China United/Bo Hai/Shunfeng）、中文别名（浪花）、CNM 不存在、BJN/CCO 识别与中英文读法。本地 Core **1498/1498**、Host.Core **277/277**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `f2a96da` 已推送；GitHub Actions 运行 [#51753147964](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51753147964) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R10.01、R10.03、R10.04、R10.05 置为 ☑️（离线范围）；R10.02 保持 🔄（54 家已用 FAA JO 7340.2P、CAAC 公告与公开航司清单交叉核对，逐家最终核实与真实语音/发音验收未完成）；MOD-20 保持 🔄。统计：44 模块 ☑️11/🔄24/⚠️1/☐8；140 追踪项 ☑️54/🔄65/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：R10.02 剩余为逐家官方来源核实与真实语音/发音验收，不再作为离线代码项。按清单顺序复核 MOD-21 R09.01 与 MOD-27–MOD-38 的剩余项后，确认它们均依赖真实机模/MSFS/COM/音频/外部来源；下一项可离线推进的是 MOD-39 R16.09 账号离线边界或 MOD-40 R16.10/R16.12（国内云成本记录、云故障时保留本地基础管制），以最新交接为准；MOD-42/43 依赖 Windows 安装环境。

## 2026-12-25 · MOD-34 R15.05–R15.07 Host 着陆分析入口（离线范围）

- 新增 `HostLandingAnalysisWorkspace` 与 WPF `LandingAnalysisWindow`，主窗口增加“着陆分析...”入口；只读分析操作员选择的着陆请求 JSON（采样、跑道几何、气象与评分规则取自文件）；`Samples` 为空时按 `FlightId` 从本机航班记录读取 `StatusObserved` 事件构造样本，只使用实际记录到的字段。不连接 MSFS/COM，不改变飞行或电台状态。
- 请求文件超过 2 MiB、JSON/形状无效、缺少时间策略、无可用样本或归档检索有问题时显式报告，不生成未经验证的合格结论；姿态、构型等未记录字段仍标注缺测。报告展示每次接地的指标/缺测原因、弹跳/再次着陆、评分与规则、复飞。
- 新增 5 项 `HostLandingAnalysisWorkspaceTests`；本地 Core **1475/1475**、Host.Core **277/277**、Python **11/11**、WPF Host Release **0 警告 0 错误**。
- 提交 `c997cab` 已推送；GitHub Actions 运行 [#51739517735](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51739517735) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R15.05、R15.06、R15.07 置为 ☑️（离线范围）；MOD-34 置为 ☑️；真实 MSFS/COM、真实天气/机型/跑道规则数据、Windows 桌面人工操作与实机验证仍属电脑验证。统计：44 模块 ☑️11/🔄24/⚠️1/☐8；140 追踪项 ☑️50/🔄69/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：MOD-09 R05.01 的 WPF 地图渲染缺少已核验的机场地图要素数据源，离线阶段无法真实呈现，不重复作为离线项；按清单顺序最先可离线推进的是 MOD-20 R10.01–R10.05 的全国航司目录、英文无线电名称与呼号读音/航班号匹配（真实语音、发音验收与 Windows 实机仍待电脑验证）。MOD-12/14/15 离线可验证部分已完成，不重复作为离线项。

## 2026-12-25 · MOD-35 R06.04、R16.01 离线航线地图与 Host 只读显示（离线范围）

- 新增 `RouteMapModels`、`RouteMapService`：计划线、实际轨迹、自机与已核实进度分层；缺少坐标的航点不猜测、不跨缺口连线；位置过期时停更进度并把自机标记为失效；按计划版本与航点序号推进，不跳到后续同名航点；改版重置进度但保留已飞轨迹。
- Host 新增“航线地图...”只读窗口和 Canvas 投影图层，`MainWindow` 从 Bridge 遥测写入 `FlightTrackRecorder`，`HostSessionWorkspace.GetActiveFlightPlan` 提供活动计划；不连接 MSFS/COM，不修改飞行或电台状态。
- 新增 `RouteMapServiceTests` 7 项与 `HostFlightPlanTests.ActiveFlightPlanAccessorReturnsActivatedPlanOnly` 1 项；本地 Core **1526/1526**、Host.Core **280/280**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `82f657b` 已推送；GitHub Actions 运行 [51780774618](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51780774618) 的 Linux acceptance、Windows acceptance 均 success。
- R06.04、R16.01 置为 ☑️（离线范围）；MOD-35 置为 ☑️（离线核心与 Host 只读显示）。真实 MSFS 计划/遥测接入、Windows 地图窗口人工操作与实机验证仍属 PC-09；统计：44 模块 ☑️13/🔄23/⚠️1/☐7；140 追踪项 ☑️59/🔄60/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-41 / R16.05、V41 主界面与模块 UI、无线电面板的离线可验证部分（真实 COM/音频与 Windows 实机仍归 PC-15）；MOD-36/37、MOD-38 R16.04 需 MSFS 或真实外部来源，MOD-42/43 需 Windows 安装与兼容环境。

## 2026-12-25 · MOD-41 V41 无线电面板与快捷键冲突检查（离线范围）

- 新增 `RadioPanelModels` 与 `RadioPanelService`（含 `RadioPanelShortcutAnalyzer`）：从当前会话与无线电状态构建只读面板快照，显示 COM1/COM2 主备频率、可用/过期/缺测状态、模拟器发射选择与面板判定发射电台、当前/预期下一/待转频席位、联系状态、待确认复诵与最近发送结果；缺少或过期数据显式标注，不猜测频率、不调谐电台。
- PTT、复诵、转频快捷键使用统一设置 `HostRadioPanelShortcutStore`（`radio-panel-shortcuts.json`，默认 F8/F9/F10）；无效键或同一按键绑定多个动作（尤其复诵与转频）为硬冲突并在保存前拒绝，问题和冲突在面板显示。该设置不注册全局快捷键。
- Host 新增“无线电面板...”只读窗口；`MainWindow` 从 Bridge 遥测解析 `com1Khz`/`com2Khz`/主备频率与 `transmitRadio`，断连或无效遥测时清除/保持未知；未接入真实 COM、音频、全局按键捕获或自动改频。
- 新增 Core `RadioPanelServiceTests` 7 项、Host.Core `HostRadioPanelWorkspaceTests` 7 项；本地 Core **1533/1533**、Host.Core **287/287**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `f32a5b7` 已推送；GitHub Actions 运行 [#51783851057](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51783851057) 的 Linux acceptance（job 160089300653）、Windows acceptance（job 160089300303）均 success。
- 将 V41 置为 ☑️（离线范围）；R16.05 仍为 ☐（仪表板与完整功能页未开始），MOD-41 由 ☐ 调整为 🔄。统计：44 模块 ☑️13/🔄24/⚠️1/☐6；140 追踪项 ☑️60/🔄59/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-41 R16.05 的离线可验证部分（主仪表板/功能页统一会话快照与入口）；真实 COM/音频、全局快捷键注册与 Windows 实机验证归 PC-15。MOD-42/43 需 Windows 安装与兼容环境，MOD-36/37、MOD-38 R16.04 等需 MSFS 或真实外部来源。

## 2026-12-25 · MOD-41 R16.05 仪表板与功能页（离线范围）

- 新增 `DesktopShellModels` 与 `MainDashboardService`：固定仪表板合成连接、当前席位、收发、电台与人工接管状态，缺失/过期/等待转频显式标注并对问题去重；内置七个功能页目录（计划与导航、机场与雷达、机组与客舱、语音、记录与回放、账户与更新、诊断），标明可用/部分可用/不可用；不编造遥测、不强制登录。
- `MainWindow` 增加顶部固定仪表板与“功能页...”入口；`ModulePagesWindow` 将页面动作路由到现有桌面入口；账户与更新、机场与雷达等未接入部分明确标注；不连接真实 COM/音频、不注册全局快捷键。
- 新增 Core `MainDashboardServiceTests` 6 项；本地 Core **1539/1539**、Host.Core **287/287**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `901e4d0` 已推送；GitHub Actions 运行 [51787605701](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51787605701) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R16.05 置为 ☑️（离线范围）；MOD-41 由 🔄 调整为 ☑️（离线范围；真实 COM/音频、全局快捷键与 Windows 界面人工操作仍属 PC-15，账户/更新窗口归 PC-16/PC-17 对应项）。统计：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️61/🔄58/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：复核剩余未完成项（MOD-36/37 模拟器交通与联机、MOD-38 R16.04 真实外部来源、MOD-42/43 Windows 安装与兼容环境、R01.10 实机证据、R10.02 发音与语音、V01 真实模型、MOD-40 云服务提供方等）均需 Windows/MSFS 2024、真实 COM/音频或外部来源；离线可验证部分已按清单顺序完成，等待用户提供 Windows 测试环境后按 [PC_VERIFICATION.md](PC_VERIFICATION.md) 统一验证。

## 2026-12-26 · MOD-04 R17.04 Host 离线放行/改航状态入口（离线子范围；MOD-04 仍 🔄）

- 新增 `HostRouteReleaseCoordinator`（Host.Core）与 `RoutePreviewWindow` “放行 / 改航”页：按会话键持有独立 `RouteReleaseGate`；审核航线包按原字节固定独立 SHA-256；支持激活、锚点改航、取消待处理改航；拒绝保留当前快照并返回稳定错误码；不接 COM/MSFS/AtcSession，不生成许可或转频。
- `MainWindow`、`CoverageWindow` 共享同一协调器并传当前会话 ID；无选中会话时使用 `__preview__` 预览键。
- 新增 `HostRouteReleaseCoordinatorTests` 6 项；本地 Core **1539/1539**、Host.Core **293/293**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `11b94c7` 已推送；GitHub Actions 运行 [51853620585](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51853620585) 的 Linux acceptance、Windows acceptance 均 success。
- R17.04、MOD-04 保持 🔄（完整航路点/扇区解析、实际飞行计划接入、真实 COM 与实机仍待完成）；统计不变：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️61/🔄58/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-09 / R05.01 独立机场地图的剩余离线部分（现有离线图层组装与 Host 入口已具备，缺少 WPF 真渲染/窗口；真实设施数据与实机仍归 PC-04/PC-05）。之后处理 MOD-43 / R16.08 安全退出与凭据清理的离线部分；MOD-36/37/42、MOD-38 R16.04、R01.10 实机、R10.02 语音等仍依赖 Windows/MSFS/真实 COM/外部来源。

## 2026-12-26 · MOD-09 R05.01 独立机场地图离线渲染（离线范围）

- 新增 `HostAirportMapWorkspace`：严格 JSON 读取操作员选择的机场地图请求（2 MiB 上限，拒绝重复属性/未知成员），按可信来源、同一机场、UTC 30 秒内、要素集合完整与唯一要素 ID 调用 `AirportMapService.BuildMapView`；评估时间默认主机 UTC，也可显式提供 UTC 快照时间；不可靠几何保留但清空坐标，不画到 (0,0)。
- 新增 WPF `AirportMapWindow` 与主窗口“机场地图...”入口：以 Canvas 按东向/北向 mm 绘制可靠点要素，支持跑道/滑行道/机坪/机位图层开关；显示图层说明、要素清单、未绘制要素和问题；不连接 MSFS/COM 或实时交通。
- `AirportMapService` 地图说明改为“供独立地图窗口渲染，不代表实时模拟器数据”。
- 新增 `HostAirportMapWorkspaceTests` 5 项；本地 Core **1539/1539**、Host.Core **298/298**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `51c552c` 已推送；GitHub Actions 运行 [51854879532](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51854879532) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R05.01 置为 ☑️（离线范围）；MOD-09 保持 🔄（R05.02/R05.03/R05.05/R05.09 的实时设施证据与实机验证未完成）。统计：44 模块 ☑️14/🔄23/⚠️1/☐6；140 追踪项 ☑️62/🔄57/⚠️1/☐20；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单顺序推进 MOD-43 / R16.08 安全退出与凭据/会话文件清理的离线可验证部分；真实 MSFS/COM、Windows 安装/兼容环境与外部服务验证继续挂起在 PC 清单。

## 2026-12-26 · MOD-43 R16.08 安全退出、凭据与会话文件清理（离线范围）

- 新增 `HostSafeExitService`：应用数据目录下 `active-session.json` 会话标记（schema v1，进程编号+进程启动时间）；`session-policy.json` 持久化网吧模式；网吧模式正常退出清理凭据/账号设置（`simbrief-authorization.json`、`simbrief-settings.json`、`doubao-stt-settings.json`、`doubao-tts-settings.json`）及会话文件（`processed-events.jsonl`、`flight-identities.jsonl`、`history/`、`flights/`），保留音频/机模/回读等非敏感偏好；家庭模式保留本地数据。
- 启动时 `RecoverPreviousSession` 先于历史/航班存储创建：上一会话进程仍存活则保留标记，进程已死亡按标记或当前策略清理；无效标记只报告、不删除；清理限制在应用数据目录、拒绝重解析点、失败保留标记下次重试。`MainWindow` 增加“网吧模式（退出时清理凭据与会话文件）”复选框，`OnClosed` 在停采集/释放 Bridge 后调用 `CompleteSession`。
- 新增 `HostSafeExitServiceTests` 9 项；本地 Core **1539/1539**、Host.Core **307/307**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `230c278` 已推送；GitHub Actions 运行 [51856831909](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51856831909) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R16.08 置为 ☑️（离线范围）；MOD-43 由 ☐ 调整为 🔄（R16.13 发布打包、兼容矩阵与验收记录未完成；Windows 安装/网吧环境未验）。统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️63/🔄57/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：复核并推进剩余可离线子项（先评估 MOD-19 / R03.03 驾驶舱手调检测的离线检测子范围）；MOD-36/37 交通与联机、MOD-42 安装程序、MOD-43 R16.13、R16.04 真实来源、R01.10 实机证据等需 Windows/MSFS/外部环境。

## 2026-12-26 · MOD-19 R03.03 驾驶舱手调检测（离线范围）

- 新增 `CockpitManualTuningDetector` 与 `CockpitManualTuningModels`：比较同一 COM 的连续观测，支持调用方传入预期的活动/备用频率；未匹配预期的变化返回 `ManualChange`，匹配预期返回 `ExpectedChange`，不可用/缺测重置基线，过期或重复时间戳的观测被忽略。检测器只报告变化，不调谐电台、不取消命令或改变会话；调用方命中后停止自动流程、重读设备并转人工确认。
- `HostRadioPanelWorkspace.ObserveTelemetry` 解析 Bridge 遥测后对 COM1/COM2 运行检测，手调命中写入面板 `Issues`；`ClearTelemetry`、基线与不可用状态清除提示。无线电面板仍为只读，不连接真实 COM/音频。
- 新增 Core `CockpitManualTuningDetectorTests` 9 项、Host.Core `HostRadioPanelWorkspaceTests` 1 项；本地 Core **1548/1548**、Host.Core **308/308**、Python **11/11**、WPF Host Release **0 警告 0 错误**（Core 测试工程保留 1 个既有 CS1998 警告）。
- 提交 `bdc43b0` 已推送；GitHub Actions 运行 [51858133566](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/51858133566) 的 Linux acceptance、Windows acceptance 均 success。
- 将 R03.03 置为 ☑️（离线范围）；MOD-19 保持 ⚠️（R03.04 真实主备读回及实机手调、自动流程撤权与六种组合仍待 PC-03/LIVE-01/02 验证）。统计：44 模块 ☑️14/🔄24/⚠️1/☐5；140 追踪项 ☑️64/🔄56/⚠️1/☐19；电脑验证 0/19，完整产品验收 0/44。
- 下一项：按清单复核剩余开发项的可离线子范围；安装/发布（R16.13）、云备份（R16.06/R16.07）、真实来源（R16.04）、交通与联机（R04.02/R16.02/R16.03/R04.03）及实机/语音项当前依赖 Windows、MSFS 2024、外部服务或真实设备，按电脑验证清单挂起，不因等待而虚构完成。

## 2026-12-26 · MOD-01 R01.10 Host 离线许可审核预览（离线子范围；MOD-01 仍 🔄）

- 新增 `HostClearanceReviewWorkspace`：操作员选择请求 JSON，显式声明呼号、机场、席位/阶段、申请意图与证据输入；未提供 policy 时默认不信任任何观测来源，METAR 必须可解析并同时提供观测时间。审核通过真实 `OperationalClearanceGate` 与临时 `AtcSession`（使用 `OfflineOperationalClearanceEvidenceProvider`）执行；结果仅表示可提交管制员复核，不表示已发出许可。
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

<a id="r0104-identity-invalidation-ci81"></a>
## 2026-12-28 · R01.04 身份清理 CI #81 完成

提交 `5c993b5` 修正同一呼号的规范化比较。呼号大小写或首尾空白变化不会清理状态，真实身份变化仍会撤销旧计划、复诵、播报、交接和转频授权。GitHub Actions [CI #81](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/52172928408) 的 Linux/Windows 双作业均 success。Linux Core 1677/1677、Host.Core 364/364、Python 11/11；Windows 定向回归、WPF 构建、官方 SDK Bridge 编译/链接及 Bridge Monitor 打包均通过。

这仍是离线 Core 安全修复。Bridge 自动身份发现、Host 生命周期完整接线、COM/TTS 链和真实 MSFS 2024 验证没有完成，因此 R01.04、2-2 和 2-3 的总体状态不变。
