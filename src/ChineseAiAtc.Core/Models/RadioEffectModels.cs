namespace ChineseAiAtc.Core.Models;

/// <summary>
/// 无线电音效参数。移植自 StormATC 的 RadioEffectSettings（MIT）：
/// 默认开启、强度 0.5、底噪 0.08，可一键切换为纯净语音（Enabled = false）。
/// </summary>
public sealed record RadioEffectOptions
{
    /// <summary>是否启用整套音效链；关闭时音频原样通过。</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>音效强度 0–1。</summary>
    public double Strength { get; init; } = 0.5;

    /// <summary>背景静噪电平 0–1。</summary>
    public double StaticLevel { get; init; } = 0.08;

    /// <summary>采样率（Hz）。</summary>
    public int SampleRateHz { get; init; } = 48000;

    /// <summary>可选随机种子；指定后底噪可复现（用于测试）。</summary>
    public int? NoiseSeed { get; init; }

    /// <summary>纯净语音模式：整条音效链旁路。</summary>
    public static RadioEffectOptions Clean { get; } = new() { Enabled = false };
}
