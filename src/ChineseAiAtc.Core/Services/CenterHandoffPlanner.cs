using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 区调/进近席位移交时间线规划器（演示与训练用途）。
/// 规则与常量参考 OpenFrequency（MIT）atc_handoff 及 LocalTC/WilcoATC（AGPL）的公开思路，
/// 本实现为独立编写的 C# 代码，不复制其源码。
/// </summary>
public sealed class CenterHandoffPlanner
{
    public const double MinimumResidencySeconds = 30;
    public const double ShortSectorSkipSeconds = 240;
    public const double RetrySeconds = 90;
    public const double GuardSeconds = 120;
    public const double CooldownSeconds = 600;
    public const double FallbackSeconds = 1200;

    /// <summary>根据扇区序列生成按时间排序的移交事件时间线。</summary>
    public HandoffPlan Plan(string callsign, IReadOnlyList<HandoffSector> sectors)
    {
        ArgumentNullException.ThrowIfNull(sectors);

        var skipped = new List<string>();
        var kept = new List<HandoffSector>();
        for (var i = 0; i < sectors.Count; i++)
        {
            var sector = sectors[i];
            var isLast = i == sectors.Count - 1;
            var tooShort = sector.PlannedSeconds < MinimumResidencySeconds;
            var shortSector = !isLast && sector.PlannedSeconds < ShortSectorSkipSeconds;
            if (tooShort || shortSector)
            {
                skipped.Add($"{sector.UnitName}（{sector.PlannedSeconds:0} 秒）");
                continue;
            }
            kept.Add(sector);
        }

        var events = new List<HandoffEvent>();
        var lastExit = new Dictionary<string, double>(StringComparer.Ordinal);
        var cursor = 0d;

        for (var i = 0; i < kept.Count; i++)
        {
            var sector = kept[i];
            var start = cursor;
            if (lastExit.TryGetValue(sector.UnitName, out var exitAt) && start < exitAt + CooldownSeconds)
                start = exitAt + CooldownSeconds;

            var end = start + sector.PlannedSeconds;
            events.Add(new HandoffEvent
            {
                AtSeconds = start,
                Kind = HandoffEventKind.Contact,
                UnitName = sector.UnitName,
                FrequencyMHz = sector.FrequencyMHz,
                Text = $"联系 {sector.UnitName}，频率 {FormatFrequency(sector.FrequencyMHz)}，呼号 {callsign}。"
            });
            events.Add(new HandoffEvent
            {
                AtSeconds = start + MinimumResidencySeconds,
                Kind = HandoffEventKind.Residency,
                UnitName = sector.UnitName,
                FrequencyMHz = sector.FrequencyMHz,
                Text = $"{sector.UnitName}：驻留确认，保持守听。"
            });
            if (sector.PlannedSeconds >= 200)
            {
                events.Add(new HandoffEvent
                {
                    AtSeconds = start + RetrySeconds,
                    Kind = HandoffEventKind.Retry,
                    UnitName = sector.UnitName,
                    FrequencyMHz = sector.FrequencyMHz,
                    Text = $"90 秒未获答复，重新呼叫 {sector.UnitName} {FormatFrequency(sector.FrequencyMHz)}。"
                });
            }

            if (i + 1 < kept.Count)
            {
                var next = kept[i + 1];
                var transferAt = end - 30;
                if (transferAt < start + MinimumResidencySeconds)
                    transferAt = Math.Min(end, start + MinimumResidencySeconds);
                events.Add(new HandoffEvent
                {
                    AtSeconds = transferAt,
                    Kind = HandoffEventKind.Transfer,
                    UnitName = next.UnitName,
                    FrequencyMHz = next.FrequencyMHz,
                    Text = $"预置 {next.UnitName} 频率 {FormatFrequency(next.FrequencyMHz)}，准备移交。"
                });
                events.Add(new HandoffEvent
                {
                    AtSeconds = end,
                    Kind = HandoffEventKind.Guard,
                    UnitName = sector.UnitName,
                    FrequencyMHz = sector.FrequencyMHz,
                    Text = $"联系 {next.UnitName}，原频 {FormatFrequency(sector.FrequencyMHz)} 守听 {GuardSeconds:0} 秒。"
                });
            }

            lastExit[sector.UnitName] = end;
            cursor = end;
        }

        if (kept.Count > 0)
        {
            var last = kept[^1];
            events.Add(new HandoffEvent
            {
                AtSeconds = cursor + FallbackSeconds,
                Kind = HandoffEventKind.Fallback,
                UnitName = last.UnitName,
                FrequencyMHz = last.FrequencyMHz,
                Text = $"{FallbackSeconds:0} 秒未获答复，按兜底程序返回上一席位或备降。"
            });
        }

        return new HandoffPlan
        {
            Callsign = callsign,
            Events = events.OrderBy(e => e.AtSeconds).ToList(),
            SkippedUnits = skipped,
            TotalSeconds = cursor
        };
    }

    public static string FormatFrequency(double mhz) =>
        mhz.ToString("000.000", CultureInfo.InvariantCulture);

    public static string EventKindName(HandoffEventKind kind) => kind switch
    {
        HandoffEventKind.Contact => "联系",
        HandoffEventKind.Residency => "驻留",
        HandoffEventKind.Retry => "重呼",
        HandoffEventKind.Transfer => "预置",
        HandoffEventKind.Guard => "守听",
        HandoffEventKind.Fallback => "兜底",
        _ => kind.ToString()
    };
}
