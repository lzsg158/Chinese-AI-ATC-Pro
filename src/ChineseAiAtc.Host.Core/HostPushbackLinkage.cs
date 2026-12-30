namespace ChineseAiAtc.Host.Core;

/// <summary>
/// PC-21 thin linkage between the main window's 500 ms Bridge timer and the one
/// shared <see cref="HostAutoPushbackWorkspace"/>. The main window drives it for
/// the whole run (including while the pushback window is closed), so auto mode,
/// approval de-duplication and STOP availability survive window close/reopen.
/// Re-entrant ticks are dropped while a command is in flight; state/message
/// transitions are reported once for logging.
/// </summary>
public sealed class HostPushbackLinkage
{
    private readonly Action<HostPushbackStatus>? _onTransition;
    private bool _busy;
    private (HostPushbackState State, string Message)? _lastReported;

    public HostPushbackLinkage(HostAutoPushbackWorkspace workspace,
        Action<HostPushbackStatus>? onTransition = null)
    {
        Workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _onTransition = onTransition;
    }

    public HostAutoPushbackWorkspace Workspace { get; }
    public HostPushbackStatus Status => Workspace.Status;

    /// <summary>Timer tick: observe and, in auto mode, start exactly once.</summary>
    public async Task<HostPushbackStatus> TickAsync(
        CancellationToken cancellationToken = default)
    {
        if (_busy)
            return Workspace.Status;
        _busy = true;
        try
        {
            return Report(await Workspace.ObserveAndAutoStartAsync(cancellationToken)
                .ConfigureAwait(false));
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Observe-only tick for disconnected / no-telemetry branches.</summary>
    public HostPushbackStatus Observe() => Report(Workspace.Observe());

    /// <summary>Bridge disconnect/shutdown revocation; never blindly sends STOP.</summary>
    public HostPushbackStatus Revoke(string reason) => Report(Workspace.Revoke(reason));

    private HostPushbackStatus Report(HostPushbackStatus status)
    {
        var key = (status.State, status.Message);
        if (_lastReported != key)
        {
            _lastReported = key;
            _onTransition?.Invoke(status);
        }
        return status;
    }
}
