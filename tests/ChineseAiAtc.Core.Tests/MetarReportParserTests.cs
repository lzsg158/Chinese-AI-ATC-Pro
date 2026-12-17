using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MetarReportParserTests
{
    [TestMethod]
    public void ParsesRoutineReportWithWindVisibilityWeatherCloudsTemperatureAndAltimeter()
    {
        var result = MetarReportParser.Parse(
            "METAR KJFK 171651Z 23012G20KT 10SM -RA BKN025 OVC040 18/14 A2992 RMK AO2");

        Assert.IsTrue(result.Success, result.Error);
        var report = result.Observation!;
        Assert.AreEqual("METAR", report.ReportType);
        Assert.AreEqual("KJFK", report.StationId);
        Assert.AreEqual(17, report.DayOfMonth);
        Assert.AreEqual(16, report.HourUtc);
        Assert.AreEqual(51, report.MinuteUtc);
        Assert.AreEqual(230, report.Wind!.DirectionDegreesTrue);
        Assert.AreEqual(12, report.Wind.SpeedKnots, 0.001);
        Assert.AreEqual(20, report.Wind.GustKnots!.Value, 0.001);
        Assert.AreEqual(16_093.44, report.Visibility!.Meters, 0.01);
        Assert.AreEqual(MetarVisibilityComparison.Exact, report.Visibility.Comparison);
        CollectionAssert.AreEqual(new[] { "-RA" }, report.PresentWeatherCodes.ToArray());
        Assert.AreEqual(2, report.CloudLayers.Count);
        Assert.AreEqual(2500, report.CeilingFeet);
        Assert.AreEqual(18, report.TemperatureCelsius);
        Assert.AreEqual(14, report.DewPointCelsius);
        Assert.AreEqual(1013.207, report.AltimeterHpa!.Value, 0.01);
        Assert.AreEqual("AO2", report.Remarks);
        Assert.IsFalse(report.HasUnparsedTokens);
    }

    [TestMethod]
    public void RejectsCavokWhenExplicitVisibilityAppearsBeforeOrAfterIt()
    {
        var reports = new[]
        {
            "METAR KJFK 171651Z 00000KT 5000 CAVOK 10/08 A2992",
            "METAR KJFK 171651Z 00000KT CAVOK 5000 10/08 A2992"
        };

        foreach (var rawReport in reports)
        {
            var result = MetarReportParser.Parse(rawReport);
            Assert.IsFalse(result.Success, rawReport);
            Assert.IsNull(result.Observation);
        }
    }

    [TestMethod]
    public void RejectsCavokWithRunwayVisualRange()
    {
        var result = MetarReportParser.Parse(
            "METAR KJFK 171651Z 00000KT CAVOK R27/0600 10/08 A2992");

        Assert.IsFalse(result.Success);
        Assert.IsNull(result.Observation);
    }

    [TestMethod]
    public void ParsesMetricWindAndQnh()
    {
        var result = MetarReportParser.Parse(
            "SPECI ZBAA 171630Z 36008MPS 4000 BR BKN008 12/10 Q1008");

        Assert.IsTrue(result.Success, result.Error);
        var report = result.Observation!;
        Assert.AreEqual("SPECI", report.ReportType);
        Assert.AreEqual(360, report.Wind!.DirectionDegreesTrue);
        Assert.AreEqual(15.551, report.Wind.SpeedKnots, 0.01);
        Assert.AreEqual(4000, report.Visibility!.Meters, 0.01);
        Assert.AreEqual(800, report.CeilingFeet);
        Assert.AreEqual(1008, report.AltimeterHpa);
        CollectionAssert.AreEqual(new[] { "BR" }, report.PresentWeatherCodes.ToArray());
    }

    [TestMethod]
    public void CavokProvidesAtLeastTenKilometresButDoesNotInventCloudBase()
    {
        var result = MetarReportParser.Parse(
            "METAR LFPG 171630Z 21005KT CAVOK 16/08 Q1016");

        Assert.IsTrue(result.Success, result.Error);
        var report = result.Observation!;
        Assert.IsTrue(report.Cavok);
        Assert.AreEqual(10_000, report.Visibility!.Meters);
        Assert.AreEqual(MetarVisibilityComparison.AtLeast, report.Visibility.Comparison);
        Assert.IsNull(report.CeilingFeet);
        Assert.IsFalse(report.CeilingUnknown);
        CollectionAssert.Contains(report.SkyConditionMarkers.ToArray(), "CAVOK");
    }

    [TestMethod]
    public void ParsesRunwayVisualRangeInFeetWithVariableRangeAndTrend()
    {
        var result = MetarReportParser.Parse(
            "METAR EGLL 171650Z 18008KT 0800 R27L/0600V1000FT/U -DZ BKN003 08/07 Q1011");

        Assert.IsTrue(result.Success, result.Error);
        var rvr = result.Observation!.RunwayVisualRanges.Single();
        Assert.AreEqual("27L", rvr.Runway);
        Assert.AreEqual(182.88, rvr.MinimumMeters, 0.01);
        Assert.AreEqual(304.8, rvr.MaximumMeters!.Value, 0.01);
        Assert.AreEqual(MetarRunwayVisualRangeTrend.Upward, rvr.Trend);
        Assert.AreEqual(300, result.Observation.CeilingFeet);
    }

    [TestMethod]
    public void ParsesIcaoMetricRunwayVisualRangeWithAppendedTrend()
    {
        var result = MetarReportParser.Parse(
            "METAR ZBAA 171650Z 18008KT 0800 R18/0600V1000D -DZ BKN003 08/07 Q1011");

        Assert.IsTrue(result.Success, result.Error);
        var rvr = result.Observation!.RunwayVisualRanges.Single();
        Assert.AreEqual("18", rvr.Runway);
        Assert.AreEqual(600, rvr.MinimumMeters);
        Assert.AreEqual(1000, rvr.MaximumMeters);
        Assert.AreEqual(MetarRunwayVisualRangeTrend.Downward, rvr.Trend);
    }

    [TestMethod]
    public void RejectsInvalidRunwayDesignatorsAsRvrAndPreservesTheirRawTokens()
    {
        const string report =
            "METAR EGLL 171650Z 18008KT 0800 R00/0600 R37/0600 R99/0600 R27X/0600 -DZ BKN003 08/07 Q1011";
        var result = MetarReportParser.Parse(report);

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual(0, result.Observation!.RunwayVisualRanges.Count);
        CollectionAssert.AreEqual(
            new[] { "R00/0600", "R37/0600", "R99/0600", "R27X/0600" },
            result.Observation.UnparsedTokens.ToArray());
    }

    [TestMethod]
    public void ParsesRunwayDesignatorBoundaryValuesOneAndThirtySix()
    {
        var result = MetarReportParser.Parse(
            "METAR EGLL 171650Z 18008KT 0800 R01/0600 R36/0700 -DZ BKN003 08/07 Q1011");

        Assert.IsTrue(result.Success, result.Error);
        CollectionAssert.AreEqual(
            new[] { "01", "36" },
            result.Observation!.RunwayVisualRanges.Select(item => item.Runway).ToArray());
    }

    [TestMethod]
    public void ParsesLessThanRunwayVisualRangeInMetres()
    {
        var result = MetarReportParser.Parse(
            "METAR EHAM 171650Z 22006KT 0900 R18/M0600/N OVC005 07/06 Q1009");

        Assert.IsTrue(result.Success, result.Error);
        var rvr = result.Observation!.RunwayVisualRanges.Single();
        Assert.AreEqual(600, rvr.MinimumMeters);
        Assert.AreEqual(MetarVisibilityComparison.LessThan, rvr.MinimumComparison);
        Assert.AreEqual(MetarRunwayVisualRangeTrend.NoChange, rvr.Trend);
        Assert.AreEqual(500, result.Observation.CeilingFeet);
    }

    [TestMethod]
    public void ParsesVariableWindDirectionAndVariableWindRange()
    {
        var result = MetarReportParser.Parse(
            "METAR KJFK 171651Z VRB03KT 180V240 6SM SCT020 20/10 A3000");

        Assert.IsTrue(result.Success, result.Error);
        var wind = result.Observation!.Wind!;
        Assert.IsNull(wind.DirectionDegreesTrue);
        Assert.AreEqual(3, wind.SpeedKnots);
        Assert.AreEqual(180, wind.VariableFromDegreesTrue);
        Assert.AreEqual(240, wind.VariableToDegreesTrue);
    }

    [TestMethod]
    public void ParsesVerticalVisibilityAndKeepsUnknownCeilingUnknown()
    {
        var result = MetarReportParser.Parse(
            "METAR KDEN 171653Z 00000KT 1/2SM FG VV/// M02/M04 A3005");

        Assert.IsTrue(result.Success, result.Error);
        var report = result.Observation!;
        Assert.IsTrue(report.CeilingUnknown);
        Assert.IsNull(report.CeilingFeet);
        Assert.AreEqual(-2, report.TemperatureCelsius);
        Assert.AreEqual(-4, report.DewPointCelsius);
        Assert.AreEqual(MetarVisibilityComparison.Exact, report.Visibility!.Comparison);
        Assert.AreEqual(804.672, report.Visibility.Meters, 0.01);
    }

    [TestMethod]
    public void ParsesLessThanStatuteMileVisibility()
    {
        var result = MetarReportParser.Parse(
            "METAR KJFK 171651Z 00000KT M1/4SM FG OVC001 00/M01 A2992");

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual(MetarVisibilityComparison.LessThan, result.Observation!.Visibility!.Comparison);
        Assert.AreEqual(402.336, result.Observation.Visibility.Meters, 0.01);
    }

    [TestMethod]
    public void ParsesGreaterThanStatuteMileVisibility()
    {
        var result = MetarReportParser.Parse(
            "METAR KJFK 171651Z 00000KT P6SM SKC 10/08 A2992");

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual(MetarVisibilityComparison.AtLeast, result.Observation!.Visibility!.Comparison);
        Assert.AreEqual(6 * 1609.344, result.Observation.Visibility.Meters, 0.01);
        CollectionAssert.Contains(result.Observation.SkyConditionMarkers.ToArray(), "SKC");
    }

    [TestMethod]
    public void ParsesMixedFractionStatuteMileVisibility()
    {
        var result = MetarReportParser.Parse(
            "METAR KORD 171651Z 18008KT 1 1/2SM BR SCT020 15/12 A2992");

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual(1.5 * 1609.344, result.Observation!.Visibility!.Meters, 0.01);
    }

    [TestMethod]
    public void RejectsImproperOrZeroStatuteMileFractionsAsVisibility()
    {
        var invalidReports = new[]
        {
            "METAR KORD 171651Z 18008KT 1 5/2SM BR SCT020 15/12 A2992",
            "METAR KORD 171651Z 18008KT 1/0SM BR SCT020 15/12 A2992",
            "METAR KORD 171651Z 18008KT 0/4SM BR SCT020 15/12 A2992",
            "METAR KORD 171651Z 18008KT 1 0/2SM BR SCT020 15/12 A2992",
            "METAR KORD 171651Z 18008KT 999999999999/1SM BR SCT020 15/12 A2992"
        };

        foreach (var rawReport in invalidReports)
        {
            var result = MetarReportParser.Parse(rawReport);
            Assert.IsTrue(result.Success, result.Error);
            Assert.IsNull(result.Observation!.Visibility, rawReport);
            Assert.IsTrue(result.Observation.HasUnparsedTokens, rawReport);
        }
    }

    [TestMethod]
    public void CeilingIsTheLowestBrokenOrOvercastLayer()
    {
        var result = MetarReportParser.Parse(
            "METAR KSEA 171651Z 18008KT 10SM FEW010 SCT020 BKN030 OVC050 15/11 A2992");

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual(4, result.Observation!.CloudLayers.Count);
        Assert.AreEqual(3000, result.Observation.CeilingFeet);
    }

    [TestMethod]
    public void UnknownHeightOnAnyCeilingLayerKeepsCeilingUnknown()
    {
        var result = MetarReportParser.Parse(
            "METAR KSEA 171651Z 18008KT 10SM BKN/// OVC020 15/11 A2992");

        Assert.IsTrue(result.Success, result.Error);
        Assert.IsTrue(result.Observation!.CeilingUnknown);
        Assert.IsNull(result.Observation.CeilingFeet);
    }

    [TestMethod]
    public void ParsesCorrectedAndAutomatedModifiers()
    {
        var result = MetarReportParser.Parse(
            "METAR KJFK 171651Z COR AUTO 18010KT 10SM CLR 20/12 A2992");

        Assert.IsTrue(result.Success, result.Error);
        Assert.IsTrue(result.Observation!.IsCorrected);
        Assert.IsTrue(result.Observation.IsAutomated);
        CollectionAssert.Contains(result.Observation.SkyConditionMarkers.ToArray(), "CLR");
    }

    [TestMethod]
    public void ParsesMultipleRunwayVisualRanges()
    {
        var result = MetarReportParser.Parse(
            "METAR EGLL 171650Z 18008KT 0800 R27L/0600FT R27R/P0800FT -DZ BKN003 08/07 Q1011");

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual(2, result.Observation!.RunwayVisualRanges.Count);
        Assert.AreEqual("27L", result.Observation.RunwayVisualRanges[0].Runway);
        Assert.AreEqual("27R", result.Observation.RunwayVisualRanges[1].Runway);
        Assert.AreEqual(MetarVisibilityComparison.AtLeast,
            result.Observation.RunwayVisualRanges[1].MinimumComparison);
    }

    [TestMethod]
    public void PreservesUnrecognizedGroupsInsteadOfGuessingTheirMeaning()
    {
        var result = MetarReportParser.Parse(
            "METAR KJFK 171651Z 18010KT 10SM 12345 ABCD 20/10 A2992");

        Assert.IsTrue(result.Success, result.Error);
        CollectionAssert.AreEqual(new[] { "12345", "ABCD" },
            result.Observation!.UnparsedTokens.ToArray());
    }

    [TestMethod]
    public void OptionalWeatherGroupsMayRemainUnknown()
    {
        var result = MetarReportParser.Parse("METAR KJFK 171651Z RMK AO2");

        Assert.IsTrue(result.Success, result.Error);
        Assert.IsNull(result.Observation!.Wind);
        Assert.IsNull(result.Observation.Visibility);
        Assert.AreEqual("AO2", result.Observation.Remarks);
    }

    [TestMethod]
    public void RejectsInvalidStationIdentifier()
    {
        var result = MetarReportParser.Parse("METAR KJ 171651Z 18010KT 10SM 20/10 A2992");
        Assert.IsFalse(result.Success);
        Assert.IsNull(result.Observation);
    }

    [TestMethod]
    public void RejectsInvalidObservationTime()
    {
        var result = MetarReportParser.Parse("METAR KJFK 321999Z 18010KT 10SM 20/10 A2992");
        Assert.IsFalse(result.Success);
        Assert.IsNull(result.Observation);
    }

    [TestMethod]
    public void RejectsNilReport()
    {
        var result = MetarReportParser.Parse("METAR KJFK 171651Z NIL");
        Assert.IsFalse(result.Success);
        StringAssert.Contains(result.Error!, "NIL");
    }

    [TestMethod]
    public void InvalidWindIsPreservedAsUnparsedRatherThanAccepted()
    {
        var result = MetarReportParser.Parse(
            "METAR KJFK 171651Z 99999KT 10SM 20/10 A2992");

        Assert.IsTrue(result.Success, result.Error);
        Assert.IsNull(result.Observation!.Wind);
        CollectionAssert.Contains(result.Observation.UnparsedTokens.ToArray(), "99999KT");
    }

    [TestMethod]
    public void ParsesTenKilometresOrMoreAsAtLeastTenKilometres()
    {
        var result = MetarReportParser.Parse(
            "METAR ZBAA 171651Z 18010KT 9999 NSC 20/10 Q1013");

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual(10_000, result.Observation!.Visibility!.Meters);
        Assert.AreEqual(MetarVisibilityComparison.AtLeast, result.Observation.Visibility.Comparison);
        CollectionAssert.Contains(result.Observation.SkyConditionMarkers.ToArray(), "NSC");
    }

    [TestMethod]
    public void ParsesVicinityShowersAndThunderstormWeatherCodes()
    {
        var result = MetarReportParser.Parse(
            "METAR KJFK 171651Z 18010KT 10SM VCSH TSRA BKN030 20/10 A2992");

        Assert.IsTrue(result.Success, result.Error);
        CollectionAssert.AreEqual(new[] { "VCSH", "TSRA" },
            result.Observation!.PresentWeatherCodes.ToArray());
    }

    [TestMethod]
    public void ParsesProviderRawMetarWithoutOptionalReportTypePrefix()
    {
        var result = MetarReportParser.Parse("KJFK 171651Z 18010KT 10SM 20/10 A2992");

        Assert.IsTrue(result.Success, result.Error);
        Assert.AreEqual("METAR", result.Observation!.ReportType);
        Assert.AreEqual("KJFK", result.Observation.StationId);
    }

    [TestMethod]
    public void RejectsContradictoryCavokAndSeparateCloudOrWeatherGroups()
    {
        var result = MetarReportParser.Parse(
            "METAR KJFK 171651Z 18010KT CAVOK -RA BKN020 20/10 A2992");

        Assert.IsFalse(result.Success);
        Assert.IsNull(result.Observation);
    }



    private static MetarObservation ParsedAt(string timeGroup)
    {
        var parsed = MetarReportParser.Parse($"METAR KJFK {timeGroup} 18010KT 10SM 20/10 A2992");
        Assert.IsTrue(parsed.Success, parsed.Error);
        return parsed.Observation!;
    }

    [TestMethod]
    public void ResolvesReportAcrossUtcMonthBoundary()
    {
        var report = ParsedAt("282350Z");
        var result = MetarReportTimestampResolver.Resolve(
            report, new DateTimeOffset(2026, 3, 1, 0, 10, 0, TimeSpan.Zero));

        Assert.AreEqual(MetarTimestampResolutionStatus.Resolved, result.Status);
        Assert.AreEqual(new DateTimeOffset(2026, 2, 28, 23, 50, 0, TimeSpan.Zero),
            result.ObservationTimeUtc);
        Assert.AreEqual(TimeSpan.FromMinutes(20), result.Age);
    }

    [TestMethod]
    public void ResolvesLeapDayInLeapYear()
    {
        var report = ParsedAt("292350Z");
        var result = MetarReportTimestampResolver.Resolve(
            report, new DateTimeOffset(2024, 3, 1, 0, 10, 0, TimeSpan.Zero));

        Assert.AreEqual(MetarTimestampResolutionStatus.Resolved, result.Status);
        Assert.AreEqual(new DateTimeOffset(2024, 2, 29, 23, 50, 0, TimeSpan.Zero),
            result.ObservationTimeUtc);
    }

    [TestMethod]
    public void RejectsFutureReportWithinCurrentMonth()
    {
        var report = ParsedAt("171600Z");
        var result = MetarReportTimestampResolver.Resolve(
            report, new DateTimeOffset(2026, 12, 17, 15, 59, 0, TimeSpan.Zero));

        Assert.AreEqual(MetarTimestampResolutionStatus.FutureObservation, result.Status);
        Assert.AreEqual(TimeSpan.FromMinutes(-1), result.Age);
    }

    [TestMethod]
    public void RejectsFutureReportAcrossMonthBoundary()
    {
        var report = ParsedAt("010010Z");
        var result = MetarReportTimestampResolver.Resolve(
            report, new DateTimeOffset(2026, 12, 31, 23, 55, 0, TimeSpan.Zero));

        Assert.AreEqual(MetarTimestampResolutionStatus.FutureObservation, result.Status);
    }

    [TestMethod]
    public void RejectsImpossibleDayForAdjacentMonths()
    {
        var report = ParsedAt("171500Z") with { DayOfMonth = 32 };
        var result = MetarReportTimestampResolver.Resolve(
            report, new DateTimeOffset(2026, 12, 17, 15, 0, 0, TimeSpan.Zero));

        Assert.AreEqual(MetarTimestampResolutionStatus.InvalidDateGroup, result.Status);
    }

    [TestMethod]
    public void FreshnessEvaluatorAcceptsExactMaximumAge()
    {
        var report = ParsedAt("171400Z");
        var result = MetarReportFreshnessEvaluator.Evaluate(
            report,
            new DateTimeOffset(2026, 12, 17, 15, 0, 0, TimeSpan.Zero),
            new MetarFreshnessPolicy(TimeSpan.FromHours(1)));

        Assert.AreEqual(MetarFreshnessStatus.Fresh, result.Status);
        Assert.AreEqual(TimeSpan.FromHours(1), result.Age);
    }

    [TestMethod]
    public void FreshnessEvaluatorRejectsReportOlderThanConfiguredMaximum()
    {
        var report = ParsedAt("171359Z");
        var result = MetarReportFreshnessEvaluator.Evaluate(
            report,
            new DateTimeOffset(2026, 12, 17, 15, 0, 0, TimeSpan.Zero),
            new MetarFreshnessPolicy(TimeSpan.FromHours(1)));

        Assert.AreEqual(MetarFreshnessStatus.Stale, result.Status);
    }

    [TestMethod]
    public void FreshnessEvaluatorRejectsFutureAndInvalidPolicy()
    {
        var report = ParsedAt("171501Z");
        var now = new DateTimeOffset(2026, 12, 17, 15, 0, 0, TimeSpan.Zero);

        var future = MetarReportFreshnessEvaluator.Evaluate(
            report, now, new MetarFreshnessPolicy(TimeSpan.FromHours(1)));
        var invalidPolicy = MetarReportFreshnessEvaluator.Evaluate(
            report, now, new MetarFreshnessPolicy(TimeSpan.Zero));

        Assert.AreEqual(MetarFreshnessStatus.FutureObservation, future.Status);
        Assert.AreEqual(MetarFreshnessStatus.InvalidPolicy, invalidPolicy.Status);
    }

    [TestMethod]
    public void ResolvesUsingUtcEvenWhenCallerProvidesNonZeroOffset()
    {
        var report = ParsedAt("171400Z");
        var result = MetarReportTimestampResolver.Resolve(
            report, new DateTimeOffset(2026, 12, 17, 23, 0, 0, TimeSpan.FromHours(8)));

        Assert.AreEqual(MetarTimestampResolutionStatus.Resolved, result.Status);
        Assert.AreEqual(new DateTimeOffset(2026, 12, 17, 14, 0, 0, TimeSpan.Zero),
            result.ObservationTimeUtc);
    }


}
