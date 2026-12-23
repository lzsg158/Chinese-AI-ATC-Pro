using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Optional durable store for manager-level processed event IDs. A store is advisory:
/// failures must degrade to in-memory idempotency rather than stop ATC routing.
/// </summary>
public interface IAtcProcessedEventStore
{
    /// <summary>
    /// Reads stored records in append order. Returns false with a non-empty error code
    /// when persisted data cannot be trusted; callers must not silently ignore that error.
    /// </summary>
    bool TryLoad(out IReadOnlyList<AtcProcessedEventRecord> records, out string errorCode);

    /// <summary>Appends one record; false with an error code when persistence failed.</summary>
    bool TryAppend(AtcProcessedEventRecord record, out string errorCode);
}
