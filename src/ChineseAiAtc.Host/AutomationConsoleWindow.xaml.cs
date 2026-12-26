using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class AutomationConsoleWindow : Window
{
    private readonly HostAutomationConsoleWorkspace _console;
    private readonly HostSessionWorkspace _sessions;
    private bool _loading;

    public AutomationConsoleWindow(
        HostAutomationConsoleWorkspace console,
        HostSessionWorkspace sessions,
        string? preferredAircraftKey = null)
    {
        InitializeComponent();
        _console = console;
        _sessions = sessions;

        _loading = true;
        ActionCombo.ItemsSource = HostAutomationConsoleWorkspace.Actions
            .Select(action => new ActionChoice(
                action, HostAutomationConsoleWorkspace.Label(action)))
            .ToList();
        ActionCombo.SelectedIndex = 0;
        _loading = false;
        LoadSessions(preferredAircraftKey);
        UpdateActionControls();
    }

    private void LoadSessions(string? preferredAircraftKey)
    {
        var choices = _sessions.Sessions
            .Select(summary => new AircraftChoice(
                summary.AircraftKey, $"{summary.Callsign}（{summary.AircraftKey}）"))
            .ToList();
        if (choices.Count == 0)
            choices.Add(new AircraftChoice(string.Empty, "（无会话）"));
        AircraftCombo.ItemsSource = choices;
        AircraftCombo.SelectedItem =
            choices.FirstOrDefault(choice => choice.Key == preferredAircraftKey) ?? choices[0];
    }

    private void RefreshSessionsButton_Click(object sender, RoutedEventArgs e)
    {
        var previous = (AircraftCombo.SelectedItem as AircraftChoice)?.Key;
        LoadSessions(previous);
    }

    private void ActionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        UpdateActionControls();

    private void UpdateActionControls()
    {
        if (_loading || ActionCombo.SelectedItem is not ActionChoice choice)
            return;
        ManualCheckBox.IsEnabled = HostAutomationConsoleWorkspace.SupportsManual(choice.Action);
        if (!ManualCheckBox.IsEnabled)
            ManualCheckBox.IsChecked = false;
        HintText.Text = HostAutomationConsoleWorkspace.PayloadHint(choice.Action);
    }

    private void ExecuteButton_Click(object sender, RoutedEventArgs e)
    {
        if (AircraftCombo.SelectedItem is not AircraftChoice aircraft
            || ActionCombo.SelectedItem is not ActionChoice choice)
        {
            ResultBox.Text = "未选择航空器会话或动作。";
            return;
        }
        var result = _console.Execute(
            aircraft.Key,
            choice.Action,
            ManualCheckBox.IsChecked == true,
            PayloadBox.Text);
        ResultBox.Text = (result.Processed ? "已调用协调器（离线）" : "未执行")
            + Environment.NewLine + result.Message
            + Environment.NewLine + result.Output;
    }

    private sealed record AircraftChoice(string Key, string Label)
    {
        public override string ToString() => Label;
    }

    private sealed record ActionChoice(
        HostAutomationConsoleAction Action, string Label)
    {
        public override string ToString() => Label;
    }
}
