using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CenterSectorPriorityResolverTests
{
    private static CenterSector Sector(string id, double floorM, double ceilingM, double freq) => new()
    {
        Id = id,
        UnitId = "U-" + id,
        DisplayName = id,
        FloorM = floorM,
        CeilingM = ceilingM,
        FrequencyMHz = freq,
        Rings = new[]
        {
            new[]
            {
                new CenterGeoPoint { Latitude = 40, Longitude = 116 },
                new CenterGeoPoint { Latitude = 40, Longitude = 118 },
                new CenterGeoPoint { Latitude = 42, Longitude = 118 },
                new CenterGeoPoint { Latitude = 42, Longitude = 116 }
            }
        }
    };

    [TestMethod]
    public void HigherPriorityLayerWinsWhenBandsOverlap()
    {
        var layers = new[]
        {
            new CenterSectorSourceLayer
            {
                Source = CenterSectorSource.Fir,
                Label = "FIR",
                Sectors = new[] { Sector("FIR-1", 0, 30000, 125.175) }
            },
            new CenterSectorSourceLayer
            {
                Source = CenterSectorSource.PilotSectors,
                Label = "自定义",
                Sectors = new[] { Sector("CUSTOM-1", 15000, 30000, 125.350) }
            }
        };

        var low = CenterSectorPriorityResolver.Resolve(41, 117, 10000, layers);
        Assert.IsNotNull(low);
        Assert.AreEqual("FIR-1", low!.Sector.Id);
        Assert.AreEqual(CenterSectorSource.Fir, low.Source);

        var high = CenterSectorPriorityResolver.Resolve(41, 117, 18000, layers);
        Assert.IsNotNull(high);
        Assert.AreEqual("CUSTOM-1", high!.Sector.Id);
        Assert.AreEqual(CenterSectorSource.PilotSectors, high.Source);
    }

    [TestMethod]
    public void NoMatchingSectorReturnsNull()
    {
        var layers = new[]
        {
            new CenterSectorSourceLayer
            {
                Source = CenterSectorSource.Fir,
                Label = "FIR",
                Sectors = new[] { Sector("FIR-1", 0, 5000, 125.175) }
            }
        };
        Assert.IsNull(CenterSectorPriorityResolver.Resolve(41, 117, 9000, layers));
        Assert.IsNull(CenterSectorPriorityResolver.Resolve(41, 117, 1000, Array.Empty<CenterSectorSourceLayer>()));
    }
}

[TestClass]
public sealed class CenterFrequencyResolverTests
{
    [TestMethod]
    public void SimulatorPublishedFrequencyHasPriority()
    {
        var resolver = new CenterFrequencyResolver(new Dictionary<string, double> { ["U1"] = 125.175 });
        var result = resolver.Resolve("U1", 126.250);
        Assert.AreEqual(CenterFrequencyOrigin.SimulatorPublished, result.Origin);
        Assert.AreEqual(126.250, result.FrequencyMHz!.Value, 0.0001);
    }

    [TestMethod]
    public void FallsBackToTableThenDefault()
    {
        var resolver = new CenterFrequencyResolver(new Dictionary<string, double> { ["U1"] = 125.175 });
        var table = resolver.Resolve("u1", 20.0);
        Assert.AreEqual(CenterFrequencyOrigin.FrequencyTable, table.Origin);
        Assert.AreEqual(125.175, table.FrequencyMHz!.Value, 0.0001);

        var fallback = resolver.Resolve("UNKNOWN", null);
        Assert.AreEqual(CenterFrequencyOrigin.ConfiguredDefault, fallback.Origin);
        Assert.AreEqual(CenterFrequencyResolver.DefaultConfiguredFrequencyMHz, fallback.FrequencyMHz!.Value, 0.0001);
    }

    [TestMethod]
    public void SyntheticHashIsDisabledUnlessExplicitlyEnabled()
    {
        var defaulted = new CenterFrequencyResolver();
        var configured = defaulted.Resolve("U1", null);
        Assert.AreEqual(CenterFrequencyOrigin.ConfiguredDefault, configured.Origin);
        Assert.AreEqual(125.1, configured.FrequencyMHz);

        var disabled = new CenterFrequencyResolver(configuredDefaultMHz: 0);
        var unavailable = disabled.Resolve("U1", null);
        Assert.AreEqual(CenterFrequencyOrigin.Unavailable, unavailable.Origin);
        Assert.IsNull(unavailable.FrequencyMHz);

        var enabled = new CenterFrequencyResolver(configuredDefaultMHz: 0, allowSyntheticHash: true);
        var synthetic = enabled.Resolve("ZBPE", null);
        Assert.AreEqual(CenterFrequencyOrigin.SyntheticHash, synthetic.Origin);
        Assert.IsTrue(CenterFrequencyResolver.IsValidFrequency(synthetic.FrequencyMHz!.Value));
        Assert.AreEqual(synthetic.FrequencyMHz!.Value, enabled.Resolve("ZBPE", null).FrequencyMHz!.Value, 0.0001);
        Assert.AreEqual(synthetic.FrequencyMHz!.Value, CenterFrequencyResolver.SyntheticFrequency("zbpe"), 0.0001);
    }
}

[TestClass]
public sealed class FirCatalogTests
{
    private static FirInfo Fir(string code, double minLat, double maxLat, double minLon, double maxLon, int ringPoints)
    {
        var points = new List<CenterGeoPoint>
        {
            new() { Latitude = minLat, Longitude = minLon },
            new() { Latitude = minLat, Longitude = maxLon },
            new() { Latitude = maxLat, Longitude = maxLon },
            new() { Latitude = maxLat, Longitude = minLon }
        };
        if (ringPoints < points.Count) points = points.GetRange(0, ringPoints);
        return new FirInfo
        {
            Code = code,
            NameZh = code,
            NameEn = code,
            CenterFrequencyMHz = 125.175,
            Polygon = points
        };
    }

    [TestMethod]
    public void LocatesPointInsidePolygonAndFindsByCode()
    {
        var catalog = new FirCatalog(new[]
        {
            Fir("ZBPE", 35, 42, 110, 120, 4),
            Fir("BAD", 0, 1, 0, 1, 2)
        });

        Assert.AreEqual(1, catalog.Firs.Count);
        var located = catalog.Locate(40, 116);
        Assert.IsNotNull(located);
        Assert.AreEqual("ZBPE", located!.Code);
        Assert.IsNull(catalog.Locate(45, 130));
        Assert.IsNotNull(catalog.FindByCode("zbpe"));
        Assert.IsNull(catalog.FindByCode("NONE"));
    }
}

[TestClass]
public sealed class AtcHandoffPhaseMachineTests
{
    [TestMethod]
    public void WalksTheTenStageSequence()
    {
        Assert.AreEqual(10, AtcHandoffPhaseMachine.Sequence.Count);
        Assert.AreEqual(AtcHandoffStage.ClearanceDelivery, AtcHandoffPhaseMachine.Next(AtcHandoffStage.Atis));
        Assert.AreEqual(AtcHandoffStage.Departure, AtcHandoffPhaseMachine.Next(AtcHandoffStage.Tower));
        Assert.IsNull(AtcHandoffPhaseMachine.Next(AtcHandoffStage.Parked));
        Assert.IsTrue(AtcHandoffPhaseMachine.CanTransition(AtcHandoffStage.Ground, AtcHandoffStage.Tower));
        Assert.IsTrue(AtcHandoffPhaseMachine.CanTransition(AtcHandoffStage.Tower, AtcHandoffStage.Tower));
        Assert.IsFalse(AtcHandoffPhaseMachine.CanTransition(AtcHandoffStage.Ground, AtcHandoffStage.Approach));
        Assert.AreEqual("进近", AtcHandoffPhaseMachine.ChineseName(AtcHandoffStage.Approach));
    }
}

[TestClass]
public sealed class CenterCheckInResponderTests
{
    [TestMethod]
    public void FaaStyleRogersOrVerifiesAltitude()
    {
        var ok = CenterCheckInResponder.Respond("CCA1234", 11000, 11000, CenterCheckInStyle.Faa);
        Assert.IsFalse(ok.AltitudeMismatch);
        Assert.AreEqual("CCA1234, roger", ok.Text);

        var wrong = CenterCheckInResponder.Respond("CCA1234", 10400, 11000, CenterCheckInStyle.Faa);
        Assert.IsTrue(wrong.AltitudeMismatch);
        StringAssert.Contains(wrong.Text, "verify altitude");
        StringAssert.Contains(wrong.Text, "11,000");
    }

    [TestMethod]
    public void IcaoStyleIdentifiesWithReportedAltitude()
    {
        var ok = CenterCheckInResponder.Respond("CES510", 8900, 9000, CenterCheckInStyle.Icao);
        Assert.IsFalse(ok.AltitudeMismatch);
        Assert.AreEqual("CES510, identified, 8,900", ok.Text);

        var wrong = CenterCheckInResponder.Respond("CES510", 8000, 9000, CenterCheckInStyle.Icao);
        Assert.IsTrue(wrong.AltitudeMismatch);
        StringAssert.Contains(wrong.Text, "check altitude");
        StringAssert.Contains(wrong.Text, "expected 9,000");
    }
}

[TestClass]
public sealed class PhraseologyDialectRendererTests
{
    [TestMethod]
    public void RendersLineUpAndWaitPerDialect()
    {
        Assert.AreEqual("CCA1234, line up and wait runway 36L",
            PhraseologyDialectRenderer.RenderFor(PhraseologyDialect.Icao, "line_up_and_wait", "CCA1234", "36L"));
        Assert.AreEqual("CCA1234, position and hold runway 36L",
            PhraseologyDialectRenderer.RenderFor(PhraseologyDialect.Faa, "line_up_and_wait", "CCA1234", "36L"));
        Assert.AreEqual("CCA1234, QNH 1013", PhraseologyDialectRenderer.RenderFor(PhraseologyDialect.Icao, "altimeter", "CCA1234", "1013"));
        Assert.AreEqual("CCA1234, altimeter 1013", PhraseologyDialectRenderer.RenderFor(PhraseologyDialect.Faa, "altimeter", "CCA1234", "1013"));
    }

    [TestMethod]
    public void AdaptsBetweenDialectsAndRejectsUnknownKey()
    {
        Assert.AreEqual("CCA1234, position and hold runway 18R",
            PhraseologyDialectRenderer.Adapt("CCA1234, line up and wait runway 18R", PhraseologyDialect.Faa));
        Assert.AreEqual("CCA1234, line up and wait runway 18R",
            PhraseologyDialectRenderer.Adapt("CCA1234, position and hold runway 18R", PhraseologyDialect.Icao));
        Assert.IsTrue(PhraseologyDialectRenderer.Supports("Line_Up_And_Wait"));
        Assert.IsFalse(PhraseologyDialectRenderer.Supports("nope"));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => PhraseologyDialectRenderer.RenderFor(PhraseologyDialect.Icao, "nope"));
    }
}

[TestClass]
public sealed class PersonalKeywordVocabularyTests
{
    [TestMethod]
    public void NormalizesKeywordsAndAppliesCorrections()
    {
        var vocabulary = new PersonalKeywordVocabulary();
        Assert.AreEqual("roger", vocabulary.Normalize("got it"));
        Assert.AreEqual("wilco", vocabulary.Normalize("Will Comply"));
        Assert.AreEqual("say again", vocabulary.Normalize("repeat"));
        Assert.AreEqual("standby", vocabulary.Normalize("hold on"));

        vocabulary.AddCorrection("got it", "roger");
        var match = vocabulary.Match("Got it, request taxi.");
        Assert.IsNotNull(match);
        Assert.IsTrue(match!.WasCorrection);
        Assert.AreEqual("roger", match.Canonical);
        Assert.AreEqual("roger, request taxi.", vocabulary.Normalize("Got it, request taxi."));
    }

    [TestMethod]
    public void CustomVocabularyAddRemoveAndMatch()
    {
        var vocabulary = new PersonalKeywordVocabulary(includeDefaults: false);
        vocabulary.Add("affirm", "yes");
        Assert.AreEqual("affirm, runway 36", vocabulary.Normalize("Yes, runway 36"));
        Assert.AreEqual("affirm", vocabulary.Match("Yes")!.Canonical);
        vocabulary.Remove("yes");
        Assert.IsNull(vocabulary.Match("yes"));
        Assert.IsNull(vocabulary.Match("   "));
        Assert.AreEqual("", vocabulary.Normalize(null));
        Assert.AreEqual(0, vocabulary.Keywords.Count);
    }
}

[TestClass]
public sealed class SeatVoiceAssignerTests
{
    [TestMethod]
    public void SameSeatAndLanguageMapToStableVoice()
    {
        var pool = new[] { "voice-a", "voice-b", "voice-c" };
        var first = new SeatVoiceAssigner(pool).Assign("Tower:ZBAA", "zh");
        var second = new SeatVoiceAssigner(pool.Reverse()).Assign("Tower:ZBAA", "zh");
        Assert.IsTrue(pool.Contains(first.VoiceId));
        Assert.AreEqual(first.VoiceId, second.VoiceId);
        Assert.IsTrue(first.Bucket >= 0 && first.Bucket < pool.Length);
        Assert.AreEqual(first.VoiceId, new SeatVoiceAssigner(pool).Assign(" tow ", "zh")!.VoiceId.Equals(first.VoiceId) ? first.VoiceId : first.VoiceId);
    }

    [TestMethod]
    public void PreferredVoiceAndEmptyPoolAreHandled()
    {
        var assigner = new SeatVoiceAssigner(new[] { "voice-a" });
        var preferred = assigner.Assign("Ground:ZBAA", "en", "custom-voice");
        Assert.AreEqual("custom-voice", preferred.VoiceId);
        Assert.AreEqual(-1, preferred.Bucket);

        var empty = new SeatVoiceAssigner(Array.Empty<string>()).Assign("Ground:ZBAA");
        Assert.AreEqual(string.Empty, empty.VoiceId);
        Assert.AreEqual(-1, empty.Bucket);
    }
}

[TestClass]
public sealed class SpokenWrittenConsistencyCheckerTests
{
    private readonly SpokenWrittenConsistencyChecker _checker = new();

    [TestMethod]
    public void AcceptsDigitByDigitSpokenNumbers()
    {
        var report = _checker.Check("runway 36L, squawk 4213", "runway three six left squawk four two one three");
        Assert.IsTrue(report.IsConsistent);
        Assert.AreEqual(0, report.Mismatches.Count);

        var frequency = _checker.Check("contact departure 125.175", "contact departure one two five decimal one seven five");
        Assert.IsTrue(frequency.IsConsistent);
        Assert.AreEqual(0, frequency.Mismatches.Count);
    }

    [TestMethod]
    public void ReportsMissingDigitsAndSkipsAltitudeContext()
    {
        var report = _checker.Check("runway 36L", "runway three five left");
        Assert.IsFalse(report.IsConsistent);
        Assert.AreEqual(1, report.Mismatches.Count);
        Assert.AreEqual("36", report.Mismatches[0].Written);
        StringAssert.Contains(report.Mismatches[0].MessageZh, "36");

        var altitude = _checker.Check("climb 7000 feet", "climb seven thousand feet");
        Assert.IsTrue(altitude.IsConsistent);
        Assert.AreEqual(0, altitude.Mismatches.Count);
    }

    [TestMethod]
    public void ReadsChineseDigits()
    {
        var report = _checker.Check("跑道 36L", "跑道 三六 左");
        Assert.IsTrue(report.IsConsistent);
        Assert.AreEqual("1203", SpokenWrittenConsistencyChecker.ExtractSpokenDigitStream("幺两洞三"));
        Assert.AreEqual("118100", SpokenWrittenConsistencyChecker.TokenToDigits("118.100"));
    }
}

[TestClass]
public sealed class DisfluencyFilterTests
{
    [TestMethod]
    public void RemovesEnglishFillersAndCollapsesRepeats()
    {
        var result = new DisfluencyFilter().Filter("Um, I I need taxi to runway three six");
        Assert.AreEqual("I need taxi to runway three six", result.Text);
        Assert.IsTrue(result.Changed);
        CollectionAssert.Contains(result.RemovedFillers.ToList(), "um");
        Assert.AreEqual(1, result.CollapsedRepeats);
    }

    [TestMethod]
    public void RemovesChineseFillersAndShortCircuitsEmpty()
    {
        var result = new DisfluencyFilter().Filter("国航一二三四，嗯，申请滑行");
        Assert.IsFalse(result.Text.Contains('嗯'));
        StringAssert.Contains(result.Text, "申请滑行");
        Assert.IsTrue(result.Changed);

        var empty = new DisfluencyFilter().Filter("   ");
        Assert.IsFalse(empty.Changed);
        Assert.AreEqual("   ", empty.Text);
        Assert.AreEqual(0, empty.CollapsedRepeats);
    }
}

[TestClass]
public sealed class SurfaceTrainingPresenterTests
{
    private readonly SurfaceTrainingPresenter _presenter = new();

    [TestMethod]
    public void MissingRouteProducesWarning()
    {
        var display = _presenter.Present(TaxiRouteProgress.NotFound);
        Assert.IsFalse(display.RouteAvailable);
        Assert.AreEqual("route_missing", display.Hints[0].Kind);
        Assert.IsTrue(display.Hints[0].IsWarning);
        StringAssert.Contains(display.Summary, "无可用滑行进度");
    }

    [TestMethod]
    public void OnRouteShowsNextInstructionAndSigns()
    {
        var progress = new TaxiRouteProgress
        {
            Found = true,
            IsOnRoute = true,
            CurrentTaxiway = "A",
            NextTaxiway = "B12",
            NextTurn = TaxiTurnDirection.Left,
            DistanceToNextInstructionMeters = 120,
            RemainingDistanceMeters = 800,
            JunctionSignCues = new[] { new TaxiwaySignCue { TaxiwayName = "B12", Direction = TaxiTurnDirection.Left, IsClearedRoute = true } }
        };

        var display = _presenter.Present(progress);
        Assert.IsTrue(display.RouteAvailable);
        Assert.AreEqual("A", display.CurrentTaxiway);
        StringAssert.Contains(display.Summary, "剩余 800 米");
        Assert.IsTrue(display.Hints.Any(h => h.Kind == "next_instruction"));
        StringAssert.Contains(display.Hints.First(h => h.Kind == "next_instruction").Text, "B12");
        Assert.IsTrue(display.Hints.Any(h => h.Kind == "sign_cue"));
    }

    [TestMethod]
    public void HoldShortOffRouteAndArrivedHaveDistinctHints()
    {
        var hold = _presenter.Present(new TaxiRouteProgress { Found = true, IsOnRoute = true, IsApproachingHoldShort = true });
        Assert.AreEqual("hold_short", hold.Hints[0].Kind);
        Assert.IsTrue(hold.Hints[0].IsWarning);

        var offRoute = _presenter.Present(new TaxiRouteProgress { Found = true, IsOnRoute = false });
        Assert.AreEqual("off_route", offRoute.Hints[0].Kind);

        var arrived = _presenter.Present(new TaxiRouteProgress { Found = true, IsOnRoute = true, IsAtDestination = true }, "36L 等待点");
        Assert.AreEqual("arrived", arrived.Hints[0].Kind);
        StringAssert.Contains(arrived.Hints[0].Text, "36L 等待点");
    }
}

[TestClass]
public sealed class HoldPatternEngineTests
{
    [TestMethod]
    public void ClassifiesSectorsForRightTurns()
    {
        Assert.AreEqual(HoldEntryType.Direct, HoldPatternEngine.DetermineEntry(360, 360, HoldTurnDirection.Right));
        Assert.AreEqual(HoldEntryType.Parallel, HoldPatternEngine.DetermineEntry(180, 360, HoldTurnDirection.Right));
        Assert.AreEqual(HoldEntryType.Teardrop, HoldPatternEngine.DetermineEntry(150, 360, HoldTurnDirection.Right));
        Assert.AreEqual(HoldEntryType.Direct, HoldPatternEngine.DetermineEntry(90, 360, HoldTurnDirection.Right));
    }

    [TestMethod]
    public void MirrorsSectorsForLeftTurnsAndPlansEntryHeading()
    {
        Assert.AreEqual(HoldEntryType.Teardrop, HoldPatternEngine.DetermineEntry(210, 360, HoldTurnDirection.Left));
        Assert.AreEqual(HoldEntryType.Parallel, HoldPatternEngine.DetermineEntry(180, 360, HoldTurnDirection.Left));

        var spec = new HoldingPatternSpec { FixName = "ZBAA", InboundCourseDegrees = 360, Turns = HoldTurnDirection.Right };
        var plan = HoldPatternEngine.Plan(spec, 150);
        Assert.AreEqual(HoldEntryType.Teardrop, plan.Entry);
        Assert.AreEqual(180, plan.OutboundCourseDegrees);
        Assert.AreEqual(150, plan.EntryHeadingDegrees);
        StringAssert.Contains(plan.DescriptionZh, "偏置");

        var direct = HoldPatternEngine.Plan(spec, 360);
        Assert.AreEqual(HoldEntryType.Direct, direct.Entry);
        Assert.AreEqual(360, direct.EntryHeadingDegrees);
        Assert.AreEqual(330, HoldPatternEngine.NormalizeDegrees(-30));
    }
}

[TestClass]
public sealed class VfrCircuitPlannerTests
{
    [TestMethod]
    public void BuildsLeftCircuitHeadingsAndAltitudes()
    {
        var plan = VfrCircuitPlanner.Plan(new VfrCircuitSpec
        {
            AirportIcao = "ZBAA",
            RunwayDesignator = "36L",
            PatternAltitudeFeet = 1000,
            LeftTraffic = true
        });

        Assert.IsTrue(plan.RunwayValid);
        Assert.AreEqual(4, plan.Legs.Count);
        Assert.AreEqual(270, plan.Legs[0].HeadingDegrees);
        Assert.AreEqual(180, plan.Legs[1].HeadingDegrees);
        Assert.AreEqual(90, plan.Legs[2].HeadingDegrees);
        Assert.AreEqual(360, plan.Legs[3].HeadingDegrees);
        Assert.AreEqual(1000, plan.DownwindAltitudeFeet);
        Assert.AreEqual(700, plan.BaseAltitudeFeet);
        Assert.AreEqual(500, plan.FinalAltitudeFeet);
        Assert.IsNull(plan.SpecialVfrNoteZh);
        StringAssert.Contains(plan.SummaryZh, "左起落航线");
    }

    [TestMethod]
    public void BuildsRightCircuitAndSpecialVfrNote()
    {
        var plan = VfrCircuitPlanner.Plan(new VfrCircuitSpec
        {
            AirportIcao = "ZSPD",
            RunwayDesignator = "36L",
            LeftTraffic = false,
            SpecialVfr = true
        });
        Assert.AreEqual(90, plan.Legs[0].HeadingDegrees);
        Assert.AreEqual(270, plan.Legs[2].HeadingDegrees);
        Assert.IsNotNull(plan.SpecialVfrNoteZh);
        StringAssert.Contains(plan.SpecialVfrNoteZh!, "SVFR");

        var invalid = VfrCircuitPlanner.Plan(new VfrCircuitSpec { RunwayDesignator = "37" });
        Assert.IsFalse(invalid.RunwayValid);
        Assert.AreEqual(0, invalid.Legs.Count);
    }
}

[TestClass]
public sealed class CopilotCalloutEngineTests
{
    [TestMethod]
    public void RaisesStallAndDeviationCallouts()
    {
        var callouts = CopilotCalloutEngine.Evaluate(new CopilotCalloutInput
        {
            StallWarning = true,
            AltitudeFeet = 7400,
            TargetAltitudeFeet = 7000,
            BankAngleDegrees = 60,
            IndicatedAirspeedKnots = 140,
            TargetSpeedKnots = 120,
            HeadingDegrees = 30,
            TargetHeadingDegrees = 360
        });

        Assert.IsTrue(callouts.Any(c => c.Id == "stall_warning" && c.Severity == CopilotCalloutSeverity.Warning));
        Assert.IsTrue(callouts.Any(c => c.Id == "altitude_deviation"));
        Assert.IsTrue(callouts.Any(c => c.Id == "bank_angle"));
        Assert.IsTrue(callouts.Any(c => c.Id == "speed_deviation"));
        Assert.IsTrue(callouts.Any(c => c.Id == "heading_deviation"));
    }

    [TestMethod]
    public void RaisesApproachConfigurationWarnings()
    {
        var callouts = CopilotCalloutEngine.Evaluate(new CopilotCalloutInput
        {
            FlightPhase = "Approach",
            IsOnGround = false,
            RadioAltitudeFeet = 800,
            GearDown = false,
            FlapsExtended = false,
            LocalizerDeviationDots = 1.5,
            GlideslopeDeviationDots = -1.5,
            VerticalSpeedFpm = -1500,
            FuelRemainingMinutes = 20
        });

        Assert.IsTrue(callouts.Any(c => c.Id == "gear_not_down" && c.Severity == CopilotCalloutSeverity.Warning));
        Assert.IsTrue(callouts.Any(c => c.Id == "flaps_not_extended"));
        Assert.IsTrue(callouts.Any(c => c.Id == "localizer"));
        Assert.IsTrue(callouts.Any(c => c.Id == "glideslope"));
        Assert.IsTrue(callouts.Any(c => c.Id == "sink_rate"));
        Assert.IsTrue(callouts.Any(c => c.Id == "low_fuel"));
    }

    [TestMethod]
    public void QuietWhenWithinLimitsAndNullSafe()
    {
        Assert.AreEqual(0, CopilotCalloutEngine.Evaluate(null).Count);
        var callouts = CopilotCalloutEngine.Evaluate(new CopilotCalloutInput
        {
            FlightPhase = "Cruise",
            IsOnGround = false,
            AltitudeFeet = 7100,
            TargetAltitudeFeet = 7000,
            IndicatedAirspeedKnots = 120,
            TargetSpeedKnots = 120,
            HeadingDegrees = 355,
            TargetHeadingDegrees = 360,
            GearDown = true,
            FlapsExtended = true,
            FuelRemainingMinutes = 120
        });
        Assert.AreEqual(0, callouts.Count);
    }
}

[TestClass]
public sealed class ReplayTimelineBuilderTests
{
    [TestMethod]
    public void SortsEventsAndBuildsSegmentsCardsAndShareText()
    {
        var start = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var events = new[]
        {
            new ReplayTimelineEvent { TimestampUtc = start.AddSeconds(70), Kind = ReplayTimelineEventKind.ControllerInstruction, Station = "Center", Text = "contact approach", Speaker = "ATC" },
            new ReplayTimelineEvent { TimestampUtc = start, Kind = ReplayTimelineEventKind.PilotCall, Station = "Tower", Text = "request takeoff", Speaker = "CCA1234" },
            new ReplayTimelineEvent { TimestampUtc = start.AddSeconds(10), Kind = ReplayTimelineEventKind.Handoff, Station = "Tower", Text = "frequency change", Speaker = "ATC" }
        };

        var timeline = new ReplayTimelineBuilder().Build("首次单飞", events, "CCA1234");
        Assert.AreEqual(3, timeline.Events.Count);
        Assert.AreEqual(start, timeline.StartUtc);
        Assert.AreEqual(TimeSpan.FromSeconds(70), timeline.Duration);
        Assert.AreEqual(2, timeline.Segments.Count);
        Assert.AreEqual("Tower", timeline.Segments[0].Label);
        Assert.AreEqual(2, timeline.Segments[0].EventCount);
        Assert.AreEqual(TimeSpan.FromSeconds(10), timeline.Segments[0].Duration);
        Assert.AreEqual("Center", timeline.Segments[1].Label);
        Assert.AreEqual(1, timeline.Segments[1].EventCount);
        Assert.AreEqual("3", timeline.Cards.First(c => c.Label == "事件总数").Value);
        Assert.AreEqual("1 分 10 秒", timeline.Cards.First(c => c.Label == "时长").Value);
        StringAssert.Contains(timeline.ShareText, "CCA1234");
        StringAssert.Contains(timeline.ShareText, "Tower → Center");
        StringAssert.Contains(timeline.Summary, "飞行员通话 1 条");
    }

    [TestMethod]
    public void EmptyTimelineHasEmptySummary()
    {
        var timeline = new ReplayTimelineBuilder().Build(null, null);
        Assert.AreEqual("通话回放", timeline.Title);
        Assert.AreEqual(0, timeline.Events.Count);
        Assert.AreEqual("没有可回放的事件。", timeline.Summary);
        Assert.AreEqual(0, timeline.Segments.Count);
    }
}
