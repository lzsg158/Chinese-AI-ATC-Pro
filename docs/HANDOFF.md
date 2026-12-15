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

## Current main commit
- SHA: 258d255ab780471f30566aa7d50894263dbe2441
- Message: Add project checklist and Core test foundation
- CI: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49528107029
- Result: successful build; 7 tests passed, 0 failed, 0 skipped.

## Existing product baseline
- Existing version label: v0.2 Core Prototype.
- .NET 8 Core, parser, response engine, session and console demo exist.
- Offline phone demo exists.
- Architecture and mainland airport/fictitious frequency planning docs exist.
- Airport catalogue baseline is 270, but airportRecords is empty.
- Fictional frequency plan has empty regions, cities, airports and handoffRoutes.
- No MSFS SimConnect Bridge or real simulator integration is complete.
- A Core test project now exists under tests/ChineseAiAtc.Core.Tests.

## Completed engineering task
- [x] Add the automated Core test project.
- [x] Cover Chinese/English parsing, unknown intent, takeoff/landing safety guards and session station/history behavior.
- [x] Add test execution to GitHub Actions.
- [x] Add durable project requirements, decisions, testing, status and handoff docs.
- [x] Verify the exact main commit's CI run passed.

## Current development phase
Phase 2 — Core capability development.

## Next task
Implement M1-01 structured readback verification and session state, test-first:
1. Define a structured pending instruction with callsign and protected fields.
2. Define readback result states: correct, incorrect and incomplete.
3. Compare pilot readback against the pending instruction.
4. Detect missing or mismatched protected fields.
5. Never mark a mismatched readback as complete.
6. Add tests for correct readback, wrong callsign, wrong altitude, wrong heading, omitted protected fields and unrelated messages.
7. Preserve the existing conservative rule that takeoff/landing clearances cannot be granted without operational validation.

## Current environment caveat
The current assistant execution environment has no .NET SDK. Use GitHub Actions for build/test verification. MSFS-specific work later requires Windows and an actual MSFS 2024 test environment.
