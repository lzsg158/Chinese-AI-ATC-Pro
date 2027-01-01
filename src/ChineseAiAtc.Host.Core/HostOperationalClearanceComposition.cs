using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Production composition. No implicit or simulated evidence is supplied.</summary>
public static class HostOperationalClearanceComposition
{
    public static bool Attach(HostSessionWorkspace workspace,
        HostOperationalClearanceHostSource source, HostOperationalClearancePolicy policy,
        Func<DateTimeOffset>? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(policy);
        if (!source.BelongsTo(workspace) || !policy.IsValid)
            return false;
        var runtime = HostOperationalClearanceRuntimeFactory.Create(source, policy,
            new DeterministicAtcPhraseologyClearanceAuthority(utcNow), utcNow);
        return runtime is not null && workspace.AttachClearanceRuntime(runtime);
    }

    public static bool TryAttachFromData(HostSessionWorkspace workspace, string dataDirectory,
        out string message,
        Func<HostCurrentAirportObservation?>? currentAirport = null,
        Func<BridgeTelemetryObservation?>? telemetry = null,
        Func<BridgeTrafficObservation?>? traffic = null,
        Func<BridgeWeatherObservation?>? weather = null,
        Func<BridgeMetarObservation?>? metar = null,
        Func<BridgeRadioTelemetry?>? radio = null,
        Func<HostClearanceSessionSnapshot, bool>? sessionAllowed = null,
        string? userLedgerPath = null,
        Func<string, HostDescentClearanceObservation?>? descentClearance = null,
        string? trustedDescentSource = null,
        TrafficSeparationPolicy? descentTrafficPolicy = null,
        HostReviewedDescentCorridorSource? reviewedDescentCorridors = null,
        HostLivePlanAirportIdentity? liveAirportIdentity = null)
    {
        try
        {
            string Read(string name) => File.ReadAllText(Path.Combine(dataDirectory, name));
            var catalog = AirportCatalogJson.Deserialize(Read("airport-catalog.json"));
            var frequency = FrequencyPlanJson.Deserialize(Read("frequency-plan.json"));
            var airspace = RealAtcAirspaceJson.Deserialize(Read("real-atc-airspace.json"));
            if (!new AirportCatalogValidator().Validate(catalog).IsValid
                || !new FrequencyPlanValidator().Validate(frequency).IsValid
                || !RealAtcAirspaceValidator.Validate(airspace, frequency).IsValid)
                throw new InvalidDataException("许可运行时数据校验失败。");

            IReadOnlyDictionary<string,string>? ids = null;
            // Explicit legacy/diagnostic composition only. Desktop live mode
            // never reads or falls back to a historical airport ledger.
            if (liveAirportIdentity is null)
            {
                var ledger = MsfsAirportMappingLedgerJson.Deserialize(Read("msfs-airport-mapping.json"));
                if (MsfsAirportMappingLedgerValidator.Validate(ledger, catalog).Count != 0)
                    throw new InvalidDataException("许可运行时映射校验失败。");
                var active = HostAirportMappingLedgerStore.LoadActive(catalog, ledger, out _, userLedgerPath);
                if (MsfsAirportMappingLedgerValidator.Validate(active, catalog).Count != 0)
                    throw new InvalidDataException("许可运行时映射校验失败。");
                ids = active.AirportMappings
                    .Where(entry => entry.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch
                        && entry.FacilityVerificationStatus == MsfsAirportFacilityVerificationStatuses.Verified
                        && entry.Facility is not null)
                    .GroupBy(entry => entry.Facility!.Icao, StringComparer.OrdinalIgnoreCase)
                    .Where(group => group.Count() == 1)
                    .ToDictionary(group => group.Key, group => group.Single().AirportRecordId,
                        StringComparer.OrdinalIgnoreCase);
            }

            // Default desktop composition can use only the package built into
            // the release. A missing/unreviewed package does not detach the
            // rest of the clearance runtime; explicit injection remains for
            // integration tests or an independently trusted host.
            HostReviewedDescentReleasePackage? releasePackage = null;
            if (sessionAllowed is not null && reviewedDescentCorridors is null
                && descentClearance is null && descentTrafficPolicy is null)
            {
                releasePackage = HostReviewedDescentReleasePackage.LoadBundled();
                if (releasePackage.Enabled)
                {
                    reviewedDescentCorridors = releasePackage.Source;
                    descentTrafficPolicy = releasePackage.Policy;
                }
            }

            var source = new HostOperationalClearanceHostSource(workspace, catalog, airspace, frequency,
                ids, currentAirport, telemetry, traffic, weather, metar, radio,
                sessionAllowed: sessionAllowed, descentClearance: descentClearance,
                reviewedDescentCorridors: reviewedDescentCorridors, liveAirportIdentity: liveAirportIdentity);
            // No trusted ground/facility producer or explicit weather/traffic limits yet.
            // Read-only feeds are captured but unknown evidence must not authorize anything.
            if (!Attach(workspace, source, new HostOperationalClearancePolicy
                {
                    TrustRadioObservation = radio is not null && sessionAllowed is not null,
                    TrustDescentClearanceSource = sessionAllowed is not null
                        && (reviewedDescentCorridors is not null || (descentClearance is not null
                            && !string.IsNullOrWhiteSpace(trustedDescentSource))),
                    TrustedDescentClearanceSource = reviewedDescentCorridors is not null
                        ? HostReviewedDescentCorridorSource.SourceName : trustedDescentSource,
                    DescentTrafficSeparation = descentTrafficPolicy
                }))
                throw new InvalidOperationException("许可运行时未能挂载。");
            message = "生产许可运行时已组合；缺失的地面、设施等证据保持未知。"
                + (releasePackage is not null ? " " + releasePackage.Message
                    : reviewedDescentCorridors is null && descentClearance is null
                        ? " 未配置独立下降通道来源，主动下降许可保持关闭。"
                        : " 主动下降仍须通过实时交通和独立授权审核。");
            return true;
        }
        catch (Exception error)
        {
            message = $"生产许可运行时不可用，未签发许可：{error.Message}";
            return false;
        }
    }
}
