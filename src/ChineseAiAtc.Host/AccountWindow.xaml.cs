using System.Windows;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host;

public partial class AccountWindow : Window
{
    private readonly AccountClient _client = new(new OfflineAccountService());

    public AccountWindow()
    {
        InitializeComponent();
        UpdateSessionText();
    }

    private AccountChannel SelectedChannel =>
        ChannelCombo.SelectedIndex == 1 ? AccountChannel.Email : AccountChannel.Phone;

    private AccountVerificationPurpose SelectedPurpose =>
        PurposeCombo.SelectedIndex == 1
            ? AccountVerificationPurpose.Recover
            : AccountVerificationPurpose.Register;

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
        UpdateSessionText();
    }

    private void UpdateSessionText()
    {
        var session = _client.CurrentSession;
        SessionText.Text = session is null
            ? "当前未登录（不登录也可继续本地基础管制）。"
            : $"当前账号：{session.DisplayName} / {session.Identifier}（仅本窗口内存，关闭后不保留）。";
    }
}
