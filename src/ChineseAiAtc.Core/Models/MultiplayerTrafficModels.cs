namespace ChineseAiAtc.Core.Models;

public enum MultiplayerDataCapability
{
    Unavailable,
    SimulatorOnly,
    MultiplayerObservable
}

/// <summary>
/// Explicit statement of what the current traffic source can prove about
/// multiplayer aircraft. "No targets received" never implies zero multiplayer
/// participants when this capability is unknown or cannot label sources.
/// </summary>
public sealed record MultiplayerCapabilityInfo(
    MultiplayerDataCapability Capability,
    bool CanEnumerateTargets,
    bool CanConfirmMultiplayerSource,
    string VisibleScope,
    string Reason)
{
    public static MultiplayerCapabilityInfo Unavailable(string reason) =>
        new(MultiplayerDataCapability.Unavailable, false, false, "未知", reason);

    public static MultiplayerCapabilityInfo SimulatorOnly(string visibleScope) =>
        new(MultiplayerDataCapability.SimulatorOnly, false, false,
            string.IsNullOrWhiteSpace(visibleScope) ? "未知" : visibleScope.Trim(),
            "仅取得模拟器交通观测，无法确认联机来源。");

    public static MultiplayerCapabilityInfo Observable(string visibleScope, bool canEnumerateTargets) =>
        new(MultiplayerDataCapability.MultiplayerObservable, canEnumerateTargets, true,
            string.IsNullOrWhiteSpace(visibleScope) ? "未知" : visibleScope.Trim(),
            "交通来源已提供可核验的联机标识。");
}

/// <summary>One target as reported by a traffic source, before multiplayer labeling.</summary>
public sealed record MultiplayerObservedTarget(
    string TargetKey,
    string? Callsign,
    bool SourceReportedMultiplayer,
    DateTimeOffset ObservedAtUtc);

public sealed record MultiplayerTargetView(
    string TargetKey,
    string Callsign,
    string SourceLabel,
    bool IsConfirmedMultiplayer,
    DateTimeOffset ObservedAtUtc);

public sealed record MultiplayerTrafficView(
    MultiplayerDataCapability Capability,
    bool MultiplayerCountKnown,
    int? MultiplayerVisibleCount,
    string CapabilityText,
    string VisibleScopeText,
    string StatusText,
    IReadOnlyList<MultiplayerTargetView> Targets);

/// <summary>
/// Labels multiplayer targets only when the source explicitly reports both the
/// capability and a verifiable multiplayer identifier. Simulator targets that
/// merely arrive through the same bridge stay simulator targets.
/// </summary>
public static class MultiplayerTrafficPresenter
{
    public static MultiplayerTrafficView Present(
        MultiplayerCapabilityInfo? capability,
        IReadOnlyList<MultiplayerObservedTarget>? observed)
    {
        capability ??= MultiplayerCapabilityInfo.Unavailable("尚未取得多人联机能力信息。");
        var canProve = capability.Capability == MultiplayerDataCapability.MultiplayerObservable
            && capability.CanConfirmMultiplayerSource;
        var targets = new List<MultiplayerTargetView>();
        if (observed is not null)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var target in observed)
            {
                if (target is null) continue;
                var key = target.TargetKey?.Trim();
                if (string.IsNullOrEmpty(key) || key.Length > 128 || !seen.Add(key)) continue;
                var confirmed = canProve && target.SourceReportedMultiplayer;
                targets.Add(new MultiplayerTargetView(
                    key,
                    string.IsNullOrWhiteSpace(target.Callsign) ? "（未知呼号）" : target.Callsign.Trim(),
                    confirmed ? "已确认联机来源" : "模拟器/来源未确认",
                    confirmed,
                    target.ObservedAtUtc));
            }
        }

        var countKnown = canProve && capability.CanEnumerateTargets;
        var count = countKnown ? targets.Count(target => target.IsConfirmedMultiplayer) : (int?)null;
        var capabilityText = capability.Capability switch
        {
            MultiplayerDataCapability.MultiplayerObservable => "多人联机数据能力：可用",
            MultiplayerDataCapability.SimulatorOnly => "多人联机数据能力：仅模拟器",
            _ => "多人联机数据能力：未确认"
        };
        var status = capability.Capability switch
        {
            MultiplayerDataCapability.MultiplayerObservable when countKnown =>
                $"已枚举可见范围内 {count} 个已确认联机目标。",
            MultiplayerDataCapability.MultiplayerObservable =>
                "多人联机数据能力可用，但当前无法枚举目标，联机人数未知。",
            MultiplayerDataCapability.SimulatorOnly =>
                "仅模拟器交通，联机来源未确认；不把模拟器目标标为联机。",
            _ => "多人联机能力未确认；未取得目标不等同于联机人数为零。"
        };
        return new(
            capability.Capability,
            countKnown,
            count,
            capabilityText,
            $"可见范围：{capability.VisibleScope}",
            status,
            targets);
    }
}
