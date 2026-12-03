using Betty.Wallet.Ledger;

namespace Betty.Wallet.Internal;

// Internal on purpose: the store is where the wallet's atomicity is kept, so a host cannot replace it.
internal interface ILedgerStore : ILedger
{
    // Writes the entry and, in the same atomic step, records it as not announced yet (the outbox).
    // Only the next entry of a wallet is accepted (Sequence = newest + 1). Anything else throws,
    // like a unique key on (WalletId, Sequence): the last guard against a writer that went around the wallet's lock.
    Task AppendAsync(LedgerEntry entry, CancellationToken cancellationToken = default);

    Task<LedgerEntry?> GetLastAsync(Guid walletId, CancellationToken cancellationToken = default);

    Task<LedgerEntry?> FindByRequestAsync(Guid walletId, Guid requestId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LedgerEntry>> GetUnannouncedAsync(CancellationToken cancellationToken = default);

    Task MarkAnnouncedAsync(LedgerEntry entry, CancellationToken cancellationToken = default);
}
