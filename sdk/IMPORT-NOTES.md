# MSFS 2024 SimConnect bridge source and integration boundary

The application-side bridge source in this directory was imported from `lzsg158/YUNJI-ATC-NEW` at commit `00ba102ebc377d2edc125acdc6919ad27548fb49` on 2026-12-15, then retained as a project-owned integration baseline.

## Contents

- `bridge.cpp`: Windows x64 native SimConnect bridge.
- `build.ps1`: MSVC x64 build script using the locally installed official MSFS 2024 SDK.
- `wire.hpp`, `inventory.hpp`, `radio_protocol.hpp`: portable protocol and validation components.
- Offline C++ tests for the portable components.
- `README.md`: bridge modes, JSON line protocol and test limitations.

## SDK distribution boundary

This is application-side bridge code, **not** the Microsoft SDK distribution. It does not contain the official `SimConnect.h`, `SimConnect.lib` or a verified official runtime DLL. The build script requires the official MSFS 2024 SDK header locally (types only; no SimConnect.lib is linked). At runtime the Bridge dynamically loads SimConnect_internal.dll from the user's own MSFS 2024 installation (SDK copy only as a developer fallback), so players need no SDK and never handle a DLL manually. It does not download, bundle, redistribute or commit SDK files. See docs/SIMCONNECT_RUNTIME.md.

The global airport inventory now uses `SimConnect_RequestAllFacilities`, which requires SimConnect SDK 1.4.1 or later (MSFS 2024 Sim Update 3+). The build script checks for that API before compiling.

## Current implementation boundary

The native bridge source includes:
- World-wide airport facility enumeration with packet completeness validation.
- One-shot per-airport facility detail requests, including airport identity strings and available runway/taxi/parking/jetway geometry.
- Telemetry and guarded COM radio protocol code.

It is **not yet accepted as a working MSFS integration**. Portable Linux CI validates only the standalone packet/protocol components. It does not compile `bridge.cpp`, validate the official Windows SDK ABI, connect to MSFS, prove third-party scenery behavior or test aircraft compatibility. Those checks require a Windows x64 machine with the supported official SDK and MSFS 2024 running.

Do not mark AIRMAP-001 complete until the bridge builds against the local SDK and its global inventory plus at least one default-airport and one third-party-airport detail query have been exercised in the simulator. Missing or partial facility data must remain explicit; it must never be filled with guessed geometry or real-world frequency data.

## Batch scanning and import workflow

- bridge.cpp now accepts --airport-facility-batch <manifest> and processes ICAO+Region requests sequentially in one SimConnect session.
- scan-airports.ps1 captures a complete inventory snapshot, scans bounded batches, stores resumable fragments/checkpoints, and assembles the JSONL evidence file.
- tools/ChineseAiAtc.AirportMapping applies the existing conservative planner to a separate generated ledger; it never overwrites the checked-in baseline ledger.
- This is source implementation only until the native Windows SDK build and live MSFS 2024 run succeed.

