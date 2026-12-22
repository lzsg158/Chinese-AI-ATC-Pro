using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class SystemDiagnosticsServiceTests
{
    private static string ShippedDataDirectory =>
        Path.Combine(AppContext.BaseDirectory, "data");

    private static string CopyShippedData(string root)
    {
        var data = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
        foreach (var name in new[]
                 {
                     SystemDiagnosticsService.AirportCatalogFileName,
                     SystemDiagnosticsService.FrequencyPlanFileName,
                     SystemDiagnosticsService.AirportMappingFileName
                 })
        {
            File.Copy(Path.Combine(ShippedDataDirectory, name), Path.Combine(data, name));
        }
        return data;
    }

    private static SystemDiagnosticCheck Check(
        SystemDiagnosticsReport report, string id) =>
        report.Checks.Single(check => check.Id == id);

    [TestMethod]
    public void Run_ShippedData_RecordsEnvironmentFilesCapabilitiesAndLimits()
    {
        var root = Directory.CreateTempSubdirectory("atc-diagnostics-").FullName;
        try
        {
            var report = new SystemDiagnosticsService().Run(new SystemDiagnosticsOptions
            {
                DataDirectory = ShippedDataDirectory,
                StorageDirectory = root,
                AudioSettingsPath = Path.Combine(root, "audio-settings.json")
            });

            Assert.AreEqual(1, report.SchemaVersion);
            Assert.AreEqual(SystemDiagnosticOverallStatus.Warning, report.OverallStatus);
            Assert.AreEqual(0, report.Summary.FailedCount);
            Assert.AreEqual(7, report.Summary.NotTestedCount);
            Assert.IsFalse(string.IsNullOrWhiteSpace(report.Environment.ApplicationVersion));
            Assert.IsFalse(string.IsNullOrWhiteSpace(report.Environment.OperatingSystem));

            Assert.AreEqual(3, report.DataFiles.Count);
            var catalog = report.DataFiles.Single(
                file => file.LogicalPath == "data/airport-catalog.json");
            Assert.AreEqual("0.7.0", catalog.DataVersion);
            Assert.AreEqual(270, catalog.RecordCount);
            Assert.AreEqual(64, catalog.Sha256?.Length);
            var plan = report.DataFiles.Single(
                file => file.LogicalPath == "data/frequency-plan.json");
            Assert.AreEqual("0.4.0", plan.DataVersion);
            Assert.AreEqual(
                SystemDiagnosticCheckStatus.Passed, plan.ValidationStatus);
            var mapping = report.DataFiles.Single(
                file => file.LogicalPath == "data/msfs-airport-mapping.json");
            Assert.AreEqual("0.2.0", mapping.DataVersion);
            Assert.AreEqual(
                SystemDiagnosticCheckStatus.Warning, mapping.ValidationStatus);

            Assert.AreEqual(
                SystemDiagnosticCheckStatus.NotTested,
                Check(report, "radio.com").Status);
            Assert.AreEqual(
                SystemDiagnosticCapabilityStatus.NotTested,
                report.Capabilities.Single(c => c.Id == "radio-com").Status);
            Assert.IsTrue(report.Limitations.Any(
                text => text.Contains("真实 COM", StringComparison.Ordinal)));

            var json = SystemDiagnosticsReportExporter.ToJson(report);
            StringAssert.Contains(json, "\"overallStatus\": \"warning\"");
            Assert.IsFalse(json.Contains(root, StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(json.Contains(
                Environment.UserName, StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(json.Contains(
                Environment.MachineName, StringComparison.OrdinalIgnoreCase));

            var markdown = SystemDiagnosticsReportExporter.ToMarkdown(report);
            StringAssert.Contains(markdown, "# Chinese AI ATC Pro 系统诊断报告");
            StringAssert.Contains(markdown, "未测");
            StringAssert.Contains(markdown, "## 限制");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void Run_DamagedInputs_AreIsolatedAndSanitized()
    {
        var root = Directory.CreateTempSubdirectory("atc-diagnostics-").FullName;
        try
        {
            var data = CopyShippedData(root);
            File.WriteAllText(
                Path.Combine(data, SystemDiagnosticsService.FrequencyPlanFileName),
                "{broken-json");
            var audioPath = Path.Combine(root, "audio-settings.json");
            File.WriteAllText(audioPath,
                """{"version":1,"profiles":[{"role":"AtcController","voiceId":"secret-voice-id","volume":999,"speed":1.0}]}""");
            var bridgePath = Path.Combine(root, "wrong-name.exe");
            File.WriteAllBytes(bridgePath, [1, 2, 3]);

            var report = new SystemDiagnosticsService().Run(new SystemDiagnosticsOptions
            {
                DataDirectory = data,
                StorageDirectory = root,
                AudioSettingsPath = audioPath,
                BridgePath = bridgePath
            });

            Assert.AreEqual(SystemDiagnosticOverallStatus.Failed, report.OverallStatus);
            Assert.AreEqual(
                SystemDiagnosticCheckStatus.Failed,
                Check(report, "data.frequency-plan").Status);
            Assert.AreNotEqual(
                SystemDiagnosticCheckStatus.Failed,
                Check(report, "data.airport-catalog").Status);
            Assert.AreEqual(
                SystemDiagnosticCheckStatus.Warning,
                Check(report, "audio.settings").Status);
            Assert.AreEqual(
                SystemDiagnosticCheckStatus.Failed,
                Check(report, "installation.bridge").Status);

            var json = SystemDiagnosticsReportExporter.ToJson(report);
            Assert.IsFalse(json.Contains("secret-voice-id", StringComparison.Ordinal));
            Assert.IsFalse(json.Contains(root, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void Run_SemanticallyDamagedJson_DoesNotThrow()
    {
        var root = Directory.CreateTempSubdirectory("atc-diagnostics-").FullName;
        try
        {
            var data = CopyShippedData(root);
            File.WriteAllText(
                Path.Combine(data, SystemDiagnosticsService.AirportCatalogFileName),
                """{"schemaVersion":1,"catalogId":"x","catalogVersion":"0","airportRecords":null}""");
            File.WriteAllText(
                Path.Combine(data, SystemDiagnosticsService.FrequencyPlanFileName),
                """{"schemaVersion":2,"planId":"x","planVersion":"0","airports":null,"cities":null,"regions":null,"handoffRoutes":null}""");

            var report = new SystemDiagnosticsService().Run(new SystemDiagnosticsOptions
            {
                DataDirectory = data,
                StorageDirectory = root
            });

            Assert.AreEqual(
                SystemDiagnosticCheckStatus.Failed,
                Check(report, "data.airport-catalog").Status);
            Assert.AreEqual(
                SystemDiagnosticCheckStatus.Failed,
                Check(report, "data.frequency-plan").Status);
            Assert.AreEqual(
                SystemDiagnosticCheckStatus.NotTested,
                Check(report, "data.airport-mapping").Status);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void Export_AtomicWriteRefusesOverwriteAndProtectedInputs()
    {
        var root = Directory.CreateTempSubdirectory("atc-diagnostics-").FullName;
        try
        {
            var data = CopyShippedData(root);
            var report = new SystemDiagnosticsService().Run(new SystemDiagnosticsOptions
            {
                DataDirectory = data,
                StorageDirectory = root
            });
            var output = Path.Combine(root, "report.json");
            var protectedPath = Path.Combine(
                data, SystemDiagnosticsService.FrequencyPlanFileName);

            SystemDiagnosticsReportExporter.Export(
                report, output, markdown: false, overwrite: false, [protectedPath]);
            Assert.IsTrue(File.Exists(output));
            StringAssert.Contains(File.ReadAllText(output), "\"schemaVersion\": 1");

            Assert.ThrowsException<IOException>(() =>
                SystemDiagnosticsReportExporter.Export(
                    report, output, markdown: false, overwrite: false, [protectedPath]));
            Assert.ThrowsException<InvalidOperationException>(() =>
                SystemDiagnosticsReportExporter.Export(
                    report, protectedPath, markdown: false, overwrite: true,
                    [protectedPath]));

            SystemDiagnosticsReportExporter.Export(
                report, output, markdown: true, overwrite: true, [protectedPath]);
            StringAssert.Contains(File.ReadAllText(output), "系统诊断报告");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
