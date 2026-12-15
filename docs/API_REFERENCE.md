# API and Integration Reference

This file distinguishes implemented Core contracts from planned integration boundaries.

## Implemented Core types
- AircraftSnapshot: current simulator/demo aircraft state.
- AtcRequest: parsed pilot request, including callsign, station, intent, altitude, speed, heading and detected runway.
- AtcResponse: deterministic Core response and safety-validation metadata.
- AtcIntentParser: rule-based intent and field parser. Runway parsing accepts numeric and Chinese digit forms such as 36 and 三六.
- AtcResponseEngine: conservative response generation.
- AtcSession: single-aircraft session, active station, response history and pending readback state.
- ReadbackInstruction: structured pending controller instruction with callsign and optional protected runway, altitude, heading and speed.
- ReadbackVerifier: compares a pilot text readback against the protected fields of a pending instruction.
- ReadbackMismatch: identifies the protected field, expected value, actual value and whether the value was omitted.
- ReadbackVerificationResult: instruction ID, status and mismatch list.

## Readback verification contract
AtcSession exposes:
- SetPendingReadbackInstruction(ReadbackInstruction): validates the callsign and requires at least one protected field.
- VerifyReadback(string): returns a ReadbackVerificationResult and records it in ReadbackHistory.

ReadbackStatus values:
- NoPendingInstruction: there is no instruction awaiting readback.
- Correct: every configured protected field was present and matched; the session clears the pending instruction.
- Incorrect: at least one reported protected value did not match; the instruction remains pending.
- Incomplete: one or more protected fields were omitted and none of the reported fields were wrong; the instruction remains pending.

Currently supported protected fields: callsign, runway, altitude in feet, heading in degrees and speed in knots. This is a text-level Core capability only. It does not yet provide automatic/manual UI controls, STT/TTS integration, radio playback, correction phrase generation or operational clearance issuance.

## Planned internal boundaries
These are design targets, not implemented public APIs yet.

| Contract | Responsibility | Status |
|---|---|---|
| ISimulatorConnection | Connect/disconnect and health state | Planned |
| IAircraftDataSource | Own-aircraft telemetry snapshots | Planned |
| ITrafficDataSource | AI/SimObject/multiplayer traffic snapshots | Planned |
| IAirportDataSource | Airport, runway, taxiway and parking data | Planned |
| IFrequencyCatalog | Project-authored fictional frequency lookup | Planned |
| IRadioController | Read/tune active and standby COM frequencies where supported | Planned |
| IAtcSpeechRecognizer | STT adapter | Planned |
| IAtcSpeechSynthesizer | TTS adapter | Planned |
| IAudioScheduler | Shared voice queue, priority and interruption | Planned |
| IFlightPlanProvider | SimBrief and manual flight plan adapters | Planned |
| IFlightRecorder | Timestamped telemetry and event recording | Planned |
| IFlightReplay | Timeline and synchronized replay | Planned |
| ILandingAnalyzer | Aircraft-aware landing metrics and report | Planned |
| IDiagnosticsService | System checks and diagnostic report | Planned |
| IAccountService | Phone/email account integration | Planned |
| ISettingsStore | Local settings and optional cloud sync | Planned |

## MSFS 2024 integration boundary
The architecture draft specifies an out-of-process SimConnect Bridge and IPC to the .NET 8 ATC Host/Core. SimConnect calls must be serialized on the bridge's owning thread. Validate every variable's documented unit and runtime availability.

## External providers
- Doubao STT/TTS: exact endpoint, model, voice inventory and account entitlements must be verified against the user's authorized service documentation before implementation.
- SimBrief: use its supported public/user-authorized flight-plan interface; never request or store account passwords.
- Cloud backend: provider not finalized. Confirm mainland reachability, free quotas, SMS charges, data location and export/migration path before selecting.
- External live-flight data: optional future adapter; provider, licensing, latency and geographic coverage are not selected.

## Secrets
Never commit API keys, phone verification secrets, passwords, access tokens or private user data. Use local secure storage and server-side secret management appropriate to the selected platform.
