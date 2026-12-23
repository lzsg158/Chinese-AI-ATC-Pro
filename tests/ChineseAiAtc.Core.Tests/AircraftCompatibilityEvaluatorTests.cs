using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AircraftCompatibilityEvaluatorTests
{
    private readonly AircraftCompatibilityEvaluator _evaluator = new();

    private static Dictionary<AircraftCapability, AircraftCapabilityState> AllAvailable() =>
        Enum.GetValues<AircraftCapability>()
            .ToDictionary(c => c, _ => AircraftCapabilityState.Available);

    private static AircraftCapabilityProfile Profile() => new()
    {
        AircraftType = "B738",
        Category = AircraftAddonCategory.Default,
        Capabilities = AllAvailable()
    };

    [TestMethod]
    public void DefaultAllAvailableCompatible()
    {
        var r = _evaluator.Evaluate(Profile());
        Assert.AreEqual(AircraftCompatibilityStatus.Compatible, r.Status);
        Assert.IsTrue(r.AtcContinues);
    }

    [TestMethod]
    public void UnknownCapabilityDegradesOnlyThatFeature()
    {
        var caps = AllAvailable();
        caps.Remove(AircraftCapability.Autopilot);
        var r = _evaluator.Evaluate(Profile() with { Capabilities = caps });
        Assert.AreEqual(AircraftCompatibilityStatus.Degraded, r.Status);
        Assert.IsTrue(r.AtcContinues);
        CollectionAssert.AreEqual(new[] { AircraftCapability.Autopilot },
            r.UnavailableCapabilities.ToArray());
        Assert.AreEqual(AircraftCapabilityState.Available,
            r.EffectiveCapabilities[AircraftCapability.Radio]);
    }

    [TestMethod]
    public void PaidUnconfirmedAndModifiedUnverifiedDegradeAll()
    {
        var paid = _evaluator.Evaluate(Profile() with
        { Category = AircraftAddonCategory.Paid, PaidLicenceConfirmed = false });
        Assert.AreEqual(AircraftCompatibilityStatus.Degraded, paid.Status);
        Assert.AreEqual(6, paid.UnavailableCapabilities.Count);
        StringAssert.Contains(paid.Message, "ATC 继续运行");
        var generic = _evaluator.Evaluate(Profile() with { Category = AircraftAddonCategory.Paid,
            GenericCapabilities = new Dictionary<AircraftCapability, AircraftCapabilityState>
            { [AircraftCapability.Radio] = AircraftCapabilityState.Available } });
        Assert.AreEqual(AircraftCapabilityState.Available, generic.EffectiveCapabilities[AircraftCapability.Radio]);
        var modified = _evaluator.Evaluate(Profile() with
        { Category = AircraftAddonCategory.Modified, ModifiedCompatibilityVerified = false });
        Assert.AreEqual(6, modified.UnavailableCapabilities.Count);
        var verified = _evaluator.Evaluate(Profile() with
        { Category = AircraftAddonCategory.Modified, ModifiedCompatibilityVerified = true });
        Assert.AreEqual(AircraftCompatibilityStatus.Compatible, verified.Status);
    }

    [TestMethod]
    public void UnknownCategoryAndMissingProfileDegrade()
    {
        foreach (var p in new AircraftCapabilityProfile?[] { null,
            Profile() with { Category = AircraftAddonCategory.Unknown },
            Profile() with { Capabilities = null } })
        {
            var result = _evaluator.Evaluate(p);
            Assert.AreEqual(AircraftCompatibilityStatus.Degraded, result.Status);
            Assert.IsTrue(result.AtcContinues);
        }
    }
}
