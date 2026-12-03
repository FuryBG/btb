namespace Betty.Wallet.Rules;

// A casino's own rule for deposits and withdrawals, for example a deposit limit. The first rule that says no stops the movement.
// Not asked for CreditAsync and DebitAsync: money owed to the player is never held back, and stakes have the bet rules.
public interface IWalletRule
{
    // Returns null when the movement is allowed. Called while the wallet is locked, so what it reads cannot change before the money moves.
    // A rule may read the ledger. It must not move money in the same wallet: that call would wait for the lock forever.
    Task<WalletRuleViolation?> CheckAsync(WalletRequest request, CancellationToken cancellationToken = default);
}
