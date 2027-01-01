using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedChatterTests
{
    [TestMethod]
    public void Pushback_GeneratesAtcLineWithSpokenAirlineCallsign()
    {
        var service = new BackgroundChatterService(random: new Random(1));

        ChatterLine? line = service.Generate("CCA1234", "PARKED", "pushback");

        Assert.IsNotNull(line);
        Assert.IsTrue(line.IsAtc);
        Assert.AreEqual("PUSHBACK", line.NewState);
        Assert.AreEqual("Air China 1234", line.Callsign);
        Assert.IsTrue(line.Text.Contains("Air China 1234"), line.Text);
    }

    [TestMethod]
    public void TakeoffClearance_UsesSuppliedContextSlots()
    {
        var service = new BackgroundChatterService(random: new Random(2));

        ChatterLine? line = service.Generate("CES5678", "TAXIING", "TAKEOFF_ROLL", new Dictionary<string, string>
        {
            ["rwy"] = "36R",
            ["wind"] = "calm",
            ["hdg"] = "090"
        });

        Assert.IsNotNull(line);
        Assert.IsTrue(line.Text.Contains("36R"), line.Text);
        Assert.IsFalse(line.Text.Contains("{"), line.Text);
    }

    [TestMethod]
    public void UnknownTransition_ReturnsNull()
    {
        var service = new BackgroundChatterService(random: new Random(3));

        Assert.IsNull(service.Generate("CCA1234", "PARKED", "LANDING"));
    }

    [TestMethod]
    public void MissingCallsign_GetsGhostCallsign()
    {
        var service = new BackgroundChatterService(random: new Random(4));

        ChatterLine? line = service.Generate("", "TAXIING", "TAKEOFF_ROLL");

        Assert.IsNotNull(line);
        Assert.IsFalse(string.IsNullOrWhiteSpace(line.Callsign));
        Assert.IsTrue(line.Text.Contains(line.Callsign), line.Text);
    }

    [TestMethod]
    public void Disabled_ReturnsNull()
    {
        var service = new BackgroundChatterService(random: new Random(5)) { Enabled = false };

        Assert.IsNull(service.Generate("CCA1234", "PARKED", "PUSHBACK"));
    }

    [TestMethod]
    public void Templates_LoadAllCategoriesAndTransitionsResolve()
    {
        var service = new BackgroundChatterService(random: new Random(6));

        Assert.AreEqual(16, service.TemplateCategoryCount);
        foreach (var item in service.AvailableTransitions().Select(t => t.Split(':')[1]).Distinct())
        {
            Assert.IsTrue(service.HasCategory(item), item);
        }

        Assert.AreEqual("PUSHBACK", BackgroundChatterService.NormalizeState(" pushback "));
        Assert.AreEqual("TAKEOFF_ROLL", BackgroundChatterService.NormalizeState("takeoff roll"));
    }
}
