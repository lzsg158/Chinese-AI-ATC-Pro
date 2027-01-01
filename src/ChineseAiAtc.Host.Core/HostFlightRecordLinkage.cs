using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public enum HostFlightRecordLinkageStatus
{
    /// <summary>Fresh telemetry was written to the flight record.</summary>
    Recorded,

    /// <summary>Same-second sample skipped by the 1 Hz record throttle.</summary>
    Throttled,

    /// <summary>Airborne-to-ground transition recorded and landing analysis ran.</summary>
    TouchdownAnalyzed,

    /// <summary>
    /// Airborne-to-ground transition recorded, but the evidence gap is too
    /// large (or non-positive) to infer a touchdown; nothing was fabricated.
    /// </summary>
    TouchdownEvidenceGap,

    /// <summary>Missing, paused, malformed or stale telemetry; nothing recorded.</summary>
    RejectedTelemetry,

    /// <summary>Automatic recording is switched off; nothing recorded.</summary>
    Disabled,

    /// <summary>
    /// The operator stopped this flight's recording; auto-restart is held
    /// for this flight until the flight/process changes.
    /// </summary>
    SuppressedAfterManualStop,

    /// <summary>A different (manual) flight is recording; never hijacked.</summary>
    RecorderBusyOtherFlight,

    /// <summary>Telemetry callsign does not match the recording; not written.</summary>
    CallsignMismatch,

    /// <summary>Recorder rejected or failed the write; error is reported.</summary>
    RecordFailed
}

public sealed record HostFlightRecordLinkageResult
{
    public HostFlightRecordLinkageStatus Status { get; init; }
    public string FlightId { get; init; } = string.Empty;
    public bool AutoStarted { get; init; }
    public string Message { get; init; } = string.Empty;
    public FlightRecordEvent? RecordedEvent { get; init; }
    public LandingAnalysisReport? LandingReport { get; init; }

    /// <summary>Explicit missing-measurement annotations, never filled in.</summary>
    public IReadOnlyList<string> MissingAnnotations { get; init; } = [];
}

/// <summary>Replay-timeline summary built when a recorded flight finishes.</summary>
public sealed record HostFlightRecordFinishResult
{
    public string? FlightId { get; init; }
    public bool EndedAutoRecording { get; init; }
    public FlightPlaybackTimeline? Timeline { get; init; }
    public IReadOnlyList<FlightRecordFileIssue> ArchiveIssues { get; init; } = [];
    public LandingAnalysisReport? LandingReport { get; init; }
    public IReadOnlyList<string> MissingAnnotations { get; init; } = [];
    public string Message { get; init; } = string.Empty;
}

/// <summary>
/// PC-14 producer linkage: fresh Bridge ownship telemetry -> automatic flight
/// recording -> touchdown-triggered landing analysis -> replay timeline on
/// finish. Before this linkage the recorder only wrote while the operator
/// had manually started it (and the status path did not check telemetry
/// age), landing analysis only ran from a manually chosen request file, and
/// the replay timeline was only built by manually opening the replay window.
///
/// Fail-closed rules: stale (&gt;10 s), paused, missing or malformed telemetry
/// is never recorded and never triggers analysis; a manual recording of a
/// different flight is never hijacked or ended; if the operator stops an
/// auto-started recording, this flight is not auto-restarted until the
/// flight/process changes (<see cref="Finish"/>). A touchdown is only
/// inferred from a recorded airborne-to-ground transition whose evidence gap
/// is positive and within the landing policy maximum; wider gaps are
/// annotated as insufficient evidence instead of being called a landing.
/// Bridge telemetry has no indicated airspeed, pitch/roll, gear/flap/spoiler
/// or recorded height-above-ground fields, and this linkage has no runway
/// geometry, weather or scoring rules: all of those stay explicitly missing
/// in the landing report instead of being derived from ground speed or
/// defaults.
/// </summary>
public sealed class HostFlightRecordLinkage
{
    /// <summary>Maximum accepted telemetry age, matching phase inference.</summary>
    public static readonly TimeSpan MaxTelemetryAge = TimeSpan.FromSeconds(10);

    /// <summary>Minimum interval between recorded status samples.</summary>
    public static readonly TimeSpan RecordInterval = TimeSpan.FromSeconds(1);

    private readonly HostCrewEventRecorder _recorder;
    private readonly LandingAnalysisService _landing;
    private readonly LandingAnalysisPolicy _policy;
    private string? _autoFlightId;
    private string? _trackedFlightId;
    private string? _suppressedFlightId;
    private bool? _lastRecordedOnGround;
    private DateTimeOffset? _lastRecordedAt;

    public HostFlightRecordLinkage(
        HostCrewEventRecorder recorder,
        LandingAnalysisService? landing = null,
        LandingAnalysisPolicy? policy = null)
    {
        _recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
        _landing = landing ?? new LandingAnalysisService();
        _policy = policy ?? new LandingAnalysisPolicy();
        if (!_policy.IsValid)
            throw new ArgumentException("着陆分析时间策略无效。", nameof(policy));
    }

    public LandingAnalysisReport? LastLandingReport { get; private set; }
    public IReadOnlyList<string> LastMissingAnnotations { get; private set; } = [];
    public FlightPlaybackTimeline? LastTimeline { get; private set; }
    public string? AutoFlightId => _autoFlightId;

    /// <summary>
    /// Feeds one Bridge ownship telemetry payload for a session flight.
    /// <paramref name="telemetryAge"/> is how old the payload is when
    /// observed; stale or future-dated payloads are rejected, never recorded
    /// as if fresh.
    /// </summary>
    public HostFlightRecordLinkageResult Observe(
        string? flightId,
        string? callsign,
        FlightPhase phase,
        string? telemetryJson,
        DateTimeOffset now,
        TimeSpan telemetryAge,
        bool autoEnabled, BridgeTelemetryObservation? liveTelemetry = null)
    {
        var id = flightId?.Trim() ?? string.Empty;
        if (id.Length == 0 || string.IsNullOrWhiteSpace(callsign) || !Enum.IsDefined(phase))
            return Result(HostFlightRecordLinkageStatus.RejectedTelemetry, id,
                "飞行标识、呼号或阶段无效，未记录。");
        if (!autoEnabled)
            return Result(HostFlightRecordLinkageStatus.Disabled, id,
                "航程自动记录已关闭，未记录。");
        if (telemetryAge < TimeSpan.Zero || telemetryAge > MaxTelemetryAge)
            return Result(HostFlightRecordLinkageStatus.RejectedTelemetry, id,
                "自机遥测已过期或时间异常，未记录，不把旧数据写成新鲜观测。");
        if (!BridgeTelemetrySnapshotParser.TryParse(
                telemetryJson, callsign, now - telemetryAge, out var snapshot, out _))
            return Result(HostFlightRecordLinkageStatus.RejectedTelemetry, id,
                "自机遥测缺失、暂停或字段无效，未记录。");

        if (liveTelemetry is not null && liveTelemetry.Json == telemetryJson)
            snapshot = snapshot with { IndicatedAirspeedKnots = BridgeAircraftControlsReader.Read(liveTelemetry).IndicatedAirspeedKnots };

        // Operator stopped an auto-started recording: respect the stop for
        // this flight instead of silently restarting on the next tick.
        if (_autoFlightId is not null && !_recorder.IsRecording)
        {
            _suppressedFlightId = _autoFlightId;
            _autoFlightId = null;
            ClearTracking();
        }

        var autoStarted = false;
        if (_recorder.IsRecordingFlight(id))
        {
            if (!string.Equals(_recorder.ActiveCallsign, snapshot.Callsign,
                    StringComparison.OrdinalIgnoreCase))
                return Result(HostFlightRecordLinkageStatus.CallsignMismatch, id,
                    $"遥测呼号 {snapshot.Callsign} 与正在记录的呼号 {_recorder.ActiveCallsign} 不一致，未写入。");
            // Operator (re)started this flight manually: record into it, but
            // this linkage does not own it and Finish must not end it.
            if (_autoFlightId != id)
                _autoFlightId = null;
            if (_suppressedFlightId == id)
                _suppressedFlightId = null;
        }
        else if (_recorder.IsRecording)
        {
            if (_autoFlightId is not null && _autoFlightId == _recorder.ActiveFlightId)
            {
                // Flight changed under an auto-started recording: finish the
                // old flight (timeline included) before starting the new one.
                Finish();
                return Observe(flightId, callsign, phase, telemetryJson, now, telemetryAge, autoEnabled);
            }
            return Result(HostFlightRecordLinkageStatus.RecorderBusyOtherFlight, id,
                $"正在记录另一飞行 {_recorder.ActiveFlightId}，未接管、未写入本飞行。");
        }
        else
        {
            if (_suppressedFlightId == id)
                return Result(HostFlightRecordLinkageStatus.SuppressedAfterManualStop, id,
                    "本飞行记录已被操作员停止，自动记录不重启；切换飞行后恢复。");
            try
            {
                _recorder.Begin(id, snapshot.Callsign, phase);
            }
            catch (Exception error) when (error is ArgumentException
                or InvalidOperationException or IOException
                or UnauthorizedAccessException or NotSupportedException)
            {
                _suppressedFlightId = id;
                return Result(HostFlightRecordLinkageStatus.RecordFailed, id,
                    "自动开始航程记录失败：" + error.Message);
            }
            _autoFlightId = id;
            autoStarted = true;
            ClearTracking();
        }

        if (_trackedFlightId != id)
        {
            _trackedFlightId = id;
            _lastRecordedOnGround = null;
            _lastRecordedAt = null;
        }

        // 1 Hz throttle, except an air/ground transition is never throttled
        // away: it is the touchdown/takeoff evidence.
        var transition = _lastRecordedOnGround is { } previousGround
            && previousGround != snapshot.IsOnGround;
        if (!transition && _lastRecordedAt is { } lastAt
            && now - lastAt < RecordInterval && now >= lastAt)
            return Result(HostFlightRecordLinkageStatus.Throttled, id,
                "状态采样间隔不足 1 秒，本次未重复记录。", autoStarted);

        var previousOnGround = _lastRecordedOnGround;
        var previousAt = _lastRecordedAt;
        var recorded = _recorder.RecordStatusObserved(id, phase, snapshot);
        if (recorded is null)
            return Result(HostFlightRecordLinkageStatus.RecordFailed, id,
                "状态观测写入失败：" + (_recorder.LastError ?? "记录器拒绝该观测。"),
                autoStarted);

        _lastRecordedOnGround = snapshot.IsOnGround;
        _lastRecordedAt = recorded.TimestampUtc;

        if (previousOnGround == false && snapshot.IsOnGround)
            return AnalyzeTouchdown(id, snapshot.Callsign, previousAt, recorded, autoStarted);

        return new HostFlightRecordLinkageResult
        {
            Status = HostFlightRecordLinkageStatus.Recorded,
            FlightId = id,
            AutoStarted = autoStarted,
            RecordedEvent = recorded,
            Message = autoStarted
                ? $"已自动开始航程记录并写入状态观测（{snapshot.Callsign}）。"
                : "已写入状态观测。"
        };
    }

    /// <summary>
    /// Ends an auto-started recording (a manual one is left running), builds
    /// the read-only replay timeline from the persisted archive, and clears
    /// per-flight state including manual-stop suppression. Call on Bridge
    /// process change, flight change or disconnect.
    /// </summary>
    public HostFlightRecordFinishResult Finish()
    {
        var flightId = _autoFlightId ?? _trackedFlightId ?? _recorder.ActiveFlightId;
        var endedAuto = false;
        if (_autoFlightId is not null && _recorder.IsRecordingFlight(_autoFlightId))
        {
            _recorder.End();
            endedAuto = true;
        }

        FlightPlaybackTimeline? timeline = null;
        IReadOnlyList<FlightRecordFileIssue> issues = [];
        string message;
        if (flightId is null)
        {
            message = "没有正在联动的航程记录。";
        }
        else
        {
            var replay = new HostReplayWorkspace(
                new HostFlightRecordWorkspace(_recorder.DirectoryPath));
            var loaded = replay.LoadFlight(flightId);
            timeline = loaded.Timeline;
            issues = loaded.Issues;
            message = timeline is null
                ? $"航程 {flightId} 未能建立回放时间轴：{loaded.Error ?? "无可回放记录。"}"
                : $"航程 {flightId} 回放时间轴已建立：{timeline.Events.Count} 条事件，"
                    + $"时长 {timeline.Duration}，序号断点 {timeline.Breakpoints.Count} 处"
                    + (issues.Count > 0 ? $"，归档问题 {issues.Count} 条（如实报告，未补造）。" : "。");
        }

        LastTimeline = timeline ?? LastTimeline;
        var result = new HostFlightRecordFinishResult
        {
            FlightId = flightId,
            EndedAutoRecording = endedAuto,
            Timeline = timeline,
            ArchiveIssues = issues,
            LandingReport = LastLandingReport,
            MissingAnnotations = LastMissingAnnotations,
            Message = message
        };
        _autoFlightId = null;
        _suppressedFlightId = null;
        ClearTracking();
        return result;
    }

    private HostFlightRecordLinkageResult AnalyzeTouchdown(
        string flightId,
        string callsign,
        DateTimeOffset? previousAt,
        FlightRecordEvent touchdown,
        bool autoStarted)
    {
        var gapSeconds = previousAt is { } previous
            ? (touchdown.TimestampUtc - previous).TotalSeconds
            : double.NaN;
        if (!double.IsFinite(gapSeconds) || gapSeconds <= 0
            || gapSeconds > _policy.MaximumTransitionGapSeconds)
        {
            var annotations = MissingAnnotations(null);
            annotations.Insert(0,
                $"接地证据间隔 {(double.IsFinite(gapSeconds) ? gapSeconds.ToString("0.0") : "未知")} 秒"
                + $"超过 {_policy.MaximumTransitionGapSeconds:0.#} 秒上限，未推断为接地、未生成着陆结论。");
            LastMissingAnnotations = annotations;
            return new HostFlightRecordLinkageResult
            {
                Status = HostFlightRecordLinkageStatus.TouchdownEvidenceGap,
                FlightId = flightId,
                AutoStarted = autoStarted,
                RecordedEvent = touchdown,
                MissingAnnotations = annotations,
                Message = "已记录地空转换，但证据间隔过大，着陆分析未推断接地（缺测如实标注）。"
            };
        }

        var samples = _recorder.Snapshot()
            .Where(recordEvent => recordEvent.Type == FlightRecordEventType.StatusObserved
                && recordEvent.IsOnGround is not null)
            .OrderBy(recordEvent => recordEvent.Sequence)
            .Select(recordEvent => new LandingAnalysisSample
            {
                TimestampUtc = recordEvent.TimestampUtc,
                Phase = recordEvent.Phase,
                IsOnGround = recordEvent.IsOnGround!.Value,
                AltitudeFeet = recordEvent.AltitudeFeet,
                // HeightAboveGroundFeet, pitch/roll and gear/flap/spoiler are
                // not in Bridge telemetry or the record schema: stay missing.
                VerticalSpeedFpm = recordEvent.VerticalSpeedFeetPerMinute,
                GroundSpeedKnots = recordEvent.GroundSpeedKnots,
                LatitudeDegrees = recordEvent.LatitudeDegrees,
                LongitudeDegrees = recordEvent.LongitudeDegrees
            })
            .ToList();
        var report = _landing.Analyze(new LandingAnalysisRequest
        {
            FlightId = flightId,
            Callsign = callsign,
            Samples = samples,
            Policy = _policy
        });
        var missing = MissingAnnotations(report);
        LastLandingReport = report;
        LastMissingAnnotations = missing;
        if (report.Touchdowns.Count == 0)
        {
            return new HostFlightRecordLinkageResult
            {
                Status = HostFlightRecordLinkageStatus.TouchdownEvidenceGap,
                FlightId = flightId,
                AutoStarted = autoStarted,
                RecordedEvent = touchdown,
                LandingReport = report,
                MissingAnnotations = missing,
                Message = "已记录地空转换，但着陆分析未确认接地，未生成接地结论（缺测如实标注）。"
            };
        }
        var last = report.Touchdowns[^1];
        return new HostFlightRecordLinkageResult
        {
            Status = HostFlightRecordLinkageStatus.TouchdownAnalyzed,
            FlightId = flightId,
            AutoStarted = autoStarted,
            RecordedEvent = touchdown,
            LandingReport = report,
            MissingAnnotations = missing,
            Message = $"接地已自动分析：第 {last.TouchdownNumber} 次接地（{last.Kind}），"
                + $"证据间隔 {last.EvidenceGapSeconds:0.0} 秒；缺测 {missing.Count} 项如实标注，未补造。"
        };
    }

    private static List<string> MissingAnnotations(LandingAnalysisReport? report)
    {
        var annotations = new List<string>
        {
            "表速（IAS）未观测：Bridge 遥测无表速字段，地速不冒充表速。",
            "俯仰/坡度未观测：Bridge 遥测无姿态字段。",
            "起落架/襟翼/扰流板状态未观测：Bridge 遥测无构型字段。",
            "离地高度未入航程记录，保持缺测。",
            "跑道几何未提供：沿跑道距离与中线偏差不可用，不猜测跑道。",
            "气象观测未提供：风与 QNH 不可用。",
            "机型/机场/跑道与评分规则未确认：不生成评分结论。"
        };
        if (report is not null)
        {
            foreach (var kind in report.Touchdowns
                .SelectMany(touchdown => touchdown.Metrics)
                .Where(metric => metric.Availability == LandingMetricAvailability.Missing)
                .Select(metric => metric.Kind)
                .Distinct())
            {
                annotations.Add($"着陆指标 {kind} 缺测（报告中标为 Missing，未用 0 或默认值补齐）。");
            }
        }
        return annotations;
    }

    private void ClearTracking()
    {
        _trackedFlightId = null;
        _lastRecordedOnGround = null;
        _lastRecordedAt = null;
    }

    private static HostFlightRecordLinkageResult Result(
        HostFlightRecordLinkageStatus status, string flightId, string message,
        bool autoStarted = false) => new()
    {
        Status = status,
        FlightId = flightId,
        AutoStarted = autoStarted,
        Message = message
    };
}
