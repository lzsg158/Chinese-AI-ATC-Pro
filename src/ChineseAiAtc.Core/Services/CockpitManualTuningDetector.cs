using System.Globalization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Detects cockpit manual frequency changes by comparing consecutive COM reports.
/// Callers must pass an expected active/standby value for changes caused by their
/// own radio commands; without an expectation any changed value is treated as a
/// manual change. The detector never tunes a radio, cancels a command or changes
/// a session; callers stop automatic work and re-read the device after a hit.
/// </summary>
public sealed class CockpitManualTuningDetector
{
    private readonly Dictionary<RadioUnit, RadioState> last = new();

    public CockpitManualTuningResult Observe(
        RadioState state,
        decimal? expectedActiveFrequencyMHz = null,
        decimal? expectedStandbyFrequencyMHz = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (state.ActiveFrequencyMHz is null || !state.IsAvailable)
        {
            last.Remove(state.RadioUnit);
            return new CockpitManualTuningResult
            {
                Unit = state.RadioUnit,
                Status = CockpitManualTuningStatus.Unavailable,
                ActiveFrequencyMHz = state.ActiveFrequencyMHz,
                StandbyFrequencyMHz = state.StandbyFrequencyMHz,
                ObservedAt = state.ObservedAt,
                Message = $"{state.RadioUnit} 活动频率不可用，手调检测基线已重置。"
            };
        }

        if (last.TryGetValue(state.RadioUnit, out var previous))
        {
            if (previous.ObservedAt != default && state.ObservedAt != default
                && state.ObservedAt <= previous.ObservedAt)
            {
                return new CockpitManualTuningResult
                {
                    Unit = state.RadioUnit,
                    Status = CockpitManualTuningStatus.StaleObservation,
                    PreviousActiveFrequencyMHz = previous.ActiveFrequencyMHz,
                    PreviousStandbyFrequencyMHz = previous.StandbyFrequencyMHz,
                    ActiveFrequencyMHz = state.ActiveFrequencyMHz,
                    StandbyFrequencyMHz = state.StandbyFrequencyMHz,
                    ObservedAt = state.ObservedAt,
                    Message = $"忽略 {state.RadioUnit} 过期或重复的无线电观测。"
                };
            }
        }

        last[state.RadioUnit] = state;

        if (previous is null)
        {
            return new CockpitManualTuningResult
            {
                Unit = state.RadioUnit,
                Status = CockpitManualTuningStatus.Baseline,
                ActiveFrequencyMHz = state.ActiveFrequencyMHz,
                StandbyFrequencyMHz = state.StandbyFrequencyMHz,
                ObservedAt = state.ObservedAt,
                Message = $"{state.RadioUnit} 手调检测基线：活动 {Format(state.ActiveFrequencyMHz)}，备用 {Format(state.StandbyFrequencyMHz)}。"
            };
        }

        var activeChanged = previous.ActiveFrequencyMHz is not null
            && state.ActiveFrequencyMHz is not null
            && previous.ActiveFrequencyMHz.Value != state.ActiveFrequencyMHz.Value;
        var standbyChanged = previous.StandbyFrequencyMHz is not null
            && state.StandbyFrequencyMHz is not null
            && previous.StandbyFrequencyMHz.Value != state.StandbyFrequencyMHz.Value;

        if (!activeChanged && !standbyChanged)
        {
            return new CockpitManualTuningResult
            {
                Unit = state.RadioUnit,
                Status = CockpitManualTuningStatus.Unchanged,
                PreviousActiveFrequencyMHz = previous.ActiveFrequencyMHz,
                PreviousStandbyFrequencyMHz = previous.StandbyFrequencyMHz,
                ActiveFrequencyMHz = state.ActiveFrequencyMHz,
                StandbyFrequencyMHz = state.StandbyFrequencyMHz,
                ObservedAt = state.ObservedAt
            };
        }

        var activeExpected = activeChanged
            && expectedActiveFrequencyMHz == state.ActiveFrequencyMHz;
        var standbyExpected = standbyChanged
            && expectedStandbyFrequencyMHz == state.StandbyFrequencyMHz;
        var manual = (activeChanged && !activeExpected)
            || (standbyChanged && !standbyExpected);

        var changes = new List<string>();
        if (activeChanged)
            changes.Add($"活动 {Format(previous.ActiveFrequencyMHz)} → {Format(state.ActiveFrequencyMHz)} MHz");
        if (standbyChanged)
            changes.Add($"备用 {Format(previous.StandbyFrequencyMHz)} → {Format(state.StandbyFrequencyMHz)} MHz");

        return new CockpitManualTuningResult
        {
            Unit = state.RadioUnit,
            Status = manual ? CockpitManualTuningStatus.ManualChange
                : CockpitManualTuningStatus.ExpectedChange,
            ActiveChanged = activeChanged,
            StandbyChanged = standbyChanged,
            ActiveMatchedExpectation = activeExpected,
            StandbyMatchedExpectation = standbyExpected,
            PreviousActiveFrequencyMHz = previous.ActiveFrequencyMHz,
            PreviousStandbyFrequencyMHz = previous.StandbyFrequencyMHz,
            ActiveFrequencyMHz = state.ActiveFrequencyMHz,
            StandbyFrequencyMHz = state.StandbyFrequencyMHz,
            ObservedAt = state.ObservedAt,
            Message = manual
                ? $"检测到驾驶舱手调 {state.RadioUnit}：{string.Join("；", changes)}。已改为人工确认，须重新读取设备状态后再继续交接。"
                : $"观测到 {state.RadioUnit} 预期频率变化：{string.Join("；", changes)}。"
        };
    }

    public void Forget(RadioUnit unit) => last.Remove(unit);

    public void Reset() => last.Clear();

    private static string Format(decimal? frequencyMHz) =>
        frequencyMHz is null
            ? "缺测"
            : frequencyMHz.Value.ToString("0.000", CultureInfo.InvariantCulture);
}
