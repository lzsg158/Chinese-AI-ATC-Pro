using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Resolves the provider request headers from non-secret settings plus environment variables.
/// Secret values are read only at call time, never stored in settings or returned in errors.
/// </summary>
public static class DoubaoSpeechAuthentication
{
    public static bool TryBuildSttHeaders(
        DoubaoSttSettings? settings,
        Func<string, string?> environment,
        out Dictionary<string, string> headers,
        out string error)
    {
        headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var issues = DoubaoSttSettingsValidator.Validate(settings);
        if (issues.Count > 0)
        {
            error = issues[0];
            return false;
        }
        var value = settings!;
        if (value.AuthMode == DoubaoSttAuthMode.ApiKey)
        {
            if (!TryRead(environment, value.ApiKeyEnvironmentVariable, out var apiKey, out error))
                return false;
            headers["X-Api-Key"] = apiKey;
        }
        else
        {
            if (!TryRead(environment, value.AppKeyEnvironmentVariable, out var appKey, out error)
                || !TryRead(environment, value.AccessKeyEnvironmentVariable, out var accessKey, out error))
                return false;
            headers["X-Api-App-Key"] = appKey;
            headers["X-Api-Access-Key"] = accessKey;
        }
        headers["X-Api-Resource-Id"] = value.ResourceId;
        headers["X-Api-Request-Id"] = Guid.NewGuid().ToString();
        headers["X-Api-Connect-Id"] = Guid.NewGuid().ToString();
        headers["X-Api-Sequence"] = "-1";
        error = string.Empty;
        return true;
    }

    public static bool TryBuildTtsHeaders(
        DoubaoTtsSettings? settings,
        Func<string, string?> environment,
        out Dictionary<string, string> headers,
        out string error)
    {
        headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var issues = DoubaoTtsSettingsValidator.Validate(settings);
        if (issues.Count > 0)
        {
            error = issues[0];
            return false;
        }
        var value = settings!;
        if (value.AuthMode == DoubaoTtsAuthMode.ApiKey)
        {
            if (!TryRead(environment, value.ApiKeyEnvironmentVariable, out var apiKey, out error))
                return false;
            headers["X-Api-Key"] = apiKey;
        }
        else
        {
            if (!TryRead(environment, value.AppKeyEnvironmentVariable, out var appKey, out error)
                || !TryRead(environment, value.AccessKeyEnvironmentVariable, out var accessKey, out error))
                return false;
            headers["X-Api-App-Key"] = appKey;
            headers["X-Api-Access-Key"] = accessKey;
        }
        headers["X-Api-Resource-Id"] = value.ResourceId;
        headers["X-Api-Connect-Id"] = Guid.NewGuid().ToString();
        error = string.Empty;
        return true;
    }

    private static bool TryRead(
        Func<string, string?> environment,
        string? variableName,
        out string value,
        out string error)
    {
        value = string.Empty;
        if (string.IsNullOrWhiteSpace(variableName))
        {
            error = "未配置凭据环境变量名。";
            return false;
        }
        var raw = environment(variableName);
        if (string.IsNullOrWhiteSpace(raw))
        {
            error = $"环境变量 {variableName} 未设置；不会把空值当作凭据。";
            return false;
        }
        value = raw.Trim();
        error = string.Empty;
        return true;
    }
}

/// <summary>
/// Streaming PCM (16 kHz, 16-bit, mono) speech recognition client for the Doubao async WebSocket
/// endpoint. This is an adapter over the public protocol; it does not validate provider-side
/// authorization, model availability or quota and must be verified with real credentials first.
/// </summary>
public sealed class DoubaoSttClient
{
    private const int MaxResponseBytes = 256 * 1024;

    public async Task<DoubaoSttResult> TranscribePcmAsync(
        DoubaoSttSettings settings,
        ReadOnlyMemory<byte> pcm,
        int chunkBytes = 3200,
        Func<DoubaoSttChunk, Task>? onChunk = null,
        Func<string, string?>? environment = null,
        CancellationToken cancellationToken = default)
    {
        var chunks = new List<DoubaoSttChunk>();
        var issues = DoubaoSttSettingsValidator.Validate(settings);
        if (issues.Count > 0)
            return new DoubaoSttResult(false, string.Empty, chunks, issues[0]);
        if (chunkBytes < 2 || chunkBytes > 64 * 1024)
            return new DoubaoSttResult(false, string.Empty, chunks, "音频分片大小必须在 2 至 65536 字节之间。");
        environment ??= Environment.GetEnvironmentVariable;
        if (!DoubaoSpeechAuthentication.TryBuildSttHeaders(settings, environment, out var headers, out var error))
            return new DoubaoSttResult(false, string.Empty, chunks, error);
        if (!Uri.TryCreate(settings.Endpoint, UriKind.Absolute, out var endpoint))
            return new DoubaoSttResult(false, string.Empty, chunks, "豆包识别端点无效。");

        using var socket = new ClientWebSocket();
        foreach (var pair in headers)
            socket.Options.SetRequestHeader(pair.Key, pair.Value);
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        try
        {
            await socket.ConnectAsync(endpoint, cancellationToken).ConfigureAwait(false);
            var initialRequest = JsonSerializer.SerializeToUtf8Bytes(new
            {
                user = new { uid = "ChineseAiAtcPro" },
                audio = new { format = "pcm", rate = 16000, bits = 16, channel = 1 },
                request = new
                {
                    model_name = "bigmodel",
                    enable_itn = true,
                    enable_punc = true,
                    enable_nonstream = true
                }
            });
            await SendAsync(socket, DoubaoSpeechProtocol.BuildFrame(
                DoubaoSpeechMessageType.FullClientRequest,
                DoubaoSpeechProtocol.FlagNoSequence,
                initialRequest,
                json: true,
                gzip: true), cancellationToken).ConfigureAwait(false);

            var offset = 0;
            while (offset < pcm.Length)
            {
                var length = Math.Min(chunkBytes, pcm.Length - offset);
                await SendAsync(socket, DoubaoSpeechProtocol.BuildAudioFrame(
                    pcm.Slice(offset, length).ToArray(), last: false), cancellationToken).ConfigureAwait(false);
                offset += length;
            }
            await SendAsync(socket, DoubaoSpeechProtocol.BuildAudioFrame(Array.Empty<byte>(), last: true),
                cancellationToken).ConfigureAwait(false);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            var buffer = new byte[32 * 1024];
            var accumulated = new MemoryStream();
            var text = string.Empty;
            while (socket.State == WebSocketState.Open)
            {
                accumulated.SetLength(0);
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer, timeout.Token).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return new DoubaoSttResult(text.Length > 0, text, chunks, string.Empty);
                    }
                    if (accumulated.Length + result.Count > MaxResponseBytes)
                        return new DoubaoSttResult(false, text, chunks, "豆包识别响应超过大小上限。");
                    accumulated.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                var message = accumulated.ToArray();
                string? update;
                var isFinal = false;
                if (result.MessageType == WebSocketMessageType.Text)
                {
                    var utf8 = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(message));
                    update = DoubaoSpeechProtocol.ExtractSttText(utf8);
                    DoubaoSpeechProtocol.TryReadSttFinal(utf8, out isFinal);
                }
                else
                {
                    if (!DoubaoSpeechProtocol.TryParseFrame(message, out var frame, out var frameError) || frame is null)
                        return new DoubaoSttResult(false, text, chunks, frameError);
                    if (frame.MessageType == DoubaoSpeechMessageType.ErrorInformation)
                        return new DoubaoSttResult(false, text, chunks,
                            $"豆包识别返回错误（代码 {frame.ErrorCode}）。");
                    if (frame.MessageType != DoubaoSpeechMessageType.FullServerResponse)
                        continue;
                    var payload = DoubaoSpeechProtocol.DecodePayload(frame);
                    if (payload is null)
                        return new DoubaoSttResult(false, text, chunks, "豆包识别响应解压失败。");
                    update = DoubaoSpeechProtocol.ExtractSttText(payload);
                    DoubaoSpeechProtocol.TryReadSttFinal(payload, out isFinal);
                }

                if (!string.IsNullOrWhiteSpace(update))
                {
                    text = update;
                    var chunk = new DoubaoSttChunk(update, isFinal);
                    chunks.Add(chunk);
                    if (onChunk is not null)
                        await onChunk(chunk).ConfigureAwait(false);
                }
                if (isFinal)
                    return new DoubaoSttResult(true, text, chunks, string.Empty);
            }
            return new DoubaoSttResult(text.Length > 0, text, chunks, string.Empty);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DoubaoSttResult(false, string.Empty, chunks, "等待豆包识别结果超时。");
        }
        catch (WebSocketException)
        {
            return new DoubaoSttResult(false, string.Empty, chunks, "无法连接或读取豆包识别服务。");
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException
                                           or System.Security.SecurityException)
        {
            return new DoubaoSttResult(false, string.Empty, chunks, "豆包识别调用失败，具体原因未暴露。");
        }
    }

    private static async Task SendAsync(ClientWebSocket socket, byte[] data, CancellationToken cancellationToken)
    {
        await socket.SendAsync(data, WebSocketMessageType.Binary, endOfMessage: true, cancellationToken)
            .ConfigureAwait(false);
    }
}

/// <summary>
/// Bidirectional streaming TTS client for the official v3 endpoint. It sends StartSession,
/// TaskRequest and FinishSession and collects the 352 audio frames until SessionFinished.
/// Voice authorization, model availability, quota and playback remain unverified until a real
/// credential-backed call succeeds.
/// </summary>
public sealed class DoubaoTtsClient
{
    private const int MaxPcmBytes = 32 * 1024 * 1024;

    public async Task<DoubaoTtsResult> SynthesizePcmAsync(
        DoubaoTtsSettings settings,
        string voiceType,
        string text,
        int sampleRate = 24000,
        int speechRate = 0,
        int loudnessRate = 0,
        Action<byte[]>? onAudio = null,
        Func<string, string?>? environment = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new DoubaoTtsResult(false, Array.Empty<byte>(), "合成文本不能为空。");
        if (text.Length > 2000)
            return new DoubaoTtsResult(false, Array.Empty<byte>(), "单次合成文本不能超过 2000 字符。");
        if (string.IsNullOrWhiteSpace(voiceType))
            return new DoubaoTtsResult(false, Array.Empty<byte>(), "未选择音色。");
        if (sampleRate is < 8000 or > 48000)
            return new DoubaoTtsResult(false, Array.Empty<byte>(), "采样率必须在 8000 至 48000 之间。");
        var issues = DoubaoTtsSettingsValidator.Validate(settings);
        if (issues.Count > 0)
            return new DoubaoTtsResult(false, Array.Empty<byte>(), issues[0]);
        if (!settings.AuthorizedVoiceTypes.Contains(voiceType, StringComparer.Ordinal))
            return new DoubaoTtsResult(false, Array.Empty<byte>(), "音色未在操作员授权音色列表中。");
        environment ??= Environment.GetEnvironmentVariable;
        if (!DoubaoSpeechAuthentication.TryBuildTtsHeaders(settings, environment, out var headers, out var error))
            return new DoubaoTtsResult(false, Array.Empty<byte>(), error);
        if (!Uri.TryCreate(settings.Endpoint, UriKind.Absolute, out var endpoint))
            return new DoubaoTtsResult(false, Array.Empty<byte>(), "豆包合成端点无效。");

        using var socket = new ClientWebSocket();
        foreach (var pair in headers)
            socket.Options.SetRequestHeader(pair.Key, pair.Value);
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        try
        {
            await socket.ConnectAsync(endpoint, cancellationToken).ConfigureAwait(false);
            var sessionId = Guid.NewGuid().ToString("N");
            await SendEventAsync(socket, DoubaoSpeechProtocol.EventStartSession, sessionId,
                DoubaoSpeechProtocol.BuildTtsPayload(100, string.Empty, voiceType, sampleRate, speechRate, loudnessRate),
                cancellationToken).ConfigureAwait(false);
            await SendEventAsync(socket, DoubaoSpeechProtocol.EventTaskRequest, sessionId,
                DoubaoSpeechProtocol.BuildTtsPayload(200, text, voiceType, sampleRate, speechRate, loudnessRate),
                cancellationToken).ConfigureAwait(false);
            await SendEventAsync(socket, DoubaoSpeechProtocol.EventFinishSession, sessionId,
                Encoding.UTF8.GetBytes("{}"), cancellationToken).ConfigureAwait(false);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(60));
            var buffer = new byte[32 * 1024];
            var accumulated = new MemoryStream();
            using var pcm = new MemoryStream();
            while (socket.State == WebSocketState.Open)
            {
                accumulated.SetLength(0);
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer, timeout.Token).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                        return new DoubaoTtsResult(false, pcm.ToArray(), "豆包合成连接已关闭但未收到会话完成事件。");
                    if (accumulated.Length + result.Count > MaxPcmBytes)
                        return new DoubaoTtsResult(false, pcm.ToArray(), "豆包合成音频超过大小上限。");
                    accumulated.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                if (result.MessageType != WebSocketMessageType.Binary)
                    continue;
                if (!DoubaoSpeechProtocol.TryParseFrame(accumulated.ToArray(), out var frame, out var frameError)
                    || frame is null)
                    return new DoubaoTtsResult(false, pcm.ToArray(), frameError);
                if (frame.MessageType == DoubaoSpeechMessageType.ErrorInformation)
                    return new DoubaoTtsResult(false, pcm.ToArray(),
                        $"豆包合成返回错误（代码 {frame.ErrorCode}）。");
                if (frame.Event == DoubaoSpeechProtocol.EventSessionFailed)
                    return new DoubaoTtsResult(false, pcm.ToArray(), "豆包合成会话失败。");
                if (frame.Event == DoubaoSpeechProtocol.EventTtsResponse)
                {
                    if (frame.Payload.Length == 0)
                        continue;
                    pcm.Write(frame.Payload, 0, frame.Payload.Length);
                    onAudio?.Invoke(frame.Payload);
                }
                else if (frame.Event == DoubaoSpeechProtocol.EventSessionFinished)
                {
                    return new DoubaoTtsResult(true, pcm.ToArray(), string.Empty);
                }
            }
            return new DoubaoTtsResult(false, pcm.ToArray(), "豆包合成连接已关闭但未收到会话完成事件。");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DoubaoTtsResult(false, Array.Empty<byte>(), "等待豆包合成结果超时。");
        }
        catch (WebSocketException)
        {
            return new DoubaoTtsResult(false, Array.Empty<byte>(), "无法连接或读取豆包合成服务。");
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException
                                           or System.Security.SecurityException)
        {
            return new DoubaoTtsResult(false, Array.Empty<byte>(), "豆包合成调用失败，具体原因未暴露。");
        }
    }

    private static Task SendEventAsync(
        ClientWebSocket socket,
        int eventId,
        string sessionId,
        byte[] payload,
        CancellationToken cancellationToken)
    {
        var frame = DoubaoSpeechProtocol.BuildEventFrame(eventId, sessionId, payload);
        return socket.SendAsync(frame, WebSocketMessageType.Binary, endOfMessage: true, cancellationToken);
    }
}
