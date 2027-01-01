using System.Globalization;
using System.Text;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 机场频率/位置/跑道离线目录（移植自 OpenFrequency MIT core/airport_frequency_service.py 的
/// CSV 解析、角色推断、模拟器条目合并、合成区调频率、邻近机场与跑道优选）。
/// 去网络下载/SQLite/线程锁：CSV 文本由调用方提供，频点数据须自行确认来源许可。
/// </summary>
public sealed class AirportFrequencyDirectory
{
    public const double DefaultCenterFrequencyMHz = 132.450;

    private readonly Dictionary<string, AirportPosition> _airports = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<AirportFrequencyEntry>> _frequencies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<AirportRunwayEnd>> _runways = new(StringComparer.OrdinalIgnoreCase);

    public int AirportCount => _airports.Count;
    public int FrequencyAirportCount => _frequencies.Count;
    public int RunwayEndCount => _runways.Values.Sum(r => r.Count);

    public int LoadAirportsCsv(string? csvText)
    {
        var rows = ParseCsv(csvText);
        if (rows.Count == 0) return 0;
        var header = Header(rows[0]);
        var loaded = 0;
        foreach (var row in rows.Skip(1))
        {
            var ident = Field(row, header, "ident").Trim().ToUpperInvariant();
            var latRaw = Field(row, header, "latitude_deg").Trim();
            var lonRaw = Field(row, header, "longitude_deg").Trim();
            if (ident.Length == 0 || latRaw.Length == 0 || lonRaw.Length == 0) continue;
            if (!double.TryParse(latRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)) continue;
            if (!double.TryParse(lonRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)) continue;
            _airports[ident] = new AirportPosition
            {
                Ident = ident,
                Name = Field(row, header, "name").Trim(),
                Latitude = lat,
                Longitude = lon,
                IsoCountry = Field(row, header, "iso_country").Trim().ToUpperInvariant(),
                Type = Field(row, header, "type").Trim().ToLowerInvariant(),
                ScheduledService = Field(row, header, "scheduled_service").Trim().ToLowerInvariant()
            };
            loaded++;
        }

        return loaded;
    }

    public int LoadFrequenciesCsv(string? csvText)
    {
        var rows = ParseCsv(csvText);
        if (rows.Count == 0) return 0;
        var header = Header(rows[0]);
        var grouped = new Dictionary<string, List<AirportFrequencyEntry>>(StringComparer.OrdinalIgnoreCase);
        var loaded = 0;
        foreach (var row in rows.Skip(1))
        {
            var ident = Field(row, header, "airport_ident").Trim().ToUpperInvariant();
            var raw = Field(row, header, "frequency_mhz").Trim();
            if (ident.Length == 0 || raw.Length == 0) continue;
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var freq)) continue;
            freq = Math.Round(freq, 3);
            var type = Field(row, header, "type").Trim();
            var description = Field(row, header, "description").Trim();
            var entry = new AirportFrequencyEntry
            {
                Id = Field(row, header, "id").Trim(),
                AirportIdent = ident,
                Type = type,
                Description = description,
                FrequencyMHz = freq,
                Label = $"{description} {freq.ToString("F3", CultureInfo.InvariantCulture)}".Trim(),
                Role = InferRole(type, description)
            };
            if (!grouped.TryGetValue(ident, out var list))
            {
                list = new List<AirportFrequencyEntry>();
                grouped[ident] = list;
            }

            list.Add(entry);
            loaded++;
        }

        foreach (var pair in grouped)
        {
            _frequencies[pair.Key] = pair.Value
                .OrderBy(e => e.FrequencyMHz)
                .ThenBy(e => e.Label, StringComparer.Ordinal)
                .ToList();
        }

        return loaded;
    }

    public int LoadRunwaysCsv(string? csvText)
    {
        var rows = ParseCsv(csvText);
        if (rows.Count == 0) return 0;
        var header = Header(rows[0]);
        var grouped = new Dictionary<string, List<AirportRunwayEnd>>(StringComparer.OrdinalIgnoreCase);
        var loaded = 0;
        foreach (var row in rows.Skip(1))
        {
            var ident = Field(row, header, "airport_ident").Trim().ToUpperInvariant();
            if (ident.Length == 0 || Field(row, header, "closed").Trim() == "1") continue;
            foreach (var (identKey, headingKey) in new[] { ("le_ident", "le_heading_degT"), ("he_ident", "he_heading_degT") })
            {
                var endIdent = Field(row, header, identKey).Trim().ToUpperInvariant();
                if (endIdent.Length == 0) continue;
                if (!double.TryParse(Field(row, header, headingKey).Trim(), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out var heading)) continue;
                if (!grouped.TryGetValue(ident, out var list))
                {
                    list = new List<AirportRunwayEnd>();
                    grouped[ident] = list;
                }

                list.Add(new AirportRunwayEnd
                {
                    AirportIdent = ident,
                    Ident = endIdent,
                    HeadingDegrees = heading
                });
                loaded++;
            }
        }

        foreach (var pair in grouped)
            _runways[pair.Key] = pair.Value;
        return loaded;
    }

    public static string InferRole(string? type, string? description)
    {
        var typeText = (type ?? string.Empty).Trim().ToLowerInvariant();
        var descText = (description ?? string.Empty).Trim().ToLowerInvariant();
        var text = $"{typeText} {descText}";
        var exact = typeText switch
        {
            "atis" or "awos" or "asos" => "ATIS",
            "gnd" => "Ground",
            "twr" => "Tower",
            "app" => "Approach",
            "dep" => "Departure",
            "del" or "cld" => "Clearance Delivery",
            "ctr" or "cntr" or "center" => "Center",
            "radio" or "unicom" or "ctaf" => "Unicom",
            _ => null
        };
        if (exact is not null) return exact;

        if (text.Contains("atis") || text.Contains("information") || text.Contains("awos") || text.Contains("asos")) return "ATIS";
        if (text.Contains("clearance") || text.Contains("delivery")) return "Clearance Delivery";
        if (text.Contains("ground") || text.Contains(" gnd")) return "Ground";
        if (text.Contains("tower") || text.Contains(" twr")) return "Tower";
        if (text.Contains("departure") || text.Contains(" dep")) return "Departure";
        if (text.Contains("approach") || text.Contains(" app")) return "Approach";
        if (text.Contains("center") || text.Contains("centre") || text.Contains(" ctr")) return "Center";
        if (text.Contains("unicom") || text.Contains("ctaf")) return "Unicom";
        return "ATC";
    }

    /// <summary>
    /// 机场频率合并：source=simulator 时先模拟器后第三方按 (role, frequency) 去重；
    /// 否则只用第三方；有频率且无 Center 时追加合成区调（默认 132.450，可配置）。
    /// </summary>
    public IReadOnlyList<AirportFrequencyEntry> GetAirportFrequencies(
        string? airportIdent,
        IReadOnlyList<AirportFrequencyEntry>? simulatorEntries = null,
        bool useSimulatorSource = false,
        double? configuredCenterFrequencyMHz = null,
        bool appendSyntheticCenter = true)
    {
        var ident = (airportIdent ?? string.Empty).Trim().ToUpperInvariant();
        if (ident.Length == 0) return Array.Empty<AirportFrequencyEntry>();
        var thirdParty = _frequencies.TryGetValue(ident, out var stored)
            ? stored.ToList()
            : new List<AirportFrequencyEntry>();

        List<AirportFrequencyEntry> merged = thirdParty;
        if (useSimulatorSource && simulatorEntries is { Count: > 0 })
        {
            merged = new List<AirportFrequencyEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in simulatorEntries.Concat(thirdParty))
            {
                var key = $"{entry.Role}\u001f{entry.FrequencyMHz.ToString("F3", CultureInfo.InvariantCulture)}";
                if (!seen.Add(key)) continue;
                merged.Add(entry);
            }
        }

        merged = merged
            .OrderBy(e => e.FrequencyMHz)
            .ThenBy(e => e.Label, StringComparer.Ordinal)
            .ToList();

        if (merged.Count == 0) return merged;
        if (merged.Any(e => string.Equals(e.Role, "Center", StringComparison.OrdinalIgnoreCase)))
            return merged;
        if (!appendSyntheticCenter) return merged;

        var center = configuredCenterFrequencyMHz ?? DefaultCenterFrequencyMHz;
        merged.Add(new AirportFrequencyEntry
        {
            Id = $"{ident}-area-center",
            AirportIdent = ident,
            Type = "CTR",
            Description = "Area Center",
            FrequencyMHz = center,
            Label = $"Area Center {center.ToString("F3", CultureInfo.InvariantCulture)}",
            Role = "Center",
            Synthetic = true
        });
        return merged
            .OrderBy(e => e.FrequencyMHz)
            .ThenBy(e => e.Label, StringComparer.Ordinal)
            .ToList();
    }

    public IReadOnlyDictionary<string, string> GetFrequencyMap(string? airportIdent)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in GetAirportFrequencies(airportIdent))
        {
            if (string.IsNullOrEmpty(entry.Role) || result.ContainsKey(entry.Role)) continue;
            result[entry.Role] = entry.FrequencyMHz.ToString("F3", CultureInfo.InvariantCulture);
        }

        return result;
    }

    public string GetAirportName(string? airportIdent)
    {
        var ident = (airportIdent ?? string.Empty).Trim().ToUpperInvariant();
        return _airports.TryGetValue(ident, out var airport) ? airport.Name : string.Empty;
    }

    public AirportPosition? GetAirportPosition(string? airportIdent)
    {
        var ident = (airportIdent ?? string.Empty).Trim().ToUpperInvariant();
        return _airports.TryGetValue(ident, out var airport) ? airport : null;
    }

    public string? GetNearestAirportIdent(double latitude, double longitude)
    {
        string? best = null;
        var bestDistance = double.MaxValue;
        foreach (var airport in _airports.Values)
        {
            var distance = DistanceNm(latitude, longitude, airport.Latitude, airport.Longitude);
            if (distance >= bestDistance) continue;
            best = airport.Ident;
            bestDistance = distance;
        }

        return best;
    }

    public IReadOnlyList<string> GetPreferredRunways(string? airportIdent, double? windDirectionDegrees = null, int limit = 2)
    {
        var ident = (airportIdent ?? string.Empty).Trim().ToUpperInvariant();
        if (!_runways.TryGetValue(ident, out var runways) || runways.Count == 0)
            return Array.Empty<string>();
        if (limit <= 0) return Array.Empty<string>();

        static double AngleDiff(double a, double b)
        {
            var delta = Math.Abs(a - b) % 360d;
            return Math.Min(delta, 360d - delta);
        }

        if (windDirectionDegrees is null)
        {
            var reference = runways[0].HeadingDegrees;
            var unique = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var runway in runways)
            {
                if (AngleDiff(runway.HeadingDegrees, reference) > 45) continue;
                if (seen.Add(runway.Ident)) unique.Add(runway.Ident);
            }

            return unique.Take(limit).ToList();
        }

        var wind = windDirectionDegrees.Value;
        var selected = new List<string>();
        var selectedSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var runway in runways.OrderBy(r => AngleDiff(r.HeadingDegrees, wind)))
        {
            if (AngleDiff(runway.HeadingDegrees, wind) > 90) continue;
            if (!selectedSeen.Add(runway.Ident)) continue;
            selected.Add(runway.Ident);
            if (selected.Count >= limit) break;
        }

        return selected;
    }

    public IReadOnlyList<NearbyAirport> GetNearbyAirports(
        double latitude,
        double longitude,
        int limit = 6,
        double radiusDegrees = 1.5)
    {
        if (limit <= 0) return Array.Empty<NearbyAirport>();
        var result = new List<NearbyAirport>();
        foreach (var airport in _airports.Values)
        {
            if (airport.Latitude < latitude - radiusDegrees || airport.Latitude > latitude + radiusDegrees) continue;
            if (airport.Longitude < longitude - radiusDegrees || airport.Longitude > longitude + radiusDegrees) continue;
            var frequencies = GetAirportFrequencies(airport.Ident);
            if (frequencies.Count == 0) continue;
            result.Add(new NearbyAirport
            {
                Ident = airport.Ident,
                Name = airport.Name,
                Latitude = airport.Latitude,
                Longitude = airport.Longitude,
                DistanceNm = Math.Round(DistanceNm(latitude, longitude, airport.Latitude, airport.Longitude), 1),
                Frequencies = frequencies
            });
        }

        return result.OrderBy(a => a.DistanceNm).Take(limit).ToList();
    }

    public static double DistanceNm(double lat1, double lon1, double lat2, double lon2)
    {
        const double radiusNm = 3440.065;
        static double Rad(double d) => d * Math.PI / 180d;
        var dLat = Rad(lat2) - Rad(lat1);
        var dLon = Rad(lon2) - Rad(lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return radiusNm * c;
    }

    private static Dictionary<string, int> Header(string[] row)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < row.Length; i++)
        {
            var name = row[i].Trim().TrimStart('\uFEFF');
            if (name.Length > 0 && !map.ContainsKey(name)) map[name] = i;
        }

        return map;
    }

    private static string Field(string[] row, Dictionary<string, int> header, string name) =>
        header.TryGetValue(name, out var index) && index < row.Length ? row[index] ?? string.Empty : string.Empty;

    private static List<string[]> ParseCsv(string? text)
    {
        var rows = new List<string[]>();
        if (string.IsNullOrEmpty(text)) return rows;
        var current = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                current.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\r')
            {
            }
            else if (c == '\n')
            {
                current.Add(field.ToString());
                field.Clear();
                if (current.Count > 1 || current[0].Length > 0)
                    rows.Add(current.ToArray());
                current.Clear();
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || current.Count > 0)
        {
            current.Add(field.ToString());
            if (current.Count > 1 || current[0].Length > 0)
                rows.Add(current.ToArray());
        }

        return rows;
    }
}
