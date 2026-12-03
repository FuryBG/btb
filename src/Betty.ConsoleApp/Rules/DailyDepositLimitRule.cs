using System.Globalization;
using Betty.Wallet.Ledger;
using Betty.Wallet.Rules;
using Microsoft.Extensions.Options;

namespace Betty.ConsoleApp.Rules;

// A wallet rule: the wallet asks it while the wallet is locked, so two deposits at the same moment cannot both pass it.
internal sealed class DailyDepositLimitRule : IWalletRule
{
    public const string RuleName = "DailyDepositLimit";

    private readonly decimal _maxDeposit;
    private readonly ILedger _ledger;

    public DailyDepositLimitRule(IOptions<DailyDepositLimitOptions> options, ILedger ledger)
    {
        _maxDeposit = options.Value.MaxDeposit;
        _ledger = ledger;
    }

    public async Task<WalletRuleViolation?> CheckAsync(WalletRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Operation != WalletOperation.Deposit)
        {
            return null;
        }

        var depositedToday = await GetDepositsOfTheDayAsync(request.WalletId, request.Timestamp, cancellationToken);

        if (depositedToday + request.Amount <= _maxDeposit)
        {
            return null;
        }

        var left = Math.Max(_maxDeposit - depositedToday, 0m);

        return new WalletRuleViolation(RuleName, $"Daily deposit limit reached: {Format(left)} of {Format(_maxDeposit)} left for today.");
    }

    // The deposits since midnight (UTC), read from the wallet's ledger, so the rule keeps no records of its own.
    private async Task<decimal> GetDepositsOfTheDayAsync(Guid walletId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var startOfDay = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero);
        var deposited = 0m;

        foreach (var entry in await _ledger.GetEntriesAsync(walletId, cancellationToken))
        {
            if (entry.Timestamp >= startOfDay && entry.Reason == LedgerReasons.Deposit)
            {
                deposited += entry.Amount;
            }
        }

        return deposited;
    }

    private static string Format(decimal amount)
    {
        return amount.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
