using ChineseAiAtc.Host.Core;

namespace ChineseAiAtc.Host;

/// <summary>UI-thread lifetime controller shared by the 2D and 3D windows.
/// Clears the previous airport before a new query and rejects stale results;
/// manual imports and close cancel in-flight work. Never scans the scenery.</summary>
internal sealed class LiveGroundMapLoader(
    Func<HostCurrentAirportObservation?> currentAirport,
    HostAirportFacilityGeometryService service,
    Action<HostAirportFacilityGeometryResult> publish) : IDisposable
{
    private CancellationTokenSource? request;
    private string? attempted;
    private DateTimeOffset retryAfter = DateTimeOffset.MaxValue;
    private bool manualMode;
    private bool disposed;

    public void PauseForImport()
    {
        manualMode = true;
        request?.Cancel();
        request = null;
    }

    private string? CurrentIdent()
    {
        var current = currentAirport();
        return current is { CanLoadFacilityMap: true } && !string.IsNullOrWhiteSpace(current.MatchedIcao)
            ? current.MatchedIcao.Trim().ToUpperInvariant() : null;
    }

    public async Task RefreshAsync(bool force = false)
    {
        if (disposed || (manualMode && !force)) return;
        if (force) manualMode = false;
        string? ident;
        try { ident = CurrentIdent(); }
        catch (Exception error)
        {
            HostFeatureDiagnostics.Record("地面图机场识别", error);
            return;
        }
        if (!force && string.Equals(attempted, ident, StringComparison.OrdinalIgnoreCase)
            && (request is not null || ident is null || DateTimeOffset.UtcNow < retryAfter)) return;
        attempted = ident;
        retryAfter = DateTimeOffset.MaxValue;
        request?.Cancel();
        var cancellation = new CancellationTokenSource();
        request = cancellation;
        try
        {
            publish(HostAirportFacilityGeometryResult.Failed("loading",
                ident is null ? "等待当前机场识别；识别后自动加载。" : $"正在加载 {ident} 的模拟器设施…", ident));
            if (ident is null) return;
            var result = await service.LoadAsync(ident, cancellation.Token);
            if (!disposed && !manualMode && !cancellation.IsCancellationRequested
                && ReferenceEquals(request, cancellation)
                && string.Equals(CurrentIdent(), ident, StringComparison.OrdinalIgnoreCase))
            {
                if (!result.Succeeded) retryAfter = DateTimeOffset.UtcNow.AddSeconds(15);
                publish(result);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (!disposed && !manualMode && ReferenceEquals(request, cancellation))
            {
                retryAfter = DateTimeOffset.UtcNow.AddSeconds(15);
                try { publish(HostAirportFacilityGeometryResult.Failed("map-error",
                    $"读取机场设施失败：{error.GetType().Name}（请重新加载）。", ident)); }
                catch (Exception displayError) { HostFeatureDiagnostics.Record("地面图错误显示", displayError); }
            }
            HostFeatureDiagnostics.Record("地面图设施加载", error);
        }
        finally
        {
            if (ReferenceEquals(request, cancellation)) request = null;
            cancellation.Dispose();
        }
    }

    public void Dispose()
    {
        disposed = true;
        request?.Cancel();
        request = null;
    }
}
