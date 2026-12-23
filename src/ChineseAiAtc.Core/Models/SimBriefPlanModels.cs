namespace ChineseAiAtc.Core.Models;

/// <summary>MOD-12 SimBrief authorization state. Unknown is default and rejects.</summary>
public enum SimBriefAuthorizationState { Unknown, NotAuthorized, Authorized, Expired, Revoked }

/// <summary>Where plan payload came from. No real network fetch is wired yet.</summary>
public enum SimBriefPlanSource { Unknown, SyntheticFixture, OperatorProvided }

public sealed record SimBriefAuthorization
{
    public SimBriefAuthorizationState State { get; init; }
    /// <summary>Opaque reference to a stored credential. Never a plaintext token.</summary>
    public string? CredentialReferenceId { get; init; }
    public DateTimeOffset? ExpiresAtUtc { get; init; }
}

/// <summary>Raw offline SimBrief-like payload. All fields nullable: missing is never guessed.</summary>
public sealed record SimBriefPlanPayload
{
    public SimBriefPlanSource Source { get; init; }
    public string? Callsign { get; init; }
    public string? AircraftType { get; init; }
    public string? OriginIcao { get; init; }
    public string? DestinationIcao { get; init; }
    public string? AlternateIcao { get; init; }
    public double? CruiseAltitudeFeet { get; init; }
    public IReadOnlyList<string?>? RouteTokens { get; init; }
    public string? Sid { get; init; }
    public string? Star { get; init; }
    public string? AiracCycle { get; init; }
}

public sealed record SimBriefPlanIssue(string Code, string Message);

public enum SimBriefPlanStatus { Rejected, ParsedWithWarnings, Parsed }

public sealed record SimBriefPlanResult
{
    public SimBriefPlanStatus Status { get; init; }
    public bool IsAccepted => Status != SimBriefPlanStatus.Rejected;
    public string? Callsign { get; init; }
    public string? AircraftType { get; init; }
    public string? OriginIcao { get; init; }
    public string? DestinationIcao { get; init; }
    public string? AlternateIcao { get; init; }
    public int? CruiseAltitudeFeet { get; init; }
    public IReadOnlyList<string> RouteTokens { get; init; } = [];
    public string? Sid { get; init; }
    public string? Star { get; init; }
    public string? AiracCycle { get; init; }
    /// <summary>Always false until a real SimBrief network fetch is wired and verified.</summary>
    public bool ActuallyFetchedFromSimBrief { get; init; }
    public IReadOnlyList<SimBriefPlanIssue> Issues { get; init; } = [];
    public string Message { get; init; } = "SimBrief 计划未解析。";
}
