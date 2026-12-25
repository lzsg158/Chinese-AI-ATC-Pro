using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// User-controlled switches for the Host's crew-event recording. These switches
/// only affect copilot/cabin events; other recorded event types are not altered.
/// </summary>
public sealed record HostCrewEventSettings
{
    public bool RecordCopilotChecklistEvents { get; init; } = true;
    public bool RecordCabinAnnouncementEvents { get; init; } = true;
}

/// <summary>Local persistence for the two crew-event recording switches.</summary>
public sealed class HostCrewEventSettingsStore
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FileName = "crew-event-settings.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public HostCrewEventSettingsStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("机组事件记录设置路径不能为空。", nameof(filePath));

        FilePath = Path.GetFullPath(filePath);
    }

    public string FilePath { get; }

    public static string DefaultFilePath
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("无法确定当前用户的本地应用数据目录。");

            return Path.Combine(root, ApplicationDirectoryName, FileName);
        }
    }

    public HostCrewEventSettings Load()
    {
        if (!File.Exists(FilePath))
            return new HostCrewEventSettings();

        var json = File.ReadAllText(FilePath);
        return JsonSerializer.Deserialize<HostCrewEventSettings>(json, SerializerOptions)
            ?? new HostCrewEventSettings();
    }

    public void Save(HostCrewEventSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var directory = Path.GetDirectoryName(FilePath)
            ?? throw new InvalidOperationException("机组事件记录设置路径缺少目录。");
        Directory.CreateDirectory(directory);
        var temporaryPath = FilePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, SerializerOptions));
        File.Move(temporaryPath, FilePath, overwrite: true);
    }
}

/// <summary>
/// Host-side owner of one active crew-event recording. It writes only while the
/// operator has started a flight recording; an event whose flight ID does not
/// match the active recording is ignored rather than assigned to another flight.
/// The recorder never synthesizes phase, audio or simulator observations.
/// </summary>
public sealed class HostCrewEventRecorder
{
    private readonly Func<string, IFlightRecordStore> _storeFactory;
    private readonly Func<DateTimeOffset> _utcClock;
    private readonly object _gate = new();
    private FlightRecorder? _recorder;
    private string _flightId = string.Empty;
    private string _callsign = string.Empty;

    public HostCrewEventRecorder(
        string directoryPath,
        HostCrewEventSettings? settings = null,
        Func<DateTimeOffset>? utcClock = null,
        Func<string, IFlightRecordStore>? storeFactory = null)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
            throw new ArgumentException("航班记录目录不能为空。", nameof(directoryPath));

        DirectoryPath = Path.GetFullPath(directoryPath);
        Settings = settings ?? new HostCrewEventSettings();
        _utcClock = utcClock ?? (() => DateTimeOffset.UtcNow);
        _storeFactory = storeFactory ?? (flightId =>
            new JsonlFlightRecordStore(Path.Combine(DirectoryPath, SafeFileName(flightId) + ".jsonl")));
    }

    public string DirectoryPath { get; }

    public HostCrewEventSettings Settings { get; private set; }

    public string? LastError { get; private set; }

    public bool IsRecording
    {
        get
        {
            lock (_gate)
                return _recorder is not null;
        }
    }

    public string? ActiveFlightId
    {
        get
        {
            lock (_gate)
                return _recorder is null ? null : _flightId;
        }
    }

    public string? ActiveCallsign
    {
        get
        {
            lock (_gate)
                return _recorder is null ? null : _callsign;
        }
    }

    public IReadOnlyList<FlightRecordEvent> Snapshot()
    {
        lock (_gate)
            return _recorder is null ? [] : _recorder.Snapshot(_flightId);
    }

    public bool IsRecordingFlight(string? flightId) =>
        !string.IsNullOrWhiteSpace(flightId)
        && string.Equals(ActiveFlightId, flightId.Trim(), StringComparison.Ordinal);

    public void UpdateSettings(HostCrewEventSettings settings) =>
        Settings = settings ?? throw new ArgumentNullException(nameof(settings));

    public void Begin(string flightId, string callsign)
    {
        if (string.IsNullOrWhiteSpace(flightId) || flightId.Trim().Length > 128
            || flightId.Any(char.IsControl))
            throw new ArgumentException("飞行 ID 不能为空、不能含控制字符且长度不能超过 128。", nameof(flightId));
        if (string.IsNullOrWhiteSpace(callsign) || callsign.Trim().Length > 32
            || callsign.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or ' ')))
            throw new ArgumentException("呼号不能为空、长度不能超过 32，且只能含字母、数字、空格或连字符。", nameof(callsign));

        var normalizedFlightId = flightId.Trim();
        var normalizedCallsign = callsign.Trim();
        lock (_gate)
        {
            if (_recorder is not null)
                throw new InvalidOperationException("正在记录另一飞行；请先停止当前记录。");
            var recorder = new FlightRecorder(_utcClock, _storeFactory(normalizedFlightId));
            _flightId = normalizedFlightId;
            _callsign = normalizedCallsign;
            _recorder = recorder;
        }
    }

    public void End()
    {
        lock (_gate)
        {
            _recorder = null;
            _flightId = string.Empty;
            _callsign = string.Empty;
        }
    }

    public FlightRecordEvent? RecordCopilotChecklist(
        string flightId,
        FlightPhase phase,
        string itemId,
        string? eventText)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return null;

        lock (_gate)
        {
            if (!Settings.RecordCopilotChecklistEvents
                || _recorder is null
                || !string.Equals(_flightId, flightId?.Trim(), StringComparison.Ordinal))
                return null;

            try
            {
                return _recorder.RecordCopilotEvent(
                    _flightId,
                    _callsign,
                    phase,
                    FlightRecordEventSource.Checklist,
                    itemId.Trim(),
                    eventText,
                    FlightRecordActorRole.Copilot);
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException
                or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                LastError = error.Message;
                return null;
            }
        }
    }

    public FlightRecordEvent? RecordCabinAnnouncement(
        string flightId,
        FlightPhase phase,
        CabinAnnouncementKind kind,
        CabinAnnouncementLanguage language,
        string? broadcastId)
    {
        lock (_gate)
        {
            if (!Settings.RecordCabinAnnouncementEvents
                || _recorder is null
                || !string.Equals(_flightId, flightId?.Trim(), StringComparison.Ordinal))
                return null;

            try
            {
                return _recorder.RecordCabinEvent(
                    _flightId,
                    _callsign,
                    phase,
                    FlightRecordEventSource.Announcement,
                    "CABIN_" + kind.ToString().ToUpperInvariant(),
                    $"客舱广播 {kind} / {language}" +
                    (string.IsNullOrWhiteSpace(broadcastId) ? string.Empty : $"（{broadcastId}）"));
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException
                or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                LastError = error.Message;
                return null;
            }
        }
    }

    private static string SafeFileName(string flightId)
    {
        var safe = new string(flightId.Trim().Select(character =>
            char.IsLetterOrDigit(character) || character is '-' or '_' or '.'
                ? character
                : '_').ToArray());
        if (string.IsNullOrWhiteSpace(safe))
            safe = "flight";
        return safe.Length <= 80 ? safe : safe[..80];
    }
}
