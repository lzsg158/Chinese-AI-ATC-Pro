using System.Text.Json;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class CoherentMetarMessageParserTests
{
    private const string RequestId = "7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011";
    private const string RawReport = "METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013";

    private static string Payload(string airportIdent = "ZBAA", string? rawReport = null) =>
        JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            messageType = "metarReport",
            requestId = RequestId,
            airportIdent,
            rawReport = rawReport ?? RawReport
        });

    [TestMethod]
    public void ParsesVersionedPayloadAndChecksStationIdentity()
    {
        Assert.IsTrue(CoherentMetarMessageParser.TryParse(Payload(), out var result, out var reason), reason);
        Assert.IsNotNull(result);
        Assert.AreEqual(Guid.Parse(RequestId), result.RequestId);
        Assert.AreEqual("ZBAA", result.AirportIdent);
        Assert.AreEqual(RawReport, result.RawReport);
        Assert.AreEqual("ZBAA", result.Observation.StationId);
    }

    [TestMethod]
    public void RejectsAirportAndMetarStationMismatch()
    {
        Assert.IsFalse(CoherentMetarMessageParser.TryParse(Payload("ZSPD"), out var result, out var reason));
        Assert.IsNull(result);
        Assert.AreEqual("station_airport_mismatch", reason);
    }

    [TestMethod]
    public void RejectsDuplicateAndUnknownProperties()
    {
        const string duplicate = "{\"schemaVersion\":1,\"schemaVersion\":1,\"messageType\":\"metarReport\",\"requestId\":\"7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011\",\"airportIdent\":\"ZBAA\",\"rawReport\":\"METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013\"}";
        const string unknown = "{\"schemaVersion\":1,\"messageType\":\"metarReport\",\"requestId\":\"7e1e5e48-9e72-4b4e-a2e4-4d50e8e4f011\",\"airportIdent\":\"ZBAA\",\"rawReport\":\"METAR ZBAA 171230Z 09005KT 9999 FEW030 20/12 Q1013\",\"trusted\":true}";

        Assert.IsFalse(CoherentMetarMessageParser.TryParse(duplicate, out _, out var duplicateReason));
        Assert.AreEqual("duplicate_property", duplicateReason);
        Assert.IsFalse(CoherentMetarMessageParser.TryParse(unknown, out _, out var unknownReason));
        Assert.AreEqual("unknown_property", unknownReason);
    }

    [TestMethod]
    public void RejectsInvalidVersionRequestAirportAndRawReport()
    {
        var wrongVersion = Payload().Replace("\"schemaVersion\":1", "\"schemaVersion\":2");
        var wrongRequest = Payload().Replace(RequestId, "not-a-guid");
        var lowercaseAirport = Payload().Replace("\"ZBAA\"", "\"zbaa\"");
        var nonAsciiReport = Payload(rawReport: RawReport + "天气");

        Assert.IsFalse(CoherentMetarMessageParser.TryParse(wrongVersion, out _, out _));
        Assert.IsFalse(CoherentMetarMessageParser.TryParse(wrongRequest, out _, out _));
        Assert.IsFalse(CoherentMetarMessageParser.TryParse(lowercaseAirport, out _, out _));
        Assert.IsFalse(CoherentMetarMessageParser.TryParse(nonAsciiReport, out _, out _));
    }

    [TestMethod]
    public void RejectsMalformedJsonAndOversizedPayload()
    {
        Assert.IsFalse(CoherentMetarMessageParser.TryParse("{bad", out _, out _));
        Assert.IsFalse(CoherentMetarMessageParser.TryParse(new string('x', 2048), out _, out _));
    }
}
