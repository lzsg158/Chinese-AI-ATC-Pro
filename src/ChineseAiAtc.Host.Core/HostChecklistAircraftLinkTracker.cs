using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Result of observing the current Bridge aircraft identity for the checklist.</summary>
public sealed record HostChecklistAircraftLinkUpdate(
    bool IsFirstObservation,
    bool IdentityChanged,
    bool IsAvailable,
    string? Title,
    ChecklistAircraftClass? LinkedClass,
    string Message);

/// <summary>
/// Tracks the current aircraft identity key (Bridge process, generation and title)
/// so the checklist console can reset confirmations after an aircraft change.
/// Operator links supply a class; the tracker never infers one from a title and
/// never treats a missing/stale title as a known aircraft.
/// </summary>
public sealed class HostChecklistAircraftLinkTracker
{
    private readonly HostChecklistAircraftLinkWorkspace _links;
    private string? _lastSourceKey;

    public HostChecklistAircraftLinkTracker(HostChecklistAircraftLinkWorkspace links)
    {
        _links = links ?? throw new ArgumentNullException(nameof(links));
    }

    public HostChecklistAircraftLinkUpdate Observe(BridgeAircraftIdentity identity)
    {
        if (identity is null)
            throw new ArgumentNullException(nameof(identity));

        var first = _lastSourceKey is null;
        var changed = first || !string.Equals(_lastSourceKey, identity.SourceKey, StringComparison.Ordinal);
        _lastSourceKey = identity.SourceKey;
        if (!identity.IsAvailable)
        {
            return new HostChecklistAircraftLinkUpdate(
                first, changed, false, null, null,
                "当前没有可用机模身份（遥测缺失、过期或格式非法）；不猜测机型，请人工确认检查单类别。");
        }

        var linked = _links.Find(identity.Title);
        var message = linked is { } value
            ? $"当前机模：{identity.Title}；操作员已声明检查单类别：{CopilotChecklistLibrary.GetAircraftClassLabel(value)}。"
            : $"当前机模：{identity.Title}；尚未配置检查单联动，请人工选择类别并绑定（不根据标题猜测）。";
        return new HostChecklistAircraftLinkUpdate(
            first, changed, true, identity.Title, linked, message);
    }

    public void Reset()
    {
        _lastSourceKey = null;
    }
}
