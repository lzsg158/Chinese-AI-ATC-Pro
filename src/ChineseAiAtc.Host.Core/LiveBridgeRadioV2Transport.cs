using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Production transport over the currently supervised Bridge child process.
/// Connection generation and control epoch are host-monotonic and advance on
/// a new process, a new Bridge generation, a disconnect, or a reconnect.
/// </summary>
public sealed class LiveBridgeRadioV2Transport : IBridgeRadioV2Transport
{
    private readonly Func<LiveAirportBridgeHost?> host;
    private readonly object gate = new();
    private bool connected;
    private Guid identity;
    private ulong rawGeneration;
    private long generation;
    private long epoch;

    public LiveBridgeRadioV2Transport(Func<LiveAirportBridgeHost?> host)
    {
        this.host = host ?? throw new ArgumentNullException(nameof(host));
    }

    private void RefreshLocked()
    {
        var current = host();
        var latest = current?.LatestTelemetry;
        var fresh = current is { IsConnected: true } && latest is not null
            && latest.CurrentAgeSeconds is >= 0 and <= 2.0 && latest.Generation > 0;
        if (!fresh)
        {
            connected = false;
            return;
        }

        var nextIdentity = current!.ProcessInstance;
        var nextRaw = latest!.Generation;
        var identityChanged = nextIdentity != identity || nextRaw != rawGeneration;
        if (generation == 0)
        {
            generation = 1;
            epoch = 1;
        }
        else if (!connected || identityChanged)
        {
            generation++;
            epoch++;
        }
        identity = nextIdentity;
        rawGeneration = nextRaw;
        connected = true;
    }

    public bool IsConnected
    {
        get { lock (gate) { RefreshLocked(); return connected; } }
    }

    public Guid ProcessInstance
    {
        get { lock (gate) { RefreshLocked(); return host()?.ProcessInstance ?? Guid.Empty; } }
    }

    public long ConnectionGeneration
    {
        get { lock (gate) { RefreshLocked(); return generation; } }
    }

    public long ControlEpoch
    {
        get { lock (gate) { RefreshLocked(); return epoch; } }
    }

    public BridgeTelemetryObservation? LatestTelemetry => host()?.LatestTelemetry;

    public async Task<BridgeRadioCommandResult> SendRadioCommandAsync(
        BridgeRadioCommandKind kind, RadioUnit unit, int expectedActiveKhz,
        int? expectedStandbyKhz, int? targetKhz, CancellationToken cancellationToken = default)
    {
        var current = host();
        if (current is null || !current.IsConnected || current.LatestTelemetry is not { } latest
            || latest.CurrentAgeSeconds is < 0 or > 2.0)
            return BridgeRadioCommandResult.Local("not_connected_or_stale");
        return await current.SendRadioCommandAsync(kind, unit, expectedActiveKhz,
            expectedStandbyKhz, targetKhz, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BridgeRadioSettlement?> WaitForRadioSettlementAsync(ulong id,
        CancellationToken cancellationToken = default)
    {
        var current = host();
        return current is null
            ? null
            : await current.WaitForRadioSettlementAsync(id, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>Single production source of the handoff connection generation/epoch.</summary>
public sealed class HostBridgeHandoffControlSource
{
    private readonly IBridgeRadioV2Transport transport;

    public HostBridgeHandoffControlSource(IBridgeRadioV2Transport transport)
    {
        this.transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    public HostHandoffControl Read()
    {
        var latest = transport.LatestTelemetry;
        var fresh = transport.IsConnected && latest is not null
            && latest.CurrentAgeSeconds is >= 0 and <= 2.0;
        return new HostHandoffControl(fresh, fresh ? transport.ConnectionGeneration : 0,
            fresh ? transport.ControlEpoch : 0);
    }
}
