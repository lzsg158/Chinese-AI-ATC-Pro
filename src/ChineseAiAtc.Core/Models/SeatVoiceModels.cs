namespace ChineseAiAtc.Core.Models;

/// <summary>同席位在多次会话中保持同一音色的分配结果。</summary>
public sealed record SeatVoiceAssignment(string SeatKey, string Language, string VoiceId, int Bucket);
