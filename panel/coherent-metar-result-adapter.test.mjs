import assert from "node:assert/strict";
import test from "node:test";
import {
    METAR_COMM_BUS_EVENT,
    createCoherentMetarResultAdapter,
    createCoherentMetarSourceAdapter
} from "./coherent-metar-result-adapter.mjs";

const requestA = "7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011";
const requestB = "2f56a7b8-3d4e-4b2c-8f19-1a2b3c4d5e6f";
const rawReport = "METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013";

test("publishes a versioned raw METAR envelope using the documented CommBus call", async () => {
    let captured;
    const adapter = createCoherentMetarResultAdapter({
        commBusListener: {
            async callSimConnect(eventName, json) {
                captured = { eventName, payload: JSON.parse(json) };
            }
        }
    });

    const result = await adapter.publish({ requestId: requestA, airportIdent: "ZBAA", rawReport });
    assert.equal(captured.eventName, METAR_COMM_BUS_EVENT);
    assert.deepEqual(captured.payload, {
        schemaVersion: 1,
        messageType: "metarReport",
        requestId: requestA,
        airportIdent: "ZBAA",
        rawReport
    });
    assert.deepEqual(result, { requestId: requestA, status: "dispatched" });
});

test("serializes concurrent reports so one panel cannot interleave its CommBus sends", async () => {
    let active = 0;
    let maximumActive = 0;
    const sent = [];
    const adapter = createCoherentMetarResultAdapter({
        commBusListener: {
            async callSimConnect(eventName, json) {
                active++;
                maximumActive = Math.max(maximumActive, active);
                await new Promise(resolve => setTimeout(resolve, 10));
                sent.push(JSON.parse(json).requestId);
                active--;
            }
        }
    });

    await Promise.all([
        adapter.publish({ requestId: requestA, airportIdent: "ZBAA", rawReport }),
        adapter.publish({ requestId: requestB, airportIdent: "ZSPD", rawReport: rawReport.replace("ZBAA", "ZSPD") })
    ]);
    assert.equal(maximumActive, 1);
    assert.deepEqual(sent, [requestA, requestB]);
});

test("rejects invalid identifiers, non-printable reports and oversized payloads before sending", () => {
    let calls = 0;
    const adapter = createCoherentMetarResultAdapter({
        commBusListener: { async callSimConnect() { calls++; } }
    });

    assert.throws(() => adapter.publish({ requestId: "bad", airportIdent: "ZBAA", rawReport }), TypeError);
    assert.throws(() => adapter.publish({ requestId: requestA, airportIdent: "zbaa", rawReport }), TypeError);
    assert.throws(() => adapter.publish({ requestId: requestA, airportIdent: "ZBAA", rawReport: "METAR\nZBAA" }), TypeError);
    assert.throws(() => adapter.publish({ requestId: requestA, airportIdent: "ZBAA", rawReport: "X".repeat(513) }), TypeError);
    assert.equal(calls, 0);
});

test("requires the WIP Coherent provider invocation and extractor to be injected", async () => {
    const calls = [];
    const resultAdapter = {
        async publish(value) {
            calls.push(value);
            return { requestId: value.requestId, status: "dispatched" };
        }
    };
    const source = createCoherentMetarSourceAdapter({
        async invokeByIdent(ident) { return { opaqueProviderResult: ident }; },
        extractRawReport(result) {
            return "METAR " + result.opaqueProviderResult + " 171230Z 09005KT 9999 FEW030 20/12 Q1013";
        },
        resultAdapter
    });

    await source.request({ requestId: requestA, airportIdent: "ZBAA" });
    assert.deepEqual(calls, [{ requestId: requestA, airportIdent: "ZBAA", rawReport }]);
    assert.throws(() => createCoherentMetarSourceAdapter({ invokeByIdent() {}, resultAdapter }), TypeError);
});
