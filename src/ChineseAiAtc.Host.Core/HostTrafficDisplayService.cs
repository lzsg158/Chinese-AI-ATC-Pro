using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public enum HostTrafficSnapshotState
{
    Unavailable,
    Partial,
    Complete
}

public sealed record HostTrafficDisplayRow(
    BridgeTrafficTarget Target,
    string Source,
    string Classification,
    string SourceTimestamp,
    double SampleAgeSeconds,
    bool CanEstablishSession,
    TrafficObjectKind Kind = TrafficObjectKind.Unknown,
    TrafficSourceLane Lane = TrafficSourceLane.Unknown,
    bool IsKindConfirmed = false);

/// <summary>
/// Presentation projection of a bridge traffic snapshot. It keeps partial
/// snapshots visible with an explicit warning instead of silently treating
/// missing targets as absent traffic. Classification goes through the
/// R04.02 fail-closed model (<see cref="TrafficSourceSeparation"/>): the
/// bridge provides no trustworthy AI/multiplayer flag, so every target is
/// labelled 交通类型未知 instead of guessed, and duplicate stable keys in
/// one snapshot lose session eligibility (source separation).
/// </summary>
public sealed record HostTrafficDisplay(
    HostTrafficSnapshotState State,
    string StatusText,
    string DetailText,
    IReadOnlyList<HostTrafficDisplayRow> Rows,
    bool CanPromoteAny)
{
    public const string BridgeSource = TrafficClassificationSources.SimulatorBridge;

    public static HostTrafficDisplay From(BridgeTrafficObservation? traffic)
    {
        if (traffic is null)
            return new(HostTrafficSnapshotState.Unavailable, "未收到交通快照",
                "未取得模拟器交通枚举结果；不表示附近没有其他航空器。", [], false);

        var complete = traffic.IsComplete;
        var state = complete ? HostTrafficSnapshotState.Complete : HostTrafficSnapshotState.Partial;
        var status = complete ? "交通快照完整" : "交通快照不完整";
        var detail = complete
            ? $"来源 {BridgeSource}；目标 {traffic.TargetCount} 个；已观测 {traffic.ObservedElapsedSeconds:0.0} 秒。"
            : $"来源 {BridgeSource}；{traffic.Reason}；已接收 {traffic.ReceivedCount}/{traffic.ExpectedCount?.ToString() ?? "未知"}，"
              + $"有效 {traffic.TargetCount}，无效 {traffic.InvalidCount}，重复 {traffic.DuplicateCount}，"
              + (traffic.IsTruncated ? "快照已截断；" : "")
              + (traffic.ProtocolError ? "协议错误；" : "")
              + "部分结果仅可用于观察，不能据此建立会话或断言目标不存在。";

        var separation = TrafficSourceSeparation.ValidateSeparation(
            traffic.Targets.Select(target => (TrafficClassificationEvidence?)new
                TrafficClassificationEvidence
                {
                    StableKey = BridgeTrafficSessionTracker.CreateSessionKey(
                        traffic.ProcessInstance, target.TrafficToken),
                    Lane = TrafficSourceLane.SimulatorTraffic,
                    ClaimedKind = TrafficObjectKind.Unknown,
                    Source = BridgeSource,
                    Callsign = target.Callsign
                }).ToArray());
        var rows = new List<HostTrafficDisplayRow>(traffic.Targets.Count);
        for (var i = 0; i < traffic.Targets.Count; i++)
        {
            var target = traffic.Targets[i];
            // Oversized snapshots fail closed as unclassified, never crash.
            var classification = i < separation.Targets.Count
                ? separation.Targets[i]
                : new TrafficClassification();
            var hasReadableCallsign = !string.IsNullOrWhiteSpace(target.Callsign)
                && !string.Equals(target.Callsign.Trim(), "未知呼号", StringComparison.Ordinal);
            rows.Add(new HostTrafficDisplayRow(
                target,
                BridgeSource,
                hasReadableCallsign
                    ? $"可读目标（{classification.Label}）"
                    : $"未知目标（缺少可信呼号；{classification.Label}）",
                $"样本年龄 {target.SampleAgeSecondsAtReceipt:0.0} 秒",
                target.SampleAgeSecondsAtReceipt,
                complete && target.TrafficToken > 0
                    && classification.CanEstablishSession,
                classification.Kind,
                classification.Lane,
                classification.IsKindConfirmed));
        }

        return new(state, status, detail, rows, complete && rows.Any(row => row.CanEstablishSession));
    }
}
