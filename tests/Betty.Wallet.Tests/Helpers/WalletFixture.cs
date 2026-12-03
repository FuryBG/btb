using Betty.Wallet.Configuration;
using Betty.Wallet.Events;
using Betty.Wallet.Internal;
using Betty.Wallet.Ledger;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Betty.Wallet.Tests.Helpers;

//a wallet service together with the things around it, so tests can look at all of them
internal sealed class WalletFixture
{
    public static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 30, 0, TimeSpan.Zero);

    //the biggest amount and the biggest balance of the wallets made here
    public const decimal Limit = 1_000_000_000_000m;

    public static IOptions<WalletOptions> Limits
    {
        get { return Options.Create(new WalletOptions { MaxAmount = Limit, MaxBalance = Limit }); }
    }

    public WalletFixture()
    {
        Service = CreateService(Store);
        Wallet = new TestWallet(Service, Guid.NewGuid());
    }

    public InMemoryLedgerStore Store { get; } = new();

    public RecordingWalletEvents Events { get; } = new();

    public WalletService Service { get; }

    //the wallet most tests work with
    public TestWallet Wallet { get; }

    //the ledger of that wallet
    public IReadOnlyList<LedgerEntry> Entries
    {
        get { return EntriesOf(Wallet.Id); }
    }

    public LedgerEntry? LastEntry
    {
        get { return Entries.LastOrDefault(); }
    }

    //The ledger of any wallet. The in-memory store answers at once, so its task is already finished
    //and reading the result here does not block. It keeps the assertions in the tests short.
    public IReadOnlyList<LedgerEntry> EntriesOf(Guid walletId)
    {
        return Store.GetEntriesAsync(walletId).GetAwaiter().GetResult();
    }

    //another player's wallet, served by the same service
    public TestWallet AnotherWallet()
    {
        return new TestWallet(Service, Guid.NewGuid());
    }

    //a new service over the same ledger is what a restart of the app looks like
    public TestWallet OpenWalletAfterRestart()
    {
        return new TestWallet(CreateService(Store), Wallet.Id);
    }

    public WalletService CreateService(ILedgerStore store)
    {
        return CreateService(store, Events);
    }

    public WalletService CreateService(ILedgerStore store, params IWalletEventSink[] sinks)
    {
        return new WalletService(Limits, store, CreateOutbox(store, sinks), rules: [], new FixedTimeProvider(Now));
    }

    public static WalletOutbox CreateOutbox(ILedgerStore store, params IWalletEventSink[] sinks)
    {
        return new WalletOutbox(store, sinks, NullLogger<WalletOutbox>.Instance);
    }
}
