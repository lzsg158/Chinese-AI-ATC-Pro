namespace ChineseAiAtc.Core.Models;

/// <summary>MOD-15 aircraft add-on category. Unknown is default and degrades.</summary>
public enum AircraftAddonCategory { Unknown, Default, Paid, Modified, Freeware }

public enum AircraftCapabilityState { Unknown, Available, Unavailable }

public enum AircraftCapability { Fms, Radio, Autopilot, Flaps, Gear, StateDetection }

public sealed record AircraftCapabilityProfile
{
    public string? AircraftType { get; init; }
    public AircraftAddonCategory Category { get; init; }
    /// <summary>For modified add-ons: compatibility explicitly verified. Unverified degrades.</summary>
    public bool ModifiedCompatibilityVerified { get; init; }
    /// <summary>Paid add-on licence confirmed by the user. Never bypassed or inferred.</summary>
    public bool PaidLicenceConfirmed { get; init; }
    public IReadOnlyDictionary<AircraftCapability, AircraftCapabilityState>? Capabilities { get; init; }
    /// <summary>Separately verified capabilities through supported generic simulator interfaces, not protected add-on APIs.</summary>
    public IReadOnlyDictionary<AircraftCapability, AircraftCapabilityState>? GenericCapabilities { get; init; }
}

public sealed record AircraftCompatibilityIssue(string Code, string Message);

public enum AircraftCompatibilityStatus { Rejected, Compatible, Degraded }

public sealed record AircraftCompatibilityResult
{
    public AircraftCompatibilityStatus Status { get; init; }
    /// <summary>ATC keeps running even when degraded; a missing capability never stops ATC.</summary>
    public bool AtcContinues => Status != AircraftCompatibilityStatus.Rejected;
    public IReadOnlyDictionary<AircraftCapability, AircraftCapabilityState> EffectiveCapabilities { get; init; }
        = new Dictionary<AircraftCapability, AircraftCapabilityState>();
    public IReadOnlyList<AircraftCapability> UnavailableCapabilities { get; init; } = [];
    public IReadOnlyList<AircraftCompatibilityIssue> Issues { get; init; } = [];
    public string Message { get; init; } = "机模兼容性未判定。";
}

/// <summary>PC-08: title-based family hint only. A hint never proves category,
/// licence, or any capability; those still need independent confirmation.</summary>
public sealed record AircraftFamilyIdentification
{
    public string? NormalizedTitle { get; init; }
    public string? FamilyLabel { get; init; }
    public AircraftAddonCategory CategoryHint { get; init; } = AircraftAddonCategory.Unknown;
    public bool IsRecognized => FamilyLabel is not null;
    public string Message { get; init; } = "机模未识别。";
}

public enum AircraftCapabilitySource { Unavailable, GenericVerified, AdapterDeclared }

public sealed record AircraftCapabilityMatrixRow(
    AircraftCapability Capability,
    AircraftCapabilityState EffectiveState,
    AircraftCapabilitySource Source,
    string FallbackAction);

public enum FmsPlanSource { None, AircraftFms, SimBrief, Manual, MsfsWorld }

/// <summary>PC-08 FMS adapter choice. Fallback sources are labelled as such;
/// selecting one never claims the aircraft FMS was read.</summary>
public sealed record FmsAdapterSelection
{
    public FmsPlanSource Source { get; init; } = FmsPlanSource.None;
    public bool IsFallback => Source != FmsPlanSource.AircraftFms;
    public string Message { get; init; } = "无可用飞行计划来源。";
}
