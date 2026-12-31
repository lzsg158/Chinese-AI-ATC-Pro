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
