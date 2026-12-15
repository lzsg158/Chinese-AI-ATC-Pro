# Imported MSFS 2024 SimConnect bridge components

Imported verbatim from `lzsg158/YUNJI-ATC-NEW` at commit `00ba102ebc377d2edc125acdc6919ad27548fb49` on 2026-12-15.

## What this directory contains

- `bridge.cpp`: Windows x64 native SimConnect bridge source.
- `build.ps1`: MSVC x64 build script that uses the locally installed Microsoft Flight Simulator 2024 SDK.
- `wire.hpp`, `inventory.hpp`, `radio_protocol.hpp`: portable protocol and validation components.
- Three offline C++ test programs for those portable components.
- `README.md`: original source-project documentation, retained unchanged.

## Important boundary

This is application-side bridge code, **not** the Microsoft SDK distribution. It does not contain the official `SimConnect.h`, `SimConnect.lib`, or a verified official runtime DLL. The build script intentionally requires the official SDK installed on a Windows development machine (via `MSFS2024_SDK` or an explicit SDK root); it does not download or bundle SDK files.

The portable protocol tests can run on Linux CI. That only checks the standalone C++ protocol/validation code. It does not compile `bridge.cpp`, load SimConnect, prove the native ABI, or validate a live MSFS 2024 connection.

## Integration status

Staged for later compatibility evaluation. It is not linked into the Chinese-AI-ATC-Pro .NET application, does not change the Phase 1 controller core, and must not be treated as a completed SimConnect integration. Phase 1 remains the active development gate; after that gate, port/adapt the bridge behind a separate Windows host and validate it against the locally installed official SDK and a running MSFS 2024 session.
