"""Verify the pinned, offline-only pilot routes through the existing Demo command."""
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "data" / "simulation-pilot"
DEMO = ROOT / "src/ChineseAiAtc.Demo/bin/Release/net8.0/ChineseAiAtc.Demo.dll"
DAXING = "CN-APT-0046"
JINAN = "CN-APT-0089"
ORIGINAL = "project-authored-fictional"
CASES = {
    "east.json": (DAXING, JINAN, "DEP-0046", "APP-0089", ["ACC-BJ", "ACC-TJ", "ACC-JN"]),
    "west.json": (DAXING, JINAN, "DEP-0046", "APP-0089", ["ACC-BJ", "ACC-SJZ", "ACC-JN"]),
    "return.json": (JINAN, DAXING, "DEP-0089", "APP-0046", ["ACC-JN", "ACC-TJ", "ACC-BJ"]),
}
SLOTS = ["DEP-0046", "ACC-BJ", "ACC-TJ", "ACC-SJZ", "ACC-JN", "APP-0089", "DEP-0089", "APP-0046"]


def require(condition, message):
    if not condition:
        raise ValueError(message)


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def demo(*args, expected_code=0):
    step = subprocess.run(["dotnet", str(DEMO), *map(str, args)],
                          capture_output=True, text=True, encoding="utf-8", timeout=15)
    require(step.returncode == expected_code, f"unexpected Demo exit: {step.returncode}: {step.stderr}")
    return json.loads(step.stdout)


def main():
    manifest = read(DATA / "manifest.json")
    require(manifest["schemaVersion"] == 1 and manifest["scope"] == "offline-simulation-pilot",
            "manifest scope or schema wrong")
    require(set(manifest["files"]) == {"catalog.json", "channels.json", *CASES}, "wrong manifest files")
    for name, pin in manifest["files"].items():
        require(hashlib.sha256((DATA / name).read_bytes()).hexdigest() == pin, f"pin mismatch: {name}")

    pin = manifest["files"]["catalog.json"]
    channels_pin = manifest["files"]["channels.json"]
    catalog = read(DATA / "catalog.json")
    channels = read(DATA / "channels.json")
    require(channels["schemaVersion"] == 1 and channels["mode"] == "offline-simulation-pilot"
            and channels["runtimeEnabled"] is False and channels["frequencyVersion"] == catalog["frequencyVersion"],
            "channel sidecar scope/version wrong")
    by_position = {x["positionId"]: x for x in channels["allocations"]}
    require(len(channels["allocations"]) == len(by_position) == len(SLOTS)
            and set(by_position) == set(SLOTS), "invalid sidecar positions")
    require(len(catalog["frequencies"]) == len(SLOTS), "catalog frequency count wrong")
    expected_frequency_refs = {("FX-" + p, p, ORIGINAL) for p in SLOTS}
    require({(x["frequencyId"], x["positionId"], x["origin"]) for x in catalog["frequencies"]}
            == expected_frequency_refs, "catalog uses an unknown or non-project frequency ref")
    for i, position in enumerate(SLOTS):
        x = by_position[position]
        k = x["channelKHz"]
        require(x["frequencyId"] == "FX-" + position and x["origin"] == ORIGINAL
                and x["role"] == {"ACC": "acc", "DEP": "departure", "APP": "approach"}[position[:3]]
                and type(k) is int and x["spacingKHz"] == 25 and 118000 <= k <= 136990
                and (k - 118000) % 25 == 0 and k == 118000 + 25 * (17 + 73 * i),
                f"channel sidecar allocation wrong: {position}")
    require(len({x["channelKHz"] for x in channels["allocations"]}) == len(SLOTS), "duplicate channels")

    official = read(ROOT / "data" / "airport-catalog.json")
    names = {x["id"]: x["airportName"] for x in official["airportRecords"]}
    require(names[DAXING] == "北京大兴国际机场" and names[JINAN] == "济南遥墙国际机场",
            "pilot endpoint no longer matches airport catalogue")
    expected_edges = set()
    seen_keys = set()
    for name, (origin, destination, dep, app, expected) in CASES.items():
        f = DATA / name
        plan = read(f)
        require((plan["originAirportId"], plan["destinationAirportId"], plan["departurePositionId"],
                 plan["approachPositionId"]) == (origin, destination, dep, app), f"wrong endpoints: {name}")
        require(len(plan["legs"]) == len(expected) and
                all(leg[k].startswith("SIM-") for leg in plan["legs"] for k in ("fromFixId", "toFixId")),
                f"non-synthetic or wrong-length plan: {name}")
        expected_edges.update(zip([dep, *expected], [*expected, app]))

        key = demo("route-key", f)["routeKey"]
        require(key not in seen_keys, f"duplicate route key: {name}")
        seen_keys.add(key)
        result = demo("route-release-test", f, DATA / "catalog.json", pin)
        rows = result["active"]["assignments"]
        require(result["mode"] == "offline-release-test" and result["accepted"] is True
                and result["active"]["routeKey"] == key
                and result["active"]["catalogSha256"].lower() == pin
                and [(row["legIndex"], row["positionId"], row["frequencyId"]) for row in rows]
                == [(i, p, "FX-" + p) for i, p in enumerate(expected)],
                f"wrong exact seat order, route key or catalogue pin: {name}")
        preview = demo("route-preview", f, DATA / "catalog.json", pin,
                       DATA / "channels.json", channels_pin, "--json")
        require(preview["mode"] == "offline-route-preview" and preview["isReady"] is True
                and preview["routeKey"] == key
                and (preview["originAirportId"], preview["destinationAirportId"]) == (origin, destination)
                and (preview["departure"]["positionId"], preview["approach"]["positionId"]) == (dep, app)
                and (preview["departure"]["channelKHz"], preview["approach"]["channelKHz"])
                == (by_position[dep]["channelKHz"], by_position[app]["channelKHz"])
                and [(row["positionId"], row["displayName"], row["channelKHz"],
                      row["fromFixId"], row["toFixId"]) for row in preview["rows"]]
                == [(p, by_position[p]["displayName"], by_position[p]["channelKHz"],
                     leg["fromFixId"], leg["toFixId"]) for p, leg in zip(expected, plan["legs"])],
                f"wrong preview endpoints, ordered display/number or fixes: {name}")

    require(len(catalog["definitions"]) == len(CASES)
            and {d["routeKey"] for d in catalog["definitions"]} == seen_keys, "wrong catalogue route list")
    require(len(catalog["edges"]) == len(expected_edges) == 10
            and {(e["fromPositionId"], e["toPositionId"]) for e in catalog["edges"]} == expected_edges,
            "directed edges differ from the three reviewed plans")

    # A separate return is authorized; reversing the east waypoints must not borrow it.
    reverse = read(DATA / "return.json")
    reverse["legs"] = [{"fromFixId": x["toFixId"], "toFixId": x["fromFixId"]}
                       for x in reversed(read(DATA / "east.json")["legs"])]
    with tempfile.TemporaryDirectory() as d:
        path = Path(d) / "unlisted-reverse.json"
        path.write_text(json.dumps(reverse), encoding="utf-8")
        blocked = demo("route-release-test", path, DATA / "catalog.json", pin, expected_code=2)
        require(blocked["accepted"] is False and blocked["active"] is None, "unlisted reverse was activated")
        raw = read(DATA / "east.json")
        raw["legs"][1]["toFixId"] = raw["legs"][2]["fromFixId"] = "SIM-WEST-02"
        mixed = Path(d) / "mixed.json"
        mixed.write_text(json.dumps(raw), encoding="utf-8")
        for route, channel_pin in [(mixed, channels_pin), (path, channels_pin), (DATA / "east.json", "0" * 64)]:
            preview = demo("route-preview", route, DATA / "catalog.json", pin,
                           DATA / "channels.json", channel_pin, "--json", expected_code=2)
            require(preview["isReady"] is False and preview["rows"] == []
                    and preview["departure"] is None and preview["approach"] is None
                    and len(preview["diagnostics"]) > 0, "unapproved preview was partially displayed")
        batch = Path(d) / "expected-routes.json"

        def report(routes, expected_code, batch_pin=None):
            batch.write_bytes(json.dumps(routes).encode("utf-8"))
            digest = batch_pin or hashlib.sha256(batch.read_bytes()).hexdigest()
            return demo("route-coverage-report", batch, digest, DATA / "catalog.json", pin,
                        DATA / "channels.json", channels_pin, expected_code=expected_code)

        baseline_routes = [read(DATA / name) for name in CASES]
        full = report(baseline_routes, 0)
        require(full["mode"] == "offline-route-coverage-report" and full["isComplete"] is True
                and (full["expectedCount"], full["readyCount"], full["blockedCount"]) == (3, 3, 0)
                and {row["routeKey"] for row in full["rows"]} == seen_keys
                and [row["index"] for row in full["rows"]] == [0, 1, 2]
                and all(row["isReady"] is True and "assignments" not in row for row in full["rows"]),
                "unexpected approved route counts or row detail")
        missing = report([*baseline_routes, reverse], 2)
        locked_batch_pin = hashlib.sha256(batch.read_bytes()).hexdigest()
        require(missing["isComplete"] is False
                and (missing["expectedCount"], missing["readyCount"], missing["blockedCount"]) == (4, 3, 1)
                and missing["rows"][3]["isReady"] is False and missing["rows"][3]["diagnostics"],
                "unlisted route disappeared from the denominator")
        trimmed = report(baseline_routes, 2, locked_batch_pin)
        require(trimmed["isComplete"] is False and trimmed["expectedCount"] is None
                and trimmed["rows"] == [] and trimmed["diagnostics"][0].startswith("BATCH_PIN_MISMATCH:"),
                "a missing route could be removed without changing the approved batch pin")
        # Human-readable output must show original frequencies and its read-only purpose.
        human = subprocess.run(["dotnet", str(DEMO), "route-preview", str(DATA / "east.json"),
                                str(DATA / "catalog.json"), pin, str(DATA / "channels.json"), channels_pin],
                               capture_output=True, text=True, encoding="utf-8", timeout=15)
        require(human.returncode == 0 and "不执行放行或转频" in human.stdout
                and "天津区调，频率 122.075" in human.stdout
                and "石家庄区调" not in human.stdout, "human preview mislabels east route")

    print("Pilot: 3 exact offline routes, 9 intervals, 8 original simulated channels, 10 directed edges; unlisted reverse blocked.")
    print("Preview: 3 exact JSON views and east human-readable view verified; mixed path, unlisted reverse and wrong channel pin blocked.")
    print("Coverage batch: 3 ready; with an unlisted route 3 of 4 ready; trimming the pinned batch rejected.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as exc:
        sys.exit(f"Pilot verification failed: {exc}")
