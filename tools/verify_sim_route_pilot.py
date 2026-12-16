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
    pln_dir = DATA / "pln"
    pln_manifest = read(pln_dir / "pins.json")
    require(pln_manifest["scope"] == "offline-simulation-pln-fixtures"
            and set(pln_manifest["files"]) == {Path(name).stem + "-binding.json" for name in CASES},
            "wrong PLN sample manifest")
    pln_hashes = pln_manifest["files"]
    efb_dir = DATA / "efb"
    efb_manifest = read(efb_dir / "pins.json")
    require(efb_manifest["scope"] == "offline-simulation-efb-fixtures"
            and set(efb_manifest["files"]) == set(pln_hashes), "wrong EFB sample manifest")
    efb_hashes = efb_manifest["files"]

    def preview_pln(pln, binding, binding_pin, expected_code=0):
        return demo("route-preview-pln", pln, binding, binding_pin, DATA / "catalog.json", pin,
                    DATA / "channels.json", channels_pin, "--json", expected_code=expected_code)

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
        stem = Path(name).stem
        pln = pln_dir / (stem + ".pln")
        binding = pln_dir / (stem + "-binding.json")
        binding_pin = pln_hashes[binding.name]
        require(hashlib.sha256(binding.read_bytes()).hexdigest() == binding_pin
                and read(binding)["plnSha256"] == hashlib.sha256(pln.read_bytes()).hexdigest(),
                f"wrong raw PLN or binding pin: {name}")
        require(preview_pln(pln, binding, binding_pin) == preview,
                f"PLN preview changed the ordered route or channels: {name}")
        efb = efb_dir / pln.name
        efb_binding = efb_dir / binding.name
        efb_binding_pin = efb_hashes[efb_binding.name]
        require(hashlib.sha256(efb_binding.read_bytes()).hexdigest() == efb_binding_pin
                and read(efb_binding)["plnSha256"] == hashlib.sha256(efb.read_bytes()).hexdigest(),
                f"wrong EFB bytes or binding pin: {name}")
        require(preview_pln(efb, efb_binding, efb_binding_pin) == preview,
                f"EFB preview changed the ordered route or channels: {name}")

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
        mutated_pln = Path(d) / "altered.pln"
        east_pln = pln_dir / "east.pln"
        east_binding = pln_dir / "east-binding.json"
        west_binding = pln_dir / "west-binding.json"
        mutated_pln.write_bytes(east_pln.read_bytes() + b"\x20")
        for pln, binding, binding_pin, diagnostic in [
            (east_pln, west_binding, pln_hashes[west_binding.name], "PLN_HASH_MISMATCH"),
            (mutated_pln, east_binding, pln_hashes[east_binding.name], "PLN_HASH_MISMATCH"),
            (east_pln, east_binding, "0" * 64, "PLN_BINDING_PIN_MISMATCH"),
        ]:
            blocked_pln = preview_pln(pln, binding, binding_pin, expected_code=2)
            require(blocked_pln["isReady"] is False and blocked_pln["rows"] == []
                    and blocked_pln["departure"] is None and blocked_pln["approach"] is None
                    and any(message.startswith(diagnostic) for message in blocked_pln["diagnostics"]),
                    "invalid PLN or binding produced a partial preview")
        east_efb = efb_dir / "east.pln"
        east_efb_binding = efb_dir / "east-binding.json"
        west_efb_binding = efb_dir / "west-binding.json"
        unsupported = Path(d) / "procedure.pln"
        unsupported.write_bytes(east_efb.read_bytes().replace(
            b"</FlightPlan.FlightPlan>",
            b"<DepartureDetails><RunwayNumberFP>1</RunwayNumberFP></DepartureDetails></FlightPlan.FlightPlan>"))
        blocked_binding = Path(d) / "repinned.json"
        repinned = read(east_efb_binding)
        repinned["plnSha256"] = hashlib.sha256(unsupported.read_bytes()).hexdigest()
        blocked_binding.write_bytes(json.dumps(repinned).encode("utf-8"))
        for pln, binding, binding_pin, diagnostic in [
            (east_efb, east_binding, pln_hashes[east_binding.name], "PLN_HASH_MISMATCH"),
            (east_efb, west_efb_binding, efb_hashes[west_efb_binding.name], "PLN_HASH_MISMATCH"),
            (unsupported, east_efb_binding, efb_hashes[east_efb_binding.name], "PLN_HASH_MISMATCH"),
            (unsupported, blocked_binding, hashlib.sha256(blocked_binding.read_bytes()).hexdigest(),
             "PLN_UNSUPPORTED"),
        ]:
            blocked_efb = preview_pln(pln, binding, binding_pin, expected_code=2)
            require(blocked_efb["isReady"] is False and blocked_efb["rows"] == []
                    and blocked_efb["departure"] is None and blocked_efb["approach"] is None
                    and any(message.startswith(diagnostic) for message in blocked_efb["diagnostics"]),
                    "invalid EFB plan produced a partial preview")
        # Human-readable output must show original frequencies and its read-only purpose.
        human = subprocess.run(["dotnet", str(DEMO), "route-preview", str(DATA / "east.json"),
                                str(DATA / "catalog.json"), pin, str(DATA / "channels.json"), channels_pin],
                               capture_output=True, text=True, encoding="utf-8", timeout=15)
        require(human.returncode == 0 and "不执行放行或转频" in human.stdout
                and "天津区调，频率 122.075" in human.stdout
                and "石家庄区调" not in human.stdout, "human preview mislabels east route")

    print("Pilot: 3 exact offline routes, 9 intervals, 8 original simulated channels, 10 directed edges; unlisted reverse blocked.")
    print("Preview: 3 exact JSON views and east human-readable view verified; mixed path, unlisted reverse and wrong channel pin blocked.")
    print("PLN: 3 pinned pilot previews match JSON; wrong binding, changed XML bytes, and wrong pin blocked.")
    print("EFB: 3 pinned IFR subset previews match JSON; legacy or wrong-route binding, changed bytes, and re-pinned procedure blocked.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as exc:
        sys.exit(f"Pilot verification failed: {exc}")
