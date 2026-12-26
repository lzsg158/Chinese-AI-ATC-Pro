using System.IO;
using System.Windows;
using System.Windows.Media;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class AccountWindow : Window
{
    private enum AccountMode
    {
        Login,
        Register,
        Recover
    }

    private readonly AccountClient _client = new(new OfflineAccountService(
        accountStorePath: Path.Combine(HostSafeExitService.DefaultApplicationDirectory, "offline-accounts.json")));
    private AccountMode _mode = AccountMode.Login;

    public AccountWindow()
    {
        InitializeComponent();
        LoadRememberedLogin();
        LoginTab.IsChecked = true;
        ApplyMode(AccountMode.Login);
        UpdateSessionText();
    }

    private void LoadRememberedLogin()
    {
        var remembered = AccountRememberStore.Load();
        if (remembered is null)
            return;
        UsernameBox.Text = remembered.Username;
        PasswordBox.Password = remembered.Password;
        RememberCheckBox.IsChecked = true;
    }

    private void ModeTab_Checked(object sender, RoutedEventArgs e)
    {
        if (ModeTitleText is null)
            return;
        ApplyMode(ReferenceEquals(sender, RegisterTab)
            ? AccountMode.Register
            : ReferenceEquals(sender, RecoverTab)
                ? AccountMode.Recover
                : AccountMode.Login);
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
        PasswordPanel.Visibility = mode == AccountMode.Recover ? Visibility.Collapsed : Visibility.Visible;
        RememberPanel.Visibility = mode == AccountMode.Recover ? Visibility.Collapsed : Visibility.Visible;
        PasswordLabel.Text = "密码（至少 8 位）";
        ModeTitleText.Text = mode switch
        {
            AccountMode.Register => "创建账号",
            AccountMode.Recover => "找回密码",
            _ => "使用用户名登录"
        };
        ModeHintText.Text = mode switch
        {
            AccountMode.Register => "填写任意用户名和密码即可注册，注册成功后自动登录。",
            AccountMode.Recover => "输入用户名并设置新密码；离线参考账号无需验证码。",
            _ => "输入用户名和密码；无需手机号或邮箱。"
        };
        StatusBox.Text = string.Empty;
    }

    private void RegisterButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.RegisterAsync(AccountChannel.Username, UsernameBox.Text,
            PasswordBox.Password, DisplayNameBox.Text);
        var remembered = result.Status != AccountOperationStatus.Succeeded || UpdateRememberedLogin();
        Report(result);
        if (!remembered)
            StatusBox.Text += " 未能保存本机“记住用户名和密码”。";
    });

    private void LoginButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.LoginAsync(AccountChannel.Username, UsernameBox.Text, PasswordBox.Password);
        var remembered = result.Status != AccountOperationStatus.Succeeded || UpdateRememberedLogin();
        Report(result);
        if (!remembered)
            StatusBox.Text += " 未能保存本机“记住用户名和密码”。";
    });

    private void RecoverButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        if (NewPasswordBox.Password != ConfirmPasswordBox.Password)
        {
            StatusBox.Text = "两次输入的新密码不一致。";
            StatusBox.Foreground = new SolidColorBrush(Color.FromRgb(0xB0, 0x00, 0x20));
            return;
        }

        var result = await _client.RecoverAsync(AccountChannel.Username, UsernameBox.Text,
            string.Empty, NewPasswordBox.Password);
        if (result.Status == AccountOperationStatus.Succeeded)
        {
            AccountRememberStore.Clear();
            RememberCheckBox.IsChecked = false;
            PasswordBox.Password = string.Empty;
        }
        Report(result);
    });

    private bool UpdateRememberedLogin()
    {
        if (RememberCheckBox.IsChecked == true)
            return AccountRememberStore.TrySave(UsernameBox.Text, PasswordBox.Password);
        AccountRememberStore.Clear();
        return true;
    }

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
        StatusBox.Text = $"{result.Status}：{result.Message}";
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
