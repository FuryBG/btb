using Betty.Wallet.Internal;
using Betty.Wallet.Ledger;
using Betty.Wallet.Tests.Helpers;

namespace Betty.Wallet.Tests;

//The wallet service moves money for one wallet at a time: a second call for the same wallet waits.
//Behind it the store still takes only the entry that comes next.
public class WalletLockTests
{
    //a store where the test can stop a call in the middle
    private sealed class StoreUnderTest : ILedgerStore
    {
        private readonly InMemoryLedgerStore _inner;
        private TaskCompletionSource? _pause;
        private TaskCompletionSource? _resume;

        public StoreUnderTest(InMemoryLedgerStore inner)
        {
            _inner = inner;
        }

        //how many times the newest entry was read since the pause was set
        public int Reads { get; private set; }

        //the next read of the newest entry waits until Resume() is called
        public void PauseNextRead()
        {
            Reads = 0;
            _pause = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public void Resume()
        {
            _resume!.SetResult();
        }

        public async Task<LedgerEntry?> GetLastAsync(Guid walletId, CancellationToken cancellationToken = default)
        {
            Reads++;

            if (_pause is not null)
            {
                _resume = _pause;
                _pause = null;
                await _resume.Task;
            }

            return await _inner.GetLastAsync(walletId, cancellationToken);
        }

        public Task AppendAsync(LedgerEntry entry, CancellationToken cancellationToken = default)
        {
            return _inner.AppendAsync(entry, cancellationToken);
        }

        public Task<IReadOnlyList<LedgerEntry>> GetEntriesAsync(Guid walletId, CancellationToken cancellationToken = default)
        {
            return _inner.GetEntriesAsync(walletId, cancellationToken);
        }

        public Task<LedgerEntry?> FindByRequestAsync(Guid walletId, Guid requestId, CancellationToken cancellationToken = default)
        {
            return _inner.FindByRequestAsync(walletId, requestId, cancellationToken);
        }

        public Task<IReadOnlyList<LedgerEntry>> GetUnannouncedAsync(CancellationToken cancellationToken = default)
        {
            return _inner.GetUnannouncedAsync(cancellationToken);
        }

        public Task MarkAnnouncedAsync(LedgerEntry entry, CancellationToken cancellationToken = default)
        {
            return _inner.MarkAnnouncedAsync(entry, cancellationToken);
        }
    }

    private readonly WalletFixture _fixture = new();
    private readonly StoreUnderTest _store;
    private readonly WalletService _service;
    private readonly TestWallet _wallet;

    public WalletLockTests()
    {
        _store = new StoreUnderTest(_fixture.Store);
        _service = _fixture.CreateService(_store);
        _wallet = new TestWallet(_service, _fixture.Wallet.Id);
    }

    private static LedgerEntry Entry(Guid walletId, long sequence)
    {
        return new LedgerEntry(Guid.NewGuid(), walletId, sequence, WalletFixture.Now, EntryDirection.Credit, 10m, 10m * sequence, LedgerReasons.Deposit, Guid.NewGuid(), null);
    }

    [Fact]
    public async Task ASecondCallForTheSameWallet_WaitsUntilTheFirstIsDone()
    {
        //both want to take $10 from a wallet that holds $10
        await _wallet.DepositAsync(10m);
        _store.PauseNextRead();

        //the first call holds the wallet's lock and is stopped while it reads the balance
        var first = _wallet.WithdrawAsync(10m);
        var second = _wallet.WithdrawAsync(10m);

        //the second has not even read the balance: it waits for the lock
        Assert.Equal(1, _store.Reads);
        Assert.False(second.IsCompleted);

        _store.Resume();

        Assert.True((await first).IsSuccess);
        //the second read the balance only after the first was done, so it saw $0
        Assert.Equal(WalletError.InsufficientFunds, (await second).Error);
        Assert.Equal(0m, await _wallet.GetBalanceAsync());
        Assert.Equal(2, _fixture.Entries.Count);
    }

    [Fact]
    public async Task ACallForAnotherWallet_DoesNotWait()
    {
        var otherWallet = new TestWallet(_service, Guid.NewGuid());
        await _wallet.DepositAsync(10m);
        _store.PauseNextRead();

        //the first wallet is locked and stopped in the middle of a withdrawal
        var withdrawal = _wallet.WithdrawAsync(10m);

        //another player is served meanwhile
        var deposit = await otherWallet.DepositAsync(5m);

        Assert.True(deposit.IsSuccess);
        Assert.False(withdrawal.IsCompleted);

        _store.Resume();
        Assert.True((await withdrawal).IsSuccess);
    }

    [Fact]
    public async Task TheStore_TakesOnlyTheNextEntryOfAWallet()
    {
        var store = new InMemoryLedgerStore();
        var walletId = Guid.NewGuid();

        await store.AppendAsync(Entry(walletId, 1));
        //a second writer that also read "the wallet is empty"
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AppendAsync(Entry(walletId, 1)));
        //and one that skips ahead
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.AppendAsync(Entry(walletId, 3)));
        await store.AppendAsync(Entry(walletId, 2));

        var entries = await store.GetEntriesAsync(walletId);
        Assert.Equal([1L, 2L], entries.Select(entry => entry.Sequence));
    }
}
