# Development Phase Gates

Last updated: 2026-12-16

## Non-negotiable sequencing rule

Only one development phase may be active at a time. The next phase remains locked until the current phase has:
1. All in-scope requirements implemented in real code.
2. Automated tests for normal, failure and boundary cases.
3. Relevant integration/compatibility tests where the required environment exists.
4. Updated requirements, roadmap, status and handoff documents.
5. A successful commit to the canonical `main` branch.
6. A successful GitHub Actions Release build and test run for that exact commit.
7. An explicit phase acceptance record.

A mock, empty interface, sample data, design note or successful compile alone does not pass a phase gate. If required hardware/software is unavailable, the relevant phase cannot be declared complete; it remains blocked pending that environment.

## Phase 0 — Prototype and engineering foundation

**Status: Accepted**

- Deterministic Chinese intent parsing and conservative response baseline.
- .NET Core prototype, console demo and offline phone demo.
- Automated test project and GitHub Actions.
- Project requirements, architecture and development documentation.

Acceptance evidence:
- Foundation commit: `258d255ab780471f30566aa7d50894263dbe2441`.
- CI: 7 tests passed.

## Phase 1 — Chinese ATC Core and controller workflow

**Status: ACCEPTED — closed on 2026-12-15**

### Scope

Complete the simulator-independent deterministic ATC Core and its controller workflow. This phase does not claim real MSFS connection, COM radio I/O, STT/TTS playback, national airport network population or final desktop UI.

### Accepted subcomponents

- Structured text readback verification for callsign, runway, altitude, heading and speed.
- Flight-phase state machine and logical controller handoff.
- Versioned fictional frequency-plan model and validation.
- Core automatic/manual frequency-handoff coordinator.
- Core automatic/manual-click/push-to-talk readback dispatch, with duplicate protection.
- Deterministic Chinese correction phraseology for incorrect/incomplete readbacks, tied to the original instruction ID and expected values.
- Unified in-memory session event journal with event/session/correlation IDs, monotonic sequence, timestamps and read-only access.
- Deterministic Chinese/English phraseology and parser coverage for all seven controller positions and nine agreed Core intents, including Chinese numerals, routes, flight levels and untrusted/conflicting value rejection.

Latest accepted Core implementations:
- M1-05 commit: `b54cb07f34a5a89f252f188dfd4f2b8d52f40189`; CI: 102 passed, 0 failed, 0 skipped.
- M1-06 commit: `ecb4689814d2cf1975a1ae367dbff05a9183e0d1`; CI: 110 passed, 0 failed, 0 skipped.
- M1-07 commit: `f9321da58a5c9f69e379a8e035b0f90d1d323a4e`; CI: 121 passed, 0 failed, 0 skipped.
- Dispatch and correction results are text payloads only; TTS audio playback is not implemented. The event journal is in-memory; durable storage/search/export are not implemented.

### M1-09 and final Phase 1 acceptance — completed
- [x] End-to-end pilot request, controller response, readback dispatch, incorrect readback, Chinese correction, correct verification, phase transition and radio-backed logical handoff.
- [x] Verify event IDs, session IDs, sequence ordering and correlation across the integrated workflow.
- [x] Verify stale phase changes cancel pending handoffs and late radio confirmations cannot change the active controller.
- [x] Validate malformed pending instructions, runway/altitude/heading/speed boundaries, malformed correction results and initial active-controller assignment.
- [x] Validate radio adapter read/tune/activate exceptions; logical ActiveStation remains unchanged unless the target active frequency is freshly verified.
- [x] Run final Release build and exact-commit CI acceptance.

### Phase 1 final acceptance record
- Accepted Core implementation commit: `dc2d62f34500bb74f6c67ddf6ff883f1f462330d`.
- Exact-commit GitHub Actions run: https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49559389225.
- Release build: succeeded, 0 warnings, 0 errors.
- Automated tests: 220 passed, 0 failed, 0 skipped.
- Full report: `docs/PHASE_1_ACCEPTANCE_REPORT.md`.

### Phase 1 acceptance condition
**Satisfied. Phase 1 is accepted and closed.** Phase 2 remains locked/not started until separately authorized. The accepted scope is the simulator-independent deterministic Core and logical workflow; real speech, physical UI input, COM I/O, MSFS runtime integration and national data population remain explicitly outside this phase.


## Phase 2 — Nationwide MSFS airport mapping and project-authored ATC network

**Status: Locked pending the revised user V2 Stage 1 airport-mapping gate and separate authorization.**

Scope:
- Map the 270 candidate mainland transport-airport records to MSFS 2024 airport facility/scenery identifiers.
- Identify default scenery, supported installed third-party scenery, facility-only matches and unavailable/unmatched cases.
- Record which airport geometry elements are actually readable through supported MSFS interfaces or scenery adapters.
- Build project-authored airport controller positions, city terminal nodes, ACC sectors, fictional frequencies and handoff routes.
- Do not require external proof of primary service city, physical administrative location or scheduled-service status.
- Never import real-world frequencies, procedures or handoff tables; never populate the project's frequency plan from MSFS airport frequency fields.
- Validate all records and show unsupported/missing geometry honestly.

Existing groundwork:
- The repository contains 270 candidate airport records.
- Current simulator-scene/facility matches verified: 0/270.
- The legacy 88/270 primary-city source mappings and administrative-location worklog are archived historical research, not current mapping progress.
- The production fictional frequency plan remains an empty directory skeleton; sample records do not count as national coverage.

User V2 planning gates are separate from this engineering roadmap:
1. V2 Stage 1: complete the 270-record MSFS airport facility/scenery mapping.
2. V2 Stage 2: research and confirm technical architecture, SDK/API access, data structures, aircraft/scenery compatibility and module dependencies.
3. V2 Stage 3: formal product implementation after the user's required authorization.

## Phase 3 — Speech and AI dialogue

**Status: Locked**

- Doubao STT/TTS integration.
- Authorized voice-ID discovery, preview and controller/cabin voice profiles.
- Actual spoken readback and controller playback.
- Global audio queue, priority, interruption and resume.
- AI language understanding constrained by deterministic Core validation.

## Phase 4 — MSFS 2024 SimConnect Bridge

**Status: Locked**

- Independent Windows Bridge process.
- Simulator connection lifecycle and telemetry.
- Real COM active/standby observation and tuning.
- Manual cockpit tuning detection.
- Actual MSFS 2024 end-to-end tests and aircraft capability detection.

## Phase 5 — Radar, traffic, airport map and taxi guidance

<badge color="secondary">Locked</badge>

- Simulator traffic and own-aircraft tracking.
- Radar vectoring and conflict monitoring.
- Independent airport map.
- Green in-sim taxi arrows and HUD guidance.
- Default and third-party airport geometry/parking compatibility.

## Phase 6 — Copilot, airline, cabin, weather and flight analysis

<badge color="secondary">Locked</badge>

- Airline callsigns and pronunciation.
- Copilot checklists and takeoff/landing callouts.
- Captain PA and bilingual cabin announcements.
- Catering announcements and destination introduction by the purser before approach.
- Weather/ATIS, flight recording, replay and landing analysis.

## Phase 7 — UI, accounts and release

<badge color="secondary">Locked</badge>

- Complete desktop dashboard and module UI.
- Diagnostics.
- Phone/email account services.
- One Windows installer for home and internet-cafe use.
- Update, compatibility, security and release acceptance.

## Current instruction

The original deterministic Core Phase 1 remains accepted. The user has now confirmed Option A for airport data: use MSFS 2024 airports/scenery as the base and author the ATC system independently. V2 Stage 1 is the revised 270-record MSFS facility/scenery mapping gate. Do not continue real-world city/administrative-location research. Do not begin V2 Stage 2 technical architecture research until the revised mapping gate is accepted. Formal implementation remains subject to the user's three-stage authorization workflow.


## V2 Stage 1 execution note — 2026-12-16

- V2 Stage 1 (270-record MSFS 2024 airport facility/scenery mapping) is the active user-facing gate. V2 Stage 2 technical architecture research remains locked until the 270-airport mapping gate is accepted.
- The automatic identity rule is being corrected to follow the official SimConnect field semantics: `REGION` is an ICAO region identifier; `COUNTRY` is a separate airport field. Do not compare `REGION` with the country code `CN`.
- Rule v2 requires a China value in `COUNTRY`, a two-letter ICAO `REGION` matching the first two letters of a standard four-letter airport ICAO ident, a consistent ICAO+Region key across inventory/root/result, unique exact normalized name, complete global scan, valid coordinates and optional catalogue ICAO agreement.
- Microsoft references: [SIMCONNECT_DATA_FACILITY_AIRPORT](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_data_facility_airport/) and [AIRPORT REGION / COUNTRY members](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/).
- Current real-simulator coverage remains 0/270. Source implementation and hosted tests cannot substitute for Windows SDK compilation and a live MSFS 2024 scan.

- AIRMAP-003 groundwork: a read-only MSFS 2024 local package inventory scanner now reads UserCfg.opt/InstalledPackagesPath, package manifest/layout and airport package ICAO candidates. It does not prove VFS mount state or visual scenery; actual simulator review remains required.

- Latest source CI: .NET run #49700837125 passed 267/267 Core tests and both Release builds; SDK portable run #49700837211 passed C++ portable tests and the scenery-package PowerShell fixture test. These checks do not unlock V2 Stage 2 because no live 270-airport MSFS mapping acceptance exists yet.

- Manual review workflow: review-facility and review-scene CLI commands are implemented and passed exact-commit CI #49701426901. Scene review is blocked until facility identity is verified and requires evidence SHA-256 plus package ID for verified visual-scene statuses.

- Exact CI for automatic native-bridge build orchestration and review CLI: .NET #49701917094 and SDK portable #49701917226 passed. The Windows native build and live simulator mapping gate remain open.

- No-exact-name manual mapping is implemented: search-facilities queries the complete scan; review-facility --scan can attach a selected facility to a no-exact-name airport only when the per-airport evidence digest matches. Exact-commit CI #49703362221 passed 269 Core tests and all CLI smoke tests.
