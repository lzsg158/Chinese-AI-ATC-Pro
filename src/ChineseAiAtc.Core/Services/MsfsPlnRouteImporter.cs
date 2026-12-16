using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;
using System.Xml.Linq;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Offline route-identity subsets of MSFS mission and EFB PLN; not a simulator
/// file validator. Only an independently reviewed binding may translate
/// source identifiers into project airports, fixes, navigation version and seats.
/// A successful import still requires the ordinary route and channel checks.
/// </summary>
public static class MsfsPlnRouteImporter
{
    public const int MaxBytes = 1024 * 1024;
    private const string MissionFormat = "msfs-pln-binding-v1";
    private const string EfbFormat = "msfs-efb-pln-binding-v1";

    private sealed record Binding(string Format, bool? RuntimeEnabled, string PlnSha256,
        string RouteKey, RoutePlan Route, Point[] Waypoints);
    private sealed record Point(string Id, string Type, string Ident, string? Region, string FixId);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 16
    };

    public static RoutePlan? Import(ReadOnlyMemory<byte> plnBytes, ReadOnlyMemory<byte> bindingBytes,
        string? expectedBindingSha256, out string diagnostic)
    {
        if (!IsDigest(expectedBindingSha256))
        {
            diagnostic = "PLN_BINDING_PIN_REQUIRED: 必须提供独立审核记录中的绑定摘要。";
            return null;
        }
        if (plnBytes.Length is 0 or > MaxBytes || bindingBytes.Length is 0 or > MaxBytes)
        {
            diagnostic = "PLN_INVALID_SIZE: 飞行计划或绑定为空或超过 1 MiB。";
            return null;
        }

        // Hash the same snapshots that will be parsed, even if input buffers are reused.
        var bytes = bindingBytes.ToArray();
        if (!MatchesDigest(bytes, expectedBindingSha256!))
        {
            diagnostic = "PLN_BINDING_PIN_MISMATCH: 绑定与独立审核摘要不一致。";
            return null;
        }

        Binding? binding;
        diagnostic = "PLN_INVALID_BINDING: 绑定格式、航线键或逐点对应关系无效。";
        try
        {
            using var json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 16 });
            ReviewedRouteCatalog.CheckMembers(json.RootElement);
            binding = json.RootElement.Deserialize<Binding>(Options);
            if (binding is null || !IsConsistent(binding))
                return null;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            return null;
        }

        var pln = plnBytes.ToArray();
        if (!MatchesDigest(pln, binding.PlnSha256))
        {
            diagnostic = "PLN_HASH_MISMATCH: 计划文件与审核时的原始字节不一致。";
            return null;
        }

        try
        {
            if (!MatchesPlan(pln, binding.Waypoints, binding.Format == EfbFormat, out diagnostic))
                return null;
        }
        catch (XmlException)
        {
            diagnostic = "PLN_INVALID_XML: 计划 XML 无效或包含禁止的文档类型。";
            return null;
        }

        diagnostic = string.Empty;
        return binding.Route with { Legs = Array.AsReadOnly(binding.Route.Legs.ToArray()) };
    }

    private static bool IsDigest(string? value) =>
        value is { Length: 64 } && value.All(Uri.IsHexDigit);

    private static bool MatchesDigest(byte[] bytes, string expected) =>
        string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), expected, StringComparison.OrdinalIgnoreCase);

    private static bool IsCode(string? value, int max) => value is { Length: > 0 } &&
        value.Length <= max && value.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c));

    private static bool IsConsistent(Binding binding)
    {
        var route = binding.Route;
        var points = binding.Waypoints;
        if (binding.Format is not (MissionFormat or EfbFormat) || binding.RuntimeEnabled != false ||
            !IsDigest(binding.PlnSha256) || !IsDigest(binding.RouteKey) ||
            route?.DeparturePositionId is null || route.ApproachPositionId is null ||
            binding.RouteKey != RouteCoverageValidator.GetRouteKey(route) ||
            points is null || points.Length != route.Legs.Count + 1)
            return false;

        // No ambiguous labels, loops or many-to-one aliases in this initial subset.
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var fixes = new HashSet<string>(StringComparer.Ordinal);
        var identities = new HashSet<(string Type, string? Region, string Ident)>();
        for (var i = 0; i < points.Length; i++)
        {
            var p = points[i];
            if (p is null || string.IsNullOrEmpty(p.Id) || p.Id.Length > 64 ||
                p.Id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')) ||
                !IsCode(p.Ident, 8) || (p.Region is not null && !IsCode(p.Region, 2)) ||
                !ids.Add(p.Id) || !fixes.Add(p.FixId) || !identities.Add((p.Type, p.Region, p.Ident)) ||
                p.FixId != (i == 0 ? route.Legs[0].FromFixId : route.Legs[i - 1].ToFixId))
                return false;

            if (i == 0 || i == points.Length - 1)
            {
                if (p.Type != "Airport" || p.Ident.Length != 4 || !p.Ident.All(char.IsAsciiLetterUpper) ||
                    (binding.Format == EfbFormat && (p.Id != p.Ident || p.Region is not null)))
                    return false;
            }
            else if (p.Type is not ("Intersection" or "VOR" or "NDB") || p.Region is null ||
                (binding.Format == EfbFormat && (p.Region.Length != 2 || p.Id != $"{p.Type}-{p.Region}-{p.Ident}")))
                return false;
        }
        return points[0].Ident != points[^1].Ident && route.OriginAirportId != route.DestinationAirportId;
    }

    private static bool MatchesPlan(byte[] bytes, Point[] points, bool efb, out string diagnostic)
    {
        diagnostic = efb
            ? "PLN_UNSUPPORTED: 仅支持有明确起降机场、无程序扩展的 EFB IFR 固定航点计划。"
            : "PLN_UNSUPPORTED: 任务计划绑定仅支持无程序和航路扩展的逐点任务计划。";
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            MaxCharactersInDocument = MaxBytes
        });
        var doc = XDocument.Load(reader);
        var root = doc.Root;
        // Dispatch only by the pinned format, never by filename, AppVersion or fallback.
        if (root is null || root.Name != "SimBase.Document" || doc.Nodes().Any(n => n != root) ||
            root.Element("FlightPlan.FlightPlan") is not { } plan || (string?)plan.Element("FPType") != "IFR" ||
            plan.Element("AppVersion") is not { } version ||
            !int.TryParse((string?)version.Element("AppVersionMajor"), NumberStyles.None,
                CultureInfo.InvariantCulture, out var major))
            return false;

        if (efb)
        {
            // Terminal procedures and their transitions cannot be silently flattened.
            // CruisingAlt is metadata: the reviewed route, not this value, binds bands.
            if (root.HasAttributes || !Shape(root, "FlightPlan.FlightPlan") ||
                !Shape(plan, "Title", "Descr", "FPType", "CruisingAlt", "DepartureID",
                    "DestinationID", "AppVersion", "ATCWaypoint") ||
                string.IsNullOrWhiteSpace((string?)plan.Element("Title")) ||
                string.IsNullOrWhiteSpace((string?)plan.Element("Descr")) ||
                !int.TryParse((string?)plan.Element("CruisingAlt"), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var altitude) || altitude <= 0 ||
                !Shape(version, "AppVersionMajor") || major < 12)
                return false;
        }
        else if (root.Attributes().Count() != 2 ||
            (string?)root.Attribute("Type") != "AceXML" || (string?)root.Attribute("version") != "1,0" ||
            !Shape(root, "Descr", "FlightPlan.FlightPlan") || (string?)root.Element("Descr") != "AceXML Document" ||
            !Shape(plan, "Title", "Descr", "FPType", "RouteType", "CruisingAlt", "DepartureID",
                "DestinationID", "DepartureName", "DestinationName", "DepartureLLA", "DestinationLLA",
                "DeparturePosition", "AppVersion", "ATCWaypoint") ||
            (string?)plan.Element("RouteType") is not (null or "Direct" or "VOR" or "LowAlt" or "HighAlt") ||
            !Shape(version, "AppVersionMajor", "AppVersionMinor", "AppVersionBuild") || major < 10)
            return false;

        // EFB waypoints are en-route only. Do not consume an airport or a repeated
        // endpoint as the first/last en-route fix, or infer airports from fixes.
        var offset = efb ? 1 : 0;
        var nodes = plan.Elements("ATCWaypoint").ToArray();
        const string mismatch = "PLN_ROUTE_MISMATCH: 起降机场、航点顺序或标识与审核绑定不一致。";
        if (nodes.Length != points.Length - 2 * offset || (string?)plan.Element("DepartureID") != points[0].Ident ||
            (string?)plan.Element("DestinationID") != points[^1].Ident)
        {
            diagnostic = mismatch;
            return false;
        }
        for (var i = 0; i < nodes.Length; i++)
        {
            var node = nodes[i];
            // V1 rejects EFB aliases and terminal ICAOAirport qualifiers rather than
            // discarding extra identity information or matching on bare ident.
            var supported = efb
                ? !node.HasAttributes && Shape(node, "ATCWaypointType", "ICAO")
                : node.Attributes().Count() == 1 && Shape(node, "ATCWaypointType", "ICAO", "WorldPosition", "Descr");
            if (!supported || node.Element("ICAO") is not { } icao || !Shape(icao, "ICAOIdent", "ICAORegion"))
                return false;

            var p = points[i + offset];
            if ((!efb && (string?)node.Attribute("id") != p.Id) || (string?)node.Element("ATCWaypointType") != p.Type ||
                (string?)icao.Element("ICAOIdent") != p.Ident || (string?)icao.Element("ICAORegion") != p.Region)
            {
                diagnostic = mismatch;
                return false;
            }
        }
        return true;
    }

    // Singletons must be unique. Reject nested markup in otherwise ignored metadata
    // so extra routes, procedures or constraints cannot be hidden inside it.
    private static bool Shape(XElement parent, params string[] allowed)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in parent.Nodes())
        {
            if (node is not XElement e || e.Name.Namespace != XNamespace.None)
                return false;
            var name = e.Name.LocalName;
            if (!allowed.Contains(name) || (name != "ATCWaypoint" && !seen.Add(name)) ||
                (name != "ATCWaypoint" && e.HasAttributes))
                return false;
            if (name is not ("FlightPlan.FlightPlan" or "AppVersion" or "ATCWaypoint" or "ICAO") &&
                e.Nodes().Any(child => child is not XText))
                return false;
        }
        return true;
    }
}
