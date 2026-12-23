using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>One airport choice shown by the Host manual-plan window.</summary>
public sealed record HostManualAirportChoice(
    string Id,
    string AirportName,
    string ProvinceOrMunicipality,
    string? SimulatorAirportIdent)
{
    public string DisplayName => $"{Id} · {AirportName}";
}

/// <summary>
/// Host-local, in-memory manual route draft workspace (MOD-13 / R06.02).
/// It reuses Core's unresolved draft and atomic editor; it never imports a
/// flight plan, activates a RoutePlan, or writes the simulator. Drafts and
/// reviews are lost when the window closes.
/// </summary>
public sealed class HostManualRouteWorkspace
{
    public const string AirportCatalogFileName = "airport-catalog.json";

    public HostManualRouteWorkspace(string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
            throw new ArgumentException("手动计划数据目录不能为空。", nameof(dataDirectory));
        DataDirectory = Path.GetFullPath(dataDirectory);
    }

    public string DataDirectory { get; }

    public AirportCatalog? Catalog { get; private set; }

    public IReadOnlyList<HostManualAirportChoice> Airports { get; private set; } = [];

    public string LoadStatus { get; private set; } = "尚未读取机场目录。";

    public bool HadLoadWarning { get; private set; }

    public long CurrentRevision => _editor?.Current.Revision ?? 0;

    public ManualRouteDraft? CurrentDraft => _editor?.Current.Draft;

    public bool HasDraft => _editor is not null;

    public static string DefaultDataDirectory =>
        Path.Combine(AppContext.BaseDirectory, "data");

    private ManualRouteDraftEditor? _editor;

    /// <summary>Loads the built-in airport identity catalog. No navigation data is loaded.</summary>
    public void Load()
    {
        Catalog = null;
        Airports = [];
        _editor = null;
        HadLoadWarning = false;
        var path = Path.Combine(DataDirectory, AirportCatalogFileName);
        try
        {
            if (!File.Exists(path))
            {
                HadLoadWarning = true;
                LoadStatus = $"未找到机场目录文件：{path}。";
                return;
            }

            var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(path));
            var validation = new AirportCatalogValidator().Validate(catalog);
            if (!validation.IsValid)
            {
                HadLoadWarning = true;
                LoadStatus =
                    $"机场目录校验失败：{validation.ErrorCount} 个错误、" +
                    $"{validation.WarningCount} 个警告。";
                return;
            }

            Catalog = catalog;
            Airports = catalog.AirportRecords
                .Select(record => new HostManualAirportChoice(
                    record.Id,
                    record.AirportName,
                    record.ProvinceOrMunicipality,
                    record.SimulatorAirportIdent))
                .OrderBy(choice => choice.Id, StringComparer.Ordinal)
                .ToList();
            LoadStatus =
                $"机场目录 {catalog.CatalogId} / {catalog.CatalogVersion} 已加载" +
                $"（{Airports.Count} 个机场）。草稿只保存在本窗口内存中，不激活飞行计划。";
        }
        catch (Exception error) when (IsDataError(error))
        {
            HadLoadWarning = true;
            LoadStatus = $"读取机场目录失败：{error.Message}";
        }
    }

    /// <summary>
    /// Splits the operator's whitespace-separated token list. Waypoint labels
    /// and via:airway names cannot contain whitespace in the Core syntax.
    /// </summary>
    public static IReadOnlyList<string> SplitTokens(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [];
        return text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>
    /// Starts a new in-memory draft. Any existing draft is discarded only by
    /// the caller's explicit action; invalid input throws without changing it.
    /// </summary>
    public ManualRouteDraft CreateInitialDraft(
        string originAirportId,
        string destinationAirportId,
        string navigationVersion,
        string? tokenText)
    {
        var catalog = RequireCatalog();
        var draft = ManualRouteDraft.Preview(
            catalog,
            originAirportId,
            destinationAirportId,
            navigationVersion,
            SplitTokens(tokenText));
        _editor = new ManualRouteDraftEditor(draft);
        return draft;
    }

    /// <summary>Builds and previews a candidate against the editor's current draft.</summary>
    public ManualRouteDraftEditor.Review PreviewEdit(
        string originAirportId,
        string destinationAirportId,
        string navigationVersion,
        string? tokenText)
    {
        var catalog = RequireCatalog();
        var editor = _editor
            ?? throw new InvalidOperationException("请先新建草稿，再预览修改。");
        var proposed = ManualRouteDraft.Preview(
            catalog,
            originAirportId,
            destinationAirportId,
            navigationVersion,
            SplitTokens(tokenText));
        return editor.PreviewEdit(editor.Current, proposed)
            ?? throw new InvalidOperationException("当前草稿已变化，请重新载入后再试。");
    }

    /// <summary>Commits exactly the supplied review; stale or unchanged reviews do nothing.</summary>
    public bool Commit(ManualRouteDraftEditor.Review review)
    {
        var editor = _editor;
        return editor is not null && editor.TryCommit(review);
    }

    private AirportCatalog RequireCatalog() =>
        Catalog ?? throw new InvalidOperationException("机场目录尚未成功加载。");

    private static bool IsDataError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException
            or InvalidDataException or NotSupportedException or ArgumentException
            or System.Security.SecurityException;
}
