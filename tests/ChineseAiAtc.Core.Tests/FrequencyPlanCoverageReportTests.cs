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

    // V02 apron seat records: production APRON seats are merged into the
    // same airport's GND seat. Counts describe plan records only and must
    // not be read as verified MSFS apron geometry or live source evidence.
    [TestMethod]
    public void ProductionPlan_ApronRecordsAllMergedConsistentlyWithGround()
    {
        var builder = new FrequencyPlanCoverageReportBuilder();
        var report = builder.Build(LoadProductionPlan(), GeneratedAt);

        Assert.AreEqual(270, report.ApronPositionCount);
        Assert.AreEqual(270, report.ApronMergedWithGroundCount);
        Assert.AreEqual(270, report.ApronMergeConsistentCount);
        Assert.AreEqual(0, report.ApronIndependentCount);
        Assert.AreEqual(0, report.ApronMissingCount);
        var markdown = builder.ToMarkdown(report);
        StringAssert.Contains(markdown, "机坪席位记录：270");
        StringAssert.Contains(markdown, "不证明 MSFS 机坪几何或实机来源已核验");
    }

    [TestMethod]
    public void SamplePlan_IndependentApronRecordIsCountedNotMerged()
    {
        var plan = FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.sample.json")));
        var report = new FrequencyPlanCoverageReportBuilder().Build(plan, GeneratedAt);

        Assert.AreEqual(1, report.ApronPositionCount);
        Assert.AreEqual(0, report.ApronMergedWithGroundCount);
        Assert.AreEqual(0, report.ApronMergeConsistentCount);
        Assert.AreEqual(1, report.ApronIndependentCount);
        Assert.AreEqual(0, report.ApronMissingCount);
        Assert.IsTrue(report.IsComplete);
    }

    private static FrequencyPlan MutateFirstAirport(
        Func<FrequencyAirport, FrequencyAirport> mutate)
    {
        var plan = LoadProductionPlan();
        var airports = plan.Airports.ToList();
        airports[0] = mutate(airports[0]);
        return plan with { Airports = airports };
    }

    private static void AssertIssue(FrequencyPlan plan, string code)
    {
        var result = new FrequencyPlanValidator().Validate(plan);
        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == code),
            string.Join(Environment.NewLine, result.Issues.Select(issue => issue.Code)));
    }

    [TestMethod]
    public void Validator_RejectsApronMergedWithTowerInsteadOfGround()
    {
        var plan = MutateFirstAirport(airport => airport with
        {
            Positions = airport.Positions with
            {
                Apron = airport.Positions.Apron! with
                {
                    CombinedWithPositionIds = [airport.Positions.Tower!.Id]
                },
                Ground = airport.Positions.Ground! with { CombinedWithPositionIds = [] }
            }
        });
        AssertIssue(plan, "APRON_MERGE_NOT_GROUND_ONLY");
    }

    [TestMethod]
    public void Validator_RejectsGroundMergedWithApronAndTower()
    {
        var plan = MutateFirstAirport(airport => airport with
        {
            Positions = airport.Positions with
            {
                Ground = airport.Positions.Ground! with
                {
                    CombinedWithPositionIds =
                        [airport.Positions.Apron!.Id, airport.Positions.Tower!.Id]
                }
            }
        });
        AssertIssue(plan, "GROUND_MERGE_NOT_APRON_ONLY");
    }

    [TestMethod]
    public void Validator_RejectsDuplicateAndSelfApronMergeDeclarations()
    {
        var duplicate = MutateFirstAirport(airport => airport with
        {
            Positions = airport.Positions with
            {
                Apron = airport.Positions.Apron! with
                {
                    CombinedWithPositionIds =
                        [airport.Positions.Ground!.Id, airport.Positions.Ground!.Id]
                }
            }
        });
        AssertIssue(duplicate, "APRON_COMBINED_DUPLICATE");

        var self = MutateFirstAirport(airport => airport with
        {
            Positions = airport.Positions with
            {
                Apron = airport.Positions.Apron! with
                {
                    CombinedWithPositionIds = [airport.Positions.Apron!.Id]
                },
                Ground = airport.Positions.Ground! with { CombinedWithPositionIds = [] }
            }
        });
        AssertIssue(self, "APRON_COMBINED_WITH_SELF");
    }

    [TestMethod]
    public void OneWayApronMergeDeclaration_IsNotCountedAsMergedOrConsistent()
    {
        var plan = MutateFirstAirport(airport => airport with
        {
            Positions = airport.Positions with
            {
                Ground = airport.Positions.Ground! with { CombinedWithPositionIds = [] }
            }
        });
        AssertIssue(plan, "GROUND_MERGE_NOT_APRON_ONLY");

        var report = new FrequencyPlanCoverageReportBuilder().Build(plan, GeneratedAt);
        Assert.AreEqual(270, report.ApronPositionCount);
        Assert.AreEqual(269, report.ApronMergedWithGroundCount);
        Assert.AreEqual(269, report.ApronMergeConsistentCount);
        Assert.AreEqual(1, report.ApronIndependentCount);
        Assert.AreEqual(0, report.ApronMissingCount);
        Assert.IsFalse(report.IsComplete);
    }

    [TestMethod]
    public void MissingApronRecord_IsCountedWithoutInventingAMerge()
    {
        var plan = MutateFirstAirport(airport => airport with
        {
            Positions = airport.Positions with
            {
                Apron = null,
                Ground = airport.Positions.Ground! with { CombinedWithPositionIds = [] }
            }
        });

        var report = new FrequencyPlanCoverageReportBuilder().Build(plan, GeneratedAt);
        Assert.AreEqual(269, report.ApronPositionCount);
        Assert.AreEqual(269, report.ApronMergedWithGroundCount);
        Assert.AreEqual(269, report.ApronMergeConsistentCount);
        Assert.AreEqual(0, report.ApronIndependentCount);
        Assert.AreEqual(1, report.ApronMissingCount);
    }
}
