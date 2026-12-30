using System.Windows;
using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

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
            HostStartupOptions.EnableLiveBridgeRadioHandoff(e.Args), speechAdapters);
        MainWindow = window;
        window.Show();
    }
}
