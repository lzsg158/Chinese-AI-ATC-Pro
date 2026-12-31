using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Builds deterministic correction phraseology from a ReadbackVerifier result.
/// It never edits the clearance or changes the pending instruction.
/// </summary>
public sealed class ReadbackCorrectionBuilder
{
    public ReadbackCorrectionResult Build(
        ReadbackInstruction? instruction,
        ReadbackVerificationResult verification,
        AtcPhraseologyLanguage language = AtcPhraseologyLanguage.Chinese)
    {
        ArgumentNullException.ThrowIfNull(verification);
        if (!Enum.IsDefined(language))
            throw new ArgumentOutOfRangeException(nameof(language));

        if (verification.Status == ReadbackStatus.NoPendingInstruction && instruction is null)
        {
            return new ReadbackCorrectionResult
            {
                InstructionId = verification.InstructionId,
                Status = ReadbackCorrectionStatus.NoPendingInstruction,
                Language = language
            };
        }

        if (instruction is null)
            return Invalid(
                verification.InstructionId ?? string.Empty,
                Message(language,
                    "当前没有可用于核验纠错结果的原始指令。",
                    "No original instruction is available for verification and correction."),
                language);

        if (verification.Status == ReadbackStatus.NoPendingInstruction)
            return Invalid(
                instruction.Id,
                Message(language,
                    "核验状态与当前待复诵指令不一致。",
                    "The verification status does not match the pending readback instruction."),
                language);

        if (!string.Equals(instruction.Id, verification.InstructionId, StringComparison.Ordinal))
            return Invalid(
                instruction.Id,
                Message(language,
                    "复诵核验结果与当前待复诵指令不匹配。",
                    "The readback verification result does not match the pending instruction."),
                language);

        if (verification.Mismatches is null)
            return Invalid(
                instruction.Id,
                Message(language,
                    "复诵核验结果缺少字段列表。",
                    "The readback verification result is missing its mismatch list."),
                language);

        if (verification.Status == ReadbackStatus.Correct)
        {
            return verification.Mismatches.Count == 0
                ? new ReadbackCorrectionResult
                {
                    InstructionId = instruction.Id,
                    Status = ReadbackCorrectionStatus.NoCorrectionRequired,
                    Language = language,
                    Text = Message(language, "复诵正确。", "Readback correct.")
                }
                : Invalid(
                    instruction.Id,
                    Message(language,
                        "正确复诵结果包含不一致字段，不能生成纠错话术。",
                        "A correct readback result contains mismatches; correction phraseology cannot be generated."),
                    language);
        }

        if (verification.Status is not (ReadbackStatus.Incorrect or ReadbackStatus.Incomplete)
            || verification.Mismatches.Count == 0)
            return Invalid(
                instruction.Id,
                Message(language,
                    "复诵核验结果不完整，不能生成纠错话术。",
                    "The readback verification result is incomplete; correction phraseology cannot be generated."),
                language);

        if (verification.Mismatches.Any(mismatch => mismatch is null)
            || verification.Mismatches.Select(mismatch => mismatch.Field).Distinct().Count() != verification.Mismatches.Count)
            return Invalid(
                instruction.Id,
                Message(language,
                    "复诵核验结果包含空项或重复字段，已阻止生成纠错话术。",
                    "The readback verification result contains an empty or duplicate field; correction phraseology was blocked."),
                language);

        if (verification.Status == ReadbackStatus.Incorrect
            && !verification.Mismatches.Any(mismatch => !mismatch.IsMissing))
            return Invalid(
                instruction.Id,
                Message(language,
                    "错误复诵状态没有对应的错误值，已阻止生成纠错话术。",
                    "An incorrect readback status has no incorrect value; correction phraseology was blocked."),
                language);

        if (verification.Status == ReadbackStatus.Incomplete
            && verification.Mismatches.Any(mismatch => !mismatch.IsMissing))
            return Invalid(
                instruction.Id,
                Message(language,
                    "不完整复诵状态包含错误值，已阻止生成纠错话术。",
                    "An incomplete readback status contains an incorrect value; correction phraseology was blocked."),
                language);

        var clauses = new List<string>();
        foreach (var mismatch in verification.Mismatches)
        {
            if (string.IsNullOrWhiteSpace(mismatch.Expected)
                || !TryGetExpectedValue(instruction, mismatch.Field, out var expected)
                || !string.Equals(Normalize(expected), Normalize(mismatch.Expected), StringComparison.OrdinalIgnoreCase)
                || !IsConsistentMismatch(mismatch, expected))
                return Invalid(
                    instruction.Id,
                    Message(language,
                        "复诵核验字段与原始管制指令不一致，已阻止生成纠错话术。",
                        "The verified readback field does not match the original instruction; correction phraseology was blocked."),
                    language);

            clauses.Add(BuildClause(mismatch, expected, language));
        }

        var english = language == AtcPhraseologyLanguage.English;
        var prefix = verification.Mismatches.Any(item => item.Field == ReadbackField.Callsign)
            ? string.Empty
            : english
                ? $"{instruction.Callsign.Trim()}, "
                : $"{instruction.Callsign}，";
        var text = prefix
            + string.Join(english ? "; " : "；", clauses)
            + (english ? ". Read back the full instruction again." : "。请重新完整复诵。");

        return new ReadbackCorrectionResult
        {
            InstructionId = instruction.Id,
            Status = ReadbackCorrectionStatus.CorrectionRequired,
            Language = language,
            Mismatches = verification.Mismatches.ToArray(),
            Text = text
        };
    }

    private static string Message(
        AtcPhraseologyLanguage language, string chinese, string english) =>
        language == AtcPhraseologyLanguage.English ? english : chinese;

    private static bool IsConsistentMismatch(ReadbackMismatch mismatch, string expected)
    {
        if (mismatch.IsMissing)
            return mismatch.Actual is null;

        if (string.IsNullOrWhiteSpace(mismatch.Actual))
            return false;

        return mismatch.Field switch
        {
            ReadbackField.Callsign or ReadbackField.ClearanceType or ReadbackField.HoldShortPoint or ReadbackField.Destination or ReadbackField.Squawk =>
                !string.Equals(Normalize(expected), Normalize(mismatch.Actual), StringComparison.OrdinalIgnoreCase),
            ReadbackField.TaxiRoute or ReadbackField.DepartureRoute =>
                ClearanceReadbackFields.NormalizeRoute(expected) != ClearanceReadbackFields.NormalizeRoute(mismatch.Actual),
            ReadbackField.Runway =>
                IsValidRunwayToken(expected)
                && IsValidRunwayToken(mismatch.Actual)
                && !string.Equals(Normalize(expected), Normalize(mismatch.Actual), StringComparison.OrdinalIgnoreCase),
            ReadbackField.Altitude =>
                int.TryParse(expected, NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedAltitude)
                && int.TryParse(mismatch.Actual, NumberStyles.Integer, CultureInfo.InvariantCulture, out var actualAltitude)
                && actualAltitude is >= 0 and <= 100000
                && expectedAltitude != actualAltitude,
            ReadbackField.Heading =>
                int.TryParse(expected, NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedHeading)
                && int.TryParse(mismatch.Actual, NumberStyles.Integer, CultureInfo.InvariantCulture, out var actualHeading)
                && actualHeading is >= 0 and <= 359
                && expectedHeading != actualHeading,
            ReadbackField.Speed =>
                int.TryParse(expected, NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedSpeed)
                && int.TryParse(mismatch.Actual, NumberStyles.Integer, CultureInfo.InvariantCulture, out var actualSpeed)
                && actualSpeed is >= 1 and <= 999
                && expectedSpeed != actualSpeed,
            _ => false
        };
    }

    private static bool IsValidRunwayToken(string runway)
    {
        var value = runway.Trim().ToUpperInvariant();
        if (value.Length == 0)
            return false;

        var hasSuffix = value[^1] is 'L' or 'R' or 'C';
        var number = hasSuffix ? value[..^1] : value;
        return number.Length is 1 or 2
            && number.All(char.IsDigit)
            && int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var runwayNumber)
            && runwayNumber is >= 1 and <= 36;
    }

    private static string BuildClause(
        ReadbackMismatch mismatch,
        string expected,
        AtcPhraseologyLanguage language)
    {
        if (language == AtcPhraseologyLanguage.English)
            return BuildEnglishClause(mismatch, expected);

        var fieldName = mismatch.Field switch
        {
            ReadbackField.Callsign => "呼号",
            ReadbackField.Runway => "跑道",
            ReadbackField.Altitude => "高度",
            ReadbackField.Heading => "航向",
            ReadbackField.Speed => "速度",
            ReadbackField.ClearanceType => "许可类型",
            ReadbackField.TaxiRoute => "滑行道",
            ReadbackField.HoldShortPoint => "等待点",
            ReadbackField.Destination => "目的地",
            ReadbackField.DepartureRoute => "航路",
            ReadbackField.Squawk => "应答机编码",
            _ => throw new ArgumentOutOfRangeException(nameof(mismatch))
        };

        var expectedText = mismatch.Field switch
        {
            ReadbackField.Callsign => expected,
            ReadbackField.Runway => FormatRunway(expected, language),
            ReadbackField.Altitude => $"{expected}英尺",
            ReadbackField.Heading => $"{int.Parse(expected, CultureInfo.InvariantCulture):000}度",
            ReadbackField.Speed => $"{expected}节",
            _ => expected
        };

        if (mismatch.IsMissing)
            return mismatch.Field == ReadbackField.Callsign
                ? $"呼号未复诵，正确呼号为{expectedText}"
                : $"未复诵{fieldName}，应为{expectedText}";

        var actualText = mismatch.Actual is null || mismatch.Field is ReadbackField.ClearanceType or ReadbackField.TaxiRoute or ReadbackField.HoldShortPoint or ReadbackField.Destination or ReadbackField.DepartureRoute or ReadbackField.Squawk
            ? string.Empty
            : mismatch.Field switch
            {
                ReadbackField.Runway => $"，你复诵的是{FormatRunway(mismatch.Actual, language)}",
                ReadbackField.Altitude => $"，你复诵的是{mismatch.Actual}英尺",
                ReadbackField.Heading => $"，你复诵的是{int.Parse(mismatch.Actual, CultureInfo.InvariantCulture):000}度",
                ReadbackField.Speed => $"，你复诵的是{mismatch.Actual}节",
                _ => $"，你复诵的是{mismatch.Actual}"
            };

        return mismatch.Field == ReadbackField.Callsign
            ? $"呼号复诵不正确，正确呼号为{expectedText}{actualText}"
            : $"{fieldName}复诵不正确，应为{expectedText}{actualText}";
    }

    private static string BuildEnglishClause(ReadbackMismatch mismatch, string expected)
    {
        var fieldName = mismatch.Field switch
        {
            ReadbackField.Callsign => "callsign",
            ReadbackField.Runway => "runway",
            ReadbackField.Altitude => "altitude",
            ReadbackField.Heading => "heading",
            ReadbackField.Speed => "speed",
            ReadbackField.ClearanceType => "clearance type",
            ReadbackField.TaxiRoute => "taxi route",
            ReadbackField.HoldShortPoint => "hold-short point",
            ReadbackField.Destination => "destination",
            ReadbackField.DepartureRoute => "departure route",
            ReadbackField.Squawk => "squawk",
            _ => throw new ArgumentOutOfRangeException(nameof(mismatch))
        };

        var expectedText = mismatch.Field switch
        {
            ReadbackField.Callsign => expected,
            ReadbackField.Runway => FormatRunway(expected, AtcPhraseologyLanguage.English),
            ReadbackField.Altitude => $"{FormatNumber(expected)} feet",
            ReadbackField.Heading => $"heading {int.Parse(expected, CultureInfo.InvariantCulture):000}",
            ReadbackField.Speed => $"{expected} knots",
            _ => expected
        };

        if (mismatch.IsMissing)
            return mismatch.Field == ReadbackField.Callsign
                ? $"callsign not read back, expect {expectedText}"
                : $"{fieldName} not read back, expect {expectedText}";

        var actualText = mismatch.Actual is null || mismatch.Field is ReadbackField.ClearanceType or ReadbackField.TaxiRoute or ReadbackField.HoldShortPoint or ReadbackField.Destination or ReadbackField.DepartureRoute or ReadbackField.Squawk
            ? string.Empty
            : mismatch.Field switch
            {
                ReadbackField.Callsign => $", you read back {mismatch.Actual}",
                ReadbackField.Runway =>
                    $", you read back {FormatRunway(mismatch.Actual, AtcPhraseologyLanguage.English)}",
                ReadbackField.Altitude => $", you read back {FormatNumber(mismatch.Actual)} feet",
                ReadbackField.Heading =>
                    $", you read back heading {int.Parse(mismatch.Actual, CultureInfo.InvariantCulture):000}",
                ReadbackField.Speed => $", you read back {mismatch.Actual} knots",
                _ => $", you read back {mismatch.Actual}"
            };

        return mismatch.Field == ReadbackField.Callsign
            ? $"callsign readback incorrect, expect {expectedText}{actualText}"
            : $"{fieldName} readback incorrect, expect {expectedText}{actualText}";
    }

    private static string FormatNumber(string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number.ToString("0", CultureInfo.InvariantCulture)
            : value;

    private static bool TryGetExpectedValue(
        ReadbackInstruction instruction,
        ReadbackField field,
        out string expected)
    {
        expected = field switch
        {
            ReadbackField.Callsign => instruction.Callsign,
            ReadbackField.Runway => instruction.Runway ?? string.Empty,
            ReadbackField.Altitude => instruction.AltitudeFeet?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            ReadbackField.Heading => instruction.HeadingDegrees?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            ReadbackField.Speed => instruction.SpeedKnots?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            ReadbackField.ClearanceType => ClearanceReadbackFields.TypeName(instruction.ClearanceScenario) ?? string.Empty,
            ReadbackField.TaxiRoute => instruction.TaxiRoute ?? string.Empty,
            ReadbackField.HoldShortPoint => instruction.HoldShortPoint ?? string.Empty,
            ReadbackField.Destination => instruction.Destination ?? string.Empty,
            ReadbackField.DepartureRoute => instruction.DepartureRoute ?? string.Empty,
            ReadbackField.Squawk => instruction.Squawk ?? string.Empty,
            _ => string.Empty
        };

        return !string.IsNullOrWhiteSpace(expected);
    }

    private static string FormatRunway(string runway, AtcPhraseologyLanguage language)
    {
        var value = runway.Trim().ToUpperInvariant();
        if (value.Length > 1)
        {
            if (language == AtcPhraseologyLanguage.English)
            {
                var suffix = value[^1] switch
                {
                    'L' => " left",
                    'R' => " right",
                    'C' => " center",
                    _ => string.Empty
                };

                if (suffix.Length > 0)
                    return $"runway {value[..^1]}{suffix}";
            }
            else
            {
                var suffix = value[^1] switch
                {
                    'L' => "左",
                    'R' => "右",
                    'C' => "中",
                    _ => string.Empty
                };

                if (suffix.Length > 0)
                    return $"跑道{value[..^1]}{suffix}";
            }
        }

        return language == AtcPhraseologyLanguage.English
            ? $"runway {value}"
            : $"跑道{value}号";
    }

    private static string Normalize(string value) =>
        string.Concat(value.Where(character => !char.IsWhiteSpace(character)));

    private static ReadbackCorrectionResult Invalid(
        string instructionId,
        string text,
        AtcPhraseologyLanguage language) =>
        new()
        {
            InstructionId = instructionId,
            Status = ReadbackCorrectionStatus.InvalidVerification,
            Language = language,
            Text = text
        };
}
