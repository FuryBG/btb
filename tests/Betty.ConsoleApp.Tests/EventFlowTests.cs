using Betty.Betting;
using Betty.Betting.Events;
using Betty.ConsoleApp.Tests.Helpers;
using Betty.Messaging;
using Betty.Wallet;
using Betty.Wallet.Events;
using Microsoft.Extensions.DependencyInjection;

namespace Betty.ConsoleApp.Tests;

//the libraries do not know the message bus, yet all their events arrive on it
public class EventFlowTests
{
    private static readonly Guid WalletId = Guid.NewGuid();

    //subscribes to every kind of event and writes down the names, in the order they arrived
    private sealed class EventNames
    {
        public List<string> Names { get; } = new();
    }

    private sealed class NameCollector<TEvent> : IEventHandler<TEvent>
    {
        private readonly EventNames _names;

        public NameCollector(EventNames names)
        {
            _names = names;
        }

        public Task HandleAsync(TEvent @event, CancellationToken cancellationToken = default)
        {
            _names.Names.Add(typeof(TEvent).Name);

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task OneWinningBet_PutsTheEventsOfTheWalletAndOfBettingOnTheBus()
    {
        var names = new EventNames();

        var services = new ServiceCollection();
        services.AddBettyConsole(TestConfiguration.Create(new Dictionary<string, string?>
        {
            ["SlotGame:MinBet"] = "1",
            ["SlotGame:MaxBet"] = "10",
            ["SlotGame:PayoutTiers:0:Name"] = "Always double",
            ["SlotGame:PayoutTiers:0:Chance"] = "1",
            ["SlotGame:PayoutTiers:0:MinMultiplier"] = "2",
            ["SlotGame:PayoutTiers:0:MaxMultiplier"] = "2"
        }));
        services.AddSingleton(names);
        services.AddSingleton(typeof(IEventHandler<>), typeof(NameCollector<>));

        await using var app = services.BuildServiceProvider();
        await app.GetRequiredService<IWalletService>().DepositAsync(WalletId, 10m, Guid.NewGuid());
        await app.GetRequiredService<IBettingService>().PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        Assert.Equal(
            [
                nameof(FundsCredited),  //the deposit
                nameof(FundsDebited),   //the stake
                nameof(BetPlaced),
                nameof(FundsCredited),  //the win
                nameof(BetSettled)
            ],
            names.Names);
    }
}
