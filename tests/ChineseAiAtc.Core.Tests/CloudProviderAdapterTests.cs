using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CloudProviderAdapterTests
{
    private static CloudServiceEvaluation LoadEvaluation() =>
        CloudServiceEvaluationJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "cloud-service-evaluation.json")));

    private static CloudServiceEvaluation VerifiedEvaluation() => new()
    {
        SchemaVersion = 1,
        EvaluationId = "test-verified",
        CapturedOn = new DateOnly(2026, 12, 26),
        Currency = "CNY",
        Region = "中国大陆",
        Scope = "测试用已核实提供方",
        AccountVerified = true,
        SelectionStatus = "candidate-only-not-selected",
        Providers =
        [
            new CloudServiceProvider
            {
                ProviderId = "verified-sms",
                DisplayName = "已核实短信服务",
                Service = "国内短信",
                Region = "中国大陆",
                Qualification = "企业实名",
                VerificationStatus = "account-verified",
                Prices =
                [
                    new CloudServicePrice
                    {
                        PricingModel = "package",
                        Name = "验证码短信套餐",
                        Audience = "企业",
                        TotalPrice = 50,
                        UnitPrice = 0.05m,
                        PriceUnit = "元/条",
                        SourceId = "test-source"
                    }
                ],
                Sources =
                [
                    new CloudServiceEvaluationSource
                    {
                        SourceId = "test-source",
                        Title = "测试来源",
                        Url = "https://example.invalid/pricing",
                        RetrievedOn = new DateOnly(2026, 12, 26),
                        EvidenceType = "test"
                    }
                ]
            }
        ]
    };

    private static CloudProviderSelectionRequest Request(
        CloudProviderCapability capabilities,
        bool qualificationVerified = true,
        string region = "中国大陆",
        string? planName = null) => new()
    {
        Region = region,
        RequiredCapabilities = capabilities,
        PlanName = planName,
        QualificationVerified = qualificationVerified
    };

    private static string Describe(IReadOnlyList<string> issues) => string.Join(" | ", issues);

    [TestMethod]
    public void CapturedEvaluation_AdaptersExposeOnlyEvidencedCapabilitiesAndPlans()
    {
        var catalog = CloudProviderAdapterCatalog.FromEvaluation(LoadEvaluation());

        Assert.AreEqual(2, catalog.Descriptors.Count);
        foreach (var descriptor in catalog.Descriptors)
        {
            Assert.IsFalse(descriptor.AccountVerified, descriptor.ProviderId);
            Assert.AreEqual(CloudProviderCapability.SmsVerification, descriptor.Capabilities, descriptor.ProviderId);
            Assert.IsTrue(descriptor.PlanNames.Count > 0, descriptor.ProviderId);
        }

        var tencent = catalog.Descriptors.Single(item => item.ProviderId == "tencent-cloud-sms");
        Assert.IsTrue(tencent.PlanNames.Contains("1万条固定套餐包"));
        Assert.IsFalse(tencent.Capabilities.HasFlag(CloudProviderCapability.EmailVerification));
        Assert.IsFalse(tencent.Capabilities.HasFlag(CloudProviderCapability.OptionalBackup));
        Assert.IsFalse(tencent.Capabilities.HasFlag(CloudProviderCapability.Migration));
    }

    [TestMethod]
    public void EvaluateCandidate_WithoutAccountVerification_RequiresVerification()
    {
        var catalog = CloudProviderAdapterCatalog.FromEvaluation(LoadEvaluation());

        var result = catalog.Select("tencent-cloud-sms",
            Request(CloudProviderCapability.SmsVerification, planName: "1万条固定套餐包"));

        Assert.IsFalse(result.Succeeded);
        Assert.AreEqual(CloudProviderReadiness.VerificationRequired, result.Readiness);
        Assert.IsTrue(result.Issues.Any(issue => issue.Contains("尚未核实")), Describe(result.Issues));
    }

    [TestMethod]
    public void EvaluateCandidate_MissingCapabilityIsRejected()
    {
        var catalog = CloudProviderAdapterCatalog.FromEvaluation(VerifiedEvaluation());

        var result = catalog.Select("verified-sms", Request(CloudProviderCapability.EmailVerification));

        Assert.IsFalse(result.Succeeded);
        Assert.AreEqual(CloudProviderReadiness.Unavailable, result.Readiness);
        Assert.IsTrue(result.Issues.Any(issue => issue.Contains("EmailVerification")), Describe(result.Issues));
    }

    [TestMethod]
    public void EvaluateCandidate_RegionMismatchAndUnknownPlanAreRejected()
    {
        var catalog = CloudProviderAdapterCatalog.FromEvaluation(LoadEvaluation());

        var region = catalog.Select("alibaba-cloud-sms",
            Request(CloudProviderCapability.SmsVerification, region: "中国香港"));
        var plan = catalog.Select("alibaba-cloud-sms",
            Request(CloudProviderCapability.SmsVerification, planName: "不存在的套餐"));

        Assert.IsFalse(region.Succeeded);
        Assert.IsTrue(region.Issues.Any(issue => issue.Contains("地域")), Describe(region.Issues));
        Assert.IsFalse(plan.Succeeded);
        Assert.IsTrue(plan.Issues.Any(issue => issue.Contains("套餐")), Describe(plan.Issues));
    }

    [TestMethod]
    public void EvaluateVerifiedProvider_WithDeclaredPlanSucceeds()
    {
        var catalog = CloudProviderAdapterCatalog.FromEvaluation(VerifiedEvaluation());

        var result = catalog.Select("verified-sms",
            Request(CloudProviderCapability.SmsVerification, planName: "验证码短信套餐"));

        Assert.IsTrue(result.Succeeded, Describe(result.Issues));
        Assert.AreEqual(CloudProviderReadiness.Ready, result.Readiness);
        Assert.AreEqual("验证码短信套餐", result.PlanName);
    }

    [TestMethod]
    public void EvaluateVerifiedProvider_DoesNotClaimEmailOrBackupCapability()
    {
        var catalog = CloudProviderAdapterCatalog.FromEvaluation(VerifiedEvaluation());

        var email = catalog.Select("verified-sms", Request(CloudProviderCapability.EmailVerification));
        var backup = catalog.Select("verified-sms", Request(CloudProviderCapability.OptionalBackup));

        Assert.IsFalse(email.Succeeded);
        Assert.IsFalse(backup.Succeeded);
        Assert.IsTrue(email.Issues.Any(issue => issue.Contains("EmailVerification")), Describe(email.Issues));
        Assert.IsTrue(backup.Issues.Any(issue => issue.Contains("OptionalBackup")), Describe(backup.Issues));
    }

    [TestMethod]
    public void Catalog_RejectsDuplicateProviderIdsAndMissingProviderIsUnavailable()
    {
        var evaluation = VerifiedEvaluation();
        var adapter = new EvaluationCloudProviderAdapter(evaluation.Providers[0], evaluation.AccountVerified);
        Assert.ThrowsException<ArgumentException>(() =>
            new CloudProviderAdapterCatalog([adapter, adapter]));

        var catalog = new CloudProviderAdapterCatalog([adapter]);
        var result = catalog.Select("missing-provider", Request(CloudProviderCapability.SmsVerification));
        Assert.IsFalse(result.Succeeded);
        Assert.AreEqual(CloudProviderReadiness.Unavailable, result.Readiness);
        Assert.IsTrue(result.Issues.Any(issue => issue.Contains("未找到")), Describe(result.Issues));
    }

    [TestMethod]
    public void MigrationPlan_IsPreviewOnlyAndKeepsLocalAtcIndependent()
    {
        var catalog = CloudProviderAdapterCatalog.FromEvaluation(VerifiedEvaluation());

        var plan = catalog.PlanMigration("verified-sms",
            Request(CloudProviderCapability.SmsVerification, planName: "验证码短信套餐"));

        Assert.IsTrue(plan.Succeeded, Describe(plan.Issues));
        Assert.IsTrue(plan.PreviewOnly);
        Assert.AreEqual(4, plan.Steps.Count);
        Assert.AreEqual(1, plan.Steps[0].Order);
        Assert.IsFalse(plan.Steps[0].RequiresNetwork);
        Assert.IsTrue(plan.Steps[0].Title.Contains("本地"));
        Assert.IsTrue(plan.Steps.Any(step => step.RequiresNetwork));
        Assert.IsTrue(plan.Steps.All(step => step.Title.Length > 0 && step.Detail.Length > 0));
    }

    [TestMethod]
    public void MigrationPlan_UnverifiedSelectionIsRejectedWithoutSteps()
    {
        var catalog = CloudProviderAdapterCatalog.FromEvaluation(LoadEvaluation());

        var plan = catalog.PlanMigration("tencent-cloud-sms",
            Request(CloudProviderCapability.SmsVerification, planName: "1万条固定套餐包"));

        Assert.IsFalse(plan.Succeeded);
        Assert.AreEqual(0, plan.Steps.Count);
        Assert.IsTrue(plan.Issues.Any(issue => issue.Contains("尚未核实")), Describe(plan.Issues));
    }
}
