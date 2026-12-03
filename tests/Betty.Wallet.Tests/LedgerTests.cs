using Betty.Wallet.Events;
using Betty.Wallet.Internal;
using Betty.Wallet.Ledger;
using Betty.Wallet.Tests.Helpers;

namespace Betty.Wallet.Tests;

public class LedgerTests
{

    [Fact]
    public async Task EveryEntry_KeepsTheCallersReasonRequestIdAndReference()
    {
        var fixture = new WalletFixture();
        var depositId = Guid.NewGuid();
        var betId = Guid.NewGuid();
        await fixture.Wallet.DepositAsync(10m, depositId);

        var stakeId = Guid.NewGuid();
        var winId = Guid.NewGuid();

        await fixture.Wallet.DebitAsync(5m, "Bet", betId, stakeId);
        await fixture.Wallet.CreditAsync(7.50m, "Win", betId, winId);

        var entries = fixture.Entries
            .Select(entry => (entry.Direction, entry.Reason, entry.Amount, entry.BalanceAfter, entry.RequestId, entry.Reference));

        //a deposit belongs to nothing, so it has no reference; the stake and the win belong to the bet
        Assert.Equal(
            [
                (EntryDirection.Credit, "Deposit", 10m, 10m, depositId, (Guid?)null),
                (EntryDirection.Debit, "Bet", 5m, 5m, stakeId, betId),
                (EntryDirection.Credit, "Win", 7.50m, 12.50m, winId, betId)
            ],
            entries);
    }

    [Fact]
    public async Task FailedOperations_WriteNothingAndAnnounceNothing()
    {
        var fixture = new WalletFixture();

        await fixture.Wallet.DepositAsync(0m);
        await fixture.Wallet.DepositAsync(1.005m);
        await fixture.Wallet.WithdrawAsync(10m);

        Assert.Empty(fixture.Entries);
        Assert.Empty(fixture.Events.Events);
    }

    [Fact]
    public async Task WhenTheStoreFails_TheBalanceDoesNotChange_AndNothingIsAnnounced()
    {
        //writing the ledger entry is the whole movement, so a failing store leaves nothing half done
        var fixture = new WalletFixture();
        var wallet = new TestWallet(fixture.CreateService(new BrokenLedgerStore()), Guid.NewGuid());

        await Assert.ThrowsAsync<InvalidOperationException>(() => wallet.DepositAsync(10m));

        Assert.Equal(0m, await wallet.GetBalanceAsync());
        Assert.Empty(fixture.Events.Events);
    }

    [Fact]
    public async Task Wallet_AnnouncesEveryMovementWithItsLedgerEntry()
    {
        var fixture = new WalletFixture();

        await fixture.Wallet.DepositAsync(10m);
        await fixture.Wallet.WithdrawAsync(4m);

        var entries = fixture.Entries;
        Assert.Equal(
            [new FundsCredited(entries[0]), new FundsDebited(entries[1])],
            fixture.Events.Events);
    }

    [Fact]
    public async Task Store_HandsOutACopy()
    {
        var fixture = new WalletFixture();
        await fixture.Wallet.DepositAsync(10m);

        var firstRead = fixture.Entries;
        await fixture.Wallet.DepositAsync(5m);

        Assert.Single(firstRead);
        Assert.Equal(2, fixture.Entries.Count);
    }

    private sealed class BrokenLedgerStore : ILedgerStore
    {
        public Task AppendAsync(LedgerEntry entry, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("The store is down.");
        }

        public Task<IReadOnlyList<LedgerEntry>> GetEntriesAsync(Guid walletId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<LedgerEntry> nothing = [];

            return Task.FromResult(nothing);
        }

        public Task<LedgerEntry?> GetLastAsync(Guid walletId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<LedgerEntry?>(null);
        }

        public Task<LedgerEntry?> FindByRequestAsync(Guid walletId, Guid requestId, CancellationToken cancellationToken = default)
        {
            return Task.FromResult<LedgerEntry?>(null);
        }

        public Task<IReadOnlyList<LedgerEntry>> GetUnannouncedAsync(CancellationToken cancellationToken = default)
        {
            IReadOnlyList<LedgerEntry> nothing = [];

            return Task.FromResult(nothing);
        }

        public Task MarkAnnouncedAsync(LedgerEntry entry, CancellationToken cancellationToken = default)
        {
            return Task.CompletedTask;
        }
    }
}
