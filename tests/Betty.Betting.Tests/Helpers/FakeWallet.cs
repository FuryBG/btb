using Betty.Wallet;

namespace Betty.Betting.Tests.Helpers;

//stands in for the wallet service: answers Debit and Credit as told and writes down everything it was asked to do
internal sealed class FakeWallet : IWalletTransactions
{
    public WalletError? DebitError { get; set; }

    public WalletError? CreditError { get; set; }

    //for example "Debit Bet 5", "Credit Win 30", "Credit Refund 5"
    public List<string> Calls { get; } = new();

    public List<Guid> WalletIds { get; } = new();

    public List<Guid> References { get; } = new();

    //the cancellation token of every call, so tests can see what betting passed on
    public List<CancellationToken> Tokens { get; } = new();

    public Task<WalletResult> DebitAsync(Guid walletId, decimal amount, string reason, Guid reference, Guid requestId, CancellationToken cancellationToken = default)
    {
        Record("Debit", walletId, amount, reason, reference, cancellationToken);

        return Task.FromResult(Answer(DebitError));
    }

    public Task<WalletResult> CreditAsync(Guid walletId, decimal amount, string reason, Guid reference, Guid requestId, CancellationToken cancellationToken = default)
    {
        Record("Credit", walletId, amount, reason, reference, cancellationToken);

        return Task.FromResult(Answer(CreditError));
    }

    private void Record(string call, Guid walletId, decimal amount, string reason, Guid reference, CancellationToken cancellationToken)
    {
        Calls.Add($"{call} {reason} {amount:0.##}");
        WalletIds.Add(walletId);
        References.Add(reference);
        Tokens.Add(cancellationToken);
    }

    private static WalletResult Answer(WalletError? error)
    {
        if (error is null)
        {
            return WalletResult.Success();
        }

        return WalletResult.Failure(error.Value);
    }
}
