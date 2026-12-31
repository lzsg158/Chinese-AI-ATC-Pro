using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostOperationalClearanceRuntimeTests
{
    private sealed class InstructionSource(
        Func<HostClearanceInstructionContext, HostClearanceInstructionCandidate?> read)
        : IHostClearanceInstructionSource
    {
        public int Calls { get; private set; }
        public HostClearanceInstructionCandidate? GetCandidate(HostClearanceInstructionContext context)
        {
            Calls++;
            return read(context);
        }
    }

    private sealed class EvidenceSource(
        Func<OperationalClearanceProposal, OperationalClearanceContext,
            Task<OperationalClearanceEvidenceSnapshot?>> read) : IOperationalClearanceEvidenceProvider
    {
        public Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(
            OperationalClearanceProposal proposal, OperationalClearanceContext context,
            CancellationToken cancellationToken = default) => read(proposal, context);
    }

    private sealed class Authority(bool allow = true) : IAtcPhraseologyClearanceAuthority
    {
        public int Calls { get; private set; }
        public AtcPhraseologyApprovalRequest? Last { get; private set; }
        public AtcPhraseologyApprovalDecision? ConsumeApproval(AtcPhraseologyApprovalRequest request)
        {
            Calls++;
            Last = request;
            return allow ? new(request, Guid.NewGuid().ToString("N"),
                DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddSeconds(2)) : null;
        }
    }

    private static HostClearanceInstructionCandidate Candidate(HostClearanceInstructionContext context)
    {
        var scenario = context.Intent switch
        {
            AtcIntent.RequestPushback => AtcPhraseologyScenario.PushbackInstruction,
            AtcIntent.RequestTaxi => AtcPhraseologyScenario.TaxiInstruction,
            AtcIntent.RequestTakeoff => AtcPhraseologyScenario.TakeoffInstruction,
            AtcIntent.RequestLanding => AtcPhraseologyScenario.LandingInstruction,
            _ => AtcPhraseologyScenario.Unknown
        };
        return new(context, "ZSSS", new()
        {
            Scenario = scenario,
            GroundRouteId = context.Intent is AtcIntent.RequestPushback or AtcIntent.RequestTaxi
                ? "GND-TEST" : null,
            Stand = "A1",
            TaxiRoute = "A",
            HoldShortPoint = "A1",
            Runway = context.Intent == AtcIntent.RequestPushback ? null : "36",
            WindDirectionDegrees = 360,
            WindSpeedKnots = 5
        });
    }

    private static OperationalClearanceEvidenceSnapshot Evidence(
        OperationalClearanceProposal proposal, OperationalClearanceContext context) => new()
    {
        SessionId = context.SessionId,
        Callsign = context.Callsign,
        AirportId = context.AirportId,
        ObservedAtUtc = DateTimeOffset.UtcNow.AddMilliseconds(-100),
        ActiveStation = context.ActiveStation,
        CurrentFlightPhase = context.CurrentFlightPhase,
        ActiveRadioVerified = true,
        Runway = proposal.Runway,
        GroundRouteId = proposal.GroundRouteId,
        StandAreaStatus = GroundAreaSafetyStatus.Clear,
        GroundRouteStatus = GroundRouteValidationStatus.Validated,
        RunwayCrossingStatus = RunwayCrossingAuthorizationStatus.NotRequired,
        RunwayOccupancy = RunwayOccupancyStatus.Clear,
        WeatherStatus = WeatherOperationalStatus.WithinLimits,
        TrafficStatus = TrafficSeparationStatus.Satisfied,
        Provenance = TestClearanceEvidence.Trusted(DateTimeOffset.UtcNow.AddMilliseconds(-100))
    };

    private static HostOperationalClearanceRuntime Runtime(InstructionSource source, Authority authority) =>
        new(source, new EvidenceSource((proposal, context) =>
            Task.FromResult<OperationalClearanceEvidenceSnapshot?>(Evidence(proposal, context))), authority);

    private static AtcPilotMessageRoutingResult AdmitAndRequest(HostSessionWorkspace workspace,
        FlightPhase phase = FlightPhase.Taxi, AtcStation station = AtcStation.Tower,
        string text = "CCA1234，申请起飞。")
    {
        Assert.IsTrue(workspace.AddAircraftWithInitialState("user", "CCA1234", phase, station).IsRegistered);
        var result = workspace.SendPilotMessageByAircraftKey("user", text);
        Assert.IsTrue(result.IsProcessed);
        return result;
    }

    [TestMethod]
    public async Task DefaultWorkspaceNeverAuthorizesPilotRequest()
    {
        var workspace = new HostSessionWorkspace();
        var routed = AdmitAndRequest(workspace);
        var result = await workspace.GenerateCurrentClearancePhraseologyAsync(routed);
        Assert.AreEqual(HostClearanceAttemptStatus.RuntimeUnavailable, result.Status);
        Assert.IsNull(result.Phraseology);
        Assert.IsTrue(routed.Response!.RequiresOperationalValidation);
    }

    [TestMethod]
    [DataRow(FlightPhase.Parked, AtcStation.Ground, "CCA1234，申请推出。", AtcIntent.RequestPushback)]
    [DataRow(FlightPhase.Parked, AtcStation.Ground, "CCA1234，申请滑行。", AtcIntent.RequestTaxi)]
    [DataRow(FlightPhase.Taxi, AtcStation.Tower, "CCA1234，申请起飞。", AtcIntent.RequestTakeoff)]
    [DataRow(FlightPhase.Approach, AtcStation.Tower, "CCA1234，申请着陆。", AtcIntent.RequestLanding)]
    public async Task ActualRegisteredSessionConsumesIndependentApproval(
        FlightPhase phase, AtcStation station, string text, AtcIntent intent)
    {
        var source = new InstructionSource(Candidate);
        var authority = new Authority();
        var workspace = new HostSessionWorkspace(clearanceRuntime: Runtime(source, authority));
        var routed = AdmitAndRequest(workspace, phase, station, text);
        Assert.AreEqual(intent, routed.Response!.RecognizedIntent);
        var sessionId = workspace.GetSummary("user")!.SessionId;
        var result = await workspace.GenerateCurrentClearancePhraseologyAsync(routed);
        Assert.AreEqual(HostClearanceAttemptStatus.Generated, result.Status);
        Assert.IsTrue(result.Phraseology!.SafetyNote.IsClearanceAuthorized);
        Assert.IsNotNull(result.Phraseology.ClearanceExpiresAtUtc);
        Assert.AreEqual(sessionId, authority.Last!.SessionContext.SessionId);
        Assert.AreEqual(intent, authority.Last.Proposal.Intent);
        Assert.AreEqual(1, authority.Calls);
        Assert.AreEqual(1, source.Calls);
        Assert.IsTrue(workspace.GetSummary("user")!.HasPendingReadback);
        // Neither output nor replay goes through speech or a radio.
        var replay = await workspace.GenerateCurrentClearancePhraseologyAsync(routed);
        Assert.AreNotEqual(HostClearanceAttemptStatus.Generated, replay.Status);
        Assert.AreEqual(1, authority.Calls);
    }

    [TestMethod]
    public async Task AutomaticLandingUsesAuthorityWithoutFabricatingPilotMessage()
    {
        var source=new InstructionSource(Candidate);
        var authority=new Authority();
        var manager=new AtcSessionManager();
        var workspace=new HostSessionWorkspace(manager,clearanceRuntime:Runtime(source,authority));
        Assert.IsTrue(workspace.AddAircraftWithInitialState("user","CCA1234",FlightPhase.Approach,AtcStation.Tower).IsRegistered);
        var activation=workspace.ActivateFlightPlan("user",new FlightPlanActivationRequest
        {
            PreviewVersion=1,PilotConfirmed=true,Callsign="CCA1234",
            Plan=new SimBriefPlanResult { Status=SimBriefPlanStatus.Parsed,Callsign="CCA1234",
                OriginIcao="ZSPD",DestinationIcao="ZSSS",PlannedArrivalRunway="36" }
        });
        Assert.IsTrue(activation.IsAccepted);
        var plan=activation.ActivePlan!;
        var runway=new SimulatorFinalRunway("ZSSS","36",30,120,30.01,120);
        var dialogue=new HostDialogueWorkspace(workspace);
        var stale=await dialogue.TryAutomaticLandingAsync("user",plan,runway,()=>false);
        Assert.AreNotEqual(HostClearanceAttemptStatus.Generated,stale.Status);
        Assert.AreEqual(0,source.Calls);
        var result=await dialogue.TryAutomaticLandingAsync("user",plan,runway,()=>true);
        Assert.AreEqual(HostClearanceAttemptStatus.Generated,result.Status);
        Assert.AreEqual(1,authority.Calls);
        Assert.IsTrue(workspace.GetSummary("user")!.HasPendingReadback);
        Assert.IsTrue(manager.TryGetSession("user",out var session));
        Assert.IsFalse(session!.EventJournal.Any(e=>e.Type==AtcSessionEventType.PilotMessageReceived));
        var repeat=await dialogue.TryAutomaticLandingAsync("user",plan,runway,()=>true);
        Assert.AreNotEqual(HostClearanceAttemptStatus.Generated,repeat.Status);
        Assert.AreEqual(1,authority.Calls);
    }

    [TestMethod]
    public async Task CandidateContextCopyCannotBecomeCurrentInstruction()
    {
        var source = new InstructionSource(context => Candidate(context with { }));
        var authority = new Authority();
        var workspace = new HostSessionWorkspace(clearanceRuntime: Runtime(source, authority));
        var result = await workspace.GenerateCurrentClearancePhraseologyAsync(AdmitAndRequest(workspace));
        Assert.AreEqual(HostClearanceAttemptStatus.CandidateUnavailable, result.Status);
        Assert.AreEqual(0, authority.Calls);
    }

    [TestMethod]
    public async Task IndependentDenialDoesNotReturnAuthorizedText()
    {
        var authority = new Authority(false);
        var workspace = new HostSessionWorkspace(clearanceRuntime: Runtime(new(Candidate), authority));
        var result = await workspace.GenerateCurrentClearancePhraseologyAsync(AdmitAndRequest(workspace));
        Assert.AreEqual(HostClearanceAttemptStatus.Rejected, result.Status);
        Assert.IsNull(result.Phraseology);
        Assert.AreEqual(1, authority.Calls);
    }

    [TestMethod]
    public async Task ReplacedSessionDuringEvidenceLookupCannotConsumeApproval()
    {
        var authority = new Authority();
        var evidence = new TaskCompletionSource<OperationalClearanceEvidenceSnapshot?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        OperationalClearanceEvidenceSnapshot? observed = null;
        var runtime = new HostOperationalClearanceRuntime(new InstructionSource(Candidate),
            new EvidenceSource((proposal, context) =>
            {
                observed = Evidence(proposal, context);
                return evidence.Task;
            }), authority);
        var workspace = new HostSessionWorkspace(clearanceRuntime: runtime);
        var routed = AdmitAndRequest(workspace);
        var pending = workspace.GenerateCurrentClearancePhraseologyAsync(routed);
        Assert.IsNotNull(observed);
        Assert.IsTrue(workspace.RemoveAircraft("user"));
        Assert.IsTrue(workspace.AddAircraftWithInitialState("user", "CCA1234",
            FlightPhase.Taxi, AtcStation.Tower).IsRegistered);
        evidence.SetResult(observed);
        var result = await pending;
        Assert.AreEqual(HostClearanceAttemptStatus.SessionChanged, result.Status);
        Assert.IsNull(result.Phraseology);
        Assert.AreEqual(0, authority.Calls);
        Assert.AreEqual(0, workspace.GetSummary("user")!.HistoryCount);
    }

    [TestMethod]
    public async Task SameCallsignAtDifferentAircraftKeyCannotReuseRoutedResponse()
    {
        var source = new InstructionSource(Candidate);
        var authority = new Authority();
        var workspace = new HostSessionWorkspace(clearanceRuntime: Runtime(source, authority));
        var routed = AdmitAndRequest(workspace);
        Assert.IsTrue(workspace.AddAircraftWithInitialState("other", "CCA1234",
            FlightPhase.Taxi, AtcStation.Tower).IsRegistered);
        var result = await workspace.GenerateCurrentClearancePhraseologyAsync(
            routed with { AircraftKey = "other" });
        Assert.AreEqual(HostClearanceAttemptStatus.SessionChanged, result.Status);
        Assert.AreEqual(0, source.Calls);
    }
}
