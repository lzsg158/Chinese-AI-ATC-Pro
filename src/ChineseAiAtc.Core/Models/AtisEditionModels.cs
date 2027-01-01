namespace ChineseAiAtc.Core.Models;

/// <summary>
/// 一条确定的离场 ATIS 版次（StormATC AtisBroadcast 移植）。与既有 AtisInformationManager 的 AtisEdition 分开命名，避免冲突。
/// </summary>
public sealed record AtisBroadcastLoopEdition
{
    public string AirportIcao { get; init; } = string.Empty;

    /// <summary>信息码字母（A–Z）。</summary>
    public char InformationLetter { get; init; } = 'A';

    /// <summary>信息码字母的 NATO 读音，例如 Alfa。</summary>
    public string InformationCode { get; init; } = string.Empty;

    /// <summary>UTC 30 分钟时段编号。</summary>
    public long EditionNumber { get; init; }

    /// <summary>运行要素签名；不含信息码与观测时间，用来判断是否需要新信息码。</summary>
    public string OperationalSignature { get; init; } = string.Empty;

    /// <summary>播报频率（兆赫），可为空。</summary>
    public double? FrequencyMHz { get; init; }

    /// <summary>按本版次信息码生成的中英双语播报文本。</summary>
    public AtisTextResult Text { get; init; } = new();
}

/// <summary>一次 ATIS 版次更新结果。</summary>
public sealed record AtisBroadcastLoopUpdate
{
    public AtisBroadcastLoopEdition Edition { get; init; } = new();
    public bool Changed { get; init; }
    public string? PreviousInformationCode { get; init; }
}
