using Betty.Wallet.Ledger;

namespace Betty.Wallet.Internal;

internal sealed class InMemoryLedgerStore : ILedgerStore
{
    private readonly Lock _gate = new();

    // one list for all wallets, like one table in a database; every read filters by wallet id
    private readonly List<LedgerEntry> _entries = new();

    // the outbox: the ids of the entries whose event is still owed
    private readonly HashSet<Guid> _unannouncedIds = new();

    public Task AppendAsync(LedgerEntry entry, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            // the check, the entry and its place in the outbox happen under one lock: that is the atomic step
            var entryCount = _entries.Count(existing => existing.WalletId == entry.WalletId);

            if (entry.Sequence != entryCount + 1)
            {
                // the last guard: someone wrote to this wallet without holding its lock
                throw new InvalidOperationException(
                    $"Entry {entry.Sequence} is not the next one of wallet {entry.WalletId}, which has {entryCount} entries.");
            }

            _entries.Add(entry);
            _unannouncedIds.Add(entry.Id);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<LedgerEntry>> GetEntriesAsync(Guid walletId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            // a new list, so the caller cannot change the ledger
            IReadOnlyList<LedgerEntry> entries = _entries.Where(entry => entry.WalletId == walletId).ToList();

            return Task.FromResult(entries);
        }
    }

    public Task<LedgerEntry?> GetLastAsync(Guid walletId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var entry = _entries.LastOrDefault(entry => entry.WalletId == walletId);

            return Task.FromResult(entry);
        }
    }

    public Task<LedgerEntry?> FindByRequestAsync(Guid walletId, Guid requestId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            var entry = _entries.FirstOrDefault(entry => entry.WalletId == walletId && entry.RequestId == requestId);

            return Task.FromResult(entry);
        }
    }

    public Task<IReadOnlyList<LedgerEntry>> GetUnannouncedAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            // like a join of the outbox with the ledger; a new list, in the order the entries were written
            IReadOnlyList<LedgerEntry> unannounced = _entries.Where(entry => _unannouncedIds.Contains(entry.Id)).ToList();

            return Task.FromResult(unannounced);
        }
    }

    public Task MarkAnnouncedAsync(LedgerEntry entry, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _unannouncedIds.Remove(entry.Id);
        }

        return Task.CompletedTask;
    }
}
