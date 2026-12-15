# Development Status

Last updated: 2026-12-15

## Repository state
- Repository: lzsg158/Chinese-AI-ATC-Pro
- Canonical branch: main only. Do not create branches or a replacement repository.
- M1-02 implementation commit: bc20546261236021829ba7a2632ee188fed76e99.
- M1-02 GitHub Actions run 49533020732 succeeded: Release build passed with 0 warnings and 0 errors; 53 tests passed, 0 failed, 0 skipped.
- CI: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49533020732.
- The current assistant execution environment has no .NET SDK; GitHub Actions is the authoritative build/test runner until a suitable Windows/.NET environment is available.

## Existing implementation baseline
- .NET 8 Core library, deterministic Chinese intent parser, conservative response engine and single-aircraft session.
- .NET 8 console demo and offline HTML phone demo.
- Architecture, roadmap, airport coverage, fictional frequency schema and project handoff documents.
- Automated MSTest project under tests/ChineseAiAtc.Core.Tests.
- Core text readback verifier checks callsign, runway, altitude, heading and speed against a pending structured instruction.
- Airport catalogue baseline is 270, but airportRecords is empty.
- Frequency master has empty regions, cities, airports and handoffRoutes.
- No actual MSFS 2024 SimConnect Bridge or real simulator integration is complete.

## Completed engineering tasks
- [x] Create automated Core unit-test project and GitHub Actions test workflow.
- [x] Add durable product requirements, project master, decisions, API reference, testing and handoff documents.
- [x] Verify Core build and baseline tests.
- Evidence: commit 258d255ab780471f30566aa7d50894263dbe2441; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49528107029; 7 tests passed.

## M1-01 — Structured readback verification core (completed)
- [x] Add structured pending instruction model.
- [x] Verify callsign, runway, altitude, heading and speed.
- [x] Distinguish correct, incorrect, incomplete and no-pending-instruction results.
- [x] Keep a pending instruction after an incorrect/incomplete readback.
- [x] Clear the pending instruction only after a correct readback.
- [x] Add regression tests.
- Evidence: commit 67bd2b9111434defd50c5909549de78c802066a3; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49529120442; 17 tests passed.

## M1-02 — Flight-phase state machine and logical controller handoff (Core complete)
- [x] Add explicit, deterministic flight-phase transition rules.
- [x] Require the expected current phase to reject stale transition events.
- [x] Reject invalid phase skips, duplicate transitions and unknown target phases.
- [x] Map each flight phase to its responsible controller position.
- [x] Track active controller, expected next controller and pending handoff separately.
- [x] Block handoff initiation while a readback instruction is pending.
- [x] Permit handoff initiation after a correct readback.
- [x] Do not change the active controller until active COM frequency verification is reported.
- [x] Cancel a pending handoff when a phase change makes its target stale.
- [x] Add transition, controller mapping, readback gate and handoff regression tests.
- [ ] Verify actual COM frequency and perform real automatic/manual radio tuning; requires later radio/SimConnect integration.
- Evidence: implementation/test commit bc20546261236021829ba7a2632ee188fed76e99; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49533020732; 53 tests passed.

## M1-03 — Fictional frequency catalogue and radio handoff contract
- [x] Add typed, versioned frequency-plan models matching the project JSON format.
- [x] Add JSON reader/writer with COM-unit string enum support.
- [x] Validate COM band range, decimal precision, 25 kHz raster and supported 8.33 kHz channel labels.
- [x] Validate region/city/airport/position/sector relationships and handoff route references.
- [x] Detect duplicate enabled frequencies within the same simulated control region; permit reuse across distinct regions.
- [x] Add COM1/COM2/COM3 active/standby radio observation and tune interfaces.
- [x] Add manual and automatic standby-frequency handoff orchestration with active-frequency re-read verification.
- [x] Replace caller-supplied boolean handoff confirmation with a timestamped radio observation matching the configured frequency and COM unit.
- [x] Add regression tests for catalogue loading, relationships, duplicate assignments, channel raster, radio mismatch, manual/automatic transfer and readback gating.
- [ ] Implement and test a real MSFS 2024 SimConnect COM radio adapter on Windows.
- [ ] Populate nationwide airport, city, ACC and handoff-route data. The production frequency master remains an empty, explicit catalogue skeleton; the sample file is fictional test data only.
- M1-03 acceptance: commit 00563310fe21027abe9a5d718bd6d5deba4de532; CI run 49538822829 succeeded; Release build passed and 84 tests passed, 0 failed, 0 skipped.

## Current development phase
Phase 2 — Core capability development.

## Next task
M1-04 — Nationwide airport and fictional frequency data population:
- Import and normalize the approved project airport catalogue identifiers and city/region grouping.
- Create standard DEL/GND/TWR/DEP/APP positions and optional APRON positions.
- Add project-authored fictional frequencies in small, reviewable batches.
- Build city terminal and ACC sector records plus explicit handoff routes.
- Run the M1-03 validator after every batch; do not invent missing airport identities or claim national coverage before the data is complete.
- Keep real MSFS radio I/O gated on the Windows/SimConnect adapter and simulator tests.

## Product acceptance still pending
The complete user-facing readback, frequency and controller modules remain incomplete. Automatic/manual voice readback, STT/TTS, actual radio I/O, airport coverage data and simulator integration still require implementation. No product module is marked fully complete yet.

## Development gates
1. Implement one bounded task at a time.
2. Add/update tests with each behavior change.
3. Run CI and inspect the exact commit's result.
4. Update docs and checkboxes only after acceptance.
5. Commit directly to main; never create a branch.
6. Do not claim MSFS integration without a Windows MSFS 2024 test.
