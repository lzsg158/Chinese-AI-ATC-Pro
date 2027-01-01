using System.Globalization;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 从管制指令中提取“指令卡”（移植 OpenFrequency core/instruction_extractor.py，MIT）。
/// 纯文本规则，不含任何模型调用。
/// </summary>
public static class AtcInstructionExtractor
{
    private const RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly HashSet<string> TaxiStopWords = new(StringComparer.Ordinal)
    {
        "TO", "VIA", "RUNWAY", "HOLD", "SHORT", "OF", "CONTACT", "ON",
        "TAXI", "CLEARED", "CLIMB", "DESCEND", "MAINTAIN", "HEADING",
        "SPEED", "QNH", "ALTIMETER", "SQUAWK", "ILS", "VISUAL", "APPROACH",
    };

    private static readonly Regex TaxiTokenLetter = new(@"^[A-Z][0-9A-Z]{0,2}$", RegexOptions.CultureInvariant);
    private static readonly Regex TaxiTokenRunway = new(@"^[0-9]{1,2}[LRC]?$", RegexOptions.CultureInvariant);

    /// <summary>按高度→航向→速度→气压→进近→频率→应答机→滑行的顺序提取，并按 (类型, 值) 去重。</summary>
    public static IReadOnlyList<AtcInstructionCard> Extract(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Array.Empty<AtcInstructionCard>();
        }

        string trimmed = text.Trim();
        string lower = trimmed.ToLowerInvariant();
        var cards = new List<AtcInstructionCard>();

        AddAltitude(cards, lower);
        AddHeading(cards, lower);
        AddSpeed(cards, lower);
        AddQnh(cards, lower);
        AddApproach(cards, lower);
        AddFrequency(cards, lower);
        AddSquawk(cards, lower);
        AddTaxi(cards, trimmed);

        var deduped = new List<AtcInstructionCard>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (AtcInstructionCard card in cards)
        {
            if (seen.Add(card.Type + "|" + card.Value))
            {
                deduped.Add(card);
            }
        }

        return deduped;
    }

    private static void AddAltitude(List<AtcInstructionCard> cards, string text)
    {
        // 中国米制高度层：M840 / M8400 / 8400M / 8400米；三位数缩写 ×10 为米。
        Match metric = Regex.Match(text, @"\b(?:m(\d{3,5})|(\d{3,5})[m米])\b", Opts);
        if (metric.Success)
        {
            string raw = metric.Groups[1].Success ? metric.Groups[1].Value : metric.Groups[2].Value;
            int value = int.Parse(raw, CultureInfo.InvariantCulture);
            int metres = value < 1000 ? value * 10 : value;
            cards.Add(new AtcInstructionCard
            {
                Type = "ALT",
                Value = "M" + (metres / 10).ToString(CultureInfo.InvariantCulture),
                Label = "Altitude (米)"
            });
            return;
        }

        Match fl = Regex.Match(text, @"\b(?:fl|flight level)\s?(\d{2,3})\b", Opts);
        if (fl.Success)
        {
            cards.Add(new AtcInstructionCard { Type = "ALT", Value = "FL" + fl.Groups[1].Value, Label = "Altitude" });
            return;
        }

        Match plain = Regex.Match(text,
            @"\b(?:climb(?: and maintain)?|descend(?: and maintain)?|maintain|altitude)\s+(?:to\s+)?(\d{3,5})\b", Opts);
        if (plain.Success)
        {
            int value = int.Parse(plain.Groups[1].Value, CultureInfo.InvariantCulture);
            if (value < 600)
            {
                value *= 100;
            }

            cards.Add(new AtcInstructionCard
            {
                Type = "ALT",
                Value = value.ToString(CultureInfo.InvariantCulture),
                Label = "Altitude"
            });
        }
    }

    private static void AddHeading(List<AtcInstructionCard> cards, string text)
    {
        Match match = Regex.Match(text, @"\b(?:fly heading|heading|turn (?:left|right) heading)\s+(\d{2,3})\b", Opts);
        if (match.Success)
        {
            int heading = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) % 360;
            cards.Add(new AtcInstructionCard
            {
                Type = "HDG",
                Value = heading.ToString("000", CultureInfo.InvariantCulture),
                Label = "Heading"
            });
        }
    }

    private static void AddSpeed(List<AtcInstructionCard> cards, string text)
    {
        Match match = Regex.Match(text,
            @"\b(?:maintain speed|speed|reduce speed to|increase speed to|keep speed)\s+(\d{2,3})\b", Opts);
        if (match.Success)
        {
            cards.Add(new AtcInstructionCard { Type = "SPD", Value = match.Groups[1].Value, Label = "Speed" });
        }
    }

    private static void AddQnh(List<AtcInstructionCard> cards, string text)
    {
        Match qnh = Regex.Match(text, @"\bqnh\s+(\d{3,4}(?:\.\d+)?)\b", Opts);
        if (qnh.Success)
        {
            cards.Add(new AtcInstructionCard { Type = "QNH", Value = qnh.Groups[1].Value, Label = "QNH" });
        }

        Match altim = Regex.Match(text, @"\baltimeter\s+(\d{2}\.\d{2})\b", Opts);
        if (altim.Success)
        {
            cards.Add(new AtcInstructionCard { Type = "ALTIM", Value = altim.Groups[1].Value, Label = "Altimeter" });
        }
    }

    private static void AddApproach(List<AtcInstructionCard> cards, string text)
    {
        Match cleared = Regex.Match(text,
            @"\b(cleared (?:ils|rnav|visual|vor|loc|ndb)[\w\s/-]*?approach(?: runway)?\s*([0-9]{1,2}[lrc]?))", Opts);
        if (cleared.Success)
        {
            cards.Add(new AtcInstructionCard
            {
                Type = "APP",
                Value = CleanApproach(cleared.Groups[1].Value),
                Label = "Approach"
            });
            return;
        }

        Match plain = Regex.Match(text,
            @"\b((?:ils|rnav|visual|vor|loc|ndb)\s+(?:runway\s+)?[0-9]{1,2}[lrc]?\s+approach)\b", Opts);
        if (plain.Success)
        {
            cards.Add(new AtcInstructionCard
            {
                Type = "APP",
                Value = CleanApproach(plain.Groups[1].Value),
                Label = "Approach"
            });
        }
    }

    private static void AddFrequency(List<AtcInstructionCard> cards, string text)
    {
        if (!text.Contains("contact", StringComparison.Ordinal)
            && !text.Contains("frequency", StringComparison.Ordinal)
            && !text.Contains("monitor", StringComparison.Ordinal)
            && !text.Contains("switch", StringComparison.Ordinal))
        {
            return;
        }

        Match match = Regex.Match(text, @"\b(1[1-3][0-9]\.\d{2,3})\b", Opts);
        if (match.Success)
        {
            double freq = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            cards.Add(new AtcInstructionCard
            {
                Type = "FREQ",
                Value = freq.ToString("0.000", CultureInfo.InvariantCulture),
                Label = "Frequency"
            });
        }
    }

    private static void AddSquawk(List<AtcInstructionCard> cards, string text)
    {
        Match match = Regex.Match(text, @"\bsquawk\s+(\d{4})\b", Opts);
        if (match.Success)
        {
            cards.Add(new AtcInstructionCard { Type = "SQ", Value = match.Groups[1].Value, Label = "Squawk" });
        }
    }

    private static void AddTaxi(List<AtcInstructionCard> cards, string text)
    {
        if (!text.Contains("taxi", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Match route = Regex.Match(text,
            @"\bvia\s+(.+?)(?:\.|, hold short| hold short| runway| contact|$)", Opts);
        if (!route.Success)
        {
            return;
        }

        var tokens = new List<string>();
        foreach (string raw in Regex.Split(route.Groups[1].Value, @"[\s,]+"))
        {
            string clean = raw.Trim().Trim('.').ToUpperInvariant();
            if (clean.Length == 0 || TaxiStopWords.Contains(clean))
            {
                continue;
            }

            if (TaxiTokenLetter.IsMatch(clean) || TaxiTokenRunway.IsMatch(clean))
            {
                tokens.Add(clean);
            }
        }

        if (tokens.Count > 0)
        {
            cards.Add(new AtcInstructionCard
            {
                Type = "TAXI",
                Value = string.Join(" ", tokens.Take(12)),
                Label = "Taxi Route"
            });
        }
    }

    private static string CleanApproach(string value)
    {
        string cleaned = Regex.Replace(value, @"\bcleared\s+", string.Empty, Opts);
        cleaned = Regex.Replace(cleaned, @"\s+", " ").Trim();
        return cleaned.ToUpperInvariant();
    }
}
