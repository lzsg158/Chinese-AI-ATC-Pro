namespace ChineseAiAtc.Core.Models;

/// <summary>One transcript update from a streaming recognition response.</summary>
public sealed record DoubaoSttChunk(string Text, bool IsFinal);

/// <summary>Result of a single streaming recognition call. Completed is true only after a
/// final response or a normal server close; Error contains the failure reason otherwise.</summary>
public sealed record DoubaoSttResult(
    bool Completed,
    string Text,
    IReadOnlyList<DoubaoSttChunk> Chunks,
    string Error);

/// <summary>Result of one TTS synthesis call. Pcm holds the received audio frames (s16le PCM);
/// Completed becomes true only after the provider's session finished event.</summary>
public sealed record DoubaoTtsResult(
    bool Completed,
    byte[] Pcm,
    string Error);
