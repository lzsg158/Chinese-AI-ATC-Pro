using System.Net;
using System.Net.Http;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostUnifiedFlightPlanWorkspaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 0, 0, 0, TimeSpan.Zero);
    private const string Key = "sim:user";
    private const string Ofp = "<OFP><fetch><status>Success</status></fetch><general><route>WXI DCT AND</route><initial_altitude>35000</initial_altitude></general><atc><callsign>CCA1234</callsign></atc><aircraft><icaocode>B738</icaocode></aircraft><origin><icao_code>ZBAA</icao_code></origin><destination><icao_code>ZSSS</icao_code></destination></OFP>";
    private static ManualFlightPlanInput Manual() => new("CCA1234", "CN-APT-0017", "CN-APT-0074", "WXI DCT AND", "35000");
    private static HostUnifiedFlightPlanWorkspace Workspace(HostSessionWorkspace sessions, SimBriefLatestPlanProvider? provider = null)
        => new(sessions, Path.Combine(AppContext.BaseDirectory, "data"), provider, () => Now);
    private static AtcSessionSummary Add(HostSessionWorkspace sessions, string key = Key, string callsign = "CCA1234")
    {
        Assert.IsTrue(sessions.AddAircraft(key, callsign, AtcStation.ClearanceDelivery).IsRegistered);
        return sessions.GetSummary(key)!;
    }
    private sealed class Handler : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string Xml { get; set; } = Ofp;
        public int Count { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Count++;
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Xml) });
        }
    }

    [TestMethod]
    public void ManualUnboundDraftThenExplicitlyActivateInSelectedSession()
    {
        var sessions = new HostSessionWorkspace();
        var entry = Workspace(sessions);
        Assert.AreEqual(270, entry.Airports.Count);
        Assert.IsTrue(entry.PreviewManual(Manual()).IsAccepted);
        var draft = entry.ManualDraft!;
        Assert.AreEqual(Now, draft.PreviewedAtUtc);
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Rejected, entry.Confirm(draft.Kind, draft.Revision, null, false).Status);
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.SavedUnbound, entry.Confirm(draft.Kind, draft.Revision, null, true).Status);
        Assert.AreEqual(0, sessions.Sessions.Count);
        Assert.AreSame(draft, entry.ManualDraft);
        var selected = Add(sessions);
        Assert.IsNull(sessions.GetActiveFlightPlan(Key));
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Activated,
            entry.Confirm(draft.Kind, draft.Revision, selected, true).Status);
        var active = sessions.GetActiveFlightPlan(Key)!;
        Assert.IsNotNull(active);
        Assert.AreEqual(SimBriefPlanSource.ManualInput, active.Plan.Source);
        Assert.AreEqual("CN-APT-0017", active.Plan.OriginAirportRecordId);
        Assert.IsNull(active.Plan.OriginIcao);
        Assert.IsFalse(active.NavigationIdentityValidated);
        Assert.IsNull(entry.ManualDraft);
        StringAssert.Contains(sessions.GetSummary(Key)!.ActiveFlightPlanLabel, "CN-APT-0017");
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Rejected, entry.Confirm(draft.Kind, draft.Revision, selected, true).Status);
        Assert.AreSame(active, sessions.GetActiveFlightPlan(Key));
    }

    [TestMethod]
    public void ManualPreviewAutoFillsOnlyObservedSelectedAirportAndPreservesExplicitDestinationHint()
    {
        var sessions = new HostSessionWorkspace();
        var process = Guid.NewGuid();
        var live = new HostLivePlanAirportIdentity();
        var entry = new HostUnifiedFlightPlanWorkspace(sessions, Path.Combine(AppContext.BaseDirectory, "data"),
            clock: () => Now, liveAirportIdentity: live);
        var origin = new Pc01RuntimeAirportIdentification.RuntimeIdentification("identified",
            new("CN-APT-0017", "test", [], ["test"], null, null, false),
            new("ZAAA", "test", "ZZ", 30, 110, 1, 1, 0, 0, "unknown"), null, null, "name", "fixture");
        live.ObserveCurrent(process, 1, 1, origin);
        var plan = entry.PreviewManual(Manual() with { DestinationIcao = "ZBBB" });
        Assert.IsTrue(plan.IsAccepted, plan.Message);
        Assert.AreEqual("ZAAA", plan.OriginIcao);
        Assert.AreEqual("ZBBB", plan.DestinationIcao);
        Assert.IsTrue(plan.Issues.Any(i => i.Code == "MANUAL_RUNTIME_LOOKUP_HINT"));
        Assert.AreEqual(0, sessions.Sessions.Count);
        var draft = entry.ManualDraft!;
        var target = Add(sessions);
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Activated,
            entry.Confirm(draft.Kind, draft.Revision, target, true).Status);
        var active = sessions.GetActiveFlightPlan(Key)!;
        Assert.AreSame(plan, active.Plan);
        Assert.IsFalse(active.NavigationIdentityValidated);
        Assert.IsNull(live.Get(target.SessionId, active)); // still requires full runtime query
        live.Invalidate();
        Assert.IsNull(entry.PreviewManual(Manual()).OriginIcao);
        Assert.AreSame(active, sessions.GetActiveFlightPlan(Key));
    }

    [TestMethod]
    public async Task SimBriefWithoutSessionThenExplicitConfirmAndFailurePreservesActive()
    {
        var sessions = new HostSessionWorkspace();
        using var handler = new Handler();
        using var client = new HttpClient(handler);
        var entry = Workspace(sessions, new SimBriefLatestPlanProvider(client));
        Assert.IsFalse((await entry.ReadSimBriefAsync("fixture", false)).IsAccepted);
        Assert.AreEqual(0, handler.Count);
        Assert.IsTrue((await entry.ReadSimBriefAsync("fixture", true)).IsAccepted);
        var draft = entry.SimBriefDraft!;
        Assert.AreEqual("fixture", draft.SimBriefUsername);
        Assert.AreEqual(Now, draft.PreviewedAtUtc);
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.SavedUnbound, entry.Confirm(draft.Kind, draft.Revision, null, true).Status);
        var target = Add(sessions);
        Assert.IsNull(sessions.GetActiveFlightPlan(Key));
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Rejected, entry.Confirm(draft.Kind, draft.Revision, target, false).Status);
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Activated, entry.Confirm(draft.Kind, draft.Revision, target, true).Status);
        var active = sessions.GetActiveFlightPlan(Key)!;
        Assert.IsNotNull(active);
        Assert.IsFalse(active.NavigationIdentityValidated);
        handler.Status = HttpStatusCode.BadGateway;
        Assert.IsFalse((await entry.ReadSimBriefAsync("fixture", true)).IsAccepted);
        Assert.IsNull(entry.SimBriefDraft);
        Assert.AreSame(active, sessions.GetActiveFlightPlan(Key));
        handler.Status = HttpStatusCode.OK;
        handler.Xml = Ofp.Replace("ZSSS", "");
        Assert.IsFalse((await entry.ReadSimBriefAsync("fixture", true)).IsAccepted);
        Assert.AreSame(active, sessions.GetActiveFlightPlan(Key));
    }

    [TestMethod]
    public void StaleTargetAndMismatchedCallsignDoNotActivateAnySession()
    {
        var sessions = new HostSessionWorkspace();
        var first = Add(sessions);
        var wrong = Add(sessions, "other", "CCA9999");
        var entry = Workspace(sessions);
        Assert.IsTrue(entry.PreviewManual(Manual()).IsAccepted);
        var draft = entry.ManualDraft!;
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Rejected, entry.Confirm(draft.Kind, draft.Revision, wrong, true).Status);
        Assert.IsTrue(sessions.RemoveAircraft(Key));
        var replacement = Add(sessions);
        Assert.AreNotEqual(first.SessionId, replacement.SessionId);
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Rejected, entry.Confirm(draft.Kind, draft.Revision, first, true).Status);
        Assert.IsNull(sessions.GetActiveFlightPlan(Key));
        Assert.IsNull(sessions.GetActiveFlightPlan("other"));
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Activated, entry.Confirm(draft.Kind, draft.Revision, replacement, true).Status);
    }

    [TestMethod]
    public void EditedOrRejectedManualDraftCannotReplaceCurrentAndNewCoordinatorCanUpdate()
    {
        var sessions = new HostSessionWorkspace();
        var target = Add(sessions);
        var entry = Workspace(sessions);
        Assert.IsTrue(entry.PreviewManual(Manual()).IsAccepted);
        var first = entry.ManualDraft!;
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Activated, entry.Confirm(first.Kind, first.Revision, target, true).Status);
        var active = sessions.GetActiveFlightPlan(Key)!;
        // A newly opened coordinator must not restart its version at one.
        var reopened = Workspace(sessions);
        Assert.IsTrue(reopened.PreviewManual(Manual() with { CruiseAltitudeFeet = "36000" }).IsAccepted);
        var draft = reopened.ManualDraft!;
        Assert.IsFalse(reopened.PreviewManual(Manual() with { CruiseAltitudeFeet = "bad" }).IsAccepted);
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Rejected, reopened.Confirm(draft.Kind, draft.Revision, target, true).Status);
        Assert.AreSame(active, sessions.GetActiveFlightPlan(Key));
        Assert.IsTrue(reopened.PreviewManual(Manual() with { CruiseAltitudeFeet = "36000" }).IsAccepted);
        var newer = reopened.ManualDraft!;
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Activated, reopened.Confirm(newer.Kind, newer.Revision, target, true).Status);
        Assert.IsTrue(sessions.GetActiveFlightPlan(Key)!.PreviewVersion > active.PreviewVersion);
        Assert.AreEqual(36000, sessions.GetActiveFlightPlan(Key)!.Plan.CruiseAltitudeFeet);
    }

    [TestMethod]
    public async Task BothTabsAreIndependentAndCancelledReadCannotReplaceManualOrActive()
    {
        var sessions = new HostSessionWorkspace();
        var target = Add(sessions);
        using var handler = new Handler();
        using var client = new HttpClient(handler);
        var entry = Workspace(sessions, new SimBriefLatestPlanProvider(client));
        Assert.IsTrue(entry.PreviewManual(Manual()).IsAccepted);
        var draft = entry.ManualDraft!;
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.IsFalse((await entry.ReadSimBriefAsync("fixture", true, cancelled.Token)).IsAccepted);
        Assert.AreSame(draft, entry.ManualDraft);
        Assert.IsNull(entry.SimBriefDraft);
        Assert.AreEqual(0, handler.Count);
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Activated, entry.Confirm(draft.Kind, draft.Revision, target, true).Status);
        var active = sessions.GetActiveFlightPlan(Key);
        Assert.IsTrue((await entry.ReadSimBriefAsync("fixture", true)).IsAccepted);
        var sim = entry.SimBriefDraft!;
        entry.Invalidate(HostUnifiedPlanKind.SimBrief);
        Assert.AreEqual(HostUnifiedPlanConfirmationStatus.Rejected, entry.Confirm(sim.Kind, sim.Revision, target, true).Status);
        Assert.AreSame(active, sessions.GetActiveFlightPlan(Key));
    }
}
