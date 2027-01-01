namespace ChineseAiAtc.Core.Models;

/// <summary>CPDLC 消息状态。改写自 OpenFrequency core/cpdlc_manager.py（MIT）。</summary>
public enum CpdlcStatus
{
    Pending,
    Wilco,
    Roger,
    Unable,
    Standby,
    Error,
    Closed
}

/// <summary>CPDLC 消息方向。</summary>
public enum CpdlcDirection
{
    Downlink,
    Uplink
}

/// <summary>一条 CPDLC 消息。MRN 在 1–63 内循环。</summary>
public sealed record CpdlcMessage
{
    public int Mrn { get; init; }
    public CpdlcDirection Direction { get; init; }
    public string Text { get; init; } = string.Empty;
    public CpdlcStatus Status { get; init; } = CpdlcStatus.Pending;
    public DateTimeOffset Timestamp { get; init; }
    public int? ResponseMrn { get; init; }
}
