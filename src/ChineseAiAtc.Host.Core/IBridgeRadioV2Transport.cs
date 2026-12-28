using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// The smallest transport surface needed by the V2 radio controller. The
/// production implementation wraps one live Bridge child process; tests may
/// substitute a controllable bridge fixture without enabling a simulator.
/// </summary>
public interface IBridgeRadioV2Transport
{
    bool IsConnected { get; }
    Guid ProcessInstance { get; }
    long ConnectionGeneration { get; }
    long ControlEpoch { get; }
    BridgeTelemetryObservation? LatestTelemetry { get; }
    Task<BridgeRadioCommandResult> SendRadioCommandAsync(BridgeRadioCommandKind kind,
        RadioUnit unit, int expectedActiveKhz, int? expectedStandbyKhz,
        int? targetKhz, CancellationToken cancellationToken = default);
    Task<BridgeRadioSettlement?> WaitForRadioSettlementAsync(ulong id,
        CancellationToken cancellationToken = default);
}
