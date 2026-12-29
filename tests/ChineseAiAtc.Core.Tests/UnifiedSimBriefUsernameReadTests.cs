using System.Net;
using System.Net.Http;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class UnifiedSimBriefUsernameReadTests
{
    private const string Ofp = "<OFP><fetch><status>Success</status></fetch><general><route>WXI DCT AND</route><initial_altitude>35000</initial_altitude></general><atc><callsign>CCA1234</callsign></atc><aircraft><icaocode>B738</icaocode></aircraft><origin><icao_code>ZBAA</icao_code></origin><destination><icao_code>ZSSS</icao_code></destination></OFP>";
    private sealed class Handler(Func<HttpResponseMessage> response) : HttpMessageHandler
    {
        public int Count { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Count++;
            Assert.AreEqual("www.simbrief.com", request.RequestUri!.Host);
            Assert.IsTrue(request.RequestUri.Query.StartsWith("?username=", StringComparison.Ordinal));
            Assert.IsNull(request.Headers.Authorization);
            return Task.FromResult(response());
        }
    }

    [TestMethod]
    public async Task UsernameOnlyConsentRequiredAndNoStandingAuthorization()
    {
        using var handler = new Handler(() => new(HttpStatusCode.OK) { Content = new StringContent(Ofp) });
        using var client = new HttpClient(handler);
        var provider = new SimBriefLatestPlanProvider(client);
        Assert.IsFalse((await provider.FetchLatestAsync("fixture", false)).IsAccepted);
        Assert.IsFalse((await provider.FetchLatestAsync(" ", true)).IsAccepted);
        Assert.IsFalse((await provider.FetchLatestAsync(new string('x', 129), true)).IsAccepted);
        Assert.IsFalse((await provider.FetchLatestAsync("a\nb", true)).IsAccepted);
        Assert.AreEqual(0, handler.Count);
        var plan = await provider.FetchLatestAsync("fixture", true);
        Assert.IsTrue(plan.IsAccepted, plan.Message);
        Assert.AreEqual(1, handler.Count);
        Assert.AreEqual(SimBriefPlanSource.SyntheticFixture, plan.Source);
        Assert.IsFalse(plan.ActuallyFetchedFromSimBrief);
        Assert.IsFalse(plan.RouteAnalysis!.NavigationValidated);
    }

    [TestMethod]
    [DataRow("invalidXml")]
    [DataRow("missingCallsign")]
    [DataRow("malformedCallsign")]
    [DataRow("missingOrigin")]
    [DataRow("missingRoute")]
    [DataRow("badRoute")]
    [DataRow("duplicate")]
    [DataRow("aircraftAliasConflict")]
    [DataRow("navlogWhitespace")]
    [DataRow("navlogInvalid")]
    [DataRow("http")]
    [DataRow("timeout")]
    [DataRow("network")]
    public async Task FailedReadReturnsRejectedWithoutInventingPlan(string mode)
    {
        using var handler = new Handler(() =>
        {
            if (mode == "timeout") throw new TaskCanceledException();
            if (mode == "network") throw new HttpRequestException();
            var xml = mode switch
            {
                "invalidXml" => "<OFP>",
                "missingCallsign" => Ofp.Replace("CCA1234", ""),
                "malformedCallsign" => Ofp.Replace("CCA1234", "---"),
                "missingOrigin" => Ofp.Replace("ZBAA", ""),
                "missingRoute" => Ofp.Replace("WXI DCT AND", ""),
                "badRoute" => Ofp.Replace("WXI DCT AND", "WXI A1 DCT AND"),
                "duplicate" => Ofp.Replace("</atc>", "<callsign>CCA9999</callsign></atc>"),
                "aircraftAliasConflict" => Ofp.Replace("</aircraft>", "<icao_code>A320</icao_code></aircraft>"),
                "navlogWhitespace" => Ofp.Replace("</OFP>", "<navlog><fix><ident>BAD FIX</ident><pos_lat>1</pos_lat><pos_long>2</pos_long></fix></navlog></OFP>"),
                "navlogInvalid" => Ofp.Replace("</OFP>", "<navlog><fix><ident>WXI</ident></fix></navlog></OFP>"),
                _ => Ofp
            };
            return new(mode == "http" ? HttpStatusCode.NotFound : HttpStatusCode.OK) { Content = new StringContent(xml) };
        });
        using var client = new HttpClient(handler);
        var result = await new SimBriefLatestPlanProvider(client).FetchLatestAsync("fixture", true);
        Assert.IsFalse(result.IsAccepted, result.Message);
        Assert.IsFalse(result.ActuallyFetchedFromSimBrief);
        Assert.IsTrue(result.Issues.Count > 0);
        var expected = mode switch
        {
            "invalidXml" => "SIMBRIEF_XML_INVALID",
            "network" => "SIMBRIEF_NETWORK_FAILED",
            "timeout" => "SIMBRIEF_TIMEOUT",
            "http" => "SIMBRIEF_HTTP_ERROR",
            "duplicate" or "aircraftAliasConflict" => "SIMBRIEF_OFP_DUPLICATE",
            "malformedCallsign" => "CALLSIGN_INVALID",
            "navlogInvalid" or "navlogWhitespace" => "UNIFIED_NAVLOG_INVALID",
            _ => null
        };
        if (expected is not null) Assert.IsTrue(result.Issues.Any(i => i.Code == expected), result.Message);
    }
}
