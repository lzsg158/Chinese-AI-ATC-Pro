// Official MSFS 2024 Profile Cut + CommBus APIs. This module must be started
// inside a registered simulator instrument; it is not a standalone panel.
export const REQUEST_EVENT = "ChineseAiAtc.Terrain.Request.v1";
export const RESULT_EVENT = "ChineseAiAtc.Terrain.Result.v1";
const PREFIX = "ATCTERRAIN1";
const MAX_POINTS = 20;
const MAX_PAYLOAD = 1023;
const idPattern = /^[0-9a-f]{32}$/;
const numeric = /^-?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][+-]?\d+)?$/;

export function parseTerrainRequest(payload) {
    if (typeof payload !== "string" || payload.length > MAX_PAYLOAD) return null;
    const fields = payload.split("|");
    if (fields.length !== 3 || fields[0] !== PREFIX || !idPattern.test(fields[1])) return null;
    const points = fields[2].split(";");
    if (points.length > MAX_POINTS) return null;
    const parsed = [];
    for (const point of points) {
        const parts = point.split(",");
        if (parts.length !== 2 || parts.some(p => p.length > 32 || !numeric.test(p))) return null;
        const [lat, lon] = parts.map(Number);
        if (!Number.isFinite(lat) || !Number.isFinite(lon) ||
            lat < -90 || lat > 90 || lon < -180 || lon > 180) return null;
        parsed.push({lat, lon});
    }
    return {id: fields[1], points: parsed};
}

// Bounded one-at-a-time work; do not send errors as valid sample values or
// publish late provider results. A busy instrument simply does not answer.
export function createTerrainProfileAdapter({ commBusListener, readElevations, timeoutMs = 5000, initiallyActive = true }) {
    if (!commBusListener || typeof commBusListener.on !== "function" ||
        typeof commBusListener.callSimConnect !== "function" || typeof readElevations !== "function")
        throw new TypeError("Registered CommBus listener and terrain provider required");
    if (!Number.isInteger(timeoutMs) || timeoutMs < 1 || timeoutMs > 6000)
        throw new RangeError("Invalid terrain timeout");
    let busy = false;
    let active = initiallyActive === true;
    let stopped = false;
    let lifecycle = 0;
    async function receive(payload) {
        const req = parseTerrainRequest(payload);
        if (!active || !req || busy) return false;
        busy = true;
        const requestLifecycle = lifecycle;
        // Retain the provider lock until the underlying call settles, even
        // after a timeout; otherwise repeated requests could create unbounded work.
        let timer;
        const invoke = Promise.resolve().then(() => readElevations(req.points));
        const limit = new Promise((_, reject) => {
            timer = setTimeout(() => reject(new Error("terrain timeout")), timeoutMs);
        });
        try {
            const values = await Promise.race([invoke, limit]);
            if (!active || requestLifecycle !== lifecycle || !Array.isArray(values) || values.length !== req.points.length) return false;
            // Array.from checks sparse slots as undefined; no missing sample can become zero.
            if (Array.from(values).some(v => typeof v !== "number" || !Number.isFinite(v) ||
                v < -12000 || v > 12000)) return false;
            const result = [PREFIX, req.id, values.join(",")].join("|");
            if (result.length > MAX_PAYLOAD) return false;
            await commBusListener.callSimConnect(RESULT_EVENT, result);
            return true;
        } catch {
            return false;
        } finally {
            clearTimeout(timer);
            invoke.then(() => { busy = false; }, () => { busy = false; });
        }
    }
    commBusListener.on(REQUEST_EVENT, receive);
    return Object.freeze({
        receive,
        setActive(value) {
            if (!stopped && active !== (value === true)) {
                active = value === true;
                lifecycle++;
            }
        },
        stop() { active = false; stopped = true; lifecycle++; }
    });
}

// Caller must load /JS/Services/CommBus.js and invoke once per instrument
// lifetime. No fake data or external navigation provider is supplied.
export async function startSimulatorTerrainProfile({
    RegisterViewListener, RegisterCommBusListener, Coherent, LatLong, initiallyActive = true
}) {
    if (typeof RegisterViewListener !== "function" || typeof RegisterCommBusListener !== "function" ||
        typeof Coherent?.call !== "function" || typeof LatLong !== "function")
        throw new TypeError("MSFS terrain APIs unavailable");
    async function register(registerListener) {
        let timer;
        try {
            return await new Promise((resolve, reject) => {
                timer = setTimeout(() => reject(new Error("terrain listener registration timed out")), 6000);
                const handle = registerListener(() => Promise.resolve().then(() => resolve(handle)));
            });
        } finally {
            clearTimeout(timer);
        }
    }
    const profileListener = await register(ready => RegisterViewListener("JS_LISTENER_PROFILE_CUT", ready));
    const commBusListener = await register(ready => RegisterCommBusListener(ready));
    const adapter = createTerrainProfileAdapter({commBusListener, initiallyActive, readElevations: points =>
        Coherent.call("GET_WORLD_ELEVATIONS_AT_POINTS", points.map(p => new LatLong(p.lat, p.lon)))});
    return Object.freeze({adapter, profileListener, commBusListener});
}
