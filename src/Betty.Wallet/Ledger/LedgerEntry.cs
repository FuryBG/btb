namespace Betty.Wallet.Ledger;

// Sequence is the position in the ledger of its wallet (1, 2, 3...); the store only accepts the next one.
// RequestId is the caller's id of this one request: the same request id never moves money twice.
// Reference is what the movement belongs to in the caller's world (a bet id, for example); a deposit or a withdrawal has none.
public sealed record LedgerEntry(
    Guid Id,
    Guid WalletId,
    long Sequence,
    DateTimeOffset Timestamp,
    EntryDirection Direction,
    decimal Amount,
    decimal BalanceAfter,
    string Reason,
    Guid RequestId,
    Guid? Reference);
