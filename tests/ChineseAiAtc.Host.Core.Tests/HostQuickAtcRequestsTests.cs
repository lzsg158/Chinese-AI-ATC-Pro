using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostQuickAtcRequestsTests
{
    [DataTestMethod]
    [DataRow(AtcIntent.CheckIn)]
    [DataRow(AtcIntent.RequestDepartureClearance)]
    [DataRow(AtcIntent.RequestPushback)]
    [DataRow(AtcIntent.RequestTaxi)]
    [DataRow(AtcIntent.ReadyForDeparture)]
    [DataRow(AtcIntent.RequestTakeoff)]
    [DataRow(AtcIntent.RequestLanding)]
    [DataRow(AtcIntent.GoAround)]
    public void ButtonPhraseParsesAsExactlyOneExistingPilotIntent(AtcIntent expected)
    {
        var message = HostQuickAtcRequests.Message(expected);
        Assert.IsNotNull(message);
        var request = new AtcIntentParser().Parse(message, new AircraftSnapshot { Callsign = "N7378B" });
        Assert.AreEqual(expected, request.Intent);
        Assert.AreEqual("N7378B", request.Callsign);
        Assert.IsFalse(request.UntrustedFields.Contains(AtcParsedField.Intent));
    }

    [TestMethod]
    public async Task ClickPhraseRoutesOnlyToOwnshipAndCannotInventClearance()
    {
        var sessions = new HostSessionWorkspace();
        const string ownship = BridgeUserAircraftSessionTracker.AircraftKey;
        sessions.AddAircraft(ownship, "N7378B", AtcStation.ClearanceDelivery);
        sessions.AddAircraft("other", "CCA1234", AtcStation.ClearanceDelivery);
        var dialogue = new HostDialogueWorkspace(sessions);
        var result = await dialogue.SendAsync(ownship,
            HostQuickAtcRequests.Message(AtcIntent.RequestDepartureClearance)!, byCallsign: false);
        Assert.IsTrue(result.Routing.IsProcessed);
        Assert.AreEqual(ownship, result.Routing.AircraftKey);
        Assert.AreEqual(AtcIntent.RequestDepartureClearance, result.Routing.Response!.RecognizedIntent);
        Assert.AreNotEqual(HostClearanceAttemptStatus.Generated, result.Clearance.Status);
        Assert.AreEqual(0, sessions.GetSummary("other")!.HistoryCount);
    }

    [TestMethod]
    public void UnsupportedIntentDoesNotSend()
    {
        Assert.IsNull(HostQuickAtcRequests.Message(AtcIntent.Unknown));
        Assert.IsNull(HostQuickAtcRequests.Message(AtcIntent.ReportAltitude));
    }

    [TestMethod]
    public void RegistrationMatchesOnlyItsOwnLiveAircraft()
    {
        Assert.IsTrue(BridgeTelemetryIdentity.CallsignsMatch("N7378B", "n7378b"));
        Assert.IsTrue(BridgeTelemetryIdentity.CallsignsMatch("CCA1234", "CCA1234"));
        Assert.IsFalse(BridgeTelemetryIdentity.CallsignsMatch("N7378B", "N7378C"));
        Assert.IsFalse(BridgeTelemetryIdentity.CallsignsMatch("N7378B", "CCA1234"));
        Assert.IsFalse(BridgeTelemetryIdentity.CallsignsMatch(null, null));
        Assert.IsFalse(BridgeTelemetryIdentity.CallsignsMatch("UNKNOWN", "UNKNOWN"));
        Assert.IsFalse(BridgeTelemetryIdentity.CallsignsMatch("未知呼号", "未知呼号"));
    }
}
