using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

public sealed record SimBriefAirportMatch(string? Icao, string? AirportRecordId, string Message)
{
    public bool IsMatched => AirportRecordId is not null;
}

public sealed record SimBriefAirportMatches(
    SimBriefAirportMatch Origin, SimBriefAirportMatch Destination, SimBriefAirportMatch Alternate)
{
    public bool HasRequiredMatches => Origin.IsMatched && Destination.IsMatched;
}

/// <summary>R06.01/03: convert filed ICAO identifiers into project identity keys
/// only via validated, reviewed MSFS mapping. Candidate catalogue names and
/// unchecked simulator identifiers are not substitutes for mapping evidence.
/// This is identity matching, not scenery/runtime availability or clearance.</summary>
public static class SimBriefAirportMatcher
{
    public static SimBriefAirportMatches Match(SimBriefPlanResult plan,
        AirportCatalog? catalog, MsfsAirportMappingLedger? ledger)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var valid = plan.IsAccepted && catalog is not null && ledger is not null
            && new AirportCatalogValidator().Validate(catalog).IsValid
            && MsfsAirportMappingLedgerValidator.Validate(ledger, catalog).Count == 0;
        SimBriefAirportMatch Find(string? icao)
        {
            if (string.IsNullOrWhiteSpace(icao)) return new(icao, null, "未提供机场。");
            if (!valid) return new(icao, null, "机场目录或映射账本不可用。");
            var hits = ledger!.AirportMappings.Where(e =>
                e.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                && e.FacilityVerificationStatus == MsfsAirportFacilityVerificationStatuses.Verified
                && e.Facility is { } facility
                && string.Equals(facility.Icao, icao, StringComparison.OrdinalIgnoreCase)).ToArray();
            return hits.Length == 1
                ? new(icao, hits[0].AirportRecordId, "已匹配审核通过的模拟器机场身份；当前地景可用性待核对。")
                : new(icao, null, hits.Length == 0
                    ? "尚无已审核的 MSFS 机场匹配，不猜测。"
                    : "多个设施使用此机场标识，归属不唯一。");
        }
        return new(Find(plan.OriginIcao), Find(plan.DestinationIcao), Find(plan.AlternateIcao));
    }
}
