# Chinese AI ATC Pro — Project Master

## Product identity
- Product: Chinese AI ATC Pro
- Target simulator: Microsoft Flight Simulator 2024 (MSFS 2024)
- Primary language: Simplified Chinese; English radio mode is also planned.
- Product form: one Windows desktop application with an external SimConnect Bridge; an in-simulator panel is optional and later-stage.
- Canonical repository: https://github.com/lzsg158/Chinese-AI-ATC-Pro
- Canonical branch: main only. Do not create branches or replacement repositories.

## Mission
Build a Chinese-language AI air traffic control companion for MSFS 2024. The deterministic ATC core owns operational validation. AI may interpret natural language and help phrase messages, but must never bypass safety checks or fabricate simulator data.

## Architecture baseline
Use the existing modular architecture:
1. ATC Core: deterministic parsing, session state, clearance validation and phraseology.
2. MSFS SimConnect Bridge: isolated Windows process for simulator data and radio interaction.
3. ATC Host: desktop UI, orchestration, local data, voice pipeline and logs.
4. Voice services: replaceable STT/TTS adapters and one global audio scheduler.
5. Data catalogues: mainland transport airport identities and project-authored fictional frequencies.

See docs/ARCHITECTURE.md for the architecture draft and docs/ROADMAP.md for the milestone sequence.

## Binding product decisions
- Airport coverage is mainland China civil transport airports only. The 2025-12-31 baseline target is 270 licensed transport airports; the catalogue is not yet complete.
- All airport, terminal and ACC frequencies must be authored for this product. Do not copy or import real-world aviation frequencies.
- MSFS 2024 is the target. Android is a companion/preview environment, not the target for the Windows SimConnect runtime.
- Automatic and manual readback are required; retain configurable push-to-talk/key operation.
- Automatic and manual frequency transfer are required. A handoff is not complete until the actual COM active frequency is verified.
- Airport map and in-simulator guidance are both required: independent map, green ground arrows and HUD prompts.
- Support legacy and current navigation data where technically possible; missing data must trigger a safe degraded mode, not fabricated values.
- Radar guidance may be voice-led and linked to autopilot where supported, but the pilot can always take over.
- Copilot checklists support automatic and manual operation.
- Captain PA and cabin PA support automatic and manual modes; cabin language is Mandarin and English.
- Cabin catering supports automatic and manual operation.
- Destination city introduction is spoken by the purser, only once before approach; no automatic city-tour playback in other phases.
- All voice roles share Global Audio Manager. No overlapping audio on the same output channel.
- Live map shows all simulator traffic that can be reliably obtained, and reserves an adapter for external real-flight data. Clearly separate real-world data from simulator traffic.
- Provide one Windows installer for home and internet-cafe computers. Do not provide a second ZIP portable distribution.
- User accounts support both phone and email registration/login. Cloud provider and free-tier limits remain subject to validation.
- Development proceeds incrementally. A feature is complete only after implementation, tests, compatibility checks, documentation and a successful main-branch commit.

## Development constraints
- Continue in this repository and on main only.
- Never create a new branch or repository.
- Preserve existing code and data unless a change is necessary and documented.
- Do not claim a feature is complete based on a mock UI or a successful compile alone.
- Do not claim MSFS integration works until it has been tested in a Windows MSFS 2024 environment.
- When simulator, aircraft or third-party interfaces are unavailable, expose capability status and degrade safely.
- Never store API secrets or user passwords in source control.

## Current state
The repository contains a v0.2 .NET 8 ATC Core prototype, a console demo, an offline phone demo, architecture/roadmap documents, and initial airport/frequency data schemas. It is not yet a complete MSFS-connected product.

See docs/DEVELOPMENT_STATUS.md and docs/HANDOFF.md for the live task state.

## Confirmed airport mapping semantics (2026-12-16)
- The airport's primary service city is the primary city/ATC node in the catalogue; it is not necessarily the administrative division containing the physical airport.
- Store the physical airport administrative location separately, with its own evidence source.
- Never infer either field from the airport name alone.
- Example: Xining Caojiabao Airport maps to Xining as its primary service city, while its physical location is in Huzhu Tuzu Autonomous County, Haidong City.
- For multi-city service areas, select one primary node and preserve secondary service areas separately.
- Stage 1 is not complete until both primary service city and physical administrative location have evidence for all 270 baseline airports.
- The current JSON schema has no administrative-location field. The field structure and migration/compatibility design belong to the user's V2 Stage 2 architecture work; no formal code/schema change is authorized during Stage 1.
