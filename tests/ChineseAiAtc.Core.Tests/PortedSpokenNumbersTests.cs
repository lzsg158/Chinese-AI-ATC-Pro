using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedSpokenNumbersTests
{
    [TestMethod]
    public void Digits_AreSpokenIndividually()
    {
        Assert.AreEqual("two seven zero", SpokenNumbers.DigitsIndividually("270"));
        Assert.AreEqual("zero nine zero", SpokenNumbers.DigitsIndividually(90, 3));
    }

    [TestMethod]
    public void Altitudes_UseThousandsAndHundreds()
    {
        Assert.AreEqual("seven thousand", SpokenNumbers.Altitude(7000));
        Assert.AreEqual("three thousand five hundred", SpokenNumbers.Altitude(3500));
        Assert.AreEqual("five hundred", SpokenNumbers.Altitude(500));
        Assert.AreEqual("one three thousand", SpokenNumbers.Altitude(13000));
    }

    [TestMethod]
    public void FlightLevel_IsSpokenDigitByDigit()
    {
        Assert.AreEqual("flight level one two zero", SpokenNumbers.FlightLevel(120));
    }

    [TestMethod]
    public void Frequency_DropsTrailingZeros()
    {
        Assert.AreEqual("one two one decimal seven", SpokenNumbers.Frequency(121.700m));
        Assert.AreEqual("one one nine decimal one two five", SpokenNumbers.Frequency(119.125m));
    }

    [TestMethod]
    public void FoldDigitWords_KeepsAmbiguousWordsInProse()
    {
        Assert.AreEqual("storm 1 2 3", SpokenNumbers.FoldDigitWords("storm one two three"));
        Assert.AreEqual("cleared to land", SpokenNumbers.FoldDigitWords("cleared to land"));
    }

    [TestMethod]
    public void SpokenAltitude_IsParsedFromContiguousWords()
    {
        Assert.AreEqual(7000, SpokenNumbers.ParseSpokenAltitude("climb seven thousand"));
        Assert.AreEqual(3500, SpokenNumbers.ParseSpokenAltitude("three thousand five hundred"));
        Assert.IsNull(SpokenNumbers.ParseSpokenAltitude("cleared to land"));
    }

    [TestMethod]
    public void SpokenDigitRun_HandlesSquawk()
    {
        Assert.AreEqual("4271", SpokenNumbers.ParseSpokenDigitRun("squawk four two seven one", 4));
    }

    [TestMethod]
    public void SpokenFrequency_IsParsed()
    {
        Assert.AreEqual(125.175m, SpokenNumbers.ParseSpokenFrequency("one two five decimal one seven five"));
        Assert.AreEqual(125.175m, SpokenNumbers.ParseSpokenFrequency("125.175"));
    }

    [TestMethod]
    public void PhoneticAlphabet_SpellsAndExtracts()
    {
        Assert.AreEqual("Alfa one", PhoneticAlphabet.SpellOut("A1"));
        Assert.AreEqual("Bravo", PhoneticAlphabet.ForLetter('b'));
        Assert.AreEqual("AC", PhoneticAlphabet.ExtractLetters("via alpha and charlie"));
        Assert.IsTrue(PhoneticAlphabet.TryGetLetter("kilo", out char k) && k == 'K');
    }

    [TestMethod]
    public void TaxiwayIdentifiers_KeepDigitsAndNamedSegments()
    {
        CollectionAssert.AreEqual(new[] { "apron", "A6" }, PhoneticAlphabet.ExtractTaxiwayIdentifiers("apron, Alfa six").ToArray());
        CollectionAssert.AreEqual(new[] { "A", "B" }, PhoneticAlphabet.ExtractTaxiwayIdentifiers("via alpha bravo").ToArray());
    }
}
