using Betty.Wallet.Internal;

namespace Betty.Wallet.Tests.Helpers;

//one player's wallet: the wallet service together with that player's wallet id.
//It only passes the id along, so the tests about a single wallet stay short to read.
internal sealed class TestWallet
{
    private readonly WalletService _service;

    public TestWallet(WalletService service, Guid walletId)
    {
        _service = service;
        Id = walletId;
    }

    public Guid Id { get; }

    public Task<decimal> GetBalanceAsync()
    {
        return _service.GetBalanceAsync(Id);
    }

    //a new request every time, like a player who types the command again
    public Task<WalletResult> DepositAsync(decimal amount)
    {
        return _service.DepositAsync(Id, amount, Guid.NewGuid());
    }

    public Task<WalletResult> DepositAsync(decimal amount, Guid requestId)
    {
        return _service.DepositAsync(Id, amount, requestId);
    }

    public Task<WalletResult> WithdrawAsync(decimal amount)
    {
        return _service.WithdrawAsync(Id, amount, Guid.NewGuid());
    }

    //a new request every time, unless the test gives the request id itself
    public Task<WalletResult> CreditAsync(decimal amount, string reason, Guid reference)
    {
        return _service.CreditAsync(Id, amount, reason, reference, Guid.NewGuid());
    }

    public Task<WalletResult> CreditAsync(decimal amount, string reason, Guid reference, Guid requestId)
    {
        return _service.CreditAsync(Id, amount, reason, reference, requestId);
    }

    public Task<WalletResult> DebitAsync(decimal amount, string reason, Guid reference)
    {
        return _service.DebitAsync(Id, amount, reason, reference, Guid.NewGuid());
    }

    public Task<WalletResult> DebitAsync(decimal amount, string reason, Guid reference, Guid requestId)
    {
        return _service.DebitAsync(Id, amount, reason, reference, requestId);
    }
}
