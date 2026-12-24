using System.Net;
using System.Net.Http;
using System.Xml.Linq;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class SimBriefLatestPlanProviderTests
{
    private const string Ofp = "<OFP><fetch><status>Success</status></fetch><params><airac>2413</airac></params><general><route>WXI A1 AND/N0450F350</route><initial_altitude>35000</initial_altitude></general><atc><callsign>CCA123</callsign></atc><aircraft><icaocode>B738</icaocode></aircraft><origin><icao_code>ZBAA</icao_code></origin><destination><icao_code>ZSSS</icao_code></destination></OFP>";
    private sealed class FixtureHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            Assert.AreEqual("www.simbrief.com", request.RequestUri!.Host);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Ofp) });
        }
    }

    private static SimBriefAuthorization Authorization(string username = "fixture") => new()
    {
        State = SimBriefAuthorizationState.Authorized,
        CredentialReferenceId = SimBriefAuthorizationReference.TryBuild(username),
        ExpiresAtUtc = DateTimeOffset.UtcNow.AddHours(1)
    };

    [TestMethod]
    public async Task ConsentGrantAndExpiryGateBeforeAnyNetworkRequest()
    {
        using var handler = new FixtureHandler();
        using var client = new HttpClient(handler);
        var provider = new SimBriefLatestPlanProvider(client);

        var noConsent = await provider.FetchAsync("fixture", false, Authorization());
        var noGrant = await provider.FetchAsync("fixture", true, null);
        var expired = await provider.FetchAsync("fixture", true,
            Authorization() with { ExpiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(-1) });
        var revoked = await provider.FetchAsync("fixture", true,
            Authorization() with { State = SimBriefAuthorizationState.Revoked });
        var missingReference = await provider.FetchAsync("fixture", true,
            Authorization() with { CredentialReferenceId = " " });
        var otherAccountGrant = await provider.FetchAsync("fixture", true, Authorization("other-pilot"));

        Assert.IsFalse(noConsent.IsAccepted);
        Assert.IsFalse(noGrant.IsAccepted);
        Assert.IsFalse(expired.IsAccepted);
        Assert.IsFalse(revoked.IsAccepted);
        Assert.IsFalse(missingReference.IsAccepted);
        Assert.IsFalse(otherAccountGrant.IsAccepted);
        Assert.AreEqual("SIMBRIEF_AUTHORIZATION_ACCOUNT_MISMATCH",
            otherAccountGrant.Issues[0].Code);
        Assert.AreEqual(0, handler.Calls);
    }

    [TestMethod]
    public async Task AuthorizedTransportFixtureNeverClaimsLiveNetwork()
    {
        using var handler = new FixtureHandler();
        using var client = new HttpClient(handler);
        var provider = new SimBriefLatestPlanProvider(client);
        var result = await provider.FetchAsync("fixture", true, Authorization());
        Assert.IsTrue(result.IsAccepted);
        Assert.AreEqual(1, handler.Calls);
        Assert.IsFalse(result.ActuallyFetchedFromSimBrief);
        Assert.AreEqual("AND/N0450F350", result.RouteTokens[2]);
    }

    [TestMethod]
    public void OfflineXmlNeverClaimsFetchAndBadCycleNotTrusted()
    {
        var r = SimBriefLatestPlanProvider.ParseDocument(XDocument.Parse(Ofp.Replace("2413","ABCD")));
        Assert.IsTrue(r.IsAccepted);
        Assert.IsFalse(r.ActuallyFetchedFromSimBrief);
        Assert.IsNull(r.AiracCycle);
        Assert.IsFalse(SimBriefLatestPlanProvider.ParseDocument(XDocument.Parse("<error/>")).IsAccepted);
    }

    [TestMethod]
    public void OfflineXmlWithExplicitRevokedAuthorizationRejects()
    {
        var result = SimBriefLatestPlanProvider.ParseDocument(XDocument.Parse(Ofp),
            Authorization() with { State = SimBriefAuthorizationState.Revoked });
        Assert.IsFalse(result.IsAccepted);
        Assert.IsFalse(result.ActuallyFetchedFromSimBrief);
    }
}
