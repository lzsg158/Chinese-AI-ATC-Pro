using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Trusted Host subscription captured at Begin, never inferred from the incoming message.</summary>
public sealed record ControllerContactSourceV2(string SourceId, long Generation, long SequenceBaseline);

public enum ControllerContactStateV2 { NotAttempted, AwaitingResponse, Confirmed, Unknown }

/// <summary>Readback is the last verified swap, not a live frequency or evidence of contact.</summary>
public sealed record ControllerContactSnapshotV2(
    ControllerContactStateV2 State, string? HandoffId, string? TargetPositionId,
    RadioObservation? VerifiedSwap, ControllerContactObservation? Response);

/// <summary>One attempt per handoff. All calls are serialized by the session gate.</summary>
internal sealed class HandoffContactV2
{
    private readonly HandoffOperationContext request;
    private readonly HashSet<string> seen = new(StringComparer.Ordinal);
    private long lastSequence;
    private DateTimeOffset completedAt;

    internal ControllerContactSnapshotV2 Snapshot { get; private set; }

    internal HandoffContactV2(HandoffOperationContext request)
    {
        this.request = request;
        lastSequence = request.ControllerContactSequenceBaseline;
        Snapshot = new(ControllerContactStateV2.NotAttempted, request.HandoffId,
            request.TargetPositionId, null, null);
    }

    internal bool Current(RadioWriteCoordinatorV2 writes) =>
        Snapshot.VerifiedSwap is { } read ? writes.IsCurrentRead(request, read) : writes.Current(request);

    internal void Switched(RadioObservation read, DateTimeOffset now)
    {
        completedAt = now;
        Snapshot = Snapshot with
        {
            VerifiedSwap = read,
            State = request.ControllerContactSourceId is null || Snapshot.State == ControllerContactStateV2.Unknown
                ? ControllerContactStateV2.Unknown : ControllerContactStateV2.AwaitingResponse
        };
    }

    internal bool Observe(ControllerContactObservation response, DateTimeOffset now)
    {
        if (Snapshot.State is ControllerContactStateV2.Confirmed or ControllerContactStateV2.Unknown
            || !HandoffV2ContractValidator.IsCorrelatedContact(request, response)
            || response.ObservationSequence <= lastSequence || response.ReceivedAtUtc > now)
            return false;

        // A matching event may arrive during a write. Remember it so that replay
        // or relabelling an earlier message cannot establish contact after the swap.
        lastSequence = response.ObservationSequence;
        if (!seen.Add(response.MessageId)
            || Snapshot.State != ControllerContactStateV2.AwaitingResponse
            || response.ReceivedAtUtc <= completedAt
            || !HandoffV2ContractValidator.IsVerifiedControllerContact(request, response, now))
            return false;

        Snapshot = Snapshot with { State = ControllerContactStateV2.Confirmed, Response = response };
        seen.Clear();
        return true;
    }

    // Timeouts and loss of trust never start another command or grant fallback.
    internal bool Close(string handoffId)
    {
        if (request.HandoffId != handoffId || Snapshot.State == ControllerContactStateV2.Unknown)
            return false;
        Snapshot = Snapshot with { State = ControllerContactStateV2.Unknown, Response = null };
        seen.Clear();
        return true;
    }
}
