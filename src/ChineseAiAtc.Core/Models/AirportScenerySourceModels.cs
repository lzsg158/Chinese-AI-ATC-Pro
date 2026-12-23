namespace ChineseAiAtc.Core.Models;

/// <summary>Scenery source kinds (R17.02). Unknown is never usable.</summary>
public static class AirportScenerySourceKinds
{
    public const string Default = "default";
    public const string ThirdParty = "third-party";
    public const string Unknown = "unknown";
}

/// <summary>Scenery availability states (R17.02), aligned with ledger SceneStatus values.</summary>
public static class AirportSceneryAvailability
{
    public const string VerifiedAvailable = "verified-available";
    public const string FacilityOnly = "facility-only";
    public const string NotInstalled = "not-installed";
    public const string Unavailable = "unavailable";
    public const string NotVerified = "not-verified";
    public const string Conflict = "conflict";
}

/// <summary>
/// One scenery-source observation for an airport. A verified-available
/// record must carry package identity, version and review evidence;
/// anything missing degrades to not-verified, never to usable.
/// </summary>
public sealed record AirportScenerySourceRecord
{
    public string AirportRecordId { get; init; } = string.Empty;
    public string SourceKind { get; init; } = AirportScenerySourceKinds.Unknown;
    public string? PackageId { get; init; }
    public string? PackageVersion { get; init; }
    public string Availability { get; init; } = AirportSceneryAvailability.NotVerified;
    public string? EvidenceReference { get; init; }
    public string? EvidenceSha256 { get; init; }
    public string? ReviewerId { get; init; }
    public DateTimeOffset? ReviewedAtUtc { get; init; }
}

/// <summary>Fail-closed resolution for one airport; usable only when verified and unconflicted.</summary>
public sealed record AirportSceneryResolution(
    string AirportRecordId,
    string SourceKind,
    string Availability,
    bool IsUsable,
    string? PackageId,
    string? PackageVersion,
    IReadOnlyList<string> Reasons);

/// <summary>Honest distribution over the catalogue; missing records count as unknown/not-verified.</summary>
public sealed record AirportSceneryCoverage(
    int AirportCount,
    int UsableCount,
    int DefaultCount,
    int ThirdPartyCount,
    int UnknownCount,
    int VerifiedAvailableCount,
    int FacilityOnlyCount,
    int NotInstalledCount,
    int UnavailableCount,
    int NotVerifiedCount,
    int ConflictCount,
    int MissingRecordCount);
