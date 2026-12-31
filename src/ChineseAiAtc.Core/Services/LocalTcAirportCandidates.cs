// SPDX-License-Identifier: AGPL-3.0-or-later
// Port of LocalTC (duckiest428 and contributors), 217479b62e18241f15a4b31107f39654c029a858:
// src/localtc/sim_bridge/facilities.py (plausible_ident), simconnect_source.py (_on_airport_list).
// Adapted 2026-12-31 for Chinese AI ATC Pro's typed facilities and project scope.
namespace ChineseAiAtc.Core.Services;

internal static class LocalTcAirportCandidates
{
    // LocalTC rejects simulator pseudo-identifiers before requesting details.
    internal static bool PlausibleIdent(string? ident) => ident is { Length: >= 3 and <= 5 }
        && ident.All(ch => ch is >= 'A' and <= 'Z' or >= '0' and <= '9');

    internal static IEnumerable<(Pc01BridgeFacility Facility, double Distance)> ByDistance(
        IEnumerable<Pc01BridgeFacility> candidates, double latitude, double longitude, double radiusNm) =>
        candidates.Where(a => PlausibleIdent(a.Ident) && double.IsFinite(a.Latitude)
                && double.IsFinite(a.Longitude) && a.Latitude is >= -90 and <= 90
                && a.Longitude is >= -180 and <= 180)
            .Select(a => (Facility: a, Distance: Pc01DynamicAirportIdentification.DistanceNm(
                latitude, longitude, a.Latitude, a.Longitude)))
            .Where(a => a.Distance <= radiusNm)
            .OrderBy(a => a.Distance);
}
