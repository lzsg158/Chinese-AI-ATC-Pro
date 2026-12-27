using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FlightPlanConfirmationServiceTests
{
    private const string OriginIcao = "ZBAA";
    private const string DestinationIcao = "ZGGG";
    private const string OriginRecord = "CN-APT-0001";
    private const string DestinationRecord = "CN-APT-0029";
    private const string OriginAcc = "ACC-CN-CITY-SVC-0001";
    private const string DestinationAcc = "ACC-CN-CITY-0010";

    [TestMethod]
    public void Confirm_MultiSourceConsistent_ReturnsConsistentWithoutSubstantiveDifferences()
    {
        var request = new FlightPlanConfirmationRequest
        {
            SimBrief = SimBrief(["ALPHA", "BRAVO", "DELTA"]),
            AircraftFms = Snapshot(["ALPHA", "BRAVO", "DELTA"]),
            MsfsWorldNavigation = Snapshot(["ALPHA", "BRAVO", "DELTA"]),
            NavigationVersion = "NAV-TEST-1"
        };

        var first = FlightPlanConfirmationService.Confirm(request);
        var second = FlightPlanConfirmationService.Confirm(request);

        Assert.AreEqual(FlightPlanConfirmationStatus.Consistent, first.Status);
        Assert.IsFalse(first.IsConfirmed);
        Assert.IsFalse(first.IsDegraded);
        Assert.IsTrue(first.RequiresExplicitConfirmation);
        Assert.IsFalse(first.HasSubstantiveDifferences);
        Assert.AreEqual(0, first.Differences.Count);
        Assert.AreEqual(0, first.NotProvidedSources.Count);
        Assert.AreEqual(0, first.PartialSources.Count);
        Assert.IsFalse(first.NavigationIdentityValidated);
        StringAssert.Contains(first.NavigationVerificationNote, "尚未经过导航数据库身份验证");
        Assert.AreEqual(first.Status, second.Status);
        Assert.AreEqual(first.Summary, second.Summary);
        CollectionAssert.AreEqual(
            first.Issues.Select(issue => issue.Code).ToArray(),
            second.Issues.Select(issue => issue.Code).ToArray());
    }

    [TestMethod]
    public void Confirm_SubstantiveDifferences_AreListedAndRequireExplicitConfirmation()
    {
        var request = new FlightPlanConfirmationRequest
        {
            SimBrief = SimBrief(["ALPHA", "BRAVO", "DELTA"]),
            AircraftFms = Snapshot(
                ["ALPHA", "DELTA", "BRAVO"],
                departureRunway: "09",
                arrivalRunway: "27"),
            MsfsWorldNavigation = Snapshot(
                ["ALPHA", "BRAVO", "DELTA"],
                origin: "ZBAD",
                cruiseAltitude: 36000,
                departureRunway: "18",
                arrivalRunway: "09"),
            NavigationVersion = "NAV-TEST-1"
        };

        var result = FlightPlanConfirmationService.Confirm(request);

        Assert.AreEqual(FlightPlanConfirmationStatus.NeedsConfirmation, result.Status);
        Assert.IsFalse(result.IsConfirmed);
        Assert.IsTrue(result.HasSubstantiveDifferences);
        Assert.IsTrue(result.RequiresExplicitConfirmation);
        Assert.IsTrue(result.RequiresSourceSelection);
        Assert.IsTrue(result.RequiresManualEditing);
        Assert.IsTrue(result.Differences.Any(difference =>
            difference.Field == "orderedWaypoints"
            && difference.IsSubstantive
            && difference.SourceA == FlightPlanNavigationSourceKind.SimBrief
            && difference.SourceB == FlightPlanNavigationSourceKind.AircraftFms));
        Assert.IsTrue(result.Differences.Any(difference =>
            difference.Field == "origin"
            && difference.ValueA == OriginIcao
            && difference.ValueB == "ZBAD"));
        Assert.IsTrue(result.Differences.Any(difference =>
            difference.Field == "cruiseAltitudeFeet"
            && difference.ValueA == "35000"
            && difference.ValueB == "36000"));
        Assert.IsTrue(result.Differences.Any(difference =>
            difference.Field == "departureRunway"
            && difference.ValueA == "09"
            && difference.ValueB == "18"));
        Assert.IsTrue(result.Differences.Any(difference =>
            difference.Field == "arrivalRunway"
            && difference.ValueA == "27"
            && difference.ValueB == "09"));
        Assert.IsNull(result.ConfirmedPlan);
    }

    [TestMethod]
    public void Confirm_ExplicitSourceSelection_ConfirmsSelectedSourceSnapshotOnly()
    {
        var request = new FlightPlanConfirmationRequest
        {
            SimBrief = SimBrief(["ALPHA", "BRAVO", "DELTA"]),
            AircraftFms = Snapshot(
                ["ALPHA", "DELTA", "BRAVO"],
                departureRunway: "09",
                arrivalRunway: "27"),
            MsfsWorldNavigation = Snapshot(
                ["ALPHA", "BRAVO", "DELTA"],
                origin: "ZBAD",
                cruiseAltitude: 36000,
                departureRunway: "18",
                arrivalRunway: "09"),
            NavigationVersion = "NAV-TEST-1"
        };

        var selectedFms = FlightPlanConfirmationService.Confirm(
            request with { SelectedSource = FlightPlanNavigationSourceKind.AircraftFms });
        var selectedMsfs = FlightPlanConfirmationService.Confirm(
            request with { SelectedSource = FlightPlanNavigationSourceKind.MsfsWorldNavigation });

        Assert.AreEqual(FlightPlanConfirmationStatus.Confirmed, selectedFms.Status);
        Assert.IsTrue(selectedFms.IsConfirmed);
        Assert.AreEqual(FlightPlanNavigationSourceKind.AircraftFms, selectedFms.SelectedSource);
        Assert.IsNotNull(selectedFms.ConfirmedPlan);
        Assert.AreEqual(FlightPlanNavigationSourceKind.AircraftFms, selectedFms.ConfirmedPlan.Source);
        Assert.AreEqual("AIRCRAFT_FMS", selectedFms.ConfirmedPlan.SourceId);
        Assert.AreEqual("09", selectedFms.ConfirmedPlan.DepartureRunway);
        Assert.AreEqual("27", selectedFms.ConfirmedPlan.ArrivalRunway);
        Assert.IsFalse(selectedFms.ConfirmedPlan.NavigationIdentityValidated);

        Assert.AreEqual(FlightPlanConfirmationStatus.Confirmed, selectedMsfs.Status);
        Assert.AreEqual(FlightPlanNavigationSourceKind.MsfsWorldNavigation, selectedMsfs.SelectedSource);
        Assert.IsNotNull(selectedMsfs.ConfirmedPlan);
        Assert.AreEqual("ZBAD", selectedMsfs.ConfirmedPlan.OriginIcao);
        Assert.AreEqual(36000, selectedMsfs.ConfirmedPlan.CruiseAltitudeFeet);
        Assert.AreEqual("18", selectedMsfs.ConfirmedPlan.DepartureRunway);
        Assert.AreEqual("09", selectedMsfs.ConfirmedPlan.ArrivalRunway);
        Assert.IsFalse(selectedMsfs.NavigationIdentityValidated);

        var unselected = FlightPlanConfirmationService.Confirm(request with { OperatorConfirmed = true });
        Assert.AreEqual(FlightPlanConfirmationStatus.NeedsConfirmation, unselected.Status);
        Assert.IsFalse(unselected.IsConfirmed);
        Assert.IsNull(unselected.ConfirmedPlan);
    }

    [TestMethod]
    public void Confirm_SingleUsableSource_ReturnsPreliminaryAndListsMissingSources()
    {
        var snapshot = Snapshot(["ALPHA", "BRAVO"]);
        var request = new FlightPlanConfirmationRequest
        {
            AircraftFms = snapshot,
            NavigationVersion = "NAV-TEST-1"
        };

        var result = FlightPlanConfirmationService.Confirm(request);

        Assert.AreEqual(FlightPlanConfirmationStatus.NeedsConfirmation, result.Status);
        Assert.IsFalse(result.IsConfirmed);
        Assert.IsFalse(result.IsDegraded);
        Assert.IsFalse(result.RequiresSourceSelection);
        Assert.IsTrue(result.RequiresExplicitConfirmation);
        CollectionAssert.AreEquivalent(
            new[]
            {
                FlightPlanNavigationSourceKind.SimBrief,
                FlightPlanNavigationSourceKind.MsfsWorldNavigation
            },
            result.NotProvidedSources.ToArray());
        Assert.AreEqual(0, result.PartialSources.Count);
        Assert.IsNull(result.ConfirmedPlan);
        StringAssert.Contains(result.ManualRadarGuidance, "雷达引导");
        Assert.IsTrue(result.Sources.Single(item =>
            item.Source == FlightPlanNavigationSourceKind.AircraftFms).IsUsable);

        var confirmed = FlightPlanConfirmationService.Confirm(
            request with { OperatorConfirmed = true });
        Assert.AreEqual(FlightPlanConfirmationStatus.Confirmed, confirmed.Status);
        Assert.IsTrue(confirmed.IsConfirmed);
        Assert.AreEqual(FlightPlanNavigationSourceKind.AircraftFms, confirmed.SelectedSource);
        Assert.IsNotNull(confirmed.ConfirmedPlan);
        Assert.AreEqual(2, confirmed.ConfirmedPlan.OrderedWaypoints.Count);
    }

    [TestMethod]
    public void Confirm_ExplicitUnavailableSourceWithOperatorConfirmed_StaysUnconfirmedAndPreservesIssue()
    {
        var request = new FlightPlanConfirmationRequest
        {
            AircraftFms = Snapshot(["ALPHA", "BRAVO"]),
            NavigationVersion = "NAV-TEST-1",
            SelectedSource = FlightPlanNavigationSourceKind.SimBrief,
            OperatorConfirmed = true
        };

        var result = FlightPlanConfirmationService.Confirm(request);

        Assert.AreEqual(FlightPlanConfirmationStatus.NeedsConfirmation, result.Status);
        Assert.IsFalse(result.IsConfirmed);
        Assert.IsNull(result.ConfirmedPlan);
        Assert.IsNull(result.SelectedSource);
        Assert.IsTrue(result.RequiresExplicitConfirmation);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "SELECTED_SOURCE_UNAVAILABLE"));
        Assert.IsTrue(result.Sources.Single(item =>
            item.Source == FlightPlanNavigationSourceKind.AircraftFms).IsUsable);

        var confirmed = FlightPlanConfirmationService.Confirm(
            request with { SelectedSource = null });
        Assert.AreEqual(FlightPlanConfirmationStatus.Confirmed, confirmed.Status);
        Assert.IsTrue(confirmed.IsConfirmed);
        Assert.AreEqual(FlightPlanNavigationSourceKind.AircraftFms, confirmed.SelectedSource);
        Assert.IsNotNull(confirmed.ConfirmedPlan);
    }

    [TestMethod]
    public void Confirm_SimBriefWithoutProjectAirportIds_KeepsNavigationButDegradesAtcBinding()
    {
        string?[][] cases =
        {
            new string?[] { null, null },
            new string?[] { OriginRecord, null },
            new string?[] { null, DestinationRecord }
        };

        foreach (var airportIds in cases)
        {
            var request = FormalRequest(LoadPlan()) with
            {
                OriginAirportRecordId = airportIds[0],
                DestinationAirportRecordId = airportIds[1],
                SelectedSource = FlightPlanNavigationSourceKind.SimBrief
            };

            var result = FlightPlanConfirmationService.Confirm(request);
            var simBrief = result.Sources.Single(item =>
                item.Source == FlightPlanNavigationSourceKind.SimBrief);

            Assert.IsTrue(simBrief.IsUsable);
            Assert.AreEqual(3, simBrief.OrderedWaypoints.Count);
            Assert.AreEqual(FlightPlanAtcSource.Degraded, result.AtcBinding.Status);
            Assert.AreEqual(BasicFrequencyFallbackService.DegradedSource, result.AtcBinding.Source);
            Assert.AreEqual(airportIds[0], result.AtcBinding.OriginAirportRecordId);
            Assert.AreEqual(airportIds[1], result.AtcBinding.DestinationAirportRecordId);
            Assert.IsNull(result.AtcBinding.FormalRoute);
            Assert.IsFalse(result.AtcBinding.UsedFormalRouteResolver);
            Assert.IsFalse(result.AtcBinding.UsedBasicFallback);
            Assert.AreEqual(0, result.AtcBinding.Positions.Count);
            Assert.AreEqual(0, result.AtcBinding.Handoffs.Count);
            Assert.IsTrue(result.AtcBinding.Issues.Any(issue => issue.Code == "AIRPORT_ID_MISSING"));
            Assert.IsTrue(result.Issues.Any(issue => issue.Code == "AIRPORT_ID_MISSING"));
        }

        var simBriefPlan = FormalRequest(LoadPlan()).SimBrief;
        var navigationOnly = SimBriefRoutePlanBuilder.BuildNavigation(
            simBriefPlan,
            "NAV-TEST-1");
        Assert.IsNull(navigationOnly.Plan);
        Assert.IsFalse(navigationOnly.IsUsable);
        Assert.IsTrue(navigationOnly.Waypoints.Count >= 2);
    }

    [TestMethod]
    public void Confirm_NullOrEmptyRequest_ReturnsDegradedWithManualRadarGuidance()
    {
        var nullResult = FlightPlanConfirmationService.Confirm(null);
        var emptyResult = FlightPlanConfirmationService.Confirm(new FlightPlanConfirmationRequest());

        foreach (var result in new[] { nullResult, emptyResult })
        {
            Assert.AreEqual(FlightPlanConfirmationStatus.Degraded, result.Status);
            Assert.IsTrue(result.IsDegraded);
            Assert.IsFalse(result.IsConfirmed);
            Assert.IsFalse(result.NavigationIdentityValidated);
            Assert.AreEqual(3, result.NotProvidedSources.Count);
            Assert.AreEqual(0, result.PartialSources.Count);
            Assert.IsFalse(string.IsNullOrWhiteSpace(result.DegradationReason));
            StringAssert.Contains(result.ManualRadarGuidance, "雷达引导");
            StringAssert.Contains(result.Summary, "降级");
            Assert.IsNull(result.ConfirmedPlan);
            Assert.AreEqual(0, result.Differences.Count);
        }

        var partial = FlightPlanConfirmationService.Confirm(new FlightPlanConfirmationRequest
        {
            AircraftFms = new FlightPlanNavigationSnapshot { OriginIcao = OriginIcao }
        });
        Assert.AreEqual(FlightPlanConfirmationStatus.Degraded, partial.Status);
        CollectionAssert.Contains(
            partial.PartialSources.ToArray(),
            FlightPlanNavigationSourceKind.AircraftFms);
        Assert.IsTrue(partial.Issues.Any(issue => issue.Code == "SOURCE_PARTIAL"));
        Assert.IsTrue(partial.Issues.Any(issue => issue.Code == "DESTINATION_MISSING"));
        Assert.IsTrue(partial.Issues.Any(issue => issue.Code == "WAYPOINTS_MISSING"));
    }

    [TestMethod]
    public void Confirm_AiracMismatchOrUnknown_IsNonBlockingWarningAndIdentityStaysUnverified()
    {
        var mismatch = FlightPlanConfirmationService.Confirm(new FlightPlanConfirmationRequest
        {
            SimBrief = SimBrief(["ALPHA", "BRAVO"], airac: "2408"),
            AircraftFms = Snapshot(["ALPHA", "BRAVO"], airac: "2409"),
            NavigationVersion = "NAV-TEST-1"
        });

        Assert.AreEqual(FlightPlanConfirmationStatus.Consistent, mismatch.Status);
        Assert.IsFalse(mismatch.IsDegraded);
        Assert.IsFalse(mismatch.IsConfirmed);
        Assert.IsFalse(mismatch.NavigationIdentityValidated);
        var mismatchIssue = mismatch.Issues.Single(issue => issue.Code == "AIRAC_CYCLE_MISMATCH");
        Assert.AreEqual(FlightPlanIssueSeverity.Warning, mismatchIssue.Severity);

        var simBriefWithoutAirac = SimBrief(["ALPHA", "BRAVO"], airac: null);
        var unknown = FlightPlanConfirmationService.Confirm(new FlightPlanConfirmationRequest
        {
            SimBrief = simBriefWithoutAirac,
            AircraftFms = Snapshot(["ALPHA", "BRAVO"], airac: "ABC"),
            NavigationVersion = "NAV-TEST-1"
        });

        Assert.AreEqual(FlightPlanConfirmationStatus.Consistent, unknown.Status);
        Assert.IsFalse(unknown.IsDegraded);
        Assert.IsFalse(unknown.NavigationIdentityValidated);
        Assert.IsTrue(unknown.Issues.Any(issue =>
            issue.Code == "AIRAC_CYCLE_UNKNOWN"
            && issue.Severity == FlightPlanIssueSeverity.Warning));
        Assert.IsTrue(unknown.Issues.Any(issue => issue.Code == "AIRAC_CYCLE_INVALID"));
        Assert.IsTrue(unknown.ConfirmedPlan is null);
    }

    [TestMethod]
    public void Confirm_InvalidWaypointsOrCoordinates_ReportsCodesWithoutFabricatingCoordinates()
    {
        var result = FlightPlanConfirmationService.Confirm(new FlightPlanConfirmationRequest
        {
            AircraftFms = new FlightPlanNavigationSnapshot
            {
                OriginIcao = OriginIcao,
                DestinationIcao = DestinationIcao,
                OrderedWaypoints = new FlightPlanWaypoint?[]
                {
                    new("ALPHA"),
                    new(string.Empty),
                    new("BRAVO", null, 116.0)
                }
            }
        });

        Assert.AreEqual(FlightPlanConfirmationStatus.Degraded, result.Status);
        Assert.IsFalse(result.IsConfirmed);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "WAYPOINT_IDENTIFIER_MISSING"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "WAYPOINT_COORDINATE_INCOMPLETE"));
        var source = result.Sources.Single(item =>
            item.Source == FlightPlanNavigationSourceKind.AircraftFms);
        Assert.IsFalse(source.IsUsable);
        Assert.IsTrue(source.OrderedWaypoints.All(waypoint =>
            waypoint.LatitudeDegrees is null && waypoint.LongitudeDegrees is null));
        Assert.IsNull(result.ConfirmedPlan);

        var insufficient = FlightPlanConfirmationService.Confirm(new FlightPlanConfirmationRequest
        {
            AircraftFms = Snapshot(["ONLY-ONE"])
        });
        Assert.AreEqual(FlightPlanConfirmationStatus.Degraded, insufficient.Status);
        Assert.IsTrue(insufficient.Issues.Any(issue => issue.Code == "WAYPOINTS_MISSING"));
        Assert.IsTrue(insufficient.Sources.Single(item =>
            item.Source == FlightPlanNavigationSourceKind.AircraftFms)
            .MissingFields.Contains("orderedWaypoints"));
    }

    [TestMethod]
    public void Confirm_FormalAtcChainReady_UsesFormalResolverWithoutBasicFallback()
    {
        var request = FormalRequest(LoadPlan());

        var result = FlightPlanConfirmationService.Confirm(
            request with { SelectedSource = FlightPlanNavigationSourceKind.SimBrief });

        Assert.AreEqual(FlightPlanConfirmationStatus.Confirmed, result.Status);
        Assert.AreEqual(FlightPlanAtcSource.FormalPlan, result.AtcBinding.Status);
        Assert.IsTrue(result.AtcBinding.UsedFormalRouteResolver);
        Assert.IsFalse(result.AtcBinding.UsedBasicFallback);
        Assert.IsNotNull(result.AtcBinding.FormalRoute);
        Assert.IsTrue(result.AtcBinding.FormalRoute.IsReady);
        Assert.IsNull(result.AtcBinding.DepartureChain);
        Assert.IsNull(result.AtcBinding.ArrivalChain);
        Assert.IsTrue(result.AtcBinding.Positions.Count > 0);
        Assert.IsTrue(result.AtcBinding.Handoffs.Count > 0);
        Assert.IsTrue(result.AtcBinding.Positions.All(position =>
            position.Source == BasicFrequencyFallbackService.FormalPlanSource));
        Assert.IsTrue(result.AtcBinding.Positions.All(position =>
            !position.PositionId.StartsWith("BASIC-FALLBACK", StringComparison.Ordinal)));
        StringAssert.Contains(result.AtcBinding.FallbackNote, "未使用基础兜底");
        Assert.IsFalse(result.Issues.Any(issue => issue.Code == "ATC_BASIC_FALLBACK"));
    }

    [TestMethod]
    public void Confirm_FormalAtcChainMissingSeat_UsesPhase1AFallbackAndMarksSource()
    {
        var plan = LoadPlan();
        var origin = plan.Airports.Single(airport => airport.AirportRecordId == OriginRecord);
        var brokenPlan = plan with
        {
            Airports = plan.Airports
                .Select(airport => ReferenceEquals(airport, origin)
                    ? airport with
                    {
                        Positions = airport.Positions with { Tower = null }
                    }
                    : airport)
                .ToList()
        };

        var result = FlightPlanConfirmationService.Confirm(
            FormalRequest(brokenPlan) with
            {
                SelectedSource = FlightPlanNavigationSourceKind.SimBrief
            });

        Assert.AreEqual(FlightPlanAtcSource.BasicFallback, result.AtcBinding.Status);
        Assert.AreEqual(BasicFrequencyFallbackService.BasicFallbackSource, result.AtcBinding.Source);
        Assert.IsTrue(result.AtcBinding.UsedBasicFallback);
        Assert.IsFalse(result.AtcBinding.UsedFormalRouteResolver);
        Assert.IsNull(result.AtcBinding.FormalRoute);
        Assert.IsNotNull(result.AtcBinding.DepartureChain);
        Assert.IsNotNull(result.AtcBinding.ArrivalChain);
        Assert.IsTrue(result.AtcBinding.Positions.Any(position =>
            position.PositionId == "BASIC-FALLBACK-TWR"
            && position.Source == BasicFrequencyFallbackService.BasicFallbackSource
            && position.UsedFallback));
        Assert.IsTrue(result.AtcBinding.Handoffs.Count > 0);
        StringAssert.Contains(result.AtcBinding.FallbackNote, "基础兜底");
        StringAssert.Contains(result.AtcBinding.FallbackNote, "非完整正式计划");
        StringAssert.Contains(result.AtcBinding.FallbackFrequencyNote, "非真实频率");
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "ATC_FORMAL_ROUTE_UNAVAILABLE"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "ATC_BASIC_FALLBACK"));
        var fallbackPoolFrequencies = BasicFrequencyFallbackService.Pool
            .Select(role => role.FrequencyMHz)
            .ToHashSet();
        Assert.IsTrue(result.AtcBinding.Positions
            .Where(position => position.UsedFallback)
            .All(position => fallbackPoolFrequencies.Contains(position.FrequencyMHz)));

        var repeat = FlightPlanConfirmationService.Confirm(
            FormalRequest(brokenPlan) with
            {
                SelectedSource = FlightPlanNavigationSourceKind.SimBrief
            });
        Assert.AreEqual(result.AtcBinding.Status, repeat.AtcBinding.Status);
        CollectionAssert.AreEqual(
            result.AtcBinding.Positions.Select(position => position.PositionId).ToArray(),
            repeat.AtcBinding.Positions.Select(position => position.PositionId).ToArray());
        CollectionAssert.AreEqual(
            result.AtcBinding.Handoffs.Select(handoff => $"{handoff.FromPositionId}->{handoff.ToPositionId}").ToArray(),
            repeat.AtcBinding.Handoffs.Select(handoff => $"{handoff.FromPositionId}->{handoff.ToPositionId}").ToArray());
    }

    [TestMethod]
    public void Confirm_MissingAirportRecordId_ReturnsAirportIdMissingAndNoAtcMatch()
    {
        var request = FormalRequest(LoadPlan()) with
        {
            OriginAirportRecordId = null,
            DestinationAirportRecordId = string.Empty,
            SelectedSource = FlightPlanNavigationSourceKind.SimBrief
        };

        var result = FlightPlanConfirmationService.Confirm(request);

        Assert.AreEqual(FlightPlanAtcSource.Degraded, result.AtcBinding.Status);
        Assert.AreEqual(BasicFrequencyFallbackService.DegradedSource, result.AtcBinding.Source);
        Assert.IsTrue(result.AtcBinding.Issues.Any(issue => issue.Code == "AIRPORT_ID_MISSING"));
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "AIRPORT_ID_MISSING"));
        Assert.AreEqual(0, result.AtcBinding.Positions.Count);
        Assert.AreEqual(0, result.AtcBinding.Handoffs.Count);
        Assert.IsFalse(result.AtcBinding.UsedBasicFallback);
        Assert.IsFalse(result.AtcBinding.UsedFormalRouteResolver);
        Assert.IsNull(result.AtcBinding.FormalRoute);
        Assert.IsNull(result.AtcBinding.DepartureChain);
        Assert.IsNull(result.AtcBinding.ArrivalChain);
    }

    [TestMethod]
    public void Confirm_AtcDataWithoutNavigationSources_DoesNotInventWaypoints()
    {
        var result = FlightPlanConfirmationService.Confirm(new FlightPlanConfirmationRequest
        {
            FrequencyPlan = LoadPlan(),
            OriginAirportRecordId = OriginRecord,
            DestinationAirportRecordId = DestinationRecord,
            AtcRouteClaims = Claims(OriginAcc, DestinationAcc)
        });

        Assert.AreEqual(FlightPlanConfirmationStatus.Degraded, result.Status);
        Assert.IsFalse(result.IsConfirmed);
        Assert.IsTrue(result.Sources.All(source => source.OrderedWaypoints.Count == 0));
        Assert.IsTrue(result.Sources.All(source => !source.IsUsable));
        Assert.AreEqual(0, result.Differences.Count);
        Assert.IsNull(result.ConfirmedPlan);
        Assert.IsTrue(result.AtcBinding.Positions.Count > 0);
        Assert.IsTrue(result.AtcBinding.Handoffs.Count > 0);
        StringAssert.Contains(result.AtcBinding.FallbackFrequencyNote, "非真实频率");
    }

    private static FlightPlanConfirmationRequest FormalRequest(FrequencyPlan plan) => new()
    {
        SimBrief = SimBrief(["ALPHA", "BRAVO", "DELTA"]),
        OriginAirportRecordId = OriginRecord,
        DestinationAirportRecordId = DestinationRecord,
        FrequencyPlan = plan,
        NavigationVersion = "NAV-TEST-1",
        AtcRouteClaims = Claims(OriginAcc, DestinationAcc)
    };

    private static FlightPlanNavigationSnapshot Snapshot(
        string[] waypoints,
        string origin = OriginIcao,
        string destination = DestinationIcao,
        int? cruiseAltitude = 35000,
        string? departureRunway = null,
        string? arrivalRunway = null,
        string? airac = "2408") => new()
    {
        OriginIcao = origin,
        DestinationIcao = destination,
        OrderedWaypoints = waypoints
            .Select(identifier => (FlightPlanWaypoint?)new FlightPlanWaypoint(identifier))
            .ToArray(),
        CruiseAltitudeFeet = cruiseAltitude,
        DepartureRunway = departureRunway,
        ArrivalRunway = arrivalRunway,
        AiracCycle = airac
    };

    private static SimBriefPlanResult SimBrief(
        string[] route,
        string? airac = "2408") => new()
    {
        Status = SimBriefPlanStatus.Parsed,
        Source = SimBriefPlanSource.OperatorProvided,
        OriginIcao = OriginIcao,
        DestinationIcao = DestinationIcao,
        CruiseAltitudeFeet = 35000,
        AiracCycle = airac,
        RouteTokens = route,
        RouteAnalysis = new SimBriefRouteParser().Parse(route)
    };

    private static FormalRouteSegmentClaim[] Claims(params string[] positionIds) =>
        positionIds.Select((positionId, index) =>
            new FormalRouteSegmentClaim(index, positionId)).ToArray();

    private static FrequencyPlan LoadPlan() =>
        FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));
}
