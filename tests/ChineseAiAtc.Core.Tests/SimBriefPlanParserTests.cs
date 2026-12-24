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
        Assert.AreEqual(SimBriefPlanSource.SyntheticFixture, r.Source);
        Assert.IsFalse(r.AiInvolved);
        Assert.AreEqual("合成测试样本", r.SourceDisclosure);
        Assert.AreEqual("AI 未参与计划生成、修改或替换", r.AiInvolvementDisclosure);
        StringAssert.Contains(r.Message, "合成样本");
    }

    [TestMethod]
    public void SourceDisclosureSeparatesOfflineAndNetworkFetch()
    {
        var offline = _parser.Parse(Auth(), Payload() with { Source = SimBriefPlanSource.OperatorProvided }, Now);
        Assert.AreEqual("操作员提供的离线 OFP 文件", offline.SourceDisclosure);
        Assert.AreEqual("未知来源", (offline with { Source = SimBriefPlanSource.Unknown }).SourceDisclosure);
        var network = offline with { ActuallyFetchedFromSimBrief = true, AiInvolved = false };
        Assert.AreEqual("SimBrief 官方网络读取", network.SourceDisclosure);
        Assert.AreEqual("AI 参与了计划内容", (network with { AiInvolved = true }).AiInvolvementDisclosure);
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

    [TestMethod]
    public void RouteSyntaxStructuresWaypointsAirwaysRestrictionsAndProcedures()
    {
        var payload = Payload() with
        {
            RouteTokens = ["ZBAA", "N0450F350", "DCT", "WXI", "A461", "SHA", "N0450F350", "PVG"],
            Sid = "BOTP1A", Star = "SHA1A"
        };
        var result = _parser.Parse(Auth(), payload, Now);
        Assert.AreEqual(SimBriefPlanStatus.Parsed, result.Status);
        var route = result.RouteAnalysis;
        Assert.IsNotNull(route);
        Assert.IsTrue(route!.IsSyntaxValid);
        Assert.IsFalse(route.NavigationValidated);
        Assert.AreEqual(8, route.Elements.Count);
        Assert.AreEqual(3, route.Legs.Count);
        Assert.IsTrue(route.Legs[0].IsDirect);
        Assert.IsNull(route.Legs[0].Airway);
        var firstRestriction = route.Legs[0].Restriction!;
        Assert.AreEqual(450, firstRestriction.SpeedKnots);
        Assert.AreEqual(350, firstRestriction.FlightLevel);
        Assert.AreEqual("A461", route.Legs[1].Airway);
        Assert.IsFalse(route.Legs[1].IsDirect);
        var lastRestriction = route.Legs[2].Restriction!;
        Assert.AreEqual(450, lastRestriction.SpeedKnots);
        Assert.AreEqual(350, lastRestriction.FlightLevel);
        Assert.IsTrue(route.Sid.IsProvided);
        Assert.IsTrue(route.Sid.IsSyntaxValid);
        Assert.AreEqual("BOTP1A", route.Sid.Name);
        Assert.IsTrue(route.Star.IsSyntaxValid);
        Assert.AreEqual("SHA1A", route.Star.Name);
    }

    [TestMethod]
    public void RouteProcedureBoundaryDoesNotFabricateDirectLeg()
    {
        var parser = new SimBriefRouteParser();
        var route = parser.Parse(["WXI", "BOTP1A", "SHA"], "BOTP1A", "SHA1A");
        Assert.IsTrue(route.IsSyntaxValid);
        Assert.IsFalse(route.NavigationValidated);
        Assert.AreEqual(0, route.Legs.Count);
        Assert.AreEqual(2, route.Elements.Count(e => e.Point is not null));
    }

    [TestMethod]
    public void RouteRestrictionWithoutLegIsReportedAndNotGuessed()
    {
        var parser = new SimBriefRouteParser();
        var route = parser.Parse(["N0450F350", "WXI", "SHA"]);
        Assert.IsFalse(route.IsSyntaxValid);
        Assert.AreEqual(1, route.Legs.Count);
        Assert.IsNull(route.Legs[0].Restriction);
        Assert.IsTrue(route.Issues.Any(i => i.Code == "ROUTE_RESTRICTION_NO_LEG"));
    }

    [TestMethod]
    public void RouteCoordinatesAndMachRestrictionParseWithoutNavigationValidation()
    {
        var parser = new SimBriefRouteParser();
        var route = parser.Parse(["0425N07530W", "M082F370", "N3930E11600", "59N140W", "PVG"], "BOTP1A", "SHA1A");
        Assert.IsTrue(route.IsSyntaxValid);
        Assert.IsFalse(route.NavigationValidated);
        Assert.AreEqual(3, route.Legs.Count);
        var firstPoint = route.Elements[0].Point!;
        Assert.AreEqual(SimBriefRoutePointKind.Coordinate, firstPoint.Kind);
        Assert.AreEqual(4 + 25 / 60d, firstPoint.LatitudeDegrees!.Value, 0.0001);
        Assert.AreEqual(-(75 + 30 / 60d), firstPoint.LongitudeDegrees!.Value, 0.0001);
        var firstRestriction = route.Legs[0].Restriction!;
        Assert.AreEqual(82, firstRestriction.MachHundredths);
        Assert.AreEqual(370, firstRestriction.FlightLevel);
        var secondPoint = route.Elements[2].Point!;
        Assert.AreEqual(39.5, secondPoint.LatitudeDegrees!.Value, 0.0001);
        Assert.AreEqual(116d, secondPoint.LongitudeDegrees!.Value, 0.0001);
        Assert.AreEqual(59d, route.Legs[2].From.LatitudeDegrees!.Value, 0.0001);
        Assert.AreEqual(-140d, route.Legs[2].From.LongitudeDegrees!.Value, 0.0001);
        Assert.AreEqual("PVG", route.Legs[2].To.Identifier);
    }

    [TestMethod]
    public void RouteUnrecognizedTokenIsReportedAndNotDroppedOrGuessed()
    {
        var parser = new SimBriefRouteParser();
        var route = parser.Parse(["59N140W", "AMBER", "BANGR9", "UNKNOWN", "PVG"]);
        Assert.IsFalse(route.IsSyntaxValid);
        Assert.AreEqual(5, route.Elements.Count);
        Assert.AreEqual(SimBriefRouteElementKind.Unknown, route.Elements[3].Kind);
        Assert.IsFalse(route.Elements[3].IsRecognized);
        Assert.AreEqual("UNKNOWN", route.Elements[3].RawToken);
        Assert.IsFalse(route.NavigationValidated);
        Assert.IsTrue(route.Issues.Any(i => i.Code == "ROUTE_TOKEN_UNRECOGNIZED"));
        Assert.AreEqual(1, route.Legs.Count);
        Assert.AreEqual("59N140W", route.Legs[0].From.Identifier);
        Assert.AreEqual("AMBER", route.Legs[0].To.Identifier);
    }

    [TestMethod]
    public void RouteSyntaxErrorsAreExplicit()
    {
        var parser = new SimBriefRouteParser();
        var trailing = parser.Parse(["WXI", "A461"]);
        Assert.IsFalse(trailing.IsSyntaxValid);
        Assert.IsTrue(trailing.Issues.Any(i => i.Code == "ROUTE_TRAILING_AIRWAY"));

        var multiple = parser.Parse(["WXI", "DCT", "A461", "SHA"]);
        Assert.IsFalse(multiple.IsSyntaxValid);
        Assert.IsTrue(multiple.Issues.Any(i => i.Code == "ROUTE_MULTIPLE_CONNECTORS"));

        var noPoint = parser.Parse(["DCT"]);
        Assert.IsFalse(noPoint.IsSyntaxValid);
        Assert.IsTrue(noPoint.Issues.Any(i => i.Code == "ROUTE_NO_POINT"));

        var empty = parser.Parse([]);
        Assert.IsFalse(empty.IsSyntaxValid);
        Assert.IsTrue(empty.Issues.Any(i => i.Code == "ROUTE_EMPTY"));

        var badSid = parser.Parse(["WXI"], "BAD!SID", "SHA1A");
        Assert.IsFalse(badSid.IsSyntaxValid);
        Assert.IsFalse(badSid.Sid.IsSyntaxValid);
        Assert.IsTrue(badSid.Issues.Any(i => i.Code == "SID_SYNTAX_INVALID"));
        Assert.IsFalse(badSid.NavigationValidated);
    }

    [TestMethod]
    public void UnrecognizedRouteTokenMakesPlanWarningButKeepsOriginalTokens()
    {
        var result = _parser.Parse(Auth(),
            Payload() with { RouteTokens = ["ZBAA", "UNKNOWN", "WXI"] }, Now);
        Assert.AreEqual(SimBriefPlanStatus.ParsedWithWarnings, result.Status);
        Assert.IsNotNull(result.RouteAnalysis);
        Assert.IsFalse(result.RouteAnalysis!.IsSyntaxValid);
        CollectionAssert.AreEqual(new[] { "ZBAA", "UNKNOWN", "WXI" },
            result.RouteTokens.ToArray());
        Assert.IsTrue(result.Issues.Any(i => i.Code == "ROUTE_TOKEN_UNRECOGNIZED"));
        Assert.IsFalse(result.ActuallyFetchedFromSimBrief);
    }
}
