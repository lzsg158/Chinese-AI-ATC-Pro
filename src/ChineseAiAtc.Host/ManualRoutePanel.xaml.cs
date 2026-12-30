using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class ManualRoutePanel : UserControl
{
    private readonly HostManualRouteWorkspace _workspace;
    private ManualRouteDraftEditor.Review? _pendingReview;
    private string _pendingSignature = string.Empty;

    public ManualRoutePanel(string dataDirectory)
    {
        InitializeComponent();
        _workspace = new HostManualRouteWorkspace(dataDirectory);
        _workspace.Load();
        CatalogStatusText.Text = _workspace.LoadStatus;

        if (_workspace.Catalog is null)
        {
            StartDraftButton.IsEnabled = false;
            StatusText.Text = "机场目录不可用，无法创建手动计划草稿。";
            return;
        }

        OriginCombo.ItemsSource = _workspace.Airports;
        DestinationCombo.ItemsSource = _workspace.Airports;
        if (_workspace.Airports.Count > 0)
            OriginCombo.SelectedIndex = 0;
        if (_workspace.Airports.Count > 1)
            DestinationCombo.SelectedIndex = 1;
        CurrentDraftBox.Text = "尚未新建草稿。";
        ReviewBox.Text = "尚未预览修改。";
        StatusText.Text =
            "先填写机场、导航版本和航点，点击“新建草稿”；之后修改会自动预览，核对差异后点“确认整版替换”。";
        TokenBox.TextChanged += (_, _) => AutoPreview();
        NavigationVersionBox.TextChanged += (_, _) => AutoPreview();
        OriginCombo.SelectionChanged += (_, _) => AutoPreview();
        DestinationCombo.SelectionChanged += (_, _) => AutoPreview();
    }

    private void StartDraftButton_Click(object sender, RoutedEventArgs e)
    {
        if (!TryReadAirportIds(out var origin, out var destination))
            return;
        if (_workspace.HasDraft
            && MessageBox.Show(
                Window.GetWindow(this),
                "新建草稿会丢弃当前窗口内的草稿，是否继续？",
                "新建手动草稿",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        try
        {
            _workspace.CreateInitialDraft(
                origin,
                destination,
                NavigationVersionBox.Text,
                TokenBox.Text);
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException
            or NotSupportedException)
        {
            StatusText.Text = $"无法新建草稿：{error.Message}";
            return;
        }

        ClearPendingReview();
        WaypointPositionBox.Text = (_workspace.CurrentDraft!.Waypoints.Count + 1)
            .ToString(CultureInfo.InvariantCulture);
        WaypointLabelBox.Text = string.Empty;
        WaypointViaBox.Text = string.Empty;
        RefreshCurrentDraft();
        SetDraftButtons();
        StatusText.Text =
            "已新建窗口内草稿。它仍是未解析手动输入，尚未替换任何活动飞行计划。";
    }

    private void AutoPreview()
    {
        if (_workspace.HasDraft)
            PreviewButton_Click(this, new RoutedEventArgs());
    }

    private void PreviewButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_workspace.HasDraft)
        {
            StatusText.Text = "请先新建草稿，再预览修改。";
            return;
        }
        if (!TryReadAirportIds(out var origin, out var destination))
            return;

        ClearPendingReview();
        try
        {
            var review = _workspace.PreviewEdit(
                origin,
                destination,
                NavigationVersionBox.Text,
                TokenBox.Text);
            _pendingReview = review;
            _pendingSignature = CurrentSignature();
            ReviewBox.Text = FormatReview(review);
            ConfirmButton.IsEnabled = review.HasChanges;
            StatusText.Text = review.HasChanges
                ? "已生成按输入位置对照的差异；核对后点击“确认整版替换”。确认前不会改变当前草稿。"
                : "输入与当前草稿相同，没有变化，无需替换。";
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException
            or NotSupportedException)
        {
            _pendingReview = null;
            _pendingSignature = string.Empty;
            ReviewBox.Text = $"预览失败：{error.Message}";
            ConfirmButton.IsEnabled = false;
            StatusText.Text = "输入无效，当前草稿保持不变。";
        }
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        if (_pendingReview is not { } review)
        {
            StatusText.Text = "请先生成修改预览。";
            return;
        }
        if (!TryReadAirportIds(out var origin, out var destination))
        {
            ClearPendingReview();
            return;
        }

        var before = _pendingSignature;
        var after = CurrentSignature();
        if (!string.Equals(before, after, StringComparison.Ordinal))
        {
            ClearPendingReview();
            StatusText.Text = "输入在预览后已改变，请重新预览修改；当前草稿未替换。";
            return;
        }

        try
        {
            if (!_workspace.Commit(review))
            {
                ClearPendingReview();
                StatusText.Text = "草稿已变化或没有可提交差异，当前草稿未替换。";
                return;
            }
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException
            or NotSupportedException)
        {
            ClearPendingReview();
            StatusText.Text = $"无法替换草稿：{error.Message}";
            return;
        }

        ClearPendingReview();
        RefreshCurrentDraft();
        SetDraftButtons();
        StatusText.Text =
            $"已整体替换窗口内草稿（版本 {_workspace.CurrentRevision}）；没有写模拟器、电台或活动飞行计划。";
    }

    private void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_workspace.HasDraft)
            return;
        ClearPendingReview();
        LoadDraftIntoFields(_workspace.CurrentDraft!);
        StatusText.Text = "已恢复为当前草稿，未提交的输入已丢弃。";
    }

    private void ReadWaypointButton_Click(object sender, RoutedEventArgs e)
    {
        if (!_workspace.HasDraft)
        {
            StatusText.Text = "请先新建草稿，再读取航点。";
            return;
        }
        if (!TryReadWaypointPosition(out var position))
            return;
        var draft = _workspace.CurrentDraft!;
        if (position < 1 || position > draft.Waypoints.Count)
        {
            StatusText.Text = $"当前草稿只有 {draft.Waypoints.Count} 个航点，位置 {position} 超出范围。";
            return;
        }
        var waypoint = draft.Waypoints[position - 1];
        WaypointLabelBox.Text = waypoint.Label;
        WaypointViaBox.Text = waypoint.Via ?? string.Empty;
        StatusText.Text = $"已读取当前草稿第 {position} 个航点；修改字段后可插入、替换或移动。";
    }

    private void InsertWaypointButton_Click(object sender, RoutedEventArgs e) =>
        PreviewWaypointEdit(
            position => _workspace.PreviewInsertWaypoint(position, WaypointLabelBox.Text, WaypointViaBox.Text),
            requireLabel: true);

    private void ReplaceWaypointButton_Click(object sender, RoutedEventArgs e) =>
        PreviewWaypointEdit(
            position => _workspace.PreviewReplaceWaypoint(position, WaypointLabelBox.Text, WaypointViaBox.Text),
            requireLabel: true);

    private void RemoveWaypointButton_Click(object sender, RoutedEventArgs e) =>
        PreviewWaypointEdit(
            position => _workspace.PreviewRemoveWaypoint(position),
            requireLabel: false);

    private void MoveWaypointUpButton_Click(object sender, RoutedEventArgs e) =>
        PreviewWaypointMove(-1);

    private void MoveWaypointDownButton_Click(object sender, RoutedEventArgs e) =>
        PreviewWaypointMove(1);

    private void PreviewWaypointEdit(Func<int, ManualRouteDraftEditor.Review?> preview, bool requireLabel)
    {
        if (!_workspace.HasDraft)
        {
            StatusText.Text = "请先新建草稿，再编辑航点。";
            return;
        }
        if (!TryReadWaypointPosition(out var position))
            return;
        if (requireLabel && string.IsNullOrWhiteSpace(WaypointLabelBox.Text))
        {
            StatusText.Text = "请填写航点标签。";
            return;
        }
        ClearPendingReview();
        try
        {
            ApplyWaypointReview(preview(position));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException
            or NotSupportedException)
        {
            ConfirmButton.IsEnabled = false;
            StatusText.Text = $"无法生成航点修改：{error.Message}";
        }
    }

    private void PreviewWaypointMove(int delta)
    {
        if (!_workspace.HasDraft)
        {
            StatusText.Text = "请先新建草稿，再编辑航点。";
            return;
        }
        if (!TryReadWaypointPosition(out var position))
            return;
        var count = _workspace.CurrentDraft!.Waypoints.Count;
        if (position < 1 || position > count)
        {
            StatusText.Text = $"航点位置必须在 1 到 {count} 之间。";
            return;
        }
        var target = position + delta;
        if (target < 1)
        {
            StatusText.Text = "第一个航点无法再上移。";
            return;
        }
        if (target > count)
        {
            StatusText.Text = "最后一个航点无法再下移。";
            return;
        }
        ClearPendingReview();
        try
        {
            ApplyWaypointReview(_workspace.PreviewMoveWaypoint(position, target));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException
            or NotSupportedException)
        {
            ConfirmButton.IsEnabled = false;
            StatusText.Text = $"无法生成航点修改：{error.Message}";
        }
    }

    private void ApplyWaypointReview(ManualRouteDraftEditor.Review? review)
    {
        if (review is null)
        {
            ConfirmButton.IsEnabled = false;
            StatusText.Text = "当前草稿已变化，请重新载入后再试。";
            return;
        }
        LoadDraftIntoFields(review.Proposed);
        _pendingReview = review;
        _pendingSignature = CurrentSignature();
        ReviewBox.Text = FormatReview(review);
        ConfirmButton.IsEnabled = review.HasChanges;
        StatusText.Text = review.HasChanges
            ? "已生成航点级候选并填入输入框；核对“修改预览”后点击“确认整版替换”。确认前当前草稿不变。"
            : "该操作没有改变航点，无需替换。";
    }

    private bool TryReadWaypointPosition(out int position)
    {
        if (!int.TryParse(WaypointPositionBox.Text.Trim(), NumberStyles.None,
                CultureInfo.InvariantCulture, out position))
        {
            StatusText.Text = "请输入从 1 开始的整数航点位置。";
            return false;
        }
        return true;
    }

    private bool TryReadAirportIds(out string origin, out string destination)
    {
        origin = (OriginCombo.SelectedItem as HostManualAirportChoice)?.Id ?? string.Empty;
        destination = (DestinationCombo.SelectedItem as HostManualAirportChoice)?.Id ?? string.Empty;
        if (origin.Length == 0 || destination.Length == 0)
        {
            StatusText.Text = "请选择起飞机场和到达机场。";
            return false;
        }
        return true;
    }

    private void LoadDraftIntoFields(ManualRouteDraft draft)
    {
        OriginCombo.SelectedItem = _workspace.Airports
            .FirstOrDefault(choice => string.Equals(choice.Id, draft.OriginAirportId, StringComparison.Ordinal));
        DestinationCombo.SelectedItem = _workspace.Airports
            .FirstOrDefault(choice => string.Equals(choice.Id, draft.DestinationAirportId, StringComparison.Ordinal));
        NavigationVersionBox.Text = draft.ClaimedNavigationVersion;
        var tokens = new List<string>();
        foreach (var waypoint in draft.Waypoints)
        {
            if (!string.IsNullOrEmpty(waypoint.Via))
                tokens.Add($"via:{waypoint.Via}");
            tokens.Add(waypoint.Label);
        }
        TokenBox.Text = string.Join(" ", tokens);
        WaypointPositionBox.Text = (draft.Waypoints.Count + 1)
            .ToString(CultureInfo.InvariantCulture);
        WaypointLabelBox.Text = string.Empty;
        WaypointViaBox.Text = string.Empty;
    }

    private string CurrentSignature() =>
        Signature(
            (OriginCombo.SelectedItem as HostManualAirportChoice)?.Id ?? string.Empty,
            (DestinationCombo.SelectedItem as HostManualAirportChoice)?.Id ?? string.Empty,
            NavigationVersionBox.Text,
            TokenBox.Text);

    private void RefreshCurrentDraft()
    {
        var draft = _workspace.CurrentDraft;
        if (draft is null)
        {
            CurrentDraftBox.Text = "尚未新建草稿。";
            return;
        }

        var text = new StringBuilder();
        text.AppendLine($"草稿版本：{_workspace.CurrentRevision}（仅本窗口内存）");
        text.AppendLine($"来源：{draft.Source}；已解析：{draft.IsResolved}");
        text.AppendLine($"机场目录：{draft.CatalogId} / {draft.CatalogVersion}");
        text.AppendLine($"起飞机场：{draft.OriginAirportId}");
        text.AppendLine($"到达机场：{draft.DestinationAirportId}");
        text.AppendLine($"声明导航版本：{draft.ClaimedNavigationVersion}");
        text.AppendLine($"航点数：{draft.Waypoints.Count}");
        text.AppendLine();
        foreach (var waypoint in draft.Waypoints)
        {
            text.AppendLine(
                $"{waypoint.Position,3}. {waypoint.Label}（第 {waypoint.Occurrence} 次出现）" +
                (string.IsNullOrEmpty(waypoint.Via) ? string.Empty : $" 入向航路 via:{waypoint.Via}"));
        }
        CurrentDraftBox.Text = text.ToString();
    }

    private static string FormatReview(ManualRouteDraftEditor.Review review)
    {
        var text = new StringBuilder();
        text.AppendLine($"基线草稿版本：{review.Baseline.Revision}");
        text.AppendLine();
        if (review.OriginChanged)
            text.AppendLine(
                $"起飞机场：{review.Baseline.Draft.OriginAirportId} → {review.Proposed.OriginAirportId}");
        if (review.DestinationChanged)
            text.AppendLine(
                $"到达机场：{review.Baseline.Draft.DestinationAirportId} → {review.Proposed.DestinationAirportId}");
        if (review.ClaimedNavigationVersionChanged)
            text.AppendLine(
                $"导航版本：{review.Baseline.Draft.ClaimedNavigationVersion} → {review.Proposed.ClaimedNavigationVersion}");
        if (review.WaypointChanges.Count == 0)
        {
            text.AppendLine("航点无变化。");
        }
        else
        {
            text.AppendLine("航点按输入位置对照（不是导航点等价匹配）：");
            foreach (var change in review.WaypointChanges)
            {
                var before = FormatWaypoint(change.Before);
                var after = FormatWaypoint(change.After);
                text.AppendLine($"{change.Position,3}. {before} → {after}");
            }
        }
        if (!review.HasChanges)
            text.AppendLine("整体没有变化。");
        return text.ToString();
    }

    private static string FormatWaypoint(ManualWaypoint? waypoint) =>
        waypoint is null
            ? "（无）"
            : $"{waypoint.Label}（第 {waypoint.Occurrence} 次出现）" +
              (string.IsNullOrEmpty(waypoint.Via) ? string.Empty : $" via:{waypoint.Via}");

    private static string Signature(
        string origin,
        string destination,
        string navigationVersion,
        string? tokenText) =>
        string.Join(
            "\u001f",
            origin,
            destination,
            navigationVersion,
            string.Join(" ", HostManualRouteWorkspace.SplitTokens(tokenText)));

    private void ClearPendingReview()
    {
        _pendingReview = null;
        _pendingSignature = string.Empty;
        ConfirmButton.IsEnabled = false;
    }

    private void SetDraftButtons()
    {
        var hasDraft = _workspace.HasDraft;
        PreviewButton.IsEnabled = hasDraft;
        RestoreButton.IsEnabled = hasDraft;
        ReadWaypointButton.IsEnabled = hasDraft;
        InsertWaypointButton.IsEnabled = hasDraft;
        ReplaceWaypointButton.IsEnabled = hasDraft;
        RemoveWaypointButton.IsEnabled = hasDraft;
        MoveWaypointUpButton.IsEnabled = hasDraft;
        MoveWaypointDownButton.IsEnabled = hasDraft;
        ConfirmButton.IsEnabled = _pendingReview is { HasChanges: true };
    }
}
