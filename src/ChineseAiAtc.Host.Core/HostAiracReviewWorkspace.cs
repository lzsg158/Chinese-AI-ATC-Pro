using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>Holds one operator-provided AIRAC evidence review against a specific
/// OFP preview. Only the deterministic evaluator decides compatibility; this
/// workspace never invents evidence, activates a plan or changes COM/ATC state.</summary>
public sealed class HostAiracReviewWorkspace
{
    private readonly HostFlightPlanCoordinator _coordinator;
    private readonly Dictionary<string, string> _confirmed = new(StringComparer.Ordinal);
    private string? _key;
    private HostFlightPlanResult? _preview;
    private AiracCompatibilityRequest? _request;
    public HostFlightPlanResult? Preview => _preview;
    public AiracCompatibilityRequest? Request => _request;
    public HostFlightPlanResult? Result { get; private set; }
    public IReadOnlyDictionary<string, string> Confirmed =>
        new Dictionary<string, string>(_confirmed, StringComparer.Ordinal);
    public IReadOnlyList<AiracPendingConfirmation> PendingConfirmations =>
        Result?.Airac?.PendingConfirmations ?? [];

    public HostAiracReviewWorkspace(HostFlightPlanCoordinator coordinator)
    {
        ArgumentNullException.ThrowIfNull(coordinator);
        _coordinator = coordinator;
    }

    /// <summary>Start a fresh review. Any caller-supplied confirmations are discarded;
    /// every substitute must be explicitly confirmed through <see cref="Confirm"/>.</summary>
    public HostFlightPlanResult Review(string? aircraftKey, HostFlightPlanResult? preview,
        AiracCompatibilityRequest? request)
    {
        _key = aircraftKey;
        _preview = preview;
        _request = request is null ? null : request with
        {
            PilotConfirmedSubstitutes = null,
            // Bind procedure checks to the selected preview, never to evidence-only names.
            RequestedSid = preview?.Plan?.Sid,
            RequestedStar = preview?.Plan?.Star
        };
        _confirmed.Clear();
        return Recompute();
    }

    /// <summary>Confirm the resolved target for one pending original waypoint.</summary>
    public HostFlightPlanResult Confirm(string? originalWaypoint, string? selectedWaypoint)
    {
        if (_key is null || _preview is null || _request is null || Result?.Airac is null)
            return Rejected("没有可确认的 AIRAC 替代；请先完成一次证据复核。");
        var pending = PendingConfirmations.FirstOrDefault(p =>
            string.Equals(p.OriginalWaypoint, originalWaypoint, StringComparison.Ordinal));
        if (pending is null)
            return Rejected("该航点不在待确认列表中，未应用确认。");
        if (!string.Equals(pending.ResolvedWaypoint, selectedWaypoint, StringComparison.Ordinal)
            || !pending.Candidates.Contains(selectedWaypoint!, StringComparer.Ordinal))
            return Rejected("只能确认已核验的目标航点；未应用确认。");
        if (_confirmed.Count >= 256)
            return Rejected("待确认替代数量超出限制，未应用确认。");
        var previous = new Dictionary<string, string>(_confirmed, StringComparer.Ordinal);
        _confirmed[pending.OriginalWaypoint] = pending.ResolvedWaypoint;
        var result = Recompute();
        if (result.Airac is null)
        {
            _confirmed.Clear();
            foreach (var pair in previous) _confirmed[pair.Key] = pair.Value;
        }
        return result;
    }

    /// <summary>Clear all confirmations and re-evaluate the same evidence.</summary>
    public HostFlightPlanResult Reset()
    {
        if (_key is null || _preview is null || _request is null)
            return Rejected("没有可重新判定的 AIRAC 证据。");
        _confirmed.Clear();
        return Recompute();
    }

    private HostFlightPlanResult Recompute()
    {
        if (_key is null || _preview is null || _request is null)
            return Rejected("AIRAC 证据或 OFP 预览缺失。");
        var result = _coordinator.CheckPreviewAirac(_key, _preview, _request with
        {
            PilotConfirmedSubstitutes = _confirmed.ToDictionary(pair => pair.Key, pair => (string?)pair.Value, StringComparer.Ordinal)
        });
        if (result.Airac is null)
        {
            // Preview/evidence binding failed (session changed, preview stale, navlog mismatch).
            // Do not keep allowing confirmations against a broken baseline.
            _preview = null;
            _request = null;
            _confirmed.Clear();
        }
        Result = result;
        return result;
    }

    private static HostFlightPlanResult Rejected(string message) => new()
    {
        Status = HostFlightPlanStatus.Rejected,
        Message = message
    };
}

public sealed record HostAiracEvidenceFileResult
{
    public AiracCompatibilityRequest? Request { get; init; }
    public string Message { get; init; } = string.Empty;
    public bool IsLoaded => Request is not null;
}

/// <summary>Reads an operator-supplied AIRAC evidence JSON file. The project does
/// not verify the provenance or navigation truth of the evidence; the evaluator
/// still validates its internal consistency and never treats a file as adapter proof.</summary>
public static class HostAiracEvidenceFile
{
    public const int MaximumBytes = 262_144;

    public static HostAiracEvidenceFileResult Load(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return Fail("未选择 AIRAC 证据文件。");
        try
        {
            var info = new FileInfo(filePath);
            if (!info.Exists) return Fail("AIRAC 证据文件不存在。");
            if (info.Length > MaximumBytes) return Fail("AIRAC 证据文件超过大小限制，未读取。");
            using var stream = File.OpenRead(filePath);
            var options = new System.Text.Json.JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                MaxDepth = 32,
                UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
            };
            var request = System.Text.Json.JsonSerializer.Deserialize<AiracCompatibilityRequest>(stream, options);
            return request is null
                ? Fail("AIRAC 证据文件内容为空或格式无效。")
                : new() { Request = request, Message = "已读取操作员提供的 AIRAC 证据文件；来源真实性未验证。" };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or System.Text.Json.JsonException or NotSupportedException or ArgumentException
            or System.Security.SecurityException)
        {
            return Fail("AIRAC 证据文件读取失败或格式无效；未应用任何证据。");
        }
    }

    private static HostAiracEvidenceFileResult Fail(string message) => new() { Message = message };
}
