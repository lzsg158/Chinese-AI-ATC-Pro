using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class AudioSettingsWindow : Window
{
    private static readonly AudioRole[] RoleValues = Enum.GetValues<AudioRole>();
    private static readonly string[] RoleLabels =
    [
        "ATC 管制员",
        "副驾驶",
        "机长",
        "乘务长",
        "客舱乘务员",
        "系统警报",
        "ATIS",
        "试听",
        "候机楼广播"
    ];

    private readonly HostAudioSettingsWorkspace _workspace;
    private bool _loading;

    public AudioSettingsWindow(HostAudioSettingsWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        InitializeComponent();
        _workspace = workspace;

        _loading = true;
        RoleCombo.ItemsSource = RoleLabels;
        RoleCombo.SelectedIndex = 0;
        _loading = false;

        LoadSelectedProfile();
        SettingsStatusText.Text = _workspace.LoadStatus;
    }

    private void RoleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading)
            LoadSelectedProfile();
    }

    private void LoadSelectedProfile()
    {
        if (RoleCombo.SelectedIndex < 0 || RoleCombo.SelectedIndex >= RoleValues.Length)
        {
            SelectedProfileText.Text = "请选择有效的角色。";
            return;
        }

        var role = RoleValues[RoleCombo.SelectedIndex];
        var profile = _workspace.Settings.GetProfile(role);
        if (profile is null)
        {
            SelectedProfileText.Text = "当前角色没有可显示的配置。";
            return;
        }

        VoiceIdBox.Text = profile.VoiceId ?? string.Empty;
        ChineseVoiceIdBox.Text = profile.ChineseVoiceId ?? string.Empty;
        EnglishVoiceIdBox.Text = profile.EnglishVoiceId ?? string.Empty;
        VolumeBox.Text = profile.Volume.ToString(CultureInfo.InvariantCulture);
        SpeedBox.Text = profile.Speed.ToString("0.###", CultureInfo.InvariantCulture);
        StyleBox.Text = profile.Style ?? string.Empty;
        OutputChannelBox.Text = profile.OutputChannel ?? string.Empty;
        SelectedProfileText.Text = $"当前角色：{RoleLabels[RoleCombo.SelectedIndex]}。设置仅保存在本机，不会触发语音合成。";
    }

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (RoleCombo.SelectedIndex < 0 || RoleCombo.SelectedIndex >= RoleValues.Length)
        {
            SettingsStatusText.Text = "请选择有效的角色。";
            return;
        }

        if (!int.TryParse(VolumeBox.Text.Trim(), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var volume)
            || !double.TryParse(SpeedBox.Text.Trim(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out var speed))
        {
            SettingsStatusText.Text = "音量和语速必须为有效数字。";
            return;
        }

        var role = RoleValues[RoleCombo.SelectedIndex];
        var result = _workspace.Settings.UpdateProfile(new AudioRoleProfile
        {
            Role = role,
            VoiceId = VoiceIdBox.Text,
            ChineseVoiceId = ChineseVoiceIdBox.Text,
            EnglishVoiceId = EnglishVoiceIdBox.Text,
            Volume = volume,
            Speed = speed,
            Style = StyleBox.Text,
            OutputChannel = OutputChannelBox.Text
        });
        if (!result.IsUpdated)
        {
            SettingsStatusText.Text = result.Message;
            return;
        }

        try
        {
            _workspace.Save();
            LoadSelectedProfile();
            SettingsStatusText.Text = $"已保存 {RoleLabels[RoleCombo.SelectedIndex]} 的音频配置。";
        }
        catch (Exception error) when (IsSettingsFileError(error))
        {
            SettingsStatusText.Text = $"设置已在内存中更新，但保存到本地文件失败：{error.Message}";
        }
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        _workspace.Settings.Reset();
        try
        {
            _workspace.Save();
            LoadSelectedProfile();
            SettingsStatusText.Text = "已恢复全部角色的默认音频配置并保存。";
        }
        catch (Exception error) when (IsSettingsFileError(error))
        {
            LoadSelectedProfile();
            SettingsStatusText.Text = $"已恢复内存中的默认配置，但保存到本地文件失败：{error.Message}";
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private static bool IsSettingsFileError(Exception error) =>
        error is IOException or UnauthorizedAccessException or NotSupportedException
            or InvalidOperationException or ArgumentException
            or System.Security.SecurityException;
}
