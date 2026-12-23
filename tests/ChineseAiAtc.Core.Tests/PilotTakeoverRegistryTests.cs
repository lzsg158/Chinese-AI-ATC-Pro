using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// MOD-08 / R04.09 adversarial tests: engage is never blocked, release
// needs explicit pilot confirmation, invalid input changes nothing,
// unknown aircraft fails closed.
[TestClass]
public sealed class PilotTakeoverRegistryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);

    private static PilotTakeoverRequest Engage(string? key = "sim:user") => new()
    {
        AircraftKey = key,
        Action = PilotTakeoverAction.EngageTakeover,
        TransitionTimeUtc = Now,
        Reason = "手动飞行"
    };

    private static PilotTakeoverRequest Release(
        bool? confirmed = true, string? key = "sim:user",
        DateTimeOffset? time = null) => new()
        {
            AircraftKey = key,
            Action = PilotTakeoverAction.ReleaseTakeover,
            ExplicitPilotConfirmation = confirmed,
            TransitionTimeUtc = time ?? Now.AddMinutes(1)
        };

    [TestMethod]
    public void EngageStopsAllAutomationAndKeepsManual()
    {
        var registry = new PilotTakeoverRegistry();
        Assert.IsFalse(registry.IsTakeoverActive("sim:user"));
        var result = registry.Apply(Engage());
        Assert.AreEqual(PilotTakeoverStatus.TakeoverEngaged, result.Status);
        Assert.IsTrue(registry.IsTakeoverActive("sim:user"));
        Assert.AreEqual(5, result.State!.StoppedAutomation.Count);
        Assert.IsTrue(result.State.StoppedAutomation.Contains(
            PilotAutomationKind.VoiceRadarGuidance));
        Assert.IsTrue(result.State.StoppedAutomation.Contains(
            PilotAutomationKind.AutopilotLinkage));
        Assert.IsTrue(result.State.StoppedAutomation.Contains(
            PilotAutomationKind.ApproachSequencing));
        StringAssert.Contains(result.Message, "手动功能保留");
        Assert.AreEqual(PilotTakeoverStatus.AlreadyEngaged,
            registry.Apply(Engage()).Status);
        Assert.IsTrue(registry.IsTakeoverActive("sim:user"));
    }

    [TestMethod]
    public void ReleaseRequiresExplicitConfirmation()
    {
        var registry = new PilotTakeoverRegistry();
        registry.Apply(Engage());
        foreach (var confirmed in new bool?[] { null, false })
        {
            var result = registry.Apply(Release(confirmed));
            Assert.AreEqual(PilotTakeoverStatus.Rejected, result.Status);
            Assert.IsTrue(registry.IsTakeoverActive("sim:user"));
        }
        var released = registry.Apply(Release());
        Assert.AreEqual(PilotTakeoverStatus.TakeoverReleased, released.Status);
        Assert.IsFalse(registry.IsTakeoverActive("sim:user"));
        Assert.AreEqual(0, released.State!.StoppedAutomation.Count);
        StringAssert.Contains(released.Message, "默认关闭");
        Assert.AreEqual(PilotTakeoverStatus.AlreadyReleased,
            registry.Apply(Release()).Status);
    }

    [TestMethod]
    public void EngageNeverBlockedByMissingMetadata()
    {
        var registry = new PilotTakeoverRegistry();
        var result = registry.Apply(new PilotTakeoverRequest
        {
            AircraftKey = "sim:user",
            Action = PilotTakeoverAction.EngageTakeover
        });
        Assert.AreEqual(PilotTakeoverStatus.TakeoverEngaged, result.Status);
        Assert.IsNull(result.State!.EngagedAtUtc);
        Assert.IsTrue(registry.IsTakeoverActive("sim:user"));
    }

    [TestMethod]
    public void InvalidInputChangesNothingAndUnknownFailsClosed()
    {
        var registry = new PilotTakeoverRegistry();
        foreach (var request in new[]
        {
            Engage(key: null),
            Engage(key: "  "),
            new PilotTakeoverRequest { AircraftKey = "sim:user" },
            new PilotTakeoverRequest
            {
                AircraftKey = "sim:user",
                Action = (PilotTakeoverAction)999
            },
            Engage() with
            {
                TransitionTimeUtc = new DateTimeOffset(
                    2026, 12, 24, 14, 0, 0, TimeSpan.FromHours(8))
            }
        })
            Assert.AreEqual(PilotTakeoverStatus.Rejected, registry.Apply(request).Status);
        Assert.IsFalse(registry.IsTakeoverActive("sim:user"));
        // Unidentifiable aircraft: automation stays blocked.
        Assert.IsTrue(registry.IsTakeoverActive(null));
        Assert.IsTrue(registry.IsTakeoverActive(""));
        Assert.IsNull(registry.GetState(null));
    }

    [TestMethod]
    public void ReleaseBeforeEngageRejectedAndAircraftIsolated()
    {
        var registry = new PilotTakeoverRegistry();
        registry.Apply(Engage());
        registry.Apply(Engage("sim:other"));
        var backwards = registry.Apply(Release(time: Now.AddMinutes(-1)));
        Assert.AreEqual(PilotTakeoverStatus.Rejected, backwards.Status);
        Assert.IsTrue(registry.IsTakeoverActive("sim:user"));
        registry.Apply(Release());
        Assert.IsFalse(registry.IsTakeoverActive("sim:user"));
        Assert.IsTrue(registry.IsTakeoverActive("sim:other"));
        Assert.AreEqual(2, registry.Snapshot().Count);
    }

    [TestMethod]
    public void DefaultResultIsRejected()
    {
        var fallback = new PilotTakeoverResult();
        Assert.AreEqual(PilotTakeoverStatus.Rejected, fallback.Status);
        Assert.IsNull(fallback.State);
    }
}
