using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostUnifiedPackageManifestTests
{
    private string _dir = string.Empty;

    [TestInitialize]
    public void Init()
    {
        _dir = Path.Combine(Path.GetTempPath(), "atc-unified-pkg-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        foreach (var required in HostUnifiedPackageManifestBuilder.RequiredRelativePaths)
            WritePackageFile(required, "content-of-" + required);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private void WritePackageFile(string relativePath, string content)
    {
        var path = Path.Combine(_dir, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    [TestMethod]
    public void Build_ListsAllFilesSortedWithSha256AndVersionInfo()
    {
        WritePackageFile("extra/readme.txt", "hello");
        var created = new DateTimeOffset(2026, 12, 30, 4, 0, 0, TimeSpan.Zero);

        var manifest = HostUnifiedPackageManifestBuilder.Build(
            _dir, "0.2.0", "a85b076", created);

        Assert.AreEqual(1, manifest.SchemaVersion);
        Assert.AreEqual("0.2.0", manifest.Version);
        Assert.AreEqual("a85b076", manifest.CommitSha);
        Assert.AreEqual("win-x64", manifest.Target);
        Assert.AreEqual("bridge/ChineseAiAtcBridge.exe", manifest.BridgeExecutable);
        Assert.AreEqual("not-run", manifest.LiveSimulatorValidation);
        Assert.AreEqual(
            HostUnifiedPackageManifestBuilder.RequiredRelativePaths.Count + 1,
            manifest.Files.Count);
        var paths = manifest.Files.Select(file => file.RelativePath).ToArray();
        CollectionAssert.AreEqual(
            paths.OrderBy(path => path, StringComparer.Ordinal).ToArray(), paths);

        var readme = manifest.Files.Single(file => file.RelativePath == "extra/readme.txt");
        var expectedHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes("hello"))).ToLowerInvariant();
        Assert.AreEqual(expectedHash, readme.Sha256);
        Assert.AreEqual(5, readme.Bytes);
    }

    [TestMethod]
    public void Build_RecordsSimConnectAsExternalUnconfirmedDependency()
    {
        var manifest = HostUnifiedPackageManifestBuilder.Build(
            _dir, "0.2.0", "unknown", DateTimeOffset.UtcNow);

        var simConnect = manifest.Dependencies.Single(dep => dep.Name == "SimConnect.dll");
        Assert.IsFalse(simConnect.Bundled);
        Assert.AreEqual("unconfirmed-do-not-bundle", simConnect.RedistributableStatus);
        Assert.IsFalse(manifest.Files.Any(file =>
            file.RelativePath.EndsWith("SimConnect.dll", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void WriteTo_WritesManifestExcludingItself()
    {
        var manifest = HostUnifiedPackageManifestBuilder.WriteTo(
            _dir, "0.2.0", "a85b076", DateTimeOffset.UtcNow);

        var manifestPath = Path.Combine(_dir, HostUnifiedPackageManifestBuilder.ManifestFileName);
        Assert.IsTrue(File.Exists(manifestPath));
        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        Assert.AreEqual("0.2.0", document.RootElement.GetProperty("version").GetString());
        Assert.AreEqual("not-run",
            document.RootElement.GetProperty("liveSimulatorValidation").GetString());
        Assert.IsFalse(manifest.Files.Any(file =>
            file.RelativePath == HostUnifiedPackageManifestBuilder.ManifestFileName));

        // Rebuilding over an existing manifest still excludes it.
        var rebuilt = HostUnifiedPackageManifestBuilder.Build(
            _dir, "0.2.0", "a85b076", DateTimeOffset.UtcNow);
        Assert.AreEqual(manifest.Files.Count, rebuilt.Files.Count);
    }

    [TestMethod]
    public void Build_MissingRequiredFile_FailsClosedAndWritesNothing()
    {
        File.Delete(Path.Combine(_dir, "bridge", "ChineseAiAtcBridge.exe"));

        var error = Assert.ThrowsException<InvalidOperationException>(() =>
            HostUnifiedPackageManifestBuilder.WriteTo(
                _dir, "0.2.0", "a85b076", DateTimeOffset.UtcNow));

        StringAssert.Contains(error.Message, "bridge/ChineseAiAtcBridge.exe");
        Assert.IsFalse(File.Exists(
            Path.Combine(_dir, HostUnifiedPackageManifestBuilder.ManifestFileName)));
    }

    [TestMethod]
    public void Build_EmptyRequiredFile_FailsClosed()
    {
        File.WriteAllBytes(Path.Combine(_dir, "ChineseAiAtc.Host.exe"), []);

        var error = Assert.ThrowsException<InvalidOperationException>(() =>
            HostUnifiedPackageManifestBuilder.Build(
                _dir, "0.2.0", "a85b076", DateTimeOffset.UtcNow));

        StringAssert.Contains(error.Message, "ChineseAiAtc.Host.exe");
    }

    [TestMethod]
    public void Build_SimConnectDllPresent_RefusesToBundle()
    {
        WritePackageFile("bridge/SimConnect.dll", "not-ours-to-ship");

        var error = Assert.ThrowsException<InvalidOperationException>(() =>
            HostUnifiedPackageManifestBuilder.WriteTo(
                _dir, "0.2.0", "a85b076", DateTimeOffset.UtcNow));

        StringAssert.Contains(error.Message, "SimConnect.dll");
        Assert.IsFalse(File.Exists(
            Path.Combine(_dir, HostUnifiedPackageManifestBuilder.ManifestFileName)));
    }

    [TestMethod]
    public void Build_RejectsBlankVersionOrCommit()
    {
        Assert.ThrowsException<InvalidOperationException>(() =>
            HostUnifiedPackageManifestBuilder.Build(
                _dir, " ", "a85b076", DateTimeOffset.UtcNow));
        Assert.ThrowsException<InvalidOperationException>(() =>
            HostUnifiedPackageManifestBuilder.Build(
                _dir, "0.2.0", "", DateTimeOffset.UtcNow));
        Assert.ThrowsException<InvalidOperationException>(() =>
            HostUnifiedPackageManifestBuilder.Build(
                Path.Combine(_dir, "missing"), "0.2.0", "a85b076", DateTimeOffset.UtcNow));
    }
}
