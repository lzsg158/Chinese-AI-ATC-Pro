# API and Integration Reference

Status: planned contracts; this file does not claim that the integrations are implemented.

## Current internal Core types
- AircraftSnapshot: current simulator/demo aircraft state.
- AtcRequest: parsed pilot request.
- AtcResponse: deterministic Core response.
- AtcIntentParser: rule-based intent and field parser.
- AtcResponseEngine: conservative response generation.
- AtcSession: single-aircraft session and in-memory response history.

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
