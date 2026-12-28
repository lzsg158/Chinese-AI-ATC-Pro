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

        var parsed = _parser.Parse(pilotReadback ?? string.Empty);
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
                parsed.UntrustedFields.Count > 0
                || (instruction.Runway is null && parsed.ReportedRunway is not null)
                || (instruction.TaxiRoute is null && fields.Route is not null)
                || (instruction.HoldShortPoint is null && fields.Hold is not null)
                ? "不明确或冲突" : fields.Type, mismatches);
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

        var left = field == ReadbackField.TaxiRoute ? ClearanceReadbackFields.NormalizeRoute(expected) : NormalizeToken(expected);
        var right = field == ReadbackField.TaxiRoute ? ClearanceReadbackFields.NormalizeRoute(actual) : NormalizeToken(actual);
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
