using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// V07 optional autopilot linkage (offline decision only). Linkage is off
/// by default and links only when the pilot explicitly enabled it, no
/// manual control is detected, pilot takeover is known-inactive, and the
/// R04.05 vector passes validation on whitelisted, fresh evidence.
/// Manual control or takeover disengages immediately and outranks every
/// other check, including stale data: stopping linkage is the safe
/// direction and is never blocked by bad evidence. Unknown gate values
/// fail closed instead of being read as defaults.
///
/// The output is a command model only. No real autopilot is connected,
/// nothing is sent anywhere, and every result reports
/// ActuallyExecuted=false in plain words.
/// </summary>
public sealed class AutopilotLinkageEvaluator
{
    private readonly RadarVectorInstructionValidator _validator;
    private readonly AutopilotLinkageOptions _options;

    public AutopilotLinkageEvaluator(
        RadarVectorInstructionValidator? validator = null,
        AutopilotLinkageOptions? options = null)
    {
        _validator = validator ?? new RadarVectorInstructionValidator();
        _options = options ?? new AutopilotLinkageOptions();
        _options.Validate();
    }

    public AutopilotLinkageResult Evaluate(AutopilotLinkageRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Pilot highest authority first: manual input or takeover stops
        // linkage immediately, whatever the data looks like.
        if (request.ManualControlDetected == true)
            return new AutopilotLinkageResult
            {
                Status = AutopilotLinkageStatus.DisengagedByPilot,
                State = AutopilotLinkageState.DisengagedByPilot,
                Message = "检测到飞行员手动操作，自动驾驶联动已立即解除；未执行任何联动指令。"
            };
        if (request.PilotTakeoverActive == true)
            return new AutopilotLinkageResult
            {
                Status = AutopilotLinkageStatus.DisengagedByPilot,
                State = AutopilotLinkageState.DisengagedByPilot,
                Message = "飞行员接管中，自动驾驶联动已解除；未执行任何联动指令。"
            };

        var issues = new List<(string Code, string Message)>();
        if (request.ManualControlDetected is null)
            issues.Add(("MANUAL_CONTROL_UNKNOWN",
                "手动操作状态未知，不猜测，已拒绝联动。"));
        if (request.PilotTakeoverActive is null)
            issues.Add(("TAKEOVER_STATE_UNKNOWN",
                "飞行员接管状态未知，不猜测，已拒绝联动。"));
        if (request.PilotExplicitlyEnabled is null)
            issues.Add(("LINKAGE_ENABLE_UNKNOWN",
                "联动开关状态未知，默认关闭，已拒绝联动。"));
        if (issues.Count > 0)
            return Reject(issues, AutopilotLinkageState.Disabled);

        if (request.PilotExplicitlyEnabled != true)
            return new AutopilotLinkageResult
            {
                Status = AutopilotLinkageStatus.DisabledNotLinked,
                State = AutopilotLinkageState.Disabled,
                Message = "自动驾驶联动默认关闭，飞行员未显式开启；未联动、未执行。"
            };

        // Linkage explicitly on: the command still needs whitelisted, fresh
        // evidence and a legal R04.05 vector, or this command is refused
        // (linkage stays armed; no command is prepared from bad data).
        TrustedEvidenceTime.Validate(
            request.Source, request.ObservedAtUtc, request.EvaluationTimeUtc,
            _options.EvidenceMaxAge, issues);

        RadarVectorInstruction? instruction = null;
        if (request.Vector is null)
        {
            issues.Add(("MISSING_VECTOR", "联动缺少引导指令，按未知处理。"));
        }
        else
        {
            var validation = _validator.Validate(request.Vector);
            if (!validation.IsAccepted || validation.Instruction is null)
            {
                foreach (var issue in validation.Issues)
                    issues.Add((issue.Code, issue.Message));
                if (validation.Issues.Count == 0)
                    issues.Add(("VECTOR_REJECTED", "引导指令不合法，不联动。"));
            }
            else
            {
                instruction = validation.Instruction;
            }
        }

        if (issues.Count > 0 || instruction is null)
            return Reject(issues, AutopilotLinkageState.Enabled);

        return new AutopilotLinkageResult
        {
            Status = AutopilotLinkageStatus.CommandPreparedNotExecuted,
            State = AutopilotLinkageState.Enabled,
            Command = new AutopilotLinkageCommand
            {
                Callsign = instruction.Callsign,
                TargetHeadingDegrees = instruction.TargetHeadingDegrees,
                TurnDirection = instruction.TurnDirection,
                TurnAmountDegrees = instruction.TurnAmountDegrees,
                MaintainHeading = instruction.MaintainHeading,
                TargetAltitudeMeters = instruction.TargetAltitudeMeters,
                MaintainAltitude = instruction.MaintainAltitude,
                TargetSpeedKnots = instruction.TargetSpeedKnots,
                MaintainSpeed = instruction.MaintainSpeed,
                ChineseText = instruction.ChineseText
            },
            Message = $"联动指令已离线生成：{instruction.ChineseText}"
                + "未连接真实自动驾驶，未发送、未执行。"
        };
    }

    private static AutopilotLinkageResult Reject(
        List<(string Code, string Message)> issues,
        AutopilotLinkageState state) => new()
        {
            Status = AutopilotLinkageStatus.Rejected,
            State = state,
            Issues = issues
                .Select(issue => new AutopilotLinkageIssue(issue.Code, issue.Message))
                .ToArray(),
            Message = "自动驾驶联动已拒绝，未生成指令、未执行："
                + string.Join("；", issues.Select(issue => issue.Message))
        };
}
