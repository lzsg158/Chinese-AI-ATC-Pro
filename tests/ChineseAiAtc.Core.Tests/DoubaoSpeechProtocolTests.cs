using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text;
using System.Text.Json;
using ChineseAiAtc.Core.Models;
using ChineseAiAtc.Core.Services;

namespace ChineseAiAtc.Core.Tests;

[TestClass]
public sealed class DoubaoSpeechProtocolTests
{
    [TestMethod]
    public void FullClientRequestRoundTripsWithGzipPayload()
    {
        var payload = Encoding.UTF8.GetBytes("{\"hello\":\"世界\"}");
        var frame = DoubaoSpeechProtocol.BuildFrame(
            DoubaoSpeechMessageType.FullClientRequest,
            DoubaoSpeechProtocol.FlagNoSequence,
            payload,
            json: true,
            gzip: true);
        Assert.AreEqual(1, frame[0] >> 4);
        Assert.IsTrue(DoubaoSpeechProtocol.TryParseFrame(frame, out var parsed, out var error), error);
        Assert.IsNotNull(parsed);
        Assert.AreEqual(DoubaoSpeechMessageType.FullClientRequest, parsed!.MessageType);
        Assert.AreEqual(DoubaoSpeechProtocol.CompressionGzip, parsed.Compression);
        Assert.AreEqual(DoubaoSpeechProtocol.SerializationJson, parsed.Serialization);
        var decoded = DoubaoSpeechProtocol.DecodePayload(parsed);
        Assert.IsNotNull(decoded);
        CollectionAssert.AreEqual(payload, decoded);
    }

    [TestMethod]
    public void AudioFramesUseNoSequenceAndLastPacketFlag()
    {
        var audio = DoubaoSpeechProtocol.BuildAudioFrame(new byte[] { 1, 2, 3, 4 }, last: false);
        Assert.IsTrue(DoubaoSpeechProtocol.TryParseFrame(audio, out var first, out var error), error);
        Assert.AreEqual(DoubaoSpeechProtocol.FlagNoSequence, first!.Flags);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, first.Payload);

        var last = DoubaoSpeechProtocol.BuildAudioFrame(Array.Empty<byte>(), last: true);
        Assert.IsTrue(DoubaoSpeechProtocol.TryParseFrame(last, out var final, out error), error);
        Assert.AreEqual(DoubaoSpeechProtocol.FlagLastPacket, final!.Flags);
        Assert.AreEqual(0, final.Payload.Length);
    }

    [TestMethod]
    public void SequenceFlaggedServerFrameCarriesSequence()
    {
        var payload = Encoding.UTF8.GetBytes("{\"result\":{\"text\":\"国航幺两三四\"}}");
        var frame = DoubaoSpeechProtocol.BuildFrame(
            DoubaoSpeechMessageType.FullServerResponse,
            DoubaoSpeechProtocol.FlagPositiveSequence,
            payload,
            json: true,
            sequence: 7);
        Assert.IsTrue(DoubaoSpeechProtocol.TryParseFrame(frame, out var parsed, out var error), error);
        Assert.AreEqual(7, parsed!.Sequence);
        Assert.AreEqual("国航幺两三四", DoubaoSpeechProtocol.ExtractSttText(parsed.Payload));
    }

    [TestMethod]
    public void EventFrameCarriesEventSessionAndPayload()
    {
        var body = Encoding.UTF8.GetBytes("{}");
        var frame = DoubaoSpeechProtocol.BuildEventFrame(
            DoubaoSpeechProtocol.EventTaskRequest, "session-1", body);
        Assert.IsTrue(DoubaoSpeechProtocol.TryParseFrame(frame, out var parsed, out var error), error);
        Assert.AreEqual(1, parsed!.ProtocolVersion);
        Assert.AreEqual(DoubaoSpeechProtocol.FlagWithEvent, parsed.Flags);
        Assert.AreEqual(DoubaoSpeechProtocol.EventTaskRequest, parsed.Event);
        Assert.AreEqual("session-1", parsed.SessionId);
        CollectionAssert.AreEqual(body, parsed.Payload);
    }

    [TestMethod]
    public void SessionFinishedFrameWithoutPayloadParses()
    {
        var frame = DoubaoSpeechProtocol.BuildEventFrame(
            DoubaoSpeechProtocol.EventSessionFinished, "session-2", Array.Empty<byte>());
        // The server session-finished event carries two content strings instead of a session id;
        // a zero-length payload frame is still a valid local shape.
        Assert.IsTrue(DoubaoSpeechProtocol.TryParseFrame(frame, out var parsed, out var error), error);
        Assert.AreEqual(DoubaoSpeechProtocol.EventSessionFinished, parsed!.Event);
    }

    [TestMethod]
    public void ErrorInformationCarriesCode()
    {
        var frame = DoubaoSpeechProtocol.BuildFrame(
            DoubaoSpeechMessageType.ErrorInformation,
            DoubaoSpeechProtocol.FlagNoSequence,
            Encoding.UTF8.GetBytes("bad"),
            json: false,
            errorCode: 55000000);
        Assert.IsTrue(DoubaoSpeechProtocol.TryParseFrame(frame, out var parsed, out var error), error);
        Assert.AreEqual(55000000, parsed!.ErrorCode);
        Assert.AreEqual("bad", Encoding.UTF8.GetString(parsed.Payload));
    }

    [TestMethod]
    public void MalformedFramesAreRejected()
    {
        Assert.IsFalse(DoubaoSpeechProtocol.TryParseFrame(new byte[2], out _, out _));
        var truncated = DoubaoSpeechProtocol.BuildEventFrame(
            DoubaoSpeechProtocol.EventTaskRequest, "session", Encoding.UTF8.GetBytes("{}"));
        Assert.IsFalse(DoubaoSpeechProtocol.TryParseFrame(truncated.AsSpan(0, truncated.Length - 2), out _, out _));
    }

    [TestMethod]
    public void ExtractSttTextSupportsCurrentAndOldShapes()
    {
        var current = Encoding.UTF8.GetBytes("{\"result\":{\"text\":\"申请推出\"}}");
        Assert.AreEqual("申请推出", DoubaoSpeechProtocol.ExtractSttText(current));
        var utterances = Encoding.UTF8.GetBytes("{\"result\":{\"utterances\":[{\"text\":\"申请\"},{\"text\":\"推出\"}]}}");
        Assert.AreEqual("申请推出", DoubaoSpeechProtocol.ExtractSttText(utterances));
        var old = Encoding.UTF8.GetBytes("{\"payload_msg\":{\"result\":[{\"text\":\"联系塔台\"}]}}");
        Assert.AreEqual("联系塔台", DoubaoSpeechProtocol.ExtractSttText(old));
        Assert.IsNull(DoubaoSpeechProtocol.ExtractSttText(Encoding.UTF8.GetBytes("not-json")));
        Assert.IsNull(DoubaoSpeechProtocol.ExtractSttText(Encoding.UTF8.GetBytes("{\"result\":{\"text\":\"  \"}}")));
    }

    [TestMethod]
    public void SttFinalMarkerIsReadOnlyWhenPresent()
    {
        Assert.IsTrue(DoubaoSpeechProtocol.TryReadSttFinal(Encoding.UTF8.GetBytes("{\"is_final\":true}"), out var final));
        Assert.IsTrue(final);
        Assert.IsTrue(DoubaoSpeechProtocol.TryReadSttFinal(Encoding.UTF8.GetBytes("{\"result\":{\"text\":\"a\"}}"), out final));
        Assert.IsFalse(final);
        Assert.IsFalse(DoubaoSpeechProtocol.TryReadSttFinal(Encoding.UTF8.GetBytes("x" ), out _));
    }

    [TestMethod]
    public void TtsPayloadCarriesRequestedParameters()
    {
        var json = DoubaoSpeechProtocol.BuildTtsPayload(200, "可以起飞", "voice-1", 24000, 10, -5);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        Assert.AreEqual(200, root.GetProperty("event").GetInt32());
        Assert.AreEqual("BidirectionalTTS", root.GetProperty("namespace").GetString());
        var req = root.GetProperty("req_params");
        Assert.AreEqual("可以起飞", req.GetProperty("text").GetString());
        Assert.AreEqual("voice-1", req.GetProperty("speaker").GetString());
        var audio = req.GetProperty("audio_params");
        Assert.AreEqual("pcm", audio.GetProperty("format").GetString());
        Assert.AreEqual(24000, audio.GetProperty("sample_rate").GetInt32());
    }

    [TestMethod]
    public void AuthenticationUsesEnvironmentReferencesAndKeepsSecretsOutOfErrors()
    {
        var settings = new DoubaoSttSettings { ResourceId = "volc.bigasr.sauc.duration" };
        var env = new Dictionary<string, string?>
        {
            [DoubaoSttSettings.DefaultApiKeyEnvironmentVariable] = "secret-value"
        };
        Assert.IsTrue(DoubaoSpeechAuthentication.TryBuildSttHeaders(
            settings, name => env.GetValueOrDefault(name), out var headers, out var error), error);
        Assert.AreEqual("secret-value", headers["X-Api-Key"]);
        Assert.AreEqual("volc.bigasr.sauc.duration", headers["X-Api-Resource-Id"]);
        Assert.IsTrue(headers.ContainsKey("X-Api-Request-Id"));
        Assert.IsTrue(headers.ContainsKey("X-Api-Connect-Id"));

        Assert.IsFalse(DoubaoSpeechAuthentication.TryBuildSttHeaders(
            settings, _ => null, out _, out error));
        Assert.IsFalse(error.Contains("secret-value", StringComparison.Ordinal));
        Assert.IsTrue(error.Contains(DoubaoSttSettings.DefaultApiKeyEnvironmentVariable, StringComparison.Ordinal));
    }

    [TestMethod]
    public void TtsClientRejectsInvalidRequestsBeforeConnecting()
    {
        var settings = new DoubaoTtsSettings
        {
            ResourceId = "seed-tts-1.0",
            AuthorizedVoiceTypes = new[] { "voice-1" }
        };
        var client = new DoubaoTtsClient();
        var empty = client.SynthesizePcmAsync(settings, "voice-1", " ", environment: _ => null).GetAwaiter().GetResult();
        Assert.IsFalse(empty.Completed);
        var voice = client.SynthesizePcmAsync(settings, "voice-2", "可以起飞", environment: _ => null)
            .GetAwaiter().GetResult();
        Assert.IsFalse(voice.Completed);
        Assert.IsTrue(voice.Error.Contains("授权音色", StringComparison.Ordinal));
    }

    [TestMethod]
    public void SttClientRejectsInvalidChunkSizeBeforeConnecting()
    {
        var settings = new DoubaoSttSettings { ResourceId = "volc.bigasr.sauc.duration" };
        var client = new DoubaoSttClient();
        var result = client.TranscribePcmAsync(settings, new byte[4], chunkBytes: 1, environment: _ => null)
            .GetAwaiter().GetResult();
        Assert.IsFalse(result.Completed);
        Assert.IsTrue(result.Error.Contains("分片大小", StringComparison.Ordinal));
    }
}
