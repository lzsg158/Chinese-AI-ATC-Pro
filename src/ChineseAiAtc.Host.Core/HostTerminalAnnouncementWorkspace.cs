using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public sealed record HostTerminalAnnouncementQueueResult
{
    public required TerminalAnnouncementBuildResult Build { get; init; }
    public bool IsQueued { get; init; }
    public string RequestId { get; init; } = string.Empty;
    public AudioQueueEnqueueStatus? EnqueueStatus { get; init; }
    public string Message { get; init; } = string.Empty;
}

/// <summary>
/// 2-10 host workspace for project-authored terminal/boarding announcements.
/// Airports come only from the project catalog keyed by airportRecordId; flight
/// details are operator-entered and never auto-filled. Queuing only puts text
/// into GlobalAudioManager, so real TTS, audio devices and PA hardware remain
/// computer-verification work.
/// </summary>
public sealed class HostTerminalAnnouncementWorkspace
{
    public const string AirportCatalogFileName = "airport-catalog.json";
    public static readonly TimeSpan PendingExpiry = TimeSpan.FromMinutes(5);

    private readonly GlobalAudioManager _audio;
    private readonly TerminalAnnouncementService _service = new();
    private readonly Func<DateTimeOffset> _clock;
    private readonly List<AirportCatalogRecord> _airports = [];
    private long _sequence;

    public HostTerminalAnnouncementWorkspace(
        GlobalAudioManager? audio = null,
        string? dataDirectory = null,
        Func<DateTimeOffset>? clock = null)
    {
        _audio = audio ?? new GlobalAudioManager();
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        LoadCatalog(dataDirectory);
    }

    public GlobalAudioManager Audio => _audio;

    public IReadOnlyList<AirportCatalogRecord> Airports => _airports;

    public string? CatalogError { get; private set; }

    public TerminalAnnouncementBuildResult Build(
        string? airportRecordId,
        TerminalAnnouncementScenario scenario,
        string? airlineName = null,
        string? flightNumber = null,
        string? otherCity = null,
        string? otherAirportName = null,
        string? gate = null)
    {
        var airport = FindAirport(airportRecordId);
        if (airport is null)
        {
            return new TerminalAnnouncementBuildResult
            {
                IsAccepted = false,
                Issues = ["TERMINAL_AIRPORT_NOT_FOUND"],
                Message = "未在项目机场目录中找到该机场记录，无法生成候机楼广播。"
            };
        }

        return _service.Build(new TerminalAnnouncementRequest
        {
            AirportRecordId = airport.Id,
            AirportName = airport.AirportName,
            Scenario = scenario,
            AirlineName = airlineName,
            FlightNumber = flightNumber,
            OtherCity = otherCity,
            OtherAirportName = otherAirportName,
            Gate = gate
        });
    }

    public HostTerminalAnnouncementQueueResult Queue(
        string? airportRecordId,
        TerminalAnnouncementScenario scenario,
        string? airlineName = null,
        string? flightNumber = null,
        string? otherCity = null,
        string? otherAirportName = null,
        string? gate = null)
    {
        var build = Build(airportRecordId, scenario, airlineName, flightNumber,
            otherCity, otherAirportName, gate);
        if (!build.IsAccepted)
            return new HostTerminalAnnouncementQueueResult
            {
                Build = build,
                Message = build.Message
            };

        var now = _clock();
        var sequence = Interlocked.Increment(ref _sequence);
        var requestId = $"terminal-{sequence:D6}";
        var enqueue = _audio.Enqueue(new AudioRequest
        {
            RequestId = requestId,
            Role = AudioRole.TerminalAnnouncement,
            Text = build.Text,
            Language = AtcPhraseologyLanguage.Chinese,
            Priority = AudioPriority.Routine,
            InterruptionPolicy = AudioInterruptionPolicy.Cancel,
            ExpiresAtUtc = now.Add(PendingExpiry).ToUniversalTime()
        });
        return new HostTerminalAnnouncementQueueResult
        {
            Build = build,
            IsQueued = enqueue.IsEnqueued,
            RequestId = enqueue.RequestId,
            EnqueueStatus = enqueue.Status,
            Message = enqueue.IsEnqueued
                ? "候机楼广播已进入共享音频队列；真实TTS/音频播放仍需电脑验证。"
                : enqueue.Message
        };
    }

    public bool Cancel(string? requestId) =>
        !string.IsNullOrWhiteSpace(requestId) && _audio.RemovePending(requestId.Trim());

    private void LoadCatalog(string? dataDirectory)
    {
        var directory = string.IsNullOrWhiteSpace(dataDirectory)
            ? Path.Combine(AppContext.BaseDirectory, "data")
            : dataDirectory;
        try
        {
            var path = Path.Combine(directory, AirportCatalogFileName);
            var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(path));
            _airports.AddRange(catalog.AirportRecords
                .Where(record => !string.IsNullOrWhiteSpace(record.Id)
                    && !string.IsNullOrWhiteSpace(record.AirportName))
                .OrderBy(record => record.Id, StringComparer.Ordinal));
            CatalogError = null;
        }
        catch (Exception ex)
        {
            CatalogError = ex.Message;
        }
    }

    private AirportCatalogRecord? FindAirport(string? airportRecordId)
    {
        var id = airportRecordId?.Trim();
        if (string.IsNullOrEmpty(id))
            return null;
        return _airports.FirstOrDefault(record =>
            string.Equals(record.Id, id, StringComparison.Ordinal));
    }
}
