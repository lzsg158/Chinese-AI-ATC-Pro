using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedInstructionExtractorTests
{
    private static AtcInstructionCard Single(IReadOnlyList<AtcInstructionCard> cards, string type)
    {
        List<AtcInstructionCard> matches = cards.Where(c => c.Type == type).ToList();
        Assert.AreEqual(1, matches.Count, $"expected exactly one {type} card, got {cards.Count} cards total");
        return matches[0];
    }

    [TestMethod]
    public void MetricAltitude_Abbreviated_ReturnsCaacCode()
    {
        IReadOnlyList<AtcInstructionCard> cards = AtcInstructionExtractor.Extract("climb to M840");
        AtcInstructionCard alt = Single(cards, "ALT");
        Assert.AreEqual("M840", alt.Value);
        Assert.AreEqual("Altitude (米)", alt.Label);
    }

    [TestMethod]
    public void MetricAltitude_FullMetres_ReturnsCaacCode()
    {
        IReadOnlyList<AtcInstructionCard> cards = AtcInstructionExtractor.Extract("climb to 8400米");
        AtcInstructionCard alt = Single(cards, "ALT");
        Assert.AreEqual("M840", alt.Value);
    }

    [TestMethod]
    public void FlightLevel_IsExtracted()
    {
        IReadOnlyList<AtcInstructionCard> cards = AtcInstructionExtractor.Extract("climb flight level 290");
        AtcInstructionCard alt = Single(cards, "ALT");
        Assert.AreEqual("FL290", alt.Value);
    }

    [TestMethod]
    public void HeadingSpeedQnhAltimeterSquawk_AreExtracted()
    {
        IReadOnlyList<AtcInstructionCard> cards = AtcInstructionExtractor.Extract(
            "fly heading 270, maintain speed 180, QNH 1018, altimeter 29.92, squawk 2154");
        Assert.AreEqual("270", Single(cards, "HDG").Value);
        Assert.AreEqual("180", Single(cards, "SPD").Value);
        Assert.AreEqual("1018", Single(cards, "QNH").Value);
        Assert.AreEqual("29.92", Single(cards, "ALTIM").Value);
        Assert.AreEqual("2154", Single(cards, "SQ").Value);
    }

    [TestMethod]
    public void Approach_IsCleanedAndUppercased()
    {
        IReadOnlyList<AtcInstructionCard> cards = AtcInstructionExtractor.Extract("cleared ILS approach runway 36L");
        AtcInstructionCard app = Single(cards, "APP");
        Assert.AreEqual("ILS APPROACH RUNWAY 36L", app.Value);
    }

    [TestMethod]
    public void Frequency_WithContactWord_IsExtracted()
    {
        IReadOnlyList<AtcInstructionCard> cards = AtcInstructionExtractor.Extract("contact departure 125.175");
        AtcInstructionCard freq = Single(cards, "FREQ");
        Assert.AreEqual("125.175", freq.Value);
    }

    [TestMethod]
    public void TaxiRoute_ExcludesStopWords()
    {
        IReadOnlyList<AtcInstructionCard> cards = AtcInstructionExtractor.Extract(
            "taxi to runway 36L via A B12 hold short runway 36L");
        AtcInstructionCard taxi = Single(cards, "TAXI");
        Assert.AreEqual("A B12", taxi.Value);
    }

    [TestMethod]
    public void Empty_ReturnsNoCards()
    {
        Assert.AreEqual(0, AtcInstructionExtractor.Extract(null).Count);
        Assert.AreEqual(0, AtcInstructionExtractor.Extract("   ").Count);
    }
}
