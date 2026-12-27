#!/usr/bin/env python3
"""Build the project-authored national frequency plan.

Airport identities come from the project airport catalogue. Every frequency is
original fictional project data generated offline by a fixed-seed, deterministic
algorithm for simulation only. These values are not for real flight operations;
no real-world ATC frequency, AIP, online frequency database, or MSFS
facility/scene frequency data is read or used.
"""
from __future__ import annotations

import hashlib
import json
import random
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
AIRPORT_PATH = ROOT / "data" / "airport-catalog.json"
CITY_PATH = ROOT / "data" / "city-node-candidates.json"
OUTPUT_PATH = ROOT / "data" / "frequency-plan.json"

# Project-authored simulation regions, based on the airport catalogue's
# administrative groups. The region names are simulation labels, not claims
# about real air-traffic-control boundaries.
REGION_SPECS = [
    ("华北地区", "CN-REGION-HB", "华北模拟管制区", "北京"),
    ("东北地区", "CN-REGION-DB", "东北模拟管制区", "沈阳"),
    ("华东地区", "CN-REGION-HD", "华东模拟管制区", "上海"),
    ("中南地区", "CN-REGION-ZN", "中南模拟管制区", "广州"),
    ("西南地区", "CN-REGION-XN", "西南模拟管制区", "成都"),
    ("西北地区", "CN-REGION-XB", "西北模拟管制区", "西安"),
    ("新疆地区", "CN-REGION-XJ", "新疆模拟管制区", "乌鲁木齐"),
]
REGION_BY_CAAC = {item[0]: item for item in REGION_SPECS}
RING = ["CN-REGION-HB", "CN-REGION-DB", "CN-REGION-HD", "CN-REGION-ZN",
        "CN-REGION-XN", "CN-REGION-XB", "CN-REGION-XJ"]
# Project-authored simulation frequency plan metadata. The fixed timestamp and
# allocation seed keep repeated generator runs byte-for-byte reproducible.
PLAN_VERSION = "0.6.0"
UPDATED_AT = "2026-12-27T12:00:00Z"
ALLOCATION_SEED = 20261227
FREQUENCY_STEP_KHZ = 25
FREQUENCY_UNIT = "COM1"
RESERVED_FREQUENCIES_KHZ = frozenset({
    # Real-world aviation reserved guards, never allocated.
    121_500,
    122_800,
    123_450,
    # Phase 1A basic fallback pool channels, kept unallocated in the formal plan.
    126_500,
    126_600,
    126_700,
    126_800,
    126_900,
    127_000,
    127_100,
})

# Non-overlapping project role bands (inclusive kHz endpoints, 25 kHz raster).
# These are fictional simulation allocations, not real-world frequency rules.
ROLE_BAND_SPECS = (
    ("tower", "Tower 塔台", 118_000, 119_475),
    ("ground", "Ground/Apron 地面/机坪", 119_500, 120_975),
    ("clearanceDelivery", "Clearance 放行", 121_000, 122_475),
    ("departure", "Departure 离场", 122_500, 123_975),
    ("approach", "Approach 进近", 124_000, 129_975),
)
ACC_FREQUENCY_START_KHZ = 130_000  # 130.000 MHz
ACC_FREQUENCY_END_KHZ = 136_975  # 136.975 MHz
ACC_REQUIRED_FREQUENCY_KHZ = 130_000
HUB_SECTOR_COUNT = 4
DEFAULT_SECTOR_COUNT = 2


def load_json(path: Path) -> dict:
    with path.open(encoding="utf-8") as handle:
        return json.load(handle)


def frequency_mhz(khz: int) -> float:
    return round(khz / 1000, 3)


def frequency_object(khz: int) -> dict:
    return {
        "frequencyMHz": frequency_mhz(khz),
        "spacingKHz": 25,
        "enabled": True,
        "radioUnit": FREQUENCY_UNIT,
    }


def band_channels(start_khz: int, end_khz: int) -> list[int]:
    """Return project-allocatable 25 kHz channels in an inclusive band."""
    return [
        khz
        for khz in range(start_khz, end_khz + 1, FREQUENCY_STEP_KHZ)
        if khz not in RESERVED_FREQUENCIES_KHZ
    ]


def derive_rng(salt: str) -> random.Random:
    """Derive a stable per-region/role RNG independent of process hash seeds."""
    digest = hashlib.sha256(
        f"{ALLOCATION_SEED}:{salt}".encode("utf-8")
    ).digest()
    return random.Random(int.from_bytes(digest, "big"))


def allocate_acc_frequencies(cities: list[dict]) -> dict[str, int]:
    """Assign globally unique original primary ACC frequencies with 130.000 included.

    These are the 267 primary-sector frequencies from plan 0.5.0, kept
    unchanged in plan 0.6.0. The non-130.000 channels are shuffled, 266 are
    selected, then the combined set is shuffled again and paired with shuffled
    city IDs so the assignment is not ordered by city ID and never increases
    sequentially by city order. Additional sectors reuse channels only when
    non-adjacent, as allocated by allocate_additional_acc_frequencies.
    """
    channels = band_channels(ACC_FREQUENCY_START_KHZ, ACC_FREQUENCY_END_KHZ)
    if ACC_REQUIRED_FREQUENCY_KHZ not in channels:
        raise SystemExit("required ACC frequency 130.000 is not allocatable")
    other_channels = [khz for khz in channels if khz != ACC_REQUIRED_FREQUENCY_KHZ]
    if len(cities) - 1 > len(other_channels):
        raise SystemExit("ACC frequency band has too few channels")
    rng = derive_rng("ACC")
    rng.shuffle(other_channels)
    selected = [ACC_REQUIRED_FREQUENCY_KHZ] + other_channels[: len(cities) - 1]
    rng.shuffle(selected)
    city_ids = [city["id"] for city in cities]
    rng.shuffle(city_ids)
    return dict(zip(city_ids, selected))


def allocate_additional_acc_frequencies(
    cities: list[dict],
    city_adjacency: dict[str, set[str]],
    primary_frequency_by_city: dict[str, int],
    sector_count_by_city: dict[str, int],
) -> dict[tuple[str, int], int]:
    """Assign deterministic frequencies for non-primary sectors.

    Every city keeps its globally unique primary frequency. Same-city sectors
    and all sectors in adjacent cities must differ; non-adjacent cities may
    reuse a channel because 548 sectors exceed the 280 ACC channels. Iteration
    is over sorted city IDs and fixed sector indices, with a SHA-256-derived
    RNG per city/sector, so repeated generation is byte-for-byte stable and
    independent of process hash seeds or call order.
    """
    channels = band_channels(ACC_FREQUENCY_START_KHZ, ACC_FREQUENCY_END_KHZ)
    used_by_city = {
        city["id"]: {primary_frequency_by_city[city["id"]]}
        for city in cities
    }
    allocations: dict[tuple[str, int], int] = {}
    for city in sorted(cities, key=lambda item: item["id"]):
        city_id = city["id"]
        for sector_index in range(2, sector_count_by_city[city_id] + 1):
            forbidden = set(used_by_city[city_id])
            for neighbor_id in city_adjacency[city_id]:
                forbidden.update(used_by_city.get(neighbor_id, set()))
            candidates = [khz for khz in channels if khz not in forbidden]
            if not candidates:
                raise SystemExit(
                    f"ACC frequency band exhausted for {city_id} sector {sector_index}"
                )
            rng = derive_rng(f"ACC-MULTI:{city_id}:{sector_index}")
            rng.shuffle(candidates)
            chosen = candidates[0]
            allocations[(city_id, sector_index)] = chosen
            used_by_city[city_id].add(chosen)
    return allocations


def allocate_airport_frequencies(
    airports: dict[str, dict],
    airport_city_ids: dict[str, str],
    city_by_id: dict[str, dict],
) -> dict[str, dict[str, int]]:
    """Allocate original role-band frequencies per region without duplicates.

    Each region/role pair gets an independent fixed salted shuffle of both its
    usable channels and airports, so assignments differ by region and are never
    sequential in airport-ID order. Bands do not overlap, and ACC uses a higher
    band, so all enabled airport frequencies plus ACC frequencies are unique
    within each region.
    """
    region_airport_ids: dict[str, list[str]] = {spec[1]: [] for spec in REGION_SPECS}
    for airport_id in sorted(airports):
        city = city_by_id[airport_city_ids[airport_id]]
        region_airport_ids[city["regionId"]].append(airport_id)

    allocations: dict[str, dict[str, int]] = {airport_id: {} for airport_id in airports}
    for region_id, airport_ids in region_airport_ids.items():
        for role_key, role_label, start_khz, end_khz in ROLE_BAND_SPECS:
            channels = band_channels(start_khz, end_khz)
            if len(channels) < len(airport_ids):
                raise SystemExit(
                    f"{role_label} band exhausted in {region_id}: "
                    f"need {len(airport_ids)}, have {len(channels)}"
                )
            rng = derive_rng(f"{region_id}:{role_key}")
            shuffled_channels = channels[:]
            rng.shuffle(shuffled_channels)
            shuffled_airports = airport_ids[:]
            rng.shuffle(shuffled_airports)
            for airport_id, frequency_khz in zip(shuffled_airports, shuffled_channels):
                allocations[airport_id][role_key] = frequency_khz
    return allocations


def main() -> None:
    airport_catalog = load_json(AIRPORT_PATH)
    city_catalog = load_json(CITY_PATH)
    airports = {record["id"]: record for record in airport_catalog["airportRecords"]}
    if len(airports) != 270:
        raise SystemExit(f"expected 270 airport records, found {len(airports)}")

    candidates = city_catalog["candidates"]
    if len(candidates) != 85:
        raise SystemExit(f"expected 85 city candidates, found {len(candidates)}")

    cities = []
    city_by_id = {}
    linked_airport_ids = set()
    airport_city_ids = {}

    # 1. Existing candidate city labels, grouped by their airport links.
    for candidate in candidates:
        linked_ids = candidate["seedAirportRecordIds"]
        missing = [airport_id for airport_id in linked_ids if airport_id not in airports]
        if missing:
            raise SystemExit(f"candidate {candidate['id']} references unknown airports: {missing}")
        regions = {airports[airport_id]["caacRegion"] for airport_id in linked_ids}
        if len(regions) != 1:
            raise SystemExit(f"candidate {candidate['id']} has ambiguous regions: {regions}")
        region = next(iter(regions))
        region_spec = REGION_BY_CAAC[region]
        city = {
            "id": candidate["id"],
            "name": candidate["displayName"],
            "regionId": region_spec[1],
            "terminalPositionIds": [],
            "accSectors": [],
        }
        cities.append(city)
        city_by_id[city["id"]] = city
        linked_airport_ids.update(linked_ids)
        for airport_id in linked_ids:
            airport_city_ids[airport_id] = city["id"]

    # 2. Airports without verified city labels receive one project-defined
    #    airport service-area node each. This is coverage design, not a claim
    #    that the airport name is the real administrative city.
    for airport_id, airport in airports.items():
        if airport_id in linked_airport_ids:
            continue
        region_spec = REGION_BY_CAAC[airport["caacRegion"]]
        suffix = airport_id.removeprefix("CN-APT-")
        city = {
            "id": f"CN-CITY-SVC-{suffix}",
            "name": f"{airport['airportName']}服务区",
            "regionId": region_spec[1],
            "terminalPositionIds": [],
            "accSectors": [],
        }
        cities.append(city)
        city_by_id[city["id"]] = city
        airport_city_ids[airport_id] = city["id"]

    if len(cities) != 267:
        raise SystemExit(f"expected 267 city/service-area nodes, found {len(cities)}")
    if len(airport_city_ids) != 270 or set(airport_city_ids) != set(airports):
        raise SystemExit("every airport must map to exactly one city/service-area node")

    # 3. Regional hubs, city adjacency graph, multi-sector ACC structure and
    #    frequencies. Primary sectors keep the exact 0.5.0 IDs/names/frequencies.
    regions = []
    region_cities = {spec[1]: [] for spec in REGION_SPECS}
    for city in cities:
        region_cities[city["regionId"]].append(city)

    hubs = {}
    for caac_region, region_id, region_name, hub_label in REGION_SPECS:
        region_city_list = region_cities[region_id]
        hubs_in_region = [city for city in region_city_list if city["name"] == hub_label]
        if len(hubs_in_region) != 1:
            raise SystemExit(f"expected exactly one hub {hub_label} in {region_name}")
        hub = hubs_in_region[0]
        hubs[region_id] = hub
        regions.append({
            "id": region_id,
            "name": region_name,
            "cityIds": [city["id"] for city in region_city_list],
        })

    city_adjacency: dict[str, set[str]] = {city["id"]: set() for city in cities}

    def add_city_edge(first_city_id: str, second_city_id: str) -> None:
        if first_city_id == second_city_id:
            return
        city_adjacency[first_city_id].add(second_city_id)
        city_adjacency[second_city_id].add(first_city_id)

    for region_id, region_city_list in region_cities.items():
        hub = hubs[region_id]
        for city in region_city_list:
            if city["id"] != hub["id"]:
                add_city_edge(hub["id"], city["id"])
        ring_position = RING.index(region_id)
        for neighbor_region in (
            RING[(ring_position - 1) % len(RING)],
            RING[(ring_position + 1) % len(RING)],
        ):
            if neighbor_region == region_id:
                continue
            add_city_edge(hub["id"], hubs[neighbor_region]["id"])

    hub_city_ids = {hub["id"] for hub in hubs.values()}
    sector_count_by_city = {
        city["id"]: HUB_SECTOR_COUNT if city["id"] in hub_city_ids else DEFAULT_SECTOR_COUNT
        for city in cities
    }
    if sum(sector_count_by_city.values()) != 548:
        raise SystemExit("expected 548 ACC sectors across 267 cities/service areas")

    primary_frequency_by_city = allocate_acc_frequencies(cities)
    additional_frequency_by_sector = allocate_additional_acc_frequencies(
        cities, city_adjacency, primary_frequency_by_city, sector_count_by_city
    )
    for city in cities:
        city_id = city["id"]
        is_service_area = city_id.startswith("CN-CITY-SVC-")
        base_name = (
            city["name"].removesuffix("服务区")
            if is_service_area
            else city["name"]
        )
        for sector_index in range(1, sector_count_by_city[city_id] + 1):
            if sector_index == 1:
                sector_id = f"ACC-{city_id}"
                sector_name = f"{base_name}区调"
                frequency_khz = primary_frequency_by_city[city_id]
            else:
                sector_id = f"ACC-{city_id}-S{sector_index}"
                sector_name = f"{base_name}区调{sector_index:02d}扇区"
                frequency_khz = additional_frequency_by_sector[(city_id, sector_index)]
            city["accSectors"].append({
                "id": sector_id,
                "name": sector_name,
                "frequency": frequency_object(frequency_khz),
                "enabled": True,
                "adjacentSectorIds": [],
                "handoffTargetSectorIds": [],
            })

    # 4. Same-city sectors are mutually adjacent; adjacent cities form a
    #    complete bipartite sector graph. Every ordered adjacent pair gets a
    #    handed route, preserving all 2964 original route IDs/semantics.
    sector_by_city = {city["id"]: city["accSectors"][0]["id"] for city in cities}
    sector_ids_by_city = {
        city["id"]: [sector["id"] for sector in city["accSectors"]]
        for city in cities
    }
    sector_by_id = {
        sector["id"]: sector
        for city in cities
        for sector in city["accSectors"]
    }

    for city in cities:
        city_id = city["id"]
        adjacent_sector_ids = sorted({
            sector_id
            for other_city_id in ({city_id} | city_adjacency[city_id])
            for sector_id in sector_ids_by_city[other_city_id]
        })
        for sector in city["accSectors"]:
            targets = [
                target_id
                for target_id in adjacent_sector_ids
                if target_id != sector["id"]
            ]
            sector["adjacentSectorIds"] = targets
            sector["handoffTargetSectorIds"] = targets

    routes = {}

    def add_route(route_id: str, from_position_id: str, to_position_id: str) -> None:
        key = (from_position_id, to_position_id)
        if key in routes:
            raise SystemExit(f"duplicate handoff route: {key}")
        routes[key] = {
            "id": route_id,
            "fromPositionId": from_position_id,
            "toPositionId": to_position_id,
        }

    for city in cities:
        for sector in city["accSectors"]:
            from_slug = sector["id"].removeprefix("ACC-")
            for target_sector_id in sector["handoffTargetSectorIds"]:
                add_route(
                    f"HO-{from_slug}-{target_sector_id.removeprefix('ACC-')}",
                    sector["id"],
                    target_sector_id)

    # 5. Project airport positions, original frequencies, terminal references
    #    and airport<->terminal<->ACC routes. These use the stable project
    #    airport record ID; no MSFS identifier is required for this layer.
    airport_positions = 0
    airport_output = []
    airport_frequencies = allocate_airport_frequencies(
        airports, airport_city_ids, city_by_id
    )

    for airport_id in sorted(airports):
        airport = airports[airport_id]
        city_id = airport_city_ids[airport_id]
        city = city_by_id[city_id]
        acc_sector_id = sector_by_city[city_id]
        prefix = f"POS-{airport_id}"

        clearance_id = f"{prefix}-DEL"
        ground_id = f"{prefix}-GND"
        apron_id = f"{prefix}-APRON"
        tower_id = f"{prefix}-TWR"
        departure_id = f"{prefix}-DEP"
        approach_id = f"{prefix}-APP"

        # Project seat policy: APRON is a logical role in every airport, merged
        # into the GND communication group. The six logical positions therefore
        # use five project-authored communication frequencies per airport.
        clearance_frequency = airport_frequencies[airport_id]["clearanceDelivery"]
        ground_frequency = airport_frequencies[airport_id]["ground"]
        tower_frequency = airport_frequencies[airport_id]["tower"]
        departure_frequency = airport_frequencies[airport_id]["departure"]
        approach_frequency = airport_frequencies[airport_id]["approach"]

        def position(
            position_id: str,
            display_suffix: str,
            frequency_khz: int,
            target_position_ids: list[str],
            combined_with_position_ids: list[str] | None = None,
        ) -> dict:
            nonlocal airport_positions
            airport_positions += 1
            value = {
                "id": position_id,
                "displayName": f"{airport['airportName']}{display_suffix}",
                "frequency": frequency_object(frequency_khz),
                "enabled": True,
                "handoffTargetPositionIds": target_position_ids,
            }
            if combined_with_position_ids:
                value["combinedWithPositionIds"] = combined_with_position_ids
            return value

        positions = {
            "clearanceDelivery": position(clearance_id, "放行", clearance_frequency, [apron_id]),
            "ground": position(ground_id, "地面", ground_frequency, [tower_id, apron_id], [apron_id]),
            "tower": position(tower_id, "塔台", tower_frequency, [departure_id, ground_id]),
            "departure": position(departure_id, "离场", departure_frequency, [acc_sector_id]),
            "approach": position(approach_id, "进近", approach_frequency, [tower_id]),
            "apron": position(apron_id, "机坪", ground_frequency, [ground_id], [ground_id]),
        }
        airport_output.append({
            "id": airport_id,
            "airportRecordId": airport_id,
            "name": airport["airportName"],
            "cityId": city_id,
            "positions": positions,
        })
        city["terminalPositionIds"].extend([departure_id, approach_id])

        suffix = airport_id.removeprefix("CN-APT-")
        add_route(f"HO-APT-{suffix}-DEL-APRON", clearance_id, apron_id)
        add_route(f"HO-APT-{suffix}-APRON-GND", apron_id, ground_id)
        add_route(f"HO-APT-{suffix}-GND-TWR", ground_id, tower_id)
        add_route(f"HO-APT-{suffix}-GND-APRON", ground_id, apron_id)
        add_route(f"HO-APT-{suffix}-TWR-DEP", tower_id, departure_id)
        add_route(f"HO-APT-{suffix}-TWR-GND", tower_id, ground_id)
        add_route(f"HO-APT-{suffix}-DEP-ACC", departure_id, acc_sector_id)
        add_route(f"HO-APT-{suffix}-ACC-APP", acc_sector_id, approach_id)
        add_route(f"HO-APT-{suffix}-APP-TWR", approach_id, tower_id)

    if airport_positions != 1620:
        raise SystemExit(f"expected 1620 airport positions, found {airport_positions}")
    if set(airport_city_ids) != {airport["id"] for airport in airport_output}:
        raise SystemExit("airport output does not cover the catalogue")
    if any(not city["terminalPositionIds"] for city in cities):
        raise SystemExit("every city/service-area must reference terminal positions")

    plan = {
        "schemaVersion": 2,
        "planId": "CN-SIM-FREQ-PLAN",
        "planVersion": PLAN_VERSION,
        "origin": "project-authored-fictional",
        "updatedAt": UPDATED_AT,
        "regions": regions,
        "cities": cities,
        "airports": airport_output,
        "handoffRoutes": [routes[key] for key in sorted(routes)],
        "airportCatalogId": "CN-MAINLAND-CIVIL-TRANSPORT-AIRPORTS",
        "coverageScope": {
            "territory": "中国大陆",
            "airportCategory": "民航运输机场",
            "baselineDate": "2025-12-31",
            "targetAirportCount": 270,
        },
    }

    with OUTPUT_PATH.open("w", encoding="utf-8", newline="\n") as handle:
        json.dump(plan, handle, ensure_ascii=False, indent=2)
        handle.write("\n")

    print(
        f"regions={len(regions)} cities={len(cities)} "
        f"sectors={sum(len(city['accSectors']) for city in cities)} "
        f"airports={len(airport_output)} airportPositions={airport_positions} "
        f"routes={len(plan['handoffRoutes'])}"
    )


if __name__ == "__main__":
    main()
