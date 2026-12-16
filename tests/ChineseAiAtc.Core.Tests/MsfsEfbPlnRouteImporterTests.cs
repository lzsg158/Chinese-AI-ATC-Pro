using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MsfsEfbPlnRouteImporterTests
{
    // Synthetic EFB-format samples, not MSFS exports. Only the intermediate points
    // are ATCWaypoint nodes. Both have the same name but different explicit regions.
    private const string North = """
        <ATCWaypoint><ATCWaypointType>Intersection</ATCWaypointType><ICAO><ICAORegion>XA</ICAORegion><ICAOIdent>SAMEX</ICAOIdent></ICAO></ATCWaypoint>
        """;
    private const string South = """
        <ATCWaypoint><ATCWaypointType>Intersection</ATCWaypointType><ICAO><ICAORegion>XB</ICAORegion><ICAOIdent>SAMEX</ICAOIdent></ICAO></ATCWaypoint>
        """;
    private const string Xml = """
        <SimBase.Document>
          <FlightPlan.FlightPlan>
            <DepartureID>ZBAD</DepartureID>
            <DestinationID>ZSJN</DestinationID>
            <Title>ZBAD to ZSJN</Title>
            <Descr>离线测试</Descr>
            <FPType>IFR</FPType>
            <CruisingAlt>28000</CruisingAlt>
            <AppVersion><AppVersionMajor>12</AppVersionMajor></AppVersion>
        """ + North + South + """
          </FlightPlan.FlightPlan>
        </SimBase.Document>
        """;
    private const string Efb = "msfs-efb-pln-binding-v1";
    private const string Mission = "msfs-pln-binding-v1";
    private static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);
    private static string Pin(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static RoutePlan Plan(string nav = "SIM-NAV-1") => new("AP-A", "AP-B", nav,
        new RouteLeg[] { new("SIM-OUT", "SIM-N"), new("SIM-N", "SIM-S"), new("SIM-S", "SIM-IN") })
        { DeparturePositionId = "DEP-A", ApproachPositionId = "APP-B" };

    private static JsonObject Binding(string xml, string nav = "SIM-NAV-1", string format = Efb)
    {
        var route = Plan(nav);
        return JsonSerializer.SerializeToNode(new
        {
            format, runtimeEnabled = false, plnSha256 = Pin(Bytes(xml)),
            routeKey = RouteCoverageValidator.GetRouteKey(route), route,
            waypoints = new object[]
            {
                new { id = "ZBAD", type = "Airport", ident = "ZBAD", fixId = "SIM-OUT" },
                new { id = "Intersection-XA-SAMEX", type = "Intersection", ident = "SAMEX", region = "XA", fixId = "SIM-N" },
                new { id = "Intersection-XB-SAMEX", type = "Intersection", ident = "SAMEX", region = "XB", fixId = "SIM-S" },
                new { id = "ZSJN", type = "Airport", ident = "ZSJN", fixId = "SIM-IN" }
            }
        }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!.AsObject();
    }

    private static RoutePlan Accepted(string xml, JsonObject binding)
    {
        var data = Bytes(binding.ToJsonString());
        var route = MsfsPlnRouteImporter.Import(Bytes(xml), data, Pin(data), out var reason);
        Assert.IsNotNull(route, reason);
        Assert.AreEqual("", reason);
        return route;
    }

    // The malformed fixture and its binding are intentionally re-hashed so that
    // the parser, not the outer byte-integrity check, must catch its defect.
    private static void Rejected(string xml, JsonObject? binding = null)
    {
        var data = Bytes((binding ?? Binding(xml)).ToJsonString());
        Assert.IsNull(MsfsPlnRouteImporter.Import(Bytes(xml), data, Pin(data), out var reason), xml);
        Assert.IsFalse(string.IsNullOrWhiteSpace(reason));
    }

    [TestMethod]
    public void EfbUsesExplicitAirportHeadersAndOrderedQualifiedIntersections()
    {
        var route = Accepted(Xml, Binding(Xml));
        Assert.AreEqual("AP-A", route.OriginAirportId);
        Assert.AreEqual("AP-B", route.DestinationAirportId);
        CollectionAssert.AreEqual(Plan().Legs.ToArray(), route.Legs.ToArray());
        Assert.AreEqual(RouteCoverageValidator.GetRouteKey(Plan()), RouteCoverageValidator.GetRouteKey(route));
    }

    [TestMethod]
    public void HomonymsCannotBeReorderedMergedOrSelectedByShortName()
    {
        Rejected(Xml.Replace(North + South, South + North));
        Rejected(Xml.Replace(North, ""));
        Rejected(Xml.Replace(South, South + South));
        Rejected(Xml.Replace("<ICAORegion>XB</ICAORegion>", ""));
        Rejected(Xml.Replace(">XB<", ">XC<"));
        var conflict = Xml.Replace(">XB<", ">XA<");
        var binding = Binding(conflict);
        binding["waypoints"]![2]!["region"] = "XA";
        binding["waypoints"]![2]!["id"] = "Intersection-XA-SAMEX";
        Rejected(conflict, binding);
        binding = Binding(Xml);
        binding["waypoints"]![1]!["id"] = "SAMEX";
        Rejected(Xml, binding);
        binding = Binding(Xml);
        binding["waypoints"]![0]!["id"] = "OTHER";
        Rejected(Xml, binding);
    }

    [DataTestMethod]
    [DataRow("<DepartureID>ZBAD</DepartureID>")]
    [DataRow("<DestinationID>ZSJN</DestinationID>")]
    [DataRow("<Title>ZBAD to ZSJN</Title>")]
    [DataRow("<Descr>离线测试</Descr>")]
    [DataRow("<FPType>IFR</FPType>")]
    [DataRow("<CruisingAlt>28000</CruisingAlt>")]
    [DataRow("<AppVersion><AppVersionMajor>12</AppVersionMajor></AppVersion>")]
    public void MissingOrDuplicateRequiredFieldsDoNotFallBackToTitleOrFirstWaypoint(string field)
    {
        Rejected(Xml.Replace(field, ""));
        Rejected(Xml.Replace(field, field + field));
    }

    [TestMethod]
    public void EfbStructuralAndValueErrorsDoNotProduceRoutes()
    {
        foreach (var xml in new[]
        {
            Xml.Replace(">ZBAD<", ">ZSJN<"),
            Xml.Replace(">ZSJN<", ">ZBAD<"),
            Xml.Replace(">12<", ">11<"),
            Xml.Replace(">IFR<", ">VFR<"),
            Xml.Replace(">28000<", ">0<"),
            Xml.Replace(">28000<", ">NaN<"),
            Xml.Replace("<ATCWaypoint>", "<ATCWaypoint id=\"LEGACY\">"),
            Xml.Replace("<ICAOIdent>", "<ICAOIdent alias=\"SAMEX\">"),
            Xml.Replace("<ATCWaypoint>", "<ATCWaypoint><ATCWaypointType>Intersection</ATCWaypointType>"),
            Xml.Replace("Intersection", "User"),
            Xml.Replace("离线测试", "<DepartureDetails><DepartureFP>SIM1</DepartureFP></DepartureDetails>"),
            "<!DOCTYPE SimBase.Document>" + Xml,
            Xml + Xml
        }) Rejected(xml);
    }

    [DataTestMethod]
    [DataRow("<DepartureDetails><DepartureFP>SID01</DepartureFP><TransitionFP>SIM1</TransitionFP></DepartureDetails>")]
    [DataRow("<DepartureDetails><RunwayNumberFP>2</RunwayNumberFP></DepartureDetails>")]
    [DataRow("<ArrivalDetails><ArrivalFP>STAR1</ArrivalFP></ArrivalDetails>")]
    [DataRow("<ApproachDetails><ApproachTypeFP>ILS</ApproachTypeFP></ApproachDetails>")]
    public void ProceduresAndRunwaySelectionCannotBeSilentlyDropped(string details)
    {
        var route = North + South;
        Rejected(Xml.Replace(route, details.StartsWith("<Departure", StringComparison.Ordinal)
            ? details + route : route + details));
    }

    [TestMethod]
    public void AdditionalRoutingAndConstraintElementsAreNotIgnored()
    {
        foreach (var field in new[] { "ATCAirway", "Alt1FP", "SpeedMaxFP", "TransitionFP" })
            Rejected(Xml.Replace(North, North.Replace("</ATCWaypoint>", $"<{field}>1</{field}></ATCWaypoint>")));
    }

    [TestMethod]
    public void MissionAndEfbDocumentsCannotUseEachOthersBindingsEvenAtSameMajorVersion()
    {
        static string Airport(string id) =>
            $"<ATCWaypoint id=\"{id}\"><ATCWaypointType>Airport</ATCWaypointType><ICAO><ICAOIdent>{id}</ICAOIdent></ICAO></ATCWaypoint>";
        var mission = Xml.Replace("<SimBase.Document>",
                "<SimBase.Document Type=\"AceXML\" version=\"1,0\"><Descr>AceXML Document</Descr>")
            .Replace(North + South,
                Airport("ZBAD") + North.Replace("<ATCWaypoint>", "<ATCWaypoint id=\"Intersection-XA-SAMEX\">") +
                South.Replace("<ATCWaypoint>", "<ATCWaypoint id=\"Intersection-XB-SAMEX\">") + Airport("ZSJN"));
        Accepted(mission, Binding(mission, format: Mission));
        Rejected(mission, Binding(mission, format: Efb));
        Rejected(Xml, Binding(Xml, format: Mission));
    }

    [TestMethod]
    public void ReplacingXmlOrBindingBreaksTheExternalTrustChain()
    {
        var data = Bytes(Binding(Xml).ToJsonString());
        var modified = Bytes(Xml.Replace("离线测试", "changed"));
        Assert.IsNull(MsfsPlnRouteImporter.Import(modified, data, Pin(data), out var reason));
        StringAssert.StartsWith(reason, "PLN_HASH_MISMATCH");
        var changedBinding = Bytes(Binding(Xml, "SIM-NAV-2").ToJsonString());
        Assert.IsNull(MsfsPlnRouteImporter.Import(Bytes(Xml), changedBinding, Pin(data), out reason));
        StringAssert.StartsWith(reason, "PLN_BINDING_PIN_MISMATCH");
        var binding = Binding(Xml);
        binding["runtimeEnabled"] = true;
        Rejected(Xml, binding);
    }

    [TestMethod]
    public void NavigationRevisionIsBoundIndependentlyOfEfbFileVersion()
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schemaVersion = 1, coverageVersion = "C1", frequencyVersion = "F1",
            definitions = new[] { new
            {
                routeKey = RouteCoverageValidator.GetRouteKey(Plan()),
                coverageVersion = "C1", frequencyVersion = "F1",
                assignments = Enumerable.Range(0, 3).Select(i => new
                    { legIndex = i, positionId = "ACC-A", frequencyId = "FX-A" })
            } },
            frequencies = new[] { new
                { frequencyId = "FX-A", positionId = "ACC-A", origin = "project-authored-fictional" } },
            edges = new[]
            {
                new { fromPositionId = "DEP-A", toPositionId = "ACC-A" },
                new { fromPositionId = "ACC-A", toPositionId = "APP-B" }
            }
        });
        var catalog = ReviewedRouteCatalog.Load(data, Pin(data), out var reason);
        Assert.IsNotNull(catalog, reason);
        Assert.IsTrue(catalog.Check(Accepted(Xml, Binding(Xml))).IsReady);
        var next = catalog.Check(Accepted(Xml, Binding(Xml, "SIM-NAV-2")));
        Assert.IsFalse(next.IsReady);
        Assert.AreEqual(0, next.Assignments.Count);
        Assert.IsTrue(next.Diagnostics.Any(d => d.StartsWith("MISSING_DEFINITION:", StringComparison.Ordinal)));
    }
}
