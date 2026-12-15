# Development Status

Last updated: 2026-12-15

## Repository state
- Repository: lzsg158/Chinese-AI-ATC-Pro
- Canonical branch: main
- Current HEAD: 67bd2b9111434defd50c5909549de78c802066a3
- Only main is used; do not create branches or a replacement repository.
- GitHub Actions run 49529120442 completed successfully.
- Build: passed, 0 warnings and 0 errors.
- Core tests: 17 passed, 0 failed, 0 skipped.
- The current assistant execution environment has no .NET SDK; GitHub Actions is the authoritative build/test runner until a suitable Windows/.NET environment is available.

## Existing implementation baseline
- .NET 8 Core library, deterministic Chinese intent parser, conservative response engine and single-aircraft session.
- .NET 8 console demo and offline HTML phone demo.
- Architecture, roadmap, airport coverage, fictional frequency schema and project handoff documents.
- Automated MSTest project under tests/ChineseAiAtc.Core.Tests.
- Core text readback verifier now checks callsign, runway, altitude, heading and speed against a pending structured instruction.
- Airport catalogue baseline is 270, but airportRecords is empty.
- Frequency master has empty regions, cities, airports and handoffRoutes.
- No actual MSFS 2024 SimConnect Bridge or real simulator integration is complete.

## Completed engineering tasks
- [x] Create automated Core unit-test project.
- [x] Add parser, conservative takeoff/landing response and session regression tests.
- [x] Run Core tests in GitHub Actions on pushes and pull requests to main.
- [x] Add durable product requirements and completion checklist.
- [x] Add project master, decisions, API reference, testing and handoff documents.
- [x] Verify CI for engineering foundation.
- Evidence: commit 258d255ab780471f30566aa7d50894263dbe2441; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49528107029.

## M1-01 — Structured readback verification core (completed)
- [x] Add structured pending instruction model.
- [x] Verify callsign, runway, altitude, heading and speed.
- [x] Distinguish correct, incorrect, incomplete and no-pending-instruction results.
- [x] Keep a pending instruction after an incorrect/incomplete readback.
- [x] Clear the pending instruction only after a correct readback.
- [x] Add regression tests for correct readback, Chinese runway digits, wrong callsign, wrong altitude, wrong heading, missing fields and session behavior.
- Evidence: commit 67bd2b9111434defd50c5909549de78c802066a3; run https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49529120442; 17 tests passed.

## Current development phase
Phase 2 — Core capability development.

## Next task
M1-02 — Flight-phase state machine and controller-session transitions:
- Define explicit phase transitions with guarded, testable rules.
- Track active controller position and the expected next position.
- Reject invalid or stale transitions.
- Keep controller handoff separate from radio tuning; do not claim a handoff is complete until the radio layer later verifies the active COM frequency.
- Add automated tests for valid and invalid transitions.

## Product acceptance still pending
The full user-facing readback feature remains incomplete. Automatic readback, manual click readback, configurable key/PTT controls, voice integration, controller correction wording and additional protected fields still require implementation. No product module is marked fully complete yet.

## Development gates
1. Implement one bounded task at a time.
2. Add/update tests with each behavior change.
3. Run CI and inspect the exact commit's result.
4. Update docs and checkboxes only after acceptance.
5. Commit directly to main; never create a branch.
6. Do not claim MSFS integration without a Windows MSFS 2024 test.
