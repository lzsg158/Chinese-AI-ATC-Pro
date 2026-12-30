using System.IO;
using System.Windows;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>Optional cloud backup: export local flight records to an operator-selected folder and
/// restore validated exports. No cloud provider client or sync confirmation is implemented here.</summary>
public partial class CloudBackupWindow : Window
{
    private readonly HostCloudBackupWorkspace _workspace;

    public CloudBackupWindow() : this(null)
    {
    }

    /// <summary>PC-16: share the main window's backup workspace/settings when supplied.</summary>
    public CloudBackupWindow(HostCloudBackupWorkspace? workspace)
    {
        InitializeComponent();
        _workspace = workspace ?? new HostCloudBackupWorkspace(
            HostCloudBackupWorkspace.DefaultFlightsDirectory,
            HostCloudBackupWorkspace.DefaultDataDirectory);
        LoadSettings();
    }

    private void LoadSettings()
    {
        BackupDirectoryBox.Text = _workspace.Settings.BackupDirectory;
        EnabledCheckBox.IsChecked = _workspace.Settings.Enabled;
        KeepBox.Text = _workspace.Settings.KeepPerFlight.ToString();
        StatusText.Text = _workspace.LoadStatus;
        AppendLog(_workspace.LoadStatus);
        _ = RefreshBackupsAsync();
    }

    private void AppendLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;
        LogBox.AppendText(message + Environment.NewLine);
        LogBox.ScrollToEnd();
    }

    private async Task RefreshBackupsAsync()
    {
        try
        {
            var names = await _workspace.ListBackupsAsync();
            BackupsList.ItemsSource = names;
            StatusText.Text = $"备份目录可列出 {names.Count} 个备份文件。";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                           or ArgumentException or NotSupportedException)
        {
            StatusText.Text = "无法列出备份目录。";
        }
    }

    private CloudBackupSettings ReadSettings()
    {
        var keep = int.TryParse(KeepBox.Text.Trim(), out var parsed)
            ? parsed
            : 0;
        return new CloudBackupSettings
        {
            Enabled = EnabledCheckBox.IsChecked == true,
            BackupDirectory = BackupDirectoryBox.Text.Trim(),
            KeepPerFlight = keep
        };
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var error = _workspace.SaveSettings(ReadSettings());
        StatusText.Text = error ?? "已保存备份设置。";
        AppendLog(StatusText.Text);
        _ = RefreshBackupsAsync();
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => _ = RefreshBackupsAsync();

    private async void BackupAllButton_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("开始备份全部本地航班...");
        try
        {
            var result = await _workspace.BackupAllAsync();
            StatusText.Text = result.Message;
            AppendLog(result.Message);
            foreach (var item in result.Results)
                AppendLog($"{item.FlightId}: {(item.Succeeded ? "成功" : "失败")} {item.Message}");
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                           or ArgumentException or NotSupportedException)
        {
            StatusText.Text = "备份过程发生错误；本地记录未改动。";
        }
        await RefreshBackupsAsync();
    }

    private async void BackupFlightButton_Click(object sender, RoutedEventArgs e)
    {
        var flightId = FlightIdBox.Text.Trim();
        if (flightId.Length == 0)
        {
            StatusText.Text = "请输入航班 ID。";
            return;
        }
        var result = await _workspace.BackupFlightAsync(flightId);
        StatusText.Text = result.Message;
        AppendLog($"{flightId}: {(result.Succeeded ? "成功" : "失败")} {result.Message}");
        await RefreshBackupsAsync();
    }

    private async void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        if (BackupsList.SelectedItem is not string remoteName)
        {
            StatusText.Text = "请先在列表中选择一个备份文件。";
            return;
        }
        var destination = RestorePathBox.Text.Trim();
        if (destination.Length == 0)
        {
            StatusText.Text = "请填写恢复目标文件路径（不能位于原始航班记录目录内）。";
            return;
        }
        var result = await _workspace.RestoreAsync(remoteName, destination);
        StatusText.Text = result.Message;
        AppendLog(result.Message + (result.LocalPath is null ? string.Empty : " -> " + result.LocalPath));
    }
}
