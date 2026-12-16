namespace ChineseAiAtc.Core.Services;

/// <summary>Name and Suffix are the SDK enums; Number is not a row or a taxi point.</summary>
public readonly record struct AirportStandKey(string AirportRecordId, int Name, int Suffix, uint Number);

public enum AirportStandKind { Unknown, Jetway, Remote }

public enum StandIdentificationReason
{
    NoCurrentFacilities, StandNotFound, AmbiguousStand, UnsupportedReference,
    NoExplicitAssignment, UniqueJetwayAssignment, ReviewedAssignment, ConflictingEvidence
}

/// <summary>
/// Optional assertion from the trusted current scenery reviewer, never a type
/// inferred from parking geometry or a record accepted from Bridge stdout.
/// The caller must revalidate its source before each use and withhold it
/// on revocation. It cannot be replayed across processes or requests.
/// </summary>
public sealed record ReviewedStandAssignment(LiveAirportFacilityBatch Batch, AirportStandKey Stand,
    string SceneEvidenceSha256, AirportStandKind Kind);

public readonly record struct AirportStandObservation(AirportStandKind Kind, StandIdentificationReason Reason)
{
    // Static infrastructure is NOT a measurement of attachment to an aircraft.
    public bool? JetwayAttached => null;
}

/// <summary>Selected stand only. No control, taxi clearance or simulator writes.</summary>
public static class AirportStandClassifier
{
    public static AirportStandObservation CurrentStand(this LiveAirportBridgeHost host,
        LiveAirportScene? scene, AirportStandKey stand, ReviewedStandAssignment? reviewed = null)
    {
        var batch = host.CurrentFacilities(scene);
        var observation = Identify(batch, stand, reviewed);
        return ReferenceEquals(batch, host.CurrentFacilities(scene)) ? observation : Unavailable;
    }

    public static AirportStandObservation CurrentStand(this LiveAirportFacilityReceiver receiver,
        LiveAirportEvidence? evidence, AirportStandKey stand, ReviewedStandAssignment? reviewed = null)
    {
        var batch = receiver.Current(evidence);
        var observation = Identify(batch, stand, reviewed);
        return ReferenceEquals(batch, receiver.Current(evidence)) ? observation : Unavailable;
    }

    private static AirportStandObservation Unavailable =>
        new(AirportStandKind.Unknown, StandIdentificationReason.NoCurrentFacilities);

    private static AirportStandObservation Identify(LiveAirportFacilityBatch? batch,
        AirportStandKey stand, ReviewedStandAssignment? reviewed)
    {
        static AirportStandObservation Unknown(StandIdentificationReason reason) => new(AirportStandKind.Unknown, reason);
        if (batch == null || batch.Evidence.AirportRecordId != stand.AirportRecordId) return Unavailable;
        if (stand.Name is < 1 or > 37 || stand.Suffix is < 0 or > 37 || stand.Number > 65534)
            return Unknown(StandIdentificationReason.UnsupportedReference);

        int exact = 0, sameLabel = 0;
        var points = new HashSet<int>();
        var references = new List<int>();
        foreach (var row in batch.Rows)
        {
            switch (row.GetProperty("kind").GetString())
            {
                case "parking" when row.GetProperty("name").GetInt32() == stand.Name &&
                                    row.GetProperty("suffix").GetInt32() == stand.Suffix:
                    ++sameLabel;
                    if (row.GetProperty("number").GetUInt32() == stand.Number) ++exact;
                    break;
                case "taxiPoint":
                    points.Add(row.GetProperty("index").GetInt32());
                    break;
                case "jetway" when row.GetProperty("parkingGate").GetInt32() == stand.Name &&
                                   row.GetProperty("parkingSuffix").GetInt32() == stand.Suffix:
                    // PARKING_SPOT is a taxiway point index. It is never
                    // compared to the parking row index or parking NUMBER.
                    references.Add(row.GetProperty("parkingSpot").GetInt32());
                    break;
            }
        }

        if (exact == 0) return Unknown(StandIdentificationReason.StandNotFound);
        if (exact != 1) return Unknown(StandIdentificationReason.AmbiguousStand);
        if (reviewed != null && (!ReferenceEquals(reviewed.Batch, batch) || reviewed.Stand != stand
            || reviewed.SceneEvidenceSha256 != batch.Evidence.SceneEvidenceSha256
            || reviewed.Kind is not (AirportStandKind.Jetway or AirportStandKind.Remote)))
            return Unknown(StandIdentificationReason.ConflictingEvidence);

        if (references.Count > 0)
        {
            if (sameLabel != 1) return Unknown(StandIdentificationReason.AmbiguousStand);
            if (references.Any(i => i != references[0]))
                return Unknown(StandIdentificationReason.ConflictingEvidence);
            if (references.Any(i => i is < 0 or > 65534 || !points.Contains(i)))
                return Unknown(StandIdentificationReason.UnsupportedReference);
            if (reviewed?.Kind == AirportStandKind.Remote)
                return Unknown(StandIdentificationReason.ConflictingEvidence);
            return new(AirportStandKind.Jetway, StandIdentificationReason.UniqueJetwayAssignment);
        }

        // A complete list with no jetway is still not evidence of a remote stand.
        return reviewed == null ? Unknown(StandIdentificationReason.NoExplicitAssignment)
            : new(reviewed.Kind, StandIdentificationReason.ReviewedAssignment);
    }
}
