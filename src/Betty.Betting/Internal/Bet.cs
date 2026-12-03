namespace Betty.Betting.Internal;

// One row per bet. Id is made by betting and is the reference of the bet's entries in the wallet's ledger.
// RequestId comes from the caller and is only used to recognise the same request when it comes again.
// StakeRequestId and PayoutRequestId are the request ids of the bet's own calls to the wallet (the payout is the win or the refund).
// They are stored with the bet, so a call that is sent again later carries the same id and moves no money twice.
internal sealed record Bet(
    Guid Id,
    Guid RequestId,
    Guid StakeRequestId,
    Guid PayoutRequestId,
    Guid WalletId,
    decimal Stake,
    decimal WinAmount,
    BetStatus Status,
    DateTimeOffset PlacedAt,
    DateTimeOffset? FinishedAt);

internal enum BetStatus
{
    // the bet is stored and not finished yet: the stake is about to be taken, or the round is being played
    Open,

    // the round was played and a win, if any, was paid
    Settled,

    // the round could not be played and the stake was given back
    Refunded
}
