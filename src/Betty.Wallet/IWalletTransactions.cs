namespace Betty.Wallet;

// What another service does with a wallet: it takes a stake, and it pays a win or a refund.
// It is a separate interface from IWalletService, so the side that plays games cannot deposit or withdraw,
// and the side that serves the player cannot pay out a win.
public interface IWalletTransactions
{
    // The reference says what the movement belongs to (a bet id, for example), and several movements can share it.
    // The request id makes the call safe to repeat, as in IWalletService.
    // Money owed to the player is never refused by the casino's limits or rules.
    Task<WalletResult> CreditAsync(Guid walletId, decimal amount, string reason, Guid reference, Guid requestId, CancellationToken cancellationToken = default);

    Task<WalletResult> DebitAsync(Guid walletId, decimal amount, string reason, Guid reference, Guid requestId, CancellationToken cancellationToken = default);
}
