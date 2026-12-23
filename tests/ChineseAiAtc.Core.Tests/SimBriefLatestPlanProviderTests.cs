using System.Net;
using System.Net.Http;
using System.Xml.Linq;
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

    [TestMethod]
    public async Task ConsentGateAndTransportFixture()
    {
        using var handler = new FixtureHandler();
        using var client = new HttpClient(handler);
        var provider = new SimBriefLatestPlanProvider(client);
        Assert.IsFalse((await provider.FetchAsync("fixture", false)).IsAccepted);
        Assert.AreEqual(0, handler.Calls);
        var result = await provider.FetchAsync("fixture", true);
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
}
