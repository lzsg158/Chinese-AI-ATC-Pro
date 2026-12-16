namespace ChineseAiAtc.Core.Services;

public sealed record RouteCoverageBatchRow(
    int Index, string RouteKey, bool IsReady, IReadOnlyList<string> Diagnostics);

public sealed record RouteCoverageBatchReport(
    bool IsComplete, int ExpectedCount, int ReadyCount, int BlockedCount,
    IReadOnlyList<RouteCoverageBatchRow> Rows, IReadOnlyList<string> Diagnostics);

/// <summary>
/// Offline audit of an independently supplied publication list, never a clearance.
/// The denominator is the requested list, not the routes found in the catalogue.
/// A nonempty passing batch covers only those versions, not all airport pairs.
/// </summary>
public static class RouteCoverageBatchAudit
{
    public const int MaxRoutes = 128;

    public static RouteCoverageBatchReport Audit(
        IReadOnlyList<RoutePlan?>? routes, ReviewedRouteCatalog? catalog,
        ReadOnlyMemory<byte> channelBytes, string? expectedChannelsSha256)
    {
        if (routes is null || routes.Count == 0)
            return new(false, 0, 0, 0, [], Array.AsReadOnly(new[]
                { "EMPTY_BATCH: 未提供应覆盖的航线清单，不能判定覆盖完整。" }));

        var count = routes.Count;
        if (count > MaxRoutes)
            return new(false, count, 0, count, [], Array.AsReadOnly(new[]
                { $"BATCH_LIMIT: 单批最多 {MaxRoutes} 条航线，本批未检查任何航线。" }));

        // Snapshot caller-owned inputs. Never read a different leg list between
        // duplicate detection and preview, or a different channel file per route.
        ReadOnlyMemory<byte> channels = channelBytes.Length <= ReviewedRouteCatalog.MaxBytes
            ? channelBytes.ToArray() : ReadOnlyMemory<byte>.Empty;
        var plans = new RoutePlan?[count];
        var keys = new string[count];
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            var route = routes[i];
            plans[i] = route?.Legs is null ? null :
                route with { Legs = Array.AsReadOnly(route.Legs.ToArray()) };
            var key = keys[i] = RouteCoverageValidator.GetRouteKey(plans[i]);
            if (key.Length != 0)
                occurrences[key] = occurrences.GetValueOrDefault(key) + 1;
        }

        var rows = new RouteCoverageBatchRow[count];
        var ready = 0;
        for (var i = 0; i < count; i++)
        {
            var key = keys[i];
            if (key.Length == 0)
            {
                var errors = new List<string> { "INVALID_ROUTE: 航线无效，无法确定唯一版本。" };
                if (catalog is not null)
                    errors.AddRange(catalog.Check(plans[i]).Diagnostics);
                rows[i] = new(i, key, false, errors.AsReadOnly());
                continue;
            }
            if (occurrences[key] > 1)
            {
                rows[i] = new(i, key, false, Array.AsReadOnly(new[]
                    { $"DUPLICATE_ROUTE: 同一航线版本在本批出现 {occurrences[key]} 次，均不计入已覆盖。" }));
                continue;
            }

            var preview = RoutePreviewService.Preview(plans[i], catalog, channels, expectedChannelsSha256);
            rows[i] = new(i, key, preview.IsReady, Array.AsReadOnly(preview.Diagnostics.ToArray()));
            if (preview.IsReady)
                ready++;
        }

        var blocked = count - ready;
        return new(blocked == 0, count, ready, blocked, Array.AsReadOnly(rows),
            blocked == 0 ? Array.Empty<string>() : Array.AsReadOnly(new[]
                { $"BATCH_BLOCKED: {blocked} 条航线未通过，详见各行诊断。" }));
    }
}
