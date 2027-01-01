using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 模板化快速回复：用预置模板替代 LLM 生成常见应答（复诵正确、收到、稍等等）。
/// 移植自 OpenFrequency core/quick_reply.py（MIT）。与上游一致，自动匹配只对
/// acknowledgement 类模板生效，实质性许可仍必须由确定性 ATC 引擎或 LLM 给出。
/// </summary>
public sealed class QuickReplyEngine
{
    private static readonly Regex PlaceholderRegex = new(@"\{(\w+)\}", RegexOptions.Compiled);
    private static readonly Regex CjkRegex = new(@"[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff]", RegexOptions.Compiled);
    private static readonly Regex WindRegex = new(@"\b(\d{3})(\d{2,3})(?:G\d+)?KT\b", RegexOptions.Compiled);
    private static readonly string[] RoleKeys =
    {
        "Ground", "Tower", "Approach", "Departure", "Center", "Clearance Delivery", "Unicom", "Emergency"
    };
    private static readonly HashSet<string> AutoMatchCategories = new(StringComparer.OrdinalIgnoreCase) { "acknowledgement" };

    private readonly List<QuickReplyTemplate> _templates;
    private readonly Dictionary<string, QuickReplyTemplate> _byId;
    private readonly Dictionary<string, QuickReplyCategory> _categories;

    /// <summary>默认从嵌入资源加载模板；传入 JSON 可替换（测试或用户自定义）。</summary>
    public QuickReplyEngine(string? templatesJson = null)
    {
        var json = templatesJson ?? ReadEmbeddedTemplates();
        (_templates, _categories) = Parse(json);
        _byId = new Dictionary<string, QuickReplyTemplate>(StringComparer.OrdinalIgnoreCase);
        foreach (var template in _templates)
        {
            _byId[template.Id] = template;
        }
    }

    public IReadOnlyList<QuickReplyTemplate> AllTemplates => _templates;

    public IReadOnlyDictionary<string, QuickReplyCategory> Categories => _categories;

    public IReadOnlyList<QuickReplyTemplate> TemplatesForRole(string role)
    {
        var roleKey = ExtractRoleKey(role);
        return _templates
            .Where(t => t.Roles.Any(r => r.Contains(roleKey, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    public QuickReplyRenderResult? Render(
        string templateId,
        IReadOnlyDictionary<string, string?> context,
        string language = "en")
    {
        if (string.IsNullOrWhiteSpace(templateId) || !_byId.TryGetValue(templateId, out var template))
        {
            return null;
        }

        var lang = NormalizeLanguage(language);
        var raw = (lang switch
        {
            "zh" => template.TemplateZh,
            "ja" => template.TemplateJa,
            _ => null
        }) ?? template.TemplateEn;
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        var missing = new List<string>();
        var text = PlaceholderRegex.Replace(raw, match =>
        {
            var key = match.Groups[1].Value;
            string? value = context.TryGetValue(key, out var v) ? v : null;
            if (string.IsNullOrWhiteSpace(value))
            {
                missing.Add(key);
                return "[" + key + "]";
            }

            if (lang == "en" && key.Equals("qnh", StringComparison.OrdinalIgnoreCase))
            {
                return FormatQnhRadioWords(value);
            }

            return value;
        });

        return new QuickReplyRenderResult
        {
            TemplateId = template.Id,
            Label = (lang == "zh" ? template.LabelZh : null) ?? template.Label,
            Text = text,
            Language = lang,
            MissingVariables = missing.Distinct(StringComparer.Ordinal).ToList()
        };
    }

    public QuickReplyRenderResult? AutoMatch(
        string pilotText,
        string role,
        IReadOnlyDictionary<string, string?> context,
        string language = "en")
    {
        var pilot = (pilotText ?? string.Empty).Trim();
        var lower = pilot.ToLowerInvariant();
        var isChinese = CjkRegex.IsMatch(pilot);
        var lang = isChinese ? "zh" : NormalizeLanguage(language);
        var roleKey = ExtractRoleKey(role);

        foreach (var template in _templates)
        {
            if (!AutoMatchCategories.Contains(template.Category))
            {
                continue;
            }

            if (!template.Roles.Any(r => r.Contains(roleKey, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var triggers = isChinese
                ? template.TriggersZh.Concat(template.Triggers).ToList()
                : template.Triggers;
            if (triggers.Count > 0 && !triggers.Any(kw => lower.Contains(kw.ToLowerInvariant())))
            {
                continue;
            }

            var rendered = Render(template.Id, context, lang);
            if (rendered is not null)
            {
                return rendered;
            }
        }

        return null;
    }

    public static string ExtractRoleKey(string role)
    {
        var value = role ?? string.Empty;
        foreach (var key in RoleKeys)
        {
            if (value.Contains(key, StringComparison.OrdinalIgnoreCase))
            {
                return key;
            }
        }

        return value;
    }

    public static string NormalizeLanguage(string? language)
    {
        var lang = (language ?? "en").Trim().ToLowerInvariant();
        if (lang.StartsWith("zh", StringComparison.Ordinal))
        {
            return "zh";
        }

        if (lang.StartsWith("ja", StringComparison.Ordinal) || lang.StartsWith("jp", StringComparison.Ordinal))
        {
            return "ja";
        }

        return "en";
    }

    /// <summary>把气压值逐位读成英文无线电数字（1013 → one zero one tree）。</summary>
    public static string FormatQnhRadioWords(string? value)
    {
        var raw = value ?? string.Empty;
        var digits = Regex.Replace(raw, @"\D+", string.Empty);
        if (digits.Length == 0)
        {
            return raw;
        }

        return string.Join(' ', digits.Select(ch => ch switch
        {
            '0' => "zero",
            '1' => "one",
            '2' => "two",
            '3' => "tree",
            '4' => "four",
            '5' => "fife",
            '6' => "six",
            '7' => "seven",
            '8' => "eight",
            '9' => "niner",
            _ => ch.ToString()
        }));
    }

    /// <summary>从 METAR 片段提取地面风（"31008KT" → "310 at 8"）。</summary>
    public static string? ExtractWind(string? metar)
    {
        if (string.IsNullOrWhiteSpace(metar))
        {
            return null;
        }

        var match = WindRegex.Match(metar);
        return match.Success ? $"{match.Groups[1].Value} at {match.Groups[2].Value}" : null;
    }

    private static string ReadEmbeddedTemplates()
    {
        var assembly = typeof(QuickReplyEngine).Assembly;
        var name = assembly.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith("quick-reply-templates.json", StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            return "{\"templates\":[],\"categories\":{}}";
        }

        using var stream = assembly.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static (List<QuickReplyTemplate>, Dictionary<string, QuickReplyCategory>) Parse(string json)
    {
        var templates = new List<QuickReplyTemplate>();
        var categories = new Dictionary<string, QuickReplyCategory>(StringComparer.OrdinalIgnoreCase);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (root.TryGetProperty("categories", out var categoryElement) && categoryElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in categoryElement.EnumerateObject())
            {
                var value = prop.Value;
                categories[prop.Name] = new QuickReplyCategory
                {
                    Label = GetString(value, "label"),
                    LabelZh = GetNullableString(value, "label_zh"),
                    Color = GetString(value, "color")
                };
            }
        }

        if (root.TryGetProperty("templates", out var templateElement) && templateElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in templateElement.EnumerateArray())
            {
                templates.Add(new QuickReplyTemplate
                {
                    Id = GetString(item, "id"),
                    Label = GetString(item, "label"),
                    LabelZh = GetNullableString(item, "label_zh"),
                    Category = GetString(item, "category"),
                    Roles = GetStringArray(item, "roles"),
                    Triggers = GetStringArray(item, "triggers"),
                    TriggersZh = GetStringArray(item, "triggers_zh"),
                    TemplateEn = GetString(item, "template_en"),
                    TemplateZh = GetNullableString(item, "template_zh"),
                    TemplateJa = GetNullableString(item, "template_ja"),
                    Variables = GetStringArray(item, "variables")
                });
            }
        }

        return (templates, categories);
    }

    private static string GetString(JsonElement element, string property) =>
        GetNullableString(element, property) ?? string.Empty;

    private static string? GetNullableString(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static IReadOnlyList<string> GetStringArray(JsonElement element, string property)
    {
        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(property, out var value) ||
            value.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        var list = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var text = item.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    list.Add(text);
                }
            }
        }

        return list;
    }
}
