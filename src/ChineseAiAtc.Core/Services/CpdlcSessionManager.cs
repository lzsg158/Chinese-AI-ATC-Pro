using System.Text;
using System.Text.RegularExpressions;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// 简化 CPDLC（管制员-飞行员数据链通信）会话管理。
/// 翻译改写自 OpenFrequency core/cpdlc_manager.py（MIT）：维护 MRN 1–63 计数器、
/// 生成下行、解析上行、维护请求/响应配对、暴露历史与待响应列表、生成提示块。
/// 本类不依赖事件总线或 UI，由调用方订阅 DownlinkSent / UplinkReceived。
/// </summary>
public sealed class CpdlcSessionManager
{
    private static readonly IReadOnlyDictionary<string, string> DownlinkTemplates =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["REQUEST_CLIMB"] = "REQUEST CLIMB TO {level}",
            ["REQUEST_DESCENT"] = "REQUEST DESCENT TO {level}",
            ["REQUEST_LEVEL"] = "REQUEST LEVEL {level}",
            ["REQUEST_OFFSET"] = "REQUEST OFFSET {nm} NM {dir} OF ROUTE",
            ["REQUEST_DIRECT"] = "REQUEST DIRECT TO {waypoint}",
            ["REQUEST_FREQ"] = "REQUEST FREQUENCY CHANGE TO {freq}",
            ["WILCO"] = "WILCO",
            ["UNABLE"] = "UNABLE",
            ["STANDBY"] = "STANDBY",
            ["ROGER"] = "ROGER",
            ["REQUEST_LOGON"] = "REQUEST LOGON",
            ["LOGOFF"] = "LOGOFF",
            ["POSITION_REPORT"] = "POSITION {fix} AT {time} FL{level} NEXT {next_fix}",
            ["FREE_TEXT"] = "{text}"
        };

    private static readonly Regex MrnTag = new(@"\[MRN/(\d+)\]", RegexOptions.Compiled);
    private static readonly Regex Placeholder = new(@"\{(\w+)\}", RegexOptions.Compiled);

    private readonly object _sync = new();
    private readonly Dictionary<int, CpdlcMessage> _messages = new();
    private readonly List<int> _pendingMrns = new();
    private readonly Func<DateTimeOffset> _clock;
    private int _mrnSequence;

    public CpdlcSessionManager(Func<DateTimeOffset>? clock = null)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>会话是否已登录。</summary>
    public bool SessionActive { get; private set; }

    /// <summary>登录的席位/设施标识。</summary>
    public string? LoggedOnTo { get; private set; }

    /// <summary>发出下行后触发。</summary>
    public event Action<CpdlcMessage>? DownlinkSent;

    /// <summary>收到上行后触发。</summary>
    public event Action<CpdlcMessage>? UplinkReceived;

    /// <summary>向指定设施发起 CPDLC 登录，返回下行 MRN。</summary>
    public int Logon(string facility)
    {
        lock (_sync)
        {
            SessionActive = true;
            LoggedOnTo = (facility ?? string.Empty).Trim().ToUpperInvariant();
        }

        return CreateDownlink("REQUEST LOGON");
    }

    /// <summary>发送 LOGOFF 并结束会话，返回下行 MRN。</summary>
    public int Logoff()
    {
        int mrn = CreateDownlink("LOGOFF");
        lock (_sync)
        {
            SessionActive = false;
            LoggedOnTo = null;
        }

        return mrn;
    }

    /// <summary>
    /// 按下行类型模板生成一条下行消息。缺少占位参数时按上游行为原样发出模板。
    /// </summary>
    public int SendDownlink(string messageType, IReadOnlyDictionary<string, string>? parameters = null)
    {
        string template = DownlinkTemplates.TryGetValue(messageType, out string? found) ? found : "{text}";
        string text = template;
        if (parameters is not null)
        {
            bool missing = false;
            var builder = new StringBuilder(template);
            foreach (Match match in Placeholder.Matches(template))
            {
                string key = match.Groups[1].Value;
                if (!parameters.TryGetValue(key, out string? value))
                {
                    missing = true;
                    break;
                }

                builder.Replace("{" + key + "}", value);
            }

            if (!missing)
                text = builder.ToString();
        }

        return CreateDownlink(text);
    }

    /// <summary>发送任意自由文本下行（统一转大写）。</summary>
    public int SendFreeText(string text) => CreateDownlink(text.Trim().ToUpperInvariant());

    private int CreateDownlink(string text)
    {
        CpdlcMessage message;
        lock (_sync)
        {
            int mrn = NextMrn();
            message = new CpdlcMessage
            {
                Mrn = mrn,
                Direction = CpdlcDirection.Downlink,
                Text = text,
                Status = CpdlcStatus.Pending,
                Timestamp = _clock()
            };
            _messages[mrn] = message;
            _pendingMrns.Add(mrn);
        }

        DownlinkSent?.Invoke(message);
        return message.Mrn;
    }

    /// <summary>
    /// 记录管制员上行消息。若文本含 <c>[MRN/N]</c> 标签且未显式指定 respondsToMrn，
    /// 自动关联对应下行并把该下行置为上行状态。
    /// </summary>
    public CpdlcMessage ReceiveUplink(string text, int? respondsToMrn = null)
    {
        string clean = text.Trim().ToUpperInvariant();
        int? target = respondsToMrn;
        if (target is null)
        {
            Match tag = MrnTag.Match(clean);
            if (tag.Success && int.TryParse(tag.Groups[1].Value, out int parsed))
                target = parsed;
        }

        CpdlcMessage message;
        lock (_sync)
        {
            int mrn = NextMrn();
            CpdlcStatus status = ClassifyUplink(clean);
            message = new CpdlcMessage
            {
                Mrn = mrn,
                Direction = CpdlcDirection.Uplink,
                Text = clean,
                Status = status,
                Timestamp = _clock(),
                ResponseMrn = target
            };
            _messages[mrn] = message;

            if (target is int responseTarget && _messages.TryGetValue(responseTarget, out CpdlcMessage? downlink))
            {
                _messages[responseTarget] = downlink with { Status = status };
                _pendingMrns.Remove(responseTarget);
            }
        }

        UplinkReceived?.Invoke(message);
        return message;
    }

    /// <summary>
    /// 飞行员以 WILCO / UNABLE / ROGER / STANDBY 应答一条上行消息，
    /// 上行被置为 Closed，并生成对应的下行消息。
    /// </summary>
    public int? PilotRespond(int uplinkMrn, string response)
    {
        string normalized = (response ?? string.Empty).Trim().ToUpperInvariant();
        if (normalized is not ("WILCO" or "UNABLE" or "ROGER" or "STANDBY"))
            return null;

        lock (_sync)
        {
            if (!_messages.TryGetValue(uplinkMrn, out CpdlcMessage? uplink))
                return null;
            _messages[uplinkMrn] = uplink with { Status = CpdlcStatus.Closed };
        }

        return CreateDownlink(normalized);
    }

    /// <summary>返回最近 limit 条消息（按时间排序，最新在后）。</summary>
    public IReadOnlyList<CpdlcMessage> GetHistory(int limit = 20)
    {
        lock (_sync)
        {
            var ordered = _messages.Values
                .OrderBy(m => m.Timestamp)
                .ThenBy(m => m.Mrn)
                .ToList();
            return ordered.Count <= limit ? ordered : ordered.Skip(ordered.Count - limit).ToList();
        }
    }

    /// <summary>返回等待管制员响应的下行消息。</summary>
    public IReadOnlyList<CpdlcMessage> GetPending()
    {
        lock (_sync)
        {
            var result = new List<CpdlcMessage>();
            foreach (int mrn in _pendingMrns)
            {
                if (_messages.TryGetValue(mrn, out CpdlcMessage? message))
                    result.Add(message);
            }

            return result;
        }
    }

    /// <summary>生成可注入 LLM 系统提示的 CPDLC 上下文块。</summary>
    public string BuildPromptBlock()
    {
        var builder = new StringBuilder();
        builder.AppendLine("=== CPDLC SESSION ===");

        bool active;
        string? station;
        List<string> pending = new();
        lock (_sync)
        {
            active = SessionActive;
            station = LoggedOnTo;
            foreach (int mrn in _pendingMrns)
            {
                if (_messages.TryGetValue(mrn, out CpdlcMessage? message))
                    pending.Add(message.Text);
            }
        }

        builder.AppendLine(active
            ? $"CPDLC LOGGED ON TO: {station ?? "N/A"}"
            : "CPDLC: NOT LOGGED ON");

        if (pending.Count > 0)
        {
            builder.AppendLine("PENDING PILOT REQUESTS:");
            foreach (string text in pending.TakeLast(5))
                builder.AppendLine($"  - {text}");
        }

        builder.AppendLine();
        builder.AppendLine("CPDLC RESPONSE RULES:");
        builder.AppendLine("1. Respond using standard CPDLC uplink elements (WILCO, UNABLE, ROGER, STANDBY).");
        builder.AppendLine("2. Append [MRN/N] tag matching the downlink MRN when responding to a request.");
        builder.AppendLine("3. For altitude clearances use: 'CLIMB TO FL350 [MRN/N]' or 'DESCEND TO M840 [MRN/N]'.");
        builder.AppendLine("4. You may issue instructions via CPDLC when voice is not expected (oceanic/high-altitude).");
        builder.AppendLine("5. Mark the start of a CPDLC message with the prefix 'CPDLC:' so it can be parsed.");
        builder.Append("=====================");
        return builder.ToString();
    }

    private int NextMrn()
    {
        _mrnSequence = (_mrnSequence % 63) + 1;
        return _mrnSequence;
    }

    private static CpdlcStatus ClassifyUplink(string text)
    {
        if (text.StartsWith("WILCO", StringComparison.Ordinal)) return CpdlcStatus.Wilco;
        if (text.StartsWith("UNABLE", StringComparison.Ordinal)) return CpdlcStatus.Unable;
        if (text.StartsWith("STANDBY", StringComparison.Ordinal)) return CpdlcStatus.Standby;
        return CpdlcStatus.Roger;
    }
}
