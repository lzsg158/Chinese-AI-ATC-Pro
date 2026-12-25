using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Offline cloud-availability boundary (R16.12). It records only states explicitly
/// reported by cloud adapters; it never performs network calls, never throws because
/// of an outage, and never gates local basic ATC. Providers that add account, SMS,
/// backup or speech features must check <see cref="CanUse"/> for those optional
/// features only. Local control, manual radio text and local records must not depend
/// on this class.
/// </summary>
public sealed class CloudServiceContinuity
{
    private readonly Dictionary<CloudDependentFeature, CloudFeatureStatus> _statuses = [];
    private readonly Func<DateTimeOffset> _clock;

    public CloudServiceContinuity(Func<DateTimeOffset>? clock = null)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// Local deterministic ATC is always available. This property exists so callers can
    /// show the boundary explicitly and must not be removed when cloud features are added.
    /// </summary>
    public bool LocalBasicAtcAvailable => true;

    public void ReportAvailable(CloudDependentFeature feature, string? detail = null) =>
        Report(feature, CloudServiceState.Available, CloudFailureKind.None, detail);

    public void ReportDegraded(CloudDependentFeature feature, CloudFailureKind failure, string? detail = null) =>
        Report(feature, CloudServiceState.Degraded, failure, detail);

    public void ReportUnavailable(CloudDependentFeature feature, CloudFailureKind failure, string? detail = null) =>
        Report(feature, CloudServiceState.Unavailable, failure, detail);

    /// <summary>
    /// Records one adapter report. An unavailable/degraded report without a failure kind
    /// is treated as <see cref="CloudFailureKind.ServiceFailure"/>; a failure kind is
    /// never required from callers during an outage. <see cref="CloudServiceState.Available"/>
    /// always clears the failure kind.
    /// </summary>
    public void Report(
        CloudDependentFeature feature,
        CloudServiceState state,
        CloudFailureKind failure = CloudFailureKind.None,
        string? detail = null)
    {
        if (!Enum.IsDefined(feature))
            throw new ArgumentOutOfRangeException(nameof(feature));
        if (!Enum.IsDefined(state))
            throw new ArgumentOutOfRangeException(nameof(state));
        if (!Enum.IsDefined(failure))
            throw new ArgumentOutOfRangeException(nameof(failure));

        if (state == CloudServiceState.Available)
        {
            failure = CloudFailureKind.None;
        }
        else if (state is CloudServiceState.Degraded or CloudServiceState.Unavailable
                 && failure == CloudFailureKind.None)
        {
            failure = CloudFailureKind.ServiceFailure;
        }
        else if (state == CloudServiceState.Unknown)
        {
            failure = CloudFailureKind.None;
        }

        _statuses[feature] = new CloudFeatureStatus
        {
            Feature = feature,
            State = state,
            Failure = failure,
            Explanation = BuildExplanation(state, failure, detail),
            ObservedAtUtc = _clock()
        };
    }

    /// <summary>
    /// True only after the feature was explicitly reported available. Unknown, degraded
    /// and unavailable features are all treated as not usable.
    /// </summary>
    public bool CanUse(CloudDependentFeature feature) =>
        _statuses.TryGetValue(feature, out var status)
        && status.State == CloudServiceState.Available;

    public CloudFeatureStatus GetStatus(CloudDependentFeature feature)
    {
        if (!Enum.IsDefined(feature))
            throw new ArgumentOutOfRangeException(nameof(feature));

        if (_statuses.TryGetValue(feature, out var status))
            return status;

        return new CloudFeatureStatus
        {
            Feature = feature,
            State = CloudServiceState.Unknown,
            Failure = CloudFailureKind.None,
            Explanation = "尚未取得云服务状态；不视为可用，本地基础管制继续。",
            ObservedAtUtc = _clock()
        };
    }

    public CloudContinuitySnapshot Snapshot()
    {
        var features = Enum.GetValues<CloudDependentFeature>()
            .Select(GetStatus)
            .ToList();
        return new CloudContinuitySnapshot
        {
            Features = features,
            LocalBasicAtcAvailable = true,
            CapturedAtUtc = _clock()
        };
    }

    private static string BuildExplanation(
        CloudServiceState state,
        CloudFailureKind failure,
        string? detail)
    {
        if (state == CloudServiceState.Available)
            return string.IsNullOrWhiteSpace(detail) ? "云服务可用。" : detail.Trim();

        if (state == CloudServiceState.Unknown)
            return "云服务状态未知；不视为可用，本地基础管制继续。";

        var reason = failure switch
        {
            CloudFailureKind.QuotaExceeded => "云服务额度已用尽",
            CloudFailureKind.Arrears => "云服务欠费",
            CloudFailureKind.ServiceFailure => "云服务故障",
            CloudFailureKind.NetworkFailure => "网络不可达",
            CloudFailureKind.Migration => "云服务迁移中",
            CloudFailureKind.NotConfigured => "云服务未配置",
            _ => "云服务不可用"
        };
        var suffix = state == CloudServiceState.Degraded
            ? "；仅云端功能受限，本地基础管制继续。"
            : "；仅云端功能不可用，本地基础管制继续。";
        return string.IsNullOrWhiteSpace(detail)
            ? reason + suffix
            : $"{detail.Trim()}：{reason}{suffix}";
    }
}
