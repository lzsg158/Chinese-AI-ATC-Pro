using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Services;

public enum MetarTimestampResolutionStatus
{
    Resolved,
    InvalidDateGroup,
    FutureObservation,
    AmbiguousDate
}

public sealed record MetarTimestampResolution(
    MetarTimestampResolutionStatus Status,
    DateTimeOffset? ObservationTimeUtc,
    TimeSpan? Age,
    string? Error)
{
    public bool Success => Status == MetarTimestampResolutionStatus.Resolved;
}

public enum MetarFreshnessStatus
{
    Fresh,
    Stale,
    FutureObservation,
    InvalidReportTime,
    InvalidPolicy
}

public sealed record MetarFreshnessPolicy(TimeSpan MaximumAge);

public sealed record MetarFreshnessAssessment(
    MetarFreshnessStatus Status,
    DateTimeOffset? ObservationTimeUtc,
    TimeSpan? Age,
    string? Error)
{
    public bool IsFresh => Status == MetarFreshnessStatus.Fresh;
}

/// <summary>
/// Resolves the day/hour/minute METAR group to the nearest valid UTC calendar
/// occurrence in the previous, current, or next month. It never silently
/// accepts a future report or guesses beyond that bounded calendar window.
/// </summary>
public static class MetarReportTimestampResolver
{
    public static MetarTimestampResolution Resolve(
        MetarObservation? observation,
        DateTimeOffset now)
    {
        if (observation is null
            || observation.DayOfMonth is < 1 or > 31
            || observation.HourUtc is < 0 or > 23
            || observation.MinuteUtc is < 0 or > 59)
        {
            return new(MetarTimestampResolutionStatus.InvalidDateGroup, null, null,
                "METAR observation date group is invalid.");
        }

        var nowUtc = now.ToUniversalTime();
        var candidates = new List<DateTimeOffset>(3);
        for (var offset = -1; offset <= 1; offset++)
        {
            DateTime month;
            try
            {
                month = new DateTime(nowUtc.Year, nowUtc.Month, 1, 0, 0, 0, DateTimeKind.Utc)
                    .AddMonths(offset);
            }
            catch (ArgumentOutOfRangeException)
            {
                continue;
            }

            if (observation.DayOfMonth > DateTime.DaysInMonth(month.Year, month.Month))
                continue;

            candidates.Add(new DateTimeOffset(
                month.Year, month.Month, observation.DayOfMonth,
                observation.HourUtc, observation.MinuteUtc, 0, TimeSpan.Zero));
        }

        if (candidates.Count == 0)
        {
            return new(MetarTimestampResolutionStatus.InvalidDateGroup, null, null,
                "METAR day does not form a valid date in the adjacent UTC calendar months.");
        }

        var ordered = candidates
            .Select(candidate => new
            {
                Candidate = candidate,
                DistanceTicks = Math.Abs((candidate - nowUtc).Ticks)
            })
            .OrderBy(item => item.DistanceTicks)
            .ToArray();

        if (ordered.Length > 1
            && ordered[0].DistanceTicks == ordered[1].DistanceTicks)
        {
            return new(MetarTimestampResolutionStatus.AmbiguousDate, null, null,
                "METAR date group is equally close to two calendar occurrences.");
        }

        var resolved = ordered[0].Candidate;
        var age = nowUtc - resolved;
        if (age < TimeSpan.Zero)
        {
            return new(MetarTimestampResolutionStatus.FutureObservation, resolved, age,
                "METAR observation time is in the future.");
        }

        return new(MetarTimestampResolutionStatus.Resolved, resolved, age, null);
    }
}

/// <summary>
/// Applies an explicit freshness limit to a resolved METAR timestamp.
/// This evaluator has no production default age limit.
/// </summary>
public static class MetarReportFreshnessEvaluator
{
    public static MetarFreshnessAssessment Evaluate(
        MetarObservation? observation,
        DateTimeOffset now,
        MetarFreshnessPolicy? policy)
    {
        if (policy is null || policy.MaximumAge <= TimeSpan.Zero
            || policy.MaximumAge > TimeSpan.FromDays(31))
        {
            return new(MetarFreshnessStatus.InvalidPolicy, null, null,
                "METAR maximum age must be greater than zero and no more than 31 days.");
        }

        var resolved = MetarReportTimestampResolver.Resolve(observation, now);
        if (resolved.Status == MetarTimestampResolutionStatus.FutureObservation)
        {
            return new(MetarFreshnessStatus.FutureObservation,
                resolved.ObservationTimeUtc, resolved.Age, resolved.Error);
        }

        if (!resolved.Success)
        {
            return new(MetarFreshnessStatus.InvalidReportTime, null, null, resolved.Error);
        }

        if (resolved.Age!.Value > policy.MaximumAge)
        {
            return new(MetarFreshnessStatus.Stale,
                resolved.ObservationTimeUtc, resolved.Age,
                "METAR report exceeds the configured maximum age.");
        }

        return new(MetarFreshnessStatus.Fresh,
            resolved.ObservationTimeUtc, resolved.Age, null);
    }
}
