using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>
/// Startup login gate. The main window is created only after this dialog
/// returns true (local account session present and cloud authorization not
/// denying entry). No tabs: login/register/recover switch via text links.
/// Remembered login is honoured only in Home policy; internet-cafe and
/// restricted sessions never read or save it.
/// </summary>
public partial class LoginWindow : Window
{
    private enum Mode { Login, Register, Recover }

    private readonly HostAccountCloudLinkage _linkage;
    private readonly bool _allowRememberLogin;
    private readonly IHostCloudAuthorizationService _authorization;
    private Mode _mode = Mode.Login;
    private bool _busy;

    public LoginWindow(
        HostAccountCloudLinkage linkage,
        HostSessionPolicy policy,
        IHostCloudAuthorizationService? authorization = null)
    {
        _linkage = linkage ?? throw new ArgumentNullException(nameof(linkage));
        _allowRememberLogin = HostLoginGate.MayRememberLogin(policy);
        _authorization = authorization ?? HostSupabaseCloudAuthorizationService.CreateDefault();
        InitializeComponent();
        CloudHintText.Text = _authorization.IsConfigured
            ? "云账号登录并校验付费授权（Supabase）"
            : "云授权服务器未接通，当前仅校验本机账号";
        var workArea = SystemParameters.WorkArea;
        if (Height > workArea.Height * 0.96)
            Height = Math.Max(MinHeight, workArea.Height * 0.96);
        if (Width > workArea.Width * 0.94)
            Width = Math.Max(MinWidth, workArea.Width * 0.94);
        if (_allowRememberLogin)
        {
            var remembered = AccountRememberStore.Load();
            if (remembered is not null)
            {
                UsernameBox.Text = remembered.Username;
                PasswordBox.Password = remembered.Password;
                RememberCheckBox.IsChecked = true;
            }
        }
        else
        {
            RememberCheckBox.IsChecked = false;
            RememberCheckBox.IsEnabled = false;
            CafeHintText.Visibility = Visibility.Visible;
        }
        ApplyMode(Mode.Login);
        UpdatePlaceholders();
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            PrimaryButton_Click(this, new RoutedEventArgs());
        };
        Loaded += (_, _) =>
            (string.IsNullOrEmpty(UsernameBox.Text) ? UsernameBox : (Control)PasswordBox).Focus();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) { ToggleMaximize(); return; }
        if (e.LeftButton == MouseButtonState.Pressed && WindowState != WindowState.Maximized)
            DragMove();
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) => ToggleMaximize();

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    // Closing the gate without logging in exits the app (DialogResult false).
    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void SwitchToRecover_Click(object sender, RoutedEventArgs e) => ApplyMode(Mode.Recover);

    private void SwitchModeButton_Click(object sender, RoutedEventArgs e) =>
        ApplyMode(_mode == Mode.Login ? Mode.Register : Mode.Login);

    private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e) => UpdatePlaceholders();

    private void UpdatePlaceholders()
    {
        if (PasswordPlaceholder is null) return;
        PasswordPlaceholder.Visibility = PasswordBox.Password.Length == 0
            ? Visibility.Visible : Visibility.Collapsed;
        NewPasswordPlaceholder.Visibility = NewPasswordBox.Password.Length == 0
            ? Visibility.Visible : Visibility.Collapsed;
        ConfirmPasswordPlaceholder.Visibility = ConfirmPasswordBox.Password.Length == 0
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyMode(Mode mode)
    {
        _mode = mode;
        DisplayNamePanel.Visibility = mode == Mode.Register ? Visibility.Visible : Visibility.Collapsed;
        PasswordPanel.Visibility = mode == Mode.Recover ? Visibility.Collapsed : Visibility.Visible;
        RecoverPanel.Visibility = mode == Mode.Recover
            && _authorization is not IHostCloudCredentialAuthorizationService
            ? Visibility.Visible : Visibility.Collapsed;
        RememberPanel.Visibility = mode == Mode.Recover ? Visibility.Collapsed : Visibility.Visible;
        ForgotPasswordButton.Visibility = mode == Mode.Login ? Visibility.Visible : Visibility.Collapsed;
        ModeTitleText.Text = mode switch
        {
            Mode.Register => "创建账号",
            Mode.Recover => "找回密码",
            _ => "欢迎回来"
        };
        ModeHintText.Text = mode switch
        {
            Mode.Register => "注册成功后自动登录并进入管制台",
            Mode.Recover => _authorization is IHostCloudCredentialAuthorizationService
                ? "输入注册邮箱，我们发送重置邮件"
                : "输入账号并设置新密码，完成后返回登录",
            _ => "登录后进入管制台"
        };
        PrimaryButton.Content = mode switch
        {
            Mode.Register => "注册账号",
            Mode.Recover => _authorization is IHostCloudCredentialAuthorizationService
                ? "发送重置邮件" : "重置新密码",
            _ => "登录"
        };
        SwitchModeButton.Content = mode == Mode.Login
            ? "还没有账号？立即注册"
            : "已有账号？返回登录";
        SetStatus(string.Empty, ok: true);
    }

    private async void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        _busy = true;
        PrimaryButton.IsEnabled = false;
        try
        {
            if (_mode == Mode.Recover)
            {
                await RecoverAsync();
                return;
            }
            var client = _linkage.Client;
            if (_authorization is IHostCloudCredentialAuthorizationService cloud)
            {
                // Cloud first: email/password sign-in (or sign-up) plus the
                // paid-entitlement check. Only an authorized cloud account
                // gets a mirrored local session and entry.
                var cloudResult = await cloud.AuthenticateAsync(
                    UsernameBox.Text, PasswordBox.Password, register: _mode == Mode.Register);
                if (!cloudResult.AllowsEntry)
                {
                    SetStatus(cloudResult.Message, ok: false);
                    return;
                }
                if (!await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                        client, UsernameBox.Text, PasswordBox.Password, DisplayNameBox.Text))
                {
                    SetStatus("云授权通过，但本机账号会话建立失败，请重试。", ok: false);
                    return;
                }
            }
            else
            {
                var result = _mode == Mode.Register
                    ? await client.RegisterAsync(AccountChannel.Username, UsernameBox.Text,
                        PasswordBox.Password, DisplayNameBox.Text)
                    : await client.LoginAsync(AccountChannel.Username, UsernameBox.Text, PasswordBox.Password);
                if (result.Status != AccountOperationStatus.Succeeded || client.CurrentSession is null)
                {
                    SetStatus(result.Message, ok: false);
                    return;
                }
                var authorization = await _authorization.CheckAsync(client.CurrentSession.Identifier);
                if (!HostLoginGate.MayEnterMainWindow(localSessionPresent: true, authorization))
                {
                    SetStatus(authorization.Message, ok: false);
                    return;
                }
            }
            var validation = await client.ValidateSessionAsync();
            if (validation.Status != AccountOperationStatus.Succeeded)
            {
                SetStatus($"会话校验未通过：{validation.Message}", ok: false);
                return;
            }
            UpdateRememberedLogin();
            _linkage.RefreshContinuity();
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            SetStatus($"登录失败：{ex.Message}", ok: false);
        }
        finally
        {
            _busy = false;
            PrimaryButton.IsEnabled = true;
        }
    }

    private async Task RecoverAsync()
    {
        if (_authorization is IHostCloudCredentialAuthorizationService cloud)
        {
            var reset = await cloud.RequestPasswordResetAsync(UsernameBox.Text);
            SetStatus(reset.Message, ok: reset.Status != HostCloudAuthorizationStatus.Unavailable);
            return;
        }
        if (NewPasswordBox.Password != ConfirmPasswordBox.Password)
        {
            SetStatus("两次输入的新密码不一致。", ok: false);
            return;
        }
        var result = await _linkage.Client.RecoverAsync(AccountChannel.Username, UsernameBox.Text,
            string.Empty, NewPasswordBox.Password);
        if (result.Status == AccountOperationStatus.Succeeded)
        {
            AccountRememberStore.Clear();
            RememberCheckBox.IsChecked = false;
            PasswordBox.Password = NewPasswordBox.Password;
            NewPasswordBox.Password = string.Empty;
            ConfirmPasswordBox.Password = string.Empty;
            ApplyMode(Mode.Login);
            SetStatus("密码已重置，请登录。", ok: true);
            PrimaryButton.Focus();
        }
        else
        {
            SetStatus(result.Message, ok: false);
        }
    }

    private void UpdateRememberedLogin()
    {
        if (!_allowRememberLogin || RememberCheckBox.IsChecked != true)
        {
            AccountRememberStore.Clear();
            return;
        }
        AccountRememberStore.TrySave(UsernameBox.Text, PasswordBox.Password);
    }

    private void SetStatus(string message, bool ok)
    {
        StatusBox.Text = message;
        StatusBox.Foreground = new SolidColorBrush(ok
            ? Color.FromRgb(0xA8, 0xF0, 0xB4)
            : Color.FromRgb(0xFF, 0xB4, 0xB4));
        StatusBorder.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }
}
