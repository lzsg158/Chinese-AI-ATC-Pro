using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace ChineseAiAtc.Core.Services;

/// <summary>Volcengine/Doubao v3 binary WebSocket message types used by streaming ASR and TTS.</summary>
public enum DoubaoSpeechMessageType
{
    FullClientRequest = 0b0001,
    AudioOnlyClientRequest = 0b0010,
    FullServerResponse = 0b1001,
    AudioOnlyServerResponse = 0b1011,
    ErrorInformation = 0b1111
}

/// <summary>One parsed Doubao binary frame. Payload still holds the wire bytes; use
/// <see cref="DoubaoSpeechProtocol.DecodePayload"/> to decompress and read text.</summary>
public sealed record DoubaoSpeechFrame(
    int ProtocolVersion,
    int HeaderSize,
    DoubaoSpeechMessageType MessageType,
    int Flags,
    int Serialization,
    int Compression,
    int? Sequence,
    int? Event,
    string? SessionId,
    int? ErrorCode,
    byte[] Payload);

/// <summary>
/// Frame-level implementation of the Doubao v3 binary WebSocket protocol
/// (4-byte header + optional sequence/event + optional strings + 4-byte size + payload).
/// The Core only builds and parses frames; it never connects to the service and does not
/// claim that any network, credential or provider-side authorization has been verified.
/// </summary>
public static class DoubaoSpeechProtocol
{
    public const int ProtocolVersion = 0b0001;
    public const int HeaderSizeCode = 0b0001;
    public const int FlagNoSequence = 0b0000;
    public const int FlagPositiveSequence = 0b0001;
    public const int FlagLastPacket = 0b0010;
    public const int FlagNegativeSequence = 0b0011;
    public const int FlagWithEvent = 0b0100;
    public const int SerializationNone = 0b0000;
    public const int SerializationJson = 0b0001;
    public const int CompressionNone = 0b0000;
    public const int CompressionGzip = 0b0001;

    public const int EventStartConnection = 1;
    public const int EventConnectionStarted = 50;
    public const int EventConnectionFailed = 51;
    public const int EventConnectionFinished = 52;
    public const int EventStartSession = 100;
    public const int EventCancelSession = 101;
    public const int EventFinishSession = 102;
    public const int EventSessionStarted = 150;
    public const int EventSessionCanceled = 151;
    public const int EventSessionFinished = 152;
    public const int EventSessionFailed = 153;
    public const int EventTaskRequest = 200;
    public const int EventTtsSentenceStart = 350;
    public const int EventTtsSentenceEnd = 351;
    public const int EventTtsResponse = 352;

    /// <summary>Build a frame without an event field (ASR style). When <paramref name="gzip"/> is
    /// true the payload is gzip-compressed and the compression nibble is set accordingly.</summary>
    public static byte[] BuildFrame(
        DoubaoSpeechMessageType messageType,
        int flags,
        byte[] payload,
        bool json,
        bool gzip = false,
        int? sequence = null,
        int? errorCode = null)
    {
        ArgumentNullException.ThrowIfNull(payload);
        var compression = gzip ? CompressionGzip : CompressionNone;
        var wirePayload = gzip ? Gzip(payload) : payload;
        using var stream = new MemoryStream();
        stream.WriteByte((byte)((ProtocolVersion << 4) | HeaderSizeCode));
        stream.WriteByte((byte)(((int)messageType << 4) | (flags & 0x0F)));
        stream.WriteByte((byte)(((json ? SerializationJson : SerializationNone) << 4) | compression));
        stream.WriteByte(0);

        if (errorCode.HasValue)
        {
            WriteInt32(stream, errorCode.Value);
        }
        else if (flags == FlagPositiveSequence || flags == FlagNegativeSequence)
        {
            if (!sequence.HasValue)
                throw new ArgumentException("Sequence flag requires a sequence value.", nameof(sequence));
            WriteInt32(stream, sequence.Value);
        }

        WriteInt32(stream, wirePayload.Length);
        stream.Write(wirePayload, 0, wirePayload.Length);
        return stream.ToArray();
    }

    /// <summary>Build an event frame carrying an event id, optional session id and JSON payload.</summary>
    public static byte[] BuildEventFrame(int eventId, string? sessionId, byte[] payload, bool json = true)
    {
        ArgumentNullException.ThrowIfNull(payload);
        using var stream = new MemoryStream();
        stream.WriteByte((byte)((ProtocolVersion << 4) | HeaderSizeCode));
        stream.WriteByte((byte)(((int)DoubaoSpeechMessageType.FullClientRequest << 4) | FlagWithEvent));
        stream.WriteByte((byte)(((json ? SerializationJson : SerializationNone) << 4) | CompressionNone));
        stream.WriteByte(0);
        WriteInt32(stream, eventId);
        if (sessionId is not null)
            WriteString(stream, sessionId);
        WriteInt32(stream, payload.Length);
        stream.Write(payload, 0, payload.Length);
        return stream.ToArray();
    }

    /// <summary>Build an ASR audio-only chunk frame. Non-final chunks use no sequence flag,
    /// and the final empty packet uses the last-packet flag.</summary>
    public static byte[] BuildAudioFrame(byte[] audio, bool last)
    {
        ArgumentNullException.ThrowIfNull(audio);
        return BuildFrame(
            DoubaoSpeechMessageType.AudioOnlyClientRequest,
            last ? FlagLastPacket : FlagNoSequence,
            last ? Array.Empty<byte>() : audio,
            json: false);
    }

    /// <summary>Build the complete Async WebSocket TTS event JSON body. The returned JSON is
    /// local construction only and does not prove provider/model/voice authorization.</summary>
    public static byte[] BuildTtsPayload(
        int eventId,
        string text,
        string speaker,
        int sampleRate,
        int speechRate,
        int loudnessRate,
        string uid = "ChineseAiAtcPro",
        string additionsJson = "{}")
    {
        var body = new
        {
            user = new { uid },
            @event = eventId,
            @namespace = "BidirectionalTTS",
            req_params = new
            {
                text = text ?? string.Empty,
                speaker = speaker ?? string.Empty,
                audio_params = new
                {
                    format = "pcm",
                    sample_rate = sampleRate,
                    speech_rate = speechRate,
                    loudness_rate = loudnessRate
                },
                additions = additionsJson ?? "{}"
            }
        };
        return JsonSerializer.SerializeToUtf8Bytes(body);
    }

    /// <summary>Parse one binary frame; malformed frames return false with a diagnostic instead
    /// of throwing or being guessed as valid audio/JSON.</summary>
    public static bool TryParseFrame(ReadOnlySpan<byte> data, out DoubaoSpeechFrame? frame, out string error)
    {
        frame = null;
        error = string.Empty;
        if (data.Length < 4)
        {
            error = "帧长度不足 4 字节。";
            return false;
        }

        var protocolVersion = (data[0] >> 4) & 0x0F;
        var headerWords = data[0] & 0x0F;
        var headerSize = headerWords * 4;
        if (headerWords == 0 || headerSize > data.Length)
        {
            error = "帧头长度无效。";
            return false;
        }

        var messageTypeValue = (data[1] >> 4) & 0x0F;
        var flags = data[1] & 0x0F;
        var serialization = (data[2] >> 4) & 0x0F;
        var compression = data[2] & 0x0F;
        var offset = headerSize;
        int? sequence = null;
        int? eventId = null;
        string? sessionId = null;
        int? errorCode = null;

        if (!Enum.IsDefined(typeof(DoubaoSpeechMessageType), messageTypeValue))
        {
            error = "未知的消息类型。";
            return false;
        }

        if (messageTypeValue == (int)DoubaoSpeechMessageType.ErrorInformation)
        {
            if (!TryReadInt32(data, ref offset, out var code))
            {
                error = "错误帧缺少错误码。";
                return false;
            }
            errorCode = code;
        }
        else if ((flags & FlagWithEvent) != 0)
        {
            if (!TryReadInt32(data, ref offset, out var evt))
            {
                error = "事件帧缺少事件编号。";
                return false;
            }
            eventId = evt;
            if (evt == EventConnectionStarted || evt == EventConnectionFailed
                || evt == EventConnectionFinished)
            {
                if (!TryReadString(data, ref offset, out _))
                {
                    error = "连接事件缺少内容。";
                    return false;
                }
            }
            else if (evt == EventSessionStarted || evt == EventSessionFinished
                     || evt == EventSessionFailed || evt == EventSessionCanceled)
            {
                if (!TryReadString(data, ref offset, out var first)
                    || !TryReadString(data, ref offset, out _))
                {
                    error = "会话事件缺少会话信息。";
                    return false;
                }
                sessionId = first;
            }
            else
            {
                if (!TryReadString(data, ref offset, out var sid))
                {
                    error = "事件帧缺少会话 ID。";
                    return false;
                }
                sessionId = sid;
            }
        }
        else if (flags == FlagPositiveSequence || flags == FlagNegativeSequence)
        {
            if (!TryReadInt32(data, ref offset, out var seq))
            {
                error = "帧缺少序列号。";
                return false;
            }
            sequence = seq;
        }

        var payload = Array.Empty<byte>();
        if (offset < data.Length)
        {
            if (!TryReadInt32(data, ref offset, out var payloadLength) || payloadLength < 0
                || offset + payloadLength > data.Length)
            {
                error = "帧负载长度无效。";
                return false;
            }
            payload = data.Slice(offset, payloadLength).ToArray();
        }
        frame = new DoubaoSpeechFrame(
            protocolVersion,
            headerSize,
            (DoubaoSpeechMessageType)messageTypeValue,
            flags,
            serialization,
            compression,
            sequence,
            eventId,
            sessionId,
            errorCode,
            payload);
        return true;
    }

    /// <summary>Decompress (when flagged) and return the frame payload bytes. Returns null when
    /// the compression method is unknown or gzip data is invalid.</summary>
    public static byte[]? DecodePayload(DoubaoSpeechFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (frame.Compression == CompressionNone)
            return frame.Payload;
        if (frame.Compression != CompressionGzip)
            return null;
        try
        {
            using var input = new MemoryStream(frame.Payload);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>Extract the transcript text from a Doubao ASR JSON response. Supports the v3
    /// <c>result.text</c>/<c>result.utterances</c> shape and the older <c>payload_msg.result</c>
    /// shape. Missing or non-JSON contents return null instead of inventing text.</summary>
    public static string? ExtractSttText(byte[] payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.TryGetProperty("result", out var result))
            {
                if (result.ValueKind == JsonValueKind.String)
                    return NonEmpty(result.GetString());
                if (result.ValueKind == JsonValueKind.Object)
                {
                    if (result.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String
                        && NonEmpty(text.GetString()) is { } value)
                        return value;
                    if (result.TryGetProperty("utterances", out var utterances)
                        && utterances.ValueKind == JsonValueKind.Array)
                    {
                        var builder = new StringBuilder();
                        foreach (var utterance in utterances.EnumerateArray())
                        {
                            if (utterance.ValueKind == JsonValueKind.Object
                                && utterance.TryGetProperty("text", out var part)
                                && part.ValueKind == JsonValueKind.String)
                                builder.Append(NonEmpty(part.GetString()));
                        }
                        return NonEmpty(builder.ToString());
                    }
                }
            }
            if (root.TryGetProperty("payload_msg", out var payloadMsg)
                && payloadMsg.ValueKind == JsonValueKind.Object
                && payloadMsg.TryGetProperty("result", out var oldResult))
            {
                if (oldResult.ValueKind == JsonValueKind.String)
                    return NonEmpty(oldResult.GetString());
                if (oldResult.ValueKind == JsonValueKind.Array)
                {
                    var builder = new StringBuilder();
                    foreach (var item in oldResult.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.Object
                            && item.TryGetProperty("text", out var part)
                            && part.ValueKind == JsonValueKind.String)
                            builder.Append(NonEmpty(part.GetString()));
                    }
                    return NonEmpty(builder.ToString());
                }
            }
        }
        catch (JsonException)
        {
        }
        return null;
    }

    /// <summary>Return the final marker from a Doubao ASR JSON response when explicitly present.</summary>
    public static bool TryReadSttFinal(byte[] payload, out bool isFinal)
    {
        isFinal = false;
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.TryGetProperty("is_final", out var final) && final.ValueKind == JsonValueKind.True)
                isFinal = true;
            else if (root.TryGetProperty("is_final", out final) && final.ValueKind == JsonValueKind.False)
                isFinal = false;
            else if (root.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object
                     && result.TryGetProperty("is_final", out final))
                isFinal = final.ValueKind == JsonValueKind.True;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? NonEmpty(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static byte[] Gzip(byte[] payload)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true))
            gzip.Write(payload, 0, payload.Length);
        return output.ToArray();
    }

    private static void WriteInt32(Stream stream, int value)
    {
        Span<byte> buffer = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(buffer, value);
        stream.Write(buffer);
    }

    private static void WriteString(Stream stream, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        WriteInt32(stream, bytes.Length);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static bool TryReadInt32(ReadOnlySpan<byte> data, ref int offset, out int value)
    {
        value = 0;
        if (offset + 4 > data.Length)
            return false;
        value = BinaryPrimitives.ReadInt32BigEndian(data.Slice(offset, 4));
        offset += 4;
        return true;
    }

    private static bool TryReadString(ReadOnlySpan<byte> data, ref int offset, out string value)
    {
        value = string.Empty;
        if (!TryReadInt32(data, ref offset, out var length) || length < 0 || offset + length > data.Length)
            return false;
        value = Encoding.UTF8.GetString(data.Slice(offset, length));
        offset += length;
        return true;
    }
}
