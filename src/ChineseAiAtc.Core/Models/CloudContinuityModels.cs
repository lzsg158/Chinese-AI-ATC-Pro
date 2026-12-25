namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Optional cloud-dependent features (R16.12). Local deterministic ATC, manual radio
/// text and local flight records do not belong to this list and must stay available
/// when any cloud feature fails.
/// </summary>
public enum CloudDependentFeature
{
    Account,
    SmsVerification,
    CloudBackup,
    SpeechSynthesis
}

public enum CloudServiceState
{
    Unknown,
    Available,
    Degraded,
    Unavailable
}

public enum CloudFailureKind
{
    None,
    QuotaExceeded,
    Arrears,
    ServiceFailure,
    NetworkFailure,
    Migration,
    NotConfigured
}

/// <summary>
/// Last reported state of one optional cloud feature. The explanation is user-facing
/// and always states that local basic control continues; it is not a claim that the
/// cloud feature works.
/// </summary>
public sealed record CloudFeatureStatus
{
    public CloudDependentFeature Feature { get; init; }
    public CloudServiceState State { get; init; }
    public CloudFailureKind Failure { get; init; } = CloudFailureKind.None;
    public string Explanation { get; init; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; init; }
}

/// <summary>
/// Point-in-time view of cloud feature availability. Local basic ATC is reported as
/// independent of every cloud state and has no failure condition.
/// </summary>
public sealed record CloudContinuitySnapshot
{
    public List<CloudFeatureStatus> Features { get; init; } = [];
    public bool LocalBasicAtcAvailable { get; init; } = true;
    public DateTimeOffset CapturedAtUtc { get; init; }
}
