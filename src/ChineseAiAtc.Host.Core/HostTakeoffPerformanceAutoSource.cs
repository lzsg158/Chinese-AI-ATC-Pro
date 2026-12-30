using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>
/// Result of resolving automatic takeoff-performance prefill values.
/// <see cref="IsVerified"/> is always false in this build: the values are
/// typical reference numbers for an aircraft family, not a validated
/// performance computation, so the pilot must still review and confirm them
/// before the existing validator/engine will accept a profile.
/// </summary>
public sealed record TakeoffPerformanceAutoFill(
    bool HasValues,
    double? V1Knots,
    double? VrKnots,
    double? V2Knots,
    string? AircraftLabel,
    string SourceDescription,
    bool IsVerified,
    string Message);

/// <summary>
/// One Bridge telemetry sample mapped onto the takeoff callout engine input.
/// The Bridge supplies ground speed, not indicated airspeed, and supplies no
/// gear or flap state at all; <see cref="SpeedSourceDescription"/> says so
/// instead of letting the numbers pose as airspeed/configuration data.
/// </summary>
public sealed record TakeoffAutoTelemetry(
    TakeoffTelemetrySnapshot Snapshot,
    double GroundSpeedKnots,
    string SpeedSourceDescription);

/// <summary>
/// Automatic data source for the takeoff-performance window.
///
/// V-speed prefill: the imported flight plan (<see cref="SimBriefPlanResult"/>)
/// carries callsign/aircraft type/route only — it contains no V1/VR/V2, no
/// weights and no flap setting, and the SimBrief parser extracts none. The
/// Bridge telemetry likewise carries the aircraft TITLE but no performance
/// data. So the only automatic fill possible today is: identify the aircraft
/// family from the plan type code and/or the telemetry title, then prefill
/// typical reference V speeds for that family, clearly labelled unverified.
/// Nothing is applied automatically; the pilot-confirmation gate in
/// <see cref="TakeoffPerformanceValidator"/> is unchanged.
///
/// Telemetry: fresh Bridge samples are mapped fail-closed (missing, paused,
/// stale or out-of-range fields are rejected, never defaulted). Gear and flap
/// state are not supplied by the Bridge, so constant placeholders are fed to
/// the engine: because they never change, the engine emits no gear/flap
/// callouts from automatic telemetry, which is the honest outcome rather
/// than a fabricated configuration claim.
/// </summary>
public static class HostTakeoffPerformanceAutoSource
{
    /// <summary>Automatic samples older than this never trigger callouts.</summary>
    public const double MaxTelemetryAgeSeconds = 2.0;

    public const string SpeedSourceDescription =
        "地速（Bridge 未提供指示空速；有风时地速与空速有差，V 速度触发为近似）";

    private sealed record ReferenceEntry(
        string FamilyKey,
        string DisplayName,
        double V1Knots,
        double VrKnots,
        double V2Knots,
        string[] TypeCodes,
        string[] TitleKeywords);

    // Typical mid-weight reference values only. They are NOT computed from
    // weight, flap, runway, wind or temperature and must be labelled
    // unverified wherever they are shown. Families without a row here get no
    // automatic fill rather than a guessed number.
    private static readonly ReferenceEntry[] ReferenceTable =
    [
        new("A320neo", "Airbus A320neo", 140, 145, 151,
            ["A20N"], ["a320neo", "a320 neo"]),
        new("A320", "Airbus A320", 137, 142, 148,
            ["A320", "A319", "A321"], ["a320", "a319", "a321"]),
        new("B737", "Boeing 737", 138, 142, 148,
            ["B737", "B738", "B739", "B38M", "B39M"],
            ["boeing 737", "b737", "737-800", "737 max"]),
        new("B787", "Boeing 787", 148, 153, 161,
            ["B788", "B789", "B78X"], ["boeing 787", "b787"]),
        new("B777", "Boeing 777", 155, 160, 168,
            ["B772", "B77W", "B77L"], ["boeing 777", "b777"]),
        new("A330", "Airbus A330", 145, 150, 157,
            ["A332", "A333", "A339"], ["a330"]),
        new("A350", "Airbus A350", 148, 153, 160,
            ["A359", "A35K"], ["a350"]),
    ];

    /// <summary>
    /// Resolves prefill V speeds from the imported flight plan and/or the
    /// current Bridge telemetry identity. If both sources identify different
    /// families the result carries no values: a conflict is surfaced, never
    /// silently resolved in favour of one side.
    /// </summary>
    public static TakeoffPerformanceAutoFill ResolveAutoFill(
        SimBriefPlanResult? plan,
        BridgeTelemetryObservation? telemetry)
    {
        var planEntry = MatchPlan(plan, out var planNote);
        var telemetryEntry = MatchTelemetry(telemetry, out var telemetryNote);

        if (planEntry is not null && telemetryEntry is not null
            && !string.Equals(planEntry.FamilyKey, telemetryEntry.FamilyKey, StringComparison.Ordinal))
        {
            return new TakeoffPerformanceAutoFill(
                false, null, null, null, null,
                "飞行计划与遥测机型冲突，未自动填充",
                false,
                $"飞行计划机型为 {planEntry.DisplayName}，但当前遥测机模为 {telemetryEntry.DisplayName}，"
                + "两者不一致，未自动填充 V 速度；请确认计划与所飞机模一致，或在高级区手动输入。");
        }

        var entry = planEntry ?? telemetryEntry;
        if (entry is null)
        {
            var seen = string.Join("；", new[] { planNote, telemetryNote }
                .Where(note => !string.IsNullOrWhiteSpace(note)));
            return new TakeoffPerformanceAutoFill(
                false, null, null, null, null,
                "无自动填充来源",
                false,
                (seen.Length == 0 ? "尚无飞行计划或遥测机型信息。" : seen + "。")
                + "已导入的飞行计划本身不含 V1/VR/V2 与重量数据，无法据此计算性能；"
                + "请在高级区手动输入，或导入计划/连接 Bridge 后重试。");
        }

        var fromPlan = planEntry is not null;
        var source = fromPlan
            ? $"机型来自已导入飞行计划（{plan!.SourceDisclosure}，机型 {plan.AircraftType}）；"
              + "V 速度为内置机型参考表典型值，未核对（计划本身不含 V 速度/重量，"
              + "数值未按重量、襟翼、跑道与气象修正）"
            : $"机型来自 Bridge 遥测机模标题（{telemetryNote}）；"
              + "V 速度为内置机型参考表典型值，未核对"
              + "（未按重量、襟翼、跑道与气象修正）";
        return new TakeoffPerformanceAutoFill(
            true, entry.V1Knots, entry.VrKnots, entry.V2Knots,
            entry.DisplayName,
            source,
            false,
            $"已按 {entry.DisplayName} 自动填充参考 V 速度（未核对）。"
            + "请与机模 FMS/性能表核对后勾选确认，再应用性能数据；未确认不会播报。");
    }

    /// <summary>
    /// Maps one fresh Bridge telemetry observation to engine input.
    /// Returns false with a plain-language reason instead of guessing when
    /// the sample is missing, stale, paused, malformed or out of range.
    /// </summary>
    public static bool TryMapTelemetry(
        BridgeTelemetryObservation? telemetry,
        out TakeoffAutoTelemetry? mapped,
        out string reason)
    {
        mapped = null;
        if (telemetry is null)
        {
            reason = "未收到 Bridge 遥测（未连接 MSFS 或主窗口尚未接线）。";
            return false;
        }

        var age = telemetry.CurrentAgeSeconds;
        if (!double.IsFinite(age) || age < 0 || age > MaxTelemetryAgeSeconds)
        {
            reason = "Bridge 遥测已过期或时间戳异常，未据此触发播报。";
            return false;
        }

        if (string.IsNullOrWhiteSpace(telemetry.Json) || telemetry.Json.Length > 65536)
        {
            reason = "Bridge 遥测内容为空或过大，未据此触发播报。";
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(
                telemetry.Json, new JsonDocumentOptions { MaxDepth = 4 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                reason = "Bridge 遥测格式无效，未据此触发播报。";
                return false;
            }

            if (root.TryGetProperty("paused", out var paused)
                && paused.ValueKind == JsonValueKind.True)
            {
                reason = "模拟器已暂停，遥测不触发播报。";
                return false;
            }

            // Bounds match TakeoffCalloutEngine so a mapped sample can never
            // make the engine throw; anything outside is rejected here.
            var groundSpeed = Number(root, "groundSpeedKt", 0, TakeoffCalloutEngine.MaximumAirspeedKnots);
            var verticalSpeed = Number(root, "verticalFpm", -10000, 10000);
            if (groundSpeed is null || verticalSpeed is null
                || !root.TryGetProperty("onGround", out var onGround)
                || onGround.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                reason = "Bridge 遥测缺少地速/垂直速度/地面状态或数值越界，未据此触发播报。";
                return false;
            }

            mapped = new TakeoffAutoTelemetry(
                new TakeoffTelemetrySnapshot(
                    AirspeedKnots: groundSpeed.Value,
                    OnGround: onGround.ValueKind == JsonValueKind.True,
                    // Bridge supplies no gear/flap state. Constants never
                    // change, so the engine emits no gear/flap callouts from
                    // automatic telemetry; this is not a configuration claim.
                    GearDown: true,
                    FlapsDegrees: 0,
                    VerticalSpeedFeetPerMinute: verticalSpeed.Value),
                groundSpeed.Value,
                SpeedSourceDescription);
            reason = string.Empty;
            return true;
        }
        catch (JsonException)
        {
            reason = "Bridge 遥测格式非法，未据此触发播报。";
            return false;
        }
    }

    private static ReferenceEntry? MatchPlan(SimBriefPlanResult? plan, out string? note)
    {
        note = null;
        if (plan is null)
            return null;
        if (!plan.IsAccepted)
        {
            note = "已导入飞行计划未被接受，未据此识别机型";
            return null;
        }

        var type = plan.AircraftType?.Trim();
        if (string.IsNullOrWhiteSpace(type))
        {
            note = "已导入飞行计划未包含机型";
            return null;
        }

        var entry = ReferenceTable.FirstOrDefault(candidate =>
            candidate.TypeCodes.Contains(type, StringComparer.OrdinalIgnoreCase)
            || candidate.TitleKeywords.Any(keyword =>
                type.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
        if (entry is null)
            note = $"飞行计划机型 {type} 无内置参考 V 速度";
        return entry;
    }

    private static ReferenceEntry? MatchTelemetry(
        BridgeTelemetryObservation? telemetry, out string? note)
    {
        note = null;
        if (telemetry is null)
            return null;

        var identity = BridgeAircraftIdentityReader.Read(telemetry);
        if (!identity.IsAvailable || string.IsNullOrWhiteSpace(identity.Title))
        {
            note = identity.Message;
            return null;
        }

        note = identity.Title;
        var entry = ReferenceTable.FirstOrDefault(candidate =>
            candidate.TitleKeywords.Any(keyword =>
                identity.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
        if (entry is null)
            note = $"遥测机模「{identity.Title}」无内置参考 V 速度";
        return entry;
    }

    private static double? Number(
        JsonElement root, string name, double minimum, double maximum)
    {
        if (!root.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetDouble(out var number)
            || !double.IsFinite(number)
            || number < minimum || number > maximum)
            return null;

        return number;
    }
}
