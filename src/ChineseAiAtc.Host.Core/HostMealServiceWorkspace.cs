using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public sealed record HostMealServiceSnapshot
{
    public string AircraftKey { get; init; } = string.Empty;
    public bool AutoStartEnabled { get; init; } = true;
    public AtcPhraseologyLanguage AutomaticLanguage { get; init; } =
        AtcPhraseologyLanguage.Chinese;
    public FlightPhase CurrentPhase { get; init; } = FlightPhase.Unknown;
    public MealServiceSnapshot Service { get; init; } = new();
    public MealServiceOperationResult? LastOperation { get; init; }
}

/// <summary>
/// Host-side owner of per-aircraft meal services. It follows accepted phase changes,
/// shares one Global Audio Manager with the captain/cabin consoles and owns no real
/// speech synthesis or COM connection.
/// </summary>
public sealed class HostMealServiceWorkspace : IDisposable
{
    private readonly HostSessionWorkspace _sessions;
    private readonly Dictionary<string, MealServiceSession> _services = new(StringComparer.Ordinal);
    private readonly Func<DateTimeOffset> _clock;
    private bool _autoStartEnabled = true;
    private bool _disposed;

    public HostMealServiceWorkspace(
        HostSessionWorkspace sessions,
        GlobalAudioManager? audio = null,
        Func<DateTimeOffset>? clock = null)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        Audio = audio ?? new GlobalAudioManager();
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _sessions.FlightPhaseChanged += OnFlightPhaseChanged;
    }

    public GlobalAudioManager Audio { get; }

    public bool AutoStartEnabled => _autoStartEnabled;

    public AtcPhraseologyLanguage AutomaticLanguage { get; private set; } =
        AtcPhraseologyLanguage.Chinese;

    public MealServiceOperationResult? LastOperation { get; private set; }

    public string? LastError { get; private set; }

    public void SetAutoStartEnabled(bool enabled)
    {
        _autoStartEnabled = enabled;
        foreach (var service in _services.Values)
        {
            service.AutoStartOnCruise = enabled;
        }
    }

    public void SetAutomaticLanguage(AtcPhraseologyLanguage language)
    {
        if (language is not (AtcPhraseologyLanguage.Chinese or AtcPhraseologyLanguage.English))
        {
            throw new ArgumentException("自动送餐广播语言必须是中文或英文。", nameof(language));
        }

        AutomaticLanguage = language;
    }

    public MealServiceOperationResult NotifyPhase(
        string aircraftKey,
        FlightPhase phase,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        Remember(ServiceFor(aircraftKey).NotifyPhase(phase, language));

    public MealServiceOperationResult Start(
        string aircraftKey,
        MealServiceStartSource source = MealServiceStartSource.Manual,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        Remember(ServiceFor(aircraftKey).Start(source, language));

    public MealServiceOperationResult QueueContent(
        string aircraftKey,
        MealServiceContent content,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        Remember(ServiceFor(aircraftKey).QueueContent(content, language));

    public MealServiceOperationResult Pause(
        string aircraftKey,
        MealServicePauseReason reason,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        Remember(ServiceFor(aircraftKey).Pause(reason, language));

    public MealServiceOperationResult Resume(
        string aircraftKey,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        Remember(ServiceFor(aircraftKey).Resume(language));

    public MealServiceOperationResult End(
        string aircraftKey,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        Remember(ServiceFor(aircraftKey).End(language));

    public MealServiceOperationResult SetTurbulence(
        string aircraftKey,
        bool active,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        Remember(ServiceFor(aircraftKey).SetTurbulence(active, language));

    public MealServiceOperationResult SetSafetyEvent(
        string aircraftKey,
        bool active,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        Remember(ServiceFor(aircraftKey).SetSafetyEvent(active, language));

    public MealServiceOperationResult ClearReason(
        string aircraftKey,
        MealServicePauseReason reason,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese) =>
        Remember(ServiceFor(aircraftKey).ClearReason(reason, language));

    public MealServiceOperationResult ResetForNextFlight(string aircraftKey) =>
        Remember(ServiceFor(aircraftKey).ResetForNextFlight());

    public HostMealServiceSnapshot GetSnapshot(string aircraftKey)
    {
        var key = NormalizeKey(aircraftKey);
        var summary = _sessions.GetSummary(key);
        var service = ServiceFor(key);
        return new HostMealServiceSnapshot
        {
            AircraftKey = key,
            AutoStartEnabled = _autoStartEnabled,
            AutomaticLanguage = AutomaticLanguage,
            CurrentPhase = service.CurrentPhase == FlightPhase.Unknown && summary is not null
                ? summary.CurrentFlightPhase
                : service.CurrentPhase,
            Service = service.Snapshot(),
            LastOperation = LastOperation
        };
    }

    public AudioPlaybackResult TryStartNextAudio() => Audio.TryStartNext(_clock());

    public AudioPlaybackResult? CompleteCurrentAudio()
    {
        var active = Audio.ActivePlaybacks.FirstOrDefault();
        return active is null
            ? null
            : Audio.CompletePlayback(active.PlaybackId, _clock());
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
            service.AutoStartOnCruise = _autoStartEnabled;
            Remember(service.NotifyPhase(phase, AutomaticLanguage));
        }
        catch (Exception error)
        {
            LastError = error.Message;
        }
    }

    private MealServiceOperationResult Remember(MealServiceOperationResult result)
    {
        LastOperation = result;
        if (!string.IsNullOrWhiteSpace(result.Message))
        {
            LastError = result.Status is MealServiceOperationStatus.QueueRejected
                or MealServiceOperationStatus.BlockedBySafety
                or MealServiceOperationStatus.BlockedWhilePaused
                ? result.Message
                : LastError;
        }

        return result;
    }

    private MealServiceSession ServiceFor(string aircraftKey)
    {
        var key = NormalizeKey(aircraftKey);
        if (!_services.TryGetValue(key, out var service))
        {
            service = new MealServiceSession(Audio, _clock)
            {
                AutoStartOnCruise = _autoStartEnabled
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
