using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Validates and normalizes radar vectoring instructions — heading,
/// altitude and speed (MOD-06 / R04.05 offline). Fail-closed throughout:
/// a null/empty component list, null elements, undefined enum values,
/// non-finite or out-of-limit numbers, conflicting components and unknown
/// current state all return a rejection with reasons instead of throwing
/// or guessing. Headings normalize into (0, 360]; a specified-direction
/// turn over the limit, an exactly-opposite shortest turn and a turn to
/// the heading already being flown are rejected. No MSFS or autopilot is
/// touched; the output is a validated instruction plus Chinese phraseology.
/// </summary>
public sealed class RadarVectorInstructionValidator
{
    private const double Epsilon = 1e-9;
    private const int MaxCallsignLength = 32;

    private readonly RadarVectorOptions _options;

    public RadarVectorInstructionValidator(RadarVectorOptions? options = null)
    {
        _options = options ?? new RadarVectorOptions();
        _options.Validate();
    }

    /// <summary>Normalizes any finite heading into (0, 360]; 0 becomes 360.</summary>
    public static double NormalizeHeading(double headingDegrees)
    {
        var normalized = ((headingDegrees % 360) + 360) % 360;
        return normalized == 0 ? 360 : normalized;
    }

    public RadarVectorValidationResult Validate(RadarVectorRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var issues = new List<RadarVectorIssue>();

        var callsign = ValidateCallsign(request.Callsign, issues);

        // Components may be set to null by a caller despite the non-null
        // type, and may contain null elements. Both are rejections.
        IReadOnlyList<RadarVectorComponent>? components = request.Components;
        if (components is null || components.Count == 0)
        {
            issues.Add(new("EMPTY_INSTRUCTION", "引导指令为空，至少需要航向、高度或速度中的一项。"));
            return Reject(issues);
        }
        for (var i = 0; i < components.Count; i++)
        {
            if (components[i] is null)
                issues.Add(new("NULL_COMPONENT", $"第{i + 1}条引导指令为空。"));
            else if (!Enum.IsDefined(components[i].Kind)
                     || components[i].Kind == RadarVectorComponentKind.Unknown)
                issues.Add(new("UNDEFINED_COMPONENT_KIND",
                    $"第{i + 1}条引导指令类型未定义：{(int)components[i].Kind}。"));
        }
        if (issues.Count > 0)
            return Reject(issues);

        double? currentHeading = null;
        if (request.CurrentHeadingDegrees is { } rawHeading)
        {
            if (!double.IsFinite(rawHeading))
                issues.Add(new("INVALID_CURRENT_HEADING", "当前航向无效。"));
            else
                currentHeading = NormalizeHeading(rawHeading);
        }
        // Radar vectoring only serves airborne aircraft: current altitude
        // must be in (MinAltitude, MaxAltitude] and current speed in
        // [MinSpeed, MaxSpeed]. A parked/taxiing state (for example speed
        // 0) is rejected instead of being vectored.
        var currentAltitude = CheckCurrent(
            request.CurrentAltitudeMeters, _options.MinAltitudeMeters,
            _options.MaxAltitudeMeters, minExclusive: true,
            "INVALID_CURRENT_ALTITUDE", "当前高度", issues);
        var currentSpeed = CheckCurrent(
            request.CurrentSpeedKnots, _options.MinSpeedKnots,
            _options.MaxSpeedKnots, minExclusive: false,
            "INVALID_CURRENT_SPEED", "当前速度", issues);
        if (issues.Count > 0)
            return Reject(issues);

        var headingComponents = components.Where(IsHeading).ToList();
        var altitudeComponents = components.Where(IsAltitude).ToList();
        var speedComponents = components.Where(IsSpeed).ToList();
        if (headingComponents.Count > 1)
            issues.Add(new("HEADING_CONFLICT", "航向指令冲突：同一指令只能有一条航向要求。"));
        if (altitudeComponents.Count > 1)
            issues.Add(new("ALTITUDE_CONFLICT", "高度指令冲突：同一指令只能有一条高度要求。"));
        if (speedComponents.Count > 1)
            issues.Add(new("SPEED_CONFLICT", "速度指令冲突：同一指令只能有一条速度要求。"));
        if (issues.Count > 0)
            return Reject(issues);

        var phrases = new List<string>();

        double? targetHeading = null;
        var turnDirection = RadarTurnDirection.None;
        double? turnAmount = null;
        var maintainHeading = false;
        if (headingComponents.Count == 1)
        {
            (targetHeading, turnDirection, turnAmount, maintainHeading) =
                ResolveHeading(headingComponents[0], currentHeading, phrases, issues);
        }

        double? targetAltitude = null;
        var maintainAltitude = false;
        if (altitudeComponents.Count == 1)
        {
            (targetAltitude, maintainAltitude) = ResolveAltitude(
                altitudeComponents[0], currentAltitude, phrases, issues);
        }

        double? targetSpeed = null;
        var maintainSpeed = false;
        if (speedComponents.Count == 1)
        {
            (targetSpeed, maintainSpeed) = ResolveSpeed(
                speedComponents[0], currentSpeed, phrases, issues);
        }

        if (issues.Count > 0)
            return Reject(issues);

        return new RadarVectorValidationResult
        {
            Status = RadarVectorValidationStatus.Accepted,
            Instruction = new RadarVectorInstruction
            {
                Callsign = callsign!,
                TargetHeadingDegrees = targetHeading,
                TurnDirection = turnDirection,
                TurnAmountDegrees = turnAmount,
                MaintainHeading = maintainHeading,
                TargetAltitudeMeters = targetAltitude,
                MaintainAltitude = maintainAltitude,
                TargetSpeedKnots = targetSpeed,
                MaintainSpeed = maintainSpeed,
                ChineseText = $"{callsign}，{string.Join("，", phrases)}。"
            }
        };
    }

    private static string? ValidateCallsign(string? raw, List<RadarVectorIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            issues.Add(new("MISSING_CALLSIGN", "引导指令必须有呼号。"));
            return null;
        }
        var callsign = raw.Trim();
        if (callsign.Length > MaxCallsignLength || callsign.Any(char.IsControl))
        {
            issues.Add(new("INVALID_CALLSIGN", "呼号无效。"));
            return null;
        }
        return callsign;
    }

    private (double?, RadarTurnDirection, double?, bool) ResolveHeading(
        RadarVectorComponent component, double? currentHeading,
        List<string> phrases, List<RadarVectorIssue> issues)
    {
        switch (component.Kind)
        {
            case RadarVectorComponentKind.MaintainHeading:
            {
                if (currentHeading is not { } current)
                {
                    issues.Add(new("MISSING_CURRENT_HEADING",
                        "保持航向需要已知当前航向，未知时不猜。"));
                    return (null, RadarTurnDirection.None, null, true);
                }
                double target;
                if (component.Value is { } value)
                {
                    if (!CheckHeadingValue(value, issues))
                        return (null, RadarTurnDirection.None, null, true);
                    target = NormalizeHeading(value);
                    if (Math.Abs(target - current) > Epsilon)
                        issues.Add(new("MAINTAIN_HEADING_MISMATCH",
                            "保持航向与当前航向不一致，应改为转弯指令。"));
                }
                else
                {
                    target = current;
                }
                phrases.Add($"保持航向{target:000}");
                return (target, RadarTurnDirection.None, 0, true);
            }
            case RadarVectorComponentKind.TurnLeftByDegrees:
            case RadarVectorComponentKind.TurnRightByDegrees:
            {
                var direction = component.Kind == RadarVectorComponentKind.TurnLeftByDegrees
                    ? RadarTurnDirection.Left : RadarTurnDirection.Right;
                if (component.Value is not { } amount || !double.IsFinite(amount)
                    || amount != Math.Truncate(amount)
                    || amount <= 0 || amount > _options.MaxTurnDegrees)
                {
                    issues.Add(new("TURN_AMOUNT_OUT_OF_RANGE",
                        $"转弯角度须为1到{_options.MaxTurnDegrees:0}度之间的整数。"));
                    return (null, direction, null, false);
                }
                // Fail-closed like every other heading instruction: the
                // execution layer needs a concrete target heading, so a
                // relative turn without a known current heading (which
                // would leave TargetHeadingDegrees null) is rejected.
                if (currentHeading is not { } current)
                {
                    issues.Add(new("MISSING_CURRENT_HEADING",
                        "相对转弯需要已知当前航向，未知时不猜目标航向。"));
                    return (null, direction, null, false);
                }
                var target = NormalizeHeading(current + (direction == RadarTurnDirection.Left
                    ? -amount : amount));
                phrases.Add($"{(direction == RadarTurnDirection.Left ? "左转" : "右转")}{amount:0}度");
                return (target, direction, amount, false);
            }
            default: // absolute heading turn; kind already checked defined
            {
                if (component.Value is not { } rawTarget)
                {
                    issues.Add(new("INVALID_HEADING", "目标航向缺失。"));
                    return (null, RadarTurnDirection.None, null, false);
                }
                if (!CheckHeadingValue(rawTarget, issues))
                    return (null, RadarTurnDirection.None, null, false);
                if (currentHeading is not { } current)
                {
                    issues.Add(new("MISSING_CURRENT_HEADING",
                        "转到指定航向需要已知当前航向，未知时不猜转弯方向和角度。"));
                    return (null, RadarTurnDirection.None, null, false);
                }
                var target = NormalizeHeading(rawTarget);
                var rightAmount = NormalizeHeading(target - current + 360) % 360;
                var leftAmount = (360 - rightAmount) % 360;
                if (rightAmount <= Epsilon || rightAmount >= 360 - Epsilon)
                {
                    issues.Add(new("ALREADY_ON_HEADING",
                        "已在目标航向上，应改为保持航向。"));
                    return (target, RadarTurnDirection.None, 0, false);
                }

                RadarTurnDirection direction;
                double amount;
                switch (component.Kind)
                {
                    case RadarVectorComponentKind.TurnLeftToHeading:
                        direction = RadarTurnDirection.Left;
                        amount = leftAmount;
                        break;
                    case RadarVectorComponentKind.TurnRightToHeading:
                        direction = RadarTurnDirection.Right;
                        amount = rightAmount;
                        break;
                    default: // TurnToHeading: shortest way
                        if (Math.Abs(rightAmount - 180) <= Epsilon)
                        {
                            issues.Add(new("AMBIGUOUS_TURN_DIRECTION",
                                "目标航向正好相反，必须明确左转或右转。"));
                            return (target, RadarTurnDirection.None, 180, false);
                        }
                        direction = rightAmount < 180
                            ? RadarTurnDirection.Right : RadarTurnDirection.Left;
                        amount = Math.Min(rightAmount, leftAmount);
                        break;
                }
                if (amount > _options.MaxTurnDegrees + Epsilon)
                {
                    issues.Add(new("TURN_AMOUNT_OUT_OF_RANGE",
                        $"按指定方向转弯{amount:0}度，超过上限{_options.MaxTurnDegrees:0}度。"));
                    return (target, direction, amount, false);
                }
                phrases.Add(
                    $"{(direction == RadarTurnDirection.Left ? "左转" : "右转")}航向{target:000}");
                return (target, direction, amount, false);
            }
        }
    }

    private (double?, bool) ResolveAltitude(
        RadarVectorComponent component, double? currentAltitude,
        List<string> phrases, List<RadarVectorIssue> issues)
    {
        if (currentAltitude is not { } current)
        {
            issues.Add(new("MISSING_CURRENT_ALTITUDE",
                "高度指令需要已知当前高度，未知时不猜上升、下降或保持。"));
            return (null, component.Kind == RadarVectorComponentKind.MaintainAltitude);
        }

        if (component.Kind == RadarVectorComponentKind.MaintainAltitude)
        {
            var target = component.Value ?? current;
            if (!CheckAltitudeValue(target, issues))
                return (null, true);
            if (Math.Abs(target - current) > Epsilon)
                issues.Add(new("MAINTAIN_ALTITUDE_MISMATCH",
                    "保持高度与当前高度不一致，应改为上升或下降指令。"));
            phrases.Add($"保持高度{target:0}米");
            return (target, true);
        }

        if (component.Value is not { } altitude)
        {
            issues.Add(new("ALTITUDE_OUT_OF_RANGE", "目标高度缺失。"));
            return (null, false);
        }
        if (!CheckAltitudeValue(altitude, issues))
            return (null, false);
        if (component.Kind == RadarVectorComponentKind.ClimbToAltitude)
        {
            if (altitude <= current)
                issues.Add(new("NOT_A_CLIMB", "上升目标高度必须高于当前高度。"));
            phrases.Add($"上升到{altitude:0}米");
        }
        else
        {
            if (altitude >= current)
                issues.Add(new("NOT_A_DESCENT", "下降目标高度必须低于当前高度。"));
            phrases.Add($"下降到{altitude:0}米");
        }
        return (altitude, false);
    }

    private (double?, bool) ResolveSpeed(
        RadarVectorComponent component, double? currentSpeed,
        List<string> phrases, List<RadarVectorIssue> issues)
    {
        if (currentSpeed is not { } current)
        {
            issues.Add(new("MISSING_CURRENT_SPEED",
                "速度指令需要已知当前速度，未知时不猜增速、减速或保持。"));
            return (null, component.Kind == RadarVectorComponentKind.MaintainSpeed);
        }

        if (component.Kind == RadarVectorComponentKind.MaintainSpeed)
        {
            var target = component.Value ?? current;
            if (!CheckSpeedValue(target, issues))
                return (null, true);
            if (Math.Abs(target - current) > Epsilon)
                issues.Add(new("MAINTAIN_SPEED_MISMATCH",
                    "保持速度与当前速度不一致，应改为增速或减速指令。"));
            phrases.Add($"保持速度{target:0}节");
            return (target, true);
        }

        if (component.Value is not { } speed)
        {
            issues.Add(new("SPEED_OUT_OF_RANGE", "目标速度缺失。"));
            return (null, false);
        }
        if (!CheckSpeedValue(speed, issues))
            return (null, false);
        if (component.Kind == RadarVectorComponentKind.IncreaseSpeedTo)
        {
            if (speed <= current)
                issues.Add(new("NOT_AN_INCREASE", "增速目标必须高于当前速度。"));
            phrases.Add($"增加速度到{speed:0}节");
        }
        else
        {
            if (speed >= current)
                issues.Add(new("NOT_A_DECREASE", "减速目标必须低于当前速度。"));
            phrases.Add($"减小速度到{speed:0}节");
        }
        return (speed, false);
    }

    private static bool CheckHeadingValue(double heading, List<RadarVectorIssue> issues)
    {
        if (!double.IsFinite(heading) || heading != Math.Truncate(heading))
        {
            issues.Add(new("INVALID_HEADING", "目标航向须为有限整数度数。"));
            return false;
        }
        return true;
    }

    private bool CheckAltitudeValue(double altitude, List<RadarVectorIssue> issues)
    {
        if (!double.IsFinite(altitude) || altitude != Math.Truncate(altitude)
            || altitude <= _options.MinAltitudeMeters
            || altitude > _options.MaxAltitudeMeters)
        {
            issues.Add(new("ALTITUDE_OUT_OF_RANGE",
                $"高度须为 {_options.MinAltitudeMeters:0} 到 {_options.MaxAltitudeMeters:0} 米之间的整数。"));
            return false;
        }
        return true;
    }

    private bool CheckSpeedValue(double speed, List<RadarVectorIssue> issues)
    {
        if (!double.IsFinite(speed) || speed != Math.Truncate(speed)
            || speed < _options.MinSpeedKnots || speed > _options.MaxSpeedKnots)
        {
            issues.Add(new("SPEED_OUT_OF_RANGE",
                $"速度须为{_options.MinSpeedKnots:0}到{_options.MaxSpeedKnots:0}节之间的整数。"));
            return false;
        }
        return true;
    }

    private static double? CheckCurrent(
        double? value, double min, double max, bool minExclusive,
        string code, string label, List<RadarVectorIssue> issues)
    {
        if (value is null)
            return null;
        if (!double.IsFinite(value.Value)
            || (minExclusive ? value.Value <= min : value.Value < min)
            || value.Value > max)
        {
            issues.Add(new(code, $"{label}无效或超出范围。"));
            return null;
        }
        return value;
    }

    private static bool IsHeading(RadarVectorComponent component) =>
        component.Kind is RadarVectorComponentKind.TurnLeftToHeading
            or RadarVectorComponentKind.TurnRightToHeading
            or RadarVectorComponentKind.TurnToHeading
            or RadarVectorComponentKind.TurnLeftByDegrees
            or RadarVectorComponentKind.TurnRightByDegrees
            or RadarVectorComponentKind.MaintainHeading;

    private static bool IsAltitude(RadarVectorComponent component) =>
        component.Kind is RadarVectorComponentKind.ClimbToAltitude
            or RadarVectorComponentKind.DescendToAltitude
            or RadarVectorComponentKind.MaintainAltitude;

    private static bool IsSpeed(RadarVectorComponent component) =>
        component.Kind is RadarVectorComponentKind.IncreaseSpeedTo
            or RadarVectorComponentKind.DecreaseSpeedTo
            or RadarVectorComponentKind.MaintainSpeed;

    private static RadarVectorValidationResult Reject(List<RadarVectorIssue> issues) =>
        new()
        {
            Status = RadarVectorValidationStatus.Rejected,
            Instruction = null,
            Issues = issues
        };
}
