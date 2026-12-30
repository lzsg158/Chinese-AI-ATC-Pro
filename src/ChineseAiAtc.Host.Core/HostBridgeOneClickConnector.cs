namespace ChineseAiAtc.Host.Core;

/// <summary>Lifecycle of one one-click Bridge connection attempt.</summary>
public enum HostBridgeOneClickState
{
    Idle,
    Discovering,
    Starting,
    WaitingForReady,
    Connected
}

/// <summary>Why a one-click connection attempt did not reach Connected.</summary>
public enum HostBridgeOneClickFailure
{
    None,
    BridgeNotFound,
    InvalidBridgePath,
    LaunchFailed,
    ExitedBeforeReady,
    TimedOutWaitingForReady,
    SimConnectRuntimeMissing,
    Cancelled,
    ConnectionInProgress
}

/// <summary>
/// One started Bridge connection session. <see cref="IsConnected"/> must only
/// be true on real connection evidence (for the live Bridge: the session's
/// SimConnect-connected flag), never merely because a process was started.
/// </summary>
public interface IBridgeConnectionHandle : IAsyncDisposable
{
    bool IsConnected { get; }

    /// <summary>True when the started session ended before/without connecting.</summary>
    bool HasExited { get; }

    /// <summary>Last known failure detail from the session, if any.</summary>
    string? FailureReason { get; }
}

/// <summary>
/// Starts a Bridge connection session for a validated Bridge executable path.
/// Abstracted so the one-click state machine is testable without a real
/// Bridge process or MSFS.
/// </summary>
public interface IBridgeConnectionLauncher
{
    Task<IBridgeConnectionHandle> StartAsync(string bridgePath, CancellationToken cancellationToken);
}

public sealed record HostBridgeOneClickOptions
{
    public TimeSpan ReadyTimeout { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Optional pre-launch SimConnect runtime detection. When supplied and
    /// no game/SDK-provided copy exists, connect fails before launching the
    /// Bridge with plain-language repair guidance (never "find a DLL").
    /// </summary>
    public Func<HostSimConnectRuntimeResult>? SimConnectRuntimeDetector { get; init; }

    /// <summary>Injectable delay so tests do not wait in real time.</summary>
    public Func<TimeSpan, CancellationToken, Task> Delay { get; init; } =
        static (delay, token) => Task.Delay(delay, token);
}

public sealed record HostBridgeOneClickResult(
    bool Success,
    bool AlreadyConnected,
    string? BridgePath,
    HostBridgeOneClickFailure Failure,
    string Message);

/// <summary>
/// One-click Bridge connection: resolve the Bridge executable (explicit path,
/// otherwise the bundled copy beside the Host or in its bridge subfolder),
/// start it through <see cref="IBridgeConnectionLauncher"/>, then wait for
/// real connection evidence with a bounded timeout.
///
/// Fail-closed rules: an explicitly supplied but unusable path is rejected
/// instead of silently falling back; a missing bundled Bridge is reported,
/// never guessed; process start alone is never reported as connected. On any
/// failure the previous stable state (Idle, or an existing live connection)
/// is preserved and the reason is kept in <see cref="LastFailureMessage"/>.
/// </summary>
public sealed class HostBridgeOneClickConnector : IAsyncDisposable
{
    private readonly IBridgeConnectionLauncher _launcher;
    private readonly string _hostBaseDirectory;
    private readonly HostBridgeOneClickOptions _options;
    private readonly object _gate = new();
    private IBridgeConnectionHandle? _handle;
    private HostBridgeOneClickState _state = HostBridgeOneClickState.Idle;
    private string _statusText = "未连接。";
    private string? _connectedBridgePath;
    private string? _lastFailureMessage;
    private int _attemptInProgress;

    public HostBridgeOneClickConnector(
        IBridgeConnectionLauncher launcher,
        string hostBaseDirectory,
        HostBridgeOneClickOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(launcher);
        if (string.IsNullOrWhiteSpace(hostBaseDirectory))
            throw new ArgumentException("Host 程序目录不能为空。", nameof(hostBaseDirectory));
        _launcher = launcher;
        _hostBaseDirectory = hostBaseDirectory;
        _options = options ?? new HostBridgeOneClickOptions();
        if (_options.ReadyTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(options), "等待就绪超时必须为正数。");
        if (_options.PollInterval <= TimeSpan.Zero || _options.PollInterval > _options.ReadyTimeout)
            throw new ArgumentOutOfRangeException(nameof(options), "轮询间隔必须为正数且不大于超时。");
        ArgumentNullException.ThrowIfNull(_options.Delay);
    }

    /// <summary>Raised on every state/status change; handlers must not throw.</summary>
    public event Action<HostBridgeOneClickState, string>? StatusChanged;

    public HostBridgeOneClickState State
    {
        get { lock (_gate) return _state; }
    }

    public string StatusText
    {
        get { lock (_gate) return _statusText; }
    }

    public string? ConnectedBridgePath
    {
        get { lock (_gate) return _connectedBridgePath; }
    }

    public string? LastFailureMessage
    {
        get { lock (_gate) return _lastFailureMessage; }
    }

    public async Task<HostBridgeOneClickResult> ConnectAsync(
        string? preferredBridgePath,
        CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _attemptInProgress, 1) == 1)
        {
            return new HostBridgeOneClickResult(false, false, null,
                HostBridgeOneClickFailure.ConnectionInProgress,
                "已有一次一键连接正在进行，请等待其完成。");
        }

        try
        {
            // An existing live connection is preserved untouched; a stale one
            // (session already ended) is dropped before a fresh attempt.
            IBridgeConnectionHandle? stale = null;
            lock (_gate)
            {
                if (_handle is { HasExited: false } && _state == HostBridgeOneClickState.Connected)
                {
                    return new HostBridgeOneClickResult(true, true, _connectedBridgePath,
                        HostBridgeOneClickFailure.None,
                        "Bridge 已连接，无需重复连接。");
                }
                stale = _handle;
                _handle = null;
                _connectedBridgePath = null;
            }
            if (stale is not null)
                await DisposeQuietlyAsync(stale).ConfigureAwait(false);

            SetStatus(HostBridgeOneClickState.Discovering, "正在查找 Bridge 程序…");
            string bridgePath;
            if (!string.IsNullOrWhiteSpace(preferredBridgePath))
            {
                if (!HostBridgeConnectionSettingsStore.IsUsableBridgePath(preferredBridgePath))
                {
                    return Fail(HostBridgeOneClickFailure.InvalidBridgePath,
                        "指定的 Bridge 路径无效：需要已存在的 "
                        + HostBridgeConnectionSettingsStore.BridgeExecutableName
                        + " 绝对路径。请用“浏览...”重新选择，或清空路径后一键连接使用内置 Bridge。");
                }
                bridgePath = preferredBridgePath.Trim();
            }
            else
            {
                var discovered = HostBridgeConnectionSettingsStore
                    .DiscoverBundledBridgePath(_hostBaseDirectory);
                if (discovered is null)
                {
                    return Fail(HostBridgeOneClickFailure.BridgeNotFound,
                        "未找到内置 Bridge：Host 同目录及 bridge 子目录下都没有 "
                        + HostBridgeConnectionSettingsStore.BridgeExecutableName
                        + "。请确认使用的是完整的一体化包，或用“浏览...”手动选择 Bridge。");
                }
                bridgePath = discovered;
            }

            if (_options.SimConnectRuntimeDetector is { } detectRuntime)
            {
                HostSimConnectRuntimeResult runtime;
                try
                {
                    runtime = detectRuntime();
                }
                catch (Exception)
                {
                    runtime = new HostSimConnectRuntimeResult(false, null,
                        HostSimConnectRuntimeSource.NotFound,
                        HostSimConnectRuntimeDetector.MissingGuidance);
                }
                if (!runtime.Found)
                {
                    return Fail(HostBridgeOneClickFailure.SimConnectRuntimeMissing,
                        runtime.Message);
                }
            }

            SetStatus(HostBridgeOneClickState.Starting, "正在启动 Bridge…");
            IBridgeConnectionHandle handle;
            try
            {
                handle = await _launcher.StartAsync(bridgePath, cancellationToken)
                    .ConfigureAwait(false)
                    ?? throw new InvalidOperationException("Bridge 启动器返回了空会话。");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return Fail(HostBridgeOneClickFailure.Cancelled, "一键连接已取消。");
            }
            catch (Exception error)
            {
                return Fail(HostBridgeOneClickFailure.LaunchFailed,
                    $"无法启动 Bridge：{error.Message}");
            }

            SetStatus(HostBridgeOneClickState.WaitingForReady,
                "Bridge 已启动，正在等待 SimConnect 连接…（请确认 MSFS 2024 已进入实际飞行）");
            var waited = TimeSpan.Zero;
            while (true)
            {
                if (handle.IsConnected)
                {
                    lock (_gate)
                    {
                        _handle = handle;
                        _connectedBridgePath = bridgePath;
                        _lastFailureMessage = null;
                    }
                    SetStatus(HostBridgeOneClickState.Connected, "Bridge 已连接。");
                    return new HostBridgeOneClickResult(true, false, bridgePath,
                        HostBridgeOneClickFailure.None, "Bridge 已连接。");
                }
                if (handle.HasExited)
                {
                    var reason = handle.FailureReason;
                    await DisposeQuietlyAsync(handle).ConfigureAwait(false);
                    return Fail(HostBridgeOneClickFailure.ExitedBeforeReady,
                        "Bridge 在连接成功前已退出"
                        + (string.IsNullOrWhiteSpace(reason) ? "。" : $"：{reason}。")
                        + "常见原因：MSFS 2024 未运行或未进入飞行，或游戏自带的 SimConnect 组件损坏"
                        + "（请在 Steam / Xbox 应用里对 MSFS 2024 做一次验证/修复；不需要手动找 DLL，"
                        + "也不需要安装开发 SDK）。");
                }
                if (waited >= _options.ReadyTimeout)
                {
                    await DisposeQuietlyAsync(handle).ConfigureAwait(false);
                    return Fail(HostBridgeOneClickFailure.TimedOutWaitingForReady,
                        $"等待 SimConnect 连接超时（{Math.Round(_options.ReadyTimeout.TotalSeconds)} 秒）。"
                        + "请确认 MSFS 2024 已启动并进入实际飞行，再点一键连接。");
                }
                try
                {
                    await _options.Delay(_options.PollInterval, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    await DisposeQuietlyAsync(handle).ConfigureAwait(false);
                    return Fail(HostBridgeOneClickFailure.Cancelled, "一键连接已取消。");
                }
                waited += _options.PollInterval;
            }
        }
        finally
        {
            Interlocked.Exchange(ref _attemptInProgress, 0);
        }
    }

    public async Task DisconnectAsync()
    {
        IBridgeConnectionHandle? handle;
        lock (_gate)
        {
            handle = _handle;
            _handle = null;
            _connectedBridgePath = null;
        }
        if (handle is not null)
            await DisposeQuietlyAsync(handle).ConfigureAwait(false);
        SetStatus(HostBridgeOneClickState.Idle, "未连接。");
    }

    public async ValueTask DisposeAsync() => await DisconnectAsync().ConfigureAwait(false);

    /// <summary>
    /// Records the failure and restores the previous stable state: Connected
    /// only if a live handle still exists, otherwise Idle. The failed attempt
    /// never replaces a working connection.
    /// </summary>
    private HostBridgeOneClickResult Fail(HostBridgeOneClickFailure failure, string message)
    {
        HostBridgeOneClickState restored;
        lock (_gate)
        {
            _lastFailureMessage = message;
            restored = _handle is { HasExited: false }
                ? HostBridgeOneClickState.Connected
                : HostBridgeOneClickState.Idle;
            if (restored == HostBridgeOneClickState.Idle)
                _connectedBridgePath = null;
        }
        SetStatus(restored, message);
        return new HostBridgeOneClickResult(false, false, null, failure, message);
    }

    private void SetStatus(HostBridgeOneClickState state, string statusText)
    {
        lock (_gate)
        {
            _state = state;
            _statusText = statusText;
        }
        StatusChanged?.Invoke(state, statusText);
    }

    private static async Task DisposeQuietlyAsync(IBridgeConnectionHandle handle)
    {
        try
        {
            await handle.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Cleanup failure must not mask the connection result.
        }
    }
}
