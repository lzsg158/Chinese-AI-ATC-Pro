# Changelog

All notable project changes are recorded here.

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
