using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.Win32;

namespace ChineseAiAtc.Host;

public partial class AirportMapWindow : Window
{
    private readonly HostAirportMapWorkspace _workspace;
    private AirportMapViewResult? _map;
    private bool _suppressLayerEvents;

    public AirportMapWindow(
        HostAirportMapWorkspace workspace,
        Func<HostCurrentAirportObservation?>? currentAirportProvider = null)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        InitializeComponent();
        _workspace = workspace;
        // Automatic load attempt on open, using the existing current-airport
        // identification. No bundled reliable geometry source exists yet,
        // so report that honestly instead of drawing a shell map.
        var current = currentAirportProvider?.Invoke();
        StatusText.Text = current is { IsIdentified: true }
            ? $"当前机场已识别：{current.AirportName ?? current.MatchedIcao ?? current.AirportRecordId}。" +
              "动态机场识别及设施加载等待 PC-01 正式接口，地图未自动加载；可在高级模式中选择手工请求文件。"
            : "尚未识别当前机场：请先连接 MSFS 2024 并进入飞行。" +
              "动态机场识别及设施加载等待 PC-01 正式接口，地图未自动加载；可在高级模式中选择手工请求文件。";
    }

    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        var visible = AdvancedModeCheckBox.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
        RequestPanel.Visibility = visible;
        EvaluationPanel.Visibility = visible;
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择机场地图请求 JSON",
            Filter = "JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == true)
            RequestPathTextBox.Text = dialog.FileName;
    }

    private void RenderButton_Click(object sender, RoutedEventArgs e)
    {
        DateTimeOffset? evaluationTime = null;
        var timeText = EvaluationTimeTextBox.Text.Trim();
        if (timeText.Length > 0)
        {
            if (!DateTimeOffset.TryParse(timeText, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out var parsed))
            {
                StatusText.Text = "评估时间格式无效；请使用 UTC 时间，例如 2026-12-26T00:00:00Z。";
                return;
            }
            evaluationTime = parsed.ToUniversalTime();
        }

        var result = _workspace.PreviewFile(RequestPathTextBox.Text, evaluationTime);
        if (!result.Succeeded || result.Map is null)
        {
            _map = null;
            MapCanvas.Children.Clear();
            DetailsTextBox.Text = string.Empty;
            StatusText.Text = result.Message;
            return;
        }

        _map = result.Map;
        ApplyLayerVisibility();
        DrawMap();
        StatusText.Text = result.Message;
    }

    private void ApplyLayerVisibility()
    {
        if (_map is null)
            return;
        _suppressLayerEvents = true;
        try
        {
            foreach (var layer in _map.Layers)
            {
                var checkBox = CheckBoxFor(layer.Layer);
                if (checkBox is not null)
                    checkBox.IsChecked = layer.Visible;
            }
        }
        finally
        {
            _suppressLayerEvents = false;
        }
    }

    private void LayerCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressLayerEvents || _map is null)
            return;
        DrawMap();
    }

    private CheckBox? CheckBoxFor(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => RunwayLayerCheckBox,
        AirportMapLayerKind.Taxiways => TaxiwayLayerCheckBox,
        AirportMapLayerKind.Aprons => ApronLayerCheckBox,
        AirportMapLayerKind.Stands => StandLayerCheckBox,
        _ => null
    };

    private void DrawMap()
    {
        if (_map is null)
            return;
        MapCanvas.Children.Clear();
        var all = _map.Layers.SelectMany(l => l.Features).ToArray();
        var plottable = all.Where(f => f.EastMm is not null && f.NorthMm is not null).ToArray();
        if (plottable.Length == 0)
        {
            MapCanvas.Width = 960;
            MapCanvas.Height = 560;
            DetailsTextBox.Text = BuildDetails(_map, all, plottable);
            return;
        }

        var minX = plottable.Min(f => f.EastMm!.Value);
        var maxX = plottable.Max(f => f.EastMm!.Value);
        var minY = plottable.Min(f => f.NorthMm!.Value);
        var maxY = plottable.Max(f => f.NorthMm!.Value);
        var rangeX = Math.Max(1.0, maxX - minX);
        var rangeY = Math.Max(1.0, maxY - minY);
        const double pad = 90;
        double pxPerMm;
        if (_map.ZoomLevel is { } zoom)
        {
            pxPerMm = 0.0003 * Math.Pow(2, zoom - 15);
        }
        else
        {
            pxPerMm = Math.Min((960 - 2 * pad) / rangeX, (560 - 2 * pad) / rangeY);
            if (!double.IsFinite(pxPerMm) || pxPerMm <= 0)
                pxPerMm = 0.0005;
        }

        var width = Math.Max(400, Math.Ceiling(rangeX * pxPerMm) + 2 * pad);
        var height = Math.Max(400, Math.Ceiling(rangeY * pxPerMm) + 2 * pad);
        MapCanvas.Width = width;
        MapCanvas.Height = height;
        var centerX = (minX + maxX) / 2.0;
        var centerY = (minY + maxY) / 2.0;

        foreach (var layer in _map.Layers)
        {
            var checkBox = CheckBoxFor(layer.Layer);
            if (checkBox is null || checkBox.IsChecked != true)
                continue;
            foreach (var feature in layer.Features)
            {
                if (feature.EastMm is { } east && feature.NorthMm is { } north)
                {
                    var x = width / 2 + (east - centerX) * pxPerMm;
                    var y = height / 2 - (north - centerY) * pxPerMm;
                    DrawFeature(feature, x, y);
                }
            }
        }

        DetailsTextBox.Text = BuildDetails(_map, all, plottable);
    }

    private void DrawFeature(AirportMapFeatureRecord feature, double x, double y)
    {
        var fill = LayerBrush(feature.Layer);
        var marker = new Ellipse
        {
            Width = 10,
            Height = 10,
            Fill = fill,
            Stroke = Brushes.White,
            StrokeThickness = 1,
            ToolTip = BuildFeatureTooltip(feature)
        };
        Canvas.SetLeft(marker, x - 5);
        Canvas.SetTop(marker, y - 5);
        MapCanvas.Children.Add(marker);

        var label = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(feature.Name) ? feature.FeatureId ?? "(未命名)" : feature.Name,
            FontSize = 11,
            Foreground = fill,
            ToolTip = BuildFeatureTooltip(feature)
        };
        Canvas.SetLeft(label, x + 8);
        Canvas.SetTop(label, y - 8);
        MapCanvas.Children.Add(label);
    }

    private static string BuildFeatureTooltip(AirportMapFeatureRecord feature) =>
        $"{(string.IsNullOrWhiteSpace(feature.Name) ? feature.FeatureId : feature.Name)}" +
        $"\n图层：{LayerName(feature.Layer)}" +
        $"\n东向/北向：{feature.EastMm} / {feature.NorthMm} mm" +
        $"\n来源：{feature.Source}" +
        $"\n观测时间(UTC)：{feature.ObservedAtUtc:O}";

    private static string BuildDetails(
        AirportMapViewResult map, IReadOnlyList<AirportMapFeatureRecord> all,
        IReadOnlyList<AirportMapFeatureRecord> plottable)
    {
        var text = new StringBuilder();
        text.AppendLine($"状态：{map.Status}；要素总数 {all.Count}，其中可绘制 {plottable.Count}。");
        text.AppendLine("坐标系：东向/北向（mm）；上方为北；仅离线查看，不是滑行许可。");
        text.AppendLine();
        text.AppendLine("图层：");
        foreach (var layer in map.Layers)
        {
            var reliable = layer.Features.Count(f => f.EastMm is not null && f.NorthMm is not null);
            text.Append($"  - {LayerName(layer.Layer)}：{(layer.Visible ? "显示" : "不显示")}，");
            text.AppendLine($"要素 {layer.Features.Count}（可绘制 {reliable}）{(layer.Note.Length > 0 ? "；" + layer.Note : string.Empty)}");
        }

        var unplotted = all.Where(f => f.EastMm is null || f.NorthMm is null).ToArray();
        text.AppendLine();
        text.AppendLine($"无可靠坐标未绘制（{unplotted.Length}）：");
        if (unplotted.Length == 0)
            text.AppendLine("  （无）");
        else
            foreach (var feature in unplotted)
                text.AppendLine($"  - {DisplayName(feature)}（{LayerName(feature.Layer)}）：{feature.Source ?? "未标明来源"}");

        text.AppendLine();
        text.AppendLine($"地图问题（{map.Issues.Count}）：");
        if (map.Issues.Count == 0)
            text.AppendLine("  （无）");
        else
            foreach (var issue in map.Issues)
                text.AppendLine($"  - {issue.Code}：{issue.Message}");

        text.AppendLine();
        text.AppendLine("要素清单：");
        foreach (var feature in all)
            text.AppendLine($"  - {DisplayName(feature)} | {LayerName(feature.Layer)} | " +
                $"E={feature.EastMm?.ToString() ?? "缺"} N={feature.NorthMm?.ToString() ?? "缺"} | " +
                $"{feature.Source ?? "未标明来源"} | {feature.ObservedAtUtc:O}");
        return text.ToString();
    }

    private static string DisplayName(AirportMapFeatureRecord feature) =>
        string.IsNullOrWhiteSpace(feature.Name)
            ? (string.IsNullOrWhiteSpace(feature.FeatureId) ? "(未命名)" : feature.FeatureId)
            : feature.Name;

    private static string LayerName(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => "跑道",
        AirportMapLayerKind.Taxiways => "滑行道",
        AirportMapLayerKind.Aprons => "机坪",
        AirportMapLayerKind.Stands => "机位",
        _ => "未知"
    };

    private static Brush LayerBrush(AirportMapLayerKind layer) => layer switch
    {
        AirportMapLayerKind.Runways => Brushes.Firebrick,
        AirportMapLayerKind.Taxiways => Brushes.DarkGoldenrod,
        AirportMapLayerKind.Aprons => Brushes.SteelBlue,
        AirportMapLayerKind.Stands => Brushes.SeaGreen,
        _ => Brushes.Gray
    };

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
