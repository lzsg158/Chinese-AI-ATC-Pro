using System.Text;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 口误/填充词过滤（参考 LocalTC、WilcoATC 的口语容错思路）：
/// 去掉独立填充词（um/uh/er…）与中文语气填充词，折叠紧邻重复词与结巴开头。
/// 只改表层文本，不改语义，不猜测缺失内容。
/// </summary>
public sealed class DisfluencyFilter
{
    private static readonly HashSet<string> Fillers = new(StringComparer.OrdinalIgnoreCase)
    {
        "um", "uh", "er", "ah", "erm", "hmm", "hm", "mmm"
    };

    private static readonly char[] SurroundPunctuation = [',', '.', '!', '?', ';', ':', '，', '。', '！', '？', '；', '：', '…'];

    private static readonly string[] ChineseFillers = ["嗯", "呃", "额"];

    public DisfluencyFilterResult Filter(string? text)
    {
        var input = text ?? string.Empty;
        if (input.Trim().Length == 0)
            return new DisfluencyFilterResult(input, false, Array.Empty<string>(), 0);

        var removed = new List<string>();
        var collapsed = 0;

        var parts = Regex.Split(input, @"(\s+)");
        var output = new List<string>();
        string? previousWord = null;

        foreach (var part in parts)
        {
            if (part.Length == 0) continue;
            if (char.IsWhiteSpace(part[0]))
            {
                output.Add(part);
                continue;
            }

            var core = part.Trim(SurroundPunctuation);
            if (Fillers.Contains(core))
            {
                removed.Add(core.ToLowerInvariant());
                continue;
            }

            var lowered = core.ToLowerInvariant();
            if (previousWord is not null && lowered == previousWord && lowered.Length > 0)
            {
                collapsed++;
                continue;
            }

            output.Add(part);
            previousWord = lowered;
        }

        var result = string.Concat(output);
        result = Regex.Replace(result, @"[ \t]{2,}", " ").Trim();

        foreach (var filler in ChineseFillers)
        {
            var pattern = $@"(^|[\s，,。.!?;；:：]){Regex.Escape(filler)}(?=[\s，,。.!?;；:：]|$)";
            var replaced = Regex.Replace(result, pattern, match =>
            {
                removed.Add(filler);
                return match.Groups[1].Value;
            });
            result = replaced;
        }

        result = Regex.Replace(result, @"[ \t]{2,}", " ").Trim();
        return new DisfluencyFilterResult(result, !string.Equals(result, input, StringComparison.Ordinal), removed, collapsed);
    }
}
