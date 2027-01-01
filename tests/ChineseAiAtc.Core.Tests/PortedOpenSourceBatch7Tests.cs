using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class JoystickDeviceNameResolverTests
{
    [TestMethod]
    public void ResolvesOemNameByHardwareKey()
    {
        var name = JoystickDeviceNameResolver.Resolve(
            0x044F, 0xB10A, null, "PC Joystick", key => key == "VID_044F&PID_B10A" ? "Thrustmaster T.16000M" : null);
        Assert.AreEqual("Thrustmaster T.16000M", name);
    }

    [TestMethod]
    public void FallsBackToRegistryKeyWhenHardwareMappingMissing()
    {
        var name = JoystickDeviceNameResolver.Resolve(
            0x1234, 0x5678, "Saitek X52", "PC Joystick", key => key == "Saitek X52" ? "Saitek X52 Pro" : null);
        Assert.AreEqual("Saitek X52 Pro", name);
    }

    [TestMethod]
    public void IgnoresGenericDriverNamesAndDirectInputKey()
    {
        var queried = new List<string>();
        var name = JoystickDeviceNameResolver.Resolve(
            0x1234, 0x5678, "DINPUT.DLL", "PC Joystick", key => { queried.Add(key); return null; });
        Assert.AreEqual("Game controller (VID_1234 PID_5678)", name);
        Assert.IsTrue(queried.All(k => !k.Equals("DINPUT.DLL", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void DetectsGenericDriverNames()
    {
        Assert.IsTrue(JoystickDeviceNameResolver.LooksLikeGenericDriverName("PC Joystick Driver"));
        Assert.IsTrue(JoystickDeviceNameResolver.LooksLikeGenericDriverName("Joystick"));
        Assert.IsTrue(JoystickDeviceNameResolver.LooksLikeGenericDriverName(null));
        Assert.IsFalse(JoystickDeviceNameResolver.LooksLikeGenericDriverName("Saitek X52"));
    }
}

[TestClass]
public sealed class JoystickPushToTalkMonitorTests
{
    private static JoystickButtonBinding Binding => new(1, "Stick", 0);

    [TestMethod]
    public void PressReleaseWithSingleBinding()
    {
        var monitor = new JoystickPushToTalkMonitor();
        monitor.Configure(Binding, enabled: true);
        Assert.AreEqual(JoystickPushToTalkTransition.Pressed, monitor.OnButtonState(1, 0, true));
        Assert.IsTrue(monitor.IsPressed);
        Assert.AreEqual(JoystickPushToTalkTransition.None, monitor.OnButtonState(1, 0, true));
        Assert.AreEqual(JoystickPushToTalkTransition.None, monitor.OnButtonState(2, 0, true));
        Assert.AreEqual(JoystickPushToTalkTransition.None, monitor.OnButtonState(1, 1, false));
        Assert.AreEqual(JoystickPushToTalkTransition.Released, monitor.OnButtonState(1, 0, false));
        Assert.IsFalse(monitor.IsPressed);
    }

    [TestMethod]
    public void DeviceDisconnectReleasesHeldButton()
    {
        var monitor = new JoystickPushToTalkMonitor();
        monitor.Configure(Binding, enabled: true);
        monitor.OnButtonState(1, 0, true);
        Assert.AreEqual(JoystickPushToTalkTransition.Released, monitor.OnDeviceDisconnected(1));
        Assert.AreEqual(JoystickPushToTalkTransition.None, monitor.OnDeviceDisconnected(1));
        Assert.AreEqual(JoystickPushToTalkTransition.None, monitor.OnDeviceDisconnected(2));
    }

    [TestMethod]
    public void DisabledOrReconfiguredResetsState()
    {
        var monitor = new JoystickPushToTalkMonitor();
        monitor.Configure(Binding, enabled: false);
        Assert.AreEqual(JoystickPushToTalkTransition.None, monitor.OnButtonState(1, 0, true));

        monitor.Configure(Binding, enabled: true);
        monitor.OnButtonState(1, 0, true);
        monitor.Configure(Binding, enabled: true);
        Assert.IsFalse(monitor.IsPressed);
        Assert.AreEqual(JoystickPushToTalkTransition.Pressed, monitor.OnButtonState(1, 0, true));
    }
}

[TestClass]
public sealed class CenterSectorNamingTests
{
    [TestMethod]
    public void PicksLongestRunwayWithinNamingRadius()
    {
        var airports = new[]
        {
            new CenterNamedAirport { Icao = "ZBAA", Name = "北京首都", Latitude = 40.08, Longitude = 116.58, LongestRunwayMeters = 3800 },
            new CenterNamedAirport { Icao = "ZBTJ", Name = "天津滨海", Latitude = 39.12, Longitude = 117.35, LongestRunwayMeters = 3600 },
            new CenterNamedAirport { Icao = "FAR", Name = "远处机场", Latitude = 45.0, Longitude = 116.0, LongestRunwayMeters = 4500 }
        };
        var result = CenterSectorNaming.Resolve(40.0, 116.6, airports);
        Assert.IsNotNull(result);
        Assert.AreEqual("北京首都 区调", result!.SuggestedName);
        Assert.AreEqual("ZBAA", result.AirportIcao);
    }

    [TestMethod]
    public void IgnoresAirportsBeyondRadiusAndFallsBack()
    {
        var airports = new[]
        {
            new CenterNamedAirport { Icao = "FAR", Name = "远处机场", Latitude = 45.0, Longitude = 116.0, LongestRunwayMeters = 4500 }
        };
        var fallback = CenterSectorNaming.Resolve(40.0, 116.6, airports, "DEMO-01 区调");
        Assert.IsNotNull(fallback);
        Assert.AreEqual("DEMO-01 区调", fallback!.SuggestedName);
        Assert.IsNull(fallback.AirportIcao);

        Assert.IsNull(CenterSectorNaming.Resolve(40.0, 116.6, airports));
        Assert.IsNull(CenterSectorNaming.Resolve(40.0, 116.6, null));
    }
}

[TestClass]
public sealed class AppStoragePathsTests
{
    [TestMethod]
    public void BuildsUserDataAndContentPaths()
    {
        var root = Path.Combine(Path.GetTempPath(), "atc-root");
        var data = Path.Combine(Path.GetTempPath(), "atc-data");
        var paths = new AppStoragePaths(data, root);
        Assert.AreEqual(Path.Combine(data, "history.db"), paths.DatabasePath);
        Assert.AreEqual(Path.Combine(data, "logs"), paths.LogDirectory);
        Assert.AreEqual(Path.Combine(data, "flightplans"), paths.FlightPlanCacheDirectory);
        Assert.AreEqual(Path.Combine(root, "prompts"), paths.PromptDirectory);
        Assert.AreEqual(Path.Combine(root, "data"), paths.DataDirectory);
    }

    [TestMethod]
    public void DefaultUsesApplicationNameUnderLocalApplicationData()
    {
        var paths = new AppStoragePaths("ChineseAiAtcProTest");
        Assert.AreEqual("ChineseAiAtcProTest", paths.ProductName);
        Assert.IsTrue(paths.ApplicationDataDirectory.EndsWith("ChineseAiAtcProTest", StringComparison.Ordinal));
        Assert.IsTrue(paths.DatabasePath.EndsWith(Path.Combine("ChineseAiAtcProTest", "history.db"), StringComparison.Ordinal));
    }
}
