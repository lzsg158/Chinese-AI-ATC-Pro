using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// In-memory, one-flight diagnostic evidence. The source of each observation
/// remains its existing simulator reader. This does not approve any record,
/// create a minimum altitude, write a package or persist data automatically.
/// </summary>
public sealed class HostDescentReviewWorkspace
{
    private sealed record Scope(Guid Process, ulong Generation, ulong Flight,
        string Session, ActiveFlightPlan Plan, string Hash);
    private Scope? _scope;
    private (DateTimeOffset ObservedAt, HostDescentProcedureReviewMaterial Value)? _procedure;
    private (DateTimeOffset ObservedAt, HostDescentTerrainResult Value)? _terrain;

    public void Track(Guid process, ulong generation, ulong flight, string session, ActiveFlightPlan plan)
    {
        if (Matches(process, generation, flight, session, plan)) return;
        Clear();
        if (process == Guid.Empty || generation == 0 || flight == 0 || string.IsNullOrWhiteSpace(session)
            || HostReviewedDescentCorridorSource.ComputePlanSha256(plan) is not { } hash)
            return;
        _scope = new(process, generation, flight, session, plan, hash);
    }

    public void Clear()
    {
        _scope = null;
        _procedure = null;
        _terrain = null;
    }

    private bool Matches(Guid process, ulong generation, ulong flight, string session, ActiveFlightPlan plan) =>
        _scope is { } scope && scope.Process == process && scope.Generation == generation
        && scope.Flight == flight && scope.Session == session && ReferenceEquals(scope.Plan, plan);

    public bool ObserveProcedure(Guid process, ulong generation, ulong flight, string session,
        ActiveFlightPlan plan, HostDescentProcedureReviewMaterial? result, DateTimeOffset now)
    {
        if (!Matches(process, generation, flight, session, plan)) return false;
        _procedure = null;
        if (result is null || result.PlanSha256 != _scope!.Hash || result.DestinationIcao != plan.Plan.DestinationIcao
            || now == default || now.Offset != TimeSpan.Zero)
            return false;
        _procedure = (now, result);
        return true;
    }

    public bool ObserveTerrain(Guid process, ulong generation, ulong flight, string session,
        ActiveFlightPlan plan, HostDescentTerrainResult? result, DateTimeOffset now)
    {
        if (!Matches(process, generation, flight, session, plan)) return false;
        _terrain = null;
        if (result is not { Available: true } || result.PlanSha256 != _scope!.Hash
            || now == default || now.Offset != TimeSpan.Zero)
            return false;
        var requestedPoints = HostLiveDescentTerrainReader.PlanPoints(plan);
        if (result.Samples.Count != requestedPoints.Count
            || result.Samples.Where((sample, i) => sample.Point != requestedPoints[i]
                || !double.IsFinite(sample.ElevationMetersAmsl)
                || sample.ElevationMetersAmsl is < -12000 or > 12000).Any())
            return false;
        _terrain = (now, result);
        return true;
    }

    /// <summary>Exportable observations only; no user account, callsign,
    /// session token, credential, path, or raw OFP. Null if no current evidence.</summary>
    public string? ExportJson(Guid process, ulong generation, ulong flight, string session,
        ActiveFlightPlan plan, DateTimeOffset now)
    {
        if (!Matches(process, generation, flight, session, plan)
            || now == default || now.Offset != TimeSpan.Zero
            || HostReviewedDescentCorridorSource.ComputePlanSha256(plan) != _scope!.Hash
            || (_procedure is null && _terrain is null)
            || (_procedure is { } p && now < p.ObservedAt)
            || (_terrain is { } t && now < t.ObservedAt))
            return null;
        // Keep timestamps and unknown/conflicting records explicit. These
        // are observations collected within this flight, not current safety
        // evidence, never consumed by HostReviewedDescentReleasePackage.
        return JsonSerializer.Serialize(new
        {
            schemaVersion = 1,
            classification = "simulation-observation-only",
            approvalStatus = "not-reviewed",
            exportedAtUtc = now,
            planSha256 = _scope.Hash,
            originIcao = plan.Plan.OriginIcao,
            destinationIcao = plan.Plan.DestinationIcao,
            procedure = _procedure is { } proc ? new
            {
                observedAtUtc = proc.ObservedAt,
                source = "MSFS2024_SIMCONNECT",
                path = proc.Value.Path,
                altitudeChecks = proc.Value.AltitudeChecks
            } : null,
            terrain = _terrain is { } terr ? new
            {
                observedAtUtc = terr.ObservedAt,
                source = "MSFS2024_COHERENT_PROFILE_CUT",
                sampling = "sparse-points-only-not-obstacle-or-continuous-corridor",
                samples = terr.Value.Samples
            } : null,
            limitations = new[] { "no-continuous-terrain-or-obstacle-review", "no-independent-procedure-approval",
                "no-aircraft-fms-or-traffic-clearance-proof", "not-an-authorization-package" }
        }, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        });
    }
}
