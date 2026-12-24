using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Validates pilot-entered takeoff performance speeds. Missing values are allowed and
/// deliberately skip their corresponding callouts; no value is ever inferred from an aircraft
/// type or an unvalidated table.
/// </summary>
public static class TakeoffPerformanceValidator
{
    public const double MinimumVSpeedsKnots = 40;
    public const double MaximumVSpeedsKnots = 250;
    private const double SpeedToleranceKnots = 0.01;

    public static TakeoffPerformanceValidation Validate(TakeoffPerformanceProfile? profile)
    {
        var issues = new List<string>();
        if (profile is null)
        {
            issues.Add("未提供起飞性能数据。");
            return new TakeoffPerformanceValidation(false, null, null, null, issues);
        }

        if (!Enum.IsDefined(profile.Source))
            issues.Add("起飞性能数据来源无效。");
        else if (profile.Source != TakeoffPerformanceSource.PilotInput)
            issues.Add("已验证机型性能数据适配器尚未接入，只接受飞行员输入。");

        if (!Enum.IsDefined(profile.Unit))
            issues.Add("速度单位无效。");
        if (!profile.PilotConfirmed)
            issues.Add("必须由飞行员确认输入的性能数据。");

        var unitValid = Enum.IsDefined(profile.Unit);
        var v1 = Convert(profile.V1, "V1", profile.Unit, unitValid, issues);
        var vr = Convert(profile.Vr, "VR", profile.Unit, unitValid, issues);
        var v2 = Convert(profile.V2, "V2", profile.Unit, unitValid, issues);

        CheckOrder(v1, vr, "V1", "VR", issues);
        CheckOrder(vr, v2, "VR", "V2", issues);
        if (vr is null)
            CheckOrder(v1, v2, "V1", "V2", issues);

        return new TakeoffPerformanceValidation(issues.Count == 0, v1, vr, v2, issues);
    }

    private static double? Convert(
        double? value,
        string name,
        TakeoffSpeedUnit unit,
        bool unitValid,
        ICollection<string> issues)
    {
        if (value is null)
            return null;

        if (!double.IsFinite(value.Value))
        {
            issues.Add($"{name} 必须是有限的数值。");
            return null;
        }
        if (!unitValid)
            return null;

        var knots = unit == TakeoffSpeedUnit.KilometersPerHour
            ? value.Value / 1.852
            : value.Value;
        if (knots < MinimumVSpeedsKnots || knots > MaximumVSpeedsKnots)
        {
            issues.Add($"{name} 必须在 {MinimumVSpeedsKnots:0}–{MaximumVSpeedsKnots:0} 节之间。");
            return null;
        }

        return knots;
    }

    private static void CheckOrder(
        double? lower,
        double? upper,
        string lowerName,
        string upperName,
        ICollection<string> issues)
    {
        if (lower is null || upper is null)
            return;
        if (lower.Value > upper.Value + SpeedToleranceKnots)
            issues.Add($"{lowerName} 不能大于 {upperName}。");
    }
}
