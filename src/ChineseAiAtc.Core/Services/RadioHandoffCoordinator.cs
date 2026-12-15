using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Coordinates catalogue routes, standby tuning and active-frequency verification.
/// This service is adapter-driven; it does not implement simulator radio I/O itself.
/// </summary>
public sealed class RadioHandoffCoordinator
{
    private readonly FrequencyPlanCatalog _catalog;
    private readonly IRadioController _radio;

    public RadioHandoffCoordinator(FrequencyPlanCatalog catalog, IRadioController radio)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _radio = radio ?? throw new ArgumentNullException(nameof(radio));
    }

    public async Task<ControllerHandoffResult> PrepareHandoffAsync(
        AtcSession session,
        string fromPositionId,
        string targetPositionId,
        bool automaticallyActivateStandby,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (!_catalog.IsHandoffAllowed(fromPositionId, targetPositionId))
            return Result(session, ControllerHandoffStatus.WrongTarget, "频率目录中不存在这条席位交接路线。");

        var source = _catalog.FindPosition(fromPositionId);
        var target = _catalog.FindPosition(targetPositionId);

        if (source is null || !source.IsEnabled || source.Station != session.ActiveStation)
            return Result(session, ControllerHandoffStatus.WrongTarget, "交接路线起始席位不是当前活动管制席位，或起始席位已停用。");

        if (target is null || !target.IsEnabled || target.Station == AtcStation.Unknown)
            return Result(session, ControllerHandoffStatus.FrequencyNotConfigured, "目标席位不存在、已停用或无法映射到管制席位。");

        var sourceRadioUnit = source.Frequency.RadioUnit;
        var targetRadioUnit = target.Frequency.RadioUnit;

        if (!FrequencyPlanValidator.IsValidFrequencyAssignment(source.Frequency, out var sourceValidationError)
            || !source.Frequency.Enabled
            || sourceRadioUnit is null)
            return Result(session, ControllerHandoffStatus.FrequencyNotConfigured, $"当前席位频率不可用：{sourceValidationError}");

        if (!FrequencyPlanValidator.IsValidFrequencyAssignment(target.Frequency, out var validationError)
            || !target.Frequency.Enabled
            || targetRadioUnit is null)
            return Result(session, ControllerHandoffStatus.FrequencyNotConfigured, $"目标席位频率不可用：{validationError}");

        if (sourceRadioUnit != targetRadioUnit)
            return Result(session, ControllerHandoffStatus.RadioUnitMismatch, "当前席位与目标席位配置在不同 COM 设备；本阶段只支持同一 COM 上的席位交接。");

        var begin = session.TryBeginControllerHandoff(target.Station, target.Frequency);
        if (begin.Status != ControllerHandoffStatus.PendingRadioVerification)
            return begin;

        var radioUnit = targetRadioUnit.Value;
        RadioState state;
        try
        {
            state = await _radio.ReadStateAsync(radioUnit, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return Result(session, ControllerHandoffStatus.RadioUnavailable, "读取 COM 电台状态时发生适配器异常；活动席位未改变，交接保持待确认。");
        }

        if (!state.IsAvailable)
            return Result(session, ControllerHandoffStatus.RadioUnavailable, "无法读取目标 COM 电台；交接保持待确认状态。");

        if (state.RadioUnit != radioUnit)
            return Result(session, ControllerHandoffStatus.RadioUnitMismatch, "无线电适配器返回的 COM 设备与目标席位不一致。");

        if (!IsFreshObservation(state.ObservedAt))
            return Result(session, ControllerHandoffStatus.StaleRadioState, "无线电状态观测已过期；请重新读取 COM 状态。");

        if (state.ActiveFrequencyMHz == target.Frequency.FrequencyMHz)
            return session.TryConfirmControllerHandoff(target.Station, state);

        if (state.ActiveFrequencyMHz != source.Frequency.FrequencyMHz)
            return Result(session, ControllerHandoffStatus.FrequencyMismatch, $"当前活动频率与起始席位 {source.DisplayName} 的目录频率不一致。");

        if (state.StandbyFrequencyMHz != target.Frequency.FrequencyMHz)
        {
            RadioOperationResult tuneResult;
            try
            {
                tuneResult = await _radio.TuneStandbyAsync(
                    radioUnit,
                    target.Frequency.FrequencyMHz,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return Result(session, ControllerHandoffStatus.RadioTuneFailed, "写入 COM 备用频率时发生适配器异常；活动席位未改变，交接保持待确认。");
            }

            if (!tuneResult.IsSuccess)
                return Result(session, ControllerHandoffStatus.RadioTuneFailed, $"目标频率写入备用频率失败：{tuneResult.Message}");

            try
            {
                state = await _radio.ReadStateAsync(radioUnit, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                return Result(session, ControllerHandoffStatus.RadioUnavailable, "写入备用频率后读取 COM 状态时发生适配器异常；活动席位未改变，交接保持待确认。");
            }

            if (!state.IsAvailable)
                return Result(session, ControllerHandoffStatus.RadioUnavailable, "写入备用频率后无法重新读取 COM 电台状态。");
            if (state.RadioUnit != radioUnit)
                return Result(session, ControllerHandoffStatus.RadioUnitMismatch, "备用频率写入后的 COM 设备与目标不一致。");
            if (!IsFreshObservation(state.ObservedAt))
                return Result(session, ControllerHandoffStatus.StaleRadioState, "备用频率写入后的无线电状态观测已过期。");
            if (state.StandbyFrequencyMHz != target.Frequency.FrequencyMHz)
                return Result(session, ControllerHandoffStatus.RadioTuneFailed, "适配器报告调谐成功，但备用频率回读与目标不一致。");
            if (state.ActiveFrequencyMHz == target.Frequency.FrequencyMHz)
                return session.TryConfirmControllerHandoff(target.Station, state);
            if (state.ActiveFrequencyMHz != source.Frequency.FrequencyMHz)
                return Result(session, ControllerHandoffStatus.FrequencyMismatch, "备用频率调谐期间活动频率意外变化，交接未完成。");
        }

        if (state.ActiveFrequencyMHz == target.Frequency.FrequencyMHz)
            return session.TryConfirmControllerHandoff(target.Station, state);

        if (state.ActiveFrequencyMHz != source.Frequency.FrequencyMHz)
            return Result(session, ControllerHandoffStatus.FrequencyMismatch, "切换前活动频率与当前席位目录频率不一致。");


        if (!automaticallyActivateStandby)
            return Result(
                session,
                ControllerHandoffStatus.PendingRadioVerification,
                $"目标频率 {target.Frequency.FrequencyMHz:0.000} MHz 已准备到 {radioUnit} 备用频率；手动切换为活动频率后再核验。");

        RadioOperationResult activateResult;
        try
        {
            activateResult = await _radio.ActivateStandbyAsync(radioUnit, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return Result(session, ControllerHandoffStatus.RadioTuneFailed, "切换 COM 活动频率时发生适配器异常；逻辑席位未改变，交接保持待确认。");
        }

        if (!activateResult.IsSuccess)
            return Result(session, ControllerHandoffStatus.RadioTuneFailed, $"备用频率已准备，但切换为活动频率失败：{activateResult.Message}");

        RadioState verifiedState;
        try
        {
            verifiedState = await _radio.ReadStateAsync(radioUnit, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return Result(session, ControllerHandoffStatus.RadioUnavailable, "切换频率后核验活动 COM 状态时发生适配器异常；逻辑席位未改变，交接保持待确认。");
        }

        return session.TryConfirmControllerHandoff(target.Station, verifiedState);
    }

    public async Task<ControllerHandoffResult> VerifyPendingHandoffAsync(
        AtcSession session,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);

        var pendingStation = session.PendingHandoffStation;
        var pendingFrequency = session.PendingHandoffFrequency;
        var pendingRadioUnit = pendingFrequency?.RadioUnit;
        if (pendingStation is null || pendingRadioUnit is null)
            return Result(session, ControllerHandoffStatus.NoPendingHandoff, "当前没有具备频率信息的待确认交接。");

        RadioState state;
        try
        {
            state = await _radio.ReadStateAsync(
                pendingRadioUnit.Value,
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return Result(session, ControllerHandoffStatus.RadioUnavailable, "读取待确认 COM 状态时发生适配器异常；逻辑席位保持不变。");
        }

        return session.TryConfirmControllerHandoff(pendingStation.Value, state);
    }

    private static bool IsFreshObservation(DateTimeOffset observedAt)
    {
        var now = DateTimeOffset.UtcNow;
        return observedAt != default
            && observedAt <= now.AddSeconds(1)
            && now - observedAt <= TimeSpan.FromSeconds(10);
    }

    private static ControllerHandoffResult Result(
        AtcSession session,
        ControllerHandoffStatus status,
        string message) =>
        new()
        {
            Status = status,
            ActiveStation = session.ActiveStation,
            ExpectedNextStation = session.ExpectedNextStation,
            PendingStation = session.PendingHandoffStation,
            TargetFrequencyMHz = session.PendingHandoffFrequency?.FrequencyMHz,
            RadioUnit = session.PendingHandoffFrequency?.RadioUnit,
            Message = message
        };
}
