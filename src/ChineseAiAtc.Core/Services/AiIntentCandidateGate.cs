using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic safety gate for AI-proposed ATC intents. The AI may only fill an intent
/// that the ordinary parser could not identify. Candidate fields are validated against
/// the existing request but are never copied into it, and the gate never issues a clearance.
/// </summary>
public static class AiIntentCandidateGate
{
    public const double MinimumConfidence = 0.8;
    public static readonly TimeSpan DefaultProviderTimeout = TimeSpan.FromSeconds(3);
    public static readonly TimeSpan MaximumProviderTimeout = TimeSpan.FromSeconds(30);

    private const int MaximumProviderIdLength = 64;
    private const int MaximumCandidateCallsignLength = 64;
    private const int MaximumCandidateRunwayLength = 16;
    private const int MaximumCandidateRouteLength = 256;

    /// <summary>
    /// Tests a candidate and returns an auditable evaluation. A non-accepted evaluation
    /// leaves the deterministic request untouched.
    /// </summary>
    public static AiIntentCandidateEvaluation Evaluate(
        AtcRequest request,
        AiIntentCandidate? candidate,
        string? providerId = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var normalizedProviderId = NormalizeProviderId(providerId);

        if (request.UntrustedFields.Count > 0)
            return Evaluation(AiIntentCandidateStatus.RejectedUntrustedInput, AtcIntent.Unknown, normalizedProviderId);

        if (request.Intent != AtcIntent.Unknown)
            return Evaluation(AiIntentCandidateStatus.NotNeeded, request.Intent, normalizedProviderId);

        if (candidate is null)
            return Evaluation(AiIntentCandidateStatus.NoCandidate, AtcIntent.Unknown, normalizedProviderId);

        var confidence = candidate.Confidence;
        var validConfidence = double.IsFinite(confidence) && confidence is >= 0 and <= 1;
        var proposedConfidence = validConfidence ? confidence : (double?)null;

        var validIntent = Enum.IsDefined(candidate.Intent) && candidate.Intent is not (AtcIntent.Unknown or AtcIntent.ControllerDescent);
        var proposedIntent = validIntent ? candidate.Intent : AtcIntent.Unknown;
        if (!validIntent)
        {
            return Evaluation(
                AiIntentCandidateStatus.RejectedInvalidIntent,
                AtcIntent.Unknown,
                normalizedProviderId,
                AtcIntent.Unknown,
                proposedConfidence);
        }

        if (!validConfidence)
        {
            return Evaluation(
                AiIntentCandidateStatus.RejectedInvalidValue,
                AtcIntent.Unknown,
                normalizedProviderId,
                proposedIntent,
                null);
        }

        if (confidence < MinimumConfidence)
        {
            return Evaluation(
                AiIntentCandidateStatus.RejectedLowConfidence,
                AtcIntent.Unknown,
                normalizedProviderId,
                proposedIntent,
                proposedConfidence);
        }

        if (!HasValidValues(candidate, out var callsign, out var runway, out var route))
        {
            return Evaluation(
                AiIntentCandidateStatus.RejectedInvalidValue,
                AtcIntent.Unknown,
                normalizedProviderId,
                proposedIntent,
                proposedConfidence);
        }

        if (callsign is not null
            && !string.Equals(callsign, "未知呼号", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(callsign, "UNKNOWN", StringComparison.OrdinalIgnoreCase)
            && !CallsignsMatch(callsign, request.Callsign))
        {
            return Evaluation(
                AiIntentCandidateStatus.RejectedCallsignMismatch,
                AtcIntent.Unknown,
                normalizedProviderId,
                proposedIntent,
                proposedConfidence);
        }

        var conflictingFields = ConflictingFields(request, candidate, runway, route);
        if (conflictingFields.Count > 0)
        {
            return Evaluation(
                AiIntentCandidateStatus.RejectedConflictingField,
                AtcIntent.Unknown,
                normalizedProviderId,
                proposedIntent,
                proposedConfidence) with
            {
                ConflictingFields = conflictingFields
            };
        }

        if (IsReportIntentWithoutDeterministicValue(proposedIntent, request))
        {
            return Evaluation(
                AiIntentCandidateStatus.RejectedMissingReportedValue,
                AtcIntent.Unknown,
                normalizedProviderId,
                proposedIntent,
                proposedConfidence);
        }

        return Evaluation(
            AiIntentCandidateStatus.Accepted,
            proposedIntent,
            normalizedProviderId,
            proposedIntent,
            proposedConfidence);
    }

    /// <summary>
    /// Applies only an accepted intent. Candidate altitude, speed, heading, runway and route
    /// are never copied; those values remain owned by the deterministic parser and aircraft state.
    /// </summary>
    public static AtcRequest Apply(AtcRequest request, AiIntentCandidateEvaluation evaluation)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(evaluation);

        if (evaluation.Status != AiIntentCandidateStatus.Accepted)
            return request;

        return request with
        {
            Intent = evaluation.EffectiveIntent,
            Confidence = evaluation.ProposedConfidence ?? request.Confidence
        };
    }

    public static AiIntentCandidateEvaluation ProviderFailed(string? providerId) =>
        Evaluation(AiIntentCandidateStatus.ProviderFailed, AtcIntent.Unknown, providerId);

    public static AiIntentCandidateEvaluation ProviderTimedOut(string? providerId) =>
        Evaluation(AiIntentCandidateStatus.ProviderTimedOut, AtcIntent.Unknown, providerId);

    public static string NormalizeProviderId(string? providerId)
    {
        var value = providerId?.Trim();
        if (string.IsNullOrWhiteSpace(value))
            return "unknown";

        return value.Length <= MaximumProviderIdLength
            ? value
            : value[..MaximumProviderIdLength];
    }

    public static string Describe(AiIntentCandidateEvaluation evaluation) =>
        Describe(evaluation, AtcPhraseologyLanguage.Chinese);

    public static string Describe(
        AiIntentCandidateEvaluation evaluation,
        AtcPhraseologyLanguage language)
    {
        ArgumentNullException.ThrowIfNull(evaluation);
        string Msg(string chinese, string english) =>
            language == AtcPhraseologyLanguage.English ? english : chinese;
        return evaluation.Status switch
        {
            AiIntentCandidateStatus.NotNeeded => Msg("确定性解析已识别意图，未咨询 AI。", "Deterministic parsing recognized the intent; AI was not consulted."),
            AiIntentCandidateStatus.Accepted => Msg($"AI 候选意图通过安全门并采用：{evaluation.EffectiveIntent}。", $"AI candidate intent passed the safety gate and was accepted: {evaluation.EffectiveIntent}."),
            AiIntentCandidateStatus.NoCandidate => Msg("AI 未返回可用候选意图，保持确定性结果。", "AI returned no usable candidate intent; deterministic result kept."),
            AiIntentCandidateStatus.RejectedInvalidIntent => Msg("AI 候选意图无效，已拒绝。", "AI candidate intent is invalid and was rejected."),
            AiIntentCandidateStatus.RejectedLowConfidence => Msg("AI 候选置信度不足，已拒绝。", "AI candidate confidence is too low and was rejected."),
            AiIntentCandidateStatus.RejectedInvalidValue => Msg("AI 候选字段值无效，已拒绝。", "AI candidate field value is invalid and was rejected."),
            AiIntentCandidateStatus.RejectedUntrustedInput => Msg("确定性解析标记了不可信字段，未采用 AI。", "Deterministic parsing flagged untrusted fields; AI was not used."),
            AiIntentCandidateStatus.RejectedCallsignMismatch => Msg("AI 候选呼号与当前会话不一致，已拒绝。", "AI candidate callsign does not match this session and was rejected."),
            AiIntentCandidateStatus.RejectedConflictingField => Msg("AI 候选字段与确定性解析冲突，已拒绝。", "AI candidate field conflicts with deterministic parsing and was rejected."),
            AiIntentCandidateStatus.RejectedMissingReportedValue => Msg("报告类意图缺少确定性报告值，已拒绝。", "A report intent is missing its deterministic reported value and was rejected."),
            AiIntentCandidateStatus.ProviderFailed => Msg("AI 候选服务失败，已回退到确定性结果。", "AI candidate service failed; fell back to the deterministic result."),
            AiIntentCandidateStatus.ProviderTimedOut => Msg("AI 候选服务超时，已回退到确定性结果。", "AI candidate service timed out; fell back to the deterministic result."),
            _ => Msg("AI 候选评估状态未知，已回退到确定性结果。", "AI candidate evaluation state is unknown; fell back to the deterministic result.")
        };
    }

    private static AiIntentCandidateEvaluation Evaluation(
        AiIntentCandidateStatus status,
        AtcIntent effectiveIntent,
        string? providerId,
        AtcIntent proposedIntent = AtcIntent.Unknown,
        double? proposedConfidence = null) =>
        new()
        {
            Status = status,
            EffectiveIntent = effectiveIntent,
            ProposedIntent = proposedIntent,
            ProposedConfidence = proposedConfidence,
            ProviderId = NormalizeProviderId(providerId)
        };

    private static bool HasValidValues(
        AiIntentCandidate candidate,
        out string? callsign,
        out string? runway,
        out string? route)
    {
        callsign = NormalizeText(candidate.Callsign);
        runway = NormalizeText(candidate.Runway);
        route = NormalizeText(candidate.Route);

        return (callsign is null
                || (callsign.Length <= MaximumCandidateCallsignLength
                    && callsign.All(character =>
                        char.IsLetterOrDigit(character) || character is ' ' or '-')))
            && (runway is null
                || (runway.Length <= MaximumCandidateRunwayLength
                    && IsValidRunwayDesignator(runway)))
            && (route is null
                || (route.Length <= MaximumCandidateRouteLength
                    && route.All(character =>
                        char.IsLetterOrDigit(character)
                        || character is ' ' or '-' or '/' or '.')))
            && (candidate.AltitudeFeet is null or >= 0 and <= 100_000)
            && (candidate.SpeedKnots is null or >= 0 and <= 999)
            && (candidate.HeadingDegrees is null or >= 0 and <= 359);
    }

    private static IReadOnlyList<AtcParsedField> ConflictingFields(
        AtcRequest request,
        AiIntentCandidate candidate,
        string? runway,
        string? route)
    {
        var fields = new List<AtcParsedField>();
        if (request.ReportedAltitudeFeet is { } altitude
            && candidate.AltitudeFeet is { } candidateAltitude
            && altitude != candidateAltitude)
            fields.Add(AtcParsedField.Altitude);

        if (request.ReportedSpeedKnots is { } speed
            && candidate.SpeedKnots is { } candidateSpeed
            && speed != candidateSpeed)
            fields.Add(AtcParsedField.Speed);

        if (request.ReportedHeadingDegrees is { } heading
            && candidate.HeadingDegrees is { } candidateHeading
            && heading != candidateHeading)
            fields.Add(AtcParsedField.Heading);

        var requestRunway = NormalizeText(request.ReportedRunway);
        if (requestRunway is not null
            && runway is not null
            && !string.Equals(requestRunway, runway, StringComparison.OrdinalIgnoreCase))
            fields.Add(AtcParsedField.Runway);

        var requestRoute = NormalizeText(request.ReportedRoute);
        if (requestRoute is not null
            && route is not null
            && !string.Equals(requestRoute, route, StringComparison.OrdinalIgnoreCase))
            fields.Add(AtcParsedField.Route);

        return fields;
    }

    private static bool IsValidRunwayDesignator(string runway)
    {
        var value = runway.Trim().ToUpperInvariant();
        if (value.Length is not (2 or 3))
            return false;
        if (!int.TryParse(value[..2], out var number) || number is < 1 or > 36)
            return false;
        return value.Length == 2 || value[2] is 'L' or 'R' or 'C';
    }

    private static bool IsReportIntentWithoutDeterministicValue(AtcIntent intent, AtcRequest request) =>
        intent switch
        {
            AtcIntent.ReportAltitude => request.ReportedAltitudeFeet is null,
            AtcIntent.ReportSpeed => request.ReportedSpeedKnots is null,
            AtcIntent.ReportHeading => request.ReportedHeadingDegrees is null,
            _ => false
        };

    private static bool CallsignsMatch(string left, string right)
    {
        if (AirlineCallsignCatalog.TryNormalizeCallsign(left, out var leftKey)
            && AirlineCallsignCatalog.TryNormalizeCallsign(right, out var rightKey))
            return string.Equals(leftKey, rightKey, StringComparison.Ordinal);

        return string.Equals(
            CompactCallsign(left),
            CompactCallsign(right),
            StringComparison.OrdinalIgnoreCase);
    }

    private static string CompactCallsign(string value) =>
        string.Concat(value.Where(character => !char.IsWhiteSpace(character)));

    private static string? NormalizeText(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }
}
