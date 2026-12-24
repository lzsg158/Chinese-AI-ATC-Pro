using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic takeoff/configuration callout engine. It consumes caller-provided telemetry
/// snapshots and emits text events only; it does not read MSFS/COM, invoke TTS or play audio.
/// Every takeoff attempt starts explicitly and keeps its own deduplication set.
/// </summary>
public sealed class TakeoffCalloutEngine
{
    public const double PositiveRateThresholdFeetPerMinute = 300;
    public const double MaximumAirspeedKnots = 500;
    public const int MaximumFlapsDegrees = 50;

    private readonly AtcPhraseologyLanguage _language;
    private readonly HashSet<TakeoffCalloutKind> _emitted = [];
    private readonly HashSet<int> _emittedFlaps = [];
    private bool _attemptActive;
    private bool _hasBaseline;
    private bool _wasOnGround;
    private bool _lastGearDown;
    private int _lastFlapsDegrees;

    public TakeoffCalloutEngine(
        TakeoffPerformanceProfile profile,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language));
        ProfileValidation = TakeoffPerformanceValidator.Validate(profile);
        if (!ProfileValidation.IsValid)
            throw new ArgumentException(
                "飞行员输入的性能数据无效：" + string.Join("；", ProfileValidation.Issues),
                nameof(profile));
        _language = language;
    }

    public TakeoffPerformanceValidation ProfileValidation { get; }
    public bool IsAttemptActive => _attemptActive;

    public void BeginTakeoffAttempt()
    {
        ResetAttemptState();
        _attemptActive = true;
    }

    public void AbortTakeoff()
    {
        ResetAttemptState();
        _attemptActive = false;
    }

    public IReadOnlyList<TakeoffCalloutEvent> Process(TakeoffTelemetrySnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!_attemptActive)
            return Array.Empty<TakeoffCalloutEvent>();

        if (!double.IsFinite(snapshot.AirspeedKnots) || snapshot.AirspeedKnots < 0
            || snapshot.AirspeedKnots > MaximumAirspeedKnots)
            throw new ArgumentOutOfRangeException(nameof(snapshot), "空速必须在 0–500 节之间。");
        if (!double.IsFinite(snapshot.VerticalSpeedFeetPerMinute)
            || Math.Abs(snapshot.VerticalSpeedFeetPerMinute) > 10000)
            throw new ArgumentOutOfRangeException(nameof(snapshot), "垂直速度超出有效范围。");
        if (snapshot.FlapsDegrees < 0 || snapshot.FlapsDegrees > MaximumFlapsDegrees)
            throw new ArgumentOutOfRangeException(nameof(snapshot), "襟翼度数必须在 0–50 度之间。");

        var events = new List<TakeoffCalloutEvent>();
        var speeds = ProfileValidation;

        if (snapshot.OnGround)
        {
            if (speeds.V1Knots is { } v1 && snapshot.AirspeedKnots >= v1)
                Emit(events, TakeoffCalloutKind.V1, v1);
            if (speeds.VrKnots is { } vr && snapshot.AirspeedKnots >= vr)
                Emit(events, TakeoffCalloutKind.Vr, vr);
        }

        if (_hasBaseline && _wasOnGround && !snapshot.OnGround && speeds.VrKnots is not null)
            Emit(events, TakeoffCalloutKind.Rotate, null);

        if (_hasBaseline)
        {
            if (snapshot.GearDown != _lastGearDown)
                Emit(events, snapshot.GearDown ? TakeoffCalloutKind.GearDown : TakeoffCalloutKind.GearUp, null);
            if (snapshot.FlapsDegrees != _lastFlapsDegrees && _emittedFlaps.Add(snapshot.FlapsDegrees))
                events.Add(new TakeoffCalloutEvent(
                    TakeoffCalloutKind.Flaps,
                    snapshot.FlapsDegrees,
                    TakeoffCalloutFormatter.Format(
                        TakeoffCalloutKind.Flaps, snapshot.FlapsDegrees, _language)));
        }

        if (!snapshot.OnGround && speeds.V2Knots is { } v2 && snapshot.AirspeedKnots >= v2)
            Emit(events, TakeoffCalloutKind.V2, v2);

        if (!snapshot.OnGround
            && snapshot.VerticalSpeedFeetPerMinute >= PositiveRateThresholdFeetPerMinute)
            Emit(events, TakeoffCalloutKind.PositiveRate, null);

        _hasBaseline = true;
        _wasOnGround = snapshot.OnGround;
        _lastGearDown = snapshot.GearDown;
        _lastFlapsDegrees = snapshot.FlapsDegrees;
        return events;
    }

    private void Emit(ICollection<TakeoffCalloutEvent> events, TakeoffCalloutKind kind, double? value)
    {
        if (!_emitted.Add(kind))
            return;
        events.Add(new TakeoffCalloutEvent(
            kind,
            value,
            TakeoffCalloutFormatter.Format(kind, value, _language)));
    }

    private void ResetAttemptState()
    {
        _emitted.Clear();
        _emittedFlaps.Clear();
        _hasBaseline = false;
        _wasOnGround = false;
        _lastGearDown = false;
        _lastFlapsDegrees = 0;
    }
}
