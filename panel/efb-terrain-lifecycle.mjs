// Original integration hook for an MSFS 2024 EFB AppView (one instance per
// instrument JS context). No third-party SDK sample or aircraft modification.
import {startSimulatorTerrainProfile} from "./coherent-terrain-profile-adapter.mjs";

function available(apis) {
    return typeof apis?.RegisterViewListener === "function" &&
        typeof apis?.RegisterCommBusListener === "function" &&
        typeof apis?.Coherent?.call === "function" && typeof apis?.LatLong === "function";
}

export function createEfbTerrainLifecycle({
    getApis = () => globalThis,
    includeCommBus = () => globalThis.Include.addScript("/JS/Services/CommBus.js"),
    waitMs = 6000
} = {}) {
    if (!Number.isInteger(waitMs) || waitMs < 1 || waitMs > 6000)
        throw new RangeError("Invalid API startup timeout");
    let owner = null;
    let registration = null;
    let connection = null;
    let failed = false;
    let included = false;
    let disposed = false;

    async function prepare() {
        // Include only when the simulator has not already loaded the SDK service.
        let apis = getApis();
        if (typeof apis?.RegisterCommBusListener !== "function" && !included) {
            included = true;
            // The SDK Include call need not return a Promise. If a loader does,
            // never let a stalled asynchronous loader block startup forever.
            let timer;
            try {
                await Promise.race([Promise.resolve().then(includeCommBus),
                    new Promise((_, reject) => {
                        timer = setTimeout(() => reject(new Error("CommBus include timed out")), waitMs);
                    })]);
            } finally { clearTimeout(timer); }
        }
        const expires = Date.now() + waitMs;
        while (!disposed && !available(apis = getApis())) {
            if (Date.now() >= expires) throw new Error("MSFS EFB terrain APIs unavailable");
            await new Promise(resolve => setTimeout(resolve, Math.min(50, waitMs)));
        }
        if (disposed) throw new Error("Terrain lifecycle disposed");
        // Register inactive so the view cannot answer during asynchronous startup.
        return startSimulatorTerrainProfile({initiallyActive: false,
            RegisterViewListener: apis.RegisterViewListener,
            RegisterCommBusListener: apis.RegisterCommBusListener,
            Coherent: apis.Coherent, LatLong: apis.LatLong});
    }

    function status() {
        if (disposed) return "disposed";
        if (failed) return "unavailable";
        if (connection) return owner === null ? "paused" : "listening";
        return registration ? "starting" : "idle";
    }
    function activate(view) {
        if (view == null) throw new TypeError("EFB view identity required");
        if (disposed || failed) return Promise.resolve(status());
        if (owner !== view) {
            connection?.adapter.setActive(false);
            owner = view;
        }
        if (connection) {
            connection.adapter.setActive(true);
            return Promise.resolve(status());
        }
        // Cache even a failed attempt: registration may have partially succeeded.
        // Retrying it in the same instrument risks duplicate SDK listeners.
        registration ??= prepare().then(result => {
            if (disposed) result.adapter.stop();
            else {
                connection = result;
                connection.adapter.setActive(owner !== null);
            }
        }).catch(() => { failed = true; });
        return registration.then(status);
    }
    function deactivate(view) {
        if (owner !== view) return;
        owner = null;
        connection?.adapter.setActive(false);
    }
    function dispose() {
        disposed = true;
        owner = null;
        connection?.adapter.stop();
    }
    return Object.freeze({activate, deactivate, dispose, status});
}
