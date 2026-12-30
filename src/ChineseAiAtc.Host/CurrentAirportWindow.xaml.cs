using System.Windows;
using System.Windows.Threading;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class CurrentAirportWindow : Window
{
    private readonly HostCurrentAirportWorkspace _workspace;
    private readonly DispatcherTimer _refreshTimer;

    public CurrentAirportWindow(HostCurrentAirportWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        InitializeComponent();
        _workspace = workspace;
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _refreshTimer.Tick += (_, _) => Render();
        Loaded += (_, _) =>
        {
            Render();
            _refreshTimer.Start();
        };
        Closed += (_, _) => _refreshTimer.Stop();
    }

    private void Render()
    {
        var observation = _workspace.Current;
        AirportHeadlineText.Text = observation.IsIdentified
            ? $"当前机场：{observation.MatchedIcao} · {observation.AirportName}（项目机场 {observation.AirportRecordId}）"
            : "当前机场：未识别";
        AirportDetailText.Text = observation.Message;
        AirportDataCountText.Text =
            $"项目原创数据：席位 {observation.Positions.Count} · 区调 {observation.Sectors.Count} · " +
            $"交接路线 {observation.Routes.Count}（识别后自动加载；不自动切换当前活动席位或 COM 频率）\n" +
            $"映射来源：{_workspace.MappingSource}";
        PositionsGrid.ItemsSource = observation.Positions;
        SectorsGrid.ItemsSource = observation.Sectors;
        RoutesGrid.ItemsSource = observation.Routes;
    }
    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        var visible = AdvancedModeCheckBox.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        PositionIdColumn.Visibility = visible;
        SectorIdColumn.Visibility = visible;
        RouteIdColumn.Visibility = visible;
    }

}
