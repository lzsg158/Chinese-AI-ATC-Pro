using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

/// <summary>
/// V01 offline hardening: timeout/failure degradation, parameter validation,
/// conflict marking without write-back, and complete audit events.
/// </summary>
[TestClass]
public sealed class AiIntentCandidateOfflineHardeningTests
{
    private sealed class FakeProvider(
        Func<CancellationToken, Task<AiIntentCandidate?>> behavior)
        : IAiIntentCandidateProvider
    {
        public string ProviderId => "hardening-test-provider";
        public int CallCount { get; private set; }

        public Task<AiIntentCandidate?> TryGetCandidateAsync(
            AiIntentCandidateContext context,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            return behavior(cancellationToken);
        }
    }

    private static AtcSession NewSession() =>
        new(new AircraftSnapshot { Callsign = "CCA1234" });

    private static AiIntentCandidate Candidate(
        AtcIntent intent = AtcIntent.RequestTaxi,
        string? runway = null,
        string? route = null,
        int? altitude = null,
        int? heading = null) => new()
    {
        Intent = intent,
        Runway = runway,
        Route = route,
        AltitudeFeet = altitude,
        HeadingDegrees = heading,
        Confidence = 0.95
    };

    [TestMethod]
    public void Gate_RejectsMalformedRunwayRouteAndCallsign()
    {
        var request = new AtcRequest { Callsign = "CCA1234" };
        foreach (var candidate in new[]
        {
            Candidate(runway: "ABC"),
            Candidate(runway: "99L"),
            Candidate(runway: "36X"),
            Candidate(route: "A1;DROP"),
            Candidate() with { Callsign = "CCA@1234" }
        })
        {
            var evaluation = AiIntentCandidateGate.Evaluate(
                request, candidate, "test");
            Assert.AreEqual(
                AiIntentCandidateStatus.RejectedInvalidValue, evaluation.Status);
        }

        var valid = AiIntentCandidateGate.Evaluate(
            request, Candidate(runway: "36L", route: "A1/B2"), "test");
        Assert.AreEqual(AiIntentCandidateStatus.Accepted, valid.Status);
    }

    [TestMethod]
    public void Gate_ConflictMarksFieldsUntrusted_WithoutWriteBack()
    {
        var request = new AtcRequest
        {
            Callsign = "CCA1234",
            ReportedAltitudeFeet = 3000,
            ReportedHeadingDegrees = 90,
            ReportedRunway = "36L"
        };
        var evaluation = AiIntentCandidateGate.Evaluate(
            request,
            Candidate(altitude: 5000, heading: 180, runway: "18R"),
            "test");

        Assert.AreEqual(
            AiIntentCandidateStatus.RejectedConflictingField, evaluation.Status);
        CollectionAssert.AreEquivalent(
            new[]
            {
                AtcParsedField.Altitude,
                AtcParsedField.Heading,
                AtcParsedField.Runway
            },
            evaluation.ConflictingFields.ToArray());

        var applied = AiIntentCandidateGate.Apply(request, evaluation);
        Assert.AreSame(request, applied);
        Assert.AreEqual(3000, applied.ReportedAltitudeFeet);
        Assert.AreEqual(AtcIntent.Unknown, applied.Intent);
    }

    [TestMethod]
    public async Task Session_ProviderIgnoringCancellation_TimesOutAndDegrades()
    {
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);
        var provider = new FakeProvider(async _ =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10));
            return Candidate();
        });

        var result = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，我这边想把飞机挪一下。", provider,
            TimeSpan.FromMilliseconds(100));

        Assert.AreEqual(
            AiIntentCandidateStatus.ProviderTimedOut, result.Evaluation.Status);
        Assert.AreEqual(AtcIntent.Unknown, result.EffectiveRequest.Intent);
        Assert.IsTrue(session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.AiIntentCandidateEvaluated
            && item.AiIntentCandidateEvaluation!.Status
                == AiIntentCandidateStatus.ProviderTimedOut));

        // Deterministic path still works immediately after degradation.
        var next = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，申请滑行。", provider, TimeSpan.FromMilliseconds(100));
        Assert.AreEqual(
            AiIntentCandidateStatus.NotNeeded, next.Evaluation.Status);
        Assert.AreEqual(1, provider.CallCount);
    }

    [TestMethod]
    public async Task Session_ProviderFailure_DegradesWithAuditEvent()
    {
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);
        var provider = new FakeProvider(
            _ => throw new InvalidOperationException("offline"));

        var result = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，我这边想把飞机挪一下。", provider);

        Assert.AreEqual(
            AiIntentCandidateStatus.ProviderFailed, result.Evaluation.Status);
        Assert.AreEqual(AtcIntent.Unknown, result.EffectiveRequest.Intent);
        Assert.IsTrue(session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.AiIntentCandidateEvaluated
            && item.AiIntentCandidateEvaluation!.Status
                == AiIntentCandidateStatus.ProviderFailed));
    }

    [TestMethod]
    public async Task Session_AuditEvent_RecordedForNotNeededAndUntrusted()
    {
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);
        var provider = new FakeProvider(
            _ => Task.FromResult<AiIntentCandidate?>(Candidate()));

        var known = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，申请滑行。", provider);
        Assert.AreEqual(AiIntentCandidateStatus.NotNeeded, known.Evaluation.Status);
        Assert.AreEqual(0, provider.CallCount);

        var untrusted = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，航向090，航向180", provider);
        Assert.AreEqual(
            AiIntentCandidateStatus.RejectedUntrustedInput,
            untrusted.Evaluation.Status);
        Assert.AreEqual(0, provider.CallCount);

        var auditStatuses = session.EventJournal
            .Where(item => item.Type == AtcSessionEventType.AiIntentCandidateEvaluated)
            .Select(item => item.AiIntentCandidateEvaluation!.Status)
            .ToArray();
        CollectionAssert.AreEqual(
            new[]
            {
                AiIntentCandidateStatus.NotNeeded,
                AiIntentCandidateStatus.RejectedUntrustedInput
            },
            auditStatuses);
    }

    [TestMethod]
    public async Task Session_AcceptedCandidate_ParametersNeverWrittenBack()
    {
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);
        var provider = new FakeProvider(_ => Task.FromResult<AiIntentCandidate?>(
            Candidate(runway: "36L", altitude: 9000, heading: 270)));

        var result = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，我这边想把飞机挪一下。", provider);

        Assert.AreEqual(AiIntentCandidateStatus.Accepted, result.Evaluation.Status);
        Assert.AreEqual(AtcIntent.RequestTaxi, result.EffectiveRequest.Intent);
        Assert.IsNull(result.EffectiveRequest.ReportedRunway);
        Assert.IsNull(result.EffectiveRequest.ReportedAltitudeFeet);
        Assert.IsNull(result.EffectiveRequest.ReportedHeadingDegrees);
    }
}
