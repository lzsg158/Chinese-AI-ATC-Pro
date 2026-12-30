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

    public override string ToString() => DisplayName;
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

    /// <summary>
    /// Builds a waypoint-level candidate from the committed draft. Positions are
    /// 1-based; insertBeforePosition may be the waypoint count plus one to append.
    /// The candidate still passes the unchanged Core syntax rules and is only a
    /// review: it never resolves navigation data, activates a plan, or changes
    /// the draft until Commit accepts it.
    /// </summary>
    public ManualRouteDraftEditor.Review? PreviewInsertWaypoint(
        int insertBeforePosition,
        string label,
        string? via)
    {
        var draft = RequireDraft();
        if (insertBeforePosition < 1 || insertBeforePosition > draft.Waypoints.Count + 1)
            throw new ArgumentException("插入位置必须在 1 到航点数+1 之间。", nameof(insertBeforePosition));
        var inbound = NormalizeVia(via);
        if (insertBeforePosition == 1 && inbound is not null)
            throw new ArgumentException("第一个航点不能指定入向航路。", nameof(via));
        RequireLabel(label);
        var waypoints = SnapshotWaypoints(draft);
        waypoints.Insert(insertBeforePosition - 1, (label, inbound));
        return PreviewWaypoints(draft, waypoints);
    }

    /// <summary>Previews replacing one committed waypoint's label and inbound airway.</summary>
    public ManualRouteDraftEditor.Review? PreviewReplaceWaypoint(
        int position,
        string label,
        string? via)
    {
        var draft = RequireDraft();
        ValidatePosition(draft, position, nameof(position));
        var inbound = NormalizeVia(via);
        if (position == 1 && inbound is not null)
            throw new ArgumentException("第一个航点不能指定入向航路。", nameof(via));
        RequireLabel(label);
        var waypoints = SnapshotWaypoints(draft);
        waypoints[position - 1] = (label, inbound);
        return PreviewWaypoints(draft, waypoints);
    }

    /// <summary>Previews removing one committed waypoint; Core still requires at least two.</summary>
    public ManualRouteDraftEditor.Review? PreviewRemoveWaypoint(int position)
    {
        var draft = RequireDraft();
        ValidatePosition(draft, position, nameof(position));
        var waypoints = SnapshotWaypoints(draft);
        waypoints.RemoveAt(position - 1);
        return PreviewWaypoints(draft, waypoints);
    }

    /// <summary>
    /// Previews moving one committed waypoint to a final 1-based position. The
    /// moved waypoint keeps its inbound airway, so moving an airway-bearing
    /// waypoint to the first position is rejected by the unchanged Core syntax.
    /// </summary>
    public ManualRouteDraftEditor.Review? PreviewMoveWaypoint(
        int fromPosition,
        int toPosition)
    {
        var draft = RequireDraft();
        ValidatePosition(draft, fromPosition, nameof(fromPosition));
        ValidatePosition(draft, toPosition, nameof(toPosition));
        var waypoints = SnapshotWaypoints(draft);
        var moved = waypoints[fromPosition - 1];
        waypoints.RemoveAt(fromPosition - 1);
        waypoints.Insert(toPosition - 1, moved);
        return PreviewWaypoints(draft, waypoints);
    }

    /// <summary>Commits exactly the supplied review; stale or unchanged reviews do nothing.</summary>
    public bool Commit(ManualRouteDraftEditor.Review review)
    {
        var editor = _editor;
        return editor is not null && editor.TryCommit(review);
    }

    private ManualRouteDraft RequireDraft() =>
        CurrentDraft ?? throw new InvalidOperationException("请先新建草稿，再预览修改。");

    private ManualRouteDraftEditor.Review? PreviewWaypoints(
        ManualRouteDraft draft,
        IReadOnlyList<(string Label, string? Via)> waypoints)
    {
        var tokens = new List<string>();
        foreach (var (label, via) in waypoints)
        {
            if (!string.IsNullOrEmpty(via))
                tokens.Add($"via:{via}");
            tokens.Add(label);
        }
        var proposed = ManualRouteDraft.Preview(
            RequireCatalog(),
            draft.OriginAirportId,
            draft.DestinationAirportId,
            draft.ClaimedNavigationVersion,
            tokens);
        var editor = _editor
            ?? throw new InvalidOperationException("请先新建草稿，再预览修改。");
        return editor.PreviewEdit(editor.Current, proposed)
            ?? throw new InvalidOperationException("当前草稿已变化，请重新载入后再试。");
    }

    private static List<(string Label, string? Via)> SnapshotWaypoints(ManualRouteDraft draft) =>
        draft.Waypoints
            .Select(waypoint => (waypoint.Label, string.IsNullOrEmpty(waypoint.Via) ? null : waypoint.Via))
            .ToList();

    private static string? NormalizeVia(string? via) =>
        string.IsNullOrWhiteSpace(via) ? null : via;

    private static void RequireLabel(string label)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("航点标签不能为空。", nameof(label));
    }

    private static void ValidatePosition(ManualRouteDraft draft, int position, string name)
    {
        if (position < 1 || position > draft.Waypoints.Count)
            throw new ArgumentException("航点位置必须在 1 到当前航点数之间。", name);
    }

    private AirportCatalog RequireCatalog() =>
        Catalog ?? throw new InvalidOperationException("机场目录尚未成功加载。");

    private static bool IsDataError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException
            or InvalidDataException or NotSupportedException or ArgumentException
            or System.Security.SecurityException;
}
