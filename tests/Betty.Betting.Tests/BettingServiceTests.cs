using Betty.Betting.Configuration;
using Betty.Betting.Events;
using Betty.Betting.Internal;
using Betty.Betting.Tests.Helpers;
using Betty.Game;
using Betty.Wallet;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Betty.Betting.Tests;

public class BettingServiceTests
{
    private static readonly Guid WalletId = Guid.NewGuid();

    private readonly FakeWallet _wallet = new();
    private readonly FakeGame _game = new();
    private readonly InMemoryBetStore _bets = new();
    private readonly RecordingBettingEvents _events = new();

    private BettingService CreateService()
    {
        return CreateService(_events);
    }

    private BettingService CreateService(params IBettingEventSink[] sinks)
    {
        var outbox = new BettingOutbox(_bets, sinks, NullLogger<BettingOutbox>.Instance);

        return new BettingService(_wallet, _game, _bets, outbox, [], TimeProvider.System);
    }

    [Fact]
    public async Task WinningBet_TakesTheStakeThenPaysTheWin()
    {
        _game.WinAmount = 30m;

        var result = await CreateService().PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        Assert.True(result.IsPlaced);
        Assert.True(result.IsWin);
        Assert.Equal(30m, result.WinAmount);
        Assert.Null(result.Error);
        Assert.Equal(["Debit Bet 5", "Credit Win 30"], _wallet.Calls);
    }

    [Fact]
    public async Task LosingBet_TakesTheStakeAndPaysNothing()
    {
        _game.WinAmount = 0m;

        var result = await CreateService().PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        Assert.True(result.IsPlaced);
        Assert.False(result.IsWin);
        Assert.Equal(0m, result.WinAmount);
        Assert.Equal(["Debit Bet 5"], _wallet.Calls);
    }

    [Fact]
    public async Task TheSameRequestAgain_GetsTheFirstAnswer_AndNothingIsDoneTwice()
    {
        _game.WinAmount = 30m;
        var requestId = Guid.NewGuid();
        var service = CreateService();
        var first = await service.PlaceBetAsync(WalletId, 5m, requestId);

        //the caller did not see the answer and sends the same request again; the game would now pay something else
        _game.WinAmount = 99m;
        var second = await service.PlaceBetAsync(WalletId, 5m, requestId);

        Assert.True(second.IsPlaced);
        Assert.Equal(first.BetId, second.BetId);
        Assert.Equal(30m, second.WinAmount);
        Assert.Equal(1, _game.RoundsPlayed);
        Assert.Equal(["Debit Bet 5", "Credit Win 30"], _wallet.Calls);
    }

    [Fact]
    public async Task ARequestIdOfAnotherPlayersBet_GivesNothingAway()
    {
        _game.WinAmount = 30m;
        var requestId = Guid.NewGuid();
        var service = CreateService();
        await service.PlaceBetAsync(WalletId, 5m, requestId);

        //another player sends the same id
        var result = await service.PlaceBetAsync(Guid.NewGuid(), 5m, requestId);

        Assert.Equal(BetError.AlreadyPlaced, result.Error);
        Assert.Null(result.BetId);
        Assert.Equal(0m, result.WinAmount);
        Assert.Equal(1, _game.RoundsPlayed);
    }

    [Fact]
    public async Task WhileABetIsStillOpen_TheSameRequestIsNotPlacedAgain()
    {
        //another call is placing this bet right now: it is stored and not finished
        var requestId = Guid.NewGuid();
        await _bets.TryAddAsync(new Bet(Guid.NewGuid(), requestId, Guid.NewGuid(), Guid.NewGuid(), WalletId, 5m, 0m, BetStatus.Open, DateTimeOffset.UtcNow, null));

        var result = await CreateService().PlaceBetAsync(WalletId, 5m, requestId);

        Assert.Equal(BetError.AlreadyPlaced, result.Error);
        Assert.Equal(0, _game.RoundsPlayed);
        Assert.Empty(_wallet.Calls);
    }

    [Theory]
    [InlineData(PlayRejection.StakeOutOfRange, BetError.StakeOutOfRange)]
    [InlineData(PlayRejection.TooManyDecimalPlaces, BetError.InvalidStake)]
    public async Task StakeTheGameDoesNotAccept_IsRejectedBeforeAnyMoneyMoves(PlayRejection rejection, BetError expected)
    {
        _game.Rejection = rejection;

        var result = await CreateService().PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        Assert.False(result.IsPlaced);
        Assert.Equal(expected, result.Error);
        Assert.Null(result.BetId);
        Assert.Empty(_wallet.Calls);
        Assert.Equal(0, _game.RoundsPlayed);
        Assert.Empty(_events.Events);
    }

    [Theory]
    [InlineData(WalletError.InsufficientFunds, BetError.InsufficientFunds)]
    [InlineData(WalletError.AmountTooLarge, BetError.StakeRefused)]
    public async Task StakeThatCannotBeTaken_IsRejectedBeforeTheRoundIsPlayed(WalletError walletError, BetError expected)
    {
        _wallet.DebitError = walletError;

        var requestId = Guid.NewGuid();

        var result = await CreateService().PlaceBetAsync(WalletId, 5m, requestId);

        Assert.Equal(expected, result.Error);
        Assert.Equal(0, _game.RoundsPlayed);
        Assert.Empty(_events.Events);
        //no money moved, so no bet is left behind
        Assert.Null(await _bets.FindByRequestAsync(requestId));
    }

    [Fact]
    public async Task WhenTheGameBreaks_TheStakeIsRefunded_AndTheFailureIsNotHidden()
    {
        _game.Failure = new InvalidOperationException("The game is down.");
        var requestId = Guid.NewGuid();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().PlaceBetAsync(WalletId, 5m, requestId));

        Assert.Equal("The game is down.", ex.Message);
        Assert.Equal(["Debit Bet 5", "Credit Refund 5"], _wallet.Calls);

        //the bet is stored as refunded and was never announced as settled
        var bet = await _bets.FindByRequestAsync(requestId);
        Assert.Equal(BetStatus.Refunded, bet!.Status);
        Assert.Empty(_events.Events.OfType<BetSettled>());
    }

    [Fact]
    public async Task WhenTheWalletRefusesTheWin_TheFailureIsNotHidden_AndTheBetIsNotSettled()
    {
        _game.WinAmount = 30m;
        _wallet.CreditError = WalletError.RequestConflict;

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().PlaceBetAsync(WalletId, 5m, Guid.NewGuid()));

        Assert.Empty(_events.Events.OfType<BetSettled>());
    }

    [Fact]
    public async Task WhenASinkFails_BothEventsStayOwed_AndAreDeliveredOnTheNextTry()
    {
        var flaky = new FlakySink { IsBroken = true };
        var outbox = new BettingOutbox(_bets, [flaky], NullLogger<BettingOutbox>.Instance);
        var service = new BettingService(_wallet, _game, _bets, outbox, [], TimeProvider.System);

        var result = await service.PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        //the bet went through, and its two events are still owed
        Assert.True(result.IsPlaced);
        Assert.Empty(flaky.Events);
        Assert.Equal(2, (await _bets.GetUnannouncedAsync()).Count);

        //the sink works again and the retry comes
        flaky.IsBroken = false;
        var announced = await outbox.AnnouncePendingAsync();

        Assert.Equal(2, announced);
        Assert.IsType<BetPlaced>(flaky.Events[0]);
        Assert.IsType<BetSettled>(flaky.Events[1]);
        Assert.Empty(await _bets.GetUnannouncedAsync());
    }

    private sealed class FlakySink : IBettingEventSink
    {
        public bool IsBroken { get; set; }

        public List<object> Events { get; } = new();

        public Task PublishAsync(BetPlaced @event, CancellationToken cancellationToken = default)
        {
            return TakeAsync(@event);
        }

        public Task PublishAsync(BetSettled @event, CancellationToken cancellationToken = default)
        {
            return TakeAsync(@event);
        }

        private Task TakeAsync(object @event)
        {
            if (IsBroken)
            {
                throw new InvalidOperationException("This sink is down.");
            }

            Events.Add(@event);

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task OnceTheBetIsStored_ItCanNoLongerBeCancelled()
    {
        //the bet is stored right before the stake is taken; from then on nothing is cancelled, or the player would be left halfway
        _game.WinAmount = 30m;
        using var caller = new CancellationTokenSource();

        await CreateService().PlaceBetAsync(WalletId, 5m, Guid.NewGuid(), caller.Token);

        Assert.Equal(["Debit Bet 5", "Credit Win 30"], _wallet.Calls);
        Assert.Equal(CancellationToken.None, _wallet.Tokens[0]);
        Assert.Equal(CancellationToken.None, _wallet.Tokens[1]);
    }

    [Fact]
    public async Task EveryMoneyMovementOfABet_CarriesTheSameBetId()
    {
        _game.WinAmount = 30m;

        var result = await CreateService().PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        Assert.NotEqual(Guid.Empty, result.BetId);
        Assert.Equal(2, _wallet.References.Count);
        //and all of it happens in the wallet of the player who placed the bet
        Assert.All(_wallet.WalletIds, walletId => Assert.Equal(WalletId, walletId));
        Assert.All(_wallet.References, reference => Assert.Equal(result.BetId, reference));
    }

    [Fact]
    public async Task WinningBet_AnnouncesBetPlacedThenBetSettled()
    {
        _game.WinAmount = 30m;

        var result = await CreateService().PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        Assert.Equal(2, _events.Events.Count);
        var placed = Assert.IsType<BetPlaced>(_events.Events[0]);
        var settled = Assert.IsType<BetSettled>(_events.Events[1]);

        Assert.Equal(result.BetId, placed.BetId);
        Assert.Equal(WalletId, placed.WalletId);
        Assert.Equal(WalletId, settled.WalletId);
        Assert.Equal(result.BetId, settled.BetId);
        Assert.Equal(5m, placed.Stake);
        Assert.Equal(5m, settled.Stake);
        Assert.Equal(30m, settled.WinAmount);
    }

    [Fact]
    public void AnOutboxRetryInterval_ThatIsNotLongerThanZero_IsRefused()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Betting:OutboxRetryInterval"] = "00:00:00" })
            .Build();

        var services = new ServiceCollection();
        services.AddBetting(configuration);
        using var serviceProvider = services.BuildServiceProvider();

        var ex = Assert.Throws<OptionsValidationException>(() => serviceProvider.GetRequiredService<IOptions<BettingOptions>>().Value);

        Assert.Equal(["Betting: OutboxRetryInterval must be longer than zero."], ex.Failures);
    }

    [Fact]
    public async Task AddBetting_WorksWithWhateverWalletAndGameAreRegistered()
    {
        _game.WinAmount = 12m;

        var services = new ServiceCollection();
        services.AddBetting(new ConfigurationBuilder().Build());
        services.AddSingleton<IWalletTransactions>(_wallet);
        services.AddSingleton<IGame>(_game);

        using var serviceProvider = services.BuildServiceProvider();
        var result = await serviceProvider.GetRequiredService<IBettingService>().PlaceBetAsync(WalletId, 5m, Guid.NewGuid());

        Assert.Equal(12m, result.WinAmount);
    }
}
