using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic approach guidance, go-around and tower-handoff evaluation
/// (MOD-06 / R04.06, offline). Fail-closed throughout: missing, stale,
/// conflicting or unbound evidence never becomes "runway clear" or
/// "cleared to land"; unknown key data at or below the stabilized gate
/// means go around; tower handoff is allowed only at or below the gate
/// with the localizer captured and a trusted clear runway. Handoff to
/// tower is not a landing clearance and never substitutes for one.
/// Evidence sources are accepted only from the RunwayEvidenceSources
/// whitelist. No MSFS, ILS,
/// COM, voice or autopilot is touched.
/// </summary>
public sealed partial class ApproachGuidanceEvaluator
{
    private readonly ApproachGuidanceOptions _options;

    public ApproachGuidanceEvaluator(ApproachGuidanceOptions? options = null)
    {
        _options = options ?? new ApproachGuidanceOptions();
        _options.Validate();
    }

    [GeneratedRegex(@"^CN-APT-(\d{4})$")]
    private static partial Regex AirportIdPattern();

    [GeneratedRegex(@"^(0[1-9]|[12][0-9]|3[0-6])[LCR]?$")]
    private static partial Regex RunwayPattern();

    public ApproachGuidanceResult Evaluate(ApproachGuidanceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var issues = new List<ApproachGuidanceIssue>();

        var callsign = ValidateCallsign(request.Callsign, issues);
        var airportId = ValidateAirportId(request.AirportRecordId, issues);
        var runway = ValidateRunway(request.RunwayDesignator, issues);

        DateTimeOffset? now = null;
        if (request.EvaluationTimeUtc is not { } evaluationTime)
            issues.Add(new("MISSING_EVALUATION_TIME", "缺少 UTC 评估时间。"));
        else if (evaluationTime.Offset != TimeSpan.Zero)
            issues.Add(new("EVALUATION_TIME_NOT_UTC", "评估时间必须为 UTC。"));
        else
            now = evaluationTime;

        if (!Enum.IsDefined(request.LocalizerState))
            issues.Add(new("UNDEFINED_LOCALIZER_STATE", "航向道状态为未定义枚举值。"));
        if (!Enum.IsDefined(request.GlideslopeState))
            issues.Add(new("UNDEFINED_GLIDESLOPE_STATE", "下滑道状态为未定义枚举值。"));
        if (!Enum.IsDefined(request.GearState))
            issues.Add(new("UNDEFINED_GEAR_STATE", "起落架状态为未定义枚举值。"));

        CheckInteger(request.RadioAltitudeFeet, 0, 10000,
            "RADIO_ALTITUDE_OUT_OF_RANGE", "无线电高度须为 0 到 10000 英尺之间的整数。", issues);
        CheckInteger(request.AirspeedKnots, 0, 600,
            "AIRSPEED_OUT_OF_RANGE", "空速须为 0 到 600 节之间的整数。", issues);
        CheckInteger(request.TargetSpeedKnots, 60, 600,
            "TARGET_SPEED_OUT_OF_RANGE", "目标速度须为 60 到 600 节之间的整数。", issues);
        CheckInteger(request.VerticalSpeedFpm, -6000, 6000,
            "VERTICAL_SPEED_OUT_OF_RANGE", "垂直速度须为 -6000 到 6000 英尺/分钟之间的整数。", issues);
        CheckInteger(request.GoAroundAltitudeMeters, 1, 15000,
            "GO_AROUND_ALTITUDE_OUT_OF_RANGE", "复飞高度须为 1 到 15000 米之间的整数。", issues);

        if (issues.Count > 0)
            return Reject(issues, []);

        var evidenceIssues = new List<ApproachGuidanceIssue>();
        var trustedRunway = ValidateRunwayEvidence(
            request.RunwayObservation, airportId!, runway!, now!.Value, evidenceIssues);
        var trustedClearance = ValidateClearanceEvidence(
            request.LandingClearance, callsign!, airportId!, runway!, now.Value, evidenceIssues);

        ApproachGuidanceResult Decide(
            ApproachGuidanceAction action, List<ApproachGuidanceIssue> reasons) => new()
            {
                Status = ApproachGuidanceStatus.Accepted,
                Action = action,
                TrustedRunwayState = trustedRunway,
                HasTrustedLandingClearance = trustedClearance,
                Issues = reasons,
                EvidenceIssues = evidenceIssues,
                ChineseText = BuildText(action, callsign!, runway!,
                    request.GoAroundAltitudeMeters, reasons)
            };

        // Without radio altitude the gate cannot be located; never guess.
        // A trusted occupied runway still forces a go-around in that case.
        if (request.RadioAltitudeFeet is not { } altitude)
        {
            if (trustedRunway == RunwayOccupancyState.Occupied)
                return Decide(ApproachGuidanceAction.GoAround,
                    [new("RUNWAY_OCCUPIED", "可信证据确认跑道占用，必须复飞。")]);
            return Reject(
                [new("MISSING_RADIO_ALTITUDE", "无线电高度缺失，无法判定进近门，已拒绝。")],
                evidenceIssues);
        }

        // Above the stabilized gate: continue only, never hand off, and
        // never present an unstabilized approach as a plain continue:
        // every not-yet-stable item is named in the reasons and text.
        // A trusted occupied runway above the gate is a hard warning
        // (no landing, no handoff); at or below the gate it is a
        // mandatory go-around, unchanged.
        if (altitude > _options.StabilizedGateFeet)
        {
            var advisories = StabilityIssues(request, aboveGate: true);
            if (trustedRunway == RunwayOccupancyState.Occupied)
                advisories.Add(new("RUNWAY_OCCUPIED",
                    "可信证据确认跑道占用，禁止着陆；稳定进近门前未清空必须复飞。"));
            else if (trustedRunway != RunwayOccupancyState.Clear)
                advisories.Add(new("RUNWAY_NOT_TRUSTED_CLEAR",
                    "跑道未由可信证据确认空闲。"));
            return Decide(ApproachGuidanceAction.ContinueApproach, advisories);
        }

        // At or below the gate a trusted occupied runway means go around.
        if (trustedRunway == RunwayOccupancyState.Occupied)
            return Decide(ApproachGuidanceAction.GoAround,
                [new("RUNWAY_OCCUPIED", "可信证据确认跑道占用，必须复飞。")]);

        var unstable = StabilityIssues(request);
        if (altitude <= _options.LowAltitudeProtectionFeet)
        {
            if (!trustedClearance)
                unstable.Add(new("NO_TRUSTED_LANDING_CLEARANCE",
                    "低高度无可信着陆许可，必须复飞。"));
            if (trustedRunway != RunwayOccupancyState.Clear)
                unstable.Add(new("RUNWAY_NOT_TRUSTED_CLEAR",
                    "低高度跑道未由可信证据确认空闲，必须复飞。"));
        }

        if (unstable.Count > 0)
            return Decide(ApproachGuidanceAction.GoAround, unstable);

        // Stable at/below the gate. Handoff needs captured localizer
        // (already part of stability) plus trusted clear runway.
        if (trustedRunway == RunwayOccupancyState.Clear)
            return Decide(ApproachGuidanceAction.HandoffToTower, []);

        return Decide(ApproachGuidanceAction.ContinueApproach,
            [new("RUNWAY_NOT_TRUSTED_CLEAR",
                "跑道未由可信证据确认空闲，继续进近但不交接塔台。")]);
    }

    private List<ApproachGuidanceIssue> StabilityIssues(
        ApproachGuidanceRequest request, bool aboveGate = false)
    {
        // Same codes either way; above the gate the wording is advisory
        // ("not yet"), at/below it the approach is unstable.
        var prefix = aboveGate ? "" : "稳定进近门下";
        var suffix = aboveGate ? "，稳定进近门前须满足。" : "，进近不稳定。";
        var reasons = new List<ApproachGuidanceIssue>();
        if (request.LocalizerState != ApproachCaptureState.Captured)
            reasons.Add(new("LOCALIZER_NOT_CAPTURED", $"{prefix}航向道未建立{suffix}"));
        if (request.GlideslopeState != ApproachCaptureState.Captured)
            reasons.Add(new("GLIDESLOPE_NOT_CAPTURED", $"{prefix}下滑道未建立{suffix}"));
        if (request.GearState != ApproachGearState.Down)
            reasons.Add(new("GEAR_NOT_DOWN", $"{prefix}起落架未确认放下{suffix}"));

        if (request.AirspeedKnots is not { } speed || request.TargetSpeedKnots is not { } target)
            reasons.Add(new("SPEED_UNKNOWN", $"{prefix}速度或目标速度缺失{suffix}"));
        else if (speed > target + _options.MaxSpeedAboveTargetKnots)
            reasons.Add(new("SPEED_TOO_HIGH", $"速度高于目标速度过多{suffix}"));
        else if (speed < target - _options.MaxSpeedBelowTargetKnots)
            reasons.Add(new("SPEED_TOO_LOW", $"速度低于目标速度过多{suffix}"));

        if (request.VerticalSpeedFpm is not { } verticalSpeed)
            reasons.Add(new("VERTICAL_SPEED_UNKNOWN", $"{prefix}下降率缺失{suffix}"));
        else if (verticalSpeed < -_options.MaxDescentRateFpm)
            reasons.Add(new("DESCENT_RATE_TOO_HIGH", $"下降率过大{suffix}"));
        else if (verticalSpeed >= 0)
            reasons.Add(new("NOT_DESCENDING", $"已建立下滑道但未下降，状态矛盾{suffix}"));

        return reasons;
    }

    private RunwayOccupancyState ValidateRunwayEvidence(
        RunwayOccupancyObservation? observation, string airportId, string runway,
        DateTimeOffset now, List<ApproachGuidanceIssue> evidenceIssues)
    {
        if (observation is null)
        {
            evidenceIssues.Add(new("RUNWAY_EVIDENCE_MISSING", "跑道状态证据缺失，跑道按未知处理。"));
            return RunwayOccupancyState.Unknown;
        }

        var valid = true;
        if (!Enum.IsDefined(observation.State) || observation.State == RunwayOccupancyState.Unknown)
        {
            evidenceIssues.Add(new("RUNWAY_STATE_UNKNOWN", "跑道状态未知或为未定义枚举值。"));
            valid = false;
        }
        if (string.IsNullOrWhiteSpace(observation.Source))
        {
            evidenceIssues.Add(new("RUNWAY_SOURCE_MISSING", "跑道证据缺少来源。"));
            valid = false;
        }
        else if (!RunwayEvidenceSources.IsTrusted(observation.Source))
        {
            evidenceIssues.Add(new("RUNWAY_SOURCE_UNTRUSTED",
                "跑道证据来源不在受信白名单内，按未知处理。"));
            valid = false;
        }
        if (!CheckEvidenceTime(observation.ObservedAtUtc, now, _options.RunwayObservationMaxAge,
                "RUNWAY", "跑道证据", evidenceIssues))
            valid = false;
        if (!string.Equals(observation.AirportRecordId?.Trim(), airportId, StringComparison.Ordinal))
        {
            evidenceIssues.Add(new("RUNWAY_AIRPORT_MISMATCH", "跑道证据机场与目标机场不一致。"));
            valid = false;
        }
        if (!string.Equals(NormalizeRunway(observation.RunwayDesignator), runway, StringComparison.Ordinal))
        {
            evidenceIssues.Add(new("RUNWAY_DESIGNATOR_MISMATCH", "跑道证据跑道与目标跑道不一致。"));
            valid = false;
        }
        if (observation.CoversFullRunway != true)
        {
            evidenceIssues.Add(new("RUNWAY_COVERAGE_INCOMPLETE", "跑道证据未声明覆盖完整跑道。"));
            valid = false;
        }

        return valid ? observation.State : RunwayOccupancyState.Unknown;
    }

    private bool ValidateClearanceEvidence(
        LandingClearanceEvidence? clearance, string callsign, string airportId,
        string runway, DateTimeOffset now, List<ApproachGuidanceIssue> evidenceIssues)
    {
        if (clearance is null)
        {
            evidenceIssues.Add(new("LANDING_CLEARANCE_MISSING", "着陆许可证据缺失，按无许可处理。"));
            return false;
        }

        var valid = true;
        if (string.IsNullOrWhiteSpace(clearance.ClearanceId))
        {
            evidenceIssues.Add(new("CLEARANCE_ID_MISSING", "着陆许可缺少许可编号。"));
            valid = false;
        }
        if (string.IsNullOrWhiteSpace(clearance.Source))
        {
            evidenceIssues.Add(new("CLEARANCE_SOURCE_MISSING", "着陆许可证据缺少来源。"));
            valid = false;
        }
        else if (!RunwayEvidenceSources.IsTrusted(clearance.Source))
        {
            evidenceIssues.Add(new("CLEARANCE_SOURCE_UNTRUSTED",
                "着陆许可证据来源不在受信白名单内，按无许可处理。"));
            valid = false;
        }
        if (!string.Equals(
                NormalizeCallsign(clearance.Callsign), NormalizeCallsign(callsign),
                StringComparison.Ordinal))
        {
            evidenceIssues.Add(new("CLEARANCE_CALLSIGN_MISMATCH", "着陆许可呼号与航空器不一致。"));
            valid = false;
        }
        if (!string.Equals(clearance.AirportRecordId?.Trim(), airportId, StringComparison.Ordinal))
        {
            evidenceIssues.Add(new("CLEARANCE_AIRPORT_MISMATCH", "着陆许可机场与目标机场不一致。"));
            valid = false;
        }
        if (!string.Equals(NormalizeRunway(clearance.RunwayDesignator), runway, StringComparison.Ordinal))
        {
            evidenceIssues.Add(new("CLEARANCE_RUNWAY_MISMATCH", "着陆许可跑道与目标跑道不一致。"));
            valid = false;
        }
        if (!Enum.IsDefined(clearance.IssuedByStation)
            || clearance.IssuedByStation != AtcStation.Tower)
        {
            evidenceIssues.Add(new("CLEARANCE_NOT_FROM_TOWER", "着陆许可不是由塔台席位签发。"));
            valid = false;
        }
        if (!CheckEvidenceTime(clearance.IssuedAtUtc, now, _options.LandingClearanceMaxAge,
                "CLEARANCE", "着陆许可", evidenceIssues))
            valid = false;
        if (clearance.IsRevoked != false)
        {
            evidenceIssues.Add(new(
                clearance.IsRevoked == true ? "CLEARANCE_REVOKED" : "CLEARANCE_REVOCATION_UNKNOWN",
                clearance.IsRevoked == true ? "着陆许可已撤销。" : "着陆许可撤销状态未知。"));
            valid = false;
        }

        return valid;
    }

    private static bool CheckEvidenceTime(
        DateTimeOffset? time, DateTimeOffset now, TimeSpan maxAge,
        string prefix, string label, List<ApproachGuidanceIssue> evidenceIssues)
    {
        if (time is not { } value)
        {
            evidenceIssues.Add(new($"{prefix}_TIME_MISSING", $"{label}缺少 UTC 时间。"));
            return false;
        }
        if (value.Offset != TimeSpan.Zero)
        {
            evidenceIssues.Add(new($"{prefix}_TIME_NOT_UTC", $"{label}时间必须为 UTC。"));
            return false;
        }
        if (value > now)
        {
            evidenceIssues.Add(new($"{prefix}_TIME_IN_FUTURE", $"{label}时间为未来时间，不可信。"));
            return false;
        }
        if (now - value > maxAge)
        {
            evidenceIssues.Add(new($"{prefix}_EXPIRED", $"{label}已过期，不可信。"));
            return false;
        }
        return true;
    }

    private static string BuildText(
        ApproachGuidanceAction action, string callsign, string runway,
        double? goAroundAltitudeMeters, List<ApproachGuidanceIssue> reasons)
    {
        switch (action)
        {
            case ApproachGuidanceAction.ContinueApproach:
                // Never a bare "continue" when something is not yet
                // stable or the runway is not trusted clear: name it.
                return reasons.Count == 0
                    ? $"{callsign}，继续进近，跑道{runway}。"
                    : $"{callsign}，继续进近，跑道{runway}。注意：" +
                      string.Join("；", reasons.Select(r => r.Message.TrimEnd('。'))) +
                      "。未满足稳定进近条件不得着陆。";
            case ApproachGuidanceAction.HandoffToTower:
                // Handoff only; this is not a landing clearance.
                return $"{callsign}，联系塔台，跑道{runway}。";
            case ApproachGuidanceAction.GoAround:
                // No invented altitude or heading: without a supplied
                // altitude, fall back to the published procedure.
                return goAroundAltitudeMeters is { } altitude
                    ? $"{callsign}，复飞，上升到{altitude:0}米。"
                    : $"{callsign}，复飞，按公布复飞程序上升，等待进一步指令。";
            default:
                return string.Empty;
        }
    }

    private static ApproachGuidanceResult Reject(
        List<ApproachGuidanceIssue> issues,
        List<ApproachGuidanceIssue> evidenceIssues) => new()
        {
            Status = ApproachGuidanceStatus.Rejected,
            Action = ApproachGuidanceAction.None,
            Issues = issues,
            EvidenceIssues = evidenceIssues
        };

    private static string? ValidateCallsign(string? raw, List<ApproachGuidanceIssue> issues)
    {
        var callsign = raw?.Trim();
        if (string.IsNullOrWhiteSpace(callsign) || callsign.Length > 32
            || callsign.Any(character => char.IsControl(character)))
        {
            issues.Add(new("INVALID_CALLSIGN", "呼号缺失、超长或含控制字符。"));
            return null;
        }
        return callsign;
    }

    private string? ValidateAirportId(string? raw, List<ApproachGuidanceIssue> issues)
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

    private string? ValidateRunway(string? raw, List<ApproachGuidanceIssue> issues)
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

    private static string NormalizeCallsign(string? raw) =>
        string.Concat((raw ?? string.Empty).Where(c => !char.IsWhiteSpace(c)))
            .ToUpperInvariant();

    private static void CheckInteger(
        double? value, double min, double max,
        string code, string message, List<ApproachGuidanceIssue> issues)
    {
        if (value is { } number
            && (!double.IsFinite(number) || number != Math.Truncate(number)
                || number < min || number > max))
            issues.Add(new(code, message));
    }
}
