namespace Betty.Wallet;

// What a player does with a wallet. A call can be cancelled until the movement is written to the ledger; after that it always finishes.
public interface IWalletService
{
    Task<decimal> GetBalanceAsync(Guid walletId, CancellationToken cancellationToken = default);

    // Every movement carries a request id from the caller, which makes it safe to repeat: the same request moves the money once
    // (the answer then says IsRepeat). A request id that was used for another movement is refused with RequestConflict.
    Task<WalletResult> DepositAsync(Guid walletId, decimal amount, Guid requestId, CancellationToken cancellationToken = default);

    Task<WalletResult> WithdrawAsync(Guid walletId, decimal amount, Guid requestId, CancellationToken cancellationToken = default);
}
