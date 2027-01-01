namespace ChineseAiAtc.Core.Models;

/// <summary>MOD-12 SimBrief authorization state. Unknown is default and rejects.</summary>
public enum SimBriefAuthorizationState { Unknown, NotAuthorized, Authorized, Expired, Revoked }

/// <summary>Origin of parser input; a successful production fetch is reported separately by the provider.</summary>
public enum SimBriefPlanSource { Unknown, SyntheticFixture, OperatorProvided, ManualInput }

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
    public double? PlannedAltitudeFeet { get; init; }
    // OFP planning value only; neither a published speed limit nor a measured airspeed.
    public double? PlannedIndicatedAirspeedKnots { get; init; }
    public string? PlannedElapsedTimeRaw { get; init; }
    public string? Stage { get; init; }
    public bool? IsProcedure { get; init; }
    // OFP TOC/TOD are calculated points, not AIRAC facility identifiers.
    public bool IsPlanningMarker => string.Equals(Identifier, "TOC", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Identifier, "TOD", StringComparison.OrdinalIgnoreCase);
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
    /// <summary>Input origin; production fetch truth is carried separately by ActuallyFetchedFromSimBrief.</summary>
    public SimBriefPlanSource Source { get; init; }
    /// <summary>True only if an AI actually generated, selected or altered plan content.</summary>
    public bool AiInvolved { get; init; }
    public bool IsAccepted => Status != SimBriefPlanStatus.Rejected;
    public string? Callsign { get; init; }
    public string? AircraftType { get; init; }
    // Declared identifiers, not proof of a simulator facility. For manual
    // plans these may be query hints from explicit input or live observations.
    public string? OriginIcao { get; init; }
    public string? DestinationIcao { get; init; }
    public string? AlternateIcao { get; init; }
    /// <summary>Explicitly selected catalogue keys for manual plans; not ICAO claims.</summary>
    public string? OriginAirportRecordId { get; init; }
    public string? DestinationAirportRecordId { get; init; }
    public string? AlternateAirportRecordId { get; init; }
    public int? CruiseAltitudeFeet { get; init; }
    public IReadOnlyList<string> RouteTokens { get; init; } = [];
    /// <summary>Structured OFP route syntax. Navigation identity is never validated here.</summary>
    public SimBriefRouteParseResult? RouteAnalysis { get; init; }
    public string? Sid { get; init; }
    public string? Star { get; init; }
    public string? AiracCycle { get; init; }
    /// <summary>OFP navlog entries only; missing or invalid entries are reported, never inferred.</summary>
    public IReadOnlyList<SimBriefNavlogFix> Navlog { get; init; } = [];
    public string? PlannedDepartureRunway { get; init; }
    public string? PlannedArrivalRunway { get; init; }
    /// <summary>True only for an accepted response retrieved by the production HTTP provider; not a product/live acceptance flag.</summary>
    public bool ActuallyFetchedFromSimBrief { get; init; }
    public string SourceDisclosure => ActuallyFetchedFromSimBrief
        ? "SimBrief 官方网络读取"
        : Source switch
        {
            SimBriefPlanSource.SyntheticFixture => "合成测试样本",
            SimBriefPlanSource.OperatorProvided => "操作员提供的离线 OFP 文件",
            SimBriefPlanSource.ManualInput => "手动输入",
            _ => "未知来源"
        };
    public string AiInvolvementDisclosure => AiInvolved
        ? "AI 参与了计划内容"
        : "AI 未参与计划生成、修改或替换";
    public IReadOnlyList<SimBriefPlanIssue> Issues { get; init; } = [];
    public string Message { get; init; } = "SimBrief 计划未解析。";
}
