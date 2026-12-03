using Betty.Wallet.Configuration;
using Betty.Wallet.Internal;
using Betty.Wallet.Tests.Helpers;
using Microsoft.Extensions.Options;

namespace Betty.Wallet.Tests;

public class WalletServiceTests
{
    private static async Task<TestWallet> CreateWalletAsync(decimal balance = 0m)
    {
        var wallet = new WalletFixture().Wallet;
        if (balance > 0)
        {
            await wallet.DepositAsync(balance);
        }

        return wallet;
    }

    [Fact]
    public async Task NewWallet_StartsWithZeroBalance()
    {
        var wallet = await CreateWalletAsync();

        Assert.Equal(0m, await wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task Deposit_IncreasesBalance()
    {
        var wallet = await CreateWalletAsync();

        var first = await wallet.DepositAsync(10m);
        var second = await wallet.DepositAsync(5.25m);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Null(second.Error);
        Assert.Equal(15.25m, await wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task Withdraw_DecreasesBalance()
    {
        var wallet = await CreateWalletAsync(20m);

        var result = await wallet.WithdrawAsync(7.50m);

        Assert.True(result.IsSuccess);
        Assert.Equal(12.50m, await wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task Withdraw_MoreThanBalance_FailsAndKeepsBalance()
    {
        var wallet = await CreateWalletAsync(7.90m);

        var result = await wallet.WithdrawAsync(10m);

        Assert.False(result.IsSuccess);
        Assert.Equal(WalletError.InsufficientFunds, result.Error);
        Assert.Equal(7.90m, await wallet.GetBalanceAsync());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(-0.005)]
    public async Task Deposit_NonPositiveAmount_FailsAndKeepsBalance(decimal amount)
    {
        var wallet = await CreateWalletAsync(10m);

        var result = await wallet.DepositAsync(amount);

        Assert.Equal(WalletError.NonPositiveAmount, result.Error);
        Assert.Equal(10m, await wallet.GetBalanceAsync());
    }

    [Theory]
    [InlineData(0.001)]
    [InlineData(1.005)]
    public async Task Deposit_MoreThanTwoDecimals_FailsAndKeepsBalance(decimal amount)
    {
        var wallet = await CreateWalletAsync(10m);

        var result = await wallet.DepositAsync(amount);

        Assert.Equal(WalletError.TooManyDecimalPlaces, result.Error);
        Assert.Equal(10m, await wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task AWalletOfWholeTokens_TakesNoFractions()
    {
        //a casino that plays with tokens: amounts have no decimal places at all
        var fixture = new WalletFixture();
        var tokens = Options.Create(new WalletOptions { MaxAmount = 1000m, MaxBalance = 1000m, DecimalPlaces = 0 });
        var outbox = WalletFixture.CreateOutbox(fixture.Store);
        var wallet = new TestWallet(new WalletService(tokens, fixture.Store, outbox, rules: [], new FixedTimeProvider(WalletFixture.Now)), Guid.NewGuid());

        var whole = await wallet.DepositAsync(10m);
        var half = await wallet.DepositAsync(0.5m);

        Assert.True(whole.IsSuccess);
        Assert.Equal(WalletError.TooManyDecimalPlaces, half.Error);
        Assert.Equal(10m, await wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task Deposit_AboveTheLimit_Fails()
    {
        var wallet = await CreateWalletAsync();

        var result = await wallet.DepositAsync(WalletFixture.Limit + 0.01m);

        Assert.Equal(WalletError.AmountTooLarge, result.Error);
        Assert.Equal(0m, await wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task Credit_AboveTheLimit_StillArrives()
    {
        //a win or a refund is money the player is owed: the wallet may not refuse it after the stake is taken
        var wallet = await CreateWalletAsync();

        var result = await wallet.CreditAsync(WalletFixture.Limit + 0.01m, "Win", Guid.NewGuid());

        Assert.True(result.IsSuccess);
        Assert.Equal(WalletFixture.Limit + 0.01m, await wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task Credit_BiggestDecimal_FailsInsteadOfOverflowing()
    {
        var wallet = await CreateWalletAsync(10m);

        var result = await wallet.CreditAsync(decimal.MaxValue, "Win", Guid.NewGuid());

        Assert.Equal(WalletError.AmountTooLarge, result.Error);
        Assert.Equal(10m, await wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task Deposit_ThatWouldPushBalanceOverTheLimit_FailsAndKeepsBalance()
    {
        var wallet = await CreateWalletAsync(WalletFixture.Limit);

        var result = await wallet.DepositAsync(0.01m);

        Assert.Equal(WalletError.BalanceLimitExceeded, result.Error);
        Assert.Equal(WalletFixture.Limit, await wallet.GetBalanceAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task CreditAndDebit_NeedAReason(string reason)
    {
        var wallet = await CreateWalletAsync(10m);

        //a missing reason is a bug in the calling code, not something a player can cause
        await Assert.ThrowsAsync<ArgumentException>(() => wallet.CreditAsync(1m, reason, Guid.NewGuid()));
        await Assert.ThrowsAsync<ArgumentException>(() => wallet.DebitAsync(1m, reason, Guid.NewGuid()));
    }
}
