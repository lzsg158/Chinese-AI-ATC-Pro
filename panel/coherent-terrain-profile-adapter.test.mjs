import {test} from "node:test";
import assert from "node:assert/strict";
import {parseTerrainRequest, createTerrainProfileAdapter, startSimulatorTerrainProfile,
    REQUEST_EVENT, RESULT_EVENT} from "./coherent-terrain-profile-adapter.mjs";

const ID = "1234567890abcdef1234567890abcdef";
const request = points => `ATCTERRAIN1|${ID}|${points}`;
function bus() {
    const sent = [];
    return {sent, on(event, cb) { assert.equal(event, REQUEST_EVENT); this.receive = cb; },
        async callSimConnect(event, payload) { sent.push([event, payload]); }};
}
test("strict request shape, coordinates, payload and count", () => {
    assert.deepEqual(parseTerrainRequest(request("1.25,-2.5;-90,180")),
        {id: ID, points:[{lat:1.25,lon:-2.5},{lat:-90,lon:180}]});
    for (const bad of ["", "91,0", "0,181", "0,0;", "NaN,0", "0x10,0", " 1,0",
        Array(21).fill("0,0").join(";"), "0,0|garbage"])
        assert.equal(parseTerrainRequest(request(bad)), null);
    assert.equal(parseTerrainRequest("ATCTERRAIN1|bad|1,2"), null);
});
test("ordered meters including legitimate zero and negatives", async () => {
    const listener = bus();
    createTerrainProfileAdapter({commBusListener:listener, readElevations:points => {
        assert.equal(points.length, 3); return [-15,0,100.125];
    }});
    assert.equal(await listener.receive(request("1,2;3,4;5,6")), true);
    assert.deepEqual(listener.sent, [[RESULT_EVENT, request("-15,0,100.125")]]);
});
test("reject bad providers and missing/sparse elevations", async () => {
    for (const value of [[0], [0,NaN], [0,12001], [null,0], [0,"1"], Array(2), null]) {
        const listener = bus();
        createTerrainProfileAdapter({commBusListener:listener, readElevations:() => value});
        assert.equal(await listener.receive(request("1,2;3,4")), false);
        assert.equal(listener.sent.length, 0);
    }
});
test("timeout never emits late samples, parallel requests do not start more work", async () => {
    const listener = bus();
    let resolve, calls = 0;
    createTerrainProfileAdapter({commBusListener:listener, timeoutMs:5,
        readElevations:() => { calls++; return new Promise(r => {resolve=r;}); }});
    const pending = listener.receive(request("1,2"));
    assert.equal(await listener.receive(request("1,2")), false);
    assert.equal(await pending, false);
    assert.equal(await listener.receive(request("1,2")), false);
    resolve([123]);
    await Promise.resolve();
    assert.equal(calls, 1);
    assert.equal(listener.sent.length, 0);
});
test("official API startup waits for registration and invokes real method contract", async () => {
    const listener=bus();
    class LatLong { constructor(lat,lon){this.lat=lat; this.lon=lon;} }
    const profile = {};
    const result = await startSimulatorTerrainProfile({
        RegisterViewListener(name, ready) { assert.equal(name,"JS_LISTENER_PROFILE_CUT"); ready(); return profile; },
        RegisterCommBusListener(ready) { ready(); return listener; },
        Coherent:{call(name, points){ assert.equal(name,"GET_WORLD_ELEVATIONS_AT_POINTS");
            assert.ok(points[0] instanceof LatLong); assert.equal(points[0].lon,2); return [42]; }},
        LatLong
    });
    assert.equal(result.profileListener,profile);
    assert.equal(await listener.receive(request("1,2")),true);
    result.adapter.stop();
    assert.equal(await listener.receive(request("1,2")),false);
});
