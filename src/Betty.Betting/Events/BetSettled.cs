namespace Betty.Betting.Events;

// EventId is the id of this event itself: a receiver that gets the event twice recognises it by that id.
public sealed record BetSettled(Guid EventId, Guid BetId, Guid WalletId, DateTimeOffset Timestamp, decimal Stake, decimal WinAmount);
