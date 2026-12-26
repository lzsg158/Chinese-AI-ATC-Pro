using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class InstallationPlanServiceTests
{
    private const string HashA = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private const string HashB = "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";

    private static SetupManifest Manifest => new(1, InstallationConstants.ProductId, "1.2.0",
        InstallationConstants.SetupExecutableName, [new SetupFileEntry("app/ChineseAiAtc.Host.exe", 100, HashA)]);

    [TestMethod]
    public void ValidManifestPlansSkipAndWriteByChecksum()
    {
        var manifest = Manifest with
        {
            Files = [new SetupFileEntry("a.exe", 1, HashA), new SetupFileEntry("b.exe", 2, HashB)]
        };
        var plan = InstallationPlanService.BuildInstallPlan(manifest,
            new Dictionary<string, string> { ["a.exe"] = HashA, ["b.exe"] = HashA });
        Assert.IsTrue(plan.IsValid);
        Assert.AreEqual(InstallOperationKind.Skip, plan.Operations[0].Kind);
        Assert.AreEqual(InstallOperationKind.Write, plan.Operations[1].Kind);
    }

    [TestMethod]
    public void ManifestRejectsTraversalBadHashAndDuplicate()
    {
        var manifest = Manifest with
        {
            Files =
            [
                new SetupFileEntry("../evil.exe", 1, HashA),
                new SetupFileEntry("ok.exe", 1, "not-a-hash"),
                new SetupFileEntry("ok.exe", 1, HashA)
            ]
        };
        var issues = InstallationPlanService.Validate(manifest);
        Assert.IsTrue(issues.Count >= 3);
        Assert.IsFalse(InstallationPlanService.BuildInstallPlan(manifest, null).IsValid);
    }

    [TestMethod]
    public void UpdateMustBeStrictlyNewer()
    {
        Assert.AreEqual(0, InstallationPlanService.ValidateUpdate("1.2.0", "1.2.1").Count);
        Assert.AreEqual(1, InstallationPlanService.ValidateUpdate("1.2.0", "1.2.0").Count);
        Assert.AreEqual(1, InstallationPlanService.ValidateUpdate("1.2.0", "1.1.9").Count);
        Assert.AreEqual(1, InstallationPlanService.ValidateUpdate("bad", "1.2.1").Count);
    }

    [TestMethod]
    public void UninstallRetainsUserDataUnlessExplicitlyRequested()
    {
        var installed = new HashSet<string> { "a.exe" };
        var manifest = Manifest with { Files = [new SetupFileEntry("a.exe", 1, HashA)] };
        var retain = InstallationPlanService.BuildUninstallPlan(manifest, installed);
        Assert.IsTrue(retain.IsValid);
        CollectionAssert.Contains(retain.FilesToRemove.ToList(), "a.exe");
        CollectionAssert.Contains(retain.UserDataRetained.ToList(), "history");

        var remove = InstallationPlanService.BuildUninstallPlan(manifest, installed, true);
        Assert.AreEqual(0, remove.UserDataRetained.Count);
    }
}
