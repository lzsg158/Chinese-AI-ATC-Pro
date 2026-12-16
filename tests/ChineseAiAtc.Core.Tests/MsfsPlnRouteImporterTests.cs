using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ChineseAiAtc.Core.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class MsfsPlnRouteImporterTests
{
    // Synthetic identity fields only. Not a simulator export, airport mapping, or navigable plan.
    private const string North = """
        <ATCWaypoint id="NORTH"><ATCWaypointType>Intersection</ATCWaypointType><ICAO><ICAORegion>XA</ICAORegion><ICAOIdent>SAMEX</ICAOIdent></ICAO></ATCWaypoint>
        """;
    private const string South = """
        <ATCWaypoint id="SOUTH"><ATCWaypointType>Intersection</ATCWaypointType><ICAO><ICAORegion>XB</ICAORegion><ICAOIdent>SAMEX</ICAOIdent></ICAO></ATCWaypoint>
        """;
    private const string Xml = """
        <SimBase.Document Type="AceXML" version="1,0">
          <Descr>AceXML Document</Descr>
          <FlightPlan.FlightPlan>
            <FPType>IFR</FPType>
            <DepartureID>ZBAD</DepartureID><DestinationID>ZSJN</DestinationID>
            <AppVersion><AppVersionMajor>10</AppVersionMajor></AppVersion>
            <ATCWaypoint id="ZBAD"><ATCWaypointType>Airport</ATCWaypointType><ICAO><ICAOIdent>ZBAD</ICAOIdent></ICAO></ATCWaypoint>
        """ + North + South + """
            <ATCWaypoint id="ZSJN"><ATCWaypointType>Airport</ATCWaypointType><ICAO><ICAOIdent>ZSJN</ICAOIdent></ICAO></ATCWaypoint>
          </FlightPlan.FlightPlan>
        </SimBase.Document>
        """;

    private static RoutePlan Plan(string nav = "SIM-NAV-1") => new("AP-A", "AP-B", nav,
        new RouteLeg[] { new("SIM-OUT", "SIM-N"), new("SIM-N", "SIM-S"), new("SIM-S", "SIM-IN") })
        { DeparturePositionId = "DEP-A", ApproachPositionId = "APP-B" };

    private static byte[] Bytes(string s) => Encoding.UTF8.GetBytes(s);
    private static string Pin(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

    private static JsonObject Binding(string xml = Xml, string nav = "SIM-NAV-1")
    {
        var route = Plan(nav);
        return JsonSerializer.SerializeToNode(new
        {
            format = "msfs-pln-binding-v1",
            runtimeEnabled = false,
            plnSha256 = Pin(Bytes(xml)),
            routeKey = RouteCoverageValidator.GetRouteKey(route),
            route,
            waypoints = new object[]
            {
                new { id = "ZBAD", type = "Airport", ident = "ZBAD", fixId = "SIM-OUT" },
                new { id = "NORTH", type = "Intersection", ident = "SAMEX", region = "XA", fixId = "SIM-N" },
                new { id = "SOUTH", type = "Intersection", ident = "SAMEX", region = "XB", fixId = "SIM-S" },
                new { id = "ZSJN", type = "Airport", ident = "ZSJN", fixId = "SIM-IN" }
            }
        }, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!.AsObject();
    }

    private static RoutePlan Accepted(JsonObject binding)
    {
        var data = Bytes(binding.ToJsonString());
        var plan = MsfsPlnRouteImporter.Import(Bytes(Xml), data, Pin(data), out var reason);
        Assert.IsNotNull(plan, reason);
        Assert.AreEqual(string.Empty, reason);
        return plan;
    }

    private static void Blocked(byte[] xml, byte[] data, string? pin, string? prefix = null)
    {
        Assert.IsNull(MsfsPlnRouteImporter.Import(xml, data, pin, out var reason));
        Assert.IsFalse(string.IsNullOrWhiteSpace(reason));
        if (prefix is not null)
            StringAssert.StartsWith(reason, prefix);
    }

    // Re-pin each malformed sample so a digest mismatch cannot mask structural validation.
    private static void Rejected(string xml, JsonObject binding)
    {
        var data = Bytes(binding.ToJsonString());
        Blocked(Bytes(xml), data, Pin(data));
    }

    [TestMethod]
    public void SameIdentInDifferentRegions_UsesOrderedReviewedFixesNotAliases()
    {
        var route = Accepted(Binding());
        Assert.AreEqual(Plan().NavigationVersion, route.NavigationVersion);
        Assert.AreEqual(RouteCoverageValidator.GetRouteKey(Plan()), RouteCoverageValidator.GetRouteKey(route));
        CollectionAssert.AreEqual(Plan().Legs.ToArray(), route.Legs.ToArray());
    }

    [TestMethod]
    public void BothFilesMustBeByteIdenticalToTheReviewedPair()
    {
        var xml = Bytes(Xml);
        var data = Bytes(Binding().ToJsonString());
        Blocked(xml, data, null, "PLN_BINDING_PIN_REQUIRED");
        Blocked(xml, data, "not-a-hash");
        Blocked(xml, data, Pin(xml));
        Blocked(xml, data.Append((byte)' ').ToArray(), Pin(data), "PLN_BINDING_PIN_MISMATCH");
        Blocked(Bytes(Xml + "\n"), data, Pin(data), "PLN_HASH_MISMATCH");
    }

    [TestMethod]
    public void MatchingXmlAndBindingCannotMakeAmbiguousOccurrencesSafe()
    {
        var duplicate = Xml.Replace("SOUTH", "NORTH");
        var binding = Binding(duplicate);
        binding["waypoints"]![2]!["id"] = "NORTH";
        Rejected(duplicate, binding);

        var conflict = Xml.Replace(">XB<", ">XA<");
        binding = Binding(conflict);
        binding["waypoints"]![2]!["region"] = "XA";
        Rejected(conflict, binding);

        // Keep each leg valid and the route key consistent: this is a revisit, not a typo.
        var revisit = Plan() with { Legs = new RouteLeg[]
            { new("SIM-OUT", "SIM-N"), new("SIM-N", "SIM-OUT"), new("SIM-OUT", "SIM-IN") } };
        binding = Binding();
        binding["route"]!["legs"]![1]!["toFixId"] = "SIM-OUT";
        binding["route"]!["legs"]![2]!["fromFixId"] = "SIM-OUT";
        binding["waypoints"]![2]!["fixId"] = "SIM-OUT";
        binding["routeKey"] = RouteCoverageValidator.GetRouteKey(revisit);
        Rejected(Xml, binding);
    }

    [TestMethod]
    public void AirportPairAloneCannotCoverReorderedMissingExtraOrRenamedWaypoints()
    {
        foreach (var xml in new[]
        {
            Xml.Replace(North + South, South + North),
            Xml.Replace(North, ""),
            Xml.Replace(South, South + North.Replace("NORTH", "AGAIN")),
            Xml.Replace("NORTH", "ALIAS"),
            Xml.Replace(">XA<", ">XC<"),
            Xml.Replace("<ICAORegion>XA</ICAORegion>", ""),
            Xml.Replace("<DepartureID>ZBAD", "<DepartureID>ZSJN"),
            Xml.Replace("<DestinationID>ZSJN", "<DestinationID>ZBAD"),
            Xml.Replace("<ICAOIdent>ZSJN", "<ICAOIdent>ZBAD")
        })
            Rejected(xml, Binding(xml));
    }

    [DataTestMethod]
    [DataRow("<DepartureFP>SID01</DepartureFP>")]
    [DataRow("<ArrivalFP>STAR01</ArrivalFP>")]
    [DataRow("<ATCAirway>SIM1</ATCAirway>")]
    [DataRow("<ATCWaypointType>Intersection</ATCWaypointType>")]
    public void NoSilentFlatteningOfUnsupportedOrDuplicateFields(string extra)
    {
        var xml = Xml.Replace(North, North.Replace("</ATCWaypoint>", extra + "</ATCWaypoint>"));
        Rejected(xml, Binding(xml));
    }

    [TestMethod]
    public void UserWaypointCannotBecomeANamedFixEvenWhenBindingAgrees()
    {
        var xml = Xml.Replace(North, North.Replace("Intersection", "User"));
        var binding = Binding(xml);
        binding["waypoints"]![1]!["type"] = "User";
        Rejected(xml, binding);
    }

    [TestMethod]
    public void MalformedOrAmbiguousDocumentsNeverProducePartialRoutes()
    {
        foreach (var xml in new[]
        {
            "", "<", Xml + Xml, "<!DOCTYPE SimBase.Document>" + Xml,
            Xml.Replace("AppVersionMajor>10", "AppVersionMajor>9"),
            Xml.Replace(">IFR<", ">VFR<"),
            Xml.Replace("FlightPlan.FlightPlan", "T_ATC_FlightPlan"),
            Xml.Replace("</DepartureID>", "</DepartureID><DepartureID>ZBAD</DepartureID>"),
            Xml.Replace("SimBase.Document", "Other.Document"),
            Xml.Replace("<FPType>", "<FPType><Nested/></FPType><FPType>"),
            Xml + new string(' ', 1024 * 1024)
        })
            Rejected(xml, Binding(xml));

        var json = Binding().ToJsonString();
        foreach (var item in new[]
        {
            "", "{", "null", "[]", json + new string(' ', 1024 * 1024),
            json.Replace("\"runtimeEnabled\":false", "\"runtimeEnabled\":true,\"runtimeEnabled\":false"),
            json.Replace("\"route\":", "\"Route\":null,\"route\":")
        })
        {
            var data = Bytes(item);
            Blocked(Bytes(Xml), data, Pin(data));
        }
    }

    [TestMethod]
    public void BindingMustBeCompleteOfflineAndConsistentWithItsRouteKey()
    {
        var changes = new Action<JsonObject>[]
        {
            x => x.Remove("runtimeEnabled"),
            x => x["runtimeEnabled"] = true,
            x => x["format"] = "other",
            x => x["route"]!["navigationVersion"] = "SIM-NAV-2",
            x => x["route"]!["legs"]![0]!["altitudeBandId"] = "HIGH",
            x => x["route"]!["legs"]![0] = null,
            x => x["waypoints"]![1]!["fixId"] = "SIM-S",
            x => x["waypoints"]![1] = null,
            x => x["waypoints"]!.AsArray().RemoveAt(2),
            x => x["waypoints"]![1]!["unrecognizedField"] = "test",
            x => x.Remove("routeKey")
        };
        foreach (var change in changes)
        {
            var binding = Binding();
            change(binding);
            Rejected(Xml, binding);
        }
    }

    [TestMethod]
    public void IdenticalXmlWithNewReviewedNavigationCannotBorrowOldAccAssignments()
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
        Assert.IsTrue(catalog.Check(Accepted(Binding())).IsReady);
        var changed = catalog.Check(Accepted(Binding(nav: "SIM-NAV-2")));
        Assert.IsFalse(changed.IsReady);
        Assert.AreEqual(0, changed.Assignments.Count);
        Assert.IsTrue(changed.Diagnostics.Any(d => d.StartsWith("MISSING_DEFINITION:", StringComparison.Ordinal)));
    }
}
