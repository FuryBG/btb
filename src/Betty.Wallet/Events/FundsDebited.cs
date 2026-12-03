using Betty.Wallet.Ledger;

namespace Betty.Wallet.Events;

public sealed record FundsDebited(LedgerEntry Entry);
