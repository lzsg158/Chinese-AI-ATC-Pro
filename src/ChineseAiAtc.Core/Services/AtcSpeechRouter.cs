using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 确定性的飞行员话音路由器（移植 OpenFrequency core/atc_intent_router.py 的规则段，MIT）。
/// 不含 LLM 语义解析：复杂或高风险语句只给出 Escalate，由上层决定是否调用模型。
/// </summary>
public sealed class AtcSpeechRouter
{
    private sealed record SimpleRule(string Intent, Regex Pattern, string Normalized);

    private const RegexOptions Opts =
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

    private static readonly SimpleRule[] Rules =
    [
        new("request_taxi", new Regex(@"\b(request|ready for)\s+(taxi|taxiing)\b", Opts),
            "Pilot requests taxi instructions."),
        new("request_pushback", new Regex(@"\b(request|ready for)\s+(pushback|push back)\b", Opts),
            "Pilot requests pushback clearance."),
        new("request_ifr_clearance", new Regex(@"\b(request|ready for)\s+(ifr )?(clearance|clearance delivery)\b", Opts),
            "Pilot requests IFR clearance."),
        new("ready_departure", new Regex(@"\bready\b.*\b(departure|takeoff)\b|\bholding short\b", Opts),
            "Pilot is ready for departure."),
        new("with_atis", new Regex(@"\bwith information\b|\bwith atis\b", Opts),
            "Pilot checks in with ATIS information received."),
        new("say_again", new Regex(@"\b(say again|repeat|radio check|unreadable)\b", Opts),
            "Pilot requests the last transmission again."),
        new("request_descent", new Regex(@"\brequest\b.*\bdescent\b|\brequest lower\b", Opts),
            "Pilot requests descent."),
        new("request_climb", new Regex(@"\brequest\b.*\bclimb\b|\brequest higher\b", Opts),
            "Pilot requests climb."),
        new("initial_checkin", new Regex(@"\b(?:passing|climbing|descending|level|with you)\b", Opts),
            "Pilot checks in with current altitude or climb/descent status."),
        new("readback_ack", new Regex(
            @"\b(?:squawk|heading|climb and maintain|descend and maintain|maintain|hold short|line up and wait|cleared for takeoff|cleared to)\b",
            Opts), "Pilot reads back the last instruction."),
    ];

    private static readonly Regex[] ComplexPatterns =
    [
        new(@"\bmayday\b|\bpan[\s-]?pan\b|\bemergency\b", Opts),
        new(@"\bgo around\b|\bgoing around\b|\bmissed approach\b", Opts),
        new(@"\bunable\b|\bcannot comply\b", Opts),
        new(@"\brequest deviation\b|\bweather deviation\b", Opts),
        new(@"\brequest holding\b|\bhold\b.*\bat\b", Opts),
        new(@"\balternate\b|\bdivert\b", Opts),
        new(@"\bengine\b.*\bfire\b|\bfailure\b|\bhydraulic\b|\belectrical\b", Opts),
    ];

    /// <summary>规则优先：先判复杂语句（升级），再判简单语句（归一化），都不中则请重说。</summary>
    public AtcRoutingResult Route(string? text)
    {
        string trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return new AtcRoutingResult { Mode = AtcRouterMode.Clarify, Reply = "Say again." };
        }

        foreach (Regex complex in ComplexPatterns)
        {
            if (complex.IsMatch(trimmed))
            {
                return new AtcRoutingResult
                {
                    Mode = AtcRouterMode.Escalate,
                    Intent = "complex_request",
                    NormalizedText = trimmed,
                    Reason = "complex_phrase_detected"
                };
            }
        }

        foreach (SimpleRule rule in Rules)
        {
            if (rule.Pattern.IsMatch(trimmed))
            {
                return new AtcRoutingResult
                {
                    Mode = AtcRouterMode.Normalized,
                    Intent = rule.Intent,
                    NormalizedText = rule.Normalized,
                    Confidence = 0.95,
                    Entities = ExtractEntities(trimmed, rule.Intent)
                };
            }
        }

        return new AtcRoutingResult
        {
            Mode = AtcRouterMode.Clarify,
            Intent = "unknown",
            Reply = "Transmission unreadable, say again."
        };
    }

    private static AtcRouterEntities ExtractEntities(string text, string intent)
    {
        string? atis = null;
        string? altitude = null;
        string? runway = null;

        Match info = Regex.Match(text, @"\b(?:information|atis)\s+([A-Z])\b", Opts);
        if (info.Success)
        {
            atis = info.Groups[1].Value.ToUpperInvariant();
        }

        Match alt = Regex.Match(text,
            @"\b(?:passing|climbing(?: to)?|descending(?: to)?|maintain|flight level|fl)\s+(\d{2,5})\b", Opts);
        if (alt.Success)
        {
            altitude = alt.Groups[1].Value;
        }

        Match rwy = Regex.Match(text, @"\brunway\s+(\d{1,2}[LRC]?)\b", Opts);
        if (rwy.Success)
        {
            runway = rwy.Groups[1].Value.ToUpperInvariant();
        }

        bool holdShort = intent == "readback_ack"
            && text.Contains("hold short", StringComparison.OrdinalIgnoreCase);

        return new AtcRouterEntities
        {
            Atis = atis,
            Altitude = altitude,
            Runway = runway,
            HoldShort = holdShort
        };
    }
}
