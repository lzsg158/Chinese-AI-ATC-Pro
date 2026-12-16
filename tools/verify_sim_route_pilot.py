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

    print("Pilot: 3 exact offline routes, 9 intervals, 8 original simulated channels, 10 directed edges; unlisted reverse blocked.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as exc:
        sys.exit(f"Pilot verification failed: {exc}")
