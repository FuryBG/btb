using Betty.Betting;
using Betty.ConsoleApp.Rules;
using Betty.Wallet;
using Betty.Wallet.Ledger;
using Betty.Wallet.Rules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Betty.ConsoleApp.Tests;

public class DailyDepositLimitTests
{
    private static readonly Guid WalletId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 12, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Yesterday = Now.AddDays(-1);

    //a ledger with prepared entries, so the rule can be tested without a wallet
    private sealed class FakeLedger : ILedger
    {
        private readonly List<LedgerEntry> _entries = new();

        public void Add(string reason, decimal amount, DateTimeOffset? at = null, Guid? walletId = null)
        {
            _entries.Add(new LedgerEntry(Guid.NewGuid(), walletId ?? WalletId, _entries.Count + 1, at ?? Now, EntryDirection.Credit, amount, 0m, reason, Guid.NewGuid(), null));
        }

        public Task<IReadOnlyList<LedgerEntry>> GetEntriesAsync(Guid walletId, CancellationToken cancellationToken = default)
        {
            IReadOnlyList<LedgerEntry> entries = _entries.Where(entry => entry.WalletId == walletId).ToList();

            return Task.FromResult(entries);
        }
    }

    private readonly FakeLedger _ledger = new();

    private Task<WalletRuleViolation?> CheckAsync(decimal amount, WalletOperation operation = WalletOperation.Deposit)
    {
        var rule = new DailyDepositLimitRule(Options.Create(new DailyDepositLimitOptions { MaxDeposit = 100m }), _ledger);

        return rule.CheckAsync(new WalletRequest(WalletId, operation, amount, Now));
    }

    [Fact]
    public async Task ADepositThatTakesTheDayExactlyToTheLimit_IsAllowed()
    {
        _ledger.Add(LedgerReasons.Deposit, 90m);

        Assert.Null(await CheckAsync(amount: 10m));
    }

    [Fact]
    public async Task ADepositThatTakesTheDayOverTheLimit_IsRefused()
    {
        _ledger.Add(LedgerReasons.Deposit, 95m);

        var violation = await CheckAsync(amount: 10m);

        Assert.Equal(new WalletRuleViolation("DailyDepositLimit", "Daily deposit limit reached: 5.00 of 100.00 left for today."), violation);
    }

    [Fact]
    public async Task OnlyTheDepositsOfThisPlayerToday_Count()
    {
        //yesterday's deposit, another player's deposit and a win are not deposits of this player today
        _ledger.Add(LedgerReasons.Deposit, 95m, at: Yesterday);
        _ledger.Add(LedgerReasons.Deposit, 95m, walletId: Guid.NewGuid());
        _ledger.Add(BetReasons.Win, 95m);

        Assert.Null(await CheckAsync(amount: 100m));
    }

    [Fact]
    public async Task AWithdrawal_IsNeverStoppedByTheDepositLimit()
    {
        _ledger.Add(LedgerReasons.Deposit, 100m);

        Assert.Null(await CheckAsync(amount: 500m, WalletOperation.Withdrawal));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData(null)]
    public void AnInvalidOrMissingLimit_IsRefusedAtStartup(string? maxDeposit)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Wallet:DailyDepositLimit:MaxDeposit"] = maxDeposit })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<ILedger>(_ledger);
        services.AddDailyDepositLimit(configuration);
        using var serviceProvider = services.BuildServiceProvider();

        var ex = Assert.Throws<OptionsValidationException>(() => serviceProvider.GetServices<IWalletRule>());

        Assert.Equal(["DailyDepositLimit: MaxDeposit must be positive."], ex.Failures);
    }
}
