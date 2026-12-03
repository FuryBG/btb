using Betty.Betting.Tests.Helpers;
using Betty.Game;
using Betty.Wallet;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Betty.Betting.Tests;

//the real wallet with a game that always loses, under many bets at once
public class ConcurrentBetsTests
{
    private static ServiceProvider BuildCasino()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Wallet:MaxAmount"] = "1000000",
                ["Wallet:MaxBalance"] = "1000000"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddWallet(configuration);
        services.AddSingleton<IGame>(new FakeGame { WinAmount = 0m });
        services.AddBetting(configuration);

        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task ManyBetsOfOnePlayerAtOnce_CannotSpendMoreThanThereIs()
    {
        //$50 in the wallet and bets of $10 that all lose: exactly five may go through, however they are timed
        await using var casino = BuildCasino();
        var wallets = casino.GetRequiredService<IWalletService>();
        var betting = casino.GetRequiredService<IBettingService>();
        var walletId = Guid.NewGuid();
        await wallets.DepositAsync(walletId, 50m, Guid.NewGuid());

        var bets = Enumerable.Range(0, 40).Select(_ => Task.Run(() => betting.PlaceBetAsync(walletId, 10m, Guid.NewGuid())));
        var results = await Task.WhenAll(bets);

        Assert.Equal(5, results.Count(result => result.IsPlaced));
        Assert.Equal(35, results.Count(result => result.Error == BetError.InsufficientFunds));
        Assert.Equal(0m, await wallets.GetBalanceAsync(walletId));
    }

    [Fact]
    public async Task TheSameBetRequestManyTimesAtOnce_IsPlayedOnce()
    {
        //one request id sent 20 times at the same moment, with the real wallet behind it
        await using var casino = BuildCasino();
        var wallets = casino.GetRequiredService<IWalletService>();
        var betting = casino.GetRequiredService<IBettingService>();
        var walletId = Guid.NewGuid();
        var requestId = Guid.NewGuid();
        await wallets.DepositAsync(walletId, 50m, Guid.NewGuid());

        var bets = Enumerable.Range(0, 20).Select(_ => Task.Run(() => betting.PlaceBetAsync(walletId, 10m, requestId)));
        var results = await Task.WhenAll(bets);

        //a call that came while the first was still running got AlreadyPlaced, a later one got the first answer again
        Assert.All(results, result => Assert.True(result.IsPlaced || result.Error == BetError.AlreadyPlaced));
        Assert.Contains(results, result => result.IsPlaced);

        //one round was played and one stake was taken, not twenty
        var game = (FakeGame)casino.GetRequiredService<IGame>();
        Assert.Equal(1, game.RoundsPlayed);
        Assert.Equal(40m, await wallets.GetBalanceAsync(walletId));
    }
}
