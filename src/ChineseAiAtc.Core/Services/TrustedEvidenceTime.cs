using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Shared fail-closed evidence binding for the MOD-07 offline services
/// (R04.08 voice guidance, V07 linkage): the source must be on the existing
/// <see cref="RunwayEvidenceSources"/> whitelist (the same semantics as
/// R04.06/R04.07/V06, no parallel trust system), and the observation must
/// carry a UTC time that is neither in the future nor older than the
/// caller's maximum age relative to a UTC evaluation time. Unknown is
/// rejected, never defaulted.
/// </summary>
internal static class TrustedEvidenceTime
{
    /// <summary>
    /// Validates source + times, appending (code, message) issues. Returns
    /// the evaluation time when it is usable, otherwise null.
    /// </summary>
    public static DateTimeOffset? Validate(
        string? source,
        DateTimeOffset? observedAtUtc,
        DateTimeOffset? evaluationTimeUtc,
        TimeSpan evidenceMaxAge,
        List<(string Code, string Message)> issues)
    {
        if (!RunwayEvidenceSources.IsTrusted(source))
            issues.Add(("SOURCE_UNTRUSTED",
                "证据来源不在受信白名单内，按未知处理，已拒绝。"));

        DateTimeOffset? now = null;
        if (evaluationTimeUtc is not { } evaluationTime)
            issues.Add(("MISSING_EVALUATION_TIME", "缺少 UTC 评估时间，无法证明数据新鲜度。"));
        else if (evaluationTime.Offset != TimeSpan.Zero)
            issues.Add(("EVALUATION_TIME_NOT_UTC", "评估时间必须为 UTC。"));
        else
            now = evaluationTime;

        if (observedAtUtc is not { } observed)
            issues.Add(("OBSERVED_TIME_MISSING", "缺少 UTC 观测时间，按未知处理。"));
        else if (observed.Offset != TimeSpan.Zero)
            issues.Add(("OBSERVED_TIME_NOT_UTC", "观测时间必须为 UTC。"));
        else if (now is { } at)
        {
            if (observed > at)
                issues.Add(("OBSERVED_TIME_IN_FUTURE", "观测时间为未来时间，不可信。"));
            else if (at - observed > evidenceMaxAge)
                issues.Add(("EVIDENCE_EXPIRED", "观测数据已过期，不可信。"));
        }

        return now;
    }
}
