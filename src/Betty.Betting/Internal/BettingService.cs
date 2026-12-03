using Betty.Betting.Events;
using Betty.Betting.Rules;
using Betty.Game;
using Betty.Wallet;

namespace Betty.Betting.Internal;

internal sealed class BettingService : IBettingService
{
    private readonly IWalletTransactions _wallets;
    private readonly IGame _game;
    private readonly IBetStore _bets;
    private readonly BettingOutbox _outbox;
    private readonly IReadOnlyList<IBetRule> _rules;
    private readonly TimeProvider _timeProvider;

    public BettingService(
        IWalletTransactions wallets,
        IGame game,
        IBetStore bets,
        BettingOutbox outbox,
        IEnumerable<IBetRule> rules,
        TimeProvider timeProvider)
    {
        _wallets = wallets;
        _game = game;
        _bets = bets;
        _outbox = outbox;
        _rules = rules.ToList();
        _timeProvider = timeProvider;
    }

    public async Task<BetResult> PlaceBetAsync(Guid walletId, decimal stake, Guid requestId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // a request that was seen before is answered from the stored bet, and nothing is done a second time
        var earlierBet = await _bets.FindByRequestAsync(requestId, cancellationToken);
        if (earlierBet is not null)
        {
            return AnswerRepeat(earlierBet, walletId, stake);
        }

        // everything that can say no is asked before any money moves
        var rejection = _game.CheckStake(stake);
        if (rejection is not null)
        {
            return BetResult.Rejected(ToBetError(rejection.Value));
        }

        var request = new BetRequest(walletId, stake, _timeProvider.GetUtcNow());
        var violation = await FindViolationAsync(request, cancellationToken);
        if (violation is not null)
        {
            return BetResult.RejectedByRule(violation);
        }

        // The bet gets an id of its own, which is the reference of every ledger entry of this bet.
        // The caller's request id is not trusted with that: it is only kept to recognise a repeat.
        var now = _timeProvider.GetUtcNow();
        var betId = Guid.CreateVersion7(now);

        // the bet is stored before the stake is taken, so a stake can never be in the ledger without its bet
        var bet = new Bet(betId, requestId, Guid.CreateVersion7(now), Guid.CreateVersion7(now), walletId, stake, WinAmount: 0m, BetStatus.Open, now, FinishedAt: null);

        var isNew = await _bets.TryAddAsync(bet, cancellationToken);
        if (!isNew)
        {
            // the same request came twice at the same moment, and the other call is placing this bet right now
            return BetResult.Rejected(BetError.AlreadyPlaced);
        }

        // The bet is stored: from here it runs to the end, so the caller's cancellation is not passed on.
        var stakeTaken = await _wallets.DebitAsync(walletId, stake, BetReasons.Bet, betId, bet.StakeRequestId, CancellationToken.None);
        if (stakeTaken.Error is { } walletError)
        {
            // no money moved, so there is no bet
            await _bets.RemoveAsync(betId, CancellationToken.None);

            return BetResult.Rejected(ToBetError(walletError));
        }

        // recorded as owed first, then announced: if a sink fails, the outbox retry sends it later
        var placedAt = _timeProvider.GetUtcNow();
        var betPlaced = new BetPlaced(Guid.CreateVersion7(placedAt), betId, walletId, placedAt, stake);
        await _bets.AddUnannouncedAsync(betPlaced, CancellationToken.None);
        await _outbox.AnnounceAsync(betPlaced);

        var winAmount = await PlayOrRefundAsync(bet);
        if (winAmount > 0)
        {
            await PayAsync(bet, winAmount, BetReasons.Win);
        }

        // the new status and its event are saved in one atomic step; if paying the win failed, the bet stays open
        var settledAt = _timeProvider.GetUtcNow();
        var settledBet = bet with { Status = BetStatus.Settled, WinAmount = winAmount, FinishedAt = settledAt };
        var betSettled = new BetSettled(Guid.CreateVersion7(settledAt), betId, walletId, settledAt, stake, winAmount);

        await _bets.UpdateAsync(settledBet, betSettled, CancellationToken.None);
        await _outbox.AnnounceAsync(betSettled);

        return BetResult.Placed(betId, winAmount);
    }

    private async Task<BetRuleViolation?> FindViolationAsync(BetRequest bet, CancellationToken cancellationToken)
    {
        foreach (var rule in _rules)
        {
            var violation = await rule.CheckAsync(bet, cancellationToken);
            if (violation is not null)
            {
                return violation;
            }
        }

        return null;
    }

    // A settled bet gives its first answer again. An open or refunded bet has no result to give.
    private static BetResult AnswerRepeat(Bet earlierBet, Guid walletId, decimal stake)
    {
        // The request id is already used by a bet of another wallet or with another stake: that is not a repeat.
        // Nothing about the earlier bet is given away.
        if (earlierBet.WalletId != walletId || earlierBet.Stake != stake)
        {
            return BetResult.Rejected(BetError.AlreadyPlaced);
        }

        if (earlierBet.Status == BetStatus.Settled)
        {
            return BetResult.Placed(earlierBet.Id, earlierBet.WinAmount);
        }

        return BetResult.Rejected(BetError.AlreadyPlaced);
    }

    // The stake is already taken: if the game breaks, the player gets it back.
    private async Task<decimal> PlayOrRefundAsync(Bet bet)
    {
        try
        {
            var result = await _game.PlayAsync(bet.Stake, CancellationToken.None);

            if (!result.IsPlayed)
            {
                throw new InvalidOperationException($"The game rejected a stake of {bet.Stake} it had accepted: {result.Rejection}.");
            }

            return result.Outcome.WinAmount;
        }
        catch
        {
            await PayAsync(bet, bet.Stake, BetReasons.Refund);

            var refundedBet = bet with { Status = BetStatus.Refunded, FinishedAt = _timeProvider.GetUtcNow() };
            await _bets.UpdateAsync(refundedBet, unannouncedEvent: null, CancellationToken.None);

            throw;
        }
    }

    // Money owed to the player must arrive: a refusal is a real failure.
    private async Task PayAsync(Bet bet, decimal amount, string reason)
    {
        var result = await _wallets.CreditAsync(bet.WalletId, amount, reason, bet.Id, bet.PayoutRequestId, CancellationToken.None);

        if (result.Error is { } error)
        {
            throw new InvalidOperationException($"The wallet refused a '{reason}' of {amount} for bet {bet.Id}: {error}.");
        }
    }

    private static BetError ToBetError(PlayRejection rejection)
    {
        return rejection switch
        {
            PlayRejection.StakeOutOfRange => BetError.StakeOutOfRange,
            _ => BetError.InvalidStake
        };
    }

    private static BetError ToBetError(WalletError error)
    {
        return error switch
        {
            WalletError.InsufficientFunds => BetError.InsufficientFunds,
            _ => BetError.StakeRefused
        };
    }
}
