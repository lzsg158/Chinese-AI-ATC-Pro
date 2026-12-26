using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

/// <summary>Offline operator actions exposed by the Host automation console.</summary>
public enum HostAutomationConsoleAction
{
    AutopilotLinkage,
    AutopilotEnable,
    AutopilotDisable,
    AutopilotManualControl,
    VoiceGuidance,
    ApproachSequence,
    ApproachGuidance,
    ApproachManualGoAround,
    RunwayConflict,
    TaxiGuidance
}

/// <summary>Result of one console execution. Processed only means the offline
/// coordinator call completed; it never means telemetry, a clearance, voice,
/// autopilot or in-game rendering actually happened.</summary>
public sealed record HostAutomationConsoleResult
{
    public bool Processed { get; init; }
    public string Message { get; init; } = string.Empty;
    public string Output { get; init; } = string.Empty;

    public static HostAutomationConsoleResult Failed(string message) => new()
    {
        Processed = false,
        Message = message
    };
}

/// <summary>
/// MOD-06/07/08/10 operator console: lets the desktop invoke the existing
/// Host automation coordinators against operator-supplied JSON payloads for
/// offline integration checks. Data is always declared as
/// <see cref="AircraftObservationTrust.OperatorConfirmed"/>; this console
/// never claims it came from a trusted simulator. It does not invent
/// telemetry, execute autopilot/voice, render guidance or change a station.
/// </summary>
public sealed class HostAutomationConsoleWorkspace
{
    private static readonly JsonSerializerOptions PayloadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        MaxDepth = 32,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly JsonSerializerOptions OutputOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HostAutomationCoordinators _coordinators;

    public HostAutomationConsoleWorkspace(HostAutomationCoordinators coordinators)
    {
        ArgumentNullException.ThrowIfNull(coordinators);
        _coordinators = coordinators;
    }

    public static IReadOnlyList<HostAutomationConsoleAction> Actions { get; } =
        Enum.GetValues<HostAutomationConsoleAction>();

    /// <summary>True when this action needs a JSON payload; false for pure actions.</summary>
    public static bool RequiresPayload(HostAutomationConsoleAction action) =>
        action is not (HostAutomationConsoleAction.AutopilotEnable
            or HostAutomationConsoleAction.AutopilotDisable
            or HostAutomationConsoleAction.AutopilotManualControl
            or HostAutomationConsoleAction.ApproachManualGoAround);

    /// <summary>True when a manual coordinator entry is available for the action.</summary>
    public static bool SupportsManual(HostAutomationConsoleAction action) =>
        action is HostAutomationConsoleAction.VoiceGuidance
            or HostAutomationConsoleAction.ApproachSequence
            or HostAutomationConsoleAction.RunwayConflict
            or HostAutomationConsoleAction.TaxiGuidance;

    public static string Label(HostAutomationConsoleAction action) => action switch
    {
        HostAutomationConsoleAction.AutopilotLinkage => "自动驾驶联动评估",
        HostAutomationConsoleAction.AutopilotEnable => "开启自动驾驶联动",
        HostAutomationConsoleAction.AutopilotDisable => "关闭自动驾驶联动",
        HostAutomationConsoleAction.AutopilotManualControl => "报告手动操纵（自动解除）",
        HostAutomationConsoleAction.VoiceGuidance => "语音雷达引导入队",
        HostAutomationConsoleAction.ApproachSequence => "进近排序",
        HostAutomationConsoleAction.ApproachGuidance => "进近引导应用",
        HostAutomationConsoleAction.ApproachManualGoAround => "手动复飞",
        HostAutomationConsoleAction.RunwayConflict => "跑道占用与地空冲突",
        HostAutomationConsoleAction.TaxiGuidance => "滑行引导",
        _ => action.ToString()
    };

    public static string PayloadHint(HostAutomationConsoleAction action) => action switch
    {
        HostAutomationConsoleAction.AutopilotLinkage =>
            "载荷：{\"vector\":{...} 或 null,\"observedAtUtc\":\"UTC\"}（HostAutopilotLinkageUpdate）",
        HostAutomationConsoleAction.VoiceGuidance =>
            "载荷：{\"requestId\":\"...\",\"vector\":{...},\"observedAtUtc\":\"UTC\",\"priority\":\"Normal\",\"outputChannel\":\"...\",\"expiresAtUtc\":\"UTC\"}（HostVoiceRadarGuidanceUpdate）",
        HostAutomationConsoleAction.ApproachSequence =>
            "载荷：{\"airportRecordId\":\"...\",\"runwayDesignator\":\"...\",\"approaches\":[...],\"approachSetComplete\":true}（HostApproachSequenceUpdate；进近记录字段见 Core RunwayApproachTrafficRecord）",
        HostAutomationConsoleAction.ApproachGuidance =>
            "载荷：{\"airportRecordId\":\"...\",\"runwayDesignator\":\"...\",\"localizerState\":\"Captured\",\"glideslopeState\":\"Captured\",\"gearState\":\"Down\",\"radioAltitudeFeet\":800,\"airspeedKnots\":140,\"targetSpeedKnots\":140,\"verticalSpeedFpm\":-700,\"goAroundAltitudeMeters\":600,\"runwayObservation\":{...},\"landingClearance\":{...}}（HostApproachUpdate；缺测保持缺测）",
        HostAutomationConsoleAction.RunwayConflict =>
            "载荷：{\"operation\":\"Landing\",\"airportRecordId\":\"...\",\"runwayDesignator\":\"...\",\"subjectEstimatedSecondsToTouchdown\":20,\"runwayObservation\":{...},\"occupants\":[...],\"occupantSetComplete\":true,\"approaches\":[...],\"approachSetComplete\":true}（HostRunwayConflictUpdate）",
        HostAutomationConsoleAction.TaxiGuidance =>
            "载荷：{\"airportRecordId\":\"...\",\"position\":{...},\"routeNodes\":[...],\"routeSetComplete\":true}（HostTaxiGuidanceUpdate）",
        HostAutomationConsoleAction.ApproachManualGoAround => "无需载荷：将会话阶段从 Approach/Landing 转为 GoAround。",
        _ => "无需载荷：直接调用联动协调器状态动作。"
    };

    /// <summary>
    /// Runs one action for the given aircraft key. Returns a failed result
    /// for a missing key, malformed JSON or unsupported manual combination;
    /// business rejection by the coordinator is still a processed result.
    /// </summary>
    public HostAutomationConsoleResult Execute(
        string? aircraftKey,
        HostAutomationConsoleAction action,
        bool manual,
        string? payloadJson)
    {
        var key = aircraftKey?.Trim();
        if (string.IsNullOrEmpty(key))
            return HostAutomationConsoleResult.Failed("未选择航空器会话。");

        try
        {
            switch (action)
            {
                case HostAutomationConsoleAction.AutopilotEnable:
                {
                    var result = _coordinators.Linkage.EnableLinkage(key);
                    return Processed(result.Message, result);
                }
                case HostAutomationConsoleAction.AutopilotDisable:
                {
                    var result = _coordinators.Linkage.DisableLinkage(key);
                    return Processed(result.Message, result);
                }
                case HostAutomationConsoleAction.AutopilotManualControl:
                {
                    var result = _coordinators.Linkage.NotifyManualControl(key);
                    return Processed(result.Message, result);
                }
                case HostAutomationConsoleAction.AutopilotLinkage:
                {
                    if (!TryRead<HostAutopilotLinkageUpdate>(payloadJson, out var update, out var error))
                        return HostAutomationConsoleResult.Failed(error!);
                    var result = _coordinators.Linkage.EvaluateLinkage(
                        key, update!, AircraftObservationTrust.OperatorConfirmed);
                    return Processed(result.Message, result);
                }
                case HostAutomationConsoleAction.VoiceGuidance:
                {
                    if (!TryRead<HostVoiceRadarGuidanceUpdate>(payloadJson, out var update, out var error))
                        return HostAutomationConsoleResult.Failed(error!);
                    var result = manual
                        ? _coordinators.VoiceGuidance.RequestManualVoiceGuidance(key, update!)
                        : _coordinators.VoiceGuidance.ObserveVoiceGuidance(
                            key, update!, AircraftObservationTrust.OperatorConfirmed);
                    return Processed(result.Message, result);
                }
                case HostAutomationConsoleAction.ApproachSequence:
                {
                    if (!TryRead<HostApproachSequenceUpdate>(payloadJson, out var update, out var error))
                        return HostAutomationConsoleResult.Failed(error!);
                    var result = manual
                        ? _coordinators.Sequencing.RequestManualApproachSequence(key, update!)
                        : _coordinators.Sequencing.ObserveApproachSequence(
                            key, update!, AircraftObservationTrust.OperatorConfirmed);
                    return Processed(result.Message, result);
                }
                case HostAutomationConsoleAction.ApproachGuidance:
                {
                    if (manual)
                        return HostAutomationConsoleResult.Failed(
                            "进近引导没有手动应用载荷的入口；需要手动复飞请选择“手动复飞”。");
                    if (!TryRead<HostApproachUpdate>(payloadJson, out var update, out var error))
                        return HostAutomationConsoleResult.Failed(error!);
                    var result = _coordinators.ApproachGuidance.ApplyApproachUpdate(
                        key, update!, AircraftObservationTrust.OperatorConfirmed);
                    return Processed(result.Message, result);
                }
                case HostAutomationConsoleAction.ApproachManualGoAround:
                {
                    var result = _coordinators.ApproachGuidance.RequestManualGoAround(key);
                    return Processed(result.Message, result);
                }
                case HostAutomationConsoleAction.RunwayConflict:
                {
                    if (!TryRead<HostRunwayConflictUpdate>(payloadJson, out var update, out var error))
                        return HostAutomationConsoleResult.Failed(error!);
                    var result = manual
                        ? _coordinators.RunwayConflict.RequestManualRunwayConflictCheck(key, update!)
                        : _coordinators.RunwayConflict.ObserveRunwayConflict(
                            key, update!, AircraftObservationTrust.OperatorConfirmed);
                    return Processed(result.Message, result);
                }
                case HostAutomationConsoleAction.TaxiGuidance:
                {
                    if (!TryRead<HostTaxiGuidanceUpdate>(payloadJson, out var update, out var error))
                        return HostAutomationConsoleResult.Failed(error!);
                    var result = manual
                        ? _coordinators.TaxiGuidance.RequestManualTaxiGuidance(key, update!)
                        : _coordinators.TaxiGuidance.ObserveTaxiGuidance(
                            key, update!, AircraftObservationTrust.OperatorConfirmed);
                    return Processed(result.Message, result);
                }
                default:
                    return HostAutomationConsoleResult.Failed("未知的控制台动作。");
            }
        }
        catch (Exception exception) when (exception is JsonException
            or NotSupportedException or ArgumentException or InvalidOperationException)
        {
            return HostAutomationConsoleResult.Failed($"执行失败：{exception.Message}");
        }
    }

    private static bool TryRead<T>(string? json, out T? value, out string? error)
        where T : class
    {
        value = null;
        error = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "该动作需要 JSON 载荷。";
            return false;
        }
        try
        {
            value = JsonSerializer.Deserialize<T>(json, PayloadOptions);
        }
        catch (Exception exception) when (exception is JsonException
            or NotSupportedException or ArgumentException)
        {
            error = $"JSON 载荷无法解析：{exception.Message}";
            return false;
        }
        if (value is null)
        {
            error = "JSON 载荷为空。";
            return false;
        }
        return true;
    }

    private static HostAutomationConsoleResult Processed(string message, object result) => new()
    {
        Processed = true,
        Message = string.IsNullOrWhiteSpace(message) ? "已调用协调器。" : message,
        Output = JsonSerializer.Serialize(result, OutputOptions)
    };
}
