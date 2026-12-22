using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Limits for accepting a weather observation as current/local.</summary>
public sealed record SimulatorWeatherInputPolicy(
    TimeSpan MaximumAge,
    double MaximumAirportDistanceMeters)
{
    public static SimulatorWeatherInputPolicy Default { get; } =
        new(TimeSpan.FromMinutes(30), 10_000);

    public bool IsValid =>
        MaximumAge > TimeSpan.Zero && MaximumAge <= TimeSpan.FromHours(6)
        && double.IsFinite(MaximumAirportDistanceMeters)
        && MaximumAirportDistanceMeters >= 0
        && MaximumAirportDistanceMeters <= 100_000;
}

/// <summary>
/// R14.01 offline adapter: turns observations the caller already holds
/// (bridge ambient sample at the user aircraft, or a parsed airport METAR)
/// into <see cref="StructuredWeatherObservation"/> with observation time,
/// sampling position/scope, source and fixed units, and converts usable
/// observations into ATIS weather input.
///
/// Boundaries: no MSFS/COM/network/weather-service access; local ambient
/// values and instrument barometer settings are never airport QNH; partial
/// missing data stays missing; expired, remote, unavailable and unverified
/// inputs are distinguished and never silently upgraded; no runway is
/// inferred. Existing ATIS edition behaviour (R14.02/R14.03) is untouched.
/// </summary>
public static class SimulatorWeatherInputAdapter
{
    private const double EarthRadiusMeters = 6_371_008.8;
    private const double DegreesToRadians = Math.PI / 180.0;

    /// <summary>
    /// Adapts a bridge ambient sample. <paramref name="receivedAt"/> is the
    /// wall-clock receipt time; the observation time is receipt minus the
    /// sample age recorded by the bridge. The barometer value is kept as an
    /// instrument setting, ambient pressure as local pressure; QNH is never
    /// filled from either. Dew point and cloud are not sampled by the
    /// bridge and stay missing.
    /// </summary>
    public static StructuredWeatherObservation FromBridgeAmbient(
        BridgeWeatherObservation? observation,
        DateTimeOffset receivedAt,
        DateTimeOffset now,
        string source,
        SimulatorWeatherInputPolicy? policy = null,
        double? airportLatitude = null,
        double? airportLongitude = null,
        string? airportId = null)
    {
        policy ??= SimulatorWeatherInputPolicy.Default;
        var issues = new List<WeatherObservationIssue>();

        if (observation is null)
        {
            issues.Add(new("WEATHER_UNAVAILABLE", "本机环境天气观测不可用。"));
            return Base(WeatherObservationKind.LocalAmbient,
                WeatherObservationStatus.Unavailable, source, now, issues);
        }

        if (!double.IsFinite(observation.SampleAgeSecondsAtReceipt)
            || observation.SampleAgeSecondsAtReceipt < 0)
        {
            issues.Add(new("OBSERVATION_TIME_UNVERIFIED", "采样年龄无效，观测时间未验证。"));
            return Base(WeatherObservationKind.LocalAmbient,
                WeatherObservationStatus.Unverified, source, now, issues);
        }

        var observedAt = receivedAt.AddSeconds(-observation.SampleAgeSecondsAtReceipt);
        var windDirection = ValidDirection(
            observation.AmbientWindDirectionDegreesTrue, issues);
        var windSpeed = Valid(observation.AmbientWindVelocityKnots, 0, 400,
            "WIND_SPEED_INVALID", issues);
        var visibility = Valid(observation.AmbientVisibilityMeters, 0, 100_000,
            "VISIBILITY_INVALID", issues);
        var temperature = ValidTemperature(
            observation.AmbientTemperatureCelsius, "TEMPERATURE_INVALID", issues);
        var ambientPressure = Valid(observation.AmbientPressureHpa, 100, 1100,
            "AMBIENT_PRESSURE_INVALID", issues);
        var barometer = Valid(observation.BarometerHpa, 800, 1100,
            "BAROMETER_SETTING_INVALID", issues);
        var precipitation = Valid(observation.AmbientPrecipitationRateMm, 0, 1000,
            "PRECIPITATION_INVALID", issues);

        if (barometer is not null)
            issues.Add(new("BAROMETER_SETTING_NOT_QNH",
                "只有本机气压表设定时不得填写机场QNH。"));
        issues.Add(new("DEW_POINT_MISSING", "本机环境采样无露点，保持缺测。"));
        issues.Add(new("CLOUD_MISSING", "本机环境采样无云况，保持缺测。"));

        double? distance = null;
        var remote = false;
        if (airportLatitude is { } lat && airportLongitude is { } lon
            && ValidCoordinate(lat, -90, 90) && ValidCoordinate(lon, -180, 180)
            && ValidCoordinate(observation.SampleLatitude, -90, 90)
            && ValidCoordinate(observation.SampleLongitude, -180, 180))
        {
            distance = DistanceMeters(observation.SampleLatitude,
                observation.SampleLongitude, lat, lon);
            remote = distance > policy.MaximumAirportDistanceMeters;
            if (remote)
                issues.Add(new("REMOTE_SAMPLE",
                    "采样位置远离机场参考点，不得当作该机场天气。"));
        }

        var status = Classify(now, observedAt, source, policy, remote,
            hasAnyField: windSpeed is not null || visibility is not null
                || temperature is not null || ambientPressure is not null,
            // Dew point/cloud are structurally missing from this source.
            partial: true, issues);

        return Base(WeatherObservationKind.LocalAmbient, status, source,
            observedAt, issues) with
        {
            SampleLatitude = ValidCoordinate(observation.SampleLatitude, -90, 90)
                ? observation.SampleLatitude : null,
            SampleLongitude = ValidCoordinate(observation.SampleLongitude, -180, 180)
                ? observation.SampleLongitude : null,
            SampleScope = "本机（用户飞机）位置环境采样",
            AirportId = remote ? null : airportId,
            DistanceToAirportMeters = distance,
            QnhHectopascals = null,
            AmbientPressureHectopascals = ambientPressure,
            BarometerSettingHectopascals = barometer,
            BarometerStandard = observation.BarometerStandard,
            WindDirectionDegreesTrue = windDirection,
            WindSpeedKnots = windSpeed,
            VisibilityMeters = visibility,
            TemperatureCelsius = temperature,
            DewPointCelsius = null,
            PrecipitationRateMillimeters = precipitation
        };
    }

    /// <summary>
    /// Adapts a parsed airport METAR. The caller resolves the report's
    /// day/hour/minute to <paramref name="observedAt"/>; this adapter does
    /// not guess a month or year. A station that does not match
    /// <paramref name="expectedAirportId"/> is remote data: it is recorded
    /// as such and its QNH is not usable for the expected airport.
    /// </summary>
    public static StructuredWeatherObservation FromAirportMetar(
        MetarObservation? metar,
        DateTimeOffset observedAt,
        DateTimeOffset now,
        string source,
        string? expectedAirportId = null,
        SimulatorWeatherInputPolicy? policy = null)
    {
        policy ??= SimulatorWeatherInputPolicy.Default;
        var issues = new List<WeatherObservationIssue>();

        if (metar is null || string.IsNullOrWhiteSpace(metar.StationId))
        {
            issues.Add(new("WEATHER_UNAVAILABLE", "机场天气观测不可用。"));
            return Base(WeatherObservationKind.AirportObservation,
                WeatherObservationStatus.Unavailable, source, observedAt, issues);
        }

        var remote = expectedAirportId is not null
            && !string.Equals(metar.StationId, expectedAirportId,
                StringComparison.OrdinalIgnoreCase);
        if (remote)
            issues.Add(new("REMOTE_STATION",
                "观测站与目标机场不一致，属于异地数据。"));
        if (metar.HasUnparsedTokens)
            issues.Add(new("UNPARSED_TOKENS",
                "报文含未解析组，相关字段保持缺测。"));

        var qnh = Valid(metar.AltimeterHpa, 800, 1100, "QNH_INVALID", issues);
        if (qnh is null && metar.AltimeterHpa is null)
            issues.Add(new("QNH_MISSING", "机场观测无QNH，保持缺测。"));
        var temperature = ValidInt(metar.TemperatureCelsius, -80, 60,
            "TEMPERATURE_INVALID", issues);
        var dewPoint = ValidInt(metar.DewPointCelsius, -80, 60,
            "DEW_POINT_INVALID", issues);
        if (temperature is not null && dewPoint is not null
            && dewPoint > temperature)
        {
            issues.Add(new("DEW_POINT_ABOVE_TEMPERATURE",
                "露点高于温度，露点保持缺测。"));
            dewPoint = null;
        }

        var partial = qnh is null || metar.Wind is null
            || metar.Visibility is null || temperature is null
            || dewPoint is null || metar.CloudLayers.Count == 0;
        if (metar.Wind is null)
            issues.Add(new("WIND_MISSING", "机场观测无风，保持缺测。"));
        if (metar.Visibility is null)
            issues.Add(new("VISIBILITY_MISSING", "机场观测无能见度，保持缺测。"));
        if (metar.CloudLayers.Count == 0)
            issues.Add(new("CLOUD_MISSING", "机场观测无云况组，保持缺测。"));

        var status = Classify(now, observedAt, source, policy, remote,
            hasAnyField: qnh is not null || metar.Wind is not null
                || metar.Visibility is not null || temperature is not null,
            partial, issues);

        return Base(WeatherObservationKind.AirportObservation, status, source,
            observedAt, issues) with
        {
            SampleScope = "机场观测站",
            AirportId = metar.StationId,
            QnhHectopascals = remote ? null : qnh,
            WindDirectionDegreesTrue = metar.Wind?.DirectionDegreesTrue,
            WindSpeedKnots = metar.Wind?.SpeedKnots,
            GustKnots = metar.Wind?.GustKnots,
            VisibilityMeters = metar.Visibility?.Meters,
            TemperatureCelsius = temperature,
            DewPointCelsius = dewPoint,
            CloudLayers = metar.CloudLayers
                .Select(c => new WeatherCloudLayer(
                    c.Amount, c.BaseFeet, c.ConvectiveType, c.HeightUnknown))
                .ToList(),
            PresentWeatherCodes = metar.PresentWeatherCodes.ToList()
        };
    }

    /// <summary>
    /// Converts a usable structured observation into ATIS weather input.
    /// Expired, remote, unavailable or unverified data is rejected whole.
    /// A local ambient sample may contribute wind/visibility/temperature
    /// only, with QNH, dew point and cloud left missing; it never fills
    /// airport QNH. No runway information is produced here.
    /// </summary>
    public static WeatherAtisInputResult ToAtisWeatherInput(
        StructuredWeatherObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        var issues = new List<WeatherObservationIssue>(observation.Issues);

        if (!observation.IsUsableForAtis)
        {
            issues.Add(new("NOT_USABLE_FOR_ATIS",
                $"状态为{observation.Status}的天气不得进入ATIS输入。"));
            return new WeatherAtisInputResult(null, issues);
        }

        if (observation.Kind == WeatherObservationKind.InstrumentSetting)
        {
            issues.Add(new("INSTRUMENT_SETTING_NOT_WEATHER",
                "仪表设定不是天气观测，不得进入ATIS输入。"));
            return new WeatherAtisInputResult(null, issues);
        }

        if (observation.Kind == WeatherObservationKind.LocalAmbient)
            issues.Add(new("LOCAL_AMBIENT_NOT_AIRPORT_QNH",
                "本机环境观测不提供机场QNH、露点与云况，相关字段保持缺测。"));

        var weather = new AtisWeatherSnapshot
        {
            WindDirectionDegrees = observation.WindDirectionDegreesTrue,
            WindSpeedKnots = observation.WindSpeedKnots,
            GustKnots = observation.GustKnots,
            VisibilityMeters = observation.VisibilityMeters,
            TemperatureCelsius = observation.TemperatureCelsius,
            DewPointCelsius = observation.Kind
                == WeatherObservationKind.AirportObservation
                ? observation.DewPointCelsius : null,
            QnhHectopascals = observation.Kind
                == WeatherObservationKind.AirportObservation
                ? observation.QnhHectopascals : null,
            CloudDescriptionZh = observation.Kind
                == WeatherObservationKind.AirportObservation
                ? CloudTextZh(observation.CloudLayers) : null,
            CloudDescriptionEn = observation.Kind
                == WeatherObservationKind.AirportObservation
                ? CloudTextEn(observation.CloudLayers) : null
        };
        return new WeatherAtisInputResult(weather, issues);
    }

    private static WeatherObservationStatus Classify(
        DateTimeOffset now, DateTimeOffset observedAt, string source,
        SimulatorWeatherInputPolicy policy, bool remote, bool hasAnyField,
        bool partial, List<WeatherObservationIssue> issues)
    {
        if (!policy.IsValid)
        {
            issues.Add(new("POLICY_INVALID", "天气输入策略无效，数据未验证。"));
            return WeatherObservationStatus.Unverified;
        }
        if (string.IsNullOrWhiteSpace(source))
        {
            issues.Add(new("SOURCE_UNVERIFIED", "数据来源未标明，未验证。"));
            return WeatherObservationStatus.Unverified;
        }
        if (observedAt > now)
        {
            issues.Add(new("OBSERVED_IN_FUTURE", "观测时间在未来，未验证。"));
            return WeatherObservationStatus.Unverified;
        }
        if (remote)
            return WeatherObservationStatus.RemoteLocation;
        if (now - observedAt > policy.MaximumAge)
        {
            issues.Add(new("OBSERVATION_EXPIRED", "观测已过期。"));
            return WeatherObservationStatus.Expired;
        }
        if (!hasAnyField)
        {
            issues.Add(new("WEATHER_UNAVAILABLE", "无任何可用气象字段。"));
            return WeatherObservationStatus.Unavailable;
        }
        return partial
            ? WeatherObservationStatus.PartiallyMissing
            : WeatherObservationStatus.Available;
    }

    private static StructuredWeatherObservation Base(
        WeatherObservationKind kind, WeatherObservationStatus status,
        string source, DateTimeOffset observedAt,
        List<WeatherObservationIssue> issues) => new()
    {
        Kind = kind,
        Status = status,
        Source = source ?? string.Empty,
        ObservedAt = observedAt,
        Issues = issues
    };

    private static bool ValidCoordinate(double value, double min, double max) =>
        double.IsFinite(value) && value >= min && value <= max;

    private static double? Valid(double? value, double min, double max,
        string code, List<WeatherObservationIssue> issues)
    {
        if (value is null) return null;
        if (double.IsFinite(value.Value) && value.Value >= min
            && value.Value <= max)
            return value;
        issues.Add(new(code, "字段越界或非有限值，保持缺测。"));
        return null;
    }

    private static int? ValidInt(int? value, int min, int max,
        string code, List<WeatherObservationIssue> issues)
    {
        if (value is null) return null;
        if (value.Value >= min && value.Value <= max) return value;
        issues.Add(new(code, "字段越界，保持缺测。"));
        return null;
    }

    private static int? ValidDirection(double? degrees,
        List<WeatherObservationIssue> issues)
    {
        var valid = Valid(degrees, 0, 360, "WIND_DIRECTION_INVALID", issues);
        return valid is null ? null : (int)Math.Round(valid.Value) % 360;
    }

    private static int? ValidTemperature(double? celsius, string code,
        List<WeatherObservationIssue> issues)
    {
        var valid = Valid(celsius, -80, 60, code, issues);
        return valid is null ? null
            : (int)Math.Round(valid.Value, MidpointRounding.AwayFromZero);
    }

    private static string? CloudTextZh(IReadOnlyList<WeatherCloudLayer> layers) =>
        layers.Count == 0 ? null : string.Join("，", layers.Select(l =>
            l.HeightUnknown || l.BaseFeet is null
                ? $"{l.Amount} 云高未知"
                : $"{l.Amount} 云底{l.BaseFeet}英尺"));

    private static string? CloudTextEn(IReadOnlyList<WeatherCloudLayer> layers) =>
        layers.Count == 0 ? null : string.Join(", ", layers.Select(l =>
            l.HeightUnknown || l.BaseFeet is null
                ? $"{l.Amount} base unknown"
                : $"{l.Amount} at {l.BaseFeet} feet"));

    private static double DistanceMeters(
        double latitudeA, double longitudeA, double latitudeB, double longitudeB)
    {
        var latA = latitudeA * DegreesToRadians;
        var latB = latitudeB * DegreesToRadians;
        var deltaLat = latB - latA;
        var deltaLon = (longitudeB - longitudeA) * DegreesToRadians;
        if (deltaLon > Math.PI) deltaLon -= 2 * Math.PI;
        if (deltaLon < -Math.PI) deltaLon += 2 * Math.PI;
        var haversine = Math.Sin(deltaLat / 2) * Math.Sin(deltaLat / 2)
            + Math.Cos(latA) * Math.Cos(latB)
            * Math.Sin(deltaLon / 2) * Math.Sin(deltaLon / 2);
        return EarthRadiusMeters * 2 * Math.Atan2(
            Math.Sqrt(Math.Clamp(haversine, 0, 1)),
            Math.Sqrt(Math.Clamp(1 - haversine, 0, 1)));
    }
}
