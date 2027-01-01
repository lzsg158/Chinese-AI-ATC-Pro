using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 中文复诵检查器。行为参考 StormATC 的 DeterministicReadbackEvaluator（MIT）：
/// 两遍检查（结构化提取 + 对缺失项定向重扫）、关键项优先、逐项结果与纠错文本。
/// </summary>
public sealed class ReadbackEvaluator
{
    private const double MetresToFeet = 3.28084;

    private static readonly Regex CallsignToken = new(@"[A-Za-z]{2,3}\d{1,5}", RegexOptions.Compiled);
    private static readonly Regex CallsignTokenLoose = new(@"[A-Za-z]{2,3}\s*\d{1,5}", RegexOptions.Compiled);
    private static readonly Regex RunwayPattern = new(@"跑道\s*(\d{1,2})\s*(L|R|C|左|右|中)?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex RunwayLoose = new(@"(?<![0-9A-Za-z])(\d{2})\s*(L|R|C|左|右|中)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex FlPattern = new(@"(?<![A-Za-z0-9])FL\s*(\d{2,3})(?!\d)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex MetricShortPattern = new(@"(?<![A-Za-z0-9])M\s*(\d{3,5})(?!\d)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex MetricSuffixPattern = new(@"(\d{2,5})\s*(?:米|公尺|m(?![A-Za-z]))", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex FeetSuffixPattern = new(@"(\d{2,5})\s*(?:英尺|feet|ft)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex AltitudeKeywordPattern = new(@"(?:保持|高度|上升到|上到|下降到|下降至|下到|爬升到)\s*[为到]?\s*(\d{2,5})", RegexOptions.Compiled);
    private static readonly Regex HeadingPattern = new(@"航向\s*(\d{1,3})(?:\s*度)?", RegexOptions.Compiled);
    private static readonly Regex HeadingSuffixPattern = new(@"(\d{1,3})\s*度", RegexOptions.Compiled);
    private static readonly Regex SpeedPattern = new(@"(?:速度|表速|减速至|加速至)\s*[为到]?\s*(\d{2,3})", RegexOptions.Compiled);
    private static readonly Regex SpeedSuffixPattern = new(@"(\d{2,3})\s*(?:节|kt|kts)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex TaxiToken = new(@"[A-Za-z]\d{0,2}", RegexOptions.Compiled);
    private static readonly Regex HoldShortHeardPattern = new(@"([^，,。.；;\s]{0,16}?等待)", RegexOptions.Compiled);

    public ReadbackEvaluation Evaluate(
        ReadbackInstruction instruction,
        string pilotReadback,
        ReadbackStrictness strictness = ReadbackStrictness.Standard)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        var text = pilotReadback ?? string.Empty;
        var items = new List<ReadbackItemResult>();

        if (!string.IsNullOrWhiteSpace(instruction.Callsign))
        {
            var heard = ExtractCallsign(text, out _);
            var match = CallsignMatcher.Compare(heard, instruction.Callsign);
            var correct = match == CallsignMatchOutcome.Correct;
            items.Add(new ReadbackItemResult
            {
                Kind = ReadbackItemKind.Callsign,
                Label = "呼号",
                Expected = instruction.Callsign.Trim().ToUpperInvariant(),
                Heard = heard,
                Outcome = correct ? ReadbackItemOutcome.Correct : heard is null ? ReadbackItemOutcome.Missing : ReadbackItemOutcome.Incorrect,
                IsCritical = strictness == ReadbackStrictness.Strict,
                NeedsConfirmation = match == CallsignMatchOutcome.NearMiss
            });
        }

        if (!string.IsNullOrWhiteSpace(instruction.Runway))
        {
            var expected = NormalizeRunway(instruction.Runway);
            var heard = ExtractRunway(text);
            items.Add(new ReadbackItemResult
            {
                Kind = ReadbackItemKind.Runway,
                Label = "跑道",
                Expected = expected,
                Heard = heard,
                Outcome = CompareRunway(expected, heard),
                IsCritical = true
            });
        }

        if (instruction.AltitudeFeet is int altitudeFeet)
        {
            var expected = altitudeFeet;
            var heardFeet = ExtractAltitudeFeet(text);
            var tolerance = strictness switch
            {
                ReadbackStrictness.Strict => 0d,
                ReadbackStrictness.Standard => 25d,
                ReadbackStrictness.Confirm => 25d,
                _ => 100d
            };
            items.Add(new ReadbackItemResult
            {
                Kind = ReadbackItemKind.Altitude,
                Label = "高度",
                Expected = $"{expected} 英尺（约 {Math.Round(expected * 0.3048)} 米）",
                Heard = heardFeet is null ? null : $"{Math.Round(heardFeet.Value)} 英尺",
                Outcome = heardFeet is null
                    ? ReadbackItemOutcome.Missing
                    : Math.Abs(heardFeet.Value - expected) <= tolerance
                        ? ReadbackItemOutcome.Correct
                        : ReadbackItemOutcome.Incorrect,
                IsCritical = true,
                NeedsConfirmation = heardFeet is not null && Math.Abs(heardFeet.Value - expected) > tolerance
                    && CallsignMatcher.EditDistance(Math.Round(heardFeet.Value).ToString(CultureInfo.InvariantCulture),
                        expected.ToString(CultureInfo.InvariantCulture)) <= 1
            });
        }

        if (instruction.HeadingDegrees is int heading)
        {
            var heard = ExtractHeading(text);
            var tolerance = strictness == ReadbackStrictness.Relaxed ? 5 : 0;
            var correct = heard is int h && CircularDifference(h, heading) <= tolerance;
            items.Add(new ReadbackItemResult
            {
                Kind = ReadbackItemKind.Heading,
                Label = "航向",
                Expected = $"{NormalizeHeading(heading):000}",
                Heard = heard is int hh ? $"{NormalizeHeading(hh):000}" : null,
                Outcome = heard is null ? ReadbackItemOutcome.Missing : correct ? ReadbackItemOutcome.Correct : ReadbackItemOutcome.Incorrect,
                IsCritical = true,
                NeedsConfirmation = heard is int hhNear && !correct && CircularDifference(hhNear, heading) <= 10
            });
        }

        if (instruction.SpeedKnots is int speed)
        {
            var heard = ExtractSpeed(text);
            var tolerance = strictness == ReadbackStrictness.Relaxed ? 5 : 0;
            items.Add(new ReadbackItemResult
            {
                Kind = ReadbackItemKind.Speed,
                Label = "速度",
                Expected = $"{speed} 节",
                Heard = heard is int s ? $"{s} 节" : null,
                Outcome = heard is null
                    ? ReadbackItemOutcome.Missing
                    : Math.Abs(heard.Value - speed) <= tolerance ? ReadbackItemOutcome.Correct : ReadbackItemOutcome.Incorrect,
                IsCritical = true,
                NeedsConfirmation = heard is int sNear && Math.Abs(sNear - speed) > tolerance && Math.Abs(sNear - speed) <= 10
            });
        }

        if (!string.IsNullOrWhiteSpace(instruction.TaxiRoute))
        {
            var expectedTokens = ExtractTaxiTokens(instruction.TaxiRoute);
            var heardTokens = ExtractTaxiTokensFromReadback(text);
            var same = heardTokens.Count == expectedTokens.Count
                       && expectedTokens.Count > 0
                       && expectedTokens.SequenceEqual(heardTokens, StringComparer.OrdinalIgnoreCase);
            items.Add(new ReadbackItemResult
            {
                Kind = ReadbackItemKind.TaxiRoute,
                Label = "滑行路线",
                Expected = string.Join("、", expectedTokens),
                Heard = heardTokens.Count == 0 ? null : string.Join("、", heardTokens),
                Outcome = heardTokens.Count == 0 ? ReadbackItemOutcome.Missing : same ? ReadbackItemOutcome.Correct : ReadbackItemOutcome.Incorrect,
                IsCritical = true
            });
        }

        if (!string.IsNullOrWhiteSpace(instruction.HoldShortPoint))
        {
            var expected = instruction.HoldShortPoint.Trim();
            var found = IsHoldShortReadback(text, expected, out var heard);
            items.Add(new ReadbackItemResult
            {
                Kind = ReadbackItemKind.HoldShort,
                Label = "等待点",
                Expected = expected,
                Heard = heard,
                Outcome = found ? ReadbackItemOutcome.Correct : heard is null ? ReadbackItemOutcome.Missing : ReadbackItemOutcome.Incorrect,
                IsCritical = true
            });
        }

        var critical = items.Where(i => i.IsCritical).ToList();
        var countIncorrect = items.Any(i => i.Outcome == ReadbackItemOutcome.Incorrect
                                            && (strictness == ReadbackStrictness.Relaxed ? i.IsCritical : true));
        var countMissing = items.Any(i => i.Outcome == ReadbackItemOutcome.Missing
                                          && (strictness == ReadbackStrictness.Strict || i.IsCritical));

        ReadbackStatus status;
        if (strictness == ReadbackStrictness.Relaxed)
        {
            if (items.Any(i => i.IsCritical && i.Outcome == ReadbackItemOutcome.Incorrect))
                status = ReadbackStatus.Incorrect;
            else if (critical.Count > 0 && critical.All(i => i.Outcome == ReadbackItemOutcome.Missing))
                status = ReadbackStatus.Incomplete;
            else
                status = ReadbackStatus.Correct;
        }
        else
        {
            status = countIncorrect
                ? ReadbackStatus.Incorrect
                : countMissing ? ReadbackStatus.Incomplete : ReadbackStatus.Correct;
        }

        if (strictness == ReadbackStrictness.Confirm && items.Any(i => i.NeedsConfirmation))
        {
            status = ReadbackStatus.Incomplete;
        }

        var parts = new List<string>();
        if (status == ReadbackStatus.Incorrect || status == ReadbackStatus.Incomplete)
        {
            foreach (var item in items)
            {
                var countThis = strictness switch
                {
                    ReadbackStrictness.Strict => item.Outcome == ReadbackItemOutcome.Incorrect || item.Outcome == ReadbackItemOutcome.Missing,
                    ReadbackStrictness.Standard => item.IsCritical || item.Outcome == ReadbackItemOutcome.Incorrect,
                    ReadbackStrictness.Confirm => item.IsCritical || item.Outcome == ReadbackItemOutcome.Incorrect,
                    _ => item.IsCritical
                };
                if (!countThis) continue;
                if (strictness == ReadbackStrictness.Confirm && item.NeedsConfirmation)
                    parts.Add($"{item.Label}复诵接近正确（听到“{item.Heard ?? "无"}”，应为“{item.Expected}”），请确认。");
                else if (item.Outcome == ReadbackItemOutcome.Incorrect)
                    parts.Add($"{item.Label}复诵错误：应读“{item.Expected}”，实际听到“{item.Heard ?? "无"}”。");
                else if (item.Outcome == ReadbackItemOutcome.Missing && (strictness != ReadbackStrictness.Relaxed || status == ReadbackStatus.Incomplete))
                    parts.Add($"{item.Label}未复诵：应读“{item.Expected}”。");
            }
            if (parts.Count == 0)
                parts.Add("未听到任何关键复诵项，请重新复诵。");
        }

        var correctCount = items.Count(i => i.Outcome == ReadbackItemOutcome.Correct);
        var fraction = items.Count == 0 ? 0d : (double)correctCount / items.Count;
        return new ReadbackEvaluation
        {
            Status = status,
            Items = items,
            CorrectionText = status == ReadbackStatus.Correct ? "复诵正确。" : string.Join(" ", parts),
            Confidence = Math.Round(Math.Clamp(0.4 * 0.95 + 0.6 * fraction, 0d, 1d), 3),
            NeedsConfirmation = strictness == ReadbackStrictness.Confirm && items.Any(i => i.NeedsConfirmation)
        };
    }

    public static string DescribeInstruction(ReadbackInstruction instruction)
    {
        var clauses = new List<string>();
        var hold = instruction.HoldShortPoint?.Trim();
        if (!string.IsNullOrWhiteSpace(instruction.TaxiRoute))
        {
            var tokens = ExtractTaxiTokens(instruction.TaxiRoute);
            var taxi = $"沿 {string.Join("、", tokens)} 滑行道滑行";
            if (!string.IsNullOrWhiteSpace(hold)) taxi += $"至 {hold} 等待";
            else if (!string.IsNullOrWhiteSpace(instruction.Runway)) taxi += $"至 跑道 {NormalizeRunway(instruction.Runway)} 等待";
            clauses.Add(taxi);
        }
        else if (!string.IsNullOrWhiteSpace(hold))
        {
            clauses.Add($"在 {hold} 等待");
        }
        else if (!string.IsNullOrWhiteSpace(instruction.Runway))
        {
            clauses.Add($"跑道 {NormalizeRunway(instruction.Runway)}");
        }

        if (instruction.AltitudeFeet is int feet)
            clauses.Add($"保持高度 {feet} 英尺（约 {Math.Round(feet * 0.3048)} 米）");
        if (instruction.HeadingDegrees is int heading)
            clauses.Add($"航向 {NormalizeHeading(heading):000}");
        if (instruction.SpeedKnots is int speed)
            clauses.Add($"速度 {speed} 节");

        var body = clauses.Count == 0 ? "（无待复诵项目）" : string.Join("，", clauses);
        return string.IsNullOrWhiteSpace(instruction.Callsign)
            ? body + "。"
            : $"{instruction.Callsign.Trim().ToUpperInvariant()}，{body}。";
    }

    public static string NormalizeRunway(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var match = Regex.Match(value, @"(\d{1,2})\s*(L|R|C|左|右|中)?", RegexOptions.IgnoreCase);
        if (!match.Success) return value.Trim().ToUpperInvariant();
        var number = match.Groups[1].Value.PadLeft(2, '0');
        var letter = match.Groups[2].Value.ToUpperInvariant() switch
        {
            "左" => "L",
            "右" => "R",
            "中" => "C",
            var other => other
        };
        return number + letter;
    }

    public static int NormalizeHeading(int heading)
    {
        var normalized = heading % 360;
        return normalized < 0 ? normalized + 360 : normalized;
    }

    private static int CircularDifference(int a, int b)
    {
        var diff = Math.Abs(NormalizeHeading(a) - NormalizeHeading(b));
        return Math.Min(diff, 360 - diff);
    }

    private static string? ExtractCallsign(string text, out bool loose)
    {
        loose = false;
        var match = CallsignToken.Match(text);
        if (match.Success) return match.Value;
        var looseMatch = CallsignTokenLoose.Match(text);
        if (looseMatch.Success)
        {
            loose = true;
            return Compact(looseMatch.Value);
        }
        return null;
    }

    private static string? ExtractRunway(string text)
    {
        var match = RunwayPattern.Match(text);
        if (match.Success) return NormalizeRunway(match.Groups[1].Value + match.Groups[2].Value);
        var loose = RunwayLoose.Match(text);
        return loose.Success ? NormalizeRunway(loose.Value) : null;
    }

    private static ReadbackItemOutcome CompareRunway(string expected, string? heard)
    {
        if (heard is null) return ReadbackItemOutcome.Missing;
        return string.Equals(expected, heard, StringComparison.OrdinalIgnoreCase)
            ? ReadbackItemOutcome.Correct
            : ReadbackItemOutcome.Incorrect;
    }

    private static double? ExtractAltitudeFeet(string text)
    {
        var fl = FlPattern.Match(text);
        if (fl.Success && double.TryParse(fl.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var flValue))
            return flValue * 100d;

        var metric = MetricShortPattern.Match(text);
        if (metric.Success && double.TryParse(metric.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var metricDigits))
        {
            var metres = metric.Groups[1].Value.Length <= 4 ? metricDigits * 10d : metricDigits;
            return metres * MetresToFeet;
        }

        var metresMatch = MetricSuffixPattern.Match(text);
        if (metresMatch.Success && double.TryParse(metresMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var metres2))
            return metres2 * MetresToFeet;

        var feetMatch = FeetSuffixPattern.Match(text);
        if (feetMatch.Success && double.TryParse(feetMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var feet))
            return feet;

        var keyword = AltitudeKeywordPattern.Match(text);
        if (keyword.Success && double.TryParse(keyword.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var keywordValue))
            return keywordValue;

        return null;
    }

    private static int? ExtractHeading(string text)
    {
        var match = HeadingPattern.Match(text);
        if (!match.Success) match = HeadingSuffixPattern.Match(text);
        return match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static int? ExtractSpeed(string text)
    {
        var match = SpeedPattern.Match(text);
        if (!match.Success) match = SpeedSuffixPattern.Match(text);
        return match.Success && int.TryParse(match.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static List<string> ExtractTaxiTokens(string value) =>
        TaxiToken.Matches(value).Select(m => m.Value.ToUpperInvariant()).ToList();

    private static List<string> ExtractTaxiTokensFromReadback(string text)
    {
        var trimmed = text.Trim();
        var start = trimmed.IndexOfAny(new[] { '沿', '经', '走' });
        if (start < 0) return new List<string>();
        var rest = trimmed[(start + 1)..];
        var cut = rest.IndexOfAny(new[] { '，', ',', '。', '.', '；', ';' });
        if (cut >= 0) rest = rest[..cut];
        var stop = Regex.Match(rest, @"滑行道|滑行|滑|前往|到|等待|$");
        if (stop.Success && stop.Index > 0) rest = rest[..stop.Index];
        return TaxiToken.Matches(rest).Select(m => m.Value.ToUpperInvariant()).ToList();
    }

    private static bool IsHoldShortReadback(string text, string expected, out string? heard)
    {
        var match = HoldShortHeardPattern.Match(text);
        heard = match.Success ? match.Value.Trim() : (text.Contains("等待") ? "等待" : null);
        var compactText = Compact(text);
        var compactExpected = Compact(expected)
            .Replace("外等待", string.Empty, StringComparison.Ordinal)
            .Replace("等待", string.Empty, StringComparison.Ordinal);
        if (compactExpected.Length > 0 && compactText.Contains(compactExpected, StringComparison.OrdinalIgnoreCase))
            return true;
        if (expected.Contains("跑道", StringComparison.Ordinal) && compactText.Contains("跑道外等待", StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    private static string Compact(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            if (char.IsWhiteSpace(ch)) continue;
            builder.Append(char.ToUpperInvariant(ch));
        }
        return builder.ToString();
    }
}
