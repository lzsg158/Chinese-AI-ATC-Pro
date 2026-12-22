using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostCoverageWorkspaceTests
{
    private static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    [TestMethod]
    public void Load_LocalData_BuildsFrequencyAndAirportMappingReports()
    {
        var workspace = new HostCoverageWorkspace(DataDirectory);

        workspace.Load();

        Assert.IsFalse(workspace.HadLoadWarning, workspace.LoadStatus);
        Assert.IsNotNull(workspace.FrequencyPlanCoverage);
        var frequency = workspace.FrequencyPlanCoverage;
        Assert.AreEqual(FrequencyPlanCoverageStage.Complete, frequency.CoverageStage);
        Assert.AreEqual(270, frequency.RegisteredAirportCount);
        Assert.AreEqual(1350, frequency.ConfiguredAirportPositionCount);
        Assert.AreEqual(1620, frequency.ConfiguredAirportLogicalPositionCount);
        Assert.AreEqual(1350, frequency.AirportCommunicationGroupCount);
        Assert.AreEqual(1617, frequency.AssignedFrequencyCount);
        Assert.AreEqual(267, frequency.AccSectorCount);
        Assert.AreEqual(2964, frequency.HandoffRouteCount);
        Assert.AreEqual(0, frequency.MissingFrequencyCount);

        Assert.IsNotNull(workspace.AirportMappingCoverage);
        var mapping = workspace.AirportMappingCoverage;
        Assert.AreEqual(270, mapping.CatalogueAirportCount);
        Assert.AreEqual(0, mapping.FacilityVerifiedCount);
        Assert.AreEqual(270, mapping.PendingCount);
        Assert.AreEqual(270, mapping.UnresolvedAirports.Count);
        StringAssert.Contains(workspace.LoadStatus, "频率计划");
        StringAssert.Contains(workspace.LoadStatus, "机场设施映射");
    }

    [TestMethod]
    public void Load_MissingDataDirectory_ReportsWarningWithoutThrowing()
    {
        var directory = Path.Combine(
            Path.GetTempPath(), "ATC missing coverage " + Guid.NewGuid().ToString("N"));
        var workspace = new HostCoverageWorkspace(directory);

        workspace.Load();

        Assert.IsTrue(workspace.HadLoadWarning);
        Assert.IsNull(workspace.FrequencyPlanCoverage);
        Assert.IsNull(workspace.AirportMappingCoverage);
        StringAssert.Contains(workspace.LoadStatus, "未找到");
    }

    [TestMethod]
    public void Load_MalformedFrequencyPlan_KeepsMappingReportAvailable()
    {
        var directory = Path.Combine(
            Path.GetTempPath(), "ATC malformed coverage " + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, HostCoverageWorkspace.FrequencyPlanFileName), "{ not-json");
            File.Copy(
                Path.Combine(DataDirectory, HostCoverageWorkspace.AirportCatalogFileName),
                Path.Combine(directory, HostCoverageWorkspace.AirportCatalogFileName));
            File.Copy(
                Path.Combine(DataDirectory, HostCoverageWorkspace.AirportMappingFileName),
                Path.Combine(directory, HostCoverageWorkspace.AirportMappingFileName));

            var workspace = new HostCoverageWorkspace(directory);

            workspace.Load();

            Assert.IsTrue(workspace.HadLoadWarning);
            Assert.IsNull(workspace.FrequencyPlanCoverage);
            Assert.IsNotNull(workspace.AirportMappingCoverage);
            Assert.AreEqual(270, workspace.AirportMappingCoverage.CatalogueAirportCount);
            StringAssert.Contains(workspace.LoadStatus, "读取频率计划失败");
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
