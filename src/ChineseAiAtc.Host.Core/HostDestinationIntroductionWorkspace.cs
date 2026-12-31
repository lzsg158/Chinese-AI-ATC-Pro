using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host coordinator for destination introductions. It owns one service per aircraft
/// session and re-synchronizes automatically after phase or flight-plan changes.
/// The shared audio manager remains the only place that starts or cancels audio.
/// </summary>
public sealed class HostDestinationIntroductionWorkspace : IDisposable
{
    private readonly HostSessionWorkspace _sessions;
    private readonly Dictionary<string, ServiceEntry> _entries = new(StringComparer.Ordinal);
    private readonly object _entryGate = new();
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<string?, string?>? _destinationAirportRecordResolver;
    private readonly HostLivePlanAirportIdentity? _liveAirportIdentity;
    private bool _disposed;

    public HostDestinationIntroductionWorkspace(
        HostSessionWorkspace sessions,
        GlobalAudioManager? audio = null,
        DestinationIntroductionLibrary? library = null,
        Func<DateTimeOffset>? clock = null,
        Func<string?, string?>? destinationAirportRecordResolver = null,
        HostLivePlanAirportIdentity? liveAirportIdentity = null)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        Audio = audio ?? new GlobalAudioManager();
        Library = library ?? HostDestinationIntroductionDefaults.LoadLibrary();
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _destinationAirportRecordResolver = destinationAirportRecordResolver;
        _liveAirportIdentity = liveAirportIdentity;
        _sessions.FlightPhaseChanged += OnFlightPhaseChanged;
        _sessions.FlightPlanChanged += OnFlightPlanChanged;
    }

    public GlobalAudioManager Audio { get; }

    public DestinationIntroductionLibrary Library { get; }

    public string? LastError { get; private set; }

    /// <summary>
    /// Re-reads the session and synchronizes the per-aircraft introduction service.
    /// </summary>
    public DestinationIntroductionResult? Sync(string aircraftKey)
    {
        if (_disposed || string.IsNullOrWhiteSpace(aircraftKey))
            return null;
        try
        {
            var summary = _sessions.GetSummary(aircraftKey.Trim());
            if (summary is null)
                return null;
            var service = ServiceFor(summary);
            var result = SyncDestination(service, summary);
            LastError = null;
            return result;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            return null;
        }
    }

    public HostDestinationIntroductionSnapshot GetSnapshot(string aircraftKey)
    {
        var key = aircraftKey?.Trim() ?? string.Empty;
        if (_disposed || key.Length == 0)
        {
            return new HostDestinationIntroductionSnapshot
            {
                AircraftKey = key,
                Introduction = new DestinationIntroductionSnapshot(),
                ErrorMessage = "工作区已释放或航空器标识为空。"
            };
        }

        var summary = _sessions.GetSummary(key);
        if (summary is null)
        {
            return new HostDestinationIntroductionSnapshot
            {
                AircraftKey = key,
                Introduction = new DestinationIntroductionSnapshot(),
                ErrorMessage = "未找到航空器会话。"
            };
        }

        try
        {
            var service = ServiceFor(summary);
            SyncDestination(service, summary);
            LastError = null;
            return new HostDestinationIntroductionSnapshot
            {
                AircraftKey = key,
                SessionId = summary.SessionId,
                Introduction = service.Snapshot(),
                ErrorMessage = LastError
            };
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            return new HostDestinationIntroductionSnapshot
            {
                AircraftKey = key,
                SessionId = summary.SessionId,
                Introduction = new DestinationIntroductionSnapshot(),
                ErrorMessage = LastError
            };
        }
    }

    /// <summary>
    /// Starts the next pending global audio item (it can be another role's item too).
    /// </summary>
    public AudioPlaybackResult? TryStartNextAudio(string aircraftKey)
    {
        if (_disposed)
            return null;
        Sync(aircraftKey);
        return Audio.TryStartNext(_clock());
    }

    /// <summary>
    /// Simulates completion of the current destination playback in the offline model.
    /// </summary>
    public AudioPlaybackResult? CompleteCurrentAudio(string aircraftKey)
    {
        if (_disposed)
            return null;
        var snapshot = GetSnapshot(aircraftKey).Introduction;
        if (snapshot.ActiveRequestId is null)
            return null;
        var playback = Audio.ActivePlaybacks.FirstOrDefault(
            p => string.Equals(p.Request.RequestId, snapshot.ActiveRequestId, StringComparison.Ordinal));
        return playback is null ? null : Audio.CompletePlayback(playback.PlaybackId, _clock());
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _sessions.FlightPhaseChanged -= OnFlightPhaseChanged;
        _sessions.FlightPlanChanged -= OnFlightPlanChanged;
        lock (_entryGate)
        {
            foreach (var entry in _entries.Values)
                entry.Service.Dispose();
            _entries.Clear();
        }
    }

    private DestinationIntroductionResult SyncDestination(DestinationIntroductionService service, AtcSessionSummary summary)
    {
        var recordId = ResolveDestination(summary);
        var icao = _liveAirportIdentity is null || recordId is not null ? summary.ActiveFlightPlanDestination : null;
        return service.Sync(summary.CurrentFlightPhase, icao, _sessions.PhraseologyLanguage, recordId);
    }

    private string? ResolveDestination(AtcSessionSummary summary)
    {
        if (_liveAirportIdentity is null)
            return _destinationAirportRecordResolver?.Invoke(summary.ActiveFlightPlanDestination);
        return _sessions.GetActiveFlightPlan(summary.AircraftKey) is { } plan
            ? _liveAirportIdentity.Get(summary.SessionId, plan)?.Destination.RecordId : null;
    }

    private void OnFlightPhaseChanged(string aircraftKey, FlightPhase phase) => SyncSafely(aircraftKey);

    private void OnFlightPlanChanged(string aircraftKey, string? destinationIcao) => SyncSafely(aircraftKey);

    private void SyncSafely(string aircraftKey)
    {
        if (_disposed)
            return;
        try
        {
            var summary = _sessions.GetSummary(aircraftKey);
            if (summary is null)
                return;
            var service = ServiceFor(summary);
            SyncDestination(service, summary);
            LastError = null;
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
        }
    }

    private DestinationIntroductionService ServiceFor(AtcSessionSummary summary)
    {
        var key = summary.AircraftKey;
        lock (_entryGate)
        {
            if (_entries.TryGetValue(key, out var existing))
            {
                if (string.Equals(existing.SessionId, summary.SessionId, StringComparison.Ordinal))
                    return existing.Service;
                existing.Service.Dispose();
                _entries.Remove(key);
            }

            var service = new DestinationIntroductionService(Audio, Library);
            _entries[key] = new ServiceEntry(summary.SessionId, service);
            return service;
        }
    }

    private sealed record ServiceEntry(string SessionId, DestinationIntroductionService Service);
}

public sealed record HostDestinationIntroductionSnapshot
{
    public string AircraftKey { get; init; } = string.Empty;
    public string SessionId { get; init; } = string.Empty;
    public DestinationIntroductionSnapshot Introduction { get; init; } = new();
    public string? ErrorMessage { get; init; }
}
