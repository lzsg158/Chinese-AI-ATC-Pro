using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public sealed record HostCabinAnnouncementSnapshot
{
    public string AircraftKey { get; init; } = string.Empty;
    public bool AutoPhaseEnabled { get; init; } = true;
    public FlightPhase CurrentPhase { get; init; } = FlightPhase.Unknown;
    public bool CurrentPhaseAnnounced { get; init; }
    public CabinAnnouncementSnapshot Run { get; init; } = new();
    public CabinAnnouncementStartResult? LastStart { get; init; }
    public CabinAnnouncementControlResult? LastControl { get; init; }
}

/// <summary>
/// Host-side owner of per-aircraft cabin announcement runs. It follows accepted flight
/// phases and shares the application's Global Audio Manager with the other audio roles.
/// The offline console can also drive the audio manager's start/complete steps to verify
/// segmentation without real speech synthesis.
/// </summary>
public sealed class HostCabinAnnouncementWorkspace : IDisposable
{
    private readonly HostSessionWorkspace _sessions;
    private readonly Dictionary<string, CabinAnnouncementService> _services = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> _clock;
    private bool _autoPhaseEnabled = true;
    private bool _disposed;

    public HostCabinAnnouncementWorkspace(
        HostSessionWorkspace sessions,
        GlobalAudioManager? audio = null,
        Func<DateTimeOffset>? clock = null)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        Audio = audio ?? new GlobalAudioManager();
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _sessions.FlightPhaseChanged += OnFlightPhaseChanged;
    }

    /// <summary>
    /// Raised after a cabin announcement broadcast has been accepted and queued.
    /// Repeat controls do not raise this event; a new automatic or manual broadcast does.
    /// </summary>
    public event Action<string, CabinAnnouncementStartResult>? AnnouncementStarted;

    public GlobalAudioManager Audio { get; }

    public bool AutoPhaseEnabled => _autoPhaseEnabled;

    public string? LastError { get; private set; }

    public void SetAutoPhaseEnabled(bool enabled)
    {
        _autoPhaseEnabled = enabled;
        foreach (var service in _services.Values)
        {
            service.AutoPhaseEnabled = enabled;
        }
    }

    public CabinAnnouncementStartResult NotifyPhase(
        string aircraftKey,
        FlightPhase phase,
        CabinAnnouncementLanguage language = CabinAnnouncementLanguage.Both)
    {
        var key = NormalizeKey(aircraftKey);
        return Announce(key, ServiceFor(key).NotifyPhase(phase, language));
    }

    public CabinAnnouncementStartResult StartManual(
        string aircraftKey,
        CabinAnnouncementKind kind,
        CabinAnnouncementLanguage language = CabinAnnouncementLanguage.Both)
    {
        var key = NormalizeKey(aircraftKey);
        return Announce(key, ServiceFor(key).StartManual(kind, language));
    }

    public CabinAnnouncementControlResult Pause(string aircraftKey) => ServiceFor(aircraftKey).Pause();

    public CabinAnnouncementControlResult Resume(string aircraftKey) => ServiceFor(aircraftKey).Resume();

    public CabinAnnouncementControlResult Stop(string aircraftKey) => ServiceFor(aircraftKey).Stop();

    public CabinAnnouncementControlResult Repeat(string aircraftKey) => ServiceFor(aircraftKey).Repeat();

    public CabinAnnouncementControlResult Interrupt(string aircraftKey) => ServiceFor(aircraftKey).Interrupt();

    public CabinAnnouncementControlResult ResumeInterrupted(string aircraftKey) =>
        ServiceFor(aircraftKey).ResumeInterrupted();

    public void Refresh(string aircraftKey) => ServiceFor(aircraftKey).Refresh();

    /// <summary>Reconcile existing segmented runs after actual shared device callbacks.</summary>
    public void RefreshAll()
    {
        if (_disposed) return;
        foreach (var service in _services.Values) service.Refresh();
    }

    public HostCabinAnnouncementSnapshot GetSnapshot(string aircraftKey)
    {
        var key = NormalizeKey(aircraftKey);
        var summary = _sessions.GetSummary(key);
        var service = ServiceFor(key);
        return new HostCabinAnnouncementSnapshot
        {
            AircraftKey = key,
            AutoPhaseEnabled = _autoPhaseEnabled,
            CurrentPhase = service.CurrentPhase == FlightPhase.Unknown && summary is not null
                ? summary.CurrentFlightPhase
                : service.CurrentPhase,
            CurrentPhaseAnnounced = service.CurrentPhaseAnnounced,
            Run = service.Snapshot(),
            LastStart = service.LastStart,
            LastControl = service.LastControl
        };
    }

    /// <summary>
    /// Starts the next pending item on the shared default audio channel and then
    /// refreshes the cabin run. The request may belong to another role in the same queue.
    /// </summary>
    public AudioPlaybackResult TryStartNextSegment(string aircraftKey)
    {
        var result = Audio.TryStartNext(_clock());
        ServiceFor(aircraftKey).Refresh();
        return result;
    }

    /// <summary>
    /// Completes the active cabin segment for this aircraft, simulating the final audio
    /// callback. Returns null when the current segment is not actively playing.
    /// </summary>
    public AudioPlaybackResult? CompleteCurrentSegment(string aircraftKey)
    {
        var service = ServiceFor(aircraftKey);
        var run = service.Snapshot();
        if (string.IsNullOrWhiteSpace(run.CurrentRequestId))
        {
            return null;
        }

        var active = Audio.ActivePlaybacks
            .FirstOrDefault(playback => string.Equals(
                playback.Request.RequestId,
                run.CurrentRequestId,
                StringComparison.Ordinal));
        if (active is null)
        {
            return null;
        }

        var result = Audio.CompletePlayback(active.PlaybackId, _clock());
        service.Refresh();
        return result;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _sessions.FlightPhaseChanged -= OnFlightPhaseChanged;
    }

    private void OnFlightPhaseChanged(string aircraftKey, FlightPhase phase)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            var service = ServiceFor(aircraftKey);
            service.AutoPhaseEnabled = _autoPhaseEnabled;
            Announce(aircraftKey, service.NotifyPhase(phase));
        }
        catch (Exception error)
        {
            LastError = error.Message;
        }
    }

    private CabinAnnouncementStartResult Announce(
        string aircraftKey,
        CabinAnnouncementStartResult result)
    {
        if (result.IsStarted)
            AnnouncementStarted?.Invoke(aircraftKey, result);
        return result;
    }

    private CabinAnnouncementService ServiceFor(string aircraftKey)
    {
        var key = NormalizeKey(aircraftKey);
        if (!_services.TryGetValue(key, out var service))
        {
            service = new CabinAnnouncementService(Audio)
            {
                AutoPhaseEnabled = _autoPhaseEnabled
            };
            _services[key] = service;
        }

        return service;
    }

    private static string NormalizeKey(string aircraftKey)
    {
        if (string.IsNullOrWhiteSpace(aircraftKey))
        {
            throw new ArgumentException("必须提供飞机标识。", nameof(aircraftKey));
        }

        return aircraftKey.Trim();
    }
}
