using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AircraftCompatibilityMatrixTests
{
    [TestMethod]
    public void IdentifyKnownDefaultHintsOnly()
    {
        var r = AircraftCompatibilityMatrix.Identify("Cessna 172 Skyhawk G1000");
        Assert.IsTrue(r.IsRecognized);
        Assert.AreEqual(AircraftAddonCategory.Default, r.CategoryHint);
        StringAssert.Contains(r.Message, "不凭标题推断");
    }

    [TestMethod]
    public void IdentifyThirdPartyDoesNotAssumePaidOrCapability()
    {
        var r = AircraftCompatibilityMatrix.Identify("PMDG 737-800");
        Assert.IsTrue(r.IsRecognized);
        Assert.AreEqual(AircraftAddonCategory.Unknown, r.CategoryHint);
    }

    [TestMethod]
    public void IdentifyUnknownAndInvalidFailClosed()
    {
        Assert.IsFalse(AircraftCompatibilityMatrix.Identify("Mystery Plane").IsRecognized);
        Assert.IsFalse(AircraftCompatibilityMatrix.Identify(null).IsRecognized);
        Assert.IsFalse(AircraftCompatibilityMatrix.Identify(new string('x', 300)).IsRecognized);
        Assert.IsFalse(AircraftCompatibilityMatrix.Identify("bad\ttitle").IsRecognized);
    }

    [TestMethod]
    public void MatrixMarksSourcesAndFallbacks()
    {
        var profile = new AircraftCapabilityProfile
        {
            AircraftType = "Cessna 172", Category = AircraftAddonCategory.Default,
            GenericCapabilities = new Dictionary<AircraftCapability, AircraftCapabilityState>
                { [AircraftCapability.Radio] = AircraftCapabilityState.Available },
            Capabilities = new Dictionary<AircraftCapability, AircraftCapabilityState>
                { [AircraftCapability.Fms] = AircraftCapabilityState.Available }
        };
        var result = new AircraftCompatibilityEvaluator().Evaluate(profile);
        var matrix = AircraftCompatibilityMatrix.BuildMatrix(profile, result);
        Assert.AreEqual(6, matrix.Count);
        Assert.AreEqual(AircraftCapabilitySource.GenericVerified,
            matrix.Single(r => r.Capability == AircraftCapability.Radio).Source);
        Assert.AreEqual(AircraftCapabilitySource.AdapterDeclared,
            matrix.Single(r => r.Capability == AircraftCapability.Fms).Source);
        Assert.AreEqual(AircraftCapabilitySource.Unavailable,
            matrix.Single(r => r.Capability == AircraftCapability.Gear).Source);
        StringAssert.Contains(matrix.Single(r => r.Capability == AircraftCapability.Gear).FallbackAction, "人工");
    }

    [TestMethod]
    public void FmsSelectionPrefersVerifiedFmsThenLabelledFallbacks()
    {
        var available = new AircraftCompatibilityResult
        {
            EffectiveCapabilities = new Dictionary<AircraftCapability, AircraftCapabilityState>
                { [AircraftCapability.Fms] = AircraftCapabilityState.Available }
        };
        Assert.AreEqual(FmsPlanSource.AircraftFms,
            AircraftCompatibilityMatrix.SelectFmsSource(available, true, true, true, true).Source);
        var noSnapshot = AircraftCompatibilityMatrix.SelectFmsSource(available, false, true, true, true);
        Assert.AreEqual(FmsPlanSource.SimBrief, noSnapshot.Source);
        Assert.IsTrue(noSnapshot.IsFallback);
        Assert.AreEqual(FmsPlanSource.Manual,
            AircraftCompatibilityMatrix.SelectFmsSource(null, true, false, true, true).Source);
        Assert.AreEqual(FmsPlanSource.MsfsWorld,
            AircraftCompatibilityMatrix.SelectFmsSource(null, false, false, false, true).Source);
        Assert.AreEqual(FmsPlanSource.None,
            AircraftCompatibilityMatrix.SelectFmsSource(null, false, false, false, false).Source);
    }
}
