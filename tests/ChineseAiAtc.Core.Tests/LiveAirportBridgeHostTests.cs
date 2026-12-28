using System.Diagnostics;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class LiveAirportBridgeHostTests
{
    private const string Connected = """{"type":"connection","status":"connected"}""";
    private const string Telemetry = """{"type":"telemetry","source":"MSFS2024_SIMCONNECT","seq":1,"generation":1,"lat":30,"lon":110}""";
    private const string WeatherTelemetry = """{"type":"telemetry","source":"MSFS2024_SIMCONNECT","seq":1,"generation":1,"elapsedSeconds":1.0,"lat":30,"lon":110,"weatherObservedElapsedSeconds":0.9,"weatherAgeSeconds":0.1,"weatherSampleLat":30.001,"weatherSampleLon":110.002,"pressureAltitudeFt":8500,"barometerHpa":1013.25,"ambientPressureHpa":1000,"barometerStd":false,"ambientWindVelocityKt":18.5,"ambientWindDirectionDegTrue":275,"ambientVisibilityM":5000,"ambientTemperatureC":16,"ambientPrecipRateMm":0.2,"ambientPrecipStateMask":4}""";
    private static string StreamStart => Connected + "\n" + Telemetry + "\n";

    // The real apphost and OS pipes are used; only the child payload is synthetic.
    private sealed class Child : IDisposable
    {
        public readonly LiveAirportFacilityReceiverTests.Session Data = new LiveAirportFacilityReceiverTests.Session().Open();
        private readonly string directory = Directory.CreateTempSubdirectory("ATC bridge test ").FullName;
        private readonly List<string> copiedFiles = [];
        public string PathToBridge => Path.Combine(directory, "ChineseAiAtcBridge.exe");
        public string Marker => Path.Combine(directory, "live-test");
        public string Batch => StreamStart + string.Join("\n", Data.Batch()) + "\n";

        public Child()
        {
            var apphost = OperatingSystem.IsWindows() ? "ScanFixture.exe" : "ScanFixture";
            foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "LiveBridgeFixture")))
            {
                var copy = Path.GetFileName(file) == apphost ? PathToBridge : Path.Combine(directory, Path.GetFileName(file));
                File.Copy(file, copy);
                copiedFiles.Add(copy);
            }
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(PathToBridge, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        public LiveAirportScene Scene => new(Data.Evidence.AirportRecordId, Data.Evidence.SourceScanSha256,
            Data.Evidence.FacilityEvidenceSha256, Data.Evidence.SceneryPackageId, Data.Evidence.SceneEvidenceSha256);

        public LiveAirportBridgeHost Launch(string input, LiveAirportScene? current, CancellationToken stop = default)
        {
            File.WriteAllText(Marker + ".jsonl", input);
            return new(PathToBridge, Data.Catalog, Data.Ledger, current, stop);
        }

        public void Next(string input)
        {
            File.WriteAllText(Marker + ".tmp", input);
            File.Move(Marker + ".tmp", Marker + ".next");
        }

        public void Dispose()
        {
            if (!OperatingSystem.IsWindows())
            {
                Directory.Delete(directory, recursive: true);
                return;
            }

            // File.Copy can preserve ReadOnly. Even after the awaited child
            // has exited, Windows may briefly lock a copied apphost or DLL.
            var started = Stopwatch.GetTimestamp();
            while (true)
            {
                try
                {
                    foreach (var file in copiedFiles)
                    {
                        if (!File.Exists(file)) continue;
                        var attributes = File.GetAttributes(file);
                        if ((attributes & FileAttributes.ReadOnly) != 0)
                            File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
                    }
                    Directory.Delete(directory, recursive: true);
                    return;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException
                    && Stopwatch.GetElapsedTime(started) < TimeSpan.FromSeconds(5))
                {
                    Thread.Sleep(100);
                }
            }
        }
    }

    private static async Task Until(Func<bool> check)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        while (!check()) await Task.Delay(20, timeout.Token);
    }

    [TestMethod]
    public async Task FreshAmbientWeatherIsCapturedWithItsOwnPositionAndProvenance()
    {
        using var child = new Child();
        await using var host = child.Launch(Connected + "\n" + WeatherTelemetry + "\n", null);

        await Until(() => host.LatestWeather != null);

        var weather = host.LatestWeather!;
        Assert.AreEqual(host.ProcessInstance, weather.ProcessInstance);
        Assert.AreEqual(1ul, weather.Generation);
        Assert.AreEqual(1ul, weather.Sequence);
        Assert.AreEqual(30.001, weather.SampleLatitude, 0.000001);
        Assert.AreEqual(110.002, weather.SampleLongitude, 0.000001);
        Assert.AreEqual(0.1, weather.SampleAgeSecondsAtReceipt, 0.000001);
        Assert.AreEqual(0.9, weather.SampleElapsedSeconds, 0.000001);
        Assert.AreEqual(18.5, weather.AmbientWindVelocityKnots!.Value);
        Assert.AreEqual(275.0, weather.AmbientWindDirectionDegreesTrue!.Value);
        Assert.AreEqual(5000.0, weather.AmbientVisibilityMeters!.Value);
        Assert.AreEqual(16.0, weather.AmbientTemperatureCelsius!.Value);
        Assert.AreEqual(0.2, weather.AmbientPrecipitationRateMm!.Value);
        Assert.AreEqual(4, weather.AmbientPrecipitationStateMask!.Value);
        Assert.AreEqual(false, weather.BarometerStandard!.Value);
    }

    [TestMethod]
    public async Task InvalidWeatherFieldsRemainUnknownWithoutDiscardingOtherValidWeather()
    {
        using var child = new Child();
        var payload = WeatherTelemetry.Replace(
            "\"ambientWindDirectionDegTrue\":275",
            "\"ambientWindDirectionDegTrue\":361");
        await using var host = child.Launch(Connected + "\n" + payload + "\n", null);

        await Until(() => host.LatestWeather != null);

        Assert.IsNull(host.LatestWeather!.AmbientWindDirectionDegreesTrue);
        Assert.AreEqual(18.5, host.LatestWeather.AmbientWindVelocityKnots!.Value);
        Assert.IsNotNull(host.LatestTelemetry);
    }

    [TestMethod]
    public async Task StaleOrUnlocatedWeatherIsNotPublishedButTelemetryContinues()
    {
        using var child = new Child();
        var stale = WeatherTelemetry.Replace("\"weatherAgeSeconds\":0.1", "\"weatherAgeSeconds\":6.1");
        await using var host = child.Launch(Connected + "\n" + stale + "\n", null);

        await Until(() => host.LatestTelemetry != null);

        Assert.IsNull(host.LatestWeather);
        var unlocated = WeatherTelemetry.Replace("\"weatherSampleLat\":30.001", "\"weatherSampleLat\":91");
        child.Next(Connected + "\n" + unlocated.Replace("\"seq\":1", "\"seq\":2") + "\n");
        await Until(() => host.LatestTelemetry?.Sequence == 2);
        Assert.IsNull(host.LatestWeather);
    }

    [TestMethod]
    public async Task GenerationChangeWithoutNewWeatherInvalidatesPriorWeather()
    {
        using var child = new Child();
        var next = Telemetry.Replace("\"seq\":1", "\"seq\":2")
            .Replace("\"generation\":1", "\"generation\":2");
        await using var host = child.Launch(
            Connected + "\n" + WeatherTelemetry + "\n" + next + "\n",
            null);

        await Until(() => host.LatestTelemetry?.Generation == 2);

        Assert.IsNull(host.LatestWeather);
    }

    [TestMethod]
    public async Task RealPipes_ApprovedSceneAndRevocationNeverDisableTelemetry()
    {
        using var child = new Child();
        await using var host = child.Launch(child.Batch, child.Scene);
        await Until(() => host.CurrentFacilities(child.Scene) != null);
        Assert.AreEqual("ZBXX", File.ReadAllText(child.Marker + ".args"));
        Assert.AreEqual(host.ProcessInstance, host.CurrentFacilities(child.Scene)!.Evidence.ProcessInstance);
        Assert.AreEqual(10, host.CurrentFacilities(child.Scene)!.Rows.Count);
        Assert.AreEqual(1ul, host.LatestTelemetry!.Sequence);
        host.WithdrawScene();
        Assert.IsNull(host.CurrentFacilities(child.Scene));
        Assert.AreEqual(1ul, host.LatestTelemetry!.Sequence);
        child.Next(Telemetry.Replace("\"seq\":1", "\"seq\":9") + "\n" +
            string.Join("\n", child.Data.Batch()) + "\n");
        await Until(() => host.LatestTelemetry?.Sequence == 9);
        Assert.IsNull(host.CurrentFacilities(child.Scene));
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task MissingOrDifferentCurrentSceneCannotRestoreAnOldBatch(bool changed)
    {
        using var child = new Child();
        await using var host = child.Launch(child.Batch, child.Scene);
        await Until(() => host.CurrentFacilities(child.Scene) != null);
        Assert.IsNull(host.CurrentFacilities(changed ? child.Scene with { SceneryPackageId = "changed" } : null));
        Assert.IsNull(host.CurrentFacilities(child.Scene));
        Assert.IsNotNull(host.LatestTelemetry);
    }

    [TestMethod]
    public async Task WrongSceneUsesNoAirportArgument_EofClearsTelemetry()
    {
        using var child = new Child();
        await using var host = child.Launch(child.Batch, child.Scene with { SceneryPackageId = "expired" });
        await Until(() => host.LatestTelemetry != null);
        Assert.AreEqual("", File.ReadAllText(child.Marker + ".args"));
        Assert.IsNull(host.CurrentFacilities(child.Scene));
        File.WriteAllText(child.Marker + ".exit", "");
        await host.Completion.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.IsNull(host.LatestTelemetry);
        Assert.IsNull(host.CurrentFacilities(child.Scene));
    }

    [TestMethod]
    public async Task DamagedOrOversizedInputCannotBlockIndependentSamples()
    {
        using var child = new Child();
        await using var host = child.Launch(StreamStart + "{bad\n" + new string('X', 128 * 1024) +
            "\n" + Telemetry.Replace("\"seq\":1", "\"seq\":5") + "\n", child.Scene);
        await Until(() => host.LatestTelemetry?.Sequence == 5);
        Assert.IsNull(host.CurrentFacilities(child.Scene));
    }

    [TestMethod]
    public async Task TruncatedTrailerIsNotPublishedAndStopDoesNotWaitForNewline()
    {
        using var child = new Child();
        await using var host = child.Launch(child.Batch.TrimEnd('\n'), child.Scene);
        await Until(() => host.LatestTelemetry != null);
        Assert.IsNull(host.CurrentFacilities(child.Scene));
        await host.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(8));
        Assert.IsNull(host.CurrentFacilities(child.Scene));
        Assert.IsNull(host.LatestTelemetry);
    }

    [TestMethod]
    public async Task SilentChildCanBeCancelledAndRestartGetsANewInstance()
    {
        using var child = new Child();
        using var cancellation = new CancellationTokenSource();
        await using var first = child.Launch("", null, cancellation.Token);
        await Until(() => File.Exists(child.Marker + ".args"));
        cancellation.Cancel();
        await first.Completion.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.IsNull(first.LatestTelemetry);
        await using var second = child.Launch(child.Batch, child.Scene);
        await Until(() => second.CurrentFacilities(child.Scene) != null);
        Assert.AreNotEqual(first.ProcessInstance, second.ProcessInstance);
        Assert.IsNull(first.CurrentFacilities(child.Scene));
    }

    [TestMethod]
    public async Task LiveGenerationAdvanceInvalidatesFacilitiesWithoutReplacingTheProcess()
    {
        using var child = new Child();
        await using var host = child.Launch(child.Batch, child.Scene);
        await Until(() => host.CurrentFacilities(child.Scene) != null);
        child.Next(Telemetry.Replace("\"seq\":1", "\"seq\":3").Replace("\"generation\":1", "\"generation\":2") + "\n");
        await Until(() => host.LatestTelemetry?.Generation == 2);
        Assert.IsNull(host.CurrentFacilities(child.Scene));
        await host.DisposeAsync();
        Assert.IsNull(host.LatestTelemetry);
    }

    [TestMethod]
    public async Task MissingOpenAcknowledgementExpiresWithoutAReadOrExternalCancellation()
    {
        using var child = new Child();
        using var cancellation = new CancellationTokenSource();
        var host = child.Launch("", null, cancellation.Token);
        var watchdog = Task.Delay(TimeSpan.FromSeconds(27));
        var finished = await Task.WhenAny(host.Completion, watchdog);
        if (finished == watchdog)
        {
            cancellation.Cancel();
            await host.Completion.WaitAsync(TimeSpan.FromSeconds(8));
            Assert.Fail("Host did not stop on its own startup deadline.");
        }
        await Assert.ThrowsExceptionAsync<TimeoutException>(() => host.Completion);
        Assert.IsNull(host.LatestTelemetry);
        Assert.IsNull(host.CurrentFacilities(child.Scene));
    }

    [TestMethod]
    public void NeverStartsAnUntrustedRelativeCommand()
    {
        using var child = new Child();
        Assert.ThrowsException<ArgumentException>(() =>
            new LiveAirportBridgeHost("ChineseAiAtcBridge.exe", child.Data.Catalog, child.Data.Ledger, child.Scene));
    }

    private const string TrafficTarget1 = """{"type":"trafficTarget","source":"MSFS2024_SIMCONNECT","requestId":125,"generation":1,"baseTelemetrySequence":1,"entryNumber":1,"reportedCount":3,"objectId":42,"trafficToken":1,"receivedElapsedSeconds":1.1,"lat":30.1,"lon":110.1,"altitudeFt":12000,"groundSpeedKt":240,"verticalSpeedFpm":-500,"onGround":false,"headingDegTrue":180,"trackDegTrue":179.5,"aglFt":11900,"callsign":"CCA1234","airline":"Air China","flightNumber":"1234","title":"Airbus A320"}""";
    private const string TrafficTarget3 = """{"type":"trafficTarget","source":"MSFS2024_SIMCONNECT","requestId":125,"generation":1,"baseTelemetrySequence":1,"entryNumber":3,"reportedCount":3,"objectId":43,"trafficToken":2,"receivedElapsedSeconds":1.2,"lat":30.2,"lon":110.2,"altitudeFt":15000,"groundSpeedKt":260,"verticalSpeedFpm":300,"onGround":false,"headingDegTrue":190,"trackDegTrue":189.5,"aglFt":14900,"callsign":"CSN5678","airline":"China Southern","flightNumber":"5678","title":"Boeing 737"}""";
    private const string TrafficComplete = """{"type":"trafficSnapshot","source":"MSFS2024_SIMCONNECT","requestId":125,"generation":1,"baseTelemetrySequence":1,"radiusMeters":100000,"requestElapsedSeconds":1.0,"observedElapsedSeconds":1.3,"expectedCount":3,"receivedCount":3,"targetCount":2,"userAircraftCount":1,"invalidCount":0,"duplicateCount":0,"enumerationComplete":true,"complete":true,"truncated":false,"protocolError":false,"reason":"complete"}""";

    [TestMethod]
    public async Task CompleteTrafficEnumerationIsPublishedWithIdentityAndFreshness()
    {
        using var child = new Child();
        await using var host = child.Launch(
            Connected + "\n" + Telemetry + "\n" + TrafficTarget1 + "\n" + TrafficTarget3
            + "\n" + TrafficComplete + "\n", null);
        await Until(() => host.LatestTraffic != null);

        var traffic = host.LatestTraffic!;
        Assert.AreEqual(host.ProcessInstance, traffic.ProcessInstance);
        Assert.AreEqual(1ul, traffic.Generation);
        Assert.AreEqual(125u, traffic.RequestId);
        Assert.AreEqual(100000, traffic.RadiusMeters);
        Assert.AreEqual(3, traffic.ExpectedCount);
        Assert.AreEqual(3, traffic.ReceivedCount);
        Assert.IsTrue(traffic.EnumerationComplete);
        Assert.IsTrue(traffic.IsComplete);
        Assert.AreEqual(2, traffic.Targets.Count);
        Assert.AreEqual(1ul, traffic.Targets[0].TrafficToken);
        Assert.AreEqual(2ul, traffic.Targets[1].TrafficToken);
        Assert.AreEqual("CCA1234", traffic.Targets[0].Callsign);
        Assert.AreEqual("Air China", traffic.Targets[0].Airline);
        Assert.AreEqual(30.1, traffic.Targets[0].Latitude, 0.000001);
        Assert.AreEqual(179.5, traffic.Targets[0].TrackDegreesTrue, 0.000001);
        Assert.AreEqual(1.1, traffic.Targets[0].SampleElapsedSeconds, 0.000001);
        Assert.AreEqual(1.0, traffic.RequestElapsedSeconds, 0.000001);
        Assert.AreEqual(1.3, traffic.ObservedElapsedSeconds, 0.000001);
        Assert.AreEqual(0.2, traffic.Targets[0].SampleAgeSecondsAtReceipt, 0.000001);
    }

    [TestMethod]
    public async Task DuplicateTrafficTokenIsRejectedWithinABatch()
    {
        using var child = new Child();
        var duplicateToken = TrafficTarget3.Replace("\"trafficToken\":2", "\"trafficToken\":1");
        await using var host = child.Launch(
            Connected + "\n" + Telemetry + "\n" + TrafficTarget1 + "\n" + duplicateToken
            + "\n" + TrafficComplete + "\n", null);
        await Until(() => host.LatestTraffic != null);

        Assert.IsFalse(host.LatestTraffic!.IsComplete);
        Assert.AreEqual("host_transport_incomplete", host.LatestTraffic.Reason);
        Assert.AreEqual(1, host.LatestTraffic.Targets.Count);
        Assert.AreEqual(1ul, host.LatestTraffic.Targets[0].TrafficToken);
    }

    [TestMethod]
    public async Task IncompleteEnumerationRetainsDiagnosticsButCannotBeMarkedComplete()
    {
        using var child = new Child();
        const string incomplete = """{"type":"trafficSnapshot","source":"MSFS2024_SIMCONNECT","requestId":125,"generation":1,"baseTelemetrySequence":1,"radiusMeters":100000,"requestElapsedSeconds":1.0,"observedElapsedSeconds":1.3,"expectedCount":3,"receivedCount":1,"targetCount":1,"userAircraftCount":0,"invalidCount":0,"duplicateCount":0,"enumerationComplete":false,"complete":false,"truncated":false,"protocolError":false,"reason":"response_timeout"}""";
        await using var host = child.Launch(
            Connected + "\n" + Telemetry + "\n" + TrafficTarget1 + "\n" + incomplete + "\n", null);
        await Until(() => host.LatestTraffic != null);

        Assert.IsFalse(host.LatestTraffic!.EnumerationComplete);
        Assert.IsFalse(host.LatestTraffic.IsComplete);
        Assert.AreEqual("response_timeout", host.LatestTraffic.Reason);
        Assert.AreEqual(1, host.LatestTraffic.Targets.Count);
    }

    [TestMethod]
    public async Task MissingTargetLineMakesOtherwiseCompleteBridgeSummaryIncompleteAtHost()
    {
        using var child = new Child();
        var malformed = TrafficTarget1.Replace("\"lat\":30.1", "\"lat\":91");
        await using var host = child.Launch(
            Connected + "\n" + Telemetry + "\n" + malformed + "\n" + TrafficTarget3
            + "\n" + TrafficComplete + "\n", null);
        await Until(() => host.LatestTraffic != null);

        Assert.IsFalse(host.LatestTraffic!.IsComplete);
        Assert.AreEqual("host_transport_incomplete", host.LatestTraffic.Reason);
        Assert.AreEqual(1, host.LatestTraffic.Targets.Count);
    }

    [TestMethod]
    public async Task TrafficFromAnOlderGenerationCannotSurviveAFlightGenerationChange()
    {
        using var child = new Child();
        var nextTelemetry = Telemetry.Replace("\"seq\":1", "\"seq\":2")
            .Replace("\"generation\":1", "\"generation\":2");
        var oldSummary = TrafficComplete.Replace("\"requestId\":125", "\"requestId\":126");
        await using var host = child.Launch(
            Connected + "\n" + Telemetry + "\n" + TrafficTarget1 + "\n"
            + nextTelemetry + "\n" + oldSummary + "\n", null);
        await Until(() => host.LatestTelemetry?.Generation == 2);
        await Task.Delay(100);

        Assert.IsNull(host.LatestTraffic);
    }

    [TestMethod]
    public async Task NoResponseIsUnknownAndNotAnEmptyCompleteTrafficSet()
    {
        using var child = new Child();
        const string noResponse = """{"type":"trafficSnapshot","source":"MSFS2024_SIMCONNECT","requestId":125,"generation":1,"baseTelemetrySequence":1,"radiusMeters":100000,"requestElapsedSeconds":1.0,"observedElapsedSeconds":2.5,"expectedCount":null,"receivedCount":0,"targetCount":0,"userAircraftCount":0,"invalidCount":0,"duplicateCount":0,"enumerationComplete":false,"complete":false,"truncated":false,"protocolError":false,"reason":"no_response"}""";
        await using var host = child.Launch(
            Connected + "\n" + Telemetry + "\n" + noResponse + "\n", null);
        await Until(() => host.LatestTraffic != null);

        Assert.IsNull(host.LatestTraffic!.ExpectedCount);
        Assert.IsFalse(host.LatestTraffic.EnumerationComplete);
        Assert.IsFalse(host.LatestTraffic.IsComplete);
        Assert.AreEqual(0, host.LatestTraffic.Targets.Count);
    }



    [TestMethod]
    public async Task WeatherSampleAgeMustAgreeWithItsMonotonicElapsedTimestamp()
    {
        using var child = new Child();
        var inconsistent = WeatherTelemetry.Replace(
            "\"weatherAgeSeconds\":0.1",
            "\"weatherAgeSeconds\":1.5");
        await using var host = child.Launch(Connected + "\n" + inconsistent + "\n", null);

        await Until(() => host.LatestTelemetry != null);

        Assert.IsNull(host.LatestWeather);
        Assert.IsNotNull(host.LatestTelemetry);
    }



    [TestMethod]
    public async Task CoherentMetarCommBusPayloadIsParsedAndExposedAsObservationOnly()
    {
        using var child = new Child();
        var payload = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            messageType = "metarReport",
            requestId = "7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011",
            airportIdent = "ZBAA",
            rawReport = "METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013"
        });
        var line = JsonSerializer.Serialize(new
        {
            type = "coherentMetar",
            source = "MSFS2024_COHERENT_COMMBUS",
            payload
        });
        await using var host = child.Launch(StreamStart + line + "\n", null);

        await Until(() => host.LatestMetar != null);

        var metar = host.LatestMetar!;
        Assert.AreEqual(host.ProcessInstance, metar.ProcessInstance);
        Assert.AreEqual(Guid.Parse("7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011"), metar.RequestId);
        Assert.AreEqual("ZBAA", metar.AirportIdent);
        Assert.AreEqual("ZBAA", metar.Observation.StationId);
        Assert.AreEqual("METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013", metar.RawReport);
        Assert.IsTrue(metar.CurrentAgeSeconds < 6);
    }

    [TestMethod]
    public async Task CoherentMetarFromMismatchedStationIsNotPublished()
    {
        using var child = new Child();
        var payload = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            messageType = "metarReport",
            requestId = "7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011",
            airportIdent = "ZSPD",
            rawReport = "METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013"
        });
        var line = JsonSerializer.Serialize(new
        {
            type = "coherentMetar",
            source = "MSFS2024_COHERENT_COMMBUS",
            payload
        });
        await using var host = child.Launch(StreamStart + line + "\n", null);

        await Until(() => host.LatestTelemetry != null);
        Assert.IsNull(host.LatestMetar);
    }

    [TestMethod]
    public async Task CoherentMetarOuterEnvelopeRejectsUnknownProperties()
    {
        using var child = new Child();
        var payload = JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            messageType = "metarReport",
            requestId = "7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011",
            airportIdent = "ZBAA",
            rawReport = "METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013"
        });
        var line = JsonSerializer.Serialize(new
        {
            type = "coherentMetar",
            source = "MSFS2024_COHERENT_COMMBUS",
            payload,
            trusted = true
        });
        await using var host = child.Launch(StreamStart + line + "\n", null);

        await Until(() => host.LatestTelemetry != null);
        await Task.Delay(100);
        Assert.IsNull(host.LatestMetar);
    }

    [TestMethod]
    public async Task DuplicateCoherentMetarRequestIdCannotReplaceTheFirstObservation()
    {
        using var child = new Child();
        const string requestId = "7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011";
        const string firstReport = "METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013";
        const string replayedReport = "METAR ZBAA 171231Z 18020KT 3000 BKN010 18/16 Q1001";

        static string Envelope(string requestId, string rawReport)
        {
            var payload = JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                messageType = "metarReport",
                requestId,
                airportIdent = "ZBAA",
                rawReport
            });
            return JsonSerializer.Serialize(new
            {
                type = "coherentMetar",
                source = "MSFS2024_COHERENT_COMMBUS",
                payload
            });
        }

        await using var host = child.Launch(StreamStart + Envelope(requestId, firstReport) + "\n", null);
        await Until(() => host.LatestMetar != null);
        Assert.AreEqual(firstReport, host.LatestMetar!.RawReport);

        child.Next(Envelope(requestId, replayedReport) + "\n");
        await Task.Delay(150);

        Assert.AreEqual(firstReport, host.LatestMetar!.RawReport);
        Assert.AreEqual("ZBAA", host.LatestMetar.AirportIdent);
    }


    [TestMethod]
    public async Task CoherentMetarIsInvalidatedWhenTelemetryGenerationChanges()
    {
        using var child = new Child();
        const string payload = """{"schemaVersion":1,"messageType":"metarReport","requestId":"7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011","airportIdent":"ZBAA","rawReport":"METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013"}""";
        var line = JsonSerializer.Serialize(new
        {
            type = "coherentMetar",
            source = "MSFS2024_COHERENT_COMMBUS",
            payload
        });
        await using var host = child.Launch(StreamStart + line + "\n", null);

        await Until(() => host.LatestMetar != null);
        Assert.AreEqual(1UL, host.LatestTelemetry!.Generation);

        child.Next("""{"type":"telemetry","source":"MSFS2024_SIMCONNECT","seq":2,"generation":2,"lat":31,"lon":111}""" + "\n");
        await Until(() => host.LatestTelemetry?.Generation == 2);

        Assert.IsNull(host.LatestMetar);
    }

    [TestMethod]
    public async Task CoherentMetarIsInvalidatedWhenTelemetryBecomesStale()
    {
        using var child = new Child();
        const string payload = """{"schemaVersion":1,"messageType":"metarReport","requestId":"7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011","airportIdent":"ZBAA","rawReport":"METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013"}""";
        var line = JsonSerializer.Serialize(new
        {
            type = "coherentMetar",
            source = "MSFS2024_COHERENT_COMMBUS",
            payload
        });
        await using var host = child.Launch(StreamStart + line + "\n", null);

        await Until(() => host.LatestMetar != null);
        Assert.IsNotNull(host.LatestTelemetry);

        child.Next("""{"type":"connection","status":"telemetry_stale"}""" + "\n");
        await Until(() => host.LatestTelemetry is null);

        Assert.IsNull(host.LatestMetar);
    }


    private const string Stale = """{"type":"connection","status":"telemetry_stale"}""";

    private static string MetarLine(Guid requestId) => JsonSerializer.Serialize(new
    {
        type = "coherentMetar",
        source = "MSFS2024_COHERENT_COMMBUS",
        payload = JsonSerializer.Serialize(new
        {
            schemaVersion = 1, messageType = "metarReport", requestId, airportIdent = "ZBAA",
            rawReport = "METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013"
        })
    });

    private static string TrafficBatch(int baseSequence) =>
        string.Join("\n", TrafficTarget1, TrafficTarget3, TrafficComplete)
            .Replace("\"baseTelemetrySequence\":1", $"\"baseTelemetrySequence\":{baseSequence}");

    [TestMethod]
    public async Task StaleWindowCannotRepopulateObservationsBeforeSameGenerationRecovery()
    {
        using var child = new Child();
        var next = Telemetry.Replace("\"seq\":1", "\"seq\":2");
        // Sequenced telemetry after the late messages is a pipe drain barrier.
        await using var host = child.Launch(StreamStart + string.Join("\n",
            Stale, TrafficBatch(1), MetarLine(Guid.NewGuid()), next) + "\n", null);
        await Until(() => host.LatestTelemetry?.Sequence == 2);
        Assert.IsTrue(host.IsConnected);
        Assert.IsNull(host.LatestTraffic);
        Assert.IsNull(host.LatestMetar);
    }

    [TestMethod]
    public async Task ResumedTelemetryRejectsPreGapTrafficAndReplayedMetarButAcceptsNewObservations()
    {
        using var child = new Child();
        var replay = MetarLine(Guid.NewGuid());
        var resumed = Telemetry.Replace("\"seq\":1", "\"seq\":2");
        var barrier = Telemetry.Replace("\"seq\":1", "\"seq\":3");
        await using var host = child.Launch(StreamStart + string.Join("\n",
            Stale, replay, resumed, TrafficBatch(1), replay, barrier) + "\n", null);
        await Until(() => host.LatestTelemetry?.Sequence == 3);
        Assert.IsNull(host.LatestTraffic);
        Assert.IsNull(host.LatestMetar);

        var request = Guid.NewGuid();
        var newBatch = TrafficBatch(2).Replace("\"requestId\":125", "\"requestId\":126");
        child.Next(newBatch + "\n" + MetarLine(request) + "\n");
        await Until(() => host.LatestMetar?.RequestId == request);
        Assert.IsTrue(host.LatestTraffic?.IsComplete == true);
        Assert.AreEqual(2UL, host.LatestTraffic!.BaseTelemetrySequence);
    }

    [TestMethod]
    public async Task ReloadRejectsOldTrafficSequenceEvenIfBatchClaimsNewGeneration()
    {
        using var child = new Child();
        var resumed = Telemetry.Replace("\"seq\":1", "\"seq\":2");
        var barrier = Telemetry.Replace("\"seq\":1", "\"seq\":3");
        var reload = string.Join("\n", resumed, TrafficBatch(1), barrier)
            .Replace("\"generation\":1", "\"generation\":2");
        await using var host = child.Launch(StreamStart + reload + "\n", null);
        await Until(() => host.LatestTelemetry?.Sequence == 3);
        Assert.AreEqual(2UL, host.LatestTelemetry!.Generation);
        Assert.IsNull(host.LatestTraffic);
    }

    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task SilentTelemetryExpiryInvalidatesMetarWithoutBridgeStaleEvent(bool readDuringGap)
    {
        using var child = new Child();
        await using var host = child.Launch(StreamStart + MetarLine(Guid.NewGuid()) + "\n", null);
        await Until(() => host.LatestMetar != null);
        var original = host.LatestTelemetry!;
        await Until(() => original.CurrentAgeSeconds >= 6);
        Assert.IsTrue(host.IsConnected);
        if (readDuringGap)
        {
            Assert.IsNull(host.LatestMetar);
            Assert.IsNull(host.LatestTelemetry);
        }
        child.Next(Telemetry.Replace("\"seq\":1", "\"seq\":2") + "\n");
        // Wait for delivery without reading a potentially expired property first.
        await Until(() => !File.Exists(child.Marker + ".next"));
        await Until(() => host.LatestTelemetry?.Sequence == 2);
        Assert.IsNull(host.LatestMetar);
    }

    [TestMethod]
    public async Task DiagnosticSnapshotDoesNotMixObservationsAcrossPauseOrReload()
    {
        using var child = new Child();
        var request = Guid.NewGuid();
        await using var host = child.Launch(string.Join("\n",
            Connected, WeatherTelemetry, TrafficBatch(1), MetarLine(request)) + "\n", null);

        await Until(() => host.CaptureDiagnosticSnapshot().Metar?.RequestId == request);
        var before = host.CaptureDiagnosticSnapshot();
        Assert.AreEqual(host.ProcessInstance, before.ProcessInstance);
        Assert.IsTrue(before.IsConnected);
        Assert.AreEqual(1UL, before.Telemetry!.Generation);
        Assert.AreEqual(before.Telemetry.Sequence, before.Weather!.Sequence);
        Assert.AreEqual(before.Telemetry.Sequence, before.Traffic!.BaseTelemetrySequence);
        Assert.AreEqual(request, before.Metar!.RequestId);

        child.Next(Stale + "\n");
        await Until(() => host.CaptureDiagnosticSnapshot().Telemetry is null);
        var paused = host.CaptureDiagnosticSnapshot();
        Assert.IsTrue(paused.IsConnected);
        Assert.IsNull(paused.Weather);
        Assert.IsNull(paused.Traffic);
        Assert.IsNull(paused.Metar);

        var resumed = WeatherTelemetry.Replace("\"seq\":1", "\"seq\":2")
            .Replace("\"generation\":1", "\"generation\":2");
        child.Next(resumed + "\n");
        await Until(() => host.CaptureDiagnosticSnapshot().Telemetry?.Generation == 2);
        var after = host.CaptureDiagnosticSnapshot();
        Assert.AreEqual(2UL, after.Weather!.Generation);
        Assert.AreEqual(after.Telemetry!.Sequence, after.Weather.Sequence);
        Assert.IsNull(after.Traffic);
        Assert.IsNull(after.Metar);

        await host.DisposeAsync();
        var stopped = host.CaptureDiagnosticSnapshot();
        Assert.IsFalse(stopped.IsConnected);
        Assert.IsNull(stopped.Telemetry);
        Assert.IsNull(stopped.Weather);
        Assert.IsNull(stopped.Traffic);
        Assert.IsNull(stopped.Metar);
    }

    [TestMethod]
    public async Task TelemetryStaleIsDistinctFromSimConnectDisconnectAndProcessExit()
    {
        using var child = new Child();
        await using var host = child.Launch(StreamStart, null);

        await Until(() => host.LatestTelemetry != null);
        Assert.IsTrue(host.IsConnected);

        child.Next("""{"type":"connection","status":"telemetry_stale"}""" + "\n");
        await Until(() => host.LatestTelemetry is null);

        // A pause/loading gap can stale samples while SimConnect remains open.
        Assert.IsTrue(host.IsConnected);

        await host.DisposeAsync();
        Assert.IsFalse(host.IsConnected);
    }

    [TestMethod]
    public async Task RadioTuneUsesPrivateHostPipeAndReturnsBridgeReceipt()
    {
        using var child = new Child();
        await using var host = child.Launch(StreamStart, null);
        await Until(() => host.IsConnected && host.LatestTelemetry != null);

        var accepted = await host.TuneActiveFrequencyAsync(RadioUnit.COM1, 118000, 118025);
        Assert.IsTrue(accepted.Accepted);
        Assert.AreEqual("submitted_wait_for_readback", accepted.Reason);
        Assert.AreEqual(1UL, accepted.Id);
        Assert.AreEqual(1UL, accepted.Generation);

        var denied = await host.TuneActiveFrequencyAsync(RadioUnit.COM2, 118000, 136975);
        Assert.IsFalse(denied.Accepted);
        Assert.AreEqual("frequency_changed_or_unknown", denied.Reason);
        Assert.AreEqual(2UL, denied.Id);

        var written = File.ReadAllText(child.Marker + ".commands");
        Assert.AreEqual("TUNE 1 1 1 118000 118025\nTUNE 2 1 2 118000 136975\n", written);
    }

    [TestMethod]
    public async Task PushbackUsesPrivatePipeAndReturnsBridgeSubmissionReceipts()
    {
        using var child = new Child();
        await using var host = child.Launch(StreamStart, null);
        await Until(() => host.IsConnected && host.LatestTelemetry != null);

        var started = await host.RequestPushbackAsync(stop: false);
        Assert.IsTrue(started.Accepted);
        Assert.AreEqual("submitted", started.Reason);
        Assert.AreEqual(1UL, started.Id);
        Assert.AreEqual(1UL, started.Generation);

        var stopped = await host.RequestPushbackAsync(stop: true);
        Assert.IsTrue(stopped.Accepted);
        Assert.AreEqual("submitted", stopped.Reason);
        Assert.AreEqual(2UL, stopped.Id);

        var written = File.ReadAllText(child.Marker + ".commands");
        Assert.AreEqual("PUSHBACK 1 1 START\nPUSHBACK 2 1 STOP\n", written);
    }

    [TestMethod]
    public async Task V2SettlementReceivedBeforeQueryIsRetainedAndStaleGenerationCannotWrite()
    {
        using var child = new Child();
        await using var host = child.Launch(StreamStart, null);
        await Until(() => host.IsConnected && host.LatestTelemetry != null);

        var stale = await host.SendRadioCommandAsync(BridgeRadioCommandKind.Standby,
            RadioUnit.COM1, 118000, 118025, 118050, expectedGeneration: 2);
        Assert.IsFalse(stale.Accepted);
        Assert.AreEqual("wrong_generation", stale.Reason);
        Assert.IsFalse(File.Exists(child.Marker + ".commands"));

        var submitted = await host.SendRadioCommandAsync(BridgeRadioCommandKind.Standby,
            RadioUnit.COM1, 118000, 118025, 118050, expectedGeneration: 1);
        Assert.IsTrue(submitted.Accepted);
        var proof = await host.WaitForRadioSettlementAsync(submitted.Id);
        Assert.IsNotNull(proof);
        Assert.AreEqual(submitted.Id, proof.Id);
        Assert.AreEqual(1UL, proof.Generation);
        Assert.AreEqual(118050, proof.StandbyKhz);
        Assert.IsNull(await host.WaitForRadioSettlementAsync(submitted.Id));
        Assert.AreEqual("STANDBY 1 1 1 118000 118025 118050\n", File.ReadAllText(child.Marker + ".commands"));
    }

    [TestMethod]
    public async Task RadioTuneRejectsInvalidGridAndDisconnectedHostWithoutWriting()
    {
        using var child = new Child();
        await using var host = child.Launch(StreamStart, null);
        await Until(() => host.IsConnected && host.LatestTelemetry != null);

        Assert.AreEqual("unsupported_radio",
            (await host.TuneActiveFrequencyAsync(RadioUnit.COM3, 118000, 118025)).Reason);
        Assert.AreEqual("target_outside_supported_channels",
            (await host.TuneActiveFrequencyAsync(RadioUnit.COM1, 118000, 118010)).Reason);
        Assert.AreEqual("target_outside_supported_channels",
            (await host.TuneActiveFrequencyAsync(RadioUnit.COM1, 118000, 136980)).Reason);
        Assert.AreEqual("already_tuned",
            (await host.TuneActiveFrequencyAsync(RadioUnit.COM1, 118025, 118025)).Reason);
        Assert.IsFalse(File.Exists(child.Marker + ".commands"));

        using var idleChild = new Child();
        await using var idle = idleChild.Launch("", null);
        Assert.AreEqual("not_connected",
            (await idle.TuneActiveFrequencyAsync(RadioUnit.COM1, 118000, 118025)).Reason);
    }

    [TestMethod]
    public void LegacyBridgeFileNameIsRejected()
    {
        using var child = new Child();
        var legacyDirectory = Path.GetDirectoryName(child.PathToBridge)!;
        var legacyPath = Path.Combine(legacyDirectory, "YunjiSimConnect.exe");

        var error = Assert.ThrowsException<ArgumentException>(
            () => new LiveAirportBridgeHost(legacyPath, child.Data.Catalog, child.Data.Ledger, null));
        Assert.IsTrue(error.Message.Contains("ChineseAiAtcBridge.exe", StringComparison.Ordinal));
    }
}
