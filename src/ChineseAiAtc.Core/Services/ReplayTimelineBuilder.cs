using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 把通话/事件记录整理成可回放的时间线、阶段分段与分享摘要
/// （参考 LocalTC / WilcoATC 的通话回放、分享卡与总结思路）。
/// 只整理已有记录，不补写缺失事件。
/// </summary>
public sealed class ReplayTimelineBuilder
{
    public ReplayTimeline Build(string? title, IEnumerable<ReplayTimelineEvent>? events, string? callsign = null)
    {
        var ordered = (events ?? Array.Empty<ReplayTimelineEvent>())
            .Where(e => e is not null)
            .OrderBy(e => e.TimestampUtc)
            .ToArray();

        var start = ordered.Length > 0 ? ordered[0].TimestampUtc : DateTimeOffset.MinValue;
        var end = ordered.Length > 0 ? ordered[^1].TimestampUtc : start;
        var duration = end - start;

        var segments = BuildSegments(ordered, start);
        var cards = BuildCards(ordered, duration);
        var stations = segments
            .Select(s => s.Label)
            .Where(label => !string.IsNullOrWhiteSpace(label))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var titleText = string.IsNullOrWhiteSpace(title) ? "通话回放" : title.Trim();
        var pilotCalls = ordered.Count(e => e.Kind == ReplayTimelineEventKind.PilotCall);
        var instructions = ordered.Count(e => e.Kind == ReplayTimelineEventKind.ControllerInstruction);
        var handoffs = ordered.Count(e => e.Kind == ReplayTimelineEventKind.Handoff);

        var summary = ordered.Length == 0
            ? "没有可回放的事件。"
            : $"{titleText}：{ordered.Length} 条事件，时长 {FormatDuration(duration)}，" +
              $"飞行员通话 {pilotCalls} 条、管制指令 {instructions} 条、移交 {handoffs} 次" +
              (stations.Length > 0 ? $"，经过席位：{string.Join(" → ", stations)}。" : "。");

        var share = BuildShareText(titleText, callsign, start, duration, ordered.Length, stations, pilotCalls, instructions, handoffs);
        return new ReplayTimeline
        {
            Title = titleText,
            Summary = summary,
            StartUtc = start,
            EndUtc = end,
            Duration = duration,
            Events = ordered,
            Segments = segments,
            Cards = cards,
            ShareText = share
        };
    }

    private static IReadOnlyList<ReplayTimelineSegment> BuildSegments(IReadOnlyList<ReplayTimelineEvent> events, DateTimeOffset start)
    {
        var segments = new List<ReplayTimelineSegment>();
        var index = 0;
        while (index < events.Count)
        {
            var key = SegmentKey(events[index]);
            var segmentStart = events[index].TimestampUtc;
            var count = 0;
            var last = segmentStart;
            while (index < events.Count && SegmentKey(events[index]) == key)
            {
                count++;
                last = events[index].TimestampUtc;
                index++;
            }
            segments.Add(new ReplayTimelineSegment
            {
                Label = key,
                StartOffset = segmentStart - start,
                Duration = last - segmentStart,
                EventCount = count
            });
        }
        return segments;
    }

    private static string SegmentKey(ReplayTimelineEvent e)
    {
        if (!string.IsNullOrWhiteSpace(e.Station)) return e.Station!.Trim();
        if (!string.IsNullOrWhiteSpace(e.FlightPhase)) return e.FlightPhase.Trim();
        return "其他";
    }

    private static IReadOnlyList<ReplayStatCard> BuildCards(IReadOnlyList<ReplayTimelineEvent> events, TimeSpan duration)
    {
        var phaseCount = events
            .Select(e => e.FlightPhase)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.Ordinal)
            .Count();
        var stationCount = events
            .Select(e => e.Station)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.Ordinal)
            .Count();

        return new List<ReplayStatCard>
        {
            new() { Label = "事件总数", Value = events.Count.ToString(CultureInfo.InvariantCulture) },
            new() { Label = "时长", Value = FormatDuration(duration) },
            new() { Label = "通话条数", Value = events.Count(e => e.Kind == ReplayTimelineEventKind.PilotCall).ToString(CultureInfo.InvariantCulture) },
            new() { Label = "管制指令", Value = events.Count(e => e.Kind == ReplayTimelineEventKind.ControllerInstruction).ToString(CultureInfo.InvariantCulture) },
            new() { Label = "移交次数", Value = events.Count(e => e.Kind == ReplayTimelineEventKind.Handoff).ToString(CultureInfo.InvariantCulture) },
            new() { Label = "涉及席位", Value = stationCount.ToString(CultureInfo.InvariantCulture) },
            new() { Label = "涉及阶段", Value = phaseCount.ToString(CultureInfo.InvariantCulture) }
        };
    }

    private static string BuildShareText(
        string title,
        string? callsign,
        DateTimeOffset start,
        TimeSpan duration,
        int eventCount,
        IReadOnlyList<string> stations,
        int pilotCalls,
        int instructions,
        int handoffs)
    {
        var who = string.IsNullOrWhiteSpace(callsign) ? "未指定呼号" : callsign.Trim();
        var route = stations.Count > 0 ? string.Join(" → ", stations) : "无席位信息";
        var when = start == DateTimeOffset.MinValue
            ? "无时间信息"
            : start.ToUniversalTime().ToString("yyyy-MM-dd HH:mm'Z'", CultureInfo.InvariantCulture);
        return $"【{title}】{who}｜{when}｜时长 {FormatDuration(duration)}｜{eventCount} 条事件" +
               $"（通话 {pilotCalls}，指令 {instructions}，移交 {handoffs}）｜{route}｜演练记录，非真实飞行。";
    }

    public static string FormatDuration(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
        if (duration.TotalSeconds < 60) return $"{duration.TotalSeconds:0} 秒";
        return $"{(int)duration.TotalMinutes} 分 {duration.Seconds} 秒";
    }
}
