using System.Globalization;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Deterministic Chinese ATC phraseology template layer. It formats only
/// caller-validated authorization context and route data; it never decides that
/// a clearance is allowed and never treats pilot-reported values as permission.
/// </summary>
public sealed class AtcPhraseologyTemplateService
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly string[] ForbiddenBroadcastTexts =
    {
        "城市级 ACC",
        "项目模拟",
        "模拟频率",
        "这不是许可"
    };

    private static readonly Regex RunwayPattern = new(
        @"^(?<number>[0-9]{1,2})(?<suffix>[LRC])?$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private readonly ReadbackCorrectionBuilder _readbackCorrectionBuilder = new();

    public AtcPhraseologyResult Generate(AtcPhraseologyTemplateRequest? request) =>
        GenerateCore(request, preview: false, verifiedHandoff: false, verifiedClearance: false);

    // Offline template fixtures only. Not exposed to Host, AI, TTS or COM callers.
    // This path checks formatting but deliberately does not establish authorization.
    internal AtcPhraseologyResult FormatPreview(AtcPhraseologyTemplateRequest? request) =>
        GenerateCore(request, preview: true, verifiedHandoff: false, verifiedClearance: false);

    // Only the V2 handoff owner calls this after its current-context checks under
    // the shared radio lock. No caller-provided approval flag enters Generate.
    internal AtcPhraseologyResult FormatVerifiedHandoff(AtcPhraseologyTemplateRequest request) =>
        GenerateCore(request, preview: false, verifiedHandoff: true, verifiedClearance: false);

    // Only AtcSession calls this after consuming exact, current controller approval.
    internal AtcPhraseologyResult FormatVerifiedClearance(AtcPhraseologyTemplateRequest request) =>
        GenerateCore(request, preview: false, verifiedHandoff: false, verifiedClearance: true);

    private AtcPhraseologyResult GenerateCore(AtcPhraseologyTemplateRequest? request,
        bool preview, bool verifiedHandoff, bool verifiedClearance)
    {
        var issues = new List<AtcPhraseologyIssue>();
        var lines = new List<AtcPhraseologyLine>();
        var readbacks = new List<AtcPhraseologyReadbackItem>();
        var atcRequest = request?.Request;

        if (request is null || atcRequest is null)
        {
            AddIssue(issues, AtcPhraseologyIssueCodes.RequestMissing, "请求为空，无法生成管制话术。");
            return new AtcPhraseologyResult
            {
                Status = AtcPhraseologyStatus.Unavailable,
                Scenario = AtcPhraseologyScenario.Unknown,
                Issues = issues.ToArray(),
                SafetyNote = new AtcPhraseologySafetyNote
                {
                    Summary = "请求为空，没有生成任何话术或许可。",
                    Notes = new[] { "模板不自行判定许可。" }
                }
            };
        }

        var rawCallsign = atcRequest.Callsign?.Trim();
        var callsignKnown = !string.IsNullOrWhiteSpace(rawCallsign)
            && !string.Equals(rawCallsign, "未知呼号", StringComparison.Ordinal);
        var callsign = callsignKnown ? rawCallsign! : "未知呼号";
        var spokenCallsign = callsignKnown ? FormatSpokenCallsign(callsign) : "航空器";
        if (!callsignKnown)
            AddIssue(issues, AtcPhraseologyIssueCodes.CallsignMissing, "缺少可识别的航空器呼号，已降级为通用称呼。");

        var scenario = ResolveScenario(request, atcRequest);
        var context = request.ClearanceContext;
        var contextValidated = context is not null
            && context.Status == ClearanceValidationStatus.ValidatedForControllerReview
            && context.Scenario == scenario
            && context.ValidationFailures is not { Count: > 0 };
        var authorized = contextValidated ? BuildAuthorized(context!, issues) : null;

        var route = ResolveRoute(request, issues, preview);

        var reported = new AtcPhraseologyReportedValues
        {
            Callsign = callsign,
            ReportedAltitudeFeet = atcRequest.ReportedAltitudeFeet,
            ReportedSpeedKnots = atcRequest.ReportedSpeedKnots,
            ReportedHeadingDegrees = atcRequest.ReportedHeadingDegrees,
            ReportedRunway = NormalizeText(atcRequest.ReportedRunway),
            ReportedRoute = NormalizeText(atcRequest.ReportedRoute)
        };

        var clearanceAuthorized = false;
        var appliedHandoffCondition = (AtcPhraseologyHandoffCondition?)null;

        void AddCurrentLine(AtcPhraseologyLineKind kind, string text) =>
            AddLine(lines, kind, text, route.Current);

        void AddNextLine(string text) =>
            AddLine(lines, AtcPhraseologyLineKind.Handoff, text, route.Current);

        void Hold(string text)
        {
            AddCurrentLine(AtcPhraseologyLineKind.Degraded, text);
        }

        bool EnsureInstructionAuthorization(string subject, string holdInstruction)
        {
            if (context is null)
            {
                AddIssue(
                    issues,
                    AtcPhraseologyIssueCodes.ClearanceContextMissing,
                    $"未提供已校验的{subject}上下文，不能生成许可或通行指令。");
                Hold($"{spokenCallsign}，{subject}尚未核验，{holdInstruction}。");
                return false;
            }

            if (!contextValidated)
            {
                var failures = context.ValidationFailures is { Count: > 0 }
                    ? "，存在未通过的运行校验项"
                    : string.Empty;
                AddIssue(
                    issues,
                    AtcPhraseologyIssueCodes.ClearanceNotValidated,
                    $"调用方上下文状态或场景不匹配{failures}，不能生成许可或通行指令。");
                Hold($"{spokenCallsign}，{subject}尚未核验，{holdInstruction}。");
                return false;
            }

            if (!preview && !verifiedClearance)
            {
                AddIssue(issues, AtcPhraseologyIssueCodes.ClearanceNotValidated,
                    "运行审核通过仅表示可提交复核；当前未提供已签发且与会话绑定的许可。");
                Hold($"{spokenCallsign}，{subject}尚未核验，{holdInstruction}。");
                return false;
            }

            if (!callsignKnown)
            {
                Hold($"{spokenCallsign}，呼号数据不完整，{holdInstruction}。");
                return false;
            }

            if (route.ResolutionSupplied && route.ChainIssueEncountered)
            {
                Hold($"{spokenCallsign}，航线管制链尚未核实，{holdInstruction}。");
                return false;
            }

            if (authorized is null || issues.Any(issue =>
                    issue.Code == AtcPhraseologyIssueCodes.ForbiddenBroadcastText))
            {
                AddIssue(
                    issues,
                    AtcPhraseologyIssueCodes.ClearanceNotValidated,
                    "未形成已校验授权上下文，不能生成许可或通行指令。");
                Hold($"{spokenCallsign}，{subject}尚未核验，{holdInstruction}。");
                return false;
            }

            return true;
        }

        void AppendHandoffFailure()
        {
            if (!route.ResolutionSupplied)
            {
                AddIssue(
                    issues,
                    AtcPhraseologyIssueCodes.RouteResolutionMissing,
                    "未提供已验证的现实管制链，不能生成联系下一单位话术。");
            }
            else if (route.Current is not null && route.Next is null)
            {
                AddIssue(
                    issues,
                    AtcPhraseologyIssueCodes.NextSegmentUnavailable,
                    route.ChainIssueEncountered
                        ? "当前管制段声明有后续移交，但缺少已验证的下一段，不能编造下一单位。"
                        : "当前管制段没有已验证的下一段，不能编造下一单位。");
            }

            AddCurrentLine(
                AtcPhraseologyLineKind.Degraded,
                $"{spokenCallsign}，下一管制单位尚未核实，待人工接管，保持当前频率等待进一步指挥。");
        }

        switch (scenario)
        {
            case AtcPhraseologyScenario.CheckIn:
                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，{FormatStationName(route.Current?.DisplayName, atcRequest.Station)}收到，请报告当前高度、位置及飞行意图。");
                break;

            case AtcPhraseologyScenario.ClearanceRequest:
                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，放行申请收到。请报告目的地、航路或离场程序、初始高度和应答机，保持等待。");
                break;

            case AtcPhraseologyScenario.ClearanceInstruction:
            {
                if (!EnsureInstructionAuthorization("放行许可", "请保持等待，等待进一步指令"))
                    break;

                var auth = authorized!;
                var valid = true;
                if (string.IsNullOrWhiteSpace(auth.Destination))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.ClearanceDestinationMissing, "放行许可缺少目的地。");
                    valid = false;
                }
                if (string.IsNullOrWhiteSpace(auth.RouteOrDepartureProcedure))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.ClearanceRouteMissing, "放行许可缺少航路或离场程序。");
                    valid = false;
                }
                if (auth.InitialAltitudeFeet is null)
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.ClearanceInitialAltitudeMissing, "放行许可缺少初始高度。");
                    valid = false;
                }
                else if (!IsValidAltitude(auth.InitialAltitudeFeet.Value))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.AltitudeInvalid, "放行许可初始高度超出可识别范围。");
                    valid = false;
                }
                if (string.IsNullOrWhiteSpace(auth.Squawk))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.ClearanceSquawkMissing, "放行许可缺少应答机编码。");
                    valid = false;
                }
                else if (!IsValidSquawk(auth.Squawk))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.ClearanceSquawkInvalid, "应答机编码格式无效。");
                    valid = false;
                }

                if (!valid)
                {
                    Hold($"{spokenCallsign}，放行许可数据不完整，待核实，请保持等待，等待进一步指令。");
                    break;
                }

                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，放行许可，目的地{auth.Destination}，经由{auth.RouteOrDepartureProcedure}，初始高度{FormatAltitude(auth.InitialAltitudeFeet!.Value)}，应答机{auth.Squawk}，请复诵。");
                AddReadback(readbacks, "Callsign", callsign);
                AddReadback(readbacks, "Destination", auth.Destination!);
                AddReadback(readbacks, "RouteOrDepartureProcedure", auth.RouteOrDepartureProcedure!);
                AddReadback(readbacks, "InitialAltitude", auth.InitialAltitudeFeet!.Value.ToString(Invariant));
                AddReadback(readbacks, "Squawk", auth.Squawk!);
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.PushbackRequest:
                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，推出申请收到。请确认周围区域安全，保持等待推出指令。");
                break;

            case AtcPhraseologyScenario.PushbackInstruction:
            {
                if (!EnsureInstructionAuthorization("推出许可", "请保持等待，等待进一步指令"))
                    break;

                // A pushback authorization never authorizes taxi movement.
                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，可以推出，推出后等待滑行指令。");
                AddReadback(readbacks, "Callsign", callsign);
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.TaxiRequest:
                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，滑行申请收到。请报告停机位、目标跑道、滑行路线和等待点，保持当前位置。");
                break;

            case AtcPhraseologyScenario.TaxiInstruction:
            {
                if (!EnsureInstructionAuthorization("滑行许可", "请保持当前位置，等待进一步指令"))
                    break;

                var auth = authorized!;
                var valid = true;
                if (string.IsNullOrWhiteSpace(auth.TaxiRoute))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.TaxiRouteMissing, "滑行指令缺少滑行路线。");
                    valid = false;
                }
                if (string.IsNullOrWhiteSpace(auth.HoldShortPoint))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.TaxiHoldPointMissing, "滑行指令缺少等待点。");
                    valid = false;
                }
                if (string.IsNullOrWhiteSpace(auth.Runway))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.RunwayMissing, "滑行指令缺少跑道。");
                    valid = false;
                }
                else if (!TryNormalizeRunway(auth.Runway, out _))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.RunwayInvalid, "滑行指令跑道格式无效。");
                    valid = false;
                }

                if (!valid)
                {
                    Hold($"{spokenCallsign}，滑行指令数据不完整，待核实，请保持当前位置，等待进一步指令。");
                    break;
                }

                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，沿{auth.TaxiRoute}滑行至{auth.HoldShortPoint}等待，使用{FormatRunway(auth.Runway!)}。");
                AddReadback(readbacks, "Callsign", callsign);
                AddReadback(readbacks, "TaxiRoute", auth.TaxiRoute!);
                AddReadback(readbacks, "HoldShortPoint", auth.HoldShortPoint!);
                AddReadback(readbacks, "Runway", auth.Runway!);
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.ReadyForDeparture:
                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，准备好报告收到，请保持当前位置，等待明确的起飞许可。");
                break;

            case AtcPhraseologyScenario.LineUpAndWaitInstruction:
            {
                if (!EnsureInstructionAuthorization("进跑道等待指令", "请保持跑道外等待"))
                    break;

                if (!TryRequireRunway(authorized!.Runway, out var runwayText))
                {
                    AddRunwayIssue(authorized!.Runway, issues);
                    Hold($"{spokenCallsign}，进跑道等待指令数据不完整，待核实，请保持跑道外等待。");
                    break;
                }

                AddCurrentLine(AtcPhraseologyLineKind.Broadcast, $"{spokenCallsign}，{runwayText}，进跑道等待。");
                AddReadback(readbacks, "Callsign", callsign);
                AddReadback(readbacks, "Runway", authorized!.Runway!);
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.TakeoffInstruction:
            {
                if (!EnsureInstructionAuthorization("起飞许可", "请保持等待"))
                    break;

                var auth = authorized!;
                var valid = true;
                if (!TryRequireRunway(auth.Runway, out var runwayText))
                {
                    AddRunwayIssue(auth.Runway, issues);
                    valid = false;
                }
                if (!TryRequireWind(auth.WindDirectionDegrees, auth.WindSpeedKnots, out var windText))
                {
                    AddWindIssue(auth.WindDirectionDegrees, auth.WindSpeedKnots, issues);
                    valid = false;
                }

                if (!valid)
                {
                    Hold($"{spokenCallsign}，起飞许可数据不完整，待核实，请保持等待。");
                    break;
                }

                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，{runwayText}，{windText}，可以起飞。");
                AddReadback(readbacks, "Callsign", callsign);
                AddReadback(readbacks, "Runway", auth.Runway!);
                AddReadback(readbacks, "WindDirection", auth.WindDirectionDegrees!.Value.ToString(Invariant), required: false);
                AddReadback(readbacks, "WindSpeed", auth.WindSpeedKnots!.Value.ToString(Invariant), required: false);
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.DepartureInstruction:
            {
                if (!EnsureInstructionAuthorization("离场指令", "请保持当前高度和航向，等待进一步指令"))
                    break;

                var auth = authorized!;
                var clauses = new List<string>();
                var valid = true;
                if (auth.AssignedAltitudeFeet is not null)
                {
                    if (!IsValidAltitude(auth.AssignedAltitudeFeet.Value))
                    {
                        AddIssue(issues, AtcPhraseologyIssueCodes.AltitudeInvalid, "离场指令高度超出可识别范围。");
                        valid = false;
                    }
                    else if ((!Enum.IsDefined(auth.AltitudeInstruction) || auth.AltitudeInstruction == AtcPhraseologyAltitudeInstruction.None))
                    {
                        AddIssue(issues, AtcPhraseologyIssueCodes.AltitudeDirectionMissing, "离场指令缺少上升、下降或保持方向。");
                        valid = false;
                    }
                    else
                    {
                        clauses.Add(FormatAltitudeClause(auth.AltitudeInstruction, auth.AssignedAltitudeFeet.Value));
                    }
                }
                if (auth.AssignedHeadingDegrees is not null)
                {
                    if (!IsValidHeading(auth.AssignedHeadingDegrees.Value))
                    {
                        AddIssue(issues, AtcPhraseologyIssueCodes.HeadingInvalid, "离场指令航向超出可识别范围。");
                        valid = false;
                    }
                    else
                    {
                        clauses.Add($"航向{auth.AssignedHeadingDegrees.Value.ToString("000", Invariant)}度");
                    }
                }
                if (auth.AltitudeInstruction != AtcPhraseologyAltitudeInstruction.None
                    && auth.AssignedAltitudeFeet is null)
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.AltitudeMissing, "离场指令缺少指定高度。");
                    valid = false;
                }
                if (clauses.Count == 0)
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.DepartureInstructionMissing, "离场指令缺少爬升高度或航向。");
                    valid = false;
                }

                if (!valid)
                {
                    Hold($"{spokenCallsign}，离场指令数据不完整，待核实，请保持当前高度和航向，等待进一步指令。");
                    break;
                }

                AddCurrentLine(AtcPhraseologyLineKind.Broadcast, $"{spokenCallsign}，{string.Join("，", clauses)}。");
                AddReadback(readbacks, "Callsign", callsign);
                if (auth.AssignedAltitudeFeet is not null)
                {
                    AddReadback(readbacks, "Altitude", auth.AssignedAltitudeFeet.Value.ToString(Invariant));
                    AddReadback(readbacks, "AltitudeInstruction", auth.AltitudeInstruction.ToString());
                }
                if (auth.AssignedHeadingDegrees is not null)
                    AddReadback(readbacks, "Heading", auth.AssignedHeadingDegrees.Value.ToString(Invariant));
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.CenterInstruction:
            {
                if (!EnsureInstructionAuthorization("区调指令", "请保持当前高度和航向，等待进一步指令"))
                    break;

                var auth = authorized!;
                var clauses = new List<string>();
                var valid = true;
                if (auth.AssignedAltitudeFeet is not null)
                {
                    if (!IsValidAltitude(auth.AssignedAltitudeFeet.Value))
                    {
                        AddIssue(issues, AtcPhraseologyIssueCodes.AltitudeInvalid, "区调指令高度超出可识别范围。");
                        valid = false;
                    }
                    else if ((!Enum.IsDefined(auth.AltitudeInstruction) || auth.AltitudeInstruction == AtcPhraseologyAltitudeInstruction.None))
                    {
                        AddIssue(issues, AtcPhraseologyIssueCodes.AltitudeDirectionMissing, "区调指令缺少上升、下降或保持方向。");
                        valid = false;
                    }
                    else
                    {
                        clauses.Add(FormatAltitudeClause(auth.AltitudeInstruction, auth.AssignedAltitudeFeet.Value));
                    }
                }
                if (auth.AltitudeInstruction != AtcPhraseologyAltitudeInstruction.None
                    && auth.AssignedAltitudeFeet is null)
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.AltitudeMissing, "区调指令缺少指定高度。");
                    valid = false;
                }
                if (!string.IsNullOrWhiteSpace(auth.DirectToFix))
                    clauses.Add($"直飞{auth.DirectToFix}");
                if (auth.AssignedHeadingDegrees is not null)
                {
                    if (!IsValidHeading(auth.AssignedHeadingDegrees.Value))
                    {
                        AddIssue(issues, AtcPhraseologyIssueCodes.HeadingInvalid, "区调指令航向超出可识别范围。");
                        valid = false;
                    }
                    else
                    {
                        clauses.Add($"航向{auth.AssignedHeadingDegrees.Value.ToString("000", Invariant)}度");
                    }
                }
                if (auth.AssignedSpeedKnots is not null)
                {
                    if (!IsValidSpeed(auth.AssignedSpeedKnots.Value))
                    {
                        AddIssue(issues, AtcPhraseologyIssueCodes.SpeedInvalid, "区调指令速度超出可识别范围。");
                        valid = false;
                    }
                    else
                    {
                        clauses.Add($"速度{auth.AssignedSpeedKnots.Value.ToString(Invariant)}节");
                    }
                }

                if (clauses.Count == 0)
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.CenterInstructionMissing, "区调指令缺少高度、直飞、速度或航向。");
                    valid = false;
                }

                if (!valid)
                {
                    Hold($"{spokenCallsign}，区调指令数据不完整，待核实，请保持当前高度和航向，等待进一步指令。");
                    break;
                }

                if (clauses.Count > 0)
                    AddCurrentLine(AtcPhraseologyLineKind.Broadcast, $"{spokenCallsign}，{string.Join("，", clauses)}。");
                AddReadback(readbacks, "Callsign", callsign);
                if (auth.AssignedAltitudeFeet is not null)
                {
                    AddReadback(readbacks, "Altitude", auth.AssignedAltitudeFeet.Value.ToString(Invariant));
                    AddReadback(readbacks, "AltitudeInstruction", auth.AltitudeInstruction.ToString());
                }
                if (!string.IsNullOrWhiteSpace(auth.DirectToFix))
                    AddReadback(readbacks, "DirectToFix", auth.DirectToFix);
                if (auth.AssignedHeadingDegrees is not null)
                    AddReadback(readbacks, "Heading", auth.AssignedHeadingDegrees.Value.ToString(Invariant));
                if (auth.AssignedSpeedKnots is not null)
                    AddReadback(readbacks, "Speed", auth.AssignedSpeedKnots.Value.ToString(Invariant));
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.ApproachInstruction:
            {
                if (!EnsureInstructionAuthorization("进近引导", "请保持当前高度，等待进一步指令"))
                    break;

                var auth = authorized!;
                var valid = true;
                if (string.IsNullOrWhiteSpace(auth.ApproachGuidance))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.ApproachGuidanceMissing, "进近指令缺少进近引导内容。");
                    valid = false;
                }
                if (!TryRequireRunway(auth.Runway, out var runwayText))
                {
                    AddRunwayIssue(auth.Runway, issues);
                    valid = false;
                    runwayText = string.Empty;
                }
                var extra = new List<string>();
                if (auth.AssignedAltitudeFeet is not null)
                {
                    if (!IsValidAltitude(auth.AssignedAltitudeFeet.Value)
                        || (!Enum.IsDefined(auth.AltitudeInstruction) || auth.AltitudeInstruction == AtcPhraseologyAltitudeInstruction.None))
                    {
                        AddIssue(issues, AtcPhraseologyIssueCodes.AltitudeInvalid, "进近引导高度或高度方向无效。");
                        valid = false;
                    }
                    else
                    {
                        extra.Add(FormatAltitudeClause(auth.AltitudeInstruction, auth.AssignedAltitudeFeet.Value));
                    }
                }
                if (auth.AssignedHeadingDegrees is not null)
                {
                    if (!IsValidHeading(auth.AssignedHeadingDegrees.Value))
                    {
                        AddIssue(issues, AtcPhraseologyIssueCodes.HeadingInvalid, "进近引导航向超出可识别范围。");
                        valid = false;
                    }
                    else
                    {
                        extra.Add($"航向{auth.AssignedHeadingDegrees.Value.ToString("000", Invariant)}度");
                    }
                }
                if (auth.AssignedSpeedKnots is not null)
                {
                    if (!IsValidSpeed(auth.AssignedSpeedKnots.Value))
                    {
                        AddIssue(issues, AtcPhraseologyIssueCodes.SpeedInvalid, "进近引导速度超出可识别范围。");
                        valid = false;
                    }
                    else
                    {
                        extra.Add($"速度{auth.AssignedSpeedKnots.Value.ToString(Invariant)}节");
                    }
                }

                if (auth.AltitudeInstruction != AtcPhraseologyAltitudeInstruction.None
                    && auth.AssignedAltitudeFeet is null)
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.AltitudeMissing, "进近引导缺少指定高度。");
                    valid = false;
                }

                if (!valid || string.IsNullOrWhiteSpace(auth.ApproachGuidance))
                {
                    Hold($"{spokenCallsign}，进近引导数据不完整，待核实，请保持当前高度，等待进一步指令。");
                    break;
                }

                var approachText = auth.ApproachGuidance!.EndsWith("进近", StringComparison.Ordinal)
                    ? $"沿{auth.ApproachGuidance}"
                    : $"沿{auth.ApproachGuidance}进近";
                var text = $"{spokenCallsign}，{approachText}，{runwayText}";
                if (extra.Count > 0)
                    text += "，" + string.Join("，", extra);
                AddCurrentLine(AtcPhraseologyLineKind.Broadcast, text + "。");
                AddReadback(readbacks, "Callsign", callsign);
                AddReadback(readbacks, "ApproachGuidance", auth.ApproachGuidance!);
                AddReadback(readbacks, "Runway", auth.Runway!);
                if (auth.AssignedAltitudeFeet is not null)
                    AddReadback(readbacks, "Altitude", auth.AssignedAltitudeFeet.Value.ToString(Invariant));
                if (auth.AssignedHeadingDegrees is not null)
                    AddReadback(readbacks, "Heading", auth.AssignedHeadingDegrees.Value.ToString(Invariant));
                if (auth.AssignedSpeedKnots is not null)
                    AddReadback(readbacks, "Speed", auth.AssignedSpeedKnots.Value.ToString(Invariant));
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.LandingInstruction:
            {
                if (!EnsureInstructionAuthorization("着陆许可", "请保持等待"))
                    break;

                var auth = authorized!;
                var valid = true;
                if (!TryRequireRunway(auth.Runway, out var runwayText))
                {
                    AddRunwayIssue(auth.Runway, issues);
                    valid = false;
                }
                if (!TryRequireWind(auth.WindDirectionDegrees, auth.WindSpeedKnots, out var windText))
                {
                    AddWindIssue(auth.WindDirectionDegrees, auth.WindSpeedKnots, issues);
                    valid = false;
                }

                if (!valid)
                {
                    Hold($"{spokenCallsign}，着陆许可数据不完整，待核实，请保持等待。");
                    break;
                }

                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，{runwayText}，{windText}，可以着陆。");
                AddReadback(readbacks, "Callsign", callsign);
                AddReadback(readbacks, "Runway", auth.Runway!);
                AddReadback(readbacks, "WindDirection", auth.WindDirectionDegrees!.Value.ToString(Invariant), required: false);
                AddReadback(readbacks, "WindSpeed", auth.WindSpeedKnots!.Value.ToString(Invariant), required: false);
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.RunwayCrossingInstruction:
            {
                if (!EnsureInstructionAuthorization("穿越跑道许可", "请保持跑道外等待"))
                    break;

                if (!TryRequireRunway(authorized!.Runway, out var runwayText))
                {
                    AddRunwayIssue(authorized!.Runway, issues);
                    Hold($"{spokenCallsign}，穿越跑道许可数据不完整，待核实，请保持跑道外等待。");
                    break;
                }

                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，可以穿过{runwayText}，注意观察。");
                AddReadback(readbacks, "Callsign", callsign);
                AddReadback(readbacks, "Runway", authorized!.Runway!);
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.GoAroundReport:
                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，复飞报告收到，保持复飞航迹，等待进一步指令。");
                break;

            case AtcPhraseologyScenario.CancelClearance:
            {
                if (!EnsureInstructionAuthorization("取消许可指令", "请保持当前状态，等待进一步指令"))
                    break;

                var auth = authorized!;
                if (string.IsNullOrWhiteSpace(auth.CancelledClearance))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.CancelTypeMissing, "取消许可指令缺少被取消的许可类型。");
                    Hold($"{spokenCallsign}，取消许可指令数据不完整，待核实，请保持当前状态，等待进一步指令。");
                    break;
                }

                AddCurrentLine(
                    AtcPhraseologyLineKind.Broadcast,
                    $"{spokenCallsign}，取消{auth.CancelledClearance}许可，等待进一步指令。");
                AddReadback(readbacks, "Callsign", callsign);
                AddReadback(readbacks, "CancelledClearance", auth.CancelledClearance!);
                clearanceAuthorized = true;
                break;
            }

            case AtcPhraseologyScenario.Handoff:
            {
                if (route.NaturalEndpoint && route.Current is not null)
                {
                    AddCurrentLine(
                        AtcPhraseologyLineKind.Broadcast,
                        $"{spokenCallsign}，当前已是本航线最后管制段，无后续移交，等待进一步指挥。");
                    break;
                }

                if (route.Next is null || !IsValidSegment(route.Next))
                {
                    AppendHandoffFailure();
                    break;
                }

                if (!callsignKnown || (!preview && !verifiedHandoff))
                {
                    AddIssue(issues, "HANDOFF_AUTHORIZATION_MISSING",
                        "缺少当前会话已核验且未撤销的交接授权。");
                    Hold($"{spokenCallsign}，交接尚未核实，保持当前频率等待进一步指挥。");
                    break;
                }

                var condition = ResolveHandoffCondition(request, route);
                var conditionPrefix = condition switch
                {
                    AtcPhraseologyHandoffCondition.AfterTakeoff => "起飞后",
                    AtcPhraseologyHandoffCondition.AfterLanding => "落地后",
                    AtcPhraseologyHandoffCondition.AfterEstablished => "建立后",
                    AtcPhraseologyHandoffCondition.AfterGoAround => "复飞后",
                    _ => string.Empty
                };
                AddNextLine(
                    $"{spokenCallsign}，{conditionPrefix}联系{route.Next.DisplayName}，频率{FormatFrequency(route.Next.FrequencyMHz)}。");
                AddReadback(readbacks, "NextController", route.Next.DisplayName);
                AddReadback(readbacks, "NextFrequency", FormatFrequency(route.Next.FrequencyMHz));
                appliedHandoffCondition = condition;
                break;
            }

            case AtcPhraseologyScenario.ReadbackCorrection:
            {
                var readbackCase = request.ReadbackCase;
                if (readbackCase?.Instruction is null || readbackCase.Verification is null)
                {
                    AddIssue(
                        issues,
                        AtcPhraseologyIssueCodes.ReadbackCaseMissing,
                        "缺少原始指令或已校验复诵结果，不能生成纠错话术。");
                    Hold($"{spokenCallsign}，复诵纠错数据不完整，请重新完整复诵，等待进一步指令。");
                    break;
                }

                ReadbackCorrectionResult correction;
                try
                {
                    correction = _readbackCorrectionBuilder.Build(
                        readbackCase.Instruction,
                        readbackCase.Verification,
                        AtcPhraseologyLanguage.Chinese);
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
                {
                    AddIssue(
                        issues,
                        AtcPhraseologyIssueCodes.ReadbackVerificationInvalid,
                        "复诵纠错输入无效，未生成纠错话术。");
                    Hold($"{spokenCallsign}，复诵纠错数据不完整，请重新完整复诵，等待进一步指令。");
                    break;
                }

                if (correction.Status is not (
                    ReadbackCorrectionStatus.CorrectionRequired
                    or ReadbackCorrectionStatus.NoCorrectionRequired))
                {
                    AddIssue(
                        issues,
                        AtcPhraseologyIssueCodes.ReadbackVerificationInvalid,
                        "复诵纠错结果无效或缺少待复诵指令。");
                    Hold($"{spokenCallsign}，复诵纠错数据不完整，请重新完整复诵，等待进一步指令。");
                    break;
                }

                if (string.IsNullOrWhiteSpace(correction.Text))
                {
                    AddIssue(
                        issues,
                        AtcPhraseologyIssueCodes.ReadbackVerificationInvalid,
                        "复诵纠错话术为空，未生成播报。");
                    Hold($"{spokenCallsign}，复诵纠错数据不完整，请重新完整复诵，等待进一步指令。");
                    break;
                }

                AddCurrentLine(AtcPhraseologyLineKind.ReadbackCorrection, correction.Text);
                break;
            }

            case AtcPhraseologyScenario.ReportAltitude:
            {
                if (!reported.ReportedAltitudeFeet.HasValue)
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.ReportAltitudeMissing, "缺少飞行员报告高度。");
                    Hold($"{spokenCallsign}，请重复报告高度，单位为英尺。");
                }
                else if (!IsValidAltitude(reported.ReportedAltitudeFeet.Value))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.AltitudeInvalid, "飞行员报告高度超出可识别范围。");
                    Hold($"{spokenCallsign}，请重复报告高度，单位为英尺。");
                }
                else
                {
                    AddCurrentLine(
                        AtcPhraseologyLineKind.Broadcast,
                        $"{spokenCallsign}，收到，报告高度{FormatAltitude(reported.ReportedAltitudeFeet.Value)}。");
                }
                break;
            }

            case AtcPhraseologyScenario.ReportSpeed:
            {
                if (!reported.ReportedSpeedKnots.HasValue)
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.ReportSpeedMissing, "缺少飞行员报告速度。");
                    Hold($"{spokenCallsign}，请重复报告速度，单位为节。");
                }
                else if (!IsValidSpeed(reported.ReportedSpeedKnots.Value))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.SpeedInvalid, "飞行员报告速度超出可识别范围。");
                    Hold($"{spokenCallsign}，请重复报告速度，单位为节。");
                }
                else
                {
                    AddCurrentLine(
                        AtcPhraseologyLineKind.Broadcast,
                        $"{spokenCallsign}，收到，报告速度{reported.ReportedSpeedKnots.Value.ToString(Invariant)}节。");
                }
                break;
            }

            case AtcPhraseologyScenario.ReportHeading:
            {
                if (!reported.ReportedHeadingDegrees.HasValue)
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.ReportHeadingMissing, "缺少飞行员报告航向。");
                    Hold($"{spokenCallsign}，请重复报告航向，单位为度。");
                }
                else if (!IsValidHeading(reported.ReportedHeadingDegrees.Value))
                {
                    AddIssue(issues, AtcPhraseologyIssueCodes.HeadingInvalid, "飞行员报告航向超出可识别范围。");
                    Hold($"{spokenCallsign}，请重复报告航向，单位为度。");
                }
                else
                {
                    AddCurrentLine(
                        AtcPhraseologyLineKind.Broadcast,
                        $"{spokenCallsign}，收到，报告航向{reported.ReportedHeadingDegrees.Value.ToString("000", Invariant)}度。");
                }
                break;
            }

            default:
                AddIssue(issues, AtcPhraseologyIssueCodes.IntentUnrecognized, "未能识别管制话术场景。");
                AddCurrentLine(
                    AtcPhraseologyLineKind.Degraded,
                    $"{spokenCallsign}，未能识别意图，请使用标准用语重新呼叫。");
                break;
        }

        var broadcastBlocked = lines.Any(line => ContainsForbiddenBroadcastText(line.Text))
            || readbacks.Any(item => ContainsForbiddenBroadcastText(item.Field)
                || ContainsForbiddenBroadcastText(item.Value));
        if (broadcastBlocked)
        {
            AddIssue(
                issues,
                AtcPhraseologyIssueCodes.ForbiddenBroadcastText,
                "播报数据包含内部用语，已阻止原话术输出。");
            lines.Clear();
            lines.Add(new AtcPhraseologyLine(
                1,
                AtcPhraseologyLineKind.Degraded,
                "航空器，当前数据不可用于播报，请人工核实。",
                route.Current?.UnitId,
                route.Current?.DisplayName,
                route.Current?.FrequencyMHz));
            readbacks.Clear();
            clearanceAuthorized = false;
            authorized = null;
            appliedHandoffCondition = null;
        }

        var requiresValidation = ScenarioRequiresOperationalValidation(scenario)
            || (!preview && scenario == AtcPhraseologyScenario.Handoff && !route.NaturalEndpoint);
        var status = issues.Count > 0
            ? AtcPhraseologyStatus.Degraded
            : AtcPhraseologyStatus.Ready;

        var notes = new List<string>();
        if (preview)
            notes.Add("仅供离线模板测试，未签发许可或授权转频。");
        if (scenario == AtcPhraseologyScenario.Handoff && verifiedHandoff && appliedHandoffCondition is not null)
            notes.Add("移交文本由当前 V2 交接状态核验生成，不执行无线电写入。");
        if (scenario == AtcPhraseologyScenario.ReadbackCorrection)
            notes.Add("本话术仅纠正复诵，不改变待执行许可。");
        else if (requiresValidation)
            notes.Add(clearanceAuthorized
                ? preview ? "测试夹具仅验证格式。" : "指令话术依据会话消费的管制授权生成，模板不自行判定许可。"
                : "未生成许可或通行指令；缺少已核验授权上下文或关键数据时保持等待。");
        else
            notes.Add("本话术不包含飞行许可；模板不自行判定许可。");
        notes.Add("飞行员报告值（Reported*）仅用于复述或提示，不作为许可依据。");
        if (route.Current is not null)
            notes.Add("管制单位与频率来自项目内置现实管制区划数据，频率为项目自有频点。");
        if (issues.Count > 0)
            notes.Add("存在缺失、待核实或降级项，已按安全边界保守输出。");

        return new AtcPhraseologyResult
        {
            Status = status,
            Scenario = scenario,
            Callsign = callsign,
            SpokenCallsign = spokenCallsign,
            Station = atcRequest.Station,
            RecognizedIntent = atcRequest.Intent,
            RecognitionConfidence = atcRequest.Confidence,
            Lines = lines.ToArray(),
            ExpectedReadbacks = readbacks.ToArray(),
            Issues = issues.ToArray(),
            ControllerUnitId = route.Current?.UnitId,
            ControllerUnitDisplayName = route.Current?.DisplayName,
            FrequencyMHz = route.Current?.FrequencyMHz,
            FrequencySpacingKHz = route.Current?.SpacingKHz,
            NextControllerUnitId = route.Next?.UnitId,
            NextControllerUnitDisplayName = route.Next?.DisplayName,
            NextFrequencyMHz = route.Next?.FrequencyMHz,
            CurrentSegmentId = route.Current?.SegmentId,
            NextSegmentId = route.Next?.SegmentId,
            RouteId = route.RouteId,
            IsNaturalRouteEndpoint = route.NaturalEndpoint,
            HandoffCondition = appliedHandoffCondition,
            RequiresOperationalValidation = requiresValidation,
            SafetyNote = new AtcPhraseologySafetyNote
            {
                Summary = preview
                    ? "离线模板测试预览，不代表许可已签发。"
                    : clearanceAuthorized
                    ? "已依据会话消费的管制授权生成指令话术，不自行判定许可。"
                    : requiresValidation
                        ? "缺少已核验授权上下文或关键数据，仅输出保守等待或人工接管话术。"
                        : "该话术为信息或确认类话术，不包含飞行许可。",
                Notes = notes.ToArray(),
                IsClearanceAuthorized = clearanceAuthorized && verifiedClearance && !preview
            },
            ReportedValues = reported,
            AuthorizedValues = clearanceAuthorized && verifiedClearance && !preview ? authorized : null
        };
    }

    private static AtcPhraseologyScenario ResolveScenario(
        AtcPhraseologyTemplateRequest request,
        AtcRequest atcRequest)
    {
        if (request.Scenario is not null)
            return request.Scenario.Value;

        if (request.ClearanceContext is not null
            && request.ClearanceContext.Scenario != AtcPhraseologyScenario.Unknown)
            return request.ClearanceContext.Scenario;

        return atcRequest.Intent switch
        {
            AtcIntent.CheckIn => AtcPhraseologyScenario.CheckIn,
            AtcIntent.RequestDepartureClearance => AtcPhraseologyScenario.ClearanceRequest,
            AtcIntent.RequestPushback => AtcPhraseologyScenario.PushbackRequest,
            AtcIntent.RequestTaxi => AtcPhraseologyScenario.TaxiRequest,
            AtcIntent.ReadyForDeparture => AtcPhraseologyScenario.ReadyForDeparture,
            AtcIntent.RequestTakeoff => AtcPhraseologyScenario.TakeoffInstruction,
            AtcIntent.RequestLanding => AtcPhraseologyScenario.LandingInstruction,
            AtcIntent.GoAround => AtcPhraseologyScenario.GoAroundReport,
            AtcIntent.ReportAltitude => AtcPhraseologyScenario.ReportAltitude,
            AtcIntent.ReportSpeed => AtcPhraseologyScenario.ReportSpeed,
            AtcIntent.ReportHeading => AtcPhraseologyScenario.ReportHeading,
            _ => AtcPhraseologyScenario.Unknown
        };
    }

    private static AtcPhraseologyHandoffCondition ResolveHandoffCondition(
        AtcPhraseologyTemplateRequest request,
        RouteBinding route)
    {
        // An explicit request condition is authoritative; the clearance
        // context scenario and route unit kinds are fallbacks only.
        if (request.HandoffCondition is { } explicitCondition)
            return explicitCondition;

        var contextScenario = request.ClearanceContext?.Scenario ?? AtcPhraseologyScenario.Unknown;
        switch (contextScenario)
        {
            case AtcPhraseologyScenario.TakeoffInstruction:
                return AtcPhraseologyHandoffCondition.AfterTakeoff;
            case AtcPhraseologyScenario.LandingInstruction:
                return AtcPhraseologyHandoffCondition.AfterLanding;
            case AtcPhraseologyScenario.ApproachInstruction:
                return AtcPhraseologyHandoffCondition.AfterEstablished;
            case AtcPhraseologyScenario.GoAroundReport:
                return AtcPhraseologyHandoffCondition.AfterGoAround;
        }

        if (route.Current?.UnitKind == AtcAirspaceUnitKind.Tower
            && route.Next?.UnitKind == AtcAirspaceUnitKind.Departure)
            return AtcPhraseologyHandoffCondition.AfterTakeoff;
        if (route.Current?.UnitKind == AtcAirspaceUnitKind.Tower
            && route.Next?.UnitKind == AtcAirspaceUnitKind.Ground)
            return AtcPhraseologyHandoffCondition.AfterLanding;
        if (route.Current?.UnitKind == AtcAirspaceUnitKind.Approach
            && route.Next?.UnitKind == AtcAirspaceUnitKind.Tower)
            return AtcPhraseologyHandoffCondition.AfterEstablished;
        return AtcPhraseologyHandoffCondition.Immediate;
    }

    private static AtcPhraseologyAuthorizedValues? BuildAuthorized(
        AtcPhraseologyClearanceContext context,
        List<AtcPhraseologyIssue> issues)
    {
        return new AtcPhraseologyAuthorizedValues
        {
            Destination = NormalizeAuthorizedField(context.Destination, issues),
            RouteOrDepartureProcedure = NormalizeAuthorizedField(context.RouteOrDepartureProcedure, issues),
            InitialAltitudeFeet = context.InitialAltitudeFeet,
            Squawk = NormalizeAuthorizedField(context.Squawk, issues),
            Stand = NormalizeAuthorizedField(context.Stand, issues),
            TaxiRoute = NormalizeAuthorizedField(context.TaxiRoute, issues),
            HoldShortPoint = NormalizeAuthorizedField(context.HoldShortPoint, issues),
            Runway = NormalizeAuthorizedField(context.Runway, issues),
            AssignedAltitudeFeet = context.AssignedAltitudeFeet,
            AltitudeInstruction = context.AltitudeInstruction,
            AssignedHeadingDegrees = context.AssignedHeadingDegrees,
            AssignedSpeedKnots = context.AssignedSpeedKnots,
            DirectToFix = NormalizeAuthorizedField(context.DirectToFix, issues),
            ApproachGuidance = NormalizeAuthorizedField(context.ApproachGuidance, issues),
            WindDirectionDegrees = context.WindDirectionDegrees,
            WindSpeedKnots = context.WindSpeedKnots,
            CancelledClearance = NormalizeAuthorizedField(context.CancelledClearance, issues)
        };
    }

    private static RouteBinding ResolveRoute(
        AtcPhraseologyTemplateRequest request,
        List<AtcPhraseologyIssue> issues,
        bool preview)
    {
        var resolution = request.RouteResolution;
        if (resolution is null)
            return RouteBinding.None;

        if (resolution.Status != RealAtcRouteStatus.Available || resolution.Issues.Count > 0)
        {
            foreach (var issue in resolution.Issues)
                AddIssue(issues, issue.Code, issue.Message);
            if (resolution.Issues.Count == 0)
                AddIssue(issues, AtcPhraseologyIssueCodes.RouteSegmentInvalid, "航线解析结果不可用。");
            return new RouteBinding(true, resolution.RouteId, null, null, true);
        }

        if (!preview && !RealAtcRouteResolver.IsVerifiedForBroadcast(resolution))
        {
            AddIssue(issues, AtcPhraseologyIssueCodes.RouteSegmentInvalid,
                "航线未绑定经正式频率计划校验的原始解析结果。");
            return new RouteBinding(true, resolution.RouteId, null, null, true);
        }

        var segments = resolution.Segments;
        if (segments is null || segments.Count == 0)
        {
            AddIssue(
                issues,
                AtcPhraseologyIssueCodes.RouteSegmentsMissing,
                "现实管制链没有任何移交段。");
            return new RouteBinding(true, resolution.RouteId, null, null, true);
        }

        if (request.CurrentSegmentIndex is not int index || index < 0 || index >= segments.Count)
        {
            AddIssue(
                issues,
                AtcPhraseologyIssueCodes.CurrentSegmentIndexInvalid,
                "当前管制段索引缺失或超出已解析管制链范围。");
            return new RouteBinding(true, resolution.RouteId, null, null, true);
        }

        var current = segments[index];
        if (!IsValidSegment(current))
        {
            AddIssue(
                issues,
                AtcPhraseologyIssueCodes.RouteSegmentInvalid,
                "当前管制段缺少可用的单位名称或频点。");
            return new RouteBinding(true, resolution.RouteId, null, null, true);
        }

        if (index + 1 >= segments.Count)
        {
            if (!string.IsNullOrWhiteSpace(current.HandoffToNextSegmentId))
            {
                AddIssue(
                    issues,
                    AtcPhraseologyIssueCodes.HandoffChainMismatch,
                    "当前管制段声明有下一段，但已解析管制链中没有下一段。");
                return new RouteBinding(true, resolution.RouteId, current, null, true);
            }

            return new RouteBinding(
                true,
                resolution.RouteId,
                current,
                null,
                false,
                NaturalEndpoint: true);
        }

        var next = segments[index + 1];
        if (!IsValidSegment(next))
        {
            AddIssue(
                issues,
                AtcPhraseologyIssueCodes.RouteSegmentInvalid,
                "下一管制段缺少可用的单位名称或频点。");
            return new RouteBinding(true, resolution.RouteId, current, null, true);
        }

        if (string.IsNullOrWhiteSpace(current.HandoffToNextSegmentId)
            || !string.Equals(current.HandoffToNextSegmentId, next.SegmentId, StringComparison.Ordinal))
        {
            AddIssue(
                issues,
                AtcPhraseologyIssueCodes.HandoffChainMismatch,
                "当前管制段的移交目标与下一段不一致。");
            return new RouteBinding(true, resolution.RouteId, current, null, true);
        }

        return new RouteBinding(true, resolution.RouteId, current, next, false);
    }

    private static bool IsValidSegment(RealAtcResolvedSegment? segment)
    {
        if (segment is null)
            return false;
        if (string.IsNullOrWhiteSpace(segment.SegmentId)
            || string.IsNullOrWhiteSpace(segment.UnitId)
            || string.IsNullOrWhiteSpace(segment.DisplayName))
            return false;
        if (ContainsForbiddenBroadcastText(segment.DisplayName)
            || ContainsForbiddenBroadcastText(segment.UnitId))
            return false;
        return segment.FrequencyMHz is >= 118.000m and <= 136.990m
            && segment.SpacingKHz > 0
            && (segment.FrequencyMHz * 1000m) % segment.SpacingKHz == 0m
            && string.Equals(segment.FrequencyOrigin, RealAtcAirspaceValidator.ExpectedOrigin,
                StringComparison.Ordinal);
    }

    private static bool TryRequireRunway(string? runway, out string runwayText)
    {
        if (string.IsNullOrWhiteSpace(runway))
        {
            runwayText = string.Empty;
            return false;
        }

        if (!TryNormalizeRunway(runway, out _))
        {
            runwayText = string.Empty;
            return false;
        }

        runwayText = FormatRunway(runway);
        return true;
    }

    private static bool TryNormalizeRunway(string? runway, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(runway))
            return false;

        var token = runway.Trim().ToUpperInvariant();
        var match = RunwayPattern.Match(token);
        if (!match.Success)
            return false;

        if (!int.TryParse(match.Groups["number"].Value, NumberStyles.None, Invariant, out var number)
            || number is < 1 or > 36)
            return false;

        normalized = token;
        return true;
    }

    private static string FormatRunway(string runway)
    {
        var token = runway.Trim().ToUpperInvariant();
        var suffix = token[^1] is 'L' or 'R' or 'C' ? token[^1].ToString() : string.Empty;
        var numberPart = suffix.Length > 0 ? token[..^1] : token;
        // Keep the authored runway token, including a leading zero such as 09
        // or 09L; parsing to int here would silently turn it into 9.
        return suffix.Length > 0 ? $"跑道{numberPart}{suffix}" : $"跑道{numberPart}号";
    }

    private static bool TryRequireWind(int? direction, int? speed, out string? windText)
    {
        windText = null;
        if (!direction.HasValue || !speed.HasValue)
            return false;
        if (!IsValidWindDirection(direction.Value) || !IsValidWindSpeed(speed.Value))
            return false;
        windText = $"风向{direction.Value.ToString(Invariant)}度，风速{speed.Value.ToString(Invariant)}节";
        return true;
    }

    private static void AddRunwayIssue(string? runway, List<AtcPhraseologyIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(runway))
            AddIssue(issues, AtcPhraseologyIssueCodes.RunwayMissing, "缺少跑道信息。");
        else
            AddIssue(issues, AtcPhraseologyIssueCodes.RunwayInvalid, "跑道格式无效。");
    }

    private static void AddWindIssue(
        int? direction,
        int? speed,
        List<AtcPhraseologyIssue> issues)
    {
        if (!direction.HasValue || !speed.HasValue)
            AddIssue(issues, AtcPhraseologyIssueCodes.WindMissing, "缺少风向或风速。");
        else
            AddIssue(issues, AtcPhraseologyIssueCodes.WindInvalid, "风向或风速超出可识别范围。");
    }

    private static bool IsValidWindSpeed(int speed) => speed is >= 0 and <= 200;

    private static bool IsValidAltitude(int feet) => feet is >= 0 and <= 100000;
    private static bool IsValidHeading(int heading) => heading is >= 0 and <= 359;
    private static bool IsValidSpeed(int speed) => speed is >= 1 and <= 999;
    private static bool IsValidWindDirection(int direction) => direction is >= 0 and <= 360;

    private static bool IsValidSquawk(string squawk) =>
        squawk.Length == 4 && squawk.All(ch => ch is >= '0' and <= '7');

    private static string FormatAltitudeClause(AtcPhraseologyAltitudeInstruction instruction, int feet)
    {
        var verb = instruction switch
        {
            AtcPhraseologyAltitudeInstruction.Climb => "上升至",
            AtcPhraseologyAltitudeInstruction.Descend => "下降至",
            AtcPhraseologyAltitudeInstruction.Maintain => "保持",
            _ => string.Empty
        };
        return $"{verb}{FormatAltitude(feet)}";
    }

    private static string FormatAltitude(int feet) =>
        feet.ToString("0", Invariant) + "英尺";

    private static string FormatFrequency(decimal frequency) =>
        frequency.ToString("0.000", Invariant);

    private static string FormatSpokenCallsign(string callsign)
    {
        return AirlineCallsignReadout.TryRead(
            callsign,
            AtcPhraseologyLanguage.Chinese,
            out var readout)
            && !string.IsNullOrWhiteSpace(readout)
            ? readout
            : callsign;
    }

    private static string FormatStationName(string? resolvedName, AtcStation station)
    {
        if (!string.IsNullOrWhiteSpace(resolvedName))
            return resolvedName;
        return station switch
        {
            AtcStation.ClearanceDelivery => "放行席",
            AtcStation.Ground => "地面席",
            AtcStation.Apron => "机坪席",
            AtcStation.Tower => "塔台",
            AtcStation.Departure => "离场席",
            AtcStation.Approach => "进近席",
            AtcStation.Center => "区域管制席",
            _ => "管制席"
        };
    }

    private static string NormalizeText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;
        return value.Trim();
    }

    private static string? NormalizeAuthorizedField(
        string? value,
        List<AtcPhraseologyIssue> issues)
    {
        var normalized = NormalizeText(value);
        if (normalized.Length == 0)
            return null;
        if (ContainsForbiddenBroadcastText(normalized))
        {
            AddIssue(
                issues,
                AtcPhraseologyIssueCodes.ForbiddenBroadcastText,
                "授权上下文字段包含内部用语，已阻止用于播报。");
            return null;
        }
        return normalized;
    }

    private static bool ContainsForbiddenBroadcastText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        return ForbiddenBroadcastTexts.Any(marker =>
            value.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static void AddLine(
        List<AtcPhraseologyLine> lines,
        AtcPhraseologyLineKind kind,
        string text,
        RealAtcResolvedSegment? segment)
    {
        lines.Add(new AtcPhraseologyLine(
            lines.Count + 1,
            kind,
            text,
            segment?.UnitId,
            segment?.DisplayName,
            segment?.FrequencyMHz));
    }

    private static void AddReadback(
        List<AtcPhraseologyReadbackItem> readbacks,
        string field,
        string value,
        bool required = true)
    {
        if (readbacks.Any(item => string.Equals(item.Field, field, StringComparison.Ordinal)))
            return;
        readbacks.Add(new AtcPhraseologyReadbackItem(field, value, required));
    }

    private static void AddIssue(
        List<AtcPhraseologyIssue> issues,
        string code,
        string message)
    {
        if (issues.Any(item => string.Equals(item.Code, code, StringComparison.Ordinal)
            && string.Equals(item.Message, message, StringComparison.Ordinal)))
            return;
        issues.Add(new AtcPhraseologyIssue(code, message));
    }

    private static bool ScenarioRequiresOperationalValidation(AtcPhraseologyScenario scenario) =>
        scenario is AtcPhraseologyScenario.ClearanceInstruction
            or AtcPhraseologyScenario.PushbackInstruction
            or AtcPhraseologyScenario.TaxiInstruction
            or AtcPhraseologyScenario.LineUpAndWaitInstruction
            or AtcPhraseologyScenario.TakeoffInstruction
            or AtcPhraseologyScenario.DepartureInstruction
            or AtcPhraseologyScenario.CenterInstruction
            or AtcPhraseologyScenario.ApproachInstruction
            or AtcPhraseologyScenario.LandingInstruction
            or AtcPhraseologyScenario.RunwayCrossingInstruction
            or AtcPhraseologyScenario.CancelClearance;

    private sealed record RouteBinding(
        bool ResolutionSupplied,
        string? RouteId,
        RealAtcResolvedSegment? Current,
        RealAtcResolvedSegment? Next,
        bool ChainIssueEncountered,
        bool NaturalEndpoint = false)
    {
        public static RouteBinding None { get; } = new(false, null, null, null, false);
    }
}
