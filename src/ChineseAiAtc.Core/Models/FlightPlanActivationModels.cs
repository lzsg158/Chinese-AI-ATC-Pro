namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Explicit, pilot-confirmed activation request for one already accepted plan
/// preview. Version 0 and unconfirmed requests are rejected by AtcSession.
/// </summary>
public sealed record FlightPlanActivationRequest
{
    public long PreviewVersion { get; init; }
    public bool PilotConfirmed { get; init; }
    public string? Callsign { get; init; }
    public SimBriefPlanResult? Plan { get; init; }
    public AiracCompatibilityResult? Airac { get; init; }
    public AircraftCompatibilityResult? Aircraft { get; init; }
}

/// <summary>
/// Active plan context bound to one ATC session. This is not a navigable route:
/// navigation identity remains unverified until trusted navigation data is connected.
/// </summary>
public sealed record ActiveFlightPlan
{
    public long PreviewVersion { get; init; }
    public SimBriefPlanResult Plan { get; init; } = new();
    public AiracCompatibilityResult? Airac { get; init; }
    public AircraftCompatibilityResult? Aircraft { get; init; }
    public DateTimeOffset ConfirmedAtUtc { get; init; }
    /// <summary>Always false until an independent navigation adapter validates the route.</summary>
    public bool NavigationIdentityValidated { get; init; }
    public bool RouteSyntaxValid { get; init; }
    public bool AirAcVerified => Airac?.IsAccepted == true;
    public bool AircraftVerified => Aircraft is not null;
}

public sealed record FlightPlanActivationResult
{
    public bool IsAccepted { get; init; }
    public string Message { get; init; } = string.Empty;
    public ActiveFlightPlan? ActivePlan { get; init; }
}
