using System.Security.Cryptography;
using System.Text;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// AI 交通状态跟踪（移植自 OpenFrequency MIT core/traffic_manager.py 的 TrafficStateManager：
/// 状态推断、迟滞确认、瞬移检测、超时清理、频率语境过滤、稳定音色与 Mode S 编号）。
/// 去线程/事件总线/模拟器读取，调用方驱动 Update。
/// </summary>
public sealed class AiTrafficStateTracker
{
    public const double HysteresisSeconds = 2.0;
    public const double TeleportThresholdNm = 5.0;
    public const double StaleTimeoutSeconds = 30.0;
    public const double ScanIntervalSeconds = 0.5;

    public static readonly IReadOnlyList<string> Voices = new[]
    {
        "en-GB-RyanNeural",
        "en-US-GuyNeural",
        "en-AU-WilliamNeural",
        "en-IN-PrabhatNeural",
        "en-GB-ThomasNeural",
        "en-US-ChristopherNeural",
        "en-AU-NatashaNeural",
        "en-GB-SoniaNeural"
    };

    private readonly Dictionary<string, TrackState> _tracks = new(StringComparer.OrdinalIgnoreCase);

    public int Count => _tracks.Count;

    public IReadOnlyList<AiTrafficTrackSnapshot> Tracks =>
        _tracks.Values.Select(t => t.ToSnapshot()).ToList();

    public void Clear() => _tracks.Clear();

    /// <summary>
    /// 写入一条遥测。返回经迟滞确认的状态变化（无变化或瞬移重置时返回 null）。
    /// </summary>
    public AiTrafficStateChange? Update(TrafficAircraftUpdate update, DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(update);
        var callsign = update.Callsign?.Trim() ?? string.Empty;
        if (callsign.Length == 0)
            return null;

        if (!_tracks.TryGetValue(callsign, out var track))
        {
            track = new TrackState
            {
                Callsign = callsign,
                VoiceId = AssignVoice(callsign),
                ModeSId = ModeSIdForCallsign(callsign)
            };
            _tracks[callsign] = track;
        }

        track.PreviousLatitude = track.Latitude;
        track.PreviousLongitude = track.Longitude;
        track.PreviousHeading = track.Heading;
        track.PreviousOnGround = track.OnGround;

        if (update.Latitude is { } lat) track.Latitude = lat;
        if (update.Longitude is { } lon) track.Longitude = lon;
        if (update.AltitudeFeet is { } alt) track.AltitudeFeet = alt;
        if (update.HeadingDegrees is { } hdg) track.Heading = hdg;
        if (update.AirspeedKnots is { } spd) track.Airspeed = spd;
        if (update.VerticalSpeedFpm is { } vs) track.VerticalSpeed = vs;
        if (update.OnGround is { } og) track.OnGround = og;
        track.LastSeenUtc = nowUtc;

        if (CheckTeleport(track))
        {
            track.State = AiTrafficState.Unknown;
            track.PendingState = null;
            track.PendingStateStartUtc = default;
            return null;
        }

        var inferred = InferState(track);
        return ApplyHysteresis(track, inferred, nowUtc);
    }

    /// <summary>移除超过 StaleTimeoutSeconds 未更新的航空器，返回移除数量。</summary>
    public int RemoveStale(DateTimeOffset nowUtc)
    {
        var stale = _tracks.Values
            .Where(t => (nowUtc - t.LastSeenUtc).TotalSeconds > StaleTimeoutSeconds)
            .Select(t => t.Callsign)
            .ToList();
        foreach (var callsign in stale)
            _tracks.Remove(callsign);
        return stale.Count;
    }

    /// <summary>迁移自上游 get_traffic_in_context；freqType: ground/tower/approach/center。</summary>
    public IReadOnlyList<AiTrafficContextEntry> GetTrafficInContext(string? frequencyType)
    {
        var type = (frequencyType ?? string.Empty).Trim().ToLowerInvariant();
        return _tracks.Values
            .Where(t => MatchesFrequencyContext(t, type))
            .Select(t => new AiTrafficContextEntry
            {
                Callsign = t.Callsign,
                State = t.State,
                AltitudeFeet = t.AltitudeFeet,
                AirspeedKnots = t.Airspeed
            })
            .ToList();
    }

    public static string AssignVoice(string? callsign)
    {
        var hash = Hash((callsign ?? string.Empty).Trim().ToUpperInvariant());
        return Voices[(int)(hash % (ulong)Voices.Count)];
    }

    public static int ModeSIdForCallsign(string? callsign)
    {
        var hash = Hash((callsign ?? string.Empty).Trim().ToUpperInvariant());
        return 1 + (int)(hash % 16777214UL);
    }

    public static double HaversineNm(double lat1, double lon1, double lat2, double lon2)
    {
        const double radiusNm = 3440.065;
        static double Rad(double d) => d * Math.PI / 180d;
        var dLat = Rad(lat2) - Rad(lat1);
        var dLon = Rad(lon2) - Rad(lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return radiusNm * 2 * Math.Asin(Math.Min(1d, Math.Sqrt(a)));
    }

    private static bool CheckTeleport(TrackState track)
    {
        if (track.PreviousLatitude == 0 && track.PreviousLongitude == 0)
            return false;
        var distance = HaversineNm(track.PreviousLatitude, track.PreviousLongitude, track.Latitude, track.Longitude);
        return distance > TeleportThresholdNm;
    }

    private static AiTrafficState InferState(TrackState track)
    {
        var spd = track.Airspeed;
        var alt = track.AltitudeFeet;
        var vs = track.VerticalSpeed;
        if (track.OnGround)
        {
            if (spd < 1) return AiTrafficState.Parked;
            if (spd < 5) return AiTrafficState.Taxiing; // 上游 _is_reversing 恒为 false
            if (spd < 40) return AiTrafficState.Taxiing;
            return AiTrafficState.TakeoffRoll;
        }

        if (track.PreviousOnGround)
            return AiTrafficState.Airborne;
        if (alt < 3000 && vs < -200)
            return AiTrafficState.Approach;
        return AiTrafficState.Airborne;
    }

    private static AiTrafficStateChange? ApplyHysteresis(TrackState track, AiTrafficState newState, DateTimeOffset nowUtc)
    {
        if (newState == track.State)
        {
            track.PendingState = null;
            return null;
        }

        if (newState == track.PendingState)
        {
            if ((nowUtc - track.PendingStateStartUtc).TotalSeconds >= HysteresisSeconds)
            {
                var old = track.State;
                track.State = newState;
                track.PendingState = null;
                return new AiTrafficStateChange
                {
                    Callsign = track.Callsign,
                    From = old,
                    To = newState,
                    TimestampUtc = nowUtc
                };
            }

            return null;
        }

        track.PendingState = newState;
        track.PendingStateStartUtc = nowUtc;
        return null;
    }

    private static bool MatchesFrequencyContext(TrackState track, string freqType) => freqType switch
    {
        "ground" => track.OnGround && track.Airspeed < 40,
        "tower" => (track.OnGround && track.Airspeed >= 40) || (!track.OnGround && track.AltitudeFeet < 3000),
        "approach" => !track.OnGround && track.AltitudeFeet < 10000 && track.VerticalSpeed < 0,
        "center" => !track.OnGround && track.AltitudeFeet >= 10000,
        _ => true
    };

    private static ulong Hash(string text)
    {
        var bytes = MD5.HashData(Encoding.UTF8.GetBytes(text));
        ulong value = 0;
        foreach (var b in bytes)
            value = (value << 8) | b;
        return value;
    }

    private sealed class TrackState
    {
        public string Callsign { get; init; } = string.Empty;
        public string VoiceId { get; init; } = string.Empty;
        public int ModeSId { get; init; }
        public AiTrafficState State { get; set; } = AiTrafficState.Unknown;
        public AiTrafficState? PendingState { get; set; }
        public DateTimeOffset PendingStateStartUtc { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public double AltitudeFeet { get; set; }
        public double Heading { get; set; }
        public double Airspeed { get; set; }
        public double VerticalSpeed { get; set; }
        public bool OnGround { get; set; }
        public double PreviousLatitude { get; set; }
        public double PreviousLongitude { get; set; }
        public double PreviousHeading { get; set; }
        public bool PreviousOnGround { get; set; }
        public DateTimeOffset LastSeenUtc { get; set; }

        public AiTrafficTrackSnapshot ToSnapshot() => new()
        {
            Callsign = Callsign,
            State = State,
            Latitude = Latitude,
            Longitude = Longitude,
            AltitudeFeet = AltitudeFeet,
            HeadingDegrees = Heading,
            AirspeedKnots = Airspeed,
            VerticalSpeedFpm = VerticalSpeed,
            OnGround = OnGround,
            LastSeenUtc = LastSeenUtc,
            VoiceId = VoiceId,
            ModeSId = ModeSId
        };
    }
}
