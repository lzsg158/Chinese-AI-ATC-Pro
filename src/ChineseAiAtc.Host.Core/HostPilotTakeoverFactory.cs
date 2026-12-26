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
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(audio);
        return new HostPilotTakeoverCoordinator(
            workspace,
            voiceGuidance: new HostVoiceRadarGuidanceCoordinator(
                workspace, audio, clock: clock),
            linkage: new HostAutopilotLinkageCoordinator(workspace, clock: clock),
            sequencing: new HostApproachSequenceCoordinator(workspace, clock: clock),
            approachGuidance: new HostApproachGuidanceCoordinator(workspace, clock: clock),
            runwayConflict: new HostRunwayConflictCoordinator(workspace, clock: clock),
            clock: clock);
    }
}
