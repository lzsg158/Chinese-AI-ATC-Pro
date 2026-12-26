namespace ChineseAiAtc.Core.Models;

/// <summary>
/// Capabilities a domestic cloud provider adapter may declare. Capabilities are only
/// advertised when the captured provider evidence supports them; the evaluation file
/// currently covers domestic SMS pricing only.
/// </summary>
[Flags]
public enum CloudProviderCapability
{
    None = 0,
    SmsVerification = 1,
    EmailVerification = 2,
    OptionalBackup = 4,
    AccountSession = 8,
    Migration = 16
}

/// <summary>
/// Qualification state of a provider candidate. A public price page never makes a provider
/// ready for use; account qualification must be verified before any real integration.
/// </summary>
public enum CloudProviderReadiness
{
    VerificationRequired,
    Ready,
    Unavailable
}

/// <summary>
/// Provider-neutral description used to isolate region, plan, SMS, mail and migration
/// differences between cloud providers. It is not a provider selection.
/// </summary>
public sealed record CloudProviderDescriptor
{
    public string ProviderId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;
    public string Service { get; init; } = string.Empty;
    public string Qualification { get; init; } = string.Empty;
    public string VerificationStatus { get; init; } = string.Empty;
    public bool AccountVerified { get; init; }
    public CloudProviderCapability Capabilities { get; init; }
    public IReadOnlyList<string> PlanNames { get; init; } = [];
    public IReadOnlyList<string> Notes { get; init; } = [];
}

/// <summary>
/// Offline selection request. QualificationVerified is an operator assertion for the
/// current test; it is never inferred from public pricing pages.
/// </summary>
public sealed record CloudProviderSelectionRequest
{
    public string Region { get; init; } = string.Empty;
    public CloudProviderCapability RequiredCapabilities { get; init; }
    public string? PlanName { get; init; }
    public bool QualificationVerified { get; init; }
}

public sealed record CloudProviderSelectionResult
{
    public bool Succeeded { get; init; }
    public CloudProviderReadiness Readiness { get; init; }
    public string ProviderId { get; init; } = string.Empty;
    public string? PlanName { get; init; }
    public IReadOnlyList<string> Issues { get; init; } = [];
}

public sealed record CloudProviderMigrationStep
{
    public int Order { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;
    public bool RequiresNetwork { get; init; }
}

/// <summary>
/// Preview of a provider migration. Planning never contacts a provider and never moves
/// data; the local ATC and flight records stay authoritative during migration.
/// </summary>
public sealed record CloudProviderMigrationPlan
{
    public bool Succeeded { get; init; }
    public bool PreviewOnly { get; init; } = true;
    public IReadOnlyList<CloudProviderMigrationStep> Steps { get; init; } = [];
    public IReadOnlyList<string> Issues { get; init; } = [];
}
