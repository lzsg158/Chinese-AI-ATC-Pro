using System.Windows;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow(HostStartupOptions.EnableLiveBridgeRadioHandoff(e.Args));
        MainWindow = window;
        window.Show();
    }
}
