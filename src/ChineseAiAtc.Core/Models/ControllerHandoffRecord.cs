namespace ChineseAiAtc.Core.Models;

public sealed record ControllerHandoffRecord(
    AtcStation FromStation,
    AtcStation ToStation,
    ControllerHandoffStatus Status,
    DateTimeOffset Timestamp,
    decimal? FrequencyMHz = null,
    RadioUnit? RadioUnit = null);
