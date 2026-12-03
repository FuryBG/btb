using Betty.Wallet.Tests.Helpers;

namespace Betty.Wallet.Tests;

//one wallet service serves many players, and their money never mixes
public class ManyWalletsTests
{

    [Fact]
    public async Task OnePlayer_CannotSpendAnotherPlayersMoney()
    {
        var fixture = new WalletFixture();
        var rich = fixture.Wallet;
        var poor = fixture.AnotherWallet();
        await rich.DepositAsync(1000m);

        var result = await poor.WithdrawAsync(1m);

        Assert.Equal(WalletError.InsufficientFunds, result.Error);
        Assert.Equal(1000m, await rich.GetBalanceAsync());
    }

    [Fact]
    public async Task TheSameRequestIdInTwoWallets_IsTwoDifferentMovements()
    {
        //a repeat is only a repeat inside the same wallet
        var fixture = new WalletFixture();
        var anna = fixture.Wallet;
        var boris = fixture.AnotherWallet();
        var reference = Guid.NewGuid();
        var requestId = Guid.NewGuid();

        await anna.CreditAsync(30m, "Win", reference, requestId);
        await boris.CreditAsync(30m, "Win", reference, requestId);

        Assert.Equal(30m, await anna.GetBalanceAsync());
        Assert.Equal(30m, await boris.GetBalanceAsync());
    }

    [Fact]
    public async Task ManyPlayersAtOnce_EachKeepExactlyTheirOwnMoney()
    {
        const int players = 20;
        const int depositsEach = 200;

        var fixture = new WalletFixture();
        var wallets = Enumerable.Range(0, players).Select(_ => fixture.AnotherWallet()).ToList();

        //every player deposits $1 many times, all of them at the same time
        await Task.WhenAll(wallets.Select(wallet => Task.Run(async () =>
        {
            for (var i = 0; i < depositsEach; i++)
            {
                await wallet.DepositAsync(1m);
            }
        })));

        foreach (var wallet in wallets)
        {
            Assert.Equal(depositsEach, await wallet.GetBalanceAsync());
            Assert.Equal(depositsEach, fixture.EntriesOf(wallet.Id).Count);
        }
    }
}
