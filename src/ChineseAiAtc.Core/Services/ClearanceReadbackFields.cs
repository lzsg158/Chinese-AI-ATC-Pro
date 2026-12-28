using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Protected fields for the four currently supported, text-only clearances.</summary>
internal static class ClearanceReadbackFields
{
    public static string? TypeName(AtcPhraseologyScenario? scenario) => scenario switch
    {
        AtcPhraseologyScenario.PushbackInstruction => "推出",
        AtcPhraseologyScenario.TaxiInstruction => "滑行",
        AtcPhraseologyScenario.TakeoffInstruction => "起飞",
        AtcPhraseologyScenario.LandingInstruction => "着陆",
        _ => null
    };

    public static ReadbackInstruction? FromAuthorized(AtcPhraseologyResult result, string approvalId)
    {
        if (!result.SafetyNote.IsClearanceAuthorized || result.AuthorizedValues is not { } values
            || TypeName(result.Scenario) is null)
            return null;
        return new ReadbackInstruction
        {
            Callsign = result.Callsign, ClearanceApprovalId = approvalId,
            ClearanceScenario = result.Scenario, Runway = values.Runway,
            TaxiRoute = values.TaxiRoute, HoldShortPoint = values.HoldShortPoint,
            AltitudeFeet = values.AssignedAltitudeFeet ?? values.InitialAltitudeFeet,
            HeadingDegrees = values.AssignedHeadingDegrees, SpeedKnots = values.AssignedSpeedKnots
        };
    }

    public static bool IsValid(ReadbackInstruction instruction) =>
        AtcPhraseologyApprovalAudit.IsValidApprovalId(instruction.ClearanceApprovalId)
        && TypeName(instruction.ClearanceScenario) is not null
        && (instruction.ClearanceScenario switch
        {
            AtcPhraseologyScenario.PushbackInstruction => instruction.Runway is null
                && instruction.TaxiRoute is null && instruction.HoldShortPoint is null,
            AtcPhraseologyScenario.TaxiInstruction => !string.IsNullOrWhiteSpace(instruction.Runway)
                && ValidText(instruction.TaxiRoute) && ValidText(instruction.HoldShortPoint),
            _ => !string.IsNullOrWhiteSpace(instruction.Runway)
                && instruction.TaxiRoute is null && instruction.HoldShortPoint is null
        });

    private static bool ValidText(string? value) => !string.IsNullOrWhiteSpace(value)
        && value.Length <= 128 && !value.Any(char.IsControl);

    // Only explicit positive readback clauses count. A request, denial, or a
    // substring embedded in unrelated text is never an acknowledgement.
    public static (string? Type, string? Route, string? Hold) Parse(string? message)
    {
        var types = new List<string>();
        var routes = new List<string>();
        var holds = new List<string>();
        var conflicting = false;
        foreach (var raw in Regex.Split(message ?? "", "[，,。；;!?！？\\r\\n]+"))
        {
            var clause = raw.Trim();
            if (clause.Length == 0) continue;
            var taxi = Regex.Match(clause, @"^沿(?<route>.+?)滑行至(?<hold>.+?)等待$");
            if (taxi.Success)
            {
                types.Add("滑行");
                routes.Add(taxi.Groups["route"].Value.Trim());
                holds.Add(taxi.Groups["hold"].Value.Trim());
                continue;
            }
            var route = Regex.Match(clause, @"^滑行道\s*(?<value>.+)$");
            if (route.Success) { routes.Add(route.Groups["value"].Value.Trim()); continue; }
            var hold = Regex.Match(clause, @"^等待点\s*(?<value>.+)$");
            if (hold.Success) { holds.Add(hold.Groups["value"].Value.Trim()); continue; }
            var type = clause switch
            {
                "推出" or "可以推出" or "推出许可" => "推出",
                "滑行" or "可以滑行" or "滑行许可" => "滑行",
                "起飞" or "可以起飞" or "起飞许可" => "起飞",
                "着陆" or "可以着陆" or "着陆许可" or "落地" => "着陆",
                _ => null
            };
            if (type is not null) types.Add(type);
            else if (clause != "推出后等待滑行指令"
                && new[] { "推出", "滑行", "起飞", "着陆", "落地", "取消", "拒绝", "不能", "不可以" }.Any(clause.Contains))
                conflicting = true;
        }
        return (conflicting ? "不明确或冲突" : Unique(types), Unique(routes), Unique(holds));
    }

    internal static string NormalizeRoute(string value) =>
        Regex.Replace(value.Trim(), @"\s+", " ").ToUpperInvariant();

    private static string? Unique(List<string> values)
    {
        if (values.Count == 0) return null;
        var normalized = values.Select(value =>
            NormalizeRoute(value)).Distinct().ToArray();
        return normalized.Length == 1 ? values[0] : "不明确或冲突";
    }
}
