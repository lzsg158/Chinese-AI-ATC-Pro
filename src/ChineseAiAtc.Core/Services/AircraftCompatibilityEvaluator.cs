using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// MOD-15 aircraft add-on compatibility (R07.01-R07.06). Unknown capability
/// counts as unavailable, a single missing capability degrades only that
/// feature and never stops ATC, modified add-ons need verified
/// compatibility, and paid licences are never bypassed or inferred.
/// </summary>
public sealed class AircraftCompatibilityEvaluator
{
    private static readonly AircraftCapability[] All =
        Enum.GetValues<AircraftCapability>();

    public AircraftCompatibilityResult Evaluate(AircraftCapabilityProfile? profile)
    {
        var issues = new List<AircraftCompatibilityIssue>();
        if (profile is null || string.IsNullOrWhiteSpace(profile.AircraftType))
            return Reject([new("AIRCRAFT_PROFILE_MISSING", "机型能力档案缺失，已拒绝判定。")]);
        if (!Enum.IsDefined(profile.Category)
            || profile.Category == AircraftAddonCategory.Unknown)
            return Reject([new("AIRCRAFT_CATEGORY_UNKNOWN",
                "机模类别未知（默认/付费/修改版未确认），已拒绝判定，不猜测。")]);
        if (profile.Capabilities is null)
            return Reject([new("AIRCRAFT_CAPABILITIES_MISSING",
                "机型能力数据缺失，已拒绝判定，不默认全部可用。")]);
        foreach (var key in profile.Capabilities.Keys)
            if (!Enum.IsDefined(key))
                return Reject([new("AIRCRAFT_CAPABILITY_INVALID",
                    "机型能力含非法能力项，已拒绝判定。")]);

        var forceUnavailable = false;
        if (profile.Category == AircraftAddonCategory.Modified
            && !profile.ModifiedCompatibilityVerified)
        {
            forceUnavailable = true;
            issues.Add(new("MODIFIED_NOT_VERIFIED",
                "修改版机模兼容性未核实，全部能力按不可用降级，ATC 继续运行。"));
        }
        if (profile.Category == AircraftAddonCategory.Paid
            && !profile.PaidLicenceConfirmed)
        {
            forceUnavailable = true;
            issues.Add(new("PAID_LICENCE_UNCONFIRMED",
                "付费机模授权未确认，不绕过授权，全部能力按不可用降级，ATC 继续运行。"));
        }

        var effective = new Dictionary<AircraftCapability, AircraftCapabilityState>();
        var unavailable = new List<AircraftCapability>();
        foreach (var capability in All)
        {
            var state = profile.Capabilities.TryGetValue(capability, out var raw)
                && Enum.IsDefined(raw) ? raw : AircraftCapabilityState.Unknown;
            if (forceUnavailable || state != AircraftCapabilityState.Available)
            {
                effective[capability] = AircraftCapabilityState.Unavailable;
                unavailable.Add(capability);
                if (!forceUnavailable)
                    issues.Add(new("CAPABILITY_UNAVAILABLE",
                        $"能力 {capability} {(state == AircraftCapabilityState.Unknown ? "未知，按不可用处理" : "不可用")}，仅该功能降级，ATC 不停。"));
            }
            else effective[capability] = AircraftCapabilityState.Available;
        }

        var degraded = unavailable.Count > 0;
        return new AircraftCompatibilityResult
        {
            Status = degraded
                ? AircraftCompatibilityStatus.Degraded
                : AircraftCompatibilityStatus.Compatible,
            EffectiveCapabilities = effective,
            UnavailableCapabilities = unavailable,
            Issues = issues,
            Message = degraded
                ? $"机模部分能力不可用（{string.Join("、", unavailable)}），已隔离降级，ATC 继续运行。"
                : "机模全部能力可用。"
        };
    }

    private static AircraftCompatibilityResult Reject(
        List<AircraftCompatibilityIssue> issues) => new()
    {
        Status = AircraftCompatibilityStatus.Rejected,
        Issues = issues,
        Message = string.Join("；", issues.Select(i => i.Message))
    };
}
