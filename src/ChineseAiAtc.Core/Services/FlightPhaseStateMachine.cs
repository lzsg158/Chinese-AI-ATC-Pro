using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic flight-phase rules. This class does not infer phases from simulator telemetry;
/// a trusted telemetry adapter or an explicit operator action must request each transition.
/// </summary>
public sealed class FlightPhaseStateMachine
{
    public FlightPhaseTransitionResult TryTransition(
        FlightPhase currentPhase,
        FlightPhase expectedCurrentPhase,
        FlightPhase nextPhase)
    {
        if (currentPhase != expectedCurrentPhase)
        {
            return Result(
                currentPhase,
                nextPhase,
                FlightPhaseTransitionStatus.StaleState,
                $"阶段状态已变化：当前为 {currentPhase}，请求基于 {expectedCurrentPhase}，已拒绝过期转换。");
        }

        if (!Enum.IsDefined(nextPhase) || nextPhase == FlightPhase.Unknown)
        {
            return Result(
                currentPhase,
                nextPhase,
                FlightPhaseTransitionStatus.UnknownTarget,
                "目标飞行阶段无效。");
        }

        if (currentPhase == nextPhase)
        {
            return Result(
                currentPhase,
                nextPhase,
                FlightPhaseTransitionStatus.NoChange,
                "飞机已经处于请求的飞行阶段。");
        }

        if (!IsAllowedTransition(currentPhase, nextPhase))
        {
            return Result(
                currentPhase,
                nextPhase,
                FlightPhaseTransitionStatus.InvalidTransition,
                $"不允许从 {currentPhase} 直接转换到 {nextPhase}。");
        }

        return Result(
            currentPhase,
            nextPhase,
            FlightPhaseTransitionStatus.Accepted,
            $"飞行阶段已从 {currentPhase} 转换为 {nextPhase}。");
    }

    /// <summary>
    /// Returns the controller position responsible for the current phase.
    /// AtcSession compares this with the active controller to derive ExpectedNextStation.
    /// </summary>
    public AtcStation GetRequiredControllerStation(FlightPhase phase) => phase switch
    {
        FlightPhase.Parked or FlightPhase.Pushback or FlightPhase.Taxi => AtcStation.Ground,
        FlightPhase.Takeoff or FlightPhase.Landing => AtcStation.Tower,
        FlightPhase.Climb => AtcStation.Departure,
        FlightPhase.Cruise or FlightPhase.Descent => AtcStation.Center,
        FlightPhase.Approach or FlightPhase.GoAround => AtcStation.Approach,
        _ => AtcStation.Unknown
    };

    private static bool IsAllowedTransition(FlightPhase current, FlightPhase next) =>
        current switch
        {
            FlightPhase.Unknown => next == FlightPhase.Parked,

            FlightPhase.Parked =>
                next is FlightPhase.Pushback or FlightPhase.Taxi,

            FlightPhase.Pushback =>
                next is FlightPhase.Taxi or FlightPhase.Parked,

            FlightPhase.Taxi =>
                next is FlightPhase.Takeoff or FlightPhase.Parked,

            FlightPhase.Takeoff =>
                next == FlightPhase.Climb,

            FlightPhase.Climb =>
                next is FlightPhase.Cruise or FlightPhase.Descent,

            FlightPhase.Cruise =>
                next == FlightPhase.Descent,

            FlightPhase.Descent =>
                next is FlightPhase.Cruise or FlightPhase.Approach,

            FlightPhase.Approach =>
                next is FlightPhase.Landing or FlightPhase.GoAround,

            FlightPhase.Landing =>
                next == FlightPhase.Taxi,

            FlightPhase.GoAround =>
                next == FlightPhase.Climb,

            _ => false
        };

    private static FlightPhaseTransitionResult Result(
        FlightPhase current,
        FlightPhase requested,
        FlightPhaseTransitionStatus status,
        string message) =>
        new()
        {
            PreviousPhase = current,
            RequestedPhase = requested,
            Status = status,
            Message = message
        };
}
