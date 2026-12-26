using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Provider-neutral contract for the MOD-40 adapter layer. Implementations describe
/// region, plan, SMS/mail and migration differences and answer offline selection and
/// migration-preview questions. A real provider adapter must use authorized APIs and
/// protected credentials; this layer never returns verification codes to the client.
/// </summary>
public interface ICloudProviderAdapter
{
    CloudProviderDescriptor Descriptor { get; }
    CloudProviderSelectionResult EvaluateSelection(CloudProviderSelectionRequest request);
    CloudProviderMigrationPlan PlanMigration(CloudProviderSelectionRequest request);
}

/// <summary>
/// Offline adapter built from a captured cloud-service evaluation record. It maps only
/// the capabilities the captured service actually covers: a domestic SMS provider never
/// advertises email, account-session, migration or cloud-backup capability, and a public
/// pricing page never marks the account as verified.
/// </summary>
public sealed class EvaluationCloudProviderAdapter : ICloudProviderAdapter
{
    public EvaluationCloudProviderAdapter(CloudServiceProvider provider, bool accountVerified)
    {
        ArgumentNullException.ThrowIfNull(provider);
        var capabilities = CapabilitiesFor(provider.Service);
        var verified = accountVerified &&
                       string.Equals(provider.VerificationStatus, "account-verified", StringComparison.Ordinal);
        Descriptor = new CloudProviderDescriptor
        {
            ProviderId = provider.ProviderId,
            DisplayName = provider.DisplayName,
            Region = provider.Region,
            Service = provider.Service,
            Qualification = provider.Qualification,
            VerificationStatus = provider.VerificationStatus,
            AccountVerified = verified,
            Capabilities = capabilities,
            PlanNames = provider.Prices
                .Select(price => price.Name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.Ordinal)
                .ToArray(),
            Notes = provider.Notes.ToArray()
        };
    }

    public CloudProviderDescriptor Descriptor { get; }

    public CloudProviderSelectionResult EvaluateSelection(CloudProviderSelectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var issues = new List<string>();
        if (request.RequiredCapabilities == CloudProviderCapability.None)
            issues.Add("至少需要声明一项所需云服务能力。");
        if (!string.IsNullOrWhiteSpace(request.Region) && !RegionMatches(Descriptor.Region, request.Region))
            issues.Add($"该提供方不适用于所选地域：{request.Region}。");
        if (request.RequiredCapabilities != CloudProviderCapability.None &&
            (Descriptor.Capabilities & request.RequiredCapabilities) != request.RequiredCapabilities)
        {
            var missing = request.RequiredCapabilities & ~Descriptor.Capabilities;
            issues.Add($"该提供方的公开资料未覆盖所需能力：{Describe(missing)}。");
        }
        if (!string.IsNullOrWhiteSpace(request.PlanName) &&
            !Descriptor.PlanNames.Contains(request.PlanName, StringComparer.Ordinal))
            issues.Add($"该提供方缺少所选套餐：{request.PlanName}。");

        var qualificationVerified = Descriptor.AccountVerified && request.QualificationVerified;
        if (!qualificationVerified)
            issues.Add("提供方真实账号资格与套餐计费尚未核实，不能直接启用。");

        var succeeded = issues.Count == 0;
        return new CloudProviderSelectionResult
        {
            Succeeded = succeeded,
            Readiness = succeeded
                ? CloudProviderReadiness.Ready
                : qualificationVerified
                    ? CloudProviderReadiness.Unavailable
                    : CloudProviderReadiness.VerificationRequired,
            ProviderId = Descriptor.ProviderId,
            PlanName = request.PlanName,
            Issues = issues
        };
    }

    public CloudProviderMigrationPlan PlanMigration(CloudProviderSelectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var selection = EvaluateSelection(request);
        if (!selection.Succeeded)
        {
            return new CloudProviderMigrationPlan
            {
                Succeeded = false,
                Issues = selection.Issues
            };
        }

        return new CloudProviderMigrationPlan
        {
            Succeeded = true,
            PreviewOnly = true,
            Steps =
            [
                new CloudProviderMigrationStep
                {
                    Order = 1,
                    Title = "保持本地管制与记录可用",
                    Detail = "迁移期间本地基础管制、本地飞行记录和原创数据保持独立，不等待云服务。",
                    RequiresNetwork = false
                },
                new CloudProviderMigrationStep
                {
                    Order = 2,
                    Title = "在授权范围内导出原提供方数据",
                    Detail = "由操作员在原提供方授权界面导出账号、配置与可选备份；本适配层不自动执行网络操作。",
                    RequiresNetwork = true
                },
                new CloudProviderMigrationStep
                {
                    Order = 3,
                    Title = "核验新提供方资格与套餐",
                    Detail = "登录新提供方核对实名或企业资格、短信或邮件能力、套餐计费、限额和适用地域。",
                    RequiresNetwork = true
                },
                new CloudProviderMigrationStep
                {
                    Order = 4,
                    Title = "在授权范围内导入并核对",
                    Detail = "导入数据后核对账号状态、可选备份数量与本地记录一致，核对完成前保留本地回退。",
                    RequiresNetwork = true
                }
            ]
        };
    }

    private static CloudProviderCapability CapabilitiesFor(string service)
    {
        var capabilities = CloudProviderCapability.None;
        if (service.Contains("短信", StringComparison.Ordinal) ||
            service.Contains("SMS", StringComparison.OrdinalIgnoreCase))
            capabilities |= CloudProviderCapability.SmsVerification;
        if (service.Contains("邮件", StringComparison.Ordinal) ||
            service.Contains("mail", StringComparison.OrdinalIgnoreCase))
            capabilities |= CloudProviderCapability.EmailVerification;
        return capabilities;
    }

    private static bool RegionMatches(string providerRegion, string requestedRegion)
    {
        var provider = providerRegion.Trim();
        var requested = requestedRegion.Trim();
        return string.Equals(provider, requested, StringComparison.Ordinal) ||
               provider.StartsWith(requested + "（", StringComparison.Ordinal);
    }

    private static string Describe(CloudProviderCapability capabilities)
    {
        var names = new List<string>();
        foreach (var capability in new[]
                 {
                     CloudProviderCapability.SmsVerification,
                     CloudProviderCapability.EmailVerification,
                     CloudProviderCapability.OptionalBackup,
                     CloudProviderCapability.AccountSession,
                     CloudProviderCapability.Migration
                 })
        {
            if ((capabilities & capability) == capability)
                names.Add(capability.ToString());
        }
        return names.Count == 0 ? "未知能力" : string.Join("、", names);
    }
}

/// <summary>
/// Catalog of provider adapters keyed by provider id. It is an offline boundary for future
/// real provider integrations and never selects a provider from public-price pages alone.
/// </summary>
public sealed class CloudProviderAdapterCatalog
{
    private readonly List<ICloudProviderAdapter> _adapters;

    public CloudProviderAdapterCatalog(IEnumerable<ICloudProviderAdapter> adapters)
    {
        ArgumentNullException.ThrowIfNull(adapters);
        _adapters = [];
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var adapter in adapters)
        {
            if (adapter is null)
                throw new ArgumentException("云服务提供方适配器不能为 null。", nameof(adapters));
            var id = adapter.Descriptor.ProviderId;
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("云服务提供方适配器必须具有提供方编号。", nameof(adapters));
            if (!ids.Add(id))
                throw new ArgumentException($"云服务提供方编号重复：{id}。", nameof(adapters));
            _adapters.Add(adapter);
        }
    }

    public IReadOnlyList<CloudProviderDescriptor> Descriptors =>
        _adapters.Select(adapter => adapter.Descriptor).ToArray();

    public CloudProviderSelectionResult Select(string providerId, CloudProviderSelectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var adapter = _adapters.FirstOrDefault(item =>
            string.Equals(item.Descriptor.ProviderId, providerId, StringComparison.Ordinal));
        if (adapter is null)
        {
            return new CloudProviderSelectionResult
            {
                Succeeded = false,
                Readiness = CloudProviderReadiness.Unavailable,
                ProviderId = providerId ?? string.Empty,
                Issues = [$"未找到云服务提供方：{providerId}。"]
            };
        }
        return adapter.EvaluateSelection(request);
    }

    public CloudProviderMigrationPlan PlanMigration(string providerId, CloudProviderSelectionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var adapter = _adapters.FirstOrDefault(item =>
            string.Equals(item.Descriptor.ProviderId, providerId, StringComparison.Ordinal));
        if (adapter is null)
        {
            return new CloudProviderMigrationPlan
            {
                Succeeded = false,
                Issues = [$"未找到云服务提供方：{providerId}。"]
            };
        }
        return adapter.PlanMigration(request);
    }

    public static CloudProviderAdapterCatalog FromEvaluation(CloudServiceEvaluation evaluation)
    {
        ArgumentNullException.ThrowIfNull(evaluation);
        return new CloudProviderAdapterCatalog(
            evaluation.Providers.Select(provider =>
                (ICloudProviderAdapter)new EvaluationCloudProviderAdapter(provider, evaluation.AccountVerified)));
    }
}
