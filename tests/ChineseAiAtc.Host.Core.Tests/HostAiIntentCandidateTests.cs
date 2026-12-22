using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostAiIntentCandidateTests
{
    [TestMethod]
    public async Task Workspace_ByAircraftKey_UsesDemoCandidateAndRefreshesSummary()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        var provider = new DemoAiIntentCandidateProvider();

        var result = await workspace.SendPilotMessageByAircraftKeyWithAiCandidateAsync(
            "aircraft-a",
            "CCA1234，我这边想把飞机挪一下。",
            provider);

        Assert.IsTrue(result.IsProcessed);
        Assert.AreEqual(AiIntentCandidateStatus.Accepted,
            result.AiIntentCandidateEvaluation?.Status);
        Assert.AreEqual(AtcIntent.RequestTaxi,
            result.AiIntentCandidateEvaluation?.EffectiveIntent);
        Assert.AreEqual("offline-demo", result.AiIntentCandidateEvaluation?.ProviderId);
        Assert.AreEqual(1, workspace.Sessions.Single().HistoryCount);
        Assert.IsNotNull(workspace.Sessions.Single().LastControllerResponse);
    }

    [TestMethod]
    public async Task Workspace_ByCallsign_UsesProviderForUniqueTarget()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);

        var result = await workspace.SendPilotMessageByCallsignWithAiCandidateAsync(
            "CCA1234，今天天气不错。",
            new FakeProvider(new AiIntentCandidate
            {
                Intent = AtcIntent.CheckIn,
                Confidence = 0.95
            }));

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
        Assert.AreEqual("aircraft-a", result.AircraftKey);
        Assert.AreEqual(AiIntentCandidateStatus.Accepted,
            result.AiIntentCandidateEvaluation?.Status);
        Assert.AreEqual(AtcIntent.CheckIn,
            result.AiIntentCandidateEvaluation?.EffectiveIntent);
        Assert.AreEqual(1, workspace.Sessions.Single().HistoryCount);
    }

    [TestMethod]
    public async Task Workspace_AmbiguousCallsign_DoesNotInvokeProvider()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        workspace.AddAircraft("aircraft-b", "CCA1234", AtcStation.Ground);
        var provider = new FakeProvider(null);

        var result = await workspace.SendPilotMessageByCallsignWithAiCandidateAsync(
            "CCA1234，今天天气不错。",
            provider);

        Assert.AreEqual(AtcPilotMessageRoutingStatus.AmbiguousCallsign, result.Status);
        Assert.AreEqual(0, provider.CallCount);
        Assert.AreEqual(0, workspace.Sessions.Sum(summary => summary.HistoryCount));
        Assert.IsNull(result.AiIntentCandidateEvaluation);
    }

    [TestMethod]
    public async Task Workspace_KnownIntent_DoesNotInvokeProvider()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        var provider = new FakeProvider(new AiIntentCandidate
        {
            Intent = AtcIntent.CheckIn,
            Confidence = 0.95
        });

        var result = await workspace.SendPilotMessageByAircraftKeyWithAiCandidateAsync(
            "aircraft-a",
            "CCA1234，申请滑行。",
            provider);

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
        Assert.AreEqual(0, provider.CallCount);
        Assert.AreEqual(AiIntentCandidateStatus.NotNeeded,
            result.AiIntentCandidateEvaluation?.Status);
    }

    private sealed class FakeProvider : IAiIntentCandidateProvider
    {
        private readonly AiIntentCandidate? _candidate;

        public FakeProvider(AiIntentCandidate? candidate) => _candidate = candidate;

        public string ProviderId => "test-provider";
        public int CallCount { get; private set; }

        public Task<AiIntentCandidate?> TryGetCandidateAsync(
            AiIntentCandidateContext context,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult(_candidate);
        }
    }
}
