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

    private readonly HostAccountCloudLinkage? _linkage;
    private readonly bool _allowRememberLogin;
    private readonly AccountClient _client;
    private AccountMode _mode = AccountMode.Login;

    public AccountWindow() : this(null)
    {
    }

    /// <summary>
    /// PC-16: when the main window supplies its shared linkage, this window acts
    /// on the same account session/continuity state (including an auto-restored
    /// remembered login) instead of a fresh per-window client.
    /// </summary>
    /// <param name="allowRememberLogin">
    /// PC-18 gate: false in internet-cafe/restricted sessions, where the
    /// remembered login is neither read nor saved.
    /// </param>
    public AccountWindow(HostAccountCloudLinkage? linkage, bool allowRememberLogin = true)
    {
        _linkage = linkage;
        _allowRememberLogin = allowRememberLogin;
        _client = linkage?.Client ?? new AccountClient(new OfflineAccountService(
            accountStorePath: Path.Combine(HostSafeExitService.DefaultApplicationDirectory, "offline-accounts.json")));
        InitializeComponent();
        var workArea = SystemParameters.WorkArea;
        if (Height > workArea.Height * 0.96)
            Height = Math.Max(MinHeight, workArea.Height * 0.96);
        if (Width > workArea.Width * 0.94)
            Width = Math.Max(MinWidth, workArea.Width * 0.94);
        if (_allowRememberLogin)
            LoadRememberedLogin();
        else
        {
            RememberCheckBox.IsChecked = false;
            RememberCheckBox.IsEnabled = false;
        }
        ApplyMode(AccountMode.Login);
        UpdateSessionText();
        UpdatePasswordPlaceholders();
        KeyDown += (_, e) =>
        {
            if (e.Key != System.Windows.Input.Key.Enter) return;
            e.Handled = true;
            if (_mode == AccountMode.Register) RegisterButton_Click(this, new RoutedEventArgs());
            else if (_mode == AccountMode.Recover) RecoverButton_Click(this, new RoutedEventArgs());
            else LoginButton_Click(this, new RoutedEventArgs());
        };
        Loaded += (_, _) => (string.IsNullOrEmpty(UsernameBox.Text) ? UsernameBox : (System.Windows.Controls.Control)PasswordBox).Focus();
    }

    private void Window_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }
        if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed && WindowState != WindowState.Maximized)
            DragMove();
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void LoadRememberedLogin()
    {
        var remembered = AccountRememberStore.Load();
        if (remembered is null)
            return;
        UsernameBox.Text = remembered.Username;
        PasswordBox.Password = remembered.Password;
        RememberCheckBox.IsChecked = true;
    }

    private void SwitchToRegister_Click(object sender, RoutedEventArgs e) =>
        ApplyMode(AccountMode.Register);

    private void SwitchToRecover_Click(object sender, RoutedEventArgs e) =>
        ApplyMode(AccountMode.Recover);

    private void SwitchToLogin_Click(object sender, RoutedEventArgs e) =>
        ApplyMode(AccountMode.Login);

    private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e) =>
        UpdatePasswordPlaceholders();

    private void UpdatePasswordPlaceholders()
    {
        if (PasswordPlaceholder is null)
            return;
        PasswordPlaceholder.Visibility = PasswordBox.Password.Length == 0
            ? Visibility.Visible : Visibility.Collapsed;
        NewPasswordPlaceholder.Visibility = NewPasswordBox.Password.Length == 0
            ? Visibility.Visible : Visibility.Collapsed;
        ConfirmPasswordPlaceholder.Visibility = ConfirmPasswordBox.Password.Length == 0
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyMode(AccountMode mode)
    {
        _mode = mode;
        LoginPanel.Visibility = mode == AccountMode.Login ? Visibility.Visible : Visibility.Collapsed;
        RegisterPanel.Visibility = mode == AccountMode.Register ? Visibility.Visible : Visibility.Collapsed;
        RecoverPanel.Visibility = mode == AccountMode.Recover ? Visibility.Visible : Visibility.Collapsed;
        LoginSwitchPanel.Visibility = mode == AccountMode.Login ? Visibility.Visible : Visibility.Collapsed;
        RegisterSwitchPanel.Visibility = mode == AccountMode.Register ? Visibility.Visible : Visibility.Collapsed;
        RecoverSwitchPanel.Visibility = mode == AccountMode.Recover ? Visibility.Visible : Visibility.Collapsed;
        DisplayNamePanel.Visibility = mode == AccountMode.Register ? Visibility.Visible : Visibility.Collapsed;
        PasswordPanel.Visibility = mode == AccountMode.Recover ? Visibility.Collapsed : Visibility.Visible;
        RememberPanel.Visibility = mode == AccountMode.Recover ? Visibility.Collapsed : Visibility.Visible;
        ForgotPasswordButton.Visibility = mode == AccountMode.Login ? Visibility.Visible : Visibility.Collapsed;
        PasswordLabel.Text = "密码";
        ModeTitleText.Text = mode switch
        {
            AccountMode.Register => "创建账号",
            AccountMode.Recover => "找回密码",
            _ => "欢迎回来"
        };
        ModeHintText.Text = mode switch
        {
            AccountMode.Register => "填写用户名和密码即可注册（本机离线账号，不连接云端），注册成功后自动登录。",
            AccountMode.Recover => "输入用户名并设置新密码（本机离线账号，不连接云端，无需验证码）。",
            _ => "使用用户名登录（本机离线账号，不连接云端）"
        };
        StatusBox.Text = string.Empty;
        StatusBorder.Visibility = Visibility.Collapsed;
    }

    private void RegisterButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.RegisterAsync(AccountChannel.Username, UsernameBox.Text,
            PasswordBox.Password, DisplayNameBox.Text);
        var remembered = result.Status != AccountOperationStatus.Succeeded || UpdateRememberedLogin();
        Report(result);
        if (!remembered)
            StatusBox.Text += " 未能保存本机“记住用户名和密码”。";
        await AutoValidateAsync(result);
    });

    private void LoginButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        var result = await _client.LoginAsync(AccountChannel.Username, UsernameBox.Text, PasswordBox.Password);
        var remembered = result.Status != AccountOperationStatus.Succeeded || UpdateRememberedLogin();
        Report(result);
        if (!remembered)
            StatusBox.Text += " 未能保存本机“记住用户名和密码”。";
        await AutoValidateAsync(result);
    });

    private async Task AutoValidateAsync(AccountResult result)
    {
        if (result.Status != AccountOperationStatus.Succeeded || _client.CurrentSession is null)
            return;
        var validation = await _client.ValidateSessionAsync();
        StatusBox.Text += validation.Status == AccountOperationStatus.Succeeded
            ? " 会话已自动校验有效。"
            : $" 会话自动校验未通过：{validation.Message}";
        StatusBorder.Visibility = Visibility.Visible;
        UpdateSessionText();
    }

    private void RecoverButton_Click(object sender, RoutedEventArgs e) => Run(async () =>
    {
        if (NewPasswordBox.Password != ConfirmPasswordBox.Password)
        {
            StatusBox.Text = "两次输入的新密码不一致。";
            StatusBox.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xB4, 0xB4));
            StatusBorder.Visibility = Visibility.Visible;
            return;
        }

        var result = await _client.RecoverAsync(AccountChannel.Username, UsernameBox.Text,
            string.Empty, NewPasswordBox.Password);
        if (result.Status == AccountOperationStatus.Succeeded)
        {
            AccountRememberStore.Clear();
            RememberCheckBox.IsChecked = false;
            PasswordBox.Password = NewPasswordBox.Password;
            NewPasswordBox.Password = string.Empty;
            ConfirmPasswordBox.Password = string.Empty;
            ApplyMode(AccountMode.Login);
            LoginButton.Focus();
        }
        Report(result);
    });

    private bool UpdateRememberedLogin()
    {
        if (!_allowRememberLogin)
        {
            AccountRememberStore.Clear();
            return true;
        }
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
            ? new SolidColorBrush(Color.FromRgb(0xA8, 0xF0, 0xB4))
            : new SolidColorBrush(Color.FromRgb(0xFF, 0xB4, 0xB4));
        StatusBorder.Visibility = Visibility.Visible;
        // Keep the shared continuity state at the honest offline boundary.
        _linkage?.RefreshContinuity();
        UpdatePasswordPlaceholders();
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
        ValidateButton.Visibility = session is null ? Visibility.Collapsed : Visibility.Visible;
        LogoutButton.Visibility = session is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
