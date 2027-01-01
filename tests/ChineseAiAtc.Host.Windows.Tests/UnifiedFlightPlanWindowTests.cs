using System.IO;
using System.Runtime.ExceptionServices;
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

    [TestMethod]
    public void IcaoQueryHintsRestoreAndRealEditInvalidatesDraft()
    {
        RunSta(() => WithWorkspace((sessions, workspace, settingsPath) =>
        {
            Assert.IsTrue(workspace.PreviewManual(Input with
            { OriginIcao = "ZBAA", DestinationIcao = "ZSSS" }).IsAccepted);
            var draft = workspace.ManualDraft!;
            var window = new UnifiedFlightPlanWindow(workspace, null, settingsPath);
            try
            {
                RealizeManualTab(window);
                Assert.AreEqual("ZBAA", Control<TextBox>(window, "OriginIcaoBox").Text);
                Assert.AreEqual("ZSSS", Control<TextBox>(window, "DestinationIcaoBox").Text);
                Assert.AreSame(draft, workspace.ManualDraft);
                StringAssert.Contains(Control<TextBox>(window, "ManualOutput").Text, "ICAO 查询线索：ZSSS");
                Control<TextBox>(window, "DestinationIcaoBox").Text = "ZAAA";
                Control<Button>(window, "ManualConfirm").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.IsNull(workspace.ManualDraft);
                Assert.AreEqual(0, sessions.Sessions.Count);
            }
            finally { window.Close(); }
        }));
    }

    private static T Control<T>(Window window, string name) where T : FrameworkElement =>
        (T)window.FindName(name);

    private static void RealizeManualTab(Window window)
    {
        // Three-step layout: the manual tab is nested inside step ②, so the
        // outer step must be selected first or its content never realizes.
        var steps = Control<TabControl>(window, "StepTabs");
        steps.SelectedIndex = 1;
        var tabs = Control<TabControl>(window, "PlanTabs");
        tabs.SelectedIndex = 1;
        steps.ApplyTemplate();
        tabs.ApplyTemplate();
        steps.Measure(new Size(940, 760));
        steps.Arrange(new Rect(0, 0, 940, 760));
        steps.UpdateLayout();
        Control<ComboBox>(window, "OriginBox").ApplyTemplate();
        Control<ComboBox>(window, "DestinationBox").ApplyTemplate();
        Control<ComboBox>(window, "AlternateBox").ApplyTemplate();
        DrainDispatcher();
    }

    private static void DrainDispatcher()
    {
        // Do not Invoke at ApplicationIdle: continuous Render/layout work
        // from the themed templates can starve ApplicationIdle forever on a
        // thread with no message loop (CI #151: both tests hit the 30 s
        // RunSta timeout). The window queues its deferred manual-input check
        // at ContextIdle, so pump a frame until a ContextIdle sentinel queued
        // after it has run; a Normal-priority timer bounds the wait and
        // fails fast with a clear message instead of hanging.
        var dispatcher = Dispatcher.CurrentDispatcher;
        var frame = new DispatcherFrame();
        var drained = false;
        var timer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher)
        {
            Interval = TimeSpan.FromSeconds(5)
        };
        timer.Tick += (_, _) => frame.Continue = false;
        timer.Start();
        _ = dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
        {
            drained = true;
            frame.Continue = false;
        }));
        Dispatcher.PushFrame(frame);
        timer.Stop();
        Assert.IsTrue(drained, "Dispatcher did not reach ContextIdle within 5 seconds.");
    }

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

    private static void RunSta(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try { test(); }
            catch (Exception error) { failure = ExceptionDispatchInfo.Capture(error); }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(30)), "WPF regression timed out.");
        failure?.Throw();
    }
}
