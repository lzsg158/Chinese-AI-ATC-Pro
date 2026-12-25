using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Validates a captured cloud-service price record. It rejects missing qualification,
/// source and validity facts so an unverified allowance cannot become a promise of free
/// service. It never selects a provider and never treats a public page as an account quote.
/// </summary>
public sealed class CloudServiceEvaluationValidator
{
    private static readonly HashSet<string> PricingModels = new(StringComparer.Ordinal)
    {
        "package", "custom-package", "pay-as-you-go"
    };

    private static readonly HashSet<string> VerificationStatuses = new(StringComparer.Ordinal)
    {
        "account-verified", "public-pricing-page-only", "partial-public-page", "not-verified"
    };

    public CloudServiceEvaluationValidationResult Validate(CloudServiceEvaluation evaluation)
    {
        ArgumentNullException.ThrowIfNull(evaluation);

        var issues = new List<CloudServiceEvaluationIssue>();
        void Add(string code, string path, string message) =>
            issues.Add(new CloudServiceEvaluationIssue(code, CloudServiceEvaluationIssueSeverity.Error, path, message));

        if (evaluation.SchemaVersion != 1)
            Add("SCHEMA_VERSION_UNSUPPORTED", "schemaVersion", "当前仅支持云服务成本评估 schemaVersion=1。");
        if (string.IsNullOrWhiteSpace(evaluation.EvaluationId))
            Add("EVALUATION_ID_REQUIRED", "evaluationId", "必须提供评估记录编号。");
        if (evaluation.CapturedOn == default)
            Add("CAPTURE_DATE_REQUIRED", "capturedOn", "必须记录资料抓取日期。");
        if (!string.Equals(evaluation.Currency, "CNY", StringComparison.Ordinal))
            Add("CURRENCY_UNSUPPORTED", "currency", "当前记录仅支持人民币（CNY）报价。");
        if (string.IsNullOrWhiteSpace(evaluation.Region))
            Add("REGION_REQUIRED", "region", "必须记录报价适用地域。");
        if (string.IsNullOrWhiteSpace(evaluation.Scope))
            Add("SCOPE_REQUIRED", "scope", "必须记录本次评估范围。");
        if (!string.Equals(evaluation.SelectionStatus, "candidate-only-not-selected", StringComparison.Ordinal))
            Add("SELECTION_NOT_ALLOWED", "selectionStatus", "本记录只能保存候选资料，不能据此选定供应商。");
        if (!evaluation.AccountVerified && evaluation.Limitations.Count == 0)
            Add("LIMITATIONS_REQUIRED", "limitations", "未核实实际账户资格时必须写明限制与未核实事项。");
        if (evaluation.Providers.Count == 0)
            Add("PROVIDERS_REQUIRED", "providers", "至少需要一项候选服务资料。");

        var providerIds = new HashSet<string>(StringComparer.Ordinal);
        for (var providerIndex = 0; providerIndex < evaluation.Providers.Count; providerIndex++)
        {
            var provider = evaluation.Providers[providerIndex];
            var providerPath = $"providers/{providerIndex}";

            if (string.IsNullOrWhiteSpace(provider.ProviderId))
                Add("PROVIDER_ID_REQUIRED", $"{providerPath}/providerId", "候选服务必须具有唯一标识。");
            else if (!providerIds.Add(provider.ProviderId))
                Add("DUPLICATE_PROVIDER_ID", $"{providerPath}/providerId", $"候选服务标识重复：{provider.ProviderId}。");

            if (string.IsNullOrWhiteSpace(provider.DisplayName))
                Add("PROVIDER_NAME_REQUIRED", $"{providerPath}/displayName", "候选服务必须具有显示名称。");
            if (string.IsNullOrWhiteSpace(provider.Service))
                Add("SERVICE_REQUIRED", $"{providerPath}/service", "候选服务必须说明服务类别。");
            if (string.IsNullOrWhiteSpace(provider.Region))
                Add("PROVIDER_REGION_REQUIRED", $"{providerPath}/region", "候选服务必须说明适用地域。");
            if (string.IsNullOrWhiteSpace(provider.Qualification))
                Add("QUALIFICATION_REQUIRED", $"{providerPath}/qualification", "必须记录实名、企业或个人认证等资格条件。");
            if (string.IsNullOrWhiteSpace(provider.VerificationStatus) ||
                !VerificationStatuses.Contains(provider.VerificationStatus))
            {
                Add("INVALID_VERIFICATION_STATUS", $"{providerPath}/verificationStatus", "未知的核实状态。");
            }
            else if (string.Equals(provider.VerificationStatus, "account-verified", StringComparison.Ordinal) &&
                     !evaluation.AccountVerified)
            {
                Add("ACCOUNT_VERIFICATION_CONFLICT", $"{providerPath}/verificationStatus",
                    "评估记录标记未核实实际账户时，候选服务不得声称已按账户核实。");
            }

            if (provider.Sources.Count == 0)
                Add("SOURCES_REQUIRED", $"{providerPath}/sources", "必须记录至少一个可追溯的公开来源。");

            var sourceIds = new HashSet<string>(StringComparer.Ordinal);
            for (var sourceIndex = 0; sourceIndex < provider.Sources.Count; sourceIndex++)
            {
                var source = provider.Sources[sourceIndex];
                var sourcePath = $"{providerPath}/sources/{sourceIndex}";

                if (string.IsNullOrWhiteSpace(source.SourceId))
                    Add("SOURCE_ID_REQUIRED", $"{sourcePath}/sourceId", "来源必须具有标识。");
                else if (!sourceIds.Add(source.SourceId))
                    Add("DUPLICATE_SOURCE_ID", $"{sourcePath}/sourceId", $"来源标识重复：{source.SourceId}。");

                if (string.IsNullOrWhiteSpace(source.Title))
                    Add("SOURCE_TITLE_REQUIRED", $"{sourcePath}/title", "来源必须具有标题。");
                if (string.IsNullOrWhiteSpace(source.EvidenceType))
                    Add("EVIDENCE_TYPE_REQUIRED", $"{sourcePath}/evidenceType", "来源必须说明证据类型。");
                if (!Uri.TryCreate(source.Url, UriKind.Absolute, out var uri) ||
                    !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
                {
                    Add("SOURCE_URL_INVALID", $"{sourcePath}/url", "来源链接必须是可访问的 HTTPS 绝对地址。");
                }

                if (source.RetrievedOn == default)
                    Add("SOURCE_RETRIEVED_ON_REQUIRED", $"{sourcePath}/retrievedOn", "必须记录来源抓取日期。");
                else if (evaluation.CapturedOn != default && source.RetrievedOn > evaluation.CapturedOn)
                    Add("SOURCE_RETRIEVED_AFTER_CAPTURE", $"{sourcePath}/retrievedOn", "来源抓取日期不得晚于评估抓取日期。");
            }

            for (var tierIndex = 0; tierIndex < provider.FreeTiers.Count; tierIndex++)
            {
                var tier = provider.FreeTiers[tierIndex];
                var tierPath = $"{providerPath}/freeTiers/{tierIndex}";

                if (string.IsNullOrWhiteSpace(tier.Audience))
                    Add("FREE_TIER_AUDIENCE_REQUIRED", $"{tierPath}/audience", "免费额度必须说明适用对象。");
                if (tier.Quantity <= 0)
                    Add("FREE_TIER_QUANTITY_INVALID", $"{tierPath}/quantity", "免费额度数量必须大于零。");
                if (string.IsNullOrWhiteSpace(tier.Unit))
                    Add("FREE_TIER_UNIT_REQUIRED", $"{tierPath}/unit", "免费额度必须说明计量单位。");
                if (string.IsNullOrWhiteSpace(tier.Validity))
                    Add("FREE_TIER_VALIDITY_REQUIRED", $"{tierPath}/validity", "免费额度必须说明有效期。");
                if (string.IsNullOrWhiteSpace(tier.Condition))
                    Add("FREE_TIER_CONDITION_REQUIRED", $"{tierPath}/condition", "免费额度必须说明领取条件。");
                if (string.IsNullOrWhiteSpace(tier.SourceId) || !sourceIds.Contains(tier.SourceId))
                    Add("FREE_TIER_SOURCE_UNKNOWN", $"{tierPath}/sourceId", "免费额度引用的来源不存在。");
            }

            for (var priceIndex = 0; priceIndex < provider.Prices.Count; priceIndex++)
            {
                var price = provider.Prices[priceIndex];
                var pricePath = $"{providerPath}/prices/{priceIndex}";

                if (string.IsNullOrWhiteSpace(price.PricingModel) || !PricingModels.Contains(price.PricingModel))
                    Add("PRICING_MODEL_INVALID", $"{pricePath}/pricingModel", "未知的计费模式。");
                if (string.IsNullOrWhiteSpace(price.Name))
                    Add("PRICE_NAME_REQUIRED", $"{pricePath}/name", "价格项必须具有名称。");
                if (string.IsNullOrWhiteSpace(price.Audience))
                    Add("PRICE_AUDIENCE_REQUIRED", $"{pricePath}/audience", "价格项必须说明适用认证类型或短信类型。");
                if (string.IsNullOrWhiteSpace(price.PriceUnit))
                    Add("PRICE_UNIT_REQUIRED", $"{pricePath}/priceUnit", "价格项必须说明计价单位。");
                if (string.IsNullOrWhiteSpace(price.Condition))
                    Add("PRICE_CONDITION_REQUIRED", $"{pricePath}/condition", "价格项必须说明适用条件。");
                if (price.UnitPrice <= 0)
                    Add("UNIT_PRICE_INVALID", $"{pricePath}/unitPrice", "单价必须大于零。");
                if (string.IsNullOrWhiteSpace(price.SourceId) || !sourceIds.Contains(price.SourceId))
                    Add("PRICE_SOURCE_UNKNOWN", $"{pricePath}/sourceId", "价格项引用的来源不存在。");

                if (string.Equals(price.PricingModel, "package", StringComparison.Ordinal))
                {
                    if (price.Quantity is null or <= 0)
                        Add("PACKAGE_QUANTITY_INVALID", $"{pricePath}/quantity", "套餐包必须记录包含的短信条数。");
                    if (price.TotalPrice is null or <= 0)
                        Add("PACKAGE_TOTAL_PRICE_INVALID", $"{pricePath}/totalPrice", "套餐包必须记录套餐总价。");
                }

                if (string.Equals(price.PricingModel, "custom-package", StringComparison.Ordinal))
                {
                    if (price.MinQuantity is null or <= 0)
                        Add("CUSTOM_MIN_QUANTITY_INVALID", $"{pricePath}/minQuantity", "自定义套餐必须记录最低条数。");
                    if (price.MaxQuantity is not null &&
                        price.MinQuantity is not null &&
                        price.MaxQuantity < price.MinQuantity)
                    {
                        Add("CUSTOM_QUANTITY_RANGE_INVALID", $"{pricePath}/maxQuantity", "自定义套餐上限不得低于下限。");
                    }
                }
            }

            if (provider.FreeTiers.Count == 0 &&
                provider.Prices.Count == 0 &&
                !string.Equals(provider.VerificationStatus, "not-verified", StringComparison.Ordinal))
            {
                Add("PROVIDER_FACTS_REQUIRED", providerPath, "已核实资料的候选服务至少需要一条免费额度或价格记录。");
            }
        }

        return new CloudServiceEvaluationValidationResult(issues);
    }
}
