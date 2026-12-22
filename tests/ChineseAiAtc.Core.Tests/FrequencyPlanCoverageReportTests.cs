using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FrequencyPlanCoverageReportTests
{
    private static readonly DateTimeOffset GeneratedAt =
        new(2026, 12, 22, 14, 30, 0, TimeSpan.Zero);

    private static FrequencyPlan LoadProductionPlan() =>
        FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));

    [TestMethod]
    public void ProductionFrequencyPlan_IsReportedCompleteForItsOwnScope()
    {
        var builder = new FrequencyPlanCoverageReportBuilder();
        var report = builder.Build(LoadProductionPlan(), GeneratedAt);

        Assert.AreEqual(FrequencyPlanCoverageStage.Complete, report.CoverageStage);
        Assert.IsTrue(report.IsComplete);
        Assert.AreEqual("CN-SIM-FREQ-PLAN", report.PlanId);
        Assert.AreEqual("0.4.0", report.PlanVersion);
        Assert.AreEqual(270, report.TargetAirportCount);
        Assert.AreEqual(270, report.RegisteredAirportCount);
        Assert.AreEqual(1350, report.ExpectedAirportPositionCount);
        Assert.AreEqual(1350, report.ConfiguredAirportPositionCount);
        Assert.AreEqual(1620, report.ConfiguredAirportLogicalPositionCount);
        Assert.AreEqual(1350, report.AirportCommunicationGroupCount);
        Assert.AreEqual(267, report.CityOrServiceAreaNodeCount);
        Assert.AreEqual(267, report.AccSectorCount);
        Assert.AreEqual(267, report.AccFrequencyAssignedCount);
        Assert.AreEqual(1617, report.AssignedFrequencyCount);
        Assert.AreEqual(0, report.MissingFrequencyCount);
        Assert.AreEqual(2964, report.HandoffRouteCount);
        Assert.AreEqual(0, report.ValidationErrorCount);
        Assert.AreEqual(0, report.ValidationWarningCount);
        Assert.AreEqual(0, report.ValidationIssues.Count);
    }

    [TestMethod]
    public void SamplePlan_WithAllRequiredPositions_IsReportedComplete()
    {
        var plan = FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.sample.json")));
        var report = new FrequencyPlanCoverageReportBuilder().Build(plan, GeneratedAt);

        Assert.AreEqual(FrequencyPlanCoverageStage.Complete, report.CoverageStage);
        Assert.IsTrue(report.IsComplete);
        Assert.AreEqual(1, report.TargetAirportCount);
        Assert.AreEqual(1, report.RegisteredAirportCount);
        Assert.AreEqual(5, report.ConfiguredAirportPositionCount);
        Assert.AreEqual(6, report.ConfiguredAirportLogicalPositionCount);
        Assert.AreEqual(5, report.AirportCommunicationGroupCount);
        Assert.AreEqual(6, report.AssignedFrequencyCount);
        Assert.AreEqual(0, report.ValidationErrorCount);
        Assert.AreEqual(0, report.ValidationWarningCount);
    }

    [TestMethod]
    public void InvalidAccFrequency_IsCountedAsMissingAndBlocksCompleteness()
    {
        var plan = FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));
        var original = plan.Cities[0].AccSectors[0];
        plan.Cities[0].AccSectors[0] = original with
        {
            Frequency = original.Frequency with { FrequencyMHz = 0m }
        };

        var report = new FrequencyPlanCoverageReportBuilder().Build(plan, GeneratedAt);

        Assert.AreEqual(1, report.MissingFrequencyCount);
        Assert.AreEqual(1616, report.AssignedFrequencyCount);
        Assert.IsFalse(report.IsComplete);
        Assert.IsTrue(report.ValidationErrorCount > 0);
    }

    [TestMethod]
    public void Markdown_ReportsCompletePlanAndSeparatesSimulatorBinding()
    {
        var builder = new FrequencyPlanCoverageReportBuilder();
        var report = builder.Build(LoadProductionPlan(), GeneratedAt);
        var markdown = builder.ToMarkdown(report);

        StringAssert.Contains(markdown, "完整");
        StringAssert.Contains(markdown, "270 | 270");
        StringAssert.Contains(markdown, "1350");
        StringAssert.Contains(markdown, "simAirportIdent");
        StringAssert.Contains(markdown, "MSFS 2024");
    }
}
