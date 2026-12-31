using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class DepartureClearanceTests
{
    [DataTestMethod]
    [DataRow("虹桥放行，N7378B，申请放行")]
    [DataRow("N7378B，申请IFR放行")]
    [DataRow("N7378B, request IFR clearance")]
    public void RecognizeDepartureRequestWithoutGrant(string message)
    {
        var request = new AtcIntentParser().Parse(message);
        Assert.AreEqual("N7378B", request.Callsign);
        Assert.AreEqual(AtcIntent.RequestDepartureClearance, request.Intent);
        var response = new AtcResponseEngine().Generate(request);
        Assert.IsTrue(response.RequiresOperationalValidation);
        StringAssert.Contains(response.Text, "收到仪表飞行放行申请");
    }

    [DataTestMethod]
    [DataRow("N7378B，申请放行，申请推出")]
    [DataRow("N7378B，不申请放行")]
    public void ConflictingOrNegatedRequestCannotBeGranted(string message)
    {
        var request = new AtcIntentParser().Parse(message);
        Assert.AreEqual(AtcIntent.Unknown, request.Intent);
        CollectionAssert.Contains(request.UntrustedFields.ToArray(), AtcParsedField.Intent);
    }

    private static ReadbackInstruction Instruction() => new()
    {
        Callsign = "N7378B", ClearanceApprovalId = Guid.NewGuid().ToString("N"),
        ClearanceScenario = AtcPhraseologyScenario.ClearanceInstruction,
        Destination = "ZSSS", DepartureRoute = "TESTA AB123 TESTB",
        AltitudeFeet = 3000, Squawk = "0123"
    };

    [TestMethod]
    public void ExactReadbackIncludesAllFourProtectedFieldsAndRegistration()
    {
        var result = new ReadbackVerifier().Verify(Instruction(),
            "N7378B，放行许可，目的地ZSSS，经由TESTA AB123 TESTB，初始高度3000英尺，应答机0123。");
        Assert.AreEqual(ReadbackStatus.Correct, result.Status,
            string.Join(",", result.Mismatches.Select(m => m.Field)));
    }

    [DataTestMethod]
    [DataRow("N7378B，放行，目的地ZSSS，经由TESTA AB123 TESTB，初始高度3000英尺，应答机1234", ReadbackField.Squawk)]
    [DataRow("N7378B，放行，目的地ZSSS，经由TESTA AB124 TESTB，初始高度3000英尺，应答机0123", ReadbackField.DepartureRoute)]
    [DataRow("N7378B，放行，目的地ZBAA，经由TESTA AB123 TESTB，初始高度3000英尺，应答机0123", ReadbackField.Destination)]
    [DataRow("N7378B，放行，目的地ZSSS，经由TESTA AB123 TESTB，初始高度4000英尺，应答机0123", ReadbackField.Altitude)]
    [DataRow("N7378B，放行，目的地ZSSS，经由TESTA AB123 TESTB，初始高度3000英尺，应答机0123，应答机1234", ReadbackField.Squawk)]
    [DataRow("N7378B，放行，目的地ZSSS，经由TESTA AB123 TESTB，不是初始高度3000英尺，应答机0123", ReadbackField.ClearanceType)]
    public void WrongReadbackDoesNotPass(string message, ReadbackField expected)
    {
        var instruction = Instruction();
        var result = new ReadbackVerifier().Verify(instruction, message);
        Assert.AreEqual(ReadbackStatus.Incorrect, result.Status);
        Assert.IsTrue(result.Mismatches.Any(m => m.Field == expected));
    }

    [TestMethod]
    public void MissingReadbackIsNotTreatedAsSuccess()
    {
        var result = new ReadbackVerifier().Verify(Instruction(), "N7378B，放行");
        Assert.AreEqual(ReadbackStatus.Incomplete, result.Status);
        Assert.AreEqual(4, result.Mismatches.Count);
    }

    private sealed class Provider(OperationalClearanceEvidenceSnapshot evidence) : IOperationalClearanceEvidenceProvider
    {
        public Task<OperationalClearanceEvidenceSnapshot?> GetEvidenceAsync(
            OperationalClearanceProposal proposal, OperationalClearanceContext context,
            CancellationToken cancellationToken = default) => Task.FromResult<OperationalClearanceEvidenceSnapshot?>(evidence);
    }

    [TestMethod]
    public async Task DepartureEvidenceMustBeTrustedFreshExactAndBoundToPlan()
    {
        var now = DateTimeOffset.UtcNow;
        var context = new OperationalClearanceContext(Guid.NewGuid().ToString("N"), "N7378B",
            "TEST-AIRPORT", AtcStation.ClearanceDelivery, FlightPhase.Parked);
        var values = new DepartureClearanceValues(1, "ZSSS", "TESTA AB123 TESTB", 3000, "0123");
        var proposal = new OperationalClearanceProposal
        {
            SessionId = context.SessionId, Callsign = context.Callsign, AirportId = context.AirportId,
            Intent = AtcIntent.RequestDepartureClearance, RequestedByStation = context.ActiveStation,
            DepartureClearance = values
        };
        var provenance = new Dictionary<OperationalEvidenceField, OperationalEvidenceProvenance>
        {
            [OperationalEvidenceField.ActiveRadio] = new("test-radio", now, OperationalEvidenceTrust.Trusted),
            [OperationalEvidenceField.DepartureClearance] = new("test-controller", now, OperationalEvidenceTrust.Trusted)
        };
        var evidence = new OperationalClearanceEvidenceSnapshot
        {
            SessionId = context.SessionId, Callsign = context.Callsign, AirportId = context.AirportId,
            ActiveStation = context.ActiveStation, CurrentFlightPhase = context.CurrentFlightPhase,
            ObservedAtUtc = now, ActiveRadioVerified = true, DepartureClearance = values, Provenance = provenance
        };
        async Task<bool> Review(OperationalClearanceEvidenceSnapshot sample) =>
            (await new OperationalClearanceGate(new Provider(sample)).ValidateAsync(proposal, context, now)).CanPresentForControllerReview;
        Assert.IsTrue(await Review(evidence));
        Assert.IsFalse(await Review(evidence with { DepartureClearance = values with { PlanVersion = 2 } }));
        Assert.IsFalse(await Review(evidence with { DepartureClearance = values with { Squawk = "0124" } }));
        Assert.IsFalse(await Review(evidence with { DepartureClearance = null }));
        Assert.IsFalse(await Review(evidence with { ActiveRadioVerified = false }));
        Assert.IsFalse(await Review(evidence with { Provenance = new Dictionary<OperationalEvidenceField, OperationalEvidenceProvenance>() }));
        Assert.IsFalse(await Review(evidence with { ObservedAtUtc = now.AddMinutes(-1) }));
    }
}
