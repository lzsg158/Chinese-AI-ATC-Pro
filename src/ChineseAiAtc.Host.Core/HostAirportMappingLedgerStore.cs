using System.Security;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Selects the mapping ledger used by automatic airport identification.
/// A reviewed ledger placed in the user's application data directory overrides
/// the bundled baseline; an invalid override is reported and never trusted.
/// </summary>
public static class HostAirportMappingLedgerStore
{
    public const string FileName = "msfs-airport-mapping.json";

    public static string DefaultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ChineseAiAtcPro",
        FileName);

    public static MsfsAirportMappingLedger LoadActive(
        AirportCatalog catalog,
        MsfsAirportMappingLedger bundledLedger,
        out string sourceText,
        string? userLedgerPath = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(bundledLedger);

        userLedgerPath ??= DefaultFilePath;
        if (!File.Exists(userLedgerPath))
        {
            sourceText = "内置映射账本（仓库基线）";
            return bundledLedger;
        }

        try
        {
            var ledger = MsfsAirportMappingLedgerJson.Deserialize(File.ReadAllText(userLedgerPath));
            var issues = MsfsAirportMappingLedgerValidator.Validate(ledger, catalog);
            if (issues.Count > 0)
                throw new InvalidDataException("用户映射账本未通过校验：" + string.Join(", ", issues.Take(5)));

            sourceText = $"用户映射账本：{userLedgerPath}";
            return ledger;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or InvalidDataException or NotSupportedException
            or ArgumentException or SecurityException)
        {
            sourceText = $"用户映射账本不可用，已使用内置基线（不会据此猜测机场）：{error.Message}";
            return bundledLedger;
        }
    }
}
