using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Verifies a pilot readback against the protected fields of one pending controller instruction.
/// This service verifies text only; it does not issue or approve operational clearances.
/// </summary>
public sealed class ReadbackVerifier
{
    private readonly AtcIntentParser _parser;

    public ReadbackVerifier(AtcIntentParser? parser = null)
    {
        _parser = parser ?? new AtcIntentParser();
    }

    public ReadbackVerificationResult Verify(ReadbackInstruction? instruction, string? pilotReadback)
    {
        if (instruction is null)
        {
            return new ReadbackVerificationResult
            {
                Status = ReadbackStatus.NoPendingInstruction
            };
        }

        // A route can contain tokens that look like airline callsigns. Protect
        // the explicit route clause separately; never use it to infer identity.
        var parseText = pilotReadback ?? string.Empty;
        if (instruction.ClearanceScenario == AtcPhraseologyScenario.ClearanceInstruction)
            parseText = string.Join("，", System.Text.RegularExpressions.Regex.Split(parseText, "[，,。；;!?！？\\r\\n]+")
                .Where(clause => !System.Text.RegularExpressions.Regex.IsMatch(clause.Trim(),
                    @"^(?:目的地|经由|航路|应答机)")));
        var parsed = _parser.Parse(parseText);
        var departureAltitudeConflict = instruction.ClearanceScenario == AtcPhraseologyScenario.ClearanceInstruction
            && System.Text.RegularExpressions.Regex.Split(parseText, "[，,。；;!?！？\\r\\n]+")
                .Where(clause => clause.Contains("高度", StringComparison.Ordinal))
                .Any(clause => !System.Text.RegularExpressions.Regex.IsMatch(clause.Trim(),
                    @"^(?:初始高度|保持高度)\s*[０-９0-9零〇洞一幺二两三四五六七八九十百千万]+\s*(?:英尺|尺|米|公尺|ft|feet)$",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        var descentDirectionConflict = instruction.ClearanceScenario == AtcPhraseologyScenario.CenterInstruction
            && System.Text.RegularExpressions.Regex.Split(parseText, "[，,。；;!?！？\\r\\n]+")
                .Any(clause => clause.Contains("保持") || clause.Contains("上升")
                    || clause.Contains("爬升") || clause.Contains("报告高度")
                    || clause.Contains("飞行高度层") || clause.Contains("MAINTAIN", StringComparison.OrdinalIgnoreCase)
                    || clause.Contains("CLIMB", StringComparison.OrdinalIgnoreCase));
        var mismatches = new List<ReadbackMismatch>();

        CompareCallsign(instruction.Callsign, parsed.Callsign, mismatches);

        if (instruction.Runway is not null)
            CompareText(ReadbackField.Runway, instruction.Runway, parsed.ReportedRunway, mismatches);

        if (instruction.AltitudeFeet is not null)
            CompareNumber(ReadbackField.Altitude, instruction.AltitudeFeet.Value, parsed.ReportedAltitudeFeet, mismatches);

        if (instruction.HeadingDegrees is not null)
            CompareNumber(ReadbackField.Heading, instruction.HeadingDegrees.Value, parsed.ReportedHeadingDegrees, mismatches);

        if (instruction.SpeedKnots is not null)
            CompareNumber(ReadbackField.Speed, instruction.SpeedKnots.Value, parsed.ReportedSpeedKnots, mismatches);

        if (instruction.ClearanceScenario is not null)
        {
            var fields = ClearanceReadbackFields.Parse(pilotReadback);
            CompareText(ReadbackField.ClearanceType,
                ClearanceReadbackFields.TypeName(instruction.ClearanceScenario) ?? "未知许可",
                parsed.UntrustedFields.Count > 0 || departureAltitudeConflict || descentDirectionConflict
                || (instruction.ClearanceScenario == AtcPhraseologyScenario.CenterInstruction
                    && (parsed.ReportedHeadingDegrees is not null || parsed.ReportedSpeedKnots is not null))
                || (instruction.Runway is null && parsed.ReportedRunway is not null)
                || (instruction.TaxiRoute is null && fields.Route is not null)
                || (instruction.HoldShortPoint is null && fields.Hold is not null)
                || (instruction.Destination is null && fields.Destination is not null)
                || (instruction.DepartureRoute is null && fields.DepartureRoute is not null)
                || (instruction.Squawk is null && fields.Squawk is not null)
                ? "不明确或冲突" : fields.Type, mismatches);
            if (instruction.Destination is not null)
                CompareText(ReadbackField.Destination, instruction.Destination, fields.Destination, mismatches);
            if (instruction.DepartureRoute is not null)
                CompareText(ReadbackField.DepartureRoute, instruction.DepartureRoute, fields.DepartureRoute, mismatches);
            if (instruction.Squawk is not null)
                CompareText(ReadbackField.Squawk, instruction.Squawk, fields.Squawk, mismatches);
            if (instruction.TaxiRoute is not null)
                CompareText(ReadbackField.TaxiRoute, instruction.TaxiRoute, fields.Route, mismatches);
            if (instruction.HoldShortPoint is not null)
                CompareText(ReadbackField.HoldShortPoint, instruction.HoldShortPoint, fields.Hold, mismatches);
        }

        var hasWrongValue = mismatches.Any(item => !item.IsMissing);
        var status = hasWrongValue
            ? ReadbackStatus.Incorrect
            : mismatches.Count > 0
                ? ReadbackStatus.Incomplete
                : ReadbackStatus.Correct;

        return new ReadbackVerificationResult
        {
            InstructionId = instruction.Id,
            Status = status,
            Mismatches = mismatches.AsReadOnly()
        };
    }

    private static void CompareCallsign(
        string expected,
        string actual,
        ICollection<ReadbackMismatch> mismatches)
    {
        var normalizedExpected = NormalizeCallsign(expected);
        var normalizedActual = NormalizeCallsign(actual);

        if (string.IsNullOrWhiteSpace(normalizedActual) || normalizedActual == NormalizeCallsign("未知呼号"))
        {
            mismatches.Add(new ReadbackMismatch(ReadbackField.Callsign, expected, null, true));
            return;
        }

        if (!string.Equals(normalizedExpected, normalizedActual, StringComparison.OrdinalIgnoreCase))
            mismatches.Add(new ReadbackMismatch(ReadbackField.Callsign, expected, actual, false));
    }

    private static void CompareText(
        ReadbackField field,
        string expected,
        string? actual,
        ICollection<ReadbackMismatch> mismatches)
    {
        if (string.IsNullOrWhiteSpace(actual))
        {
            mismatches.Add(new ReadbackMismatch(field, expected, null, true));
            return;
        }

        var left = field is ReadbackField.TaxiRoute or ReadbackField.DepartureRoute ? ClearanceReadbackFields.NormalizeRoute(expected) : NormalizeToken(expected);
        var right = field is ReadbackField.TaxiRoute or ReadbackField.DepartureRoute ? ClearanceReadbackFields.NormalizeRoute(actual) : NormalizeToken(actual);
        if (!string.Equals(left, right, StringComparison.OrdinalIgnoreCase))
            mismatches.Add(new ReadbackMismatch(field, expected, actual, false));
    }

    private static void CompareNumber(
        ReadbackField field,
        int expected,
        int? actual,
        ICollection<ReadbackMismatch> mismatches)
    {
        if (actual is null)
        {
            mismatches.Add(new ReadbackMismatch(field, expected.ToString(), null, true));
            return;
        }

        if (actual.Value != expected)
            mismatches.Add(new ReadbackMismatch(field, expected.ToString(), actual.Value.ToString(), false));
    }

    private static string NormalizeCallsign(string value)
    {
        if (AirlineCallsignCatalog.TryNormalizeCallsign(value, out var canonical))
            return canonical;

        return NormalizeToken(value).ToUpperInvariant();
    }

    private static string NormalizeToken(string value) =>
        string.Concat(value.Where(character => !char.IsWhiteSpace(character)));
}
