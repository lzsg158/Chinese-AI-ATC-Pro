using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 无模拟器也能跑的脚本化飞机状态源。移植自 StormATC MockSimulatorConnector / MockAircraftModel（MIT），
/// 改为由调用方驱动 <see cref="Step"/>（不建计时器、不起线程），只产出物理状态，不做任何 ATC 判断。
/// </summary>
public sealed class MockSimulatorFeed
{
    private const double StandOffsetLat = 0.0000;
    private const double StandOffsetLon = 0.0000;
    private const double PushbackOffsetLat = 0.0010;
    private const double PushbackOffsetLon = 0.0007;
    private const double HoldingOffsetLat = 0.0035;
    private const double HoldingOffsetLon = 0.0025;
    private const double RunwayOffsetLat = 0.0045;
    private const double RunwayOffsetLon = 0.0030;
    private const double ExitOffsetLat = 0.0045;
    private const double ExitOffsetLon = 0.0037;
    private const double ClimbTargetOffsetLat = 0.0600;
    private const double ClimbTargetOffsetLon = 0.0300;
    private const double ApproachOffsetLat = -0.0300;
    private const double ApproachOffsetLon = 0.0030;
    private const double ShortFinalOffsetLat = -0.0030;
    private const double ShortFinalOffsetLon = 0.0030;

    private const double FieldElevationFeet = 20;
    private const double TakeoffRotateSpeedKnots = 150;

    private readonly string _callsign;
    private readonly double _anchorLatitude;
    private readonly double _anchorLongitude;
    private readonly decimal _initialCom1ActiveMHz;

    private MockSimulatorState _state;
    private DateTimeOffset _timestamp;

    public MockSimulatorFeed(
        string callsign = "DEMO1234",
        double anchorLatitude = 40.0000,
        double anchorLongitude = 116.0000,
        decimal com1ActiveMHz = 121.800m,
        DateTimeOffset? startTimeUtc = null)
    {
        _callsign = string.IsNullOrWhiteSpace(callsign) ? "DEMO1234" : callsign.Trim();
        _anchorLatitude = anchorLatitude;
        _anchorLongitude = anchorLongitude;
        _initialCom1ActiveMHz = com1ActiveMHz;
        _timestamp = startTimeUtc ?? DateTimeOffset.UtcNow;
        _state = CreateAtStand();
    }

    /// <summary>当前脚本阶段。</summary>
    public MockFlightStage Stage => _state.Stage;

    /// <summary>当前物理状态。</summary>
    public MockSimulatorState State => _state;

    /// <summary>当前时刻（随 Step 推进）。</summary>
    public DateTimeOffset Timestamp => _timestamp;

    /// <summary>输出与 Core 一致的飞机快照。</summary>
    public AircraftSnapshot ToSnapshot() => new()
    {
        Callsign = _callsign,
        Latitude = _state.Latitude,
        Longitude = _state.Longitude,
        AltitudeFeet = _state.AltitudeFeet,
        // Mock 自己提供推算的指示空速（地面等于地速，空中 0.85 倍地速），不是从缺失字段“补 0”。
        IndicatedAirspeedKnots = _state.IsOnGround
            ? _state.GroundSpeedKnots
            : _state.GroundSpeedKnots * 0.85,
        GroundSpeedKnots = _state.GroundSpeedKnots,
        HeadingDegrees = _state.HeadingDegrees,
        VerticalSpeedFpm = _state.VerticalSpeedFpm,
        IsOnGround = _state.IsOnGround,
        Timestamp = _timestamp
    };

    /// <summary>推进到下一个脚本阶段（与 StormATC 相同的顺序）。</summary>
    public void AdvanceStage()
    {
        MockFlightStage next = _state.Stage switch
        {
            MockFlightStage.AtStand => MockFlightStage.PushedBack,
            MockFlightStage.PushedBack => MockFlightStage.Taxiing,
            MockFlightStage.Taxiing => MockFlightStage.HoldingShort,
            MockFlightStage.HoldingShort => MockFlightStage.LiningUp,
            MockFlightStage.LiningUp => MockFlightStage.TakeoffRoll,
            MockFlightStage.TakeoffRoll => MockFlightStage.Climbing,
            MockFlightStage.Climbing => MockFlightStage.Cruise,
            MockFlightStage.Cruise => MockFlightStage.Descending,
            MockFlightStage.Descending => MockFlightStage.OnApproach,
            MockFlightStage.OnApproach => MockFlightStage.ShortFinal,
            MockFlightStage.ShortFinal => MockFlightStage.Landed,
            MockFlightStage.Landed => MockFlightStage.TaxiingIn,
            MockFlightStage.TaxiingIn => MockFlightStage.Parked,
            _ => MockFlightStage.Parked
        };

        _state = TransitionTo(next);
    }

    /// <summary>直接跳转到某个阶段。</summary>
    public void SetStage(MockFlightStage stage)
    {
        if (!Enum.IsDefined(stage))
            throw new ArgumentOutOfRangeException(nameof(stage));
        _state = TransitionTo(stage);
    }

    /// <summary>覆写高度；低于 50 英尺视为在地面。</summary>
    public void SetAltitude(double feet)
    {
        _state = _state with { AltitudeFeet = feet, IsOnGround = feet < 50 };
    }

    public void SetHeading(double degrees)
    {
        _state = _state with { HeadingDegrees = NormalizeDegrees(degrees) };
    }

    public void SetOnGround(bool onGround)
    {
        _state = _state with { IsOnGround = onGround };
    }

    public void SetPosition(double latitude, double longitude)
    {
        _state = _state with { Latitude = latitude, Longitude = longitude };
    }

    public void SetGroundSpeed(double knots)
    {
        _state = _state with { GroundSpeedKnots = knots };
    }

    /// <summary>设置停机刹车与发动机构型。</summary>
    public void SetParked(bool parkingBrakeSet, bool enginesRunning)
    {
        _state = _state with { ParkingBrakeSet = parkingBrakeSet, EnginesRunning = enginesRunning };
    }

    /// <summary>直接改 COM1 主频（供转频/频率校验演示）。</summary>
    public void SetCom1Active(decimal frequencyMHz)
    {
        _state = _state with { Com1ActiveMHz = frequencyMHz };
    }

    /// <summary>把飞机放到跑道上（未获许可），用来演示等待点/跑道侵入路径。</summary>
    public void TriggerRunwayIncursion(double latitude, double longitude)
    {
        _state = _state with
        {
            Latitude = latitude,
            Longitude = longitude,
            IsOnGround = true,
            GroundSpeedKnots = 12,
            Stage = MockFlightStage.Taxiing
        };
    }

    /// <summary>进入复飞：离地、爬升、位于跑道上空。</summary>
    public void TriggerGoAround()
    {
        _state = _state with
        {
            Stage = MockFlightStage.Climbing,
            IsOnGround = false,
            AltitudeFeet = Math.Max(_state.AltitudeFeet, 800),
            VerticalSpeedFpm = 1800,
            GroundSpeedKnots = 160
        };
    }

    /// <summary>回到初始停机位。</summary>
    public void Reset()
    {
        _state = CreateAtStand();
    }

    /// <summary>推进一个时间步长（确定性；不依赖系统时钟）。</summary>
    public void Step(TimeSpan elapsed)
    {
        if (elapsed <= TimeSpan.Zero)
            return;

        _timestamp += elapsed;
        double hours = elapsed.TotalHours;
        double minutes = elapsed.TotalMinutes;

        double altitude = _state.AltitudeFeet;
        double verticalSpeed = _state.VerticalSpeedFpm;

        // 垂直方向：朝目标高度移动，到点后干净停止。
        if (Math.Abs(_state.TargetAltitudeFeet - altitude) > 10 && Math.Abs(verticalSpeed) > 1)
        {
            double delta = verticalSpeed * minutes;
            double next = altitude + delta;
            bool overshotClimb = verticalSpeed > 0 && next >= _state.TargetAltitudeFeet;
            bool overshotDescent = verticalSpeed < 0 && next <= _state.TargetAltitudeFeet;
            if (overshotClimb || overshotDescent)
            {
                altitude = _state.TargetAltitudeFeet;
                verticalSpeed = 0;
            }
            else
            {
                altitude = next;
            }
        }

        // 水平方向：按地速朝目标点插值。
        double latitude = _state.Latitude;
        double longitude = _state.Longitude;
        double heading = _state.HeadingDegrees;
        double? targetLatitude = _state.TargetLatitude;
        double? targetLongitude = _state.TargetLongitude;

        if (targetLatitude.HasValue && targetLongitude.HasValue && _state.GroundSpeedKnots > 0.1)
        {
            double distance = DistanceNauticalMiles(latitude, longitude, targetLatitude.Value, targetLongitude.Value);
            double travelled = _state.GroundSpeedKnots * hours;
            if (travelled >= distance)
            {
                latitude = targetLatitude.Value;
                longitude = targetLongitude.Value;
                targetLatitude = null;
                targetLongitude = null;
            }
            else
            {
                double bearing = BearingDegrees(latitude, longitude, targetLatitude.Value, targetLongitude.Value);
                (latitude, longitude) = Project(latitude, longitude, bearing, travelled);
                heading = bearing;
            }
        }

        // 起飞滑跑：加速，达到抬轮速度后转爬升。
        if (_state.Stage == MockFlightStage.TakeoffRoll)
        {
            double speed = Math.Min(_state.GroundSpeedKnots + 60 * minutes * 60, 170);
            if (speed >= TakeoffRotateSpeedKnots)
            {
                _state = TransitionTo(MockFlightStage.Climbing) with { GroundSpeedKnots = speed };
                return;
            }

            (double rollLat, double rollLon) = Project(latitude, longitude, heading, speed * hours);
            _state = _state with
            {
                GroundSpeedKnots = speed,
                Latitude = rollLat,
                Longitude = rollLon,
                HeadingDegrees = heading,
                AltitudeFeet = altitude,
                VerticalSpeedFpm = verticalSpeed
            };
            return;
        }

        // 短五边：触地后转落地。
        if (_state.Stage == MockFlightStage.ShortFinal && altitude <= _state.TargetAltitudeFeet + 5)
        {
            _state = TransitionTo(MockFlightStage.Landed);
            return;
        }

        _state = _state with
        {
            Latitude = latitude,
            Longitude = longitude,
            TargetLatitude = targetLatitude,
            TargetLongitude = targetLongitude,
            AltitudeFeet = altitude,
            VerticalSpeedFpm = verticalSpeed,
            HeadingDegrees = heading,
            IsOnGround = _state.IsOnGround && altitude < 100
        };
    }

    private MockSimulatorState CreateAtStand() => new()
    {
        Stage = MockFlightStage.AtStand,
        Latitude = _anchorLatitude + StandOffsetLat,
        Longitude = _anchorLongitude + StandOffsetLon,
        TargetLatitude = null,
        TargetLongitude = null,
        AltitudeFeet = FieldElevationFeet,
        TargetAltitudeFeet = FieldElevationFeet,
        GroundSpeedKnots = 0,
        HeadingDegrees = 180,
        VerticalSpeedFpm = 0,
        IsOnGround = true,
        ParkingBrakeSet = true,
        EnginesRunning = false,
        Com1ActiveMHz = _initialCom1ActiveMHz
    };

    private MockSimulatorState TransitionTo(MockFlightStage stage) => stage switch
    {
        MockFlightStage.AtStand => CreateAtStand(),

        MockFlightStage.PushedBack => _state with
        {
            Stage = stage,
            Latitude = _anchorLatitude + PushbackOffsetLat,
            Longitude = _anchorLongitude + PushbackOffsetLon,
            TargetLatitude = null,
            TargetLongitude = null,
            GroundSpeedKnots = 0,
            HeadingDegrees = 0,
            IsOnGround = true,
            ParkingBrakeSet = true,
            EnginesRunning = true,
            AltitudeFeet = FieldElevationFeet,
            TargetAltitudeFeet = FieldElevationFeet,
            VerticalSpeedFpm = 0
        },

        MockFlightStage.Taxiing => _state with
        {
            Stage = stage,
            TargetLatitude = _anchorLatitude + HoldingOffsetLat,
            TargetLongitude = _anchorLongitude + HoldingOffsetLon,
            GroundSpeedKnots = 15,
            IsOnGround = true,
            ParkingBrakeSet = false,
            EnginesRunning = true,
            AltitudeFeet = FieldElevationFeet,
            TargetAltitudeFeet = FieldElevationFeet,
            VerticalSpeedFpm = 0
        },

        MockFlightStage.HoldingShort => _state with
        {
            Stage = stage,
            Latitude = _anchorLatitude + HoldingOffsetLat,
            Longitude = _anchorLongitude + HoldingOffsetLon,
            TargetLatitude = null,
            TargetLongitude = null,
            GroundSpeedKnots = 0,
            HeadingDegrees = 90,
            IsOnGround = true,
            EnginesRunning = true,
            AltitudeFeet = FieldElevationFeet,
            VerticalSpeedFpm = 0
        },

        MockFlightStage.LiningUp => _state with
        {
            Stage = stage,
            Latitude = _anchorLatitude + RunwayOffsetLat,
            Longitude = _anchorLongitude + RunwayOffsetLon,
            TargetLatitude = null,
            TargetLongitude = null,
            GroundSpeedKnots = 5,
            HeadingDegrees = 180,
            IsOnGround = true,
            EnginesRunning = true,
            AltitudeFeet = FieldElevationFeet,
            TargetAltitudeFeet = FieldElevationFeet,
            VerticalSpeedFpm = 0
        },

        MockFlightStage.TakeoffRoll => _state with
        {
            Stage = stage,
            GroundSpeedKnots = 80,
            HeadingDegrees = 180,
            IsOnGround = true,
            EnginesRunning = true,
            TargetAltitudeFeet = 7000,
            VerticalSpeedFpm = 0
        },

        MockFlightStage.Climbing => _state with
        {
            Stage = stage,
            IsOnGround = false,
            GroundSpeedKnots = 220,
            AltitudeFeet = Math.Max(_state.AltitudeFeet, 1200),
            TargetAltitudeFeet = 7000,
            VerticalSpeedFpm = 2200,
            TargetLatitude = _anchorLatitude + ClimbTargetOffsetLat,
            TargetLongitude = _anchorLongitude + ClimbTargetOffsetLon
        },

        MockFlightStage.Cruise => _state with
        {
            Stage = stage,
            IsOnGround = false,
            GroundSpeedKnots = 420,
            AltitudeFeet = 12000,
            TargetAltitudeFeet = 12000,
            VerticalSpeedFpm = 0,
            TargetLatitude = _anchorLatitude + ClimbTargetOffsetLat,
            TargetLongitude = _anchorLongitude + ClimbTargetOffsetLon
        },

        MockFlightStage.Descending => _state with
        {
            Stage = stage,
            IsOnGround = false,
            GroundSpeedKnots = 300,
            TargetAltitudeFeet = 7000,
            VerticalSpeedFpm = -1800
        },

        MockFlightStage.OnApproach => _state with
        {
            Stage = stage,
            IsOnGround = false,
            Latitude = _anchorLatitude + ApproachOffsetLat,
            Longitude = _anchorLongitude + ApproachOffsetLon,
            TargetLatitude = _anchorLatitude + RunwayOffsetLat,
            TargetLongitude = _anchorLongitude + RunwayOffsetLon,
            AltitudeFeet = 3000,
            TargetAltitudeFeet = 3000,
            GroundSpeedKnots = 180,
            HeadingDegrees = 360,
            VerticalSpeedFpm = 0
        },

        MockFlightStage.ShortFinal => _state with
        {
            Stage = stage,
            IsOnGround = false,
            Latitude = _anchorLatitude + ShortFinalOffsetLat,
            Longitude = _anchorLongitude + ShortFinalOffsetLon,
            TargetLatitude = _anchorLatitude + RunwayOffsetLat,
            TargetLongitude = _anchorLongitude + RunwayOffsetLon,
            AltitudeFeet = 600,
            TargetAltitudeFeet = FieldElevationFeet,
            GroundSpeedKnots = 140,
            HeadingDegrees = 360,
            VerticalSpeedFpm = -700
        },

        MockFlightStage.Landed => _state with
        {
            Stage = stage,
            IsOnGround = true,
            Latitude = _anchorLatitude + ExitOffsetLat,
            Longitude = _anchorLongitude + ExitOffsetLon,
            TargetLatitude = null,
            TargetLongitude = null,
            AltitudeFeet = FieldElevationFeet,
            TargetAltitudeFeet = FieldElevationFeet,
            GroundSpeedKnots = 25,
            HeadingDegrees = 360,
            VerticalSpeedFpm = 0,
            EnginesRunning = true
        },

        MockFlightStage.TaxiingIn => _state with
        {
            Stage = stage,
            IsOnGround = true,
            TargetLatitude = _anchorLatitude + StandOffsetLat,
            TargetLongitude = _anchorLongitude + StandOffsetLon,
            GroundSpeedKnots = 15,
            AltitudeFeet = FieldElevationFeet,
            TargetAltitudeFeet = FieldElevationFeet,
            ParkingBrakeSet = false,
            EnginesRunning = true,
            VerticalSpeedFpm = 0
        },

        MockFlightStage.Parked => _state with
        {
            Stage = stage,
            IsOnGround = true,
            Latitude = _anchorLatitude + StandOffsetLat,
            Longitude = _anchorLongitude + StandOffsetLon,
            TargetLatitude = null,
            TargetLongitude = null,
            GroundSpeedKnots = 0,
            AltitudeFeet = FieldElevationFeet,
            VerticalSpeedFpm = 0,
            ParkingBrakeSet = true,
            EnginesRunning = false
        },

        _ => _state with { Stage = stage }
    };

    // ---- 轻量球面几何（局部近似，足够 Mock 运动）----

    private static double DistanceNauticalMiles(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = (lat2 - lat1) * 60;
        double dLon = (lon2 - lon1) * 60 * Math.Cos(ToRadians((lat1 + lat2) / 2));
        return Math.Sqrt(dLat * dLat + dLon * dLon);
    }

    private static double BearingDegrees(double lat1, double lon1, double lat2, double lon2)
    {
        double phi1 = ToRadians(lat1);
        double phi2 = ToRadians(lat2);
        double dLambda = ToRadians(lon2 - lon1);
        double y = Math.Sin(dLambda) * Math.Cos(phi2);
        double x = Math.Cos(phi1) * Math.Sin(phi2) - Math.Sin(phi1) * Math.Cos(phi2) * Math.Cos(dLambda);
        return NormalizeDegrees(ToDegrees(Math.Atan2(y, x)));
    }

    private static (double Latitude, double Longitude) Project(double latitude, double longitude, double bearingDegrees, double distanceNm)
    {
        double bearing = ToRadians(bearingDegrees);
        double dLat = distanceNm * Math.Cos(bearing) / 60;
        double dLon = distanceNm * Math.Sin(bearing) / (60 * Math.Max(0.01, Math.Cos(ToRadians(latitude))));
        return (latitude + dLat, longitude + dLon);
    }

    private static double NormalizeDegrees(double degrees)
    {
        double value = degrees % 360;
        return value < 0 ? value + 360 : value;
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;
    private static double ToDegrees(double radians) => radians * 180 / Math.PI;
}
