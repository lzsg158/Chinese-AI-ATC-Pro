using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>PC-08 production entry: current Bridge identity + declared profile
/// -> family hint, capability matrix and FMS fallback selection. Stale or
/// mismatched identity discards declarations instead of inheriting them.</summary>
public sealed class HostAircraftCompatibilityWorkspace
{
    private readonly AircraftCompatibilityEvaluator _evaluator = new();

    public sealed record Assessment(
        BridgeAircraftIdentity Identity,
        AircraftFamilyIdentification Identification,
        AircraftCompatibilityResult Compatibility,
        IReadOnlyList<AircraftCapabilityMatrixRow> Matrix,
        FmsAdapterSelection FmsSelection,
        string Message);

    public Assessment Evaluate(BridgeTelemetryObservation? telemetry,
        AircraftCapabilityProfile? profile,
        bool hasFmsSnapshot = false, bool hasSimBriefPlan = false,
        bool hasManualPlan = false, bool hasMsfsWorldPlan = false)
    {
        var identity = BridgeAircraftIdentityReader.Read(telemetry);
        var identification = AircraftCompatibilityMatrix.Identify(identity.Title);
        AircraftCapabilityProfile? effectiveProfile = profile;
        string? guard = null;
        if (!identity.IsAvailable)
        {
            effectiveProfile = null;
            guard = "当前机模身份不可用，旧声明不沿用。";
        }
        else if (profile is not null && !string.IsNullOrWhiteSpace(profile.AircraftType))
        {
            var declared = AircraftCompatibilityMatrix.NormalizeTitle(profile.AircraftType);
            var current = identification.NormalizedTitle;
            if (declared is null || current is null
                || (!current.Contains(declared, StringComparison.Ordinal)
                    && !declared.Contains(current, StringComparison.Ordinal)))
            {
                effectiveProfile = profile with { Capabilities = null, GenericCapabilities = null };
                guard = "声明机型与当前机模标题不一致，能力声明已隔离，请重新确认。";
            }
        }
        var compatibility = _evaluator.Evaluate(effectiveProfile);
        var matrix = AircraftCompatibilityMatrix.BuildMatrix(effectiveProfile, compatibility);
        var fms = AircraftCompatibilityMatrix.SelectFmsSource(
            compatibility, hasFmsSnapshot, hasSimBriefPlan, hasManualPlan, hasMsfsWorldPlan);
        var message = string.Join(" ", new[] { guard, identification.Message, compatibility.Message, fms.Message }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
        return new(identity, identification, compatibility, matrix, fms, message);
    }
}
