using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Builds Chinese correction phraseology from a ReadbackVerifier result.
/// It never edits the clearance or changes the pending instruction.
/// </summary>
public sealed class ReadbackCorrectionBuilder
{
    public ReadbackCorrectionResult Build(
        ReadbackInstruction? instruction,
        ReadbackVerificationResult verification)
    {
        ArgumentNullException.ThrowIfNull(verification);

        if (verification.Status == ReadbackStatus.NoPendingInstruction || instruction is null)
        {
            return new ReadbackCorrectionResult
            {
                InstructionId = verification.InstructionId,
                Status = ReadbackCorrectionStatus.NoPendingInstruction
            };
        }

        if (!string.Equals(instruction.Id, verification.InstructionId, StringComparison.Ordinal))
            return Invalid(instruction.Id, "复诵核验结果与当前待复诵指令不匹配。");

        if (verification.Status == ReadbackStatus.Correct)
        {
            return verification.Mismatches.Count == 0
                ? new ReadbackCorrectionResult
                {
                    InstructionId = instruction.Id,
                    Status = ReadbackCorrectionStatus.NoCorrectionRequired,
                    Text = "复诵正确。"
                }
                : Invalid(instruction.Id, "正确复诵结果包含不一致字段，不能生成纠错话术。");
        }

        if (verification.Status is not (ReadbackStatus.Incorrect or ReadbackStatus.Incomplete)
            || verification.Mismatches.Count == 0)
            return Invalid(instruction.Id, "复诵核验结果不完整，不能生成纠错话术。");

        var clauses = new List<string>();
        foreach (var mismatch in verification.Mismatches)
        {
            if (!TryGetExpectedValue(instruction, mismatch.Field, out var expected)
                || !string.Equals(Normalize(expected), Normalize(mismatch.Expected), StringComparison.OrdinalIgnoreCase))
                return Invalid(instruction.Id, "复诵核验字段与原始管制指令不一致，已阻止生成纠错话术。");

            clauses.Add(BuildClause(mismatch, expected));
        }

        var prefix = verification.Mismatches.Any(item => item.Field == ReadbackField.Callsign)
            ? string.Empty
            : $"{instruction.Callsign}，";
        var text = prefix + string.Join("；", clauses) + "。请重新完整复诵。";

        return new ReadbackCorrectionResult
        {
            InstructionId = instruction.Id,
            Status = ReadbackCorrectionStatus.CorrectionRequired,
            Mismatches = verification.Mismatches.ToArray(),
            Text = text
        };
    }

    private static string BuildClause(ReadbackMismatch mismatch, string expected)
    {
        var fieldName = mismatch.Field switch
        {
            ReadbackField.Callsign => "呼号",
            ReadbackField.Runway => "跑道",
            ReadbackField.Altitude => "高度",
            ReadbackField.Heading => "航向",
            ReadbackField.Speed => "速度",
            _ => throw new ArgumentOutOfRangeException(nameof(mismatch))
        };

        var expectedText = mismatch.Field switch
        {
            ReadbackField.Callsign => expected,
            ReadbackField.Runway => FormatRunway(expected),
            ReadbackField.Altitude => $"{expected}英尺",
            ReadbackField.Heading => $"{int.Parse(expected, CultureInfo.InvariantCulture):000}度",
            ReadbackField.Speed => $"{expected}节",
            _ => expected
        };

        if (mismatch.IsMissing)
            return mismatch.Field == ReadbackField.Callsign
                ? $"呼号未复诵，正确呼号为{expectedText}"
                : $"未复诵{fieldName}，应为{expectedText}";

        var actualText = mismatch.Actual is null
            ? string.Empty
            : mismatch.Field switch
            {
                ReadbackField.Runway => $"，你复诵的是{FormatRunway(mismatch.Actual)}",
                ReadbackField.Altitude => $"，你复诵的是{mismatch.Actual}英尺",
                ReadbackField.Heading => $"，你复诵的是{int.Parse(mismatch.Actual, CultureInfo.InvariantCulture):000}度",
                ReadbackField.Speed => $"，你复诵的是{mismatch.Actual}节",
                _ => $"，你复诵的是{mismatch.Actual}"
            };

        return mismatch.Field == ReadbackField.Callsign
            ? $"呼号复诵不正确，正确呼号为{expectedText}{actualText}"
            : $"{fieldName}复诵不正确，应为{expectedText}{actualText}";
    }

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
            _ => string.Empty
        };

        return !string.IsNullOrWhiteSpace(expected);
    }

    private static string FormatRunway(string runway)
    {
        var value = runway.Trim().ToUpperInvariant();
        if (value.Length > 1)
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

        return $"跑道{value}号";
    }

    private static string Normalize(string value) =>
        string.Concat(value.Where(character => !char.IsWhiteSpace(character)));

    private static ReadbackCorrectionResult Invalid(string instructionId, string text) =>
        new()
        {
            InstructionId = instructionId,
            Status = ReadbackCorrectionStatus.InvalidVerification,
            Text = text
        };
}
