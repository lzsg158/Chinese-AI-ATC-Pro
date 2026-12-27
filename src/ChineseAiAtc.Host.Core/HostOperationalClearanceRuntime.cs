using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Identity and intent from the registered session, never from a review file.</summary>
public sealed record HostClearanceInstructionContext(
    string AircraftKey, string SessionId, string Callsign, AtcStation Station,
    FlightPhase Phase, long? ActivePlanVersion, AtcIntent Intent);

/// <summary>
/// Candidate from a trusted controller instruction producer. It is not an approval.
/// Bind it to the exact context instance supplied for this attempt.
/// </summary>
public sealed record HostClearanceInstructionCandidate(
    HostClearanceInstructionContext Context,
    string AirportId,
    AtcPhraseologyClearanceContext Fields,
    RealAtcRouteResolution? RouteResolution = null,
    int? CurrentSegmentIndex = null);

/// <summary>
/// In-process trusted source of current airport, route and instruction fields.
/// Must return an already captured snapshot promptly; no pilot reports, AI guesses,
/// file-preview evidence, blocking network I/O or inferred clearance values.
/// </summary>
public interface IHostClearanceInstructionSource
{
    HostClearanceInstructionCandidate? GetCandidate(HostClearanceInstructionContext context);
}

/// <summary>
/// Explicit composition of independent instruction, evidence and controller approval
/// dependencies. The desktop default does not install a synthetic runtime.
/// </summary>
public sealed class HostOperationalClearanceRuntime
{
    public HostOperationalClearanceRuntime(
        IHostClearanceInstructionSource instructions,
        IOperationalClearanceEvidenceProvider evidence,
        IAtcPhraseologyClearanceAuthority authority)
    {
        Instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
        Gate = new OperationalClearanceGate(evidence ?? throw new ArgumentNullException(nameof(evidence)));
        Authority = authority ?? throw new ArgumentNullException(nameof(authority));
    }

    internal IHostClearanceInstructionSource Instructions { get; }
    internal OperationalClearanceGate Gate { get; }
    internal IAtcPhraseologyClearanceAuthority Authority { get; }
}

public enum HostClearanceAttemptStatus
{
    NotApplicable,
    RuntimeUnavailable,
    SessionChanged,
    AlreadyAttempted,
    CandidateUnavailable,
    Rejected,
    Generated
}

/// <summary>Text generation only. A generated result is not a playback or device receipt.</summary>
public sealed record HostClearanceAttempt(
    HostClearanceAttemptStatus Status,
    AtcPhraseologyResult? Phraseology = null);
