using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Offline flight recorder (MOD-32 / R15.01 foundation). It records only
/// caller-supplied observations per flight; it does not connect to MSFS, a
/// Bridge, the Host or any cloud service, and never infers missing values.
/// </summary>
public interface IFlightRecorder
{
    FlightRecordEvent Record(FlightRecordEventDraft draft);
    IReadOnlyList<FlightRecordEvent> Snapshot(string flightId);
    IReadOnlyList<string> FlightIds { get; }
}

/// <summary>Append-only persistence for flight-record events.</summary>
public interface IFlightRecordStore
{
    void Append(FlightRecordEvent recordEvent);
}

/// <summary>Strict validation for flight-record events and drafts.</summary>
public static class FlightRecordEventValidator
{
    public static IReadOnlyList<FlightRecordValidationIssue> Validate(
        FlightRecordEvent recordEvent)
    {
        ArgumentNullException.ThrowIfNull(recordEvent);
        var issues = new List<FlightRecordValidationIssue>();
        if (recordEvent.SchemaVersion != FlightRecordEvent.CurrentSchemaVersion)
            Add(issues, "SCHEMA_VERSION_UNSUPPORTED", "schemaVersion",
                $"当前仅支持 schemaVersion={FlightRecordEvent.CurrentSchemaVersion}。");
        if (recordEvent.Sequence < 1)
            Add(issues, "SEQUENCE_INVALID", "sequence", "事件序号必须从 1 开始单调递增。");
        if (recordEvent.TimestampUtc.Offset != TimeSpan.Zero
            || recordEvent.TimestampUtc == default
            || recordEvent.TimestampUtc.Year is < 2000 or > 2100)
        {
            Add(issues, "TIMESTAMP_INVALID", "timestampUtc",
                "事件时间戳必须是有效的 UTC 时间。");
        }
        ValidateCommon(
            issues,
            recordEvent.FlightId, recordEvent.Callsign, recordEvent.Type,
            recordEvent.Phase, recordEvent.PreviousPhase,
            recordEvent.AltitudeFeet, recordEvent.IndicatedAirspeedKnots,
            recordEvent.GroundSpeedKnots, recordEvent.HeadingDegrees,
            recordEvent.VerticalSpeedFeetPerMinute, recordEvent.LatitudeDegrees,
            recordEvent.LongitudeDegrees,
            recordEvent.OriginAirportId, recordEvent.DestinationAirportId,
            recordEvent.RouteText, recordEvent.NextWaypointId,
            recordEvent.Station, recordEvent.InstructionId,
            recordEvent.InstructionText, recordEvent.ReadbackText,
            recordEvent.ReadbackStatus, recordEvent.FromStation,
            recordEvent.ToStation, recordEvent.FromFrequencyMHz,
            recordEvent.ToFrequencyMHz, recordEvent.RadioUnit, recordEvent.Note,
            recordEvent.ActorRole, recordEvent.EventSource,
            recordEvent.CrewEventCode, recordEvent.EventText);
        return issues;
    }

    public static IReadOnlyList<FlightRecordValidationIssue> ValidateDraft(
        FlightRecordEventDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var issues = new List<FlightRecordValidationIssue>();
        ValidateCommon(
            issues,
            draft.FlightId, draft.Callsign, draft.Type, draft.Phase,
            draft.PreviousPhase, draft.AltitudeFeet, draft.IndicatedAirspeedKnots,
            draft.GroundSpeedKnots, draft.HeadingDegrees,
            draft.VerticalSpeedFeetPerMinute, draft.LatitudeDegrees,
            draft.LongitudeDegrees, draft.OriginAirportId,
            draft.DestinationAirportId, draft.RouteText, draft.NextWaypointId,
            draft.Station, draft.InstructionId, draft.InstructionText,
            draft.ReadbackText, draft.ReadbackStatus, draft.FromStation,
            draft.ToStation, draft.FromFrequencyMHz, draft.ToFrequencyMHz,
            draft.RadioUnit, draft.Note,
            draft.ActorRole, draft.EventSource, draft.CrewEventCode,
            draft.EventText);
        return issues;
    }

    private static void ValidateCommon(
        List<FlightRecordValidationIssue> issues,
        string? flightId, string? callsign, FlightRecordEventType type,
        FlightPhase phase, FlightPhase? previousPhase,
        double? altitudeFeet, double? indicatedAirspeedKnots,
        double? groundSpeedKnots, double? headingDegrees,
        double? verticalSpeedFeetPerMinute, double? latitudeDegrees,
        double? longitudeDegrees, string? originAirportId,
        string? destinationAirportId, string? routeText, string? nextWaypointId,
        AtcStation? station, string? instructionId, string? instructionText,
        string? readbackText, ReadbackStatus? readbackStatus,
        AtcStation? fromStation, AtcStation? toStation,
        decimal? fromFrequencyMHz, decimal? toFrequencyMHz,
        RadioUnit? radioUnit, string? note,
        FlightRecordActorRole? actorRole, FlightRecordEventSource? eventSource,
        string? crewEventCode, string? eventText)
    {
        if (string.IsNullOrWhiteSpace(flightId) || flightId.Trim().Length > 128
            || flightId.Any(char.IsControl))
            Add(issues, "FLIGHT_ID_INVALID", "flightId",
                "飞行 ID 不能为空、不能含控制字符且长度不能超过 128。");
        if (string.IsNullOrWhiteSpace(callsign) || callsign.Trim().Length > 32
            || callsign.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or ' ')))
            Add(issues, "CALLSIGN_INVALID", "callsign",
                "呼号不能为空，长度不能超过 32，且只能含字母、数字、空格或连字符。");
        if (!Enum.IsDefined(type))
            Add(issues, "EVENT_TYPE_INVALID", "type", "事件类型无效。");
        if (!Enum.IsDefined(phase))
            Add(issues, "PHASE_INVALID", "phase", "飞行阶段无效。");
        if (previousPhase is { } previous && !Enum.IsDefined(previous))
            Add(issues, "PHASE_INVALID", "previousPhase", "上一飞行阶段无效。");
        if (station is { } stationValue && !Enum.IsDefined(stationValue))
            Add(issues, "STATION_INVALID", "station", "管制席位无效。");
        if (fromStation is { } from && !Enum.IsDefined(from))
            Add(issues, "STATION_INVALID", "fromStation", "转频来源席位无效。");
        if (toStation is { } to && !Enum.IsDefined(to))
            Add(issues, "STATION_INVALID", "toStation", "转频目标席位无效。");
        if (readbackStatus is { } status && !Enum.IsDefined(status))
            Add(issues, "READBACK_STATUS_INVALID", "readbackStatus", "复诵状态无效。");
        if (radioUnit is { } unit && !Enum.IsDefined(unit))
            Add(issues, "RADIO_UNIT_INVALID", "radioUnit", "电台单元无效。");
        if (actorRole is { } role && !Enum.IsDefined(role))
            Add(issues, "ACTOR_ROLE_INVALID", "actorRole", "事件角色无效。");
        if (eventSource is { } source && !Enum.IsDefined(source))
            Add(issues, "EVENT_SOURCE_INVALID", "eventSource", "事件来源无效。");

        Range(issues, altitudeFeet, -2000, 60000, "altitudeFeet", "高度");
        Range(issues, indicatedAirspeedKnots, 0, 700, "indicatedAirspeedKnots", "指示空速");
        Range(issues, groundSpeedKnots, 0, 700, "groundSpeedKnots", "地速");
        if (headingDegrees is { } heading
            && (!double.IsFinite(heading) || heading < 0 || heading >= 360))
            Add(issues, "VALUE_OUT_OF_RANGE", "headingDegrees", "航向必须在 0 至 360 度之间（不含 360）。");
        Range(issues, verticalSpeedFeetPerMinute, -10000, 10000,
            "verticalSpeedFeetPerMinute", "垂直速度");
        Range(issues, latitudeDegrees, -90, 90, "latitudeDegrees", "纬度");
        Range(issues, longitudeDegrees, -180, 180, "longitudeDegrees", "经度");
        Frequency(issues, fromFrequencyMHz, "fromFrequencyMHz");
        Frequency(issues, toFrequencyMHz, "toFrequencyMHz");
        Text(issues, originAirportId, 64, "originAirportId");
        Text(issues, destinationAirportId, 64, "destinationAirportId");
        Text(issues, routeText, 512, "routeText");
        Text(issues, nextWaypointId, 64, "nextWaypointId");
        Text(issues, instructionId, 128, "instructionId");
        Text(issues, instructionText, 1024, "instructionText");
        Text(issues, readbackText, 1024, "readbackText");
        Text(issues, note, 512, "note");
        Text(issues, crewEventCode, 64, "crewEventCode");
        Text(issues, eventText, 1024, "eventText");

        switch (type)
        {
            case FlightRecordEventType.PhaseChanged when phase == FlightPhase.Unknown:
                Add(issues, "PHASE_REQUIRED", "phase", "阶段事件必须记录已观测到的新阶段。");
                break;
            case FlightRecordEventType.RouteObserved
                when string.IsNullOrWhiteSpace(originAirportId)
                    && string.IsNullOrWhiteSpace(destinationAirportId)
                    && string.IsNullOrWhiteSpace(routeText)
                    && string.IsNullOrWhiteSpace(nextWaypointId):
                Add(issues, "ROUTE_OBSERVATION_REQUIRED", "routeText",
                    "航线事件至少需要一项已观测的航线字段。");
                break;
            case FlightRecordEventType.ControllerEvent
                when (station is null or AtcStation.Unknown)
                    && string.IsNullOrWhiteSpace(instructionText):
                Add(issues, "CONTROLLER_OBSERVATION_REQUIRED", "station",
                    "管制事件至少需要已观测的席位或指令文本。");
                break;
            case FlightRecordEventType.ReadbackEvent
                when string.IsNullOrWhiteSpace(readbackText) && readbackStatus is null:
                Add(issues, "READBACK_OBSERVATION_REQUIRED", "readbackText",
                    "复诵事件至少需要已观测的复诵文本或复诵状态。");
                break;
            case FlightRecordEventType.FrequencyChanged
                when toFrequencyMHz is null
                    && (toStation is null or AtcStation.Unknown):
                Add(issues, "FREQUENCY_OBSERVATION_REQUIRED", "toFrequencyMHz",
                    "转频事件至少需要已观测的目标频率或目标席位。");
                break;
            case FlightRecordEventType.CopilotEvent:
                // R15.02: role/source must be explicit; missing crew fields
                // are rejected, never filled with inferred values.
                if (actorRole is not (FlightRecordActorRole.Copilot
                    or FlightRecordActorRole.PilotMonitoring))
                    Add(issues, "ACTOR_ROLE_REQUIRED", "actorRole",
                        "副驾驶事件必须记录副驾驶或监控飞行员角色。");
                if (eventSource is null or FlightRecordEventSource.Unknown)
                    Add(issues, "EVENT_SOURCE_REQUIRED", "eventSource",
                        "副驾驶事件必须记录事件来源。");
                if (string.IsNullOrWhiteSpace(crewEventCode)
                    && string.IsNullOrWhiteSpace(eventText))
                    Add(issues, "CREW_OBSERVATION_REQUIRED", "crewEventCode",
                        "副驾驶事件至少需要已观测的事件代码或文本。");
                break;
            case FlightRecordEventType.CabinEvent:
                if (actorRole is not FlightRecordActorRole.CabinCrew)
                    Add(issues, "ACTOR_ROLE_REQUIRED", "actorRole",
                        "客舱事件必须记录客舱机组角色。");
                if (eventSource is null or FlightRecordEventSource.Unknown)
                    Add(issues, "EVENT_SOURCE_REQUIRED", "eventSource",
                        "客舱事件必须记录事件来源。");
                if (string.IsNullOrWhiteSpace(crewEventCode)
                    && string.IsNullOrWhiteSpace(eventText))
                    Add(issues, "CREW_OBSERVATION_REQUIRED", "crewEventCode",
                        "客舱事件至少需要已观测的事件代码或文本。");
                break;
        }
    }

    private static void Add(
        List<FlightRecordValidationIssue> issues, string code, string path, string message) =>
        issues.Add(new FlightRecordValidationIssue(code, path, message));

    private static void Range(
        List<FlightRecordValidationIssue> issues, double? value,
        double minimum, double maximum, string path, string label)
    {
        if (value is { } number
            && (!double.IsFinite(number) || number < minimum || number > maximum))
        {
            Add(issues, "VALUE_OUT_OF_RANGE", path,
                $"{label}必须在 {minimum} 至 {maximum} 之间。");
        }
    }

    private static void Frequency(
        List<FlightRecordValidationIssue> issues, decimal? value, string path)
    {
        if (value is { } frequency && (frequency < 118.000m || frequency > 136.990m
            || frequency * 1000m != decimal.Truncate(frequency * 1000m)))
        {
            Add(issues, "FREQUENCY_INVALID", path,
                "频率必须位于 118.000–136.990 MHz 且最多三位小数。");
        }
    }

    private static void Text(
        List<FlightRecordValidationIssue> issues, string? value, int maxLength, string path)
    {
        if (value is not null && (value.Length > maxLength || value.Any(char.IsControl)))
            Add(issues, "TEXT_INVALID", path,
                $"文本长度不能超过 {maxLength} 且不能含控制字符。");
    }
}

/// <summary>JSON (one event per line) for flight-record persistence.</summary>
public static class FlightRecordJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static string Serialize(FlightRecordEvent recordEvent)
    {
        ArgumentNullException.ThrowIfNull(recordEvent);
        return JsonSerializer.Serialize(recordEvent, Options);
    }

    public static FlightRecordEvent Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<FlightRecordEvent>(json, Options)
            ?? throw new JsonException("航班记录 JSON 为空或无法解析。");
    }
}

/// <summary>
/// Per-flight isolated recorder with an injected UTC clock. Sequences are
/// monotonic per flight; when a store is attached the event is appended
/// first and only published in memory after the write succeeds, so a failed
/// write leaves no half record and does not consume the sequence.
/// </summary>
public sealed class FlightRecorder : IFlightRecorder
{
    private sealed class FlightState
    {
        public required string Callsign { get; init; }
        public List<FlightRecordEvent> Events { get; } = [];
        public long NextSequence { get; set; } = 1;
        public DateTimeOffset? LastTimestampUtc { get; set; }
    }

    private readonly object _gate = new();
    private readonly Dictionary<string, FlightState> _flights =
        new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> _utcClock;
    private readonly IFlightRecordStore? _store;

    public FlightRecorder(
        Func<DateTimeOffset>? utcClock = null,
        IFlightRecordStore? store = null)
    {
        _utcClock = utcClock ?? (() => DateTimeOffset.UtcNow);
        _store = store;
    }

    public IReadOnlyList<string> FlightIds
    {
        get
        {
            lock (_gate)
                return _flights.Keys.OrderBy(id => id, StringComparer.Ordinal).ToList();
        }
    }

    public FlightRecordEvent Record(FlightRecordEventDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var issues = FlightRecordEventValidator.ValidateDraft(draft);
        if (issues.Count > 0)
        {
            throw new ArgumentException(
                "航班记录事件校验失败：" +
                string.Join("；", issues.Select(issue => $"{issue.Code}({issue.Path})")),
                nameof(draft));
        }

        lock (_gate)
        {
            var flightId = draft.FlightId.Trim();
            var callsign = draft.Callsign.Trim();
            if (!_flights.TryGetValue(flightId, out var state))
            {
                state = new FlightState { Callsign = callsign };
                _flights.Add(flightId, state);
            }
            else if (!string.Equals(state.Callsign, callsign, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"飞行 {flightId} 已记录呼号 {state.Callsign}，不能改记为 {callsign}。",
                    nameof(draft));
            }

            var timestamp = _utcClock();
            if (timestamp.Offset != TimeSpan.Zero)
                throw new InvalidOperationException("注入时钟必须返回 UTC 时间。");
            if (state.LastTimestampUtc is { } last && timestamp < last)
            {
                throw new InvalidOperationException(
                    "注入时钟早于该飞行上一事件时间戳，拒绝记录以保持时间单调。");
            }

            var recordEvent = new FlightRecordEvent
            {
                SchemaVersion = FlightRecordEvent.CurrentSchemaVersion,
                FlightId = flightId,
                Callsign = callsign,
                Sequence = state.NextSequence,
                TimestampUtc = timestamp,
                Type = draft.Type,
                Phase = draft.Phase,
                AltitudeFeet = draft.AltitudeFeet,
                IndicatedAirspeedKnots = draft.IndicatedAirspeedKnots,
                GroundSpeedKnots = draft.GroundSpeedKnots,
                HeadingDegrees = draft.HeadingDegrees,
                VerticalSpeedFeetPerMinute = draft.VerticalSpeedFeetPerMinute,
                LatitudeDegrees = draft.LatitudeDegrees,
                LongitudeDegrees = draft.LongitudeDegrees,
                IsOnGround = draft.IsOnGround,
                PreviousPhase = draft.PreviousPhase,
                OriginAirportId = TrimOrNull(draft.OriginAirportId),
                DestinationAirportId = TrimOrNull(draft.DestinationAirportId),
                RouteText = TrimOrNull(draft.RouteText),
                NextWaypointId = TrimOrNull(draft.NextWaypointId),
                Station = draft.Station,
                InstructionId = TrimOrNull(draft.InstructionId),
                InstructionText = TrimOrNull(draft.InstructionText),
                ReadbackText = TrimOrNull(draft.ReadbackText),
                ReadbackStatus = draft.ReadbackStatus,
                FromStation = draft.FromStation,
                ToStation = draft.ToStation,
                FromFrequencyMHz = draft.FromFrequencyMHz,
                ToFrequencyMHz = draft.ToFrequencyMHz,
                RadioUnit = draft.RadioUnit,
                ActorRole = draft.ActorRole,
                EventSource = draft.EventSource,
                CrewEventCode = TrimOrNull(draft.CrewEventCode),
                EventText = TrimOrNull(draft.EventText),
                Note = TrimOrNull(draft.Note)
            };

            // Persist first: on failure the original error propagates, the
            // event is not published and the sequence is not consumed.
            _store?.Append(recordEvent);
            state.Events.Add(recordEvent);
            state.NextSequence++;
            state.LastTimestampUtc = timestamp;
            return recordEvent;
        }
    }

    public IReadOnlyList<FlightRecordEvent> Snapshot(string flightId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(flightId);
        lock (_gate)
        {
            return _flights.TryGetValue(flightId.Trim(), out var state)
                ? state.Events.ToList()
                : [];
        }
    }

    /// <summary>
    /// Creates a recorder seeded from recovered JSONL data. Gaps stay gaps;
    /// the next sequence continues after the highest recovered sequence.
    /// </summary>
    public static FlightRecorder Restore(
        FlightRecordRecoveryResult recovery,
        Func<DateTimeOffset>? utcClock = null,
        IFlightRecordStore? store = null)
    {
        ArgumentNullException.ThrowIfNull(recovery);
        var recorder = new FlightRecorder(utcClock, store);
        foreach (var flight in recovery.Flights.Values)
        {
            var state = new FlightState { Callsign = flight.Callsign };
            state.Events.AddRange(flight.Events);
            state.NextSequence = flight.NextSequence;
            state.LastTimestampUtc = flight.Events.Count == 0
                ? null
                : flight.Events.Max(recordEvent => recordEvent.TimestampUtc);
            recorder._flights[flight.FlightId] = state;
        }
        return recorder;
    }

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>Local append-only JSONL store: one event per line, flushed.</summary>
public sealed class JsonlFlightRecordStore : IFlightRecordStore
{
    public JsonlFlightRecordStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("航班记录文件路径不能为空。", nameof(filePath));
        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public void Append(FlightRecordEvent recordEvent)
    {
        ArgumentNullException.ThrowIfNull(recordEvent);
        var issues = FlightRecordEventValidator.Validate(recordEvent);
        if (issues.Count > 0)
        {
            throw new ArgumentException(
                "拒绝写入校验失败的航班记录事件：" +
                string.Join("；", issues.Select(issue => issue.Code)),
                nameof(recordEvent));
        }

        var directory = Path.GetDirectoryName(FilePath)
            ?? throw new InvalidOperationException("航班记录文件缺少目录。");
        Directory.CreateDirectory(directory);
        var line = FlightRecordJson.Serialize(recordEvent) + "\n";
        using var stream = new FileStream(
            FilePath, FileMode.Append, FileAccess.Write, FileShare.Read);
        var bytes = Encoding.UTF8.GetBytes(line);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush(flushToDisk: true);
    }
}

/// <summary>
/// Reloads a JSONL flight-record file. Duplicates are de-duplicated by
/// flight + sequence (first wins), sequence gaps are reported explicitly,
/// and malformed or invalid lines are reported and skipped — missing or
/// damaged events are never fabricated.
/// </summary>
public static class FlightRecordRecovery
{
    public static FlightRecordRecoveryResult Load(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("航班记录文件路径不能为空。", nameof(filePath));
        if (!File.Exists(filePath))
            return new FlightRecordRecoveryResult();

        var issues = new List<FlightRecordRecoveryIssue>();
        var byFlight = new Dictionary<string, Dictionary<long, FlightRecordEvent>>(
            StringComparer.Ordinal);
        var callsigns = new Dictionary<string, string>(StringComparer.Ordinal);
        var duplicates = new Dictionary<string, int>(StringComparer.Ordinal);

        var lines = File.ReadAllLines(filePath, Encoding.UTF8);
        for (var index = 0; index < lines.Length; index++)
        {
            var lineNumber = index + 1;
            if (string.IsNullOrWhiteSpace(lines[index]))
                continue;

            FlightRecordEvent recordEvent;
            try
            {
                recordEvent = FlightRecordJson.Deserialize(lines[index]);
            }
            catch (Exception error) when (error is JsonException or ArgumentException)
            {
                issues.Add(new FlightRecordRecoveryIssue(
                    lineNumber, "MALFORMED_JSON", "该行不是有效的航班记录 JSON，已跳过。"));
                continue;
            }

            var validation = FlightRecordEventValidator.Validate(recordEvent);
            if (validation.Count > 0)
            {
                issues.Add(new FlightRecordRecoveryIssue(
                    lineNumber, "INVALID_EVENT",
                    "该行事件校验失败，已跳过：" +
                    string.Join("；", validation.Select(issue => issue.Code))));
                continue;
            }

            if (callsigns.TryGetValue(recordEvent.FlightId, out var knownCallsign)
                && !string.Equals(knownCallsign, recordEvent.Callsign, StringComparison.Ordinal))
            {
                issues.Add(new FlightRecordRecoveryIssue(
                    lineNumber, "CALLSIGN_MISMATCH",
                    $"飞行 {recordEvent.FlightId} 呼号与已恢复记录不一致，已跳过该行。"));
                continue;
            }
            callsigns[recordEvent.FlightId] = recordEvent.Callsign;

            if (!byFlight.TryGetValue(recordEvent.FlightId, out var events))
            {
                events = new Dictionary<long, FlightRecordEvent>();
                byFlight.Add(recordEvent.FlightId, events);
            }
            if (!events.TryAdd(recordEvent.Sequence, recordEvent))
            {
                duplicates[recordEvent.FlightId] =
                    duplicates.GetValueOrDefault(recordEvent.FlightId) + 1;
                issues.Add(new FlightRecordRecoveryIssue(
                    lineNumber, "DUPLICATE_SEQUENCE",
                    $"飞行 {recordEvent.FlightId} 序号 {recordEvent.Sequence} 重复，保留首次记录。"));
            }
        }

        var flights = new Dictionary<string, RecoveredFlightRecord>(StringComparer.Ordinal);
        foreach (var (flightId, eventsBySequence) in byFlight)
        {
            var events = eventsBySequence.Values
                .OrderBy(recordEvent => recordEvent.Sequence)
                .ToList();
            var gaps = new List<FlightRecordSequenceGap>();
            long expected = 1;
            foreach (var recordEvent in events)
            {
                if (recordEvent.Sequence > expected)
                    gaps.Add(new FlightRecordSequenceGap(expected, recordEvent.Sequence - 1));
                expected = recordEvent.Sequence + 1;
            }
            flights[flightId] = new RecoveredFlightRecord
            {
                FlightId = flightId,
                Callsign = callsigns[flightId],
                Events = events,
                Gaps = gaps,
                DuplicateCount = duplicates.GetValueOrDefault(flightId)
            };
        }

        return new FlightRecordRecoveryResult { Flights = flights, Issues = issues };
    }
}
