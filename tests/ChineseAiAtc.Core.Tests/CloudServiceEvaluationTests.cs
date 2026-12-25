using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CloudServiceEvaluationTests
{
    private static CloudServiceEvaluation LoadEvaluation() =>
        CloudServiceEvaluationJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "cloud-service-evaluation.json")));

    private static CloudServiceEvaluationValidationResult Validate(CloudServiceEvaluation evaluation) =>
        new CloudServiceEvaluationValidator().Validate(evaluation);

    private static string Describe(CloudServiceEvaluationValidationResult result) =>
        string.Join(Environment.NewLine, result.Issues.Select(issue => $"{issue.Code} {issue.Path}: {issue.Message}"));

    [TestMethod]
    public void CapturedEvaluation_IsValidAndKeepsQualificationAndLimits()
    {
        var evaluation = LoadEvaluation();

        var result = Validate(evaluation);

        Assert.IsTrue(result.IsValid, Describe(result));
        Assert.AreEqual(0, result.WarningCount, Describe(result));
        Assert.IsFalse(evaluation.AccountVerified);
        Assert.AreEqual("candidate-only-not-selected", evaluation.SelectionStatus);
        Assert.AreEqual(new DateOnly(2026, 12, 25), evaluation.CapturedOn);
        Assert.AreEqual("CNY", evaluation.Currency);
        Assert.IsTrue(evaluation.Limitations.Any(text => text.Contains("未登录供应商账号")),
            "必须说明未登录账号核实，避免把公开页面写成账户已核实。");

        var tencent = evaluation.Providers.Single(provider => provider.ProviderId == "tencent-cloud-sms");
        Assert.AreEqual(100, tencent.FreeTiers.Single(tier => tier.Audience.Contains("个人")).Quantity);
        Assert.AreEqual(200, tencent.FreeTiers.Single(tier => tier.Audience.Contains("企业")).Quantity);
        Assert.IsTrue(tencent.FreeTiers.All(tier => tier.Validity.Contains("3个月")));
        Assert.IsTrue(tencent.FreeTiers.All(tier => tier.Condition.Contains("首次开通")));
        Assert.IsTrue(tencent.Sources.All(source => source.Url.StartsWith("https://", StringComparison.Ordinal)));

        var alibaba = evaluation.Providers.Single(provider => provider.ProviderId == "alibaba-cloud-sms");
        Assert.AreEqual(0, alibaba.FreeTiers.Count);
        Assert.IsTrue(alibaba.Notes.Any(text => text.Contains("境内") || text.Contains("中国境外")),
            "阿里云未核实的国内免费额度必须明确标注，不能用境外活动替代。");
        Assert.IsTrue(alibaba.Sources.Any(source => source.SourceId == "alibaba-sms-notice-2604"));
    }

    [TestMethod]
    public void CapturedEvaluation_PreservesPublishedPackageAndTierPrices()
    {
        var evaluation = LoadEvaluation();
        var tencent = evaluation.Providers.Single(provider => provider.ProviderId == "tencent-cloud-sms");
        var tencentPackages = tencent.Prices.Where(price => price.PricingModel == "package").ToList();
        var tencentCustom = tencent.Prices.Where(price => price.PricingModel == "custom-package").ToList();
        var alibaba = evaluation.Providers.Single(provider => provider.ProviderId == "alibaba-cloud-sms");
        var alibabaPackages = alibaba.Prices.Where(price => price.PricingModel == "package").ToList();
        var alibabaPayAsYouGo = alibaba.Prices.Where(price => price.PricingModel == "pay-as-you-go").ToList();

        Assert.AreEqual(5, tencentPackages.Count);
        Assert.AreEqual(5, tencentCustom.Count);
        Assert.AreEqual(9, alibabaPackages.Count);
        Assert.AreEqual(12, alibabaPayAsYouGo.Count);

        var tencentTenThousand = tencentPackages.Single(price => price.Quantity == 10000);
        Assert.AreEqual(470m, tencentTenThousand.TotalPrice);
        Assert.AreEqual(0.047m, tencentTenThousand.UnitPrice);
        Assert.AreEqual(123000m, tencentPackages.Single(price => price.Quantity == 3000000).TotalPrice);
        Assert.IsNull(tencentCustom.Single(price => price.MinQuantity == 3000000).MaxQuantity);
        Assert.AreEqual(0.05m, tencentCustom.Single(price => price.MinQuantity == 1000).UnitPrice);

        Assert.AreEqual(50m, alibabaPackages.Single(price => price.Quantity == 1000).TotalPrice);
        Assert.AreEqual(42000m, alibabaPackages.Single(price => price.Quantity == 1000000).TotalPrice);
        Assert.AreEqual(0.045m, alibabaPayAsYouGo.Single(price => price.Name.Contains("验证码/通知，月发送量≤10万条")).UnitPrice);
        Assert.AreEqual(0.038m, alibabaPayAsYouGo.Single(price => price.Name.Contains("验证码/通知，月发送量>300万条")).UnitPrice);
        Assert.AreEqual(0.055m, alibabaPayAsYouGo.Single(price => price.Name.Contains("推广短信，月发送量≤10万条")).UnitPrice);
    }

    [TestMethod]
    public void Validator_RejectsDuplicateProviderAndMissingQualification()
    {
        var evaluation = LoadEvaluation();
        var first = evaluation.Providers[0] with { Qualification = "" };
        var broken = evaluation with { Providers = [first, first, evaluation.Providers[1]] };

        var result = Validate(broken);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "DUPLICATE_PROVIDER_ID"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "QUALIFICATION_REQUIRED"));
    }

    [TestMethod]
    public void Validator_RejectsUnknownSourceAndNonHttpsUrl()
    {
        var evaluation = LoadEvaluation();
        var provider = evaluation.Providers[0];
        var prices = provider.Prices.ToList();
        prices[0] = prices[0] with { SourceId = "missing-source" };
        var sources = provider.Sources.ToList();
        sources[0] = sources[0] with { Url = "http://example.com/sms" };
        var brokenProvider = provider with { Prices = prices, Sources = sources };
        var broken = evaluation with { Providers = [brokenProvider, evaluation.Providers[1]] };

        var result = Validate(broken);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "PRICE_SOURCE_UNKNOWN"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "SOURCE_URL_INVALID"));
    }

    [TestMethod]
    public void Validator_RejectsAccountVerificationClaimAndMissingLimitations()
    {
        var evaluation = LoadEvaluation() with { Limitations = [] };
        var provider = evaluation.Providers[0] with { VerificationStatus = "account-verified" };
        var broken = evaluation with { Providers = [provider, evaluation.Providers[1]] };

        var result = Validate(broken);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "LIMITATIONS_REQUIRED"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "ACCOUNT_VERIFICATION_CONFLICT"));
    }

    [TestMethod]
    public void Validator_RejectsPackageWithoutQuantityOrTotalPriceAndInvalidCustomRange()
    {
        var evaluation = LoadEvaluation();
        var provider = evaluation.Providers[0];
        var prices = provider.Prices.ToList();
        prices[0] = prices[0] with { Quantity = null, TotalPrice = null };
        prices[5] = prices[5] with { MaxQuantity = 500 };
        var brokenProvider = provider with { Prices = prices };
        var broken = evaluation with { Providers = [brokenProvider, evaluation.Providers[1]] };

        var result = Validate(broken);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "PACKAGE_QUANTITY_INVALID"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "PACKAGE_TOTAL_PRICE_INVALID"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "CUSTOM_QUANTITY_RANGE_INVALID"));
    }

    [TestMethod]
    public void Validator_AllowsNotVerifiedCandidateWithoutFabricatedFacts()
    {
        var evaluation = LoadEvaluation();
        var source = new CloudServiceEvaluationSource
        {
            SourceId = "cloudbase-docs",
            Title = "CloudBase 登录文档",
            Url = "https://docs.cloudbase.net/authentication-v2/method/sms-login",
            RetrievedOn = new DateOnly(2026, 12, 25),
            EvidenceType = "public-docs"
        };
        var provider = new CloudServiceProvider
        {
            ProviderId = "tencent-cloudbase",
            DisplayName = "腾讯云 CloudBase",
            Service = "账号短信/邮箱登录",
            Region = "中国大陆",
            Qualification = "资质与套餐价格未核实",
            VerificationStatus = "not-verified",
            Sources = [source]
        };
        var broken = evaluation with { Providers = [provider] };

        var result = Validate(broken);

        Assert.IsTrue(result.IsValid, Describe(result));
    }

    [TestMethod]
    public void Json_RoundTripsEvaluationWithoutLosingSourcesOrPrices()
    {
        var evaluation = LoadEvaluation();

        var roundTripped = CloudServiceEvaluationJson.Deserialize(CloudServiceEvaluationJson.Serialize(evaluation));

        Assert.AreEqual(evaluation.EvaluationId, roundTripped.EvaluationId);
        Assert.AreEqual(evaluation.Providers.Count, roundTripped.Providers.Count);
        Assert.AreEqual(
            evaluation.Providers.Sum(provider => provider.Prices.Count),
            roundTripped.Providers.Sum(provider => provider.Prices.Count));
        Assert.AreEqual(
            evaluation.Providers.Sum(provider => provider.Sources.Count),
            roundTripped.Providers.Sum(provider => provider.Sources.Count));
        Assert.IsTrue(Validate(roundTripped).IsValid);
    }
}
