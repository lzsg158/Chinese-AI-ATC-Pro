using System.IO;
using System.Windows;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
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
                    var cloudResult = cloud.AuthenticateAsync(
                        remembered.Username, remembered.Password, register: false)
                        .GetAwaiter().GetResult();
                    entered = cloudResult.AllowsEntry
                        && HostCloudLocalAccountMirror.EnsureLocalSessionAsync(
                            linkage.Client, remembered.Username, remembered.Password)
                            .GetAwaiter().GetResult();
                }
                else
                {
                    var auto = linkage.TryAutoLoginAsync(remembered?.Username, remembered?.Password)
                        .GetAwaiter().GetResult();
                    entered = auto.Succeeded && HostLoginGate.MayEnterMainWindow(
                        linkage.Client.CurrentSession is not null,
                        authorization.CheckAsync(linkage.Client.CurrentSession?.Identifier ?? string.Empty)
                            .GetAwaiter().GetResult());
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
        try
        {
            if (HostSpeechComposition.TryCreateFromDefaultSettings(
                    new WindowsSpeechCapture(), new WindowsAudioOutput(),
                    out var created, out _))
            {
                speechAdapters = created;
            }
        }
        catch (Exception)
        {
            speechAdapters = null;
        }

        var window = new MainWindow(
            HostStartupOptions.EnableLiveBridgeRadioHandoff(e.Args), speechAdapters,
            preauthenticatedAccountCloud: linkage);
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
    }
}
