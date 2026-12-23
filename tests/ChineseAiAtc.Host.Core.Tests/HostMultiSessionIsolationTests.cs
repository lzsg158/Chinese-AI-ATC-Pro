using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

/// <summary>
/// R01.04 Host multi-session acceptance: routing, language, summaries,
/// journal persistence and recognized-field display must not leak across
/// sessions. Tests only; no production behavior is changed here.
/// </summary>
[TestClass]
public sealed class HostMultiSessionIsolationTests
{
    private sealed class RecordingJournalSink : IAtcSessionEventJournalSink
    {
        public List<AtcSessionEvent> Events { get; } = [];

        public bool TryAppend(AtcSessionEvent item, out string errorCode)
        {
            Events.Add(item);
            errorCode = string.Empty;
            return true;
        }
    }

    private sealed class CountingProvider : IAiIntentCandidateProvider
    {
        public string ProviderId => "isolation-test-provider";
        public int CallCount { get; private set; }

        public Task<AiIntentCandidate?> TryGetCandidateAsync(
            AiIntentCandidateContext context,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return Task.FromResult<AiIntentCandidate?>(new AiIntentCandidate
            {
                Intent = AtcIntent.RequestTaxi,
                Confidence = 0.95
            });
        }
    }

    private static AtcSessionSummary Summary(
        HostSessionWorkspace workspace, string aircraftKey) =>
        workspace.Sessions.Single(summary => summary.AircraftKey == aircraftKey);

    [TestMethod]
    public async Task AmbiguousCallsign_AiAsyncSend_DoesNotInvokeProviderOrMutate()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-b", "CCA1234", AtcStation.Ground);
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Tower);
        var provider = new CountingProvider();

        var result = await workspace.SendPilotMessageByCallsignWithAiCandidateAsync(
            "CCA1234，我这边想把飞机挪一下。", provider);

        Assert.AreEqual(AtcPilotMessageRoutingStatus.AmbiguousCallsign, result.Status);
        CollectionAssert.AreEqual(
            new[] { "aircraft-a", "aircraft-b" },
            result.MatchingAircraftKeys.ToArray());
        Assert.AreEqual(0, provider.CallCount);
        Assert.IsTrue(workspace.Sessions.All(summary =>
            summary.HistoryCount == 0 && summary.LastControllerResponse is null));
    }

    [TestMethod]
    public async Task AiAsyncSendByKey_WritesEventsOnlyToTargetSession()
    {
        var sink = new RecordingJournalSink();
        var workspace = new HostSessionWorkspace(eventJournalSink: sink);
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Ground);
        workspace.AddAircraft("aircraft-b", "CES5678", AtcStation.Ground);
        var targetSessionId = Summary(workspace, "aircraft-a").SessionId;
        // Session creation itself journals per-session initial events.
        var baselineEventCount = sink.Events.Count;
        var provider = new CountingProvider();

        var result = await workspace.SendPilotMessageByAircraftKeyWithAiCandidateAsync(
            "aircraft-a", "CCA1234，我这边想把飞机挪一下。", provider);

        Assert.IsTrue(result.IsProcessed);
        Assert.AreEqual(1, Summary(workspace, "aircraft-a").HistoryCount);
        Assert.AreEqual(0, Summary(workspace, "aircraft-b").HistoryCount);
        Assert.IsNull(Summary(workspace, "aircraft-b").LastControllerResponse);
        Assert.IsTrue(sink.Events.Count > baselineEventCount);
        Assert.IsTrue(sink.Events.Skip(baselineEventCount)
            .All(item => item.SessionId == targetSessionId));
        Assert.AreEqual(
            sink.Events.Count(item => item.SessionId == targetSessionId),
            Summary(workspace, "aircraft-a").EventJournalCount);
    }

    [TestMethod]
    public void NormalSendByKey_JournalAndSummaryStayWithTargetSession()
    {
        var sink = new RecordingJournalSink();
        var workspace = new HostSessionWorkspace(eventJournalSink: sink);
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Approach);
        workspace.AddAircraft("aircraft-b", "CES5678", AtcStation.Tower);
        var beforeB = Summary(workspace, "aircraft-b");
        var baselineEventCount = sink.Events.Count;

        workspace.SendPilotMessageByAircraftKey(
            "aircraft-a", "CCA1234，报告高度3000英尺。");
        workspace.Refresh();
        workspace.Refresh();

        Assert.AreEqual(beforeB, Summary(workspace, "aircraft-b"));
        Assert.AreEqual(1, Summary(workspace, "aircraft-a").HistoryCount);
        Assert.IsTrue(sink.Events.Skip(baselineEventCount).All(item =>
            item.SessionId == Summary(workspace, "aircraft-a").SessionId));
    }

    [TestMethod]
    public void LanguageSwitch_DoesNotRewriteHistory_AndStatesStayIndependent()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Tower);
        workspace.AddAircraft("aircraft-b", "CES5678", AtcStation.Ground);
        workspace.SendPilotMessageByAircraftKey(
            "aircraft-a", "CCA1234，报告高度3000英尺。");
        var historyBefore = Summary(workspace, "aircraft-a").LastControllerResponse;
        Assert.IsNotNull(historyBefore);

        workspace.SetPhraseologyLanguage(AtcPhraseologyLanguage.English);
        workspace.AddAircraft("aircraft-c", "CSN3456", AtcStation.Approach);

        // Stored history text is not rewritten by the language switch.
        Assert.AreEqual(
            historyBefore, Summary(workspace, "aircraft-a").LastControllerResponse);
        Assert.AreEqual(1, Summary(workspace, "aircraft-a").HistoryCount);
        Assert.AreEqual(0, Summary(workspace, "aircraft-b").HistoryCount);
        Assert.AreEqual(
            AtcPhraseologyLanguage.English,
            Summary(workspace, "aircraft-c").PhraseologyLanguage);
        Assert.AreEqual(AtcStation.Tower, Summary(workspace, "aircraft-a").ActiveStation);
        Assert.AreEqual(AtcStation.Ground, Summary(workspace, "aircraft-b").ActiveStation);
        Assert.AreEqual(
            AtcStation.Approach, Summary(workspace, "aircraft-c").ActiveStation);

        var english = workspace.SendPilotMessageByAircraftKey(
            "aircraft-c", "CSN3456，报告高度3000英尺。");
        Assert.AreEqual(AtcPhraseologyLanguage.English, english.Response!.Language);
        Assert.AreEqual(
            historyBefore, Summary(workspace, "aircraft-a").LastControllerResponse);
    }

    [TestMethod]
    public void RemoveOneOfSameCallsignPair_RemainingSessionRoutesByCallsign()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Tower);
        workspace.AddAircraft("aircraft-b", "CCA1234", AtcStation.Ground);
        workspace.AddAircraft("aircraft-c", "CES5678", AtcStation.Ground);
        workspace.SendPilotMessageByAircraftKey(
            "aircraft-c", "CES5678，报告高度3000英尺。");

        Assert.IsTrue(workspace.RemoveAircraft("aircraft-a"));
        var result = workspace.SendPilotMessageByCallsign(
            "CCA1234，报告高度5000英尺。");

        Assert.IsTrue(result.IsProcessed);
        Assert.AreEqual("aircraft-b", result.AircraftKey);
        Assert.AreEqual(1, Summary(workspace, "aircraft-b").HistoryCount);
        Assert.AreEqual(1, Summary(workspace, "aircraft-c").HistoryCount);
        Assert.IsFalse(workspace.Sessions.Any(
            summary => summary.AircraftKey == "aircraft-a"));
    }

    [TestMethod]
    public void RecognizedFieldsDisplay_DoesNotChangeRoutingOrSessionState()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Tower);
        workspace.AddAircraft("aircraft-b", "CES5678", AtcStation.Tower);

        // Recognized callsign/fields disagree with the explicit key target;
        // display capture must not reroute or mutate the other session.
        var result = workspace.SendPilotMessageByAircraftKey(
            "aircraft-a",
            "CES5678，航向090，航向180，高度9000米，请求起飞");
        var summariesBefore = workspace.Sessions.ToArray();
        var display = workspace.LastRecognizedSummary;
        _ = HostSessionWorkspace.FormatRecognizedRequest(
            workspace.LastRecognizedRequest!);
        workspace.Refresh();

        Assert.AreEqual("aircraft-a", result.AircraftKey);
        StringAssert.Contains(display, "呼号 CES5678");
        StringAssert.Contains(display, "Heading");
        CollectionAssert.AreEqual(summariesBefore, workspace.Sessions.ToArray());
        Assert.AreEqual(0, Summary(workspace, "aircraft-b").HistoryCount);
    }

    [TestMethod]
    public void RecognizedFieldsCapture_OnAmbiguousSend_MutatesNoSession()
    {
        var workspace = new HostSessionWorkspace();
        workspace.AddAircraft("aircraft-a", "CCA1234", AtcStation.Tower);
        workspace.AddAircraft("aircraft-b", "CCA1234", AtcStation.Tower);

        var result = workspace.SendPilotMessageByCallsign(
            "国航1234，航向090，高度9000米，请求起飞");

        Assert.AreEqual(AtcPilotMessageRoutingStatus.AmbiguousCallsign, result.Status);
        Assert.IsNotNull(workspace.LastRecognizedRequest);
        Assert.AreEqual(90, workspace.LastRecognizedRequest!.ReportedHeadingDegrees);
        Assert.IsTrue(workspace.Sessions.All(summary => summary.HistoryCount == 0));
    }
}
