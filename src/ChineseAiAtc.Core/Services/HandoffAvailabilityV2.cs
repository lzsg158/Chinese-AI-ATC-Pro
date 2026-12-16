using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>Bound by the trusted Host before dispatch. Independent of radio and contact sources.</summary>
public sealed record ControllerAvailabilitySourceV2(string AuthorityId, long Generation, long SequenceBaseline);

public enum AvailabilityEvidenceStateV2 { Missing, Current, Conflict, InvalidDigest, InvalidTime, Expired }

/// <summary>Only a current event is exposed. Keep the sequence even when its evidence is unusable.</summary>
public sealed record AvailabilityEvidenceV2(
    AvailabilityEvidenceStateV2 State, long? Sequence, ControllerAvailabilityObservation? Observation)
{
    public ControllerAvailabilityStatus Status => Observation?.Status ?? ControllerAvailabilityStatus.Unknown;
}

public sealed record HandoffAvailabilitySnapshotV2(
    string HandoffId, AvailabilityEvidenceV2 Target, AvailabilityEvidenceV2 DirectedLink);

/// <summary>
/// Per-request evidence only. The session gate serializes all access. These
/// observations cannot authorize a fallback, trigger a write or confirm contact.
/// </summary>
internal sealed class HandoffAvailabilityV2(HandoffOperationContext request)
{
    private readonly Subject target = new();
    private readonly Subject link = new();

    internal HandoffAvailabilitySnapshotV2 Read(DateTimeOffset now) =>
        new(request.HandoffId, target.Read(now), link.Read(now));

    internal bool Record(ControllerAvailabilityObservation observation, string? actualDigest, DateTimeOffset now)
    {
        if (!HandoffV2ContractValidator.IsCorrelatedAvailability(request, observation)) return false;
        var subject = observation.SubjectKind == ControllerAvailabilitySubjectKind.Position ? target : link;
        return subject.Record(request, observation, actualDigest, now);
    }

    private sealed class Subject
    {
        private ControllerAvailabilityObservation? latest;
        private AvailabilityEvidenceStateV2 state = AvailabilityEvidenceStateV2.Missing;

        internal bool Record(HandoffOperationContext request, ControllerAvailabilityObservation incoming,
            string? actualDigest, DateTimeOffset now)
        {
            if (latest is not null)
            {
                if (incoming.ObservationSequence < latest.ObservationSequence) return false;
                if (incoming.ObservationSequence == latest.ObservationSequence)
                {
                    if (incoming == latest || state == AvailabilityEvidenceStateV2.Conflict) return false;
                    state = AvailabilityEvidenceStateV2.Conflict;
                    return true;
                }
            }

            // Consume the newest sequence even if it cannot prove anything.
            // Otherwise a stale or corrupt recovery would leave an old outage active.
            latest = incoming;
            state = AvailabilityEvidenceStateV2.Current;
            if (incoming.ObservedAtUtc < request.StartedAtUtc || incoming.ObservedAtUtc > now)
                state = AvailabilityEvidenceStateV2.InvalidTime;
            else if (now - incoming.ObservedAtUtc > HandoffV2ContractValidator.DefaultMaximumObservationAge)
                state = AvailabilityEvidenceStateV2.Expired;
            else if (incoming.Status == ControllerAvailabilityStatus.Unavailable
                && (!HandoffV2ContractValidator.IsAuthoritativeControllerFailure(request, incoming, now)
                    || actualDigest is null
                    || !string.Equals(actualDigest, incoming.EvidenceDigest, StringComparison.OrdinalIgnoreCase)))
                state = AvailabilityEvidenceStateV2.InvalidDigest;
            return true;
        }

        internal AvailabilityEvidenceV2 Read(DateTimeOffset now)
        {
            if (state == AvailabilityEvidenceStateV2.Current && latest is not null)
            {
                if (now < latest.ObservedAtUtc)
                    state = AvailabilityEvidenceStateV2.InvalidTime;
                else if (now - latest.ObservedAtUtc > HandoffV2ContractValidator.DefaultMaximumObservationAge)
                    state = AvailabilityEvidenceStateV2.Expired;
            }
            return new(state, latest?.ObservationSequence,
                state == AvailabilityEvidenceStateV2.Current ? latest : null);
        }
    }
}
