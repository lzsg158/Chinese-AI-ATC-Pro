using System.Security;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Resolves a SimBrief/ICAO destination to a project airport record ID using only
/// verified mapping-ledger entries (official identity or plan A simulator
/// facility identity; the simulator ident is the operational key either way).
/// Pending, ambiguous, unavailable or unverified facilities are never used to
/// guess a record ID.
/// </summary>
public sealed class HostDestinationAirportResolver
{
    private readonly Dictionary<string, string> _recordIdsByIcao = new(StringComparer.Ordinal);

    public HostDestinationAirportResolver(IEnumerable<MsfsAirportMappingEntry>? mappings)
    {
        if (mappings is null)
            return;
        foreach (var entry in mappings)
        {
            if (entry.MatchStatus != MsfsAirportMappingStatuses.VerifiedMatch
                || entry.FacilityVerificationStatus != MsfsAirportFacilityVerificationStatuses.Verified
                || entry.Facility is null
                || string.IsNullOrWhiteSpace(entry.AirportRecordId))
            {
                continue;
            }
            var icao = Normalize(entry.Facility.Icao);
            if (icao is null)
                continue;
            _recordIdsByIcao.TryAdd(icao, entry.AirportRecordId.Trim());
        }
    }

    public static HostDestinationAirportResolver Load(
        string? dataDirectory = null,
        string? userLedgerPath = null)
    {
        try
        {
            var directory = dataDirectory ?? HostCoverageWorkspace.DefaultDataDirectory;
            var catalog = AirportCatalogJson.Deserialize(
                File.ReadAllText(Path.Combine(directory, "airport-catalog.json")));
            var bundled = MsfsAirportMappingLedgerJson.Deserialize(
                File.ReadAllText(Path.Combine(directory, "msfs-airport-mapping.json")));
            var active = HostAirportMappingLedgerStore.LoadActive(
                catalog, bundled, out _, userLedgerPath);
            return new HostDestinationAirportResolver(active.AirportMappings);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or InvalidDataException or NotSupportedException
            or ArgumentException or SecurityException)
        {
            return new HostDestinationAirportResolver(Array.Empty<MsfsAirportMappingEntry>());
        }
    }

    public string? Resolve(string? destinationIcao)
    {
        var icao = Normalize(destinationIcao);
        return icao is not null && _recordIdsByIcao.TryGetValue(icao, out var recordId)
            ? recordId
            : null;
    }

    private static string? Normalize(string? value)
    {
        var trimmed = value?.Trim().ToUpperInvariant();
        if (trimmed is null || trimmed.Length != 4 || trimmed.Any(c => c < 'A' || c > 'Z'))
            return null;
        return trimmed;
    }
}

internal static class HostDestinationIntroductionDefaults
{
    public static DestinationIntroductionLibrary LoadLibrary(string? dataDirectory = null)
    {
        try
        {
            var directory = dataDirectory ?? HostCoverageWorkspace.DefaultDataDirectory;
            var catalog = AirportCatalogJson.Deserialize(
                File.ReadAllText(Path.Combine(directory, "airport-catalog.json")));
            var curated = DestinationIntroductionLibrary.CreateDefault();
            var national = DestinationIntroductionLibrary.CreateNational(catalog);
            return new DestinationIntroductionLibrary(curated.Scripts.Concat(national.Scripts));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or InvalidDataException or NotSupportedException
            or ArgumentException or SecurityException)
        {
            return DestinationIntroductionLibrary.CreateDefault();
        }
    }
}
