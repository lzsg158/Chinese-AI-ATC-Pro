using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 个人关键词词表与误听纠正（参考 LocalTC spoken_words、WilcoATC 术语自学习思路）。
/// 只把口头说法归一为标准关键词，不做语义判定。
/// </summary>
public sealed class PersonalKeywordVocabulary
{
    private readonly Dictionary<string, string> _keywords = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _corrections = new(StringComparer.OrdinalIgnoreCase);

    public PersonalKeywordVocabulary(bool includeDefaults = true)
    {
        if (!includeDefaults) return;
        Add("roger", "got it");
        Add("wilco", "will comply");
        Add("affirm", "yes");
        Add("negative", "no");
        Add("standby", "hold on", "wait");
        Add("say again", "repeat");
        Add("unable", "cannot comply");
        Add("line up and wait", "position and hold");
    }

    public void Add(string canonical, params string[] keywords)
    {
        if (string.IsNullOrWhiteSpace(canonical)) return;
        foreach (var keyword in keywords)
        {
            var key = NormalizePhrase(keyword);
            if (key.Length > 0) _keywords[key] = canonical.Trim().ToLowerInvariant();
        }
    }

    public void Remove(string keyword)
    {
        var key = NormalizePhrase(keyword);
        if (key.Length > 0) _keywords.Remove(key);
    }

    public void AddCorrection(string heard, string means)
    {
        var key = NormalizePhrase(heard);
        if (key.Length > 0 && !string.IsNullOrWhiteSpace(means)) _corrections[key] = means.Trim();
    }

    public void RemoveCorrection(string heard)
    {
        var key = NormalizePhrase(heard);
        if (key.Length > 0) _corrections.Remove(key);
    }

    public IReadOnlyCollection<string> Keywords => _keywords.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();

    public IReadOnlyCollection<string> CanonicalWords =>
        _keywords.Values.Distinct(StringComparer.Ordinal).OrderBy(v => v, StringComparer.Ordinal).ToArray();

    public IReadOnlyCollection<string> Corrections => _corrections.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();

    /// <summary>先套用误听纠正，再把关键词替换为标准说法。</summary>
    public string Normalize(string? transcript)
    {
        if (string.IsNullOrWhiteSpace(transcript)) return string.Empty;
        var text = ReplacePhrases(transcript, _corrections);
        text = ReplacePhrases(text, _keywords);
        return text.Trim();
    }

    public KeywordMatch? Match(string? transcript)
    {
        if (string.IsNullOrWhiteSpace(transcript)) return null;
        var text = transcript.Trim();
        foreach (var key in _corrections.Keys.OrderByDescending(k => k.Length))
        {
            if (ContainsPhrase(text, key)) return new KeywordMatch(_corrections[key], key, true);
        }
        foreach (var key in _keywords.Keys.OrderByDescending(k => k.Length))
        {
            if (ContainsPhrase(text, key)) return new KeywordMatch(_keywords[key], key, false);
        }
        return null;
    }

    private static string NormalizePhrase(string? value) =>
        Regex.Replace(value ?? string.Empty, @"\s+", " ").Trim().ToLowerInvariant();

    private static string ReplacePhrases(string text, Dictionary<string, string> map)
    {
        var result = text;
        foreach (var key in map.Keys.OrderByDescending(k => k.Length))
        {
            result = ReplacePhrase(result, key, map[key]);
        }
        return result;
    }

    private static string ReplacePhrase(string text, string phrase, string replacement)
    {
        var pattern = BuildPattern(phrase);
        return Regex.Replace(text, pattern, _ => replacement, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static bool ContainsPhrase(string text, string phrase) =>
        Regex.IsMatch(text, BuildPattern(phrase), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string BuildPattern(string phrase)
    {
        var escaped = Regex.Escape(phrase);
        var asciiWord = phrase.Length > 0 && phrase[0] < 128 && char.IsLetterOrDigit(phrase[0]);
        return asciiWord ? $@"(?<![\w]){escaped}(?![\w])" : escaped;
    }
}
