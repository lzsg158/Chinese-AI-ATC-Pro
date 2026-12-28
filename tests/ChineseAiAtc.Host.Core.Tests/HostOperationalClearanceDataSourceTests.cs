using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Host.Core.Tests;

[TestClass]
public sealed class HostOperationalClearanceDataSourceTests
{
    internal static readonly DateTimeOffset Now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

    private static string DataPath(string name) =>
        Path.Combine(AppContext.BaseDirectory, "data", name);

    private static string NewSessionId() => Guid.NewGuid().ToString("N");

    internal static HostOperationalClearanceInputs Inputs(string sessionId, string callsign)
    {
        var airspace = RealAtcAirspaceJson.Deserialize(File.ReadAllText(DataPath("real-atc-airspace.json")));
        var frequency = FrequencyPlanJson.Deserialize(File.ReadAllText(DataPath("frequency-plan.json")));
        var plan = new ActiveFlightPlan
        {
            PreviewVersion = 1,
            ConfirmedAtUtc = Now.AddMinutes(-5),
            Plan = new SimBriefPlanResult
            {
                Status = SimBriefPlanStatus.Parsed,
                Source = SimBriefPlanSource.OperatorProvided,
                Callsign = callsign,
                OriginIcao = "ZBAA",
                DestinationIcao = "ZSSS",
                RouteTokens = ["TEST"]
            }
        };
        return new HostOperationalClearanceInputs
        {
            Session = new HostClearanceSessionSnapshot(
                "aircraft-1", sessionId, callsign, AtcStation.Ground, FlightPhase.Parked, 1, plan),
            CurrentAirport = new HostCurrentAirportObservation(
                HostCurrentAirportState.Identified,
                "CN-APT-0017",
                "北京首都国际机场",
                "ZBAA",
                "ZB",
                "测试机场",
                0,
                Now,
                "verified",
                [
                    new HostCurrentAirportPosition(
                        "POS-CN-APT-0017-GND", "地面", "地面", 119.975m, 25, true, true, [], []),
                    new HostCurrentAirportPosition(
                        "POS-CN-APT-0017-TWR", "塔台", "塔台", 118.975m, 25, true, true, [], [])
                ],
                [],
                []),
            OriginAirportRecordId = "CN-APT-0017",
            DestinationAirportRecordId = "CN-APT-0074",
            AirspacePlan = airspace,
            FrequencyPlan = frequency,
            Ground = new HostClearanceGroundObservation
            {
                Source = "test-ground",
                SessionId = sessionId,
                AirportRecordId = "CN-APT-0017",
                AirportIcao = "ZBAA",
                ObservedAtUtc = Now.AddSeconds(-1),
                Runway = "09",
                GroundRouteId = "ROUTE-TEST",
                TaxiRoute = "A B",
                HoldShortPoint = "A1",
                StandAreaStatus = GroundAreaSafetyStatus.Clear,
                GroundRouteStatus = GroundRouteValidationStatus.Validated,
                RunwayCrossingStatus = RunwayCrossingAuthorizationStatus.NotRequired
            },
            Telemetry = new BridgeTelemetryObservation(Guid.NewGuid(), 1, 1, "{}"),
            Radio = new BridgeRadioTelemetry
            {
                Com1 = new RadioState
                {
                    RadioUnit = RadioUnit.COM1,
                    IsAvailable = true,
                    ActiveFrequencyMHz = 119.975m,
                    ObservedAt = Now.AddSeconds(-1)
                },
                TransmitRadio = RadioUnit.COM1,
                ObservedAt = Now.AddSeconds(-1)
            }
        };
    }

    private static HostOperationalClearancePolicy Policy() => new()
    {
        TrustGroundSource = true,
        TrustedGroundSource = "test-ground",
        TrustRadioObservation = true
    };

    [TestMethod]
    public async Task ProductionSource_TaxiBuildsCandidateAndEvidenceWithProvenance()
    {
        var sessionId = NewSessionId();
        var inputs = Inputs(sessionId, "CCA1234");
        var source = new HostOperationalClearanceDataSource(_ => inputs, Policy(), () => Now);
        var context = new HostClearanceInstructionContext(
            "aircraft-1", sessionId, "CCA1234", AtcStation.Ground, FlightPhase.Parked, 1,
            AtcIntent.RequestTaxi);

        var candidate = source.GetCandidate(context);
        var proposal = new OperationalClearanceProposal
        {
            SessionId = sessionId,
            Callsign = "CCA1234",
            AirportId = candidate!.AirportId,
            Intent = AtcIntent.RequestTaxi,
            RequestedByStation = AtcStation.Ground,
            GroundRouteId = candidate.Fields.GroundRouteId
        };
        var gateContext = new OperationalClearanceContext(
            sessionId, "CCA1234", candidate.AirportId, AtcStation.Ground, FlightPhase.Parked);

        var evidence = await source.GetEvidenceAsync(proposal, gateContext);
        var validation = await new OperationalClearanceGate(source)
            .ValidateAsync(proposal, gateContext, Now);

        Assert.IsNotNull(candidate);
        Assert.AreEqual("CN-APT-0017", candidate.AirportId);
        Assert.AreEqual(AtcPhraseologyScenario.TaxiInstruction, candidate.Fields.Scenario);
        Assert.IsNotNull(candidate.RouteResolution);
        Assert.IsTrue(candidate.RouteResolution!.IsAvailable);
        Assert.IsNotNull(evidence);
        Assert.AreEqual(GroundRouteValidationStatus.Validated, evidence!.GroundRouteStatus);
        Assert.IsTrue(evidence.ActiveRadioVerified);
        Assert.AreEqual(OperationalEvidenceTrust.Trusted,
            evidence.Provenance[OperationalEvidenceField.ActiveRadio].Trust);
        Assert.AreEqual(OperationalEvidenceTrust.Trusted,
            evidence.Provenance[OperationalEvidenceField.GroundRouteId].Trust);
        Assert.AreEqual(Now.AddSeconds(-1),
            evidence.Provenance[OperationalEvidenceField.ActiveRadio].ObservedAtUtc);
        if (validation.Status != ClearanceValidationStatus.ValidatedForControllerReview)
            Assert.Fail("failures=" + string.Join(",", validation.Failures));
        Assert.IsTrue(validation.CanPresentForControllerReview);
    }

    [TestMethod]
    public async Task ProductionSource_TakeoffWithMissingWeatherOrTrafficFailsClosed()
    {
        var sessionId = NewSessionId();
        var inputs = Inputs(sessionId, "CCA1234") with
        {
            Session = Inputs(sessionId, "CCA1234").Session! with
            {
                ActiveStation = AtcStation.Tower,
                CurrentFlightPhase = FlightPhase.Taxi
            },
            Ground = Inputs(sessionId, "CCA1234").Ground! with
            {
                StandAreaStatus = GroundAreaSafetyStatus.Clear,
                GroundRouteStatus = GroundRouteValidationStatus.Validated
            }
        };
        var source = new HostOperationalClearanceDataSource(_ => inputs, Policy(), () => Now);
        var context = new HostClearanceInstructionContext(
            "aircraft-1", sessionId, "CCA1234", AtcStation.Tower, FlightPhase.Taxi, 1,
            AtcIntent.RequestTakeoff);

        Assert.IsNull(source.GetCandidate(context));
        var proposal = new OperationalClearanceProposal
        {
            SessionId = sessionId,
            Callsign = "CCA1234",
            AirportId = "CN-APT-0017",
            Intent = AtcIntent.RequestTakeoff,
            RequestedByStation = AtcStation.Tower,
            Runway = "09"
        };
        var gateContext = new OperationalClearanceContext(
            sessionId, "CCA1234", "CN-APT-0017", AtcStation.Tower, FlightPhase.Taxi);
        Assert.IsNull(await source.GetEvidenceAsync(proposal, gateContext));
    }

    [TestMethod]
    public async Task ProductionSource_MissingActivePlanOrUnverifiedAirportFailsClosed()
    {
        var sessionId = NewSessionId();
        var noPlan = Inputs(sessionId, "CCA1234") with
        {
            Session = Inputs(sessionId, "CCA1234").Session! with { ActiveFlightPlan = null }
        };
        var source = new HostOperationalClearanceDataSource(_ => noPlan, Policy(), () => Now);
        var context = new HostClearanceInstructionContext(
            "aircraft-1", sessionId, "CCA1234", AtcStation.Ground, FlightPhase.Parked, 1,
            AtcIntent.RequestTaxi);
        Assert.IsNull(source.GetCandidate(context));

        var unverified = Inputs(sessionId, "CCA1234") with
        {
            CurrentAirport = Inputs(sessionId, "CCA1234").CurrentAirport! with
            {
                State = HostCurrentAirportState.Unmatched
            }
        };
        var source2 = new HostOperationalClearanceDataSource(_ => unverified, Policy(), () => Now);
        Assert.IsNull(source2.GetCandidate(context));
        await Task.CompletedTask;
    }

    [TestMethod]
    public void ProductionSource_ThrowingInputCallbackOrInvalidPlanFailsClosed()
    {
        var sessionId = NewSessionId();
        var throwing = new HostOperationalClearanceDataSource(_ => throw new InvalidOperationException("test"));
        var context = new HostClearanceInstructionContext(
            "aircraft-1", sessionId, "CCA1234", AtcStation.Ground, FlightPhase.Parked, 1,
            AtcIntent.RequestTaxi);
        Assert.IsNull(throwing.GetCandidate(context));

        var inputs = Inputs(sessionId, "CCA9999");
        var source = new HostOperationalClearanceDataSource(_ => inputs, Policy(), () => Now);
        Assert.IsNull(source.GetCandidate(context));
    }
    private sealed class FacilityClock : TimeProvider
    {
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => 0;
    }

    internal sealed class FacilitySession
    {
        private const uint FirstRequest = 0x20000001;
        private readonly FacilityClock _clock = new();
        public readonly AirportCatalog Catalog = new();
        public LiveAirportFacilityReceiver Receiver = null!;
        public LiveAirportEvidence Evidence = null!;

        public LiveAirportFacilityReceiver Open()
        {
            const string key = "CN-APT-0017";
            Catalog.AirportRecords.Add(new AirportCatalogRecord
            {
                Id = key, AirportName = "北京首都国际机场", SimulatorAirportIdent = "ZBAA"
            });
            var facility = new MsfsAirportFacilityRecord
            {
                Icao = "ZBAA", ReportedIcao = "ZBAA", Region = "ZB", AirportName = "北京首都国际机场",
                Country = "China", Latitude = 30, Longitude = 110, ElevationM = 80,
                Runways = 1, TaxiPoints = 2, TaxiPaths = 1, ParkingSpots = 1,
                TaxiNames = 1, Jetways = 1, Starts = 1, Approaches = 1
            };
            var scan = new MsfsAirportFacilityImportResult
            {
                InventoryStatus = "complete", InventoryReportedRows = 1, InventoryValidRows = 1,
                InventoryInvalidRows = 0, InventoryRejectedPackets = 0,
                InventoryRecords = [new MsfsAirportInventoryRecord
                {
                    Icao = facility.Icao, Region = facility.Region, Latitude = 30, Longitude = 110, ElevationM = 80
                }],
                FacilityRecords = [facility],
                FacilityResults = [new MsfsAirportFacilityResult
                {
                    Icao = facility.Icao, Region = facility.Region, Status = "complete", Reason = "sdk_end"
                }],
                SourceSha256 = new string('A', 64)
            };
            var service = new MsfsAirportMappingDecisionService();
            var verified = service.ApplyImport(Catalog, MsfsAirportMappingLedgerFactory.CreateEmpty(Catalog), scan);
            var ledger = service.ReviewScene(Catalog, verified, key, "default-scenery-verified", "test-reviewer",
                DateTimeOffset.UnixEpoch.AddDays(20000), "evidence://test/scene", new string('B', 64), "test-package");
            Evidence = new(Guid.NewGuid(), key, scan.SourceSha256,
                ledger.AirportMappings.Single().Evidence!.EvidenceSha256, "test-package", new string('B', 64));
            Receiver = LiveAirportFacilityReceiver.TryBind(Catalog, ledger, Evidence, _clock)!;
            Assert.IsNotNull(Receiver);
            Line("""{"type":"connection","status":"connected"}""");
            Line(JsonSerializer.Serialize(new
            {
                type = "telemetry", source = "MSFS2024_SIMCONNECT", generation = 1, seq = 1, lat = 30, lon = 110
            }));
            foreach (var line in Batch()) Line(line);
            return Receiver;
        }

        private void Line(string? line) => Receiver.Receive(Evidence.ProcessInstance, Evidence, line);

        private IEnumerable<string> Batch()
        {
            string Tag(object item)
            {
                var node = JsonSerializer.SerializeToNode(item)!.AsObject();
                node["type"] ??= "facility";
                node["icao"] = "ZBAA";
                node["generation"] = 1;
                node["requestId"] = FirstRequest;
                node["attempt"] = 1;
                return node.ToJsonString();
            }

            yield return Tag(new { kind = "taxiName", index = 0, name = "A" });
            yield return Tag(new
            {
                kind = "airport", index = 0, reportedIcao = "ZBAA", region = "ZB", closed = 0,
                lat = 30, lon = 110, elevationM = 80, name64 = "北京首都国际机场", country = "China",
                runways = 1, taxiPoints = 2, taxiPaths = 1, parkingSpots = 1,
                taxiNames = 1, jetways = 1, starts = 1, approaches = 1
            });
            for (var i = 0; i < 2; i++)
                yield return Tag(new { kind = "taxiPoint", index = i, pointType = 1, orientation = 0, biasXM = i, biasZM = 0 });
            yield return Tag(new { kind = "taxiPath", index = 0, pathType = 1, widthM = 10,
                start = 0, end = 1, nameIndex = 0, runwayNumber = 0, runwayDesignator = 0 });
            yield return Tag(new { kind = "runway", index = 0, lat = 30, lon = 110, elevationM = 80,
                headingDeg = 90, lengthM = 2000, widthM = 40, primaryNumber = 9, primaryDesignator = 0,
                secondaryNumber = 27, secondaryDesignator = 0, primaryClosed = 0, secondaryClosed = 0,
                primaryTakeoff = 1, primaryLanding = 1, secondaryTakeoff = 1, secondaryLanding = 1 });
            yield return Tag(new { kind = "parking", index = 0, parkingType = 1, pointType = 0,
                name = 1, suffix = 0, number = 1, headingDeg = 50, radiusM = 20, biasXM = 2, biasZM = 4 });
            yield return Tag(new { kind = "jetway", index = 0, parkingGate = 1, parkingSuffix = 0, parkingSpot = 0 });
            yield return Tag(new { kind = "start", index = 0, lat = 30, lon = 110, elevationM = 80,
                headingDeg = 90, number = 9, designator = 0, startType = 1 });
            yield return Tag(new { kind = "approach", index = 0, approachType = 0, runwayNumber = 9,
                runwayDesignator = 0, fafIcao = "", fafRegion = "", fafHeadingDeg = 90, fafAltitudeM = 0 });
            yield return Tag(new { type = "facilityResult", region = "ZB", status = "complete",
                reason = "sdk_end", taxiData = "records-present" });
        }
    }

    internal static (BridgeWeatherObservation Ambient, BridgeMetarObservation Metar) Weather()
    {
        var day = Now.Day;
        var metar = new MetarObservation(
            RawReport: $"METAR ZBAA {day:00}1145Z 27010KT 8000 FEW030 20/12 Q1015",
            ReportType: "METAR", StationId: "ZBAA", DayOfMonth: day, HourUtc: 11, MinuteUtc: 45,
            IsAutomated: false, IsCorrected: false, Cavok: false,
            Wind: new MetarWindObservation(270, 10, null, null, null, "27010KT"),
            Visibility: new MetarVisibilityObservation(8000, MetarVisibilityComparison.Exact, "8000"),
            RunwayVisualRanges: [], PresentWeatherCodes: [],
            CloudLayers: [new MetarCloudLayer("FEW", 3000, null, false)],
            SkyConditionMarkers: [], CeilingFeet: null, CeilingUnknown: false,
            TemperatureCelsius: 20, DewPointCelsius: 12, AltimeterHpa: 1015,
            Remarks: null, UnparsedTokens: []);
        var ambient = new BridgeWeatherObservation(
            Guid.NewGuid(), 1, 2, 1, 30, 110, 100, 1015, 1013, false,
            10, 270, 8000, 20, 0, null, Stopwatch.GetTimestamp());
        var bridgeMetar = new BridgeMetarObservation(
            Guid.NewGuid(), Guid.NewGuid(), "ZBAA", metar.RawReport, metar, Stopwatch.GetTimestamp());
        return (ambient, bridgeMetar);
    }

    internal static BridgeTelemetryObservation UserTelemetry(Guid process)
    {
        var json = """{"type":"telemetry","source":"MSFS2024_SIMCONNECT","seq":2,"generation":1,"elapsedSeconds":10,"lat":30.002,"lon":110,"altitudeFt":0,"groundSpeedKt":10,"verticalFpm":0,"onGround":true,"trackDeg":90,"aglFt":0}""";
        return new BridgeTelemetryObservation(process, 1, 2, json);
    }

    internal static BridgeTrafficObservation Traffic(Guid process)
    {
        var receivedAt = Stopwatch.GetTimestamp();
        return new BridgeTrafficObservation(
            process, 1, 125, 1, 100_000, 9.9, 10.1, 1, 1, 0, 1, 0, 0,
            true, true, false, false, "complete", [], receivedAt);
    }

    internal static HostOperationalClearancePolicy RunwayPolicy() => new()
        {
            TrustGroundSource = true,
            TrustedGroundSource = "test-ground",
            TrustRadioObservation = true,
            TrustWeatherObservation = true,
            TrustRunwayObservation = true,
            TrustTrafficProjection = true,
            MinimumVisibilityMeters = 1000,
            MaximumWindSpeedKnots = 30,
            RunwayOccupancy = new RunwayOccupancyPolicy(
                MaximumTrafficSnapshotAgeSeconds: 5,
                MaximumUserTelemetryAgeSeconds: 5,
                MaximumSampleAgeSeconds: 5,
                MaximumTimeAlignmentSeconds: 3,
                AircraftReferencePointMarginMeters: 20,
                LowAircraftProtectionHeightFeet: 100),
            TrafficSeparation = new TrafficSeparationPolicy(
                RequiredCoverageRadiusMeters: 100_000,
                AirborneMinimumHorizontalMeters: 5_000,
                AirborneMinimumVerticalFeet: 1_000,
                GroundMinimumHorizontalMeters: 30,
                PredictionHorizonSeconds: 55,
                MaximumSnapshotAgeSeconds: 5,
                MaximumSampleAgeSeconds: 5,
                MaximumAlignmentSeconds: 3,
                MovingTrackMinimumGroundSpeedKnots: 1)
        };

    [TestMethod]
    public async Task ProductionSource_TakeoffUsesWeatherRunwayTrafficEvidenceAndProvenance()
    {
        var sessionId = NewSessionId();
        var facilitySession = new FacilitySession();
        var facility = facilitySession.Open();
        var (ambient, metar) = Weather();
        var weather = new HostWeatherWorkspace().Build(ambient, metar, Now);
        var process = facilitySession.Evidence.ProcessInstance;
        var traffic = Traffic(process);
        var telemetry = UserTelemetry(process);
        var baseInputs = Inputs(sessionId, "CCA1234");
        var inputs = baseInputs with
        {
            Session = baseInputs.Session! with
            {
                ActiveStation = AtcStation.Tower,
                CurrentFlightPhase = FlightPhase.Taxi
            },
            Ground = baseInputs.Ground! with
            {
                Runway = "09",
                GroundRouteId = "ROUTE-TEST",
                TaxiRoute = "A B",
                HoldShortPoint = "A1"
            },
            Weather = weather,
            Telemetry = telemetry,
            Traffic = traffic,
            FacilityReceiver = facility,
            FacilityEvidence = facilitySession.Evidence,
            Radio = new BridgeRadioTelemetry
            {
                Com1 = new RadioState
                {
                    RadioUnit = RadioUnit.COM1,
                    IsAvailable = true,
                    ActiveFrequencyMHz = 118.975m,
                    ObservedAt = Now.AddSeconds(-1)
                },
                TransmitRadio = RadioUnit.COM1,
                ObservedAt = Now.AddSeconds(-1)
            }
        };
        var policy = RunwayPolicy();
        var source = new HostOperationalClearanceDataSource(_ => inputs, policy, () => Now);
        var context = new HostClearanceInstructionContext(
            "aircraft-1", sessionId, "CCA1234", AtcStation.Tower, FlightPhase.Taxi, 1,
            AtcIntent.RequestTakeoff);

        var candidate = source.GetCandidate(context);
        Assert.IsNotNull(candidate);
        var proposal = new OperationalClearanceProposal
        {
            SessionId = sessionId, Callsign = "CCA1234", AirportId = candidate!.AirportId,
            Intent = AtcIntent.RequestTakeoff, RequestedByStation = AtcStation.Tower, Runway = "09"
        };
        var gateContext = new OperationalClearanceContext(
            sessionId, "CCA1234", candidate.AirportId, AtcStation.Tower, FlightPhase.Taxi);
        var evidence = await source.GetEvidenceAsync(proposal, gateContext);
        var validation = await new OperationalClearanceGate(source)
            .ValidateAsync(proposal, gateContext, Now);

        Assert.IsNotNull(candidate);
        Assert.AreEqual(AtcPhraseologyScenario.TakeoffInstruction, candidate.Fields.Scenario);
        Assert.IsNotNull(evidence);
        Assert.AreEqual(RunwayOccupancyStatus.Clear, evidence!.RunwayOccupancy);
        Assert.AreEqual(WeatherOperationalStatus.WithinLimits, evidence.WeatherStatus);
        Assert.AreEqual(TrafficSeparationStatus.Satisfied, evidence.TrafficStatus);
        Assert.AreEqual(OperationalEvidenceTrust.Trusted,
            evidence.Provenance[OperationalEvidenceField.WeatherStatus].Trust);
        Assert.AreEqual(OperationalEvidenceTrust.Trusted,
            evidence.Provenance[OperationalEvidenceField.RunwayOccupancy].Trust);
        Assert.AreEqual(OperationalEvidenceTrust.Trusted,
            evidence.Provenance[OperationalEvidenceField.TrafficStatus].Trust);
        if (validation.Status != ClearanceValidationStatus.ValidatedForControllerReview)
            Assert.Fail("failures=" + string.Join(",", validation.Failures));
        Assert.IsTrue(validation.CanPresentForControllerReview);
    }

}
