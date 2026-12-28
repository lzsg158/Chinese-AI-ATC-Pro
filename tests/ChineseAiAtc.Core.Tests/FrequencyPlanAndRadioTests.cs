using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class FrequencyPlanJsonAndValidationTests
{
    private const string SamplePlanJson = """
    {
      "schemaVersion": 1,
      "planId": "CN-SIM-FREQ-PLAN",
      "planVersion": "0.1.0-test",
      "origin": "project-authored-fictional",
      "updatedAt": "2026-12-15T00:00:00Z",
      "regions": [
        { "id": "REG-1", "name": "模拟管制区", "cityIds": ["CITY-1"] }
      ],
      "cities": [
        {
          "id": "CITY-1",
          "name": "模拟城市",
          "regionId": "REG-1",
          "terminalPositionIds": ["POS-APP", "POS-DEP"],
          "accSectors": [
            {
              "id": "ACC-1",
              "name": "模拟区调",
              "frequency": { "frequencyMHz": 127.325, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" },
              "enabled": true,
              "adjacentSectorIds": [],
              "handoffTargetSectorIds": []
            }
          ]
        }
      ],
      "airports": [
        {
          "id": "APT-1",
          "name": "模拟机场",
          "cityId": "CITY-1",
          "simAirportIdent": "SIM1",
          "positions": {
            "clearanceDelivery": {
              "id": "POS-DEL", "displayName": "放行",
              "frequency": { "frequencyMHz": 121.025, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" },
              "enabled": true, "handoffTargetPositionIds": ["POS-GND"]
            },
            "ground": {
              "id": "POS-GND", "displayName": "地面",
              "frequency": { "frequencyMHz": 121.775, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" },
              "enabled": true, "handoffTargetPositionIds": ["POS-TWR"]
            },
            "tower": {
              "id": "POS-TWR", "displayName": "塔台",
              "frequency": { "frequencyMHz": 118.275, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" },
              "enabled": true, "handoffTargetPositionIds": ["POS-DEP"]
            },
            "departure": {
              "id": "POS-DEP", "displayName": "离场",
              "frequency": { "frequencyMHz": 124.825, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" },
              "enabled": true, "handoffTargetPositionIds": ["ACC-1"]
            },
            "approach": {
              "id": "POS-APP", "displayName": "进近",
              "frequency": { "frequencyMHz": 125.625, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" },
              "enabled": true, "handoffTargetPositionIds": ["POS-TWR"]
            },
            "apron": {
              "id": "POS-APRON", "displayName": "机坪",
              "frequency": { "frequencyMHz": 122.225, "spacingKHz": 25, "enabled": false, "radioUnit": "COM2" },
              "enabled": false, "handoffTargetPositionIds": []
            }
          }
        }
      ],
      "handoffRoutes": [
        { "id": "ROUTE-1", "fromPositionId": "POS-DEL", "toPositionId": "POS-GND" },
        { "id": "ROUTE-2", "fromPositionId": "POS-GND", "toPositionId": "POS-TWR" },
        { "id": "ROUTE-3", "fromPositionId": "POS-TWR", "toPositionId": "POS-DEP" },
        { "id": "ROUTE-4", "fromPositionId": "POS-DEP", "toPositionId": "ACC-1" },
        { "id": "ROUTE-5", "fromPositionId": "POS-APP", "toPositionId": "POS-TWR" }
      ]
    }
    """;

    private static FrequencyPlan CreatePlan() => FrequencyPlanJson.Deserialize(SamplePlanJson);

    [TestMethod]
    public void DeserializeAndValidate_ProjectAuthoredSample_IsValid()
    {
        var plan = CreatePlan();

        var result = new FrequencyPlanValidator().Validate(plan);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Issues));
        Assert.AreEqual("CN-SIM-FREQ-PLAN", plan.PlanId);
        Assert.AreEqual(RadioUnit.COM1, plan.Airports[0].Positions.Tower!.Frequency.RadioUnit);
    }

    [TestMethod]
    public void SerializeAndDeserialize_PreservesRadioUnitAndFrequency()
    {
        var original = CreatePlan();

        var serialized = FrequencyPlanJson.Serialize(original);
        var restored = FrequencyPlanJson.Deserialize(serialized);

        Assert.AreEqual(original.Airports[0].Positions.Tower!.Frequency.FrequencyMHz,
            restored.Airports[0].Positions.Tower!.Frequency.FrequencyMHz);
        Assert.AreEqual(RadioUnit.COM1, restored.Airports[0].Positions.Tower!.Frequency.RadioUnit);
    }

    [TestMethod]
    public void Validator_RejectsDuplicateEnabledFrequencyWithinRegion()
    {
        var plan = CreatePlan();
        var airport = plan.Airports[0];
        var duplicateTower = airport.Positions.Tower! with
        {
            Frequency = airport.Positions.Ground!.Frequency
        };
        var changedAirport = airport with
        {
            Positions = airport.Positions with { Tower = duplicateTower }
        };
        var changedPlan = plan with { Airports = [changedAirport] };

        var result = new FrequencyPlanValidator().Validate(changedPlan);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "DUPLICATE_FREQUENCY_IN_REGION"));
    }

    [TestMethod]
    public void Validator_AllowsDuplicateFrequencyWhenPositionsAreExplicitlyCombined()
    {
        var plan = CreatePlan();
        var airport = plan.Airports[0];
        var combinedTower = airport.Positions.Tower! with
        {
            Frequency = airport.Positions.Ground!.Frequency,
            CombinedWithPositionIds = ["POS-GND"]
        };
        var combinedGround = airport.Positions.Ground! with
        {
            CombinedWithPositionIds = ["POS-TWR"]
        };
        var changedAirport = airport with
        {
            Positions = airport.Positions with
            {
                Tower = combinedTower,
                Ground = combinedGround
            }
        };
        var changedPlan = plan with { Airports = [changedAirport] };

        var result = new FrequencyPlanValidator().Validate(changedPlan);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Issues));
    }

    [TestMethod]
    public void Validator_RejectsOneWayCombinedPosition()
    {
        var plan = CreatePlan();
        var airport = plan.Airports[0];
        var combinedTower = airport.Positions.Tower! with
        {
            Frequency = airport.Positions.Ground!.Frequency,
            CombinedWithPositionIds = ["POS-GND"]
        };
        var changedAirport = airport with
        {
            Positions = airport.Positions with { Tower = combinedTower }
        };
        var changedPlan = plan with { Airports = [changedAirport] };

        var result = new FrequencyPlanValidator().Validate(changedPlan);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "COMBINED_POSITION_NOT_MUTUAL"));
    }

    [TestMethod]
    public void Validator_RejectsCombinedGroupFrequencyMismatch()
    {
        var plan = CreatePlan();
        var airport = plan.Airports[0];
        var combinedGround = airport.Positions.Ground! with
        {
            CombinedWithPositionIds = ["POS-TWR"]
        };
        var combinedTower = airport.Positions.Tower! with
        {
            CombinedWithPositionIds = ["POS-GND"]
        };
        var changedAirport = airport with
        {
            Positions = airport.Positions with
            {
                Ground = combinedGround,
                Tower = combinedTower
            }
        };
        var changedPlan = plan with { Airports = [changedAirport] };

        var result = new FrequencyPlanValidator().Validate(changedPlan);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "COMBINED_POSITION_FREQUENCY_MISMATCH"));
    }

    [TestMethod]
    public void Validator_RejectsCombinedGroupWithDisabledMember()
    {
        var plan = CreatePlan();
        var airport = plan.Airports[0];
        var combinedGround = airport.Positions.Ground! with
        {
            CombinedWithPositionIds = ["POS-APRON"]
        };
        var combinedApron = airport.Positions.Apron! with
        {
            CombinedWithPositionIds = ["POS-GND"]
        };
        var changedAirport = airport with
        {
            Positions = airport.Positions with
            {
                Ground = combinedGround,
                Apron = combinedApron
            }
        };
        var changedPlan = plan with { Airports = [changedAirport] };

        var result = new FrequencyPlanValidator().Validate(changedPlan);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "COMBINED_POSITION_DISABLED"));
    }

    [TestMethod]
    public void Validator_AllowsFrequencyReuseAcrossDifferentRegions()
    {
        var plan = CreatePlan();
        var secondRegion = new FrequencyRegion
        {
            Id = "REG-2",
            Name = "另一个模拟管制区",
            CityIds = ["CITY-2"]
        };
        var secondCity = new FrequencyCity
        {
            Id = "CITY-2",
            Name = "另一个模拟城市",
            RegionId = "REG-2",
            AccSectors =
            [
                new FrequencyAccSector
                {
                    Id = "ACC-2",
                    Name = "另一个区调",
                    Frequency = new FrequencyAssignment
                    {
                        FrequencyMHz = 127.325m,
                        SpacingKHz = 25m,
                        Enabled = true,
                        RadioUnit = RadioUnit.COM1
                    },
                    Enabled = true
                }
            ]
        };
        var changedPlan = plan with
        {
            Regions = [.. plan.Regions, secondRegion],
            Cities = [.. plan.Cities, secondCity]
        };

        var result = new FrequencyPlanValidator().Validate(changedPlan);

        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Issues));
    }

    [TestMethod]
    public void Validator_RejectsBrokenAirportCityRelationship()
    {
        var plan = CreatePlan();
        var changedAirport = plan.Airports[0] with { CityId = "CITY-MISSING" };
        var changedPlan = plan with { Airports = [changedAirport] };

        var result = new FrequencyPlanValidator().Validate(changedPlan);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "UNKNOWN_AIRPORT_CITY"));
    }

    [TestMethod]
    public void Validator_RejectsUnknownHandoffTarget()
    {
        var plan = CreatePlan();
        var brokenRoute = plan.HandoffRoutes[0] with { ToPositionId = "POS-MISSING" };
        var changedPlan = plan with { HandoffRoutes = [brokenRoute, .. plan.HandoffRoutes.Skip(1)] };

        var result = new FrequencyPlanValidator().Validate(changedPlan);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "UNKNOWN_HANDOFF_TARGET"));
    }


    [TestMethod]
    public void Validator_AcceptsSchemaV2ProjectAirportWithoutSimulatorIdent()
    {
        var plan = FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));

        var result = new FrequencyPlanValidator().Validate(plan);

        Assert.AreEqual(2, plan.SchemaVersion);
        Assert.IsTrue(plan.Airports.Count > 0);
        Assert.IsTrue(plan.Airports.All(airport => !string.IsNullOrWhiteSpace(airport.AirportRecordId)));
        Assert.IsTrue(plan.Airports.All(airport => string.IsNullOrWhiteSpace(airport.SimAirportIdent)));
        Assert.IsTrue(result.IsValid, string.Join(Environment.NewLine, result.Issues));
        Assert.AreEqual(0, result.WarningCount);
    }

    [TestMethod]
    public void Validator_StillRequiresSimulatorIdentForSchemaV1Airport()
    {
        var plan = CreatePlan();
        var airport = plan.Airports[0] with { SimAirportIdent = string.Empty };
        var changed = plan with { Airports = [airport] };

        var result = new FrequencyPlanValidator().Validate(changed);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "SIM_AIRPORT_IDENT_REQUIRED"));
    }

    [TestMethod]
    public void Validator_RequiresProjectAirportRecordIdForSchemaV2Airport()
    {
        var plan = FrequencyPlanJson.Deserialize(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "data", "frequency-plan.json")));
        var airport = plan.Airports[0] with { AirportRecordId = null };
        var changed = plan with { Airports = [airport] };

        var result = new FrequencyPlanValidator().Validate(changed);

        Assert.IsTrue(result.Issues.Any(issue => issue.Code == "AIRPORT_RECORD_ID_REQUIRED"));
    }

    [TestMethod]
    public void Validator_ReportsEmptyMasterAsWarningRatherThanInventingCoverage()
    {
        var emptyPlan = FrequencyPlanJson.Deserialize("""
        {
          "schemaVersion": 1,
          "planId": "CN-SIM-FREQ-PLAN",
          "planVersion": "0.1.0",
          "origin": "project-authored-fictional",
          "updatedAt": "2026-12-15T00:00:00Z",
          "regions": [],
          "cities": [],
          "airports": [],
          "handoffRoutes": []
        }
        """);

        var result = new FrequencyPlanValidator().Validate(emptyPlan);

        Assert.IsTrue(result.IsValid);
        Assert.IsTrue(result.Issues.Any(issue =>
            issue.Code == "CATALOGUE_NOT_POPULATED"
            && issue.Severity == FrequencyPlanIssueSeverity.Warning));
    }
}

[TestClass]
public sealed class FrequencyRasterValidationTests
{
    [TestMethod]
    public void TwentyFiveKhz_ValidChannelIsAccepted()
    {
        var assignment = new FrequencyAssignment
        {
            FrequencyMHz = 118.025m,
            SpacingKHz = 25m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        };

        Assert.IsTrue(FrequencyPlanValidator.IsValidFrequencyAssignment(assignment, out _));
    }

    [TestMethod]
    public void TwentyFiveKhz_OffRasterChannelIsRejected()
    {
        var assignment = new FrequencyAssignment
        {
            FrequencyMHz = 118.020m,
            SpacingKHz = 25m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        };

        Assert.IsFalse(FrequencyPlanValidator.IsValidFrequencyAssignment(assignment, out _));
    }

    [TestMethod]
    public void EightPointThreeThreeKhz_ValidChannelLabelIsAccepted()
    {
        var assignment = new FrequencyAssignment
        {
            FrequencyMHz = 118.005m,
            SpacingKHz = 8.33m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        };

        Assert.IsTrue(FrequencyPlanValidator.IsValidFrequencyAssignment(assignment, out _));
    }

    [TestMethod]
    public void EightPointThreeThreeKhz_InvalidChannelLabelIsRejected()
    {
        var assignment = new FrequencyAssignment
        {
            FrequencyMHz = 118.020m,
            SpacingKHz = 8.33m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        };

        Assert.IsFalse(FrequencyPlanValidator.IsValidFrequencyAssignment(assignment, out _));
    }

    [TestMethod]
    public void FrequencyOutsideComBandIsRejected()
    {
        var assignment = new FrequencyAssignment
        {
            FrequencyMHz = 137.000m,
            SpacingKHz = 25m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        };

        Assert.IsFalse(FrequencyPlanValidator.IsValidFrequencyAssignment(assignment, out _));
    }

    [TestMethod]
    public void EnabledFrequencyWithoutRadioUnitIsRejected()
    {
        var assignment = new FrequencyAssignment
        {
            FrequencyMHz = 118.025m,
            SpacingKHz = 25m,
            Enabled = true
        };

        Assert.IsFalse(FrequencyPlanValidator.IsValidFrequencyAssignment(assignment, out _));
    }
}

[TestClass]
public sealed class FrequencyPlanCatalogTests
{
    [TestMethod]
    public void Catalog_ResolvesAirportPositionAndItsControllerStation()
    {
        var plan = FrequencyPlanJson.Deserialize(FrequencyPlanJsonAndValidationTestsAccessor.SamplePlan);
        var catalog = new FrequencyPlanCatalog(plan);

        var tower = catalog.FindPosition("POS-TWR");

        Assert.IsNotNull(tower);
        Assert.AreEqual(AtcStation.Tower, tower.Station);
        Assert.AreEqual(118.275m, tower.Frequency.FrequencyMHz);
        Assert.IsTrue(tower.IsEnabled);
    }

    [TestMethod]
    public void Catalog_ResolvesAccSectorAsCenter()
    {
        var plan = FrequencyPlanJson.Deserialize(FrequencyPlanJsonAndValidationTestsAccessor.SamplePlan);
        var catalog = new FrequencyPlanCatalog(plan);

        var sector = catalog.FindPosition("ACC-1");

        Assert.IsNotNull(sector);
        Assert.AreEqual(AtcStation.Center, sector.Station);
        Assert.IsTrue(sector.IsAccSector);
    }

    [TestMethod]
    public void Catalog_OnlyAllowsConfiguredHandoffRoutes()
    {
        var plan = FrequencyPlanJson.Deserialize(FrequencyPlanJsonAndValidationTestsAccessor.SamplePlan);
        var catalog = new FrequencyPlanCatalog(plan);

        Assert.IsTrue(catalog.IsHandoffAllowed("POS-GND", "POS-TWR"));
        Assert.IsFalse(catalog.IsHandoffAllowed("POS-GND", "ACC-1"));
    }
}

internal static class FrequencyPlanJsonAndValidationTestsAccessor
{
    public const string SamplePlan = """
    {
      "schemaVersion": 1,
      "planId": "CN-SIM-FREQ-PLAN",
      "planVersion": "0.1.0-test",
      "origin": "project-authored-fictional",
      "updatedAt": "2026-12-15T00:00:00Z",
      "regions": [{ "id": "REG-1", "name": "模拟管制区", "cityIds": ["CITY-1"] }],
      "cities": [{
        "id": "CITY-1", "name": "模拟城市", "regionId": "REG-1",
        "terminalPositionIds": ["POS-APP", "POS-DEP"],
        "accSectors": [{
          "id": "ACC-1", "name": "模拟区调",
          "frequency": { "frequencyMHz": 127.325, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" },
          "enabled": true
        }]
      }],
      "airports": [{
        "id": "APT-1", "name": "模拟机场", "cityId": "CITY-1", "simAirportIdent": "SIM1",
        "positions": {
          "clearanceDelivery": { "id": "POS-DEL", "displayName": "放行", "frequency": { "frequencyMHz": 121.025, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" }, "enabled": true, "handoffTargetPositionIds": ["POS-GND"] },
          "ground": { "id": "POS-GND", "displayName": "地面", "frequency": { "frequencyMHz": 121.775, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" }, "enabled": true, "handoffTargetPositionIds": ["POS-TWR"] },
          "tower": { "id": "POS-TWR", "displayName": "塔台", "frequency": { "frequencyMHz": 118.275, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" }, "enabled": true, "handoffTargetPositionIds": ["POS-DEP"] },
          "departure": { "id": "POS-DEP", "displayName": "离场", "frequency": { "frequencyMHz": 124.825, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" }, "enabled": true, "handoffTargetPositionIds": ["ACC-1"] },
          "approach": { "id": "POS-APP", "displayName": "进近", "frequency": { "frequencyMHz": 125.625, "spacingKHz": 25, "enabled": true, "radioUnit": "COM1" }, "enabled": true },
          "apron": { "id": "POS-APRON", "displayName": "机坪", "frequency": { "frequencyMHz": 122.225, "spacingKHz": 25, "enabled": false, "radioUnit": "COM2" }, "enabled": false }
        }
      }],
      "handoffRoutes": [
        { "id": "ROUTE-1", "fromPositionId": "POS-DEL", "toPositionId": "POS-GND" },
        { "id": "ROUTE-2", "fromPositionId": "POS-GND", "toPositionId": "POS-TWR" },
        { "id": "ROUTE-3", "fromPositionId": "POS-TWR", "toPositionId": "POS-DEP" },
        { "id": "ROUTE-4", "fromPositionId": "POS-DEP", "toPositionId": "ACC-1" },
        { "id": "ROUTE-5", "fromPositionId": "POS-APP", "toPositionId": "POS-TWR" }
      ]
    }
    """;
}

[TestClass]
public sealed class RadioHandoffCoordinatorTests
{
    private static AtcSession CreateSessionAtTakeoffPhase()
    {
        var session = new AtcSession(new AircraftSnapshot { Callsign = "CCA1234" });
        session.SetActiveStation(AtcStation.Ground);
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi);
        session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff);
        return session;
    }

    private static FrequencyPlanCatalog CreateCatalog() =>
        new(FrequencyPlanJson.Deserialize(FrequencyPlanJsonAndValidationTestsAccessor.SamplePlan));

    [TestMethod]
    public async Task PrepareManualHandoff_TunesStandbyAndWaitsForActiveFrequency()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new FakeRadioController(RadioUnit.COM1, activeFrequencyMHz: 121.775m);
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var prepared = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: false);

        Assert.AreEqual(ControllerHandoffStatus.PendingRadioVerification, prepared.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(118.275m, radio.State.StandbyFrequencyMHz);

        var notYetActive = await coordinator.VerifyPendingHandoffAsync(session);
        Assert.AreEqual(ControllerHandoffStatus.FrequencyMismatch, notYetActive.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);

        radio.State = radio.State with
        {
            ActiveFrequencyMHz = 118.275m,
            ObservedAt = DateTimeOffset.UtcNow
        };

        var verified = await coordinator.VerifyPendingHandoffAsync(session);

        Assert.AreEqual(ControllerHandoffStatus.Completed, verified.Status);
        Assert.AreEqual(AtcStation.Tower, session.ActiveStation);
    }

    [TestMethod]
    public async Task PrepareAutomaticHandoff_TunesStandbyActivatesAndVerifiesActiveFrequency()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new FakeRadioController(RadioUnit.COM1, activeFrequencyMHz: 121.775m);
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: true);

        Assert.AreEqual(ControllerHandoffStatus.Completed, result.Status);
        Assert.AreEqual(AtcStation.Tower, session.ActiveStation);
        Assert.AreEqual(118.275m, radio.State.ActiveFrequencyMHz);
        Assert.AreEqual(1, radio.TuneStandbyCallCount);
        Assert.AreEqual(1, radio.ActivateStandbyCallCount);
    }

    [TestMethod]
    public async Task ManualHandoff_DoesNotWriteActiveFrequencyWhenAutoActivateIsRequested()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.ConfigureFrequencyTransferMode(FrequencyTransferMode.Manual);
        var radio = new FakeRadioController(RadioUnit.COM1, activeFrequencyMHz: 121.775m);
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: true);

        Assert.AreEqual(ControllerHandoffStatus.AwaitingManualTransferAuthorization, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(121.775m, radio.State.ActiveFrequencyMHz);
        Assert.AreEqual(118.275m, radio.State.StandbyFrequencyMHz);
        Assert.AreEqual(0, radio.ActivateStandbyCallCount);
    }

    [TestMethod]
    public async Task PrepareHandoff_BlocksWhileReadbackIsPending()
    {
        var session = CreateSessionAtTakeoffPhase();
        session.SetPendingReadbackInstruction(new ReadbackInstruction
        {
            Callsign = "CCA1234",
            Runway = "36"
        });
        var radio = new FakeRadioController(RadioUnit.COM1, activeFrequencyMHz: 121.775m);
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: true);

        Assert.AreEqual(ControllerHandoffStatus.ReadbackPending, result.Status);
        Assert.AreEqual(0, radio.TuneStandbyCallCount);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }

    [TestMethod]
    public async Task PrepareHandoff_RejectsRouteNotInCatalogue()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new FakeRadioController(RadioUnit.COM1, activeFrequencyMHz: 121.775m);
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "ACC-1", automaticallyActivateStandby: true);

        Assert.AreEqual(ControllerHandoffStatus.WrongTarget, result.Status);
        Assert.IsNull(session.PendingHandoffStation);
        Assert.AreEqual(0, radio.ReadCallCount);
    }

    [TestMethod]
    public async Task PrepareHandoff_StopsWhenIdentityChangesDuringRadioRead()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new FakeRadioController(RadioUnit.COM1, activeFrequencyMHz: 121.775m);
        var readCount = 0;
        radio.OnRead = () =>
        {
            readCount++;
            if (readCount == 1)
                session.UpdateAircraft(new AircraftSnapshot { Callsign = "CES5678" });
        };
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: true);

        Assert.AreEqual(ControllerHandoffStatus.NoPendingHandoff, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.IsNull(session.PendingHandoffStation);
        Assert.AreEqual(0, radio.TuneStandbyCallCount);
        Assert.AreEqual(0, radio.ActivateStandbyCallCount);
    }

    [TestMethod]
    public async Task VerifyPendingHandoff_StopsWhenIdentityChangesDuringRadioRead()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new FakeRadioController(RadioUnit.COM1, activeFrequencyMHz: 121.775m);
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);
        var prepared = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: false);
        Assert.AreEqual(ControllerHandoffStatus.PendingRadioVerification, prepared.Status);

        radio.State = radio.State with
        {
            ActiveFrequencyMHz = 118.275m,
            ObservedAt = DateTimeOffset.UtcNow
        };
        radio.OnRead = () => session.UpdateAircraft(new AircraftSnapshot { Callsign = "CES5678" });

        var result = await coordinator.VerifyPendingHandoffAsync(session);

        Assert.AreEqual(ControllerHandoffStatus.NoPendingHandoff, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.IsNull(session.PendingHandoffStation);
    }

    [TestMethod]
    public async Task PrepareHandoff_RadioUnavailable_DoesNotChangeActiveController()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new FakeRadioController(RadioUnit.COM1, activeFrequencyMHz: null, isAvailable: false);
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: false);

        Assert.AreEqual(ControllerHandoffStatus.RadioUnavailable, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(AtcStation.Tower, session.PendingHandoffStation);
    }

    [TestMethod]
    public async Task PrepareHandoff_TuneFailure_LeavesHandoffPendingAndDoesNotChangeStation()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new FakeRadioController(RadioUnit.COM1, activeFrequencyMHz: 121.775m)
        {
            TuneResult = new RadioOperationResult
            {
                Status = RadioOperationStatus.Failed,
                RadioUnit = RadioUnit.COM1,
                RequestedFrequencyMHz = 118.275m,
                Message = "test failure"
            }
        };
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: true);

        Assert.AreEqual(ControllerHandoffStatus.RadioTuneFailed, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(AtcStation.Tower, session.PendingHandoffStation);
        Assert.AreEqual(0, radio.ActivateStandbyCallCount);
    }

    [TestMethod]
    public async Task PrepareHandoff_RejectsWhenActiveFrequencyDoesNotMatchSourcePosition()
    {
        var session = CreateSessionAtTakeoffPhase();
        var radio = new FakeRadioController(RadioUnit.COM1, activeFrequencyMHz: 120.000m);
        var coordinator = new RadioHandoffCoordinator(CreateCatalog(), radio);

        var result = await coordinator.PrepareHandoffAsync(
            session, "POS-GND", "POS-TWR", automaticallyActivateStandby: true);

        Assert.AreEqual(ControllerHandoffStatus.FrequencyMismatch, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
        Assert.AreEqual(0, radio.TuneStandbyCallCount);
    }

    private sealed class FakeRadioController : IRadioController
    {
        public RadioState State { get; set; }
        public RadioOperationResult TuneResult { get; set; }
        public RadioOperationResult ActivateResult { get; set; }
        public int ReadCallCount { get; private set; }
        public int TuneStandbyCallCount { get; private set; }
        public int ActivateStandbyCallCount { get; private set; }
        public Action? OnRead { get; set; }

        public FakeRadioController(
            RadioUnit radioUnit,
            decimal? activeFrequencyMHz,
            bool isAvailable = true)
        {
            State = new RadioState
            {
                RadioUnit = radioUnit,
                IsAvailable = isAvailable,
                ActiveFrequencyMHz = activeFrequencyMHz,
                StandbyFrequencyMHz = null,
                ObservedAt = DateTimeOffset.UtcNow
            };
            TuneResult = new RadioOperationResult
            {
                Status = RadioOperationStatus.Succeeded,
                RadioUnit = radioUnit,
                Message = "standby tuned"
            };
            ActivateResult = new RadioOperationResult
            {
                Status = RadioOperationStatus.Succeeded,
                RadioUnit = radioUnit,
                Message = "standby activated"
            };
        }

        public Task<RadioState> ReadStateAsync(
            RadioUnit radioUnit,
            CancellationToken cancellationToken = default)
        {
            ReadCallCount++;
            OnRead?.Invoke();
            return Task.FromResult(State with { ObservedAt = DateTimeOffset.UtcNow });
        }

        public Task<RadioOperationResult> TuneStandbyAsync(
            RadioUnit radioUnit,
            decimal frequencyMHz,
            CancellationToken cancellationToken = default)
        {
            TuneStandbyCallCount++;
            if (TuneResult.IsSuccess)
            {
                State = State with
                {
                    RadioUnit = radioUnit,
                    StandbyFrequencyMHz = frequencyMHz,
                    ObservedAt = DateTimeOffset.UtcNow
                };
            }

            return Task.FromResult(TuneResult);
        }

        public Task<RadioOperationResult> ActivateStandbyAsync(
            RadioUnit radioUnit,
            CancellationToken cancellationToken = default)
        {
            ActivateStandbyCallCount++;
            if (ActivateResult.IsSuccess)
            {
                State = State with
                {
                    RadioUnit = radioUnit,
                    ActiveFrequencyMHz = State.StandbyFrequencyMHz,
                    StandbyFrequencyMHz = State.ActiveFrequencyMHz,
                    ObservedAt = DateTimeOffset.UtcNow
                };
            }

            return Task.FromResult(ActivateResult);
        }
    }
}


[TestClass]
public sealed class AtcSessionFrequencyGateTests
{
    private static AtcSession CreateSessionWithPendingTowerHandoff()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi);
        session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff);
        session.TryBeginControllerHandoff(AtcStation.Tower, new FrequencyAssignment
        {
            FrequencyMHz = 118.025m,
            SpacingKHz = 25m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        });
        return session;
    }

    [TestMethod]
    public void TryBeginControllerHandoff_RejectsInvalidTargetFrequency()
    {
        var session = new AtcSession();
        session.SetActiveStation(AtcStation.Ground);
        session.TryTransitionFlightPhase(FlightPhase.Unknown, FlightPhase.Parked);
        session.TryTransitionFlightPhase(FlightPhase.Parked, FlightPhase.Taxi);
        session.TryTransitionFlightPhase(FlightPhase.Taxi, FlightPhase.Takeoff);

        var result = session.TryBeginControllerHandoff(AtcStation.Tower, new FrequencyAssignment
        {
            FrequencyMHz = 118.020m,
            SpacingKHz = 25m,
            Enabled = true,
            RadioUnit = RadioUnit.COM1
        });

        Assert.AreEqual(ControllerHandoffStatus.FrequencyNotConfigured, result.Status);
        Assert.IsNull(session.PendingHandoffStation);
    }

    [TestMethod]
    public void TryConfirmControllerHandoff_RejectsDifferentActiveFrequency()
    {
        var session = CreateSessionWithPendingTowerHandoff();
        var state = new RadioState
        {
            RadioUnit = RadioUnit.COM1,
            IsAvailable = true,
            ActiveFrequencyMHz = 118.050m,
            ObservedAt = DateTimeOffset.UtcNow
        };

        var result = session.TryConfirmControllerHandoff(AtcStation.Tower, state);

        Assert.AreEqual(ControllerHandoffStatus.FrequencyMismatch, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }

    [TestMethod]
    public void TryConfirmControllerHandoff_RejectsWrongComUnit()
    {
        var session = CreateSessionWithPendingTowerHandoff();
        var state = new RadioState
        {
            RadioUnit = RadioUnit.COM2,
            IsAvailable = true,
            ActiveFrequencyMHz = 118.025m,
            ObservedAt = DateTimeOffset.UtcNow
        };

        var result = session.TryConfirmControllerHandoff(AtcStation.Tower, state);

        Assert.AreEqual(ControllerHandoffStatus.RadioUnitMismatch, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }

    [TestMethod]
    public void TryConfirmControllerHandoff_RejectsObservationOlderThanHandoffRequest()
    {
        var session = CreateSessionWithPendingTowerHandoff();
        var state = new RadioState
        {
            RadioUnit = RadioUnit.COM1,
            IsAvailable = true,
            ActiveFrequencyMHz = 118.025m,
            ObservedAt = DateTimeOffset.UtcNow.AddMinutes(-1)
        };

        var result = session.TryConfirmControllerHandoff(AtcStation.Tower, state);

        Assert.AreEqual(ControllerHandoffStatus.StaleRadioState, result.Status);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }

    [TestMethod]
    public void CancelControllerHandoff_ClearsPendingFrequencyWithoutChangingActiveStation()
    {
        var session = CreateSessionWithPendingTowerHandoff();

        var result = session.CancelControllerHandoff();

        Assert.AreEqual(ControllerHandoffStatus.CancelledByOperator, result.Status);
        Assert.IsNull(session.PendingHandoffStation);
        Assert.IsNull(session.PendingHandoffFrequency);
        Assert.AreEqual(AtcStation.Ground, session.ActiveStation);
    }
}
