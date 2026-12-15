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
- Airport identity catalogue contains 270 official CAAC list records with unique internal IDs and per-page provenance. City names, per-airport scheduled-service status and MSFS scene identifiers remain unverified.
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

## M1-04A — Official airport identity registry (completed)
- [x] Read the CAAC transport-airport directory snapshot dated 2025-12-31 across all 27 pages.
- [x] Register 270 airport identity records, with 270 unique internal IDs and names.
- [x] Preserve the source page number and URL for every record.
- [x] Add a versioned airport catalogue model, JSON reader/writer and structural validator.
- [x] Add airport-catalog.schema.json with a fixed 270-record baseline.
- [x] Add tests for the official record count, uniqueness, provenance, safe unknown fields, policy and JSON round-trip.
- [x] Verify the M1-04A GitHub Actions run for the exact commit.
- [ ] Verify MSFS 2024 airport-scene identifiers individually.
- [ ] Verify scheduled-service status per airport. The official aggregate is 266; the list does not identify the four airports without scheduled service.
- No frequencies were generated or imported in this subtask. The production frequency master remains empty.
- M1-04A acceptance: commit 3701607bcd9f5474ae491bbfc0d5c31b4b060869; CI run 49541858505 succeeded; Release build passed with 0 warnings and 0 errors; 91 tests passed, 0 failed, 0 skipped.

## M1-04B1 — First verified city-mapping batch (completed)
- [x] Add cityMappingStatus and cityMappingSourceUrl to every airport identity record.
- [x] Verify 10 core airports' city associations from government, airport-operator, CAAC or airline sources.
- [x] Store a separate evidence URL for each verified mapping.
- [x] Keep the remaining 260 city mappings explicitly unverified.
- [x] Keep all MSFS scene identifiers unverified; no simulator was available for scene inspection.
- [x] Add regression tests for verified-city evidence and rejection of a verified mapping without a source URL.
- [x] Verify the M1-04B1 GitHub Actions run for the exact commit.

## M1-04B2 — Second verified city-mapping batch (completed)
- [x] Verify 10 additional airport-to-city mappings from government, CAAC, airport-operator or airline sources.
- [x] Store a separate evidence URL for each verified mapping.
- [x] Increase verified airport-to-city mappings from 10 to 20; keep the remaining 250 unverified.
- [x] Keep all MSFS scene identifiers unverified; no simulator was available for scene inspection.
- [x] Extend tests to assert the exact 20 verified airport/city pairs.
- [x] Verify the M1-04B2 GitHub Actions run for the exact commit.

## Current development phase
Phase 2 — Core capability development; M1-04B2 second city-mapping batch accepted.

M1-04B2 acceptance: commit b78bd6d3c35d252ed1f19c4d17675ad906741ef9; CI run 49544848747 succeeded; Release build passed with 0 warnings and 0 errors; 93 tests passed, 0 failed, 0 skipped.

## Next task
M1-04B3 — remaining airport city mappings and simulator-scene inventory:
- Verify the remaining 250 airport city names and map them to stable project city IDs.
- Verify MSFS 2024 scene identifiers only from an actual simulator scenery inventory or simulator test; leave unsupported/missing scenes explicitly unmatched.
- Create city terminal nodes and ACC sectors only after the relevant airport mappings are verified.
- After city grouping is sufficiently complete, allocate project-authored fictional frequencies in small batches and add explicit handoff routes.
- Run airport and frequency validators after each batch.
- Keep real MSFS radio I/O gated on the Windows/SimConnect adapter and simulator tests.

## Product acceptance still pending
The complete user-facing readback, frequency and controller modules remain incomplete. Automatic/manual voice readback, STT/TTS, actual radio I/O, city/scene mapping, fictional frequency allocation, airport facilities data and simulator integration still require implementation. No product module is marked fully complete yet.

## Development gates
1. Implement one bounded task at a time.
2. Add/update tests with each behavior change.
3. Run CI and inspect the exact commit's result.
4. Update docs and checkboxes only after acceptance.
5. Commit directly to main; never create a branch.
6. Do not claim MSFS integration without a Windows MSFS 2024 test.
