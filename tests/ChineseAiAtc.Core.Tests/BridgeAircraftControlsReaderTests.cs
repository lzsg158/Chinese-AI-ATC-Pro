using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class BridgeAircraftControlsReaderTests
{
    private const string Valid = """
        {"type":"telemetry","source":"MSFS2024_SIMCONNECT","generation":1,"seq":2,"flightSequence":3,
        "paused":false,"aircraft":"Synthetic Test Aircraft",
        "apAvailable":true,"apMaster":false,"apAgeSeconds":0,
        "flapsAvailable":true,"flapsHandleIndex":3,"flapsAgeSeconds":0,
        "gearRetractable":true,"gearHandleFraction":0.5,"gearAgeSeconds":0,
        "iasAvailable":true,"iasKt":140,"iasAgeSeconds":0}
        """;
    private static BridgeTelemetryObservation Sample(string json = Valid)
        => new(Guid.NewGuid(), 1, 2, json);

    [TestMethod]
    public void ReadsIndependentGenericControlStateWithoutControlClaim()
    {
        var observed = BridgeAircraftControlsReader.Read(Sample());
        Assert.AreEqual(true, observed.AutopilotAvailable);
        Assert.AreEqual(false, observed.AutopilotMaster);
        Assert.AreEqual(3, observed.FlapsHandleIndex);
        Assert.AreEqual(0.5, observed.GearHandleFraction!.Value);
        Assert.AreEqual(140d, observed.IndicatedAirspeedKnots!.Value);
    }

    [TestMethod]
    public void InvalidOrStaleCapabilityDoesNotHideOtherCapabilities()
    {
        var observed = BridgeAircraftControlsReader.Read(Sample(Valid
            .Replace("\"flapsHandleIndex\":3", "\"flapsHandleIndex\":3.5")
            .Replace("\"gearAgeSeconds\":0", "\"gearAgeSeconds\":3")));
        Assert.IsNull(observed.FlapsAvailable);
        Assert.IsNull(observed.FlapsHandleIndex);
        Assert.IsNull(observed.GearRetractable);
        Assert.IsNull(observed.GearHandleFraction);
        Assert.AreEqual(false, observed.AutopilotMaster);
        Assert.AreEqual(140d, observed.IndicatedAirspeedKnots!.Value);
    }

    [TestMethod]
    public void NoValuesForUnavailableOrUncorrelatedSnapshot()
    {
        var unavailable = BridgeAircraftControlsReader.Read(Sample(Valid.Replace("\"apAvailable\":true", "\"apAvailable\":false")));
        Assert.AreEqual(false, unavailable.AutopilotAvailable);
        Assert.IsNull(unavailable.AutopilotMaster);
        foreach (var input in new[] { Sample(Valid.Replace("\"generation\":1", "\"generation\":2")),
            Sample(Valid.Replace("\"paused\":false", "\"paused\":true")),
            Sample(Valid.Replace("\"flightSequence\":3", "\"flightSequence\":0")),
            Sample(Valid.Replace("\"apAgeSeconds\":0", "\"apAgeSeconds\":0,\"apAgeSeconds\":0")),
            Sample() with { ReceivedAtTimestamp = System.Diagnostics.Stopwatch.GetTimestamp()
                - 3 * System.Diagnostics.Stopwatch.Frequency } })
            Assert.AreEqual(new BridgeAircraftControlObservation(), BridgeAircraftControlsReader.Read(input));
    }
}
