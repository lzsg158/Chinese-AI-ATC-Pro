namespace ChineseAiAtc.Core.Models;

/// <summary>MOD-12 SimBrief authorization state. Unknown is default and rejects.</summary>
public enum SimBriefAuthorizationState { Unknown, NotAuthorized, Authorized, Expired, Revoked }

/// <summary>Origin of parser input; a successful production fetch is reported separately by the provider.</summary>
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

/// <summary>One OFP navlog fix exactly as supplied by the operator's file.
/// Coordinates are not validated against any navigation database.</summary>
public sealed record SimBriefNavlogFix
{
    public string Identifier { get; init; } = string.Empty;
    public string? Name { get; init; }
    public string? PointType { get; init; }
    public double? LatitudeDegrees { get; init; }
    public double? LongitudeDegrees { get; init; }
    public string? ViaAirway { get; init; }
}

/// <summary>Navlog parsing never claims that fixes or coordinates were verified.</summary>
public sealed record SimBriefNavlogParseResult
{
    public IReadOnlyList<SimBriefNavlogFix> Fixes { get; init; } = [];
    public IReadOnlyList<SimBriefPlanIssue> Issues { get; init; } = [];
    public bool IsAvailable => Fixes.Count > 0;
    /// <summary>Always false: OFP coordinates are not cross-checked with FMS/MSFS data.</summary>
    public bool NavigationIdentityValidated => false;
}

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
    /// <summary>Structured OFP route syntax. Navigation identity is never validated here.</summary>
    public SimBriefRouteParseResult? RouteAnalysis { get; init; }
    public string? Sid { get; init; }
    public string? Star { get; init; }
    public string? AiracCycle { get; init; }
    /// <summary>OFP navlog entries only; missing or invalid entries are reported, never inferred.</summary>
    public IReadOnlyList<SimBriefNavlogFix> Navlog { get; init; } = [];
    /// <summary>True only for an accepted response retrieved by the production HTTP provider; not a product/live acceptance flag.</summary>
    public bool ActuallyFetchedFromSimBrief { get; init; }
    public IReadOnlyList<SimBriefPlanIssue> Issues { get; init; } = [];
    public string Message { get; init; } = "SimBrief 计划未解析。";
}
