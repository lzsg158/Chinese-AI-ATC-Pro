using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// One ground-map label candidate in screen space (DIPs, origin at the
/// label's top-left). Higher <see cref="Priority"/> wins when labels
/// overlap. Width/height are the caller's measured text size; the
/// declutter never guesses text extents.
/// </summary>
public sealed record GroundMapLabelCandidate
{
    public string? LabelId { get; init; }
    public string? Text { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public int Priority { get; init; }
}

public sealed record GroundMapLabelDeclutterOptions
{
    /// <summary>Spatial grid cell size in DIPs used to index placed labels.</summary>
    public double GridCellSize { get; init; } = 64;
    /// <summary>Extra clearance kept around each placed label, DIPs per side.</summary>
    public double Padding { get; init; } = 2;
    /// <summary>Hard cap on visible labels; excess candidates are suppressed, not an error.</summary>
    public int MaxLabels { get; init; } = 400;
}

public sealed record GroundMapLabelDeclutterResult
{
    public AirportMapStatus Status { get; init; }
    public bool IsAccepted => Status == AirportMapStatus.Accepted;
    /// <summary>Visible labels in placement order (priority descending, id ascending).</summary>
    public IReadOnlyList<GroundMapLabelCandidate> Visible { get; init; } = [];
    /// <summary>Suppressed label ids in the order they were considered.</summary>
    public IReadOnlyList<string> SuppressedLabelIds { get; init; } = [];
    public IReadOnlyList<AirportMapIssue> Issues { get; init; } = [];
}

/// <summary>
/// PC-05 offline: deterministic ground-map label de-overlap. Candidates
/// are considered by priority (descending) with label id (ordinal
/// ascending) as the total-order tie-break, so the result never depends
/// on input order. A candidate is suppressed when its rectangle
/// (expanded by padding) intersects an already placed label; a uniform
/// grid indexes placed rectangles so dense maps stay cheap. Touching
/// edges do not count as overlap. Fail-closed: any illegal candidate
/// or option rejects the whole batch instead of silently dropping the
/// bad label and rendering a partial, misleading set.
/// </summary>
public static class AirportGroundLabelDeclutter
{
    private const int MaxCandidates = 100_000;

    public static GroundMapLabelDeclutterResult Select(
        IReadOnlyList<GroundMapLabelCandidate?>? candidates,
        GroundMapLabelDeclutterOptions? options = null)
    {
        var opts = options ?? new GroundMapLabelDeclutterOptions();
        if (!double.IsFinite(opts.GridCellSize) || opts.GridCellSize <= 0 || opts.GridCellSize > 10_000
            || !double.IsFinite(opts.Padding) || opts.Padding < 0 || opts.Padding > 1_000
            || opts.MaxLabels is < 1 or > MaxCandidates)
            return Reject("LABEL_OPTIONS_INVALID", "地面图标签去重选项非法，未生成标签集。");
        if (candidates is null || candidates.Count > MaxCandidates)
            return Reject("LABEL_CANDIDATES_MISSING", "地面图标签候选缺失或过多，未生成标签集。");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var candidate in candidates)
        {
            if (candidate is null || string.IsNullOrWhiteSpace(candidate.LabelId)
                || string.IsNullOrWhiteSpace(candidate.Text)
                || !double.IsFinite(candidate.X) || Math.Abs(candidate.X) > 10_000_000
                || !double.IsFinite(candidate.Y) || Math.Abs(candidate.Y) > 10_000_000
                || !double.IsFinite(candidate.Width) || candidate.Width <= 0 || candidate.Width > 100_000
                || !double.IsFinite(candidate.Height) || candidate.Height <= 0 || candidate.Height > 100_000
                || CellCount(candidate, opts) > 16_384
                || !ids.Add(candidate.LabelId.Trim()))
                return Reject("LABEL_CANDIDATE_INVALID",
                    "地面图标签候选非法、重名或尺寸缺失，整批拒绝，不部分渲染。");
        }

        var ordered = candidates
            .Select(c => c!)
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.LabelId!.Trim(), StringComparer.Ordinal)
            .ToArray();

        var grid = new Dictionary<(long, long), List<GroundMapLabelCandidate>>();
        var visible = new List<GroundMapLabelCandidate>();
        var suppressed = new List<string>();
        foreach (var candidate in ordered)
        {
            if (visible.Count >= opts.MaxLabels || OverlapsPlaced(candidate, opts, grid))
            {
                suppressed.Add(candidate.LabelId!.Trim());
                continue;
            }
            visible.Add(candidate);
            foreach (var cell in Cells(candidate, opts))
            {
                if (!grid.TryGetValue(cell, out var bucket))
                    grid[cell] = bucket = [];
                bucket.Add(candidate);
            }
        }

        return new GroundMapLabelDeclutterResult
        {
            Status = AirportMapStatus.Accepted,
            Visible = visible,
            SuppressedLabelIds = suppressed
        };
    }

    private static bool OverlapsPlaced(GroundMapLabelCandidate candidate,
        GroundMapLabelDeclutterOptions opts,
        Dictionary<(long, long), List<GroundMapLabelCandidate>> grid)
    {
        var seen = new HashSet<GroundMapLabelCandidate>();
        foreach (var cell in Cells(candidate, opts))
        {
            if (!grid.TryGetValue(cell, out var bucket))
                continue;
            foreach (var placed in bucket)
            {
                if (seen.Add(placed) && Intersects(candidate, placed, opts.Padding))
                    return true;
            }
        }
        return false;
    }

    // Strict intersection of padding-expanded rectangles; shared edges pass.
    private static bool Intersects(GroundMapLabelCandidate a, GroundMapLabelCandidate b, double padding) =>
        a.X - padding < b.X + b.Width + padding
        && b.X - padding < a.X + a.Width + padding
        && a.Y - padding < b.Y + b.Height + padding
        && b.Y - padding < a.Y + a.Height + padding;

    private static IEnumerable<(long, long)> Cells(
        GroundMapLabelCandidate candidate, GroundMapLabelDeclutterOptions opts)
    {
        var minCellX = CellOf(candidate.X - opts.Padding, opts.GridCellSize);
        var maxCellX = CellOf(candidate.X + candidate.Width + opts.Padding, opts.GridCellSize);
        var minCellY = CellOf(candidate.Y - opts.Padding, opts.GridCellSize);
        var maxCellY = CellOf(candidate.Y + candidate.Height + opts.Padding, opts.GridCellSize);
        for (var x = minCellX; x <= maxCellX; x++)
            for (var y = minCellY; y <= maxCellY; y++)
                yield return (x, y);
    }

    private static long CellOf(double value, double cellSize) =>
        (long)Math.Floor(value / cellSize);

    // Bounds grid work per candidate; absurd extents reject the batch.
    private static double CellCount(GroundMapLabelCandidate candidate, GroundMapLabelDeclutterOptions opts) =>
        ((candidate.Width + 2 * opts.Padding) / opts.GridCellSize + 2)
        * ((candidate.Height + 2 * opts.Padding) / opts.GridCellSize + 2);

    private static GroundMapLabelDeclutterResult Reject(string code, string message) => new()
    {
        Status = AirportMapStatus.Rejected,
        Issues = [new AirportMapIssue(code, message)]
    };
}
