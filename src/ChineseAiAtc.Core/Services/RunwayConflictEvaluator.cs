using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic runway-occupancy and ground-air conflict check
/// (MOD-06 / R04.07, offline). Fail-closed throughout: missing, stale,
/// future, conflicting, incomplete or unbound data never becomes
/// "runway free"; an undeclared occupant/approach set proves nothing by
/// being empty; the runway evidence reuses the R04.06
/// <see cref="RunwayOccupancyObservation"/> model and 30-second
/// freshness rule, and must agree with the occupant records. Acceptance
/// only means no conflict was found in trusted data — it is never a
/// takeoff or landing clearance. No MSFS, Bridge, voice or COM is
/// touched, and no occupancy data is invented.
/// </summary>
public sealed partial class RunwayConflictEvaluator
{
    private const int MaxRecordsPerSet = 64;

    private readonly RunwayConflictOptions _options;

    public RunwayConflictEvaluator(RunwayConflictOptions? options = null)
    {
        _options = options ?? new RunwayConflictOptions();
        _options.Validate();
    }

    [GeneratedRegex(@"^CN-APT-(\d{4})$")]
    private static partial Regex AirportIdPattern();

    [GeneratedRegex(@"^(0[1-9]|[12][0-9]|3[0-6])[LCR]?$")]
    private static partial Regex RunwayPattern();

    public RunwayConflictResult Evaluate(RunwayConflictRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var issues = new List<RunwayConflictIssue>();

        var subjectId = ValidateId(request.SubjectAircraftId, "SUBJECT", "主体航空器标识", issues);
        var callsign = request.SubjectCallsign?.Trim();
        if (callsign is { Length: > 32 } || (callsign?.Any(char.IsControl) ?? false))
            issues.Add(new("INVALID_SUBJECT_CALLSIGN", "主体呼号超长或含控制字符。"));

        if (!Enum.IsDefined(request.Operation) || request.Operation == RunwayOperation.Unknown)
            issues.Add(new("UNDEFINED_OPERATION", "跑道操作未知或为未定义枚举值。"));

        var airportId = ValidateAirportId(request.AirportRecordId, issues);
        var runway = ValidateRunway(request.RunwayDesignator, issues);

        DateTimeOffset? now = null;
        if (request.EvaluationTimeUtc is not { } evaluationTime)
            issues.Add(new("MISSING_EVALUATION_TIME", "缺少 UTC 评估时间。"));
        else if (evaluationTime.Offset != TimeSpan.Zero)
            issues.Add(new("EVALUATION_TIME_NOT_UTC", "评估时间必须为 UTC。"));
        else
            now = evaluationTime;

        CheckSeconds(request.SubjectEstimatedSecondsToTouchdown,
            "SUBJECT_ETA_OUT_OF_RANGE", "主体预计落地秒数须为 0 到 3600 之间的整数。", issues);
        if (request.Operation == RunwayOperation.Landing
            && request.SubjectEstimatedSecondsToTouchdown is null)
            issues.Add(new("SUBJECT_ETA_MISSING",
                "着陆检查缺少主体预计落地秒数，无法判定进近间隔。"));

        if (request.OccupantSetComplete != true)
            issues.Add(new("OCCUPANT_SET_INCOMPLETE",
                "跑道占用集合未声明完整，空集合不能证明跑道空闲。"));
        if (request.ApproachSetComplete != true)
            issues.Add(new("APPROACH_SET_INCOMPLETE",
                "进近交通集合未声明完整，空集合不能证明无进近冲突。"));

        var occupants = ValidateOccupants(request.Occupants, airportId, runway, now, issues);
        var approaches = ValidateApproaches(request.Approaches, airportId, runway, now, issues);

        // One aircraft cannot be both on the runway and on approach, and
        // the subject must not hide inside the other-traffic approach set.
        if (subjectId is not null && approaches.Any(a => SameId(a.AircraftId, subjectId)))
            issues.Add(new("SUBJECT_IN_APPROACH_SET",
                "主体航空器出现在其他进近交通集合中，数据矛盾。"));
        var occupantIds = occupants.Select(o => o.AircraftId!.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var approach in approaches)
        {
            if (occupantIds.Contains(approach.AircraftId!.Trim()))
                issues.Add(new("AIRCRAFT_IN_BOTH_SETS",
                    $"航空器 {approach.AircraftId!.Trim()} 同时出现在占用与进近集合中，数据矛盾。"));
        }

        var trustedRunway = ValidateRunwayEvidence(
            request.RunwayObservation, airportId, runway, now, issues);

        // Evidence and occupant records must tell the same story.
        if (trustedRunway == RunwayOccupancyState.Clear && occupants.Count > 0)
            issues.Add(new("RUNWAY_EVIDENCE_CONFLICTS_WITH_OCCUPANTS",
                "跑道证据称空闲但存在占用记录，数据不可信。"));
        if (trustedRunway == RunwayOccupancyState.Occupied && occupants.Count == 0)
            issues.Add(new("RUNWAY_OCCUPIED_WITHOUT_OCCUPANT_RECORD",
                "跑道证据称占用但无占用航空器记录，占用者未知。"));

        if (issues.Count > 0)
            return Reject(issues, trustedRunway, []);

        // From here the data set is trusted and complete.
        var conflicts = new List<string>();
        var conflictIssues = new List<RunwayConflictIssue>();

        var subjectOccupant = occupants.FirstOrDefault(o => SameId(o.AircraftId, subjectId!));
        var subjectAlreadyLinedUp = subjectOccupant is { Kind: RunwayOccupancyKind.LineUpAndWait }
            && request.Operation == RunwayOperation.Takeoff;
        if (subjectOccupant is not null && !subjectAlreadyLinedUp)
        {
            conflictIssues.Add(new("SUBJECT_ALREADY_ON_RUNWAY",
                "主体航空器已在跑道上，不能重复申请跑道操作。"));
            conflicts.Add(subjectId!);
        }

        foreach (var occupant in occupants.Where(o => !SameId(o.AircraftId, subjectId!)))
        {
            conflictIssues.Add(new("RUNWAY_OCCUPIED_BY_OTHER",
                $"跑道已被航空器 {occupant.AircraftId!.Trim()} 占用（{KindText(occupant.Kind)}），拒绝。"));
            conflicts.Add(occupant.AircraftId!.Trim());
        }

        var trustedNow = now!.Value;
        if (request.Operation == RunwayOperation.Landing)
        {
            var subjectEta = request.SubjectEstimatedSecondsToTouchdown!.Value;
            foreach (var approach in approaches)
            {
                var otherEta = NormalizeApproachEta(approach, trustedNow);
                if (Math.Abs(otherEta - subjectEta)
                    < _options.MinApproachTouchdownSeparationSeconds)
                {
                    conflictIssues.Add(new("APPROACH_TOUCHDOWN_SEPARATION_INSUFFICIENT",
                        $"与进近航空器 {approach.AircraftId!.Trim()} 预计落地间隔不足，拒绝着陆。"));
                    conflicts.Add(approach.AircraftId!.Trim());
                }
            }
        }
        else
        {
            foreach (var approach in approaches)
            {
                if (NormalizeApproachEta(approach, trustedNow)
                    <= _options.GroundOperationApproachGuardSeconds)
                {
                    conflictIssues.Add(new("APPROACH_TRAFFIC_IMMINENT",
                        $"进近航空器 {approach.AircraftId!.Trim()} 临近落地，地面跑道操作拒绝。"));
                    conflicts.Add(approach.AircraftId!.Trim());
                }
            }
        }

        if (conflictIssues.Count > 0)
            return Reject(conflictIssues, trustedRunway,
                conflicts.Distinct(StringComparer.OrdinalIgnoreCase).ToArray());

        var name = string.IsNullOrWhiteSpace(callsign) ? subjectId! : callsign;
        return new RunwayConflictResult
        {
            Status = RunwayConflictStatus.Accepted,
            TrustedRunwayState = trustedRunway,
            ChineseText = $"{name}，跑道{runway}未发现地空冲突；这不是起飞或着陆许可，等待塔台指令。"
        };
    }

    private static double NormalizeApproachEta(
        RunwayApproachTrafficRecord record, DateTimeOffset evaluationTime)
    {
        var elapsedSeconds = (evaluationTime - record.ObservedAtUtc!.Value).TotalSeconds;
        return record.EstimatedSecondsToTouchdown!.Value - elapsedSeconds;
    }

    private List<RunwayOccupantRecord> ValidateOccupants(
        IReadOnlyList<RunwayOccupantRecord?>? records,
        string? airportId, string? runway, DateTimeOffset? now,
        List<RunwayConflictIssue> issues)
    {
        var valid = new List<RunwayOccupantRecord>();
        if (records is null)
        {
            issues.Add(new("OCCUPANT_SET_MISSING", "跑道占用集合缺失，按未知处理。"));
            return valid;
        }
        if (records.Count > MaxRecordsPerSet)
        {
            issues.Add(new("OCCUPANT_SET_TOO_LARGE", "跑道占用记录数量超出上限，数据不可信。"));
            return valid;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var record in records)
        {
            if (record is null)
            {
                issues.Add(new("OCCUPANT_RECORD_NULL", "跑道占用集合含空记录，数据不可信。"));
                continue;
            }
            var before = issues.Count;
            var id = ValidateId(record.AircraftId, "OCCUPANT", "占用航空器标识", issues);
            if (id is not null && !seen.Add(id))
                issues.Add(new("DUPLICATE_OCCUPANT", $"占用航空器 {id} 重复出现，数据矛盾。"));
            if (!Enum.IsDefined(record.Kind) || record.Kind == RunwayOccupancyKind.Unknown)
                issues.Add(new("UNDEFINED_OCCUPANCY_KIND", "占用方式未知或为未定义枚举值。"));
            ValidateBinding(record.AirportRecordId, record.RunwayDesignator,
                airportId, runway, "OCCUPANT", "占用记录", issues);
            if (!RunwayEvidenceSources.IsTrusted(record.Source))
                issues.Add(new("OCCUPANT_SOURCE_UNTRUSTED", "占用记录来源不在受信白名单内，按未知处理。"));
            CheckEvidenceTime(record.ObservedAtUtc, now, "OCCUPANT", "占用记录", issues);
            if (record.CoversFullRunway != true)
                issues.Add(new("OCCUPANT_COVERAGE_INCOMPLETE", "占用记录未声明覆盖完整跑道。"));
            if (issues.Count == before)
                valid.Add(record);
        }
        return valid;
    }

    private List<RunwayApproachTrafficRecord> ValidateApproaches(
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
        if (records.Count > MaxRecordsPerSet)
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
            var id = ValidateId(record.AircraftId, "APPROACH", "进近航空器标识", issues);
            if (id is not null && !seen.Add(id))
                issues.Add(new("DUPLICATE_APPROACH", $"进近航空器 {id} 重复出现，数据矛盾。"));
            ValidateBinding(record.AirportRecordId, record.RunwayDesignator,
                airportId, runway, "APPROACH", "进近记录", issues);
            if (record.EstimatedSecondsToTouchdown is null)
                issues.Add(new("APPROACH_ETA_MISSING", "进近记录缺少预计落地秒数。"));
            else
                CheckSeconds(record.EstimatedSecondsToTouchdown,
                    "APPROACH_ETA_OUT_OF_RANGE", "进近预计落地秒数须为 0 到 3600 之间的整数。", issues);
            if (!RunwayEvidenceSources.IsTrusted(record.Source))
                issues.Add(new("APPROACH_SOURCE_UNTRUSTED", "进近记录来源不在受信白名单内，按未知处理。"));
            CheckEvidenceTime(record.ObservedAtUtc, now, "APPROACH", "进近记录", issues);
            if (issues.Count == before)
                valid.Add(record);
        }
        return valid;
    }

    private RunwayOccupancyState ValidateRunwayEvidence(
        RunwayOccupancyObservation? observation, string? airportId, string? runway,
        DateTimeOffset? now, List<RunwayConflictIssue> issues)
    {
        if (observation is null)
        {
            issues.Add(new("RUNWAY_EVIDENCE_MISSING", "跑道状态证据缺失，跑道按未知处理。"));
            return RunwayOccupancyState.Unknown;
        }

        var before = issues.Count;
        if (!Enum.IsDefined(observation.State) || observation.State == RunwayOccupancyState.Unknown)
            issues.Add(new("RUNWAY_STATE_UNKNOWN", "跑道状态未知或为未定义枚举值。"));
        if (!RunwayEvidenceSources.IsTrusted(observation.Source))
            issues.Add(new("RUNWAY_SOURCE_UNTRUSTED", "跑道证据来源不在受信白名单内，按未知处理。"));
        CheckEvidenceTime(observation.ObservedAtUtc, now, "RUNWAY", "跑道证据", issues);
        ValidateBinding(observation.AirportRecordId, observation.RunwayDesignator,
            airportId, runway, "RUNWAY", "跑道证据", issues);
        if (observation.CoversFullRunway != true)
            issues.Add(new("RUNWAY_COVERAGE_INCOMPLETE", "跑道证据未声明覆盖完整跑道。"));

        return issues.Count == before ? observation.State : RunwayOccupancyState.Unknown;
    }

    private void CheckEvidenceTime(
        DateTimeOffset? time, DateTimeOffset? now,
        string prefix, string label, List<RunwayConflictIssue> issues)
    {
        if (time is not { } value)
        {
            issues.Add(new($"{prefix}_TIME_MISSING", $"{label}缺少 UTC 观测时间。"));
            return;
        }
        if (value.Offset != TimeSpan.Zero)
        {
            issues.Add(new($"{prefix}_TIME_NOT_UTC", $"{label}观测时间必须为 UTC。"));
            return;
        }
        if (now is not { } evaluationTime)
            return; // Evaluation-time issue already recorded; freshness unprovable.
        if (value > evaluationTime)
            issues.Add(new($"{prefix}_TIME_IN_FUTURE", $"{label}观测时间为未来时间，不可信。"));
        else if (evaluationTime - value > _options.EvidenceMaxAge)
            issues.Add(new($"{prefix}_EXPIRED", $"{label}已过期，不可信。"));
    }

    private static void ValidateBinding(
        string? recordAirportId, string? recordRunway,
        string? airportId, string? runway,
        string prefix, string label, List<RunwayConflictIssue> issues)
    {
        if (airportId is not null
            && !string.Equals(recordAirportId?.Trim(), airportId, StringComparison.Ordinal))
            issues.Add(new($"{prefix}_AIRPORT_MISMATCH", $"{label}机场与目标机场不一致。"));
        if (runway is not null
            && !string.Equals(NormalizeRunway(recordRunway), runway, StringComparison.Ordinal))
            issues.Add(new($"{prefix}_RUNWAY_MISMATCH", $"{label}跑道与目标跑道不一致。"));
    }

    private static RunwayConflictResult Reject(
        List<RunwayConflictIssue> issues,
        RunwayOccupancyState trustedRunway,
        IReadOnlyList<string> conflictingIds) => new()
        {
            Status = RunwayConflictStatus.Rejected,
            TrustedRunwayState = trustedRunway,
            ConflictingAircraftIds = conflictingIds,
            Issues = issues
        };

    private static bool SameId(string? left, string right) =>
        string.Equals(left?.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string KindText(RunwayOccupancyKind kind) => kind switch
    {
        RunwayOccupancyKind.TakeoffRoll => "起飞滑跑",
        RunwayOccupancyKind.LandingRoll => "着陆滑跑",
        RunwayOccupancyKind.Crossing => "穿越跑道",
        RunwayOccupancyKind.LineUpAndWait => "进跑道等待",
        _ => "占用方式未知"
    };

    private static string? ValidateId(
        string? raw, string prefix, string label, List<RunwayConflictIssue> issues)
    {
        var id = raw?.Trim();
        // 160 matches the traffic stable-key bound: simulator session keys
        // (sim:traffic:{process}:{token}) legitimately exceed 64 chars.
        if (string.IsNullOrWhiteSpace(id) || id.Length > 160 || id.Any(char.IsControl))
        {
            issues.Add(new($"INVALID_{prefix}_ID", $"{label}缺失、超长或含控制字符。"));
            return null;
        }
        // Source separation (R04.10): external real flights are read-only
        // observations in their own lane and must never enter a simulator
        // runway-occupancy / ground-air conflict decision, as subject,
        // occupant or approach traffic.
        if (id.StartsWith("external:", StringComparison.Ordinal))
        {
            issues.Add(new("EXTERNAL_FLIGHT_IN_SIMULATOR_CONFLICT",
                $"{label}为外部真实航班标识，与模拟器交通来源混淆，拒绝判定。"));
            return null;
        }
        return id;
    }

    private string? ValidateAirportId(string? raw, List<RunwayConflictIssue> issues)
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

    private string? ValidateRunway(string? raw, List<RunwayConflictIssue> issues)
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

    private static void CheckSeconds(
        double? value, string code, string message, List<RunwayConflictIssue> issues)
    {
        if (value is { } number
            && (!double.IsFinite(number) || number != Math.Truncate(number)
                || number < 0 || number > 3600))
            issues.Add(new(code, message));
    }
}
