using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Builds the default R04.09 unified pilot-takeover entry point with every
/// existing automatic coordinator wired to the same session workspace and
/// shared audio manager. The factory only composes existing coordinators;
/// it does not feed them telemetry, apply clearances or change a station.
/// </summary>
public static class HostPilotTakeoverFactory
{
    public static HostPilotTakeoverCoordinator CreateDefault(
        HostSessionWorkspace workspace,
        GlobalAudioManager audio,
        Func<DateTimeOffset>? clock = null) =>
        CreateDefaultSet(workspace, audio, clock).Takeover;

    /// <summary>
    /// Creates all default coordinators once so the takeover entry point and
    /// dedicated operator windows share the same instances. The taxi
    /// guidance coordinator is included for the MOD-10 operator console but
    /// is not part of the R04.09 takeover list.
    /// </summary>
    public static HostAutomationCoordinators CreateDefaultSet(
        HostSessionWorkspace workspace,
        GlobalAudioManager audio,
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(audio);
        var voice = new HostVoiceRadarGuidanceCoordinator(workspace, audio, clock: clock);
        var linkage = new HostAutopilotLinkageCoordinator(workspace, clock: clock);
        var sequencing = new HostApproachSequenceCoordinator(workspace, clock: clock);
        var approachGuidance = new HostApproachGuidanceCoordinator(workspace, clock: clock);
        var runwayConflict = new HostRunwayConflictCoordinator(workspace, clock: clock);
        return new HostAutomationCoordinators
        {
            Takeover = new HostPilotTakeoverCoordinator(
                workspace,
                voiceGuidance: voice,
                linkage: linkage,
                sequencing: sequencing,
                approachGuidance: approachGuidance,
                runwayConflict: runwayConflict,
                clock: clock),
            VoiceGuidance = voice,
            Linkage = linkage,
            Sequencing = sequencing,
            ApproachGuidance = approachGuidance,
            RunwayConflict = runwayConflict,
            TaxiGuidance = new HostTaxiGuidanceCoordinator(workspace, clock: clock)
        };
    }
}
