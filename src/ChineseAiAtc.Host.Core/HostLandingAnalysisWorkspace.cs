using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Host.Core;

/// <summary>Result of analyzing one operator-supplied landing request file.</summary>
public sealed record HostLandingAnalysisResult
{
    public bool Succeeded { get; init; }
    public string? Error { get; init; }
    public string Source { get; init; } = "request";
    public LandingAnalysisReport? Report { get; init; }
}

/// <summary>
/// Host-facing read-only landing-analysis entry (MOD-34 / R15.05-R15.07).
/// The request file supplies every sample, runway geometry, weather observation
/// and rule set; the workspace never reads MSFS/COM, never fills missing values
/// and never changes an aircraft or radio state.
/// </summary>
public sealed class HostLandingAnalysisWorkspace
{
    public const int MaximumRequestBytes = 2 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        MaxDepth = 64,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HostFlightRecordWorkspace? _records;
    private readonly LandingAnalysisService _service;

    public HostLandingAnalysisWorkspace(
        HostFlightRecordWorkspace? records = null,
        LandingAnalysisService? service = null)
    {
        _records = records;
        _service = service ?? new LandingAnalysisService();
    }

    /// <summary>Loads the most recent recorded air-to-ground transition, without
    /// importing a developer request. The same analyzer enforces evidence
    /// gaps; unknown runway, weather and missing measurements stay unknown.</summary>
    public HostLandingAnalysisResult AnalyzeLatestRecordedLanding()
    {
        if (_records is null)
            return Failed("未配置本机航班记录目录。");
        try
        {
            var archive = _records.Archive.Search(new FlightRecordQuery
            {
                Types = [FlightRecordEventType.StatusObserved]
            });
            var latest = archive.Events
                .Where(recordEvent => recordEvent.IsOnGround is not null
                    && !string.IsNullOrWhiteSpace(recordEvent.FlightId))
                .GroupBy(recordEvent => recordEvent.FlightId, StringComparer.Ordinal)
                .Select(group =>
                {
                    var events = group.OrderBy(e => e.Sequence).ThenBy(e => e.TimestampUtc).ToArray();
                    var transition = events.Zip(events.Skip(1))
                        .Where(pair => pair.First.IsOnGround == false && pair.Second.IsOnGround == true)
                        .Select(pair => (DateTimeOffset?)pair.Second.TimestampUtc).Max();
                    return (Events: events, Transition: transition);
                })
                .Where(candidate => candidate.Transition is not null)
                .OrderByDescending(candidate => candidate.Transition)
                .FirstOrDefault();
            if (latest.Events is null)
                return Failed("本机航班记录尚无可分析的空地转换；完成一次飞行后再打开。");

            var events = latest.Events;
            var report = _service.Analyze(new LandingAnalysisRequest
            {
                FlightId = events[0].FlightId,
                Callsign = events.Select(e => e.Callsign).FirstOrDefault(c => !string.IsNullOrWhiteSpace(c)) ?? "",
                Samples = events.Select(e => new LandingAnalysisSample
                {
                    TimestampUtc = e.TimestampUtc,
                    Phase = e.Phase,
                    IsOnGround = e.IsOnGround!.Value,
                    AltitudeFeet = e.AltitudeFeet,
                    VerticalSpeedFpm = e.VerticalSpeedFeetPerMinute,
                    GroundSpeedKnots = e.GroundSpeedKnots,
                    LatitudeDegrees = e.LatitudeDegrees,
                    LongitudeDegrees = e.LongitudeDegrees
                }).ToArray()
            });
            if (archive.Issues.Count > 0)
                report = report with { Issues = report.Issues.Concat(archive.Issues.Select(issue =>
                    new LandingAnalysisIssue("FlightRecordArchiveIssue", $"{issue.FileName}:{issue.LineNumber} {issue.Code}：{issue.Message}"))).ToList() };
            return new() { Succeeded = true, Source = "latest-flight-record", Report = report };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or InvalidOperationException)
        {
            return Failed($"无法读取最近着陆记录：{error.Message}");
        }
    }

    /// <summary>
    /// Reads one UTF-8 JSON request file and returns the analysis report.
    /// Any file, JSON, shape or analysis error is returned explicitly; a failed
    /// load never keeps or synthesizes a report.
    /// </summary>
    public HostLandingAnalysisResult AnalyzeFile(string filePath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return Failed("请选择着陆分析请求 JSON 文件。");

            var fullPath = Path.GetFullPath(filePath);
            var file = new FileInfo(fullPath);
            if (!file.Exists)
                return Failed("未找到着陆分析请求文件。");
            if (file.Length > MaximumRequestBytes)
                return Failed($"着陆分析请求文件超过 {MaximumRequestBytes} 字节上限。");

            var json = File.ReadAllText(fullPath);
            var request = JsonSerializer.Deserialize<LandingAnalysisRequest>(json, JsonOptions);
            if (request is null)
                return Failed("着陆分析请求内容为空。");
            if (request.Samples is null)
                return Failed("着陆分析请求的采样字段无效。");
            if (request.Samples.Any(sample => sample is null))
                return Failed("着陆分析请求包含空采样。");
            if (request.Policy is null)
                return Failed("着陆分析请求缺少有效的时间策略。");

            var source = "request";
            IReadOnlyList<FlightRecordFileIssue> recordIssues = [];
            if (request.Samples.Count == 0)
            {
                if (_records is null)
                    return Failed("着陆分析请求不包含任何采样，且未配置本机航班记录目录。");
                if (string.IsNullOrWhiteSpace(request.FlightId))
                    return Failed("着陆分析请求不包含任何采样，且未指定航班 ID。");

                var flightId = request.FlightId.Trim();
                var search = _records.Archive.Search(new FlightRecordQuery { FlightId = flightId });
                var events = search.Events
                    .Where(recordEvent =>
                        string.Equals(recordEvent.FlightId, flightId, StringComparison.Ordinal)
                        && recordEvent.Type == FlightRecordEventType.StatusObserved
                        && recordEvent.IsOnGround is not null)
                    .OrderBy(recordEvent => recordEvent.Sequence)
                    .ThenBy(recordEvent => recordEvent.TimestampUtc)
                    .ToList();
                if (events.Count == 0)
                    return Failed("本机航班记录中没有该航班的空地状态观测，未执行着陆分析。");

                var samples = events
                    .Select(recordEvent => new LandingAnalysisSample
                    {
                        TimestampUtc = recordEvent.TimestampUtc,
                        Phase = recordEvent.Phase,
                        IsOnGround = recordEvent.IsOnGround!.Value,
                        AltitudeFeet = recordEvent.AltitudeFeet,
                        VerticalSpeedFpm = recordEvent.VerticalSpeedFeetPerMinute,
                        GroundSpeedKnots = recordEvent.GroundSpeedKnots,
                        LatitudeDegrees = recordEvent.LatitudeDegrees,
                        LongitudeDegrees = recordEvent.LongitudeDegrees
                    })
                    .ToList();
                var recordedCallsign = events
                    .Select(recordEvent => recordEvent.Callsign)
                    .FirstOrDefault(callsign => !string.IsNullOrWhiteSpace(callsign));
                request = request with
                {
                    Callsign = string.IsNullOrWhiteSpace(request.Callsign)
                        ? recordedCallsign ?? string.Empty
                        : request.Callsign,
                    Samples = samples
                };
                source = "request+flight-record";
                recordIssues = search.Issues;
            }

            var report = _service.Analyze(request);
            if (recordIssues.Count > 0)
            {
                report = report with
                {
                    Issues = report.Issues
                        .Concat(recordIssues.Select(issue => new LandingAnalysisIssue(
                            "FlightRecordArchiveIssue",
                            $"{issue.FileName}:{issue.LineNumber} {issue.Code}：{issue.Message}")))
                        .ToList()
                };
            }
            return new HostLandingAnalysisResult
            {
                Succeeded = true,
                Source = source,
                Report = report
            };
        }
        catch (JsonException error)
        {
            return Failed("无法解析着陆分析请求 JSON：" + error.Message);
        }
        catch (NotSupportedException error)
        {
            return Failed("着陆分析请求包含不支持的 JSON 内容：" + error.Message);
        }
        catch (ArgumentException error)
        {
            return Failed("着陆分析请求无效：" + error.Message);
        }
        catch (IOException error)
        {
            return Failed("无法读取着陆分析请求文件：" + error.Message);
        }
        catch (UnauthorizedAccessException error)
        {
            return Failed("没有读取着陆分析请求文件的权限：" + error.Message);
        }
    }

    private static HostLandingAnalysisResult Failed(string error) => new() { Error = error };
}
