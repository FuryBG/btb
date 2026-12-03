using Betty.Wallet.Internal;
using Betty.Wallet.Ledger;
using Betty.Wallet.Rules;
using Betty.Wallet.Tests.Helpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Betty.Wallet.Tests;

//A casino plugs its own rules for deposits and withdrawals into the wallet, the way it plugs bet rules into betting.
public class WalletRulesTests
{
    //refuses whatever it is asked, and remembers what it was asked
    private sealed class RefusingRule : IWalletRule
    {
        public List<WalletRequest> Requests { get; } = new();

        public Task<WalletRuleViolation?> CheckAsync(WalletRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);

            return Task.FromResult<WalletRuleViolation?>(new WalletRuleViolation("Closed", "The cashier is closed."));
        }
    }

    //a rule that looks something up: a player may deposit at most $100 in total
    private sealed class DepositLimitRule : IWalletRule
    {
        private readonly ILedger _ledger;

        public DepositLimitRule(ILedger ledger)
        {
            _ledger = ledger;
        }

        public async Task<WalletRuleViolation?> CheckAsync(WalletRequest request, CancellationToken cancellationToken = default)
        {
            if (request.Operation != WalletOperation.Deposit)
            {
                return null;
            }

            var entries = await _ledger.GetEntriesAsync(request.WalletId, cancellationToken);
            var deposited = entries.Where(entry => entry.Reason == LedgerReasons.Deposit).Sum(entry => entry.Amount);

            if (deposited + request.Amount <= 100m)
            {
                return null;
            }

            return new WalletRuleViolation("DepositLimit", "Deposit limit reached.");
        }
    }

    private readonly WalletFixture _fixture = new();

    private TestWallet CreateWallet(params IWalletRule[] rules)
    {
        var outbox = WalletFixture.CreateOutbox(_fixture.Store, _fixture.Events);
        var service = new WalletService(WalletFixture.Limits, _fixture.Store, outbox, rules, new FixedTimeProvider(WalletFixture.Now));

        return new TestWallet(service, _fixture.Wallet.Id);
    }

    [Fact]
    public async Task ARuleThatRefuses_StopsTheMovement_AndNothingIsWritten()
    {
        var rule = new RefusingRule();
        var wallet = CreateWallet(rule);

        var result = await wallet.DepositAsync(10m);

        Assert.Equal(WalletError.RuleViolation, result.Error);
        Assert.Equal("Closed", result.Violation!.Rule);
        Assert.Equal("The cashier is closed.", result.Violation.Message);
        Assert.Empty(_fixture.Entries);
        Assert.Empty(_fixture.Events.Events);

        //the rule was told who moves money, what kind of movement it is, how much and when
        var request = Assert.Single(rule.Requests);
        Assert.Equal(new WalletRequest(wallet.Id, WalletOperation.Deposit, 10m, WalletFixture.Now), request);
    }

    [Fact]
    public async Task MoneyOwedToThePlayer_IsNeverStoppedByARule()
    {
        //a win is a credit and a stake is a debit: the wallet rules are not asked for either
        var rule = new RefusingRule();
        var wallet = CreateWallet(rule);
        var betId = Guid.NewGuid();

        var win = await wallet.CreditAsync(30m, "Win", betId);
        var stake = await wallet.DebitAsync(5m, "Bet", betId);

        Assert.True(win.IsSuccess);
        Assert.True(stake.IsSuccess);
        Assert.Empty(rule.Requests);
        Assert.Equal(25m, await wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task ARuleThatReadsTheLedger_CannotBePassedByTwoCallsAtTheSameMoment()
    {
        //40 deposits of $10 at once, and the casino allows $100 in total: exactly ten may go through.
        //The rule is asked while the wallet is locked, so no two calls can both see "there is still room".
        var wallet = CreateWallet(new DepositLimitRule(_fixture.Store));

        var deposits = Enumerable.Range(0, 40).Select(_ => Task.Run(() => wallet.DepositAsync(10m)));
        var results = await Task.WhenAll(deposits);

        Assert.Equal(10, results.Count(result => result.IsSuccess));
        Assert.Equal(30, results.Count(result => result.Error == WalletError.RuleViolation));
        Assert.Equal(100m, await wallet.GetBalanceAsync());
    }

    [Fact]
    public async Task ACasino_AddsItsOwnRuleWithOneLine()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Wallet:MaxAmount"] = "1000",
                ["Wallet:MaxBalance"] = "1000"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddWallet(configuration);
        services.AddWalletRule<DepositLimitRule>();

        await using var serviceProvider = services.BuildServiceProvider();
        var wallets = serviceProvider.GetRequiredService<IWalletService>();
        var walletId = Guid.NewGuid();

        var first = await wallets.DepositAsync(walletId, 100m, Guid.NewGuid());
        var second = await wallets.DepositAsync(walletId, 1m, Guid.NewGuid());

        Assert.True(first.IsSuccess);
        Assert.Equal("DepositLimit", second.Violation!.Rule);
    }
}
