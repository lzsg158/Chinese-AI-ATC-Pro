using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public enum HostPushbackState
{
    Disabled,
    WaitingForClearance,
    WaitingForConditions,
    Ready,
    Requesting,
    Started,
    Moving,
    Completed,
    Failed,
    Stopped
}

/// <summary>Read-only operator view of the offline auto-pushback orchestration.</summary>
public sealed record HostPushbackStatus(
    HostPushbackState State,
    bool AutoEnabled,
    string Message,
    bool CanStart,
    bool CanStop,
    bool ClearanceReadbackVerified,
    bool OnGround,
    double? GroundSpeedKnots,
    double? HeadingDegrees,
    DateTimeOffset ObservedAtUtc);

/// <summary>
/// Optional, fail-closed pushback orchestration (PC-21). One shared instance is
/// owned by the main window for the whole run: closing the pushback window must
/// never drop the auto mode, the attempted-approval de-duplication, or the
/// ability to STOP a pushback that may still be moving.
///
/// Manual and automatic starts are separate: a manual start does not require
/// <see cref="AutoEnabled"/> (PC_TEST_GUIDE PC-21 step 3), but every other gate
/// is identical. Automatic starts additionally require the verified readback to
/// be at most 120 seconds old. An approval that was attempted once is never
/// attempted again, even across generation/session/telemetry interruptions;
/// only a new approval whose gates all pass returns a terminal state to Ready.
///
/// Revocation (pilot takeover, telemetry loss, binding change) never blindly
/// sends STOP: the state fails closed and, while the binding still matches the
/// current Bridge process/generation, <see cref="HostPushbackStatus.CanStop"/>
/// stays true so the operator can explicitly STOP once. Real SimConnect
/// movement (TOGGLE_PUSHBACK) remains a computer/PC verification, never assumed.
/// </summary>
public sealed class HostAutoPushbackWorkspace
{
    private static readonly TimeSpan AutoReadbackMaxAge = TimeSpan.FromSeconds(120);
    private static readonly TimeSpan StopDetection = TimeSpan.FromSeconds(3);
    private const double MaxTelemetryAgeSeconds = 2.0;

    // Definite pre-write rejections: the command provably never reached the
    // Bridge, so the approval is not consumed. Automatic mode still never
    // retries it; only an explicit manual retry is allowed.
    private static readonly HashSet<string> PreWriteReasons = new(StringComparer.Ordinal)
    {
        "not_connected", "stale_telemetry", "control_changed_before_write",
        "request_id_exhausted"
    };

    private readonly Func<string?> selectedAircraftKey;
    private readonly Func<string, AtcSessionSummary?> sessionLookup;
    private readonly Func<string, HostClearanceReadback?> readbackLookup;
    private readonly Func<BridgeTelemetryObservation?> telemetry;
    private readonly Func<string, bool> pilotTakeoverActive;
    private readonly Func<string, bool> speechBusy;
    private readonly Func<bool, CancellationToken, Task<BridgePushbackResult>>? send;
    private readonly Func<DateTimeOffset> clock;
    private readonly Func<BridgeTelemetryObservation, double> telemetryAgeSeconds;

    /// <summary>Exact binding captured when a command is issued.</summary>
    private readonly record struct Binding(
        string Key, string SessionId, string ApprovalId, DateTimeOffset VerifiedAtUtc,
        Guid ProcessInstance, ulong Generation, ulong FlightSequence);

    private readonly HashSet<(string SessionId, string ApprovalId)> _attempted = [];
    private readonly HashSet<(string SessionId, string ApprovalId)> _autoBlocked = [];

    private string _key = string.Empty;
    private string _sessionId = string.Empty;
    private Guid _processInstance;
    private ulong _generation;
    private ulong _flightSequence;
    private bool _hasBinding;
    private Binding? _stopBinding;
    private bool _stopMayBeNeeded;
    private bool _startInFlight;
    private bool _stopInFlight;
    private bool _stopQueued;
    private bool _manualReady;
    private bool _autoReady;
    private DateTimeOffset _startedAt;
    private DateTimeOffset _lastMotionAt;
    private double _startHeading;
    private bool _movementSeen;
    private DateTimeOffset _stoppedSince;
    private HostPushbackState _state = HostPushbackState.Disabled;
    private string _message = "自动推出未启用；默认关闭。";
    private double? _speed;
    private double? _heading;
    private bool _onGround;
    private bool _paused = true;

    public HostAutoPushbackWorkspace(
        Func<string?> selectedAircraftKey,
        Func<string, AtcSessionSummary?> sessionLookup,
        Func<string, HostClearanceReadback?> readbackLookup,
        Func<BridgeTelemetryObservation?> telemetry,
        Func<string, bool>? pilotTakeoverActive = null,
        Func<string, bool>? speechBusy = null,
        Func<bool, CancellationToken, Task<BridgePushbackResult>>? send = null,
        Func<DateTimeOffset>? clock = null,
        Func<BridgeTelemetryObservation, double>? telemetryAgeSeconds = null)
    {
        this.selectedAircraftKey = selectedAircraftKey
            ?? throw new ArgumentNullException(nameof(selectedAircraftKey));
        this.sessionLookup = sessionLookup ?? throw new ArgumentNullException(nameof(sessionLookup));
        this.readbackLookup = readbackLookup ?? throw new ArgumentNullException(nameof(readbackLookup));
        this.telemetry = telemetry ?? throw new ArgumentNullException(nameof(telemetry));
        this.pilotTakeoverActive = pilotTakeoverActive ?? (_ => false);
        this.speechBusy = speechBusy ?? (_ => false);
        this.send = send;
        this.clock = clock ?? (() => DateTimeOffset.UtcNow);
        this.telemetryAgeSeconds = telemetryAgeSeconds
            ?? (observation => observation.CurrentAgeSeconds);
        Observe();
    }

    public bool AutoEnabled { get; private set; }
    public HostPushbackStatus Status { get; private set; } = default!;

    /// <summary>
    /// Operator opt-in for automatic starts. Disabling never stops an already
    /// started pushback and never disables motion/completion detection.
    /// </summary>
    public HostPushbackStatus SetAutoEnabled(bool enabled)
    {
        AutoEnabled = enabled;
        return Observe();
    }

    /// <summary>
    /// Re-evaluates state; when auto mode is enabled and every gate is satisfied
    /// this sends exactly one START for the current approval.
    /// </summary>
    public async Task<HostPushbackStatus> ObserveAndAutoStartAsync(
        CancellationToken cancellationToken = default)
    {
        var status = Observe();
        return AutoEnabled && _autoReady && status.State == HostPushbackState.Ready
            ? await StartCoreAsync(manual: false, cancellationToken).ConfigureAwait(false)
            : status;
    }

    /// <summary>
    /// Explicit operator revocation (Bridge disconnect, shutdown). Active
    /// pushback fails closed without blindly sending STOP; an explicit STOP
    /// remains possible while the binding still matches.
    /// </summary>
    public HostPushbackStatus Revoke(string reason)
    {
        if (_state is HostPushbackState.Started or HostPushbackState.Moving
            or HostPushbackState.Requesting)
        {
            _state = HostPushbackState.Failed;
            _message = reason;
            ResetMotion();
        }
        else if (_state == HostPushbackState.Ready)
        {
            _state = HostPushbackState.WaitingForConditions;
            _message = reason;
            _manualReady = false;
            _autoReady = false;
        }
        return PublishCurrent();
    }

    /// <summary>Re-evaluates telemetry/session state without sending a command.</summary>
    public HostPushbackStatus Observe()
    {
        var now = clock();
        var key = NormalizeKey(selectedAircraftKey());
        var summary = key.Length == 0 ? null : sessionLookup(key);
        var readback = key.Length == 0 ? null : readbackLookup(key);
        _manualReady = false;
        _autoReady = false;

        if (!TryReadTelemetry(out var observation, out var onGround, out var speed,
                out var heading, out var paused, out var flightSequence))
        {
            if (_state is HostPushbackState.Started or HostPushbackState.Moving
                or HostPushbackState.Requesting)
            {
                _state = HostPushbackState.Failed;
                _message = "推出期间遥测中断或不可靠；自动控制中止，请人工确认飞机；"
                    + "绑定未变时仍可显式停止推出。";
                ResetMotion();
            }
            else if (_state is not (HostPushbackState.Completed or HostPushbackState.Stopped
                or HostPushbackState.Failed))
            {
                _state = HostPushbackState.WaitingForConditions;
                _message = telemetry() is null
                    ? "未收到 Bridge 遥测；无法推出。"
                    : "遥测不可靠或已过期；无法推出。";
            }
            return Publish(key, summary, readback, onGround: false, speed: null,
                heading: null, paused: true, now);
        }

        var bindingChanged = !_hasBinding
            || !string.Equals(key, _key, StringComparison.Ordinal)
            || !string.Equals(summary?.SessionId ?? string.Empty, _sessionId,
                StringComparison.Ordinal)
            || observation.ProcessInstance != _processInstance
            || observation.Generation != _generation
            || flightSequence != _flightSequence;
        if (bindingChanged && _hasBinding
            && _state is HostPushbackState.Started or HostPushbackState.Moving
                or HostPushbackState.Requesting)
        {
            _state = HostPushbackState.Failed;
            _message = "模拟器代次、进程、飞行或会话已变化，推出自动控制中止；"
                + "未盲发 STOP，请人工确认飞机状态。";
            ResetMotion();
        }
        _key = key;
        _sessionId = summary?.SessionId ?? string.Empty;
        _processInstance = observation.ProcessInstance;
        _generation = observation.Generation;
        _flightSequence = flightSequence;
        _hasBinding = true;
        _onGround = onGround;
        _speed = speed;
        _heading = heading;
        _paused = paused;

        // Motion/completion/revocation detection runs regardless of AutoEnabled.
        if (_state is HostPushbackState.Started or HostPushbackState.Moving)
        {
            UpdateMotion(now, key, summary, onGround, speed, heading, paused);
            return Publish(key, summary, readback, onGround, speed, heading, paused, now);
        }
        if (_state == HostPushbackState.Requesting)
            return Publish(key, summary, readback, onGround, speed, heading, paused, now);

        EvaluateReadiness(now, key, summary, readback, onGround, speed, paused);
        return Publish(key, summary, readback, onGround, speed, heading, paused, now);
    }

    private void EvaluateReadiness(DateTimeOffset now, string key,
        AtcSessionSummary? summary, HostClearanceReadback? readback,
        bool onGround, double speed, bool paused)
    {
        var terminal = _state is HostPushbackState.Completed or HostPushbackState.Stopped
            or HostPushbackState.Failed;

        string? blocker = null;
        var verified = false;
        var readbackFromFuture = false;
        var readbackExpiredForAuto = false;
        var approvalAttempted = false;
        if (key.Length == 0 || summary is null)
        {
            blocker = "未选择 ATC 会话；无法推出。";
        }
        else if (!string.Equals(key, BridgeUserAircraftSessionTracker.AircraftKey,
            StringComparison.Ordinal))
        {
            blocker = "推出只绑定模拟器本机飞机会话；当前会话不能推出。";
        }
        else if (readback is not { Scenario: AtcPhraseologyScenario.PushbackInstruction }
            || readback.ApprovalId.Length == 0
            || !string.Equals(readback.SessionId, summary.SessionId, StringComparison.Ordinal)
            || summary.HasPendingReadback
            || summary.CurrentFlightPhase is not (FlightPhase.Parked or FlightPhase.Pushback))
        {
            blocker = null; // waiting for clearance below
        }
        else
        {
            verified = true;
            approvalAttempted = _attempted.Contains((summary.SessionId, readback.ApprovalId));
            readbackFromFuture = readback.VerifiedAtUtc > now;
            readbackExpiredForAuto = now - readback.VerifiedAtUtc > AutoReadbackMaxAge;
            blocker = StartBlocker(key, summary, onGround, speed, paused);
        }

        if (verified && !approvalAttempted && !readbackFromFuture && blocker is null)
        {
            _manualReady = true;
            _autoReady = !readbackExpiredForAuto
                && !_autoBlocked.Contains((summary!.SessionId, readback!.ApprovalId));
            if (_autoReady)
            {
                _state = HostPushbackState.Ready;
                _message = AutoEnabled
                    ? "条件满足；准备发出推出指令。"
                    : "条件满足；自动模式关闭，可点“立即开始推出”手动开始。";
            }
            else
            {
                _state = HostPushbackState.WaitingForConditions;
                _message = readbackExpiredForAuto
                    ? "推出许可复诵已超过 120 秒，自动模式不启动；确认仍在同一会话同一阶段后可手动开始。"
                    : "上次发送前被拒绝，自动模式不重试；可手动重试。";
            }
            return;
        }

        if (terminal)
        {
            // Terminal states only return to Ready for a new approval whose
            // gates all pass (handled above); the old approval never revives
            // and the terminal explanation is preserved.
            return;
        }

        if (!verified)
        {
            if (blocker is not null)
            {
                _state = HostPushbackState.WaitingForConditions;
                _message = blocker;
            }
            else if (AutoEnabled)
            {
                _state = HostPushbackState.WaitingForClearance;
                _message = "等待 ATC 推出许可并完成正确复诵。";
            }
            else
            {
                _state = HostPushbackState.Disabled;
                _message = "自动推出未启用；默认关闭。完成推出许可复诵后也可手动开始。";
            }
            return;
        }
        if (approvalAttempted)
        {
            _state = HostPushbackState.Completed;
            _message = "本次推出许可已处理过；需新的许可与复诵后才能再次推出。";
            return;
        }
        _state = HostPushbackState.WaitingForConditions;
        _message = readbackFromFuture
            ? "推出许可复诵时间在未来，不可信；不能推出。"
            : blocker ?? "条件不满足；不能推出。";
    }

    private string? StartBlocker(string key, AtcSessionSummary summary, bool onGround,
        double speed, bool paused)
    {
        if (!onGround) return "飞机不在机场地面；不能推出。";
        if (paused) return "模拟器已暂停；不能推出。";
        if (summary.CurrentFlightPhase is not (FlightPhase.Parked or FlightPhase.Pushback))
            return "飞机不处于停机/推出阶段；不能推出。";
        if (speed > 2.0) return "飞机已有地速；不能推出。";
        if (summary.HasPendingReadback) return "当前许可复诵尚未完成；不能推出。";
        if (summary.PendingHandoffStation is not null || summary.ExpectedNextStation is not null)
            return "存在待处理移交；不能推出。";
        if (pilotTakeoverActive(key)) return "飞行员已接管；不能推出。";
        if (speechBusy(key)) return "语音/复诵仍有播放或识别；不能推出。";
        return null;
    }

    private void UpdateMotion(DateTimeOffset now, string key, AtcSessionSummary? summary,
        bool onGround, double speed, double heading, bool paused)
    {
        if (pilotTakeoverActive(key))
        {
            _state = HostPushbackState.Failed;
            _message = "飞行员已接管，自动推出控制撤销；未盲发 STOP，"
                + "绑定未变时仍可显式停止推出。";
            ResetMotion();
            return;
        }
        if (!onGround || summary is null
            || !string.Equals(summary.SessionId, _sessionId, StringComparison.Ordinal))
        {
            _state = HostPushbackState.Failed;
            _message = "推出期间会话或地面状态变化，自动控制中止；请人工确认。";
            ResetMotion();
            return;
        }
        if (summary.CurrentFlightPhase == FlightPhase.Taxi)
        {
            CompleteMotion("飞机已进入滑行阶段；自动推出结束。");
            return;
        }
        if (summary.CurrentFlightPhase is not (FlightPhase.Parked or FlightPhase.Pushback))
        {
            _state = HostPushbackState.Failed;
            _message = "推出期间飞行阶段发生变化，自动控制中止；请人工确认。";
            ResetMotion();
            return;
        }
        if (paused)
        {
            // Paused time neither proves movement nor counts toward timeouts.
            if (_lastMotionAt != default && now > _lastMotionAt)
                _startedAt += now - _lastMotionAt;
            _lastMotionAt = now;
            _stoppedSince = default;
            return;
        }
        _lastMotionAt = now;
        if (!_movementSeen && (speed > 0.5 || AngularDifference(heading, _startHeading) > 3.0))
        {
            _movementSeen = true;
            _state = HostPushbackState.Moving;
            _message = "检测到推出运动；仍由操作员决定是否停止。";
        }
        if (_movementSeen && speed <= 0.3)
        {
            if (_stoppedSince == default) _stoppedSince = now;
            else if (now - _stoppedSince >= StopDetection)
            {
                CompleteMotion("飞机已停止移动；自动推出结束。");
                return;
            }
        }
        else
        {
            _stoppedSince = default;
        }
        if (now - _startedAt > TimeSpan.FromSeconds(15) && !_movementSeen)
        {
            _state = HostPushbackState.Failed;
            _message = "15 秒内未检测到移动；请人工确认，绑定未变时仍可显式停止推出。";
            ResetMotion();
        }
    }

    private void CompleteMotion(string message)
    {
        _state = HostPushbackState.Completed;
        _message = message;
        _stopMayBeNeeded = false;
        _stopBinding = null;
        ResetMotion();
    }

    /// <summary>
    /// Operator explicitly starts a pushback. Manual start does not require
    /// auto mode; every other safety gate is identical, and the readback age
    /// limit is relaxed only for this explicit action in the same session/phase.
    /// </summary>
    public Task<HostPushbackStatus> StartAsync(CancellationToken cancellationToken = default) =>
        StartCoreAsync(manual: true, cancellationToken);

    private async Task<HostPushbackStatus> StartCoreAsync(bool manual,
        CancellationToken cancellationToken)
    {
        Observe();
        if (_startInFlight || _stopInFlight
            || _state is HostPushbackState.Started or HostPushbackState.Moving
                or HostPushbackState.Requesting
            || !(manual ? _manualReady : _autoReady))
            return Status;

        var summary = sessionLookup(_key);
        var readback = readbackLookup(_key);
        if (summary is null || readback is null)
            return Status;
        var binding = new Binding(_key, summary.SessionId, readback.ApprovalId,
            readback.VerifiedAtUtc, _processInstance, _generation, _flightSequence);
        var attemptKey = (binding.SessionId, binding.ApprovalId);
        if (!_attempted.Add(attemptKey))
            return Observe();

        _startInFlight = true;
        // Bind STOP to this attempt immediately so a STOP clicked while the
        // START is in flight can queue against the exact binding.
        _stopBinding = binding;
        _state = HostPushbackState.Requesting;
        _message = "正在向 Bridge 发送推出指令…";
        PublishCurrent();
        BridgePushbackResult? result = null;
        Exception? sendError = null;
        try
        {
            result = send is null
                ? BridgePushbackResult.Local("not_connected")
                : await send(false, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            // Exception/cancellation after the write may have happened: the
            // result is unknown, never assumed not-sent and never retried.
            sendError = error;
        }
        _startInFlight = false;

        // Re-verify the exact binding after the await before trusting a receipt.
        Observe();
        var bindingCurrent = BindingStillCurrent(binding, requireReadback: true);
        var stopQueued = _stopQueued;
        _stopQueued = false;

        if (result is { Accepted: true })
        {
            _stopMayBeNeeded = true;
            _stopBinding = binding;
            if (bindingCurrent && _state == HostPushbackState.Requesting)
            {
                _startedAt = clock();
                _lastMotionAt = _startedAt;
                _startHeading = _heading ?? 0;
                _movementSeen = false;
                _stoppedSince = default;
                _state = HostPushbackState.Started;
                _message = "Bridge 已接受推出指令；等待可信遥测确认运动（不代表已真实推出）。";
            }
            else
            {
                _state = HostPushbackState.Failed;
                _message = "推出指令已被 Bridge 接受，但等待回执期间绑定已变化；"
                    + "未置为已开始，请人工确认飞机，绑定未变时仍可显式停止推出。";
                ResetMotion();
            }
        }
        else if (result is not null && result.Id == 0 && PreWriteReasons.Contains(result.Reason))
        {
            // Provably never sent: approval not consumed, auto never retries,
            // manual retry stays available.
            _attempted.Remove(attemptKey);
            _autoBlocked.Add(attemptKey);
            if (!_stopMayBeNeeded) _stopBinding = null;
            _state = HostPushbackState.WaitingForConditions;
            _message = $"发送前被拒绝：{result.Reason}；自动模式不重试，可手动重试。";
            stopQueued = false;
            var status = Observe();
            return status;
        }
        else if (result is not null && result.Id != 0
            && result.Reason != "host_ack_timeout")
        {
            if (!_stopMayBeNeeded) _stopBinding = null;
            _state = HostPushbackState.Failed;
            _message = $"Bridge 拒绝推出：{result.Reason}；请人工推出。";
            ResetMotion();
            stopQueued = false;
        }
        else
        {
            // Timeout / exception / cancellation: outcome unknown, the aircraft
            // may be pushing. Keep STOP available, never auto-retry.
            _stopMayBeNeeded = true;
            _stopBinding = binding;
            _state = HostPushbackState.Failed;
            _message = sendError is not null
                ? $"推出指令发送结果未知（{sendError.GetType().Name}）；飞机可能正在推出，"
                    + "请人工确认，绑定未变时可显式停止推出。"
                : "推出指令回执超时，结果未知；飞机可能正在推出，"
                    + "请人工确认，绑定未变时可显式停止推出。";
            ResetMotion();
        }

        var published = PublishCurrent();
        if (stopQueued && _stopMayBeNeeded)
            return await StopCoreAsync(cancellationToken).ConfigureAwait(false);
        return published;
    }

    /// <summary>
    /// Explicit STOP. While a START is in flight the STOP is queued and sent
    /// exactly once after the START outcome is known. Otherwise STOP is sent
    /// while a started/unknown pushback may still be moving under the current
    /// Bridge binding; revocation alone never sends it.
    /// </summary>
    public async Task<HostPushbackStatus> StopAsync(
        CancellationToken cancellationToken = default)
    {
        Observe();
        if (_stopInFlight)
            return Status;
        if (_startInFlight)
        {
            _stopQueued = true;
            _message = "已排队停止推出；START 结果确认后立即发送一次 STOP。";
            return PublishCurrent();
        }
        if (!CanStopNow())
            return Status;
        return await StopCoreAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<HostPushbackStatus> StopCoreAsync(CancellationToken cancellationToken)
    {
        if (_stopInFlight || !_stopMayBeNeeded || _stopBinding is not { } binding)
            return Status;
        _stopInFlight = true;
        _state = HostPushbackState.Requesting;
        _message = "正在向 Bridge 发送停止推出指令…";
        PublishCurrent();
        BridgePushbackResult? result = null;
        Exception? sendError = null;
        try
        {
            result = send is null
                ? BridgePushbackResult.Local("not_connected")
                : await send(true, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            sendError = error;
        }
        _stopInFlight = false;
        Observe();

        if (result is { Accepted: true })
        {
            _stopMayBeNeeded = false;
            _stopBinding = null;
            if (BindingStillCurrent(binding, requireReadback: false))
            {
                _state = HostPushbackState.Stopped;
                _message = "Bridge 已接受停止推出；请人工确认飞机已停稳。";
            }
            else
            {
                _state = HostPushbackState.Failed;
                _message = "停止推出已被 Bridge 接受，但等待回执期间绑定已变化；请人工确认飞机已停稳。";
            }
            ResetMotion();
        }
        else
        {
            // Denied, pre-write rejected, timed out or threw: the pushback may
            // still be moving, so STOP stays available for an explicit retry.
            _state = HostPushbackState.Failed;
            _message = sendError is not null
                ? $"停止推出发送结果未知（{sendError.GetType().Name}）；请立即人工控制，"
                    + "绑定未变时可再次显式停止推出。"
                : $"Bridge 未接受停止推出：{result?.Reason}；请立即人工控制，"
                    + "绑定未变时可再次显式停止推出。";
            ResetMotion();
        }
        return PublishCurrent();
    }

    private bool BindingStillCurrent(Binding binding, bool requireReadback)
    {
        if (!_hasBinding
            || !string.Equals(_key, binding.Key, StringComparison.Ordinal)
            || !string.Equals(_sessionId, binding.SessionId, StringComparison.Ordinal)
            || _processInstance != binding.ProcessInstance
            || _generation != binding.Generation
            || _flightSequence != binding.FlightSequence)
            return false;
        if (!requireReadback)
            return true;
        var readback = readbackLookup(binding.Key);
        return readback is { Scenario: AtcPhraseologyScenario.PushbackInstruction }
            && string.Equals(readback.SessionId, binding.SessionId, StringComparison.Ordinal)
            && string.Equals(readback.ApprovalId, binding.ApprovalId, StringComparison.Ordinal)
            && readback.VerifiedAtUtc == binding.VerifiedAtUtc;
    }

    private bool CanStopNow() =>
        !_stopInFlight
        && _stopBinding is { } binding
        && (_stopMayBeNeeded || _startInFlight)
        && _hasBinding
        && _processInstance == binding.ProcessInstance
        && _generation == binding.Generation
        && _flightSequence == binding.FlightSequence;

    private bool TryReadTelemetry(out BridgeTelemetryObservation observation,
        out bool onGround, out double speed, out double heading, out bool paused,
        out ulong flightSequence)
    {
        observation = null!;
        onGround = false; speed = 0; heading = 0; paused = true; flightSequence = 0;
        var sample = telemetry();
        if (sample is null || sample.Generation == 0
            || sample.ProcessInstance == Guid.Empty)
            return false;
        var age = telemetryAgeSeconds(sample);
        if (!double.IsFinite(age) || age < 0 || age > MaxTelemetryAgeSeconds)
            return false;
        try
        {
            using var document = JsonDocument.Parse(sample.Json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("generation", out var genElement)
                || !genElement.TryGetUInt64(out var generation)
                || generation != sample.Generation
                || !root.TryGetProperty("flightSequence", out var flightElement)
                || !flightElement.TryGetUInt64(out flightSequence) || flightSequence == 0
                || !root.TryGetProperty("onGround", out var groundElement)
                || groundElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
                || !root.TryGetProperty("groundSpeedKt", out var speedElement)
                || !speedElement.TryGetDouble(out speed) || !double.IsFinite(speed) || speed < 0
                || !root.TryGetProperty("headingDeg", out var headingElement)
                || !headingElement.TryGetDouble(out heading) || !double.IsFinite(heading)
                // paused must be an explicit JSON boolean; missing/null fails closed.
                || !root.TryGetProperty("paused", out var pausedElement)
                || pausedElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return false;
            onGround = groundElement.GetBoolean();
            paused = pausedElement.GetBoolean();
            observation = sample;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private void ResetMotion()
    {
        _movementSeen = false;
        _startedAt = default;
        _lastMotionAt = default;
        _stoppedSince = default;
    }

    private static double AngularDifference(double heading, double reference)
    {
        var difference = Math.Abs((heading - reference) % 360.0);
        return difference > 180.0 ? 360.0 - difference : difference;
    }

    private static string NormalizeKey(string? value) => value?.Trim() ?? string.Empty;

    private HostPushbackStatus PublishCurrent()
    {
        var key = _key;
        var summary = key.Length == 0 ? null : sessionLookup(key);
        var readback = key.Length == 0 ? null : readbackLookup(key);
        return Publish(key, summary, readback, _onGround, _speed, _heading, _paused, clock());
    }

    private HostPushbackStatus Publish(string key, AtcSessionSummary? summary,
        HostClearanceReadback? readback, bool onGround, double? speed, double? heading,
        bool paused, DateTimeOffset now)
    {
        var verified = readback is { Scenario: AtcPhraseologyScenario.PushbackInstruction }
            && summary is not null
            && string.Equals(readback.SessionId, summary.SessionId, StringComparison.Ordinal)
            && summary.HasPendingReadback == false;
        // CanStart is the manual gate: no AutoEnabled requirement, real paused.
        var canStart = _manualReady
            && _state is not (HostPushbackState.Started or HostPushbackState.Moving
                or HostPushbackState.Requesting)
            && verified && key.Length > 0 && summary is not null
            && StartBlocker(key, summary, onGround, speed ?? 0, paused) is null;
        Status = new HostPushbackStatus(_state, AutoEnabled, _message, canStart,
            CanStopNow(), verified, onGround, speed, heading, now);
        return Status;
    }
}
