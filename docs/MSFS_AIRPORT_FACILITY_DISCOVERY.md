# AIRMAP-001 — MSFS 2024 airport facility discovery

Last updated: 2026-12-16

## Status

**Research result: verified against the official MSFS 2024 SDK documentation. Runtime compatibility: pending Windows SDK build and live-simulator test.**

This is a bounded discovery task, not the Stage 1 acceptance report. Do not mark AIRMAP-001 complete until the native bridge is compiled with the official SDK and exercised in MSFS 2024.

## 1. Supported API path

### World-wide airport facility enumeration

Use `SimConnect_RequestAllFacilities` with `SIMCONNECT_FACILITY_LIST_TYPE_AIRPORT`.

- Microsoft documents this API as returning the full facility list regardless of distance from the user aircraft.
- The response is delivered through `SIMCONNECT_RECV_AIRPORT_LIST` / `SIMCONNECT_RECV_FACILITIES_LIST` packets. A large result can span multiple packets; every packet must be processed and validated.
- The API was added in SimConnect SDK **1.4.1** (MSFS 2024 Sim Update 3). The local build script now checks for the function in the installed `SimConnect.h`.
- Do not substitute `SimConnect_RequestFacilitiesList_EX1` or `SimConnect_SubscribeToFacilities_EX1` for a world-wide scan: those operate on the reality-bubble facility cache.

Official references:
- [SimConnect_RequestAllFacilities](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_requestallfacilities/)
- [MSFS 2024 SDK release notes](https://docs.flightsimulator.com/msfs2024/flighting/introduction/sdk-release-notes/)
- [SimConnect API version summary](https://devsupport.flightsimulator.com/uploads/short-url/pYlJzwXiQtGlrMKWqkap7dsWjDC.pdf#page=2)

### Per-airport facility details

After a candidate ICAO/region key is identified, use:
1. `SimConnect_AddToFacilityDefinition` to declare the airport and child data fields.
2. `SimConnect_RequestFacilityData` (or the typed EX1 variant where required) for that airport.
3. Consume `SIMCONNECT_RECV_FACILITY_DATA` records until `SIMCONNECT_RECV_FACILITY_DATA_END`.

The official airport facility definition exposes:
- Airport name, ICAO, region, country and city/state labels.
- Airport reference point and tower coordinates.
- Runway counts and runway geometry (center, heading, length, width, runway ends and operational flags).
- Taxiway points, taxiway paths, taxiway names and parking stands.
- Jetway and VDGS associations where supplied by the facility data.

Official references:
- [SimConnect_AddToFacilityDefinition](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/)
- [SimConnect_RequestFacilityData](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/facilities/simconnect_requestfacilitydata/)
- [Airport XML properties](https://docs.flightsimulator.com/msfs2024/flighting/content-configuration/environment/airports-and-facilities/airport-xml-properties/)

The project bridge deliberately does **not** request the `FREQUENCY` facility child. MSFS airport radio-frequency fields must never populate the project's fictional frequency plan.

## 2. Facility data is not proof of a visible scenery package

A world-wide facility result proves that the simulator exposes an airport facility record. It does not, by itself, prove that:
- a specific default or third-party visual airport package is installed;
- all scenery objects are rendered in the current session;
- every taxiway, parking stand or jetway exists in the visual model;
- every geometry field is present or valid.

Therefore the mapping ledger must distinguish:
- `facilityFound`: the SimConnect world-wide facility list contains the airport;
- `geometryCapability`: the detailed facility request supplies each geometry group completely, partially, or not at all;
- `visualSceneVerified`: verified separately in a running MSFS session (default or identified third-party scene), never inferred from the facility row alone.

A complete facility response requires a matching facility-end event and all declared child-list counts to be received and validated. Partial responses must not be used to authorize taxi routing or runway-crossing instructions.

## 3. Existing repository bridge baseline

The repository already contains an application-side Windows x64 native bridge in `sdk/`:
- `--airport-inventory`: requests the world-wide airport facility list and validates multi-packet completeness.
- `--airport-facility <ICAO> [REGION]`: one-shot detailed facility query; pass the inventory region when the ICAO is not globally unique.
- The detail output includes airport name/region/city-state/country diagnostic strings and the supported runway/taxi/parking/jetway geometry groups.
- The detail definition excludes `FREQUENCY`.
- The official SDK files are not bundled. `sdk/build.ps1` requires the locally installed official MSFS 2024 SDK 1.4.1+ and an MSVC x64 environment.

The bridge preserves valid UTF-8 in fixed-width name64, cityState and country buffers as ASCII JSON Unicode escapes. Invalid sequences emit U+FFFD. Names containing '?' or U+FFFD must not be used as definitive matches. ICAO and region identifiers remain ASCII. The encoding of actual installed scenery still requires live validation.

## 4. 88 legacy airport-city associations

The current airport catalogue contains **88 verified airport-to-city association rows**, not 88 distinct city names. They collapse to **85 unique city/service-area labels**; Beijing, Chengdu and Shanghai each have two seed airport associations.

These are retained in `data/city-node-candidates.json`:
- 85 unique candidate labels;
- 88 links back to the existing candidate airport record IDs;
- no coordinates, frequencies, control-area boundaries or operational assignments;
- every entry is `candidate-only`.

This list is only a naming/planning seed. It does not turn the old real-world source research into an active requirement. The final airport-to-terminal assignments, city terminal topology, ACC sectors, boundaries, frequencies and handoffs will be independently designed by this project after MSFS facility matching. Do not continue external city or administrative-location research.

## 5. Current coverage and next validation

- Candidate airport records: 270.
- Verified MSFS facility identifiers: 0/270.
- Detailed geometry compatibility verified in a running MSFS session: 0/270.
- Visual scenery packages verified in a running MSFS session: 0/270.
- City/service-area candidate labels retained: 85, linked to 88 legacy airport-city rows.
- The portable packet tests validate completeness and malformed-packet handling only. They do not validate the native SimConnect ABI or a live simulator.

### Required Windows/MSFS validation

On a Windows x64 development machine:
1. Install MSFS 2024 SimConnect SDK 1.4.1 or later and Visual Studio 2022 x64 Native Tools.
2. Build using `sdk/build.ps1` (or `MSFS2024_SDK`).
3. Start MSFS 2024 and load into a session.
4. Run `out\\ChineseAiAtcBridge.exe --airport-inventory` and preserve the terminal result line. The result must be `complete`; a partial snapshot is not accepted.
5. Run `sdk\\scan-airports.ps1` from the repository root to scan the full inventory in resumable batches and produce the JSONL evidence plus a separate generated ledger.
6. Independently inspect at least one default airport and one installed third-party airport. Confirm actual runway/taxi/parking/jetway capabilities and separately note visual scene presence.

Only after these tests can AIRMAP-001 be considered accepted. AIRMAP-002 execution then uses the complete scan to match the 270 candidate records to actual simulator facility identifiers. Do not use external real-world airport data to fill missing matches.


## 6. Current repository verification

- Latest main commit: `b6fb3a3c81f14386636ca4b32f5a78173b0cc27b`.
- .NET CI run [#49662543285](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49662543285): Release build succeeded with 0 warnings/errors; 221 tests passed, 0 failed, 0 skipped.
- SDK portable CI run [#49662543383](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49662543383): wire helpers and airport inventory packet validation passed offline.
- These CI results do not compile the native bridge against the installed official SDK and do not constitute live MSFS compatibility evidence.
- The one-shot detail CLI accepts `--airport-facility <ICAO> [REGION]`; supply the region from the global inventory row when available to disambiguate repeated identifiers.

## 7. AIRMAP-002 — decision ledger and human-review workflow (implementation 0.2.0)

### Candidate decision rules
- The planner uses exact normalized airport-name equality only to produce a candidate. It never auto-accepts a candidate.
- The entire MSFS airport inventory and all detailed airport facility records must be complete, readable, and unique before any positive or negative name decision is produced.
- Duplicate inventory keys, duplicate facility-result keys, duplicate airport-root keys, repeated ICAO keys that cannot be disambiguated by the available region value, mismatched reported ICAO values, incomplete detail responses, or unreadable localized names block name-based decisions.
- no-exact-name-candidate means only that no exact normalized-name candidate was found in a complete readable scan. It does not mean the airport is absent from MSFS or that a similarly named/aliased facility does not exist.
- Ambiguous candidates are retained in candidateFacilities; the engine never chooses the first row or silently deduplicates repeated facilities.

### Ledger write and audit
- MsfsAirportMappingDecisionService.ApplyImport writes one decision for each of the 270 catalogue identities and recalculates all status totals.
- The raw JSONL input is SHA-256 hashed. That digest is stored with the mapping evidence and must be supplied back during human review; stale evidence cannot be approved.
- Facility review records reviewer ID, UTC timestamp, approve/reject decision, evidence digest, selected facility key, and facility snapshots.
- A simulator facility key uses ICAO plus region. If the simulator does not supply a region, the empty region is retained; repeated identical keys remain invalid. A facility key can be selected for only one airport identity. Duplicate selection is rejected by the service and ledger validator.
- Re-importing an identical source digest preserves the existing review. Re-importing changed evidence moves old facility/scene reviews into append-only history and resets the current verification state for re-review.

### Independent verification layers
- matchStatus describes the candidate/mapping workflow.
- facilityVerificationStatus is independently not-reviewed, verified, or rejected. Only an attributed human approval creates verified-match.
- sceneStatus and sceneReview independently describe the visual scenery package. A facility match never sets a scenery status. Visual verification requires a reviewer, UTC timestamp, evidence reference and SHA-256 digest; default/third-party visual-scene verification also requires an identified scenery package.
- Geometry capability is recorded from facility detail counts only; no runway/taxiway/parking/jetway geometry is fabricated.

### Current data status
The checked-in ledger remains an empty, 270-row template. It is migrated to schema 2 but contains no MSFS scan evidence: 0 verified facility identities, 0 human-reviewed matches and 0 visual-scene verifications. Native Windows SDK build and live MSFS 2024 validation remain pending.

### Hosted CI for implementation
- Main commit `06840cfbdd31393091615fc22acdaea42c47825b` — [Actions run 49680869948](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49680869948): Release build succeeded with 0 warnings and 0 errors; 250 tests passed, 0 failed, 0 skipped.
- This run validates the .NET core logic and importer tests only. It does not compile the native SimConnect bridge against the locally installed SDK and does not validate a live MSFS 2024 session.

## 8. AIRMAP-002 — batch scanner and mapping import tooling (source implementation)

The repository now contains the following Windows-side workflow:

- sdk/bridge.cpp --airport-facility-batch <manifest> reuses one SimConnect connection for sequential airport detail requests. Each request has its own request ID and 15-second deadline; repeated ICAO values in different regions are kept distinct.
- sdk/scan-airports.ps1 obtains a world-wide inventory snapshot, creates ICAO+Region batches, captures JSONL output, writes per-batch checkpoint fragments, supports -Resume and -Reset, and retries incomplete batches without merging partial attempts into the same fragment.
- tools/ChineseAiAtc.AirportMapping imports the JSONL through the existing .NET Core importer and decision service, validates the resulting schema-v2 ledger, and writes a separate generated ledger. The checked-in baseline ledger is not overwritten.
- If the inventory row has an empty region but a unique detail root/result supplies one, the importer reconciles it only when the ICAO is unique across inventory, detail roots and result records. Ambiguous cases remain unresolved.
- The tool never imports real-world frequencies, never invents facility geometry, and never labels a no-match result from incomplete evidence.

### Windows execution

From an x64 Native Tools PowerShell with MSFS 2024 running:

~~~powershell
.\sdk\build.ps1 -SdkRoot 'C:\MSFS 2024 SDK'
.\sdk\scan-airports.ps1
~~~

Resume a saved snapshot with scan-airports.ps1 -Resume; discard it and acquire a new inventory with -Reset. The generated scan and ledger default to sdk\out\. The scanner's .work directory is retained as the recovery checkpoint.

### Acceptance boundary

The scanner and importer source are implemented, but this does not complete AIRMAP-001, AIRMAP-002 or Stage 1. The following remain unverified until a Windows/MSFS environment is available:

1. Native bridge compilation against the user's locally installed official MSFS 2024 SDK.
2. The world-wide inventory returning a complete packet set.
3. Sequential batch requests against real airport facilities, including a default airport and an installed third-party airport.
4. A complete JSONL import and 270-row ledger report based on that live scan.

The canonical mapping ledger remains 0/270 verified until evidence and human review are supplied.



### Hosted CI for scanner/import source

- .NET build/test run [#49685118680](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49685118680): Release builds succeeded with 0 warnings and 0 errors; 251 tests passed, 0 failed, 0 skipped.
- SDK portable run [#49685118343](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49685118343): wire protocol, airport inventory/manifest parser, radio protocol and PowerShell scanner syntax checks passed.
- These checks do not compile the Windows-only bridge.cpp against the installed official SDK and do not constitute a live MSFS 2024 scan.

- Latest .NET CI run [#49685619161](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49685619161) also exercised the import CLI end-to-end with a synthetic one-airport fixture: the CLI created a valid schema-v2 generated ledger with one review-required suggestion, initialized a missing baseline in memory, and did not create/overwrite the baseline file. All 251 Core tests passed with 0 build warnings/errors.

## 9. AIRMAP-002 automatic identity verification and AIRMAP-004 coverage report source

The .NET mapping planner now supports strict automatic verification. It does not auto-accept an exact name by itself.

Automatic acceptance requires:
- A complete global inventory and complete one-to-one facility results for every ICAO+Region key.
- Readable, valid facility records and coordinates.
- One exact normalized airport-name match in both the catalogue and the complete MSFS facility scan.
- A recognized China value in the separate MSFS `COUNTRY` field, plus a valid two-letter ICAO `REGION` code matching the first two letters of a standard four-letter airport ICAO ident and consistent across the global inventory, airport root and facility result. `REGION` is not a country code.
- An exact ICAO match whenever the catalogue optional SimulatorAirportIdent is populated.
- No duplicate selected facility key across catalogue airports.

Unknown country values or missing/invalid ICAO region values remain review-required suggestions. Known foreign-country conflicts, explicit catalogue-ICAO conflicts and multiple candidates are retained as ambiguous evidence. Incomplete scans remain pending; no-exact-name-candidate still does not prove that an airport is absent.

The ledger stores the raw scan SHA-256 and a per-airport evidence digest covering the scan digest, catalogue identity fields and automatic-rule version. Automatic checks are auditable and revalidated against the catalogue when a ledger is loaded. An automatic match can still be overridden through the existing attributed review API; changed evidence archives the prior review and recomputes the decision.

The new airport-mapping report CLI writes Markdown and JSON coverage outputs. sdk/scan-airports.ps1 now generates both reports under sdk/out/. The report separates facility identity from visual-scene verification and counts geometry only for verified facility identities.

Implementation and CI do not constitute a native Windows SDK build or a live MSFS scan. The checked-in canonical ledger remains 0/270 verified until real simulator evidence is imported.

### CI verification for the automatic-mapping/report implementation

- .NET run [#49696628471](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49696628471): Release builds 0 warnings/0 errors; import CLI, strict automatic verification CLI and Markdown/JSON report smoke tests passed; 265 Core tests passed, 0 failed, 0 skipped.
- SDK portable run [#49696628468](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49696628468): wire, airport inventory, radio protocol and PowerShell scanner syntax checks passed.
- These are hosted source/portable tests only. Native Windows SDK compilation and a live MSFS 2024 scan remain unverified.

### Canonical baseline coverage artifact

The report command was run against data/airport-catalog.json and data/msfs-airport-mapping.json in CI run [#49696911466](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49696911466). It confirmed 270 catalogue airports, 0 verified facility identities, 270 pending and 0 visually verified scenes. Markdown and JSON were uploaded as the nationwide-airport-coverage-baseline artifact. This is the repository baseline, not a live simulator scan.



### SimConnect Region semantics correction — 2026-12-16

The airport `REGION` value is an ICAO region identifier, not a country code. Country is a separate `COUNTRY` airport field. Automatic identity rule v2 therefore checks China in `COUNTRY` and validates `REGION` as a two-letter ICAO region code matching the first two letters of a standard four-letter airport ICAO ident and consistent across inventory/root/result keys. It does not require `REGION=CN`.

Microsoft references: [airport facility structure](https://docs.flightsimulator.com/msfs2024/retail/programming-apis/simconnect/api-reference/structures-and-enumerations/simconnect_data_facility_airport/), [AIRPORT REGION and COUNTRY members](https://docs.flightsimulator.com/msfs2024/flighting/programming-apis/simconnect/api-reference/facilities/simconnect_addtofacilitydefinition/).


## 10. Local scenery-package inventory (AIRMAP-003)

A companion read-only PowerShell scanner now inventories MSFS 2024 package roots from UserCfg.opt and InstalledPackagesPath. It checks Community, Community2024, Official, Official2020, Official2024 and StreamedPackages, reads package manifest/layout metadata, and extracts airport ICAO candidates from the official airport package naming convention and AirportServices/<ICAO> paths.

Outputs: sdk/out/msfs-scenery-package-inventory.json and sdk/out/msfs-scenery-package-inventory.md. The nationwide scan script invokes it automatically after the facility scan.

This is package-folder evidence only. It cannot prove VFS mount state, active package precedence or visible scenery. MountState remains unknown and SceneVerificationStatus remains not-verified; do not mark a scene verified from this inventory alone.

Microsoft references: [VFS package roots and UserCfg.opt](https://docs.flightsimulator.com/msfs2024/retail/devmode/menus/tools_info/virtual-file-system/virtual-file-system-information/), [manifest/layout package structure](https://docs.flightsimulator.com/msfs2024/flighting/introduction/using-the-sdk/), [Package Order Hints](https://docs.flightsimulator.com/msfs2024/flighting/sdk-tools/package-tool/package-tool-xml-properties/), [airport package naming](https://docs.flightsimulator.com/msfs2024/flighting/devmode/editors/project-editor/the-project-editor/), [AirportServices ICAO folders](https://docs.flightsimulator.com/msfs2024/flighting/content-configuration/environment/living-world/airport-services/airport-services/).


### Package inventory CI result
The package inventory script and its fixture test passed SDK portable CI run [#49700837211](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49700837211). This is a synthetic package-directory fixture test, not a scan of the user's installed simulator.


### One-command Windows scan startup
The nationwide scanner now attempts to build the native bridge automatically when the executable is missing, using the local official SDK and MSVC x64 environment. Run from Visual Studio 2022 x64 Native Tools PowerShell with `pwsh -File sdk/scan-airports.ps1 -SdkRoot <installed-sdk-root>`. Use `-Resume` for the saved checkpoint and `-Reset` only when intentionally discarding it. `-NoAutoBuild` disables the build attempt.


### Package-type classification refinement — 2026-12-16
- The local package inventory now distinguishes GENERIC_AIRPORT and BESPOKE_AIRPORT core airport data, CUSTOM_AIRPORT_LIFE airport-service packages, third-party airport packages/patches, GENERIC_SCENERY core generic scenery, third-party local/world scenery and scenery patches.
- Exact-commit SDK portable CI [#49704331196](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704331196) passed the PowerShell parser and fixture test for Community2024 airport package, Official2024 generic airport data, CUSTOM_AIRPORT_LIFE and regional scenery classification.
- Exact-commit .NET CI [#49704331227](https://github.com/lzsg158/Chinese-AI-ATC-Pro/actions/runs/49704331227) passed both Release builds with 0 warnings/errors and 269/269 Core tests.
- This remains package inventory code/fixture verification; it is not a scan of the user's installed packages or proof of VFS mount/visible scenery.
