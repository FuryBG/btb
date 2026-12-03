namespace Betty.Wallet.Ledger;

public interface ILedger
{
    // Every entry of the wallet, oldest first.
    Task<IReadOnlyList<LedgerEntry>> GetEntriesAsync(Guid walletId, CancellationToken cancellationToken = default);
}
