using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostProductionClearanceDialogueTests
{
    private static readonly DateTimeOffset Now = HostOperationalClearanceDataSourceTests.Now;
    private static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    private sealed class Dialogue
    {
        private readonly AtcSessionManager _manager = new();
        public HostSessionWorkspace Workspace { get; }
        public Dialogue() => Workspace = new HostSessionWorkspace(_manager);
        public AtcSession Session
        {
            get
            {
                Assert.IsTrue(_manager.TryGetSession("user", out var session));
                return session!;
            }
        }
        public bool StaleGround { get; set; }
        public bool Occupied { get; set; }
        public Action? OnGroundCapture { get; set; }
        public DateTimeOffset Clock { get; set; } = Now;
        public HostReadbackSnapshot Snapshot => new HostReadbackWorkspace(Workspace).GetSnapshot("user")!;

        public void Admit(FlightPhase phase, AtcStation station)
        {
            Assert.IsTrue(Workspace.AddAircraftWithInitialState("user", "CCA1234", phase, station).IsRegistered);
            var inputs = HostOperationalClearanceDataSourceTests.Inputs(
                Workspace.GetSummary("user")!.SessionId, "CCA1234");
            var activation = Workspace.ActivateFlightPlan("user", new FlightPlanActivationRequest
            {
                PreviewVersion = 1, PilotConfirmed = true, Callsign = "CCA1234",
                Plan = inputs.Session!.ActiveFlightPlan!.Plan with
                {
                    RouteAnalysis = new SimBriefRouteParseResult { IsSyntaxValid = true }
                }
            });
            Assert.IsTrue(activation.IsAccepted, activation.Message);
        }

        public void Attach(bool trustDeparture = false, bool staleDeparture = false)
        {
            var setup = HostOperationalClearanceDataSourceTests.Inputs(
                Workspace.GetSummary("user")!.SessionId, "CCA1234");
            var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(Path.Combine(DataDirectory, "airport-catalog.json")));
            var facilitySession = new HostOperationalClearanceDataSourceTests.FacilitySession();
            var facility = facilitySession.Open();
            var process = facilitySession.Evidence.ProcessInstance;
            var source = new HostOperationalClearanceHostSource(Workspace, catalog,
                setup.AirspacePlan, setup.FrequencyPlan,
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["ZBAA"] = "CN-APT-0017", ["ZSSS"] = "CN-APT-0074"
                },
                currentAirport: () => setup.CurrentAirport! with
                {
                    Positions = [.. setup.CurrentAirport!.Positions,
                        new HostCurrentAirportPosition("POS-CN-APT-0017-DEL", "放行", "放行", 119.975m, 25, true, true, [], [])]
                },
                telemetry: () => HostOperationalClearanceDataSourceTests.UserTelemetry(process),
                traffic: () =>
                {
                    var traffic = HostOperationalClearanceDataSourceTests.Traffic(process);
                    if (!Occupied) return traffic;
                    return traffic with
                    {
                        ExpectedCount = 2, ReceivedCount = 2, TargetCount = 1,
                        Targets = [new BridgeTrafficTarget(2, 1, 2, "TEST2", null, null, null,
                            30, 110, 0, 0, 0, true, 90, 90, 0, 10, 0)]
                    };
                },
                weather: () => HostOperationalClearanceDataSourceTests.Weather().Ambient,
                metar: () => HostOperationalClearanceDataSourceTests.Weather().Metar,
                radio: () => setup.Radio! with
                {
                    Com1 = setup.Radio!.Com1 with
                    {
                        ActiveFrequencyMHz = Workspace.GetSummary("user")!.ActiveStation == AtcStation.Tower
                            ? 118.975m : 119.975m
                    }
                },
                ground: id =>
                {
                    var summary = Workspace.GetSummary("user")!;
                    OnGroundCapture?.Invoke();
                    return setup.Ground! with
                    {
                        SessionId = id, Stand = "A1",
                        Runway = summary.CurrentFlightPhase == FlightPhase.Parked ? null : "09",
                        ObservedAtUtc = StaleGround ? Now.AddMinutes(-1) : Now.AddSeconds(-1)
                    };
                },
                facilityReceiver: _ => facility,
                facilityEvidence: _ => facilitySession.Evidence,
                utcNow: () => Clock,
                departureClearance: id => trustDeparture
                    ? new HostDepartureClearanceObservation("test-controller", id, "CN-APT-0017",
                        staleDeparture ? Now.AddMinutes(-1) : Now.AddSeconds(-1),
                        new DepartureClearanceValues(1, "ZSSS", "TEST", 3000, "0123"))
                    : null);
            Assert.IsTrue(HostOperationalClearanceComposition.Attach(Workspace, source,
                HostOperationalClearanceDataSourceTests.RunwayPolicy() with
                {
                    TrustDepartureClearanceSource = trustDeparture,
                    TrustedDepartureClearanceSource = trustDeparture ? "test-controller" : null
                }, () => Clock));
            Assert.IsFalse(HostOperationalClearanceComposition.Attach(Workspace, source,
                HostOperationalClearanceDataSourceTests.RunwayPolicy(), () => Clock));
        }

        public async Task<HostClearanceAttempt> Request(string text)
        {
            var routed = Workspace.SendPilotMessageByAircraftKey("user", "CCA1234，" + text);
            Assert.IsTrue(routed.IsProcessed, routed.Message);
            Assert.IsFalse(routed.Response!.Text.Contains("可以推出")
                || routed.Response.Text.Contains("可以起飞")
                || routed.Response.Text.Contains("沿A B滑行至"), routed.Response.Text);
            return await Workspace.GenerateCurrentClearancePhraseologyAsync(routed);
        }

        public async Task<AtcResponse> Readback(string text, ReadbackStatus status)
        {
            var routed = Workspace.SendPilotMessageByAircraftKey("user", "CCA1234，" + text);
            Assert.IsTrue(routed.IsProcessed, routed.Message);
            Assert.AreEqual(status, routed.Response!.ClearanceReadbackStatus);
            var attempt = await Workspace.GenerateCurrentClearancePhraseologyAsync(routed);
            Assert.AreEqual(HostClearanceAttemptStatus.NotApplicable, attempt.Status);
            Assert.IsNull(attempt.Phraseology);
            Assert.AreEqual(status != ReadbackStatus.Correct, Workspace.GetSummary("user")!.HasPendingReadback);
            Assert.IsTrue(Session.EventJournal.Any(item =>
                item.Type == AtcSessionEventType.ReadbackVerified && item.ReadbackStatus == status));
            return routed.Response;
        }

        public async Task Grant(string request, AtcPhraseologyScenario scenario, string words)
        {
            var before = Workspace.GetSummary("user")!;
            var result = await Request(request);
            Assert.AreEqual(HostClearanceAttemptStatus.Generated, result.Status, result.Message);
            StringAssert.Contains(result.Message, "等待复诵");
            Assert.IsTrue(result.Phraseology!.SafetyNote.IsClearanceAuthorized);
            StringAssert.Contains(result.Phraseology.Text, words);
            Assert.AreEqual(before.SessionId, Workspace.GetSummary("user")!.SessionId);
            Assert.IsTrue(Workspace.GetSummary("user")!.HasPendingReadback);
            Assert.AreEqual(result.Phraseology.ClearanceApprovalId, Snapshot.PendingInstruction!.ClearanceApprovalId);
            Assert.AreEqual(scenario, Snapshot.PendingInstruction.ClearanceScenario);
            Assert.IsNull(Snapshot.ActivePlaybackId);
            Assert.AreEqual(string.Empty, Snapshot.LastDispatch!.Text);
            Assert.AreEqual(1, Session.EventJournal.Count(item =>
                item.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized
                && item.PhraseologyApproval!.ApprovalId == result.Phraseology.ClearanceApprovalId));
        }

        public async Task Denied(string request)
        {
            var result = await Request(request);
            Assert.AreNotEqual(HostClearanceAttemptStatus.Generated, result.Status);
            Assert.IsNull(result.Phraseology);
            Assert.IsFalse(Workspace.GetSummary("user")!.HasPendingReadback);
        }
    }

    private sealed class SpeechFixture
    {
        public readonly Dialogue Dialogue = new();
        public readonly OfflineHostSpeechDevice Device = new();
        public readonly GlobalAudioManager Audio;
        public readonly HostSpeechWorkspace Speech;
        public readonly HostDialogueWorkspace Messages;
        public readonly List<HostDialogueResult> Received = [];
        public HostSpeechRadioBinding? Radio = new(RadioUnit.COM1, 119.975m, 1);
        private int nextId;
        public sealed class SpeechClock(Dialogue dialogue) : TimeProvider
        {
            private readonly List<ManualTimer> timers = [];
            public override DateTimeOffset GetUtcNow() => dialogue.Clock;
            public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            {
                var timer = new ManualTimer(callback, state);
                timers.Add(timer);
                return timer;
            }
            public void FireTimeouts()
            {
                foreach (var timer in timers.ToArray()) timer.Fire();
            }
            private sealed class ManualTimer(TimerCallback callback, object? state) : ITimer
            {
                private bool disposed;
                public void Fire() { if (!disposed) callback(state); }
                public bool Change(TimeSpan dueTime, TimeSpan period) => !disposed;
                public void Dispose() => disposed = true;
                public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
            }
        }
        public SpeechClock Clock { get; }
        public SpeechFixture(ReadbackMode mode = ReadbackMode.Automatic, bool configured = true, int capacity = 16,
            FlightPhase phase = FlightPhase.Parked, AtcStation station = AtcStation.Ground)
        {
            Dialogue.Admit(phase, station);
            Radio = new(RadioUnit.COM1, station == AtcStation.Tower ? 118.975m : 119.975m, 1);
            Dialogue.Attach();
            Dialogue.Session.ConfigureReadbackMode(mode);
            Audio = new(new GlobalAudioQueue(capacity));
            Clock = new SpeechClock(Dialogue);
            Speech = new(Dialogue.Workspace, Audio, configured ? Device.Adapters : null,
                _ => Radio, Clock, () => (++nextId).ToString());
            Speech.Select("user");
            Messages = new(Dialogue.Workspace, Speech);
            Speech.SubmitPilotMessageAsync = async (key, text, source) =>
                Received.Add(await Messages.SendAsync(key, text, false, source));
        }
        public async Task<HostDialogueResult> Grant()
        {
            var result = await Messages.SendAsync("user", "CCA1234，申请推出。", false);
            Assert.AreEqual(HostClearanceAttemptStatus.Generated, result.Clearance.Status, result.Clearance.Message);
            return result;
        }
        public async Task Play(HostAudioTerminal terminal = HostAudioTerminal.Completed)
        {
            var pump = Speech.PumpOnceAsync();
            Assert.IsTrue(Device.Playing, Speech.Status.Message);
            Speech.Poll();
            Device.Finish(terminal);
            await pump;
        }
        public async Task<bool> Ptt()
        {
            Assert.IsTrue(Speech.BeginPtt("user"), Speech.Status.Message);
            return await Speech.EndPttAsync();
        }
    }

    [TestMethod]
    public async Task DepartureClearance_TextEntryUsesIndependentEvidenceAndFullReadback()
    {
        var d = new Dialogue();
        d.Admit(FlightPhase.Parked, AtcStation.ClearanceDelivery);
        d.Attach(trustDeparture: true);
        await d.Grant("申请放行", AtcPhraseologyScenario.ClearanceInstruction, "目的地ZSSS");
        Assert.AreEqual("0123", d.Snapshot.PendingInstruction!.Squawk);
        await d.Readback("放行，目的地ZSSS，经由TEST，初始高度3000英尺，应答机0124", ReadbackStatus.Incorrect);
        await d.Readback("放行，目的地ZSSS，经由TEST，初始高度3000英尺，应答机0123", ReadbackStatus.Correct);
    }

    [TestMethod]
    public async Task DepartureClearance_MissingOrStaleControllerDataNeverIssuesPermission()
    {
        foreach (var stale in new[] { false, true })
        {
            var d = new Dialogue();
            d.Admit(FlightPhase.Parked, AtcStation.ClearanceDelivery);
            d.Attach(trustDeparture: stale, staleDeparture: stale);
            var result = await d.Request("申请放行");
            Assert.AreEqual(HostClearanceAttemptStatus.DepartureClearanceDataUnavailable, result.Status);
            Assert.IsFalse(d.Workspace.GetSummary("user")!.HasPendingReadback);
        }
    }

    [TestMethod]
    public async Task DepartureClearance_IdentifiesWrongStationAndMissingPlan()
    {
        var d = new Dialogue();
        d.Admit(FlightPhase.Parked, AtcStation.Ground);
        d.Attach();
        Assert.AreEqual(HostClearanceAttemptStatus.WrongClearanceStation, (await d.Request("申请放行")).Status);
        var noPlan = new Dialogue();
        Assert.IsTrue(noPlan.Workspace.AddAircraftWithInitialState("user", "CCA1234",
            FlightPhase.Parked, AtcStation.ClearanceDelivery).IsRegistered);
        Assert.AreEqual(HostClearanceAttemptStatus.FlightPlanRequired, (await noPlan.Request("申请放行")).Status);
    }

    [TestMethod]
    public async Task Speech_DefaultUnavailableTextClearanceStillWorksAndNoFakeCompletion()
    {
        var f = new SpeechFixture(configured: false);
        Assert.IsFalse(f.Speech.Available);
        StringAssert.Contains(f.Speech.Status.Message, "未配置");
        Assert.IsFalse(f.Speech.BeginPtt("user"));
        Assert.AreEqual(AudioQueueEnqueueStatus.DeviceUnavailable, f.Audio.Enqueue(new() { RequestId = "disabled", Text = "test" }).Status);
        await f.Grant();
        Assert.IsTrue(f.Dialogue.Workspace.GetSummary("user")!.HasPendingReadback);
        Assert.AreEqual(0, f.Audio.PendingRequests.Count);
        var text = await f.Messages.SendAsync("user", "CCA1234，可以推出。", false);
        Assert.AreEqual(ReadbackStatus.Correct, text.Routing.Response!.ClearanceReadbackStatus);
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.IsNull(f.Dialogue.Snapshot.PlaybackStatus);
        Assert.AreEqual(0, f.Device.SynthesisRequests.Count);
    }

    [TestMethod]
    public async Task Speech_PttProductionClearanceAutomaticReadbackOnlyAfterDeviceTerminal()
    {
        var f = new SpeechFixture();
        Assert.IsTrue(await f.Ptt());
        Assert.AreEqual(1, f.Received.Count);
        var authorized = f.Received[0].Clearance;
        Assert.AreEqual(HostClearanceAttemptStatus.Generated, authorized.Status, authorized.Message);
        Assert.AreEqual(authorized.Phraseology!.Text, f.Audio.PendingRequests.Single().Text);
        Assert.IsTrue(f.Dialogue.Workspace.GetSummary("user")!.HasPendingReadback);
        StringAssert.Contains(f.Speech.Status.Message, "离线模拟");
        await f.Play();
        Assert.AreEqual(1, f.Audio.PendingRequests.Count);
        var pilot = f.Audio.PendingRequests.Single();
        Assert.AreEqual(AudioRole.Copilot, pilot.Role);
        var playback = f.Speech.PumpOnceAsync();
        f.Speech.Poll();
        Assert.AreEqual(ReadbackPlaybackStatus.Playing, f.Dialogue.Snapshot.PlaybackStatus);
        Assert.IsTrue(f.Speech.BlocksHandoff("user"));
        Assert.IsNotNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.AreEqual(1, f.Received.Count);
        var blocked = await HostRadioHandoffWorkspaceTests.AttachGroundFixture(f.Dialogue.Workspace).BeginAsync("user");
        Assert.AreEqual(HostHandoffStage.Failed, blocked.Stage);
        Assert.AreEqual(AudioPlaybackOperationStatus.DeviceManaged,
            f.Audio.CompletePlayback(f.Audio.ActivePlaybacks.Single().PlaybackId).Status);
        f.Device.Finish(HostAudioTerminal.Completed);
        await playback;
        Assert.AreEqual(2, f.Received.Count);
        Assert.AreEqual(ReadbackStatus.Correct, f.Received[1].Routing.Response!.ClearanceReadbackStatus);
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.AreEqual(ReadbackPlaybackStatus.Completed, f.Dialogue.Snapshot.PlaybackStatus);
        Assert.AreEqual(pilot.Text, f.Device.SynthesisRequests[1].Text);
        Assert.AreEqual(1, f.Device.MaximumConcurrent);
    }

    [DataTestMethod]
    [DataRow(ReadbackMode.ManualClick, ReadbackTrigger.ManualClick)]
    [DataRow(ReadbackMode.PushToTalk, ReadbackTrigger.PushToTalk)]
    public async Task Speech_ManualTriggersOnceAndDeviceFailureNeverClearsPending(ReadbackMode mode, ReadbackTrigger trigger)
    {
        var f = new SpeechFixture(mode);
        await f.Grant();
        Assert.IsFalse(f.Speech.TriggerReadback("user", trigger));
        await f.Play();
        Assert.AreEqual(0, f.Audio.PendingRequests.Count);
        Assert.IsTrue(f.Speech.TriggerReadback("user", trigger));
        Assert.IsFalse(f.Speech.TriggerReadback("user", trigger));
        await f.Play(HostAudioTerminal.Failed);
        Assert.AreEqual(ReadbackPlaybackStatus.Failed, f.Dialogue.Snapshot.PlaybackStatus);
        Assert.IsNotNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.AreEqual(0, f.Received.Count);
        Assert.IsFalse(f.Speech.TriggerReadback("user", trigger));
        var manual = await f.Messages.SendAsync("user", "CCA1234，可以推出。", false);
        Assert.AreEqual(ReadbackStatus.Correct, manual.Routing.Response!.ClearanceReadbackStatus);
    }

    [DataTestMethod]
    [DataRow(ReadbackMode.ManualClick, ReadbackTrigger.ManualClick)]
    [DataRow(ReadbackMode.PushToTalk, ReadbackTrigger.PushToTalk)]
    public async Task Speech_ClickAndKeyCompleteReadbackExactlyOnce(ReadbackMode mode, ReadbackTrigger trigger)
    {
        var f = new SpeechFixture(mode);
        await f.Grant();
        await f.Play();
        Assert.AreEqual(0, f.Audio.PendingRequests.Count);
        Assert.IsNotNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.IsTrue(f.Speech.TriggerReadback("user", trigger));
        Assert.IsFalse(f.Speech.TriggerReadback("user", trigger));
        var pending = f.Speech.PumpOnceAsync();
        f.Speech.Poll();
        Assert.IsNotNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.IsFalse(f.Speech.TriggerReadback("user", trigger));
        f.Device.Finish(HostAudioTerminal.Completed);
        await pending;
        Assert.AreEqual(ReadbackPlaybackStatus.Completed, f.Dialogue.Snapshot.PlaybackStatus);
        Assert.AreEqual(ReadbackStatus.Correct, f.Received.Single().Routing.Response!.ClearanceReadbackStatus);
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.AreEqual(1, f.Device.SynthesisRequests.Count(request => request.Role == AudioRole.Copilot));
    }

    [DataTestMethod]
    [DataRow(FlightPhase.Pushback, AtcStation.Ground, "申请滑行。", AtcPhraseologyScenario.TaxiInstruction)]
    [DataRow(FlightPhase.Taxi, AtcStation.Tower, "申请起飞。", AtcPhraseologyScenario.TakeoffInstruction)]
    public async Task Speech_RealTaxingAndTakeoffProtectedFieldsReadback(FlightPhase phase, AtcStation station,
        string request, AtcPhraseologyScenario scenario)
    {
        var f = new SpeechFixture(phase: phase, station: station);
        var clearance = await f.Messages.SendAsync("user", "CCA1234，" + request, false);
        Assert.AreEqual(HostClearanceAttemptStatus.Generated, clearance.Clearance.Status, clearance.Clearance.Message);
        Assert.AreEqual(scenario, f.Dialogue.Snapshot.PendingInstruction!.ClearanceScenario);
        await f.Play();
        var pilot = f.Audio.PendingRequests.Single();
        Assert.AreEqual(AudioRole.Copilot, pilot.Role);
        StringAssert.Contains(pilot.Text, "跑道09");
        if (scenario == AtcPhraseologyScenario.TaxiInstruction)
        {
            StringAssert.Contains(pilot.Text, "滑行道A B");
            StringAssert.Contains(pilot.Text, "等待点A1");
        }
        await f.Play();
        Assert.AreEqual(ReadbackStatus.Correct, f.Received.Single().Routing.Response!.ClearanceReadbackStatus);
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Speech_SafetyPreemptsClearanceReadbackWithoutOverlapOrFalseSuccess()
    {
        var f = new SpeechFixture();
        await f.Grant();
        await f.Play();
        var readback = f.Speech.PumpOnceAsync();
        f.Speech.Poll();
        Assert.AreEqual(ReadbackPlaybackStatus.Playing, f.Dialogue.Snapshot.PlaybackStatus);
        Assert.IsTrue(f.Audio.Enqueue(new() { RequestId = "safety", Text = "离线安全测试提示",
            Role = AudioRole.SystemAlert, Priority = AudioPriority.SafetyCritical, OutputChannel = "safety" }).IsEnqueued);
        f.Speech.Poll();
        Assert.IsTrue(f.Device.StopRequested);
        await f.Speech.PumpOnceAsync();
        Assert.AreEqual(2, f.Device.SynthesisRequests.Count);
        f.Device.Finish(HostAudioTerminal.Completed);
        await readback;
        Assert.AreEqual(ReadbackPlaybackStatus.Cancelled, f.Dialogue.Snapshot.PlaybackStatus);
        Assert.IsNotNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.AreEqual(0, f.Received.Count);
        await f.Play();
        Assert.AreEqual("safety", f.Device.SynthesisRequests.Last().RequestId);
        Assert.AreEqual(1, f.Device.MaximumConcurrent);
    }

    [TestMethod]
    public async Task Speech_ManualPttVerificationUsesExistingCorrectionAndPreservesPending()
    {
        var f = new SpeechFixture(ReadbackMode.ManualClick);
        await f.Grant();
        await f.Play();
        f.Device.Recognition = new(true, "CCA1234，可以起飞。", .98);
        Assert.IsTrue(await f.Ptt());
        Assert.AreEqual(ReadbackStatus.Incorrect, f.Received.Single().Routing.Response!.ClearanceReadbackStatus);
        Assert.IsNotNull(f.Dialogue.Snapshot.PendingInstruction);
        f.Device.Recognition = new(true, "CCA1234，可以推出。", .99);
        Assert.IsTrue(await f.Ptt());
        Assert.AreEqual(ReadbackStatus.Correct, f.Received.Last().Routing.Response!.ClearanceReadbackStatus);
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.IsNull(f.Dialogue.Snapshot.PlaybackStatus);
    }

    [DataTestMethod]
    [DataRow("", .99)]
    [DataRow("CCA1234，可以推出。", .2)]
    [DataRow("CCA1234，可以推出。", -1.0)]
    public async Task Speech_UnusableSttDoesNotConsumePendingAndCanRetry(string transcript, double confidence)
    {
        var f = new SpeechFixture(ReadbackMode.ManualClick);
        await f.Grant();
        await f.Play();
        var instruction = f.Dialogue.Snapshot.PendingInstruction;
        f.Device.Recognition = new(true, transcript, confidence);
        Assert.IsFalse(await f.Ptt());
        Assert.AreSame(instruction, f.Dialogue.Snapshot.PendingInstruction);
        Assert.AreEqual(0, f.Received.Count);
        f.Device.Recognition = new(true, "CCA1234，可以推出。", .99);
        Assert.IsTrue(await f.Ptt());
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Speech_ProviderFailureTimeoutMissingConfidenceDoNotLeakOrClearPending()
    {
        var f = new SpeechFixture(ReadbackMode.ManualClick);
        await f.Grant();
        await f.Play();
        var instruction = f.Dialogue.Snapshot.PendingInstruction;
        f.Device.RecognitionFailure = new InvalidOperationException("SECRET_TEST_TOKEN");
        Assert.IsFalse(await f.Ptt());
        Assert.IsFalse(f.Speech.Status.Message.Contains("SECRET_TEST_TOKEN"));
        f.Device.RecognitionFailure = new TimeoutException("SECRET_TEST_TOKEN");
        Assert.IsFalse(await f.Ptt());
        StringAssert.Contains(f.Speech.Status.Message, "超时");
        Assert.IsFalse(f.Speech.Status.Message.Contains("SECRET_TEST_TOKEN"));
        f.Device.RecognitionFailure = null;
        f.Device.Recognition = new(true, "CCA1234，可以推出。", null);
        Assert.IsFalse(await f.Ptt());
        Assert.AreSame(instruction, f.Dialogue.Snapshot.PendingInstruction);
        Assert.AreEqual(0, f.Received.Count);
        Assert.AreEqual(ReadbackStatus.Correct, (await f.Messages.SendAsync("user", "CCA1234，可以推出。", false)).Routing.Response!.ClearanceReadbackStatus);
    }

    [TestMethod]
    public async Task Speech_MissingConfidenceOffersTranscriptForManualSendWithoutSubmitting()
    {
        var f = new SpeechFixture(ReadbackMode.ManualClick);
        await f.Grant();
        await f.Play();
        var instruction = f.Dialogue.Snapshot.PendingInstruction;
        var offers = new List<string>();
        f.Speech.TranscriptNeedsReview += offers.Add;
        f.Device.Recognition = new(true, "CCA1234，可以推出。", null);
        Assert.IsFalse(await f.Ptt());
        CollectionAssert.AreEqual(new[] { "CCA1234，可以推出。" }, offers);
        Assert.AreEqual(0, f.Received.Count);
        Assert.AreSame(instruction, f.Dialogue.Snapshot.PendingInstruction);
        var result = await f.Messages.SendAsync("user", offers[0], false);
        Assert.AreEqual(ReadbackStatus.Correct, result.Routing.Response!.ClearanceReadbackStatus);
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Speech_LowConfidenceOffersTranscriptForManualSendWithoutSubmitting()
    {
        var f = new SpeechFixture(ReadbackMode.ManualClick);
        await f.Grant();
        await f.Play();
        string? offer = null;
        f.Speech.TranscriptNeedsReview += text => offer = text;
        f.Device.Recognition = new(true, "CCA1234，可以推出。", .2);
        Assert.IsFalse(await f.Ptt());
        Assert.AreEqual("CCA1234，可以推出。", offer);
        Assert.AreEqual(0, f.Received.Count);
        Assert.IsNotNull(f.Dialogue.Snapshot.PendingInstruction);
        var result = await f.Messages.SendAsync("user", offer!, false);
        Assert.AreEqual(ReadbackStatus.Correct, result.Routing.Response!.ClearanceReadbackStatus);
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Speech_NonFinalTranscriptIsNotOfferedForReview()
    {
        var f = new SpeechFixture(ReadbackMode.ManualClick);
        await f.Grant();
        await f.Play();
        string? offer = null;
        f.Speech.TranscriptNeedsReview += text => offer = text;
        f.Device.Recognition = new(false, "CCA1234，可以推出。", .99);
        Assert.IsFalse(await f.Ptt());
        Assert.IsNull(offer);
        Assert.AreEqual(0, f.Received.Count);
        Assert.IsNotNull(f.Dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Speech_DeterministicSttDeadlineRejectsLateProviderResult()
    {
        var f = new SpeechFixture(ReadbackMode.ManualClick);
        await f.Grant();
        await f.Play();
        var pending = f.Dialogue.Snapshot.PendingInstruction;
        var delayed = new TaskCompletionSource<HostSpeechRecognition>(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Device.PendingRecognition = delayed;
        Assert.IsTrue(f.Speech.BeginPtt("user"));
        var recognition = f.Speech.EndPttAsync();
        f.Clock.FireTimeouts();
        Assert.IsFalse(await recognition);
        StringAssert.Contains(f.Speech.Status.Message, "超时");
        delayed.SetResult(new(true, "CCA1234，可以推出。", .99));
        Assert.AreSame(pending, f.Dialogue.Snapshot.PendingInstruction);
        Assert.AreEqual(0, f.Received.Count);
        f.Device.PendingRecognition = null;
        f.Device.Recognition = new(true, "CCA1234，可以推出。", .99);
        Assert.IsTrue(await f.Ptt());
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
    }

    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Speech_PhaseOrIdentityChangeCancelsOutputAndRejectsLateCompletion(bool changeIdentity)
    {
        var f = new SpeechFixture();
        await f.Grant();
        await f.Play();
        var pump = f.Speech.PumpOnceAsync();
        f.Speech.Poll();
        Assert.AreEqual(ReadbackPlaybackStatus.Playing, f.Dialogue.Snapshot.PlaybackStatus);
        if (changeIdentity)
            f.Dialogue.Session.UpdateAircraft(f.Dialogue.Session.Aircraft with { Callsign = "CCA5678" });
        else
            Assert.IsTrue(f.Dialogue.Workspace.TransitionFlightPhase("user", FlightPhase.Parked, FlightPhase.Pushback).IsAccepted);
        f.Speech.Poll();
        Assert.IsTrue(f.Device.StopRequested);
        Assert.IsTrue(f.Speech.BlocksHandoff("user"));
        f.Device.Finish(HostAudioTerminal.Completed);
        await pump;
        Assert.AreEqual(ReadbackPlaybackStatus.Cancelled, f.Dialogue.Snapshot.PlaybackStatus);
        Assert.AreEqual(0, f.Received.Count);
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.IsFalse(f.Speech.BlocksHandoff("user"));
    }

    [TestMethod]
    public async Task Speech_ChangedRadioCancelsPilotOutputWaitsTerminalAndDiscardsLateSuccess()
    {
        var f = new SpeechFixture();
        await f.Grant();
        await f.Play();
        var playing = f.Speech.PumpOnceAsync();
        f.Speech.Poll();
        Assert.IsNotNull(f.Dialogue.Snapshot.ActivePlaybackId);
        f.Radio = f.Radio! with { ActiveFrequencyMHz = 120.0m };
        f.Speech.Poll();
        Assert.IsTrue(f.Device.StopRequested);
        Assert.IsTrue(f.Speech.BlocksHandoff("user"));
        Assert.IsFalse(f.Speech.BeginPtt("user"));
        await f.Speech.PumpOnceAsync();
        Assert.AreEqual(1, f.Device.MaximumConcurrent);
        f.Device.Finish(HostAudioTerminal.Completed); // late callback after revocation
        await playing;
        Assert.AreEqual(ReadbackPlaybackStatus.Cancelled, f.Dialogue.Snapshot.PlaybackStatus);
        Assert.IsNotNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.AreEqual(0, f.Received.Count);
        Assert.IsFalse(f.Speech.BlocksHandoff("user")); // core pending instruction still blocks
    }

    [TestMethod]
    public async Task Speech_SelectionRevokesOutstandingRecognitionAndNoStaleSubmission()
    {
        var f = new SpeechFixture();
        f.Device.PendingRecognition = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Assert.IsTrue(f.Speech.BeginPtt("user"));
        var ptt = f.Speech.EndPttAsync();
        f.Speech.Select("other");
        f.Device.PendingRecognition.SetResult(new(true, "CCA1234，申请推出。", .99));
        Assert.IsFalse(await ptt);
        Assert.AreEqual(0, f.Received.Count);
        Assert.IsNull(f.Dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Speech_SynthesisFailureNoStartAndQueueFullPreserveText()
    {
        var f = new SpeechFixture();
        await f.Grant();
        f.Device.FailSynthesis = true;
        await f.Speech.PumpOnceAsync();
        Assert.IsFalse(f.Device.Playing);
        Assert.IsNotNull(f.Dialogue.Snapshot.PendingInstruction);
        Assert.AreEqual(0, f.Audio.PendingRequests.Count);
        Assert.IsNull(f.Dialogue.Snapshot.PlaybackStatus);
        var g = new SpeechFixture(capacity: 1);
        Assert.IsTrue(g.Audio.Enqueue(new() { RequestId = "cabin", Role = AudioRole.CabinCrew, Text = "客舱广播" }).IsEnqueued);
        await g.Grant();
        StringAssert.Contains(g.Speech.Status.Message, "入队失败");
        Assert.AreEqual("cabin", g.Audio.PendingRequests.Single().RequestId);
        Assert.IsNotNull(g.Dialogue.Snapshot.PendingInstruction);
        var h = new SpeechFixture();
        await h.Grant();
        h.Device.ReportStart = false;
        await h.Play();
        Assert.IsNull(h.Dialogue.Snapshot.PlaybackStatus);
        Assert.AreEqual(0, h.Audio.PendingRequests.Count);
        Assert.IsNotNull(h.Dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Speech_PriorityPreemptionWaitsStopAndCabinCannotInterruptController()
    {
        var f = new SpeechFixture(ReadbackMode.ManualClick);
        Assert.IsTrue(f.Audio.Enqueue(new() { RequestId = "cabin", Role = AudioRole.CabinCrew,
            Text = "客舱广播", Priority = AudioPriority.Normal, OutputChannel = "cabin" }).IsEnqueued);
        var cabin = f.Speech.PumpOnceAsync();
        Assert.IsTrue(f.Device.Playing);
        await f.Grant();
        f.Speech.Poll();
        Assert.IsTrue(f.Device.StopRequested);
        await f.Speech.PumpOnceAsync();
        Assert.AreEqual(1, f.Device.SynthesisRequests.Count);
        f.Device.Finish(HostAudioTerminal.Cancelled);
        await cabin;
        var controller = f.Speech.PumpOnceAsync();
        Assert.AreEqual(AudioRole.AtcController, f.Device.SynthesisRequests.Last().Role);
        Assert.IsTrue(f.Audio.Enqueue(new() { RequestId = "captain", Role = AudioRole.Captain,
            Text = "普通机长广播", Priority = AudioPriority.Normal }).IsEnqueued);
        f.Speech.Poll();
        Assert.IsFalse(f.Device.StopRequested);
        f.Device.Finish(HostAudioTerminal.Completed);
        await controller;
        Assert.IsTrue(f.Speech.TriggerReadback("user", ReadbackTrigger.ManualClick));
        Assert.AreEqual(AudioRole.Copilot, f.Audio.PendingRequests.First().Role);
        await f.Play();
        Assert.AreEqual(1, f.Device.MaximumConcurrent);
    }

    [TestMethod]
    public void Speech_StartupIsExplicitAndGroundLimitRemainsVisible()
    {
        Assert.IsFalse(HostStartupOptions.EnableLiveBridgeRadioHandoff([]));
        Assert.IsFalse(HostStartupOptions.EnableLiveBridgeRadioHandoff(["--enable-live-v2-handoff=false"]));
        Assert.IsTrue(HostStartupOptions.EnableLiveBridgeRadioHandoff([HostStartupOptions.LiveV2Flag]));
        StringAssert.Contains(HostStartupOptions.GroundHandoffNotice, "on_ground");
    }

    [TestMethod]
    public async Task ActualProductionClearancePendingBlocksV2Handoff()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        dialogue.Attach();
        var handoffs = HostRadioHandoffWorkspaceTests.AttachGroundFixture(dialogue.Workspace);
        await dialogue.Grant("申请推出。", AtcPhraseologyScenario.PushbackInstruction, "可以推出");
        var approval = dialogue.Snapshot.PendingInstruction!.ClearanceApprovalId;
        var rejected = await handoffs.BeginAsync("user");
        Assert.AreEqual(HostHandoffStage.Failed, rejected.Stage);
        StringAssert.Contains(rejected.Message, "待复诵");
        Assert.AreEqual(approval, dialogue.Snapshot.PendingInstruction!.ClearanceApprovalId);
        Assert.IsNull(rejected.NewPhraseology);
        await dialogue.Readback("可以推出。", ReadbackStatus.Correct);
        Assert.IsNull(dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Golden_BeijingShanghai_PushbackTaxiTakeoffAndReadbacks()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        dialogue.Attach(); // Existing session receives the same production runtime.
        await dialogue.Grant("申请推出。", AtcPhraseologyScenario.PushbackInstruction, "可以推出");
        StringAssert.Contains((await dialogue.Readback("可以推出。", ReadbackStatus.Correct)).Text, "复诵正确");
        Assert.IsTrue(dialogue.Workspace.TransitionFlightPhase("user", FlightPhase.Parked, FlightPhase.Pushback).IsAccepted);
        await dialogue.Grant("申请滑行。", AtcPhraseologyScenario.TaxiInstruction, "沿A B滑行至A1等待");
        Assert.AreEqual("A B", dialogue.Snapshot.PendingInstruction!.TaxiRoute);
        Assert.AreEqual("A1", dialogue.Snapshot.PendingInstruction.HoldShortPoint);
        Assert.AreEqual("09", dialogue.Snapshot.PendingInstruction.Runway);
        await dialogue.Readback("沿AB滑行至A1等待，跑道09号。", ReadbackStatus.Incorrect);
        await dialogue.Readback("沿A B滑行至A2等待，跑道09号。", ReadbackStatus.Incorrect);
        await dialogue.Readback("沿A B滑行至A1等待。", ReadbackStatus.Incomplete);
        await dialogue.Readback("沿A B滑行至A1等待，跑道09号。", ReadbackStatus.Correct);
        // A test fixture represents the tower-admitted flight. No handoff or radio command is invoked.
        Assert.IsTrue(dialogue.Workspace.RemoveAircraft("user"));
        dialogue.Admit(FlightPhase.Taxi, AtcStation.Tower);
        await dialogue.Grant("申请起飞。", AtcPhraseologyScenario.TakeoffInstruction, "可以起飞");
        await dialogue.Readback("跑道09号，可以起飞。", ReadbackStatus.Correct);
        Assert.IsNull(dialogue.Snapshot.PendingInstruction);
    }

    [TestMethod]
    public async Task Golden_FailClosed_StaleEvidenceOccupiedRunwayWrongReadbackAndPending()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        dialogue.Attach();
        dialogue.StaleGround = true;
        await dialogue.Denied("申请推出。");
        dialogue.StaleGround = false;
        await dialogue.Grant("申请推出。", AtcPhraseologyScenario.PushbackInstruction, "可以推出");
        var original = dialogue.Snapshot.PendingInstruction!.ClearanceApprovalId;
        await dialogue.Readback("可以起飞。", ReadbackStatus.Incorrect);
        await dialogue.Readback("收到。", ReadbackStatus.Incomplete);
        await dialogue.Readback("申请滑行。", ReadbackStatus.Incorrect);
        Assert.AreEqual(original, dialogue.Snapshot.PendingInstruction!.ClearanceApprovalId);
        await dialogue.Readback("可以推出。", ReadbackStatus.Correct);
        Assert.IsTrue(dialogue.Workspace.RemoveAircraft("user"));
        dialogue.Admit(FlightPhase.Taxi, AtcStation.Tower);
        dialogue.Occupied = true;
        await dialogue.Denied("申请起飞。");
    }

    [TestMethod]
    public async Task Golden_PhaseChangesDuringEvidenceCapture_NoGrant()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        dialogue.Attach();
        var calls = 0;
        dialogue.OnGroundCapture = () =>
        {
            if (++calls == 2)
                Assert.IsTrue(dialogue.Workspace.TransitionFlightPhase("user", FlightPhase.Parked, FlightPhase.Pushback).IsAccepted);
        };
        await dialogue.Denied("申请推出。");
        Assert.AreEqual(FlightPhase.Pushback, dialogue.Workspace.GetSummary("user")!.CurrentFlightPhase);
    }

    [TestMethod]
    public async Task Golden_ExpiresDuringReviewAndExistingPendingBlockNewAuthorization()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        dialogue.Attach();
        var count = 0;
        dialogue.OnGroundCapture = () =>
        {
            if (++count == 2) dialogue.Clock = Now.AddSeconds(10);
        };
        await dialogue.Denied("申请推出。");
        Assert.IsFalse(dialogue.Session.EventJournal.Any(item =>
            item.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized));

        dialogue.Clock = Now;
        dialogue.OnGroundCapture = null;
        var pending = new ReadbackInstruction { Callsign = "CCA1234", AltitudeFeet = 5000 };
        new HostReadbackWorkspace(dialogue.Workspace).SetPreviewInstruction("user", pending);
        var rejected = await dialogue.Request("申请推出。");
        Assert.AreNotEqual(HostClearanceAttemptStatus.Generated, rejected.Status);
        Assert.IsNull(rejected.Phraseology);
        Assert.AreEqual(pending.Id, dialogue.Snapshot.PendingInstruction!.Id);
    }

    [TestMethod]
    public async Task DesktopComposition_ValidFilesAndMissingLiveInputsRemainFailClosed()
    {
        var dialogue = new Dialogue();
        dialogue.Admit(FlightPhase.Parked, AtcStation.Ground);
        Assert.IsTrue(HostOperationalClearanceComposition.TryAttachFromData(dialogue.Workspace, DataDirectory,
            out var detail, userLedgerPath: Path.Combine(DataDirectory, "nonexistent-user-ledger.json")), detail);
        await dialogue.Denied("申请推出。");
        var missing = new Dialogue();
        missing.Admit(FlightPhase.Parked, AtcStation.Ground);
        Assert.IsFalse(HostOperationalClearanceComposition.TryAttachFromData(missing.Workspace,
            Path.Combine(DataDirectory, "missing"), out _));
        var attempt = await missing.Request("申请推出。");
        Assert.AreEqual(HostClearanceAttemptStatus.RuntimeUnavailable, attempt.Status);
    }
}
