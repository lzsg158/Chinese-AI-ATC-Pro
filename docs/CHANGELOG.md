# Changelog

All notable project changes are recorded here.

## 2026-12-15 — M1-07 unified ATC session event journal
Commit: f9321da58a5c9f69e379a8e035b0f90d1d323a4e
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49550147583 (121 passed, 0 failed, 0 skipped; Release build succeeded)
- Added stable session IDs, unique event IDs, monotonic per-session sequence numbers and non-decreasing UTC timestamps.
- Correlated pilot messages and controller responses.
- Recorded readback instruction assignment, mode changes, trigger waits, dispatch, verification and correction.
- Recorded accepted/rejected phase transitions and controller handoff start, rejection, completion and cancellation.
- Exposed a read-only event journal while retaining existing typed histories.
- Durable persistence, search and export remain later product work.


## 2026-12-15 — M1-06 deterministic Chinese readback correction phraseology
Commit: ecb4689814d2cf1975a1ae367dbff05a9183e0d1
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49548858477 (110 passed, 0 failed, 0 skipped; Release build succeeded)
- Added a deterministic correction builder for incorrect and incomplete readbacks.
- Identifies wrong or missing callsign, runway, altitude, heading and speed fields.
- States the expected value and the reported wrong value where available.
- Rejects mismatched instruction IDs and correction data inconsistent with the pending clearance.
- Keeps the original pending instruction active until the readback is correctly verified.
- Actual TTS correction playback remains pending for the voice stage.


## 2026-12-15 — M1-05 Core readback dispatch modes
Commit: b54cb07f34a5a89f252f188dfd4f2b8d52f40189
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49547530848 (102 passed, 0 failed, 0 skipped; Release build succeeded)
- Added automatic, manual-click and push-to-talk readback modes to the Core session.
- Automatic mode generates a deterministic readback text payload when a protected instruction is assigned.
- Manual-click and push-to-talk modes require their matching explicit trigger.
- Added duplicate-dispatch protection and retained pending instructions until correct verification.
- Correct readback clears the pending dispatch; incorrect readback leaves it active.
- This is Core text dispatch only; actual TTS playback and audio scheduling remain in the later voice stage.
- Corrected the development gate: Phase 1 remains active; Phase 2 nationwide data work is locked until Phase 1 acceptance.


## 2026-12-15 — M1-04B2 second verified city-mapping batch
Commit: b78bd6d3c35d252ed1f19c4d17675ad906741ef9
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49544848747 (93 passed, 0 failed, 0 skipped; build 0 warnings/errors)
- Added 10 additional evidence-backed airport-to-city mappings, increasing the verified total from 10 to 20.
- Preserved separate government, CAAC, airport-operator or airline evidence URLs for each mapping.
- Kept the remaining 250 city mappings and all MSFS scene identifiers unverified.
- Extended the airport catalogue regression test to assert all 20 exact airport/city pairs.
- No frequency values were generated or imported; the production frequency master remains empty.
- M1-04B2 accepted after Release build and all 93 automated tests passed.

## 2026-12-15 — M1-04B1 first verified city-mapping batch
Commit: 2c98045cc24629abc927205ed818f828f1c47563
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49543732052 (93 passed, 0 failed, 0 skipped; build 0 warnings/errors)
- Added explicit city-mapping status and per-record evidence URL fields.
- Verified 10 core airport-to-city mappings from independent government, airport-operator, CAAC or airline sources.
- Kept 260 other city mappings and all MSFS scene identifiers unverified.
- Added validator rules and regression tests requiring source evidence for verified city mappings.
- No real ATC frequency data was added; the production frequency master remains empty.
- M1-04B1 accepted after Release build and all 93 automated tests passed.

## 2026-12-15 — M1-04A official airport identity registry
Commit: 3701607bcd9f5474ae491bbfc0d5c31b4b060869
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49541858505 (91 passed, 0 failed, 0 skipped; build 0 warnings/errors)
- Added 270 airport identity records transcribed from the CAAC 2025-12-31 transport-airport directory (27 pages).
- Added sequential project IDs and page-level source provenance for every record.
- Left city mapping, airport-level scheduled-service status and MSFS scene identifiers unverified instead of inferring them.
- Added AirportCatalog models, JSON reader/writer, validator, JSON Schema and regression tests.
- The production fictional frequency plan remains empty; no real-world frequency data was imported.
- M1-04A accepted after Release build and all 91 automated tests passed.

## 2026-12-15 — M1-03 fictional frequency catalogue and radio handoff
Commit: 00563310fe21027abe9a5d718bd6d5deba4de532
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49538822829 (84 passed, 0 failed, 0 skipped)
- Added typed versioned frequency plan models and JSON reader/writer.
- Added validation for COM range, frequency precision, 25 kHz grid and supported 8.33 kHz channel labels.
- Added relationship and handoff-route validation plus duplicate enabled-frequency detection within a simulated region.
- Added COM active/standby radio adapter contracts.
- Added manual and automatic handoff coordination; active controller changes only after a fresh active-frequency observation matches the catalogue target.
- Added tests for catalogue structure, radio mismatch/failure, readback gating and manual/automatic transfer.
- Real SimConnect radio I/O and national frequency data population remain pending.

## 2026-12-15 — M1-02 flight-phase state machine and controller handoff
Implementation/test commit: bc20546261236021829ba7a2632ee188fed76e99
CI run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49533020732
- Added deterministic flight-phase transition rules with stale-state rejection.
- Added phase-to-controller mapping.
- Added active, expected and pending controller state separation.
- Added readback-pending handoff gate and a test proving a correct readback unlocks handoff initiation.
- Added radio-verification gate before changing the active controller.
- Added cancellation of stale pending handoffs after phase changes.
- Added regression coverage; build succeeded with 0 warnings/errors and 53 tests passed.

## 2026-12-15 — M1-01 structured readback verification
Commit: 67bd2b9111434defd50c5909549de78c802066a3
- Added a structured pending instruction model.
- Added text readback verification for callsign, runway, altitude, heading and speed.
- Added correct, incorrect, incomplete and no-pending result states.
- Pending instructions remain active after incorrect or incomplete readbacks and clear only after a correct readback.
- Added runway parsing for numeric and Chinese digit forms.
- Added regression tests; CI passed 17 tests.

## 2026-12-15 — Engineering foundation
Commit: 258d255ab780471f30566aa7d50894263dbe2441
- Added the product-wide requirements checklist and explicit completion policy.
- Added project master, decisions, API reference, testing, development status and handoff documents.
- Added a .NET 8 MSTest project for the existing ATC Core baseline.
- Extended GitHub Actions to build the Core/Demo project and run the Core tests.
- CI result: 7 passed, 0 failed, 0 skipped.
