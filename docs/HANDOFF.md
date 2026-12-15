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

## Current baseline
- Existing version label: v0.2 Core Prototype.
- .NET 8 Core, parser, response engine, session and console demo exist.
- Offline phone demo exists.
- Architecture and mainland airport/fictitious frequency planning docs exist.
- Current main HEAD before the current foundation work: b0d22cc7132f0259e70c3c2343455e8e60cdb479.
- The last observed GitHub Actions build for that HEAD succeeded.
- No automated unit-test project existed at that point.
- Airport catalogue baseline is 270, but airportRecords is empty.
- Fictional frequency plan has empty regions, cities, airports and handoffRoutes.
- No MSFS SimConnect Bridge or real simulator integration is complete.

## Current task
Phase 1 — Engineering foundation:
- Add Core unit-test project.
- Add tests for parser, conservative takeoff/landing responses and session behavior.
- Run tests in GitHub Actions.
- Create persistent requirements, decision, status and handoff documents.

## Acceptance
Do not check a feature complete until code, automated tests, compatibility checks, docs and main commit all pass. Record exact CI run and commit SHA.

## Next task after this foundation
Once CI passes, implement the next bounded Core capability from the roadmap: structured readback verification and session state, with tests for exact callsign/altitude/heading/speed/runway matching and mismatch correction. Do not issue operational clearances without validated runway/weather/traffic data.

## Current environment caveat
The current assistant execution environment has no .NET SDK. Use GitHub Actions for build/test verification. MSFS-specific work later requires Windows and an actual MSFS 2024 test environment.
