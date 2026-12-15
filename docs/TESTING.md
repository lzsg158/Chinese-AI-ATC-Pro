# Testing and Acceptance Policy

## Current limitation
The repository previously had a build-only GitHub Actions workflow and no dedicated unit-test project. The current assistant environment has no .NET SDK, so GitHub Actions is the authoritative runner until a suitable local environment is available.

## Required checks for every code change
1. Restore and build the affected .NET projects in Release configuration.
2. Run automated unit tests.
3. Add regression tests for every fixed defect.
4. Validate JSON data against its schema when data files change.
5. Run integration tests with fakes/mocks for external interfaces.
6. Run simulator integration tests on Windows with MSFS 2024 before marking SimConnect features complete.
7. Record unsupported capabilities and test limitations honestly.
8. Update docs and acceptance status.

## Test layers
- Unit: parser, normalization, state transitions, validators, readback comparison, frequency lookup and data schemas.
- Component: voice scheduler, traffic aggregation, flight recording, replay and diagnostics.
- Integration: SimConnect Bridge IPC, COM read/tune, airport facilities and simulator weather.
- End-to-end: complete flight flows from clearance request through taxi, departure, enroute, arrival and shutdown.
- Compatibility: default aircraft and each third-party aircraft/scenery combination that is actually tested.

## Safety-focused regression tests
- Never issue takeoff/landing clearance when required runway, weather or traffic inputs are missing or stale.
- Never mark a readback complete when a protected item mismatches.
- Never confirm frequency handoff before the active COM frequency matches the target.
- Never fabricate position, weather, navigation or aircraft telemetry.
- Never let one unsupported aircraft capability crash unrelated ATC functions.
- Never allow two voice messages to overlap on the same output channel.

## Completion rule
A feature is accepted only when implementation, tests, relevant compatibility checks, documentation and a successful commit to main are complete. Build success alone is not feature acceptance.
