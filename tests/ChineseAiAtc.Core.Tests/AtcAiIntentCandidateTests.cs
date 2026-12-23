using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcAiIntentCandidateTests
{
    [TestMethod]
    public void Evaluate_AcceptsIntentButNeverAppliesCandidateFields()
    {
        var request = new AtcRequest
        {
            RawText = "国航1234，今天天气不错。",
            Callsign = "CCA1234",
            Intent = AtcIntent.Unknown,
            Confidence = 0.10
        };
        var candidate = new AiIntentCandidate
        {
            Callsign = "国航1234",
            Intent = AtcIntent.CheckIn,
            AltitudeFeet = 5000,
            SpeedKnots = 210,
            HeadingDegrees = 180,
            Runway = "36L",
            Route = "A1 B2",
            Confidence = 0.90
        };

        var evaluation = AiIntentCandidateGate.Evaluate(request, candidate, "test-provider");
        var applied = AiIntentCandidateGate.Apply(request, evaluation);

        Assert.AreEqual(AiIntentCandidateStatus.Accepted, evaluation.Status);
        Assert.AreEqual(AtcIntent.CheckIn, evaluation.EffectiveIntent);
        Assert.AreEqual(AtcIntent.CheckIn, applied.Intent);
        Assert.AreEqual(0.90, applied.Confidence);
        Assert.IsNull(applied.ReportedAltitudeFeet);
        Assert.IsNull(applied.ReportedSpeedKnots);
        Assert.IsNull(applied.ReportedHeadingDegrees);
        Assert.IsNull(applied.ReportedRunway);
        Assert.IsNull(applied.ReportedRoute);
    }

    [TestMethod]
    public void Evaluate_DoesNotNeedAiForKnownIntent()
    {
        var request = new AtcRequest
        {
            Callsign = "CCA1234",
            Intent = AtcIntent.RequestTaxi
        };

        var evaluation = AiIntentCandidateGate.Evaluate(request, null, "test-provider");

        Assert.AreEqual(AiIntentCandidateStatus.NotNeeded, evaluation.Status);
        Assert.AreEqual(AtcIntent.RequestTaxi, evaluation.EffectiveIntent);
        Assert.AreSame(request, AiIntentCandidateGate.Apply(request, evaluation));
    }

    [TestMethod]
    public void Evaluate_RejectsInvalidIntent()
    {
        var request = new AtcRequest { Callsign = "CCA1234", Intent = AtcIntent.Unknown };
        var candidate = new AiIntentCandidate
        {
            Intent = (AtcIntent)999,
            Confidence = 0.95
        };

        var evaluation = AiIntentCandidateGate.Evaluate(request, candidate, "test-provider");

        Assert.AreEqual(AiIntentCandidateStatus.RejectedInvalidIntent, evaluation.Status);
        Assert.AreEqual(AtcIntent.Unknown, evaluation.EffectiveIntent);
        Assert.AreEqual(AtcIntent.Unknown, evaluation.ProposedIntent);
    }

    [DataTestMethod]
    [DataRow(0.79)]
    [DataRow(0.0)]
    public void Evaluate_RejectsLowConfidence(double confidence)
    {
        var request = new AtcRequest { Callsign = "CCA1234", Intent = AtcIntent.Unknown };
        var candidate = new AiIntentCandidate
        {
            Intent = AtcIntent.CheckIn,
            Confidence = confidence
        };

        var evaluation = AiIntentCandidateGate.Evaluate(request, candidate, "test-provider");

        Assert.AreEqual(AiIntentCandidateStatus.RejectedLowConfidence, evaluation.Status);
        Assert.AreEqual(AtcIntent.Unknown, evaluation.EffectiveIntent);
    }

    [TestMethod]
    public void Evaluate_RejectsInvalidValues()
    {
        var request = new AtcRequest { Callsign = "CCA1234", Intent = AtcIntent.Unknown };
        var candidate = new AiIntentCandidate
        {
            Intent = AtcIntent.RequestPushback,
            Runway = new string('A', 17),
            Confidence = 0.95
        };

        var evaluation = AiIntentCandidateGate.Evaluate(request, candidate, "test-provider");

        Assert.AreEqual(AiIntentCandidateStatus.RejectedInvalidValue, evaluation.Status);
    }

    [TestMethod]
    public void Evaluate_RejectsConflictingDeterministicField()
    {
        var request = new AtcRequest
        {
            Callsign = "CCA1234",
            Intent = AtcIntent.Unknown,
            ReportedAltitudeFeet = 3000
        };
        var candidate = new AiIntentCandidate
        {
            Intent = AtcIntent.CheckIn,
            AltitudeFeet = 4000,
            Confidence = 0.95
        };

        var evaluation = AiIntentCandidateGate.Evaluate(request, candidate, "test-provider");

        Assert.AreEqual(AiIntentCandidateStatus.RejectedConflictingField, evaluation.Status);
    }

    [TestMethod]
    public void Evaluate_RejectsReportWithoutDeterministicValue()
    {
        var request = new AtcRequest { Callsign = "CCA1234", Intent = AtcIntent.Unknown };
        var candidate = new AiIntentCandidate
        {
            Intent = AtcIntent.ReportAltitude,
            AltitudeFeet = 3000,
            Confidence = 0.95
        };

        var evaluation = AiIntentCandidateGate.Evaluate(request, candidate, "test-provider");

        Assert.AreEqual(AiIntentCandidateStatus.RejectedMissingReportedValue, evaluation.Status);
    }

    [TestMethod]
    public void Evaluate_RejectsMismatchedCallsign()
    {
        var request = new AtcRequest { Callsign = "CCA1234", Intent = AtcIntent.Unknown };
        var candidate = new AiIntentCandidate
        {
            Callsign = "CES1234",
            Intent = AtcIntent.CheckIn,
            Confidence = 0.95
        };

        var evaluation = AiIntentCandidateGate.Evaluate(request, candidate, "test-provider");

        Assert.AreEqual(AiIntentCandidateStatus.RejectedCallsignMismatch, evaluation.Status);
    }

    [TestMethod]
    public void Evaluate_RejectsWhenDeterministicInputIsUntrusted()
    {
        var request = new AtcRequest
        {
            Callsign = "CCA1234",
            Intent = AtcIntent.Unknown,
            UntrustedFields = new[] { AtcParsedField.Runway }
        };
        var candidate = new AiIntentCandidate
        {
            Intent = AtcIntent.CheckIn,
            Confidence = 0.95
        };

        var evaluation = AiIntentCandidateGate.Evaluate(request, candidate, "test-provider");

        Assert.AreEqual(AiIntentCandidateStatus.RejectedUntrustedInput, evaluation.Status);
        Assert.IsFalse(evaluation.Status == AiIntentCandidateStatus.Accepted);
    }

    [TestMethod]
    public async Task Session_ConsultsProviderAndRecordsAcceptedCandidate()
    {
        var provider = new FakeProvider(new AiIntentCandidate
        {
            Callsign = "国航1234",
            Intent = AtcIntent.CheckIn,
            AltitudeFeet = 5000,
            Confidence = 0.95
        });
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);

        var result = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，今天天气不错。",
            provider);

        Assert.AreEqual(1, provider.CallCount);
        Assert.AreEqual(AiIntentCandidateStatus.Accepted, result.Evaluation.Status);
        Assert.AreEqual(AtcIntent.CheckIn, result.EffectiveRequest.Intent);
        Assert.AreEqual(AtcIntent.CheckIn, result.Response.RecognizedIntent);
        Assert.IsNull(result.EffectiveRequest.ReportedAltitudeFeet);
        Assert.AreEqual(AtcStation.Ground, provider.LastContext?.ActiveStation);

        var aiEvent = session.EventJournal.Single(item =>
            item.Type == AtcSessionEventType.AiIntentCandidateEvaluated);
        Assert.AreEqual(AiIntentCandidateStatus.Accepted, aiEvent.AiIntentCandidateEvaluation?.Status);
        Assert.AreEqual(AtcIntent.CheckIn, aiEvent.AiIntentCandidateEvaluation?.EffectiveIntent);
        Assert.AreEqual(result.Response.Text, session.History[^1].Text);
    }

    [TestMethod]
    public async Task Session_DoesNotConsultProviderForKnownIntent()
    {
        var provider = new FakeProvider(new AiIntentCandidate
        {
            Intent = AtcIntent.CheckIn,
            Confidence = 0.95
        });
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);

        var result = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，地面，申请滑行。",
            provider);

        Assert.AreEqual(0, provider.CallCount);
        Assert.AreEqual(AiIntentCandidateStatus.NotNeeded, result.Evaluation.Status);
        Assert.AreEqual(AtcIntent.RequestTaxi, result.Response.RecognizedIntent);
        // V01: audit event is recorded even when AI was not consulted.
        Assert.IsTrue(session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.AiIntentCandidateEvaluated
            && item.AiIntentCandidateEvaluation!.Status
                == AiIntentCandidateStatus.NotNeeded));
    }

    [TestMethod]
    public async Task Session_DoesNotConsultProviderWhenDeterministicFieldsAreUntrusted()
    {
        var provider = new FakeProvider(new AiIntentCandidate
        {
            Intent = AtcIntent.CheckIn,
            Confidence = 0.95
        });
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);

        var result = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，跑道36号，跑道18号，今天天气不错。",
            provider);

        Assert.AreEqual(0, provider.CallCount);
        Assert.AreEqual(AiIntentCandidateStatus.RejectedUntrustedInput, result.Evaluation.Status);
        Assert.AreEqual(AtcIntent.Unknown, result.Response.RecognizedIntent);
        Assert.IsTrue(session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.AiIntentCandidateEvaluated
            && item.AiIntentCandidateEvaluation!.Status
                == AiIntentCandidateStatus.RejectedUntrustedInput));
    }

    [TestMethod]
    public async Task Session_FallsBackWhenProviderFails()
    {
        var provider = new FakeProvider((_, _) =>
            Task.FromException<AiIntentCandidate?>(new InvalidOperationException("provider down")));
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);

        var result = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，今天天气不错。",
            provider);

        Assert.AreEqual(AiIntentCandidateStatus.ProviderFailed, result.Evaluation.Status);
        Assert.AreEqual(AtcIntent.Unknown, result.Response.RecognizedIntent);
        var aiEvent = session.EventJournal.Single(item =>
            item.Type == AtcSessionEventType.AiIntentCandidateEvaluated);
        Assert.AreEqual(AiIntentCandidateStatus.ProviderFailed, aiEvent.AiIntentCandidateEvaluation?.Status);
    }

    [TestMethod]
    public async Task Session_FallsBackWhenProviderTimesOut()
    {
        var provider = new FakeProvider(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return null;
        });
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);

        var result = await session.ProcessPilotMessageWithAiCandidateAsync(
            "CCA1234，今天天气不错。",
            provider,
            TimeSpan.FromMilliseconds(100));

        Assert.AreEqual(AiIntentCandidateStatus.ProviderTimedOut, result.Evaluation.Status);
        Assert.AreEqual(AtcIntent.Unknown, result.Response.RecognizedIntent);
    }

    [TestMethod]
    public async Task Session_PropagatesCallerCancellation()
    {
        var provider = new FakeProvider(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return null;
        });
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsExceptionAsync<TaskCanceledException>(() =>
            session.ProcessPilotMessageWithAiCandidateAsync(
                "CCA1234，今天天气不错。",
                provider,
                TimeSpan.FromSeconds(5),
                cancellation.Token));
    }

    [TestMethod]
    public async Task EventJournal_RoundTripsAcceptedCandidateEvaluation()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "chinese-ai-atc-ai-candidate-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var store = new AtcSessionEventJournalFileStore(directory);
            var session = new AtcSession(
                new AircraftSnapshot { Callsign = "CCA1234" },
                eventJournalSink: store);
            session.SetActiveStation(AtcStation.Ground);
            var provider = new FakeProvider(new AiIntentCandidate
            {
                Intent = AtcIntent.CheckIn,
                Confidence = 0.95
            });

            await session.ProcessPilotMessageWithAiCandidateAsync(
                "CCA1234，今天天气不错。",
                provider);

            Assert.AreEqual(AtcSessionEventJournalPersistenceStatus.Healthy,
                session.EventJournalPersistenceStatus);
            var restored = new AtcSessionEventJournalFileStore(directory).ReadSession(session.SessionId);
            var aiEvent = restored.Single(item =>
                item.Type == AtcSessionEventType.AiIntentCandidateEvaluated);
            Assert.AreEqual(AiIntentCandidateStatus.Accepted,
                aiEvent.AiIntentCandidateEvaluation?.Status);
            Assert.AreEqual("test-provider", aiEvent.AiIntentCandidateEvaluation?.ProviderId);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public async Task Manager_ByAircraftKey_ConsultsProviderOnlyForUnknownIntent()
    {
        var manager = new AtcSessionManager();
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);
        manager.RegisterSession("aircraft-a", session);
        var provider = new FakeProvider(new AiIntentCandidate
        {
            Callsign = "CCA1234",
            Intent = AtcIntent.CheckIn,
            Confidence = 0.92
        });

        var known = await manager.ProcessPilotMessageWithAiCandidateAsync(
            "aircraft-a",
            "CCA1234，申请滑行。",
            provider);
        Assert.AreEqual(0, provider.CallCount);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, known.Status);
        Assert.AreEqual(AiIntentCandidateStatus.NotNeeded,
            known.AiIntentCandidateEvaluation?.Status);
        Assert.AreEqual(1, session.EventJournal.Count(item =>
            item.Type == AtcSessionEventType.AiIntentCandidateEvaluated));

        var unknown = await manager.ProcessPilotMessageWithAiCandidateAsync(
            "aircraft-a",
            "CCA1234，今天天气不错。",
            provider);
        Assert.AreEqual(1, provider.CallCount);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, unknown.Status);
        Assert.AreEqual(AiIntentCandidateStatus.Accepted,
            unknown.AiIntentCandidateEvaluation?.Status);
        Assert.AreEqual(AtcIntent.CheckIn,
            unknown.AiIntentCandidateEvaluation?.EffectiveIntent);
        Assert.AreEqual(2, session.History.Count);
        Assert.AreEqual(2, session.EventJournal.Count(item =>
            item.Type == AtcSessionEventType.AiIntentCandidateEvaluated));
    }

    [TestMethod]
    public async Task Manager_ByCallsign_UsesProviderForUniqueTargetOnly()
    {
        var manager = new AtcSessionManager();
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);
        manager.RegisterSession("aircraft-a", session);
        var provider = new FakeProvider(new AiIntentCandidate
        {
            Intent = AtcIntent.CheckIn,
            Confidence = 0.95
        });

        var result = await manager.ProcessPilotMessageByCallsignWithAiCandidateAsync(
            "CCA1234，今天天气不错。",
            provider);

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
        Assert.AreEqual("aircraft-a", result.AircraftKey);
        Assert.AreEqual(AiIntentCandidateStatus.Accepted,
            result.AiIntentCandidateEvaluation?.Status);
        Assert.AreEqual(AtcIntent.CheckIn,
            result.AiIntentCandidateEvaluation?.EffectiveIntent);
        Assert.AreEqual(1, provider.CallCount);
        Assert.AreEqual("CCA1234", provider.LastContext?.AircraftCallsign);
        Assert.AreEqual(1, session.History.Count);

        var ambiguousManager = new AtcSessionManager();
        var first = NewSession();
        var second = NewSession();
        ambiguousManager.RegisterSession("aircraft-a", first);
        ambiguousManager.RegisterSession("aircraft-b", second);
        var ambiguousProvider = new FakeProvider((AiIntentCandidate?)null);

        var ambiguous = await ambiguousManager.ProcessPilotMessageByCallsignWithAiCandidateAsync(
            "CCA1234，今天天气不错。",
            ambiguousProvider);

        Assert.AreEqual(AtcPilotMessageRoutingStatus.AmbiguousCallsign, ambiguous.Status);
        Assert.AreEqual(0, ambiguousProvider.CallCount);
        Assert.AreEqual(0, first.History.Count);
        Assert.AreEqual(0, second.History.Count);
    }

    [TestMethod]
    public async Task Manager_ProviderFailureFallsBackToDeterministicPath()
    {
        var manager = new AtcSessionManager();
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);
        manager.RegisterSession("aircraft-a", session);
        var provider = new FakeProvider((_, _) => throw new InvalidOperationException("provider down"));

        var result = await manager.ProcessPilotMessageWithAiCandidateAsync(
            "aircraft-a",
            "CCA1234，今天天气不错。",
            provider);

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, result.Status);
        Assert.AreEqual(AiIntentCandidateStatus.ProviderFailed,
            result.AiIntentCandidateEvaluation?.Status);
        Assert.IsNotNull(result.Response);
        Assert.AreEqual(1, session.History.Count);
        Assert.AreEqual(AtcIntent.Unknown, session.History[0].RecognizedIntent);
    }

    [TestMethod]
    public async Task Manager_SynchronousMessageWaitsForPendingProvider()
    {
        var manager = new AtcSessionManager();
        var session = NewSession();
        session.SetActiveStation(AtcStation.Ground);
        manager.RegisterSession("aircraft-a", session);
        var gate = new TaskCompletionSource<AiIntentCandidate?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var provider = new FakeProvider((_, _) => gate.Task);

        var pending = manager.ProcessPilotMessageWithAiCandidateAsync(
            "aircraft-a",
            "CCA1234，今天天气不错。",
            provider);
        await Task.Delay(50);
        var syncTask = Task.Run(() =>
            manager.ProcessPilotMessage("aircraft-a", "CCA1234，报告高度3000英尺。"));
        await Task.Delay(50);

        Assert.IsFalse(syncTask.IsCompleted);
        Assert.AreEqual(0, session.History.Count);

        gate.SetResult(null);
        var aiResult = await pending;
        var syncResult = await syncTask;

        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, aiResult.Status);
        Assert.AreEqual(AtcPilotMessageRoutingStatus.Processed, syncResult.Status);
        Assert.AreEqual(2, session.History.Count);
        var history = session.History.ToArray();
        Assert.AreEqual(AtcIntent.Unknown, history[0].RecognizedIntent);
        Assert.AreEqual(AtcIntent.ReportAltitude, history[1].RecognizedIntent);
    }

    private static AtcSession NewSession() =>
        new(new AircraftSnapshot { Callsign = "CCA1234" });

    private sealed class FakeProvider : IAiIntentCandidateProvider
    {
        private readonly Func<AiIntentCandidateContext, CancellationToken, Task<AiIntentCandidate?>> _handler;

        public FakeProvider(AiIntentCandidate? candidate)
            : this((_, _) => Task.FromResult(candidate))
        {
        }

        public FakeProvider(
            Func<AiIntentCandidateContext, CancellationToken, Task<AiIntentCandidate?>> handler)
        {
            _handler = handler;
        }

        public string ProviderId { get; init; } = "test-provider";
        public int CallCount { get; private set; }
        public AiIntentCandidateContext? LastContext { get; private set; }

        public Task<AiIntentCandidate?> TryGetCandidateAsync(
            AiIntentCandidateContext context,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastContext = context;
            return _handler(context, cancellationToken);
        }
    }
}
