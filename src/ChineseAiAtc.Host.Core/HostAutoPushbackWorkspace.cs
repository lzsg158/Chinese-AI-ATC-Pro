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
/// Optional, fail-closed auto-pushback orchestration. It does not talk to
/// SimConnect directly and never infers a clearance from speech or free text:
/// a start is only requested after the exact pushback clearance readback was
/// accepted by the session, the aircraft is parked and stationary, no pilot
/// takeover or speech is active, and the operator explicitly enabled auto mode.
/// Real SimConnect movement remains a computer/PC verification, never assumed.
/// </summary>
public sealed class HostAutoPushbackWorkspace
{
    private static readonly TimeSpan TelemetryFreshness = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan StopDetection = TimeSpan.FromSeconds(3);
    private readonly Func<string?> selectedAircraftKey;
    private readonly Func<string, AtcSessionSummary?> sessionLookup;
    private readonly Func<string, HostClearanceReadback?> readbackLookup;
    private readonly Func<BridgeTelemetryObservation?> telemetry;
    private readonly Func<string, bool> pilotTakeoverActive;
    private readonly Func<string, bool> speechBusy;
    private readonly Func<bool, CancellationToken, Task<BridgePushbackResult>>? send;
    private readonly Func<DateTimeOffset> clock;

    private string _key = string.Empty;
    private string _sessionId = string.Empty;
    private ulong _generation;
    private ulong _lastSequence;
    private DateTimeOffset _lastTelemetryAt = DateTimeOffset.MinValue;
    private string _consumedApprovalId = string.Empty;
    private string _attemptedApprovalId = string.Empty;
    private DateTimeOffset _startedAt;
    private double _startHeading;
    private bool _movementSeen;
    private DateTimeOffset _stoppedSince;
    private HostPushbackState _state = HostPushbackState.Disabled;
    private string _message = "自动推出未启用；默认关闭。";
    private double? _speed;
    private double? _heading;
    private bool _onGround;

    public HostAutoPushbackWorkspace(
        Func<string?> selectedAircraftKey,
        Func<string, AtcSessionSummary?> sessionLookup,
        Func<string, HostClearanceReadback?> readbackLookup,
        Func<BridgeTelemetryObservation?> telemetry,
        Func<string, bool>? pilotTakeoverActive = null,
        Func<string, bool>? speechBusy = null,
        Func<bool, CancellationToken, Task<BridgePushbackResult>>? send = null,
        Func<DateTimeOffset>? clock = null)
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
        Observe();
    }

    public bool AutoEnabled { get; private set; }
    public HostPushbackStatus Status { get; private set; } = default!;

    /// <summary>Operator opt-in. Disabling never stops an already started pushback.</summary>
    public HostPushbackStatus SetAutoEnabled(bool enabled)
    {
        AutoEnabled = enabled;
        return Observe();
    }

    /// <summary>
    /// Re-evaluates telemetry/session state. When auto mode is enabled and every
    /// gate is satisfied this sends exactly one START, then returns the result.
    /// </summary>
    public async Task<HostPushbackStatus> ObserveAndAutoStartAsync(CancellationToken cancellationToken = default)
    {
        var status = Observe();
        return status.AutoEnabled && status.State == HostPushbackState.Ready
            ? await StartAsync(cancellationToken).ConfigureAwait(false)
            : status;
    }

    /// <summary>Re-evaluates telemetry/session state without sending a command.</summary>
    public HostPushbackStatus Observe()
    {
        var now = clock();
        var key = NormalizeKey(selectedAircraftKey());
        var summary = key.Length == 0 ? null : sessionLookup(key);
        var readback = key.Length == 0 ? null : readbackLookup(key);

        if (!TryReadTelemetry(out var generation, out var onGround, out var speed, out var heading,
                out var paused))
        {
            ResetMotion();
            if (_state is HostPushbackState.Started or HostPushbackState.Moving
                or HostPushbackState.Requesting)
            {
                _state = HostPushbackState.Failed;
                _message = "推出期间遥测中断；自动控制中止，请人工确认飞机并接管。";
            }
            else
            {
                _state = HostPushbackState.WaitingForConditions;
                _message = telemetry() is null
                    ? "未收到 Bridge 遥测；无法自动推出。"
                    : "遥测不可靠或已过期；无法自动推出。";
            }
            return Publish(key, summary, readback, onGround, speed, heading, now);
        }

        if (!string.Equals(key, _key, StringComparison.Ordinal)
            || !string.Equals(summary?.SessionId ?? string.Empty, _sessionId, StringComparison.Ordinal)
            || generation != _generation)
        {
            if (_state is HostPushbackState.Started or HostPushbackState.Moving
                && _key.Length > 0)
            {
                _state = HostPushbackState.Failed;
                _message = "模拟器代次或会话已变化，推出自动控制中止；请人工确认飞机状态。";
            }
            _key = key;
            _sessionId = summary?.SessionId ?? string.Empty;
            _generation = generation;
            _consumedApprovalId = string.Empty;
            _attemptedApprovalId = string.Empty;
            ResetMotion();
            if (_state != HostPushbackState.Failed && !AutoEnabled)
                _message = "自动推出未启用；默认关闭。";
        }

        _onGround = onGround;
        _speed = speed;
        _heading = heading;

        if (!AutoEnabled)
        {
            if (_state is not (HostPushbackState.Started or HostPushbackState.Moving
                or HostPushbackState.Requesting or HostPushbackState.Completed
                or HostPushbackState.Stopped or HostPushbackState.Failed))
            {
                _state = HostPushbackState.Disabled;
                _message = "自动推出未启用；默认关闭。";
            }
            return Publish(key, summary, readback, onGround, speed, heading, now);
        }

        if (_state is HostPushbackState.Started or HostPushbackState.Moving)
        {
            UpdateMotion(now, summary, onGround, speed, heading, paused);
            return Publish(key, summary, readback, onGround, speed, heading, now);
        }

        if (_state is HostPushbackState.Requesting or HostPushbackState.Completed
            or HostPushbackState.Stopped or HostPushbackState.Failed)
            return Publish(key, summary, readback, onGround, speed, heading, now);

        if (summary is null)
        {
            _state = HostPushbackState.WaitingForConditions;
            _message = "未选择 ATC 会话；无法自动推出。";
            return Publish(key, summary, readback, onGround, speed, heading, now);
        }

        var verifiedPushback = readback is { Scenario: AtcPhraseologyScenario.PushbackInstruction }
            && summary.HasPendingReadback is false
            && summary.CurrentFlightPhase is FlightPhase.Parked or FlightPhase.Pushback;
        if (!verifiedPushback)
        {
            _state = HostPushbackState.WaitingForClearance;
            _message = "等待 ATC 推出许可并完成正确复诵。";
            return Publish(key, summary, readback, onGround, speed, heading, now);
        }

        var approvalId = readback!.ApprovalId;
        if (approvalId == _attemptedApprovalId || approvalId == _consumedApprovalId)
        {
            _state = HostPushbackState.Completed;
            _message = "本次推出许可已处理过；需新的许可与复诵后才能再次自动推出。";
            return Publish(key, summary, readback, onGround, speed, heading, now);
        }

        var reason = StartBlocker(key, summary, onGround, speed, paused);
        if (reason is not null)
        {
            _state = HostPushbackState.WaitingForConditions;
            _message = reason;
            return Publish(key, summary, readback, onGround, speed, heading, now);
        }

        _state = HostPushbackState.Ready;
        _message = "条件满足；准备发出推出指令。";
        return Publish(key, summary, readback, onGround, speed, heading, now);
    }

    private string? StartBlocker(string key, AtcSessionSummary summary, bool onGround, double speed, bool paused)
    {
        if (!onGround) return "飞机不在机场地面；不能推出。";
        if (paused) return "模拟器已暂停；不能推出。";
        if (summary.CurrentFlightPhase is not (FlightPhase.Parked or FlightPhase.Pushback))
            return "飞机不处于停机/推出阶段；不能推出。";
        if (speed > 2.0) return "飞机已有地速；不能自动推出。";
        if (summary.HasPendingReadback) return "当前许可复诵尚未完成；不能推出。";
        if (summary.PendingHandoffStation is not null || summary.ExpectedNextStation is not null)
            return "存在待处理移交；不能自动推出。";
        if (pilotTakeoverActive(key)) return "飞行员已接管；不能自动推出。";
        if (speechBusy(key)) return "语音/复诵仍有播放或识别；不能自动推出。";
        return null;
    }

    private void UpdateMotion(DateTimeOffset now, AtcSessionSummary? summary, bool onGround,
        double speed, double heading, bool paused)
    {
        if (!onGround || summary is null || summary.SessionId != _sessionId)
        {
            _state = HostPushbackState.Failed;
            _message = "推出期间会话或地面状态变化，自动控制中止；请人工确认。";
            return;
        }
        if (summary.CurrentFlightPhase == FlightPhase.Taxi)
        {
            _state = HostPushbackState.Completed;
            _message = "飞机已进入滑行阶段；自动推出结束。";
            return;
        }
        if (summary.CurrentFlightPhase is not (FlightPhase.Parked or FlightPhase.Pushback))
        {
            _state = HostPushbackState.Failed;
            _message = "推出期间飞行阶段发生变化，自动控制中止；请人工确认。";
            return;
        }
        if (!_movementSeen && (speed > 0.5 || Math.Abs(heading - _startHeading) > 3.0))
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
                _state = HostPushbackState.Completed;
                _message = "飞机已停止移动；自动推出结束。";
            }
        }
        else
        {
            _stoppedSince = default;
        }
        if (now - _startedAt > TimeSpan.FromSeconds(15) && !_movementSeen)
        {
            _state = HostPushbackState.Failed;
            _message = "15 秒内未检测到移动；请人工推出。";
        }
    }

    /// <summary>Operator explicitly starts a pushback after all same safety gates.</summary>
    public async Task<HostPushbackStatus> StartAsync(CancellationToken cancellationToken = default)
    {
        Observe();
        var key = _key;
        if (key.Length == 0 || _state == HostPushbackState.Requesting)
            return Status;
        var summary = sessionLookup(key);
        var readback = readbackLookup(key);
        if (_state != HostPushbackState.Ready)
        {
            if (_state is not (HostPushbackState.Started or HostPushbackState.Moving))
                _message = _state switch
                {
                    HostPushbackState.WaitingForClearance => "需要先完成 ATC 推出许可的正确复诵。",
                    HostPushbackState.WaitingForConditions => _message,
                    _ => "当前状态不能开始自动推出。"
                };
            return Publish(key, summary, readback, _onGround, _speed, _heading, clock());
        }

        var approvalId = readback!.ApprovalId;
        _attemptedApprovalId = approvalId;
        _state = HostPushbackState.Requesting;
        _message = "正在向 Bridge 发送推出指令…";
        Publish(key, summary, readback, _onGround, _speed, _heading, clock());
        var result = send is null
            ? BridgePushbackResult.Local("not_connected")
            : await send(false, cancellationToken).ConfigureAwait(false);
        if (result.Accepted)
        {
            _consumedApprovalId = approvalId;
            _startedAt = clock();
            _startHeading = _heading ?? 0;
            _movementSeen = false;
            _stoppedSince = default;
            _state = HostPushbackState.Started;
            _message = "Bridge 已接受推出指令；等待可信遥测确认运动（不代表已真实推出）。";
        }
        else
        {
            _state = HostPushbackState.Failed;
            _message = $"Bridge 拒绝推出：{result.Reason}；请人工推出。";
        }
        return Publish(_key, sessionLookup(_key), readbackLookup(_key), _onGround, _speed, _heading, clock());
    }

    /// <summary>Explicit STOP only while our started pushback may still be moving.</summary>
    public async Task<HostPushbackStatus> StopAsync(CancellationToken cancellationToken = default)
    {
        Observe();
        var key = _key;
        var summary = key.Length == 0 ? null : sessionLookup(key);
        var readback = key.Length == 0 ? null : readbackLookup(key);
        if (_state is not (HostPushbackState.Started or HostPushbackState.Moving))
            return Publish(key, summary, readback, _onGround, _speed, _heading, clock());
        _state = HostPushbackState.Requesting;
        _message = "正在向 Bridge 发送停止推出指令…";
        Publish(key, summary, readback, _onGround, _speed, _heading, clock());
        var result = send is null
            ? BridgePushbackResult.Local("not_connected")
            : await send(true, cancellationToken).ConfigureAwait(false);
        if (result.Accepted)
        {
            _state = HostPushbackState.Stopped;
            _message = "Bridge 已接受停止推出；请人工确认飞机已停稳。";
        }
        else
        {
            _state = HostPushbackState.Failed;
            _message = $"Bridge 拒绝停止推出：{result.Reason}；请立即人工控制。";
        }
        return Publish(key, summary, readback, _onGround, _speed, _heading, clock());
    }

    private bool TryReadTelemetry(out ulong generation, out bool onGround, out double speed,
        out double heading, out bool paused)
    {
        generation = 0; onGround = false; speed = 0; heading = 0; paused = false;
        var observation = telemetry();
        if (observation is null) return false;
        var now = clock();
        if (observation.Sequence != _lastSequence
            || !string.Equals(observation.Json, _lastJson, StringComparison.Ordinal))
        {
            _lastSequence = observation.Sequence;
            _lastJson = observation.Json;
            _lastTelemetryAt = now;
        }
        if (now - _lastTelemetryAt > TelemetryFreshness) return false;
        try
        {
            using var document = JsonDocument.Parse(observation.Json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("generation", out var genElement)
                || !genElement.TryGetUInt64(out generation) || generation == 0
                || !root.TryGetProperty("onGround", out var groundElement)
                || groundElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False)
                || !root.TryGetProperty("groundSpeedKt", out var speedElement)
                || !speedElement.TryGetDouble(out speed) || !double.IsFinite(speed) || speed < 0
                || !root.TryGetProperty("headingDeg", out var headingElement)
                || !headingElement.TryGetDouble(out heading) || !double.IsFinite(heading))
                return false;
            onGround = groundElement.GetBoolean();
            paused = root.TryGetProperty("paused", out var pausedElement)
                && pausedElement.ValueKind == JsonValueKind.True;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private string _lastJson = string.Empty;

    private void ResetMotion()
    {
        _movementSeen = false;
        _startedAt = default;
        _stoppedSince = default;
    }

    private static string NormalizeKey(string? value) => value?.Trim() ?? string.Empty;

    private HostPushbackStatus Publish(string key, AtcSessionSummary? summary,
        HostClearanceReadback? readback, bool onGround, double? speed, double? heading,
        DateTimeOffset now)
    {
        var verified = readback is { Scenario: AtcPhraseologyScenario.PushbackInstruction }
            && summary?.HasPendingReadback == false;
        var canStart = AutoEnabled
            && _state is HostPushbackState.Ready or HostPushbackState.WaitingForConditions
            && verified && key.Length > 0
            && StartBlocker(key, summary ?? new AtcSessionSummary(), onGround, speed ?? 0, false) is null;
        var canStop = _state is HostPushbackState.Started or HostPushbackState.Moving;
        Status = new HostPushbackStatus(_state, AutoEnabled, _message, canStart, canStop,
            verified, onGround, speed, heading, now);
        return Status;
    }
}
