using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class TtsSettingsWindow : Window
{
    private readonly HostDoubaoTtsSettingsWorkspace _workspace;

    public TtsSettingsWindow()
        : this(new HostDoubaoTtsSettingsWorkspace(HostDoubaoTtsSettingsWorkspace.DefaultFilePath))
    {
    }

    internal TtsSettingsWindow(HostDoubaoTtsSettingsWorkspace workspace)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        InitializeComponent();
        Loaded += Window_Loaded;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var result = _workspace.Load();
        if (result.IsLoaded && result.Settings is not null)
        {
            ApplySettings(result.Settings);
            StatusText.Text = result.Message;
            return;
        }

        EndpointBox.Text = DoubaoTtsSettings.DefaultEndpoint;
        VoiceTypesBox.Text = string.Empty;
        ApiKeyEnvBox.Text = DoubaoTtsSettings.DefaultApiKeyEnvironmentVariable;
        AuthModeCombo.SelectedIndex = 0;
        UpdateCredentialText(null);
        StatusText.Text = result.Message;
    }

    private void ApplySettings(DoubaoTtsSettings settings)
    {
        EndpointBox.Text = settings.Endpoint;
        ResourceIdBox.Text = settings.ResourceId;
        VoiceTypesBox.Text = string.Join(Environment.NewLine, settings.AuthorizedVoiceTypes ?? Array.Empty<string>());
        ApiKeyEnvBox.Text = settings.ApiKeyEnvironmentVariable;
        AppKeyEnvBox.Text = settings.AppKeyEnvironmentVariable;
        AccessKeyEnvBox.Text = settings.AccessKeyEnvironmentVariable;
        AuthModeCombo.SelectedIndex = settings.AuthMode == DoubaoTtsAuthMode.AppKeyAndAccessKey ? 1 : 0;
        UpdateCredentialText(settings);
    }

    private void AuthModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ApiKeyEnvBox is null || AppKeyEnvBox is null || AccessKeyEnvBox is null)
            return;
        var legacy = AuthModeCombo.SelectedIndex == 1;
        ApiKeyEnvBox.IsEnabled = !legacy;
        AppKeyEnvBox.IsEnabled = legacy;
        AccessKeyEnvBox.IsEnabled = legacy;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var settings = BuildSettings();
        var result = _workspace.Save(settings);
        StatusText.Text = result.Message;
        if (!result.IsSaved)
            return;

        UpdateCredentialText(settings);
        StatusText.Text += " 请关闭并重新启动软件应用语音配置。";
    }

    private void AssignmentsButton_Click(object sender, RoutedEventArgs e)
    {
        var settings = BuildSettings();
        var issues = DoubaoTtsSettingsValidator.Validate(settings);
        if (issues.Count > 0)
        {
            StatusText.Text = "请先修正当前设置：" + string.Join("；", issues);
            return;
        }
        var saved = _workspace.Save(settings);
        if (!saved.IsSaved)
        {
            StatusText.Text = saved.Message;
            return;
        }

        var window = new TtsVoiceAssignmentsWindow(_workspace, settings) { Owner = this };
        if (window.ShowDialog() != true)
            return;

        var loaded = _workspace.Load();
        if (loaded.IsLoaded && loaded.Settings is not null)
            ApplySettings(loaded.Settings);
        StatusText.Text = "已保存分角色/席位音色分配；重启软件应用，实际音色与播放仍需验证。";
    }

    private DoubaoTtsSettings BuildSettings() => new()
    {
        Endpoint = EndpointBox.Text.Trim(),
        ResourceId = ResourceIdBox.Text.Trim(),
        AuthMode = AuthModeCombo.SelectedIndex == 1
            ? DoubaoTtsAuthMode.AppKeyAndAccessKey
            : DoubaoTtsAuthMode.ApiKey,
        ApiKeyEnvironmentVariable = ApiKeyEnvBox.Text.Trim(),
        AppKeyEnvironmentVariable = AppKeyEnvBox.Text.Trim(),
        AccessKeyEnvironmentVariable = AccessKeyEnvBox.Text.Trim(),
        AuthorizedVoiceTypes = VoiceTypesBox.Text
            .Split(new[] { '\r', '\n', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray()
    };

    private void UpdateCredentialText(DoubaoTtsSettings? settings)
    {
        if (settings is null || DoubaoTtsSettingsValidator.Validate(settings).Count > 0)
        {
            CredentialText.Text = "凭据状态：设置尚未通过校验，不检查环境变量。";
            return;
        }

        var presence = _workspace.CheckCredentialPresence(settings);
        CredentialText.Text = presence.Count == 0
            ? "凭据状态：未配置环境变量名称。"
            : "凭据状态：" + string.Join("；", presence.Select(p =>
                $"{p.EnvironmentVariable}：{(p.IsSet ? "已设置" : "未设置")}（值不显示）"));

        var status = DoubaoTtsStatusEvaluator.Evaluate(settings, presence.Count > 0 && presence.All(p => p.IsSet));
        ServiceStatusText.Text = "服务状态：" + status.Message;
    }
    private void AdvancedModeCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (AdvancedModeCheckBox is null || TechnicalRow1 is null || TechnicalRow7 is null) return;
        var visible = AdvancedModeCheckBox.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
        TechnicalRow1.Visibility = visible;
        TechnicalRow2.Visibility = visible;
        TechnicalRow3.Visibility = visible;
        TechnicalRow4.Visibility = visible;
        TechnicalRow5.Visibility = visible;
        TechnicalRow6.Visibility = visible;
        TechnicalRow7.Visibility = visible;
    }

}
