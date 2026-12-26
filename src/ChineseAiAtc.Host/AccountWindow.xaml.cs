using System.Windows;
using System.Windows.Media;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host;

public partial class AccountWindow : Window
{
    private enum AccountMode
    {
        Login,
        Register,
        Recover
    }

    private readonly AccountClient _client = new(new OfflineAccountService());
    private AccountMode _mode = AccountMode.Login;

    public AccountWindow()
    {
        InitializeComponent();
        LoginTab.IsChecked = true;
        ApplyMode(AccountMode.Login);
        UpdateSessionText();
    }

    private AccountChannel SelectedChannel =>
        ChannelCombo.SelectedIndex == 1 ? AccountChannel.Email : AccountChannel.Phone;

    private AccountVerificationPurpose SelectedPurpose =>
        PurposeCombo.SelectedIndex == 1
            ? AccountVerificationPurpose.Recover
            : AccountVerificationPurpose.Register;

    private void ModeTab_Checked(object sender, RoutedEventArgs e)
    {
        if (ModeTitleText is null)
            return;
        if (ReferenceEquals(sender, RegisterTab))
            ApplyMode(AccountMode.Register);
        else if (ReferenceEquals(sender, RecoverTab))
            ApplyMode(AccountMode.Recover);
        else
            ApplyMode(AccountMode.Login);
    }

    private void SwitchToRegister_Click(object sender, RoutedEventArgs e) =>
        RegisterTab.IsChecked = true;

    private void SwitchToRecover_Click(object sender, RoutedEventArgs e) =>
        RecoverTab.IsChecked = true;

    private void ApplyMode(AccountMode mode)
    {
        _mode = mode;
        LoginPanel.Visibility = mode == AccountMode.Login ? Visibility.Visible : Visibility.Collapsed;
        RegisterPanel.Visibility = mode == AccountMode.Register ? Visibility.Visible : Visibility.Collapsed;
        RecoverPanel.Visibility = mode == AccountMode.Recover ? Visibility.Visible : Visibility.Collapsed;
        DisplayNamePanel.Visibility = mode == AccountMode.Register ? Visibility.Visible : Visibility.Collapsed;
        CodePanel.Visibility = mode == AccountMode.Login ? Visibility.Collapsed : Visibility.Visible;
        PurposeCombo.SelectedIndex = mode == AccountMode.Recover ? 1 : 0;
        PasswordLabel.Text = mode == AccountMode.Recover ? "新密码" : "密码";
        ModeTitleText.Text = mode switch
        {
            AccountMode.Register => "创建离线账号",
            AccountMode.Recover => "找回密码",
            _ => "使用账号登录"
        };
        ModeHintText.Text = mode switch
        {
            AccountMode.Register => "填写手机号或邮箱与密码；注册后获取验证码并完成验证。",
            AccountMode.Recover => "获取验证码后设置新密码；验证码用于确认账号归属。",
            _ => "输入离线账号的手机号或邮箱与密码。"
        };
        StatusBox.Text = string.Empty;
    }

    private void RegisterButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.RegisterAsync(SelectedChannel, IdentifierBox.Text,
            PasswordBox.Password, DisplayNameBox.Text);
        Report(result);
    });

    private void RequestCodeButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.RequestVerificationCodeAsync(SelectedChannel,
            IdentifierBox.Text, SelectedPurpose);
        Report(result);
    });

    private void VerifyButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.VerifyAsync(SelectedChannel, IdentifierBox.Text, CodeBox.Text);
        Report(result);
    });

    private void LoginButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.LoginAsync(SelectedChannel, IdentifierBox.Text, PasswordBox.Password);
        Report(result);
    });

    private void RecoverButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.RecoverAsync(SelectedChannel, IdentifierBox.Text, CodeBox.Text,
            PasswordBox.Password);
        Report(result);
    });

    private void LogoutButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.LogoutAsync();
        Report(result);
    });

    private void ValidateButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.ValidateSessionAsync();
        Report(result);
    });

    private static void Run(Func<Task> action)
    {
        try
        {
            action().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "账户操作失败", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Report(AccountResult result)
    {
        var code = result.OfflineDebugCode is null ? string.Empty : $"（离线验证码：{result.OfflineDebugCode}）";
        StatusBox.Text = $"{result.Status}：{result.Message}{code}";
        StatusBox.Foreground = result.Status == AccountOperationStatus.Succeeded
            ? new SolidColorBrush(Color.FromRgb(0x1E, 0x7E, 0x34))
            : new SolidColorBrush(Color.FromRgb(0xB0, 0x00, 0x20));
        UpdateSessionText();
    }

    private void UpdateSessionText()
    {
        var session = _client.CurrentSession;
        SessionText.Text = session is null
            ? "当前未登录 · 可继续本地基础管制"
            : $"已登录：{session.DisplayName}（{session.Identifier}）";
        ValidateButton.IsEnabled = session is not null;
        LogoutButton.IsEnabled = session is not null;
    }
}
