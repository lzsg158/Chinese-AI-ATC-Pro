using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>One external real-flight row prepared for display.</summary>
public sealed record HostExternalFlightTargetView
{
    public string StableKey { get; init; } = string.Empty;
    public string SourceId { get; init; } = string.Empty;
    public string SourceLabel { get; init; } = string.Empty;
    public string TargetKey { get; init; } = string.Empty;
    public string Callsign { get; init; } = "—";
    public string AircraftType { get; init; } = "—";
    public string ObservedAtText { get; init; } = string.Empty;
    public string PositionText { get; init; } = string.Empty;
    public string AltitudeText { get; init; } = "—";
    public string SpeedText { get; init; } = "—";
    public string HeadingText { get; init; } = "—";
    public string RouteText { get; init; } = "—";
}

/// <summary>Read-only external real-flight lane; never mixed with simulator traffic.</summary>
public sealed record HostExternalFlightView
{
    public bool IsConnected { get; init; }
    public bool IsStale { get; init; }
    public bool IsComplete { get; init; } = true;
    public string SourceId { get; init; } = string.Empty;
    public string SourceLabel { get; init; } = string.Empty;
    public string ObservedAtText { get; init; } = "—";
    public string LegendText { get; init; } = HostExternalFlightWorkspace.NotConnectedLegend;
    public string SeparateLaneLegendText { get; init; } =
        HostExternalFlightWorkspace.SeparateLaneLegend;
    public string StatusText { get; init; } = HostExternalFlightWorkspace.NotConnectedStatus;
    public IReadOnlyList<HostExternalFlightTargetView> Targets { get; init; } = [];
    public int InvalidTargetCount { get; init; }
    public int DuplicateTargetCount { get; init; }
}

/// <summary>
/// MOD-38 / R04.10, R16.04: display an optional external real-flight snapshot in its
/// own lane. It never adds targets to simulator traffic, creates ATC sessions, or
/// fills a missing snapshot with invented rows.
/// </summary>
public sealed class HostExternalFlightWorkspace
{
    public const string NotConnectedStatus = "未接入外部真实航班来源；不显示真实航班。";
    public const string NotConnectedLegend = "外部真实航班（接口预留，未接入）";
    public const string SeparateLaneLegend =
        "外部真实航班（外部数据源）与模拟器交通分开显示，不合并、不触发管制。";
    public const string InvalidSourceStatus = "外部来源标识无效，未显示真实航班。";
    public const string SourceConfusionStatus =
        "外部来源与模拟器来源混淆，未显示真实航班。";
    public const string IncompleteStatus = "外部快照不完整，未显示真实航班。";
    public const string StaleStatus = "外部数据已过期，未显示真实航班。";
    public const string ConnectedEmptyStatus = "外部来源已连接，当前没有外部真实航班。";
    public static readonly TimeSpan DefaultMaxObservationAge = TimeSpan.FromSeconds(30);

    public HostExternalFlightView View { get; private set; } = new();

    /// <summary>Clears the lane; this is the only state used when no provider is installed.</summary>
    public void Clear()
    {
        View = new HostExternalFlightView();
    }

    /// <summary>
    /// Applies an external snapshot as a separate read-only lane. Invalid, incomplete,
    /// stale or future-ambiguous data is not displayed and never replaced by simulator targets.
    /// </summary>
    public void Apply(
        ExternalFlightTrafficSnapshot? snapshot,
        DateTimeOffset now,
        TimeSpan? maxObservationAge = null)
    {
        if (snapshot is null)
        {
            Clear();
            return;
        }

        var nowUtc = now.ToUniversalTime();
        var maxAge = maxObservationAge ?? DefaultMaxObservationAge;
        if (maxAge <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(maxObservationAge));

        var sourceId = Clean(snapshot.SourceId, 64);
        var sourceLabel = Clean(snapshot.SourceLabel, 80);
        var observedAtUtc = snapshot.ObservedAtUtc.ToUniversalTime();
        if (sourceId is null || sourceLabel is null)
        {
            View = new HostExternalFlightView
            {
                StatusText = InvalidSourceStatus,
                SourceId = sourceId ?? string.Empty,
                SourceLabel = sourceLabel ?? string.Empty
            };
            return;
        }

        // Source separation (R04.10): a simulator source presented as an
        // external real-flight source is lane confusion; the whole
        // snapshot is refused instead of relabelled.
        if (TrafficClassificationSources.IsSimulatorSource(sourceId))
        {
            View = new HostExternalFlightView
            {
                StatusText = SourceConfusionStatus,
                SourceId = sourceId,
                SourceLabel = sourceLabel
            };
            return;
        }

        var age = nowUtc - observedAtUtc;
        var isStale = age > maxAge;
        var baseView = new HostExternalFlightView
        {
            IsConnected = true,
            IsComplete = snapshot.IsComplete,
            SourceId = sourceId,
            SourceLabel = sourceLabel,
            ObservedAtText = observedAtUtc.ToString(
                "yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
            IsStale = isStale,
            LegendText = $"外部真实航班（{sourceLabel}）"
        };

        if (!snapshot.IsComplete)
        {
            View = baseView with { StatusText = IncompleteStatus };
            return;
        }

        if (isStale)
        {
            View = baseView with { StatusText = StaleStatus };
            return;
        }

        var targets = new List<HostExternalFlightTargetView>();
        var invalidCount = 0;
        var duplicateCount = 0;
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var target in snapshot.Targets)
        {
            if (!TryCreateTargetView(target, sourceId, sourceLabel, out var row))
            {
                invalidCount++;
                continue;
            }

            if (!seenKeys.Add(row.TargetKey))
            {
                duplicateCount++;
                continue;
            }

            targets.Add(row);
        }

        targets.Sort((left, right) => string.CompareOrdinal(left.TargetKey, right.TargetKey));
        View = baseView with
        {
            Targets = targets,
            InvalidTargetCount = invalidCount,
            DuplicateTargetCount = duplicateCount,
            StatusText = targets.Count == 0 ? ConnectedEmptyStatus : "外部来源已连接。"
        };
    }

    private static bool TryCreateTargetView(
        ExternalFlightTarget target,
        string snapshotSourceId,
        string sourceLabel,
        out HostExternalFlightTargetView view)
    {
        view = new HostExternalFlightTargetView();
        if (target is null)
            return false;

        var targetSourceId = Clean(target.SourceId, 64);
        var targetKey = Clean(target.TargetKey, 128);
        if (targetSourceId is null
            || targetKey is null
            || !string.Equals(targetSourceId, snapshotSourceId, StringComparison.Ordinal)
            || target.LatitudeDegrees is not { } latitude
            || !double.IsFinite(latitude)
            || latitude is < -90 or > 90
            || target.LongitudeDegrees is not { } longitude
            || !double.IsFinite(longitude)
            || longitude is < -180 or > 180
            || !IsFiniteOrMissing(target.AltitudeFeet, -1500, 100000)
            || !IsFiniteOrMissing(target.GroundSpeedKnots, 0, 1500)
            || !IsFiniteOrMissing(target.HeadingDegrees, 0, 360))
            return false;

        // Same fail-closed classification model as every other lane:
        // external targets are confirmed read-only and can never
        // establish an ATC session.
        var classification = TrafficSourceSeparation.Classify(
            new TrafficClassificationEvidence
            {
                StableKey = FlightTrafficLaneKeys.ExternalReal(
                    snapshotSourceId, targetKey),
                Lane = TrafficSourceLane.ExternalRealFlight,
                ClaimedKind = TrafficObjectKind.ExternalRealFlight,
                Source = snapshotSourceId,
                Callsign = target.Callsign
            });
        if (!classification.IsKindConfirmed || classification.CanEstablishSession)
            return false;

        var callsign = Clean(target.Callsign, 32);
        var aircraftType = Clean(target.AircraftType, 64);
        var origin = Clean(target.OriginAirportId, 16);
        var destination = Clean(target.DestinationAirportId, 16);
        view = new HostExternalFlightTargetView
        {
            StableKey = FlightTrafficLaneKeys.ExternalReal(snapshotSourceId, targetKey),
            SourceId = snapshotSourceId,
            SourceLabel = sourceLabel,
            TargetKey = targetKey,
            Callsign = string.IsNullOrWhiteSpace(callsign) ? "—" : callsign,
            AircraftType = string.IsNullOrWhiteSpace(aircraftType) ? "—" : aircraftType,
            ObservedAtText = target.ObservedAtUtc.ToUniversalTime().ToString(
                "yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture),
            PositionText = string.Create(
                CultureInfo.InvariantCulture,
                $"{target.LatitudeDegrees!.Value:0.00000}, {target.LongitudeDegrees!.Value:0.00000}"),
            AltitudeText = target.AltitudeFeet is { } altitude
                ? altitude.ToString("N0", CultureInfo.InvariantCulture) + " ft"
                : "—",
            SpeedText = target.GroundSpeedKnots is { } speed
                ? speed.ToString("N0", CultureInfo.InvariantCulture) + " kt"
                : "—",
            HeadingText = target.HeadingDegrees is { } heading
                ? heading.ToString("000", CultureInfo.InvariantCulture) + "°"
                : "—",
            RouteText = origin is null && destination is null
                ? "—"
                : $"{(origin ?? "—")} → {(destination ?? "—")}"
        };
        return true;
    }

    /// <summary>
    /// Reserved provider entry point. It is intentionally not called by the current Host:
    /// with no provider installed, the lane remains empty and never shows simulated targets.
    /// </summary>
    public async Task RefreshAsync(
        IExternalFlightTrafficSource? source,
        DateTimeOffset? now = null,
        TimeSpan? maxObservationAge = null,
        CancellationToken cancellationToken = default)
    {
        if (source is null)
        {
            Clear();
            return;
        }

        try
        {
            var snapshot = await source.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
            if (snapshot is null)
            {
                Clear();
                View = View with { StatusText = "外部来源返回空快照，未显示真实航班。" };
                return;
            }

            Apply(snapshot, now ?? DateTimeOffset.UtcNow, maxObservationAge);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            Clear();
            View = View with { StatusText = "外部来源读取失败，未显示真实航班。" };
        }
    }

    private static string? Clean(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > maxLength)
            return null;

        return trimmed.All(character => !char.IsControl(character)) ? trimmed : null;
    }

    private static bool IsFiniteOrMissing(double? value, double minimum, double maximum) =>
        value is null
        || (double.IsFinite(value.Value) && value.Value >= minimum && value.Value <= maximum);
}
