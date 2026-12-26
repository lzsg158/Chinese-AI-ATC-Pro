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
        Register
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

    private void ModeTab_Checked(object sender, RoutedEventArgs e)
    {
        if (ModeTitleText is null)
            return;
        ApplyMode(ReferenceEquals(sender, RegisterTab) ? AccountMode.Register : AccountMode.Login);
    }

    private void SwitchToRegister_Click(object sender, RoutedEventArgs e) =>
        RegisterTab.IsChecked = true;

    private void ApplyMode(AccountMode mode)
    {
        _mode = mode;
        LoginPanel.Visibility = mode == AccountMode.Login ? Visibility.Visible : Visibility.Collapsed;
        RegisterPanel.Visibility = mode == AccountMode.Register ? Visibility.Visible : Visibility.Collapsed;
        DisplayNamePanel.Visibility = mode == AccountMode.Register ? Visibility.Visible : Visibility.Collapsed;
        PasswordLabel.Text = "密码（至少 8 位）";
        ModeTitleText.Text = mode switch
        {
            AccountMode.Register => "创建账号",
            _ => "使用用户名登录"
        };
        ModeHintText.Text = mode switch
        {
            AccountMode.Register => "填写任意用户名和密码即可注册，注册成功后自动登录。",
            _ => "输入用户名和密码；无需手机号或邮箱。"
        };
        StatusBox.Text = string.Empty;
    }

    private void RegisterButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.RegisterAsync(AccountChannel.Username, UsernameBox.Text,
            PasswordBox.Password, DisplayNameBox.Text);
        Report(result);
    });

    private void LoginButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.LoginAsync(AccountChannel.Username, UsernameBox.Text, PasswordBox.Password);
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
