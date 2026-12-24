using System.Diagnostics;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class BridgeAircraftIdentityReaderTests
{
    [TestMethod]
    public void ReadsTitleFromCurrentTelemetryWithoutClassifyingAddon()
    {
        var result = BridgeAircraftIdentityReader.FromJson("{\"aircraft\":\"  Asobo A320neo  \"}");
        Assert.IsTrue(result.IsAvailable);
        Assert.AreEqual("Asobo A320neo", result.Title);
        StringAssert.Contains(result.Message, "仍需独立确认");
    }

    [TestMethod]
    public void MissingOrMalformedTitleIsNotGuessed()
    {
        foreach (var json in new string?[] { null, "", "{}", "{\"aircraft\":null}",
                     "{\"aircraft\":123}", "not json", "[1,2]" })
        {
            var result = BridgeAircraftIdentityReader.FromJson(json);
            Assert.IsFalse(result.IsAvailable);
            Assert.IsNull(result.Title);
        }
    }

    [TestMethod]
    public void IllegalOrOversizedTitleIsRejected()
    {
        Assert.IsFalse(BridgeAircraftIdentityReader.FromJson("{\"aircraft\":\"Bad\\nTitle\"}").IsAvailable);
        var tooLong = "{\"aircraft\":\"" + new string('A', BridgeAircraftIdentityReader.MaxTitleLength + 1) + "\"}";
        Assert.IsFalse(BridgeAircraftIdentityReader.FromJson(tooLong).IsAvailable);
        Assert.IsFalse(BridgeAircraftIdentityReader.FromJson("{\"aircraft\":\"   \"}").IsAvailable);
    }

    [TestMethod]
    public void StaleOrFutureTelemetryIsRejected()
    {
        var json = "{\"aircraft\":\"Asobo A320neo\"}";
        var stale = new BridgeTelemetryObservation(Guid.Empty, 1, 1, json)
        {
            ReceivedAtTimestamp = Stopwatch.GetTimestamp()
                - (long)(Stopwatch.Frequency * (BridgeAircraftIdentityReader.MaximumTelemetryAgeSeconds + 1))
        };
        Assert.IsFalse(BridgeAircraftIdentityReader.Read(stale).IsAvailable);
        var future = new BridgeTelemetryObservation(Guid.Empty, 1, 1, json)
        {
            ReceivedAtTimestamp = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * 10)
        };
        Assert.IsFalse(BridgeAircraftIdentityReader.Read(future).IsAvailable);
        Assert.IsFalse(BridgeAircraftIdentityReader.Read(null).IsAvailable);
    }

    [TestMethod]
    public void CurrentTelemetryIsRead()
    {
        var process = Guid.NewGuid();
        var current = new BridgeTelemetryObservation(process, 7, 1,
            "{\"type\":\"telemetry\",\"aircraft\":\"Fenix A320\"}");
        var result = BridgeAircraftIdentityReader.Read(current);
        Assert.IsTrue(result.IsAvailable);
        Assert.AreEqual("Fenix A320", result.Title);
        Assert.AreEqual(process, result.ProcessInstance);
        Assert.AreEqual(7UL, result.Generation);
    }

    [TestMethod]
    public void SameTitleFromANewBridgeGenerationHasANewSourceKey()
    {
        var process = Guid.NewGuid();
        var first = BridgeAircraftIdentityReader.Read(new BridgeTelemetryObservation(
            process, 1, 1, "{\"aircraft\":\"Asobo A320neo\"}"));
        var second = BridgeAircraftIdentityReader.Read(new BridgeTelemetryObservation(
            process, 2, 1, "{\"aircraft\":\"Asobo A320neo\"}"));
        Assert.IsTrue(first.IsAvailable);
        Assert.IsTrue(second.IsAvailable);
        Assert.AreNotEqual(first.SourceKey, second.SourceKey);
    }
}
