using System.IO;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

/// <summary>
/// PC-18 entry integration: app-data catalog as single source of truth,
/// cafe/restricted safe-exit cleanup, marker ownership, policy gating and
/// the R16.13 release-acceptance matrix (observed is never passed).
/// </summary>
[TestClass]
public sealed class HostReleaseAcceptanceLinkageTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 0, 0, 0, TimeSpan.Zero);
    private readonly List<string> _directories = [];

    [TestCleanup]
    public void Cleanup()
    {
        foreach (var directory in _directories)
        {
            try
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "atc-pc18-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        _directories.Add(path);
        return path;
    }

    private static void CreateAllAppData(string root)
    {
        foreach (var entry in AppDataCatalog.Entries)
        {
            if (entry.RelativePath == HostSafeExitService.SessionMarkerFileName)
                continue; // written by BeginSession itself

            var path = Path.Combine(root, entry.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (entry.IsDirectory)
            {
                Directory.CreateDirectory(path);
                File.WriteAllText(Path.Combine(path, "item.json"), "{}");
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, "{}");
                File.WriteAllText(path + ".tmp", "{}");
            }
        }
    }

    private static bool Exists(string root, string relative) =>
        File.Exists(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)))
        || Directory.Exists(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));

    [TestMethod]
    public void CatalogCoversCredentialsAndDerivedListsDoNotDrift()
    {
        var known = InstallationConstants.KnownUserDataPaths;
        foreach (var path in new[]
                 {
                     "account-remember.json", "offline-accounts.json",
                     "cloud-backup-settings.json", "cloud-backup",
                     "bridge-connection.json", "diagnostics",
                     "installer/environment-report.json", "session-policy.json",
                     "msfs-airport-mapping.json", "history", "flights"
                 })
            CollectionAssert.Contains(known.ToList(), path, path);

        var cafe = AppDataCatalog.InternetCafeCleanupEntries.Select(e => e.RelativePath).ToList();
        CollectionAssert.Contains(cafe, "account-remember.json");
        CollectionAssert.Contains(cafe, "offline-accounts.json");
        CollectionAssert.Contains(cafe, "cloud-backup");
        CollectionAssert.DoesNotContain(cafe, "session-policy.json");
        CollectionAssert.DoesNotContain(cafe, "msfs-airport-mapping.json");
        CollectionAssert.DoesNotContain(cafe, "audio-settings.json");

        var restricted = AppDataCatalog.RestrictedCleanupEntries.Select(e => e.RelativePath).ToList();
        CollectionAssert.Contains(restricted, "account-remember.json");
        CollectionAssert.DoesNotContain(restricted, "history");
        CollectionAssert.DoesNotContain(restricted, "flights");
        Assert.IsTrue(AppDataCatalog.Entries.All(e => e.Reason.Length > 0));
        Assert.AreEqual(AppDataCatalog.Entries.Count,
            AppDataCatalog.Entries.Select(e => e.RelativePath).Distinct().Count());
    }

    [TestMethod]
    public void InternetCafeExitDeletesCredentialsDirsAndTmpButKeepsPolicyMappingPreferences()
    {
        var root = NewDirectory();
        CreateAllAppData(root);
        var service = new HostSafeExitService(root, _ => Now, () => Now);
        Assert.IsTrue(service.BeginSession(3001, internetCafeMode: true).Succeeded);

        var exit = service.CompleteSession(HostSessionPolicy.InternetCafe);

        Assert.IsTrue(exit.Succeeded, exit.Message);
        foreach (var path in new[]
                 {
                     "account-remember.json", "account-remember.json.tmp",
                     "offline-accounts.json", "cloud-backup-settings.json",
                     "cloud-backup", "bridge-connection.json", "diagnostics",
                     "installer/environment-report.json", "history", "flights",
                     "simbrief-authorization.json", "doubao-stt-settings.json"
                 })
            Assert.IsFalse(Exists(root, path), path);
        foreach (var path in new[]
                 {
                     "session-policy.json", "msfs-airport-mapping.json",
                     "audio-settings.json", "aircraft-profiles.json"
                 })
            Assert.IsTrue(Exists(root, path), path);
        Assert.IsFalse(File.Exists(service.SessionMarkerPath));
    }

    [TestMethod]
    public void CorruptPolicyIsRestrictedAndExitCleansCredentialsOnly()
    {
        var root = NewDirectory();
        CreateAllAppData(root);
        var service = new HostSafeExitService(root, _ => Now, () => Now);
        File.WriteAllText(service.PolicyPath, "{\"schemaVersion\":1,\"internetCafeMode\":\"yes\"}");

        var policy = service.LoadPolicy(out var message);
        Assert.AreEqual(HostSessionPolicy.Invalid, policy);
        Assert.IsTrue(message.Length > 0);
        Assert.IsFalse(service.LoadInternetCafeMode(out _));

        Assert.IsTrue(service.BeginSession(3002, internetCafeMode: false).Succeeded);
        var exit = service.CompleteSession(policy);

        Assert.IsTrue(exit.Succeeded, exit.Message);
        Assert.IsFalse(Exists(root, "account-remember.json"));
        Assert.IsFalse(Exists(root, "offline-accounts.json"));
        Assert.IsFalse(Exists(root, "cloud-backup"));
        Assert.IsTrue(Exists(root, "history"));
        Assert.IsTrue(Exists(root, "flights"));
        Assert.IsTrue(Exists(root, "session-policy.json"));
    }

    [TestMethod]
    public void MissingPolicyIsHomeAndValidPoliciesRoundTrip()
    {
        var root = NewDirectory();
        var service = new HostSafeExitService(root, utcNow: () => Now);
        Assert.AreEqual(HostSessionPolicy.Home, service.LoadPolicy(out var missing));
        Assert.AreEqual(string.Empty, missing);
        Assert.IsTrue(service.SaveInternetCafeMode(true).Succeeded);
        Assert.AreEqual(HostSessionPolicy.InternetCafe, service.LoadPolicy(out _));
        Assert.IsTrue(service.SaveInternetCafeMode(false).Succeeded);
        Assert.AreEqual(HostSessionPolicy.Home, service.LoadPolicy(out _));
    }

    [TestMethod]
    public void CompleteSessionRefusesAnotherInstancesMarker()
    {
        var root = NewDirectory();
        CreateAllAppData(root);
        var owner = new HostSafeExitService(root, _ => Now, () => Now);
        var begun = owner.BeginSession(3003, internetCafeMode: true);
        Assert.IsTrue(begun.Succeeded);
        Assert.IsTrue(begun.SessionId.Length > 0);

        var other = new HostSafeExitService(root, _ => Now, () => Now);
        var refused = other.CompleteSession(HostSessionPolicy.InternetCafe);

        Assert.IsFalse(refused.Succeeded);
        Assert.IsTrue(File.Exists(owner.SessionMarkerPath));
        Assert.IsTrue(Exists(root, "account-remember.json"));

        var own = owner.CompleteSession(HostSessionPolicy.InternetCafe);
        Assert.IsTrue(own.Succeeded, own.Message);
        Assert.IsFalse(File.Exists(owner.SessionMarkerPath));
        Assert.IsFalse(Exists(root, "account-remember.json"));
    }

    [TestMethod]
    public void RecoveryWithCorruptPolicyCleansCredentialsOnly()
    {
        var root = NewDirectory();
        CreateAllAppData(root);
        var first = new HostSafeExitService(root, _ => Now, () => Now);
        Assert.IsTrue(first.BeginSession(3004, internetCafeMode: false).Succeeded);
        File.WriteAllText(first.PolicyPath, "not json");

        var next = new HostSafeExitService(root, _ => null, () => Now);
        var recovered = next.RecoverPreviousSession();

        Assert.IsTrue(recovered.Succeeded, recovered.Message);
        Assert.IsTrue(recovered.CleanedUp);
        Assert.IsFalse(Exists(root, "account-remember.json"));
        Assert.IsTrue(Exists(root, "history"));
        Assert.IsTrue(Exists(root, "flights"));
        Assert.IsFalse(File.Exists(next.SessionMarkerPath));
    }

    [TestMethod]
    public void GateAllowsHomeAndDeniesCafeRestrictedAndIllegalPolicy()
    {
        var home = HostReleaseAcceptanceLinkage.GateFor(HostSessionPolicy.Home);
        Assert.IsTrue(home.AllowAutoLogin && home.AllowRememberLogin && home.AllowAutoBackup);

        foreach (var policy in new[]
                 {
                     HostSessionPolicy.InternetCafe, HostSessionPolicy.Invalid,
                     (HostSessionPolicy)99
                 })
        {
            var gate = HostReleaseAcceptanceLinkage.GateFor(policy);
            Assert.IsFalse(gate.AllowAutoLogin, policy.ToString());
            Assert.IsFalse(gate.AllowRememberLogin, policy.ToString());
            Assert.IsFalse(gate.AllowAutoBackup, policy.ToString());
            Assert.IsTrue(gate.LocalAtcAlwaysAllowed, policy.ToString());
        }
    }

    [TestMethod]
    public void MatrixDefaultsNotTestedAndObservationNeverPasses()
    {
        var linkage = new HostReleaseAcceptanceLinkage(HostSessionPolicy.Home, () => Now);
        Assert.AreEqual("Incomplete 0/14", linkage.Live05Status);
        Assert.AreEqual(HostReleaseCellStatus.NotTested,
            linkage.CellStatus(HostReleaseEnvironment.Home, HostReleaseFlow.Uninstall));

        Assert.IsTrue(linkage.Observe(HostReleaseEnvironment.Home, HostReleaseFlow.Uninstall));
        Assert.AreEqual(HostReleaseCellStatus.Observed,
            linkage.CellStatus(HostReleaseEnvironment.Home, HostReleaseFlow.Uninstall));
        Assert.AreEqual(0, linkage.PassedCount);
        Assert.AreEqual("Incomplete 0/14", linkage.Live05Status);

        Assert.IsFalse(linkage.Observe((HostReleaseEnvironment)99, HostReleaseFlow.Uninstall));
        Assert.IsFalse(linkage.Observe(HostReleaseEnvironment.Home, (HostReleaseFlow)99));
    }

    private static string Evidence(string environment, string flow, string result = "passed",
        string commit = "3112e67", string sha = null!, string observed = "2026-12-30T00:00:00Z",
        string extra = "") =>
        "{\"schemaVersion\":1,\"commit\":\"" + commit + "\",\"version\":\"0.1.0\","
        + "\"environment\":\"" + environment + "\",\"flow\":\"" + flow + "\","
        + "\"result\":\"" + result + "\",\"evidenceSha256\":\""
        + (sha ?? new string('a', 64)) + "\",\"observedAtUtc\":\"" + observed + "\"" + extra + "}";

    [TestMethod]
    public void EvidenceRegistrationIsStrictAndFourteenPassedCompletesLive05()
    {
        var linkage = new HostReleaseAcceptanceLinkage(HostSessionPolicy.Home, () => Now);

        foreach (var bad in new[]
                 {
                     null, "", "not json",
                     Evidence("home", "uninstall", sha: "xyz"),
                     Evidence("home", "uninstall", commit: "not-hex!"),
                     Evidence("moon", "uninstall"),
                     Evidence("home", "teleport"),
                     Evidence("home", "uninstall", result: "maybe"),
                     Evidence("home", "uninstall", observed: "2999-01-01T00:00:00Z"),
                     Evidence("home", "uninstall", extra: ",\"note\":\"C:\\\\Users\\\\someone\""),
                     Evidence("home", "uninstall", extra: ",\"flow\":\"uninstall\"")
                 })
        {
            var rejected = linkage.RegisterEvidence(bad);
            Assert.IsFalse(rejected.Accepted, bad ?? "<null>");
            Assert.IsTrue(rejected.Issues.Count > 0);
        }
        Assert.AreEqual(0, linkage.PassedCount);

        var flows = new[]
        {
            "environmentDetection", "installUpdate", "configurationPersistence",
            "safeExitCleanup", "uninstall", "accountLogin", "offlineLocalAtcContinuity"
        };
        foreach (var environment in new[] { "home", "internetCafe" })
            foreach (var flow in flows)
                Assert.IsTrue(linkage.RegisterEvidence(Evidence(environment, flow)).Accepted,
                    environment + "/" + flow);

        Assert.AreEqual(14, linkage.PassedCount);
        Assert.AreEqual("Passed", linkage.Live05Status);

        // Observation never downgrades a passed cell.
        linkage.Observe(HostReleaseEnvironment.Home, HostReleaseFlow.Uninstall);
        Assert.AreEqual(HostReleaseCellStatus.Passed,
            linkage.CellStatus(HostReleaseEnvironment.Home, HostReleaseFlow.Uninstall));
    }

    [TestMethod]
    public void SignalsObserveOnlyTheirCellsAndExportIsSanitized()
    {
        var root = NewDirectory();
        var linkage = new HostReleaseAcceptanceLinkage(HostSessionPolicy.InternetCafe, () => Now);
        linkage.ObserveEnvironmentReport(new HostEnvironmentReportSummary(true, true, true, "ok"));
        linkage.ObserveUpdateCheck(new HostUpdateCheckResult(HostUpdateStatus.UpToDate, "ok"));
        linkage.ObserveUpdateCheck(new HostUpdateCheckResult(HostUpdateStatus.NotConfigured, "none"));
        linkage.ObserveUpdateCheck(null);
        var accountCloud = new HostAccountCloudLinkage(
            Path.Combine(root, "offline-accounts.json"),
            Path.Combine(root, "flights"), root, () => Now);
        linkage.ObserveContinuity(accountCloud);

        Assert.AreEqual(HostReleaseCellStatus.Observed, linkage.CellStatus(
            HostReleaseEnvironment.InternetCafe, HostReleaseFlow.EnvironmentDetection));
        Assert.AreEqual(HostReleaseCellStatus.Observed, linkage.CellStatus(
            HostReleaseEnvironment.InternetCafe, HostReleaseFlow.InstallUpdate));
        Assert.AreEqual(HostReleaseCellStatus.Observed, linkage.CellStatus(
            HostReleaseEnvironment.InternetCafe, HostReleaseFlow.OfflineLocalAtcContinuity));
        Assert.AreEqual(HostReleaseCellStatus.NotTested, linkage.CellStatus(
            HostReleaseEnvironment.Home, HostReleaseFlow.EnvironmentDetection));
        Assert.AreEqual(0, linkage.PassedCount);

        var export = linkage.ExportJson();
        StringAssert.Contains(export, "Incomplete 0/14");
        Assert.IsFalse(export.Contains(root, StringComparison.Ordinal));
        if (Environment.UserName.Length > 2)
            Assert.IsFalse(export.Contains(Environment.UserName, StringComparison.Ordinal));
        Assert.IsFalse(export.Contains(":\\", StringComparison.Ordinal));

        // Restricted sessions observe nothing (no matrix row to attribute to).
        var restricted = new HostReleaseAcceptanceLinkage(HostSessionPolicy.Invalid, () => Now);
        restricted.ObserveEnvironmentReport(new HostEnvironmentReportSummary(true, true, true, "ok"));
        Assert.AreEqual(0, restricted.ObservedCount);
    }
}
