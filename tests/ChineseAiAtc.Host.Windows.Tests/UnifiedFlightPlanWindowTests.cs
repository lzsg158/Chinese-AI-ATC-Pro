using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Windows.Tests;

[TestClass]
[DoNotParallelize]
public sealed class UnifiedFlightPlanWindowTests
{
    private static readonly ManualFlightPlanInput Input =
        new("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI DCT AND", "35000");

    [TestMethod]
    public void RestoredManualDraftSurvivesTabRealizationAndNoChangeNotifications()
    {
        RunSta(() => WithWorkspace((sessions, workspace, settingsPath) =>
        {
            var draft = workspace.ManualDraft!;
            Assert.AreEqual(HostUnifiedPlanConfirmationStatus.SavedUnbound,
                workspace.Confirm(draft.Kind, draft.Revision, null, true).Status);
            // Open and close twice, just as in PC-22, initially showing the SimBrief tab.
            for (var i = 0; i < 2; i++)
            {
                var window = new UnifiedFlightPlanWindow(workspace, null, settingsPath);
                try
                {
                    RealizeManualTab(window);
                    var origin = Control<ComboBox>(window, "OriginBox");
                    // WPF editable templates can notify without changing the public input.
                    origin.RaiseEvent(new TextChangedEventArgs(TextBox.TextChangedEvent, UndoAction.None));
                    DrainDispatcher();
                    Assert.AreSame(draft, workspace.ManualDraft);
                    Assert.AreEqual("CN-APT-0017", origin.Text);
                    Assert.IsTrue(Control<Button>(window, "ManualConfirm").IsEnabled);
                    StringAssert.Contains(Control<TextBox>(window, "ManualOutput").Text, "来源：手动输入");
                    Assert.AreEqual(0, sessions.Sessions.Count);
                }
                finally { window.Close(); }
                Assert.AreSame(draft, workspace.ManualDraft);
            }
        }));
    }

    [TestMethod]
    public void RealEditInvalidatesPreviewEvenWhenConfirmOrClosingPrecedesDispatcher()
    {
        RunSta(() => WithWorkspace((sessions, workspace, settingsPath) =>
        {
            const string key = "offline-pc22";
            Assert.IsTrue(sessions.AddAircraft(key, "CCA1234", AtcStation.ClearanceDelivery).IsRegistered);
            var target = sessions.GetSummary(key)!;
            var initial = workspace.ManualDraft!;
            Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Activated,
                workspace.Confirm(initial.Kind, initial.Revision, target, true).Status);
            var active = sessions.GetActiveFlightPlan(key);
            Assert.IsNotNull(active);
            Assert.IsTrue(workspace.PreviewManual(Input).IsAccepted);
            var window = new UnifiedFlightPlanWindow(workspace, target, settingsPath);
            try
            {
                RealizeManualTab(window);
                Control<TextBox>(window, "AltitudeBox").Text = "60001";
                // Before idle processing, the click must reject the stale preview without a modal dialog.
                Control<Button>(window, "ManualConfirm").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.IsNull(workspace.ManualDraft);
                Assert.IsFalse(Control<Button>(window, "ManualConfirm").IsEnabled);
                Assert.AreSame(active, sessions.GetActiveFlightPlan(key));
            }
            finally { window.Close(); }
            Assert.IsTrue(workspace.PreviewManual(Input).IsAccepted);
            var second = new UnifiedFlightPlanWindow(workspace, target, settingsPath);
            RealizeManualTab(second);
            Control<ComboBox>(second, "DestinationBox").Text = "CN-APT-9999";
            Control<ComboBox>(second, "DestinationBox").RaiseEvent(
                new TextChangedEventArgs(TextBox.TextChangedEvent, UndoAction.None));
            second.Close(); // no dispatcher drain before close
            Assert.IsNull(workspace.ManualDraft);
            Assert.AreSame(active, sessions.GetActiveFlightPlan(key));
            Assert.IsTrue(workspace.PreviewManual(Input).IsAccepted);
            var third = new UnifiedFlightPlanWindow(workspace, target, settingsPath);
            try
            {
                RealizeManualTab(third);
                Control<TextBox>(third, "RouteBox").Text = "WXI";
                DrainDispatcher();
                Assert.IsNull(workspace.ManualDraft);
                Assert.IsFalse(Control<Button>(third, "ManualConfirm").IsEnabled);
                Assert.AreSame(active, sessions.GetActiveFlightPlan(key));
            }
            finally { third.Close(); }
        }));
    }

    private static T Control<T>(Window window, string name) where T : FrameworkElement =>
        (T)window.FindName(name);

    private static void RealizeManualTab(Window window)
    {
        var tabs = Control<TabControl>(window, "PlanTabs");
        tabs.SelectedIndex = 1;
        tabs.ApplyTemplate();
        tabs.Measure(new Size(820, 740));
        tabs.Arrange(new Rect(0, 0, 820, 740));
        tabs.UpdateLayout();
        Control<ComboBox>(window, "OriginBox").ApplyTemplate();
        Control<ComboBox>(window, "DestinationBox").ApplyTemplate();
        Control<ComboBox>(window, "AlternateBox").ApplyTemplate();
        DrainDispatcher();
    }

    private static void DrainDispatcher() =>
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static void WithWorkspace(Action<HostSessionWorkspace, HostUnifiedFlightPlanWorkspace, string> test)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"atc-pc22-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var sessions = new HostSessionWorkspace();
            var workspace = new HostUnifiedFlightPlanWorkspace(sessions, Path.Combine(AppContext.BaseDirectory, "data"));
            Assert.IsTrue(workspace.PreviewManual(Input).IsAccepted);
            test(sessions, workspace, Path.Combine(folder, "simbrief-settings.json"));
        }
        finally { Directory.Delete(folder, recursive: true); }
    }

    // A real WPF Application owns the production resource dictionary and
    // must live on the same STA dispatcher as every tested window. WPF only
    // permits one Application per AppDomain; reuse it across tests.
    private static Thread? _uiThread;
    private static Dispatcher? _uiDispatcher;

    [ClassInitialize]
    public static void StartWpf(TestContext _)
    {
        var ready = new TaskCompletionSource<Dispatcher>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _uiThread = new Thread(() =>
        {
            try
            {
                var app = new App();
                app.InitializeComponent();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                ready.SetResult(Dispatcher.CurrentDispatcher);
                // Do not call App.Run/OnStartup: tests must not launch
                // the main window, a simulator connection or update check.
                Dispatcher.Run();
            }
            catch (Exception error)
            {
                ready.TrySetException(error);
            }
        }) { IsBackground = true };
        _uiThread.SetApartmentState(ApartmentState.STA);
        _uiThread.Start();
        _uiDispatcher = ready.Task.WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
    }

    [ClassCleanup]
    public static void StopWpf()
    {
        if (_uiDispatcher is { } dispatcher)
            dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
        if (_uiThread is { } thread)
            Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(30)), "WPF dispatcher did not shut down.");
    }

    private static void RunSta(Action test)
    {
        var dispatcher = _uiDispatcher ?? throw new InvalidOperationException("WPF dispatcher not initialized.");
        dispatcher.InvokeAsync(test).Task.WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
    }
}
