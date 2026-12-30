using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R04.02 traffic object classification and R04.01-R04.03 / R04.10 /
/// R16.02-R16.04 source separation, offline and fail-closed.
///
/// A kind (ownship / AI / multiplayer / external real flight) is confirmed
/// only when lane, claimed kind and whitelisted source agree
/// (<see cref="TrafficClassificationSources"/>). The current Bridge
/// enumeration carries no trustworthy AI/multiplayer flag, so simulator
/// targets are honestly labelled "交通类型未知" instead of guessed.
/// External real flights are read-only: they can never establish an ATC
/// session, and a simulator source presented as external (or an external
/// key presented as simulator traffic) is a separation violation.
/// Callsigns may coincide across lanes; identity is the stable key only,
/// so equal callsigns are never merged and never a violation by itself.
/// </summary>
public static class TrafficSourceSeparation
{
    private const int MaxTargets = 1024;
    private const int MaxStableKeyLength = 160;
    private const int MaxSourceLength = 64;

    /// <summary>Classifies one object; unprovable claims stay Unknown.</summary>
    public static TrafficClassification Classify(TrafficClassificationEvidence? evidence)
    {
        if (evidence is null)
        {
            return new TrafficClassification
            {
                Issues = [new("EVIDENCE_MISSING", "交通分类证据缺失，按未知处理。", null)]
            };
        }

        var issues = new List<TrafficSeparationIssue>();
        var key = Clean(evidence.StableKey, MaxStableKeyLength);
        if (key is null)
            issues.Add(new("INVALID_STABLE_KEY", "交通目标稳定标识缺失或非法，不能建立会话。", null));
        var source = Clean(evidence.Source, MaxSourceLength);
        if (source is null)
            issues.Add(new("INVALID_SOURCE", "交通来源标识缺失或非法，分类按未知处理。", key));

        var lane = evidence.Lane;
        if (!Enum.IsDefined(lane) || lane == TrafficSourceLane.Unknown)
        {
            issues.Add(new("LANE_UNKNOWN", "交通来源通道未知，分类按未知处理，不猜测。", key));
            lane = TrafficSourceLane.Unknown;
        }
        var claimed = evidence.ClaimedKind;
        if (!Enum.IsDefined(claimed))
        {
            issues.Add(new("UNDEFINED_KIND", "交通分类为未定义枚举值，按未知处理。", key));
            claimed = TrafficObjectKind.Unknown;
        }

        var kind = TrafficObjectKind.Unknown;
        var confirmed = false;
        var canEstablish = false;

        switch (lane)
        {
            case TrafficSourceLane.OwnshipTelemetry:
                if (key is not null && IsTrafficOrExternalKey(key))
                    issues.Add(new("OWNSHIP_KEY_MISMATCH",
                        "自机通道目标使用了交通/外部标识，来源混淆，按未知处理。", key));
                else if (source == TrafficClassificationSources.OwnshipBridge
                    && claimed is TrafficObjectKind.Ownship or TrafficObjectKind.Unknown)
                {
                    kind = TrafficObjectKind.Ownship;
                    confirmed = true;
                }
                else
                    issues.Add(new("OWNSHIP_NOT_PROVABLE",
                        "自机分类缺少白名单来源证据，按未知处理。", key));
                break;

            case TrafficSourceLane.SimulatorTraffic:
                if (key is not null
                    && (key.StartsWith("external:", StringComparison.Ordinal)
                        || key == TrafficClassificationSources.OwnshipStableKey))
                    issues.Add(new("SIMULATOR_KEY_MISMATCH",
                        "模拟器交通目标使用了外部/自机标识，来源混淆，不能建立会话。", key));
                else if (source == TrafficClassificationSources.AiFlag
                    && claimed == TrafficObjectKind.AiTraffic)
                {
                    kind = TrafficObjectKind.AiTraffic;
                    confirmed = true;
                    canEstablish = key is not null;
                }
                else if (source == TrafficClassificationSources.SimulatorBridge)
                {
                    // The Bridge enumeration proves "simulator target" only.
                    // AI / multiplayer / ownship / external claims from this
                    // source are unprovable and stay Unknown, never guessed.
                    if (claimed != TrafficObjectKind.Unknown)
                        issues.Add(new("KIND_NOT_PROVABLE_FROM_SOURCE",
                            "桥接未提供可信 AI/多人分类，交通类型未知，不猜测。", key));
                    canEstablish = key is not null;
                }
                else
                    issues.Add(new("SOURCE_NOT_WHITELISTED",
                        "模拟器交通来源不在白名单内，分类按未知处理，不能建立会话。", key));
                break;

            case TrafficSourceLane.MultiplayerAdapter:
                if (key is not null
                    && (key.StartsWith("external:", StringComparison.Ordinal)
                        || key == TrafficClassificationSources.OwnshipStableKey))
                    issues.Add(new("MULTIPLAYER_KEY_MISMATCH",
                        "多人通道目标使用了外部/自机标识，来源混淆，按未知处理。", key));
                else if (source == TrafficClassificationSources.MultiplayerVerified
                    && claimed == TrafficObjectKind.MultiplayerTraffic)
                {
                    kind = TrafficObjectKind.MultiplayerTraffic;
                    confirmed = true;
                    // No multiplayer session admission exists yet; confirmed
                    // multiplayer targets stay display-only until an adapter
                    // and admission path are actually wired.
                }
                else
                    issues.Add(new("MULTIPLAYER_NOT_PROVABLE",
                        "多人分类缺少可核验联机来源证据，按未知处理，不标为联机。", key));
                break;

            case TrafficSourceLane.ExternalRealFlight:
                if (source is not null && TrafficClassificationSources.IsSimulatorSource(source))
                    issues.Add(new("EXTERNAL_SOURCE_IS_SIMULATOR",
                        "外部真实航班来源与模拟器来源混淆，未显示、不能建立会话。", key));
                else if (claimed is not (TrafficObjectKind.ExternalRealFlight
                        or TrafficObjectKind.Unknown))
                    issues.Add(new("EXTERNAL_KIND_MISMATCH",
                        "外部通道目标声称了非外部真实航班分类，来源混淆，按未知处理。", key));
                else if (source is not null && key is not null
                    && key.StartsWith($"external:{source}:", StringComparison.Ordinal)
                    && key.Length > $"external:{source}:".Length)
                {
                    kind = TrafficObjectKind.ExternalRealFlight;
                    confirmed = true;
                }
                else
                    issues.Add(new("EXTERNAL_NOT_PROVABLE",
                        "外部真实航班标识与来源不一致，按未知处理。", key));
                // External real flights never establish ATC sessions.
                break;

            default:
                break;
        }

        if (key is null || source is null)
            canEstablish = false;

        return new TrafficClassification
        {
            StableKey = key ?? string.Empty,
            Lane = lane,
            Kind = kind,
            IsKindConfirmed = confirmed,
            Source = source ?? string.Empty,
            Label = LabelFor(lane, kind, confirmed),
            CanEstablishSession = canEstablish,
            Issues = issues
        };
    }

    /// <summary>
    /// Validates a mixed-lane set: per-object classification plus cross-lane
    /// identity separation (duplicate stable keys, ownship key inside a
    /// traffic lane, more than one ownship). Violating targets lose session
    /// eligibility; nothing is merged or dropped silently.
    /// </summary>
    public static TrafficSeparationResult ValidateSeparation(
        IReadOnlyList<TrafficClassificationEvidence?>? evidence)
    {
        if (evidence is null)
        {
            return new TrafficSeparationResult
            {
                Issues = [new("EVIDENCE_SET_MISSING",
                    "交通分离校验集合缺失，按未知处理，不表示无交通。", null)]
            };
        }
        if (evidence.Count > MaxTargets)
        {
            return new TrafficSeparationResult
            {
                Issues = [new("EVIDENCE_SET_TOO_LARGE",
                    "交通目标数量超出上限，数据不可信。", null)]
            };
        }

        var targets = evidence.Select(Classify).ToList();
        var issues = targets.SelectMany(target => target.Issues).ToList();

        var duplicateKeys = targets
            .Where(target => target.StableKey.Length > 0)
            .GroupBy(target => target.StableKey, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var duplicate in duplicateKeys.Order(StringComparer.Ordinal))
            issues.Add(new("DUPLICATE_STABLE_KEY",
                $"交通稳定标识 {duplicate} 在多个目标/通道重复出现，来源混淆，不能建立会话。",
                duplicate));

        var ownshipCount = targets.Count(target =>
            target.Lane == TrafficSourceLane.OwnshipTelemetry);
        if (ownshipCount > 1)
            issues.Add(new("MULTIPLE_OWNSHIP",
                "自机通道出现多个目标，数据矛盾，按未知处理。",
                TrafficClassificationSources.OwnshipStableKey));

        for (var i = 0; i < targets.Count; i++)
        {
            var target = targets[i];
            var blocked = duplicateKeys.Contains(target.StableKey)
                || (target.StableKey == TrafficClassificationSources.OwnshipStableKey
                    && target.Lane != TrafficSourceLane.OwnshipTelemetry);
            if (target.StableKey == TrafficClassificationSources.OwnshipStableKey
                && target.Lane != TrafficSourceLane.OwnshipTelemetry)
                issues.Add(new("OWNSHIP_KEY_IN_TRAFFIC_LANE",
                    "自机标识出现在交通通道中，来源混淆，不能建立会话。",
                    target.StableKey));
            if (blocked && target.CanEstablishSession)
                targets[i] = target with { CanEstablishSession = false };
        }

        return new TrafficSeparationResult { Targets = targets, Issues = issues };
    }

    private static bool IsTrafficOrExternalKey(string key) =>
        key.StartsWith("external:", StringComparison.Ordinal)
        || key.StartsWith("sim:traffic:", StringComparison.Ordinal);

    private static string LabelFor(
        TrafficSourceLane lane, TrafficObjectKind kind, bool confirmed)
    {
        if (confirmed)
        {
            return kind switch
            {
                TrafficObjectKind.Ownship => "自机（本机遥测）",
                TrafficObjectKind.AiTraffic => "AI 交通（来源已确认）",
                TrafficObjectKind.MultiplayerTraffic => "多人联机交通（来源已确认）",
                TrafficObjectKind.ExternalRealFlight => "外部真实航班（只读，不触发管制）",
                _ => "交通类型未知（来源未确认，不猜测）"
            };
        }
        return lane == TrafficSourceLane.SimulatorTraffic
            ? "模拟器交通（交通类型未知：桥接未提供可信 AI/多人分类）"
            : "交通类型未知（来源未确认，不猜测）";
    }

    private static string? Clean(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > maxLength
            || trimmed.Any(char.IsControl))
            return null;
        return trimmed;
    }
}
