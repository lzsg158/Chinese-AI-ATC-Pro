using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>Offline playback adapter outcome; never claims real audio played.</summary>
public enum HostAtisPlaybackOutcome
{
    NotPlayedNoAdapter,
    QueuedOffline,
    Rejected,
    Deduplicated
}

/// <summary>
/// Injectable offline playback adapter. The default implementation plays
/// nothing and reports so honestly; a real TTS/player adapter is a later,
/// separately verified step (R14.04 offline).
/// </summary>
public interface IHostAtisPlaybackAdapter
{
    HostAtisPlaybackOutcome Dispatch(AtisPlaybackRequest request);
}

public sealed class NullHostAtisPlaybackAdapter : IHostAtisPlaybackAdapter
{
    public HostAtisPlaybackOutcome Dispatch(AtisPlaybackRequest request) =>
        HostAtisPlaybackOutcome.NotPlayedNoAdapter;
}

public sealed record HostAtisPlaybackEntryResult
{
    public required AtisPlaybackResult CoreResult { get; init; }
    public HostAtisPlaybackOutcome Outcome { get; init; }
    public string Message { get; init; } = string.Empty;
    public bool ActuallyPlayed => false;
}

public sealed record HostAtisAuditEvent
{
    public required DateTimeOffset Timestamp { get; init; }
    public required string Kind { get; init; }
    public required string Message { get; init; }
}
