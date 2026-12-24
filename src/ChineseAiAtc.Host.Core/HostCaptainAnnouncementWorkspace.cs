using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public sealed record HostCaptainAnnouncementSnapshot
{
    public string AircraftKey { get; init; } = string.Empty;
    public bool AutoPhaseEnabled { get; init; }
    public FlightPhase CurrentPhase { get; init; } = FlightPhase.Unknown;
    public bool CurrentPhaseAnnounced { get; init; }
    public CaptainAnnouncementEnqueueResult? LastEnqueue { get; init; }
    public CaptainAnnouncementControlResult? LastControl { get; init; }
}

/// <summary>
/// Host-side owner of per-aircraft captain announcement state. It follows accepted flight
/// phases through <see cref="HostSessionWorkspace.FlightPhaseChanged"/> and queues bilingual
/// requests into the shared audio manager. A failure in this optional announcement path is
/// captured and never propagates into the operator's phase transition.
/// </summary>
public sealed class HostCaptainAnnouncementWorkspace : IDisposable
{
    private readonly HostSessionWorkspace _sessions;
    private readonly Dictionary<string, CaptainAnnouncementService> _services = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset>? _clock;
    private bool _autoPhaseEnabled = true;
    private bool _disposed;

    public HostCaptainAnnouncementWorkspace(
        HostSessionWorkspace sessions,
        GlobalAudioManager? audio = null,
        Func<DateTimeOffset>? clock = null)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _clock = clock;
        Audio = audio ?? new GlobalAudioManager();
        _sessions.FlightPhaseChanged += OnFlightPhaseChanged;
    }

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

    public CaptainAnnouncementEnqueueResult NotifyPhase(
        string aircraftKey,
        FlightPhase phase,
        CaptainAnnouncementLanguage language = CaptainAnnouncementLanguage.Both)
    {
        return ServiceFor(aircraftKey).NotifyPhase(phase, language);
    }

    public CaptainAnnouncementEnqueueResult QueueManual(
        string aircraftKey,
        CaptainAnnouncementKind kind,
        CaptainAnnouncementInput? input,
        CaptainAnnouncementLanguage language = CaptainAnnouncementLanguage.Both)
    {
        return ServiceFor(aircraftKey).QueueManual(kind, input, language);
    }

    public CaptainAnnouncementEnqueueResult QueueCurrentPhase(
        string aircraftKey,
        CaptainAnnouncementLanguage language = CaptainAnnouncementLanguage.Both) =>
        ServiceFor(aircraftKey).QueueCurrentPhase(language);

    public CaptainAnnouncementControlResult Pause(string aircraftKey) => ServiceFor(aircraftKey).Pause();

    public CaptainAnnouncementControlResult Resume(string aircraftKey) => ServiceFor(aircraftKey).Resume();

    public CaptainAnnouncementControlResult Stop(string aircraftKey) => ServiceFor(aircraftKey).Stop();

    public CaptainAnnouncementControlResult Repeat(string aircraftKey) => ServiceFor(aircraftKey).Repeat();

    public int InvalidateScenario(string aircraftKey, CaptainAnnouncementKind kind) =>
        ServiceFor(aircraftKey).InvalidateScenario(kind);

    public HostCaptainAnnouncementSnapshot GetSnapshot(string aircraftKey)
    {
        var key = NormalizeKey(aircraftKey);
        var summary = _sessions.GetSummary(key);
        if (!_services.TryGetValue(key, out var service))
        {
            return new HostCaptainAnnouncementSnapshot
            {
                AircraftKey = key,
                AutoPhaseEnabled = _autoPhaseEnabled,
                CurrentPhase = summary?.CurrentFlightPhase ?? FlightPhase.Unknown
            };
        }

        return new HostCaptainAnnouncementSnapshot
        {
            AircraftKey = key,
            AutoPhaseEnabled = _autoPhaseEnabled,
            CurrentPhase = service.CurrentPhase == FlightPhase.Unknown && summary is not null
                ? summary.CurrentFlightPhase
                : service.CurrentPhase,
            CurrentPhaseAnnounced = service.CurrentPhaseAnnounced,
            LastEnqueue = service.LastEnqueue,
            LastControl = service.LastControl
        };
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
            service.NotifyPhase(phase);
        }
        catch (Exception error)
        {
            LastError = error.Message;
        }
    }

    private CaptainAnnouncementService ServiceFor(string aircraftKey)
    {
        var key = NormalizeKey(aircraftKey);
        if (!_services.TryGetValue(key, out var service))
        {
            service = new CaptainAnnouncementService(Audio, _clock)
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
