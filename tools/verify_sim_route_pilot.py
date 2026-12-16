"""Verify the pinned, offline-only pilot routes through the existing Demo command."""
import csv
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


def verify_second_batch(old_channels, names):
    """Independently check reviewed fictional sequences, then use the existing Demo."""
    path = ROOT / "data" / "simulation-pilot-02"
    manifest = read(path / "manifest.json")
    pins = manifest["files"]
    require(manifest["schemaVersion"] == 1 and manifest["scope"] == "offline-simulation-pilot"
            and set(pins) == {"routes.json", "catalog.json", "channels.json"}, "batch 02 pins scope or set")
    for name, pin in pins.items():
        require(hashlib.sha256((path / name).read_bytes()).hexdigest() == pin, f"batch 02 hash: {name}")

    changsha = "CN-APT-0035"
    require(names[DAXING] == "北京大兴国际机场" and names[changsha] == "长沙黄花国际机场",
            "batch 02 endpoints no longer agree with airport catalogue")
    specs = [
        (DAXING, changsha, "DEP-0046", "APP-0035", ["BJ", "TJ", "JN", "ZZ", "WH", "CS"]),
        (DAXING, changsha, "DEP-0046", "APP-0035", ["BJ", "SJZ", "ZZ", "WH", "CS"]),
        (changsha, DAXING, "DEP-0035", "APP-0046", ["CS", "WH", "ZZ", "SJZ", "BJ"]),
    ]
    node_ids = {"BJ": "0005", "TJ": "0065", "JN": "0035", "ZZ": "0083",
                "WH": "0069", "CS": "0082", "SJZ": "0062"}
    city_names = {"BJ": "北京", "TJ": "天津", "JN": "济南", "ZZ": "郑州",
                  "WH": "武汉", "CS": "长沙", "SJZ": "石家庄"}
    with (ROOT / "docs" / "ARCH_202_LINKS.csv").open(encoding="utf-8", newline="") as links:
        draft_edges = {(r["fromNodeId"], r["toNodeId"]) for r in csv.DictReader(links)}
    allocated = {
        "DEP-0046": (118425, "departure", "北京大兴离场"),
        "ACC-BJ": (120250, "acc", "北京区调"), "ACC-TJ": (122075, "acc", "天津区调"),
        "ACC-SJZ": (123900, "acc", "石家庄区调"), "ACC-JN": (125725, "acc", "济南区调"),
        "APP-0046": (131200, "approach", "北京大兴进近"),
        "ACC-ZZ": (133025, "acc", "郑州区调"), "ACC-WH": (134850, "acc", "武汉区调"),
        "ACC-CS": (136675, "acc", "长沙区调"),
        "APP-0035": (119500, "approach", "长沙黄花进近"),
        "DEP-0035": (121325, "departure", "长沙黄花离场"),
    }
    routes = read(path / "routes.json")
    catalog = read(path / "catalog.json")
    channels = read(path / "channels.json")
    require(len(routes) == len(specs) == len(catalog["definitions"])
            and catalog["schemaVersion"] == channels["schemaVersion"] == 1
            and catalog["coverageVersion"] == "SIM-COV-02"
            and catalog["frequencyVersion"] == channels["frequencyVersion"] == "SIM-FREQ-02"
            and channels["mode"] == "offline-simulation-pilot" and channels["runtimeEnabled"] is False,
            "batch 02 scope, number of routes, or version wrong")
    rows = {a["positionId"]: a for a in channels["allocations"]}
    old_rows = {a["positionId"]: a for a in old_channels["allocations"]}
    require(len(rows) == len(allocated) == len(channels["allocations"]) and set(rows) == set(allocated),
            "batch 02 seat set or duplicates")
    for position, (khz, role, label) in allocated.items():
        a = rows[position]
        require((a["frequencyId"], a["origin"], a["channelKHz"], a["spacingKHz"],
                 a["role"], a["displayName"]) == ("FX-" + position, ORIGINAL, khz, 25, role, label),
                f"batch 02 allocation wrong: {position}")
        if position in old_rows:
            require(a == old_rows[position], f"batch 02 altered shared seat: {position}")
        else:
            require(all(khz != old["channelKHz"] for old in old_rows.values()),
                    f"batch 02 reuses an existing seat channel: {position}")
    frequency_refs = {(a["positionId"], a["frequencyId"], a["origin"]) for a in catalog["frequencies"]}
    require(len(frequency_refs) == len(catalog["frequencies"]) == len(rows)
            and frequency_refs == {(p, "FX-" + p, ORIGINAL) for p in rows},
            "batch 02 non-project or missing frequency references")

    expected_edges = set()
    keys = []
    with tempfile.TemporaryDirectory() as directory:
        tmp = Path(directory)
        for i, (plan, (origin, dest, dep, app, cities)) in enumerate(zip(routes, specs)):
            require((plan["originAirportId"], plan["destinationAirportId"], plan["departurePositionId"],
                     plan["approachPositionId"], plan["navigationVersion"]) ==
                    (origin, dest, dep, app, "SIM-ROUTE-02"), f"batch 02 route {i} identity/versions")
            draft_nodes = ["CN-CITY-" + node_ids[city] for city in cities]
            require(all(edge in draft_edges for edge in zip(draft_nodes, draft_nodes[1:])),
                    f"batch 02 route {i} uses an unreviewed draft hop")
            seats = ["ACC-" + c for c in cities]
            expected_edges.update(zip([dep, *seats], [*seats, app]))
            require(len(plan["legs"]) == len(seats)
                    and all(leg[k].startswith("SIM-") for leg in plan["legs"] for k in ("fromFixId", "toFixId")),
                    f"batch 02 route {i} must use synthetic fixes and exact seats")
            route_file = tmp / f"route-{i}.json"
            route_file.write_text(json.dumps(plan), encoding="utf-8")
            key = demo("route-key", route_file)["routeKey"]
            keys.append(key)
            preview = demo("route-preview", route_file, path / "catalog.json", pins["catalog.json"],
                           path / "channels.json", pins["channels.json"], "--json")
            expected = [(j, p, city_names[cities[j]] + "区调", allocated[p][0]) for j, p in enumerate(seats)]
            require(preview["isReady"] and preview["routeKey"] == key
                    and preview["departure"]["positionId"] == dep and preview["approach"]["positionId"] == app
                    and [(r["legIndex"], r["positionId"], r["displayName"], r["channelKHz"])
                         for r in preview["rows"]] == expected,
                    f"batch 02 route {i} wrong exact ordered preview")
        require(len(set(keys)) == 3 and {d["routeKey"] for d in catalog["definitions"]} == set(keys)
                and len(expected_edges) == len(catalog["edges"]) == 15
                and {(e["fromPositionId"], e["toPositionId"]) for e in catalog["edges"]} == expected_edges,
                "batch 02 non-reviewed extra/missing route or edge")
        full = demo("route-coverage-report", path / "routes.json", pins["routes.json"],
                    path / "catalog.json", pins["catalog.json"], path / "channels.json", pins["channels.json"])
        require(full["isComplete"] and (full["expectedCount"], full["readyCount"], full["blockedCount"]) == (3, 3, 0)
                and [r["routeKey"] for r in full["rows"]] == keys,
                "batch 02 published denominator or exact route membership wrong")
        trimmed = tmp / "trimmed.json"
        trimmed.write_text(json.dumps(routes[:2]), encoding="utf-8")
        blocked = demo("route-coverage-report", trimmed, pins["routes.json"], path / "catalog.json",
                       pins["catalog.json"], path / "channels.json", pins["channels.json"], expected_code=2)
        require(blocked["expectedCount"] is None and not blocked["isComplete"] and not blocked["rows"],
                "batch 02 denominator changed without matching the approved pin")
    print("Pilot 02: 3 of 3 offline routes ready, 16 ACC intervals, 11 original channels in scope, 15 directed handoffs.")


def verify_shared_acc_batch(first_channels, names):
    path = ROOT / "data" / "simulation-pilot-03"
    manifest = read(path / "manifest.json")
    pins = manifest["files"]
    require(manifest["schemaVersion"] == 1 and manifest["scope"] == "offline-simulation-pilot"
            and set(pins) == {"routes.json", "catalog.json", "channels.json"}, "batch 03 manifest")
    for name, pin in pins.items():
        require(hashlib.sha256((path / name).read_bytes()).hexdigest() == pin, f"batch 03 hash: {name}")

    capital = "CN-APT-0017"
    require(names[DAXING] == "北京大兴国际机场" and names[capital] == "北京首都国际机场", "batch 03 airports")
    with (ROOT / "docs" / "ARCH_202_AIRPORTS.csv").open(encoding="utf-8", newline="") as source:
        groups = {row["airportRecordId"]: row["nodeId"] for row in csv.DictReader(source)}
    require(groups[DAXING] == groups[capital] == "CN-CITY-0005", "batch 03 shared draft ACC")

    routes = read(path / "routes.json")
    catalogue_path = path / "catalog.json"
    channels_path = path / "channels.json"
    catalogue = read(catalogue_path)
    channels = read(channels_path)
    allocations = {row["positionId"]: row for row in channels["allocations"]}
    specs = [
        (DAXING, capital, "DEP-0046", "APP-0017"),
        (capital, DAXING, "DEP-0017", "APP-0046"),
    ]
    require(len(routes) == len(catalogue["definitions"]) == 2
            and catalogue["coverageVersion"] == "SIM-COV-03"
            and catalogue["frequencyVersion"] == channels["frequencyVersion"] == "SIM-FREQ-03"
            and channels["mode"] == "offline-simulation-pilot" and channels["runtimeEnabled"] is False,
            "batch 03 count, scope or versions")
    expected_edges = {(dep, "ACC-BJ") for _, _, dep, _ in specs} | {
        ("ACC-BJ", app) for _, _, _, app in specs}
    require(len(catalogue["edges"]) == 4
            and {(e["fromPositionId"], e["toPositionId"]) for e in catalogue["edges"]} == expected_edges,
            "batch 03 terminal edge changed or fake ACC self handoff")
    require(len(allocations) == len(channels["allocations"]) == 5
            and set(allocations) == {"DEP-0046", "DEP-0017", "APP-0046", "APP-0017", "ACC-BJ"}
            and len({a["channelKHz"] for a in allocations.values()}) == 5, "batch 03 duplicate or missing channels")
    old = {a["positionId"]: a for c in [first_channels, read(ROOT / "data/simulation-pilot-02/channels.json")]
           for a in c["allocations"]}
    for a in allocations.values():
        require(a["origin"] == ORIGINAL and a["frequencyId"] == "FX-" + a["positionId"] and a["spacingKHz"] == 25,
                f"batch 03 unapproved channel reference {a['positionId']}")
    for position in ("DEP-0046", "APP-0046", "ACC-BJ"):
        require(allocations[position] == old[position], f"batch 03 shared channel changed: {position}")
    for position, khz, role, name in [("DEP-0017", 123150, "departure", "北京首都离场"),
                                       ("APP-0017", 124975, "approach", "北京首都进近")]:
        a = allocations[position]
        require((a["channelKHz"], a["role"], a["displayName"]) == (khz, role, name)
                and khz not in {prior["channelKHz"] for prior in old.values()}, f"batch 03 new channel: {position}")

    prefix = (catalogue_path, pins["catalog.json"])
    suffix = (channels_path, pins["channels.json"])
    batch = (path / "routes.json", pins["routes.json"])
    with tempfile.TemporaryDirectory() as directory:
        tmp = Path(directory)
        keys = []
        for i, (plan, (origin, dest, dep, app)) in enumerate(zip(routes, specs)):
            require((plan["originAirportId"], plan["destinationAirportId"], plan["departurePositionId"],
                     plan["approachPositionId"], plan["navigationVersion"]) ==
                    (origin, dest, dep, app, "SIM-ROUTE-03")
                    and len(plan["legs"]) == 1
                    and all(x.startswith("SIM-") for x in plan["legs"][0].values()), f"batch 03 route {i} identity")
            plan_path = tmp / f"route-{i}.json"
            plan_path.write_text(json.dumps(plan), encoding="utf-8")
            preview = demo("route-preview", plan_path, *prefix, *suffix, "--json")
            keys.append(preview["routeKey"])
            require(preview["isReady"] and preview["departure"]["positionId"] == dep
                    and preview["approach"]["positionId"] == app
                    and preview["departure"]["channelKHz"] == allocations[dep]["channelKHz"]
                    and preview["approach"]["channelKHz"] == allocations[app]["channelKHz"]
                    and [row["positionId"] for row in preview["rows"]] == ["ACC-BJ"], f"batch 03 route {i} incorrect preview")
            for change in [
                {"departurePositionId": specs[1 - i][2]},
                {"approachPositionId": specs[1 - i][3]},
                {"originAirportId": dest, "destinationAirportId": origin},
            ]:
                plan_path.write_text(json.dumps({**plan, **change}), encoding="utf-8")
                denied = demo("route-preview", plan_path, *prefix, *suffix, "--json", expected_code=2)
                require(not denied["isReady"] and not denied["rows"] and not denied["departure"]
                        and not denied["approach"], f"batch 03 route {i} borrowed the other airport")
                release = demo("route-release-test", plan_path, *prefix, expected_code=2)
                require(not release["accepted"] and release["active"] is None, "batch 03 mixup activated")
        independently_reviewed_keys = [
            "ABD0DCFDBB77C3BD847F987FF5DD3678565D04910F620B440F0C4D562AB2A57F",
            "0AA0987E84BE9425EB1F230D6EBAB04ED01B4F77752F0298F30A56773E788009",
        ]
        require(keys == independently_reviewed_keys
                and {d["routeKey"] for d in catalogue["definitions"]} == set(keys),
                "batch 03 both directions must have distinct reviewed versions")
        result = demo("route-coverage-report", *batch, *prefix, *suffix)
        require(result["isComplete"] and result["expectedCount"] == result["readyCount"] == 2
                and [r["routeKey"] for r in result["rows"]] == keys, "batch 03 missing direction")
        # Remove the Capital approach handoff but keep Daxing arrivals independent.
        disrupted = {**catalogue, "edges": [edge for edge in catalogue["edges"]
                     if edge["toPositionId"] != "APP-0017"]}
        bad_path = tmp / "missing-capital-approach.json"
        bad_path.write_bytes(json.dumps(disrupted).encode("utf-8"))
        blocked = demo("route-coverage-report", *batch, bad_path,
                       hashlib.sha256(bad_path.read_bytes()).hexdigest(), *suffix, expected_code=2)
        require((blocked["expectedCount"], blocked["readyCount"], blocked["blockedCount"]) == (2, 1, 1)
                and [row["isReady"] for row in blocked["rows"]] == [False, True]
                and any(d.startswith("MISSING_EDGE") for d in blocked["rows"][0]["diagnostics"]),
                "batch 03 missing Capital approach must not affect the Daxing arrival")
    print("Pilot 03: 2 shared-ACC directions ready; wrong airport or terminal swaps and the missing dedicated handoff blocked.")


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
    verify_second_batch(channels, names)
    verify_shared_acc_batch(channels, names)


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as exc:
        sys.exit(f"Pilot verification failed: {exc}")
