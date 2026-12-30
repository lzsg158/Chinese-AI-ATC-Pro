using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>PC-08 offline aircraft identification hints, capability matrix and
/// FMS source fallback. Title keywords only hint at a family; capability is
/// taken solely from verified generic state or an authorised adapter profile.</summary>
public static class AircraftCompatibilityMatrix
{
    private static readonly (string Keyword, string Family, AircraftAddonCategory Hint)[] KnownFamilies =
    [
        ("cessna 172", "Cessna 172", AircraftAddonCategory.Default),
        ("cessna 152", "Cessna 152", AircraftAddonCategory.Default),
        ("a320neo", "Airbus A320neo", AircraftAddonCategory.Default),
        ("a320", "Airbus A320", AircraftAddonCategory.Unknown),
        ("boeing 737", "Boeing 737", AircraftAddonCategory.Unknown),
        ("b737", "Boeing 737", AircraftAddonCategory.Unknown),
        ("boeing 787", "Boeing 787", AircraftAddonCategory.Default),
        ("diamond da40", "Diamond DA40", AircraftAddonCategory.Default),
        ("diamond da62", "Diamond DA62", AircraftAddonCategory.Default),
        ("tbm 930", "Daher TBM 930", AircraftAddonCategory.Default),
        ("king air", "Beechcraft King Air", AircraftAddonCategory.Default),
        ("cirrus sr22", "Cirrus SR22", AircraftAddonCategory.Default),
        ("pmdg", "PMDG 第三方机模", AircraftAddonCategory.Unknown),
        ("fenix", "Fenix 第三方机模", AircraftAddonCategory.Unknown),
        ("inibuilds", "iniBuilds 机模", AircraftAddonCategory.Unknown),
    ];

    public static string? NormalizeTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > BridgeAircraftIdentityReader.MaxTitleLength
            || title.Any(char.IsControl)) return null;
        return string.Join(' ', title.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToLowerInvariant();
    }

    public static AircraftFamilyIdentification Identify(string? title)
    {
        var normalized = NormalizeTitle(title);
        if (normalized is null)
            return new() { Message = "机模标题缺失或非法，未识别，不猜测机型。" };
        foreach (var (keyword, family, hint) in KnownFamilies)
        {
            if (!normalized.Contains(keyword, StringComparison.Ordinal)) continue;
            return new()
            {
                NormalizedTitle = normalized, FamilyLabel = family, CategoryHint = hint,
                Message = $"标题提示为 {family}；分类、授权与能力仍需独立确认，不凭标题推断。"
            };
        }
        return new()
        {
            NormalizedTitle = normalized,
            Message = "机模标题未匹配已知机型族，保留基础 ATC，仅使用已核验通用能力。"
        };
    }

    public static IReadOnlyList<AircraftCapabilityMatrixRow> BuildMatrix(
        AircraftCapabilityProfile? profile, AircraftCompatibilityResult? result)
    {
        var rows = new List<AircraftCapabilityMatrixRow>();
        foreach (var capability in Enum.GetValues<AircraftCapability>())
        {
            var effective = result?.EffectiveCapabilities.TryGetValue(capability, out var state) == true
                ? state : AircraftCapabilityState.Unavailable;
            var source = AircraftCapabilitySource.Unavailable;
            if (effective == AircraftCapabilityState.Available)
            {
                source = profile?.GenericCapabilities?.TryGetValue(capability, out var generic) == true
                    && generic == AircraftCapabilityState.Available
                    ? AircraftCapabilitySource.GenericVerified
                    : AircraftCapabilitySource.AdapterDeclared;
            }
            rows.Add(new(capability, effective, source, FallbackFor(capability)));
        }
        return rows;
    }

    private static string FallbackFor(AircraftCapability capability) => capability switch
    {
        AircraftCapability.Fms => "改用 SimBrief/手动计划，不冒充已读机模 FMS",
        AircraftCapability.Radio => "人工调谐并目视核对频率",
        AircraftCapability.Autopilot => "仅语音引导，不自动写入目标值",
        AircraftCapability.Flaps => "人工检查单确认襟翼位置",
        AircraftCapability.Gear => "人工检查单确认起落架位置",
        _ => "状态未知时降级，不猜测飞机状态"
    };

    public static FmsAdapterSelection SelectFmsSource(
        AircraftCompatibilityResult? compatibility,
        bool hasFmsSnapshot, bool hasSimBriefPlan, bool hasManualPlan, bool hasMsfsWorldPlan)
    {
        var fmsAvailable = compatibility?.EffectiveCapabilities.TryGetValue(
            AircraftCapability.Fms, out var state) == true
            && state == AircraftCapabilityState.Available;
        if (fmsAvailable && hasFmsSnapshot)
            return new() { Source = FmsPlanSource.AircraftFms, Message = "使用已确认可用的机模 FMS 快照。" };
        var reason = !fmsAvailable
            ? "机模 FMS 能力未确认可用"
            : "机模 FMS 无可用快照";
        if (hasSimBriefPlan)
            return new() { Source = FmsPlanSource.SimBrief, Message = $"{reason}，回退 SimBrief 计划（非机模 FMS 读取）。" };
        if (hasManualPlan)
            return new() { Source = FmsPlanSource.Manual, Message = $"{reason}，回退手动计划（非机模 FMS 读取）。" };
        if (hasMsfsWorldPlan)
            return new() { Source = FmsPlanSource.MsfsWorld, Message = $"{reason}，回退 MSFS 世界计划（非机模 FMS 读取）。" };
        return new() { Source = FmsPlanSource.None, Message = $"{reason}，且无 SimBrief/手动/MSFS 计划可回退。" };
    }
}
