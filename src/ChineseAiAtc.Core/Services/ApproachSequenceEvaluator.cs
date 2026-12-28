using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic approach sequencing (MOD-06 / V06, offline). Orders
/// trusted approach traffic by estimated touchdown time, checks the
/// R04.07 90-second touchdown separation between consecutive aircraft
/// and computes cumulative delay advice. Fail-closed: missing, stale,
/// future, unbound, duplicated or untrusted-source records reject the
/// whole sequence instead of silently dropping aircraft. The result
/// is an ordering assessment only, never a landing clearance; speed
/// or heading guidance to achieve a delay must still pass the R04.05
/// guidance validation. No MSFS, Bridge, voice or COM is touched.
/// </summary>
public sealed partial class ApproachSequenceEvaluator
{
    private const int MaxRecords = 64;

    private readonly ApproachSequenceOptions _options;

    public ApproachSequenceEvaluator(ApproachSequenceOptions? options = null)
    {
        _options = options ?? new ApproachSequenceOptions();
        _options.Validate();
    }

    [GeneratedRegex(@"^CN-APT-(\d{4})$")]
    private static partial Regex AirportIdPattern();

    [GeneratedRegex(@"^(0[1-9]|[12][0-9]|3[0-6])[LCR]?$")]
    private static partial Regex RunwayPattern();

    public ApproachSequenceResult Evaluate(ApproachSequenceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var issues = new List<RunwayConflictIssue>();

        var airportId = ValidateAirportId(request.AirportRecordId, issues);
        var runway = ValidateRunway(request.RunwayDesignator, issues);

        DateTimeOffset? now = null;
        if (request.EvaluationTimeUtc is not { } evaluationTime)
            issues.Add(new("MISSING_EVALUATION_TIME", "缺少 UTC 评估时间。"));
        else if (evaluationTime.Offset != TimeSpan.Zero)
            issues.Add(new("EVALUATION_TIME_NOT_UTC", "评估时间必须为 UTC。"));
        else
            now = evaluationTime;

        if (request.ApproachSetComplete != true)
            issues.Add(new("APPROACH_SET_INCOMPLETE",
                "进近交通集合未声明完整，排序可能漏掉航空器，已拒绝。"));

        var records = ValidateRecords(request.Approaches, airportId, runway, now, issues);

        if (issues.Count > 0)
            return new ApproachSequenceResult { Issues = issues };

        // Normalize every estimate to the evaluation clock, then order
        // deterministically: touchdown estimate, then identifier.
        var trustedNow = now!.Value;
        var ordered = records
            .Select(record => new
            {
                Record = record,
                Eta = NormalizeApproachEta(record, trustedNow)
            })
            .OrderBy(item => item.Eta)
            .ThenBy(item => item.Record.AircraftId!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToList();

        var entries = new List<ApproachSequenceEntry>();
        var conflictIssues = new List<RunwayConflictIssue>();
        double? previousEta = null;
        double previousAdjustedEta = 0;
        for (var i = 0; i < ordered.Count; i++)
        {
            var record = ordered[i].Record;
            var eta = ordered[i].Eta;
            var id = record.AircraftId!.Trim();
            double? gap = previousEta is { } prev ? eta - prev : null;
            var adjustedEta = i == 0
                ? eta
                : Math.Max(eta, previousAdjustedEta + _options.MinTouchdownSeparationSeconds);
            var delay = adjustedEta - eta;
            var tooClose = gap is { } g && g < _options.MinTouchdownSeparationSeconds;
            if (tooClose)
                conflictIssues.Add(new("APPROACH_TOUCHDOWN_SEPARATION_INSUFFICIENT",
                    $"航空器 {id} 与前机预计落地间隔 {gap!.Value:0} 秒，"
                    + $"小于最小间隔 {_options.MinTouchdownSeparationSeconds:0} 秒。"));
            entries.Add(new ApproachSequenceEntry
            {
                Position = i + 1,
                AircraftId = id,
                EstimatedSecondsToTouchdown = eta,
                GapToPredecessorSeconds = gap,
                Status = tooClose
                    ? ApproachSequenceEntryStatus.TooCloseToPredecessor
                    : ApproachSequenceEntryStatus.SpacingOk,
                SuggestedDelaySeconds = delay,
                ChineseAdvice = delay > 0
                    ? $"建议延后约 {delay:0} 秒落地（减速或延长航迹，具体速度/航向引导须经引导校验）；这不是着陆许可。"
                    : "间隔满足要求，保持当前预计落地时间；这不是着陆许可。"
            });
            previousEta = eta;
            previousAdjustedEta = adjustedEta;
        }

        var hasConflicts = conflictIssues.Count > 0;
        var orderText = string.Join("、", entries.Select(e => $"{e.Position}.{e.AircraftId}"));
        return new ApproachSequenceResult
        {
            Status = hasConflicts
                ? ApproachSequenceStatus.SequencedWithConflicts
                : ApproachSequenceStatus.Sequenced,
            Entries = entries,
            Issues = conflictIssues,
            ChineseText = hasConflicts
                ? $"进近顺序：{orderText}。存在间隔不足，按建议延后调整；排序不是着陆许可，未满足间隔不得着陆。"
                : $"进近顺序：{orderText}。间隔均满足最小要求；排序不是着陆许可。"
        };
    }

    private static double NormalizeApproachEta(
        RunwayApproachTrafficRecord record, DateTimeOffset evaluationTime)
    {
        var elapsedSeconds = (evaluationTime - record.ObservedAtUtc!.Value).TotalSeconds;
        return record.EstimatedSecondsToTouchdown!.Value - elapsedSeconds;
    }

    private List<RunwayApproachTrafficRecord> ValidateRecords(
        IReadOnlyList<RunwayApproachTrafficRecord?>? records,
        string? airportId, string? runway, DateTimeOffset? now,
        List<RunwayConflictIssue> issues)
    {
        var valid = new List<RunwayApproachTrafficRecord>();
        if (records is null)
        {
            issues.Add(new("APPROACH_SET_MISSING", "进近交通集合缺失，按未知处理。"));
            return valid;
        }
        if (records.Count == 0)
        {
            issues.Add(new("APPROACH_SET_EMPTY", "进近交通集合为空，无可排序航空器。"));
            return valid;
        }
        if (records.Count > MaxRecords)
        {
            issues.Add(new("APPROACH_SET_TOO_LARGE", "进近交通记录数量超出上限，数据不可信。"));
            return valid;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var record in records)
        {
            if (record is null)
            {
                issues.Add(new("APPROACH_RECORD_NULL", "进近交通集合含空记录，数据不可信。"));
                continue;
            }
            var before = issues.Count;
            var id = record.AircraftId?.Trim();
            if (string.IsNullOrWhiteSpace(id) || id.Length > 64 || id.Any(char.IsControl))
                issues.Add(new("INVALID_APPROACH_ID", "进近航空器标识缺失、超长或含控制字符。"));
            else if (!seen.Add(id))
                issues.Add(new("DUPLICATE_APPROACH", $"进近航空器 {id} 重复出现，数据矛盾。"));
            if (airportId is not null
                && !string.Equals(record.AirportRecordId?.Trim(), airportId, StringComparison.Ordinal))
                issues.Add(new("APPROACH_AIRPORT_MISMATCH", "进近记录机场与目标机场不一致。"));
            if (runway is not null
                && !string.Equals(NormalizeRunway(record.RunwayDesignator), runway, StringComparison.Ordinal))
                issues.Add(new("APPROACH_RUNWAY_MISMATCH", "进近记录跑道与目标跑道不一致。"));
            if (record.EstimatedSecondsToTouchdown is null)
                issues.Add(new("APPROACH_ETA_MISSING", "进近记录缺少预计落地秒数，不猜测。"));
            else if (record.EstimatedSecondsToTouchdown is { } eta
                && (!double.IsFinite(eta) || eta != Math.Truncate(eta) || eta < 0 || eta > 3600))
                issues.Add(new("APPROACH_ETA_OUT_OF_RANGE",
                    "进近预计落地秒数须为 0 到 3600 之间的整数。"));
            if (!RunwayEvidenceSources.IsTrusted(record.Source))
                issues.Add(new("APPROACH_SOURCE_UNTRUSTED", "进近记录来源不在受信白名单内，按未知处理。"));
            CheckEvidenceTime(record.ObservedAtUtc, now, issues);
            if (issues.Count == before)
                valid.Add(record);
        }
        return valid;
    }

    private void CheckEvidenceTime(
        DateTimeOffset? time, DateTimeOffset? now, List<RunwayConflictIssue> issues)
    {
        if (time is not { } value)
        {
            issues.Add(new("APPROACH_TIME_MISSING", "进近记录缺少 UTC 观测时间。"));
            return;
        }
        if (value.Offset != TimeSpan.Zero)
        {
            issues.Add(new("APPROACH_TIME_NOT_UTC", "进近记录观测时间必须为 UTC。"));
            return;
        }
        if (now is not { } evaluationTime)
            return;
        if (value > evaluationTime)
            issues.Add(new("APPROACH_TIME_IN_FUTURE", "进近记录观测时间为未来时间，不可信。"));
        else if (evaluationTime - value > _options.EvidenceMaxAge)
            issues.Add(new("APPROACH_EXPIRED", "进近记录已过期，不可信。"));
    }

    private static string? ValidateAirportId(string? raw, List<RunwayConflictIssue> issues)
    {
        var airportId = raw?.Trim();
        var match = airportId is null ? Match.Empty : AirportIdPattern().Match(airportId);
        if (!match.Success
            || !int.TryParse(match.Groups[1].Value, out var number)
            || number < 1 || number > 270)
        {
            issues.Add(new("INVALID_AIRPORT_RECORD_ID",
                "机场编号须为 CN-APT-0001 到 CN-APT-0270 之间的项目编号。"));
            return null;
        }
        return airportId;
    }

    private static string? ValidateRunway(string? raw, List<RunwayConflictIssue> issues)
    {
        var runway = NormalizeRunway(raw);
        if (runway is null || !RunwayPattern().IsMatch(runway))
        {
            issues.Add(new("INVALID_RUNWAY_DESIGNATOR",
                "跑道编号须为 01 到 36，可带 L、C 或 R 后缀。"));
            return null;
        }
        return runway;
    }

    private static string? NormalizeRunway(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? null : raw.Trim().ToUpperInvariant();
}
