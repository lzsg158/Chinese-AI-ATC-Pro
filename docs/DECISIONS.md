# Confirmed Product Decisions

This file records explicit user decisions. Do not silently reverse them.

## Platform and delivery
- Target simulator: MSFS 2024.
- Main product is a Windows desktop companion with an independent map; optional in-simulator panel is a later component.
- Only one Windows installer is to be distributed. Home PCs and internet-cafe PCs use the same installer and application. No second ZIP portable release.
- The same GitHub repository is used throughout. Only main is allowed; no new branches or replacement repositories.

## Airports and frequencies
- Airport coverage: mainland China civil transport airports only.
- Baseline target: 270 licensed transport airports as of 2025-12-31; catalogue records still need to be built and verified.
- All project frequencies are fictional and authored for this product. Do not reference, copy or import real civil aviation frequencies.
- Build airport positions and city ACC sectors with configurable handoff routes.

## ATC and navigation
- Chinese-language ATC is the primary experience.
- Automatic readback, manual click readback and configurable key/push-to-talk readback are required.
- Automatic and manual frequency transfer are both required.
- Support old aircraft FMS AIRAC, MSFS navigation data and old/new SimBrief AIRAC as far as interfaces allow. Mismatches must be visible and safely handled.
- Full-route radar guidance supports voice and optional autopilot linkage; the pilot can take over at any time.
- Default, paid and modified aircraft compatibility is a goal, but no bypass of third-party protections. Missing capabilities must degrade safely.

## Maps and traffic
- Show an independent airport map and in-simulator guidance together.
- In-simulator taxi guidance style: green ground arrows plus HUD navigation prompts.
- Live route map displays all simulator aircraft that can be reliably read, including own aircraft, AI and available multiplayer traffic.
- Reserve an adapter for external real-flight data and clearly distinguish it from simulator traffic.

## Voice roles
- Copilot: automatic and manual checklist modes.
- Captain PA: automatic and manual modes.
- Cabin PA: Mandarin and English.
- Catering: automatic and manual modes.
- Destination city/landmark introduction: spoken by the purser; automatic playback only once before approach; no automatic playback in other phases.
- All roles use one Global Audio Manager. No overlapping audio on the same output channel; priorities, interruption and stale-message cancellation are required.

## Accounts and backend
- Registration and login support both phone number and email.
- Backend should be accessible from mainland China. A free-tier provider is only a candidate until current quota, verification and SMS costs are confirmed.

## Development and acceptance
- Develop incrementally.
- Each feature has a separate checkbox and status.
- A feature is checked only after code, tests, compatibility checks, documentation and GitHub main commit all pass.
- User has authorized staged development in the current conversation.
