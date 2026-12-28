using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// R01.04: infers the flight phase from trusted simulator telemetry so the
/// phase no longer depends only on an operator picking it by hand.
///
/// One instance serves one aircraft: it keeps the debounce state (candidate
/// phase plus consecutive agreeing samples) so a single noisy frame cannot
/// flap the phase. The service only <em>suggests</em> a transition; the
/// caller applies it through <see cref="FlightPhaseStateMachine"/> /
/// AtcSession, and only legal next transitions are ever suggested. Missing
/// or stale telemetry degrades to an explicit status instead of a guess:
/// no position, height or speed is ever fabricated.
/// </summary>
public sealed class TelemetryFlightPhaseInferenceService
{
    private readonly TelemetryFlightPhaseOptions _options;
    private readonly FlightPhaseStateMachine _stateMachine = new();
    private readonly Func<DateTimeOffset> _clock;
    private readonly object _gate = new();

    private FlightPhase _candidatePhase = FlightPhase.Unknown;
    private int _candidateSamples;
    private DateTimeOffset? _lastTelemetryTimestamp;

    public TelemetryFlightPhaseInferenceService(
        TelemetryFlightPhaseOptions? options = null,
        Func<DateTimeOffset>? clock = null)
    {
        _options = options ?? new TelemetryFlightPhaseOptions();
        _options.Validate();
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>Clears debounce state, for example when the aircraft session is replaced.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _candidatePhase = FlightPhase.Unknown;
            _candidateSamples = 0;
            _lastTelemetryTimestamp = null;
        }
    }

    public TelemetryFlightPhaseInference Infer(
        FlightPhase currentPhase,
        AircraftSnapshot snapshot,
        TelemetryFlightPhaseContext? context = null,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        string Msg(string chinese, string english) =>
            language == AtcPhraseologyLanguage.English ? english : chinese;

        lock (_gate)
        {
            var basis = new List<string>();

            if (!Enum.IsDefined(currentPhase))
            {
                return Reject(
                    currentPhase,
                    TelemetryPhaseInferenceStatus.InvalidTelemetry,
                    Msg("当前飞行阶段无效，未做推断。", "The current flight phase is invalid; no inference was made."),
                    basis);
            }

            // Indicated airspeed may be unknown (null): the Bridge does not
            // supply it. Phase rules below use only ground speed, vertical
            // speed, height above ground and on-ground state, so an unknown
            // IAS blocks no phase conclusion -- but it is never treated as
            // 0 and no airspeed-dependent conclusion is ever released from
            // it. A present-but-invalid IAS is untrusted telemetry: reject.
            if (!IsFinite(snapshot.AltitudeFeet) ||
                (snapshot.IndicatedAirspeedKnots is { } ias &&
                    (!IsFinite(ias) || ias < 0)) ||
                !IsFinite(snapshot.GroundSpeedKnots) ||
                !IsFinite(snapshot.VerticalSpeedFpm) ||
                snapshot.GroundSpeedKnots < 0)
            {
                return Reject(
                    currentPhase,
                    TelemetryPhaseInferenceStatus.InvalidTelemetry,
                    Msg("遥测数值无效（非有限值或负速度），未做推断。", "Telemetry values are invalid (non-finite or negative speed); no inference was made."),
                    basis);
            }

            if (snapshot.IndicatedAirspeedKnots is null)
            {
                basis.Add(Msg(
                    "指示空速未知，未用于推断（不按0节处理）。",
                    "Indicated airspeed unknown; not used for inference (never treated as 0 kt)."));
            }

            var now = _clock();
            var age = now - snapshot.Timestamp;
            if (age > _options.MaxTelemetryAge || age < -_options.MaxFutureSkew)
            {
                return Reject(
                    currentPhase,
                    TelemetryPhaseInferenceStatus.StaleTelemetry,
                    Msg(
                        $"遥测时间戳过期或超前（偏差 {age.TotalSeconds:0.#} 秒），未做推断。",
                        $"Telemetry timestamp is stale or ahead of the clock by {age.TotalSeconds:0.#}s; no inference was made."),
                    basis);
            }

            if (_lastTelemetryTimestamp is { } lastTimestamp
                && snapshot.Timestamp <= lastTimestamp)
            {
                basis.Add(Msg(
                    $"遥测时间戳 {snapshot.Timestamp:O} 未晚于上次样本 {lastTimestamp:O}，按重复样本忽略，不增加防抖计数。",
                    $"Telemetry timestamp {snapshot.Timestamp:O} is not later than the previous sample {lastTimestamp:O}; treated as a duplicate and does not advance debounce."));
                return new TelemetryFlightPhaseInference
                {
                    CurrentPhase = currentPhase,
                    InferredPhase = currentPhase,
                    Status = TelemetryPhaseInferenceStatus.DuplicateTelemetry,
                    Confidence = TelemetryPhaseConfidence.None,
                    ShouldTransition = false,
                    ConsecutiveSamples = _candidateSamples,
                    Basis = basis,
                    Message = Msg(
                        "遥测时间戳未前进，视为重复样本；保持当前阶段和原有防抖进度。",
                        "Telemetry timestamp did not advance; treated as a duplicate; current phase and debounce progress are unchanged.")
                };
            }

            _lastTelemetryTimestamp = snapshot.Timestamp;
            var heightAboveGround = ResolveHeightAboveGround(snapshot, context, basis, Msg);
            if (heightAboveGround is < -100)
            {
                return Reject(
                    currentPhase,
                    TelemetryPhaseInferenceStatus.InvalidTelemetry,
                    Msg("离地高度为负且超出容差，遥测不可信，未做推断。", "Height above ground is negative beyond tolerance; telemetry is not trusted and no inference was made."),
                    basis);
            }

            var (rawPhase, confidence, insufficient) = InferRawPhase(
                currentPhase, snapshot, heightAboveGround, basis, Msg);

            if (insufficient)
            {
                _candidatePhase = FlightPhase.Unknown;
                _candidateSamples = 0;
                return new TelemetryFlightPhaseInference
                {
                    CurrentPhase = currentPhase,
                    InferredPhase = currentPhase,
                    Status = TelemetryPhaseInferenceStatus.InsufficientData,
                    Confidence = TelemetryPhaseConfidence.None,
                    ShouldTransition = false,
                    ConsecutiveSamples = 0,
                    Basis = basis,
                    Message = Msg(
                        "遥测不足以区分阶段（缺可信离地高度），保持当前阶段，不猜测。",
                        "Telemetry cannot distinguish the phase without trusted height above ground; keeping the current phase instead of guessing.")
                };
            }

            if (rawPhase == currentPhase)
            {
                _candidatePhase = FlightPhase.Unknown;
                _candidateSamples = 0;
                return new TelemetryFlightPhaseInference
                {
                    CurrentPhase = currentPhase,
                    InferredPhase = rawPhase,
                    Status = TelemetryPhaseInferenceStatus.NoChange,
                    Confidence = confidence,
                    ShouldTransition = false,
                    ConsecutiveSamples = 0,
                    Basis = basis,
                    Message = Msg(
                        $"遥测与当前阶段 {currentPhase} 一致。",
                        $"Telemetry agrees with the current phase {currentPhase}.")
                };
            }

            if (_candidatePhase == rawPhase)
            {
                _candidateSamples++;
            }
            else
            {
                _candidatePhase = rawPhase;
                _candidateSamples = 1;
            }

            if (_candidateSamples < _options.RequiredConsecutiveSamples)
            {
                return new TelemetryFlightPhaseInference
                {
                    CurrentPhase = currentPhase,
                    InferredPhase = rawPhase,
                    Status = TelemetryPhaseInferenceStatus.Debouncing,
                    Confidence = confidence,
                    ShouldTransition = false,
                    ConsecutiveSamples = _candidateSamples,
                    Basis = basis,
                    Message = Msg(
                        $"遥测指向 {rawPhase}，已连续 {_candidateSamples}/{_options.RequiredConsecutiveSamples} 个样本一致，等待防抖确认。",
                        $"Telemetry points to {rawPhase} for {_candidateSamples}/{_options.RequiredConsecutiveSamples} consecutive samples; waiting for debounce confirmation.")
                };
            }

            var legality = _stateMachine.TryTransition(currentPhase, currentPhase, rawPhase, language);
            if (!legality.IsAccepted)
            {
                return new TelemetryFlightPhaseInference
                {
                    CurrentPhase = currentPhase,
                    InferredPhase = rawPhase,
                    Status = TelemetryPhaseInferenceStatus.IllegalTransition,
                    Confidence = confidence,
                    ShouldTransition = false,
                    ConsecutiveSamples = _candidateSamples,
                    Basis = basis,
                    Message = Msg(
                        $"遥测指向 {rawPhase}，但从 {currentPhase} 直接转换不合法，已拒绝建议：{legality.Message}",
                        $"Telemetry points to {rawPhase}, but a direct transition from {currentPhase} is not legal; suggestion rejected: {legality.Message}")
                };
            }

            return new TelemetryFlightPhaseInference
            {
                CurrentPhase = currentPhase,
                InferredPhase = rawPhase,
                Status = TelemetryPhaseInferenceStatus.Inferred,
                Confidence = confidence,
                ShouldTransition = true,
                ConsecutiveSamples = _candidateSamples,
                Basis = basis,
                Message = Msg(
                    $"遥测推断阶段为 {rawPhase}，建议从 {currentPhase} 转换。",
                    $"Telemetry infers phase {rawPhase}; transition from {currentPhase} is suggested.")
            };
        }
    }

    private TelemetryFlightPhaseInference Reject(
        FlightPhase currentPhase,
        TelemetryPhaseInferenceStatus status,
        string message,
        List<string> basis)
    {
        _candidatePhase = FlightPhase.Unknown;
        _candidateSamples = 0;
        return new TelemetryFlightPhaseInference
        {
            CurrentPhase = currentPhase,
            InferredPhase = currentPhase,
            Status = status,
            Confidence = TelemetryPhaseConfidence.None,
            ShouldTransition = false,
            ConsecutiveSamples = 0,
            Basis = basis,
            Message = message
        };
    }

    private static bool IsFinite(double value) => double.IsFinite(value);

    private static double? ResolveHeightAboveGround(
        AircraftSnapshot snapshot,
        TelemetryFlightPhaseContext? context,
        List<string> basis,
        Func<string, string, string> msg)
    {
        if (context?.HeightAboveGroundFeet is { } direct && double.IsFinite(direct))
        {
            basis.Add(msg(
                $"离地高度 {direct:0} 英尺（可信输入）。",
                $"Height above ground {direct:0} ft (trusted input)."));
            return direct;
        }

        if (context?.AirportElevationFeet is { } elevation && double.IsFinite(elevation))
        {
            var derived = snapshot.AltitudeFeet - elevation;
            basis.Add(msg(
                $"离地高度约 {derived:0} 英尺（高度 {snapshot.AltitudeFeet:0} 减机场标高 {elevation:0}）。",
                $"Height above ground about {derived:0} ft (altitude {snapshot.AltitudeFeet:0} minus airport elevation {elevation:0})."));
            return derived;
        }

        basis.Add(msg(
            "无可信离地高度/机场标高，涉及高度的推断降级。",
            "No trusted height above ground or airport elevation; height-based inference is degraded."));
        return null;
    }

    private (FlightPhase Phase, TelemetryPhaseConfidence Confidence, bool Insufficient) InferRawPhase(
        FlightPhase current,
        AircraftSnapshot snapshot,
        double? heightAboveGround,
        List<string> basis,
        Func<string, string, string> msg)
    {
        var groundSpeed = snapshot.GroundSpeedKnots;
        var verticalSpeed = snapshot.VerticalSpeedFpm;

        if (snapshot.IsOnGround)
        {
            basis.Add(msg(
                $"在地面，地速 {groundSpeed:0.#} 节。",
                $"On ground, ground speed {groundSpeed:0.#} kt."));

            // Touchdown: any ground contact while on approach is a landing.
            if (current == FlightPhase.Approach)
            {
                return (FlightPhase.Landing, TelemetryPhaseConfidence.High, false);
            }

            if (groundSpeed > _options.TaxiMaxGroundSpeedKnots)
            {
                // Fast on the ground: takeoff roll, or landing rollout when
                // already in Landing. From anywhere else this is reported
                // as Takeoff and the legality check will reject the jump.
                return current == FlightPhase.Landing
                    ? (FlightPhase.Landing, TelemetryPhaseConfidence.High, false)
                    : (FlightPhase.Takeoff, TelemetryPhaseConfidence.High, false);
            }

            if (groundSpeed <= _options.ParkedMaxGroundSpeedKnots)
            {
                // Stopped. After landing the only legal next step is Taxi;
                // everywhere else stopped means Parked (legality check
                // rejects e.g. Takeoff -> Parked after an aborted takeoff).
                return current == FlightPhase.Landing
                    ? (FlightPhase.Taxi, TelemetryPhaseConfidence.Medium, false)
                    : (FlightPhase.Parked, TelemetryPhaseConfidence.High, false);
            }

            if (groundSpeed <= _options.PushbackMaxGroundSpeedKnots &&
                current is FlightPhase.Parked or FlightPhase.Pushback)
            {
                return (FlightPhase.Pushback, TelemetryPhaseConfidence.Medium, false);
            }

            return (FlightPhase.Taxi, TelemetryPhaseConfidence.High, false);
        }

        basis.Add(msg(
            $"在空中，垂直速度 {verticalSpeed:0} 英尺/分钟，高度 {snapshot.AltitudeFeet:0} 英尺。",
            $"Airborne, vertical speed {verticalSpeed:0} fpm, altitude {snapshot.AltitudeFeet:0} ft."));

        var climbing = verticalSpeed >= _options.ClimbMinVerticalSpeedFpm;
        var descending = verticalSpeed <= -_options.DescentMinVerticalSpeedFpm;
        var lowAltitude = heightAboveGround is { } agl &&
                          agl <= _options.ApproachMaxHeightAboveGroundFeet;

        switch (current)
        {
            case FlightPhase.Takeoff:
                // Liftoff with a positive climb, or clearly above the runway,
                // ends the takeoff phase; otherwise stay in Takeoff.
                return climbing || (heightAboveGround is { } takeoffAgl && takeoffAgl > 400)
                    ? (FlightPhase.Climb, TelemetryPhaseConfidence.High, false)
                    : (FlightPhase.Takeoff, TelemetryPhaseConfidence.Medium, false);

            case FlightPhase.Approach:
                if (verticalSpeed >= _options.GoAroundMinVerticalSpeedFpm)
                {
                    return (FlightPhase.GoAround, TelemetryPhaseConfidence.High, false);
                }

                return (FlightPhase.Approach,
                    heightAboveGround.HasValue
                        ? TelemetryPhaseConfidence.High
                        : TelemetryPhaseConfidence.Medium,
                    false);

            case FlightPhase.GoAround:
                return climbing
                    ? (FlightPhase.Climb, TelemetryPhaseConfidence.High, false)
                    : (FlightPhase.GoAround, TelemetryPhaseConfidence.Medium, false);

            case FlightPhase.Descent:
                if (lowAltitude && !climbing)
                {
                    return (FlightPhase.Approach, TelemetryPhaseConfidence.High, false);
                }

                if (climbing)
                {
                    // Descent -> Climb is not a legal direct transition; the
                    // honest raw inference is Climb and legality rejects it,
                    // rather than silently relabelling it Cruise.
                    return (FlightPhase.Climb, TelemetryPhaseConfidence.Medium, false);
                }

                if (!descending)
                {
                    return (FlightPhase.Cruise, TelemetryPhaseConfidence.Medium, false);
                }

                // Descending without trusted height: cannot tell Descent
                // from Approach, so report insufficient data, not a guess.
                return heightAboveGround.HasValue
                    ? (FlightPhase.Descent, TelemetryPhaseConfidence.High, false)
                    : (FlightPhase.Descent, TelemetryPhaseConfidence.None, true);

            case FlightPhase.Climb:
                if (descending)
                {
                    return (FlightPhase.Descent, TelemetryPhaseConfidence.High, false);
                }

                return climbing
                    ? (FlightPhase.Climb, TelemetryPhaseConfidence.High, false)
                    : (FlightPhase.Cruise, TelemetryPhaseConfidence.Medium, false);

            case FlightPhase.Cruise:
                return descending
                    ? (FlightPhase.Descent, TelemetryPhaseConfidence.High, false)
                    : (FlightPhase.Cruise, TelemetryPhaseConfidence.High, false);

            default:
                // Unknown / Parked / Pushback / Taxi / Landing but airborne:
                // report what the vertical profile says; the legality check
                // rejects jumps the state machine does not allow.
                if (climbing)
                {
                    return (FlightPhase.Climb, TelemetryPhaseConfidence.Medium, false);
                }

                if (descending)
                {
                    return (FlightPhase.Descent, TelemetryPhaseConfidence.Medium, false);
                }

                return (FlightPhase.Cruise, TelemetryPhaseConfidence.Low, false);
        }
    }
}
