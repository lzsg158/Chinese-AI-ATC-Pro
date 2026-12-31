using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>One observed simulator restriction, normalized to feet or indicated knots.
/// A null restriction means unknown, unlike Kind=None which explicitly means no restriction.</summary>
public enum ProcedureLimitKind { None, At, AtOrAbove, AtOrBelow, Between }
public sealed record ProcedureLimit(ProcedureLimitKind Kind, double? Minimum, double? Maximum)
{
    public static ProcedureLimit? FromSdk(int? descriptor, double? first, double? second, bool altitude)
    {
        // SDK ALTITUDE1/2 are metres; SPEED_LIMIT is indicated knots.
        double? Convert(double? raw)
        {
            if (raw is not double v || !double.IsFinite(v)) return null;
            if (altitude) v /= 0.3048;
            return altitude ? (v is >= -2000 and <= 100000 ? v : null)
                : (v is > 0 and <= 1500 ? v : null);
        }

        var a = Convert(first);
        var b = Convert(second);
        return descriptor switch
        {
            // A nonzero speed with no descriptor is ambiguous on legacy scenery;
            // do not invent a maximum or erase the reported speed.
            0 when altitude || first is null || first == 0 => new(ProcedureLimitKind.None, null, null),
            1 when a is not null => new(ProcedureLimitKind.At, a, a),
            2 when a is not null => new(ProcedureLimitKind.AtOrAbove, a, null),
            3 when a is not null => new(ProcedureLimitKind.AtOrBelow, null, a),
            4 when altitude && a is not null && b is not null =>
                new(ProcedureLimitKind.Between, Math.Min(a.Value,b.Value), Math.Max(a.Value,b.Value)),
            _ => null
        };
    }
}

public enum ProcedureConstraintStatus { NotRestricted, Within, Conflict, MissingPlanValue, Unverified }
public sealed record ProcedureConstraintCheck(int LegIndex, string Fix, bool IsAltitude,
    ProcedureLimit? Limit, double? PlannedValue, ProcedureConstraintStatus Status);

public sealed record ProcedureConstraintReport(bool UniquePath,
    IReadOnlyList<ProcedureConstraintCheck> Checks)
{
    /// <summary>Compatibility with the supplied OFP profile only; not clearance or FMS proof.</summary>
    public bool AllCompared => UniquePath && Checks.Count > 0
        && Checks.All(c => c.Status is ProcedureConstraintStatus.NotRestricted or ProcedureConstraintStatus.Within);

    public string Message
    {
        get
        {
            if (!UniquePath) return "未取得唯一程序航点/过渡绑定，高度与速度限制未比对。";
            string Describe(bool altitude)
            {
                var rows = Checks.Where(c => c.IsAltitude == altitude).ToArray();
                var within = rows.Count(c => c.Status == ProcedureConstraintStatus.Within);
                var conflict = rows.Count(c => c.Status == ProcedureConstraintStatus.Conflict);
                var free = rows.Count(c => c.Status == ProcedureConstraintStatus.NotRestricted);
                return $"{(altitude ? "高度" : "速度")}：符合 {within}，冲突 {conflict}，不限 {free}，未核验 {rows.Length-within-conflict-free}";
            }
            var conflicts = Checks.Where(c => c.Status == ProcedureConstraintStatus.Conflict).Take(6).Select(c =>
            {
                var unit = c.IsAltitude ? "ft" : "kt IAS";
                var limit = c.Limit!;
                var bound = limit.Kind switch
                {
                    ProcedureLimitKind.At => $"等于 {limit.Minimum:0.#}",
                    ProcedureLimitKind.AtOrAbove => $"不低于 {limit.Minimum:0.#}",
                    ProcedureLimitKind.AtOrBelow => $"不高于 {limit.Maximum:0.#}",
                    _ => $"{limit.Minimum:0.#}–{limit.Maximum:0.#}"
                };
                return $"{c.Fix}（计划 {c.PlannedValue:0.#} {unit}，游戏 {bound} {unit}）";
            });
            var details = string.Join("、", conflicts);
            return $"OFP 与游戏程序限制：{Describe(true)}；{Describe(false)}。"
                + (details.Length == 0 ? "" : $"差异：{details}。")
                + "仅比对计划值，不等于机载 FMS 限制、实飞遵守或下降许可。";
        }
    }

    public static ProcedureConstraintReport Unavailable { get; } = new(false, []);
}

/// <summary>Compares a uniquely aligned procedure path to the OFP profile.
/// Unmatched legs and non-fix-terminating constraints are never considered satisfied.</summary>
internal static class SimulatorProcedureConstraintComparer
{
    public static ProcedureConstraintReport Compare(IReadOnlyList<SimulatorProcedureLeg> path,
        IReadOnlyList<SimBriefNavlogFix> fixes, IReadOnlyList<int> legIndices)
    {
        if (path.Count == 0 || fixes.Count == 0 || fixes.Count != legIndices.Count
            || legIndices.Any(i => i < 0 || i >= path.Count)
            || legIndices.Zip(legIndices.Skip(1)).Any(p => p.First >= p.Second))
            return ProcedureConstraintReport.Unavailable;
        var matched = legIndices.Select((index, i) => (index, Fix: fixes[i])).ToDictionary(x => x.index, x => x.Fix);
        var report = new List<ProcedureConstraintCheck>(path.Count * 2);
        for (var i = 0; i < path.Count; i++)
        {
            var leg = path[i];
            matched.TryGetValue(i, out var fix);
            // For headings, holds, altitude-terminated, intercept or manual legs the
            // OFP fix value isn't a reliable constraint at this point.
            var atFix = leg.LegType is 1 or 4 or 7 or 15 or 17 or 18;
            var label = string.IsNullOrWhiteSpace(leg.Fix) ? $"航段 {i+1}" : leg.Fix;
            Add(leg.AltitudeLimit, true, fix?.PlannedAltitudeFeet);
            Add(leg.SpeedLimit, false, fix?.PlannedIndicatedAirspeedKnots);
            void Add(ProcedureLimit? limit, bool altitude, double? value)
            {
                var status = ConstraintStatus(limit, value, atFix && fix is not null, altitude);
                report.Add(new(i,label,altitude,limit,value,status));
            }
        }
        return new(true,report.AsReadOnly());
    }

    private static ProcedureConstraintStatus ConstraintStatus(ProcedureLimit? limit, double? value, bool bound, bool altitude)
    {
        if (limit is null) return ProcedureConstraintStatus.Unverified;
        if (limit.Kind == ProcedureLimitKind.None) return ProcedureConstraintStatus.NotRestricted;
        if (!bound) return ProcedureConstraintStatus.Unverified;
        if (value is not double planned || !double.IsFinite(planned)
            || (altitude ? planned is < -2000 or > 100000 : planned is <= 0 or > 1500))
            return ProcedureConstraintStatus.MissingPlanValue;
        // Rounding tolerance only (SDK float metres / integer OFP feet and IAS),
        // not an operational tolerance or terrain/separation margin.
        var tolerance = altitude ? 1d : 0.5d;
        return (limit.Minimum is double min && planned < min-tolerance)
            || (limit.Maximum is double max && planned > max+tolerance)
            ? ProcedureConstraintStatus.Conflict : ProcedureConstraintStatus.Within;
    }
}
