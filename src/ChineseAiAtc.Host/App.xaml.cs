using System.IO;
using System.Windows;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (_, failure) =>
            HostFeatureDiagnostics.Record("未处理的界面异常", failure.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, failure) =>
        {
            if (failure.ExceptionObject is Exception error)
                HostFeatureDiagnostics.Record("未处理的运行异常", error);
        };
        try { await StartProductAsync(e); }
        catch (Exception error)
        {
            HostFeatureDiagnostics.Record("软件启动", error);
            MessageBox.Show("软件启动失败；已记录本地诊断。", "Chinese AI ATC Pro",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    private async Task StartProductAsync(StartupEventArgs e)
    {
        // The login gate closes before the main window exists; explicit
        // shutdown until the main window is shown.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Startup login gate: the main window is created only after a local
        // account session exists (remembered auto-login in Home policy, or
        // the login window). Internet-cafe/restricted sessions never read or
        // save a remembered login. Closing the gate exits without entering.
        HostAccountCloudLinkage linkage;
        HostSessionPolicy policy;
        try
        {
            policy = new HostSafeExitService(HostSafeExitService.DefaultApplicationDirectory)
                .LoadPolicy(out _);
            linkage = new HostAccountCloudLinkage(
                Path.Combine(HostSafeExitService.DefaultApplicationDirectory, "offline-accounts.json"),
                HostCloudBackupWorkspace.DefaultFlightsDirectory,
                HostCloudBackupWorkspace.DefaultDataDirectory);
        }
        catch (Exception error)
        {
            MessageBox.Show($"账号服务不可用，无法登录：{error.Message}",
                "Chinese AI ATC Pro", MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }

        var authorization = HostSupabaseCloudAuthorizationService.CreateDefault();
        var entered = false;
        if (HostLoginGate.MayRememberLogin(policy))
        {
            try
            {
                var remembered = AccountRememberStore.Load();
                if (authorization is IHostCloudCredentialAuthorizationService cloud
                    && remembered is not null)
                {
                    // Cloud gate: remembered credentials must re-authenticate
                    // and pass the paid-entitlement check; any failure falls
                    // through to the login window (fail-closed).
                    var cloudResult = await cloud.AuthenticateAsync(
                        remembered.Username, remembered.Password, register: false);
                    entered = cloudResult.AllowsEntry
                        && await HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                            linkage.Client, remembered.Username, remembered.Password);
                }
                else
                {
                    var auto = await linkage.TryAutoLoginAsync(remembered?.Username, remembered?.Password);
                    entered = auto.Succeeded && HostLoginGate.MayEnterMainWindow(
                        linkage.Client.CurrentSession is not null,
                        await authorization.CheckAsync(linkage.Client.CurrentSession?.Identifier ?? string.Empty));
                }
            }
            catch (Exception)
            {
                entered = false; // fall through to the login window
            }
        }
        if (!entered)
        {
            var login = new LoginWindow(linkage, policy, authorization);
            if (login.ShowDialog() != true || linkage.Client.CurrentSession is null)
            {
                Shutdown();
                return;
            }
        }

        // Speech is opt-in by configuration: only when the default Doubao
        // STT/TTS settings and credentials all check out do the real Windows
        // microphone/speaker adapters reach MainWindow. Any failure keeps
        // the existing text mode (fail-closed) without a dialog or crash.
        HostSpeechAdapters? speechAdapters = null;
        var speechCompositionMessage = "语音配置未加载。";
        try
        {
            if (HostSpeechComposition.TryCreateFromDefaultSettings(
                    new WindowsSpeechCapture(), new WindowsAudioOutput(),
                    out var created, out speechCompositionMessage))
            {
                speechAdapters = created;
            }
        }
        catch (Exception error)
        {
            speechAdapters = null;
            speechCompositionMessage = "语音组件初始化失败，已记录本地诊断；可继续使用文本。";
            HostFeatureDiagnostics.Record("语音初始化", error);
        }

        if (speechAdapters is null)
        {
            var sidecar = HostSpeechAdapterBootstrap.FromEnvironment(
                new WindowsSpeechCapture(), new WindowsAudioOutput());
            if (sidecar is not null)
            {
                speechAdapters = sidecar;
                speechCompositionMessage = "已启用本地语音 sidecar。";
            }
        }

        var window = new MainWindow(
            HostStartupOptions.EnableLiveBridgeRadioHandoff(e.Args), speechAdapters,
            preauthenticatedAccountCloud: linkage, speechCompositionMessage: speechCompositionMessage);
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        HostSpeechAdapterBootstrap.Shutdown();
        base.OnExit(e);
    }
}
