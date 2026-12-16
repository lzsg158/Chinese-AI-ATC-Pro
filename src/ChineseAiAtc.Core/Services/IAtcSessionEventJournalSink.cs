using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Optional local persistence boundary. A failed append must not block ATC session processing.
/// </summary>
public interface IAtcSessionEventJournalSink
{
    bool TryAppend(AtcSessionEvent item, out string errorCode);
}
