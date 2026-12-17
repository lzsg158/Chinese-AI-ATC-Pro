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
export function createCoherentMetarSourceAdapter({ invokeByIdent, extractRawReport, resultAdapter }) {
    if (typeof invokeByIdent !== "function" || typeof extractRawReport !== "function" ||
        !resultAdapter || typeof resultAdapter.publish !== "function") {
        throw new TypeError("A verified Coherent invoker, response extractor and result adapter are required.");
    }

    return Object.freeze({
        async request({ requestId, airportIdent }) {
            validateRequest(requestId, airportIdent);
            const providerResult = await invokeByIdent(airportIdent);
            const rawReport = extractRawReport(providerResult);
            return resultAdapter.publish({ requestId, airportIdent, rawReport });
        }
    });
}
