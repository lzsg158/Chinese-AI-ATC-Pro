using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>An operator-entered tuning request; the Bridge still validates it.</summary>
public sealed record HostRadioTuneRequest(RadioUnit Unit, int ExpectedKhz, int TargetKhz);

/// <summary>
/// Builds the expected/target channel pair for the Bridge TUNE command from
/// the latest radio telemetry. This only prepares a request: it does not
/// switch a frequency, prove the Bridge accepted it or replace the Bridge's
/// generation/freshness/readback checks. Unavailable, stale or malformed
/// radio samples are rejected rather than guessed.
/// </summary>
public static class HostRadioTuneRequestBuilder
{
    public const int MinimumKhz = 118000;
    public const int MaximumKhz = 136975;
    public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(2);

    public static bool TryBuild(
        BridgeRadioTelemetry? telemetry,
        RadioUnit unit,
        string? targetMhzText,
        DateTimeOffset nowUtc,
        out HostRadioTuneRequest? request,
        out string message)
    {
        request = null;
        if (unit is not (RadioUnit.COM1 or RadioUnit.COM2))
        {
            message = "仅 COM1 或 COM2 可发起活动频率调谐。";
            return false;
        }
        if (telemetry is null)
        {
            message = "尚未收到无线电遥测，不能调谐。";
            return false;
        }

        var state = unit == RadioUnit.COM1 ? telemetry.Com1 : telemetry.Com2;
        var observedAt = state.ObservedAt == default
            ? telemetry.ObservedAt
            : state.ObservedAt;
        if (observedAt == default || nowUtc < observedAt || nowUtc - observedAt > StaleAfter)
        {
            message = "无线电遥测缺失、过期或时间无效，不能调谐。";
            return false;
        }
        if (!state.IsAvailable || state.ActiveFrequencyMHz is not { } activeMhz)
        {
            message = "该电台当前活动频率不可用，不能调谐。";
            return false;
        }

        var expectedKhz = ConvertKhz(activeMhz, out var expectedIsExact);
        if (!expectedIsExact || expectedKhz is null
            || expectedKhz < MinimumKhz || expectedKhz > MaximumKhz || expectedKhz % 25 != 0)
        {
            message = "当前活动频率不构成可校验的 25 kHz 频率，不能调谐。";
            return false;
        }

        var text = targetMhzText?.Trim();
        if (string.IsNullOrEmpty(text)
            || !decimal.TryParse(text, NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var targetMhz))
        {
            message = "请输入以 MHz 为单位的目标频率，例如 118.025。";
            return false;
        }

        var targetKhz = ConvertKhz(targetMhz, out var targetIsExact);
        if (!targetIsExact || targetKhz is null
            || targetKhz < MinimumKhz || targetKhz > MaximumKhz || targetKhz % 25 != 0)
        {
            message = "目标频率须在 118.000–136.975 MHz 且为 25 kHz 间隔。";
            return false;
        }
        if (targetKhz == expectedKhz)
        {
            message = "目标频率与当前活动频率相同，未发送调谐请求。";
            return false;
        }

        request = new HostRadioTuneRequest(unit, expectedKhz.Value, targetKhz.Value);
        message = $"准备将 {unit} 从 {expectedKhz / 1000m:0.000} MHz 调到 {targetKhz / 1000m:0.000} MHz（等待 Bridge 校验与确认）。";
        return true;
    }

    private static int? ConvertKhz(decimal mhz, out bool isExact)
    {
        var khz = decimal.Round(mhz * 1000m, 0, MidpointRounding.AwayFromZero);
        isExact = khz * 1m == mhz * 1000m && khz >= 0m && khz <= int.MaxValue;
        return isExact ? (int)khz : null;
    }
}
