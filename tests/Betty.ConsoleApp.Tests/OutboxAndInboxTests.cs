using Betty.ConsoleApp.Tests.Helpers;
using Betty.Messaging;
using Betty.Wallet;
using Betty.Wallet.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Betty.ConsoleApp.Tests;

//the whole chain with the real wiring: wallet -> outbox -> message bus -> inbox -> subscribers
public class OutboxAndInboxTests
{
    //counts the deposits it was told about
    private sealed class DepositCounter : IEventHandler<FundsCredited>
    {
        public int Count { get; private set; }

        public Task HandleAsync(FundsCredited @event, CancellationToken cancellationToken = default)
        {
            Count++;

            return Task.CompletedTask;
        }
    }

    //a subscriber that is down for a while, for example a bonus service
    private sealed class BonusService : IEventHandler<FundsCredited>
    {
        public bool IsDown { get; set; }

        public int Count { get; private set; }

        public Task HandleAsync(FundsCredited @event, CancellationToken cancellationToken = default)
        {
            if (IsDown)
            {
                throw new InvalidOperationException("The bonus service is down.");
            }

            Count++;

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task ASubscriberThatWasDown_GetsTheEventLater_AndNobodyGetsItTwice()
    {
        var counter = new DepositCounter();
        var bonuses = new BonusService { IsDown = true };

        var services = new ServiceCollection();
        services.AddBettyConsole(TestConfiguration.Create());
        services.AddSingleton<IEventHandler<FundsCredited>>(counter);
        services.AddSingleton<IEventHandler<FundsCredited>>(bonuses);

        await using var app = services.BuildServiceProvider();
        var wallets = app.GetRequiredService<IWalletService>();
        var outbox = app.GetRequiredService<IWalletOutbox>();
        var walletId = Guid.NewGuid();

        //the deposit goes through although one subscriber is down
        var result = await wallets.DepositAsync(walletId, 10m, Guid.NewGuid());

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, await wallets.GetBalanceAsync(walletId));
        Assert.Equal(1, counter.Count);
        Assert.Equal(0, bonuses.Count);

        //the subscriber is back, and the outbox tries again (the app does this every few seconds)
        bonuses.IsDown = false;
        var announced = await outbox.AnnouncePendingAsync();

        Assert.Equal(1, announced);
        //the one that missed it got it now
        Assert.Equal(1, bonuses.Count);
        //and the one that already had it was not told a second time: the inbox remembered
        Assert.Equal(1, counter.Count);

        //nothing is owed any more
        Assert.Equal(0, await outbox.AnnouncePendingAsync());
    }
}
