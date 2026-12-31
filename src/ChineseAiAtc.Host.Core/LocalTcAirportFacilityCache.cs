// SPDX-License-Identifier: AGPL-3.0-or-later
// Adapted from LocalTC (duckiest428 and contributors), 217479b62e18241f15a4b31107f39654c029a858:
// src/localtc/airports/__init__.py, AirportCache.get/put; app.py, _cache_airports;
// sim_bridge/simconnect_source.py, _request_airport (skip duplicate in-flight retrievals).
// Adapted 2026-12-31: session-only bounded cache, no filesystem/scenery scanning;
// the existing native Bridge remains the sole source of simulator facilities.
namespace ChineseAiAtc.Host.Core;

/// <summary>One validated live facility response per airport shared by identity and all map views.
/// Do not keep old scenery across flight/connection generations; failed replies are never cached.</summary>
public sealed class LocalTcAirportFacilityCache
{
    private sealed record Entry(IReadOnlyList<string> Lines, DateTimeOffset FetchedUtc);
    private readonly object _gate = new();
    private readonly SemaphoreSlim _requests = new(1, 1);
    private readonly Dictionary<(string Path, string Ident), Entry> _airports = new();
    private readonly HostPc01BridgeFacilitySource.BridgeRunner _runner;
    private readonly Func<DateTimeOffset> _clock;
    private readonly TimeSpan _maxAge;
    private const int MaxAirports = 8;
    private long _generation;

    public LocalTcAirportFacilityCache(HostPc01BridgeFacilitySource.BridgeRunner? runner = null,
        Func<DateTimeOffset>? clock = null, TimeSpan? maxAge = null)
    {
        _runner = runner ?? HostAirportFacilityGeometryService.RunBridgeProcessAsync;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _maxAge = maxAge ?? TimeSpan.FromMinutes(2);
        if (_maxAge <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(maxAge));
    }

    public void Invalidate()
    {
        lock (_gate)
        {
            _generation++;
            _airports.Clear();
        }
    }

    public async Task<IReadOnlyList<string>> RunAsync(string bridgePath, IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Nearby lists are always fresh. Only the complete per-airport layout is shared.
        if (arguments.Count != 2 || arguments[0] != "--airport-facility")
            return await _runner(bridgePath, arguments, cancellationToken).ConfigureAwait(false);

        var ident = arguments[1].Trim().ToUpperInvariant();
        var key = (BridgePath: bridgePath, Ident: ident);
        long generation;
        lock (_gate) generation = _generation;
        // Each caller can cancel its own wait; a failed owner never publishes a partial entry.
        await _requests.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            lock (_gate)
            {
                EnsureCurrent(generation);
                var now = _clock();
                if (_airports.TryGetValue(key, out var entry) && now >= entry.FetchedUtc
                    && now - entry.FetchedUtc <= _maxAge)
                    return entry.Lines;
                _airports.Remove(key);
            }

            var lines = Array.AsReadOnly((await _runner(bridgePath, arguments, cancellationToken)
                .ConfigureAwait(false)).ToArray());
            cancellationToken.ThrowIfCancellationRequested();
            var fetched = _clock();
            // Reuse existing strict parsers. A correct identity with incomplete geometry may be
            // returned to the recognizer, but it is not cached as a reusable whole facility.
            var identity = HostPc01BridgeFacilitySource.ParseByIdentLines(lines, ident);
            var geometry = HostAirportFacilityGeometryService.ParseFacilityLines(lines, ident, fetched);
            lock (_gate)
            {
                EnsureCurrent(generation);
                cancellationToken.ThrowIfCancellationRequested();
                if (identity.IsComplete && geometry.Succeeded)
                {
                    if (_airports.Count >= MaxAirports)
                    {
                        var oldest = _airports.OrderBy(x => x.Value.FetchedUtc).First().Key;
                        _airports.Remove(oldest);
                    }
                    _airports[key] = new Entry(lines, fetched);
                }
            }
            return lines;
        }
        finally { _requests.Release(); }
    }

    private void EnsureCurrent(long generation)
    {
        if (generation != _generation)
            throw new InvalidOperationException("Bridge connection or flight changed during airport facility query.");
    }
}
