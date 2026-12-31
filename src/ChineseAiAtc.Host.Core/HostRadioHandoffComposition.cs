using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public sealed record HostRadioHandoffProduction(
    HostRadioHandoffWorkspace Workspace,
    LiveBridgeRadioControllerV2 Controller,
    HostBridgeHandoffControlSource ControlSource,
    HostRadioHandoffRouteSource RouteSource,
    HostControllerAvailabilityAuthority Availability,
    string Message);

/// <summary>
/// Explicit production composition for V2 radio handoffs. It never creates a
/// default runtime or fake authority; callers must pass a real Bridge transport
/// or a live Bridge child host. Missing data returns false and leaves the
/// existing fail-closed HostRadioHandoffWorkspace path untouched.
/// </summary>
public static class HostRadioHandoffComposition
{
    public static bool TryCreate(HostSessionWorkspace sessions, string dataDirectory,
        IBridgeRadioV2Transport transport, TimeProvider? clock,
        out HostRadioHandoffProduction? production, out string message) =>
        TryCreate(sessions, dataDirectory, transport, clock, null, out production, out message);

    public static bool TryCreate(HostSessionWorkspace sessions, string dataDirectory,
        IBridgeRadioV2Transport transport, TimeProvider? clock, string? userLedgerPath,
        out HostRadioHandoffProduction? production, out string message,
        HostLivePlanAirportIdentity? liveAirportIdentity = null)
    {
        production = null;
        try
        {
            ArgumentNullException.ThrowIfNull(sessions);
            ArgumentNullException.ThrowIfNull(transport);
            if (string.IsNullOrWhiteSpace(dataDirectory))
                throw new ArgumentException("Data directory is required.", nameof(dataDirectory));
            string Read(string name) => File.ReadAllText(Path.Combine(dataDirectory, name));
            var catalog = AirportCatalogJson.Deserialize(Read("airport-catalog.json"));
            var frequency = FrequencyPlanJson.Deserialize(Read("frequency-plan.json"));
            var airspace = RealAtcAirspaceJson.Deserialize(Read("real-atc-airspace.json"));
            if (!new AirportCatalogValidator().Validate(catalog).IsValid
                || !new FrequencyPlanValidator().Validate(frequency).IsValid
                || !RealAtcAirspaceValidator.Validate(airspace, frequency).IsValid)
                throw new InvalidDataException("机场/映射/频率/空域数据无效。");

            IReadOnlyDictionary<string, string> mapping = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (liveAirportIdentity is null)
            {
                var ledger = MsfsAirportMappingLedgerJson.Deserialize(Read("msfs-airport-mapping.json"));
                if (MsfsAirportMappingLedgerValidator.Validate(ledger, catalog).Count != 0)
                    throw new InvalidDataException("机场映射无效。");
                var active = HostAirportMappingLedgerStore.LoadActive(catalog, ledger, out _, userLedgerPath);
                if (MsfsAirportMappingLedgerValidator.Validate(active, catalog).Count != 0)
                    throw new InvalidDataException("当前映射无效。");
                mapping = active.AirportMappings
                    .Where(entry => entry.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                        && entry.FacilityVerificationStatus == MsfsAirportFacilityVerificationStatuses.Verified
                        && entry.Facility is not null)
                    .GroupBy(entry => entry.Facility!.Icao, StringComparer.OrdinalIgnoreCase)
                    .Where(group => group.Count() == 1)
                    .ToDictionary(group => group.Key, group => group.Single().AirportRecordId,
                        StringComparer.OrdinalIgnoreCase);
            }
            var time = clock ?? TimeProvider.System;
            var control = new HostBridgeHandoffControlSource(transport);
            Func<HostHandoffControl?> controlRead = () => control.Read();
            var controller = new LiveBridgeRadioControllerV2(transport, controlRead, time);
            var availability = new HostControllerAvailabilityAuthority(airspace, frequency, controlRead, time);
            var routeSource = new HostRadioHandoffRouteSource(sessions, catalog, mapping, airspace,
                frequency, availability, () => transport.LatestTelemetry, controlRead, time, liveAirportIdentity);
            var workspace = new HostRadioHandoffWorkspace(sessions, dataDirectory, controller,
                controlRead, routeSource.Observe, availability.Observe, time, mapping, liveAirportIdentity);
            routeSource.AttachWorkspace(workspace);
            production = new(workspace, controller, control, routeSource, availability,
                "已显式组合真实 Bridge V2 电台控制器；未连接或数据不完整时保持不可用。");
            message = production.Message;
            return true;
        }
        catch (Exception error)
        {
            message = $"真实 Bridge V2 移交组合不可用：{error.Message}";
            return false;
        }
    }

    public static bool TryCreateFromLiveBridge(HostSessionWorkspace sessions, string dataDirectory,
        Func<LiveAirportBridgeHost?> host, TimeProvider? clock,
        out HostRadioHandoffProduction? production, out string message) =>
        TryCreateFromLiveBridge(sessions, dataDirectory, host, clock, null,
            out production, out message);

    public static bool TryCreateFromLiveBridge(HostSessionWorkspace sessions, string dataDirectory,
        Func<LiveAirportBridgeHost?> host, TimeProvider? clock, string? userLedgerPath,
        out HostRadioHandoffProduction? production, out string message,
        HostLivePlanAirportIdentity? liveAirportIdentity = null)
    {
        if (host is null)
        {
            production = null;
            message = "真实 Bridge V2 移交组合不可用：缺少桥会话来源。";
            return false;
        }
        return TryCreate(sessions, dataDirectory, new LiveBridgeRadioV2Transport(host),
            clock, userLedgerPath, out production, out message, liveAirportIdentity);
    }
}
