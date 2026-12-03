using Betty.Wallet.Events;
using Betty.Wallet.Internal;
using Betty.Wallet.Ledger;
using Betty.Wallet.Tests.Helpers;

namespace Betty.Wallet.Tests;

//the outbox: an event is owed from the moment its ledger entry is written, and stays owed until everyone was told
public class OutboxTests
{
    //a sink that can be switched between broken and working, and remembers which entries it was told about
    private sealed class FlakySink : IWalletEventSink
    {
        public bool IsBroken { get; set; }

        public List<Guid> EntryIds { get; } = new();

        public Task PublishAsync(FundsCredited @event, CancellationToken cancellationToken = default)
        {
            return Remember(@event.Entry);
        }

        public Task PublishAsync(FundsDebited @event, CancellationToken cancellationToken = default)
        {
            return Remember(@event.Entry);
        }

        private Task Remember(LedgerEntry entry)
        {
            if (IsBroken)
            {
                throw new InvalidOperationException("This sink is down.");
            }

            EntryIds.Add(entry.Id);

            return Task.CompletedTask;
        }
    }

    //counts what it was told, and does not finish until the test lets it
    private sealed class SlowSink : IWalletEventSink
    {
        private readonly TaskCompletionSource _mayFinish = new();
        private int _told;

        public int Told
        {
            get { return _told; }
        }

        public void LetItFinish()
        {
            _mayFinish.SetResult();
        }

        public Task PublishAsync(FundsCredited @event, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _told);

            return _mayFinish.Task;
        }

        public Task PublishAsync(FundsDebited @event, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _told);

            return _mayFinish.Task;
        }
    }

    private static async Task<int> CountPendingAsync(WalletFixture fixture)
    {
        var pending = await fixture.Store.GetUnannouncedAsync();

        return pending.Count;
    }

    [Fact]
    public async Task WhenEverySinkIsTold_NothingIsLeftInTheOutbox()
    {
        var fixture = new WalletFixture();

        await fixture.Wallet.DepositAsync(10m);
        await fixture.Wallet.WithdrawAsync(4m);

        Assert.Equal(2, fixture.Events.Events.Count);
        Assert.Equal(0, await CountPendingAsync(fixture));
    }

    [Fact]
    public async Task WhenASinkFails_TheEventStaysOwed_AndIsDeliveredOnTheNextTry()
    {
        var fixture = new WalletFixture();
        var sink = new FlakySink { IsBroken = true };
        var outbox = WalletFixture.CreateOutbox(fixture.Store, sink);
        var wallet = new TestWallet(fixture.CreateService(fixture.Store, sink), Guid.NewGuid());

        //the deposit succeeds although nobody could be told
        var result = await wallet.DepositAsync(10m);

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, await wallet.GetBalanceAsync());
        Assert.Empty(sink.EntryIds);
        Assert.Equal(1, await CountPendingAsync(fixture));

        //still down: the retry changes nothing, the event stays owed
        Assert.Equal(0, await outbox.AnnouncePendingAsync());
        Assert.Equal(1, await CountPendingAsync(fixture));

        //the sink is back: the retry delivers the event
        sink.IsBroken = false;

        Assert.Equal(1, await outbox.AnnouncePendingAsync());
        Assert.Single(sink.EntryIds);
        Assert.Equal(0, await CountPendingAsync(fixture));

        //and it is not delivered again after that
        Assert.Equal(0, await outbox.AnnouncePendingAsync());
        Assert.Single(sink.EntryIds);
    }

    [Fact]
    public async Task ASinkThatWasAlreadyTold_IsToldAgainWhenAnotherSinkMadeTheEventStayOwed()
    {
        //"at least once": the healthy sink gets the event twice, with the same entry id, so it can recognise it
        var fixture = new WalletFixture();
        var healthy = new FlakySink();
        var flaky = new FlakySink { IsBroken = true };
        var outbox = WalletFixture.CreateOutbox(fixture.Store, healthy, flaky);
        var wallet = new TestWallet(fixture.CreateService(fixture.Store, healthy, flaky), Guid.NewGuid());

        await wallet.DepositAsync(10m);
        flaky.IsBroken = false;
        await outbox.AnnouncePendingAsync();

        Assert.Equal(2, healthy.EntryIds.Count);
        Assert.Single(healthy.EntryIds.Distinct());
        Assert.Single(flaky.EntryIds);
    }

    [Fact]
    public async Task WhenTheRetryComesWhileTheWalletIsStillAnnouncing_TheSinkIsToldOnce()
    {
        var fixture = new WalletFixture();
        var sink = new SlowSink();
        var outbox = WalletFixture.CreateOutbox(fixture.Store, sink);
        var wallet = new TestWallet(new WalletService(WalletFixture.Limits, fixture.Store, outbox, rules: [], new FixedTimeProvider(WalletFixture.Now)), Guid.NewGuid());

        //the entry is written and the wallet is busy telling the sink
        var deposit = wallet.DepositAsync(10m);

        //the retry finds the same entry in the outbox and leaves it to the wallet
        Assert.Equal(0, await outbox.AnnouncePendingAsync());

        sink.LetItFinish();
        await deposit;

        Assert.Equal(1, sink.Told);
        Assert.Equal(0, await CountPendingAsync(fixture));
    }
}
