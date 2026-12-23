using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Host-facing access to one local flight-record directory. Search, export and
/// retention rules remain in the Core archive; this type only supplies the Host
/// paths and exposes those operations without inventing or rewriting observations.
/// </summary>
public sealed class HostFlightRecordWorkspace
{
    public const string ApplicationDirectoryName = "ChineseAiAtcPro";
    public const string FlightsDirectoryName = "flights";

    public HostFlightRecordWorkspace(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
            throw new ArgumentException("航班记录目录不能为空。", nameof(directoryPath));

        DirectoryPath = Path.GetFullPath(directoryPath);
        Archive = new FlightRecordArchive(DirectoryPath);
    }

    public string DirectoryPath { get; }

    public FlightRecordArchive Archive { get; }

    public static string DefaultDirectory
    {
        get
        {
            var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(root))
                throw new InvalidOperationException("无法确定当前用户的本地应用数据目录。");

            return Path.Combine(root, ApplicationDirectoryName, FlightsDirectoryName);
        }
    }

    public FlightRecordSearchResult Search(FlightRecordQuery query) => Archive.Search(query);

    public FlightRecordExportResult ExportFlight(
        string flightId,
        string destinationPath,
        bool overwrite = false) =>
        Archive.ExportFlight(flightId, destinationPath, overwrite);

    public FlightRecordRetentionResult ApplyRetention(
        FlightRecordRetentionPolicy policy,
        string? activeFilePath = null) =>
        Archive.ApplyRetention(policy, activeFilePath);
}
