using System.Diagnostics;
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
        public string PathToBridge => Path.Combine(directory, "YunjiSimConnect.exe");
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
            new LiveAirportBridgeHost("YunjiSimConnect.exe", child.Data.Catalog, child.Data.Ledger, child.Scene));
    }
}
