export const METAR_COMM_BUS_EVENT = "ChineseAiAtc.Metar.Result.v1";
export const METAR_MESSAGE_SCHEMA_VERSION = 1;
export const MAX_METAR_PAYLOAD_BYTES = 1024;
export const MAX_RAW_REPORT_LENGTH = 512;

const requestIdPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const airportIdentPattern = /^[A-Z0-9]{4}$/;

function validateRequest(requestId, airportIdent) {
    if (typeof requestId !== "string" || !requestIdPattern.test(requestId)) {
        throw new TypeError("requestId must be a canonical GUID.");
    }
    if (typeof airportIdent !== "string" || !airportIdentPattern.test(airportIdent)) {
        throw new TypeError("airportIdent must be a four-character uppercase ICAO-style identifier.");
    }
}

function validateResult({ requestId, airportIdent, rawReport }) {
    validateRequest(requestId, airportIdent);
    if (typeof rawReport !== "string" || rawReport.length === 0 || rawReport.length > MAX_RAW_REPORT_LENGTH) {
        throw new TypeError("rawReport is empty or exceeds the transport limit.");
    }
    if (!/^[\x20-\x7e]+$/.test(rawReport)) {
        throw new TypeError("rawReport must contain printable ASCII only.");
    }
}

export function createCoherentMetarResultAdapter({ commBusListener }) {
    if (!commBusListener || typeof commBusListener.callSimConnect !== "function") {
        throw new TypeError("A registered CommBus listener is required.");
    }

    // CommBus does not expose a per-fragment message identifier. Keep this
    // event's sends sequential and the payload small enough for one packet.
    let sendQueue = Promise.resolve();

    return Object.freeze({
        publish({ requestId, airportIdent, rawReport }) {
            validateResult({ requestId, airportIdent, rawReport });
            const json = JSON.stringify({
                schemaVersion: METAR_MESSAGE_SCHEMA_VERSION,
                messageType: "metarReport",
                requestId,
                airportIdent,
                rawReport
            });
            if (json.length > MAX_METAR_PAYLOAD_BYTES) {
                throw new RangeError("METAR CommBus payload exceeds the single-packet limit.");
            }

            const operation = sendQueue.then(() =>
                commBusListener.callSimConnect(METAR_COMM_BUS_EVENT, json));
            sendQueue = operation.catch(() => undefined);
            return operation.then(() => ({ requestId, status: "dispatched" }));
        }
    });
}

// GET_METAR_BY_IDENT is listed in the SDK Coherent listener index, but its
// parameter and return schemas remain undocumented/WIP. Inject the verified
// call and extractor only after a live MSFS 2024 compatibility check.
export const DEFAULT_METAR_SOURCE_TIMEOUT_MS = 10_000;
export const MAX_METAR_SOURCE_TIMEOUT_MS = 60_000;

export class CoherentMetarSourceTimeoutError extends Error {
    constructor(requestId, timeoutMs) {
        super(`Coherent METAR provider timed out after ${timeoutMs} ms.`);
        this.name = "CoherentMetarSourceTimeoutError";
        this.code = "METAR_SOURCE_TIMEOUT";
        this.requestId = requestId;
        this.timeoutMs = timeoutMs;
    }
}

export function createCoherentMetarSourceAdapter({
    invokeByIdent,
    extractRawReport,
    resultAdapter,
    timeoutMs = DEFAULT_METAR_SOURCE_TIMEOUT_MS
}) {
    if (typeof invokeByIdent !== "function" || typeof extractRawReport !== "function" ||
        !resultAdapter || typeof resultAdapter.publish !== "function") {
        throw new TypeError("A verified Coherent invoker, response extractor and result adapter are required.");
    }
    if (!Number.isSafeInteger(timeoutMs) || timeoutMs < 1 || timeoutMs > MAX_METAR_SOURCE_TIMEOUT_MS) {
        throw new RangeError(`timeoutMs must be an integer between 1 and ${MAX_METAR_SOURCE_TIMEOUT_MS}.`);
    }

    return Object.freeze({
        async request({ requestId, airportIdent }) {
            validateRequest(requestId, airportIdent);

            let timeoutHandle;
            const providerCall = Promise.resolve().then(() =>
                invokeByIdent(airportIdent, { requestId }));
            const timeout = new Promise((_, reject) => {
                timeoutHandle = setTimeout(
                    () => reject(new CoherentMetarSourceTimeoutError(requestId, timeoutMs)),
                    timeoutMs
                );
            });

            let providerResult;
            try {
                providerResult = await Promise.race([providerCall, timeout]);
            } finally {
                clearTimeout(timeoutHandle);
            }

            // Extraction and publication happen only after the provider wins
            // the race. A late result after timeout is deliberately discarded.
            const rawReport = extractRawReport(providerResult);
            return resultAdapter.publish({ requestId, airportIdent, rawReport });
        }
    });
}
