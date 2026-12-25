using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Core.Services;

/// <summary>
/// Storage boundary for the minimal client account session. A Windows host must store
/// the session with OS-protected storage; this project's offline implementation keeps it
/// in process memory only and never writes the token to a plain text file.
/// </summary>
public interface IAccountSessionVault
{
    AccountSession? Load();
    void Save(AccountSession session);
    void Clear();
}

/// <summary>
/// In-memory session vault for the offline boundary and tests. Losing its contents on
/// process exit is intentional; persistent protected storage is a Windows/PC task.
/// </summary>
public sealed class InMemoryAccountSessionVault : IAccountSessionVault
{
    private readonly object _gate = new();
    private AccountSession? _session;

    public AccountSession? Load()
    {
        lock (_gate)
        {
            return _session;
        }
    }

    public void Save(AccountSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        lock (_gate)
        {
            _session = session;
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _session = null;
        }
    }
}

/// <summary>
/// Local data separated by account id. R16.09 requires that switching accounts or
/// logging out never exposes the previous account's data; the client clears this store
/// on either event, and keys are also namespaced by account id as a second boundary.
/// </summary>
public sealed class AccountScopedDataStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Dictionary<string, string>> _accounts = new(StringComparer.Ordinal);

    public string? Get(string accountId, string key)
    {
        lock (_gate)
        {
            return _accounts.TryGetValue(accountId, out var values) &&
                   values.TryGetValue(key, out var value)
                ? value
                : null;
        }
    }

    public void Set(string accountId, string key, string value)
    {
        lock (_gate)
        {
            if (!_accounts.TryGetValue(accountId, out var values))
            {
                values = new Dictionary<string, string>(StringComparer.Ordinal);
                _accounts[accountId] = values;
            }
            values[key] = value;
        }
    }

    public void ClearAccount(string accountId)
    {
        lock (_gate)
        {
            _accounts.Remove(accountId);
        }
    }

    public void ClearAll()
    {
        lock (_gate)
        {
            _accounts.Clear();
        }
    }
}
