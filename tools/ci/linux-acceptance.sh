#!/usr/bin/env bash
# Linux acceptance used by GitHub Actions; mirrors the existing CircleCI Linux jobs.
# Generated from .circleci/config.yml; keep step names and commands aligned.
set -euo pipefail

for tool in python3 jq g++ node dotnet; do
  if ! command -v "$tool" >/dev/null 2>&1; then
    echo "Missing required tool: $tool" >&2
    exit 1
  fi
done

echo "### linux-dotnet"
echo "--- Check read-only Bridge runtime report review"
python3 tests/test_review_bridge_report.py -v

echo "--- Build .NET applications"
dotnet build src/ChineseAiAtc.Demo/ChineseAiAtc.Demo.csproj --configuration Release
dotnet build tools/ChineseAiAtc.AirportMapping/ChineseAiAtc.AirportMapping.csproj --configuration Release

echo "--- Smoke-test read-only Bridge monitor CLI"
set -euo pipefail
dotnet run --project src/ChineseAiAtc.Demo/ChineseAiAtc.Demo.csproj --configuration Release --no-build -- bridge-monitor --help | grep -q 'bridge-monitor'

echo "--- Exercise airport mapping import, review and reporting"
set -euo pipefail
tool=tools/ChineseAiAtc.AirportMapping/ChineseAiAtc.AirportMapping.csproj
dotnet run --project "$tool" --configuration Release --no-build -- apply --scan tests/fixtures/msfs-airport-scan.jsonl --catalog tests/fixtures/airport-catalog.json --ledger /tmp/atc-empty-baseline.json --output /tmp/atc-generated-ledger.json
test -s /tmp/atc-generated-ledger.json
test ! -e /tmp/atc-empty-baseline.json
jq -e '.suggestedMatchCount == 1 and .airportMappings[0].matchStatus == "suggested-needs-review"' /tmp/atc-generated-ledger.json
dotnet run --project "$tool" --configuration Release --no-build -- report --catalog tests/fixtures/airport-catalog.json --ledger /tmp/atc-generated-ledger.json --output /tmp/atc-coverage-report.md --json-output /tmp/atc-coverage-report.json
test -s /tmp/atc-coverage-report.md
test -s /tmp/atc-coverage-report.json
grep -q "全国机场覆盖报告" /tmp/atc-coverage-report.md
jq -e '.catalogueAirportCount == 1 and .suggestedCount == 1 and .facilityVerifiedCount == 0' /tmp/atc-coverage-report.json
dotnet run --project "$tool" --configuration Release --no-build -- review-facility --catalog tests/fixtures/airport-catalog.json --ledger /tmp/atc-generated-ledger.json --output /tmp/atc-reviewed-facility.json --airport-id CN-APT-0001 --decision approved --reviewer ci-test
jq -e '.airportMappings[0].matchStatus == "verified-match" and .airportMappings[0].evidence.humanReviewed == true and .airportMappings[0].evidence.autoVerified == false' /tmp/atc-reviewed-facility.json
dotnet run --project "$tool" --configuration Release --no-build -- review-scene --catalog tests/fixtures/airport-catalog.json --ledger /tmp/atc-reviewed-facility.json --output /tmp/atc-reviewed-scene.json --airport-id CN-APT-0001 --status third-party-scenery-verified --reviewer ci-test --evidence-file tests/fixtures/msfs-scenery-package-inventory.json --scenery-package-id ci-test-airport-package --note ci-smoke
jq -e '.airportMappings[0].sceneStatus == "third-party-scenery-verified" and .airportMappings[0].sceneReview.sceneryPackageId == "ci-test-airport-package" and (.airportMappings[0].sceneReview.evidenceSha256 | length) == 64' /tmp/atc-reviewed-scene.json

echo "--- Exercise no-exact-name and automatic identity checks"
set -euo pipefail
tool=tools/ChineseAiAtc.AirportMapping/ChineseAiAtc.AirportMapping.csproj
dotnet run --project "$tool" --configuration Release --no-build -- apply --scan tests/fixtures/msfs-airport-no-exact-name-scan.jsonl --catalog tests/fixtures/airport-catalog.json --ledger /tmp/atc-no-exact-empty-baseline.json --output /tmp/atc-no-exact-generated-ledger.json
jq -e '.airportMappings[0].matchStatus == "no-exact-name-candidate"' /tmp/atc-no-exact-generated-ledger.json
dotnet run --project "$tool" --configuration Release --no-build -- search-facilities --scan tests/fixtures/msfs-airport-no-exact-name-scan.jsonl --query Beijing
dotnet run --project "$tool" --configuration Release --no-build -- review-facility --catalog tests/fixtures/airport-catalog.json --ledger /tmp/atc-no-exact-generated-ledger.json --output /tmp/atc-no-exact-reviewed-ledger.json --airport-id CN-APT-0001 --decision approved --reviewer ci-test --scan tests/fixtures/msfs-airport-no-exact-name-scan.jsonl --selected-facility-key 'ZBAA|ZB' --note manual-name-translation-review
jq -e '.airportMappings[0].matchStatus == "verified-match" and .airportMappings[0].facility.icao == "ZBAA" and .airportMappings[0].evidence.humanReviewed == true' /tmp/atc-no-exact-reviewed-ledger.json
dotnet run --project "$tool" --configuration Release --no-build -- apply --scan tests/fixtures/msfs-airport-auto-scan.jsonl --catalog tests/fixtures/airport-catalog.json --ledger /tmp/atc-auto-empty-baseline.json --output /tmp/atc-auto-generated-ledger.json
jq -e '.airportMappings[0].matchStatus == "verified-match" and .airportMappings[0].facilityVerificationStatus == "verified" and .airportMappings[0].evidence.autoVerified == true and (.airportMappings[0].evidence.sourceScanSha256 | length) == 64' /tmp/atc-auto-generated-ledger.json

echo "--- Exercise exact route coverage and release gate"
set -euo pipefail
demo() { dotnet run --project src/ChineseAiAtc.Demo/ChineseAiAtc.Demo.csproj --configuration Release --no-build -- "$@"; }
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
printf '%s\n' '{"originAirportId":"AP-A","destinationAirportId":"AP-B","navigationVersion":"SIM-NAV-1","departurePositionId":"DEP-A","approachPositionId":"APP-B","legs":[{"fromFixId":"A","toFixId":"N1"},{"fromFixId":"N1","toFixId":"N2"},{"fromFixId":"N2","toFixId":"B"}]}' > "$tmp/route.json"
key=$(demo route-key "$tmp/route.json" | jq -er '.routeKey | select(length > 0)')
jq -n --slurpfile route "$tmp/route.json" --arg key "$key" '{
  route:$route[0],coverageVersion:"C1",frequencyVersion:"F1",
  definitions:[{routeKey:$key,coverageVersion:"C1",frequencyVersion:"F1",
  assignments:[{legIndex:0,positionId:"ACC-A",frequencyId:"FX-A"},{legIndex:1,positionId:"ACC-N",frequencyId:"FX-N"},{legIndex:2,positionId:"ACC-B",frequencyId:"FX-B"}]}],
  frequencies:[{frequencyId:"FX-A",positionId:"ACC-A",origin:"project-authored-fictional"},{frequencyId:"FX-N",positionId:"ACC-N",origin:"project-authored-fictional"},{frequencyId:"FX-B",positionId:"ACC-B",origin:"project-authored-fictional"}],
  edges:[{fromPositionId:"DEP-A",toPositionId:"ACC-A"},{fromPositionId:"ACC-A",toPositionId:"ACC-N"},{fromPositionId:"ACC-N",toPositionId:"ACC-B"},{fromPositionId:"ACC-B",toPositionId:"APP-B"}]
}' > "$tmp/complete.json"
demo route-check "$tmp/complete.json" > "$tmp/ready.json"
jq -e '.isReady and ([.assignments[].positionId] == ["ACC-A","ACC-N","ACC-B"])' "$tmp/ready.json"
jq 'del(.definitions[0].assignments[1])' "$tmp/complete.json" > "$tmp/gap.json"
code=0
demo route-check "$tmp/gap.json" > "$tmp/blocked.json" || code=$?
test "$code" = 2
jq -e '(.isReady | not) and (.assignments | length == 0) and (.diagnostics | length > 0)' "$tmp/blocked.json"
printf '%s\n' '{"route":null,"route":null}' > "$tmp/duplicate.json"
code=0
demo route-check "$tmp/duplicate.json" > "$tmp/bad.json" || code=$?
test "$code" = 65
test ! -s "$tmp/bad.json"
jq '{schemaVersion:1,coverageVersion,frequencyVersion,definitions,frequencies,edges}' "$tmp/complete.json" > "$tmp/reviewed.json"
pin=$(sha256sum "$tmp/reviewed.json" | cut -d' ' -f1)
demo route-release-test "$tmp/route.json" "$tmp/reviewed.json" "$pin" > "$tmp/release.json"
jq -e '.mode == "offline-release-test" and .accepted and (.active.assignments | length == 3)' "$tmp/release.json"
jq '.navigationVersion = "SIM-NAV-UNLISTED"' "$tmp/route.json" > "$tmp/unlisted.json"
code=0
demo route-release-test "$tmp/unlisted.json" "$tmp/reviewed.json" "$pin" > "$tmp/unlisted-result.json" || code=$?
test "$code" = 2
jq -e '(.accepted | not) and (.active == null) and (.diagnostics | length > 0)' "$tmp/unlisted-result.json"
cp "$tmp/reviewed.json" "$tmp/tampered.json"
printf '\n' >> "$tmp/tampered.json"
code=0
demo route-release-test "$tmp/route.json" "$tmp/tampered.json" "$pin" > "$tmp/tampered-result.json" || code=$?
test "$code" = 2
jq -e '(.accepted | not) and (.active == null) and (.diagnostics | length > 0)' "$tmp/tampered-result.json"
jq 'del(.definitions[0].assignments[1])' "$tmp/reviewed.json" > "$tmp/incomplete.json"
incomplete_pin=$(sha256sum "$tmp/incomplete.json" | cut -d' ' -f1)
code=0
demo route-release-test "$tmp/route.json" "$tmp/incomplete.json" "$incomplete_pin" > "$tmp/incomplete-result.json" || code=$?
test "$code" = 2
jq -e '(.accepted | not) and (.active == null) and (.diagnostics | length > 0)' "$tmp/incomplete-result.json"

echo "--- Exercise manual flight plan input"
set -euo pipefail
demo() { dotnet run --project src/ChineseAiAtc.Demo/ChineseAiAtc.Demo.csproj --configuration Release --no-build -- "$@"; }
demo route-manual CN-APT-0046 CN-APT-0089 SIM-NAV-1 A via:V1 B A | jq -e '.source == "manual" and (.isResolved | not) and .waypoints[1].via == "V1" and .waypoints[2].occurrence == 2'
result="$(mktemp)"
trap 'rm -f "$result"' EXIT
code=0
demo route-manual CN-APT-0046 CN-APT-0089 SIM-NAV-1 A A > "$result" || code=$?
test "$code" = 65
test ! -s "$result"
printf 'confirm\n' | demo route-manual CN-APT-0046 CN-APT-0089 SIM-NAV-1 A B --review CN-APT-0046 CN-APT-0089 SIM-NAV-1 A via:V1 C | jq -se 'length == 2 and .[0].stage == "review" and .[0].waypointChanges[0].before.label == "B" and .[0].waypointChanges[0].after.via == "V1" and .[1].stage == "result" and .[1].committed and .[1].revision == 2 and (.[1].draft.isResolved | not) and .[1].draft.waypoints[1].label == "C"'
demo route-manual CN-APT-0046 CN-APT-0089 SIM-NAV-1 A B --review CN-APT-0046 CN-APT-0089 SIM-NAV-1 A via:V1 C </dev/null | jq -se 'length == 2 and (.[1].committed | not) and .[1].reason == "cancelled" and .[1].revision == 1 and .[1].draft.waypoints[1].label == "B"'
printf 'confirm\n' | demo route-manual CN-APT-0046 CN-APT-0089 SIM-NAV-1 A B --review CN-APT-0046 CN-APT-0089 SIM-NAV-1 A B | jq -se 'length == 2 and (.[1].committed | not) and .[1].reason == "unchanged" and .[1].revision == 1'

echo "--- Verify canonical 270-airport catalogue and route pilot"
set -euo pipefail
dotnet run --project tools/ChineseAiAtc.AirportMapping/ChineseAiAtc.AirportMapping.csproj --configuration Release --no-build -- report --catalog data/airport-catalog.json --ledger data/msfs-airport-mapping.json --output /tmp/atc-canonical-coverage-report.md --json-output /tmp/atc-canonical-coverage-report.json
jq -e --slurpfile ledger data/msfs-airport-mapping.json '
  ($ledger[0].airportMappings) as $rows
  | .catalogueAirportCount == 270
    and .ledgerAirportCount == ($rows | length)
    and .ledgerAirportCount == .catalogueAirportCount
    and .facilityVerifiedCount == ([$rows[] | select(.matchStatus == "verified-match" and .facilityVerificationStatus == "verified" and .facility != null)] | length)
    and .pendingCount == ([$rows[] | select(.matchStatus == "pending-msfs-data" or .matchStatus == "pending-incomplete-facility-scan" or .matchStatus == "pending-unreadable-facility-names")] | length)
    and ((.geometry.aprons | [.recordsPresent, .partial, .noRecords, .unknown] | add) == .facilityVerifiedCount)
' /tmp/atc-canonical-coverage-report.json
python3 tools/verify_sim_route_pilot.py
mkdir -p artifacts/nationwide-airport-coverage
cp /tmp/atc-canonical-coverage-report.md artifacts/nationwide-airport-coverage/
cp /tmp/atc-canonical-coverage-report.json artifacts/nationwide-airport-coverage/

echo "--- Run full Core unit test suite"
dotnet test tests/ChineseAiAtc.Core.Tests/ChineseAiAtc.Core.Tests.csproj --configuration Release

echo "--- Run Host workspace unit tests"
dotnet test tests/ChineseAiAtc.Host.Core.Tests/ChineseAiAtc.Host.Core.Tests.csproj --configuration Release

echo "### linux-sdk"
echo "--- Test Coherent METAR panel transport"
node --test panel/coherent-metar-result-adapter.test.mjs panel/coherent-terrain-profile-adapter.test.mjs panel/efb-terrain-lifecycle.test.mjs panel/build-efb-terrain.test.mjs

echo "--- Test live airport recovery and blocked output"
g++ -std=c++20 -pthread -Wall -Wextra -Werror -pedantic -fsanitize=undefined -fno-sanitize-recover=all sdk/live_facility_test.cpp -o /tmp/atc-live-facility-test
timeout 30s /tmp/atc-live-facility-test

echo "--- Compile and test portable SDK protocols"
set -euo pipefail
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/navigation_query_test.cpp -o /tmp/atc-navigation-query-test
/tmp/atc-navigation-query-test
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/wire_test.cpp -o /tmp/atc-wire-test
/tmp/atc-wire-test
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/inventory_test.cpp -o /tmp/atc-inventory-test
/tmp/atc-inventory-test
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/radio_protocol_test.cpp -o /tmp/atc-radio-test
/tmp/atc-radio-test
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/pushback_protocol_test.cpp -o /tmp/atc-pushback-test
/tmp/atc-pushback-test
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/weather_test.cpp -o /tmp/atc-weather-test
/tmp/atc-weather-test
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/aircraft_controls_test.cpp -o /tmp/atc-aircraft-controls-test
/tmp/atc-aircraft-controls-test
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/traffic_test.cpp -o /tmp/atc-traffic-test
/tmp/atc-traffic-test
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/coherent_metar_test.cpp -o /tmp/atc-coherent-metar-test
/tmp/atc-coherent-metar-test
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/terrain_query_test.cpp -o /tmp/atc-terrain-query-test
/tmp/atc-terrain-query-test
g++ -std=c++20 -Wall -Wextra -Werror -pedantic -fsanitize=undefined sdk/simconnect_loader_test.cpp -o /tmp/atc-simconnect-loader-test
/tmp/atc-simconnect-loader-test

