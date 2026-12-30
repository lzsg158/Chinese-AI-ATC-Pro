using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

// R04.02 classification + lane separation: kinds are confirmed only by
// lane/source whitelist agreement; the Bridge source alone never proves
// AI or multiplayer, and external real flights never establish sessions.
[TestClass]
public sealed class TrafficSourceSeparationTests
{
    private static TrafficClassificationEvidence Evidence(
        string key, TrafficSourceLane lane, TrafficObjectKind claimed, string? source,
        string? callsign = null) => new()
        {
            StableKey = key,
            Lane = lane,
            ClaimedKind = claimed,
            Source = source,
            Callsign = callsign
        };

    [TestMethod]
    public void BridgeTarget_StaysUnknownKind_NeverGuessedAiOrMultiplayer()
    {
        foreach (var claimed in new[]
        {
            TrafficObjectKind.AiTraffic, TrafficObjectKind.MultiplayerTraffic,
            TrafficObjectKind.Ownship, TrafficObjectKind.ExternalRealFlight
        })
        {
            var result = TrafficSourceSeparation.Classify(Evidence(
                "sim:traffic:abc:7", TrafficSourceLane.SimulatorTraffic, claimed,
                TrafficClassificationSources.SimulatorBridge, "CCA1234"));
            Assert.AreEqual(TrafficObjectKind.Unknown, result.Kind, claimed.ToString());
            Assert.IsFalse(result.IsKindConfirmed, claimed.ToString());
            StringAssert.Contains(result.Label, "交通类型未知");
            Assert.IsTrue(result.Issues.Any(
                issue => issue.Code == "KIND_NOT_PROVABLE_FROM_SOURCE"));
        }

        var honest = TrafficSourceSeparation.Classify(Evidence(
            "sim:traffic:abc:7", TrafficSourceLane.SimulatorTraffic,
            TrafficObjectKind.Unknown, TrafficClassificationSources.SimulatorBridge));
        Assert.AreEqual(TrafficObjectKind.Unknown, honest.Kind);
        Assert.AreEqual(0, honest.Issues.Count);
        Assert.IsTrue(honest.CanEstablishSession);
    }

    [TestMethod]
    public void WhitelistedSources_ConfirmOwnshipAiMultiplayerExternal()
    {
        var ownship = TrafficSourceSeparation.Classify(Evidence(
            TrafficClassificationSources.OwnshipStableKey,
            TrafficSourceLane.OwnshipTelemetry, TrafficObjectKind.Ownship,
            TrafficClassificationSources.OwnshipBridge));
        Assert.AreEqual(TrafficObjectKind.Ownship, ownship.Kind);
        Assert.IsTrue(ownship.IsKindConfirmed);
        Assert.IsFalse(ownship.CanEstablishSession);

        var ai = TrafficSourceSeparation.Classify(Evidence(
            "sim:traffic:abc:9", TrafficSourceLane.SimulatorTraffic,
            TrafficObjectKind.AiTraffic, TrafficClassificationSources.AiFlag));
        Assert.AreEqual(TrafficObjectKind.AiTraffic, ai.Kind);
        Assert.IsTrue(ai.IsKindConfirmed);

        var multiplayer = TrafficSourceSeparation.Classify(Evidence(
            "mp:player-1", TrafficSourceLane.MultiplayerAdapter,
            TrafficObjectKind.MultiplayerTraffic,
            TrafficClassificationSources.MultiplayerVerified));
        Assert.AreEqual(TrafficObjectKind.MultiplayerTraffic, multiplayer.Kind);
        Assert.IsTrue(multiplayer.IsKindConfirmed);
        Assert.IsFalse(multiplayer.CanEstablishSession);

        var external = TrafficSourceSeparation.Classify(Evidence(
            "external:adsb-feed:CCA1234", TrafficSourceLane.ExternalRealFlight,
            TrafficObjectKind.ExternalRealFlight, "adsb-feed", "CCA1234"));
        Assert.AreEqual(TrafficObjectKind.ExternalRealFlight, external.Kind);
        Assert.IsTrue(external.IsKindConfirmed);
        Assert.IsFalse(external.CanEstablishSession);
    }

    [TestMethod]
    public void ForgedOrMismatchedSources_FailClosed()
    {
        // Invented source strings confirm nothing.
        var forged = TrafficSourceSeparation.Classify(Evidence(
            "sim:traffic:abc:7", TrafficSourceLane.SimulatorTraffic,
            TrafficObjectKind.AiTraffic, "totally-ai-trust-me"));
        Assert.AreEqual(TrafficObjectKind.Unknown, forged.Kind);
        Assert.IsFalse(forged.CanEstablishSession);

        // Simulator source presented as external real flight: lane confusion.
        var confused = TrafficSourceSeparation.Classify(Evidence(
            "external:MSFS2024_SIMCONNECT:X1", TrafficSourceLane.ExternalRealFlight,
            TrafficObjectKind.ExternalRealFlight,
            TrafficClassificationSources.SimulatorBridge));
        Assert.AreEqual(TrafficObjectKind.Unknown, confused.Kind);
        Assert.IsTrue(confused.Issues.Any(
            issue => issue.Code == "EXTERNAL_SOURCE_IS_SIMULATOR"));

        // External key inside simulator lane, and ownship key as traffic.
        var externalInSim = TrafficSourceSeparation.Classify(Evidence(
            "external:adsb-feed:X1", TrafficSourceLane.SimulatorTraffic,
            TrafficObjectKind.Unknown, TrafficClassificationSources.SimulatorBridge));
        Assert.IsFalse(externalInSim.CanEstablishSession);
        var ownshipAsTraffic = TrafficSourceSeparation.Classify(Evidence(
            TrafficClassificationSources.OwnshipStableKey,
            TrafficSourceLane.SimulatorTraffic, TrafficObjectKind.Unknown,
            TrafficClassificationSources.SimulatorBridge));
        Assert.IsFalse(ownshipAsTraffic.CanEstablishSession);

        // Illegal enum values, missing evidence, blank/overlong keys.
        var illegal = TrafficSourceSeparation.Classify(Evidence(
            "sim:traffic:abc:7", (TrafficSourceLane)99, (TrafficObjectKind)99,
            TrafficClassificationSources.SimulatorBridge));
        Assert.AreEqual(TrafficObjectKind.Unknown, illegal.Kind);
        Assert.IsFalse(illegal.CanEstablishSession);
        Assert.IsFalse(TrafficSourceSeparation.Classify(null).CanEstablishSession);
        Assert.IsFalse(TrafficSourceSeparation.Classify(Evidence(
            new string('k', 500), TrafficSourceLane.SimulatorTraffic,
            TrafficObjectKind.Unknown,
            TrafficClassificationSources.SimulatorBridge)).CanEstablishSession);
    }

    [TestMethod]
    public void Separation_DuplicateKeysAndOwnshipCollisionBlocked_SameCallsignAcrossLanesOk()
    {
        var duplicate = TrafficSourceSeparation.ValidateSeparation(
        [
            Evidence("sim:traffic:abc:7", TrafficSourceLane.SimulatorTraffic,
                TrafficObjectKind.Unknown,
                TrafficClassificationSources.SimulatorBridge, "CCA1234"),
            Evidence("sim:traffic:abc:7", TrafficSourceLane.SimulatorTraffic,
                TrafficObjectKind.Unknown,
                TrafficClassificationSources.SimulatorBridge, "CCA1234")
        ]);
        Assert.IsFalse(duplicate.IsSeparated);
        Assert.IsTrue(duplicate.Targets.All(target => !target.CanEstablishSession));

        // Same callsign in simulator and external lanes is legitimate and
        // must not merge: identity is the stable key only.
        var sameCallsign = TrafficSourceSeparation.ValidateSeparation(
        [
            Evidence(TrafficClassificationSources.OwnshipStableKey,
                TrafficSourceLane.OwnshipTelemetry, TrafficObjectKind.Ownship,
                TrafficClassificationSources.OwnshipBridge, "CCA1234"),
            Evidence("sim:traffic:abc:7", TrafficSourceLane.SimulatorTraffic,
                TrafficObjectKind.Unknown,
                TrafficClassificationSources.SimulatorBridge, "CCA1234"),
            Evidence("external:adsb-feed:CCA1234",
                TrafficSourceLane.ExternalRealFlight,
                TrafficObjectKind.ExternalRealFlight, "adsb-feed", "CCA1234")
        ]);
        Assert.IsTrue(sameCallsign.IsSeparated,
            string.Join(";", sameCallsign.Issues.Select(issue => issue.Code)));
        Assert.AreEqual(3, sameCallsign.Targets.Count);

        var missing = TrafficSourceSeparation.ValidateSeparation(null);
        Assert.IsFalse(missing.IsSeparated);
        Assert.AreEqual(0, missing.Targets.Count);
    }
}
