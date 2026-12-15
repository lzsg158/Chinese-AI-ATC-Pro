# Project Handoff

Last updated: 2026-12-15

## Project
- Name: Chinese AI ATC Pro
- Target: MSFS 2024
- Repository: https://github.com/lzsg158/Chinese-AI-ATC-Pro
- Branch: main only
- No branch creation; no repository recreation.

## User authorization
The user has authorized staged development. Continue one bounded task at a time.

## Accepted implementation commits
- Engineering foundation: 258d255ab780471f30566aa7d50894263dbe2441; CI run 49528107029; 7 tests passed.
- M1-01 structured readback verification: 67bd2b9111434defd50c5909549de78c802066a3; CI run 49529120442; 17 tests passed.
- M1-02 flight phase and controller handoff Core: bc20546261236021829ba7a2632ee188fed76e99; CI run 49533020732; 53 tests passed, 0 failed, 0 skipped.

## Completed development tasks
- [x] Engineering foundation: project requirements/checklist, decision records, testing policy, handoff documents and GitHub Actions test workflow.
- [x] M1-01 Core readback verification: structured pending instruction; checks callsign, runway, altitude, heading and speed; returns correct/incorrect/incomplete/no-pending; keeps incorrect/incomplete instructions pending and clears only after a correct readback.
- [x] M1-02 Core flight-phase state machine: guarded phase graph and stale-event rejection.
- [x] M1-02 phase-to-controller mapping and active/expected/pending controller state separation.
- [x] M1-02 handoff is blocked by pending readback; correct readback permits handoff initiation.
- [x] M1-02 active controller does not change until radio verification is reported; stale pending handoffs are cancelled when phase changes.
- [x] M1-02 regression tests and CI acceptance.

## Product baseline and limitations
- .NET 8 Core, parser, response engine, session and console demo exist.
- Offline phone demo exists.
- No MSFS SimConnect Bridge or real simulator integration is complete.
- Airport catalogue baseline is 270, but airportRecords is empty.
- Fictional frequency plan has empty regions, cities, airports and handoffRoutes.
- Flight phase transitions are explicit Core events. They are not yet inferred from live MSFS telemetry.
- The handoff confirmation method currently accepts a radio-verification result as an integration seam. The Core does not read or tune COM radios.
- Readback verification currently operates on text and structured instructions. Automatic/manual UI controls, STT/TTS, key/PTT input and spoken correction are not implemented.
- No product module should be marked fully complete until all of its requirements pass.

## M1-03 implementation scope
- Typed, versioned frequency-plan models matching data/frequency-plan.schema.json.
- JSON reader/writer for project-owned fictional frequency data.
- Validation for COM band bounds, decimal precision, 25 kHz raster and supported 8.33 kHz channel labels.
- Referential integrity across region, city, airport, terminal position, ACC sector and handoff route IDs.
- Duplicate active frequency detection within each simulated control region; cross-region reuse is allowed.
- IRadioController contract for reading active/standby COM values, tuning standby and activating standby.
- RadioHandoffCoordinator for route-gated manual and automatic transfer, including standby readback and active-frequency verification.
- AtcSession handoff completion requires a fresh RadioState matching the target frequency and COM unit; a caller-supplied boolean is no longer sufficient.
- Core contract only. No real MSFS radio I/O exists yet.

## M1-03 acceptance
Accepted: implementation commit 00563310fe21027abe9a5d718bd6d5deba4de532; GitHub Actions run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49538822829 succeeded; 84 tests passed, 0 failed, 0 skipped.

## Next task after acceptance
M1-04 — populate the nationwide airport/city/ACC frequency catalogue in reviewable batches. Keep the production frequency master empty until every record is sourced from the project airport catalogue and every frequency is independently authored as fictional data.

## Current environment caveat
The current assistant execution environment has no .NET SDK. Use GitHub Actions for build/test verification. MSFS-specific work later requires Windows and an actual MSFS 2024 test environment.
