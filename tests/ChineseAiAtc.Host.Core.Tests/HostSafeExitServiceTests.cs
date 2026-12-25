using System.IO;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostSafeExitServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 0, 0, 0, TimeSpan.Zero);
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
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private string NewDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "atc-safe-exit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        _directories.Add(path);
        return path;
    }

    private static void CreateSessionArtifacts(string root)
    {
        File.WriteAllText(Path.Combine(root, "simbrief-authorization.json"), "{}");
        File.WriteAllText(Path.Combine(root, "simbrief-settings.json"), "{}");
        File.WriteAllText(Path.Combine(root, "doubao-stt-settings.json"), "{}");
        File.WriteAllText(Path.Combine(root, "doubao-tts-settings.json"), "{}");
        File.WriteAllText(Path.Combine(root, "processed-events.jsonl"), "{}\n");
        File.WriteAllText(Path.Combine(root, "flight-identities.jsonl"), "{}\n");
        var history = Path.Combine(root, "history");
        var flights = Path.Combine(root, "flights");
        Directory.CreateDirectory(history);
        Directory.CreateDirectory(flights);
        File.WriteAllText(Path.Combine(history, "session.jsonl"), "{}\n");
        File.WriteAllText(Path.Combine(flights, "flight.jsonl"), "{}\n");
    }

    private static void CreatePreferences(string root)
    {
        File.WriteAllText(Path.Combine(root, "audio-settings.json"), "{}");
        File.WriteAllText(Path.Combine(root, "aircraft-profiles.json"), "{}");
        File.WriteAllText(Path.Combine(root, "readback-trigger.json"), "{}");
    }

    [TestMethod]
    public void HomeExitKeepsPersistentDataAndRemovesMarker()
    {
        var root = NewDirectory();
        CreateSessionArtifacts(root);
        CreatePreferences(root);
        var service = new HostSafeExitService(root,
            processStartedAtUtc: _ => Now, utcNow: () => Now);

        var begin = service.BeginSession(1001, internetCafeMode: false);
        Assert.IsTrue(begin.Succeeded, begin.Message);
        Assert.IsTrue(File.Exists(service.SessionMarkerPath));

        var exit = service.CompleteSession(internetCafeMode: false);

        Assert.IsTrue(exit.Succeeded, exit.Message);
        Assert.IsFalse(exit.CleanedUp);
        Assert.IsFalse(File.Exists(service.SessionMarkerPath));
        Assert.IsTrue(File.Exists(Path.Combine(root, "simbrief-settings.json")));
        Assert.IsTrue(File.Exists(Path.Combine(root, "history", "session.jsonl")));
        Assert.IsTrue(File.Exists(Path.Combine(root, "flights", "flight.jsonl")));
    }

    [TestMethod]
    public void InternetCafeExitCleansCredentialsAndSessionFilesButKeepsPreferences()
    {
        var root = NewDirectory();
        CreateSessionArtifacts(root);
        CreatePreferences(root);
        var service = new HostSafeExitService(root,
            processStartedAtUtc: _ => Now, utcNow: () => Now);

        var begin = service.BeginSession(1002, internetCafeMode: true);
        Assert.IsTrue(begin.Succeeded, begin.Message);

        var exit = service.CompleteSession(internetCafeMode: true);

        Assert.IsTrue(exit.Succeeded, exit.Message);
        Assert.IsTrue(exit.CleanedUp);
        Assert.IsFalse(File.Exists(service.SessionMarkerPath));
        Assert.IsFalse(File.Exists(Path.Combine(root, "simbrief-authorization.json")));
        Assert.IsFalse(File.Exists(Path.Combine(root, "simbrief-settings.json")));
        Assert.IsFalse(File.Exists(Path.Combine(root, "doubao-stt-settings.json")));
        Assert.IsFalse(File.Exists(Path.Combine(root, "doubao-tts-settings.json")));
        Assert.IsFalse(File.Exists(Path.Combine(root, "processed-events.jsonl")));
        Assert.IsFalse(File.Exists(Path.Combine(root, "flight-identities.jsonl")));
        Assert.IsFalse(Directory.Exists(Path.Combine(root, "history")));
        Assert.IsFalse(Directory.Exists(Path.Combine(root, "flights")));
        Assert.IsTrue(File.Exists(Path.Combine(root, "audio-settings.json")));
        Assert.IsTrue(File.Exists(Path.Combine(root, "aircraft-profiles.json")));
        Assert.IsTrue(File.Exists(Path.Combine(root, "readback-trigger.json")));
        CollectionAssert.Contains(exit.RemovedFiles.ToList(), "simbrief-settings.json");
        CollectionAssert.Contains(exit.RemovedDirectories.ToList(), "history");
        Assert.AreEqual(0, exit.Issues.Count);
    }

    [TestMethod]
    public void AbnormalInternetCafeExitIsCleanedOnNextStart()
    {
        var root = NewDirectory();
        CreateSessionArtifacts(root);
        CreatePreferences(root);
        var first = new HostSafeExitService(root,
            processStartedAtUtc: _ => Now, utcNow: () => Now);
        Assert.IsTrue(first.BeginSession(2001, internetCafeMode: true).Succeeded);
        Assert.IsTrue(File.Exists(first.SessionMarkerPath));

        var next = new HostSafeExitService(root,
            processStartedAtUtc: _ => null, utcNow: () => Now);
        var recovered = next.RecoverPreviousSession();

        Assert.IsTrue(recovered.Succeeded, recovered.Message);
        Assert.IsTrue(recovered.HadSession);
        Assert.IsTrue(recovered.CleanedUp);
        Assert.IsFalse(File.Exists(next.SessionMarkerPath));
        Assert.IsFalse(File.Exists(Path.Combine(root, "simbrief-settings.json")));
        Assert.IsFalse(Directory.Exists(Path.Combine(root, "history")));
        Assert.IsTrue(File.Exists(Path.Combine(root, "audio-settings.json")));
    }

    [TestMethod]
    public void LivePreviousSessionMarkerIsPreserved()
    {
        var root = NewDirectory();
        CreateSessionArtifacts(root);
        var first = new HostSafeExitService(root,
            processStartedAtUtc: _ => Now, utcNow: () => Now);
        Assert.IsTrue(first.BeginSession(2002, internetCafeMode: true).Succeeded);

        var next = new HostSafeExitService(root,
            processStartedAtUtc: _ => Now, utcNow: () => Now);
        var recovered = next.RecoverPreviousSession();

        Assert.IsTrue(recovered.Succeeded, recovered.Message);
        Assert.IsTrue(recovered.HadSession);
        Assert.IsFalse(recovered.CleanedUp);
        Assert.IsTrue(File.Exists(next.SessionMarkerPath));
        Assert.IsTrue(File.Exists(Path.Combine(root, "simbrief-settings.json")));
        Assert.IsTrue(Directory.Exists(Path.Combine(root, "history")));
    }

    [TestMethod]
    public void InvalidMarkerIsReportedAndNothingIsDeleted()
    {
        var root = NewDirectory();
        CreateSessionArtifacts(root);
        File.WriteAllText(Path.Combine(root, HostSafeExitService.SessionMarkerFileName),
            "{\"schemaVersion\":1}");

        var service = new HostSafeExitService(root,
            processStartedAtUtc: _ => null, utcNow: () => Now);
        var recovered = service.RecoverPreviousSession();

        Assert.IsFalse(recovered.Succeeded);
        Assert.IsTrue(recovered.HadSession);
        Assert.IsFalse(recovered.CleanedUp);
        Assert.IsTrue(recovered.Issues.Count > 0);
        Assert.IsTrue(File.Exists(service.SessionMarkerPath));
        Assert.IsTrue(File.Exists(Path.Combine(root, "simbrief-settings.json")));
        Assert.IsTrue(Directory.Exists(Path.Combine(root, "history")));
    }

    [TestMethod]
    public void AbnormalHomeExitOnlyRemovesMarker()
    {
        var root = NewDirectory();
        CreateSessionArtifacts(root);
        var first = new HostSafeExitService(root,
            processStartedAtUtc: _ => Now, utcNow: () => Now);
        Assert.IsTrue(first.BeginSession(2003, internetCafeMode: false).Succeeded);

        var next = new HostSafeExitService(root,
            processStartedAtUtc: _ => null, utcNow: () => Now);
        var recovered = next.RecoverPreviousSession();

        Assert.IsTrue(recovered.Succeeded, recovered.Message);
        Assert.IsTrue(recovered.HadSession);
        Assert.IsFalse(recovered.CleanedUp);
        Assert.IsFalse(File.Exists(next.SessionMarkerPath));
        Assert.IsTrue(File.Exists(Path.Combine(root, "simbrief-settings.json")));
        Assert.IsTrue(Directory.Exists(Path.Combine(root, "history")));
    }

    [TestMethod]
    public void RecoveryHonorsPolicyEnabledAfterSessionStart()
    {
        var root = NewDirectory();
        CreateSessionArtifacts(root);
        var first = new HostSafeExitService(root,
            processStartedAtUtc: _ => Now, utcNow: () => Now);
        Assert.IsTrue(first.BeginSession(2005, internetCafeMode: false).Succeeded);
        Assert.IsTrue(first.SaveInternetCafeMode(true).Succeeded);

        var next = new HostSafeExitService(root,
            processStartedAtUtc: _ => null, utcNow: () => Now);
        var recovered = next.RecoverPreviousSession();

        Assert.IsTrue(recovered.Succeeded, recovered.Message);
        Assert.IsTrue(recovered.CleanedUp);
        Assert.IsFalse(File.Exists(Path.Combine(root, "simbrief-settings.json")));
        Assert.IsFalse(Directory.Exists(Path.Combine(root, "history")));
    }

    [TestMethod]
    public void InternetCafePolicyRoundTripsAndInvalidPolicyFallsBackToHome()
    {
        var root = NewDirectory();
        var service = new HostSafeExitService(root, utcNow: () => Now);

        Assert.IsFalse(service.LoadInternetCafeMode(out var missingMessage));
        Assert.AreEqual(string.Empty, missingMessage);
        Assert.IsTrue(service.SaveInternetCafeMode(true).Succeeded);
        Assert.IsTrue(service.LoadInternetCafeMode(out var onMessage));
        Assert.AreEqual(string.Empty, onMessage);
        Assert.IsTrue(service.SaveInternetCafeMode(false).Succeeded);
        Assert.IsFalse(service.LoadInternetCafeMode(out var offMessage));
        Assert.AreEqual(string.Empty, offMessage);

        File.WriteAllText(service.PolicyPath, "{\"schemaVersion\":1,\"internetCafeMode\":\"yes\"}");
        Assert.IsFalse(service.LoadInternetCafeMode(out var invalidMessage));
        Assert.IsTrue(invalidMessage.Length > 0);
    }

    [TestMethod]
    public void BeginRefusesToOverwriteAnExistingMarker()
    {
        var root = NewDirectory();
        var service = new HostSafeExitService(root,
            processStartedAtUtc: _ => Now, utcNow: () => Now);
        Assert.IsTrue(service.BeginSession(2004, internetCafeMode: true).Succeeded);

        var second = service.BeginSession(2005, internetCafeMode: true);

        Assert.IsFalse(second.Succeeded);
        Assert.IsTrue(second.Issues.Count > 0);
    }
}
