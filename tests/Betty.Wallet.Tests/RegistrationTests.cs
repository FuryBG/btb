using Betty.Wallet.Events;
using Betty.Wallet.Internal;
using Betty.Wallet.Ledger;
using Betty.Wallet.Tests.Helpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Betty.Wallet.Tests;

public class RegistrationTests
{
    private static readonly Guid WalletId = Guid.NewGuid();

    private static IConfiguration Settings(string maxAmount = "1000", string maxBalance = "5000")
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Wallet:MaxAmount"] = maxAmount,
                ["Wallet:MaxBalance"] = maxBalance
            })
            .Build();
    }

    [Fact]
    public async Task AddWallet_IsEnoughToGetAWorkingWallet()
    {
        //nothing else is registered: no game, no bus, no host
        await using var services = new ServiceCollection().AddWallet(Settings()).BuildServiceProvider();

        var wallets = services.GetRequiredService<IWalletService>();
        await wallets.DepositAsync(WalletId, 10m, Guid.NewGuid());
        await wallets.WithdrawAsync(WalletId, 4m, Guid.NewGuid());

        var entries = await services.GetRequiredService<ILedger>().GetEntriesAsync(WalletId);
        Assert.Equal(6m, await wallets.GetBalanceAsync(WalletId));
        Assert.Equal(2, entries.Count);
    }

    [Fact]
    public async Task TheLimits_ComeFromConfiguration()
    {
        var settings = Settings(maxAmount: "1000", maxBalance: "1500");
        await using var services = new ServiceCollection().AddWallet(settings).BuildServiceProvider();
        var wallets = services.GetRequiredService<IWalletService>();

        var tooLarge = await wallets.DepositAsync(WalletId, 1000.01m, Guid.NewGuid());
        var first = await wallets.DepositAsync(WalletId, 1000m, Guid.NewGuid());
        var overTheBalanceLimit = await wallets.DepositAsync(WalletId, 600m, Guid.NewGuid());

        Assert.Equal(WalletError.AmountTooLarge, tooLarge.Error);
        Assert.True(first.IsSuccess);
        Assert.Equal(WalletError.BalanceLimitExceeded, overTheBalanceLimit.Error);
        Assert.Equal(1000m, await wallets.GetBalanceAsync(WalletId));
    }

    [Fact]
    public void InvalidConfiguration_IsRefused()
    {
        using var services = new ServiceCollection().AddWallet(Settings(maxAmount: "0")).BuildServiceProvider();

        var ex = Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IWalletService>());

        Assert.Contains("MaxAmount must be positive.", ex.Failures);
    }

    [Fact]
    public async Task TheOutboxRetry_SendsWhatIsStillOwed_WhenTheHostStarts()
    {
        //an entry that an earlier run of the host wrote but never announced
        var store = new InMemoryLedgerStore();
        await store.AppendAsync(new LedgerEntry(Guid.NewGuid(), WalletId, 1, WalletFixture.Now, EntryDirection.Credit, 250m, 250m, LedgerReasons.Deposit, Guid.NewGuid(), null));

        var sink = new RecordingWalletEvents();
        var services = new ServiceCollection().AddWallet(Settings());
        services.AddSingleton<ILedgerStore>(store);
        services.AddSingleton<IWalletEventSink>(sink);

        await using var serviceProvider = services.BuildServiceProvider();
        var outboxRetry = serviceProvider.GetServices<IHostedService>().Single();

        //what the host does when it starts
        await outboxRetry.StartAsync(CancellationToken.None);
        await WaitUntilTheOutboxIsEmptyAsync(store);
        await outboxRetry.StopAsync(CancellationToken.None);

        Assert.Single(sink.Events);
    }

    //the retry works in the background, so the test waits for it, but not forever
    private static async Task WaitUntilTheOutboxIsEmptyAsync(InMemoryLedgerStore store)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        while ((await store.GetUnannouncedAsync()).Count > 0)
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}
