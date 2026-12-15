# Radio Integration Contract

## Scope

This document describes the simulator-independent Core boundary for COM radio integration. It does not claim that MSFS 2024 radio I/O has been implemented.

## IRadioController

A simulator bridge implements:

- `ReadStateAsync(RadioUnit)`: returns whether the radio is available, the observed COM unit, active frequency, standby frequency and observation timestamp.
- `TuneStandbyAsync(RadioUnit, frequencyMHz)`: tunes only the standby side. The active frequency must remain unchanged.
- `ActivateStandbyAsync(RadioUnit)`: activates the current standby side. The caller must read the radio again.

The adapter must report unsupported radios and failed operations explicitly. A successful command response is not proof that the simulator accepted the frequency.

## Handoff safety sequence

`RadioHandoffCoordinator.PrepareHandoffAsync`:

1. Checks that the route exists in the project frequency catalogue.
2. Checks that the route source matches the current active controller and that source/target use the same COM unit.
3. Resolves an enabled target position and its fictional frequency assignment.
4. Calls `AtcSession.TryBeginControllerHandoff`, which blocks while a protected readback is pending and checks the phase-expected controller.
5. Reads the selected COM radio and verifies that active frequency still matches the source position's catalogue assignment.
6. If the active frequency already matches, it confirms using that observation.
7. Otherwise it tunes standby, reads standby back, and either waits for manual activation or activates standby in automatic mode.
8. It reads the radio again and changes the active controller only if the active frequency and COM unit match exactly.

`VerifyPendingHandoffAsync` supports the manual path after the user switches the radio.

## Freshness and failure behavior

- Radio observations must be timestamped, available, from the expected COM unit and fresh.
- Frequency mismatch, unavailable radio, unsupported device, stale observation, tune failure or activation failure never changes the active controller.
- A pending handoff remains pending after recoverable radio failures and may be retried or cancelled.
- The adapter must not fabricate active/standby values.

## Future MSFS 2024 adapter requirements

- Implement in the Windows SimConnect Bridge, not in the cross-platform Core.
- Serialize SimConnect operations on the bridge's owning thread.
- Confirm variable names, units, supported COM units and aircraft-specific behavior against the actual simulator SDK and aircraft.
- Test active/standby reads, standby tuning, activation, manual cockpit tuning detection, unsupported radio behavior and reconnection in MSFS 2024.
- Only mark real radio integration complete after those Windows simulator tests pass.
