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
    bool CanEstablishSession);

/// <summary>
/// Presentation projection of a bridge traffic snapshot. It keeps partial
/// snapshots visible with an explicit warning instead of silently treating
/// missing targets as absent traffic. Source, timestamp and unknown
/// classification remain explicit; the bridge does not provide a trustworthy
/// AI-traffic flag, so this view never guesses one.
/// </summary>
public sealed record HostTrafficDisplay(
    HostTrafficSnapshotState State,
    string StatusText,
    string DetailText,
    IReadOnlyList<HostTrafficDisplayRow> Rows,
    bool CanPromoteAny)
{
    public const string BridgeSource = "MSFS2024_SIMCONNECT";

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

        var rows = new List<HostTrafficDisplayRow>(traffic.Targets.Count);
        foreach (var target in traffic.Targets)
        {
            var hasReadableCallsign = !string.IsNullOrWhiteSpace(target.Callsign)
                && !string.Equals(target.Callsign.Trim(), "未知呼号", StringComparison.Ordinal);
            rows.Add(new HostTrafficDisplayRow(
                target,
                BridgeSource,
                hasReadableCallsign
                    ? "可读目标（交通类型未知：桥接未提供可信 AI/模拟器分类）"
                    : "未知目标（缺少可信呼号）",
                $"样本年龄 {target.SampleAgeSecondsAtReceipt:0.0} 秒",
                target.SampleAgeSecondsAtReceipt,
                complete && target.TrafficToken > 0));
        }

        return new(state, status, detail, rows, complete && rows.Any(row => row.CanEstablishSession));
    }
}
