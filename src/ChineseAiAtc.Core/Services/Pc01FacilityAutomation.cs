using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// PC-01 automation (lin directive 2026-12-30): batch classification of the
/// 270-airport ledger, original supplemental facility package generation,
/// taxi-network connectivity validation and batch acceptance checks.
/// Offline boundaries are explicit: generated packages are SDK source trees
/// (airport XML + package definition + manifest) that still need the MSFS
/// SDK compiler on Windows and in-simulator load verification; nothing here
/// claims a facility is verified, and classification never re-verifies the
/// already-verified 171.
/// </summary>
public static class Pc01FacilityAutomation
{
    // ---------- Batch classification ----------
    public sealed record ClassificationEntry(string AirportRecordId, string Category, string Detail);
    public sealed record Classification(
        int Total, int Valid, int Missing, int Conflict, int Incomplete, int Pending,
        IReadOnlyList<ClassificationEntry> Entries);

    public static Classification Classify(MsfsAirportMappingLedger ledger)
    {
        ArgumentNullException.ThrowIfNull(ledger);
        var entries = new List<ClassificationEntry>();
        foreach (var row in ledger.AirportMappings)
        {
            var reason = row.Evidence?.DecisionReason ?? "";
            var (category, detail) = row.MatchStatus switch
            {
                MsfsAirportMappingStatuses.VerifiedMatch => ("valid", row.Facility?.Icao ?? ""),
                MsfsAirportMappingStatuses.Unavailable => ("missing", reason),
                MsfsAirportMappingStatuses.Ambiguous when
                    reason.Contains("FACILITY_WITHOUT_RUNWAY", StringComparison.Ordinal)
                    => ("incomplete", reason),
                MsfsAirportMappingStatuses.Ambiguous => ("conflict", reason),
                MsfsAirportMappingStatuses.PendingMsfsData or
                MsfsAirportMappingStatuses.PendingIncompleteFacilityScan
                    => ("pending", row.MatchStatus),
                _ => ("conflict", $"UNCLASSIFIED_STATUS:{row.MatchStatus}")
            };
            entries.Add(new(row.AirportRecordId, category, detail));
        }
        return new(entries.Count,
            entries.Count(e => e.Category == "valid"),
            entries.Count(e => e.Category == "missing"),
            entries.Count(e => e.Category == "conflict"),
            entries.Count(e => e.Category == "incomplete"),
            entries.Count(e => e.Category == "pending"),
            entries);
    }

    // ---------- Supplemental facility package spec ----------
    public sealed record FacilitySpec(
        string AirportRecordId, string Ident, string Name,
        double Latitude, double Longitude, double? ElevationM,
        string RunwayDesignators, double RunwayLengthM, double RunwayWidthM,
        string SourceNote);

    public static IReadOnlyList<string> ValidateSpec(FacilitySpec spec)
    {
        var errors = new List<string>();
        if (spec is null) return ["SPEC_NULL"];
        if (!Regex.IsMatch(spec.Ident ?? "", @"\AZ[A-Z]{3}\z", RegexOptions.CultureInvariant))
            errors.Add("IDENT_FORMAT");
        if (string.IsNullOrWhiteSpace(spec.Name)) errors.Add("NAME_EMPTY");
        if (!double.IsFinite(spec.Latitude) || spec.Latitude is < -90 or > 90)
            errors.Add("LATITUDE_RANGE");
        if (!double.IsFinite(spec.Longitude) || spec.Longitude is < -180 or > 180)
            errors.Add("LONGITUDE_RANGE");
        // Elevation must be measured/sourced before generation; an unknown
        // elevation blocks generation instead of being guessed (ZHSY sample).
        if (spec.ElevationM is null || !double.IsFinite(spec.ElevationM.Value)
            || spec.ElevationM.Value is < -500 or > 6000)
            errors.Add("ELEVATION_UNVERIFIED");
        var parts = (spec.RunwayDesignators ?? "").Split('/');
        if (parts.Length != 2
            || !int.TryParse(parts[0].TrimEnd('L', 'R', 'C'), out var a)
            || !int.TryParse(parts[1].TrimEnd('L', 'R', 'C'), out var b)
            || a is < 1 or > 36 || b is < 1 or > 36
            || (a + 18 - 1) % 36 + 1 != b)
            errors.Add("RUNWAY_DESIGNATORS_NOT_RECIPROCAL");
        if (!double.IsFinite(spec.RunwayLengthM) || spec.RunwayLengthM is < 300 or > 6000)
            errors.Add("RUNWAY_LENGTH_RANGE");
        if (!double.IsFinite(spec.RunwayWidthM) || spec.RunwayWidthM is < 10 or > 100)
            errors.Add("RUNWAY_WIDTH_RANGE");
        if (string.IsNullOrWhiteSpace(spec.SourceNote)) errors.Add("SOURCE_NOTE_EMPTY");
        return errors;
    }

    public static double RunwayHeadingDeg(string designators)
    {
        var first = designators.Split('/')[0].TrimEnd('L', 'R', 'C');
        return int.Parse(first, CultureInfo.InvariantCulture) * 10.0;
    }

    // Local tangent-plane offset: metres north/east -> lat/lon degrees.
    internal static (double Lat, double Lon) Offset(double lat, double lon, double northM, double eastM)
    {
        const double earthR = 6371000.0;
        var dLat = northM / earthR * 180.0 / Math.PI;
        var dLon = eastM / (earthR * Math.Cos(lat * Math.PI / 180.0)) * 180.0 / Math.PI;
        return (lat + dLat, lon + dLon);
    }

    public sealed record TaxiNode(int Index, string Kind, double Latitude, double Longitude);
    public sealed record TaxiEdge(int Start, int End, string Type);

    /// <summary>
    /// Deterministic synthetic ground layout: runway centreline nodes,
    /// parallel taxiway, two connectors, apron node and parking stands.
    /// Synthetic geometry, explicitly labelled; not a copy of any scenery.
    /// </summary>
    public static (IReadOnlyList<TaxiNode> Nodes, IReadOnlyList<TaxiEdge> Edges)
        BuildGroundLayout(FacilitySpec spec)
    {
        var heading = RunwayHeadingDeg(spec.RunwayDesignators) * Math.PI / 180.0;
        var alongN = Math.Cos(heading); var alongE = Math.Sin(heading);
        var sideN = -Math.Sin(heading); var sideE = Math.Cos(heading);
        var half = spec.RunwayLengthM / 2.0;
        TaxiNode Node(int i, string kind, double alongM, double sideM)
        {
            var (lat, lon) = Offset(spec.Latitude, spec.Longitude,
                alongM * alongN + sideM * sideN, alongM * alongE + sideM * sideE);
            return new(i, kind, lat, lon);
        }
        var nodes = new List<TaxiNode>
        {
            Node(0, "runway-threshold", -half, 0),
            Node(1, "runway-centre", 0, 0),
            Node(2, "runway-threshold", half, 0),
            Node(3, "taxiway", -half * 0.8, 120),
            Node(4, "taxiway", 0, 120),
            Node(5, "taxiway", half * 0.8, 120),
            Node(6, "apron", 0, 220),
            Node(7, "parking", -60, 260),
            Node(8, "parking", 0, 260),
            Node(9, "parking", 60, 260),
        };
        var edges = new List<TaxiEdge>
        {
            new(0, 1, "RUNWAY"), new(1, 2, "RUNWAY"),
            new(3, 4, "TAXI"), new(4, 5, "TAXI"),
            new(1, 4, "TAXI"), new(0, 3, "TAXI"), new(2, 5, "TAXI"),
            new(4, 6, "TAXI"), new(6, 7, "PARKING"), new(6, 8, "PARKING"), new(6, 9, "PARKING"),
        };
        return (nodes, edges);
    }

    /// <summary>Every parking/apron node must reach a runway node.</summary>
    public static bool IsGroundNetworkConnected(
        IReadOnlyList<TaxiNode> nodes, IReadOnlyList<TaxiEdge> edges)
    {
        if (nodes.Count == 0 || edges.Count == 0) return false;
        var adjacency = nodes.ToDictionary(n => n.Index, _ => new List<int>());
        foreach (var edge in edges)
        {
            if (!adjacency.ContainsKey(edge.Start) || !adjacency.ContainsKey(edge.End)
                || edge.Start == edge.End)
                return false;
            adjacency[edge.Start].Add(edge.End);
            adjacency[edge.End].Add(edge.Start);
        }
        var runway = nodes.Where(n => n.Kind.StartsWith("runway", StringComparison.Ordinal))
            .Select(n => n.Index).ToHashSet();
        if (runway.Count == 0) return false;
        var seen = new HashSet<int>(runway);
        var queue = new Queue<int>(runway);
        while (queue.Count > 0)
            foreach (var next in adjacency[queue.Dequeue()])
                if (seen.Add(next)) queue.Enqueue(next);
        return nodes.All(n => seen.Contains(n.Index));
    }

    private static string F(double value) => value.ToString("F8", CultureInfo.InvariantCulture);
    private static string Esc(string text) => text
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;");

    /// <summary>
    /// Generates the SDK source tree for one supplemental package as
    /// path->content. Throws on an invalid spec (fail-closed); the caller
    /// writes files. Compiling to BGL and in-simulator verification remain
    /// Windows/MSFS steps and are stated in the generated README.
    /// </summary>
    public static IReadOnlyDictionary<string, string> GeneratePackageSource(FacilitySpec spec)
    {
        var errors = ValidateSpec(spec);
        if (errors.Count > 0)
            throw new InvalidDataException("INVALID_FACILITY_SPEC:" + string.Join(",", errors));
        var (nodes, edges) = BuildGroundLayout(spec);
        if (!IsGroundNetworkConnected(nodes, edges))
            throw new InvalidDataException("GROUND_NETWORK_DISCONNECTED");
        var heading = RunwayHeadingDeg(spec.RunwayDesignators);
        var numbers = spec.RunwayDesignators.Split('/');
        var xml = new StringBuilder();
        xml.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        xml.AppendLine("<!-- Original supplemental facility generated by Chinese AI ATC Pro PC-01 automation. -->");
        xml.AppendLine($"<!-- Source: {Esc(spec.SourceNote)} Synthetic ground geometry; not copied from any scenery. -->");
        xml.AppendLine("<FSData version=\"9.0\">");
        xml.AppendLine($"  <Airport ident=\"{spec.Ident}\" name=\"{Esc(spec.Name)}\" " +
            $"lat=\"{F(spec.Latitude)}\" lon=\"{F(spec.Longitude)}\" " +
            $"alt=\"{spec.ElevationM!.Value.ToString("F2", CultureInfo.InvariantCulture)}\" " +
            "magvar=\"0\" trafficScalar=\"1.0\" airportTestRadius=\"5000M\" applyFlatten=\"TRUE\">");
        xml.AppendLine($"    <Runway lat=\"{F(spec.Latitude)}\" lon=\"{F(spec.Longitude)}\" " +
            $"alt=\"{spec.ElevationM.Value.ToString("F2", CultureInfo.InvariantCulture)}\" " +
            $"heading=\"{heading.ToString("F1", CultureInfo.InvariantCulture)}\" " +
            $"length=\"{spec.RunwayLengthM.ToString("F0", CultureInfo.InvariantCulture)}M\" " +
            $"width=\"{spec.RunwayWidthM.ToString("F0", CultureInfo.InvariantCulture)}M\" " +
            $"number=\"{numbers[0]}\" designator=\"NONE\" primaryTakeoff=\"TRUE\" primaryLanding=\"TRUE\" " +
            "secondaryTakeoff=\"TRUE\" secondaryLanding=\"TRUE\" surface=\"ASPHALT\"/>");
        foreach (var node in nodes.Where(n => n.Kind != "parking"))
            xml.AppendLine($"    <TaxiwayPoint index=\"{node.Index}\" type=\"NORMAL\" " +
                $"lat=\"{F(node.Latitude)}\" lon=\"{F(node.Longitude)}\"/>");
        var parkingIndex = 0;
        foreach (var node in nodes.Where(n => n.Kind == "parking"))
            xml.AppendLine($"    <TaxiwayParking index=\"{parkingIndex++}\" " +
                $"lat=\"{F(node.Latitude)}\" lon=\"{F(node.Longitude)}\" " +
                $"heading=\"{heading.ToString("F1", CultureInfo.InvariantCulture)}\" " +
                "radius=\"20M\" type=\"GATE_MEDIUM\" name=\"GATE\" number=\"" + parkingIndex + "\"/>");
        foreach (var edge in edges)
            xml.AppendLine($"    <TaxiwayPath type=\"{edge.Type}\" start=\"{edge.Start}\" " +
                $"end=\"{edge.End}\" width=\"23M\" surface=\"ASPHALT\"/>");
        xml.AppendLine("  </Airport>");
        xml.AppendLine("</FSData>");

        var packageName = $"chineseaiatc-pc01-{spec.Ident.ToLowerInvariant()}-supplement";
        var manifest = JsonSerializer.Serialize(new
        {
            dependencies = Array.Empty<object>(),
            content_type = "SCENERY",
            title = $"{spec.Name} ({spec.Ident}) original supplemental facility",
            manufacturer = "Chinese AI ATC Pro",
            creator = "Chinese AI ATC Pro PC-01 automation",
            package_version = "0.1.0",
            minimum_game_version = "1.0.0",
            release_notes = new
            {
                neutral = new
                {
                    LastUpdate = "",
                    OlderHistory = "Original supplemental facility; synthetic ground geometry. " +
                        "Source: " + spec.SourceNote
                }
            }
        }, new JsonSerializerOptions { WriteIndented = true });

        var readme = $"""
            # {spec.Name} ({spec.Ident}) 原创补充设施包（PC-01 样板/批量生成）

            - 来源标识：项目原创合成几何，未复制任何第三方地景。{spec.SourceNote}
            - 本目录是 MSFS 2024 SDK 源工程（机场 XML + 包定义），**不是已编译包**：
              须在 Windows 用 MSFS SDK（fspackagetool / Developer Mode Project Editor）
              编译后放入 Community 文件夹，重启模拟器加载。
            - 安装后验收（批量，一次完成）：全量复扫 inventory/summary -> 账本重跑
              apply-simulator-identities -> 分类清单核对 -> Host 识别/目的地解析。
              未完成实机验收前不计入有效映射计数。
            - 不覆盖正常地景：仅用于复扫确认缺失/设施不完整的机场；同标识覆盖
              表现须实机确认，发现重复机场立即移除本包并记录。
            """;

        return new Dictionary<string, string>
        {
            [$"PackageSources/scenery/{spec.Ident}.xml"] = xml.ToString(),
            [$"PackageDefinitions/{packageName}.xml"] =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
                $"<AssetPackage Name=\"{packageName}\" Version=\"0.1.0\">\n" +
                "  <ItemSettings><ContentType>SCENERY</ContentType><Title>" +
                $"{Esc(spec.Name)} ({spec.Ident}) supplemental</Title></ItemSettings>\n" +
                "  <Flags><VisibleInStore>false</VisibleInStore><CanBeReferenced>false</CanBeReferenced></Flags>\n" +
                "  <AssetGroups><AssetGroup Name=\"scenery\"><Type>SPB</Type>" +
                "<Flags><FSXCompatibility>false</FSXCompatibility></Flags>" +
                $"<AssetDir>PackageSources\\scenery\\</AssetDir><OutputDir>scenery\\</OutputDir>" +
                "</AssetGroup></AssetGroups>\n</AssetPackage>\n",
            ["manifest.json"] = manifest,
            ["README.md"] = readme,
        };
    }

    // ---------- Batch acceptance (offline part) ----------
    public sealed record AcceptanceResult(
        bool Passed, IReadOnlyList<string> Failures, Classification Classification);

    /// <summary>
    /// Offline batch acceptance: classification reconciles to the catalog
    /// total, valid entries carry a facility with at least one runway and a
    /// unique ident, and every supplemental spec is valid with a connected
    /// ground network. In-simulator load/recognition stays a live step.
    /// </summary>
    public static AcceptanceResult BatchAccept(
        MsfsAirportMappingLedger ledger, int expectedTotal,
        IReadOnlyList<FacilitySpec> supplementalSpecs)
    {
        var failures = new List<string>();
        var classification = Classify(ledger);
        if (classification.Total != expectedTotal)
            failures.Add($"TOTAL_MISMATCH:{classification.Total}!={expectedTotal}");
        if (classification.Valid + classification.Missing
            + classification.Conflict + classification.Incomplete + classification.Pending != classification.Total)
            failures.Add("CLASSIFICATION_NOT_RECONCILED");
        var idents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in ledger.AirportMappings
                     .Where(r => r.MatchStatus == MsfsAirportMappingStatuses.VerifiedMatch))
        {
            if (row.Facility is null) failures.Add($"VALID_WITHOUT_FACILITY:{row.AirportRecordId}");
            else
            {
                if (row.Facility.Runways < 1)
                    failures.Add($"VALID_WITHOUT_RUNWAY:{row.AirportRecordId}");
                if (!idents.Add(row.Facility.Icao))
                    failures.Add($"DUPLICATE_IDENT:{row.Facility.Icao}");
            }
        }
        foreach (var spec in supplementalSpecs)
        {
            var errors = ValidateSpec(spec);
            if (errors.Count > 0)
                failures.Add($"SPEC_INVALID:{spec.Ident}:{string.Join(",", errors)}");
            else
            {
                var (nodes, edges) = BuildGroundLayout(spec);
                if (!IsGroundNetworkConnected(nodes, edges))
                    failures.Add($"GROUND_DISCONNECTED:{spec.Ident}");
                if (idents.Contains(spec.Ident))
                    failures.Add($"SPEC_IDENT_ALREADY_VALID:{spec.Ident}");
            }
        }
        return new(failures.Count == 0, failures, classification);
    }
}
