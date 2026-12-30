using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAircraftCompatibilityWorkspaceTests
{
    private static BridgeTelemetryObservation Telemetry(string title) =>
        new(Guid.NewGuid(), 1, 1, "{\"aircraft\":\"" + title + "\"}");

    private static AircraftCapabilityProfile Profile(string type) => new()
    {
        AircraftType = type, Category = AircraftAddonCategory.Default,
        Capabilities = Enum.GetValues<AircraftCapability>()
            .ToDictionary(c => c, _ => AircraftCapabilityState.Available)
    };

    [TestMethod]
    public void MatchingIdentityUsesProfileAndFms()
    {
        var r = new HostAircraftCompatibilityWorkspace()
            .Evaluate(Telemetry("Cessna 172 Skyhawk"), Profile("Cessna 172"), hasFmsSnapshot: true);
        Assert.IsTrue(r.Identification.IsRecognized);
        Assert.AreEqual(FmsPlanSource.AircraftFms, r.FmsSelection.Source);
        Assert.AreEqual(6, r.Matrix.Count);
    }

    [TestMethod]
    public void MissingIdentityDiscardsDeclarations()
    {
        var r = new HostAircraftCompatibilityWorkspace()
            .Evaluate(null, Profile("Cessna 172"), hasFmsSnapshot: true, hasSimBriefPlan: true);
        Assert.AreEqual(FmsPlanSource.SimBrief, r.FmsSelection.Source);
        Assert.IsTrue(r.Matrix.All(m => m.EffectiveState == AircraftCapabilityState.Unavailable));
        StringAssert.Contains(r.Message, "不沿用");
    }

    [TestMethod]
    public void MismatchedDeclaredTypeIsIsolated()
    {
        var r = new HostAircraftCompatibilityWorkspace()
            .Evaluate(Telemetry("Cessna 172 Skyhawk"), Profile("Boeing 787"),
                hasFmsSnapshot: true, hasManualPlan: true);
        Assert.AreEqual(FmsPlanSource.Manual, r.FmsSelection.Source);
        StringAssert.Contains(r.Message, "不一致");
    }
}
