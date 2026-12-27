namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Result readiness for the deterministic phraseology template layer.
/// Degraded still returns a broadcastable conservative phrase, but never invents
/// missing values or a next unit.
/// </summary>
public enum AtcPhraseologyStatus
{
    Ready,
    Degraded,
    Unavailable
}

/// <summary>
/// Supported phraseology scenarios. "Instruction" and "Clearance" scenarios
/// require a caller-validated clearance context before any permission wording
/// can be emitted.
/// </summary>
public enum AtcPhraseologyScenario
{
    Unknown,
    CheckIn,
    ClearanceRequest,
    ClearanceInstruction,
    PushbackRequest,
    PushbackInstruction,
    TaxiRequest,
    TaxiInstruction,
    ReadyForDeparture,
    LineUpAndWaitInstruction,
    TakeoffInstruction,
    DepartureInstruction,
    CenterInstruction,
    ApproachInstruction,
    LandingInstruction,
    RunwayCrossingInstruction,
    GoAroundReport,
    CancelClearance,
    Handoff,
    ReadbackCorrection,
    ReportAltitude,
    ReportSpeed,
    ReportHeading
}

public enum AtcPhraseologyAltitudeInstruction
{
    None,
    Climb,
    Descend,
    Maintain
}

/// <summary>
/// Timing for an explicit handoff/contact-next-unit phrase. Conditional values
/// are required when the handoff happens after takeoff, landing, approach
/// establishment or a go-around.
/// </summary>
public enum AtcPhraseologyHandoffCondition
{
    Immediate,
    AfterTakeoff,
    AfterLanding,
    AfterEstablished,
    AfterGoAround
}

public enum AtcPhraseologyLineKind
{
    Broadcast,
    Handoff,
    Degraded,
    ReadbackCorrection
}

/// <summary>
/// Optional caller-supplied clearance context. Only a context explicitly marked
/// <see cref="ClearanceValidationStatus.ValidatedForControllerReview"/> may be
/// used as an authorized value. Pilot-reported values from <see cref="AtcRequest"/>
/// are never treated as authorization.
/// </summary>
public sealed record AtcPhraseologyClearanceContext
{
    public ClearanceValidationStatus Status { get; init; } = ClearanceValidationStatus.Rejected;
    public AtcPhraseologyScenario Scenario { get; init; } = AtcPhraseologyScenario.Unknown;

    // Clearance request / clearance instruction data.
    public string? Destination { get; init; }
    public string? RouteOrDepartureProcedure { get; init; }
    public int? InitialAltitudeFeet { get; init; }
    public string? Squawk { get; init; }

    // Ground movement / runway data.
    public string? Stand { get; init; }
    public string? TaxiRoute { get; init; }
    // Exact operational proposal route ID, not the spoken route description.
    public string? GroundRouteId { get; init; }
    public string? HoldShortPoint { get; init; }
    public string? Runway { get; init; }

    // Climb / descent / enroute / approach data.
    public int? AssignedAltitudeFeet { get; init; }
    public AtcPhraseologyAltitudeInstruction AltitudeInstruction { get; init; }
    public int? AssignedHeadingDegrees { get; init; }
    public int? AssignedSpeedKnots { get; init; }
    public string? DirectToFix { get; init; }
    public string? ApproachGuidance { get; init; }

    // Wind and cancellation data.
    public int? WindDirectionDegrees { get; init; }
    public int? WindSpeedKnots { get; init; }
    public string? CancelledClearance { get; init; }

    public IReadOnlyList<ClearanceValidationFailure>? ValidationFailures { get; init; }
}

/// <summary>
/// Immutable snapshot presented to a trusted controller authority, only after
/// the operational review succeeds. The authority must verify every spoken
/// instruction field, not just the proposal's runway or ground-route ID.
/// </summary>
public sealed record AtcPhraseologyApprovalRequest(
    OperationalClearanceProposal Proposal,
    OperationalClearanceContext SessionContext,
    ClearanceValidationResult Review,
    AtcPhraseologyTemplateRequest Phraseology,
    long? ActivePlanVersion,
    DateTimeOffset RequestedAtUtc);

public sealed record AtcPhraseologyApprovalDecision(
    AtcPhraseologyApprovalRequest Request,
    string ApprovalId,
    DateTimeOffset ApprovedAtUtc,
    DateTimeOffset ExpiresAtUtc);

public sealed record AtcPhraseologyReadbackCase(
    ReadbackInstruction? Instruction,
    ReadbackVerificationResult? Verification);

/// <summary>
/// Input to the phraseology template layer. RouteResolution is optional and
/// must already have been resolved offline (when supplied) with the existing
/// project FrequencyPlan passed to RealAtcRouteResolver.Resolve.
/// </summary>
public sealed record AtcPhraseologyTemplateRequest
{
    public AtcRequest Request { get; init; } = new();
    public AtcPhraseologyClearanceContext? ClearanceContext { get; init; }
    public RealAtcRouteResolution? RouteResolution { get; init; }
    public int? CurrentSegmentIndex { get; init; }
    public AtcPhraseologyReadbackCase? ReadbackCase { get; init; }

    /// <summary>
    /// Optional explicit timing for <see cref="AtcPhraseologyScenario.Handoff"/>.
    /// When omitted, the service infers it from the clearance context scenario
    /// or the current/next unit kinds.
    /// </summary>
    public AtcPhraseologyHandoffCondition? HandoffCondition { get; init; }

    /// <summary>
    /// Optional explicit scenario. When omitted, the clearance context scenario
    /// (if any) is used, then the request intent is mapped conservatively.
    /// </summary>
    public AtcPhraseologyScenario? Scenario { get; init; }
}

public sealed record AtcPhraseologyReadbackItem(
    string Field,
    string Value,
    bool Required = true);

public sealed record AtcPhraseologyIssue(string Code, string Message);

public sealed record AtcPhraseologyLine(
    int Sequence,
    AtcPhraseologyLineKind Kind,
    string Text,
    string? ControllerUnitId = null,
    string? ControllerUnitDisplayName = null,
    decimal? FrequencyMHz = null);

public sealed record AtcPhraseologySafetyNote
{
    public string Summary { get; init; } = string.Empty;
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();
    public bool IsClearanceAuthorized { get; init; }

    /// <summary>
    /// Always false: reported values are never used as authorization basis.
    /// </summary>
    public bool UsesReportedValuesAsAuthorization => false;
}

public sealed record AtcPhraseologyReportedValues
{
    public string Callsign { get; init; } = string.Empty;
    public int? ReportedAltitudeFeet { get; init; }
    public int? ReportedSpeedKnots { get; init; }
    public int? ReportedHeadingDegrees { get; init; }
    public string? ReportedRunway { get; init; }
    public string? ReportedRoute { get; init; }
}

public sealed record AtcPhraseologyAuthorizedValues
{
    public string? Destination { get; init; }
    public string? RouteOrDepartureProcedure { get; init; }
    public int? InitialAltitudeFeet { get; init; }
    public string? Squawk { get; init; }
    public string? Stand { get; init; }
    public string? TaxiRoute { get; init; }
    public string? HoldShortPoint { get; init; }
    public string? Runway { get; init; }
    public int? AssignedAltitudeFeet { get; init; }
    public AtcPhraseologyAltitudeInstruction AltitudeInstruction { get; init; }
    public int? AssignedHeadingDegrees { get; init; }
    public int? AssignedSpeedKnots { get; init; }
    public string? DirectToFix { get; init; }
    public string? ApproachGuidance { get; init; }
    public int? WindDirectionDegrees { get; init; }
    public int? WindSpeedKnots { get; init; }
    public string? CancelledClearance { get; init; }
}

public sealed record AtcPhraseologyResult
{
    public AtcPhraseologyStatus Status { get; init; } = AtcPhraseologyStatus.Unavailable;
    public AtcPhraseologyScenario Scenario { get; init; } = AtcPhraseologyScenario.Unknown;
    public string Callsign { get; init; } = string.Empty;
    public string SpokenCallsign { get; init; } = string.Empty;
    public AtcStation Station { get; init; }
    public AtcIntent RecognizedIntent { get; init; }
    public double RecognitionConfidence { get; init; }
    public IReadOnlyList<AtcPhraseologyLine> Lines { get; init; } = Array.Empty<AtcPhraseologyLine>();
    public IReadOnlyList<AtcPhraseologyReadbackItem> ExpectedReadbacks { get; init; } =
        Array.Empty<AtcPhraseologyReadbackItem>();
    public IReadOnlyList<AtcPhraseologyIssue> Issues { get; init; } = Array.Empty<AtcPhraseologyIssue>();
    public string? ControllerUnitId { get; init; }
    public string? ControllerUnitDisplayName { get; init; }
    public decimal? FrequencyMHz { get; init; }
    public decimal? FrequencySpacingKHz { get; init; }
    public string? NextControllerUnitId { get; init; }
    public string? NextControllerUnitDisplayName { get; init; }
    public decimal? NextFrequencyMHz { get; init; }
    public string? CurrentSegmentId { get; init; }
    public string? NextSegmentId { get; init; }
    public string? RouteId { get; init; }
    public bool IsNaturalRouteEndpoint { get; init; }
    public AtcPhraseologyHandoffCondition? HandoffCondition { get; init; }
    public bool RequiresOperationalValidation { get; init; }
    public AtcPhraseologySafetyNote SafetyNote { get; init; } = new();
    public AtcPhraseologyReportedValues ReportedValues { get; init; } = new();
    public AtcPhraseologyAuthorizedValues? AuthorizedValues { get; init; }
    public string? ClearanceApprovalId { get; init; }
    public string? ClearanceProposalId { get; init; }
    public string? ClearanceEvidenceSnapshotId { get; init; }
    // Delivery must revalidate current context and expiry; generation alone is not delivery.
    public DateTimeOffset? ClearanceExpiresAtUtc { get; init; }

    /// <summary>
    /// Ordered broadcast text for a single speech turn. Lines remain available
    /// separately for callers that want to speak them one by one.
    /// </summary>
    public string Text => string.Join(" ", Lines.Select(line => line.Text));
}

public static class AtcPhraseologyIssueCodes
{
    public const string RequestMissing = "REQUEST_MISSING";
    public const string IntentUnrecognized = "INTENT_UNRECOGNIZED";
    public const string CallsignMissing = "CALLSIGN_MISSING";
    public const string ClearanceContextMissing = "CLEARANCE_CONTEXT_MISSING";
    public const string ClearanceNotValidated = "CLEARANCE_NOT_VALIDATED";
    public const string ClearanceDestinationMissing = "CLEARANCE_DESTINATION_MISSING";
    public const string ClearanceRouteMissing = "CLEARANCE_ROUTE_MISSING";
    public const string ClearanceInitialAltitudeMissing = "CLEARANCE_INITIAL_ALTITUDE_MISSING";
    public const string ClearanceSquawkMissing = "CLEARANCE_SQUAWK_MISSING";
    public const string ClearanceSquawkInvalid = "CLEARANCE_SQUAWK_INVALID";
    public const string TaxiRouteMissing = "TAXI_ROUTE_MISSING";
    public const string TaxiHoldPointMissing = "TAXI_HOLD_POINT_MISSING";
    public const string PushbackTaxiDataMissing = "PUSHBACK_TAXI_DATA_MISSING";
    public const string RunwayMissing = "RUNWAY_MISSING";
    public const string RunwayInvalid = "RUNWAY_INVALID";
    public const string WindMissing = "WIND_MISSING";
    public const string WindInvalid = "WIND_INVALID";
    public const string AltitudeMissing = "ALTITUDE_MISSING";
    public const string AltitudeInvalid = "ALTITUDE_INVALID";
    public const string AltitudeDirectionMissing = "ALTITUDE_DIRECTION_MISSING";
    public const string HeadingInvalid = "HEADING_INVALID";
    public const string SpeedInvalid = "SPEED_INVALID";
    public const string DirectFixMissing = "DIRECT_FIX_MISSING";
    public const string ApproachGuidanceMissing = "APPROACH_GUIDANCE_MISSING";
    public const string DepartureInstructionMissing = "DEPARTURE_INSTRUCTION_MISSING";
    public const string CenterInstructionMissing = "CENTER_INSTRUCTION_MISSING";
    public const string CancelTypeMissing = "CANCEL_TYPE_MISSING";
    public const string RouteResolutionMissing = "ROUTE_RESOLUTION_MISSING";
    public const string RouteUnavailable = "ROUTE_UNAVAILABLE";
    public const string RouteSegmentsMissing = "ROUTE_SEGMENTS_MISSING";
    public const string CurrentSegmentIndexInvalid = "CURRENT_SEGMENT_INDEX_INVALID";
    public const string RouteSegmentInvalid = "ROUTE_SEGMENT_INVALID";
    public const string HandoffChainMismatch = "HANDOFF_CHAIN_MISMATCH";
    public const string NextSegmentUnavailable = "NEXT_SEGMENT_UNAVAILABLE";
    public const string ReadbackCaseMissing = "READBACK_CASE_MISSING";
    public const string ReadbackVerificationInvalid = "READBACK_VERIFICATION_INVALID";
    public const string ReportAltitudeMissing = "REPORT_ALTITUDE_MISSING";
    public const string ReportSpeedMissing = "REPORT_SPEED_MISSING";
    public const string ReportHeadingMissing = "REPORT_HEADING_MISSING";
    public const string ForbiddenBroadcastText = "FORBIDDEN_BROADCAST_TEXT";
}
