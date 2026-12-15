namespace ChineseAiAtc.Core.Models;

public enum FrequencyPlanIssueSeverity
{
    Warning,
    Error
}

public sealed record FrequencyPlanIssue(
    string Code,
    FrequencyPlanIssueSeverity Severity,
    string Path,
    string Message);

public sealed record FrequencyPlanValidationResult(IReadOnlyList<FrequencyPlanIssue> Issues)
{
    public bool IsValid => Issues.All(issue => issue.Severity != FrequencyPlanIssueSeverity.Error);
    public int ErrorCount => Issues.Count(issue => issue.Severity == FrequencyPlanIssueSeverity.Error);
    public int WarningCount => Issues.Count(issue => issue.Severity == FrequencyPlanIssueSeverity.Warning);
}
