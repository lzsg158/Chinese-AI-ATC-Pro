# MSFS 2024 terrain profile adapter (integration source, not an installed panel)

The simulator's official [Profile Cut listener](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/javascript/coherent-listeners/js_listener_profile_cut/) retrieves terrain elevations at geographical coordinates, in metres above mean sea level. The official [CommBus](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/javascript/communication-api/) transmits the request and result. There are no bundled scenery, real-world charts, frequencies, obstacle datasets or proprietary SDK binaries.

The module `coherent-terrain-profile-adapter.mjs` must be loaded by a running MSFS 2024 JavaScript instrument with `/JS/Services/CommBus.js` already included, then started once per instrument lifetime:

```js
import {startSimulatorTerrainProfile} from "./coherent-terrain-profile-adapter.mjs";
const terrain = await startSimulatorTerrainProfile({
  RegisterViewListener, RegisterCommBusListener, Coherent, LatLong
});
// On instrument teardown:
terrain.adapter.stop();
```

The unified ZIP carries integration **source**, not a Community package or a registered instrument. Copying the module beside the desktop app does not load it in MSFS. Instrument packaging/lifecycle and live compatibility are still to be validated. Do not change an existing aircraft instrument to install this module.

The Bridge CLI `--terrain-samples <32 lowercase hex request ID> <lat,lon> ...` requests 1–20 points via a separate read-only SimConnect connection. Result `terrainSamples` carries request ID, source, metres AMSL and ordered values. Missing provider, malformed response or timeout is not terrain evidence. Host queries two batches at the TOD advisory/window and discards all partial data. Actual elevation zero is valid; a missing value is not zero.

The sampling pattern (five NM before to 25 NM after planned TOD, three lanes at five NM spacing) is developer-selected for diagnostics only. It is sparse, depends on OFP geometry, does not include guaranteed continuous terrain/obstacle coverage, and does not establish a safe altitude or grant a descent clearance. The independently reviewed corridor and approved traffic policy remain mandatory. No real-world operational use.

## MSFS 2024 EFB application lifecycle integration

Use a separate EFB app based on the locally installed official SDK's
[EFB Template Sample](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/efb/electronic-flight-bag-api/).
The original module `efb-terrain-lifecycle.mjs` and its TypeScript declaration
`efb-terrain-lifecycle.d.mts` provide the lifecycle hook. Copy those files and
`coherent-terrain-profile-adapter.mjs` into the app's source directory. The
SDK's EFB sample, API and build tools are not distributed by this repository.
Keep the SDK sample unchanged; work in a separate app/project with its own
identity and package name.

Inside the app source, create **one** lifecycle per instrument JS context.
In the app's existing AppView subclass, integrate these methods (preserve the
app's other logic, including its SDK base calls and view rendering):

```ts
import {createEfbTerrainLifecycle} from "./efb-terrain-lifecycle.mjs";
const terrain = createEfbTerrainLifecycle();

// In the existing AppView subclass:
public onOpen(): void {
    super.onOpen();
    void terrain.activate(this);
}
public onResume(): void {
    super.onResume();
    void terrain.activate(this);
}
public onPause(): void {
    terrain.deactivate(this);
    super.onPause();
}
public onClose(): void {
    terrain.deactivate(this);
    super.onClose();
}
```

The lifecycle loads the documented CommBus service if absent and registers the
Profile Cut and CommBus listeners only once. It serves only while an owning
view is active. Pausing, closing or replacing that view invalidates unfinished
queries; resuming uses the same listener, not a duplicate. A partially failed
registration is not retried in the same JS context: reload the app/instrument.
`terrain.status()` exposes idle, starting, listening, paused, unavailable and
disposed; listening only means callbacks were registered, not that elevation
data have been returned. Call `dispose()` only if the whole instrument context
is being permanently torn down. Do not install two responding providers.

Build the separate app with the installed SDK sample's documented npm build
and package its output through the SDK project editor. Keep the app open when
testing. This source hook has been tested with mocked SDK contracts only; the
SDK app build, actual EFB globals and callback availability, package placement,
background behaviour and game response still require Windows/MSFS verification.
It is **not** a prebuilt EFB app, nor does it modify an aircraft or stock EFB.

After entering a flight with a confirmed plan, in Center cruise the Host probes
the terrain service using one point at the live ownship position. Valid response
(including zero elevation) means the game query channel answered; missing/
malformed/timeout response is logged and retried at most once per minute,
successful probes at most once per two minutes. At the existing TOD
advisory/window it switches to the full 21-point diagnostic even if the previous
probe cooldown has not elapsed. Results are only logged for the current fresh
flight/plan/connection and cruise phase. Neither probe nor profile is fed into
the descent approval source.
