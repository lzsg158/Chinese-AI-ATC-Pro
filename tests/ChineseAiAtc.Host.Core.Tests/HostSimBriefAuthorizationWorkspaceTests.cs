using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostSimBriefAuthorizationWorkspaceTests
{
    private static string NewFile() => Path.Combine(
        Directory.CreateTempSubdirectory("ATC simbrief authorization ").FullName,
        HostSimBriefAuthorizationWorkspace.FileName);

    private static void DeleteDirectory(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (directory is not null && Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    [TestMethod]
    public void GrantIsBoundToNormalizedUsernameAndStoresNoPlaintext()
    {
        var path = NewFile();
        try
        {
            var now = new DateTimeOffset(2026, 12, 24, 1, 0, 0, TimeSpan.Zero);
            var workspace = new HostSimBriefAuthorizationWorkspace(path);
            workspace.Load();
            workspace.Grant("  Pilot-01  ", now, TimeSpan.FromDays(30));

            var authorized = workspace.GetAuthorizationFor("pilot-01", now.AddDays(1));
            Assert.AreEqual(SimBriefAuthorizationState.Authorized, authorized.State);
            Assert.AreEqual(now.AddDays(30), authorized.ExpiresAtUtc);
            Assert.AreEqual("simbrief-public:", authorized.CredentialReferenceId!.Substring(0, 16));

            Assert.AreEqual(SimBriefAuthorizationState.NotAuthorized,
                workspace.GetAuthorizationFor("another-pilot", now.AddDays(1)).State);
            var json = File.ReadAllText(path);
            Assert.IsFalse(json.Contains("Pilot-01", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(json.Contains("pilot-01", StringComparison.OrdinalIgnoreCase));
            Assert.AreEqual(workspace.ExpiresAtUtc, now.AddDays(30));
        }
        finally { DeleteDirectory(path); }
    }

    [TestMethod]
    public void ExpiryRevocationAndPersistenceRoundTrip()
    {
        var path = NewFile();
        try
        {
            var now = new DateTimeOffset(2026, 12, 24, 2, 0, 0, TimeSpan.Zero);
            var workspace = new HostSimBriefAuthorizationWorkspace(path);
            workspace.Grant("pilot", now, TimeSpan.FromHours(1));
            Assert.AreEqual(SimBriefAuthorizationState.Expired,
                workspace.GetAuthorizationFor("pilot", now.AddHours(1)).State);

            Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
                workspace.Revoke(now.AddMinutes(-1)));
            Assert.IsTrue(workspace.Revoke(now.AddMinutes(15)));
            Assert.AreEqual(SimBriefAuthorizationState.Revoked,
                workspace.GetAuthorizationFor("pilot", now.AddMinutes(20)).State);
            Assert.AreEqual(now.AddMinutes(15), workspace.RevokedAtUtc);

            var reopened = new HostSimBriefAuthorizationWorkspace(path);
            reopened.Load();
            Assert.IsFalse(reopened.HadLoadWarning);
            Assert.AreEqual(SimBriefAuthorizationState.Revoked,
                reopened.GetAuthorizationFor("pilot", now.AddMinutes(20)).State);

            reopened.Grant("pilot", now.AddHours(2), TimeSpan.FromDays(7));
            Assert.AreEqual(SimBriefAuthorizationState.Authorized,
                reopened.GetAuthorizationFor("pilot", now.AddHours(3)).State);
            Assert.IsNull(reopened.RevokedAtUtc);

            reopened.Clear();
            Assert.IsFalse(File.Exists(path));
            Assert.AreEqual(SimBriefAuthorizationState.NotAuthorized,
                reopened.GetAuthorizationFor("pilot", now.AddHours(3)).State);
        }
        finally { DeleteDirectory(path); }
    }

    [TestMethod]
    public void InvalidAndOversizedFilesFailClosed()
    {
        var path = NewFile();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "{\"version\":1,\"unknown\":true}");
            var workspace = new HostSimBriefAuthorizationWorkspace(path);
            workspace.Load();
            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.AreEqual(SimBriefAuthorizationState.NotAuthorized,
                workspace.GetAuthorizationFor("pilot", DateTimeOffset.UtcNow).State);

            File.WriteAllText(path, new string(' ', 17 * 1024));
            workspace.Load();
            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.AreEqual(SimBriefAuthorizationState.NotAuthorized,
                workspace.GetAuthorizationFor("pilot", DateTimeOffset.UtcNow).State);
        }
        finally { DeleteDirectory(path); }
    }

    [TestMethod]
    public void InvalidGrantInputsAreRejected()
    {
        var path = NewFile();
        try
        {
            var workspace = new HostSimBriefAuthorizationWorkspace(path);
            workspace.Load();
            var now = DateTimeOffset.UtcNow;
            Assert.ThrowsException<ArgumentException>(() => workspace.Grant(" ", now, TimeSpan.FromDays(1)));
            Assert.ThrowsException<ArgumentException>(() => workspace.Grant("bad\nname", now, TimeSpan.FromDays(1)));
            Assert.ThrowsException<ArgumentException>(() => workspace.Grant(
                new string('a', 129), now, TimeSpan.FromDays(1)));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => workspace.Grant("pilot", now, TimeSpan.Zero));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => workspace.Grant("pilot", now,
                HostSimBriefAuthorizationWorkspace.MaximumValidity + TimeSpan.FromSeconds(1)));
            Assert.IsFalse(File.Exists(path));
        }
        finally { DeleteDirectory(path); }
    }
}
