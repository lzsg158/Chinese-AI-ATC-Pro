using ChineseAiAtc.Core.Models;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class PortedValueObjectTests
{
    [TestMethod]
    public void Frequency_RejectsValuesOutsideAirband()
    {
        Assert.IsTrue(Frequency.TryFromMegahertz(118.000m, out _));
        Assert.IsTrue(Frequency.TryFromMegahertz(136.975m, out _));
        Assert.IsFalse(Frequency.TryFromMegahertz(117.999m, out _));
        Assert.IsFalse(Frequency.TryFromMegahertz(136.976m, out _));
    }

    [TestMethod]
    public void Frequency_ParsesScopedTextAndReadsBack()
    {
        Frequency? parsed = Frequency.Parse("contact departure 125.175");
        Assert.IsNotNull(parsed);
        Assert.AreEqual(125.175m, parsed.Value.Megahertz);
        Assert.AreEqual("125.175", parsed.Value.ToDisplay());
        Assert.AreEqual("one two five decimal one seven five", parsed.Value.ToSpoken());
        Assert.AreEqual("125.175", parsed.Value.ToComparisonValue());
        Assert.AreEqual(121.7m, Frequency.Parse("one two one decimal seven")!.Value.Megahertz);
        Assert.IsTrue(Frequency.FromMegahertz(121.7m).IsSameChannel(Frequency.FromMegahertz(121.700m)));
    }

    [TestMethod]
    public void Heading_WrapsAndComparesCircularly()
    {
        Assert.AreEqual(360, Heading.FromDegrees(0).Degrees);
        Assert.AreEqual(10, Heading.FromDegrees(370).Degrees);
        Assert.AreEqual(350, Heading.FromDegrees(-10).Degrees);
        Assert.IsFalse(Heading.TryValidate(400, out _));
        Assert.AreEqual(20, Heading.FromDegrees(350).DifferenceTo(Heading.FromDegrees(10)));
        Assert.AreEqual("two seven zero", Heading.FromDegrees(270).ToSpoken());
        Assert.AreEqual("027", Heading.FromDegrees(27).ToComparisonValue());
    }

    [TestMethod]
    public void Altitude_ParsesFeetAndFlightLevels()
    {
        Altitude fl = Altitude.Parse("flight level one two zero")!.Value;
        Assert.IsTrue(fl.IsFlightLevel);
        Assert.AreEqual(12000, fl.Feet);
        Assert.AreEqual("FL120", fl.ToDisplay());
        Assert.AreEqual("flight level one two zero", fl.ToSpoken());
        Assert.AreEqual("12000", fl.ToComparisonValue());

        Altitude feet = Altitude.Parse("descend to three thousand five hundred")!.Value;
        Assert.IsFalse(feet.IsFlightLevel);
        Assert.AreEqual(3500, feet.Feet);
        Assert.AreEqual(Altitude.FromFeet(12000).ToComparisonValue(), fl.ToComparisonValue());
        Assert.AreEqual(7000, Altitude.Parse("climb 7000")!.Value.Feet);
        Assert.IsFalse(Altitude.TryFromFeet(60001, out _));
        Assert.AreEqual(-1500, Altitude.FromFeet(-1500).Feet);
    }

    [TestMethod]
    public void Squawk_IsOctalAndRespectsMarkers()
    {
        Assert.IsTrue(SquawkCode.TryCreate("4271", out SquawkCode code));
        Assert.AreEqual("4271", code.Digits);
        Assert.IsFalse(SquawkCode.TryCreate("4281", out _));
        Assert.IsFalse(SquawkCode.TryCreate("777", out _));
        Assert.IsTrue(SquawkCode.TryParse("squawk four two seven one", out SquawkCode? parsed));
        Assert.AreEqual("4271", parsed!.Value.Digits);
        Assert.IsTrue(SquawkCode.TryParse("squawk five two point seven", out SquawkCode? recovered));
        Assert.AreEqual("5217", recovered!.Value.Digits);
        Assert.IsTrue(SquawkCode.TryParse("2555", out _));
        Assert.IsFalse(SquawkCode.TryParse("climb 7000", out _));
        Assert.IsTrue(SquawkCode.Emergency.IsEmergencyCode);
        Assert.IsFalse(code.IsEmergencyCode);
        Assert.AreEqual("four two seven one", code.ToSpoken());
    }

    [TestMethod]
    public void Callsign_NormalizesAndSpeaks()
    {
        Callsign callsign = Callsign.Create("Storm one two three");
        Assert.AreEqual("STORM123", callsign.Normalized);
        Assert.AreEqual("STORM", callsign.Telephony);
        Assert.AreEqual("123", callsign.NumericSuffix);
        Assert.AreEqual("Storm one two three", callsign.ToSpoken());
        Assert.AreEqual("GABCD", Callsign.Create("G-ABCD").Normalized);
        Assert.AreEqual("Golf Alfa Bravo Charlie Delta", Callsign.Create("G-ABCD").ToSpoken());
        Assert.AreEqual("Sierra Tango one two three", Callsign.Create("ST123").ToSpoken());
        Assert.IsTrue(callsign.MatchesTranscript("storm one two three ready to taxi"));
        Assert.IsFalse(callsign.MatchesTranscript("unrelated"));
        Assert.IsFalse(Callsign.TryCreate("   ", out _));
    }

    [TestMethod]
    public void RunwayIdentifier_NormalizesReciprocalAndParses()
    {
        Assert.AreEqual("01L", RunwayIdentifier.Create("1l").ToDisplay());
        Assert.AreEqual("36", RunwayIdentifier.Create("RWY 36").ToDisplay());
        Assert.IsFalse(RunwayIdentifier.TryCreate("18X", out _));
        Assert.IsFalse(RunwayIdentifier.TryCreate("37", out _));
        Assert.AreEqual("01L", RunwayIdentifier.Parse("runway zero one left")!.Value.ToDisplay());
        Assert.AreEqual("18", RunwayIdentifier.Parse("holding short one eight")!.Value.ToDisplay());
        RunwayIdentifier reciprocal = RunwayIdentifier.Create("01L").Reciprocal();
        Assert.AreEqual("19R", reciprocal.ToDisplay());
        Assert.AreEqual("runway zero one left", RunwayIdentifier.Create("01L").ToSpoken());
        Assert.AreEqual("010°", RunwayIdentifier.Create("01L").CenterlineHeading.ToDisplay());
        Assert.AreEqual("01L", RunwayIdentifier.Create("01L").ToComparisonValue());
        Assert.AreEqual("RWY zero one left", "RWY " + RunwayIdentifier.Create("01L").ToSpokenDesignator());
    }
}
