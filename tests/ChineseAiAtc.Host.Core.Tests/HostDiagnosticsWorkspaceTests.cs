using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostDiagnosticsWorkspaceTests
{
    private static string ShippedDataDirectory =>
        Path.Combine(AppContext.BaseDirectory, "data");

    [TestMethod]
    public void RunAndExport_ShippedData_WritesJsonAndMarkdown()
    {
        var root = Directory.CreateTempSubdirectory("atc-host-diagnostics-").FullName;
        try
        {
            var workspace = new HostDiagnosticsWorkspace(
                ShippedDataDirectory,
                root,
                Path.Combine(root, "audio-settings.json"));

            var report = workspace.Run();
            Assert.AreEqual(0, report.Summary.FailedCount);
            Assert.AreEqual(3, report.DataFiles.Count);
            StringAssert.Contains(workspace.ToJson(), "\"schemaVersion\": 1");
            StringAssert.Contains(workspace.ToMarkdown(), "系统诊断报告");

            var jsonPath = Path.Combine(root, "report.json");
            var markdownPath = Path.Combine(root, "report.md");
            workspace.ExportJson(jsonPath);
            workspace.ExportMarkdown(markdownPath);
            Assert.IsTrue(File.Exists(jsonPath));
            Assert.IsTrue(File.Exists(markdownPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void Run_DamagedFrequencyPlan_StillExportsAndProtectsDataFiles()
    {
        var root = Directory.CreateTempSubdirectory("atc-host-diagnostics-").FullName;
        try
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
            var planPath = Path.Combine(data, SystemDiagnosticsService.FrequencyPlanFileName);
            File.WriteAllText(planPath, "{broken-json");

            var workspace = new HostDiagnosticsWorkspace(
                data, root, Path.Combine(root, "audio-settings.json"));
            var report = workspace.Run();

            Assert.AreEqual(SystemDiagnosticOverallStatus.Failed, report.OverallStatus);
            var output = Path.Combine(root, "report.json");
            workspace.ExportJson(output);
            Assert.IsTrue(File.Exists(output));
            Assert.ThrowsException<InvalidOperationException>(
                () => workspace.ExportJson(planPath, overwrite: true));
            Assert.AreEqual("{broken-json", File.ReadAllText(planPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
