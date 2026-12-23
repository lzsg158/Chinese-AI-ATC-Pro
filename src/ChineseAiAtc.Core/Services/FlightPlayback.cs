using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Read-only replay timeline over one flight's recorded events
/// (MOD-33 / R15.03-R15.04). Events are copied and ordered by UTC timestamp,
/// then sequence. Sequence gaps become explicit breakpoints; nothing is
/// interpolated or fabricated.
/// </summary>
public sealed class FlightPlaybackTimeline
{
    public FlightPlaybackTimeline(IEnumerable<FlightRecordEvent> events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var copied = events.ToList();
        foreach (var recordEvent in copied)
        {
            var issues = FlightRecordEventValidator.Validate(recordEvent);
            if (issues.Count > 0)
            {
                throw new ArgumentException(
                    "回放事件校验失败：" +
                    string.Join("；", issues.Select(issue => issue.Code)),
                    nameof(events));
            }
        }
        if (copied.Select(recordEvent => recordEvent.FlightId)
                .Distinct(StringComparer.Ordinal).Count() > 1
            || copied.Select(recordEvent => recordEvent.Callsign)
                .Distinct(StringComparer.Ordinal).Count() > 1)
        {
            throw new ArgumentException(
                "回放时间轴只能包含同一飞行的事件。", nameof(events));
        }
        if (copied.GroupBy(recordEvent => recordEvent.Sequence)
                .Any(group => group.Count() > 1))
        {
            throw new ArgumentException(
                "回放事件序号重复，无法确定唯一顺序。", nameof(events));
        }

        Events = copied
            .OrderBy(recordEvent => recordEvent.TimestampUtc)
            .ThenBy(recordEvent => recordEvent.Sequence)
            .ToList();
        FlightId = Events.FirstOrDefault()?.FlightId;
        Callsign = Events.FirstOrDefault()?.Callsign;
        StartUtc = Events.FirstOrDefault()?.TimestampUtc;
        EndUtc = Events.LastOrDefault()?.TimestampUtc;
        Breakpoints = ComputeBreakpoints(Events);
    }

    public static FlightPlaybackTimeline FromRecovered(RecoveredFlightRecord flight)
    {
        ArgumentNullException.ThrowIfNull(flight);
        return new FlightPlaybackTimeline(flight.Events);
    }

    public string? FlightId { get; }
    public string? Callsign { get; }
    public IReadOnlyList<FlightRecordEvent> Events { get; }
    public IReadOnlyList<FlightPlaybackBreakpoint> Breakpoints { get; }
    public DateTimeOffset? StartUtc { get; }
    public DateTimeOffset? EndUtc { get; }
    public TimeSpan Duration =>
        StartUtc is { } start && EndUtc is { } end ? end - start : TimeSpan.Zero;
    public bool IsEmpty => Events.Count == 0;

    private static List<FlightPlaybackBreakpoint> ComputeBreakpoints(
        IReadOnlyList<FlightRecordEvent> events)
    {
        var bySequence = events.OrderBy(recordEvent => recordEvent.Sequence).ToList();
        var breakpoints = new List<FlightPlaybackBreakpoint>();
        long expected = 1;
        DateTimeOffset? before = null;
        foreach (var recordEvent in bySequence)
        {
            if (recordEvent.Sequence > expected)
            {
                breakpoints.Add(new FlightPlaybackBreakpoint(
                    expected, recordEvent.Sequence - 1, before,
                    recordEvent.TimestampUtc));
            }
            expected = recordEvent.Sequence + 1;
            before = recordEvent.TimestampUtc;
        }
        return breakpoints;
    }
}

/// <summary>
/// Read-only replay player. Pause, seek and speed only move the replay
/// clock; they never affect a real session, devices or broadcasts, and no
/// clearance, frequency, COM, autopilot or device command is ever sent.
/// Every snapshot rebuilds state from events at or before the position, so
/// seeking never retains a stale frame.
/// </summary>
public sealed class FlightPlaybackPlayer
{
    public const double MinimumSpeed = 0.1;
    public const double MaximumSpeed = 16;

    public FlightPlaybackPlayer(FlightPlaybackTimeline timeline)
    {
        Timeline = timeline ?? throw new ArgumentNullException(nameof(timeline));
        PositionUtc = timeline.StartUtc;
        State = timeline.IsEmpty
            ? FlightPlaybackState.Ended
            : FlightPlaybackState.Paused;
    }

    public FlightPlaybackTimeline Timeline { get; }
    public DateTimeOffset? PositionUtc { get; private set; }
    public FlightPlaybackState State { get; private set; }
    public double Speed { get; private set; } = 1;
    public bool IsAtEnd =>
        Timeline.EndUtc is { } end && PositionUtc is { } position && position >= end;

    public void Play()
    {
        if (Timeline.IsEmpty)
        {
            State = FlightPlaybackState.Ended;
            return;
        }
        if (State == FlightPlaybackState.Ended || IsAtEnd)
            PositionUtc = Timeline.StartUtc;
        State = FlightPlaybackState.Playing;
    }

    public void Pause()
    {
        if (State == FlightPlaybackState.Playing)
            State = FlightPlaybackState.Paused;
    }

    public void Seek(DateTimeOffset positionUtc)
    {
        if (positionUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("回放定位时间必须是 UTC。", nameof(positionUtc));
        if (Timeline.IsEmpty)
            return;
        var start = Timeline.StartUtc!.Value;
        var end = Timeline.EndUtc!.Value;
        PositionUtc = positionUtc < start ? start
            : positionUtc > end ? end
            : positionUtc;
        if (IsAtEnd)
            State = FlightPlaybackState.Ended;
        else if (State == FlightPlaybackState.Ended)
            State = FlightPlaybackState.Paused;
    }

    public void SeekToStart()
    {
        if (Timeline.StartUtc is { } start)
            Seek(start);
    }

    public void SeekToEnd()
    {
        if (Timeline.EndUtc is { } end)
            Seek(end);
    }

    public void SetSpeed(double speed)
    {
        if (!double.IsFinite(speed) || speed < MinimumSpeed || speed > MaximumSpeed)
        {
            throw new ArgumentOutOfRangeException(
                nameof(speed),
                $"回放倍速必须在 {MinimumSpeed} 至 {MaximumSpeed} 之间。");
        }
        Speed = speed;
    }

    /// <summary>Advances the replay clock by real elapsed time × speed.</summary>
    public void Advance(TimeSpan realElapsed)
    {
        if (realElapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(realElapsed), "回放推进时间不能为负。");
        if (State != FlightPlaybackState.Playing || PositionUtc is not { } position)
            return;
        var next = position + TimeSpan.FromTicks(
            (long)(realElapsed.Ticks * Speed));
        if (Timeline.EndUtc is { } end && next >= end)
        {
            PositionUtc = end;
            State = FlightPlaybackState.Ended;
        }
        else
        {
            PositionUtc = next;
        }
    }

    /// <summary>Rebuilds the synchronized frame at the current position.</summary>
    public FlightPlaybackFrame Snapshot()
    {
        var applied = PositionUtc is { } position
            ? Timeline.Events
                .Where(recordEvent => recordEvent.TimestampUtc <= position)
                .ToList()
            : [];
        return new FlightPlaybackFrame
        {
            PositionUtc = PositionUtc,
            State = State,
            Speed = Speed,
            IsAtEnd = Timeline.IsEmpty || IsAtEnd,
            AppliedEventCount = applied.Count,
            CurrentEvent = applied.LastOrDefault(),
            FlightState = Rebuild(applied),
            Track = applied
                .Where(recordEvent => recordEvent.LatitudeDegrees is not null
                    && recordEvent.LongitudeDegrees is not null)
                .Select(recordEvent => new FlightPlaybackTrackPoint(
                    recordEvent.Sequence,
                    recordEvent.TimestampUtc,
                    recordEvent.LatitudeDegrees!.Value,
                    recordEvent.LongitudeDegrees!.Value,
                    recordEvent.AltitudeFeet,
                    recordEvent.HeadingDegrees))
                .ToList(),
            Messages = applied.SelectMany(ToMessages).ToList(),
            EventLog = applied,
            Breakpoints = Timeline.Breakpoints,
            ActiveBreakpoint = FindActiveBreakpoint()
        };
    }

    private FlightPlaybackBreakpoint? FindActiveBreakpoint()
    {
        if (PositionUtc is not { } position)
            return null;
        return Timeline.Breakpoints.FirstOrDefault(breakpoint =>
            (breakpoint.BeforeUtc is null || position > breakpoint.BeforeUtc)
            && breakpoint.AfterUtc is { } after && position < after);
    }

    private static IEnumerable<FlightPlaybackTextMessage> ToMessages(
        FlightRecordEvent recordEvent)
    {
        if (!string.IsNullOrWhiteSpace(recordEvent.InstructionText))
        {
            yield return new FlightPlaybackTextMessage(
                recordEvent.Sequence, recordEvent.TimestampUtc,
                FlightPlaybackTextKind.Instruction, recordEvent.Station,
                recordEvent.ActorRole, recordEvent.InstructionText);
        }
        if (!string.IsNullOrWhiteSpace(recordEvent.ReadbackText))
        {
            yield return new FlightPlaybackTextMessage(
                recordEvent.Sequence, recordEvent.TimestampUtc,
                FlightPlaybackTextKind.Readback, recordEvent.Station,
                recordEvent.ActorRole, recordEvent.ReadbackText);
        }
        if (!string.IsNullOrWhiteSpace(recordEvent.EventText))
        {
            yield return new FlightPlaybackTextMessage(
                recordEvent.Sequence, recordEvent.TimestampUtc,
                FlightPlaybackTextKind.Crew, recordEvent.Station,
                recordEvent.ActorRole, recordEvent.EventText);
        }
        if (!string.IsNullOrWhiteSpace(recordEvent.Note))
        {
            yield return new FlightPlaybackTextMessage(
                recordEvent.Sequence, recordEvent.TimestampUtc,
                FlightPlaybackTextKind.Note, recordEvent.Station,
                recordEvent.ActorRole, recordEvent.Note);
        }
    }

    private static RebuiltFlightState Rebuild(
        IReadOnlyList<FlightRecordEvent> applied)
    {
        var state = new RebuiltFlightState();
        foreach (var recordEvent in applied)
        {
            state = state with
            {
                Phase = recordEvent.Phase != FlightPhase.Unknown
                    ? recordEvent.Phase
                    : state.Phase,
                AltitudeFeet = recordEvent.AltitudeFeet ?? state.AltitudeFeet,
                IndicatedAirspeedKnots = recordEvent.IndicatedAirspeedKnots
                    ?? state.IndicatedAirspeedKnots,
                GroundSpeedKnots = recordEvent.GroundSpeedKnots
                    ?? state.GroundSpeedKnots,
                HeadingDegrees = recordEvent.HeadingDegrees ?? state.HeadingDegrees,
                VerticalSpeedFeetPerMinute = recordEvent.VerticalSpeedFeetPerMinute
                    ?? state.VerticalSpeedFeetPerMinute,
                LatitudeDegrees = recordEvent.LatitudeDegrees ?? state.LatitudeDegrees,
                LongitudeDegrees = recordEvent.LongitudeDegrees
                    ?? state.LongitudeDegrees,
                IsOnGround = recordEvent.IsOnGround ?? state.IsOnGround,
                OriginAirportId = recordEvent.OriginAirportId ?? state.OriginAirportId,
                DestinationAirportId = recordEvent.DestinationAirportId
                    ?? state.DestinationAirportId,
                RouteText = recordEvent.RouteText ?? state.RouteText,
                NextWaypointId = recordEvent.NextWaypointId ?? state.NextWaypointId,
                Station = recordEvent.ToStation ?? recordEvent.Station ?? state.Station,
                FrequencyMHz = recordEvent.ToFrequencyMHz ?? state.FrequencyMHz,
                RadioUnit = recordEvent.RadioUnit ?? state.RadioUnit,
                LastInstructionText = recordEvent.InstructionText
                    ?? state.LastInstructionText,
                LastReadbackText = recordEvent.ReadbackText ?? state.LastReadbackText,
                LastReadbackStatus = recordEvent.ReadbackStatus
                    ?? state.LastReadbackStatus,
                LastCrewEventCode = recordEvent.CrewEventCode
                    ?? state.LastCrewEventCode,
                LastCrewEventText = recordEvent.EventText ?? state.LastCrewEventText,
                LastSequence = recordEvent.Sequence,
                LastEventUtc = recordEvent.TimestampUtc
            };
        }
        return state;
    }
}
