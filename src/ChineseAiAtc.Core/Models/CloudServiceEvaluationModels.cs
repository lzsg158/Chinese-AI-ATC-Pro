namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Monthly public-price evaluation record for domestic cloud services (R16.10). It records
/// what public pages state together with qualification conditions and capture dates so no
/// permanent free service or price is promised from memory. It is not a provider selection.
/// </summary>
public sealed record CloudServiceEvaluation
{
    public int SchemaVersion { get; init; } = 1;
    public string EvaluationId { get; init; } = string.Empty;
    public DateOnly CapturedOn { get; init; }
    public string Currency { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string Scope { get; init; } = string.Empty;
    public bool AccountVerified { get; init; }
    public string SelectionStatus { get; init; } = string.Empty;
    public List<string> Limitations { get; init; } = [];
    public List<CloudServiceProvider> Providers { get; init; } = [];
}

public sealed record CloudServiceProvider
{
    public string ProviderId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Service { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string Qualification { get; init; } = string.Empty;
    public string VerificationStatus { get; init; } = string.Empty;
    public List<CloudServiceFreeTier> FreeTiers { get; init; } = [];
    public List<CloudServicePrice> Prices { get; init; } = [];
    public List<CloudServiceEvaluationSource> Sources { get; init; } = [];
    public List<string> Notes { get; init; } = [];
}

public sealed record CloudServiceFreeTier
{
    public string Audience { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public string Unit { get; init; } = string.Empty;
    public string Validity { get; init; } = string.Empty;
    public string Condition { get; init; } = string.Empty;
    public string SourceId { get; init; } = string.Empty;
}

public sealed record CloudServicePrice
{
    public string PricingModel { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;
    public decimal? Quantity { get; init; }
    public decimal? MinQuantity { get; init; }
    public decimal? MaxQuantity { get; init; }
    public decimal? TotalPrice { get; init; }
    public decimal UnitPrice { get; init; }
    public string PriceUnit { get; init; } = string.Empty;
    public string Validity { get; init; } = string.Empty;
    public string Condition { get; init; } = string.Empty;
    public string SourceId { get; init; } = string.Empty;
}

public sealed record CloudServiceEvaluationSource
{
    public string SourceId { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Url { get; init; } = string.Empty;
    public DateOnly RetrievedOn { get; init; }
    public string PageUpdated { get; init; } = string.Empty;
    public string EvidenceType { get; init; } = string.Empty;
}

public enum CloudServiceEvaluationIssueSeverity
{
    Warning,
    Error
}

public sealed record CloudServiceEvaluationIssue(
    string Code,
    CloudServiceEvaluationIssueSeverity Severity,
    string Path,
    string Message);

public sealed record CloudServiceEvaluationValidationResult(IReadOnlyList<CloudServiceEvaluationIssue> Issues)
{
    public bool IsValid => Issues.All(issue => issue.Severity != CloudServiceEvaluationIssueSeverity.Error);
    public int ErrorCount => Issues.Count(issue => issue.Severity == CloudServiceEvaluationIssueSeverity.Error);
    public int WarningCount => Issues.Count(issue => issue.Severity == CloudServiceEvaluationIssueSeverity.Warning);
}
