using Betty.Betting;
using Betty.Game.Configuration;
using Betty.Wallet;
using Betty.Wallet.Ledger;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Betty.ConsoleApp.Tests;

//the real composition root with the appsettings.json that ships with the app
public class ShippedConfigurationTests
{
    private static ServiceProvider BuildApp()
    {
        //the app's appsettings.json is copied next to the test assembly
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        var services = new ServiceCollection();
        services.AddBettyConsole(configuration);

        return services.BuildServiceProvider();
    }

    [Fact]
    public void ShippedAppSettings_ContainTheRulesFromTheTask()
    {
        using var app = BuildApp();

        //reading the options also validates them
        var options = app.GetRequiredService<IOptions<SlotGameOptions>>().Value;

        Assert.Equal(1m, options.MinBet);
        Assert.Equal(10m, options.MaxBet);
        Assert.Collection(
            options.PayoutTiers,
            lose =>
            {
                Assert.Equal(0.5m, lose.Chance);
                Assert.True(lose.IsLosing);
            },
            smallWin =>
            {
                Assert.Equal(0.4m, smallWin.Chance);
                Assert.Equal(0m, smallWin.MinMultiplier);
                Assert.Equal(2m, smallWin.MaxMultiplier);
            },
            bigWin =>
            {
                Assert.Equal(0.1m, bigWin.Chance);
                Assert.Equal(2m, bigWin.MinMultiplier);
                Assert.Equal(10m, bigWin.MaxMultiplier);
            });
    }

    [Fact]
    public async Task RealLibrariesWiredTogether_KeepBalanceAndLedgerInStep()
    {
        await using var app = BuildApp();
        var walletId = Guid.NewGuid();
        var wallets = app.GetRequiredService<IWalletService>();
        var betting = app.GetRequiredService<IBettingService>();
        var ledger = app.GetRequiredService<ILedger>();

        await wallets.DepositAsync(walletId, 1000m, Guid.NewGuid());

        var expectedBalance = 1000m;
        for (var i = 0; i < 50; i++)
        {
            var result = await betting.PlaceBetAsync(walletId, 10m, Guid.NewGuid());

            Assert.True(result.IsPlaced);
            //{new balance} = {old balance} - {bet amount} + {win amount}
            expectedBalance = expectedBalance - 10m + result.WinAmount;
            Assert.Equal(expectedBalance, await wallets.GetBalanceAsync(walletId));
        }

        var entries = await ledger.GetEntriesAsync(walletId);
        Assert.Equal(expectedBalance, entries[^1].BalanceAfter);
        Assert.Equal(50, entries.Count(entry => entry.Reason == BetReasons.Bet));
    }
}
