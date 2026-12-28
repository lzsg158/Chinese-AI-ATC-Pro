using System.Globalization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class AtcPhraseologyTemplateTests
{
    private readonly AtcPhraseologyTemplateService _service = new();

    [TestMethod]
    public void GoldenRoute_ZbaaToZsss_UsesResolvedUnitsFrequenciesAndOrderedHandoffs()
    {
        AssertGoldenRoute("CN-APT-0017", "CN-APT-0074", 10);
    }

    [TestMethod]
    public void GoldenRoute_ZgggToZgsha_SupportsMultiSegmentAreaControlHandoffs()
    {
        var resolution = AssertGoldenRoute("CN-APT-0033", "CN-APT-0035", 11);

        var areaSegments = resolution.Segments
            .Where(segment => segment.UnitKind == AtcAirspaceUnitKind.AreaControl)
            .ToList();
        Assert.IsTrue(areaSegments.Count >= 4, "广州—长沙样板航线应包含多段区调移交。");
        Assert.IsTrue(
            areaSegments.Zip(areaSegments.Skip(1), (left, right) => left.DisplayName == right.DisplayName
                && left.FrequencyMHz != right.FrequencyMHz).Any(pair => pair),
            "同一区调的多段移交应使用不同数据频点。");
    }

    [TestMethod]
    public void MissingClearanceFields_DegradesWithoutFabricatingClearance()
    {
        var context = new AtcPhraseologyClearanceContext
        {
            Status = ClearanceValidationStatus.ValidatedForControllerReview,
            Scenario = AtcPhraseologyScenario.ClearanceInstruction
        };
        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.RequestTakeoff),
            Scenario = AtcPhraseologyScenario.ClearanceInstruction,
            ClearanceContext = context
        });

        Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
        Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
        Assert.IsFalse(result.Text.Contains("放行许可，目的地", StringComparison.Ordinal));
        Assert.IsFalse(result.Text.Contains("应答机", StringComparison.Ordinal));
        Assert.IsFalse(result.Text.Contains("初始高度", StringComparison.Ordinal));
        StringAssert.Contains(result.Text, "数据不完整");
        StringAssert.Contains(result.Text, "保持等待");
        Assert.IsTrue(result.Issues.Any(issue =>
            issue.Code == AtcPhraseologyIssueCodes.ClearanceDestinationMissing));
        Assert.IsTrue(result.Issues.Any(issue =>
            issue.Code == AtcPhraseologyIssueCodes.ClearanceRouteMissing));
        Assert.IsTrue(result.Issues.Any(issue =>
            issue.Code == AtcPhraseologyIssueCodes.ClearanceInitialAltitudeMissing));
        Assert.IsTrue(result.Issues.Any(issue =>
            issue.Code == AtcPhraseologyIssueCodes.ClearanceSquawkMissing));
    }

    [TestMethod]
    public void MissingClearanceContext_DoesNotGrantTakeoffOrLanding()
    {
        foreach (var scenario in new[]
                 {
                     AtcPhraseologyScenario.TakeoffInstruction,
                     AtcPhraseologyScenario.LandingInstruction
                 })
        {
            var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
            {
                Request = Request(AtcIntent.RequestTakeoff),
                Scenario = scenario,
                ClearanceContext = null
            });

            Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
            Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
            Assert.IsNull(result.AuthorizedValues);
            Assert.IsFalse(result.Text.Contains("可以起飞", StringComparison.Ordinal));
            Assert.IsFalse(result.Text.Contains("可以着陆", StringComparison.Ordinal));
            StringAssert.Contains(result.Text, "保持等待");
            Assert.IsTrue(result.Issues.Any(issue =>
                issue.Code == AtcPhraseologyIssueCodes.ClearanceContextMissing));
        }
    }

    [TestMethod]
    public void MissingTakeoffRunwayAndWind_DegradesWithoutClearance()
    {
        var context = new AtcPhraseologyClearanceContext
        {
            Status = ClearanceValidationStatus.ValidatedForControllerReview,
            Scenario = AtcPhraseologyScenario.TakeoffInstruction
        };
        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.RequestTakeoff),
            Scenario = AtcPhraseologyScenario.TakeoffInstruction,
            ClearanceContext = context,
            RouteResolution = Resolve("CN-APT-0017", "CN-APT-0074"),
            CurrentSegmentIndex = 2
        });

        Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
        Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
        Assert.IsFalse(result.Text.Contains("可以起飞", StringComparison.Ordinal));
        StringAssert.Contains(result.Text, "数据不完整");
        StringAssert.Contains(result.Text, "待核实");
        StringAssert.Contains(result.Text, "保持等待");
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == AtcPhraseologyIssueCodes.RunwayMissing));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == AtcPhraseologyIssueCodes.WindMissing));
    }

    [TestMethod]
    public void RejectedAuthorizationContext_IsNotTreatedAsPermission()
    {
        var context = new AtcPhraseologyClearanceContext
        {
            Status = ClearanceValidationStatus.Rejected,
            Scenario = AtcPhraseologyScenario.TakeoffInstruction,
            Runway = "36",
            WindDirectionDegrees = 360,
            WindSpeedKnots = 5
        };
        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.RequestTakeoff),
            Scenario = AtcPhraseologyScenario.TakeoffInstruction,
            ClearanceContext = context
        });

        Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
        Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
        Assert.IsFalse(result.Text.Contains("可以起飞", StringComparison.Ordinal));
        Assert.IsTrue(result.Issues.Any(issue =>
            issue.Code == AtcPhraseologyIssueCodes.ClearanceNotValidated));
    }

    [TestMethod]
    public void ReportedValues_AreNeverUsedAsAuthorization()
    {
        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = new AtcRequest
            {
                RawText = "国航1501，高度3000，跑道36，申请起飞",
                Callsign = "CCA1501",
                Intent = AtcIntent.RequestTakeoff,
                ReportedAltitudeFeet = 3000,
                ReportedSpeedKnots = 180,
                ReportedHeadingDegrees = 360,
                ReportedRunway = "36",
                ReportedRoute = "A1"
            },
            Scenario = AtcPhraseologyScenario.TakeoffInstruction
        });

        Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
        Assert.IsFalse(result.SafetyNote.UsesReportedValuesAsAuthorization);
        Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
        Assert.AreEqual(3000, result.ReportedValues.ReportedAltitudeFeet);
        Assert.AreEqual("36", result.ReportedValues.ReportedRunway);
        Assert.IsNull(result.AuthorizedValues);
        Assert.IsFalse(result.Text.Contains("可以起飞", StringComparison.Ordinal));
    }

    [TestMethod]
    public void UnknownRoute_ReturnsUnavailableWithoutFabricatedNextUnit()
    {
        var frequencyPlan = LoadFrequencyPlan();
        var airspace = LoadAirspacePlan();
        var resolution = RealAtcRouteResolver.Resolve(airspace, "CN-APT-0017", "CN-APT-0033", frequencyPlan);
        Assert.AreEqual(RealAtcRouteStatus.Unavailable, resolution.Status);

        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.Handoff,
            RouteResolution = resolution,
            CurrentSegmentIndex = 0
        });

        Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == RealAtcRouteResolver.RouteNotVerifiedCode));
        Assert.IsNull(result.NextControllerUnitDisplayName);
        Assert.IsNull(result.NextFrequencyMHz);
        Assert.IsFalse(result.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.IsFalse(result.Text.Contains("联系", StringComparison.Ordinal));
        StringAssert.Contains(result.Text, "待人工接管");
    }

    [TestMethod]
    public void RouteResolutionWithIssues_NeverGeneratesContactNextUnit()
    {
        var valid = Resolve("CN-APT-0017", "CN-APT-0074");
        Assert.AreEqual(RealAtcRouteStatus.Available, valid.Status);
        var invalid = new RealAtcRouteResolution(
            RealAtcRouteStatus.Available,
            valid.RouteId,
            valid.OriginAirportId,
            valid.DestinationAirportId,
            valid.Segments,
            new[] { new AtcAirspaceIssue("TEST_ROUTE_ISSUE", "测试链路问题") });

        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.Handoff,
            RouteResolution = invalid,
            CurrentSegmentIndex = 4
        });

        Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "TEST_ROUTE_ISSUE"));
        Assert.IsFalse(result.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.IsNull(result.NextControllerUnitDisplayName);
        Assert.IsFalse(result.Text.Contains("联系", StringComparison.Ordinal));
    }

    [TestMethod]
    public void NaturalRouteEndpoint_DoesNotReportMissingNextSegmentOrManualTakeover()
    {
        var valid = Resolve("CN-APT-0017", "CN-APT-0074");
        var finalSegment = valid.Segments[^1];
        var single = new RealAtcRouteResolution(
            RealAtcRouteStatus.Available,
            "ROUTE-NATURAL-END",
            valid.OriginAirportId,
            valid.DestinationAirportId,
            new[] { finalSegment },
            Array.Empty<AtcAirspaceIssue>());

        var instruction = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.TaxiInstruction,
            ClearanceContext = ContextFor(AtcPhraseologyScenario.TaxiInstruction),
            RouteResolution = single,
            CurrentSegmentIndex = 0
        });

        Assert.AreEqual(AtcPhraseologyStatus.Ready, instruction.Status);
        Assert.IsTrue(instruction.IsNaturalRouteEndpoint);
        Assert.AreEqual(0, instruction.Issues.Count);
        Assert.IsNull(instruction.NextControllerUnitDisplayName);
        Assert.IsNull(instruction.NextFrequencyMHz);
        Assert.IsFalse(instruction.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.IsFalse(instruction.Text.Contains("待人工接管", StringComparison.Ordinal));

        var handoff = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.Handoff,
            RouteResolution = single,
            CurrentSegmentIndex = 0
        });

        Assert.AreEqual(AtcPhraseologyStatus.Ready, handoff.Status);
        Assert.IsTrue(handoff.IsNaturalRouteEndpoint);
        Assert.AreEqual(0, handoff.Issues.Count);
        Assert.IsNull(handoff.NextControllerUnitDisplayName);
        Assert.IsFalse(handoff.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.IsFalse(handoff.Text.Contains("待人工接管", StringComparison.Ordinal));
        StringAssert.Contains(handoff.Text, "最后管制段");
    }

    [TestMethod]
    public void DeclaredHandoffMissingNextSegment_DegradesAsChainError()
    {
        var valid = Resolve("CN-APT-0017", "CN-APT-0074");
        var final = valid.Segments[^1];
        var declared = new RealAtcResolvedSegment(
            final.Sequence,
            final.SegmentId,
            final.UnitId,
            final.UnitKind,
            final.DisplayName,
            final.Region,
            final.ParentUnitId,
            final.FrequencyMHz,
            final.SpacingKHz,
            final.FrequencyOrigin,
            "SEG-DECLARED-BUT-MISSING");
        var single = new RealAtcRouteResolution(
            RealAtcRouteStatus.Available,
            "ROUTE-DECLARED-MISSING",
            valid.OriginAirportId,
            valid.DestinationAirportId,
            new[] { declared },
            Array.Empty<AtcAirspaceIssue>());

        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.Handoff,
            RouteResolution = single,
            CurrentSegmentIndex = 0
        });

        Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
        Assert.IsFalse(result.IsNaturalRouteEndpoint);
        Assert.IsTrue(result.Issues.Any(issue =>
            issue.Code == AtcPhraseologyIssueCodes.HandoffChainMismatch));
        Assert.IsTrue(result.Issues.Any(issue =>
            issue.Code == AtcPhraseologyIssueCodes.NextSegmentUnavailable));
        Assert.IsNull(result.NextControllerUnitDisplayName);
        Assert.IsNull(result.NextFrequencyMHz);
        Assert.IsFalse(result.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
        StringAssert.Contains(result.Text, "待人工接管");
    }

    [TestMethod]
    public void NonHandoffInstructions_DoNotAttachHandoffOrManualTakeover()
    {
        var resolution = Resolve("CN-APT-0017", "CN-APT-0074");
        var cases = new[]
        {
            AtcPhraseologyScenario.LineUpAndWaitInstruction,
            AtcPhraseologyScenario.RunwayCrossingInstruction,
            AtcPhraseologyScenario.CancelClearance,
            AtcPhraseologyScenario.CenterInstruction,
            AtcPhraseologyScenario.LandingInstruction,
            AtcPhraseologyScenario.PushbackInstruction
        };

        foreach (var scenario in cases)
        {
            var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
            {
                Request = Request(AtcIntent.ReportAltitude),
                Scenario = scenario,
                ClearanceContext = scenario == AtcPhraseologyScenario.PushbackInstruction
                    ? BaseContext(scenario)
                    : ContextFor(scenario),
                RouteResolution = resolution,
                CurrentSegmentIndex = 0
            });

            Assert.IsFalse(result.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff),
                $"{scenario} 不应自动附带移交话术");
            Assert.IsFalse(result.Text.Contains("联系", StringComparison.Ordinal),
                $"{scenario} 播报文本不应自动联系下一单位");
        }

        var pushback = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.RequestPushback),
            Scenario = AtcPhraseologyScenario.PushbackInstruction,
            ClearanceContext = BaseContext(AtcPhraseologyScenario.PushbackInstruction),
            RouteResolution = resolution,
            CurrentSegmentIndex = 0
        });
        StringAssert.Contains(pushback.Text, "等待滑行指令");
        Assert.IsFalse(pushback.Text.Contains("联系", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ConditionalHandoff_UsesTimingForTakeoffLandingApproachAndGoAround()
    {
        var resolution = Resolve("CN-APT-0017", "CN-APT-0074");
        var takeoff = HandoffResult(resolution, 2, AtcPhraseologyHandoffCondition.AfterTakeoff);
        StringAssert.Contains(takeoff.Text, $"起飞后联系{resolution.Segments[3].DisplayName}");
        StringAssert.Contains(takeoff.Text, "起飞后联系");
        Assert.AreEqual(AtcPhraseologyHandoffCondition.AfterTakeoff, takeoff.HandoffCondition);
        Assert.IsTrue(takeoff.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.IsTrue(takeoff.ExpectedReadbacks.Any(item => item.Field == "NextController"));
        Assert.IsTrue(takeoff.ExpectedReadbacks.Any(item => item.Field == "NextFrequency"));

        var landing = HandoffResult(resolution, 8, AtcPhraseologyHandoffCondition.AfterLanding);
        StringAssert.Contains(landing.Text, $"落地后联系{resolution.Segments[9].DisplayName}");
        Assert.AreEqual(AtcPhraseologyHandoffCondition.AfterLanding, landing.HandoffCondition);

        var approach = HandoffResult(resolution, 7, AtcPhraseologyHandoffCondition.AfterEstablished);
        StringAssert.Contains(approach.Text, $"建立后联系{resolution.Segments[8].DisplayName}");
        Assert.AreEqual(AtcPhraseologyHandoffCondition.AfterEstablished, approach.HandoffCondition);

        var goAround = HandoffResult(resolution, 2, AtcPhraseologyHandoffCondition.AfterGoAround);
        StringAssert.Contains(goAround.Text, $"复飞后联系{resolution.Segments[3].DisplayName}");
        Assert.AreEqual(AtcPhraseologyHandoffCondition.AfterGoAround, goAround.HandoffCondition);

        var inferred = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.Handoff,
            ClearanceContext = BaseContext(AtcPhraseologyScenario.TakeoffInstruction),
            RouteResolution = resolution,
            CurrentSegmentIndex = 2
        });
        StringAssert.Contains(inferred.Text, "起飞后联系");
        Assert.AreEqual(AtcPhraseologyHandoffCondition.AfterTakeoff, inferred.HandoffCondition);

        var explicitImmediateInTakeoffContext = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.Handoff,
            HandoffCondition = AtcPhraseologyHandoffCondition.Immediate,
            ClearanceContext = BaseContext(AtcPhraseologyScenario.TakeoffInstruction),
            RouteResolution = resolution,
            CurrentSegmentIndex = 2
        });
        Assert.IsFalse(explicitImmediateInTakeoffContext.Text.Contains("起飞后联系"));
        StringAssert.Contains(explicitImmediateInTakeoffContext.Text, "联系");
        Assert.AreEqual(
            AtcPhraseologyHandoffCondition.Immediate,
            explicitImmediateInTakeoffContext.HandoffCondition);

        var goAroundReport = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.GoAround),
            Scenario = AtcPhraseologyScenario.GoAroundReport,
            RouteResolution = resolution,
            CurrentSegmentIndex = 2
        });
        Assert.IsFalse(goAroundReport.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.IsFalse(goAroundReport.Text.Contains("联系", StringComparison.Ordinal));
    }

    [TestMethod]
    public void RouteDataDrivesUnitNameAndFrequency_NotHardcoded()
    {
        var resolution = new RealAtcRouteResolution(
            RealAtcRouteStatus.Available,
            "ROUTE-SYNTHETIC",
            "CN-APT-TEST-A",
            "CN-APT-TEST-B",
            new[]
            {
                new RealAtcResolvedSegment(
                    1,
                    "SEG-SYNTHETIC-1",
                    "UNIT-SYNTHETIC-1",
                    AtcAirspaceUnitKind.AreaControl,
                    "测试区调单位甲",
                    "CN-TEST",
                    null,
                    134.125m,
                    25m,
                    RealAtcAirspaceValidator.ExpectedOrigin,
                    "SEG-SYNTHETIC-2"),
                new RealAtcResolvedSegment(
                    2,
                    "SEG-SYNTHETIC-2",
                    "UNIT-SYNTHETIC-2",
                    AtcAirspaceUnitKind.Approach,
                    "测试进近单位乙",
                    "CN-TEST",
                    null,
                    135.500m,
                    25m,
                    RealAtcAirspaceValidator.ExpectedOrigin,
                    null)
            },
            Array.Empty<AtcAirspaceIssue>());

        var instruction = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.CenterInstruction,
            ClearanceContext = CenterContext(AtcPhraseologyScenario.CenterInstruction),
            RouteResolution = resolution,
            CurrentSegmentIndex = 0
        });

        Assert.AreEqual(AtcPhraseologyStatus.Ready, instruction.Status);
        Assert.AreEqual("测试区调单位甲", instruction.ControllerUnitDisplayName);
        Assert.AreEqual(134.125m, instruction.FrequencyMHz);
        Assert.AreEqual("测试进近单位乙", instruction.NextControllerUnitDisplayName);
        Assert.AreEqual(135.500m, instruction.NextFrequencyMHz);
        var broadcast = instruction.Lines.First(line => line.Kind == AtcPhraseologyLineKind.Broadcast);
        Assert.AreEqual("测试区调单位甲", broadcast.ControllerUnitDisplayName);
        Assert.AreEqual(134.125m, broadcast.FrequencyMHz);
        Assert.IsFalse(instruction.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.IsFalse(instruction.Text.Contains("联系", StringComparison.Ordinal));
        Assert.IsFalse(instruction.Text.Contains("北京区调", StringComparison.Ordinal));
        Assert.IsFalse(instruction.Text.Contains("上海区调", StringComparison.Ordinal));

        var handoff = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.Handoff,
            HandoffCondition = AtcPhraseologyHandoffCondition.Immediate,
            RouteResolution = resolution,
            CurrentSegmentIndex = 0
        });

        Assert.AreEqual(AtcPhraseologyStatus.Ready, handoff.Status);
        Assert.AreEqual("测试区调单位甲", handoff.ControllerUnitDisplayName);
        Assert.AreEqual(134.125m, handoff.FrequencyMHz);
        Assert.AreEqual("测试进近单位乙", handoff.NextControllerUnitDisplayName);
        Assert.AreEqual(135.500m, handoff.NextFrequencyMHz);
        Assert.IsTrue(handoff.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.AreEqual(AtcPhraseologyHandoffCondition.Immediate, handoff.HandoffCondition);
        StringAssert.Contains(handoff.Text, "联系测试进近单位乙");
        StringAssert.Contains(handoff.Text, "135.500");
        Assert.IsFalse(handoff.Text.Contains("北京区调", StringComparison.Ordinal));
        Assert.IsFalse(handoff.Text.Contains("上海区调", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ReadbackError_IsCorrectedDeterministically()
    {
        var instruction = new ReadbackInstruction
        {
            Id = "RB-1",
            Callsign = "CCA1501",
            AltitudeFeet = 3000
        };
        var verification = new ReadbackVerificationResult
        {
            InstructionId = instruction.Id,
            Status = ReadbackStatus.Incorrect,
            Mismatches = new[]
            {
                new ReadbackMismatch(ReadbackField.Altitude, "3000", "3600", false)
            }
        };
        var request = new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.ReadbackCorrection,
            ReadbackCase = new AtcPhraseologyReadbackCase(instruction, verification)
        };

        var first = _service.FormatPreview(request);
        var second = _service.FormatPreview(request);

        Assert.AreEqual(AtcPhraseologyStatus.Ready, first.Status);
        Assert.AreEqual(first.Text, second.Text);
        Assert.IsTrue(first.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.ReadbackCorrection));
        StringAssert.Contains(first.Text, "3000");
        StringAssert.Contains(first.Text, "3600");
        StringAssert.Contains(first.Text, "复诵");
        Assert.IsFalse(first.SafetyNote.IsClearanceAuthorized);
    }

    [TestMethod]
    public void MissingReadbackCase_DegradesWithoutCorrection()
    {
        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.ReadbackCorrection
        });

        Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == AtcPhraseologyIssueCodes.ReadbackCaseMissing));
        StringAssert.Contains(result.Text, "数据不完整");
    }

    [TestMethod]
    public void BroadcastText_ContainsNoInternalDisclaimerWords()
    {
        var resolution = Resolve("CN-APT-0017", "CN-APT-0074");
        var scenarios = new[]
        {
            AtcPhraseologyScenario.ClearanceRequest,
            AtcPhraseologyScenario.ClearanceInstruction,
            AtcPhraseologyScenario.PushbackRequest,
            AtcPhraseologyScenario.PushbackInstruction,
            AtcPhraseologyScenario.TaxiRequest,
            AtcPhraseologyScenario.TaxiInstruction,
            AtcPhraseologyScenario.LineUpAndWaitInstruction,
            AtcPhraseologyScenario.RunwayCrossingInstruction,
            AtcPhraseologyScenario.TakeoffInstruction,
            AtcPhraseologyScenario.DepartureInstruction,
            AtcPhraseologyScenario.CenterInstruction,
            AtcPhraseologyScenario.ApproachInstruction,
            AtcPhraseologyScenario.LandingInstruction,
            AtcPhraseologyScenario.GoAroundReport,
            AtcPhraseologyScenario.CancelClearance,
            AtcPhraseologyScenario.ReadbackCorrection,
            AtcPhraseologyScenario.Handoff
        };
        var forbidden = new[] { "城市级 ACC", "项目模拟", "模拟频率", "这不是许可" };

        foreach (var scenario in scenarios)
        {
            var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
            {
                Request = Request(AtcIntent.ReportAltitude),
                Scenario = scenario,
                ClearanceContext = ContextFor(scenario),
                RouteResolution = resolution,
                CurrentSegmentIndex = 0
            });

            foreach (var word in forbidden)
                Assert.IsFalse(result.Text.Contains(word, StringComparison.Ordinal),
                    $"{scenario} 播报文本不得包含内部或免责声明字样：{word}");
        }
    }


    [TestMethod]
    public void ContradictoryOrWrongScenarioContext_CannotAuthorizeTakeoff()
    {
        var context = ContextFor(AtcPhraseologyScenario.TakeoffInstruction);
        foreach (var invalid in new[]
        {
            context with { Scenario = AtcPhraseologyScenario.LandingInstruction },
            context with { ValidationFailures = new[] { ClearanceValidationFailure.RunwayNotClear } }
        })
        {
            var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
            {
                Request = Request(AtcIntent.RequestTakeoff),
                Scenario = AtcPhraseologyScenario.TakeoffInstruction,
                ClearanceContext = invalid
            });
            Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
            Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
            Assert.IsNull(result.AuthorizedValues);
            Assert.IsFalse(result.Text.Contains("可以起飞", StringComparison.Ordinal));
            Assert.AreEqual(0, result.ExpectedReadbacks.Count);
        }
    }

    [TestMethod]
    public void InvalidRouteOrMissingCurrentIndex_BlocksAuthorizedInstruction()
    {
        var valid = Resolve("CN-APT-0017", "CN-APT-0074");
        var invalid = valid with { Status = RealAtcRouteStatus.Unavailable };
        var context = ContextFor(AtcPhraseologyScenario.TakeoffInstruction);
        foreach (var input in new[]
        {
            new AtcPhraseologyTemplateRequest { RouteResolution = invalid, CurrentSegmentIndex = 2 },
            new AtcPhraseologyTemplateRequest { RouteResolution = valid },
            new AtcPhraseologyTemplateRequest { RouteResolution = valid, CurrentSegmentIndex = -1 }
        })
        {
            var result = _service.FormatPreview(input with
            {
                Request = Request(AtcIntent.RequestTakeoff),
                Scenario = AtcPhraseologyScenario.TakeoffInstruction,
                ClearanceContext = context
            });
            Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
            Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
            Assert.IsNull(result.AuthorizedValues);
            Assert.IsFalse(result.Text.Contains("可以起飞", StringComparison.Ordinal));
        }
    }

    [TestMethod]
    public void Pushback_WithTaxiFields_DoesNotAuthorizeTaxi()
    {
        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.RequestPushback),
            Scenario = AtcPhraseologyScenario.PushbackInstruction,
            ClearanceContext = ContextFor(AtcPhraseologyScenario.PushbackInstruction)
        });
        Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized, "模板测试不代表真实授权。");
        Assert.IsNull(result.AuthorizedValues);
        StringAssert.Contains(result.Text, "推出后等待滑行指令");
        Assert.IsFalse(result.Text.Contains("沿A1", StringComparison.Ordinal));
        Assert.IsFalse(result.ExpectedReadbacks.Any(item => item.Field == "TaxiRoute" || item.Field == "HoldShortPoint"));
    }

    [TestMethod]
    public void ForbiddenCallsign_DoesNotReappearInDegradedBroadcast()
    {
        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude) with { Callsign = "模拟频率" },
            Scenario = AtcPhraseologyScenario.CheckIn
        });
        Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
        Assert.IsFalse(result.Text.Contains("模拟频率", StringComparison.Ordinal));
        Assert.AreEqual(0, result.ExpectedReadbacks.Count);
    }

    [TestMethod]
    public void ApproachAltitudeDirectionWithoutTargetOrInvalidDirection_Degrades()
    {
        foreach (var context in new[]
        {
            ContextFor(AtcPhraseologyScenario.ApproachInstruction) with
            { AltitudeInstruction = AtcPhraseologyAltitudeInstruction.Descend },
            ContextFor(AtcPhraseologyScenario.ApproachInstruction) with
            { AssignedAltitudeFeet = 3000, AltitudeInstruction = (AtcPhraseologyAltitudeInstruction)99 }
        })
        {
            var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
            {
                Request = Request(AtcIntent.ReportAltitude),
                Scenario = AtcPhraseologyScenario.ApproachInstruction,
                ClearanceContext = context
            });
            Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
            Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
            Assert.IsNull(result.AuthorizedValues);
        }
    }

    [TestMethod]
    public void NonProjectOrOffGridFrequency_CannotBeBroadcast()
    {
        var valid = Resolve("CN-APT-0017", "CN-APT-0074");
        foreach (var invalid in new[]
        {
            valid.Segments[2] with { FrequencyOrigin = "untrusted" },
            valid.Segments[2] with { FrequencyMHz = 125.001m, SpacingKHz = 25m }
        })
        {
            var segments = valid.Segments.ToArray();
            segments[2] = invalid;
            var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
            {
                Request = Request(AtcIntent.RequestTakeoff),
                Scenario = AtcPhraseologyScenario.TakeoffInstruction,
                ClearanceContext = ContextFor(AtcPhraseologyScenario.TakeoffInstruction),
                RouteResolution = valid with { Segments = segments },
                CurrentSegmentIndex = 2
            });
            Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
            Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
            Assert.IsNull(result.FrequencyMHz);
        }
    }

    [TestMethod]
    public void PublicEntry_ReviewStatusAloneCannotIssueAnyClearance()
    {
        foreach (var scenario in new[]
        {
            AtcPhraseologyScenario.ClearanceInstruction, AtcPhraseologyScenario.PushbackInstruction,
            AtcPhraseologyScenario.TaxiInstruction, AtcPhraseologyScenario.LineUpAndWaitInstruction,
            AtcPhraseologyScenario.TakeoffInstruction, AtcPhraseologyScenario.DepartureInstruction,
            AtcPhraseologyScenario.CenterInstruction, AtcPhraseologyScenario.ApproachInstruction,
            AtcPhraseologyScenario.LandingInstruction, AtcPhraseologyScenario.RunwayCrossingInstruction,
            AtcPhraseologyScenario.CancelClearance
        })
        {
            var request = new AtcPhraseologyTemplateRequest
            {
                Request = Request(AtcIntent.ReportAltitude),
                Scenario = scenario,
                ClearanceContext = ContextFor(scenario)
            };
            var result = _service.Generate(request);
            Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status, scenario.ToString());
            Assert.IsFalse(result.SafetyNote.IsClearanceAuthorized);
            Assert.IsNull(result.AuthorizedValues);
            Assert.AreEqual(0, result.ExpectedReadbacks.Count);
            Assert.IsFalse(result.Lines.Any(line => line.Kind != AtcPhraseologyLineKind.Degraded));
        }
    }

    [TestMethod]
    public void PublicHandoff_ValidRouteAndCallerTimingAreNotAuthorization()
    {
        var resolution = Resolve("CN-APT-0017", "CN-APT-0074");
        var result = _service.Generate(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.Handoff,
            ClearanceContext = ContextFor(AtcPhraseologyScenario.TakeoffInstruction),
            RouteResolution = resolution,
            CurrentSegmentIndex = 2,
            HandoffCondition = AtcPhraseologyHandoffCondition.Immediate
        });
        Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
        Assert.IsTrue(result.RequiresOperationalValidation);
        Assert.IsTrue(result.Issues.Any(x => x.Code == "HANDOFF_AUTHORIZATION_MISSING"));
        Assert.IsFalse(result.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
        Assert.AreEqual(0, result.ExpectedReadbacks.Count);
        Assert.IsNull(result.HandoffCondition);
    }

    [TestMethod]
    public void ReportBoundaries_AlignWithReadbackRules()
    {
        var speedZero = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportSpeed) with { ReportedSpeedKnots = 0 },
            Scenario = AtcPhraseologyScenario.ReportSpeed
        });
        Assert.AreEqual(AtcPhraseologyStatus.Degraded, speedZero.Status);
        Assert.IsTrue(speedZero.Issues.Any(issue => issue.Code == AtcPhraseologyIssueCodes.SpeedInvalid));

        var heading360 = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportHeading) with { ReportedHeadingDegrees = 360 },
            Scenario = AtcPhraseologyScenario.ReportHeading
        });
        Assert.AreEqual(AtcPhraseologyStatus.Degraded, heading360.Status);
        Assert.IsTrue(heading360.Issues.Any(issue => issue.Code == AtcPhraseologyIssueCodes.HeadingInvalid));

        var speedOne = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportSpeed) with { ReportedSpeedKnots = 1 },
            Scenario = AtcPhraseologyScenario.ReportSpeed
        });
        Assert.AreEqual(AtcPhraseologyStatus.Ready, speedOne.Status);
        StringAssert.Contains(speedOne.Text, "报告速度1节");
    }

    [TestMethod]
    public void RunwayFormat_PreservesAuthoredLeadingZero()
    {
        var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.RequestTaxi),
            Scenario = AtcPhraseologyScenario.TaxiInstruction,
            ClearanceContext = ContextFor(AtcPhraseologyScenario.TaxiInstruction) with
            {
                TaxiRoute = "A1",
                HoldShortPoint = "跑道外等待点",
                Runway = "09"
            }
        });

        Assert.AreEqual(AtcPhraseologyStatus.Ready, result.Status);
        StringAssert.Contains(result.Text, "跑道09号");
        Assert.IsFalse(result.Text.Contains("跑道9号", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AltitudeFormat_IsRadioReadable_AndWindReadbackIsOptional()
    {
        var center = _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.CenterInstruction,
            ClearanceContext = CenterContext(AtcPhraseologyScenario.CenterInstruction)
        });
        StringAssert.Contains(center.Text, "上升至9000英尺");
        Assert.IsFalse(center.Text.Contains("9,000", StringComparison.Ordinal));

        foreach (var scenario in new[]
                 {
                     AtcPhraseologyScenario.TakeoffInstruction,
                     AtcPhraseologyScenario.LandingInstruction
                 })
        {
            var result = _service.FormatPreview(new AtcPhraseologyTemplateRequest
            {
                Request = Request(AtcIntent.RequestTakeoff),
                Scenario = scenario,
                ClearanceContext = ContextFor(scenario)
            });
            Assert.AreEqual(AtcPhraseologyStatus.Ready, result.Status);
            Assert.IsFalse(result.ExpectedReadbacks.First(item => item.Field == "WindDirection").Required);
            Assert.IsFalse(result.ExpectedReadbacks.First(item => item.Field == "WindSpeed").Required);
        }
    }

    [TestMethod]
    public void PublicRouteBinding_RejectsCopiedOrUnverifiedResolution()
    {
        var resolution = Resolve("CN-APT-0017", "CN-APT-0074");
        var request = new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.CheckIn),
            Scenario = AtcPhraseologyScenario.CheckIn,
            RouteResolution = resolution,
            CurrentSegmentIndex = 1
        };
        Assert.AreEqual(resolution.Segments[1].FrequencyMHz, _service.Generate(request).FrequencyMHz);
        var noCatalogue = RealAtcRouteResolver.Resolve(LoadAirspacePlan(),
            "CN-APT-0017", "CN-APT-0074");
        var changed = resolution.Segments.ToArray();
        changed[1] = changed[1] with { FrequencyMHz = 125.025m };
        foreach (var invalid in new[] { noCatalogue, resolution with { }, resolution with { Segments = changed } })
        {
            var result = _service.Generate(request with { RouteResolution = invalid });
            Assert.AreEqual(AtcPhraseologyStatus.Degraded, result.Status);
            Assert.IsNull(result.FrequencyMHz);
            Assert.IsNull(result.NextFrequencyMHz);
            Assert.IsNull(result.ControllerUnitId);
        }
    }

    private RealAtcRouteResolution AssertGoldenRoute(string origin, string destination, int expectedSegments)
    {
        var resolution = Resolve(origin, destination);
        Assert.AreEqual(RealAtcRouteStatus.Available, resolution.Status);
        Assert.AreEqual(0, resolution.Issues.Count);
        Assert.AreEqual(expectedSegments, resolution.Segments.Count);

        for (var index = 0; index < resolution.Segments.Count; index++)
        {
            var current = resolution.Segments[index];
            var isLast = index == resolution.Segments.Count - 1;
            var scenario = ScenarioForRouteIndex(index, resolution.Segments.Count);
            var instruction = _service.FormatPreview(new AtcPhraseologyTemplateRequest
            {
                Request = Request(AtcIntent.ReportAltitude),
                Scenario = scenario,
                ClearanceContext = scenario == AtcPhraseologyScenario.ClearanceInstruction
                    ? ClearanceContext() with
                    {
                        Destination = destination == "CN-APT-0074" ? "上海虹桥" : "长沙黄花",
                        RouteOrDepartureProcedure = destination == "CN-APT-0074" ? "京沪航路A" : "广长航路A"
                    }
                    : ContextFor(scenario),
                RouteResolution = resolution,
                CurrentSegmentIndex = index
            });

            Assert.AreEqual(AtcPhraseologyStatus.Ready, instruction.Status);
            Assert.AreEqual(resolution.RouteId, instruction.RouteId);
            Assert.AreEqual(current.SegmentId, instruction.CurrentSegmentId);
            Assert.AreEqual(current.UnitId, instruction.ControllerUnitId);
            Assert.AreEqual(current.DisplayName, instruction.ControllerUnitDisplayName);
            Assert.AreEqual(current.FrequencyMHz, instruction.FrequencyMHz);
            var broadcast = instruction.Lines.First(line => line.Kind == AtcPhraseologyLineKind.Broadcast);
            Assert.AreEqual(current.UnitId, broadcast.ControllerUnitId);
            Assert.AreEqual(current.DisplayName, broadcast.ControllerUnitDisplayName);
            Assert.AreEqual(current.FrequencyMHz, broadcast.FrequencyMHz);
            Assert.IsTrue(instruction.ExpectedReadbacks.Count > 0);
            Assert.IsTrue(instruction.RequiresOperationalValidation);
            Assert.IsFalse(instruction.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
            Assert.IsFalse(instruction.Text.Contains("联系", StringComparison.Ordinal));
            Assert.AreEqual(isLast, instruction.IsNaturalRouteEndpoint);
            Assert.AreEqual(0, instruction.Issues.Count);
            if (scenario == AtcPhraseologyScenario.ClearanceInstruction)
                StringAssert.Contains(instruction.Text,
                    destination == "CN-APT-0074" ? "上海虹桥" : "长沙黄花");

            var handoffCondition = isLast
                ? (AtcPhraseologyHandoffCondition?)null
                : HandoffConditionForRouteIndex(index, resolution.Segments.Count);
            var handoff = _service.FormatPreview(new AtcPhraseologyTemplateRequest
            {
                Request = Request(AtcIntent.ReportAltitude),
                Scenario = AtcPhraseologyScenario.Handoff,
                HandoffCondition = handoffCondition,
                RouteResolution = resolution,
                CurrentSegmentIndex = index
            });

            Assert.AreEqual(resolution.RouteId, handoff.RouteId);
            Assert.AreEqual(current.SegmentId, handoff.CurrentSegmentId);
            Assert.AreEqual(current.UnitId, handoff.ControllerUnitId);
            Assert.AreEqual(current.DisplayName, handoff.ControllerUnitDisplayName);
            Assert.AreEqual(current.FrequencyMHz, handoff.FrequencyMHz);
            Assert.IsFalse(handoff.RequiresOperationalValidation);
            Assert.IsFalse(handoff.SafetyNote.IsClearanceAuthorized);

            if (!isLast)
            {
                var next = resolution.Segments[index + 1];
                Assert.AreEqual(AtcPhraseologyStatus.Ready, handoff.Status,
                    $"第 {index} 段 {current.DisplayName} 应能生成已核实移交");
                Assert.IsFalse(handoff.IsNaturalRouteEndpoint);
                Assert.AreEqual(0, handoff.Issues.Count);
                Assert.AreEqual(handoffCondition, handoff.HandoffCondition);
                Assert.AreEqual(next.SegmentId, handoff.NextSegmentId);
                Assert.AreEqual(next.DisplayName, handoff.NextControllerUnitDisplayName);
                Assert.AreEqual(next.FrequencyMHz, handoff.NextFrequencyMHz);
                var handoffLine = handoff.Lines.Single(line => line.Kind == AtcPhraseologyLineKind.Handoff);
                Assert.AreEqual(current.UnitId, handoffLine.ControllerUnitId);
                Assert.AreEqual(current.FrequencyMHz, handoffLine.FrequencyMHz);
                var prefix = handoffCondition switch
                {
                    AtcPhraseologyHandoffCondition.AfterTakeoff => "起飞后联系",
                    AtcPhraseologyHandoffCondition.AfterLanding => "落地后联系",
                    AtcPhraseologyHandoffCondition.AfterEstablished => "建立后联系",
                    AtcPhraseologyHandoffCondition.AfterGoAround => "复飞后联系",
                    _ => "联系"
                };
                StringAssert.Contains(handoff.Text, $"{prefix}{next.DisplayName}");
                StringAssert.Contains(handoff.Text, next.FrequencyMHz.ToString("0.000", CultureInfo.InvariantCulture));
                Assert.IsTrue(handoff.ExpectedReadbacks.Any(item => item.Field == "NextController"));
                Assert.IsTrue(handoff.ExpectedReadbacks.Any(item => item.Field == "NextFrequency"));
            }
            else
            {
                Assert.AreEqual(AtcPhraseologyStatus.Ready, handoff.Status);
                Assert.IsTrue(handoff.IsNaturalRouteEndpoint);
                Assert.AreEqual(0, handoff.Issues.Count);
                Assert.IsNull(handoff.NextControllerUnitDisplayName);
                Assert.IsNull(handoff.NextFrequencyMHz);
                Assert.IsFalse(handoff.Lines.Any(line => line.Kind == AtcPhraseologyLineKind.Handoff));
                StringAssert.Contains(handoff.Text, "最后管制段");
                Assert.IsFalse(handoff.Text.Contains("待人工接管", StringComparison.Ordinal));
                Assert.IsFalse(handoff.Text.Contains("联系", StringComparison.Ordinal));
            }
        }

        return resolution;
    }

    private AtcPhraseologyResult HandoffResult(
        RealAtcRouteResolution resolution,
        int index,
        AtcPhraseologyHandoffCondition condition) =>
        _service.FormatPreview(new AtcPhraseologyTemplateRequest
        {
            Request = Request(AtcIntent.ReportAltitude),
            Scenario = AtcPhraseologyScenario.Handoff,
            HandoffCondition = condition,
            RouteResolution = resolution,
            CurrentSegmentIndex = index
        });

    private static AtcPhraseologyHandoffCondition HandoffConditionForRouteIndex(
        int index,
        int segmentCount) => index switch
    {
        2 => AtcPhraseologyHandoffCondition.AfterTakeoff,
        7 when segmentCount == 10 => AtcPhraseologyHandoffCondition.AfterEstablished,
        8 when segmentCount == 10 => AtcPhraseologyHandoffCondition.AfterLanding,
        8 when segmentCount == 11 => AtcPhraseologyHandoffCondition.AfterEstablished,
        9 when segmentCount == 11 => AtcPhraseologyHandoffCondition.AfterLanding,
        _ => AtcPhraseologyHandoffCondition.Immediate
    };

    private RealAtcRouteResolution Resolve(string origin, string destination)
    {
        var resolution = RealAtcRouteResolver.Resolve(
            LoadAirspacePlan(),
            origin,
            destination,
            LoadFrequencyPlan());
        return resolution;
    }

    private static string DataPath(string fileName) => Path.Combine(
        Path.GetDirectoryName(typeof(AtcPhraseologyTemplateTests).Assembly.Location)!,
        "data",
        fileName);

    private static FrequencyPlan LoadFrequencyPlan() =>
        FrequencyPlanJson.Deserialize(File.ReadAllText(DataPath("frequency-plan.json")));

    private static AtcAirspacePlan LoadAirspacePlan() =>
        RealAtcAirspaceJson.Deserialize(File.ReadAllText(DataPath("real-atc-airspace.json")));

    private static AtcRequest Request(AtcIntent intent) => new()
    {
        RawText = "国航1501，标准无线电检查",
        Callsign = "CCA1501",
        Intent = intent,
        Station = AtcStation.Unknown,
        Confidence = 0.9
    };

    private static AtcPhraseologyScenario ScenarioForRouteIndex(int index, int segmentCount) => index switch
    {
        0 => AtcPhraseologyScenario.ClearanceInstruction,
        1 => AtcPhraseologyScenario.TaxiInstruction,
        2 => AtcPhraseologyScenario.TakeoffInstruction,
        3 => AtcPhraseologyScenario.DepartureInstruction,
        _ when segmentCount == 10 && index == 7 => AtcPhraseologyScenario.ApproachInstruction,
        _ when segmentCount == 10 && index == 8 => AtcPhraseologyScenario.LandingInstruction,
        _ when segmentCount == 10 && index == 9 => AtcPhraseologyScenario.TaxiInstruction,
        _ when segmentCount == 11 && index == 8 => AtcPhraseologyScenario.ApproachInstruction,
        _ when segmentCount == 11 && index == 9 => AtcPhraseologyScenario.LandingInstruction,
        _ when segmentCount == 11 && index == 10 => AtcPhraseologyScenario.TaxiInstruction,
        _ => AtcPhraseologyScenario.CenterInstruction
    };

    private static AtcPhraseologyClearanceContext ContextFor(AtcPhraseologyScenario scenario) => scenario switch
    {
        AtcPhraseologyScenario.ClearanceInstruction => ClearanceContext(),
        AtcPhraseologyScenario.PushbackInstruction => BaseContext(scenario) with
        {
            Stand = "A01",
            TaxiRoute = "A1",
            HoldShortPoint = "A1"
        },
        AtcPhraseologyScenario.TaxiInstruction => BaseContext(scenario) with
        {
            TaxiRoute = "A1",
            HoldShortPoint = "A1",
            Runway = "36"
        },
        AtcPhraseologyScenario.LineUpAndWaitInstruction => BaseContext(scenario) with { Runway = "36" },
        AtcPhraseologyScenario.RunwayCrossingInstruction => BaseContext(scenario) with { Runway = "36" },
        AtcPhraseologyScenario.TakeoffInstruction => BaseContext(scenario) with
        {
            Runway = "36",
            WindDirectionDegrees = 360,
            WindSpeedKnots = 5
        },
        AtcPhraseologyScenario.DepartureInstruction => BaseContext(scenario) with
        {
            AssignedAltitudeFeet = 6000,
            AltitudeInstruction = AtcPhraseologyAltitudeInstruction.Climb,
            AssignedHeadingDegrees = 350
        },
        AtcPhraseologyScenario.CenterInstruction => CenterContext(scenario),
        AtcPhraseologyScenario.ApproachInstruction => BaseContext(scenario) with
        {
            ApproachGuidance = "仪表进近",
            Runway = "36"
        },
        AtcPhraseologyScenario.LandingInstruction => BaseContext(scenario) with
        {
            Runway = "36",
            WindDirectionDegrees = 360,
            WindSpeedKnots = 5
        },
        AtcPhraseologyScenario.CancelClearance => BaseContext(scenario) with
        {
            CancelledClearance = "起飞"
        },
        _ => null!
    };

    private static AtcPhraseologyClearanceContext ClearanceContext() => BaseContext(
        AtcPhraseologyScenario.ClearanceInstruction) with
    {
        Destination = "上海虹桥",
        RouteOrDepartureProcedure = "京沪航路A",
        InitialAltitudeFeet = 3000,
        Squawk = "3301"
    };

    private static AtcPhraseologyClearanceContext CenterContext(AtcPhraseologyScenario scenario) =>
        BaseContext(scenario) with
        {
            AssignedAltitudeFeet = 9000,
            AltitudeInstruction = AtcPhraseologyAltitudeInstruction.Climb
        };

    private static AtcPhraseologyClearanceContext BaseContext(AtcPhraseologyScenario scenario) => new()
    {
        Status = ClearanceValidationStatus.ValidatedForControllerReview,
        Scenario = scenario
    };
}
