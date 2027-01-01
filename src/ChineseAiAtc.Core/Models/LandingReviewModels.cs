namespace ChineseAiAtc.Core.Models;

/// <summary>着陆评分（阈值取自 OpenFrequency core/flight_analyzer.py 与 flight_report.py，MIT）。</summary>
public sealed record LandingGrade
{
    public required string Description { get; init; }
    public required string ChineseDescription { get; init; }
    public required string Grade { get; init; }
}

public sealed record LandingReview
{
    public required string Score { get; init; }
    public required string GradeDescription { get; init; }
    public required string Comment { get; init; }
    public required double GForce { get; init; }
    public required int Bounces { get; init; }
    public required double TouchdownSpeedKnots { get; init; }
    public required double FlapsFraction { get; init; }
    public required double HeadingStabilityDegrees { get; init; }
    public IReadOnlyList<string> Issues { get; init; } = Array.Empty<string>();
}
