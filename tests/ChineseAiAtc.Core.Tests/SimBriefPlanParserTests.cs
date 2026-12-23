using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class SimBriefPlanParserTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 6, 0, 0, TimeSpan.Zero);
    private readonly SimBriefPlanParser _parser = new();

    private static SimBriefAuthorization Auth() => new()
    {
        State = SimBriefAuthorizationState.Authorized,
        CredentialReferenceId = "cred-ref-1",
        ExpiresAtUtc = Now.AddHours(1)
    };

    private static SimBriefPlanPayload Payload() => new()
    {
        Source = SimBriefPlanSource.SyntheticFixture,
        Callsign = "CCA1234", AircraftType = "B738",
        OriginIcao = "ZBAA", DestinationIcao = "ZSSS", AlternateIcao = "ZSNJ",
        CruiseAltitudeFeet = 35000,
        RouteTokens = ["ZBAA", "WXI", "ZSSS"],
        Sid = "BOTP1A", Star = "AND1A", AiracCycle = "2413"
    };

    [TestMethod]
    public void SyntheticFixtureParsesNotFetched()
    {
        var r = _parser.Parse(Auth(), Payload(), Now);
        Assert.AreEqual(SimBriefPlanStatus.Parsed, r.Status);
        Assert.IsFalse(r.ActuallyFetchedFromSimBrief);
        StringAssert.Contains(r.Message, "合成样本");
    }

    [TestMethod]
    public void UnauthorizedExpiredAndMissingReferenceReject()
    {
        Assert.AreEqual(SimBriefPlanStatus.Rejected,
            _parser.Parse(new SimBriefAuthorization(), Payload(), Now).Status);
        Assert.AreEqual(SimBriefPlanStatus.Rejected, _parser.Parse(
            Auth() with { ExpiresAtUtc = Now.AddMinutes(-1) }, Payload(), Now).Status);
        Assert.AreEqual(SimBriefPlanStatus.Rejected, _parser.Parse(
            Auth() with { CredentialReferenceId = " " }, Payload(), Now).Status);
        Assert.AreEqual(SimBriefPlanStatus.Rejected,
            _parser.Parse(null, Payload(), Now).Status);
    }

    [TestMethod]
    public void MissingOptionalAnnotatedMissingRequiredRejected()
    {
        var warn = _parser.Parse(Auth(),
            Payload() with { AlternateIcao = null, Sid = null }, Now);
        Assert.AreEqual(SimBriefPlanStatus.ParsedWithWarnings, warn.Status);
        Assert.IsNull(warn.AlternateIcao);
        Assert.AreEqual(SimBriefPlanStatus.Rejected, _parser.Parse(Auth(),
            Payload() with { DestinationIcao = "ZBAA" }, Now).Status);
        Assert.AreEqual(SimBriefPlanStatus.Rejected, _parser.Parse(Auth(),
            Payload() with { CruiseAltitudeFeet = double.NaN }, Now).Status);
        Assert.AreEqual(SimBriefPlanStatus.Rejected, _parser.Parse(Auth(),
            Payload() with { RouteTokens = ["WXI", null] }, Now).Status);
        Assert.AreEqual(SimBriefPlanStatus.Rejected, _parser.Parse(Auth(),
            Payload() with { Source = SimBriefPlanSource.Unknown }, Now).Status);
    }
}
