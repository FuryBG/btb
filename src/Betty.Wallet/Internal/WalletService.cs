using System.Collections.Concurrent;
using Betty.Wallet.Configuration;
using Betty.Wallet.Ledger;
using Betty.Wallet.Rules;
using Microsoft.Extensions.Options;

namespace Betty.Wallet.Internal;

internal sealed class WalletService : IWalletService, IWalletTransactions
{
    private readonly WalletOptions _limits;
    private readonly ILedgerStore _ledgerStore;
    private readonly WalletOutbox _outbox;
    private readonly IReadOnlyList<IWalletRule> _rules;
    private readonly TimeProvider _timeProvider;

    // One lock per wallet, so players do not wait for each other; a SemaphoreSlim, because it is held across an await.
    // It lives in this one process. With a database a row lock (SELECT ... FOR UPDATE) takes its place.
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _walletLocks = new();

    public WalletService(
        IOptions<WalletOptions> options,
        ILedgerStore ledgerStore,
        WalletOutbox outbox,
        IEnumerable<IWalletRule> rules,
        TimeProvider timeProvider)
    {
        _limits = options.Value;
        _ledgerStore = ledgerStore;
        _outbox = outbox;
        _rules = rules.ToList();
        _timeProvider = timeProvider;
    }

    public async Task<decimal> GetBalanceAsync(Guid walletId, CancellationToken cancellationToken = default)
    {
        var lastEntry = await _ledgerStore.GetLastAsync(walletId, cancellationToken);

        return lastEntry?.BalanceAfter ?? 0m;
    }

    public Task<WalletResult> DepositAsync(Guid walletId, decimal amount, Guid requestId, CancellationToken cancellationToken = default)
    {
        var movement = new Movement(walletId, EntryDirection.Credit, amount, LedgerReasons.Deposit, requestId, Reference: null, AmountLimitApplies: true, BalanceLimitApplies: true, RulesApply: true);

        return MoveAsync(movement, cancellationToken);
    }

    public Task<WalletResult> WithdrawAsync(Guid walletId, decimal amount, Guid requestId, CancellationToken cancellationToken = default)
    {
        var movement = new Movement(walletId, EntryDirection.Debit, amount, LedgerReasons.Withdrawal, requestId, Reference: null, AmountLimitApplies: true, BalanceLimitApplies: false, RulesApply: true);

        return MoveAsync(movement, cancellationToken);
    }

    public Task<WalletResult> CreditAsync(Guid walletId, decimal amount, string reason, Guid reference, Guid requestId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        // money owed to the player (a win, a refund) is never refused by a limit
        var movement = new Movement(walletId, EntryDirection.Credit, amount, reason, requestId, reference, AmountLimitApplies: false, BalanceLimitApplies: false, RulesApply: false);

        return MoveAsync(movement, cancellationToken);
    }

    public Task<WalletResult> DebitAsync(Guid walletId, decimal amount, string reason, Guid reference, Guid requestId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        var movement = new Movement(walletId, EntryDirection.Debit, amount, reason, requestId, reference, AmountLimitApplies: true, BalanceLimitApplies: false, RulesApply: false);

        return MoveAsync(movement, cancellationToken);
    }

    private sealed record Movement(
        Guid WalletId,
        EntryDirection Direction,
        decimal Amount,
        string Reason,
        Guid RequestId,
        Guid? Reference,
        bool AmountLimitApplies,
        bool BalanceLimitApplies,
        bool RulesApply);

    // One movement at a time per wallet: lock, read the balance, decide, write, release.
    private async Task<WalletResult> MoveAsync(Movement movement, CancellationToken cancellationToken)
    {
        var amountError = CheckAmount(movement);
        if (amountError is not null)
        {
            return WalletResult.Failure(amountError.Value);
        }

        var walletLock = _walletLocks.GetOrAdd(movement.WalletId, _ => new SemaphoreSlim(1, 1));

        LedgerEntry entry;

        // a call can be cancelled while it waits, because nothing is written yet
        await walletLock.WaitAsync(cancellationToken);
        try
        {
            var lastEntry = await _ledgerStore.GetLastAsync(movement.WalletId, cancellationToken);
            var balance = lastEntry?.BalanceAfter ?? 0m;

            // a repeat of an earlier request moves no money
            var earlierEntry = await _ledgerStore.FindByRequestAsync(movement.WalletId, movement.RequestId, cancellationToken);

            if (earlierEntry is not null)
            {
                return AnswerRepeat(earlierEntry, movement);
            }

            var now = _timeProvider.GetUtcNow();

            // asked while the wallet is locked, so two calls at once cannot both pass a rule that reads the ledger
            if (movement.RulesApply)
            {
                var violation = await FindViolationAsync(movement, now, cancellationToken);
                if (violation is not null)
                {
                    return WalletResult.RejectedByRule(violation);
                }
            }

            var balanceError = CheckBalance(balance, movement);
            if (balanceError is not null)
            {
                return WalletResult.Failure(balanceError.Value);
            }

            var balanceAfter = balance - movement.Amount;
            if (movement.Direction == EntryDirection.Credit)
            {
                balanceAfter = balance + movement.Amount;
            }

            var sequence = (lastEntry?.Sequence ?? 0) + 1;
            var id = Guid.CreateVersion7(now);

            entry = new LedgerEntry(id, movement.WalletId, sequence, now, movement.Direction, movement.Amount, balanceAfter, movement.Reason, movement.RequestId, movement.Reference);

            await _ledgerStore.AppendAsync(entry, cancellationToken);
        }
        finally
        {
            walletLock.Release();
        }

        // the money has moved; announced after the lock is released, so a slow sink does not hold the wallet
        await _outbox.AnnounceAsync(entry);

        return WalletResult.Success();
    }

    // Rules are asked in the order they were added; the first refusal decides.
    private async Task<WalletRuleViolation?> FindViolationAsync(Movement movement, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var operation = WalletOperation.Deposit;
        if (movement.Direction == EntryDirection.Debit)
        {
            operation = WalletOperation.Withdrawal;
        }

        var request = new WalletRequest(movement.WalletId, operation, movement.Amount, now);

        foreach (var rule in _rules)
        {
            var violation = await rule.CheckAsync(request, cancellationToken);
            if (violation is not null)
            {
                return violation;
            }
        }

        return null;
    }

    // A repeat asks for exactly what the earlier request asked for. Anything else is a different request behind a used request id.
    private static WalletResult AnswerRepeat(LedgerEntry earlierEntry, Movement movement)
    {
        var isTheSameRequest =
            earlierEntry.Direction == movement.Direction &&
            earlierEntry.Amount == movement.Amount &&
            earlierEntry.Reason == movement.Reason &&
            earlierEntry.Reference == movement.Reference;

        if (isTheSameRequest)
        {
            return WalletResult.Repeat();
        }

        return WalletResult.Failure(WalletError.RequestConflict);
    }

    private WalletError? CheckAmount(Movement movement)
    {
        if (movement.Amount <= 0)
        {
            return WalletError.NonPositiveAmount;
        }

        if (decimal.Round(movement.Amount, _limits.DecimalPlaces) != movement.Amount)
        {
            return WalletError.TooManyDecimalPlaces;
        }

        var maxAmount = _limits.MaxAmount;
        if (!movement.AmountLimitApplies)
        {
            // only the technical ceiling is left, which keeps the balance away from overflow
            maxAmount = WalletOptionsValidator.Ceiling;
        }

        if (movement.Amount > maxAmount)
        {
            return WalletError.AmountTooLarge;
        }

        return null;
    }

    private WalletError? CheckBalance(decimal balance, Movement movement)
    {
        if (movement.Direction == EntryDirection.Debit && movement.Amount > balance)
        {
            return WalletError.InsufficientFunds;
        }

        if (movement.BalanceLimitApplies && balance + movement.Amount > _limits.MaxBalance)
        {
            return WalletError.BalanceLimitExceeded;
        }

        return null;
    }
}
