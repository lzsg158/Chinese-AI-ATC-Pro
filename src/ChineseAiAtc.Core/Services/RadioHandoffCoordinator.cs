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
            return Result(session, ControllerHandoffStatus.WrongTarget, Msg(session, "频率目录中不存在这条席位交接路线。", "This station handoff route does not exist in the frequency catalogue."));

        var source = _catalog.FindPosition(fromPositionId);
        var target = _catalog.FindPosition(targetPositionId);

        if (source is null || !source.IsEnabled || source.Station != session.ActiveStation)
            return Result(session, ControllerHandoffStatus.WrongTarget, Msg(session, "交接路线起始席位不是当前活动管制席位，或起始席位已停用。", "The handoff route source is not the active controller station, or it is disabled."));

        if (target is null || !target.IsEnabled || target.Station == AtcStation.Unknown)
            return Result(session, ControllerHandoffStatus.FrequencyNotConfigured, Msg(session, "目标席位不存在、已停用或无法映射到管制席位。", "The target position does not exist, is disabled, or cannot be mapped to a controller station."));

        var sourceRadioUnit = source.Frequency.RadioUnit;
        var targetRadioUnit = target.Frequency.RadioUnit;

        if (!FrequencyPlanValidator.IsValidFrequencyAssignment(source.Frequency, out var sourceValidationError)
            || !source.Frequency.Enabled
            || sourceRadioUnit is null)
            return Result(session, ControllerHandoffStatus.FrequencyNotConfigured, Msg(session, $"当前席位频率不可用：{sourceValidationError}", "The current station frequency is unavailable."));

        if (!FrequencyPlanValidator.IsValidFrequencyAssignment(target.Frequency, out var validationError)
            || !target.Frequency.Enabled
            || targetRadioUnit is null)
            return Result(session, ControllerHandoffStatus.FrequencyNotConfigured, Msg(session, $"目标席位频率不可用：{validationError}", "The target station frequency is unavailable."));

        if (sourceRadioUnit != targetRadioUnit)
            return Result(session, ControllerHandoffStatus.RadioUnitMismatch, Msg(session, "当前席位与目标席位配置在不同 COM 设备；本阶段只支持同一 COM 上的席位交接。", "Source and target positions use different COM units; only same-COM handoff is supported in this phase."));

        var begin = session.TryBeginControllerHandoff(target.Station, target.Frequency);
        if (begin.Status != ControllerHandoffStatus.PendingRadioVerification)
            return begin;

        var handoffId = session.PendingHandoffId;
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
            if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
                return HandoffChanged(session);
            return Result(session, ControllerHandoffStatus.RadioUnavailable, Msg(session, "读取 COM 电台状态时发生适配器异常；活动席位未改变，交接保持待确认。", "Adapter error while reading COM radio state; active station unchanged, handoff remains pending."));
        }

        if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
            return HandoffChanged(session);

        if (!state.IsAvailable)
            return Result(session, ControllerHandoffStatus.RadioUnavailable, Msg(session, "无法读取目标 COM 电台；交接保持待确认状态。", "Cannot read the target COM radio; handoff remains pending."));

        if (state.RadioUnit != radioUnit)
            return Result(session, ControllerHandoffStatus.RadioUnitMismatch, Msg(session, "无线电适配器返回的 COM 设备与目标席位不一致。", "The radio adapter returned a COM unit that does not match the target position."));

        if (!IsFreshObservation(state.ObservedAt))
            return Result(session, ControllerHandoffStatus.StaleRadioState, Msg(session, "无线电状态观测已过期；请重新读取 COM 状态。", "The radio state observation is stale; read the COM state again."));

        if (state.ActiveFrequencyMHz == target.Frequency.FrequencyMHz)
            return session.TryConfirmControllerHandoff(target.Station, state);

        if (state.ActiveFrequencyMHz != source.Frequency.FrequencyMHz)
            return Result(session, ControllerHandoffStatus.FrequencyMismatch, Msg(session, $"当前活动频率与起始席位 {source.DisplayName} 的目录频率不一致。", $"The active frequency does not match the catalogue frequency of source position {source.Id}."));

        if (state.StandbyFrequencyMHz != target.Frequency.FrequencyMHz)
        {
            if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
                return HandoffChanged(session);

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
                if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
                    return HandoffChanged(session);
                return Result(session, ControllerHandoffStatus.RadioTuneFailed, Msg(session, "写入 COM 备用频率时发生适配器异常；活动席位未改变，交接保持待确认。", "Adapter error while writing the COM standby frequency; active station unchanged, handoff remains pending."));
            }

            if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
                return HandoffChanged(session);

            if (!tuneResult.IsSuccess)
                return Result(session, ControllerHandoffStatus.RadioTuneFailed, Msg(session, $"目标频率写入备用频率失败：{tuneResult.Message}", "Writing the target frequency to standby failed."));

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
                if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
                    return HandoffChanged(session);
                return Result(session, ControllerHandoffStatus.RadioUnavailable, Msg(session, "写入备用频率后读取 COM 状态时发生适配器异常；活动席位未改变，交接保持待确认。", "Adapter error reading COM state after standby write; active station unchanged, handoff remains pending."));
            }

            if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
                return HandoffChanged(session);

            if (!state.IsAvailable)
                return Result(session, ControllerHandoffStatus.RadioUnavailable, Msg(session, "写入备用频率后无法重新读取 COM 电台状态。", "Cannot re-read COM radio state after standby write."));
            if (state.RadioUnit != radioUnit)
                return Result(session, ControllerHandoffStatus.RadioUnitMismatch, Msg(session, "备用频率写入后的 COM 设备与目标不一致。", "COM unit after standby write does not match the target."));
            if (!IsFreshObservation(state.ObservedAt))
                return Result(session, ControllerHandoffStatus.StaleRadioState, Msg(session, "备用频率写入后的无线电状态观测已过期。", "Radio state observation after standby write is stale."));
            if (state.StandbyFrequencyMHz != target.Frequency.FrequencyMHz)
                return Result(session, ControllerHandoffStatus.RadioTuneFailed, Msg(session, "适配器报告调谐成功，但备用频率回读与目标不一致。", "Adapter reported tuning success, but standby readback does not match the target."));
            if (state.ActiveFrequencyMHz == target.Frequency.FrequencyMHz)
                return session.TryConfirmControllerHandoff(target.Station, state);
            if (state.ActiveFrequencyMHz != source.Frequency.FrequencyMHz)
                return Result(session, ControllerHandoffStatus.FrequencyMismatch, Msg(session, "备用频率调谐期间活动频率意外变化，交接未完成。", "Active frequency changed unexpectedly during standby tuning; handoff not completed."));
        }

        if (state.ActiveFrequencyMHz == target.Frequency.FrequencyMHz)
            return session.TryConfirmControllerHandoff(target.Station, state);

        if (state.ActiveFrequencyMHz != source.Frequency.FrequencyMHz)
            return Result(session, ControllerHandoffStatus.FrequencyMismatch, Msg(session, "切换前活动频率与当前席位目录频率不一致。", "Active frequency before switching does not match the current station catalogue frequency."));


        if (!automaticallyActivateStandby)
            return Result(
                session,
                ControllerHandoffStatus.PendingRadioVerification,
                Msg(session, $"目标频率 {target.Frequency.FrequencyMHz:0.000} MHz 已准备到 {radioUnit} 备用频率；手动切换为活动频率后再核验。", $"Target frequency {target.Frequency.FrequencyMHz:0.000} MHz is ready on {radioUnit} standby; switch it to active manually, then verify."));

        if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
            return HandoffChanged(session);

        // Active-frequency transfer is a separate authorization from tuning
        // standby. In manual mode this method must never write the active
        // frequency before the session records a manual transfer authorization.
        if (!session.IsHandoffTransferAuthorized)
            return Result(
                session,
                ControllerHandoffStatus.AwaitingManualTransferAuthorization,
                Msg(session, "当前转频方式尚未授权自动切换活动频率；目标频率保留在备用，请按手动流程授权后再核验。", "Active-frequency transfer is not authorized in the current mode; the target remains on standby until manual transfer authorization is recorded."));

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
            if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
                return HandoffChanged(session);
            return Result(session, ControllerHandoffStatus.RadioTuneFailed, Msg(session, "切换 COM 活动频率时发生适配器异常；逻辑席位未改变，交接保持待确认。", "Adapter error while switching the active COM frequency; logical station unchanged, handoff remains pending."));
        }

        if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
            return HandoffChanged(session);

        if (!activateResult.IsSuccess)
            return Result(session, ControllerHandoffStatus.RadioTuneFailed, Msg(session, $"备用频率已准备，但切换为活动频率失败：{activateResult.Message}", "Standby frequency is ready, but switching it to active failed."));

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
            if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
                return HandoffChanged(session);
            return Result(session, ControllerHandoffStatus.RadioUnavailable, Msg(session, "切换频率后核验活动 COM 状态时发生适配器异常；逻辑席位未改变，交接保持待确认。", "Adapter error verifying active COM state after switching; logical station unchanged, handoff remains pending."));
        }

        if (!IsSamePendingHandoff(session, handoffId, target.Station, target.Frequency))
            return HandoffChanged(session);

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
        var pendingHandoffId = session.PendingHandoffId;
        if (pendingStation is null || pendingRadioUnit is null)
            return Result(session, ControllerHandoffStatus.NoPendingHandoff, Msg(session, "当前没有具备频率信息的待确认交接。", "No pending handoff with frequency information exists."));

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
            if (!IsSamePendingHandoff(session, pendingHandoffId, pendingStation.Value, pendingFrequency!))
                return HandoffChanged(session);
            return Result(session, ControllerHandoffStatus.RadioUnavailable, Msg(session, "读取待确认 COM 状态时发生适配器异常；逻辑席位保持不变。", "Adapter error reading pending COM state; logical station unchanged."));
        }

        if (!IsSamePendingHandoff(session, pendingHandoffId, pendingStation.Value, pendingFrequency!))
            return HandoffChanged(session);

        return session.TryConfirmControllerHandoff(pendingStation.Value, state);
    }

    private static bool IsSamePendingHandoff(
        AtcSession session,
        string? handoffId,
        AtcStation station,
        FrequencyAssignment frequency) =>
        !string.IsNullOrEmpty(handoffId)
        && session.PendingHandoffId == handoffId
        && session.PendingHandoffStation == station
        && session.PendingHandoffFrequency == frequency;

    private static ControllerHandoffResult HandoffChanged(AtcSession session) =>
        Result(session, ControllerHandoffStatus.NoPendingHandoff, Msg(session, "待确认的席位交接已变化或结束，本次操作未继续写入电台。", "The pending handoff changed or ended; no further radio write was performed."));

    private static bool IsFreshObservation(DateTimeOffset observedAt)
    {
        var now = DateTimeOffset.UtcNow;
        return observedAt != default
            && observedAt <= now.AddSeconds(1)
            && now - observedAt <= TimeSpan.FromSeconds(10);
    }

    private static string Msg(AtcSession session, string chinese, string english) =>
        session.PhraseologyLanguage == AtcPhraseologyLanguage.English
            ? english : chinese;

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
