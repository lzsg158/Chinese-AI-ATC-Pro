using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostChecklistAircraftLinkTests
{
    [TestMethod]
    public void BindingPersistsCaseInsensitivelyAndCanBeRemoved()
    {
        var directory = Path.Combine(Path.GetTempPath(), "checklist-links-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "checklist-aircraft-links.json");
            var workspace = new HostChecklistAircraftLinkWorkspace(path);
            workspace.Bind("  Airbus A320  ", ChecklistAircraftClass.Jet);

            Assert.AreEqual(ChecklistAircraftClass.Jet, workspace.Find("airbus a320"));
            Assert.AreEqual(1, workspace.LinkCount);

            var reloaded = new HostChecklistAircraftLinkWorkspace(path);
            reloaded.Load();
            Assert.AreEqual(ChecklistAircraftClass.Jet, reloaded.Find("Airbus A320"));
            Assert.IsFalse(reloaded.HadLoadWarning);

            Assert.IsTrue(reloaded.Unbind("airbus a320"));
            Assert.IsNull(reloaded.Find("Airbus A320"));
            Assert.AreEqual(0, reloaded.LinkCount);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void InvalidTitleAndClassAreRejectedAndBadEntriesAreWarned()
    {
        var directory = Path.Combine(Path.GetTempPath(), "checklist-links-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "checklist-aircraft-links.json");
            File.WriteAllText(path, "{\"version\":1,\"links\":[{\"title\":\"Good\",\"aircraftClass\":\"Jet\"},{\"title\":\"Bad\",\"aircraftClass\":99},{\"title\":\"Good\",\"aircraftClass\":\"Turboprop\"}]}");
            var workspace = new HostChecklistAircraftLinkWorkspace(path);
            workspace.Load();
            Assert.AreEqual(1, workspace.LinkCount);
            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.AreEqual(ChecklistAircraftClass.Jet, workspace.Find("Good"));

            Assert.ThrowsException<ArgumentException>(() => workspace.Bind(" ", ChecklistAircraftClass.Jet));
            Assert.ThrowsException<ArgumentException>(() => workspace.Bind("A", (ChecklistAircraftClass)999));
            Assert.AreEqual(1, workspace.LinkCount);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void TrackerReportsIdentityChangesWithoutInventingLinks()
    {
        var directory = Path.Combine(Path.GetTempPath(), "checklist-links-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var workspace = new HostChecklistAircraftLinkWorkspace(
                Path.Combine(directory, "checklist-aircraft-links.json"));
            workspace.Bind("Jet One", ChecklistAircraftClass.Jet);
            var tracker = new HostChecklistAircraftLinkTracker(workspace);

            var unavailable = tracker.Observe(new BridgeAircraftIdentity { Message = "missing" });
            Assert.IsTrue(unavailable.IsFirstObservation);
            Assert.IsFalse(unavailable.IsAvailable);
            Assert.IsNull(unavailable.LinkedClass);
            StringAssert.Contains(unavailable.Message, "不猜测机型");

            var linked = tracker.Observe(new BridgeAircraftIdentity { Title = "Jet One", Generation = 1 });
            Assert.IsTrue(linked.IdentityChanged);
            Assert.IsTrue(linked.IsAvailable);
            Assert.AreEqual(ChecklistAircraftClass.Jet, linked.LinkedClass);

            var same = tracker.Observe(new BridgeAircraftIdentity { Title = "Jet One", Generation = 1 });
            Assert.IsFalse(same.IdentityChanged);

            var unlinked = tracker.Observe(new BridgeAircraftIdentity { Title = "Unknown Plane", Generation = 1 });
            Assert.IsTrue(unlinked.IdentityChanged);
            Assert.IsTrue(unlinked.IsAvailable);
            Assert.IsNull(unlinked.LinkedClass);
            StringAssert.Contains(unlinked.Message, "尚未配置检查单联动");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
