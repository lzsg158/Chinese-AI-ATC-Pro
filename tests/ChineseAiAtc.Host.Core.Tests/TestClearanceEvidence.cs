using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core.Tests;

internal static class TestClearanceEvidence
{
    public static IReadOnlyDictionary<OperationalEvidenceField, OperationalEvidenceProvenance> Trusted(
        DateTimeOffset atUtc) =>
        Enum.GetValues<OperationalEvidenceField>().ToDictionary(
            field => field,
            field => new OperationalEvidenceProvenance(
                "unit-test", atUtc, OperationalEvidenceTrust.Trusted, null));
}
