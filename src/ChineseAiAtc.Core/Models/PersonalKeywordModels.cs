namespace ChineseAiAtc.Core.Models;

/// <summary>个人关键词词表的一次命中记录。</summary>
public sealed record KeywordMatch(string Canonical, string MatchedKeyword, bool WasCorrection);
