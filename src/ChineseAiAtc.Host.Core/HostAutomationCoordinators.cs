using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// The full set of default Host automation coordinators created for one
/// desktop session. The unified pilot-takeover coordinator and every
/// coordinator it propagates to share the same workspace, audio manager
/// and clock, so a dedicated operator window and the takeover button talk
/// to the same instances instead of inventing parallel state.
/// This type only composes existing coordinators; it does not feed them
/// telemetry, apply clearances, change a station or execute anything.
/// </summary>
public sealed class HostAutomationCoordinators
{
    public required HostPilotTakeoverCoordinator Takeover { get; init; }
    public required HostVoiceRadarGuidanceCoordinator VoiceGuidance { get; init; }
    public required HostAutopilotLinkageCoordinator Linkage { get; init; }
    public required HostApproachSequenceCoordinator Sequencing { get; init; }
    public required HostApproachGuidanceCoordinator ApproachGuidance { get; init; }
    public required HostRunwayConflictCoordinator RunwayConflict { get; init; }
    public required HostTaxiGuidanceCoordinator TaxiGuidance { get; init; }
}
