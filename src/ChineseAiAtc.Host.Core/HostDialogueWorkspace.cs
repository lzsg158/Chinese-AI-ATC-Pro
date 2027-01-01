using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

public sealed record HostDialogueResult(AtcPilotMessageRoutingResult Routing, HostClearanceAttempt Clearance);

/// <summary>Common Host submission path for keyboard, recognized PTT and
/// device-confirmed readback. Existing routing and real clearance composition
/// remain the only authorities. This wrapper never executes radio operations.</summary>
public sealed class HostDialogueWorkspace(HostSessionWorkspace sessions, HostSpeechWorkspace? speech = null)
{
    private bool busy;
    private readonly AtcSpeechRouter _speechRouter = new();
    private readonly QuickReplyEngine _quickReplies = new();
    private readonly AtcInstructionMonitor _instructionMonitor = new();
    private readonly BackgroundChatterService _chatter = new();
    private readonly AtcTemplateResponder _templateResponder = new();

    // Ported assistant modules exposed to the Host loop (ported from OpenFrequency, MIT).
    public AtcSpeechRouter SpeechRouter => _speechRouter;
    public QuickReplyEngine QuickReplies => _quickReplies;
    public AtcInstructionMonitor InstructionMonitor => _instructionMonitor;
    public BackgroundChatterService Chatter => _chatter;
    public AtcTemplateResponder TemplateResponder => _templateResponder;

    /// <summary>Routing result of the most recent pilot submission (rule router, no LLM).</summary>
    public AtcRoutingResult? LastPilotRouting { get; private set; }

    /// <summary>Instruction cards extracted from the most recent ATC response.</summary>
    public IReadOnlyList<AtcInstructionCard> LastInstructionCards { get; private set; } = [];

    /// <summary>Rule-based quick reply match for a pilot phrase; null when no template matches.</summary>
    public QuickReplyRenderResult? SuggestQuickReply(string pilotText, string role,
        IReadOnlyDictionary<string, string?> context, string language = "en") =>
        _quickReplies.AutoMatch(pilotText, role, context, language);

    /// <summary>Deterministic English template reply for a routed intent; the session
    /// engine remains the authority for real clearances.</summary>
    public string? SuggestTemplateReply(string intent, AtcTemplateContext context,
        AtcRouterEntities? entities = null) => _templateResponder.Respond(intent, context, entities);

    /// <summary>Runs the ported instruction deviation monitor against one telemetry sample
    /// using the latest ATC instruction captured from the dialogue.</summary>
    public AtcMonitorIssue? EvaluateMonitor(AtcMonitorTelemetry aircraft, string role,
        DateTimeOffset nowUtc, bool isVfr = false, IReadOnlyList<AtcTrafficTarget>? traffic = null) =>
        _instructionMonitor.Evaluate(aircraft, role, nowUtc, isVfr, traffic);

    public async Task<HostDialogueResult> SendAsync(string? key, string text, bool byCallsign,
        HostPilotMessageSource source = HostPilotMessageSource.Text,
        IAiIntentCandidateProvider? provider = null, Func<bool>? currentSelection = null,
        CancellationToken token = default, TimeSpan? providerTimeout = null)
    {
        HostDialogueResult Rejected(string message) => new(
            new AtcPilotMessageRoutingResult { Status = AtcPilotMessageRoutingStatus.HandoffContextChanged, Message = message },
            new(HostClearanceAttemptStatus.NotApplicable));
        if (busy) return Rejected("已有飞行员通话正在处理，请重试。");
        if (string.IsNullOrWhiteSpace(text)) return Rejected("通话内容为空。");
        if (source == HostPilotMessageSource.Text) speech?.BeforeManualMessage(byCallsign ? null : key);
        // The by-callsign path may target another session. A V2 handoff
        // must not consume a pilot message while its device playback is pending.
        if (sessions.Sessions.Any(summary => (byCallsign || summary.AircraftKey == key)
            && summary.PendingHandoffStation is not null && sessions.BlocksSpeechHandoff(summary.AircraftKey)))
            return Rejected("移交通话仍在播放/停止确认中，请等待设备终态后复诵。");
        busy = true;
        try
        {
            token.ThrowIfCancellationRequested();
            LastPilotRouting = _speechRouter.Route(text);
            var routed = provider is null
                ? byCallsign ? sessions.SendPilotMessageByCallsign(text) : sessions.SendPilotMessageByAircraftKey(key!, text)
                : byCallsign
                    ? await sessions.SendPilotMessageByCallsignWithAiCandidateAsync(text, provider, providerTimeout: providerTimeout, cancellationToken: token)
                    : await sessions.SendPilotMessageByAircraftKeyWithAiCandidateAsync(key!, text, provider, providerTimeout: providerTimeout, cancellationToken: token);
            var clearance = await sessions.GenerateCurrentClearancePhraseologyAsync(routed, token, currentSelection);
            speech?.Publish(routed, clearance);
            if (routed.Response is { } response && !string.IsNullOrWhiteSpace(response.Text))
            {
                LastInstructionCards = AtcInstructionExtractor.Extract(response.Text);
                _instructionMonitor.UpdateInstruction(response.Text, DateTimeOffset.UtcNow);
            }
            return new(routed, clearance);
        }
        finally { busy = false; }
    }
    public async Task<HostClearanceAttempt> TryAutomaticLandingAsync(string key, ActiveFlightPlan plan,
        SimulatorFinalRunway runway, Func<bool> stillCurrent, CancellationToken token=default)
    {
        if (busy || speech?.BlocksHandoff(key)==true) return new(HostClearanceAttemptStatus.NotApplicable);
        busy=true;
        try
        {
            var result=await sessions.GenerateAutomaticLandingAsync(key,plan,runway,stillCurrent,token);
            speech?.PublishAutomaticClearance(key,plan,result);
            return result;
        }
        finally { busy=false; }
    }

    public async Task<HostClearanceAttempt> TryAutomaticDescentAsync(string key, ActiveFlightPlan plan,
        Func<bool> stillCurrent, CancellationToken token = default)
    {
        if (busy || speech?.BlocksHandoff(key) == true) return new(HostClearanceAttemptStatus.NotApplicable);
        busy = true;
        try
        {
            var result = await sessions.GenerateAutomaticDescentAsync(key, plan, stillCurrent, token);
            speech?.PublishAutomaticClearance(key, plan, result);
            return result;
        }
        finally { busy = false; }
    }
}

/// <summary>Explicit opt-in only; no configuration file, credential or implicit
/// environment switch can enable the accepted 2-5 live Bridge composition.</summary>
public static class HostStartupOptions
{
    public const string LiveV2Flag = "--enable-live-v2-handoff";
    public const string GroundHandoffNotice = "地面阶段（on_ground）自动换频仍禁止；真实 COM 待电脑验证。";
    public static bool EnableLiveBridgeRadioHandoff(IEnumerable<string> args) =>
        args.Contains(LiveV2Flag, StringComparer.Ordinal);
}
