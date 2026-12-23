using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Capability isolation. A missing model or protected adapter is not
/// a reason to stop unrelated ATC functions. No capability is invented.</summary>
public sealed class AircraftCompatibilityEvaluator
{
    public AircraftCompatibilityResult Evaluate(AircraftCapabilityProfile? profile)
    {
        var issues = new List<AircraftCompatibilityIssue>();
        var category = profile?.Category ?? AircraftAddonCategory.Unknown;
        var modelKnown = profile != null && !string.IsNullOrWhiteSpace(profile.AircraftType)
            && Enum.IsDefined(category) && category != AircraftAddonCategory.Unknown;
        var adapterAllowed = modelKnown
            && (category != AircraftAddonCategory.Paid || profile!.PaidLicenceConfirmed)
            && (category != AircraftAddonCategory.Modified || profile!.ModifiedCompatibilityVerified);
        if (!modelKnown) issues.Add(new("AIRCRAFT_PROFILE_UNKNOWN", "机模未识别，保留基础 ATC，仅使用已核验通用能力。"));
        else if (!adapterAllowed) issues.Add(new("AIRCRAFT_ADAPTER_UNVERIFIED", "专用适配未获授权或未核实，不访问受保护接口。"));
        if (profile?.Capabilities is null) issues.Add(new("AIRCRAFT_CAPABILITIES_MISSING", "专用能力档案缺失。"));
        var effective = new Dictionary<AircraftCapability, AircraftCapabilityState>();
        var missing = new List<AircraftCapability>();
        static bool Available(IReadOnlyDictionary<AircraftCapability, AircraftCapabilityState>? map,
            AircraftCapability key) => map?.TryGetValue(key, out var value) == true
                && value == AircraftCapabilityState.Available;
        foreach (var capability in Enum.GetValues<AircraftCapability>())
        {
            var available = Available(profile?.GenericCapabilities, capability)
                || (adapterAllowed && Available(profile?.Capabilities, capability));
            effective[capability] = available ? AircraftCapabilityState.Available : AircraftCapabilityState.Unavailable;
            if (!available)
            {
                missing.Add(capability);
                issues.Add(new("CAPABILITY_UNAVAILABLE", $"能力 {capability} 未确认可用，仅降级相关功能。"));
            }
        }
        return new()
        {
            Status = issues.Count == 0 ? AircraftCompatibilityStatus.Compatible : AircraftCompatibilityStatus.Degraded,
            EffectiveCapabilities = effective, UnavailableCapabilities = missing.ToArray(), Issues = issues.ToArray(),
            Message = issues.Count == 0 ? "机模全部能力可用。" : "未确认的机模能力已隔离，基础 ATC 继续运行。"
        };
    }
}
