using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 航班数据记录器：2Hz 环形采样、起飞/落地/关车检测、接地数据与基础报告。
/// 移植自 OpenFrequency core/black_box.py（MIT）；去掉线程、pandas/matplotlib、
/// 截图与 event_bus，改为调用方驱动的 OnTelemetry/LastReport。
/// </summary>
public sealed class FlightDataRecorder
{
    public const int DefaultCapacity = 7200;
    public const double DefaultIntervalSeconds = 0.5;
    public const double MinReportDurationSeconds = 60;

    private readonly Queue<FlightRecorderSample> _samples = new();
    private double? _lastRecordTime;
    private bool _wasOnGround = true;
    private bool _flightStarted;
    private bool _flightEnded;
    private double? _flightStartTime;

    public FlightDataRecorder(
        int capacity = DefaultCapacity,
        double intervalSeconds = DefaultIntervalSeconds,
        Func<DateTimeOffset>? clock = null)
    {
        Capacity = capacity < 1 ? 1 : capacity;
        IntervalSeconds = intervalSeconds <= 0 ? DefaultIntervalSeconds : intervalSeconds;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    private readonly Func<DateTimeOffset> _clock;

    public int Capacity { get; }
    public double IntervalSeconds { get; }
    public bool IsEnabled { get; set; } = true;
    public bool IsFlightStarted => _flightStarted;
    public bool IsFlightEnded => _flightEnded;
    public double? FlightStartTimeSeconds => _flightStartTime;
    public LandingCapture? Landing { get; private set; }
    public FlightRecorderReport? LastReport { get; private set; }

    public IReadOnlyList<FlightRecorderSample> Samples => _samples.ToArray();

    /// <summary>记录一次遥测；被速率限制或停机时返回 false。</summary>
    public bool OnTelemetry(FlightRecorderSample sample)
    {
        if (!IsEnabled)
        {
            return false;
        }

        if (_lastRecordTime is { } last && sample.TimestampSeconds - last < IntervalSeconds)
        {
            return false;
        }

        _lastRecordTime = sample.TimestampSeconds;
        _samples.Enqueue(sample);
        while (_samples.Count > Capacity)
        {
            _samples.Dequeue();
        }

        if (!_flightStarted && (!sample.IsOnGround || sample.AirspeedKnots > 40))
        {
            _flightStarted = true;
            _flightEnded = false;
            _flightStartTime = sample.TimestampSeconds;
        }

        if (_flightStarted && !_wasOnGround && sample.IsOnGround)
        {
            Landing = CaptureLanding(sample);
        }

        if (_flightStarted && !_flightEnded && sample.IsOnGround)
        {
            bool engineOff = sample.N1Percent < 5 || !sample.EngineCombustion;
            if (sample.AirspeedKnots < 1 && (sample.ParkingBrakeSet || engineOff))
            {
                double duration = _flightStartTime is { } start ? sample.TimestampSeconds - start : 0;
                _flightStarted = false;
                _flightEnded = true;
                if (duration >= MinReportDurationSeconds)
                {
                    LastReport = BuildReport(duration);
                }
            }
        }

        _wasOnGround = sample.IsOnGround;
        return true;
    }

    public LandingCapture CaptureLanding(FlightRecorderSample touchdown)
    {
        var recent = _samples.Skip(Math.Max(0, _samples.Count - 20)).ToArray();
        int bounces = 0;
        bool lastGround = true;
        foreach (FlightRecorderSample item in recent)
        {
            if (item.IsOnGround != lastGround)
            {
                if (item.IsOnGround)
                {
                    bounces++;
                }

                lastGround = item.IsOnGround;
            }
        }

        bounces = Math.Max(0, bounces - 1);

        double headingTotal = 0;
        int headingCount = 0;
        for (int i = 1; i < recent.Length; i++)
        {
            double diff = Math.Abs(recent[i].HeadingDegrees - recent[i - 1].HeadingDegrees);
            if (diff > 180)
            {
                diff = 360 - diff;
            }

            headingTotal += diff;
            headingCount++;
        }

        PassengerReaction reaction = touchdown.GForce < 1.3
            ? PassengerReaction.Applause
            : touchdown.GForce > 1.8
                ? PassengerReaction.Scream
                : PassengerReaction.Normal;

        return new LandingCapture
        {
            TimestampSeconds = touchdown.TimestampSeconds,
            GForce = touchdown.GForce,
            Bounces = bounces,
            HeadingStabilityDegrees = headingCount == 0 ? 0 : headingTotal / headingCount,
            TouchdownSpeedKnots = touchdown.AirspeedKnots,
            Flaps = touchdown.Flaps,
            PitchDegrees = touchdown.PitchDegrees,
            VerticalSpeedFpm = touchdown.VerticalSpeedFpm,
            Reaction = reaction
        };
    }

    public FlightStats ComputeStats()
    {
        if (_samples.Count == 0)
        {
            return FlightStats.Empty;
        }

        FlightRecorderSample[] data = _samples.ToArray();
        double[] fuelFlows = data.Where(r => r.FuelFlowPph > 0).Select(r => r.FuelFlowPph).ToArray();
        double maxVsUp = data.Max(r => r.VerticalSpeedFpm);
        double maxVsDown = data.Min(r => r.VerticalSpeedFpm);

        return new FlightStats
        {
            MaxAltitudeFeet = data.Max(r => r.AltitudeFeet),
            MaxAirspeedKnots = data.Max(r => r.AirspeedKnots),
            MaxGForce = data.Max(r => r.GForce),
            MinGForce = data.Min(r => r.GForce),
            MaxBankAngleDegrees = data.Max(r => Math.Abs(r.BankDegrees)),
            MaxPitchAngleDegrees = data.Max(r => Math.Abs(r.PitchDegrees)),
            AvgFuelFlowPph = fuelFlows.Length == 0 ? 0 : fuelFlows.Average(),
            AirborneTimeSeconds = data.Count(r => !r.IsOnGround) * IntervalSeconds,
            MaxClimbRateFpm = maxVsUp,
            MaxDescentRateFpm = Math.Abs(maxVsDown),
            TotalRecords = data.Length
        };
    }

    public void Clear()
    {
        _samples.Clear();
        _lastRecordTime = null;
        _wasOnGround = true;
        _flightStarted = false;
        _flightEnded = false;
        _flightStartTime = null;
        Landing = null;
        LastReport = null;
    }

    private FlightRecorderReport BuildReport(double durationSeconds)
    {
        FlightRecorderSample[] data = _flightStartTime is { } start
            ? _samples.Where(r => r.TimestampSeconds >= start).ToArray()
            : _samples.ToArray();

        LandingCapture? landing = Landing;
        DateTimeOffset now = _clock();
        return new FlightRecorderReport
        {
            ReportId = $"flight_{now:yyyyMMdd_HHmmss}",
            GeneratedAt = now,
            DurationMinutes = (double)Math.Round((decimal)durationSeconds / 60m, 1, MidpointRounding.AwayFromZero),
            MaxAltitudeFeet = data.Length == 0 ? 0 : data.Max(r => r.AltitudeFeet),
            MaxAirspeedKnots = data.Length == 0 ? 0 : data.Max(r => r.AirspeedKnots),
            MaxVerticalSpeedFpm = data.Length == 0 ? 0 : data.Max(r => Math.Abs(r.VerticalSpeedFpm)),
            LandingGNumber = landing?.GForce,
            LandingVerticalSpeedFpm = landing?.VerticalSpeedFpm,
            LandingSpeedKnots = landing?.TouchdownSpeedKnots,
            Bounces = landing?.Bounces ?? 0,
            DataPoints = data.Length,
            Reaction = landing?.Reaction ?? PassengerReaction.Normal,
            Stats = ComputeStats()
        };
    }
}
