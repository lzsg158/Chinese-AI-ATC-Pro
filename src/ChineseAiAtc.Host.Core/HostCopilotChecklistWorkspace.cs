using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-local wrapper around the deterministically tested MOD-21 checklist
/// session. It exposes manual operations only: no simulator data, audio output,
/// global hotkeys or automatic item confirmation.
/// </summary>
public sealed class HostCopilotChecklistWorkspace
{
    private readonly CopilotChecklistSession _session;

    public HostCopilotChecklistWorkspace(CopilotChecklistSession? session = null)
    {
        _session = session ?? new CopilotChecklistSession();
    }

    public CopilotChecklistSnapshot Snapshot() => _session.Snapshot();

    public CopilotChecklistActionResult SetAircraftClass(ChecklistAircraftClass aircraftClass) =>
        _session.SetAircraftClass(aircraftClass);

    public CopilotChecklistActionResult SetPhase(CopilotChecklistPhase phase) =>
        _session.SetPhase(phase);

    public CopilotChecklistActionResult ReadCurrent() => _session.ReadCurrent();

    public CopilotChecklistActionResult ConfirmCurrent() => _session.ConfirmCurrent();

    public CopilotChecklistActionResult ResetCurrentPhase() => _session.ResetCurrentPhase();

    public CopilotChecklistActionResult ReportGoAround() => _session.ReportGoAround();
}
