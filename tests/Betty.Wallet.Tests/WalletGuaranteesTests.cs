using Betty.Wallet.Ledger;
using Betty.Wallet.Tests.Helpers;

namespace Betty.Wallet.Tests;

//the promises the wallet makes beyond plain arithmetic: it survives a restart,
//a repeated request moves money once, owed money is never refused, and it is safe under load
public class WalletGuaranteesTests
{
    [Fact]
    public async Task AfterARestart_TheBalanceContinuesFromTheLedger()
    {
        var fixture = new WalletFixture();
        await fixture.Wallet.DepositAsync(100m);
        await fixture.Wallet.WithdrawAsync(30m);

        var restarted = fixture.OpenWalletAfterRestart();

        Assert.Equal(70m, await restarted.GetBalanceAsync());

        await restarted.WithdrawAsync(20m);
        Assert.Equal(50m, await restarted.GetBalanceAsync());
        Assert.Equal(50m, fixture.LastEntry!.BalanceAfter);
    }

    [Fact]
    public async Task RepeatedDebit_IsAnsweredWithSuccess_EvenWhenTheMoneyIsGoneByNow()
    {
        //the first call took the last $5. The repeat must not say "insufficient funds":
        //the money it asks for was already taken, by this very request.
        var fixture = new WalletFixture();
        var betId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        await fixture.Wallet.DepositAsync(5m);

        await fixture.Wallet.DebitAsync(5m, "Bet", betId, requestId);
        var repeat = await fixture.Wallet.DebitAsync(5m, "Bet", betId, requestId);

        Assert.True(repeat.IsSuccess);
        Assert.Equal(0m, await fixture.Wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task ARequestIdThatWasUsedForAnotherMovement_IsRefused()
    {
        var fixture = new WalletFixture();
        var betId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        await fixture.Wallet.CreditAsync(30m, "Win", betId, requestId);

        //the same request id, but it now asks for another amount
        var result = await fixture.Wallet.CreditAsync(300m, "Win", betId, requestId);

        Assert.Equal(WalletError.RequestConflict, result.Error);
        Assert.Equal(30m, await fixture.Wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task ARepeatedDeposit_MovesTheMoneyOnlyOnce()
    {
        //the same request arrives twice, for example because the caller did not see the first answer
        var fixture = new WalletFixture();
        var requestId = Guid.NewGuid();

        var first = await fixture.Wallet.DepositAsync(10m, requestId);
        var second = await fixture.Wallet.DepositAsync(10m, requestId);

        Assert.False(first.IsRepeat);
        Assert.True(second.IsSuccess);
        Assert.True(second.IsRepeat);
        Assert.Equal(10m, await fixture.Wallet.GetBalanceAsync());
        Assert.Single(fixture.Entries);
    }

    [Fact]
    public async Task MoneyOwedToThePlayer_IsNotRefusedBecauseOfTheBalanceLimit()
    {
        var fixture = new WalletFixture();
        await fixture.Wallet.DepositAsync(WalletFixture.Limit);

        //a deposit is refused at the limit, a win is not
        var deposit = await fixture.Wallet.DepositAsync(10m);
        var win = await fixture.Wallet.CreditAsync(10m, "Win", Guid.NewGuid());

        Assert.Equal(WalletError.BalanceLimitExceeded, deposit.Error);
        Assert.True(win.IsSuccess);
        Assert.Equal(WalletFixture.Limit + 10m, await fixture.Wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task ACallThatIsAlreadyCancelled_MovesNoMoney()
    {
        var fixture = new WalletFixture();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => fixture.Service.DepositAsync(fixture.Wallet.Id, 10m, Guid.NewGuid(), cancelled.Token));

        Assert.Equal(0m, await fixture.Wallet.GetBalanceAsync());
        Assert.Empty(fixture.Entries);
    }

    [Fact]
    public async Task ManyCallsAtOnce_NeverLoseOrInventMoney()
    {
        const int players = 8;
        const int roundsEach = 500;

        var fixture = new WalletFixture();
        await fixture.Wallet.DepositAsync(1000m);

        //every task takes $1 and puts it back, many times, all on the same wallet
        await InParallel(players, async () =>
        {
            for (var i = 0; i < roundsEach; i++)
            {
                await fixture.Wallet.WithdrawAsync(1m);
                await fixture.Wallet.DepositAsync(1m);
            }
        });

        var entries = fixture.Entries;
        Assert.Equal(1000m, await fixture.Wallet.GetBalanceAsync());
        Assert.Equal(1 + players * roundsEach * 2, entries.Count);
        AssertEveryEntryFollowsFromTheOneBefore(entries);
    }

    [Fact]
    public async Task ManyWithdrawalsAtOnce_CannotTakeMoreThanThereIs()
    {
        var fixture = new WalletFixture();
        await fixture.Wallet.DepositAsync(100m);

        //200 attempts to take $1 from a wallet that holds $100
        var successes = 0;
        await InParallel(200, async () =>
        {
            var result = await fixture.Wallet.WithdrawAsync(1m);
            if (result.IsSuccess)
            {
                Interlocked.Increment(ref successes);
            }
        });

        Assert.Equal(100, successes);
        Assert.Equal(0m, await fixture.Wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task TheSameRequestManyTimesAtOnce_MovesTheMoneyOnlyOnce()
    {
        var fixture = new WalletFixture();
        var betId = Guid.NewGuid();
        var requestId = Guid.NewGuid();

        await InParallel(50, async () =>
        {
            await fixture.Wallet.CreditAsync(30m, "Win", betId, requestId);
        });

        Assert.Equal(30m, await fixture.Wallet.GetBalanceAsync());
        Assert.Single(fixture.Entries);
    }

    //starts the same work many times on the thread pool and waits until all of it is done
    private static Task InParallel(int times, Func<Task> work)
    {
        return Task.WhenAll(Enumerable.Range(0, times).Select(_ => Task.Run(work)));
    }

    //the balance written in each entry must be the previous one plus or minus the amount
    private static void AssertEveryEntryFollowsFromTheOneBefore(IReadOnlyList<LedgerEntry> entries)
    {
        var balance = 0m;

        foreach (var entry in entries)
        {
            balance = entry.Direction == EntryDirection.Credit
                ? balance + entry.Amount
                : balance - entry.Amount;

            Assert.Equal(balance, entry.BalanceAfter);
        }
    }
}
