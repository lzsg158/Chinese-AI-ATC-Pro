import {test} from "node:test";
import assert from "node:assert/strict";
import {createEfbTerrainLifecycle} from "./efb-terrain-lifecycle.mjs";
import {REQUEST_EVENT, RESULT_EVENT} from "./coherent-terrain-profile-adapter.mjs";

const request = "ATCTERRAIN1|1234567890abcdef1234567890abcdef|1,2";
function environment(read = () => [0]) {
    const calls = {profile:0, bus:0, subscribed:0, sent:[]};
    const bus = {
        on(event, receive) { assert.equal(event, REQUEST_EVENT); calls.subscribed++; this.receive = receive; },
        async callSimConnect(event, message) { calls.sent.push([event,message]); }
    };
    return {calls, bus, apis: {
        RegisterViewListener(name, ready) { assert.equal(name,"JS_LISTENER_PROFILE_CUT"); calls.profile++; ready(); return {}; },
        RegisterCommBusListener(ready) { calls.bus++; ready(); return bus; },
        Coherent:{call(name) { assert.equal(name,"GET_WORLD_ELEVATIONS_AT_POINTS"); return read(); }},
        LatLong:class { constructor(lat,lon){this.lat=lat;this.lon=lon;} }
    }};
}
test("open/resume registers once; pause and close stop serving; reopen reuses listener", async () => {
    const e = environment();
    const lifecycle = createEfbTerrainLifecycle({getApis:()=>e.apis});
    const view = {};
    assert.equal(await Promise.all([lifecycle.activate(view), lifecycle.activate(view)]).then(r=>r[0]),"listening");
    assert.equal(await e.bus.receive(request),true);
    lifecycle.deactivate(view);
    assert.equal(lifecycle.status(),"paused");
    assert.equal(await e.bus.receive(request),false);
    assert.equal(await lifecycle.activate({}),"listening");
    assert.equal(await e.bus.receive(request),true);
    assert.deepEqual([e.calls.profile,e.calls.bus,e.calls.subscribed],[1,1,1]);
    assert.deepEqual(e.calls.sent,Array(2).fill([RESULT_EVENT,request.replace("1,2","0")]));
});
test("pause and resume invalidate the previous in-flight result", async () => {
    let finish;
    const e = environment(()=>new Promise(resolve=>{finish=resolve;}));
    const life = createEfbTerrainLifecycle({getApis:()=>e.apis});
    const view = {};
    await life.activate(view);
    const pending = e.bus.receive(request);
    await Promise.resolve();
    life.deactivate(view);
    await life.activate(view);
    finish([33]);
    assert.equal(await pending,false);
    assert.equal(e.calls.sent.length,0);
});
test("close during registration never starts serving; obsolete view cannot pause new owner", async () => {
    const e = environment();
    let ready;
    e.apis.RegisterViewListener = (_, cb) => {ready=cb; return {};};
    const life = createEfbTerrainLifecycle({getApis:()=>e.apis});
    const old = {}, current = {};
    const pending = life.activate(old);
    life.deactivate(old);
    ready();
    assert.equal(await pending,"paused");
    assert.equal(await e.bus.receive(request),false);
    await life.activate(current);
    life.deactivate(old);
    assert.equal(await e.bus.receive(request),true);
    life.dispose();
    assert.equal(await life.activate(current),"disposed");
    assert.equal(await e.bus.receive(request),false);
});
test("SDK service loading is one-time and missing APIs fail closed", async () => {
    const e = environment();
    const register=e.apis.RegisterCommBusListener;
    delete e.apis.RegisterCommBusListener;
    let includes=0;
    const life = createEfbTerrainLifecycle({getApis:()=>e.apis, includeCommBus:()=>{
        includes++; e.apis.RegisterCommBusListener=register;
    }});
    assert.equal(await life.activate({}),"listening");
    assert.equal(includes,1);
    const absent=createEfbTerrainLifecycle({getApis:()=>({}),includeCommBus:()=>{},waitMs:5});
    assert.equal(await absent.activate({}),"unavailable");
    assert.equal(await absent.activate({}),"unavailable");
});
test("partially failed SDK registration is not retried", async () => {
    const e=environment();
    e.apis.RegisterCommBusListener=()=>{e.calls.bus++;throw Error("failed");};
    const life=createEfbTerrainLifecycle({getApis:()=>e.apis});
    assert.equal(await life.activate({}),"unavailable");
    assert.equal(await life.activate({}),"unavailable");
    assert.deepEqual([e.calls.profile,e.calls.bus],[1,1]);
});

test("a stalled CommBus include fails without registering anything", async () => {
    const e = environment();
    delete e.apis.RegisterCommBusListener;
    const life = createEfbTerrainLifecycle({
        getApis:()=>e.apis, includeCommBus:()=>new Promise(()=>{}), waitMs:5
    });
    assert.equal(await life.activate({}),"unavailable");
    assert.equal(e.calls.profile,0);
});
