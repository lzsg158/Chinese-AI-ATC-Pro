using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class DescentClearanceTests
{
    [DataTestMethod]
    [DataRow("CCA1234，下降至26000英尺", ReadbackStatus.Correct)]
    [DataRow("CCA1234，下降到26000英尺", ReadbackStatus.Correct)]
    [DataRow("CCA1234，下降至27000英尺", ReadbackStatus.Incorrect)]
    [DataRow("CCA1234，不能下降至26000英尺", ReadbackStatus.Incorrect)]
    [DataRow("CCA1234，保持高度26000英尺", ReadbackStatus.Incorrect)]
    [DataRow("CCA1234，下降至26000英尺，上升至26000英尺", ReadbackStatus.Incorrect)]
    [DataRow("CCA1234，下降至26000英尺，航向270度", ReadbackStatus.Incorrect)]
    [DataRow("CCA1234", ReadbackStatus.Incomplete)]
    public void ProtectedReadbackRequiresExactDescentDirectionAndAltitude(string message, ReadbackStatus expected)
    {
        var instruction = new ReadbackInstruction
        {
            Callsign = "CCA1234", ClearanceApprovalId = Guid.NewGuid().ToString("N"),
            ClearanceScenario = AtcPhraseologyScenario.CenterInstruction, AltitudeFeet = 26000
        };
        var result = new ReadbackVerifier().Verify(instruction, message);
        Assert.AreEqual(expected, result.Status, string.Join(",", result.Mismatches.Select(m => m.Field)));
    }

    [TestMethod]
    public void ControllerIntentCannotBeProvidedByPilotOrAi()
    {
        var parser = new AtcIntentParser();
        Assert.AreNotEqual(AtcIntent.ControllerDescent, parser.Parse("CCA1234，申请下降").Intent);
        var evaluation = AiIntentCandidateGate.Evaluate(
            new AtcRequest { Callsign = "CCA1234" },
            new AiIntentCandidate { Intent = AtcIntent.ControllerDescent, Confidence = 1 });
        Assert.AreEqual(AiIntentCandidateStatus.RejectedInvalidIntent, evaluation.Status);
    }

    private sealed class Provider(OperationalClearanceEvidenceSnapshot evidence) : IOperationalClearanceEvidenceProvider
    {
        public Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(OperationalClearanceProposal proposal,
            OperationalClearanceContext context, CancellationToken cancellationToken = default) =>
            Task.FromResult<OperationalClearanceEvidenceSnapshot?>(evidence);
    }

    [TestMethod]
    public async Task GateRequiresExactTargetAltitudeFloorFreshTrafficAndRadio()
    {
        var now = DateTimeOffset.UtcNow;
        var context = new OperationalClearanceContext(Guid.NewGuid().ToString("N"), "CCA1234", "CN-APT-0074",
            AtcStation.Center, FlightPhase.Cruise);
        var values = new DescentClearanceValues(1, "test-route", 3, 26000);
        var safety = new DescentSafetyEvidence(values, 33000, 25000);
        var proposal = new OperationalClearanceProposal
        {
            SessionId = context.SessionId, Callsign = context.Callsign, AirportId = context.AirportId,
            Intent = AtcIntent.ControllerDescent, RequestedByStation = context.ActiveStation,
            DescentClearance = values
        };
        var evidence = new OperationalClearanceEvidenceSnapshot
        {
            SessionId = context.SessionId, Callsign = context.Callsign, AirportId = context.AirportId,
            ActiveStation = context.ActiveStation, CurrentFlightPhase = context.CurrentFlightPhase,
            ObservedAtUtc = now, ActiveRadioVerified = true, DescentSafety = safety,
            TrafficStatus = TrafficSeparationStatus.Satisfied,
            Provenance = new[] { OperationalEvidenceField.ActiveRadio, OperationalEvidenceField.DescentClearance,
                    OperationalEvidenceField.TrafficStatus }.ToDictionary(f => f,
                _ => new OperationalEvidenceProvenance("test-only", now, OperationalEvidenceTrust.Trusted))
        };
        async Task<bool> Review(OperationalClearanceEvidenceSnapshot sample) =>
            (await new OperationalClearanceGate(new Provider(sample)).ValidateAsync(proposal, context, now))
                .CanPresentForControllerReview;
        Assert.IsTrue(await Review(evidence));
        Assert.IsFalse(await Review(evidence with { DescentSafety = null }));
        Assert.IsFalse(await Review(evidence with { DescentSafety = safety with { MinimumSafeAltitudeFeet = 27000 } }));
        Assert.IsFalse(await Review(evidence with { DescentSafety = safety with { CurrentAltitudeFeet = 25000 } }));
        Assert.IsFalse(await Review(evidence with { DescentSafety = safety with { Values = values with { PlanVersion = 2 } } }));
        Assert.IsFalse(await Review(evidence with { TrafficStatus = TrafficSeparationStatus.Conflict }));
        Assert.IsFalse(await Review(evidence with { TrafficStatus = TrafficSeparationStatus.Unknown }));
        Assert.IsFalse(await Review(evidence with { ActiveRadioVerified = false }));
        Assert.IsFalse(await Review(evidence with { ObservedAtUtc = now.AddSeconds(-10) }));
        Assert.IsFalse(await Review(evidence with { Provenance = new Dictionary<OperationalEvidenceField, OperationalEvidenceProvenance>() }));
    }
}
