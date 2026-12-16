namespace ChineseAiAtc.Core.Services;

/// <summary>A slot comparison, not a claim that two waypoints resolve to the same fix.</summary>
public sealed record ManualWaypointChange(int Position, ManualWaypoint? Before, ManualWaypoint? After);

/// <summary>Session-local review and atomic replacement of unresolved manual drafts only.</summary>
public sealed class ManualRouteDraftEditor
{
    public sealed record Snapshot(long Revision, ManualRouteDraft Draft);

    public sealed class Review
    {
        internal Review(Snapshot baseline, ManualRouteDraft proposed)
        {
            Baseline = baseline;
            Proposed = proposed;
            var changes = new List<ManualWaypointChange>();
            var before = baseline.Draft.Waypoints;
            var after = proposed.Waypoints;
            for (var i = 0; i < Math.Max(before.Count, after.Count); i++)
            {
                var oldPoint = i < before.Count ? before[i] : null;
                var newPoint = i < after.Count ? after[i] : null;
                if (oldPoint != newPoint)
                    changes.Add(new(i + 1, oldPoint, newPoint));
            }
            WaypointChanges = changes.AsReadOnly();
        }

        public Snapshot Baseline { get; }
        public ManualRouteDraft Proposed { get; }
        public bool OriginChanged => Baseline.Draft.OriginAirportId != Proposed.OriginAirportId;
        public bool DestinationChanged => Baseline.Draft.DestinationAirportId != Proposed.DestinationAirportId;
        public bool ClaimedNavigationVersionChanged =>
            Baseline.Draft.ClaimedNavigationVersion != Proposed.ClaimedNavigationVersion;
        public IReadOnlyList<ManualWaypointChange> WaypointChanges { get; }
        public bool HasChanges =>
            OriginChanged || DestinationChanged || ClaimedNavigationVersionChanged || WaypointChanges.Count != 0;
    }

    private readonly object _gate = new();
    private Snapshot _current;

    public ManualRouteDraftEditor(ManualRouteDraft initial)
    {
        ArgumentNullException.ThrowIfNull(initial);
        _current = new(1, initial);
    }

    public Snapshot Current
    {
        get { lock (_gate) return _current; }
    }

    // If the source form is already stale, do not silently rebase the user's edits.
    public Review? PreviewEdit(Snapshot baseline, ManualRouteDraft proposed)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(proposed);
        lock (_gate)
        {
            if (!ReferenceEquals(baseline, _current)
                || baseline.Draft.CatalogId != proposed.CatalogId
                || baseline.Draft.CatalogVersion != proposed.CatalogVersion)
                return null;

            return new Review(baseline, proposed);
        }
    }

    // Called only when the user confirms the exact review. No simulator or RoutePlan writes.
    public bool TryCommit(Review review)
    {
        ArgumentNullException.ThrowIfNull(review);
        lock (_gate)
        {
            if (!ReferenceEquals(review.Baseline, _current) || !review.HasChanges)
                return false;

            _current = new(checked(_current.Revision + 1), review.Proposed);
            return true;
        }
    }
}
