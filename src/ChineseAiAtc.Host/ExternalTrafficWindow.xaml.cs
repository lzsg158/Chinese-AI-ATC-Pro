using System.Windows;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class ExternalTrafficWindow : Window
{
    private readonly HostExternalFlightWorkspace _workspace;

    public ExternalTrafficWindow(HostExternalFlightWorkspace? workspace = null)
    {
        InitializeComponent();
        _workspace = workspace ?? new HostExternalFlightWorkspace();
        RefreshView();
    }

    public HostExternalFlightWorkspace Workspace => _workspace;

    public void RefreshView()
    {
        var view = _workspace.View;
        LegendText.Text = view.LegendText;
        SeparateLaneLegendText.Text = view.SeparateLaneLegendText;
        SourceText.Text = string.IsNullOrWhiteSpace(view.SourceId)
            ? "—"
            : $"{view.SourceLabel}（{view.SourceId}）";
        ObservedAtText.Text = view.ObservedAtText;
        StatusText.Text = view.StatusText;
        ExternalTrafficGrid.ItemsSource = view.Targets;
        CountsText.Text = view.IsConnected
            ? $"有效目标 {view.Targets.Count}，无效 {view.InvalidTargetCount}，重复 {view.DuplicateTargetCount}。"
            : "未连接外部来源，未显示目标。";
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
