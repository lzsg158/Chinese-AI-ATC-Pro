namespace ChineseAiAtc.Core.Models;

/// <summary>
/// R14.01 (MOD-29) offline simulator-weather input boundary. These records
/// only structure observations a caller already obtained; nothing here
/// connects to MSFS, COM, a network or a weather service, and no missing
/// weather or runway is ever invented.
/// </summary>
public enum WeatherObservationKind
{
    /// <summary>Ambient values sampled at the user aircraft position.</summary>
    LocalAmbient,

    /// <summary>An instrument setting (e.g. the aircraft barometer setting).</summary>
    InstrumentSetting,

    /// <summary>An observation reported for a specific airport/station.</summary>
    AirportObservation
}

public enum WeatherObservationStatus
{
    Available,
    PartiallyMissing,
    Expired,
    RemoteLocation,
    Unavailable,
    Unverified
}

/// <summary>One explicit problem. Code is stable; Message is human-readable.</summary>
public sealed record WeatherObservationIssue(string Code, string Message);

/// <summary>One cloud layer as reported; unknown height stays unknown.</summary>
public sealed record WeatherCloudLayer(
    string Amount, int? BaseFeet, string? ConvectiveType, bool HeightUnknown);

/// <summary>
/// A structured weather observation with provenance. Units are fixed by the
/// field names. <see cref="QnhHectopascals"/> is only ever populated for
/// <see cref="WeatherObservationKind.AirportObservation"/>; a local ambient
/// pressure or an instrument barometer setting is recorded separately and
/// is never presented as airport QNH. Missing fields stay null.
/// </summary>
public sealed record StructuredWeatherObservation
{
    public required WeatherObservationKind Kind { get; init; }
    public required WeatherObservationStatus Status { get; init; }

    /// <summary>Caller-declared data source, e.g. a bridge or METAR feed name.</summary>
    public required string Source { get; init; }

    public required DateTimeOffset ObservedAt { get; init; }

    /// <summary>Sampling position for local samples; null when not applicable.</summary>
    public double? SampleLatitude { get; init; }
    public double? SampleLongitude { get; init; }

    /// <summary>Human-readable sampling scope, e.g. user-aircraft position.</summary>
    public string? SampleScope { get; init; }

    /// <summary>Airport/station the observation belongs to, when it has one.</summary>
    public string? AirportId { get; init; }

    /// <summary>Distance from sample to the airport reference, when checked.</summary>
    public double? DistanceToAirportMeters { get; init; }

    /// <summary>Airport QNH. Airport observations only; otherwise null.</summary>
    public double? QnhHectopascals { get; init; }

    /// <summary>Local ambient pressure at the sample point. Never QNH.</summary>
    public double? AmbientPressureHectopascals { get; init; }

    /// <summary>Aircraft barometer setting. An instrument setting, never QNH.</summary>
    public double? BarometerSettingHectopascals { get; init; }
    public bool? BarometerStandard { get; init; }

    public int? WindDirectionDegreesTrue { get; init; }
    public double? WindSpeedKnots { get; init; }
    public double? GustKnots { get; init; }
    public double? VisibilityMeters { get; init; }
    public int? TemperatureCelsius { get; init; }
    public int? DewPointCelsius { get; init; }
    public IReadOnlyList<WeatherCloudLayer> CloudLayers { get; init; } = [];
    public IReadOnlyList<string> PresentWeatherCodes { get; init; } = [];
    public double? PrecipitationRateMillimeters { get; init; }

    public required IReadOnlyList<WeatherObservationIssue> Issues { get; init; }

    /// <summary>True when the data may feed an ATIS weather snapshot.</summary>
    public bool IsUsableForAtis =>
        Status is WeatherObservationStatus.Available
            or WeatherObservationStatus.PartiallyMissing;
}

/// <summary>Result of converting a structured observation to ATIS input.</summary>
public sealed record WeatherAtisInputResult(
    AtisWeatherSnapshot? Weather,
    IReadOnlyList<WeatherObservationIssue> Issues)
{
    public bool Accepted => Weather is not null;
}
