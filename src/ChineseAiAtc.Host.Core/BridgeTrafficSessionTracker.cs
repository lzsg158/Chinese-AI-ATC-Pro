using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Maps operator-promoted simulator traffic targets to ATC sessions. Only a target from
/// a complete traffic snapshot can be promoted, and a session key combines the Bridge
/// process instance with the Bridge-issued traffic token so strings and object IDs alone
/// are never used as the session identity.
/// Use this class on the host UI thread; HostSessionWorkspace is not thread-safe.
/// </summary>
public sealed class BridgeTrafficSessionTracker
{
    public const string AircraftKeyPrefix = "sim:traffic:";

    private readonly HostSessionWorkspace _workspace;
    private readonly Dictionary<string, OwnedTrafficSession> _owned = new(StringComparer.Ordinal);

    public BridgeTrafficSessionTracker(HostSessionWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        _workspace = workspace;
    }

    /// <summary>
    /// Creates a session only from a target present in a complete traffic snapshot.
    /// The operator supplies the initial controller station; this method never infers it.
    /// </summary>
    public AtcSessionRegistrationResult Promote(
        BridgeTrafficObservation traffic,
        BridgeTrafficTarget target,
        AtcStation initialStation)
    {
        ArgumentNullException.ThrowIfNull(traffic);
        ArgumentNullException.ThrowIfNull(target);

        if (!traffic.IsComplete)
            throw new InvalidOperationException("只有完整交通快照中的目标才能建立会话。");

        if (target.TrafficToken == 0
            || !traffic.Targets.Any(candidate =>
                candidate.TrafficToken == target.TrafficToken
                && candidate.ObjectId == target.ObjectId))
            throw new ArgumentException("交通目标不属于当前完整快照。", nameof(target));

        var callsign = ValidateCallsign(target.Callsign);
        var key = CreateSessionKey(traffic.ProcessInstance, target.TrafficToken);
        var result = _workspace.AddAircraft(key, callsign, initialStation);
        if (result.IsRegistered)
            _owned[key] = new OwnedTrafficSession(traffic.ProcessInstance, target.TrafficToken);

        return result;
    }

    /// <summary>
    /// Removes sessions for targets absent from a complete snapshot or from a different
    /// Bridge process. Incomplete snapshots and null observations never assert absence.
    /// This method never recreates sessions that the operator removed.
    /// </summary>
    public int Reconcile(BridgeTrafficObservation? traffic)
    {
        if (traffic is null || !traffic.IsComplete)
            return 0;

        var activeTokens = traffic.Targets
            .Select(target => target.TrafficToken)
            .Where(token => token != 0)
            .ToHashSet();
        var removed = 0;
        foreach (var pair in _owned.ToArray())
        {
            var sessionExists = _workspace.Sessions.Any(summary => summary.AircraftKey == pair.Key);
            if (pair.Value.ProcessInstance == traffic.ProcessInstance
                && activeTokens.Contains(pair.Value.TrafficToken))
            {
                if (!sessionExists)
                    _owned.Remove(pair.Key);
                continue;
            }

            if (_workspace.RemoveAircraft(pair.Key))
                removed++;
            _owned.Remove(pair.Key);
        }

        return removed;
    }

    public int Clear()
    {
        var removed = 0;
        foreach (var key in _owned.Keys.ToArray())
            if (_workspace.RemoveAircraft(key))
                removed++;

        _owned.Clear();
        return removed;
    }

    public static string CreateSessionKey(Guid processInstance, ulong trafficToken) =>
        $"{AircraftKeyPrefix}{processInstance:N}:{trafficToken}";

    private static string ValidateCallsign(string? callsign)
    {
        var value = callsign?.Trim();
        if (string.IsNullOrWhiteSpace(value)
            || value.Length > 32
            || string.Equals(value, "未知呼号", StringComparison.Ordinal)
            || !value.All(character => character is >= ' ' and <= '~'))
            throw new ArgumentException("交通目标呼号无效，不能建立会话。", nameof(callsign));

        return value;
    }

    private sealed record OwnedTrafficSession(Guid ProcessInstance, ulong TrafficToken);
}
