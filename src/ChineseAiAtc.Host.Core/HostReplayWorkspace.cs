using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// One summary row for a selectable local flight. Only stored events are used;
/// no missing fields are filled from defaults.
/// </summary>
public sealed record HostReplayFlightSummary
{
    public string FlightId { get; init; } = string.Empty;
    public string Callsign { get; init; } = string.Empty;
    public int EventCount { get; init; }
    public DateTimeOffset StartUtc { get; init; }
    public DateTimeOffset EndUtc { get; init; }
}

/// <summary>Result of loading one flight for read-only replay.</summary>
public sealed record HostReplayLoadResult
{
    public bool Found { get; init; }
    public string? Error { get; init; }
    public FlightPlaybackTimeline? Timeline { get; init; }
    public FlightPlaybackPlayer? Player { get; init; }
    public IReadOnlyList<FlightRecordFileIssue> Issues { get; init; } = [];
}

/// <summary>
/// Host-facing read-only replay over local flight-record archives
/// (MOD-33 / R15.03-R15.04). It never writes, deletes or modifies records and
/// never sends ATC, frequency, COM, MSFS or autopilot commands.
/// </summary>
public sealed class HostReplayWorkspace
{
    private readonly HostFlightRecordWorkspace _records;
    private FlightPlaybackTimeline? _timeline;
    private FlightPlaybackPlayer? _player;

    public HostReplayWorkspace(HostFlightRecordWorkspace records)
    {
        ArgumentNullException.ThrowIfNull(records);
        _records = records;
    }

    public string DirectoryPath => _records.DirectoryPath;

    public bool HasLoadedFlight => _player is not null && _timeline is not null;

    public FlightPlaybackTimeline? Timeline => _timeline;

    public IReadOnlyList<HostReplayFlightSummary> ListFlights()
    {
        var result = _records.Archive.Search(new FlightRecordQuery());
        return result.Events
            .Where(recordEvent => !string.IsNullOrWhiteSpace(recordEvent.FlightId))
            .GroupBy(recordEvent => recordEvent.FlightId, StringComparer.Ordinal)
            .Select(group => new HostReplayFlightSummary
            {
                FlightId = group.Key,
                Callsign = group.FirstOrDefault(recordEvent =>
                    !string.IsNullOrWhiteSpace(recordEvent.Callsign))?.Callsign ?? string.Empty,
                EventCount = group.Count(),
                StartUtc = group.Min(recordEvent => recordEvent.TimestampUtc),
                EndUtc = group.Max(recordEvent => recordEvent.TimestampUtc)
            })
            .OrderByDescending(summary => summary.StartUtc)
            .ThenBy(summary => summary.FlightId, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Loads one flight and builds a fresh player. Any previous player is
    /// cleared first, even when the requested flight cannot be replayed.
    /// </summary>
    public HostReplayLoadResult LoadFlight(string flightId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(flightId);
        var id = flightId.Trim();
        _timeline = null;
        _player = null;

        var search = _records.Archive.Search(new FlightRecordQuery { FlightId = id });
        var events = search.Events
            .Where(recordEvent => string.Equals(recordEvent.FlightId, id, StringComparison.Ordinal))
            .ToList();
        if (events.Count == 0)
        {
            return new HostReplayLoadResult
            {
                Found = false,
                Error = "未找到该航班的可回放记录。",
                Issues = search.Issues
            };
        }

        try
        {
            var timeline = new FlightPlaybackTimeline(events);
            var player = new FlightPlaybackPlayer(timeline);
            _timeline = timeline;
            _player = player;
            return new HostReplayLoadResult
            {
                Found = true,
                Timeline = timeline,
                Player = player,
                Issues = search.Issues
            };
        }
        catch (ArgumentException ex)
        {
            return new HostReplayLoadResult
            {
                Found = true,
                Error = "该航班记录无法回放：" + ex.Message,
                Issues = search.Issues
            };
        }
    }

    public void Play() => RequirePlayer().Play();

    public void Pause() => RequirePlayer().Pause();

    public void Seek(DateTimeOffset positionUtc) => RequirePlayer().Seek(positionUtc);

    public void SeekToStart() => RequirePlayer().SeekToStart();

    public void SeekToEnd() => RequirePlayer().SeekToEnd();

    public void SetSpeed(double speed) => RequirePlayer().SetSpeed(speed);

    public void Advance(TimeSpan realElapsed) => RequirePlayer().Advance(realElapsed);

    public FlightPlaybackFrame Snapshot() => RequirePlayer().Snapshot();

    private FlightPlaybackPlayer RequirePlayer()
    {
        if (_player is null || _timeline is null)
            throw new InvalidOperationException("尚未加载可回放的航班。");
        return _player;
    }
}
