using System.Text.Json;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CityNodeCandidateTests
{
    [TestMethod]
    public void CityNodeCandidates_Preserve88AirportAssociationsAs85UniqueCandidateLabels()
    {
        var baseDirectory = AppContext.BaseDirectory;
        var cityPath = Path.Combine(baseDirectory, "data", "city-node-candidates.json");
        var airportPath = Path.Combine(baseDirectory, "data", "airport-catalog.json");
        using var document = JsonDocument.Parse(File.ReadAllText(cityPath));
        var root = document.RootElement;
        var catalog = AirportCatalogJson.Deserialize(File.ReadAllText(airportPath));

        Assert.AreEqual(88, root.GetProperty("legacyAirportCityAssociationCount").GetInt32());
        Assert.AreEqual(85, root.GetProperty("uniqueCandidateCount").GetInt32());

        var candidates = root.GetProperty("candidates").EnumerateArray().ToList();
        Assert.AreEqual(85, candidates.Count);
        Assert.AreEqual(85, candidates.Select(x => x.GetProperty("displayName").GetString())
            .Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(85, candidates.Select(x => x.GetProperty("id").GetString())
            .Distinct(StringComparer.Ordinal).Count());

        var verifiedAirportMappings = catalog.AirportRecords
            .Where(x => x.CityMappingStatus == "verified" && !string.IsNullOrWhiteSpace(x.CityName))
            .ToList();
        Assert.AreEqual(88, verifiedAirportMappings.Count);

        var linkedAirportIds = new List<string>();
        foreach (var candidate in candidates)
        {
            Assert.AreEqual("candidate-only", candidate.GetProperty("candidateStatus").GetString());
            Assert.AreEqual("city-or-service-area-candidate", candidate.GetProperty("nodeType").GetString());
            Assert.AreEqual(JsonValueKind.Null, candidate.GetProperty("operationalControlAreaId").ValueKind);
            Assert.AreEqual(0, candidate.GetProperty("frequencyIds").GetArrayLength());

            var name = candidate.GetProperty("displayName").GetString();
            var expectedIds = verifiedAirportMappings
                .Where(x => string.Equals(x.CityName, name, StringComparison.Ordinal))
                .Select(x => x.Id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var actualIds = candidate.GetProperty("seedAirportRecordIds")
                .EnumerateArray().Select(x => x.GetString()!)
                .OrderBy(x => x, StringComparer.Ordinal).ToArray();

            Assert.IsTrue(expectedIds.SequenceEqual(actualIds), $"Seed airport links do not match candidate label {name}.");
            linkedAirportIds.AddRange(actualIds);
        }

        Assert.AreEqual(88, linkedAirportIds.Count);
        Assert.AreEqual(88, linkedAirportIds.Distinct(StringComparer.Ordinal).Count());
        Assert.IsFalse(root.TryGetProperty("coordinates", out _));
        Assert.IsFalse(root.TryGetProperty("frequencies", out _));
    }
}
