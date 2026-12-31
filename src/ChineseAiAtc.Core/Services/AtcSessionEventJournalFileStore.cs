using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Versioned, append-only JSONL storage for one ATC session per file.
/// The host chooses the local directory; this store never selects a cloud or simulator path.
/// </summary>
public sealed class AtcSessionEventJournalFileStore : IAtcSessionEventJournalSink
{
    public const int CurrentSchemaVersion = 4;
    public const int MaxEventBytes = 64 * 1024;
    public const long MaxSessionBytes = 32 * 1024 * 1024;
    public const int MaxEventsPerSession = 100_000;

    private const byte LineFeed = (byte)'\n';
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly JsonSerializerOptions SerializerOptions = CreateSerializerOptions();

    private readonly string _directoryPath;
    private readonly object _gate = new();
    private readonly Dictionary<string, long> _lastSequences = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _eventIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTimeOffset> _lastTimestamps = new(StringComparer.Ordinal);
    private readonly HashSet<string> _failedSessions = new(StringComparer.Ordinal);

    public AtcSessionEventJournalFileStore(string directoryPath)
    {
        if (string.IsNullOrWhiteSpace(directoryPath))
            throw new ArgumentException("本地事件目录不能为空。", nameof(directoryPath));

        _directoryPath = Path.GetFullPath(directoryPath);
    }

    public bool TryAppend(AtcSessionEvent item, out string errorCode)
    {
        errorCode = string.Empty;
        if (!IsValidEvent(item))
        {
            errorCode = "INVALID_EVENT";
            return false;
        }

        byte[] line;
        try
        {
            line = JsonSerializer.SerializeToUtf8Bytes(
                new JournalLine(CurrentSchemaVersion, item), SerializerOptions);
        }
        catch (Exception)
        {
            errorCode = "SERIALIZATION_FAILED";
            return false;
        }

        if (line.Length > MaxEventBytes)
        {
            errorCode = "EVENT_TOO_LARGE";
            return false;
        }

        lock (_gate)
        {
            if (_failedSessions.Contains(item.SessionId))
            {
                errorCode = "SESSION_PERSISTENCE_FAILED";
                return false;
            }

            var lastSequence = _lastSequences.GetValueOrDefault(item.SessionId);
            if (item.Sequence != lastSequence + 1)
            {
                errorCode = "SEQUENCE_MISMATCH";
                return false;
            }

            if (item.Sequence > MaxEventsPerSession)
            {
                errorCode = "EVENT_LIMIT";
                return false;
            }

            if (_eventIds.TryGetValue(item.SessionId, out var knownIds)
                && knownIds.Contains(item.EventId))
            {
                errorCode = "DUPLICATE_EVENT_ID";
                return false;
            }

            if (_lastTimestamps.TryGetValue(item.SessionId, out var previousTimestamp)
                && item.Timestamp < previousTimestamp)
            {
                errorCode = "TIMESTAMP_ORDER";
                return false;
            }

            var path = GetSessionPath(item.SessionId);
            if (lastSequence == 0 && File.Exists(path))
            {
                errorCode = "SESSION_ALREADY_EXISTS";
                return false;
            }

            if (lastSequence > 0 && !File.Exists(path))
            {
                _failedSessions.Add(item.SessionId);
                errorCode = "SESSION_FILE_MISSING";
                return false;
            }

            try
            {
                var existingBytes = lastSequence == 0 ? 0 : new FileInfo(path).Length;
                if (existingBytes + line.Length + 1 > MaxSessionBytes)
                {
                    _failedSessions.Add(item.SessionId);
                    errorCode = "SESSION_SIZE_LIMIT";
                    return false;
                }

                Directory.CreateDirectory(_directoryPath);
                using var stream = new FileStream(
                    path,
                    lastSequence == 0 ? FileMode.CreateNew : FileMode.Append,
                    FileAccess.Write,
                    FileShare.Read,
                    4096,
                    FileOptions.WriteThrough);
                stream.Write(line);
                stream.WriteByte(LineFeed);
                stream.Flush(flushToDisk: true);
                _lastSequences[item.SessionId] = item.Sequence;
                if (!_eventIds.TryGetValue(item.SessionId, out var eventIds))
                    _eventIds[item.SessionId] = eventIds = new HashSet<string>(StringComparer.Ordinal);
                eventIds.Add(item.EventId);
                _lastTimestamps[item.SessionId] = item.Timestamp;
                return true;
            }
            catch (IOException)
            {
                _failedSessions.Add(item.SessionId);
                errorCode = "STORAGE_IO";
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                _failedSessions.Add(item.SessionId);
                errorCode = "STORAGE_ACCESS";
                return false;
            }
            catch (ArgumentException)
            {
                _failedSessions.Add(item.SessionId);
                errorCode = "STORAGE_PATH";
                return false;
            }
            catch (NotSupportedException)
            {
                _failedSessions.Add(item.SessionId);
                errorCode = "STORAGE_UNSUPPORTED";
                return false;
            }
        }
    }

    public IReadOnlyList<AtcSessionEvent> ReadSession(string sessionId)
    {
        if (!IsSessionId(sessionId))
            throw new ArgumentException("会话编号格式无效。", nameof(sessionId));

        lock (_gate)
        {
            var path = GetSessionPath(sessionId);
            if (!File.Exists(path))
                throw new FileNotFoundException("未找到本地 ATC 会话记录。", path);

            var file = new FileInfo(path);
            if (file.Length is <= 0 or > MaxSessionBytes)
                throw new InvalidDataException("会话记录为空或超过允许大小。");

            var bytes = File.ReadAllBytes(path);
            if (bytes.Length == 0 || bytes[^1] != LineFeed)
                throw new InvalidDataException("会话记录末尾不完整，拒绝返回部分历史。");

            var events = new List<AtcSessionEvent>();
            var eventIds = new HashSet<string>(StringComparer.Ordinal);
            var offset = 0;
            var lastTimestamp = DateTimeOffset.MinValue;

            while (offset < bytes.Length)
            {
                var newline = Array.IndexOf(bytes, LineFeed, offset);
                if (newline < 0)
                    throw new InvalidDataException("会话记录包含未完成的事件行。");

                var length = newline - offset;
                if (length is <= 0 or > MaxEventBytes)
                    throw new InvalidDataException("会话事件行为空或超过允许大小。");

                string json;
                try
                {
                    json = StrictUtf8.GetString(bytes, offset, length);
                }
                catch (DecoderFallbackException)
                {
                    throw new InvalidDataException("会话记录不是有效 UTF-8。");
                }

                JournalLine? envelope;
                try
                {
                    using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
                    RejectDuplicateProperties(document.RootElement);
                    envelope = document.RootElement.Deserialize<JournalLine>(SerializerOptions);
                }
                catch (JsonException)
                {
                    throw new InvalidDataException("会话记录包含无效 JSON 或重复字段。");
                }

                var item = envelope?.Event;
                if (!IsSupportedSchemaVersion(envelope?.SchemaVersion)
                    || item is null
                    || !IsValidEvent(item)
                    || (envelope!.SchemaVersion < 4
                        && item.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized)
                    || item.SessionId != sessionId
                    || item.Sequence != events.Count + 1
                    || !eventIds.Add(item.EventId)
                    || item.Timestamp < lastTimestamp)
                    throw new InvalidDataException("会话记录的版本、身份、顺序或时间戳不一致。");

                events.Add(item);
                if (events.Count > MaxEventsPerSession)
                    throw new InvalidDataException("会话事件数量超过允许上限。");

                lastTimestamp = item.Timestamp;
                offset = newline + 1;
            }

            return events.AsReadOnly();
        }
    }

    /// <summary>
    /// Reconstructs pilot/controller conversation turns using their shared correlation IDs.
    /// A pilot message without a persisted response is retained as an incomplete turn.
    /// </summary>
    public IReadOnlyList<AtcCallHistoryEntry> ReadCallHistory(string sessionId)
    {
        var events = ReadSession(sessionId);
        var pilotMessages = new Dictionary<string, AtcSessionEvent>(StringComparer.Ordinal);
        var controllerResponses = new Dictionary<string, AtcSessionEvent>(StringComparer.Ordinal);

        foreach (var item in events)
        {
            if (item.Type is not (AtcSessionEventType.PilotMessageReceived
                or AtcSessionEventType.ControllerResponseGenerated))
                continue;

            if (string.IsNullOrWhiteSpace(item.CorrelationId))
                throw new InvalidDataException("通话历史缺少关联编号。");

            var target = item.Type == AtcSessionEventType.PilotMessageReceived
                ? pilotMessages
                : controllerResponses;

            if (!target.TryAdd(item.CorrelationId, item))
                throw new InvalidDataException("通话历史包含重复的关联编号。");
        }

        var entries = new List<AtcCallHistoryEntry>(pilotMessages.Count);
        foreach (var (correlationId, pilot) in pilotMessages)
        {
            controllerResponses.TryGetValue(correlationId, out var response);
            if (response is not null && response.Sequence <= pilot.Sequence)
                throw new InvalidDataException("管制回复的记录顺序早于或等于对应的飞行员通话。");

            entries.Add(new AtcCallHistoryEntry(
                pilot.SessionId,
                correlationId,
                pilot.Callsign,
                pilot.Text,
                pilot.Timestamp,
                pilot.Sequence,
                response?.Text,
                response?.Timestamp,
                response?.Sequence,
                response?.ToStation));
        }

        if (controllerResponses.Keys.Any(key => !pilotMessages.ContainsKey(key)))
            throw new InvalidDataException("通话历史包含找不到原始飞行员通话的管制回复。");

        return entries
            .OrderBy(item => item.ReceivedSequence)
            .ToList()
            .AsReadOnly();
    }

    /// <summary>
    /// Searches validated call history across all sessions, or within one selected session.
    /// Any corrupt session file aborts the search instead of returning a misleading partial result.
    /// </summary>
    public IReadOnlyList<AtcCallHistoryEntry> SearchCallHistory(AtcCallHistorySearchQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        ValidateSearchQuery(query);

        string[] sessionIds = query.SessionId is null
            ? ListSessions().Select(item => item.SessionId).ToArray()
            : new[] { query.SessionId! };

        var callsign = string.IsNullOrWhiteSpace(query.Callsign) ? null : query.Callsign.Trim();
        var searchText = string.IsNullOrWhiteSpace(query.Text) ? null : query.Text.Trim();
        var matches = new List<AtcCallHistoryEntry>();

        foreach (var sessionId in sessionIds)
        {
            foreach (var entry in ReadCallHistory(sessionId))
            {
                if (callsign is not null
                    && !string.Equals(entry.Callsign, callsign, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (query.ControllerStation is { } station && entry.ControllerStation != station)
                    continue;

                if (query.FromUtc is { } from && entry.ReceivedAtUtc < from)
                    continue;

                if (query.ToUtc is { } to && entry.ReceivedAtUtc > to)
                    continue;

                if (searchText is not null
                    && !(entry.PilotMessage?.Contains(searchText, StringComparison.OrdinalIgnoreCase) ?? false)
                    && !(entry.ControllerResponse?.Contains(searchText, StringComparison.OrdinalIgnoreCase) ?? false))
                    continue;

                matches.Add(entry);
            }
        }

        return matches
            .OrderByDescending(item => item.ReceivedAtUtc)
            .ThenBy(item => item.SessionId, StringComparer.Ordinal)
            .ThenByDescending(item => item.ReceivedSequence)
            .Take(query.MaxResults)
            .ToList()
            .AsReadOnly();
    }

    /// <summary>
    /// Exports a fully validated session as canonical versioned JSONL.
    /// The destination stream remains owned by the caller and the source journal is never modified.
    /// </summary>
    public void WriteSessionJsonLines(string sessionId, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
            throw new ArgumentException("导出目标流不可写。", nameof(destination));

        var events = ReadSession(sessionId);
        foreach (var item in events)
        {
            var line = JsonSerializer.SerializeToUtf8Bytes(
                new JournalLine(CurrentSchemaVersion, item), SerializerOptions);
            destination.Write(line);
            destination.WriteByte(LineFeed);
        }
    }

    /// <summary>
    /// Returns every readback lifecycle event in original session order, including
    /// mode changes, instruction assignment, dispatch, verification and correction.
    /// </summary>
    public IReadOnlyList<AtcSessionEvent> ReadReadbackHistory(string sessionId)
    {
        var readbackTypes = new HashSet<AtcSessionEventType>
        {
            AtcSessionEventType.ReadbackModeChanged,
            AtcSessionEventType.ReadbackInstructionAssigned,
            AtcSessionEventType.ReadbackAwaitingTrigger,
            AtcSessionEventType.ReadbackDispatched,
            AtcSessionEventType.ReadbackDispatchRejected,
            AtcSessionEventType.ReadbackVerified,
            AtcSessionEventType.ReadbackCorrectionGenerated,
            AtcSessionEventType.ReadbackPlaybackStarted,
            AtcSessionEventType.ReadbackPlaybackCompleted,
            AtcSessionEventType.ReadbackPlaybackFailed,
            AtcSessionEventType.ReadbackPlaybackCancelled
        };

        return ReadSession(sessionId)
            .Where(item => readbackTypes.Contains(item.Type))
            .ToList()
            .AsReadOnly();
    }

    /// <summary>
    /// Returns the clearance-review request, completion and cancellation events
    /// in their original append-only session order.
    /// </summary>
    public IReadOnlyList<AtcSessionEvent> ReadClearanceReviewHistory(string sessionId) =>
        ReadSession(sessionId)
            .Where(item => item.Type is
                AtcSessionEventType.OperationalClearanceReviewRequested
                or AtcSessionEventType.OperationalClearanceReviewCompleted
                or AtcSessionEventType.OperationalClearanceReviewCancelled
                or AtcSessionEventType.OperationalClearancePhraseologyAuthorized)
            .ToList()
            .AsReadOnly();

    public IReadOnlyList<AtcSessionEventJournalSummary> ListSessions()
    {
        if (!Directory.Exists(_directoryPath))
            return Array.Empty<AtcSessionEventJournalSummary>();

        var summaries = new List<AtcSessionEventJournalSummary>();
        foreach (var path in Directory.EnumerateFiles(_directoryPath, "*.jsonl", SearchOption.TopDirectoryOnly))
        {
            var sessionId = Path.GetFileNameWithoutExtension(path) ?? string.Empty;
            if (!IsSessionId(sessionId))
                throw new InvalidDataException("本地事件目录包含无法识别的会话文件名。");

            var events = ReadSession(sessionId);
            if (events.Count == 0)
                throw new InvalidDataException("本地会话文件没有事件。");

            var file = new FileInfo(path);
            summaries.Add(new(
                sessionId,
                events.Count,
                events[^1].Timestamp,
                file.Length));
        }

        return summaries
            .OrderByDescending(item => item.LastEventAt)
            .ThenBy(item => item.SessionId, StringComparer.Ordinal)
            .ToArray();
    }

    private static void ValidateSearchQuery(AtcCallHistorySearchQuery query)
    {
        if (query.SessionId is not null && !IsSessionId(query.SessionId))
            throw new ArgumentException("会话编号格式无效。", nameof(query));

        if (query.Callsign is { Length: > 32 })
            throw new ArgumentException("呼号搜索条件超过长度限制。", nameof(query));

        if (query.Text is { Length: > 512 })
            throw new ArgumentException("文本搜索条件超过长度限制。", nameof(query));

        if (query.ControllerStation is { } station
            && (!Enum.IsDefined(station) || station == AtcStation.Unknown))
            throw new ArgumentException("管制席位搜索条件无效。", nameof(query));

        if (query.FromUtc is { } from
            && (from == default || from.Offset != TimeSpan.Zero))
            throw new ArgumentException("开始时间必须是有效 UTC 时间。", nameof(query));

        if (query.ToUtc is { } to
            && (to == default || to.Offset != TimeSpan.Zero))
            throw new ArgumentException("结束时间必须是有效 UTC 时间。", nameof(query));

        if (query.FromUtc is { } lower
            && query.ToUtc is { } upper
            && lower > upper)
            throw new ArgumentException("搜索开始时间不能晚于结束时间。", nameof(query));

        if (query.MaxResults is < 1 or > 10_000)
            throw new ArgumentOutOfRangeException(nameof(query), "搜索结果数量必须在 1 至 10000 之间。");
    }

    private string GetSessionPath(string sessionId) =>
        Path.Combine(_directoryPath, sessionId + ".jsonl");

    private static bool IsValidEvent(AtcSessionEvent? item) =>
        item is not null
        && IsSessionId(item.SessionId)
        && IsSessionId(item.EventId)
        && item.Sequence > 0
        && item.Timestamp != default
        && item.Timestamp.Offset == TimeSpan.Zero
        && Enum.IsDefined(item.Type)
        && IsDefined(item.ReadbackMode)
        && IsDefined(item.ReadbackTrigger)
        && IsDefined(item.ReadbackDispatchStatus)
        && IsDefined(item.ReadbackStatus)
        && IsDefined(item.ReadbackCorrectionStatus)
        && IsValidReadbackPlayback(item)
        && IsDefined(item.PhaseTransitionStatus)
        && IsDefined(item.PreviousFlightPhase)
        && IsDefined(item.CurrentFlightPhase)
        && IsDefined(item.HandoffStatus)
        && IsDefined(item.FromStation)
        && IsDefined(item.ToStation)
        && IsDefined(item.RadioUnit)
        && IsValidClearanceAudit(item)
        && IsValidAiIntentCandidateAudit(item);

    private static bool IsSupportedSchemaVersion(int? version) =>
        version is 1 or 2 or 3 or CurrentSchemaVersion;

    private static bool IsValidReadbackPlayback(AtcSessionEvent item)
    {
        var isPlaybackEvent = item.Type is
            AtcSessionEventType.ReadbackPlaybackStarted
            or AtcSessionEventType.ReadbackPlaybackCompleted
            or AtcSessionEventType.ReadbackPlaybackFailed
            or AtcSessionEventType.ReadbackPlaybackCancelled;

        if (!isPlaybackEvent)
            return item.ReadbackPlaybackStatus is null;

        return IsDefined(item.ReadbackPlaybackStatus)
            && !string.IsNullOrWhiteSpace(item.CorrelationId)
            && !string.IsNullOrWhiteSpace(item.InstructionId);
    }

    private static bool IsValidClearanceAudit(AtcSessionEvent item)
    {
        var hasProposal = item.ClearanceProposal is not null;
        var hasValidation = item.ClearanceValidation is not null;
        if (item.Type == AtcSessionEventType.OperationalClearancePhraseologyAuthorized)
            return IsValidAuthorizedPhraseology(item);
        if (item.PhraseologyApproval is not null)
            return false;

        return item.Type switch
        {
            AtcSessionEventType.OperationalClearanceReviewRequested
            or AtcSessionEventType.OperationalClearanceReviewCancelled =>
                hasProposal && !hasValidation && IsValidAuditProposal(item.ClearanceProposal),

            AtcSessionEventType.OperationalClearanceReviewCompleted =>
                hasProposal
                && hasValidation
                && IsValidAuditProposal(item.ClearanceProposal)
                && IsValidAuditValidation(item.ClearanceValidation),

            _ => !hasProposal && !hasValidation
        };
    }

    private static bool IsValidAuthorizedPhraseology(AtcSessionEvent item)
    {
        if (item.PhraseologyApproval is not { } approval
            || item.ClearanceProposal is not { } proposal
            || item.ClearanceValidation is not { } validation
            || !IsValidAuditProposal(proposal)
            || !IsValidAuditValidation(validation)
            || !validation.CanPresentForControllerReview
            || validation.EvidenceSnapshot is not { } evidence
            || !IsSessionId(proposal.ProposalId)
            || proposal.SessionId != item.SessionId || evidence.SessionId != item.SessionId
            || !string.Equals(proposal.Callsign, item.Callsign, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(evidence.Callsign, item.Callsign, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(evidence.AirportId, proposal.AirportId, StringComparison.OrdinalIgnoreCase)
            || proposal.RequestedByStation != evidence.ActiveStation
            || !AtcPhraseologyApprovalAudit.IsValidApprovalId(approval.ApprovalId)
            || approval.ApprovalId != item.CorrelationId
            || approval.ApprovedAtUtc.Offset != TimeSpan.Zero
            || approval.ExpiresAtUtc.Offset != TimeSpan.Zero
            || approval.ApprovedAtUtc < evidence.ObservedAtUtc
            || approval.ApprovedAtUtc > item.Timestamp
            || approval.ExpiresAtUtc <= approval.ApprovedAtUtc
            || approval.ActivePlanVersion is <= 0
            || string.IsNullOrWhiteSpace(item.Text))
            return false;

        var groundRouteMatches = !string.IsNullOrWhiteSpace(proposal.GroundRouteId)
            && string.Equals(proposal.GroundRouteId, evidence.GroundRouteId, StringComparison.Ordinal)
            && evidence.GroundRouteStatus == GroundRouteValidationStatus.Validated;
        var runwayMatches = !string.IsNullOrWhiteSpace(proposal.Runway)
            && string.Equals(proposal.Runway, evidence.Runway, StringComparison.OrdinalIgnoreCase)
            && evidence.RunwayOccupancy == RunwayOccupancyStatus.Clear
            && evidence.WeatherStatus == WeatherOperationalStatus.WithinLimits
            && evidence.TrafficStatus == TrafficSeparationStatus.Satisfied;

        return evidence.ActiveRadioVerified && (proposal.Intent switch
        {
            AtcIntent.RequestDepartureClearance => approval.Scenario == AtcPhraseologyScenario.ClearanceInstruction
                && proposal.DepartureClearance is { IsValid: true } departure
                && proposal.DepartureClearance == evidence.DepartureClearance
                && approval.ActivePlanVersion == departure.PlanVersion
                && evidence.ActiveStation == AtcStation.ClearanceDelivery
                && evidence.CurrentFlightPhase == FlightPhase.Parked,
            AtcIntent.RequestPushback => approval.Scenario == AtcPhraseologyScenario.PushbackInstruction
                && groundRouteMatches && evidence.StandAreaStatus == GroundAreaSafetyStatus.Clear,
            AtcIntent.RequestTaxi => approval.Scenario == AtcPhraseologyScenario.TaxiInstruction
                && groundRouteMatches && evidence.RunwayCrossingStatus is
                    (RunwayCrossingAuthorizationStatus.NotRequired or RunwayCrossingAuthorizationStatus.Authorized),
            AtcIntent.RequestTakeoff => approval.Scenario == AtcPhraseologyScenario.TakeoffInstruction && runwayMatches,
            AtcIntent.RequestLanding => approval.Scenario == AtcPhraseologyScenario.LandingInstruction && runwayMatches,
            AtcIntent.ControllerDescent => approval.Scenario == AtcPhraseologyScenario.CenterInstruction
                && proposal.DescentClearance is { IsValid: true } descent
                && evidence.DescentSafety is { IsSafe: true } safety && safety.Values == descent
                && approval.ActivePlanVersion == descent.PlanVersion
                && evidence.ActiveStation == AtcStation.Center && evidence.CurrentFlightPhase == FlightPhase.Cruise
                && evidence.TrafficStatus == TrafficSeparationStatus.Satisfied,
            _ => false
        });
    }

    private static bool IsValidAiIntentCandidateAudit(AtcSessionEvent item)
    {
        var hasEvaluation = item.AiIntentCandidateEvaluation is not null;
        return item.Type switch
        {
            AtcSessionEventType.AiIntentCandidateEvaluated =>
                hasEvaluation && IsValidAiIntentCandidateEvaluation(item.AiIntentCandidateEvaluation),

            _ => !hasEvaluation
        };
    }

    private static bool IsValidAiIntentCandidateEvaluation(AiIntentCandidateEvaluation? evaluation)
    {
        if (evaluation is null
            || !Enum.IsDefined(evaluation.Status)
            || !Enum.IsDefined(evaluation.EffectiveIntent)
            || !Enum.IsDefined(evaluation.ProposedIntent)
            || !IsBounded(evaluation.ProviderId, 64)
            || string.IsNullOrWhiteSpace(evaluation.ProviderId)
            || evaluation.ProposedConfidence is { } confidence
                && (!double.IsFinite(confidence) || confidence is < 0 or > 1))
            return false;

        return evaluation.Status switch
        {
            AiIntentCandidateStatus.NotNeeded =>
                evaluation.EffectiveIntent != AtcIntent.Unknown
                && evaluation.ProposedIntent == AtcIntent.Unknown,

            AiIntentCandidateStatus.Accepted =>
                evaluation.EffectiveIntent != AtcIntent.Unknown
                && evaluation.EffectiveIntent == evaluation.ProposedIntent
                && evaluation.ProposedConfidence is >= AiIntentCandidateGate.MinimumConfidence,

            _ => evaluation.EffectiveIntent == AtcIntent.Unknown
        };
    }

    private static bool IsValidAuditProposal(OperationalClearanceProposal? proposal) =>
        proposal is not null
        && IsBounded(proposal.ProposalId, 64)
        && IsBounded(proposal.SessionId, 64)
        && IsBounded(proposal.Callsign, 64)
        && IsBounded(proposal.AirportId, 64)
        && Enum.IsDefined(proposal.Intent)
        && Enum.IsDefined(proposal.RequestedByStation)
        && IsBounded(proposal.Runway, 16)
        && IsBounded(proposal.GroundRouteId, 64)
        && (proposal.DepartureClearance is null || proposal.DepartureClearance.IsValid)
        && (proposal.DescentClearance is null || proposal.DescentClearance.IsValid);

    private static bool IsValidAuditValidation(ClearanceValidationResult? validation)
    {
        if (validation is null
            || !Enum.IsDefined(validation.Status)
            || validation.Failures is null
            || validation.Failures.Count > Enum.GetValues<ClearanceValidationFailure>().Length
            || validation.Failures.Any(failure => !Enum.IsDefined(failure))
            || !IsBounded(validation.EvidenceSnapshotId, 64))
            return false;

        if (validation.EvidenceSnapshot is { } evidence
            && (!IsStructurallyValidAuditEvidence(evidence)
                || !string.Equals(validation.EvidenceSnapshotId, evidence.SnapshotId, StringComparison.Ordinal)))
            return false;

        return validation.Status switch
        {
            ClearanceValidationStatus.ValidatedForControllerReview =>
                validation.Failures.Count == 0
                && IsSessionId(validation.EvidenceSnapshotId)
                && validation.EvidenceSnapshot is not null,

            ClearanceValidationStatus.Rejected =>
                validation.Failures.Count > 0
                && (validation.EvidenceSnapshotId is null || IsSessionId(validation.EvidenceSnapshotId)),

            _ => false
        };
    }

    private static bool IsStructurallyValidAuditEvidence(
        OperationalClearanceEvidenceSnapshot evidence) =>
        IsSessionId(evidence.SnapshotId)
        && IsSessionId(evidence.SessionId)
        && IsBounded(evidence.Callsign, 64)
        && IsBounded(evidence.AirportId, 64)
        && evidence.ObservedAtUtc != default
        && evidence.ObservedAtUtc.Offset == TimeSpan.Zero
        && Enum.IsDefined(evidence.ActiveStation)
        && Enum.IsDefined(evidence.CurrentFlightPhase)
        && Enum.IsDefined(evidence.StandAreaStatus)
        && Enum.IsDefined(evidence.GroundRouteStatus)
        && Enum.IsDefined(evidence.RunwayCrossingStatus)
        && Enum.IsDefined(evidence.RunwayOccupancy)
        && Enum.IsDefined(evidence.WeatherStatus)
        && Enum.IsDefined(evidence.TrafficStatus)
        && IsBounded(evidence.Runway, 16)
        && IsBounded(evidence.GroundRouteId, 64)
        && (evidence.DepartureClearance is null || evidence.DepartureClearance.IsValid)
        && (evidence.DescentSafety is null || evidence.DescentSafety.IsValid);

    private static bool IsBounded(string? value, int maximumLength) =>
        value is null || value.Length <= maximumLength;

    private static bool IsDefined<T>(T? value) where T : struct, Enum =>
        value is null || Enum.IsDefined(value.Value);

    private static bool IsSessionId(string? value) =>
        value is { Length: 32 } && Guid.TryParseExact(value, "N", out _);

    private static void RejectDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                    throw new JsonException("重复 JSON 字段。");
                RejectDuplicateProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var value in element.EnumerateArray())
                RejectDuplicateProperties(value);
        }
    }

    private static JsonSerializerOptions CreateSerializerOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            MaxDepth = 16,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }

    private sealed record JournalLine(int SchemaVersion, AtcSessionEvent? Event);
}
