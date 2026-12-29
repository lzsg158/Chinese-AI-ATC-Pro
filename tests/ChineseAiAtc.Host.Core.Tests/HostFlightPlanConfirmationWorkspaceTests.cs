using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using ChineseAiAtc.Host.Core;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostFlightPlanConfirmationWorkspaceTests
{
    private const string AircraftKey = "B-1C01";
    private const string OriginIcao = "ZBAA";
    private const string DestinationIcao = "ZGGG";
    private const string OriginRecord = "CN-APT-0001";
    private const string DestinationRecord = "CN-APT-0029";
    private const string OriginAcc = "ACC-CN-CITY-SVC-0001";
    private const string DestinationAcc = "ACC-CN-CITY-0010";

    private static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    [TestMethod]
    public void NoSessionOrPlan_ReturnsDegradedWithoutThrowingAndHidesConfirmedChain()
    {
        var workspace = new HostFlightPlanConfirmationWorkspace(
            new HostFlightPlanConfirmationInput());

        Assert.IsFalse(workspace.HasSession);
        Assert.IsFalse(workspace.HasSimBriefPlan);
        Assert.IsFalse(workspace.HasAcceptedSimBriefPlan);
        Assert.AreEqual(FlightPlanConfirmationStatus.Degraded, workspace.Result.Status);
        Assert.IsTrue(workspace.Result.IsDegraded);
        Assert.IsFalse(workspace.IsConfirmed);
        Assert.IsFalse(workspace.HasConfirmedAtcChain);
        Assert.IsNull(workspace.ConfirmedAtcBinding);
        Assert.IsNull(workspace.ConfirmedPlan);
        Assert.IsTrue(workspace.Result.Issues.Any(issue => issue.Code == "NO_USABLE_NAVIGATION_SOURCE"));
        StringAssert.Contains(workspace.Result.ManualRadarGuidance, "雷达");
        Assert.AreEqual(0, workspace.Result.AtcBinding.Positions.Count);
        Assert.AreEqual(0, workspace.Result.AtcBinding.Handoffs.Count);

        workspace.Refresh();
        Assert.AreEqual(FlightPlanConfirmationStatus.Degraded, workspace.Result.Status);
        Assert.IsFalse(workspace.IsConfirmed);
    }

    [TestMethod]
    public void AcceptedSimBrief_WithAirportsAndNoClaims_ConfirmsOnlyAfterExplicitConfirmation()
    {
        var workspace = new HostFlightPlanConfirmationWorkspace(new HostFlightPlanConfirmationInput
        {
            SessionAircraftKey = AircraftKey,
            SimBriefPlan = SimBrief(["ALPHA", "BRAVO", "DELTA"]),
            FrequencyPlan = LoadPlan()
        });

        workspace.Refresh();
        Assert.AreEqual(FlightPlanConfirmationStatus.NeedsConfirmation, workspace.Result.Status);
        Assert.IsFalse(workspace.Result.IsConfirmed);
        Assert.AreEqual(FlightPlanAtcSource.Degraded, workspace.Result.AtcBinding.Status);
        Assert.IsTrue(workspace.Result.Issues.Any(issue => issue.Code == "AIRPORT_ID_MISSING"));
        Assert.IsNull(workspace.ConfirmedAtcBinding);
        Assert.IsFalse(workspace.IsConfirmed);

        workspace.UpdateInput(workspace.Input with
        {
            OriginAirportRecordId = OriginRecord,
            DestinationAirportRecordId = DestinationRecord
        });
        workspace.SelectSource(FlightPlanNavigationSourceKind.SimBrief);
        Assert.IsFalse(workspace.IsConfirmed);
        Assert.IsNull(workspace.ConfirmedAtcBinding);
        Assert.IsTrue(workspace.CanConfirmSelectedSource);

        Assert.IsTrue(workspace.ConfirmSelectedSource());
        Assert.IsTrue(workspace.IsConfirmed);
        Assert.IsTrue(workspace.HasConfirmedAtcChain);
        Assert.AreEqual(FlightPlanNavigationSourceKind.SimBrief, workspace.ConfirmedPlan!.Source);
        Assert.AreEqual(FlightPlanAtcSource.BasicFallback, workspace.ConfirmedAtcBinding!.Status);
        Assert.IsTrue(workspace.ConfirmedAtcBinding.UsedBasicFallback);
        Assert.IsTrue(workspace.ConfirmedAtcBinding.Positions.Count > 0);
        Assert.IsTrue(workspace.ConfirmedAtcBinding.Handoffs.Count > 0);
        StringAssert.Contains(workspace.ConfirmedAtcBinding.FallbackNote, "非完整正式计划");
        StringAssert.Contains(workspace.ConfirmedAtcBinding.FallbackFrequencyNote, "非真实频率");
        Assert.IsTrue(workspace.Result.Issues.Any(issue => issue.Code == "ATC_BASIC_FALLBACK"));
    }

    [TestMethod]
    public void MissingFrequencyPlan_DoesNotThrowAndShowsDegradedAtcBinding()
    {
        var workspace = new HostFlightPlanConfirmationWorkspace(new HostFlightPlanConfirmationInput
        {
            SessionAircraftKey = AircraftKey,
            SimBriefPlan = SimBrief(["ALPHA", "BRAVO", "DELTA"]),
            OriginAirportRecordId = OriginRecord,
            DestinationAirportRecordId = DestinationRecord,
            FrequencyPlan = null
        });

        workspace.SelectSource(FlightPlanNavigationSourceKind.SimBrief);
        Assert.IsTrue(workspace.ConfirmSelectedSource());
        Assert.IsTrue(workspace.IsConfirmed);
        Assert.AreEqual(FlightPlanAtcSource.Degraded, workspace.ConfirmedAtcBinding!.Status);
        Assert.IsTrue(workspace.Result.Issues.Any(issue => issue.Code == "ATC_PLAN_MISSING"));
        StringAssert.Contains(workspace.ConfirmedAtcBinding.FallbackFrequencyNote, "非真实频率");
    }

    [TestMethod]
    public void ConflictingSimBriefAndFms_RequiresSelectionAndResetsOnInputOrRefresh()
    {
        var input = new HostFlightPlanConfirmationInput
        {
            SessionAircraftKey = AircraftKey,
            SimBriefPlan = SimBrief(["ALPHA", "BRAVO", "DELTA"]),
            AircraftFms = Snapshot(["ALPHA", "DELTA", "BRAVO"], departureRunway: "09", arrivalRunway: "27"),
            OriginAirportRecordId = OriginRecord,
            DestinationAirportRecordId = DestinationRecord,
            NavigationVersion = "NAV-TEST-1"
        };
        var workspace = new HostFlightPlanConfirmationWorkspace(input);

        Assert.AreEqual(FlightPlanConfirmationStatus.NeedsConfirmation, workspace.Result.Status);
        Assert.IsTrue(workspace.Result.HasSubstantiveDifferences);
        Assert.IsTrue(workspace.Result.RequiresSourceSelection);
        Assert.IsTrue(workspace.Result.Differences.Any(difference =>
            difference.Field == "orderedWaypoints" && difference.IsSubstantive));
        Assert.IsNull(workspace.ConfirmedPlan);
        Assert.IsNull(workspace.ConfirmedAtcBinding);

        workspace.SelectSource(FlightPlanNavigationSourceKind.AircraftFms);
        Assert.IsFalse(workspace.IsConfirmed);
        Assert.IsNull(workspace.ConfirmedPlan);

        Assert.IsTrue(workspace.ConfirmSelectedSource());
        Assert.AreEqual(FlightPlanNavigationSourceKind.AircraftFms, workspace.Result.SelectedSource);
        Assert.AreEqual(FlightPlanNavigationSourceKind.AircraftFms, workspace.ConfirmedPlan!.Source);
        CollectionAssert.AreEqual(
            new[] { "ALPHA", "DELTA", "BRAVO" },
            workspace.ConfirmedPlan.OrderedWaypoints.Select(waypoint => waypoint.Identifier).ToArray());
        Assert.IsNotNull(workspace.ConfirmedAtcBinding);

        workspace.UpdateInput(workspace.Input with
        {
            OriginAirportRecordId = DestinationRecord,
            DestinationAirportRecordId = OriginRecord
        });
        Assert.IsFalse(workspace.IsConfirmed);
        Assert.IsNull(workspace.ConfirmedPlan);
        Assert.IsNull(workspace.ConfirmedAtcBinding);
        Assert.IsNull(workspace.SelectedSource);

        workspace.SelectSource(FlightPlanNavigationSourceKind.SimBrief);
        Assert.IsTrue(workspace.ConfirmSelectedSource());
        workspace.Refresh();
        Assert.IsFalse(workspace.IsConfirmed);
        Assert.IsNull(workspace.ConfirmedPlan);
        Assert.IsNull(workspace.ConfirmedAtcBinding);
        Assert.IsNull(workspace.SelectedSource);
        Assert.AreEqual(FlightPlanConfirmationStatus.NeedsConfirmation, workspace.Result.Status);
    }

    [TestMethod]
    public void SelectingUnavailableSource_StaysUnconfirmedAndNeverFallsBack()
    {
        var workspace = new HostFlightPlanConfirmationWorkspace(new HostFlightPlanConfirmationInput
        {
            SessionAircraftKey = AircraftKey,
            SimBriefPlan = SimBrief(["ALPHA", "BRAVO", "DELTA"]),
            OriginAirportRecordId = OriginRecord,
            DestinationAirportRecordId = DestinationRecord
        });

        workspace.SelectSource(FlightPlanNavigationSourceKind.AircraftFms);

        Assert.AreEqual(FlightPlanNavigationSourceKind.AircraftFms, workspace.SelectedSource);
        Assert.IsTrue(workspace.HasSelectedSourceUnavailable);
        Assert.IsFalse(workspace.CanConfirmSelectedSource);
        Assert.IsFalse(workspace.IsConfirmed);
        Assert.IsNull(workspace.ConfirmedPlan);
        Assert.IsNull(workspace.ConfirmedAtcBinding);
        Assert.IsTrue(workspace.Result.Issues.Any(issue =>
            issue.Code == "SELECTED_SOURCE_UNAVAILABLE"));

        Assert.IsFalse(workspace.ConfirmSelectedSource());
        Assert.AreEqual(FlightPlanNavigationSourceKind.AircraftFms, workspace.SelectedSource);
        Assert.IsFalse(workspace.IsConfirmed);
        Assert.IsNull(workspace.ConfirmedPlan);
        Assert.IsNull(workspace.ConfirmedAtcBinding);
        Assert.IsTrue(workspace.Result.Issues.Any(issue =>
            issue.Code == "SELECTED_SOURCE_UNAVAILABLE"));
    }

    [TestMethod]
    public void UnconfirmedWorkspace_DoesNotExposeActionableAtcChain()
    {
        var input = new HostFlightPlanConfirmationInput
        {
            SessionAircraftKey = AircraftKey,
            SimBriefPlan = SimBrief(["ALPHA", "BRAVO", "DELTA"]),
            OriginAirportRecordId = OriginRecord,
            DestinationAirportRecordId = DestinationRecord,
            FrequencyPlan = LoadPlan(),
            NavigationVersion = "NAV-TEST-1",
            AtcRouteClaims = Claims(OriginAcc, DestinationAcc)
        };
        var workspace = new HostFlightPlanConfirmationWorkspace(input);

        workspace.SelectSource(FlightPlanNavigationSourceKind.SimBrief);
        Assert.AreEqual(FlightPlanConfirmationStatus.NeedsConfirmation, workspace.Result.Status);
        Assert.IsFalse(workspace.Result.IsConfirmed);
        Assert.IsFalse(workspace.IsConfirmed);
        Assert.IsNull(workspace.ConfirmedAtcBinding);
        Assert.IsNull(workspace.ConfirmedPlan);
        Assert.IsNull(workspace.Result.ConfirmedPlan);
        Assert.AreEqual(FlightPlanAtcSource.NotRequested, workspace.Result.AtcBinding.Status);
        Assert.AreEqual(0, workspace.Result.AtcBinding.Positions.Count);
        Assert.AreEqual(0, workspace.Result.AtcBinding.Handoffs.Count);
        Assert.IsNull(workspace.Result.AtcBinding.FormalRoute);
        Assert.IsNull(workspace.Result.AtcBinding.DepartureChain);
        Assert.IsNull(workspace.Result.AtcBinding.ArrivalChain);
        Assert.IsFalse(workspace.Result.AtcBinding.UsedFormalRouteResolver);
        Assert.IsFalse(workspace.Result.AtcBinding.UsedBasicFallback);

        Assert.IsTrue(workspace.ConfirmSelectedSource());
        Assert.IsTrue(workspace.IsConfirmed);
        Assert.AreEqual(FlightPlanAtcSource.FormalPlan, workspace.ConfirmedAtcBinding!.Status);
        Assert.IsTrue(workspace.ConfirmedAtcBinding.Positions.Count > 0);
        Assert.IsTrue(workspace.ConfirmedAtcBinding.Handoffs.Count > 0);
        Assert.IsNotNull(workspace.ConfirmedAtcBinding.FormalRoute);
    }

    [TestMethod]
    public void LoadAirports_UsesProjectIdsNeverIcao()
    {
        var plan = LoadPlan();
        var choices = HostFlightPlanConfirmationWorkspace.LoadAirports(DataDirectory, plan);

        Assert.AreEqual(270, choices.Count);
        Assert.IsTrue(choices.Any(choice =>
            choice.Id == OriginRecord && choice.DisplayName.Contains("·")));
        Assert.IsFalse(choices.Any(choice =>
            string.Equals(choice.Id, OriginIcao, StringComparison.OrdinalIgnoreCase)));

        var fallbackChoices = HostFlightPlanConfirmationWorkspace.LoadAirports(
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), plan);
        Assert.IsTrue(fallbackChoices.Count > 0);
        Assert.IsTrue(fallbackChoices.All(choice => choice.Id.StartsWith("CN-APT-", StringComparison.Ordinal)));
        Assert.IsFalse(fallbackChoices.Any(choice =>
            string.Equals(choice.Id, OriginIcao, StringComparison.OrdinalIgnoreCase)));
    }


    [TestMethod]
    public void ImportedMsfsPln_FlowsIntoConfirmationAsMsfsSource()
    {
        const string xml = """
            <SimBase.Document><FlightPlan.FlightPlan>
              <DepartureID>ZBAA</DepartureID>
              <DestinationID>ZGGG</DestinationID>
              <CruisingAlt>35000</CruisingAlt>
              <DepartureRunway>36L</DepartureRunway>
              <ArrivalRunway>01R</ArrivalRunway>
              <ATCWaypoint id="ZBAA"><WorldPosition>N40° 4' 49.00",E116° 35' 50.00"</WorldPosition></ATCWaypoint>
              <ATCWaypoint id="ALPHA"><WorldPosition>N38° 0' 0.00",E115° 0' 0.00"</WorldPosition></ATCWaypoint>
              <ATCWaypoint id="ZGGG"><WorldPosition>N23° 23' 35.00",E113° 17' 56.00"</WorldPosition></ATCWaypoint>
            </FlightPlan.FlightPlan></SimBase.Document>
            """;
        var imported = new MsfsPlnFlightPlanParser().Parse(xml);
        Assert.IsTrue(imported.IsAccepted, imported.Message);

        var workspace = new HostFlightPlanConfirmationWorkspace(new HostFlightPlanConfirmationInput
        {
            SessionAircraftKey = AircraftKey,
            MsfsWorldNavigation = imported.Snapshot,
            FrequencyPlan = LoadPlan(),
            OriginAirportRecordId = OriginRecord,
            DestinationAirportRecordId = DestinationRecord
        });
        workspace.SelectSource(FlightPlanNavigationSourceKind.MsfsWorldNavigation);
        Assert.IsTrue(workspace.CanConfirmSelectedSource);

        Assert.IsTrue(workspace.ConfirmSelectedSource());
        Assert.AreEqual(FlightPlanNavigationSourceKind.MsfsWorldNavigation, workspace.ConfirmedPlan!.Source);
        Assert.IsTrue(workspace.ConfirmedPlan.NavigationIdentityValidated == false);
        Assert.AreEqual(3, workspace.ConfirmedPlan.OrderedWaypoints.Count);
        Assert.AreEqual("ALPHA", workspace.ConfirmedPlan.OrderedWaypoints[1].Identifier);
    }

    [TestMethod]
    public void ImportedXPlaneFms_FlowsIntoConfirmationAsAircraftFmsSource()
    {
        const string fms = """
            I
            1100 Version
            CYCLE 2513
            ADEP ZBAA
            ADES ZGGG
            NUMENR 3
            1 ZBAA ADEP 116 40.080278 116.597222
            11 ALPHA DRCT 0 38.0 115.0
            1 ZGGG ADES 50 23.392436 113.298889
            """;
        var imported = XPlaneFmsFlightPlanParser.Parse(fms);
        Assert.IsTrue(imported.IsAccepted, imported.Message);

        var workspace = new HostFlightPlanConfirmationWorkspace(new HostFlightPlanConfirmationInput
        {
            SessionAircraftKey = AircraftKey,
            AircraftFms = imported.Snapshot,
            FrequencyPlan = LoadPlan(),
            OriginAirportRecordId = OriginRecord,
            DestinationAirportRecordId = DestinationRecord
        });
        workspace.SelectSource(FlightPlanNavigationSourceKind.AircraftFms);
        Assert.IsTrue(workspace.CanConfirmSelectedSource);

        Assert.IsTrue(workspace.ConfirmSelectedSource());
        Assert.AreEqual(FlightPlanNavigationSourceKind.AircraftFms, workspace.ConfirmedPlan!.Source);
        Assert.IsTrue(workspace.ConfirmedPlan.NavigationIdentityValidated == false);
        Assert.AreEqual(3, workspace.ConfirmedPlan.OrderedWaypoints.Count);
        Assert.AreEqual("ALPHA", workspace.ConfirmedPlan.OrderedWaypoints[1].Identifier);
    }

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

    private static SimBriefPlanResult SimBrief(string[] route) => new()
    {
        Status = SimBriefPlanStatus.Parsed,
        Source = SimBriefPlanSource.OperatorProvided,
        OriginIcao = OriginIcao,
        DestinationIcao = DestinationIcao,
        CruiseAltitudeFeet = 35000,
        AiracCycle = "2408",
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
