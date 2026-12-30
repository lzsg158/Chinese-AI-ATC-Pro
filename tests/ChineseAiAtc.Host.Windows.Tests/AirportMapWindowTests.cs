using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Polygon = System.Windows.Shapes.Polygon;
using Polyline = System.Windows.Shapes.Polyline;
using Ellipse = System.Windows.Shapes.Ellipse;
using ChineseAiAtc.Host;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Windows.Tests;

[TestClass]
public sealed class AirportMapWindowTests
{
    [TestMethod]
    public void MapWindowConstructsAndDrawsNativeFacilityGeometryWithoutApplication()
    {
        RunSta(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"atc-map-{Guid.NewGuid():N}");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "ChineseAiAtcBridge.exe");
            File.WriteAllText(path, "synthetic test runner");
            try
            {
                var fail = false;
                var queryCount = 0;
                HostCurrentAirportObservation? current = new(
                    HostCurrentAirportState.Identified, "TEST", "测试机场", "TST1", null, null,
                    0, DateTimeOffset.UtcNow, "test", [], [], []);
                var geometry = new HostAirportFacilityGeometryService(() => path,
                    (_, args, _) =>
                    {
                        ++queryCount;
                        Assert.AreEqual("--airport-facility", args[0]);
                        Assert.AreEqual("TST1", args[1]);
                        return Task.FromResult<IReadOnlyList<string>>(fail
                            ? ["""{"type":"connection","status":"open_failed"}"""]
                            : [
                                """{"type":"connection","status":"connected"}""",
                                """{"type":"facility","kind":"airport","icao":"TST1","reportedIcao":"TST1","name64":"Test","lat":30,"lon":110,"runways":1,"taxiPoints":2,"taxiPaths":1,"parkingSpots":1,"taxiNames":0}""",
                                """{"type":"facility","kind":"runway","icao":"TST1","index":0,"lat":30,"lon":110,"headingDeg":90,"lengthM":1000,"widthM":30,"primaryNumber":9,"secondaryNumber":27}""",
                                """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":0,"pointType":1,"biasXM":0,"biasZM":100}""",
                                """{"type":"facility","kind":"taxiPoint","icao":"TST1","index":1,"pointType":1,"biasXM":100,"biasZM":100}""",
                                """{"type":"facility","kind":"taxiPath","icao":"TST1","index":0,"pathType":1,"start":0,"end":1}""",
                                """{"type":"facility","kind":"parking","icao":"TST1","index":0,"name":10,"number":1,"biasXM":100,"biasZM":200}""",
                                """{"type":"facilityResult","icao":"TST1","status":"complete"}"""
                            ]);
                    });
                // XAML's checked events fire inside this constructor, before its
                // canvases exist. Prior to the fix the constructor threw here.
                var window = new AirportMapWindow(new HostAirportMapWorkspace(),
                    () => current, geometryService: geometry);
                try
                {
                    var host = Control<Grid>(window, "MapHost");
                    host.Measure(new Size(800, 500));
                    host.Arrange(new Rect(0, 0, 800, 500));
                    host.UpdateLayout();
                    Assert.IsTrue(host.ActualWidth >= 50 && host.ActualHeight >= 50);
                    var retry = Control<Button>(window, "RetryButton");
                    retry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.AreEqual(1, queryCount);
                    StringAssert.Contains(Control<TextBlock>(window, "AirportTitleText").Text, "TST1 测试机场");
                    StringAssert.Contains(Control<TextBlock>(window, "StatusText").Text, "已自动加载");
                    var canvas = Control<Canvas>(window, "MapCanvas");
                    Assert.IsTrue(canvas.Children.OfType<Polygon>().Any(), "Runway must be drawn.");
                    var taxi = canvas.Children.OfType<Polyline>().Single(shape =>
                        shape.ToolTip?.ToString()?.Contains("宽度未知") == true);
                    Assert.AreEqual(1.5d, taxi.StrokeThickness);
                    var stand = canvas.Children.OfType<Ellipse>().Single(shape =>
                        shape.ToolTip?.ToString()?.Contains("尺寸未知") == true);
                    Assert.AreEqual(6d, stand.Width);
                    Assert.AreEqual(6d, stand.Height);
                    var runway = Control<CheckBox>(window, "RunwayLayerCheckBox");
                    runway.IsChecked = false;
                    Assert.IsFalse(canvas.Children.OfType<Polygon>().Any());
                    runway.IsChecked = true;
                    Assert.IsTrue(canvas.Children.OfType<Polygon>().Any());

                    fail = true;
                    retry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.AreEqual(2, queryCount);
                    StringAssert.Contains(Control<TextBlock>(window, "AirportTitleText").Text, "TST1");
                    Assert.AreEqual(Visibility.Visible, Control<Border>(window, "EmptyStatePanel").Visibility);
                    Assert.AreEqual(0, canvas.Children.Count);

                    current = null;
                    retry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.AreEqual(2, queryCount);
                    StringAssert.Contains(Control<TextBlock>(window, "StatusText").Text, "等待主窗口自动识别");
                }
                finally { window.Close(); }
            }
            finally { Directory.Delete(folder, recursive: true); }
        });
    }

    [TestMethod]
    public void DedicatedGroundWindowsAutomaticallyUseCurrentFacilityData()
    {
        RunSta(() =>
        {
            var folder = Path.Combine(Path.GetTempPath(), $"atc-ground-{Guid.NewGuid():N}");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "ChineseAiAtcBridge.exe");
            File.WriteAllText(path, "synthetic test runner");
            try
            {
                HostCurrentAirportObservation current = new(
                    HostCurrentAirportState.Identified, "TEST", "测试机场", "TST1", null, null,
                    0, DateTimeOffset.UtcNow, "test", [], [], []);
                var geometry = new HostAirportFacilityGeometryService(() => path,
                    (_, _, _) => Task.FromResult<IReadOnlyList<string>>([
                        """{"type":"connection","status":"connected"}""",
                        """{"type":"facility","kind":"airport","icao":"TST1","reportedIcao":"TST1","name64":"Test","lat":30,"lon":110,"runways":1,"taxiPoints":0,"taxiPaths":0,"parkingSpots":0,"taxiNames":0}""",
                        """{"type":"facility","kind":"runway","icao":"TST1","index":0,"lat":30,"lon":110,"headingDeg":90,"lengthM":1000,"widthM":30,"primaryNumber":9,"secondaryNumber":27}""",
                        """{"type":"facilityResult","icao":"TST1","status":"complete"}"""
                    ]));
                var ground = new HostAirportGroundMapWorkspace();
                var twoD = new AirportGroundMapWindow(ground, () => null, () => current, geometry);
                try
                {
                    twoD.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                    Assert.IsNotNull(ground.GetState().Map);
                    StringAssert.Contains(twoD.Title, "TST1");
                }
                finally { twoD.Close(); }
                var ground3D = new HostAirportGround3DWorkspace();
                var threeD = new AirportGround3DWindow(ground3D, () => null, () => current, geometry);
                try
                {
                    threeD.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                    Assert.IsNotNull(ground3D.GetState().GroundMap.Map);
                    Assert.IsTrue(ground3D.GetState().Scene.HasGeometry);
                    StringAssert.Contains(threeD.Title, "TST1");
                }
                finally { threeD.Close(); }
            }
            finally { Directory.Delete(folder, recursive: true); }
        });
    }

    private static T Control<T>(Window window, string name) where T : FrameworkElement =>
        (T)window.FindName(name);

    private static void RunSta(Action test)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try { test(); }
            catch (Exception error) { failure = ExceptionDispatchInfo.Capture(error); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(30)), "STA map test timed out.");
        failure?.Throw();
    }
}
